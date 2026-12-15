using MyWealthV2.Domain.DueDiligence;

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

    /// <summary>What the party is to the Customer in the submission.</summary>
    public PartyStanding Standing => PartyStanding.FromStored(
        new (bool Set, PartyPosition Position)[]
            {
                (PositionTrustee, PartyPosition.Trustee),
                (PositionSettlor, PartyPosition.Settlor),
                (PositionProtector, PartyPosition.Protector),
                (PositionBeneficiary, PartyPosition.Beneficiary),
                (PositionDirector, PartyPosition.Director),
                (PositionShareholder, PartyPosition.Shareholder),
                (PositionNomineeDirector, PartyPosition.NomineeDirector),
                (PositionNomineeShareholder, PartyPosition.NomineeShareholder)
            }
            .Where(entry => entry.Set).Select(entry => entry.Position),
        OwnerByOwnership || OwnerByControl
            ? new (bool Set, BeneficialOwnershipBasis Basis)[]
                {
                    (OwnerByOwnership, BeneficialOwnershipBasis.Ownership),
                    (OwnerByControl, BeneficialOwnershipBasis.Control)
                }
                .Where(entry => entry.Set).Select(entry => entry.Basis)
            : null,
        ActsOnBehalf,
        Authority,
        HoldsLogin,
        Note);

    internal static DueDiligenceSubmissionParty Create(int tenantId, DueDiligenceParty party) =>
        new() { TenantId = tenantId, Party = party };

    /// <summary>Whether this row is of <paramref name="party"/>: the same instance, or the same stored id once both are
    /// saved.</summary>
    internal bool Is(DueDiligenceParty party) => ReferenceEquals(Party, party) || (party.Id != 0 && PartyId == party.Id);

    /// <summary>R16 to R20: sets what the party is; <see cref="PartyStanding.Empty"/> clears it.</summary>
    internal void Set(PartyStanding standing)
    {
        var positions = standing.Positions;
        PositionTrustee = positions.Contains(PartyPosition.Trustee);
        PositionSettlor = positions.Contains(PartyPosition.Settlor);
        PositionProtector = positions.Contains(PartyPosition.Protector);
        PositionBeneficiary = positions.Contains(PartyPosition.Beneficiary);
        PositionDirector = positions.Contains(PartyPosition.Director);
        PositionShareholder = positions.Contains(PartyPosition.Shareholder);
        PositionNomineeDirector = positions.Contains(PartyPosition.NomineeDirector);
        PositionNomineeShareholder = positions.Contains(PartyPosition.NomineeShareholder);
        OwnerByOwnership = standing.BeneficialOwner?.Contains(BeneficialOwnershipBasis.Ownership) ?? false;
        OwnerByControl = standing.BeneficialOwner?.Contains(BeneficialOwnershipBasis.Control) ?? false;
        ActsOnBehalf = standing.ActsOnBehalf;
        Authority = standing.Authority;
        HoldsLogin = standing.HoldsLogin;
        Note = standing.Note;
    }
}
