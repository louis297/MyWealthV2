namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// The firm's record that the published unit price of one or more pricing days of a managed fund was wrong
/// (docs/features/fund-pricing-errors.md R9 to R24, R36): the days with the net asset value each should have had, the deals at
/// those prices, what each Account is owed, and what the firm pays the fund. The published prices never change. One person
/// proposes whether it is material and another approves; a material one is applied by the valuation run. Its working is stored
/// with each write of a draft and does not move after it.
/// </summary>
public class PricingError : BaseAuditableEntity
{
    public const int CauseMaxLength = 2000;
    public const int NoticeTextMaxLength = 1000;
    public const int OutcomeReasonMaxLength = 500;
    public const int PreventionStepsMaxLength = 2000;

    /// <summary>R10: the most days of one error.</summary>
    public const int MaxDays = 366;

    /// <summary>R33: before the first 12 characters of the PublicId.</summary>
    public const string ReferencePrefix = "PE-";

    public const string FoundOnMessage = "FoundOn must be on or after the first day of the error and not after today (UTC).";
    public const string CorrectedOnMessage = "CorrectedOn must be on or after the first day of the error and not after today (UTC).";
    public const string NoticeTextMessage = "Write what the notice tells a unit holder before the error is proposed as material.";
    public const string NotProposedMessage = "This pricing error does not wait for approval.";
    public const string SecondPersonMessage = "A pricing error is approved by a second person.";

    private readonly List<PricingErrorDay> _days = [];
    private readonly List<PricingErrorDeal> _deals = [];
    private readonly List<PricingErrorCompensationLine> _lines = [];

    private PricingError()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    public PricingErrorStatus Status { get; private set; }

    /// <summary>R9: the nature and the cause of the error, in the firm's words.</summary>
    public string Cause { get; private set; } = string.Empty;

    /// <summary>R9: what the notice tells a unit holder about it.</summary>
    public string? NoticeText { get; private set; }

    /// <summary>R9: when the firm became aware of it.</summary>
    public DateOnly FoundOn { get; private set; }

    public DateOnly FirstDay { get; private set; }

    public DateOnly LastDay { get; private set; }

    /// <summary>R11: one of its days does.</summary>
    public bool ReachesThreshold { get; private set; }

    /// <summary>The base currency of the fund.</summary>
    public string Currency { get; private set; } = string.Empty;

    /// <summary>R4, R18: of the settings of <see cref="LastDay"/>.</summary>
    public decimal MinimumCompensationAmount { get; private set; }

    /// <summary>R4, R17: of the settings of <see cref="LastDay"/>.</summary>
    public int UnitDecimals { get; private set; }

    /// <summary>R17: what the fund lost to the Accounts that got too much.</summary>
    public decimal FundLoss { get; private set; }

    /// <summary>R19.</summary>
    public decimal ManagementFeeExcess { get; private set; }

    /// <summary>R20.</summary>
    public decimal FirmPaymentAmount { get; private set; }

    public int EnteredByUserId { get; private set; }

    public DateTimeOffset EnteredAt { get; private set; }

    /// <summary>R21: with the three below, set once it is proposed and dropped by a withdrawal.</summary>
    public PricingErrorOutcome? ProposedOutcome { get; private set; }

    public string? OutcomeReason { get; private set; }

    public int? ProposedByUserId { get; private set; }

    public DateTimeOffset? ProposedAt { get; private set; }

    public int? ApprovedByUserId { get; private set; }

    public DateTimeOffset? ApprovedAt { get; private set; }

    /// <summary>R25: the pricing day whose dealing step applied it.</summary>
    public DateOnly? AppliedDay { get; private set; }

    public DateTimeOffset? AppliedAt { get; private set; }

    /// <summary>R25: the run that applied it.</summary>
    public int? ValuationRunId { get; private set; }

    /// <summary>R33: what the firm puts on its payment, unique in the Tenant.</summary>
    public string FirmPaymentReference { get; private set; } = string.Empty;

    public FirmPaymentStatus FirmPaymentStatus { get; private set; }

    public DateTimeOffset? FirmPaymentReceivedAt { get; private set; }

    /// <summary>R33: the <c>TransferIn</c> on the fund's account.</summary>
    public int? FirmPaymentTransactionId { get; private set; }

    /// <summary>R24: the day the cause was put right.</summary>
    public DateOnly? CorrectedOn { get; private set; }

    /// <summary>R24: what the firm did or will do so that it does not happen again.</summary>
    public string? PreventionSteps { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R10, R11: oldest first when it is recorded.</summary>
    public IReadOnlyList<PricingErrorDay> Days => _days;

    /// <summary>R14 to R16.</summary>
    public IReadOnlyList<PricingErrorDeal> Deals => _deals;

    /// <summary>R17: one per Account with a deal.</summary>
    public IReadOnlyList<PricingErrorCompensationLine> Lines => _lines;

    /// <summary>R42: what the error takes now.</summary>
    public IReadOnlyList<PricingErrorStep> Allowed => [];

    /// <summary>R12: a draft of <paramref name="fund"/> with its <paramref name="working"/>.</summary>
    public static PricingError Record(
        ManagedFund fund, PricingErrorTerms terms, PricingErrorWorking working, int byUserId, DateOnly today, DateTimeOffset now) => new();

    /// <summary>R12: replaces the whole of a draft and works it out again; <paramref name="byUserId"/> becomes the person who
    /// entered it.</summary>
    public void Change(
        ManagedFund fund, PricingErrorTerms terms, PricingErrorWorking working, int byUserId, DateOnly today, DateTimeOffset now)
    {
    }

    /// <summary>R12: refuses the change and the delete of an error that is not a draft.</summary>
    public void EnsureDraft(string change)
    {
    }

    /// <summary>R21.</summary>
    public void Propose(PricingErrorOutcome outcome, string reason, int byUserId, DateTimeOffset now)
    {
    }

    /// <summary>R21: it is a draft again and the proposal is dropped.</summary>
    public void Withdraw()
    {
    }

    /// <summary>R22, R23: by a person other than the one who proposed it. The approval posts nothing.</summary>
    public void Approve(int byUserId, DateTimeOffset now)
    {
    }

    /// <summary>R24: words of the firm for its report, in any status. They change no figure.</summary>
    public void WriteFollowUp(DateOnly? correctedOn, string? preventionSteps, DateOnly today)
    {
    }

    /// <summary>R25: every line that is owed something has its remedy, and the dealing of <paramref name="day"/> ends.</summary>
    public void MarkApplied(DateOnly day, int valuationRunId, DateTimeOffset at)
    {
    }

    /// <summary>R33: the credit line of the firm's payment arrived, and <paramref name="transactionId"/> is the
    /// <c>TransferIn</c> it posted.</summary>
    public void ReceiveFirmPayment(DateTimeOffset at, int transactionId)
    {
    }

    /// <summary>R36: applied, with nothing left to pay. <paramref name="settlementsCompleted"/>: whether every
    /// <c>Compensation</c> settlement that its lines name is completed.</summary>
    public bool IsSettled(bool settlementsCompleted) => false;

    /// <summary>R36: it still waits for a person, the valuation run or money.</summary>
    public bool IsOpen(bool settlementsCompleted) => false;
}
