using System.Globalization;

namespace MyWealthV2.Simulator.IdentityChecks;

/// <summary>Due-diligence-identity-checks R38: one result of an answer, one per source.</summary>
public sealed record IdentityCheckResult(string Source, string Name, string DateOfBirth, string Document, string? Detail);

/// <summary>R38: the answer of a check.</summary>
public sealed record IdentityCheckAnswer(string Reference, IReadOnlyList<IdentityCheckResult> Results);

/// <summary>R38: the document of a check, as it was sent.</summary>
public sealed record IdentityCheckDocument(string Type, string IssuingCountry, string Number, DateOnly? ExpiryDate);

/// <summary>Due-diligence-identity-checks R36, R38, R39: the field rules of the provider, and how a source answers.</summary>
public static class IdentityCheckRules
{
    public const int NameMaxLength = 100;
    public const int SourceMaxLength = 200;
    public const int DetailMaxLength = 500;
    public const int DocumentTypeMaxLength = 50;
    public const int DocumentNumberMaxLength = 50;
    public const int CheckIdMaxLength = 100;
    public const int MaxResults = 10;

    /// <summary>Trimmed, or null when nothing is left.</summary>
    public static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    public static bool IsText(string? text, int maxLength, bool required) =>
        Clean(text) is { } value ? value.Length <= maxLength : !required;

    /// <summary>Two upper-case letters.</summary>
    public static bool IsCountry(string? country) =>
        country is { Length: 2 } && country.All(letter => letter is >= 'A' and <= 'Z');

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

    /// <summary>R36: a document is a type, a country and a number together, or none of them.</summary>
    public static bool IsDocument(string? type, string? country, string? number) =>
        (Clean(type) is null && Clean(country) is null && Clean(number) is null)
        || (IsText(type, DocumentTypeMaxLength, required: true)
            && IsCountry(Clean(country))
            && IsText(number, DocumentNumberMaxLength, required: true));

    /// <summary>R39: names compared without regard to case, after trimming, with runs of spaces read as one.</summary>
    public static string Key(string name) =>
        string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).ToUpperInvariant();

    /// <summary>R39: a document number compared by its letters and digits in upper case.</summary>
    public static string NumberKey(string number) => new string(number.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

    /// <summary>R40: the number masked to its last four characters.</summary>
    public static string Mask(string number)
    {
        var key = NumberKey(number);
        return "****" + (key.Length <= 4 ? key : key[^4..]);
    }

    /// <summary>R39: the family names fit, and the record has no first name or the same one. Middle names are not
    /// compared.</summary>
    public static bool NamesFit(IdentityRecord record, string? firstName, string familyName) =>
        Key(record.FamilyName) == Key(familyName)
        && (record.FirstName is null || (firstName is not null && Key(record.FirstName) == Key(firstName)));

    /// <summary>R38, R39: one result per source, sorted by the source's name, at most 10.</summary>
    public static IReadOnlyList<IdentityCheckResult> Results(
        IReadOnlyList<IdentityRecord> records,
        string? firstName,
        string familyName,
        DateOnly dateOfBirth,
        IdentityCheckDocument? document) =>
        records
            .GroupBy(record => record.Source, StringComparer.Ordinal)
            .OrderBy(source => source.Key, StringComparer.Ordinal)
            .Take(MaxResults)
            .Select(source => ResultOf(source.Key, source.OrderBy(record => record.Id).ToList(), firstName, familyName, dateOfBirth, document))
            .ToList();

    private static IdentityCheckResult ResultOf(
        string source,
        IReadOnlyList<IdentityRecord> records,
        string? firstName,
        string familyName,
        DateOnly dateOfBirth,
        IdentityCheckDocument? document)
    {
        var withDocument = document is null
            ? []
            : records.Where(record => record.DocumentType is { } type
                                      && string.Equals(type, document.Type, StringComparison.OrdinalIgnoreCase)
                                      && record.IssuingCountry == document.IssuingCountry)
                .ToList();
        var sameNumber = document is null
            ? null
            : withDocument.FirstOrDefault(record => NumberKey(record.DocumentNumber!) == NumberKey(document.Number));
        var documentOutcome = withDocument.Count == 0
            ? IdentityOutcome.NotChecked
            : sameNumber is not null ? IdentityOutcome.Matched : IdentityOutcome.NotMatched;
        var candidate = sameNumber
                        ?? records.Where(record => NamesFit(record, firstName, familyName))
                            .OrderBy(record => record.DateOfBirth == dateOfBirth ? 0 : 1)
                            .FirstOrDefault();
        var name = candidate is not null && NamesFit(candidate, firstName, familyName) ? IdentityOutcome.Matched : IdentityOutcome.NotMatched;
        var birth = candidate is null
            ? IdentityOutcome.NotChecked
            : candidate.DateOfBirth == dateOfBirth ? IdentityOutcome.Matched : IdentityOutcome.NotMatched;
        return new IdentityCheckResult(source, name.ToString(), birth.ToString(), documentOutcome.ToString(), candidate?.Detail);
    }
}
