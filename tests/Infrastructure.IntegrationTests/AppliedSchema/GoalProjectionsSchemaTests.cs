using Microsoft.Data.SqlClient;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Goal-projections §6: the versions of the projection assumptions of a Tenant and the projections of an advice record
/// (script 0101).</summary>
[Parallelizable]
public class GoalProjectionsSchemaTests
{
    private const string Tables =
        "N'ProjectionAssumptionVersions', N'ProjectionAssumptionReturns', N'AdviceProjections', N'AdviceProjectionAccounts'";

    /// <summary>What a give keeps, in the order of <see cref="Projection"/>.</summary>
    private const string Kept = "'2026-12-29', 25, @assumptions, 4.5, 2, 3.5, 2.5, 50000, 1, 326000, 2, 26000, 270";

    private const string NotKept = "NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL";

    [Test]
    public void SchemaDirectory_Includes0101Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain("0101_goal_projections.sql");
    }

    [Test]
    public async Task TheFourTables_AreThere_AndEmpty()
    {
        (await RunAsync($"SELECT COUNT(*) FROM sys.tables WHERE [name] IN ({Tables});")).ShouldBe(4);
        (await RunAsync($"""
            SELECT SUM(p.[rows]) FROM sys.partitions p
            JOIN sys.tables t ON t.[object_id] = p.[object_id]
            WHERE t.[name] IN ({Tables});
            """)).ShouldBe(0L);
    }

    /// <summary>§6: each FK column that no key leads with has an index, and every FK is RESTRICT.</summary>
    [Test]
    public async Task EveryForeignKey_IsRestrict_AndItsColumnLeadsAnIndex()
    {
        (await RunAsync($"SELECT COUNT(*) FROM sys.tables WHERE [name] IN ({Tables});")).ShouldBe(4);
        (await RunAsync($"""
            SELECT STRING_AGG(CONCAT(t.[name], N'.', c.[name]), N', ')
            FROM sys.foreign_key_columns fk
            JOIN sys.tables t ON t.[object_id] = fk.[parent_object_id]
            JOIN sys.columns c ON c.[object_id] = fk.[parent_object_id] AND c.[column_id] = fk.[parent_column_id]
            WHERE t.[name] IN ({Tables}) AND c.[name] <> N'TenantId'
              AND NOT EXISTS (
                  SELECT 1 FROM sys.index_columns i
                  WHERE i.[object_id] = c.[object_id] AND i.[column_id] = c.[column_id] AND i.[key_ordinal] = 1);
            """)).ShouldBe(DBNull.Value);
        (await RunAsync($"""
            SELECT COUNT(*) FROM sys.foreign_keys fk
            JOIN sys.tables t ON t.[object_id] = fk.[parent_object_id]
            WHERE t.[name] IN ({Tables}) AND (fk.[delete_referential_action] <> 0 OR fk.[update_referential_action] <> 0);
            """)).ShouldBe(0);
    }

    [TestCase("2, 0, 0, 0")]
    [TestCase("2, 20, 20, 20")]
    [TestCase("2, 2.25, 3.5, 2.5")]
    public async Task AVersionInsideTheChecks_Inserts(string values)
    {
        (await CountAsync($"{World()}{Version(values)}", "ProjectionAssumptionVersions")).ShouldBe(2);
    }

    [TestCase("0, 2, 3.5, 2.5", "CK_ProjectionAssumptionVersions_Number")]
    [TestCase("2, 20.01, 3.5, 2.5", "CK_ProjectionAssumptionVersions_InflationPercent")]
    [TestCase("2, -0.01, 3.5, 2.5", "CK_ProjectionAssumptionVersions_InflationPercent")]
    [TestCase("2, 2, 20.01, 2.5", "CK_ProjectionAssumptionVersions_ContributionGrowthPercent")]
    [TestCase("2, 2, -0.01, 2.5", "CK_ProjectionAssumptionVersions_ContributionGrowthPercent")]
    [TestCase("2, 2, 3.5, 20.01", "CK_ProjectionAssumptionVersions_SpendingReturnPercent")]
    [TestCase("2, 2, 3.5, -0.01", "CK_ProjectionAssumptionVersions_SpendingReturnPercent")]
    public async Task AVersionOutsideTheChecks_Violates(string values, string constraint)
    {
        await ShouldViolate($"{World()}{Version(values)}", 547, constraint);
    }

    [Test]
    public async Task ANumberOfATenant_IsUsedOnce()
    {
        await ShouldViolate($"{World()}{Version("1, 2, 3.5, 2.5")}", 2627, "UQ_ProjectionAssumptionVersions_TenantId_Number");
    }

    [Test]
    public async Task AReturn_IsAPercentage_AndAProfileHasOneInAVersion()
    {
        (await CountAsync($"{World()}{Return(1, "Growth", "0")}{Return(2, "Balanced", "20")}", "ProjectionAssumptionReturns")).ShouldBe(2);
        await ShouldViolate($"{World()}{Return(1, "Growth", "20.01")}", 547, "CK_ProjectionAssumptionReturns_ReturnPercent");
        await ShouldViolate($"{World()}{Return(1, "Growth", "-0.01")}", 547, "CK_ProjectionAssumptionReturns_ReturnPercent");
        await ShouldViolate($"{World()}{Return(-1, "Growth", "4.5")}", 547, "CK_ProjectionAssumptionReturns_Position");
        await ShouldViolate(
            $"{World()}{Return(1, "Growth", "4.5")}{Return(2, "Growth", "5")}", 2627,
            "UQ_ProjectionAssumptionReturns_VersionId_ProfileName");
        await ShouldViolate(
            $"{World()}{Return(1, "Growth", "4.5")}{Return(1, "Balanced", "5")}", 2627, "PK_ProjectionAssumptionReturns");
    }

    [TestCase("NULL, NULL, NULL", NotKept)]
    [TestCase("0, 0, 1", NotKept)]
    [TestCase("50000, 6000, 60", Kept)]
    [TestCase("NULL, 6000, NULL", "'2026-12-29', 1, @assumptions, 0, 0, 0, 0, 0, 0, 0, 0, NULL, NULL")]
    [TestCase("NULL, 6000, NULL", "'2026-12-29', 100, @assumptions, 20, 20, 20, 20, 0, 0, 0, 1, NULL, NULL")]
    [TestCase("NULL, 6000, NULL", "'2026-12-29', 25, @assumptions, 4.5, 2, 3.5, 2.5, 50000, 1, 326000, 3, -74000, NULL")]
    public async Task AProjectionInsideTheChecks_Inserts(string inputs, string kept)
    {
        (await CountAsync($"{World()}{Projection(inputs, kept)}", "AdviceProjections")).ShouldBe(1);
    }

    [TestCase("NULL, NULL, 0", NotKept, "CK_AdviceProjections_SpendingYears")]
    [TestCase("NULL, NULL, 61", NotKept, "CK_AdviceProjections_SpendingYears")]
    [TestCase("-1, NULL, NULL", NotKept, "CK_AdviceProjections_OtherAmount")]
    [TestCase("NULL, -1, NULL", NotKept, "CK_AdviceProjections_ContributionPerYear")]
    [TestCase("1, 1, 25", "'2026-12-29', 0, @assumptions, 4.5, 2, 3.5, 2.5, 50000, 1, 326000, 0, NULL, 270", "CK_AdviceProjections_Years")]
    [TestCase("1, 1, 25", "'2026-12-29', 101, @assumptions, 4.5, 2, 3.5, 2.5, 50000, 1, 326000, 0, NULL, 270", "CK_AdviceProjections_Years")]
    [TestCase("1, 1, 25", "'2026-12-29', 25, @assumptions, 4.5, 2, 3.5, 2.5, -1, 1, 326000, 0, NULL, 270", "CK_AdviceProjections_StartingAmount")]
    [TestCase("1, 1, 25", "'2026-12-29', 25, @assumptions, 4.5, 2, 3.5, 2.5, 50000, 1, 326000, 4, NULL, 270", "CK_AdviceProjections_Comparison")]
    [TestCase("1, 1, 25", "'2026-12-29', 25, @assumptions, 4.5, 2, 3.5, 2.5, 50000, 1, 326000, 2, NULL, 270", "CK_AdviceProjections_Difference")]
    [TestCase("1, 1, 25", "'2026-12-29', 25, @assumptions, 4.5, 2, 3.5, 2.5, 50000, 1, 326000, 0, 5, 270", "CK_AdviceProjections_Difference")]
    [TestCase("1, 1, 25", "'2026-12-29', 25, @assumptions, 4.5, 2, 3.5, 2.5, 50000, 1, 326000, 0, NULL, NULL", "CK_AdviceProjections_Weekly")]
    [TestCase("1, 1, NULL", "'2026-12-29', 25, @assumptions, 4.5, 2, 3.5, 2.5, 50000, 1, 326000, 0, NULL, 270", "CK_AdviceProjections_Weekly")]
    [TestCase("1, 1, NULL", "'2026-12-29', NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL", "CK_AdviceProjections_Kept")]
    [TestCase("1, 1, NULL", "NULL, 25, @assumptions, 4.5, 2, 3.5, 2.5, 50000, 1, 326000, 0, NULL, NULL", "CK_AdviceProjections_Kept")]
    [TestCase("1, 1, NULL", "'2026-12-29', NULL, @assumptions, 4.5, 2, 3.5, 2.5, 50000, 1, 326000, 0, NULL, NULL", "CK_AdviceProjections_Kept")]
    [TestCase("1, 1, NULL", "'2026-12-29', 25, NULL, 4.5, 2, 3.5, 2.5, 50000, 1, 326000, 0, NULL, NULL", "CK_AdviceProjections_Kept")]
    [TestCase("1, 1, NULL", "'2026-12-29', 25, @assumptions, NULL, 2, 3.5, 2.5, 50000, 1, 326000, 0, NULL, NULL", "CK_AdviceProjections_Kept")]
    [TestCase("1, 1, NULL", "'2026-12-29', 25, @assumptions, 4.5, NULL, 3.5, 2.5, 50000, 1, 326000, 0, NULL, NULL", "CK_AdviceProjections_Kept")]
    [TestCase("1, 1, NULL", "'2026-12-29', 25, @assumptions, 4.5, 2, NULL, 2.5, 50000, 1, 326000, 0, NULL, NULL", "CK_AdviceProjections_Kept")]
    [TestCase("1, 1, NULL", "'2026-12-29', 25, @assumptions, 4.5, 2, 3.5, NULL, 50000, 1, 326000, 0, NULL, NULL", "CK_AdviceProjections_Kept")]
    [TestCase("1, 1, NULL", "'2026-12-29', 25, @assumptions, 4.5, 2, 3.5, 2.5, NULL, 1, 326000, 0, NULL, NULL", "CK_AdviceProjections_Kept")]
    [TestCase("1, 1, NULL", "'2026-12-29', 25, @assumptions, 4.5, 2, 3.5, 2.5, 50000, NULL, 326000, 0, NULL, NULL", "CK_AdviceProjections_Kept")]
    [TestCase("1, 1, NULL", "'2026-12-29', 25, @assumptions, 4.5, 2, 3.5, 2.5, 50000, 1, NULL, 0, NULL, NULL", "CK_AdviceProjections_Kept")]
    [TestCase("1, 1, NULL", "'2026-12-29', 25, @assumptions, 4.5, 2, 3.5, 2.5, 50000, 1, 326000, NULL, NULL, NULL", "CK_AdviceProjections_Kept")]
    public async Task AProjectionOutsideTheChecks_Violates(string inputs, string kept, string constraint)
    {
        await ShouldViolate($"{World()}{Projection(inputs, kept)}", 547, constraint);
    }

    [Test]
    public async Task ARecordNamesAGoalOnce_AndACurrencyOfTheCatalog()
    {
        const string inputs = "NULL, NULL, NULL";
        (await CountAsync(
            $"{World()}{Projection(inputs, NotKept)}{Projection(inputs, NotKept, 1, "@other")}", "AdviceProjections")).ShouldBe(2);
        await ShouldViolate(
            $"{World()}{Projection(inputs, NotKept)}{Projection(inputs, NotKept, 1)}", 2627, "UQ_AdviceProjections_AdviceRecordId_GoalId");
        await ShouldViolate(
            $"{World()}{Projection(inputs, NotKept)}{Projection(inputs, NotKept, 0, "@other")}", 2627,
            "UQ_AdviceProjections_AdviceRecordId_Position");
        await ShouldViolate($"{World()}{Projection(inputs, NotKept, -1)}", 547, "CK_AdviceProjections_Position");
        await ShouldViolate(
            $"{World()}{Projection(inputs, NotKept, currency: "XXX")}", 547, "FK_AdviceProjections_Currencies_CurrencyCode");
    }

    [Test]
    public async Task ARecordCountsAnAccountOnce_AndItsValueIsKeptWithWhetherItIsWhole()
    {
        const string inputs = "NULL, NULL, NULL";
        var two = $"{World()}{Projection(inputs, NotKept)}DECLARE @first int = SCOPE_IDENTITY();\n"
                  + $"{Projection(inputs, NotKept, 1, "@other")}DECLARE @second int = SCOPE_IDENTITY();\n";

        (await CountAsync($"{two}{Account("@first", "NULL, NULL")}", "AdviceProjectionAccounts")).ShouldBe(1);
        (await CountAsync($"{two}{Account("@first", "-5, 0")}", "AdviceProjectionAccounts")).ShouldBe(1);
        await ShouldViolate($"{two}{Account("@first", "5, NULL")}", 547, "CK_AdviceProjectionAccounts_Kept");
        await ShouldViolate($"{two}{Account("@first", "NULL, 1")}", 547, "CK_AdviceProjectionAccounts_Kept");
        await ShouldViolate(
            $"{two}{Account("@first", "NULL, NULL")}{Account("@second", "NULL, NULL")}", 2627,
            "UQ_AdviceProjectionAccounts_AdviceRecordId_AccountId");
    }

    /// <summary>A tenant with version 1 of its assumptions (<c>@assumptions</c>), two goals (<c>@goal</c>, <c>@other</c>) and an
    /// advice record in preparation (<c>@record</c>).</summary>
    private static string World() => ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12]) + Version("1, 2, 3.5, 2.5") + """
        DECLARE @assumptions int = SCOPE_IDENTITY();
        INSERT INTO [FactFinds] ([TenantId], [CustomerId], [Created], [CreatedBy])
        VALUES (@a_tenant, @a_customer, SYSDATETIMEOFFSET(), N'test');
        DECLARE @factfind int = SCOPE_IDENTITY();
        INSERT INTO [FactFindGoals] ([PublicId], [TenantId], [FactFindId], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @factfind, SYSDATETIMEOFFSET(), N'test');
        DECLARE @goal int = SCOPE_IDENTITY();
        INSERT INTO [FactFindGoals] ([PublicId], [TenantId], [FactFindId], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @factfind, SYSDATETIMEOFFSET(), N'test');
        DECLARE @other int = SCOPE_IDENTITY();
        INSERT INTO [AdviceRecords]
            ([PublicId], [TenantId], [CustomerId], [Status], [Title], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_customer, 0, N'Savings', @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @record int = SCOPE_IDENTITY();

        """;

    /// <summary>A version: the number, inflation, the growth of what is added and the return while a sum is spent.</summary>
    private static string Version(string values) => $"""
        INSERT INTO [ProjectionAssumptionVersions]
            ([TenantId], [Created], [CreatedBy], [Number], [InflationPercent], [ContributionGrowthPercent], [SpendingReturnPercent])
        VALUES (@a_tenant, SYSDATETIMEOFFSET(), N'test', {values});

        """;

    private static string Return(int position, string profile, string percent) => $"""
        INSERT INTO [ProjectionAssumptionReturns] ([VersionId], [Position], [TenantId], [ProfileName], [ReturnPercent])
        VALUES (@assumptions, {position}, @a_tenant, N'{profile}', {percent});

        """;

    /// <summary>A projection: the other money, what is added and the years of spending, then what a give keeps.</summary>
    private static string Projection(
        string inputs, string kept, int position = 0, string goal = "@goal", string currency = "NZD") => $"""
        INSERT INTO [AdviceProjections]
            ([TenantId], [AdviceRecordId], [Position], [GoalId], [CurrencyCode], [ReturnProfile], [Created], [CreatedBy],
             [OtherAmount], [ContributionPerYear], [SpendingYears],
             [AsOf], [Years], [AssumptionsVersionId], [ReturnPercent], [InflationPercent], [ContributionGrowthPercent],
             [SpendingReturnPercent], [StartingAmount], [StartingComplete], [Projected], [Comparison], [Difference], [Weekly])
        VALUES (@a_tenant, @record, {position}, {goal}, '{currency}', N'Growth', SYSDATETIMEOFFSET(), N'test',
                {inputs},
                {kept});

        """;

    /// <summary>An account that a projection counts: its value and whether the valuation was complete.</summary>
    private static string Account(string projection, string kept) => $"""
        INSERT INTO [AdviceProjectionAccounts] ([ProjectionId], [AccountId], [TenantId], [AdviceRecordId], [Value], [Complete])
        VALUES ({projection}, @a_brokerage, @a_tenant, @record, {kept});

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
