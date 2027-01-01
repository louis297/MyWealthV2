extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;
using BackOfficeHost::MyWealthV2.BackOffice.Components.Pages;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>The wording of the pricing errors, the tax and the limits of a managed fund (docs/backoffice/back-office-fund-tax.md).</summary>
public class FundTaxTextTests
{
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
