-- Ledger replay (docs/features/ledger-replay.md §6.1, ADR 0022).
-- A ledger replay restates the cost of the releasing legs of one holding and writes its Holdings row. Every ledger
-- replay leaves one LedgerReplays row, and every restated leg one LedgerReplayLegs row, with the cost before and after
-- (R20, R21). Neither is updated or deleted by the platform (R23).
-- No change to TransactionSecurityLegs, Holdings or Transactions: a ledger replay updates the CostAmount and the audit
-- columns of a leg through EF, and posting R10 and its two exceptions are held by the Domain.
-- Forward only, no back-fill: no leg was restated before this script.
-- The applicator runs this script without a surrounding transaction.

CREATE TABLE [LedgerReplays] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [AccountId] int NOT NULL,
    [InstrumentId] int NOT NULL,
    [Cause] int NOT NULL,
    [RanByUserId] int NULL,
    [ReplayedAt] datetimeoffset NOT NULL,
    [Quantity] decimal(18, 8) NOT NULL,
    [CostCurrency] char(3) NOT NULL,
    [CostBefore] decimal(18, 4) NOT NULL,
    [CostAfter] decimal(18, 4) NOT NULL,
    [ProjectionQuantityBefore] decimal(18, 8) NULL,
    [ProjectionCostBefore] decimal(18, 4) NULL,
    [RestatedLegs] int NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_LedgerReplays] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_LedgerReplays_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_LedgerReplays_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_LedgerReplays_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_LedgerReplays_Accounts_TenantId_AccountId]
        FOREIGN KEY ([TenantId], [AccountId]) REFERENCES [Accounts] ([TenantId], [Id]),
    CONSTRAINT [FK_LedgerReplays_Instruments_TenantId_InstrumentId]
        FOREIGN KEY ([TenantId], [InstrumentId]) REFERENCES [Instruments] ([TenantId], [Id]),
    -- A SystemAdmin has no tenant, so the person is not a tenant composite key.
    CONSTRAINT [FK_LedgerReplays_Users_RanByUserId] FOREIGN KEY ([RanByUserId]) REFERENCES [Users] ([Id]),
    CONSTRAINT [FK_LedgerReplays_Currencies_CostCurrency] FOREIGN KEY ([CostCurrency]) REFERENCES [Currencies] ([Code]),
    -- R26: LedgerReplayCause has one value, Repair 0. Roadmap LR3 and LR4 widen it.
    CONSTRAINT [CK_LedgerReplays_Cause] CHECK ([Cause] BETWEEN 0 AND 0),
    -- R20: a ledger repair names the person who ran it.
    CONSTRAINT [CK_LedgerReplays_RanBy] CHECK ([Cause] <> 0 OR [RanByUserId] IS NOT NULL),
    CONSTRAINT [CK_LedgerReplays_Quantity] CHECK ([Quantity] >= 0),
    -- R14: the cost after is at least 0, and 0 with no quantity. The cost before may be below 0 (example 4).
    CONSTRAINT [CK_LedgerReplays_CostAfter] CHECK ([CostAfter] >= 0),
    CONSTRAINT [CK_LedgerReplays_NoCostAtQuantity0] CHECK ([Quantity] > 0 OR [CostAfter] = 0),
    -- The Holdings row before, or none.
    CONSTRAINT [CK_LedgerReplays_ProjectionBefore] CHECK (
        ([ProjectionQuantityBefore] IS NULL AND [ProjectionCostBefore] IS NULL)
        OR ([ProjectionQuantityBefore] IS NOT NULL AND [ProjectionCostBefore] IS NOT NULL)),
    CONSTRAINT [CK_LedgerReplays_RestatedLegs] CHECK ([RestatedLegs] >= 0)
);

CREATE INDEX [IX_LedgerReplays_TenantId_ReplayedAt] ON [LedgerReplays] ([TenantId], [ReplayedAt] DESC);

CREATE INDEX [IX_LedgerReplays_AccountId_InstrumentId_ReplayedAt]
    ON [LedgerReplays] ([AccountId], [InstrumentId], [ReplayedAt] DESC);

-- R21: one row per restated leg. A Transaction has at most one security leg on a holding, so it names the leg.
CREATE TABLE [LedgerReplayLegs] (
    [Id] bigint NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [LedgerReplayId] int NOT NULL,
    [TransactionId] int NOT NULL,
    [CostBefore] decimal(18, 4) NOT NULL,
    [CostAfter] decimal(18, 4) NOT NULL,
    CONSTRAINT [PK_LedgerReplayLegs] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_LedgerReplayLegs_LedgerReplayId_TransactionId] UNIQUE ([LedgerReplayId], [TransactionId]),
    CONSTRAINT [FK_LedgerReplayLegs_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_LedgerReplayLegs_LedgerReplays_TenantId_LedgerReplayId]
        FOREIGN KEY ([TenantId], [LedgerReplayId]) REFERENCES [LedgerReplays] ([TenantId], [Id]),
    CONSTRAINT [FK_LedgerReplayLegs_Transactions_TenantId_TransactionId]
        FOREIGN KEY ([TenantId], [TransactionId]) REFERENCES [Transactions] ([TenantId], [Id]),
    -- R5: a released cost is at most 0. R21: a row is a change.
    CONSTRAINT [CK_LedgerReplayLegs_CostAfter] CHECK ([CostAfter] <= 0),
    CONSTRAINT [CK_LedgerReplayLegs_CostChanged] CHECK ([CostBefore] <> [CostAfter])
);

-- R24: the records of one leg, in the order of replayedAt.
CREATE INDEX [IX_LedgerReplayLegs_TransactionId] ON [LedgerReplayLegs] ([TransactionId]);
