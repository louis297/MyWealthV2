using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Due-diligence-decision §6: the statuses and decisions of a record, the risk ratings of a Tenant and the
/// restriction of a Customer (script 0084).</summary>
[Parallelizable]
public class DueDiligenceDecisionSchemaTests
{
    private const string Script = "0084_due_diligence_decision.sql";

    [Test]
    public void SchemaDirectory_Includes0084Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task ARecordFromBefore_IsInPreparation_AndAnApprovedSubmissionInserts()
    {
        (await RunAsync($"""
            {World()}
            {Approve()}
            SELECT COUNT(*) FROM [DueDiligenceSubmissions] WHERE [RecordId] = @record AND [Status] = 2;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task TwoOpenSubmissionsOfOneRecord_ViolateTheIndex()
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {Submission(number: 2)}
            """));

        exception.Number.ShouldBe(2601);
        exception.Message.ShouldContain("UX_DueDiligenceSubmissions_RecordId_Open");
    }

    [Test]
    public async Task AnApprovedSubmissionWithoutARating_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Approve(rating: "NULL, NULL, NULL")}", "CK_DueDiligenceSubmissions_Approval");
    }

    [Test]
    public async Task ADeclinedSubmissionWithARating_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Approve(status: 3)}", "CK_DueDiligenceSubmissions_Approval");
    }

    [Test]
    public async Task ADeclinedSubmissionWithoutANote_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Approve(status: 3, rating: "NULL, NULL, NULL", level: "NULL", note: "NULL")}",
            "CK_DueDiligenceSubmissions_DecisionNote");
    }

    [Test]
    public async Task ASubmittedSubmissionWithoutWhoSubmitted_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            UPDATE [DueDiligenceSubmissions] SET [Status] = 1 WHERE [Id] = @submission;
            """, "CK_DueDiligenceSubmissions_Submit");
    }

    [Test]
    public async Task ADiscardedFirstSubmission_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            UPDATE [DueDiligenceSubmissions]
            SET [Status] = 4, [DiscardedByUserId] = @a_adviser, [DiscardedAt] = SYSDATETIMEOFFSET()
            WHERE [Id] = @submission;
            """, "CK_DueDiligenceSubmissions_DiscardedNumber");
    }

    [Test]
    public async Task AChangeOnARecordThatIsNotApproved_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            UPDATE [DueDiligenceRecords] SET [ChangeStatus] = 0 WHERE [Id] = @record;
            """, "CK_DueDiligenceRecords_ChangeStatus");
    }

    [Test]
    public async Task ASubmissionRestsOnAVerification()
    {
        (await RunAsync($"""
            {World()}
            {Verification()}
            INSERT INTO [DueDiligenceSubmissionVerifications] ([SubmissionId], [VerificationId], [TenantId])
            VALUES (@submission, @verification, @a_tenant);
            SELECT COUNT(*) FROM [DueDiligenceSubmissionVerifications] WHERE [SubmissionId] = @submission;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task ATenantTheScriptMet_HasTheStartingList()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("DueDiligenceDecisionRatings");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync(ScratchSchemaDatabase.TenantRows("a", "rated"));
        await db.ApplyAllAsync();

        var rows = await db.ReadAsync(
            "SELECT [Position], [Name], [Band] FROM [TenantRiskRatings] ORDER BY [Position];");

        rows.Select(row => (Convert.ToInt32(row[0]), (string)row[1], Convert.ToInt32(row[2]))).ShouldBe(
            [(0, "Low", 0), (1, "Medium", 1), (2, "High", 2)]);
    }

    [Test]
    public async Task ARiskRatingNameUsedTwice_ViolatesTheKey()
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {ScratchSchemaDatabase.TenantRows("a", Code())}
            INSERT INTO [TenantRiskRatings] ([TenantId], [Position], [Name], [Band]) VALUES (@a_tenant, 0, N'Low', 0), (@a_tenant, 1, N'Low', 1);
            """));

        exception.Number.ShouldBe(2627);
        exception.Message.ShouldContain("UQ_TenantRiskRatings_TenantId_Name");
    }

    [Test]
    public async Task AnEleventhRiskRating_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {ScratchSchemaDatabase.TenantRows("a", Code())}
            INSERT INTO [TenantRiskRatings] ([TenantId], [Position], [Name], [Band]) VALUES (@a_tenant, 10, N'Eleventh', 0);
            """, "CK_TenantRiskRatings_Position");
    }

    [Test]
    public async Task TwoRestrictionsInForce_ViolateTheIndex()
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {ScratchSchemaDatabase.TenantRows("a", Code())}
            {Restriction()}
            {Restriction()}
            """));

        exception.Number.ShouldBe(2601);
        exception.Message.ShouldContain("UX_CustomerRestrictions_CustomerId_InForce");
    }

    [Test]
    public async Task ALiftedRestriction_AndANewOne_Insert()
    {
        (await RunAsync($"""
            {ScratchSchemaDatabase.TenantRows("a", Code())}
            {Restriction(lift: "@a_adviser, N'Adviser', SYSDATETIMEOFFSET(), N'Lifted.'")}
            {Restriction()}
            SELECT COUNT(*) FROM [CustomerRestrictions] WHERE [CustomerId] = @a_customer;
            """)).ShouldBe(2);
    }

    [Test]
    public async Task ALiftWithoutANote_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {ScratchSchemaDatabase.TenantRows("a", Code())}
            {Restriction(lift: "@a_adviser, N'Adviser', SYSDATETIMEOFFSET(), NULL")}
            """, "CK_CustomerRestrictions_Lift");
    }

    /// <summary>CustomerRestricted is 16; the check ends at 17, the reason that fund dealing adds.</summary>
    [Test]
    public async Task AStatementLine_TakesTheReasonCustomerRestricted_AndNot18()
    {
        (await RunAsync("""
            SELECT COUNT(*) FROM sys.check_constraints
            WHERE [name] = 'CK_BankStatementLines_UnmatchedReason' AND [definition] LIKE '%17%';
            """)).ShouldBe(1);
    }

    [Test]
    public async Task EfRoundTrip_KeepsTheDecision_TheRatings_AndARestriction()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("DueDiligenceDecisionEf");
        await db.ApplyAllAsync();
        var ids = (await db.ReadAsync($"""
            {ScratchSchemaDatabase.TenantRows("a", Code())}
            INSERT INTO [AspNetUsers] ([Id], [EmailConfirmed], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnabled], [AccessFailedCount], [TenantId])
            VALUES (N'taylor-admin', 1, 0, 0, 0, 0, @a_tenant);
            INSERT INTO [Users] ([PublicId], [TenantId], [Name], [Email], [Role], [Status], [AdviserId], [IdentityUserId], [Created], [LastModified])
            VALUES (NEWID(), @a_tenant, N'Taylor Admin', N'taylor@example.test', 1, 1, NULL, N'taylor-admin', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET());
            SELECT @a_tenant, @a_customer, @a_adviser, SCOPE_IDENTITY();
            """)).Single().Select(Convert.ToInt32).ToArray();
        var (tenantId, customerId, adviserId, adminId) = (ids[0], ids[1], ids[2], ids[3]);
        var at = new DateTimeOffset(2026, 12, 16, 3, 0, 0, TimeSpan.Zero);
        var adviser = new DueDiligenceActor(adviserId, "Alex Adviser");
        var admin = new DueDiligenceActor(adminId, "Taylor Admin");
        var record = DueDiligenceRecord.Open(tenantId, customerId, HolderKind.Individual, adviserId, at);
        record.Prepare(
            HolderKind.Individual,
            PersonParticulars.Create("Jordan", null, "Lee", new DateOnly(1984, 3, 17), Address.Create(["1 Example Street"], "NZ"),
                new DateOnly(2026, 12, 16)),
            DueDiligenceRelationship.Create("Savings.", null, null, null),
            adviserId,
            at);
        Stamp(record);
        await using (var context = OpenDb(db.ConnectionString))
        {
            context.DueDiligenceRecords.Add(record);
            await context.SaveChangesAsync();
        }

        await using (var context = OpenDb(db.ConnectionString))
        {
            var stored = await Load(context, record.Id);
            stored.Submit(adviser, at.AddHours(1), false, []);
            stored.Approve(admin, at.AddHours(2), DueDiligenceLevel.Standard, new RiskRating("Low", RiskBand.Low), "Reason.", null, adviser);
            stored.StartSubmission(adviser, at.AddDays(1));
            Stamp(stored);
            var restriction = CustomerRestriction.Set(tenantId, customerId, "Looking.", adminId, "Taylor Admin", at);
            restriction.CreatedBy = "test";
            context.Set<CustomerRestriction>().Add(restriction);
            await context.SaveChangesAsync();
        }

        await using (var context = OpenDb(db.ConnectionString))
        {
            var stored = await Load(context, record.Id);
            stored.Status.ShouldBe(DueDiligenceSubmissionStatus.Approved);
            stored.ChangeStatus.ShouldBe(DueDiligenceSubmissionStatus.InPreparation);
            stored.StatusAt.ShouldBe(at.AddDays(1));
            var approved = stored.ApprovedSubmission.ShouldNotBeNull();
            approved.Number.ShouldBe(1);
            approved.SubmittedByName.ShouldBe("Alex Adviser");
            approved.DecidedByName.ShouldBe("Taylor Admin");
            approved.RiskRating.ShouldBe(new RiskRating("Low", RiskBand.Low));
            approved.AdviserUserId.ShouldBe(adviserId);
            stored.CurrentSubmission.Number.ShouldBe(2);
            stored.CurrentSubmission.ParticularsOf(stored.CustomerParty).FamilyName.ShouldBe("Lee");

            (await context.Set<CustomerRestriction>().SingleAsync(row => row.CustomerId == customerId)).InForce.ShouldBeTrue();
        }
    }

    [Test]
    public async Task EfRoundTrip_ATenantFromTheFactory_KeepsItsRiskRatings_AndALaterList()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("DueDiligenceDecisionTenantEf");
        await db.ApplyAllAsync();
        var tenant = Tenant.Create("Rated", "rated", Currency.Create("NZD", "New Zealand dollar", 2));
        await using (var context = OpenDb(db.ConnectionString))
        {
            context.Tenants.Add(tenant);
            await context.SaveChangesAsync();
        }

        await using (var context = OpenDb(db.ConnectionString))
        {
            var stored = await context.Tenants.Include(row => row.RiskRatingRows).SingleAsync(row => row.Id == tenant.Id);
            stored.RiskRatings.ShouldBe(RiskRating.StartingList);
        }
    }

    private static async Task<DueDiligenceRecord> Load(ApplicationDbContext context, int id) =>
        await context.DueDiligenceRecords
            .Include(row => row.Parties)
            .Include(row => row.Submissions).ThenInclude(row => row.Parties)
            .Include(row => row.Submissions).ThenInclude(row => row.Particulars)
            .Include(row => row.Submissions).ThenInclude(row => row.EntityParticulars)
            .Include(row => row.Submissions).ThenInclude(row => row.RestsOn)
            .SingleAsync(row => row.Id == id);

    private static void Stamp(DueDiligenceRecord record)
    {
        record.CreatedBy ??= "test";
        foreach (var submission in record.Submissions)
        {
            submission.CreatedBy ??= "test";
        }

        foreach (var party in record.Parties)
        {
            party.CreatedBy ??= "test";
        }
    }

    private static string Code() => Guid.NewGuid().ToString("N")[..12];

    private static async Task ShouldViolate(string statement, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(statement));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    /// <summary>A tenant (<c>@a_*</c>) with a record of its Customer in preparation: <c>@record</c>,
    /// <c>@submission</c>, <c>@party</c>.</summary>
    private static string World() => ScratchSchemaDatabase.TenantRows("a", Code()) + """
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
        INSERT INTO [DueDiligencePersonParticulars] ([SubmissionId], [PartyId], [TenantId], [FirstName], [FamilyName], [DateOfBirth])
        VALUES (@submission, @party, @a_tenant, N'Jordan', N'Lee', '1984-03-17');
        DECLARE @verification int;

        """;

    private static string Submission(int number) => $"""
        INSERT INTO [DueDiligenceSubmissions] ([TenantId], [RecordId], [Number], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy])
        VALUES (@a_tenant, @record, {number}, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>Decides <c>@submission</c>, submitted and decided by the Adviser of the world: the four-eyes rule is
    /// the application's.</summary>
    private static string Approve(
        int status = 2,
        string level = "0",
        string rating = "N'Low', 0, N'Reason.'",
        string note = "N'Note.'")
    {
        var parts = rating.Split(", ");
        return $"""
            UPDATE [DueDiligenceSubmissions]
            SET [Status] = {status},
                [SubmittedByUserId] = @a_adviser, [SubmittedByName] = N'Adviser', [SubmittedAt] = SYSDATETIMEOFFSET(),
                [DecidedByUserId] = @a_adviser, [DecidedByName] = N'Adviser', [DecidedAt] = SYSDATETIMEOFFSET(),
                [DecisionNote] = {note}, [AdviserUserId] = @a_adviser, [AdviserName] = N'Adviser', [Level] = {level},
                [RiskRatingName] = {parts[0]}, [RiskRatingBand] = {parts[1]}, [RiskRatingReason] = {parts[2]}
            WHERE [Id] = @submission;

            """;
    }

    private static string Verification() => """
        INSERT INTO [DueDiligenceVerifications]
            ([PublicId], [TenantId], [PartyId], [SubmissionId], [Method], [VerifiesName], [VerifiesDateOfBirth],
             [FirstName], [FamilyName], [DateOfBirth], [VerifiedOn], [VerifiedByUserId], [VerifiedByName],
             [RecordedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @party, @submission, 0, 1, 1, N'Jordan', N'Lee', '1984-03-17', '2026-12-16',
                @a_adviser, N'Alex Adviser', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        SET @verification = SCOPE_IDENTITY();

        """;

    private static string Restriction(string lift = "NULL, NULL, NULL, NULL") => $"""
        INSERT INTO [CustomerRestrictions]
            ([PublicId], [TenantId], [CustomerId], [Reason], [SetByUserId], [SetByName], [SetAt],
             [LiftedByUserId], [LiftedByName], [LiftedAt], [LiftNote], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_customer, N'Reason.', @a_adviser, N'Adviser', SYSDATETIMEOFFSET(),
                {lift}, SYSDATETIMEOFFSET(), N'test');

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
