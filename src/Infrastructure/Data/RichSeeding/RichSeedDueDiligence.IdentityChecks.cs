using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Due-diligence-identity-checks §9.1: the identity checks of the rich seed. No worker answers during a seed, so the
/// answered checks are written straight through the Domain types, each with the reference <c>SAMPLE</c> and a number,
/// sources whose names say they are samples and an invented consent; the verifications that rest on them go through the
/// command, by the Customer's Adviser. Every person, number and source is invented (roadmap P12).
/// </summary>
public static partial class RichSeedDueDiligence
{
    /// <summary>The consent of every check the seed writes.</summary>
    public const string IdentityCheckConsentText = "Sample data: an invented consent.";

    private const string IdentityCheckProvider = "simulator";

    private static readonly IdentityCheckFinding PassportRegisterMatched = new(
        "Sample passport register", IdentityCheckOutcome.Matched, IdentityCheckOutcome.Matched, IdentityCheckOutcome.NotChecked, null);

    private static readonly IdentityCheckFinding CreditFileMatched = new(
        "Sample credit file", IdentityCheckOutcome.Matched, IdentityCheckOutcome.Matched, IdentityCheckOutcome.NotChecked, null);

    private static readonly IdentityCheckFinding CreditFileOtherDate = new(
        "Sample credit file", IdentityCheckOutcome.Matched, IdentityCheckOutcome.NotMatched, IdentityCheckOutcome.NotChecked,
        "Sample entry: the date of birth on file differs.");

    /// <summary>The states of <see cref="OtherStateOrder"/> that are identity checks.</summary>
    private static bool IsIdentityCheckState(string state) => state.StartsWith("Check", StringComparison.Ordinal);

    /// <summary>
    /// What a state of an identity check adds to a record its Customer's Adviser wrote complete and left unverified:
    /// <c>CheckAnswered</c>, an answered check whose two results match; <c>CheckNotMatched</c>, a check whose date of
    /// birth did not match and a second that waits; <c>CheckBiometric</c>, an answered check and an electronic
    /// verification that rests on it, with a link by Biometric that is complete.
    /// </summary>
    private static async Task IdentityCheckStateAsync(
        IServiceProvider services,
        RichSeedPeopleDirectory directory,
        PlannedCustomer customer,
        string state,
        CancellationToken cancellationToken)
    {
        switch (state)
        {
            case "CheckAnswered":
                await WriteIdentityCheckAsync(services, directory, customer, [PassportRegisterMatched, CreditFileMatched], cancellationToken);
                break;
            case "CheckNotMatched":
                await WriteIdentityCheckAsync(services, directory, customer, [CreditFileOtherDate], cancellationToken);
                await WriteIdentityCheckAsync(services, directory, customer, results: null, cancellationToken);
                break;
            case "CheckBiometric":
                var check = await WriteIdentityCheckAsync(services, directory, customer, [PassportRegisterMatched, CreditFileMatched],
                    cancellationToken);
                await VerifyFromCheckAsync(services, directory, customer, check, LinkMechanism.Biometric, cancellationToken);
                break;
            default:
                throw new InvalidOperationException($"Unknown state of an identity check: {state}.");
        }
    }

    /// <summary>The Customer of <see cref="FirstPaymentCustomer"/> gets an answered check and an electronic verification
    /// that rests on it, with a link by first payment that is open: no deposit is posted from a bank statement line in
    /// the seed, so nothing completes it.</summary>
    private static async Task FirstPaymentAsync(
        IServiceProvider services,
        RichSeedPeopleDirectory directory,
        PlannedCustomer customer,
        CancellationToken cancellationToken)
    {
        var check = await WriteIdentityCheckAsync(services, directory, customer, [PassportRegisterMatched, CreditFileMatched], cancellationToken);
        await VerifyFromCheckAsync(services, directory, customer, check, LinkMechanism.FirstPayment, cancellationToken);
    }

    /// <summary>A check of the Customer party asked for by the Customer's Adviser, answered with <paramref name="results"/>,
    /// or waiting when they are null. Returns its id.</summary>
    private static async Task<Guid> WriteIdentityCheckAsync(
        IServiceProvider services,
        RichSeedPeopleDirectory directory,
        PlannedCustomer customer,
        IReadOnlyList<IdentityCheckFinding>? results,
        CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var customerId = directory[customer.Email];
        var adviserId = directory[customer.AdviserEmail];
        var people = await db.DomainUsers.AsNoTracking().IgnoreQueryFilters()
            .Where(person => person.PublicId == customerId || person.PublicId == adviserId)
            .ToListAsync(cancellationToken);
        var adviser = people.Single(person => person.PublicId == adviserId);
        var customerRow = people.Single(person => person.PublicId == customerId);
        var record = await db.DueDiligenceRecords.IgnoreQueryFilters()
            .Include(row => row.Parties)
            .Include(row => row.Submissions).ThenInclude(submission => submission.Parties)
            .Include(row => row.Submissions).ThenInclude(submission => submission.Particulars)
            .SingleAsync(row => row.CustomerId == customerRow.Id, cancellationToken);
        var connection = await db.Tenants.AsNoTracking().IgnoreQueryFilters()
                             .Where(tenant => tenant.Id == record.TenantId)
                             .Select(tenant => tenant.IdentityCheckConnection)
                             .SingleAsync(cancellationToken)
                         ?? IdentityCheckProvider;
        var country = scope.ServiceProvider.GetService<IIdentityCheckConnections>()?.Find(connection)?.Country ?? "NZ";
        var at = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();
        var party = record.CustomerParty;
        var submission = record.CurrentSubmission;
        var check = DueDiligenceIdentityCheck.Ask(
            record.TenantId,
            record.Id,
            party.Id,
            submission.Id,
            submission.ParticularsOf(party),
            null,
            new IdentityCheckConsent(DateOnly.FromDateTime(at.UtcDateTime), IdentityCheckConsentText),
            connection,
            country,
            new DueDiligenceActor(adviser.Id, adviser.Name),
            at);
        if (results is not null)
        {
            var number = await db.DueDiligenceIdentityChecks.IgnoreQueryFilters().CountAsync(cancellationToken) + 1;
            check.Answer($"SAMPLE-{number}", results, at);
        }

        check.Created = at;
        check.CreatedBy = SystemUser.Name;
        db.DueDiligenceIdentityChecks.Add(check);
        await db.SaveChangesAsync(cancellationToken);
        return check.PublicId;
    }

    /// <summary>The Customer's Adviser records an electronic verification of the name and the date of birth that rests on
    /// <paramref name="check"/>, with a link by <paramref name="mechanism"/>: open for a first payment, complete on the
    /// day otherwise.</summary>
    private static async Task VerifyFromCheckAsync(
        IServiceProvider services,
        RichSeedPeopleDirectory directory,
        PlannedCustomer customer,
        Guid check,
        LinkMechanism mechanism,
        CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var adviser = directory[customer.AdviserEmail];
        var customerId = directory[customer.Email];
        var item = await actor.SendAsync(adviser, new GetCustomerDueDiligenceQuery(customerId), cancellationToken);
        var today = services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime.ToString("yyyy-MM-dd");
        await actor.SendAsync(adviser, new RecordIdentityVerificationCommand
        {
            CustomerId = customerId,
            PartyId = item.Parties[0].Id,
            Verifies = ["Name", "DateOfBirth"],
            Method = "Electronic",
            Documents = [],
            IdentityChecks = [check],
            Link = new VerificationLinkBody
            {
                Mechanism = mechanism.ToString(),
                Note = mechanism == LinkMechanism.FirstPayment
                    ? "Sample data: the first deposit must come from a bank account in the Customer's own name."
                    : "Sample data: an invented comparison of a face with the passport photograph.",
                CompletedOn = mechanism == LinkMechanism.FirstPayment ? null : today
            },
            VerifiedOn = today,
            RowVersion = item.RowVersion
        }, cancellationToken);
    }

    /// <summary>
    /// Due-diligence-identity-checks §9.1: on a database the seed ran on before identity checks existed, the checks of
    /// <see cref="FirstPaymentCustomer"/> and of the states of <see cref="OtherStates"/> that are checks, with what rests
    /// on them, once: nothing when a Customer of the rich seed has an identity check. A Customer of those states with no
    /// record gets one written first; the Customer of the first payment gets nothing while a submission of it waits for a
    /// decision. Returns the number of records it changed.
    /// </summary>
    private static async Task<int> TopUpIdentityChecksAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        PeoplePlan people,
        RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken)
    {
        var firstPayment = FirstPaymentCustomer(settings, people);
        var states = OtherStates(settings, people).Where(entry => IsIdentityCheckState(entry.State)).ToList();
        Dictionary<string, DueDiligenceSubmissionStatus> current;
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            if (await db.DueDiligenceIdentityChecks.IgnoreQueryFilters().AnyAsync(check => db.DueDiligenceRecords.Any(record =>
                    record.Id == check.RecordId
                    && db.DomainUsers.Any(person => person.Id == record.CustomerId && person.Email.StartsWith("rich-customer-"))),
                    cancellationToken))
            {
                return 0;
            }

            var emails = states.Select(entry => entry.Customer.Email).Append(firstPayment.Email).ToList();
            var records = await db.DueDiligenceRecords.AsNoTracking().IgnoreQueryFilters()
                .Include(record => record.Submissions)
                .Join(db.DomainUsers.IgnoreQueryFilters().Where(person => emails.Contains(person.Email)),
                    record => record.CustomerId, person => person.Id, (record, person) => new { person.Email, record })
                .ToListAsync(cancellationToken);
            current = records.ToDictionary(row => row.Email, row => row.record.CurrentSubmission.Status);
        }

        var changed = 0;
        if (current.TryGetValue(firstPayment.Email, out var status) && status != DueDiligenceSubmissionStatus.Submitted)
        {
            await FirstPaymentAsync(services, directory, firstPayment, cancellationToken);
            changed++;
        }

        foreach (var (customer, state) in states)
        {
            if (!current.TryGetValue(customer.Email, out var recordStatus))
            {
                await PrepareAsync(services, settings, directory, customer, complete: true, verify: false, cancellationToken);
            }
            else if (recordStatus == DueDiligenceSubmissionStatus.Submitted)
            {
                continue;
            }

            await IdentityCheckStateAsync(services, directory, customer, state, cancellationToken);
            changed++;
        }

        return changed;
    }
}
