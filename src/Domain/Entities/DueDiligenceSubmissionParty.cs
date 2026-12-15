namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Due-diligence-entities R9, R16 to R20: a party in one submission, keyed by the two, with what the party is to the
/// Customer in that submission. The Customer party's row holds nothing. The particulars of a person or of an entity in
/// the submission hang on this row.
/// </summary>
public class DueDiligenceSubmissionParty
{
    private DueDiligenceSubmissionParty()
    {
    }

    public int SubmissionId { get; private set; }

    public int PartyId { get; private set; }

    public int TenantId { get; private set; }

    /// <summary>The party this row puts in the submission.</summary>
    public DueDiligenceParty Party { get; private set; } = null!;

    public bool PositionTrustee { get; private set; }

    public bool PositionSettlor { get; private set; }

    public bool PositionProtector { get; private set; }

    public bool PositionBeneficiary { get; private set; }

    public bool PositionDirector { get; private set; }

    public bool PositionShareholder { get; private set; }

    public bool PositionNomineeDirector { get; private set; }

    public bool PositionNomineeShareholder { get; private set; }

    public bool OwnerByOwnership { get; private set; }

    public bool OwnerByControl { get; private set; }

    public bool ActsOnBehalf { get; private set; }

    public bool HoldsLogin { get; private set; }

    public string? Authority { get; private set; }

    public string? Note { get; private set; }

    internal static DueDiligenceSubmissionParty Create(int tenantId, DueDiligenceParty party) =>
        new() { TenantId = tenantId, Party = party };

    /// <summary>Whether this row is of <paramref name="party"/>: the same instance, or the same stored id once both are
    /// saved.</summary>
    internal bool Is(DueDiligenceParty party) => ReferenceEquals(Party, party) || (party.Id != 0 && PartyId == party.Id);
}
