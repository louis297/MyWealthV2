using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Instruments;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Transactions;
using MyWealthV2.Application.Reports;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using UglyToad.PdfPig;

namespace MyWealthV2.Application.FunctionalTests.Reports.CustomerTransactions;

[Parallelizable]
public class GenerateCustomerTransactionsTests : TestBase
{
    private static readonly Guid CustomerTransactionsId = Guid.Parse("8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f11");

    [Test]
    public async Task ManualRequest_ThenExecute_WritesAPdfForTheUtcWindow()
    {
        var tenant = await TestApp.CreateTenantAsync("Firm Pdf", "firm-pdf");
        await TestApp.CreatePersonAsync(
            UserRole.TenantAdmin, "Tess", "tess@firm-pdf", "Password1!", tenant.Id);
        var adviser = await TestApp.CreatePersonAsync(
            UserRole.Adviser, "Ann", "ann@firm-pdf", "Password1!", tenant.Id);
        var customer = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Cee Report", "cee@firm-pdf", "Password1!", tenant.Id, adviser.Id);
        await GrantAsync(tenant.PublicId);
        var admin = await FunctionalTestSetup.Oidc.SignInAsync("tess@firm-pdf", "Password1!", "firm-pdf");

        var everyday = await OpenAccountAsync(admin.AccessToken, customer.PublicId, "Everyday", "Bank");
        var broker = await OpenAccountAsync(admin.AccessToken, customer.PublicId, "Broker book", "Brokerage");
        var closed = await OpenAccountAsync(admin.AccessToken, customer.PublicId, "Old tin", "Bank");
        var instrument = await CreateInstrumentAsync(admin.AccessToken, "VTI");

        (await PostCashAsync(admin.AccessToken, everyday, 10.50m, "2026-01-02T00:00:00Z", "salary"))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        var salary = await LatestTransactionIdAsync(everyday);
        (await ReverseAsync(admin.AccessToken, salary)).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await PostCashAsync(admin.AccessToken, everyday, 1.00m, "2026-06-01T00:00:00Z", "june-transfer"))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        (await PostOpeningAsync(admin.AccessToken, broker, instrument, "2026-03-01T00:00:00Z"))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        (await PostCashAsync(admin.AccessToken, closed, 3.00m, "2026-04-01T00:00:00Z", "closed-keep"))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        (await PostCashAsync(admin.AccessToken, closed, -3.00m, "2026-04-01T01:00:00Z", "closed-out"))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        await CloseAsync(admin.AccessToken, closed);
        (await PostCashAsync(admin.AccessToken, everyday, 4.00m, "2025-12-31T00:00:00Z", "outside-window"))
            .StatusCode.ShouldBe(HttpStatusCode.Created);

        var created = await TenantHttp.Send(
            HttpMethod.Post,
            "/reports/request",
            admin.AccessToken,
            new
            {
                reportId = CustomerTransactionsId,
                parameters = new { customerId = customer.PublicId, from = "2026-01-01", to = "2099-01-01" }
            });
        created.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        using var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var executionId = json.RootElement.GetProperty("id").GetGuid();

        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ReportJob>().Execute(executionId);

        var row = await ReadExecutionAsync(executionId);
        row.Status.ShouldBe("Succeeded");
        row.ResultStorageKey.ShouldBe($"{tenant.PublicId:D}/{executionId:D}.pdf");
        var path = Path.Combine(ReportStoragePaths.Root, tenant.PublicId.ToString("D"), $"{executionId:D}.pdf");
        var pdf = await File.ReadAllBytesAsync(path);
        Encoding.ASCII.GetString(pdf, 0, 4).ShouldBe("%PDF");

        var text = ReadPdf(pdf);
        text.ShouldContain("Customer Transactions Report");
        text.ShouldContain("Tenant: Firm Pdf");
        text.ShouldContain("Customer: Cee Report");
        text.ShouldContain("From: 2026-01-01");
        text.ShouldContain("To: 2099-01-01");
        text.ShouldContain("Include closed accounts: no");
        text.ShouldContain("10.50 NZD");
        text.ShouldContain("-10.50 NZD");
        text.ShouldContain("VTI");
        text.ShouldContain("12.5");
        text.ShouldNotContain("closed-keep");
        text.ShouldNotContain("outside-window");
        var salaryAt = text.IndexOf("salary", StringComparison.Ordinal);
        var reversalAt = text.IndexOf("Reversal", StringComparison.Ordinal);
        var openingAt = text.IndexOf("VTI", StringComparison.Ordinal);
        var juneAt = text.IndexOf("june-transfer", StringComparison.Ordinal);
        salaryAt.ShouldBeGreaterThanOrEqualTo(0);
        reversalAt.ShouldBeGreaterThan(salaryAt);
        openingAt.ShouldBeGreaterThan(reversalAt);
        juneAt.ShouldBeGreaterThan(openingAt);
    }

    /// <summary>Report-schedule-period R12 (§1.1, example 4): <c>to</c> is the last day of the report, so a report of
    /// one day lists the Transactions of that day.</summary>
    [Test]
    public async Task AReportOfOneDay_ListsTheTransactionsOfThatDay()
    {
        var tenant = await TestApp.CreateTenantAsync("Firm Day", "firm-day");
        await TestApp.CreatePersonAsync(
            UserRole.TenantAdmin, "Tess", "tess@firm-day", "Password1!", tenant.Id);
        var adviser = await TestApp.CreatePersonAsync(
            UserRole.Adviser, "Ann", "ann@firm-day", "Password1!", tenant.Id);
        var customer = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Cee Day", "cee@firm-day", "Password1!", tenant.Id, adviser.Id);
        await GrantAsync(tenant.PublicId);
        var admin = await FunctionalTestSetup.Oidc.SignInAsync("tess@firm-day", "Password1!", "firm-day");
        var everyday = await OpenAccountAsync(admin.AccessToken, customer.PublicId, "Everyday", "Bank");
        (await PostCashAsync(admin.AccessToken, everyday, 7.00m, "2025-12-31T02:00:00Z", "new-years-eve"))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        (await PostCashAsync(admin.AccessToken, everyday, 8.00m, "2026-01-01T00:00:00Z", "new-years-day"))
            .StatusCode.ShouldBe(HttpStatusCode.Created);

        var created = await TenantHttp.Send(
            HttpMethod.Post,
            "/reports/request",
            admin.AccessToken,
            new
            {
                reportId = CustomerTransactionsId,
                parameters = new { customerId = customer.PublicId, from = "2025-12-31", to = "2025-12-31" }
            });
        created.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        using var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var executionId = json.RootElement.GetProperty("id").GetGuid();

        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ReportJob>().Execute(executionId);

        var row = await ReadExecutionAsync(executionId);
        row.Status.ShouldBe("Succeeded", row.ErrorMessage);
        var path = Path.Combine(ReportStoragePaths.Root, tenant.PublicId.ToString("D"), $"{executionId:D}.pdf");
        var text = ReadPdf(await File.ReadAllBytesAsync(path));
        text.ShouldContain("From: 2025-12-31");
        text.ShouldContain("To: 2025-12-31");
        text.ShouldContain("new-years-eve");
        text.ShouldNotContain("new-years-day");
    }

    [Test]
    public async Task Execute_WhenParametersDoNotBind_FailsWithoutAFile()
    {
        var tenant = await TestApp.CreateTenantAsync("Firm Fail", "firm-fail");
        await TestApp.CreatePersonAsync(
            UserRole.TenantAdmin, "Tess", "tess@firm-fail", "Password1!", tenant.Id);
        var adviser = await TestApp.CreatePersonAsync(
            UserRole.Adviser, "Ann", "ann@firm-fail", "Password1!", tenant.Id);
        var customer = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Cee Fail", "cee@firm-fail", "Password1!", tenant.Id, adviser.Id);
        await GrantAsync(tenant.PublicId);
        var admin = await FunctionalTestSetup.Oidc.SignInAsync("tess@firm-fail", "Password1!", "firm-fail");
        var created = await TenantHttp.Send(
            HttpMethod.Post,
            "/reports/request",
            admin.AccessToken,
            new
            {
                reportId = CustomerTransactionsId,
                parameters = new { customerId = customer.PublicId, from = "2026-01-01", to = "2026-02-01" }
            });
        created.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        using var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var executionId = json.RootElement.GetProperty("id").GetGuid();
        await ReplaceParametersAsync(executionId, """{"unknown":true}""");

        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ReportJob>().Execute(executionId);

        var row = await ReadExecutionAsync(executionId);
        row.Status.ShouldBe("Failed");
        row.ResultStorageKey.ShouldBeNull();
        // Report-schedule-period R24: a refusal at the job stores the messages of the refusal.
        row.ErrorMessage.ShouldBe("unknown field.");
        var path = Path.Combine(ReportStoragePaths.Root, tenant.PublicId.ToString("D"), $"{executionId:D}.pdf");
        File.Exists(path).ShouldBeFalse();
    }

    [Test]
    public async Task Execute_WhenTheReportHasNoGenerator_FailsWithoutAFile()
    {
        var tenant = await TestApp.CreateTenantAsync("Firm Book", "firm-book");
        var executionId = await QueueAdviserBalancesAsync(tenant.Id);

        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ReportJob>().Execute(executionId);

        var row = await ReadExecutionAsync(executionId);
        row.Status.ShouldBe("Failed");
        row.ResultStorageKey.ShouldBeNull();
        var path = Path.Combine(ReportStoragePaths.Root, tenant.PublicId.ToString("D"), $"{executionId:D}.pdf");
        File.Exists(path).ShouldBeFalse();
    }

    [Test]
    public async Task Execute_ListsATransactionOncePerLegAccountOfTheCustomer()
    {
        var tenant = await TestApp.CreateTenantAsync("Firm Legs", "firm-legs");
        await TestApp.CreatePersonAsync(
            UserRole.TenantAdmin, "Tess", "tess@firm-legs", "Password1!", tenant.Id);
        var adviser = await TestApp.CreatePersonAsync(
            UserRole.Adviser, "Ann", "ann@firm-legs", "Password1!", tenant.Id);
        var customer = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Lee Legs", "lee@firm-legs", "Password1!", tenant.Id, adviser.Id);
        await GrantAsync(tenant.PublicId);
        var admin = await FunctionalTestSetup.Oidc.SignInAsync("tess@firm-legs", "Password1!", "firm-legs");
        var everyday = await OpenAccountAsync(admin.AccessToken, customer.PublicId, "Everyday", "Bank");
        var saver = await OpenAccountAsync(admin.AccessToken, customer.PublicId, "Saver", "Bank");
        await LegAccountsFixture.InsertCashTransactionAsync(
            tenant.Id, TransactionType.TransferOut, (everyday, -20m), (saver, 20m));

        var created = await TenantHttp.Send(
            HttpMethod.Post,
            "/reports/request",
            admin.AccessToken,
            new
            {
                reportId = CustomerTransactionsId,
                parameters = new { customerId = customer.PublicId, from = "2026-01-01", to = "2099-01-01" }
            });
        created.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        using var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var executionId = json.RootElement.GetProperty("id").GetGuid();
        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ReportJob>().Execute(executionId);

        (await ReadExecutionAsync(executionId)).Status.ShouldBe("Succeeded");
        var path = Path.Combine(ReportStoragePaths.Root, tenant.PublicId.ToString("D"), $"{executionId:D}.pdf");
        var text = ReadPdf(await File.ReadAllBytesAsync(path));
        text.ShouldContain("Everyday");
        text.ShouldContain("Saver");
        text.ShouldContain("-20.00 NZD");
        text.Replace("-20.00 NZD", string.Empty).ShouldContain("20.00 NZD");
    }

    [Test]
    public async Task Execute_ShowsEachRowsCustodyMode_AndTheNoteForRowsHeldElsewhere()
    {
        var tenant = await TestApp.CreateTenantAsync("Firm Custody Rows", "firm-custody-rows");
        await TestApp.CreatePersonAsync(
            UserRole.TenantAdmin, "Tess", "tess@firm-custody-rows", "Password1!", tenant.Id);
        var adviser = await TestApp.CreatePersonAsync(
            UserRole.Adviser, "Ann", "ann@firm-custody-rows", "Password1!", tenant.Id);
        var customer = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Cy Custody", "cy@firm-custody-rows", "Password1!", tenant.Id, adviser.Id);
        await GrantAsync(tenant.PublicId);
        var admin = await FunctionalTestSetup.Oidc.SignInAsync(
            "tess@firm-custody-rows", "Password1!", "firm-custody-rows");
        var managed = await CustodialHttp.OpenCustodialAsync(admin.AccessToken, customer.PublicId, "Managed");
        var everyday = await OpenAccountAsync(admin.AccessToken, customer.PublicId, "Everyday", "Bank");
        (await CustodialHttp.FundAsync(admin.AccessToken, managed, 40m)).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await CustodialHttp.FundAsync(admin.AccessToken, everyday, 8m, external: true)).StatusCode.ShouldBe(HttpStatusCode.Created);

        var created = await TenantHttp.Send(
            HttpMethod.Post,
            "/reports/request",
            admin.AccessToken,
            new
            {
                reportId = CustomerTransactionsId,
                parameters = new { customerId = customer.PublicId, from = "2026-01-01", to = "2099-01-01" }
            });
        created.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        using var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var executionId = json.RootElement.GetProperty("id").GetGuid();
        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ReportJob>().Execute(executionId);

        (await ReadExecutionAsync(executionId)).Status.ShouldBe("Succeeded");
        var path = Path.Combine(ReportStoragePaths.Root, tenant.PublicId.ToString("D"), $"{executionId:D}.pdf");
        var text = ReadPdf(await File.ReadAllBytesAsync(path));
        text.ShouldContain("Custody");
        var everydayRow = text.IndexOf("Everyday", StringComparison.Ordinal);
        var managedRow = text.IndexOf("Managed", StringComparison.Ordinal);
        text.IndexOf("Held elsewhere", everydayRow, StringComparison.Ordinal).ShouldBeGreaterThan(everydayRow);
        text.IndexOf("Held on platform", managedRow, StringComparison.Ordinal).ShouldBeGreaterThan(managedRow);
        text.ShouldContain(
            "Held elsewhere: recorded by your adviser from outside statements. The platform has not checked these figures.");
    }

    [Test]
    public async Task Execute_ShowsTheReasonOnAnAdjustmentRow()
    {
        var tenant = await TestApp.CreateTenantAsync("Firm Adjust Rows", "firm-adjust-rows");
        await TestApp.CreatePersonAsync(
            UserRole.TenantAdmin, "Tess", "tess@firm-adjust-rows", "Password1!", tenant.Id);
        var adviser = await TestApp.CreatePersonAsync(
            UserRole.Adviser, "Ann", "ann@firm-adjust-rows", "Password1!", tenant.Id);
        var customer = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Ada Adjust", "ada@firm-adjust-rows", "Password1!", tenant.Id, adviser.Id);
        await GrantAsync(tenant.PublicId);
        var admin = await FunctionalTestSetup.Oidc.SignInAsync(
            "tess@firm-adjust-rows", "Password1!", "firm-adjust-rows");
        var managed = await CustodialHttp.OpenCustodialAsync(admin.AccessToken, customer.PublicId, "Managed");
        (await CustodialHttp.FundAsync(admin.AccessToken, managed, 40m)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await CustodialHttp.ReadIdAsync(await AdjustmentWorld.PostAsync(
            admin.AccessToken,
            AdjustmentWorld.Body(managed, amount: -5m, reason: "EntryError", memo: "Wrong deposit amount")));

        var created = await TenantHttp.Send(
            HttpMethod.Post,
            "/reports/request",
            admin.AccessToken,
            new
            {
                reportId = CustomerTransactionsId,
                parameters = new { customerId = customer.PublicId, from = "2026-01-01", to = "2099-01-01" }
            });
        created.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        using var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var executionId = json.RootElement.GetProperty("id").GetGuid();
        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ReportJob>().Execute(executionId);

        (await ReadExecutionAsync(executionId)).Status.ShouldBe("Succeeded");
        var path = Path.Combine(ReportStoragePaths.Root, tenant.PublicId.ToString("D"), $"{executionId:D}.pdf");
        // The type column is narrow, so a cell can wrap; compare without whitespace.
        var text = string.Concat(ReadPdf(await File.ReadAllBytesAsync(path)).Where(ch => !char.IsWhiteSpace(ch)));
        text.ShouldContain("Adjustment(Entryerror)");
        text.ShouldContain("Wrongdepositamount");
        text.IndexOf("Adjustment(", StringComparison.Ordinal)
            .ShouldBe(text.LastIndexOf("Adjustment(", StringComparison.Ordinal));
    }

    /// <summary>Advisory-fee-collection R32: a Fee Transaction of the advisory fee run is a row like any type, with its
    /// Fee leg in the Fee column.</summary>
    [Test]
    public async Task Execute_ShowsAnAdvisoryFeeRow()
    {
        var tenant = await TestApp.CreateTenantAsync("Firm Fee Rows", "firm-fee-rows");
        await TestApp.CreatePersonAsync(
            UserRole.TenantAdmin, "Tess", "tess@firm-fee-rows", "Password1!", tenant.Id);
        var adviser = await TestApp.CreatePersonAsync(
            UserRole.Adviser, "Ann", "ann@firm-fee-rows", "Password1!", tenant.Id);
        var customer = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Fay Fee", "fay@firm-fee-rows", "Password1!", tenant.Id, adviser.Id);
        await GrantAsync(tenant.PublicId);
        var admin = await FunctionalTestSetup.Oidc.SignInAsync("tess@firm-fee-rows", "Password1!", "firm-fee-rows");
        var managed = await CustodialHttp.OpenCustodialAsync(admin.AccessToken, customer.PublicId, "Managed");
        (await CustodialHttp.FundAsync(admin.AccessToken, managed, 400m)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await AdvisoryFees.AdvisoryFeeDb.InsertScheduleAsync(tenant.Id, "USD", AdvisoryFees.CollectionWorld.On(4, 1), AdvisoryFees.AdvisoryFeeDb.S1);
        await Valuations.ValuationRunDb.SetCreatedAsync(managed, AdvisoryFees.CollectionWorld.On(3, 25));
        await AdvisoryFees.CollectionWorld.ValueAsync(managed, AdvisoryFees.CollectionWorld.On(4, 1), AdvisoryFees.CollectionWorld.On(4, 30), 800_000m);
        await AdvisoryFees.AdvisoryFeeDb.AccrueAsync(managed, AdvisoryFees.CollectionWorld.On(4, 30));

        var created = await TenantHttp.Send(
            HttpMethod.Post,
            "/reports/request",
            admin.AccessToken,
            new
            {
                reportId = CustomerTransactionsId,
                parameters = new { customerId = customer.PublicId, from = "2026-01-01", to = "2099-01-01" }
            });
        created.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        using var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var executionId = json.RootElement.GetProperty("id").GetGuid();
        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ReportJob>().Execute(executionId);

        (await ReadExecutionAsync(executionId)).Status.ShouldBe("Succeeded");
        var path = Path.Combine(ReportStoragePaths.Root, tenant.PublicId.ToString("D"), $"{executionId:D}.pdf");
        var text = string.Concat(ReadPdf(await File.ReadAllBytesAsync(path)).Where(ch => !char.IsWhiteSpace(ch)));
        text.ShouldContain("Advisoryfee");
        // The Cash and the Fee columns of the Fee row both show the leg.
        (text.Split("-400.00").Length - 1).ShouldBe(2);
    }

    private static async Task<Guid> QueueAdviserBalancesAsync(int tenantId)
    {
        var executionId = Guid.NewGuid();
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var reportId = await db.Reports
            .Where(row => row.Code == "adviser-balances")
            .Select(row => row.Id)
            .SingleAsync();
        var parameters = "{}";
        var now = DateTimeOffset.UtcNow;
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO [ReportExecutions]
                ([PublicId], [ReportId], [TenantId], [TriggerKind], [Status], [ParametersJson],
                 [Created], [CreatedBy], [LastModified], [LastModifiedBy])
            VALUES
                ({executionId}, {reportId}, {tenantId}, N'Manual', N'Queued', {parameters},
                 {now}, N'test', {now}, N'test')
            """);
        return executionId;
    }

    private static async Task ReplaceParametersAsync(Guid executionId, string parametersJson)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            UPDATE [ReportExecutions]
            SET [ParametersJson] = {parametersJson}
            WHERE [PublicId] = {executionId}
            """);
    }

    private static string ReadPdf(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        return string.Join('\n', document.GetPages().Select(page => page.Text));
    }

    private static async Task GrantAsync(Guid tenantId)
    {
        var system = await TenantHttp.SignInSystemAdmin();
        var response = await TenantHttp.Send(
            HttpMethod.Post,
            $"/tenants/{tenantId}/reports",
            system.AccessToken,
            new { reportId = CustomerTransactionsId });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    private static async Task<Guid> OpenAccountAsync(string accessToken, Guid customerId, string name, string type)
    {
        return await AccountHttp.OpenAccountAsync(accessToken, customerId, name, type);
    }

    private static async Task<Guid> CreateInstrumentAsync(string accessToken, string symbol)
    {
        var response = await InstrumentHttp.Send(HttpMethod.Post, "/instruments", accessToken, new
        {
            symbol,
            name = symbol + " fund",
            quoteCurrency = "USD"
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private static Task<HttpResponseMessage> PostCashAsync(
        string accessToken,
        Guid accountId,
        decimal amount,
        string bookedAt,
        string memo)
    {
        var body = HandEntryHttp.Cash(accountId, amount < 0 ? "TransferOut" : "TransferIn", amount, bookedAt);
        body["memo"] = memo;
        return HandEntryHttp.PostAsync(accessToken, body);
    }

    private static Task<HttpResponseMessage> PostOpeningAsync(
        string accessToken,
        Guid accountId,
        Guid instrumentId,
        string bookedAt) =>
        HandEntryHttp.PostAsync(accessToken, HandEntryHttp.OpeningHoldings(accountId, bookedAt, (instrumentId, 12.5m, 100m)));

    private static Task<HttpResponseMessage> ReverseAsync(string accessToken, Guid id) =>
        TransactionHttp.Send(HttpMethod.Post, $"/transactions/{id}/reverse", accessToken, body: null, Guid.NewGuid());

    private static async Task<Guid> LatestTransactionIdAsync(Guid accountId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.SingleAsync(row => row.PublicId == accountId);
        var transaction = await db.Transactions
            .Where(row => (row.CashLegs.Any(leg => leg.AccountId == account.Id) || row.SecurityLegs.Any(leg => leg.AccountId == account.Id)))
            .OrderByDescending(row => row.Id)
            .FirstAsync();
        return transaction.PublicId;
    }

    private static async Task CloseAsync(string accessToken, Guid accountId)
    {
        var get = await AccountHttp.Send(HttpMethod.Get, $"/accounts/{accountId}", accessToken);
        get.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await get.Content.ReadAsStringAsync());
        var close = await AccountHttp.Send(
            HttpMethod.Post,
            $"/accounts/{accountId}/close",
            accessToken,
            new { rowVersion = json.RootElement.GetProperty("rowVersion").GetString() });
        close.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static async Task<(string Status, string? ResultStorageKey, string? ErrorMessage)> ReadExecutionAsync(
        Guid executionId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var row = await db.ReportExecutions.AsNoTracking().SingleAsync(execution => execution.PublicId == executionId);
        return (row.Status, row.ResultStorageKey, row.ErrorMessage);
    }
}
