namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>What the answers chosen in the form give.</summary>
/// <param name="CeilingFrom">The numbers of the questions whose answer has that ceiling, rising.</param>
public sealed record RiskTryOutOutcome(
    int Score, string ScoreProfile, string? Ceiling, IReadOnlyList<int> CeilingFrom, string WorkedOutProfile);

/// <summary>Back-office-advice "Try answers" (BO-A11). Written by the next step.</summary>
public static class RiskTryOut
{
    public static bool IsAnswered(RiskQuestionnaireForm form) => false;

    public static RiskTryOutOutcome? Outcome(RiskQuestionnaireForm form) => null;
}
