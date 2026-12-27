namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What a person can do with a pricing error now (docs/features/fund-pricing-errors.md R42). The follow-up is written
/// in any status and is not among them.</summary>
public enum PricingErrorStep
{
    Change = 0,
    Delete = 1,
    Propose = 2,
    Withdraw = 3,
    Approve = 4
}
