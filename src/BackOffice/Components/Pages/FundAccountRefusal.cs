namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-managed-funds BO-F4, BO-F5: where a refused new account of a fund is shown: at the fields of the form by their
/// key in <c>errors</c>, and over the form.</summary>
public sealed record FundAccountRefusal(IReadOnlyDictionary<string, string> AtFields, string? OverForm)
{
    public static readonly FundAccountRefusal None = new(new Dictionary<string, string>(), null);

    public static FundAccountRefusal From(PlatformApiException exception, IReadOnlyCollection<string> fields) => None;
}
