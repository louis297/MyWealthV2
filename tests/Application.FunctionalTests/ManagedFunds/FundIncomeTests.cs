using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Valuations;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundIncomeWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund income R7 to R27 (docs/features/fund-income.md): the valuation run stores what a fund earned on each day, once, in
/// order, and never again.</summary>
[Parallelizable]
public class FundIncomeTests : TestBase
{
    private static List<FundIncomeLine> Of(FundIncome income, params FundIncomeLineKind[] kinds) =>
        income.Lines.Where(line => kinds.Contains(line.Kind)).ToList();

    private static List<FundIncomeLine> Holdings(FundIncome income) => Of(income, FundIncomeLineKind.Holding);

    /// <summary>R7, R11, R17: a weekend day has a record, and a holding is read as it was at the end of the day before: one that is sold
    /// on Monday has its line for Monday, and one that comes in on Tuesday has none before Wednesday.</summary>
    [Test]
    public async Task EachDay_HasALineForEachHoldingUnderThePeriodicMethod_OnItsValueOfTheDayBefore()
    {
        var world = await FundIncomeWorld.CreateAsync();
        await SellAsync(world.Usd, world.Globex, 1_000m, 50.90m, FundValuationDb.At(Monday, 15));
        await world.HoldAsync(world.Usd, world.Globex, 10m, Tuesday);

        var run = await world.RunAsync(Wednesday);

        var stored = await world.StoredAsync();
        stored.Select(row => row.Date).ShouldBe([Friday, Saturday, Sunday, Monday, Tuesday, Wednesday]);
        stored.ShouldAllBe(row => row.TenantId == world.Fund.Tenant.Id && row.TaxYear == 2021 && row.DaysInTaxYear == 365 && row.Complete);
        stored.ShouldAllBe(row => row.ValuationRunId == run.Id && row.WorkedOutAt > DateTimeOffset.UtcNow.AddMinutes(-10));
        var valuations = await FundValuationDb.StoredAsync(world.FundId);
        stored.Select(row => row.FundValuationId).ShouldBe(valuations.Skip(1).Select(row => row.Id));
        stored.Select(row => string.Join(' ', Holdings(row).Select(line => $"{line.Quantity:0.##}:{line.Amount}"))).ShouldBe(
        [
            "2000:33.90410959 1000:11.30136986", "2000:34.08098630 1000:11.40558904", "2000:34.08098630 1000:11.40558904",
            "2000:34.08098630 1000:11.40558904", "2000:34.08876712", "2000:34.07178082 10:0.11470000"
        ]);
        stored.Select(row => row.AssessableIncome).ShouldBe([45.20547945m, 45.48657534m, 45.48657534m, 45.48657534m, 34.08876712m, 34.18648082m]);
        (await FundIncomeDb.IncomeThroughAsync(world.FundId)).ShouldBe(Wednesday);

        // Each line names the row it read, and the rate row of the valuation of the day before.
        var before = (await ValuationRunDb.StoredAsync(world.Usd)).Single(row => row.Date == Friday);
        var (acme, usd) = (await FundIncomeDb.InstrumentIdAsync(world.Acme), (await FundAccountHttp.FindAsync(world.Usd)).Id);
        var line = Holdings(stored[1])[0];
        (line.Status, line.Reason, line.AccountId, line.InstrumentId, line.Treatment)
            .ShouldBe((FundIncomeLineStatus.Income, null, usd, acme, FifTreatment.Attributing));
        line.StoredValuationLineId.ShouldBe(before.Lines.Single(row => row.InstrumentId == acme).Id);
        (line.Currency, line.SourceAmount, line.FxRate, line.FxDate, line.FxSource).ShouldBe(("USD", 150_600m, 1.652m, Friday, "Frankfurter"));
        (line.OpeningValue, line.FairDividendRate).ShouldBe((248_791.20m, 0.05m));
        stored.SelectMany(row => row.Lines).ShouldAllBe(row => row.AccountId == usd);
    }

    /// <summary>R4, R7, R27: no day before the day of the settings, and nothing for a fund that has none or whose day has not
    /// come.</summary>
    [Test]
    public async Task AFund_HasNoIncome_BeforeTheDayOfItsSettings()
    {
        var world = await FundIncomeWorld.CreateAsync(stated: false);

        await world.RunAsync(Saturday);
        (await world.StoredAsync()).ShouldBeEmpty();
        await FundIncomeHttp.StateAsync(world.Admin, world.FundId, FundChargeHttp.Today.AddDays(1));
        await world.RunAsync(Sunday);

        (await world.StoredAsync()).ShouldBeEmpty();
        (await FundIncomeDb.IncomeThroughAsync(world.FundId)).ShouldBeNull();
        (await FundValuationDb.ValuedThroughAsync(world.FundId)).ShouldBe(Sunday);
    }

    /// <summary>R27: the settings of a fund that is valued already are worked out from their day through the last valued one.</summary>
    [Test]
    public async Task TheFirstRun_WorksOutEveryDayOfTheSettings()
    {
        var world = await FundIncomeWorld.CreateAsync(stated: false);
        await world.RunAsync(Tuesday);
        await FundIncomeDb.StateAsync(world.FundId, Sunday);

        await world.RunAsync(Tuesday);

        (await world.StoredAsync()).Select(row => row.Date).ShouldBe([Sunday, Monday, Tuesday]);
    }

    /// <summary>R11: no fund valuation is stored of the day before the start day of the fund.</summary>
    [Test]
    public async Task TheStartDayOfAFund_HasNoHoldingLine()
    {
        var world = await FundIncomeWorld.CreateAsync(stated: false);
        await FundIncomeDb.StateAsync(world.FundId, Thursday);

        await world.RunAsync(Friday);

        var stored = await world.StoredAsync();
        stored.Select(row => (row.Date, row.Lines.Count, row.TaxableAmount, row.Complete)).ShouldBe([(Thursday, 0, 0m, true), (Friday, 2, 45.20547945m, true)]);
    }

    /// <summary>R21, R22, R28: nothing is stored from the day of an Instrument that nobody classified on, and the fund is valued and
    /// priced on. The read of the settings names what is missing.</summary>
    [Test]
    public async Task AFundThatHoldsAnInstrumentNobodyClassified_Waits_AndCatchesUp()
    {
        var world = await FundIncomeWorld.CreateAsync(unit: true);
        var newco = await AddInstrumentAsync(world.Fund, "NEWCO.SIM", "USD", treatment: null);
        await ValuationHttp.AddPriceAsync(newco, "USD", Friday, 12m);
        await world.HoldAsync(world.Usd, newco, 100m, Saturday);

        await world.RunAsync(Tuesday);

        (await world.StoredAsync()).Select(row => row.Date).ShouldBe([Friday, Saturday]);
        (await FundIncomeDb.IncomeThroughAsync(world.FundId)).ShouldBe(Saturday);
        (await FundValuationDb.ValuedThroughAsync(world.FundId)).ShouldBe(Tuesday);
        FundHttp.Text((await FundHttp.GetAsync(world.Admin, world.FundId)).GetProperty("unit"), "pricedThrough").ShouldBe("2021-03-09");
        foreach (var token in new[] { world.Admin, world.Fund.Officer, world.Fund.System })
        {
            var settings = await FundChargeHttp.GetAsync(token, FundIncomeHttp.SettingsPath(world.FundId));
            FundHttp.Text(settings, "incomeThrough").ShouldBe("2021-03-06");
            var waits = settings.GetProperty("waitingFor");
            waits.EnumerateObject().Select(field => field.Name).ShouldBe(["date", "instruments"]);
            FundHttp.Text(waits, "date").ShouldBe("2021-03-07");
            var instrument = waits.GetProperty("instruments").EnumerateArray().Single();
            instrument.EnumerateObject().Select(field => field.Name).ShouldBe(["instrumentId", "symbol", "name"]);
            (instrument.GetProperty("instrumentId").GetGuid(), FundHttp.Text(instrument, "symbol")).ShouldBe((newco, "NEWCO.SIM"));
        }

        await FundIncomeDb.ClassifyAsync(newco, (2021, FifTreatment.Attributing));
        await world.RunAsync(Tuesday);

        var stored = await world.StoredAsync();
        stored.Select(row => row.Date).ShouldBe([Friday, Saturday, Sunday, Monday, Tuesday]);
        stored.Select(row => Holdings(row).Count).ShouldBe([2, 2, 3, 3, 3]);
        (await FundChargeHttp.GetAsync(world.Admin, FundIncomeHttp.SettingsPath(world.FundId))).GetProperty("waitingFor").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    /// <summary>R21: an exemption stands for its own tax year, so the income of the fund waits on 1 April until somebody confirms
    /// it.</summary>
    [Test]
    public async Task AnExemptionOfTheYearBefore_HoldsTheIncomeOnTheFirstOfApril()
    {
        var world = await FundIncomeWorld.CreateAsync(stated: false);
        await FundIncomeDb.ClassifyAsync(world.Acme, (2021, FifTreatment.ExemptAsxListed));
        await FundIncomeDb.StateAsync(world.FundId, new DateOnly(2021, 3, 30));
        foreach (var (instrument, currency, price) in new[] { (world.Koru, "NZD", 10m), (world.Acme, "USD", 75m), (world.Globex, "USD", 50m) })
        {
            await ValuationHttp.AddPriceAsync(instrument, currency, new DateOnly(2021, 3, 29), price);
        }

        await ValuationHttp.AddRateAsync("USD", "NZD", new DateOnly(2021, 3, 29), 1.65m);
        await ValuationHttp.AddRateAsync("USD", "NZD", new DateOnly(2021, 4, 1), 1.65m);
        await world.RunAsync(new DateOnly(2021, 4, 2));

        (await FundIncomeDb.IncomeThroughAsync(world.FundId)).ShouldBe(new DateOnly(2021, 3, 31));
        var waits = (await FundChargeHttp.GetAsync(world.Admin, FundIncomeHttp.SettingsPath(world.FundId))).GetProperty("waitingFor");
        (FundHttp.Text(waits, "date"), FundHttp.Text(waits.GetProperty("instruments").EnumerateArray().Single(), "symbol"))
            .ShouldBe(("2021-04-01", "ACME.SIM"));

        await FundIncomeDb.ClassifyAsync(world.Acme, (2021, FifTreatment.ExemptAsxListed), (2022, FifTreatment.ExemptAsxListed));
        await world.RunAsync(new DateOnly(2021, 4, 2));

        var stored = await world.StoredAsync();
        stored.Select(row => (row.Date.Day, row.TaxYear, row.DaysInTaxYear)).ShouldBe([(30, 2021, 365), (31, 2021, 365), (1, 2022, 365), (2, 2022, 365)]);
        stored.ShouldAllBe(row => Holdings(row).Count == 1 && Holdings(row)[0].Quantity == 1_000m);
    }

    /// <summary>R10, R11, R20: a holding of a kind with no rule, one that the stored valuation left out, and one whose account has no rate
    /// row leave the day with a mark.</summary>
    [Test]
    public async Task AHoldingThatCannotBeWorkedOut_LeavesTheDayIncomplete()
    {
        var world = await FundIncomeWorld.CreateAsync();
        var fund = await AddInstrumentAsync(world.Fund, "OTHER.SIM", "USD", FifTreatment.ExemptOther);
        var unpriced = await AddInstrumentAsync(world.Fund, "SILENT.SIM", "USD", FifTreatment.Attributing);
        await ValuationHttp.AddPriceAsync(fund, "USD", Thursday, 20m);
        await world.HoldAsync(world.Usd, fund, 50m);
        await world.HoldAsync(world.Usd, unpriced, 7m);

        await world.RunAsync(Friday);

        var income = (await world.StoredAsync()).Single();
        (income.Complete, income.IncompleteLines, income.AssessableIncome).ShouldBe((false, 2, 45.20547945m));
        Holdings(income).Select(line => (line.Quantity, line.Status, line.Reason, line.SourceAmount, line.OpeningValue, line.Amount)).ShouldBe(
        [
            (2_000m, FundIncomeLineStatus.Income, null, 150_000m, 247_500m, 33.90410959m),
            (1_000m, FundIncomeLineStatus.Income, null, 50_000m, 82_500m, 11.30136986m),
            (50m, FundIncomeLineStatus.NotWorkedOut, FundIncomeLineReason.Treatment, 1_000m, 1_650m, null),
            (7m, FundIncomeLineStatus.NotWorkedOut, FundIncomeLineReason.NotValued, null, null, null)
        ]);
    }

    [Test]
    public async Task AHoldingOfAnAccountWithNoRateRow_HasNoRate()
    {
        var world = await FundIncomeWorld.CreateAsync();
        await FundIncomeDb.InDbAsync(async db =>
        {
            db.FxRates.RemoveRange(db.FxRates.Where(row => row.AsOfDate <= Thursday && row.BaseCurrency == "USD" && row.QuoteCurrency == "NZD"));
            return await db.SaveChangesAsync();
        });

        await world.RunAsync(Saturday);

        var stored = await world.StoredAsync();
        stored.Select(row => (row.Complete, row.IncompleteLines, row.AssessableIncome)).ShouldBe([(false, 2, 0m), (true, 0, 45.48657534m)]);
        Holdings(stored[0]).ShouldAllBe(line => line.Reason == FundIncomeLineReason.NoRate && line.FxRate == null && line.OpeningValue == null);
    }

    /// <summary>R9, R23, R24: a second run stores nothing twice, and what is learned later reaches no stored day.</summary>
    [Test]
    public async Task AStoredDay_IsNeverWorkedOutAgain()
    {
        var world = await FundIncomeWorld.CreateAsync();
        await world.RunAsync(Saturday);
        var before = await world.StoredAsync();
        await FundIncomeDb.ClassifyAsync(world.Acme, (2021, FifTreatment.ExemptOther));

        await world.RunAsync(Saturday);
        await world.RunAsync(Sunday);

        var after = await world.StoredAsync();
        after.Select(row => row.Date).ShouldBe([Friday, Saturday, Sunday]);
        after.Take(2).Select(row => (row.Id, row.ValuationRunId, row.TaxableAmount, row.Complete, row.Lines.Count))
            .ShouldBe(before.Select(row => (row.Id, row.ValuationRunId, row.TaxableAmount, row.Complete, row.Lines.Count)));
        Holdings(after[2])[0].Reason.ShouldBe(FundIncomeLineReason.Treatment);
    }

    /// <summary>The two-tenant fixture: a run works out the funds of its own Tenant only.</summary>
    [Test]
    public async Task ARun_LeavesTheFundOfAnotherTenantAsItIs()
    {
        var world = await FundIncomeWorld.CreateAsync();
        var other = await FundIncomeWorld.CreateAsync(name: "South Advisory", code: "south-advisory");
        await world.RunAsync(Friday);

        (await other.StoredAsync()).ShouldBeEmpty();
        await other.RunAsync(Friday);

        (await other.StoredAsync()).Single().Lines.ShouldAllBe(line => line.TenantId == other.Fund.Tenant.Id);
        (await world.StoredAsync()).Single().TenantId.ShouldBe(world.Fund.Tenant.Id);
        (await TenantHttp.Send(HttpMethod.Get, FundIncomeHttp.SettingsPath(world.FundId), other.Admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static List<FundIncomeLine> Dividends(FundIncome income) => Of(income, FundIncomeLineKind.Dividend);

    /// <summary>R12, R18, R19: a dividend is a line of its ex day, once, whether it is paid or not: income with its imputation credit,
    /// or not income when the periodic method covers the holding, and its foreign tax is a credit either way.</summary>
    [Test]
    public async Task ADividend_IsCountedOnItsExDay_AsItsTreatmentSays()
    {
        var world = await FundIncomeWorld.CreateAsync();
        await FundIncomeDb.ClassifyAsync(world.Globex, (2021, FifTreatment.ExemptAsxListed));
        var other = await AddInstrumentAsync(world.Fund, "OTHER.SIM", "USD", FifTreatment.ExemptOther);
        var entitlements = new List<long> { await FundIncomeDb.AddKoruDividendAsync(world.Nzd, world.Koru, Friday, FundValuationDb.At(Friday, 0)) };
        foreach (var instrument in new[] { world.Acme, world.Globex, other })
        {
            entitlements.Add(await FundDividends.InsertAsync(world.Usd, instrument, Wednesday, FundValuationDb.At(Wednesday, 0)));
        }

        await world.RunAsync(Wednesday);

        var stored = await world.StoredAsync();
        stored.Select(row => Dividends(row).Count).ShouldBe([1, 0, 0, 0, 0, 3]);
        stored.SelectMany(Dividends).Select(line => line.CorporateActionEntitlementId!.Value).ShouldBe(entitlements);
        stored.SelectMany(Dividends).Select(line => (line.Status, line.Reason, line.Treatment, line.SourceAmount, line.Amount)).ShouldBe(
        [
            (FundIncomeLineStatus.Income, null, FifTreatment.NotForeign, 4_050m, 4_050m),
            (FundIncomeLineStatus.NotIncome, FundIncomeLineReason.FairDividendRateMethod, FifTreatment.Attributing, 1_440m, 2_361.60m),
            (FundIncomeLineStatus.Income, null, FifTreatment.ExemptAsxListed, 1_440m, 2_361.60m),
            (FundIncomeLineStatus.NotWorkedOut, FundIncomeLineReason.Treatment, FifTreatment.ExemptOther, 1_440m, null)
        ]);
        stored.SelectMany(Dividends).Select(line => (line.ExDay, line.Currency, line.FxRate, line.FxDate, line.ImputationCredit, line.ForeignTax)).ShouldBe(
        [
            (Friday, "NZD", null, null, 1_050m, 0m), (Wednesday, "USD", 1.64m, Wednesday, 0m, 354.24m),
            (Wednesday, "USD", 1.64m, Wednesday, 0m, 354.24m), (Wednesday, "USD", 1.64m, Wednesday, 0m, 354.24m)
        ]);
        (stored[0].AssessableIncome, stored[0].ImputationCredits, stored[0].ForeignTaxCredits, stored[0].NotIncomeAmount).ShouldBe((4_083.90410959m, 1_050m, 0m, 0m));
        (stored[5].AssessableIncome, stored[5].ImputationCredits, stored[5].ForeignTaxCredits, stored[5].NotIncomeAmount)
            .ShouldBe((2_395.67178082m, 0m, 708.48m, 2_361.60m));
        (stored[5].Complete, stored[5].IncompleteLines).ShouldBe((false, 1));
    }

    /// <summary>R12, R24, dividends R49, R70: what was counted from a dividend stays when two people end it, and the dividend says what it
    /// was. One that no day counted before it was ended is never counted.</summary>
    [Test]
    public async Task ADividendThatWasEnded_KeepsWhatWasCounted_AndIsNeverCountedAfterwards()
    {
        var world = await FundIncomeWorld.CreateAsync();
        await FundIncomeDb.AddKoruDividendAsync(world.Nzd, world.Koru, Friday, FundValuationDb.At(Friday, 0));
        await FundDividends.InsertAsync(world.Usd, world.Acme, Saturday, FundValuationDb.At(Saturday, 0));
        await world.RunAsync(Saturday);
        var counted = await world.StoredAsync();
        await FundDividends.InsertAsync(world.Usd, world.Globex, Saturday, DateTimeOffset.UtcNow);

        foreach (var symbol in new[] { "KORU", "ACME.SIM", "GLOBEX.SIM" })
        {
            await CorporateActionHttp.EndAsync(world.Admin, world.Fund.SecondAdmin, (await DividendAsync(symbol)).GetProperty("id").GetGuid());
        }

        await world.RunAsync(Tuesday);

        var stored = await world.StoredAsync();
        stored.Select(row => Dividends(row).Count).ShouldBe([1, 1, 0, 0, 0]);
        stored.Take(2).Select(row => (row.Id, row.AssessableIncome, row.ImputationCredits, row.ForeignTaxCredits))
            .ShouldBe(counted.Select(row => (row.Id, row.AssessableIncome, row.ImputationCredits, row.ForeignTaxCredits)));
        (await IncomeAsync("KORU")).ShouldBe(("2021-03-05", 4_050m, 1_050m, 0m));
        // The periodic method covers the holding, so the dividend is not income; its foreign tax is a credit: 216.00 at 1.6520.
        (await IncomeAsync("ACME.SIM")).ShouldBe(("2021-03-06", 0m, 0m, 356.83m));
        (await IncomeAsync("GLOBEX.SIM")).ShouldBeNull();

        async Task<JsonElement> DividendAsync(string symbol) =>
            (await CorporateActionHttp.GetAsync(world.Admin, CorporateActionHttp.Root)).GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("instrument").GetProperty("symbol").GetString() == symbol);

        async Task<(string, decimal, decimal, decimal)?> IncomeAsync(string symbol)
        {
            var income = (await DividendAsync(symbol)).GetProperty("fundPayments").EnumerateArray().Single().GetProperty("income");
            return income.ValueKind == JsonValueKind.Null
                ? null
                : (income.GetProperty("date").GetString()!, income.GetProperty("amount").GetDecimal(),
                    income.GetProperty("imputationCredit").GetDecimal(), income.GetProperty("foreignTaxCredit").GetDecimal());
        }
    }

    /// <summary>R12, R24: one that a person entered after the day was stored is counted on the first day stored after it, and one that went
    /// ex before the first day of income, or that is not applied, on none.</summary>
    [Test]
    public async Task ADividendEnteredLate_IsCountedOnce_OnTheFirstDayStoredAfterIt()
    {
        var world = await FundIncomeWorld.CreateAsync();
        await FundIncomeDb.AddKoruDividendAsync(world.Nzd, world.Koru, Thursday, FundValuationDb.At(Thursday, 0));
        await world.RunAsync(Saturday);
        var late = await FundIncomeDb.AddKoruDividendAsync(world.Nzd, world.Koru, Friday, DateTimeOffset.UtcNow);
        await FundDividends.InsertAsync(world.Usd, world.Acme, Friday, DateTimeOffset.UtcNow, notApplied: EntitlementReason.NoHolding);
        await FundIncomeDb.AddKoruDividendAsync(world.Nzd, world.Koru, Thursday.AddDays(-1), DateTimeOffset.UtcNow);

        await world.RunAsync(Sunday);
        await world.RunAsync(Tuesday);

        var stored = await world.StoredAsync();
        stored.Select(row => Dividends(row).Count).ShouldBe([0, 0, 1, 0, 0]);
        var line = Dividends(stored[2]).Single();
        (line.CorporateActionEntitlementId, line.ExDay, line.Amount).ShouldBe((late, Friday, 4_050m));
    }

    /// <summary>R12, R21: the fund valuation of the day was stored before the dividend became effective, and the income of the day waited:
    /// the dividend is still counted on the first day whose fund valuation could count it.</summary>
    [Test]
    public async Task ADividendThatTheFundValuationOfTheDayCouldNotCount_IsOnALaterDay()
    {
        var world = await FundIncomeWorld.CreateAsync();
        await FundIncomeDb.ClassifyAsync(world.Globex);
        await world.RunAsync(Saturday);
        (await world.StoredAsync()).ShouldBeEmpty();
        await FundIncomeDb.AddKoruDividendAsync(world.Nzd, world.Koru, Friday, DateTimeOffset.UtcNow);
        await FundIncomeDb.ClassifyAsync(world.Globex, (2021, FifTreatment.Attributing));

        await world.RunAsync(Monday);

        (await world.StoredAsync()).Select(row => (row.Date, Dividends(row).Count)).ShouldBe([(Friday, 0), (Saturday, 0), (Sunday, 1), (Monday, 0)]);
    }

    /// <summary>R12, fund-limits R25: no day follows the last PIE day, so its income counts every dividend with an ex day through it, also one
    /// that became effective after the fund valuation of that day was stored.</summary>
    [Test]
    public async Task OnTheLastPieDay_EveryDividendThatNoDayHasCounted_IsCounted()
    {
        var world = await FundIncomeWorld.CreateAsync();
        await FundIncomeDb.EndAsync(world.FundId, Sunday);
        await FundIncomeDb.ClassifyAsync(world.Globex);
        await world.RunAsync(Monday);
        (await world.StoredAsync()).ShouldBeEmpty();
        var late = await FundIncomeDb.AddKoruDividendAsync(world.Nzd, world.Koru, Friday, DateTimeOffset.UtcNow);
        await FundIncomeDb.AddKoruDividendAsync(world.Nzd, world.Koru, Monday, DateTimeOffset.UtcNow);
        await FundDividends.InsertAsync(world.Usd, world.Acme, Friday, DateTimeOffset.UtcNow, notApplied: EntitlementReason.NoHolding);
        await FundIncomeDb.ClassifyAsync(world.Globex, (2021, FifTreatment.Attributing));

        await world.RunAsync(Tuesday);

        var stored = await world.StoredAsync();
        stored.Select(row => (row.Date, Dividends(row).Count)).ShouldBe([(Friday, 0), (Saturday, 0), (Sunday, 1)]);
        var line = Dividends(stored[2]).Single();
        (line.CorporateActionEntitlementId, line.ExDay, line.Amount).ShouldBe((late, Friday, 4_050m));
    }

    /// <summary>R12, R24, R28: a dividend that became known after the income of the last PIE day was stored changes nothing that is stored, and the
    /// read of the tax settings lists it.</summary>
    [Test]
    public async Task ADividendLearnedAfterTheLastPieDay_IsListed_AndCountedOnNoDay()
    {
        var world = await FundIncomeWorld.CreateAsync();
        await FundIncomeDb.EndAsync(world.FundId, Sunday);
        await FundIncomeDb.AddKoruDividendAsync(world.Nzd, world.Koru, Saturday, FundValuationDb.At(Saturday, 0));
        await world.RunAsync(Saturday);
        await FundIncomeDb.AddKoruDividendAsync(world.Nzd, world.Koru, Friday, DateTimeOffset.UtcNow);
        (await UncountedAsync()).ShouldBeEmpty();
        await world.RunAsync(Monday);
        (await UncountedAsync()).ShouldBeEmpty();
        await FundDividends.InsertAsync(world.Usd, world.Acme, Sunday, DateTimeOffset.UtcNow);
        await FundIncomeDb.AddKoruDividendAsync(world.Nzd, world.Koru, Sunday, DateTimeOffset.UtcNow);
        await FundIncomeDb.AddKoruDividendAsync(world.Nzd, world.Koru, Monday, DateTimeOffset.UtcNow);
        await FundIncomeDb.AddKoruDividendAsync(world.Nzd, world.Koru, Thursday, DateTimeOffset.UtcNow);
        await FundDividends.InsertAsync(world.Usd, world.Globex, Saturday, DateTimeOffset.UtcNow, notApplied: EntitlementReason.NoHolding);

        await world.RunAsync(Tuesday);

        (await world.StoredAsync()).Select(row => (row.Date, Dividends(row).Count)).ShouldBe([(Friday, 0), (Saturday, 1), (Sunday, 1)]);
        var uncounted = await UncountedAsync();
        uncounted.Select(row => (
                FundHttp.Text(row, "symbol"), FundHttp.Text(row, "exDay"), FundHttp.Text(row, "currency"), row.GetProperty("grossAmount").GetDecimal(),
                row.GetProperty("imputationCredit").GetDecimal(), row.GetProperty("foreignTax").GetDecimal()))
            .ShouldBe([("ACME.SIM", "2021-03-07", "USD", 1_440m, 0m, 216m), ("KORU", "2021-03-07", "NZD", 3_000m, 1_050m, 0m)]);
        uncounted.Select(row => (row.GetProperty("accountId").GetGuid(), row.GetProperty("instrumentId").GetGuid()))
            .ShouldBe([(world.Usd, world.Acme), (world.Nzd, world.Koru)]);
        var action = uncounted[1].GetProperty("corporateActionId").GetGuid();
        (await FundChargeHttp.GetAsync(world.Admin, $"/corporate-actions/{action}")).GetProperty("id").GetGuid().ShouldBe(action);

        async Task<List<JsonElement>> UncountedAsync() =>
            [.. (await FundChargeHttp.GetAsync(world.Admin, FundIncomeHttp.SettingsPath(world.FundId))).GetProperty("uncountedDividends").EnumerateArray()];
    }

    /// <summary>R17, R21: no rate row leaves a mark, and an Instrument that nobody classified holds the income, though the fund does not hold
    /// it at the start of the day.</summary>
    [Test]
    public async Task ADividend_NeedsARateAndATreatment()
    {
        var world = await FundIncomeWorld.CreateAsync();
        var sold = await AddInstrumentAsync(world.Fund, "NEWCO.SIM", "USD", treatment: null);
        await FundDividends.InsertAsync(world.Usd, world.Acme, Friday, FundValuationDb.At(Friday, 0));
        await FundDividends.InsertAsync(world.Usd, sold, Saturday, FundValuationDb.At(Saturday, 0));
        await FundIncomeDb.InDbAsync(async db =>
        {
            db.FxRates.RemoveRange(db.FxRates.Where(row => row.BaseCurrency == "USD" && row.QuoteCurrency == "NZD"));
            return await db.SaveChangesAsync();
        });

        await world.RunAsync(Saturday);

        var income = (await world.StoredAsync()).Single();
        var line = Dividends(income).Single();
        (income.Date, line.Status, line.Reason, line.SourceAmount).ShouldBe((Friday, FundIncomeLineStatus.NotWorkedOut, FundIncomeLineReason.NoRate, 1_440m));
        (line.Amount, line.ImputationCredit, line.ForeignTax, line.FxRate).ShouldBe((null, null, null, null));
        var waits = (await FundChargeHttp.GetAsync(world.Admin, FundIncomeHttp.SettingsPath(world.FundId))).GetProperty("waitingFor");
        (FundHttp.Text(waits, "date"), waits.GetProperty("instruments").EnumerateArray().Single().GetProperty("instrumentId").GetGuid())
            .ShouldBe(("2021-03-06", sold));
    }

    /// <summary>R13: the interest that was booked from the first to the last moment of the day, folded at the rate of the day; one that was
    /// reversed before the day is worked out has no line.</summary>
    [Test]
    public async Task InterestThatTheBankPaid_IsIncomeOfTheDayItIsBooked()
    {
        var world = await FundIncomeWorld.CreateAsync();
        var start = FundValuationDb.At(Friday, 0);
        await FundIncomeDb.AddInterestAsync(world.Nzd, 9m, start.AddTicks(-1));
        var first = await FundIncomeDb.AddInterestAsync(world.Nzd, 120.55m, start);
        var last = await FundIncomeDb.AddInterestAsync(world.Usd, 10.05m, start.AddDays(1).AddTicks(-1));
        var reversed = await FundIncomeDb.AddInterestAsync(world.Nzd, 7m, start.AddHours(3));
        await FundIncomeDb.SetReversedAsync(reversed);
        var monday = await FundIncomeDb.AddInterestAsync(world.Usd, 0.01m, FundValuationDb.At(Monday));

        await world.RunAsync(Monday);

        var stored = await world.StoredAsync();
        var lines = stored.SelectMany(row => Of(row, FundIncomeLineKind.Interest).Select(line => (row.Date, line))).ToList();
        lines.Select(row => (row.Date, row.line.TransactionId!.Value)).ShouldBe(
        [
            (Friday, await FundIncomeDb.TransactionIdAsync(first)), (Friday, await FundIncomeDb.TransactionIdAsync(last)),
            (Monday, await FundIncomeDb.TransactionIdAsync(monday))
        ]);
        lines.Select(row => (row.line.Status, row.line.Currency, row.line.SourceAmount, row.line.FxRate, row.line.Amount)).ShouldBe(
        [
            (FundIncomeLineStatus.Income, "NZD", 120.55m, null, 120.55m), (FundIncomeLineStatus.Income, "USD", 10.05m, 1.652m, 16.60m),
            (FundIncomeLineStatus.Income, "USD", 0.01m, 1.648m, 0.02m)
        ]);
        stored[0].AssessableIncome.ShouldBe(45.20547945m + 137.15m);
    }

    /// <summary>R14: the proceeds of a sale are no income, and the line says why; a sale that was reversed has none.</summary>
    [Test]
    public async Task TheProceedsOfASale_AreALineThatIsNotIncome()
    {
        var world = await FundIncomeWorld.CreateAsync();
        await FundIncomeDb.ClassifyAsync(world.Globex, (2021, FifTreatment.ExemptAsxListed));
        var other = await AddInstrumentAsync(world.Fund, "OTHER.SIM", "USD", FifTreatment.ExemptOther);
        await world.HoldAsync(world.Usd, other, 10m, Monday);
        var at = FundValuationDb.At(Monday, 15);
        await SellAsync(world.Usd, world.Acme, 100m, 75.50m, at);
        await SellAsync(world.Usd, world.Globex, 1_000m, 50.90m, at.AddMinutes(1));
        await SellAsync(world.Nzd, world.Koru, 3m, 10m, at.AddMinutes(2));
        await SellAsync(world.Usd, other, 10m, 20m, at.AddMinutes(3));
        await FundIncomeDb.SetReversedAsync(await SellAsync(world.Nzd, world.Koru, 5m, 10m, at.AddMinutes(4)));

        await world.RunAsync(Tuesday);

        var stored = await world.StoredAsync();
        stored.Select(row => Of(row, FundIncomeLineKind.Disposal).Count).ShouldBe([0, 0, 0, 4, 0]);
        Of(stored[3], FundIncomeLineKind.Disposal).Select(line => (line.Status, line.Reason, line.Treatment, line.SourceAmount, line.Amount)).ShouldBe(
        [
            (FundIncomeLineStatus.NotIncome, FundIncomeLineReason.FairDividendRateMethod, FifTreatment.Attributing, 7_550m, 12_442.40m),
            (FundIncomeLineStatus.NotIncome, FundIncomeLineReason.ExcludedShareProceeds, FifTreatment.ExemptAsxListed, 50_900m, 83_883.20m),
            (FundIncomeLineStatus.NotIncome, FundIncomeLineReason.ExcludedShareProceeds, FifTreatment.NotForeign, 30m, 30m),
            (FundIncomeLineStatus.NotWorkedOut, FundIncomeLineReason.Treatment, FifTreatment.ExemptOther, 200m, null)
        ]);
        (stored[3].NotIncomeAmount, stored[3].AssessableIncome, stored[3].Complete).ShouldBe((96_355.60m, 34.08098630m, false));
    }

    /// <summary>R21: an Instrument that came and went within one day is held at the start of none, and its sale holds the income.</summary>
    [Test]
    public async Task ASaleOfAnInstrumentNobodyClassified_HoldsTheIncome()
    {
        var world = await FundIncomeWorld.CreateAsync();
        var newco = await AddInstrumentAsync(world.Fund, "NEWCO.SIM", "USD", treatment: null);
        await world.HoldAsync(world.Usd, newco, 10m, Monday);
        await SellAsync(world.Usd, newco, 10m, 12m, FundValuationDb.At(Monday, 15));

        await world.RunAsync(Tuesday);
        (await FundIncomeDb.IncomeThroughAsync(world.FundId)).ShouldBe(Sunday);
        await FundIncomeDb.ClassifyAsync(newco, (2021, FifTreatment.NotForeign));
        await world.RunAsync(Tuesday);

        var stored = await world.StoredAsync();
        stored.Select(row => Of(row, FundIncomeLineKind.Disposal).Count).ShouldBe([0, 0, 0, 1, 0]);
    }

    /// <summary>R15 to R20: the week of §1.1, with every figure of the example; a holding amount is divided by the 365 days of tax year
    /// 2021. What has no line stays out: the cash that moved, the shares that came in, the change of a price.</summary>
    [Test]
    public async Task TheWeekOfTheExample_HasItsLinesAndItsTotals()
    {
        var world = await FundIncomeWorld.CreateAsync();
        await world.AddTheWeekAsync();

        await world.RunAsync(Wednesday);

        (await FundValuationDb.StoredAsync(world.FundId)).Where(row => row.Date == Friday || row.Date == Saturday || row.Date == Monday || row.Date == Wednesday)
            .Select(row => row.Assets).ShouldBe([1_098_572.00m, 1_098_410.00m, 1_099_105.00m, 1_097_300.00m]);
        var stored = await world.StoredAsync();
        stored.Select(row => string.Join(' ', row.Lines.Select(line => $"{line.Kind}={line.Amount:0.########}"))).ShouldBe(
        [
            "Holding=33.90410959 Holding=11.30136986 Dividend=4050 Interest=120.55 ManagementFee=30.09786301 Expense=20",
            "Holding=34.0809863 Holding=11.40558904 ManagementFee=30.09342466 Expense=20",
            "Holding=34.0809863 Holding=11.40558904 ManagementFee=30.09342466 Expense=20",
            "Holding=34.0809863 Holding=11.40558904 Disposal=83883.2 ManagementFee=30.11246575 Expense=20",
            $"Holding=34.08876712 ManagementFee={await FeeOfAsync(world, Tuesday):0.########} Expense=20",
            "Holding=34.07178082 Dividend=2361.6 ManagementFee=30.0630137 Expense=20"
        ]);
        var days = stored.Where(row => row.Date != Sunday && row.Date != Tuesday).ToList();
        days.Select(row => (row.AssessableIncome, row.Deductions, row.TaxableAmount)).ShouldBe(
        [
            (4_215.75547945m, 50.09786301m, 4_165.65761644m), (45.48657534m, 50.09342466m, -4.60684932m),
            (45.48657534m, 50.11246575m, -4.62589041m), (34.07178082m, 50.06301370m, -15.99123288m)
        ]);
        days.Select(row => (row.NotIncomeAmount, row.ImputationCredits, row.ForeignTaxCredits)).ShouldBe(
            [(0m, 1_050m, 0m), (0m, 0m, 0m), (83_883.20m, 0m, 0m), (2_361.60m, 0m, 354.24m)]);
        stored.ShouldAllBe(row => row.Complete && row.NetAmount == row.TaxableAmount);

        // R15: each deduction names the accrual row of the day, and no account.
        var accruals = (await FundChargeDb.AccrualsAsync(world.FundId)).Where(row => row.Date >= Friday).ToList();
        var deductions = stored.SelectMany(row => Of(row, FundIncomeLineKind.ManagementFee, FundIncomeLineKind.Expense)).ToList();
        deductions.Select(line => (line.FundChargeAccrualId, line.Amount)).ShouldBe(accruals.Select(row => ((long?)row.Id, (decimal?)row.Amount)));
        deductions.ShouldAllBe(line => line.Status == FundIncomeLineStatus.Deduction && line.AccountId == null && line.Currency == "NZD");
    }

    private static async Task<decimal> FeeOfAsync(FundIncomeWorld world, DateOnly day) =>
        (await FundChargeDb.AccrualsAsync(world.FundId, FundChargeKind.ManagementFee)).Single(row => row.Date == day).Amount;

    private static (int Days, int Incomplete, int Waiting) IncomeCounts(ValuationRun run) =>
        (run.FundIncomeDays, run.FundIncomeDaysIncomplete, run.FundsIncomeWaiting);

    /// <summary>R25, R26: a run counts the incomes it stored, those that are not complete and the funds whose income waits. The income is
    /// worked out also when the fund has no new day, and such a fund is not one that was processed.</summary>
    [Test]
    public async Task ARun_CountsTheIncomeItStored_AndTheFundsThatWait()
    {
        var world = await FundIncomeWorld.CreateAsync();
        var newco = await AddInstrumentAsync(world.Fund, "NEWCO.SIM", "USD", treatment: null);
        await world.HoldAsync(world.Usd, newco, 5m, Saturday);

        var first = await world.RunAsync(Monday);
        (IncomeCounts(first), first.FundsProcessed, first.FundsFailed, first.FundsWaiting).ShouldBe(((2, 0, 1), 1, 0, 0));
        var item = await FundChargeHttp.GetAsync(world.Admin, $"/valuation-runs/{first.PublicId}");
        new[] { "fundIncomeDays", "fundIncomeDaysIncomplete", "fundsIncomeWaiting" }.Select(field => item.GetProperty(field).GetInt32()).ShouldBe([2, 0, 1]);
        IncomeCounts(await world.RunAsync(Monday)).ShouldBe((0, 0, 1));

        // No price of it is stored, so each of its days has a holding that was not valued.
        await FundIncomeDb.ClassifyAsync(newco, (2021, FifTreatment.Attributing));
        var third = await world.RunAsync(Monday);
        (IncomeCounts(third), third.FundsProcessed, third.FundDaysValued).ShouldBe(((2, 2, 0), 0, 0));

        IncomeCounts(await world.RunAsync(Monday)).ShouldBe((0, 0, 0));
        (await world.StoredAsync()).Count.ShouldBe(4);
    }

    /// <summary>R25: a day that fails is rolled back and stops the income of its fund, and nothing else. The fund is counted as failed, also
    /// when the run had no day of it to value, and the next run starts at that day.</summary>
    [Test]
    public async Task ADayThatFails_StopsTheIncomeOfTheFund_AndTheNextRunStartsThere()
    {
        var world = await FundIncomeWorld.CreateAsync();
        await FundIncomeDb.AddInterestAsync(world.Usd, 10m, FundValuationDb.At(Sunday));

        var failed = await FundIncomeDb.RunFailingAsync(world.Fund.Tenant.Id, Monday, "USD", Sunday);

        (IncomeCounts(failed), failed.FundsProcessed, failed.FundsFailed, failed.FundDaysValued).ShouldBe(((2, 0, 0), 1, 1, 5));
        (await world.StoredAsync()).Select(row => row.Date).ShouldBe([Friday, Saturday]);
        (await FundIncomeDb.IncomeThroughAsync(world.FundId)).ShouldBe(Saturday);
        (await FundValuationDb.ValuedThroughAsync(world.FundId)).ShouldBe(Monday);

        var again = await FundIncomeDb.RunFailingAsync(world.Fund.Tenant.Id, Monday, "USD", Sunday);
        (IncomeCounts(again), again.FundsProcessed, again.FundsFailed, again.FundDaysValued).ShouldBe(((0, 0, 0), 1, 1, 0));

        var next = await world.RunAsync(Monday);
        (IncomeCounts(next), next.FundsProcessed, next.FundsFailed).ShouldBe(((2, 0, 0), 0, 0));
        (await world.StoredAsync()).Select(row => row.Date).ShouldBe([Friday, Saturday, Sunday, Monday]);
    }
}
