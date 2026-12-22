namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>What the answers chosen in the form give.</summary>
/// <param name="CeilingFrom">The numbers of the questions whose answer has that ceiling, rising.</param>
public sealed record RiskTryOutOutcome(
    int Score, string ScoreProfile, string? Ceiling, IReadOnlyList<int> CeilingFrom, string WorkedOutProfile);

/// <summary>
/// Back-office-advice "Try answers" (BO-A11): risk-profiles R15 to R18 for the document in the form, which the platform does not
/// have yet. A second copy of those four rules, since this host does not reference the Domain; <c>RiskTryOutTests</c> holds it
/// equal to the first.
/// </summary>
public static class RiskTryOut
{
    public static bool IsAnswered(RiskQuestionnaireForm form) => form.Questions.All(question => question.Tried is not null);

    /// <summary>The outcome, or null while a question has no answer, or while the profiles or a chosen score need a
    /// change.</summary>
    public static RiskTryOutOutcome? Outcome(RiskQuestionnaireForm form)
    {
        if (!IsAnswered(form)
            || form.ProfileProblems().Count > 0
            || form.Questions.Any(question => question.CountsTowardsTheScore && question.Tried!.Score is null))
        {
            return null;
        }

        // R15: the sum of the answers that count.
        var score = form.Questions.Where(question => question.CountsTowardsTheScore).Sum(question => question.Tried!.Score!.Value);

        // R16: the profile with the highest score that the sum reaches. The first is 0, so there is one.
        var profiles = form.Profiles.ToList();
        var scoreProfile = profiles.FindLastIndex(profile => profile.ScoreFrom <= score);

        // R17: the lowest ceiling among the answers that can lower the profile.
        var ceilings = form.Questions
            .Select((question, index) => (
                Number: index + 1,
                Place: question.CountsTowardsTheScore || question.Tried!.Ceiling is null ? -1 : profiles.IndexOf(question.Tried.Ceiling)))
            .Where(ceiling => ceiling.Place >= 0)
            .ToList();
        int? lowest = ceilings.Count == 0 ? null : ceilings.Min(ceiling => ceiling.Place);

        // R18: the lower of the two.
        return new RiskTryOutOutcome(
            score,
            profiles[scoreProfile].Name.Trim(),
            lowest is { } place ? profiles[place].Name.Trim() : null,
            ceilings.Where(ceiling => ceiling.Place == lowest).Select(ceiling => ceiling.Number).ToList(),
            profiles[lowest is { } ceilingPlace ? Math.Min(ceilingPlace, scoreProfile) : scoreProfile].Name.Trim());
    }
}
