using Microsoft.Data.SqlClient;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Report-batches §6: the tables of a batch and of the automatic reports, and the two columns (script 0077).</summary>
[Parallelizable]
public class ReportBatchesSchemaTests
{
    private const string Script = "0077_report_batches.sql";

    private const string EmptyJson = "{}";

    [Test]
    public async Task Apply_AddsTheThreeTablesWithTheirColumns()
    {
        var rows = await ScratchSchemaDatabase.ReadAsync(SchemaDatabaseSetup.ConnectionString, """
            SELECT [TABLE_NAME], [COLUMN_NAME], [DATA_TYPE], [IS_NULLABLE]
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE [TABLE_NAME] IN (N'ReportBatches', N'ReportBatchItems', N'CustomerAutomaticReports')
            ORDER BY [TABLE_NAME], [ORDINAL_POSITION]
            """);

        rows.Select(row => $"{row[0]}.{row[1]} {row[2]} {row[3]}").ShouldBe([
            "CustomerAutomaticReports.Id int NO",
            "CustomerAutomaticReports.TenantId int NO",
            "CustomerAutomaticReports.CustomerId int NO",
            "CustomerAutomaticReports.ReportId int NO",
            "CustomerAutomaticReports.Enabled bit NO",
            "CustomerAutomaticReports.Created datetimeoffset NO",
            "CustomerAutomaticReports.CreatedBy nvarchar NO",
            "CustomerAutomaticReports.LastModified datetimeoffset YES",
            "CustomerAutomaticReports.LastModifiedBy nvarchar YES",
            "CustomerAutomaticReports.RowVersion timestamp NO",
            "ReportBatches.Id int NO",
            "ReportBatches.PublicId uniqueidentifier NO",
            "ReportBatches.TenantId int NO",
            "ReportBatches.ReportId int NO",
            "ReportBatches.ScheduleId int YES",
            "ReportBatches.TriggerKind nvarchar NO",
            "ReportBatches.ParametersJson nvarchar NO",
            "ReportBatches.TriggeredByUserId int YES",
            "ReportBatches.StartedAt datetimeoffset YES",
            "ReportBatches.StartFailedAt datetimeoffset YES",
            "ReportBatches.StartError nvarchar YES",
            "ReportBatches.Created datetimeoffset NO",
            "ReportBatches.CreatedBy nvarchar NO",
            "ReportBatches.LastModified datetimeoffset YES",
            "ReportBatches.LastModifiedBy nvarchar YES",
            "ReportBatches.RowVersion timestamp NO",
            "ReportBatchItems.Id bigint NO",
            "ReportBatchItems.TenantId int NO",
            "ReportBatchItems.BatchId int NO",
            "ReportBatchItems.CustomerId int NO",
            "ReportBatchItems.ExecutionId int NO"
        ]);
    }

    [Test]
    public async Task Apply_AddsEveryCustomerAndFailureKind()
    {
        var rows = await ScratchSchemaDatabase.ReadAsync(SchemaDatabaseSetup.ConnectionString, """
            SELECT [TABLE_NAME], [COLUMN_NAME], [DATA_TYPE], [IS_NULLABLE], [CHARACTER_MAXIMUM_LENGTH]
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE ([TABLE_NAME] = N'ReportSchedules' AND [COLUMN_NAME] = N'EveryCustomer')
               OR ([TABLE_NAME] = N'ReportExecutions' AND [COLUMN_NAME] = N'FailureKind')
            ORDER BY [TABLE_NAME]
            """);

        rows.Select(row => $"{row[0]}.{row[1]} {row[2]} {row[3]} {row[4]}").ShouldBe([
            "ReportExecutions.FailureKind nvarchar YES 20",
            "ReportSchedules.EveryCustomer bit NO "
        ]);
    }

    // §6: rows that exist are for one Customer and have no failure kind.
    [Test]
    public async Task Apply_OnRowsThatExist_GivesEveryCustomerFalseAndNoFailureKind()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("ReportBatchesExisting");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync(ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12]) + """
            INSERT INTO [ReportExecutions] ([PublicId], [ReportId], [TenantId], [TriggerKind], [Status], [ParametersJson], [ErrorMessage], [Created], [CreatedBy])
            SELECT NEWID(), [Id], @a_tenant, N'Manual', N'Failed', N'{}', N'It failed.', SYSDATETIMEOFFSET(), N'test'
            FROM [Reports] WHERE [Code] = N'adviser-balances';
            """);

        await db.ApplyAllAsync();

        (await db.ReadAsync("SELECT [EveryCustomer] FROM [ReportSchedules]")).Select(row => (bool)row[0]).ShouldBe([false]);
        (await db.ReadAsync("SELECT [FailureKind] FROM [ReportExecutions]")).Select(row => row[0]).ShouldBe([DBNull.Value]);
    }

    [TestCase("UPDATE [ReportExecutions] SET [Status] = N'Failed', [FailureKind] = N'Broken' WHERE [Id] = @rexecution;",
        "CK_ReportExecutions_FailureKind")]
    [TestCase("UPDATE [ReportExecutions] SET [FailureKind] = N'Refused' WHERE [Id] = @rexecution;",
        "CK_ReportExecutions_FailureKindStatus")]
    [TestCase("UPDATE [ReportBatches] SET [TriggerKind] = N'Event' WHERE [Id] = @rbatch;", "CK_ReportBatches_TriggerKind")]
    [TestCase("UPDATE [ReportBatches] SET [ScheduleId] = @a_schedule WHERE [Id] = @rbatch;", "CK_ReportBatches_Trigger")]
    [TestCase("UPDATE [ReportBatches] SET [TriggerKind] = N'Scheduled', [ScheduleId] = @a_schedule WHERE [Id] = @rbatch;",
        "CK_ReportBatches_Trigger")]
    [TestCase("UPDATE [ReportBatches] SET [TriggeredByUserId] = NULL WHERE [Id] = @rbatch;", "CK_ReportBatches_Trigger")]
    [TestCase("UPDATE [ReportBatches] SET [StartedAt] = SYSDATETIMEOFFSET(), [StartFailedAt] = SYSDATETIMEOFFSET(), [StartError] = N'x' WHERE [Id] = @rbatch;",
        "CK_ReportBatches_StartFailure")]
    [TestCase("UPDATE [ReportBatches] SET [StartFailedAt] = SYSDATETIMEOFFSET() WHERE [Id] = @rbatch;", "CK_ReportBatches_StartFailure")]
    public async Task Check_RefusesARowThatBreaksIt(string statement, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunInRolledBackTransaction(statement));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    [Test]
    public async Task Check_AcceptsAFailedExecutionWithAKind_AndAStartFailureBeforeTheStart()
    {
        await RunInRolledBackTransaction("""
            UPDATE [ReportExecutions] SET [Status] = N'Failed', [FailureKind] = N'Refused' WHERE [Id] = @rexecution;
            UPDATE [ReportExecutions] SET [FailureKind] = N'Faulted' WHERE [Id] = @rexecution;
            UPDATE [ReportBatches] SET [StartFailedAt] = SYSDATETIMEOFFSET(), [StartError] = N'It failed.' WHERE [Id] = @rbatch;
            """);
    }

    [TestCase("""
        INSERT INTO [ReportExecutions] ([PublicId], [ReportId], [TenantId], [TriggerKind], [Status], [ParametersJson], [Created], [CreatedBy])
        VALUES (NEWID(), @report, @a_tenant, N'Manual', N'Queued', N'{}', SYSDATETIMEOFFSET(), N'test');
        INSERT INTO [ReportBatchItems] ([TenantId], [BatchId], [CustomerId], [ExecutionId]) VALUES (@a_tenant, @rbatch, @a_customer, SCOPE_IDENTITY());
        """, "UQ_ReportBatchItems_BatchId_CustomerId")]
    [TestCase("""
        INSERT INTO [ReportBatchItems] ([TenantId], [BatchId], [CustomerId], [ExecutionId]) VALUES (@a_tenant, @rbatch, @a_adviser, @rexecution);
        """, "UQ_ReportBatchItems_ExecutionId")]
    [TestCase("""
        INSERT INTO [CustomerAutomaticReports] ([TenantId], [CustomerId], [ReportId], [Enabled], [Created], [CreatedBy])
        VALUES (@a_tenant, @a_customer, @report, 0, SYSDATETIMEOFFSET(), N'test');
        """, "UQ_CustomerAutomaticReports_TenantId_CustomerId_ReportId")]
    public async Task Unique_RefusesASecondRow(string statement, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunInRolledBackTransaction(statement));

        exception.Number.ShouldBe(2627);
        exception.Message.ShouldContain(constraint);
    }

    /// <summary>Runs <paramref name="statement"/> after a tenant with a Manual batch in <c>@rbatch</c>, a queued execution
    /// in <c>@rexecution</c>, its item for <c>@a_customer</c>, and the statement turned on for that Customer.</summary>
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
                DECLARE @report int = (SELECT [Id] FROM [Reports] WHERE [Code] = N'customer-statement');
                INSERT INTO [ReportBatches]
                    ([PublicId], [TenantId], [ReportId], [TriggerKind], [ParametersJson], [TriggeredByUserId], [Created], [CreatedBy])
                VALUES (NEWID(), @a_tenant, @report, N'Manual', N'{EmptyJson}', @a_adviser, SYSDATETIMEOFFSET(), N'test');
                DECLARE @rbatch int = SCOPE_IDENTITY();
                INSERT INTO [ReportExecutions] ([PublicId], [ReportId], [TenantId], [TriggerKind], [Status], [ParametersJson], [Created], [CreatedBy])
                VALUES (NEWID(), @report, @a_tenant, N'Manual', N'Queued', N'{EmptyJson}', SYSDATETIMEOFFSET(), N'test');
                DECLARE @rexecution int = SCOPE_IDENTITY();
                INSERT INTO [ReportBatchItems] ([TenantId], [BatchId], [CustomerId], [ExecutionId])
                VALUES (@a_tenant, @rbatch, @a_customer, @rexecution);
                INSERT INTO [CustomerAutomaticReports] ([TenantId], [CustomerId], [ReportId], [Enabled], [Created], [CreatedBy])
                VALUES (@a_tenant, @a_customer, @report, 1, SYSDATETIMEOFFSET(), N'test');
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
