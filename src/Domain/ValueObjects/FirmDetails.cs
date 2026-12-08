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

    /// <summary>The lines of the address, none when it is not set.</summary>
    public IReadOnlyList<string> AddressLines => Address is null ? [] : Address.Split('\n');

    /// <summary>R29: the first reason the four texts cannot be firm details, or null when they can.</summary>
    public static string? Refusal(string? name, string? address, string? contact, string? note) =>
        OneLine("name", name, NameMaxLength)
        ?? AddressRefusal(address)
        ?? OneLine("contact", contact, ContactMaxLength)
        ?? OneLine("note", note, NoteMaxLength);

    /// <summary>R29: trims each text, turns an empty one into none, and refuses what <see cref="Refusal"/> refuses.</summary>
    public static FirmDetails Create(string? name, string? address, string? contact, string? note)
    {
        if (Refusal(name, address, contact, note) is { } refusal)
        {
            throw new DomainException(refusal);
        }

        return new FirmDetails(Clean(name), CleanAddress(address), Clean(contact), Clean(note));
    }

    private static string? OneLine(string member, string? text, int maxLength)
    {
        var clean = Clean(text);
        if (clean is null)
        {
            return null;
        }

        if (clean.Contains('\n') || clean.Contains('\r'))
        {
            return $"{member} must be one line.";
        }

        return clean.Length > maxLength ? $"{member} must be at most {maxLength} characters." : null;
    }

    private static string? AddressRefusal(string? address)
    {
        var clean = CleanAddress(address);
        if (clean is null)
        {
            return null;
        }

        if (clean.Length > AddressMaxLength)
        {
            return $"address must be at most {AddressMaxLength} characters.";
        }

        return clean.Split('\n').Length > AddressMaxLines ? $"address must have at most {AddressMaxLines} lines." : null;
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>Line feeds only, each line trimmed, and the address trimmed as a whole.</summary>
    private static string? CleanAddress(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            return null;
        }

        var lines = address.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Select(line => line.Trim());
        return string.Join('\n', lines).Trim('\n', ' ');
    }
}
