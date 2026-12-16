using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.AccountMonitoring;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.AccountMonitoring;

/// <summary>Account-monitoring R38, R40: no note, grounds, reference, payer name or amount of a detail in a log line, and
/// no event raised.</summary>
[Parallelizable]
public class MonitoringPrivacyTests : TestBase
{
    private const string Note = "Sample note about the cousin";
    private const string Grounds = "Sample grounds of the hidden kind";
    private const string Reference = "SAMPLEREF-424242";
    private const string Payer = "ZEBEDEE QUILLFEATHER";
    private const string Amount = "8765.43";

    private static readonly string[] Values = [Note, Grounds, Reference, Payer, Amount];

    private static CapturedWebApiLogs Logs() => FunctionalTestSetup.WebApiServices.GetRequiredService<CapturedWebApiLogs>();

    private static void ShouldHoldNoValue(IReadOnlyList<string> lines)
    {
        foreach (var value in Values)
        {
            lines.ShouldAllBe(line => !line.Contains(value), value);
        }
    }

    private static async Task<int> OutboxCountAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().OutboxMessages.IgnoreQueryFilters().CountAsync();
    }

    [Test]
    public async Task WritesThatSucceed_AndARunOfTheJob_LogTheCommandsAndTheIds_AndNoValue_AndWriteNoOutboxRow()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var account = await CustodialHttp.OpenCustodialAsync(admin, customer, currency: "NZD");
        await MonitoringFacts.DepositAsync(account, decimal.Parse(Amount, System.Globalization.CultureInfo.InvariantCulture), Payer);
        var outbox = await OutboxCountAsync();
        Logs().Clear();

        await using (var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope())
        {
            (await scope.ServiceProvider.GetRequiredService<RunMonitoringChecks>().RunAsync()).Written.ShouldBe(1);
        }

        var alert = await MonitoringHttp.RaisedAsync(world.AdviserToken.AccessToken, customer, Note);
        (await MonitoringHttp.Send(HttpMethod.Post, "/monitoring-alerts/close", admin, new { alerts = new[] { alert }, outcome = "Unexplained", note = Note }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var record = await MonitoringHttp.IdAsync(await MonitoringHttp.Send(HttpMethod.Post, "/suspicion-records", admin,
            new { customerId = customer, formedOn = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd"), grounds = Grounds, alerts = new[] { alert } }));
        var rowVersion = (await MonitoringHttp.GetAsync(admin, $"/suspicion-records/{record}")).GetProperty("rowVersion").GetString();
        (await MonitoringHttp.Send(HttpMethod.Post, $"/suspicion-records/{record}/decide", admin, new
        {
            decision = "Reported",
            reportedOn = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd"),
            reference = Reference,
            note = Note,
            rowVersion
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await MonitoringHttp.GetAsync(admin, $"/users/customers/{customer}/account-activity");

        var lines = Logs().Lines;
        lines.ShouldContain(line => line.Contains(nameof(RaiseMonitoringAlertCommand)) && line.Contains(customer.ToString()));
        lines.ShouldContain(line => line.Contains(nameof(CloseMonitoringAlertsCommand)) && line.Contains(alert.ToString()));
        lines.ShouldContain(line => line.Contains(nameof(DecideSuspicionRecordCommand)) && line.Contains(record.ToString()));
        lines.ShouldContain(line => line.Contains(world.Tenant.PublicId.ToString()) && line.Contains("monitoring check"));
        ShouldHoldNoValue(lines);
        (await OutboxCountAsync()).ShouldBe(outbox);
    }

    [Test]
    public async Task WritesThatFail_LogNoValue()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        Logs().Clear();

        (await MonitoringHttp.Send(HttpMethod.Post, "/monitoring-alerts", admin, new { customerId = customer, note = Note + new string('x', 2000) }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await MonitoringHttp.Send(HttpMethod.Post, "/monitoring-alerts/close", admin, new { alerts = new[] { Guid.NewGuid() }, outcome = "Explained", note = Note }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await MonitoringHttp.Send(HttpMethod.Post, "/suspicion-records", admin, new { customerId = customer, formedOn = "2999-01-01", grounds = Grounds }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var record = await MonitoringHttp.IdAsync(await MonitoringHttp.Send(HttpMethod.Post, "/suspicion-records", admin,
            new { customerId = customer, formedOn = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd"), grounds = Grounds }));
        (await MonitoringHttp.Send(HttpMethod.Post, $"/suspicion-records/{record}/decide", admin,
                new { decision = "NotReported", reference = Reference, note = Note, rowVersion = "AAAAAAAAAAE=" }))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);

        ShouldHoldNoValue(Logs().Lines);
    }
}
