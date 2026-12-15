namespace MyWealthV2.Domain.DueDiligence;

/// <summary>
/// Due-diligence-entities R13, R14: the particulars of an entity, as a party of a submission holds them. Each part may
/// be <c>null</c>, "not provided yet"; a string that is empty after trimming is <c>null</c>. Whether a trust's classes
/// and objects may be held is the record's: they belong to the Customer party of a trust (R14).
/// </summary>
public sealed class EntityParticulars : ValueObject
{
    public const int LegalNameMaxLength = 200;

    public const int LegalFormMaxLength = 200;

    public const int RegistrationNumberMaxLength = 50;

    public const int TextMaxLength = 2000;

    public const string CountryMessage = Address.CountryMessage;

    public const string FormedOnMessage = "FormedOn must be a date from 1600-01-01 to the day after the current UTC day.";

    public const string BeneficiaryClassesMessage = "BeneficiaryClasses is taken on the customer party of a trust.";

    public const string CharitableObjectsMessage = "CharitableObjects is taken on the customer party of a trust.";

    public static readonly DateOnly EarliestFormedOn = new(1600, 1, 1);

    private EntityParticulars()
    {
    }

    /// <summary>Particulars with nothing provided.</summary>
    public static EntityParticulars Empty { get; } = new();

    /// <summary>The full legal name, as typed.</summary>
    public string? LegalName { get; private init; }

    /// <summary>What the entity is in law, in words.</summary>
    public string? LegalForm { get; private init; }

    /// <summary>The country whose law it was formed under, a code of <see cref="Instruments.Countries"/>.</summary>
    public string? Country { get; private init; }

    /// <summary>Its number in the register of that country. No personal information; never masked.</summary>
    public string? RegistrationNumber { get; private init; }

    /// <summary>The day it was incorporated or its deed was signed.</summary>
    public DateOnly? FormedOn { get; private init; }

    /// <summary>Its registered office or, when it has none, its address.</summary>
    public Address? Address { get; private init; }

    /// <summary>Its ownership and control structure and the powers that bind and regulate it, in words.</summary>
    public string? Structure { get; private init; }

    /// <summary>R14: a description of each class or type of beneficiary of a trust.</summary>
    public string? BeneficiaryClasses { get; private init; }

    /// <summary>R14: the objects of a charitable trust.</summary>
    public string? CharitableObjects { get; private init; }

    /// <summary>Whether the entity holds the classes or the objects of a trust (R14).</summary>
    public bool HoldsTrustParts => BeneficiaryClasses is not null || CharitableObjects is not null;

    /// <summary>R13, R14: the refusals of the values as sent, in the order of the fields; empty when they can be stored.
    /// <paramref name="today"/> is the current UTC day. The address is checked by <see cref="Address.RefusalsOf"/>.</summary>
    public static IReadOnlyList<DueDiligenceRefusal> RefusalsOf(
        string? legalName,
        string? legalForm,
        string? country,
        string? registrationNumber,
        DateOnly? formedOn,
        string? structure,
        string? beneficiaryClasses,
        string? charitableObjects,
        DateOnly today)
    {
        var refusals = new List<DueDiligenceRefusal>();
        AddLengthRefusal(refusals, nameof(LegalName), legalName, LegalNameMaxLength);
        AddLengthRefusal(refusals, nameof(LegalForm), legalForm, LegalFormMaxLength);
        if (country is not null && !Instruments.Countries.IsKnown(country.Trim().ToUpperInvariant()))
        {
            refusals.Add(new DueDiligenceRefusal(nameof(Country), CountryMessage));
        }

        AddLengthRefusal(refusals, nameof(RegistrationNumber), registrationNumber, RegistrationNumberMaxLength);
        if (formedOn is { } day && (day < EarliestFormedOn || day > today.AddDays(1)))
        {
            refusals.Add(new DueDiligenceRefusal(nameof(FormedOn), FormedOnMessage));
        }

        AddLengthRefusal(refusals, nameof(Structure), structure, TextMaxLength);
        AddLengthRefusal(refusals, nameof(BeneficiaryClasses), beneficiaryClasses, TextMaxLength);
        AddLengthRefusal(refusals, nameof(CharitableObjects), charitableObjects, TextMaxLength);
        return refusals;
    }

    /// <summary>R13, R14: the particulars, each text trimmed and an empty one <c>null</c>, the country upper case; a
    /// refusal throws a <see cref="DomainException"/>.</summary>
    public static EntityParticulars Create(
        string? legalName,
        string? legalForm,
        string? country,
        string? registrationNumber,
        DateOnly? formedOn,
        Address? address,
        string? structure,
        string? beneficiaryClasses,
        string? charitableObjects,
        DateOnly today)
    {
        if (RefusalsOf(legalName, legalForm, country, registrationNumber, formedOn, structure, beneficiaryClasses,
                charitableObjects, today) is [var refusal, ..])
        {
            throw new DomainException(refusal.Message);
        }

        return new EntityParticulars
        {
            LegalName = PersonParticulars.Normalise(legalName),
            LegalForm = PersonParticulars.Normalise(legalForm),
            Country = PersonParticulars.Normalise(country)?.ToUpperInvariant(),
            RegistrationNumber = PersonParticulars.Normalise(registrationNumber),
            FormedOn = formedOn,
            Address = address,
            Structure = PersonParticulars.Normalise(structure),
            BeneficiaryClasses = PersonParticulars.Normalise(beneficiaryClasses),
            CharitableObjects = PersonParticulars.Normalise(charitableObjects)
        };
    }

    /// <summary>Particulars as they were stored, checked when they were written.</summary>
    internal static EntityParticulars FromStored(
        string? legalName,
        string? legalForm,
        string? country,
        string? registrationNumber,
        DateOnly? formedOn,
        Address? address,
        string? structure,
        string? beneficiaryClasses,
        string? charitableObjects) =>
        new()
        {
            LegalName = legalName,
            LegalForm = legalForm,
            Country = country,
            RegistrationNumber = registrationNumber,
            FormedOn = formedOn,
            Address = address,
            Structure = structure,
            BeneficiaryClasses = beneficiaryClasses,
            CharitableObjects = charitableObjects
        };

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return LegalName ?? string.Empty;
        yield return LegalForm ?? string.Empty;
        yield return Country ?? string.Empty;
        yield return RegistrationNumber ?? string.Empty;
        yield return FormedOn ?? DateOnly.MinValue;
        yield return (object?)Address ?? string.Empty;
        yield return Structure ?? string.Empty;
        yield return BeneficiaryClasses ?? string.Empty;
        yield return CharitableObjects ?? string.Empty;
    }

    private static void AddLengthRefusal(List<DueDiligenceRefusal> refusals, string field, string? value, int maxLength)
    {
        if (PersonParticulars.Normalise(value) is { } trimmed && trimmed.Length > maxLength)
        {
            refusals.Add(new DueDiligenceRefusal(field, $"{field} must be at most {maxLength} characters."));
        }
    }
}
