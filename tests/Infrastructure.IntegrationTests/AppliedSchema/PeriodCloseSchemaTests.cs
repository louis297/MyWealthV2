using Microsoft.Data.SqlClient;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Period close §6.1: <c>Tenants.ClosedThrough</c> and the close date changes (script 0067). The tenant
/// composite key is in <see cref="TenantCompositeKeysSchemaTests"/>; the widened hold reason of a broken fill is in
/// <see cref="TradeSettlementSchemaTests"/>.</summary>
[Parallelizable]
public class PeriodCloseSchemaTests
{
    private const string Script = "0067_period_close.sql";

    [Test]
    public void SchemaDirectory_Includes0067Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task TenantsClosedThrough_IsANullableDate_WithNoDefault()
    {
        var rows = await ScratchSchemaDatabase.ReadAsync(SchemaDatabaseSetup.ConnectionString, """
            SELECT TYPE_NAME(c.[system_type_id]), c.[is_nullable], c.[default_object_id]
            FROM sys.columns c
            WHERE c.[object_id] = OBJECT_ID(N'Tenants') AND c.[name] = N'ClosedThrough'
            """);

        var row = rows.ShouldHaveSingleItem();
        ((string)row[0], (bool)row[1], (int)row[2]).ShouldBe(("date", true, 0));
    }

    [Test]
    public async Task ANewTenant_HasNoCloseDate()
    {
        (await RunAsync($"""
            {World()}
            SELECT CASE WHEN [ClosedThrough] IS NULL THEN 1 ELSE 0 END FROM [Tenants] WHERE [Id] = @a_tenant;
            """)).ShouldBe(1);
    }

    [TestCase("0", "NULL", "'2026-03-31'", "NULL")]
    [TestCase("0", "'2026-02-28'", "'2026-03-31'", "N'Next quarter'")]
    [TestCase("1", "'2026-03-31'", "'2026-02-28'", "N'Sale of 20 March has the wrong quantity'")]
    [TestCase("1", "'2026-03-31'", "NULL", "N'Open everything'")]
    public async Task AChange_OfEachKind_Inserts(string kind, string before, string after, string note)
    {
        (await RunAsync($"""
            {World()}
            {InsertChange(kind, before, after, note)}
            SELECT [Kind] FROM [CloseDateChanges] WHERE [Id] = @change;
            """)).ShouldBe(int.Parse(kind));
    }

    [TestCase("2", "NULL", "'2026-03-31'", "NULL", "CK_CloseDateChanges_Kind")]
    [TestCase("0", "NULL", "NULL", "NULL", "CK_CloseDateChanges_Close")]
    [TestCase("0", "'2026-03-31'", "'2026-02-28'", "NULL", "CK_CloseDateChanges_Close")]
    [TestCase("0", "'2026-03-31'", "'2026-03-31'", "NULL", "CK_CloseDateChanges_Close")]
    [TestCase("1", "NULL", "NULL", "N'Open'", "CK_CloseDateChanges_Reopen")]
    [TestCase("1", "'2026-02-28'", "'2026-03-31'", "N'Later'", "CK_CloseDateChanges_Reopen")]
    [TestCase("1", "'2026-03-31'", "'2026-03-31'", "N'Same'", "CK_CloseDateChanges_Reopen")]
    [TestCase("1", "'2026-03-31'", "'2026-02-28'", "NULL", "CK_CloseDateChanges_Reopen")]
    public async Task AChangeOutsideTheChecks_Violates(string kind, string before, string after, string note, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {InsertChange(kind, before, after, note)}
            """));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    [Test]
    public async Task AChangeByAPersonWhoIsNotAUser_ViolatesTheKey()
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {InsertChange(person: "-1")}
            """));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain("FK_CloseDateChanges_Users_TenantId_ChangedByUserId");
    }

    [Test]
    public async Task ASecondChangeWithOnePublicId_ViolatesTheKey()
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            DECLARE @publicId uniqueidentifier = NEWID();
            {InsertChange(publicId: "@publicId")}
            {InsertChange(publicId: "@publicId", declare: false)}
            """));

        exception.Number.ShouldBe(2627);
        exception.Message.ShouldContain("UQ_CloseDateChanges_PublicId");
    }

    [Test]
    public async Task TheIndex_IsThereInOrder()
    {
        var rows = await ScratchSchemaDatabase.ReadAsync(SchemaDatabaseSetup.ConnectionString, """
            SELECT i.[name],
                   STRING_AGG(COL_NAME(ic.[object_id], ic.[column_id]) + CASE WHEN ic.[is_descending_key] = 1 THEN N' DESC' ELSE N'' END, N',')
                       WITHIN GROUP (ORDER BY ic.[key_ordinal])
            FROM sys.indexes i
            JOIN sys.index_columns ic ON ic.[object_id] = i.[object_id] AND ic.[index_id] = i.[index_id] AND ic.[is_included_column] = 0
            WHERE i.[object_id] = OBJECT_ID(N'CloseDateChanges') AND i.[name] LIKE N'IX[_]%'
            GROUP BY i.[name]
            ORDER BY i.[name]
            """);

        rows.Select(row => ((string)row[0], (string)row[1])).ShouldBe([
            ("IX_CloseDateChanges_TenantId_ChangedAt", "TenantId,ChangedAt DESC")
        ]);
    }

    [Test]
    public async Task Script0067_AppliesAndRunsAgainWithNoChange()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("PeriodCloseApply");
        await db.ApplyBeforeAsync(Script);
        (await db.ReadAsync("SELECT OBJECT_ID(N'CloseDateChanges'), COL_LENGTH(N'Tenants', N'ClosedThrough')")).Single()
            .ShouldAllBe(value => value is DBNull);
        await db.ExecuteAsync(World());

        await db.ApplyAllAsync();
        await db.ExecuteAsync($"""
            DECLARE @a_tenant int = (SELECT MAX([Id]) FROM [Tenants]);
            DECLARE @a_adviser int = (SELECT MAX([Id]) FROM [Users] WHERE [TenantId] = @a_tenant AND [Role] = 2);
            {InsertChange()}
            UPDATE [Tenants] SET [ClosedThrough] = '2026-03-31' WHERE [Id] = @a_tenant;
            """);
        await db.ApplyAllAsync();

        (await db.ReadAsync("""
            SELECT (SELECT COUNT(*) FROM [CloseDateChanges]),
                   (SELECT COUNT(*) FROM [Tenants] WHERE [ClosedThrough] = '2026-03-31'),
                   (SELECT COUNT(*) FROM [Tenants] WHERE [ClosedThrough] IS NULL)
            """)).Single().Select(Convert.ToInt32).ShouldBe([1, 1, 0]);
    }

    /// <summary>A tenant, <c>@a_*</c> from <see cref="ScratchSchemaDatabase.TenantRows"/>.</summary>
    private static string World() => ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12]);

    /// <summary>A change <c>@change</c> of tenant <c>a</c>, by default the close C1 of example 3.</summary>
    private static string InsertChange(
        string kind = "0",
        string before = "NULL",
        string after = "'2026-03-31'",
        string note = "NULL",
        string person = "@a_adviser",
        string publicId = "NEWID()",
        bool declare = true) => $"""
        INSERT INTO [CloseDateChanges]
            ([PublicId], [TenantId], [Kind], [ClosedThroughBefore], [ClosedThroughAfter], [Note], [ChangedByUserId], [ChangedAt],
             [Created], [CreatedBy])
        VALUES ({publicId}, @a_tenant, {kind}, {before}, {after}, {note}, {person}, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        {(declare ? "DECLARE @change int = SCOPE_IDENTITY();" : "SET @change = SCOPE_IDENTITY();")}
        """;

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
