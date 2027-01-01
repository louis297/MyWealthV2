extern alias BackOfficeHost;

using System.Net;
using System.Text.RegularExpressions;
using BackOfficeHost::MyWealthV2.BackOffice;
using BackOfficeHost::MyWealthV2.BackOffice.Components.Pages;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>What the Back Office shows of the managed funds of a tenant (docs/backoffice/back-office-managed-funds.md). FundTenantId
/// has the North Balanced Fund.</summary>
public partial class BackOfficePageTests
{
    private const string FundAccountName = "North Balanced Fund NZD (fund account of North Balanced Fund)";

    private static readonly Guid FundTenantId = Guid.Parse("f0f0f0f0-0000-0000-0000-000000000001");
    private static readonly Guid RegisterTenantId = Guid.Parse("f0f0f0f0-0000-0000-0000-000000000002");
    private static readonly Guid UnpaidTenantId = Guid.Parse("f0f0f0f0-0000-0000-0000-000000000003");
    private static readonly Guid BusyRunId = Guid.Parse("acacacac-0000-0000-0000-0000000000f1");
    private static readonly Guid QuietRunId = Guid.Parse("acacacac-0000-0000-0000-0000000000f2");
    private static readonly Guid UnitInstrumentId = Guid.Parse("33333333-ffff-3333-3333-333333333333");
    private static readonly Guid BalancedFundId = Guid.Parse("5d0c1b7e-3a52-4f0e-9c1d-7b2e4a6f8c10");
    private static readonly Guid CashFundId = Guid.Parse("5d0c1b7e-3a52-4f0e-9c1d-7b2e4a6f8c20");
    private static readonly Guid OldFundId = Guid.Parse("5d0c1b7e-3a52-4f0e-9c1d-7b2e4a6f8c30");
    private static readonly Guid FirmNzdId = Guid.Parse("88888888-8888-8888-8888-8888888888f1");
    private static readonly Guid FirmUsdId = Guid.Parse("88888888-8888-8888-8888-8888888888f2");
    private static readonly Guid FundBankNzdId = Guid.Parse("88888888-8888-8888-8888-8888888888b1");
    private static readonly Guid FundBankAudId = Guid.Parse("88888888-8888-8888-8888-8888888888b2");
    private static readonly Guid FundBankUsdId = Guid.Parse("88888888-8888-8888-8888-8888888888b3");
    private static readonly Guid FundCustodyUsdId = Guid.Parse("88888888-8888-8888-8888-8888888888c1");
    private static readonly Guid FundCustodyNzdId = Guid.Parse("88888888-8888-8888-8888-8888888888c2");
    private static readonly Guid FundRecordId = Guid.Parse("abababab-0000-0000-0000-0000000000f0");

    private static readonly LedgerAccountRef FundAccount = new(
        Guid.Parse("f1f1f1f1-0000-0000-0000-000000000001"), "North Balanced Fund NZD", null, "Custodial", "NZD",
        BalancedFundId, "North Balanced Fund");

    /// <summary>BO-F10: the group, the cash row and the scope of a narrowed check.</summary>
    [Test]
    public async Task LedgerCheck_NamesAnAccountOfAFund_WithItsFund()
    {
        var whole = await GetLedgerPageAsync($"/tenants/{FundTenantId}/ledger-check");
        var one = await GetLedgerPageAsync($"/tenants/{FundTenantId}/ledger-check?accountId={FundAccount.Id}");

        GroupMarkup(whole, FundAccount).ShouldContain($">{FundAccountName}<");
        Regex.Match(CashSection(whole), $"<tr data-ledger-cash=\"{FundAccount.Id}\".*?</tr>", RegexOptions.Singleline).Value
            .ShouldContain($"<td>{FundAccountName}<br>Custodial<br>");
        one.ShouldContain($"Account {FundAccountName} only");
        GroupMarkup(whole, E1).ShouldContain(">E1<");
    }

    /// <summary>BO-F10: the list of the records and its title, and the page of one.</summary>
    [Test]
    public async Task LedgerReplays_AndTheRecord_NameAnAccountOfAFund_WithItsFund()
    {
        var list = await GetLedgerPageAsync($"/tenants/{FundTenantId}/ledger-replays?accountId={FundAccount.Id}");
        var record = await GetLedgerPageAsync($"/ledger-replays/{FundRecordId}");

        RecordRow(list, FundRecordId).ShouldContain($">{FundAccountName}</a>");
        list.ShouldContain($"Records of {FundAccountName}");
        Regex.IsMatch(record, $"<th>Account</th>\\s*<td>{Regex.Escape(FundAccountName)}<br>Custodial<br>").ShouldBeTrue("the account of the record");
    }

    /// <summary>BO-F10: the result of a repair, which a page test cannot reach because it does not click.</summary>
    [Test]
    public async Task RepairResult_NamesAnAccountOfAFund_WithItsFund()
    {
        var result = new RepairLedgerResult(
            FundTenantId, null, null, 2, 0,
            [new RebuiltHolding(FundRecordId, FundAccount, Aaa, 230m, "USD", 1581.25m, 1495m, 1)],
            [new NotRebuiltHolding(FundAccount, Bbb, "Unbalanced", null)]);

        var markup = await RenderAsync<LedgerRepairBlock>(new Dictionary<string, object?> { ["Result"] = result });

        markup.ShouldContain("Checked 2 holdings: 1 rebuilt, 1 not rebuilt, 0 unchanged.");
        markup.ShouldContain($"href=\"/ledger-replays/{FundRecordId}\"");
        Regex.Matches(markup, $"<td>{Regex.Escape(FundAccountName)}</td>").Count.ShouldBe(2, "a rebuilt holding and one that was not");
    }

    /// <summary>BO-F11: the registers compared, and the accounts whose units differ. A repair takes none of them.</summary>
    [Test]
    public async Task LedgerCheck_ShowsTheUnitRegistersThatDiffer_AndOffersNoRepairForThem()
    {
        var body = await GetLedgerPageAsync($"/tenants/{RegisterTenantId}/ledger-check");

        body.ShouldContain("Read 2026-11-29 02:10 UTC. 3 holdings and 2 accounts walked. 1 unit register compared.");
        body.ShouldNotContain("The ledger agrees");
        body.ShouldContain(">Unit registers that differ<");
        body.ShouldContain(
            "The unit register of a fund and the holdings of its unit do not agree for these accounts. The price of the fund is held while they differ. Repair does not take these.");
        var section = body[body.IndexOf(">Unit registers that differ<", StringComparison.Ordinal)..];
        foreach (var header in new[] { "Fund", "Unit", "Account", "Units on the register", "Units held", "Difference" })
        {
            section.ShouldContain($"<th>{header}</th>");
        }

        var row = Regex.Match(section, $"<tr data-ledger-unit-register=\"{E5.Id}\".*?</tr>", RegexOptions.Singleline).Value;
        Regex.Matches(row, "<td>(.*?)</td>", RegexOptions.Singleline).Select(cell => cell.Groups[1].Value).ShouldBe(
            ["North Balanced Fund", "NBF", $"E5<br>Custodial<br><span class=\"mud-typography-caption\">{E5.Id}</span>", "1000.5", "990.25", "-10.25"]);
        body.ShouldNotContain("data-ledger-repair");
    }

    /// <summary>BO-F11: a check with no register that differs has no such section, and a check of one account names it.</summary>
    [Test]
    public async Task LedgerCheck_WithNoRegisterThatDiffers_HasNoSuchSection_AndANarrowedCheckNamesTheAccount()
    {
        var none = await GetLedgerPageAsync($"/tenants/{TenantId}/ledger-check");
        var one = await GetLedgerPageAsync($"/tenants/{RegisterTenantId}/ledger-check?accountId={E5.Id}");

        none.ShouldContain("0 unit registers compared.");
        none.ShouldNotContain("Unit registers that differ");
        one.ShouldContain("Account E5 only");
    }

    /// <summary>BO-F1: the funds in the order of the read, with a link to the page of each, and no action.</summary>
    [Test]
    public async Task Configuration_ListsTheManagedFunds_AfterTheSafekeepingAccounts_ReadOnly()
    {
        var body = await GetLedgerPageAsync($"/tenants/{FundTenantId}/config");

        _api.ManagedFundLists.ShouldContain(FundTenantId);
        var section = ConfigSection(body, "Managed funds", "Interest runs");
        body.IndexOf(">Managed funds<", StringComparison.Ordinal)
            .ShouldBeGreaterThan(body.IndexOf(">Add safekeeping account<", StringComparison.Ordinal));
        foreach (var header in new[] { "Name", "Base currency", "Status", "Start day", "Valued through" })
        {
            section.ShouldContain($"<th>{header}</th>");
        }

        FundRow(section, BalancedFundId).ShouldBe(
            ["North Balanced Fund", "NZD", "Open", "2027-02-01", "2027-05-17", "Unit price held: 2027-05-17"]);
        FundRow(section, CashFundId).ShouldBe(["North Cash Fund", "NZD", "Open", "2027-05-01", "Not valued yet", ""]);
        FundRow(section, OldFundId).ShouldBe(["North Old Fund", "USD", "Closed", "2026-01-05", "2027-05-17", ""]);
        section.IndexOf("North Balanced Fund", StringComparison.Ordinal)
            .ShouldBeLessThan(section.IndexOf("North Cash Fund", StringComparison.Ordinal), "the order of the read");
        Regex.IsMatch(section, $"<a[^>]*href=\"/tenants/{FundTenantId}/managed-funds/{BalancedFundId}\"[^>]*>North Balanced Fund<")
            .ShouldBeTrue("the name links to the page of the fund");
        Regex.IsMatch(section, "mud-warning-text[^>]*>Unit price held: 2027-05-17<").ShouldBeTrue("a held price is in the warning colour");
        section.ShouldNotContain("<button");
    }

    /// <summary>BO-F1: a tenant with no fund.</summary>
    [Test]
    public async Task Configuration_WithNoManagedFund_SaysWhoOpensOne()
    {
        var section = ConfigSection(await GetLedgerPageAsync($"/tenants/{TenantId}/config"), "Managed funds", "Interest runs");

        section.ShouldContain("This firm has no managed fund. A TenantAdmin opens one in the Adviser Portal.");
        section.ShouldNotContain("<table");
        section.ShouldNotContain("<button");
    }

    /// <summary>BO-F6: the accounts of the firm itself, with Disable or Enable, and the form of four fields.</summary>
    [Test]
    public async Task Configuration_ListsTheFirmBankAccounts_AfterTheClientMoneyAccounts_WithTheAddForm()
    {
        var body = await GetLedgerPageAsync($"/tenants/{FundTenantId}/config");

        _api.FirmBankAccountLists.ShouldContain(FundTenantId);
        body.IndexOf(">Firm bank accounts<", StringComparison.Ordinal)
            .ShouldBeGreaterThan(body.IndexOf(">Add client money account<", StringComparison.Ordinal));
        var section = ConfigSection(body, "Firm bank accounts", "Safekeeping accounts");
        section.ShouldContain(
            "The firm's own bank account. A managed fund of this firm pays its management fee and its expenses into it. The platform does not read it and sends nothing from it.");
        Headers(section).ShouldBe(["Currency", "Bank", "Account name", "Account number", "Active", ""]);
        Cells(section, $"data-firm-bank-account=\"{FirmNzdId}\"").ShouldBe(
            ["NZD", "Simulator Bank", "North Advisory Ltd", "02-0100-0000009-00", "Yes", "Disable"]);
        Cells(section, $"data-firm-bank-account=\"{FirmUsdId}\"").ShouldBe(
            ["USD", "Old Bank", "North Advisory Ltd USD", "38-9000-0000009-00", "No", "Enable"]);
        section.ShouldContain(">Add firm bank account<");
        Labels(section).ShouldBe(["Currency", "Bank name", "Account name", "Account number"]);
        SubmitButton(section, "Add firm bank account").ShouldNotContain(" disabled");
    }

    /// <summary>BO-F6: the form sends its four fields, a row its <c>rowVersion</c>, and the table is read again after each.</summary>
    [Test]
    public async Task Configuration_AddsDisablesAndEnablesAFirmBankAccount_AndReadsTheTableAgain()
    {
        await using var page = await OpenConfigurationAsync();
        _api.FundWrites.Clear();
        var before = _api.FirmBankAccountLists.Count;

        await page.FillAsync("Add firm bank account", "Bank name", "New Bank");
        await page.FillAsync("Add firm bank account", "Account name", "New name");
        await page.FillAsync("Add firm bank account", "Account number", "NEW-3");
        await page.SubmitAsync("Add firm bank account");
        await page.ClickAsync("data-firm-bank-account", FirmNzdId.ToString(), "Disable");
        await page.ClickAsync("data-firm-bank-account", FirmUsdId.ToString(), "Enable");

        _api.FundWrites.ShouldBe([
            $"add firm {FundTenantId} NZD|New Bank|New name|NEW-3",
            $"disable firm {FundTenantId} {FirmNzdId} firm-rv1",
            $"enable firm {FundTenantId} {FirmUsdId} firm-rv2"
        ]);
        _api.FirmBankAccountLists.Skip(before).ShouldBe([FundTenantId, FundTenantId, FundTenantId]);
        (await page.MarkupAsync()).ShouldNotContain("value=\"NEW-3\"");
    }

    /// <summary>BO-F6: a 400 is shown at its field, and the table is not read again.</summary>
    [Test]
    public async Task Configuration_ShowsARefusedFirmBankAccount_AtItsField()
    {
        await using var page = await OpenConfigurationAsync();
        var before = _api.FirmBankAccountLists.Count;

        await SubmitRefusedAsync(page, "Add firm bank account", Refusal("AccountNumber", "This account number is in use."));

        AddForm(ConfigSection(await page.MarkupAsync(), "Firm bank accounts", "Safekeeping accounts"), "firm bank")
            .ShouldContain("This account number is in use.");
        _api.FirmBankAccountLists.Count.ShouldBe(before);
    }

    private Task<LivePage> OpenConfigurationAsync() =>
        LivePage.OpenAsync<TenantConfig>(_factory.Services, new Dictionary<string, object?> { ["TenantId"] = FundTenantId });

    /// <summary>BO-F6: a tenant with no firm bank account.</summary>
    [Test]
    public async Task Configuration_WithNoFirmBankAccount_SaysSo()
    {
        var section = ConfigSection(await GetLedgerPageAsync($"/tenants/{TenantId}/config"), "Firm bank accounts", "Safekeeping accounts");

        section.ShouldContain("No firm bank accounts.");
        section.ShouldNotContain("<table");
        section.ShouldContain(">Add firm bank account<");
    }

    /// <summary>BO-F7: a tenant with a fund, and no firm bank account or only one that is not active.</summary>
    [Test]
    public async Task Configuration_WithAFundAndNoActiveFirmBankAccount_SaysThatAFundChargeCannotBePaid()
    {
        const string sentence = "This firm has a managed fund and no firm bank account. A fund charge cannot be paid until one is recorded.";
        async Task<string> FirmSection(Guid tenantId) =>
            ConfigSection(await GetLedgerPageAsync($"/tenants/{tenantId}/config"), "Firm bank accounts", "Safekeeping accounts");

        (await FirmSection(RegisterTenantId)).ShouldContain(sentence);
        var disabled = await FirmSection(UnpaidTenantId);
        disabled.ShouldContain(sentence);
        disabled.ShouldContain("38-9000-0000009-00");
        (await FirmSection(FundTenantId)).ShouldNotContain(sentence, customMessage: "a firm bank account is active");
        (await FirmSection(TenantId)).ShouldNotContain(sentence, customMessage: "the tenant has no fund");
    }

    /// <summary>BO-F8: the six columns about funds, only for a tenant with a fund. A count that asks for attention is shown only
    /// above 0. The three columns after them are of back-office-fund-tax BO-T1.</summary>
    [Test]
    public async Task Configuration_ShowsTheCountsOfTheFundsInAValuationRun_OnlyForATenantWithAFund()
    {
        string[] own = ["Through", "Trigger", "Accounts", "Failed", "Days stored", "Incomplete"];
        var section = ConfigSection(await GetLedgerPageAsync($"/tenants/{FundTenantId}/config"), "Valuation runs", "Advisory fee runs");
        var without = ConfigSection(await GetLedgerPageAsync($"/tenants/{TenantId}/config"), "Valuation runs", "Advisory fee runs");

        Headers(section).Take(own.Length + 6).ShouldBe([.. own, "Accounts waiting", "Funds", "Fund days", "Unit prices", "Dealt", "Fee payments"]);
        Cells(section, $"data-valuation-run=\"{BusyRunId}\"").Skip(own.Length).Take(6).ShouldBe(
            ["4", "3 1 failed 2 waiting", "8 5 incomplete", "6 published 7 held", "9 10 rejected", "11"]);
        Cells(section, $"data-valuation-run=\"{QuietRunId}\"").Skip(own.Length).Take(6).ShouldBe(["0", "3", "3", "0 published", "0", "0"]);
        Regex.IsMatch(section, "mud-error-text[^>]*>1 failed<").ShouldBeTrue("a failed fund is in red");
        Regex.IsMatch(section, "mud-warning-text[^>]*>7 held<").ShouldBeTrue("a held price is in the warning colour");
        Headers(without).ShouldBe(own);
    }

    /// <summary>BO-F9: under the runs, the fund and the day of a held price, and who settles it.</summary>
    [Test]
    public async Task Configuration_NamesTheFundAndTheDayOfAHeldPrice_UnderTheValuationRuns()
    {
        var section = ConfigSection(await GetLedgerPageAsync($"/tenants/{FundTenantId}/config"), "Valuation runs", "Advisory fee runs");
        var without = await GetLedgerPageAsync($"/tenants/{UnpaidTenantId}/config");

        const string sentence =
            "The unit price of North Balanced Fund is held for 2027-05-17. A TenantAdmin settles it in the Adviser Portal; the fund and the accounts that hold its units wait until then. A run after that deals the instructions that waited.";
        section.ShouldContain(sentence);
        section.IndexOf(sentence, StringComparison.Ordinal).ShouldBeGreaterThan(section.IndexOf("</table>", StringComparison.Ordinal));
        section.IndexOf(sentence, StringComparison.Ordinal).ShouldBeLessThan(section.IndexOf(">Run through a date<", StringComparison.Ordinal));
        Regex.Matches(section, "The unit price of ").Count.ShouldBe(1, "one fund of three has a held price");
        without.ShouldNotContain("The unit price of ");
    }

    /// <summary>BO-F2: the fund and its accounts, read only, with the fields of its unit.</summary>
    [Test]
    public async Task ManagedFund_ShowsTheFundItsUnitAndItsAccounts_ReadOnly()
    {
        var body = await GetLedgerPageAsync($"/tenants/{FundTenantId}/managed-funds/{BalancedFundId}");

        Regex.IsMatch(body, $"<a[^>]*href=\"/tenants/{FundTenantId}/config\"[^>]*>Back to configuration<").ShouldBeTrue();
        var fund = FundPart(body);
        Fields(fund).ShouldBe([
            ("Name", "North Balanced Fund"),
            ("Base currency", "NZD"),
            ("Status", "Open"),
            ("Start day", "2027-02-01"),
            ("Supervisor", "Harbour Supervisors Limited"),
            ("Custodian", "Harbour Custody Nominees Limited"),
            ("Valued through", "2027-05-17"),
            ("Unit", "NBF"),
            ("Priced through", "2027-05-16"),
            ("Dealt through", "2027-05-14")
        ]);
        Regex.IsMatch(fund, "mud-warning-text[^>]*>Unit price held: 2027-05-17<").ShouldBeTrue("a held price is in the warning colour");
        Cells(fund, $"data-managed-fund-account=\"{FundAccount.Id}\"").ShouldBe(["NZD", "North Balanced Fund NZD", "Open"]);
        Cells(fund, "data-managed-fund-account=\"f1f1f1f1-0000-0000-0000-000000000002\"").ShouldBe(["USD", "Balanced dollars", "Closed"]);
        fund.ShouldNotContain("<button");
        fund.ShouldNotContain("<input");
    }

    /// <summary>BO-F2: a fund with no unit has none of its fields.</summary>
    [Test]
    public async Task ManagedFund_WithNoUnit_HasNoFieldOfAUnit()
    {
        var fund = FundPart(await GetLedgerPageAsync($"/tenants/{FundTenantId}/managed-funds/{CashFundId}"));

        Fields(fund).ShouldBe([
            ("Name", "North Cash Fund"),
            ("Base currency", "NZD"),
            ("Status", "Open"),
            ("Start day", "2027-05-01"),
            ("Supervisor", "—"),
            ("Custodian", "—"),
            ("Valued through", "Not valued yet")
        ]);
        fund.ShouldNotContain("Unit price held");
        fund.ShouldContain("This fund has no account.");
    }

    /// <summary>BO-F2: a fund of another tenant and an unknown one read the same, with nothing of the fund.</summary>
    [Test]
    public async Task ManagedFund_OfAnotherTenant_OrUnknown_SaysThatTheTenantHasNoSuchFund()
    {
        var other = await GetLedgerPageAsync($"/tenants/{TenantId}/managed-funds/{BalancedFundId}");
        var unknown = await GetLedgerPageAsync($"/tenants/{FundTenantId}/managed-funds/{Guid.Parse("5d0c1b7e-0000-0000-0000-0000000000ff")}");

        foreach (var body in new[] { other, unknown })
        {
            body.ShouldContain("This tenant has no such managed fund.");
            body.ShouldNotContain("North Balanced");
            body.ShouldNotContain("Harbour");
            body.ShouldNotContain("NBF");
            body.ShouldNotContain("<table");
            body.ShouldNotContain("specified resource");
            ButtonLabels(body).ShouldBeEmpty();
        }

        _api.FundBankAccountLists.ShouldNotContain((TenantId, BalancedFundId));
        _api.FundSafekeepingLists.ShouldNotContain((TenantId, BalancedFundId));
    }

    /// <summary>BO-F3: the bank accounts of the fund, with the connection and the statement of each.</summary>
    [Test]
    public async Task ManagedFund_ListsItsBankAccounts_WithTheirConnectionAndStatement()
    {
        var section = BankSection(await GetLedgerPageAsync($"/tenants/{FundTenantId}/managed-funds/{BalancedFundId}"));

        section.ShouldContain(
            "The bank account in which the fund's custodian holds the cash of this fund. It is not the firm's client money account. The firm can open an account of the fund in a currency once this fund has an active bank account in it.");
        Headers(section).ShouldBe(["Currency", "Bank", "Account name", "Account number", "Connection", "Statement", "Active", ""]);
        Cells(section, $"data-fund-bank-account=\"{FundBankNzdId}\"").ShouldBe(
            ["NZD", "Simulator Bank", "Harbour Custody - NBF", "SIM-NBF-NZD", "simulator", "Read 2027-05-20 02:01 UTC", "Yes", "Disable"]);
        Cells(section, $"data-fund-bank-account=\"{FundBankAudId}\"").ShouldBe(
            ["AUD", "Simulator Bank", "Harbour Custody - NBF AUD", "SIM-NBF-AUD", "simulator",
                "Failing since 2027-05-20 03:05 UTC: Bank does not know this account", "Yes", "Disable"]);
        Cells(section, $"data-fund-bank-account=\"{FundBankUsdId}\"").ShouldBe(
            ["USD", "Old Bank", "Harbour Custody - NBF USD", "OLD-NBF-USD", "other-bank", "Not read yet", "No", "Enable"]);

        var none = BankSection(await GetLedgerPageAsync($"/tenants/{FundTenantId}/managed-funds/{CashFundId}"));
        none.ShouldContain("No fund bank accounts.");
        none.ShouldNotContain("<table");
    }

    /// <summary>BO-F3: the write of a row sends its <c>rowVersion</c>, and the table is read again.</summary>
    [Test]
    public async Task ManagedFund_DisablesAndEnablesABankAccount_WithItsRowVersion_AndReadsTheTableAgain()
    {
        await using var page = await OpenFundAsync(BalancedFundId);
        _api.FundWrites.Clear();
        var before = _api.FundBankAccountLists.Count;

        await page.ClickAsync("data-fund-bank-account", FundBankNzdId.ToString(), "Disable");
        await page.ClickAsync("data-fund-bank-account", FundBankUsdId.ToString(), "Enable");

        _api.FundWrites.ShouldBe([
            $"disable bank {FundTenantId} {BalancedFundId} {FundBankNzdId} fund-bank-rv1",
            $"enable bank {FundTenantId} {BalancedFundId} {FundBankUsdId} fund-bank-rv3"
        ]);
        _api.FundBankAccountLists.Skip(before).ShouldBe([(FundTenantId, BalancedFundId), (FundTenantId, BalancedFundId)]);
    }

    /// <summary>BO-F3: a refused write is said in words under the table, and the table stays.</summary>
    [Test]
    public async Task ManagedFund_ShowsWhyABankAccountIsNotEnabled()
    {
        await using var page = await OpenFundAsync(BalancedFundId);
        _api.FundRefusal = Refusal("Currency", "The fund already has an active bank account in USD.");
        try
        {
            await page.ClickAsync("data-fund-bank-account", FundBankUsdId.ToString(), "Enable");
        }
        finally
        {
            _api.FundRefusal = null;
        }

        var section = BankSection(await page.MarkupAsync());
        section.ShouldContain("The fund already has an active bank account in USD.");
        section.ShouldNotContain("validation errors occurred");
        Cells(section, $"data-fund-bank-account=\"{FundBankUsdId}\"")[^1].ShouldBe("Enable");
    }

    /// <summary>BO-F4: the form sends its five fields and is emptied, and the table is read again.</summary>
    [Test]
    public async Task ManagedFund_AddsABankAccount_AndReadsTheTableAgain()
    {
        await using var page = await OpenFundAsync(BalancedFundId);
        Labels(AddForm(BankSection(await page.MarkupAsync()), "bank")).ShouldBe(
            ["Currency", "Bank name", "Account name", "Account number", "Bank connection"]);
        _api.FundWrites.Clear();
        var before = _api.FundBankAccountLists.Count;

        await FillBankAccountAsync(page);
        await page.SubmitAsync("Add fund bank account");

        _api.FundWrites.ShouldBe([$"add bank {FundTenantId} {BalancedFundId} NZD|New Bank|New name|NEW-1|simulator"]);
        _api.FundBankAccountLists.Skip(before).ShouldBe([(FundTenantId, BalancedFundId)]);
        (await page.MarkupAsync()).ShouldNotContain("value=\"NEW-1\"");
    }

    /// <summary>BO-F4: a 400 is shown at its field, what the person typed stays, and the table is not read again.</summary>
    [Test]
    public async Task ManagedFund_ShowsARefusedBankAccount_AtItsField()
    {
        await using var page = await OpenFundAsync(BalancedFundId);
        var before = _api.FundBankAccountLists.Count;

        await FillBankAccountAsync(page);
        await SubmitRefusedAsync(page, "Add fund bank account", Refusal("AccountNumber", "This account number is in use."));

        var form = AddForm(BankSection(await page.MarkupAsync()), "bank");
        Regex.IsMatch(form, "mud-input-helper-text[^>]*mud-input-error[^>]*>.*?This account number is in use\\.", RegexOptions.Singleline)
            .ShouldBeTrue("the message is at a field");
        form.ShouldContain("value=\"NEW-1\"");
        _api.FundBankAccountLists.Count.ShouldBe(before);
    }

    /// <summary>BO-F4: a fund that was closed since the page was read answers under no field.</summary>
    [Test]
    public async Task ManagedFund_ShowsTheSentenceOfAClosedFund_OverTheForm()
    {
        await using var page = await OpenFundAsync(BalancedFundId);

        await FillBankAccountAsync(page);
        await SubmitRefusedAsync(page, "Add fund bank account", Refusal("", "A closed managed fund cannot be changed."));

        var section = BankSection(await page.MarkupAsync());
        var sentence = section.IndexOf("A closed managed fund cannot be changed.", StringComparison.Ordinal);
        sentence.ShouldBeGreaterThan(section.IndexOf("</table>", StringComparison.Ordinal));
        sentence.ShouldBeLessThan(section.IndexOf("<form", StringComparison.Ordinal));
        AddForm(section, "bank").ShouldNotContain("A closed managed fund cannot be changed.");
    }

    /// <summary>BO-F4: no new account on a Closed fund; an account it has can still be disabled and enabled.</summary>
    [Test]
    public async Task ManagedFund_ThatIsClosed_HasNoFormForABankAccount()
    {
        var closed = BankSection(await GetLedgerPageAsync($"/tenants/{FundTenantId}/managed-funds/{OldFundId}"));
        var open = BankSection(await GetLedgerPageAsync($"/tenants/{FundTenantId}/managed-funds/{BalancedFundId}"));

        open.ShouldContain(">Add fund bank account<");
        closed.ShouldNotContain("Add fund bank account");
        closed.ShouldNotContain("<form");
        ButtonLabels(closed).ShouldBe(["Disable", "Disable", "Enable"]);
    }

    /// <summary>BO-F4: as the form of a client money account.</summary>
    [Test]
    public async Task ManagedFund_WithNoBankConnection_SaysSo_AndTheFormCannotBeSubmitted()
    {
        _api.BankConnections = [];
        try
        {
            var section = BankSection(await GetLedgerPageAsync($"/tenants/{FundTenantId}/managed-funds/{BalancedFundId}"));

            section.ShouldContain("No bank connection is configured.");
            SubmitButton(section, "Add fund bank account").ShouldContain(" disabled");
        }
        finally
        {
            _api.BankConnections = [new("simulator", "Simulator")];
        }
    }

    /// <summary>BO-F5: the safekeeping accounts of the fund, with the feed and the time of the positions of each.</summary>
    [Test]
    public async Task ManagedFund_ListsItsSafekeepingAccounts_WithTheirFeedAndPositions()
    {
        var section = SafekeepingSection(await GetLedgerPageAsync($"/tenants/{FundTenantId}/managed-funds/{BalancedFundId}"));

        section.ShouldContain(
            "The account at a custodian in which the securities of this fund are held. It is not the firm's safekeeping account.");
        Headers(section).ShouldBe(["Currency", "Custodian", "Account name", "Account number", "Connection", "Feed", "Positions as at", "Active", ""]);
        Cells(section, $"data-fund-safekeeping-account=\"{FundCustodyUsdId}\"").ShouldBe(
            ["USD", "Harbour Custody", "North Balanced Fund", "SIM-NBF-CUST-USD", "simulator", "Read 2027-05-20 02:01 UTC", "2027-05-20 02:00 UTC",
                "Yes", "Disable"]);
        Cells(section, $"data-fund-safekeeping-account=\"{FundCustodyNzdId}\"").ShouldBe(
            ["NZD", "Old Custody", "North Balanced Fund NZD", "OLD-NBF-CUST-NZD", "simulator",
                "Failing since 2027-05-20 03:05 UTC: The custodian does not know this account", "—", "No", "Enable"]);

        var none = SafekeepingSection(await GetLedgerPageAsync($"/tenants/{FundTenantId}/managed-funds/{CashFundId}"));
        none.ShouldContain("No fund safekeeping accounts.");
        none.ShouldNotContain("<table");
    }

    /// <summary>BO-F5: each write goes to the routes of the fund, and the table is read again.</summary>
    [Test]
    public async Task ManagedFund_AddsDisablesAndEnablesASafekeepingAccount_AndReadsTheTableAgain()
    {
        await using var page = await OpenFundAsync(BalancedFundId);
        Labels(AddForm(SafekeepingSection(await page.MarkupAsync()), "safekeeping")).ShouldBe(
            ["Currency", "Custodian name", "Account name", "Account number", "Custodian connection"]);
        _api.FundWrites.Clear();
        var before = _api.FundSafekeepingLists.Count;

        await page.FillAsync("Add fund safekeeping account", "Custodian name", "New Custody");
        await page.FillAsync("Add fund safekeeping account", "Account name", "New name");
        await page.FillAsync("Add fund safekeeping account", "Account number", "NEW-2");
        await page.SubmitAsync("Add fund safekeeping account");
        await page.ClickAsync("data-fund-safekeeping-account", FundCustodyUsdId.ToString(), "Disable");
        await page.ClickAsync("data-fund-safekeeping-account", FundCustodyNzdId.ToString(), "Enable");

        _api.FundWrites.ShouldBe([
            $"add safekeeping {FundTenantId} {BalancedFundId} NZD|New Custody|New name|NEW-2|simulator",
            $"disable safekeeping {FundTenantId} {BalancedFundId} {FundCustodyUsdId} fund-custody-rv1",
            $"enable safekeeping {FundTenantId} {BalancedFundId} {FundCustodyNzdId} fund-custody-rv2"
        ]);
        _api.FundSafekeepingLists.Count.ShouldBe(before + 3);
        (await page.MarkupAsync()).ShouldNotContain("value=\"NEW-2\"");
    }

    /// <summary>BO-F5: a 400 is at its field, and the sentence of a Closed fund over the form of the account it is about.</summary>
    [Test]
    public async Task ManagedFund_ShowsARefusedSafekeepingAccount_AtItsField_OrOverItsForm()
    {
        await using var page = await OpenFundAsync(BalancedFundId);

        await SubmitRefusedAsync(page, "Add fund safekeeping account", Refusal("CustodianName", "Custodian name must be 1 to 100 characters."));
        var atField = await page.MarkupAsync();
        await SubmitRefusedAsync(page, "Add fund safekeeping account", Refusal("", "A closed managed fund cannot be changed."));
        var overForm = await page.MarkupAsync();

        Regex.IsMatch(
                AddForm(SafekeepingSection(atField), "safekeeping"),
                "mud-input-helper-text[^>]*mud-input-error[^>]*>.*?Custodian name must be 1 to 100 characters\\.", RegexOptions.Singleline)
            .ShouldBeTrue("the message is at a field");
        var section = SafekeepingSection(overForm);
        section.IndexOf("A closed managed fund cannot be changed.", StringComparison.Ordinal).ShouldBeInRange(
            section.IndexOf("</table>", StringComparison.Ordinal), section.IndexOf("<form", StringComparison.Ordinal));
        section.ShouldNotContain("Custodian name must be", customMessage: "the refusal before is gone");
        BankSection(overForm).ShouldNotContain("A closed managed fund cannot be changed.");
    }

    /// <summary>BO-F5: as the form of the firm's safekeeping account.</summary>
    [Test]
    public async Task ManagedFund_WithNoCustodianConnection_SaysSo_AndTheFormCannotBeSubmitted()
    {
        _api.CustodianConnections = [];
        try
        {
            var section = SafekeepingSection(await GetLedgerPageAsync($"/tenants/{FundTenantId}/managed-funds/{BalancedFundId}"));

            section.ShouldContain("No custodian connection is configured.");
            SubmitButton(section, "Add fund safekeeping account").ShouldContain(" disabled");
        }
        finally
        {
            _api.CustodianConnections = [new("simulator", "Simulator")];
        }
    }

    /// <summary>BO-F5: no new account on a Closed fund.</summary>
    [Test]
    public async Task ManagedFund_ThatIsClosed_HasNoFormForASafekeepingAccount()
    {
        var closed = SafekeepingSection(await GetLedgerPageAsync($"/tenants/{FundTenantId}/managed-funds/{OldFundId}"));

        closed.ShouldNotContain("Add fund safekeeping account");
        closed.ShouldNotContain("<form");
        ButtonLabels(closed).ShouldBe(["Disable", "Enable"]);
    }

    /// <summary>BO-F13: the page of a fund writes its bank and safekeeping accounts and nothing else, and the Back Office has no call
    /// that writes a fund, a price, an instruction or a charge.</summary>
    [Test]
    public async Task ManagedFund_HasNoWriteOnTheFundItself()
    {
        var body = await GetLedgerPageAsync($"/tenants/{FundTenantId}/managed-funds/{BalancedFundId}");

        ButtonLabels(body).ShouldBe([
            "Disable", "Disable", "Enable", "Add fund bank account", "Disable", "Enable", "Add fund safekeeping account"
        ]);
        typeof(IPlatformApi).GetMethods().Select(method => method.Name)
            .Where(name => Regex.IsMatch(name, "Fund|Price|Dealing|Instruction|Charge|Expense"))
            .Except(typeof(IPlatformApi).GetMethods().Select(method => method.Name).Where(name => name.StartsWith("Get") || name.StartsWith("List")))
            .Order().ShouldBe([
                "CreateFundBankAccountAsync", "CreateFundSafekeepingAccountAsync", "DisableFundBankAccountAsync", "DisableFundSafekeepingAccountAsync",
                "EnableFundBankAccountAsync", "EnableFundSafekeepingAccountAsync"
            ]);
    }

    /// <summary>The section of the safekeeping accounts of a fund, to the end of the page.</summary>
    private static string SafekeepingSection(string body)
    {
        var start = body.IndexOf(">Fund safekeeping accounts<", StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, "no section Fund safekeeping accounts");
        return body[start..];
    }

    private static async Task FillBankAccountAsync(LivePage page)
    {
        await page.FillAsync("Add fund bank account", "Bank name", "New Bank");
        await page.FillAsync("Add fund bank account", "Account name", "New name");
        await page.FillAsync("Add fund bank account", "Account number", "NEW-1");
    }

    private async Task SubmitRefusedAsync(LivePage page, string submitLabel, PlatformApiException refusal)
    {
        _api.FundRefusal = refusal;
        try
        {
            await page.SubmitAsync(submitLabel);
        }
        finally
        {
            _api.FundRefusal = null;
        }
    }

    /// <summary>The form of a new bank or safekeeping account in its section.</summary>
    private static string AddForm(string section, string kind)
    {
        var form = Regex.Match(section, "<form.*?</form>", RegexOptions.Singleline);
        form.Success.ShouldBeTrue($"no form for a {kind} account");
        return form.Value;
    }

    private Task<LivePage> OpenFundAsync(Guid fundId) =>
        LivePage.OpenAsync<TenantManagedFund>(
            _factory.Services, new Dictionary<string, object?> { ["TenantId"] = FundTenantId, ["FundId"] = fundId });

    /// <summary>A 400 of the API with one message at a field, or at none.</summary>
    private static PlatformApiException Refusal(string field, string message) =>
        new(400, $$"""{"title":"One or more validation errors occurred.","status":400,"errors":{"{{field}}":["{{message}}"]} }""");

    /// <summary>The section of the bank accounts of a fund: to the heading of its safekeeping accounts.</summary>
    private static string BankSection(string body)
    {
        var start = body.IndexOf(">Fund bank accounts<", StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, "no section Fund bank accounts");
        var end = body.IndexOf(">Fund safekeeping accounts<", start, StringComparison.Ordinal);
        return end < 0 ? body[start..] : body[start..end];
    }

    /// <summary>The part of the page of a fund that is about the fund itself and its accounts: to the heading of its state
    /// (back-office-fund-tax BO-T4).</summary>
    private static string FundPart(string body)
    {
        var start = body.IndexOf(">Managed fund</h4>", StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, "no heading of the page of a fund");
        var state = body.IndexOf(">State<", start, StringComparison.Ordinal);
        var end = state < 0 ? body.IndexOf(">Fund bank accounts<", start, StringComparison.Ordinal) : state;
        return end < 0 ? body[start..] : body[start..end];
    }

    /// <summary>The rows of a table of two columns: a header cell and its value.</summary>
    private static List<(string Label, string Value)> Fields(string markup) =>
        Regex.Matches(markup, "<tr><th>([^<]*)</th>\\s*<td>([^<]*)</td></tr>")
            .Select(match => (match.Groups[1].Value, match.Groups[2].Value)).ToList();

    /// <summary>The headers of every table of the markup, in their order.</summary>
    private static List<string> Headers(string markup) =>
        Regex.Matches(markup, "<th[^>]*>([^<]*)</th>").Select(match => match.Groups[1].Value).ToList();

    /// <summary>The labels of the form fields of the markup, in their order.</summary>
    private static List<string> Labels(string markup) =>
        Regex.Matches(markup, "<label[^>]*>([^<]+)</label>").Select(match => match.Groups[1].Value.Trim()).ToList();

    /// <summary>One section of the configuration page: from its heading to the next one.</summary>
    private static string ConfigSection(string body, string heading, string next)
    {
        var start = body.IndexOf($">{heading}<", StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, $"no section {heading}");
        var end = body.IndexOf($">{next}<", start, StringComparison.Ordinal);
        end.ShouldBeGreaterThan(start, $"no section {next} after {heading}");
        return body[start..end];
    }

    private static List<string> FundRow(string section, Guid id) => Cells(section, $"data-managed-fund=\"{id}\"");

    /// <summary>The text of each cell of the row with the marker, without its tags.</summary>
    private static List<string> Cells(string markup, string marker)
    {
        var row = Regex.Match(markup, $"<tr[^>]*{Regex.Escape(marker)}.*?</tr>", RegexOptions.Singleline);
        row.Success.ShouldBeTrue($"no row {marker}");
        return Regex.Matches(row.Value, "<td[^>]*>(.*?)</td>", RegexOptions.Singleline)
            .Select(cell => Regex.Replace(Regex.Replace(cell.Groups[1].Value, "<[^>]*>", " "), "\\s+", " ").Trim())
            .ToList();
    }

    /// <summary>BO-F12: the list names the fund where a row shows the market data connection.</summary>
    [Test]
    public async Task Instruments_ShowTheFundOfAUnit()
    {
        var body = await GetAsync($"/instruments?tenantId={FundTenantId}");

        Regex.Matches(body, "Unit of ").Count.ShouldBe(1);
        var mark = body.IndexOf("Unit of North Balanced Fund<", StringComparison.Ordinal);
        mark.ShouldBeGreaterThan(body.IndexOf(">NBF<", StringComparison.Ordinal));
        mark.ShouldBeLessThan(body.IndexOf(">VTI<", StringComparison.Ordinal));
        body.ShouldNotContain("Prices from");
    }

    /// <summary>BO-F12: the page of a unit says where its price comes from and has none of the writes that the server refuses.
    /// The tax attributes and the asset categories stay.</summary>
    [Test]
    public async Task InstrumentDetail_OfAUnit_NamesItsFund_AndHasNoChangeDisableOrEnable()
    {
        var unit = await GetAsync($"/instruments/{UnitInstrumentId}");
        var share = await GetAsync($"/instruments/{InstrumentId}");

        unit.ShouldContain(
            "Unit of North Balanced Fund. The platform works out its price for each pricing day of the fund; no market data connection is asked for it.");
        unit.ShouldNotContain("Prices from");
        Regex.IsMatch(unit, ">Name</[^>]+>\\s*<[^>]+>North Balanced Fund<").ShouldBeTrue("the name, as text");
        ButtonLabels(unit).ShouldBe(["Add tax year", "Save tax attributes", "Add category", "Save asset categories"]);
        unit.ShouldNotContain("value=\"NBF\"");
        ButtonLabels(share).ShouldBe(["Save", "Add tax year", "Save tax attributes", "Add category", "Save asset categories", "Disable"]);
        share.ShouldNotContain("Unit of");
    }

    /// <summary>The labels of the text buttons of a page, in their order, without "Sign out" of the layout.</summary>
    private static List<string> ButtonLabels(string body) =>
        Regex.Matches(body, "<button[^>]*><span class=\"mud-button-label\">([^<]*)<").Select(match => match.Groups[1].Value)
            .Where(label => label != "Sign out").ToList();

    /// <summary>The markup of one component of the host, with entities decoded.</summary>
    private async Task<string> RenderAsync<TComponent>(IDictionary<string, object?> parameters)
        where TComponent : IComponent
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await using var renderer = new HtmlRenderer(scope.ServiceProvider, scope.ServiceProvider.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
            WebUtility.HtmlDecode((await renderer.RenderComponentAsync<TComponent>(ParameterView.FromDictionary(parameters))).ToHtmlString()));
    }

    private sealed partial class StubApi
    {
        private static IReadOnlyList<ValuationRunItem> FundRuns() =>
        [
            new ValuationRunItem(BusyRunId, new DateOnly(2027, 5, 18), "Scheduled", 5, 0, 5, 0, AccountsWaiting: 4, FundsProcessed: 3,
                FundsFailed: 1, FundsWaiting: 2, FundDaysValued: 8, FundDaysIncomplete: 5, UnitPricesPublished: 6, UnitPricesHeld: 7,
                InstructionsDealt: 9, InstructionsRejected: 10, FundChargePayments: 11),
            new ValuationRunItem(QuietRunId, new DateOnly(2027, 5, 17), "Scheduled", 5, 0, 5, 0, FundsProcessed: 3, FundDaysValued: 3)
        ];

        public List<Guid> FirmBankAccountLists { get; } = [];

        public Task<IReadOnlyList<FirmBankAccountItem>> ListFirmBankAccountsAsync(Guid tenantId, CancellationToken cancellationToken = default)
        {
            FirmBankAccountLists.Add(tenantId);
            var active = new FirmBankAccountItem(FirmNzdId, "NZD", "Simulator Bank", "North Advisory Ltd", "02-0100-0000009-00", true, "firm-rv1");
            var inactive = new FirmBankAccountItem(FirmUsdId, "USD", "Old Bank", "North Advisory Ltd USD", "38-9000-0000009-00", false, "firm-rv2");
            return Task.FromResult<IReadOnlyList<FirmBankAccountItem>>(
                tenantId == FundTenantId ? [active, inactive] : tenantId == UnpaidTenantId ? [inactive] : []);
        }

        public async Task<Guid> CreateFirmBankAccountAsync(
            Guid tenantId, string currency, string bankName, string accountName, string accountNumber,
            CancellationToken cancellationToken = default)
        {
            await WriteFund($"add firm {tenantId} {currency}|{bankName}|{accountName}|{accountNumber}");
            return FirmNzdId;
        }

        public Task DisableFirmBankAccountAsync(Guid tenantId, Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
            WriteFund($"disable firm {tenantId} {id} {rowVersion}");

        public Task EnableFirmBankAccountAsync(Guid tenantId, Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
            WriteFund($"enable firm {tenantId} {id} {rowVersion}");

        public List<Guid> ManagedFundLists { get; } = [];

        /// <summary>FundTenantId has three funds: with a unit whose price is held, with no unit and no value yet, and Closed.
        /// UnpaidTenantId and RegisterTenantId have one.</summary>
        public Task<IReadOnlyList<ManagedFundItem>> ListManagedFundsAsync(Guid tenantId, CancellationToken cancellationToken = default)
        {
            ManagedFundLists.Add(tenantId);
            return Task.FromResult<IReadOnlyList<ManagedFundItem>>(
                tenantId == FundTenantId ? [BalancedFund, CashFund, OldFund]
                : tenantId == UnpaidTenantId || tenantId == RegisterTenantId ? [CashFund with { TenantId = tenantId }]
                : TaxFunds.Where(fund => fund.TenantId == tenantId).ToList());
        }

        public List<(Guid TenantId, Guid FundId)> FundBankAccountLists { get; } = [];

        /// <summary>Every write on an account of a fund or of the firm, as "disable bank tenant fund account rowVersion".</summary>
        public List<string> FundWrites { get; } = [];

        /// <summary>When set, every write on an account of a fund or of the firm is refused with it.</summary>
        public PlatformApiException? FundRefusal { get; set; }

        public Task<IReadOnlyList<ClientMoneyAccountItem>> ListFundBankAccountsAsync(
            Guid tenantId, Guid fundId, CancellationToken cancellationToken = default)
        {
            FundBankAccountLists.Add((tenantId, fundId));
            var at = new DateTimeOffset(2027, 5, 20, 2, 1, 7, TimeSpan.Zero);
            return Task.FromResult<IReadOnlyList<ClientMoneyAccountItem>>(fundId == CashFundId
                ? []
                :
                [
                    new ClientMoneyAccountItem(
                        FundBankNzdId, tenantId, "NZD", "Simulator Bank", "Harbour Custody - NBF", "SIM-NBF-NZD", true, "fund-bank-rv1",
                        DateTimeOffset.UnixEpoch, "simulator", new ClientMoneyAccountFeed(at, null, null)),
                    new ClientMoneyAccountItem(
                        FundBankAudId, tenantId, "AUD", "Simulator Bank", "Harbour Custody - NBF AUD", "SIM-NBF-AUD", true, "fund-bank-rv2",
                        DateTimeOffset.UnixEpoch, "simulator", new ClientMoneyAccountFeed(null, at.AddMinutes(64), "UnknownAccount")),
                    new ClientMoneyAccountItem(
                        FundBankUsdId, tenantId, "USD", "Old Bank", "Harbour Custody - NBF USD", "OLD-NBF-USD", false, "fund-bank-rv3",
                        DateTimeOffset.UnixEpoch, "other-bank")
                ]);
        }

        public async Task<Guid> CreateFundBankAccountAsync(
            Guid tenantId, Guid fundId, string currency, string bankName, string accountName, string accountNumber, string bankConnection,
            CancellationToken cancellationToken = default)
        {
            await WriteFund($"add bank {tenantId} {fundId} {currency}|{bankName}|{accountName}|{accountNumber}|{bankConnection}");
            return FundBankNzdId;
        }

        public Task DisableFundBankAccountAsync(
            Guid tenantId, Guid fundId, Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
            WriteFund($"disable bank {tenantId} {fundId} {id} {rowVersion}");

        public Task EnableFundBankAccountAsync(
            Guid tenantId, Guid fundId, Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
            WriteFund($"enable bank {tenantId} {fundId} {id} {rowVersion}");

        public List<(Guid TenantId, Guid FundId)> FundSafekeepingLists { get; } = [];

        public Task<IReadOnlyList<SafekeepingAccountItem>> ListFundSafekeepingAccountsAsync(
            Guid tenantId, Guid fundId, CancellationToken cancellationToken = default)
        {
            FundSafekeepingLists.Add((tenantId, fundId));
            var at = new DateTimeOffset(2027, 5, 20, 2, 1, 7, TimeSpan.Zero);
            return Task.FromResult<IReadOnlyList<SafekeepingAccountItem>>(fundId == CashFundId
                ? []
                :
                [
                    new SafekeepingAccountItem(
                        FundCustodyUsdId, "USD", "Harbour Custody", "North Balanced Fund", "SIM-NBF-CUST-USD", "simulator", true, "fund-custody-rv1",
                        new CustodianFeedState(at, null, null, at.AddMinutes(-1))),
                    new SafekeepingAccountItem(
                        FundCustodyNzdId, "NZD", "Old Custody", "North Balanced Fund NZD", "OLD-NBF-CUST-NZD", "simulator", false, "fund-custody-rv2",
                        new CustodianFeedState(null, at.AddMinutes(64), "UnknownAccount", null))
                ]);
        }

        public async Task<Guid> CreateFundSafekeepingAccountAsync(
            Guid tenantId, Guid fundId, string currency, string custodianName, string accountName, string accountNumber, string custodianConnection,
            CancellationToken cancellationToken = default)
        {
            await WriteFund($"add safekeeping {tenantId} {fundId} {currency}|{custodianName}|{accountName}|{accountNumber}|{custodianConnection}");
            return FundCustodyUsdId;
        }

        public Task DisableFundSafekeepingAccountAsync(
            Guid tenantId, Guid fundId, Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
            WriteFund($"disable safekeeping {tenantId} {fundId} {id} {rowVersion}");

        public Task EnableFundSafekeepingAccountAsync(
            Guid tenantId, Guid fundId, Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
            WriteFund($"enable safekeeping {tenantId} {fundId} {id} {rowVersion}");

        private Task WriteFund(string write)
        {
            FundWrites.Add(write);
            return FundRefusal is null ? Task.CompletedTask : throw FundRefusal;
        }

        public Task<ManagedFundItem> GetManagedFundAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(
                new[] { BalancedFund, CashFund, OldFund }.Concat(TaxFunds).SingleOrDefault(fund => fund.Id == id)
                ?? throw new PlatformApiException(404, """{"title":"The specified resource was not found.","status":404}"""));

        private static readonly ManagedFundItem BalancedFund = new(
            BalancedFundId, FundTenantId, "North Balanced Fund", "NZD", new DateOnly(2027, 2, 1), "Harbour Supervisors Limited",
            "Harbour Custody Nominees Limited", "Open", new DateOnly(2027, 5, 17),
            new ManagedFundUnitItem("NBF", new DateOnly(2027, 5, 16), new DateOnly(2027, 5, 17), new DateOnly(2027, 5, 14)),
            [
                new ManagedFundAccountItem(FundAccount.Id, "NZD", "North Balanced Fund NZD", "Open"),
                new ManagedFundAccountItem(Guid.Parse("f1f1f1f1-0000-0000-0000-000000000002"), "USD", "Balanced dollars", "Closed")
            ]);

        private static readonly ManagedFundItem CashFund = new(
            CashFundId, FundTenantId, "North Cash Fund", "NZD", new DateOnly(2027, 5, 1), null, null, "Open", null, null, []);

        private static readonly ManagedFundItem OldFund = new(
            OldFundId, FundTenantId, "North Old Fund", "USD", new DateOnly(2026, 1, 5), null, null, "Closed", new DateOnly(2027, 5, 17),
            new ManagedFundUnitItem("NOF", new DateOnly(2027, 5, 17), null, new DateOnly(2027, 5, 17)), []);

        private static InstrumentItem UnitInstrument() =>
            new(UnitInstrumentId, FundTenantId, "NBF", "North Balanced Fund", "NZD", true, "rv1",
                ManagedFundId: BalancedFundId, ManagedFundName: "North Balanced Fund");

        /// <summary>A check in which only the register of a fund differs.</summary>
        private static LedgerCheckItem RegisterCheck(Guid? accountId, DateTimeOffset readAt) =>
            new(RegisterTenantId, accountId, readAt, new LedgerCheckCounts(3, 2, 1), false, [], [],
            [
                new LedgerCheckUnitRegister(
                    new LedgerManagedFundRef(BalancedFundId, "North Balanced Fund"), new LedgerUnitRef(UnitInstrumentId, "NBF"), E5,
                    1000.5m, 990.25m, -10.25m)
            ]);

        private static LedgerCheckHolding FundHolding() => AaaHolding() with { Account = FundAccount };

        private static LedgerReplayItem FundRecord() => RepairRecord() with { Id = FundRecordId, TenantId = FundTenantId, Account = FundAccount };
    }
}
