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

/// <summary>Fund dealing §6: the dealing instructions and the dealing settlements, the source of a register line, the unit
/// dealing detail, and what the payments, the statement lines, the fund valuations and the reconciliations name (script
/// 0107).</summary>
[Parallelizable]
public class FundDealingSchemaTests
{
    private const string Script = "0107_fund_dealing.sql";

    [Test]
    public void SchemaDirectory_Includes0107Script()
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
            WHERE (OBJECT_NAME([parent_object_id]) IN (N'DealingInstructions', N'DealingSettlements', N'TransactionUnitDealingDetails')
                   OR [name] LIKE N'%Dealing%' OR [name] = N'FK_UnitRegisterLines_Transactions_TenantId_TransactionId')
              AND [delete_referential_action] = 0 AND [update_referential_action] = 0;
            """)).ShouldBe(string.Join(',', new[]
        {
            "FK_BankStatementLines_DealingSettlements_TenantId_DealingSettlementId",
            "FK_DealingInstructions_Accounts_TenantId_AccountId",
            "FK_DealingInstructions_DealingSettlements_TenantId_DealingSettlementId",
            "FK_DealingInstructions_ManagedFunds_TenantId_ManagedFundId",
            "FK_DealingInstructions_Tenants_TenantId",
            "FK_DealingInstructions_Transactions_TenantId_TransactionId",
            "FK_DealingInstructions_UnitRegisterLines_UnitRegisterLineId",
            "FK_DealingInstructions_Users_TenantId_CancelledByUserId",
            "FK_DealingInstructions_Users_TenantId_EnteredByUserId",
            "FK_DealingSettlements_ClientMoneyAccounts_TenantId_ClientMoneyAccountId",
            "FK_DealingSettlements_ClientMoneyAccounts_TenantId_FundBankAccountId",
            "FK_DealingSettlements_Currencies_Currency",
            "FK_DealingSettlements_ManagedFunds_TenantId_ManagedFundId",
            "FK_DealingSettlements_Tenants_TenantId",
            "FK_FundValuationLines_DealingSettlements_TenantId_DealingSettlementId",
            "FK_OutgoingPayments_DealingSettlements_TenantId_DealingSettlementId",
            "FK_PricingErrorCompensationLines_DealingSettlements_TenantId_DealingSettlementId",
            "FK_PricingErrorDeals_DealingInstructions_TenantId_DealingInstructionId",
            "FK_TransactionUnitDealingDetails_ManagedFunds_TenantId_ManagedFundId",
            "FK_TransactionUnitDealingDetails_Tenants_TenantId",
            "FK_TransactionUnitDealingDetails_Transactions_TenantId_TransactionId",
            "FK_UnitRegisterLines_DealingInstructions_TenantId_DealingInstructionId",
            "FK_UnitRegisterLines_Transactions_TenantId_TransactionId"
        }));
    }

    /// <summary>R4: a row that says nothing about dealing has the starting cut-off and no minimum.</summary>
    [Test]
    public async Task Settings_HaveACutOffAndTwoMinimums()
    {
        (await RunAsync($"""
            {World()}
            SELECT CONCAT(CONVERT(nvarchar(8), [CutOffTime]), N' ', [MinimumApplicationAmount], N' ', [MinimumHoldingUnits])
            FROM [UnitPricingSettings] WHERE [ManagedFundId] = @fund;
            """)).ShouldBe("02:00:00 0.0000 0.00000000");
        await ShouldViolate(
            $"{World()} UPDATE [UnitPricingSettings] SET [MinimumApplicationAmount] = -1 WHERE [ManagedFundId] = @fund;", 547,
            "CK_UnitPricingSettings_MinimumApplicationAmount");
        await ShouldViolate(
            $"{World()} UPDATE [UnitPricingSettings] SET [MinimumHoldingUnits] = -1 WHERE [ManagedFundId] = @fund;", 547,
            "CK_UnitPricingSettings_MinimumHoldingUnits");
    }

    /// <summary>R13: dealt through a day that is priced, and no later.</summary>
    [Test]
    public async Task AFund_IsDealtThroughADayThatIsPriced()
    {
        const string priced = "UPDATE [ManagedFunds] SET [LaunchPrice] = 1, [PricedThrough] = '2027-02-03' WHERE [Id] = @fund;";
        foreach (var day in new[] { "NULL", "'2027-02-02'", "'2027-02-03'" })
        {
            (await RunAsync($"{World()}{priced} UPDATE [ManagedFunds] SET [DealtThrough] = {day} WHERE [Id] = @fund; SELECT @@ROWCOUNT;"))
                .ShouldBe(1);
        }

        await ShouldViolate(
            $"{World()}{priced} UPDATE [ManagedFunds] SET [DealtThrough] = '2027-02-04' WHERE [Id] = @fund;", 547, "CK_ManagedFunds_DealtThrough");
        await ShouldViolate(
            $"{World()} UPDATE [ManagedFunds] SET [DealtThrough] = '2027-02-03' WHERE [Id] = @fund;", 547, "CK_ManagedFunds_DealtThrough");
    }

    [Test]
    public async Task ARun_CountsTheInstructions_FromZero()
    {
        (await RunAsync($"{World()} SELECT CONCAT([InstructionsDealt], [InstructionsRejected]) FROM [ValuationRuns] WHERE [Id] = @run;"))
            .ShouldBe("00");
        foreach (var column in new[] { "InstructionsDealt", "InstructionsRejected" })
        {
            await ShouldViolate($"{World()} UPDATE [ValuationRuns] SET [{column}] = -1 WHERE [Id] = @run;", 547, "CK_ValuationRuns_DealingCounts");
        }
    }

    [TestCase(Application)]
    [TestCase(RedemptionByUnits)]
    [TestCase("1, 1, 5000, NULL")]
    [TestCase("1, 2, NULL, NULL")]
    public async Task AnInstruction_AsksForWhatItsKindAndFormSay(string values) =>
        (await RunAsync($"{World()}{Instruction(values)} SELECT COUNT(*) FROM [DealingInstructions] WHERE [ManagedFundId] = @fund;")).ShouldBe(1);

    [TestCase("2, 2, NULL, NULL", "CK_DealingInstructions_")]
    [TestCase("0, 1, 5000, NULL", "CK_DealingInstructions_Form")]
    [TestCase("1, NULL, NULL, NULL", "CK_DealingInstructions_Form")]
    [TestCase("1, 3, NULL, NULL", "CK_DealingInstructions_Form")]
    [TestCase("0, NULL, NULL, NULL", "CK_DealingInstructions_RequestedAmount")]
    [TestCase("0, NULL, 0, NULL", "CK_DealingInstructions_RequestedAmount")]
    [TestCase("1, 1, NULL, NULL", "CK_DealingInstructions_RequestedAmount")]
    [TestCase("1, 2, 5000, NULL", "CK_DealingInstructions_RequestedAmount")]
    [TestCase("0, NULL, 5000, 10", "CK_DealingInstructions_RequestedUnits")]
    [TestCase("1, 0, NULL, NULL", "CK_DealingInstructions_RequestedUnits")]
    [TestCase("1, 0, NULL, 0", "CK_DealingInstructions_RequestedUnits")]
    [TestCase("1, 2, NULL, 10", "CK_DealingInstructions_RequestedUnits")]
    public Task AnInstruction_ThatAsksForSomethingElse_Violates(string values, string constraint) =>
        ShouldViolate($"{World()}{Instruction(values)}", 547, constraint);

    [TestCase(Dealt)]
    [TestCase("[Status] = 1, [Units] = 10, [Price] = 1.0816, [Amount] = 0, [AllUnits] = 1, [DealtAt] = SYSDATETIMEOFFSET(), [TransactionId] = @a_buy, [UnitRegisterLineId] = @line")]
    [TestCase("[Status] = 2, [CancelledByUserId] = @a_adviser, [CancelledAt] = SYSDATETIMEOFFSET()")]
    [TestCase("[Status] = 3, [RejectedReason] = 0")]
    [TestCase("[PricingDay] = '2027-02-16'")]
    public async Task AnInstruction_ChangesInsideTheChecks(string set) =>
        (await RunAsync($"{Lined()} UPDATE [DealingInstructions] SET {set} WHERE [Id] = @instruction; SELECT @@ROWCOUNT;")).ShouldBe(1);

    [TestCase("[Status] = 4", "CK_DealingInstructions_Status")]
    [TestCase("[Status] = 1", "CK_DealingInstructions_Dealt")]
    [TestCase("[Units] = 10", "CK_DealingInstructions_Dealt")]
    [TestCase("[Price] = 1", "CK_DealingInstructions_Dealt")]
    [TestCase("[Amount] = 10", "CK_DealingInstructions_Dealt")]
    [TestCase("[AllUnits] = 1", "CK_DealingInstructions_Dealt")]
    [TestCase("[DealtAt] = SYSDATETIMEOFFSET()", "CK_DealingInstructions_Dealt")]
    [TestCase("[TransactionId] = @a_buy", "CK_DealingInstructions_Dealt")]
    [TestCase("[UnitRegisterLineId] = @line", "CK_DealingInstructions_Dealt")]
    [TestCase("[DealingSettlementId] = @settlement", "CK_DealingInstructions_DealingSettlement")]
    [TestCase("[Status] = 3", "CK_DealingInstructions_RejectedReason")]
    [TestCase("[RejectedReason] = 0", "CK_DealingInstructions_RejectedReason")]
    [TestCase("[Status] = 3, [RejectedReason] = 1", "CK_DealingInstructions_RejectedReason")]
    [TestCase("[Status] = 2", "CK_DealingInstructions_Cancelled")]
    [TestCase("[Status] = 2, [CancelledAt] = SYSDATETIMEOFFSET()", "CK_DealingInstructions_Cancelled")]
    [TestCase("[CancelledByUserId] = @a_adviser", "CK_DealingInstructions_Cancelled")]
    [TestCase("[PricingDay] = '2027-02-14'", "CK_DealingInstructions_PricingDay")]
    public Task AWaitingInstruction_ChangedOutsideTheChecks_Violates(string set, string constraint) =>
        ShouldViolate($"{Lined()} UPDATE [DealingInstructions] SET {set} WHERE [Id] = @instruction;", 547, constraint);

    [Test]
    public async Task ADealtInstruction_NamesItsSettlement()
    {
        (await RunAsync($"""
            {Lined()} UPDATE [DealingInstructions] SET {Dealt}, [DealingSettlementId] = @settlement WHERE [Id] = @instruction; SELECT @@ROWCOUNT;
            """)).ShouldBe(1);
    }

    [TestCase("[Status] = 0, [Direction] = 1")]
    [TestCase("[Status] = 2, [PaidAt] = SYSDATETIMEOFFSET()")]
    [TestCase("[ReceivedAt] = SYSDATETIMEOFFSET()")]
    [TestCase("[Status] = 3, [Failure] = 1")]
    [TestCase("[Status] = 3, [Failure] = 2, [ReceivedAt] = SYSDATETIMEOFFSET()")]
    [TestCase("[Status] = 3, [Failure] = 0, [FundBankAccountId] = NULL")]
    [TestCase("[Status] = 3, [Failure] = 0, [ClientMoneyAccountId] = NULL, [FundBankAccountId] = NULL")]
    [TestCase("[Status] = 4, [PaidAt] = SYSDATETIMEOFFSET(), [ReceivedAt] = SYSDATETIMEOFFSET()")]
    public async Task ASettlement_ChangesInsideTheChecks(string set) =>
        (await RunAsync($"{World()}{Settlement()} UPDATE [DealingSettlements] SET {set} WHERE [Id] = @settlement; SELECT @@ROWCOUNT;")).ShouldBe(1);

    [TestCase("[Direction] = 3", "CK_DealingSettlements_Direction")]
    [TestCase("[Amount] = 0", "CK_DealingSettlements_Amount")]
    [TestCase("[Status] = 5", "CK_DealingSettlements_Status")]
    [TestCase("[Status] = 0", "CK_DealingSettlements_AwaitingCash")]
    [TestCase("[Status] = 3", "CK_DealingSettlements_Failure")]
    [TestCase("[Failure] = 1", "CK_DealingSettlements_Failure")]
    [TestCase("[Status] = 3, [Failure] = 3", "CK_DealingSettlements_Failure")]
    [TestCase("[ClientMoneyAccountId] = NULL", "CK_DealingSettlements_BankAccounts")]
    [TestCase("[Status] = 3, [Failure] = 1, [FundBankAccountId] = NULL", "CK_DealingSettlements_BankAccounts")]
    [TestCase("[Status] = 4", "CK_DealingSettlements_Completed")]
    [TestCase("[Status] = 4, [PaidAt] = SYSDATETIMEOFFSET()", "CK_DealingSettlements_Completed")]
    [TestCase("[PaidAt] = SYSDATETIMEOFFSET(), [ReceivedAt] = SYSDATETIMEOFFSET()", "CK_DealingSettlements_Completed")]
    public Task ASettlement_ChangedOutsideTheChecks_Violates(string set, string constraint) =>
        ShouldViolate($"{World()}{Settlement()} UPDATE [DealingSettlements] SET {set} WHERE [Id] = @settlement;", 547, constraint);

    /// <summary>§5: one settlement per fund, pricing day and direction, and a reference once in a Tenant.</summary>
    [Test]
    public async Task AFund_HasOneSettlementPerDayAndDirection()
    {
        (await RunAsync($"""
            {World()}{Settlement()}{Settlement(direction: 1, reference: "DS-2", variable: "second")}{Settlement(day: "2027-02-16", reference: "DS-3", variable: "third")}
            SELECT COUNT(*) FROM [DealingSettlements] WHERE [ManagedFundId] = @fund;
            """)).ShouldBe(3);
        await ShouldViolate(
            $"""{World()}{Settlement()}{Settlement(reference: "DS-2", variable: "second")}""", 2627, "UQ_DealingSettlements_ManagedFundId_PricingDay_Direction");
        await ShouldViolate(
            $"""{World()}{Settlement()}{Settlement(direction: 1, variable: "second")}""", 2627, "UQ_DealingSettlements_TenantId_Reference");
    }

    /// <summary>R19: a line of either reason names its instruction, and an instruction has one line.</summary>
    [Test]
    public async Task ARegisterLine_SaysWhyItWasWritten()
    {
        (await RunAsync($"{Lined()} SELECT COUNT(*) FROM [UnitRegisterLines] WHERE [DealingInstructionId] = @instruction;")).ShouldBe(1);
        await ShouldViolate($"""{World()}{Instruction()}{RegisterLine(reason: "3")}""", 547, "CK_UnitRegisterLines_Reason");
        await ShouldViolate($"""{World()}{Instruction()}{RegisterLine(instruction: "NULL")}""", 547, "CK_UnitRegisterLines_Instruction");
        await ShouldViolate($"""{World()}{Instruction()}{RegisterLine(reason: "1", instruction: "NULL")}""", 547, "CK_UnitRegisterLines_Instruction");
        await ShouldViolate(
            $"{World()}{Instruction()}{RegisterLine()}{RegisterLine().Replace("@line", "@second", StringComparison.Ordinal)}", 2601,
            "UX_UnitRegisterLines_DealingInstructionId");
    }

    [Test]
    public async Task ATransaction_TakesTheTwoTypesAndSources_AndAUnitDealingDetail()
    {
        foreach (var (type, source) in new[] { (19, 13), (20, 13), (0, 14), (1, 14) })
        {
            (await RunAsync($"{World()}{Transaction(type, source)} SELECT COUNT(*) FROM [Transactions] WHERE [Id] = @deal;")).ShouldBe(1);
        }

        await ShouldViolate($"{World()}{Transaction(22, 13)}", 547, "CK_Transactions_Type");
        await ShouldViolate($"{World()}{Transaction(19, 20)}", 547, "CK_Transactions_Source");
        await ShouldViolate($"""{World()}{Transaction(19, 13, "NULL")}""", 547, "CK_Transactions_SourcePublicId");
        (await RunAsync($"{World()}{Transaction(19, 13)}{Detail("1.0816, 10")} SELECT COUNT(*) FROM [TransactionUnitDealingDetails];")).ShouldBe(1);
        await ShouldViolate($"{World()}{Transaction(19, 13)}{Detail("0, 10")}", 547, "CK_TransactionUnitDealingDetails_UnitPrice");
        await ShouldViolate($"{World()}{Transaction(19, 13)}{Detail("1, 0")}", 547, "CK_TransactionUnitDealingDetails_Units");
    }

    /// <summary>R32: a line of each of the two kinds names a settlement, once in a fund valuation.</summary>
    [Test]
    public async Task ALineOfAFundValuation_NamesASettlement()
    {
        (await RunAsync($"""
            {World()}{Settlement()}{Settlement(direction: 1, reference: "DS-2", variable: "other")}{ValuationLine(2, "@settlement")}{ValuationLine(3, "@other")}
            SELECT COUNT(*) FROM [FundValuationLines] WHERE [FundValuationId] = @valuation;
            """)).ShouldBe(2);
        await ShouldViolate($"""{World()}{Settlement()}{ValuationLine(8, "@settlement")}""", 547, "CK_FundValuationLines_");
        await ShouldViolate($"""{World()}{ValuationLine(2, "NULL")}""", 547, "CK_FundValuationLines_Source");
        await ShouldViolate($"""{World()}{Settlement()}{ValuationLine(0, "@settlement")}""", 547, "CK_FundValuationLines_Source");
        await ShouldViolate(
            $"""{World()}{Settlement()}{ValuationLine(2, "@settlement")}{ValuationLine(2, "@settlement")}""", 2601,
            "UX_FundValuationLines_FundValuationId_DealingSettlementId");
    }

    /// <summary>R25: at most one open payment of a settlement.</summary>
    [Test]
    public async Task APayment_NamesASettlement_AndOneIsOpen()
    {
        (await RunAsync($"""
            {World()}{Settlement()}{Payment(status: 3)}{Payment(status: 0)}
            SELECT COUNT(*) FROM [OutgoingPayments] WHERE [DealingSettlementId] = @settlement;
            """)).ShouldBe(2);
        await ShouldViolate($"{World()}{Settlement()}{Payment(status: 1)}{Payment(status: 0)}", 2601, "UX_OutgoingPayments_DealingSettlementId_Open");
        await ShouldViolate($"{World()}{Settlement()}{Payment(kind: 5)}", 547, "CK_OutgoingPayments_");
        await ShouldViolate($"{World()}{Settlement()}{Payment(kind: 2)}", 547, "CK_OutgoingPayments_Target");
        await ShouldViolate($"""{World()}{Settlement()}{Payment(settlement: "NULL")}""", 547, "CK_OutgoingPayments_Target");
    }

    /// <summary>R27, R28, R34: a matched line names the settlement and nothing else.</summary>
    [Test]
    public async Task AStatementLine_IsMatchedToASettlement()
    {
        (await RunAsync($"""{World()}{Settlement()}{Line("1, 9, SYSDATETIMEOFFSET(), NULL, @settlement, NULL")} SELECT @@ROWCOUNT;""")).ShouldBe(1);
        (await RunAsync($"""{World()}{Line("2, NULL, NULL, 17, NULL, NULL")} SELECT @@ROWCOUNT;""")).ShouldBe(1);
        await ShouldViolate($"""{World()}{Settlement()}{Line("1, 13, SYSDATETIMEOFFSET(), NULL, @settlement, NULL")}""", 547, "CK_BankStatementLines_MatchMethod");
        await ShouldViolate($"""{World()}{Line("2, NULL, NULL, 18, NULL, NULL")}""", 547, "CK_BankStatementLines_UnmatchedReason");
        await ShouldViolate($"""{World()}{Settlement()}{Line("2, NULL, NULL, 17, @settlement, NULL")}""", 547, "CK_BankStatementLines_Match");
        await ShouldViolate($"""{World()}{Line("1, 9, SYSDATETIMEOFFSET(), NULL, NULL, NULL")}""", 547, "CK_BankStatementLines_Match");
        await ShouldViolate(
            $"""{World()}{Settlement()}{Line("1, 9, SYSDATETIMEOFFSET(), NULL, @settlement, @a_buy", account: "@a_brokerage")}""",
            547, "CK_BankStatementLines_Match");
    }

    [TestCase("16", true)]
    [TestCase("31", true)]
    [TestCase("32", false)]
    public async Task AHeldPrice_TakesTheReasonOfAValueWithNoUnits(string reasons, bool kept)
    {
        var statement = $"{World()}{Price(reasons)} SELECT COUNT(*) FROM [UnitPrices] WHERE [ManagedFundId] = @fund;";
        if (kept)
        {
            (await RunAsync(statement)).ShouldBe(1);
            return;
        }

        await ShouldViolate(statement, 547, "CK_UnitPrices_HoldReasons");
    }

    /// <summary>R35: the new item carries no line, and a run that names no dealing settlement has two zeros.</summary>
    [Test]
    public async Task AReconciliation_TakesTheNewItem_AndCountsTheOpenSettlements()
    {
        (await RunAsync($"""
            {World()}{Reconciliation()}
            INSERT INTO [BankReconciliationItems] ([TenantId], [ReconciliationId], [Position], [Kind], [Class], [Amount], [Count])
            VALUES (@a_tenant, @reconciliation, 1, 23, 1, -10, 1);
            SELECT CONCAT([OpenDealingSettlementsCount], N' ', [OpenDealingSettlementsAmount]) FROM [BankReconciliations] WHERE [Id] = @reconciliation;
            """)).ShouldBe("0 0.0000");
        await ShouldViolate($"""
            {World()}{Reconciliation()}
            INSERT INTO [BankReconciliationItems] ([TenantId], [ReconciliationId], [Position], [Kind], [Class], [Amount], [Count])
            VALUES (@a_tenant, @reconciliation, 1, 24, 1, -10, 1);
            """, 547, "CK_BankReconciliationItems_Kind");
    }

    /// <summary>R37: the catalog row, made by an event only, granted to nobody.</summary>
    [Test]
    public async Task TheCatalog_HasTheUnitConfirmation()
    {
        var rows = await ScratchSchemaDatabase.ReadAsync(SchemaDatabaseSetup.ConnectionString, """
            SELECT [PublicId], [Name], [Function], [Scope], [AllowedTriggers], [IsActive]
            FROM [Reports] WHERE [Code] = N'customer-unit-confirmation'
            """);

        rows.Select(row => ((Guid)row[0], (string)row[1], (string)row[2], (string)row[3], (string)row[4], (bool)row[5])).ShouldBe(
        [
            (Guid.Parse("9c4e2a17-5b3d-4f68-8e1a-2d7c6b0f3a59"), "Unit Confirmation",
             "A confirmation of each issue and each redemption of units of the firm's managed fund for a Customer.", "Customer", """["event"]""", true)
        ]);
    }

    [Test]
    public async Task EfRead_KeepsAnInstruction_ItsSettlement_ItsLine_AndTheDetailOfItsTransaction()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("FundDealingEf");
        await db.ApplyAllAsync();
        var row = (await db.ReadAsync($"""
            {World()}{Settlement()}{Instruction()}{Transaction(19, 13)}{Detail("1.0816, 9245.5621")}{RegisterLine(transaction: "@deal")}
            UPDATE [DealingInstructions]
            SET {Dealt.Replace("@a_buy", "@deal", StringComparison.Ordinal)}, [DealingSettlementId] = @settlement, [Memo] = N'Note', [LastModified] = SYSDATETIMEOFFSET()
            WHERE [Id] = @instruction;
            UPDATE [DealingSettlements] SET [Status] = 2, [PaidAt] = SYSDATETIMEOFFSET(), [LastModified] = SYSDATETIMEOFFSET() WHERE [Id] = @settlement;
            UPDATE [UnitPricingSettings] SET [CutOffTime] = '03:30', [MinimumApplicationAmount] = 1000, [MinimumHoldingUnits] = 500.5, [LastModified] = SYSDATETIMEOFFSET();
            UPDATE [ManagedFunds] SET [LaunchPrice] = 1, [PricedThrough] = '2027-02-15', [DealtThrough] = '2027-02-14', [LastModified] = SYSDATETIMEOFFSET();
            {Payment(status: 1)}{Line("1, 9, SYSDATETIMEOFFSET(), NULL, @settlement, NULL")}{ValuationLine(2, "@settlement")}
            UPDATE [OutgoingPayments] SET [LastModified] = SYSDATETIMEOFFSET();
            UPDATE [BankStatementLines] SET [LastModified] = SYSDATETIMEOFFSET();
            SELECT @fund, @a_brokerage, @settlement, @instruction, @deal, @line, @client_money, @fund_bank, @a_adviser;
            """)).Single();
        var (fundId, settlementId, instructionId, dealId) =
            (Convert.ToInt32(row[0]), Convert.ToInt32(row[2]), Convert.ToInt32(row[3]), Convert.ToInt32(row[4]));

        await using var context = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(db.ConnectionString).Options);
        var instruction = await context.Set<DealingInstruction>().IgnoreQueryFilters().AsNoTracking().SingleAsync();
        (instruction.ManagedFundId, instruction.AccountId, instruction.Kind, instruction.Form, instruction.RequestedAmount, instruction.RequestedUnits)
            .ShouldBe((fundId, Convert.ToInt32(row[1]), DealingInstructionKind.Application, null, 10_000m, null));
        (instruction.PricingDay, instruction.FirstPricingDay, instruction.Status, instruction.Units, instruction.Price, instruction.Amount)
            .ShouldBe((new DateOnly(2027, 2, 15), new DateOnly(2027, 2, 15), DealingInstructionStatus.Dealt, 9_245.5621m, 1.0816m, 10_000m));
        (instruction.TransactionId, instruction.UnitRegisterLineId, instruction.DealingSettlementId, instruction.EnteredByUserId, instruction.Memo)
            .ShouldBe((dealId, Convert.ToInt64(row[5]), settlementId, Convert.ToInt32(row[8]), "Note"));

        var settlement = await context.Set<DealingSettlement>().IgnoreQueryFilters().AsNoTracking().SingleAsync();
        (settlement.ManagedFundId, settlement.PricingDay, settlement.Direction, settlement.Currency, settlement.Amount, settlement.Reference)
            .ShouldBe((fundId, new DateOnly(2027, 2, 15), DealingDirection.Applications, "NZD", 10_000m, "DS-1"));
        (settlement.ClientMoneyAccountId, settlement.FundBankAccountId, settlement.Status, settlement.Failure, settlement.PaidAt is null, settlement.ReceivedAt)
            .ShouldBe((Convert.ToInt32(row[6]), Convert.ToInt32(row[7]), DealingSettlementStatus.AwaitingReceipt, null, false, null));

        var line = await context.UnitRegisterLines.IgnoreQueryFilters().AsNoTracking().SingleAsync();
        (line.Reason, line.DealingInstructionId, line.TransactionId).ShouldBe((UnitRegisterLineReason.Application, instructionId, dealId));
        var deal = await context.Transactions.IgnoreQueryFilters().AsNoTracking().Include(item => item.UnitDealingDetail)
            .SingleAsync(item => item.Type == TransactionType.UnitIssue);
        (deal.UnitDealingDetail!.ManagedFundId, deal.UnitDealingDetail.PricingDay, deal.UnitDealingDetail.UnitPrice, deal.UnitDealingDetail.Units)
            .ShouldBe((fundId, new DateOnly(2027, 2, 15), 1.0816m, 9_245.5621m));

        var settings = await context.UnitPricingSettings.IgnoreQueryFilters().AsNoTracking().SingleAsync();
        (settings.CutOffTime, settings.MinimumApplicationAmount, settings.MinimumHoldingUnits).ShouldBe((new TimeOnly(3, 30), 1_000m, 500.5m));
        (await context.ManagedFunds.IgnoreQueryFilters().AsNoTracking().SingleAsync()).DealtThrough.ShouldBe(new DateOnly(2027, 2, 14));
    }

    /// <summary>§6: a fund whose unit was set up before the script has nothing to deal up to the day it is priced
    /// through.</summary>
    [Test]
    public async Task AFundTheScriptMet_IsDealtThroughTheDayItIsPricedThrough()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
        await using var db = await ScratchSchemaDatabase.CreateAsync("FundDealing");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync(ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12]) + """
            INSERT INTO [ManagedFunds] ([PublicId], [TenantId], [Name], [BaseCurrency], [StartDate], [Status], [LaunchPrice], [PricedThrough], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, N'Priced', 'NZD', '2027-02-01', 0, 1, '2027-02-03', SYSDATETIMEOFFSET(), N'test'),
                   (NEWID(), @a_tenant, N'Set up', 'NZD', '2027-02-01', 0, 1, NULL, SYSDATETIMEOFFSET(), N'test'),
                   (NEWID(), @a_tenant, N'With no unit', 'NZD', '2027-02-01', 0, NULL, NULL, SYSDATETIMEOFFSET(), N'test');
            """);

        await db.ApplyAllAsync();
        await db.ApplyAllAsync();

        (await db.ReadAsync("SELECT [Name], ISNULL(CONVERT(nvarchar(10), [DealtThrough], 23), N'none') FROM [ManagedFunds] ORDER BY [Id];"))
            .Select(fund => $"{fund[0]}: {fund[1]}").ShouldBe(["Priced: 2027-02-03", "Set up: none", "With no unit: none"]);
        (await db.ReadAsync("SELECT COUNT(*) FROM [Reports] WHERE [Code] = N'customer-unit-confirmation'"))[0][0].ShouldBe(1);
        (await db.ReadAsync("SELECT COUNT(*) FROM [TenantReports]"))[0][0].ShouldBe(0);
    }

    /// <summary>Kind, form, requested amount and requested units.</summary>
    private const string Application = "0, NULL, 10000, NULL";

    private const string RedemptionByUnits = "1, 0, NULL, 4608.2949";

    private const string Dealt =
        "[Status] = 1, [Units] = 9245.5621, [Price] = 1.0816, [Amount] = 10000, [DealtAt] = SYSDATETIMEOFFSET(), [TransactionId] = @a_buy, [UnitRegisterLineId] = @line";

    /// <summary>A tenant with a fund (<c>@fund</c>), its settings (<c>@settings</c>), a run (<c>@run</c>), a fund valuation
    /// (<c>@valuation</c>), a client money account (<c>@client_money</c>) and a fund bank account (<c>@fund_bank</c>).</summary>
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
        VALUES (NEWID(), @a_tenant, '2027-02-15', 0, NULL, SYSDATETIMEOFFSET(), 0, 0, 0, 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @run int = SCOPE_IDENTITY();
        INSERT INTO [FundValuations]
            ([TenantId], [ManagedFundId], [ValuationDate], [BaseCurrency], [Assets], [Liabilities], [NetAssetValue], [Complete], [IncompleteLines],
             [ValuationRunId], [ValuedAt])
        VALUES (@a_tenant, @fund, '2027-02-15', 'NZD', 1081600, 0, 1081600, 1, 0, @run, SYSDATETIMEOFFSET());
        DECLARE @valuation bigint = SCOPE_IDENTITY();
        INSERT INTO [ClientMoneyAccounts]
            ([PublicId], [TenantId], [Currency], [BankName], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy], [BankConnection])
        VALUES (NEWID(), @a_tenant, 'NZD', N'Simulator Bank', N'Trust', LEFT(CONVERT(nvarchar(36), NEWID()), 30), 1, SYSDATETIMEOFFSET(), N'test', N'simulator');
        DECLARE @client_money int = SCOPE_IDENTITY();
        INSERT INTO [ClientMoneyAccounts]
            ([PublicId], [TenantId], [ManagedFundId], [Currency], [BankName], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy], [BankConnection])
        VALUES (NEWID(), @a_tenant, @fund, 'NZD', N'Simulator Bank', N'Fund', LEFT(CONVERT(nvarchar(36), NEWID()), 30), 1, SYSDATETIMEOFFSET(), N'test', N'simulator');
        DECLARE @fund_bank int = SCOPE_IDENTITY();

        """;

    /// <summary><see cref="World"/> with a settlement, an application that waits and a register line that names it.</summary>
    private static string Lined() => $"{World()}{Settlement()}{Instruction()}{RegisterLine()}";

    private static string Instruction(string values = Application) => $"""

        INSERT INTO [DealingInstructions]
            ([PublicId], [TenantId], [ManagedFundId], [AccountId], [Kind], [Form], [RequestedAmount], [RequestedUnits], [PricingDay], [FirstPricingDay],
             [CutOffAt], [Status], [EnteredByUserId], [EnteredAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, @a_brokerage, {values}, '2027-02-15', '2027-02-15', '2027-02-16T02:00:00Z', 0, @a_adviser,
                SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @instruction int = SCOPE_IDENTITY();

        """;

    private static string Settlement(int direction = 0, string day = "2027-02-15", string reference = "DS-1", string variable = "settlement") => $"""

        INSERT INTO [DealingSettlements]
            ([PublicId], [TenantId], [ManagedFundId], [PricingDay], [Direction], [Currency], [Amount], [ClientMoneyAccountId], [FundBankAccountId],
             [Reference], [Status], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, '{day}', {direction}, 'NZD', 10000, @client_money, @fund_bank, '{reference}', 1, SYSDATETIMEOFFSET(), N'test');
        DECLARE @{variable} int = SCOPE_IDENTITY();

        """;

    private static string RegisterLine(string reason = "0", string instruction = "@instruction", string transaction = "@a_buy") => $"""

        INSERT INTO [UnitRegisterLines]
            ([PublicId], [TenantId], [ManagedFundId], [AccountId], [EffectiveDate], [Kind], [Units], [RecordedAt], [Reason], [DealingInstructionId], [TransactionId])
        VALUES (NEWID(), @a_tenant, @fund, @a_brokerage, '2027-02-15', 0, 9245.5621, SYSDATETIMEOFFSET(), {reason}, {instruction}, {transaction});
        DECLARE @line bigint = SCOPE_IDENTITY();

        """;

    private static string Transaction(int type, int sourceKind, string source = "NEWID()") => $"""

        INSERT INTO [Transactions] ([PublicId], [TenantId], [Type], [SourceKind], [SourcePublicId], [BookedAt], [Created], [CreatedBy], [LastModified])
        VALUES (NEWID(), @a_tenant, {type}, {sourceKind}, {source}, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test', SYSDATETIMEOFFSET());
        DECLARE @deal int = SCOPE_IDENTITY();

        """;

    /// <summary>The unit price and the units of the deal.</summary>
    private static string Detail(string values) => $"""

        INSERT INTO [TransactionUnitDealingDetails] ([TransactionId], [TenantId], [ManagedFundId], [PricingDay], [UnitPrice], [Units])
        VALUES (@deal, @a_tenant, @fund, '2027-02-15', {values});

        """;

    private static string ValuationLine(int kind, string settlement) => $"""

        INSERT INTO [FundValuationLines] ([TenantId], [FundValuationId], [Kind], [AccountId], [DealingSettlementId], [Currency], [Amount], [Status], [Value])
        VALUES (@a_tenant, @valuation, {kind}, @a_brokerage, {settlement}, 'NZD', 10000, 0, 10000);

        """;

    private static string Payment(int kind = 3, int status = 0, string settlement = "@settlement") => $"""

        INSERT INTO [OutgoingPayments]
            ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [Kind], [InstructionPublicId], [DealingSettlementId], [Amount], [Currency], [Status], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @client_money, N'simulator', {kind}, NEWID(), {settlement}, 10000, 'NZD', {status}, SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A credit line of the fund bank account: status, method, matched at, unmatched reason, settlement and matched
    /// Transaction.</summary>
    private static string Line(string values, string account = "NULL") => $"""

        INSERT INTO [BankStatementLines]
            ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [OutsideId], [ValueDate], [Direction], [Amount], [Currency], [ReceivedAt],
             [Created], [CreatedBy], [MatchedAccountId], [Status], [MatchMethod], [MatchedAt], [UnmatchedReason], [DealingSettlementId], [MatchedTransactionId])
        VALUES (NEWID(), @a_tenant, @fund_bank, N'simulator', CONVERT(nvarchar(100), NEWID()), '2027-02-17', 0, 10000, 'NZD', SYSDATETIMEOFFSET(),
                SYSDATETIMEOFFSET(), N'test', {account}, {values});

        """;

    private static string Price(string holdReasons) => $"""

        INSERT INTO [UnitPrices]
            ([PublicId], [TenantId], [ManagedFundId], [PriceDate], [Status], [Basis], [FundValuationId], [UnitPricingSettingsId], [PriceDecimals],
             [UnitsOnIssue], [NetAssetValue], [HoldReasons], [ValuationRunId], [WorkedOutAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, '2027-02-15', 0, 0, @valuation, @settings, 4, 0, 1081600, {holdReasons}, @run, SYSDATETIMEOFFSET(),
                SYSDATETIMEOFFSET(), N'test');

        """;

    private static string Reconciliation() => """

        INSERT INTO [BankReconciliations]
            ([PublicId], [TenantId], [ClientMoneyAccountId], [Currency], [Trigger], [RanAt], [Status], [CustodialCash],
             [BreakCount], [BreakTotal], [TimingCount], [TimingTotal], [KnownCount], [KnownTotal], [ReservedCash], [PaymentsInFlightCount],
             [PaymentsInFlightAmount], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @client_money, 'NZD', 0, SYSDATETIMEOFFSET(), 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @reconciliation int = SCOPE_IDENTITY();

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
