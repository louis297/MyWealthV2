using Microsoft.Data.SqlClient;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Due-diligence-enhanced §6: the enhanced part and the level of a submission, the indicators a decision keeps,
/// a verification of an address or of a source, the supporting documents and the flag of a risk rating
/// (script 0085).</summary>
[Parallelizable]
public class DueDiligenceEnhancedSchemaTests
{
    private const string Script = "0085_due_diligence_enhanced.sql";

    private const string EnhancedPart =
        "[EnhancedReason] = N'Reason.', [CircumstanceAssessedRisk] = 1, [ExaminesSourceOfWealth] = 1";

    [Test]
    public void SchemaDirectory_Includes0085Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task AnEnhancedApproval_WithItsPartAndTheIndicators_Inserts()
    {
        (await RunAsync($"""
            {World()}
            UPDATE [DueDiligenceSubmissions] SET {EnhancedPart}, [SourceOfWealth] = N'Sold a business.' WHERE [Id] = @submission;
            {Approve(level: "1", shown: "1, 0, 0")}
            SELECT COUNT(*) FROM [DueDiligenceSubmissions] WHERE [Id] = @submission AND [Level] = 1;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task AnEnhancedReasonWithoutACircumstance_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            UPDATE [DueDiligenceSubmissions] SET [EnhancedReason] = N'Reason.', [ExaminesSourceOfFunds] = 1 WHERE [Id] = @submission;
            """, "CK_DueDiligenceSubmissions_Enhanced");
    }

    [Test]
    public async Task AnEnhancedReasonWithoutAnExaminedSource_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            UPDATE [DueDiligenceSubmissions] SET [EnhancedReason] = N'Reason.', [CircumstanceHighRiskCountry] = 1 WHERE [Id] = @submission;
            """, "CK_DueDiligenceSubmissions_Enhanced");
    }

    [Test]
    public async Task ACircumstanceWithoutAReason_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            UPDATE [DueDiligenceSubmissions] SET [CircumstancePoliticallyExposedPerson] = 1 WHERE [Id] = @submission;
            """, "CK_DueDiligenceSubmissions_Enhanced");
    }

    [Test]
    public async Task AnEnhancedLevelWithoutAnEnhancedPart_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Approve(level: "1")}", "CK_DueDiligenceSubmissions_Level");
    }

    [Test]
    public async Task AStandardLevelWithAnEnhancedPart_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            UPDATE [DueDiligenceSubmissions] SET {EnhancedPart} WHERE [Id] = @submission;
            {Approve(level: "0")}
            """, "CK_DueDiligenceSubmissions_Level");
    }

    [Test]
    public async Task IndicatorsPartlyKept_ViolateTheCheck()
    {
        await ShouldViolate($"{World()}{Approve(shown: "1, NULL, 0")}", "CK_DueDiligenceSubmissions_Shown");
    }

    [Test]
    public async Task IndicatorsOnASubmissionNotDecided_ViolateTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            UPDATE [DueDiligenceSubmissions]
            SET [ShownAddressOverseas] = 0, [ShownTaxResidencyOverseas] = 0, [ShownHighRiskRating] = 0
            WHERE [Id] = @submission;
            """, "CK_DueDiligenceSubmissions_Shown");
    }

    [Test]
    public async Task AVerificationOfTheAddressAlone_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Verification(address: "1, N'1 Example Street', NULL, NULL, NULL, 'AU'")}
            SELECT COUNT(*) FROM [DueDiligenceVerifications] WHERE [Id] = @verification AND [VerifiesAddress] = 1;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task AVerificationOfTheAddressWithoutACountry_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(address: "1, N'1 Example Street', NULL, NULL, NULL, NULL")}",
            "CK_DueDiligenceVerifications_Address");
    }

    [Test]
    public async Task AnAddressKeptWithoutItsBit_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            {Verification(name: "1", address: "0, N'1 Example Street', NULL, NULL, NULL, 'AU'")}
            """, "CK_DueDiligenceVerifications_Address");
    }

    [Test]
    public async Task AThirdLineWithoutASecond_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(address: "1, N'1 Example Street', NULL, N'Sydney', NULL, 'AU'")}",
            "CK_DueDiligenceVerifications_AddressLines");
    }

    [Test]
    public async Task AVerificationOfASourceWithoutItsText_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(sources: "1, 0, NULL, NULL", note: "N'Seen.'")}",
            "CK_DueDiligenceVerifications_SourceOfWealth");
    }

    [Test]
    public async Task ASourceOfFundsKeptWithoutItsBit_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            {Verification(name: "1", sources: "0, 0, NULL, N'Savings.'", note: "N'Seen.'")}
            """, "CK_DueDiligenceVerifications_SourceOfFunds");
    }

    [Test]
    public async Task AVerificationOfASourceWithoutANote_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(sources: "0, 1, NULL, N'Savings.'", note: "NULL", method: "0")}",
            "CK_DueDiligenceVerifications_SourceNote");
    }

    [Test]
    public async Task AVerificationOfBothSourcesWithANote_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Verification(sources: "1, 1, N'Sold a business.', N'Proceeds of the sale.'", note: "N'Seen the agreement.'")}
            SELECT COUNT(*) FROM [DueDiligenceVerifications] WHERE [Id] = @verification;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task ASupportingDocumentWithADescription_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Document(type: "14")}
            SELECT COUNT(*) FROM [DueDiligenceDocuments] WHERE [Id] = @document AND [Type] = 14;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task ATwentyFourthType_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Document(type: "23")}", "CK_DueDiligenceDocuments_Type");
    }

    [Test]
    public async Task ASupportingDocumentWithANumber_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Document(type: "11", number: "N'123'")}", "CK_DueDiligenceDocuments_Supporting");
    }

    [Test]
    public async Task ASupportingDocumentWithoutADescription_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Document(type: "17", description: "NULL")}", "CK_DueDiligenceDocuments_Supporting");
    }

    [Test]
    public async Task ARemovedSupportingDocument_KeepsNoDescription()
    {
        (await RunAsync($"""
            {World()}
            {Document(type: "17", description: "NULL", removed: true)}
            SELECT COUNT(*) FROM [DueDiligenceDocuments] WHERE [Id] = @document;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task TheRatingsTheScriptMet_RequireTheEnhancedLevel_ByBand()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("DueDiligenceEnhancedRatings");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync($"""
            {ScratchSchemaDatabase.TenantRows("a", "rated")}
            INSERT INTO [TenantRiskRatings] ([TenantId], [Position], [Name], [Band])
            VALUES (@a_tenant, 0, N'Low', 0), (@a_tenant, 1, N'Medium', 1), (@a_tenant, 2, N'High', 2), (@a_tenant, 3, N'Severe', 2);
            """);
        await db.ApplyAllAsync();

        var rows = await db.ReadAsync(
            "SELECT [Name], [RequiresEnhanced] FROM [TenantRiskRatings] ORDER BY [Position];");

        rows.Select(row => ((string)row[0], (bool)row[1])).ShouldBe(
            [("Low", false), ("Medium", false), ("High", true), ("Severe", true)]);
    }

    private static async Task ShouldViolate(string statement, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(statement));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    /// <summary>A tenant (<c>@a_*</c>) with a record of its Customer in preparation: <c>@record</c>,
    /// <c>@submission</c>, <c>@party</c>, with a name, a date of birth and an address in Australia.</summary>
    private static string World() => ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12]) + """
        INSERT INTO [DueDiligenceRecords] ([TenantId], [CustomerId], [HolderKind], [Created], [CreatedBy])
        VALUES (@a_tenant, @a_customer, 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @record int = SCOPE_IDENTITY();
        INSERT INTO [DueDiligenceSubmissions] ([TenantId], [RecordId], [Number], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy])
        VALUES (@a_tenant, @record, 1, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @submission int = SCOPE_IDENTITY();
        INSERT INTO [DueDiligenceParties] ([PublicId], [TenantId], [RecordId], [Kind], [Role], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @record, 0, 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @party int = SCOPE_IDENTITY();
        INSERT INTO [DueDiligenceSubmissionParties] ([SubmissionId], [PartyId], [TenantId]) VALUES (@submission, @party, @a_tenant);
        INSERT INTO [DueDiligencePersonParticulars]
            ([SubmissionId], [PartyId], [TenantId], [FirstName], [FamilyName], [DateOfBirth], [AddressLine1], [AddressCountry])
        VALUES (@submission, @party, @a_tenant, N'Morgan', N'Tan', '1971-08-02', N'1 Example Street', 'AU');
        DECLARE @verification int;
        DECLARE @document int;

        """;

    /// <summary>Decides <c>@submission</c>, submitted and decided by the Adviser of the world: the four-eyes rule is
    /// the application's.</summary>
    private static string Approve(string level = "0", string shown = "NULL, NULL, NULL")
    {
        var parts = shown.Split(", ");
        return $"""
            UPDATE [DueDiligenceSubmissions]
            SET [Status] = 2,
                [SubmittedByUserId] = @a_adviser, [SubmittedByName] = N'Adviser', [SubmittedAt] = SYSDATETIMEOFFSET(),
                [DecidedByUserId] = @a_adviser, [DecidedByName] = N'Adviser', [DecidedAt] = SYSDATETIMEOFFSET(),
                [AdviserUserId] = @a_adviser, [AdviserName] = N'Adviser', [Level] = {level},
                [RiskRatingName] = N'High', [RiskRatingBand] = 2, [RiskRatingReason] = N'Reason.',
                [ShownAddressOverseas] = {parts[0]}, [ShownTaxResidencyOverseas] = {parts[1]}, [ShownHighRiskRating] = {parts[2]}
            WHERE [Id] = @submission;

            """;
    }

    /// <summary>A verification of <c>@party</c>, by the method <c>Other</c> unless <paramref name="method"/> says. <paramref name="address"/> is the bit, the
    /// four lines and the country; <paramref name="sources"/> the two bits and the two texts.</summary>
    private static string Verification(
        string name = "0",
        string address = "0, NULL, NULL, NULL, NULL, NULL",
        string sources = "0, 0, NULL, NULL",
        string note = "N'Received by email.'",
        string method = "3") => $"""
        INSERT INTO [DueDiligenceVerifications]
            ([PublicId], [TenantId], [PartyId], [SubmissionId], [Method], [VerifiesName], [VerifiesDateOfBirth],
             [FamilyName],
             [VerifiesAddress], [AddressLine1], [AddressLine2], [AddressLine3], [AddressLine4], [AddressCountry],
             [VerifiesSourceOfWealth], [VerifiesSourceOfFunds], [SourceOfWealth], [SourceOfFunds],
             [VerifiedOn], [Note], [VerifiedByUserId], [VerifiedByName], [RecordedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @party, @submission, {method}, {name}, 0,
                {(name == "1" ? "N'Tan'" : "NULL")},
                {address},
                {sources},
                '2026-12-16', {note}, @a_adviser, N'Alex Adviser', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        SET @verification = SCOPE_IDENTITY();

        """;

    private static string Document(
        string type,
        string number = "NULL",
        string description = "N'Agreement for the sale of the shares, 3 March 2026'",
        bool removed = false) => $"""
        INSERT INTO [DueDiligenceDocuments]
            ([PublicId], [TenantId], [PartyId], [Type], [Description], [IssuingCountry], [Number], [NumberNormalized],
             [RecordedByUserId], [RecordedAt], [RemovedByUserId], [RemovedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @party, {type}, {(removed ? "NULL" : description)}, 'AU', {number}, {number},
                @a_adviser, SYSDATETIMEOFFSET(), {(removed ? "@a_adviser, SYSDATETIMEOFFSET()" : "NULL, NULL")},
                SYSDATETIMEOFFSET(), N'test');
        SET @document = SCOPE_IDENTITY();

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
