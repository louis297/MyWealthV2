using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using MyWealthV2.Domain.Events;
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

    // R30, R31: on the item and on both lists, through each status of the execution.
    [Test]
    public async Task TheFirm_ReadsTheDocument_WithItsStatus()
    {
        var world = await GrantedAsync();
        var (token, customer) = (world.AdviserToken.AccessToken, world.Customer.PublicId);
        var preparing = await AdviceHttp.OpenAsync(token, customer, AdviceHttp.TitleOnly("In preparation"));
        var record = await GivenAsync(world);
        await ShouldReadAsync("null");

        await TradeConfirmationHttp.DeliverEventsAsync();
        var first = (await ExecutionsAsync(world.Tenant.Id)).Single().PublicId;
        await ShouldReadAsync(Document(first, "Queued"));
        foreach (var status in new[] { "Running", "Succeeded", "Failed" })
        {
            await BatchHttp.SetExecutionStatusAsync(first, status);
            await ShouldReadAsync(Document(first, status));
        }

        await TradeConfirmationHttp.RedeliverAsync<AdviceRecordGiven>();
        var second = (await ExecutionsAsync(world.Tenant.Id)).Last().PublicId;
        second.ShouldNotBe(first);
        await ShouldReadAsync(Document(second, "Queued"));

        static string Document(Guid execution, string status) => $"{{\"executionId\":\"{execution}\",\"status\":\"{status}\"}}";

        async Task ShouldReadAsync(string expected)
        {
            (await AdviceHttp.GetAsync(token, customer, record)).GetProperty("document").GetRawText().ShouldBe(expected);
            (await AdviceHttp.GetAsync(token, customer, preparing)).GetProperty("document").GetRawText().ShouldBe("null");
            foreach (var path in new[] { AdviceHttp.Path(customer), "/advice-records" })
            {
                (await AdviceHttp.LinesAsync(token, path)).Select(line => line.GetProperty("document").GetRawText())
                    .ShouldBe(["null", expected], path);
            }
        }
    }

    // R32: the Customer is told when a file was made, and nothing of one that is being made or that failed.
    [Test]
    public async Task TheCustomer_ReadsWhenTheFileWasMade_AndNothingBefore()
    {
        var world = await GrantedAsync();
        var token = world.CustomerToken.AccessToken;
        var record = await GivenAsync(world);
        await ShouldReadAsync(null);

        await TradeConfirmationHttp.DeliverEventsAsync();
        var execution = (await ExecutionsAsync(world.Tenant.Id)).Single().PublicId;
        foreach (var status in new[] { "Queued", "Running", "Failed" })
        {
            await BatchHttp.SetExecutionStatusAsync(execution, status);
            await ShouldReadAsync(null);
        }

        await BatchHttp.SetExecutionStatusAsync(execution, "Queued");
        await RunAsync(execution);
        await ShouldReadAsync((await ExecutionsAsync(world.Tenant.Id)).Single().LastModified);

        async Task ShouldReadAsync(DateTimeOffset? madeAt)
        {
            var item = await AdviceHttp.ReadAsync(await AdviceHttp.Send(HttpMethod.Get, $"/users/me/advice-records/{record}", token));
            var line = (await AdviceHttp.LinesAsync(token, "/users/me/advice-records")).ShouldHaveSingleItem();
            foreach (var document in new[] { item.GetProperty("document"), line.GetProperty("document") })
            {
                (document.ValueKind == JsonValueKind.Null ? null : document.GetProperty("madeAt").GetDateTimeOffset() as DateTimeOffset?)
                    .ShouldBe(madeAt);
                if (madeAt is not null)
                {
                    AdviceHttp.Names(document).ShouldBe(["madeAt"]);
                }
            }
        }
    }

    // R32.
    [Test]
    public async Task TheCustomer_DownloadsTheFileOfTheirAdvice_UntilTheRecordIsWithdrawn()
    {
        var world = await GrantedAsync();
        var (execution, record) = await MadeAsync(world);

        var mine = await MineAsync(world.CustomerToken.AccessToken, record);

        mine.StatusCode.ShouldBe(HttpStatusCode.OK, await mine.Content.ReadAsStringAsync());
        mine.Content.Headers.ContentType!.MediaType.ShouldBe("application/pdf");
        mine.Content.Headers.ContentDisposition!.FileName.ShouldBe($"advice-{record.ToString("D")[..8]}.pdf");
        var content = await mine.Content.ReadAsByteArrayAsync();
        content.Take(4).ShouldBe("%PDF"u8.ToArray());
        content.ShouldBe(await (await DownloadAsync(world.AdviserToken.AccessToken, execution)).Content.ReadAsByteArrayAsync());

        await WithdrawAsync(world, record);
        await MineAsync(world.CustomerToken.AccessToken, record).ShouldBeAsync(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task TheCustomersRoute_FindsNothing_WithoutAFile_ForARecordTheyDoNotRead_AndForAnyOtherCaller()
    {
        var world = await GrantedAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var token = world.CustomerToken.AccessToken;
        var preparing = await AdviceHttp.OpenAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, AdviceHttp.TitleOnly());
        var record = await GivenAsync(world);
        await MineAsync(null, record).ShouldBeAsync(HttpStatusCode.Unauthorized);
        foreach (var id in new[] { record, preparing, Guid.NewGuid() })
        {
            await MineAsync(token, id).ShouldBeAsync(HttpStatusCode.NotFound);
        }

        await TradeConfirmationHttp.DeliverEventsAsync();
        var execution = (await ExecutionsAsync(world.Tenant.Id)).Single().PublicId;
        foreach (var status in new[] { "Queued", "Running", "Failed" })
        {
            await BatchHttp.SetExecutionStatusAsync(execution, status);
            await MineAsync(token, record).ShouldBeAsync(HttpStatusCode.NotFound, status);
        }

        await BatchHttp.SetExecutionStatusAsync(execution, "Queued");
        await RunAsync(execution);
        await MineAsync(token, record).ShouldBeAsync(HttpStatusCode.OK);
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        foreach (var other in new[]
                 {
                     world.OtherCustomerToken.AccessToken, south.CustomerToken.AccessToken, world.AdviserToken.AccessToken,
                     world.TenantAdmin.AccessToken, officer
                 })
        {
            await MineAsync(other, record).ShouldBeAsync(HttpStatusCode.NotFound);
        }
    }

    private static Task<HttpResponseMessage> MineAsync(string? token, Guid record) =>
        AdviceHttp.Send(HttpMethod.Get, $"/users/me/advice-records/{record}/document", token);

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
