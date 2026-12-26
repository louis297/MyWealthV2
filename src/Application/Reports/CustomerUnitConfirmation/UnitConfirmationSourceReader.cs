using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.Reports.CustomerUnitConfirmation;

/// <summary>Fund-dealing R39: what a Unit Confirmation reads. The dealt instruction, its Transaction with its legs on the Account, the
/// fund with its unit, the names and the firm details. No price row, no valuation and no balance. Every read names the Tenant of the
/// execution.</summary>
public sealed class UnitConfirmationSourceReader(IApplicationDbContext db, ICurrencyCatalog currencies)
{
    /// <summary>The sources of the document of <paramref name="snapshot"/>, or null when the Tenant has no dealt instruction like it, or
    /// its Account is not the Customer's.</summary>
    public async Task<UnitConfirmationSources?> ReadAsync(int tenantId, UnitConfirmationSnapshot snapshot, CancellationToken cancellationToken)
    {
        var found = await (
                from instruction in db.DealingInstructions.IgnoreQueryFilters().AsNoTracking()
                join account in db.Accounts.IgnoreQueryFilters().AsNoTracking() on instruction.AccountId equals account.Id
                join customer in db.Users.IgnoreQueryFilters().AsNoTracking() on account.CustomerId equals customer.Id
                join tenant in db.Tenants.IgnoreQueryFilters().AsNoTracking() on instruction.TenantId equals tenant.Id
                join fund in db.ManagedFunds.IgnoreQueryFilters().AsNoTracking() on instruction.ManagedFundId equals fund.Id
                join unit in db.Instruments.IgnoreQueryFilters().AsNoTracking() on fund.Id equals unit.ManagedFundId
                join transaction in db.Transactions.IgnoreQueryFilters().AsNoTracking() on instruction.TransactionId equals transaction.Id
                where instruction.TenantId == tenantId && account.TenantId == tenantId && transaction.TenantId == tenantId
                      && instruction.PublicId == snapshot.DealingInstructionId && customer.PublicId == snapshot.CustomerId
                      && instruction.Status == DealingInstructionStatus.Dealt
                select new
                {
                    instruction,
                    account.Name,
                    account.Currency,
                    CustomerName = customer.Name,
                    tenant,
                    FundName = fund.Name,
                    unit.Symbol,
                    TransactionId = transaction.PublicId,
                    transaction.BookedAt,
                    SecurityLegs = transaction.SecurityLegs.Where(leg => leg.AccountId == account.Id).Sum(leg => (decimal?)leg.Quantity) ?? 0m,
                    CashLegs = transaction.CashLegs.Where(leg => leg.AccountId == account.Id).Sum(leg => (decimal?)leg.Amount) ?? 0m
                })
            .SingleOrDefaultAsync(cancellationToken);
        if (found is null)
        {
            return null;
        }

        var dealt = found.instruction;
        var currency = found.Currency.Trim();
        return new UnitConfirmationSources(
            found.tenant.Name,
            found.tenant.FirmDetails,
            found.CustomerName,
            found.Name,
            currency,
            currencies.TryGet(currency)?.DecimalPlaces ?? 2,
            found.FundName,
            found.Symbol,
            dealt.Kind,
            dealt.Units!.Value,
            dealt.Price!.Value,
            dealt.Amount!.Value,
            dealt.AllUnits,
            dealt.PricingDay,
            dealt.EnteredAt,
            found.TransactionId,
            found.BookedAt,
            found.SecurityLegs,
            found.CashLegs);
    }
}
