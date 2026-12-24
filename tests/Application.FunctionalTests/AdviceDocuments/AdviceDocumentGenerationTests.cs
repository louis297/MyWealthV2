using System.Net;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.AdvisoryFees;
using MyWealthV2.Application.FunctionalTests.Disclosure;
using MyWealthV2.Application.FunctionalTests.FactFinds;
using MyWealthV2.Application.FunctionalTests.GoalProjections;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.RiskProfiles;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ValueObjects;
using static MyWealthV2.Application.FunctionalTests.AdviceDocuments.AdviceDocumentHttp;
using TradeConfirmationHttp = MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceDocuments;

/// <summary>Advice-document R13 to R18, R26, R34: what the file of a given record is made from, whenever it is made.</summary>
[Parallelizable]
public class AdviceDocumentGenerationTests : TestBase
{
    private static readonly DateOnly GivenOn = new(2026, 12, 22);

    [SetUp]
    public void ClearScheduler() => Scheduler.Clear();

    [Test]
    public async Task TheFile_HasTheSevenParts_WithWhatTheGiveKept_AndTheTermsOfTheGivenDay()
    {
        var world = await FirmAsync();
        var (record, _) = await FullRecordAsync(world);

        var text = await MadeAsync(world, record);

        ShouldHoldInOrder(text,
            "Advice Document", AdviceHttp.Title, $"For: {world.Customer.Name}", "Given on 2026-12-22, by email",
            $"Your adviser: {world.Adviser.Name}", $"Reference: {record.ToString("D")[..8]}",
            "What this advice covers", "An investment plan for the savings", "We explained this to you on 2026-12-21.",
            "What we recommend", "1. A new account: put this account into the portfolio Growth 80/20.",
            "The portfolio as it was on 2026-12-22", "100 %",
            "Our firm lists this portfolio for your risk profile (Growth).", "You will not need this money for 25 years.",
            $"The goals this serves: {FactFindHttp.GoalName}",
            "Other advice", "Keep three months of spending at the bank.",
            "What this advice rests on", "As you told us; version 1.", "Salary 95,000.00 NZD", "Your risk profile", "Growth",
            "What it costs", "The fees of North Advisory on 2026-12-22.", "500,000.00 NZD 0.75 %", "Fee on a trade",
            "At least 15.00 NZD", "At most 400.00 NZD",
            "About North Advisory", $"{world.Adviser.Name} is a financial adviser and gives advice on behalf of North Advisory.",
            "What we give advice on", "This is the disclosure statement of North Advisory, version 1.",
            "About this document", "It is not new advice.");
        text.ShouldNotContain("Our firm earns its advisory fee.");
        text.ShouldNotContain("We met twice.");
        text.ShouldNotContain("0.9 %", Case.Sensitive, "the advisory fee schedule that starts after the given day");
    }

    // R14, R18: everything that the document reads is changed between the give and the making.
    [Test]
    public async Task MadeLater_ItPrintsWhatTheRecordKept()
    {
        var world = await FirmAsync();
        var (record, portfolio) = await FullRecordAsync(world);
        await TradeConfirmationHttp.DeliverEventsAsync();
        var (token, customer) = (world.TenantAdmin.AccessToken, world.Customer.PublicId);

        await DisclosureHttp.WriteStatementAsync(world.Tenant.PublicId, 1, sections: ["Limits"], materialChanges: ["Limits"]);
        await DisclosureHttp.WriteAdviserAsync(token, world.Adviser.PublicId, 1, financialAdviser: false, reliability: "A LATER EVENT");
        var factFind = await FactFindHttp.GetAsync(token, customer);
        await FactFindHttp.SaveAsync(
            token, customer, FactFindHttp.GoalsBody(FactFindHttp.RowVersionOf(factFind), FactFindHttp.Goal("A LATER GOAL")));
        await AdviceHttp.StatePurposeAsync(token, portfolio, "Balanced");
        await AdviceHttp.InDatabaseAsync(db => db.Portfolios.IgnoreQueryFilters().Where(row => row.PublicId == portfolio)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Name, "A LATER NAME")));
        var line = await DisclosureHttp.RecordAsync(token, customer, DisclosureHttp.LineBody(["Limits"], statementVersion: 2));
        line.ShouldNotBe(Guid.Empty);

        var text = await RunSoleAsync(world);

        ShouldHoldInOrder(text,
            "put this account into the portfolio Growth 80/20.", "Our firm lists this portfolio for your risk profile (Growth).",
            FactFindHttp.GoalName, "As you told us; version 1.", "Salary 95,000.00 NZD", "500,000.00 NZD 0.75 %",
            "is a financial adviser and gives advice on behalf of", "What we give advice on",
            "This is the disclosure statement of North Advisory, version 1.");
        text.ShouldNotContain("LATER");
        SnapshotOf((await ExecutionsAsync(world.Tenant.Id)).Single()).AdviceRecordId.ShouldBe(record);
    }

    // Advice-records R25, R27: the Customer had another Adviser when the record was given.
    [Test]
    public async Task ARecordThatNamesAFormerAdviser_PrintsThemAndTheirStatement()
    {
        var world = await FirmAsync();
        var (token, customer) = (world.TenantAdmin.AccessToken, world.Customer.PublicId);
        var bob = world.OtherCustomer.AdviserId!.Value;
        await DisclosureHttp.WriteAdviserAsync(token, await DisclosureHttp.PublicIdAsync(bob), 0);
        await DisclosureHttp.AdviserWrittenOnAsync(bob, 1, GivenOn.AddDays(-2));
        var record = await AdviceHttp.OpenAsync(token, customer, AdviceHttp.Body());
        await DisclosureHttp.ReassignAsync(customer, bob);
        await AdviceHttp.GiveAsync(token, customer, record, adviserId: world.Adviser.PublicId);

        var text = await MadeAsync(world, record);

        ShouldHoldInOrder(text,
            $"Your adviser: {world.Adviser.Name}",
            $"{world.Adviser.Name} is a financial adviser and gives advice on behalf of North Advisory.");
        text.ShouldNotContain("Bob Adviser");
    }

    // Goal-projections R35, R36: the figures that the give kept, whatever changed before the file was made.
    [Test]
    public async Task AProjection_IsPrintedAsTheGiveKeptIt()
    {
        var world = await GrantedAsync();
        var (token, customer) = (world.TenantAdmin.AccessToken, world.Customer.PublicId);
        var goal = await GoalProjectionHttp.RetireAsync(token, customer);
        var record = await AdviceHttp.OpenAsync(
            token, customer, AdviceHttp.Body().With("projections", new JsonArray(GoalProjectionHttp.Projection(goal))));
        await AdviceHttp.GiveAsync(token, customer, record);
        await TradeConfirmationHttp.DeliverEventsAsync();
        var written = await AdviceHttp.Send(
            HttpMethod.Put, GoalProjectionHttp.AssumptionsPath(world.Tenant.PublicId),
            (await AccountHttp.SignInSystemAdmin()).AccessToken,
            GoalProjectionHttp.AssumptionsBody().With("inflationPercent", 9).With("basis", "A LATER BASIS"));
        written.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await GoalProjectionHttp.SaveGoalsAsync(
            token, customer, GoalProjectionHttp.Goal("A LATER GOAL", GoalProjectionHttp.InYears(3), id: goal));

        var text = await RunSoleAsync(world);

        ShouldHoldInOrder(text,
            "What this advice rests on", "What this may lead to", "These are estimates, not promises.",
            $"Retire at 65, by {GoalProjectionHttp.InYears(25)}", "About 326,000 NZD on that day, in today's money.",
            "about 270 NZD a week", "Starting amount 50,000.00 NZD", "Assumed inflation 2 % a year",
            "The assumptions are those of North Advisory, version 1.", "New Zealand Superannuation", "About this document");
        text.ShouldNotContain("LATER");
    }

    // R15 (e), (f): on the given day the firm had written neither statement.
    [Test]
    public async Task AStatementWrittenAfterTheGivenDay_IsNotPrinted()
    {
        var world = await GrantedAsync();
        await DisclosureHttp.WriteStatementAsync(world.Tenant.PublicId, 0);
        await DisclosureHttp.WriteAdviserAsync(world.TenantAdmin.AccessToken, world.Adviser.PublicId, 0);
        await DisclosureHttp.WrittenOnAsync(world.Tenant.Id, 1, GivenOn.AddDays(1));
        await DisclosureHttp.AdviserWrittenOnAsync(world.Adviser.Id, 1, GivenOn.AddDays(1));
        var record = await GivenAsync(world);

        var text = await MadeAsync(world, record);

        text.ShouldContain("About this document");
        text.ShouldNotContain("About North Advisory");
        text.ShouldNotContain("What it costs");
        text.ShouldContain("This advice rests on no record of your financial situation and goals.");
        text.ShouldContain("No risk profile was recorded for you when this advice was given.");
    }

    // R15 (e), (f): the day of a write is the day in New Zealand (advice-disclosure R29), also when the give is recorded later.
    [Test]
    public async Task AStatementWrittenOnTheMorningAfterTheGivenDay_IsNotPrinted()
    {
        var world = await FirmAsync();
        var morning = DisclosureHttp.MorningOf(GivenOn.AddDays(1));
        await DisclosureHttp.WriteStatementAsync(world.Tenant.PublicId, 1, sections: ["Limits"], materialChanges: ["Limits"]);
        await DisclosureHttp.WrittenAtAsync(world.Tenant.Id, 2, morning);
        await DisclosureHttp.WriteAdviserAsync(world.TenantAdmin.AccessToken, world.Adviser.PublicId, 1, reliability: "A LATER EVENT");
        await DisclosureHttp.AdviserWrittenAtAsync(world.Adviser.Id, 2, morning);

        var text = await MadeAsync(world, await GivenAsync(world));

        text.ShouldContain("This is the disclosure statement of North Advisory, version 1.");
        text.ShouldNotContain("LATER");
    }

    // R15 (e), (f), R18: a version of the given day itself, written after the give, is not what the Customer was given.
    [Test]
    public async Task AStatementWrittenAfterTheGive_OnTheSameDay_IsNotPrinted()
    {
        var world = await FirmAsync();
        var (token, customer) = (world.TenantAdmin.AccessToken, world.Customer.PublicId);
        var record = await AdviceHttp.OpenAsync(token, customer, AdviceHttp.Body());
        await AdviceHttp.GiveAsync(token, customer, record, givenOn: $"{DisclosureHttp.Today:yyyy-MM-dd}");
        await TradeConfirmationHttp.DeliverEventsAsync();
        await DisclosureHttp.WriteStatementAsync(world.Tenant.PublicId, 1, sections: ["Limits"], materialChanges: ["Limits"]);
        await DisclosureHttp.WriteAdviserAsync(token, world.Adviser.PublicId, 1, reliability: "A LATER EVENT");

        var text = await RunSoleAsync(world);

        text.ShouldContain("This is the disclosure statement of North Advisory, version 1.");
        text.ShouldContain("is a financial adviser and gives advice on behalf of");
        text.ShouldNotContain("LATER");
    }

    // R13, R20: the later document names the earlier record, and the earlier document stays as it is.
    [Test]
    public async Task ARecordThatReplacesOne_NamesIt_UnlessTheEarlierOneWasWithdrawn()
    {
        var world = await GrantedAsync();
        var earlier = await GivenAsync(world, title: "The first plan");
        await TradeConfirmationHttp.DeliverEventsAsync();
        await RunAsync((await ExecutionsAsync(world.Tenant.Id)).Single().PublicId);
        var later = await GivenAsync(world, title: "The second plan", replaces: earlier);
        await TradeConfirmationHttp.DeliverEventsAsync();

        (await RunAndReadAsync(world, later)).ShouldContain("This advice replaces our advice \"The first plan\" of 2026-12-22.");
        (await ExecutionsAsync(world.Tenant.Id)).Select(row => row.Status).ShouldBe(["Succeeded", "Succeeded"]);
        (await ReadFileAsync(world, earlier)).ShouldContain("The first plan");

        await WithdrawAsync(world, later);
        await WithdrawAsync(world, earlier);
        (await ReadFileAsync(world, later)).ShouldContain("The second plan");
    }

    // R16: a refusal ends the execution, writes no file and says no value.
    [Test]
    public async Task ARecordThatWasWithdrawn_IsRefused_AndSoIsOneThatIsNotFoundOrNotGiven()
    {
        var world = await GrantedAsync();
        var (token, customer) = (world.TenantAdmin.AccessToken, world.Customer.PublicId);
        var withdrawn = await GivenAsync(world);
        await TradeConfirmationHttp.DeliverEventsAsync();
        await WithdrawAsync(world, withdrawn);
        await RunAsync((await ExecutionsAsync(world.Tenant.Id)).Single().PublicId);
        await ShouldBeRefusedAsync(withdrawn, "This advice record was withdrawn.");

        var preparing = await AdviceHttp.OpenAsync(token, customer, AdviceHttp.TitleOnly());
        await RunStoredAsync(world, customer, preparing);
        await ShouldBeRefusedAsync(preparing, "This advice record is not given.");

        var unknown = Guid.NewGuid();
        await RunStoredAsync(world, customer, unknown);
        await ShouldBeRefusedAsync(unknown, "The advice record of this document was not found.");

        var given = await GivenAsync(world);
        await RunStoredAsync(world, world.OtherCustomer.PublicId, given);
        await ShouldBeRefusedAsync(given, "The advice record of this document was not found.");

        async Task ShouldBeRefusedAsync(Guid record, string message)
        {
            var execution = (await ExecutionsAsync(world.Tenant.Id)).Single(row => SnapshotOf(row).AdviceRecordId == record);
            (execution.Status, execution.FailureKind, execution.ErrorMessage, execution.ResultStorageKey)
                .ShouldBe(("Failed", "Refused", message, null));
        }
    }

    // R16: a record of another Tenant is not found, whatever the snapshot says.
    [Test]
    public async Task ARecordOfAnotherTenant_IsRefused()
    {
        var north = await GrantedAsync();
        var south = await GrantedAsync("South Advisory", "south-advisory");
        var record = await GivenAsync(south);

        await RunStoredAsync(north, south.Customer.PublicId, record);

        var execution = (await ExecutionsAsync(north.Tenant.Id)).ShouldHaveSingleItem();
        (execution.Status, execution.ErrorMessage).ShouldBe(("Failed", "The advice record of this document was not found."));
    }

    // R34.
    [Test]
    public async Task MakingADocument_WritesNoDisclosureLine()
    {
        var world = await FirmAsync();

        await MadeAsync(world, await GivenAsync(world));

        (await DisclosureHttp.StoredAsync<DisclosureLine>(world.Tenant.Id)).ShouldBe(0);
    }

    /// <summary>A firm with the grant, version 1 of both statements, and fee schedules, all of before the given day; and an
    /// advisory fee schedule that starts after it.</summary>
    private static async Task<NominatedWorld> FirmAsync()
    {
        var world = await GrantedAsync();
        await DisclosureHttp.WriteStatementAsync(world.Tenant.PublicId, 0);
        await DisclosureHttp.WriteAdviserAsync(world.TenantAdmin.AccessToken, world.Adviser.PublicId, 0);
        await DisclosureHttp.WrittenOnAsync(world.Tenant.Id, 1, GivenOn.AddDays(-2));
        await DisclosureHttp.AdviserWrittenOnAsync(world.Adviser.Id, 1, GivenOn.AddDays(-2));
        await AdvisoryFeeDb.InsertScheduleAsync(world.Tenant.Id, "NZD", GivenOn.AddDays(-100), AdvisoryFeeDb.S1);
        await AdvisoryFeeDb.InsertScheduleAsync(world.Tenant.Id, "NZD", GivenOn.AddDays(1), AdvisoryFeeDb.S2);
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var dollar = scope.ServiceProvider.GetRequiredService<ICurrencyCatalog>().TryGet("NZD")!;
        await AdviceHttp.InDatabaseAsync(async db =>
        {
            foreach (var (from, minimum, cap) in new[] { (-200, 5m, 90m), (-100, 15m, 400m), (1, 25m, 700m) })
            {
                var schedule = TradeFeeSchedule.Create(
                    world.Tenant.Id, dollar, GivenOn.AddDays(from), minimum, cap, [new FeeBand(0m, 0.35m)],
                    GivenOn.AddDays(-300));
                schedule.CreatedBy = "test";
                db.TradeFeeSchedules.Add(schedule);
            }

            await db.SaveChangesAsync();
        });
        return world;
    }

    /// <summary>The record of §1.1, given: a fact find, the profile Growth, and one recommendation that names a goal and a
    /// portfolio the firm lists for the profile.</summary>
    private static async Task<(Guid Record, Guid Portfolio)> FullRecordAsync(NominatedWorld world)
    {
        var (token, customer) = (world.TenantAdmin.AccessToken, world.Customer.PublicId);
        var factFind = await FactFindHttp.SaveAsync(token, customer, FactFindHttp.FullBody());
        await RiskProfileHttp.RecordAsync(token, customer, RiskProfileHttp.AssessmentBody(RiskProfileHttp.Riley));
        var portfolio = await AdviceHttp.PortfolioAsync(token, "Growth 80/20");
        await AdviceHttp.StatePurposeAsync(token, portfolio, "Growth");
        var record = await GivenAsync(
            world,
            recommendations: AdviceHttp.Recommendation("Assign", null, portfolio, null, FactFindHttp.GoalsOf(factFind)[0].Id));
        return (record, portfolio);
    }

    /// <summary>Delivers the event of the give, runs the job and returns the text of the file.</summary>
    private static async Task<string> MadeAsync(NominatedWorld world, Guid record)
    {
        await TradeConfirmationHttp.DeliverEventsAsync();
        return await RunAndReadAsync(world, record);
    }

    private static async Task<string> RunSoleAsync(NominatedWorld world) =>
        await RunAndReadAsync(world, SnapshotOf((await ExecutionsAsync(world.Tenant.Id)).Single()).AdviceRecordId);

    private static async Task<string> RunAndReadAsync(NominatedWorld world, Guid record)
    {
        await RunAsync((await OfRecordAsync(world, record)).PublicId);
        return await ReadFileAsync(world, record);
    }

    private static async Task<string> ReadFileAsync(NominatedWorld world, Guid record)
    {
        var execution = await OfRecordAsync(world, record);
        (execution.Status, execution.ErrorMessage).ShouldBe(("Succeeded", null));
        return (await TradeConfirmationHttp.PdfTextAsync(world.Tenant.PublicId, execution.PublicId)).ReplaceLineEndings(" ");
    }

    private static async Task<ReportExecution> OfRecordAsync(NominatedWorld world, Guid record) =>
        (await ExecutionsAsync(world.Tenant.Id)).Single(row => SnapshotOf(row).AdviceRecordId == record);

    /// <summary>Stores an execution that neither the handler nor a route would store, and runs its job.</summary>
    private static async Task RunStoredAsync(NominatedWorld world, Guid customerId, Guid record)
    {
        var id = await AdviceHttp.InDatabaseAsync(async db =>
        {
            var reportId = await db.Reports.Where(row => row.PublicId == ReportId).Select(row => row.Id).SingleAsync();
            var snapshot = new JsonObject { ["customerId"] = customerId, ["adviceRecordId"] = record };
            var execution = ReportExecution.Queue(
                world.Tenant.Id, reportId, "Event", snapshot.ToJsonString(), null, eventKey: $"{Guid.NewGuid():D}:Document");
            execution.CreatedBy = "test";
            db.ReportExecutions.Add(execution);
            await db.SaveChangesAsync();
            return execution.PublicId;
        });
        await RunAsync(id);
    }

    private static void ShouldHoldInOrder(string text, params string[] parts)
    {
        var from = 0;
        foreach (var part in parts)
        {
            var place = text.IndexOf(part, from, StringComparison.Ordinal);
            place.ShouldBeGreaterThanOrEqualTo(0, $"\"{part}\" after \"{text[Math.Max(0, from - 60)..from]}\" in: {text}");
            from = place + part.Length;
        }
    }
}
