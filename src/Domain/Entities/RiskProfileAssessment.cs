using MyWealthV2.Domain.RiskProfiles;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Risk-profiles R20, R25: what a Customer answered on one day to one version of the firm's risk questionnaire, and the risk
/// profile a person of the firm set from it. Created whole and never changed; a wrong one is withdrawn (R26). No domain event
/// (R36).
/// </summary>
public class RiskProfileAssessment : BaseAuditableEntity
{
    /// <summary>R23, R24, R26: the longest reason and the longest note.</summary>
    public const int TextMaxLength = 1000;

    public const string ProfileMessage = "Profile must be a risk profile of the questionnaire version.";

    public const string ReasonMessage =
        "Reason is required when Profile is not the profile the answers give, and is not taken otherwise.";

    public const string NoteMessage = "Note must be at most 1000 characters.";

    public const string WithdrawalNoteMessage = "Note is required and must be at most 1000 characters.";

    public const string WithdrawnMessage = "The assessment is withdrawn already.";

    private readonly List<RiskProfileAssessmentAnswer> _answers = [];

    private RiskProfileAssessment()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    /// <summary>The Customer, a <see cref="User"/> of the role Customer.</summary>
    public int CustomerId { get; private set; }

    public int VersionId { get; private set; }

    public RiskQuestionnaireVersion Version { get; private set; } = null!;

    /// <summary>R22: the day the Customer gave the answers.</summary>
    public DateOnly StatedOn { get; private set; }

    public int Score { get; private set; }

    public int ScoreProfileId { get; private set; }

    public RiskQuestionnaireProfile ScoreProfile { get; private set; } = null!;

    public int? CeilingProfileId { get; private set; }

    public RiskQuestionnaireProfile? Ceiling { get; private set; }

    public int WorkedOutProfileId { get; private set; }

    public RiskQuestionnaireProfile WorkedOutProfile { get; private set; } = null!;

    public int ProfileId { get; private set; }

    /// <summary>R23: the profile a person set.</summary>
    public RiskQuestionnaireProfile Profile { get; private set; } = null!;

    /// <summary>R23: why the profile set is not the worked-out one; null when it is.</summary>
    public string? Reason { get; private set; }

    public string? Note { get; private set; }

    public int RecordedByUserId { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    public int? WithdrawnByUserId { get; private set; }

    public DateTimeOffset? WithdrawnAt { get; private set; }

    public string? WithdrawalNote { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>The stored rows, in no order; a read takes <see cref="AnswersInOrder"/>.</summary>
    public IReadOnlyList<RiskProfileAssessmentAnswer> Answers => _answers;

    public bool IsWithdrawn => WithdrawnAt is not null;

    /// <summary>R21, R23: why <paramref name="answers"/>, <paramref name="profile"/> and <paramref name="reason"/> cannot be
    /// recorded on <paramref name="version"/>; empty when they can.</summary>
    public static IReadOnlyList<RiskProfileRefusal> Refusals(
        RiskQuestionnaireVersion version, IReadOnlyList<RiskAnswerChoice> answers, string? profile, string? reason)
    {
        if (version.AnswersRefusal(answers) is { } refusal)
        {
            return [refusal];
        }

        var workedOut = version.Outcome(answers).WorkedOutProfile;
        var set = profile is null ? workedOut : version.ProfileNamed(profile);
        if (set is null)
        {
            return [new RiskProfileRefusal(nameof(Profile), ProfileMessage)];
        }

        var reasonFits = set == workedOut
            ? reason is null
            : RiskQuestionnaireContent.Normalise(reason) is { Length: <= TextMaxLength };
        return reasonFits ? [] : [new RiskProfileRefusal(nameof(Reason), ReasonMessage)];
    }

    /// <summary>R21 to R25: the assessment whole. A null <paramref name="profile"/> sets the worked-out one. What cannot be
    /// recorded throws a <see cref="DomainException"/>.</summary>
    public static RiskProfileAssessment Record(
        RiskQuestionnaireVersion version,
        int customerId,
        IReadOnlyList<RiskAnswerChoice> answers,
        DateOnly statedOn,
        string? profile,
        string? reason,
        string? note,
        int recordedByUserId,
        DateTimeOffset recordedAt)
    {
        if (Refusals(version, answers, profile, reason).FirstOrDefault() is { } refusal)
        {
            throw new DomainException(refusal.Message);
        }

        var trimmedNote = RiskQuestionnaireContent.Normalise(note);
        if (trimmedNote is { Length: > TextMaxLength })
        {
            throw new DomainException(NoteMessage);
        }

        var outcome = version.Outcome(answers);
        var assessment = new RiskProfileAssessment
        {
            PublicId = Guid.NewGuid(),
            TenantId = version.TenantId,
            CustomerId = customerId,
            Version = version,
            StatedOn = statedOn,
            Score = outcome.Score,
            ScoreProfile = outcome.ScoreProfile,
            Ceiling = outcome.Ceiling,
            WorkedOutProfile = outcome.WorkedOutProfile,
            Profile = profile is null ? outcome.WorkedOutProfile : version.ProfileNamed(profile)!,
            Reason = RiskQuestionnaireContent.Normalise(reason),
            Note = trimmedNote,
            RecordedByUserId = recordedByUserId,
            RecordedAt = recordedAt
        };
        assessment._answers.AddRange(answers.Select(choice => RiskProfileAssessmentAnswer.Create(
            version.TenantId, version.Questions.Single(question => question.Number == choice.Question), version.AnswerOf(choice)!)));
        return assessment;
    }

    /// <summary>R26: marks the assessment as recorded by mistake. It keeps everything it holds.</summary>
    public void Withdraw(int withdrawnByUserId, DateTimeOffset withdrawnAt, string? note)
    {
        if (IsWithdrawn)
        {
            throw new DomainException(WithdrawnMessage);
        }

        if (RiskQuestionnaireContent.Normalise(note) is not { Length: <= TextMaxLength } trimmed)
        {
            throw new DomainException(WithdrawalNoteMessage);
        }

        WithdrawnByUserId = withdrawnByUserId;
        WithdrawnAt = withdrawnAt;
        WithdrawalNote = trimmed;
    }

    /// <summary>R25: the answers in the order of the questions.</summary>
    public IReadOnlyList<RiskProfileAssessmentAnswer> AnswersInOrder() =>
        _answers.OrderBy(answer => answer.Question.Number).ToList();

    /// <summary>R17: the numbers of the questions whose answer has the ceiling, rising; empty without one.</summary>
    public IReadOnlyList<int> CeilingFrom() =>
        Version.Outcome(_answers.Select(row => new RiskAnswerChoice(row.Question.Number, row.Answer.Number)).ToList()).CeilingFrom;

    /// <summary>R28: where the profile set lies against the worked-out one.</summary>
    public RiskProfileDeparture Departure() => DepartureOf(Profile.Position, WorkedOutProfile.Position);

    /// <summary>R28: the same from the places of the two profiles in the list of the version.</summary>
    public static RiskProfileDeparture DepartureOf(int profilePosition, int workedOutPosition) =>
        profilePosition.CompareTo(workedOutPosition) switch
        {
            < 0 => RiskProfileDeparture.Lower,
            0 => RiskProfileDeparture.None,
            _ => RiskProfileDeparture.Higher
        };

    /// <summary>R28: whether the profile set is above the ceiling.</summary>
    public bool AboveCeiling() => Ceiling is not null && Profile.Position > Ceiling.Position;
}
