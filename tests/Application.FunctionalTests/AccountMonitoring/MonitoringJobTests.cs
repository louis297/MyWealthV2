using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MyWealthV2.Application.AccountMonitoring;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.FunctionalTests.InKindTransfers;
using MyWealthV2.Domain.AccountMonitoring;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.AccountMonitoring;
using MyWealthV2.Infrastructure.BankFeed;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.AccountMonitoring;

/// <summary>Account-monitoring R18: the job <c>account-monitoring</c> over the Tenants that are not disabled.</summary>
[Parallelizable]
public class MonitoringJobTests : TestBase
{
    private static async Task<TransferWorld> WorldAsync(string name = "North Advisory", string code = "north-advisory")
    {
        var world = await TransferWorld.CreateAsync(name, code);
        await MonitoringDb.SetMonitoringAsync(world.Tenant.Id, [MonitoringRule.OwnerChange]);
        var body = world.Body();
        body["changesBeneficialOwner"] = true;
        await TransferHttp.RequestAsync(world.Adviser, body);
        return world;
    }

    private static async Task<MonitoringRunOutcome> RunAsync()
    {
        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<RunMonitoringChecks>().RunAsync();
    }

    private static async Task ToggleAsync(Guid tenantId, string action)
    {
        var system = (await Tenants.TenantHttp.SignInSystemAdmin()).AccessToken;
        var item = await MonitoringHttp.GetAsync(system, $"/tenants/{tenantId}");
        var response = await MonitoringHttp.Send(HttpMethod.Post, $"/tenants/{tenantId}/{action}", system,
            new { rowVersion = item.GetProperty("rowVersion").GetString() });
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task ARun_ChecksEachTenantThatIsNotDisabled_AndADisabledOneIsReadAfterItIsEnabled()
    {
        var north = await WorldAsync();
        var south = await WorldAsync("South Advisory", "south-advisory");
        await ToggleAsync(south.Tenant.PublicId, "disable");

        (await RunAsync()).ShouldBe(new MonitoringRunOutcome(1, 1, 0));
        (await MonitoringDb.AlertsAsync(north.Customer.PublicId)).Count.ShouldBe(1);
        (await MonitoringDb.AlertsAsync(south.Customer.PublicId)).ShouldBeEmpty();
        (await MonitoringDb.CheckedThroughAsync(south.Tenant.Id)).ShouldBeNull();

        await ToggleAsync(south.Tenant.PublicId, "enable");
        (await RunAsync()).ShouldBe(new MonitoringRunOutcome(2, 1, 0));
        (await MonitoringDb.AlertsAsync(south.Customer.PublicId)).Count.ShouldBe(1);
    }

    [Test]
    public async Task AJobRunWithAFailure_IsReportedToHangfireAsFailed_AfterEveryTenantWasTried()
    {
        var north = await WorldAsync();
        var south = await WorldAsync("South Advisory", "south-advisory");
        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        var services = scope.ServiceProvider;
        int failing;
        using (var read = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            failing = await read.ServiceProvider.GetRequiredService<ApplicationDbContext>().DomainUsers.IgnoreQueryFilters()
                .Where(user => user.PublicId == north.Customer.PublicId).Select(user => user.Id).SingleAsync();
        }

        var checks = ActivatorUtilities.CreateInstance<FailingChecks>(services, failing);
        var runner = ActivatorUtilities.CreateInstance<RunMonitoringChecks>(services, (MonitoringChecks)checks);
        var job = ActivatorUtilities.CreateInstance<AccountMonitoringJob>(services, runner);

        await Should.ThrowAsync<AccountMonitoringFailedException>(() => job.Run(CancellationToken.None));

        (await MonitoringDb.AlertsAsync(north.Customer.PublicId)).ShouldBeEmpty();
        (await MonitoringDb.AlertsAsync(south.Customer.PublicId)).Count.ShouldBe(1);
    }

    [Test]
    public async Task ARunThatStartsWhileAnotherIsGoing_EndsAtOnce()
    {
        var world = await WorldAsync();
        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        var runLock = scope.ServiceProvider.GetRequiredService<SqlRunLock>();
        await using (var held = await runLock.TryAcquireAsync(AccountMonitoringJob.JobId, CancellationToken.None))
        {
            held.ShouldNotBeNull();
            await scope.ServiceProvider.GetRequiredService<AccountMonitoringJob>().Run(CancellationToken.None);
            (await MonitoringDb.AlertsAsync(world.Customer.PublicId)).ShouldBeEmpty();
        }

        await scope.ServiceProvider.GetRequiredService<AccountMonitoringJob>().Run(CancellationToken.None);
        (await MonitoringDb.AlertsAsync(world.Customer.PublicId)).Count.ShouldBe(1);
    }

    /// <summary>A check whose writes for one Customer fail.</summary>
    private sealed class FailingChecks(
        IApplicationDbContext db, ICurrencyCatalog currencies, IFxRate fxRates, ILogger<MonitoringChecks> logger, int failingCustomerId)
        : MonitoringChecks(db, currencies, fxRates, logger)
    {
        protected override Task<int> CheckCustomerAsync(
            int tenantId, MonitoringSettings settings, int customerId, DateTimeOffset now, CancellationToken cancellationToken) =>
            customerId == failingCustomerId
                ? throw new InvalidOperationException("A sample failure.")
                : base.CheckCustomerAsync(tenantId, settings, customerId, now, cancellationToken);
    }
}
