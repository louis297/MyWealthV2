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

/// <summary>Due-diligence-records §6: the four tables of a due diligence record (script 0082).</summary>
[Parallelizable]
public class DueDiligenceSchemaTests
{
    private const string Script = "0082_due_diligence_records.sql";

    [Test]
    public void SchemaDirectory_Includes0082Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task ARecordOfEveryPart_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Record()}
            {Submission()}
            {Party()}
            {Particulars()}
            SELECT COUNT(*) FROM [DueDiligencePersonParticulars]
            WHERE [SubmissionId] = (SELECT MAX([Id]) FROM @submissions) AND [PartyId] = (SELECT MAX([Id]) FROM @parties);
            """)).ShouldBe(1);
    }

    [Test]
    public async Task ARecordWithNothingFilledIn_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Record()}
            {Submission(amount: "NULL", currency: "NULL")}
            {Party()}
            {Particulars(firstName: "NULL", middleNames: "NULL", familyName: "NULL", dateOfBirth: "NULL",
                lines: ["NULL", "NULL", "NULL", "NULL"], country: "NULL")}
            SELECT COUNT(*) FROM [DueDiligenceRecords] WHERE [CustomerId] = @a_customer;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task ASecondRecordOfOneCustomer_ViolatesTheKey()
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {Record()}
            {Record()}
            """));

        exception.Number.ShouldBe(2627);
        exception.Message.ShouldContain("UQ_DueDiligenceRecords_CustomerId");
    }

    [Test]
    public async Task ASecondSubmissionOfTheSameNumber_ViolatesTheKey()
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {Record()}
            {Submission()}
            {Submission()}
            """));

        exception.Number.ShouldBe(2627);
        exception.Message.ShouldContain("UQ_DueDiligenceSubmissions_RecordId_Number");
    }

    [Test]
    public async Task ASecondCustomerPartyOfOneRecord_ViolatesTheFilteredIndex()
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {Record()}
            {Party()}
            {Party()}
            """));

        exception.Number.ShouldBe(2601);
        exception.Message.ShouldContain("UX_DueDiligenceParties_RecordId_Customer");
    }

    [TestCase("3", "CK_DueDiligenceRecords_HolderKind")]
    [TestCase("-1", "CK_DueDiligenceRecords_HolderKind")]
    public async Task AnUnknownHolderKind_ViolatesTheCheck(string holderKind, string constraint)
    {
        await ShouldViolate($"{World()}{Record(holderKind)}", constraint);
    }

    [TestCase("2", "0", "CK_DueDiligenceParties_Kind")]
    [TestCase("0", "2", "CK_DueDiligenceParties_Role")]
    public async Task AnUnknownPartyKindOrRole_ViolatesTheCheck(string kind, string role, string constraint)
    {
        await ShouldViolate($"{World()}{Record()}{Party(kind, role)}", constraint);
    }

    [TestCase("0", "CK_DueDiligenceSubmissions_Number")]
    [TestCase("-1", "CK_DueDiligenceSubmissions_Number")]
    public async Task ASubmissionNumberBelow1_ViolatesTheCheck(string number, string constraint)
    {
        await ShouldViolate($"{World()}{Record()}{Submission(number: number)}", constraint);
    }

    [TestCase("100", "NULL", "CK_DueDiligenceSubmissions_ExpectedDeposits")]
    [TestCase("NULL", "'NZD'", "CK_DueDiligenceSubmissions_ExpectedDeposits")]
    [TestCase("-1", "'NZD'", "CK_DueDiligenceSubmissions_ExpectedDepositsAmount")]
    [TestCase("1", "'XXX'", "FK_DueDiligenceSubmissions_Currencies_ExpectedDepositsCurrency")]
    public async Task ExpectedDepositsOutsideTheChecks_Violate(string amount, string currency, string constraint)
    {
        await ShouldViolate($"{World()}{Record()}{Submission(amount: amount, currency: currency)}", constraint);
    }

    [Test]
    public async Task MiddleNamesWithoutAFirstName_ViolateTheCheck()
    {
        await ShouldViolate(
            $"{World()}{Record()}{Submission()}{Party()}{Particulars(firstName: "NULL")}",
            "CK_DueDiligencePersonParticulars_MiddleNames");
    }

    [Test]
    public async Task ADateOfBirthBefore1900_ViolatesTheCheck()
    {
        await ShouldViolate(
            $"{World()}{Record()}{Submission()}{Party()}{Particulars(dateOfBirth: "'1899-12-31'")}",
            "CK_DueDiligencePersonParticulars_DateOfBirth");
    }

    [TestCase("N'12 Example Street'", "NULL")]
    [TestCase("NULL", "'NZ'")]
    public async Task ALineWithoutACountry_OrACountryWithoutALine_ViolatesTheCheck(string line1, string country)
    {
        await ShouldViolate(
            $"{World()}{Record()}{Submission()}{Party()}{Particulars(lines: [line1, "NULL", "NULL", "NULL"], country: country)}",
            "CK_DueDiligencePersonParticulars_Address");
    }

    [TestCase("N'1'", "NULL", "N'3'", "NULL")]
    [TestCase("N'1'", "N'2'", "NULL", "N'4'")]
    [TestCase("N'1'", "NULL", "NULL", "N'4'")]
    public async Task ALaterLineWithoutTheLineBeforeIt_ViolatesTheCheck(string line1, string line2, string line3, string line4)
    {
        await ShouldViolate(
            $"{World()}{Record()}{Submission()}{Party()}{Particulars(lines: [line1, line2, line3, line4])}",
            "CK_DueDiligencePersonParticulars_AddressLines");
    }

    [Test]
    public async Task EfRoundTrip_KeepsARecordThroughAChange_AndEveryWriteChangesTheRowVersion()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("DueDiligenceEf");
        await db.ApplyAllAsync();
        var ids = (await db.ReadAsync($"""
            {World()}
            SELECT @a_tenant, @a_customer, @a_adviser;
            """)).Single().Select(Convert.ToInt32).ToArray();
        var (tenantId, customerId, adviserId) = (ids[0], ids[1], ids[2]);
        var at = new DateTimeOffset(2026, 12, 14, 2, 10, 0, TimeSpan.Zero);
        var today = new DateOnly(2026, 12, 14);
        var record = DueDiligenceRecord.Open(tenantId, customerId, HolderKind.Individual, adviserId, at);
        record.Prepare(
            HolderKind.Individual,
            PersonParticulars.Create("Jordan", "Mere", "Lee", null, null, today),
            DueDiligenceRelationship.Create("Savings.", null, null, null),
            adviserId,
            at);
        Stamp(record);
        await using (var context = OpenDb(db.ConnectionString))
        {
            context.Set<DueDiligenceRecord>().Add(record);
            await context.SaveChangesAsync();
        }

        var partyId = record.CustomerParty.PublicId;
        byte[] firstVersion;
        var person = PersonParticulars.Create(
            "Jordan", "Mere", "Lee", new DateOnly(1984, 3, 17),
            Address.Create(["12 Example Street", "Kelburn", "Wellington 6012"], "NZ"), today);
        var relationship = DueDiligenceRelationship.Create(
            "Savings.", "Salary.", Money.Create(60000m, "NZD"), "Monthly.");
        await using (var context = OpenDb(db.ConnectionString))
        {
            var stored = await Load(context, customerId);
            firstVersion = stored.RowVersion;
            firstVersion.ShouldNotBeEmpty();
            stored.Prepare(HolderKind.Individual, person, relationship, adviserId, at.AddDays(1));
            context.Entry(stored).State = EntityState.Modified;
            await context.SaveChangesAsync();
        }

        await using (var context = OpenDb(db.ConnectionString))
        {
            var stored = await Load(context, customerId);
            stored.TenantId.ShouldBe(tenantId);
            stored.HolderKind.ShouldBe(HolderKind.Individual);
            stored.RowVersion.ShouldNotBe(firstVersion);
            stored.CustomerParty.PublicId.ShouldBe(partyId);
            stored.CurrentSubmission.Number.ShouldBe(1);
            stored.CurrentSubmission.ParticularsOf(stored.CustomerParty).ShouldBe(person);
            stored.CurrentSubmission.Relationship.ShouldBe(relationship);
            stored.CurrentSubmission.UpdatedByUserId.ShouldBe(adviserId);
            stored.CurrentSubmission.UpdatedAt.ShouldBe(at.AddDays(1));
            stored.Missing().ShouldBeEmpty();
        }
    }

    private static async Task<DueDiligenceRecord> Load(ApplicationDbContext context, int customerId) =>
        await context.Set<DueDiligenceRecord>()
            .Include(row => row.Parties)
            .Include(row => row.Submissions).ThenInclude(submission => submission.Parties)
            .Include(row => row.Submissions).ThenInclude(submission => submission.Particulars)
            .Include(row => row.Submissions).ThenInclude(submission => submission.EntityParticulars)
            .SingleAsync(row => row.CustomerId == customerId);

    private static void Stamp(DueDiligenceRecord record)
    {
        record.CreatedBy = "test";
        record.CustomerParty.CreatedBy = "test";
        record.CurrentSubmission.CreatedBy = "test";
    }

    private static async Task ShouldViolate(string statement, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(statement));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    /// <summary>A tenant (<c>@a_*</c> from <see cref="ScratchSchemaDatabase.TenantRows"/>).</summary>
    private static string World() => ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12]) + """
        DECLARE @records TABLE ([Id] int);
        DECLARE @submissions TABLE ([Id] int);
        DECLARE @parties TABLE ([Id] int);

        """;

    /// <summary>A record of <c>@a_customer</c>; its id is the last of <c>@records</c>.</summary>
    private static string Record(string holderKind = "0") => $"""
        INSERT INTO [DueDiligenceRecords] ([TenantId], [CustomerId], [HolderKind], [Created], [CreatedBy])
        VALUES (@a_tenant, @a_customer, {holderKind}, SYSDATETIMEOFFSET(), N'test');
        INSERT INTO @records VALUES (SCOPE_IDENTITY());

        """;

    private static string Submission(string number = "1", string amount = "60000", string currency = "'NZD'") => $"""
        INSERT INTO [DueDiligenceSubmissions]
            ([TenantId], [RecordId], [Number], [Purpose], [SourceOfFunds], [ExpectedDepositsAmount], [ExpectedDepositsCurrency],
             [ExpectedActivity], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy])
        VALUES (@a_tenant, (SELECT MAX([Id]) FROM @records), {number}, N'Savings.', N'Salary.', {amount}, {currency},
                N'Monthly.', @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        INSERT INTO @submissions VALUES (SCOPE_IDENTITY());

        """;

    private static string Party(string kind = "0", string role = "0") => $"""
        INSERT INTO [DueDiligenceParties] ([PublicId], [TenantId], [RecordId], [Kind], [Role], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, (SELECT MAX([Id]) FROM @records), {kind}, {role}, SYSDATETIMEOFFSET(), N'test');
        INSERT INTO @parties VALUES (SCOPE_IDENTITY());

        """;

    private static string Particulars(
        string firstName = "N'Jordan'",
        string middleNames = "N'Mere'",
        string familyName = "N'Lee'",
        string dateOfBirth = "'1984-03-17'",
        string[]? lines = null,
        string country = "'NZ'")
    {
        lines ??= ["N'12 Example Street'", "N'Kelburn'", "N'Wellington 6012'", "NULL"];
        return $"""
            INSERT INTO [DueDiligenceSubmissionParties] ([SubmissionId], [PartyId], [TenantId])
            VALUES ((SELECT MAX([Id]) FROM @submissions), (SELECT MAX([Id]) FROM @parties), @a_tenant);
            INSERT INTO [DueDiligencePersonParticulars]
                ([SubmissionId], [PartyId], [TenantId], [FirstName], [MiddleNames], [FamilyName], [DateOfBirth],
                 [AddressLine1], [AddressLine2], [AddressLine3], [AddressLine4], [AddressCountry])
            VALUES ((SELECT MAX([Id]) FROM @submissions), (SELECT MAX([Id]) FROM @parties), @a_tenant, {firstName}, {middleNames}, {familyName}, {dateOfBirth},
                    {lines[0]}, {lines[1]}, {lines[2]}, {lines[3]}, {country});

            """;
    }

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
