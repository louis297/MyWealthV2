using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.TaxYears;
using MyWealthV2.Application.FunctionalTests.Transactions;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Performance;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Performance.PerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.Performance;

/// <summary>
/// Account-performance R6–R11: what <c>AccountFlows</c> makes of the legs that each flow writes. The ledger is booked on
/// External accounts, whose <c>bookedAt</c> a person chooses, unless a flow is Custodial only (an adjustment); the read
/// does not look at the custody mode.
/// </summary>
[Parallelizable]
public class AccountFlowsTests : TestBase
{
    private static DateOnly Apr(int day) => new(2026, 4, day);

    private sealed record World(string Token, Guid CustomerId, Guid AccountId, Guid Aaa, Guid Bbb);

    /// <summary>A TenantAdmin with an External NZD brokerage, <c>AAA</c> quoted in NZD and <c>BBB</c> in USD, no price.</summary>
    private static async Task<World> WorldAsync()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var accountId = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "Held elsewhere", "Brokerage", "NZD");
        var aaa = await CustodialHttp.CreateInstrumentAsync(token, "AAA", "NZD", price: null);
        var bbb = await CustodialHttp.CreateInstrumentAsync(token, "BBB", "USD", price: null);
        return new World(token, customer.PublicId, accountId, aaa, bbb);
    }

    private static IEnumerable<(DateOnly, LegEffect, decimal?, TransactionType)> Shape(IEnumerable<ReturnFlow> flows) =>
        flows.Select(flow => (flow.Date, flow.Effect, flow.Amount, flow.Type));

    [Test]
    public async Task CashFromOutside_IsAFlowAtItsAmount_AndAReversalCountsAsBooked_OnItsOwnDay()
    {
        var world = await WorldAsync();
        await PostAsync(world.Token, Cash(world.AccountId, "Opening", 5_000.00m, Iso(Apr(1), 9)));
        var deposit = await PostAsync(world.Token, Cash(world.AccountId, "TransferIn", 1_000.00m, Iso(Apr(2), 9)));
        await PostAsync(world.Token, Cash(world.AccountId, "TransferOut", -400.00m, Iso(Apr(3), 9)));
        var recall = await CustodialHttp.ReadIdAsync(await CustodialHttp.ReverseAsync(world.Token, deposit));
        await SetBookedAtAsync(recall, At(Apr(4), 9));
        await PostAsync(world.Token, Cash(world.AccountId, "CloseOut", -4_600.00m, Iso(Apr(5), 9)));

        var flows = await FlowsAsync(world.AccountId, Apr(1), Apr(5));

        Shape(flows).ShouldBe(
        [
            (Apr(1), LegEffect.Flow, 5_000.00m, TransactionType.Opening),
            (Apr(2), LegEffect.Flow, 1_000.00m, TransactionType.TransferIn),
            (Apr(3), LegEffect.Flow, -400.00m, TransactionType.TransferOut),
            (Apr(4), LegEffect.Flow, -1_000.00m, TransactionType.Reversal),
            (Apr(5), LegEffect.Flow, -4_600.00m, TransactionType.CloseOut)
        ]);
        flows.Select(flow => flow.TransactionId).ShouldContain(recall);
        flows.ShouldAllBe(flow => flow.InstrumentId == null && flow.Quantity == null && flow.ValuedFrom == null);
    }

    [Test]
    public async Task AnInternalTransferAndAnFxConversion_AreAFlowOnEachAccount_AtItsOwnLeg()
    {
        var world = await WorldAsync();
        var other = await AccountHttp.OpenAccountAsync(world.Token, world.CustomerId, "Savings", "Bank", "NZD");
        var usd = await AccountHttp.OpenAccountAsync(world.Token, world.CustomerId, "Dollars", "Bank", "USD");
        await PostAsync(world.Token, Cash(world.AccountId, "Opening", 5_000.00m, Iso(Apr(1), 9)));
        var transfer = InternalTransferTests.Body(world.AccountId, other, 300.00m);
        transfer["bookedAt"] = Iso(Apr(2), 9);
        (await InternalTransferTests.PostAsync(world.Token, transfer)).StatusCode.ShouldBe(HttpStatusCode.Created);
        var conversion = FxConversionTests.ExternalBody(world.AccountId, usd, 845.74m, 500.00m);
        conversion["bookedAt"] = Iso(Apr(3), 9);
        (await FxConversionTests.PostAsync(world.Token, conversion)).StatusCode.ShouldBe(HttpStatusCode.Created);

        Shape(await FlowsAsync(world.AccountId, Apr(1), Apr(5))).ShouldBe(
        [
            (Apr(1), LegEffect.Flow, 5_000.00m, TransactionType.Opening),
            (Apr(2), LegEffect.Flow, -300.00m, TransactionType.InternalTransfer),
            (Apr(3), LegEffect.Flow, -845.74m, TransactionType.FxConversion)
        ]);
        Shape(await FlowsAsync(other, Apr(1), Apr(5))).ShouldBe([(Apr(2), LegEffect.Flow, 300.00m, TransactionType.InternalTransfer)]);
        Shape(await FlowsAsync(usd, Apr(1), Apr(5))).ShouldBe([(Apr(3), LegEffect.Flow, 500.00m, TransactionType.FxConversion)]);
    }

    [Test]
    public async Task ATradeFee_IsATradeFee_AndTheTradeAndASplitAreNothing()
    {
        var world = await WorldAsync();
        await PostAsync(world.Token, Cash(world.AccountId, "Opening", 5_000.00m, Iso(Apr(1), 9)));
        await PostAsync(world.Token, Trade(world.AccountId, "Buy", world.Aaa, 100m, 2.50m, Iso(Apr(2), 9), fee: 15.00m));
        await PostAsync(world.Token, Split(world.AccountId, world.Aaa, 200m, Iso(Apr(3), 9)));

        Shape(await FlowsAsync(world.AccountId, Apr(1), Apr(5))).ShouldBe(
        [
            (Apr(1), LegEffect.Flow, 5_000.00m, TransactionType.Opening),
            (Apr(2), LegEffect.TradeFee, -15.00m, TransactionType.Buy)
        ]);
    }

    [Test]
    public async Task IncomeIsIncome_ResidentTaxIsMoneyOut_AndForeignTaxIsACost()
    {
        var world = await WorldAsync();
        await PostAsync(world.Token, Opening(world.AccountId, Iso(Apr(1), 9), (world.Aaa, 280m, 700.00m)));
        var dividend = await TaxYearHttp.PostDividendAsync(world.AccountId, world.Aaa, 140m, 0.50m, At(Apr(2), 2));
        var reinvested = await TaxYearHttp.PostDividendAsync(world.AccountId, world.Aaa, 140m, 0.25m, At(Apr(3), 2), 28.00m, 0.8m);
        var interest = await TaxYearHttp.PostInterestAsync(world.AccountId, 50.00m, 33m, Apr(1), Apr(3), At(Apr(4), 2));

        var flows = (await FlowsAsync(world.AccountId, Apr(2), Apr(5))).ToList();

        // Each cash leg of each posting, by role and tax kind, is the row of R7 at its own amount; a reinvestment leg and
        // the security leg of a dividend are nothing.
        foreach (var id in new[] { dividend, reinvested, interest })
        {
            var expected = (await CashLegsAsync(id))
                .Where(leg => leg.Role != CashLegRole.Reinvestment)
                .Select(leg => (leg.Role, leg.TaxKind) switch
                {
                    (CashLegRole.Principal, _) => (LegEffect.Income, leg.Amount),
                    (CashLegRole.Tax, TaxKind.ForeignWithholding) => (LegEffect.ForeignTax, leg.Amount),
                    _ => (LegEffect.WithholdingTax, leg.Amount)
                })
                .OrderBy(row => row.Item1).ToList();
            flows.Where(flow => flow.TransactionId == id).Select(flow => (flow.Effect, flow.Amount!.Value)).OrderBy(row => row.Effect)
                .ShouldBe(expected);
        }

        flows.Where(flow => flow.TransactionId == dividend).Select(flow => flow.Effect).Order()
            .ShouldBe([LegEffect.WithholdingTax, LegEffect.Income, LegEffect.ForeignTax]);
        flows.Where(flow => flow.TransactionId == interest).Select(flow => (flow.Effect, flow.Amount)).ShouldBe(
            [(LegEffect.Income, 50.00m), (LegEffect.WithholdingTax, -16.50m)], ignoreOrder: true);
        flows.Count(flow => flow.TransactionId == reinvested).ShouldBe(3);
    }

    [Test]
    public async Task AnAdvisoryFeeCollection_IsAnAdvisoryFee()
    {
        var world = await WorldAsync();
        var fee = await PostAdvisoryFeeAsync(world.AccountId, 66.20m, At(new DateOnly(2026, 5, 2), 3));

        var flows = await FlowsAsync(world.AccountId, new DateOnly(2026, 5, 1), new DateOnly(2026, 5, 5));

        flows.Select(flow => (flow.Date, flow.Effect, flow.Amount, flow.Type, flow.TransactionId))
            .ShouldBe([(new DateOnly(2026, 5, 2), LegEffect.AdvisoryFee, -66.20m, TransactionType.Fee, fee)]);
    }

    [Test]
    public async Task AnInKindTransferIn_IsValuedFromItsShareOfTheStoredLine_NeverFromItsCost()
    {
        var world = await WorldAsync();
        await PostAsync(world.Token, Opening(world.AccountId, Iso(Apr(1), 9), (world.Bbb, 50m, 4_000.00m)));
        var stockIn = await PostAsync(world.Token, TaxYearHttp.Security(world.AccountId, "StockIn", world.Bbb, 100m, Iso(Apr(10), 9), 9_000.00m));
        await StoreAsync(world.AccountId,
        [
            new Day(Apr(1), 12_500.00m, true, new Line(world.Bbb, 50m, 12_500.00m)),
            new Day(Apr(10), 38_250.00m, true, new Line(world.Bbb, 150m, 38_250.00m))
        ]);

        var flows = await FlowsAsync(world.AccountId, Apr(1), Apr(10));

        flows.Select(flow => (flow.Date, flow.Effect, flow.Amount, flow.Type, flow.InstrumentId, flow.Quantity, flow.ValuedFrom)).ShouldBe(
        [
            (Apr(1), LegEffect.Flow, 12_500.00m, TransactionType.OpeningHoldings, world.Bbb, 50m, ReturnFlowSource.StoredValuation),
            (Apr(10), LegEffect.Flow, 25_500.00m, TransactionType.StockIn, world.Bbb, 100m, ReturnFlowSource.StoredValuation)
        ]);
        flows[1].TransactionId.ShouldBe(stockIn);
    }

    [Test]
    public async Task ATransferOutOfTheWholeHolding_IsValuedAtThePriceOfTheDay()
    {
        var world = await WorldAsync();
        await PostAsync(world.Token, Opening(world.AccountId, Iso(Apr(1), 9), (world.Bbb, 150m, 12_000.00m)));
        await PostAsync(world.Token, TaxYearHttp.Security(world.AccountId, "StockOut", world.Bbb, 150m, Iso(Apr(14), 9)));
        await AddPriceAsync(world.Bbb, "USD", Apr(13), 150.00m);
        await AddRateAsync("USD", "NZD", Apr(13), 1.7000m);
        await StoreAsync(world.AccountId, [new Day(Apr(14), 0.00m)]);

        var flows = await FlowsAsync(world.AccountId, Apr(14), Apr(14));

        flows.Select(flow => (flow.Effect, flow.Amount, flow.Type, flow.Quantity, flow.ValuedFrom))
            .ShouldBe([(LegEffect.Flow, -38_250.00m, TransactionType.StockOut, -150m, ReturnFlowSource.PriceOfTheDay)]);
    }

    [Test]
    public async Task AStalePriceOrAnUnvaluedLine_LeavesTheFlowWithNoValue()
    {
        var world = await WorldAsync();
        await PostAsync(world.Token, Opening(world.AccountId, Iso(Apr(1), 9), (world.Bbb, 150m, 12_000.00m), (world.Aaa, 10m, 25.00m)));
        await PostAsync(world.Token, TaxYearHttp.Security(world.AccountId, "StockOut", world.Bbb, 150m, Iso(Apr(14), 9)));
        await PostAsync(world.Token, TaxYearHttp.Security(world.AccountId, "StockIn", world.Aaa, 5m, Iso(Apr(14), 10), 12.50m));
        await AddPriceAsync(world.Bbb, "USD", Apr(8), 150.00m);
        await AddRateAsync("USD", "NZD", Apr(13), 1.7000m);
        await StoreAsync(world.AccountId, [new Day(Apr(14), 0.00m, false, new Line(world.Aaa, 15m, null))]);

        var flows = await FlowsAsync(world.AccountId, Apr(14), Apr(14));

        flows.Select(flow => (flow.Effect, flow.Amount, flow.Quantity, flow.ValuedFrom))
            .ShouldBe([(LegEffect.Flow, null, -150m, null), (LegEffect.Flow, null, 5m, null)]);
    }

    [Test]
    public async Task AnAdjustment_IsAFlow_UnlessItIsACorporateAction_AndACostChangeAloneIsNothing()
    {
        var world = await AdjustmentWorld.CreateAsync();
        await world.FundAsync(1_000.00m);
        (await world.AdjustAsync(AdjustmentWorld.Body(world.AccountId, amount: 10.00m))).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await world.AdjustAsync(AdjustmentWorld.Body(world.AccountId, amount: -3.00m, reason: "ReconciliationBreak")))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        (await world.AdjustAsync(AdjustmentWorld.Body(world.AccountId, amount: 1.00m, reason: "Other"))).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await world.AdjustAsync(AdjustmentWorld.Body(world.AccountId, amount: 5.00m, reason: "CorporateAction")))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        (await world.AdjustAsync(AdjustmentWorld.Body(world.AccountId, security: AdjustmentWorld.Holding(world.InstrumentId, 4m, 100.00m))))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        (await world.AdjustAsync(AdjustmentWorld.Body(
                world.AccountId, security: AdjustmentWorld.Holding(world.InstrumentId, 2m, 50.00m), reason: "CorporateAction")))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        (await world.AdjustAsync(AdjustmentWorld.Body(world.AccountId, security: AdjustmentWorld.Holding(world.InstrumentId, 0m, 7.00m))))
            .StatusCode.ShouldBe(HttpStatusCode.Created);

        var flows = await FlowsAsync(world.AccountId, Today, Today);

        flows.Select(flow => (flow.Effect, flow.Amount, flow.Type, flow.Quantity, flow.ValuedFrom)).ShouldBe(
        [
            (LegEffect.Flow, 1_000.00m, TransactionType.TransferIn, null, null),
            (LegEffect.Flow, 10.00m, TransactionType.Adjustment, null, null),
            (LegEffect.Flow, -3.00m, TransactionType.Adjustment, null, null),
            (LegEffect.Flow, 1.00m, TransactionType.Adjustment, null, null),
            (LegEffect.Flow, 100.00m, TransactionType.Adjustment, 4m, ReturnFlowSource.PriceOfTheDay)
        ]);
    }

    [Test]
    public async Task ALegBookedBeforeTheFirstDay_CountsOnIt_OnlyWhenThePeriodStartsThere()
    {
        var world = await WorldAsync();
        await PostAsync(world.Token, Cash(world.AccountId, "TransferIn", 1_000.00m, Iso(new DateOnly(2026, 3, 30), 9)));
        await PostAsync(world.Token, Cash(world.AccountId, "TransferIn", 50.00m, Iso(Apr(6), 0)));

        Shape(await FlowsAsync(world.AccountId, Apr(1), Apr(5), fromFirstDay: true))
            .ShouldBe([(Apr(1), LegEffect.Flow, 1_000.00m, TransactionType.TransferIn)]);
        (await FlowsAsync(world.AccountId, Apr(1), Apr(5))).ShouldBeEmpty();
    }

    private static async Task<List<(CashLegRole Role, decimal Amount, TaxKind? TaxKind)>> CashLegsAsync(Guid transactionId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var rows = await db.TransactionCashLegs.IgnoreQueryFilters().AsNoTracking()
            .Where(leg => db.Transactions.IgnoreQueryFilters().Any(row => row.PublicId == transactionId && row.Id == leg.TransactionId))
            .Select(leg => new { leg.Role, leg.Amount, Kind = (TaxKind?)leg.TaxDetail!.Kind })
            .ToListAsync();
        return rows.Select(row => (row.Role, row.Amount, row.Kind)).ToList();
    }
}
