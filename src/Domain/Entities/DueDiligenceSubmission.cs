using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Due-diligence-records R6, R13: one whole set of what the firm holds for a record, the particulars of each party and
/// the relationship, numbered from 1. In this slice a record has one, in preparation, and every write replaces its
/// content. It has no status yet.
/// </summary>
public class DueDiligenceSubmission : BaseAuditableEntity
{
    private readonly List<DueDiligencePersonParticulars> _particulars = [];

    private DueDiligenceSubmission()
    {
    }

    public int TenantId { get; private set; }

    public int RecordId { get; private set; }

    public int Number { get; private set; }

    public string? Purpose { get; private set; }

    public string? SourceOfFunds { get; private set; }

    public decimal? ExpectedDepositsAmount { get; private set; }

    public string? ExpectedDepositsCurrency { get; private set; }

    public string? ExpectedActivity { get; private set; }

    public int UpdatedByUserId { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>One set of particulars per party of the kind <c>Person</c>.</summary>
    public IReadOnlyList<DueDiligencePersonParticulars> Particulars => _particulars;

    /// <summary>The relationship as the value of §4.4.</summary>
    public DueDiligenceRelationship Relationship => throw new NotImplementedException();

    /// <summary>The particulars of <paramref name="party"/> in this submission.</summary>
    public PersonParticulars ParticularsOf(DueDiligenceParty party) => throw new NotImplementedException();
}
