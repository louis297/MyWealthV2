using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.ManagedFunds.PricingErrors;

/// <summary>
/// Fund-pricing-errors R10, R11 and R13 to R20: what the days of a draft are worked out from. It reads the published prices, the
/// settings, the dealt instructions with what each account held just before, and the management fee; the arithmetic is in Domain.
/// Called by the two commands that write a draft, under the lock on the fund.
/// </summary>
internal static class WorkOutPricingError
{
    /// <summary>The working of <paramref name="days"/>; 400 at the field of each day that is not one. <paramref name="exceptId"/> is
    /// the draft that is being changed.</summary>
    public static async Task<PricingErrorWorking> ReadAsync(
        IApplicationDbContext db, ManagedFund fund, IReadOnlyList<PricingErrorDayBody> days, int moneyDecimals, int? exceptId,
        CancellationToken cancellationToken)
    {
        var dates = days.Select(day => day.Date!.Value).ToList();
        var prices = await db.UnitPrices.AsNoTracking()
            .Where(row => row.ManagedFundId == fund.Id && dates.Contains(row.Date))
            .ToDictionaryAsync(row => row.Date, cancellationToken);
        await EnsureDaysAsync(db, fund, dates, prices, exceptId, cancellationToken);

        var settings = await db.UnitPricingSettings.AsNoTracking().Where(row => row.ManagedFundId == fund.Id).ToListAsync(cancellationToken);
        var fees = await FeesAsync(db, fund, dates, settings, cancellationToken);
        var deals = await DealsAsync(db, fund, dates, cancellationToken);
        var worked = days.Select(day =>
        {
            var date = day.Date!.Value;
            var terms = UnitPricingSettings.On(settings, date);
            return new WorkedDay(
                prices[date], day.CorrectNetAssetValue!.Value, terms, terms.PricingErrorThresholdPercent,
                PricingErrorRules.DaysCarried(date, settings).Where(fees.ContainsKey).Select(carried => fees[carried]).ToList(),
                deals[date].ToList());
        }).ToList();
        Throw(worked.Select((day, index) => (Field: Field(index, nameof(PricingErrorDayBody.CorrectNetAssetValue)), Message: day.Refusal(moneyDecimals))));

        // R4: those of the settings of the last day, so that no firm changes them after the error.
        var last = UnitPricingSettings.On(settings, dates.Max());
        return new PricingErrorWorking(worked, last.MinimumCompensationAmount, last.UnitDecimals, moneyDecimals);
    }

    /// <summary>R10.</summary>
    private static async Task EnsureDaysAsync(
        IApplicationDbContext db, ManagedFund fund, IReadOnlyList<DateOnly> dates, IReadOnlyDictionary<DateOnly, UnitPrice> prices, int? exceptId,
        CancellationToken cancellationToken)
    {
        var ids = prices.Values.Select(price => price.Id).ToList();
        var taken = (await db.PricingErrorDays.AsNoTracking()
            .Where(day => day.Live && ids.Contains(day.UnitPriceId) && day.PricingErrorId != (exceptId ?? 0))
            .Select(day => day.UnitPriceId)
            .ToListAsync(cancellationToken)).ToHashSet();
        Throw(dates.Select((date, index) => (Field(index, nameof(PricingErrorDayBody.Date)), RefusalOf(date, index))));

        string? RefusalOf(DateOnly date, int index)
        {
            var day = date.ToString("yyyy-MM-dd");
            return prices.GetValueOrDefault(date) switch
            {
                null or { Status: not UnitPriceStatus.Published } => $"No unit price was published for {day}.",
                { Basis: UnitPriceBasis.Launch } => $"The price of {day} was the launch price: no unit was on issue.",
                _ when !(date <= fund.DealtThrough) => $"The dealing of {day} is not done yet.",
                var price when taken.Contains(price.Id) => $"{day} is already in a pricing error of this fund.",
                _ when dates.Take(index).Contains(date) => $"{day} is named twice.",
                _ => null
            };
        }
    }

    /// <summary>R14, R15: the dealt instructions of each day, with what the account held just before the Transaction of each, and then the
    /// tax lines whose units were cancelled or issued on it (fund-tax R33).</summary>
    private static async Task<ILookup<DateOnly, WorkedDeal>> DealsAsync(
        IApplicationDbContext db, ManagedFund fund, IReadOnlyList<DateOnly> dates, CancellationToken cancellationToken)
    {
        var instructions = await db.DealingInstructions.AsNoTracking()
            .Where(row => row.ManagedFundId == fund.Id && row.Status == DealingInstructionStatus.Dealt && dates.Contains(row.PricingDay))
            .OrderBy(row => row.Id)
            .ToListAsync(cancellationToken);
        var accountIds = instructions.Select(row => row.AccountId).Distinct().ToList();
        var legs = (await (
                    from leg in db.TransactionSecurityLegs.AsNoTracking()
                    join unit in db.Instruments on leg.InstrumentId equals unit.Id
                    where unit.ManagedFundId == fund.Id && accountIds.Contains(leg.AccountId)
                    select new { leg.AccountId, leg.TransactionId, leg.Quantity })
                .ToListAsync(cancellationToken))
            .ToLookup(leg => leg.AccountId);
        var taxLines = await db.FundTaxLines.AsNoTracking().Include(row => row.FundTaxQuarter)
            .Where(row => row.FundTaxQuarter.ManagedFundId == fund.Id && row.FundTaxQuarter.AppliedDay != null
                          && dates.Contains(row.FundTaxQuarter.AppliedDay.Value)
                          && (row.Outcome == FundTaxLineOutcome.UnitsCancelled || row.Outcome == FundTaxLineOutcome.UnitsIssued))
            .OrderBy(row => row.Id)
            .ToListAsync(cancellationToken);
        return instructions
            .Select(row => (
                Day: row.PricingDay,
                Deal: new WorkedDeal(row, legs[row.AccountId].Where(leg => leg.TransactionId < row.TransactionId).Sum(leg => leg.Quantity))))
            .Concat(taxLines.Select(row => (Day: row.FundTaxQuarter.AppliedDay!.Value, Deal: new WorkedDeal(row))))
            .ToLookup(row => row.Day, row => row.Deal);
    }

    /// <summary>R19: the management fee of each day that carries the value of one of <paramref name="dates"/>.</summary>
    private static async Task<IReadOnlyDictionary<DateOnly, AccruedFee>> FeesAsync(
        IApplicationDbContext db, ManagedFund fund, IReadOnlyList<DateOnly> dates, IReadOnlyCollection<UnitPricingSettings> settings,
        CancellationToken cancellationToken)
    {
        var carried = dates.SelectMany(date => PricingErrorRules.DaysCarried(date, settings)).Distinct().ToList();
        return await db.FundChargeAccruals.AsNoTracking()
            .Where(row => row.ManagedFundId == fund.Id && row.Kind == FundChargeKind.ManagementFee && carried.Contains(row.Date))
            .ToDictionaryAsync(row => row.Date, row => new AccruedFee(row.RatePercent!.Value, row.Amount), cancellationToken);
    }

    private static string Field(int index, string name) => $"Days[{index}].{name}";

    private static void Throw(IEnumerable<(string Field, string? Message)> refusals)
    {
        var failures = refusals.Where(refusal => refusal.Message is not null)
            .Select(refusal => new ValidationFailure(refusal.Field, refusal.Message)).ToList();
        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }
    }
}
