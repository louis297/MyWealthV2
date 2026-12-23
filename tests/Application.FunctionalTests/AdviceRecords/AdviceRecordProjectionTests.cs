using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.FactFinds;
using MyWealthV2.Application.FunctionalTests.GoalProjections;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.GoalProjections;
using static MyWealthV2.Application.FunctionalTests.AdviceRecords.AdviceHttp;
using static MyWealthV2.Application.FunctionalTests.GoalProjections.GoalProjectionHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceRecords;

/// <summary>Goal-projections R27 to R34: the projections of an advice record, of the moment while it is in preparation and as
/// they were kept once it is given.</summary>
[Parallelizable]
public class AdviceRecordProjectionTests : TestBase
{
    [Test]
    public async Task ARecordInPreparation_ReadsItsProjectionsAsTheyAreNow_InTheOrderSent()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var goals = await SaveGoalsAsync(token, customer, Goal("Retire at 65", InYears(25)), Goal("A house", InYears(5), 90_000m));
        var account = await AccountHttp.OpenAccountAsync(token, customer, "Term deposit");
        await ValuationHttp.PostAsync(token, ValuationHttp.Cash(account, "TransferIn", 20_000m, "2026-02-27T09:00:00Z"));
        var house = Projection(goals[1], account).With("otherAmount", null).With("spendingYears", null).With("returnProfile", "balanced");

        var record = await OpenAsync(token, customer, With(house, Projection(goals[0])));

        var projections = ProjectionsOf(await GetAsync(token, customer, record));
        projections.Length.ShouldBe(2);
        Names(projections[0]).ShouldBe(
        [
            "goal", "currency", "accounts", "otherAmount", "contributionPerYear", "returnProfile", "spendingYears", "missing", "result"
        ]);
        projections[0].GetProperty("goal").GetProperty("name").GetString().ShouldBe("A house");
        projections[0].GetProperty("goal").GetProperty("amount").GetProperty("amount").GetDecimal().ShouldBe(90_000m);
        projections[0].GetProperty("returnProfile").GetString().ShouldBe("Balanced");
        projections[0].GetProperty("accounts")[0].GetProperty("id").GetGuid().ShouldBe(account);
        projections[0].GetProperty("accounts")[0].GetProperty("value").GetDecimal().ShouldBe(20_000m);
        projections[1].GetProperty("goal").GetProperty("id").GetGuid().ShouldBe(goals[0]);
        projections.ShouldAllBe(projection => GoalProjectionHttp.Missing(projection).Length == 0);

        // R24, R29: the figures are those of the preview, now and after the account changes.
        Figures(projections[1]).ShouldBe((326_000m, 270m));
        Figures(projections[0]).ShouldBe(Figures(await PreviewAsync(token, customer, house)));
        await ValuationHttp.PostAsync(token, ValuationHttp.Cash(account, "TransferIn", 50_000m, "2026-02-28T09:00:00Z"));
        var after = ProjectionsOf(await GetAsync(token, customer, record))[0];
        after.GetProperty("result").GetProperty("startingAmount").GetDecimal().ShouldBe(70_000m);
        Figures(after).ShouldBe(Figures(await PreviewAsync(token, customer, house)));
        (await StoredAssumptionsAsync(world.Tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task ASave_ReplacesTheProjections_AndClearsThemWhenItLeavesThemOut()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var goals = await SaveGoalsAsync(token, customer, Goal("One", InYears(25)), Goal("Two", InYears(10)));
        var (first, second) = (await AccountHttp.OpenAccountAsync(token, customer, "First"), await AccountHttp.OpenAccountAsync(token, customer, "Second"));
        var record = await OpenAsync(token, customer, With(Projection(goals[0], first), Projection(goals[1], second)));

        // The goals and the accounts change places: each is unique in a record.
        var swapped = await SaveAsync(token, customer, record, With(Projection(goals[1], first), Projection(goals[0], second)));

        ProjectionsOf(swapped).Select(row => (
                row.GetProperty("goal").GetProperty("name").GetString(), row.GetProperty("accounts")[0].GetProperty("name").GetString()))
            .ShouldBe([("Two", "First"), ("One", "Second")]);
        ProjectionsOf(await SaveAsync(token, customer, record, Body())).ShouldBeEmpty();
        (await StoredRowsAsync()).ShouldBe((0, 0));
    }

    [Test]
    public async Task ADiscard_RemovesTheProjections()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var goal = await RetireAsync(token, customer);
        var account = await AccountHttp.OpenAccountAsync(token, customer);
        var record = await OpenAsync(token, customer, With(Projection(goal, account)));
        (await StoredRowsAsync()).ShouldBe((1, 1));

        await ActAsync(token, customer, record, "discard").ShouldBeAsync(HttpStatusCode.NoContent);

        (await StoredRowsAsync()).ShouldBe((0, 0));
    }

    [Test]
    public async Task EachRefusal_IsAtProjections_AndWritesNothing()
    {
        var world = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var goals = await SaveGoalsAsync(token, customer, Goal("One", InYears(25)), Goal("Two", InYears(10)));
        var goalOfSouth = await RetireAsync(south.AdviserToken.AccessToken, south.Customer.PublicId);
        var account = await AccountHttp.OpenAccountAsync(token, customer);
        var inDollars = await AccountHttp.OpenAccountAsync(token, customer, "In dollars", currency: "USD");
        var ofOther = await AccountHttp.OpenAccountAsync(token, world.OtherCustomer.PublicId);
        var ofSouth = await AccountHttp.OpenAccountAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId);
        var closed = await AccountHttp.OpenAccountAsync(token, customer, "Closed");
        (await CustodialHttp.CloseAsync(token, closed)).IsSuccessStatusCode.ShouldBeTrue();
        var record = await OpenAsync(token, customer, With(Projection(goals[0])));
        var before = (await GetAsync(token, customer, record)).GetRawText();

        foreach (var (message, projections) in new (string, JsonObject?[])[]
                 {
                     (GoalProjectionInputs.GoalMessage, [Projection(null)]),
                     (GoalProjectionInputs.GoalMessage, [Projection(Guid.NewGuid())]),
                     (GoalProjectionInputs.GoalMessage, [Projection(goals[0]), Projection(goalOfSouth)]),
                     (AdviceRecordContent.ProjectionGoalTwiceMessage, [Projection(goals[0]), Projection(goals[0])]),
                     (GoalProjectionInputs.CurrencyMessage, [Projection(goals[0]).With("currency", "XXX")]),
                     (GoalProjectionInputs.AccountsMessage, [Projection(goals[0], inDollars)]),
                     (GoalProjectionInputs.AccountsMessage, [Projection(goals[0], ofOther)]),
                     (GoalProjectionInputs.AccountsMessage, [Projection(goals[0], ofSouth)]),
                     (GoalProjectionInputs.AccountsMessage, [Projection(goals[0], closed)]),
                     (GoalProjectionInputs.AccountsMessage, [Projection(goals[0], account, account)]),
                     (AdviceRecordContent.ProjectionAccountTwiceMessage, [Projection(goals[0], account), Projection(goals[1], account)]),
                     (GoalProjectionInputs.OtherAmountMessage, [Projection(goals[0]).With("otherAmount", -1)]),
                     (GoalProjectionInputs.ContributionMessage, [Projection(goals[0]).With("contributionPerYear", 0.12345m)]),
                     (GoalProjectionInputs.ReturnProfileMessage, [Projection(goals[0]).With("returnProfile", "Speculative")]),
                     (GoalProjectionInputs.SpendingYearsMessage, [Projection(goals[0]).With("spendingYears", 1.5m)]),
                     (GoalProjectionInputs.NothingMessage, [Projection(goals[0]).With("otherAmount", null).With("contributionPerYear", 0)]),
                     (AdviceRecordContent.ProjectionsLimitMessage, Enumerable.Range(0, 21).Select(_ => Projection(Guid.NewGuid())).ToArray())
                 })
        {
            var body = With(projections);
            await ShouldBeRefusedAsync(await Send(HttpMethod.Post, Path(customer), token, body), "Projections", message);
            body["rowVersion"] = RowVersionOf(await GetAsync(token, customer, record));
            await ShouldBeRefusedAsync(await Send(HttpMethod.Put, Path(customer, record), token, body), "Projections", message);
        }

        await Send(HttpMethod.Post, Path(customer), token, With(Projection(goals[0]).With("projected", 1))).ShouldBeAsync(HttpStatusCode.BadRequest);
        (await RecordsAsync()).ShouldBe(1);
        (await GetAsync(token, customer, record)).GetRawText().ShouldBe(before);
    }

    [Test]
    public async Task WhatStopsAProjection_IsSaid_AndASaveNeverAsksForIt()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var goals = await SaveGoalsAsync(
            token, customer, Goal("No day", null), Goal("Dropped", InYears(5)), Goal("Closed", InYears(5)), Goal("Left the list", InYears(5)));
        var account = await AccountHttp.OpenAccountAsync(token, customer, "To be closed");
        var record = await OpenAsync(token, customer, With(
            Projection(goals[0]), Projection(goals[1]), Projection(goals[2], account), Projection(goals[3]).With("returnProfile", "Defensive")));
        (await MissingAsync()).ShouldBe(["TargetDate", "", "", ""]);

        await SaveGoalsAsync(
            token, customer,
            Goal("No day", null, id: goals[0]), Goal("Closed", InYears(5), id: goals[2]), Goal("Left the list", InYears(5), id: goals[3]));
        (await CustodialHttp.CloseAsync(token, account)).IsSuccessStatusCode.ShouldBeTrue();
        await WithoutAReturnForDefensiveAsync(world.Tenant.PublicId);

        (await MissingAsync()).ShouldBe(["TargetDate", "Goal", "Account", "Return"]);
        var dropped = ProjectionsOf(await GetAsync(token, customer, record))[1];
        dropped.GetProperty("goal").GetProperty("id").GetGuid().ShouldBe(goals[1]);
        dropped.GetProperty("goal").GetProperty("name").ValueKind.ShouldBe(JsonValueKind.Null, "no version names it any more");
        dropped.GetProperty("result").ValueKind.ShouldBe(JsonValueKind.Null);

        async Task<string[]> MissingAsync() => ProjectionsOf(await GetAsync(token, customer, record))
            .Select(row => string.Join(",", GoalProjectionHttp.Missing(row))).ToArray();
    }

    /// <summary>R27, fact-finds R17: the row of a goal stays while a projection names it.</summary>
    [Test]
    public async Task AGoalThatTheFactFindDrops_StaysOnTheProjection_UntilNothingNamesIt()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var goal = await RetireAsync(token, customer);
        var record = await OpenAsync(token, customer, With(Projection(goal)));

        await SaveGoalsAsync(token, customer, Goal("Another goal", InYears(5)));
        (await GoalRowsAsync()).ShouldBe(2);
        await ActAsync(token, customer, record, "discard").ShouldBeAsync(HttpStatusCode.NoContent);
        await SaveGoalsAsync(token, customer, Goal("A third goal", InYears(5)));

        (await GoalRowsAsync()).ShouldBe(1);

        static Task<int> GoalRowsAsync() =>
            InDatabaseAsync(db => db.FactFinds.IgnoreQueryFilters().SelectMany(row => row.Goals).CountAsync());
    }

    [Test]
    public async Task ARecordWithNone_ReadsAnEmptyList_AndNoLineOfAListNamesAProjection()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var goal = await RetireAsync(token, customer);
        await OpenAsync(token, customer, With(Projection(goal)));

        var without = await GetAsync(token, customer, await OpenAsync(token, customer, TitleOnly()));

        ProjectionsOf(without).ShouldBeEmpty();
        foreach (var path in new[] { Path(customer), "/advice-records" })
        {
            var lines = await LinesAsync(token, path);
            lines.Length.ShouldBe(2);
            lines.ShouldAllBe(line => !line.GetRawText().Contains("projection", StringComparison.OrdinalIgnoreCase));
        }
    }

    [Test]
    public async Task AGive_KeepsTheProjections_AndNothingThatChangesLaterChangesThem()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var goals = await SaveGoalsAsync(token, customer, Goal("Retire at 65", InYears(25)), Goal("A house", InYears(5), 90_000m));
        var account = await AccountHttp.OpenAccountAsync(token, customer, "Shares held elsewhere", "Brokerage");
        var (priced, unpriced) = (
            await CustodialHttp.CreateInstrumentAsync(token, "AAA", "NZD", price: null),
            await CustodialHttp.CreateInstrumentAsync(token, "BBB", "NZD", price: null));
        await ValuationHttp.PostAsync(
            token, ValuationHttp.Opening(account, "2026-02-27T09:00:00Z", (priced, 1_000m, 2_400m), (unpriced, 10m, 100m)));
        await ValuationHttp.AddPriceAsync(priced, "NZD", ValuationHttp.Today, 20m);
        var record = await OpenAsync(token, customer, With(
            Projection(goals[1], account).With("otherAmount", null).With("spendingYears", null).With("returnProfile", "Balanced"),
            Projection(goals[0])));
        var before = ProjectionsOf(await GetAsync(token, customer, record));

        var given = ProjectionsOf(await GiveAsync(token, customer, record));

        given.Select(Flat).ShouldBe(before.Select(Flat));
        given.ShouldAllBe(row => GoalProjectionHttp.Missing(row).Length == 0);
        Figures(given[1]).ShouldBe((326_000m, 270m));
        var house = given[0].GetProperty("result");
        (house.GetProperty("startingAmount").GetDecimal(), house.GetProperty("startingComplete").GetBoolean()).ShouldBe((20_000m, false));
        house.GetProperty("comparison").GetString().ShouldBe("Short");
        given[0].GetProperty("accounts")[0].GetProperty("complete").GetBoolean().ShouldBeFalse();
        (await StoredAssumptionsAsync(world.Tenant.Id)).ShouldBe(1, "R5: the give stores the starting version it names");

        await WithoutAReturnForDefensiveAsync(world.Tenant.PublicId);
        await ValuationHttp.AddPriceAsync(priced, "NZD", ValuationHttp.Today, 1m);
        await SaveGoalsAsync(token, customer, Goal("Retire at 60", InYears(20), 1m, id: goals[0]));
        await InDatabaseAsync(db => db.Database.ExecuteSqlAsync(
            $"UPDATE Accounts SET Status = {(int)AccountStatus.Closed} WHERE PublicId = {account}"));

        Kept(await GetAsync(token, customer, record)).ShouldBe(given.Select(row => row.GetRawText()));
        var withdrawal = await ActAsync(token, customer, record, "withdraw", new JsonObject { ["note"] = "Given to the wrong customer." });
        withdrawal.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        Kept(await GetAsync(token, customer, record)).ShouldBe(given.Select(row => row.GetRawText()));

        static IEnumerable<string> Kept(JsonElement item) => ProjectionsOf(item).Select(row => row.GetRawText());
    }

    [Test]
    public async Task AProjectionThatCannotBeWorkedOut_StopsTheGive_AndNothingIsKept()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var goals = await SaveGoalsAsync(token, customer, Goal("No day", null), Goal("A house", InYears(5)));
        var record = await OpenAsync(token, customer, With(Projection(goals[0]), Projection(goals[1])));
        var before = await GetAsync(token, customer, record);
        AdviceHttp.Missing(before).ShouldBeEmpty("R30: the gap is on the projection");

        await ShouldBeRefusedAsync(
            await ActAsync(token, customer, record, "give", GiveBody()), "Projections", AdviceNeed.ProjectionMessage);

        (await GetAsync(token, customer, record)).GetRawText().ShouldBe(before.GetRawText());
        (await StoredAssumptionsAsync(world.Tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task AGivenRecordWithNone_ReadsAnEmptyList_AndStoresNoAssumptions()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;

        var given = await GiveAsync(token, customer, await OpenAsync(token, customer, Body()));

        ProjectionsOf(given).ShouldBeEmpty();
        (await StoredAssumptionsAsync(world.Tenant.Id)).ShouldBe(0);
    }

    /// <summary>Every value of a projection, a number without the zeros that a column adds to it.</summary>
    private static string Flat(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Object => string.Join(";", value.EnumerateObject().Select(field => $"{field.Name}={Flat(field.Value)}")),
        JsonValueKind.Array => string.Join(",", value.EnumerateArray().Select(Flat)),
        JsonValueKind.Number => value.GetDecimal().ToString("0.####", CultureInfo.InvariantCulture),
        _ => value.ToString()
    };

    private static JsonObject With(params JsonObject?[] projections) => Body().With("projections", new JsonArray([.. projections]));

    private static JsonElement[] ProjectionsOf(JsonElement item) => item.GetProperty("projections").EnumerateArray().ToArray();

    private static async Task WithoutAReturnForDefensiveAsync(Guid tenantId)
    {
        var body = AssumptionsBody();
        body["returns"]!.AsArray().RemoveAt(0);
        await Send(HttpMethod.Put, AssumptionsPath(tenantId), (await AccountHttp.SignInSystemAdmin()).AccessToken, body)
            .ShouldBeAsync(HttpStatusCode.NoContent);
    }

    private static Task<(int Projections, int Accounts)> StoredRowsAsync() => InDatabaseAsync(async db => (
        await db.AdviceProjections.IgnoreQueryFilters().CountAsync(),
        await db.AdviceProjections.IgnoreQueryFilters().SelectMany(row => row.Accounts).CountAsync()));
}
