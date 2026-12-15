-- Companies, trusts and related parties (docs/features/due-diligence-entities.md §6).
-- A due diligence record may be of a Company or a Trust beside an Individual; its Customer party is then an entity.
-- A record may name related parties, each a person or an entity. What a party is to the Customer belongs to a party in
-- a submission: DueDiligenceSubmissionParties holds one row for each party in a submission, the Customer party
-- included, and the particulars of a person or of an entity hang on that row. A submission may name the circumstances
-- PersonalAssetVehicle and NomineeArrangement, and the statement of R27. A verification may be of an entity, and may
-- verify a structure or an authority; a document may be one of five entity types. A company may choose the RWT rate
-- 28. A set of names is one bit column per name. Every FK is RESTRICT. No record gets a kind, a party or a
-- circumstance from this script: every record that exists stays Individual with one party (R3), and each submission
-- gets one row for its Customer party, with nothing set.

ALTER TABLE [DueDiligenceRecords] DROP CONSTRAINT [CK_DueDiligenceRecords_HolderKind];

ALTER TABLE [DueDiligenceRecords] ADD
    -- R4: Individual, Company or Trust.
    CONSTRAINT [CK_DueDiligenceRecords_HolderKind] CHECK ([HolderKind] BETWEEN 0 AND 2);

ALTER TABLE [DueDiligenceParties] DROP CONSTRAINT [CK_DueDiligenceParties_Kind];

ALTER TABLE [DueDiligenceParties] DROP CONSTRAINT [CK_DueDiligenceParties_Role];

ALTER TABLE [DueDiligenceParties] ADD
    -- R8: Person or Entity.
    CONSTRAINT [CK_DueDiligenceParties_Kind] CHECK ([Kind] IN (0, 1)),
    -- R8: Customer or Related.
    CONSTRAINT [CK_DueDiligenceParties_Role] CHECK ([Role] IN (0, 1));

CREATE INDEX [IX_DueDiligenceParties_RecordId] ON [DueDiligenceParties] ([RecordId]);

-- R9, R16 to R20: a party in a submission, with what it is to the Customer. The Customer party's row has nothing set.
-- A row whose party left the submission stays, with nothing set, while a verification names it.
CREATE TABLE [DueDiligenceSubmissionParties] (
    [SubmissionId] int NOT NULL,
    [PartyId] int NOT NULL,
    [TenantId] int NOT NULL,
    [PositionTrustee] bit NOT NULL CONSTRAINT [DF_DueDiligenceSubmissionParties_PositionTrustee] DEFAULT (0),
    [PositionSettlor] bit NOT NULL CONSTRAINT [DF_DueDiligenceSubmissionParties_PositionSettlor] DEFAULT (0),
    [PositionProtector] bit NOT NULL CONSTRAINT [DF_DueDiligenceSubmissionParties_PositionProtector] DEFAULT (0),
    [PositionBeneficiary] bit NOT NULL CONSTRAINT [DF_DueDiligenceSubmissionParties_PositionBeneficiary] DEFAULT (0),
    [PositionDirector] bit NOT NULL CONSTRAINT [DF_DueDiligenceSubmissionParties_PositionDirector] DEFAULT (0),
    [PositionShareholder] bit NOT NULL CONSTRAINT [DF_DueDiligenceSubmissionParties_PositionShareholder] DEFAULT (0),
    [PositionNomineeDirector] bit NOT NULL CONSTRAINT [DF_DueDiligenceSubmissionParties_PositionNomineeDirector] DEFAULT (0),
    [PositionNomineeShareholder] bit NOT NULL CONSTRAINT [DF_DueDiligenceSubmissionParties_PositionNomineeShareholder] DEFAULT (0),
    [OwnerByOwnership] bit NOT NULL CONSTRAINT [DF_DueDiligenceSubmissionParties_OwnerByOwnership] DEFAULT (0),
    [OwnerByControl] bit NOT NULL CONSTRAINT [DF_DueDiligenceSubmissionParties_OwnerByControl] DEFAULT (0),
    [ActsOnBehalf] bit NOT NULL CONSTRAINT [DF_DueDiligenceSubmissionParties_ActsOnBehalf] DEFAULT (0),
    [HoldsLogin] bit NOT NULL CONSTRAINT [DF_DueDiligenceSubmissionParties_HoldsLogin] DEFAULT (0),
    [Authority] nvarchar(500) NULL,
    [Note] nvarchar(1000) NULL,
    CONSTRAINT [PK_DueDiligenceSubmissionParties] PRIMARY KEY ([SubmissionId], [PartyId]),
    CONSTRAINT [FK_DueDiligenceSubmissionParties_DueDiligenceSubmissions_TenantId_SubmissionId]
        FOREIGN KEY ([TenantId], [SubmissionId]) REFERENCES [DueDiligenceSubmissions] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceSubmissionParties_DueDiligenceParties_TenantId_PartyId]
        FOREIGN KEY ([TenantId], [PartyId]) REFERENCES [DueDiligenceParties] ([TenantId], [Id]),
    -- R18: an authority only for a party that acts on behalf.
    CONSTRAINT [CK_DueDiligenceSubmissionParties_Authority] CHECK ([Authority] IS NULL OR [ActsOnBehalf] = 1),
    -- R19: the login only of a party that acts on behalf.
    CONSTRAINT [CK_DueDiligenceSubmissionParties_HoldsLogin] CHECK ([HoldsLogin] = 0 OR [ActsOnBehalf] = 1)
);

CREATE INDEX [IX_DueDiligenceSubmissionParties_PartyId] ON [DueDiligenceSubmissionParties] ([PartyId]);

-- R19: at most one party of a submission holds the login.
CREATE UNIQUE INDEX [UX_DueDiligenceSubmissionParties_SubmissionId_HoldsLogin]
    ON [DueDiligenceSubmissionParties] ([SubmissionId]) WHERE [HoldsLogin] = 1;

-- Every submission that exists holds its Customer party, which is every party it has particulars for.
EXEC(N'
INSERT INTO [DueDiligenceSubmissionParties] ([SubmissionId], [PartyId], [TenantId])
SELECT [SubmissionId], [PartyId], [TenantId] FROM [DueDiligencePersonParticulars];
');

ALTER TABLE [DueDiligencePersonParticulars] ADD
    CONSTRAINT [FK_DueDiligencePersonParticulars_DueDiligenceSubmissionParties_SubmissionId_PartyId]
        FOREIGN KEY ([SubmissionId], [PartyId]) REFERENCES [DueDiligenceSubmissionParties] ([SubmissionId], [PartyId]);

-- R13, R14: the particulars of an entity in a submission.
CREATE TABLE [DueDiligenceEntityParticulars] (
    [SubmissionId] int NOT NULL,
    [PartyId] int NOT NULL,
    [TenantId] int NOT NULL,
    [LegalName] nvarchar(200) NULL,
    [LegalForm] nvarchar(200) NULL,
    [Country] char(2) NULL,
    [RegistrationNumber] nvarchar(50) NULL,
    [FormedOn] date NULL,
    [AddressLine1] nvarchar(100) NULL,
    [AddressLine2] nvarchar(100) NULL,
    [AddressLine3] nvarchar(100) NULL,
    [AddressLine4] nvarchar(100) NULL,
    [AddressCountry] char(2) NULL,
    [Structure] nvarchar(2000) NULL,
    [BeneficiaryClasses] nvarchar(2000) NULL,
    [CharitableObjects] nvarchar(2000) NULL,
    CONSTRAINT [PK_DueDiligenceEntityParticulars] PRIMARY KEY ([SubmissionId], [PartyId]),
    CONSTRAINT [FK_DueDiligenceEntityParticulars_DueDiligenceSubmissions_TenantId_SubmissionId]
        FOREIGN KEY ([TenantId], [SubmissionId]) REFERENCES [DueDiligenceSubmissions] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceEntityParticulars_DueDiligenceParties_TenantId_PartyId]
        FOREIGN KEY ([TenantId], [PartyId]) REFERENCES [DueDiligenceParties] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceEntityParticulars_DueDiligenceSubmissionParties_SubmissionId_PartyId]
        FOREIGN KEY ([SubmissionId], [PartyId]) REFERENCES [DueDiligenceSubmissionParties] ([SubmissionId], [PartyId]),
    -- R13: the upper bound is the day after the current UTC day, which the application checks.
    CONSTRAINT [CK_DueDiligenceEntityParticulars_FormedOn] CHECK ([FormedOn] >= '1600-01-01'),
    -- R13: a country and a first line, or neither.
    CONSTRAINT [CK_DueDiligenceEntityParticulars_Address] CHECK (
        ([AddressCountry] IS NULL AND [AddressLine1] IS NULL)
        OR ([AddressCountry] IS NOT NULL AND [AddressLine1] IS NOT NULL)),
    -- R13: a later line only when the line before it is set.
    CONSTRAINT [CK_DueDiligenceEntityParticulars_AddressLines] CHECK (
        ([AddressLine2] IS NULL OR [AddressLine1] IS NOT NULL)
        AND ([AddressLine3] IS NULL OR [AddressLine2] IS NOT NULL)
        AND ([AddressLine4] IS NULL OR [AddressLine3] IS NOT NULL))
);

CREATE INDEX [IX_DueDiligenceEntityParticulars_PartyId] ON [DueDiligenceEntityParticulars] ([PartyId]);

ALTER TABLE [DueDiligenceSubmissions] ADD
    [CircumstancePersonalAssetVehicle] bit NOT NULL
        CONSTRAINT [DF_DueDiligenceSubmissions_CircumstancePersonalAssetVehicle] DEFAULT (0),
    [CircumstanceNomineeArrangement] bit NOT NULL
        CONSTRAINT [DF_DueDiligenceSubmissions_CircumstanceNomineeArrangement] DEFAULT (0),
    [RiskMitigated] nvarchar(1000) NULL;

ALTER TABLE [DueDiligenceVerifications] ADD
    [VerifiesStructure] bit NOT NULL CONSTRAINT [DF_DueDiligenceVerifications_VerifiesStructure] DEFAULT (0),
    [VerifiesAuthority] bit NOT NULL CONSTRAINT [DF_DueDiligenceVerifications_VerifiesAuthority] DEFAULT (0),
    [LegalName] nvarchar(200) NULL,
    [RegistrationNumber] nvarchar(50) NULL,
    [LegalForm] nvarchar(200) NULL,
    [Country] char(2) NULL,
    [FormedOn] date NULL,
    [Structure] nvarchar(2000) NULL,
    [Authority] nvarchar(500) NULL;

ALTER TABLE [DueDiligenceVerifications]
    DROP CONSTRAINT [FK_DueDiligenceVerifications_DueDiligencePersonParticulars_SubmissionId_PartyId];

ALTER TABLE [DueDiligenceVerifications] ADD
    -- R29: the party in the submission the verification read.
    CONSTRAINT [FK_DueDiligenceVerifications_DueDiligenceSubmissionParties_SubmissionId_PartyId]
        FOREIGN KEY ([SubmissionId], [PartyId]) REFERENCES [DueDiligenceSubmissionParties] ([SubmissionId], [PartyId]);

EXEC(N'
ALTER TABLE [DueDiligenceSubmissions] DROP CONSTRAINT [CK_DueDiligenceSubmissions_Enhanced];

ALTER TABLE [DueDiligenceSubmissions] ADD
    -- Due-diligence-enhanced R6 to R9, due-diligence-entities R25: a reason with at least one of the six circumstances
    -- and at least one examined source, or none of them.
    CONSTRAINT [CK_DueDiligenceSubmissions_Enhanced] CHECK (
        ([EnhancedReason] IS NOT NULL
            AND ([CircumstanceHighRiskCountry] = 1 OR [CircumstancePoliticallyExposedPerson] = 1
                 OR [CircumstanceUnusualTransactions] = 1 OR [CircumstanceAssessedRisk] = 1
                 OR [CircumstancePersonalAssetVehicle] = 1 OR [CircumstanceNomineeArrangement] = 1)
            AND ([ExaminesSourceOfWealth] = 1 OR [ExaminesSourceOfFunds] = 1))
        OR ([EnhancedReason] IS NULL
            AND [CircumstanceHighRiskCountry] = 0 AND [CircumstancePoliticallyExposedPerson] = 0
            AND [CircumstanceUnusualTransactions] = 0 AND [CircumstanceAssessedRisk] = 0
            AND [CircumstancePersonalAssetVehicle] = 0 AND [CircumstanceNomineeArrangement] = 0
            AND [ExaminesSourceOfWealth] = 0 AND [ExaminesSourceOfFunds] = 0)),
    -- R27: the statement only with PersonalAssetVehicle and no other circumstance.
    CONSTRAINT [CK_DueDiligenceSubmissions_RiskMitigated] CHECK (
        [RiskMitigated] IS NULL
        OR ([CircumstancePersonalAssetVehicle] = 1
            AND [CircumstanceHighRiskCountry] = 0 AND [CircumstancePoliticallyExposedPerson] = 0
            AND [CircumstanceUnusualTransactions] = 0 AND [CircumstanceAssessedRisk] = 0
            AND [CircumstanceNomineeArrangement] = 0));

ALTER TABLE [DueDiligenceVerifications] DROP CONSTRAINT [CK_DueDiligenceVerifications_Verifies];

ALTER TABLE [DueDiligenceVerifications] DROP CONSTRAINT [CK_DueDiligenceVerifications_Name];

ALTER TABLE [DueDiligenceVerifications] ADD
    -- R29: at least one of the seven.
    CONSTRAINT [CK_DueDiligenceVerifications_Verifies] CHECK (
        [VerifiesName] = 1 OR [VerifiesDateOfBirth] = 1 OR [VerifiesAddress] = 1
        OR [VerifiesSourceOfWealth] = 1 OR [VerifiesSourceOfFunds] = 1
        OR [VerifiesStructure] = 1 OR [VerifiesAuthority] = 1),
    -- R29: the name of a person or of an entity, never both, when it verifies the name; no name when it does not.
    CONSTRAINT [CK_DueDiligenceVerifications_Name] CHECK (
        ([VerifiesName] = 1
            AND (([FamilyName] IS NOT NULL AND [LegalName] IS NULL AND [RegistrationNumber] IS NULL)
                 OR ([FamilyName] IS NULL AND [FirstName] IS NULL AND [MiddleNames] IS NULL AND [LegalName] IS NOT NULL)))
        OR ([VerifiesName] = 0 AND [FirstName] IS NULL AND [MiddleNames] IS NULL AND [FamilyName] IS NULL
            AND [LegalName] IS NULL AND [RegistrationNumber] IS NULL)),
    -- R29: the structure exactly when it verifies it; the legal form, the country and the day only then.
    CONSTRAINT [CK_DueDiligenceVerifications_Structure] CHECK (
        ([VerifiesStructure] = 1 AND [Structure] IS NOT NULL)
        OR ([VerifiesStructure] = 0 AND [Structure] IS NULL AND [LegalForm] IS NULL AND [Country] IS NULL
            AND [FormedOn] IS NULL)),
    -- R29: the authority exactly when it verifies it.
    CONSTRAINT [CK_DueDiligenceVerifications_Authority] CHECK (
        ([VerifiesAuthority] = 1 AND [Authority] IS NOT NULL)
        OR ([VerifiesAuthority] = 0 AND [Authority] IS NULL)),
    -- R29: a note when it verifies a structure.
    CONSTRAINT [CK_DueDiligenceVerifications_StructureNote] CHECK ([VerifiesStructure] = 0 OR [Note] IS NOT NULL);

ALTER TABLE [DueDiligenceDocuments] DROP CONSTRAINT [CK_DueDiligenceDocuments_Type];

ALTER TABLE [DueDiligenceDocuments] DROP CONSTRAINT [CK_DueDiligenceDocuments_Supporting];

ALTER TABLE [DueDiligenceDocuments] ADD
    -- R28: the eleven identity types, the seven supporting types and the five entity types.
    CONSTRAINT [CK_DueDiligenceDocuments_Type] CHECK ([Type] BETWEEN 0 AND 22),
    -- R28: a supporting or an entity document takes no number, and has a description unless it is removed.
    CONSTRAINT [CK_DueDiligenceDocuments_Supporting] CHECK (
        [Type] < 11
        OR ([Number] IS NULL AND ([Description] IS NOT NULL OR [RemovedAt] IS NOT NULL)));
');

ALTER TABLE [CustomerTaxProfiles] DROP CONSTRAINT [CK_CustomerTaxProfiles_RwtRatePercent];

ALTER TABLE [CustomerTaxProfiles] ADD
    -- R37: the five rates of a person and the 28 of a company; which a Customer may choose is the application's.
    CONSTRAINT [CK_CustomerTaxProfiles_RwtRatePercent] CHECK ([RwtRatePercent] IN (10.5, 17.5, 28, 30, 33, 39));
