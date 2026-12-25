using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Transactions;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Managed-funds R26, R30: a conversion stays inside one fund and a person may reverse it; no cash is transferred
/// into or out of a fund account.</summary>
[Parallelizable]
public class FundConversionTests : TestBase
{
    private const string ConversionMessage = "A conversion stays between two accounts of one owner.";
    private const string TransferMessage = "Cash is not transferred into or out of a fund account.";

    /// <summary>A fund with 1,000.00 NZD and an empty USD account; Ned with two Custodial accounts and an External one,
    /// 1,000.00 on each NZD account; another fund of the Tenant with a USD account.</summary>
    private sealed record World(
        FundWorld Funds, Guid FundNzd, Guid FundUsd, Guid OtherFundUsd, Guid NedNzd, Guid NedUsd, Guid NedExternalUsd)
    {
        public string Admin => Funds.Admin;
    }

    private static async Task<World> CreateAsync()
    {
        var funds = await FundWorld.CreateAsync("NZD", "USD");
        var other = await FundOutsideHttp.InsertFundAsync(funds.Tenant.Id, "North Growth Fund", "USD");
        var ned = funds.People.Customer.PublicId;
        var world = new World(
            funds, await funds.OpenAsync("NZD"), await funds.OpenAsync("USD"), await funds.OpenAsync("USD", fundId: other.PublicId),
            await CustodialHttp.OpenCustodialAsync(funds.Admin, ned, currency: "NZD"), await CustodialHttp.OpenCustodialAsync(funds.Admin, ned, currency: "USD"),
            await InternalTransferTests.OpenAccountAsync(funds.Admin, ned, "Ned elsewhere", "USD"));
        await FundAccountHttp.AddCashAsync(world.FundNzd, 1_000m);
        await FundAccountHttp.AddCashAsync(world.NedNzd, 1_000m);
        await FxConversionTests.SetRateAsync("NZD", "USD", FxConversionTests.NzdUsd, FxConversionTests.RateAsOf);
        return world;
    }

    private static object Sell(Guid from, Guid to, decimal amount = 100m) =>
        FxConversionTests.SellBody(from, to, amount, expectedRate: FxConversionTests.NzdUsd);

    private static Task<HttpResponseMessage> QuoteAsync(World world, Guid from, Guid to) =>
        AccountHttp.Send(HttpMethod.Post, "/transactions/fx/quote", world.Admin, new { fromAccountId = from, toAccountId = to, sellAmount = 100m });

    private static Task<HttpResponseMessage> TransferAsync(World world, Guid from, Guid to) =>
        TransactionHttp.Send(
            HttpMethod.Post, "/transactions/transfer", world.Admin, new { fromAccountId = from, toAccountId = to, amount = 10m }, Guid.NewGuid());

    private static Task<decimal> CashAsync(World world, Guid account) => FundAccountHttp.CashAsync(world.Admin, account);

    [Test]
    public async Task AConversion_BetweenTwoAccountsOfOneFund_IsPosted_AndReversedByHand()
    {
        var world = await CreateAsync();

        var quote = await FundHttp.JsonAsync(await QuoteAsync(world, world.FundNzd, world.FundUsd), HttpStatusCode.OK);
        quote.GetProperty("buy").GetProperty("amount").GetDecimal().ShouldBe(59.12m);
        var id = (await FundHttp.JsonAsync(
            await FxConversionTests.PostAsync(world.Admin, Sell(world.FundNzd, world.FundUsd)), HttpStatusCode.Created)).GetProperty("id").GetGuid();

        (await CashAsync(world, world.FundNzd), await CashAsync(world, world.FundUsd)).ShouldBe((900m, 59.12m));

        var reversed = await TransactionHttp.Send(HttpMethod.Post, $"/transactions/{id}/reverse", world.Admin, new { }, Guid.NewGuid());
        await FundHttp.JsonAsync(reversed, HttpStatusCode.Created);
        (await CashAsync(world, world.FundNzd), await CashAsync(world, world.FundUsd)).ShouldBe((1_000m, 0m));
    }

    [Test]
    public async Task AConversion_BetweenAFundAndAnotherOwner_IsRefused_InBothDirections()
    {
        var world = await CreateAsync();

        foreach (var (from, to) in new[]
                 {
                     (world.FundNzd, world.NedUsd), (world.NedNzd, world.FundUsd), (world.FundNzd, world.OtherFundUsd),
                     (world.FundNzd, world.NedExternalUsd)
                 })
        {
            await FundHttp.ShouldRefuseAsync(await FxConversionTests.PostAsync(world.Admin, Sell(from, to)), "ToAccountId", ConversionMessage);
            await FundHttp.ShouldRefuseAsync(await QuoteAsync(world, from, to), "ToAccountId", ConversionMessage);
        }

        (await CashAsync(world, world.FundNzd), await CashAsync(world, world.NedNzd)).ShouldBe((1_000m, 1_000m));
        (await FundHttp.JsonAsync(
            await FxConversionTests.PostAsync(world.Admin, Sell(world.NedNzd, world.NedUsd)), HttpStatusCode.Created))
            .GetProperty("id").GetGuid().ShouldNotBe(Guid.Empty);
    }

    [Test]
    public async Task ATransfer_WithAFundAccountOnEitherSide_IsRefused()
    {
        var world = await CreateAsync();
        var second = await CustodialHttp.OpenCustodialAsync(world.Admin, world.Funds.People.Customer.PublicId, currency: "NZD");

        foreach (var (from, to) in new[]
                 {
                     (world.FundNzd, world.NedNzd), (world.NedNzd, world.FundNzd), (world.FundNzd, world.FundUsd),
                     (world.FundUsd, world.OtherFundUsd), (world.FundUsd, world.NedExternalUsd)
                 })
        {
            await FundHttp.ShouldRefuseAsync(await TransferAsync(world, from, to), "ToAccountId", TransferMessage);
        }

        (await CashAsync(world, world.FundNzd), await CashAsync(world, world.NedNzd)).ShouldBe((1_000m, 1_000m));
        (await TransferAsync(world, world.NedNzd, second)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task ACallerWithoutTheFund_FindsNeitherAccount()
    {
        var world = await CreateAsync();
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory", "NZD", "USD");

        foreach (var caller in new[] { world.Funds.Adviser, south.Admin })
        {
            (await FxConversionTests.PostAsync(caller, Sell(world.FundNzd, world.FundUsd))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await TransactionHttp.Send(
                HttpMethod.Post, "/transactions/transfer", caller,
                new { fromAccountId = world.FundNzd, toAccountId = world.NedNzd, amount = 10m }, Guid.NewGuid()))
                .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }
    }
}
