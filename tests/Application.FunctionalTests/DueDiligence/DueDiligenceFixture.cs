using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>
/// Due-diligence-decision §9.1: gives a Customer an approved due diligence record straight in the database, through
/// the Domain types: one submission with the four items filled, submitted by the Customer's Adviser and approved by a
/// second person of the Tenant. Every fixture that opens a Custodial account over HTTP calls it for the Customer first;
/// no setting turns the gate off.
/// </summary>
internal static class DueDiligenceFixture
{
    /// <summary>Approves the record of <paramref name="customerPublicId"/>; nothing when it is approved already.</summary>
    public static async Task ApproveAsync(Guid customerPublicId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var customer = await db.DomainUsers.IgnoreQueryFilters()
            .SingleAsync(person => person.PublicId == customerPublicId && person.Role == UserRole.Customer);
        var record = await db.DueDiligenceRecords.IgnoreQueryFilters()
            .Include(row => row.Parties)
            .Include(row => row.Submissions).ThenInclude(submission => submission.Parties)
            .Include(row => row.Submissions).ThenInclude(submission => submission.Particulars)
            .Include(row => row.Submissions).ThenInclude(submission => submission.EntityParticulars)
            .Include(row => row.Submissions).ThenInclude(submission => submission.RestsOn)
            .SingleOrDefaultAsync(row => row.CustomerId == customer.Id);
        if (record?.Status == DueDiligenceSubmissionStatus.Approved)
        {
            return;
        }

        var tenantId = customer.TenantId!.Value;
        var people = await db.DomainUsers.IgnoreQueryFilters().AsNoTracking()
            .Where(person => person.TenantId == tenantId && person.Id != customer.Id)
            .OrderBy(person => person.Role == UserRole.TenantAdmin ? 0 : 1).ThenBy(person => person.Id)
            .ToListAsync();
        var adviser = people.SingleOrDefault(person => person.Id == customer.AdviserId) ?? people.First();
        var decider = people.FirstOrDefault(person => person.Id != adviser.Id) ?? customer;
        var submitter = new DueDiligenceActor(adviser.Id, adviser.Name);
        var at = DateTimeOffset.UtcNow;

        if (record is null)
        {
            record = DueDiligenceRecord.Open(tenantId, customer.Id, HolderKind.Individual, adviser.Id, at);
            db.DueDiligenceRecords.Add(record);
        }

        if (record.CurrentSubmission.Status is DueDiligenceSubmissionStatus.Declined)
        {
            record.StartSubmission(submitter, at);
        }

        if (record.CurrentSubmission.Status is DueDiligenceSubmissionStatus.InPreparation)
        {
            record.Prepare(
                HolderKind.Individual,
                PersonParticulars.Create(
                    "Jordan", null, "Fixture", new DateOnly(1984, 3, 17), Address.Create(["1 Example Street"], "NZ"),
                    DateOnly.FromDateTime(at.UtcDateTime)),
                DueDiligenceRelationship.Create("Savings in a managed portfolio.", null, null, null),
                adviser.Id,
                at);
            record.Submit(submitter, at, anythingUnverified: false, []);
        }

        record.Approve(
            new DueDiligenceActor(decider.Id, decider.Name),
            at,
            DueDiligenceLevel.Standard,
            RiskRating.StartingList[0],
            "Approved by the test fixture.",
            null,
            submitter);
        Stamp(record);
        if (record.Id != 0)
        {
            db.MarkModified(record);
        }

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Due-diligence-screening §9.1: gives each party of the current submission of <paramref name="customerPublicId"/>
    /// an answered own search with no hit, straight in the database through the Domain types, so that an approval is
    /// held by nothing of the screening. Nothing for a Customer with no record, a party with nothing to screen, or one
    /// a screening covers already.
    /// </summary>
    public static async Task ScreenAsync(Guid customerPublicId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var customer = await db.DomainUsers.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(person => person.PublicId == customerPublicId && person.Role == UserRole.Customer);
        if (customer is null)
        {
            return;
        }

        var record = await db.DueDiligenceRecords.IgnoreQueryFilters().AsNoTracking()
            .Include(row => row.Parties)
            .Include(row => row.Submissions).ThenInclude(submission => submission.Parties)
            .Include(row => row.Submissions).ThenInclude(submission => submission.Particulars)
            .Include(row => row.Submissions).ThenInclude(submission => submission.EntityParticulars)
            .SingleOrDefaultAsync(row => row.CustomerId == customer.Id);
        if (record is null)
        {
            return;
        }

        var searcher = await db.DomainUsers.IgnoreQueryFilters().AsNoTracking()
            .Where(person => person.TenantId == record.TenantId && person.Id != customer.Id)
            .OrderBy(person => person.Role == UserRole.TenantAdmin ? 0 : 1).ThenBy(person => person.Id)
            .Select(person => new DueDiligenceActor(person.Id, person.Name))
            .FirstAsync();
        var screenings = await db.DueDiligenceScreenings.IgnoreQueryFilters().AsNoTracking()
            .Where(screening => screening.RecordId == record.Id)
            .ToListAsync();
        var at = DateTimeOffset.UtcNow;
        var submission = record.CurrentSubmission;
        foreach (var party in record.Parties.Where(party => party.Kind == PartyKind.Person))
        {
            var particulars = submission.ParticularsOf(party);
            if (ScreenedParticulars.Of(particulars) is null
                || screenings.Any(screening => screening.PartyId == party.Id && screening.Covers(particulars)))
            {
                continue;
            }

            var screening = DueDiligenceScreening.OwnSearch(
                record.TenantId, record.Id, party.Id, submission.Id, particulars,
                "Test fixture: an own search with no hit.", DateOnly.FromDateTime(at.UtcDateTime), searcher, at);
            screening.CreatedBy = "test";
            db.DueDiligenceScreenings.Add(screening);
        }

        await db.SaveChangesAsync();
    }

    /// <summary>Sets the kind of holder of the record of <paramref name="customerPublicId"/> straight in the database,
    /// for a test of what reads the kind alone (due-diligence-entities R37, R39). The parties are not changed.</summary>
    public static async Task SetHolderKindAsync(Guid customerPublicId, HolderKind kind)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var customerId = await db.DomainUsers.IgnoreQueryFilters()
            .Where(person => person.PublicId == customerPublicId).Select(person => person.Id).SingleAsync();
        (await db.DueDiligenceRecords.IgnoreQueryFilters().Where(record => record.CustomerId == customerId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(record => record.HolderKind, kind))).ShouldBe(1);
    }

    private static void Stamp(DueDiligenceRecord record)
    {
        record.CreatedBy ??= "test";
        foreach (var submission in record.Submissions)
        {
            submission.CreatedBy ??= "test";
        }

        foreach (var party in record.Parties)
        {
            party.CreatedBy ??= "test";
        }
    }

    /// <summary>Due-diligence-identity-checks §9.1: gives the party <paramref name="partyId"/> of the record of
    /// <paramref name="customerPublicId"/> an answered identity check of its current particulars with
    /// <paramref name="results"/>, straight in the database through the Domain types, asked for by a person of the
    /// Tenant. Returns its id.</summary>
    public static async Task<Guid> AnswerIdentityCheckAsync(
        Guid customerPublicId, Guid partyId, params IdentityCheckFinding[] results)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var customer = await db.DomainUsers.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(person => person.PublicId == customerPublicId && person.Role == UserRole.Customer);
        var asker = await db.DomainUsers.IgnoreQueryFilters().AsNoTracking()
            .Where(person => person.TenantId == customer.TenantId && person.Id != customer.Id)
            .OrderBy(person => person.Role == UserRole.TenantAdmin ? 0 : 1).ThenBy(person => person.Id)
            .Select(person => person.Id)
            .FirstAsync();
        return await IdentityCheckHttp.AddStoredCheckAsync(customerPublicId, partyId, asker, results);
    }
}
