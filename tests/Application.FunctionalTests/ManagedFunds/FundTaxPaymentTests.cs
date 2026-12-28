using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundTaxWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund tax R27 and R28 (docs/features/fund-tax.md): what the fund owes Inland Revenue after a quarter is applied.</summary>
[Parallelizable]
public class FundTaxPaymentTests : TestBase
{
    private static async Task<FundTaxQuarter> QuarterAsync(FundTaxWorld world) => (await world.QuartersAsync())[0];

    private static async Task<decimal> ReservedAsync(FundTaxWorld world) =>
        (await FundAccountHttp.ItemAsync(world.Admin, world.CashAccountId)).GetProperty("reservedCash").GetDecimal();

    /// <summary>R27: from the day after the tax is applied, the fund owes it, so the price does not move.</summary>
    [Test]
    public async Task TheTax_IsALiabilityOfTheFund_FromTheDayAfter()
    {
        var world = await FundTaxWorld.AppliedAsync();
        await world.RunAsync(Monday.AddDays(2));

        var stored = await FundValuationDb.StoredAsync(world.FundId);
        stored.Single(row => row.Date == Monday).Lines.ShouldNotContain(line => line.Kind == FundValuationLineKind.TaxPayable);
        foreach (var day in new[] { Monday.AddDays(1), Monday.AddDays(2) })
        {
            var line = stored.Single(row => row.Date == day).Lines.Where(row => row.Kind == FundValuationLineKind.TaxPayable).ShouldHaveSingleItem();
            (line.Amount, line.Value, line.Status, line.Currency.Trim()).ShouldBe((120.53m, 120.53m, FundValuationLineStatus.Counted, "NZD"));
            line.FundTaxQuarterId.ShouldBe((await QuarterAsync(world)).Id);
        }

        var prices = (await FundUnitDb.PricesAsync(world.FundId)).Where(row => row.Date > Monday).ToList();
        prices.Select(row => (row.UnitsOnIssue, row.Price)).ShouldBe([(799_884.3281m, 1.0420m), (799_884.3281m, 1.0420m)]);

        // R42: the last of the liabilities, and it names its quarter.
        var item = await FundChargeHttp.GetAsync(world.Admin, $"{FundHttp.Path}/{world.FundId}/valuations/{Monday.AddDays(1):yyyy-MM-dd}");
        var last = item.GetProperty("lines").EnumerateArray().Last();
        (FundHttp.Text(last, "kind"), last.GetProperty("fundTaxQuarterId").GetGuid(), last.GetProperty("taxYear").GetInt32(), last.GetProperty("quarter").GetInt32())
            .ShouldBe(("TaxPayable", (await QuarterAsync(world)).PublicId, 2022, 3));
    }

    /// <summary>R28: what the fund owes is not there for an order or for a fund charge.</summary>
    [Test]
    public async Task TheTax_IsReservedCash_FromTheMomentItIsApplied()
    {
        var world = await FundTaxWorld.WorkedOutAsync();
        await world.RiseAsync();
        var before = await ReservedAsync(world);

        await world.RunAsync(Monday);

        var item = await FundAccountHttp.ItemAsync(world.Admin, world.CashAccountId);
        (FundTaxHttp.Number(item, "reservedCash"), FundTaxHttp.Number(item, "availableCash"))
            .ShouldBe((before + 120.53m, FundTaxHttp.Number(item, "cashBalance") - before - 120.53m));
    }

    /// <summary>R27, R28: a quarter of credits is owed to the fund and reserves nothing.</summary>
    [Test]
    public async Task ARefund_IsAnAsset_AndReservesNothing()
    {
        var world = await FundTaxWorld.WorkedOutAsync();
        var before = await ReservedAsync(world);
        await DealingDb.RedeemAsync(world.FundId, world.A.AccountId, RedemptionForm.All, null, Monday);
        await world.RiseAsync();
        await world.RunAsync(Monday.AddDays(1));
        var quarter = await QuarterAsync(world);
        (quarter.TaxPayable, quarter.PaymentStatus).ShouldBe((-51.87m, FundTaxPaymentStatus.Due));
        var line = (await FundValuationDb.StoredAsync(world.FundId))[^1].Lines
            .Where(row => row.Kind == FundValuationLineKind.TaxReceivable).ShouldHaveSingleItem();
        (line.Amount, line.Side).ShouldBe((51.87m, FundValuationLineSide.Asset));

        // Only the redemption of A, 400,000 units at 1.0420, is reserved with what was before it (fund-dealing R25).
        (await ReservedAsync(world)).ShouldBe(before + 416_800m);
    }
}
