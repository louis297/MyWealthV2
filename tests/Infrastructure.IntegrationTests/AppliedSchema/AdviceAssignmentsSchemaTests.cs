using Microsoft.Data.SqlClient;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Advice-assignments §6: the removal and the advice lines of an assignment, the advice settings of a Tenant and the
/// advice record of an order (script 0098).</summary>
[Parallelizable]
public class AdviceAssignmentsSchemaTests
{
    private const string Script = "0098_advice_assignments.sql";

    [Test]
    public void SchemaDirectory_Includes0098Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [TestCase("AccountPortfolioAssignments", "RemovedAt")]
    [TestCase("AccountPortfolioAssignments", "RemovedBy")]
    [TestCase("AccountPortfolioAssignments", "RemovalKind")]
    [TestCase("Orders", "AdviceRecordId")]
    public async Task ANewColumnOfAnExistingTable_MayBeNull(string table, string column)
    {
        (await RunAsync(
            $"SELECT [is_nullable] FROM sys.columns WHERE [object_id] = OBJECT_ID(N'{table}') AND [name] = N'{column}';"))
            .ShouldBe(true);
    }

    [TestCase("AssignmentAdviceLinks", "AssignmentId")]
    [TestCase("AssignmentAdviceLinks", "RecommendationId")]
    [TestCase("AssignmentAdviceLinks", "LinkedByUserId")]
    [TestCase("Orders", "AdviceRecordId")]
    public async Task ANewForeignKeyColumn_LeadsAnIndex(string table, string column)
    {
        (await RunAsync($"""
            SELECT COUNT(*)
            FROM sys.index_columns i
            JOIN sys.columns c ON c.[object_id] = i.[object_id] AND c.[column_id] = i.[column_id]
            WHERE i.[object_id] = OBJECT_ID(N'{table}') AND c.[name] = N'{column}' AND i.[key_ordinal] = 1;
            """)).ShouldBe(1);
    }

    [TestCase(0, "NULL, NULL, NULL", TestName = "AnActiveAssignment")]
    [TestCase(1, "NULL, NULL, NULL", TestName = "AnAssignmentRemovedBeforeTheScript")]
    [TestCase(1, "SYSDATETIMEOFFSET(), N'someone', 0", TestName = "AnAssignmentUnassigned")]
    [TestCase(1, "SYSDATETIMEOFFSET(), N'someone', 1", TestName = "AnAssignmentReplaced")]
    [TestCase(1, "SYSDATETIMEOFFSET(), N'someone', 2", TestName = "AnAssignmentOfADisabledPortfolio")]
    public async Task AnAssignmentInsideTheChecks_Inserts(int status, string removal)
    {
        await ColumnsAreThereAsync("AccountPortfolioAssignments", "RemovedAt");

        (await RunAsync(
            $"{World()}{Assignment(status, removal)}SELECT COUNT(*) FROM [AccountPortfolioAssignments] WHERE [TenantId] = @a_tenant;"))
            .ShouldBe(1);
    }

    [TestCase(1, "SYSDATETIMEOFFSET(), N'someone', NULL", "CK_AccountPortfolioAssignments_Removal")]
    [TestCase(1, "NULL, N'someone', 0", "CK_AccountPortfolioAssignments_Removal")]
    [TestCase(0, "SYSDATETIMEOFFSET(), N'someone', 0", "CK_AccountPortfolioAssignments_Removal")]
    [TestCase(1, "SYSDATETIMEOFFSET(), N'someone', 3", "CK_AccountPortfolioAssignments_RemovalKind")]
    public async Task AnAssignmentOutsideTheChecks_Violates(int status, string removal, string constraint)
    {
        await ShouldViolate(World() + Assignment(status, removal), constraint);
    }

    [TestCase("@recommendation, NULL")]
    [TestCase("NULL, N'The customer asked for no advice.'")]
    [TestCase("@recommendation, N'The customer chose another portfolio.'")]
    public async Task ALineWithARecommendationOrANote_Inserts(string values)
    {
        (await RunAsync("SELECT COUNT(*) FROM sys.tables WHERE [name] = N'AssignmentAdviceLinks';")).ShouldBe(1);

        (await RunAsync(
            $"{World()}{Advice()}{Assignment()}{Line(values)}SELECT COUNT(*) FROM [AssignmentAdviceLinks] WHERE [TenantId] = @a_tenant;"))
            .ShouldBe(1);
    }

    [Test]
    public async Task ALineWithNeither_Violates()
    {
        await ShouldViolate($"{World()}{Advice()}{Assignment()}{Line("NULL, NULL")}", "CK_AssignmentAdviceLinks_Line");
    }

    [Test]
    public async Task ALineOfAnotherTenantThanItsAssignment_Violates()
    {
        await ShouldViolate(
            $"{World()}{Other()}{Assignment()}{Line("NULL, N'A note.'", tenant: "@b_tenant", linkedBy: "@b_adviser")}",
            "FK_AssignmentAdviceLinks_AccountPortfolioAssignments_TenantId_AssignmentId");
    }

    [Test]
    public async Task ATenant_StartsWithTheSettingOff_And12Months()
    {
        await ColumnsAreThereAsync("Tenants", "AssignmentNeedsAdvice");

        (await RunAsync($"""
            {World()}
            SELECT COUNT(*) FROM [Tenants] WHERE [Id] = @a_tenant AND [AssignmentNeedsAdvice] = 0 AND [AdviceMonths] = 12;
            """)).ShouldBe(1);
    }

    [TestCase(1)]
    [TestCase(120)]
    public async Task AdviceMonths_FromOneTo120_AreKept(int months)
    {
        await ColumnsAreThereAsync("Tenants", "AdviceMonths");

        (await RunAsync($"""
            {World()}
            UPDATE [Tenants] SET [AdviceMonths] = {months} WHERE [Id] = @a_tenant;
            SELECT [AdviceMonths] FROM [Tenants] WHERE [Id] = @a_tenant;
            """)).ShouldBe(months);
    }

    [TestCase(0)]
    [TestCase(121)]
    public async Task AdviceMonths_OutsideTheirRange_Violate(int months)
    {
        await ShouldViolate(
            $"{World()}UPDATE [Tenants] SET [AdviceMonths] = {months} WHERE [Id] = @a_tenant;", "CK_Tenants_AdviceMonths");
    }

    [Test]
    public async Task AnOrder_NamesAnAdviceRecordOfItsTenant_AndNoOther()
    {
        await ColumnsAreThereAsync("Orders", "AdviceRecordId");

        (await RunAsync(
            $"{World()}{Advice()}{Order("@record")}SELECT COUNT(*) FROM [Orders] WHERE [AdviceRecordId] = @record;")).ShouldBe(1);
        await ShouldViolate(
            $"{World()}{Other()}{Advice("b")}{Order("@record")}", "FK_Orders_AdviceRecords_TenantId_AdviceRecordId");
    }

    private static string World() => ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12]);

    private static string Other() => ScratchSchemaDatabase.TenantRows("b", Guid.NewGuid().ToString("N")[..12]);

    /// <summary>An assignment in <c>@assignment</c>: its status, then when it ended, who ended it and how.</summary>
    private static string Assignment(int status = 0, string removal = "NULL, NULL, NULL") => $"""
        INSERT INTO [AccountPortfolioAssignments]
            ([PublicId], [TenantId], [AccountId], [PortfolioId], [AssignedAt], [AssignedBy], [Created], [CreatedBy],
             [Status], [RemovedAt], [RemovedBy], [RemovalKind])
        VALUES (NEWID(), @a_tenant, @a_brokerage, @a_portfolio, SYSDATETIMEOFFSET(), N'test', SYSDATETIMEOFFSET(), N'test',
                {status}, {removal});
        DECLARE @assignment int = SCOPE_IDENTITY();

        """;

    /// <summary>An advice record in preparation in <c>@record</c> with one recommendation in <c>@recommendation</c>.</summary>
    private static string Advice(string prefix = "a") => $"""
        INSERT INTO [AdviceRecords]
            ([PublicId], [TenantId], [CustomerId], [Status], [Title], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @{prefix}_tenant, @{prefix}_customer, 0, N'Savings', @{prefix}_adviser, SYSDATETIMEOFFSET(),
                SYSDATETIMEOFFSET(), N'test');
        DECLARE @record int = SCOPE_IDENTITY();
        INSERT INTO [AdviceRecommendations]
            ([PublicId], [TenantId], [AdviceRecordId], [Position], [AccountId], [Action], [PortfolioId], [Created], [CreatedBy])
        VALUES (NEWID(), @{prefix}_tenant, @record, 0, NULL, 0, @{prefix}_portfolio, SYSDATETIMEOFFSET(), N'test');
        DECLARE @recommendation int = SCOPE_IDENTITY();

        """;

    /// <summary>A line of <c>@assignment</c>: the recommendation, then the note.</summary>
    private static string Line(string values, string tenant = "@a_tenant", string linkedBy = "@a_adviser") => $"""
        INSERT INTO [AssignmentAdviceLinks]
            ([TenantId], [AssignmentId], [LinkedByUserId], [LinkedByName], [LinkedAt], [Created], [CreatedBy],
             [RecommendationId], [Note])
        VALUES ({tenant}, @assignment, {linkedBy}, N'Adviser', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test', {values});

        """;

    private static string Order(string adviceRecord) => $"""
        INSERT INTO [Orders]
            ([PublicId], [TenantId], [AccountId], [InstrumentId], [Side], [Type], [TimeInForce], [Quantity], [Currency],
             [ReferencePrice], [ReferencePriceDate], [PriceLimit], [Connection], [Status], [FilledQuantity], [PostedGross],
             [FeeCharged], [ReservedCash], [ReservedQuantity], [PlacedByUserId], [PlacedAt], [Attempts], [Created], [CreatedBy],
             [AdviceRecordId])
        VALUES (NEWID(), @a_tenant, @a_brokerage, @a_instrument, 0, 0, 0, 10, 'USD',
                100, '2026-12-22', 105, N'simulator', 0, 0, 0,
                0, 0, 0, @a_adviser, SYSDATETIMEOFFSET(), 0, SYSDATETIMEOFFSET(), N'test',
                {adviceRecord});

        """;

    private static async Task ColumnsAreThereAsync(string table, string column) =>
        (await RunAsync($"SELECT COUNT(*) FROM sys.columns WHERE [object_id] = OBJECT_ID(N'{table}') AND [name] = N'{column}';"))
            .ShouldBe(1);

    private static async Task ShouldViolate(string statement, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(statement));

        exception.Message.ShouldContain(constraint);
        exception.Number.ShouldBe(547);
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
