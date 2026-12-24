namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-disclosure BO-DS15: where a refused write of a statement is shown.</summary>
public sealed record DisclosureWriteRefusal(bool IsStale, IReadOnlyDictionary<string, string> AtParts, string? Other)
{
    public static DisclosureWriteRefusal From(PlatformApiException exception) => new(false, new Dictionary<string, string>(), null);
}
