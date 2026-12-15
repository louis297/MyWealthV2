namespace MyWealthV2.Domain.DueDiligence;

/// <summary>
/// Due-diligence-enhanced R6 to R9: the enhanced part of a submission. A person says which circumstances of the law are
/// present, why the enhanced level applies, and which sources the firm examines. The platform judges none of it (R11):
/// the checks are of shape. A submission with an enhanced part is prepared at the level Enhanced (R4).
/// </summary>
public sealed class EnhancedDueDiligence : ValueObject
{
    public const int ReasonMaxLength = 1000;

    public const string CircumstancesMessage =
        "Circumstances must name one or more of HighRiskCountry, PoliticallyExposedPerson, UnusualTransactions, AssessedRisk, PersonalAssetVehicle and NomineeArrangement, without a repeat.";

    public const string ReasonMessage = "Reason is required and must be at most 1000 characters.";

    public const string ExaminesMessage = "Examines must name SourceOfWealth, SourceOfFunds or both.";

    public const string CircumstancesOfKindMessage = "Circumstances names a circumstance this kind of holder cannot have.";

    public const string RiskMitigatedMessage =
        "RiskMitigated is taken for a trust whose only circumstance is PersonalAssetVehicle.";

    public const string RiskMitigatedLengthMessage = "RiskMitigated must be at most 1000 characters.";

    public const int RiskMitigatedMaxLength = 1000;

    private static readonly EnhancedCircumstance[] OfAnyone =
    [
        EnhancedCircumstance.HighRiskCountry, EnhancedCircumstance.PoliticallyExposedPerson,
        EnhancedCircumstance.UnusualTransactions, EnhancedCircumstance.AssessedRisk
    ];

    /// <summary>Due-diligence-entities R27: why the firm is satisfied without verifying the address and the source, or
    /// null.</summary>
    public string? RiskMitigated { get; private init; }

    /// <summary>Due-diligence-entities R25: the circumstances a kind of holder may have. <c>PersonalAssetVehicle</c> for a
    /// trust and a company, <c>NomineeArrangement</c> for a company.</summary>
    public static IReadOnlyList<EnhancedCircumstance> AllowedFor(HolderKind holderKind) => holderKind switch
    {
        HolderKind.Trust => [.. OfAnyone, EnhancedCircumstance.PersonalAssetVehicle],
        HolderKind.Company => [.. OfAnyone, EnhancedCircumstance.PersonalAssetVehicle, EnhancedCircumstance.NomineeArrangement],
        _ => OfAnyone
    };

    /// <summary>Due-diligence-entities R25, R27: the refusals of this enhanced part for <paramref name="holderKind"/>: a
    /// circumstance the kind cannot have, and the statement of R27 on anything but a trust whose only circumstance is
    /// <c>PersonalAssetVehicle</c>.</summary>
    public IReadOnlyList<DueDiligenceRefusal> RefusalsFor(HolderKind holderKind) =>
        RefusalsFor(holderKind, Circumstances, RiskMitigated is not null);

    /// <summary>Due-diligence-entities R25, R27, for the values as sent.</summary>
    public static IReadOnlyList<DueDiligenceRefusal> RefusalsFor(
        HolderKind holderKind, IReadOnlyList<EnhancedCircumstance> circumstances, bool riskMitigated)
    {
        var refusals = new List<DueDiligenceRefusal>(2);
        var allowed = AllowedFor(holderKind);
        if (circumstances.Any(circumstance => !allowed.Contains(circumstance)))
        {
            refusals.Add(new DueDiligenceRefusal(nameof(Circumstances), CircumstancesOfKindMessage));
        }

        if (riskMitigated
            && (holderKind != HolderKind.Trust || circumstances is not [EnhancedCircumstance.PersonalAssetVehicle]))
        {
            refusals.Add(new DueDiligenceRefusal(nameof(RiskMitigated), RiskMitigatedMessage));
        }

        return refusals;
    }

    private EnhancedDueDiligence(
        IReadOnlyList<EnhancedCircumstance> circumstances,
        string reason,
        IReadOnlyList<ExaminedSource> examines)
    {
        Circumstances = circumstances;
        Reason = reason;
        Examines = examines;
    }

    /// <summary>R7, due-diligence-entities R25: one to six circumstances, in the order of <see cref="EnhancedCircumstance"/>.</summary>
    public IReadOnlyList<EnhancedCircumstance> Circumstances { get; }

    /// <summary>R8: why the enhanced level applies, trimmed.</summary>
    public string Reason { get; }

    /// <summary>R9: one or two sources, in the order of <see cref="ExaminedSource"/>.</summary>
    public IReadOnlyList<ExaminedSource> Examines { get; }

    public bool ExaminesSource(ExaminedSource source) => Examines.Contains(source);

    /// <summary>R7 to R9: a refusal for each field that is wrong, in the order circumstances, reason, examines. A
    /// <c>null</c> list is a field that was left out, or one that named something unknown. No message holds a value
    /// that was sent (due-diligence-records R28).</summary>
    public static IReadOnlyList<DueDiligenceRefusal> RefusalsOf(
        IReadOnlyList<EnhancedCircumstance>? circumstances,
        string? reason,
        IReadOnlyList<ExaminedSource>? examines,
        string? riskMitigated = null)
    {
        var refusals = new List<DueDiligenceRefusal>(3);
        if (!IsSet(circumstances, Enum.GetValues<EnhancedCircumstance>().Length))
        {
            refusals.Add(new DueDiligenceRefusal(nameof(Circumstances), CircumstancesMessage));
        }

        if (DueDiligenceRecord.Text(reason, ReasonMaxLength) is null)
        {
            refusals.Add(new DueDiligenceRefusal(nameof(Reason), ReasonMessage));
        }

        if (!IsSet(examines, Enum.GetValues<ExaminedSource>().Length))
        {
            refusals.Add(new DueDiligenceRefusal(nameof(Examines), ExaminesMessage));
        }

        if (PersonParticulars.Normalise(riskMitigated) is { Length: > RiskMitigatedMaxLength })
        {
            refusals.Add(new DueDiligenceRefusal(nameof(RiskMitigated), RiskMitigatedLengthMessage));
        }

        return refusals;
    }

    /// <summary>R6 to R9: the enhanced part, the lists in their order and the reason trimmed; a refusal throws a
    /// <see cref="DomainException"/> with the message of the first.</summary>
    public static EnhancedDueDiligence Create(
        IReadOnlyList<EnhancedCircumstance> circumstances,
        string? reason,
        IReadOnlyList<ExaminedSource> examines,
        string? riskMitigated = null)
    {
        if (RefusalsOf(circumstances, reason, examines, riskMitigated).FirstOrDefault() is { } refusal)
        {
            throw new DomainException(refusal.Message);
        }

        return new EnhancedDueDiligence(
            circumstances.Order().ToList(),
            DueDiligenceRecord.Text(reason, ReasonMaxLength)!,
            examines.Order().ToList())
        {
            RiskMitigated = PersonParticulars.Normalise(riskMitigated)
        };
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return string.Join(",", Circumstances);
        yield return Reason;
        yield return string.Join(",", Examines);
        yield return RiskMitigated ?? string.Empty;
    }

    /// <summary>One to <paramref name="max"/> defined values, without a repeat.</summary>
    private static bool IsSet<TEnum>(IReadOnlyList<TEnum>? values, int max)
        where TEnum : struct, Enum =>
        values is { Count: > 0 } list
        && list.Count <= max
        && list.All(value => Enum.IsDefined(value))
        && list.Distinct().Count() == list.Count;
}
