using MyWealthV2.Application.Fees.Income;
using static MyWealthV2.Application.FunctionalTests.Fees.FeeIncomeDb;
using static MyWealthV2.Application.FunctionalTests.Fees.FeeIncomeWorld;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceDb;

namespace MyWealthV2.Application.FunctionalTests.Fees;

/// <summary>Fee-income-report R10, R11, R16, R18: what the read cannot convert or count yet, on the world of §1.1.</summary>
[Parallelizable]
public class FeeIncomeIncompleteTests : TestBase
{
    /// <summary>R10, R11: a charge billed and collected in a currency with no rate into NZD has no value, so billed,
    /// collected and taken of the firm are not given; the row of its currency has the amounts.</summary>
    [Test]
    public async Task ACollectionOnADayWithNoRate_HasNoValue_AndItsCurrencyRowHasTheAmount()
    {
        var world = await FeeIncomeWorld.CreateAsync();
        var a1 = await OpenAsync(world.Token, world.Bea.PublicId, "AUD", "A1");
        await MakeCustodialAsync(a1, D(6, 1));
        var charge = await ChargeAsync(a1, D(7, 1), D(7, 31), 20.00m, Run(8, 2));
        await CollectAsync(charge, 20.00m, Run(8, 2));

        var read = await ReadAsync(world.Tenant.Id, From, To);

        read.Amounts.ShouldBe(new FeeIncomeAmounts(1_688.50m, 50.00m, null, null, 50.00m, 100.00m, 76.25m, null));
        var aud = read.Currencies.Where(row => row.Currency == "AUD").ShouldHaveSingleItem();
        (aud.Billed, aud.Collected, aud.Taken, aud.UnpaidAtEnd).ShouldBe((20.00m, 20.00m, 20.00m, 0m));
        read.ByCustomer.Where(row => row.CustomerId == world.Bea.PublicId).ShouldHaveSingleItem().Amounts.Collected.ShouldBeNull();
        read.ByAdviser.Where(row => row.AdviserId == world.Ben.PublicId).ShouldHaveSingleItem().Amounts.Taken.ShouldBeNull();
        read.ByAdviser.Where(row => row.AdviserId == world.Ann.PublicId).ShouldHaveSingleItem().Amounts.Collected.ShouldBe(1_096.31m);
        (aud.StartRate.Status, aud.EndRate.Status).ShouldBe((Domain.Valuations.FoldLineStatus.NoRate, Domain.Valuations.FoldLineStatus.NoRate));
    }
}
