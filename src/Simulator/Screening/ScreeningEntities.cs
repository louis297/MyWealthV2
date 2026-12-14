using System.Globalization;

namespace MyWealthV2.Simulator.Screening;

/// <summary>Due-diligence-screening R47: the list an entry is on.</summary>
public enum ScreeningEntryKind
{
    PoliticallyExposedPerson = 0,
    Sanctions = 1
}

/// <summary>Due-diligence-screening R51: whether the provider answers.</summary>
public enum ScreeningMode
{
    Answer = 0,
    Unavailable = 1
}

/// <summary>
/// Due-diligence-screening R47: an entry of a list the operator fills. It is not changed: the operator removes it and adds
/// another, with another id. Every entry is an invented person (R55).
/// </summary>
public sealed class ScreeningEntry
{
    private ScreeningEntry()
    {
    }

    public long Id { get; private set; }

    public string EntryId { get; private set; } = null!;

    public ScreeningEntryKind Kind { get; private set; }

    public string? FirstName { get; private set; }

    public string FamilyName { get; private set; } = null!;

    public DateOnly? DateOfBirth { get; private set; }

    public string? Country { get; private set; }

    public string ListName { get; private set; } = null!;

    public string? Detail { get; private set; }

    public DateTimeOffset AddedAt { get; private set; }

    public DateTimeOffset? RemovedAt { get; private set; }

    /// <summary>R49: the name a hit carries.</summary>
    public string Name => FirstName is null ? FamilyName : $"{FirstName} {FamilyName}";

    /// <summary>R52: <c>{WorldId:N}-SE{n}</c>.</summary>
    public static string IdOf(Guid worldId, int number) => $"{worldId:N}-SE{number.ToString(CultureInfo.InvariantCulture)}";

    public static ScreeningEntry Add(
        string entryId,
        ScreeningEntryKind kind,
        string? firstName,
        string familyName,
        DateOnly? dateOfBirth,
        string? country,
        string listName,
        string? detail,
        DateTimeOffset at) => new()
    {
        EntryId = entryId,
        Kind = kind,
        FirstName = firstName,
        FamilyName = familyName,
        DateOfBirth = dateOfBirth,
        Country = country,
        ListName = listName,
        Detail = detail,
        AddedAt = at
    };

    public void Remove(DateTimeOffset at) => RemovedAt = at;
}

/// <summary>
/// Due-diligence-screening R49, R50: a check the provider answered, stored with its answer, so that the same check is
/// answered the same way. It keeps the names it was asked about, as a real provider would; a reset removes them (R55).
/// </summary>
public sealed class ScreeningCheck
{
    private ScreeningCheck()
    {
    }

    public long Id { get; private set; }

    public string CheckId { get; private set; } = null!;

    public string? FirstName { get; private set; }

    public string? MiddleNames { get; private set; }

    public string FamilyName { get; private set; } = null!;

    public DateOnly DateOfBirth { get; private set; }

    public string Reference { get; private set; } = null!;

    public string Answer { get; private set; } = null!;

    public DateTimeOffset ReceivedAt { get; private set; }

    public DateTimeOffset SimulatorAt { get; private set; }

    /// <summary>R52: <c>{WorldId:N}-SC{n}</c>.</summary>
    public static string ReferenceOf(Guid worldId, int number) => $"{worldId:N}-SC{number.ToString(CultureInfo.InvariantCulture)}";

    public static ScreeningCheck Answered(
        string checkId,
        string? firstName,
        string? middleNames,
        string familyName,
        DateOnly dateOfBirth,
        string reference,
        string answer,
        DateTimeOffset receivedAt,
        DateTimeOffset simulatorAt) => new()
    {
        CheckId = checkId,
        FirstName = firstName,
        MiddleNames = middleNames,
        FamilyName = familyName,
        DateOfBirth = dateOfBirth,
        Reference = reference,
        Answer = answer,
        ReceivedAt = receivedAt,
        SimulatorAt = simulatorAt
    };

    /// <summary>R50: the same check: the same name fields and date of birth.</summary>
    public bool SameAs(string? firstName, string? middleNames, string familyName, DateOnly dateOfBirth) =>
        FirstName == firstName && MiddleNames == middleNames && FamilyName == familyName && DateOfBirth == dateOfBirth;
}

/// <summary>Due-diligence-screening R51: the one row of the provider's settings.</summary>
public sealed class ScreeningSettings
{
    public const int SingletonId = 1;

    private ScreeningSettings()
    {
    }

    public int Id { get; private set; } = SingletonId;

    public ScreeningMode Mode { get; private set; }

    public void SetMode(ScreeningMode mode) => Mode = mode;
}

/// <summary>Due-diligence-screening R47, R49: the field rules of the provider, and how it compares names.</summary>
public static class ScreeningRules
{
    public const int NameMaxLength = 100;
    public const int ListNameMaxLength = 200;
    public const int DetailMaxLength = 1000;
    public const int CheckIdMaxLength = 100;
    public const int MaxHits = 50;

    /// <summary>Trimmed, or null when nothing is left.</summary>
    public static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    public static bool IsName(string? text, bool required) =>
        Clean(text) is { } value ? value.Length <= NameMaxLength : !required;

    public static bool IsText(string? text, int maxLength, bool required) =>
        Clean(text) is { } value ? value.Length <= maxLength : !required;

    /// <summary>Two upper-case letters, or none.</summary>
    public static bool IsCountry(string? country) =>
        country is null || (country.Length == 2 && country.All(letter => letter is >= 'A' and <= 'Z'));

    /// <summary>A day as <c>yyyy-MM-dd</c>, or none when <paramref name="text"/> is null.</summary>
    public static bool TryParseDay(string? text, out DateOnly? day)
    {
        day = null;
        if (text is null)
        {
            return true;
        }

        if (!DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            return false;
        }

        day = parsed;
        return true;
    }

    public static bool TryParseKind(string? kind, out ScreeningEntryKind parsed) =>
        Enum.TryParse(kind, ignoreCase: false, out parsed) && Enum.IsDefined(parsed) && kind == parsed.ToString();

    /// <summary>R49: names compared without regard to case, after trimming, with runs of spaces read as one.</summary>
    public static string Key(string name) =>
        string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).ToUpperInvariant();

    /// <summary>R49: an entry matches when its family name equals the check's, and it has no first name or the same
    /// one. Middle names are not compared.</summary>
    public static bool Matches(ScreeningEntry entry, string? firstName, string familyName) =>
        Key(entry.FamilyName) == Key(familyName)
        && (entry.FirstName is null || (firstName is not null && Key(entry.FirstName) == Key(firstName)));

    /// <summary>R49: 100 when the dates of birth are equal, 70 when the entry has none, 40 when they differ.</summary>
    public static int Score(ScreeningEntry entry, DateOnly dateOfBirth) =>
        entry.DateOfBirth is not { } day ? 70 : day == dateOfBirth ? 100 : 40;
}
