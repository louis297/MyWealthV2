using System.Net;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Broker;
using MyWealthV2.Application.FunctionalTests.LedgerChecks;
using MyWealthV2.Application.FunctionalTests.LedgerReplays;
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

    private static async Task ShouldWaitForCashAsync(Guid order)
    {
        var fill = (await OrderHttp.OrderAsync(order)).Fills.ShouldHaveSingleItem();
        (fill.Status, fill.HoldReason).ShouldBe((OrderFillStatus.Pending, FillHoldReason.InsufficientCash));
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

    /// <summary>Fund-dealing R25: a settlement that is stored while a buy order is live leaves the order its cash, and awaits its
    /// own. So the fill of that order is posted.</summary>
    [Test]
    public async Task TheBuyThatWasLiveWhenTheRedemptionWasDealt_IsPosted()
    {
        var world = await DealingWorld.CreateAsync();
        var account = world.Units.CashAccountId;
        var instrument = await InstrumentAsync(world.Admin);
        await SpendDownToAsync(world.Admin, account, 40_000m);
        var buy = await OrderHttp.PlaceAsync(world.Admin, account, instrument, "Buy", 300m);
        await BrokerHttp.SendAsync();
        await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.Units, 30_000m, Day(1));
        await world.Units.RunAsync(1);
        (await DealingSettlementDb.OfAsync(world.FundId)).ShouldHaveSingleItem().Status.ShouldBe(DealingSettlementStatus.AwaitingCash);

        BrokerHttp.Feed.AddFill(buy, 300m, 100m);
        await BrokerHttp.RunReportsAsync();

        await ShouldBePostedAsync(buy, -30_000m);
        (await FundAccountHttp.CashAsync(world.Admin, account)).ShouldBe(10_000m);
    }

    /// <summary>Fund-tax R28: the tax of a quarter is applied while a buy order is live.</summary>
    [Test]
    public async Task TheBuyThatWasLiveWhenTheTaxWasApplied_IsPosted()
    {
        var world = await FundTaxWorld.WorkedOutAsync();
        await world.RiseAsync();
        var instrument = await InstrumentAsync(world.Admin);
        // The 200,000.00 that is being paid, the 1,050.00 that the order reserves, and 50.00.
        await SpendDownToAsync(world.Admin, world.CashAccountId, 201_100m);
        var buy = await OrderHttp.PlaceAsync(world.Admin, world.CashAccountId, instrument, "Buy", 10m);
        await BrokerHttp.SendAsync();
        await world.RunAsync(FundTaxWorld.Monday);

        BrokerHttp.Feed.AddFill(buy, 10m, 100m);
        await BrokerHttp.RunReportsAsync();

        await ShouldBePostedAsync(buy, -1_000m);
        (await FundAccountHttp.CashAsync(world.Admin, world.CashAccountId)).ShouldBe(200_100m);
    }

    /// <summary>Trade-settlement R30: the broker takes back a sale whose money the fund still waits for.</summary>
    [Test]
    public async Task ABrokenSaleOfAFundThatOwesARedemption_IsReversed()
    {
        var (world, account, instrument, _) = await OwingAsync();
        var (sale, fill) = await FillAsync(world.Admin, account, instrument, "Sell", 150m);
        await ShouldBePostedAsync(sale, 15_000m);

        BrokerHttp.Feed.AddBroken(sale, fill);
        await BrokerHttp.RunReportsAsync();

        var broken = (await OrderHttp.OrderAsync(sale)).Fills.ShouldHaveSingleItem();
        (broken.Status, broken.BreakOutcome, broken.BreakHoldReason).ShouldBe((OrderFillStatus.Broken, FillBreakOutcome.Reversed, null));
        (await FundAccountHttp.CashAsync(world.Admin, account)).ShouldBe(1_500m);
        (await LedgerReplayHttp.HoldingAsync(account, instrument)).ShouldBe((300m, 30_000m));
    }

    /// <summary>A payment that is at the bank is booked whatever the cash is then, so a fill beyond the limit of its order does not
    /// take its money.</summary>
    [Test]
    public async Task ABuyBeyondItsLimit_MustLeaveTheMoneyThatIsBeingPaid()
    {
        var world = await DealingWorld.CreateAsync();
        var account = world.Units.CashAccountId;
        var instrument = await InstrumentAsync(world.Admin);
        await SpendDownToAsync(world.Admin, account, 40_000m);
        await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.Units, 30_000m, Day(1));
        await world.Units.RunAsync(1);
        (await DealingSettlementDb.OfAsync(world.FundId)).ShouldHaveSingleItem().Status.ShouldBe(DealingSettlementStatus.AwaitingPayment);

        // 40,000.00 less 10,800.00 is less than the 30,000.00 that is being paid.
        var (buy, _) = await FillAsync(world.Admin, account, instrument, "Buy", 90m, 120m);

        await ShouldWaitForCashAsync(buy);
        (await FundAccountHttp.CashAsync(world.Admin, account)).ShouldBe(40_000m);
    }

    /// <summary>Fund-dealing R9: on an account of a Customer, the cash of an application that waits stays.</summary>
    [Test]
    public async Task ABuyOfACustomerBeyondItsLimit_MustLeaveTheCashOfAnApplication()
    {
        var world = await DealingWorld.CreateAsync();
        var instrument = await InstrumentAsync(world.Admin);
        await DealingDb.ApplyAsync(world.FundId, world.CashId, 1_000m, Day(1));

        // 5,000.00 less 4,200.00 is less than the 1,000.00 of the application.
        var (buy, _) = await FillAsync(world.Admin, world.CashId, instrument, "Buy", 30m, 140m);

        await ShouldWaitForCashAsync(buy);
    }
}
