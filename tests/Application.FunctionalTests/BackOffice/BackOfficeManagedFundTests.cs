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
    private static readonly Guid BalancedFundId = Guid.Parse("5d0c1b7e-3a52-4f0e-9c1d-7b2e4a6f8c10");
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
        private static LedgerCheckHolding FundHolding() => AaaHolding() with { Account = FundAccount };

        private static LedgerReplayItem FundRecord() => RepairRecord() with { Id = FundRecordId, TenantId = FundTenantId, Account = FundAccount };
    }
}
