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

/// <summary>Fund pricing errors §6: the errors with their days, deals and compensation lines, and what the pricing settings, the
/// register lines, the Transactions, the dealing settlements, the fund valuations, the statement lines and the runs gain (script
/// 0109).</summary>
[Parallelizable]
public class FundPricingErrorsSchemaTests
{
    private const string Script = "0109_fund_pricing_errors.sql";

    [Test]
    public void SchemaDirectory_Includes0109Script()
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
            WHERE [name] LIKE N'%PricingError%' AND [delete_referential_action] = 0 AND [update_referential_action] = 0;
            """)).ShouldBe(string.Join(',', new[]
        {
            "FK_BankStatementLines_PricingErrors_TenantId_PricingErrorId",
            "FK_FundValuationLines_PricingErrors_TenantId_PricingErrorId",
            "FK_PricingErrorCompensationLines_Accounts_TenantId_AccountId",
            "FK_PricingErrorCompensationLines_DealingSettlements_TenantId_DealingSettlementId",
            "FK_PricingErrorCompensationLines_PricingErrors_TenantId_PricingErrorId",
            "FK_PricingErrorCompensationLines_Tenants_TenantId",
            "FK_PricingErrorCompensationLines_Transactions_TenantId_TransactionId",
            "FK_PricingErrorCompensationLines_UnitRegisterLines_UnitRegisterLineId",
            "FK_PricingErrorCompensationLines_Users_TenantId_PaidOutsideByUserId",
            "FK_PricingErrorDays_PricingErrors_TenantId_PricingErrorId",
            "FK_PricingErrorDays_Tenants_TenantId",
            "FK_PricingErrorDays_UnitPrices_TenantId_UnitPriceId",
            "FK_PricingErrorDeals_DealingInstructions_TenantId_DealingInstructionId",
            "FK_PricingErrorDeals_FundTaxLines_TenantId_FundTaxLineId",
            "FK_PricingErrorDeals_PricingErrorCompensationLines_TenantId_CompensationLineId",
            "FK_PricingErrorDeals_PricingErrorDays_TenantId_PricingErrorDayId",
            "FK_PricingErrorDeals_PricingErrors_TenantId_PricingErrorId",
            "FK_PricingErrorDeals_Tenants_TenantId",
            "FK_PricingErrors_Currencies_Currency",
            "FK_PricingErrors_ManagedFunds_TenantId_ManagedFundId",
            "FK_PricingErrors_Tenants_TenantId",
            "FK_PricingErrors_Transactions_TenantId_FirmPaymentTransactionId",
            "FK_PricingErrors_Users_TenantId_ApprovedByUserId",
            "FK_PricingErrors_Users_TenantId_EnteredByUserId",
            "FK_PricingErrors_Users_TenantId_ProposedByUserId",
            "FK_PricingErrors_ValuationRuns_TenantId_ValuationRunId",
            "FK_UnitRegisterLines_PricingErrorCompensationLines_TenantId_PricingErrorCompensationLineId"
        }));
    }

    /// <summary>R4: a row that names neither field has the starting values.</summary>
    [Test]
    public async Task ARowOfSettings_StartsAtThirtyHundredths_WithNoMinimum()
    {
        (await RunAsync($"{World()} SELECT COUNT(*) FROM [UnitPricingSettings] WHERE [Id] = @settings AND [PricingErrorThresholdPercent] = 0.30 AND [MinimumCompensationAmount] = 0;"))
            .ShouldBe(1);
        await ShouldViolate(Settings("[PricingErrorThresholdPercent] = 0"), 547, "CK_UnitPricingSettings_PricingErrorThresholdPercent");
        await ShouldViolate(Settings("[PricingErrorThresholdPercent] = 100.01"), 547, "CK_UnitPricingSettings_PricingErrorThresholdPercent");
        await ShouldViolate(Settings("[MinimumCompensationAmount] = -0.01"), 547, "CK_UnitPricingSettings_MinimumCompensationAmount");
    }

    [TestCase("[NoticeText] = NULL")]
    [TestCase(Proposed)]
    [TestCase("[NoticeText] = NULL, " + ProposedNotMaterial)]
    [TestCase(Approved)]
    [TestCase(NotMaterial)]
    [TestCase(Applied)]
    [TestCase(Applied + ", [FirmPaymentStatus] = 1")]
    [TestCase(Applied + ", [FirmPaymentStatus] = 2, [FirmPaymentReceivedAt] = SYSDATETIMEOFFSET(), [FirmPaymentTransactionId] = @a_buy")]
    [TestCase("[CorrectedOn] = '2027-06-08', [PreventionSteps] = N'Checked each morning'")]
    public async Task AnError_ChangesInsideTheChecks(string set) =>
        (await RunAsync($"{World()}{Error()} UPDATE [PricingErrors] SET {set} WHERE [Id] = @error; SELECT @@ROWCOUNT;")).ShouldBe(1);

    [TestCase("[Status] = 5", "CK_PricingErrors_")]
    [TestCase("[LastDay] = '2027-06-07'", "CK_PricingErrors_Days")]
    [TestCase("[FoundOn] = '2027-06-07'", "CK_PricingErrors_FoundOn")]
    [TestCase("[CorrectedOn] = '2027-06-07'", "CK_PricingErrors_CorrectedOn")]
    [TestCase("[MinimumCompensationAmount] = -1", "CK_PricingErrors_MinimumCompensationAmount")]
    [TestCase("[UnitDecimals] = 9", "CK_PricingErrors_UnitDecimals")]
    [TestCase("[FundLoss] = -1", "CK_PricingErrors_FundLoss")]
    [TestCase("[ManagementFeeExcess] = -1", "CK_PricingErrors_ManagementFeeExcess")]
    [TestCase("[FirmPaymentAmount] = -1", "CK_PricingErrors_FirmPaymentAmount")]
    [TestCase("[Status] = 1", "CK_PricingErrors_Proposal")]
    [TestCase("[OutcomeReason] = N'Note'", "CK_PricingErrors_Proposal")]
    [TestCase("[Status] = 1, [ProposedOutcome] = 2, [OutcomeReason] = N'Note', [ProposedByUserId] = @a_adviser, [ProposedAt] = SYSDATETIMEOFFSET()", "CK_PricingErrors_ProposedOutcome")]
    [TestCase("[NoticeText] = NULL, " + Proposed, "CK_PricingErrors_NoticeText")]
    [TestCase(Proposed + ", [ApprovedByUserId] = @a_customer, [ApprovedAt] = SYSDATETIMEOFFSET()", "CK_PricingErrors_Approval")]
    [TestCase("[Status] = 2, " + MaterialOutcome, "CK_PricingErrors_Approval")]
    [TestCase("[Status] = 2, " + MaterialOutcome + ", [ApprovedByUserId] = @a_adviser, [ApprovedAt] = SYSDATETIMEOFFSET()", "CK_PricingErrors_TwoPeople")]
    [TestCase("[Status] = 4, " + MaterialOutcome + ", [ApprovedByUserId] = @a_customer, [ApprovedAt] = SYSDATETIMEOFFSET()", "CK_PricingErrors_Outcome")]
    [TestCase("[Status] = 2, " + NotMaterialOutcome + ", [ApprovedByUserId] = @a_customer, [ApprovedAt] = SYSDATETIMEOFFSET()", "CK_PricingErrors_Outcome")]
    [TestCase("[Status] = 3, " + MaterialOutcome + ", [ApprovedByUserId] = @a_customer, [ApprovedAt] = SYSDATETIMEOFFSET()", "CK_PricingErrors_Applied")]
    [TestCase(Approved + ", [AppliedDay] = '2027-06-21'", "CK_PricingErrors_Applied")]
    [TestCase(Approved + ", [FirmPaymentStatus] = 1", "CK_PricingErrors_FirmPayment")]
    [TestCase(Applied + ", [FirmPaymentAmount] = 0, [FirmPaymentStatus] = 1", "CK_PricingErrors_FirmPayment")]
    [TestCase(Applied + ", [FirmPaymentStatus] = 3", "CK_PricingErrors_FirmPayment")]
    [TestCase(Applied + ", [FirmPaymentStatus] = 2", "CK_PricingErrors_FirmPaymentReceived")]
    [TestCase(Applied + ", [FirmPaymentStatus] = 1, [FirmPaymentTransactionId] = @a_buy", "CK_PricingErrors_FirmPaymentReceived")]
    public Task AnError_ChangedOutsideTheChecks_Violates(string set, string constraint) =>
        ShouldViolate($"{World()}{Error()} UPDATE [PricingErrors] SET {set} WHERE [Id] = @error;", 547, constraint);

    [Test]
    public Task AReferenceOfTheFirm_IsUsedOnceInATenant() =>
        ShouldViolate($"""{World()}{Error()}{Error("second")}""", 2627, "UQ_PricingErrors_TenantId_FirmPaymentReference");

    /// <summary>R10: a unit price is in one error that counts, and a day is named once.</summary>
    [Test]
    public async Task AUnitPrice_IsInOneErrorThatCounts()
    {
        var second = Error("second", "PE-2") + Day("second_day").Replace("@error", "@second", StringComparison.Ordinal);
        (await RunAsync($"""
            {World()}{Error()}{Day()} UPDATE [PricingErrorDays] SET [Live] = 0; {second}
            SELECT COUNT(*) FROM [PricingErrorDays] WHERE [UnitPriceId] = @price;
            """)).ShouldBe(2);
        await ShouldViolate($"{World()}{Error()}{Day()}{second}", 2601, "UX_PricingErrorDays_UnitPriceId_Live");
        await ShouldViolate($"{World()}{Error()}{Day()}{Day("second_day")}", 2627, "UQ_PricingErrorDays_PricingErrorId_PriceDate");
    }

    [TestCase("[PublishedPrice] = 0", "CK_PricingErrorDays_PublishedPrice")]
    [TestCase("[Basis] = 0", "CK_PricingErrorDays_Basis")]
    [TestCase("[Basis] = 3", "CK_PricingErrorDays_Basis")]
    [TestCase("[UnitsOnIssue] = 0", "CK_PricingErrorDays_UnitsOnIssue")]
    [TestCase("[PriceDecimals] = 9", "CK_PricingErrorDays_PriceDecimals")]
    [TestCase("[CorrectNetAssetValue] = 0", "CK_PricingErrorDays_CorrectNetAssetValue")]
    [TestCase("[CorrectPrice] = 0", "CK_PricingErrorDays_CorrectPrice")]
    [TestCase("[CorrectPrice] = 1.1059", "CK_PricingErrorDays_CorrectPrice")]
    [TestCase("[ThresholdPercent] = 0", "CK_PricingErrorDays_ThresholdPercent")]
    [TestCase("[ManagementFeeExcess] = -1", "CK_PricingErrorDays_ManagementFeeExcess")]
    public Task ADay_ChangedOutsideTheChecks_Violates(string set, string constraint) =>
        ShouldViolate($"{World()}{Error()}{Day()} UPDATE [PricingErrorDays] SET {set} WHERE [Id] = @day;", 547, constraint);

    /// <summary>R14, R17: a deal is once in an error, and an Account has one line.</summary>
    [Test]
    public async Task ADeal_AndAnAccount_AreOnceInAnError()
    {
        (await RunAsync($"{Worked()}{Deal()} SELECT COUNT(*) FROM [PricingErrorDeals] WHERE [CompensationLineId] = @line;")).ShouldBe(1);
        await ShouldViolate($"{Worked()}{Deal()}{Deal()}", 2601, "UX_PricingErrorDeals_PricingErrorId_DealingInstructionId");
        await ShouldViolate($"""{Worked()}{Line("second")}""", 2627, "UQ_PricingErrorCompensationLines_PricingErrorId_AccountId");
    }

    [TestCase("[Units] = 0")]
    [TestCase("[BelowMinimum] = 1")]
    [TestCase("[Position] = 1, [Loss] = -27, [Units] = NULL, [Amount] = NULL")]
    [TestCase("[Position] = 2, [Loss] = 0, [Units] = NULL, [Amount] = NULL")]
    [TestCase("[Remedy] = 0, [AppliedAt] = SYSDATETIMEOFFSET(), [TransactionId] = @a_buy, [UnitRegisterLineId] = @register")]
    [TestCase("[Remedy] = 1, [AppliedAt] = SYSDATETIMEOFFSET(), [TransactionId] = @a_buy")]
    [TestCase("[Remedy] = 1, [AppliedAt] = SYSDATETIMEOFFSET(), [TransactionId] = @a_buy, [DealingSettlementId] = @settlement")]
    [TestCase("[Remedy] = 2, [AppliedAt] = SYSDATETIMEOFFSET()")]
    [TestCase("[Remedy] = 2, [AppliedAt] = SYSDATETIMEOFFSET(), " + PaidOutside)]
    public async Task ALine_ChangesInsideTheChecks(string set) =>
        (await RunAsync($"{Registered()} UPDATE [PricingErrorCompensationLines] SET {set} WHERE [Id] = @line; SELECT @@ROWCOUNT;")).ShouldBe(1);

    [TestCase("[Position] = 3", "CK_PricingErrorCompensationLines_")]
    [TestCase("[Loss] = 0", "CK_PricingErrorCompensationLines_Loss")]
    [TestCase("[Loss] = -1", "CK_PricingErrorCompensationLines_Loss")]
    [TestCase("[Position] = 1, [Units] = NULL, [Amount] = NULL", "CK_PricingErrorCompensationLines_Loss")]
    [TestCase("[Units] = NULL", "CK_PricingErrorCompensationLines_Owed")]
    [TestCase("[Position] = 1, [Loss] = -27", "CK_PricingErrorCompensationLines_Owed")]
    [TestCase("[Units] = -1", "CK_PricingErrorCompensationLines_Units")]
    [TestCase("[Position] = 1, [Loss] = -27, [Units] = NULL, [Amount] = NULL, [BelowMinimum] = 1", "CK_PricingErrorCompensationLines_BelowMinimum")]
    [TestCase("[Remedy] = 3, [AppliedAt] = SYSDATETIMEOFFSET()", "CK_PricingErrorCompensationLines_Remedy")]
    [TestCase("[BelowMinimum] = 1, [Remedy] = 2, [AppliedAt] = SYSDATETIMEOFFSET()", "CK_PricingErrorCompensationLines_Remedy")]
    [TestCase("[Remedy] = 1, [AppliedAt] = SYSDATETIMEOFFSET()", "CK_PricingErrorCompensationLines_Transaction")]
    [TestCase("[TransactionId] = @a_buy", "CK_PricingErrorCompensationLines_Transaction")]
    [TestCase("[Remedy] = 0, [AppliedAt] = SYSDATETIMEOFFSET(), [TransactionId] = @a_buy", "CK_PricingErrorCompensationLines_UnitRegisterLine")]
    [TestCase("[Remedy] = 1, [AppliedAt] = SYSDATETIMEOFFSET(), [TransactionId] = @a_buy, [UnitRegisterLineId] = @register", "CK_PricingErrorCompensationLines_UnitRegisterLine")]
    [TestCase("[Remedy] = 2, [AppliedAt] = SYSDATETIMEOFFSET(), [DealingSettlementId] = @settlement", "CK_PricingErrorCompensationLines_DealingSettlement")]
    [TestCase("[Remedy] = 2", "CK_PricingErrorCompensationLines_AppliedAt")]
    [TestCase("[AppliedAt] = SYSDATETIMEOFFSET()", "CK_PricingErrorCompensationLines_AppliedAt")]
    [TestCase("[Remedy] = 2, [AppliedAt] = SYSDATETIMEOFFSET(), [PaidOutsideOn] = '2027-06-25'", "CK_PricingErrorCompensationLines_PaidOutside")]
    [TestCase("[Remedy] = 1, [AppliedAt] = SYSDATETIMEOFFSET(), [TransactionId] = @a_buy, " + PaidOutside, "CK_PricingErrorCompensationLines_PaidOutside")]
    public Task ALine_ChangedOutsideTheChecks_Violates(string set, string constraint) =>
        ShouldViolate($"{Registered()} UPDATE [PricingErrorCompensationLines] SET {set} WHERE [Id] = @line;", 547, constraint);

    /// <summary>R27: a line with the third reason issues units, names its compensation line and no instruction, once.</summary>
    [Test]
    public async Task ARegisterLine_NamesItsCompensation()
    {
        (await RunAsync($"{Registered()} SELECT COUNT(*) FROM [UnitRegisterLines] WHERE [PricingErrorCompensationLineId] = @line;")).ShouldBe(1);
        await ShouldViolate($"""{Worked()}{RegisterLine("1, 2, NULL, @line")}""", 547, "CK_UnitRegisterLines_Instruction");
        await ShouldViolate($"""{Worked()}{RegisterLine("0, 2, NULL, NULL")}""", 547, "CK_UnitRegisterLines_Instruction");
        await ShouldViolate($"""{Worked()}{RegisterLine("0, 2, @instruction, @line")}""", 547, "CK_UnitRegisterLines_Instruction");
        await ShouldViolate($"""{Worked()}{RegisterLine("0, 0, @instruction, @line")}""", 547, "CK_UnitRegisterLines_Instruction");
        await ShouldViolate($"""{Worked()}{RegisterLine("0, 3, NULL, @line")}""", 547, "CK_UnitRegisterLines_");
        await ShouldViolate(
            $"{Registered()}{RegisterLine(OfCompensation, "second_register")}", 2601, "UX_UnitRegisterLines_PricingErrorCompensationLineId");
    }

    [Test]
    public async Task ATransaction_TakesTheNewTypeAndSources()
    {
        foreach (var (type, source) in new[] { (21, 16), (19, 16), (0, 17) })
        {
            (await RunAsync($"{World()}{Transaction(type, source)} SELECT COUNT(*) FROM [Transactions] WHERE [Id] = @compensation;")).ShouldBe(1);
        }

        await ShouldViolate($"{World()}{Transaction(22, 16)}", 547, "CK_Transactions_Type");
        await ShouldViolate($"{World()}{Transaction(21, 20)}", 547, "CK_Transactions_Source");
        await ShouldViolate($"""{World()}{Transaction(21, 16, "NULL")}""", 547, "CK_Transactions_SourcePublicId");
        await ShouldViolate($"""{World()}{Transaction(0, 17, "NULL")}""", 547, "CK_Transactions_SourcePublicId");
    }

    /// <summary>R32: a third direction, which waits for the cash of the fund as a settlement of redemptions does.</summary>
    [Test]
    public async Task ASettlement_HasAThirdDirection_AndMayAwaitCash()
    {
        const string cash = " UPDATE [DealingSettlements] SET [Status] = 0, [Failure] = NULL, [ClientMoneyAccountId] = @fund_bank, [FundBankAccountId] = @fund_bank";
        (await RunAsync($"{World()}{Settlement()}{cash}; SELECT @@ROWCOUNT;")).ShouldBe(1);
        await ShouldViolate($"{World()}{Settlement()}{cash}, [Direction] = 0;", 547, "CK_DealingSettlements_AwaitingCash");
        await ShouldViolate($"{World()}{Settlement(3)}", 547, "CK_DealingSettlements_Direction");
    }

    /// <summary>R34: what the firm owes names the error, and what the fund owes names the settlement; both are on the account of
    /// the fund.</summary>
    [Test]
    public async Task ALineOfAFundValuation_CountsWhatIsOwedForAnError()
    {
        (await RunAsync($"""
            {World()}{Error()}{Settlement()}{ValuationLine("6, @a_brokerage, NULL, @error")}{ValuationLine("7, @a_brokerage, @settlement, NULL")}
            SELECT COUNT(*) FROM [FundValuationLines] WHERE [FundValuationId] = @valuation;
            """)).ShouldBe(2);
        await ShouldViolate($"""{World()}{Error()}{ValuationLine("8, @a_brokerage, NULL, @error")}""", 547, "CK_FundValuationLines_");
        await ShouldViolate($"""{World()}{ValuationLine("6, @a_brokerage, NULL, NULL")}""", 547, "CK_FundValuationLines_Source");
        await ShouldViolate($"""{World()}{Error()}{Settlement()}{ValuationLine("6, @a_brokerage, @settlement, @error")}""", 547, "CK_FundValuationLines_Source");
        await ShouldViolate($"""{World()}{Error()}{ValuationLine("7, @a_brokerage, NULL, @error")}""", 547, "CK_FundValuationLines_Source");
        await ShouldViolate($"""{World()}{Error()}{Settlement()}{ValuationLine("3, @a_brokerage, @settlement, @error")}""", 547, "CK_FundValuationLines_Source");
        await ShouldViolate($"""{World()}{Error()}{ValuationLine("6, NULL, NULL, @error")}""", 547, "CK_FundValuationLines_Account");
        await ShouldViolate(
            $"""{World()}{Error()}{ValuationLine("6, @a_brokerage, NULL, @error")}{ValuationLine("6, @a_brokerage, NULL, @error")}""", 2601,
            "UX_FundValuationLines_FundValuationId_PricingErrorId");
    }

    /// <summary>R33: a line of the firm's payment is matched to the error alone. Status, method, matched at, account, Transaction and
    /// error.</summary>
    [TestCase("1, 11, SYSDATETIMEOFFSET(), NULL, NULL, @error", null)]
    [TestCase("1, 0, SYSDATETIMEOFFSET(), @a_brokerage, @a_buy, NULL", null)]
    [TestCase("1, 13, SYSDATETIMEOFFSET(), NULL, NULL, @error", "CK_BankStatementLines_Match")]
    [TestCase("1, 11, SYSDATETIMEOFFSET(), NULL, NULL, NULL", "CK_BankStatementLines_Match")]
    [TestCase("1, 11, SYSDATETIMEOFFSET(), @a_brokerage, @a_buy, NULL", "CK_BankStatementLines_Match")]
    [TestCase("1, 0, SYSDATETIMEOFFSET(), @a_brokerage, @a_buy, @error", "CK_BankStatementLines_Match")]
    [TestCase("1, 11, SYSDATETIMEOFFSET(), @a_brokerage, @a_buy, @error", "CK_BankStatementLines_Match")]
    [TestCase("0, NULL, NULL, NULL, NULL, @error", "CK_BankStatementLines_Match")]
    public async Task AStatementLine_IsMatchedToAnError(string values, string? constraint)
    {
        var statement = $"{World()}{Error()}{StatementLine(values)} SELECT COUNT(*) FROM [BankStatementLines] WHERE [ClientMoneyAccountId] = @fund_bank;";
        if (constraint is null)
        {
            (await RunAsync(statement)).ShouldBe(1);
            return;
        }

        await ShouldViolate(statement, 547, constraint);
    }

    [Test]
    public async Task ARun_CountsTheErrorsItApplied_FromZero()
    {
        (await RunAsync($"{World()} SELECT [PricingErrorsApplied] FROM [ValuationRuns] WHERE [Id] = @run;")).ShouldBe(0);
        await ShouldViolate(
            $"{World()} UPDATE [ValuationRuns] SET [PricingErrorsApplied] = -1 WHERE [Id] = @run;", 547, "CK_ValuationRuns_PricingErrorsApplied");
    }

    [Test]
    public async Task EfRead_KeepsAnErrorWithItsParts_AndWhatNamesIt()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("FundPricingErrorsEf");
        await db.ApplyAllAsync();
        var row = (await db.ReadAsync($"""
            {Registered()}{Deal()}{Transaction(21, 16)}
            UPDATE [PricingErrors] SET {Applied}, [FirmPaymentStatus] = 1, [CorrectedOn] = '2027-06-11', [PreventionSteps] = N'Checked', [LastModified] = SYSDATETIMEOFFSET();
            UPDATE [PricingErrorCompensationLines] SET [Remedy] = 0, [AppliedAt] = SYSDATETIMEOFFSET(), [TransactionId] = @a_buy, [UnitRegisterLineId] = @register;
            UPDATE [UnitPricingSettings] SET [PricingErrorThresholdPercent] = 0.25, [MinimumCompensationAmount] = 5, [LastModified] = SYSDATETIMEOFFSET();
            {ValuationLine("6, @a_brokerage, NULL, @error")}{StatementLine("1, 11, SYSDATETIMEOFFSET(), NULL, NULL, @error")}
            UPDATE [BankStatementLines] SET [LastModified] = SYSDATETIMEOFFSET();
            UPDATE [DealingSettlements] SET [LastModified] = SYSDATETIMEOFFSET();
            UPDATE [ValuationRuns] SET [PricingErrorsApplied] = 1, [LastModified] = SYSDATETIMEOFFSET();
            SELECT @fund, @error, @day, @line, @price, @instruction, @run, @a_adviser, @a_customer, @a_brokerage, @register;
            """)).Single();
        var id = row.Select(Convert.ToInt32).ToArray();
        var (first, last) = (new DateOnly(2027, 6, 8), new DateOnly(2027, 6, 9));

        await using var context = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(db.ConnectionString).Options);
        var error = await context.Set<PricingError>().IgnoreQueryFilters().AsNoTracking()
            .Include(item => item.Days).Include(item => item.Deals).Include(item => item.Lines).SingleAsync();
        (error.Id, error.ManagedFundId, error.Status, error.Cause, error.NoticeText, error.Currency).ShouldBe((id[1], id[0], PricingErrorStatus.Applied, "Cause", "Text", "NZD"));
        (error.FoundOn, error.FirstDay, error.LastDay, error.ReachesThreshold).ShouldBe((new DateOnly(2027, 6, 21), first, last, true));
        (error.MinimumCompensationAmount, error.UnitDecimals, error.FundLoss, error.ManagementFeeExcess, error.FirmPaymentAmount).ShouldBe((5m, 4, 239m, 0.29589042m, 239.30m));
        (error.ProposedOutcome, error.OutcomeReason, error.EnteredByUserId, error.ProposedByUserId, error.ApprovedByUserId)
            .ShouldBe((PricingErrorOutcome.Material, "Note", id[7], id[7], id[8]));
        (error.AppliedDay, error.ValuationRunId, error.FirmPaymentReference, error.FirmPaymentStatus, error.FirmPaymentTransactionId)
            .ShouldBe((new DateOnly(2027, 6, 21), id[6], "PE-1", FirmPaymentStatus.AwaitingReceipt, null));
        (error.CorrectedOn, error.PreventionSteps).ShouldBe((new DateOnly(2027, 6, 11), "Checked"));

        var day = error.Days.Single();
        (day.Id, day.UnitPriceId, day.Date, day.PublishedPrice, day.Basis, day.PricedNetAssetValue, day.UnitsOnIssue, day.PriceDecimals)
            .ShouldBe((id[2], id[4], first, 1.1059m, UnitPriceBasis.NetAssetValue, 1_107_560m, 1_001_508.1781m, 4));
        (day.CorrectNetAssetValue, day.CorrectPrice, day.ErrorPercent, day.ThresholdPercent, day.ReachesThreshold, day.ManagementFeeExcess, day.Live)
            .ShouldBe((1_102_160m, 1.1005m, 0.49m, 0.30m, true, 0.14794521m, true));

        var deal = error.Deals.Single();
        (deal.PricingErrorDayId, deal.DealingInstructionId, deal.CompensationLineId, deal.HeldBefore, deal.Units, deal.Amount).ShouldBe((id[2], id[5], id[3], 0m, 18_084.8177m, 20_000m));
        (deal.CorrectUnits, deal.CorrectAmount, deal.UnitsShort, deal.CashShort, deal.LossUnits, deal.Loss).ShouldBe((18_173.5574m, 20_000m, 88.7397m, 0m, 88.7397m, 97.66m));

        var line = error.Lines.Single();
        (line.Id, line.AccountId, line.Position, line.LossUnits, line.Loss, line.Units, line.Amount, line.BelowMinimum)
            .ShouldBe((id[3], id[9], CompensationPosition.Disadvantaged, 88.7397m, 97.66m, 88.7397m, 97.66m, false));
        (line.Remedy, line.UnitRegisterLineId, line.DealingSettlementId, line.PaidOutsideOn).ShouldBe((CompensationRemedy.Units, (long)id[10], null, null));

        (await context.Set<UnitPricingSettings>().IgnoreQueryFilters()
            .Select(item => new { Threshold = EF.Property<decimal>(item, "PricingErrorThresholdPercent"), Minimum = EF.Property<decimal>(item, "MinimumCompensationAmount") })
            .SingleAsync()).ShouldBe(new { Threshold = 0.25m, Minimum = 5m });
        (await context.Set<UnitRegisterLine>().IgnoreQueryFilters().Select(item => EF.Property<int?>(item, "PricingErrorCompensationLineId")).SingleAsync()).ShouldBe(id[3]);
        (await context.Set<FundValuationLine>().IgnoreQueryFilters().Select(item => EF.Property<int?>(item, "PricingErrorId")).SingleAsync()).ShouldBe(id[1]);
        (await context.Set<BankStatementLine>().IgnoreQueryFilters().Select(item => EF.Property<int?>(item, "PricingErrorId")).SingleAsync()).ShouldBe(id[1]);
        (await context.Set<ValuationRun>().IgnoreQueryFilters().Select(item => EF.Property<int>(item, "PricingErrorsApplied")).SingleAsync()).ShouldBe(1);
        (await context.Transactions.IgnoreQueryFilters().Where(item => (int)item.Type == 21).Select(item => (int)item.SourceKind).SingleAsync()).ShouldBe(16);
        (await context.Set<DealingSettlement>().IgnoreQueryFilters().Select(item => (int)item.Direction).SingleAsync()).ShouldBe(2);
    }

    /// <summary>R37, R39: one report made by an event only, and one that a person asks for; granted to nobody.</summary>
    [Test]
    public async Task TheCatalog_HasTheNoticeAndTheReport()
    {
        var rows = await ScratchSchemaDatabase.ReadAsync(SchemaDatabaseSetup.ConnectionString, """
            SELECT [Code], [PublicId], [Name], [Scope], [AllowedTriggers], [IsActive] FROM [Reports] WHERE [Code] LIKE N'%pricing-error%' ORDER BY [Code]
            """);

        rows.Select(row => ((string)row[0], (Guid)row[1], (string)row[2], (string)row[3], (string)row[4], (bool)row[5])).ShouldBe(
        [
            ("customer-pricing-error-notice", Guid.Parse("70938645-6afd-4381-b5cb-5844f6a2d5b5"), "Pricing Error Notice", "Customer", """["event"]""", true),
            ("pricing-error-report", Guid.Parse("259619e7-bf90-40ae-be83-931f0a9a27fb"), "Pricing Error Report", "Tenant", """["manual"]""", true)
        ]);
    }

    /// <summary>§6: a row of settings and a run that the script meets get the defaults, and the script is applied once.</summary>
    [Test]
    public async Task ARowOfSettingsTheScriptMet_GetsTheStartingValues()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
        await using var db = await ScratchSchemaDatabase.CreateAsync("FundPricingErrors");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync(World());

        await db.ApplyAllAsync();
        await db.ApplyAllAsync();

        (await db.ReadAsync("SELECT [PricingErrorThresholdPercent], [MinimumCompensationAmount] FROM [UnitPricingSettings];"))
            .Select(row => ((decimal)row[0], (decimal)row[1])).ShouldBe([(0.30m, 0m)]);
        (await db.ReadAsync("SELECT [PricingErrorsApplied] FROM [ValuationRuns];"))[0][0].ShouldBe(0);
        (await db.ReadAsync("SELECT COUNT(*) FROM [Reports] WHERE [Code] LIKE N'%pricing-error%'"))[0][0].ShouldBe(2);
        (await db.ReadAsync("SELECT (SELECT COUNT(*) FROM [PricingErrors]) + (SELECT COUNT(*) FROM [TenantReports])"))[0][0].ShouldBe(0);
    }

    private const string MaterialOutcome =
        "[ProposedOutcome] = 0, [OutcomeReason] = N'Note', [ProposedByUserId] = @a_adviser, [ProposedAt] = SYSDATETIMEOFFSET()";

    private const string NotMaterialOutcome =
        "[ProposedOutcome] = 1, [OutcomeReason] = N'Note', [ProposedByUserId] = @a_adviser, [ProposedAt] = SYSDATETIMEOFFSET()";

    private const string ByAnother = "[ApprovedByUserId] = @a_customer, [ApprovedAt] = SYSDATETIMEOFFSET()";

    private const string Proposed = "[Status] = 1, " + MaterialOutcome;
    private const string ProposedNotMaterial = "[Status] = 1, " + NotMaterialOutcome;
    private const string Approved = "[Status] = 2, " + MaterialOutcome + ", " + ByAnother;
    private const string NotMaterial = "[Status] = 4, " + NotMaterialOutcome + ", " + ByAnother;

    private const string Applied =
        "[Status] = 3, " + MaterialOutcome + ", " + ByAnother + ", [AppliedDay] = '2027-06-21', [AppliedAt] = SYSDATETIMEOFFSET(), [ValuationRunId] = @run";

    private const string PaidOutside =
        "[PaidOutsideOn] = '2027-06-25', [PaidOutsideNote] = N'Paid', [PaidOutsideByUserId] = @a_adviser, [PaidOutsideAt] = SYSDATETIMEOFFSET()";

    /// <summary>Kind, reason, instruction and compensation line.</summary>
    private const string OfCompensation = "0, 2, NULL, @line";

    /// <summary>A tenant with a fund (<c>@fund</c>), its settings (<c>@settings</c>), a run (<c>@run</c>), a fund valuation
    /// (<c>@valuation</c>), a published unit price (<c>@price</c>) and a fund bank account (<c>@fund_bank</c>), as the schema was
    /// before the script too.</summary>
    private static string World() => $"""
        {ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12])}
        INSERT INTO [ManagedFunds] ([PublicId], [TenantId], [Name], [BaseCurrency], [StartDate], [Status], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, N'Fund', 'NZD', '2027-02-01', 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @fund int = SCOPE_IDENTITY();
        INSERT INTO [UnitPricingSettings]
            ([PublicId], [TenantId], [ManagedFundId], [PricingWeekdays], [PriceDecimals], [UnitDecimals], [PriceMoveLimitPercent], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, 31, 4, 4, 5, SYSDATETIMEOFFSET(), N'test');
        DECLARE @settings int = SCOPE_IDENTITY();
        INSERT INTO [ValuationRuns]
            ([PublicId], [TenantId], [ThroughDate], [Trigger], [RanByUserId], [StartedAt], [AccountsProcessed], [AccountsFailed],
             [DaysValued], [DaysIncomplete], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, '2027-06-08', 0, NULL, SYSDATETIMEOFFSET(), 0, 0, 0, 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @run int = SCOPE_IDENTITY();
        INSERT INTO [FundValuations]
            ([TenantId], [ManagedFundId], [ValuationDate], [BaseCurrency], [Assets], [Liabilities], [NetAssetValue], [Complete], [IncompleteLines],
             [ValuationRunId], [ValuedAt])
        VALUES (@a_tenant, @fund, '2027-06-08', 'NZD', 1107560, 0, 1107560, 1, 0, @run, SYSDATETIMEOFFSET());
        DECLARE @valuation bigint = SCOPE_IDENTITY();
        INSERT INTO [UnitPrices]
            ([PublicId], [TenantId], [ManagedFundId], [PriceDate], [Status], [Basis], [FundValuationId], [UnitPricingSettingsId], [PriceDecimals],
             [UnitsOnIssue], [NetAssetValue], [WorkedOutPrice], [HoldReasons], [Price], [PublishedAt], [ValuationRunId], [WorkedOutAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, '2027-06-08', 1, 1, @valuation, @settings, 4,
                1001508.1781, 1107560, 1.1059, 0, 1.1059, SYSDATETIMEOFFSET(), @run, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @price int = SCOPE_IDENTITY();
        INSERT INTO [ClientMoneyAccounts]
            ([PublicId], [TenantId], [ManagedFundId], [Currency], [BankName], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy], [BankConnection])
        VALUES (NEWID(), @a_tenant, @fund, 'NZD', N'Simulator Bank', N'Fund', LEFT(CONVERT(nvarchar(36), NEWID()), 30), 1, SYSDATETIMEOFFSET(), N'test', N'simulator');
        DECLARE @fund_bank int = SCOPE_IDENTITY();

        """;

    /// <summary><see cref="World"/> with a draft (<c>@error</c>), its day (<c>@day</c>), an instruction (<c>@instruction</c>) and the
    /// line of its account (<c>@line</c>).</summary>
    private static string Worked() => $"""
        {World()}{Error()}{Day()}{Line()}
        INSERT INTO [DealingInstructions]
            ([PublicId], [TenantId], [ManagedFundId], [AccountId], [Kind], [RequestedAmount], [PricingDay], [FirstPricingDay],
             [CutOffAt], [Status], [EnteredByUserId], [EnteredAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, @a_brokerage, 0, 20000, '2027-06-08', '2027-06-08', '2027-06-09T02:00:00Z', 0, @a_adviser,
                SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @instruction int = SCOPE_IDENTITY();

        """;

    /// <summary><see cref="Worked"/> with the register line of the compensation (<c>@register</c>) and a settlement
    /// (<c>@settlement</c>).</summary>
    private static string Registered() => $"{Worked()}{RegisterLine(OfCompensation)}{Settlement()}";

    private static string Settings(string set) => $"{World()} UPDATE [UnitPricingSettings] SET {set} WHERE [Id] = @settings;";

    private static string Error(string variable = "error", string reference = "PE-1") => $"""

        INSERT INTO [PricingErrors]
            ([PublicId], [TenantId], [ManagedFundId], [Status], [Cause], [NoticeText], [FoundOn], [FirstDay], [LastDay], [ReachesThreshold], [Currency],
             [MinimumCompensationAmount], [UnitDecimals], [FundLoss], [ManagementFeeExcess], [FirmPaymentAmount], [EnteredByUserId], [EnteredAt],
             [FirmPaymentReference], [FirmPaymentStatus], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, 0, N'Cause', N'Text', '2027-06-21', '2027-06-08', '2027-06-09', 1, 'NZD',
                5, 4, 239, 0.29589042, 239.30, @a_adviser, SYSDATETIMEOFFSET(), '{reference}', 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @{variable} int = SCOPE_IDENTITY();

        """;

    private static string Day(string variable = "day") => $"""

        INSERT INTO [PricingErrorDays]
            ([TenantId], [PricingErrorId], [UnitPriceId], [PriceDate], [PublishedPrice], [Basis], [PricedNetAssetValue], [UnitsOnIssue], [PriceDecimals],
             [CorrectNetAssetValue], [CorrectPrice], [ErrorPercent], [ThresholdPercent], [ReachesThreshold], [ManagementFeeExcess], [Live])
        VALUES (@a_tenant, @error, @price, '2027-06-08', 1.1059, 1, 1107560, 1001508.1781, 4, 1102160, 1.1005, 0.49, 0.30, 1, 0.14794521, 1);
        DECLARE @{variable} int = SCOPE_IDENTITY();

        """;

    private static string Line(string variable = "line") => $"""

        INSERT INTO [PricingErrorCompensationLines]
            ([PublicId], [TenantId], [PricingErrorId], [AccountId], [Position], [LossUnits], [Loss], [Units], [Amount], [BelowMinimum])
        VALUES (NEWID(), @a_tenant, @error, @a_brokerage, 0, 88.7397, 97.66, 88.7397, 97.66, 0);
        DECLARE @{variable} int = SCOPE_IDENTITY();

        """;

    private static string Deal() => """

        INSERT INTO [PricingErrorDeals]
            ([TenantId], [PricingErrorId], [PricingErrorDayId], [DealingInstructionId], [CompensationLineId], [HeldBefore], [Units], [Amount],
             [CorrectUnits], [CorrectAmount], [UnitsShort], [CashShort], [LossUnits], [Loss])
        VALUES (@a_tenant, @error, @day, @instruction, @line, 0, 18084.8177, 20000, 18173.5574, 20000, 88.7397, 0, 88.7397, 97.66);

        """;

    /// <summary>The kind, the reason, the instruction and the compensation line of a register line.</summary>
    private static string RegisterLine(string values, string variable = "register") => $"""

        INSERT INTO [UnitRegisterLines]
            ([PublicId], [TenantId], [ManagedFundId], [AccountId], [EffectiveDate], [Units], [RecordedAt], [TransactionId], [Kind], [Reason],
             [DealingInstructionId], [PricingErrorCompensationLineId])
        VALUES (NEWID(), @a_tenant, @fund, @a_brokerage, '2027-06-21', 88.7397, SYSDATETIMEOFFSET(), @a_buy, {values});
        DECLARE @{variable} bigint = SCOPE_IDENTITY();

        """;

    /// <summary>A settlement that failed for want of a bank account, so that it may name none.</summary>
    private static string Settlement(int direction = 2) => $"""

        INSERT INTO [DealingSettlements]
            ([PublicId], [TenantId], [ManagedFundId], [PricingDay], [Direction], [Currency], [Amount], [Reference], [Status], [Failure], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, '2027-06-21', {direction}, 'NZD', 14.65, 'DS-1', 3, 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @settlement int = SCOPE_IDENTITY();

        """;

    private static string Transaction(int type, int sourceKind, string source = "NEWID()") => $"""

        INSERT INTO [Transactions] ([PublicId], [TenantId], [Type], [SourceKind], [SourcePublicId], [BookedAt], [Created], [CreatedBy], [LastModified])
        VALUES (NEWID(), @a_tenant, {type}, {sourceKind}, {source}, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test', SYSDATETIMEOFFSET());
        DECLARE @compensation int = SCOPE_IDENTITY();

        """;

    /// <summary>The kind, the account, the settlement and the error of a line of a fund valuation.</summary>
    private static string ValuationLine(string values) => $"""

        INSERT INTO [FundValuationLines]
            ([TenantId], [FundValuationId], [Currency], [Amount], [Status], [Value], [Kind], [AccountId], [DealingSettlementId], [PricingErrorId])
        VALUES (@a_tenant, @valuation, 'NZD', 10, 0, 10, {values});

        """;

    private static string StatementLine(string values) => $"""

        INSERT INTO [BankStatementLines]
            ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [OutsideId], [ValueDate], [Direction], [Amount], [Currency], [ReceivedAt],
             [Created], [CreatedBy], [Status], [MatchMethod], [MatchedAt], [MatchedAccountId], [MatchedTransactionId], [PricingErrorId])
        VALUES (NEWID(), @a_tenant, @fund_bank, N'simulator', CONVERT(nvarchar(100), NEWID()), '2027-06-24', 0, 239.30, 'NZD', SYSDATETIMEOFFSET(),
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
