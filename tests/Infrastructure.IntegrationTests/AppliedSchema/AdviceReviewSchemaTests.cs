using Microsoft.Data.SqlClient;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Advice-review §6: the advice review reasons and the no-new-advice decisions of a Customer, the time of the last
/// check, and the advice review settings of a Tenant (script 0102).</summary>
[Parallelizable]
public class AdviceReviewSchemaTests
{
    private const string Script = "0102_advice_review.sql";

    private const string Tables = "N'AdviceReviewReasons', N'AdviceReviewDecisions', N'AdviceReviewChecks'";

    private const string TenantColumns =
        "[AdviceReviewMonths], [RiskProfileReviewMonths], [AdviceReviewFactFindChanged], [AdviceReviewRiskProfileChanged], "
        + "[AdviceReviewSuitedProfilesChanged], [AdviceReviewPortfolioWeightsChanged], [AdviceReviewAssignedWithoutAdvice]";

    [Test]
    public void SchemaDirectory_Includes0102Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task TheThreeTables_AreThere_AndEmpty()
    {
        (await RunAsync($"SELECT COUNT(*) FROM sys.tables WHERE [name] IN ({Tables});")).ShouldBe(3);
        (await RunAsync($"""
            SELECT SUM(p.[rows]) FROM sys.partitions p
            JOIN sys.tables t ON t.[object_id] = p.[object_id]
            WHERE t.[name] IN ({Tables});
            """)).ShouldBe(0L);
    }

    /// <summary>§6: every FK is RESTRICT, and each FK column that no key leads with has an index.</summary>
    [Test]
    public async Task EveryForeignKey_IsRestrict_AndItsColumnLeadsAnIndex()
    {
        (await RunAsync($"SELECT COUNT(*) FROM sys.tables WHERE [name] IN ({Tables});")).ShouldBe(3);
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

    [TestCase(0, "@record", "NULL")]
    [TestCase(1, "@record", "NULL")]
    [TestCase(2, "@record", "NULL")]
    [TestCase(3, "NULL", "NULL")]
    [TestCase(4, "@record", "NULL")]
    [TestCase(5, "@record", "@assignment")]
    [TestCase(6, "@record", "@assignment")]
    [TestCase(7, "NULL", "@assignment")]
    [TestCase(8, "@record", "@assignment")]
    public async Task AReasonOfEachKindTheCheckWrites_InsertsWithWhatItIsAbout(int kind, string record, string assignment)
    {
        (await CountAsync($"{World()}{Reason(kind, record, assignment)}", "AdviceReviewReasons")).ShouldBe(1);
    }

    [TestCase(0, "NULL", "NULL")]
    [TestCase(0, "@record", "@assignment")]
    [TestCase(1, "NULL", "NULL")]
    [TestCase(2, "NULL", "@assignment")]
    [TestCase(3, "@record", "NULL")]
    [TestCase(3, "NULL", "@assignment")]
    [TestCase(4, "NULL", "NULL")]
    [TestCase(5, "@record", "NULL")]
    [TestCase(6, "NULL", "@assignment")]
    [TestCase(7, "@record", "@assignment")]
    [TestCase(7, "NULL", "NULL")]
    [TestCase(8, "NULL", "@assignment")]
    [TestCase(8, "@record", "NULL")]
    public async Task AReasonAboutSomethingElseThanItsKindAsks_Violates(int kind, string record, string assignment)
    {
        await ShouldViolate($"{World()}{Reason(kind, record, assignment)}", 547, "CK_AdviceReviewReasons_About");
    }

    [Test]
    public async Task TwoReasonsOfOneCustomerKindAndKey_AreRefused_AndAnotherKeyOrKindIsNot()
    {
        (await CountAsync(
            $"{World()}{Reason(0, "@record")}{Reason(0, "@record", key: "N'another'")}{Reason(1, "@record")}",
            "AdviceReviewReasons")).ShouldBe(3);
        await ShouldViolate(
            $"{World()}{Reason(0, "@record")}{Reason(0, "@record")}", 2601, "UX_AdviceReviewReasons_CustomerId_Kind_FactKey");
    }

    [Test]
    public async Task TwoReasonsAPersonRaises_Insert()
    {
        (await CountAsync($"{World()}{PersonReason()}{PersonReason()}", "AdviceReviewReasons")).ShouldBe(2);
    }

    [TestCase("N'key'", "@a_adviser, N'Adviser', N'The customer sold their business.'")]
    [TestCase("NULL", "@a_adviser, N'Adviser', NULL")]
    [TestCase("NULL", "@a_adviser, NULL, N'The customer sold their business.'")]
    [TestCase("NULL", "NULL, NULL, N'The customer sold their business.'")]
    public async Task AReasonAPersonRaises_WithAKeyOrWithoutThePersonOrTheNote_Violates(string key, string person)
    {
        await ShouldViolate($"{World()}{PersonReason(key, person)}", 547, "CK_AdviceReviewReasons_RaisedBy");
    }

    [TestCase("NULL", "NULL, NULL, NULL")]
    [TestCase("N'key'", "@a_adviser, N'Adviser', NULL")]
    [TestCase("N'key'", "NULL, NULL, N'A note.'")]
    public async Task AReasonTheCheckWrites_WithoutAKeyOrWithAPersonOrANote_Violates(string key, string person)
    {
        await ShouldViolate($"{World()}{Reason(0, "@record", key: key, person: person)}", 547, "CK_AdviceReviewReasons_RaisedBy");
    }

    [Test]
    public async Task AKindOutOfItsRange_Violates()
    {
        await ShouldViolate($"{World()}{Reason(10, "@record")}", 547, "CK_AdviceReviewReasons_");
    }

    [TestCase("0, SYSDATETIMEOFFSET(), N'someone', N'Adviser', @record, NULL")]
    [TestCase("1, SYSDATETIMEOFFSET(), N'someone', N'Adviser', NULL, NULL")]
    [TestCase("2, SYSDATETIMEOFFSET(), N'someone', N'Adviser', NULL, NULL")]
    [TestCase("3, SYSDATETIMEOFFSET(), N'someone', N'Adviser', NULL, @decision")]
    public async Task AReasonClosedInEachWay_IsKept(string closed)
    {
        (await CountAsync($"{World()}{PersonReason()}{Decision()}{Close(1, closed)}", "AdviceReviewReasons", "[Status] = 1"))
            .ShouldBe(1);
    }

    [TestCase(1, "0, NULL, N'someone', N'Adviser', @record, NULL")]
    [TestCase(1, "0, SYSDATETIMEOFFSET(), NULL, N'Adviser', @record, NULL")]
    [TestCase(1, "0, SYSDATETIMEOFFSET(), N'someone', NULL, @record, NULL")]
    [TestCase(1, "NULL, SYSDATETIMEOFFSET(), N'someone', N'Adviser', NULL, NULL")]
    [TestCase(1, "0, SYSDATETIMEOFFSET(), N'someone', N'Adviser', NULL, NULL")]
    [TestCase(1, "0, SYSDATETIMEOFFSET(), N'someone', N'Adviser', @record, @decision")]
    [TestCase(1, "1, SYSDATETIMEOFFSET(), N'someone', N'Adviser', @record, NULL")]
    [TestCase(1, "2, SYSDATETIMEOFFSET(), N'someone', N'Adviser', NULL, @decision")]
    [TestCase(1, "3, SYSDATETIMEOFFSET(), N'someone', N'Adviser', NULL, NULL")]
    [TestCase(1, "3, SYSDATETIMEOFFSET(), N'someone', N'Adviser', @record, @decision")]
    [TestCase(0, "NULL, NULL, N'someone', NULL, NULL, NULL")]
    [TestCase(0, "2, SYSDATETIMEOFFSET(), N'someone', N'Adviser', NULL, NULL")]
    public async Task AStatusWithoutWhatClosedIt_OrWithAnother_Violates(int status, string closed)
    {
        await ShouldViolate(
            $"{World()}{PersonReason()}{Decision()}{Close(status, closed)}", 547, "CK_AdviceReviewReasons_Closed");
    }

    [Test]
    public async Task AStatusAndAWayOutOfTheirRange_Violate()
    {
        await ShouldViolate(
            $"{World()}{PersonReason()}{Close(2, "NULL, NULL, NULL, NULL, NULL, NULL")}", 547, "CK_AdviceReviewReasons_");
        await ShouldViolate(
            $"{World()}{PersonReason()}{Close(1, "4, SYSDATETIMEOFFSET(), N'someone', N'Adviser', NULL, NULL")}", 547,
            "CK_AdviceReviewReasons_");
    }

    [Test]
    public async Task ADecision_KeepsAFactFindVersionAndAnAssessment_OrNone()
    {
        (await CountAsync($"{World()}{Decision()}", "AdviceReviewDecisions", "[FactFindVersionId] IS NULL")).ShouldBe(1);
        (await CountAsync(
            $"{World()}{FactFind()}{Decision("@version")}", "AdviceReviewDecisions", "[FactFindVersionId] = @version")).ShouldBe(1);
    }

    [Test]
    public async Task ACustomer_HasOneCheckRow()
    {
        const string check = """
            INSERT INTO [AdviceReviewChecks] ([CustomerId], [TenantId], [CheckedAt])
            VALUES (@a_customer, @a_tenant, SYSDATETIMEOFFSET());

            """;

        (await CountAsync($"{World()}{check}", "AdviceReviewChecks")).ShouldBe(1);
        await ShouldViolate($"{World()}{check}{check}", 2627, "PK_AdviceReviewChecks");
    }

    [TestCase("AdviceReviewMonths", 0)]
    [TestCase("AdviceReviewMonths", 121)]
    [TestCase("RiskProfileReviewMonths", 0)]
    [TestCase("RiskProfileReviewMonths", 121)]
    public async Task MonthsOutOfTheirRange_Violate(string column, int months)
    {
        await ShouldViolate(
            $"{World()}UPDATE [Tenants] SET [{column}] = {months} WHERE [Id] = @a_tenant;", 547, $"CK_Tenants_{column}");
    }

    [TestCase("NULL")]
    [TestCase("1")]
    [TestCase("120")]
    public async Task MonthsInTheirRange_AndNone_AreKept(string months)
    {
        await TenantColumnsAreThereAsync();

        (await RunAsync($"""
            {World()}
            UPDATE [Tenants] SET [AdviceReviewMonths] = {months}, [RiskProfileReviewMonths] = {months} WHERE [Id] = @a_tenant;
            SELECT @@ROWCOUNT;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task TheTenantsTheScriptMet_GetTheStartingSettings()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("AdviceReviewTenants");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync(ScratchSchemaDatabase.TenantRows("a", "reviewed"));
        await db.ApplyAllAsync();
        (await db.ReadAsync("SELECT [name] FROM sys.columns WHERE [name] = N'AdviceReviewMonths';")).Count.ShouldBe(1);

        var tenants = await db.ReadAsync($"SELECT {TenantColumns} FROM [Tenants];");

        tenants.Select(row => ((int)row[0], (int)row[1], (bool)row[2], (bool)row[3], (bool)row[4], (bool)row[5], (bool)row[6]))
            .ShouldBe([(12, 36, true, true, true, false, false)]);
    }

    private static async Task TenantColumnsAreThereAsync() =>
        (await RunAsync("""
            SELECT COUNT(*) FROM sys.columns
            WHERE [object_id] = OBJECT_ID(N'Tenants')
              AND ([name] LIKE N'AdviceReview%' OR [name] = N'RiskProfileReviewMonths');
            """)).ShouldBe(7);

    /// <summary>A tenant (<c>@a_*</c>) with an advice record in preparation (<c>@record</c>) and an Active assignment
    /// (<c>@assignment</c>) of its Customer.</summary>
    private static string World() => ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12]) + """
        INSERT INTO [AdviceRecords]
            ([PublicId], [TenantId], [CustomerId], [Status], [Title], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_customer, 0, N'Savings', @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @record int = SCOPE_IDENTITY();
        INSERT INTO [AccountPortfolioAssignments]
            ([PublicId], [TenantId], [AccountId], [PortfolioId], [AssignedAt], [AssignedBy], [Created], [CreatedBy], [Status])
        VALUES (NEWID(), @a_tenant, @a_brokerage, @a_portfolio, SYSDATETIMEOFFSET(), N'test', SYSDATETIMEOFFSET(), N'test', 0);
        DECLARE @assignment int = SCOPE_IDENTITY();
        DECLARE @reason int;
        DECLARE @decision int;

        """;

    private static string FactFind() => """
        INSERT INTO [FactFinds] ([TenantId], [CustomerId], [Created], [CreatedBy])
        VALUES (@a_tenant, @a_customer, SYSDATETIMEOFFSET(), N'test');
        DECLARE @factfind int = SCOPE_IDENTITY();
        INSERT INTO [FactFindVersions]
            ([TenantId], [FactFindId], [Number], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy])
        VALUES (@a_tenant, @factfind, 1, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @version int = SCOPE_IDENTITY();

        """;

    /// <summary>An open reason that the check writes: its kind, what it is about, its key, and who raised it with a note.</summary>
    private static string Reason(
        int kind, string record = "NULL", string assignment = "NULL", string key = "N'key'", string person = "NULL, NULL, NULL") => $"""
        INSERT INTO [AdviceReviewReasons]
            ([PublicId], [TenantId], [CustomerId], [Kind], [AdviceRecordId], [AssignmentId], [FactKey], [RaisedAt], [Status],
             [Created], [CreatedBy], [RaisedByUserId], [RaisedByName], [Note])
        VALUES (NEWID(), @a_tenant, @a_customer, {kind}, {record}, {assignment}, {key}, SYSDATETIMEOFFSET(), 0,
                SYSDATETIMEOFFSET(), N'test', {person});
        SET @reason = SCOPE_IDENTITY();

        """;

    /// <summary>An open reason that the Adviser raises, in <c>@reason</c>.</summary>
    private static string PersonReason(
        string key = "NULL", string person = "@a_adviser, N'Adviser', N'The customer sold their business.'") =>
        Reason(9, key: key, person: person);

    /// <summary>A no-new-advice decision in <c>@decision</c>.</summary>
    private static string Decision(string version = "NULL") => $"""
        INSERT INTO [AdviceReviewDecisions]
            ([PublicId], [TenantId], [CustomerId], [DecidedByUserId], [DecidedByName], [DecidedAt], [Note], [FactFindVersionId],
             [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_customer, @a_adviser, N'Adviser', SYSDATETIMEOFFSET(), N'Nothing changes.', {version},
                SYSDATETIMEOFFSET(), N'test');
        SET @decision = SCOPE_IDENTITY();

        """;

    /// <summary>Sets the status of <c>@reason</c>, then how, when, who, the name, the advice record and the decision.</summary>
    private static string Close(int status, string closed)
    {
        var values = closed.Split(", ");
        return $"""
            UPDATE [AdviceReviewReasons]
            SET [Status] = {status}, [ClosedHow] = {values[0]}, [ClosedAt] = {values[1]}, [ClosedBy] = {values[2]},
                [ClosedByName] = {values[3]}, [ClosedByAdviceRecordId] = {values[4]}, [ClosedByDecisionId] = {values[5]}
            WHERE [Id] = @reason;

            """;
    }

    private static async Task ShouldViolate(string statement, int number, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(statement));

        exception.Message.ShouldContain(constraint);
        exception.Number.ShouldBe(number);
    }

    /// <summary>How many rows of <paramref name="table"/> the tenant of <paramref name="statement"/> has after it.</summary>
    private static async Task<object?> CountAsync(string statement, string table, string where = "1 = 1")
    {
        (await RunAsync($"SELECT COUNT(*) FROM sys.tables WHERE [name] = N'{table}';")).ShouldBe(1);
        return await RunAsync($"{statement} SELECT COUNT(*) FROM [{table}] WHERE [TenantId] = @a_tenant AND {where};");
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
