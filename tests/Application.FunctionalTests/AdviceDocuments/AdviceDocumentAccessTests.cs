using System.Net;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using static MyWealthV2.Application.FunctionalTests.AdviceDocuments.AdviceDocumentHttp;
using TradeConfirmationHttp = MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceDocuments;

/// <summary>Advice-document R1, R2, R8, R31 to R33: who reads a document of an advice record, and where.</summary>
[Parallelizable]
public class AdviceDocumentAccessTests : TestBase
{
    [SetUp]
    public void ClearScheduler() => Scheduler.Clear();

    // R8: the trade confirmation has a choice per Customer, and this report has none.
    [Test]
    public async Task TheAutomaticReportsOfACustomer_LeaveTheReportOff_AndNobodyTurnsItOnOrOff()
    {
        var world = await GrantedAsync();
        await BatchHttp.GrantAsync(world.Tenant.PublicId, BatchHttp.TradeConfirmationId);
        var token = world.TenantAdmin.AccessToken;

        (await BatchHttp.ReadAutomaticReportsAsync(token, world.Customer.PublicId)).Select(row => row.ReportId)
            .ShouldBe([BatchHttp.TradeConfirmationId]);
        foreach (var enabled in new[] { true, false })
        {
            await BatchHttp.SetAutomaticReportAsync(token, world.Customer.PublicId, ReportId, new { enabled })
                .ShouldBeAsync(HttpStatusCode.NotFound);
        }
    }

    // R1: an event makes the document, and nothing else.
    [Test]
    public async Task ARequest_ASchedule_AndABatchOfTheReport_AreNotFound()
    {
        var world = await GrantedAsync();
        var token = world.TenantAdmin.AccessToken;
        var parameters = new { customerId = world.Customer.PublicId };

        await TenantHttp.Send(HttpMethod.Post, "/reports/request", token, new { reportId = ReportId, parameters })
            .ShouldBeAsync(HttpStatusCode.NotFound);
        await TenantHttp.Send(HttpMethod.Post, "/reports/schedules", token,
                new { reportId = ReportId, parameters, cron = "0 3 1 7 *", isActive = true })
            .ShouldBeAsync(HttpStatusCode.NotFound);
        await BatchHttp.RequestBatchAsync(token, ReportId, new { }).ShouldBeAsync(HttpStatusCode.NotFound);
    }

    // R2: advice.read, with the scope of the Customer routes.
    [Test]
    public async Task ATenantAdmin_AnOfficer_AndTheAdviserOfTheCustomer_ReadTheExecution_AndDownloadTheFile()
    {
        var world = await GrantedAsync();
        var (execution, _) = await MadeAsync(world);
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);

        foreach (var token in new[] { world.TenantAdmin.AccessToken, world.AdviserToken.AccessToken, officer })
        {
            (await CodesAsync(token)).ShouldBe([Code]);
            (await EventExecutionsAsync(token)).ShouldBe([execution]);
            (await EventExecutionsAsync(token, $"&customerId={world.Customer.PublicId}")).ShouldBe([execution]);
            (await EventExecutionsAsync(token, $"&customerId={world.OtherCustomer.PublicId}")).ShouldBeEmpty();
            await AdviceHttp.Send(HttpMethod.Get, $"/reports/executions/{execution}", token).ShouldBeAsync(HttpStatusCode.OK);
            var file = await DownloadAsync(token, execution);
            file.StatusCode.ShouldBe(HttpStatusCode.OK, await file.Content.ReadAsStringAsync());
            file.Content.Headers.ContentType!.MediaType.ShouldBe("application/pdf");
        }
    }

    // R33: a list that does not ask for the executions of events leaves them off.
    [Test]
    public async Task AListThatDoesNotAskForEvents_LeavesTheDocumentOff()
    {
        var world = await GrantedAsync();
        await MadeAsync(world);

        var list = await BatchHttp.ReadAsync(world.AdviserToken.AccessToken, "/reports/executions");

        list.GetProperty("items").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task AnAdviserOfAnotherCustomer_AndACallerOfAnotherTenant_FindNothing()
    {
        var world = await GrantedAsync();
        var south = await GrantedAsync("South Advisory", "south-advisory");
        var (execution, _) = await MadeAsync(world);
        var bob = await FunctionalTestSetup.Oidc.SignInAsync("bob@north-advisory.example", "Password1!", "north-advisory");

        foreach (var token in new[] { bob.AccessToken, south.TenantAdmin.AccessToken, south.AdviserToken.AccessToken })
        {
            (await EventExecutionsAsync(token)).ShouldBeEmpty();
            await AdviceHttp.Send(HttpMethod.Get, $"/reports/executions/{execution}", token).ShouldBeAsync(HttpStatusCode.NotFound);
            await DownloadAsync(token, execution).ShouldBeAsync(HttpStatusCode.NotFound);
        }

        await DownloadAsync(null, execution).ShouldBeAsync(HttpStatusCode.Unauthorized);
    }

    // R2, R33: no report route gives a Customer this report, also not that of their own advice.
    [Test]
    public async Task TheCustomer_FindsNothingOnTheReportRoutes()
    {
        var world = await GrantedAsync();
        await BatchHttp.GrantAsync(world.Tenant.PublicId, BatchHttp.StatementId);
        var (execution, _) = await MadeAsync(world);
        var token = world.CustomerToken.AccessToken;

        (await CodesAsync(token)).ShouldBe(["customer-statement"]);
        (await EventExecutionsAsync(token)).ShouldBeEmpty();
        await AdviceHttp.Send(HttpMethod.Get, $"/reports/executions/{execution}", token).ShouldBeAsync(HttpStatusCode.NotFound);
        await DownloadAsync(token, execution).ShouldBeAsync(HttpStatusCode.NotFound);
    }

    // R2: advice.read opens this report and no other report of a Customer.
    [Test]
    public async Task AnOfficer_ReadsNoOtherReportOfACustomer()
    {
        var world = await GrantedAsync();
        await BatchHttp.GrantAsync(world.Tenant.PublicId, BatchHttp.StatementId);
        await BatchHttp.GrantAsync(world.Tenant.PublicId, BatchHttp.TradeConfirmationId);
        var confirmation = await TradeConfirmationHttp.StoreAsync(world.Tenant.Id, world.Customer.PublicId, "Event");
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);

        (await CodesAsync(officer)).ShouldBe([Code]);
        (await EventExecutionsAsync(officer)).ShouldBeEmpty();
        await AdviceHttp.Send(HttpMethod.Get, $"/reports/executions/{confirmation}", officer).ShouldBeAsync(HttpStatusCode.Forbidden);
        await DownloadAsync(officer, confirmation).ShouldBeAsync(HttpStatusCode.Forbidden);
        (await BatchHttp.ReadAsync(officer, "/reports/schedules?scope=Customer")).GetArrayLength().ShouldBe(0);
    }

    // R13: the file of a withdrawn record stays, for the firm.
    [Test]
    public async Task AfterAWithdrawal_TheFirmStillDownloadsTheFile()
    {
        var world = await GrantedAsync();
        var (execution, record) = await MadeAsync(world);

        await WithdrawAsync(world, record);

        await DownloadAsync(world.AdviserToken.AccessToken, execution).ShouldBeAsync(HttpStatusCode.OK);
    }

    /// <summary>A given record whose document is made.</summary>
    private static async Task<(Guid Execution, Guid Record)> MadeAsync(NominatedWorld world)
    {
        var record = await GivenAsync(world);
        await TradeConfirmationHttp.DeliverEventsAsync();
        var execution = (await ExecutionsAsync(world.Tenant.Id)).Single().PublicId;
        await RunAsync(execution);
        return (execution, record);
    }

    private static async Task<string[]> CodesAsync(string token) =>
        (await BatchHttp.ReadAsync(token, "/reports?scope=Customer")).EnumerateArray()
        .Select(item => item.GetProperty("code").GetString()!).ToArray();

    private static async Task<Guid[]> EventExecutionsAsync(string token, string filter = "") =>
        (await BatchHttp.ReadAsync(token, $"/reports/executions?triggerKind=Event{filter}")).GetProperty("items").EnumerateArray()
        .Select(item => item.GetProperty("id").GetGuid()).ToArray();
}
