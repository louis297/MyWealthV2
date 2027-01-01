extern alias BackOfficeHost;

using System.Text.RegularExpressions;
using BackOfficeHost::MyWealthV2.BackOffice;
using BackOfficeHost::MyWealthV2.BackOffice.Components.Pages;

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
    private static readonly Guid PendingFundId = Guid.Parse("5d0c1b7e-3a52-4f0e-9c1d-7b2e4a6f8c60");
    private static readonly Guid EndedFundId = Guid.Parse("5d0c1b7e-3a52-4f0e-9c1d-7b2e4a6f8c70");

    private static readonly Guid UnitConfirmationId = Guid.Parse("8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f31");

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

    /// <summary>BO-T8: the reports of a managed fund that the firm is not granted, under the table and in its order.</summary>
    [Test]
    public async Task Configuration_NamesTheReportsOfAManagedFund_ThatTheFirmIsNotGranted()
    {
        var grants = GrantSection(await GetLedgerPageAsync($"/tenants/{TaxTenantId}/config"));

        const string sentence =
            "This firm has a managed fund and is not granted: Fund Update, Unit Confirmation, Fund Exit Notice. The platform makes a Unit Confirmation, a Pricing Error Notice and a Fund Exit Notice only while that report is granted. The firm can ask for the others only while they are granted.";
        grants.IndexOf(sentence, StringComparison.Ordinal).ShouldBeGreaterThan(grants.IndexOf("</table>", StringComparison.Ordinal));
        ButtonLabels(grants).ShouldBe(["Disable", "Enable", "Enable", "Disable", "Enable", "Enable"]);
    }

    /// <summary>BO-T8: every report of a fund is granted, and a tenant with no fund.</summary>
    [Test]
    public async Task Configuration_WithEveryReportOfAFundGranted_OrWithNoFund_HasNoSentenceUnderTheGrants()
    {
        var granted = GrantSection(await GetLedgerPageAsync($"/tenants/{CaughtUpTenantId}/config"));
        var noFund = GrantSection(await GetLedgerPageAsync($"/tenants/{NoFundTenantId}/config"));

        granted.ShouldContain(">Fund Update<");
        noFund.ShouldContain(">Fund Update<");
        granted.ShouldNotContain("is not granted:");
        noFund.ShouldNotContain("is not granted:");
    }

    /// <summary>BO-T8: the sentence follows the list that is read again.</summary>
    [Test]
    public async Task Configuration_FollowsAnEnableAndADisable_InTheSentenceUnderTheGrants()
    {
        await using var page = await LivePage.OpenAsync<TenantConfig>(
            _factory.Services, new Dictionary<string, object?> { ["TenantId"] = TaxTenantId });

        await page.ClickAsync("data-report-grant", UnitConfirmationId.ToString(), "Enable");
        var enabled = GrantSection(await page.MarkupAsync());
        await page.ClickAsync("data-report-grant", UnitConfirmationId.ToString(), "Disable");
        var disabled = GrantSection(await page.MarkupAsync());

        enabled.ShouldContain("is not granted: Fund Update, Fund Exit Notice. The platform");
        disabled.ShouldContain("is not granted: Fund Update, Unit Confirmation, Fund Exit Notice. The platform");
    }

    /// <summary>The report grants of the configuration page: to the heading of the client money accounts.</summary>
    private static string GrantSection(string body) => ConfigSection(body, "Configuration", "Client money accounts");

    /// <summary>BO-T4, BO-T5: how far each step of a fund with a unit and tax settings has come.</summary>
    [Test]
    public async Task ManagedFund_ShowsItsState_BetweenItsAccountsAndItsBankAccounts_ReadOnly()
    {
        var body = await GetLedgerPageAsync($"/tenants/{TaxTenantId}/managed-funds/{GrowthFundId}");

        var state = StateSection(body);
        body.IndexOf(">State<", StringComparison.Ordinal).ShouldBeGreaterThan(body.IndexOf("data-managed-fund-account=", StringComparison.Ordinal));
        state.ShouldContain(
            "What the platform has worked out for this fund, and what waits for the firm. A TenantAdmin does this work in the Adviser Portal. Nothing can be changed here.");
        Fields(state).ShouldBe([
            ("Open pricing errors", "4"),
            ("Tax settings", "The firm states a multi-rate PIE from 2027-04-01"),
            ("State of the tax settings", "In effect"),
            ("Income through", "2028-03-31"),
            ("Attributed through", "2028-03-30"),
            ("Open fund tax quarters", "2"),
            ("Limits checked through", "2028-04-04"),
            ("Open limit breaches", "3"),
            ("Limit breaches not assessed", "1"),
            ("Latest fund update released", "Quarter end 2027-12-31")
        ]);
        state.ShouldNotContain("<button");
        state.ShouldNotContain("<input");
    }

    /// <summary>BO-T4, BO-T5: a fund for which no step has been done yet.</summary>
    [Test]
    public async Task ManagedFund_WhoseFirstPieDayHasNotCome_SaysWhatIsNotDoneYet()
    {
        var state = StateSection(await GetLedgerPageAsync($"/tenants/{TaxTenantId}/managed-funds/{PendingFundId}"));

        Fields(state).ShouldBe([
            ("Open pricing errors", "0"),
            ("Tax settings", "The firm states a multi-rate PIE from 2028-07-01"),
            ("State of the tax settings", "Pending: the first day has not come"),
            ("Income through", "No income worked out yet"),
            ("Attributed through", "Not attributed yet"),
            ("Open fund tax quarters", "0"),
            ("Limits checked through", "Not checked yet"),
            ("Open limit breaches", "0"),
            ("Limit breaches not assessed", "0"),
            ("Latest fund update released", "None released")
        ]);
    }

    /// <summary>BO-T4, BO-T5: the read still answers <c>InEffect</c> after the last PIE day.</summary>
    [Test]
    public async Task ManagedFund_WhoseLastPieDayHasPassed_SaysThatItsSettingsEnded()
    {
        var fields = Fields(StateSection(await GetLedgerPageAsync($"/tenants/{TaxTenantId}/managed-funds/{EndedFundId}")));

        fields.ShouldContain(("Tax settings", "The firm states a multi-rate PIE from 2027-04-01 through 2028-03-31"));
        fields.ShouldContain(("State of the tax settings", "Ended: the last PIE day has passed"));
    }

    /// <summary>BO-T4, BO-T5: a fund with no unit and no tax settings has no row of either, and the settings are not asked for.</summary>
    [Test]
    public async Task ManagedFund_WithNoUnitAndNoTaxSettings_HasTheRowsOfEveryFund_AndAsksForNoTaxSettings()
    {
        var state = StateSection(await GetLedgerPageAsync($"/tenants/{FundTenantId}/managed-funds/{CashFundId}"));

        Fields(state).ShouldBe([
            ("Tax settings", "None"),
            ("Open limit breaches", "0"),
            ("Limit breaches not assessed", "0"),
            ("Latest fund update released", "None released")
        ]);
        _api.FundTaxSettingsReads.ShouldNotContain(CashFundId);
    }

    /// <summary>BO-T5: the page stops at its sentence for a fund of another tenant.</summary>
    [Test]
    public async Task ManagedFund_OfAnotherTenant_HasNoState_AndItsTaxSettingsAreNotRead()
    {
        _api.FundTaxSettingsReads.Clear();

        var body = await GetLedgerPageAsync($"/tenants/{TenantId}/managed-funds/{GrowthFundId}");

        body.ShouldContain("This tenant has no such managed fund.");
        body.ShouldNotContain(">State<");
        _api.FundTaxSettingsReads.ShouldBeEmpty();
    }

    /// <summary>BO-T7: the settings were deleted after the fund was read.</summary>
    [Test]
    public async Task ManagedFund_WhoseTaxSettingsAreGone_ReadsAsAFundWithNone()
    {
        var body = await GetFundWithRefusedTaxSettingsAsync(
            new PlatformApiException(404, """{"title":"The specified resource was not found.","status":404}"""));

        Fields(StateSection(body)).ShouldBe([
            ("Open pricing errors", "4"),
            ("Tax settings", "None"),
            ("Limits checked through", "2028-04-04"),
            ("Open limit breaches", "3"),
            ("Limit breaches not assessed", "1"),
            ("Latest fund update released", "Quarter end 2027-12-31")
        ]);
        body.ShouldNotContain("specified resource");
        AssertTheRestOfTheFund(body);
    }

    /// <summary>BO-T7: any other failure takes nothing from the page but the row it is about.</summary>
    [Test]
    public async Task ManagedFund_WhoseTaxSettingsCannotBeRead_ShowsWhy_InThePlaceOfTheirState()
    {
        var body = await GetFundWithRefusedTaxSettingsAsync(
            new PlatformApiException(500, """{"title":"An error occurred while processing your request.","status":500}"""));

        var state = StateSection(body);
        Fields(state).Select(field => field.Label).ShouldBe([
            "Open pricing errors", "Tax settings", "Income through", "Attributed through", "Open fund tax quarters", "Limits checked through",
            "Open limit breaches", "Limit breaches not assessed", "Latest fund update released"
        ]);
        var sentence = state.IndexOf("An error occurred while processing your request.", StringComparison.Ordinal);
        sentence.ShouldBeGreaterThan(state.IndexOf(">Tax settings<", StringComparison.Ordinal));
        sentence.ShouldBeLessThan(state.IndexOf(">Income through<", StringComparison.Ordinal));
        AssertTheRestOfTheFund(body);
    }

    /// <summary>BO-T6: the day, the Instruments in the order of the read with a link to each, and where the treatment is written.</summary>
    [Test]
    public async Task ManagedFund_WhoseIncomeWaits_NamesTheInstruments_UnderItsState()
    {
        var state = StateSection(await GetLedgerPageAsync($"/tenants/{TaxTenantId}/managed-funds/{GrowthFundId}"));

        const string over =
            "The income of this fund waits at 2028-04-01. These Instruments have no FIF treatment for the tax year of that day. The platform works out no income of that day or of a later day until each has one. The fund is valued, priced and dealt in as before.";
        const string under =
            "Open an Instrument and add a line under \"FIF treatment\" for that tax year. The firm says which treatment applies; this page suggests none. The next valuation run takes the income up from that day.";
        Regex.IsMatch(state, $"mud-warning-text[^>]*>{Regex.Escape(over)}<").ShouldBeTrue("the sentence is in the warning colour");
        var waiting = state[state.IndexOf(over, StringComparison.Ordinal)..];
        Headers(waiting).ShouldBe(["Symbol", "Name"]);
        Cells(waiting, $"data-waiting-instrument=\"{SecondInstrumentId}\"").ShouldBe(["WDS", "Woodside Energy Group"]);
        Cells(waiting, $"data-waiting-instrument=\"{InstrumentId}\"").ShouldBe(["CBA", "Commonwealth Bank of Australia"]);
        Regex.Matches(waiting, "<a[^>]*href=\"([^\"]*)\"[^>]*>([^<]*)<").Select(link => (link.Groups[1].Value, link.Groups[2].Value)).ShouldBe(
            [($"/instruments/{SecondInstrumentId}", "WDS"), ($"/instruments/{InstrumentId}", "CBA")]);
        waiting.IndexOf(under, StringComparison.Ordinal).ShouldBeGreaterThan(waiting.IndexOf("</table>", StringComparison.Ordinal));
        state.IndexOf(over, StringComparison.Ordinal).ShouldBeGreaterThan(state.IndexOf(">Latest fund update released<", StringComparison.Ordinal));
    }

    /// <summary>BO-T6: an income that waits for nothing, settings that could not be read, and a fund with none.</summary>
    [Test]
    public async Task ManagedFund_WhoseIncomeDoesNotWait_SaysNothingOfIt()
    {
        var upToDate = await GetLedgerPageAsync($"/tenants/{TaxTenantId}/managed-funds/{EndedFundId}");
        var failed = await GetFundWithRefusedTaxSettingsAsync(new PlatformApiException(500, """{"title":"An error occurred."}"""));
        var none = await GetLedgerPageAsync($"/tenants/{FundTenantId}/managed-funds/{CashFundId}");

        foreach (var body in new[] { upToDate, failed, none })
        {
            body.ShouldContain(">State<");
            body.ShouldNotContain("The income of this fund waits");
            body.ShouldNotContain("data-waiting-instrument");
            body.ShouldNotContain("The firm says which treatment applies");
        }
    }

    private async Task<string> GetFundWithRefusedTaxSettingsAsync(PlatformApiException refusal)
    {
        _api.FundTaxSettingsRefusal = refusal;
        try
        {
            return await GetLedgerPageAsync($"/tenants/{TaxTenantId}/managed-funds/{GrowthFundId}");
        }
        finally
        {
            _api.FundTaxSettingsRefusal = null;
        }
    }

    /// <summary>What makes a fund usable: the fund, its accounts, and its bank and safekeeping accounts.</summary>
    private static void AssertTheRestOfTheFund(string body)
    {
        Fields(FundPart(body)).ShouldContain(("Name", "North Growth Fund"));
        FundPart(body).ShouldContain("North Growth Fund NZD");
        BankSection(body).ShouldContain($"data-fund-bank-account=\"{FundBankNzdId}\"");
        SafekeepingSection(body).ShouldContain($"data-fund-safekeeping-account=\"{FundCustodyUsdId}\"");
    }

    /// <summary>The section State of the page of a fund: to the heading of its bank accounts.</summary>
    private static string StateSection(string body) => ConfigSection(body, "State", "Fund bank accounts");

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

        /// <summary>The reports that a test granted and did not revoke.</summary>
        private HashSet<Guid> FundReportsGranted { get; } = [];

        /// <summary>Some reports of a managed fund, in an order of their own, with one that is no report of a fund and one that the
        /// platform has disabled. CaughtUpTenantId is granted all of them.</summary>
        private IReadOnlyList<ReportGrantItem>? FundReportGrants(Guid tenantId)
        {
            if (tenantId != TaxTenantId && tenantId != CaughtUpTenantId && tenantId != NoFundTenantId)
            {
                return null;
            }

            var all = tenantId == CaughtUpTenantId;
            return
            [
                new ReportGrantItem(ReportId, "customer-transactions", "Customer Transactions Report", "Customer", true, true),
                new ReportGrantItem(Guid.Parse("8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f30"), "fund-update", "Fund Update", "Firm", true, all),
                new ReportGrantItem(UnitConfirmationId, "customer-unit-confirmation", "Unit Confirmation", "Customer", true,
                    all || FundReportsGranted.Contains(UnitConfirmationId)),
                new ReportGrantItem(Guid.Parse("8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f32"), "pricing-error-report", "Pricing Error Report", "Firm", true, true),
                new ReportGrantItem(Guid.Parse("8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f33"), "limit-breach-report", "Limit Breach Report", "Firm", false, all),
                new ReportGrantItem(Guid.Parse("8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f34"), "customer-statement", "Customer Statement", "Customer", true, all),
                new ReportGrantItem(Guid.Parse("8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f35"), "customer-fund-exit-notice", "Fund Exit Notice", "Customer", true, all)
            ];
        }

        /// <summary>The id of each fund whose tax settings were asked for.</summary>
        public List<Guid> FundTaxSettingsReads { get; } = [];

        /// <summary>When set, the read of the tax settings of every fund is refused with it.</summary>
        public PlatformApiException? FundTaxSettingsRefusal { get; set; }

        public Task<FundTaxSettingsItem> GetFundTaxSettingsAsync(Guid fundId, CancellationToken cancellationToken = default)
        {
            FundTaxSettingsReads.Add(fundId);
            return FundTaxSettingsRefusal is not null
                ? throw FundTaxSettingsRefusal
                : Task.FromResult(new FundTaxSettingsItem(
                    fundId == PendingFundId ? "Pending" : "InEffect", fundId == EndedFundId, fundId == GrowthFundId ? IncomeWait : null));
        }

        /// <summary>The Instruments in an order that is neither that of their symbols nor that of their ids.</summary>
        private static readonly FundIncomeWaitItem IncomeWait = new(new DateOnly(2028, 4, 1),
        [
            new FundIncomeInstrumentItem(SecondInstrumentId, "WDS", "Woodside Energy Group"),
            new FundIncomeInstrumentItem(InstrumentId, "CBA", "Commonwealth Bank of Australia")
        ]);

        private static readonly ManagedFundItem GrowthFund = new(
            GrowthFundId, TaxTenantId, "North Growth Fund", "NZD", new DateOnly(2027, 2, 1), "Harbour Supervisors Limited",
            "Harbour Custody Nominees Limited", "Open", new DateOnly(2028, 4, 5),
            new ManagedFundUnitItem("NGF", new DateOnly(2028, 4, 4), new DateOnly(2028, 4, 5), new DateOnly(2028, 4, 4), 4),
            [new ManagedFundAccountItem(Guid.Parse("f1f1f1f1-0000-0000-0000-000000000003"), "NZD", "North Growth Fund NZD", "Open")],
            MultiRatePieFrom: new DateOnly(2027, 4, 1), IncomeThrough: new DateOnly(2028, 3, 31), AttributedThrough: new DateOnly(2028, 3, 30),
            OpenFundTaxQuarters: 2, LatestFundUpdate: new DateOnly(2027, 12, 31), LimitsCheckedThrough: new DateOnly(2028, 4, 4),
            OpenLimitBreaches: 3, UnassessedLimitBreaches: 1);

        private static readonly ManagedFundItem PendingFund = new(
            PendingFundId, TaxTenantId, "North Pending Fund", "NZD", new DateOnly(2028, 4, 1), null, null, "Open", new DateOnly(2028, 4, 5),
            new ManagedFundUnitItem("NPF", new DateOnly(2028, 4, 5), null, null), [], MultiRatePieFrom: new DateOnly(2028, 7, 1));

        private static readonly ManagedFundItem EndedFund = new(
            EndedFundId, TaxTenantId, "North Ended Fund", "NZD", new DateOnly(2027, 2, 1), null, null, "Open", new DateOnly(2028, 4, 5),
            new ManagedFundUnitItem("NEF", new DateOnly(2028, 4, 5), null, new DateOnly(2028, 4, 5)), [],
            MultiRatePieFrom: new DateOnly(2027, 4, 1), MultiRatePieTo: new DateOnly(2028, 3, 31), IncomeThrough: new DateOnly(2028, 3, 31));

        private static readonly ManagedFundItem IncomeFund = new(
            IncomeFundId, CaughtUpTenantId, "North Income Fund", "NZD", new DateOnly(2027, 2, 1), null, null, "Open", new DateOnly(2028, 4, 6),
            new ManagedFundUnitItem("NIF", new DateOnly(2028, 4, 6), null, new DateOnly(2028, 4, 6)), []);

        private static readonly IReadOnlyList<ManagedFundItem> TaxFunds = [GrowthFund, PendingFund, EndedFund, IncomeFund];
    }
}
