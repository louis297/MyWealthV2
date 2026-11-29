using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.LedgerReplays;
using MyWealthV2.Application.FunctionalTests.PeriodClose;
using MyWealthV2.Application.FunctionalTests.Valuations;
using static MyWealthV2.Application.FunctionalTests.Transactions.BackdatedHttp;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>Period-close R20, R21 (roadmap Q10): a Transaction booked in the closed period is not reversed by hand, on
/// either custody mode (examples 1 and 3).</summary>
[Parallelizable]
public class ClosedPeriodReverseTests : TestBase
{
    private const string Refused =
        "This transaction was booked in a period that is closed through 2026-03-31 (UTC) and cannot be reversed. Enter the correction as a new transaction.";

    [Test]
    public async Task Example1_TheReverseOfH3_Returns400_AndWritesNothing()
    {
        var world = await Example1Async();
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        var before = await TenantStateAsync(world.TenantId);

        var response = await CustodialHttp.ReverseAsync(world.Token, world.H3);

        (await RefusalAsync(response)).ShouldBe([Refused]);
        (await TenantStateAsync(world.TenantId)).ShouldBe(before);
        (await LedgerReplayHttp.HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((40m, 400m));
    }

    [Test]
    public async Task Example1_TheReverseOfH4_Returns201()
    {
        var world = await Example1Async();
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");

        await CreatedAsync(await CustodialHttp.ReverseAsync(world.Token, world.H4));

        (await LedgerReplayHttp.HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((60m, 600m));
    }

    [Test]
    public async Task Example3_AfterTheReopening_TheReverseOfH3_Returns201()
    {
        var world = await Example1Async();
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        await PeriodCloseHttp.ReopenAsync(world.Token, "2026-02-28", "Sale of 20 March has the wrong quantity");

        await CreatedAsync(await CustodialHttp.ReverseAsync(world.Token, world.H3));

        (await LedgerReplayHttp.HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((80m, 800m));
    }

    [Test]
    public async Task ACashOnlyTransferIn_BookedInTheClosedPeriod_OnAnExternalAccount_Returns400()
    {
        var world = await Example1Async();
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");

        var response = await CustodialHttp.ReverseAsync(world.Token, world.H1);

        (await RefusalAsync(response)).ShouldBe([Refused]);
    }

    [Test]
    public async Task AManualTransaction_BookedInTheClosedPeriod_OnACustodialAccount_Returns400()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var account = await CustodialHttp.OpenCustodialAsync(token, customer.PublicId);
        var deposit = await CustodialHttp.InsertManualTransferInAsync(account, 1000m);
        await ValuationHttp.SetBookedAtAsync(deposit, new DateTimeOffset(2026, 3, 20, 1, 0, 0, TimeSpan.Zero));
        var later = await CustodialHttp.InsertManualTransferInAsync(account, 50m);
        await PeriodCloseHttp.CloseAsync(token, "2026-03-31");

        (await RefusalAsync(await CustodialHttp.ReverseAsync(token, deposit))).ShouldBe([Refused]);
        await CreatedAsync(await CustodialHttp.ReverseAsync(token, later));
    }

    [Test]
    public async Task AnAdviser_GetsTheSame400()
    {
        var world = await Example1Async();
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        var ann = await FunctionalTestSetup.Oidc.SignInAsync("ann@north.example", "Password1!", "north-advisory");

        (await RefusalAsync(await CustodialHttp.ReverseAsync(ann.AccessToken, world.H3))).ShouldBe([Refused]);
    }

    /// <summary>Period-close example 1: E1 in USD with <c>TTT</c>; H1 to H4, H4 booked 14 April.</summary>
    private static async Task<Example1World> Example1Async()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var e1 = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "E1", "Brokerage", "USD");
        var ttt = await CustodialHttp.CreateInstrumentAsync(token, "TTT", "USD", price: null);
        var h1 = await ValuationHttp.PostAsync(token, ValuationHttp.Cash(e1, "TransferIn", 5000m, "2026-03-02T01:00:00Z"));
        await ValuationHttp.PostAsync(token, ValuationHttp.Trade(e1, "Buy", ttt, 100m, 10.00m, "2026-03-03T01:00:00Z"));
        var h3 = await ValuationHttp.PostAsync(token, ValuationHttp.Trade(e1, "Sell", ttt, 40m, 15.00m, "2026-03-20T01:00:00Z"));
        var h4 = await ValuationHttp.PostAsync(token, ValuationHttp.Trade(e1, "Sell", ttt, 20m, 16.00m, "2026-04-14T01:00:00Z"));
        return new Example1World(tenant.Id, token, e1, ttt, h1, h3, h4);
    }

    private sealed record Example1World(int TenantId, string Token, Guid AccountId, Guid InstrumentId, Guid H1, Guid H3, Guid H4);
}
