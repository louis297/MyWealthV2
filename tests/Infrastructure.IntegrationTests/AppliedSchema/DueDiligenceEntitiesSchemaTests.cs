using Microsoft.Data.SqlClient;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Due-diligence-entities §6: the kinds of holder and of party, the parties of a submission with what each is
/// to the Customer, the particulars of an entity, the two circumstances and the statement of R27, a verification of an
/// entity, of a structure and of an authority, the entity documents and the RWT rate of a company (script 0088).</summary>
[Parallelizable]
public class DueDiligenceEntitiesSchemaTests
{
    private const string Script = "0088_due_diligence_entities.sql";

    [Test]
    public void SchemaDirectory_Includes0088Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task ARecordOfATrust_WithAnEntityCustomerAndARelatedPerson_Inserts()
    {
        (await RunAsync($"""
            {World(holderKind: "2", customerKind: "1")}
            {Entity()}
            {Related(kind: "0", standing: "[PositionTrustee] = 1, [OwnerByControl] = 1, [ActsOnBehalf] = 1, [HoldsLogin] = 1, [Authority] = N'Trustee under the deed.'")}
            SELECT COUNT(*) FROM [DueDiligenceSubmissionParties] WHERE [SubmissionId] = @submission;
            """)).ShouldBe(2);
    }

    [Test]
    public async Task AFourthKindOfHolder_ViolatesTheCheck()
    {
        await ShouldViolate(World(holderKind: "3"), "CK_DueDiligenceRecords_HolderKind");
    }

    [Test]
    public async Task AThirdKindOfParty_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Related(kind: "2")}", "CK_DueDiligenceParties_Kind");
    }

    [Test]
    public async Task AThirdRole_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Related(role: "2")}", "CK_DueDiligenceParties_Role");
    }

    [Test]
    public async Task ASecondCustomerParty_ViolatesTheUniqueIndex()
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"{World()}{Related(role: "0")}"));

        exception.Number.ShouldBe(2601);
        exception.Message.ShouldContain("UX_DueDiligenceParties_RecordId_Customer");
    }

    [Test]
    public async Task TwoLoginHoldersInOneSubmission_ViolateTheUniqueIndex()
    {
        const string Holder = "[ActsOnBehalf] = 1, [HoldsLogin] = 1, [Authority] = N'Attorney.'";
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {Related(standing: Holder)}
            {Related(standing: Holder)}
            """));

        exception.Number.ShouldBe(2601);
        exception.Message.ShouldContain("UX_DueDiligenceSubmissionParties_SubmissionId_HoldsLogin");
    }

    [Test]
    public async Task AnAuthorityWithoutActingOnBehalf_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Related(standing: "[PositionDirector] = 1, [Authority] = N'Resolution.'")}",
            "CK_DueDiligenceSubmissionParties_Authority");
    }

    [Test]
    public async Task ALoginHolderWhoDoesNotAct_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Related(standing: "[PositionDirector] = 1, [HoldsLogin] = 1")}",
            "CK_DueDiligenceSubmissionParties_HoldsLogin");
    }

    [Test]
    public async Task PersonParticularsWithoutTheirSubmissionParty_ViolateTheKey()
    {
        await ShouldViolate($"""
            {World()}
            INSERT INTO [DueDiligenceParties] ([PublicId], [TenantId], [RecordId], [Kind], [Role], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @record, 0, 1, SYSDATETIMEOFFSET(), N'test');
            INSERT INTO [DueDiligencePersonParticulars] ([SubmissionId], [PartyId], [TenantId], [FamilyName])
            VALUES (@submission, SCOPE_IDENTITY(), @a_tenant, N'Harper');
            """, "FK_DueDiligencePersonParticulars_DueDiligenceSubmissionParties_SubmissionId_PartyId");
    }

    [Test]
    public async Task EntityParticularsWithoutTheirSubmissionParty_ViolateTheKey()
    {
        await ShouldViolate($"""
            {World()}
            INSERT INTO [DueDiligenceParties] ([PublicId], [TenantId], [RecordId], [Kind], [Role], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @record, 1, 1, SYSDATETIMEOFFSET(), N'test');
            INSERT INTO [DueDiligenceEntityParticulars] ([SubmissionId], [PartyId], [TenantId], [LegalName])
            VALUES (@submission, SCOPE_IDENTITY(), @a_tenant, N'Example Trustees Limited');
            """, "FK_DueDiligenceEntityParticulars_DueDiligenceSubmissionParties_SubmissionId_PartyId");
    }

    [Test]
    public async Task AnEntityFormedBefore1600_ViolatesTheCheck()
    {
        await ShouldViolate($"{World(holderKind: "1", customerKind: "1")}{Entity(formedOn: "'1599-12-31'")}",
            "CK_DueDiligenceEntityParticulars_FormedOn");
    }

    [Test]
    public async Task AnEntityAddressWithoutACountry_ViolatesTheCheck()
    {
        await ShouldViolate($"{World(holderKind: "1", customerKind: "1")}{Entity(address: "N'1 Example Road', NULL, NULL")}",
            "CK_DueDiligenceEntityParticulars_Address");
    }

    [Test]
    public async Task AnEntityAddressWithASecondLineButNoFirst_ViolatesTheCheck()
    {
        await ShouldViolate($"{World(holderKind: "1", customerKind: "1")}{Entity(address: "NULL, N'Karori', NULL")}",
            "CK_DueDiligenceEntityParticulars_AddressLines");
    }

    [Test]
    public async Task TheCircumstancePersonalAssetVehicle_WithTheStatementOfR27_Inserts()
    {
        (await RunAsync($"""
            {World(holderKind: "2", customerKind: "1")}
            UPDATE [DueDiligenceSubmissions]
            SET [EnhancedReason] = N'A trust.', [CircumstancePersonalAssetVehicle] = 1, [ExaminesSourceOfWealth] = 1,
                [RiskMitigated] = N'Low risk.'
            WHERE [Id] = @submission;
            SELECT COUNT(*) FROM [DueDiligenceSubmissions] WHERE [Id] = @submission AND [RiskMitigated] IS NOT NULL;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task TheCircumstanceNomineeArrangementAlone_IsAnEnhancedPart()
    {
        (await RunAsync($"""
            {World(holderKind: "1", customerKind: "1")}
            UPDATE [DueDiligenceSubmissions]
            SET [EnhancedReason] = N'A nominee.', [CircumstanceNomineeArrangement] = 1, [ExaminesSourceOfFunds] = 1
            WHERE [Id] = @submission;
            SELECT COUNT(*) FROM [DueDiligenceSubmissions] WHERE [Id] = @submission AND [CircumstanceNomineeArrangement] = 1;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task ANewCircumstanceWithoutAReason_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            UPDATE [DueDiligenceSubmissions] SET [CircumstanceNomineeArrangement] = 1 WHERE [Id] = @submission;
            """, "CK_DueDiligenceSubmissions_Enhanced");
    }

    [Test]
    public async Task RiskMitigatedWithASecondCircumstance_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World(holderKind: "2", customerKind: "1")}
            UPDATE [DueDiligenceSubmissions]
            SET [EnhancedReason] = N'A trust.', [CircumstancePersonalAssetVehicle] = 1, [CircumstanceAssessedRisk] = 1,
                [ExaminesSourceOfWealth] = 1, [RiskMitigated] = N'Low risk.'
            WHERE [Id] = @submission;
            """, "CK_DueDiligenceSubmissions_RiskMitigated");
    }

    [Test]
    public async Task RiskMitigatedWithoutTheCircumstance_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            UPDATE [DueDiligenceSubmissions]
            SET [EnhancedReason] = N'Risk.', [CircumstanceAssessedRisk] = 1, [ExaminesSourceOfWealth] = 1,
                [RiskMitigated] = N'Low risk.'
            WHERE [Id] = @submission;
            """, "CK_DueDiligenceSubmissions_RiskMitigated");
    }

    [Test]
    public async Task AVerificationOfTheNameAndTheStructureOfAnEntity_Inserts()
    {
        (await RunAsync($"""
            {World(holderKind: "2", customerKind: "1")}
            {Entity()}
            {Verification(
                name: "1, NULL, N'Harper Family Trust', NULL",
                structure: "1, N'Discretionary family trust', 'NZ', '2015-06-02', N'Three trustees.'",
                note: "N'The deed shows three trustees.'")}
            SELECT COUNT(*) FROM [DueDiligenceVerifications] WHERE [Id] = @verification AND [VerifiesStructure] = 1;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task AVerificationOfANameWithAFamilyNameAndALegalName_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(name: "1, N'Tan', N'Tan Limited', NULL")}",
            "CK_DueDiligenceVerifications_Name");
    }

    [Test]
    public async Task AVerificationOfANameWithNeither_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(name: "1, NULL, NULL, NULL")}", "CK_DueDiligenceVerifications_Name");
    }

    [Test]
    public async Task ARegistrationNumberKeptWithoutTheName_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            {Verification(name: "0, NULL, NULL, N'123456'", authority: "1, N'Attorney.'")}
            """, "CK_DueDiligenceVerifications_Name");
    }

    [Test]
    public async Task AVerificationOfTheStructureWithoutItsText_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            {Verification(structure: "1, N'Company', 'NZ', NULL, NULL", note: "N'Seen.'")}
            """, "CK_DueDiligenceVerifications_Structure");
    }

    [Test]
    public async Task AStructureKeptWithoutItsBit_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            {Verification(name: "1, N'Tan', NULL, NULL", structure: "0, N'Company', NULL, NULL, NULL")}
            """, "CK_DueDiligenceVerifications_Structure");
    }

    [Test]
    public async Task AVerificationOfTheStructureWithoutANote_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            {Verification(structure: "1, NULL, NULL, NULL, N'One director.'", note: "NULL", method: "0")}
            """, "CK_DueDiligenceVerifications_StructureNote");
    }

    [Test]
    public async Task AVerificationOfTheAuthorityWithoutItsText_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Verification(authority: "1, NULL")}", "CK_DueDiligenceVerifications_Authority");
    }

    [Test]
    public async Task AnAuthorityKeptWithoutItsBit_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            {Verification(name: "1, N'Tan', NULL, NULL", authority: "0, N'Attorney.'")}
            """, "CK_DueDiligenceVerifications_Authority");
    }

    [Test]
    public async Task AVerificationOfTheAuthorityAlone_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Verification(authority: "1, N'Enduring power of attorney.'")}
            SELECT COUNT(*) FROM [DueDiligenceVerifications] WHERE [Id] = @verification AND [VerifiesAuthority] = 1;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task AVerificationWithoutASubmissionParty_ViolatesTheKey()
    {
        await ShouldViolate($"""
            {World()}
            DELETE FROM [DueDiligencePersonParticulars] WHERE [SubmissionId] = @submission AND [PartyId] = @party;
            DELETE FROM [DueDiligenceSubmissionParties] WHERE [SubmissionId] = @submission AND [PartyId] = @party;
            {Verification(name: "1, N'Tan', NULL, NULL")}
            """, "FK_DueDiligenceVerifications_DueDiligenceSubmissionParties_SubmissionId_PartyId");
    }

    [Test]
    public async Task AnEntityDocumentWithADescription_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Document(type: "18")}
            SELECT COUNT(*) FROM [DueDiligenceDocuments] WHERE [Id] = @document AND [Type] = 18;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task AnEntityDocumentWithANumber_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Document(type: "22", number: "N'123'")}", "CK_DueDiligenceDocuments_Supporting");
    }

    [Test]
    public async Task AnEntityDocumentWithoutADescription_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Document(type: "20", description: "NULL")}", "CK_DueDiligenceDocuments_Supporting");
    }

    [Test]
    public async Task ATwentyFourthType_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Document(type: "23")}", "CK_DueDiligenceDocuments_Type");
    }

    [Test]
    public async Task ATaxProfileWithTheRate28_Inserts()
    {
        (await RunAsync($"""
            {ScratchSchemaDatabase.TenantRows("a", Code())}
            INSERT INTO [CustomerTaxProfiles]
                ([TenantId], [UserId], [TaxResidency], [IrdNumberHeld], [RwtRatePercent], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy])
            VALUES (@a_tenant, @a_customer, 0, 1, 28, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            SELECT COUNT(*) FROM [CustomerTaxProfiles] WHERE [UserId] = @a_customer AND [RwtRatePercent] = 28;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task ATaxProfileWithTheRate25_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {ScratchSchemaDatabase.TenantRows("a", Code())}
            INSERT INTO [CustomerTaxProfiles]
                ([TenantId], [UserId], [TaxResidency], [IrdNumberHeld], [RwtRatePercent], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy])
            VALUES (@a_tenant, @a_customer, 0, 1, 25, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            """, "CK_CustomerTaxProfiles_RwtRatePercent");
    }

    [Test]
    public async Task EachSubmissionTheScriptMet_GetsARowForItsCustomerParty_WithNothingSet()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("DueDiligenceEntitiesParties");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync($"""
            {ScratchSchemaDatabase.TenantRows("a", "entities")}
            INSERT INTO [DueDiligenceRecords] ([TenantId], [CustomerId], [HolderKind], [Created], [CreatedBy])
            VALUES (@a_tenant, @a_customer, 0, SYSDATETIMEOFFSET(), N'test');
            DECLARE @record int = SCOPE_IDENTITY();
            INSERT INTO [DueDiligenceParties] ([PublicId], [TenantId], [RecordId], [Kind], [Role], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @record, 0, 0, SYSDATETIMEOFFSET(), N'test');
            DECLARE @party int = SCOPE_IDENTITY();
            INSERT INTO [DueDiligenceSubmissions] ([TenantId], [RecordId], [Number], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy])
            VALUES (@a_tenant, @record, 1, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            INSERT INTO [DueDiligencePersonParticulars] ([SubmissionId], [PartyId], [TenantId], [FamilyName])
            VALUES (SCOPE_IDENTITY(), @party, @a_tenant, N'Lee');
            INSERT INTO [DueDiligenceSubmissions] ([TenantId], [RecordId], [Number], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy])
            VALUES (@a_tenant, @record, 2, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            INSERT INTO [DueDiligencePersonParticulars] ([SubmissionId], [PartyId], [TenantId], [FamilyName])
            VALUES (SCOPE_IDENTITY(), @party, @a_tenant, N'Lee');
            """);
        await db.ApplyAllAsync();

        var rows = await db.ReadAsync("""
            SELECT s.[Number],
                   p.[PositionTrustee] | p.[PositionSettlor] | p.[PositionProtector] | p.[PositionBeneficiary]
                   | p.[PositionDirector] | p.[PositionShareholder] | p.[PositionNomineeDirector] | p.[PositionNomineeShareholder]
                   | p.[OwnerByOwnership] | p.[OwnerByControl] | p.[ActsOnBehalf] | p.[HoldsLogin],
                   p.[Authority], p.[Note]
            FROM [DueDiligenceSubmissionParties] p
            JOIN [DueDiligenceSubmissions] s ON s.[Id] = p.[SubmissionId]
            ORDER BY s.[Number];
            """);

        rows.Select(row => (Convert.ToInt32(row[0]), (bool)row[1], row[2], row[3]))
            .ShouldBe([(1, false, (object)DBNull.Value, (object)DBNull.Value), (2, false, DBNull.Value, DBNull.Value)]);
    }

    private static string Code() => Guid.NewGuid().ToString("N")[..12];

    private static async Task ShouldViolate(string statement, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(statement));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    /// <summary>A tenant (<c>@a_*</c>) with a record of its Customer in preparation: <c>@record</c>,
    /// <c>@submission</c>, and the Customer party <c>@party</c> in it. A person's particulars are written for a
    /// Customer party of the kind <c>Person</c>; an entity's are written by <see cref="Entity"/>.</summary>
    private static string World(string holderKind = "0", string customerKind = "0") =>
        ScratchSchemaDatabase.TenantRows("a", Code()) + $"""
        INSERT INTO [DueDiligenceRecords] ([TenantId], [CustomerId], [HolderKind], [Created], [CreatedBy])
        VALUES (@a_tenant, @a_customer, {holderKind}, SYSDATETIMEOFFSET(), N'test');
        DECLARE @record int = SCOPE_IDENTITY();
        INSERT INTO [DueDiligenceSubmissions] ([TenantId], [RecordId], [Number], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy])
        VALUES (@a_tenant, @record, 1, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @submission int = SCOPE_IDENTITY();
        INSERT INTO [DueDiligenceParties] ([PublicId], [TenantId], [RecordId], [Kind], [Role], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @record, {customerKind}, 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @party int = SCOPE_IDENTITY();
        INSERT INTO [DueDiligenceSubmissionParties] ([SubmissionId], [PartyId], [TenantId])
        VALUES (@submission, @party, @a_tenant);
        {(customerKind == "0"
            ? """
              INSERT INTO [DueDiligencePersonParticulars]
                  ([SubmissionId], [PartyId], [TenantId], [FirstName], [FamilyName], [DateOfBirth], [AddressLine1], [AddressCountry])
              VALUES (@submission, @party, @a_tenant, N'Morgan', N'Tan', '1971-08-02', N'1 Example Street', 'NZ');
              """
            : string.Empty)}
        DECLARE @related int;
        DECLARE @verification int;
        DECLARE @document int;

        """;

    /// <summary>The particulars of the entity <c>@party</c> in <c>@submission</c>. <paramref name="address"/> is the first
    /// line, the second and the country.</summary>
    private static string Entity(
        string formedOn = "'2015-06-02'",
        string address = "N'18 Example Road', N'Karori', 'NZ'") => $"""
        INSERT INTO [DueDiligenceEntityParticulars]
            ([SubmissionId], [PartyId], [TenantId], [LegalName], [LegalForm], [Country], [RegistrationNumber], [FormedOn],
             [AddressLine1], [AddressLine2], [AddressCountry], [Structure], [BeneficiaryClasses], [CharitableObjects])
        VALUES (@submission, @party, @a_tenant, N'Harper Family Trust', N'Discretionary family trust', 'NZ', NULL, {formedOn},
                {address}, N'Three trustees.', N'The children.', NULL);

        """;

    /// <summary>A related party of <c>@record</c> in <c>@submission</c>, in <c>@related</c>, with <paramref name="standing"/>
    /// set on its row; a person with a family name, or an entity with a legal name.</summary>
    private static string Related(
        string kind = "0",
        string role = "1",
        string standing = "[PositionDirector] = 1") => $"""
        INSERT INTO [DueDiligenceParties] ([PublicId], [TenantId], [RecordId], [Kind], [Role], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @record, {kind}, {role}, SYSDATETIMEOFFSET(), N'test');
        SET @related = SCOPE_IDENTITY();
        INSERT INTO [DueDiligenceSubmissionParties] ([SubmissionId], [PartyId], [TenantId])
        VALUES (@submission, @related, @a_tenant);
        UPDATE [DueDiligenceSubmissionParties] SET {standing} WHERE [SubmissionId] = @submission AND [PartyId] = @related;

        """;

    /// <summary>A verification of <c>@party</c>, by the method <c>Other</c> unless <paramref name="method"/> says.
    /// <paramref name="name"/> is the bit, the family name, the legal name and the registration number;
    /// <paramref name="structure"/> the bit, the legal form, the country, the day of formation and the structure;
    /// <paramref name="authority"/> the bit and the text.</summary>
    private static string Verification(
        string name = "0, NULL, NULL, NULL",
        string structure = "0, NULL, NULL, NULL, NULL",
        string authority = "0, NULL",
        string note = "N'Received by email.'",
        string method = "3") => $"""
        INSERT INTO [DueDiligenceVerifications]
            ([PublicId], [TenantId], [PartyId], [SubmissionId], [Method], [VerifiesName], [FamilyName], [LegalName],
             [RegistrationNumber], [VerifiesDateOfBirth],
             [VerifiesStructure], [LegalForm], [Country], [FormedOn], [Structure],
             [VerifiesAuthority], [Authority],
             [VerifiedOn], [Note], [VerifiedByUserId], [VerifiedByName], [RecordedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @party, @submission, {method}, {name}, 0,
                {structure},
                {authority},
                '2026-12-16', {note}, @a_adviser, N'Alex Adviser', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        SET @verification = SCOPE_IDENTITY();

        """;

    private static string Document(
        string type,
        string number = "NULL",
        string description = "N'Trust deed of 2 June 2015'") => $"""
        INSERT INTO [DueDiligenceDocuments]
            ([PublicId], [TenantId], [PartyId], [Type], [Description], [IssuingCountry], [Number], [NumberNormalized],
             [RecordedByUserId], [RecordedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @party, {type}, {description}, NULL, {number}, {number},
                @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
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
