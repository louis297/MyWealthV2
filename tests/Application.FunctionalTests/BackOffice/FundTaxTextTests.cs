extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;
using BackOfficeHost::MyWealthV2.BackOffice.Components.Pages;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>The wording of the pricing errors, the tax and the limits of a managed fund (docs/backoffice/back-office-fund-tax.md).</summary>
public class FundTaxTextTests
{
    private static readonly DateOnly Day = new(2028, 3, 31);

    private static readonly ManagedFundItem Fund = new(Guid.Empty, Guid.Empty, "North Fund", "NZD", Day, null, null, "Open", null, null, []);

    private static readonly ValuationRunItem Run = new(Guid.Empty, new DateOnly(2028, 4, 5), "Scheduled", 0, 0, 0, 0);

    /// <summary>BO-T1, BO-T2: one count above 0 gives its own line and no other.</summary>
    [Test]
    public void TheLinesOfARun_AreThoseAboveZero()
    {
        foreach (var lines in new Func<ValuationRunItem, IReadOnlyList<string>>[] { FundTaxText.Dealt, FundTaxText.Attributed, FundTaxText.LimitChecks })
            lines(Run).ShouldBeEmpty();

        FundTaxText.Dealt(Run with { PricingErrorsApplied = 1 }).ShouldBe(["Pricing errors applied: 1"]);
        FundTaxText.Dealt(Run with { FundTaxLinesApplied = 2 }).ShouldBe(["Tax lines applied: 2"]);
        FundTaxText.Attributed(Run with { FundTaxQuartersWorkedOut = 3 }).ShouldBe(["Quarters worked out: 3"]);
        FundTaxText.Attributed(Run with { FundTaxQuartersHeld = 4 }).ShouldBe(["Quarters held: 4"]);
        FundTaxText.LimitChecks(Run with { FundLimitBreachesOpened = 5 }).ShouldBe(["Breaches opened: 5"]);
        FundTaxText.LimitChecks(Run with { FundLimitBreachesEnded = 6 }).ShouldBe(["Breaches ended: 6"]);
    }

    /// <summary>BO-T4.</summary>
    [Test]
    public void TheTaxSettings_AreWhatTheFirmStates()
    {
        FundTaxText.TaxSettings(Fund).ShouldBe("None");
        FundTaxText.TaxSettings(Fund with { MultiRatePieFrom = Day }).ShouldBe("The firm states a multi-rate PIE from 2028-03-31");
        FundTaxText.TaxSettings(Fund with { MultiRatePieFrom = Day, MultiRatePieTo = Day.AddDays(1) })
            .ShouldBe("The firm states a multi-rate PIE from 2028-03-31 through 2028-04-01");
    }

    /// <summary>BO-T5: <c>ended</c> is read before <c>state</c>.</summary>
    [Test]
    public void TheStateOfTheTaxSettings_IsEndedBeforeItIsInEffect()
    {
        FundTaxText.TaxState(new FundTaxSettingsItem("InEffect", true, null)).ShouldBe("Ended: the last PIE day has passed");
        FundTaxText.TaxState(new FundTaxSettingsItem("InEffect", false, null)).ShouldBe("In effect");
        FundTaxText.TaxState(new FundTaxSettingsItem("Pending", false, null)).ShouldBe("Pending: the first day has not come");
    }

    /// <summary>BO-T4.</summary>
    [Test]
    public void TheDaysOfAStep_AreTheirDay_OrSayThatNoneIsDoneYet()
    {
        var done = Fund with { IncomeThrough = Day, AttributedThrough = Day, LimitsCheckedThrough = Day, LatestFundUpdate = Day };

        FundTaxText.IncomeThrough(done).ShouldBe("2028-03-31");
        FundTaxText.IncomeThrough(Fund).ShouldBe("No income worked out yet");
        FundTaxText.AttributedThrough(done).ShouldBe("2028-03-31");
        FundTaxText.AttributedThrough(Fund).ShouldBe("Not attributed yet");
        FundTaxText.LimitsCheckedThrough(done).ShouldBe("2028-03-31");
        FundTaxText.LimitsCheckedThrough(Fund).ShouldBe("Not checked yet");
        FundTaxText.LatestFundUpdate(done).ShouldBe("Quarter end 2028-03-31");
        FundTaxText.LatestFundUpdate(Fund).ShouldBe("None released");
    }

    /// <summary>BO-T6.</summary>
    [Test]
    public void TheIncomeThatWaits_NamesItsDay() =>
        FundTaxText.IncomeWaits(new FundIncomeWaitItem(new DateOnly(2028, 4, 1), [])).ShouldBe(
            "The income of this fund waits at 2028-04-01. These Instruments have no FIF treatment for the tax year of that day. The platform works out no income of that day or of a later day until each has one. The fund is valued, priced and dealt in as before.");

    /// <summary>BO-T8: the eight reports of a managed fund, in the order of the table, and no other report.</summary>
    [Test]
    public void TheReportsThatAreNotGranted_AreThoseOfAManagedFund()
    {
        string[] codes =
        [
            "limit-breach-report", "fund-update", "fund-tax-return-report", "customer-fund-exit-notice", "customer-fund-tax-statement",
            "pricing-error-report", "customer-pricing-error-notice", "customer-unit-confirmation"
        ];
        ReportGrantItem Report(string code, bool granted, bool active = true) => new(Guid.NewGuid(), code, $"Name of {code}", "Customer", active, granted);

        FundTaxText.NotGranted([.. codes.Select(code => Report(code, false)), Report("customer-statement", false)]).ShouldBe(
            $"This firm has a managed fund and is not granted: {string.Join(", ", codes.Select(code => $"Name of {code}"))}. The platform makes a Unit Confirmation, a Pricing Error Notice and a Fund Exit Notice only while that report is granted. The firm can ask for the others only while they are granted.");
        FundTaxText.NotGranted([.. codes.Select(code => Report(code, true)), Report("customer-statement", false)]).ShouldBeNull();
        FundTaxText.NotGranted([Report("fund-update", false, active: false)]).ShouldBeNull("the platform has disabled it");
    }

    /// <summary>BO-T3.</summary>
    [Test]
    public void TheIncomeThatWaited_IsThatOfTheNewestRun()
    {
        var waited = Run with { FundsIncomeWaiting = 2 };

        FundTaxText.IncomeWaited([waited, Run]).ShouldBe(
            "Funds whose income waited in the newest run for an Instrument that has no FIF treatment for the tax year of the day: 2. The page of a fund, under Managed funds, names the Instruments.");
        FundTaxText.IncomeWaited([Run, waited]).ShouldBeNull();
        FundTaxText.IncomeWaited([]).ShouldBeNull();
    }
}
