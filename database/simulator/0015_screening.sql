-- The simulator screening provider (docs/features/due-diligence-screening.md §6.2, R47–R55).
-- The list entries its operator fills, each of the kind PoliticallyExposedPerson or Sanctions, removed and never
-- changed; the checks the platform sends, each stored with its answer so that the same check is answered the same
-- way; and one row of settings with the mode. Every entry is an invented person (R55). It does not read the platform;
-- the check id is opaque text. A reset empties the entries and the checks, adds the standing entries and sets the mode
-- to Answer (R53).
-- The applicator runs this script without a surrounding transaction.

CREATE TABLE [ScreeningEntries] (
    [Id] bigint NOT NULL IDENTITY,
    -- {WorldId:N}-SE{n}, n counting the entries of the world from 1.
    [EntryId] nvarchar(100) NOT NULL,
    -- PoliticallyExposedPerson, Sanctions.
    [Kind] int NOT NULL,
    [FirstName] nvarchar(100) NULL,
    [FamilyName] nvarchar(100) NOT NULL,
    [DateOfBirth] date NULL,
    [Country] char(2) NULL,
    [ListName] nvarchar(200) NOT NULL,
    [Detail] nvarchar(1000) NULL,
    [AddedAt] datetimeoffset NOT NULL,
    [RemovedAt] datetimeoffset NULL,
    CONSTRAINT [PK_ScreeningEntries] PRIMARY KEY ([Id]),
    CONSTRAINT [UX_ScreeningEntries_EntryId] UNIQUE ([EntryId]),
    CONSTRAINT [CK_ScreeningEntries_Kind] CHECK ([Kind] BETWEEN 0 AND 1)
);

CREATE TABLE [ScreeningChecks] (
    [Id] bigint NOT NULL IDENTITY,
    [CheckId] nvarchar(100) NOT NULL,
    [FirstName] nvarchar(100) NULL,
    [MiddleNames] nvarchar(100) NULL,
    [FamilyName] nvarchar(100) NOT NULL,
    [DateOfBirth] date NOT NULL,
    -- {WorldId:N}-SC{n}, n counting the checks of the world from 1.
    [Reference] nvarchar(100) NOT NULL,
    -- The answer as it was returned, JSON.
    [Answer] nvarchar(max) NOT NULL,
    [ReceivedAt] datetimeoffset NOT NULL,
    [SimulatorAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_ScreeningChecks] PRIMARY KEY ([Id]),
    CONSTRAINT [UX_ScreeningChecks_CheckId] UNIQUE ([CheckId]),
    CONSTRAINT [UX_ScreeningChecks_Reference] UNIQUE ([Reference])
);

CREATE TABLE [ScreeningSettings] (
    [Id] int NOT NULL,
    -- Answer, Unavailable.
    [Mode] int NOT NULL,
    CONSTRAINT [PK_ScreeningSettings] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_ScreeningSettings_SingleRow] CHECK ([Id] = 1),
    CONSTRAINT [CK_ScreeningSettings_Mode] CHECK ([Mode] BETWEEN 0 AND 1)
);

INSERT INTO [ScreeningSettings] ([Id], [Mode]) VALUES (1, 0);
