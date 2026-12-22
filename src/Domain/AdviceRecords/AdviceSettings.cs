using MyWealthV2.Domain.Exceptions;

namespace MyWealthV2.Domain.AdviceRecords;

/// <summary>
/// Advice-assignments R12: the advice settings of a Tenant. Whether a portfolio is assigned only on advice, and how many
/// months old that advice may be (R13).
/// </summary>
public sealed record AdviceSettings
{
    public const int MonthsMax = 120;

    public const string ShapeMessage =
        "Advice must give assignmentNeedsAdvice as true or false and adviceMonths as a whole number from 1 to 120.";

    private AdviceSettings(bool assignmentNeedsAdvice, int adviceMonths)
    {
        AssignmentNeedsAdvice = assignmentNeedsAdvice;
        AdviceMonths = adviceMonths;
    }

    public bool AssignmentNeedsAdvice { get; }

    public int AdviceMonths { get; }

    /// <summary>R12: off, and 12 months. Starting values, not rules of law.</summary>
    public static AdviceSettings Starting { get; } = new(false, 12);

    /// <summary>R12: 1 to 120 months.</summary>
    public static AdviceSettings Create(bool assignmentNeedsAdvice, int adviceMonths) =>
        adviceMonths is < 1 or > MonthsMax
            ? throw new DomainException(ShapeMessage)
            : new AdviceSettings(assignmentNeedsAdvice, adviceMonths);
}
