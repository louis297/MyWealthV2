using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.RiskProfiles;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Risk-profiles §6: the six tables of the risk questionnaire and the assessments (script 0095).</summary>
[Parallelizable]
public class RiskProfilesSchemaTests
{
    private const string Script = "0095_risk_profiles.sql";

    [Test]
    public void SchemaDirectory_Includes0095Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task TheSixTables_AreThere_AndEveryColumnOfAForeignKeyLeadsAnIndex()
    {
        (await RunAsync($"SELECT COUNT(*) FROM sys.tables WHERE [name] IN ({Tables});")).ShouldBe(6);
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
            """)).ShouldBe(16);
    }

    [Test]
    public async Task AVersionNumberBelow1_ViolatesTheCheck_AndTheSameNumberTwice_TheKey()
    {
        await ShouldViolate($"{World()}{Version("0")}", 547, "CK_RiskQuestionnaireVersions_Number");
        await ShouldViolate($"{World()}{Version("1")}", 2627, "UQ_RiskQuestionnaireVersions_TenantId_Number");
        (await CountAsync($"{World()}{Version("2")}", "RiskQuestionnaireVersions")).ShouldBe(2);
    }

    [TestCase("2, N'Growth', NULL, NULL")]
    [TestCase("9, N'Growth', N'Accepts large falls.', 4000")]
    public async Task AProfileInsideTheChecks_Inserts(string values)
    {
        (await CountAsync($"{World()}{Profile(values)}", "RiskQuestionnaireProfiles")).ShouldBe(3);
    }

    [TestCase("-1, N'Growth', NULL, 0", 547, "CK_RiskQuestionnaireProfiles_Position")]
    [TestCase("10, N'Growth', NULL, 0", 547, "CK_RiskQuestionnaireProfiles_Position")]
    [TestCase("2, N'Growth', NULL, -1", 547, "CK_RiskQuestionnaireProfiles_ScoreFrom")]
    [TestCase("2, N'Growth', NULL, 4001", 547, "CK_RiskQuestionnaireProfiles_ScoreFrom")]
    [TestCase("1, N'Growth', NULL, 9", 2627, "UQ_RiskQuestionnaireProfiles_VersionId_Position")]
    [TestCase("2, N'dEFENSIVE', NULL, 9", 2627, "UQ_RiskQuestionnaireProfiles_VersionId_Name")]
    public async Task AProfileOutsideTheChecks_Violates(string values, int number, string constraint)
    {
        await ShouldViolate($"{World()}{Profile(values)}", number, constraint);
    }

    [TestCase("0, 0", 547, "CK_RiskQuestionnaireQuestions_Number")]
    [TestCase("41, 0", 547, "CK_RiskQuestionnaireQuestions_Number")]
    [TestCase("3, -1", 547, "CK_RiskQuestionnaireQuestions_Kind")]
    [TestCase("3, 2", 547, "CK_RiskQuestionnaireQuestions_Kind")]
    [TestCase("2, 0", 2627, "UQ_RiskQuestionnaireQuestions_VersionId_Number")]
    public async Task AQuestionOutsideTheChecks_Violates(string values, int number, string constraint)
    {
        await ShouldViolate($"{World()}{Question(values)}", number, constraint);
    }

    [TestCase("2, 0, NULL")]
    [TestCase("6, 100, NULL")]
    [TestCase("2, NULL, @low")]
    [TestCase("2, NULL, NULL")]
    public async Task AnAnswerInsideTheChecks_Inserts(string values)
    {
        (await CountAsync($"{World()}{Answer(values)}", "RiskQuestionnaireAnswers")).ShouldBe(3);
    }

    [TestCase("0, 1, NULL", 547, "CK_RiskQuestionnaireAnswers_Number")]
    [TestCase("7, 1, NULL", 547, "CK_RiskQuestionnaireAnswers_Number")]
    [TestCase("2, -1, NULL", 547, "CK_RiskQuestionnaireAnswers_Score")]
    [TestCase("2, 101, NULL", 547, "CK_RiskQuestionnaireAnswers_Score")]
    [TestCase("2, 1, @low", 547, "CK_RiskQuestionnaireAnswers_ScoreOrCeiling")]
    [TestCase("1, 1, NULL", 2627, "UQ_RiskQuestionnaireAnswers_QuestionId_Number")]
    public async Task AnAnswerOutsideTheChecks_Violates(string values, int number, string constraint)
    {
        await ShouldViolate($"{World()}{Answer(values)}", number, constraint);
    }

    [Test]
    public async Task AnAssessmentInsideTheChecks_Inserts()
    {
        var rows = World() + Assessment() + Assessment(profile: "@high", reason: "N'Agreed.'")
                   + Assessment(withdrawal: "@a_adviser, SYSDATETIMEOFFSET(), N'Twice.'");

        (await CountAsync(rows, "RiskProfileAssessments")).ShouldBe(3);
    }

    [Test]
    public async Task AnAssessmentOutsideTheChecks_Violates()
    {
        await ShouldViolate(World() + Assessment(score: "-1"), 547, "CK_RiskProfileAssessments_Score");
        await ShouldViolate(World() + Assessment(profile: "@high"), 547, "CK_RiskProfileAssessments_Reason");
        await ShouldViolate(World() + Assessment(reason: "N'Agreed.'"), 547, "CK_RiskProfileAssessments_Reason");
        foreach (var withdrawal in new[]
                 {
                     "@a_adviser, NULL, NULL", "NULL, SYSDATETIMEOFFSET(), NULL", "NULL, NULL, N'Twice.'",
                     "@a_adviser, SYSDATETIMEOFFSET(), NULL", "NULL, SYSDATETIMEOFFSET(), N'Twice.'"
                 })
        {
            await ShouldViolate(World() + Assessment(withdrawal: withdrawal), 547, "CK_RiskProfileAssessments_Withdrawal");
        }
    }

    [Test]
    public async Task TwoAnswersToOneQuestion_ViolateTheKey()
    {
        const string answer = """
            INSERT INTO [RiskProfileAssessmentAnswers] ([AssessmentId], [QuestionId], [AnswerId], [TenantId])
            VALUES (@assessment, @question, @answer, @a_tenant);

            """;
        (await CountAsync(World() + Assessment() + answer, "RiskProfileAssessmentAnswers")).ShouldBe(1);
        await ShouldViolate(World() + Assessment() + answer + answer, 2627, "PK_RiskProfileAssessmentAnswers");
    }

    [Test]
    public async Task EfRoundTrip_StoresAVersionWithItsFirstAssessment_AndAWithdrawalMovesTheRowVersion()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("RiskProfilesEf");
        await db.ApplyAllAsync();
        (await db.ReadAsync("SELECT 1 FROM sys.tables WHERE [name] = N'RiskProfileAssessments'")).Count.ShouldBe(1);
        var ids = (await db.ReadAsync($"""
            {ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12])}
            SELECT @a_tenant, @a_customer, @a_adviser;
            """)).Single().Select(Convert.ToInt32).ToArray();
        var (tenantId, customerId, adviserId) = (ids[0], ids[1], ids[2]);
        var at = new DateTimeOffset(2026, 12, 23, 3, 40, 0, TimeSpan.Zero);
        int[] kiri = [4, 4, 4, 4, 3, 3, 2, 2, 2, 2];
        var assessment = RiskProfileAssessment.Record(
            RiskQuestionnaireVersion.Starting(tenantId), customerId,
            kiri.Select((answer, index) => new RiskAnswerChoice(index + 1, answer)).ToList(),
            new DateOnly(2026, 12, 23), "Balanced", "Agreed.", "By phone.", adviserId, at);
        assessment.CreatedBy = assessment.Version.CreatedBy = "test";
        await using (var context = OpenDb(db.ConnectionString))
        {
            context.RiskProfileAssessments.Add(assessment);
            await context.SaveChangesAsync();
        }

        byte[] rowVersion;
        await using (var context = OpenDb(db.ConnectionString))
        {
            var stored = await Load(context);
            rowVersion = stored.RowVersion;
            (stored.TenantId, stored.CustomerId, stored.StatedOn, stored.Score).ShouldBe(
                (tenantId, customerId, new DateOnly(2026, 12, 23), 21));
            (stored.ScoreProfile.Name, stored.Ceiling?.Name, stored.WorkedOutProfile.Name, stored.Profile.Name).ShouldBe(
                ("Growth", "Conservative", "Conservative", "Balanced"));
            (stored.Reason, stored.Note, stored.RecordedAt, stored.IsWithdrawn).ShouldBe(("Agreed.", "By phone.", at, false));
            stored.AnswersInOrder().Select(row => row.Answer.Number).ShouldBe(kiri);
            stored.CeilingFrom().ShouldBe([8]);
            (stored.Departure(), stored.AboveCeiling()).ShouldBe((RiskProfileDeparture.Higher, true));
            (stored.Version.Number, stored.Version.LowestScore(), stored.Version.HighestScore()).ShouldBe((1, 0, 28));
            stored.Withdraw(adviserId, at.AddHours(1), "Twice.");
            await context.SaveChangesAsync();
        }

        await using (var context = OpenDb(db.ConnectionString))
        {
            var stored = await Load(context);
            stored.RowVersion.ShouldNotBe(rowVersion);
            (stored.WithdrawnByUserId, stored.WithdrawnAt, stored.WithdrawalNote).ShouldBe((adviserId, at.AddHours(1), "Twice."));
        }
    }

    private const string Tables =
        "N'RiskQuestionnaireVersions', N'RiskQuestionnaireProfiles', N'RiskQuestionnaireQuestions', N'RiskQuestionnaireAnswers', N'RiskProfileAssessments', N'RiskProfileAssessmentAnswers'";

    private static async Task<RiskProfileAssessment> Load(ApplicationDbContext context)
    {
        await context.RiskQuestionnaireVersions.Include(row => row.Profiles).LoadAsync();
        await context.RiskQuestionnaireVersions
            .Include(row => row.Questions).ThenInclude(question => question.Answers).LoadAsync();
        return await context.RiskProfileAssessments.Include(row => row.Answers).SingleAsync();
    }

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

    /// <summary>A tenant (<c>@a_*</c> from <see cref="ScratchSchemaDatabase.TenantRows"/>) with version 1 (<c>@version</c>), the
    /// profiles <c>@low</c> and <c>@high</c>, a tolerance question (<c>@question</c>) with one answer (<c>@answer</c>) and a
    /// capacity question with one.</summary>
    private static string World() => ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12]) + """
        DECLARE @version int, @low int, @high int, @question int, @answer int, @assessment int;

        """ + Version("1") + "SET @version = SCOPE_IDENTITY();\n"
        + Profile("0, N'Defensive', NULL, 0") + "SET @low = SCOPE_IDENTITY();\n"
        + Profile("1, N'Balanced', NULL, 5") + "SET @high = SCOPE_IDENTITY();\n"
        + Question("2, 1") + "SET @question = SCOPE_IDENTITY();\n" + Answer("1, NULL, @low")
        + Question("1, 0") + "SET @question = SCOPE_IDENTITY();\n" + Answer("1, 0, NULL") + "SET @answer = SCOPE_IDENTITY();\n";

    private static string Version(string number) => $"""
        INSERT INTO [RiskQuestionnaireVersions] ([TenantId], [Number], [Name], [Created], [CreatedBy])
        VALUES (@a_tenant, {number}, N'Questionnaire', SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A profile: the position, the name, the description and the lowest sum.</summary>
    private static string Profile(string values) => $"""
        INSERT INTO [RiskQuestionnaireProfiles] ([TenantId], [VersionId], [Position], [Name], [Description], [ScoreFrom])
        VALUES (@a_tenant, @version, {values});

        """;

    /// <summary>A question: the number and the kind.</summary>
    private static string Question(string values) => $"""
        INSERT INTO [RiskQuestionnaireQuestions] ([TenantId], [VersionId], [Number], [Kind], [Text])
        VALUES (@a_tenant, @version, {values}, N'What?');

        """;

    /// <summary>An answer of the last question: the number, the score and the ceiling.</summary>
    private static string Answer(string values) => $"""
        INSERT INTO [RiskQuestionnaireAnswers] ([TenantId], [QuestionId], [Number], [Score], [CeilingProfileId], [Text])
        VALUES (@a_tenant, @question, {values}, N'That.');

        """;

    private static string Assessment(
        string score = "0", string profile = "@low", string reason = "NULL", string withdrawal = "NULL, NULL, NULL") => $"""
        INSERT INTO [RiskProfileAssessments]
            ([PublicId], [TenantId], [CustomerId], [VersionId], [StatedOn], [Score], [ScoreProfileId], [CeilingProfileId],
             [WorkedOutProfileId], [ProfileId], [Reason], [RecordedByUserId], [RecordedAt],
             [WithdrawnByUserId], [WithdrawnAt], [WithdrawalNote], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_customer, @version, '2026-12-23', {score}, @low, NULL, @low, {profile}, {reason},
                @a_adviser, SYSDATETIMEOFFSET(), {withdrawal}, SYSDATETIMEOFFSET(), N'test');
        SET @assessment = SCOPE_IDENTITY();

        """;

    private static ApplicationDbContext OpenDb(string connectionString) =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connectionString).Options);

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
