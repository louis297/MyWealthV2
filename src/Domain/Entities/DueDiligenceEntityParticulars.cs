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

    internal static DueDiligenceEntityParticulars Create(int tenantId, DueDiligenceParty party) =>
        new() { TenantId = tenantId, Party = party };
}
