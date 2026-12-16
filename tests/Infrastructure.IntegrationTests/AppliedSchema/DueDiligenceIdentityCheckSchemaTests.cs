using Microsoft.Data.SqlClient;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Due-diligence-identity-checks §6.1: the identity checks of a party with their results, the checks a
/// verification rests on, the link of a verification, the state of an identity check connection and the identity check
/// setting of a Tenant (script 0089).</summary>
[Parallelizable]
public class DueDiligenceIdentityCheckSchemaTests
{
    private const string Script = "0089_due_diligence_identity_checks.sql";

    [Test]
    public void SchemaDirectory_Includes0089Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task APendingCheck_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Check()}
            SELECT COUNT(*) FROM [DueDiligenceIdentityChecks] WHERE [Id] = @check AND [Status] = 0;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task AnAnsweredCheckWithTwoResults_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Check(status: "1", answer: "SYSDATETIMEOFFSET(), N'IC7'")}
            {Result(position: "0", source: "N'Sample credit file'")}
            {Result(position: "1", source: "N'Sample passport register'")}
            SELECT COUNT(*) FROM [DueDiligenceIdentityCheckResults] WHERE [IdentityCheckId] = @check;
            """)).ShouldBe(2);
    }

    [Test]
    public async Task ACancelledCheck_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Check(status: "2", cancelled: "@a_adviser, N'Adviser', SYSDATETIMEOFFSET()")}
            SELECT COUNT(*) FROM [DueDiligenceIdentityChecks] WHERE [Id] = @check AND [Status] = 2;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task ACheckOfADocument_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Check(document: "@document")}
            SELECT COUNT(*) FROM [DueDiligenceIdentityChecks] WHERE [Id] = @check AND [DocumentId] = @document;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task AStatusOutOfItsRange_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Check(status: "3")}", "CK_DueDiligenceIdentityChecks_Status");
    }

    [Test]
    public async Task AFailureOutOfItsRange_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Check(failure: "6")}", "CK_DueDiligenceIdentityChecks_LastFailure");
    }

    [Test]
    public async Task AnAnsweredCheckWithoutAReference_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Check(status: "1", answer: "SYSDATETIMEOFFSET(), NULL")}", "CK_DueDiligenceIdentityChecks_Answer");
    }

    [Test]
    public async Task APendingCheckWithAReference_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Check(answer: "SYSDATETIMEOFFSET(), N'IC7'")}", "CK_DueDiligenceIdentityChecks_Answer");
    }

    [Test]
    public async Task ACancelledCheckWithoutWho_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Check(status: "2", cancelled: "NULL, NULL, SYSDATETIMEOFFSET()")}",
            "CK_DueDiligenceIdentityChecks_Cancelled");
    }

    [Test]
    public async Task APendingCheckWithACancellation_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Check(cancelled: "@a_adviser, N'Adviser', SYSDATETIMEOFFSET()")}",
            "CK_DueDiligenceIdentityChecks_Cancelled");
    }

    [Test]
    public async Task AnOutcomeOutOfItsRange_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            {Check(status: "1", answer: "SYSDATETIMEOFFSET(), N'IC7'")}
            {Result(outcomes: "0, 0, 3")}
            """, "CK_DueDiligenceIdentityCheckResults_Outcomes");
    }

    [Test]
    public async Task APositionOf10_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            {Check(status: "1", answer: "SYSDATETIMEOFFSET(), N'IC7'")}
            {Result(position: "10")}
            """, "CK_DueDiligenceIdentityCheckResults_Position");
    }

    [Test]
    public async Task TwoResultsOfOneSource_AreRefused()
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {Check(status: "1", answer: "SYSDATETIMEOFFSET(), N'IC7'")}
            {Result(position: "0")}
            {Result(position: "1")}
            """));

        exception.Number.ShouldBeOneOf(2601, 2627);
        exception.Message.ShouldContain("UQ_DueDiligenceIdentityCheckResults_IdentityCheckId_Source");
    }

    [Test]
    public async Task AVerificationThatRestsOnACheck_WithNoSource_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Check(status: "1", answer: "SYSDATETIMEOFFSET(), N'IC7'")}
            {Verification(method: "2")}
            INSERT INTO [DueDiligenceVerificationIdentityChecks] ([VerificationId], [IdentityCheckId], [TenantId])
            VALUES (@verification, @check, @a_tenant);
            SELECT COUNT(*) FROM [DueDiligenceVerificationIdentityChecks] WHERE [VerificationId] = @verification;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task ASourceOnAVerificationThatIsNotElectronic_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(method: "0", source: "N'Sample register'")}",
            "CK_DueDiligenceVerifications_Source");
    }

    [Test]
    public async Task AnOpenLinkByFirstPayment_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Verification(method: "2", link: "1, N'From their own account.'")}
            SELECT COUNT(*) FROM [DueDiligenceVerifications] WHERE [Id] = @verification AND [LinkMechanism] = 1;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task ALinkCompletedWithAReceipt_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Verification(method: "2", link: "1, NULL", completion: Completion, receipt: "@a_buy, '2026-12-21', N'NGATA C', N'****7788'")}
            SELECT COUNT(*) FROM [DueDiligenceVerifications] WHERE [Id] = @verification AND [LinkReceiptTransactionId] = @a_buy;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task ALinkOnAVerificationThatIsNotElectronic_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(method: "0", link: "2, NULL")}", "CK_DueDiligenceVerifications_LinkMechanism");
    }

    [Test]
    public async Task AMechanismOutOfItsRange_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(method: "2", link: "4, NULL")}", "CK_DueDiligenceVerifications_LinkMechanism");
    }

    [Test]
    public async Task ALinkOfOtherWithoutANote_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(method: "2", link: "3, NULL")}", "CK_DueDiligenceVerifications_Link");
    }

    [Test]
    public async Task ALinkNoteWithoutAMechanism_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(method: "2", link: "NULL, N'Note.'")}", "CK_DueDiligenceVerifications_Link");
    }

    [Test]
    public async Task ACompletionPartlyKept_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(method: "2", link: "0, NULL", completion: "'2026-12-21', NULL, NULL, SYSDATETIMEOFFSET(), NULL")}",
            "CK_DueDiligenceVerifications_LinkCompletion");
    }

    [Test]
    public async Task ACompletionNoteOnAnOpenLink_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(method: "2", link: "0, NULL", completion: "NULL, NULL, NULL, NULL, N'Seen.'")}",
            "CK_DueDiligenceVerifications_LinkCompletion");
    }

    [Test]
    public async Task AReceiptOnAnotherMechanism_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(method: "2", link: "0, NULL", completion: Completion, receipt: "@a_buy, '2026-12-21', NULL, NULL")}",
            "CK_DueDiligenceVerifications_LinkReceipt");
    }

    [Test]
    public async Task AReceiptOnAnOpenLink_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(method: "2", link: "1, NULL", receipt: "@a_buy, '2026-12-21', NULL, NULL")}",
            "CK_DueDiligenceVerifications_LinkReceipt");
    }

    [Test]
    public async Task AReceiptWithoutAValueDate_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(method: "2", link: "1, NULL", completion: Completion, receipt: "@a_buy, NULL, NULL, NULL")}",
            "CK_DueDiligenceVerifications_LinkReceipt");
    }

    [Test]
    public async Task AConnectionStateWithAFailureOutOfItsRange_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            INSERT INTO [IdentityCheckConnectionStates] ([Connection], [LastFailedAt], [LastFailure])
            VALUES (N'{Guid.NewGuid():N}', SYSDATETIMEOFFSET(), 6);
            """, "CK_IdentityCheckConnectionStates_LastFailure");
    }

    [Test]
    public async Task TheTenantsTheScriptMet_GetTheSimulatorConnection_AndANewOneGetsNone()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("DueDiligenceIdentityCheckTenants");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync(ScratchSchemaDatabase.TenantRows("a", "checked"));
        await db.ApplyAllAsync();
        await db.ExecuteAsync(ScratchSchemaDatabase.TenantRows("b", "unchecked"));

        var rows = await db.ReadAsync("SELECT [Code], [IdentityCheckConnection] FROM [Tenants] ORDER BY [Code];");

        rows.Select(row => ((string)row[0], row[1] as string)).ShouldBe([("checked", "simulator"), ("unchecked", null)]);
    }

    /// <summary>A completion of a link: the day, who, the name, when, and no note.</summary>
    private const string Completion = "'2026-12-21', @a_adviser, N'Adviser', SYSDATETIMEOFFSET(), NULL";

    private static async Task ShouldViolate(string statement, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(statement));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    /// <summary>A tenant (<c>@a_*</c>) with a record of its Customer in preparation: <c>@record</c>,
    /// <c>@submission</c>, <c>@party</c>, with a name and a date of birth, and a passport of the party in
    /// <c>@document</c>.</summary>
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
        VALUES (@submission, @party, @a_tenant, N'Casey', N'Ngata', '1992-11-03');
        INSERT INTO [DueDiligenceDocuments]
            ([PublicId], [TenantId], [PartyId], [Type], [IssuingCountry], [Number], [NumberNormalized], [ExpiryDate],
             [RecordedByUserId], [RecordedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @party, 0, 'NZ', N'LN112233', N'LN112233', '2031-06-30',
                @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @document int = SCOPE_IDENTITY();
        DECLARE @check int;
        DECLARE @verification int;

        """;

    /// <summary>A check of <c>@party</c> asked for by the Adviser of the world, in <c>@check</c>.
    /// <paramref name="answer"/> is the time of the answer and the reference; <paramref name="cancelled"/> who, the name
    /// and when.</summary>
    private static string Check(
        string status = "0",
        string document = "NULL",
        string failure = "NULL",
        string answer = "NULL, NULL",
        string cancelled = "NULL, NULL, NULL") => $"""
        INSERT INTO [DueDiligenceIdentityChecks]
            ([PublicId], [TenantId], [RecordId], [PartyId], [SubmissionId], [Status], [FirstName], [MiddleNames],
             [FamilyName], [DateOfBirth], [DocumentId], [ConsentGivenOn], [ConsentHow], [Connection], [ProviderCountry],
             [RequestedByUserId], [RequestedByName], [RequestedAt], [Attempts], [LastAttemptAt], [LastFailure],
             [AnsweredAt], [Reference], [CancelledByUserId], [CancelledByName], [CancelledAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @record, @party, @submission, {status}, N'Casey', NULL,
                N'Ngata', '1992-11-03', {document}, '2026-12-16', N'Signed application form, section 4.', N'simulator', 'NZ',
                @a_adviser, N'Adviser', SYSDATETIMEOFFSET(), 1, SYSDATETIMEOFFSET(), {failure},
                {answer}, {cancelled}, SYSDATETIMEOFFSET(), N'test');
        SET @check = SCOPE_IDENTITY();

        """;

    private static string Result(string position = "0", string source = "N'Sample credit file'", string outcomes = "0, 0, 2") => $"""
        INSERT INTO [DueDiligenceIdentityCheckResults]
            ([IdentityCheckId], [Position], [TenantId], [Source], [NameOutcome], [DateOfBirthOutcome], [DocumentOutcome], [Detail])
        VALUES (@check, {position}, @a_tenant, {source}, {outcomes}, NULL);

        """;

    /// <summary>A verification of the name of <c>@party</c>, in <c>@verification</c>. <paramref name="link"/> is the
    /// mechanism and the note; <paramref name="completion"/> the day, who, the name, when and the note of the
    /// completion; <paramref name="receipt"/> the Transaction, the value date, the payer name and the payer
    /// account.</summary>
    private static string Verification(
        string method,
        string source = "NULL",
        string link = "NULL, NULL",
        string completion = "NULL, NULL, NULL, NULL, NULL",
        string receipt = "NULL, NULL, NULL, NULL") => $"""
        INSERT INTO [DueDiligenceVerifications]
            ([PublicId], [TenantId], [PartyId], [SubmissionId], [Method], [VerifiesName], [VerifiesDateOfBirth],
             [FirstName], [FamilyName], [VerifiedOn], [Source], [VerifiedByUserId], [VerifiedByName], [RecordedAt],
             [LinkMechanism], [LinkNote],
             [LinkCompletedOn], [LinkCompletedByUserId], [LinkCompletedByName], [LinkCompletedAt], [LinkCompletionNote],
             [LinkReceiptTransactionId], [LinkReceiptValueDate], [LinkReceiptPayerName], [LinkReceiptPayerAccount],
             [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @party, @submission, {method}, 1, 0,
                N'Casey', N'Ngata', '2026-12-16', {source}, @a_adviser, N'Adviser', SYSDATETIMEOFFSET(),
                {link}, {completion}, {receipt}, SYSDATETIMEOFFSET(), N'test');
        SET @verification = SCOPE_IDENTITY();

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
