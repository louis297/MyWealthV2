using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.RiskProfiles;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using static MyWealthV2.Application.FunctionalTests.AdviceRecords.AdviceHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceRecords;

/// <summary>Advice-records R1, R39, R42: the advice records of a Customer and those of the firm.</summary>
[Parallelizable]
public class GetAdviceRecordsTests : TestBase
{
    private const string Firm = "/advice-records";

    [Test]
    public async Task ALine_SaysWhatTheRecordIs_AndWhatWasDecided()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        await RiskProfileHttp.RecordAsync(token, customer, RiskProfileHttp.AssessmentBody(RiskProfileHttp.Riley));
        var (growth, unstated) = (await PortfolioAsync(token, "Growth 80/20"), await PortfolioAsync(token, "Unstated"));
        await StatePurposeAsync(token, growth, "Growth");
        var record = await OpenAsync(token, customer, Body(
            Recommendation("Assign", null, unstated), Recommendation("Assign", null, growth), Recommendation("Assign", null, growth)));
        await GiveAsync(token, customer, record);
        await ActAsync(token, customer, record, "decisions", DecisionBody("Declined")).ShouldBeAsync(HttpStatusCode.NoContent);
        await ActAsync(token, customer, record, "decisions", DecisionBody()).ShouldBeAsync(HttpStatusCode.NoContent);
        var item = await GetAsync(token, customer, record);

        var line = (await LinesAsync(token, Path(customer))).ShouldHaveSingleItem();

        Names(line).ShouldBe(
        [
            "id", "customer", "status", "title", "givenOn", "givenBy", "recommendations", "profileMatches", "disclosure",
            "decision", "replaced", "document", "updatedAt"
        ]);
        line.GetProperty("id").GetGuid().ShouldBe(record);
        Names(line.GetProperty("customer")).ShouldBe(["id", "name"]);
        line.GetProperty("customer").GetProperty("id").GetGuid().ShouldBe(customer);
        TextOf(line.GetProperty("customer"), "name").ShouldBe(world.Customer.Name);
        (TextOf(line, "status"), TextOf(line, "title"), TextOf(line, "givenOn"), TextOf(line, "givenBy"))
            .ShouldBe(("Given", Title, "2026-12-22", world.Adviser.Name));
        line.GetProperty("recommendations").GetInt32().ShouldBe(3);
        Matches(line).ShouldBe(["Named", "NotStated"]);
        TextOf(line, "decision").ShouldBe("Accepted");
        line.GetProperty("replaced").GetBoolean().ShouldBeFalse();
        line.GetProperty("updatedAt").GetRawText().ShouldBe(item.GetProperty("updatedAt").GetRawText());
        (await LinesAsync(token, Firm)).ShouldHaveSingleItem().GetRawText().ShouldBe(line.GetRawText());
    }

    [Test]
    public async Task RecordsInPreparation_ComeFirst_ThenTheOneGivenLast()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var (one, two, three, four) = (await OpenNamedAsync("One"), await OpenNamedAsync("Two"), await OpenNamedAsync("Three"),
            await OpenNamedAsync("Four"));
        await GiveAsync(token, customer, two);
        await GiveAsync(token, customer, one);
        await ActAsync(token, customer, two, "withdraw", new JsonObject { ["note"] = "A mistake." }).ShouldBeAsync(HttpStatusCode.NoContent);
        var body = Body();
        body["title"] = "Three";
        await SaveAsync(token, customer, three, body);

        foreach (var path in new[] { Path(customer), Firm })
        {
            (await LinesAsync(token, path)).Select(line => TextOf(line, "title")).ShouldBe(["Three", "Four", "One", "Two"], path);
            var page = await ReadAsync(await Send(HttpMethod.Get, $"{path}?page=2&pageSize=3", token));
            page.GetProperty("items").EnumerateArray().Select(line => TextOf(line, "title")).ShouldBe(["Two"], path);
            (page.GetProperty("page").GetInt32(), page.GetProperty("pageSize").GetInt32(), page.GetProperty("totalCount").GetInt32())
                .ShouldBe((2, 3, 4));
        }

        four.ShouldNotBe(Guid.Empty);

        Task<Guid> OpenNamedAsync(string title)
        {
            var named = Body();
            named["title"] = title;
            return OpenAsync(token, customer, named);
        }
    }

    [Test]
    public async Task EachFilter_KeepsTheRecordsOfItsValue()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        await RiskProfileHttp.RecordAsync(token, customer, RiskProfileHttp.AssessmentBody(RiskProfileHttp.Riley));
        var (growth, balanced) = (await PortfolioAsync(token, "Growth 80/20"), await PortfolioAsync(token, "Balanced model"));
        await StatePurposeAsync(token, growth, "Growth");
        await StatePurposeAsync(token, balanced, "Balanced");
        var departure = Recommendation("Assign", null, balanced);
        departure["departureReason"] = "The money is needed in four years.";
        var draft = await OpenAsync(token, customer, Named("Draft", Recommendation("Assign", null, balanced)));
        var accepted = await OpenAsync(token, customer, Named("Accepted", Recommendation("Assign", null, growth), departure));
        var undecided = await OpenAsync(token, customer, Named("Undecided", Recommendation("Assign", null, growth)));
        var withdrawn = await OpenAsync(token, customer, Named("Withdrawn"));
        foreach (var record in new[] { accepted, undecided, withdrawn })
        {
            await GiveAsync(token, customer, record);
        }

        await ActAsync(token, customer, accepted, "decisions", DecisionBody("Declined")).ShouldBeAsync(HttpStatusCode.NoContent);
        await ActAsync(token, customer, accepted, "decisions", DecisionBody()).ShouldBeAsync(HttpStatusCode.NoContent);
        await ActAsync(token, customer, withdrawn, "withdraw", new JsonObject { ["note"] = "A mistake." })
            .ShouldBeAsync(HttpStatusCode.NoContent);

        foreach (var path in new[] { Path(customer), Firm })
        {
            await ShouldListAsync("status=InPreparation", "Draft");
            await ShouldListAsync("status=Given", "Undecided", "Accepted");
            await ShouldListAsync("status=Withdrawn", "Withdrawn");
            await ShouldListAsync("decision=Accepted", "Accepted");
            await ShouldListAsync("decision=Declined");
            await ShouldListAsync("decision=None", "Draft", "Withdrawn", "Undecided");
            await ShouldListAsync("profileMatch=NotNamed", "Draft", "Accepted");
            await ShouldListAsync("profileMatch=Named", "Undecided", "Accepted");
            await ShouldListAsync("profileMatch=NotNamed&status=Given", "Accepted");
            await ShouldListAsync("profileMatch=NoProfile");
            foreach (var wrong in new[]
                     {
                         "status=given", "status=1", "decision=Maybe", "decision=none", "profileMatch=Suits", "page=0", "pageSize=0",
                         "pageSize=101"
                     })
            {
                await Send(HttpMethod.Get, $"{path}?{wrong}", token).ShouldBeAsync(HttpStatusCode.BadRequest, wrong);
            }

            async Task ShouldListAsync(string filter, params string[] titles) =>
                (await LinesAsync(token, $"{path}?{filter}")).Select(line => TextOf(line, "title")).ShouldBe(titles, $"{path}?{filter}");
        }

        // R24: a new purpose moves the line of the record in preparation, and of no given one.
        await StatePurposeAsync(token, balanced, "Growth");
        Matches((await LinesAsync(token, $"{Firm}?status=InPreparation")).Single()).ShouldBe(["Named"]);
        (await LinesAsync(token, $"{Firm}?profileMatch=NotNamed")).Select(line => TextOf(line, "title")).ShouldBe(["Accepted"]);
        draft.ShouldNotBe(Guid.Empty);
    }

    [Test]
    public async Task AReplacedRecord_SaysSo_UntilTheLaterOneIsWithdrawn()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var first = await OpenAsync(token, customer, Named("First"));
        await GiveAsync(token, customer, first);
        var body = Named("Second");
        body["replaces"] = first;
        body["changeFromEarlier"] = "Less in shares.";
        var second = await OpenAsync(token, customer, body);
        (await ReplacedAsync()).ShouldBe([("Second", false), ("First", false)]);

        await GiveAsync(token, customer, second);
        (await ReplacedAsync()).ShouldBe([("Second", false), ("First", true)]);

        await ActAsync(token, customer, second, "withdraw", new JsonObject { ["note"] = "A mistake." })
            .ShouldBeAsync(HttpStatusCode.NoContent);
        (await ReplacedAsync()).ShouldBe([("Second", false), ("First", false)]);

        async Task<(string?, bool)[]> ReplacedAsync() => (await LinesAsync(token, Path(customer)))
            .Select(line => (TextOf(line, "title"), line.GetProperty("replaced").GetBoolean())).ToArray();
    }

    [Test]
    public async Task EachCaller_ListsTheCustomersOfTheirScope()
    {
        var world = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var admin = world.TenantAdmin.AccessToken;
        await OpenAsync(admin, world.Customer.PublicId, Named("Ned's"));
        await OpenAsync(admin, world.OtherCustomer.PublicId, Named("Olga's"));
        await OpenAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId, Named("South's"));

        await ShouldListAsync(admin, Firm, "Olga's", "Ned's");
        await ShouldListAsync(officer, Firm, "Olga's", "Ned's");
        await ShouldListAsync(world.AdviserToken.AccessToken, Firm, "Ned's");
        await ShouldListAsync(south.AdviserToken.AccessToken, Firm, "South's");
        await ShouldListAsync(admin, $"{Firm}?customerId={world.OtherCustomer.PublicId}", "Olga's");
        await ShouldListAsync(admin, $"{Firm}?customerId={south.Customer.PublicId}");
        await ShouldListAsync(world.AdviserToken.AccessToken, $"{Firm}?customerId={world.OtherCustomer.PublicId}");
        await ShouldListAsync(officer, Path(world.OtherCustomer.PublicId), "Olga's");

        var path = Path(world.OtherCustomer.PublicId);
        foreach (var list in new[] { Firm, path })
        {
            await Send(HttpMethod.Get, list, null).ShouldBeAsync(HttpStatusCode.Unauthorized);
            await Send(HttpMethod.Get, list, (await AccountHttp.SignInSystemAdmin()).AccessToken).ShouldBeAsync(HttpStatusCode.Forbidden);
            await Send(HttpMethod.Get, list, world.OtherCustomerToken.AccessToken).ShouldBeAsync(HttpStatusCode.Forbidden);
        }

        foreach (var token in new[] { world.AdviserToken.AccessToken, south.TenantAdmin.AccessToken, south.AdviserToken.AccessToken })
        {
            await Send(HttpMethod.Get, path, token).ShouldBeAsync(HttpStatusCode.NotFound);
        }

        static async Task ShouldListAsync(string token, string list, params string[] titles) =>
            (await LinesAsync(token, list)).Select(line => TextOf(line, "title")).ShouldBe(titles, list);
    }

    [Test]
    public async Task TheOtherItems_SayNothingOfARecord()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var account = await AccountAsync(world);
        var portfolio = await PortfolioAsync(token, "Growth 80/20");
        var before = await ItemsAsync();

        await GiveAsync(token, customer, await OpenAsync(token, customer, Body(Recommendation("Assign", account, portfolio))));

        (await ItemsAsync()).ShouldBe(before);

        async Task<string[]> ItemsAsync()
        {
            var items = new List<string>();
            foreach (var path in new[] { $"/users/customers/{customer}", $"/accounts/{account}", $"/portfolios/{portfolio}" })
            {
                items.Add((await ReadAsync(await Send(HttpMethod.Get, path, token))).GetRawText());
            }

            return [.. items];
        }
    }

    private static string?[] Matches(JsonElement line) =>
        line.GetProperty("profileMatches").EnumerateArray().Select(match => match.GetString()).ToArray();

    private static JsonObject Named(string title, params JsonObject[] recommendations)
    {
        var body = Body(recommendations);
        body["title"] = title;
        return body;
    }
}
