using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundTaxWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund tax R9 to R12 and R36 (docs/features/fund-tax.md): the valuation run shares the income of each day of a fund among
/// the Accounts that held its units at the end of the day before, once and in order.</summary>
[Parallelizable]
public class FundAttributionTests : TestBase
{
    private static FundAttributionLine? LineOf(FundAttribution attribution, TaxHolder holder) =>
        attribution.Lines.SingleOrDefault(line => line.AccountId == holder.Account);

    private static (decimal Units, decimal Amount, decimal Imputation, decimal ForeignTax)? Figures(FundAttribution attribution, TaxHolder holder) =>
        LineOf(attribution, holder) is { } line ? (line.Units, line.Amount, line.ImputationCredit, line.ForeignTaxCredit) : null;

    /// <summary>§1.1: the redemption of E has the pricing day of the Thursday, so E has the income of that day and none of the
    /// Friday.</summary>
    [Test]
    public async Task TheThreeDaysOfTheExample_AreShared_ByTheUnitsOfTheEndOfTheDayBefore()
    {
        var world = await FundTaxWorld.CreateAsync();

        var run = await world.RunAsync(Friday);

        var stored = await world.AttributionsAsync();
        stored.Select(row => row.Date).ShouldBe([Wednesday, Thursday, Friday]);
        stored.ShouldAllBe(row => row.TenantId == world.Fund.Tenant.Id && row.TaxYear == 2022 && row.Complete && row.ValuationRunId == run.Id);
        stored.ShouldAllBe(row => row.AttributedAt > DateTimeOffset.UtcNow.AddMinutes(-10));
        stored.Select(row => row.FundIncomeId).ShouldBe((await FundIncomeDb.StoredAsync(world.FundId)).Select(row => row.Id));
        stored.Select(row => (row.UnitsOnIssue, row.TaxableAmount, row.AttributedAmount, row.UnattributedAmount, row.LineCount)).ShouldBe(
            [(1_000_000m, 5_000m, 5_000m, 0m, 5), (1_000_000m, -800m, -800m, 0m, 5), (800_000m, 300m, 300m, 0m, 4)]);
        stored.Select(row => (row.ImputationCredits, row.ForeignTaxCredits)).ShouldBe([(350m, 0m), (0m, 0m), (0m, 400m)]);

        world.Holders.Select(holder => Figures(stored[0], holder)).ShouldBe(
        [
            (400_000m, 2_000m, 140m, 0m), (200_000m, 1_000m, 70m, 0m), (120_000m, 600m, 42m, 0m), (80_000m, 400m, 28m, 0m),
            (200_000m, 1_000m, 70m, 0m)
        ]);
        world.Holders.Select(holder => LineOf(stored[1], holder)!.Amount).ShouldBe([-320m, -160m, -96m, -64m, -160m]);
        world.Holders.Select(holder => Figures(stored[2], holder)).ShouldBe(
            [(400_000m, 150m, 0m, 200m), (200_000m, 75m, 0m, 100m), (120_000m, 45m, 0m, 60m), (80_000m, 30m, 0m, 40m), null]);
        (await FundTaxDb.AttributedThroughAsync(world.FundId)).ShouldBe(Friday);
        (run.FundAttributionDays, run.FundsProcessed, run.FundsFailed).ShouldBe((3, 0, 0));
    }

    /// <summary>R9, R12: a day is attributed once, a weekend day too, and what is stored stays when the register moves later.</summary>
    [Test]
    public async Task ASecondRun_StoresNothingTwice_AndGoesOnWithTheNextDays()
    {
        var world = await FundTaxWorld.CreateAsync();
        await world.RunAsync(Friday);
        var before = await world.AttributionsAsync();

        (await world.RunAsync(Friday)).FundAttributionDays.ShouldBe(0);
        (await world.RunAsync(Sunday)).FundAttributionDays.ShouldBe(2);

        var stored = await world.AttributionsAsync();
        stored.Select(row => row.Date).ShouldBe([Wednesday, Thursday, Friday, Saturday, Sunday]);
        stored.Take(3).Select(row => (row.Id, row.AttributedAt)).ShouldBe(before.Select(row => (row.Id, row.AttributedAt)));
        stored.Skip(3).ShouldAllBe(row => row.UnitsOnIssue == 800_000m && row.LineCount == 4 && row.TaxableAmount == 0m);
    }

    /// <summary>R10: units of an application with the pricing day <c>d</c> have no income of <c>d</c>, and that of the day after.</summary>
    [Test]
    public async Task AnApplication_IsAttributedNothingOfItsPricingDay()
    {
        var world = await FundTaxWorld.LaunchAsync();
        await FundAccountHttp.AddCashAsync(world.A.AccountId, 100_000m, FundValuationDb.At(Tuesday));
        await DealingDb.ApplyAsync(world.FundId, world.A.AccountId, 100_000m, Wednesday);
        await world.RunAsync(Thursday);
        await FundIncomeDb.StateAsync(world.FundId, Wednesday);
        await FundTaxDb.AddIncomesAsync(world.FundId, (Wednesday, 1_000m, 0m, 0m, true), (Thursday, 1_100m, 0m, 0m, true));

        await world.RunAsync(Thursday);

        var stored = await world.AttributionsAsync();
        stored.Select(row => (row.UnitsOnIssue, LineOf(row, world.A)!.Units, LineOf(row, world.A)!.Amount))
            .ShouldBe([(1_000_000m, 400_000m, 400m), (1_100_000m, 500_000m, 500m)]);
    }

    /// <summary>R11, R12: what the rounding leaves is nobody's, and an attribution is complete when its income is.</summary>
    [Test]
    public async Task ARemainder_IsUnattributed_AndADayThatIsNotComplete_SaysSo()
    {
        var world = await FundTaxWorld.LaunchAsync();
        await FundUnitDb.CancelAsync(world.FundId, world.A.AccountId, Tuesday, 399_999m);
        await FundUnitDb.CancelAsync(world.FundId, world.B.AccountId, Tuesday, 199_999m);
        await FundUnitDb.CancelAsync(world.FundId, world.C.AccountId, Tuesday, 119_999m);
        await FundUnitDb.CancelAsync(world.FundId, world.D.AccountId, Tuesday, 80_000m);
        await FundUnitDb.CancelAsync(world.FundId, world.E.AccountId, Tuesday, 200_000m);
        await world.RunAsync(Wednesday);
        await FundIncomeDb.StateAsync(world.FundId, Wednesday);
        await FundTaxDb.AddIncomesAsync(world.FundId, (Wednesday, 100m, 10m, 0m, false));

        await world.RunAsync(Wednesday);

        var stored = (await world.AttributionsAsync()).ShouldHaveSingleItem();
        stored.Lines.Select(line => (line.Units, line.Amount, line.ImputationCredit)).ShouldBe(
            Enumerable.Repeat((1m, 33.33333333m, 3.33333333m), 3));
        (stored.AttributedAmount, stored.UnattributedAmount, stored.Complete, stored.LineCount).ShouldBe((99.99999999m, 0.00000001m, false, 3));
    }

    /// <summary>R11: the income of a day with no unit on issue is nobody's.</summary>
    [Test]
    public async Task AFundWithNoUnit_IsAttributedToNobody()
    {
        var income = await FundIncomeWorld.CreateAsync();

        var run = await income.RunAsync(FundIncomeWorld.Saturday);

        var stored = await FundTaxDb.AttributionsAsync(income.FundId);
        stored.Select(row => row.Date).ShouldBe([FundIncomeWorld.Friday, FundIncomeWorld.Saturday]);
        stored.ShouldAllBe(row => row.UnitsOnIssue == 0m && row.LineCount == 0 && row.AttributedAmount == 0m);
        stored.ShouldAllBe(row => row.UnattributedAmount == row.TaxableAmount && row.TaxableAmount != 0m);
        (run.FundIncomeDays, run.FundAttributionDays).ShouldBe((2, 2));
    }

    /// <summary>R9, R36: no attribution before the day of the settings, and none of a day whose income waits for an Instrument until it
    /// catches up.</summary>
    [Test]
    public async Task ADayWithNoIncome_IsNotAttributed()
    {
        var income = await FundIncomeWorld.CreateAsync(stated: false);
        await income.RunAsync(FundIncomeWorld.Friday);
        (await FundTaxDb.AttributionsAsync(income.FundId)).ShouldBeEmpty();
        (await FundTaxDb.AttributedThroughAsync(income.FundId)).ShouldBeNull();

        await FundIncomeDb.StateAsync(income.FundId, FundIncomeWorld.Friday);
        var newco = await FundIncomeWorld.AddInstrumentAsync(income.Fund, "NEWCO.SIM", "USD", treatment: null);
        await Valuations.ValuationHttp.AddPriceAsync(newco, "USD", FundIncomeWorld.Friday, 12m);
        await income.HoldAsync(income.Usd, newco, 100m, FundIncomeWorld.Saturday);
        await income.RunAsync(FundIncomeWorld.Monday);
        (await FundTaxDb.AttributedThroughAsync(income.FundId)).ShouldBe(FundIncomeWorld.Saturday);

        await FundIncomeDb.ClassifyAsync(newco, (2021, Domain.Enums.FifTreatment.Attributing));
        (await income.RunAsync(FundIncomeWorld.Monday)).FundAttributionDays.ShouldBe(2);
        (await FundTaxDb.AttributedThroughAsync(income.FundId)).ShouldBe(FundIncomeWorld.Monday);
    }

    /// <summary>R26: a failure rolls the day back, counts the fund as processed and failed, and the next run goes on there.</summary>
    [Test]
    public async Task AFailure_StopsTheAttributionOfTheFund_AndTheNextRunGoesOn()
    {
        var world = await FundTaxWorld.CreateAsync();

        var failed = await FundTaxDb.RunFailingAsync(
            world.Fund.Tenant.Id, Friday, entity => entity is FundAttribution { TaxableAmount: -800m });

        (failed.FundAttributionDays, failed.FundsProcessed, failed.FundsFailed).ShouldBe((1, 1, 1));
        (await world.AttributionsAsync()).Select(row => row.Date).ShouldBe([Wednesday]);
        (await FundTaxDb.AttributedThroughAsync(world.FundId)).ShouldBe(Wednesday);

        var next = await world.RunAsync(Friday);
        (next.FundAttributionDays, next.FundsFailed).ShouldBe((2, 0));
        (await world.AttributionsAsync()).Count.ShouldBe(3);
    }
}
