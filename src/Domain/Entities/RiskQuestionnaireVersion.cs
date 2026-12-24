using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.RiskProfiles;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Risk-profiles R6: one version of the risk questionnaire of a Tenant, a whole document with the firm's list of risk profiles
/// and its questions. Never changed once created: a change is a new version. No domain event (R36).
/// </summary>
public class RiskQuestionnaireVersion : BaseAuditableEntity
{
    /// <summary>R7: the number of the starting questionnaire. A version that a SystemAdmin writes has a higher one.</summary>
    public const int StartingNumber = 1;

    public const string AnswersMessage = "Answers must give one answer of the version to each of its questions.";

    private readonly List<RiskQuestionnaireProfile> _profiles = [];
    private readonly List<RiskQuestionnaireQuestion> _questions = [];

    private RiskQuestionnaireVersion()
    {
    }

    public int TenantId { get; private set; }

    public int Number { get; private set; }

    public string Name { get; private set; } = null!;

    /// <summary>The stored rows, in no order; a read takes <see cref="ProfilesInOrder"/>.</summary>
    public IReadOnlyList<RiskQuestionnaireProfile> Profiles => _profiles;

    /// <summary>The stored rows, in no order; a read takes <see cref="QuestionsInOrder"/>.</summary>
    public IReadOnlyList<RiskQuestionnaireQuestion> Questions => _questions;

    /// <summary>R7: whether this is the platform's example.</summary>
    public bool IsStarting => Number == StartingNumber;

    /// <summary>R7: version 1 of a Tenant, the starting questionnaire.</summary>
    public static RiskQuestionnaireVersion Starting(int tenantId) =>
        Create(tenantId, StartingNumber, RiskQuestionnaireContent.Starting);

    /// <summary>R6, R12: a version a person wrote. Content that cannot be stored throws a <see cref="DomainException"/>.</summary>
    public static RiskQuestionnaireVersion Write(int tenantId, int number, RiskQuestionnaireContent content)
    {
        if (number <= StartingNumber)
        {
            throw new DomainException("Version 1 is the starting questionnaire; a written version has a higher number.");
        }

        return Create(tenantId, number, content);
    }

    /// <summary>R21: whether answers that were given on <paramref name="statedOn"/> go to a version that was followed by the
    /// version written at <paramref name="replacedAt"/>; null for the current version, which nothing followed and which takes
    /// any day. An earlier version takes a day up to the day on which the next one was written: the answers were given while
    /// it was the firm's questionnaire. That day is the day in New Zealand, since the stated day is one that a person there
    /// typed (advice-disclosure R29).</summary>
    public static bool TakesAnswersOf(DateOnly statedOn, DateTimeOffset? replacedAt) =>
        replacedAt is not { } moment || statedOn <= DisclosureDays.Of(moment);

    /// <summary>R5: the profiles from the least risk to the most.</summary>
    public IReadOnlyList<RiskQuestionnaireProfile> ProfilesInOrder() => _profiles.OrderBy(profile => profile.Position).ToList();

    /// <summary>R10: the questions in the order they were sent.</summary>
    public IReadOnlyList<RiskQuestionnaireQuestion> QuestionsInOrder() => _questions.OrderBy(question => question.Number).ToList();

    /// <summary>R10, R23: the profile of this version with <paramref name="name"/>, trimmed and without regard to case, or
    /// null.</summary>
    public RiskQuestionnaireProfile? ProfileNamed(string? name) =>
        RiskQuestionnaireContent.Normalise(name) is { } trimmed
            ? _profiles.SingleOrDefault(profile => string.Equals(profile.Name, trimmed, StringComparison.OrdinalIgnoreCase))
            : null;

    /// <summary>R14: the lowest sum a set of answers can have.</summary>
    public int LowestScore() => ToleranceQuestions().Sum(question => question.Answers.Min(answer => answer.Score!.Value));

    /// <summary>R14: the highest sum a set of answers can have.</summary>
    public int HighestScore() => ToleranceQuestions().Sum(question => question.Answers.Max(answer => answer.Score!.Value));

    private IEnumerable<RiskQuestionnaireQuestion> ToleranceQuestions() =>
        _questions.Where(question => question.Kind == RiskQuestionKind.Tolerance);

    /// <summary>R21: the refusal of a set of answers, or null: exactly one for each question, each an answer of that
    /// question.</summary>
    public RiskProfileRefusal? AnswersRefusal(IReadOnlyList<RiskAnswerChoice> answers) =>
        answers.Count == _questions.Count
        && _questions.All(question => answers.Count(choice => choice.Question == question.Number) == 1)
        && answers.All(choice => AnswerOf(choice) is not null)
            ? null
            : new RiskProfileRefusal("Answers", AnswersMessage);

    /// <summary>R15 to R18: what <paramref name="answers"/> give. A pure function of the version and the answers. A set that
    /// is not one answer to each question throws a <see cref="DomainException"/>.</summary>
    public RiskOutcome Outcome(IReadOnlyList<RiskAnswerChoice> answers)
    {
        if (AnswersRefusal(answers) is { } refusal)
        {
            throw new DomainException(refusal.Message);
        }

        var chosen = answers.Select(choice => (choice.Question, Answer: AnswerOf(choice)!)).ToList();
        var score = chosen.Sum(choice => choice.Answer.Score ?? 0);

        // R16: there is always one, since the first ScoreFrom is 0 and no score is below 0.
        var scoreProfile = _profiles.Where(profile => profile.ScoreFrom <= score).MaxBy(profile => profile.ScoreFrom)!;
        var ceiling = chosen.Select(choice => choice.Answer.Ceiling).OfType<RiskQuestionnaireProfile>()
            .MinBy(profile => profile.Position);
        var ceilingFrom = chosen
            .Where(choice => ceiling is not null && choice.Answer.Ceiling == ceiling)
            .Select(choice => choice.Question)
            .Order()
            .ToList();
        return new RiskOutcome(
            score, scoreProfile, ceiling, ceilingFrom,
            ceiling is not null && ceiling.Position < scoreProfile.Position ? ceiling : scoreProfile);
    }

    /// <summary>The answer <paramref name="choice"/> names, or null when this version has none.</summary>
    internal RiskQuestionnaireAnswer? AnswerOf(RiskAnswerChoice choice) =>
        _questions.SingleOrDefault(question => question.Number == choice.Question)?
            .Answers.SingleOrDefault(answer => answer.Number == choice.Answer);

    private static RiskQuestionnaireVersion Create(int tenantId, int number, RiskQuestionnaireContent content)
    {
        if (content.Refusals().FirstOrDefault() is { } refusal)
        {
            throw new DomainException(refusal.Message);
        }

        var version = new RiskQuestionnaireVersion
        {
            TenantId = tenantId, Number = number, Name = RiskQuestionnaireContent.Normalise(content.Name)!
        };
        version._profiles.AddRange(content.Profiles.Select((entry, position) =>
            RiskQuestionnaireProfile.Create(tenantId, position, entry)));
        version._questions.AddRange(content.Questions.Select((entry, index) =>
            RiskQuestionnaireQuestion.Create(tenantId, index + 1, entry, version.ProfileNamed)));
        return version;
    }
}
