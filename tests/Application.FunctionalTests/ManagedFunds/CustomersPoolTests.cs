using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Broker;
using MyWealthV2.Application.FunctionalTests.InKindTransfers;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.Rebalances;
using MyWealthV2.Application.FunctionalTests.Withdrawals;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Managed funds R19 (docs/features/managed-funds.md §4.4): while a fund of the Tenant has a bank account and a
/// safekeeping account in the same currency, every flow of a Customer goes on through the Tenant's own.</summary>
[Parallelizable]
public class CustomersPoolTests : TestBase
{
    [Test]
    public async Task DepositInstructions_AreThoseOfTheClientMoneyAccount()
    {
        var world = await WithdrawalWorld.CreateAsync();
        await FundOutsideHttp.InsertFundAsync(world.Tenant.Id);

        var response = await AccountHttp.Send(HttpMethod.Get, $"/accounts/{world.AccountId}/deposit-instructions", world.CustomerToken);

        (await FundHttp.JsonAsync(response, HttpStatusCode.OK)).GetProperty("accountNumber").GetString().ShouldBe(world.ClientMoney.AccountNumber);
    }

    [Test]
    public async Task AnApprovedWithdrawal_IsPaidFromTheClientMoneyAccount()
    {
        var world = await WithdrawalWorld.CreateAsync();
        await FundOutsideHttp.InsertFundAsync(world.Tenant.Id);
        var id = await world.RequestAsync(100m);

        var response = await WithdrawalHttp.ActAsync(world.SecondTenantAdmin, id, "approve");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var payment = await db.OutgoingPayments.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => db.Withdrawals.IgnoreQueryFilters().Any(withdrawal => withdrawal.Id == row.WithdrawalId && withdrawal.PublicId == id));
        payment.ClientMoneyAccountId.ShouldBe(world.ClientMoney.Id);
    }

    [Test]
    public async Task AnOrder_HasTheTenantsSettlementAccountAndSafekeepingAccount()
    {
        var world = await TransferWorld.CreateAsync();
        FakeBrokers.SetBankAccount("USD");
        await FundOutsideHttp.InsertFundAsync(world.Tenant.Id);

        var order = await OrderHttp.OrderAsync(await world.Orders.PlaceAsync("Buy", 1m));

        order.SafekeepingAccountId.ShouldBe(world.Safekeeping.Id);
        order.ClientMoneyAccountId.ShouldBe((await BankFeed.BankFeedHttp.ClientMoneyAccountAsync(world.Tenant.Id, "USD")).Id);
    }

    [Test]
    public async Task TheOrdersOfARebalance_HaveTheTenantsSettlementAccountAndSafekeepingAccount()
    {
        var world = await RebalanceWorld.CreateAsync();
        var safekeeping = await SafekeepingHttp.EnsureActiveAsync(world.Tenant.Id, "USD");
        FakeBrokers.SetBankAccount("USD");
        await FundOutsideHttp.InsertFundAsync(world.Tenant.Id);
        var (_, rebalanceId) = await world.ProposeAsync();

        await RebalanceHttp.ConfirmedAsync(world.Adviser, rebalanceId);

        var orders = await RebalanceHttp.OrdersOfAsync(rebalanceId);
        orders.ShouldNotBeEmpty();
        var clientMoney = await BankFeed.BankFeedHttp.ClientMoneyAccountAsync(world.Tenant.Id, "USD");
        orders.ShouldAllBe(order => order.SafekeepingAccountId == safekeeping.Id && order.ClientMoneyAccountId == clientMoney.Id);
    }

    [Test]
    public async Task AnInKindTransfer_GoesThroughTheTenantsSafekeepingAccount()
    {
        var world = await TransferWorld.CreateAsync();
        await FundOutsideHttp.InsertFundAsync(world.Tenant.Id);

        var id = await world.ApprovedAsync("In", 10m);

        (await TransferHttp.TransferAsync(id)).SafekeepingAccountId.ShouldBe(world.Safekeeping.Id);
    }

    private static FakeBrokerConnections FakeBrokers =>
        FunctionalTestSetup.WebApiServices.GetRequiredService<FakeBrokerConnections>();
}
