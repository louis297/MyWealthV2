using System.Globalization;
using System.Text.Json;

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

    public const string NotKnown = "Not known";

    public const string None = "—";

    public const string Agrees = "The ledger agrees: no holding differs and no cash balance was below 0.";

    public const string NoCashBelowZero = "No cash balance was below 0.";

    public const string CashNote =
        "A ledger repair does not change cash. The firm corrects the history, for example by entering the deposit that is missing before that step.";

    public const string CostDiffers = "Cost differs";

    public const string RowDiffers = "Holdings row differs from the legs";

    public const string NoRow = "No row";

    /// <summary>Every time of this host: UTC, <c>yyyy-MM-dd HH:mm UTC</c> (back-office BO18).</summary>
    public static string Instant(DateTimeOffset at) =>
        at.ToUniversalTime().ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);

    /// <summary>Back-office-managed-funds BO-F10: the name of an Account, with its fund on an account of a managed fund.</summary>
    public static string Account(LedgerAccountRef account) =>
        account.ManagedFundId is null ? account.Name : $"{account.Name} (fund account of {account.ManagedFundName})";

    /// <summary>Up to 8 decimal places, no trailing zeros, no thousands separator.</summary>
    public static string Quantity(decimal quantity) => quantity.ToString("0.########", CultureInfo.InvariantCulture);

    /// <summary>A cost or a cash amount: 2 to 4 decimal places, with the currency.</summary>
    public static string Money(decimal amount, string currency) =>
        $"{amount.ToString("0.00##", CultureInfo.InvariantCulture)} {currency}";

    /// <summary>A cost that may be unknown: "Not known" for null.</summary>
    public static string Cost(decimal? cost, string currency) => cost is { } value ? Money(value, currency) : NotKnown;

    /// <summary>A figure pair: quantity, a slash, cost.</summary>
    public static string Figure(LedgerFigure figure, string currency) => $"{Quantity(figure.Quantity)} / {Cost(figure.Cost, currency)}";

    /// <summary><c>costDifference</c>: above 0 too high, below 0 too low.</summary>
    public static string Difference(decimal? difference, string currency) => difference switch
    {
        null => None,
        > 0 => $"{Money(difference.Value, currency)} too high",
        < 0 => $"{Money(-difference.Value, currency)} too low",
        _ => Money(0m, currency)
    };

    public static string FaultLabel(string kind) => kind switch
    {
        "ReleaseFromNothing" => "A sale or a transfer out with nothing held",
        "NegativeQuantity" => "The quantity is below 0",
        "NegativeCost" => "The cost is below 0",
        "CostWithoutQuantity" => "Cost is left with no quantity",
        _ => kind
    };

    public static string Fault(LedgerWalkFault fault) => $"Fault at step {fault.Sequence}: {FaultLabel(fault.Kind)}";

    /// <summary>Under a holding with a fault (ledger-check R21).</summary>
    public static string FaultSentence(string custodyMode) =>
        "A ledger repair cannot rebuild this holding. " + (custodyMode == "Custodial"
            ? "A fault on a Custodial account is not expected. Report it."
            : "The firm corrects the history first: it reverses the transaction at the fault, or enters the one that is missing before it.");

    public static string ReadLine(DateTimeOffset ledgerReadAt, LedgerCheckCounts counts) =>
        $"Read {Instant(ledgerReadAt)}. {Count(counts.Holdings, "holding")} and {Count(counts.Accounts, "account")} walked. "
        + $"{Count(counts.UnitRegisters, "unit register")} compared.";

    /// <summary>Back-office-managed-funds BO-F11: over the accounts whose units on a register are not the units they hold.</summary>
    public const string UnitRegistersNote =
        "The unit register of a fund and the holdings of its unit do not agree for these accounts. The price of the fund is held while they differ. Repair does not take these.";

    public static string LeftOut(int legs) =>
        legs == 1
            ? "1 leg of a reversed transaction and its reversal is left out of the walk."
            : $"{legs} legs of a reversed transaction and its reversal are left out of the walk.";

    public const string CheckNotFound = "The tenant or the account was not found.";

    public const string CashInClosedPeriod =
        "In the closed period. It cannot be corrected until a firm administrator moves the close date back.";

    /// <summary>A step is booked in the closed period when it is before 00:00 UTC of the day after the close date
    /// (period-close R5, R31).</summary>
    public static bool IsInClosedPeriod(DateTimeOffset bookedAt, DateOnly? closedThrough) =>
        closedThrough is { } date
        && bookedAt < new DateTimeOffset(date.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

    /// <summary>The close date line of the Ledger check page (period-close R26).</summary>
    public static string CloseDateLine(DateOnly closedThrough) =>
        $"{CloseDate(closedThrough)} A ledger repair is not stopped by the close date: a sale in the closed period whose stored cost already differs is restated too.";

    /// <summary>A fault booked in the closed period (period-close R27).</summary>
    public static string FaultInClosedPeriod(DateOnly closedThrough) =>
        $"The fault is in the closed period (closed through {Date(closedThrough)} UTC). It cannot be corrected until a firm administrator moves the close date back.";

    /// <summary>The message of a 400 or a 404: the first validation error, else the detail, else the title, else the body.</summary>
    public static string Problem(PlatformApiException exception)
    {
        var first = ValidationErrors.From(exception).Values.FirstOrDefault();
        if (first is not null)
        {
            return first;
        }

        try
        {
            using var document = JsonDocument.Parse(exception.Message);
            if (document.RootElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var name in new[] { "detail", "title" })
                {
                    if (document.RootElement.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
                        && value.GetString() is { Length: > 0 } text)
                    {
                        return text;
                    }
                }
            }
        }
        catch (JsonException)
        {
        }

        return exception.Message;
    }

    public const string NoRecord = "No ledger replay has changed the ledger of this tenant.";

    public const string NoRecordForFilter = "No ledger replay for this filter.";

    public const string RecordsNotFound = "The tenant, the account or the instrument was not found.";

    /// <summary>The cause of a ledger replay record (ledger-replay R20).</summary>
    public static string Cause(string cause) => cause switch
    {
        "Repair" => "Ledger repair",
        _ => cause
    };

    public const string RecordNotFound = "This record was not found.";

    public const string NoLegRestated = "No leg was restated. The Holdings row was written again from the legs.";

    /// <summary>The cause of a record, with the Transaction that caused it: "Entry, transaction &lt;id&gt;".</summary>
    public static string Cause(string cause, Guid? causeTransactionId) =>
        causeTransactionId is { } transaction ? $"{Cause(cause)}, transaction {transaction}" : Cause(cause);

    /// <summary>A record with no person is one that a flow caused.</summary>
    public static string RanBy(LedgerReplayPerson? person) => person?.Name ?? "The platform";

    private static string Count(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";
}
