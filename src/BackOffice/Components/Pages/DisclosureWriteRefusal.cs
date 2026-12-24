namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-disclosure BO-DS15: where a refused write of a statement is shown: that another version was written, at the
/// parts of the form by their key in <c>errors</c>, or over the buttons.</summary>
public sealed record DisclosureWriteRefusal(bool IsStale, IReadOnlyDictionary<string, string> AtParts, string? Other)
{
    public const string Sections = "Sections";
    public const string MaterialChanges = "MaterialChanges";
    public const string ChangeNote = "ChangeNote";

    public static DisclosureWriteRefusal From(PlatformApiException exception)
    {
        var atParts = ValidationErrors.From(exception)
            .Where(refusal => new[] { Sections, MaterialChanges, ChangeNote }.Contains(refusal.Key, StringComparer.OrdinalIgnoreCase))
            .ToDictionary(StringComparer.OrdinalIgnoreCase);
        var isStale = exception.Status == 409;
        return new DisclosureWriteRefusal(isStale, atParts, isStale || atParts.Count > 0 ? null : exception.Message);
    }
}
