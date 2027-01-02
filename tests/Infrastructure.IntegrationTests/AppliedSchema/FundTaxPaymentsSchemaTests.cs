using Microsoft.Data.SqlClient;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Fund tax §6, R29 and R46: the payments of the tax of a fund, what they settle of each quarter, and the payments that were
/// recorded before the script (script 0116).</summary>
[Parallelizable]
public class FundTaxPaymentsSchemaTests
{
    private const string Script = "0116_fund_tax_payments.sql";

    [Test]
    public void SchemaDirectory_Includes0116Script() =>
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);

    /// <summary>R46: the amount, the difference and its reason of a payment.</summary>
    [TestCase("120.53, 0, NULL", null)]
    [TestCase("121.80, 1.27, N'Interest'", null)]
    [TestCase("119.53, -1.00, N'Rounded'", null)]
    [TestCase("-60.00, -8.13, N'Interest'", null)]
    [TestCase("-40.00, 11.87, N'Kept'", null)]
    [TestCase("0, 0, NULL", "CK_FundTaxPayments_Amount")]
    [TestCase("121.80, 1.27, NULL", "CK_FundTaxPayments_Reason")]
    [TestCase("120.53, 0, N'Interest'", "CK_FundTaxPayments_Reason")]
    [TestCase("119.52, -1.01, N'Rounded'", "CK_FundTaxPayments_Shortfall")]
    public async Task APayment_HasAReasonForItsDifference_AndASmallShortfall(string values, string? constraint)
    {
        TheScriptIsThere();
        var statement = $"{World()}{Quarter()}{StatementLine()}{Payment(values)} SELECT COUNT(*) FROM [FundTaxPayments] WHERE [Id] = @payment;";
        if (constraint is null)
        {
            (await RunAsync(statement)).ShouldBe(1);
            return;
        }

        await ShouldViolateAsync(statement, 547, constraint);
    }

    /// <summary>R29: a line and a Transaction are recorded once, and a quarter stands once in a payment.</summary>
    [Test]
    public async Task ALine_IsRecordedOnce_AndAQuarterStandsOnceInAPayment()
    {
        TheScriptIsThere();
        var recorded = $"""{World()}{Quarter()}{StatementLine()}{Payment("120.53, 0, NULL")}""";
        (await RunAsync($"{recorded}{Part("120.53")} SELECT COUNT(*) FROM [FundTaxPaymentParts] WHERE [FundTaxPaymentId] = @payment;")).ShouldBe(1);
        await ShouldViolateAsync($"""{recorded}{Payment("120.53, 0, NULL", "again", "@a_fx")}""", 2627, "UQ_FundTaxPayments_StatementLineId");
        await ShouldViolateAsync($"""{recorded}{StatementLine("other")}{Payment("120.53, 0, NULL", "again", line: "@other")}""", 2627, "UQ_FundTaxPayments_TransactionId");
        await ShouldViolateAsync($"{recorded}{Part("100")}{Part("20.53")}", 2627, "UQ_FundTaxPaymentParts_FundTaxPaymentId_FundTaxQuarterId");
        await ShouldViolateAsync($"{recorded}{Part("0")}", 547, "CK_FundTaxPaymentParts_Amount");
    }

    /// <summary>R29: the paid amount has the sign of the tax and is never more; the quarter is recorded when the two are equal. The tax, the
    /// paid amount, the status and the time.</summary>
    [TestCase("0, 0, 0, NULL", null)]
    [TestCase("120.53, 0, 1, NULL", null)]
    [TestCase("120.53, 100, 1, NULL", null)]
    [TestCase("120.53, 120.53, 2, SYSDATETIMEOFFSET()", null)]
    [TestCase("-51.87, -50, 1, NULL", null)]
    [TestCase("-51.87, -51.87, 2, SYSDATETIMEOFFSET()", null)]
    [TestCase("120.53, 120.53, 1, NULL", "CK_FundTaxQuarters_Payment")]
    [TestCase("120.53, 100, 2, SYSDATETIMEOFFSET()", "CK_FundTaxQuarters_Payment")]
    [TestCase("120.53, 120.53, 2, NULL", "CK_FundTaxQuarters_Payment")]
    [TestCase("120.53, 130, 1, NULL", "CK_FundTaxQuarters_Payment")]
    [TestCase("120.53, -10, 1, NULL", "CK_FundTaxQuarters_Payment")]
    [TestCase("-51.87, 10, 1, NULL", "CK_FundTaxQuarters_Payment")]
    [TestCase("-51.87, -60, 1, NULL", "CK_FundTaxQuarters_Payment")]
    [TestCase("0, 10, 0, NULL", "CK_FundTaxQuarters_Payment")]
    [TestCase("120.53, 0, 1, SYSDATETIMEOFFSET()", "CK_FundTaxQuarters_Payment")]
    public async Task AQuarter_IsPaidInsideTheChecks(string values, string? constraint)
    {
        TheScriptIsThere();
        var fields = values.Split(", ");
        var statement = $"""
            {World()}{Quarter()}
            UPDATE [FundTaxQuarters]
            SET [TaxPayable] = {fields[0]}, [PaidAmount] = {fields[1]}, [PaymentStatus] = {fields[2]}, [PaymentRecordedAt] = {fields[3]}
            WHERE [Id] = @quarter;
            SELECT @@ROWCOUNT;
            """;
        if (constraint is null)
        {
            (await RunAsync(statement)).ShouldBe(1);
            return;
        }

        await ShouldViolateAsync(statement, 547, constraint);
    }

    /// <summary>§6: a payment that was recorded before the script keeps its line, its Transaction and its person, and its Transaction still
    /// names it: the payment has the PublicId of its quarter. A quarter that waits stays as it was.</summary>
    [Test]
    public async Task APaymentTheScriptMet_BecomesAPaymentOfOneQuarter()
    {
        TheScriptIsThere();
        await using var db = await ScratchSchemaDatabase.CreateAsync("FundTaxPayments");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync($"""
            {World()}{Quarter(quarter: 1)}{StatementLine("tax_line")}{Recorded("120.53", "@tax_line", "@a_buy")}
            {Quarter(quarter: 2)}{StatementLine("refund_line")}{Recorded("-51.87", "@refund_line", "@a_fx")}
            {Quarter(quarter: 3)} UPDATE [FundTaxQuarters] SET [TaxPayable] = 42, [PaymentStatus] = 1 WHERE [Id] = @quarter3;
            """);

        await db.ApplyAllAsync();
        await db.ApplyAllAsync();

        (await db.ReadAsync("""
            SELECT q.[Quarter], p.[Amount], p.[Difference], a.[Amount], q.[PaidAmount], q.[PaymentStatus],
                IIF(p.[PublicId] = q.[PublicId] AND l.[FundTaxPaymentId] = p.[Id] AND l.[MatchedTransactionId] = p.[TransactionId]
                    AND p.[ManagedFundId] = q.[ManagedFundId] AND p.[RecordedAt] = q.[PaymentRecordedAt] AND p.[DifferenceReason] IS NULL
                    AND p.[RecordedByUserId] = (SELECT MIN([Id]) FROM [Users] WHERE [Role] = 2), 1, 0)
            FROM [FundTaxPayments] p
            JOIN [FundTaxPaymentParts] a ON a.[FundTaxPaymentId] = p.[Id]
            JOIN [FundTaxQuarters] q ON q.[Id] = a.[FundTaxQuarterId]
            JOIN [BankStatementLines] l ON l.[Id] = p.[StatementLineId]
            ORDER BY q.[Quarter];
            """)).Select(row => (Convert.ToInt32(row[0]), row[1], row[2], row[3], row[4], row[5], row[6])).ShouldBe(
        [
            (1, 120.53m, 0m, 120.53m, 120.53m, 2, 1),
            (2, -51.87m, 0m, -51.87m, -51.87m, 2, 1)
        ]);
        (await db.ReadAsync("SELECT [PaidAmount], [PaymentStatus] FROM [FundTaxQuarters] WHERE [Quarter] = 3;")).Single().ShouldBe([0m, 1]);
    }

    private static void TheScriptIsThere() => new FundTaxPaymentsSchemaTests().SchemaDirectory_Includes0116Script();

    /// <summary>A tenant (<c>@a_*</c>) with a fund (<c>@fund</c>), a run (<c>@run</c>) and a bank account of the fund (<c>@bank</c>).</summary>
    private static string World() => $"""
        {ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12])}
        INSERT INTO [ManagedFunds] ([PublicId], [TenantId], [Name], [BaseCurrency], [StartDate], [Status], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, N'Fund', 'NZD', '2027-02-01', 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @fund int = SCOPE_IDENTITY();
        INSERT INTO [ValuationRuns]
            ([PublicId], [TenantId], [ThroughDate], [Trigger], [RanByUserId], [StartedAt], [AccountsProcessed], [AccountsFailed],
             [DaysValued], [DaysIncomplete], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, '2027-12-31', 0, NULL, SYSDATETIMEOFFSET(), 0, 0, 0, 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @run int = SCOPE_IDENTITY();
        INSERT INTO [ClientMoneyAccounts]
            ([PublicId], [TenantId], [ManagedFundId], [Currency], [BankName], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy], [BankConnection])
        VALUES (NEWID(), @a_tenant, @fund, 'NZD', N'Simulator Bank', N'Fund', LEFT(CONVERT(nvarchar(36), NEWID()), 30), 1, SYSDATETIMEOFFSET(), N'test', N'simulator');
        DECLARE @bank int = SCOPE_IDENTITY();

        """;

    /// <summary>A quarter that is applied with nothing to pay: <c>@quarter</c>, or <c>@quarterN</c> of a numbered one.</summary>
    private static string Quarter(int? quarter = null) => $"""

        INSERT INTO [FundTaxQuarters]
            ([PublicId], [TenantId], [ManagedFundId], [TaxYear], [Quarter], [FromDate], [ToDate], [Status], [Complete], [AttributedAmount],
             [AppliedDay], [Price], [AppliedAt], [AppliedRunId], [UnitsCancelled], [UnitsIssued], [TaxPayable],
             [PaymentStatus], [WorkedOutRunId], [WorkedOutAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @fund, 2028, {quarter ?? 3}, '2027-12-29', '2027-12-31', 2, 1, 4500,
                '2028-01-03', 1.0420, SYSDATETIMEOFFSET(), @run, 165.4511, 49.7792, 0,
                0, @run, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @quarter{quarter} int = SCOPE_IDENTITY();

        """;

    /// <summary>A line of the bank of the fund that nothing explains.</summary>
    private static string StatementLine(string variable = "line") => $"""

        INSERT INTO [BankStatementLines]
            ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [OutsideId], [ValueDate], [Direction], [Amount], [Currency],
             [ReceivedAt], [Status], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @bank, N'simulator', CONVERT(nvarchar(100), NEWID()), '2028-01-20', 1, 120.53, 'NZD',
                SYSDATETIMEOFFSET(), 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @{variable} int = SCOPE_IDENTITY();

        """;

    /// <summary>The payment of a quarter as it was recorded before the script.</summary>
    private static string Recorded(string amount, string line, string transaction) => $"""

        UPDATE [FundTaxQuarters]
        SET [TaxPayable] = {amount}, [PaymentStatus] = 2, [PaymentStatementLineId] = {line}, [PaymentTransactionId] = {transaction},
            [PaymentRecordedByUserId] = @a_adviser, [PaymentRecordedAt] = SYSDATETIMEOFFSET()
        WHERE [Id] = (SELECT MAX([Id]) FROM [FundTaxQuarters]);
        UPDATE [BankStatementLines]
        SET [Status] = 1, [MatchMethod] = 12, [MatchedAt] = SYSDATETIMEOFFSET(), [MatchedAccountId] = @a_brokerage, [MatchedTransactionId] = {transaction},
            [FundTaxQuarterId] = (SELECT MAX([Id]) FROM [FundTaxQuarters])
        WHERE [Id] = {line};

        """;

    /// <summary>The amount, the difference and the reason of a payment.</summary>
    private static string Payment(string values, string variable = "payment", string transaction = "@a_buy", string line = "@line") => $"""

        INSERT INTO [FundTaxPayments]
            ([PublicId], [TenantId], [ManagedFundId], [StatementLineId], [TransactionId], [RecordedByUserId], [RecordedAt], [Amount], [Difference], [DifferenceReason])
        VALUES (NEWID(), @a_tenant, @fund, {line}, {transaction}, @a_adviser, SYSDATETIMEOFFSET(), {values});
        DECLARE @{variable} int = SCOPE_IDENTITY();

        """;

    private static string Part(string amount) => $"""

        INSERT INTO [FundTaxPaymentParts] ([TenantId], [FundTaxPaymentId], [FundTaxQuarterId], [Amount]) VALUES (@a_tenant, @payment, @quarter, {amount});

        """;

    private static async Task ShouldViolateAsync(string statement, int number, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(statement));
        exception.Number.ShouldBe(number, exception.Message);
        exception.Message.ShouldContain(constraint);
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
