using Microsoft.EntityFrameworkCore;
using MyWealthV2.Infrastructure.Data;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

[Parallelizable]
public class ReportsSchemaTests
{
    [Test]
    public async Task Apply_SeedsTwentyOneReportsAndNoTenantGrants()
    {
        var rows = await QueryReports();

        rows.ShouldBe([
            (
                Guid.Parse("5a9d3c70-2e84-4b1f-8c36-7f1e0a9d5b22"),
                "adviser-balances",
                "Adviser Balances Report",
                "Point-in-time cash and holding lines for an adviser's customers.",
                "Book",
                """["manual","scheduled"]""",
                true),
            (
                Guid.Parse("3e7b9d14-6c2a-4f58-b0e1-9a4d2c7f8e33"),
                "bank-reconciliation",
                "Bank reconciliation",
                "A stored bank reconciliation of one client money account: the bank balance, the Custodial cash and the items between them.",
                "Tenant",
                """["manual","scheduled"]""",
                true),
            (
                Guid.Parse("8b2e6d47-4f9a-4c13-a8e5-7d0c2f6a1ebb"),
                "custodian-reconciliation",
                "Custodian Reconciliation Report",
                "One stored custodian reconciliation of a safekeeping account: the custodian's position and the platform's quantity in each instrument, and what explains each difference.",
                "Tenant",
                """["manual","scheduled"]""",
                true),
            (
                Guid.Parse("b84d2f17-5c3a-4e69-9a0d-7f1c6e2b3d45"),
                "customer-advice-document",
                "Advice Document",
                "The advice a firm gave a Customer, as a document: what it covers, each recommendation with its reasons and risks, what it rests on, what it costs and the firm's disclosure.",
                "Customer",
                """["event"]""",
                true),
            (
                Guid.Parse("7d2f6b48-1a9c-4e35-a7d0-5c8e3b1f9a44"),
                "customer-fif",
                "FIF Report",
                "Foreign investment fund (FIF) figures of one customer for one New Zealand tax year: the threshold test, and FIF income under the fair dividend rate and the comparative value methods.",
                "Customer",
                """["manual"]""",
                true),
            (
                Guid.Parse("31083fa9-e73d-4366-bdb1-1bf4709e8575"),
                "customer-fund-exit-notice",
                "Fund Exit Notice",
                "A notice to a Customer who left a managed fund of the firm of the income of the quarter that the fund did not tax.",
                "Customer",
                """["event"]""",
                true),
            (
                Guid.Parse("431c6a98-275f-4e9a-960e-dafd251fc316"),
                "customer-fund-tax-statement",
                "Fund Tax Statement",
                "The income that the firm's managed funds attributed to one Customer in one tax year, with the rate, the tax paid for them and the credits.",
                "Customer",
                """["manual"]""",
                true),
            (
                Guid.Parse("4b6e2d91-3f7a-4c18-9d52-8a1e7c0b6f55"),
                "customer-income-summary",
                "Tax Year Income Summary",
                "Dividends and interest paid to one customer in one New Zealand tax year, in New Zealand dollars, with the tax taken from them and the imputation credits.",
                "Customer",
                """["manual"]""",
                true),
            (
                Guid.Parse("2c8f5a36-9e1d-4b74-8a63-1f5d9c2e7b66"),
                "customer-performance",
                "Performance Report",
                "The returns of one customer over a period of days: the time-weighted and the money-weighted return of the accounts held on the platform, together and one by one, after and before the advisory fee, with charts.",
                "Customer",
                """["manual","scheduled"]""",
                true),
            (
                Guid.Parse("70938645-6afd-4381-b5cb-5844f6a2d5b5"),
                "customer-pricing-error-notice",
                "Pricing Error Notice",
                "A notice to a Customer of a pricing error of the firm's managed fund, with what was done to put it right.",
                "Customer",
                """["event"]""",
                true),
            (
                Guid.Parse("9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77"),
                "customer-statement",
                "Customer Statement",
                "What the firm held for one customer on the platform at the end of a period and everything that happened in it: the value at the start and the end, the holdings and the cash, every entry with its source, the income, the tax and the fees.",
                "Customer",
                """["manual","scheduled"]""",
                true),
            (
                Guid.Parse("6e1b4c83-7a2f-4d96-a5c8-0b3e9f7d1a88"),
                "customer-trade-confirmation",
                "Trade Confirmation",
                "A confirmation of each trade the firm makes for a Customer on an account held on the platform, and a notice when the broker cancels a trade.",
                "Customer",
                """["event"]""",
                true),
            (
                Guid.Parse("8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f11"),
                "customer-transactions",
                "Customer Transactions Report",
                "Transactions in a date range for one customer.",
                "Customer",
                """["manual","scheduled"]""",
                true),
            (
                Guid.Parse("9c4e2a17-5b3d-4f68-8e1a-2d7c6b0f3a59"),
                "customer-unit-confirmation",
                "Unit Confirmation",
                "A confirmation of each issue and each redemption of units of the firm's managed fund for a Customer.",
                "Customer",
                """["event"]""",
                true),
            (
                Guid.Parse("4c9e7b15-2a6d-4f83-b1c7-8e3f0d5a2acc"),
                "due-diligence-register",
                "Due Diligence Register",
                "Every customer of the firm with the state of the due diligence record, the level, the risk rating, the days of the approvals and the reviews, and counts of customers for a year.",
                "Tenant",
                """["manual","scheduled"]""",
                true),
            (
                Guid.Parse("5d8a2f60-3c1e-4a97-b2d4-9e6f1c7a3baa"),
                "fee-income",
                "Fee Income Report",
                "The fees of the firm over a period: the advisory fee accrued, billed, collected, waived and unpaid, and the brokerage charged, per currency, per adviser and per customer, and the management fee of the firm's managed funds.",
                "Tenant",
                """["manual","scheduled"]""",
                true),
            (
                Guid.Parse("1f4c7a92-8d3e-4b65-9c07-6a2e5d8b3c99"),
                "funds-under-management",
                "Funds Under Management Report",
                "How the funds under management of the firm moved over a period: the value at the start and the end, what customers paid in and took out, the advisory fees and the investment result, per currency and per adviser, with the largest payments and a chart.",
                "Tenant",
                """["manual","scheduled"]""",
                true),
            (
                Guid.Parse("51870a5a-dcb7-4361-aa6b-96f56bca8c9b"),
                "fund-tax-return-report",
                "Fund Tax Return Report",
                "The tax of one managed fund of the firm for one tax year: the figures of each quarter and of the year, as the firm returns them to Inland Revenue.",
                "Tenant",
                """["manual"]""",
                true),
            (
                Guid.Parse("88c655a2-9dd1-4655-9a86-0b0bd8e8470c"),
                "fund-update",
                "Fund Update",
                "One managed fund of the firm at the end of a quarter: its value, its returns before and after tax, its fund charges, what it invests in and its risk indicator.",
                "Tenant",
                """["manual"]""",
                true),
            (
                Guid.Parse("8b8fc6ad-83fc-4dd0-a8b5-09843d9045db"),
                "limit-breach-report",
                "Limit Breach Report",
                "One managed fund of the firm for a quarter: the breaches of a limit of its investment policy, and what the firm said of each.",
                "Tenant",
                """["manual"]""",
                true),
            (
                Guid.Parse("259619e7-bf90-40ae-be83-931f0a9a27fb"),
                "pricing-error-report",
                "Pricing Error Report",
                "One pricing error of a managed fund of the firm: its cause, its size, who was affected and what was done.",
                "Tenant",
                """["manual"]""",
                true)
        ]);

        SchemaDatabaseSetup.TenantReportsAfterApply.ShouldBe(0);
    }

    // Fif-report R1: script 0062 inserts the row only when no row has the code.
    [Test]
    public async Task FifReportScript_RunAgain_LeavesOneRow()
    {
        var path = Path.Combine(ScratchSchemaDatabase.SchemaDirectory(), "0062_fif_report.sql");
        File.Exists(path).ShouldBeTrue();
        await using var db = OpenDb();

        await db.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync(path));

        (await db.Reports.CountAsync(row => row.Code == "customer-fif")).ShouldBe(1);
    }

    // Trade-confirmation R1: script 0078 inserts the row only when no row has the code.
    [Test]
    public async Task TradeConfirmationScript_RunAgain_LeavesOneRow()
    {
        var path = Path.Combine(ScratchSchemaDatabase.SchemaDirectory(), "0078_trade_confirmation.sql");
        File.Exists(path).ShouldBeTrue();
        // Only the guarded insert: the column and its indexes are forward only.
        var script = await File.ReadAllTextAsync(path);
        var insert = script[script.IndexOf("IF NOT EXISTS", StringComparison.Ordinal)..];
        await using var db = OpenDb();

        await db.Database.ExecuteSqlRawAsync(insert);

        (await db.Reports.CountAsync(row => row.Code == "customer-trade-confirmation")).ShouldBe(1);
    }

    // Due-diligence-file-and-register R32: script 0091 inserts the row only when no row has the code.
    [Test]
    public async Task DueDiligenceRegisterScript_RunAgain_LeavesOneRow()
    {
        var path = Path.Combine(ScratchSchemaDatabase.SchemaDirectory(), "0091_due_diligence_file_and_register.sql");
        File.Exists(path).ShouldBeTrue();
        // Only the guarded insert: the tables are forward only.
        var script = await File.ReadAllTextAsync(path);
        var insert = script[script.IndexOf("IF NOT EXISTS", StringComparison.Ordinal)..];
        await using var db = OpenDb();

        await db.Database.ExecuteSqlRawAsync(insert);

        (await db.Reports.CountAsync(row => row.Code == "due-diligence-register")).ShouldBe(1);
    }

    // Custodian-reconciliation-report R1, §6: script 0081 inserts the row only when no row has the code.
    [Test]
    public async Task CustodianReconciliationReportScript_RunAgain_LeavesOneRow()
    {
        var path = Path.Combine(ScratchSchemaDatabase.SchemaDirectory(), "0081_custodian_reconciliation_report.sql");
        File.Exists(path).ShouldBeTrue();
        await using var db = OpenDb();

        await db.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync(path));

        (await db.Reports.CountAsync(row => row.Code == "custodian-reconciliation")).ShouldBe(1);
    }

    // Fee-income-report R22: script 0080 inserts the row only when no row has the code.
    [Test]
    public async Task FeeIncomeReportScript_RunAgain_LeavesOneRow()
    {
        var path = Path.Combine(ScratchSchemaDatabase.SchemaDirectory(), "0080_fee_income_report.sql");
        File.Exists(path).ShouldBeTrue();
        await using var db = OpenDb();

        await db.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync(path));

        (await db.Reports.CountAsync(row => row.Code == "fee-income")).ShouldBe(1);
    }

    // Funds-under-management-report R22: script 0079 inserts the row only when no row has the code.
    [Test]
    public async Task FundsUnderManagementReportScript_RunAgain_LeavesOneRow()
    {
        var path = Path.Combine(ScratchSchemaDatabase.SchemaDirectory(), "0079_funds_under_management_report.sql");
        File.Exists(path).ShouldBeTrue();
        await using var db = OpenDb();

        await db.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync(path));

        (await db.Reports.CountAsync(row => row.Code == "funds-under-management")).ShouldBe(1);
    }

    // Income-summary R15: script 0063 inserts the row only when no row has the code.
    [Test]
    public async Task IncomeSummaryReportScript_RunAgain_LeavesOneRow()
    {
        var path = Path.Combine(ScratchSchemaDatabase.SchemaDirectory(), "0063_income_summary_report.sql");
        File.Exists(path).ShouldBeTrue();
        await using var db = OpenDb();

        await db.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync(path));

        (await db.Reports.CountAsync(row => row.Code == "customer-income-summary")).ShouldBe(1);
    }

    // Performance-report R6: script 0073 inserts the row only when no row has the code.
    [Test]
    public async Task PerformanceReportScript_RunAgain_LeavesOneRow()
    {
        var path = Path.Combine(ScratchSchemaDatabase.SchemaDirectory(), "0073_performance_report.sql");
        File.Exists(path).ShouldBeTrue();
        await using var db = OpenDb();

        await db.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync(path));

        (await db.Reports.CountAsync(row => row.Code == "customer-performance")).ShouldBe(1);
    }

    // Customer-statement R1: script 0076 inserts the row only when no row has the code.
    [Test]
    public async Task CustomerStatementScript_RunAgain_LeavesOneRow()
    {
        var path = Path.Combine(ScratchSchemaDatabase.SchemaDirectory(), "0076_customer_statement.sql");
        File.Exists(path).ShouldBeTrue();
        await using var db = OpenDb();

        await db.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync(path));

        (await db.Reports.CountAsync(row => row.Code == "customer-statement")).ShouldBe(1);
    }

    private const string ScheduledScript = "0074_performance_report_scheduled.sql";

    // Report-schedule-period R13, §6: script 0074 lets the Performance Report be scheduled.
    [Test]
    public async Task PerformanceReportScheduledScript_AddsScheduled_ToARowThatStillReadsManual()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("PerformanceScheduled");
        await db.ApplyBeforeAsync(ScheduledScript);

        await db.ApplyAllAsync();

        (await PerformanceTriggersAsync(db)).ShouldBe("""["manual","scheduled"]""");
    }

    // Report-schedule-period §6, point 8: a row a SystemAdmin has changed is left as it is.
    [TestCase("""["scheduled"]""")]
    [TestCase("""["manual","event"]""")]
    public async Task PerformanceReportScheduledScript_LeavesAChangedRowAlone(string changed)
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("PerformanceScheduledChanged");
        await db.ApplyBeforeAsync(ScheduledScript);
        await db.ExecuteAsync(
            $"UPDATE [Reports] SET [AllowedTriggers] = N'{changed}' WHERE [Code] = N'customer-performance'");

        await db.ApplyAllAsync();

        (await PerformanceTriggersAsync(db)).ShouldBe(changed);
    }

    [Test]
    public async Task PerformanceReportScheduledScript_RunAgain_ChangesNothing()
    {
        var path = Path.Combine(ScratchSchemaDatabase.SchemaDirectory(), ScheduledScript);
        File.Exists(path).ShouldBeTrue();
        await using var db = OpenDb();

        await db.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync(path));

        (await db.Reports.SingleAsync(row => row.Code == "customer-performance")).AllowedTriggers
            .ShouldBe("""["manual","scheduled"]""");
    }

    private static async Task<string> PerformanceTriggersAsync(ScratchSchemaDatabase db) =>
        (string)(await db.ReadAsync("SELECT [AllowedTriggers] FROM [Reports] WHERE [Code] = N'customer-performance'"))
            .Single()[0];

    [Test]
    public async Task Apply_CreatesReportsWithoutTenantOrAudit()
    {
        var columns = await LoadColumns("Reports");

        columns.Select(column => column.Name).ShouldBe([
            "Id", "PublicId", "Code", "Name", "Function", "Scope", "AllowedTriggers", "IsActive"
        ]);
        Column(columns, "Id").ShouldSatisfyAllConditions(
            column => column.Type.ShouldBe("int"),
            column => column.Nullable.ShouldBe("NO"),
            column => column.Identity.ShouldBe(1));
        Column(columns, "PublicId").ShouldSatisfyAllConditions(
            column => column.Type.ShouldBe("uniqueidentifier"),
            column => column.Nullable.ShouldBe("NO"));
        Column(columns, "Code").ShouldSatisfyAllConditions(
            column => column.Type.ShouldBe("nvarchar"),
            column => column.Length.ShouldBe(64),
            column => column.Nullable.ShouldBe("NO"));
        Column(columns, "Name").ShouldSatisfyAllConditions(
            column => column.Type.ShouldBe("nvarchar"),
            column => column.Length.ShouldBe(200),
            column => column.Nullable.ShouldBe("NO"));
        Column(columns, "Function").ShouldSatisfyAllConditions(
            column => column.Type.ShouldBe("nvarchar"),
            column => column.Length.ShouldBe(500),
            column => column.Nullable.ShouldBe("NO"));
        Column(columns, "Scope").ShouldSatisfyAllConditions(
            column => column.Type.ShouldBe("nvarchar"),
            column => column.Length.ShouldBe(20),
            column => column.Nullable.ShouldBe("NO"));
        Column(columns, "AllowedTriggers").ShouldSatisfyAllConditions(
            column => column.Type.ShouldBe("nvarchar"),
            column => column.Length.ShouldBe(200),
            column => column.Nullable.ShouldBe("NO"));
        Column(columns, "IsActive").ShouldSatisfyAllConditions(
            column => column.Type.ShouldBe("bit"),
            column => column.Nullable.ShouldBe("NO"));
    }

    [Test]
    public async Task Apply_CreatesTenantReportsAsGrantPairs()
    {
        var columns = await LoadColumns("TenantReports");

        columns.Select(column => column.Name).ShouldBe(["Id", "TenantId", "ReportId"]);
        Column(columns, "Id").Identity.ShouldBe(1);
        Column(columns, "TenantId").ShouldSatisfyAllConditions(
            column => column.Type.ShouldBe("int"),
            column => column.Nullable.ShouldBe("NO"));
        Column(columns, "ReportId").ShouldSatisfyAllConditions(
            column => column.Type.ShouldBe("int"),
            column => column.Nullable.ShouldBe("NO"));
    }

    [Test]
    public async Task Apply_CreatesSchedulesAndExecutionsWithAudit()
    {
        var schedules = await LoadColumns("ReportSchedules");
        schedules.Select(column => column.Name).ShouldBe([
            "Id", "PublicId", "ReportId", "TenantId", "ParametersJson", "IsActive", "Cron",
            "Created", "CreatedBy", "LastModified", "LastModifiedBy", "RowVersion", "EveryCustomer"
        ]);
        Column(schedules, "ParametersJson").ShouldSatisfyAllConditions(
            column => column.Type.ShouldBe("nvarchar"),
            column => column.Length.ShouldBe(-1),
            column => column.Nullable.ShouldBe("NO"));
        Column(schedules, "Cron").ShouldSatisfyAllConditions(
            column => column.Type.ShouldBe("nvarchar"),
            column => column.Length.ShouldBe(100),
            column => column.Nullable.ShouldBe("NO"));
        Column(schedules, "IsActive").Type.ShouldBe("bit");
        Column(schedules, "Created").ShouldSatisfyAllConditions(
            column => column.Type.ShouldBe("datetimeoffset"),
            column => column.Nullable.ShouldBe("NO"));
        Column(schedules, "CreatedBy").ShouldSatisfyAllConditions(
            column => column.Type.ShouldBe("nvarchar"),
            column => column.Length.ShouldBe(450),
            column => column.Nullable.ShouldBe("NO"));
        Column(schedules, "LastModified").Nullable.ShouldBe("YES");
        Column(schedules, "LastModifiedBy").Nullable.ShouldBe("YES");
        Column(schedules, "RowVersion").ShouldSatisfyAllConditions(
            column => column.Type.ShouldBe("timestamp"),
            column => column.Nullable.ShouldBe("NO"));

        var executions = await LoadColumns("ReportExecutions");
        executions.Select(column => column.Name).ShouldBe([
            "Id", "PublicId", "ReportId", "ScheduleId", "TenantId", "TriggerKind", "Status",
            "ParametersJson", "AsOf", "TriggeredByUserId", "ResultStorageKey", "ErrorMessage",
            "Created", "CreatedBy", "LastModified", "LastModifiedBy", "RowVersion", "FailureKind", "EventKey"
        ]);
        Column(executions, "ScheduleId").Nullable.ShouldBe("YES");
        Column(executions, "TriggerKind").ShouldSatisfyAllConditions(
            column => column.Type.ShouldBe("nvarchar"),
            column => column.Length.ShouldBe(20),
            column => column.Nullable.ShouldBe("NO"));
        Column(executions, "Status").ShouldSatisfyAllConditions(
            column => column.Type.ShouldBe("nvarchar"),
            column => column.Length.ShouldBe(20),
            column => column.Nullable.ShouldBe("NO"));
        Column(executions, "ParametersJson").Length.ShouldBe(-1);
        Column(executions, "AsOf").ShouldSatisfyAllConditions(
            column => column.Type.ShouldBe("datetimeoffset"),
            column => column.Nullable.ShouldBe("YES"));
        Column(executions, "TriggeredByUserId").Nullable.ShouldBe("YES");
        Column(executions, "ResultStorageKey").ShouldSatisfyAllConditions(
            column => column.Type.ShouldBe("nvarchar"),
            column => column.Length.ShouldBe(500),
            column => column.Nullable.ShouldBe("YES"));
        Column(executions, "ErrorMessage").ShouldSatisfyAllConditions(
            column => column.Type.ShouldBe("nvarchar"),
            column => column.Length.ShouldBe(2000),
            column => column.Nullable.ShouldBe("YES"));
        Column(executions, "RowVersion").Type.ShouldBe("timestamp");
    }

    [Test]
    public async Task Apply_AddsUniquesChecksAndForeignKeysWithoutCascade()
    {
        (await UniqueColumns("Reports")).ShouldBe([
            ("UQ_Reports_Code", "Code"),
            ("UQ_Reports_PublicId", "PublicId")
        ]);
        (await UniqueColumns("TenantReports")).ShouldBe([
            ("UQ_TenantReports_TenantId_ReportId", "TenantId"),
            ("UQ_TenantReports_TenantId_ReportId", "ReportId")
        ]);
        (await UniqueColumns("ReportSchedules")).ShouldBe([
            ("UQ_ReportSchedules_PublicId", "PublicId"),
            ("UQ_ReportSchedules_TenantId_Id", "TenantId"),
            ("UQ_ReportSchedules_TenantId_Id", "Id")
        ]);
        (await UniqueColumns("ReportExecutions")).ShouldBe([
            ("UQ_ReportExecutions_PublicId", "PublicId"),
            ("UQ_ReportExecutions_TenantId_Id", "TenantId"),
            ("UQ_ReportExecutions_TenantId_Id", "Id")
        ]);

        (await IndexColumns("ReportSchedules", "IX_ReportSchedules_TenantId_ReportId"))
            .ShouldBe(["TenantId", "ReportId"]);
        (await IndexColumns("ReportExecutions", "IX_ReportExecutions_TenantId_ReportId"))
            .ShouldBe(["TenantId", "ReportId"]);

        var scope = await CheckDefinition("Reports", "CK_Reports_Scope");
        scope.ShouldContain("Customer");
        scope.ShouldContain("Book");
        scope.ShouldContain("Tenant");

        var trigger = await CheckDefinition("ReportExecutions", "CK_ReportExecutions_TriggerKind");
        trigger.ShouldContain("Manual");
        trigger.ShouldContain("Scheduled");
        trigger.ShouldContain("Event");

        var status = await CheckDefinition("ReportExecutions", "CK_ReportExecutions_Status");
        status.ShouldContain("Queued");
        status.ShouldContain("Running");
        status.ShouldContain("Succeeded");
        status.ShouldContain("Failed");

        (await ForeignKeys("TenantReports")).ShouldBe([
            ("FK_TenantReports_Reports_ReportId", "Reports", "Id", (byte)0),
            ("FK_TenantReports_Tenants_TenantId", "Tenants", "Id", (byte)0)
        ]);
        (await ForeignKeys("ReportSchedules")).ShouldBe([
            ("FK_ReportSchedules_Reports_ReportId", "Reports", "Id", (byte)0),
            ("FK_ReportSchedules_Tenants_TenantId", "Tenants", "Id", (byte)0)
        ]);
        (await ForeignKeys("ReportExecutions")).ShouldBe([
            ("FK_ReportExecutions_Reports_ReportId", "Reports", "Id", (byte)0),
            ("FK_ReportExecutions_ReportSchedules_TenantId_ScheduleId", "ReportSchedules", "TenantId", (byte)0),
            ("FK_ReportExecutions_ReportSchedules_TenantId_ScheduleId", "ReportSchedules", "Id", (byte)0),
            ("FK_ReportExecutions_Tenants_TenantId", "Tenants", "Id", (byte)0),
            ("FK_ReportExecutions_Users_TenantId_TriggeredByUserId", "Users", "TenantId", (byte)0),
            ("FK_ReportExecutions_Users_TenantId_TriggeredByUserId", "Users", "Id", (byte)0)
        ]);
    }

    private static async Task<List<(Guid PublicId, string Code, string Name, string Function, string Scope, string AllowedTriggers, bool IsActive)>> QueryReports()
    {
        await using var db = OpenDb();
        await db.Database.OpenConnectionAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = """
            SELECT [PublicId], [Code], [Name], [Function], [Scope], [AllowedTriggers], [IsActive]
            FROM [Reports]
            ORDER BY [Code]
            """;

        var rows = new List<(Guid, string, string, string, string, string, bool)>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add((
                reader.GetGuid(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetBoolean(6)));
        }

        return rows;
    }

    private static async Task<List<(string Name, string Type, int? Length, int? Precision, int? Scale, string Nullable, int Identity)>> LoadColumns(
        string tableName)
    {
        await using var db = OpenDb();
        await db.Database.OpenConnectionAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = """
            SELECT COLUMN_NAME, DATA_TYPE, CHARACTER_MAXIMUM_LENGTH, NUMERIC_PRECISION, NUMERIC_SCALE, IS_NULLABLE,
                   COLUMNPROPERTY(OBJECT_ID(TABLE_SCHEMA + '.' + TABLE_NAME), COLUMN_NAME, 'IsIdentity')
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_NAME = @tableName
            ORDER BY ORDINAL_POSITION
            """;
        var table = command.CreateParameter();
        table.ParameterName = "@tableName";
        table.Value = tableName;
        command.Parameters.Add(table);

        var columns = new List<(string Name, string Type, int? Length, int? Precision, int? Scale, string Nullable, int Identity)>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            columns.Add((
                reader.GetString(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetInt32(2),
                reader.IsDBNull(3) ? null : Convert.ToInt32(reader.GetValue(3)),
                reader.IsDBNull(4) ? null : Convert.ToInt32(reader.GetValue(4)),
                reader.GetString(5),
                reader.IsDBNull(6) ? 0 : reader.GetInt32(6)));
        }

        return columns;
    }

    private static (string Name, string Type, int? Length, int? Precision, int? Scale, string Nullable, int Identity) Column(
        IReadOnlyList<(string Name, string Type, int? Length, int? Precision, int? Scale, string Nullable, int Identity)> columns,
        string name) =>
        columns.Single(column => column.Name == name);

    private static async Task<List<(string Constraint, string Column)>> UniqueColumns(string tableName)
    {
        await using var db = OpenDb();
        await db.Database.OpenConnectionAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = """
            SELECT kc.name, COL_NAME(ic.object_id, ic.column_id)
            FROM sys.key_constraints kc
            JOIN sys.index_columns ic ON ic.object_id = kc.parent_object_id AND ic.index_id = kc.unique_index_id
            WHERE kc.parent_object_id = OBJECT_ID(@tableName) AND kc.type = 'UQ'
            ORDER BY kc.name, ic.key_ordinal
            """;
        var table = command.CreateParameter();
        table.ParameterName = "@tableName";
        table.Value = tableName;
        command.Parameters.Add(table);

        var rows = new List<(string Constraint, string Column)>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add((reader.GetString(0), reader.GetString(1)));
        }

        return rows;
    }

    private static async Task<List<string>> IndexColumns(string tableName, string indexName)
    {
        await using var db = OpenDb();
        await db.Database.OpenConnectionAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = """
            SELECT COL_NAME(ic.object_id, ic.column_id)
            FROM sys.indexes i
            JOIN sys.index_columns ic ON i.object_id = ic.object_id AND i.index_id = ic.index_id
            WHERE i.object_id = OBJECT_ID(@tableName) AND i.name = @name
            ORDER BY ic.key_ordinal
            """;
        var table = command.CreateParameter();
        table.ParameterName = "@tableName";
        table.Value = tableName;
        command.Parameters.Add(table);
        var name = command.CreateParameter();
        name.ParameterName = "@name";
        name.Value = indexName;
        command.Parameters.Add(name);

        var columns = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            columns.Add(reader.GetString(0));
        }

        return columns;
    }

    private static async Task<string> CheckDefinition(string tableName, string checkName)
    {
        await using var db = OpenDb();
        await db.Database.OpenConnectionAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = """
            SELECT cc.definition
            FROM sys.check_constraints cc
            WHERE cc.parent_object_id = OBJECT_ID(@tableName) AND cc.name = @name
            """;
        var table = command.CreateParameter();
        table.ParameterName = "@tableName";
        table.Value = tableName;
        command.Parameters.Add(table);
        var name = command.CreateParameter();
        name.ParameterName = "@name";
        name.Value = checkName;
        command.Parameters.Add(name);

        var definition = await command.ExecuteScalarAsync();
        definition.ShouldNotBeNull();
        return (string)definition!;
    }

    private static async Task<List<(string Name, string Referenced, string Column, byte DeleteAction)>> ForeignKeys(
        string tableName)
    {
        await using var db = OpenDb();
        await db.Database.OpenConnectionAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = """
            SELECT fk.name, OBJECT_NAME(fk.referenced_object_id),
                   COL_NAME(fkc.referenced_object_id, fkc.referenced_column_id),
                   fk.delete_referential_action
            FROM sys.foreign_keys fk
            JOIN sys.foreign_key_columns fkc ON fk.object_id = fkc.constraint_object_id
            WHERE fk.parent_object_id = OBJECT_ID(@tableName)
            ORDER BY fk.name, fkc.constraint_column_id
            """;
        var table = command.CreateParameter();
        table.ParameterName = "@tableName";
        table.Value = tableName;
        command.Parameters.Add(table);

        var rows = new List<(string Name, string Referenced, string Column, byte DeleteAction)>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetByte(3)));
        }

        return rows;
    }

    private static ApplicationDbContext OpenDb()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(SchemaDatabaseSetup.ConnectionString)
            .Options;
        return new ApplicationDbContext(options);
    }
}
