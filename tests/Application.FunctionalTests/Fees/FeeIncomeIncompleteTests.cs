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

    /// <summary>R18: an Open account that a run would accrue and that is behind the last day is counted; a closing
    /// account, an account in a currency with no schedule and an account opened after the period are not.</summary>
    [Test]
    public async Task AnAccountBehindTheLastDay_IsCountedAsNotAccrued()
    {
        var world = await FeeIncomeWorld.CreateAsync();
        (await ReadAsync(world.Tenant.Id, From, To)).NotAccruedAccounts.ShouldBe(0);

        await SetAccruedThroughAsync(world.N1, D(9, 29));
        var closing = await OpenAsync(world.Token, world.Amy.PublicId, "NZD", "Closing");
        await MakeCustodialAsync(closing, D(6, 1));
        await ClosingAsync(closing, D(9, 10));
        var aud = await OpenAsync(world.Token, world.Amy.PublicId, "AUD", "A2");
        await MakeCustodialAsync(aud, D(6, 1));
        var later = await OpenAsync(world.Token, world.Amy.PublicId, "NZD", "Later");
        await MakeCustodialAsync(later, D(10, 1));
        var behind = await OpenAsync(world.Token, world.Bea.PublicId, "USD", "Behind");
        await MakeCustodialAsync(behind, D(9, 1));

        var read = await ReadAsync(world.Tenant.Id, From, To);

        read.NotAccruedAccounts.ShouldBe(2);
        (await ReadAsync(world.Tenant.Id, From, D(9, 29))).NotAccruedAccounts.ShouldBe(1);
        read.Amounts.Accrued.ShouldBe(1_688.50m);
    }

    /// <summary>R18: the accrual rows of the period whose day was incomplete are counted, and still in accrued.</summary>
    [Test]
    public async Task AnAccrualOfAnIncompleteDay_IsCounted()
    {
        var world = await FeeIncomeWorld.CreateAsync();
        var n2 = await OpenAsync(world.Token, world.Amy.PublicId, "NZD", "N2");
        await MakeCustodialAsync(n2, D(9, 1));
        await AccrueAsync(n2, D(9, 1), D(9, 30), 36_500.00m, 1.00m, complete: false);
        await SetAccruedThroughAsync(n2, To);

        var read = await ReadAsync(world.Tenant.Id, From, To);

        (read.IncompleteAccruals, read.NotAccruedAccounts).ShouldBe((30, 0));
        read.Amounts.Accrued.ShouldBe(1_688.50m + 30.00m);
        (await ReadAsync(world.Tenant.Id, From, D(9, 10))).IncompleteAccruals.ShouldBe(10);
    }

    /// <summary>R2, R16: an account closed in the period keeps its figures, and the charge of its closure counts in the
    /// month its days end in.</summary>
    [Test]
    public async Task AnAccountClosedInThePeriod_KeepsItsFigures()
    {
        var world = await FeeIncomeWorld.CreateAsync();
        var c1 = await OpenAsync(world.Token, world.Amy.PublicId, "NZD", "C1");
        await MakeCustodialAsync(c1, D(9, 1));
        await AccrueAsync(c1, D(9, 1), D(9, 15), 365_000.00m, 10.00m);
        var charge = await ChargeAsync(c1, D(9, 1), D(9, 15), 150.00m, Performance.PerformanceDb.At(D(9, 15), 10));
        await CollectAsync(charge, 150.00m, Performance.PerformanceDb.At(D(9, 15), 10));
        await CloseAsync(c1, D(9, 15), world.Ann.Id);

        var read = await ReadAsync(world.Tenant.Id, From, To);

        var nzd = read.Currencies.Where(row => row.Currency == "NZD").ShouldHaveSingleItem();
        (nzd.Accrued, nzd.Billed, nzd.Collected).ShouldBe((1_530.00m, 1_430.00m, 1_330.00m));
        read.Charges.Where(row => row.Month == "2026-09" && row.Currency == "NZD").ShouldHaveSingleItem()
            .ShouldBe(new FeeIncomeMonth("2026-09", "NZD", 3, 600.00m, 450.00m, 0.00m, 150.00m));
        read.NotAccruedAccounts.ShouldBe(0);
    }
}
