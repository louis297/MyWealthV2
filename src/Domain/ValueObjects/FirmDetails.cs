using MyWealthV2.Domain.Exceptions;

namespace MyWealthV2.Domain.ValueObjects;

/// <summary>
/// Customer-statement R29: the lines a document for a Customer prints about the firm. Four optional texts: a name to
/// print, an address of at most 4 lines, a contact line and one free line. A text is set or none, never empty.
/// </summary>
public sealed record FirmDetails(string? Name, string? Address, string? Contact, string? Note)
{
    public const int NameMaxLength = 200;
    public const int AddressMaxLength = 400;
    public const int AddressMaxLines = 4;
    public const int ContactMaxLength = 200;
    public const int NoteMaxLength = 200;

    /// <summary>No firm detail set: a document prints the Tenant's name (R31).</summary>
    public static FirmDetails None { get; } = new(null, null, null, null);

    public bool IsEmpty => Name is null && Address is null && Contact is null && Note is null;

    /// <summary>R29: the first reason the four texts cannot be firm details, or null when they can.</summary>
    public static string? Refusal(string? name, string? address, string? contact, string? note) => null;

    /// <summary>R29: trims each text, turns an empty one into none, and refuses what <see cref="Refusal"/> refuses.</summary>
    public static FirmDetails Create(string? name, string? address, string? contact, string? note) =>
        new(name, address, contact, note);
}
