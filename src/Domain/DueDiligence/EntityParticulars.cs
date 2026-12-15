namespace MyWealthV2.Domain.DueDiligence;

/// <summary>
/// Due-diligence-entities R13, R14: the particulars of an entity, as a party of a submission holds them. Each part may
/// be <c>null</c>, "not provided yet"; a string that is empty after trimming is <c>null</c>.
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

    public string? LegalName { get; private init; }

    public string? LegalForm { get; private init; }

    public string? Country { get; private init; }

    public string? RegistrationNumber { get; private init; }

    public DateOnly? FormedOn { get; private init; }

    public Address? Address { get; private init; }

    public string? Structure { get; private init; }

    public string? BeneficiaryClasses { get; private init; }

    public string? CharitableObjects { get; private init; }

    public static IReadOnlyList<DueDiligenceRefusal> RefusalsOf(
        string? legalName,
        string? legalForm,
        string? country,
        string? registrationNumber,
        DateOnly? formedOn,
        string? structure,
        string? beneficiaryClasses,
        string? charitableObjects,
        DateOnly today) => [];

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
        DateOnly today) => Empty;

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
}
