using System.Net;
using MyWealthV2.Application.FunctionalTests.Accounts;
using static MyWealthV2.Application.FunctionalTests.Custody.CustodialHttp;
using static MyWealthV2.Application.FunctionalTests.LedgerChecks.PostedBeforeTheEntryCheck;
using static MyWealthV2.Application.FunctionalTests.Transactions.BackdatedHttp;

namespace MyWealthV2.Application.FunctionalTests.Custody;

/// <summary>Outside-date booking R39, backdated entries R3: a hand write on a Custodial account books at the platform
/// time, is not checked along a walk and causes no ledger replay. Only the four flows of outside-date booking R4 can be
/// booked on an outside date (their tests are under BankFeed, Broker and InKindTransfers).</summary>
[Parallelizable]
public class CustodialHandEntryTests : TestBase
{
    [Test]
    public async Task ATransferBetweenTwoCustodialAccounts_RunsNoEntryCheck_AndWritesNoRecord()
    {
        var (tenant, _, ned, tokens) = await AccountHttp.SignInTenantAdmin();
        var from = await OpenCustodialAsync(tokens.AccessToken, ned.PublicId, "First");
        var to = await OpenCustodialAsync(tokens.AccessToken, ned.PublicId, "Second");
        (await FundAsync(tokens.AccessToken, from, 1000m)).StatusCode.ShouldBe(HttpStatusCode.Created);
        // Rows booked after the server's time: walked with the transfer in its place, a step would be below 0.
        var later = DateTimeOffset.UtcNow.AddMinutes(1);
        await InsertCashAsync(from, "TransferOut", -1000m, later.ToString("o"));
        await InsertCashAsync(from, "TransferIn", 1000m, later.AddMinutes(1).ToString("o"));

        var response = await PostAsync(tokens.AccessToken, new Dictionary<string, object?>
        {
            ["fromAccountId"] = from,
            ["toAccountId"] = to,
            ["amount"] = 100m
        }, TransferPath);

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        (await ReplayCountAsync(tenant.Id)).ShouldBe(0);
        using var item = await GetTransactionAsync(tokens.AccessToken, await ReadIdAsync(response));
        item.RootElement.GetProperty("bookedAt").GetDateTimeOffset().ShouldBeLessThan(later);
    }
}
