using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUnitWorld;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorHttp;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund pricing errors R34 (docs/features/fund-pricing-errors.md): from the day after an error is applied the net asset
/// value counts what the firm owes the fund and what the fund owes former unit holders, whether the money has moved or
/// not.</summary>
[Parallelizable]
public class PricingErrorValuationTests : TestBase
{
    private static async Task<FundValuation> StoredAsync(Guid fundId, DateOnly day) =>
        (await FundValuationDb.StoredAsync(fundId)).Single(row => row.Date == day);

    private static List<(FundValuationLineKind Kind, decimal Amount)> Compensations(FundValuation valuation) =>
        valuation.Lines
            .Where(line => line.Kind is FundValuationLineKind.CompensationReceivable or FundValuationLineKind.CompensationPayable)
            .OrderBy(line => line.Side).Select(line => (line.Kind, line.Amount)).ToList();

    [Test]
    public async Task TheExample_CountsBothDebts_FromTheDayAfterTheErrorIsApplied()
    {
        var world = await PricingErrorWorld.CreateAsync();
        await world.RunAsync(June(20));
        var id = await RecordAsync(world.Admin, world.FundId, ExampleBody());
        await DecideAsync(world.Fund, id);

        await world.RunAsync(June(22));

        var applied = await StoredAsync(world.FundId, June(21));
        Compensations(applied).ShouldBeEmpty();
        var next = await StoredAsync(world.FundId, June(22));
        Compensations(next).ShouldBe([(FundValuationLineKind.CompensationReceivable, 239.30m), (FundValuationLineKind.CompensationPayable, 14.65m)]);
        (next.Assets, next.Complete).ShouldBe((applied.Assets + 239.30m, true));

        var error = await PricingErrorDb.FindAsync(id);
        var settlement = (await DealingSettlementDb.OfAsync(world.FundId)).Single(row => row.Direction == DealingDirection.Compensation);
        var lines = (await ReadAsync(world.Admin, $"{FundHttp.Path}/{world.FundId}/valuations/2021-06-22")).GetProperty("lines").EnumerateArray().ToList();
        var receivable = lines.Single(line => FundHttp.Text(line, "kind") == "CompensationReceivable");
        (FundHttp.Text(receivable, "side"), receivable.GetProperty("accountId").GetGuid(), receivable.GetProperty("pricingErrorId").GetGuid())
            .ShouldBe(("Asset", world.CashAccountId, error.PublicId));
        (Number(receivable, "amount"), Number(receivable, "value"), FundHttp.Text(receivable, "status"), receivable.TryGetProperty("dealingSettlementId", out _))
            .ShouldBe((239.30m, 239.30m, "Counted", false));
        var payable = lines.Single(line => FundHttp.Text(line, "kind") == "CompensationPayable");
        (FundHttp.Text(payable, "side"), payable.GetProperty("accountId").GetGuid(), payable.GetProperty("dealingSettlementId").GetGuid())
            .ShouldBe(("Liability", world.CashAccountId, settlement.PublicId));
        (FundHttp.Text(payable, "pricingDay"), FundHttp.Text(payable, "direction"), Number(payable, "value"), payable.TryGetProperty("pricingErrorId", out _))
            .ShouldBe(("2021-06-21", "Compensation", 14.65m, false));

        // R6: the check of the day takes both as they are stored.
        var check = await CheckAsync(world.Admin, world.FundId, June(22));
        Number(check, "checkedPrice").ShouldBe(Number(check, "publishedPrice"));
    }

    /// <summary>The debt of the firm ends on the day its money is booked, and the net asset value does not move by it.</summary>
    [Test]
    public async Task TheFirmsDebt_CountsUntilItsMoneyIsBooked()
    {
        var (world, id) = await FormerHolderWorld.CreateAsync();
        await world.Units.RunAsync(5);
        var (_, fundBank) = await DealingSettlementDb.BanksAsync(world.Fund);
        BankFeedHttp.Feed.AddReceipt(fundBank.AccountNumber, 20m, "NZD", (await PricingErrorDb.FindAsync(id)).FirmPaymentReference);
        await BankFeedHttp.RunAsync();
        await PricingErrorDb.BookPaymentOnAsync(id, Day(7));

        await world.Units.RunAsync(8);

        var days = new List<FundValuation>();
        foreach (var day in new[] { 4, 5, 6, 7, 8 })
        {
            days.Add(await StoredAsync(world.FundId, Day(day)));
        }

        var (receivable, payable) = ((FundValuationLineKind.CompensationReceivable, 20m), (FundValuationLineKind.CompensationPayable, 10m));
        days.Select(Compensations).ShouldBe([[], [receivable, payable], [receivable, payable], [payable], [payable]]);
        days.Skip(1).Select(day => (day.Assets, day.Liabilities)).Distinct().ShouldBe([(days[0].Assets + 20m, days[0].Liabilities + 10m)]);
    }
}
