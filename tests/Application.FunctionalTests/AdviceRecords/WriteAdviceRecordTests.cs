using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.FactFinds;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.RiskProfiles;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.AdviceRecords.AdviceHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceRecords;

/// <summary>Advice-records R1, R3, R4, R9 to R20, R37, R38: a record in preparation is opened, saved, read and
/// discarded.</summary>
[Parallelizable]
public class WriteAdviceRecordTests : TestBase
{
    private const string RecommendationIdMessage = "Id of a recommendation must be a recommendation of this record, and at most once.";
    private const string AccountMessage = "AccountId of a recommendation must be an open custodial account of the customer.";
    private const string PortfolioMessage = "PortfolioId of a recommendation must be a portfolio of the firm.";
    private const string GoalsMessage = "GoalIds of a recommendation must be at most 20 goals of the customer's fact find, each at most once.";
    private const string ReplacesMessage = "Replaces must be a given advice record of the customer.";

    [Test]
    public async Task EachRoute_AsksForABearer_AndForThePermission()
    {
        var world = await NominatedWorld.CreateAsync();
        var customer = world.Customer.PublicId;
        var record = await OpenAsync(world.AdviserToken.AccessToken, customer, TitleOnly());
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        var writes = new (HttpMethod Method, string Path)[]
        {
            (HttpMethod.Post, Path(customer)),
            (HttpMethod.Put, Path(customer, record)),
            (HttpMethod.Post, $"{Path(customer, record)}/discard")
        };

        foreach (var (method, path) in writes)
        {
            var anonymous = await Send(method, path, null, TitleOnly());
            anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            anonymous.Headers.Location.ShouldBeNull();
            foreach (var token in new[] { system, world.CustomerToken.AccessToken, officer })
            {
                await Send(method, path, token, TitleOnly()).ShouldBeAsync(HttpStatusCode.Forbidden, path);
            }
        }

        await Send(HttpMethod.Get, Path(customer, record), null).ShouldBeAsync(HttpStatusCode.Unauthorized);
        foreach (var token in new[] { system, world.CustomerToken.AccessToken })
        {
            await Send(HttpMethod.Get, Path(customer, record), token).ShouldBeAsync(HttpStatusCode.Forbidden);
        }

        TextOf(await GetAsync(officer, customer, record), "title").ShouldBe(Title);
    }

    [Test]
    public async Task ATitleAlone_OpensARecordInPreparation()
    {
        var world = await NominatedWorld.CreateAsync();

        var item = await GetAsync(
            world.AdviserToken.AccessToken,
            world.Customer.PublicId,
            await OpenAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, TitleOnly($"  {Title} ")));

        Names(item).ShouldBe(
        [
            "id", "status", "title", "scope", "replaces", "replacedBy", "changeFromEarlier", "factFind", "riskProfile", "netWorth",
            "recommendations", "projections", "otherAdvice", "conduct", "disclosure", "missing", "given", "decision", "decisions", "withdrawn",
            "document", "updatedBy", "updatedAt", "rowVersion"
        ]);
        TextOf(item, "status").ShouldBe("InPreparation");
        TextOf(item, "title").ShouldBe(Title);
        foreach (var field in new[]
                 {
                     "scope", "replaces", "replacedBy", "changeFromEarlier", "factFind", "riskProfile", "netWorth", "otherAdvice",
                     "conduct", "given", "decision", "withdrawn"
                 })
        {
            item.GetProperty(field).ValueKind.ShouldBe(JsonValueKind.Null, field);
        }

        RecommendationsOf(item).ShouldBeEmpty();
        item.GetProperty("decisions").GetArrayLength().ShouldBe(0);
        item.GetProperty("updatedBy").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
        item.GetProperty("updatedBy").GetProperty("name").GetString().ShouldBe(world.Adviser.Name);
        item.GetProperty("updatedAt").GetDateTimeOffset().ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(2));
        RowVersionOf(item).ShouldNotBeNullOrEmpty();
    }

    [Test]
    public async Task ATenantAdmin_OpensTheWholeDocument_AndItReadsWithWhatItRestsOnNow()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var factFind = await FactFindHttp.SaveAsync(token, customer, FactFindHttp.FullBody());
        var goal = FactFindHttp.GoalsOf(factFind)[0];
        var assessment = await RiskProfileHttp.RecordAsync(token, customer, RiskProfileHttp.AssessmentBody(RiskProfileHttp.Riley));
        var (kept, changed) = (await AccountAsync(world, name: "Kept"), await AccountAsync(world, name: "Changed"));
        var (growth, balanced) = (await PortfolioAsync(token, "Growth 80/20"), await PortfolioAsync(token, "Balanced model"));
        await FollowAsync(kept, balanced);
        await FollowAsync(changed, balanced);
        var change = Recommendation("Change", changed, growth, null, goal.Id);
        change["benefits"] = "Higher expected growth.";
        change["alternatives"] = "Balanced model: smaller falls.";
        change["whatChanges"] = "About a quarter of the bonds are sold.";
        change["departureReason"] = " ";

        var item = await GetAsync(
            token, customer,
            await OpenAsync(token, customer, Body(Recommendation("Assign", null, growth), change, Recommendation("Keep", kept))));

        var scope = item.GetProperty("scope");
        TextOf(scope, "text").ShouldBe("An investment plan for the savings you hold at the bank.");
        TextOf(scope, "limits").ShouldBe("We give no advice on the mortgage.");
        TextOf(scope, "explainedOn").ShouldBe("2026-12-21");
        TextOf(item, "otherAdvice").ShouldBe("Keep three months of spending at the bank.");
        TextOf(item.GetProperty("conduct"), "conflicts").ShouldBe("Our firm earns its advisory fee.");
        TextOf(item.GetProperty("conduct"), "extraCare").ShouldBe("We met twice.");
        item.GetProperty("factFind").GetProperty("version").GetInt32().ShouldBe(1);
        item.GetProperty("factFind").GetProperty("missing").GetArrayLength().ShouldBe(0);
        var profile = item.GetProperty("riskProfile");
        profile.GetProperty("assessmentId").GetGuid().ShouldBe(assessment);
        TextOf(profile, "statedOn").ShouldBe(RiskProfileHttp.Day);
        TextOf(profile, "profile").ShouldBe("Growth");
        TextOf(profile, "profileDescription").ShouldNotBeNullOrEmpty();
        profile.GetProperty("withdrawn").GetBoolean().ShouldBeFalse();
        item.GetProperty("netWorth").ValueKind.ShouldBe(JsonValueKind.Null);

        var rows = RecommendationsOf(item);
        rows.Select(row => TextOf(row, "action")).ShouldBe(["Assign", "Change", "Keep"]);
        Names(rows[0]).ShouldBe(
        [
            "id", "account", "action", "portfolio", "heldPortfolio", "goals", "reasons", "benefits", "risks", "alternatives",
            "whatChanges", "departureReason", "profileMatch", "missing"
        ]);
        rows[0].GetProperty("account").ValueKind.ShouldBe(JsonValueKind.Null);
        rows[0].GetProperty("heldPortfolio").ValueKind.ShouldBe(JsonValueKind.Null);
        rows[0].GetProperty("goals").GetArrayLength().ShouldBe(0);
        Names(rows[0].GetProperty("portfolio")).ShouldBe(
        [
            "id", "name", "baseCurrency", "description", "objective", "suitedProfiles", "purposeStatedAt", "purposeStatedBy", "lines",
            "assetMix"
        ]);
        rows[0].GetProperty("portfolio").GetProperty("id").GetGuid().ShouldBe(growth);
        rows[0].GetProperty("portfolio").GetProperty("lines").GetArrayLength().ShouldBe(1);
        rows[1].GetProperty("account").GetProperty("id").GetGuid().ShouldBe(changed);
        TextOf(rows[1].GetProperty("account"), "name").ShouldBe("Changed");
        TextOf(rows[1].GetProperty("account"), "currency").ShouldBe("NZD");
        TextOf(rows[1].GetProperty("portfolio"), "name").ShouldBe("Growth 80/20");
        rows[1].GetProperty("heldPortfolio").GetProperty("id").GetGuid().ShouldBe(balanced);
        TextOf(rows[1].GetProperty("heldPortfolio"), "name").ShouldBe("Balanced model");
        rows[1].GetProperty("goals").EnumerateArray().Select(row => (row.GetProperty("id").GetGuid(), TextOf(row, "name")))
            .ShouldBe([(goal.Id, goal.Name)]);
        TextOf(rows[1], "whatChanges").ShouldBe("About a quarter of the bonds are sold.");
        TextOf(rows[1], "departureReason").ShouldBeNull();
        TextOf(rows[2].GetProperty("portfolio"), "name").ShouldBe("Balanced model", "a Keep is of the portfolio the account follows");
        TextOf(rows[2].GetProperty("heldPortfolio"), "name").ShouldBe("Balanced model");
    }

    [Test]
    public async Task ASave_ReplacesTheWholeDocument_AndARecommendationKeepsItsId()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var (first, second) = (await AccountAsync(world, name: "First"), await AccountAsync(world, name: "Second"));
        var portfolio = await PortfolioAsync(token, "Growth 80/20");
        var record = await OpenAsync(
            token, customer, Body(Recommendation("Keep", first), Recommendation("Keep", second), Recommendation("Assign", null, portfolio)));
        var before = await GetAsync(token, customer, record);
        var ids = RecommendationsOf(before).Select(row => row.GetProperty("id").GetGuid()).ToArray();

        // The two accounts change places and the third goes: no row may meet another on its way.
        var after = await SaveAsync(world.TenantAdmin.AccessToken, customer, record, Body(
            Recommendation("Remove", second, null, ids[0]), Recommendation("Keep", first, null, ids[1]), Recommendation("Assign", null, portfolio)));

        var rows = RecommendationsOf(after);
        rows.Select(row => row.GetProperty("id").GetGuid()).Take(2).ShouldBe([ids[0], ids[1]]);
        ids.ShouldNotContain(rows[2].GetProperty("id").GetGuid());
        rows.Take(2).Select(row => TextOf(row.GetProperty("account"), "name")).ShouldBe(["Second", "First"]);
        after.GetProperty("updatedBy").GetProperty("id").GetGuid().ShouldNotBe(world.Adviser.PublicId);
        RowVersionOf(after).ShouldNotBe(RowVersionOf(before));

        var cleared = await SaveAsync(token, customer, record, TitleOnly("Another title"));

        TextOf(cleared, "title").ShouldBe("Another title");
        RecommendationsOf(cleared).ShouldBeEmpty();
        foreach (var field in new[] { "scope", "otherAdvice", "conduct" })
        {
            cleared.GetProperty(field).ValueKind.ShouldBe(JsonValueKind.Null, field);
        }
    }

    [Test]
    public async Task EachRefusalOfADocument_Is400AtItsKey_AndWritesNothing()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var portfolio = await PortfolioAsync(token, "Growth 80/20");
        var closed = await AccountAsync(world, name: "Closed");
        await InDatabaseAsync(db => db.Database.ExecuteSqlAsync($"UPDATE Accounts SET Status = 1 WHERE PublicId = {closed}"));
        var others = await AccountAsync(world, world.OtherCustomer);
        var external = await AccountHttp.OpenAccountAsync(world.TenantAdmin.AccessToken, customer, "At the bank");
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var southPortfolio = await PortfolioAsync(south.TenantAdmin.AccessToken, "South");
        await FactFindHttp.SaveAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId, FactFindHttp.FullBody());
        var othersGoal = FactFindHttp.GoalsOf(await FactFindHttp.GetAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId))[0].Id;
        var record = await OpenAsync(token, customer, TitleOnly());
        var before = await GetAsync(token, customer, record);
        var records = await RecordsAsync();
        var refused = new (string Key, string Message, JsonObject Body)[]
        {
            ("Title", "Title is required and must be at most 100 characters.", []),
            ("Scope", "Scope.Text must be at most 2000 characters.", With("scope", new JsonObject { ["text"] = new string('x', 2001) })),
            ("Scope", "Scope.ExplainedOn must be a date from 1900-01-01 to the day after the current UTC day.",
                With("scope", new JsonObject { ["explainedOn"] = "23/12/2026" })),
            ("OtherAdvice", "OtherAdvice must be at most 4000 characters.", With("otherAdvice", new string('x', 4001))),
            ("Conduct", "Conduct.Conflicts must be at most 2000 characters.",
                With("conduct", new JsonObject { ["conflicts"] = new string('x', 2001) })),
            ("ChangeFromEarlier", "ChangeFromEarlier is taken only with Replaces and must be at most 2000 characters.",
                With("changeFromEarlier", "Less in shares.")),
            ("Replaces", ReplacesMessage, With("replaces", Guid.NewGuid())),
            ("Replaces", ReplacesMessage, With("replaces", record)),
            ("Recommendations", "Action of a recommendation is required and must be Assign, Keep, Change or Remove.",
                Body(Recommendation("Buy", null, portfolio))),
            ("Recommendations", "PortfolioId of a recommendation is required for Assign and Change.", Body(Recommendation("Assign"))),
            ("Recommendations", RecommendationIdMessage, Body(Recommendation("Assign", null, portfolio, Guid.NewGuid()))),
            ("Recommendations", AccountMessage, Body(Recommendation("Keep", closed))),
            ("Recommendations", AccountMessage, Body(Recommendation("Keep", others))),
            ("Recommendations", AccountMessage, Body(Recommendation("Keep", external))),
            ("Recommendations", AccountMessage, Body(Recommendation("Keep", Guid.NewGuid()))),
            ("Recommendations", PortfolioMessage, Body(Recommendation("Assign", null, southPortfolio))),
            ("Recommendations", PortfolioMessage, Body(Recommendation("Assign", null, Guid.NewGuid()))),
            ("Recommendations", GoalsMessage, Body(Recommendation("Assign", null, portfolio, null, othersGoal)))
        };

        foreach (var (key, message, body) in refused)
        {
            await ShouldBeRefusedAsync(await Send(HttpMethod.Post, Path(customer), token, body.DeepClone()), key, message);
            var save = (JsonObject)body.DeepClone();
            save["rowVersion"] = RowVersionOf(before);
            await ShouldBeRefusedAsync(await Send(HttpMethod.Put, Path(customer, record), token, save), key, message);
        }

        foreach (var field in new[] { "tenantId", "customerId", "status", "profileMatch", "missing", "given", "rowVersion", "anything" })
        {
            await Send(HttpMethod.Post, Path(customer), token, With(field, "x")).ShouldBeAsync(HttpStatusCode.BadRequest, field);
        }

        (await RecordsAsync()).ShouldBe(records);
        (await GetAsync(token, customer, record)).GetRawText().ShouldBe(before.GetRawText());
    }

    [Test]
    public async Task ASaveAndADiscard_AskForTheRowVersionTheReadReturned()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var record = await OpenAsync(token, customer, TitleOnly());
        var first = RowVersionOf(await GetAsync(token, customer, record));
        await SaveAsync(token, customer, record, TitleOnly("Saved once"));

        foreach (var (method, path) in new[]
                 {
                     (HttpMethod.Put, Path(customer, record)), (HttpMethod.Post, $"{Path(customer, record)}/discard")
                 })
        {
            var body = method == HttpMethod.Put ? TitleOnly() : [];
            await ShouldBeRefusedAsync(await Send(method, path, token, body), "RowVersion", "RowVersion is required.");
            foreach (var stale in new[] { first, StaleRowVersion, "no base64" })
            {
                body["rowVersion"] = stale;
                var response = await Send(method, path, token, body);
                response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
                (await response.Content.ReadAsStringAsync()).ShouldContain("stale_row_version");
            }
        }

        TextOf(await GetAsync(token, customer, record), "title").ShouldBe("Saved once");
    }

    [Test]
    public async Task ADiscard_RemovesTheRecord_WithItsRecommendations()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var goal = FactFindHttp.GoalsOf(await FactFindHttp.SaveAsync(token, customer, FactFindHttp.FullBody()))[0].Id;
        var portfolio = await PortfolioAsync(token, "Growth 80/20");
        var record = await OpenAsync(token, customer, Body(Recommendation("Assign", null, portfolio, null, goal)));
        var kept = await OpenAsync(token, customer, TitleOnly("Another record"));

        await ActAsync(token, customer, record, "discard").ShouldBeAsync(HttpStatusCode.NoContent);

        await Send(HttpMethod.Get, Path(customer, record), token).ShouldBeAsync(HttpStatusCode.NotFound);
        foreach (var (method, path) in new[]
                 {
                     (HttpMethod.Put, Path(customer, record)), (HttpMethod.Post, $"{Path(customer, record)}/discard")
                 })
        {
            var body = method == HttpMethod.Put ? TitleOnly() : [];
            body["rowVersion"] = StaleRowVersion;
            await Send(method, path, token, body).ShouldBeAsync(HttpStatusCode.NotFound);
        }

        (await InDatabaseAsync(db => db.AdviceRecommendationGoals.IgnoreQueryFilters().CountAsync())).ShouldBe(0);
        TextOf(await GetAsync(token, customer, kept), "title").ShouldBe("Another record");
        (await RecordsAsync()).ShouldBe(1);
    }

    [Test]
    public async Task AGoalThatTheFactFindDrops_StaysOnTheRecommendation_UntilNothingNamesIt()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var factFind = await FactFindHttp.SaveAsync(token, customer, FactFindHttp.FullBody());
        var goal = FactFindHttp.GoalsOf(factFind)[0].Id;
        var portfolio = await PortfolioAsync(token, "Growth 80/20");
        var record = await OpenAsync(token, customer, Body(Recommendation("Assign", null, portfolio, null, goal)));

        factFind = await FactFindHttp.SaveAsync(
            token, customer, FactFindHttp.GoalsBody(FactFindHttp.RowVersionOf(factFind), FactFindHttp.Goal("A boat")));

        FactFindHttp.GoalsOf(factFind).Select(row => row.Name).ShouldBe(["A boat"]);
        var goals = RecommendationsOf(await GetAsync(token, customer, record))[0].GetProperty("goals");
        goals.EnumerateArray().Select(row => (row.GetProperty("id").GetGuid(), TextOf(row, "name"))).ShouldBe([(goal, null)]);
        (await StoredGoalsAsync()).ShouldBe(2);

        await SaveAsync(token, customer, record, TitleOnly());
        await FactFindHttp.SaveAsync(token, customer, new JsonObject { ["rowVersion"] = FactFindHttp.RowVersionOf(factFind) });

        (await StoredGoalsAsync()).ShouldBe(0);

        Task<int> StoredGoalsAsync() => InDatabaseAsync(db => db.FactFinds.IgnoreQueryFilters().SelectMany(row => row.Goals).CountAsync());
    }

    [Test]
    public async Task ADisabledCustomer_AndARestrictedOne_AreWrittenAsAnyOther()
    {
        var world = await NominatedWorld.CreateAsync();
        await BankFeedHttp.SetCustomerDisabledAsync(world.Customer.Id, true);
        await RestrictionHttp.RestrictAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId);

        foreach (var (token, customer) in new[]
                 {
                     (world.AdviserToken.AccessToken, world.Customer.PublicId),
                     (world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId)
                 })
        {
            var record = await OpenAsync(token, customer, TitleOnly());
            TextOf(await SaveAsync(token, customer, record, Body()), "status").ShouldBe("InPreparation");
            await ActAsync(token, customer, record, "discard").ShouldBeAsync(HttpStatusCode.NoContent);
        }
    }

    [Test]
    public async Task ACustomerOrARecordTheCallerCannotSee_Is404OnEveryRoute_AndNothingIsWritten()
    {
        var world = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var record = await OpenAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId, TitleOnly());
        var before = await GetAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId, record);
        var callers = new (string Token, Guid Customer)[]
        {
            (south.TenantAdmin.AccessToken, world.OtherCustomer.PublicId),
            (south.AdviserToken.AccessToken, world.OtherCustomer.PublicId),
            (world.AdviserToken.AccessToken, world.OtherCustomer.PublicId),
            (world.AdviserToken.AccessToken, world.Adviser.PublicId),
            (world.AdviserToken.AccessToken, Guid.NewGuid())
        };

        foreach (var (token, customer) in callers)
        {
            await Send(HttpMethod.Post, Path(customer), token, TitleOnly()).ShouldBeAsync(HttpStatusCode.NotFound);
        }

        // The last two see the Customer, and the record is another one's.
        foreach (var (token, customer) in callers.Append((world.AdviserToken.AccessToken, world.Customer.PublicId))
                     .Append((south.TenantAdmin.AccessToken, south.Customer.PublicId)))
        {
            var body = TitleOnly("Written by a stranger");
            body["rowVersion"] = RowVersionOf(before);
            await Send(HttpMethod.Get, Path(customer, record), token).ShouldBeAsync(HttpStatusCode.NotFound);
            await Send(HttpMethod.Put, Path(customer, record), token, body).ShouldBeAsync(HttpStatusCode.NotFound);
            await Send(HttpMethod.Post, $"{Path(customer, record)}/discard", token, new { rowVersion = RowVersionOf(before) })
                .ShouldBeAsync(HttpStatusCode.NotFound);
        }

        (await RecordsAsync()).ShouldBe(1);
        (await GetAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId, record)).GetRawText().ShouldBe(before.GetRawText());
    }

    private static JsonObject With(string field, JsonNode value) => new() { ["title"] = Title, [field] = value };
}
