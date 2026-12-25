using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.AccountClosures;
using MyWealthV2.Application.FunctionalTests.AdjustmentRequests;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.InKindTransfers;
using MyWealthV2.Application.FunctionalTests.MigrationBatches;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.PeriodClose;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Transactions;
using MyWealthV2.Application.FunctionalTests.Withdrawals;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Managed-funds R30, R31, R36: a fund account is corrected with an adjustment that two TenantAdmins make, refuses
/// each flow that is about a Customer with nothing written, and is under the close date of its Tenant.</summary>
[Parallelizable]
public class FundRefusalTests : TestBase
{
    private sealed record World(FundWorld Funds, Guid Account, Guid Instrument)
    {
        public string Admin => Funds.Admin;

        public Task<HttpResponseMessage> PostAsync(string route, object? body, string? token = null) =>
            TransactionHttp.Send(HttpMethod.Post, route, token ?? Admin, body, Guid.NewGuid());
    }

    /// <summary>A fund account with 5,000.00 USD and 100 shares.</summary>
    private static async Task<World> CreateAsync()
    {
        var funds = await FundWorld.CreateAsync("USD");
        var world = new World(funds, await funds.OpenAsync(), await OrderHttp.CreateInstrumentAsync(funds.Admin));
        await FundAccountHttp.AddCashAsync(world.Account, 7_500m);
        await OrderHttp.InsertHoldingAsync(world.Account, world.Instrument, 100m);
        return world;
    }

    private static async Task ShouldNotBeEligibleAsync(HttpResponseMessage response)
    {
        var problem = await FundHttp.JsonAsync(response, HttpStatusCode.BadRequest);
        FundHttp.Text(problem, "code").ShouldBe("account_not_eligible", problem.ToString());
        FundHttp.Text(problem, "detail").ShouldBe("A fund account cannot follow a portfolio.");
    }

    [Test]
    public async Task EachFlowAboutACustomer_IsRefused_WithNothingWritten()
    {
        var world = await CreateAsync();
        var before = await TransferHttp.TransactionCountAsync(world.Account);
        var portfolio = await AccountClosureHttp.CreatePortfolioAsync(world.Admin);
        var withdrawal = WithdrawalHttp.Body(world.Account, Guid.NewGuid(), 10m);

        await FundHttp.ShouldRefuseAsync(
            await WithdrawalHttp.PostAsync(world.Admin, withdrawal), "AccountId", "A withdrawal pays a customer. A fund account has none.");
        await FundHttp.ShouldRefuseAsync(
            await AccountClosureHttp.PostAsync(world.Admin, world.Account, AccountClosureHttp.Body(Guid.NewGuid())),
            string.Empty, "A fund account is closed with a plain close.");
        await ShouldNotBeEligibleAsync(await world.PostAsync($"/accounts/{world.Account}/portfolio", new { portfolioId = portfolio }));
        await ShouldNotBeEligibleAsync(await world.PostAsync($"/accounts/{world.Account}/rebalance", null));
        foreach (var direction in new[] { "In", "Out" })
        {
            await FundHttp.ShouldRefuseAsync(
                await TransferHttp.PostAsync(world.Admin, TransferHttp.Body(world.Account, world.Instrument, direction, 10m)),
                "AccountId", "Securities are not transferred in kind into or out of a fund account.");
        }

        (await TransferHttp.TransactionCountAsync(world.Account)).ShouldBe(before);
        (await WithdrawalHttp.ListIdsAsync(world.Admin)).ShouldBeEmpty();
        (await TransferHttp.ListIdsAsync(world.Admin)).ShouldBeEmpty();
        (await AccountClosureHttp.ClosuresAsync(world.Account)).ShouldBeEmpty();

        // The permission of the route comes first, and then the scope.
        (await WithdrawalHttp.PostAsync(world.Funds.System, withdrawal)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await WithdrawalHttp.PostAsync(world.Funds.Adviser, withdrawal)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task ALineOfAMigrationBatch_ThatNamesAFundAccount_NamesNoAccount()
    {
        var world = await CreateAsync();

        var ofTheFund = await MigrationBatchHttp.CreateAsync(world.Admin, MigrationBatchHttp.Body([MigrationBatchHttp.Entry(world.Account, 10m)]));
        var ofNobody = await MigrationBatchHttp.CreateAsync(world.Admin, MigrationBatchHttp.Body([MigrationBatchHttp.Entry(Guid.NewGuid(), 10m)]));

        var expected = (await FundHttp.JsonAsync(ofNobody, HttpStatusCode.BadRequest)).GetProperty("errors").ToString();
        (await FundHttp.JsonAsync(ofTheFund, HttpStatusCode.BadRequest)).GetProperty("errors").ToString().ShouldBe(expected);
    }

    [Test]
    public async Task EachHandEntry_IsRefused_AsOnAnAccountOfACustomer()
    {
        var world = await CreateAsync();
        var ned = await CustodialHttp.OpenCustodialAsync(world.Admin, world.Funds.People.Customer.PublicId);
        var before = await TransferHttp.TransactionCountAsync(world.Account);
        IEnumerable<HandEntryBody> Entries(Guid account)
        {
            foreach (var type in new[] { "TransferIn", "TransferOut", "Interest", "Opening", "CloseOut" })
            {
                yield return HandEntryHttp.Cash(account, type, type is "TransferOut" or "CloseOut" ? -10m : 10m);
            }

            yield return HandEntryHttp.OpeningHoldings(account, null, (world.Instrument, 1m, 10m));
            yield return HandEntryHttp.Trade(HandEntryHttp.BuyPath, account, world.Instrument, 1m, 10m, null);
            yield return HandEntryHttp.Trade(HandEntryHttp.SellPath, account, world.Instrument, 1m, 10m, null);
            yield return HandEntryHttp.StockIn(account, world.Instrument, 1m, 10m, null);
            yield return HandEntryHttp.StockOut(account, world.Instrument, 1m, null);
            foreach (var route in new[] { HandEntryHttp.SplitPath, HandEntryHttp.BonusPath, HandEntryHttp.ScripPath })
            {
                yield return HandEntryHttp.ShareChange(route, account, world.Instrument, 200m, null);
            }
        }

        var onNed = Entries(ned).ToList();
        onNed.Count.ShouldBe(13);
        foreach (var (onFund, other) in Entries(world.Account).Zip(onNed))
        {
            var expected = await FundHttp.JsonAsync(await HandEntryHttp.PostAsync(world.Admin, other), HttpStatusCode.BadRequest);
            var problem = await FundHttp.JsonAsync(await HandEntryHttp.PostAsync(world.Admin, onFund), HttpStatusCode.BadRequest);
            problem.GetProperty("errors").ToString().ShouldBe(expected.GetProperty("errors").ToString());
        }

        (await TransferHttp.TransactionCountAsync(world.Account)).ShouldBe(before);
    }

    [Test]
    public async Task AnAdjustment_IsRequestedByOneTenantAdmin_AndPostedByAnother()
    {
        var world = await CreateAsync();
        var body = AdjustmentWorld.Body(world.Account, amount: -12.50m, security: AdjustmentWorld.Holding(world.Instrument, -5m, -125m));

        (await AdjustmentRequestHttp.PostAsync(world.Funds.Adviser, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory", "USD");
        (await AdjustmentRequestHttp.PostAsync(south.Admin, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var created = await FundHttp.JsonAsync(await AdjustmentRequestHttp.PostAsync(world.Admin, body), HttpStatusCode.Created);
        var id = created.GetProperty("id").GetGuid();

        (await AdjustmentRequestHttp.ListIdsAsync(world.Admin)).ShouldBe([id]);
        (await AdjustmentRequestHttp.ListIdsAsync(world.Admin, $"?accountId={world.Account}")).ShouldBe([id]);
        var item = await AdjustmentRequestHttp.GetAsync(world.Admin, id);
        (FundHttp.Text(item, "customerId"), FundHttp.Text(item, "managedFundId"), FundHttp.Text(item, "managedFundName"))
            .ShouldBe((null, world.Funds.FundId.ToString(), "North Balanced Fund"));
        await FundHttp.ShouldRefuseAsync(
            await AdjustmentRequestHttp.ActAsync(world.Admin, id, "approve"), "Status",
            Domain.Entities.AdjustmentRequest.FourEyesMessage);
        (await AdjustmentRequestHttp.ActAsync(world.Funds.SecondAdmin, id, "approve")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await FundAccountHttp.CashAsync(world.Admin, world.Account)).ShouldBe(4_987.50m);
        var holding = (await TransferHttp.HoldingAsync(world.Admin, world.Account, world.Instrument))!.Value;
        holding.GetProperty("quantity").GetDecimal().ShouldBe(95m);
    }

    [Test]
    public async Task ATransactionInTheClosedPeriodOfTheTenant_IsNotReversedByHand()
    {
        var world = await CreateAsync();
        var old = await FundAccountHttp.AddCashAsync(world.Account, 10m, new DateTimeOffset(2026, 3, 20, 0, 0, 0, TimeSpan.Zero));
        await PeriodCloseHttp.CloseAsync(world.Admin, "2026-03-31");

        await FundHttp.ShouldRefuseAsync(
            await CustodialHttp.ReverseAsync(world.Admin, old), string.Empty,
            "This transaction was booked in a period that is closed through 2026-03-31 (UTC) and cannot be reversed. Enter the correction as a new transaction.");
    }
}
