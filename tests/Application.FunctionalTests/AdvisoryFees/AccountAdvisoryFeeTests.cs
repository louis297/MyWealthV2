using MyWealthV2.Application.AdvisoryFees;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;

namespace MyWealthV2.Application.FunctionalTests.AdvisoryFees;

/// <summary>Advisory-fee-accrual R13–R17: one account accrued through a date, on the worked example of §1.1.</summary>
[Parallelizable]
public class AccountAdvisoryFeeTests : TestBase
{
    /// <summary>§1.1, the runs of the table one after another: no schedule yet, the first day, catch-up, never ahead
    /// of the stored valuation, the schedule change, the incomplete days, a repeat that finds nothing, the 33 rows and
    /// both sums.</summary>
    [Test]
    public async Task TheWorkedExample_RunByRun()
    {
        var world = await AdvisoryFeeWorld.CreateAsync();
        var account = world.AccountId;

        // Wed 13 Jan: valued through Mon 11; no schedule applies before Mon 18.
        await SetValuedThroughAsync(account, Day(1, 11));
        (await AccrueAsync(account, Day(1, 11))).ShouldBe(AccruedDays.None);
        (await AccruedThroughAsync(account)).ShouldBeNull();

        // Wed 20 Jan: the first day.
        await SetValuedThroughAsync(account, Day(1, 18));
        (await AccrueAsync(account, Day(1, 18))).ShouldBe(new AccruedDays(true, 1, 0));
        (await AccruedThroughAsync(account)).ShouldBe(Day(1, 18));

        // Fri 22 Jan, after a day the worker was down: Tue 19 and Wed 20.
        await SetValuedThroughAsync(account, Day(1, 20));
        (await AccrueAsync(account, Day(1, 20))).ShouldBe(new AccruedDays(true, 2, 0));

        await SetValuedThroughAsync(account, Day(1, 24));
        (await AccrueAsync(account, Day(1, 24))).ShouldBe(new AccruedDays(true, 4, 0));

        // Wed 27 Jan: the valuation of Mon 25 is not stored.
        (await AccrueAsync(account, Day(1, 25))).ShouldBe(AccruedDays.None);
        (await AccruedThroughAsync(account)).ShouldBe(Day(1, 24));

        // Thu 28 Jan: both days.
        await SetValuedThroughAsync(account, Day(1, 26));
        (await AccrueAsync(account, Day(1, 26))).ShouldBe(new AccruedDays(true, 2, 0));

        // Fri 29 Jan 09:05: Wed 27 is not stored yet.
        (await AccrueAsync(account, Day(1, 27))).ShouldBe(AccruedDays.None);

        await SetValuedThroughAsync(account, Day(1, 27));
        (await AccrueAsync(account, Day(1, 27))).ShouldBe(new AccruedDays(true, 1, 0));

        // Tue 2 Feb: January in full, and billed (advisory-fee-collection R3).
        await SetValuedThroughAsync(account, Day(1, 31));
        (await AccrueAsync(account, Day(1, 31))).ShouldBe(new AccruedDays(true, 4, 0, ChargesCreated: 1));
        var january = await RowsAsync(account);
        january.Count.ShouldBe(14);
        january.Sum(row => row.Amount).ShouldBe(221.49315070m);
        (await AccruedThroughAsync(account)).ShouldBe(Day(1, 31));

        // Fri 12 Feb: through Wed 10, the first incomplete day.
        await SetValuedThroughAsync(account, Day(2, 10));
        (await AccrueAsync(account, Day(2, 10))).ShouldBe(new AccruedDays(true, 10, 1));

        // Sun 21 Feb: through Fri 19.
        await SetValuedThroughAsync(account, Day(2, 19));
        (await AccrueAsync(account, Day(2, 19))).ShouldBe(new AccruedDays(true, 9, 1));
        (await AccrueAsync(account, Day(2, 19))).ShouldBe(AccruedDays.None);

        var rows = await RowsAsync(account);
        rows.Count.ShouldBe(33);
        rows.Sum(row => row.Amount).ShouldBe(629.32931506m);
        rows.Select(row => row.Date).ShouldBe(ValuationRunDbDays(Day(1, 18), Day(2, 19)));
        (await AccruedThroughAsync(account)).ShouldBe(Day(2, 19));

        var s1 = await ScheduleIdAsync(world.S1Id);
        var s2 = await ScheduleIdAsync(world.S2Id);
        Row(rows, Day(1, 18)).ShouldSatisfyAllConditions(
            row => row.Value.ShouldBe(600_000.00m),
            row => row.Complete.ShouldBeTrue(),
            row => row.AdvisoryFeeScheduleId.ShouldBe(s1),
            row => row.EffectiveRatePercent.ShouldBe(0.9583m),
            row => row.Amount.ShouldBe(15.75342466m));
        Row(rows, Day(1, 25)).Amount.ShouldBe(15.72876712m);
        Row(rows, Day(1, 28)).Amount.ShouldBe(16.00821918m);
        // A rate change needs no split: Sunday 7 February at S1, Monday 8 at S2, on the same total.
        Row(rows, Day(2, 7)).ShouldSatisfyAllConditions(
            row => row.AdvisoryFeeScheduleId.ShouldBe(s1),
            row => row.EffectiveRatePercent.ShouldBe(0.8677m),
            row => row.Amount.ShouldBe(25.25479452m));
        Row(rows, Day(2, 8)).ShouldSatisfyAllConditions(
            row => row.AdvisoryFeeScheduleId.ShouldBe(s2),
            row => row.EffectiveRatePercent.ShouldBe(0.7824m),
            row => row.Amount.ShouldBe(22.77260274m));
        // An incomplete day is accrued on the stored total, and marked.
        foreach (var day in new[] { Day(2, 10), Day(2, 11) })
        {
            Row(rows, day).ShouldSatisfyAllConditions(
                row => row.Value.ShouldBe(648_800.00m),
                row => row.Complete.ShouldBeFalse(),
                row => row.EffectiveRatePercent.ShouldBe(0.8541m),
                row => row.Amount.ShouldBe(15.18246575m));
        }

        Row(rows, Day(2, 19)).ShouldSatisfyAllConditions(
            row => row.EffectiveRatePercent.ShouldBe(0.7807m),
            row => row.Amount.ShouldBe(22.86027397m));
    }

    /// <summary>R17: a first day after the first schedule starts the accrual on the account's first day.</summary>
    [Test]
    public async Task AnAccountOpenedAfterTheFirstSchedule_IsAccruedFromItsFirstDay()
    {
        var world = await AdvisoryFeeWorld.CreateAsync();
        await ValuationRunDbSetCreated(world.AccountId, Day(1, 21));
        await SetValuedThroughAsync(world.AccountId, Day(1, 24));

        (await AccrueAsync(world.AccountId, Day(1, 24))).ShouldBe(new AccruedDays(true, 4, 0));

        (await RowsAsync(world.AccountId)).Select(row => row.Date).ShouldBe(ValuationRunDbDays(Day(1, 21), Day(1, 24)));
    }

    /// <summary>R14: a zero rate stores no row, and the date still moves.</summary>
    [Test]
    public async Task AZeroRate_StoresNoRow_AndMovesTheDate()
    {
        var world = await AdvisoryFeeWorld.CreateAsync();
        await InsertScheduleAsync(world.TenantId, "NZD", Day(1, 22), [new(0m, 0m)]);
        await SetValuedThroughAsync(world.AccountId, Day(1, 24));

        (await AccrueAsync(world.AccountId, Day(1, 24))).ShouldBe(new AccruedDays(true, 4, 0));

        (await RowsAsync(world.AccountId)).Select(row => row.Date).ShouldBe(ValuationRunDbDays(Day(1, 18), Day(1, 21)));
        (await AccruedThroughAsync(world.AccountId)).ShouldBe(Day(1, 24));
    }

    /// <summary>R4: a schedule of another currency does not apply.</summary>
    [Test]
    public async Task AScheduleOfAnotherCurrency_DoesNotApply()
    {
        var world = await AdvisoryFeeWorld.CreateAsync();
        await InsertScheduleAsync(world.TenantId, "USD", Day(1, 12), S1);
        await SetValuedThroughAsync(world.AccountId, Day(1, 17));

        (await AccrueAsync(world.AccountId, Day(1, 17))).ShouldBe(AccruedDays.None);

        (await RowsAsync(world.AccountId)).ShouldBeEmpty();
    }

    private static Domain.Entities.AdvisoryFeeAccrual Row(IEnumerable<Domain.Entities.AdvisoryFeeAccrual> rows, DateOnly day) =>
        rows.Single(row => row.Date == day);

    private static List<DateOnly> ValuationRunDbDays(DateOnly first, DateOnly last) =>
        Valuations.ValuationRunDb.Days(first, last).ToList();

    private static Task ValuationRunDbSetCreated(Guid accountId, DateOnly day) => Valuations.ValuationRunDb.SetCreatedAsync(accountId, day);
}
