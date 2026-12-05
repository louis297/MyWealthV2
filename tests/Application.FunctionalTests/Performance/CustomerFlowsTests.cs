using System.Net;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Transactions;
using MyWealthV2.Application.Performance;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Performance;
using MyWealthV2.Domain.Valuations;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Performance.PerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.Performance;

/// <summary>Customer-performance R10–R13: the legs of a Customer through the flows that write them, what each is to
/// the Customer and its value in the reporting currency.</summary>
[Parallelizable]
public class CustomerFlowsTests : TestBase
{
    private static IEnumerable<(Guid, Guid?, string, LegEffect, decimal?, decimal?)> Listed(CustomerPerformanceRead read) =>
        read.Return!.Flows.Select(flow => (flow.TransactionId, flow.AccountId, flow.Type.ToString(), flow.Effect, flow.AccountAmount, flow.Amount));

    private static decimal? FactorOn(CustomerPerformanceRead read, DateOnly day) => read.Return!.Days.Single(item => item.Date == day).Factor;

    [Test]
    public async Task AnInternalTransfer_InOneCurrency_IsInternalOnBothLegs_AndTheDaysFactorIsOne()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var n1 = await OpenAsync(token, customer.PublicId, "NZD");
        var n2 = await OpenAsync(token, customer.PublicId, "NZD", "Savings");
        var t1 = await PostAsync(token, Cash(n1, "TransferIn", 1_000.00m, Iso(Jun(15), 10)));
        var transfer = await TransferAsync(token, n1, n2, 400.00m, At(Jun(16), 10));
        await MakeCustodialAsync(n1, Jun(15));
        await MakeCustodialAsync(n2, Jun(15));
        await StoreAsync(n1, [new Day(Jun(15), 1_000.00m), new Day(Jun(16), 600.00m), new Day(Jun(17), 600.00m)]);
        await StoreAsync(n2, [new Day(Jun(15), 0.00m), new Day(Jun(16), 400.00m), new Day(Jun(17), 400.00m)]);

        var read = await ReadAsync(customer.PublicId);

        Listed(read).ShouldBe(
        [
            (t1, n1, "TransferIn", LegEffect.Flow, 1_000.00m, 1_000.00m),
            (transfer, n1, "InternalTransfer", LegEffect.Internal, -400.00m, -400.00m),
            (transfer, n2, "InternalTransfer", LegEffect.Internal, 400.00m, 400.00m)
        ]);
        FactorOn(read, Jun(16)).ShouldBe(1.0000000000m);
        (read.Return!.Amounts.MoneyIn, read.Return.Amounts.MoneyOut).ShouldBe((1_000.00m, 0.00m));
        read.Return.Days.Single(day => day.Date == Jun(16)).MoneyOut.ShouldBe(0.00m);
    }

    [Test]
    public async Task AnFxConversion_AndItsReversal_AreInternal_AndWhatTheConversionCostIsInTheReturn()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var n1 = await OpenAsync(token, customer.PublicId, "NZD");
        var u1 = await OpenAsync(token, customer.PublicId, "USD", "Dollars");
        var t1 = await PostAsync(token, Cash(n1, "TransferIn", 17_000.00m, Iso(Jun(15), 10)));
        var conversion = await ConvertAsync(token, n1, u1, 1_000.00m, 580.00m, At(Jun(16), 10));
        var reversal = await ReverseAsync(token, conversion, At(Jun(17), 10));
        await MakeCustodialAsync(n1, Jun(15));
        await MakeCustodialAsync(u1, Jun(15));
        await AddRatesAsync(Jun(15), Jun(17), 1.7200m);
        await StoreAsync(n1, [new Day(Jun(15), 17_000.00m), new Day(Jun(16), 16_000.00m), new Day(Jun(17), 17_000.00m)]);
        await StoreAsync(u1, [new Day(Jun(15), 0.00m), new Day(Jun(16), 580.00m), new Day(Jun(17), 0.00m)]);

        var read = await ReadAsync(customer.PublicId);

        Listed(read).ShouldBe(
        [
            (t1, n1, "TransferIn", LegEffect.Flow, 17_000.00m, 17_000.00m),
            (conversion, n1, "FxConversion", LegEffect.Internal, -1_000.00m, -1_000.00m),
            (conversion, u1, "FxConversion", LegEffect.Internal, 580.00m, 997.60m),
            (reversal, n1, "Reversal", LegEffect.Internal, 1_000.00m, 1_000.00m),
            (reversal, u1, "Reversal", LegEffect.Internal, -580.00m, -997.60m)
        ], ignoreOrder: true);
        read.Return!.Flows.Select(flow => flow.Currency).Distinct().ShouldBe(["NZD", "USD"], ignoreOrder: true);
        // 1,000.00 NZD left and 580.00 USD worth 997.60 arrived: the day lost 2.40.
        read.Days.Single(day => day.Date == Jun(16)).Total.ShouldBe(16_997.60m);
        FactorOn(read, Jun(16)).ShouldBe(decimal.Round(16_997.60m / 17_000.00m, 10, MidpointRounding.AwayFromZero));
        (read.Return.TimeWeighted.Status, read.Return.Amounts.MoneyIn, read.Return.Amounts.MoneyOut).ShouldBe((ReturnStatus.Ok, 17_000.00m, 0.00m));
    }

    [Test]
    public async Task ADepositIntoAnAccountInAnotherCurrency_IsFoldedAtTheRowOfItsDay()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var u1 = await OpenAsync(token, customer.PublicId, "USD");
        var first = await PostAsync(token, Cash(u1, "TransferIn", 1_000.00m, Iso(Jun(15), 10)));
        var second = await PostAsync(token, Cash(u1, "TransferIn", 2_000.00m, Iso(Jun(16), 10)));
        await MakeCustodialAsync(u1, Jun(15));
        await AddRateAsync("USD", "NZD", Jun(15), 1.7000m);
        await AddRateAsync("USD", "NZD", Jun(16), 1.7300m);
        await StoreAsync(u1, [new Day(Jun(15), 1_000.00m), new Day(Jun(16), 3_000.00m)]);

        var read = await ReadAsync(customer.PublicId);

        Listed(read).ShouldBe(
        [
            (first, u1, "TransferIn", LegEffect.Flow, 1_000.00m, 1_700.00m),
            (second, u1, "TransferIn", LegEffect.Flow, 2_000.00m, 3_460.00m)
        ]);
        read.Return!.Amounts.MoneyIn.ShouldBe(5_160.00m);
        read.Return.Days.Single(day => day.Date == Jun(16)).MoneyIn.ShouldBe(3_460.00m);
        // gain = 5,190.00 − 1,700.00 − 3,460.00 = 30.00 on 1,700.00 + 3,460.00.
        FactorOn(read, Jun(16)).ShouldBe(decimal.Round(1m + 30.00m / 5_160.00m, 10, MidpointRounding.AwayFromZero));
    }

    [Test]
    public async Task AFlowOnADayWhoseRateIsTooOld_HasNoValue_AndThePeriodNoReturn()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var u1 = await OpenAsync(token, customer.PublicId, "USD");
        await PostAsync(token, Cash(u1, "TransferIn", 1_000.00m, Iso(Jun(15), 10)));
        var late = await PostAsync(token, Cash(u1, "TransferIn", 500.00m, Iso(Jun(20), 10)));
        await MakeCustodialAsync(u1, Jun(15));
        await AddRateAsync("USD", "NZD", Jun(15), 1.7000m);
        await AddRateAsync("USD", "NZD", Jun(22), 1.7500m);
        await StoreAsync(u1, Enumerable.Range(15, 8).Select(day => new Day(Jun(day), day < 20 ? 1_000.00m : 1_500.00m)).ToList());

        var whole = await ReadAsync(customer.PublicId);
        var before = await ReadAsync(customer.PublicId, to: Jun(19));

        whole.Return!.TimeWeighted.Status.ShouldBe(ReturnStatus.FlowNotValued);
        (whole.Return.MoneyWeightedNet.Status, whole.Return.MoneyWeightedGross.Status).ShouldBe((ReturnStatus.FlowNotValued, ReturnStatus.FlowNotValued));
        whole.Return.Flows.Single(flow => flow.TransactionId == late).Amount.ShouldBeNull();
        (whole.Return.Amounts.MoneyIn, whole.Return.Days.Single(day => day.Date == Jun(20)).MoneyIn).ShouldBe((null, null));
        whole.Days.Single(day => day.Date == Jun(20)).Fold.Lines.Single().Status.ShouldBe(FoldLineStatus.StaleRate);
        (before.Return!.TimeWeighted.Status, before.Return.TimeWeighted.Net.ReturnPercent).ShouldBe((ReturnStatus.Ok, 0.0000m));
    }

    [Test]
    public async Task AFlowOnADayWithNoRateRow_HasNoValue_AndThePeriodNoReturn()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var n1 = await OpenAsync(token, customer.PublicId, "NZD");
        var u1 = await OpenAsync(token, customer.PublicId, "USD", "Dollars");
        await PostAsync(token, Cash(n1, "TransferIn", 100.00m, Iso(Jun(15), 10)));
        var deposit = await PostAsync(token, Cash(u1, "TransferIn", 50.00m, Iso(Jun(16), 10)));
        await MakeCustodialAsync(n1, Jun(15));
        await MakeCustodialAsync(u1, Jun(16));
        await AddRatesAsync(Jun(17), Jun(18), 1.7000m);
        await StoreDaysAsync(n1, Jun(15), Jun(18), 100.00m);
        await StoreDaysAsync(u1, Jun(16), Jun(18), 50.00m);

        var read = await ReadAsync(customer.PublicId);

        read.Days.Single(day => day.Date == Jun(16)).Fold.Lines.Single(line => line.Currency == "USD").Status.ShouldBe(FoldLineStatus.NoRate);
        read.Return!.Flows.Single(flow => flow.TransactionId == deposit).Amount.ShouldBeNull();
        read.Return.TimeWeighted.Status.ShouldBe(ReturnStatus.FlowNotValued);
    }

    [Test]
    public async Task AnFxConversionOnADayWhoseRateIsTooOld_ChangesNoStatus()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var n1 = await OpenAsync(token, customer.PublicId, "NZD");
        var u1 = await OpenAsync(token, customer.PublicId, "USD", "Dollars");
        await PostAsync(token, Cash(n1, "TransferIn", 10_000.00m, Iso(Jun(15), 10)));
        var conversion = await ConvertAsync(token, n1, u1, 1_000.00m, 590.00m, At(Jun(20), 10));
        await MakeCustodialAsync(n1, Jun(15));
        await MakeCustodialAsync(u1, Jun(15));
        await AddRateAsync("USD", "NZD", Jun(15), 1.7000m);
        await AddRateAsync("USD", "NZD", Jun(22), 1.7000m);
        await StoreAsync(n1, Enumerable.Range(15, 8).Select(day => new Day(Jun(day), day < 20 ? 10_000.00m : 9_000.00m)).ToList());
        await StoreAsync(u1, Enumerable.Range(15, 8).Select(day => new Day(Jun(day), day < 20 ? 0.00m : 590.00m)).ToList());

        var read = await ReadAsync(customer.PublicId);

        read.Return!.Flows.Where(flow => flow.TransactionId == conversion).Select(flow => (flow.Effect, flow.Amount))
            .ShouldBe([(LegEffect.Internal, -1_000.00m), (LegEffect.Internal, null)], ignoreOrder: true);
        (read.Return.TimeWeighted.Status, read.Return.TimeWeighted.Approximate, read.Return.TimeWeighted.BridgedDays)
            .ShouldBe((ReturnStatus.Ok, true, 2));
        (read.Return.MoneyWeightedNet.Status, read.Return.Amounts.MoneyIn, read.Return.Amounts.MoneyOut).ShouldBe((ReturnStatus.Ok, 10_000.00m, 0.00m));
    }

    [Test]
    public async Task AClosedDay_FoldsItsFlowWithTheRowThatIsNotLate()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var u1 = await OpenAsync(token, customer.PublicId, "USD");
        await PostAsync(token, Cash(u1, "TransferIn", 1_000.00m, Iso(Jun(15), 10)));
        var deposit = await PostAsync(token, Cash(u1, "TransferIn", 100.00m, Iso(Jun(18), 10)));
        await MakeCustodialAsync(u1, Jun(15));
        await AddRateAsync("USD", "NZD", Jun(14), 1.7000m, At(Jun(14), 23));
        await StoreAsync(u1, Enumerable.Range(15, 6).Select(day => new Day(Jun(day), day < 18 ? 1_000.00m : 1_100.00m)).ToList());
        await PeriodClose.PeriodCloseHttp.CloseAsync(token, "2026-06-20");
        await AddRateAsync("USD", "NZD", Jun(18), 1.8000m);

        var read = await ReadAsync(customer.PublicId, to: Jun(18));

        read.Return!.Flows.Single(flow => flow.TransactionId == deposit).Amount.ShouldBe(170.00m);
        var line = read.Days.Single(day => day.Date == Jun(18)).Fold.Lines.Single();
        (line.Fx!.AsOfDate, line.Value).ShouldBe((Jun(14), 1_870.00m));
        read.Return.TimeWeighted.Status.ShouldBe(ReturnStatus.Ok);
    }

    [Test]
    public async Task AnAdvisoryFeeInAnotherCurrency_IsInTheGrossFigures_AtItsValue()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var u1 = await OpenAsync(token, customer.PublicId, "USD");
        await PostAsync(token, Cash(u1, "TransferIn", 1_000.00m, Iso(Jun(15), 10)));
        await MakeCustodialAsync(u1, Jun(15));
        var fee = await PostAdvisoryFeeAsync(u1, 10.00m, At(Jun(16), 3));
        await AddRatesAsync(Jun(15), Jun(17), 1.5000m);
        await StoreAsync(u1, [new Day(Jun(15), 1_000.00m), new Day(Jun(16), 990.00m), new Day(Jun(17), 990.00m)]);

        var read = await ReadAsync(customer.PublicId);

        read.Return!.Flows.Single(flow => flow.TransactionId == fee).Amount.ShouldBe(-15.00m);
        (read.Return.Amounts.AdvisoryFees, read.Return.Days.Single(day => day.Date == Jun(16)).AdvisoryFee).ShouldBe((15.00m, 15.00m));
        (read.Return.TimeWeighted.Net.ReturnPercent, read.Return.TimeWeighted.Gross.ReturnPercent).ShouldBe((-1.0000m, 0.0000m));
    }

    [Test]
    public async Task ADividendWithRwtInAnotherCurrency_HasItsTaxAsMoneyOut_AtItsValue()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var u1 = await OpenAsync(token, customer.PublicId, "USD");
        var bbb = await CustodialHttp.CreateInstrumentAsync(token, "BBB", "USD", price: null);
        await PostAsync(token, Cash(u1, "TransferIn", 1_000.00m, Iso(Jun(15), 10)));
        var response = await ExternalDividendTests.PostAsync(token, new Dictionary<string, object?>
        {
            ["accountId"] = u1,
            ["instrumentId"] = bbb,
            ["quantity"] = 100m,
            ["grossAmount"] = 100.00m,
            ["taxSource"] = "Foreign",
            ["taxes"] = ExternalDividendTests.Taxes(("ForeignWithholding", 15m, 15.00m), ("Rwt", 33m, 18.00m)),
            ["bookedAt"] = Iso(Jun(16), 10)
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var dividend = await CustodialHttp.ReadIdAsync(response);
        await MakeCustodialAsync(u1, Jun(15));
        await AddRatesAsync(Jun(15), Jun(17), 1.5000m);
        await StoreAsync(u1, [new Day(Jun(15), 1_000.00m), new Day(Jun(16), 1_067.00m), new Day(Jun(17), 1_067.00m)]);

        var read = await ReadAsync(customer.PublicId);

        read.Return!.Flows.Where(flow => flow.TransactionId == dividend).Select(flow => (flow.Effect, flow.AccountAmount, flow.Amount))
            .ShouldBe([(LegEffect.WithholdingTax, -18.00m, -27.00m)]);
        var amounts = read.Return.Amounts;
        (amounts.MoneyOut, amounts.WithholdingTax, amounts.Income, amounts.ForeignTax).ShouldBe((27.00m, 27.00m, 150.00m, 22.50m));
        // gain = 1,600.50 − 1,500.00 + 27.00 = 127.50 on 1,500.00.
        FactorOn(read, Jun(16)).ShouldBe(1.0850000000m);
    }

    [Test]
    public async Task APeriodWithNothingInvested_StartsAtTheCustomersFirstDayWithMoneyIn()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var n1 = await OpenAsync(token, customer.PublicId, "NZD");
        await PostAsync(token, Cash(n1, "TransferIn", 100.00m, Iso(Jun(17), 10)));
        await MakeCustodialAsync(n1, Jun(15));
        await StoreAsync(n1, [new Day(Jun(15), 0.00m), new Day(Jun(16), 0.00m), new Day(Jun(17), 100.00m), new Day(Jun(18), 101.00m)]);

        var read = await ReadAsync(customer.PublicId);

        (read.FirstDay, read.Return!.From, read.Return.DayCount, read.Return.StartValue).ShouldBe((Jun(15), Jun(17), 2, 0.00m));
        read.Days.Select(day => day.Date).ShouldBe([Jun(17), Jun(18)]);
        read.Return.TimeWeighted.Net.ReturnPercent.ShouldBe(1.0000m);
    }
}
