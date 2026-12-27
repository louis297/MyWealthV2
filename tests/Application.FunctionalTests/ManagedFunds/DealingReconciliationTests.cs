using System.Net;
using System.Text.Json;
using MyWealthV2.Application.BankFeed;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.BankReconciliations;
using MyWealthV2.Application.FunctionalTests.ClientMoneyAccounts;
using MyWealthV2.Application.FunctionalTests.StatementLines;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUnitWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund dealing R34 and R35 (docs/features/fund-dealing.md): what a deposit by reference is once the fund has a unit,
/// and how the two bank reconciliations explain the money of the deals.</summary>
[Parallelizable]
public class DealingReconciliationTests : TestBase
{
    private const string ByApplication = "Money comes into a fund with units by an application.";

    private static async Task<JsonElement> RunAsync(DealingWorld world, ClientMoneyAccount bank)
    {
        await BankFeedHttp.PullAsync();
        var created = await FundHttp.JsonAsync(
            await BankReconciliationHttp.PostAsync(world.Admin, bank.ManagedFundId is null
                ? new { clientMoneyAccountId = bank.PublicId }
                : (object)new { fundBankAccountId = bank.PublicId }),
            HttpStatusCode.Created);
        var run = await BankReconciliationHttp.GetAsync(world.Admin, created.GetProperty("id").GetGuid());
        BankReconciliationHttp.Items(run).Sum(item => item.Amount).ShouldBe(run.GetProperty("difference").GetDecimal(), run.ToString());
        BankReconciliationHttp.Items(run).ShouldNotContain(item => item.Class == "Break", run.ToString());
        return run;
    }

    private static List<(string Kind, string Class, decimal Amount, int Count)> Deals(JsonElement run) =>
        BankReconciliationHttp.Items(run).Where(item => item.Kind != "OtherLedgerCash").ToList();

    /// <summary>The same for the Customers' bank account, less the units the world starts with: they were issued without a settlement,
    /// so their 1,000,000.00 waits in every run.</summary>
    private static List<(string Kind, string Class, decimal Amount, int Count)> CustomersDeals(JsonElement run)
    {
        var items = Deals(run);
        var deals = items.Single(item => item.Kind == "UnitDealingUnsettled");
        items.Remove(deals);
        return deals.Count == 1 && deals.Amount == 1_000_000m
            ? items
            : [.. items, deals with { Amount = deals.Amount - 1_000_000m, Count = deals.Count - 1 }];
    }

    private static (int Count, decimal Amount) Open(JsonElement run)
    {
        var open = run.GetProperty("openDealingSettlements");
        return (open.GetProperty("count").GetInt32(), open.GetProperty("amount").GetDecimal());
    }

    /// <summary>1,000.00 in and 2,000.00 out, dealt for the same day: at the Customers' bank account until its own line of each
    /// settlement came, and never at the fund's.</summary>
    [Test]
    public async Task ADeal_IsATimingItemOfTheCustomersBankAccount_UntilItsLineCame()
    {
        var world = await DealingWorld.CreateAsync();
        await DealingDb.ApplyAsync(world.FundId, world.CashId, 1_000m, Day(1));
        await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.Units, 2_000m, Day(1));
        await world.Units.RunAsync(1);
        var (clientMoney, fundBank) = await DealingSettlementDb.BanksAsync(world.Fund);
        var settlements = await DealingSettlementDb.OfAsync(world.FundId);

        var customers = await RunAsync(world, clientMoney);
        var fund = await RunAsync(world, fundBank);
        CustomersDeals(customers).ShouldBe([("UnitDealingUnsettled", "Timing", -1_000m, 2)]);
        Open(customers).ShouldBe((2, 3_000m));
        Deals(fund).ShouldBeEmpty();
        Open(fund).ShouldBe((2, 3_000m));
        fund.GetProperty("reservedCash").GetDecimal().ShouldBe(2_000m);
        customers.GetProperty("reservedCash").GetDecimal().ShouldBe(0m);

        await DealingSettlementDb.PayAsync(world, settlements[0]);
        customers = await RunAsync(world, clientMoney);
        CustomersDeals(customers).ShouldBe([("UnitDealingUnsettled", "Timing", -2_000m, 1)]);
        Open(customers).ShouldBe((1, 2_000m));
        Deals(await RunAsync(world, fundBank)).ShouldBeEmpty();

        // The fund has paid, and the Customers' bank account has not received it yet.
        await DealingSettlementDb.PayAsync(world, settlements[1], received: false);
        CustomersDeals(await RunAsync(world, clientMoney)).ShouldBe([("UnitDealingUnsettled", "Timing", -2_000m, 1)]);
        fund = await RunAsync(world, fundBank);
        Deals(fund).ShouldBeEmpty();
        (fund.GetProperty("reservedCash").GetDecimal(), Open(fund)).ShouldBe((0m, (1, 2_000m)));

        BankFeedHttp.Feed.AddReceipt(clientMoney.AccountNumber, 2_000m, "NZD", settlements[1].Reference);
        await BankFeedHttp.RunAsync();
        customers = await RunAsync(world, clientMoney);
        CustomersDeals(customers).ShouldBeEmpty();
        Open(customers).ShouldBe((0, 0m));
    }

    /// <summary>Fund-pricing-errors R35: the money of a compensation is a timing item until the credit line of its settlement
    /// came.</summary>
    [Test]
    public async Task ACompensation_IsATimingItemOfTheCustomersBankAccount_UntilItsLineCame()
    {
        var (world, _) = await FormerHolderWorld.CreateAsync();
        await world.Units.RunAsync(4);
        var (clientMoney, fundBank) = await DealingSettlementDb.BanksAsync(world.Fund);

        var customers = await RunAsync(world, clientMoney);
        var fund = await RunAsync(world, fundBank);
        CustomersDeals(customers).ShouldBe([("UnitDealingUnsettled", "Timing", -10m, 1)]);
        Open(customers).ShouldBe((1, 10m));
        Deals(fund).ShouldBeEmpty();
        (fund.GetProperty("reservedCash").GetDecimal(), Open(fund)).ShouldBe((10m, (1, 10m)));

        await DealingSettlementDb.PayAsync(world, (await DealingSettlementDb.OfAsync(world.FundId))[^1]);

        customers = await RunAsync(world, clientMoney);
        CustomersDeals(customers).ShouldBeEmpty();
        Open(customers).ShouldBe((0, 0m));
        fund = await RunAsync(world, fundBank);
        Deals(fund).ShouldBeEmpty();
        fund.GetProperty("reservedCash").GetDecimal().ShouldBe(0m);
    }

    /// <summary>Fund-pricing-errors R35: what the firm paid into the fund is in the ledger through its line.</summary>
    [Test]
    public async Task TheFirmsPaymentForAPricingError_IsNoItemOfTheBankAccountOfTheFund()
    {
        var (world, id) = await FormerHolderWorld.CreateAsync();
        await world.Units.RunAsync(4);
        var (_, fundBank) = await DealingSettlementDb.BanksAsync(world.Fund);
        var before = await RunAsync(world, fundBank);
        BankFeedHttp.Feed.AddReceipt(fundBank.AccountNumber, 20m, "NZD", (await PricingErrorDb.FindAsync(id)).FirmPaymentReference);
        await BankFeedHttp.RunAsync();

        var fund = await RunAsync(world, fundBank);

        BankReconciliationHttp.Items(fund).ShouldBe(BankReconciliationHttp.Items(before));
        Deals(fund).ShouldBeEmpty();
    }

    /// <summary>R29: both lines are on the Customers' bank account, and together they moved nothing.</summary>
    [Test]
    public async Task ADealWhosePaymentCameBack_IsUnsettledAgain()
    {
        var world = await DealingWorld.CreateAsync();
        await DealingDb.ApplyAsync(world.FundId, world.CashId, 1_000m, Day(1));
        await world.Units.RunAsync(1);
        var (clientMoney, _) = await DealingSettlementDb.BanksAsync(world.Fund);
        await DealingSettlementDb.PayAsync(world, (await DealingSettlementDb.OfAsync(world.FundId)).Single(), received: false, returned: true);

        var run = await RunAsync(world, clientMoney);

        CustomersDeals(run).ShouldBe([("UnitDealingUnsettled", "Timing", 1_000m, 1)]);
        Open(run).ShouldBe((1, 1_000m));
    }

    /// <summary>R35: after both sides changed their bank account, the money of the settlement is on the old ones.</summary>
    [Test]
    public async Task ADealPaidThroughAnotherBankAccountOfThePool_IsTheCashOfThatAccount()
    {
        var world = await DealingWorld.CreateAsync();
        await DealingDb.ApplyAsync(world.FundId, world.CashId, 1_000m, Day(1));
        await world.Units.RunAsync(1);
        var old = await DealingSettlementDb.BanksAsync(world.Fund);
        await DealingSettlementDb.PayAsync(world, (await DealingSettlementDb.OfAsync(world.FundId)).Single());
        var (system, tenantId) = (world.Fund.System, world.Fund.Tenant.PublicId);
        (await ClientMoneyHttp.SetActiveAsync(system, tenantId, old.ClientMoney.PublicId, active: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await ClientMoneyHttp.CreateAsync(system, tenantId, ClientMoneyHttp.Body("NZD", accountNumber: ClientMoneyHttp.UniqueNumber()));
        (await FundOutsideHttp.SetActiveAsync(system, tenantId, world.FundId, FundOutsideHttp.Bank, old.FundBank.PublicId, active: false))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await FundOutsideHttp.AddAsync(system, tenantId, world.FundId, FundOutsideHttp.Bank, "NZD");
        var (clientMoney, fundBank) = await DealingSettlementDb.BanksAsync(world.Fund);

        var customers = await RunAsync(world, clientMoney);
        var fund = await RunAsync(world, fundBank);

        CustomersDeals(customers).ShouldBe([("OtherClientMoneyAccount", "Known", 1_000m, 1)]);
        Deals(fund).ShouldBe([("OtherClientMoneyAccount", "Known", -1_000m, 1)]);
        (Open(customers), Open(fund)).ShouldBe(((0, 0m), (0, 0m)));
    }

    /// <summary>R34: the money of a unit holder is an application; what names the fund's account waits for a person, who cannot
    /// match it to the account either.</summary>
    [Test]
    public async Task AReceiptThatNamesTheAccountOfAFundWithAUnit_IsNotADeposit()
    {
        var world = await DealingWorld.CreateAsync();
        var (_, bank) = await DealingSettlementDb.BanksAsync(world.Fund);
        var cash = await FundAccountHttp.CashAsync(world.Admin, world.Units.CashAccountId);
        var receipt = BankFeedHttp.Feed.AddReceipt(
            bank.AccountNumber, 500m, "NZD", await BankFeedHttp.DepositReferenceAsync(world.Units.CashAccountId));
        await BankFeedHttp.RunAsync();

        var line = await BankFeedHttp.LineAsync(receipt.Id!);

        (line.Status, line.UnmatchedReason).ShouldBe((BankStatementLineStatus.Unmatched, UnmatchedReason.FundHasUnit));
        await FundHttp.ShouldRefuseAsync(
            await StatementLineHttp.ActAsync(world.Admin, line.PublicId, "match", new() { ["accountId"] = world.Units.CashAccountId }),
            "AccountId", ByApplication);
        (await StatementLineHttp.ActAsync(world.Admin, line.PublicId, "ignore", new() { ["note"] = "Sent back by the bank" }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await FundAccountHttp.CashAsync(world.Admin, world.Units.CashAccountId)).ShouldBe(cash);
    }
}
