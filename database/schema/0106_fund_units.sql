-- Fund units (docs/features/fund-units.md §6).
-- A managed fund has at most one unit: an Instrument of its tenant that names the fund. The fund keeps its launch price
-- and the day its price is settled through. The pricing settings are dated rows, the unit register is a list of lines
-- that never change, and a unit price is one record per fund and pricing day. A valuation run counts the prices and the
-- accounts that waited for one.
-- Forward only, no back-fill: no fund has a unit before this script, and the three counts of an existing run are 0.
-- The applicator runs this script without a surrounding transaction. Statements that name a column added here run
-- inside EXEC, so each batch compiles before the column exists.

-- R8, R33: both null on a fund with no unit; PricedThrough is null until the first day is settled.
ALTER TABLE [ManagedFunds] ADD
    [LaunchPrice] decimal(18, 8) NULL,
    [PricedThrough] date NULL;
EXEC(N'
ALTER TABLE [ManagedFunds] ADD CONSTRAINT [CK_ManagedFunds_LaunchPrice] CHECK ([LaunchPrice] IS NULL OR [LaunchPrice] > 0);
ALTER TABLE [ManagedFunds] ADD CONSTRAINT [CK_ManagedFunds_PricedThrough] CHECK ([PricedThrough] IS NULL OR [LaunchPrice] IS NOT NULL);
');

-- R3: the fund an Instrument is the unit of; at most one unit per fund.
ALTER TABLE [Instruments] ADD [ManagedFundId] int NULL;
EXEC(N'
ALTER TABLE [Instruments] ADD CONSTRAINT [FK_Instruments_ManagedFunds_TenantId_ManagedFundId]
    FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]);
CREATE UNIQUE INDEX [UX_Instruments_ManagedFundId] ON [Instruments] ([ManagedFundId]) WHERE [ManagedFundId] IS NOT NULL;
');

-- R37: the accounts of a run that waited for a unit price, and the prices it published and held.
ALTER TABLE [ValuationRuns] ADD
    [AccountsWaiting] int NOT NULL CONSTRAINT [DF_ValuationRuns_AccountsWaiting] DEFAULT 0,
    [UnitPricesPublished] int NOT NULL CONSTRAINT [DF_ValuationRuns_UnitPricesPublished] DEFAULT 0,
    [UnitPricesHeld] int NOT NULL CONSTRAINT [DF_ValuationRuns_UnitPricesHeld] DEFAULT 0;
EXEC(N'
ALTER TABLE [ValuationRuns] ADD CONSTRAINT [CK_ValuationRuns_UnitCounts]
    CHECK ([AccountsWaiting] >= 0 AND [UnitPricesPublished] >= 0 AND [UnitPricesHeld] >= 0);
');

-- R9, R10: the pricing settings of a fund. The first row has no first day.
CREATE TABLE [UnitPricingSettings] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [ManagedFundId] int NOT NULL,
    [EffectiveFrom] date NULL,
    [PricingWeekdays] int NOT NULL,
    [PriceDecimals] int NOT NULL,
    [UnitDecimals] int NOT NULL,
    [PriceMoveLimitPercent] decimal(5, 2) NOT NULL,
    [RowVersion] rowversion NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_UnitPricingSettings] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_UnitPricingSettings_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_UnitPricingSettings_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_UnitPricingSettings_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_UnitPricingSettings_ManagedFunds_TenantId_ManagedFundId]
        FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]),
    -- A bit per weekday, Monday = 1 to Sunday = 64.
    CONSTRAINT [CK_UnitPricingSettings_PricingWeekdays] CHECK ([PricingWeekdays] BETWEEN 1 AND 127),
    CONSTRAINT [CK_UnitPricingSettings_PriceDecimals] CHECK ([PriceDecimals] BETWEEN 0 AND 8),
    CONSTRAINT [CK_UnitPricingSettings_UnitDecimals] CHECK ([UnitDecimals] BETWEEN 0 AND 8),
    CONSTRAINT [CK_UnitPricingSettings_PriceMoveLimitPercent] CHECK ([PriceMoveLimitPercent] > 0 AND [PriceMoveLimitPercent] <= 100)
);

-- R10, R11: one row per first day, and one first row, of a fund.
CREATE UNIQUE INDEX [UX_UnitPricingSettings_ManagedFundId_EffectiveFrom]
    ON [UnitPricingSettings] ([ManagedFundId], [EffectiveFrom]) WHERE [EffectiveFrom] IS NOT NULL;
CREATE UNIQUE INDEX [UX_UnitPricingSettings_ManagedFundId_First]
    ON [UnitPricingSettings] ([ManagedFundId]) WHERE [EffectiveFrom] IS NULL;

-- R13: the unit register. A line is never updated or deleted.
CREATE TABLE [UnitRegisterLines] (
    [Id] bigint NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [ManagedFundId] int NOT NULL,
    [AccountId] int NOT NULL,
    [EffectiveDate] date NOT NULL,
    [Kind] int NOT NULL,
    [Units] decimal(18, 8) NOT NULL,
    [RecordedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_UnitRegisterLines] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_UnitRegisterLines_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [FK_UnitRegisterLines_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_UnitRegisterLines_ManagedFunds_TenantId_ManagedFundId]
        FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]),
    CONSTRAINT [FK_UnitRegisterLines_Accounts_TenantId_AccountId]
        FOREIGN KEY ([TenantId], [AccountId]) REFERENCES [Accounts] ([TenantId], [Id]),
    -- UnitRegisterLineKind: Issue 0, Cancellation 1.
    CONSTRAINT [CK_UnitRegisterLines_Kind] CHECK ([Kind] BETWEEN 0 AND 1),
    CONSTRAINT [CK_UnitRegisterLines_Units] CHECK ([Units] > 0)
);

-- R14: the units on issue at the end of a day.
CREATE INDEX [IX_UnitRegisterLines_ManagedFundId_EffectiveDate]
    ON [UnitRegisterLines] ([ManagedFundId], [EffectiveDate]) INCLUDE ([AccountId], [Kind], [Units]);
CREATE INDEX [IX_UnitRegisterLines_TenantId_AccountId] ON [UnitRegisterLines] ([TenantId], [AccountId]);

-- R20: one record per fund and pricing day.
CREATE TABLE [UnitPrices] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [ManagedFundId] int NOT NULL,
    [PriceDate] date NOT NULL,
    [Status] int NOT NULL,
    [Basis] int NOT NULL,
    [FundValuationId] bigint NOT NULL,
    [UnitPricingSettingsId] int NOT NULL,
    [PriceDecimals] int NOT NULL,
    [UnitsOnIssue] decimal(18, 8) NOT NULL,
    [NetAssetValue] decimal(18, 4) NOT NULL,
    [WorkedOutPrice] decimal(18, 8) NULL,
    [PreviousPrice] decimal(18, 8) NULL,
    [PreviousPriceDate] date NULL,
    [HoldReasons] int NOT NULL,
    [Price] decimal(18, 8) NULL,
    [PublishedAt] datetimeoffset NULL,
    [StatedNetAssetValue] decimal(18, 4) NULL,
    [StatedPrice] decimal(18, 8) NULL,
    [StatedReason] nvarchar(500) NULL,
    [StatedByUserId] int NULL,
    [StatedAt] datetimeoffset NULL,
    [DecisionKind] int NULL,
    [DecisionReason] nvarchar(500) NULL,
    [DecidedByUserId] int NULL,
    [DecidedAt] datetimeoffset NULL,
    [ValuationRunId] int NOT NULL,
    [WorkedOutAt] datetimeoffset NOT NULL,
    [RowVersion] rowversion NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_UnitPrices] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_UnitPrices_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_UnitPrices_ManagedFundId_PriceDate] UNIQUE ([ManagedFundId], [PriceDate]),
    CONSTRAINT [UQ_UnitPrices_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_UnitPrices_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_UnitPrices_ManagedFunds_TenantId_ManagedFundId]
        FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]),
    CONSTRAINT [FK_UnitPrices_FundValuations_TenantId_FundValuationId]
        FOREIGN KEY ([TenantId], [FundValuationId]) REFERENCES [FundValuations] ([TenantId], [Id]),
    CONSTRAINT [FK_UnitPrices_UnitPricingSettings_TenantId_UnitPricingSettingsId]
        FOREIGN KEY ([TenantId], [UnitPricingSettingsId]) REFERENCES [UnitPricingSettings] ([TenantId], [Id]),
    CONSTRAINT [FK_UnitPrices_ValuationRuns_TenantId_ValuationRunId]
        FOREIGN KEY ([TenantId], [ValuationRunId]) REFERENCES [ValuationRuns] ([TenantId], [Id]),
    CONSTRAINT [FK_UnitPrices_Users_TenantId_StatedByUserId]
        FOREIGN KEY ([TenantId], [StatedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_UnitPrices_Users_TenantId_DecidedByUserId]
        FOREIGN KEY ([TenantId], [DecidedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    -- UnitPriceStatus: Held 0, Published 1, NotPriced 2.
    CONSTRAINT [CK_UnitPrices_Status] CHECK ([Status] BETWEEN 0 AND 2),
    -- UnitPriceBasis: Launch 0, NetAssetValue 1, StatedValue 2. A stated value is a price only once it is approved.
    CONSTRAINT [CK_UnitPrices_Basis] CHECK ([Basis] BETWEEN 0 AND 2),
    CONSTRAINT [CK_UnitPrices_StatedBasis] CHECK ([Basis] <> 2 OR ([Status] = 1 AND [DecisionKind] IS NOT NULL AND [DecisionKind] = 1)),
    CONSTRAINT [CK_UnitPrices_PriceDecimals] CHECK ([PriceDecimals] BETWEEN 0 AND 8),
    CONSTRAINT [CK_UnitPrices_UnitsOnIssue] CHECK ([UnitsOnIssue] >= 0),
    CONSTRAINT [CK_UnitPrices_Previous] CHECK (
        ([PreviousPrice] IS NULL AND [PreviousPriceDate] IS NULL)
        OR ([PreviousPrice] IS NOT NULL AND [PreviousPriceDate] IS NOT NULL)),
    -- UnitPriceHoldReasons: IncompleteValuation 1, NoValue 2, PriceMove 4, RegisterDiffers 8. A held price has a reason.
    CONSTRAINT [CK_UnitPrices_HoldReasons] CHECK ([HoldReasons] BETWEEN 0 AND 15 AND ([Status] <> 0 OR [HoldReasons] > 0)),
    -- R24: a price if and only if the record is Published.
    CONSTRAINT [CK_UnitPrices_Price] CHECK (
        ([Status] = 1 AND [Price] IS NOT NULL AND [Price] > 0 AND [PublishedAt] IS NOT NULL)
        OR ([Status] <> 1 AND [Price] IS NULL AND [PublishedAt] IS NULL)),
    CONSTRAINT [CK_UnitPrices_Stated] CHECK (
        ([StatedNetAssetValue] IS NULL AND [StatedPrice] IS NULL AND [StatedReason] IS NULL AND [StatedByUserId] IS NULL
            AND [StatedAt] IS NULL)
        OR ([StatedNetAssetValue] IS NOT NULL AND [StatedPrice] IS NOT NULL AND [StatedReason] IS NOT NULL
            AND [StatedByUserId] IS NOT NULL AND [StatedAt] IS NOT NULL)),
    -- UnitPriceDecisionKind: Released 0, StatedValueApproved 1, PassedOver 2.
    CONSTRAINT [CK_UnitPrices_Decision] CHECK (
        ([DecisionKind] IS NULL AND [DecisionReason] IS NULL AND [DecidedByUserId] IS NULL AND [DecidedAt] IS NULL)
        OR ([DecisionKind] IS NOT NULL AND [DecisionKind] BETWEEN 0 AND 2 AND [DecisionReason] IS NOT NULL
            AND [DecidedByUserId] IS NOT NULL AND [DecidedAt] IS NOT NULL)),
    -- R30: the person who approved a stated value is not the person who stated it.
    CONSTRAINT [CK_UnitPrices_SecondPerson] CHECK (
        [DecisionKind] IS NULL OR [DecisionKind] <> 1
        OR ([StatedByUserId] IS NOT NULL AND [StatedByUserId] <> [DecidedByUserId]))
);

-- R35: a fund has at most one held price.
CREATE UNIQUE INDEX [UX_UnitPrices_ManagedFundId_Held] ON [UnitPrices] ([ManagedFundId]) WHERE [Status] = 0;
CREATE INDEX [IX_UnitPrices_TenantId_Status] ON [UnitPrices] ([TenantId], [Status]);
