using Microsoft.Data.SqlClient;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Cost-on-a-past-day §6.1: the cost of the day on a stored valuation line (script 0066).</summary>
[Parallelizable]
public class StoredValuationCostSchemaTests
{
    private const string Script = "0066_stored_valuation_cost.sql";

    [Test]
    public void SchemaDirectory_Includes0066Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task TheFiveColumns_HaveTheirTypes()
    {
        var rows = await ScratchSchemaDatabase.ReadAsync(SchemaDatabaseSetup.ConnectionString, """
            SELECT c.[name], t.[name], c.[precision], c.[scale], c.[max_length], c.[is_nullable]
            FROM sys.columns c JOIN sys.types t ON t.[user_type_id] = c.[user_type_id]
            WHERE c.[object_id] = OBJECT_ID(N'StoredValuationLines')
              AND c.[name] IN (N'CostStatus', N'Cost', N'CostCurrency', N'AverageCost', N'UnrealisedGain')
            ORDER BY c.[column_id]
            """);

        rows.Select(row => ((string)row[0], (string)row[1], Convert.ToInt32(row[2]), Convert.ToInt32(row[3]), (bool)row[5]))
            .ShouldBe([
                ("CostStatus", "int", 10, 0, false),
                ("Cost", "decimal", 18, 4, true),
                ("CostCurrency", "char", 0, 0, true),
                ("AverageCost", "decimal", 18, 8, true),
                ("UnrealisedGain", "decimal", 18, 4, true)
            ]);
        Convert.ToInt32(rows.Single(row => (string)row[0] == "CostCurrency")[4]).ShouldBe(3);
    }

    [Test]
    public async Task ALineThatNamesNoCost_IsNotRecorded()
    {
        (await RunAsync($"""
            {World()}
            {InsertLine("NULL", "NULL", "NULL", "NULL", marketValue: true, status: null)}
            SELECT [CostStatus] FROM [StoredValuationLines] WHERE [Id] = SCOPE_IDENTITY();
            """)).ShouldBe(2);
    }

    [TestCase("0", "1768", "'USD'", "6.8", "312", true)]
    [TestCase("0", "1768", "'USD'", "6.8", "NULL", false)]
    [TestCase("0", "0", "'USD'", "0", "2080", true)]
    [TestCase("1", "NULL", "NULL", "NULL", "NULL", true)]
    [TestCase("2", "NULL", "NULL", "NULL", "NULL", true)]
    public async Task ALineWithTheFiguresOfItsStatus_Inserts(
        string status, string cost, string currency, string average, string gain, bool marketValue)
    {
        (await RunAsync($"""
            {World()}
            {InsertLine(cost, currency, average, gain, marketValue, status)}
            SELECT [CostStatus] FROM [StoredValuationLines] WHERE [Id] = SCOPE_IDENTITY();
            """)).ShouldBe(int.Parse(status));
    }

    [TestCase("3", "NULL", "NULL", "NULL", "NULL", true, "CK_StoredValuationLines_CostStatus")]
    [TestCase("0", "NULL", "NULL", "NULL", "NULL", true, "CK_StoredValuationLines_CostFigures")]
    [TestCase("0", "1768", "NULL", "6.8", "312", true, "CK_StoredValuationLines_CostFigures")]
    [TestCase("1", "1768", "'USD'", "6.8", "312", true, "CK_StoredValuationLines_CostFigures")]
    [TestCase("2", "1768", "'USD'", "6.8", "312", true, "CK_StoredValuationLines_CostFigures")]
    [TestCase("0", "-1", "'USD'", "0", "2081", true, "CK_StoredValuationLines_Cost")]
    [TestCase("0", "1768", "'USD'", "6.8", "300", true, "CK_StoredValuationLines_UnrealisedGain")]
    [TestCase("0", "1768", "'USD'", "6.8", "NULL", true, "CK_StoredValuationLines_UnrealisedGain")]
    [TestCase("0", "1768", "'USD'", "6.8", "312", false, "CK_StoredValuationLines_UnrealisedGain")]
    [TestCase("1", "NULL", "NULL", "NULL", "312", true, "CK_StoredValuationLines_UnrealisedGain")]
    public async Task ALineOutsideTheChecks_Violates(
        string status, string cost, string currency, string average, string gain, bool marketValue, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {InsertLine(cost, currency, average, gain, marketValue, status)}
            """));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    [Test]
    public async Task TheCostCurrency_IsACurrency()
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {InsertLine("1768", "'QQQ'", "6.8", "312", marketValue: true, status: "0")}
            """));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain("FK_StoredValuationLines_Currencies_CostCurrency");
    }

    [Test]
    public async Task Script0066_KeepsTheLinesThatExist_AndRunsAgainWithNoChange()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("StoredValuationCostApply");
        await db.ApplyBeforeAsync(Script);
        (await db.ReadAsync("SELECT COL_LENGTH(N'StoredValuationLines', N'CostStatus')")).Single()
            .ShouldAllBe(value => value is DBNull);
        await db.ExecuteAsync($"""
            {World()}
            {InsertLine(null, null, null, null, marketValue: true, status: null)}
            """);

        await db.ApplyAllAsync();
        await db.ApplyAllAsync();

        (await db.ReadAsync("SELECT [CostStatus], [Cost], [CostCurrency], [AverageCost], [UnrealisedGain], [Value] FROM [StoredValuationLines]"))
            .Single().ShouldBe(new object[] { 2, DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value, 2080m });
        (await db.ReadAsync("""
            SELECT COUNT(*) FROM sys.check_constraints
            WHERE [parent_object_id] = OBJECT_ID(N'StoredValuationLines')
              AND [name] IN (N'CK_StoredValuationLines_CostStatus', N'CK_StoredValuationLines_Cost',
                             N'CK_StoredValuationLines_CostFigures', N'CK_StoredValuationLines_UnrealisedGain')
            """)).Single().Select(Convert.ToInt32).ShouldBe([4]);
    }

    /// <summary>
    /// A tenant (<c>@a_*</c> from <see cref="ScratchSchemaDatabase.TenantRows"/>) whose brokerage account is Custodial,
    /// with a run and a stored valuation <c>@valuation</c> of one day.
    /// </summary>
    private static string World()
    {
        var code = Guid.NewGuid().ToString("N")[..12];
        return $"""
            {ScratchSchemaDatabase.TenantRows("a", code)}
            UPDATE [Accounts] SET [CustodyMode] = 1, [DepositReference] = UPPER(LEFT(N'{code}', 9)) WHERE [Id] = @a_brokerage;
            INSERT INTO [ValuationRuns]
                ([PublicId], [TenantId], [ThroughDate], [Trigger], [RanByUserId], [StartedAt], [AccountsProcessed], [AccountsFailed],
                 [DaysValued], [DaysIncomplete], [Created], [CreatedBy], [LastModified])
            VALUES (NEWID(), @a_tenant, '2026-03-27', 0, NULL, SYSDATETIMEOFFSET(), 0, 0, 0, 0, SYSDATETIMEOFFSET(), N'test',
                    SYSDATETIMEOFFSET());
            DECLARE @run int = SCOPE_IDENTITY();
            INSERT INTO [StoredValuations]
                ([TenantId], [AccountId], [ValuationDate], [Currency], [Cash], [HoldingsValue], [Total], [Complete], [UnvaluedCount],
                 [ValuationRunId], [ValuedAt])
            VALUES (@a_tenant, @a_brokerage, '2026-03-25', 'USD', 0, 0, 0, 0, 1, @run, SYSDATETIMEOFFSET());
            DECLARE @valuation bigint = SCOPE_IDENTITY();
            """;
    }

    /// <summary>
    /// A line of <c>@valuation</c>: 260 at 8.00 USD, a market value of 2,080 when <paramref name="marketValue"/> (the
    /// line is then <c>Valued</c>), else <c>NoPrice</c>. <paramref name="status"/> <c>null</c> names none of the cost
    /// columns.
    /// </summary>
    private static string InsertLine(string? cost, string? currency, string? average, string? gain, bool marketValue, string? status)
    {
        var line = marketValue
            ? "0, 8, 'USD', '2026-03-25', N'EODHD', 2080, 2080"
            : "1, NULL, NULL, NULL, NULL, NULL, NULL";
        var columns = status is null ? "" : ", [CostStatus], [Cost], [CostCurrency], [AverageCost], [UnrealisedGain]";
        var values = status is null ? "" : $", {status}, {cost}, {currency}, {average}, {gain}";
        return $"""
            INSERT INTO [StoredValuationLines]
                ([TenantId], [StoredValuationId], [InstrumentId], [Quantity], [LedgerQuantity], [Status],
                 [PriceAmount], [PriceCurrency], [PriceDate], [PriceSource], [MarketValue], [Value]{columns})
            VALUES (@a_tenant, @valuation, @a_instrument, 260, 260, {line}{values});
            """;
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
