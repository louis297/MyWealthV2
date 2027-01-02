using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Fund tax §6: the investor rate notices, the attributions and the tax quarters with their lines, and what the managed
/// funds, the register lines, the fund valuations, the statement lines, the Transactions, the deals of a pricing error and the runs
/// gain (script 0111).</summary>
[Parallelizable]
public class FundTaxSchemaTests
{
    private const string Script = "0111_fund_tax.sql";

    [Test]
    public void SchemaDirectory_Includes0111Script() =>
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);

    /// <summary>§6: every FK is RESTRICT.</summary>
    [Test]
    public async Task TheForeignKeys_AreRestrict()
    {
        (await RunAsync("""
            SELECT STRING_AGG(CONVERT(nvarchar(max), [name]), N',') WITHIN GROUP (ORDER BY [name]) FROM sys.foreign_keys
            WHERE ([name] LIKE N'FK[_]CustomerInvestorRateNotices%' OR [name] LIKE N'%FundAttribution%' OR [name] LIKE N'%FundTaxQuarter%'
                    OR [name] LIKE N'%FundTaxLine%' OR [name] LIKE N'%FundTaxPayment%')
                AND [delete_referential_action] = 0 AND [update_referential_action] = 0;
            """)).ShouldBe(string.Join(',', new[]
        {
            "FK_BankStatementLines_FundTaxPayments_TenantId_FundTaxPaymentId",
            "FK_CustomerInvestorRateNotices_Tenants_TenantId",
            "FK_CustomerInvestorRateNotices_Users_TenantId_RecordedByUserId",
            "FK_CustomerInvestorRateNotices_Users_TenantId_UserId",
            "FK_FundAttributionLines_Accounts_TenantId_AccountId",
            "FK_FundAttributionLines_FundAttributions_TenantId_FundAttributionId",
            "FK_FundAttributionLines_Tenants_TenantId",
            "FK_FundAttributions_FundIncomes_TenantId_FundIncomeId",
            "FK_FundAttributions_ManagedFunds_TenantId_ManagedFundId",
            "FK_FundAttributions_Tenants_TenantId",
            "FK_FundAttributions_ValuationRuns_TenantId_ValuationRunId",
            "FK_FundTaxLines_Accounts_TenantId_AccountId",
            "FK_FundTaxLines_CustomerInvestorRateNotices_TenantId_InvestorRateNoticeId",
            "FK_FundTaxLines_FundTaxQuarters_TenantId_FundTaxQuarterId",
            "FK_FundTaxLines_Tenants_TenantId",
            "FK_FundTaxLines_Transactions_TenantId_TransactionId",
            "FK_FundTaxLines_Users_TenantId_CustomerUserId",
            "FK_FundTaxPaymentParts_FundTaxPayments_TenantId_FundTaxPaymentId",
            "FK_FundTaxPaymentParts_FundTaxQuarters_TenantId_FundTaxQuarterId",
            "FK_FundTaxPaymentParts_Tenants_TenantId",
            "FK_FundTaxPayments_BankStatementLines_TenantId_StatementLineId",
            "FK_FundTaxPayments_ManagedFunds_TenantId_ManagedFundId",
            "FK_FundTaxPayments_Tenants_TenantId",
            "FK_FundTaxPayments_Transactions_TenantId_TransactionId",
            "FK_FundTaxPayments_Users_TenantId_RecordedByUserId",
            "FK_FundTaxQuarters_ManagedFunds_TenantId_ManagedFundId",
            "FK_FundTaxQuarters_Tenants_TenantId",
            "FK_FundTaxQuarters_Users_TenantId_ReleasedByUserId",
            "FK_FundTaxQuarters_ValuationRuns_TenantId_AppliedRunId",
            "FK_FundTaxQuarters_ValuationRuns_TenantId_WorkedOutRunId",
            "FK_FundValuationLines_FundTaxQuarters_TenantId_FundTaxQuarterId",
            "FK_InlandRevenueFiles_FundTaxQuarters_TenantId_FundTaxQuarterId",
            "FK_PricingErrorDeals_FundTaxLines_TenantId_FundTaxLineId",
            "FK_UnitRegisterLines_FundTaxLines_TenantId_FundTaxLineId"
        }));
    }

    /// <summary>R5: one of the four rates, and as many notices as the Customer gave.</summary>
    [Test]
    public async Task ANotice_HasOneOfTheFourRates()
    {
        (await RunAsync($"""
            {World()}{Notice("0")}{Notice("10.5", "second")}{Notice("17.5", "third")}{Notice("28", "fourth")}
            SELECT COUNT(*) FROM [CustomerInvestorRateNotices] WHERE [UserId] = @a_customer;
            """)).ShouldBe(4);
        await ShouldViolate($"""{World()}{Notice("33")}""", 547, "CK_CustomerInvestorRateNotices_RatePercent");
    }

    /// <summary>R9: no day is attributed whose income is not worked out.</summary>
    [Test]
    public async Task AFund_IsAttributedThroughNoDayWithoutIncome()
    {
        const string valued = " UPDATE [ManagedFunds] SET [ValuedThrough] = '2027-12-31', [IncomeThrough] = '2027-12-30' WHERE [Id] = @fund;";
        (await RunAsync($"{World()}{valued} UPDATE [ManagedFunds] SET [AttributedThrough] = '2027-12-30' WHERE [Id] = @fund; SELECT @@ROWCOUNT;")).ShouldBe(1);
        await ShouldViolate(
            $"{World()}{valued} UPDATE [ManagedFunds] SET [AttributedThrough] = '2027-12-31' WHERE [Id] = @fund;", 547, "CK_ManagedFunds_AttributedThrough");
        await ShouldViolate(
            $"{World()} UPDATE [ManagedFunds] SET [AttributedThrough] = '2027-12-30' WHERE [Id] = @fund;", 547, "CK_ManagedFunds_AttributedThrough");
    }

    /// <summary>R12: one attribution per fund and day and per income, and one line per Account.</summary>
    [Test]
    public async Task ADay_IsAttributedOnce_AndAnAccountHasOneLine()
    {
        (await RunAsync($"{World()}{Attribution()}{AttributionLine()} SELECT COUNT(*) FROM [FundAttributionLines] WHERE [FundAttributionId] = @attribution;")).ShouldBe(1);
        await ShouldViolate($"""{World()}{Attribution()}{Attribution(variable: "second")}""", 2627, "UQ_FundAttributions_");
        await ShouldViolate($"""{World()}{Attribution()}{Attribution("2027-12-30", "second")}""", 2627, "UQ_FundAttributions_FundIncomeId");
        await ShouldViolate($"{World()}{Attribution()}{AttributionLine()}{AttributionLine()}", 2627, "UQ_FundAttributionLines_FundAttributionId_AccountId");
    }

    [TestCase("[UnitsOnIssue] = -1", "CK_FundAttributions_UnitsOnIssue")]
    [TestCase("[UnattributedAmount] = 1", "CK_FundAttributions_Amounts")]
    public Task AnAttribution_OutsideTheChecks_Violates(string set, string constraint) =>
        ShouldViolate($"{World()}{Attribution()} UPDATE [FundAttributions] SET {set} WHERE [Id] = @attribution;", 547, constraint);

    [Test]
    public Task AnAttributionLine_HasUnits() =>
        ShouldViolate($"{World()}{Attribution()}{AttributionLine()} UPDATE [FundAttributionLines] SET [Units] = 0;", 547, "CK_FundAttributionLines_Units");

    /// <summary>R13, R14: one record per fund, tax year and quarter, and one line per Account.</summary>
    [Test]
    public async Task AQuarter_IsWorkedOutOnce_AndAnAccountHasOneLine()
    {
        await ShouldViolate($"""{World()}{Quarter()}{Quarter("second")}""", 2627, "UQ_FundTaxQuarters_ManagedFundId_TaxYear_Quarter");
        await ShouldViolate($"""{World()}{Quarter()}{TaxLine()}{TaxLine("second")}""", 2627, "UQ_FundTaxLines_FundTaxQuarterId_AccountId");
    }

    /// <summary>R18, R24, R29: a release, an application and a payment are each whole. The first argument is whether the quarter is
    /// applied, with nothing to pay, before the change.</summary>
    [TestCase(false, Released)]
    [TestCase(false, "[Status] = 0, [Complete] = 0")]
    [TestCase(true, "[PaymentStatus] = 1, [TaxPayable] = 120.53")]
    [TestCase(true, "[PaymentStatus] = 1, [TaxPayable] = -12.05")]
    [TestCase(true, "[TaxPayable] = 120.53, " + Recorded)]
    public async Task AQuarter_ChangesInsideTheChecks(bool applied, string set) =>
        (await RunAsync($"""
            {World()}{Quarter()}{(applied ? Apply : string.Empty)}{StatementLine("0, NULL, NULL, NULL, NULL, NULL")}
            UPDATE [FundTaxQuarters] SET {set} WHERE [Id] = @quarter; SELECT @@ROWCOUNT;
            """)).ShouldBe(1);

    [TestCase(false, "[Quarter] = 0", "CK_FundTaxQuarters_Quarter")]
    [TestCase(false, "[Quarter] = 5", "CK_FundTaxQuarters_Quarter")]
    [TestCase(false, "[ToDate] = '2027-12-28'", "CK_FundTaxQuarters_Days")]
    [TestCase(false, "[Status] = 3", "CK_FundTaxQuarters_Status")]
    [TestCase(false, "[PaymentStatus] = 3", "CK_FundTaxQuarters_Payment")]
    [TestCase(false, "[Status] = 0", "CK_FundTaxQuarters_Release")]
    [TestCase(false, "[Complete] = 0", "CK_FundTaxQuarters_Release")]
    [TestCase(false, "[ReleaseReason] = N'Note'", "CK_FundTaxQuarters_Release")]
    [TestCase(false, "[Status] = 0, " + Released, "CK_FundTaxQuarters_Release")]
    [TestCase(false, "[Status] = 2", "CK_FundTaxQuarters_Applied")]
    [TestCase(false, "[AppliedDay] = '2028-01-03'", "CK_FundTaxQuarters_Applied")]
    [TestCase(false, "[PaymentStatus] = 1", "CK_FundTaxQuarters_Payment")]
    [TestCase(true, "[Price] = NULL", "CK_FundTaxQuarters_Applied")]
    [TestCase(true, "[TaxPayable] = NULL", "CK_FundTaxQuarters_Applied")]
    [TestCase(true, "[Price] = 0", "CK_FundTaxQuarters_Price")]
    [TestCase(true, "[UnitsIssued] = -1", "CK_FundTaxQuarters_Units")]
    [TestCase(true, "[TaxPayable] = 120.53", "CK_FundTaxQuarters_Payment")]
    [TestCase(true, "[PaymentStatus] = 1", "CK_FundTaxQuarters_Payment")]
    [TestCase(true, "[TaxPayable] = 120.53, [PaymentStatus] = 2", "CK_FundTaxQuarters_Payment")]
    [TestCase(true, "[TaxPayable] = 120.53, [PaymentStatus] = 1, [PaidAmount] = 120.53", "CK_FundTaxQuarters_Payment")]
    public Task AQuarter_ChangedOutsideTheChecks_Violates(bool applied, string set, string constraint) =>
        ShouldViolate(
            $"{World()}{Quarter()}{(applied ? Apply : string.Empty)} UPDATE [FundTaxQuarters] SET {set} WHERE [Id] = @quarter;", 547, constraint);

    [TestCase(LineApplied + ", [Outcome] = 0, [Units] = 165.4511, [Amount] = 172.40, [TransactionId] = @a_buy")]
    [TestCase(LineApplied + ", [Outcome] = 3, [Units] = 0, [Amount] = 0")]
    [TestCase("[RateBasis] = 1, [InvestorRateNoticeId] = NULL")]
    [TestCase("[RatePercent] = 0")]
    public async Task ATaxLine_ChangesInsideTheChecks(string set) =>
        (await RunAsync($"{World()}{Quarter()}{TaxLine()} UPDATE [FundTaxLines] SET {set} WHERE [Id] = @line; SELECT @@ROWCOUNT;")).ShouldBe(1);

    [TestCase("[RatePercent] = 33", "CK_FundTaxLines_RatePercent")]
    [TestCase("[RateBasis] = 4", "CK_FundTaxLines_")]
    [TestCase("[RateBasis] = 1", "CK_FundTaxLines_InvestorRateNotice")]
    [TestCase("[InvestorRateNoticeId] = NULL", "CK_FundTaxLines_InvestorRateNotice")]
    [TestCase("[Outcome] = 3", "CK_FundTaxLines_Applied")]
    [TestCase("[Units] = 1", "CK_FundTaxLines_")]
    [TestCase(LineApplied + ", [Outcome] = 5, [Units] = 0, [Amount] = 0", "CK_FundTaxLines_Outcome")]
    [TestCase(LineApplied + ", [Outcome] = 3, [Units] = 0", "CK_FundTaxLines_Applied")]
    [TestCase(LineApplied + ", [Outcome] = 0, [Units] = -1, [Amount] = 0", "CK_FundTaxLines_Units")]
    [TestCase(LineApplied + ", [Outcome] = 0, [Units] = 1, [Amount] = 1", "CK_FundTaxLines_Transaction")]
    [TestCase(LineApplied + ", [Outcome] = 3, [Units] = 0, [Amount] = 0, [TransactionId] = @a_buy", "CK_FundTaxLines_Transaction")]
    [TestCase("[TransactionId] = @a_buy", "CK_FundTaxLines_Transaction")]
    public Task ATaxLine_ChangedOutsideTheChecks_Violates(string set, string constraint) =>
        ShouldViolate($"{World()}{Quarter()}{TaxLine()} UPDATE [FundTaxLines] SET {set} WHERE [Id] = @line;", 547, constraint);

    /// <summary>R23: units cancelled for tax or issued for a credit name the tax line, once. Kind, reason and tax line.</summary>
    [Test]
    public async Task ARegisterLine_NamesItsTaxLine()
    {
        (await RunAsync($"""{World()}{Quarter()}{TaxLine()}{RegisterLine("1, 3, @line")} SELECT COUNT(*) FROM [UnitRegisterLines] WHERE [FundTaxLineId] = @line;""")).ShouldBe(1);
        (await RunAsync($"""{World()}{Quarter()}{TaxLine()}{RegisterLine("0, 4, @line")} SELECT COUNT(*) FROM [UnitRegisterLines] WHERE [FundTaxLineId] = @line;""")).ShouldBe(1);
        foreach (var values in new[] { "0, 3, @line", "1, 4, @line", "1, 3, NULL", "0, 4, NULL", "1, 1, @line", "0, 2, @line" })
        {
            await ShouldViolate($"{World()}{Quarter()}{TaxLine()}{RegisterLine(values)}", 547, "CK_UnitRegisterLines_Instruction");
        }

        await ShouldViolate($"""{World()}{Quarter()}{TaxLine()}{RegisterLine("0, 5, @line")}""", 547, "CK_UnitRegisterLines_");
        await ShouldViolate(
            $"""{World()}{Quarter()}{TaxLine()}{RegisterLine("1, 3, @line")}{RegisterLine("1, 3, @line")}""", 2601, "UX_UnitRegisterLines_FundTaxLineId");
    }

    [Test]
    public async Task ATransaction_TakesTheNewSources()
    {
        foreach (var (type, source) in new[] { (20, 18), (19, 18), (1, 19), (0, 19) })
        {
            (await RunAsync($"{World()}{Transaction(type, source)} SELECT COUNT(*) FROM [Transactions] WHERE [Id] = @tax;")).ShouldBe(1);
        }

        await ShouldViolate($"{World()}{Transaction(0, 20)}", 547, "CK_Transactions_Source");
        await ShouldViolate($"""{World()}{Transaction(20, 18, "NULL")}""", 547, "CK_Transactions_SourcePublicId");
    }

    /// <summary>R27: what the fund owes and what it is owed name the quarter and the account of the fund. Kind, account, quarter.</summary>
    [Test]
    public async Task ALineOfAFundValuation_CountsTheTaxOfAQuarter()
    {
        (await RunAsync($"""
            {World()}{Quarter()}{ValuationLine("8, @a_brokerage, @quarter")}
            UPDATE [FundValuationLines] SET [Kind] = 9 WHERE [FundTaxQuarterId] = @quarter; SELECT @@ROWCOUNT;
            """)).ShouldBe(1);
        await ShouldViolate($"""{World()}{Quarter()}{ValuationLine("10, @a_brokerage, @quarter")}""", 547, "CK_FundValuationLines_");
        await ShouldViolate($"""{World()}{ValuationLine("8, @a_brokerage, NULL")}""", 547, "CK_FundValuationLines_Source");
        await ShouldViolate($"""{World()}{Quarter()}{ValuationLine("4, NULL, @quarter")}""", 547, "CK_FundValuationLines_Source");
        await ShouldViolate($"""{World()}{Quarter()}{ValuationLine("8, NULL, @quarter")}""", 547, "CK_FundValuationLines_Account");
        await ShouldViolate(
            $"""{World()}{Quarter()}{ValuationLine("8, @a_brokerage, @quarter")}{ValuationLine("8, @a_brokerage, @quarter")}""", 2601,
            "UX_FundValuationLines_FundValuationId_FundTaxQuarterId");
    }

    /// <summary>R29: the line of a payment carries the account, the Transaction and the payment (script 0116). Status, method, matched at,
    /// account, Transaction and payment.</summary>
    [TestCase("1, 12, SYSDATETIMEOFFSET(), @a_brokerage, @a_buy, @payment", null)]
    [TestCase("1, 0, SYSDATETIMEOFFSET(), @a_brokerage, @a_buy, NULL", null)]
    [TestCase("1, 13, SYSDATETIMEOFFSET(), @a_brokerage, @a_buy, @payment", "CK_BankStatementLines_Match")]
    [TestCase("1, 12, SYSDATETIMEOFFSET(), @a_brokerage, @a_buy, NULL", "CK_BankStatementLines_Match")]
    [TestCase("1, 12, SYSDATETIMEOFFSET(), NULL, NULL, @payment", "CK_BankStatementLines_Match")]
    [TestCase("1, 0, SYSDATETIMEOFFSET(), @a_brokerage, @a_buy, @payment", "CK_BankStatementLines_Match")]
    [TestCase("0, NULL, NULL, NULL, NULL, @payment", "CK_BankStatementLines_Match")]
    public async Task AStatementLine_IsMatchedToAPayment(string values, string? constraint)
    {
        var statement = $"""
            {World()}{StatementLine("0, NULL, NULL, NULL, NULL, NULL")}{Payment("120.53, 0, NULL")}{StatementLine(values, "line")}
            SELECT COUNT(*) FROM [BankStatementLines] WHERE [Id] = @line;
            """;
        if (constraint is null)
        {
            (await RunAsync(statement)).ShouldBe(1);
            return;
        }

        await ShouldViolate(statement, 547, constraint);
    }

    /// <summary>R33: a deal of a pricing error is an instruction or a tax line, and an error has each once. Kind, instruction and tax
    /// line.</summary>
    [Test]
    public async Task ADealOfAPricingError_NamesOneOfItsTwoSources()
    {
        (await RunAsync($"""{Erred()}{Deal("0, @instruction, NULL")}{Deal("1, NULL, @line")}{Deal("2, NULL, @other_line")} SELECT COUNT(*) FROM [PricingErrorDeals] WHERE [PricingErrorId] = @error;"""))
            .ShouldBe(3);
        foreach (var values in new[] { "0, NULL, NULL", "0, NULL, @line", "0, @instruction, @line", "1, @instruction, NULL", "2, NULL, NULL" })
        {
            await ShouldViolate($"{Erred()}{Deal(values)}", 547, "CK_PricingErrorDeals_Source");
        }

        await ShouldViolate($"""{Erred()}{Deal("3, NULL, @line")}""", 547, "CK_PricingErrorDeals_");
        await ShouldViolate($"""{Erred()}{Deal("1, NULL, @line")}{Deal("1, NULL, @line")}""", 2601, "UX_PricingErrorDeals_PricingErrorId_FundTaxLineId");
        await ShouldViolate(
            $"""{Erred()}{Deal("0, @instruction, NULL")}{Deal("0, @instruction, NULL")}""", 2601, "UX_PricingErrorDeals_PricingErrorId_DealingInstructionId");
    }

    [Test]
    public async Task ARun_CountsTheTax_FromZero()
    {
        (await RunAsync($"""
            {World()}
            SELECT [FundAttributionDays] + [FundTaxQuartersWorkedOut] + [FundTaxQuartersHeld] + [FundTaxLinesApplied] FROM [ValuationRuns] WHERE [Id] = @run;
            """)).ShouldBe(0);
        foreach (var count in new[] { "FundAttributionDays", "FundTaxQuartersWorkedOut", "FundTaxQuartersHeld", "FundTaxLinesApplied" })
        {
            await ShouldViolate($"{World()} UPDATE [ValuationRuns] SET [{count}] = -1 WHERE [Id] = @run;", 547, "CK_ValuationRuns_FundTaxCounts");
        }
    }

    [Test]
    public async Task EfRead_KeepsTheTaxOfAFund_AndWhatNamesIt()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("FundTaxEf");
        await db.ApplyAllAsync();
        var row = (await db.ReadAsync($"""
            {Erred()}{Attribution()}{AttributionLine()}{Transaction(20, 18)}
            UPDATE [ManagedFunds] SET [ValuedThrough] = '2027-12-31', [IncomeThrough] = '2027-12-31', [LastModified] = SYSDATETIMEOFFSET();
            UPDATE [ManagedFunds] SET [AttributedThrough] = '2027-12-29';
            {StatementLine("0, NULL, NULL, NULL, NULL, NULL")}{Payment("121.80, 1.27, N'Interest'")}
            UPDATE [BankStatementLines]
            SET [Status] = 1, [MatchMethod] = 12, [MatchedAt] = SYSDATETIMEOFFSET(), [MatchedAccountId] = @a_brokerage, [MatchedTransactionId] = @a_buy,
                [FundTaxPaymentId] = @payment;
            INSERT INTO [FundTaxPaymentParts] ([TenantId], [FundTaxPaymentId], [FundTaxQuarterId], [Amount]) VALUES (@a_tenant, @payment, @quarter, 120.53);
            UPDATE [BankStatementLines] SET [LastModified] = SYSDATETIMEOFFSET();
            UPDATE [FundTaxLines] SET {LineApplied}, [Outcome] = 0, [Units] = 165.4511, [Amount] = 172.40, [TransactionId] = @a_buy WHERE [Id] = @line;
            UPDATE [FundTaxQuarters] SET {Released}, [LastModified] = SYSDATETIMEOFFSET() WHERE [Id] = @quarter;
            {Apply} UPDATE [FundTaxQuarters] SET [TaxPayable] = 120.53, {Recorded} WHERE [Id] = @quarter;
            {RegisterLine("1, 3, @line")}{ValuationLine("8, @a_brokerage, @quarter")}{Deal("1, NULL, @line")}
            UPDATE [ValuationRuns]
            SET [FundAttributionDays] = 1, [FundTaxQuartersWorkedOut] = 2, [FundTaxQuartersHeld] = 3, [FundTaxLinesApplied] = 4, [LastModified] = SYSDATETIMEOFFSET();
            SELECT @fund, @income, @run, @a_brokerage, @a_customer, @a_adviser, @quarter, @line, @notice, @a_buy, @statement_line;
            """)).Single();
        var id = row.Select(Convert.ToInt64).ToArray();
        var (from, to) = (new DateOnly(2027, 12, 29), new DateOnly(2027, 12, 31));

        await using var context = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(db.ConnectionString).Options);
        (await context.Set<ManagedFund>().IgnoreQueryFilters().Select(item => EF.Property<DateOnly?>(item, "AttributedThrough")).SingleAsync()).ShouldBe(from);
        var notice = await context.Set<InvestorRateNotice>().IgnoreQueryFilters().AsNoTracking().SingleAsync(item => item.Id == (int)id[8]);
        ((long)notice.UserId, notice.RatePercent, notice.NotifiedOn, (long)notice.RecordedByUserId).ShouldBe((id[4], 28m, new DateOnly(2027, 11, 10), id[5]));

        var attribution = await context.Set<FundAttribution>().IgnoreQueryFilters().AsNoTracking().Include(item => item.Lines).SingleAsync();
        ((long)attribution.ManagedFundId, attribution.Date, attribution.TaxYear, attribution.FundIncomeId, (long)attribution.ValuationRunId)
            .ShouldBe((id[0], from, 2028, id[1], id[2]));
        (attribution.UnitsOnIssue, attribution.TaxableAmount, attribution.AttributedAmount, attribution.UnattributedAmount, attribution.LineCount)
            .ShouldBe((1_000_000m, 5_000m, 4_999.99999999m, 0.00000001m, 1));
        (attribution.ImputationCredits, attribution.ForeignTaxCredits, attribution.Complete).ShouldBe((350m, 0m, true));
        var share = attribution.Lines.Single();
        ((long)share.AccountId, share.Units, share.Amount, share.ImputationCredit, share.ForeignTaxCredit)
            .ShouldBe((id[3], 400_000m, 2_000.12345678m, 140m, 0m));

        var quarter = await context.Set<FundTaxQuarter>().IgnoreQueryFilters().AsNoTracking().Include(item => item.Lines).SingleAsync();
        ((long)quarter.Id, (long)quarter.ManagedFundId, quarter.TaxYear, quarter.Quarter, quarter.From, quarter.To).ShouldBe((id[6], id[0], 2028, 3, from, to));
        (quarter.Status, quarter.Complete, quarter.ReleaseReason, (long?)quarter.ReleasedByUserId).ShouldBe((FundTaxQuarterStatus.Applied, false, "Note", id[5]));
        (quarter.AppliedDay, quarter.Price, (long?)quarter.AppliedRunId, quarter.UnitsCancelled, quarter.UnitsIssued)
            .ShouldBe((new DateOnly(2028, 1, 3), 1.0420m, id[2], 165.4511m, 49.7792m));
        (quarter.AttributedAmount, quarter.TaxPayable, quarter.PaymentStatus).ShouldBe((4_500m, 120.53m, FundTaxPaymentStatus.Recorded));
        (quarter.PaidAmount, quarter.Outstanding, quarter.PaymentRecordedAt is null).ShouldBe((120.53m, 0m, false));
        var payment = await context.Set<FundTaxPayment>().IgnoreQueryFilters().AsNoTracking().Include(item => item.Parts).SingleAsync();
        ((long)payment.ManagedFundId, (long)payment.StatementLineId, (long)payment.TransactionId, (long)payment.RecordedByUserId).ShouldBe((id[0], id[10], id[9], id[5]));
        (payment.Amount, payment.Difference, payment.DifferenceReason).ShouldBe((121.80m, 1.27m, "Interest"));
        payment.Parts.Select(part => ((long)part.FundTaxQuarterId, part.Amount)).ShouldBe([(id[6], 120.53m)]);
        quarter.RowVersion.ShouldNotBeEmpty();
        var line = quarter.Lines.Single(item => item.Id == (int)id[7]);
        ((long)line.AccountId, (long)line.CustomerUserId, line.AttributedAmount, line.RatePercent, line.RateBasis, (long?)line.InvestorRateNoticeId)
            .ShouldBe((id[3], id[4], 1_830m, 28m, InvestorRateBasis.Notified, id[8]));
        (line.Tax, line.ImputationCredits, line.ImputationCreditsUsed, line.ForeignTaxCredits, line.ForeignTaxCreditsBroughtForward)
            .ShouldBe((512.40m, 141m, 140m, 200m, 1m));
        (line.ForeignTaxCreditsUsed, line.ForeignTaxCreditsCarriedForward, line.ForeignTaxCreditsForfeited, line.NetTax).ShouldBe((199m, 2m, 3m, 172.40m));
        (line.Outcome, line.AppliedRatePercent, line.Price, line.HeldBefore, line.Units, line.Amount, (long?)line.TransactionId)
            .ShouldBe((FundTaxLineOutcome.UnitsCancelled, 28m, 1.0420m, 400_000m, 165.4511m, 172.40m, id[9]));

        (await context.Set<UnitRegisterLine>().IgnoreQueryFilters().Select(item => EF.Property<int?>(item, "FundTaxLineId")).SingleAsync()).ShouldBe((int)id[7]);
        (await context.Set<FundValuationLine>().IgnoreQueryFilters().Select(item => EF.Property<int?>(item, "FundTaxQuarterId")).SingleAsync()).ShouldBe((int)id[6]);
        (await context.Set<BankStatementLine>().IgnoreQueryFilters().Select(item => EF.Property<int?>(item, "FundTaxPaymentId")).SingleAsync()).ShouldBe(payment.Id);
        (await context.Set<PricingErrorDeal>().IgnoreQueryFilters().Select(item => EF.Property<int?>(item, "FundTaxLineId")).SingleAsync()).ShouldBe((int)id[7]);
        (await context.Set<ValuationRun>().IgnoreQueryFilters()
            .Select(item => EF.Property<int>(item, "FundAttributionDays") * 1000 + EF.Property<int>(item, "FundTaxQuartersWorkedOut") * 100
                + EF.Property<int>(item, "FundTaxQuartersHeld") * 10 + EF.Property<int>(item, "FundTaxLinesApplied"))
            .SingleAsync()).ShouldBe(1234);
        (await context.Transactions.IgnoreQueryFilters().Where(item => (int)item.Type == 20).Select(item => (int)item.SourceKind).SingleAsync()).ShouldBe(18);
    }

    /// <summary>§6: a fund, a run and a deal of a pricing error that the script meets; the script is applied once.</summary>
    [Test]
    public async Task ADealTheScriptMet_IsOfAnInstruction()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
        await using var db = await ScratchSchemaDatabase.CreateAsync("FundTax");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync($"""
            {World()}{Error()}
            INSERT INTO [PricingErrorDeals]
                ([TenantId], [PricingErrorId], [PricingErrorDayId], [DealingInstructionId], [CompensationLineId], [HeldBefore], [Units], [Amount],
                 [CorrectUnits], [CorrectAmount], [UnitsShort], [CashShort], [LossUnits], [Loss])
            VALUES (@a_tenant, @error, @day, @instruction, @compensation, 0, 1, 1, 1, 1, 0, 0, 0, 0);
            """);

        await db.ApplyAllAsync();
        await db.ApplyAllAsync();

        (await db.ReadAsync("SELECT COUNT(*) FROM [PricingErrorDeals] WHERE [Kind] = 0 AND [DealingInstructionId] IS NOT NULL AND [FundTaxLineId] IS NULL;"))[0][0]
            .ShouldBe(1);
        (await db.ReadAsync("SELECT COUNT(*) FROM [ManagedFunds] WHERE [AttributedThrough] IS NULL;"))[0][0].ShouldBe(1);
        (await db.ReadAsync("SELECT (SELECT COUNT(*) FROM [FundAttributions]) + (SELECT COUNT(*) FROM [FundTaxQuarters]);"))[0][0].ShouldBe(0);
    }

    private const string Released =
        "[Complete] = 0, [ReleaseReason] = N'Note', [ReleasedByUserId] = @a_adviser, [ReleasedAt] = SYSDATETIMEOFFSET()";

    private const string Recorded =
        "[PaymentStatus] = 2, [PaidAmount] = 120.53, [PaymentRecordedAt] = SYSDATETIMEOFFSET()";

    /// <summary>What every applied line has, beside its outcome, its units and its amount.</summary>
    private const string LineApplied =
        "[AppliedRatePercent] = 28, [Price] = 1.0420, [HeldBefore] = 400000, [AppliedAt] = SYSDATETIMEOFFSET()";

    /// <summary>The quarter is applied and owes nothing.</summary>
    private const string Apply = """

        UPDATE [FundTaxQuarters]
        SET [Status] = 2, [AppliedDay] = '2028-01-03', [Price] = 1.0420, [AppliedAt] = SYSDATETIMEOFFSET(), [AppliedRunId] = @run,
            [UnitsCancelled] = 165.4511, [UnitsIssued] = 49.7792, [TaxPayable] = 0
        WHERE [Id] = @quarter;

        """;

    /// <summary>A tenant with a fund (<c>@fund</c>), a run (<c>@run</c>), a fund valuation (<c>@valuation</c>), the income of its day
    /// (<c>@income</c>) and a fund bank account (<c>@fund_bank</c>), as the schema was before the script too.</summary>
    private static string World() => $"""
        {ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12])}
        INSERT INTO [ManagedFunds] ([PublicId], [TenantId], [Name], [BaseCurrency], [StartDate], [Status], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, N'Fund', 'NZD', '2027-02-01', 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @fund int = SCOPE_IDENTITY();
        INSERT INTO [ValuationRuns]
            ([PublicId], [TenantId], [ThroughDate], [Trigger], [RanByUserId], [StartedAt], [AccountsProcessed], [AccountsFailed],
             [DaysValued], [DaysIncomplete], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, '2027-12-31', 0, NULL, SYSDATETIMEOFFSET(), 0, 0, 0, 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @run int = SCOPE_IDENTITY();
        INSERT INTO [FundValuations]
            ([TenantId], [ManagedFundId], [ValuationDate], [BaseCurrency], [Assets], [Liabilities], [NetAssetValue], [Complete], [IncompleteLines],
             [ValuationRunId], [ValuedAt])
        VALUES (@a_tenant, @fund, '2027-12-29', 'NZD', 1042000, 0, 1042000, 1, 0, @run, SYSDATETIMEOFFSET());
        DECLARE @valuation bigint = SCOPE_IDENTITY();
        INSERT INTO [FundIncomes]
            ([TenantId], [ManagedFundId], [IncomeDate], [TaxYear], [DaysInTaxYear], [FundValuationId], [AssessableIncome], [Deductions], [NetAmount],
             [TaxableAmount], [NotIncomeAmount], [ImputationCredits], [ForeignTaxCredits], [Complete], [IncompleteLines], [ValuationRunId], [WorkedOutAt])
        VALUES (@a_tenant, @fund, '2027-12-29', 2028, 366, @valuation, 5000, 0, 5000, 5000, 0, 350, 0, 1, 0, @run, SYSDATETIMEOFFSET());
        DECLARE @income bigint = SCOPE_IDENTITY();
        INSERT INTO [ClientMoneyAccounts]
            ([PublicId], [TenantId], [ManagedFundId], [Currency], [BankName], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy], [BankConnection])
        VALUES (NEWID(), @a_tenant, @fund, 'NZD', N'Simulator Bank', N'Fund', LEFT(CONVERT(nvarchar(36), NEWID()), 30), 1, SYSDATETIMEOFFSET(), N'test', N'simulator');
        DECLARE @fund_bank int = SCOPE_IDENTITY();

        """;

    private static string Notice(string rate, string variable = "notice") => $"""

        INSERT INTO [CustomerInvestorRateNotices] ([PublicId], [TenantId], [UserId], [RatePercent], [NotifiedOn], [RecordedByUserId], [RecordedAt])
        VALUES (NEWID(), @a_tenant, @a_customer, {rate}, '2027-11-10', @a_adviser, SYSDATETIMEOFFSET());
        DECLARE @{variable} int = SCOPE_IDENTITY();

        """;

    private static string Attribution(string day = "2027-12-29", string variable = "attribution") => $"""

        INSERT INTO [FundAttributions]
            ([TenantId], [ManagedFundId], [AttributionDate], [TaxYear], [FundIncomeId], [UnitsOnIssue], [TaxableAmount], [AttributedAmount],
             [UnattributedAmount], [ImputationCredits], [ForeignTaxCredits], [Complete], [LineCount], [ValuationRunId], [AttributedAt])
        VALUES (@a_tenant, @fund, '{day}', 2028, @income, 1000000, 5000, 4999.99999999, 0.00000001, 350, 0, 1, 1, @run, SYSDATETIMEOFFSET());
        DECLARE @{variable} bigint = SCOPE_IDENTITY();

        """;

    private static string AttributionLine() => """

        INSERT INTO [FundAttributionLines] ([TenantId], [FundAttributionId], [AccountId], [Units], [Amount], [ImputationCredit], [ForeignTaxCredit])
        VALUES (@a_tenant, @attribution, @a_brokerage, 400000, 2000.12345678, 140, 0);

        """;

    /// <summary>A quarter that is ready, with the notice (<c>@notice</c>) that its lines name.</summary>
    private static string Quarter(string variable = "quarter") => $"""
        {(variable == "quarter" ? Notice("28") : string.Empty)}
        INSERT INTO [FundTaxQuarters]
            ([PublicId], [TenantId], [ManagedFundId], [TaxYear], [Quarter], [FromDate], [ToDate], [Status], [Complete], [AttributedAmount],
             [PaymentStatus], [WorkedOutRunId], [WorkedOutAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, 2028, 3, '2027-12-29', '2027-12-31', 1, 1, 4500, 0, @run, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @{variable} int = SCOPE_IDENTITY();

        """;

    private static string TaxLine(string variable = "line", string account = "@a_brokerage") => $"""

        INSERT INTO [FundTaxLines]
            ([PublicId], [TenantId], [FundTaxQuarterId], [AccountId], [CustomerUserId], [AttributedAmount], [RatePercent], [RateBasis],
             [InvestorRateNoticeId], [Tax], [ImputationCredits], [ImputationCreditsUsed], [ForeignTaxCredits], [ForeignTaxCreditsBroughtForward],
             [ForeignTaxCreditsUsed], [ForeignTaxCreditsCarriedForward], [ForeignTaxCreditsForfeited], [NetTax])
        VALUES (NEWID(), @a_tenant, @quarter, {account}, @a_customer, 1830, 28, 0, @notice, 512.40, 141, 140, 200, 1, 199, 2, 3, 172.40);
        DECLARE @{variable} int = SCOPE_IDENTITY();

        """;

    /// <summary>A pricing error (<c>@error</c>) with a day (<c>@day</c>), the line of an account (<c>@compensation</c>) and an instruction
    /// (<c>@instruction</c>), as the schema was before the script too.</summary>
    private static string Error() => """

        INSERT INTO [UnitPricingSettings]
            ([PublicId], [TenantId], [ManagedFundId], [PricingWeekdays], [PriceDecimals], [UnitDecimals], [PriceMoveLimitPercent], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, 31, 4, 4, 5, SYSDATETIMEOFFSET(), N'test');
        DECLARE @settings int = SCOPE_IDENTITY();
        INSERT INTO [UnitPrices]
            ([PublicId], [TenantId], [ManagedFundId], [PriceDate], [Status], [Basis], [FundValuationId], [UnitPricingSettingsId], [PriceDecimals],
             [UnitsOnIssue], [NetAssetValue], [WorkedOutPrice], [HoldReasons], [Price], [PublishedAt], [ValuationRunId], [WorkedOutAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, '2027-12-29', 1, 1, @valuation, @settings, 4,
                1000000, 1042000, 1.0420, 0, 1.0420, SYSDATETIMEOFFSET(), @run, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @price int = SCOPE_IDENTITY();
        INSERT INTO [PricingErrors]
            ([PublicId], [TenantId], [ManagedFundId], [Status], [Cause], [NoticeText], [FoundOn], [FirstDay], [LastDay], [ReachesThreshold], [Currency],
             [MinimumCompensationAmount], [UnitDecimals], [FundLoss], [ManagementFeeExcess], [FirmPaymentAmount], [EnteredByUserId], [EnteredAt],
             [FirmPaymentReference], [FirmPaymentStatus], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, 0, N'Cause', N'Text', '2027-12-30', '2027-12-29', '2027-12-29', 1, 'NZD',
                0, 4, 0, 0, 0, @a_adviser, SYSDATETIMEOFFSET(), 'PE-1', 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @error int = SCOPE_IDENTITY();
        INSERT INTO [PricingErrorDays]
            ([TenantId], [PricingErrorId], [UnitPriceId], [PriceDate], [PublishedPrice], [Basis], [PricedNetAssetValue], [UnitsOnIssue], [PriceDecimals],
             [CorrectNetAssetValue], [CorrectPrice], [ErrorPercent], [ThresholdPercent], [ReachesThreshold], [ManagementFeeExcess], [Live])
        VALUES (@a_tenant, @error, @price, '2027-12-29', 1.0420, 1, 1042000, 1000000, 4, 1052000, 1.0520, -0.95, 0.30, 1, 0, 1);
        DECLARE @day int = SCOPE_IDENTITY();
        INSERT INTO [PricingErrorCompensationLines]
            ([PublicId], [TenantId], [PricingErrorId], [AccountId], [Position], [LossUnits], [Loss], [Units], [Amount], [BelowMinimum])
        VALUES (NEWID(), @a_tenant, @error, @a_brokerage, 0, 1.5728, 1.65, 1.5728, 1.65, 0);
        DECLARE @compensation int = SCOPE_IDENTITY();
        INSERT INTO [DealingInstructions]
            ([PublicId], [TenantId], [ManagedFundId], [AccountId], [Kind], [RequestedAmount], [PricingDay], [FirstPricingDay],
             [CutOffAt], [Status], [EnteredByUserId], [EnteredAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, @a_brokerage, 0, 20000, '2027-12-29', '2027-12-29', '2027-12-29T02:00:00Z', 0, @a_adviser,
                SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @instruction int = SCOPE_IDENTITY();

        """;

    /// <summary>A pricing error beside two tax lines, <c>@line</c> and <c>@other_line</c>.</summary>
    private static string Erred() => $"""{World()}{Quarter()}{TaxLine()}{TaxLine("other_line", "@a_bank")}{Error()}""";

    /// <summary>The kind, the instruction and the tax line of a deal of a pricing error.</summary>
    private static string Deal(string values) => $"""

        INSERT INTO [PricingErrorDeals]
            ([TenantId], [PricingErrorId], [PricingErrorDayId], [CompensationLineId], [HeldBefore], [Units], [Amount], [CorrectUnits], [CorrectAmount],
             [UnitsShort], [CashShort], [LossUnits], [Loss], [Kind], [DealingInstructionId], [FundTaxLineId])
        VALUES (@a_tenant, @error, @day, @compensation, 400000, 165.4511, 172.40, 163.8784, 172.40, 1.5727, 0, 1.5727, 1.65, {values});

        """;

    /// <summary>The kind, the reason and the tax line of a register line.</summary>
    private static string RegisterLine(string values) => $"""

        INSERT INTO [UnitRegisterLines]
            ([PublicId], [TenantId], [ManagedFundId], [AccountId], [EffectiveDate], [Units], [RecordedAt], [TransactionId], [Kind], [Reason], [FundTaxLineId])
        VALUES (NEWID(), @a_tenant, @fund, @a_brokerage, '2028-01-03', 165.4511, SYSDATETIMEOFFSET(), @a_buy, {values});

        """;

    private static string Transaction(int type, int sourceKind, string source = "NEWID()") => $"""

        INSERT INTO [Transactions] ([PublicId], [TenantId], [Type], [SourceKind], [SourcePublicId], [BookedAt], [Created], [CreatedBy], [LastModified])
        VALUES (NEWID(), @a_tenant, {type}, {sourceKind}, {source}, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test', SYSDATETIMEOFFSET());
        DECLARE @tax int = SCOPE_IDENTITY();

        """;

    /// <summary>The kind, the account and the quarter of a line of a fund valuation.</summary>
    private static string ValuationLine(string values) => $"""

        INSERT INTO [FundValuationLines]
            ([TenantId], [FundValuationId], [Currency], [Amount], [Status], [Value], [Kind], [AccountId], [FundTaxQuarterId])
        VALUES (@a_tenant, @valuation, 'NZD', 120.53, 0, 120.53, {values});

        """;

    /// <summary>The amount, the difference and the reason of a payment of <c>@statement_line</c> (script 0116).</summary>
    private static string Payment(string values) => $"""

        INSERT INTO [FundTaxPayments]
            ([PublicId], [TenantId], [ManagedFundId], [StatementLineId], [TransactionId], [RecordedByUserId], [RecordedAt], [Amount], [Difference], [DifferenceReason])
        VALUES (NEWID(), @a_tenant, @fund, @statement_line, @a_buy, @a_adviser, SYSDATETIMEOFFSET(), {values});
        DECLARE @payment int = SCOPE_IDENTITY();

        """;

    private static string StatementLine(string values, string variable = "statement_line") => $"""

        INSERT INTO [BankStatementLines]
            ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [OutsideId], [ValueDate], [Direction], [Amount], [Currency], [ReceivedAt],
             [Created], [CreatedBy], [Status], [MatchMethod], [MatchedAt], [MatchedAccountId], [MatchedTransactionId], [FundTaxPaymentId])
        VALUES (NEWID(), @a_tenant, @fund_bank, N'simulator', CONVERT(nvarchar(100), NEWID()), '2028-01-20', 1, 120.53, 'NZD', SYSDATETIMEOFFSET(),
                SYSDATETIMEOFFSET(), N'test', {values});
        DECLARE @{variable} int = SCOPE_IDENTITY();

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
