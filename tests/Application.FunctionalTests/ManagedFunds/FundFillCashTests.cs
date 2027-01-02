using System.Net;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Broker;
using MyWealthV2.Application.FunctionalTests.LedgerChecks;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUnitWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Orders R36 and trade-settlement R30 on the account of a fund that owes money: what the broker has done is booked,
/// whatever the fund still owes its unit holders or Inland Revenue, as long as the money that is being paid stays.</summary>
[Parallelizable]
public class FundFillCashTests : TestBase
{
    /// <summary>An Instrument in NZD at 100.00, and the broker's bank account in NZD.</summary>
    private static async Task<Guid> InstrumentAsync(string admin)
    {
        FunctionalTestSetup.WebApiServices.GetRequiredService<FakeBrokerConnections>().SetBankAccount("NZD");
        return await OrderHttp.CreateInstrumentAsync(admin, quoteCurrency: "NZD");
    }

    /// <summary>Cash that leaves the account of the fund now, until <paramref name="left"/> is left: no day of the past changes.</summary>
    private static async Task SpendDownToAsync(string admin, Guid account, decimal left) =>
        await PostedBeforeTheEntryCheck.InsertCashAsync(
            account, "TransferOut", left - await FundAccountHttp.CashAsync(admin, account), DateTimeOffset.UtcNow.ToString("o"));

    /// <summary>An order that the broker filled at <paramref name="price"/>; its id and that of the fill report.</summary>
    private static async Task<(Guid Order, string Fill)> FillAsync(
        string admin, Guid account, Guid instrument, string side, decimal quantity, decimal price = 100m)
    {
        var id = await OrderHttp.PlaceAsync(admin, account, instrument, side, quantity);
        await BrokerHttp.SendAsync();
        var fill = BrokerHttp.Feed.AddFill(id, quantity, price);
        await BrokerHttp.RunReportsAsync();
        return (id, fill.Id!);
    }

    private static async Task ShouldBePostedAsync(Guid order, decimal netCash)
    {
        var fill = (await OrderHttp.OrderAsync(order)).Fills.ShouldHaveSingleItem();
        (fill.Status, fill.HoldReason, fill.NetCash).ShouldBe((OrderFillStatus.Posted, null, netCash));
    }

    /// <summary>The fund holds 300 of the Instrument and has 1,500.00 in cash. It owes 30,000.00 for a redemption, which awaits
    /// that cash.</summary>
    private static async Task<(DealingWorld World, Guid Account, Guid Instrument, DealingSettlement Owed)> OwingAsync()
    {
        var world = await DealingWorld.CreateAsync();
        var account = world.Units.CashAccountId;
        var instrument = await InstrumentAsync(world.Admin);
        await OrderHttp.InsertHoldingAsync(account, instrument, 300m, 100m);
        await SpendDownToAsync(world.Admin, account, 1_500m);
        await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.Units, 30_000m, Day(1));
        await world.Units.RunAsync(1);
        var owed = (await DealingSettlementDb.OfAsync(world.FundId)).ShouldHaveSingleItem();
        (owed.Status, owed.Amount).ShouldBe((DealingSettlementStatus.AwaitingCash, 30_000m));
        return (world, account, instrument, owed);
    }

    [Test]
    public async Task TheSalesThatRaiseTheMoneyOfARedemption_ArePosted_AndTheRedemptionIsPaid()
    {
        var (world, account, instrument, owed) = await OwingAsync();

        var first = await FillAsync(world.Admin, account, instrument, "Sell", 150m);
        var second = await FillAsync(world.Admin, account, instrument, "Sell", 150m);

        await ShouldBePostedAsync(first.Order, 15_000m);
        await ShouldBePostedAsync(second.Order, 15_000m);
        (await FundAccountHttp.CashAsync(world.Admin, account)).ShouldBe(31_500m);

        // Fund-dealing R25: once the sales have settled, the fund can pay what it owes.
        BrokerHttp.Feed.AddSettled(first.Order, first.Fill);
        BrokerHttp.Feed.AddSettled(second.Order, second.Fill);
        await BrokerHttp.RunReportsAsync();
        var paid = await TenantHttp.Send(
            HttpMethod.Post, $"{FundHttp.Path}/{world.FundId}/dealing-settlements/{owed.PublicId}/pay", world.Admin,
            new { rowVersion = Convert.ToBase64String(owed.RowVersion) });
        paid.StatusCode.ShouldBe(HttpStatusCode.NoContent, await paid.Content.ReadAsStringAsync());
        (await DealingSettlementDb.FindAsync(owed.Id)).Status.ShouldBe(DealingSettlementStatus.AwaitingPayment);
    }

    /// <summary>Fund-tax R28: the tax is reserved cash, and the fund has less than it. The 200,000.00 of the unit holder who left is
    /// being paid.</summary>
    [Test]
    public async Task ASaleOfAFundThatOwesTax_IsPosted()
    {
        var world = await FundTaxWorld.AppliedAsync();
        var instrument = await InstrumentAsync(world.Admin);
        await OrderHttp.InsertHoldingAsync(world.CashAccountId, instrument, 10m, 100m);
        await SpendDownToAsync(world.Admin, world.CashAccountId, 200_010m);

        var (sale, _) = await FillAsync(world.Admin, world.CashAccountId, instrument, "Sell", 1m);

        await ShouldBePostedAsync(sale, 100m);
        (await FundAccountHttp.CashAsync(world.Admin, world.CashAccountId)).ShouldBe(200_110m);
    }
}
