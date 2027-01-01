using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.Interest.TaxProfiles;
using MyWealthV2.Application.Users.Restrictions;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Identity;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Due-diligence-decision §9.1, due-diligence-enhanced §9.1: the due diligence records of the rich seed's Customers,
/// written through the commands by the people the flow names. The Customer rated High is prepared and approved at the
/// enhanced level, and one more record at that level is not ready. The Customer's Adviser writes the record, records a passport and a verification of it,
/// and submits; the demo TenantAdmin approves or declines. Every person, document and number is invented (roadmap
/// P12). On a host that takes copies, each document gets one: a generated picture that says it is a sample.
/// </summary>
public static partial class RichSeedDueDiligence
{
    private const string Purpose = "Long-term savings in a managed portfolio.";
    private const string SourceOfFunds = "Salary and savings.";
    private const string ExpectedActivity = "A first deposit, then a deposit each quarter.";
    private const string FirstAddressLine = "Example Street";
    private const string ChangedAddressLine = "Sample Road";

    /// <summary>Due-diligence-enhanced §9.1: the invented story of a Customer prepared at the enhanced level.</summary>
    private const string SourceOfWealth =
        "Founded and ran an invented courier business for fifteen years and sold it in 2026. Owns a home.";

    private const string EnhancedSourceOfFunds = "Proceeds of the sale of the business, held in the Customer's own bank account.";

    private const string EnhancedReason =
        "A first deposit far above the firm's usual range, from the sale of a business. The firm's programme asks for enhanced due diligence above this amount.";

    /// <summary>Due-diligence-screening §9.1: the reason of the enhanced part of the Customer matched as a politically
    /// exposed person; every person and list is invented.</summary>
    private const string PoliticallyExposedReason =
        "A screening hit on an invented sample list was marked as a match: the Customer is an invented former mayor of an invented city.";

    private const string SourcesNote =
        "The sale agreement shows a sale to an unrelated buyer. The bank statement shows the proceeds arriving in an account in the Customer's name. Both agree with what the Customer told us.";

    /// <summary>Due-diligence-entities §9.1: the three Customers the seed adds for a company and two trusts, each with
    /// an invented name that says it is an example, in the order the seed writes them: an approved trust, an approved
    /// company and a trust in preparation.</summary>
    public static IReadOnlyList<PlannedEntityCustomer> EntityCustomers { get; } =
    [
        new("rich-entity-1@localhost", "Example Harper Family Trust", HolderKind.Trust),
        new("rich-entity-2@localhost", "Example Joinery Limited", HolderKind.Company),
        new("rich-entity-3@localhost", "Example Ngata Family Trust", HolderKind.Trust)
    ];

    /// <summary>The states of a record seeded on the active Customers without a Custodial account, in this order, as
    /// far as the scale has such Customers: at scale 1 every one; at a small scale possibly none. Due-diligence-enhanced
    /// §9.1: a record at the enhanced level whose sources are not verified yet; due-diligence-screening §9.1: the hits;
    /// due-diligence-identity-checks §9.1: last, the identity checks.</summary>
    public static IReadOnlyList<string> OtherStateOrder { get; } =
        ["None", "InPreparation", "Ready", "Submitted", "Declined", "EnhancedNotReady", "HitOpen", "HitProposed", "HitNotAMatch",
         "CheckAnswered", "CheckNotMatched", "CheckBiometric"];

    /// <summary>The Customers the seed opens a Custodial account for: those of rich-demo-seed R19, and the two of the
    /// firm work, in that order, each once.</summary>
    public static IReadOnlyList<PlannedCustomer> CustodialCustomers(RichSeedSettings settings, PeoplePlan people)
    {
        var active = Active(people);
        return Enumerable.Range(0, RichSeedCustodial.AccountCount(settings))
            .Concat([3, 4])
            .Select(index => active[index % active.Count])
            .Distinct()
            .ToList();
    }

    /// <summary>The active Customers without a Custodial account, each with a state of <see cref="OtherStateOrder"/>.</summary>
    public static IReadOnlyList<(PlannedCustomer Customer, string State)> OtherStates(RichSeedSettings settings, PeoplePlan people)
    {
        var custodial = CustodialCustomers(settings, people);
        return Active(people)
            .Where(customer => !custodial.Contains(customer))
            .Zip(OtherStateOrder, (customer, state) => (customer, state))
            .ToList();
    }

    /// <summary>The approved Customers whose change waits in preparation, and the one whose change is submitted.</summary>
    public static (PlannedCustomer InPreparation, PlannedCustomer Submitted) ChangeCustomers(RichSeedSettings settings, PeoplePlan people)
    {
        var custodial = CustodialCustomers(settings, people);
        return (custodial[1 % custodial.Count], custodial[2 % custodial.Count]);
    }

    /// <summary>Due-diligence-screening §9.1: the approved Customer whose hit as a politically exposed person is marked
    /// as a match, and who is approved again at the enhanced level with that circumstance.</summary>
    public static PlannedCustomer PoliticallyExposedCustomer(RichSeedSettings settings, PeoplePlan people)
    {
        var custodial = CustodialCustomers(settings, people);
        return custodial[3 % custodial.Count];
    }

    /// <summary>Due-diligence-identity-checks §9.1: the Customer with a Custodial account whose verification rests on an
    /// identity check, with a link by first payment that is open.</summary>
    public static PlannedCustomer FirstPaymentCustomer(RichSeedSettings settings, PeoplePlan people)
    {
        // A top-up run records its verification, so it is neither a change nor a review answer that waits for a decision.
        var (_, submitted) = ChangeCustomers(settings, people);
        var answered = ReviewCustomers(settings, people).Where(entry => entry.State == "Answered").Select(entry => entry.Customer);
        return CustodialCustomers(settings, people).First(customer => customer != submitted && !answered.Contains(customer));
    }

    /// <summary>Due-diligence-review §9.1: the states of a review, in this order, each on its own approved Customer.</summary>
    public static IReadOnlyList<string> ReviewStateOrder { get; } = ["ByHand", "TaxResidency", "Answered", "NoUpdate"];

    /// <summary>Due-diligence-review §9.1: the approved Customers made due for review, as far as the scale has them.</summary>
    public static IReadOnlyList<(PlannedCustomer Customer, string State)> ReviewCustomers(RichSeedSettings settings, PeoplePlan people)
    {
        var (inPreparation, submitted) = ChangeCustomers(settings, people);
        var (restricted, lifted) = RestrictedCustomers(settings, people);
        var exposed = PoliticallyExposedCustomer(settings, people);
        var free = CustodialCustomers(settings, people)
            .Where(customer => customer != inPreparation && customer != submitted && customer != restricted
                               && customer != lifted && customer != exposed)
            .ToList();
        var states = new List<(PlannedCustomer, string)>();
        foreach (var state in ReviewStateOrder)
        {
            // The changed tax residency is a move to Overseas, so it is on a Customer who is not Overseas already.
            var customer = free.FirstOrDefault(candidate =>
                state != "TaxResidency" || candidate.TaxProfile?.Residency != TaxResidency.Overseas);
            if (customer is null)
            {
                break;
            }

            free.Remove(customer);
            states.Add((customer, state));
        }

        return states;
    }

    /// <summary>Due-diligence-review §9.1: makes the Customers of <see cref="ReviewCustomers"/> due, and has the record of
    /// the Customer with the match on a sanctions list checked. Runs after the restrictions.</summary>
    public static Task ReviewAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        PeoplePlan people,
        RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken) =>
        WriteReviewAsync(services, settings, people, directory, cancellationToken);

    /// <summary>Due-diligence-review §9.1: the note of every reason the seed raises by hand.</summary>
    public const string ReviewReasonNote = "Sample data: an invented reason.";

    private static async Task WriteReviewAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        PeoplePlan people,
        RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var tenantAdmin = directory[DevelopmentIdentitySeeder.TenantAdminEmail];
        foreach (var (customer, state) in ReviewCustomers(settings, people))
        {
            var adviser = directory[customer.AdviserEmail];
            var customerId = directory[customer.Email];
            switch (state)
            {
                case "ByHand":
                    await RaiseAsync(actor, adviser, customerId, cancellationToken);
                    break;
                case "TaxResidency":
                    var profile = await actor.SendAsync(adviser, new GetCustomerTaxProfileQuery(customerId), cancellationToken);
                    await actor.SendAsync(adviser, new SetCustomerTaxProfileCommand
                    {
                        Path = customerId,
                        TaxResidency = nameof(TaxResidency.Overseas),
                        IrdNumberHeld = profile.IrdNumberHeld,
                        RwtRatePercent = null,
                        RowVersion = profile.RowVersion
                    }, cancellationToken);
                    await actor.SendAsync(adviser, new CheckDueDiligenceReviewCommand { CustomerId = customerId }, cancellationToken);
                    break;
                case "Answered":
                    await RaiseAsync(actor, adviser, customerId, cancellationToken);

                    // A change that waits already (a top-up run) answers nothing of it.
                    var item = await actor.SendAsync(adviser, new GetCustomerDueDiligenceQuery(customerId), cancellationToken);
                    if (item.Change is null)
                    {
                        await StartChangeAsync(services, directory, customer, cancellationToken);
                        await SubmitAsync(services, directory, customer, cancellationToken);
                    }

                    break;
                case "NoUpdate":
                    var reason = await RaiseAsync(actor, adviser, customerId, cancellationToken);
                    await actor.SendAsync(tenantAdmin, new DecideNoUpdateCommand
                    {
                        CustomerId = customerId,
                        Reasons = [reason],
                        Note = "Sample data: an invented review that found nothing to change."
                    }, cancellationToken);
                    break;
            }
        }

        // Due-diligence-screening §9.1: the match on a sanctions list came after the approval.
        var (restricted, _) = RestrictedCustomers(settings, people);
        await actor.SendAsync(tenantAdmin, new CheckDueDiligenceReviewCommand { CustomerId = directory[restricted.Email] }, cancellationToken);
    }

    private static Task<Guid> RaiseAsync(IRichSeedActor actor, Guid person, Guid customerId, CancellationToken cancellationToken) =>
        actor.SendAsync(person, new RaiseReviewReasonCommand { CustomerId = customerId, Note = ReviewReasonNote }, cancellationToken);

    /// <summary>
    /// Due-diligence-review §9.1: on a database the seed ran on before the review existed, the same reasons once: nothing
    /// when a rich-seed record has a reason. Returns the number of Customers it made due.
    /// </summary>
    private static async Task<int> TopUpReviewAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        PeoplePlan people,
        RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken)
    {
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            if (await db.DueDiligenceReviewReasons.IgnoreQueryFilters().AnyAsync(reason => db.DueDiligenceRecords.Any(record =>
                    record.Id == reason.RecordId
                    && db.DomainUsers.Any(person => person.Id == record.CustomerId && person.Email.StartsWith("rich-customer-"))),
                    cancellationToken))
            {
                return 0;
            }
        }

        await WriteReviewAsync(services, settings, people, directory, cancellationToken);
        return ReviewCustomers(settings, people).Count;
    }

    /// <summary>The approved Customer the second demo TenantAdmin restricts, and the one restricted and lifted.</summary>
    public static (PlannedCustomer Restricted, PlannedCustomer Lifted) RestrictedCustomers(RichSeedSettings settings, PeoplePlan people)
    {
        var custodial = CustodialCustomers(settings, people);
        return (custodial[0], custodial[^1]);
    }

    /// <summary>
    /// Every record of the plan: an approved one for each Customer of <see cref="CustodialCustomers"/> (mostly Low, some
    /// Medium, one High), the two changes beside an approval, and the states of <see cref="OtherStates"/>. Runs before
    /// the Custodial accounts are opened.
    /// </summary>
    public static async Task RunAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        PeoplePlan people,
        RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken)
    {
        var customers = CustodialCustomers(settings, people);
        for (var index = 0; index < customers.Count; index++)
        {
            var rating = index == 2 ? "High" : index % 4 == 3 ? "Medium" : "Low";
            await PrepareAsync(services, settings, directory, customers[index], complete: true, verify: true, cancellationToken);

            // Due-diligence-enhanced §9.1: the rating High needs the enhanced level on the starting list.
            if (rating == "High")
            {
                await PrepareEnhancedAsync(services, settings, directory, customers[index], verifySources: true, cancellationToken);
            }

            await SubmitAsync(services, directory, customers[index], cancellationToken);
            await DecideAsync(services, directory, customers[index], rating, cancellationToken);
        }

        // Due-diligence-identity-checks §9.1: a verification from a check with an open link by first payment.
        await FirstPaymentAsync(services, directory, FirstPaymentCustomer(settings, people), cancellationToken);

        // Due-diligence-screening §9.1: a match as a politically exposed person, approved again at the enhanced level.
        await PoliticallyExposedAsync(services, settings, directory, PoliticallyExposedCustomer(settings, people), cancellationToken);

        var (inPreparation, submitted) = ChangeCustomers(settings, people);
        await StartChangeAsync(services, directory, inPreparation, cancellationToken);
        await StartChangeAsync(services, directory, submitted, cancellationToken);
        await SubmitAsync(services, directory, submitted, cancellationToken);

        foreach (var (customer, state) in OtherStates(settings, people))
        {
            if (state == "None")
            {
                continue;
            }

            await PrepareAsync(services, settings, directory, customer, complete: state != "InPreparation",
                verify: state != "InPreparation" && !IsIdentityCheckState(state), cancellationToken);
            if (IsIdentityCheckState(state))
            {
                await IdentityCheckStateAsync(services, directory, customer, state, cancellationToken);
            }

            if (state == "EnhancedNotReady")
            {
                await PrepareEnhancedAsync(services, settings, directory, customer, verifySources: false, cancellationToken);
            }

            if (state is "Submitted" or "Declined" or "HitOpen" or "HitProposed" or "HitNotAMatch")
            {
                await SubmitAsync(services, directory, customer, cancellationToken);
            }

            if (state.StartsWith("Hit", StringComparison.Ordinal))
            {
                await HitStateAsync(services, directory, customer, state, cancellationToken);
            }

            if (state == "Declined")
            {
                await DecideAsync(services, directory, customer, rating: null, cancellationToken);
            }
        }
    }

    /// <summary>Rich-seed-fund-tax R4: an approved record with the rating <c>Low</c> for <paramref name="customer"/>, a unit holder of the
    /// seeded fund who is in no other part of the seed.</summary>
    public static async Task ApproveAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        RichSeedPeopleDirectory directory,
        PlannedCustomer customer,
        CancellationToken cancellationToken)
    {
        await PrepareAsync(services, settings, directory, customer, complete: true, verify: true, cancellationToken);
        await SubmitAsync(services, directory, customer, cancellationToken);
        await DecideAsync(services, directory, customer, "Low", cancellationToken);
    }

    /// <summary>The second demo TenantAdmin restricts one approved Customer who holds a Custodial account, and restricts
    /// and lifts another. Runs after the work in progress of rich-demo-seed R24 and R25.</summary>
    public static async Task RestrictAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        PeoplePlan people,
        RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var second = directory[DevelopmentIdentitySeeder.DemoSecondTenantAdminEmail];
        var (restricted, lifted) = RestrictedCustomers(settings, people);

        // Due-diligence-screening §9.1: the restriction is set by a match on a sanctions list, marked by the second demo
        // TenantAdmin.
        var sanctions = await SearchWithHitAsync(services, directory, restricted, Namesake(restricted, ScreeningHitKind.Sanctions),
            cancellationToken);
        await actor.SendAsync(second, new MatchScreeningHitCommand
        {
            CustomerId = directory[restricted.Email],
            HitId = sanctions.Id,
            Note = "Sample data: the firm found that the entry is the Customer.",
            RowVersion = (await HitAsync(actor, second, directory[restricted.Email], sanctions.Id, cancellationToken)).RowVersion
        }, cancellationToken);
        var liftedId = await actor.SendAsync(second, new RestrictCustomerCommand
        {
            CustomerId = directory[lifted.Email],
            Reason = "The address on file came back as undeliverable."
        }, cancellationToken);
        await actor.SendAsync(second, new LiftCustomerRestrictionCommand
        {
            CustomerId = directory[lifted.Email],
            RestrictionId = liftedId,
            Note = "The Customer confirmed the new address by phone."
        }, cancellationToken);
    }

    /// <summary>
    /// The top-up run on a database the rich seed ran on before records existed: when no rich-seed Customer has a
    /// record, it writes the records of <see cref="RunAsync"/>, once. A Customer of the plan that is not on the database
    /// (another scale) has nothing written. Returns the number of records written.
    /// </summary>
    public static async Task<int> TopUpAsync(IServiceProvider services, RichSeedSettings settings, CancellationToken cancellationToken)
    {
        var people = RichSeedPeople.Plan(settings);
        var directory = new RichSeedPeopleDirectory();
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var demo = await db.Tenants.AsNoTracking()
                .Where(tenant => tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode)
                .Select(tenant => (int?)tenant.Id)
                .SingleOrDefaultAsync(cancellationToken);
            if (demo is null)
            {
                return 0;
            }

            var rows = await db.DomainUsers.AsNoTracking().IgnoreQueryFilters()
                .Where(person => person.TenantId == demo)
                .Select(person => new { person.Id, person.Email, person.PublicId, person.Role })
                .ToListAsync(cancellationToken);
            var richCustomers = rows.Where(row => row.Email.StartsWith("rich-customer-", StringComparison.Ordinal))
                .Select(row => row.Id)
                .ToList();
            if (richCustomers.Count == 0 || people.Customers.Any(customer => rows.All(row => row.Email != customer.Email)))
            {
                return 0;
            }

            foreach (var row in rows)
            {
                directory.Add(row.Email, row.PublicId);
            }

            if (await db.DueDiligenceRecords.IgnoreQueryFilters().AnyAsync(record => richCustomers.Contains(record.CustomerId), cancellationToken))
            {
                // Due-diligence-screening §9.1: the own searches first, as the enhanced top-up records one of its own.
                var screened = await TopUpScreeningAsync(services, people, directory, cancellationToken);
                var enhanced = await TopUpEnhancedAsync(services, settings, people, directory, cancellationToken);

                // Due-diligence-review §9.1: then the review reasons, once; due-diligence-entities §9.1: then the company
                // and the trusts, once.
                var reviewed = await TopUpReviewAsync(services, settings, people, directory, cancellationToken);

                // Due-diligence-identity-checks §9.1: the identity checks and what rests on them, once.
                var checkedRecords = await TopUpIdentityChecksAsync(services, settings, people, directory, cancellationToken);

                // Account-monitoring §9.1: the alerts and the suspicion record, once.
                var monitored = await TopUpMonitoringAsync(services, settings, people, directory, cancellationToken);

                // Due-diligence-file-and-register §9.1: the ends of a business relationship, once.
                var ended = await RelationshipEndsAsync(services, cancellationToken);
                return screened + enhanced + reviewed + checkedRecords + monitored + ended
                       + await EntitiesAsync(services, password: null, cancellationToken);
            }
        }

        await RunAsync(services, settings, people, directory, cancellationToken);
        return CustodialCustomers(settings, people).Count + OtherStates(settings, people).Count(state => state.State != "None")
               + await EntitiesAsync(services, password: null, cancellationToken);
    }

    /// <summary>
    /// Due-diligence-enhanced §9.1: on a database the seed ran on before the enhanced level existed, the Customer whose
    /// record is approved with a rating of the band High gets a submission at the enhanced level, approved by the demo
    /// TenantAdmin. A submission that waits is returned first, and one in preparation is written over. It writes nothing
    /// when a rich-seed Customer has an approval at the enhanced level. Returns the number of records it changed.
    /// </summary>
    private static async Task<int> TopUpEnhancedAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        PeoplePlan people,
        RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken)
    {
        PlannedCustomer? high = null;
        DueDiligenceSubmissionStatus current;
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var records = await db.DueDiligenceRecords.AsNoTracking().IgnoreQueryFilters()
                .Include(record => record.Submissions)
                .Where(record => db.DomainUsers.Any(person => person.Id == record.CustomerId && person.Email.StartsWith("rich-customer-")))
                .ToListAsync(cancellationToken);
            if (records.Any(record => record.Submissions.Any(submission => submission.Level == DueDiligenceLevel.Enhanced)))
            {
                return 0;
            }

            var record = records.FirstOrDefault(row => row.ApprovedSubmission?.RiskRatingBand == RiskBand.High);
            if (record is null)
            {
                return 0;
            }

            var email = await db.DomainUsers.AsNoTracking().IgnoreQueryFilters()
                .Where(person => person.Id == record.CustomerId)
                .Select(person => person.Email)
                .SingleAsync(cancellationToken);
            high = people.Customers.Single(customer => customer.Email == email);
            current = record.CurrentSubmission.Status;
        }

        var actor = services.GetRequiredService<IRichSeedActor>();
        var customerId = directory[high.Email];
        if (current == DueDiligenceSubmissionStatus.Submitted)
        {
            var tenantAdmin = directory[DevelopmentIdentitySeeder.TenantAdminEmail];
            await actor.SendAsync(tenantAdmin, new ReturnDueDiligenceCommand
            {
                CustomerId = customerId,
                Note = "The rating High needs the enhanced level. Please prepare the record at that level.",
                RowVersion = await RowVersionAsync(actor, tenantAdmin, customerId, cancellationToken)
            }, cancellationToken);
        }
        else if (current is DueDiligenceSubmissionStatus.Approved or DueDiligenceSubmissionStatus.Declined)
        {
            var adviser = directory[high.AdviserEmail];
            await actor.SendAsync(adviser, new StartDueDiligenceSubmissionCommand
            {
                CustomerId = customerId,
                RowVersion = await RowVersionAsync(actor, adviser, customerId, cancellationToken)
            }, cancellationToken);
        }

        await PrepareEnhancedAsync(services, settings, directory, high, verifySources: true, cancellationToken);
        await SubmitAsync(services, directory, high, cancellationToken);
        await DecideAsync(services, directory, high, "High", cancellationToken);
        return 1;
    }

    /// <summary>The first write of a record by the Customer's Adviser: complete, or without the purpose; with a
    /// passport and a verification of the name and the date of birth when <paramref name="verify"/>.</summary>
    private static async Task PrepareAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        RichSeedPeopleDirectory directory,
        PlannedCustomer customer,
        bool complete,
        bool verify,
        CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var adviser = directory[customer.AdviserEmail];
        var customerId = directory[customer.Email];
        await actor.SendAsync(adviser, Write(settings, customer, customerId, partyId: null, complete, FirstAddressLine, rowVersion: null),
            cancellationToken);
        if (!verify)
        {
            return;
        }

        var item = await actor.SendAsync(adviser, new GetCustomerDueDiligenceQuery(customerId), cancellationToken);
        var partyId = item.Parties[0].Id;
        var passport = await actor.SendAsync(adviser, new RecordIdentityDocumentCommand
        {
            CustomerId = customerId,
            PartyId = partyId,
            Type = "Passport",
            IssuingCountry = "NZ",
            Number = $"{(IsOfTheFund(customer) ? "RF" : "RS")}{NumberOf(customer)}{Random(settings, customer).Next(1000, 9999)}",
            IssueDate = "2022-05-04",
            ExpiryDate = "2032-05-04"
        }, cancellationToken);
        if (services.GetRequiredService<IOptions<IdentityDocumentStorageOptions>>().Value.UploadEnabled)
        {
            await actor.SendAsync(adviser, new UploadIdentityDocumentFileCommand
            {
                CustomerId = customerId,
                DocumentId = passport,
                ContentType = "image/png",
                Content = new MemoryStream(SampleImage())
            }, cancellationToken);
        }

        var today = services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        await actor.SendAsync(adviser, new RecordIdentityVerificationCommand
        {
            CustomerId = customerId,
            PartyId = partyId,
            Verifies = ["Name", "DateOfBirth"],
            Method = "InPerson",
            Documents = [passport],
            VerifiedOn = today.ToString("yyyy-MM-dd"),
            RowVersion = item.RowVersion
        }, cancellationToken);
    }

    /// <summary>
    /// Due-diligence-enhanced §9.1: the Customer's Adviser writes the record again at the enhanced level (the
    /// circumstance AssessedRisk, both sources stated and examined), records a sale agreement and a bank statement with a
    /// copy of each where the host takes copies, and verifies the address from the statement; and both sources from the
    /// two documents when <paramref name="verifySources"/>.
    /// </summary>
    private static async Task PrepareEnhancedAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        RichSeedPeopleDirectory directory,
        PlannedCustomer customer,
        bool verifySources,
        CancellationToken cancellationToken,
        EnhancedCircumstance circumstance = EnhancedCircumstance.AssessedRisk)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var adviser = directory[customer.AdviserEmail];
        var customerId = directory[customer.Email];
        var item = await actor.SendAsync(adviser, new GetCustomerDueDiligenceQuery(customerId), cancellationToken);
        var partyId = item.Parties[0].Id;
        await actor.SendAsync(adviser, Write(settings, customer, customerId, partyId, complete: true, FirstAddressLine, item.RowVersion,
            enhanced: true, circumstance), cancellationToken);

        var agreement = await RecordSupportingAsync(services, actor, adviser, customerId, partyId, new RecordIdentityDocumentCommand
        {
            CustomerId = customerId,
            PartyId = partyId,
            Type = nameof(IdentityDocumentType.SaleAgreement),
            Description = "Agreement for the sale of the shares of an invented courier company, March 2026",
            IssueDate = "2026-03-03"
        }, cancellationToken);
        var statement = await RecordSupportingAsync(services, actor, adviser, customerId, partyId, new RecordIdentityDocumentCommand
        {
            CustomerId = customerId,
            PartyId = partyId,
            Type = nameof(IdentityDocumentType.BankDocument),
            Description = "Statement of April 2026 showing the proceeds of the sale",
            IssuingCountry = "NZ",
            IssueDate = "2026-04-30"
        }, cancellationToken);

        var today = services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime.ToString("yyyy-MM-dd");
        await actor.SendAsync(adviser, new RecordIdentityVerificationCommand
        {
            CustomerId = customerId,
            PartyId = partyId,
            Verifies = [nameof(VerifiedParticular.Address)],
            Method = nameof(VerificationMethod.Other),
            Documents = [statement],
            VerifiedOn = today,
            Note = "Statement received by email from the Customer. The address agrees with the record.",
            RowVersion = await RowVersionAsync(actor, adviser, customerId, cancellationToken)
        }, cancellationToken);
        if (!verifySources)
        {
            return;
        }

        await actor.SendAsync(adviser, new RecordIdentityVerificationCommand
        {
            CustomerId = customerId,
            PartyId = partyId,
            Verifies = [nameof(VerifiedParticular.SourceOfWealth), nameof(VerifiedParticular.SourceOfFunds)],
            Method = nameof(VerificationMethod.Other),
            Documents = [agreement, statement],
            VerifiedOn = today,
            Note = SourcesNote,
            RowVersion = await RowVersionAsync(actor, adviser, customerId, cancellationToken)
        }, cancellationToken);
    }

    /// <summary>Records a supporting document, or a bank statement, with a sample copy where the host takes copies.</summary>
    private static async Task<Guid> RecordSupportingAsync(
        IServiceProvider services,
        IRichSeedActor actor,
        Guid adviser,
        Guid customerId,
        Guid partyId,
        RecordIdentityDocumentCommand command,
        CancellationToken cancellationToken)
    {
        var document = await actor.SendAsync(adviser, command, cancellationToken);
        if (services.GetRequiredService<IOptions<IdentityDocumentStorageOptions>>().Value.UploadEnabled)
        {
            await actor.SendAsync(adviser, new UploadIdentityDocumentFileCommand
            {
                CustomerId = customerId,
                DocumentId = document,
                ContentType = "image/png",
                Content = new MemoryStream(SampleImage())
            }, cancellationToken);
        }

        return document;
    }

    /// <summary>The Customer's Adviser submits the record.</summary>
    private static async Task SubmitAsync(
        IServiceProvider services,
        RichSeedPeopleDirectory directory,
        PlannedCustomer customer,
        CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var adviser = directory[customer.AdviserEmail];
        var customerId = directory[customer.Email];
        await actor.SendAsync(adviser, new SubmitDueDiligenceCommand
        {
            CustomerId = customerId,
            RowVersion = await RowVersionAsync(actor, adviser, customerId, cancellationToken)
        }, cancellationToken);
    }

    /// <summary>The demo TenantAdmin approves with <paramref name="rating"/>, or declines when it is null.</summary>
    private static async Task DecideAsync(
        IServiceProvider services,
        RichSeedPeopleDirectory directory,
        PlannedCustomer customer,
        string? rating,
        CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var customerId = directory[customer.Email];
        var tenantAdmin = directory[DevelopmentIdentitySeeder.TenantAdminEmail];
        var rowVersion = await RowVersionAsync(actor, tenantAdmin, customerId, cancellationToken);
        if (rating is null)
        {
            await actor.SendAsync(tenantAdmin, new DeclineDueDiligenceCommand
            {
                CustomerId = customerId,
                Note = "The source of funds is not shown. Please ask for a payslip or a bank statement.",
                RowVersion = rowVersion
            }, cancellationToken);
            return;
        }

        // Due-diligence-screening §9.1: no worker answers during a seed, so the demo TenantAdmin records an own search of
        // the Customer party before each approval.
        var item = await actor.SendAsync(tenantAdmin, new GetCustomerDueDiligenceQuery(customerId), cancellationToken);
        await OwnSearchAsync(services, tenantAdmin, customerId, item.Parties[0].Id, rowVersion, [], cancellationToken);
        await actor.SendAsync(tenantAdmin, new ApproveDueDiligenceCommand
        {
            CustomerId = customerId,
            Level = item.Level,
            RiskRating = rating,
            RiskRatingReason = rating switch
            {
                "High" => "A large single deposit from the sale of a business. The source is a documented sale to an unrelated buyer.",
                "Medium" => "Self-employed; deposits vary from month to month.",
                _ => "New Zealand resident, salary earner, deposits as expected for the stated purpose."
            },
            RowVersion = rowVersion
        }, cancellationToken);
    }

    /// <summary>Due-diligence-screening §9.1: an entry a person of the firm found, of an invented namesake of
    /// <paramref name="customer"/> on an invented list.</summary>
    private static OwnSearchHitBody Namesake(PlannedCustomer customer, ScreeningHitKind kind) => new()
    {
        Kind = kind.ToString(),
        Name = customer.Name,
        ListName = kind == ScreeningHitKind.Sanctions ? "Sample consolidated sanctions list" : "Sample list of prominent public functions",
        Detail = kind == ScreeningHitKind.Sanctions
            ? "Sample entry: an invented designation of an invented person."
            : "Sample entry: an invented namesake, a former mayor of an invented city.",
        DateOfBirth = "1948-03-03"
    };

    /// <summary>Due-diligence-screening §9.1: the demo TenantAdmin records an own search of the Customer party that found
    /// <paramref name="found"/>; returns the hit it opened.</summary>
    private static async Task<ScreeningHitDto> SearchWithHitAsync(
        IServiceProvider services,
        RichSeedPeopleDirectory directory,
        PlannedCustomer customer,
        OwnSearchHitBody found,
        CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var tenantAdmin = directory[DevelopmentIdentitySeeder.TenantAdminEmail];
        var customerId = directory[customer.Email];
        var item = await actor.SendAsync(tenantAdmin, new GetCustomerDueDiligenceQuery(customerId), cancellationToken);
        await OwnSearchAsync(services, tenantAdmin, customerId, item.Parties[0].Id, item.RowVersion, [found], cancellationToken);
        return await OpenHitAsync(actor, tenantAdmin, customerId, cancellationToken);
    }

    private static async Task<ScreeningHitDto> OpenHitAsync(IRichSeedActor actor, Guid person, Guid customerId, CancellationToken cancellationToken)
    {
        var read = await actor.SendAsync(person, new GetCustomerScreeningQuery(customerId), cancellationToken);
        return read.Parties.SelectMany(party => party.Hits).First(hit => hit.Status == nameof(ScreeningHitStatus.Open));
    }

    /// <summary>The hit as it is now, for its row version.</summary>
    private static async Task<ScreeningHitDto> HitAsync(IRichSeedActor actor, Guid person, Guid customerId, Guid hitId, CancellationToken cancellationToken)
    {
        var read = await actor.SendAsync(person, new GetCustomerScreeningQuery(customerId), cancellationToken);
        return read.Parties.SelectMany(party => party.Hits).Single(hit => hit.Id == hitId);
    }

    /// <summary>
    /// Due-diligence-screening §9.1: the demo TenantAdmin finds an invented namesake as a politically exposed person and
    /// marks the hit as a match; the Customer's Adviser prepares a change at the enhanced level with that circumstance,
    /// and the demo TenantAdmin approves it.
    /// </summary>
    private static async Task PoliticallyExposedAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        RichSeedPeopleDirectory directory,
        PlannedCustomer customer,
        CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var tenantAdmin = directory[DevelopmentIdentitySeeder.TenantAdminEmail];
        var customerId = directory[customer.Email];
        var hit = await SearchWithHitAsync(services, directory, customer, Namesake(customer, ScreeningHitKind.PoliticallyExposedPerson),
            cancellationToken);
        await actor.SendAsync(tenantAdmin, new MatchScreeningHitCommand
        {
            CustomerId = customerId,
            HitId = hit.Id,
            Note = "Sample data: the firm confirmed with the Customer that the entry is them.",
            RowVersion = hit.RowVersion
        }, cancellationToken);

        var adviser = directory[customer.AdviserEmail];
        await actor.SendAsync(adviser, new StartDueDiligenceSubmissionCommand
        {
            CustomerId = customerId,
            RowVersion = await RowVersionAsync(actor, adviser, customerId, cancellationToken)
        }, cancellationToken);
        await PrepareEnhancedAsync(services, settings, directory, customer, verifySources: true, cancellationToken,
            EnhancedCircumstance.PoliticallyExposedPerson);
        await SubmitAsync(services, directory, customer, cancellationToken);
        await DecideAsync(services, directory, customer, "Medium", cancellationToken);
    }

    /// <summary>
    /// Due-diligence-screening §9.1: an own search of a submitted record with a hit, left Open, proposed as not a match,
    /// or made NotAMatch by the two demo TenantAdmins and approved after it.
    /// </summary>
    private static async Task HitStateAsync(
        IServiceProvider services,
        RichSeedPeopleDirectory directory,
        PlannedCustomer customer,
        string state,
        CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var tenantAdmin = directory[DevelopmentIdentitySeeder.TenantAdminEmail];
        var second = directory[DevelopmentIdentitySeeder.DemoSecondTenantAdminEmail];
        var customerId = directory[customer.Email];
        var hit = await SearchWithHitAsync(services, directory, customer, Namesake(customer, ScreeningHitKind.PoliticallyExposedPerson),
            cancellationToken);
        if (state == "HitOpen")
        {
            return;
        }

        await actor.SendAsync(tenantAdmin, new DismissScreeningHitCommand
        {
            CustomerId = customerId,
            HitId = hit.Id,
            Note = "Sample data: the entry was born in 1948; the passport we saw gives another year.",
            RowVersion = hit.RowVersion
        }, cancellationToken);
        if (state == "HitProposed")
        {
            return;
        }

        await actor.SendAsync(second, new ConfirmScreeningHitCommand
        {
            CustomerId = customerId,
            HitId = hit.Id,
            RowVersion = (await HitAsync(actor, second, customerId, hit.Id, cancellationToken)).RowVersion
        }, cancellationToken);
        await DecideAsync(services, directory, customer, "Low", cancellationToken);
    }

    /// <summary>
    /// Due-diligence-screening §9.1: on a database the seed ran on before screening existed, each rich-seed Customer with
    /// an approved record gets an own search with no hit by the demo TenantAdmin, once: nothing when a rich-seed Customer
    /// has a screening. Returns the number of own searches it wrote.
    /// </summary>
    private static async Task<int> TopUpScreeningAsync(
        IServiceProvider services,
        PeoplePlan people,
        RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken)
    {
        List<string> emails;
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var records = db.DueDiligenceRecords.IgnoreQueryFilters()
                .Where(record => db.DomainUsers.Any(person => person.Id == record.CustomerId && person.Email.StartsWith("rich-customer-")));
            if (await db.DueDiligenceScreenings.IgnoreQueryFilters()
                    .AnyAsync(screening => records.Any(record => record.Id == screening.RecordId), cancellationToken))
            {
                return 0;
            }

            emails = await records.Where(record => record.Status == DueDiligenceSubmissionStatus.Approved)
                .Join(db.DomainUsers.IgnoreQueryFilters(), record => record.CustomerId, person => person.Id, (_, person) => person.Email)
                .ToListAsync(cancellationToken);
        }

        var actor = services.GetRequiredService<IRichSeedActor>();
        var tenantAdmin = directory[DevelopmentIdentitySeeder.TenantAdminEmail];
        foreach (var customer in people.Customers.Where(customer => emails.Contains(customer.Email)))
        {
            var customerId = directory[customer.Email];
            var item = await actor.SendAsync(tenantAdmin, new GetCustomerDueDiligenceQuery(customerId), cancellationToken);
            await OwnSearchAsync(services, tenantAdmin, customerId, item.Parties[0].Id, item.RowVersion, [], cancellationToken);
        }

        return emails.Count;
    }

    /// <summary>Due-diligence-screening §9.1: the text of every own search the seed records.</summary>
    public const string OwnSearchText = "Sample data: an invented search of invented lists.";

    /// <summary>Due-diligence-screening §9.1: <paramref name="person"/> records an own search of the party, with
    /// <paramref name="hits"/> found.</summary>
    private static async Task OwnSearchAsync(
        IServiceProvider services,
        Guid person,
        Guid customerId,
        Guid partyId,
        string? rowVersion,
        List<OwnSearchHitBody?> hits,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime);
        await services.GetRequiredService<IRichSeedActor>().SendAsync(person, new RecordOwnSearchCommand
        {
            CustomerId = customerId,
            PartyId = partyId,
            Searched = OwnSearchText,
            SearchedOn = today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            Hits = hits,
            RowVersion = rowVersion
        }, cancellationToken);
    }

    /// <summary>The Customer's Adviser starts a new submission and writes a new address in it.</summary>
    private static async Task StartChangeAsync(
        IServiceProvider services,
        RichSeedPeopleDirectory directory,
        PlannedCustomer customer,
        CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var adviser = directory[customer.AdviserEmail];
        var customerId = directory[customer.Email];
        await actor.SendAsync(adviser, new StartDueDiligenceSubmissionCommand
        {
            CustomerId = customerId,
            RowVersion = await RowVersionAsync(actor, adviser, customerId, cancellationToken)
        }, cancellationToken);
        var item = await actor.SendAsync(adviser, new GetCustomerDueDiligenceQuery(customerId), cancellationToken);
        var person = item.Parties[0].Person!;
        var relationship = item.Relationship;
        await actor.SendAsync(adviser, new SaveCustomerDueDiligenceCommand
        {
            Path = customerId,
            HolderKind = "Individual",
            Parties =
            [
                new DueDiligencePartyBody
                {
                    Id = item.Parties[0].Id,
                    Role = "Customer",
                    Person = new DueDiligencePersonBody
                    {
                        FirstName = person.FirstName,
                        FamilyName = person.FamilyName,
                        DateOfBirth = person.DateOfBirth?.ToString("yyyy-MM-dd"),
                        Address = new DueDiligenceAddressBody { Lines = [$"12 {ChangedAddressLine}", "Christchurch 8011"], Country = "NZ" }
                    }
                }
            ],
            Relationship = new DueDiligenceRelationshipBody
            {
                Purpose = relationship.Purpose,
                SourceOfFunds = relationship.SourceOfFunds,
                ExpectedActivity = relationship.ExpectedActivity,
                SourceOfWealth = relationship.SourceOfWealth
            },
            Enhanced = item.Enhanced is { } enhanced
                ? new DueDiligenceEnhancedBody
                {
                    Circumstances = [.. enhanced.Circumstances],
                    Reason = enhanced.Reason,
                    Examines = [.. enhanced.Examines]
                }
                : null,
            RowVersion = item.RowVersion
        }, cancellationToken);

        // Due-diligence-enhanced R17: at the enhanced level the new address is verified again before a submit.
        if (item.Enhanced is not null)
        {
            var partyId = item.Parties[0].Id;
            var bill = await RecordSupportingAsync(services, actor, adviser, customerId, partyId, new RecordIdentityDocumentCommand
            {
                CustomerId = customerId,
                PartyId = partyId,
                Type = nameof(IdentityDocumentType.UtilityDocument),
                Description = "Electricity bill at the new address"
            }, cancellationToken);
            await actor.SendAsync(adviser, new RecordIdentityVerificationCommand
            {
                CustomerId = customerId,
                PartyId = partyId,
                Verifies = [nameof(VerifiedParticular.Address)],
                Method = nameof(VerificationMethod.Other),
                Documents = [bill],
                VerifiedOn = services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime.ToString("yyyy-MM-dd"),
                Note = "Bill received by email from the Customer at the new address.",
                RowVersion = await RowVersionAsync(actor, adviser, customerId, cancellationToken)
            }, cancellationToken);
        }
    }

    private static SaveCustomerDueDiligenceCommand Write(
        RichSeedSettings settings,
        PlannedCustomer customer,
        Guid customerId,
        Guid? partyId,
        bool complete,
        string street,
        string? rowVersion,
        bool enhanced = false,
        EnhancedCircumstance circumstance = EnhancedCircumstance.AssessedRisk)
    {
        var random = Random(settings, customer);
        var (firstName, familyName) = Split(customer.Name);
        return new SaveCustomerDueDiligenceCommand
        {
            Path = customerId,
            HolderKind = "Individual",
            Parties =
            [
                new DueDiligencePartyBody
                {
                    Id = partyId,
                    Role = "Customer",
                    Person = new DueDiligencePersonBody
                    {
                        FirstName = firstName,
                        FamilyName = familyName,
                        DateOfBirth = new DateOnly(1950, 1, 1).AddDays(random.Next(365 * 50)).ToString("yyyy-MM-dd"),
                        Address = new DueDiligenceAddressBody
                        {
                            Lines = [$"{random.Next(1, 200)} {street}", "Wellington 6011"],
                            Country = "NZ"
                        }
                    }
                }
            ],
            Relationship = new DueDiligenceRelationshipBody
            {
                Purpose = complete ? Purpose : null,
                SourceOfFunds = enhanced ? EnhancedSourceOfFunds : SourceOfFunds,
                ExpectedActivity = ExpectedActivity,
                SourceOfWealth = enhanced ? SourceOfWealth : null
            },
            Enhanced = enhanced
                ? new DueDiligenceEnhancedBody
                {
                    Circumstances = [circumstance.ToString()],
                    Reason = circumstance == EnhancedCircumstance.PoliticallyExposedPerson ? PoliticallyExposedReason : EnhancedReason,
                    Examines = [nameof(ExaminedSource.SourceOfWealth), nameof(ExaminedSource.SourceOfFunds)]
                }
                : null,
            RowVersion = rowVersion
        };
    }

    private static async Task<string?> RowVersionAsync(
        IRichSeedActor actor, Guid person, Guid customerId, CancellationToken cancellationToken) =>
        (await actor.SendAsync(person, new GetCustomerDueDiligenceQuery(customerId), cancellationToken)).RowVersion;

    /// <summary>A picture of a card that says it is a sample, as a PNG.</summary>
    private static byte[] SampleImage()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        return Document.Create(document => document.Page(page =>
            {
                page.Size(new PageSize(320, 200));
                page.Margin(16);
                page.PageColor(Colors.Grey.Lighten4);
                page.Content().Column(column =>
                {
                    column.Item().Text("SAMPLE").FontSize(36).Bold().FontColor(Colors.Red.Medium);
                    column.Item().Text("Invented for the demo. Not an identity document.").FontSize(12);
                });
            }))
            .GenerateImages(new ImageGenerationSettings { ImageFormat = ImageFormat.Png, RasterDpi = 72 })
            .First();
    }

    private static List<PlannedCustomer> Active(PeoplePlan people) =>
        people.Customers.Where(customer => !customer.Disabled).ToList();

    /// <summary>The number at the end of the name in the email, <c>01</c> of <c>rich-customer-01@localhost</c>.</summary>
    private static string NumberOf(PlannedCustomer customer) => customer.Email.Split('@')[0].Split('-')[^1];

    /// <summary>Rich-seed-fund-tax R4: one of the Customers numbered on their own, beside those of rich-demo-seed R10.</summary>
    private static bool IsOfTheFund(PlannedCustomer customer) => customer.Email.StartsWith("rich-investor-", StringComparison.Ordinal);

    /// <summary>Due-diligence-identity-checks §9.1: the date of birth <see cref="Write"/> gives the Customer, so that the
    /// simulator's seed can hold records of the same invented people.</summary>
    public static DateOnly DateOfBirthOf(RichSeedSettings settings, PlannedCustomer customer) =>
        new DateOnly(1950, 1, 1).AddDays(Random(settings, customer).Next(365 * 50));

    private static Random Random(RichSeedSettings settings, PlannedCustomer customer) =>
        RichSeedRandom.For(settings.Seed, IsOfTheFund(customer) ? "due-diligence-fund" : "due-diligence", int.Parse(NumberOf(customer)));

    /// <summary>The first word as the first name and the rest as the family name; a name of one word is a family
    /// name.</summary>
    private static (string? FirstName, string FamilyName) Split(string name)
    {
        var space = name.IndexOf(' ', StringComparison.Ordinal);
        return space < 0 ? (null, name) : (name[..space], name[(space + 1)..]);
    }
}

/// <summary>Due-diligence-entities §9.1: a Customer the rich seed adds for a company or a trust.</summary>
public sealed record PlannedEntityCustomer(string Email, string Name, HolderKind Kind);
