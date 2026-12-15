using Microsoft.Data.SqlClient;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Due-diligence-screening §6.1: the screenings of a party, its hits with their results and actions, the state
/// of a screening connection, the screening settings of a Tenant and what a decision keeps of the screening
/// (script 0086).</summary>
[Parallelizable]
public class DueDiligenceScreeningSchemaTests
{
    private const string Script = "0086_due_diligence_screening.sql";

    [Test]
    public void SchemaDirectory_Includes0086Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task APendingProviderScreening_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Provider()}
            SELECT COUNT(*) FROM [DueDiligenceScreenings] WHERE [Id] = @screening AND [Status] = 0;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task AnAnsweredProviderScreening_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Provider(answer: "1, SYSDATETIMEOFFSET(), N'SC12', 1")}
            SELECT COUNT(*) FROM [DueDiligenceScreenings] WHERE [Id] = @screening AND [MoreHits] = 1;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task ARequestByAPerson_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Provider(trigger: "2", who: "@a_adviser, N'Adviser'")}
            SELECT COUNT(*) FROM [DueDiligenceScreenings] WHERE [Id] = @screening;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task AnOwnSearch_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {OwnSearch()}
            SELECT COUNT(*) FROM [DueDiligenceScreenings] WHERE [Id] = @screening AND [Kind] = 1;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task AnOwnSearchWithAConnection_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{OwnSearch(connection: "N'simulator'")}", "CK_DueDiligenceScreenings_Source");
    }

    [Test]
    public async Task AnOwnSearchThatWaits_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{OwnSearch(status: "0")}", "CK_DueDiligenceScreenings_Source");
    }

    [Test]
    public async Task AnOwnSearchWithAnAttempt_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{OwnSearch(attempts: "1")}", "CK_DueDiligenceScreenings_Source");
    }

    [Test]
    public async Task AProviderScreeningWithoutATrigger_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Provider(trigger: "NULL")}", "CK_DueDiligenceScreenings_Source");
    }

    [Test]
    public async Task AProviderScreeningWithASearchText_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Provider(searched: "N'Searched.', '2026-12-16'")}", "CK_DueDiligenceScreenings_Source");
    }

    [Test]
    public async Task ARequestWithoutWhoAsked_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Provider(trigger: "2")}", "CK_DueDiligenceScreenings_RequestedBy");
    }

    [Test]
    public async Task ASubmissionScreeningWithWhoAsked_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Provider(who: "@a_adviser, N'Adviser'")}", "CK_DueDiligenceScreenings_RequestedBy");
    }

    [Test]
    public async Task AnAnsweredScreeningWithoutATime_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Provider(answer: "1, NULL, N'SC12', 0")}", "CK_DueDiligenceScreenings_Answer");
    }

    [Test]
    public async Task APendingScreeningWithAReference_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Provider(answer: "0, NULL, N'SC12', 0")}", "CK_DueDiligenceScreenings_Answer");
    }

    [Test]
    public async Task AnAnsweredProviderScreeningWithoutAReference_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Provider(answer: "1, SYSDATETIMEOFFSET(), NULL, 0")}", "CK_DueDiligenceScreenings_Reference");
    }

    [Test]
    public async Task AFailureOutOfItsRange_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Provider(failure: "6")}", "CK_DueDiligenceScreenings_LastFailure");
    }

    [Test]
    public async Task AHitWithAResultAndAnAction_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Provider(answer: "1, SYSDATETIMEOFFSET(), N'SC12', 0")}
            {Hit()}
            {Result()}
            {Action()}
            SELECT COUNT(*) FROM [DueDiligenceScreeningResults] WHERE [HitId] = @hit;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task TwoHitsOfOnePartyWithOneOutsideId_AreRefused()
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {Provider(answer: "1, SYSDATETIMEOFFSET(), N'SC12', 0")}
            {Hit()}
            {Hit()}
            """));

        exception.Number.ShouldBe(2601);
        exception.Message.ShouldContain("UX_DueDiligenceScreeningHits_PartyId_Connection_OutsideId");
    }

    [Test]
    public async Task TwoHitsOfAnOwnSearch_Insert()
    {
        (await RunAsync($"""
            {World()}
            {OwnSearch()}
            {Hit(outside: "NULL, NULL")}
            {Hit(outside: "NULL, NULL")}
            SELECT COUNT(*) FROM [DueDiligenceScreeningHits] WHERE [PartyId] = @party;
            """)).ShouldBe(2);
    }

    [Test]
    public async Task AHitWithAConnectionAndNoOutsideId_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{OwnSearch()}{Hit(outside: "N'simulator', NULL")}", "CK_DueDiligenceScreeningHits_Outside");
    }

    [Test]
    public async Task AHitStatusOutOfItsRange_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{OwnSearch()}{Hit(outside: "NULL, NULL", status: "4")}", "CK_DueDiligenceScreeningHits_Status");
    }

    [Test]
    public async Task ARestrictionOfAPoliticallyExposedPersonHit_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            {OwnSearch()}
            {Restriction()}
            {Hit(outside: "NULL, NULL", kind: "0", restriction: "@restriction")}
            """, "CK_DueDiligenceScreeningHits_Restriction");
    }

    [Test]
    public async Task ARestrictionOfASanctionsHit_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {OwnSearch()}
            {Restriction()}
            {Hit(outside: "NULL, NULL", kind: "1", status: "3", restriction: "@restriction")}
            SELECT COUNT(*) FROM [DueDiligenceScreeningHits] WHERE [RestrictionId] = @restriction;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task AScoreOutOfItsRange_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            {Provider(answer: "1, SYSDATETIMEOFFSET(), N'SC12', 0")}
            {Hit()}
            {Result(score: "101")}
            """, "CK_DueDiligenceScreeningResults_Score");
    }

    [Test]
    public async Task AnActionByNobody_ThatIsNotAReopening_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            {OwnSearch()}
            {Hit(outside: "NULL, NULL")}
            {Action(action: "0", by: "NULL, NULL")}
            """, "CK_DueDiligenceScreeningHitActions_Nobody");
    }

    [Test]
    public async Task AReopeningByNobody_WithANote_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {OwnSearch()}
            {Hit(outside: "NULL, NULL")}
            {Action(action: "3", by: "NULL, NULL")}
            SELECT COUNT(*) FROM [DueDiligenceScreeningHitActions] WHERE [HitId] = @hit AND [ByUserId] IS NULL;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task AnActionByAPersonWithoutAName_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            {OwnSearch()}
            {Hit(outside: "NULL, NULL")}
            {Action(by: "@a_adviser, NULL")}
            """, "CK_DueDiligenceScreeningHitActions_By");
    }

    [Test]
    public async Task ADecisionThatKeepsTheScreening_WithoutTheIndicatorsOf0085_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Decide(screening: "1, 0, 1")}
            SELECT COUNT(*) FROM [DueDiligenceSubmissions] WHERE [Id] = @submission AND [ShownScreened] = 1;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task TheScreeningPartlyKept_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Decide(screening: "1, NULL, 0")}", "CK_DueDiligenceSubmissions_ShownScreening");
    }

    [Test]
    public async Task TheScreeningKeptOnASubmissionNotDecided_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            UPDATE [DueDiligenceSubmissions]
            SET [ShownScreened] = 0, [ShownPoliticallyExposedPersonMatch] = 0, [ShownSanctionsMatch] = 0
            WHERE [Id] = @submission;
            """, "CK_DueDiligenceSubmissions_ShownScreening");
    }

    [Test]
    public async Task ARepeatOf367Days_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}UPDATE [Tenants] SET [ScreeningRepeatDays] = 367 WHERE [Id] = @a_tenant;",
            "CK_Tenants_ScreeningRepeatDays");
    }

    [Test]
    public async Task ARepeatOfNoDays_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}UPDATE [Tenants] SET [ScreeningRepeatDays] = 0 WHERE [Id] = @a_tenant;",
            "CK_Tenants_ScreeningRepeatDays");
    }

    [Test]
    public async Task AConnectionStateWithAFailureOutOfItsRange_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            INSERT INTO [ScreeningConnectionStates] ([Connection], [LastFailedAt], [LastFailure])
            VALUES (N'{Guid.NewGuid():N}', SYSDATETIMEOFFSET(), 6);
            """, "CK_ScreeningConnectionStates_LastFailure");
    }

    [Test]
    public async Task TheTenantsTheScriptMet_GetTheSimulatorConnection_ApprovalWaits_And30Days()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("DueDiligenceScreeningTenants");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync(ScratchSchemaDatabase.TenantRows("a", "screened"));
        await db.ApplyAllAsync();

        var rows = await db.ReadAsync(
            "SELECT [ScreeningConnection], [ScreeningApprovalWaits], [ScreeningRepeatDays] FROM [Tenants];");

        rows.Select(row => ((string)row[0], (bool)row[1], (int)row[2])).ShouldBe([("simulator", true, 30)]);
    }

    private static async Task ShouldViolate(string statement, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(statement));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    /// <summary>A tenant (<c>@a_*</c>) with a record of its Customer in preparation: <c>@record</c>,
    /// <c>@submission</c>, <c>@party</c>, with a name and a date of birth.</summary>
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
        DECLARE @screening int;
        DECLARE @hit int;
        DECLARE @restriction int;

        """;

    /// <summary>A provider screening of <c>@party</c> in <c>@screening</c>. <paramref name="answer"/> is the status, the
    /// time of the answer, the reference and <c>MoreHits</c>; <paramref name="who"/> the user and the name who asked.</summary>
    private static string Provider(
        string trigger = "0",
        string who = "NULL, NULL",
        string answer = "0, NULL, NULL, 0",
        string failure = "NULL",
        string searched = "NULL, NULL") => $"""
        INSERT INTO [DueDiligenceScreenings]
            ([PublicId], [TenantId], [RecordId], [PartyId], [Kind], [Status], [AnsweredAt], [Reference], [MoreHits],
             [FirstName], [MiddleNames], [FamilyName], [DateOfBirth], [SubmissionId], [Trigger], [Connection],
             [RequestedAt], [RequestedByUserId], [RequestedByName], [Attempts], [LastAttemptAt], [LastFailure],
             [Searched], [SearchedOn], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @record, @party, 0, {answer},
                N'Sam', NULL, N'Rivers', '1990-08-12', @submission, {trigger}, N'simulator',
                SYSDATETIMEOFFSET(), {who}, 1, SYSDATETIMEOFFSET(), {failure},
                {searched}, SYSDATETIMEOFFSET(), N'test');
        SET @screening = SCOPE_IDENTITY();

        """;

    /// <summary>An own search of <c>@party</c> by the Adviser of the world, in <c>@screening</c>.</summary>
    private static string OwnSearch(string connection = "NULL", string status = "1", string attempts = "0") => $"""
        INSERT INTO [DueDiligenceScreenings]
            ([PublicId], [TenantId], [RecordId], [PartyId], [Kind], [Status], [AnsweredAt],
             [FirstName], [FamilyName], [DateOfBirth], [SubmissionId], [Trigger], [Connection],
             [RequestedAt], [RequestedByUserId], [RequestedByName], [Attempts],
             [Searched], [SearchedOn], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @record, @party, 1, {status}, {(status == "1" ? "SYSDATETIMEOFFSET()" : "NULL")},
                N'Sam', N'Rivers', '1990-08-12', @submission, NULL, {connection},
                SYSDATETIMEOFFSET(), @a_adviser, N'Adviser', {attempts},
                N'A web search of the full name.', '2026-12-16', SYSDATETIMEOFFSET(), N'test');
        SET @screening = SCOPE_IDENTITY();

        """;

    /// <summary>A hit of <c>@party</c> seen by <c>@screening</c>, in <c>@hit</c>. <paramref name="outside"/> is the
    /// connection and the outside id.</summary>
    private static string Hit(
        string outside = "N'simulator', N'SE3'",
        string kind = "0",
        string status = "0",
        string restriction = "NULL") => $"""
        INSERT INTO [DueDiligenceScreeningHits]
            ([PublicId], [TenantId], [RecordId], [PartyId], [Kind], [Connection], [OutsideId], [Status],
             [FirstSeenAt], [LastSeenAt], [LatestScreeningId], [RestrictionId], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @record, @party, {kind}, {outside}, {status},
                SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), @screening, {restriction}, SYSDATETIMEOFFSET(), N'test');
        SET @hit = SCOPE_IDENTITY();

        """;

    private static string Result(string score = "40") => $"""
        INSERT INTO [DueDiligenceScreeningResults]
            ([ScreeningId], [HitId], [TenantId], [OutsideId], [Kind], [Name], [DateOfBirth], [Country], [ListName], [Detail], [Score])
        VALUES (@screening, @hit, @a_tenant, N'SE3', 0, N'Sam Rivers', '1961-05-02', NULL,
                N'Sample list of prominent public functions', N'Sample entry: a former deputy minister.', {score});

        """;

    private static string Action(string action = "1", string by = "@a_adviser, N'Adviser'") => $"""
        INSERT INTO [DueDiligenceScreeningHitActions] ([TenantId], [HitId], [Action], [ByUserId], [ByName], [At], [Note])
        VALUES (@a_tenant, @hit, {action}, {by}, SYSDATETIMEOFFSET(), N'Born 1961, our customer 1990.');

        """;

    private static string Restriction() => """
        INSERT INTO [CustomerRestrictions]
            ([PublicId], [TenantId], [CustomerId], [Reason], [SetByUserId], [SetByName], [SetAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_customer, N'Reason.', @a_adviser, N'Adviser', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        SET @restriction = SCOPE_IDENTITY();

        """;

    /// <summary>Declines <c>@submission</c>, keeping <paramref name="screening"/>: screened and the two matches.</summary>
    private static string Decide(string screening)
    {
        var parts = screening.Split(", ");
        return $"""
            UPDATE [DueDiligenceSubmissions]
            SET [Status] = 3,
                [SubmittedByUserId] = @a_adviser, [SubmittedByName] = N'Adviser', [SubmittedAt] = SYSDATETIMEOFFSET(),
                [DecidedByUserId] = @a_adviser, [DecidedByName] = N'Adviser', [DecidedAt] = SYSDATETIMEOFFSET(),
                [DecisionNote] = N'Note.', [AdviserUserId] = @a_adviser, [AdviserName] = N'Adviser',
                [ShownScreened] = {parts[0]}, [ShownPoliticallyExposedPersonMatch] = {parts[1]}, [ShownSanctionsMatch] = {parts[2]}
            WHERE [Id] = @submission;

            """;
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
