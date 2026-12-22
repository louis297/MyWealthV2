using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.FunctionalTests.FactFinds;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using static MyWealthV2.Application.FunctionalTests.AdviceRecords.AdviceHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceRecords;

/// <summary>Advice-records R28, R41: a give keeps the version of the fact find that the advice rests on.</summary>
[Parallelizable]
public class AdviceRecordFactFindVersionTests : TestBase
{
    [Test]
    public async Task AGive_KeepsTheVersion_AndTheNextWriteStartsAnother()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var before = await FactFindHttp.SaveAsync(token, customer, FactFindHttp.FullBody());

        var first = await GiveAsync(token, customer, await OpenAsync(token, customer, Body()));

        var kept = await FactFindHttp.GetAsync(token, customer);
        kept.GetProperty("version").GetInt32().ShouldBe(1);
        kept.GetProperty("kept").GetBoolean().ShouldBeTrue();
        FactFindHttp.Versions(kept).ShouldBe([(1, first.GetProperty("given").GetProperty("at").GetDateTimeOffset())]);

        var stale = await FactFindHttp.PutAsync(token, customer, FactFindHttp.FullBody(FactFindHttp.RowVersionOf(before)));
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await stale.Content.ReadAsStringAsync()).ShouldContain("stale_row_version");

        // Two gives with no write between rest on one version, kept since the first.
        await GiveAsync(token, customer, await OpenAsync(token, customer, Body()));
        var again = await FactFindHttp.GetAsync(token, customer);
        FactFindHttp.Versions(again).ShouldBe(FactFindHttp.Versions(kept));

        var next = await FactFindHttp.SaveAsync(
            token, customer, FactFindHttp.GoalsBody(FactFindHttp.RowVersionOf(again), FactFindHttp.Goal("A boat")));
        next.GetProperty("version").GetInt32().ShouldBe(2);
        next.GetProperty("kept").GetBoolean().ShouldBeFalse();
        var one = await FactFindHttp.ReadAsync(await Send(HttpMethod.Get, FactFindHttp.VersionPath(customer, 1), token));
        foreach (var field in new[] { "situation", "needs", "experience", "goals", "missing", "totals" })
        {
            one.GetProperty(field).GetRawText().ShouldBe(before.GetProperty(field).GetRawText(), field);
        }

        one.TryGetProperty("netWorth", out _).ShouldBeFalse();

        var third = await GiveAsync(token, customer, await OpenAsync(token, customer, Body()));
        third.GetProperty("factFind").GetProperty("version").GetInt32().ShouldBe(2);
        third.GetProperty("factFind").GetProperty("missing").EnumerateArray().Select(part => part.GetString())
            .ShouldBe(["FinancialSituation", "Needs"]);
        var mine = await FactFindHttp.ReadAsync(
            await Send(HttpMethod.Get, FactFindHttp.MyVersionPath(1), world.CustomerToken.AccessToken));
        mine.GetProperty("kept").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task ACustomerWithNoFactFind_GetsNoneFromAGive()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;

        var item = await GiveAsync(token, customer, await OpenAsync(token, customer, Body()));

        item.GetProperty("factFind").ValueKind.ShouldBe(JsonValueKind.Null);
        (await InDatabaseAsync(db => db.FactFinds.IgnoreQueryFilters().CountAsync())).ShouldBe(0);
        await Send(HttpMethod.Get, FactFindHttp.VersionPath(customer, 1), token).ShouldBeAsync(HttpStatusCode.NotFound);
    }
}
