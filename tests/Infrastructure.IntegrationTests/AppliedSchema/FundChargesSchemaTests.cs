using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Fund charges §6: the rates, the expenses, the accrual rows, the payments and the firm bank accounts, and what the
/// fund valuations, the fee details, the payments, the statement lines and the runs gain (script 0108).</summary>
[Parallelizable]
public class FundChargesSchemaTests
{
    private const string Script = "0108_fund_charges.sql";

    [Test]
    public void SchemaDirectory_Includes0108Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    /// <summary>§6: every FK is RESTRICT.</summary>
    [Test]
    public async Task TheForeignKeys_AreRestrict()
    {
        (await RunAsync("""
            SELECT STRING_AGG(CONVERT(nvarchar(max), [name]), N',') WITHIN GROUP (ORDER BY [name]) FROM sys.foreign_keys
            WHERE (OBJECT_NAME([parent_object_id]) IN (N'ManagementFeeRates', N'FundExpenses', N'FundChargeAccruals', N'FundChargePayments', N'FirmBankAccounts')
                   OR [name] LIKE N'%FundExpense%' OR [name] LIKE N'%FundCharge%')
              AND [delete_referential_action] = 0 AND [update_referential_action] = 0;
            """)).ShouldBe(string.Join(',', new[]
        {
            "FK_BankStatementLines_FundChargePayments_TenantId_FundChargePaymentId",
            "FK_FirmBankAccounts_Currencies_Currency",
            "FK_FirmBankAccounts_Tenants_TenantId",
            "FK_FundChargeAccruals_FundExpenses_TenantId_FundExpenseId",
            "FK_FundChargeAccruals_FundValuations_TenantId_FundValuationId",
            "FK_FundChargeAccruals_ManagedFunds_TenantId_ManagedFundId",
            "FK_FundChargeAccruals_ManagementFeeRates_TenantId_ManagementFeeRateId",
            "FK_FundChargeAccruals_Tenants_TenantId",
            "FK_FundChargePayments_ClientMoneyAccounts_TenantId_FundBankAccountId",
            "FK_FundChargePayments_Currencies_Currency",
            "FK_FundChargePayments_FirmBankAccounts_TenantId_FirmBankAccountId",
            "FK_FundChargePayments_FundExpenses_TenantId_FundExpenseId",
            "FK_FundChargePayments_ManagedFunds_TenantId_ManagedFundId",
            "FK_FundChargePayments_Tenants_TenantId",
            "FK_FundChargePayments_Transactions_TenantId_FeeTransactionId",
            "FK_FundChargePayments_Users_TenantId_RequestedByUserId",
            "FK_FundChargePayments_ValuationRuns_TenantId_ValuationRunId",
            "FK_FundExpenses_Currencies_Currency",
            "FK_FundExpenses_ManagedFunds_TenantId_ManagedFundId",
            "FK_FundExpenses_Tenants_TenantId",
            "FK_FundExpenses_Users_TenantId_ApprovedByUserId",
            "FK_FundExpenses_Users_TenantId_EnteredByUserId",
            "FK_FundExpenses_Users_TenantId_StoppedByUserId",
            "FK_FundIncomeLines_FundChargeAccruals_TenantId_FundChargeAccrualId",
            "FK_FundValuationLines_FundExpenses_TenantId_FundExpenseId",
            "FK_ManagementFeeRates_ManagedFunds_TenantId_ManagedFundId",
            "FK_ManagementFeeRates_Tenants_TenantId",
            "FK_OutgoingPayments_FundChargePayments_TenantId_FundChargePaymentId",
            "FK_TransactionFeeDetails_FundChargePayments_TenantId_FundChargePaymentId"
        }));
    }

    /// <summary>R4: 0 to 100 percent, and one rate per fund and day.</summary>
    [Test]
    public async Task ARate_IsBetween0And100_OncePerDay()
    {
        (await RunAsync($"""{World()}{Rate("0")}{Rate("100", "2027-04-01", "second")} SELECT COUNT(*) FROM [ManagementFeeRates] WHERE [ManagedFundId] = @fund;"""))
            .ShouldBe(2);
        await ShouldViolate($"""{World()}{Rate("-0.0001")}""", 547, "CK_ManagementFeeRates_RatePercent");
        await ShouldViolate($"""{World()}{Rate("100.0001")}""", 547, "CK_ManagementFeeRates_RatePercent");
        await ShouldViolate($"""{World()}{Rate()}{Rate(variable: "second")}""", 2627, "UQ_ManagementFeeRates_ManagedFundId_EffectiveFrom");
    }

    [TestCase("[Memo] = NULL")]
    [TestCase(Approved)]
    [TestCase(Approved + ", [LastDay] = '2027-06-30', " + Stopped)]
    [TestCase(Approved + ", [LastDay] = '2027-02-25', " + Stopped)]
    [TestCase("[FromDate] = '2027-03-01', [ToDate] = '2027-03-01', [LastDay] = '2027-03-01'")]
    public async Task AnExpense_ChangesInsideTheChecks(string set) =>
        (await RunAsync($"{World()}{Expense()} UPDATE [FundExpenses] SET {set} WHERE [Id] = @expense; SELECT @@ROWCOUNT;")).ShouldBe(1);

    [TestCase("[Amount] = 0", "CK_FundExpenses_Amount")]
    [TestCase("[DailyAmount] = 0", "CK_FundExpenses_DailyAmount")]
    [TestCase("[ToDate] = '2027-02-28', [LastDay] = '2027-02-28'", "CK_FundExpenses_Period")]
    [TestCase("[ToDate] = '2028-03-01', [LastDay] = '2028-03-01'", "CK_FundExpenses_Period")]
    [TestCase("[LastDay] = '2028-03-01'", "CK_FundExpenses_")]
    [TestCase("[LastDay] = '2027-06-30'", "CK_FundExpenses_Stopped")]
    [TestCase("[Status] = 2", "CK_FundExpenses_")]
    [TestCase("[Status] = 1", "CK_FundExpenses_Approved")]
    [TestCase("[ApprovedByUserId] = @a_customer, [ApprovedAt] = SYSDATETIMEOFFSET()", "CK_FundExpenses_Approved")]
    [TestCase("[Status] = 1, [ApprovedByUserId] = @a_customer", "CK_FundExpenses_Approved")]
    [TestCase("[Status] = 1, [ApprovedByUserId] = @a_adviser, [ApprovedAt] = SYSDATETIMEOFFSET()", "CK_FundExpenses_TwoPeople")]
    [TestCase("[LastDay] = '2027-06-30', " + Stopped, "CK_FundExpenses_Stopped")]
    [TestCase(Approved + ", [LastDay] = '2027-06-30', [StopReason] = N'Ended'", "CK_FundExpenses_Stopped")]
    public Task AnExpense_ChangedOutsideTheChecks_Violates(string set, string constraint) =>
        ShouldViolate($"{World()}{Expense()} UPDATE [FundExpenses] SET {set} WHERE [Id] = @expense;", 547, constraint);

    /// <summary>R16: one management fee row per fund and day, and one row per expense and day.</summary>
    [Test]
    public async Task ADay_HasOneRowPerCharge()
    {
        (await RunAsync($"""
            {Charged()}{Accrual()}{Accrual(OfExpense)}{Expense("other")}{Accrual(OfExpense.Replace("@expense", "@other", StringComparison.Ordinal))}{Accrual(day: "2027-03-02")}
            SELECT COUNT(*) FROM [FundChargeAccruals] WHERE [ManagedFundId] = @fund;
            """)).ShouldBe(4);
        await ShouldViolate($"{Charged()}{Accrual()}{Accrual()}", 2601, "UX_FundChargeAccruals_ManagedFundId_AccrualDate_ManagementFee");
        await ShouldViolate($"{Charged()}{Accrual(OfExpense)}{Accrual(OfExpense)}", 2601, "UX_FundChargeAccruals_FundExpenseId_AccrualDate_Expense");
    }

    /// <summary>Kind, expense, rate, base, rate percent, amount and complete.</summary>
    [TestCase("0, NULL, @rate, 1100000, 1, 30.13698630, 0", null)]
    [TestCase("2, NULL, @rate, 1100000, 1, 30, 1", "CK_FundChargeAccruals_")]
    [TestCase("0, @expense, @rate, 1100000, 1, 30, 1", "CK_FundChargeAccruals_Expense")]
    [TestCase("1, NULL, NULL, NULL, NULL, 20, 1", "CK_FundChargeAccruals_Expense")]
    [TestCase("0, NULL, NULL, 1100000, 1, 30, 1", "CK_FundChargeAccruals_Rate")]
    [TestCase("0, NULL, @rate, NULL, 1, 30, 1", "CK_FundChargeAccruals_Rate")]
    [TestCase("0, NULL, @rate, 1100000, NULL, 30, 1", "CK_FundChargeAccruals_Rate")]
    [TestCase("1, @expense, NULL, 1100000, NULL, 20, 1", "CK_FundChargeAccruals_Rate")]
    [TestCase("0, NULL, @rate, -1, 1, 30, 1", "CK_FundChargeAccruals_Base")]
    [TestCase("0, NULL, @rate, 1100000, 1, 0, 1", "CK_FundChargeAccruals_Amount")]
    [TestCase("1, @expense, NULL, NULL, NULL, 20, 0", "CK_FundChargeAccruals_Complete")]
    public async Task AnAccrual_IsInsideTheChecks(string values, string? constraint)
    {
        if (constraint is null)
        {
            (await RunAsync($"{Charged()}{Accrual(values)} SELECT COUNT(*) FROM [FundChargeAccruals] WHERE [ManagedFundId] = @fund;")).ShouldBe(1);
            return;
        }

        await ShouldViolate($"{Charged()}{Accrual(values)}", 547, constraint);
    }

    /// <summary>R24: one management fee payment per fund and month; an expense is paid whenever a person asks.</summary>
    [Test]
    public async Task AMonth_IsPaidOnce_AndAReferenceIsUsedOnce()
    {
        (await RunAsync($"""
            {Charged()}{Payment()}{Payment(OfFee, "FC-2", "2027-04-30", "april")}{Payment(OfAnExpense, "FC-3", variable: "third")}{Payment(OfAnExpense, "FC-4", variable: "fourth")}
            SELECT COUNT(*) FROM [FundChargePayments] WHERE [ManagedFundId] = @fund;
            """)).ShouldBe(4);
        await ShouldViolate(
            $"""{Charged()}{Payment()}{Payment(OfFee, "FC-2", variable: "second")}""", 2601, "UX_FundChargePayments_ManagedFundId_PeriodTo_ManagementFee");
        await ShouldViolate(
            $"""{Charged()}{Payment()}{Payment(OfAnExpense, variable: "second")}""", 2627, "UQ_FundChargePayments_TenantId_Reference");
    }

    [TestCase("[Status] = 0")]
    [TestCase("[Status] = 2, [Failure] = 1")]
    [TestCase("[Status] = 2, [Failure] = 0, [FundBankAccountId] = NULL, [FirmBankAccountId] = NULL")]
    [TestCase("[Status] = 2, [Failure] = 0, [FirmBankAccountId] = NULL")]
    [TestCase("[Status] = 3, [PaidAt] = SYSDATETIMEOFFSET(), [FeeTransactionId] = @a_buy")]
    public async Task APayment_ChangesInsideTheChecks(string set) =>
        (await RunAsync($"{Charged()}{Payment()} UPDATE [FundChargePayments] SET {set} WHERE [Id] = @payment; SELECT @@ROWCOUNT;")).ShouldBe(1);

    [TestCase("[Kind] = 2", "CK_FundChargePayments_")]
    [TestCase("[FundExpenseId] = @expense", "CK_FundChargePayments_Expense")]
    [TestCase("[AverageBase] = NULL", "CK_FundChargePayments_AverageBase")]
    [TestCase("[ValuationRunId] = NULL", "CK_FundChargePayments_AskedBy")]
    [TestCase("[RequestedByUserId] = @a_adviser", "CK_FundChargePayments_AskedBy")]
    [TestCase("[PeriodFrom] = '2027-04-01'", "CK_FundChargePayments_Period")]
    [TestCase("[Days] = 0", "CK_FundChargePayments_Days")]
    [TestCase("[AccruedAmount] = 0", "CK_FundChargePayments_AccruedAmount")]
    [TestCase("[Amount] = 0", "CK_FundChargePayments_Amount")]
    [TestCase("[Status] = 4", "CK_FundChargePayments_Status")]
    [TestCase("[Status] = 2", "CK_FundChargePayments_Failure")]
    [TestCase("[Failure] = 1", "CK_FundChargePayments_Failure")]
    [TestCase("[Status] = 2, [Failure] = 3", "CK_FundChargePayments_Failure")]
    [TestCase("[FirmBankAccountId] = NULL", "CK_FundChargePayments_BankAccounts")]
    [TestCase("[Status] = 2, [Failure] = 1, [FundBankAccountId] = NULL", "CK_FundChargePayments_BankAccounts")]
    [TestCase("[Status] = 3", "CK_FundChargePayments_Paid")]
    [TestCase("[Status] = 3, [PaidAt] = SYSDATETIMEOFFSET()", "CK_FundChargePayments_Paid")]
    [TestCase("[FeeTransactionId] = @a_buy", "CK_FundChargePayments_Paid")]
    public Task APayment_ChangedOutsideTheChecks_Violates(string set, string constraint) =>
        ShouldViolate($"{Charged()}{Payment()} UPDATE [FundChargePayments] SET {set} WHERE [Id] = @payment;", 547, constraint);

    /// <summary>R22: one active account per Tenant and currency, and an account number active once on the platform.</summary>
    [Test]
    public async Task AFirm_HasOneActiveBankAccountPerCurrency()
    {
        const string disable = " UPDATE [FirmBankAccounts] SET [IsActive] = 0 WHERE [Id] = @firm_bank;";
        (await RunAsync($"""
            {World()}{disable}{FirmBank("NZD", "N'1'", "second")}{FirmBank("USD", "N'2'", "third")}
            SELECT COUNT(*) FROM [FirmBankAccounts] WHERE [TenantId] = @a_tenant;
            """)).ShouldBe(3);
        await ShouldViolate($"""{World()}{FirmBank("NZD", "N'1'", "second")}""", 2601, "UX_FirmBankAccounts_TenantId_Currency_Active");
        await ShouldViolate(
            $"""{World()}{disable}{FirmBank("NZD", "N'1'", "second")}{FirmBank("USD", "N'1'", "third")}""", 2601,
            "UX_FirmBankAccounts_AccountNumber_Active");
    }

    /// <summary>R19: a charge payable is on no account, and only an expense names one.</summary>
    [Test]
    public async Task ALineOfAFundValuation_CountsAChargePayable_OnNoAccount()
    {
        (await RunAsync($"""
            {Charged()}{Expense("other")}{ValuationLine(4)}{ValuationLine(5, "@expense")}{ValuationLine(5, "@other")}
            SELECT COUNT(*) FROM [FundValuationLines] WHERE [FundValuationId] = @valuation AND [AccountId] IS NULL;
            """)).ShouldBe(3);
        await ShouldViolate($"{Charged()}{ValuationLine(8)}", 547, "CK_FundValuationLines_");
        await ShouldViolate($"""{Charged()}{ValuationLine(4, "@expense")}""", 547, "CK_FundValuationLines_Source");
        await ShouldViolate($"{Charged()}{ValuationLine(5)}", 547, "CK_FundValuationLines_Source");
        await ShouldViolate($"""{Charged()}{ValuationLine(4, account: "@a_brokerage")}""", 547, "CK_FundValuationLines_Account");
        await ShouldViolate($"{Charged()}{ValuationLine(4)}{ValuationLine(4)}", 2601, "UX_FundValuationLines_FundValuationId_ManagementFeePayable");
        await ShouldViolate(
            $"""{Charged()}{ValuationLine(5, "@expense")}{ValuationLine(5, "@expense")}""", 2601, "UX_FundValuationLines_FundValuationId_FundExpenseId");
    }

    /// <summary>§6: every other kind keeps its account.</summary>
    [Test]
    public Task ALineOfASettlement_WithNoAccount_Violates() =>
        ShouldViolate($"""
            {World()}
            INSERT INTO [DealingSettlements]
                ([PublicId], [TenantId], [ManagedFundId], [PricingDay], [Direction], [Currency], [Amount], [Reference], [Status], [Failure], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @fund, '2027-03-01', 1, 'NZD', 10, 'DS-1', 3, 0, SYSDATETIMEOFFSET(), N'test');
            INSERT INTO [FundValuationLines] ([TenantId], [FundValuationId], [Kind], [AccountId], [DealingSettlementId], [Currency], [Amount], [Status], [Value])
            VALUES (@a_tenant, @valuation, 3, NULL, SCOPE_IDENTITY(), 'NZD', 10, 0, 10);
            """, 547, "CK_FundValuationLines_Account");

    /// <summary>R30: kind, schedule, advisory fee charge and fund charge payment.</summary>
    [TestCase("2, NULL, @payment", null)]
    [TestCase("3, NULL, @payment", null)]
    [TestCase("4, NULL, @payment", "CK_TransactionFeeDetails_")]
    [TestCase("2, NULL, NULL", "CK_TransactionFeeDetails_FundChargePayment")]
    [TestCase("3, @a_feeschedule, @payment", "CK_TransactionFeeDetails_FundChargePayment")]
    [TestCase("0, @a_feeschedule, @payment", "CK_TransactionFeeDetails_FundChargePayment")]
    public async Task AFeeDetail_NamesItsPayment(string values, string? constraint)
    {
        var statement = $"""
            {Charged()}{Payment()}{ScratchSchemaDatabase.FeeRows("a")}{FeeDetail(values)}
            SELECT COUNT(*) FROM [TransactionFeeDetails] WHERE [CashLegId] = @a_feeleg;
            """;
        if (constraint is null)
        {
            (await RunAsync(statement)).ShouldBe(1);
            return;
        }

        await ShouldViolate(statement, 547, constraint);
    }

    [Test]
    public async Task ATransaction_TakesTheNewSource()
    {
        (await RunAsync($"""{World()}{Fee(15, "NEWID()")} SELECT COUNT(*) FROM [Transactions] WHERE [Id] = @fee;""")).ShouldBe(1);
        await ShouldViolate($"""{World()}{Fee(18, "NEWID()")}""", 547, "CK_Transactions_Source");
        await ShouldViolate($"""{World()}{Fee(15, "NULL")}""", 547, "CK_Transactions_SourcePublicId");
    }

    /// <summary>R26: at most one open outgoing payment of a fund charge payment.</summary>
    [Test]
    public async Task AnOutgoingPayment_NamesAFundChargePayment_AndOneIsOpen()
    {
        (await RunAsync($"""
            {Charged()}{Payment()}{Outgoing(status: 3)}{Outgoing(status: 0)}
            SELECT COUNT(*) FROM [OutgoingPayments] WHERE [FundChargePaymentId] = @payment;
            """)).ShouldBe(2);
        await ShouldViolate($"{Charged()}{Payment()}{Outgoing(status: 1)}{Outgoing(status: 0)}", 2601, "UX_OutgoingPayments_FundChargePaymentId_Open");
        await ShouldViolate($"{Charged()}{Payment()}{Outgoing(kind: 5)}", 547, "CK_OutgoingPayments_");
        await ShouldViolate($"{Charged()}{Payment()}{Outgoing(kind: 3)}", 547, "CK_OutgoingPayments_Target");
        await ShouldViolate($"""{Charged()}{Outgoing(payment: "NULL")}""", 547, "CK_OutgoingPayments_Target");
    }

    /// <summary>R28, R29: a line is matched to the account, the Transaction and the payment; one that brings the money back is
    /// too. Status, method, matched at, account, Transaction and payment.</summary>
    [TestCase("1, 10, SYSDATETIMEOFFSET(), @a_brokerage, @a_buy, @payment", null)]
    [TestCase("1, 3, SYSDATETIMEOFFSET(), @a_brokerage, @a_buy, @payment", null)]
    [TestCase("1, 0, SYSDATETIMEOFFSET(), @a_brokerage, @a_buy, NULL", null)]
    [TestCase("1, 12, SYSDATETIMEOFFSET(), @a_brokerage, @a_buy, @payment", "CK_BankStatementLines_Match")]
    [TestCase("1, 10, SYSDATETIMEOFFSET(), @a_brokerage, @a_buy, NULL", "CK_BankStatementLines_Match")]
    [TestCase("1, 0, SYSDATETIMEOFFSET(), @a_brokerage, @a_buy, @payment", "CK_BankStatementLines_Match")]
    [TestCase("1, 10, SYSDATETIMEOFFSET(), NULL, NULL, @payment", "CK_BankStatementLines_Match")]
    [TestCase("0, NULL, NULL, NULL, NULL, @payment", "CK_BankStatementLines_Match")]
    public async Task AStatementLine_IsMatchedToAPayment(string values, string? constraint)
    {
        var statement = $"{Charged()}{Payment()}{Line(values)} SELECT COUNT(*) FROM [BankStatementLines] WHERE [ClientMoneyAccountId] = @fund_bank;";
        if (constraint is null)
        {
            (await RunAsync(statement)).ShouldBe(1);
            return;
        }

        await ShouldViolate(statement, 547, constraint);
    }

    [Test]
    public async Task ARun_CountsThePayments_FromZero()
    {
        (await RunAsync($"{World()} SELECT [FundChargePayments] FROM [ValuationRuns] WHERE [Id] = @run;")).ShouldBe(0);
        await ShouldViolate(
            $"{World()} UPDATE [ValuationRuns] SET [FundChargePayments] = -1 WHERE [Id] = @run;", 547, "CK_ValuationRuns_FundChargePayments");
    }

    [Test]
    public async Task EfRead_KeepsTheChargesOfAFund_AndWhatNamesThem()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("FundChargesEf");
        await db.ApplyAllAsync();
        var row = (await db.ReadAsync($"""
            {Charged()}{Payment()}{ScratchSchemaDatabase.FeeRows("a")}{Accrual()}{Accrual(OfExpense)}
            UPDATE [FundExpenses] SET {Approved}, [LastDay] = '2027-06-30', {Stopped}, [LastModified] = SYSDATETIMEOFFSET() WHERE [Id] = @expense;
            UPDATE [FundChargePayments]
            SET [Status] = 3, [PaidAt] = SYSDATETIMEOFFSET(), [FeeTransactionId] = @a_buy, [LastModified] = SYSDATETIMEOFFSET() WHERE [Id] = @payment;
            {Payment(OfAnExpense, "FC-2", variable: "second")}
            UPDATE [FundChargePayments] SET [LastModified] = SYSDATETIMEOFFSET();
            UPDATE [ManagementFeeRates] SET [LastModified] = SYSDATETIMEOFFSET();
            UPDATE [FirmBankAccounts] SET [LastModified] = SYSDATETIMEOFFSET();
            {FeeDetail("2, NULL, @payment")}{Outgoing(status: 1)}{Line("1, 10, SYSDATETIMEOFFSET(), @a_brokerage, @a_buy, @payment")}
            {ValuationLine(4)}{ValuationLine(5, "@expense")}
            UPDATE [OutgoingPayments] SET [LastModified] = SYSDATETIMEOFFSET();
            UPDATE [BankStatementLines] SET [LastModified] = SYSDATETIMEOFFSET();
            UPDATE [ValuationRuns] SET [FundChargePayments] = 1, [LastModified] = SYSDATETIMEOFFSET();
            SELECT @fund, @expense, @rate, @payment, @second, @fund_bank, @firm_bank, @run, @a_adviser, @a_customer, @a_buy, @valuation;
            """)).Single();
        var id = row.Take(11).Select(Convert.ToInt32).ToArray();
        var (fundId, expenseId, rateId, paymentId, secondId) = (id[0], id[1], id[2], id[3], id[4]);
        var valuationId = Convert.ToInt64(row[11]);
        var (first, march31) = (new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 31));

        await using var context = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(db.ConnectionString).Options);
        var rate = await context.Set<ManagementFeeRate>().IgnoreQueryFilters().AsNoTracking().SingleAsync();
        (rate.Id, rate.ManagedFundId, rate.EffectiveFrom, rate.RatePercent).ShouldBe((rateId, fundId, first, 1m));

        var expense = await context.Set<FundExpense>().IgnoreQueryFilters().AsNoTracking().SingleAsync();
        (expense.Id, expense.Name, expense.Currency, expense.Amount, expense.DailyAmount, expense.Status, expense.Memo)
            .ShouldBe((expenseId, "Supervisor fee", "NZD", 7_320m, 20m, FundExpenseStatus.Approved, "Note"));
        (expense.From, expense.To, expense.LastDay).ShouldBe((first, new DateOnly(2028, 2, 29), new DateOnly(2027, 6, 30)));
        (expense.EnteredByUserId, expense.ApprovedByUserId, expense.StoppedByUserId, expense.StopReason).ShouldBe((id[8], id[9], id[8], "Ended"));

        var accruals = await context.Set<FundChargeAccrual>().IgnoreQueryFilters().AsNoTracking().OrderBy(item => item.Kind).ToListAsync();
        accruals.Select(item => (item.Kind, item.Date, item.FundExpenseId, item.ManagementFeeRateId, item.FundValuationId, item.Base, item.RatePercent, item.Amount, item.Complete))
            .ShouldBe(
            [
                (FundChargeKind.ManagementFee, first, null, rateId, valuationId, 1_100_000m, 1m, 30.13698630m, false),
                (FundChargeKind.Expense, first, expenseId, null, valuationId, null, null, 20m, true)
            ]);

        var payments = await context.Set<FundChargePayment>().IgnoreQueryFilters().AsNoTracking().OrderBy(item => item.Id).ToListAsync();
        payments.Select(item => (item.Id, item.Kind, item.FundExpenseId, item.AverageBase, item.ValuationRunId, item.RequestedByUserId, item.Reference, item.Status))
            .ShouldBe(
            [
                (paymentId, FundChargeKind.ManagementFee, null, 1_095_279.0323m, id[7], null, "FC-1", FundChargePaymentStatus.Paid),
                (secondId, FundChargeKind.Expense, expenseId, null, null, id[8], "FC-2", FundChargePaymentStatus.AwaitingPayment)
            ]);
        (payments[0].PeriodFrom, payments[0].PeriodTo, payments[0].Days, payments[0].AccruedAmount, payments[0].Currency, payments[0].Amount)
            .ShouldBe((first, march31, 31, 930.23698630m, "NZD", 930.24m));
        (payments[0].FundBankAccountId, payments[0].FirmBankAccountId, payments[0].FeeTransactionId, payments[0].PaidAt is null)
            .ShouldBe((id[5], id[6], id[10], false));

        var firm = await context.Set<FirmBankAccount>().IgnoreQueryFilters().AsNoTracking().SingleAsync();
        (firm.Id, firm.Currency, firm.BankName, firm.AccountName, firm.IsActive).ShouldBe((id[6], "NZD", "Simulated Bank", "Demo Wealth Limited", true));

        (await context.Set<FundValuationLine>().IgnoreQueryFilters().AsNoTracking().OrderBy(item => item.Kind).ToListAsync())
            .Select(item => (item.Kind, item.AccountId, item.FundExpenseId, item.Value)).ShouldBe(
            [
                (FundValuationLineKind.ManagementFeePayable, null, null, 10m),
                (FundValuationLineKind.ExpensePayable, null, expenseId, 10m)
            ]);
        (await context.Set<TransactionFeeDetail>().IgnoreQueryFilters().Select(item => EF.Property<int?>(item, "FundChargePaymentId")).SingleAsync())
            .ShouldBe(paymentId);
        (await context.Set<OutgoingPayment>().IgnoreQueryFilters().Select(item => EF.Property<int?>(item, "FundChargePaymentId")).SingleAsync())
            .ShouldBe(paymentId);
        (await context.Set<BankStatementLine>().IgnoreQueryFilters().Select(item => EF.Property<int?>(item, "FundChargePaymentId")).SingleAsync())
            .ShouldBe(paymentId);
        (await context.Set<ValuationRun>().IgnoreQueryFilters().Select(item => EF.Property<int>(item, "FundChargePayments")).SingleAsync()).ShouldBe(1);
    }

    /// <summary>§6: no back-fill. A line that the script meets keeps its account, and the script is applied once.</summary>
    [Test]
    public async Task ALineTheScriptMet_KeepsItsAccount()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
        await using var db = await ScratchSchemaDatabase.CreateAsync("FundCharges");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync($"""
            {FundRows()}
            INSERT INTO [StoredValuations]
                ([TenantId], [AccountId], [ValuationDate], [Currency], [Cash], [HoldingsValue], [Total], [Complete], [UnvaluedCount], [ValuationRunId], [ValuedAt])
            VALUES (@a_tenant, @a_brokerage, '2027-03-01', 'NZD', 10, 0, 10, 1, 0, @run, SYSDATETIMEOFFSET());
            INSERT INTO [FundValuationLines] ([TenantId], [FundValuationId], [Kind], [AccountId], [StoredValuationId], [Currency], [Amount], [Status], [Value])
            VALUES (@a_tenant, @valuation, 0, @a_brokerage, SCOPE_IDENTITY(), 'NZD', 10, 0, 10);
            """);

        await db.ApplyAllAsync();
        await db.ApplyAllAsync();

        (await db.ReadAsync("""
            SELECT COUNT(*) FROM [FundValuationLines] line JOIN [Accounts] account ON account.[Id] = line.[AccountId]
            WHERE line.[FundExpenseId] IS NULL AND account.[Name] = N'Brokerage';
            """))[0][0].ShouldBe(1);
        (await db.ReadAsync("SELECT [FundChargePayments] FROM [ValuationRuns];"))[0][0].ShouldBe(0);
        (await db.ReadAsync("""
            SELECT (SELECT COUNT(*) FROM [ManagementFeeRates]) + (SELECT COUNT(*) FROM [FundExpenses]) + (SELECT COUNT(*) FROM [FirmBankAccounts]);
            """))[0][0].ShouldBe(0);
    }

    private const string Approved = "[Status] = 1, [ApprovedByUserId] = @a_customer, [ApprovedAt] = SYSDATETIMEOFFSET()";
    private const string Stopped = "[StoppedByUserId] = @a_adviser, [StoppedAt] = SYSDATETIMEOFFSET(), [StopReason] = N'Ended'";

    /// <summary>Kind, expense, rate, base, rate percent, amount and complete.</summary>
    private const string OfRate = "0, NULL, @rate, 1100000, 1, 30.13698630, 0";

    private const string OfExpense = "1, @expense, NULL, NULL, NULL, 20, 1";

    /// <summary>Kind, expense, average base, run and the person who asked.</summary>
    private const string OfFee = "0, NULL, 1095279.0323, @run, NULL";

    private const string OfAnExpense = "1, @expense, NULL, NULL, @a_adviser";

    /// <summary>A tenant with a fund (<c>@fund</c>), a run (<c>@run</c>), a fund valuation (<c>@valuation</c>) and a fund bank
    /// account (<c>@fund_bank</c>), as the schema was before the script too.</summary>
    private static string FundRows() => $"""
        {ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12])}
        INSERT INTO [ManagedFunds] ([PublicId], [TenantId], [Name], [BaseCurrency], [StartDate], [Status], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, N'Fund', 'NZD', '2027-02-01', 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @fund int = SCOPE_IDENTITY();
        INSERT INTO [ValuationRuns]
            ([PublicId], [TenantId], [ThroughDate], [Trigger], [RanByUserId], [StartedAt], [AccountsProcessed], [AccountsFailed],
             [DaysValued], [DaysIncomplete], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, '2027-03-01', 0, NULL, SYSDATETIMEOFFSET(), 0, 0, 0, 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @run int = SCOPE_IDENTITY();
        INSERT INTO [FundValuations]
            ([TenantId], [ManagedFundId], [ValuationDate], [BaseCurrency], [Assets], [Liabilities], [NetAssetValue], [Complete], [IncompleteLines],
             [ValuationRunId], [ValuedAt])
        VALUES (@a_tenant, @fund, '2027-03-01', 'NZD', 1100000, 0, 1100000, 1, 0, @run, SYSDATETIMEOFFSET());
        DECLARE @valuation bigint = SCOPE_IDENTITY();
        INSERT INTO [ClientMoneyAccounts]
            ([PublicId], [TenantId], [ManagedFundId], [Currency], [BankName], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy], [BankConnection])
        VALUES (NEWID(), @a_tenant, @fund, 'NZD', N'Simulator Bank', N'Fund', LEFT(CONVERT(nvarchar(36), NEWID()), 30), 1, SYSDATETIMEOFFSET(), N'test', N'simulator');
        DECLARE @fund_bank int = SCOPE_IDENTITY();

        """;

    /// <summary><see cref="FundRows"/> with a firm bank account (<c>@firm_bank</c>).</summary>
    private static string World() => $"""{FundRows()}{FirmBank("NZD", "LEFT(CONVERT(nvarchar(36), NEWID()), 30)", "firm_bank")}""";

    /// <summary><see cref="World"/> with a rate (<c>@rate</c>) and an expense (<c>@expense</c>).</summary>
    private static string Charged() => $"{World()}{Rate()}{Expense()}";

    private static string FirmBank(string currency, string number, string variable) => $"""

        INSERT INTO [FirmBankAccounts] ([PublicId], [TenantId], [Currency], [BankName], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, '{currency}', N'Simulated Bank', N'Demo Wealth Limited', {number}, 1, SYSDATETIMEOFFSET(), N'test');
        DECLARE @{variable} int = SCOPE_IDENTITY();

        """;

    private static string Rate(string percent = "1", string from = "2027-03-01", string variable = "rate") => $"""

        INSERT INTO [ManagementFeeRates] ([PublicId], [TenantId], [ManagedFundId], [EffectiveFrom], [RatePercent], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, '{from}', {percent}, SYSDATETIMEOFFSET(), N'test');
        DECLARE @{variable} int = SCOPE_IDENTITY();

        """;

    private static string Expense(string variable = "expense") => $"""

        INSERT INTO [FundExpenses]
            ([PublicId], [TenantId], [ManagedFundId], [Name], [Currency], [Amount], [FromDate], [ToDate], [LastDay], [DailyAmount], [Status], [Memo],
             [EnteredByUserId], [EnteredAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, N'Supervisor fee', 'NZD', 7320, '2027-03-01', '2028-02-29', '2028-02-29', 20, 0, N'Note',
                @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @{variable} int = SCOPE_IDENTITY();

        """;

    private static string Accrual(string values = OfRate, string day = "2027-03-01") => $"""

        INSERT INTO [FundChargeAccruals]
            ([TenantId], [ManagedFundId], [AccrualDate], [FundValuationId], [AccruedAt], [Kind], [FundExpenseId], [ManagementFeeRateId], [Base],
             [RatePercent], [Amount], [Complete])
        VALUES (@a_tenant, @fund, '{day}', @valuation, SYSDATETIMEOFFSET(), {values});

        """;

    private static string Payment(string values = OfFee, string reference = "FC-1", string to = "2027-03-31", string variable = "payment") => $"""

        INSERT INTO [FundChargePayments]
            ([PublicId], [TenantId], [ManagedFundId], [PeriodFrom], [PeriodTo], [Days], [AccruedAmount], [Currency], [Amount], [FundBankAccountId],
             [FirmBankAccountId], [Reference], [Status], [Created], [CreatedBy], [Kind], [FundExpenseId], [AverageBase], [ValuationRunId], [RequestedByUserId])
        VALUES (NEWID(), @a_tenant, @fund, '2027-03-01', '{to}', 31, 930.23698630, 'NZD', 930.24, @fund_bank,
                @firm_bank, '{reference}', 1, SYSDATETIMEOFFSET(), N'test', {values});
        DECLARE @{variable} int = SCOPE_IDENTITY();

        """;

    private static string ValuationLine(int kind, string expense = "NULL", string account = "NULL") => $"""

        INSERT INTO [FundValuationLines] ([TenantId], [FundValuationId], [Kind], [AccountId], [FundExpenseId], [Currency], [Amount], [Status], [Value])
        VALUES (@a_tenant, @valuation, {kind}, {account}, {expense}, 'NZD', 10, 0, 10);

        """;

    /// <summary>The kind, the schedule and the payment of a fee detail on <c>@a_feeleg</c>.</summary>
    private static string FeeDetail(string values) => $"""

        INSERT INTO [TransactionFeeDetails]
            ([CashLegId], [TenantId], [TransactionId], [BasisAmount], [FeeAmount], [Currency], [Kind], [TradeFeeScheduleId], [FundChargePaymentId])
        VALUES (@a_feeleg, @a_tenant, @a_buy, 1095279.0323, 930.24, 'NZD', {values});

        """;

    private static string Fee(int sourceKind, string source) => $"""

        INSERT INTO [Transactions] ([PublicId], [TenantId], [Type], [SourceKind], [SourcePublicId], [BookedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, 18, {sourceKind}, {source}, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @fee int = SCOPE_IDENTITY();

        """;

    private static string Outgoing(int kind = 4, int status = 0, string payment = "@payment") => $"""

        INSERT INTO [OutgoingPayments]
            ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [Kind], [InstructionPublicId], [FundChargePaymentId], [Amount], [Currency], [Status], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund_bank, N'simulator', {kind}, NEWID(), {payment}, 930.24, 'NZD', {status}, SYSDATETIMEOFFSET(), N'test');

        """;

    private static string Line(string values) => $"""

        INSERT INTO [BankStatementLines]
            ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [OutsideId], [ValueDate], [Direction], [Amount], [Currency], [ReceivedAt],
             [Created], [CreatedBy], [Status], [MatchMethod], [MatchedAt], [MatchedAccountId], [MatchedTransactionId], [FundChargePaymentId])
        VALUES (NEWID(), @a_tenant, @fund_bank, N'simulator', CONVERT(nvarchar(100), NEWID()), '2027-04-02', 1, 930.24, 'NZD', SYSDATETIMEOFFSET(),
                SYSDATETIMEOFFSET(), N'test', {values});

        """;

    private static async Task ShouldViolate(string statement, int number, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(statement));

        exception.Message.ShouldContain(constraint);
        exception.Number.ShouldBe(number);
    }

    /// <summary>Runs <paramref name="statement"/> on the schema test database, then rolls back.</summary>
    private static async Task<object?> RunAsync(string statement)
    {
        await using var connection = new SqlConnection(SchemaDatabaseSetup.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = connection.BeginTransaction();
        try
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = statement;
            return await command.ExecuteScalarAsync();
        }
        finally
        {
            await transaction.RollbackAsync();
        }
    }
}
