using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MyWealthV2.Application.AccountMonitoring;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.InKindTransfers;
using MyWealthV2.Domain.AccountMonitoring;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.AccountMonitoring;

/// <summary>Account-monitoring R5, R8, R17, R19, R20: the monitoring check of a Tenant over the facts recorded since its
/// last run.</summary>
[Parallelizable]
public class MonitoringCheckTests : TestBase
{
    private static async Task<Guid> RequestAsync(TransferWorld world, Guid? accountId = null, string? token = null)
    {
        var body = TransferHttp.Body(accountId ?? world.AccountId, world.InstrumentId);
        body["changesBeneficialOwner"] = true;
        return await TransferHttp.RequestAsync(token ?? world.Adviser, body);
    }

    [Test]
    public async Task ASecondRun_WritesNothing_AndNeitherDoesARunThatReadsTheSameFactAgain()
    {
        var world = await TransferWorld.CreateAsync();
        await MonitoringDb.SetMonitoringAsync(world.Tenant.Id, [MonitoringRule.OwnerChange]);
        var started = DateTimeOffset.UtcNow.AddMinutes(-5);
        await RequestAsync(world);

        (await MonitoringDb.CheckAsync(world.Tenant.Id)).Written.ShouldBe(1);
        (await MonitoringDb.CheckAsync(world.Tenant.Id)).Written.ShouldBe(0);
        await MonitoringDb.SetCheckedThroughAsync(world.Tenant.Id, started);
        (await MonitoringDb.CheckAsync(world.Tenant.Id)).Written.ShouldBe(0);

        (await MonitoringDb.AlertsAsync(world.Customer.PublicId)).Count.ShouldBe(1);
    }

    [Test]
    public async Task ATenantWithNoRow_IsCheckedThroughTheTimeItWasCreated_AndCheckedThroughMovesToTheStartOfTheRun()
    {
        var world = await TransferWorld.CreateAsync();
        await MonitoringDb.SetMonitoringAsync(world.Tenant.Id, [MonitoringRule.OwnerChange]);
        await RequestAsync(world);
        (await MonitoringDb.CheckedThroughAsync(world.Tenant.Id)).ShouldBeNull();
        var start = DateTimeOffset.UtcNow.AddSeconds(5);

        var outcome = await MonitoringDb.CheckAsync(world.Tenant.Id, start);

        outcome.ShouldBe(new MonitoringCheckOutcome(1, 1, 0));
        (await MonitoringDb.CheckedThroughAsync(world.Tenant.Id)).ShouldBe(start);
    }

    [Test]
    public async Task AFactFromBeforeCheckedThroughAndItsHour_RaisesNone()
    {
        var world = await TransferWorld.CreateAsync();
        await MonitoringDb.SetMonitoringAsync(world.Tenant.Id, [MonitoringRule.OwnerChange]);
        await RequestAsync(world);
        await MonitoringDb.SetCheckedThroughAsync(world.Tenant.Id, DateTimeOffset.UtcNow.AddMinutes(61));

        (await MonitoringDb.CheckAsync(world.Tenant.Id)).ShouldBe(new MonitoringCheckOutcome(0, 0, 0));
        (await MonitoringDb.AlertsAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task AFactWithinTheHourBeforeCheckedThrough_IsReadAgain()
    {
        var world = await TransferWorld.CreateAsync();
        await MonitoringDb.SetMonitoringAsync(world.Tenant.Id, [MonitoringRule.OwnerChange]);
        await RequestAsync(world);
        await MonitoringDb.SetCheckedThroughAsync(world.Tenant.Id, DateTimeOffset.UtcNow.AddMinutes(50));

        (await MonitoringDb.CheckAsync(world.Tenant.Id)).Written.ShouldBe(1);
    }

    [Test]
    public async Task AFailureForOneCustomer_DoesNotStopTheNext_CheckedThroughStays_AndTheNextRunReadsItsFactsAgain()
    {
        var world = await TransferWorld.CreateAsync();
        await MonitoringDb.SetMonitoringAsync(world.Tenant.Id, [MonitoringRule.OwnerChange]);
        var olgaAccount = await CustodialHttp.OpenCustodialAsync(world.TenantAdmin, world.Orders.People.OtherCustomer.PublicId);
        await RequestAsync(world);
        await RequestAsync(world, olgaAccount, world.TenantAdmin);
        var before = DateTimeOffset.UtcNow.AddMinutes(-30);
        await MonitoringDb.SetCheckedThroughAsync(world.Tenant.Id, before);

        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var customer = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().DomainUsers.IgnoreQueryFilters()
                .Where(user => user.PublicId == world.Customer.PublicId).Select(user => user.Id).SingleAsync();
            var failing = ActivatorUtilities.CreateInstance<FailingChecks>(scope.ServiceProvider, customer);
            (await failing.CheckAsync(world.Tenant.Id, DateTimeOffset.UtcNow)).ShouldBe(new MonitoringCheckOutcome(2, 1, 1));
        }

        (await MonitoringDb.CheckedThroughAsync(world.Tenant.Id)).ShouldBe(before);
        (await MonitoringDb.AlertsAsync(world.Customer.PublicId)).ShouldBeEmpty();
        (await MonitoringDb.AlertsAsync(world.Orders.People.OtherCustomer.PublicId)).Count.ShouldBe(1);

        (await MonitoringDb.CheckAsync(world.Tenant.Id)).ShouldBe(new MonitoringCheckOutcome(2, 1, 0));
        (await MonitoringDb.AlertsAsync(world.Customer.PublicId)).Count.ShouldBe(1);
        (await MonitoringDb.AlertsAsync(world.Orders.People.OtherCustomer.PublicId)).Count.ShouldBe(1);
    }

    [Test]
    public async Task ARuleTakenOffTheList_RaisesNothing_AndAFactRecordedWhileItWasOff_IsNotReadAfterItIsBack()
    {
        var world = await TransferWorld.CreateAsync();
        await MonitoringDb.SetMonitoringAsync(world.Tenant.Id, [MonitoringRule.NewPayee]);
        await RequestAsync(world);

        (await MonitoringDb.CheckAsync(world.Tenant.Id, DateTimeOffset.UtcNow.AddHours(2))).Written.ShouldBe(0);
        await MonitoringDb.SetMonitoringAsync(world.Tenant.Id, MonitoringSettings.CheckRules);
        (await MonitoringDb.CheckAsync(world.Tenant.Id, DateTimeOffset.UtcNow.AddHours(3))).Written.ShouldBe(0);

        (await MonitoringDb.AlertsAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task TheCheck_ChangesNoRowVersionOfTheTransfer_NorOfTheTenant()
    {
        var world = await TransferWorld.CreateAsync();
        await MonitoringDb.SetMonitoringAsync(world.Tenant.Id, [MonitoringRule.OwnerChange]);
        var transfer = await RequestAsync(world);
        var transferVersion = (await TransferHttp.TransferAsync(transfer)).RowVersion;
        var tenantVersion = await TenantVersionAsync(world.Tenant.Id);

        (await MonitoringDb.CheckAsync(world.Tenant.Id)).Written.ShouldBe(1);

        (await TransferHttp.TransferAsync(transfer)).RowVersion.ShouldBe(transferVersion);
        (await TenantVersionAsync(world.Tenant.Id)).ShouldBe(tenantVersion);
    }

    [Test]
    public async Task TwoTenants_EachGetTheirOwnAlerts_FromTheirOwnCheck()
    {
        var north = await TransferWorld.CreateAsync();
        await MonitoringDb.SetMonitoringAsync(north.Tenant.Id, [MonitoringRule.OwnerChange]);
        var south = await TransferWorld.CreateAsync("South Advisory", "south-advisory");
        await MonitoringDb.SetMonitoringAsync(south.Tenant.Id, [MonitoringRule.OwnerChange]);
        await RequestAsync(north);
        await RequestAsync(south);

        (await MonitoringDb.CheckAsync(north.Tenant.Id)).ShouldBe(new MonitoringCheckOutcome(1, 1, 0));

        (await MonitoringDb.AlertsAsync(north.Customer.PublicId)).Count.ShouldBe(1);
        (await MonitoringDb.AlertsAsync(south.Customer.PublicId)).ShouldBeEmpty();
        (await MonitoringHttp.IdsAsync(south.TenantAdmin, "/monitoring-alerts")).ShouldBeEmpty();
        (await MonitoringDb.CheckAsync(south.Tenant.Id)).Written.ShouldBe(1);
        (await MonitoringHttp.IdsAsync(south.TenantAdmin, "/monitoring-alerts")).Length.ShouldBe(1);
    }

    private static async Task<byte[]> TenantVersionAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return (await db.Tenants.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.Id == tenantId)).RowVersion;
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
