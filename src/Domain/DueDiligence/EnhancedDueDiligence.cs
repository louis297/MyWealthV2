namespace MyWealthV2.Domain.DueDiligence;

/// <summary>Due-diligence-enhanced R6 to R9: the enhanced part of a submission.</summary>
public sealed class EnhancedDueDiligence : ValueObject
{
    public const int ReasonMaxLength = 1000;

    public const string CircumstancesMessage =
        "Circumstances must name one or more of HighRiskCountry, PoliticallyExposedPerson, UnusualTransactions and AssessedRisk, without a repeat.";

    public const string ReasonMessage = "Reason is required and must be at most 1000 characters.";

    public const string ExaminesMessage = "Examines must name SourceOfWealth, SourceOfFunds or both.";

    private EnhancedDueDiligence()
    {
    }

    public IReadOnlyList<EnhancedCircumstance> Circumstances { get; private init; } = [];

    public string Reason { get; private init; } = string.Empty;

    public IReadOnlyList<ExaminedSource> Examines { get; private init; } = [];

    public bool ExaminesSource(ExaminedSource source) => false;

    public static IReadOnlyList<DueDiligenceRefusal> RefusalsOf(
        IReadOnlyList<EnhancedCircumstance>? circumstances,
        string? reason,
        IReadOnlyList<ExaminedSource>? examines) => [];

    public static EnhancedDueDiligence Create(
        IReadOnlyList<EnhancedCircumstance> circumstances,
        string? reason,
        IReadOnlyList<ExaminedSource> examines) => new();

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Reason;
    }
}
