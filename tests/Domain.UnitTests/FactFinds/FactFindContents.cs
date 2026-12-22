using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.FactFinds;

namespace MyWealthV2.Domain.UnitTests.FactFinds;

/// <summary>The parts of a fact find for the tests, after the worked example of fact-finds §1.1.</summary>
internal static class FactFindContents
{
    public static readonly DateOnly Day = new(2026, 12, 23);

    public static FactFindContent Of(
        FactFindSituation? situation = null,
        FactFindText? needs = null,
        FactFindText? experience = null,
        FactFindGoals? goals = null) => new(situation, needs, experience, goals);

    public static FactFindSituation Situation(params FactFindLineEntry[] lines) => new(Day, lines, null, null);

    public static FactFindLineEntry Line(
        FactFindLineKind? kind = FactFindLineKind.Income,
        string? name = "Salary",
        decimal? amount = 95000m,
        string? currency = "NZD") => new(kind, name, amount, currency);

    public static FactFindText Text(string? text = "Long term.") => new(Day, text);

    public static FactFindGoals Goals(params FactFindGoalEntry[] items) => new(Day, items);

    public static FactFindGoalEntry Goal(
        string? name = "Retire at 65",
        Guid? id = null,
        FactFindAmount? amount = null,
        DateOnly? targetDate = null,
        GoalImportance? importance = GoalImportance.Essential) => new(id, name, amount, targetDate, importance);
}
