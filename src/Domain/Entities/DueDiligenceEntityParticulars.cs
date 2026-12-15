using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Due-diligence-entities R13, R14: the stored particulars of one party of the kind <c>Entity</c> in one submission,
/// keyed by the two.
/// </summary>
public class DueDiligenceEntityParticulars
{
    private DueDiligenceEntityParticulars()
    {
    }

    public int SubmissionId { get; private set; }

    public int PartyId { get; private set; }

    public int TenantId { get; private set; }

    /// <summary>The party these particulars are of.</summary>
    public DueDiligenceParty Party { get; private set; } = null!;

    public string? LegalName { get; private set; }

    public string? LegalForm { get; private set; }

    public string? Country { get; private set; }

    public string? RegistrationNumber { get; private set; }

    public DateOnly? FormedOn { get; private set; }

    public string? AddressLine1 { get; private set; }

    public string? AddressLine2 { get; private set; }

    public string? AddressLine3 { get; private set; }

    public string? AddressLine4 { get; private set; }

    public string? AddressCountry { get; private set; }

    public string? Structure { get; private set; }

    public string? BeneficiaryClasses { get; private set; }

    public string? CharitableObjects { get; private set; }

    /// <summary>The particulars as the value of R13.</summary>
    public EntityParticulars Entity => EntityParticulars.FromStored(
        LegalName,
        LegalForm,
        Country,
        RegistrationNumber,
        FormedOn,
        AddressCountry is null
            ? null
            : Address.FromStored(
                new[] { AddressLine1, AddressLine2, AddressLine3, AddressLine4 }.OfType<string>().ToArray(),
                AddressCountry),
        Structure,
        BeneficiaryClasses,
        CharitableObjects);

    internal static DueDiligenceEntityParticulars Create(int tenantId, DueDiligenceParty party) =>
        new() { TenantId = tenantId, Party = party };

    internal void Set(EntityParticulars entity)
    {
        LegalName = entity.LegalName;
        LegalForm = entity.LegalForm;
        Country = entity.Country;
        RegistrationNumber = entity.RegistrationNumber;
        FormedOn = entity.FormedOn;
        var lines = entity.Address?.Lines ?? [];
        AddressLine1 = lines.ElementAtOrDefault(0);
        AddressLine2 = lines.ElementAtOrDefault(1);
        AddressLine3 = lines.ElementAtOrDefault(2);
        AddressLine4 = lines.ElementAtOrDefault(3);
        AddressCountry = entity.Address?.Country;
        Structure = entity.Structure;
        BeneficiaryClasses = entity.BeneficiaryClasses;
        CharitableObjects = entity.CharitableObjects;
    }
}
