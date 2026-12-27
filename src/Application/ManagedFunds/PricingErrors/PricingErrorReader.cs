using System.Linq.Expressions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Reports.CustomerPricingErrorNotice;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.PricingErrors;

/// <summary>Fund-pricing-errors R36, R41 to R43: the pricing errors of a fund, with what each names. Reads ignore the tenant filter
/// and name the Tenant themselves: a SystemAdmin reads the fund of any Tenant.</summary>
internal static class PricingErrorReader
{
    public static IQueryable<PricingError> Of(IApplicationDbContext db, ManagedFund fund) =>
        db.PricingErrors.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id);

    /// <summary>R36, as <see cref="PricingError.IsOpen"/> says it of a loaded error: it waits for a person, for the valuation run or
    /// for money.</summary>
    public static Expression<Func<PricingError, bool>> IsOpen(IApplicationDbContext db) => error =>
        error.Status != PricingErrorStatus.NotMaterial
        && (error.Status != PricingErrorStatus.Applied
            || error.FirmPaymentStatus == FirmPaymentStatus.AwaitingReceipt
            || db.PricingErrorCompensationLines.IgnoreQueryFilters().Any(line =>
                line.PricingErrorId == error.Id
                && ((line.Remedy == CompensationRemedy.OutsidePlatform && line.PaidOutsideOn == null)
                    || (line.DealingSettlementId != null
                        && db.DealingSettlements.IgnoreQueryFilters().Any(settlement =>
                            settlement.Id == line.DealingSettlementId && settlement.Status != DealingSettlementStatus.Completed)))));

    /// <summary>The ids of those of <paramref name="errorIds"/> that are open.</summary>
    public static async Task<HashSet<int>> OpenAsync(
        IApplicationDbContext db, IReadOnlyCollection<int> errorIds, CancellationToken cancellationToken) =>
        (await db.PricingErrors.IgnoreQueryFilters()
            .Where(error => errorIds.Contains(error.Id)).Where(IsOpen(db))
            .Select(error => error.Id)
            .ToListAsync(cancellationToken)).ToHashSet();

    /// <summary>R41.</summary>
    public static async Task<List<PricingErrorSummaryDto>> SummariesAsync(
        IApplicationDbContext db, IReadOnlyList<PricingError> rows, CancellationToken cancellationToken)
    {
        var ids = rows.Select(row => row.Id).ToList();
        var open = await OpenAsync(db, ids, cancellationToken);
        var deals = await db.PricingErrorDeals.IgnoreQueryFilters()
            .Where(deal => ids.Contains(deal.PricingErrorId))
            .GroupBy(deal => deal.PricingErrorId)
            .Select(group => new { Id = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Id, group => group.Count, cancellationToken);
        return rows.Select(row => new PricingErrorSummaryDto(
            row.PublicId, row.Status.ToString(), IsSettled(row, open), row.FirstDay, row.LastDay, row.Days.Count, LargestErrorPercent(row),
            row.ReachesThreshold, row.Currency.Trim(), deals.GetValueOrDefault(row.Id), row.FirmPaymentAmount, row.FoundOn, row.EnteredAt)).ToList();
    }

    /// <summary>R42. <paramref name="row"/> has its days.</summary>
    public static async Task<PricingErrorDto> ItemAsync(
        IApplicationDbContext db, ManagedFund fund, PricingError row, CancellationToken cancellationToken)
    {
        var open = await OpenAsync(db, [row.Id], cancellationToken);
        var deals = await db.PricingErrorDeals.IgnoreQueryFilters()
            .Where(deal => deal.PricingErrorId == row.Id)
            .GroupBy(deal => deal.PricingErrorDayId)
            .Select(group => new { DayId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.DayId, group => group.Count, cancellationToken);
        var lines = await db.PricingErrorCompensationLines.IgnoreQueryFilters().AsNoTracking()
            .Where(line => line.PricingErrorId == row.Id)
            .ToListAsync(cancellationToken);
        var personIds = new[] { row.EnteredByUserId, row.ProposedByUserId, row.ApprovedByUserId }.OfType<int>().Distinct().ToList();
        var people = await PeopleAsync(db, fund, personIds, cancellationToken);
        Guid? transactionId = row.FirmPaymentTransactionId is { } transaction
            ? await db.Transactions.IgnoreQueryFilters().Where(item => item.Id == transaction).Select(item => item.PublicId).SingleAsync(cancellationToken)
            : null;
        return new PricingErrorDto(
            row.PublicId, fund.PublicId, row.Status.ToString(), IsSettled(row, open), row.Cause, row.NoticeText, row.FoundOn, row.FirstDay,
            row.LastDay, row.Days.Count, LargestErrorPercent(row), row.ReachesThreshold, row.Currency.Trim(), deals.Values.Sum(),
            row.Days.OrderBy(day => day.Date)
                .Select(day => new PricingErrorDayDto(
                    day.Date, day.PublishedPrice, day.Basis.ToString(), day.PricedNetAssetValue, day.UnitsOnIssue, day.PriceDecimals,
                    day.CorrectNetAssetValue, day.CorrectPrice, day.ErrorPercent, day.ThresholdPercent, day.ReachesThreshold, day.Overstatement,
                    day.ManagementFeeExcess, deals.GetValueOrDefault(day.Id)))
                .ToList(),
            Totals(row, lines),
            new PricingErrorFirmPaymentDto(
                row.FirmPaymentAmount, row.FirmPaymentReference, row.FirmPaymentStatus.ToString(), row.FirmPaymentReceivedAt, transactionId),
            row.ProposedOutcome is { } outcome
                ? new PricingErrorProposalDto(outcome.ToString(), row.OutcomeReason!, people[row.ProposedByUserId!.Value], row.ProposedAt!.Value)
                : null,
            row.ApprovedByUserId is { } approver ? people[approver] : null, row.ApprovedAt, people[row.EnteredByUserId], row.EnteredAt,
            row.AppliedDay, row.AppliedAt, row.CorrectedOn, row.PreventionSteps, row.Allowed.Select(step => step.ToString()).ToList(),
            Convert.ToBase64String(row.RowVersion ?? []));
    }

    /// <summary>The id of the pricing error <paramref name="errorId"/> of the fund, else 404.</summary>
    public static async Task<int> IdAsync(IApplicationDbContext db, ManagedFund fund, Guid errorId, CancellationToken cancellationToken) =>
        await Of(db, fund).Where(row => row.PublicId == errorId).Select(row => (int?)row.Id).SingleOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException("Pricing error", errorId);

    /// <summary>R43: a page of <paramref name="lines"/>, which are of one error, sorted by the Customer's name, the account's name and
    /// the account.</summary>
    public static async Task<List<PricingErrorCompensationLineDto>> LinesAsync(
        IApplicationDbContext db, ManagedFund fund, IQueryable<PricingErrorCompensationLine> lines, int skip, int take,
        CancellationToken cancellationToken)
    {
        var rows = await (
                from line in lines
                join error in db.PricingErrors.IgnoreQueryFilters() on line.PricingErrorId equals error.Id
                join account in db.Accounts.IgnoreQueryFilters() on line.AccountId equals account.Id
                join customer in db.Users.IgnoreQueryFilters() on account.CustomerId equals customer.Id
                orderby customer.Name, account.Name, account.Id
                select new
                {
                    Line = line,
                    error.Status,
                    Account = account,
                    Customer = customer,
                    TransactionId = db.Transactions.IgnoreQueryFilters()
                        .Where(row => row.Id == line.TransactionId).Select(row => (Guid?)row.PublicId).SingleOrDefault(),
                    Settlement = db.DealingSettlements.IgnoreQueryFilters()
                        .Where(row => row.Id == line.DealingSettlementId).Select(row => new { row.PublicId, row.ReceivedAt }).SingleOrDefault(),
                    Held = (from holding in db.Holdings.IgnoreQueryFilters()
                            join unit in db.Instruments.IgnoreQueryFilters() on holding.InstrumentId equals unit.Id
                            where holding.AccountId == account.Id && unit.ManagedFundId == fund.Id
                            select (decimal?)holding.Quantity).SingleOrDefault() ?? 0m,
                    IsClosing = db.AccountClosures.IgnoreQueryFilters()
                        .Any(closure => closure.AccountId == account.Id && closure.Status == AccountClosureStatus.InProgress)
                })
            .Skip(skip).Take(take)
            .ToListAsync(cancellationToken);
        var people = await PeopleAsync(db, fund, rows.Select(row => row.Line.PaidOutsideByUserId).OfType<int>().Distinct().ToList(), cancellationToken);
        var documents = await PricingErrorNotices.ForLinesAsync(db, rows.Select(row => row.Line.PublicId).ToList(), cancellationToken);
        return rows.Select(row =>
        {
            // R43: what R26 would give now; a line of an error that is not material gets none.
            CompensationRemedy? expected = row.Line.NeedsRemedy && row.Status != PricingErrorStatus.NotMaterial
                ? PricingErrorRules.Remedy(row.Held, row.Line.Units!.Value, row.Account.Status == AccountStatus.Open && !row.IsClosing)
                : null;
            return new PricingErrorCompensationLineDto(
                row.Line.PublicId, row.Account.PublicId, row.Account.Name, row.Customer.PublicId, row.Customer.Name, row.Line.Position.ToString(),
                row.Line.Loss, row.Line.Units, row.Line.Amount, row.Line.BelowMinimum, row.Line.Remedy?.ToString(), expected?.ToString(),
                row.TransactionId, row.Settlement?.PublicId,
                row.Line.Remedy == CompensationRemedy.Payment ? row.Settlement?.ReceivedAt is not null : null,
                row.Line.AppliedAt,
                row.Line.PaidOutsideOn is { } paidOn
                    ? new CompensationPaidOutsideDto(
                        paidOn, row.Line.PaidOutsideNote!, people[row.Line.PaidOutsideByUserId!.Value], row.Line.PaidOutsideAt!.Value)
                    : null,
                documents[row.Line.PublicId], Convert.ToBase64String(row.Line.RowVersion ?? []));
        }).ToList();
    }

    public static async Task<Dictionary<int, PersonRefDto>> PeopleAsync(
        IApplicationDbContext db, ManagedFund fund, IReadOnlyCollection<int> ids, CancellationToken cancellationToken) =>
        await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(user => user.TenantId == fund.TenantId && ids.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => new PersonRefDto(user.PublicId, user.Name), cancellationToken);

    /// <summary>R36: only an error that is applied is settled, and then it is not open.</summary>
    private static bool IsSettled(PricingError row, HashSet<int> open) => row.Status == PricingErrorStatus.Applied && !open.Contains(row.Id);

    /// <summary>R41: of the day whose difference is the largest, with its sign.</summary>
    private static decimal LargestErrorPercent(PricingError row) =>
        row.Days.OrderBy(day => day.Date).MaxBy(day => Math.Abs(day.ErrorPercent))!.ErrorPercent;

    private static PricingErrorTotalsDto Totals(PricingError row, IReadOnlyCollection<PricingErrorCompensationLine> lines)
    {
        var owed = lines.Where(line => line.IsOwed).ToList();
        var below = lines.Where(line => line.BelowMinimum).ToList();
        decimal? Applied(Func<decimal> sum) => row.Status == PricingErrorStatus.Applied ? sum() : null;
        decimal Paid(CompensationRemedy remedy) => owed.Where(line => line.Remedy == remedy).Sum(line => line.Amount!.Value);
        return new PricingErrorTotalsDto(
            lines.Count(line => line.Position == CompensationPosition.Disadvantaged),
            lines.Count(line => line.Position == CompensationPosition.Advantaged),
            lines.Count(line => line.Position == CompensationPosition.Unaffected),
            below.Count, owed.Sum(line => line.Loss), below.Sum(line => line.Loss),
            Applied(() => owed.Where(line => line.Remedy == CompensationRemedy.Units).Sum(line => line.Units!.Value)),
            Applied(() => Paid(CompensationRemedy.Payment)), Applied(() => Paid(CompensationRemedy.OutsidePlatform)),
            row.FundLoss, row.ManagementFeeExcess, row.MinimumCompensationAmount);
    }
}
