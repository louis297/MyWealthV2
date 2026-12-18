namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-due-diligence: the wording of the due diligence settings and of the providers page.</summary>
public static class DueDiligenceText
{
    /// <summary>BO-D18: the "Checks" column of a provider connection.</summary>
    public static string Checks(ProviderChecksItem? checks) => "";

    /// <summary>BO-D18: the label of a failure of a provider.</summary>
    public static string FailureLabel(string? failure) => "";

    /// <summary>BO-D18: "&lt;countryName&gt; (&lt;country&gt;)", or the code alone.</summary>
    public static string Country(string country, string? countryName) => "";
}
