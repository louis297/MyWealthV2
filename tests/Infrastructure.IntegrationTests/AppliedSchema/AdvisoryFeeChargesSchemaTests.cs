using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Advisory fee collection §6.1: the charges, the charge of an accrual and of a fee detail, the run's counts and
/// the widened type, source kind, fee kind and reconciliation item kind checks (script 0071).</summary>
[Parallelizable]
public class AdvisoryFeeChargesSchemaTests
{
    private const string Script = "0071_advisory_fee_collection.sql";

    [Test]
    public void SchemaDirectory_Includes0071Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task AChargeOfTheShape_Inserts()
    {
        (await RunAsync($"""
            {Billed()}
            SELECT [Amount] FROM [AdvisoryFeeCharges] WHERE [Id] = @charge;
            """)).ShouldBe(595.89m);
    }

    [TestCase("[PeriodFrom] = '2026-11-01'", "CK_AdvisoryFeeCharges_Period")]
    [TestCase("[Days] = 0", "CK_AdvisoryFeeCharges_Days")]
    [TestCase("[AverageValue] = 0", "CK_AdvisoryFeeCharges_AverageValue")]
    [TestCase("[AccruedAmount] = 0", "CK_AdvisoryFeeCharges_AccruedAmount")]
    [TestCase("[Amount] = 0, [CollectedAmount] = 0", "CK_AdvisoryFeeCharges_Amount")]
    [TestCase("[CollectedAmount] = -1", "CK_AdvisoryFeeCharges_CollectedAmount")]
    [TestCase("[WaivedAmount] = -1", "CK_AdvisoryFeeCharges_WaivedAmount")]
    [TestCase("[CollectedAmount] = 400, [WaivedAmount] = 195.90, [WaivedByUserId] = @a_adviser, [WaivedAt] = SYSDATETIMEOFFSET(), [WaiveNote] = N'x'",
        "CK_AdvisoryFeeCharges_Settled")]
    public async Task AChargeOutsideTheChecks_Violates(string set, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {Billed()}
            UPDATE [AdvisoryFeeCharges] SET {set} WHERE [Id] = @charge;
            """));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    [Test]
    public async Task AWaiverWithItsPersonTimeAndNote_Updates()
    {
        (await RunAsync($"""
            {Billed()}
            UPDATE [AdvisoryFeeCharges]
            SET [CollectedAmount] = 400, [WaivedAmount] = 195.89, [WaivedByUserId] = @a_adviser, [WaivedAt] = SYSDATETIMEOFFSET(),
                [WaiveNote] = N'Hardship, agreed with the client'
            WHERE [Id] = @charge;
            SELECT [Amount] - [CollectedAmount] - [WaivedAmount] FROM [AdvisoryFeeCharges] WHERE [Id] = @charge;
            """)).ShouldBe(0m);
    }

    [TestCase("[WaivedAmount] = 10")]
    [TestCase("[WaivedAmount] = 10, [WaivedByUserId] = @a_adviser, [WaivedAt] = SYSDATETIMEOFFSET()")]
    [TestCase("[WaivedByUserId] = @a_adviser, [WaivedAt] = SYSDATETIMEOFFSET(), [WaiveNote] = N'x'")]
    public async Task AWaiverWithoutAllItsColumns_Violates(string set)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {Billed()}
            UPDATE [AdvisoryFeeCharges] SET {set} WHERE [Id] = @charge;
            """));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain("CK_AdvisoryFeeCharges_Waiver");
    }

    [Test]
    public async Task AnAccrual_TakesTheChargeThatBilledIt()
    {
        (await RunAsync($"""
            {Billed()}
            UPDATE [AdvisoryFeeAccruals] SET [AdvisoryFeeChargeId] = @charge WHERE [Id] = @accrual;
            SELECT COUNT(*) FROM [AdvisoryFeeAccruals] WHERE [AdvisoryFeeChargeId] = @charge;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task AnAdvisoryFeeDetail_NamesItsChargeAndNoSchedule()
    {
        (await RunAsync($"""
            {Billed()}
            {InsertFeeDetail(1, "NULL", "@charge")}
            SELECT [AdvisoryFeeChargeId] FROM [TransactionFeeDetails] WHERE [CashLegId] = @a_feeleg;
            """)).ShouldNotBeNull();
    }

    [TestCase(1, "NULL", "NULL", "CK_TransactionFeeDetails_AdvisoryFeeCharge")]
    [TestCase(1, "@a_feeschedule", "@charge", "CK_TransactionFeeDetails_AdvisoryFeeCharge")]
    [TestCase(0, "@a_feeschedule", "@charge", "CK_TransactionFeeDetails_AdvisoryFeeCharge")]
    [TestCase(2, "NULL", "NULL", "CK_TransactionFeeDetails_Kind")]
    public async Task AFeeDetailOutsideTheChecks_Violates(int kind, string schedule, string charge, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {Billed()}
            {InsertFeeDetail(kind, schedule, charge)}
            """));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    [Test]
    public async Task ARun_StartsWithNoChargeAndNoCollection()
    {
        (await RunAsync($"""
            {Billed()}
            SELECT [ChargesCreated] + [CollectionsPosted] FROM [AdvisoryFeeRuns] WHERE [Id] = @run;
            """)).ShouldBe(0);
    }

    [TestCase("[ChargesCreated] = -1")]
    [TestCase("[CollectionsPosted] = -1")]
    public async Task ARunWithANegativeCount_Violates(string set)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {Billed()}
            UPDATE [AdvisoryFeeRuns] SET {set} WHERE [Id] = @run;
            """));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain("CK_AdvisoryFeeRuns_CollectionCounts");
    }

    [Test]
    public async Task AFeeTransactionFromAnAdvisoryFeeRun_Inserts()
    {
        (await RunAsync($"""
            {World()}
            INSERT INTO [Transactions] ([PublicId], [TenantId], [Type], [SourceKind], [SourcePublicId], [BookedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, 18, 12, NEWID(), SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            SELECT [Type] FROM [Transactions] WHERE [Id] = SCOPE_IDENTITY();
            """)).ShouldBe(18);
    }

    [TestCase(19, 12, "NEWID()", "CK_Transactions_Type")]
    [TestCase(18, 12, "NULL", "CK_Transactions_SourcePublicId")]
    [TestCase(18, 13, "NEWID()", "CK_Transactions_SourceKind")]
    public async Task ATransactionOutsideTheWidenedChecks_Violates(int type, int sourceKind, string sourcePublicId, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            INSERT INTO [Transactions] ([PublicId], [TenantId], [Type], [SourceKind], [SourcePublicId], [BookedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, {type}, {sourceKind}, {sourcePublicId}, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            """));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    [Test]
    public async Task AnAdvisoryFeesItem_InsertsAndTheNextKindViolates()
    {
        (await RunAsync($"""
            {World()}
            {Reconciliation()}
            INSERT INTO [BankReconciliationItems] ([TenantId], [ReconciliationId], [Position], [Kind], [Class], [Amount], [Count])
            VALUES (@a_tenant, @reconciliation, 1, 22, 2, 500, 2);
            SELECT [Kind] FROM [BankReconciliationItems] WHERE [ReconciliationId] = @reconciliation;
            """)).ShouldBe(22);

        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {Reconciliation()}
            INSERT INTO [BankReconciliationItems] ([TenantId], [ReconciliationId], [Position], [Kind], [Class], [Amount], [Count])
            VALUES (@a_tenant, @reconciliation, 1, 23, 2, 500, 2);
            """));
        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain("CK_BankReconciliationItems_Kind");
    }

    [Test]
    public async Task EfRead_KeepsTheChargeAndWhatNamesIt()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("AdvisoryFeeChargesEf");
        await db.ApplyAllAsync();
        var row = (await db.ReadAsync($"""
            {Billed()}
            UPDATE [AdvisoryFeeAccruals] SET [AdvisoryFeeChargeId] = @charge WHERE [Id] = @accrual;
            UPDATE [AdvisoryFeeRuns] SET [ChargesCreated] = 1, [CollectionsPosted] = 1 WHERE [Id] = @run;
            UPDATE [AdvisoryFeeCharges]
            SET [CollectedAmount] = 400, [WaivedAmount] = 195.89, [WaivedByUserId] = @a_adviser, [WaivedAt] = SYSDATETIMEOFFSET(),
                [WaiveNote] = N'Hardship, agreed with the client'
            WHERE [Id] = @charge;
            {InsertFeeDetail(1, "NULL", "@charge")}
            SELECT @charge, @accrual, @run, @custodial, @a_feeleg, @a_adviser;
            """)).Single();
        var chargeId = Convert.ToInt32(row[0]);
        var accrualId = Convert.ToInt64(row[1]);
        var runId = Convert.ToInt32(row[2]);
        var accountId = Convert.ToInt32(row[3]);
        var legId = Convert.ToInt32(row[4]);
        var adviserId = Convert.ToInt32(row[5]);

        await using var context = OpenDb(db.ConnectionString);
        var charge = await context.Set<AdvisoryFeeCharge>().AsNoTracking().SingleAsync(item => item.Id == chargeId);
        charge.ShouldSatisfyAllConditions(
            item => item.PublicId.ShouldNotBe(Guid.Empty),
            item => item.AccountId.ShouldBe(accountId),
            item => item.AdvisoryFeeRunId.ShouldBe(runId),
            item => item.Currency.ShouldBe("NZD"),
            item => item.PeriodFrom.ShouldBe(new DateOnly(2026, 10, 1)),
            item => item.PeriodTo.ShouldBe(new DateOnly(2026, 10, 31)),
            item => item.Days.ShouldBe(31),
            item => item.AverageValue.ShouldBe(800000m),
            item => item.AccruedAmount.ShouldBe(595.89041100m),
            item => item.Amount.ShouldBe(595.89m),
            item => item.CollectedAmount.ShouldBe(400m),
            item => item.WaivedAmount.ShouldBe(195.89m),
            item => item.WaivedByUserId.ShouldBe(adviserId),
            item => item.WaivedAt.ShouldNotBeNull(),
            item => item.WaiveNote.ShouldBe("Hardship, agreed with the client"),
            item => item.Unpaid.ShouldBe(0m),
            item => item.RowVersion.ShouldNotBeEmpty());

        (await context.Set<AdvisoryFeeAccrual>().AsNoTracking().SingleAsync(item => item.Id == accrualId))
            .AdvisoryFeeChargeId.ShouldBe(chargeId);
        var run = await context.Set<AdvisoryFeeRun>().AsNoTracking().SingleAsync(item => item.Id == runId);
        (run.ChargesCreated, run.CollectionsPosted).ShouldBe((1, 1));
        var detail = await context.Set<TransactionFeeDetail>().AsNoTracking().SingleAsync(item => item.CashLegId == legId);
        (detail.Kind, detail.AdvisoryFeeChargeId, detail.TradeFeeScheduleId).ShouldBe((FeeKind.Advisory, (int?)chargeId, (int?)null));
    }

    /// <summary>A tenant (<c>@a_*</c>) with trade fee rows (<c>@a_feeleg</c>), whose brokerage account is made Custodial
    /// with a deposit reference, in <c>@custodial</c>.</summary>
    private static string World()
    {
        var code = Guid.NewGuid().ToString("N")[..12];
        return $"""
            {ScratchSchemaDatabase.TenantRows("a", code)}
            {ScratchSchemaDatabase.FeeRows("a")}
            UPDATE [Accounts] SET [CustodyMode] = 1, [DepositReference] = UPPER(LEFT(N'{code}', 9)) WHERE [Id] = @a_brokerage;
            DECLARE @custodial int = @a_brokerage;
            """;
    }

    /// <summary>The world with a schedule, a run <c>@run</c>, a stored valuation, an accrual <c>@accrual</c> of
    /// 2026-10-31 and a charge <c>@charge</c> of October 2026 for <c>@custodial</c> (A1 of the spec's §1.1).</summary>
    private static string Billed() => $"""
        {World()}
        INSERT INTO [AdvisoryFeeSchedules] ([PublicId], [TenantId], [Currency], [EffectiveFrom], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, 'NZD', '2026-01-18', SYSDATETIMEOFFSET(), N'test');
        DECLARE @schedule int = SCOPE_IDENTITY();
        INSERT INTO [AdvisoryFeeRuns]
            ([PublicId], [TenantId], [ThroughDate], [Trigger], [RanByUserId], [StartedAt], [AccountsProcessed], [AccountsFailed],
             [DaysAccrued], [DaysIncomplete], [Created], [CreatedBy], [LastModified])
        VALUES (NEWID(), @a_tenant, '2026-10-31', 0, NULL, SYSDATETIMEOFFSET(), 0, 0, 0, 0, SYSDATETIMEOFFSET(), N'test', SYSDATETIMEOFFSET());
        DECLARE @run int = SCOPE_IDENTITY();
        INSERT INTO [ValuationRuns]
            ([PublicId], [TenantId], [ThroughDate], [Trigger], [RanByUserId], [StartedAt], [AccountsProcessed], [AccountsFailed],
             [DaysValued], [DaysIncomplete], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, '2026-10-31', 0, NULL, SYSDATETIMEOFFSET(), 0, 0, 0, 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @vrun int = SCOPE_IDENTITY();
        INSERT INTO [StoredValuations]
            ([TenantId], [AccountId], [ValuationDate], [Currency], [Cash], [HoldingsValue], [Total], [Complete], [UnvaluedCount],
             [ValuationRunId], [ValuedAt])
        VALUES (@a_tenant, @custodial, '2026-10-31', 'NZD', 800000, 0, 800000, 1, 0, @vrun, SYSDATETIMEOFFSET());
        DECLARE @valuation bigint = SCOPE_IDENTITY();
        INSERT INTO [AdvisoryFeeAccruals]
            ([TenantId], [AccountId], [AccrualDate], [StoredValuationId], [Value], [Complete], [AdvisoryFeeScheduleId],
             [EffectiveRatePercent], [Amount], [AdvisoryFeeRunId], [AccruedAt])
        VALUES (@a_tenant, @custodial, '2026-10-31', @valuation, 800000, 1, @schedule, 0.9063, 19.86301370, @run, SYSDATETIMEOFFSET());
        DECLARE @accrual bigint = SCOPE_IDENTITY();
        INSERT INTO [AdvisoryFeeCharges]
            ([PublicId], [TenantId], [AccountId], [AdvisoryFeeRunId], [Currency], [PeriodFrom], [PeriodTo], [Days], [AverageValue],
             [AccruedAmount], [Amount], [ChargedAt], [Created], [CreatedBy], [LastModified])
        VALUES (NEWID(), @a_tenant, @custodial, @run, 'NZD', '2026-10-01', '2026-10-31', 31, 800000, 595.89041100, 595.89,
                SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test', SYSDATETIMEOFFSET());
        DECLARE @charge int = SCOPE_IDENTITY();
        """;

    /// <summary>A fee detail on the <c>Fee</c> leg <c>@a_feeleg</c> of <c>@a_buy</c>.</summary>
    private static string InsertFeeDetail(int kind, string schedule, string charge) => $"""
        INSERT INTO [TransactionFeeDetails]
            ([CashLegId], [TenantId], [TransactionId], [Kind], [TradeFeeScheduleId], [AdvisoryFeeChargeId], [BasisAmount], [FeeAmount], [Currency])
        VALUES (@a_feeleg, @a_tenant, @a_buy, {kind}, {schedule}, {charge}, 800000, 400, 'NZD');
        """;

    /// <summary>A USD client money account and a reconciliation of it in <c>@reconciliation</c>.</summary>
    private static string Reconciliation() => $"""
        INSERT INTO [ClientMoneyAccounts]
            ([PublicId], [TenantId], [Currency], [BankName], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy], [LastModified], [BankConnection])
        VALUES (NEWID(), @a_tenant, 'USD', N'Simulator Bank', N'Trust', N'N-{Guid.NewGuid().ToString("N")[..12]}', 1,
                SYSDATETIMEOFFSET(), N'test', SYSDATETIMEOFFSET(), N'simulator');
        DECLARE @cma int = SCOPE_IDENTITY();
        INSERT INTO [BankReconciliations]
            ([PublicId], [TenantId], [ClientMoneyAccountId], [Currency], [Trigger], [RanAt], [RanByUserId], [Status],
             [BankBalance], [BalanceAt], [OpeningBalance], [StatementLinesTotal], [Difference], [CustodialCash],
             [BreakCount], [BreakTotal], [TimingCount], [TimingTotal], [KnownCount], [KnownTotal], [ReservedCash],
             [PaymentsInFlightCount], [PaymentsInFlightAmount], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @cma, 'USD', 0, SYSDATETIMEOFFSET(), NULL, 0,
                500, SYSDATETIMEOFFSET(), 0, 500, 500, 0, 0, 0, 0, 0, 1, 500, 0, 0, 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @reconciliation int = SCOPE_IDENTITY();
        """;

    private static ApplicationDbContext OpenDb(string connectionString) =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connectionString).Options);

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
