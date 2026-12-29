-- The limits of a managed fund (docs/features/fund-limits.md §6).
-- A range on a row of the target investment mix, one stored check per fund and day with a line per limit, the limit breaches with what the
-- firm said of each, and the last day on which a fund is a multi-rate PIE. One catalog row. It grants no report. Forward only, no
-- back-fill: the first valuation run after it stores the checks of the past days. No table holds a quarter end of a PIE or a count of days.

-- R5: both ends of a range or neither, around the percentage. Only a row with a range may have a percentage of 0.
ALTER TABLE [FundTargetInvestmentMixRows] ADD [MinPercent] tinyint NULL, [MaxPercent] tinyint NULL;
ALTER TABLE [FundTargetInvestmentMixRows] DROP CONSTRAINT [CK_FundTargetInvestmentMixRows_PercentValue];
EXEC(N'
ALTER TABLE [FundTargetInvestmentMixRows] ADD CONSTRAINT [CK_FundTargetInvestmentMixRows_PercentValue]
    CHECK ([PercentValue] <= 100 AND ([PercentValue] >= 1 OR [MinPercent] IS NOT NULL));
ALTER TABLE [FundTargetInvestmentMixRows] ADD CONSTRAINT [CK_FundTargetInvestmentMixRows_Range] CHECK (
    ([MinPercent] IS NULL AND [MaxPercent] IS NULL)
    OR ([MinPercent] IS NOT NULL AND [MaxPercent] IS NOT NULL AND [MaxPercent] <= 100
        AND [MinPercent] <= [PercentValue] AND [PercentValue] <= [MaxPercent]));
');

-- R24: the last PIE day, and who stated it.
ALTER TABLE [FundTaxSettings] ADD
    [MultiRatePieTo] date NULL,
    [LastDayStatedByUserId] int NULL,
    [LastDayStatedByName] nvarchar(200) NULL,
    [LastDayStatedAt] datetimeoffset NULL;
EXEC(N'
ALTER TABLE [FundTaxSettings] ADD CONSTRAINT [FK_FundTaxSettings_Users_TenantId_LastDayStatedByUserId]
    FOREIGN KEY ([TenantId], [LastDayStatedByUserId]) REFERENCES [Users] ([TenantId], [Id]);
ALTER TABLE [FundTaxSettings] ADD CONSTRAINT [CK_FundTaxSettings_MultiRatePieTo] CHECK ([MultiRatePieTo] >= [MultiRatePieFrom]);
ALTER TABLE [FundTaxSettings] ADD CONSTRAINT [CK_FundTaxSettings_LastDayStated] CHECK (
    ([MultiRatePieTo] IS NULL AND [LastDayStatedByUserId] IS NULL AND [LastDayStatedByName] IS NULL AND [LastDayStatedAt] IS NULL)
    OR ([MultiRatePieTo] IS NOT NULL AND [LastDayStatedByUserId] IS NOT NULL AND [LastDayStatedByName] IS NOT NULL
        AND [LastDayStatedAt] IS NOT NULL));
CREATE INDEX [IX_FundTaxSettings_LastDayStatedByUserId] ON [FundTaxSettings] ([LastDayStatedByUserId]);
');

-- R8: the last day a check is stored for.
ALTER TABLE [ManagedFunds] ADD [LimitsCheckedThrough] date NULL;

-- R13: the checks a run stored, and the breaches they opened and ended.
ALTER TABLE [ValuationRuns] ADD
    [FundLimitChecks] int NOT NULL CONSTRAINT [DF_ValuationRuns_FundLimitChecks] DEFAULT 0,
    [FundLimitBreachesOpened] int NOT NULL CONSTRAINT [DF_ValuationRuns_FundLimitBreachesOpened] DEFAULT 0,
    [FundLimitBreachesEnded] int NOT NULL CONSTRAINT [DF_ValuationRuns_FundLimitBreachesEnded] DEFAULT 0;
EXEC(N'
ALTER TABLE [ValuationRuns] ADD CONSTRAINT [CK_ValuationRuns_FundLimitCounts]
    CHECK ([FundLimitChecks] >= 0 AND [FundLimitBreachesOpened] >= 0 AND [FundLimitBreachesEnded] >= 0);
');

-- R8, R12: one row per fund and day, never updated.
CREATE TABLE [FundLimitChecks] (
    [Id] bigint NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [ManagedFundId] int NOT NULL,
    [CheckDate] date NOT NULL,
    [UnitsOnIssue] decimal(28, 8) NOT NULL,
    [InvestorCount] int NOT NULL,
    [LargestInvestorPercent] decimal(9, 4) NULL,
    [InvestorsAtFivePercent] int NOT NULL,
    [MixTotal] decimal(18, 4) NULL,
    [UnknownPercent] decimal(9, 2) NULL,
    [FundTargetInvestmentMixId] int NULL,
    [Complete] bit NOT NULL,
    [ValuationRunId] int NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_FundLimitChecks] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FundLimitChecks_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [UQ_FundLimitChecks_ManagedFundId_CheckDate] UNIQUE ([ManagedFundId], [CheckDate]),
    CONSTRAINT [FK_FundLimitChecks_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FundLimitChecks_ManagedFunds_TenantId_ManagedFundId]
        FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]),
    CONSTRAINT [FK_FundLimitChecks_FundTargetInvestmentMixes_TenantId_FundTargetInvestmentMixId]
        FOREIGN KEY ([TenantId], [FundTargetInvestmentMixId]) REFERENCES [FundTargetInvestmentMixes] ([TenantId], [Id]),
    CONSTRAINT [FK_FundLimitChecks_ValuationRuns_TenantId_ValuationRunId]
        FOREIGN KEY ([TenantId], [ValuationRunId]) REFERENCES [ValuationRuns] ([TenantId], [Id]),
    CONSTRAINT [CK_FundLimitChecks_Counts]
        CHECK ([UnitsOnIssue] >= 0 AND [InvestorCount] >= 0 AND [InvestorsAtFivePercent] BETWEEN 0 AND [InvestorCount]),
    -- A share of a mix that was not worked out does not exist.
    CONSTRAINT [CK_FundLimitChecks_Mix] CHECK ([UnknownPercent] IS NULL OR [MixTotal] IS NOT NULL)
);

CREATE INDEX [IX_FundLimitChecks_FundTargetInvestmentMixId] ON [FundLimitChecks] ([FundTargetInvestmentMixId]);
CREATE INDEX [IX_FundLimitChecks_ValuationRunId] ON [FundLimitChecks] ([ValuationRunId]);

-- R15 to R17: never deleted. A measured breach is opened, continued and ended by a check, a recorded one by a person.
CREATE TABLE [FundLimitBreaches] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [ManagedFundId] int NOT NULL,
    [Source] tinyint NOT NULL,
    [LimitGroup] tinyint NOT NULL,
    [Kind] tinyint NULL,
    [Category] tinyint NULL,
    [Title] nvarchar(200) NULL,
    [Description] nvarchar(2000) NULL,
    [Status] tinyint NOT NULL,
    [EndReason] tinyint NULL,
    [FirstDay] date NOT NULL,
    [LastDay] date NULL,
    [MinValue] int NULL,
    [MaxValue] int NULL,
    [FirstMeasured] decimal(9, 4) NULL,
    [LastMeasured] decimal(9, 4) NULL,
    [PeakMeasured] decimal(9, 4) NULL,
    -- How far the peak was from the range of its day, which need not be the range of the first day.
    [PeakDistance] decimal(9, 4) NULL,
    [NetAssetValueOnFirstDay] decimal(18, 4) NULL,
    [FoundAt] datetimeoffset NOT NULL,
    [RecordedByUserId] int NULL,
    [RecordedByName] nvarchar(200) NULL,
    [WithdrawnReason] nvarchar(500) NULL,
    [WithdrawnByUserId] int NULL,
    [WithdrawnByName] nvarchar(200) NULL,
    [WithdrawnAt] datetimeoffset NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_FundLimitBreaches] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FundLimitBreaches_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_FundLimitBreaches_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_FundLimitBreaches_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FundLimitBreaches_ManagedFunds_TenantId_ManagedFundId]
        FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]),
    CONSTRAINT [FK_FundLimitBreaches_Users_TenantId_RecordedByUserId]
        FOREIGN KEY ([TenantId], [RecordedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_FundLimitBreaches_Users_TenantId_WithdrawnByUserId]
        FOREIGN KEY ([TenantId], [WithdrawnByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [CK_FundLimitBreaches_LimitGroup] CHECK ([LimitGroup] BETWEEN 0 AND 1),
    CONSTRAINT [CK_FundLimitBreaches_Kind] CHECK ([Kind] BETWEEN 0 AND 2),
    -- MixRange has one of the nine categories; the investor requirements and a recorded breach have none.
    CONSTRAINT [CK_FundLimitBreaches_Category] CHECK (
        ([Category] IS NULL AND ([Kind] IS NULL OR [Kind] <> 0))
        OR ([Category] IS NOT NULL AND [Category] BETWEEN 1 AND 9 AND [Kind] IS NOT NULL AND [Kind] = 0)),
    CONSTRAINT [CK_FundLimitBreaches_Status] CHECK ([Status] BETWEEN 0 AND 2),
    CONSTRAINT [CK_FundLimitBreaches_Source] CHECK (
        ([Source] = 0 AND [Kind] IS NOT NULL AND [LastDay] IS NOT NULL AND [FirstMeasured] IS NOT NULL AND [LastMeasured] IS NOT NULL
            AND [PeakMeasured] IS NOT NULL AND [PeakDistance] IS NOT NULL AND [Title] IS NULL AND [Description] IS NULL AND [RecordedByUserId] IS NULL AND [RecordedByName] IS NULL)
        OR ([Source] = 1 AND [Kind] IS NULL AND [MinValue] IS NULL AND [MaxValue] IS NULL AND [FirstMeasured] IS NULL AND [LastMeasured] IS NULL
            AND [PeakMeasured] IS NULL AND [PeakDistance] IS NULL AND [Title] IS NOT NULL AND [Description] IS NOT NULL AND [RecordedByUserId] IS NOT NULL
            AND [RecordedByName] IS NOT NULL)),
    CONSTRAINT [CK_FundLimitBreaches_PeakDistance] CHECK ([PeakDistance] >= 0),
    CONSTRAINT [CK_FundLimitBreaches_LastDay] CHECK (
        ([LastDay] IS NULL AND [Status] <> 1) OR ([LastDay] IS NOT NULL AND [LastDay] >= [FirstDay])),
    -- BackInside and LimitRemoved by a check, ByPerson by a person.
    CONSTRAINT [CK_FundLimitBreaches_EndReason] CHECK (
        ([Status] <> 1 AND [EndReason] IS NULL)
        OR ([Status] = 1 AND [EndReason] IS NOT NULL AND (([Source] = 0 AND [EndReason] IN (0, 1)) OR ([Source] = 1 AND [EndReason] = 2)))),
    CONSTRAINT [CK_FundLimitBreaches_Withdrawn] CHECK (
        ([Status] <> 2 AND [WithdrawnReason] IS NULL AND [WithdrawnByUserId] IS NULL AND [WithdrawnByName] IS NULL AND [WithdrawnAt] IS NULL)
        OR ([Status] = 2 AND [Source] = 1 AND [WithdrawnReason] IS NOT NULL AND [WithdrawnByUserId] IS NOT NULL AND [WithdrawnByName] IS NOT NULL
            AND [WithdrawnAt] IS NOT NULL))
);

-- R15: one open measured breach per limit. NULL counts as one value here, so the investor requirements are held too.
CREATE UNIQUE INDEX [UX_FundLimitBreaches_ManagedFundId_Kind_Category_Open]
    ON [FundLimitBreaches] ([ManagedFundId], [Kind], [Category]) WHERE [Source] = 0 AND [Status] = 0;
CREATE INDEX [IX_FundLimitBreaches_ManagedFundId_Status_FirstDay] ON [FundLimitBreaches] ([ManagedFundId], [Status], [FirstDay]);
CREATE INDEX [IX_FundLimitBreaches_RecordedByUserId] ON [FundLimitBreaches] ([RecordedByUserId]);
CREATE INDEX [IX_FundLimitBreaches_WithdrawnByUserId] ON [FundLimitBreaches] ([WithdrawnByUserId]);

-- R10, R11: a line per limit of a check, never updated.
CREATE TABLE [FundLimitCheckLines] (
    [Id] bigint NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [FundLimitCheckId] bigint NOT NULL,
    [Kind] tinyint NOT NULL,
    [Category] tinyint NULL,
    [Measured] decimal(9, 4) NULL,
    [MinValue] int NULL,
    [MaxValue] int NULL,
    [Status] tinyint NOT NULL,
    [Reason] tinyint NULL,
    [FundLimitBreachId] int NULL,
    CONSTRAINT [PK_FundLimitCheckLines] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FundLimitCheckLines_FundLimitCheckId_Kind_Category] UNIQUE ([FundLimitCheckId], [Kind], [Category]),
    CONSTRAINT [FK_FundLimitCheckLines_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FundLimitCheckLines_FundLimitChecks_TenantId_FundLimitCheckId]
        FOREIGN KEY ([TenantId], [FundLimitCheckId]) REFERENCES [FundLimitChecks] ([TenantId], [Id]),
    CONSTRAINT [FK_FundLimitCheckLines_FundLimitBreaches_TenantId_FundLimitBreachId]
        FOREIGN KEY ([TenantId], [FundLimitBreachId]) REFERENCES [FundLimitBreaches] ([TenantId], [Id]),
    CONSTRAINT [CK_FundLimitCheckLines_Kind] CHECK ([Kind] BETWEEN 0 AND 2),
    CONSTRAINT [CK_FundLimitCheckLines_Category] CHECK (
        ([Kind] = 0 AND [Category] IS NOT NULL AND [Category] BETWEEN 1 AND 9) OR ([Kind] <> 0 AND [Category] IS NULL)),
    CONSTRAINT [CK_FundLimitCheckLines_Status] CHECK ([Status] BETWEEN 0 AND 2),
    -- NotChecked has a reason and no measure.
    CONSTRAINT [CK_FundLimitCheckLines_Measured] CHECK (
        ([Status] <> 2 AND [Measured] IS NOT NULL AND [Reason] IS NULL)
        OR ([Status] = 2 AND [Measured] IS NULL AND [Reason] IS NOT NULL AND [Reason] BETWEEN 0 AND 2)),
    CONSTRAINT [CK_FundLimitCheckLines_Breach] CHECK ([FundLimitBreachId] IS NULL OR [Status] = 1)
);

CREATE INDEX [IX_FundLimitCheckLines_FundLimitBreachId] ON [FundLimitCheckLines] ([FundLimitBreachId]) WHERE [FundLimitBreachId] IS NOT NULL;

-- R18: never updated; the latest of a breach is its current one. The Domain holds that an outcome is one of the breach's group.
CREATE TABLE [FundLimitBreachAssessments] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [FundLimitBreachId] int NOT NULL,
    [Outcome] tinyint NOT NULL,
    [AwareOn] date NOT NULL,
    [Cause] nvarchar(2000) NOT NULL,
    [Reason] nvarchar(2000) NOT NULL,
    [CorrectionSteps] nvarchar(2000) NULL,
    [PreventionSteps] nvarchar(2000) NULL,
    [Timeframe] nvarchar(500) NULL,
    [ReportedOn] date NULL,
    [AssessedByUserId] int NOT NULL,
    [AssessedByName] nvarchar(200) NOT NULL,
    [AssessedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_FundLimitBreachAssessments] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FundLimitBreachAssessments_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [FK_FundLimitBreachAssessments_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FundLimitBreachAssessments_FundLimitBreaches_TenantId_FundLimitBreachId]
        FOREIGN KEY ([TenantId], [FundLimitBreachId]) REFERENCES [FundLimitBreaches] ([TenantId], [Id]),
    CONSTRAINT [FK_FundLimitBreachAssessments_Users_TenantId_AssessedByUserId]
        FOREIGN KEY ([TenantId], [AssessedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [CK_FundLimitBreachAssessments_Outcome] CHECK ([Outcome] BETWEEN 0 AND 3),
    CONSTRAINT [CK_FundLimitBreachAssessments_ReportedOn] CHECK ([ReportedOn] >= [AwareOn])
);

CREATE INDEX [IX_FundLimitBreachAssessments_FundLimitBreachId_Id] ON [FundLimitBreachAssessments] ([FundLimitBreachId], [Id]);
CREATE INDEX [IX_FundLimitBreachAssessments_AssessedByUserId] ON [FundLimitBreachAssessments] ([AssessedByUserId]);

-- R26: by request only.
IF NOT EXISTS (SELECT 1 FROM [Reports] WHERE [Code] = N'limit-breach-report')
    INSERT INTO [Reports] ([PublicId], [Code], [Name], [Function], [Scope], [AllowedTriggers], [IsActive]) VALUES
        ('8b8fc6ad-83fc-4dd0-a8b5-09843d9045db', N'limit-breach-report', N'Limit Breach Report',
         N'One managed fund of the firm for a quarter: the breaches of a limit of its investment policy, and what the firm said of each.', N'Tenant', N'["manual"]', 1);
