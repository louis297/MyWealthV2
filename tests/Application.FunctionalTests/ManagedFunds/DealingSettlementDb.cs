using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.BankFeed;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.LedgerChecks;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>The settlements of a fund and their payments as the database has them (docs/features/fund-dealing.md R23 to
/// R26), and the two bank accounts they are between.</summary>
internal static class DealingSettlementDb
{
    public static async Task<List<DealingSettlement>> OfAsync(Guid fundId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.DealingSettlements.IgnoreQueryFilters().AsNoTracking()
            .Where(row => db.ManagedFunds.IgnoreQueryFilters().Any(fund => fund.Id == row.ManagedFundId && fund.PublicId == fundId))
            .OrderBy(row => row.PricingDay).ThenBy(row => row.Direction).ToListAsync();
    }

    public static async Task<DealingSettlement> FindAsync(int id)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().DealingSettlements.IgnoreQueryFilters()
            .AsNoTracking().SingleAsync(row => row.Id == id);
    }

    public static async Task<List<OutgoingPayment>> PaymentsAsync(int settlementId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().OutgoingPayments.IgnoreQueryFilters()
            .AsNoTracking().Where(row => row.DealingSettlementId == settlementId).OrderBy(row => row.Id).ToListAsync();
    }

    /// <summary>The client money account of the firm and the bank account of the fund, in NZD.</summary>
    public static async Task<(ClientMoneyAccount ClientMoney, ClientMoneyAccount FundBank)> BanksAsync(FundWorld world) =>
        (await BankFeedHttp.ClientMoneyAccountAsync(world.Tenant.Id, "NZD"), await FundOutsideHttp.BankAccountAsync(world.Fund, "NZD"));

    /// <summary>Cash that leaves the fund today, after every day that a test values, so that no price changes.</summary>
    public static Task SpendAsync(DealingWorld world, decimal amount) =>
        PostedBeforeTheEntryCheck.InsertCashAsync(world.Units.CashAccountId, "TransferOut", -amount, DateTimeOffset.UtcNow.ToString("o"));

    /// <summary>Has the payment of a settlement sent, and its lines arrive: the debit line, and then the credit line of the
    /// receiver or the one that brings the money back.</summary>
    public static async Task PayAsync(DealingWorld world, DealingSettlement settlement, bool received = true, bool returned = false)
    {
        await BankFeedHttp.SendAsync();
        var (clientMoney, fundBank) = await BanksAsync(world.Fund);
        var (payer, receiver) = settlement.Direction == DealingDirection.Applications ? (clientMoney, fundBank) : (fundBank, clientMoney);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var debit = BankFeedHttp.Feed.Add(payer.AccountNumber, new BankFeedLine(
            "fake-" + Guid.NewGuid().ToString("N"), today, BankLineDirection.Debit, settlement.Amount, "NZD", receiver.AccountName,
            receiver.AccountNumber, settlement.Reference, EndToEndId: (await PaymentsAsync(settlement.Id))[^1].InstructionPublicId.ToString()));
        await BankFeedHttp.RunAsync();
        if (received)
        {
            BankFeedHttp.Feed.AddReceipt(receiver.AccountNumber, settlement.Amount, "NZD", settlement.Reference);
        }

        if (returned)
        {
            BankFeedHttp.Feed.Add(payer.AccountNumber, new BankFeedLine(
                "fake-" + Guid.NewGuid().ToString("N"), today, BankLineDirection.Credit, settlement.Amount, "NZD", receiver.AccountName,
                receiver.AccountNumber, settlement.Reference, ReturnOf: debit.Id, ReturnReason: "Account blocked"));
        }

        await BankFeedHttp.RunAsync();
    }

    /// <summary>Puts what a settlement wrote on the account of the fund on a day of the past, as if its line had come then.</summary>
    public static async Task BookOnAsync(DealingSettlement settlement, TransactionType type, DateOnly day)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Transactions.IgnoreQueryFilters()
                .Where(row => row.SourceKind == TransactionSourceKind.DealingSettlement && row.SourcePublicId == settlement.PublicId && row.Type == type)
                .ExecuteUpdateAsync(row => row.SetProperty(transaction => transaction.BookedAt, FundValuationDb.At(day, 13))))
            .ShouldBe(1);
    }

    /// <summary>Takes a bank account out of use, or puts it back, straight in the database.</summary>
    public static async Task SetActiveAsync(int bankAccountId, bool active)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().ClientMoneyAccounts.IgnoreQueryFilters()
            .Where(row => row.Id == bankAccountId).ExecuteUpdateAsync(row => row.SetProperty(bank => bank.IsActive, active));
    }
}
