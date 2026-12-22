-- Fact finds (docs/features/fact-finds.md §6).
-- What a firm learned about a Customer for its advice: at most one per Customer, created by the first write, never
-- deleted. A fact find has versions, each one whole set of the four parts (the financial situation, the needs, the
-- investment experience and the goals), each part with the day the Customer said it. A goal belongs to the fact find
-- and keeps its id; a version says what the goal is. In this slice a fact find has one version, which every write
-- replaces. That a line or a goal is in a version whose part has a stated day, and that a version names only goals of
-- its own fact find, are held by the domain: the rows are in other tables. Every FK is RESTRICT.
-- Forward only, no back-fill: a Customer without a row has no fact find (R4).

CREATE TABLE [FactFinds] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [CustomerId] int NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_FactFinds] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FactFinds_CustomerId] UNIQUE ([CustomerId]),
    CONSTRAINT [UQ_FactFinds_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_FactFinds_Users_TenantId_CustomerId]
        FOREIGN KEY ([TenantId], [CustomerId]) REFERENCES [Users] ([TenantId], [Id])
);

CREATE TABLE [FactFindVersions] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [FactFindId] int NOT NULL,
    [Number] int NOT NULL,
    [SituationStatedOn] date NULL,
    [SavingsPerYearAmount] decimal(18, 4) NULL,
    [SavingsPerYearCurrency] char(3) NULL,
    [SituationNote] nvarchar(2000) NULL,
    [NeedsStatedOn] date NULL,
    [Needs] nvarchar(2000) NULL,
    [ExperienceStatedOn] date NULL,
    [Experience] nvarchar(2000) NULL,
    [GoalsStatedOn] date NULL,
    [UpdatedByUserId] int NOT NULL,
    [UpdatedAt] datetimeoffset NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_FactFindVersions] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FactFindVersions_FactFindId_Number] UNIQUE ([FactFindId], [Number]),
    CONSTRAINT [UQ_FactFindVersions_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_FactFindVersions_FactFinds_TenantId_FactFindId]
        FOREIGN KEY ([TenantId], [FactFindId]) REFERENCES [FactFinds] ([TenantId], [Id]),
    CONSTRAINT [FK_FactFindVersions_Users_TenantId_UpdatedByUserId]
        FOREIGN KEY ([TenantId], [UpdatedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_FactFindVersions_Currencies_SavingsPerYearCurrency]
        FOREIGN KEY ([SavingsPerYearCurrency]) REFERENCES [Currencies] ([Code]),
    CONSTRAINT [CK_FactFindVersions_Number] CHECK ([Number] >= 1),
    -- R11: an amount and a currency, or neither.
    CONSTRAINT [CK_FactFindVersions_SavingsPerYear] CHECK (
        ([SavingsPerYearAmount] IS NULL AND [SavingsPerYearCurrency] IS NULL)
        OR ([SavingsPerYearAmount] IS NOT NULL AND [SavingsPerYearCurrency] IS NOT NULL)),
    CONSTRAINT [CK_FactFindVersions_SavingsPerYearAmount] CHECK ([SavingsPerYearAmount] >= 0),
    -- R6, R7: a part that holds something has a stated day. A situation with a day may hold its lines only.
    CONSTRAINT [CK_FactFindVersions_Situation] CHECK (
        [SituationStatedOn] IS NOT NULL OR ([SavingsPerYearAmount] IS NULL AND [SituationNote] IS NULL)),
    CONSTRAINT [CK_FactFindVersions_Needs] CHECK (
        ([NeedsStatedOn] IS NULL AND [Needs] IS NULL) OR ([NeedsStatedOn] IS NOT NULL AND [Needs] IS NOT NULL)),
    CONSTRAINT [CK_FactFindVersions_Experience] CHECK (
        ([ExperienceStatedOn] IS NULL AND [Experience] IS NULL)
        OR ([ExperienceStatedOn] IS NOT NULL AND [Experience] IS NOT NULL))
);

CREATE TABLE [FactFindLines] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [VersionId] int NOT NULL,
    [Position] int NOT NULL,
    [Kind] int NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [Amount] decimal(18, 4) NOT NULL,
    [Currency] char(3) NOT NULL,
    CONSTRAINT [PK_FactFindLines] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FactFindLines_VersionId_Position] UNIQUE ([VersionId], [Position]),
    CONSTRAINT [FK_FactFindLines_FactFindVersions_TenantId_VersionId]
        FOREIGN KEY ([TenantId], [VersionId]) REFERENCES [FactFindVersions] ([TenantId], [Id]),
    CONSTRAINT [FK_FactFindLines_Currencies_Currency] FOREIGN KEY ([Currency]) REFERENCES [Currencies] ([Code]),
    CONSTRAINT [CK_FactFindLines_Position] CHECK ([Position] >= 0),
    -- R9: 0 Income, 1 Spending, 2 Asset, 3 Debt.
    CONSTRAINT [CK_FactFindLines_Kind] CHECK ([Kind] BETWEEN 0 AND 3),
    CONSTRAINT [CK_FactFindLines_Amount] CHECK ([Amount] > 0)
);

-- R17: a goal as a thing that stays across versions.
CREATE TABLE [FactFindGoals] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [FactFindId] int NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_FactFindGoals] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FactFindGoals_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_FactFindGoals_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_FactFindGoals_FactFinds_TenantId_FactFindId]
        FOREIGN KEY ([TenantId], [FactFindId]) REFERENCES [FactFinds] ([TenantId], [Id])
);

-- R16: what a version says of a goal. Position orders the goals; its value means nothing.
CREATE TABLE [FactFindVersionGoals] (
    [VersionId] int NOT NULL,
    [GoalId] int NOT NULL,
    [TenantId] int NOT NULL,
    [Position] int NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [Amount] decimal(18, 4) NULL,
    [Currency] char(3) NULL,
    [TargetDate] date NULL,
    [Importance] int NOT NULL,
    CONSTRAINT [PK_FactFindVersionGoals] PRIMARY KEY ([VersionId], [GoalId]),
    CONSTRAINT [UQ_FactFindVersionGoals_VersionId_Position] UNIQUE ([VersionId], [Position]),
    CONSTRAINT [FK_FactFindVersionGoals_FactFindVersions_TenantId_VersionId]
        FOREIGN KEY ([TenantId], [VersionId]) REFERENCES [FactFindVersions] ([TenantId], [Id]),
    CONSTRAINT [FK_FactFindVersionGoals_FactFindGoals_TenantId_GoalId]
        FOREIGN KEY ([TenantId], [GoalId]) REFERENCES [FactFindGoals] ([TenantId], [Id]),
    CONSTRAINT [FK_FactFindVersionGoals_Currencies_Currency] FOREIGN KEY ([Currency]) REFERENCES [Currencies] ([Code]),
    CONSTRAINT [CK_FactFindVersionGoals_Position] CHECK ([Position] >= 0),
    -- R16: an amount and a currency, or neither.
    CONSTRAINT [CK_FactFindVersionGoals_AmountCurrency] CHECK (
        ([Amount] IS NULL AND [Currency] IS NULL) OR ([Amount] IS NOT NULL AND [Currency] IS NOT NULL)),
    CONSTRAINT [CK_FactFindVersionGoals_Amount] CHECK ([Amount] > 0),
    -- R16: 0 Essential, 1 Important, 2 NiceToHave.
    CONSTRAINT [CK_FactFindVersionGoals_Importance] CHECK ([Importance] BETWEEN 0 AND 2)
);

CREATE INDEX [IX_FactFindVersionGoals_GoalId] ON [FactFindVersionGoals] ([GoalId]);
