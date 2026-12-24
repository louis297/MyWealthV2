using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.AdviceRecords.AdviceHttp;
using DisclosureHttp = MyWealthV2.Application.FunctionalTests.Disclosure.DisclosureHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceRecords;

/// <summary>Advice-disclosure R31 to R34: what an advice record says of the disclosure of its Customer, and what it keeps.</summary>
[Parallelizable]
public class AdviceRecordDisclosureTests : TestBase
{
    private const string Firm = "/advice-records";
    private const string StatementNotGiven =
        "The customer has not been given the statement of the adviser who gave the advice, or it has changed since.";

    private static readonly string[] FirstStage = ["Products", "Limits", "Fees", "Conflicts"];

    [Test]
    public async Task ARecordInPreparation_SaysTheStateOfTheMoment_OnItsItemAndOnItsLines()
    {
        var world = await DisclosureHttp.WrittenAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var record = await OpenNamedAsync(world, world.Customer, "Mine");
        await OpenNamedAsync(world, world.OtherCustomer, "Another customer's");
        await ShouldSayAsync("Incomplete");

        await DiscloseAsync(world);
        await ShouldSayAsync("Complete");
        (await LinesAsync(world.TenantAdmin.AccessToken, Firm)).ToDictionary(line => TextOf(line, "title")!, LineSays)
            .ShouldBe(new Dictionary<string, string?> { ["Another customer's"] = "Incomplete", ["Mine"] = "Complete" }, ignoreOrder: true);

        await DisclosureHttp.WriteStatementAsync(world.Tenant.PublicId, 1, materialChanges: ["Fees"]);
        await ShouldSayAsync("Incomplete");

        async Task ShouldSayAsync(string state)
        {
            ItemSays(await GetAsync(token, customer, record)).ShouldBe(state);
            LineSays((await LinesAsync(token, Path(customer))).Single()).ShouldBe(state);
            LineSays((await LinesAsync(token, Firm)).Single()).ShouldBe(state);
        }
    }

    [Test]
    public async Task AGive_KeepsTheStateOfTheDayOfTheAdvice_AndNothingChangesItLater()
    {
        var world = await DisclosureHttp.WrittenAsync();
        await WrittenEarlierAsync(world);
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var undisclosed = await OpenNamedAsync(world, world.Customer, "Before the disclosure");
        ItemSays(await GiveAsync(token, customer, undisclosed, Day(-4))).ShouldBe("Incomplete");
        var line = await DiscloseAsync(world, DisclosureHttp.Today.AddDays(-2));
        var earlier = await OpenNamedAsync(world, world.Customer, "On an earlier day");
        var disclosed = await OpenNamedAsync(world, world.Customer, "After the disclosure");
        ItemSays(await GiveAsync(token, customer, earlier, Day(-3))).ShouldBe("Incomplete");
        ItemSays(await GiveAsync(token, customer, disclosed, Day(-2))).ShouldBe("Complete");

        await Send(HttpMethod.Post, $"{DisclosureHttp.LinePath(customer, line)}/withdraw", token, new JsonObject { ["note"] = "Twice." })
            .ShouldBeAsync(HttpStatusCode.NoContent);
        await DisclosureHttp.WriteStatementAsync(world.Tenant.PublicId, 1, materialChanges: ["Fees"]);

        ItemSays(await GetAsync(token, customer, undisclosed)).ShouldBe("Incomplete");
        ItemSays(await GetAsync(token, customer, disclosed)).ShouldBe("Complete");
        await WithdrawRecordAsync(token, customer, disclosed);
        ItemSays(await GetAsync(token, customer, disclosed)).ShouldBe("Complete");
    }

    [Test]
    public async Task TheFilterOfBothLists_TakesWhatWasKept_AndTheStateOfTheMoment()
    {
        var world = await DisclosureHttp.WrittenAsync();
        await WrittenEarlierAsync(world);
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var before = await OpenNamedAsync(world, world.Customer, "Before this was kept");
        await GiveAsync(token, customer, before, Day(-4));
        await KeptNothingAsync(before);
        await GiveAsync(token, customer, await OpenNamedAsync(world, world.Customer, "Incomplete"), Day(-4));
        var withdrawn = await OpenNamedAsync(world, world.Customer, "Withdrawn");
        await GiveAsync(token, customer, withdrawn, Day(-4));
        await WithdrawRecordAsync(token, customer, withdrawn);
        await DiscloseAsync(world, DisclosureHttp.Today.AddDays(-2));
        await GiveAsync(token, customer, await OpenNamedAsync(world, world.Customer, "Complete"), Day(0));
        await OpenNamedAsync(world, world.Customer, "Draft");
        ItemSays(await GetAsync(token, customer, before)).ShouldBeNull();

        foreach (var path in new[] { Path(customer), Firm })
        {
            (await LinesAsync(token, path)).Select(line => (TextOf(line, "title"), LineSays(line))).ShouldBe(
            [
                ("Draft", "Complete"), ("Complete", "Complete"), ("Withdrawn", "Incomplete"), ("Incomplete", "Incomplete"),
                ("Before this was kept", null)
            ]);
            await ShouldListAsync("disclosure=Complete", "Draft", "Complete");
            await ShouldListAsync("disclosure=Incomplete", "Withdrawn", "Incomplete");
            await ShouldListAsync("disclosure=Incomplete&status=Given", "Incomplete");
            foreach (var wrong in new[] { "complete", "0", "None" })
            {
                await Send(HttpMethod.Get, $"{path}?disclosure={wrong}", token).ShouldBeAsync(HttpStatusCode.BadRequest, wrong);
            }

            async Task ShouldListAsync(string filter, params string[] titles) =>
                (await LinesAsync(token, $"{path}?{filter}")).Select(line => TextOf(line, "title")).ShouldBe(titles, $"{path}?{filter}");
        }
    }

    [Test]
    public async Task WithTheSettingOn_AGiveNeedsTheFirstStage_AndSaysWhichPartFails()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var record = await OpenNamedAsync(world, world.Customer, "Under the gate");
        Missing(await GetAsync(token, customer, record)).ShouldBeEmpty();
        await RequireAsync(world);

        await ShouldFailAsync("The firm had no disclosure statement on the day of the advice.");

        await DisclosureHttp.WriteStatementAsync(world.Tenant.PublicId, 0);
        await ShouldFailAsync(
            "The customer has not been given these sections, or they have changed since: Products, Limits, Fees, Conflicts.");

        await DisclosureHttp.RecordAsync(token, customer, DisclosureHttp.LineBody(FirstStage));
        await ShouldFailAsync("The adviser who gave the advice has no adviser statement.");

        await DisclosureHttp.WriteAdviserAsync(world.TenantAdmin.AccessToken, world.Adviser.PublicId, 0);
        await ShouldFailAsync(StatementNotGiven);

        await DisclosureHttp.WriteStatementAsync(world.Tenant.PublicId, 1, materialChanges: ["Fees"]);
        await ShouldFailAsync("The customer has not been given these sections, or they have changed since: Fees.");

        await DisclosureHttp.RecordAsync(token, customer, DisclosureHttp.LineBody(["Fees"], 2, world.Adviser.PublicId, 1));
        Missing(await GetAsync(token, customer, record)).ShouldBeEmpty();
        ItemSays(await GiveAsync(token, customer, record, Day(0))).ShouldBe("Complete");

        async Task ShouldFailAsync(string part)
        {
            var before = await GetAsync(token, customer, record);
            Missing(before).ShouldBe(["Disclosure"], part);
            await ShouldBeRequiredAsync(await ActAsync(token, customer, record, "give", GiveBody(Day(0))), part);
            (await GetAsync(token, customer, record)).GetRawText().ShouldBe(before.GetRawText(), part);
        }
    }

    [Test]
    public async Task ADisclosureAfterTheDayOfTheAdvice_DoesNotCount()
    {
        var world = await DisclosureHttp.WrittenAsync();
        await WrittenEarlierAsync(world);
        await RequireAsync(world);
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var record = await OpenNamedAsync(world, world.Customer, "Before its disclosure");
        await DiscloseAsync(world, DisclosureHttp.Today.AddDays(-2));
        Missing(await GetAsync(token, customer, record)).ShouldBeEmpty();

        await ShouldBeRequiredAsync(
            await ActAsync(token, customer, record, "give", GiveBody(Day(-3))), "The disclosure was given after the day of the advice.");

        ItemSays(await GiveAsync(token, customer, record, Day(-2))).ShouldBe("Complete");
    }

    // R29: the day of a write is the day in New Zealand, also on a morning there, when it is still the day before in UTC.
    [Test]
    public async Task AVersionWrittenOnTheMorningAfterTheAdvice_DoesNotRefuseIt()
    {
        var world = await DisclosureHttp.WrittenAsync();
        await WrittenEarlierAsync(world);
        await RequireAsync(world);
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        await DiscloseAsync(world, DisclosureHttp.Today.AddDays(-5));
        var dayBefore = await OpenNamedAsync(world, world.Customer, "The day before the new version");
        var sameDay = await OpenNamedAsync(world, world.Customer, "The day of the new version");
        await DisclosureHttp.WriteStatementAsync(world.Tenant.PublicId, 1, materialChanges: ["Fees"]);
        await DisclosureHttp.WrittenAtAsync(world.Tenant.Id, 2, DisclosureHttp.MorningOf(DisclosureHttp.Today.AddDays(-2)));

        ItemSays(await GiveAsync(token, customer, dayBefore, Day(-3))).ShouldBe("Complete");

        await ShouldBeRequiredAsync(
            await ActAsync(token, customer, sameDay, "give", GiveBody(Day(-2))),
            "The customer has not been given these sections, or they have changed since: Fees.");
    }

    // R26, R32: the Customer has another Adviser since the advice was given. The first Adviser may have left the firm.
    [TestCase(false)]
    [TestCase(true)]
    public async Task AdviceOfAFormerAdviser_IsMeasuredAgainstTheirStatement_WhenTheGiveNamesThem(bool hasLeft)
    {
        var world = await DisclosureHttp.WrittenAsync();
        await WrittenEarlierAsync(world);
        await RequireAsync(world);
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        await DiscloseAsync(world, DisclosureHttp.Today.AddDays(-5));
        var record = await OpenNamedAsync(world, world.Customer, "Before the reassignment");
        await MoveToBobAsync(world);
        if (hasLeft)
        {
            await DisclosureHttp.DisableAsync(world.Adviser.PublicId);
        }

        Missing(await GetAsync(admin, customer, record)).ShouldBe(["Disclosure"]);
        await ShouldBeRequiredAsync(await ActAsync(admin, customer, record, "give", GiveBody(Day(-3))), StatementNotGiven);

        var item = await GiveAsync(admin, customer, record, Day(-3), adviserId: world.Adviser.PublicId);

        ItemSays(item).ShouldBe("Complete");
        ShouldKeepAdviser(item, world.Adviser.PublicId, world.Adviser.Name);
    }

    [Test]
    public async Task WithTheSettingOff_ARecordKeepsTheStateOfTheAdviserWhoIsNamed()
    {
        var world = await DisclosureHttp.WrittenAsync();
        await WrittenEarlierAsync(world);
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        await DiscloseAsync(world, DisclosureHttp.Today.AddDays(-5));
        var unnamed = await OpenNamedAsync(world, world.Customer, "Names nobody");
        var named = await OpenNamedAsync(world, world.Customer, "Names the former adviser");
        var bob = await MoveToBobAsync(world);

        var ofBob = await GiveAsync(admin, customer, unnamed, Day(-3));
        var ofAnn = await GiveAsync(admin, customer, named, Day(-3), adviserId: world.Adviser.PublicId);

        ItemSays(ofBob).ShouldBe("Incomplete");
        ShouldKeepAdviser(ofBob, bob, "Bob Adviser");
        ItemSays(ofAnn).ShouldBe("Complete");
        ShouldKeepAdviser(ofAnn, world.Adviser.PublicId, world.Adviser.Name);
    }

    [Test]
    public async Task AnAdviserWhoIsNamed_NeedsAStatementThatTheCustomerWasGivenInTime()
    {
        var world = await DisclosureHttp.WrittenAsync();
        await WrittenEarlierAsync(world);
        await RequireAsync(world);
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        await DiscloseAsync(world, DisclosureHttp.Today.AddDays(-5));
        var record = await OpenNamedAsync(world, world.Customer, "Of a colleague");
        var bob = await DisclosureHttp.PublicIdAsync(world.OtherCustomer.AdviserId!.Value);

        await ShouldFailAsync("The adviser who gave the advice has no adviser statement.");

        await DisclosureHttp.WriteAdviserAsync(admin, bob, 0);
        await DisclosureHttp.AdviserWrittenOnAsync(world.OtherCustomer.AdviserId!.Value, 1, DisclosureHttp.Today.AddDays(-9));
        await ShouldFailAsync(StatementNotGiven);

        await DisclosureHttp.RecordAsync(
            admin, customer, DisclosureHttp.LineBody([], null, bob, 1, DisclosureHttp.Today.AddDays(-1)));
        await ShouldFailAsync("The disclosure was given after the day of the advice.");

        var item = await GiveAsync(admin, customer, record, Day(-1), adviserId: bob);
        ItemSays(item).ShouldBe("Complete");
        ShouldKeepAdviser(item, bob, "Bob Adviser");

        async Task ShouldFailAsync(string part) => await ShouldBeRequiredAsync(
            await ActAsync(admin, customer, record, "give", GiveBody(Day(-2), adviserId: bob)), part);
    }

    [Test]
    public async Task TheGate_ComesAfterTheChecksOfToday_AndTouchesNothingElse()
    {
        var world = await DisclosureHttp.WrittenAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var given = await OpenNamedAsync(world, world.Customer, "Given before the setting");
        await GiveAsync(token, customer, given, Day(0));
        var before = (await GetAsync(token, customer, given)).GetRawText();
        await RequireAsync(world);

        // R33: what was given stays, and so do the other acts on a record.
        (await GetAsync(token, customer, given)).GetRawText().ShouldBe(before);
        await ActAsync(token, customer, given, "decisions", DecisionBody(decidedOn: Day(0))).ShouldBeAsync(HttpStatusCode.NoContent);
        var draft = await OpenAsync(token, customer, TitleOnly());
        Missing(await SaveAsync(token, customer, draft, TitleOnly("Another title")))
            .ShouldBe(["Scope", "ScopeExplainedOn", "Content", "Disclosure"]);

        // A record that needs anything else answers as before.
        var refused = await ActAsync(token, customer, draft, "give", GiveBody(Day(0)));
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var problem = JsonDocument.Parse(await refused.Content.ReadAsStringAsync());
        Names(problem.RootElement.GetProperty("errors")).ShouldBe(["Scope", "Content"], ignoreOrder: true);
        problem.RootElement.GetRawText().ShouldNotContain("isclosure");
        await ActAsync(token, customer, draft, "discard").ShouldBeAsync(HttpStatusCode.NoContent);
        await WithdrawRecordAsync(token, customer, given);
    }

    /// <summary>R30: the firm gives advice only after its disclosure.</summary>
    private static Task RequireAsync(NominatedWorld world) => InDatabaseAsync(async db =>
    {
        var tenant = await db.Tenants.SingleAsync(row => row.Id == world.Tenant.Id);
        tenant.SetDisclosure(new DisclosureSettings(true));
        await db.SaveChangesAsync();
    });

    /// <summary>Assigns the Customer to Bob, who has a statement that the Customer was not given, and returns Bob's id.</summary>
    private static async Task<Guid> MoveToBobAsync(NominatedWorld world)
    {
        var (id, bob) = (world.OtherCustomer.AdviserId!.Value, await DisclosureHttp.PublicIdAsync(world.OtherCustomer.AdviserId!.Value));
        await DisclosureHttp.WriteAdviserAsync(world.TenantAdmin.AccessToken, bob, 0);
        await DisclosureHttp.AdviserWrittenOnAsync(id, 1, DisclosureHttp.Today.AddDays(-9));
        await DisclosureHttp.ReassignAsync(world.Customer.PublicId, id);
        return bob;
    }

    private static void ShouldKeepAdviser(JsonElement item, Guid id, string name)
    {
        var adviser = item.GetProperty("given").GetProperty("adviser");
        (adviser.GetProperty("id").GetGuid(), TextOf(adviser, "name")).ShouldBe((id, name));
    }

    private static async Task ShouldBeRequiredAsync(HttpResponseMessage response, string part)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, part);
        var problem = await ProblemResponse.ReadAsync(response);
        (problem.Code, problem.Title, problem.Detail).ShouldBe(
            ("disclosure_required", "Disclosure is required", $"This firm gives advice only after its disclosure. {part}"));
    }

    /// <summary>What the staff item says: a state, null, or <c>absent</c> when it has no such field.</summary>
    private static string? ItemSays(JsonElement item) => !item.TryGetProperty("disclosure", out var disclosure) ? "absent"
        : disclosure.ValueKind == JsonValueKind.Null ? null
        : TextOf(disclosure, "natureAndScope");

    private static string? LineSays(JsonElement line) =>
        line.TryGetProperty("disclosure", out var disclosure) ? disclosure.GetString() : "absent";

    private static string Day(int days) => $"{DisclosureHttp.Today.AddDays(days):yyyy-MM-dd}";

    /// <summary>A record of <paramref name="customer"/> that needs nothing of its own, with a scope explained nine days ago.</summary>
    private static Task<Guid> OpenNamedAsync(NominatedWorld world, User customer, string title)
    {
        var body = Body();
        body["title"] = title;
        body["scope"]!["explainedOn"] = Day(-9);
        return OpenAsync(world.TenantAdmin.AccessToken, customer.PublicId, body);
    }

    /// <summary>Moves the first versions of the firm and of its Adviser nine days back.</summary>
    private static async Task WrittenEarlierAsync(NominatedWorld world)
    {
        await DisclosureHttp.WrittenOnAsync(world.Tenant.Id, 1, DisclosureHttp.Today.AddDays(-9));
        await DisclosureHttp.AdviserWrittenOnAsync(world.Adviser.Id, 1, DisclosureHttp.Today.AddDays(-9));
    }

    /// <summary>A line of the whole first stage of version 1, with the statement of the Adviser.</summary>
    private static Task<Guid> DiscloseAsync(NominatedWorld world, DateOnly? givenOn = null) => DisclosureHttp.RecordAsync(
        world.AdviserToken.AccessToken,
        world.Customer.PublicId,
        DisclosureHttp.LineBody(FirstStage, 1, world.Adviser.PublicId, 1, givenOn));

    private static Task WithdrawRecordAsync(string token, Guid customer, Guid record) =>
        ActAsync(token, customer, record, "withdraw", new JsonObject { ["note"] = "A mistake." }).ShouldBeAsync(HttpStatusCode.NoContent);

    /// <summary>R31: a record that was given before the platform kept the state.</summary>
    private static async Task KeptNothingAsync(Guid record) => (await InDatabaseAsync(db => db.AdviceRecords.IgnoreQueryFilters()
            .Where(row => row.PublicId == record)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.DisclosureState, (StageState?)null))))
        .ShouldBe(1);
}
