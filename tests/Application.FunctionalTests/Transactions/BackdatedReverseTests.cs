using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.LedgerChecks;
using static MyWealthV2.Application.FunctionalTests.LedgerChecks.LedgerCheckHttp;
using static MyWealthV2.Application.FunctionalTests.LedgerReplays.LedgerReplayHttp;
using static MyWealthV2.Application.FunctionalTests.Transactions.BackdatedHttp;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>
/// Backdated entries R25–R27 and reverse-in-any-order R10, R18: a hand reverse of a Transaction with a security leg is
/// followed by a ledger replay of its holding, with cause <c>Reversal</c> (example 6). A reverse on a holding whose walk
/// keeps a fault is refused; one that removes the fault is accepted.
/// </summary>
[Parallelizable]
public class BackdatedReverseTests : TestBase
{
    [Test]
    public async Task Example6_TheReverseOfT5_PutsT3AndT4Back_WithARecordOfCauseReversal()
    {
        var world = await BackdatedExample1Async();
        var (tenantId, token) = (world.TenantId, world.Token);
        var t5 = await PostAsync(token, T5(world));

        var x1 = await CreatedAsync(await CustodialHttp.ReverseAsync(token, t5));

        (await LegCostAsync(world.T["T3"])).ShouldBe(-400m);
        (await LegCostAsync(world.T["T4"])).ShouldBe(-300m);
        (await HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((30m, 300m));
        var records = await RecordsAsync(tenantId);
        records.Select(row => row.Cause).ShouldBe(["Entry", "Reversal"]);
        records[1].ShouldSatisfyAllConditions(
            row => row.CauseTransactionId.ShouldBe(x1),
            row => row.RanByUserId.ShouldNotBeNull(),
            row => row.Quantity.ShouldBe(30m),
            row => row.CostBefore.ShouldBe(90m),
            row => row.CostAfter.ShouldBe(300m),
            row => row.ProjectionQuantityBefore.ShouldBe(130m),
            row => row.ProjectionCostBefore.ShouldBe(1690m),
            row => row.RestatedLegs.ShouldBe(2));
        (await LegRowsAsync(world.T["T3"])).ShouldBe([(-400m, -520m), (-520m, -400m)]);
        HoldingRows(await ReadAsync(world.TenantPublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task AReverseOnAHoldingWhoseWalkStillHasAFault_Returns400_AndWritesNothing()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var e3 = await Example3Async(token, customer.PublicId);
        var later = await PostedBeforeTheEntryCheck.InsertSecurityAsync(
            e3.AccountId, "StockIn", e3.InstrumentId, 10m, "2026-06-15T01:00:00Z", cost: 100m);
        var before = await TenantStateAsync(tenant.Id);

        var response = await CustodialHttp.ReverseAsync(token, later);

        (await RefusalAsync(response)).ShouldBe([
            "The history of this holding cannot be walked from 2026-06-01 (UTC). Enter the missing earlier transaction, "
            + "or reverse the one booked then."
        ]);
        (await TenantStateAsync(tenant.Id)).ShouldBe(before);
    }

    [Test]
    public async Task AReverseThatRemovesTheFault_Returns201_AndTheLedgerCheckNoLongerListsTheHolding()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var e3 = await Example3Async(token, customer.PublicId);
        await PostedBeforeTheEntryCheck.InsertSecurityAsync(
            e3.AccountId, "StockIn", e3.InstrumentId, 10m, "2026-06-15T01:00:00Z", cost: 100m);
        HoldingRows(await ReadAsync(tenant.PublicId)).ShouldNotBeEmpty();

        await CreatedAsync(await CustodialHttp.ReverseAsync(token, e3.C2));

        (await HoldingAsync(e3.AccountId, e3.InstrumentId)).ShouldBe((60m, 600m));
        HoldingRows(await ReadAsync(tenant.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task AReverseOfACashTransaction_WritesNoRecord()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var account = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "Cash", "Brokerage", "USD");
        var deposit = await PostAsync(token, Cash(account, "TransferIn", 100m, "2026-03-01T01:00:00Z"));

        await CreatedAsync(await CustodialHttp.ReverseAsync(token, deposit));

        (await ReplayCountAsync(tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task AReverseOnACustodialAccount_WritesNoRecord()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var account = await CustodialHttp.OpenCustodialAsync(token, customer.PublicId);
        var instrument = await CustodialHttp.CreateInstrumentAsync(token, "CUS", "USD", price: 10m);
        await CustodialHttp.InsertManualTransferInAsync(account, 1000m);
        await CustodialHttp.InsertManualTradeAsync(account, "Buy", instrument, 10m, price: 10m);
        var sell = await CustodialHttp.InsertManualTradeAsync(account, "Sell", instrument, 4m, price: 20m);

        await CreatedAsync(await CustodialHttp.ReverseAsync(token, sell));

        (await ReplayCountAsync(tenant.Id)).ShouldBe(0);
        (await HoldingAsync(account, instrument)).ShouldBe((10m, 100m));
    }
}
