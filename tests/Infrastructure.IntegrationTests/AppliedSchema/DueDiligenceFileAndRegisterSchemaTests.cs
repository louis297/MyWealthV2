using Microsoft.Data.SqlClient;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Due-diligence-file-and-register §6: the ends of a business relationship, the records of a file made and the
/// record keeping settings of a Tenant (script 0091).</summary>
[Parallelizable]
public class DueDiligenceFileAndRegisterSchemaTests
{
    private const string Script = "0091_due_diligence_file_and_register.sql";

    [Test]
    public void SchemaDirectory_Includes0091Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task AnEndInForce_AndAWithdrawnOne_Insert()
    {
        (await RunAsync($"""
            {World()}
            {End(withdrawal: Withdrawal)}
            {End()}
            SELECT COUNT(*) FROM [BusinessRelationshipEnds] WHERE [CustomerId] = @a_customer;
            """)).ShouldBe(2);
    }

    [Test]
    public async Task ASecondEndInForceOfOneCustomer_IsRefused()
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {End()}
            {End()}
            """));

        exception.Number.ShouldBeOneOf(2601, 2627);
        exception.Message.ShouldContain("UX_BusinessRelationshipEnds_CustomerId_InForce");
    }

    [TestCase("@a_adviser, N'Admin', SYSDATETIMEOFFSET(), NULL")]
    [TestCase("NULL, N'Admin', SYSDATETIMEOFFSET(), N'Withdrawn.'")]
    [TestCase("@a_adviser, NULL, SYSDATETIMEOFFSET(), N'Withdrawn.'")]
    [TestCase("@a_adviser, N'Admin', NULL, N'Withdrawn.'")]
    public async Task AWithdrawalWithoutAllFourColumns_ViolatesTheCheck(string withdrawal)
    {
        await ShouldViolate($"{World()}{End(withdrawal: withdrawal)}", "CK_BusinessRelationshipEnds_Withdrawal");
    }

    [Test]
    public async Task AFileWithCopies_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Export(copies: "1, 2, 1")}
            SELECT COUNT(*) FROM [DueDiligenceFileExports] WHERE [CustomerId] = @a_customer AND [WithCopies] = 1;
            """)).ShouldBe(1);
    }

    [TestCase("0, 1, 0")]
    [TestCase("0, 0, 1")]
    [TestCase("1, -1, 0")]
    [TestCase("1, 0, -1")]
    public async Task CountsOfCopiesThatDoNotFit_ViolateTheCheck(string copies)
    {
        await ShouldViolate($"{World()}{Export(copies: copies)}", "CK_DueDiligenceFileExports_Copies");
    }

    [TestCase("[RetentionYears] = 4")]
    [TestCase("[RetentionYears] = 51")]
    [TestCase("[ReviewOverdueDays] = 0")]
    [TestCase("[ReviewOverdueDays] = 366")]
    public async Task ASettingOutOfItsLimits_ViolatesTheCheck(string assignment)
    {
        await ShouldViolate($"""
            {World()}
            INSERT INTO [TenantRecordKeepingSettings] ([TenantId], [RetentionYears], [ReviewOverdueDays]) VALUES (@a_tenant, 5, 30);
            UPDATE [TenantRecordKeepingSettings] SET {assignment} WHERE [TenantId] = @a_tenant;
            """, "CK_TenantRecordKeepingSettings_");
    }

    [Test]
    public async Task SettingsAtTheirLimits_Insert()
    {
        (await RunAsync($"""
            {World()}
            INSERT INTO [TenantRecordKeepingSettings] ([TenantId], [RetentionYears], [ReviewOverdueDays]) VALUES (@a_tenant, 5, 1);
            UPDATE [TenantRecordKeepingSettings] SET [RetentionYears] = 50, [ReviewOverdueDays] = 365 WHERE [TenantId] = @a_tenant;
            SELECT COUNT(*) FROM [TenantRecordKeepingSettings] WHERE [TenantId] = @a_tenant;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task TheTenantsTheScriptMet_GetTheStartingSettings_AndANewOneGetsNone()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("RecordKeepingTenants");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync(ScratchSchemaDatabase.TenantRows("a", "kept"));
        await db.ApplyAllAsync();
        await db.ExecuteAsync(ScratchSchemaDatabase.TenantRows("b", "later"));

        var settings = await db.ReadAsync("""
            SELECT t.[Code], s.[RetentionYears], s.[ReviewOverdueDays]
            FROM [Tenants] t JOIN [TenantRecordKeepingSettings] s ON s.[TenantId] = t.[Id];
            """);
        settings.Count.ShouldBe(1);
        settings[0].ShouldBe(new object[] { "kept", 5, 30 });
    }

    private const string Withdrawal = "@a_adviser, N'Admin', SYSDATETIMEOFFSET(), N'Withdrawn.'";

    private static async Task ShouldViolate(string statement, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(statement));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    private static string World() => ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12]);

    /// <summary>An end of the relationship of the Customer of the world; <paramref name="withdrawal"/> is who withdrew it,
    /// the name, when and the note.</summary>
    private static string End(string withdrawal = "NULL, NULL, NULL, NULL") => $"""
        INSERT INTO [BusinessRelationshipEnds]
            ([PublicId], [TenantId], [CustomerId], [EndedOn], [Note], [RecordedByUserId], [RecordedByName], [RecordedAt],
             [WithdrawnByUserId], [WithdrawnByName], [WithdrawnAt], [WithdrawalNote], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_customer, '2027-08-14', N'Ended.', @a_adviser, N'Admin', SYSDATETIMEOFFSET(),
                {withdrawal}, SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A record of a file made of the Customer of the world; <paramref name="copies"/> is <c>WithCopies</c>,
    /// <c>CopiesIncluded</c> and <c>CopiesMissing</c>.</summary>
    private static string Export(string copies = "0, 0, 0") => $"""
        INSERT INTO [DueDiligenceFileExports]
            ([PublicId], [TenantId], [CustomerId], [MadeByUserId], [MadeByName], [MadeAt], [Reason], [WithCopies],
             [CopiesIncluded], [CopiesMissing], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_customer, @a_adviser, N'Admin', SYSDATETIMEOFFSET(), N'Notice.', {copies},
                SYSDATETIMEOFFSET(), N'test');

        """;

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
