using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.ValueObjects;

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
    public DueDiligenceRelationship Relationship => DueDiligenceRelationship.Create(
        Purpose,
        SourceOfFunds,
        ExpectedDepositsAmount is { } amount && ExpectedDepositsCurrency is { } currency ? Money.Create(amount, currency) : null,
        ExpectedActivity);

    /// <summary>The particulars of <paramref name="party"/> in this submission.</summary>
    public PersonParticulars ParticularsOf(DueDiligenceParty party) => RowOf(party).Person;

    /// <summary>The row of <paramref name="party"/>: the same instance, or the same stored id once both are saved.</summary>
    private DueDiligencePersonParticulars RowOf(DueDiligenceParty party) =>
        _particulars.Single(row => ReferenceEquals(row.Party, party) || (party.Id != 0 && row.PartyId == party.Id));

    internal static DueDiligenceSubmission Create(int tenantId, int number, int updatedByUserId, DateTimeOffset updatedAt) =>
        new() { TenantId = tenantId, Number = number, UpdatedByUserId = updatedByUserId, UpdatedAt = updatedAt };

    internal void AddParticularsOf(DueDiligenceParty party) =>
        _particulars.Add(DueDiligencePersonParticulars.Create(TenantId, party));

    /// <summary>R22: replaces the particulars of <paramref name="party"/> and the relationship.</summary>
    internal void Replace(
        DueDiligenceParty party,
        PersonParticulars particulars,
        DueDiligenceRelationship relationship,
        int updatedByUserId,
        DateTimeOffset updatedAt)
    {
        RowOf(party).Set(particulars);
        Purpose = relationship.Purpose;
        SourceOfFunds = relationship.SourceOfFunds;
        ExpectedDepositsAmount = relationship.ExpectedDeposits?.Amount;
        ExpectedDepositsCurrency = relationship.ExpectedDeposits?.Currency;
        ExpectedActivity = relationship.ExpectedActivity;
        UpdatedByUserId = updatedByUserId;
        UpdatedAt = updatedAt;
    }
}
