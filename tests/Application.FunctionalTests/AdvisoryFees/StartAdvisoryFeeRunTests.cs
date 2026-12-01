using System.Net;
using System.Text.Json;
using MyWealthV2.Application.AdvisoryFees.Runs;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Valuations;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeHttp;

namespace MyWealthV2.Application.FunctionalTests.AdvisoryFees;

/// <summary>Advisory-fee-accrual R1, R23: <c>POST /fees/advisory-runs</c>, a SystemAdmin's run through a date.</summary>
[Parallelizable]
public class StartAdvisoryFeeRunTests : TestBase
{
    private static DateOnly LastFinalDay => ValuationRunDb.LastFinalDay;

    private static Task<HttpResponseMessage> StartAsync(string accessToken, Guid tenantId, DateOnly throughDate) =>
        Send(HttpMethod.Post, Runs, accessToken, new { tenantId, throughDate = throughDate.ToString("yyyy-MM-dd") });

    [Test]
    public async Task Start_RunsAtOnce_AndAnswers201_WithTheRunAndItsCounts()
    {
        var world = await AdvisoryFeeWorld.CreateAsync();
        await SetValuedThroughAsync(world.AccountId, Day(1, 20));
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;

        var response = await StartAsync(system, world.Nominated.Tenant.PublicId, Day(1, 20));

        var id = await CustodialHttp.ReadIdAsync(response);
        response.Headers.Location!.ToString().ShouldEndWith($"{Runs}/{id}");
        var item = await GetAsync(system, $"{Runs}/{id}");
        item.GetProperty("trigger").GetString().ShouldBe("Manual");
        item.GetProperty("ranBy").GetProperty("name").GetString().ShouldNotBeNullOrEmpty();
        item.GetProperty("completedAt").ValueKind.ShouldNotBe(JsonValueKind.Null);
        (item.GetProperty("accountsProcessed").GetInt32(), item.GetProperty("accountsFailed").GetInt32(),
                item.GetProperty("daysAccrued").GetInt32(), item.GetProperty("daysIncomplete").GetInt32())
            .ShouldBe((1, 0, 3, 0));
        (await AccruedThroughAsync(world.AccountId)).ShouldBe(Day(1, 20));

        // No Idempotency-Key: a repeat finds every account accrued and stores a run with zero counts.
        var repeat = await CustodialHttp.ReadIdAsync(await StartAsync(system, world.Nominated.Tenant.PublicId, Day(1, 20)));
        repeat.ShouldNotBe(id);
        (await GetAsync(system, $"{Runs}/{repeat}")).GetProperty("daysAccrued").GetInt32().ShouldBe(0);
    }

    [Test]
    public async Task Start_ThroughADayThatIsNotFinal_OrNotADate_Returns400()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;

        foreach (var day in new[] { LastFinalDay.AddDays(1), Today, Today.AddDays(5) })
        {
            var response = await StartAsync(system, world.Tenant.PublicId, day);
            (await CustodialHttp.ErrorsAsync(response))["ThroughDate"].ShouldBe([StartAdvisoryFeeRunCommandHandler.NotFinalMessage]);
        }

        foreach (var text in new[] { "11/03/2026", "2026-02-30", "" })
        {
            var response = await Send(HttpMethod.Post, Runs, system, new { tenantId = world.Tenant.PublicId, throughDate = text });
            (await CustodialHttp.ErrorsAsync(response)).Keys.ShouldContain("ThroughDate");
        }

        (await CustodialHttp.ErrorsAsync(await Send(HttpMethod.Post, Runs, system, new { tenantId = world.Tenant.PublicId })))
            .Keys.ShouldContain("ThroughDate");
        (await CustodialHttp.ErrorsAsync(await Send(HttpMethod.Post, Runs, system,
                new { throughDate = LastFinalDay.ToString("yyyy-MM-dd") })))
            .Keys.ShouldContain("TenantId");
    }

    [Test]
    public async Task Start_AnUnknownTenant_Returns404_ADisabledTenantIsRun_AndOneWithNoScheduleGetsZeroCounts()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;

        (await StartAsync(system, Guid.NewGuid(), LastFinalDay)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await TenantDisabler.DisableAsync(world.Tenant.Id);
        var id = await CustodialHttp.ReadIdAsync(await StartAsync(system, world.Tenant.PublicId, LastFinalDay));
        (await GetAsync(system, $"{Runs}/{id}")).GetProperty("accountsProcessed").GetInt32().ShouldBe(0);
    }

    [Test]
    public async Task OnlyASystemAdminStartsARun_AndOnlyTenantAdminAndSystemAdminRead()
    {
        var world = await NominatedWorld.CreateAsync();

        foreach (var token in new[] { world.TenantAdmin.AccessToken, world.AdviserToken.AccessToken, world.CustomerToken.AccessToken })
        {
            (await StartAsync(token, world.Tenant.PublicId, LastFinalDay)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        foreach (var token in new[] { world.AdviserToken.AccessToken, world.CustomerToken.AccessToken })
        {
            (await Send(HttpMethod.Get, Runs, token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await Send(HttpMethod.Get, $"{Runs}/{Guid.NewGuid()}", token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        (await Send(HttpMethod.Get, Runs, world.TenantAdmin.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task WithoutBearer_Returns401_OnEveryRoute()
    {
        (await Send(HttpMethod.Get, Runs, null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await Send(HttpMethod.Get, $"{Runs}/{Guid.NewGuid()}", null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await Send(HttpMethod.Post, Runs, null, new { tenantId = Guid.NewGuid(), throughDate = "2026-03-11" }))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
