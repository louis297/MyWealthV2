using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.LedgerChecks;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.Valuations.Runs;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>
/// The fund charges test world (docs/features/fund-charges.md §1.1), six years early: March 2021 starts on a Monday and has the
/// weekdays of March 2027, and every day of it is final. The managed funds world, whose fund has 1,095,000.00 NZD from Monday
/// 2021-02-22 and 1,100,000.00 on 03-02 and 1,098,650.00 on 03-03. Unless it is asked not to, the fund has the unit <c>NBF</c>,
/// priced at 1.0934 on the first day, with 1,001,508.1781 units on issue from its end. It has no rate and no expense.
/// </summary>
internal sealed record FundChargeWorld(FundWorld Fund, Guid CashAccountId, Guid? HolderId = null)
{
    public const decimal Units = 1_001_508.1781m;

    public static readonly DateOnly Start = new(2021, 2, 22);

    public Guid FundId => Fund.FundId;

    public string Admin => Fund.Admin;

    public static DateOnly March(int day) => new(2021, 3, day);

    public static DateOnly April(int day) => new(2021, 4, day);

    public static async Task<FundChargeWorld> CreateAsync(bool unit = true, string name = "North Advisory", string code = "north-advisory")
    {
        var fund = await FundWorld.ForAsync(name, code, "NZD", "USD");
        await FundValuationDb.StartOnAsync(fund.FundId, Start);
        var world = new FundChargeWorld(fund, await FundValuationDb.AddAccountAsync(fund.FundId, "NZD", Start, 1_095_000m));
        if (unit)
        {
            await FundUnitHttp.SetUpAsync(fund.Admin, fund.FundId, new { launchPrice = 1.0934m });
            await world.RunAsync(Start);
            var holder = await CustodialHttp.OpenCustodialAsync(fund.Admin, fund.People.Customer.PublicId, "Units", "NZD");
            await ValuationRunDb.SetCreatedAsync(holder, Start.AddDays(1));
            await FundUnitDb.IssueAsync(fund.FundId, holder, Start, Units);
            world = world with { HolderId = holder };
        }

        await world.ChangeAsync(March(2), 5_000m);
        await world.ChangeAsync(March(3), -1_350m);
        await world.ChangeAsync(March(4), -3_650m);
        return world;
    }

    /// <summary>The world with the rate and the expense of the example: 1% a year, and 20.00 a day from 03-01.</summary>
    public static async Task<(FundChargeWorld World, Guid ExpenseId)> WithChargesAsync(bool unit = true)
    {
        var world = await CreateAsync(unit);
        await FundChargeDb.AddRateAsync(world.FundId, March(1), 1m);
        return (world, await FundChargeDb.AddExpenseAsync(world.FundId, March(1)));
    }

    public Task<ValuationRun> RunAsync(DateOnly through) => ValuationRunDb.RunAsync(Fund.Tenant.Id, through);

    /// <summary>Cash that leaves the fund today, after every day that a test values, so that no charge and no price
    /// changes.</summary>
    public Task SpendAsync(decimal amount) =>
        PostedBeforeTheEntryCheck.InsertCashAsync(CashAccountId, "TransferOut", -amount, DateTimeOffset.UtcNow.ToString("o"));

    /// <summary>Moves the cash of the fund, and so its assets, on a day.</summary>
    public Task ChangeAsync(DateOnly day, decimal amount) =>
        PostedBeforeTheEntryCheck.InsertCashAsync(
            CashAccountId, amount > 0m ? "TransferIn" : "TransferOut", amount, FundValuationDb.At(day).ToString("o"));
}

/// <summary>The charges of a fund as the database has them, and the rates and the expenses of past days, which no route
/// writes.</summary>
internal static class FundChargeDb
{
    public static Task<Guid> AddRateAsync(Guid fundId, DateOnly effectiveFrom, decimal ratePercent) =>
        WriteAsync(fundId, async (db, fund) =>
        {
            var rate = ManagementFeeRate.From(fund, effectiveFrom, ratePercent, effectiveFrom.AddDays(-1));
            rate.CreatedBy = "test";
            db.ManagementFeeRates.Add(rate);
            await db.SaveChangesAsync();
            return rate.PublicId;
        });

    /// <summary>An expense entered a week before its first day by the first TenantAdmin of the Tenant and, unless
    /// <paramref name="approved"/> is false, approved by the second.</summary>
    public static Task<Guid> AddExpenseAsync(
        Guid fundId, DateOnly from, decimal amount = 7_320m, int days = 366, string name = "Supervisor fee, year to February 2028",
        bool approved = true) =>
        WriteAsync(fundId, async (db, fund) =>
        {
            var admins = await db.DomainUsers.IgnoreQueryFilters()
                .Where(user => user.TenantId == fund.TenantId && user.Role == UserRole.TenantAdmin)
                .OrderBy(user => user.Id).Select(user => user.Id).ToListAsync();
            var today = from.AddDays(-7);
            var expense = FundExpense.Enter(
                fund, new FundExpenseTerms(name, amount, from, from.AddDays(days - 1), null), 2, admins[0], today, FundValuationDb.At(today));
            if (approved)
            {
                expense.Approve(admins[1], today, FundValuationDb.At(today, 3));
            }

            expense.CreatedBy = "test";
            db.FundExpenses.Add(expense);
            await db.SaveChangesAsync();
            return expense.PublicId;
        });

    /// <summary>Stops an expense on <paramref name="lastDay"/> itself, through that day.</summary>
    public static async Task StopExpenseAsync(Guid expenseId, DateOnly lastDay)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var expense = await db.FundExpenses.IgnoreQueryFilters().SingleAsync(row => row.PublicId == expenseId);
        expense.Stop(lastDay, "It ends.", expense.EnteredByUserId, lastDay, FundValuationDb.At(lastDay));
        await db.SaveChangesAsync();
    }

    /// <summary>The payments of a fund, oldest first.</summary>
    public static async Task<List<FundChargePayment>> PaymentsAsync(Guid fundId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.FundChargePayments.IgnoreQueryFilters().AsNoTracking()
            .Where(row => db.ManagedFunds.IgnoreQueryFilters().Any(fund => fund.Id == row.ManagedFundId && fund.PublicId == fundId))
            .OrderBy(row => row.Id).ToListAsync();
    }

    public static async Task<List<OutgoingPayment>> OutgoingAsync(FundChargePayment payment)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().OutgoingPayments.IgnoreQueryFilters()
            .AsNoTracking().Where(row => row.FundChargePaymentId == payment.Id).OrderBy(row => row.Id).ToListAsync();
    }

    /// <summary>Pays a payment as its debit line does, without a line.</summary>
    public static async Task SetPaidAsync(FundChargePayment paid)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var payment = await db.FundChargePayments.IgnoreQueryFilters().SingleAsync(row => row.Id == paid.Id);
        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.ManagedFundId == payment.ManagedFundId && row.Currency == payment.Currency);
        var now = DateTimeOffset.UtcNow;
        var fee = Transaction.PostFundCharge(
            account, payment, null, now, new BankPayment(DateOnly.FromDateTime(now.UtcDateTime), payment.Reference, "Demo Wealth Limited", null));
        fee.CreatedBy = "test";
        fee.CashLegs.ForEach(leg => leg.CreatedBy = "test");
        db.Transactions.Add(fee);
        await db.SaveChangesAsync();
        payment.MarkPaid(now, fee.Id);
        await db.SaveChangesAsync();
    }

    /// <summary>Puts what a payment wrote on the account of the fund on a day of the past, as if its line had come then.</summary>
    public static async Task BookOnAsync(Guid paymentId, TransactionType type, DateOnly day)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Transactions.IgnoreQueryFilters()
                .Where(row => row.SourceKind == TransactionSourceKind.FundChargePayment && row.SourcePublicId == paymentId && row.Type == type)
                .ExecuteUpdateAsync(row => row.SetProperty(transaction => transaction.BookedAt, FundValuationDb.At(day, 13))))
            .ShouldBe(1);
    }

    /// <summary>Takes the payments of a fund away, as if no run had stored them.</summary>
    public static async Task RemovePaymentsAsync(Guid fundId)
    {
        var ids = (await PaymentsAsync(fundId)).Select(row => row.Id).ToList();
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.OutgoingPayments.IgnoreQueryFilters().Where(row => row.FundChargePaymentId != null && ids.Contains(row.FundChargePaymentId.Value))
            .ExecuteDeleteAsync();
        await db.FundChargePayments.IgnoreQueryFilters().Where(row => ids.Contains(row.Id)).ExecuteDeleteAsync();
    }

    /// <summary>A run in which the payment step throws (R24).</summary>
    public static async Task<ValuationRun> RunFailingAsync(int tenantId, DateOnly throughDate)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var run = ActivatorUtilities.CreateInstance<RunValuations>(scope.ServiceProvider, new FailingFees());
        return await run.RunAsync(tenantId, throughDate, ValuationRunTrigger.Scheduled, null, CancellationToken.None);
    }

    private sealed class FailingFees : IPayManagementFees
    {
        public Task<bool> PayAsync(ManagedFund fund, ValuationRun run, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("The payment step failed on purpose.");
    }

    /// <summary>The accrual rows of a fund by day, the management fee before the expenses.</summary>
    public static async Task<List<FundChargeAccrual>> AccrualsAsync(Guid fundId, FundChargeKind? kind = null)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var id = await db.ManagedFunds.IgnoreQueryFilters().Where(row => row.PublicId == fundId).Select(row => row.Id).SingleAsync();
        return await db.FundChargeAccruals.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.ManagedFundId == id && (kind == null || row.Kind == kind))
            .OrderBy(row => row.Date).ThenBy(row => row.Kind).ThenBy(row => row.Id).ToListAsync();
    }

    private static async Task<Guid> WriteAsync(Guid fundId, Func<ApplicationDbContext, ManagedFund, Task<Guid>> write)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await write(db, await db.ManagedFunds.IgnoreQueryFilters().SingleAsync(row => row.PublicId == fundId));
    }
}
