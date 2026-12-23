-- Goal projections (docs/features/goal-projections.md §6).
-- The projection assumptions of a Tenant, in versions that are never updated or deleted, and the projections of an advice
-- record: what the money that a person counts towards a goal of the fact find may be worth on the goal's day, in today's money.
-- A projection of a record in preparation holds its inputs only and is worked out at each read. The give works it out once
-- more and keeps the figures with the version of the assumptions, whose rows never change (R31).
-- Held by the domain or by Application, since they span rows or need a read: a goal is of the Customer's fact find; an account
-- is the Customer's, Open and in the currency of the projection; a return is for a risk profile of the firm's list when it is
-- written; the kept columns are set exactly on a record that is not in preparation.
-- The writer of the assumptions is a SystemAdmin, who has no Tenant, so the audit columns alone hold who and when.
-- Every FK is RESTRICT. Forward only, no back-fill: a Tenant without a row has the starting assumptions, a constant in the
-- code, as version 1 until something needs the row (R5), and an advice record that exists has no projection (R34).

CREATE TABLE [ProjectionAssumptionVersions] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [Number] int NOT NULL,
    [Basis] nvarchar(500) NULL,
    [InflationPercent] decimal(5, 2) NOT NULL,
    [ContributionGrowthPercent] decimal(5, 2) NOT NULL,
    [SpendingReturnPercent] decimal(5, 2) NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_ProjectionAssumptionVersions] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_ProjectionAssumptionVersions_TenantId_Number] UNIQUE ([TenantId], [Number]),
    CONSTRAINT [UQ_ProjectionAssumptionVersions_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_ProjectionAssumptionVersions_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [CK_ProjectionAssumptionVersions_Number] CHECK ([Number] >= 1),
    -- R6: each a percentage a year.
    CONSTRAINT [CK_ProjectionAssumptionVersions_InflationPercent] CHECK ([InflationPercent] BETWEEN 0 AND 20),
    CONSTRAINT [CK_ProjectionAssumptionVersions_ContributionGrowthPercent] CHECK ([ContributionGrowthPercent] BETWEEN 0 AND 20),
    CONSTRAINT [CK_ProjectionAssumptionVersions_SpendingReturnPercent] CHECK ([SpendingReturnPercent] BETWEEN 0 AND 20)
);

-- R7: the return of a year that the firm assumes for a risk profile, by the name the firm's list had for it.
CREATE TABLE [ProjectionAssumptionReturns] (
    [VersionId] int NOT NULL,
    [Position] int NOT NULL,
    [TenantId] int NOT NULL,
    [ProfileName] nvarchar(50) NOT NULL,
    [ReturnPercent] decimal(5, 2) NOT NULL,
    CONSTRAINT [PK_ProjectionAssumptionReturns] PRIMARY KEY ([VersionId], [Position]),
    CONSTRAINT [UQ_ProjectionAssumptionReturns_VersionId_ProfileName] UNIQUE ([VersionId], [ProfileName]),
    CONSTRAINT [FK_ProjectionAssumptionReturns_ProjectionAssumptionVersions_TenantId_VersionId]
        FOREIGN KEY ([TenantId], [VersionId]) REFERENCES [ProjectionAssumptionVersions] ([TenantId], [Id]),
    CONSTRAINT [CK_ProjectionAssumptionReturns_Position] CHECK ([Position] >= 0),
    CONSTRAINT [CK_ProjectionAssumptionReturns_ReturnPercent] CHECK ([ReturnPercent] BETWEEN 0 AND 20)
);

-- R27: the inputs a person named. R31: from AsOf on, what the give keeps.
CREATE TABLE [AdviceProjections] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [AdviceRecordId] int NOT NULL,
    [Position] int NOT NULL,
    [GoalId] int NOT NULL,
    [CurrencyCode] char(3) NOT NULL,
    [OtherAmount] decimal(19, 4) NULL,
    [ContributionPerYear] decimal(19, 4) NULL,
    [ReturnProfile] nvarchar(50) NOT NULL,
    [SpendingYears] int NULL,
    [AsOf] date NULL,
    [Years] int NULL,
    [AssumptionsVersionId] int NULL,
    [ReturnPercent] decimal(5, 2) NULL,
    [InflationPercent] decimal(5, 2) NULL,
    [ContributionGrowthPercent] decimal(5, 2) NULL,
    [SpendingReturnPercent] decimal(5, 2) NULL,
    [StartingAmount] decimal(19, 4) NULL,
    [StartingComplete] bit NULL,
    [Projected] decimal(28, 4) NULL,
    [Comparison] tinyint NULL,
    [Difference] decimal(28, 4) NULL,
    [Weekly] decimal(28, 4) NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_AdviceProjections] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_AdviceProjections_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [UQ_AdviceProjections_AdviceRecordId_Position] UNIQUE ([AdviceRecordId], [Position]),
    CONSTRAINT [UQ_AdviceProjections_AdviceRecordId_GoalId] UNIQUE ([AdviceRecordId], [GoalId]),
    CONSTRAINT [FK_AdviceProjections_AdviceRecords_TenantId_AdviceRecordId]
        FOREIGN KEY ([TenantId], [AdviceRecordId]) REFERENCES [AdviceRecords] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceProjections_FactFindGoals_TenantId_GoalId]
        FOREIGN KEY ([TenantId], [GoalId]) REFERENCES [FactFindGoals] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceProjections_ProjectionAssumptionVersions_TenantId_AssumptionsVersionId]
        FOREIGN KEY ([TenantId], [AssumptionsVersionId]) REFERENCES [ProjectionAssumptionVersions] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceProjections_Currencies_CurrencyCode] FOREIGN KEY ([CurrencyCode]) REFERENCES [Currencies] ([Code]),
    CONSTRAINT [CK_AdviceProjections_Position] CHECK ([Position] >= 0),
    -- R14, R15.
    CONSTRAINT [CK_AdviceProjections_OtherAmount] CHECK ([OtherAmount] >= 0),
    CONSTRAINT [CK_AdviceProjections_ContributionPerYear] CHECK ([ContributionPerYear] >= 0),
    -- R17.
    CONSTRAINT [CK_AdviceProjections_SpendingYears] CHECK ([SpendingYears] BETWEEN 1 AND 60),
    -- R19.
    CONSTRAINT [CK_AdviceProjections_Years] CHECK ([Years] BETWEEN 1 AND 100),
    -- R29: a projection from below 0 is not worked out.
    CONSTRAINT [CK_AdviceProjections_StartingAmount] CHECK ([StartingAmount] >= 0),
    -- R23: 0 NoAmount, 1 OtherCurrency, 2 Reaches, 3 Short.
    CONSTRAINT [CK_AdviceProjections_Comparison] CHECK ([Comparison] BETWEEN 0 AND 3),
    -- R31: all of it or none.
    CONSTRAINT [CK_AdviceProjections_Kept] CHECK (
        ([AsOf] IS NULL AND [Years] IS NULL AND [AssumptionsVersionId] IS NULL AND [ReturnPercent] IS NULL
            AND [InflationPercent] IS NULL AND [ContributionGrowthPercent] IS NULL AND [SpendingReturnPercent] IS NULL
            AND [StartingAmount] IS NULL AND [StartingComplete] IS NULL AND [Projected] IS NULL AND [Comparison] IS NULL)
        OR ([AsOf] IS NOT NULL AND [Years] IS NOT NULL AND [AssumptionsVersionId] IS NOT NULL AND [ReturnPercent] IS NOT NULL
            AND [InflationPercent] IS NOT NULL AND [ContributionGrowthPercent] IS NOT NULL AND [SpendingReturnPercent] IS NOT NULL
            AND [StartingAmount] IS NOT NULL AND [StartingComplete] IS NOT NULL AND [Projected] IS NOT NULL
            AND [Comparison] IS NOT NULL)),
    -- R23: a difference exactly when the two amounts were compared. A comparison outside the list is the check above.
    CONSTRAINT [CK_AdviceProjections_Difference] CHECK (
        ([Comparison] IN (2, 3) AND [Difference] IS NOT NULL)
        OR (([Comparison] IS NULL OR [Comparison] NOT IN (2, 3)) AND [Difference] IS NULL)),
    -- R22: a weekly amount exactly when a kept projection has years of spending.
    CONSTRAINT [CK_AdviceProjections_Weekly] CHECK (
        ([AsOf] IS NOT NULL AND [SpendingYears] IS NOT NULL AND [Weekly] IS NOT NULL)
        OR (([AsOf] IS NULL OR [SpendingYears] IS NULL) AND [Weekly] IS NULL))
);

CREATE INDEX [IX_AdviceProjections_GoalId] ON [AdviceProjections] ([GoalId]);
CREATE INDEX [IX_AdviceProjections_AssumptionsVersionId] ON [AdviceProjections] ([AssumptionsVersionId]);
CREATE INDEX [IX_AdviceProjections_CurrencyCode] ON [AdviceProjections] ([CurrencyCode]);

-- R13: an account that a projection counts. AdviceRecordId repeats that of the projection, so that the key below holds that a
-- record counts an account once (R27). The value may be below 0: an External account can be.
CREATE TABLE [AdviceProjectionAccounts] (
    [ProjectionId] int NOT NULL,
    [AccountId] int NOT NULL,
    [TenantId] int NOT NULL,
    [AdviceRecordId] int NOT NULL,
    [Value] decimal(19, 4) NULL,
    [Complete] bit NULL,
    CONSTRAINT [PK_AdviceProjectionAccounts] PRIMARY KEY ([ProjectionId], [AccountId]),
    CONSTRAINT [UQ_AdviceProjectionAccounts_AdviceRecordId_AccountId] UNIQUE ([AdviceRecordId], [AccountId]),
    CONSTRAINT [FK_AdviceProjectionAccounts_AdviceProjections_TenantId_ProjectionId]
        FOREIGN KEY ([TenantId], [ProjectionId]) REFERENCES [AdviceProjections] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceProjectionAccounts_Accounts_TenantId_AccountId]
        FOREIGN KEY ([TenantId], [AccountId]) REFERENCES [Accounts] ([TenantId], [Id]),
    CONSTRAINT [CK_AdviceProjectionAccounts_Kept] CHECK (
        ([Value] IS NULL AND [Complete] IS NULL) OR ([Value] IS NOT NULL AND [Complete] IS NOT NULL))
);

CREATE INDEX [IX_AdviceProjectionAccounts_AccountId] ON [AdviceProjectionAccounts] ([AccountId]);
