namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>BO37, BO38: the words of the pages of compliance officers.</summary>
public static class ComplianceOfficerText
{
    /// <summary>BO38: under the create form.</summary>
    public const string FirstPassword = "You choose the first password. Ask the person to change it at the first sign-in.";

    /// <summary>BO37: what the detail page shows for a refused write: the server's sentence of a 400, such as the one of
    /// the last active officer of a tenant that reserves compliance, or the sentence of a stale row version.</summary>
    public static string Refusal(PlatformApiException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        if (exception.Status == 409)
        {
            return "This compliance officer changed. Reload the page.";
        }

        return ValidationErrors.From(exception).Values.FirstOrDefault() ?? exception.Message;
    }
}
