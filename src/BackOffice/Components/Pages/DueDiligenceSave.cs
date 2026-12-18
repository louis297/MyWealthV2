namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-due-diligence S4: where a refused Save is shown: at its group, or above the groups.</summary>
public sealed record SaveRefusal(string? AtGroup, string? AboveGroups);

/// <summary>Back-office-due-diligence S3, S4 (BO-D2, BO-D3): the words of a Save and where a refusal goes.</summary>
public static class DueDiligenceSave
{
    public const string Saved = "Saved.";

    public const string Changed = "This tenant changed. Reload the page.";

    /// <summary>The members of <c>errors</c> of each group (tenants R25 to R30).</summary>
    public const string RiskRatings = "RiskRatings";
    public const string Review = "Review";
    public const string Screening = "Screening";
    public const string IdentityChecks = "IdentityChecks";
    public const string Monitoring = "Monitoring";
    public const string RecordKeeping = "RecordKeeping";

    /// <summary>A 400 at the group's own member goes to the group with the server's sentence; a 409 and any other
    /// failure go above the groups.</summary>
    public static SaveRefusal Refusal(PlatformApiException exception, string member)
    {
        if (exception.Status == 409)
        {
            return new SaveRefusal(null, Changed);
        }

        return ValidationErrors.From(exception).TryGetValue(member, out var message)
            ? new SaveRefusal(message, null)
            : new SaveRefusal(null, exception.Message);
    }
}
