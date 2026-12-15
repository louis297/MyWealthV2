using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-decision R1, R13: what every action on a record shares. The Customer is loaded in the caller's scope
/// (404 otherwise), the record with the row version the body carried (409 when stale), and a refusal of the status is
/// a 400 at <c>errors.Status</c>.
/// </summary>
internal static class DueDiligenceActions
{
    public const string RowVersionMessage = "RowVersion is required.";

    /// <summary>R13: the Customer and their record, tracked; a Customer with no record is refused at the status.</summary>
    public static async Task<(User Customer, DueDiligenceRecord Record)> LoadAsync(
        IApplicationDbContext db,
        ICurrentUser currentUser,
        Guid customerId,
        string? rowVersion,
        CancellationToken cancellationToken)
    {
        var (customer, record) = await LoadOrNoneAsync(db, currentUser, customerId, rowVersion, cancellationToken);
        return (customer, record ?? throw StatusRefused(DueDiligenceRecord.NoRecordMessage));
    }

    /// <summary>The Customer and their record, tracked, or none; a stale row version is 409.</summary>
    public static async Task<(User Customer, DueDiligenceRecord? Record)> LoadOrNoneAsync(
        IApplicationDbContext db,
        ICurrentUser currentUser,
        Guid customerId,
        string? rowVersion,
        CancellationToken cancellationToken)
    {
        var customer = await DueDiligenceReader.CustomerAsync(db, currentUser, customerId, cancellationToken);
        var record = await DueDiligenceReader.RecordAsync(db, customer.Id, tracked: true, cancellationToken);
        if (record is not null
            && !string.Equals(Convert.ToBase64String(record.RowVersion ?? []), rowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }

        return (customer, record);
    }

    /// <summary>The caller, with the name as it is now (R20).</summary>
    public static DueDiligenceActor Caller(ICurrentUser currentUser) => new(currentUser.Person!.Id, currentUser.Person.Name);

    /// <summary>Runs an action of the record, turning a refusal of its status into a 400 at <c>errors.Status</c>.</summary>
    public static void Act(Action action)
    {
        try
        {
            action();
        }
        catch (DueDiligenceStatusException exception)
        {
            throw StatusRefused(exception.Message);
        }
        catch (ScreeningHoldException)
        {
            // Due-diligence-screening R33, R34.
            throw new DueDiligenceNotScreenedException();
        }
    }

    /// <summary>R20: the Adviser of the Customer at the decision, with the name as it is now.</summary>
    public static async Task<DueDiligenceActor> AdviserAsync(
        IApplicationDbContext db,
        User customer,
        CancellationToken cancellationToken) =>
        await db.Users.AsNoTracking()
            .Where(user => user.Id == customer.AdviserId)
            .Select(user => new DueDiligenceActor(user.Id, user.Name))
            .SingleAsync(cancellationToken);

    /// <summary>R13: every action changes the row version of the record.</summary>
    public static async Task SaveAsync(IApplicationDbContext db, DueDiligenceRecord record, CancellationToken cancellationToken)
    {
        db.MarkModified(record);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyException();
        }
    }

    public static ValidationException StatusRefused(string message) => new([new ValidationFailure("Status", message)]);

    /// <summary>R7, R9: whether anything of a party is unverified in the current submission, and the verifications in
    /// force that cover something its level asks for, which a submission rests on.</summary>
    public static async Task<(bool AnythingUnverified, IReadOnlyList<int> Covering)> EvidenceAsync(
        IApplicationDbContext db,
        DueDiligenceRecord record,
        CancellationToken cancellationToken)
    {
        var verifications = await EvidenceReader.VerificationsAsync(
            db, record.Parties.Select(party => party.Id).ToList(), cancellationToken);
        var submission = record.CurrentSubmission;
        var anythingUnverified = false;
        var covering = new List<int>();
        // Due-diligence-entities R30, R34: every party in the submission, and what its level asks of it.
        foreach (var party in record.PartiesIn(submission))
        {
            var particulars = submission.PartyParticularsOf(party);
            var relationship = EvidenceReader.RelationshipOf(party, submission);
            var asksFor = submission.AsksFor(party);
            anythingUnverified |= EvidenceReader.Unverified(party, submission, verifications).Count > 0;

            // Due-diligence-enhanced R19: what covers something the level asks for, the address and the sources at
            // the enhanced level among them.
            covering.AddRange(verifications
                .Where(row => row.PartyId == party.Id
                              && asksFor.Any(particular => row.Covers(particular, particulars, relationship)))
                .Select(row => row.Id));
        }

        return (anythingUnverified, covering);
    }

    /// <summary>Due-diligence-entities R6, R9: the PublicIds of the parties of <paramref name="record"/> that have a
    /// document, removed or not, a verification or a screening.</summary>
    public static async Task<IReadOnlyCollection<Guid>> PartiesWithEvidenceAsync(
        IApplicationDbContext db, DueDiligenceRecord record, CancellationToken cancellationToken)
    {
        var ids = record.Parties.Select(party => party.Id).ToList();
        var withEvidence = await db.IdentityDocuments.IgnoreQueryFilters().Where(row => ids.Contains(row.PartyId))
            .Select(row => row.PartyId)
            .Union(db.IdentityVerifications.IgnoreQueryFilters().Where(row => ids.Contains(row.PartyId)).Select(row => row.PartyId))
            .Union(db.DueDiligenceScreenings.IgnoreQueryFilters().Where(row => ids.Contains(row.PartyId)).Select(row => row.PartyId))
            // Due-diligence-identity-checks R9: an identity check is evidence of identity of its party.
            .Union(db.DueDiligenceIdentityChecks.IgnoreQueryFilters().Where(row => ids.Contains(row.PartyId)).Select(row => row.PartyId))
            .ToListAsync(cancellationToken);
        return record.Parties.Where(party => withEvidence.Contains(party.Id)).Select(party => party.PublicId).ToHashSet();
    }

    /// <summary>R10, R16: a note that is required, trimmed, 1 to 1,000 characters.</summary>
    public static bool IsNote(string? note) => DueDiligenceRecord.Text(note, DueDiligenceRecord.NoteMaxLength) is not null;
}
