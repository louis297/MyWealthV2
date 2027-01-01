using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.RichSeeding;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

// rich-demo-seed R43 (adviser-portal-managed-funds S2): a managed fund with a past, unit holders, a price for every pricing day
// of its past, a management fee, and work in progress.
internal static class RichSeedManagedFundChecks
{
    private static RichSeedSettings Small => RichSeedWholeRunTests.Settings;

    private static DateOnly RunDay => DateOnly.FromDateTime(DateTime.UtcNow);

    private static DateOnly LastFinalDay => RunDay.AddDays(-2);

    /// <summary>The first weekday on or after 120 days before the run day: a weekend day is no pricing day.</summary>
    private static DateOnly StartDay
    {
        get
        {
            var day = RunDay.AddDays(-120);
            while (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                day = day.AddDays(1);
            }

            return day;
        }
    }

    internal static async Task Run_WritesAManagedFund_WithItsAccountsAtTheBankAndTheCustodian_AndAFirmBankAccount()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fund = (await db.ManagedFunds.AsNoTracking().Where(row => Demo(db).Contains(row.TenantId)).ToListAsync()).ShouldHaveSingleItem();
        (fund.Name, fund.BaseCurrency.Trim(), fund.StartDate, fund.SupervisorName, fund.CustodianName, fund.Status).ShouldBe(
            ("Example Balanced Fund", "NZD", StartDay, "Example Supervisors Limited", "Example Custody Nominees Limited", ManagedFundStatus.Open));

        (await db.ClientMoneyAccounts.AsNoTracking().Where(row => row.ManagedFundId == fund.Id && row.IsActive).OrderBy(row => row.Currency)
                .Select(row => new { Currency = row.Currency.Trim(), row.AccountNumber, row.BankConnection }).ToListAsync())
            .Select(row => (row.Currency, row.AccountNumber, row.BankConnection))
            .ShouldBe([("NZD", "SIM-DEMO-FUND-NZD", "simulator"), ("USD", "SIM-DEMO-FUND-USD", "simulator")]);
        (await db.SafekeepingAccounts.AsNoTracking().Where(row => row.ManagedFundId == fund.Id && row.IsActive).OrderBy(row => row.Currency)
                .Select(row => new { Currency = row.Currency.Trim(), row.AccountNumber, row.CustodianConnection }).ToListAsync())
            .Select(row => (row.Currency, row.AccountNumber, row.CustodianConnection))
            .ShouldBe([("NZD", "SIM-DEMO-FUND-CUSTODY-NZD", "simulator"), ("USD", "SIM-DEMO-FUND-CUSTODY-USD", "simulator")]);
        (await db.FirmBankAccounts.AsNoTracking().Where(row => row.TenantId == fund.TenantId && row.IsActive)
                .Select(row => new { Currency = row.Currency.Trim(), row.AccountNumber }).ToListAsync())
            .Select(row => (row.Currency, row.AccountNumber))
            .ShouldBe([("NZD", "EXAMPLE-FIRM-NZD")]);

        var unit = await db.Instruments.AsNoTracking().SingleAsync(row => row.ManagedFundId == fund.Id);
        (unit.Symbol, unit.QuoteCurrency.Trim(), fund.LaunchPrice).ShouldBe(("EXBF", "NZD", 1m));
        var first = (await db.Set<UnitPricingSettings>().AsNoTracking().Where(row => row.ManagedFundId == fund.Id).ToListAsync())
            .Single(row => row.EffectiveFrom is null);
        (first.PriceMoveLimitPercent, first.CutOffTime, first.PriceDecimals, first.UnitDecimals).ShouldBe((25m, new TimeOnly(2, 0), 4, 4));
        (await db.Set<ManagementFeeRate>().AsNoTracking().Where(row => row.ManagedFundId == fund.Id).OrderBy(row => row.EffectiveFrom).FirstAsync())
            .ShouldSatisfyAllConditions(rate => rate.EffectiveFrom.ShouldBe(StartDay), rate => rate.RatePercent.ShouldBe(1m));
    }

    internal static async Task Run_GivesTwentyFiveAccountsUnitsByADealtApplication_AndOneMoneyAndNoUnit()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fund = await FundAsync(db);
        var dealt = await db.Set<DealingInstruction>().AsNoTracking()
            .Where(row => row.ManagedFundId == fund.Id && row.Status == DealingInstructionStatus.Dealt).OrderBy(row => row.Id).ToListAsync();
        dealt.Count.ShouldBe(25);
        dealt.Select(row => row.AccountId).Distinct().Count().ShouldBe(25);

        var plan = RichSeedPeople.Plan(Small);
        var restricted = RichSeedDueDiligence.RestrictedCustomers(Small, plan).Restricted.Email;
        var accounts = await FundInvestorsAsync(db);
        accounts.Count.ShouldBe(26);
        var unit = await db.Instruments.AsNoTracking().SingleAsync(row => row.ManagedFundId == fund.Id);
        var register = await db.Set<UnitRegisterLine>().AsNoTracking().Where(row => row.ManagedFundId == fund.Id).ToListAsync();
        foreach (var account in accounts)
        {
            (account.Currency.Trim(), account.CustodyMode, account.Status).ShouldBe(("NZD", CustodyMode.Custodial, AccountStatus.Open));
            account.DepositReference.ShouldNotBeNull();
            DateOnly.FromDateTime(account.Created.UtcDateTime).ShouldBeLessThan(StartDay);
            (await db.DomainUsers.AsNoTracking().SingleAsync(person => person.Id == account.CustomerId)).Email.ShouldNotBe(restricted);
            (await db.AccountPortfolioAssignments.AsNoTracking().AnyAsync(row => row.AccountId == account.Id)).ShouldBeFalse();
            var deposit = await db.TransactionCashLegs.AsNoTracking()
                .Where(leg => leg.AccountId == account.Id)
                .Join(db.Transactions, leg => leg.TransactionId, row => row.Id, (leg, row) => new { leg.Amount, row.BookedAt, row.Type, row.SourceKind })
                .OrderBy(row => row.BookedAt).FirstAsync();
            (deposit.Type, deposit.SourceKind, deposit.BookedAt).ShouldBe((TransactionType.TransferIn, TransactionSourceKind.Seed, account.Created));

            var held = await db.Holdings.AsNoTracking().Where(row => row.AccountId == account.Id).ToListAsync();
            var instruction = dealt.SingleOrDefault(row => row.AccountId == account.Id);
            if (instruction is null)
            {
                held.ShouldBeEmpty();
                continue;
            }

            (instruction.Kind, instruction.PricingDay, instruction.Price, instruction.AllUnits)
                .ShouldBe((DealingInstructionKind.Application, StartDay, (decimal?)1m, false));
            instruction.EnteredAt.ShouldBeLessThan(instruction.CutOffAt);
            DateOnly.FromDateTime(instruction.DealtAt!.Value.UtcDateTime).ShouldBe(StartDay.AddDays(2));
            instruction.Amount!.Value.ShouldBeInRange(deposit.Amount / 5m, deposit.Amount / 2m);

            // Rich-seed-fund-tax R15: the units of the application, without those that the tax of a quarter cancelled and with those it issued.
            var moved = register.Where(row => row.AccountId == account.Id && row.Id != instruction.UnitRegisterLineId).ToList();
            moved.ShouldAllBe(row => row.Reason == UnitRegisterLineReason.Tax || row.Reason == UnitRegisterLineReason.TaxCredit);
            held.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
                holding => holding.InstrumentId.ShouldBe(unit.Id),
                holding => holding.Quantity.ShouldBe(instruction.Units!.Value + moved.Sum(row => row.SignedUnits)));
            var issue = await db.Transactions.AsNoTracking().SingleAsync(row => row.Id == instruction.TransactionId);
            (issue.Type, issue.SourceKind, issue.SourcePublicId, issue.BookedAt).ShouldBe(
                (TransactionType.UnitIssue, TransactionSourceKind.DealingInstruction, (Guid?)instruction.PublicId, instruction.DealtAt.Value));
            var line = register.Single(row => row.Id == instruction.UnitRegisterLineId);
            (line.Kind, line.Reason, line.Date, line.Units, line.DealingInstructionId).ShouldBe(
                (UnitRegisterLineKind.Issue, UnitRegisterLineReason.Application, StartDay, instruction.Units!.Value, (int?)instruction.Id));
        }

        var onIssue = dealt.Sum(row => row.Units!.Value);
        register.Where(row => row.Reason == UnitRegisterLineReason.Application).Sum(row => row.Units).ShouldBe(onIssue);
        dealt.ShouldAllBe(row => row.Units!.Value <= onIssue / 5m);
        accounts.Count(account => dealt.All(row => row.AccountId != account.Id)).ShouldBe(1);
    }

    internal static async Task Run_SettlesTheApplications_AndGivesTheFundAHistoryOfItsOwn()
    {
        var window = SeedWindow.StartingAt(DateTimeOffset.UtcNow);
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fund = await FundAsync(db);
        var dealt = await db.Set<DealingInstruction>().AsNoTracking()
            .Where(row => row.ManagedFundId == fund.Id && row.Status == DealingInstructionStatus.Dealt).ToListAsync();
        var settlement = (await db.Set<DealingSettlement>().AsNoTracking().Where(row => row.ManagedFundId == fund.Id).ToListAsync()).ShouldHaveSingleItem();
        (settlement.Status, settlement.Direction, settlement.PricingDay, settlement.Amount).ShouldBe(
            (DealingSettlementStatus.Completed, DealingDirection.Applications, StartDay, dealt.Sum(row => row.Amount!.Value)));
        dealt.ShouldAllBe(row => row.DealingSettlementId == settlement.Id);
        new[] { settlement.PaidAt, settlement.ReceivedAt }.ShouldAllBe(at => DateOnly.FromDateTime(at!.Value.UtcDateTime) == StartDay.AddDays(2));

        // S2 step 8: no bank line and no outgoing payment for the money between the two pools.
        (await db.OutgoingPayments.AsNoTracking().AnyAsync(row => row.DealingSettlementId == settlement.Id)).ShouldBeFalse();
        (await db.BankStatementLines.AsNoTracking().AnyAsync(row => row.DealingSettlementId == settlement.Id)).ShouldBeFalse();

        var accounts = await db.Accounts.AsNoTracking().Where(row => row.ManagedFundId == fund.Id).OrderBy(row => row.Currency).ToListAsync();
        accounts.Select(row => (row.Currency.Trim(), DateOnly.FromDateTime(row.Created.UtcDateTime))).ShouldBe([("NZD", StartDay), ("USD", StartDay)]);
        var ids = accounts.Select(row => row.Id).ToList();
        var history = await db.Transactions.AsNoTracking()
            .Where(row => db.TransactionCashLegs.Any(leg => leg.TransactionId == row.Id && ids.Contains(leg.AccountId)))
            .OrderBy(row => row.BookedAt).ToListAsync();
        (history[0].Type, history[0].SourceKind, history[0].SourcePublicId, DateOnly.FromDateTime(history[0].BookedAt.UtcDateTime)).ShouldBe(
            (TransactionType.TransferIn, TransactionSourceKind.DealingSettlement, (Guid?)settlement.PublicId, StartDay.AddDays(2)));
        var seeded = history.Skip(1).ToList();
        seeded.ShouldAllBe(row => row.SourceKind == TransactionSourceKind.Seed && row.BookedAt > history[0].BookedAt
                                  && DateOnly.FromDateTime(row.BookedAt.UtcDateTime) <= window.To);
        (seeded[0].Type, seeded.Count(row => row.Type == TransactionType.FxConversion)).ShouldBe((TransactionType.FxConversion, 1));
        var firstBuys = seeded.Where(row => row.Type == TransactionType.Buy && DateOnly.FromDateTime(row.BookedAt.UtcDateTime) <= StartDay.AddDays(16)).ToList();
        firstBuys.Count.ShouldBeInRange(4, 6);
        seeded.Except(firstBuys).Count(row => row.Type is TransactionType.Buy or TransactionType.Sell).ShouldBeGreaterThanOrEqualTo(3);

        var legs = await db.TransactionSecurityLegs.AsNoTracking().Where(leg => ids.Contains(leg.AccountId))
            .GroupBy(leg => new { leg.AccountId, leg.InstrumentId })
            .Select(group => new { group.Key.AccountId, group.Key.InstrumentId, Quantity = group.Sum(leg => leg.Quantity), Cost = group.Sum(leg => leg.CostAmount) })
            .ToListAsync();
        legs.Select(row => row.InstrumentId).Distinct().Count().ShouldBeInRange(4, 6);
        var holdings = await db.Holdings.AsNoTracking().Where(row => ids.Contains(row.AccountId)).ToListAsync();
        holdings.Select(row => (row.AccountId, row.InstrumentId, row.Quantity, row.CostAmount)).ShouldBe(
            legs.Where(row => row.Quantity != 0m).Select(row => (row.AccountId, row.InstrumentId, row.Quantity, row.Cost)), ignoreOrder: true);
        foreach (var account in accounts)
        {
            (await db.TransactionCashLegs.AsNoTracking().Where(leg => leg.AccountId == account.Id).SumAsync(leg => leg.Amount))
                .ShouldBeGreaterThan(0m, account.Currency);
        }
    }

    internal static async Task Run_ValuesAndPricesTheFundThroughTheLastFinalDay_AndLeavesNoPriceHeld()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fund = await FundAsync(db);
        (fund.ValuedThrough, fund.PricedThrough, fund.DealtThrough).ShouldBe((LastFinalDay, LastFinalDay, LastFinalDay));

        var days = Enumerable.Range(0, LastFinalDay.DayNumber - StartDay.DayNumber + 1).Select(StartDay.AddDays).ToList();
        var valuations = await db.Set<FundValuation>().AsNoTracking().Where(row => row.ManagedFundId == fund.Id).OrderBy(row => row.Date).ToListAsync();
        valuations.Select(row => row.Date).ShouldBe(days);
        valuations.ShouldAllBe(row => row.Complete);

        var prices = await db.Set<UnitPrice>().AsNoTracking().Where(row => row.ManagedFundId == fund.Id).OrderBy(row => row.Date).ToListAsync();
        prices.Select(row => row.Date).ShouldBe(days.Where(day => day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday));
        prices.ShouldAllBe(row => row.Status == UnitPriceStatus.Published && row.Price > 0m);
        (prices[0].Basis, prices[0].Price).ShouldBe((UnitPriceBasis.Launch, (decimal?)1m));
        prices.Skip(1).ShouldAllBe(row => row.Basis == UnitPriceBasis.NetAssetValue);
        prices.Select(row => row.Price).Distinct().Count().ShouldBeGreaterThan(10);

        var accruals = await db.Set<FundChargeAccrual>().AsNoTracking()
            .Where(row => row.ManagedFundId == fund.Id && row.Kind == FundChargeKind.ManagementFee).OrderBy(row => row.Date).ToListAsync();
        // Fund-charges R14: a day with no assets stores no row, and the money of the first applications comes after the start day.
        valuations.Where(row => row.Assets == 0m).Select(row => row.Date).ShouldBe([StartDay]);
        accruals.Select(row => row.Date).ShouldBe(days.Skip(1));
        var payments = await db.Set<FundChargePayment>().AsNoTracking().Where(row => row.ManagedFundId == fund.Id).ToListAsync();
        payments.ShouldNotBeEmpty();
        payments.ShouldAllBe(row => row.Kind == FundChargeKind.ManagementFee && row.Status == FundChargePaymentStatus.AwaitingPayment && row.Amount > 0m);
    }

    internal static async Task Run_LeavesWorkInProgressOnTheFund_ByThePeopleTheFlowsName()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fund = await FundAsync(db);
        var tenantAdmin = await PersonAsync(db, DevelopmentIdentitySeeder.TenantAdminEmail);
        var second = await PersonAsync(db, DevelopmentIdentitySeeder.DemoSecondTenantAdminEmail);

        var settings = await db.Set<UnitPricingSettings>().AsNoTracking().Where(row => row.ManagedFundId == fund.Id && row.EffectiveFrom != null).ToListAsync();
        settings.Select(row => (row.EffectiveFrom, row.CutOffTime)).ShouldBe([((DateOnly?)RunDay.AddDays(30), new TimeOnly(3, 0))]);
        var rates = await db.Set<ManagementFeeRate>().AsNoTracking().Where(row => row.ManagedFundId == fund.Id).OrderBy(row => row.EffectiveFrom).ToListAsync();
        rates.Select(row => (row.EffectiveFrom, row.RatePercent)).ShouldBe([(StartDay, 1m), (RunDay.AddDays(30), 0.95m)]);

        var expenses = await db.Set<FundExpense>().AsNoTracking().Where(row => row.ManagedFundId == fund.Id).OrderBy(row => row.Name).ToListAsync();
        expenses.Select(row => (row.Name, row.Status, row.EnteredByUserId, row.ApprovedByUserId, row.From, row.To)).ShouldBe(
        [
            ("Example audit fee", FundExpenseStatus.Proposed, tenantAdmin, null, RunDay.AddDays(1), RunDay.AddDays(90)),
            ("Example supervisor fee", FundExpenseStatus.Approved, tenantAdmin, (int?)second, RunDay.AddDays(1), RunDay.AddDays(90))
        ]);

        var instructions = await db.Set<DealingInstruction>().AsNoTracking()
            .Where(row => row.ManagedFundId == fund.Id && row.Status != DealingInstructionStatus.Dealt).ToListAsync();
        instructions.Select(row => (row.Kind, row.Form, row.Status)).ShouldBe(
        [
            (DealingInstructionKind.Application, null, DealingInstructionStatus.Waiting),
            (DealingInstructionKind.Redemption, (RedemptionForm?)RedemptionForm.Units, DealingInstructionStatus.Waiting),
            (DealingInstructionKind.Application, null, DealingInstructionStatus.Cancelled),
            (DealingInstructionKind.Application, null, DealingInstructionStatus.Waiting)
        ], ignoreOrder: true);
        instructions.Select(row => row.AccountId).Distinct().Count().ShouldBe(4);
        foreach (var instruction in instructions)
        {
            var adviser = await db.Accounts.AsNoTracking().Where(row => row.Id == instruction.AccountId)
                .Join(db.DomainUsers, account => account.CustomerId, person => person.Id, (_, person) => person.AdviserId).SingleAsync();
            instruction.EnteredByUserId.ShouldBe(adviser!.Value);
        }

        var holders = await db.Set<UnitRegisterLine>().AsNoTracking().Where(row => row.ManagedFundId == fund.Id).Select(row => row.AccountId).ToListAsync();
        instructions.Count(row => !holders.Contains(row.AccountId)).ShouldBe(1);
        instructions.Single(row => !holders.Contains(row.AccountId)).ShouldSatisfyAllConditions(
            row => row.Kind.ShouldBe(DealingInstructionKind.Application), row => row.Status.ShouldBe(DealingInstructionStatus.Waiting));
    }

    /// <summary>What a second run would change.</summary>
    internal static async Task<(int Funds, int Instructions, int Lines, int Valuations, int Prices, int Payments, int Expenses, int Settings)> CountsAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return (await db.ManagedFunds.CountAsync(), await db.Set<DealingInstruction>().CountAsync(), await db.Set<UnitRegisterLine>().CountAsync(),
            await db.Set<FundValuation>().CountAsync(), await db.Set<UnitPrice>().CountAsync(), await db.Set<FundChargePayment>().CountAsync(),
            await db.Set<FundExpense>().CountAsync(), await db.Set<UnitPricingSettings>().CountAsync());
    }

    private static Task<ManagedFund> FundAsync(ApplicationDbContext db) =>
        db.ManagedFunds.AsNoTracking().SingleAsync(row => Demo(db).Contains(row.TenantId));

    /// <summary>The twenty-six Custodial accounts the step opens, twenty of them of the Customers of rich-seed-fund-tax R4; those of R19 are
    /// named "Managed …".</summary>
    private static Task<List<Account>> FundInvestorsAsync(ApplicationDbContext db) =>
        db.Accounts.AsNoTracking()
            .Where(account => account.CustodyMode == CustodyMode.Custodial && account.Name.StartsWith("Fund savings")
                && db.DomainUsers.Any(person => person.Id == account.CustomerId
                    && (person.Email.StartsWith("rich-customer-") || person.Email.StartsWith("rich-investor-"))))
            .OrderBy(account => account.Id).ToListAsync();

    private static Task<int> PersonAsync(ApplicationDbContext db, string email) =>
        db.DomainUsers.AsNoTracking().Where(person => person.Email == email && Demo(db).Contains(person.TenantId!.Value)).Select(person => person.Id).SingleAsync();

    private static IQueryable<int> Demo(ApplicationDbContext db) =>
        db.Tenants.Where(tenant => tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode).Select(tenant => tenant.Id);
}
