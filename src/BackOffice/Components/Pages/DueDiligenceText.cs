using System.Globalization;

namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-due-diligence: the wording of the due diligence settings and of the providers page.</summary>
public static class DueDiligenceText
{
    public const string NoCheckSentYet = "No check sent yet";

    /// <summary>S1: the line under the heading; "tenant page" is a link.</summary>
    public const string WhoDecidesBefore = "Who decides on due diligence in this firm is set on the ";
    public const string WhoDecidesLink = "tenant page";
    public const string WhoDecidesAfter = ", under Compliance.";

    /// <summary>S7: said after the starting line of every group.</summary>
    public const string StartingNote = "Starting values, not rules of law. The numbers are the firm's.";

    /// <summary>BO-D17: under the new tenant form.</summary>
    public const string NewTenant =
        "A new tenant starts with no screening provider and no identity check provider, and with the starting values of the other due diligence settings. Set them under Due diligence once the tenant is made.";

    public static readonly IReadOnlyList<string> ScreeningSentences =
    [
        "A change holds for the next screening that is asked for. A screening that waits for its answer stays with the provider it was asked of."
    ];

    public const string ScreeningStarting = "A new tenant starts with no provider, an approval that waits, and 30 days.";

    public static readonly IReadOnlyList<string> IdentityCheckSentences =
    [
        "With no provider, people of the firm cannot ask for an identity check on the platform. They record an electronic check that was made elsewhere as a source they type.",
        "A check that waits for its answer stays with the provider it was asked of."
    ];

    public const string IdentityChecksStarting = "A new tenant starts with no provider.";

    public static readonly IReadOnlyList<string> RiskRatingSentences =
    [
        "An approval keeps the name and the band it was given. A change here changes no decision that was made.",
        "The band of a rating gives the numbers of the monitoring rules below. The months are read at each review check."
    ];

    public const string RiskRatingsStarting =
        "A new tenant starts with Low, Medium and High, each with its own band; High needs the enhanced level; no scheduled review for Low, every 24 months for Medium and every 12 for High.";

    public static readonly IReadOnlyList<string> ReviewSentences =
    [
        "When a record has an interval from its rating and this one, the shorter is used.",
        "The review check runs every day and reads these settings then. A shorter interval makes records due at the next check. A longer or an empty one closes no reason that is open. A change that is taken off raises no new reason and closes none.",
        "A match after the approval, withdrawn evidence, a rating that left the list, an alert closed as not explained and an ended reliance arrangement raise a reason whatever is set here."
    ];

    public const string ReviewStarting = "A new tenant starts with both changes and 12 months.";

    public static readonly IReadOnlyList<string> MonitoringSentences =
    [
        "The band is that of the risk rating a customer was approved with. A customer with no approved record is watched with the numbers of High.",
        "The check runs every 15 minutes and reads these settings then. A fact that was already checked is not checked again, and an alert keeps the numbers it was raised with.",
        "Advisers of the firm do not read these numbers."
    ];

    public const string MonitoringStarting =
        "A new tenant starts with all five rules; 200, 150 and 100 percent; 7, 14 and 30 days; 50 percent; 7, 14 and 30 days.";

    public static readonly IReadOnlyList<string> RecordKeepingSentences =
    [
        "The platform takes no number of years below 5.",
        "Both numbers are read each time a page, a due diligence file or the register is made. A change moves the keep-until day of every customer whose relationship has ended, and writes nothing. Nothing is removed on that day.",
        "A record that is overdue is said so on the due diligence file and in the register. Nothing stops because of it."
    ];

    public const string RecordKeepingStarting = "A new tenant starts with 5 years and 30 days.";

    /// <summary>S7: the starting line of a group with the note.</summary>
    public static string Starting(string line) => $"{line} {StartingNote}";

    /// <summary>BO-D18: the "Checks" column of a provider connection. A failure later than the last answer, or with no
    /// answer, is failing; times are worded as BO18.</summary>
    public static string Checks(ProviderChecksItem? checks)
    {
        if (checks is null)
        {
            return NoCheckSentYet;
        }

        if (checks.LastFailedAt is { } failedAt && (checks.LastSucceededAt is not { } succeeded || failedAt > succeeded))
        {
            return $"Failing since {Instant(failedAt)}: {FailureLabel(checks.LastFailure)}";
        }

        return checks.LastSucceededAt is { } at ? $"Last answered {Instant(at)}" : NoCheckSentYet;
    }

    /// <summary>BO-D18: the label of a failure of a provider; any other name is shown as it came.</summary>
    public static string FailureLabel(string? failure) => failure switch
    {
        "Unreachable" => "Provider not reachable",
        "Timeout" => "Provider did not answer in time",
        "Unauthorized" => "Provider refused the key",
        "Unavailable" => "Provider unavailable",
        "BadResponse" => "Answer not understood",
        "InvalidAnswer" => "Answer cannot be stored",
        _ => failure ?? ""
    };

    /// <summary>BO-D18: "&lt;countryName&gt; (&lt;country&gt;)", or the code alone.</summary>
    public static string Country(string country, string? countryName) =>
        string.IsNullOrEmpty(countryName) ? country : $"{countryName} ({country})";

    private static string Instant(DateTimeOffset at) =>
        at.ToUniversalTime().ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);
}
