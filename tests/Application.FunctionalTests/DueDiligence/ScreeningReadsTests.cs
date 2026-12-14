using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-screening R1, R41 to R43: the screening read and the list of the screenings of a
/// record.</summary>
[Parallelizable]
public class ScreeningReadsTests : TestBase
{
    [Test]
    public async Task ATenantWithNoProvider_ReadsNoProvider_ItsSettings_AndAPartyNotAsked()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();

        var read = await ScreeningHttp.GetScreeningAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        read.GetProperty("provider").ValueKind.ShouldBe(JsonValueKind.Null);
        read.GetProperty("approvalWaits").GetBoolean().ShouldBeTrue();
        read.GetProperty("repeatDays").GetInt32().ShouldBe(30);
        read.GetProperty("screened").GetBoolean().ShouldBeFalse();
        var entry = ScreeningHttp.Party(read);
        entry.GetProperty("id").GetGuid().ShouldBe(party);
        entry.GetProperty("screened").GetBoolean().ShouldBeFalse();
        entry.GetProperty("covering").ValueKind.ShouldBe(JsonValueKind.Null);
        entry.GetProperty("pending").ValueKind.ShouldBe(JsonValueKind.Null);
        entry.GetProperty("hits").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task ATenantWithAProvider_ReadsItsConnectionAndCountry()
    {
        var (world, _) = await EvidenceHttp.RecordedWorldAsync();
        await ScreeningHttp.SetTenantAsync(world.Tenant.Id, approvalWaits: false, repeatDays: null);

        var read = await ScreeningHttp.GetScreeningAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        var provider = read.GetProperty("provider");
        provider.GetProperty("connection").GetString().ShouldBe("simulator");
        provider.GetProperty("country").GetString().ShouldBe("NZ");
        provider.GetProperty("countryName").GetString().ShouldBe("New Zealand");
        read.GetProperty("approvalWaits").GetBoolean().ShouldBeFalse();
        read.GetProperty("repeatDays").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task ACustomerWithNoRecord_ReadsNoParty()
    {
        var world = await NominatedWorld.CreateAsync();

        var read = await ScreeningHttp.GetScreeningAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        read.GetProperty("parties").GetArrayLength().ShouldBe(0);
        read.GetProperty("screened").GetBoolean().ShouldBeFalse();
        (await ScreeningHttp.GetScreeningsAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId))
            .GetProperty("totalCount").GetInt32().ShouldBe(0);
    }

    [Test]
    public async Task APendingScreening_IsReadBesideTheOneThatCovers_WithItsAttemptsAndWhoAsked()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var covering = await ScreeningHttp.OwnSearchAsync(token, customer, party);
        var pending = await ScreeningHttp.AddPendingAsync(customer, ScreeningTrigger.Request);

        var entry = ScreeningHttp.Party(await ScreeningHttp.GetScreeningAsync(token, customer));

        entry.GetProperty("screened").GetBoolean().ShouldBeTrue();
        entry.GetProperty("covering").GetProperty("id").GetGuid().ShouldBe(covering);
        var waiting = entry.GetProperty("pending");
        waiting.GetProperty("id").GetGuid().ShouldBe(pending);
        waiting.GetProperty("kind").GetString().ShouldBe("Provider");
        waiting.GetProperty("status").GetString().ShouldBe("Pending");
        waiting.GetProperty("trigger").GetString().ShouldBe("Request");
        waiting.GetProperty("connection").GetString().ShouldBe("simulator");
        waiting.GetProperty("requestedBy").GetProperty("name").GetString().ShouldBe("Tess Admin");
        waiting.GetProperty("searchedBy").ValueKind.ShouldBe(JsonValueKind.Null);
        waiting.GetProperty("attempts").GetInt32().ShouldBe(0);
        waiting.GetProperty("lastAttemptAt").ValueKind.ShouldBe(JsonValueKind.Null);
        waiting.GetProperty("lastFailure").ValueKind.ShouldBe(JsonValueKind.Null);
        waiting.GetProperty("answeredAt").ValueKind.ShouldBe(JsonValueKind.Null);
        waiting.GetProperty("moreHits").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task APendingScreeningAlone_IsNotScreened()
    {
        var (world, _) = await EvidenceHttp.RecordedWorldAsync();
        await ScreeningHttp.AddPendingAsync(world.Customer.PublicId);

        var read = await ScreeningHttp.GetScreeningAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        read.GetProperty("screened").GetBoolean().ShouldBeFalse();
        ScreeningHttp.Party(read).GetProperty("covering").ValueKind.ShouldBe(JsonValueKind.Null);
        ScreeningHttp.Party(read).GetProperty("pending").GetProperty("trigger").GetString().ShouldBe("Submission");
        ScreeningHttp.Party(read).GetProperty("pending").GetProperty("requestedBy").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task TheScreenings_AreListedNewestFirst_WithTheResultsOfEachAnswer()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var first = await ScreeningHttp.OwnSearchAsync(token, customer, party);
        var second = await ScreeningHttp.OwnSearchAsync(
            token, customer, party, [ScreeningHttp.Entry(), ScreeningHttp.Entry("Sanctions", listName: "Sample consolidated list")]);

        var list = await ScreeningHttp.GetScreeningsAsync(token, customer);

        list.GetProperty("totalCount").GetInt32().ShouldBe(2);
        var items = list.GetProperty("items").EnumerateArray().ToArray();
        items.Select(item => item.GetProperty("id").GetGuid()).ShouldBe([second, first]);
        items[0].TryGetProperty("hits", out _).ShouldBeFalse();
        var results = items[0].GetProperty("results").EnumerateArray().ToArray();
        results.Length.ShouldBe(2);
        results.Select(result => result.GetProperty("listName").GetString())
            .ShouldBe(["Sample list of prominent public functions", "Sample consolidated list"], ignoreOrder: true);
        results.ShouldAllBe(result => result.GetProperty("score").ValueKind == JsonValueKind.Null);
        var hitIds = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(token, customer))
            .Select(hit => hit.GetProperty("id").GetGuid());
        results.Select(result => result.GetProperty("hit").GetGuid()).ShouldBe(hitIds, ignoreOrder: true);
        items[1].GetProperty("results").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task AnAdviserASystemAdminAndACustomer_Get403_OnBothReads_AndNoBearerIs401()
    {
        var (world, _) = await EvidenceHttp.RecordedWorldAsync();
        var customer = world.Customer.PublicId;
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var path in new[] { ScreeningHttp.ScreeningPath(customer), ScreeningHttp.ScreeningsPath(customer) })
        {
            foreach (var token in new[] { world.AdviserToken.AccessToken, system.AccessToken, world.CustomerToken.AccessToken })
            {
                (await DueDiligenceHttp.Send(HttpMethod.Get, path, token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, path);
            }

            var anonymous = await DueDiligenceHttp.Send(HttpMethod.Get, path, accessToken: null);
            anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            anonymous.Headers.Location.ShouldBeNull();
        }
    }

    [Test]
    public async Task ATenantAdminOfAnotherTenant_Gets404_OnBothReads()
    {
        var (world, _) = await EvidenceHttp.RecordedWorldAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var customer = world.Customer.PublicId;

        foreach (var path in new[]
                 {
                     ScreeningHttp.ScreeningPath(customer), ScreeningHttp.ScreeningsPath(customer),
                     ScreeningHttp.ScreeningPath(world.Adviser.PublicId), ScreeningHttp.ScreeningPath(Guid.NewGuid())
                 })
        {
            var token = path.Contains(customer.ToString()) ? south.TenantAdmin.AccessToken : world.TenantAdmin.AccessToken;
            (await DueDiligenceHttp.Send(HttpMethod.Get, path, token)).StatusCode.ShouldBe(HttpStatusCode.NotFound, path);
        }
    }

    private static JsonElement StaffScreening(JsonElement item) => item.GetProperty("screening");

    [Test]
    public async Task TheStaffRead_IsNotAsked_Waiting_ThenAnswered()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;

        StaffScreening(await DueDiligenceHttp.GetAsync(token, customer)).GetProperty("state").GetString().ShouldBe("NotAsked");
        await ScreeningHttp.AddPendingAsync(customer);
        StaffScreening(await DueDiligenceHttp.GetAsync(token, customer)).GetProperty("state").GetString().ShouldBe("Waiting");
        await ScreeningHttp.OwnSearchAsync(token, customer, party);
        StaffScreening(await DueDiligenceHttp.GetAsync(token, customer)).GetProperty("state").GetString().ShouldBe("Answered");
    }

    [Test]
    public async Task ATenantAdmin_ReadsScreenedTheHitsToDecideAndTheMatches_AndAnAdviser_OnlyTheStateAndTheSetting()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        await ScreeningHttp.OwnSearchAsync(token, customer, party,
            [ScreeningHttp.Entry(), ScreeningHttp.Entry("Sanctions", name: "Listed"), ScreeningHttp.Entry(name: "Exposed Again")]);
        var hits = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(token, customer));
        foreach (var hit in hits.Where(hit => hit.GetProperty("name").GetString() != "Exposed Again"))
        {
            await DecisionHttp.ShouldBeNoContent(await DueDiligenceHttp.Send(HttpMethod.Post,
                ScreeningHttp.HitPath(customer, hit.GetProperty("id").GetGuid(), "match"), token,
                new { note = "Our customer.", rowVersion = hit.GetProperty("rowVersion").GetString() }));
        }

        var admin = StaffScreening(await DueDiligenceHttp.GetAsync(token, customer));
        admin.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["state", "approvalWaits", "screened", "hitsToDecide", "matches"], ignoreOrder: true);
        admin.GetProperty("state").GetString().ShouldBe("Answered");
        admin.GetProperty("approvalWaits").GetBoolean().ShouldBeTrue();
        admin.GetProperty("screened").GetBoolean().ShouldBeFalse();
        admin.GetProperty("hitsToDecide").GetInt32().ShouldBe(1);
        admin.GetProperty("matches").EnumerateArray().Select(kind => kind.GetString())
            .ShouldBe(["PoliticallyExposedPerson", "Sanctions"]);
        var adviser = StaffScreening(await DueDiligenceHttp.GetAsync(world.AdviserToken.AccessToken, customer));
        adviser.EnumerateObject().Select(property => property.Name).ShouldBe(["state", "approvalWaits"], ignoreOrder: true);
        adviser.GetProperty("state").GetString().ShouldBe("Answered");
    }

    [Test]
    public async Task ACustomerWithNoRecord_IsNotAsked()
    {
        var world = await NominatedWorld.CreateAsync();
        await ScreeningHttp.SetTenantAsync(world.Tenant.Id, approvalWaits: false);

        var screening = StaffScreening(await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));

        screening.GetProperty("state").GetString().ShouldBe("NotAsked");
        screening.GetProperty("approvalWaits").GetBoolean().ShouldBeFalse();
        screening.GetProperty("screened").GetBoolean().ShouldBeFalse();
        screening.GetProperty("hitsToDecide").GetInt32().ShouldBe(0);
        screening.GetProperty("matches").GetArrayLength().ShouldBe(0);
    }
}
