using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Due-diligence-evidence §6: the five tables of the evidence of identity (script 0083).</summary>
[Parallelizable]
public class DueDiligenceEvidenceSchemaTests
{
    private const string Script = "0083_due_diligence_evidence.sql";

    [Test]
    public void SchemaDirectory_Includes0083Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task EveryTable_TakesARow()
    {
        (await RunAsync($"""
            {World()}
            {Document()}
            {File()}
            {Verification()}
            INSERT INTO [DueDiligenceVerificationDocuments] ([VerificationId], [DocumentId], [TenantId])
            VALUES (@verification, @document, @a_tenant);
            {Read(kind: "1", file: "@file")}
            {Read(kind: "0", file: "NULL")}
            SELECT COUNT(*) FROM [DueDiligenceDocumentReads] WHERE [DocumentId] = @document;
            """)).ShouldBe(2);
    }

    [Test]
    public async Task ARemovedDocumentWithANumber_ViolatesTheCheck()
    {
        await ShouldViolate(
            $"{World()}{Document(removed: true)}",
            "CK_DueDiligenceDocuments_RemovedHasNoValue");
    }

    [Test]
    public async Task ARemovedDocumentWithNoValue_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Document(number: "NULL", expiryDate: "NULL", removed: true)}
            SELECT COUNT(*) FROM [DueDiligenceDocuments] WHERE [Id] = @document AND [RemovedAt] IS NOT NULL;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task ANumberWithoutItsNormalisedForm_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Document(normalized: "NULL")}", "CK_DueDiligenceDocuments_Number");
    }

    [Test]
    public async Task TwoOfTheThreeFieldsOfACertification_ViolateTheCheck()
    {
        await ShouldViolate($"{World()}{Document(certification: "N'Alex Referee', NULL, '2026-11-28'")}",
            "CK_DueDiligenceDocuments_Certification");
    }

    [Test]
    public async Task AnExpiryDateBeforeTheIssueDate_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Document(issueDate: "'2033-01-01'")}", "CK_DueDiligenceDocuments_ExpiryDate");
    }

    [Test]
    public async Task ATwelfthType_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Document(type: "11")}", "CK_DueDiligenceDocuments_Type");
    }

    [Test]
    public async Task ACopyOfAnotherContentType_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Document()}{File(contentType: "'image/gif'")}",
            "CK_DueDiligenceDocumentFiles_ContentType");
    }

    [Test]
    public async Task AnEmptyCopy_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Document()}{File(size: "0")}", "CK_DueDiligenceDocumentFiles_SizeBytes");
    }

    [Test]
    public async Task TwoCopiesUnderOneStorageKey_ViolateTheKey()
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(
            $"{World()}{Document()}{File(key: "'same/key'")}{File(key: "'same/key'")}"));

        exception.Number.ShouldBe(2627);
        exception.Message.ShouldContain("UQ_DueDiligenceDocumentFiles_StorageKey");
    }

    [Test]
    public async Task AVerificationWithNoParticular_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(name: "0", dateOfBirth: "0", familyName: "NULL", born: "NULL")}",
            "CK_DueDiligenceVerifications_Verifies");
    }

    [Test]
    public async Task AVerificationOfTheNameWithoutAFamilyName_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(familyName: "NULL")}", "CK_DueDiligenceVerifications_Name");
    }

    [Test]
    public async Task AVerificationOfTheDateOfBirthWithoutOne_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(born: "NULL")}", "CK_DueDiligenceVerifications_DateOfBirth");
    }

    [Test]
    public async Task AnElectronicVerificationWithoutASource_AndASourceOnAnotherMethod_ViolateTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(method: "2")}", "CK_DueDiligenceVerifications_Source");
        await ShouldViolate($"{World()}{Verification(source: "N'Example Identity Service'")}",
            "CK_DueDiligenceVerifications_Source");
    }

    [Test]
    public async Task AVerificationOfTheMethodOtherWithoutANote_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(method: "3")}", "CK_DueDiligenceVerifications_Note");
    }

    [Test]
    public async Task AWithdrawalWithoutAReason_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(withdrawal: "@a_adviser, SYSDATETIMEOFFSET(), NULL")}",
            "CK_DueDiligenceVerifications_Withdrawal");
    }

    [Test]
    public async Task AVerificationOfASubmissionThePartyIsNotIn_ViolatesTheKey()
    {
        await ShouldViolate($"{World()}{Verification(submission: "@submission + 1000")}",
            "FK_DueDiligenceVerifications_DueDiligencePersonParticulars_SubmissionId_PartyId");
    }

    [Test]
    public async Task ACopyReadWithoutAFile_AndANumberReadWithOne_ViolateTheCheck()
    {
        await ShouldViolate($"{World()}{Document()}{Read(kind: "1", file: "NULL")}", "CK_DueDiligenceDocumentReads_FileId");
        await ShouldViolate($"{World()}{Document()}{File()}{Read(kind: "0", file: "@file")}",
            "CK_DueDiligenceDocumentReads_FileId");
    }

    [Test]
    public async Task EfRoundTrip_KeepsADocumentWithACopy_AVerificationOfIt_AndARead()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("DueDiligenceEvidenceEf");
        await db.ApplyAllAsync();
        var ids = (await db.ReadAsync($"""
            {World()}
            SELECT @a_tenant, @party, @submission, @a_adviser;
            """)).Single().Select(Convert.ToInt32).ToArray();
        var (tenantId, partyId, submissionId, adviserId) = (ids[0], ids[1], ids[2], ids[3]);
        var at = new DateTimeOffset(2026, 12, 16, 1, 30, 0, TimeSpan.Zero);
        var today = new DateOnly(2026, 12, 16);
        var certification = DocumentCertification.Create("Alex Referee", "Justice of the peace", today, today);
        var document = IdentityDocument.Record(
            tenantId, partyId, IdentityDocumentType.Passport, "Photo page", "NZ", "LM 654321", new DateOnly(2022, 5, 4),
            new DateOnly(2032, 5, 4), certification, adviserId, at);
        var fileId = Guid.NewGuid();
        document.AddFile(fileId, IdentityDocumentFile.Jpeg, 2483112, Enumerable.Range(0, 32).Select(i => (byte)i).ToArray(),
            $"{Guid.NewGuid():D}/{fileId:D}", adviserId, at);
        document.CreatedBy = "test";
        document.Files[0].CreatedBy = "test";
        await using (var context = OpenDb(db.ConnectionString))
        {
            context.Set<IdentityDocument>().Add(document);
            await context.SaveChangesAsync();
        }

        var person = PersonParticulars.Create("Jordan", "Mere", "Lee", new DateOnly(1984, 3, 17), null, today);
        var verification = IdentityVerification.Record(
            tenantId, partyId, submissionId, person, [VerifiedParticular.Name, VerifiedParticular.DateOfBirth],
            VerificationMethod.CertifiedCopy, [document], today, null, null, "Seen.", adviserId, "Alex Adviser", at);
        verification.CreatedBy = "test";
        await using (var context = OpenDb(db.ConnectionString))
        {
            context.Set<IdentityVerification>().Add(verification);
            context.Set<DocumentRead>().Add(DocumentRead.OfCopy(tenantId, document.Id, document.Files[0].Id, adviserId, at));
            context.Set<DocumentRead>().Add(DocumentRead.OfNumber(tenantId, document.Id, adviserId, at.AddMinutes(1)));
            await context.SaveChangesAsync();
        }

        await using (var context = OpenDb(db.ConnectionString))
        {
            var stored = await context.Set<IdentityDocument>().Include(row => row.Files)
                .SingleAsync(row => row.PublicId == document.PublicId);
            stored.TenantId.ShouldBe(tenantId);
            stored.PartyId.ShouldBe(partyId);
            stored.Type.ShouldBe(IdentityDocumentType.Passport);
            stored.Number.ShouldBe("LM 654321");
            stored.NumberNormalized.ShouldBe("LM654321");
            stored.Certification.ShouldBe(certification);
            stored.RowVersion.ShouldNotBeEmpty();
            var file = stored.Files.ShouldHaveSingleItem();
            file.PublicId.ShouldBe(fileId);
            file.ContentType.ShouldBe(IdentityDocumentFile.Jpeg);
            file.SizeBytes.ShouldBe(2483112);
            file.Sha256.ShouldBe(Enumerable.Range(0, 32).Select(i => (byte)i).ToArray());

            var storedVerification = await context.Set<IdentityVerification>().Include(row => row.Documents)
                .SingleAsync(row => row.PublicId == verification.PublicId);
            storedVerification.SubmissionId.ShouldBe(submissionId);
            storedVerification.Verifies.ShouldBe([VerifiedParticular.Name, VerifiedParticular.DateOfBirth]);
            storedVerification.FamilyName.ShouldBe("Lee");
            storedVerification.DateOfBirth.ShouldBe(new DateOnly(1984, 3, 17));
            storedVerification.Covers(VerifiedParticular.Name, person).ShouldBeTrue();
            storedVerification.Documents.ShouldHaveSingleItem().DocumentId.ShouldBe(document.Id);

            var reads = await context.Set<DocumentRead>().Where(row => row.DocumentId == document.Id)
                .OrderBy(row => row.ReadAt).ToListAsync();
            reads.Select(read => read.Kind).ShouldBe([DocumentReadKind.Copy, DocumentReadKind.Number]);
            reads[0].FileId.ShouldBe(stored.Files[0].Id);

            storedVerification.Withdraw(adviserId, at.AddDays(1), "Wrong person.");
            stored.Remove(inEvidence: false, adviserId, at.AddDays(1));
            await context.SaveChangesAsync();
        }

        await using (var context = OpenDb(db.ConnectionString))
        {
            var stored = await context.Set<IdentityDocument>().Include(row => row.Files)
                .SingleAsync(row => row.PublicId == document.PublicId);
            stored.IsRemoved.ShouldBeTrue();
            stored.Number.ShouldBeNull();
            stored.Files.ShouldAllBe(file => file.IsRemoved);
            (await context.Set<IdentityVerification>().SingleAsync(row => row.PublicId == verification.PublicId))
                .IsInForce.ShouldBeFalse();
        }
    }

    private static async Task ShouldViolate(string statement, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(statement));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    /// <summary>A tenant (<c>@a_*</c>) with a record of its Customer: <c>@record</c>, <c>@submission</c>,
    /// <c>@party</c>, and the particulars of the party in the submission.</summary>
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
        INSERT INTO [DueDiligencePersonParticulars] ([SubmissionId], [PartyId], [TenantId], [FirstName], [FamilyName], [DateOfBirth])
        VALUES (@submission, @party, @a_tenant, N'Jordan', N'Lee', '1984-03-17');
        DECLARE @document int;
        DECLARE @file int;
        DECLARE @verification int;

        """;

    /// <summary>A passport of <c>@party</c>, in <c>@document</c>.</summary>
    private static string Document(
        string type = "0",
        string number = "N'LM654321'",
        string? normalized = null,
        string issueDate = "'2022-05-04'",
        string expiryDate = "'2032-05-04'",
        string certification = "NULL, NULL, NULL",
        bool removed = false) => $"""
        INSERT INTO [DueDiligenceDocuments]
            ([PublicId], [TenantId], [PartyId], [Type], [IssuingCountry], [Number], [NumberNormalized], [IssueDate],
             [ExpiryDate], [CertifierName], [CertifierCapacity], [CertifiedOn], [RecordedByUserId], [RecordedAt],
             [RemovedByUserId], [RemovedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @party, {type}, 'NZ', {number}, {normalized ?? number}, {(removed ? "NULL" : issueDate)},
                {expiryDate}, {certification}, @a_adviser, SYSDATETIMEOFFSET(),
                {(removed ? "@a_adviser, SYSDATETIMEOFFSET()" : "NULL, NULL")}, SYSDATETIMEOFFSET(), N'test');
        SET @document = SCOPE_IDENTITY();

        """;

    /// <summary>A copy of <c>@document</c>, in <c>@file</c>.</summary>
    private static string File(string contentType = "'image/jpeg'", string size = "2483112", string? key = null) => $"""
        INSERT INTO [DueDiligenceDocumentFiles]
            ([PublicId], [TenantId], [DocumentId], [ContentType], [SizeBytes], [Sha256], [StorageKey],
             [UploadedByUserId], [UploadedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @document, {contentType}, {size}, 0x00, {key ?? "CONVERT(varchar(36), NEWID())"},
                @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        SET @file = SCOPE_IDENTITY();

        """;

    /// <summary>A verification of <c>@party</c>, in <c>@verification</c>: by default of both particulars, in
    /// person.</summary>
    private static string Verification(
        string method = "0",
        string name = "1",
        string dateOfBirth = "1",
        string familyName = "N'Lee'",
        string born = "'1984-03-17'",
        string source = "NULL",
        string submission = "@submission",
        string withdrawal = "NULL, NULL, NULL") => $"""
        INSERT INTO [DueDiligenceVerifications]
            ([PublicId], [TenantId], [PartyId], [SubmissionId], [Method], [VerifiesName], [VerifiesDateOfBirth],
             [FirstName], [FamilyName], [DateOfBirth], [VerifiedOn], [Source], [VerifiedByUserId], [VerifiedByName],
             [RecordedAt], [WithdrawnByUserId], [WithdrawnAt], [WithdrawalReason], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @party, {submission}, {method}, {name}, {dateOfBirth},
                {(name == "1" ? "N'Jordan'" : "NULL")}, {familyName}, {born}, '2026-12-16', {source}, @a_adviser,
                N'Alex Adviser', SYSDATETIMEOFFSET(), {withdrawal}, SYSDATETIMEOFFSET(), N'test');
        SET @verification = SCOPE_IDENTITY();

        """;

    private static string Read(string kind, string file) => $"""
        INSERT INTO [DueDiligenceDocumentReads] ([TenantId], [DocumentId], [FileId], [Kind], [ReadByUserId], [ReadAt])
        VALUES (@a_tenant, @document, {file}, {kind}, @a_adviser, SYSDATETIMEOFFSET());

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
