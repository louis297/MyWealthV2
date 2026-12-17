using Microsoft.Data.SqlClient;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Due-diligence-review §6: the review reasons of a record, the no-update decisions, the reasons a submission
/// answers, the time of the last check, the review settings of a Tenant and <c>ReviewMonths</c> on a risk rating
/// (script 0087).</summary>
[Parallelizable]
public class DueDiligenceReviewSchemaTests
{
    private const string Script = "0087_due_diligence_review.sql";

    [Test]
    public void SchemaDirectory_Includes0087Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task AReasonOfEachKindTheCheckWrites_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Reason(kind: 0, detail: "[DueOn]", value: "'2028-12-17'")}
            {Reason(kind: 1, detail: "[ResidencyFrom], [ResidencyTo]", value: "0, 1")}
            {Reason(kind: 2, detail: "[NominatedBankAccountId]", value: "@nba")}
            {Reason(kind: 3, detail: "[HitId]", value: "@hit")}
            {Reason(kind: 4, detail: "[VerificationId]", value: "@verification")}
            {Reason(kind: 5, detail: "[RiskRatingName]", value: "N'Elevated'")}
            SELECT COUNT(*) FROM [DueDiligenceReviewReasons] WHERE [RecordId] = @record;
            """)).ShouldBe(6);
    }

    [Test]
    public async Task AReasonAPersonRaises_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {PersonReason()}
            SELECT COUNT(*) FROM [DueDiligenceReviewReasons] WHERE [Id] = @reason AND [Kind] = 6;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task TwoReasonsOfOneRecordKindAndKey_AreRefused()
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {Reason(kind: 0, detail: "[DueOn]", value: "'2028-12-17'")}
            {Reason(kind: 0, detail: "[DueOn]", value: "'2028-12-17'")}
            """));

        exception.Number.ShouldBe(2601);
        exception.Message.ShouldContain("UX_DueDiligenceReviewReasons_RecordId_Kind_FactKey");
    }

    [Test]
    public async Task TwoReasonsAPersonRaises_Insert()
    {
        (await RunAsync($"""
            {World()}
            {PersonReason()}
            {PersonReason()}
            SELECT COUNT(*) FROM [DueDiligenceReviewReasons] WHERE [RecordId] = @record;
            """)).ShouldBe(2);
    }

    [Test]
    public async Task AReasonAPersonRaisesWithAKey_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{PersonReason(key: "N'k'")}", "CK_DueDiligenceReviewReasons_RaisedBy");
    }

    [Test]
    public async Task AReasonAPersonRaisesWithoutANote_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{PersonReason(note: "NULL")}", "CK_DueDiligenceReviewReasons_RaisedBy");
    }

    [Test]
    public async Task AReasonTheCheckWritesWithAPerson_ViolatesTheCheck()
    {
        await ShouldViolate(
            $"{World()}{Reason(kind: 0, detail: "[DueOn]", value: "'2028-12-17'", raisedBy: "@a_adviser, N'Adviser'")}",
            "CK_DueDiligenceReviewReasons_RaisedBy");
    }

    [Test]
    public async Task AKindOutOfItsRange_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Reason(kind: 9, detail: "[DueOn]", value: "'2028-12-17'")}",
            "CK_DueDiligenceReviewReasons_Kind");
    }

    [Test]
    public async Task ADetailOfAnotherKind_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Reason(kind: 0, detail: "[RiskRatingName]", value: "N'High'")}",
            "CK_DueDiligenceReviewReasons_Detail");
    }

    [Test]
    public async Task AScheduledReviewWithoutItsDay_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Reason(kind: 0, detail: "[DueOn]", value: "NULL")}",
            "CK_DueDiligenceReviewReasons_Detail");
    }

    [Test]
    public async Task AReasonClosedByAnApproval_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {PersonReason()}
            UPDATE [DueDiligenceReviewReasons]
            SET [Status] = 1, [ClosedHow] = 0, [ClosedAt] = SYSDATETIMEOFFSET(), [ClosedByUserId] = @a_adviser,
                [ClosedByName] = N'Admin', [ClosedBySubmissionId] = @submission
            WHERE [Id] = @reason;
            SELECT COUNT(*) FROM [DueDiligenceReviewReasons] WHERE [Id] = @reason AND [Status] = 1;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task AReasonClosedByANoUpdateDecision_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {PersonReason()}
            {Decision()}
            UPDATE [DueDiligenceReviewReasons]
            SET [Status] = 1, [ClosedHow] = 1, [ClosedAt] = SYSDATETIMEOFFSET(), [ClosedByUserId] = @a_adviser,
                [ClosedByName] = N'Admin', [ClosedByDecisionId] = @decision
            WHERE [Id] = @reason;
            SELECT COUNT(*) FROM [DueDiligenceReviewReasons] WHERE [ClosedByDecisionId] = @decision;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task AClosedReasonWithoutWho_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            {PersonReason()}
            UPDATE [DueDiligenceReviewReasons]
            SET [Status] = 1, [ClosedHow] = 0, [ClosedAt] = SYSDATETIMEOFFSET(), [ClosedBySubmissionId] = @submission
            WHERE [Id] = @reason;
            """, "CK_DueDiligenceReviewReasons_Closed");
    }

    [Test]
    public async Task AReasonClosedByAnApprovalThatNamesADecision_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            {PersonReason()}
            {Decision()}
            UPDATE [DueDiligenceReviewReasons]
            SET [Status] = 1, [ClosedHow] = 0, [ClosedAt] = SYSDATETIMEOFFSET(), [ClosedByUserId] = @a_adviser,
                [ClosedByName] = N'Admin', [ClosedByDecisionId] = @decision
            WHERE [Id] = @reason;
            """, "CK_DueDiligenceReviewReasons_Closed");
    }

    [Test]
    public async Task AnOpenReasonWithWhoClosedIt_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            {PersonReason()}
            UPDATE [DueDiligenceReviewReasons] SET [ClosedByUserId] = @a_adviser WHERE [Id] = @reason;
            """, "CK_DueDiligenceReviewReasons_Closed");
    }

    [Test]
    public async Task ASubmissionThatAnswersAReason_AndACheck_Insert()
    {
        (await RunAsync($"""
            {World()}
            {PersonReason()}
            INSERT INTO [DueDiligenceSubmissionReviewReasons] ([SubmissionId], [ReasonId], [TenantId])
            VALUES (@submission, @reason, @a_tenant);
            INSERT INTO [DueDiligenceReviewChecks] ([RecordId], [TenantId], [CheckedAt])
            VALUES (@record, @a_tenant, SYSDATETIMEOFFSET());
            SELECT COUNT(*) FROM [DueDiligenceSubmissionReviewReasons] WHERE [ReasonId] = @reason;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task ASecondCheckRowOfARecord_IsRefused()
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            INSERT INTO [DueDiligenceReviewChecks] ([RecordId], [TenantId], [CheckedAt])
            VALUES (@record, @a_tenant, SYSDATETIMEOFFSET()), (@record, @a_tenant, SYSDATETIMEOFFSET());
            """));

        exception.Number.ShouldBe(2627);
    }

    [TestCase(0)]
    [TestCase(121)]
    public async Task ReviewMonthsOutOfTheirRange_ViolateTheCheck(int months)
    {
        await ShouldViolate($"""
            {World()}
            INSERT INTO [TenantRiskRatings] ([TenantId], [Position], [Name], [Band], [ReviewMonths])
            VALUES (@a_tenant, 0, N'Low', 0, {months});
            """, "CK_TenantRiskRatings_ReviewMonths");
    }

    [TestCase(0)]
    [TestCase(121)]
    public async Task EnhancedReviewMonthsOutOfTheirRange_ViolateTheCheck(int months)
    {
        await ShouldViolate($"{World()}UPDATE [Tenants] SET [ReviewEnhancedMonths] = {months} WHERE [Id] = @a_tenant;",
            "CK_Tenants_ReviewEnhancedMonths");
    }

    [Test]
    public async Task TheTenantsAndRatingsTheScriptMet_GetBothChanges12Months_AndTheMonthsOfTheirBand()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("DueDiligenceReviewTenants");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync(ScratchSchemaDatabase.TenantRows("a", "reviewed") + """
            INSERT INTO [TenantRiskRatings] ([TenantId], [Position], [Name], [Band])
            VALUES (@a_tenant, 0, N'Low', 0), (@a_tenant, 1, N'Medium', 1), (@a_tenant, 2, N'High', 2),
                   (@a_tenant, 3, N'Elevated', 2);
            """);
        await db.ApplyAllAsync();

        var tenants = await db.ReadAsync(
            "SELECT [ReviewTaxResidencyChanged], [ReviewBankAccountName], [ReviewEnhancedMonths] FROM [Tenants];");
        var ratings = await db.ReadAsync("SELECT [Name], [ReviewMonths] FROM [TenantRiskRatings] ORDER BY [Position];");

        tenants.Select(row => ((bool)row[0], (bool)row[1], (int)row[2])).ShouldBe([(true, true, 12)]);
        ratings.Select(row => ((string)row[0], row[1] is DBNull ? (int?)null : (int)row[1]))
            .ShouldBe([("Low", null), ("Medium", 24), ("High", 12), ("Elevated", 12)]);
    }

    [Test]
    public async Task ATenantInsertedWithoutTheSettings_GetsBothChanges()
    {
        (await RunAsync($"""
            {World()}
            SELECT COUNT(*) FROM [Tenants]
            WHERE [Id] = @a_tenant AND [ReviewTaxResidencyChanged] = 1 AND [ReviewBankAccountName] = 1;
            """)).ShouldBe(1);
    }

    private static async Task ShouldViolate(string statement, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(statement));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    /// <summary>A tenant (<c>@a_*</c>) with a record of its Customer (<c>@record</c>, <c>@submission</c>,
    /// <c>@party</c>), a verification (<c>@verification</c>), an own search with a hit (<c>@hit</c>) and a nominated bank
    /// account (<c>@nba</c>).</summary>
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
        VALUES (@submission, @party, @a_tenant, N'Sam', N'Rivers', '1990-08-12');
        INSERT INTO [DueDiligenceVerifications]
            ([PublicId], [TenantId], [PartyId], [SubmissionId], [Method], [VerifiesName], [VerifiesDateOfBirth],
             [DateOfBirth], [VerifiedOn], [VerifiedByUserId], [VerifiedByName], [RecordedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @party, @submission, 0, 0, 1, '1990-08-12',
                '2026-12-16', @a_adviser, N'Adviser', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @verification int = SCOPE_IDENTITY();
        INSERT INTO [DueDiligenceScreenings]
            ([PublicId], [TenantId], [RecordId], [PartyId], [Kind], [Status], [AnsweredAt], [FamilyName], [DateOfBirth],
             [SubmissionId], [RequestedAt], [RequestedByUserId], [RequestedByName], [Searched], [SearchedOn],
             [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @record, @party, 1, 1, SYSDATETIMEOFFSET(), N'Rivers', '1990-08-12',
                @submission, SYSDATETIMEOFFSET(), @a_adviser, N'Adviser', N'Searched.', '2026-12-16',
                SYSDATETIMEOFFSET(), N'test');
        DECLARE @screening int = SCOPE_IDENTITY();
        INSERT INTO [DueDiligenceScreeningHits]
            ([PublicId], [TenantId], [RecordId], [PartyId], [Kind], [Status], [FirstSeenAt], [LastSeenAt],
             [LatestScreeningId], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @record, @party, 0, 3, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), @screening,
                SYSDATETIMEOFFSET(), N'test');
        DECLARE @hit int = SCOPE_IDENTITY();
        INSERT INTO [NominatedBankAccounts]
            ([PublicId], [TenantId], [CustomerId], [Currency], [BankName], [AccountName], [AccountNumber], [AccountNumberKey],
             [Status], [AddedByUserId], [AddedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_customer, 'NZD', N'ANZ', N'J Smith', N'0601', N'0601', 0, @a_adviser,
                SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @nba int = SCOPE_IDENTITY();
        DECLARE @reason int;
        DECLARE @decision int;

        """;

    /// <summary>An open reason the check writes, of <paramref name="kind"/>, with <paramref name="value"/> in
    /// <paramref name="detail"/>.</summary>
    private static string Reason(int kind, string detail, string value, string raisedBy = "NULL, NULL") => $"""
        INSERT INTO [DueDiligenceReviewReasons]
            ([PublicId], [TenantId], [RecordId], [Kind], [FactKey], [SubmissionId], [RaisedAt], [RaisedByUserId],
             [RaisedByName], {detail}, [Status], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @record, {kind}, N'key', @submission, SYSDATETIMEOFFSET(), {raisedBy},
                {value}, 0, SYSDATETIMEOFFSET(), N'test');
        SET @reason = SCOPE_IDENTITY();

        """;

    /// <summary>An open reason the Adviser raises, in <c>@reason</c>.</summary>
    private static string PersonReason(string key = "NULL", string note = "N'The customer sold their business.'") => $"""
        INSERT INTO [DueDiligenceReviewReasons]
            ([PublicId], [TenantId], [RecordId], [Kind], [FactKey], [SubmissionId], [RaisedAt], [RaisedByUserId],
             [RaisedByName], [Note], [Status], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @record, 6, {key}, @submission, SYSDATETIMEOFFSET(), @a_adviser, N'Adviser',
                {note}, 0, SYSDATETIMEOFFSET(), N'test');
        SET @reason = SCOPE_IDENTITY();

        """;

    /// <summary>A no-update decision of the record, in <c>@decision</c>.</summary>
    private static string Decision() => """
        INSERT INTO [DueDiligenceNoUpdateDecisions]
            ([PublicId], [TenantId], [RecordId], [SubmissionId], [DecidedByUserId], [DecidedByName], [DecidedAt], [Note],
             [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @record, @submission, @a_adviser, N'Admin', SYSDATETIMEOFFSET(), N'Nothing changes.',
                SYSDATETIMEOFFSET(), N'test');
        SET @decision = SCOPE_IDENTITY();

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
