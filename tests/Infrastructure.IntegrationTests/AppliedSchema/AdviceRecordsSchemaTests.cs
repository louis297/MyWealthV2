using Microsoft.Data.SqlClient;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Advice-records §6: the four tables of an advice record and the mark on a fact find version (script 0097). The two
/// tables of its projections are script 0101 (goal-projections §6), and the three of the review of advice script 0102
/// (advice-review §6).</summary>
[Parallelizable]
public class AdviceRecordsSchemaTests
{
    private const string Script = "0097_advice_records.sql";

    /// <summary>What a give sets, in the order of <see cref="Record"/>.</summary>
    private const string Given =
        "'2026-12-29', 3, SYSDATETIMEOFFSET(), @a_adviser, N'Adviser', @a_adviser, N'Adviser', N'{}'";

    private const string NotGiven = "NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL";

    private const string Withdrawn = "@a_adviser, N'Adviser', SYSDATETIMEOFFSET(), N'Twice.'";

    private const string NotWithdrawn = "NULL, NULL, NULL, NULL";

    private const string Scope = "N'An investment plan.', '2026-12-23'";

    private const string NoScope = "NULL, NULL";

    [Test]
    public void SchemaDirectory_Includes0097Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task TheFourTables_AreThere()
    {
        (await RunAsync("""
            SELECT COUNT(*) FROM sys.tables
            WHERE [name] IN (N'AdviceRecords', N'AdviceRecommendations', N'AdviceRecommendationGoals', N'AdviceDecisions');
            """)).ShouldBe(4);
    }

    /// <summary>§6: each FK column that no key leads with has an index. A composite tenant key is served by an index on its
    /// second column.</summary>
    [Test]
    public async Task EveryForeignKeyColumnOfTheTables_LeadsAnIndex()
    {
        (await RunAsync("SELECT COUNT(*) FROM sys.tables WHERE [name] LIKE N'Advice%';")).ShouldBe(9);
        (await RunAsync("""
            SELECT STRING_AGG(CONCAT(t.[name], N'.', c.[name]), N', ')
            FROM sys.foreign_key_columns fk
            JOIN sys.tables t ON t.[object_id] = fk.[parent_object_id]
            JOIN sys.columns c ON c.[object_id] = fk.[parent_object_id] AND c.[column_id] = fk.[parent_column_id]
            WHERE t.[name] LIKE N'Advice%' AND c.[name] <> N'TenantId'
              AND NOT EXISTS (
                  SELECT 1 FROM sys.index_columns i
                  WHERE i.[object_id] = c.[object_id] AND i.[column_id] = c.[column_id] AND i.[key_ordinal] = 1);
            """)).ShouldBe(DBNull.Value);
    }

    [Test]
    public async Task KeptAt_IsNull_UntilAnAdviceRecordRestsOnTheVersion()
    {
        (await RunAsync("SELECT COUNT(*) FROM sys.columns WHERE [name] = N'KeptAt' AND [object_id] = OBJECT_ID(N'FactFindVersions');"))
            .ShouldBe(1);
        (await RunAsync($"""
            {World()}
            INSERT INTO [FactFinds] ([TenantId], [CustomerId], [Created], [CreatedBy])
            VALUES (@a_tenant, @a_customer, SYSDATETIMEOFFSET(), N'test');
            INSERT INTO [FactFindVersions] ([TenantId], [FactFindId], [Number], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy])
            VALUES (@a_tenant, SCOPE_IDENTITY(), 1, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            EXEC sp_executesql N'SELECT COUNT(*) FROM [FactFindVersions] WHERE [TenantId] = @t AND [KeptAt] IS NULL', N'@t int', @t = @a_tenant;
            """)).ShouldBe(1);
    }

    [TestCase(0, NoScope, NotGiven, NotWithdrawn)]
    [TestCase(0, Scope, NotGiven, NotWithdrawn)]
    [TestCase(0, "NULL, '2026-12-23'", NotGiven, NotWithdrawn)]
    [TestCase(1, Scope, Given, NotWithdrawn)]
    [TestCase(1, "N'A plan.', '2026-12-29'", Given, NotWithdrawn)]
    [TestCase(2, Scope, Given, Withdrawn)]
    public async Task ARecordInsideTheChecks_Inserts(int status, string scope, string given, string withdrawal)
    {
        (await CountAsync(World() + Record(status, scope, given, withdrawal), "AdviceRecords")).ShouldBe(1);
    }

    [TestCase(3, Scope, Given, Withdrawn, "CK_AdviceRecords_Status")]
    [TestCase(0, Scope, Given, NotWithdrawn, "CK_AdviceRecords_Given")]
    [TestCase(1, Scope, NotGiven, NotWithdrawn, "CK_AdviceRecords_Given")]
    [TestCase(0, Scope, "'2026-12-29', NULL, NULL, NULL, NULL, NULL, NULL, NULL", NotWithdrawn, "CK_AdviceRecords_Given")]
    [TestCase(1, Scope, "NULL, 3, SYSDATETIMEOFFSET(), @a_adviser, N'A', @a_adviser, N'A', N'{}'", NotWithdrawn, "CK_AdviceRecords_Given")]
    [TestCase(1, Scope, "'2026-12-29', NULL, SYSDATETIMEOFFSET(), @a_adviser, N'A', @a_adviser, N'A', N'{}'", NotWithdrawn, "CK_AdviceRecords_Given")]
    [TestCase(1, Scope, "'2026-12-29', 3, NULL, @a_adviser, N'A', @a_adviser, N'A', N'{}'", NotWithdrawn, "CK_AdviceRecords_Given")]
    [TestCase(1, Scope, "'2026-12-29', 3, SYSDATETIMEOFFSET(), NULL, N'A', @a_adviser, N'A', N'{}'", NotWithdrawn, "CK_AdviceRecords_Given")]
    [TestCase(1, Scope, "'2026-12-29', 3, SYSDATETIMEOFFSET(), @a_adviser, NULL, @a_adviser, N'A', N'{}'", NotWithdrawn, "CK_AdviceRecords_Given")]
    [TestCase(1, Scope, "'2026-12-29', 3, SYSDATETIMEOFFSET(), @a_adviser, N'A', NULL, N'A', N'{}'", NotWithdrawn, "CK_AdviceRecords_Given")]
    [TestCase(1, Scope, "'2026-12-29', 3, SYSDATETIMEOFFSET(), @a_adviser, N'A', @a_adviser, NULL, N'{}'", NotWithdrawn, "CK_AdviceRecords_Given")]
    [TestCase(1, Scope, "'2026-12-29', 3, SYSDATETIMEOFFSET(), @a_adviser, N'A', @a_adviser, N'A', NULL", NotWithdrawn, "CK_AdviceRecords_Given")]
    [TestCase(1, Scope, "'2026-12-29', 6, SYSDATETIMEOFFSET(), @a_adviser, N'A', @a_adviser, N'A', N'{}'", NotWithdrawn, "CK_AdviceRecords_GivenChannel")]
    [TestCase(1, NoScope, Given, NotWithdrawn, "CK_AdviceRecords_Scope")]
    [TestCase(1, "NULL, '2026-12-23'", Given, NotWithdrawn, "CK_AdviceRecords_Scope")]
    [TestCase(1, "N'A plan.', NULL", Given, NotWithdrawn, "CK_AdviceRecords_Scope")]
    [TestCase(1, "N'A plan.', '2026-12-30'", Given, NotWithdrawn, "CK_AdviceRecords_Scope")]
    [TestCase(2, Scope, Given, NotWithdrawn, "CK_AdviceRecords_Withdrawal")]
    [TestCase(1, Scope, Given, Withdrawn, "CK_AdviceRecords_Withdrawal")]
    [TestCase(0, Scope, NotGiven, Withdrawn, "CK_AdviceRecords_Withdrawal")]
    [TestCase(2, Scope, Given, "@a_adviser, N'Adviser', SYSDATETIMEOFFSET(), NULL", "CK_AdviceRecords_Withdrawal")]
    public async Task ARecordOutsideTheChecks_Violates(
        int status, string scope, string given, string withdrawal, string constraint)
    {
        await ShouldViolate(World() + Record(status, scope, given, withdrawal), 547, constraint);
    }

    [TestCase("[ProfileName] = N'Growth'", "CK_AdviceRecords_Profile")]
    [TestCase("[AssessmentId] = 1", "CK_AdviceRecords_Profile")]
    [TestCase("[ChangeFromEarlier] = N'Less in shares.'", "CK_AdviceRecords_ChangeFromEarlier")]
    [TestCase("[ReplacesAdviceRecordId] = [Id]", "CK_AdviceRecords_Replaces")]
    public async Task AGivenRecordChangedOutsideTheChecks_Violates(string change, string constraint)
    {
        await ShouldViolate(
            $"{World()}{Record(1, Scope, Given, NotWithdrawn)}UPDATE [AdviceRecords] SET {change} WHERE [Id] = @record;",
            547,
            constraint);
    }

    [TestCase("NULL, 0, @a_portfolio, NULL, NULL")]
    [TestCase("@a_brokerage, 0, @a_portfolio, NULL, NULL")]
    [TestCase("@a_brokerage, 1, NULL, NULL, NULL")]
    [TestCase("@a_brokerage, 1, @a_portfolio, 1, N'{}'")]
    [TestCase("@a_brokerage, 2, @a_portfolio, 3, N'{}'")]
    [TestCase("@a_brokerage, 3, NULL, NULL, NULL")]
    public async Task ARecommendationInsideTheChecks_Inserts(string values)
    {
        (await CountAsync($"{World()}{InPreparation()}{Recommendation(values)}", "AdviceRecommendations")).ShouldBe(1);
    }

    [TestCase("@a_brokerage, 4, @a_portfolio, NULL, NULL", "CK_AdviceRecommendations_Action")]
    [TestCase("@a_brokerage, 0, NULL, NULL, NULL", "CK_AdviceRecommendations_Portfolio")]
    [TestCase("@a_brokerage, 2, NULL, NULL, NULL", "CK_AdviceRecommendations_Portfolio")]
    [TestCase("NULL, 1, NULL, NULL, NULL", "CK_AdviceRecommendations_NewAccount")]
    [TestCase("@a_brokerage, 0, @a_portfolio, 4, N'{}'", "CK_AdviceRecommendations_ProfileMatch")]
    [TestCase("@a_brokerage, 0, @a_portfolio, NULL, N'{}'", "CK_AdviceRecommendations_PortfolioJson")]
    [TestCase("@a_brokerage, 0, @a_portfolio, 0, NULL", "CK_AdviceRecommendations_PortfolioJson")]
    public async Task ARecommendationOutsideTheChecks_Violates(string values, string constraint)
    {
        await ShouldViolate($"{World()}{InPreparation()}{Recommendation(values)}", 547, constraint);
    }

    [Test]
    public async Task ARecordNamesAnAccountOnce_AndANewAccountAsOftenAsItLikes()
    {
        const string named = "@a_brokerage, 1, NULL, NULL, NULL";
        const string forNew = "NULL, 0, @a_portfolio, NULL, NULL";

        await ShouldViolate(
            $"{World()}{InPreparation()}{Recommendation(named)}{Recommendation(named, 1)}",
            2601,
            "UX_AdviceRecommendations_AdviceRecordId_AccountId");
        await ShouldViolate(
            $"{World()}{InPreparation()}{Recommendation(forNew)}{Recommendation(forNew)}",
            2627,
            "UQ_AdviceRecommendations_AdviceRecordId_Position");
        await ShouldViolate($"{World()}{InPreparation()}{Recommendation(forNew, -1)}", 547, "CK_AdviceRecommendations_Position");
        (await CountAsync(
            $"{World()}{InPreparation()}{Recommendation(forNew)}{Recommendation(forNew, 1)}{Recommendation(named, 2)}",
            "AdviceRecommendations")).ShouldBe(3);
    }

    [TestCase("0, 0, NULL")]
    [TestCase("1, 5, N'Later.'")]
    [TestCase("2, 1, N'The first part.'")]
    public async Task ADecisionInsideTheChecks_Inserts(string values)
    {
        (await CountAsync($"{World()}{Record(1, Scope, Given, NotWithdrawn)}{Decision(values)}", "AdviceDecisions")).ShouldBe(1);
    }

    [TestCase("3, 0, NULL", "CK_AdviceDecisions_Outcome")]
    [TestCase("0, 6, NULL", "CK_AdviceDecisions_Channel")]
    [TestCase("2, 0, NULL", "CK_AdviceDecisions_Note")]
    public async Task ADecisionOutsideTheChecks_Violates(string values, string constraint)
    {
        await ShouldViolate($"{World()}{Record(1, Scope, Given, NotWithdrawn)}{Decision(values)}", 547, constraint);
    }

    private static string World() => ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12]);

    private static string InPreparation() => Record(0, NoScope, NotGiven, NotWithdrawn);

    /// <summary>An advice record in <c>@record</c>.</summary>
    private static string Record(int status, string scope, string given, string withdrawal) => $"""
        INSERT INTO [AdviceRecords]
            ([PublicId], [TenantId], [CustomerId], [Status], [Title], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy],
             [ScopeText], [ScopeExplainedOn],
             [GivenOn], [GivenChannel], [GivenAt], [GivenByUserId], [GivenByName], [AdviserUserId], [AdviserName], [NetWorthJson],
             [WithdrawnByUserId], [WithdrawnByName], [WithdrawnAt], [WithdrawalNote])
        VALUES (NEWID(), @a_tenant, @a_customer, {status}, N'Savings', @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test',
                {scope},
                {given},
                {withdrawal});
        DECLARE @record int = SCOPE_IDENTITY();

        """;

    /// <summary>A recommendation: the account, the action, the portfolio, the profile match and the portfolio as it was.</summary>
    private static string Recommendation(string values, int position = 0) => $"""
        INSERT INTO [AdviceRecommendations]
            ([PublicId], [TenantId], [AdviceRecordId], [Position], [Created], [CreatedBy],
             [AccountId], [Action], [PortfolioId], [ProfileMatch], [PortfolioJson])
        VALUES (NEWID(), @a_tenant, @record, {position}, SYSDATETIMEOFFSET(), N'test', {values});

        """;

    /// <summary>A decision: the outcome, the channel and the note.</summary>
    private static string Decision(string values) => $"""
        INSERT INTO [AdviceDecisions]
            ([TenantId], [AdviceRecordId], [DecidedOn], [Understanding], [RecordedByUserId], [RecordedByName], [RecordedAt],
             [Created], [CreatedBy], [Outcome], [Channel], [Note])
        VALUES (@a_tenant, @record, '2026-12-31', N'In their own words.', @a_adviser, N'Adviser', SYSDATETIMEOFFSET(),
                SYSDATETIMEOFFSET(), N'test', {values});

        """;

    private static async Task ShouldViolate(string statement, int number, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(statement));

        exception.Message.ShouldContain(constraint);
        exception.Number.ShouldBe(number);
    }

    /// <summary>How many rows of <paramref name="table"/> the tenant of <paramref name="statement"/> has after it.</summary>
    private static async Task<object?> CountAsync(string statement, string table)
    {
        (await RunAsync($"SELECT COUNT(*) FROM sys.tables WHERE [name] = N'{table}';")).ShouldBe(1);
        return await RunAsync($"{statement} SELECT COUNT(*) FROM [{table}] WHERE [TenantId] = @a_tenant;");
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
