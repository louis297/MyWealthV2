-- Advisory fee accrual (docs/features/advisory-fee-accrual.md §6.1).
-- An advisory fee schedule is a Tenant row per Account currency, effective from a date, with marginal bands of annual
-- rates (R2–R7). An advisory fee accrual is the fee one Custodial account earned on one UTC day, from the total of its
-- stored valuation of that day; it is stored once and never changed (R13–R16). An advisory fee run is one stored
-- execution of that work for one Tenant and one through date (R21).
-- Forward only, no back-fill: no schedule exists and AdvisoryFeeAccruedThrough starts null everywhere.
-- The applicator runs this script without a surrounding transaction.

CREATE TABLE [AdvisoryFeeSchedules] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [Currency] char(3) NOT NULL,
    [EffectiveFrom] date NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_AdvisoryFeeSchedules] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_AdvisoryFeeSchedules_PublicId] UNIQUE ([PublicId]),
    -- R3: at most one row per Tenant, currency and first day.
    CONSTRAINT [UQ_AdvisoryFeeSchedules_TenantId_Currency_EffectiveFrom] UNIQUE ([TenantId], [Currency], [EffectiveFrom]),
    CONSTRAINT [UQ_AdvisoryFeeSchedules_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_AdvisoryFeeSchedules_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_AdvisoryFeeSchedules_Currencies_Currency] FOREIGN KEY ([Currency]) REFERENCES [Currencies] ([Code])
);

CREATE TABLE [AdvisoryFeeBands] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [AdvisoryFeeScheduleId] int NOT NULL,
    [FromAmount] decimal(18, 4) NOT NULL,
    [RatePercent] decimal(7, 4) NOT NULL,
    CONSTRAINT [PK_AdvisoryFeeBands] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_AdvisoryFeeBands_AdvisoryFeeScheduleId_FromAmount] UNIQUE ([AdvisoryFeeScheduleId], [FromAmount]),
    CONSTRAINT [FK_AdvisoryFeeBands_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_AdvisoryFeeBands_AdvisoryFeeSchedules_TenantId_AdvisoryFeeScheduleId]
        FOREIGN KEY ([TenantId], [AdvisoryFeeScheduleId]) REFERENCES [AdvisoryFeeSchedules] ([TenantId], [Id]),
    CONSTRAINT [CK_AdvisoryFeeBands_FromAmount] CHECK ([FromAmount] >= 0),
    CONSTRAINT [CK_AdvisoryFeeBands_RatePercent] CHECK ([RatePercent] >= 0 AND [RatePercent] <= 100)
);

-- R17: the last UTC day the advisory fee was accrued through; null before the first time. Only on a Custodial account
-- and never after ValuedThrough.
ALTER TABLE [Accounts] ADD [AdvisoryFeeAccruedThrough] date NULL;

-- The script is one batch, so the statement that names the new column runs through EXEC.
EXEC(N'
ALTER TABLE [Accounts] ADD CONSTRAINT [CK_Accounts_AdvisoryFeeAccruedThrough] CHECK ([AdvisoryFeeAccruedThrough] IS NULL
    OR ([CustodyMode] = 1 AND [ValuedThrough] IS NOT NULL AND [AdvisoryFeeAccruedThrough] <= [ValuedThrough]));
');

CREATE TABLE [AdvisoryFeeRuns] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [ThroughDate] date NOT NULL,
    [Trigger] int NOT NULL,
    [RanByUserId] int NULL,
    [StartedAt] datetimeoffset NOT NULL,
    [CompletedAt] datetimeoffset NULL,
    [AccountsProcessed] int NOT NULL,
    [AccountsFailed] int NOT NULL,
    [DaysAccrued] int NOT NULL,
    [DaysIncomplete] int NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_AdvisoryFeeRuns] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_AdvisoryFeeRuns_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_AdvisoryFeeRuns_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_AdvisoryFeeRuns_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    -- A SystemAdmin has no tenant, so the person is not a tenant composite key.
    CONSTRAINT [FK_AdvisoryFeeRuns_Users_RanByUserId] FOREIGN KEY ([RanByUserId]) REFERENCES [Users] ([Id]),
    CONSTRAINT [CK_AdvisoryFeeRuns_Trigger] CHECK ([Trigger] BETWEEN 0 AND 1),
    -- R21: no person for the daily job, a person for a manual run.
    CONSTRAINT [CK_AdvisoryFeeRuns_RanBy] CHECK (([Trigger] = 0 AND [RanByUserId] IS NULL) OR ([Trigger] <> 0 AND [RanByUserId] IS NOT NULL)),
    CONSTRAINT [CK_AdvisoryFeeRuns_Counts] CHECK ([AccountsProcessed] >= 0 AND [AccountsFailed] >= 0 AND [DaysAccrued] >= 0
        AND [DaysIncomplete] >= 0 AND [DaysIncomplete] <= [DaysAccrued])
);

CREATE INDEX [IX_AdvisoryFeeRuns_TenantId_StartedAt] ON [AdvisoryFeeRuns] ([TenantId], [StartedAt] DESC);

-- R16: one row per Custodial account and day, with the stored valuation, the schedule and the run it used.
CREATE TABLE [AdvisoryFeeAccruals] (
    [Id] bigint NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [AccountId] int NOT NULL,
    [AccrualDate] date NOT NULL,
    [StoredValuationId] bigint NOT NULL,
    [Value] decimal(18, 4) NOT NULL,
    [Complete] bit NOT NULL,
    [AdvisoryFeeScheduleId] int NOT NULL,
    [EffectiveRatePercent] decimal(7, 4) NOT NULL,
    [Amount] decimal(18, 8) NOT NULL,
    [AdvisoryFeeRunId] int NOT NULL,
    [AccruedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_AdvisoryFeeAccruals] PRIMARY KEY ([Id]),
    -- R17: each account and day is accrued once.
    CONSTRAINT [UQ_AdvisoryFeeAccruals_AccountId_AccrualDate] UNIQUE ([AccountId], [AccrualDate]),
    CONSTRAINT [FK_AdvisoryFeeAccruals_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_AdvisoryFeeAccruals_Accounts_TenantId_AccountId]
        FOREIGN KEY ([TenantId], [AccountId]) REFERENCES [Accounts] ([TenantId], [Id]),
    CONSTRAINT [FK_AdvisoryFeeAccruals_StoredValuations_TenantId_StoredValuationId]
        FOREIGN KEY ([TenantId], [StoredValuationId]) REFERENCES [StoredValuations] ([TenantId], [Id]),
    CONSTRAINT [FK_AdvisoryFeeAccruals_AdvisoryFeeSchedules_TenantId_AdvisoryFeeScheduleId]
        FOREIGN KEY ([TenantId], [AdvisoryFeeScheduleId]) REFERENCES [AdvisoryFeeSchedules] ([TenantId], [Id]),
    CONSTRAINT [FK_AdvisoryFeeAccruals_AdvisoryFeeRuns_TenantId_AdvisoryFeeRunId]
        FOREIGN KEY ([TenantId], [AdvisoryFeeRunId]) REFERENCES [AdvisoryFeeRuns] ([TenantId], [Id]),
    -- R14: a day that accrues 0 stores no row.
    CONSTRAINT [CK_AdvisoryFeeAccruals_Value] CHECK ([Value] > 0),
    CONSTRAINT [CK_AdvisoryFeeAccruals_Amount] CHECK ([Amount] > 0),
    CONSTRAINT [CK_AdvisoryFeeAccruals_EffectiveRatePercent] CHECK ([EffectiveRatePercent] >= 0 AND [EffectiveRatePercent] <= 100)
);

-- R28: the totals of a run are summed from the rows it stored.
CREATE INDEX [IX_AdvisoryFeeAccruals_AdvisoryFeeRunId] ON [AdvisoryFeeAccruals] ([AdvisoryFeeRunId]);
