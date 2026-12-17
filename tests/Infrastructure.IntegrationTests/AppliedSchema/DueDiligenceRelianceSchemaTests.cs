using Microsoft.Data.SqlClient;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Due-diligence-reliance §6: the reliance arrangements of a Tenant, a verification by reliance with its
/// verification records, the review reason RelianceEnded and the form of a file made (script 0093).</summary>
[Parallelizable]
public class DueDiligenceRelianceSchemaTests
{
    private const string Script = "0093_due_diligence_reliance.sql";

    [Test]
    public void SchemaDirectory_Includes0093Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task AnInwardAndAnOutwardArrangement_AndAnEndedOne_Insert()
    {
        (await RunAsync($"""
            {World()}
            {Arrangement()}
            {Arrangement(direction: 1, basis: 0, note: "NULL")}
            {Arrangement(end: Ended)}
            SELECT COUNT(*) FROM [RelianceArrangements] WHERE [TenantId] = @a_tenant;
            """)).ShouldBe(3);
    }

    [TestCase(2, 0)]
    [TestCase(0, 4)]
    public async Task ADirectionOrABasisOutOfItsNames_ViolatesTheCheck(int direction, int basis)
    {
        await ShouldViolate(
            $"{World()}{Arrangement(direction: direction, basis: basis)}",
            direction == 2 ? "CK_RelianceArrangements_Direction" : "CK_RelianceArrangements_Basis");
    }

    [TestCase(1, "'AU'")]
    [TestCase(0, "'NZ'")]
    public async Task AnOverseasEquivalentOutwardOrInNewZealand_ViolatesTheCheck(int direction, string country)
    {
        await ShouldViolate(
            $"{World()}{Arrangement(direction: direction, basis: 1, country: country)}",
            "CK_RelianceArrangements_OverseasEquivalent");
    }

    [Test]
    public async Task AnOverseasEquivalentInwardElsewhere_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Arrangement(basis: 1, country: "'AU'")}
            SELECT COUNT(*) FROM [RelianceArrangements] WHERE [TenantId] = @a_tenant AND [Basis] = 1;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task AnInwardArrangementWithNoNote_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Arrangement(note: "NULL")}", "CK_RelianceArrangements_Note");
    }

    [TestCase("'2027-09-30', NULL, N'Morgan', SYSDATETIMEOFFSET(), N'Gone.'")]
    [TestCase("'2027-09-30', @a_adviser, NULL, SYSDATETIMEOFFSET(), N'Gone.'")]
    [TestCase("'2027-09-30', @a_adviser, N'Morgan', NULL, N'Gone.'")]
    [TestCase("'2027-09-30', @a_adviser, N'Morgan', SYSDATETIMEOFFSET(), NULL")]
    [TestCase("NULL, @a_adviser, N'Morgan', SYSDATETIMEOFFSET(), N'Gone.'")]
    public async Task AnEndWithoutAllFiveColumns_ViolatesTheCheck(string end)
    {
        await ShouldViolate($"{World()}{Arrangement(end: end)}", "CK_RelianceArrangements_End");
    }

    [Test]
    public async Task AnEndBeforeTheDayAgreed_ViolatesTheCheck()
    {
        await ShouldViolate(
            $"{World()}{Arrangement(end: "'2027-02-28', @a_adviser, N'Morgan', SYSDATETIMEOFFSET(), N'Gone.'")}",
            "CK_RelianceArrangements_EndedOn");
    }

    [Test]
    public async Task AVerificationByReliance_WithItsRecords_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Arrangement()}
            {Verification(method: 4, reliance: "@arrangement, N'Kauri Wealth Limited'", reference: "N'KW-004417'",
                request: Request, receipt: Receipt)}
            INSERT INTO [DueDiligenceVerificationDocuments] ([VerificationId], [DocumentId], [TenantId], [WithRecords])
            VALUES (@verification, @document, @a_tenant, 1);
            SELECT COUNT(*) FROM [DueDiligenceVerifications] WHERE [Method] = 4 AND [RecordsReceivedOn] IS NOT NULL;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task ADocumentOfAVerification_DoesNotComeWithItsRecords_ByDefault()
    {
        (await RunAsync($"""
            {World()}
            {Verification()}
            INSERT INTO [DueDiligenceVerificationDocuments] ([VerificationId], [DocumentId], [TenantId])
            VALUES (@verification, @document, @a_tenant);
            SELECT COUNT(*) FROM [DueDiligenceVerificationDocuments] WHERE [VerificationId] = @verification AND [WithRecords] = 0;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task AMethodOutOfItsNames_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(method: 5)}", "CK_DueDiligenceVerifications_Method");
    }

    [TestCase(4, "NULL, NULL")]
    [TestCase(4, "@arrangement, NULL")]
    [TestCase(0, "@arrangement, N'Kauri Wealth Limited'")]
    public async Task AnArrangementWithoutTheMethodReliance_OrTheMethodWithoutOne_ViolatesTheCheck(int method, string reliance)
    {
        await ShouldViolate(
            $"{World()}{Arrangement()}{Verification(method: method, reliance: reliance)}",
            "CK_DueDiligenceVerifications_Reliance");
    }

    [Test]
    public async Task ASourceReferenceOnAnotherMethodThanElectronicOrReliance_ViolatesTheCheck()
    {
        await ShouldViolate(
            $"{World()}{Verification(reference: "N'KW-004417'")}",
            "CK_DueDiligenceVerifications_SourceReference");
    }

    [TestCase("'2027-03-10', NULL, N'Alex', SYSDATETIMEOFFSET()", "CK_DueDiligenceVerifications_RecordsRequest")]
    [TestCase("NULL, @a_adviser, N'Alex', SYSDATETIMEOFFSET()", "CK_DueDiligenceVerifications_RecordsRequest")]
    public async Task ARequestWithoutAllFourColumns_ViolatesTheCheck(string request, string constraint)
    {
        await ShouldViolate(
            $"{World()}{Arrangement()}{Verification(method: 4, reliance: Reliance, request: request)}",
            constraint);
    }

    [Test]
    public async Task AReceiptWithoutAllFourColumns_ViolatesTheCheck()
    {
        await ShouldViolate(
            $"{World()}{Arrangement()}{Verification(method: 4, reliance: Reliance, receipt: "'2027-03-12', @a_adviser, NULL, SYSDATETIMEOFFSET(), NULL")}",
            "CK_DueDiligenceVerifications_RecordsReceipt");
    }

    [Test]
    public async Task RecordsOnAnotherMethod_ViolateTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(request: Request)}", "CK_DueDiligenceVerifications_Records");
    }

    [Test]
    public async Task ARecordsNoteWithoutAReceipt_ViolatesTheCheck()
    {
        await ShouldViolate(
            $"{World()}{Arrangement()}{Verification(method: 4, reliance: Reliance, request: Request, receipt: "NULL, NULL, NULL, NULL, N'A scan.'")}",
            "CK_DueDiligenceVerifications_RecordsNote");
    }

    [Test]
    public async Task AReceiptBeforeItsRequest_ViolatesTheCheck()
    {
        await ShouldViolate(
            $"{World()}{Arrangement()}{Verification(method: 4, reliance: Reliance, request: Request, receipt: "'2027-03-09', @a_adviser, N'Alex', SYSDATETIMEOFFSET(), NULL")}",
            "CK_DueDiligenceVerifications_RecordsOrder");
    }

    [Test]
    public async Task AReasonOfTheKindRelianceEnded_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Arrangement(end: Ended)}
            {Verification(method: 4, reliance: Reliance)}
            {Reason(8, "@verification, @arrangement")}
            SELECT COUNT(*) FROM [DueDiligenceReviewReasons] WHERE [Kind] = 8;
            """)).ShouldBe(1);
    }

    [TestCase(8, "@verification, NULL")]
    [TestCase(8, "NULL, @arrangement")]
    [TestCase(4, "@verification, @arrangement")]
    public async Task AReasonWhoseDetailDoesNotFitItsKind_ViolatesTheCheck(int kind, string detail)
    {
        await ShouldViolate(
            $"{World()}{Arrangement(end: Ended)}{Verification(method: 4, reliance: Reliance)}{Reason(kind, detail)}",
            "CK_DueDiligenceReviewReasons_Detail");
    }

    [Test]
    public async Task AKindOutOfItsNames_ViolatesTheCheck()
    {
        await ShouldViolate(
            $"{World()}{Arrangement()}{Verification(method: 4, reliance: Reliance)}{Reason(9, "NULL, NULL")}",
            "CK_DueDiligenceReviewReasons_Kind");
    }

    [Test]
    public async Task AWholeFileAndARelianceFile_Insert()
    {
        (await RunAsync($"""
            {World()}
            {Arrangement(direction: 1, basis: 0, note: "NULL")}
            {Export()}
            {Export("1, @arrangement, N'Harbour Trustees Limited', '2027-05-04'")}
            SELECT COUNT(*) FROM [DueDiligenceFileExports] WHERE [CustomerId] = @a_customer;
            """)).ShouldBe(2);
    }

    [TestCase("2, NULL, NULL, NULL", "CK_DueDiligenceFileExports_Form")]
    [TestCase("1, NULL, NULL, NULL", "CK_DueDiligenceFileExports_Reliance")]
    [TestCase("0, @arrangement, N'Harbour Trustees Limited', NULL", "CK_DueDiligenceFileExports_Reliance")]
    [TestCase("0, NULL, NULL, '2027-05-04'", "CK_DueDiligenceFileExports_RequestedOn")]
    public async Task AFileOfAShapeThatDoesNotFitItsForm_ViolatesTheCheck(string form, string constraint)
    {
        await ShouldViolate(
            $"{World()}{Arrangement(direction: 1, basis: 0, note: "NULL")}{Export(form)}",
            constraint);
    }

    [Test]
    public async Task TheFilesAndVerificationsTheScriptMet_AreWholeAndHaveNoArrangement()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("RelianceKeptRows");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync($"""
            {World()}
            INSERT INTO [DueDiligenceFileExports]
                ([PublicId], [TenantId], [CustomerId], [MadeByUserId], [MadeByName], [MadeAt], [Reason], [WithCopies],
                 [CopiesIncluded], [CopiesMissing], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_customer, @a_adviser, N'Admin', SYSDATETIMEOFFSET(), N'Notice.', 0, 0, 0,
                    SYSDATETIMEOFFSET(), N'test');
            INSERT INTO [DueDiligenceVerifications]
                ([PublicId], [TenantId], [PartyId], [SubmissionId], [Method], [VerifiesName], [VerifiesDateOfBirth],
                 [DateOfBirth], [VerifiedOn], [VerifiedByUserId], [VerifiedByName], [RecordedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @party, @submission, 0, 0, 1, '1990-08-12', '2026-12-16', @a_adviser, N'Adviser',
                    SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            INSERT INTO [DueDiligenceVerificationDocuments] ([VerificationId], [DocumentId], [TenantId])
            VALUES (SCOPE_IDENTITY(), @document, @a_tenant);
            """);
        await db.ApplyAllAsync();

        (await db.ReadAsync("SELECT [Form], [RelianceArrangementId], [RequestedOn] FROM [DueDiligenceFileExports];"))
            .ShouldHaveSingleItem().ShouldBe(new object[] { 0, DBNull.Value, DBNull.Value });
        (await db.ReadAsync("SELECT [RelianceArrangementId], [RecordsRequestedOn] FROM [DueDiligenceVerifications];"))
            .ShouldHaveSingleItem().ShouldBe(new object[] { DBNull.Value, DBNull.Value });
        (await db.ReadAsync("SELECT [WithRecords] FROM [DueDiligenceVerificationDocuments];"))
            .ShouldHaveSingleItem().ShouldBe(new object[] { false });
    }

    private const string Ended = "'2027-09-30', @a_adviser, N'Morgan', SYSDATETIMEOFFSET(), N'Gone.'";

    private const string Reliance = "@arrangement, N'Kauri Wealth Limited'";

    private const string Request = "'2027-03-10', @a_adviser, N'Alex', SYSDATETIMEOFFSET()";

    private const string Receipt = "'2027-03-12', @a_adviser, N'Alex', SYSDATETIMEOFFSET(), NULL";

    private static async Task ShouldViolate(string statement, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(statement));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    /// <summary>A tenant (<c>@a_*</c>) with a record of its Customer (<c>@record</c>, <c>@submission</c>,
    /// <c>@party</c>) and a document of the party (<c>@document</c>); <c>@arrangement</c> and <c>@verification</c> are
    /// set by <see cref="Arrangement"/> and <see cref="Verification"/>.</summary>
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
            ([SubmissionId], [PartyId], [TenantId], [FirstName], [FamilyName], [DateOfBirth])
        VALUES (@submission, @party, @a_tenant, N'Robin', N'Tane', '1990-08-12');
        INSERT INTO [DueDiligenceDocuments]
            ([PublicId], [TenantId], [PartyId], [Type], [IssuingCountry], [Number], [NumberNormalized], [ExpiryDate],
             [RecordedByUserId], [RecordedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @party, 0, 'NZ', N'LN112233', N'LN112233', '2031-06-30',
                @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @document int = SCOPE_IDENTITY();
        DECLARE @arrangement int;
        DECLARE @verification int;

        """;

    /// <summary>An arrangement of the tenant in <c>@arrangement</c>, agreed on 1 March 2027; <paramref name="end"/> is
    /// the day, who, the name, when and the note of its end.</summary>
    private static string Arrangement(
        int direction = 0,
        int basis = 0,
        string country = "'NZ'",
        string note = "N'Kauri keeps identity records for five years.'",
        string end = "NULL, NULL, NULL, NULL, NULL") => $"""
        INSERT INTO [RelianceArrangements]
            ([PublicId], [TenantId], [Direction], [Basis], [FirmName], [Country], [Registration], [AgreedOn], [Note],
             [CreatedByUserId], [CreatedByName], [CreatedAt], [EndedOn], [EndedByUserId], [EndedByName], [EndedAt],
             [EndNote], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {direction}, {basis}, N'Kauri Wealth Limited', {country}, N'FSP000000', '2027-03-01',
                {note}, @a_adviser, N'Morgan', SYSDATETIMEOFFSET(), {end}, SYSDATETIMEOFFSET(), N'test');
        SET @arrangement = SCOPE_IDENTITY();

        """;

    /// <summary>A verification of the date of birth of the party in <c>@verification</c>; <paramref name="reliance"/>
    /// is the arrangement and the firm name it kept, <paramref name="request"/> the day, who, the name and when of the
    /// request of the records, and <paramref name="receipt"/> those of the receipt with its note.</summary>
    private static string Verification(
        int method = 0,
        string reliance = "NULL, NULL",
        string reference = "NULL",
        string request = "NULL, NULL, NULL, NULL",
        string receipt = "NULL, NULL, NULL, NULL, NULL") => $"""
        INSERT INTO [DueDiligenceVerifications]
            ([PublicId], [TenantId], [PartyId], [SubmissionId], [Method], [VerifiesName], [VerifiesDateOfBirth],
             [DateOfBirth], [VerifiedOn], [VerifiedByUserId], [VerifiedByName], [RecordedAt], [SourceReference],
             [RelianceArrangementId], [RelianceFirmName],
             [RecordsRequestedOn], [RecordsRequestedByUserId], [RecordsRequestedByName], [RecordsRequestedAt],
             [RecordsReceivedOn], [RecordsReceivedByUserId], [RecordsReceivedByName], [RecordsReceivedAt], [RecordsNote],
             [Note], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @party, @submission, {method}, 0, 1, '1990-08-12', '2027-03-02', @a_adviser,
                N'Adviser', SYSDATETIMEOFFSET(), {reference}, {reliance}, {request}, {receipt},
                {(method == 3 ? "N'Other.'" : "NULL")}, SYSDATETIMEOFFSET(), N'test');
        SET @verification = SCOPE_IDENTITY();

        """;

    /// <summary>An open reason the check writes, of <paramref name="kind"/>, with <paramref name="detail"/> as its
    /// verification and its arrangement.</summary>
    private static string Reason(int kind, string detail) => $"""
        INSERT INTO [DueDiligenceReviewReasons]
            ([PublicId], [TenantId], [RecordId], [Kind], [FactKey], [SubmissionId], [RaisedAt], [VerificationId],
             [RelianceArrangementId], [Status], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @record, {kind}, N'key', @submission, SYSDATETIMEOFFSET(), {detail}, 0,
                SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A record of a file made of the Customer of the world; <paramref name="form"/> is the form, the
    /// arrangement, the firm name it kept and the day the other firm asked.</summary>
    private static string Export(string form = "0, NULL, NULL, NULL") => $"""
        INSERT INTO [DueDiligenceFileExports]
            ([PublicId], [TenantId], [CustomerId], [MadeByUserId], [MadeByName], [MadeAt], [Reason], [WithCopies],
             [CopiesIncluded], [CopiesMissing], [Form], [RelianceArrangementId], [RelianceFirmName], [RequestedOn],
             [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_customer, @a_adviser, N'Admin', SYSDATETIMEOFFSET(), N'Notice.', 0, 0, 0,
                {form}, SYSDATETIMEOFFSET(), N'test');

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
