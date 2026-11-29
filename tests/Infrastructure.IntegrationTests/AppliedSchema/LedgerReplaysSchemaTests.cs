using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Ledger;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Ledger replay §6.1: the records of a ledger replay and their legs (script 0064). The tenant composite keys
/// are in <see cref="TenantCompositeKeysSchemaTests"/>.</summary>
[Parallelizable]
public class LedgerReplaysSchemaTests
{
    private const string Script = "0064_ledger_replays.sql";

    [Test]
    public void SchemaDirectory_Includes0064Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task ARecordWithTwoLegs_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {InsertRecord()}
            {InsertLeg("@a_buy", "-400", "-520")}
            {InsertLeg("@a_fx", "-618.75", "-585")}
            SELECT COUNT(*) FROM [LedgerReplayLegs] WHERE [LedgerReplayId] = @replay;
            """)).ShouldBe(2);
    }

    [Test]
    public async Task ARecordAtQuantity0_WithNoRowBefore_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {InsertRecord(quantity: "0", costBefore: "-450", costAfter: "0", projectionQuantity: "NULL", projectionCost: "NULL", restated: "1")}
            SELECT [CostBefore] FROM [LedgerReplays] WHERE [Id] = @replay;
            """)).ShouldBe(-450m);
    }

    [TestCase("3", "@a_adviser", "230", "1495", "230", "1581.25", "2", "CK_LedgerReplays_Cause")]
    [TestCase("0", "NULL", "230", "1495", "230", "1581.25", "2", "CK_LedgerReplays_RanBy")]
    [TestCase("0", "@a_adviser", "-1", "0", "NULL", "NULL", "0", "CK_LedgerReplays_Quantity")]
    [TestCase("0", "@a_adviser", "230", "-0.0001", "230", "1581.25", "2", "CK_LedgerReplays_CostAfter")]
    [TestCase("0", "@a_adviser", "0", "100", "NULL", "NULL", "1", "CK_LedgerReplays_NoCostAtQuantity0")]
    [TestCase("0", "@a_adviser", "230", "1495", "230", "NULL", "2", "CK_LedgerReplays_ProjectionBefore")]
    [TestCase("0", "@a_adviser", "230", "1495", "NULL", "1581.25", "2", "CK_LedgerReplays_ProjectionBefore")]
    [TestCase("0", "@a_adviser", "230", "1495", "230", "1581.25", "-1", "CK_LedgerReplays_RestatedLegs")]
    public async Task ARecordOutsideTheChecks_Violates(
        string cause,
        string ranBy,
        string quantity,
        string costAfter,
        string projectionQuantity,
        string projectionCost,
        string restated,
        string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {InsertRecord(cause, ranBy, quantity, "1581.25", costAfter, projectionQuantity, projectionCost, restated)}
            """));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    [TestCase("-400", "0.0001", "CK_LedgerReplayLegs_CostAfter")]
    [TestCase("-400", "-400", "CK_LedgerReplayLegs_CostChanged")]
    public async Task ALegOutsideTheChecks_Violates(string costBefore, string costAfter, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {InsertRecord()}
            {InsertLeg("@a_buy", costBefore, costAfter)}
            """));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    [Test]
    public async Task ALegAtACostOf0_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {InsertRecord()}
            {InsertLeg("@a_buy", "-400", "0")}
            SELECT [CostAfter] FROM [LedgerReplayLegs] WHERE [LedgerReplayId] = @replay;
            """)).ShouldBe(0m);
    }

    [Test]
    public async Task ASecondRecordWithOnePublicId_ViolatesTheKey()
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            DECLARE @publicId uniqueidentifier = NEWID();
            {InsertRecord(publicId: "@publicId")}
            {InsertRecord(publicId: "@publicId", declare: false)}
            """));

        exception.Number.ShouldBe(2627);
        exception.Message.ShouldContain("UQ_LedgerReplays_PublicId");
    }

    [Test]
    public async Task ASecondLegOfOneTransaction_ViolatesTheKey()
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {InsertRecord()}
            {InsertLeg("@a_buy", "-400", "-520")}
            {InsertLeg("@a_buy", "-520", "-600")}
            """));

        exception.Number.ShouldBe(2627);
        exception.Message.ShouldContain("UQ_LedgerReplayLegs_LedgerReplayId_TransactionId");
    }

    [Test]
    public async Task OneTransaction_HasLegsInTwoRecords()
    {
        (await RunAsync($"""
            {World()}
            {InsertRecord()}
            {InsertLeg("@a_buy", "-618.75", "-585")}
            {InsertRecord(declare: false)}
            {InsertLeg("@a_buy", "-585", "-702.8571")}
            SELECT COUNT(*) FROM [LedgerReplayLegs] WHERE [TransactionId] = @a_buy;
            """)).ShouldBe(2);
    }

    [Test]
    public async Task TheIndexes_AreThereInOrder()
    {
        var rows = await ScratchSchemaDatabase.ReadAsync(SchemaDatabaseSetup.ConnectionString, """
            SELECT i.[name],
                   STRING_AGG(COL_NAME(ic.[object_id], ic.[column_id]) + CASE WHEN ic.[is_descending_key] = 1 THEN N' DESC' ELSE N'' END, N',')
                       WITHIN GROUP (ORDER BY ic.[key_ordinal])
            FROM sys.indexes i
            JOIN sys.index_columns ic ON ic.[object_id] = i.[object_id] AND ic.[index_id] = i.[index_id] AND ic.[is_included_column] = 0
            WHERE i.[object_id] IN (OBJECT_ID(N'LedgerReplays'), OBJECT_ID(N'LedgerReplayLegs')) AND i.[name] LIKE N'IX[_]%'
            GROUP BY i.[name]
            ORDER BY i.[name]
            """);

        rows.Select(row => ((string)row[0], (string)row[1])).ShouldBe([
            ("IX_LedgerReplayLegs_TransactionId", "TransactionId"),
            ("IX_LedgerReplays_AccountId_InstrumentId_ReplayedAt", "AccountId,InstrumentId,ReplayedAt DESC"),
            ("IX_LedgerReplays_CauseTransactionId", "CauseTransactionId"),
            ("IX_LedgerReplays_TenantId_ReplayedAt", "TenantId,ReplayedAt DESC")
        ]);
    }

    [Test]
    public async Task Script0064_AppliesAndRunsAgainWithNoChange()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("LedgerReplaysApply");
        await db.ApplyBeforeAsync(Script);
        (await db.ReadAsync("SELECT OBJECT_ID(N'LedgerReplays'), OBJECT_ID(N'LedgerReplayLegs')")).Single()
            .ShouldAllBe(value => value is DBNull);

        await db.ApplyAllAsync();
        await db.ExecuteAsync($"""
            {World()}
            {InsertRecord()}
            {InsertLeg("@a_buy", "-400", "-520")}
            """);
        await db.ApplyAllAsync();

        (await db.ReadAsync("SELECT (SELECT COUNT(*) FROM [LedgerReplays]), (SELECT COUNT(*) FROM [LedgerReplayLegs])"))
            .Single().Select(Convert.ToInt32).ShouldBe([1, 1]);
    }

    [Test]
    public async Task EfRoundTrip_KeepsARecordWithItsLegs()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("LedgerReplaysEf");
        await db.ApplyAllAsync();
        var row = (await db.ReadAsync($"""
            {World()}
            SELECT @a_tenant, @a_brokerage, @a_instrument, @a_adviser, @a_buy, @a_fx;
            """)).Single().Select(Convert.ToInt32).ToArray();
        var (tenantId, accountId, instrumentId, person, buyId, sellId) = (row[0], row[1], row[2], row[3], row[4], row[5]);
        var at = new DateTimeOffset(2026, 3, 1, 1, 0, 0, TimeSpan.Zero);
        var plan = HoldingRebuild.Plan(
            [
                new HoldingLeg(buyId, Guid.NewGuid(), at, TransactionType.Buy, false, 100m, 1000m),
                new HoldingLeg(sellId, Guid.NewGuid(), at.AddDays(1), TransactionType.Sell, false, -40m, -500m)
            ],
            new HoldingFigure(60m, 500m));
        var replayedAt = new DateTimeOffset(2026, 11, 30, 2, 10, 0, TimeSpan.Zero);
        var record = LedgerReplay.Record(
            plan, tenantId, accountId, instrumentId, LedgerReplayCause.Repair, person, replayedAt, "USD");
        record.Created = replayedAt;
        record.CreatedBy = "test";

        await using (var context = OpenDb(db.ConnectionString))
        {
            context.Set<LedgerReplay>().Add(record);
            await context.SaveChangesAsync();
        }

        await using var read = OpenDb(db.ConnectionString);
        var stored = await read.Set<LedgerReplay>().AsNoTracking().Include(item => item.Legs)
            .SingleAsync(item => item.PublicId == record.PublicId);
        stored.ShouldSatisfyAllConditions(
            item => item.TenantId.ShouldBe(tenantId),
            item => item.AccountId.ShouldBe(accountId),
            item => item.InstrumentId.ShouldBe(instrumentId),
            item => item.Cause.ShouldBe(LedgerReplayCause.Repair),
            item => item.RanByUserId.ShouldBe(person),
            item => item.ReplayedAt.ShouldBe(replayedAt),
            item => item.Quantity.ShouldBe(60m),
            item => item.CostCurrency.ShouldBe("USD"),
            item => item.CostBefore.ShouldBe(500m),
            item => item.CostAfter.ShouldBe(600m),
            item => item.ProjectionQuantityBefore.ShouldBe(60m),
            item => item.ProjectionCostBefore.ShouldBe(500m),
            item => item.RestatedLegs.ShouldBe(1));
        var leg = stored.Legs.ShouldHaveSingleItem();
        leg.TenantId.ShouldBe(tenantId);
        leg.TransactionId.ShouldBe(sellId);
        leg.CostBefore.ShouldBe(-500m);
        leg.CostAfter.ShouldBe(-400m);
    }

    /// <summary>A tenant, <c>@a_*</c> from <see cref="ScratchSchemaDatabase.TenantRows"/>.</summary>
    private static string World() => ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12]);

    /// <summary>A record <c>@replay</c> of the holding <c>@a_brokerage</c> / <c>@a_instrument</c>, by default example 2
    /// of the spec.</summary>
    private static string InsertRecord(
        string cause = "0",
        string ranBy = "@a_adviser",
        string quantity = "230",
        string costBefore = "1581.25",
        string costAfter = "1495",
        string projectionQuantity = "230",
        string projectionCost = "1581.25",
        string restated = "2",
        string publicId = "NEWID()",
        bool declare = true) => $"""
        INSERT INTO [LedgerReplays]
            ([PublicId], [TenantId], [AccountId], [InstrumentId], [Cause], [RanByUserId], [ReplayedAt], [Quantity], [CostCurrency],
             [CostBefore], [CostAfter], [ProjectionQuantityBefore], [ProjectionCostBefore], [RestatedLegs], [Created], [CreatedBy])
        VALUES ({publicId}, @a_tenant, @a_brokerage, @a_instrument, {cause}, {ranBy}, SYSDATETIMEOFFSET(), {quantity}, 'USD',
                {costBefore}, {costAfter}, {projectionQuantity}, {projectionCost}, {restated}, SYSDATETIMEOFFSET(), N'test');
        {(declare ? "DECLARE @replay int = SCOPE_IDENTITY();" : "SET @replay = SCOPE_IDENTITY();")}
        """;

    private static string InsertLeg(string transaction, string costBefore, string costAfter) => $"""
        INSERT INTO [LedgerReplayLegs] ([TenantId], [LedgerReplayId], [TransactionId], [CostBefore], [CostAfter])
        VALUES (@a_tenant, @replay, {transaction}, {costBefore}, {costAfter});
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
