-- The simulator identity check provider (docs/features/due-diligence-identity-checks.md §6.2, R36–R44).
-- The identity records its operator fills, each in a source, removed and never changed; the checks the platform sends,
-- each stored with its answer and a hash of its body so that the same check is answered the same way, keeping the
-- number of a document masked to its last four characters and never in full; and one row of settings with the mode.
-- Every record is an invented person (R44). It does not read the platform; the check id is opaque text. A reset empties
-- the records and the checks, adds the standing records and sets the mode to Answer (R43).
-- The applicator runs this script without a surrounding transaction.

CREATE TABLE [IdentityRecords] (
    [Id] bigint NOT NULL IDENTITY,
    -- {WorldId:N}-IR{n}, n counting the records of the world from 1.
    [RecordId] nvarchar(100) NOT NULL,
    [Source] nvarchar(200) NOT NULL,
    [FirstName] nvarchar(100) NULL,
    [FamilyName] nvarchar(100) NOT NULL,
    [DateOfBirth] date NOT NULL,
    [DocumentType] nvarchar(50) NULL,
    [IssuingCountry] char(2) NULL,
    [DocumentNumber] nvarchar(50) NULL,
    [Detail] nvarchar(500) NULL,
    [AddedAt] datetimeoffset NOT NULL,
    [RemovedAt] datetimeoffset NULL,
    CONSTRAINT [PK_IdentityRecords] PRIMARY KEY ([Id]),
    CONSTRAINT [UX_IdentityRecords_RecordId] UNIQUE ([RecordId]),
    -- R36: a document is all three of its fields or none.
    CONSTRAINT [CK_IdentityRecords_Document] CHECK (
        ([DocumentType] IS NULL AND [IssuingCountry] IS NULL AND [DocumentNumber] IS NULL)
        OR ([DocumentType] IS NOT NULL AND [IssuingCountry] IS NOT NULL AND [DocumentNumber] IS NOT NULL))
);

CREATE TABLE [IdentityChecks] (
    [Id] bigint NOT NULL IDENTITY,
    [CheckId] nvarchar(100) NOT NULL,
    -- R40: SHA-256 of the body as it was read, for the comparison of a repeat.
    [BodyHash] binary(32) NOT NULL,
    [FirstName] nvarchar(100) NULL,
    [MiddleNames] nvarchar(100) NULL,
    [FamilyName] nvarchar(100) NOT NULL,
    [DateOfBirth] date NOT NULL,
    [DocumentType] nvarchar(50) NULL,
    [IssuingCountry] char(2) NULL,
    [DocumentNumberMasked] nvarchar(10) NULL,
    -- {WorldId:N}-IC{n}, n counting the checks of the world from 1.
    [Reference] nvarchar(100) NOT NULL,
    -- The answer as it was returned, JSON.
    [Answer] nvarchar(max) NOT NULL,
    [ReceivedAt] datetimeoffset NOT NULL,
    [SimulatorAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_IdentityChecks] PRIMARY KEY ([Id]),
    CONSTRAINT [UX_IdentityChecks_CheckId] UNIQUE ([CheckId]),
    CONSTRAINT [UX_IdentityChecks_Reference] UNIQUE ([Reference])
);

CREATE TABLE [IdentityCheckSettings] (
    [Id] int NOT NULL,
    -- Answer, Unavailable.
    [Mode] int NOT NULL,
    CONSTRAINT [PK_IdentityCheckSettings] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_IdentityCheckSettings_SingleRow] CHECK ([Id] = 1),
    CONSTRAINT [CK_IdentityCheckSettings_Mode] CHECK ([Mode] BETWEEN 0 AND 1)
);

INSERT INTO [IdentityCheckSettings] ([Id], [Mode]) VALUES (1, 0);
