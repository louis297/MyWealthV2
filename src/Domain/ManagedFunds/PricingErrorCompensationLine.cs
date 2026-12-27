namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// What one Account is owed, or gained, over the deals of one pricing error (docs/features/fund-pricing-errors.md R17, R18,
/// R26 to R29). A <see cref="CompensationPosition.Disadvantaged"/> line that is not below the least compensation gets one
/// remedy, when the error is applied. No other line gets an entry.
/// </summary>
public class PricingErrorCompensationLine : BaseEntity
{
    public const int PaidOutsideNoteMaxLength = 500;

    public const string PaidOnMessage = "PaidOn must be on or after the day the error was applied and not after today (UTC).";
    public const string NotOutsideMessage = "This line is not paid outside the platform.";
    public const string AlreadyRecordedMessage = "This payment is already recorded.";

    private PricingErrorCompensationLine()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int PricingErrorId { get; private set; }

    public PricingError PricingError { get; private set; } = null!;

    public int AccountId { get; private set; }

    public CompensationPosition Position { get; private set; }

    public decimal LossUnits { get; private set; }

    public decimal Loss { get; private set; }

    /// <summary>R17: the units it is short of; on a <see cref="CompensationPosition.Disadvantaged"/> line only.</summary>
    public decimal? Units { get; private set; }

    /// <summary>R17: the money it is short of; on a <see cref="CompensationPosition.Disadvantaged"/> line only.</summary>
    public decimal? Amount { get; private set; }

    /// <summary>R18: it gets a notice and nothing else.</summary>
    public bool BelowMinimum { get; private set; }

    /// <summary>R26: decided when it is applied, and never changed.</summary>
    public CompensationRemedy? Remedy { get; private set; }

    public int? TransactionId { get; private set; }

    /// <summary>R27: the register line that issued its units.</summary>
    public long? UnitRegisterLineId { get; private set; }

    /// <summary>R32: the settlement that moves its money.</summary>
    public int? DealingSettlementId { get; private set; }

    public DateTimeOffset? AppliedAt { get; private set; }

    /// <summary>R29: the payment the firm made by itself, with the three below.</summary>
    public DateOnly? PaidOutsideOn { get; private set; }

    public string? PaidOutsideNote { get; private set; }

    public int? PaidOutsideByUserId { get; private set; }

    public DateTimeOffset? PaidOutsideAt { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R18, R25: units or money are owed to the Account.</summary>
    public bool IsOwed => false;

    /// <summary>R25: it is still to be applied.</summary>
    public bool NeedsRemedy => false;

    /// <summary>R27: its units were issued, by the Transaction and the register line.</summary>
    public void ApplyUnits(int transactionId, long unitRegisterLineId, DateTimeOffset at)
    {
    }

    /// <summary>R28: its money was credited, by the Transaction.</summary>
    public void ApplyPayment(int transactionId, DateTimeOffset at)
    {
    }

    /// <summary>R29: nothing can be posted on the Account.</summary>
    public void MarkOutsidePlatform(DateTimeOffset at)
    {
    }

    /// <summary>R32: the settlement of the day it was applied on moves its money.</summary>
    public void AttachSettlement(int dealingSettlementId)
    {
    }

    /// <summary>R29: the firm paid the person by itself on <paramref name="paidOn"/>.</summary>
    public void RecordPaymentOutside(DateOnly paidOn, string note, int byUserId, DateOnly today, DateTimeOffset now)
    {
    }
}
