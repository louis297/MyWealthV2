using System.Globalization;

namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-advice: the words of the pages of advice of a tenant. None of them says that a questionnaire or a
/// setting is a good one (BO-A16).</summary>
public static class AdviceText
{
    /// <summary>The member of <c>errors</c> of the group Assignments (tenants R33).</summary>
    public const string SettingsMember = "Advice";

    /// <summary>The member of <c>errors</c> of the group Review of advice (advice-review R34).</summary>
    public const string ReviewSettingsMember = "";

    public const string NeedsAdvice = "Assign a portfolio only on advice";

    public const string NeedsAdviceNote =
        "While this is on, a portfolio is assigned to an account only when the assignment names a recommendation for that account and that portfolio, from advice that is in force, was given within the months below, and was accepted by the customer. Assignments that exist are not touched, and no rebalance is stopped.";

    public const string Months = "Advice may be this many months old";

    /// <summary>BO-A14: under the new tenant form.</summary>
    public const string NewTenant =
        "A new tenant starts with the example risk questionnaire and with assignments that need no advice. Both are changed on its Advice page.";

    public const string ExampleNotice =
        "This firm still has the example questionnaire. It shows the shape. Nobody has tested whether it measures anything, and the firm should have its own.";

    public const string NoLongerCurrent =
        "This version is no longer the current one. The assessments that answered it still read by it.";

    public const string SetByAPerson = "Set by a person only";

    public const string ProfilesNote = "The first profile that has a score starts at 0, and the scores rise down the list.";

    public const string QuestionsNote =
        "The platform adds up the scores of the answers. An answer with a ceiling can only lower the profile; it never adds to the score.";

    public const string CeilingTakenOff = "The profile that was the ceiling of this answer was removed. The ceiling is None now.";

    public const string TryOutNote =
        "Worked out here, for the questions as you have them now. The platform works it out again when an adviser records an assessment.";

    public const string TryOutUnanswered = "Answer every question to see what the answers give.";

    public const string TryOutNotYet = "The profiles or the scores above need a change before the answers give anything.";

    public const string NotReady = "A part of the form needs a change before this can be saved. Each part says what.";

    public const string DroppedNames =
        "These portfolios name a risk profile that this version does not have. The name stays on the portfolio and is marked as no longer on the firm's list, until a person of the firm states its purpose again.";

    public const string Stale =
        "Someone wrote a new version while this form was open. Open the new version and make your change again.";

    /// <summary>BO-A3: asked before a Save that turns the setting on.</summary>
    public static string TurnOnQuestion(string tenant) =>
        $"Turn this on for {tenant}? From then the people of the firm can assign a portfolio only with advice. Check with the firm that it records its advice on the platform.";

    /// <summary>BO-A22: asked before a Save that newly ticks the last checkbox.</summary>
    public static string TurnOnAssignedWithoutAdviceQuestion(string tenant) => "";

    public static string Written(int version) =>
        $"Version {version} is now the firm's questionnaire. The assessments that exist are not changed.";

    /// <summary>BO-A5, BO-A6: "written 2026-12-23 02:13 UTC", or the example's words.</summary>
    public static string Origin(RiskQuestionnaireItem item) => item switch
    {
        { Starting: true } => "the example that comes with the platform",
        { CreatedAt: { } at } => WrittenAt(at),
        _ => ""
    };

    public const string StartingAssumptionsNotice =
        "This firm still has the starting assumptions. They are the rates that the regulations set for the yearly projection of a KiwiSaver member, and the firm should state its own.";

    public const string AssumptionsNoLongerCurrent =
        "This version is no longer the current one. The projections that used it still read by it.";

    public const string Inflation = "Inflation";

    public const string ContributionGrowth = "Growth of what a customer adds each year";

    public const string SpendingReturn = "Return while a sum is spent";

    public const string Returns = "Return a year, after fees and tax";

    public const string NoReturn = "No return: no projection can assume this profile";

    public const string LeftTheList = "No longer a risk profile of the firm";

    public const string Basis = "Where the firm takes its figures from";

    public const string BasisHint = "A customer reads this under a projection.";

    public const string ReturnsNote = "A profile with no percentage has no return, and no projection can assume it.";

    public static string AssumptionsWritten(int version) =>
        $"Version {version} is now the firm's projection assumptions. The projections of advice that was given are not changed.";

    /// <summary>BO-A17: "written 2026-12-23 02:13 UTC", or the words of the starting values.</summary>
    public static string Origin(ProjectionAssumptionsItem item) => item switch
    {
        { Starting: true } => "the starting values that come with the platform",
        { CreatedAt: { } at } => WrittenAt(at),
        _ => ""
    };

    public static string NotCarriedOver(IReadOnlyList<string> profiles) => profiles.Count == 1
        ? $"Not carried over, because the profile is no longer on the firm's list: {profiles[0]}."
        : $"Not carried over, because the profiles are no longer on the firm's list: {string.Join(", ", profiles)}.";

    /// <summary>"3.25 %", without trailing zeros.</summary>
    public static string Percent(decimal percent) => $"{percent.ToString("0.##", CultureInfo.InvariantCulture)} %";

    private static string WrittenAt(DateTimeOffset at) =>
        $"written {at.ToUniversalTime().ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture)}";

    /// <summary>The kind of a question in words (risk-profiles R10).</summary>
    public static string Kind(string kind) => kind switch
    {
        RiskQuestionItem.Tolerance => "Counts towards the score",
        RiskQuestionItem.Capacity => "Can lower the profile",
        _ => kind
    };

    public static string ScoreFrom(int? score) => score?.ToString(CultureInfo.InvariantCulture) ?? SetByAPerson;

    public static string Scores(int lowest, int highest) => $"The lowest possible score is {lowest} and the highest is {highest}.";

    /// <summary>"question 8", or "questions 8, 9 and 10".</summary>
    public static string Questions(IReadOnlyList<int> numbers) => numbers.Count switch
    {
        0 => "",
        1 => $"question {numbers[0]}",
        _ => $"questions {string.Join(", ", numbers.Take(numbers.Count - 1))} and {numbers[^1]}"
    };
}
