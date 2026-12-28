-- The fund update (docs/features/fund-update.md §6).
-- The return of a managed fund and the figures of a quarter are worked out on the read from the rows of scripts 0105 to 0111: no table
-- holds one. This script adds what the platform cannot know and what a person decides: the texts of a fund update with the key
-- personnel, the target investment mix of a fund as dated rows, and which execution of the report is the fund update of a quarter.
-- One catalog row. It grants no report. Forward only, no back-fill.

-- R4, R5: at most one record per fund, written in place. A PDF keeps what it printed.
CREATE TABLE [FundUpdateSettings] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [ManagedFundId] int NOT NULL,
    [SchemeName] nvarchar(200) NULL,
    [Description] nvarchar(1000) NULL,
    [RiskProfileUrl] nvarchar(300) NULL,
    [OfferRegisterUrl] nvarchar(300) NULL,
    [CurrencyHedging] nvarchar(500) NULL,
    [Notes] nvarchar(2000) NULL,
    [StatedRiskCategory] tinyint NULL,
    [StatedRiskBasis] nvarchar(1000) NULL,
    [PreparedUnderActStated] bit NOT NULL,
    [UpdatedByUserId] int NOT NULL,
    [UpdatedByName] nvarchar(200) NOT NULL,
    [UpdatedAt] datetimeoffset NOT NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_FundUpdateSettings] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FundUpdateSettings_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [UQ_FundUpdateSettings_ManagedFundId] UNIQUE ([ManagedFundId]),
    CONSTRAINT [FK_FundUpdateSettings_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FundUpdateSettings_ManagedFunds_TenantId_ManagedFundId]
        FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]),
    CONSTRAINT [FK_FundUpdateSettings_Users_TenantId_UpdatedByUserId]
        FOREIGN KEY ([TenantId], [UpdatedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [CK_FundUpdateSettings_StatedRiskCategory] CHECK ([StatedRiskCategory] BETWEEN 1 AND 7),
    CONSTRAINT [CK_FundUpdateSettings_StatedRisk] CHECK (
        ([StatedRiskCategory] IS NULL AND [StatedRiskBasis] IS NULL)
        OR ([StatedRiskCategory] IS NOT NULL AND [StatedRiskBasis] IS NOT NULL))
);

CREATE INDEX [IX_FundUpdateSettings_UpdatedByUserId] ON [FundUpdateSettings] ([UpdatedByUserId]);

-- R6: the people of the settings, in the order they were sent.
CREATE TABLE [FundKeyPersonnel] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [FundUpdateSettingsId] int NOT NULL,
    [Position] int NOT NULL,
    [Name] nvarchar(200) NOT NULL,
    [Title] nvarchar(200) NOT NULL,
    [PositionSince] date NOT NULL,
    [OtherTitle] nvarchar(200) NULL,
    [OtherOrganisation] nvarchar(200) NULL,
    [OtherMonths] int NULL,
    [OtherIsCurrent] bit NULL,
    CONSTRAINT [PK_FundKeyPersonnel] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FundKeyPersonnel_FundUpdateSettingsId_Position] UNIQUE ([FundUpdateSettingsId], [Position]),
    CONSTRAINT [FK_FundKeyPersonnel_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FundKeyPersonnel_FundUpdateSettings_TenantId_FundUpdateSettingsId]
        FOREIGN KEY ([TenantId], [FundUpdateSettingsId]) REFERENCES [FundUpdateSettings] ([TenantId], [Id]),
    CONSTRAINT [CK_FundKeyPersonnel_Position] CHECK ([Position] BETWEEN 1 AND 5),
    -- A previous position, or another one held now.
    CONSTRAINT [CK_FundKeyPersonnel_Other] CHECK (
        ([OtherTitle] IS NULL AND [OtherOrganisation] IS NULL AND [OtherMonths] IS NULL AND [OtherIsCurrent] IS NULL)
        OR ([OtherTitle] IS NOT NULL AND [OtherOrganisation] IS NOT NULL AND [OtherMonths] IS NOT NULL AND [OtherIsCurrent] IS NOT NULL)),
    CONSTRAINT [CK_FundKeyPersonnel_OtherMonths] CHECK ([OtherMonths] BETWEEN 0 AND 1200)
);

CREATE INDEX [IX_FundKeyPersonnel_TenantId_FundUpdateSettingsId] ON [FundKeyPersonnel] ([TenantId], [FundUpdateSettingsId]);

-- R7, R8: dated rows. The first row of a fund has no first day; a row in effect never changes.
CREATE TABLE [FundTargetInvestmentMixes] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [ManagedFundId] int NOT NULL,
    [EffectiveFrom] date NULL,
    [CreatedByUserId] int NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_FundTargetInvestmentMixes] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FundTargetInvestmentMixes_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_FundTargetInvestmentMixes_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_FundTargetInvestmentMixes_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FundTargetInvestmentMixes_ManagedFunds_TenantId_ManagedFundId]
        FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]),
    CONSTRAINT [FK_FundTargetInvestmentMixes_Users_TenantId_CreatedByUserId]
        FOREIGN KEY ([TenantId], [CreatedByUserId]) REFERENCES [Users] ([TenantId], [Id])
);

CREATE UNIQUE INDEX [UX_FundTargetInvestmentMixes_ManagedFundId_EffectiveFrom]
    ON [FundTargetInvestmentMixes] ([ManagedFundId], [EffectiveFrom]) WHERE [EffectiveFrom] IS NOT NULL;
CREATE UNIQUE INDEX [UX_FundTargetInvestmentMixes_ManagedFundId_First]
    ON [FundTargetInvestmentMixes] ([ManagedFundId]) WHERE [EffectiveFrom] IS NULL;
CREATE INDEX [IX_FundTargetInvestmentMixes_CreatedByUserId] ON [FundTargetInvestmentMixes] ([CreatedByUserId]);

-- R7: the Domain holds that the percentages of a mix add up to 100, as for the asset categories of an Instrument (script 0096).
CREATE TABLE [FundTargetInvestmentMixRows] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [FundTargetInvestmentMixId] int NOT NULL,
    [Category] tinyint NOT NULL,
    [PercentValue] tinyint NOT NULL,
    CONSTRAINT [PK_FundTargetInvestmentMixRows] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FundTargetInvestmentMixRows_FundTargetInvestmentMixId_Category] UNIQUE ([FundTargetInvestmentMixId], [Category]),
    CONSTRAINT [FK_FundTargetInvestmentMixRows_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FundTargetInvestmentMixRows_FundTargetInvestmentMixes_TenantId_FundTargetInvestmentMixId]
        FOREIGN KEY ([TenantId], [FundTargetInvestmentMixId]) REFERENCES [FundTargetInvestmentMixes] ([TenantId], [Id]),
    -- CashAndCashEquivalents to Other; what is not categorised is no category of a target.
    CONSTRAINT [CK_FundTargetInvestmentMixRows_Category] CHECK ([Category] BETWEEN 1 AND 9),
    CONSTRAINT [CK_FundTargetInvestmentMixRows_PercentValue] CHECK ([PercentValue] BETWEEN 1 AND 100)
);

CREATE INDEX [IX_FundTargetInvestmentMixRows_TenantId_FundTargetInvestmentMixId]
    ON [FundTargetInvestmentMixRows] ([TenantId], [FundTargetInvestmentMixId]);

-- R40, R41: never deleted. One that is neither replaced nor withdrawn is the fund update of its quarter.
CREATE TABLE [FundUpdateReleases] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [ManagedFundId] int NOT NULL,
    [QuarterEnd] date NOT NULL,
    [ReportExecutionId] int NOT NULL,
    [ReleasedByUserId] int NOT NULL,
    [ReleasedByName] nvarchar(200) NOT NULL,
    [ReleasedAt] datetimeoffset NOT NULL,
    [ReplacedAt] datetimeoffset NULL,
    [WithdrawnReason] nvarchar(500) NULL,
    [WithdrawnByUserId] int NULL,
    [WithdrawnByName] nvarchar(200) NULL,
    [WithdrawnAt] datetimeoffset NULL,
    CONSTRAINT [PK_FundUpdateReleases] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FundUpdateReleases_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_FundUpdateReleases_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_FundUpdateReleases_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FundUpdateReleases_ManagedFunds_TenantId_ManagedFundId]
        FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]),
    CONSTRAINT [FK_FundUpdateReleases_ReportExecutions_TenantId_ReportExecutionId]
        FOREIGN KEY ([TenantId], [ReportExecutionId]) REFERENCES [ReportExecutions] ([TenantId], [Id]),
    CONSTRAINT [FK_FundUpdateReleases_Users_TenantId_ReleasedByUserId]
        FOREIGN KEY ([TenantId], [ReleasedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_FundUpdateReleases_Users_TenantId_WithdrawnByUserId]
        FOREIGN KEY ([TenantId], [WithdrawnByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [CK_FundUpdateReleases_QuarterEnd] CHECK (
        (MONTH([QuarterEnd]) IN (3, 12) AND DAY([QuarterEnd]) = 31) OR (MONTH([QuarterEnd]) IN (6, 9) AND DAY([QuarterEnd]) = 30)),
    CONSTRAINT [CK_FundUpdateReleases_Withdrawn] CHECK (
        ([WithdrawnReason] IS NULL AND [WithdrawnByUserId] IS NULL AND [WithdrawnByName] IS NULL AND [WithdrawnAt] IS NULL)
        OR ([WithdrawnReason] IS NOT NULL AND [WithdrawnByUserId] IS NOT NULL AND [WithdrawnByName] IS NOT NULL AND [WithdrawnAt] IS NOT NULL)),
    CONSTRAINT [CK_FundUpdateReleases_OneEnd] CHECK ([ReplacedAt] IS NULL OR [WithdrawnAt] IS NULL)
);

CREATE UNIQUE INDEX [UX_FundUpdateReleases_ManagedFundId_QuarterEnd_Current]
    ON [FundUpdateReleases] ([ManagedFundId], [QuarterEnd]) WHERE [ReplacedAt] IS NULL AND [WithdrawnAt] IS NULL;
CREATE INDEX [IX_FundUpdateReleases_ReportExecutionId] ON [FundUpdateReleases] ([ReportExecutionId]);
CREATE INDEX [IX_FundUpdateReleases_ReleasedByUserId] ON [FundUpdateReleases] ([ReleasedByUserId]);
CREATE INDEX [IX_FundUpdateReleases_WithdrawnByUserId] ON [FundUpdateReleases] ([WithdrawnByUserId]);

-- R31: by request only.
IF NOT EXISTS (SELECT 1 FROM [Reports] WHERE [Code] = N'fund-update')
    INSERT INTO [Reports] ([PublicId], [Code], [Name], [Function], [Scope], [AllowedTriggers], [IsActive]) VALUES
        ('88c655a2-9dd1-4655-9a86-0b0bd8e8470c', N'fund-update', N'Fund Update',
         N'One managed fund of the firm at the end of a quarter: its value, its returns before and after tax, its fund charges, what it invests in and its risk indicator.', N'Tenant', N'["manual"]', 1);
