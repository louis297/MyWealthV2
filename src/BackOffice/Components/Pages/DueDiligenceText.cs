using System.Globalization;

namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-due-diligence: the wording of the due diligence settings and of the providers page.</summary>
public static class DueDiligenceText
{
    public const string NoCheckSentYet = "No check sent yet";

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
