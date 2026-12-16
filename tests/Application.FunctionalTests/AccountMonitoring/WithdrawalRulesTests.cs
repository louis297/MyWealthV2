using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.AccountClosures;
using MyWealthV2.Application.FunctionalTests.Withdrawals;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.AccountMonitoring;

/// <summary>Account-monitoring R12, R13, R16, R32: the two rules of a withdrawal, <c>NewPayee</c> and <c>InAndOut</c>.</summary>
[Parallelizable]
public class WithdrawalRulesTests : TestBase
{
    private static async Task<List<Domain.Entities.MonitoringAlert>> AlertsOfAsync(Guid customer, MonitoringRule rule) =>
        (await MonitoringDb.AlertsAsync(customer)).Where(alert => alert.Rule == rule).ToList();

    [Test]
    public async Task AWithdrawalToABankAccountVerifiedTheSameDay_RaisesNewPayee_WithItsDetail()
    {
        var world = await WithdrawalWorld.CreateAsync();
        var withdrawal = await world.RequestAsync(100m);

        await MonitoringDb.CheckAsync(world.Tenant.Id);

        var alert = (await AlertsOfAsync(world.Customer.PublicId, MonitoringRule.NewPayee)).ShouldHaveSingleItem();
        alert.Band.ShouldBe(RiskBand.Low);
        var item = await MonitoringHttp.GetAsync(world.TenantAdmin, $"/monitoring-alerts/{alert.PublicId}");
        item.GetProperty("subject").GetProperty("kind").GetString().ShouldBe("Withdrawal");
        item.GetProperty("subject").GetProperty("id").GetGuid().ShouldBe(withdrawal);
        item.GetProperty("accountId").GetGuid().ShouldBe(world.AccountId);
        var today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");
        JsonSerializer.Serialize(item.GetProperty("detail")).ShouldBe(
            $$"""{"nominatedBankAccount":"{{world.NominatedBankAccountId}}","verifiedOn":"{{today}}","requestedOn":"{{today}}","days":7}""");
    }

    [TestCase(RiskBand.Low, 6, true)]
    [TestCase(RiskBand.Low, 7, false)]
    [TestCase(RiskBand.Medium, 13, true)]
    [TestCase(RiskBand.Medium, 14, false)]
    [TestCase(RiskBand.High, 29, true)]
    [TestCase(RiskBand.High, 30, false)]
    public async Task TheDaysOfNewPayee_AreThoseOfTheBandOfTheApproval(RiskBand band, int daysBefore, bool raises)
    {
        var world = await WithdrawalWorld.CreateAsync();
        await MonitoringDb.SetBandAsync(world.Customer.PublicId, band);
        await MonitoringDb.SetVerifiedAtAsync(world.NominatedBankAccountId, DateTimeOffset.UtcNow.AddDays(-daysBefore));
        await world.RequestAsync(100m);

        await MonitoringDb.CheckAsync(world.Tenant.Id);

        var alerts = await AlertsOfAsync(world.Customer.PublicId, MonitoringRule.NewPayee);
        alerts.Count.ShouldBe(raises ? 1 : 0);
        if (raises)
        {
            alerts[0].Band.ShouldBe(band);
        }
    }

    [Test]
    public async Task ACustomerWithNoApprovedRecord_GetsTheNumbersOfHigh()
    {
        var world = await WithdrawalWorld.CreateAsync();
        var olga = world.People.OtherCustomer.PublicId;
        var account = await MonitoringDb.InsertCustodialAccountAsync(olga);
        var withdrawal = await WithdrawalDb.InsertAsync(account, 100m, WithdrawalStatus.Requested);
        await MonitoringDb.SetVerifiedAtAsync(await PayeeOfAsync(withdrawal.NominatedBankAccountId), DateTimeOffset.UtcNow.AddDays(-20));

        await MonitoringDb.CheckAsync(world.Tenant.Id);

        var alert = (await AlertsOfAsync(olga, MonitoringRule.NewPayee)).ShouldHaveSingleItem();
        alert.Band.ShouldBe(RiskBand.High);
        alert.DetailJson.ShouldNotBeNull().ShouldContain("\"days\":30");
    }

    [Test]
    public async Task TheWithdrawalOfAnAccountClosure_IsAWithdrawal()
    {
        var world = await WithdrawalWorld.CreateAsync(funding: 50m);
        var closure = await AccountClosureHttp.RequestAsync(world.Adviser, world.AccountId, world.NominatedBankAccountId);
        var withdrawal = await AccountClosureHttp.WithdrawalIdAsync(world.TenantAdmin, world.AccountId, closure);

        await MonitoringDb.CheckAsync(world.Tenant.Id);

        var alert = (await AlertsOfAsync(world.Customer.PublicId, MonitoringRule.NewPayee)).ShouldHaveSingleItem();
        var item = await MonitoringHttp.GetAsync(world.TenantAdmin, $"/monitoring-alerts/{alert.PublicId}");
        item.GetProperty("subject").GetProperty("id").GetGuid().ShouldBe(withdrawal);
    }

    [Test]
    public async Task WhileNewPayeeIsOffTheList_AWithdrawalRaisesNoNewPayee()
    {
        var world = await WithdrawalWorld.CreateAsync();
        await MonitoringDb.SetMonitoringAsync(world.Tenant.Id, [MonitoringRule.OwnerChange]);
        await world.RequestAsync(100m);

        (await MonitoringDb.CheckAsync(world.Tenant.Id)).Written.ShouldBe(0);
    }

    private static async Task<Guid> PayeeOfAsync(int nominatedBankAccountId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MyWealthV2.Infrastructure.Data.ApplicationDbContext>();
        return await db.NominatedBankAccounts.IgnoreQueryFilters().Where(row => row.Id == nominatedBankAccountId)
            .Select(row => row.PublicId).SingleAsync();
    }
}
