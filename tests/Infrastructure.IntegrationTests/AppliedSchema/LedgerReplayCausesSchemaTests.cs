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

/// <summary>Backdated entries §6.1: the cause of a ledger replay and the Transaction that caused it (script 0065).
/// Outside-date booking §6.1: only a <c>Repair</c> must name a person (script 0068). The tenant composite key is in
/// <see cref="TenantCompositeKeysSchemaTests"/>.</summary>
[Parallelizable]
public class LedgerReplayCausesSchemaTests
{
    private const string Script = "0065_ledger_replay_causes.sql";
    private const string FlowScript = "0068_flow_ledger_replays.sql";

    [Test]
    public void SchemaDirectory_Includes0065Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public void SchemaDirectory_Includes0068Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(FlowScript);
    }

    [TestCase("0", "@a_adviser", "NULL")]
    [TestCase("1", "@a_adviser", "@a_buy")]
    [TestCase("2", "@a_adviser", "@a_buy")]
    [TestCase("2", "NULL", "@a_buy")]
    public async Task ACauseWithWhatItNeeds_Inserts(string cause, string ranBy, string causeTransaction)
    {
        (await RunAsync($"""
            {World()}
            {InsertRecord(cause, ranBy, causeTransaction)}
            SELECT [Cause] FROM [LedgerReplays] WHERE [Id] = @replay;
            """)).ShouldBe(int.Parse(cause));
    }

    [TestCase("3", "@a_adviser", "@a_buy", "CK_LedgerReplays_Cause")]
    [TestCase("-1", "@a_adviser", "NULL", "CK_LedgerReplays_Cause")]
    [TestCase("0", "NULL", "NULL", "CK_LedgerReplays_RanBy")]
    [TestCase("0", "@a_adviser", "@a_buy", "CK_LedgerReplays_CauseTransaction")]
    [TestCase("1", "@a_adviser", "NULL", "CK_LedgerReplays_CauseTransaction")]
    [TestCase("2", "@a_adviser", "NULL", "CK_LedgerReplays_CauseTransaction")]
    public async Task ACauseOutsideTheChecks_Violates(string cause, string ranBy, string causeTransaction, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {InsertRecord(cause, ranBy, causeTransaction)}
            """));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    /// <summary>Outside-date booking R23: a flow's Transaction booked on its outside date causes an <c>Entry</c> with no
    /// person.</summary>
    [Test]
    public async Task AnEntryWithNoPerson_Inserts()
    {
        object? cause = null;
        await Should.NotThrowAsync(async () => cause = await RunAsync($"""
            {World()}
            {InsertRecord("1", "NULL", "@a_buy")}
            SELECT [Cause] FROM [LedgerReplays] WHERE [Id] = @replay;
            """));

        cause.ShouldBe(1);
    }

    [Test]
    public async Task Script0068_AppliesAndRunsAgainWithNoChange()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("FlowLedgerReplaysApply");
        await db.ApplyBeforeAsync(FlowScript);
        var before = await Should.ThrowAsync<SqlException>(() => db.ExecuteAsync($"""
            {World()}
            {InsertRecord("1", "NULL", "@a_buy")}
            """));
        before.Message.ShouldContain("CK_LedgerReplays_RanBy");
        await db.ExecuteAsync($"""
            {World()}
            {InsertRecord("0", "@a_adviser", "NULL")}
            """);

        await db.ApplyAllAsync();
        await db.ApplyAllAsync();

        (await db.ReadAsync("SELECT [Cause] FROM [LedgerReplays]")).Single().Select(Convert.ToInt32).ShouldBe([0]);
        (await db.ReadAsync("""
            SELECT [definition] FROM sys.check_constraints
            WHERE [parent_object_id] = OBJECT_ID(N'LedgerReplays') AND [name] = N'CK_LedgerReplays_RanBy'
            """)).Single().ShouldBe(new object[] { "([Cause]<>(0) OR [RanByUserId] IS NOT NULL)" });
        await db.ExecuteAsync($"""
            {World()}
            {InsertRecord("1", "NULL", "@a_buy")}
            """);
        var refused = await Should.ThrowAsync<SqlException>(() => db.ExecuteAsync($"""
            {World()}
            {InsertRecord("0", "NULL", "NULL")}
            """));
        refused.Message.ShouldContain("CK_LedgerReplays_RanBy");
    }

    [Test]
    public async Task TheCauseTransaction_HasAFilteredIndex()
    {
        var rows = await ScratchSchemaDatabase.ReadAsync(SchemaDatabaseSetup.ConnectionString, """
            SELECT i.[name], COL_NAME(ic.[object_id], ic.[column_id]), i.[has_filter], i.[filter_definition]
            FROM sys.indexes i
            JOIN sys.index_columns ic ON ic.[object_id] = i.[object_id] AND ic.[index_id] = i.[index_id]
            WHERE i.[object_id] = OBJECT_ID(N'LedgerReplays') AND i.[name] = N'IX_LedgerReplays_CauseTransactionId'
            """);

        var row = rows.ShouldHaveSingleItem();
        ((string)row[1]).ShouldBe("CauseTransactionId");
        ((bool)row[2]).ShouldBeTrue();
        ((string)row[3]).ShouldBe("([CauseTransactionId] IS NOT NULL)");
    }

    [Test]
    public async Task Script0065_AppliesAndRunsAgainWithNoChange()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("LedgerReplayCausesApply");
        await db.ApplyBeforeAsync(Script);
        (await db.ReadAsync("SELECT COL_LENGTH(N'LedgerReplays', N'CauseTransactionId')")).Single()
            .ShouldAllBe(value => value is DBNull);
        await db.ExecuteAsync($"""
            {World()}
            INSERT INTO [LedgerReplays]
                ([PublicId], [TenantId], [AccountId], [InstrumentId], [Cause], [RanByUserId], [ReplayedAt], [Quantity], [CostCurrency],
                 [CostBefore], [CostAfter], [ProjectionQuantityBefore], [ProjectionCostBefore], [RestatedLegs], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_brokerage, @a_instrument, 0, @a_adviser, SYSDATETIMEOFFSET(), 230, 'USD',
                    1581.25, 1495, 230, 1581.25, 2, SYSDATETIMEOFFSET(), N'test');
            """);

        await db.ApplyAllAsync();
        await db.ApplyAllAsync();

        (await db.ReadAsync("SELECT [Cause], [CauseTransactionId] FROM [LedgerReplays]")).Single()
            .ShouldBe(new object[] { 0, DBNull.Value });
        (await db.ReadAsync("""
            SELECT COUNT(*) FROM sys.check_constraints
            WHERE [parent_object_id] = OBJECT_ID(N'LedgerReplays')
              AND [name] IN (N'CK_LedgerReplays_Cause', N'CK_LedgerReplays_RanBy', N'CK_LedgerReplays_CauseTransaction')
            """)).Single().Select(Convert.ToInt32).ShouldBe([3]);
    }

    [Test]
    public async Task EfRoundTrip_KeepsTheCauseAndItsTransaction()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("LedgerReplayCausesEf");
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
        var record = LedgerReplay.Record(
            plan, tenantId, accountId, instrumentId, LedgerReplayCause.Entry, person, at.AddDays(2), "USD", causeTransactionId: buyId);
        record.Created = at;
        record.CreatedBy = "test";

        await using (var context = OpenDb(db.ConnectionString))
        {
            context.Set<LedgerReplay>().Add(record);
            await context.SaveChangesAsync();
        }

        await using var read = OpenDb(db.ConnectionString);
        var stored = await read.Set<LedgerReplay>().AsNoTracking().SingleAsync(item => item.PublicId == record.PublicId);
        stored.Cause.ShouldBe(LedgerReplayCause.Entry);
        stored.CauseTransactionId.ShouldBe(buyId);
    }

    /// <summary>A tenant, <c>@a_*</c> from <see cref="ScratchSchemaDatabase.TenantRows"/>.</summary>
    private static string World() => ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12]);

    /// <summary>A record <c>@replay</c> of the holding <c>@a_brokerage</c> / <c>@a_instrument</c>.</summary>
    private static string InsertRecord(string cause, string ranBy, string causeTransaction) => $"""
        INSERT INTO [LedgerReplays]
            ([PublicId], [TenantId], [AccountId], [InstrumentId], [Cause], [RanByUserId], [CauseTransactionId], [ReplayedAt], [Quantity],
             [CostCurrency], [CostBefore], [CostAfter], [ProjectionQuantityBefore], [ProjectionCostBefore], [RestatedLegs], [Created],
             [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_brokerage, @a_instrument, {cause}, {ranBy}, {causeTransaction}, SYSDATETIMEOFFSET(), 230,
                'USD', 1581.25, 1495, 230, 1581.25, 2, SYSDATETIMEOFFSET(), N'test');
        DECLARE @replay int = SCOPE_IDENTITY();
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
