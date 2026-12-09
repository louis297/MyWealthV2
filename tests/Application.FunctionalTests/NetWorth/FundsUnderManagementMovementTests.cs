using MyWealthV2.Application.NetWorth;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceDb;

namespace MyWealthV2.Application.FunctionalTests.NetWorth;

/// <summary>Funds-under-management-report §1.1, R2–R18: the movement of the firm of the worked example.</summary>
[Parallelizable]
public class FundsUnderManagementMovementTests : TestBase
{
    private static (decimal Total, bool Complete, int Customers, int Accounts) EndOf(MovementEnd end) =>
        (end.Day.Total, end.Day.Complete, end.Customers, end.Day.Accounts);

    [Test]
    public async Task TheFirm_StartsAndEndsAtItsFoldedDays_AndItsLinesAddUp()
    {
        var world = await MovementWorld.CreateAsync();

        var read = await MovementWorld.ReadAsync(world.Tenant.Id, Jun(15), Jul(5));

        (read.ReportingCurrency, read.From, read.To, read.DayCount).ShouldBe(("NZD", Jun(15), Jul(5), 21));
        read.Start.Day.Date.ShouldBe(Jun(14));
        EndOf(read.Start).ShouldBe((25_000.00m, true, 1, 1));
        read.End.Day.Date.ShouldBe(Jul(5));
        EndOf(read.End).ShouldBe((83_371.58m, true, 2, 3));
        read.Amounts.ShouldBe(new MovementAmounts(
            MoneyIn: 63_460.00m,
            MoneyOut: 7_000.00m,
            NetFlow: 56_460.00m,
            WithholdingTax: 0.00m,
            AdvisoryFees: 35.51m,
            TradeFees: 47.25m,
            Fees: 82.76m,
            Income: 0.00m,
            ForeignTax: 0.00m,
            Gain: 1_911.58m,
            GainBeforeAdvisoryFees: 1_947.09m));
        (read.Start.Day.Total + read.Amounts.MoneyIn - read.Amounts.MoneyOut + read.Amounts.GainBeforeAdvisoryFees - read.Amounts.AdvisoryFees)
            .ShouldBe(read.End.Day.Total);
    }

    [Test]
    public async Task EachCurrency_AddsUpInItsOwnCurrency_WithTheConversionExchangedOnBothRows()
    {
        var world = await MovementWorld.CreateAsync();

        var read = await MovementWorld.ReadAsync(world.Tenant.Id, Jun(15), Jul(5));

        read.Currencies.ShouldBe(
        [
            new MovementCurrency("NZD", 25_000.00m, 62_262.25m, 60_000.00m, 7_000.00m, -17_000.00m, 28.15m, 1_262.25m, 1_290.40m),
            new MovementCurrency("USD", 0.00m, 12_145.76m, 2_000.00m, 0.00m, 9_860.00m, 4.24m, 285.76m, 290.00m)
        ]);
        foreach (var row in read.Currencies)
        {
            (row.StartTotal + row.MoneyIn - row.MoneyOut + row.Internal + row.GainBeforeAdvisoryFees - row.AdvisoryFees).ShouldBe(row.EndTotal);
        }
    }

    [Test]
    public async Task AScopeOfOneCustomer_HasTheAmountsOfThePerformanceOfThatCustomer()
    {
        var world = await MovementWorld.CreateAsync();

        var read = await MovementWorld.ReadAsync(world.Tenant.Id, Jun(15), Jul(5), customerId: world.A.Customer.Id);
        var performance = await ReadAsync(world.A.Customer.PublicId, Jun(15), Jul(5));

        var amounts = performance.Return!.Amounts;
        read.Amounts.ShouldBe(new MovementAmounts(
            amounts.MoneyIn, amounts.MoneyOut, amounts.MoneyIn - amounts.MoneyOut, amounts.WithholdingTax, amounts.AdvisoryFees,
            amounts.TradeFees, amounts.Fees, amounts.Income, amounts.ForeignTax, amounts.Gain, amounts.GainBeforeAdvisoryFees));
        read.Amounts.Gain.ShouldBe(1_501.58m);
        EndOf(read.Start).ShouldBe((0.00m, true, 0, 0));
    }
}
