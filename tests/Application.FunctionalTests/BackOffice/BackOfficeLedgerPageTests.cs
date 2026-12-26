extern alias BackOfficeHost;

using System.Net;
using System.Text.RegularExpressions;
using BackOfficeHost::MyWealthV2.BackOffice;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>The Ledger check, Ledger replays and record pages (docs/backoffice/back-office-ledger.md). The holdings are
/// those of ledger-check §1.1 and ledger-replay §1.1: E1 with AAA and E2 with BBB differ, E3 with CCC has a fault and its
/// cash was below 0, E4 with DDD has no Holdings row; E5 is a Custodial account with a fault.</summary>
public partial class BackOfficePageTests
{
    private static readonly Guid AgreeTenantId = Guid.Parse("c1c1c1c1-0000-0000-0000-000000000002");
    private static readonly Guid NoCashTenantId = Guid.Parse("c1c1c1c1-0000-0000-0000-000000000003");
    private static readonly Guid FaultOnlyTenantId = Guid.Parse("c1c1c1c1-0000-0000-0000-000000000004");

    private static readonly LedgerAccountRef E1 = Account(1, "E1", "External");
    private static readonly LedgerAccountRef E2 = Account(2, "E2", "External");
    private static readonly LedgerAccountRef E3 = Account(3, "E3", "External");
    private static readonly LedgerAccountRef E4 = Account(4, "E4", "External");
    private static readonly LedgerAccountRef E5 = Account(5, "E5", "Custodial");
    private static readonly LedgerInstrumentRef Aaa = Instrument(1, "AAA", "Alpha");
    private static readonly LedgerInstrumentRef Bbb = Instrument(2, "BBB", "Bravo");
    private static readonly LedgerInstrumentRef Ccc = Instrument(3, "CCC", "Charlie");
    private static readonly LedgerInstrumentRef Ddd = Instrument(4, "DDD", "Delta");
    private static readonly LedgerInstrumentRef Eee = Instrument(5, "EEE", "Echo");
    private static readonly Guid FaultTransactionId = Guid.Parse("dededede-0000-0000-0000-000000000003");
    private static readonly Guid CashTransactionId = Guid.Parse("dededede-0000-0000-0000-0000000000c3");

    [Test]
    public async Task LedgerCheck_OnOpen_ReadsTheTenantAndTheWholeCheck_AndShowsTheHead()
    {
        var checksBefore = _api.LedgerChecks.Count;
        var tenantsBefore = _api.TenantReads.Count;

        var body = await GetLedgerPageAsync($"/tenants/{TenantId}/ledger-check");

        _api.LedgerChecks.Skip(checksBefore).ShouldAllBe(call => call.TenantId == TenantId && call.AccountId == null);
        _api.LedgerChecks.Count.ShouldBeGreaterThan(checksBefore);
        _api.TenantReads.Skip(tenantsBefore).ShouldContain(TenantId);
        body.ShouldContain("Ledger check");
        body.ShouldContain("North Advisory");
        body.ShouldContain("Whole tenant");
        body.ShouldContain("Read 2026-11-29 02:10 UTC. 4 holdings and 4 accounts walked.");
        body.ShouldContain($"href=\"/tenants/{TenantId}\"");
        Regex.IsMatch(body, $"<a[^>]*href=\"/tenants/{TenantId}/ledger-replays\"[^>]*>.*?Ledger replays", RegexOptions.Singleline)
            .ShouldBeTrue("a Ledger replays link");
        Regex.IsMatch(body, $"<a[^>]*href=\"/tenants/{TenantId}/ledger-check\"[^>]*>.*?Check again", RegexOptions.Singleline)
            .ShouldBeTrue("Check again is the page's own address");
        body.ShouldNotContain("The ledger agrees");
    }

    [Test]
    public async Task LedgerCheck_ThatAgrees_SaysSo_WithNoTableAndNoRepair()
    {
        var body = await GetLedgerPageAsync($"/tenants/{AgreeTenantId}/ledger-check");

        body.ShouldContain("The ledger agrees: no holding differs and no cash balance was below 0.");
        body.ShouldContain("Read 2026-11-29 02:10 UTC. 3 holdings and 2 accounts walked.");
        body.ShouldNotContain("<table");
        body.ShouldNotContain("Repair");
    }

    [Test]
    public async Task LedgerCheck_ListsTheHoldingsInTheOrderOfTheAnswer_InOneGroupPerAccount_WithTheColumns()
    {
        var body = await GetLedgerPageAsync($"/tenants/{TenantId}/ledger-check");

        var groups = new[] { E1, E2, E3, E4, E5 }.Select(account => body.IndexOf(Group(account), StringComparison.Ordinal)).ToList();
        groups.ShouldAllBe(index => index >= 0);
        groups.ShouldBeInOrder();
        foreach (var header in new[] { "Instrument", "Status", "Stored", "Holdings row", "Walk", "Difference", "Legs that differ" })
        {
            body.ShouldContain($"<th>{header}</th>");
        }

        var e2 = GroupMarkup(body, E2);
        e2.ShouldContain("E2");
        e2.ShouldContain("External");
        e2.ShouldContain("USD");
        e2.ShouldContain(E2.Id.ToString());

        var aaa = HoldingRow(body, E1, Aaa);
        aaa.ShouldContain("AAA");
        aaa.ShouldContain("Alpha");
        aaa.ShouldContain("Cost differs");
        aaa.ShouldNotContain("Holdings row differs from the legs");
        aaa.ShouldContain("<td>230 / 1581.25 USD</td>");
        aaa.ShouldContain("<td>230 / 1495.00 USD</td>");
        aaa.ShouldContain("86.25 USD too high");
        Regex.IsMatch(aaa, "<td>1</td>").ShouldBeTrue("one leg differs");

        var bbb = HoldingRow(body, E2, Bbb);
        bbb.ShouldContain("Cost differs");
        bbb.ShouldContain("Holdings row differs from the legs");
        Regex.IsMatch(bbb, "<td[^>]*mud-error-text[^>]*>160 / 2080.00 USD</td>").ShouldBeTrue("the row figure is marked");
        bbb.ShouldContain("450.00 USD too low");

        var ddd = HoldingRow(body, E4, Ddd);
        Regex.IsMatch(ddd, "<td[^>]*mud-error-text[^>]*>No row</td>").ShouldBeTrue("a missing row reads No row, marked");
        ddd.ShouldContain("Holdings row differs from the legs");
        ddd.ShouldNotContain("Cost differs");
        ddd.ShouldContain("0.00 USD");
    }

    [Test]
    public async Task LedgerCheck_AHoldingWithAFault_ReadsTheFault_TheUnknownWalkAndWhatTheFirmMustDo()
    {
        var body = await GetLedgerPageAsync($"/tenants/{TenantId}/ledger-check");

        var ccc = HoldingRow(body, E3, Ccc);
        Regex.IsMatch(ccc, "mud-error-text[^>]*>Fault at step 1: A sale or a transfer out with nothing held<")
            .ShouldBeTrue("the fault is in red");
        ccc.ShouldContain("<td>30 / Not known</td>");
        ccc.ShouldContain("<td>—</td>");
        var e3 = GroupMarkup(body, E3);
        e3.ShouldContain(
            "A ledger repair cannot rebuild this holding. The firm corrects the history first: it reverses the transaction at the fault, or enters the one that is missing before it.");

        var e5 = GroupMarkup(body, E5);
        e5.ShouldContain("Fault at step 2: The cost is below 0");
        e5.ShouldContain("A ledger repair cannot rebuild this holding. A fault on a Custodial account is not expected. Report it.");
        e5.ShouldNotContain("The firm corrects the history first");
    }

    [Test]
    public async Task LedgerCheck_EachHolding_HasEveryStep_ClosedUntilOpened_WithItsMarks()
    {
        var body = await GetLedgerPageAsync($"/tenants/{TenantId}/ledger-check");

        foreach (var header in new[] { "Step", "Booked", "Type", "Transaction", "Quantity", "Stored cost", "Should carry", "Quantity after", "Cost after", "Note" })
        {
            body.ShouldContain($"<th>{header}</th>");
        }

        var aaa = Steps(body, E1, Aaa);
        aaa.ShouldStartWith("<details");
        aaa.ShouldNotContain(" open");
        Regex.Matches(aaa, "<tr data-ledger-step=").Count.ShouldBe(2);
        var sale = Step(aaa, 2);
        sale.ShouldContain("<td>2</td>");
        sale.ShouldContain("2026-03-10 01:00 UTC");
        sale.ShouldContain("<td>Sell</td>");
        sale.ShouldContain(AaaSaleId.ToString());
        sale.ShouldContain("<td>-40</td>");
        sale.ShouldContain("<td>-173.75 USD</td>");
        sale.ShouldContain("<td>-260.00 USD</td>");
        sale.ShouldContain("<td>230</td>");
        sale.ShouldContain("<td>1495.00 USD</td>");
        sale.ShouldContain("Differs");
        Step(aaa, 1).ShouldNotContain("Differs");
        aaa.ShouldNotContain("left out of the walk");

        var ccc = Steps(body, E3, Ccc);
        var fault = Step(ccc, 1);
        fault.ShouldContain("Fault");
        fault.ShouldContain("<td>—</td>");
        Step(ccc, 2).ShouldNotContain(">Fault<");

        Steps(body, E2, Bbb).ShouldContain("2 legs of a reversed transaction and its reversal are left out of the walk.");
    }

    [Test]
    public async Task LedgerCheck_CashBelowZero_ListsEachAccountWithItsFirstStepBelowZero()
    {
        var body = await GetLedgerPageAsync($"/tenants/{TenantId}/ledger-check");

        var cash = CashSection(body);
        foreach (var header in new[] { "Account", "Balance now", "First step below 0", "Amount", "Balance after", "Note" })
        {
            cash.ShouldContain($"<th>{header}</th>");
        }

        var row = Regex.Match(cash, $"<tr data-ledger-cash=\"{E3.Id}\".*?</tr>", RegexOptions.Singleline).Value;
        row.ShouldContain("E3");
        row.ShouldContain("External");
        row.ShouldContain(E3.Id.ToString());
        row.ShouldContain("<td>-400.00 USD</td>");
        row.ShouldContain("2026-06-02 01:00 UTC");
        row.ShouldContain("Buy");
        row.ShouldContain(CashTransactionId.ToString());
        row.ShouldContain("<td>-600.00 USD</td>");
        Regex.IsMatch(row, "<td[^>]*mud-error-text[^>]*>-400.00 USD</td>").ShouldBeTrue("the balance after is in red");
        cash.ShouldContain(
            "A ledger repair does not change cash. The firm corrects the history, for example by entering the deposit that is missing before that step.");

        var none = CashSection(await GetLedgerPageAsync($"/tenants/{NoCashTenantId}/ledger-check"));
        none.ShouldContain("No cash balance was below 0.");
        none.ShouldNotContain("<table");
    }

    [Test]
    public async Task LedgerCheck_OfOneAccount_SendsTheAccountId_ShowsTheScope_AndLinksBackToTheWholeTenant()
    {
        var checksBefore = _api.LedgerChecks.Count;

        var body = await GetLedgerPageAsync($"/tenants/{TenantId}/ledger-check?accountId={E2.Id}");

        _api.LedgerChecks.Skip(checksBefore).ShouldAllBe(call => call.TenantId == TenantId && call.AccountId == E2.Id);
        body.ShouldContain("Account E2 only");
        Regex.IsMatch(body, $"<a[^>]*href=\"/tenants/{TenantId}/ledger-check\"[^>]*>.*?Whole tenant", RegexOptions.Singleline)
            .ShouldBeTrue("a link back to the whole tenant");
        Regex.IsMatch(body, $"<a[^>]*href=\"/tenants/{TenantId}/ledger-check\\?accountId={E2.Id}\"[^>]*>.*?Check again", RegexOptions.Singleline)
            .ShouldBeTrue("Check again keeps the scope");
        body.ShouldContain(Group(E2));
        body.ShouldNotContain(Group(E1));
    }

    [Test]
    public async Task LedgerCheck_EachGroupHeading_LinksToTheCheckOfItsAccount()
    {
        var body = await GetLedgerPageAsync($"/tenants/{TenantId}/ledger-check");

        foreach (var account in new[] { E1, E2, E3, E4, E5 })
        {
            Regex.IsMatch(
                    GroupMarkup(body, account),
                    $"<a[^>]*href=\"/tenants/{TenantId}/ledger-check\\?accountId={account.Id}\"[^>]*>.*?Only this account",
                    RegexOptions.Singleline)
                .ShouldBeTrue($"Only this account for {account.Name}");
        }
    }

    [Test]
    public async Task LedgerCheck_WithAnAccountIdThatIsNotAGuid_ChecksTheWholeTenant()
    {
        var checksBefore = _api.LedgerChecks.Count;

        var body = await GetLedgerPageAsync($"/tenants/{TenantId}/ledger-check?accountId=not-a-guid");

        _api.LedgerChecks.Skip(checksBefore).ShouldAllBe(call => call.AccountId == null);
        body.ShouldContain("Whole tenant");
        body.ShouldNotContain(" only");
    }

    [Test]
    public async Task LedgerCheck_ThatIsNotFound_SaysSo()
    {
        var body = await GetLedgerPageAsync($"/tenants/{MissingTenantId}/ledger-check");

        body.ShouldContain("The tenant or the account was not found.");
        body.ShouldNotContain("specified resource");
    }

    [Test]
    public async Task LedgerCheck_WithACloseDate_ShowsIt_AndMarksWhatIsBookedInTheClosedPeriod()
    {
        var body = await GetLedgerPageAsync($"/tenants/{ClosedTenantId}/ledger-check");

        body.ShouldContain(
            "Closed through 2026-03-31 UTC. A ledger repair is not stopped by the close date: a sale in the closed period whose stored cost already differs is restated too.");
        // The fault of CCC is booked at 2026-03-31T23:59:59Z, that of EEE at 2026-04-01T00:00:00Z.
        GroupMarkup(body, E3).ShouldContain(
            "The fault is in the closed period (closed through 2026-03-31 UTC). It cannot be corrected until a firm administrator moves the close date back.");
        GroupMarkup(body, E5).ShouldNotContain("The fault is in the closed period");
        var cash = CashSection(body);
        Regex.Match(cash, $"<tr data-ledger-cash=\"{E3.Id}\".*?</tr>", RegexOptions.Singleline).Value
            .ShouldContain("In the closed period. It cannot be corrected until a firm administrator moves the close date back.");
        Regex.Match(cash, $"<tr data-ledger-cash=\"{E2.Id}\".*?</tr>", RegexOptions.Singleline).Value
            .ShouldNotContain("In the closed period");
    }

    [Test]
    public async Task LedgerCheck_WithNoCloseDate_MarksNothing()
    {
        var body = await GetLedgerPageAsync($"/tenants/{TenantId}/ledger-check");

        body.ShouldNotContain("Closed through");
        body.ShouldNotContain("closed period");
    }

    [Test]
    public async Task LedgerCheck_OffersRepair_OnlyWhereAHoldingCanBeRebuilt()
    {
        var body = await GetLedgerPageAsync($"/tenants/{TenantId}/ledger-check");

        RepairActions(body, "tenant").Count.ShouldBe(1);
        Regex.IsMatch(body, "<button[^>]*data-ledger-repair=\"tenant\"[^>]*>.*?Repair this tenant", RegexOptions.Singleline)
            .ShouldBeTrue("Repair this tenant in the head");
        foreach (var account in new[] { E1, E2, E4 })
        {
            Regex.IsMatch(GroupMarkup(body, account), "data-ledger-repair=\"account\"[^>]*>.*?Repair this account", RegexOptions.Singleline)
                .ShouldBeTrue($"Repair this account for {account.Name}");
        }

        foreach (var account in new[] { E3, E5 })
        {
            GroupMarkup(body, account).ShouldNotContain("data-ledger-repair");
        }

        foreach (var (account, instrument) in new[] { (E1, Aaa), (E2, Bbb), (E4, Ddd) })
        {
            Regex.IsMatch(HoldingRow(body, account, instrument), "data-ledger-repair=\"holding\"[^>]*>.*?Repair<", RegexOptions.Singleline)
                .ShouldBeTrue($"Repair for {instrument.Symbol}");
        }

        HoldingRow(body, E3, Ccc).ShouldNotContain("data-ledger-repair");
        HoldingRow(body, E5, Eee).ShouldNotContain("data-ledger-repair");
        body.ShouldContain("<th>Actions</th>");
    }

    [Test]
    public async Task LedgerCheck_OfOneAccount_OffersTheAccountAndItsHoldings_AndNotTheTenant()
    {
        var body = await GetLedgerPageAsync($"/tenants/{TenantId}/ledger-check?accountId={E2.Id}");

        RepairActions(body, "tenant").ShouldBeEmpty();
        RepairActions(body, "account").Count.ShouldBe(1);
        RepairActions(body, "holding").Count.ShouldBe(1);
    }

    [Test]
    public async Task LedgerCheck_ThatListsOnlyFaultsAndCash_HasNoRepairAction()
    {
        var body = await GetLedgerPageAsync($"/tenants/{FaultOnlyTenantId}/ledger-check");

        body.ShouldContain(Group(E3));
        body.ShouldNotContain("data-ledger-repair");
        body.ShouldNotContain("Repair this");
    }

    [Test]
    public async Task LedgerCheck_EachHolding_LinksToItsRecords()
    {
        var body = await GetLedgerPageAsync($"/tenants/{TenantId}/ledger-check");

        foreach (var (account, instrument) in new[] { (E1, Aaa), (E3, Ccc), (E4, Ddd) })
        {
            Regex.IsMatch(
                    HoldingRow(body, account, instrument),
                    $"<a[^>]*href=\"/tenants/{TenantId}/ledger-replays\\?accountId={account.Id}&instrumentId={instrument.Id}\"[^>]*>Records<",
                    RegexOptions.Singleline)
                .ShouldBeTrue($"Records for {instrument.Symbol}");
        }
    }

    [Test]
    public async Task LedgerReplays_ListsTheRecordsOfTheTenant_TwentyToAPage_WithTheColumns()
    {
        var before = _api.LedgerReplayLists.Count;

        var body = await GetLedgerPageAsync($"/tenants/{TenantId}/ledger-replays");

        _api.LedgerReplayLists.Skip(before).ShouldAllBe(call =>
            call.TenantId == TenantId && call.Page == 1 && call.PageSize == 20 && call.AccountId == null && call.InstrumentId == null);
        _api.LedgerReplayLists.Count.ShouldBeGreaterThan(before);
        body.ShouldContain("Ledger replays");
        body.ShouldContain("North Advisory");
        Regex.IsMatch(body, $"<a[^>]*href=\"/tenants/{TenantId}\"[^>]*>.*?Back to tenant", RegexOptions.Singleline).ShouldBeTrue();
        Regex.IsMatch(body, $"<a[^>]*href=\"/tenants/{TenantId}/ledger-check\"[^>]*>.*?Ledger check", RegexOptions.Singleline).ShouldBeTrue();
        foreach (var header in new[] { "Replayed", "Cause", "By", "Account", "Instrument", "Quantity", "Cost before", "Cost after", "Restated legs" })
        {
            body.ShouldContain($"<th>{header}</th>");
        }

        var repair = RecordRow(body, RepairRecordId);
        repair.ShouldContain("2026-11-29 02:15 UTC");
        repair.ShouldContain("<td>Ledger repair</td>");
        repair.ShouldContain("<td>Platform Admin</td>");
        Regex.IsMatch(repair, $"<a[^>]*href=\"/tenants/{TenantId}/ledger-replays\\?accountId={E2.Id}\"[^>]*>E2<").ShouldBeTrue("the account links to its records");
        repair.ShouldContain("<td>BBB</td>");
        repair.ShouldContain("<td>160</td>");
        repair.ShouldContain("<td>1630.00 USD</td>");
        repair.ShouldContain("<td>2080.00 USD</td>");
        repair.ShouldContain("<td>2</td>");
        Regex.IsMatch(repair, $"<a[^>]*href=\"/ledger-replays/{RepairRecordId}\"[^>]*>Open<").ShouldBeTrue("Open links to the record");
        RecordRow(body, EntryRecordId).ShouldContain("<td>Entry</td>");
        RecordRow(body, EntryRecordId).ShouldContain("<td>The platform</td>");
        RecordRow(body, ReversalRecordId).ShouldContain("<td>Reversal</td>");
        body.IndexOf(RecordMarker(RepairRecordId), StringComparison.Ordinal)
            .ShouldBeLessThan(body.IndexOf(RecordMarker(EntryRecordId), StringComparison.Ordinal), "the order of the answer");

        body.ShouldContain("Page 1 of 3");
        Regex.IsMatch(body, $"<a[^>]*href=\"/tenants/{TenantId}/ledger-replays\\?page=2\"[^>]*>.*?Next", RegexOptions.Singleline).ShouldBeTrue();
        body.ShouldNotContain("Previous");
        body.ShouldNotContain("All records");
    }

    [Test]
    public async Task LedgerReplays_SendsTheFilters_SaysWhichRecordsItShows_AndThePagerKeepsThem()
    {
        var before = _api.LedgerReplayLists.Count;
        var account = await GetLedgerPageAsync($"/tenants/{TenantId}/ledger-replays?accountId={E2.Id}");
        var both = await GetLedgerPageAsync($"/tenants/{TenantId}/ledger-replays?accountId={E2.Id}&instrumentId={Bbb.Id}&page=2");
        var instrument = await GetLedgerPageAsync($"/tenants/{TenantId}/ledger-replays?instrumentId={Bbb.Id}");

        var calls = _api.LedgerReplayLists.Skip(before).ToList();
        calls.ShouldContain((TenantId, 1, 20, (Guid?)E2.Id, (Guid?)null));
        calls.ShouldContain((TenantId, 2, 20, (Guid?)E2.Id, (Guid?)Bbb.Id));
        calls.ShouldContain((TenantId, 1, 20, (Guid?)null, (Guid?)Bbb.Id));
        account.ShouldContain("Records of E2");
        both.ShouldContain("Records of BBB in E2");
        instrument.ShouldContain("Records of BBB");
        foreach (var body in new[] { account, both, instrument })
        {
            Regex.IsMatch(body, $"<a[^>]*href=\"/tenants/{TenantId}/ledger-replays\"[^>]*>.*?All records", RegexOptions.Singleline)
                .ShouldBeTrue("a link that drops the filter");
        }

        both.ShouldContain("Page 2 of 2");
        Regex.IsMatch(
                both,
                $"<a[^>]*href=\"/tenants/{TenantId}/ledger-replays\\?accountId={E2.Id}&instrumentId={Bbb.Id}&page=1\"[^>]*>.*?Previous",
                RegexOptions.Singleline)
            .ShouldBeTrue("Previous keeps the filter");
        both.ShouldNotContain("Next");
        Regex.IsMatch(
                account,
                $"<a[^>]*href=\"/tenants/{TenantId}/ledger-replays\\?accountId={E2.Id}&page=2\"[^>]*>.*?Next",
                RegexOptions.Singleline)
            .ShouldBeTrue("Next keeps the filter");
    }

    [Test]
    public async Task LedgerReplays_WithNoRecord_SaysSo()
    {
        var none = await GetLedgerPageAsync($"/tenants/{AgreeTenantId}/ledger-replays");
        var filtered = await GetLedgerPageAsync($"/tenants/{AgreeTenantId}/ledger-replays?accountId={E2.Id}");

        none.ShouldContain("No ledger replay has changed the ledger of this tenant.");
        none.ShouldNotContain("<table");
        none.ShouldNotContain("Page 1");
        filtered.ShouldContain("No ledger replay for this filter.");
        filtered.ShouldNotContain("No ledger replay has changed");
    }

    [Test]
    public async Task LedgerReplays_LeavesOutAValueThatCannotBeRead()
    {
        var before = _api.LedgerReplayLists.Count;

        var body = await GetLedgerPageAsync($"/tenants/{TenantId}/ledger-replays?accountId=x&instrumentId=y&page=abc");

        _api.LedgerReplayLists.Count.ShouldBeGreaterThan(before);
        _api.LedgerReplayLists.Skip(before).ShouldAllBe(call => call.Page == 1 && call.AccountId == null && call.InstrumentId == null);
        body.ShouldNotContain("Records of");
    }

    [Test]
    public async Task LedgerReplays_ThatAreNotFound_SayWhich()
    {
        var body = await GetLedgerPageAsync($"/tenants/{MissingTenantId}/ledger-replays");

        body.ShouldContain("The tenant, the account or the instrument was not found.");
    }

    [Test]
    public async Task Record_ShowsItsFields_AndTheRestatedLegsInTheOrderOfTheAnswer()
    {
        var body = await GetLedgerPageAsync($"/ledger-replays/{RepairRecordId}");

        foreach (var (label, value) in new[]
                 {
                     ("Replayed", "2026-11-29 02:15 UTC"),
                     ("Cause", "Ledger repair"),
                     ("By", "Platform Admin"),
                     ("Quantity", "160"),
                     ("Cost", "1630.00 USD before, 2080.00 USD after"),
                     ("Holdings row before", "160 / 1630.00 USD"),
                     ("Restated legs", "2")
                 })
        {
            Regex.IsMatch(body, $"<th>{label}</th>\\s*<td>{Regex.Escape(value)}</td>").ShouldBeTrue($"{label}: {value}");
        }

        Regex.IsMatch(body, "<th>Account</th>\\s*<td>E2<br>External<br>", RegexOptions.Singleline).ShouldBeTrue("the account");
        body.ShouldContain(E2.Id.ToString());
        Regex.IsMatch(body, "<th>Instrument</th>\\s*<td>BBB<br>Bravo</td>").ShouldBeTrue("the instrument");
        foreach (var header in new[] { "Booked", "Type", "Transaction", "Cost before", "Cost after" })
        {
            body.ShouldContain($"<th>{header}</th>");
        }

        var first = Regex.Match(body, $"<tr data-ledger-leg=\"{FirstLegId}\".*?</tr>", RegexOptions.Singleline).Value;
        first.ShouldContain("2026-03-10 01:00 UTC");
        first.ShouldContain("<td>Sell</td>");
        first.ShouldContain($"<td>{FirstLegId}</td>");
        first.ShouldContain("<td>-40</td>");
        first.ShouldContain("<td>-400.00 USD</td>");
        first.ShouldContain("<td>-520.00 USD</td>");
        body.IndexOf($"data-ledger-leg=\"{FirstLegId}\"", StringComparison.Ordinal)
            .ShouldBeLessThan(body.IndexOf($"data-ledger-leg=\"{SecondLegId}\"", StringComparison.Ordinal));
        body.ShouldNotContain("No leg was restated");
        Regex.IsMatch(body, $"<a[^>]*href=\"/tenants/{TenantId}/ledger-replays\"[^>]*>.*?Ledger replays", RegexOptions.Singleline).ShouldBeTrue();
        Regex.IsMatch(body, $"<a[^>]*href=\"/tenants/{TenantId}\"[^>]*>.*?Tenant<", RegexOptions.Singleline).ShouldBeTrue();
    }

    [Test]
    public async Task Record_OfAnEntryOrAReversal_NamesItsTransaction_AndARecordWithNoLegSaysSo()
    {
        var entry = await GetLedgerPageAsync($"/ledger-replays/{EntryRecordId}");
        var reversal = await GetLedgerPageAsync($"/ledger-replays/{ReversalRecordId}");

        Regex.IsMatch(entry, $"<th>Cause</th>\\s*<td>Entry, transaction {AaaBuyId}</td>").ShouldBeTrue("the entry names its transaction");
        Regex.IsMatch(entry, "<th>By</th>\\s*<td>The platform</td>").ShouldBeTrue("no person");
        entry.ShouldContain("No leg was restated. The Holdings row was written again from the legs.");
        Regex.IsMatch(reversal, $"<th>Cause</th>\\s*<td>Reversal, transaction {AaaSaleId}</td>").ShouldBeTrue("the reversal names its transaction");
        Regex.IsMatch(reversal, "<th>Holdings row before</th>\\s*<td>No row</td>").ShouldBeTrue("no row before");
    }

    [Test]
    public async Task Record_ThatIsNotFound_SaysSo()
    {
        var body = await GetLedgerPageAsync($"/ledger-replays/{Guid.Parse("abababab-0000-0000-0000-0000000000ff")}");

        body.ShouldContain("This record was not found.");
    }

    private static string RecordMarker(Guid id) => $"data-ledger-replay=\"{id}\"";

    private static string RecordRow(string body, Guid id)
    {
        var match = Regex.Match(body, $"<tr {RecordMarker(id)}.*?</tr>", RegexOptions.Singleline);
        match.Success.ShouldBeTrue($"no row for record {id}");
        return match.Value;
    }

    private static List<string> RepairActions(string body, string scope) =>
        Regex.Matches(body, $"<button[^>]*data-ledger-repair=\"{scope}\"").Select(match => match.Value).ToList();

    /// <summary>A ledger page with its character references decoded, so that "—" reads as it is shown.</summary>
    private async Task<string> GetLedgerPageAsync(string path) => WebUtility.HtmlDecode(await GetAsync(path));

    private static readonly Guid RepairRecordId = Guid.Parse("abababab-0000-0000-0000-000000000001");
    private static readonly Guid EntryRecordId = Guid.Parse("abababab-0000-0000-0000-000000000002");
    private static readonly Guid ReversalRecordId = Guid.Parse("abababab-0000-0000-0000-000000000003");

    private static readonly Guid FirstLegId = Guid.Parse("dededede-0000-0000-0000-0000000000b2");
    private static readonly Guid SecondLegId = Guid.Parse("dededede-0000-0000-0000-0000000000b3");

    private static readonly Guid AaaBuyId = Guid.Parse("dededede-0000-0000-0000-0000000000a1");
    private static readonly Guid AaaSaleId = Guid.Parse("dededede-0000-0000-0000-0000000000a2");

    private static LedgerAccountRef Account(int n, string name, string mode) =>
        new(Guid.Parse($"e{n}e{n}e{n}e{n}-0000-0000-0000-00000000000{n}"), name, PersonId, mode, "USD");

    private static LedgerInstrumentRef Instrument(int n, string symbol, string name) =>
        new(Guid.Parse($"{n}{n}{n}{n}{n}{n}{n}{n}-cccc-0000-0000-00000000000{n}"), symbol, name, "USD");

    private static string Group(LedgerAccountRef account) => $"data-ledger-account=\"{account.Id}\"";

    /// <summary>The markup of one Account group: from its marker to the next group or the cash section.</summary>
    private static string GroupMarkup(string body, LedgerAccountRef account)
    {
        var start = body.IndexOf(Group(account), StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, $"no group for {account.Name}");
        var next = Regex.Match(body[(start + 1)..], "data-ledger-account=\"|data-ledger-cash-section");
        return next.Success ? body.Substring(start, next.Index + 1) : body[start..];
    }

    private static string HoldingRow(string body, LedgerAccountRef account, LedgerInstrumentRef instrument)
    {
        var match = Regex.Match(
            body, $"<tr data-ledger-holding=\"{account.Id}/{instrument.Id}\".*?</tr>", RegexOptions.Singleline);
        match.Success.ShouldBeTrue($"no row for {instrument.Symbol} in {account.Name}");
        return match.Value;
    }

    private static string Steps(string body, LedgerAccountRef account, LedgerInstrumentRef instrument)
    {
        var match = Regex.Match(
            body, $"<details[^>]*data-ledger-steps=\"{account.Id}/{instrument.Id}\".*?</details>", RegexOptions.Singleline);
        match.Success.ShouldBeTrue($"no steps for {instrument.Symbol} in {account.Name}");
        return match.Value;
    }

    private static string Step(string steps, int sequence)
    {
        var match = Regex.Match(steps, $"<tr data-ledger-step=\"{sequence}\".*?</tr>", RegexOptions.Singleline);
        match.Success.ShouldBeTrue($"no step {sequence}");
        return match.Value;
    }

    private static string CashSection(string body)
    {
        var start = body.IndexOf("data-ledger-cash-section", StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, "no Cash below 0 section");
        return body[start..];
    }

    private sealed partial class StubApi
    {
        public List<Guid> TenantReads { get; } = [];

        public List<(Guid TenantId, Guid? AccountId)> LedgerChecks { get; } = [];

        public Task<LedgerCheckItem> GetLedgerCheckAsync(Guid tenantId, Guid? accountId, CancellationToken cancellationToken = default)
        {
            LedgerChecks.Add((tenantId, accountId));
            var readAt = new DateTimeOffset(2026, 11, 29, 2, 10, 0, TimeSpan.Zero);
            if (tenantId == MissingTenantId)
            {
                throw new PlatformApiException(404, """{"title":"The specified resource was not found.","status":404}""");
            }

            if (tenantId == RegisterTenantId)
            {
                return Task.FromResult(RegisterCheck(accountId, readAt));
            }

            if (tenantId == AgreeTenantId)
            {
                return Task.FromResult(new LedgerCheckItem(tenantId, accountId, readAt, new LedgerCheckCounts(3, 2), true, [], []));
            }

            // ClosedTenantId is closed through 2026-03-31: the last instant of that day is in the closed period, the first of
            // the next is not (BO-L9).
            var closed = tenantId == ClosedTenantId;
            var lastClosed = new DateTimeOffset(2026, 3, 31, 23, 59, 59, TimeSpan.Zero);
            var firstOpen = new DateTimeOffset(2026, 4, 1, 0, 0, 0, TimeSpan.Zero);
            var faultAt = closed ? lastClosed : new DateTimeOffset(2026, 6, 1, 1, 0, 0, TimeSpan.Zero);
            var custodialFaultAt = closed ? firstOpen : faultAt;
            var cashAt = closed ? lastClosed : new DateTimeOffset(2026, 6, 2, 1, 0, 0, TimeSpan.Zero);
            IReadOnlyList<LedgerCheckHolding> holdings = tenantId == NoCashTenantId
                ? [AaaHolding()]
                : tenantId == FaultOnlyTenantId
                    ? [CccHolding(faultAt)]
                    : tenantId == FundTenantId
                        ? [AaaHolding(), FundHolding()]
                        : [AaaHolding(), BbbHolding(), CccHolding(faultAt), DddHolding(), EeeHolding(custodialFaultAt)];
            IReadOnlyList<LedgerCheckAccount> accounts = tenantId == NoCashTenantId
                ? []
                : closed
                    ?
                    [
                        new LedgerCheckAccount(E3, -400m, new LedgerCashStep(CashTransactionId, cashAt, "Buy", -600m, -400m)),
                        new LedgerCheckAccount(E2, -10m, new LedgerCashStep(Guid.NewGuid(), firstOpen, "Buy", -50m, -10m))
                    ]
                    : [new LedgerCheckAccount(tenantId == FundTenantId ? FundAccount : E3, -400m, new LedgerCashStep(CashTransactionId, cashAt, "Buy", -600m, -400m))];
            if (accountId is { } only)
            {
                holdings = holdings.Where(holding => holding.Account.Id == only).ToList();
                accounts = accounts.Where(account => account.Account.Id == only).ToList();
            }

            var agrees = holdings.Count == 0 && accounts.Count == 0;
            return Task.FromResult(new LedgerCheckItem(tenantId, accountId, readAt, new LedgerCheckCounts(4, 4), agrees, holdings, accounts));
        }

        private static LedgerCheckHolding AaaHolding() =>
            new(E1, Aaa, "CostDiffers", new LedgerFigure(230m, 1581.25m), new LedgerFigure(230m, 1581.25m), true,
                new LedgerFigure(230m, 1495.00m), 86.25m, 1, 0, null,
                [
                    new LedgerWalkStep(1, AaaBuyId, new DateTimeOffset(2026, 3, 1, 1, 0, 0, TimeSpan.Zero), "Buy", false,
                        270m, 1755.00m, 1755.00m, false, 270m, 1755.00m),
                    new LedgerWalkStep(2, AaaSaleId, new DateTimeOffset(2026, 3, 10, 1, 0, 0, TimeSpan.Zero), "Sell", true,
                        -40m, -173.75m, -260.00m, true, 230m, 1495.00m)
                ]);

        private static LedgerCheckHolding BbbHolding() =>
            new(E2, Bbb, "CostDiffers", new LedgerFigure(160m, 1630.00m), new LedgerFigure(160m, 2080.00m), false,
                new LedgerFigure(160m, 2080.00m), -450m, 2, 2, null,
                [
                    new LedgerWalkStep(1, Guid.NewGuid(), new DateTimeOffset(2026, 3, 1, 1, 0, 0, TimeSpan.Zero), "Buy", false,
                        280m, 3640.00m, 3640.00m, false, 280m, 3640.00m),
                    new LedgerWalkStep(2, Guid.NewGuid(), new DateTimeOffset(2026, 3, 10, 1, 0, 0, TimeSpan.Zero), "Sell", true,
                        -40m, -400.00m, -520.00m, true, 240m, 3120.00m),
                    new LedgerWalkStep(3, Guid.NewGuid(), new DateTimeOffset(2026, 3, 20, 1, 0, 0, TimeSpan.Zero), "Sell", true,
                        -80m, -1610.00m, -1040.00m, true, 160m, 2080.00m)
                ]);

        private static LedgerCheckHolding CccHolding(DateTimeOffset faultAt) =>
            new(E3, Ccc, "Fault", new LedgerFigure(30m, 300.00m), new LedgerFigure(30m, 300.00m), true,
                new LedgerFigure(30m, null), null, 0, 0, new LedgerWalkFault("ReleaseFromNothing", 1, FaultTransactionId, faultAt),
                [
                    new LedgerWalkStep(1, FaultTransactionId, faultAt, "Sell", true, -30m, -300.00m, null, false, -30m, null),
                    new LedgerWalkStep(2, Guid.NewGuid(), faultAt.AddDays(1), "Buy", false, 60m, 600.00m, null, false, 30m, null)
                ]);

        private static LedgerCheckHolding DddHolding() =>
            new(E4, Ddd, "Agrees", new LedgerFigure(10m, 100.00m), null, false, new LedgerFigure(10m, 100.00m), 0m, 0, 0, null,
                [new LedgerWalkStep(1, Guid.NewGuid(), new DateTimeOffset(2026, 2, 1, 1, 0, 0, TimeSpan.Zero), "Buy", false,
                    10m, 100.00m, 100.00m, false, 10m, 100.00m)]);

        private static LedgerCheckHolding EeeHolding(DateTimeOffset faultAt) =>
            new(E5, Eee, "Fault", new LedgerFigure(5m, -10.00m), new LedgerFigure(5m, -10.00m), true,
                new LedgerFigure(5m, null), null, 0, 0, new LedgerWalkFault("NegativeCost", 2, Guid.NewGuid(), faultAt),
                [
                    new LedgerWalkStep(1, Guid.NewGuid(), faultAt.AddDays(-1), "Buy", false, 10m, 50.00m, 50.00m, false, 10m, 50.00m),
                    new LedgerWalkStep(2, Guid.NewGuid(), faultAt, "Sell", true, -5m, -60.00m, null, false, 5m, null)
                ]);

        public Task<RepairLedgerResult> RepairLedgerAsync(
            Guid tenantId, Guid? accountId, Guid? instrumentId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public List<(Guid TenantId, int Page, int PageSize, Guid? AccountId, Guid? InstrumentId)> LedgerReplayLists { get; } = [];

        /// <summary>TenantId has 45 records, 21 for a filter; AgreeTenantId has none.</summary>
        public Task<LedgerReplayPage> ListLedgerReplaysAsync(
            Guid tenantId, int page, int pageSize, Guid? accountId, Guid? instrumentId, CancellationToken cancellationToken = default)
        {
            LedgerReplayLists.Add((tenantId, page, pageSize, accountId, instrumentId));
            if (tenantId == MissingTenantId)
            {
                throw new PlatformApiException(404, """{"title":"The specified resource was not found.","status":404}""");
            }

            if (tenantId == AgreeTenantId)
            {
                return Task.FromResult(new LedgerReplayPage([], page, pageSize, 0));
            }

            IReadOnlyList<LedgerReplayItem> items = tenantId == FundTenantId ? [FundRecord()] : [RepairRecord(), EntryRecord(), ReversalRecord()];
            items = items
                .Where(item => accountId is not { } account || item.Account.Id == account)
                .Where(item => instrumentId is not { } instrument || item.Instrument.Id == instrument)
                .ToList();
            var filtered = accountId is not null || instrumentId is not null;
            return Task.FromResult(new LedgerReplayPage(items, page, pageSize, filtered ? 21 : 45));
        }

        public Task<LedgerReplayItem> GetLedgerReplayAsync(Guid id, CancellationToken cancellationToken = default)
        {
            if (id == RepairRecordId)
            {
                return Task.FromResult(RepairRecord() with
                {
                    Legs =
                    [
                        new LedgerReplayLeg(FirstLegId, new DateTimeOffset(2026, 3, 10, 1, 0, 0, TimeSpan.Zero), "Sell", -40m, -400.00m, -520.00m),
                        new LedgerReplayLeg(SecondLegId, new DateTimeOffset(2026, 3, 20, 1, 0, 0, TimeSpan.Zero), "TransferOut", -80m, -1610.00m, -1040.00m)
                    ]
                });
            }

            if (id == FundRecordId)
            {
                return Task.FromResult(FundRecord() with { Legs = [] });
            }

            if (id == EntryRecordId)
            {
                return Task.FromResult(EntryRecord() with { Legs = [] });
            }

            if (id == ReversalRecordId)
            {
                return Task.FromResult(ReversalRecord() with { Legs = [] });
            }

            throw new PlatformApiException(404, """{"title":"The specified resource was not found.","status":404}""");
        }

        private static LedgerReplayItem RepairRecord() =>
            new(RepairRecordId, TenantId, E2, Bbb, "Repair", null, new DateTimeOffset(2026, 11, 29, 2, 15, 0, TimeSpan.Zero),
                new LedgerReplayPerson(PersonId, "Platform Admin"), 160m, "USD", 1630.00m, 2080.00m, new LedgerReplayFigure(160m, 1630.00m), 2);

        private static LedgerReplayItem EntryRecord() =>
            new(EntryRecordId, TenantId, E1, Aaa, "Entry", AaaBuyId, new DateTimeOffset(2026, 11, 28, 1, 0, 0, TimeSpan.Zero),
                null, 230m, "USD", 1581.25m, 1495.00m, new LedgerReplayFigure(230m, 1581.25m), 1);

        private static LedgerReplayItem ReversalRecord() =>
            new(ReversalRecordId, TenantId, E4, Ddd, "Reversal", AaaSaleId, new DateTimeOffset(2026, 11, 27, 1, 0, 0, TimeSpan.Zero),
                null, 10m, "USD", 100.00m, 100.00m, null, 0);
    }
}
