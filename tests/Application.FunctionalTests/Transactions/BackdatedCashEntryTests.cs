using System.Net;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using static MyWealthV2.Application.FunctionalTests.LedgerChecks.PostedBeforeTheEntryCheck;
using static MyWealthV2.Application.FunctionalTests.Transactions.BackdatedHttp;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>
/// Backdated entries R2, R4–R11, R35: the cash of an External account is walked with the entry in its place, and an
/// entry that takes cash is refused when a balance from its own step on is below 0 (examples 3, 4 and 7).
/// </summary>
[Parallelizable]
public class BackdatedCashEntryTests : TestBase
{
    [TestCase("2026-05-05T01:00:00Z", "The cash balance would be below zero on 2026-05-05 (UTC).")]
    [TestCase("2026-05-15T01:00:00Z", "The cash balance would be below zero on 2026-05-20 (UTC).")]
    public async Task Example3_ATransferOutOf2500_IsRefusedWithTheDate_AndWritesNothing(string bookedAt, string message)
    {
        var world = await Example3Async();
        var before = await TenantStateAsync(world.TenantId);
        var key = Guid.NewGuid();

        var response = await CustodialHttp.PostAsync(world.Token, Cash(world.AccountId, "TransferOut", -2500m, bookedAt), idempotencyKey: key);

        (await RefusalAsync(response)).ShouldBe([message]);
        (await TenantStateAsync(world.TenantId)).ShouldBe(before);
        (await CustodialHttp.IdempotencyRecordExistsAsync(key)).ShouldBeFalse();
    }

    [TestCase("2026-05-15T01:00:00Z", -700)]
    [TestCase("2026-05-26T01:00:00Z", -2500)]
    public async Task Example3_ATransferOutWhoseStepsHold_IsAccepted(string bookedAt, decimal amount)
    {
        var world = await Example3Async();

        await CreatedAsync(await CustodialHttp.PostAsync(world.Token, Cash(world.AccountId, "TransferOut", amount, bookedAt)));
    }

    [Test]
    public async Task ABackdatedBuy_ThatTakesMoreThanALaterStepLeaves_IsRefused()
    {
        var world = await Example3Async();
        var before = await TenantStateAsync(world.TenantId);

        var response = await CustodialHttp.PostAsync(
            world.Token, Trade(world.AccountId, "Buy", world.InstrumentId, 100m, 25.00m, "2026-05-15T01:00:00Z"));

        (await RefusalAsync(response)).ShouldBe(["The cash balance would be below zero on 2026-05-20 (UTC)."]);
        (await TenantStateAsync(world.TenantId)).ShouldBe(before);
    }

    [Test]
    public async Task ABackdatedNegativeInterest_IsChecked()
    {
        var world = await Example3Async();

        var response = await CustodialHttp.PostAsync(world.Token, Cash(world.AccountId, "Interest", -2500m, "2026-05-15T01:00:00Z"));

        (await RefusalAsync(response)).ShouldBe(["The cash balance would be below zero on 2026-05-20 (UTC)."]);
    }

    [Test]
    public async Task ABackdatedCloseOut_IsCheckedAlongTheWalk()
    {
        var world = await Example3Async();

        // A CloseOut equals the balance of now, 6,100; on 15 May the Account held 3,200.
        var response = await CustodialHttp.PostAsync(world.Token, Cash(world.AccountId, "CloseOut", -6100m, "2026-05-15T01:00:00Z"));

        (await RefusalAsync(response)).ShouldBe(["The cash balance would be below zero on 2026-05-15 (UTC)."]);
    }

    [Test]
    public async Task AnEntryWithNothingAfterIt_GetsTheMessageOfNow()
    {
        var world = await Example3Async();

        var response = await CustodialHttp.PostAsync(world.Token, Cash(world.AccountId, "TransferOut", -6100.01m, "2026-05-26T01:00:00Z"));

        (await RefusalAsync(response)).ShouldBe(["Cash balance cannot become negative."]);
    }

    [Test]
    public async Task Example4_ATransferInDatedBeforeAStepBelow0_IsAccepted()
    {
        var world = await Example4Async();

        await CreatedAsync(await CustodialHttp.PostAsync(world.Token, Cash(world.AccountId, "TransferIn", 400m, "2026-05-31T01:00:00Z")));
    }

    [Test]
    public async Task ATransferOutAfterAnEarlierStepBelow0_IsAccepted_WhenItsOwnStepsHold()
    {
        var world = await Example4Async();

        await CreatedAsync(await CustodialHttp.PostAsync(world.Token, Cash(world.AccountId, "TransferOut", -100m, "2026-06-20T01:00:00Z")));
    }

    [Test]
    public async Task Example7_AReversedMistake_DoesNotBlockItsCorrection()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var f5 = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "F5", "Brokerage", "USD");
        await PostAsync(token, Cash(f5, "TransferIn", 3000m, "2026-07-01T01:00:00Z"));
        var mistake = await PostAsync(token, Cash(f5, "TransferOut", -2000m, "2026-07-05T01:00:00Z"));
        await CreatedAsync(await CustodialHttp.ReverseAsync(token, mistake));

        await CreatedAsync(await CustodialHttp.PostAsync(token, Cash(f5, "TransferOut", -1500m, "2026-07-05T01:00:00Z")));
    }

    [Test]
    public async Task ATransferBetweenTwoExternalAccounts_ChecksTheFromAccount()
    {
        var world = await TwoAccountsAsync("USD");
        var before = await TenantStateAsync(world.TenantId);

        var response = await CustodialHttp.PostAsync(
            world.Token, Transfer(world.From, world.To, 500m, "2026-03-10T01:00:00Z"), TransferPath);

        (await RefusalAsync(response)).ShouldBe(["The cash balance would be below zero on 2026-03-20 (UTC)."]);
        (await TenantStateAsync(world.TenantId)).ShouldBe(before);
        await CreatedAsync(await CustodialHttp.PostAsync(
            world.Token, Transfer(world.From, world.To, 200m, "2026-03-10T01:00:00Z"), TransferPath));
    }

    [Test]
    public async Task ATransferBetweenTwoExternalAccounts_DoesNotCheckTheToAccount()
    {
        var world = await TwoAccountsAsync("USD");
        // The To Account was below 0 on 3 March, as a row posted before the entry check.
        await InsertCashAsync(world.To, "TransferOut", -50m, "2026-03-03T01:00:00Z");

        await CreatedAsync(await CustodialHttp.PostAsync(
            world.Token, Transfer(world.From, world.To, 10m, "2026-03-02T12:00:00Z"), TransferPath));
    }

    [Test]
    public async Task AConversionBetweenTwoExternalAccounts_ChecksTheFromAccount_AndNotTheToAccount()
    {
        var world = await TwoAccountsAsync("NZD");
        await InsertCashAsync(world.To, "TransferOut", -50m, "2026-03-03T01:00:00Z");

        var refused = await CustodialHttp.PostAsync(
            world.Token, Conversion(world.From, world.To, 500m, 800m, "2026-03-10T01:00:00Z"), FxPath);

        (await RefusalAsync(refused)).ShouldBe(["The cash balance would be below zero on 2026-03-20 (UTC)."]);
        await CreatedAsync(await CustodialHttp.PostAsync(
            world.Token, Conversion(world.From, world.To, 100m, 160m, "2026-03-02T12:00:00Z"), FxPath));
    }

    [Test]
    public async Task ABackdatedDividend_IsAccepted_AndChangesNoOtherRow()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var account = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "Held elsewhere", "Brokerage", "USD");
        var instrument = await CustodialHttp.CreateInstrumentAsync(token, "DDD", "USD", price: null);
        await PostAsync(token, Cash(account, "TransferIn", 100m, "2026-03-01T01:00:00Z"));
        await PostAsync(token, Cash(account, "TransferOut", -100m, "2026-03-20T01:00:00Z"));
        var before = await TenantStateAsync(tenant.Id);

        await CreatedAsync(await CustodialHttp.PostAsync(
            token, Dividend(account, instrument, 10m, 5.00m, "2026-03-10T01:00:00Z"), DividendPath));

        var after = await TenantStateAsync(tenant.Id);
        after.ShouldNotBe(before);
        (await CustodialHttp.CashBalanceAsync(token, account)).ShouldBe(5.00m);
        (await ReplayCountAsync(tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task AnEntryDatedBeforeTheAccountWasCreated_IsAccepted()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var account = await AccountHttp.OpenAccountAsync(tokens.AccessToken, customer.PublicId, "Old broker", "Brokerage", "USD");

        await CreatedAsync(await CustodialHttp.PostAsync(tokens.AccessToken, Cash(account, "TransferIn", 100m, "2020-01-01T00:00:00Z")));
        await CreatedAsync(await CustodialHttp.PostAsync(tokens.AccessToken, Cash(account, "TransferOut", -60m, "2020-01-02T00:00:00Z")));
    }

    [Test]
    public async Task TwoEntriesOfOneInstant_TheOneWrittenLaterFallsLater()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var account = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "Same instant", "Brokerage", "USD");
        await PostAsync(token, Cash(account, "TransferIn", 100m, "2026-03-01T01:00:00Z"));
        await PostAsync(token, Cash(account, "TransferOut", -100m, "2026-03-20T01:00:00Z"));
        await PostAsync(token, Cash(account, "TransferIn", 100m, "2026-03-25T01:00:00Z"));
        var withdrawal = Cash(account, "TransferOut", -50m, "2026-03-10T01:00:00Z");

        // The deposit of the same instant, written after it, cannot fund it.
        (await RefusalAsync(await CustodialHttp.PostAsync(token, withdrawal)))
            .ShouldBe(["The cash balance would be below zero on 2026-03-20 (UTC)."]);
        await CreatedAsync(await CustodialHttp.PostAsync(token, Cash(account, "TransferIn", 50m, "2026-03-10T01:00:00Z")));

        // Written after the deposit, the same withdrawal now falls after it.
        await CreatedAsync(await CustodialHttp.PostAsync(token, withdrawal));
    }

    /// <summary>Example 3 of §1.1: F3 with V1…V5, in the order of the dates.</summary>
    private static async Task<CashWorld> Example3Async()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var f3 = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "F3", "Brokerage", "USD");
        var ggg = await CustodialHttp.CreateInstrumentAsync(token, "GGG", "USD", price: null);
        await PostAsync(token, Cash(f3, "TransferIn", 3000m, "2026-05-01T01:00:00Z"));
        await PostAsync(token, Trade(f3, "Buy", ggg, 100m, 10.00m, "2026-05-02T01:00:00Z"));
        await PostAsync(token, Trade(f3, "Sell", ggg, 100m, 12.00m, "2026-05-10T01:00:00Z"));
        await PostAsync(token, Trade(f3, "Buy", ggg, 100m, 11.00m, "2026-05-20T01:00:00Z"));
        await PostAsync(token, Cash(f3, "TransferIn", 4000m, "2026-05-25T01:00:00Z"));
        return new CashWorld(tenant.Id, token, f3, ggg);
    }

    /// <summary>Example 4 of §1.1, the cash of E3: K1 a TransferIn of 1,000 on 10 June, and K2 a TransferOut of 400 on
    /// 1 June, posted before the entry check.</summary>
    private static async Task<CashWorld> Example4Async()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var e3 = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "E3", "Brokerage", "USD");
        await PostAsync(token, Cash(e3, "TransferIn", 1000m, "2026-06-10T02:00:00Z"));
        await InsertCashAsync(e3, "TransferOut", -400m, "2026-06-01T02:00:00Z");
        return new CashWorld(tenant.Id, token, e3, Guid.Empty);
    }

    /// <summary>A USD from Account with 1,000 on 1 March, 800 out on 20 March and 1,000 in on 25 March, so that the
    /// balance of now holds a transfer that the walk refuses, and a to Account in
    /// <paramref name="toCurrency"/> with 100 in on 1 March, 100 out on 2 March and 100 in on 4 March.</summary>
    private static async Task<TwoAccounts> TwoAccountsAsync(string toCurrency)
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var from = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "From", "Brokerage", "USD");
        var to = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "To", "Brokerage", toCurrency);
        await PostAsync(token, Cash(from, "TransferIn", 1000m, "2026-03-01T01:00:00Z"));
        await PostAsync(token, Cash(from, "TransferOut", -800m, "2026-03-20T01:00:00Z"));
        await PostAsync(token, Cash(from, "TransferIn", 1000m, "2026-03-25T01:00:00Z"));
        await PostAsync(token, Cash(to, "TransferIn", 100m, "2026-03-01T01:00:00Z"));
        await PostAsync(token, Cash(to, "TransferOut", -100m, "2026-03-02T01:00:00Z"));
        await PostAsync(token, Cash(to, "TransferIn", 100m, "2026-03-04T01:00:00Z"));
        return new TwoAccounts(tenant.Id, token, from, to);
    }

    private sealed record CashWorld(int TenantId, string Token, Guid AccountId, Guid InstrumentId);

    private sealed record TwoAccounts(int TenantId, string Token, Guid From, Guid To);
}
