using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.Reports.CustomerPricingErrorNotice;

/// <summary>Fund-pricing-errors R38: what a Pricing Error Notice reads. The compensation line with its deals, the error, the Transaction
/// of the line when it has one, the fund with its unit, the names and the firm details. No balance and no holding. Every read names the
/// Tenant of the execution.</summary>
public sealed class PricingErrorNoticeSourceReader(IApplicationDbContext db, ICurrencyCatalog currencies)
{
    /// <summary>The sources of the notice of <paramref name="snapshot"/>, or null when the Tenant has no applied error with such a line,
    /// or its Account is not the Customer's.</summary>
    public async Task<PricingErrorNoticeSources?> ReadAsync(
        int tenantId, PricingErrorNoticeSnapshot snapshot, CancellationToken cancellationToken)
    {
        var found = await (
                from line in db.PricingErrorCompensationLines.IgnoreQueryFilters().AsNoTracking()
                join error in db.PricingErrors.IgnoreQueryFilters().AsNoTracking() on line.PricingErrorId equals error.Id
                join account in db.Accounts.IgnoreQueryFilters().AsNoTracking() on line.AccountId equals account.Id
                join customer in db.Users.IgnoreQueryFilters().AsNoTracking() on account.CustomerId equals customer.Id
                join tenant in db.Tenants.IgnoreQueryFilters().AsNoTracking() on line.TenantId equals tenant.Id
                join fund in db.ManagedFunds.IgnoreQueryFilters().AsNoTracking() on error.ManagedFundId equals fund.Id
                join unit in db.Instruments.IgnoreQueryFilters().AsNoTracking() on fund.Id equals unit.ManagedFundId
                where line.TenantId == tenantId && line.PublicId == snapshot.CompensationLineId && error.PublicId == snapshot.PricingErrorId
                      && customer.PublicId == snapshot.CustomerId && error.Status == PricingErrorStatus.Applied
                      && line.Position == CompensationPosition.Disadvantaged
                select new
                {
                    line,
                    error,
                    account.Name,
                    CustomerName = customer.Name,
                    tenant,
                    FundName = fund.Name,
                    unit.Symbol,
                    BookedAt = db.Transactions.IgnoreQueryFilters()
                        .Where(row => row.Id == line.TransactionId).Select(row => (DateTimeOffset?)row.BookedAt).SingleOrDefault()
                })
            .SingleOrDefaultAsync(cancellationToken);
        if (found is null)
        {
            return null;
        }

        var deals = await (
                from deal in db.PricingErrorDeals.IgnoreQueryFilters().AsNoTracking()
                join day in db.PricingErrorDays.IgnoreQueryFilters() on deal.PricingErrorDayId equals day.Id
                join dealt in db.DealingInstructions.IgnoreQueryFilters() on deal.DealingInstructionId equals dealt.Id into instructions
                from instruction in instructions.DefaultIfEmpty()
                where deal.TenantId == tenantId && deal.CompensationLineId == found.line.Id
                orderby day.Date, deal.Kind == PricingErrorDealKind.Instruction ? 0 : 1, deal.DealingInstructionId, deal.FundTaxLineId
                select new PricingErrorNoticeDeal(
                    day.Date, day.PriceDecimals, day.PublishedPrice, day.CorrectPrice, (DealingInstructionKind?)instruction!.Kind, instruction.Form,
                    instruction.RequestedUnits, instruction.RequestedAmount, deal.Units, deal.Amount, deal.CorrectUnits, deal.CorrectAmount,
                    deal.Loss, deal.Kind))
            .ToListAsync(cancellationToken);
        var (owed, stated) = (found.line, found.error);
        var currency = stated.Currency.Trim();
        return new PricingErrorNoticeSources(
            found.tenant.Name, found.tenant.FirmDetails, found.CustomerName, found.Name, currency, currencies.TryGet(currency)?.DecimalPlaces ?? 2,
            found.FundName, found.Symbol, stated.UnitDecimals, stated.NoticeText!, stated.MinimumCompensationAmount, deals, owed.Loss,
            owed.Units!.Value, owed.Amount!.Value, owed.BelowMinimum, owed.Remedy, found.BookedAt);
    }
}
