extern alias BackOfficeHost;

using System.Text.RegularExpressions;
using BackOfficeHost::MyWealthV2.BackOffice;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>What the Back Office shows of the pricing errors, the tax and the limits of a managed fund
/// (docs/backoffice/back-office-fund-tax.md). TaxTenantId has the North Growth Fund, whose income waits for two Instruments.</summary>
public partial class BackOfficePageTests
{
    private static readonly Guid TaxTenantId = Guid.Parse("f0f0f0f0-0000-0000-0000-000000000004");
    private static readonly Guid CaughtUpTenantId = Guid.Parse("f0f0f0f0-0000-0000-0000-000000000005");
    private static readonly Guid NoFundTenantId = Guid.Parse("f0f0f0f0-0000-0000-0000-000000000006");
    private static readonly Guid TaxRunId = Guid.Parse("acacacac-0000-0000-0000-0000000000f3");
    private static readonly Guid PlainRunId = Guid.Parse("acacacac-0000-0000-0000-0000000000f4");
    private static readonly Guid GrowthFundId = Guid.Parse("5d0c1b7e-3a52-4f0e-9c1d-7b2e4a6f8c40");
    private static readonly Guid IncomeFundId = Guid.Parse("5d0c1b7e-3a52-4f0e-9c1d-7b2e4a6f8c50");

    private const string IncomeWaitedSentence =
        "Funds whose income waited in the newest run for an Instrument that has no FIF treatment for the tax year of the day: ";

    /// <summary>BO-T1: a column for the income, the attribution and the limit step, with a line only above 0.</summary>
    [Test]
    public async Task Configuration_ShowsTheIncomeTheAttributionAndTheLimitsOfARun_AfterTheFeePayments()
    {
        var section = RunSection(await GetLedgerPageAsync($"/tenants/{TaxTenantId}/config"));

        Headers(section).Skip(11).ShouldBe(["Fee payments", "Income days", "Days attributed", "Limit checks"]);
        Cells(section, $"data-valuation-run=\"{TaxRunId}\"").Skip(12).ShouldBe([
            "22 23 incomplete Funds waiting: 24",
            "25 Quarters worked out: 26 Quarters held: 27",
            "29 Breaches opened: 30 Breaches ended: 31"
        ]);
        Cells(section, $"data-valuation-run=\"{PlainRunId}\"").Skip(12).ShouldBe(["0", "0", "0"]);
    }

    /// <summary>BO-T1: the one new count that a SystemAdmin can act on is in the warning colour, and no other has a colour.</summary>
    [Test]
    public async Task Configuration_HasOnlyTheWaitingFundsOfTheNewCounts_InTheWarningColour()
    {
        var section = RunSection(await GetLedgerPageAsync($"/tenants/{TaxTenantId}/config"));

        var row = Regex.Match(section, $"<tr data-valuation-run=\"{TaxRunId}\".*?</tr>", RegexOptions.Singleline).Value;
        Regex.Matches(row, "<div class=\"([^\"]*)\">([^<]*)<").Select(match => (match.Groups[1].Value, match.Groups[2].Value))
            .ShouldBe([("mud-warning-text", "Funds waiting: 24")]);
    }

    /// <summary>BO-T2: what the dealing step applied, each only above 0.</summary>
    [Test]
    public async Task Configuration_ShowsThePricingErrorsAndTheTaxLinesThatARunApplied_UnderDealt()
    {
        var section = RunSection(await GetLedgerPageAsync($"/tenants/{TaxTenantId}/config"));

        Headers(section)[10].ShouldBe("Dealt");
        Cells(section, $"data-valuation-run=\"{TaxRunId}\"")[10].ShouldBe("20 Pricing errors applied: 21 Tax lines applied: 28");
        Cells(section, $"data-valuation-run=\"{PlainRunId}\"")[10].ShouldBe("0");
    }

    /// <summary>BO-T2, BO-T3: a tenant with no fund has nothing of the cut, whatever its runs count.</summary>
    [Test]
    public async Task Configuration_WithNoManagedFund_HasNothingOfTheTaxAndTheLimitsOfAFund()
    {
        var section = RunSection(await GetLedgerPageAsync($"/tenants/{NoFundTenantId}/config"));

        Headers(section).ShouldBe(["Through", "Trigger", "Accounts", "Failed", "Days stored", "Incomplete"]);
        Cells(section, $"data-valuation-run=\"{TaxRunId}\"").Count.ShouldBe(6);
        section.ShouldNotContain(IncomeWaitedSentence);
    }

    /// <summary>BO-T3: the count of the newest run, and where the Instruments are named.</summary>
    [Test]
    public async Task Configuration_SaysThatTheIncomeOfAFundWaitedInTheNewestRun_UnderTheValuationRuns()
    {
        var section = RunSection(await GetLedgerPageAsync($"/tenants/{TaxTenantId}/config"));
        var caughtUp = RunSection(await GetLedgerPageAsync($"/tenants/{CaughtUpTenantId}/config"));

        const string sentence = IncomeWaitedSentence + "24. The page of a fund, under Managed funds, names the Instruments.";
        section.ShouldContain(sentence);
        var held = section.IndexOf("The unit price of North Growth Fund is held", StringComparison.Ordinal);
        held.ShouldBeGreaterThan(section.IndexOf("</table>", StringComparison.Ordinal));
        section.IndexOf(sentence, StringComparison.Ordinal).ShouldBeInRange(held, section.IndexOf(">Run through a date<", StringComparison.Ordinal));
        caughtUp.ShouldContain("Funds waiting: 24", customMessage: "an older run waited");
        caughtUp.ShouldNotContain(IncomeWaitedSentence, customMessage: "the newest run did not");
    }

    private static string RunSection(string body) => ConfigSection(body, "Valuation runs", "Advisory fee runs");

    private sealed partial class StubApi
    {
        /// <summary>A run with every new count above 0 and one with none. The newest is the first, and for CaughtUpTenantId the second.</summary>
        private static IReadOnlyList<ValuationRunItem>? FundTaxRuns(Guid tenantId)
        {
            var busy = new ValuationRunItem(TaxRunId, new DateOnly(2028, 4, 5), "Scheduled", 5, 0, 5, 0, FundsProcessed: 2, FundDaysValued: 2,
                UnitPricesPublished: 2, InstructionsDealt: 20, FundChargePayments: 1, PricingErrorsApplied: 21, FundIncomeDays: 22,
                FundIncomeDaysIncomplete: 23, FundsIncomeWaiting: 24, FundAttributionDays: 25, FundTaxQuartersWorkedOut: 26,
                FundTaxQuartersHeld: 27, FundTaxLinesApplied: 28, FundLimitChecks: 29, FundLimitBreachesOpened: 30, FundLimitBreachesEnded: 31);
            var plain = new ValuationRunItem(PlainRunId, new DateOnly(2028, 4, 4), "Scheduled", 5, 0, 5, 0, FundsProcessed: 2, FundDaysValued: 2);
            return tenantId == TaxTenantId || tenantId == NoFundTenantId ? [busy, plain]
                : tenantId == CaughtUpTenantId ? [plain with { ThroughDate = new DateOnly(2028, 4, 6) }, busy]
                : null;
        }

        private static readonly ManagedFundItem GrowthFund = new(
            GrowthFundId, TaxTenantId, "North Growth Fund", "NZD", new DateOnly(2027, 2, 1), "Harbour Supervisors Limited",
            "Harbour Custody Nominees Limited", "Open", new DateOnly(2028, 4, 5),
            new ManagedFundUnitItem("NGF", new DateOnly(2028, 4, 4), new DateOnly(2028, 4, 5), new DateOnly(2028, 4, 4)),
            [new ManagedFundAccountItem(Guid.Parse("f1f1f1f1-0000-0000-0000-000000000003"), "NZD", "North Growth Fund NZD", "Open")]);

        private static readonly ManagedFundItem IncomeFund = new(
            IncomeFundId, CaughtUpTenantId, "North Income Fund", "NZD", new DateOnly(2027, 2, 1), null, null, "Open", new DateOnly(2028, 4, 6),
            new ManagedFundUnitItem("NIF", new DateOnly(2028, 4, 6), null, new DateOnly(2028, 4, 6)), []);

        private static readonly IReadOnlyList<ManagedFundItem> TaxFunds = [GrowthFund, IncomeFund];
    }
}
