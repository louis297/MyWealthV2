namespace MyWealthV2.Domain.DueDiligence;

/// <summary>
/// Due-diligence-records §4.3: the particulars of a person, as a party of a submission holds them. Each part may be
/// <c>null</c>, "not provided yet"; a string that is empty after trimming is <c>null</c>.
/// </summary>
public sealed class PersonParticulars : ValueObject
{
    public const int NameMaxLength = 100;

    public const string MiddleNamesNeedFirstNameMessage = "MiddleNames needs FirstName.";

    public const string DateOfBirthMessage = "DateOfBirth must be a date from 1900-01-01 to today.";

    public static readonly DateOnly EarliestDateOfBirth = new(1900, 1, 1);

    private PersonParticulars(
        string? firstName,
        string? middleNames,
        string? familyName,
        DateOnly? dateOfBirth,
        Address? address)
    {
        FirstName = firstName;
        MiddleNames = middleNames;
        FamilyName = familyName;
        DateOfBirth = dateOfBirth;
        Address = address;
    }

    /// <summary>Particulars with nothing provided.</summary>
    public static PersonParticulars Empty { get; } = new(null, null, null, null, null);

    public string? FirstName { get; }

    public string? MiddleNames { get; }

    public string? FamilyName { get; }

    public DateOnly? DateOfBirth { get; }

    public Address? Address { get; }

    /// <summary>The refusals of R9 and R10 for the values as sent; empty when they can be stored. <paramref name="today"/>
    /// is the current UTC day.</summary>
    public static IReadOnlyList<DueDiligenceRefusal> RefusalsOf(
        string? firstName,
        string? middleNames,
        string? familyName,
        DateOnly? dateOfBirth,
        DateOnly today)
    {
        var refusals = new List<DueDiligenceRefusal>();
        AddNameRefusal(refusals, nameof(FirstName), firstName);
        AddNameRefusal(refusals, nameof(MiddleNames), middleNames);
        AddNameRefusal(refusals, nameof(FamilyName), familyName);
        if (Normalise(middleNames) is not null && Normalise(firstName) is null)
        {
            refusals.Add(new DueDiligenceRefusal(nameof(MiddleNames), MiddleNamesNeedFirstNameMessage));
        }

        if (dateOfBirth is { } day && (day < EarliestDateOfBirth || day > today))
        {
            refusals.Add(new DueDiligenceRefusal(nameof(DateOfBirth), DateOfBirthMessage));
        }

        return refusals;
    }

    /// <summary>R9, R10: the particulars, trimmed, an empty string as <c>null</c>; a refusal throws a
    /// <see cref="DomainException"/>.</summary>
    public static PersonParticulars Create(
        string? firstName,
        string? middleNames,
        string? familyName,
        DateOnly? dateOfBirth,
        Address? address,
        DateOnly today)
    {
        if (RefusalsOf(firstName, middleNames, familyName, dateOfBirth, today) is [var refusal, ..])
        {
            throw new DomainException(refusal.Message);
        }

        return new PersonParticulars(
            Normalise(firstName), Normalise(middleNames), Normalise(familyName), dateOfBirth, address);
    }

    /// <summary>Particulars as they were stored, checked when they were written.</summary>
    internal static PersonParticulars FromStored(
        string? firstName,
        string? middleNames,
        string? familyName,
        DateOnly? dateOfBirth,
        Address? address) =>
        new(firstName, middleNames, familyName, dateOfBirth, address);

    /// <summary>A string trimmed, or <c>null</c> when nothing is left.</summary>
    public static string? Normalise(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void AddNameRefusal(List<DueDiligenceRefusal> refusals, string field, string? value)
    {
        if (Normalise(value) is { Length: > NameMaxLength })
        {
            refusals.Add(new DueDiligenceRefusal(field, $"{field} must be at most {NameMaxLength} characters."));
        }
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return FirstName ?? string.Empty;
        yield return MiddleNames ?? string.Empty;
        yield return FamilyName ?? string.Empty;
        yield return DateOfBirth ?? DateOnly.MinValue;
        yield return (object?)Address ?? string.Empty;
    }
}
