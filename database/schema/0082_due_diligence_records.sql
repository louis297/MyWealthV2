-- Due diligence records (docs/features/due-diligence-records.md §6).
-- The due diligence record of a Customer: at most one per Customer, created by the first write, never deleted. A
-- record has submissions and parties; the particulars of a person belong to a party in a submission, and the
-- relationship belongs to the submission. In this slice a record has one submission, in preparation, and one party,
-- the Customer. The CHECKs on HolderKind, Kind and Role allow one value each; the item that opens a reserved name
-- widens its CHECK. The country is not a foreign key: Countries is a constant list in Domain. Every FK is RESTRICT.
-- Forward only, no back-fill: a Customer without a row has no record (R4).

CREATE TABLE [DueDiligenceRecords] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [CustomerId] int NOT NULL,
    [HolderKind] int NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_DueDiligenceRecords] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_DueDiligenceRecords_CustomerId] UNIQUE ([CustomerId]),
    CONSTRAINT [UQ_DueDiligenceRecords_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceRecords_Users_TenantId_CustomerId]
        FOREIGN KEY ([TenantId], [CustomerId]) REFERENCES [Users] ([TenantId], [Id]),
    -- R5: Individual only; Company and Trust are reserved.
    CONSTRAINT [CK_DueDiligenceRecords_HolderKind] CHECK ([HolderKind] = 0)
);

CREATE TABLE [DueDiligenceSubmissions] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [RecordId] int NOT NULL,
    [Number] int NOT NULL,
    [Purpose] nvarchar(1000) NULL,
    [SourceOfFunds] nvarchar(1000) NULL,
    [ExpectedDepositsAmount] decimal(18, 4) NULL,
    [ExpectedDepositsCurrency] char(3) NULL,
    [ExpectedActivity] nvarchar(1000) NULL,
    [UpdatedByUserId] int NOT NULL,
    [UpdatedAt] datetimeoffset NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_DueDiligenceSubmissions] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_DueDiligenceSubmissions_RecordId_Number] UNIQUE ([RecordId], [Number]),
    CONSTRAINT [UQ_DueDiligenceSubmissions_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceSubmissions_DueDiligenceRecords_TenantId_RecordId]
        FOREIGN KEY ([TenantId], [RecordId]) REFERENCES [DueDiligenceRecords] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceSubmissions_Users_TenantId_UpdatedByUserId]
        FOREIGN KEY ([TenantId], [UpdatedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceSubmissions_Currencies_ExpectedDepositsCurrency]
        FOREIGN KEY ([ExpectedDepositsCurrency]) REFERENCES [Currencies] ([Code]),
    CONSTRAINT [CK_DueDiligenceSubmissions_Number] CHECK ([Number] >= 1),
    -- R16: an amount and a currency, or neither.
    CONSTRAINT [CK_DueDiligenceSubmissions_ExpectedDeposits] CHECK (
        ([ExpectedDepositsAmount] IS NULL AND [ExpectedDepositsCurrency] IS NULL)
        OR ([ExpectedDepositsAmount] IS NOT NULL AND [ExpectedDepositsCurrency] IS NOT NULL)),
    CONSTRAINT [CK_DueDiligenceSubmissions_ExpectedDepositsAmount] CHECK ([ExpectedDepositsAmount] >= 0)
);

CREATE TABLE [DueDiligenceParties] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [RecordId] int NOT NULL,
    [Kind] int NOT NULL,
    [Role] int NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_DueDiligenceParties] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_DueDiligenceParties_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_DueDiligenceParties_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceParties_DueDiligenceRecords_TenantId_RecordId]
        FOREIGN KEY ([TenantId], [RecordId]) REFERENCES [DueDiligenceRecords] ([TenantId], [Id]),
    -- R7: Person only; Entity is reserved.
    CONSTRAINT [CK_DueDiligenceParties_Kind] CHECK ([Kind] = 0),
    -- R7: Customer only.
    CONSTRAINT [CK_DueDiligenceParties_Role] CHECK ([Role] = 0)
);

-- R7: one Customer party per record.
CREATE UNIQUE INDEX [UX_DueDiligenceParties_RecordId_Customer] ON [DueDiligenceParties] ([RecordId]) WHERE [Role] = 0;

CREATE TABLE [DueDiligencePersonParticulars] (
    [SubmissionId] int NOT NULL,
    [PartyId] int NOT NULL,
    [TenantId] int NOT NULL,
    [FirstName] nvarchar(100) NULL,
    [MiddleNames] nvarchar(100) NULL,
    [FamilyName] nvarchar(100) NULL,
    [DateOfBirth] date NULL,
    [AddressLine1] nvarchar(100) NULL,
    [AddressLine2] nvarchar(100) NULL,
    [AddressLine3] nvarchar(100) NULL,
    [AddressLine4] nvarchar(100) NULL,
    [AddressCountry] char(2) NULL,
    CONSTRAINT [PK_DueDiligencePersonParticulars] PRIMARY KEY ([SubmissionId], [PartyId]),
    CONSTRAINT [FK_DueDiligencePersonParticulars_DueDiligenceSubmissions_TenantId_SubmissionId]
        FOREIGN KEY ([TenantId], [SubmissionId]) REFERENCES [DueDiligenceSubmissions] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligencePersonParticulars_DueDiligenceParties_TenantId_PartyId]
        FOREIGN KEY ([TenantId], [PartyId]) REFERENCES [DueDiligenceParties] ([TenantId], [Id]),
    -- R9: middle names only with a first name.
    CONSTRAINT [CK_DueDiligencePersonParticulars_MiddleNames] CHECK ([MiddleNames] IS NULL OR [FirstName] IS NOT NULL),
    -- R10: the upper bound is the current UTC day, which the application checks.
    CONSTRAINT [CK_DueDiligencePersonParticulars_DateOfBirth] CHECK ([DateOfBirth] >= '1900-01-01'),
    -- R11: a country and a first line, or neither.
    CONSTRAINT [CK_DueDiligencePersonParticulars_Address] CHECK (
        ([AddressCountry] IS NULL AND [AddressLine1] IS NULL)
        OR ([AddressCountry] IS NOT NULL AND [AddressLine1] IS NOT NULL)),
    -- R11: a later line only when the line before it is set.
    CONSTRAINT [CK_DueDiligencePersonParticulars_AddressLines] CHECK (
        ([AddressLine2] IS NULL OR [AddressLine1] IS NOT NULL)
        AND ([AddressLine3] IS NULL OR [AddressLine2] IS NOT NULL)
        AND ([AddressLine4] IS NULL OR [AddressLine3] IS NOT NULL))
);

CREATE INDEX [IX_DueDiligencePersonParticulars_PartyId] ON [DueDiligencePersonParticulars] ([PartyId]);
