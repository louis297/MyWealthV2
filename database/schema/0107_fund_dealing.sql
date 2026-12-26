-- Fund dealing (docs/features/fund-dealing.md §6).
-- A dealing instruction is an application or a redemption of units of a managed fund for an Account. It waits for the unit
-- price of its pricing day and is dealt at that price: a Transaction with a unit dealing detail and a register line that
-- names both. A dealing settlement is the one payment between the Customers' pool and the pool of a fund for the
-- applications, or the redemptions, of a pricing day; an outgoing payment, a statement line and a line of a fund valuation
-- name it. A fund keeps the day it is dealt through, and its pricing settings the cut-off and the two minimums.
-- Forward only. The unit register is empty before this script: no route wrote a line, so its new columns have no default.
-- A fund whose unit was set up before this script has nothing to deal up to the day it is priced through.
-- The applicator runs this script without a surrounding transaction. Statements that name a column added here run
-- inside EXEC, so each batch compiles before the column exists.

-- R4: the cut-off of a pricing day is a UTC time of the day after it.
ALTER TABLE [UnitPricingSettings] ADD
    [CutOffTime] time(0) NOT NULL CONSTRAINT [DF_UnitPricingSettings_CutOffTime] DEFAULT '02:00',
    [MinimumApplicationAmount] decimal(18, 4) NOT NULL CONSTRAINT [DF_UnitPricingSettings_MinimumApplicationAmount] DEFAULT 0,
    [MinimumHoldingUnits] decimal(18, 8) NOT NULL CONSTRAINT [DF_UnitPricingSettings_MinimumHoldingUnits] DEFAULT 0;
EXEC(N'
ALTER TABLE [UnitPricingSettings] ADD CONSTRAINT [CK_UnitPricingSettings_MinimumApplicationAmount] CHECK ([MinimumApplicationAmount] >= 0);
ALTER TABLE [UnitPricingSettings] ADD CONSTRAINT [CK_UnitPricingSettings_MinimumHoldingUnits] CHECK ([MinimumHoldingUnits] >= 0);
');

-- R13: the last day whose dealing is done.
ALTER TABLE [ManagedFunds] ADD [DealtThrough] date NULL;
EXEC(N'
UPDATE [ManagedFunds] SET [DealtThrough] = [PricedThrough] WHERE [PricedThrough] IS NOT NULL;
ALTER TABLE [ManagedFunds] ADD CONSTRAINT [CK_ManagedFunds_DealtThrough]
    CHECK ([DealtThrough] IS NULL OR ([PricedThrough] IS NOT NULL AND [DealtThrough] <= [PricedThrough]));
');

-- R22: the instructions a run dealt and rejected.
ALTER TABLE [ValuationRuns] ADD
    [InstructionsDealt] int NOT NULL CONSTRAINT [DF_ValuationRuns_InstructionsDealt] DEFAULT 0,
    [InstructionsRejected] int NOT NULL CONSTRAINT [DF_ValuationRuns_InstructionsRejected] DEFAULT 0;
EXEC(N'
ALTER TABLE [ValuationRuns] ADD CONSTRAINT [CK_ValuationRuns_DealingCounts]
    CHECK ([InstructionsDealt] >= 0 AND [InstructionsRejected] >= 0);
');

-- R33: hold reason ValueWithoutUnits (16). A held price has a reason.
ALTER TABLE [UnitPrices] DROP CONSTRAINT [CK_UnitPrices_HoldReasons];
ALTER TABLE [UnitPrices] ADD CONSTRAINT [CK_UnitPrices_HoldReasons]
    CHECK ([HoldReasons] BETWEEN 0 AND 31 AND ([Status] <> 0 OR [HoldReasons] > 0));

-- R23 to R29: one payment between two bank accounts, per fund, pricing day and direction.
CREATE TABLE [DealingSettlements] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [ManagedFundId] int NOT NULL,
    [PricingDay] date NOT NULL,
    [Direction] int NOT NULL,
    [Currency] char(3) NOT NULL,
    [Amount] decimal(18, 4) NOT NULL,
    [ClientMoneyAccountId] int NULL,
    [FundBankAccountId] int NULL,
    [Reference] varchar(18) NOT NULL,
    [Status] int NOT NULL,
    [Failure] int NULL,
    [PaidAt] datetimeoffset NULL,
    [ReceivedAt] datetimeoffset NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_DealingSettlements] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_DealingSettlements_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_DealingSettlements_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [UQ_DealingSettlements_ManagedFundId_PricingDay_Direction] UNIQUE ([ManagedFundId], [PricingDay], [Direction]),
    CONSTRAINT [UQ_DealingSettlements_TenantId_Reference] UNIQUE ([TenantId], [Reference]),
    CONSTRAINT [FK_DealingSettlements_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_DealingSettlements_ManagedFunds_TenantId_ManagedFundId]
        FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]),
    CONSTRAINT [FK_DealingSettlements_ClientMoneyAccounts_TenantId_ClientMoneyAccountId]
        FOREIGN KEY ([TenantId], [ClientMoneyAccountId]) REFERENCES [ClientMoneyAccounts] ([TenantId], [Id]),
    -- A fund bank account is a client money account that names the fund (managed-funds §6).
    CONSTRAINT [FK_DealingSettlements_ClientMoneyAccounts_TenantId_FundBankAccountId]
        FOREIGN KEY ([TenantId], [FundBankAccountId]) REFERENCES [ClientMoneyAccounts] ([TenantId], [Id]),
    CONSTRAINT [FK_DealingSettlements_Currencies_Currency] FOREIGN KEY ([Currency]) REFERENCES [Currencies] ([Code]),
    -- DealingDirection: Applications 0, Redemptions 1.
    CONSTRAINT [CK_DealingSettlements_Direction] CHECK ([Direction] BETWEEN 0 AND 1),
    CONSTRAINT [CK_DealingSettlements_Amount] CHECK ([Amount] > 0),
    -- DealingSettlementStatus: AwaitingCash 0, AwaitingPayment 1, AwaitingReceipt 2, PaymentFailed 3, Completed 4.
    CONSTRAINT [CK_DealingSettlements_Status] CHECK ([Status] BETWEEN 0 AND 4),
    -- R25: only the fund waits for cash.
    CONSTRAINT [CK_DealingSettlements_AwaitingCash] CHECK ([Status] <> 0 OR [Direction] = 1),
    -- DealingSettlementFailure: NoBankAccount 0, PaymentRejected 1, PaymentReturned 2.
    CONSTRAINT [CK_DealingSettlements_Failure] CHECK (
        ([Status] = 3 AND [Failure] IS NOT NULL AND [Failure] BETWEEN 0 AND 2) OR ([Status] <> 3 AND [Failure] IS NULL)),
    -- R23: a side with no active bank account when the settlement was stored.
    CONSTRAINT [CK_DealingSettlements_BankAccounts] CHECK (
        ([ClientMoneyAccountId] IS NOT NULL AND [FundBankAccountId] IS NOT NULL)
        OR ([Failure] IS NOT NULL AND [Failure] = 0)),
    -- R28: completed when it is paid and received.
    CONSTRAINT [CK_DealingSettlements_Completed] CHECK (
        ([Status] = 4 AND [PaidAt] IS NOT NULL AND [ReceivedAt] IS NOT NULL)
        OR ([Status] <> 4 AND ([PaidAt] IS NULL OR [ReceivedAt] IS NULL)))
);

CREATE INDEX [IX_DealingSettlements_TenantId_Status] ON [DealingSettlements] ([TenantId], [Status]);

-- R3 to R18: an application or a redemption of units for one Account.
CREATE TABLE [DealingInstructions] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [ManagedFundId] int NOT NULL,
    [AccountId] int NOT NULL,
    [Kind] int NOT NULL,
    [Form] int NULL,
    [RequestedAmount] decimal(18, 4) NULL,
    [RequestedUnits] decimal(18, 8) NULL,
    [PricingDay] date NOT NULL,
    [FirstPricingDay] date NOT NULL,
    [CutOffAt] datetimeoffset NOT NULL,
    [Status] int NOT NULL,
    [Units] decimal(18, 8) NULL,
    [Price] decimal(18, 8) NULL,
    [Amount] decimal(18, 4) NULL,
    [AllUnits] bit NOT NULL CONSTRAINT [DF_DealingInstructions_AllUnits] DEFAULT 0,
    [DealtAt] datetimeoffset NULL,
    [TransactionId] int NULL,
    [UnitRegisterLineId] bigint NULL,
    [DealingSettlementId] int NULL,
    [RejectedReason] int NULL,
    [EnteredByUserId] int NOT NULL,
    [EnteredAt] datetimeoffset NOT NULL,
    [CancelledByUserId] int NULL,
    [CancelledAt] datetimeoffset NULL,
    [Memo] nvarchar(200) NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_DealingInstructions] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_DealingInstructions_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_DealingInstructions_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_DealingInstructions_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_DealingInstructions_ManagedFunds_TenantId_ManagedFundId]
        FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]),
    CONSTRAINT [FK_DealingInstructions_Accounts_TenantId_AccountId]
        FOREIGN KEY ([TenantId], [AccountId]) REFERENCES [Accounts] ([TenantId], [Id]),
    CONSTRAINT [FK_DealingInstructions_Transactions_TenantId_TransactionId]
        FOREIGN KEY ([TenantId], [TransactionId]) REFERENCES [Transactions] ([TenantId], [Id]),
    CONSTRAINT [FK_DealingInstructions_UnitRegisterLines_UnitRegisterLineId]
        FOREIGN KEY ([UnitRegisterLineId]) REFERENCES [UnitRegisterLines] ([Id]),
    CONSTRAINT [FK_DealingInstructions_DealingSettlements_TenantId_DealingSettlementId]
        FOREIGN KEY ([TenantId], [DealingSettlementId]) REFERENCES [DealingSettlements] ([TenantId], [Id]),
    CONSTRAINT [FK_DealingInstructions_Users_TenantId_EnteredByUserId]
        FOREIGN KEY ([TenantId], [EnteredByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_DealingInstructions_Users_TenantId_CancelledByUserId]
        FOREIGN KEY ([TenantId], [CancelledByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    -- DealingInstructionKind: Application 0, Redemption 1. RedemptionForm: Units 0, Amount 1, All 2.
    CONSTRAINT [CK_DealingInstructions_Kind] CHECK ([Kind] BETWEEN 0 AND 1),
    CONSTRAINT [CK_DealingInstructions_Form] CHECK (
        ([Kind] = 0 AND [Form] IS NULL) OR ([Kind] = 1 AND [Form] IS NOT NULL AND [Form] BETWEEN 0 AND 2)),
    CONSTRAINT [CK_DealingInstructions_RequestedAmount] CHECK (
        ([RequestedAmount] IS NOT NULL AND [RequestedAmount] > 0 AND ([Kind] = 0 OR ([Form] IS NOT NULL AND [Form] = 1)))
        OR ([RequestedAmount] IS NULL AND [Kind] = 1 AND ([Form] IS NULL OR [Form] <> 1))),
    CONSTRAINT [CK_DealingInstructions_RequestedUnits] CHECK (
        ([RequestedUnits] IS NOT NULL AND [RequestedUnits] > 0 AND [Form] IS NOT NULL AND [Form] = 0)
        OR ([RequestedUnits] IS NULL AND ([Form] IS NULL OR [Form] <> 0))),
    -- R18: an instruction only moves to a later pricing day.
    CONSTRAINT [CK_DealingInstructions_PricingDay] CHECK ([PricingDay] >= [FirstPricingDay]),
    -- DealingInstructionStatus: Waiting 0, Dealt 1, Cancelled 2, Rejected 3.
    CONSTRAINT [CK_DealingInstructions_Status] CHECK ([Status] BETWEEN 0 AND 3),
    CONSTRAINT [CK_DealingInstructions_Dealt] CHECK (
        ([Status] = 1 AND [Units] IS NOT NULL AND [Units] > 0 AND [Price] IS NOT NULL AND [Price] > 0
            AND [Amount] IS NOT NULL AND [Amount] >= 0 AND [DealtAt] IS NOT NULL AND [TransactionId] IS NOT NULL
            AND [UnitRegisterLineId] IS NOT NULL)
        OR ([Status] <> 1 AND [Units] IS NULL AND [Price] IS NULL AND [Amount] IS NULL AND [DealtAt] IS NULL
            AND [TransactionId] IS NULL AND [UnitRegisterLineId] IS NULL AND [AllUnits] = 0)),
    CONSTRAINT [CK_DealingInstructions_DealingSettlement] CHECK ([DealingSettlementId] IS NULL OR [Status] = 1),
    -- DealingRejectedReason: NoUnits 0.
    CONSTRAINT [CK_DealingInstructions_RejectedReason] CHECK (
        ([Status] = 3 AND [RejectedReason] IS NOT NULL AND [RejectedReason] = 0) OR ([Status] <> 3 AND [RejectedReason] IS NULL)),
    CONSTRAINT [CK_DealingInstructions_Cancelled] CHECK (
        ([Status] = 2 AND [CancelledByUserId] IS NOT NULL AND [CancelledAt] IS NOT NULL)
        OR ([Status] <> 2 AND [CancelledByUserId] IS NULL AND [CancelledAt] IS NULL))
);

-- R13: the instructions of a fund that wait for a pricing day.
CREATE INDEX [IX_DealingInstructions_ManagedFundId_Status_PricingDay] ON [DealingInstructions] ([ManagedFundId], [Status], [PricingDay]);
-- R9, R10, R30: the reservations and the unsettled money of an Account.
CREATE INDEX [IX_DealingInstructions_TenantId_AccountId_Status] ON [DealingInstructions] ([TenantId], [AccountId], [Status]);
CREATE INDEX [IX_DealingInstructions_DealingSettlementId] ON [DealingInstructions] ([DealingSettlementId])
    WHERE [DealingSettlementId] IS NOT NULL;

-- R19: why a line was written, and by what.
ALTER TABLE [UnitRegisterLines] ADD
    [Reason] int NOT NULL,
    [DealingInstructionId] int NULL,
    [TransactionId] int NOT NULL;
EXEC(N'
ALTER TABLE [UnitRegisterLines] ADD CONSTRAINT [FK_UnitRegisterLines_DealingInstructions_TenantId_DealingInstructionId]
    FOREIGN KEY ([TenantId], [DealingInstructionId]) REFERENCES [DealingInstructions] ([TenantId], [Id]);
ALTER TABLE [UnitRegisterLines] ADD CONSTRAINT [FK_UnitRegisterLines_Transactions_TenantId_TransactionId]
    FOREIGN KEY ([TenantId], [TransactionId]) REFERENCES [Transactions] ([TenantId], [Id]);
-- UnitRegisterLineReason: Application 0, Redemption 1.
ALTER TABLE [UnitRegisterLines] ADD CONSTRAINT [CK_UnitRegisterLines_Reason] CHECK ([Reason] BETWEEN 0 AND 1);
ALTER TABLE [UnitRegisterLines] ADD CONSTRAINT [CK_UnitRegisterLines_Instruction]
    CHECK ([Reason] NOT IN (0, 1) OR [DealingInstructionId] IS NOT NULL);
CREATE UNIQUE INDEX [UX_UnitRegisterLines_DealingInstructionId] ON [UnitRegisterLines] ([DealingInstructionId])
    WHERE [DealingInstructionId] IS NOT NULL;
');

-- R21: Transaction types UnitIssue (19) and UnitCancellation (20); source kinds DealingInstruction (13), with the
-- instruction's PublicId, and DealingSettlement (14), with the settlement's.
ALTER TABLE [Transactions] DROP CONSTRAINT [CK_Transactions_Type];
ALTER TABLE [Transactions] ADD CONSTRAINT [CK_Transactions_Type] CHECK ([Type] BETWEEN 0 AND 20);
ALTER TABLE [Transactions] DROP CONSTRAINT [CK_Transactions_SourceKind];
ALTER TABLE [Transactions] DROP CONSTRAINT [CK_Transactions_SourcePublicId];
ALTER TABLE [Transactions] ADD CONSTRAINT [CK_Transactions_SourceKind] CHECK ([SourceKind] BETWEEN 0 AND 14);
ALTER TABLE [Transactions] ADD CONSTRAINT [CK_Transactions_SourcePublicId] CHECK (
    ([SourceKind] IN (0, 1) AND [SourcePublicId] IS NULL)
    OR ([SourceKind] BETWEEN 2 AND 14 AND [SourcePublicId] IS NOT NULL));

CREATE TABLE [TransactionUnitDealingDetails] (
    [TransactionId] int NOT NULL,
    [TenantId] int NOT NULL,
    [ManagedFundId] int NOT NULL,
    [PricingDay] date NOT NULL,
    [UnitPrice] decimal(18, 8) NOT NULL,
    [Units] decimal(18, 8) NOT NULL,
    CONSTRAINT [PK_TransactionUnitDealingDetails] PRIMARY KEY ([TransactionId]),
    CONSTRAINT [FK_TransactionUnitDealingDetails_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_TransactionUnitDealingDetails_Transactions_TenantId_TransactionId]
        FOREIGN KEY ([TenantId], [TransactionId]) REFERENCES [Transactions] ([TenantId], [Id]),
    CONSTRAINT [FK_TransactionUnitDealingDetails_ManagedFunds_TenantId_ManagedFundId]
        FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]),
    CONSTRAINT [CK_TransactionUnitDealingDetails_UnitPrice] CHECK ([UnitPrice] > 0),
    CONSTRAINT [CK_TransactionUnitDealingDetails_Units] CHECK ([Units] > 0)
);

CREATE INDEX [IX_TransactionUnitDealingDetails_TenantId] ON [TransactionUnitDealingDetails] ([TenantId]);

-- R32: line kinds ApplicationsReceivable (2) and RedemptionsPayable (3) name a dealing settlement.
ALTER TABLE [FundValuationLines] ADD [DealingSettlementId] int NULL;
ALTER TABLE [FundValuationLines] DROP CONSTRAINT [CK_FundValuationLines_Kind];
ALTER TABLE [FundValuationLines] DROP CONSTRAINT [CK_FundValuationLines_Source];
ALTER TABLE [FundValuationLines] ADD CONSTRAINT [CK_FundValuationLines_Kind] CHECK ([Kind] BETWEEN 0 AND 3);
EXEC(N'
ALTER TABLE [FundValuationLines] ADD CONSTRAINT [CK_FundValuationLines_Source] CHECK (
    ([Kind] = 0 AND [StoredValuationId] IS NOT NULL AND [CorporateActionEntitlementId] IS NULL AND [DealingSettlementId] IS NULL)
    OR ([Kind] = 1 AND [StoredValuationId] IS NULL AND [CorporateActionEntitlementId] IS NOT NULL AND [DealingSettlementId] IS NULL)
    OR ([Kind] IN (2, 3) AND [StoredValuationId] IS NULL AND [CorporateActionEntitlementId] IS NULL
        AND [DealingSettlementId] IS NOT NULL));
ALTER TABLE [FundValuationLines] ADD CONSTRAINT [FK_FundValuationLines_DealingSettlements_TenantId_DealingSettlementId]
    FOREIGN KEY ([TenantId], [DealingSettlementId]) REFERENCES [DealingSettlements] ([TenantId], [Id]);
CREATE UNIQUE INDEX [UX_FundValuationLines_FundValuationId_DealingSettlementId]
    ON [FundValuationLines] ([FundValuationId], [DealingSettlementId]) WHERE [DealingSettlementId] IS NOT NULL;
');

-- R24, R25: payment kind DealingSettlement (3), and at most one open payment per settlement.
ALTER TABLE [OutgoingPayments] ADD [DealingSettlementId] int NULL;
ALTER TABLE [OutgoingPayments] DROP CONSTRAINT [CK_OutgoingPayments_Kind];
ALTER TABLE [OutgoingPayments] DROP CONSTRAINT [CK_OutgoingPayments_Target];
ALTER TABLE [OutgoingPayments] ADD CONSTRAINT [CK_OutgoingPayments_Kind] CHECK ([Kind] BETWEEN 0 AND 3);
EXEC(N'
ALTER TABLE [OutgoingPayments] ADD CONSTRAINT [CK_OutgoingPayments_Target] CHECK (
    ([Kind] = 0 AND [WithdrawalId] IS NOT NULL AND [ReturnOfLineId] IS NULL AND [TradeSettlementId] IS NULL AND [DealingSettlementId] IS NULL)
    OR ([Kind] = 1 AND [WithdrawalId] IS NULL AND [ReturnOfLineId] IS NOT NULL AND [TradeSettlementId] IS NULL AND [DealingSettlementId] IS NULL)
    OR ([Kind] = 2 AND [WithdrawalId] IS NULL AND [ReturnOfLineId] IS NULL AND [TradeSettlementId] IS NOT NULL AND [DealingSettlementId] IS NULL)
    OR ([Kind] = 3 AND [WithdrawalId] IS NULL AND [ReturnOfLineId] IS NULL AND [TradeSettlementId] IS NULL AND [DealingSettlementId] IS NOT NULL));
ALTER TABLE [OutgoingPayments] ADD CONSTRAINT [FK_OutgoingPayments_DealingSettlements_TenantId_DealingSettlementId]
    FOREIGN KEY ([TenantId], [DealingSettlementId]) REFERENCES [DealingSettlements] ([TenantId], [Id]);
CREATE UNIQUE INDEX [UX_OutgoingPayments_DealingSettlementId_Open]
    ON [OutgoingPayments] ([DealingSettlementId]) WHERE [Kind] = 3 AND [Status] IN (0, 1);
');

-- R27 to R29, R34: match method DealingSettlement (9) with the settlement, unmatched reason FundHasUnit (17).
ALTER TABLE [BankStatementLines] ADD [DealingSettlementId] int NULL;
ALTER TABLE [BankStatementLines] DROP CONSTRAINT [CK_BankStatementLines_MatchMethod];
ALTER TABLE [BankStatementLines] DROP CONSTRAINT [CK_BankStatementLines_UnmatchedReason];
ALTER TABLE [BankStatementLines] DROP CONSTRAINT [CK_BankStatementLines_Match];
ALTER TABLE [BankStatementLines] ADD CONSTRAINT [CK_BankStatementLines_MatchMethod] CHECK ([MatchMethod] BETWEEN 0 AND 9);
ALTER TABLE [BankStatementLines] ADD CONSTRAINT [CK_BankStatementLines_UnmatchedReason] CHECK ([UnmatchedReason] BETWEEN 0 AND 17);
EXEC(N'
ALTER TABLE [BankStatementLines] ADD CONSTRAINT [FK_BankStatementLines_DealingSettlements_TenantId_DealingSettlementId]
    FOREIGN KEY ([TenantId], [DealingSettlementId]) REFERENCES [DealingSettlements] ([TenantId], [Id]);
ALTER TABLE [BankStatementLines] ADD CONSTRAINT [CK_BankStatementLines_Match] CHECK (
    ([Status] = 1 AND [MatchMethod] IS NOT NULL AND [MatchedAt] IS NOT NULL
        AND (([MatchedAccountId] IS NOT NULL AND [MatchedTransactionId] IS NOT NULL AND [TradeSettlementId] IS NULL
                AND [MigrationBatchId] IS NULL AND [CorporateActionId] IS NULL AND [DealingSettlementId] IS NULL)
            OR ([MatchedAccountId] IS NULL AND [MatchedTransactionId] IS NULL AND [RelatedLineId] IS NOT NULL
                AND [TradeSettlementId] IS NULL AND [MigrationBatchId] IS NULL AND [CorporateActionId] IS NULL
                AND [DealingSettlementId] IS NULL)
            OR ([MatchedAccountId] IS NULL AND [MatchedTransactionId] IS NULL AND [TradeSettlementId] IS NOT NULL
                AND [MigrationBatchId] IS NULL AND [CorporateActionId] IS NULL AND [DealingSettlementId] IS NULL)
            OR ([MatchedAccountId] IS NULL AND [MatchedTransactionId] IS NULL AND [TradeSettlementId] IS NULL
                AND [MigrationBatchId] IS NOT NULL AND [CorporateActionId] IS NULL AND [DealingSettlementId] IS NULL)
            OR ([MatchedAccountId] IS NULL AND [MatchedTransactionId] IS NULL AND [TradeSettlementId] IS NULL
                AND [MigrationBatchId] IS NULL AND [CorporateActionId] IS NOT NULL AND [DealingSettlementId] IS NULL)
            OR ([MatchedAccountId] IS NULL AND [MatchedTransactionId] IS NULL AND [TradeSettlementId] IS NULL
                AND [MigrationBatchId] IS NULL AND [CorporateActionId] IS NULL AND [DealingSettlementId] IS NOT NULL)))
    OR ([Status] <> 1 AND [MatchedAccountId] IS NULL AND [MatchedTransactionId] IS NULL
        AND [MatchMethod] IS NULL AND [MatchedAt] IS NULL AND [TradeSettlementId] IS NULL AND [MigrationBatchId] IS NULL
        AND [CorporateActionId] IS NULL AND [DealingSettlementId] IS NULL));
CREATE INDEX [IX_BankStatementLines_DealingSettlementId] ON [BankStatementLines] ([DealingSettlementId])
    WHERE [DealingSettlementId] IS NOT NULL;
');

-- R35: item kind UnitDealingUnsettled (23), which carries no line, and the open dealing settlements of a run.
ALTER TABLE [BankReconciliationItems] DROP CONSTRAINT [CK_BankReconciliationItems_Kind];
ALTER TABLE [BankReconciliationItems] ADD CONSTRAINT [CK_BankReconciliationItems_Kind] CHECK ([Kind] BETWEEN 0 AND 23);
ALTER TABLE [BankReconciliations] ADD
    [OpenDealingSettlementsCount] int NOT NULL CONSTRAINT [DF_BankReconciliations_OpenDealingSettlementsCount] DEFAULT 0,
    [OpenDealingSettlementsAmount] decimal(18, 4) NOT NULL CONSTRAINT [DF_BankReconciliations_OpenDealingSettlementsAmount] DEFAULT 0;

-- R37: made by an event only, granted to nobody. A SystemAdmin grants it to a Tenant.
IF NOT EXISTS (SELECT 1 FROM [Reports] WHERE [Code] = N'customer-unit-confirmation')
    INSERT INTO [Reports] ([PublicId], [Code], [Name], [Function], [Scope], [AllowedTriggers], [IsActive]) VALUES
        ('9c4e2a17-5b3d-4f68-8e1a-2d7c6b0f3a59', N'customer-unit-confirmation', N'Unit Confirmation',
         N'A confirmation of each issue and each redemption of units of the firm''s managed fund for a Customer.', N'Customer', N'["event"]', 1);
