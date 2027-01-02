using System.Linq.Expressions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Dealing;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Tax;

/// <summary>What the reads of the tax quarters of a fund share (docs/features/fund-tax.md R30, R40).</summary>
internal static class FundTaxQuarterReader
{
    /// <summary>R30: not applied yet, or its payment is due.</summary>
    public static readonly Expression<Func<FundTaxQuarter, bool>> IsOpen =
        quarter => quarter.Status != FundTaxQuarterStatus.Applied || quarter.PaymentStatus == FundTaxPaymentStatus.Due;

    /// <summary>R42: how many quarters of each fund are open.</summary>
    public static async Task<IReadOnlyDictionary<int, int>> OpenCountsAsync(
        IApplicationDbContext db, IReadOnlyCollection<int> fundIds, CancellationToken cancellationToken) =>
        await db.FundTaxQuarters.AsNoTracking()
            .Where(row => fundIds.Contains(row.ManagedFundId)).Where(IsOpen)
            .GroupBy(row => row.ManagedFundId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count, cancellationToken);

    public static IQueryable<FundTaxQuarter> Of(IApplicationDbContext db, ManagedFund fund) =>
        db.FundTaxQuarters.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id);

    /// <summary>The quarter of the fund, else 404.</summary>
    public static async Task<FundTaxQuarter> FindAsync(
        IApplicationDbContext db, ManagedFund fund, Guid quarterId, CancellationToken cancellationToken) =>
        await Of(db, fund).SingleOrDefaultAsync(row => row.PublicId == quarterId, cancellationToken)
        ?? throw new NotFoundException("Fund tax quarter", quarterId);

    /// <summary>R40, §8.1: a quarter with its totals, its release and its payments.</summary>
    public static async Task<FundTaxQuarterDto> ItemAsync(
        IApplicationDbContext db, ManagedFund fund, FundTaxQuarter quarter, CancellationToken cancellationToken)
    {
        var lines = await db.FundTaxLines.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.FundTaxQuarterId == quarter.Id)
            .Select(row => new { row.Outcome, row.Tax, row.ForeignTaxCreditsUsed, row.ImputationCreditsUsed })
            .ToListAsync(cancellationToken);
        var incomplete = await db.FundAttributions.IgnoreQueryFilters()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && !row.Complete
                          && row.Date >= quarter.From && row.Date <= quarter.To)
            .OrderBy(row => row.Date)
            .Select(row => row.Date)
            .ToListAsync(cancellationToken);
        var records = await (
                from part in db.FundTaxPaymentParts.IgnoreQueryFilters()
                join payment in db.FundTaxPayments.IgnoreQueryFilters() on part.FundTaxPaymentId equals payment.Id
                join line in db.BankStatementLines.IgnoreQueryFilters() on payment.StatementLineId equals line.Id
                join transaction in db.Transactions.IgnoreQueryFilters() on payment.TransactionId equals transaction.Id
                where part.FundTaxQuarterId == quarter.Id
                orderby payment.Id
                select new
                {
                    payment.PublicId,
                    part.Amount,
                    LineId = line.PublicId,
                    TransactionId = transaction.PublicId,
                    LineAmount = line.Amount,
                    payment.Difference,
                    payment.DifferenceReason,
                    QuarterCount = payment.Parts.Count,
                    payment.RecordedByUserId,
                    payment.RecordedAt
                })
            .ToListAsync(cancellationToken);
        var personIds = records.Select(row => (int?)row.RecordedByUserId).Append(quarter.ReleasedByUserId).OfType<int>().Distinct().ToList();
        var people = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(user => personIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => new UnitPricePersonDto(user.PublicId, user.Name), cancellationToken);

        int? CountOf(FundTaxLineOutcome outcome) =>
            quarter.Status == FundTaxQuarterStatus.Applied ? lines.Count(line => line.Outcome == outcome) : null;

        var totals = new FundTaxTotalsDto(
            CountOf(FundTaxLineOutcome.ZeroRated), CountOf(FundTaxLineOutcome.Exited), CountOf(FundTaxLineOutcome.UnitsCancelled),
            CountOf(FundTaxLineOutcome.UnitsIssued), CountOf(FundTaxLineOutcome.NothingToAdjust), quarter.UnitsCancelled, quarter.UnitsIssued,
            lines.Sum(line => line.Tax), lines.Sum(line => line.ForeignTaxCreditsUsed), lines.Sum(line => line.ImputationCreditsUsed));
        return new FundTaxQuarterDto(
            quarter.PublicId, fund.PublicId, quarter.TaxYear, quarter.Quarter, quarter.From, quarter.To, quarter.Status.ToString(), quarter.Complete,
            incomplete,
            quarter.ReleasedByUserId is { } releasedBy
                ? new FundTaxReleaseDto(quarter.ReleaseReason!, people[releasedBy], quarter.ReleasedAt!.Value)
                : null,
            fund.BaseCurrency.Trim(), lines.Count, quarter.AttributedAmount, totals, quarter.TaxPayable, quarter.AppliedDay, quarter.Price,
            quarter.AppliedAt, quarter.PaymentStatus.ToString(), FundTaxRules.PaymentDueOn(quarter.To), FundTaxRules.AdjustmentDueOn(quarter.To),
            Payment(
                quarter,
                [
                    .. records.Select(row => new FundTaxPaymentRecordDto(
                        row.PublicId, Math.Abs(row.Amount), row.LineId, row.TransactionId, row.LineAmount, row.Difference, row.DifferenceReason,
                        row.QuarterCount, people[row.RecordedByUserId], row.RecordedAt))
                ]),
            quarter.WorkedOutAt, [.. quarter.Allowed.Select(step => step.ToString())], Convert.ToBase64String(quarter.RowVersion ?? []));
    }

    /// <summary>R29: the size of the tax, which way it goes and what is left of it, when there is any.</summary>
    private static FundTaxPaymentDto Payment(FundTaxQuarter quarter, IReadOnlyList<FundTaxPaymentRecordDto> records) =>
        quarter.TaxPayable is { } payable and not 0m
            ? new FundTaxPaymentDto(
                quarter.PaymentStatus.ToString(), Math.Abs(payable), payable > 0m ? "ToInlandRevenue" : "FromInlandRevenue", quarter.Outstanding,
                quarter.PaymentRecordedAt, records)
            : new FundTaxPaymentDto(quarter.PaymentStatus.ToString(), null, null, null, null, records);

    /// <summary>The names of a comma-separated filter that is validated.</summary>
    public static List<TEnum> Parse<TEnum>(string? names)
        where TEnum : struct, Enum =>
        GetDealingInstructionsQuery.Names(names).Select(name => Enum.Parse<TEnum>(name, ignoreCase: true)).Distinct().ToList();

    /// <summary>400 at the field for a comma-separated filter with a name that is none of <typeparamref name="TEnum"/>.</summary>
    public static IRuleBuilderOptions<T, string?> AreNamesOf<T, TEnum>(this IRuleBuilder<T, string?> rule, string field)
        where TEnum : struct, Enum =>
        rule.Must(value => GetDealingInstructionsQuery.Names(value).All(
                name => Enum.GetNames<TEnum>().Contains(name, StringComparer.OrdinalIgnoreCase)))
            .WithMessage($"{field} must be one or more of {string.Join(", ", Enum.GetNames<TEnum>())}, comma-separated.");
}

/// <summary>A tax line with its Account, its Customer and what it names.</summary>
internal sealed class FundTaxLineRow
{
    public required FundTaxLine Line { get; init; }

    public required Account Account { get; init; }

    public required User Customer { get; init; }

    public required Guid? NoticeId { get; init; }

    public required Guid? TransactionId { get; init; }
}

/// <summary>The tax lines, as every read of them shows them (R40, R41).</summary>
internal static class FundTaxLineReader
{
    public static IQueryable<FundTaxLineRow> Of(IApplicationDbContext db, int tenantId) =>
        from line in db.FundTaxLines.IgnoreQueryFilters().AsNoTracking()
        join account in db.Accounts.IgnoreQueryFilters().AsNoTracking() on line.AccountId equals account.Id
        join customer in db.Users.IgnoreQueryFilters().AsNoTracking() on line.CustomerUserId equals customer.Id
        join notice in db.InvestorRateNotices.IgnoreQueryFilters() on line.InvestorRateNoticeId equals notice.Id into notices
        from notice in notices.DefaultIfEmpty()
        join transaction in db.Transactions.IgnoreQueryFilters() on line.TransactionId equals transaction.Id into transactions
        from transaction in transactions.DefaultIfEmpty()
        where line.TenantId == tenantId
        select new FundTaxLineRow
        {
            Line = line,
            Account = account,
            Customer = customer,
            NoticeId = (Guid?)notice!.PublicId,
            TransactionId = (Guid?)transaction!.PublicId
        };

    public static FundTaxLineDto Item(FundTaxLineRow row, FundTaxLineDocumentsDto documents)
    {
        var line = row.Line;
        return new FundTaxLineDto(
            line.PublicId, row.Account.PublicId, row.Account.Name, row.Customer.PublicId, row.Customer.Name, line.AttributedAmount, line.RatePercent,
            line.RateBasis.ToString(), row.NoticeId, line.Tax, line.ForeignTaxCredits, line.ForeignTaxCreditsBroughtForward, line.ForeignTaxCreditsUsed,
            line.ForeignTaxCreditsCarriedForward, line.ForeignTaxCreditsForfeited, line.ImputationCredits, line.ImputationCreditsUsed, line.NetTax,
            line.Outcome?.ToString(), line.AppliedRatePercent, line.Price, line.HeldBefore, line.Units, line.Amount, row.TransactionId, line.AppliedAt, documents);
    }
}
