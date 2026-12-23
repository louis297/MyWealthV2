using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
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
