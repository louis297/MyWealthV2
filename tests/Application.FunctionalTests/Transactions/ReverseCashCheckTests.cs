using System.Net;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using static MyWealthV2.Application.FunctionalTests.LedgerChecks.LedgerCheckHttp;
using static MyWealthV2.Application.FunctionalTests.LedgerChecks.PostedBeforeTheEntryCheck;
using static MyWealthV2.Application.FunctionalTests.Transactions.BackdatedHttp;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>
/// Reverse-in-any-order R13–R17: a hand reverse on an External account that takes cash away is checked along the cash
/// walk without reversed pairs and without the original; a reverse on a Custodial account keeps the balance of now
/// (examples 3 and 5).
/// </summary>
[Parallelizable]
public class ReverseCashCheckTests : TestBase
{
    private const string BelowZeroMessage = "Reversing this transaction would leave the cash balance below zero on {0} (UTC).";

    [Test]
    public async Task Example3_TheReverseOfV3_Returns400WithTheDateOfV4_AndWritesNothing()
    {
        var world = await Example3Async();
        var before = await TenantStateAsync(world.TenantId);

        var response = await CustodialHttp.ReverseAsync(world.Token, world.T["V3"]);

        (await RefusalAsync(response)).ShouldBe([string.Format(BelowZeroMessage, "2026-05-20")]);
        (await TenantStateAsync(world.TenantId)).ShouldBe(before);
    }

    [Test]
    public async Task Example3_TheReverseOfV1_Returns400WithTheDateOfV2()
    {
        var world = await Example3Async();

        var response = await CustodialHttp.ReverseAsync(world.Token, world.T["V1"]);

        (await RefusalAsync(response)).ShouldBe([string.Format(BelowZeroMessage, "2026-05-02")]);
    }

    [Test]
    public async Task Example3_TheReverseOfV5_Returns201()
    {
        var world = await Example3Async();

        await CreatedAsync(await CustodialHttp.ReverseAsync(world.Token, world.T["V5"]));

        (await CustodialHttp.CashBalanceAsync(world.Token, world.AccountId)).ShouldBe(1000m);
    }

    [Test]
    public async Task Example5_TheReverseOfY1_IsRefused_UntilTheCorrectionIsEntered()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var g5 = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "G5", "Brokerage", "USD");
        var y1 = await PostAsync(token, Cash(g5, "TransferIn", 3000m, "2026-07-01T01:00:00Z"));
        await PostAsync(token, Cash(g5, "TransferOut", -2400m, "2026-07-05T01:00:00Z"));
        await PostAsync(token, Cash(g5, "TransferIn", 5000m, "2026-07-20T01:00:00Z"));

        var refused = await CustodialHttp.ReverseAsync(token, y1);
        await CreatedAsync(await CustodialHttp.PostAsync(token, Cash(g5, "TransferIn", 2500m, "2026-07-01T01:00:00Z")));
        await CreatedAsync(await CustodialHttp.ReverseAsync(token, y1));

        (await RefusalAsync(refused)).ShouldBe([string.Format(BelowZeroMessage, "2026-07-05")]);
        (await CustodialHttp.CashBalanceAsync(token, g5)).ShouldBe(5100m);
        AccountRows(await ReadAsync(tenant.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task TheReverseOfATransferOutOrOfABuy_IsNeverRefusedByTheCashCheck()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var account = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "Spent", "Brokerage", "USD");
        var instrument = await CustodialHttp.CreateInstrumentAsync(token, "SSS", "USD", price: null);
        await PostAsync(token, Cash(account, "TransferIn", 1000m, "2026-06-01T01:00:00Z"));
        var buy = await PostAsync(token, Trade(account, "Buy", instrument, 10m, 10.00m, "2026-06-03T01:00:00Z"));
        var transferOut = await PostAsync(token, Cash(account, "TransferOut", -500m, "2026-06-05T01:00:00Z"));
        await PostAsync(token, Cash(account, "TransferIn", 2000m, "2026-06-20T01:00:00Z"));
        // A later step below 0 (−400 on 10 June), written before the entry check: a reverse that adds cash is not
        // checked against it.
        await InsertCashAsync(account, "TransferOut", -800m, "2026-06-10T01:00:00Z");

        await CreatedAsync(await CustodialHttp.ReverseAsync(token, transferOut));
        await CreatedAsync(await CustodialHttp.ReverseAsync(token, buy));

        (await CustodialHttp.CashBalanceAsync(token, account)).ShouldBe(2200m);
    }

    [Test]
    public async Task ALaterStepThatWasAlreadyBelow0_RefusesAReverseThatTakesCash()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var account = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "Below", "Brokerage", "USD");
        await PostAsync(token, Cash(account, "TransferIn", 1000m, "2026-06-01T01:00:00Z"));
        var deposit = await PostAsync(token, Cash(account, "TransferIn", 500m, "2026-06-02T01:00:00Z"));
        await PostAsync(token, Cash(account, "TransferIn", 1000m, "2026-06-20T01:00:00Z"));
        // Written before the entry check: the step of 10 June is already −200.
        await InsertCashAsync(account, "TransferOut", -1700m, "2026-06-10T01:00:00Z");

        var response = await CustodialHttp.ReverseAsync(token, deposit);

        (await RefusalAsync(response)).ShouldBe([string.Format(BelowZeroMessage, "2026-06-10")]);
    }

    [Test]
    public async Task ATransferBetweenTwoExternalAccounts_ChecksTheAccountThatReceived()
    {
        var world = await TwoAccountsAsync("USD");
        var transfer = await CreatedAsync(await CustodialHttp.PostAsync(
            world.Token, Transfer(world.From, world.To, 500m, "2026-03-02T01:00:00Z"), TransferPath));
        await PostAsync(world.Token, Cash(world.To, "TransferOut", -400m, "2026-03-05T01:00:00Z"));
        await PostAsync(world.Token, Cash(world.To, "TransferIn", 1000m, "2026-03-20T01:00:00Z"));

        var response = await CustodialHttp.ReverseAsync(world.Token, transfer);

        (await RefusalAsync(response)).ShouldBe([string.Format(BelowZeroMessage, "2026-03-05")]);
    }

    [Test]
    public async Task ATransferBetweenTwoExternalAccounts_DoesNotCheckTheAccountThatGave()
    {
        var world = await TwoAccountsAsync("USD");
        var transfer = await CreatedAsync(await CustodialHttp.PostAsync(
            world.Token, Transfer(world.From, world.To, 500m, "2026-03-02T01:00:00Z"), TransferPath));
        await PostAsync(world.Token, Cash(world.From, "TransferOut", -500m, "2026-03-05T01:00:00Z"));

        await CreatedAsync(await CustodialHttp.ReverseAsync(world.Token, transfer));

        (await CustodialHttp.CashBalanceAsync(world.Token, world.To)).ShouldBe(0m);
    }

    [Test]
    public async Task AConversionBetweenTwoExternalAccounts_ChecksTheAccountThatReceived_AndNotTheOther()
    {
        var world = await TwoAccountsAsync("NZD");
        var conversion = await CreatedAsync(await CustodialHttp.PostAsync(
            world.Token, Conversion(world.From, world.To, 500m, 800m, "2026-03-02T01:00:00Z"), FxPath));
        await PostAsync(world.Token, Cash(world.To, "TransferOut", -600m, "2026-03-05T01:00:00Z"));
        await PostAsync(world.Token, Cash(world.To, "TransferIn", 1000m, "2026-03-20T01:00:00Z"));
        var accepted = await CreatedAsync(await CustodialHttp.PostAsync(
            world.Token, Conversion(world.From, world.To, 100m, 160m, "2026-03-21T01:00:00Z"), FxPath));
        await PostAsync(world.Token, Cash(world.From, "TransferOut", -400m, "2026-03-22T01:00:00Z"));

        var refused = await CustodialHttp.ReverseAsync(world.Token, conversion);
        await CreatedAsync(await CustodialHttp.ReverseAsync(world.Token, accepted));

        (await RefusalAsync(refused)).ShouldBe([string.Format(BelowZeroMessage, "2026-03-05")]);
    }

    [Test]
    public async Task ATransferBetweenTwoCustodialAccounts_IsReversedByTheBalanceOfNowOnly()
    {
        var (_, _, ned, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var from = await CustodialHttp.OpenCustodialAsync(token, ned.PublicId, "First");
        var to = await CustodialHttp.OpenCustodialAsync(token, ned.PublicId, "Second");
        (await CustodialHttp.FundAsync(token, from, 1000m)).StatusCode.ShouldBe(HttpStatusCode.Created);
        var transfer = await CreatedAsync(await CustodialHttp.PostAsync(token, new Dictionary<string, object?>
        {
            ["fromAccountId"] = from,
            ["toAccountId"] = to,
            ["amount"] = 300m
        }, TransferPath));
        // Rows booked after the transfer: walked without it, the first would be below 0.
        var later = DateTimeOffset.UtcNow.AddMinutes(1);
        await InsertCashAsync(to, "TransferOut", -300m, later.ToString("o"));
        await InsertCashAsync(to, "TransferIn", 300m, later.AddMinutes(1).ToString("o"));

        await CreatedAsync(await CustodialHttp.ReverseAsync(token, transfer));

        (await CustodialHttp.CashBalanceAsync(token, to)).ShouldBe(0m);
    }

    /// <summary>Example 3: V1…V5 on G3 / LLL.</summary>
    private static async Task<CashWorld> Example3Async()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var g3 = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "G3", "Brokerage", "USD");
        var lll = await CustodialHttp.CreateInstrumentAsync(token, "LLL", "USD", price: null);
        var t = new Dictionary<string, Guid>
        {
            ["V1"] = await PostAsync(token, Cash(g3, "TransferIn", 3000m, "2026-05-01T01:00:00Z")),
            ["V2"] = await PostAsync(token, Trade(g3, "Buy", lll, 100m, 10.00m, "2026-05-02T01:00:00Z")),
            ["V3"] = await PostAsync(token, Trade(g3, "Sell", lll, 100m, 12.00m, "2026-05-10T01:00:00Z")),
            ["V4"] = await PostAsync(token, Trade(g3, "Buy", lll, 200m, 11.00m, "2026-05-20T01:00:00Z")),
            ["V5"] = await PostAsync(token, Cash(g3, "TransferIn", 4000m, "2026-05-25T01:00:00Z"))
        };
        return new CashWorld(tenant.Id, token, g3, t);
    }

    /// <summary>A USD from Account with 1,000 on 1 March and a to Account in <paramref name="toCurrency"/> with
    /// nothing.</summary>
    private static async Task<TwoAccounts> TwoAccountsAsync(string toCurrency)
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var from = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "From", "Brokerage", "USD");
        var to = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "To", "Brokerage", toCurrency);
        await PostAsync(token, Cash(from, "TransferIn", 1000m, "2026-03-01T01:00:00Z"));
        return new TwoAccounts(tenant.Id, token, from, to);
    }

    private sealed record CashWorld(int TenantId, string Token, Guid AccountId, IReadOnlyDictionary<string, Guid> T);

    private sealed record TwoAccounts(int TenantId, string Token, Guid From, Guid To);
}
