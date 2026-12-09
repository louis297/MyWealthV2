using System.Net;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.Performance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.Reports.Batches.BatchHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.Batches;

/// <summary>Report-batches R31–R33: the automatic reports of a Customer, read and written, and the two-tenant isolation.</summary>
[Parallelizable]
public class CustomerAutomaticReportsTests : TestBase
{
    /// <summary>North: a TenantAdmin, Ann the Adviser of Ned. The statement and the transactions report are granted.</summary>
    private static async Task<North> NorthAsync()
    {
        var (tenant, adviser, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        await GrantAsync(tenant.PublicId, StatementId);
        await GrantAsync(tenant.PublicId, TransactionsId);
        return new North(tenant.Id, tokens.AccessToken, customer.PublicId, adviser.PublicId,
            (await TestApp.IssueAccessTokenAsync(adviser)).AccessToken,
            (await TestApp.IssueAccessTokenAsync(customer)).AccessToken);
    }

    private sealed record North(int TenantId, string Admin, Guid Customer, Guid AdviserId, string Adviser, string CustomerToken);

    [Test]
    public async Task WithoutBearer_BothRoutesAre401WithoutRedirect()
    {
        var get = await AutomaticReportsAsync(null, Guid.NewGuid());
        var put = await SetAutomaticReportAsync(null, Guid.NewGuid(), StatementId, new { enabled = true });

        foreach (var response in new[] { get, put })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            response.Headers.Location.ShouldBeNull();
        }
    }

    // R31, R32: the reports that are active, granted and take a batch; with no choice, off.
    [Test]
    public async Task TheRead_ListsTheReportsThatTakeABatch_AllOffAtFirst()
    {
        var north = await NorthAsync();

        (await ReadAutomaticReportsAsync(north.Admin, north.Customer))
            .ShouldBe([(StatementId, "Customer Statement", false, false)]);
    }

    [Test]
    public async Task ThePut_StoresTheChoice_AndTheReadShowsItOnAndChosen()
    {
        var north = await NorthAsync();

        await TurnAsync(north.Admin, north.Customer, StatementId, enabled: true);
        (await ReadAutomaticReportsAsync(north.Admin, north.Customer)).ShouldBe([(StatementId, "Customer Statement", true, true)]);

        // The same value again is 204 too.
        await TurnAsync(north.Admin, north.Customer, StatementId, enabled: true);
        (await ReadAutomaticReportsAsync(north.Admin, north.Customer)).ShouldBe([(StatementId, "Customer Statement", true, true)]);

        // Turned off again: off, and a choice is stored.
        await TurnAsync(north.Admin, north.Customer, StatementId, enabled: false);
        (await ReadAutomaticReportsAsync(north.Admin, north.Customer)).ShouldBe([(StatementId, "Customer Statement", false, true)]);
    }

    // Trade-confirmation R28: a report made by an event also has a choice, off at first.
    [Test]
    public async Task TheRead_AlsoListsAReportMadeByAnEvent_OffAtFirst()
    {
        var north = await NorthAsync();
        await GrantAsync(await TenantPublicIdAsync(north.TenantId), TradeConfirmationId);

        (await ReadAutomaticReportsAsync(north.Admin, north.Customer)).ShouldBe([
            (StatementId, "Customer Statement", false, false),
            (TradeConfirmationId, "Trade Confirmation", false, false)
        ]);
    }

    [Test]
    public async Task ThePut_TurnsAReportMadeByAnEventOn()
    {
        var north = await NorthAsync();
        await GrantAsync(await TenantPublicIdAsync(north.TenantId), TradeConfirmationId);

        await TurnAsync(north.Admin, north.Customer, TradeConfirmationId, enabled: true);

        (await ReadAutomaticReportsAsync(north.Admin, north.Customer)).ShouldBe([
            (StatementId, "Customer Statement", false, false),
            (TradeConfirmationId, "Trade Confirmation", true, true)
        ]);
    }

    // R28: not granted, it is not listed and has no choice.
    [Test]
    public async Task AReportMadeByAnEventThatIsNotGranted_IsNotListed_AndThePutIs404()
    {
        var north = await NorthAsync();

        (await ReadAutomaticReportsAsync(north.Admin, north.Customer)).Select(row => row.ReportId).ShouldNotContain(TradeConfirmationId);
        (await SetAutomaticReportAsync(north.Admin, north.Customer, TradeConfirmationId, new { enabled = true }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task ABodyWithNoEnabled_OrOneThatIsNoBoolean_Is400AtEnabled()
    {
        var north = await NorthAsync();

        foreach (var body in new object[] { new { }, new { enabled = (bool?)null }, new { enabled = "yes" }, new { enabled = 1 } })
        {
            var errors = await CorporateActionHttp.ErrorsAsync(await SetAutomaticReportAsync(north.Admin, north.Customer, StatementId, body));
            errors.Keys.ShouldBe(["enabled"]);
        }

        (await ReadAutomaticReportsAsync(north.Admin, north.Customer)).ShouldBe([(StatementId, "Customer Statement", false, false)]);
    }

    [Test]
    public async Task ThePut_OfAMissingCustomer_OrOfAReportThatTakesNoBatch_IsNotGrantedOrNotActive_Is404()
    {
        var north = await NorthAsync();

        async Task ShouldBe404(Guid customerId, Guid reportId) =>
            (await SetAutomaticReportAsync(north.Admin, customerId, reportId, new { enabled = true })).StatusCode
                .ShouldBe(HttpStatusCode.NotFound);

        await ShouldBe404(Guid.NewGuid(), StatementId);
        await ShouldBe404(north.AdviserId, StatementId);
        await ShouldBe404(north.Customer, Guid.NewGuid());
        await ShouldBe404(north.Customer, TransactionsId);
        await ShouldBe404(north.Customer, PerformanceId);

        await SetCatalogAsync(StatementId, active: false);
        await ShouldBe404(north.Customer, StatementId);
        (await ReadAutomaticReportsAsync(north.Admin, north.Customer)).ShouldBeEmpty();
    }

    [Test]
    public async Task TheReadOfAMissingId_Is404()
    {
        var north = await NorthAsync();

        (await AutomaticReportsAsync(north.Admin, Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    // R32: an Adviser reads an assigned Customer and may not write; a Customer reads their own.
    [Test]
    public async Task AnAdviserAndACustomer_ReadInTheirScope_AndMayNotWrite()
    {
        var north = await NorthAsync();
        await TurnAsync(north.Admin, north.Customer, StatementId, enabled: true);
        var bea = await TestApp.CreatePersonAsync(UserRole.Adviser, "Bea", "bea@north.example", "Password1!", north.TenantId);
        var other = await TestApp.CreatePersonAsync(UserRole.Customer, "Dee", "dee@north.example", "Password1!", north.TenantId, bea.Id);

        foreach (var token in new[] { north.Adviser, north.CustomerToken })
        {
            (await ReadAutomaticReportsAsync(token, north.Customer)).ShouldBe([(StatementId, "Customer Statement", true, true)]);
            (await AutomaticReportsAsync(token, other.PublicId)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await SetAutomaticReportAsync(token, north.Customer, StatementId, new { enabled = false })).StatusCode
                .ShouldBe(HttpStatusCode.Forbidden);
        }

        (await ReadAutomaticReportsAsync(north.Admin, north.Customer)).ShouldBe([(StatementId, "Customer Statement", true, true)]);
    }

    // R32: a choice is stored whatever the status of the Customer.
    [Test]
    public async Task AChoice_IsStoredForADisabledCustomer()
    {
        var north = await NorthAsync();
        await DisableAsync(north.Customer);

        await TurnAsync(north.Admin, north.Customer, StatementId, enabled: true);

        (await ReadAutomaticReportsAsync(north.Admin, north.Customer)).ShouldBe([(StatementId, "Customer Statement", true, true)]);
    }

    [Test]
    public async Task TwoTenants_TheOtherTenantsCustomerIs404_OnBothRoutes()
    {
        var north = await NorthAsync();
        var (southTenant, _, southCustomer, southTokens) = await AccountHttp.SignInTenantAdmin(
            "South Advisory", "south-advisory", "tess@south.example", adviserEmail: "ann@south.example", customerEmail: "ned@south.example");
        await GrantAsync(southTenant.PublicId, StatementId);

        foreach (var token in new[] { north.Admin, north.Adviser, north.CustomerToken })
        {
            (await AutomaticReportsAsync(token, southCustomer.PublicId)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        (await SetAutomaticReportAsync(north.Admin, southCustomer.PublicId, StatementId, new { enabled = true })).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
        (await ReadAutomaticReportsAsync(southTokens.AccessToken, southCustomer.PublicId))
            .ShouldBe([(StatementId, "Customer Statement", false, false)]);
    }

    // R33: a request and a schedule for one Customer do not read the choice.
    [Test]
    public async Task ARequestAndAScheduleForOneCustomer_AreMade_WithTheReportOff()
    {
        var world = await CustomerPerformanceWorld.CreateAsync();
        await GrantAsync(world.Tenant.PublicId, StatementId);
        await TurnAsync(world.Token, world.Customer.PublicId, StatementId, enabled: false);

        await CustomerStatement.StatementHttp.QueueAsync(
            world.Token, new { customerId = world.Customer.PublicId, from = "2026-06-15", to = "2026-07-05" });
        var schedule = await CustomerStatement.StatementHttp.ScheduleAsync(
            world.Token, new { customerId = world.Customer.PublicId, period = "LastQuarter" });
        schedule.StatusCode.ShouldBe(HttpStatusCode.Created, await schedule.Content.ReadAsStringAsync());
    }
}
