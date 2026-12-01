-- Advisory fee collection (docs/features/advisory-fee-collection.md §6.1).
-- An advisory fee charge is what one Custodial account owes for the billing periods that are accrued in full: the sum
-- of those accrual rows, rounded to the currency, written once (R4, R5). The run collects it as a Transaction of type
-- Fee (18) with one Fee cash leg whose fee detail is of kind Advisory (1) and names the charge, from source
-- AdvisoryFeeRun (12) (R10, R11). The bank reconciliation shows the fees still in the trust account as AdvisoryFees (22)
-- (R31).
-- Forward only, no back-fill: no charge exists before the first run after the deploy (R25).
-- The applicator runs this script without a surrounding transaction.

CREATE TABLE [AdvisoryFeeCharges] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [AccountId] int NOT NULL,
    [AdvisoryFeeRunId] int NOT NULL,
    [Currency] char(3) NOT NULL,
    [PeriodFrom] date NOT NULL,
    [PeriodTo] date NOT NULL,
    [Days] int NOT NULL,
    [AverageValue] decimal(18, 4) NOT NULL,
    [AccruedAmount] decimal(18, 8) NOT NULL,
    [Amount] decimal(18, 4) NOT NULL,
    [CollectedAmount] decimal(18, 4) NOT NULL CONSTRAINT [DF_AdvisoryFeeCharges_CollectedAmount] DEFAULT 0,
    [WaivedAmount] decimal(18, 4) NOT NULL CONSTRAINT [DF_AdvisoryFeeCharges_WaivedAmount] DEFAULT 0,
    [WaivedByUserId] int NULL,
    [WaivedAt] datetimeoffset NULL,
    [WaiveNote] nvarchar(500) NULL,
    [ChargedAt] datetimeoffset NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_AdvisoryFeeCharges] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_AdvisoryFeeCharges_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_AdvisoryFeeCharges_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_AdvisoryFeeCharges_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_AdvisoryFeeCharges_Accounts_TenantId_AccountId]
        FOREIGN KEY ([TenantId], [AccountId]) REFERENCES [Accounts] ([TenantId], [Id]),
    CONSTRAINT [FK_AdvisoryFeeCharges_AdvisoryFeeRuns_TenantId_AdvisoryFeeRunId]
        FOREIGN KEY ([TenantId], [AdvisoryFeeRunId]) REFERENCES [AdvisoryFeeRuns] ([TenantId], [Id]),
    CONSTRAINT [FK_AdvisoryFeeCharges_Currencies_Currency] FOREIGN KEY ([Currency]) REFERENCES [Currencies] ([Code]),
    -- R22: the TenantAdmin who waived; a user of the tenant, but kept a plain key as the run's person.
    CONSTRAINT [FK_AdvisoryFeeCharges_Users_WaivedByUserId] FOREIGN KEY ([WaivedByUserId]) REFERENCES [Users] ([Id]),
    CONSTRAINT [CK_AdvisoryFeeCharges_Period] CHECK ([PeriodFrom] <= [PeriodTo]),
    CONSTRAINT [CK_AdvisoryFeeCharges_Days] CHECK ([Days] >= 1),
    CONSTRAINT [CK_AdvisoryFeeCharges_AverageValue] CHECK ([AverageValue] > 0),
    CONSTRAINT [CK_AdvisoryFeeCharges_AccruedAmount] CHECK ([AccruedAmount] > 0),
    -- R4: an amount that rounds to 0 writes no charge.
    CONSTRAINT [CK_AdvisoryFeeCharges_Amount] CHECK ([Amount] > 0),
    CONSTRAINT [CK_AdvisoryFeeCharges_CollectedAmount] CHECK ([CollectedAmount] >= 0),
    CONSTRAINT [CK_AdvisoryFeeCharges_WaivedAmount] CHECK ([WaivedAmount] >= 0),
    -- R5: the unpaid part is never below 0.
    CONSTRAINT [CK_AdvisoryFeeCharges_Settled] CHECK ([CollectedAmount] + [WaivedAmount] <= [Amount]),
    -- R22: a waiver has its amount, its person, its time and its note, or there is none.
    CONSTRAINT [CK_AdvisoryFeeCharges_Waiver] CHECK (
        ([WaivedAmount] = 0 AND [WaivedByUserId] IS NULL AND [WaivedAt] IS NULL AND [WaiveNote] IS NULL)
        OR ([WaivedAmount] > 0 AND [WaivedByUserId] IS NOT NULL AND [WaivedAt] IS NOT NULL AND [WaiveNote] IS NOT NULL))
);

-- R15, R27: the unpaid fee and the charges of an Account are read through it.
CREATE INDEX [IX_AdvisoryFeeCharges_TenantId_AccountId_PeriodTo] ON [AdvisoryFeeCharges] ([TenantId], [AccountId], [PeriodTo]);

-- R4, R5: an accrual row belongs to at most one charge, which never changes.
ALTER TABLE [AdvisoryFeeAccruals] ADD [AdvisoryFeeChargeId] int NULL;

-- R23: the counts of a run.
ALTER TABLE [AdvisoryFeeRuns] ADD
    [ChargesCreated] int NOT NULL CONSTRAINT [DF_AdvisoryFeeRuns_ChargesCreated] DEFAULT 0,
    [CollectionsPosted] int NOT NULL CONSTRAINT [DF_AdvisoryFeeRuns_CollectionsPosted] DEFAULT 0;

-- R11: the charge an Advisory fee was collected for.
ALTER TABLE [TransactionFeeDetails] ADD [AdvisoryFeeChargeId] int NULL;

-- The script is one batch, so the statements that name the new columns run through EXEC.
EXEC(N'
ALTER TABLE [AdvisoryFeeAccruals] ADD CONSTRAINT [FK_AdvisoryFeeAccruals_AdvisoryFeeCharges_TenantId_AdvisoryFeeChargeId]
    FOREIGN KEY ([TenantId], [AdvisoryFeeChargeId]) REFERENCES [AdvisoryFeeCharges] ([TenantId], [Id]);
CREATE INDEX [IX_AdvisoryFeeAccruals_AdvisoryFeeChargeId] ON [AdvisoryFeeAccruals] ([AdvisoryFeeChargeId]);
CREATE INDEX [IX_AdvisoryFeeAccruals_AccountId_AccrualDate_NotBilled] ON [AdvisoryFeeAccruals] ([AccountId], [AccrualDate])
    WHERE [AdvisoryFeeChargeId] IS NULL;

ALTER TABLE [AdvisoryFeeRuns] ADD CONSTRAINT [CK_AdvisoryFeeRuns_CollectionCounts]
    CHECK ([ChargesCreated] >= 0 AND [CollectionsPosted] >= 0);

ALTER TABLE [TransactionFeeDetails] ADD CONSTRAINT [FK_TransactionFeeDetails_AdvisoryFeeCharges_TenantId_AdvisoryFeeChargeId]
    FOREIGN KEY ([TenantId], [AdvisoryFeeChargeId]) REFERENCES [AdvisoryFeeCharges] ([TenantId], [Id]);
ALTER TABLE [TransactionFeeDetails] ADD CONSTRAINT [CK_TransactionFeeDetails_AdvisoryFeeCharge] CHECK (
    ([Kind] = 1 AND [AdvisoryFeeChargeId] IS NOT NULL AND [TradeFeeScheduleId] IS NULL)
    OR ([Kind] <> 1 AND [AdvisoryFeeChargeId] IS NULL));
CREATE INDEX [IX_TransactionFeeDetails_AdvisoryFeeChargeId] ON [TransactionFeeDetails] ([AdvisoryFeeChargeId]);
');

-- R11: fee kind Advisory = 1.
ALTER TABLE [TransactionFeeDetails] DROP CONSTRAINT [CK_TransactionFeeDetails_Kind];
ALTER TABLE [TransactionFeeDetails] ADD CONSTRAINT [CK_TransactionFeeDetails_Kind] CHECK ([Kind] BETWEEN 0 AND 1);

-- R10: Transaction type Fee = 18.
ALTER TABLE [Transactions] DROP CONSTRAINT [CK_Transactions_Type];
ALTER TABLE [Transactions] ADD CONSTRAINT [CK_Transactions_Type]
    CHECK ([Type] BETWEEN 0 AND 18);

-- R10: Transaction source kind AdvisoryFeeRun = 12, with the run's PublicId as source id.
ALTER TABLE [Transactions] DROP CONSTRAINT [CK_Transactions_SourceKind];
ALTER TABLE [Transactions] DROP CONSTRAINT [CK_Transactions_SourcePublicId];
ALTER TABLE [Transactions] ADD CONSTRAINT [CK_Transactions_SourceKind] CHECK ([SourceKind] BETWEEN 0 AND 12);
ALTER TABLE [Transactions] ADD CONSTRAINT [CK_Transactions_SourcePublicId] CHECK (
    ([SourceKind] IN (0, 1) AND [SourcePublicId] IS NULL)
    OR ([SourceKind] IN (2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12) AND [SourcePublicId] IS NOT NULL));

-- R31: reconciliation item kind AdvisoryFees = 22.
ALTER TABLE [BankReconciliationItems] DROP CONSTRAINT [CK_BankReconciliationItems_Kind];
ALTER TABLE [BankReconciliationItems] ADD CONSTRAINT [CK_BankReconciliationItems_Kind] CHECK ([Kind] BETWEEN 0 AND 22);
