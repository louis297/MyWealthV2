using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.Reports.CustomerTransactions;

/// <summary>Report-schedule-period R8–R11: <c>period</c> on a schedule of the Customer Transactions Report, its
/// refusals, and its refusal on a request by hand.</summary>
[Parallelizable]
public class CustomerTransactionsSchedulePeriodTests : TestBase
{
    private static readonly Guid CustomerTransactionsId = Guid.Parse("8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f11");

    [SetUp]
    public void ClearScheduler()
    {
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Clear();
    }

    [Test]
    public async Task AScheduleWithAPeriod_Is201_AndTheListKeepsThePeriodWithNoDate()
    {
        var (admin, customer) = await FirmAsync();

        var created = await CreateAsync(admin, new { customerId = customer, period = "LastQuarter", includeClosedAccounts = false });

        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var scheduleId = await CustodialHttp.ReadIdAsync(created);
        var parameters = await ListedParametersAsync(admin, scheduleId);
        parameters.GetProperty("customerId").GetGuid().ShouldBe(customer);
        parameters.GetProperty("period").GetString().ShouldBe("LastQuarter");
        parameters.GetProperty("includeClosedAccounts").GetBoolean().ShouldBeFalse();
        parameters.TryGetProperty("from", out _).ShouldBeFalse(parameters.GetRawText());
        parameters.TryGetProperty("to", out _).ShouldBeFalse(parameters.GetRawText());
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Recurring
            .Select(item => item.ScheduleId).ShouldContain(scheduleId);
    }

    [Test]
    public async Task AScheduleWithTwoDates_IsStoredAsToday_WithNoPeriod()
    {
        var (admin, customer) = await FirmAsync();

        var created = await CreateAsync(admin, new { customerId = customer, from = "2026-01-01", to = "2026-03-31" });

        var scheduleId = await CustodialHttp.ReadIdAsync(created);
        var parameters = await ListedParametersAsync(admin, scheduleId);
        parameters.GetProperty("from").GetString().ShouldBe("2026-01-01");
        parameters.GetProperty("to").GetString().ShouldBe("2026-03-31");
        parameters.TryGetProperty("period", out _).ShouldBeFalse(parameters.GetRawText());
    }

    [Test]
    public async Task EachBadPeriod_Is400AtItsField_OnCreate()
    {
        var (admin, customer) = await FirmAsync();

        (await CustodialHttp.ErrorsAsync(await CreateAsync(admin, new { customerId = customer, period = "LastMonth", from = "2026-01-01", to = "2026-01-31" })))
            .ShouldBeError("period", "Send period, or from and to, not both.");
        (await CustodialHttp.ErrorsAsync(await CreateAsync(admin, new { customerId = customer, period = "LastMonth", to = "2026-01-31" })))
            .ShouldBeError("period", "Send period, or from and to, not both.");
        (await CustodialHttp.ErrorsAsync(await CreateAsync(admin, new { customerId = customer, period = "LastWeek" })))
            .ShouldBeError("period", "period must be LastMonth, LastQuarter, LastHalfYear or LastYear.");
        (await CustodialHttp.ErrorsAsync(await CreateAsync(admin, new { customerId = customer, period = 3 })))
            .ShouldBeError("parameters", "parameters are not valid.");
        (await CustodialHttp.ErrorsAsync(await CreateAsync(admin, new { customerId = customer })))
            .ShouldBeError("from", "from is required.");
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Recurring.ShouldBeEmpty();
    }

    [Test]
    public async Task AnUpdate_TakesAPeriodInPlaceOfTwoDates_AndRefusesBoth()
    {
        var (admin, customer) = await FirmAsync();
        var scheduleId = await CustodialHttp.ReadIdAsync(
            await CreateAsync(admin, new { customerId = customer, from = "2026-01-01", to = "2026-03-31" }));

        var both = await UpdateAsync(admin, scheduleId, new { customerId = customer, period = "LastMonth", from = "2026-01-01", to = "2026-01-31" });
        (await CustodialHttp.ErrorsAsync(both)).ShouldBeError("period", "Send period, or from and to, not both.");

        var updated = await UpdateAsync(admin, scheduleId, new { customerId = customer, period = "LastYear" });
        updated.StatusCode.ShouldBe(HttpStatusCode.NoContent, await updated.Content.ReadAsStringAsync());
        var parameters = await ListedParametersAsync(admin, scheduleId);
        parameters.GetProperty("period").GetString().ShouldBe("LastYear");
        parameters.TryGetProperty("from", out _).ShouldBeFalse(parameters.GetRawText());
    }

    [Test]
    public async Task ARequestWithAPeriod_Is400AtPeriod_AndQueuesNothing()
    {
        var (admin, customer) = await FirmAsync();

        var response = await TenantHttp.Send(HttpMethod.Post, "/reports/request", admin, new
        {
            reportId = CustomerTransactionsId,
            parameters = new { customerId = customer, period = "LastMonth" }
        });

        (await CustodialHttp.ErrorsAsync(response)).ShouldBeError("period", "period is for a schedule.");
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Enqueued.ShouldBeEmpty();
    }

    [Test]
    public async Task AScheduleWithAPeriod_ForACustomerOfAnotherFirm_Is404()
    {
        var (admin, _) = await FirmAsync();
        var south = await TestApp.CreateTenantAsync("South Period", "south-period");
        var southAdviser = await TestApp.CreatePersonAsync(
            UserRole.Adviser, "Sol", "sol@south-period", "Password1!", south.Id);
        var southCustomer = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Sid", "sid@south-period", "Password1!", south.Id, southAdviser.Id);

        (await CreateAsync(admin, new { customerId = southCustomer.PublicId, period = "LastMonth" }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static Task<HttpResponseMessage> CreateAsync(string accessToken, object parameters) =>
        TenantHttp.Send(HttpMethod.Post, "/reports/schedules", accessToken, new
        {
            reportId = CustomerTransactionsId,
            parameters,
            cron = "0 9 3 * *",
            isActive = true
        });

    private static async Task<HttpResponseMessage> UpdateAsync(string accessToken, Guid scheduleId, object parameters)
    {
        var list = await TenantHttp.Send(HttpMethod.Get, "/reports/schedules", accessToken);
        using var json = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        var rowVersion = json.RootElement.EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == scheduleId)
            .GetProperty("rowVersion").GetString();
        return await TenantHttp.Send(HttpMethod.Put, $"/reports/schedules/{scheduleId}", accessToken, new
        {
            reportId = CustomerTransactionsId,
            parameters,
            cron = "0 9 3 * *",
            isActive = true,
            rowVersion
        });
    }

    private static async Task<JsonElement> ListedParametersAsync(string accessToken, Guid scheduleId)
    {
        var list = await TenantHttp.Send(HttpMethod.Get, "/reports/schedules", accessToken);
        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        return json.RootElement.EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == scheduleId)
            .GetProperty("parameters").Clone();
    }

    /// <summary>A firm with the report granted, its TenantAdmin's token and a Customer.</summary>
    private static async Task<(string Admin, Guid Customer)> FirmAsync()
    {
        var tenant = await TestApp.CreateTenantAsync("Firm Period", "firm-period");
        await TestApp.CreatePersonAsync(UserRole.TenantAdmin, "Tess", "tess@firm-period", "Password1!", tenant.Id);
        var adviser = await TestApp.CreatePersonAsync(UserRole.Adviser, "Ann", "ann@firm-period", "Password1!", tenant.Id);
        var customer = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Cee", "cee@firm-period", "Password1!", tenant.Id, adviser.Id);
        var system = await TenantHttp.SignInSystemAdmin();
        (await TenantHttp.Send(HttpMethod.Post, $"/tenants/{tenant.PublicId}/reports", system.AccessToken, new { reportId = CustomerTransactionsId }))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        var admin = await FunctionalTestSetup.Oidc.SignInAsync("tess@firm-period", "Password1!", "firm-period");
        return (admin.AccessToken, customer.PublicId);
    }
}
