using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Broker;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.StatementLines;
using MyWealthV2.Application.FunctionalTests.Transactions;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Application.FunctionalTests.Withdrawals;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.CollectionWorld;

namespace MyWealthV2.Application.FunctionalTests.AdvisoryFees;

/// <summary>
/// Advisory-fee-collection R15–R19 on §1.1 A in USD: 400.00 of cash, April worth 800,000.00 a day, and the run of
/// 2 May that takes the 400.00 and leaves 195.89 unpaid, so available cash is −195.89. Every write a person starts that
/// lowers cash counts the unpaid fee; a write that does not lower cash, and a fill inside its reservation, are booked.
/// </summary>
[Parallelizable]
public class UnpaidAdvisoryFeeCashTests : TestBase
{
    private const string Unpaid = "An advisory fee of 195.89 USD is unpaid.";
    private const string UnpaidRefusal = "Available cash cannot become negative: 195.89 USD is an unpaid advisory fee.";

    /// <summary>§1.1 A after the run of Sunday 2 May: cash 0.00, unpaid 195.89.</summary>
    private static async Task<OrderWorld> OwingAsync(bool withHolding = false)
    {
        // A holding of 40 bought by hand at 25.00 takes 1,000.00 of its own cash before the run.
        var world = await OrderWorld.CreateAsync(funding: withHolding ? 1_400.00m : 400.00m);
        if (withHolding)
        {
            await OrderHttp.InsertHoldingAsync(world.AccountId, world.InstrumentId, 40m);
        }

        await InsertScheduleAsync(world.People.Tenant.Id, "USD", On(4, 1), S1);
        await ValuationRunDb.SetCreatedAsync(world.AccountId, On(3, 25));
        await ValueAsync(world.AccountId, On(4, 1), On(4, 30), 800_000m);
        (await AccrueAsync(world.AccountId, On(4, 30))).CollectionsPosted.ShouldBe(1);
        (await ChargesAsync(world.AccountId)).Single().Unpaid.ShouldBe(195.89m);
        return world;
    }

    /// <summary>§1.1 A after the deposit of 1,000.00 on Wednesday 5 May: available cash 804.11.</summary>
    private static async Task<OrderWorld> DepositedAsync()
    {
        var world = await OwingAsync();
        (await CustodialHttp.FundAsync(world.TenantAdmin, world.AccountId, 1_000.00m)).StatusCode.ShouldBe(HttpStatusCode.Created);
        return world;
    }

    private static Dictionary<string, object?> Transfer(Guid from, Guid to, decimal amount) => new()
    {
        ["fromAccountId"] = from,
        ["toAccountId"] = to,
        ["amount"] = amount
    };

    [Test]
    public async Task TheCashBalance_ShowsAvailableCashBelowZero()
    {
        var world = await OwingAsync();

        (await world.CashAsync()).ShouldBe((0.00m, 0m, -195.89m));
    }

    [Test]
    public async Task AWithdrawal_CountsTheUnpaidFee_AndItsMessageNamesIt()
    {
        var world = await OwingAsync();
        var payee = await CustodialHttp.VerifiedPayeeAsync(world.AccountId);

        var owing = await WithdrawalHttp.PostAsync(world.Adviser, WithdrawalHttp.Body(world.AccountId, payee, 50.00m));
        (await CustodialHttp.ErrorsAsync(owing))["Amount"].ShouldBe([$"The account's available cash is 0.00 USD. {Unpaid}"]);

        (await CustodialHttp.FundAsync(world.TenantAdmin, world.AccountId, 1_000.00m)).StatusCode.ShouldBe(HttpStatusCode.Created);
        var above = await WithdrawalHttp.PostAsync(world.Adviser, WithdrawalHttp.Body(world.AccountId, payee, 804.12m));
        var within = await WithdrawalHttp.PostAsync(world.Adviser, WithdrawalHttp.Body(world.AccountId, payee, 804.11m));

        (await CustodialHttp.ErrorsAsync(above))["Amount"].ShouldBe([$"The account's available cash is 804.11 USD. {Unpaid}"]);
        within.StatusCode.ShouldBe(HttpStatusCode.Created, await within.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task ABuyOrder_AndItsPreview_CountTheUnpaidFee()
    {
        var world = await OwingAsync();

        var order = await world.TryPlaceAsync("Buy", 1m);
        var preview = await OrderHttp.Send(HttpMethod.Post, "/orders/preview", world.Adviser,
            OrderHttp.Body(world.AccountId, world.InstrumentId, "Buy", 1m));

        (await CustodialHttp.ErrorsAsync(order))["Quantity"].Single()
            .ShouldEndWith($"The account's available cash is 0.00 USD. {Unpaid}");
        (await CustodialHttp.ErrorsAsync(preview))["Quantity"].Single()
            .ShouldEndWith($"The account's available cash is 0.00 USD. {Unpaid}");
    }

    [Test]
    public async Task AnInternalTransfer_CountsTheUnpaidFee_WithAndWithoutReservedCash()
    {
        var world = await DepositedAsync();
        var second = await CustodialHttp.OpenCustodialAsync(world.TenantAdmin, world.People.Customer.PublicId, "Second");

        var unpaidOnly = await CustodialHttp.PostAsync(world.TenantAdmin, Transfer(world.AccountId, second, 900.00m), "/transactions/transfer");
        (await CustodialHttp.ErrorsAsync(unpaidOnly))[""].ShouldBe([UnpaidRefusal]);

        await CustodialHttp.RequestWithdrawalAsync(world.AccountId, 300.00m);
        var both = await CustodialHttp.PostAsync(world.TenantAdmin, Transfer(world.AccountId, second, 600.00m), "/transactions/transfer");
        var within = await CustodialHttp.PostAsync(world.TenantAdmin, Transfer(world.AccountId, second, 504.11m), "/transactions/transfer");

        (await CustodialHttp.ErrorsAsync(both))[""].ShouldBe([
            "Available cash cannot become negative: 300.00 USD is reserved for withdrawals, orders and applications and 195.89 USD is an unpaid advisory fee."
        ]);
        within.StatusCode.ShouldBe(HttpStatusCode.Created, await within.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task AnFxConversion_AndItsQuote_CountTheUnpaidFee()
    {
        var world = await DepositedAsync();
        var nzd = await CustodialHttp.OpenCustodialAsync(world.TenantAdmin, world.People.Customer.PublicId, "Kiwi", "NZD");
        await FxConversionTests.SetRateAsync("USD", "NZD", 2.00000000m, FxConversionTests.RateAsOf);
        var quoteBody = new Dictionary<string, object?> { ["fromAccountId"] = world.AccountId, ["toAccountId"] = nzd, ["sellAmount"] = 900.00m };

        var quote = await TransactionHttp.Send(HttpMethod.Post, "/transactions/fx/quote", world.TenantAdmin, quoteBody, idempotencyKey: null);
        var conversion = await FxConversionTests.PostAsync(
            world.TenantAdmin, FxConversionTests.SellBody(world.AccountId, nzd, 900.00m, expectedRate: 2.00000000m));

        (await CustodialHttp.ErrorsAsync(quote))[""].ShouldBe([UnpaidRefusal]);
        (await CustodialHttp.ErrorsAsync(conversion))[""].ShouldBe([UnpaidRefusal]);
    }

    [Test]
    public async Task ANegativeAdjustment_CountsTheUnpaidFee_AndAPositiveOneIsAccepted()
    {
        var world = await DepositedAsync();

        var negative = await AdjustmentWorld.PostAsync(world.TenantAdmin, AdjustmentWorld.Body(world.AccountId, amount: -900.00m));
        var positive = await AdjustmentWorld.PostAsync(world.TenantAdmin, AdjustmentWorld.Body(world.AccountId, amount: 50.00m));

        (await CustodialHttp.ErrorsAsync(negative))[""].ShouldBe([UnpaidRefusal]);
        positive.StatusCode.ShouldBe(HttpStatusCode.Created, await positive.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task UndoingTheMatchOfADeposit_CountsTheUnpaidFee()
    {
        var world = await OwingAsync();
        var deposit = await CustodialHttp.ReadIdAsync(await CustodialHttp.FundAsync(world.TenantAdmin, world.AccountId, 1_000.00m));
        var line = await LineOfAsync(deposit);

        var response = await StatementLineHttp.ActAsync(world.TenantAdmin, line, "unmatch", new() { ["note"] = "Wrong customer" });

        (await CustodialHttp.ErrorsAsync(response))[""].ShouldBe([UnpaidRefusal]);
    }

    [Test]
    public async Task AHandReverseThatLowersCash_CountsTheUnpaidFee()
    {
        var world = await OwingAsync();
        var entry = await CustodialHttp.InsertManualTransferInAsync(world.AccountId, 100.00m);

        var response = await CustodialHttp.ReverseAsync(world.TenantAdmin, entry);

        (await CustodialHttp.ErrorsAsync(response))[""].ShouldBe([UnpaidRefusal]);
    }

    /// <summary>R18a: a deposit, a transfer in and a sell fill are booked while available cash is below 0.</summary>
    [Test]
    public async Task WritesThatDoNotLowerCash_AreBooked()
    {
        var world = await OwingAsync(withHolding: true);
        var second = await CustodialHttp.OpenCustodialAsync(world.TenantAdmin, world.People.Customer.PublicId, "Second");
        (await CustodialHttp.FundAsync(world.TenantAdmin, second, 100.00m)).StatusCode.ShouldBe(HttpStatusCode.Created);

        var transferIn = await CustodialHttp.PostAsync(world.TenantAdmin, Transfer(second, world.AccountId, 50.00m), "/transactions/transfer");
        transferIn.StatusCode.ShouldBe(HttpStatusCode.Created, await transferIn.Content.ReadAsStringAsync());
        (await CustodialHttp.FundAsync(world.TenantAdmin, world.AccountId, 10.00m)).StatusCode.ShouldBe(HttpStatusCode.Created);

        var sell = await world.PlaceAsync("Sell", 10m);
        await BrokerHttp.SendAsync();
        BrokerHttp.Feed.AddFill(sell, 10m, 99m);
        await BrokerHttp.RunReportsAsync();

        (await OrderHttp.OrderAsync(sell)).Fills.Single().Status.ShouldBe(OrderFillStatus.Posted);
    }

    /// <summary>R18b: a buy order placed before the fee was unpaid fills inside its reservation and is posted.</summary>
    [Test]
    public async Task ABuyFillInsideItsReservation_IsPosted_ThoughAFeeIsUnpaid()
    {
        var world = await OrderWorld.CreateAsync(funding: 400.00m);
        await InsertScheduleAsync(world.People.Tenant.Id, "USD", On(4, 1), S1);
        await ValuationRunDb.SetCreatedAsync(world.AccountId, On(3, 25));
        await ValueAsync(world.AccountId, On(4, 1), On(4, 30), 800_000m);
        var buy = await world.PlaceAsync("Buy", 3m);
        await BrokerHttp.SendAsync();

        await AccrueAsync(world.AccountId, On(4, 30));
        (await ChargesAsync(world.AccountId)).Single().Unpaid.ShouldBe(515.89m);
        BrokerHttp.Feed.AddFill(buy, 3m, 100m);
        await BrokerHttp.RunReportsAsync();

        (await OrderHttp.OrderAsync(buy)).Fills.Single().Status.ShouldBe(OrderFillStatus.Posted);
        (await CashAsync(world.AccountId)).ShouldBe(15.00m);
    }

    /// <summary>The statement line a deposit was matched from: its <c>BankFeed</c> source id.</summary>
    private static async Task<Guid> LineOfAsync(Guid deposit)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Transactions.IgnoreQueryFilters().Where(row => row.PublicId == deposit)
            .Select(row => row.SourcePublicId!.Value).SingleAsync();
    }
}
