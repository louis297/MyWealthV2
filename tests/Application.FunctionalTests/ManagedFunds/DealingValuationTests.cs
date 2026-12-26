using System.Net;
using MyWealthV2.Application.BankFeed;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUnitWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund dealing R32 and R33 (docs/features/fund-dealing.md): the net asset value counts what was dealt and is not paid
/// yet, and the first price of a fund that has value and no unit waits for a person. The example of §1.1 is replayed with every
/// figure of it.</summary>
[Parallelizable]
public class DealingValuationTests : TestBase
{
    /// <summary>§1.1, with its Monday 02-15 on the Tuesday of the test world, so that the launch is on the day before.</summary>
    [Test]
    public async Task TheExample_IsDealtAndValued_AsItIsPrinted()
    {
        var world = await DealingWorld.CreateAsync(new { priceMoveLimitPercent = 10m }, cash: 10_000m);
        var (morgan, jordan) = (world.CashId, world.HolderId);
        var riley = await world.Units.OpenHolderAsync("Riley");
        await FundAccountHttp.AddCashAsync(riley, 5_000m);
        await world.Units.ChangeAsync(1, 81_600.00m);
        await world.Units.ChangeAsync(2, 3_431.00m);
        await world.Units.ChangeAsync(3, -1_201.38m);
        var a1 = await DealingDb.ApplyAsync(world.FundId, morgan, 10_000m, Day(1));
        var r1 = await DealingDb.RedeemAsync(world.FundId, jordan, RedemptionForm.Units, 12_345.6789m, Day(2));
        var a2 = await DealingDb.ApplyAsync(world.FundId, riley, 5_000m, Day(2));

        // Wed 02-17 13:00: Mon 02-15 is priced and dealt, and the bank pays S1 the same day.
        await world.Units.RunAsync(1);
        await ShouldBeAsync(world, Day(1), 1_081_600.00m, 0m, 1_000_000.0000m, 1.0816m);
        await ShouldBeDealtAsync(a1, 9_245.5621m, 1.0816m, 10_000m);
        var s1 = (await DealingSettlementDb.OfAsync(world.FundId)).ShouldHaveSingleItem();
        (s1.Direction, s1.Amount).ShouldBe((DealingDirection.Applications, 10_000m));
        await DealingSettlementDb.PayAsync(world, s1);
        await DealingSettlementDb.BookOnAsync(s1, TransactionType.TransferIn, Day(3));

        // Thu 02-18 13:00: Tue 02-16.
        await world.Units.RunAsync(2);
        await ShouldBeAsync(world, Day(2), 1_095_031.00m, 0m, 1_009_245.5621m, 1.0850m);
        (await LinesAsync(world, Day(2))).ShouldBe([
            (FundValuationLineKind.Account, null, 1_085_031.00m), (FundValuationLineKind.ApplicationsReceivable, s1.Id, 10_000m)]);
        await ShouldBeDealtAsync(r1, 12_345.6789m, 1.0850m, 13_395.06m);
        await ShouldBeDealtAsync(a2, 4_608.2949m, 1.0850m, 5_000m);
        var settlements = await DealingSettlementDb.OfAsync(world.FundId);
        settlements.Select(row => (row.PricingDay, row.Direction, row.Amount, row.Status)).ShouldBe([
            (Day(1), DealingDirection.Applications, 10_000m, DealingSettlementStatus.Completed),
            (Day(2), DealingDirection.Applications, 5_000m, DealingSettlementStatus.AwaitingPayment),
            (Day(2), DealingDirection.Redemptions, 13_395.06m, DealingSettlementStatus.AwaitingPayment)]);

        // Fri 02-19 13:00: Wed 02-17. S1 is in the cash of the account now; S2 and S3 were paid after the day.
        var amount = await DealingDb.RedeemAsync(world.FundId, jordan, RedemptionForm.Amount, 5_000m, Day(3));
        await world.Units.RunAsync(3);
        await ShouldBeAsync(world, Day(3), 1_098_829.62m, 13_395.06m, 1_001_508.1781m, 1.0838m);
        (await LinesAsync(world, Day(3))).ShouldBe([
            (FundValuationLineKind.Account, null, 1_093_829.62m),
            (FundValuationLineKind.ApplicationsReceivable, settlements[1].Id, 5_000m),
            (FundValuationLineKind.RedemptionsPayable, settlements[2].Id, 13_395.06m)]);
        await ShouldBeDealtAsync(amount, 4_613.3974m, 1.0838m, 5_000m);

        await DealingSettlementDb.PayAsync(world, settlements[1]);
        await DealingSettlementDb.PayAsync(world, settlements[2]);
        (await DealingSettlementDb.OfAsync(world.FundId)).Take(3).ShouldAllBe(row => row.Status == DealingSettlementStatus.Completed);
    }

    private static async Task ShouldBeAsync(DealingWorld world, DateOnly day, decimal assets, decimal liabilities, decimal units, decimal price)
    {
        var valuation = (await FundValuationDb.StoredAsync(world.FundId)).Single(row => row.Date == day);
        (valuation.Assets, valuation.Liabilities, valuation.NetAssetValue, valuation.Complete)
            .ShouldBe((assets, liabilities, assets - liabilities, true));
        var priced = (await FundUnitDb.PricesAsync(world.FundId)).Single(row => row.Date == day);
        (priced.Status, priced.UnitsOnIssue, priced.Price, priced.HoldReasons)
            .ShouldBe((UnitPriceStatus.Published, units, price, UnitPriceHoldReasons.None));
    }

    private static async Task ShouldBeDealtAsync(Guid id, decimal units, decimal price, decimal amount)
    {
        var dealt = await DealingHttp.FindAsync(id);
        (dealt.Status, dealt.Units, dealt.Price, dealt.Amount).ShouldBe((DealingInstructionStatus.Dealt, units, price, amount));
    }

    private static async Task<List<(FundValuationLineKind Kind, int? Settlement, decimal Value)>> LinesAsync(DealingWorld world, DateOnly day) =>
        (await FundValuationDb.StoredAsync(world.FundId)).Single(row => row.Date == day).Lines
        .OrderBy(line => line.Kind).Select(line => (line.Kind, line.DealingSettlementId, line.Value!.Value)).ToList();

    /// <summary>R32: the money is owed whatever the status of its settlement is.</summary>
    [Test]
    public async Task ASettlementThatFailed_IsCountedToo()
    {
        var world = await DealingWorld.CreateAsync();
        await DealingDb.ApplyAsync(world.FundId, world.CashId, 1_000m, Day(1));
        await world.Units.RunAsync(1);
        BankFeedHttp.Payments.Answer(BankPaymentResult.Rejected(PaymentRejectReason.Refused));
        await BankFeedHttp.SendAsync();
        (await DealingSettlementDb.OfAsync(world.FundId)).Single().Status.ShouldBe(DealingSettlementStatus.PaymentFailed);

        await world.Units.RunAsync(2);

        (await LinesAsync(world, Day(2)))[^1].ShouldBe((FundValuationLineKind.ApplicationsReceivable, (await DealingSettlementDb.OfAsync(world.FundId)).Single().Id, 1_000m));
    }

    /// <summary>R29, R32: a payment that came back on a later day was out of the cash until then, so the days between have no
    /// line, and the fund owes the money again from the day it came back.</summary>
    [Test]
    public async Task APaymentThatCameBack_IsOwedAgain_FromTheDayItIsBackInTheCash()
    {
        var world = await DealingWorld.CreateAsync();
        await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.Units, 1_000m, Day(1));
        await world.Units.RunAsync(1);
        var settlement = (await DealingSettlementDb.OfAsync(world.FundId)).ShouldHaveSingleItem();
        await DealingSettlementDb.PayAsync(world, settlement, received: false, returned: true);
        await DealingSettlementDb.BookOnAsync(settlement, TransactionType.TransferOut, Day(2));
        await DealingSettlementDb.BookOnAsync(settlement, TransactionType.Reversal, Day(3));

        await world.Units.RunAsync(3);

        (await LinesAsync(world, Day(2))).ShouldBe([(FundValuationLineKind.Account, null, 999_000m)]);
        (await LinesAsync(world, Day(3))).ShouldBe([
            (FundValuationLineKind.Account, null, 1_000_000m), (FundValuationLineKind.RedemptionsPayable, settlement.Id, 1_000m)]);
    }

    /// <summary>R45: the fields of a line, and the liability after the assets.</summary>
    [Test]
    public async Task TheItemOfADay_NamesTheSettlementOfALine()
    {
        var world = await DealingWorld.CreateAsync();
        await DealingDb.ApplyAsync(world.FundId, world.CashId, 1_000m, Day(1));
        await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.Units, 2_000m, Day(1));
        await world.Units.RunAsync(2);
        var settlements = await DealingSettlementDb.OfAsync(world.FundId);

        var item = await FundHttp.JsonAsync(
            await TenantHttp.Send(HttpMethod.Get, $"{FundHttp.Path}/{world.FundId}/valuations/{Day(2):yyyy-MM-dd}", world.Admin), HttpStatusCode.OK);

        var lines = item.GetProperty("lines").EnumerateArray().ToList();
        lines.Select(line => (FundHttp.Text(line, "kind"), FundHttp.Text(line, "side"))).ShouldBe([
            ("Account", "Asset"), ("ApplicationsReceivable", "Asset"), ("RedemptionsPayable", "Liability")]);
        lines[0].TryGetProperty("dealingSettlementId", out _).ShouldBeFalse();
        lines[2].EnumerateObject().Select(field => field.Name).ShouldBe([
            "kind", "side", "accountId", "accountName", "dealingSettlementId", "pricingDay", "direction", "currency", "amount", "status", "fx", "value"]);
        (FundHttp.Text(lines[2], "accountId"), FundHttp.Text(lines[2], "dealingSettlementId"), FundHttp.Text(lines[2], "pricingDay"),
                FundHttp.Text(lines[2], "direction"), lines[2].GetProperty("value").GetDecimal(), FundHttp.Text(lines[2], "status"))
            .ShouldBe((world.Units.CashAccountId.ToString(), settlements[1].PublicId.ToString(), Day(1).ToString("yyyy-MM-dd"),
                "Redemptions", 2_000m, "Counted"));
    }

    /// <summary>R33: released at the launch price by a person who saw the figure, and dealt by the next run.</summary>
    [Test]
    public async Task AFundWithValueAndNoUnit_IsHeld_WhenAnApplicationWaitsForTheDay()
    {
        var units = await FundUnitWorld.CreateAsync();
        var account = await units.OpenHolderAsync();
        await FundAccountHttp.AddCashAsync(account, 1_000m);
        var application = await DealingDb.ApplyAsync(units.FundId, account, 1_000m, Monday);

        (await units.RunAsync(0)).UnitPricesHeld.ShouldBe(1);

        var held = (await FundUnitDb.PricesAsync(units.FundId)).ShouldHaveSingleItem();
        (held.Status, held.Basis, held.HoldReasons).ShouldBe((UnitPriceStatus.Held, UnitPriceBasis.Launch, UnitPriceHoldReasons.ValueWithoutUnits));
        held.Allowed.ShouldBe([UnitPriceWayOut.Release, UnitPriceWayOut.PassOver]);
        (await FundUnitHttp.DecideAsync(units.Admin, units.FundId, Monday, "release", new { reason = "The seed money of the firm." }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await units.RunAsync(0)).InstructionsDealt.ShouldBe(1);
        (await DealingHttp.FindAsync(application)).Price.ShouldBe(1m);
    }

    /// <summary>R33: nothing to share out, and nobody who comes in on the day.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task WithNoValue_OrNoApplicationForTheDay_TheLaunchPriceIsPublished(bool hasValue)
    {
        var units = await FundUnitWorld.CreateAsync();
        var account = await units.OpenHolderAsync();
        if (!hasValue)
        {
            await units.ChangeAsync(0, -1_000_000m);
        }

        await DealingDb.ApplyAsync(units.FundId, account, 1_000m, hasValue ? Day(1) : Monday);

        await units.RunAsync(0);

        (await FundUnitDb.PricesAsync(units.FundId)).ShouldHaveSingleItem().Status.ShouldBe(UnitPriceStatus.Published);
    }
}
