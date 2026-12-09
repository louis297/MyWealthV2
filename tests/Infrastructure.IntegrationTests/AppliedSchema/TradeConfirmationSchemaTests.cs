using Microsoft.Data.SqlClient;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Trade-confirmation §6: the event key of an execution, its CHECK and indexes, and the catalog row (script 0078).</summary>
[Parallelizable]
public class TradeConfirmationSchemaTests
{
    private const string Script = "0078_trade_confirmation.sql";

    [Test]
    public async Task Apply_AddsTheEventKey()
    {
        var rows = await ScratchSchemaDatabase.ReadAsync(SchemaDatabaseSetup.ConnectionString, """
            SELECT [COLUMN_NAME], [DATA_TYPE], [IS_NULLABLE], [CHARACTER_MAXIMUM_LENGTH]
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE [TABLE_NAME] = N'ReportExecutions' AND [COLUMN_NAME] = N'EventKey'
            """);

        rows.Select(row => $"{row[0]} {row[1]} {row[2]} {row[3]}").ShouldBe(["EventKey nvarchar YES 100"]);
    }

    [Test]
    public async Task Apply_AddsTheTwoFilteredIndexes()
    {
        var rows = await ScratchSchemaDatabase.ReadAsync(SchemaDatabaseSetup.ConnectionString, """
            SELECT [i].[name], [i].[is_unique], [i].[filter_definition]
            FROM sys.indexes AS [i]
            WHERE [i].[object_id] = OBJECT_ID(N'ReportExecutions') AND [i].[name] LIKE N'%EventKey%'
            ORDER BY [i].[name]
            """);

        rows.Select(row => $"{row[0]} {row[1]}").ShouldBe([
            "IX_ReportExecutions_TenantId_EventKey False",
            "UX_ReportExecutions_TenantId_ReportId_EventKey True"
        ]);
    }

    // R1: the catalog row.
    [Test]
    public async Task Apply_AddsTheCatalogRow()
    {
        var rows = await ScratchSchemaDatabase.ReadAsync(SchemaDatabaseSetup.ConnectionString, """
            SELECT [PublicId], [Name], [Function], [Scope], [AllowedTriggers], [IsActive]
            FROM [Reports] WHERE [Code] = N'customer-trade-confirmation'
            """);

        rows.Select(row => ((Guid)row[0], (string)row[1], (string)row[2], (string)row[3], (string)row[4], (bool)row[5]))
            .ShouldBe([(
                Guid.Parse("6e1b4c83-7a2f-4d96-a5c8-0b3e9f7d1a88"),
                "Trade Confirmation",
                "A confirmation of each trade the firm makes for a Customer on an account held on the platform, and a notice when the broker cancels a trade.",
                "Customer",
                """["event"]""",
                true)]);
    }

    // §6: existing rows get no event key.
    [Test]
    public async Task Apply_OnRowsThatExist_GivesNoEventKey()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("TradeConfirmationExisting");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync(ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12]) + """
            INSERT INTO [ReportExecutions] ([PublicId], [ReportId], [TenantId], [TriggerKind], [Status], [ParametersJson], [Created], [CreatedBy])
            SELECT NEWID(), [Id], @a_tenant, N'Manual', N'Queued', N'{}', SYSDATETIMEOFFSET(), N'test'
            FROM [Reports] WHERE [Code] = N'adviser-balances';
            """);

        await db.ApplyAllAsync();

        (await db.ReadAsync("SELECT [EventKey] FROM [ReportExecutions]")).Select(row => row[0]).ShouldBe([DBNull.Value]);
    }

    // R8: an event key if and only if the trigger kind is Event.
    [TestCase("UPDATE [ReportExecutions] SET [EventKey] = N'other:Confirmation' WHERE [Id] = @manual;")]
    [TestCase("UPDATE [ReportExecutions] SET [EventKey] = NULL WHERE [Id] = @event;")]
    public async Task Check_RefusesAnEventKeyThatDoesNotMatchTheTriggerKind(string statement)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunInRolledBackTransaction(statement));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain("CK_ReportExecutions_EventKey");
    }

    // R7: a second live execution with the key is refused.
    [TestCase("Queued")]
    [TestCase("Succeeded")]
    public async Task Unique_RefusesASecondLiveExecutionWithTheKey(string status)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunInRolledBackTransaction(Insert(status)));

        exception.Number.ShouldBe(2601);
        exception.Message.ShouldContain("UX_ReportExecutions_TenantId_ReportId_EventKey");
    }

    // R7: a Failed execution does not hold the key.
    [Test]
    public async Task Unique_AcceptsALiveExecutionBesideAFailedOne()
    {
        await RunInRolledBackTransaction("""
            UPDATE [ReportExecutions] SET [Status] = N'Failed', [FailureKind] = N'Faulted' WHERE [Id] = @event;
            """ + Insert("Queued") + Insert("Failed"));
    }

    private static string Insert(string status) => $"""
        INSERT INTO [ReportExecutions] ([PublicId], [ReportId], [TenantId], [TriggerKind], [Status], [ParametersJson], [EventKey], [FailureKind], [Created], [CreatedBy])
        VALUES (NEWID(), @report, @a_tenant, N'Event', N'{status}', N'{"{}"}', N'k:Confirmation', {(status == "Failed" ? "N'Faulted'" : "NULL")}, SYSDATETIMEOFFSET(), N'system');
        """;

    /// <summary>Runs <paramref name="statement"/> after a tenant with a Manual execution in <c>@manual</c> and an Event
    /// execution with the key <c>k:Confirmation</c> in <c>@event</c>.</summary>
    private static async Task RunInRolledBackTransaction(string statement)
    {
        await using var connection = new SqlConnection(SchemaDatabaseSetup.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = connection.BeginTransaction();
        try
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12]) + $"""
                DECLARE @report int = (SELECT [Id] FROM [Reports] WHERE [Code] = N'customer-trade-confirmation');
                INSERT INTO [ReportExecutions] ([PublicId], [ReportId], [TenantId], [TriggerKind], [Status], [ParametersJson], [Created], [CreatedBy])
                VALUES (NEWID(), @report, @a_tenant, N'Manual', N'Queued', N'{"{}"}', SYSDATETIMEOFFSET(), N'test');
                DECLARE @manual int = SCOPE_IDENTITY();
                INSERT INTO [ReportExecutions] ([PublicId], [ReportId], [TenantId], [TriggerKind], [Status], [ParametersJson], [EventKey], [Created], [CreatedBy])
                VALUES (NEWID(), @report, @a_tenant, N'Event', N'Queued', N'{"{}"}', N'k:Confirmation', SYSDATETIMEOFFSET(), N'system');
                DECLARE @event int = SCOPE_IDENTITY();
                {statement}
                """;
            await command.ExecuteNonQueryAsync();
        }
        finally
        {
            await transaction.RollbackAsync();
        }
    }
}
