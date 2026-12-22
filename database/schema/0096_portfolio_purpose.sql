-- What a portfolio is for (docs/features/portfolio-purpose.md §6).
-- The asset categories of an Instrument with one note, and the purpose of a portfolio: a description, an objective, when it
-- was stated, and the names of the risk profiles the firm says it suits. That the percentages of an Instrument add up to 100
-- (R5) and that a note goes with a row (R6) span rows and are held by Instrument.SetAssetCategories.
-- No back-fill (R11, R21): every existing Instrument is not categorised and every existing portfolio has no purpose stated.
-- Forward only.

ALTER TABLE [Instruments] ADD [AssetCategoryNote] nvarchar(500) NULL;

ALTER TABLE [Portfolios] ADD
    [Description] nvarchar(1000) NULL,
    [Objective] nvarchar(1000) NULL,
    [PurposeStatedAt] datetimeoffset NULL;

CREATE TABLE [InstrumentAssetCategories] (
    [Id] int IDENTITY(1,1) NOT NULL,
    [TenantId] int NOT NULL,
    [InstrumentId] int NOT NULL,
    [Category] tinyint NOT NULL,
    [Percent] tinyint NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_InstrumentAssetCategories] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_InstrumentAssetCategories_InstrumentId_Category] UNIQUE ([InstrumentId], [Category]),
    CONSTRAINT [FK_InstrumentAssetCategories_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_InstrumentAssetCategories_Instruments_TenantId_InstrumentId]
        FOREIGN KEY ([TenantId], [InstrumentId]) REFERENCES [Instruments] ([TenantId], [Id]),
    -- R4: CashAndCashEquivalents to Other. An Instrument that is not categorised has no row.
    CONSTRAINT [CK_InstrumentAssetCategories_Category] CHECK ([Category] BETWEEN 1 AND 9),
    CONSTRAINT [CK_InstrumentAssetCategories_Percent] CHECK ([Percent] BETWEEN 1 AND 100)
);

CREATE INDEX [IX_InstrumentAssetCategories_TenantId] ON [InstrumentAssetCategories] ([TenantId]);

-- R14, R15: a name and not a key to RiskQuestionnaireProfiles, whose rows belong to one version of the questionnaire.
CREATE TABLE [PortfolioSuitedProfiles] (
    [Id] int IDENTITY(1,1) NOT NULL,
    [TenantId] int NOT NULL,
    [PortfolioId] int NOT NULL,
    [Name] nvarchar(50) NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_PortfolioSuitedProfiles] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_PortfolioSuitedProfiles_PortfolioId_Name] UNIQUE ([PortfolioId], [Name]),
    CONSTRAINT [FK_PortfolioSuitedProfiles_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_PortfolioSuitedProfiles_Portfolios_TenantId_PortfolioId]
        FOREIGN KEY ([TenantId], [PortfolioId]) REFERENCES [Portfolios] ([TenantId], [Id])
);

CREATE INDEX [IX_PortfolioSuitedProfiles_TenantId] ON [PortfolioSuitedProfiles] ([TenantId]);
