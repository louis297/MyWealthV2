using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Due-diligence-records R4 to R8: what a firm holds to know who a Customer is and why the Customer is with the firm.
/// At most one per Customer, created by the first write, never deleted. It has submissions and parties; in this slice
/// one submission, in preparation, and one party, the Customer. Who last wrote it and when are on the submission
/// (R30). No domain event (R29).
/// </summary>
public class DueDiligenceRecord : BaseAuditableEntity
{
    private readonly List<DueDiligenceSubmission> _submissions = [];
    private readonly List<DueDiligenceParty> _parties = [];

    private DueDiligenceRecord()
    {
    }

    public int TenantId { get; private set; }

    /// <summary>The Customer, a <see cref="User"/> of the role Customer.</summary>
    public int CustomerId { get; private set; }

    public HolderKind HolderKind { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    public IReadOnlyList<DueDiligenceSubmission> Submissions => _submissions;

    public IReadOnlyList<DueDiligenceParty> Parties => _parties;

    /// <summary>R7: the party of the role Customer, the Customer itself.</summary>
    public DueDiligenceParty CustomerParty => _parties.Single(party => party.Role == PartyRole.Customer);

    /// <summary>R6: the submission in preparation, the one every write replaces. In this slice the only one.</summary>
    public DueDiligenceSubmission InPreparation => _submissions.MaxBy(submission => submission.Number)!;

    /// <summary>R18 for a Customer with no record: all four items.</summary>
    public static IReadOnlyList<DueDiligenceItem> MissingWithoutRecord { get; } =
    [
        DueDiligenceItem.FamilyName,
        DueDiligenceItem.DateOfBirth,
        DueDiligenceItem.Address,
        DueDiligenceItem.Purpose
    ];

    /// <summary>R4, R6, R7: a record with submission 1, empty, and the Customer party of the kind <c>Person</c>.</summary>
    public static DueDiligenceRecord Open(
        int tenantId,
        int customerId,
        HolderKind holderKind,
        int updatedByUserId,
        DateTimeOffset updatedAt,
        Guid? customerPartyPublicId = null)
    {
        EnsureDefined(holderKind);
        var record = new DueDiligenceRecord { TenantId = tenantId, CustomerId = customerId, HolderKind = holderKind };
        var party = DueDiligenceParty.Create(tenantId, PartyKind.Person, PartyRole.Customer, customerPartyPublicId);
        var submission = DueDiligenceSubmission.Create(tenantId, 1, updatedByUserId, updatedAt);
        submission.AddParticularsOf(party);
        record._parties.Add(party);
        record._submissions.Add(submission);
        return record;
    }

    /// <summary>R22: replaces the content of the submission in preparation.</summary>
    public void Prepare(
        HolderKind holderKind,
        PersonParticulars customerParticulars,
        DueDiligenceRelationship relationship,
        int updatedByUserId,
        DateTimeOffset updatedAt)
    {
        EnsureDefined(holderKind);
        HolderKind = holderKind;
        InPreparation.Replace(CustomerParty, customerParticulars, relationship, updatedByUserId, updatedAt);
    }

    /// <summary>R7: adds a party. A record has exactly one party of the role Customer, so in this slice it always refuses.</summary>
    public void AddParty(PartyKind kind, PartyRole role)
    {
        if (role == PartyRole.Customer)
        {
            throw new DomainException("A due diligence record has exactly one Customer party.");
        }

        throw new DomainException("A due diligence record has no party of that role.");
    }

    /// <summary>R18: what the submission in preparation still lacks, in the order of <see cref="DueDiligenceItem"/>.</summary>
    public IReadOnlyList<DueDiligenceItem> Missing()
    {
        var submission = InPreparation;
        var person = submission.ParticularsOf(CustomerParty);
        var missing = new List<DueDiligenceItem>(4);
        if (person.FamilyName is null)
        {
            missing.Add(DueDiligenceItem.FamilyName);
        }

        if (person.DateOfBirth is null)
        {
            missing.Add(DueDiligenceItem.DateOfBirth);
        }

        if (person.Address is null)
        {
            missing.Add(DueDiligenceItem.Address);
        }

        if (submission.Purpose is null)
        {
            missing.Add(DueDiligenceItem.Purpose);
        }

        return missing;
    }

    private static void EnsureDefined(HolderKind holderKind)
    {
        if (!Enum.IsDefined(holderKind))
        {
            throw new DomainException("HolderKind must be Individual.");
        }
    }
}
