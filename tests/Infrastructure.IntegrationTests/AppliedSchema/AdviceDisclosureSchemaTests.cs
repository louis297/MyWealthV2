using Microsoft.Data.SqlClient;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Advice-disclosure §6: the versions of the disclosure statement and of an adviser statement, the disclosure lines
/// of a Customer, the disclosure setting of a Tenant and the disclosure state of an advice record (script 0099).</summary>
[Parallelizable]
public class AdviceDisclosureSchemaTests
{
    private const string Script = "0099_advice_disclosure.sql";

    private const string Tables =
        "N'DisclosureStatementVersions', N'DisclosureStatementSections', N'AdviserStatementVersions', N'DisclosureLines', N'DisclosureLineSections'";

    [Test]
    public void SchemaDirectory_Includes0099Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task TheFiveTables_AreThere_AndEveryColumnOfAForeignKeyLeadsAnIndex()
    {
        (await RunAsync($"SELECT COUNT(*) FROM sys.tables WHERE [name] IN ({Tables});")).ShouldBe(5);
        (await RunAsync($"""
            SELECT COUNT(*)
            FROM sys.foreign_key_columns fkc
            JOIN sys.tables t ON t.[object_id] = fkc.[parent_object_id]
            JOIN sys.columns c ON c.[object_id] = t.[object_id] AND c.[column_id] = fkc.[parent_column_id]
            WHERE t.[name] IN ({Tables}) AND c.[name] <> N'TenantId'
              AND NOT EXISTS (
                  SELECT 1 FROM sys.index_columns ic
                  WHERE ic.[object_id] = t.[object_id] AND ic.[column_id] = c.[column_id] AND ic.[key_ordinal] = 1);
            """)).ShouldBe(0);
    }

    [Test]
    public async Task EveryForeignKey_IsRestrict()
    {
        (await RunAsync($"""
            SELECT COUNT(*) FROM sys.foreign_keys
            WHERE OBJECT_NAME([parent_object_id]) IN ({Tables}) AND [delete_referential_action] = 0;
            """)).ShouldBe(11);
    }

    [Test]
    public async Task ANumberOfAStatementBelow1_ViolatesTheCheck_AndTheSameNumberTwice_TheKey()
    {
        await ShouldViolate($"{World()}{Statement("0")}", 547, "CK_DisclosureStatementVersions_Number");
        await ShouldViolate($"{World()}{Statement("1")}", 2627, "UQ_DisclosureStatementVersions_TenantId_Number");
        (await CountAsync($"{World()}{Statement("2")}", "DisclosureStatementVersions")).ShouldBe(2);
    }

    [TestCase("1, 1")]
    [TestCase("6, 1")]
    public async Task ASectionInsideTheChecks_Inserts(string values)
    {
        (await CountAsync($"{World()}{Section(values)}", "DisclosureStatementSections")).ShouldBe(2);
    }

    [TestCase("7, 1", 547, "CK_DisclosureStatementSections_Section")]
    [TestCase("1, 0", 547, "CK_DisclosureStatementSections_ChangedIn")]
    [TestCase("0, 1", 2627, "UQ_DisclosureStatementSections_VersionId_Section")]
    public async Task ASectionOutsideTheChecks_Violates(string values, int number, string constraint)
    {
        await ShouldViolate($"{World()}{Section(values)}", number, constraint);
    }

    [TestCase("2, 1")]
    [TestCase("2, 2")]
    public async Task AnAdviserStatementInsideTheChecks_Inserts(string values)
    {
        (await CountAsync($"{World()}{AdviserStatement(values)}", "AdviserStatementVersions")).ShouldBe(2);
    }

    [TestCase("0, 0", 547, "CK_AdviserStatementVersions_Number")]
    [TestCase("2, 0", 547, "CK_AdviserStatementVersions_ChangedIn")]
    [TestCase("2, 3", 547, "CK_AdviserStatementVersions_ChangedIn")]
    [TestCase("1, 1", 2627, "UQ_AdviserStatementVersions_AdviserId_Number")]
    public async Task AnAdviserStatementOutsideTheChecks_Violates(string values, int number, string constraint)
    {
        await ShouldViolate($"{World()}{AdviserStatement(values)}", number, constraint);
    }

    [TestCase("0, 1, NULL", "@statement, NULL, NULL", TestName = "ALineWithSections_InWriting")]
    [TestCase("5, 0, 0", "NULL, @adviserStatement, N'Alex Adviser'", TestName = "ALineWithAnAdviser_ToldAndNotOffered")]
    [TestCase("1, 0, 1", "@statement, @adviserStatement, N'Alex Adviser'", TestName = "ALineWithBoth_ToldAndOffered")]
    public async Task ALineInsideTheChecks_Inserts(string how, string what)
    {
        (await CountAsync($"{World()}{Line(how, what)}", "DisclosureLines")).ShouldBe(1);
    }

    [TestCase("6, 1, NULL", "@statement, NULL, NULL", "CK_DisclosureLines_Channel")]
    [TestCase("0, 1, 1", "@statement, NULL, NULL", "CK_DisclosureLines_WrittenOffered")]
    [TestCase("0, 0, NULL", "@statement, NULL, NULL", "CK_DisclosureLines_WrittenOffered")]
    [TestCase("0, 1, NULL", "NULL, NULL, NULL", "CK_DisclosureLines_Given")]
    [TestCase("0, 1, NULL", "NULL, @adviserStatement, NULL", "CK_DisclosureLines_AdviserName")]
    [TestCase("0, 1, NULL", "@statement, NULL, N'Alex Adviser'", "CK_DisclosureLines_AdviserName")]
    public async Task ALineOutsideTheChecks_Violates(string how, string what, string constraint)
    {
        await ShouldViolate($"{World()}{Line(how, what)}", 547, constraint);
    }

    [TestCase("'2026-12-23', 3, NULL, @a_adviser, N'Alex Adviser', SYSDATETIMEOFFSET()", TestName = "AnAcknowledgementOnTheDay")]
    [TestCase("'2026-12-24', 0, N'By reply.', @a_adviser, N'Alex Adviser', SYSDATETIMEOFFSET()", TestName = "AnAcknowledgementWithANote")]
    public async Task AWholeAcknowledgement_Inserts(string acknowledgement)
    {
        (await CountAsync($"{World()}{Line(acknowledgement: acknowledgement)}", "DisclosureLines")).ShouldBe(1);
    }

    [TestCase("'2026-12-22', 3, NULL, @a_adviser, N'Alex Adviser', SYSDATETIMEOFFSET()", "CK_DisclosureLines_Acknowledgement")]
    [TestCase("'2026-12-24', NULL, NULL, @a_adviser, N'Alex Adviser', SYSDATETIMEOFFSET()", "CK_DisclosureLines_Acknowledgement")]
    [TestCase("'2026-12-24', 3, NULL, NULL, N'Alex Adviser', SYSDATETIMEOFFSET()", "CK_DisclosureLines_Acknowledgement")]
    [TestCase("'2026-12-24', 3, NULL, @a_adviser, NULL, SYSDATETIMEOFFSET()", "CK_DisclosureLines_Acknowledgement")]
    [TestCase("'2026-12-24', 3, NULL, @a_adviser, N'Alex Adviser', NULL", "CK_DisclosureLines_Acknowledgement")]
    [TestCase("NULL, 3, NULL, @a_adviser, N'Alex Adviser', SYSDATETIMEOFFSET()", "CK_DisclosureLines_Acknowledgement")]
    [TestCase("NULL, NULL, N'By reply.', NULL, NULL, NULL", "CK_DisclosureLines_Acknowledgement")]
    [TestCase("'2026-12-24', 6, NULL, @a_adviser, N'Alex Adviser', SYSDATETIMEOFFSET()", "CK_DisclosureLines_AcknowledgedChannel")]
    public async Task AHalfAcknowledgement_OrOneBeforeTheDay_Violates(string acknowledgement, string constraint)
    {
        await ShouldViolate($"{World()}{Line(acknowledgement: acknowledgement)}", 547, constraint);
    }

    [Test]
    public async Task AWithdrawal_IsWholeOrNotThere()
    {
        (await CountAsync(
            $"{World()}{Line(withdrawal: "@a_adviser, N'Alex Adviser', SYSDATETIMEOFFSET(), N'Twice.'")}", "DisclosureLines")).ShouldBe(1);
        foreach (var withdrawal in new[]
                 {
                     "NULL, N'Alex Adviser', SYSDATETIMEOFFSET(), N'Twice.'", "@a_adviser, NULL, SYSDATETIMEOFFSET(), N'Twice.'",
                     "@a_adviser, N'Alex Adviser', NULL, N'Twice.'", "@a_adviser, N'Alex Adviser', SYSDATETIMEOFFSET(), NULL",
                     "NULL, NULL, NULL, N'Twice.'"
                 })
        {
            await ShouldViolate($"{World()}{Line(withdrawal: withdrawal)}", 547, "CK_DisclosureLines_Withdrawal");
        }
    }

    [Test]
    public async Task ALineOfAnotherTenantThanItsCustomer_OrItsVersions_Violates()
    {
        await ShouldViolate(
            $"{World()}{Other()}{Line(customer: "@b_customer")}", 547, "FK_DisclosureLines_Users_TenantId_CustomerId");
        await ShouldViolate(
            $"{World()}{Other()}{Statement("1", "@b_tenant")}SET @statement = SCOPE_IDENTITY();{Line()}", 547,
            "FK_DisclosureLines_DisclosureStatementVersions_TenantId_StatementVersionId");
        await ShouldViolate(
            $"{World()}{Other()}{AdviserStatement("1, 1", "b")}SET @adviserStatement = SCOPE_IDENTITY();"
            + Line(what: "NULL, @adviserStatement, N'Alex Adviser'"), 547,
            "FK_DisclosureLines_AdviserStatementVersions_TenantId_AdviserStatementVersionId");
    }

    [Test]
    public async Task ASectionOfALine_IsThereOnce_AndIsOneOfTheSeven()
    {
        (await CountAsync($"{World()}{Line()}{LineSection("0")}{LineSection("6")}", "DisclosureLineSections")).ShouldBe(2);
        await ShouldViolate($"{World()}{Line()}{LineSection("7")}", 547, "CK_DisclosureLineSections_Section");
        await ShouldViolate($"{World()}{Line()}{LineSection("0")}{LineSection("0")}", 2627, "PK_DisclosureLineSections");
    }

    [Test]
    public async Task ATenant_StartsWithTheSettingOff()
    {
        await ColumnIsThereAsync("Tenants", "AdviceNeedsDisclosure");

        (await RunAsync($"{TenantRows()}SELECT COUNT(*) FROM [Tenants] WHERE [Id] = @a_tenant AND [AdviceNeedsDisclosure] = 0;"))
            .ShouldBe(1);
    }

    [Test]
    public async Task AnAdviceRecord_KeepsNoState_WhileItIsInPreparation()
    {
        await ColumnIsThereAsync("AdviceRecords", "DisclosureState");

        (await RunAsync($"{TenantRows()}{InPreparation("NULL")}SELECT COUNT(*) FROM [AdviceRecords] WHERE [TenantId] = @a_tenant;"))
            .ShouldBe(1);
        await ShouldViolate($"{TenantRows()}{InPreparation("0")}", 547, "CK_AdviceRecords_DisclosureStateKept");
    }

    [TestCase("NULL")]
    [TestCase("0")]
    [TestCase("1")]
    public async Task AGivenAdviceRecord_KeepsAStateOrNone(string state)
    {
        await ColumnIsThereAsync("AdviceRecords", "DisclosureState");

        (await RunAsync($"{TenantRows()}{Given(state)}SELECT COUNT(*) FROM [AdviceRecords] WHERE [TenantId] = @a_tenant;")).ShouldBe(1);
    }

    [Test]
    public async Task AStateThatIsNeitherOfTheTwo_Violates()
    {
        await ShouldViolate($"{TenantRows()}{Given("2")}", 547, "CK_AdviceRecords_DisclosureState");
    }

    private static string TenantRows() => ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12]);

    private static string Other() => ScratchSchemaDatabase.TenantRows("b", Guid.NewGuid().ToString("N")[..12]);

    /// <summary>A tenant (<c>@a_*</c> from <see cref="ScratchSchemaDatabase.TenantRows"/>) with version 1 of its disclosure
    /// statement (<c>@statement</c>), which has the section Products, and version 1 of the statement of its Adviser
    /// (<c>@adviserStatement</c>).</summary>
    private static string World() => TenantRows() + """
        DECLARE @statement int, @adviserStatement int, @line int;

        """ + Statement("1") + "SET @statement = SCOPE_IDENTITY();\n" + Section("0, 1")
        + AdviserStatement("1, 1") + "SET @adviserStatement = SCOPE_IDENTITY();\n";

    private static string Statement(string number, string tenant = "@a_tenant") => $"""
        INSERT INTO [DisclosureStatementVersions] ([TenantId], [Number], [ChangeNote], [Created], [CreatedBy])
        VALUES ({tenant}, {number}, NULL, SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A section of <c>@statement</c>: the section and the version that last changed it.</summary>
    private static string Section(string values) => $"""
        INSERT INTO [DisclosureStatementSections] ([TenantId], [VersionId], [Section], [ChangedIn], [Text])
        VALUES (@a_tenant, @statement, {values}, N'We give advice on our own model portfolios.');

        """;

    /// <summary>A statement of the Adviser: the number and the version that last changed it.</summary>
    private static string AdviserStatement(string values, string prefix = "a") => $"""
        INSERT INTO [AdviserStatementVersions]
            ([TenantId], [AdviserId], [Number], [ChangedIn], [FinancialAdviser], [Reliability], [WrittenByUserId], [WrittenByName],
             [WrittenAt], [Created], [CreatedBy])
        VALUES (@{prefix}_tenant, @{prefix}_adviser, {values}, 1, NULL, @{prefix}_adviser, N'Alex Adviser',
                SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A line of 2026-12-23 in <c>@line</c>: the channel, in writing and offered; the two versions and the name of the
    /// Adviser; the acknowledgement (day, channel, note, person, name, time); the withdrawal (person, name, time, note).</summary>
    private static string Line(
        string how = "3, 1, NULL",
        string what = "@statement, NULL, NULL",
        string acknowledgement = "NULL, NULL, NULL, NULL, NULL, NULL",
        string withdrawal = "NULL, NULL, NULL, NULL",
        string customer = "@a_customer") => $"""
        INSERT INTO [DisclosureLines]
            ([PublicId], [TenantId], [CustomerId], [GivenOn], [Channel], [InWriting], [WrittenOffered],
             [StatementVersionId], [AdviserStatementVersionId], [AdviserName],
             [AcknowledgedOn], [AcknowledgedChannel], [AcknowledgementNote], [AcknowledgedByUserId], [AcknowledgedByName], [AcknowledgedAt],
             [WithdrawnByUserId], [WithdrawnByName], [WithdrawnAt], [WithdrawalNote],
             [RecordedByUserId], [RecordedByName], [RecordedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {customer}, '2026-12-23', {how}, {what}, {acknowledgement}, {withdrawal},
                @a_adviser, N'Alex Adviser', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        SET @line = SCOPE_IDENTITY();

        """;

    private static string LineSection(string section) =>
        $"INSERT INTO [DisclosureLineSections] ([LineId], [Section], [TenantId]) VALUES (@line, {section}, @a_tenant);\n";

    private static string InPreparation(string state) => $"""
        INSERT INTO [AdviceRecords]
            ([PublicId], [TenantId], [CustomerId], [Status], [Title], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy],
             [DisclosureState])
        VALUES (NEWID(), @a_tenant, @a_customer, 0, N'Savings', @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test', {state});

        """;

    private static string Given(string state) => $"""
        INSERT INTO [AdviceRecords]
            ([PublicId], [TenantId], [CustomerId], [Status], [Title], [ScopeText], [ScopeExplainedOn], [OtherAdvice],
             [UpdatedByUserId], [UpdatedAt], [GivenOn], [GivenChannel], [GivenAt], [GivenByUserId], [GivenByName],
             [AdviserUserId], [AdviserName], [NetWorthJson], [Created], [CreatedBy], [DisclosureState])
        VALUES (NEWID(), @a_tenant, @a_customer, 1, N'Savings', N'All of it.', '2026-12-20', N'Keep it.',
                @a_adviser, SYSDATETIMEOFFSET(), '2026-12-23', 0, SYSDATETIMEOFFSET(), @a_adviser, N'Alex Adviser',
                @a_adviser, N'Alex Adviser', N'[]', SYSDATETIMEOFFSET(), N'test', {state});

        """;

    private static async Task ColumnIsThereAsync(string table, string column) =>
        (await RunAsync($"SELECT COUNT(*) FROM sys.columns WHERE [object_id] = OBJECT_ID(N'{table}') AND [name] = N'{column}';"))
            .ShouldBe(1);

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
