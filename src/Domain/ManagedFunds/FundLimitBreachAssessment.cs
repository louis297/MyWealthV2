namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What the firm says that a limit breach is (docs/features/fund-limits.md R18, R19): the first two of a limit of its investment
/// policy, the last two of a requirement of a PIE.</summary>
public enum LimitBreachOutcome
{
    Material = 0,
    NotMaterial = 1,
    RequirementNotMet = 2,

    /// <summary>The Act does not count the failure, for a reason that the platform does not apply.</summary>
    ExceptionApplies = 3
}

/// <summary>
/// What a TenantAdmin says of a limit breach (docs/features/fund-limits.md R18, R19): whether it is material, what caused it and what was
/// done. A row that never changes; the latest of a breach is its current one.
/// </summary>
public class FundLimitBreachAssessment : BaseEntity
{
    public const int TextMaxLength = 2000;
    public const int TimeframeMaxLength = 500;

    private FundLimitBreachAssessment()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int FundLimitBreachId { get; private set; }

    public LimitBreachOutcome Outcome { get; private set; }

    /// <summary>The day the firm became aware of the breach.</summary>
    public DateOnly AwareOn { get; private set; }

    public string Cause { get; private set; } = string.Empty;

    /// <summary>Why the outcome is what it is.</summary>
    public string Reason { get; private set; } = string.Empty;

    public string? CorrectionSteps { get; private set; }

    public string? PreventionSteps { get; private set; }

    /// <summary>By when the steps that are not taken yet will be.</summary>
    public string? Timeframe { get; private set; }

    /// <summary>The day the firm reported the breach outside the platform.</summary>
    public DateOnly? ReportedOn { get; private set; }

    public int AssessedByUserId { get; private set; }

    /// <summary>The name as it was then.</summary>
    public string AssessedByName { get; private set; } = string.Empty;

    public DateTimeOffset AssessedAt { get; private set; }

    internal static FundLimitBreachAssessment Of(
        FundLimitBreach breach, LimitBreachStatement statement, int byUserId, string byName, DateTimeOffset now) => new()
    {
        PublicId = Guid.NewGuid(),
        TenantId = breach.TenantId,
        FundLimitBreachId = breach.Id,
        Outcome = statement.Outcome,
        AwareOn = statement.AwareOn,
        Cause = statement.Cause.Trim(),
        Reason = statement.Reason.Trim(),
        CorrectionSteps = statement.CorrectionSteps?.Trim(),
        PreventionSteps = statement.PreventionSteps?.Trim(),
        Timeframe = statement.Timeframe?.Trim(),
        ReportedOn = statement.ReportedOn,
        AssessedByUserId = byUserId,
        AssessedByName = byName,
        AssessedAt = now
    };
}

/// <summary>What a person states in an assessment (docs/features/fund-limits.md R18). An optional text is <c>null</c> or has a
/// character.</summary>
public sealed record LimitBreachStatement(
    LimitBreachOutcome Outcome, DateOnly AwareOn, string Cause, string Reason, string? CorrectionSteps = null, string? PreventionSteps = null,
    string? Timeframe = null, DateOnly? ReportedOn = null)
{
    public const string InvestmentPolicyOutcomeMessage = "Outcome must be Material or NotMaterial for a limit of the investment policy.";
    public const string PieRequirementOutcomeMessage = "Outcome must be RequirementNotMet or ExceptionApplies for a requirement of a PIE.";
    public const string AwareOnMessage = "AwareOn must be from the first day of the breach to today (UTC).";
    public const string ReportedOnMessage = "ReportedOn must be from AwareOn to today (UTC).";

    /// <summary>Why this cannot be said of <paramref name="breach"/>, with the field; <c>null</c> when it can.</summary>
    public (string Field, string Message)? RefusalFor(FundLimitBreach breach, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(breach);
        var policy = Outcome is LimitBreachOutcome.Material or LimitBreachOutcome.NotMaterial;
        if (!Enum.IsDefined(Outcome) || policy != (breach.Group == FundLimitGroup.InvestmentPolicy))
        {
            return (nameof(Outcome), breach.Group == FundLimitGroup.InvestmentPolicy ? InvestmentPolicyOutcomeMessage : PieRequirementOutcomeMessage);
        }

        if (AwareOn < breach.FirstDay || AwareOn > today)
        {
            return (nameof(AwareOn), AwareOnMessage);
        }

        if (ReportedOn < AwareOn || ReportedOn > today)
        {
            return (nameof(ReportedOn), ReportedOnMessage);
        }

        foreach (var (field, text, optional, maxLength) in new[]
                 {
                     (nameof(Cause), Cause, false, FundLimitBreachAssessment.TextMaxLength),
                     (nameof(Reason), Reason, false, FundLimitBreachAssessment.TextMaxLength),
                     (nameof(CorrectionSteps), CorrectionSteps, true, FundLimitBreachAssessment.TextMaxLength),
                     (nameof(PreventionSteps), PreventionSteps, true, FundLimitBreachAssessment.TextMaxLength),
                     (nameof(Timeframe), Timeframe, true, FundLimitBreachAssessment.TimeframeMaxLength)
                 })
        {
            if (!(optional ? FundLimitText.IsOptional(text, maxLength) : FundLimitText.Is(text, maxLength)))
            {
                return (field, FundLimitText.Message(field, maxLength));
            }
        }

        return null;
    }
}
