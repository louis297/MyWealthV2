namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>The state of a pricing error (docs/features/fund-pricing-errors.md R9).</summary>
public enum PricingErrorStatus
{
    Draft = 0,

    /// <summary>One person proposed its outcome; a second one approves it.</summary>
    Proposed = 1,

    /// <summary>Material, and the next pricing day that is published applies it.</summary>
    Approved = 2,

    /// <summary>Final: the units are issued and the money is credited.</summary>
    Applied = 3,

    /// <summary>Final: it leaves the record and nothing else.</summary>
    NotMaterial = 4
}
