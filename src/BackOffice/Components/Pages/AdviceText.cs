using System.Globalization;

namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-advice: the words of the pages of advice of a tenant. None of them says that a questionnaire or a
/// setting is a good one (BO-A16).</summary>
public static class AdviceText
{
    /// <summary>BO-A14: under the new tenant form.</summary>
    public const string NewTenant =
        "A new tenant starts with the example risk questionnaire and with assignments that need no advice. Both are changed on its Advice page.";

    public const string ExampleNotice =
        "This firm still has the example questionnaire. It shows the shape. Nobody has tested whether it measures anything, and the firm should have its own.";

    public const string NoLongerCurrent =
        "This version is no longer the current one. The assessments that answered it still read by it.";

    public const string SetByAPerson = "Set by a person only";

    /// <summary>BO-A5, BO-A6: "written 2026-12-23 02:13 UTC", or the example's words.</summary>
    public static string Origin(RiskQuestionnaireItem item) => item switch
    {
        { Starting: true } => "the example that comes with the platform",
        { CreatedAt: { } at } => $"written {at.ToUniversalTime().ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture)}",
        _ => ""
    };

    /// <summary>The kind of a question in words (risk-profiles R10).</summary>
    public static string Kind(string kind) => kind switch
    {
        RiskQuestionItem.Tolerance => "Counts towards the score",
        RiskQuestionItem.Capacity => "Can lower the profile",
        _ => kind
    };

    public static string ScoreFrom(int? score) => score?.ToString(CultureInfo.InvariantCulture) ?? SetByAPerson;

    public static string Scores(int lowest, int highest) => $"The lowest possible score is {lowest} and the highest is {highest}.";
}
