using System.Net;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeHttp;

namespace MyWealthV2.Application.FunctionalTests.AdvisoryFees;

/// <summary>Advisory-fee-accrual R1–R9: <c>/fees/advisory-schedules</c>.</summary>
[Parallelizable]
public class AdvisoryFeeScheduleTests : TestBase
{
    private static IEnumerable<(HttpMethod Method, string Path, object? Body)> Routes(Guid id) =>
    [
        (HttpMethod.Get, Schedules, null),
        (HttpMethod.Get, $"{Schedules}/{id}", null),
        (HttpMethod.Post, Schedules, ScheduleBody("NZD", Today.AddDays(10))),
        (HttpMethod.Put, $"{Schedules}/{id}", UpdateBody(Today.AddDays(11), StaleRowVersion)),
        (HttpMethod.Delete, $"{Schedules}/{id}", null)
    ];

    [Test]
    public async Task WithoutBearer_Returns401_WithoutRedirect()
    {
        foreach (var (method, path, body) in Routes(Guid.NewGuid()))
        {
            var response = await Send(method, path, null, body);
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, $"{method} {path}");
            response.Headers.Location.ShouldBeNull();
        }
    }

    [Test]
    public async Task Customer_Returns403_OnEveryRoute()
    {
        var world = await NominatedWorld.CreateAsync();
        var id = await CreateScheduleAsync(world.TenantAdmin.AccessToken, "NZD", Today.AddDays(10));

        foreach (var (method, path, body) in Routes(id))
        {
            (await Send(method, path, world.CustomerToken.AccessToken, body))
                .StatusCode.ShouldBe(HttpStatusCode.Forbidden, $"{method} {path}");
        }
    }

    [Test]
    public async Task Adviser_Reads_ButEveryWriteReturns403()
    {
        var world = await NominatedWorld.CreateAsync();
        var id = await CreateScheduleAsync(world.TenantAdmin.AccessToken, "NZD", Today.AddDays(10));
        var token = world.AdviserToken.AccessToken;
        var rowVersion = await RowVersionAsync(world.TenantAdmin.AccessToken, id);

        (await GetAsync(token, Schedules)).GetProperty("totalCount").GetInt32().ShouldBe(1);
        (await GetAsync(token, $"{Schedules}/{id}")).GetProperty("id").GetGuid().ShouldBe(id);
        (await Send(HttpMethod.Post, Schedules, token, ScheduleBody("NZD", Today.AddDays(20))))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Put, $"{Schedules}/{id}", token, UpdateBody(Today.AddDays(11), rowVersion)))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Delete, $"{Schedules}/{id}", token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await CountSchedulesAsync()).ShouldBe(1);
    }

    [Test]
    public async Task DisabledTenant_Returns403()
    {
        var world = await NominatedWorld.CreateAsync();
        await TenantDisabler.DisableAsync(world.Tenant.Id);

        (await Send(HttpMethod.Get, Schedules, world.TenantAdmin.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task TenantAdmin_Creates_AndGetReturnsTheItem_Pending()
    {
        var world = await NominatedWorld.CreateAsync();

        var id = await CreateScheduleAsync(world.TenantAdmin.AccessToken, " nzd ", Today.AddDays(9), null, S2);

        var item = await GetAsync(world.TenantAdmin.AccessToken, $"{Schedules}/{id}");
        item.GetProperty("id").GetGuid().ShouldBe(id);
        item.GetProperty("currency").GetString().ShouldBe("NZD");
        item.GetProperty("effectiveFrom").GetString().ShouldBe(Today.AddDays(9).ToString("yyyy-MM-dd"));
        item.GetProperty("bands").EnumerateArray()
            .Select(band => (band.GetProperty("from").GetDecimal(), band.GetProperty("ratePercent").GetDecimal()))
            .ShouldBe([(0m, 0.9m), (500000m, 0.7m), (1000000m, 0.5m)]);
        item.GetProperty("inEffect").GetBoolean().ShouldBeFalse();
        item.GetProperty("rowVersion").GetString().ShouldNotBeNullOrEmpty();
    }

    [Test]
    public async Task List_FiltersByCurrency_AndSortsByCurrencyThenDate()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var usdLate = await CreateScheduleAsync(token, "USD", Today.AddDays(40));
        var nzd = await CreateScheduleAsync(token, "NZD", Today.AddDays(5));
        var usdEarly = await CreateScheduleAsync(token, "USD", Today.AddDays(10));

        Ids(await GetAsync(token, Schedules)).ShouldBe([nzd, usdEarly, usdLate]);
        Ids(await GetAsync(token, $"{Schedules}?currency=usd")).ShouldBe([usdEarly, usdLate]);
    }

    [Test]
    public async Task ATenantIdFromATenantAdmin_Returns400_OnCreateAndList()
    {
        var world = await NominatedWorld.CreateAsync();

        var create = await Send(HttpMethod.Post, Schedules, world.TenantAdmin.AccessToken,
            ScheduleBody("NZD", Today.AddDays(10), world.Tenant.PublicId));
        (await CustodialHttp.ErrorsAsync(create)).Keys.ShouldContain("TenantId");
        var list = await Send(HttpMethod.Get, $"{Schedules}?tenantId={world.Tenant.PublicId}", world.TenantAdmin.AccessToken);
        (await CustodialHttp.ErrorsAsync(list)).Keys.ShouldContain("TenantId");
        (await CountSchedulesAsync()).ShouldBe(0);
    }

    [Test]
    public async Task SystemAdmin_NeedsTenantIdOnCreateAndList_AndMayReadAndWriteAcrossTenants()
    {
        var world = await NominatedWorld.CreateAsync();
        var systemAdmin = (await AccountHttp.SignInSystemAdmin()).AccessToken;

        var withoutTenant = await Send(HttpMethod.Post, Schedules, systemAdmin, ScheduleBody("NZD", Today.AddDays(10)));
        (await CustodialHttp.ErrorsAsync(withoutTenant)).Keys.ShouldContain("TenantId");
        (await Send(HttpMethod.Get, Schedules, systemAdmin)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Send(HttpMethod.Post, Schedules, systemAdmin, ScheduleBody("NZD", Today.AddDays(10), Guid.NewGuid())))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var id = await CreateScheduleAsync(systemAdmin, "NZD", Today.AddDays(10), world.Tenant.PublicId);
        (await GetAsync(systemAdmin, $"{Schedules}/{id}")).GetProperty("currency").GetString().ShouldBe("NZD");
        Ids(await GetAsync(systemAdmin, $"{Schedules}?tenantId={world.Tenant.PublicId}")).ShouldBe([id]);
        Ids(await GetAsync(world.TenantAdmin.AccessToken, Schedules)).ShouldBe([id]);

        (await Send(HttpMethod.Put, $"{Schedules}/{id}", systemAdmin,
                UpdateBody(Today.AddDays(12), await RowVersionAsync(systemAdmin, id))))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await Send(HttpMethod.Delete, $"{Schedules}/{id}", systemAdmin)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await CountSchedulesAsync()).ShouldBe(0);
    }

    [Test]
    public async Task SystemAdmin_NamingADisabledTenant_Returns400Disabled()
    {
        var world = await NominatedWorld.CreateAsync();
        var systemAdmin = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        await TenantDisabler.DisableAsync(world.Tenant.Id);

        var response = await Send(HttpMethod.Post, Schedules, systemAdmin, ScheduleBody("NZD", Today.AddDays(10), world.Tenant.PublicId));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await ProblemResponse.ReadAsync(response);
        problem.Code.ShouldBe("disabled");
        (await CountSchedulesAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Create_EffectiveFromTodayOrEarlier_Returns400_TomorrowIsAccepted()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;

        foreach (var day in new[] { Today, Today.AddDays(-3) })
        {
            var response = await Send(HttpMethod.Post, Schedules, token, ScheduleBody("NZD", day));
            (await CustodialHttp.ErrorsAsync(response)).Keys.ShouldContain("EffectiveFrom");
        }

        await CreateScheduleAsync(token, "NZD", Today.AddDays(1));
        (await CountSchedulesAsync()).ShouldBe(1);
    }

    [Test]
    public async Task Create_ADuplicateDate_Returns400_AtEffectiveFrom()
    {
        var world = await NominatedWorld.CreateAsync();
        await CreateScheduleAsync(world.TenantAdmin.AccessToken, "NZD", Today.AddDays(10));

        var response = await Send(HttpMethod.Post, Schedules, world.TenantAdmin.AccessToken, ScheduleBody("NZD", Today.AddDays(10)));

        (await CustodialHttp.ErrorsAsync(response)).Keys.ShouldContain("EffectiveFrom");
        (await CountSchedulesAsync()).ShouldBe(1);
    }

    private static IEnumerable<TestCaseData> InvalidShapes()
    {
        var day = Today.AddDays(10);
        yield return new TestCaseData(Set(ScheduleBody("NZD", day), "bands", Array.Empty<object>()), "Bands")
            .SetName("Create_NoBands_Returns400");
        yield return new TestCaseData(ScheduleBody("NZD", day, null, Enumerable.Range(0, 11).Select(i => Band(i * 100m, 1m)).ToArray()), "Bands")
            .SetName("Create_ElevenBands_Returns400");
        yield return new TestCaseData(ScheduleBody("NZD", day, null, Band(5m, 1m)), "Bands[0].From").SetName("Create_FirstBandNotAtZero_Returns400");
        yield return new TestCaseData(ScheduleBody("NZD", day, null, Band(0m, 1m), Band(100m, 0.5m), Band(100m, 0.4m)), "Bands[2].From")
            .SetName("Create_BandsNotAscending_Returns400");
        yield return new TestCaseData(ScheduleBody("NZD", day, null, Band(0m, 1m), Band(100.001m, 0.5m)), "Bands[1].From")
            .SetName("Create_BandFromWithTooManyDecimals_Returns400");
        yield return new TestCaseData(ScheduleBody("NZD", day, null, Band(0m, 100.5m)), "Bands[0].RatePercent").SetName("Create_RateAbove100_Returns400");
        yield return new TestCaseData(ScheduleBody("NZD", day, null, Band(0m, -1m)), "Bands[0].RatePercent").SetName("Create_NegativeRate_Returns400");
        yield return new TestCaseData(ScheduleBody("NZD", day, null, Band(0m, 1.12345m)), "Bands[0].RatePercent")
            .SetName("Create_RateWithFiveDecimals_Returns400");
        yield return new TestCaseData(ScheduleBody("ZZZ", day), "Currency").SetName("Create_UnknownCurrency_Returns400");
        yield return new TestCaseData(new Dictionary<string, object?> { ["currency"] = "NZD", ["bands"] = S1 }, "EffectiveFrom")
            .SetName("Create_WithoutEffectiveFrom_Returns400");
    }

    private static Dictionary<string, object?> Set(Dictionary<string, object?> body, string key, object? value)
    {
        body[key] = value;
        return body;
    }

    [TestCaseSource(nameof(InvalidShapes))]
    public async Task Create_AnInvalidShape_Returns400_AtTheField(Dictionary<string, object?> body, string field)
    {
        var world = await NominatedWorld.CreateAsync();

        var response = await Send(HttpMethod.Post, Schedules, world.TenantAdmin.AccessToken, body);

        (await CustodialHttp.ErrorsAsync(response)).Keys.ShouldContain(field);
        (await CountSchedulesAsync()).ShouldBe(0);
    }

    /// <summary>§1.1: S2 is written on Monday 1 February and its second rate corrected on Wednesday 3.</summary>
    [Test]
    public async Task Update_APendingRow_Returns204_AndReplacesTheDateAndBands()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var id = await CreateScheduleAsync(token, "NZD", Today.AddDays(7), null,
            Band(0m, 0.9m), Band(500000m, 0.8m), Band(1000000m, 0.5m));

        var response = await Send(HttpMethod.Put, $"{Schedules}/{id}", token,
            UpdateBody(Today.AddDays(5), await RowVersionAsync(token, id), S2));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        var item = await GetAsync(token, $"{Schedules}/{id}");
        item.GetProperty("effectiveFrom").GetString().ShouldBe(Today.AddDays(5).ToString("yyyy-MM-dd"));
        item.GetProperty("bands")[1].GetProperty("ratePercent").GetDecimal().ShouldBe(0.7m);
        item.GetProperty("currency").GetString().ShouldBe("NZD");
    }

    [Test]
    public async Task Update_ACurrencyOrATenantInTheBody_Returns400()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var id = await CreateScheduleAsync(token, "NZD", Today.AddDays(10));

        var currency = UpdateBody(Today.AddDays(12), await RowVersionAsync(token, id));
        currency["currency"] = "USD";
        (await CustodialHttp.ErrorsAsync(await Send(HttpMethod.Put, $"{Schedules}/{id}", token, currency)))
            .Keys.ShouldContain("Currency");
        var tenant = UpdateBody(Today.AddDays(12), await RowVersionAsync(token, id));
        tenant["tenantId"] = world.Tenant.PublicId;
        (await Send(HttpMethod.Put, $"{Schedules}/{id}", token, tenant)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await GetAsync(token, $"{Schedules}/{id}")).GetProperty("currency").GetString().ShouldBe("NZD");
    }

    [Test]
    public async Task Update_AStaleRowVersion_Returns409StaleRowVersion()
    {
        var world = await NominatedWorld.CreateAsync();
        var id = await CreateScheduleAsync(world.TenantAdmin.AccessToken, "NZD", Today.AddDays(10));

        var response = await Send(HttpMethod.Put, $"{Schedules}/{id}", world.TenantAdmin.AccessToken,
            UpdateBody(Today.AddDays(12), StaleRowVersion));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ProblemResponse.ReadAsync(response)).Code.ShouldBe("stale_row_version");
    }

    [Test]
    public async Task Update_ANewDateOnOrBeforeToday_OrOntoAnotherRowsDate_Returns400()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var id = await CreateScheduleAsync(token, "NZD", Today.AddDays(10));
        await CreateScheduleAsync(token, "NZD", Today.AddDays(20));

        foreach (var day in new[] { Today, Today.AddDays(20) })
        {
            var response = await Send(HttpMethod.Put, $"{Schedules}/{id}", token, UpdateBody(day, await RowVersionAsync(token, id)));
            (await CustodialHttp.ErrorsAsync(response)).Keys.ShouldContain("EffectiveFrom");
        }
    }

    [Test]
    public async Task Update_AnInvalidShape_Returns400_AtTheField()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var id = await CreateScheduleAsync(token, "NZD", Today.AddDays(10));

        var response = await Send(HttpMethod.Put, $"{Schedules}/{id}", token,
            UpdateBody(Today.AddDays(12), await RowVersionAsync(token, id), Band(5m, 1m)));

        (await CustodialHttp.ErrorsAsync(response)).Keys.ShouldContain("Bands[0].From");
    }

    [Test]
    public async Task Delete_APendingRow_Returns204_AndTheRowIsGone()
    {
        var world = await NominatedWorld.CreateAsync();
        var id = await CreateScheduleAsync(world.TenantAdmin.AccessToken, "NZD", Today.AddDays(10));

        (await Send(HttpMethod.Delete, $"{Schedules}/{id}", world.TenantAdmin.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await Send(HttpMethod.Get, $"{Schedules}/{id}", world.TenantAdmin.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CountSchedulesAsync()).ShouldBe(0);
    }

    /// <summary>R5–R7: from its first day on a row is in effect; it is not changed or deleted, and a new row of the
    /// currency cannot start on or before today.</summary>
    [TestCase(0)]
    [TestCase(-7)]
    public async Task ARowInEffect_Returns409_OnUpdateAndDelete(int daysFromToday)
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var id = await CreateScheduleAsync(token, "NZD", Today.AddDays(1));
        await MoveEffectiveFromAsync(id, Today.AddDays(daysFromToday));

        (await GetAsync(token, $"{Schedules}/{id}")).GetProperty("inEffect").GetBoolean().ShouldBeTrue();
        var update = await Send(HttpMethod.Put, $"{Schedules}/{id}", token, UpdateBody(Today.AddDays(30), await RowVersionAsync(token, id)));
        update.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ProblemResponse.ReadAsync(update)).Code.ShouldBe("advisory_fee_schedule_in_effect");
        var delete = await Send(HttpMethod.Delete, $"{Schedules}/{id}", token);
        delete.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ProblemResponse.ReadAsync(delete)).Code.ShouldBe("advisory_fee_schedule_in_effect");
        (await GetAsync(token, $"{Schedules}/{id}")).GetProperty("effectiveFrom").GetString()
            .ShouldBe(Today.AddDays(daysFromToday).ToString("yyyy-MM-dd"));
        (await CountSchedulesAsync()).ShouldBe(1);
    }

    /// <summary>R9: a trade fee schedule of the currency is no advisory fee schedule.</summary>
    [Test]
    public async Task TheTradeFeeSchedules_AreNotListed()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        await Fees.FeeHttp.CreateScheduleAsync(token, "NZD", Today.AddDays(10));

        (await GetAsync(token, Schedules)).GetProperty("totalCount").GetInt32().ShouldBe(0);
    }

    [Test]
    public async Task UnknownId_Returns404()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var id = Guid.NewGuid();

        (await Send(HttpMethod.Get, $"{Schedules}/{id}", token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Put, $"{Schedules}/{id}", token, UpdateBody(Today.AddDays(10), StaleRowVersion)))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Delete, $"{Schedules}/{id}", token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task TwoTenants_TheOtherTenantsSchedule_Returns404_AndIsNotListed()
    {
        var world = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var theirs = await CreateScheduleAsync(south.TenantAdmin.AccessToken, "NZD", Today.AddDays(10));
        var ours = await CreateScheduleAsync(world.TenantAdmin.AccessToken, "NZD", Today.AddDays(10));
        var token = world.TenantAdmin.AccessToken;

        (await Send(HttpMethod.Get, $"{Schedules}/{theirs}", token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Get, $"{Schedules}/{theirs}", world.AdviserToken.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Put, $"{Schedules}/{theirs}", token,
                UpdateBody(Today.AddDays(12), await RowVersionAsync(south.TenantAdmin.AccessToken, theirs))))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Delete, $"{Schedules}/{theirs}", token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        Ids(await GetAsync(token, Schedules)).ShouldBe([ours]);
        (await GetAsync(south.TenantAdmin.AccessToken, $"{Schedules}/{theirs}"))
            .GetProperty("effectiveFrom").GetString().ShouldBe(Today.AddDays(10).ToString("yyyy-MM-dd"));
    }
}
