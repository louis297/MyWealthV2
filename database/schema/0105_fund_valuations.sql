-- Fund valuation (docs/features/fund-valuation.md §6).
-- A fund valuation is the net asset value of one managed fund at the end of one UTC day, in the fund's base currency,
-- with one line per fund account and one per dividend that has gone ex and is not booked. It is stored once and never
-- changed (R18, R20). A managed fund keeps the day it was valued through, and a valuation run counts the funds.
-- Forward only, no back-fill: ValuedThrough starts null and the five counts of an existing run are 0.
-- The applicator runs this script without a surrounding transaction. Statements that name a column added here run
-- inside EXEC, so each batch compiles before the column exists.

-- R6: the last UTC day a fund valuation exists for; null before the first.
ALTER TABLE [ManagedFunds] ADD [ValuedThrough] date NULL;

-- R22: the funds of a run.
ALTER TABLE [ValuationRuns] ADD
    [FundsProcessed] int NOT NULL CONSTRAINT [DF_ValuationRuns_FundsProcessed] DEFAULT 0,
    [FundsFailed] int NOT NULL CONSTRAINT [DF_ValuationRuns_FundsFailed] DEFAULT 0,
    [FundsWaiting] int NOT NULL CONSTRAINT [DF_ValuationRuns_FundsWaiting] DEFAULT 0,
    [FundDaysValued] int NOT NULL CONSTRAINT [DF_ValuationRuns_FundDaysValued] DEFAULT 0,
    [FundDaysIncomplete] int NOT NULL CONSTRAINT [DF_ValuationRuns_FundDaysIncomplete] DEFAULT 0;
EXEC(N'
ALTER TABLE [ValuationRuns] ADD CONSTRAINT [CK_ValuationRuns_FundCounts] CHECK ([FundsProcessed] >= 0 AND [FundsFailed] >= 0
    AND [FundsWaiting] >= 0 AND [FundDaysValued] >= 0 AND [FundDaysIncomplete] >= 0 AND [FundDaysIncomplete] <= [FundDaysValued]);
');

-- A line names an entitlement of its own tenant, so the entitlement needs the tenant composite key.
ALTER TABLE [CorporateActionEntitlements] ADD CONSTRAINT [UQ_CorporateActionEntitlements_TenantId_Id] UNIQUE ([TenantId], [Id]);

-- R19: one row per managed fund and day.
CREATE TABLE [FundValuations] (
    [Id] bigint NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [ManagedFundId] int NOT NULL,
    [ValuationDate] date NOT NULL,
    [BaseCurrency] char(3) NOT NULL,
    [Assets] decimal(18, 4) NOT NULL,
    [Liabilities] decimal(18, 4) NOT NULL,
    [NetAssetValue] decimal(18, 4) NOT NULL,
    [Complete] bit NOT NULL,
    [IncompleteLines] int NOT NULL,
    [ValuationRunId] int NOT NULL,
    [ValuedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_FundValuations] PRIMARY KEY ([Id]),
    -- R18: at most one fund valuation of a fund and day.
    CONSTRAINT [UQ_FundValuations_ManagedFundId_ValuationDate] UNIQUE ([ManagedFundId], [ValuationDate]),
    CONSTRAINT [UQ_FundValuations_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_FundValuations_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FundValuations_ManagedFunds_TenantId_ManagedFundId]
        FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]),
    CONSTRAINT [FK_FundValuations_ValuationRuns_TenantId_ValuationRunId]
        FOREIGN KEY ([TenantId], [ValuationRunId]) REFERENCES [ValuationRuns] ([TenantId], [Id]),
    CONSTRAINT [FK_FundValuations_Currencies_BaseCurrency] FOREIGN KEY ([BaseCurrency]) REFERENCES [Currencies] ([Code]),
    CONSTRAINT [CK_FundValuations_Liabilities] CHECK ([Liabilities] >= 0),
    -- R13: the net asset value is the assets less the liabilities.
    CONSTRAINT [CK_FundValuations_NetAssetValue] CHECK ([NetAssetValue] = [Assets] - [Liabilities]),
    -- R14: complete when no line is incomplete.
    CONSTRAINT [CK_FundValuations_Complete]
        CHECK (([Complete] = 1 AND [IncompleteLines] = 0) OR ([Complete] = 0 AND [IncompleteLines] > 0))
);

CREATE INDEX [IX_FundValuations_TenantId_ValuationDate] ON [FundValuations] ([TenantId], [ValuationDate]);

-- R19: the lines of a fund valuation, each with the row it read and the rate row it used.
CREATE TABLE [FundValuationLines] (
    [Id] bigint NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [FundValuationId] bigint NOT NULL,
    [Kind] int NOT NULL,
    [AccountId] int NOT NULL,
    [StoredValuationId] bigint NULL,
    [CorporateActionEntitlementId] bigint NULL,
    [Currency] char(3) NOT NULL,
    [Amount] decimal(18, 4) NOT NULL,
    [Status] int NOT NULL,
    [FxRate] decimal(18, 8) NULL,
    [FxDate] date NULL,
    [FxSource] nvarchar(50) NULL,
    [Value] decimal(18, 4) NULL,
    CONSTRAINT [PK_FundValuationLines] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_FundValuationLines_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FundValuationLines_FundValuations_TenantId_FundValuationId]
        FOREIGN KEY ([TenantId], [FundValuationId]) REFERENCES [FundValuations] ([TenantId], [Id]),
    CONSTRAINT [FK_FundValuationLines_Accounts_TenantId_AccountId]
        FOREIGN KEY ([TenantId], [AccountId]) REFERENCES [Accounts] ([TenantId], [Id]),
    CONSTRAINT [FK_FundValuationLines_StoredValuations_TenantId_StoredValuationId]
        FOREIGN KEY ([TenantId], [StoredValuationId]) REFERENCES [StoredValuations] ([TenantId], [Id]),
    CONSTRAINT [FK_FundValuationLines_CorporateActionEntitlements_TenantId_CorporateActionEntitlementId]
        FOREIGN KEY ([TenantId], [CorporateActionEntitlementId]) REFERENCES [CorporateActionEntitlements] ([TenantId], [Id]),
    CONSTRAINT [FK_FundValuationLines_Currencies_Currency] FOREIGN KEY ([Currency]) REFERENCES [Currencies] ([Code]),
    -- FundValuationLineKind: Account 0, DividendReceivable 1.
    CONSTRAINT [CK_FundValuationLines_Kind] CHECK ([Kind] BETWEEN 0 AND 1),
    -- An Account line names a stored valuation, a DividendReceivable line names an entitlement.
    CONSTRAINT [CK_FundValuationLines_Source] CHECK (
        ([Kind] = 0 AND [StoredValuationId] IS NOT NULL AND [CorporateActionEntitlementId] IS NULL)
        OR ([Kind] = 1 AND [StoredValuationId] IS NULL AND [CorporateActionEntitlementId] IS NOT NULL)),
    CONSTRAINT [CK_FundValuationLines_Amount] CHECK ([Amount] >= 0),
    -- FundValuationLineStatus: Counted 0, NoRate 1, StaleRate 2.
    CONSTRAINT [CK_FundValuationLines_Status] CHECK ([Status] BETWEEN 0 AND 2),
    CONSTRAINT [CK_FundValuationLines_Fx] CHECK (
        ([FxRate] IS NULL AND [FxDate] IS NULL AND [FxSource] IS NULL)
        OR ([FxRate] IS NOT NULL AND [FxDate] IS NOT NULL AND [FxSource] IS NOT NULL)),
    -- R12: a line has a value if and only if it is Counted.
    CONSTRAINT [CK_FundValuationLines_Value] CHECK (([Status] = 0 AND [Value] IS NOT NULL) OR ([Status] <> 0 AND [Value] IS NULL))
);

-- The lines of a day are read by their fund valuation.
CREATE INDEX [IX_FundValuationLines_FundValuationId] ON [FundValuationLines] ([FundValuationId]);
-- §5: a stored valuation and an entitlement have at most one line in one fund valuation.
CREATE UNIQUE INDEX [UX_FundValuationLines_FundValuationId_StoredValuationId]
    ON [FundValuationLines] ([FundValuationId], [StoredValuationId]) WHERE [StoredValuationId] IS NOT NULL;
CREATE UNIQUE INDEX [UX_FundValuationLines_FundValuationId_CorporateActionEntitlementId]
    ON [FundValuationLines] ([FundValuationId], [CorporateActionEntitlementId]) WHERE [CorporateActionEntitlementId] IS NOT NULL;
