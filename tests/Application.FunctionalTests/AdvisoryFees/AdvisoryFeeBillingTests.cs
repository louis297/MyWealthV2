using MyWealthV2.Application.AdvisoryFees;
using MyWealthV2.Application.FunctionalTests.AccountClosures;
using MyWealthV2.Application.FunctionalTests.Valuations;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.CollectionWorld;

namespace MyWealthV2.Application.FunctionalTests.AdvisoryFees;

/// <summary>Advisory-fee-collection R3–R6, R25: the bill step of one account, on the worked example of §1.1.</summary>
[Parallelizable]
public class AdvisoryFeeBillingTests : TestBase
{
    /// <summary>§1.1 A: April is billed once it is accrued in full, May when it is; a repeat bills nothing.</summary>
    [Test]
    public async Task A_EachMonthIsBilledOnceItIsAccruedInFull()
    {
        var world = await CollectionWorld.CreateAsync();
        var account = await world.OpenAsync();
        await StoreAsync(account, On(4, 1), On(5, 1), 800_000m);
        await StoreAsync(account, On(5, 2), On(5, 4), 799_600m);
        await StoreAsync(account, On(5, 5), On(5, 5), 800_600m);
        await StoreAsync(account, On(5, 6), On(5, 31), 800_404.11m);

        // Sat 1 May: through Thu 29 April, April is not accrued in full.
        await SetValuedThroughAsync(account, On(4, 29));
        (await AccrueAsync(account, On(4, 29))).ChargesCreated.ShouldBe(0);
        (await ChargesAsync(account)).ShouldBeEmpty();

        // Sun 2 May: through Fri 30 April.
        await SetValuedThroughAsync(account, On(4, 30));
        (await AccrueAsync(account, On(4, 30))).ChargesCreated.ShouldBe(1);
        var a1 = (await ChargesAsync(account)).ShouldHaveSingleItem();
        a1.ShouldSatisfyAllConditions(
            charge => charge.PeriodFrom.ShouldBe(On(4, 1)),
            charge => charge.PeriodTo.ShouldBe(On(4, 30)),
            charge => charge.Days.ShouldBe(30),
            charge => charge.AverageValue.ShouldBe(800_000m),
            charge => charge.AccruedAmount.ShouldBe(595.89041100m),
            charge => charge.Amount.ShouldBe(595.89m),
            charge => charge.Currency.ShouldBe("NZD"));
        var rows = await RowsAsync(account);
        rows.Count.ShouldBe(30);
        rows.ShouldAllBe(row => row.AdvisoryFeeChargeId == a1.Id);

        // Mon 3 May to Sun 30 May: the days of May are accrued and nothing is billed.
        await SetValuedThroughAsync(account, On(5, 30));
        (await AccrueAsync(account, On(5, 30))).ChargesCreated.ShouldBe(0);
        (await RowsAsync(account)).Where(row => row.Date >= On(5, 1)).ShouldAllBe(row => row.AdvisoryFeeChargeId == null);

        // Wed 2 June: through Mon 31 May.
        await SetValuedThroughAsync(account, On(5, 31));
        (await AccrueAsync(account, On(5, 31))).ChargesCreated.ShouldBe(1);
        var a2 = (await ChargesAsync(account))[1];
        (a2.PeriodFrom, a2.PeriodTo, a2.Days).ShouldBe((On(5, 1), On(5, 31), 31));
        a2.AccruedAmount.ShouldBe(615.95699031m);
        a2.Amount.ShouldBe(615.96m);
        a2.AverageValue.ShouldBe(800_319.5761m);
        (await RowsAsync(account)).Where(row => row.Date >= On(5, 1)).ShouldAllBe(row => row.AdvisoryFeeChargeId == a2.Id);

        // A repeat finds every complete month billed.
        (await AccrueAsync(account, On(5, 31))).ShouldBe(AccruedDays.None);
        (await ChargesAsync(account)).Count.ShouldBe(2);
    }

    /// <summary>§1.1 C: April waits for its last day; then April and May are billed in one charge, and June waits.</summary>
    [Test]
    public async Task C_TwoMonthsAreBilledTogether_AndTheDaysOfJuneWait()
    {
        var world = await CollectionWorld.CreateAsync();
        var account = await world.OpenAsync();
        await ValueAsync(account, On(4, 1), On(4, 29), 100_000m);
        (await AccrueAsync(account, On(5, 1))).ChargesCreated.ShouldBe(0);
        (await AccrueAsync(account, On(6, 6))).ShouldBe(AccruedDays.None);
        (await ChargesAsync(account)).ShouldBeEmpty();

        // Wed 9 June: the valuation run gets past 30 April and stores the days to 7 June.
        await ValueAsync(account, On(4, 30), On(6, 7), 100_000m);
        (await AccrueAsync(account, On(6, 7))).ChargesCreated.ShouldBe(1);

        var c1 = (await ChargesAsync(account)).ShouldHaveSingleItem();
        (c1.PeriodFrom, c1.PeriodTo, c1.Days).ShouldBe((On(4, 1), On(5, 31), 61));
        c1.AccruedAmount.ShouldBe(167.12328783m);
        c1.Amount.ShouldBe(167.12m);
        var june = (await RowsAsync(account)).Where(row => row.AdvisoryFeeChargeId == null).ToList();
        june.Select(row => row.Date).ShouldBe(ValuationRunDb.Days(On(6, 1), On(6, 7)).ToList());
        june.Sum(row => row.Amount).ShouldBe(19.17808221m);
    }

    /// <summary>§1.1 D: a sum that rounds to 0.00 writes no charge, and its rows stay for the next time.</summary>
    [Test]
    public async Task D_AnAmountThatRoundsToNothing_WritesNoCharge_AndTheRowsStay()
    {
        var world = await CollectionWorld.CreateAsync();
        var account = await world.OpenAsync();
        await ValueAsync(account, On(4, 1), On(5, 31), 1m);

        (await AccrueAsync(account, On(4, 30))).ChargesCreated.ShouldBe(0);
        (await AccrueAsync(account, On(5, 31))).ChargesCreated.ShouldBe(0);

        (await ChargesAsync(account)).ShouldBeEmpty();
        var rows = await RowsAsync(account);
        rows.Count.ShouldBe(61);
        rows.ShouldAllBe(row => row.AdvisoryFeeChargeId == null);
        rows.Sum(row => row.Amount).ShouldBe(0.00167140m);
    }

    /// <summary>§1.1 E: no schedule in the currency, so nothing is accrued or billed.</summary>
    [Test]
    public async Task E_NoScheduleInTheCurrency_BillsNothing()
    {
        var world = await CollectionWorld.CreateAsync();
        var account = await world.OpenAsync("USD");
        await ValueAsync(account, On(4, 1), On(5, 31), 200_000m);

        (await AccrueAsync(account, On(5, 31))).ShouldBe(AccruedDays.None);

        (await RowsAsync(account)).ShouldBeEmpty();
        (await ChargesAsync(account)).ShouldBeEmpty();
    }

    /// <summary>R6: the rows of the days up to a completed closure are never billed, also after a reopening.</summary>
    [Test]
    public async Task TheRowsBeforeACompletedClosure_AreNeverBilled()
    {
        var world = await CollectionWorld.CreateAsync();
        var account = await world.OpenAsync();
        await ValueAsync(account, On(4, 1), On(4, 20), 100_000m);
        (await AccrueAsync(account, On(4, 20))).Accrued.ShouldBe(20);

        await AccountClosureHttp.RequestAsync(world.Nominated.AdviserToken.AccessToken, account);
        await ValuationRunDb.SetClosureCompletedAsync(account, On(4, 25));
        await AccountClosureHttp.ReopenAsync(world.Nominated.TenantAdmin.AccessToken, account);
        await ValueAsync(account, On(4, 21), On(5, 31), 100_000m);
        (await AccrueAsync(account, On(5, 31))).ChargesCreated.ShouldBe(1);

        var charge = (await ChargesAsync(account)).ShouldHaveSingleItem();
        (charge.PeriodFrom, charge.PeriodTo, charge.Days).ShouldBe((On(4, 26), On(5, 31), 36));
        (await RowsAsync(account)).Where(row => row.Date <= On(4, 20))
            .ShouldAllBe(row => row.AdvisoryFeeChargeId == null);
    }
}
