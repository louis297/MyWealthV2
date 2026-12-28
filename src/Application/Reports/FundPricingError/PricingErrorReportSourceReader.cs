using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.PricingErrors;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.Reports.FundPricingError;

/// <summary>Fund-pricing-errors R40: what a Pricing Error Report reads: the error as it is now, with its days and its lines, the fund with
/// its unit, the firm details and the two people. Every read names the Tenant of the execution.</summary>
public sealed class PricingErrorReportSourceReader(IApplicationDbContext db, ICurrencyCatalog currencies)
{
    /// <summary>The sources of the report of <paramref name="errorId"/>, or null when the Tenant has no such error, or it is a draft
    /// again.</summary>
    public async Task<PricingErrorReportSources?> ReadAsync(int tenantId, Guid errorId, CancellationToken cancellationToken)
    {
        var error = await db.PricingErrors.IgnoreQueryFilters().AsNoTracking().Include(row => row.Days)
            .SingleOrDefaultAsync(row => row.TenantId == tenantId && row.PublicId == errorId, cancellationToken);
        if (error is not { ProposedOutcome: { } outcome })
        {
            return null;
        }

        var tenant = await db.Tenants.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.Id == tenantId, cancellationToken);
        var fund = await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.TenantId == tenantId && row.Id == error.ManagedFundId, cancellationToken);
        var unit = await db.Instruments.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId && row.ManagedFundId == fund.Id)
            .Select(row => new { row.Id, row.Symbol })
            .SingleAsync(cancellationToken);
        var lines = await (
                from line in db.PricingErrorCompensationLines.IgnoreQueryFilters().AsNoTracking()
                join account in db.Accounts.IgnoreQueryFilters() on line.AccountId equals account.Id
                where line.TenantId == tenantId && line.PricingErrorId == error.Id
                orderby line.Id
                select new PricingErrorReportLine(
                    account.CustomerId!.Value,
                    db.Holdings.IgnoreQueryFilters().Any(row => row.AccountId == account.Id && row.InstrumentId == unit.Id && row.Quantity > 0m),
                    line.Position, line.Loss, line.Units, line.Amount, line.BelowMinimum, line.Remedy))
            .ToListAsync(cancellationToken);
        var deals = db.PricingErrorDeals.IgnoreQueryFilters().Where(row => row.TenantId == tenantId && row.PricingErrorId == error.Id);
        var instructions = await deals.CountAsync(row => row.Kind == PricingErrorDealKind.Instruction, cancellationToken);
        var taxEntries = await deals.CountAsync(row => row.Kind != PricingErrorDealKind.Instruction, cancellationToken);
        var people = await PricingErrorReader.PeopleAsync(
            db, fund, new[] { error.ProposedByUserId, error.ApprovedByUserId }.OfType<int>().ToList(), cancellationToken);
        var open = await PricingErrorReader.OpenAsync(db, [error.Id], cancellationToken);
        var currency = error.Currency.Trim();
        var details = tenant.FirmDetails;
        return new PricingErrorReportSources(
            [details.Name ?? tenant.Name, .. details.AddressLines, .. new[] { details.Contact, details.Note }.OfType<string>()],
            fund.Name, unit.Symbol, fund.SupervisorName, currency, currencies.TryGet(currency)?.DecimalPlaces ?? 2, error.UnitDecimals,
            error.Status, Settled: open.Count == 0, error.Cause, error.FoundOn,
            error.Days.Select(day => new PricingErrorReportDay(
                day.Date, day.PriceDecimals, day.PublishedPrice, day.CorrectPrice, day.ErrorPercent, day.PricedNetAssetValue,
                day.CorrectNetAssetValue, day.ThresholdPercent, day.ReachesThreshold, day.ManagementFeeExcess)).ToList(),
            instructions, lines, error.MinimumCompensationAmount, error.FundLoss, error.ManagementFeeExcess, error.FirmPaymentAmount,
            error.FirmPaymentReference, error.FirmPaymentStatus, error.FirmPaymentReceivedAt, outcome, error.OutcomeReason!,
            new PricingErrorReportDecision(people[error.ProposedByUserId!.Value].Name, error.ProposedAt!.Value),
            error.ApprovedByUserId is { } approver ? new PricingErrorReportDecision(people[approver].Name, error.ApprovedAt!.Value) : null,
            error.AppliedAt, error.CorrectedOn, error.PreventionSteps, taxEntries);
    }
}
