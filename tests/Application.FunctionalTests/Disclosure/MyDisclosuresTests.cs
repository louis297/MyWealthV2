using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.AdvisoryFees;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using static MyWealthV2.Application.FunctionalTests.Disclosure.DisclosureHttp;

namespace MyWealthV2.Application.FunctionalTests.Disclosure;

/// <summary>Advice-disclosure R1, R12 and R38: what a Customer reads of the disclosure they were given.</summary>
[Parallelizable]
public class MyDisclosuresTests : TestBase
{
    private const string Mine = "/users/me/disclosures";

    [Test]
    public async Task WithoutBearer_Returns401_Not302()
    {
        await Send(HttpMethod.Get, Mine, null).ShouldBeAsync(HttpStatusCode.Unauthorized);
        await Send(HttpMethod.Get, $"{Mine}/{Guid.NewGuid()}", "not-a-token").ShouldBeAsync(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task TheCustomer_ReadsTheLinesInForce_TheLatestDayFirst()
    {
        var world = await WrittenAsync();
        await WrittenOnAsync(world.Tenant.Id, 1, Today.AddDays(-9));
        await AdviserWrittenOnAsync(world.Adviser.Id, 1, Today.AddDays(-9));
        var alex = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var older = await RecordAsync(
            alex, customer, LineBody(["Products", "Fees"], 1, world.Adviser.PublicId, 1, Today.AddDays(-5)));
        var newer = await RecordAsync(alex, customer, LineBody(["Duties"], givenOn: Today.AddDays(-1)));
        var wrong = await RecordAsync(alex, customer, LineBody(["Limits"], givenOn: Today));
        await Send(HttpMethod.Post, $"{LinePath(customer, wrong)}/withdraw", alex, new JsonObject { ["note"] = "Twice." })
            .ShouldBeAsync(HttpStatusCode.NoContent);

        var list = await GetAsync(world.CustomerToken.AccessToken, Mine);

        Names(list).ShouldBe(["items"]);
        var items = list.GetProperty("items");
        Column(items, "id").ShouldBe([$"{newer}", $"{older}"]);
        items[1].GetRawText().ShouldBe(
            $$"""{"id":"{{older}}","givenOn":"{{Today.AddDays(-5):yyyy-MM-dd}}","channel":"Email","inWriting":true,"writtenOffered":null,"statementVersion":1,"sections":["Products","Fees"],"adviser":{"name":"{{world.Adviser.Name}}","version":1},"acknowledgedOn":null}""");
        await Send(HttpMethod.Get, $"{Mine}/{wrong}", world.CustomerToken.AccessToken).ShouldBeAsync(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task OneLine_ReadsTheWordsAndTheRatesOfItsDay_AndNothingOfTheFirmsOwn()
    {
        var world = await WrittenAsync();
        await WrittenOnAsync(world.Tenant.Id, 1, Today.AddDays(-9));
        await AdviserWrittenOnAsync(world.Adviser.Id, 1, Today.AddDays(-9));
        await AdvisoryFeeDb.InsertScheduleAsync(world.Tenant.Id, "NZD", Today.AddDays(-30), AdvisoryFeeDb.S1);
        await AdvisoryFeeDb.InsertScheduleAsync(world.Tenant.Id, "NZD", Today.AddDays(-2), AdvisoryFeeDb.S2);
        var alex = world.AdviserToken.AccessToken;
        var body = LineBody(["Fees"], 1, world.Adviser.PublicId, 1, Today.AddDays(-5));
        body["note"] = "The customer was in a hurry.";
        var id = await RecordAsync(alex, world.Customer.PublicId, body);
        await Send(HttpMethod.Post, $"{LinePath(world.Customer.PublicId, id)}/acknowledgement", alex, new JsonObject
        {
            ["acknowledgedOn"] = $"{Today.AddDays(-4):yyyy-MM-dd}", ["channel"] = "Phone", ["note"] = "A short answer."
        }).ShouldBeAsync(HttpStatusCode.NoContent);
        await WriteStatementAsync(world.Tenant.PublicId, 1, ["Limits"]);

        var item = await GetAsync(world.CustomerToken.AccessToken, $"{Mine}/{id}");

        Names(item).ShouldBe(
        [
            "id", "givenOn", "channel", "inWriting", "writtenOffered", "firm", "statement", "advisoryFeeSchedules", "adviser",
            "acknowledgement"
        ]);
        item.GetProperty("firm").GetString().ShouldBe("North Advisory");
        Column(item.GetProperty("statement").GetProperty("sections"), "text").ShouldBe([FeesText]);
        Column(item.GetProperty("advisoryFeeSchedules"), "effectiveFrom").ShouldBe([$"{Today.AddDays(-30):yyyy-MM-dd}"]);
        item.GetProperty("adviser").GetRawText().ShouldBe(
            $$"""{"name":"{{world.Adviser.Name}}","version":1,"financialAdviser":true,"reliability":"Censured on 1 March 2026."}""");
        item.GetProperty("acknowledgement").GetRawText().ShouldBe(
            $$"""{"on":"{{Today.AddDays(-4):yyyy-MM-dd}}","channel":"Phone"}""");
        var text = item.GetRawText();
        text.ShouldNotContain("hurry");
        text.ShouldNotContain("short answer");
        text.ShouldNotContain($"{world.Adviser.PublicId}");
    }

    [Test]
    public async Task AnotherCustomersLine_AndAnUnknownOne_Return404()
    {
        var north = await WrittenAsync();
        var south = await WrittenAsync("South Advisory", "south-advisory");
        var others = await RecordAsync(north.TenantAdmin.AccessToken, north.OtherCustomer.PublicId, LineBody(["Fees"]));
        var souths = await RecordAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId, LineBody(["Fees"]));

        foreach (var id in new[] { others, souths, Guid.NewGuid() })
        {
            await Send(HttpMethod.Get, $"{Mine}/{id}", north.CustomerToken.AccessToken).ShouldBeAsync(HttpStatusCode.NotFound);
        }

        (await GetAsync(north.CustomerToken.AccessToken, Mine)).GetProperty("items").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task AnyOtherRole_Gets404()
    {
        var world = await WrittenAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        var id = await RecordAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, LineBody(["Fees"]));
        await GetAsync(world.CustomerToken.AccessToken, $"{Mine}/{id}");

        foreach (var token in new[] { world.TenantAdmin.AccessToken, world.AdviserToken.AccessToken, officer, system })
        {
            await Send(HttpMethod.Get, Mine, token).ShouldBeAsync(HttpStatusCode.NotFound);
            await Send(HttpMethod.Get, $"{Mine}/{id}", token).ShouldBeAsync(HttpStatusCode.NotFound);
        }
    }
}
