using System.Globalization;

namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-ledger: the wording and the number formats of the ledger check, the ledger repair and the close date.</summary>
public static class LedgerText
{
    public const string NoPeriodClosed = "No period is closed.";

    public const string WhoSetsTheCloseDate =
        "A firm administrator sets the close date in the Adviser Portal. It cannot be changed here.";

    /// <summary>BO-L2: "Closed through 2026-03-31 UTC.", or "No period is closed." for none.</summary>
    public static string CloseDate(DateOnly? closedThrough) =>
        closedThrough is { } date ? $"Closed through {Date(date)} UTC." : NoPeriodClosed;

    public static string Date(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Instant(DateTimeOffset at) => "";

    public static string Quantity(decimal quantity) => "";

    public static string Money(decimal amount, string currency) => "";

    public static string Figure(LedgerFigure figure, string currency) => "";

    public static string Difference(decimal? difference, string currency) => "";

    public static string FaultLabel(string kind) => "";

    public static string Fault(LedgerWalkFault fault) => "";

    public static string FaultSentence(string custodyMode) => "";

    public static string ReadLine(DateTimeOffset ledgerReadAt, LedgerCheckCounts counts) => "";

    public static string LeftOut(int legs) => "";
}
