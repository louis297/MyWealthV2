using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using static MyWealthV2.Application.FunctionalTests.FactFinds.FactFindHttp;

namespace MyWealthV2.Application.FunctionalTests.FactFinds;

/// <summary>Fact-finds R1 to R3, R5, R17, R25, R26: the write of the whole fact find.</summary>
[Parallelizable]
public class SaveCustomerFactFindTests : TestBase
{
    [Test]
    public async Task TheFirstWrite_CreatesTheFactFind_AndTheReadReturnsIt()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        ShouldBeEmptyItem(await GetAsync(token, world.Customer.PublicId));

        var item = await SaveAsync(token, world.Customer.PublicId, FullBody());

        item.GetProperty("version").GetInt32().ShouldBe(1);
        JsonNode.DeepEquals(JsonNode.Parse(item.GetProperty("situation").GetRawText()), FullBody()["situation"]).ShouldBeTrue();
        JsonNode.DeepEquals(JsonNode.Parse(item.GetProperty("needs").GetRawText()), FullBody()["needs"]).ShouldBeTrue();
        JsonNode.DeepEquals(JsonNode.Parse(item.GetProperty("experience").GetRawText()), FullBody()["experience"]).ShouldBeTrue();
        var goals = JsonNode.Parse(item.GetProperty("goals").GetRawText())!;
        foreach (var goal in goals["items"]!.AsArray())
        {
            goal!["id"]!.GetValue<Guid>().ShouldNotBe(Guid.Empty);
            goal.AsObject().Remove("id");
        }

        JsonNode.DeepEquals(goals, FullBody()["goals"]).ShouldBeTrue();
        Missing(item).ShouldBeEmpty();
        Totals(item).ShouldBe([("NZD", 95000m, 71000m, 950000m, 420000m)]);
        item.GetProperty("updatedBy").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
        item.GetProperty("updatedAt").GetDateTimeOffset().ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
    }

    [Test]
    public async Task APartialWrite_ThenAFullOne_ThenOneThatLeavesPartsOut_EachReplaceEverything()
    {
        var world = await NominatedWorld.CreateAsync();
        var id = world.Customer.PublicId;
        var partial = FullBody();
        partial.Remove("needs");
        partial.Remove("goals");

        var first = await SaveAsync(world.AdviserToken.AccessToken, id, partial);
        Missing(first).ShouldBe(["Needs", "Goals"]);

        var second = await SaveAsync(world.TenantAdmin.AccessToken, id, FullBody(RowVersionOf(first)));
        Missing(second).ShouldBeEmpty();
        second.GetProperty("version").GetInt32().ShouldBe(1);
        second.GetProperty("updatedBy").GetProperty("name").GetString().ShouldBe("Tess Admin");

        var third = await SaveAsync(
            world.AdviserToken.AccessToken, id, new JsonObject { ["rowVersion"] = RowVersionOf(second) });
        third.GetProperty("version").GetInt32().ShouldBe(1);
        foreach (var part in new[] { "situation", "needs", "experience", "goals" })
        {
            third.GetProperty(part).ValueKind.ShouldBe(JsonValueKind.Null, part);
        }

        Missing(third).ShouldBe(AllMissing);
        Totals(third).ShouldBeEmpty();
        third.GetProperty("updatedBy").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
    }

    [Test]
    public async Task AGoal_KeepsItsIdAcrossWrites_WhateverItsPlace()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var id = world.Customer.PublicId;
        var first = await SaveAsync(token, id, GoalsBody(null, Goal("A"), Goal("B"), Goal("C")));
        var (a, b, c) = (GoalsOf(first)[0].Id, GoalsOf(first)[1].Id, GoalsOf(first)[2].Id);

        var second = await SaveAsync(
            token, id, GoalsBody(RowVersionOf(first), Goal("C", c), Goal("A at last", a), Goal("D")));

        var goals = GoalsOf(second);
        goals.Select(goal => goal.Name).ShouldBe(["C", "A at last", "D"]);
        goals[0].Id.ShouldBe(c);
        goals[1].Id.ShouldBe(a);
        new[] { a, b, c }.ShouldNotContain(goals[2].Id);

        // B is gone: its id is no goal of the fact find any more.
        var gone = await PutAsync(token, id, GoalsBody(RowVersionOf(second), Goal("B", b)));
        gone.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CustodialHttp.ErrorsAsync(gone)).Keys.ShouldBe(["Goals"]);
    }

    [Test]
    public async Task AnIdOnAFirstWrite_AndAGoalOfAnotherFactFind_AreRefusedAtGoals()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var other = GoalsOf(await SaveAsync(admin, world.OtherCustomer.PublicId, GoalsBody(null, Goal("A"))))[0].Id;

        var first = await PutAsync(admin, world.Customer.PublicId, GoalsBody(null, Goal("A", other)));
        first.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CustodialHttp.ErrorsAsync(first))["Goals"]
            .ShouldBe(["Id of a goal must be a goal of this fact find, and at most once."]);
        ShouldBeEmptyItem(await GetAsync(admin, world.Customer.PublicId));

        var stored = await SaveAsync(admin, world.Customer.PublicId, GoalsBody(null, Goal("A")));
        var later = await PutAsync(admin, world.Customer.PublicId, GoalsBody(RowVersionOf(stored), Goal("A", other)));
        later.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CustodialHttp.ErrorsAsync(later)).Keys.ShouldBe(["Goals"]);
    }

    [Test]
    public async Task ADisabledCustomer_AndARestrictedOne_AreWrittenAsAnyOther()
    {
        var world = await NominatedWorld.CreateAsync();
        await BankFeedHttp.SetCustomerDisabledAsync(world.Customer.Id, true);
        await RestrictionHttp.RestrictAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId);

        Missing(await SaveAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, FullBody())).ShouldBeEmpty();
        Missing(await SaveAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId, FullBody())).ShouldBeEmpty();
    }

    [Test]
    public async Task TheRowVersion_StaleOrNullOrOfNothing_Returns409_AndEveryWriteChangesIt()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var id = world.Customer.PublicId;

        await ShouldBeStale(await PutAsync(token, id, FullBody(StaleRowVersion)));
        var first = await SaveAsync(token, id, GoalsBody(null, Goal("A")));
        await ShouldBeStale(await PutAsync(token, id, FullBody()));
        await ShouldBeStale(await PutAsync(token, id, FullBody(StaleRowVersion)));

        // Only the row of a goal changes, and the token with it.
        var second = await SaveAsync(token, id, GoalsBody(RowVersionOf(first), Goal("B", GoalsOf(first)[0].Id)));
        RowVersionOf(second).ShouldNotBe(RowVersionOf(first));

        // A caller with a stale read hears that, not that a goal is unknown.
        await ShouldBeStale(await PutAsync(token, id, GoalsBody(RowVersionOf(first), Goal("C", Guid.NewGuid()))));
        GoalsOf(await GetAsync(token, id)).ShouldBe(GoalsOf(second));
    }

    [Test]
    public async Task TwoFirstWritesAtOnce_StoreOne_AndTheOtherGets409()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;

        var answers = await Task.WhenAll(
            Enumerable.Range(0, 4).Select(_ => PutAsync(token, world.Customer.PublicId, FullBody())));

        answers.Count(answer => answer.StatusCode == HttpStatusCode.NoContent).ShouldBe(1);
        answers.Count(answer => answer.StatusCode == HttpStatusCode.Conflict).ShouldBe(3);
        GoalsOf(await GetAsync(token, world.Customer.PublicId)).Length.ShouldBe(2);
    }

    [Test]
    public async Task TwoLaterWritesAtOnce_WithOneRowVersion_StoreOne_AndTheOtherGets409()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var id = world.Customer.PublicId;
        var body = FullBody();
        body.Remove("goals");
        body["rowVersion"] = RowVersionOf(await SaveAsync(token, id, body));
        body["situation"]!["lines"]!.AsArray().Add(Line("Asset", "Boat", 12000m));

        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => PutAsync(token, id, (JsonObject)body.DeepClone())));

        answers.Count(answer => answer.StatusCode == HttpStatusCode.NoContent).ShouldBe(1);
        foreach (var refused in answers.Where(answer => answer.StatusCode != HttpStatusCode.NoContent))
        {
            await ShouldBeStale(refused);
        }
    }

    [Test]
    public async Task ARefusedValue_Returns400_AtEachKey_AndStoresNothing()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var body = FullBody();
        body["situation"]!["lines"]![0]!["currency"] = "XXX";
        body["situation"]!["savingsPerYear"]!["amount"] = -1;
        body["situation"]!["note"] = new string('n', 2001);
        body["situation"]!["statedOn"] = null;
        body["needs"]!["text"] = " ";
        body["experience"]!["statedOn"] = "2026-02-30";
        body["goals"]!["items"]![0]!["importance"] = "Vital";
        body.Remove("rowVersion");

        var response = await PutAsync(token, world.Customer.PublicId, body);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CustodialHttp.ErrorsAsync(response)).Keys.Order(StringComparer.Ordinal).ShouldBe(
            ["Experience", "Goals", "Lines", "Needs", "Note", "RowVersion", "SavingsPerYear", "Situation"]);
        ShouldBeEmptyItem(await GetAsync(token, world.Customer.PublicId));
    }

    [Test]
    public async Task ACurrencyThatIsNotEnabled_Returns400()
    {
        var world = await NominatedWorld.CreateAsync();

        var response = await PutAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, new JsonObject
        {
            ["situation"] = new JsonObject
            {
                ["statedOn"] = "2026-12-20", ["lines"] = new JsonArray(Line("Income", "Salary", 1, "XTS"))
            },
            ["rowVersion"] = null
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CustodialHttp.ErrorsAsync(response))["Lines"]
            .ShouldBe(["Currency of a line is required and must be an enabled currency of the catalog."]);
    }

    [TestCase("tenantId")]
    [TestCase("customerId")]
    [TestCase("version")]
    [TestCase("missing")]
    [TestCase("totals")]
    [TestCase("netWorth")]
    [TestCase("updatedBy")]
    public async Task AFieldTheWriteDoesNotName_Returns400_AndStoresNothing(string field)
    {
        var world = await NominatedWorld.CreateAsync();
        var body = FullBody();
        body[field] = null;

        (await PutAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, body))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ShouldBeEmptyItem(await GetAsync(world.AdviserToken.AccessToken, world.Customer.PublicId));
    }

    [Test]
    public async Task WhoDoesNotWrite_Gets403Or401_AndNothingIsStored()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var token in new[] { officer, system.AccessToken, world.CustomerToken.AccessToken })
        {
            (await PutAsync(token, world.Customer.PublicId, FullBody())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        (await PutAsync(null, world.Customer.PublicId, FullBody())).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        ShouldBeEmptyItem(await GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));

        await TenantDisabler.DisableAsync(world.Tenant.Id);
        (await PutAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, FullBody()))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task AnotherAdvisersCustomer_AndAnotherTenants_Return404_AndNothingIsStored()
    {
        var world = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");

        foreach (var id in new[] { world.OtherCustomer.PublicId, south.Customer.PublicId, world.Adviser.PublicId, Guid.NewGuid() })
        {
            (await PutAsync(world.AdviserToken.AccessToken, id, FullBody())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        (await PutAsync(world.TenantAdmin.AccessToken, south.Customer.PublicId, FullBody()))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        ShouldBeEmptyItem(await GetAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId));
        ShouldBeEmptyItem(await GetAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId));
    }

    private static async Task ShouldBeStale(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict, content);
        using var json = JsonDocument.Parse(content);
        json.RootElement.GetProperty("code").GetString().ShouldBe("stale_row_version");
    }
}
