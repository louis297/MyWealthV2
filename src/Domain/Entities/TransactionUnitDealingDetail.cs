using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Domain.Entities;

/// <summary>The deal behind a <c>UnitIssue</c> or a <c>UnitCancellation</c> (docs/features/fund-dealing.md R21): exactly one on
/// each, and on no other Transaction. Immutable. The pricing day is a fact of the deal; the Transaction is booked at the
/// platform time (R20).</summary>
public class TransactionUnitDealingDetail
{
    private TransactionUnitDealingDetail()
    {
    }

    public int TransactionId { get; private set; }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    public DateOnly PricingDay { get; private set; }

    public decimal UnitPrice { get; private set; }

    public decimal Units { get; private set; }

    internal static TransactionUnitDealingDetail Create(int tenantId, UnitDealing dealing)
    {
        ArgumentNullException.ThrowIfNull(dealing);
        if (dealing.Units <= 0m || dealing.UnitPrice <= 0m)
        {
            throw new DomainException("A deal has units and a price above 0.");
        }

        return new TransactionUnitDealingDetail
        {
            TenantId = tenantId,
            ManagedFundId = dealing.ManagedFundId,
            PricingDay = dealing.PricingDay,
            UnitPrice = dealing.UnitPrice,
            Units = dealing.Units
        };
    }
}
