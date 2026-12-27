-- Fund pricing errors (docs/features/fund-pricing-errors.md §6).
-- A pricing error is the firm's record that the published unit price of one or more pricing days of a managed fund was wrong:
-- the net asset value each day should have had, the instructions dealt at its price, and one compensation line per account. The
-- published price never changes. One person proposes whether the error is material and another approves; the valuation run
-- applies a material one. A register line, a dealing settlement, a line of a fund valuation, a statement line and two kinds of
-- Transaction source come from it.
-- Forward only, no back-fill beyond the defaults: every row of pricing settings that exists gets a threshold of 0.30% and no
-- least compensation, and no fund has a pricing error before this script.
-- The applicator runs this script without a surrounding transaction. Statements that name a column added here run
-- inside EXEC, so each batch compiles before the column exists.

-- R4: the materiality threshold and the least compensation of a fund.
ALTER TABLE [UnitPricingSettings] ADD
    [PricingErrorThresholdPercent] decimal(5, 2) NOT NULL CONSTRAINT [DF_UnitPricingSettings_PricingErrorThresholdPercent] DEFAULT 0.30,
    [MinimumCompensationAmount] decimal(18, 4) NOT NULL CONSTRAINT [DF_UnitPricingSettings_MinimumCompensationAmount] DEFAULT 0;
EXEC(N'
ALTER TABLE [UnitPricingSettings] ADD CONSTRAINT [CK_UnitPricingSettings_PricingErrorThresholdPercent]
    CHECK ([PricingErrorThresholdPercent] > 0 AND [PricingErrorThresholdPercent] <= 100);
ALTER TABLE [UnitPricingSettings] ADD CONSTRAINT [CK_UnitPricingSettings_MinimumCompensationAmount] CHECK ([MinimumCompensationAmount] >= 0);
');

-- R9 to R25, R33: one row per error. Its figures are worked out with each write of a draft and do not move after it.
CREATE TABLE [PricingErrors] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [ManagedFundId] int NOT NULL,
    [Status] int NOT NULL,
    [Cause] nvarchar(2000) NOT NULL,
    [NoticeText] nvarchar(1000) NULL,
    [FoundOn] date NOT NULL,
    [FirstDay] date NOT NULL,
    [LastDay] date NOT NULL,
    [ReachesThreshold] bit NOT NULL,
    [Currency] char(3) NOT NULL,
    [MinimumCompensationAmount] decimal(18, 4) NOT NULL,
    [UnitDecimals] int NOT NULL,
    [FundLoss] decimal(18, 4) NOT NULL,
    [ManagementFeeExcess] decimal(18, 8) NOT NULL,
    [FirmPaymentAmount] decimal(18, 4) NOT NULL,
    [EnteredByUserId] int NOT NULL,
    [EnteredAt] datetimeoffset NOT NULL,
    [ProposedOutcome] int NULL,
    [OutcomeReason] nvarchar(500) NULL,
    [ProposedByUserId] int NULL,
    [ProposedAt] datetimeoffset NULL,
    [ApprovedByUserId] int NULL,
    [ApprovedAt] datetimeoffset NULL,
    [AppliedDay] date NULL,
    [AppliedAt] datetimeoffset NULL,
    [ValuationRunId] int NULL,
    [FirmPaymentReference] varchar(18) NOT NULL,
    [FirmPaymentStatus] int NOT NULL,
    [FirmPaymentReceivedAt] datetimeoffset NULL,
    [FirmPaymentTransactionId] int NULL,
    [CorrectedOn] date NULL,
    [PreventionSteps] nvarchar(2000) NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_PricingErrors] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_PricingErrors_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_PricingErrors_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [UQ_PricingErrors_TenantId_FirmPaymentReference] UNIQUE ([TenantId], [FirmPaymentReference]),
    CONSTRAINT [FK_PricingErrors_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_PricingErrors_ManagedFunds_TenantId_ManagedFundId]
        FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]),
    CONSTRAINT [FK_PricingErrors_Currencies_Currency] FOREIGN KEY ([Currency]) REFERENCES [Currencies] ([Code]),
    CONSTRAINT [FK_PricingErrors_ValuationRuns_TenantId_ValuationRunId]
        FOREIGN KEY ([TenantId], [ValuationRunId]) REFERENCES [ValuationRuns] ([TenantId], [Id]),
    CONSTRAINT [FK_PricingErrors_Transactions_TenantId_FirmPaymentTransactionId]
        FOREIGN KEY ([TenantId], [FirmPaymentTransactionId]) REFERENCES [Transactions] ([TenantId], [Id]),
    CONSTRAINT [FK_PricingErrors_Users_TenantId_EnteredByUserId]
        FOREIGN KEY ([TenantId], [EnteredByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_PricingErrors_Users_TenantId_ProposedByUserId]
        FOREIGN KEY ([TenantId], [ProposedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_PricingErrors_Users_TenantId_ApprovedByUserId]
        FOREIGN KEY ([TenantId], [ApprovedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    -- PricingErrorStatus: Draft 0, Proposed 1, Approved 2, Applied 3, NotMaterial 4.
    CONSTRAINT [CK_PricingErrors_Status] CHECK ([Status] BETWEEN 0 AND 4),
    CONSTRAINT [CK_PricingErrors_Days] CHECK ([LastDay] >= [FirstDay]),
    CONSTRAINT [CK_PricingErrors_FoundOn] CHECK ([FoundOn] >= [FirstDay]),
    CONSTRAINT [CK_PricingErrors_CorrectedOn] CHECK ([CorrectedOn] IS NULL OR [CorrectedOn] >= [FirstDay]),
    CONSTRAINT [CK_PricingErrors_MinimumCompensationAmount] CHECK ([MinimumCompensationAmount] >= 0),
    CONSTRAINT [CK_PricingErrors_UnitDecimals] CHECK ([UnitDecimals] BETWEEN 0 AND 8),
    CONSTRAINT [CK_PricingErrors_FundLoss] CHECK ([FundLoss] >= 0),
    CONSTRAINT [CK_PricingErrors_ManagementFeeExcess] CHECK ([ManagementFeeExcess] >= 0),
    CONSTRAINT [CK_PricingErrors_FirmPaymentAmount] CHECK ([FirmPaymentAmount] >= 0),
    -- R21: PricingErrorOutcome Material 0, NotMaterial 1; the proposal is whole, and a draft has none.
    CONSTRAINT [CK_PricingErrors_ProposedOutcome] CHECK ([ProposedOutcome] IS NULL OR [ProposedOutcome] BETWEEN 0 AND 1),
    CONSTRAINT [CK_PricingErrors_Proposal] CHECK (
        ([Status] = 0 AND [ProposedOutcome] IS NULL AND [OutcomeReason] IS NULL AND [ProposedByUserId] IS NULL AND [ProposedAt] IS NULL)
        OR ([Status] <> 0 AND [ProposedOutcome] IS NOT NULL AND [OutcomeReason] IS NOT NULL AND [ProposedByUserId] IS NOT NULL
            AND [ProposedAt] IS NOT NULL)),
    CONSTRAINT [CK_PricingErrors_NoticeText] CHECK ([ProposedOutcome] IS NULL OR [ProposedOutcome] <> 0 OR [NoticeText] IS NOT NULL),
    CONSTRAINT [CK_PricingErrors_Approval] CHECK (
        ([Status] IN (2, 3, 4) AND [ApprovedByUserId] IS NOT NULL AND [ApprovedAt] IS NOT NULL)
        OR ([Status] NOT IN (2, 3, 4) AND [ApprovedByUserId] IS NULL AND [ApprovedAt] IS NULL)),
    -- R22: four eyes.
    CONSTRAINT [CK_PricingErrors_TwoPeople] CHECK ([ApprovedByUserId] IS NULL OR [ApprovedByUserId] <> [ProposedByUserId]),
    CONSTRAINT [CK_PricingErrors_Outcome] CHECK (
        [Status] IN (0, 1) OR ([Status] IN (2, 3) AND [ProposedOutcome] = 0) OR ([Status] = 4 AND [ProposedOutcome] = 1)),
    CONSTRAINT [CK_PricingErrors_Applied] CHECK (
        ([Status] = 3 AND [AppliedDay] IS NOT NULL AND [AppliedAt] IS NOT NULL AND [ValuationRunId] IS NOT NULL)
        OR ([Status] <> 3 AND [AppliedDay] IS NULL AND [AppliedAt] IS NULL AND [ValuationRunId] IS NULL)),
    -- R33: FirmPaymentStatus None 0, AwaitingReceipt 1, Received 2.
    CONSTRAINT [CK_PricingErrors_FirmPaymentStatus] CHECK ([FirmPaymentStatus] BETWEEN 0 AND 2),
    CONSTRAINT [CK_PricingErrors_FirmPayment] CHECK ([FirmPaymentStatus] = 0 OR ([Status] = 3 AND [FirmPaymentAmount] > 0)),
    CONSTRAINT [CK_PricingErrors_FirmPaymentReceived] CHECK (
        ([FirmPaymentStatus] = 2 AND [FirmPaymentReceivedAt] IS NOT NULL AND [FirmPaymentTransactionId] IS NOT NULL)
        OR ([FirmPaymentStatus] <> 2 AND [FirmPaymentReceivedAt] IS NULL AND [FirmPaymentTransactionId] IS NULL))
);

CREATE INDEX [IX_PricingErrors_ManagedFundId_Status_LastDay] ON [PricingErrors] ([ManagedFundId], [Status], [LastDay]);

-- R10, R11, R19: the days, each with the price that was published and the one it should have had.
CREATE TABLE [PricingErrorDays] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [PricingErrorId] int NOT NULL,
    [UnitPriceId] int NOT NULL,
    [PriceDate] date NOT NULL,
    [PublishedPrice] decimal(18, 8) NOT NULL,
    [Basis] int NOT NULL,
    [PricedNetAssetValue] decimal(18, 4) NOT NULL,
    [UnitsOnIssue] decimal(18, 8) NOT NULL,
    [PriceDecimals] int NOT NULL,
    [CorrectNetAssetValue] decimal(18, 4) NOT NULL,
    [CorrectPrice] decimal(18, 8) NOT NULL,
    [ErrorPercent] decimal(9, 2) NOT NULL,
    [ThresholdPercent] decimal(5, 2) NOT NULL,
    [ReachesThreshold] bit NOT NULL,
    [ManagementFeeExcess] decimal(18, 8) NOT NULL,
    [Live] bit NOT NULL,
    CONSTRAINT [PK_PricingErrorDays] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_PricingErrorDays_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [UQ_PricingErrorDays_PricingErrorId_PriceDate] UNIQUE ([PricingErrorId], [PriceDate]),
    CONSTRAINT [FK_PricingErrorDays_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_PricingErrorDays_PricingErrors_TenantId_PricingErrorId]
        FOREIGN KEY ([TenantId], [PricingErrorId]) REFERENCES [PricingErrors] ([TenantId], [Id]),
    CONSTRAINT [FK_PricingErrorDays_UnitPrices_TenantId_UnitPriceId]
        FOREIGN KEY ([TenantId], [UnitPriceId]) REFERENCES [UnitPrices] ([TenantId], [Id]),
    CONSTRAINT [CK_PricingErrorDays_PublishedPrice] CHECK ([PublishedPrice] > 0),
    -- UnitPriceBasis NetAssetValue 1, StatedValue 2: nothing was divided for a launch price.
    CONSTRAINT [CK_PricingErrorDays_Basis] CHECK ([Basis] BETWEEN 1 AND 2),
    CONSTRAINT [CK_PricingErrorDays_UnitsOnIssue] CHECK ([UnitsOnIssue] > 0),
    CONSTRAINT [CK_PricingErrorDays_PriceDecimals] CHECK ([PriceDecimals] BETWEEN 0 AND 8),
    CONSTRAINT [CK_PricingErrorDays_CorrectNetAssetValue] CHECK ([CorrectNetAssetValue] > 0),
    CONSTRAINT [CK_PricingErrorDays_CorrectPrice] CHECK ([CorrectPrice] > 0 AND [CorrectPrice] <> [PublishedPrice]),
    CONSTRAINT [CK_PricingErrorDays_ThresholdPercent] CHECK ([ThresholdPercent] > 0 AND [ThresholdPercent] <= 100),
    CONSTRAINT [CK_PricingErrorDays_ManagementFeeExcess] CHECK ([ManagementFeeExcess] >= 0)
);

-- R10: a unit price is a day of one error that counts. The days of one that is not material are free again.
CREATE UNIQUE INDEX [UX_PricingErrorDays_UnitPriceId_Live] ON [PricingErrorDays] ([UnitPriceId]) WHERE [Live] = 1;

-- R17, R18, R26 to R29: one row per account with a deal of the error.
CREATE TABLE [PricingErrorCompensationLines] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [PricingErrorId] int NOT NULL,
    [AccountId] int NOT NULL,
    [Position] int NOT NULL,
    [LossUnits] decimal(28, 12) NOT NULL,
    [Loss] decimal(18, 4) NOT NULL,
    [Units] decimal(18, 8) NULL,
    [Amount] decimal(18, 4) NULL,
    [BelowMinimum] bit NOT NULL,
    [Remedy] int NULL,
    [TransactionId] int NULL,
    [UnitRegisterLineId] bigint NULL,
    [DealingSettlementId] int NULL,
    [AppliedAt] datetimeoffset NULL,
    [PaidOutsideOn] date NULL,
    [PaidOutsideNote] nvarchar(500) NULL,
    [PaidOutsideByUserId] int NULL,
    [PaidOutsideAt] datetimeoffset NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_PricingErrorCompensationLines] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_PricingErrorCompensationLines_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_PricingErrorCompensationLines_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [UQ_PricingErrorCompensationLines_PricingErrorId_AccountId] UNIQUE ([PricingErrorId], [AccountId]),
    CONSTRAINT [FK_PricingErrorCompensationLines_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_PricingErrorCompensationLines_PricingErrors_TenantId_PricingErrorId]
        FOREIGN KEY ([TenantId], [PricingErrorId]) REFERENCES [PricingErrors] ([TenantId], [Id]),
    CONSTRAINT [FK_PricingErrorCompensationLines_Accounts_TenantId_AccountId]
        FOREIGN KEY ([TenantId], [AccountId]) REFERENCES [Accounts] ([TenantId], [Id]),
    CONSTRAINT [FK_PricingErrorCompensationLines_Transactions_TenantId_TransactionId]
        FOREIGN KEY ([TenantId], [TransactionId]) REFERENCES [Transactions] ([TenantId], [Id]),
    CONSTRAINT [FK_PricingErrorCompensationLines_UnitRegisterLines_UnitRegisterLineId]
        FOREIGN KEY ([UnitRegisterLineId]) REFERENCES [UnitRegisterLines] ([Id]),
    CONSTRAINT [FK_PricingErrorCompensationLines_DealingSettlements_TenantId_DealingSettlementId]
        FOREIGN KEY ([TenantId], [DealingSettlementId]) REFERENCES [DealingSettlements] ([TenantId], [Id]),
    CONSTRAINT [FK_PricingErrorCompensationLines_Users_TenantId_PaidOutsideByUserId]
        FOREIGN KEY ([TenantId], [PaidOutsideByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    -- CompensationPosition: Disadvantaged 0, Advantaged 1, Unaffected 2.
    CONSTRAINT [CK_PricingErrorCompensationLines_Position] CHECK ([Position] BETWEEN 0 AND 2),
    CONSTRAINT [CK_PricingErrorCompensationLines_Loss] CHECK (
        ([Position] = 0 AND [Loss] > 0) OR ([Position] = 1 AND [Loss] < 0) OR ([Position] = 2 AND [Loss] = 0)),
    CONSTRAINT [CK_PricingErrorCompensationLines_Owed] CHECK (
        ([Position] = 0 AND [Units] IS NOT NULL AND [Amount] IS NOT NULL) OR ([Position] <> 0 AND [Units] IS NULL AND [Amount] IS NULL)),
    CONSTRAINT [CK_PricingErrorCompensationLines_Units] CHECK ([Units] IS NULL OR [Units] >= 0),
    CONSTRAINT [CK_PricingErrorCompensationLines_BelowMinimum] CHECK ([BelowMinimum] = 0 OR [Position] = 0),
    -- R26: CompensationRemedy Units 0, Payment 1, OutsidePlatform 2, only for an account that is owed something.
    CONSTRAINT [CK_PricingErrorCompensationLines_Remedy] CHECK (
        [Remedy] IS NULL OR ([Remedy] BETWEEN 0 AND 2 AND [Position] = 0 AND [BelowMinimum] = 0)),
    CONSTRAINT [CK_PricingErrorCompensationLines_Transaction] CHECK (
        ([Remedy] IS NOT NULL AND [Remedy] IN (0, 1) AND [TransactionId] IS NOT NULL)
        OR (([Remedy] IS NULL OR [Remedy] NOT IN (0, 1)) AND [TransactionId] IS NULL)),
    CONSTRAINT [CK_PricingErrorCompensationLines_UnitRegisterLine] CHECK (
        ([Remedy] IS NOT NULL AND [Remedy] = 0 AND [UnitRegisterLineId] IS NOT NULL)
        OR (([Remedy] IS NULL OR [Remedy] <> 0) AND [UnitRegisterLineId] IS NULL)),
    CONSTRAINT [CK_PricingErrorCompensationLines_DealingSettlement] CHECK (
        [DealingSettlementId] IS NULL OR ([Remedy] IS NOT NULL AND [Remedy] = 1)),
    CONSTRAINT [CK_PricingErrorCompensationLines_AppliedAt] CHECK (
        ([Remedy] IS NULL AND [AppliedAt] IS NULL) OR ([Remedy] IS NOT NULL AND [AppliedAt] IS NOT NULL)),
    -- R29: the payment that the firm made by itself, whole or not at all.
    CONSTRAINT [CK_PricingErrorCompensationLines_PaidOutside] CHECK (
        ([PaidOutsideOn] IS NULL AND [PaidOutsideNote] IS NULL AND [PaidOutsideByUserId] IS NULL AND [PaidOutsideAt] IS NULL)
        OR ([Remedy] IS NOT NULL AND [Remedy] = 2 AND [PaidOutsideOn] IS NOT NULL AND [PaidOutsideNote] IS NOT NULL
            AND [PaidOutsideByUserId] IS NOT NULL AND [PaidOutsideAt] IS NOT NULL))
);

CREATE INDEX [IX_PricingErrorCompensationLines_DealingSettlementId] ON [PricingErrorCompensationLines] ([DealingSettlementId])
    WHERE [DealingSettlementId] IS NOT NULL;

-- R14 to R16: the instructions that were dealt at the price of a day, as dealt and at the correct price.
CREATE TABLE [PricingErrorDeals] (
    [Id] bigint NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [PricingErrorId] int NOT NULL,
    [PricingErrorDayId] int NOT NULL,
    [DealingInstructionId] int NOT NULL,
    [CompensationLineId] int NOT NULL,
    [HeldBefore] decimal(18, 8) NOT NULL,
    [Units] decimal(18, 8) NOT NULL,
    [Amount] decimal(18, 4) NOT NULL,
    [CorrectUnits] decimal(18, 8) NOT NULL,
    [CorrectAmount] decimal(18, 4) NOT NULL,
    [UnitsShort] decimal(18, 8) NOT NULL,
    [CashShort] decimal(18, 4) NOT NULL,
    [LossUnits] decimal(28, 12) NOT NULL,
    [Loss] decimal(18, 4) NOT NULL,
    CONSTRAINT [PK_PricingErrorDeals] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_PricingErrorDeals_PricingErrorId_DealingInstructionId] UNIQUE ([PricingErrorId], [DealingInstructionId]),
    CONSTRAINT [FK_PricingErrorDeals_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_PricingErrorDeals_PricingErrors_TenantId_PricingErrorId]
        FOREIGN KEY ([TenantId], [PricingErrorId]) REFERENCES [PricingErrors] ([TenantId], [Id]),
    CONSTRAINT [FK_PricingErrorDeals_PricingErrorDays_TenantId_PricingErrorDayId]
        FOREIGN KEY ([TenantId], [PricingErrorDayId]) REFERENCES [PricingErrorDays] ([TenantId], [Id]),
    CONSTRAINT [FK_PricingErrorDeals_DealingInstructions_TenantId_DealingInstructionId]
        FOREIGN KEY ([TenantId], [DealingInstructionId]) REFERENCES [DealingInstructions] ([TenantId], [Id]),
    CONSTRAINT [FK_PricingErrorDeals_PricingErrorCompensationLines_TenantId_CompensationLineId]
        FOREIGN KEY ([TenantId], [CompensationLineId]) REFERENCES [PricingErrorCompensationLines] ([TenantId], [Id])
);

CREATE INDEX [IX_PricingErrorDeals_CompensationLineId] ON [PricingErrorDeals] ([CompensationLineId]);

-- R27: UnitRegisterLineReason PricingErrorCompensation (2) issues units, and names a compensation line in the place of an
-- instruction.
ALTER TABLE [UnitRegisterLines] ADD [PricingErrorCompensationLineId] int NULL;
ALTER TABLE [UnitRegisterLines] DROP CONSTRAINT [CK_UnitRegisterLines_Reason];
ALTER TABLE [UnitRegisterLines] DROP CONSTRAINT [CK_UnitRegisterLines_Instruction];
ALTER TABLE [UnitRegisterLines] ADD CONSTRAINT [CK_UnitRegisterLines_Reason] CHECK ([Reason] BETWEEN 0 AND 2);
EXEC(N'
ALTER TABLE [UnitRegisterLines] ADD CONSTRAINT [FK_UnitRegisterLines_PricingErrorCompensationLines_TenantId_PricingErrorCompensationLineId]
    FOREIGN KEY ([TenantId], [PricingErrorCompensationLineId]) REFERENCES [PricingErrorCompensationLines] ([TenantId], [Id]);
ALTER TABLE [UnitRegisterLines] ADD CONSTRAINT [CK_UnitRegisterLines_Instruction] CHECK (
    ([Reason] IN (0, 1) AND [DealingInstructionId] IS NOT NULL AND [PricingErrorCompensationLineId] IS NULL)
    OR ([Reason] = 2 AND [Kind] = 0 AND [DealingInstructionId] IS NULL AND [PricingErrorCompensationLineId] IS NOT NULL));
CREATE UNIQUE INDEX [UX_UnitRegisterLines_PricingErrorCompensationLineId] ON [UnitRegisterLines] ([PricingErrorCompensationLineId])
    WHERE [PricingErrorCompensationLineId] IS NOT NULL;
');

-- R28, R30, R33: Transaction type UnitCompensation (21); source kinds PricingErrorCompensation (16), with the PublicId of the
-- compensation line, and PricingErrorPayment (17), with that of the error.
ALTER TABLE [Transactions] DROP CONSTRAINT [CK_Transactions_Type];
ALTER TABLE [Transactions] ADD CONSTRAINT [CK_Transactions_Type] CHECK ([Type] BETWEEN 0 AND 21);
ALTER TABLE [Transactions] DROP CONSTRAINT [CK_Transactions_SourceKind];
ALTER TABLE [Transactions] DROP CONSTRAINT [CK_Transactions_SourcePublicId];
ALTER TABLE [Transactions] ADD CONSTRAINT [CK_Transactions_SourceKind] CHECK ([SourceKind] BETWEEN 0 AND 17);
ALTER TABLE [Transactions] ADD CONSTRAINT [CK_Transactions_SourcePublicId] CHECK (
    ([SourceKind] IN (0, 1) AND [SourcePublicId] IS NULL)
    OR ([SourceKind] BETWEEN 2 AND 17 AND [SourcePublicId] IS NOT NULL));

-- R32: DealingDirection Compensation (2), which the fund pays, so it may await cash as a settlement of redemptions does.
ALTER TABLE [DealingSettlements] DROP CONSTRAINT [CK_DealingSettlements_Direction];
ALTER TABLE [DealingSettlements] DROP CONSTRAINT [CK_DealingSettlements_AwaitingCash];
ALTER TABLE [DealingSettlements] ADD CONSTRAINT [CK_DealingSettlements_Direction] CHECK ([Direction] BETWEEN 0 AND 2);
ALTER TABLE [DealingSettlements] ADD CONSTRAINT [CK_DealingSettlements_AwaitingCash] CHECK ([Status] <> 0 OR [Direction] IN (1, 2));

-- R34: line kinds CompensationReceivable (6), which names a pricing error, and CompensationPayable (7), which names a dealing
-- settlement; both are on the account of the fund.
ALTER TABLE [FundValuationLines] ADD [PricingErrorId] int NULL;
ALTER TABLE [FundValuationLines] DROP CONSTRAINT [CK_FundValuationLines_Kind];
ALTER TABLE [FundValuationLines] DROP CONSTRAINT [CK_FundValuationLines_Source];
ALTER TABLE [FundValuationLines] ADD CONSTRAINT [CK_FundValuationLines_Kind] CHECK ([Kind] BETWEEN 0 AND 7);
EXEC(N'
ALTER TABLE [FundValuationLines] ADD CONSTRAINT [CK_FundValuationLines_Source] CHECK (
    ([Kind] = 0 AND [StoredValuationId] IS NOT NULL AND [CorporateActionEntitlementId] IS NULL AND [DealingSettlementId] IS NULL
        AND [FundExpenseId] IS NULL AND [PricingErrorId] IS NULL)
    OR ([Kind] = 1 AND [StoredValuationId] IS NULL AND [CorporateActionEntitlementId] IS NOT NULL AND [DealingSettlementId] IS NULL
        AND [FundExpenseId] IS NULL AND [PricingErrorId] IS NULL)
    OR ([Kind] IN (2, 3, 7) AND [StoredValuationId] IS NULL AND [CorporateActionEntitlementId] IS NULL
        AND [DealingSettlementId] IS NOT NULL AND [FundExpenseId] IS NULL AND [PricingErrorId] IS NULL)
    OR ([Kind] = 4 AND [StoredValuationId] IS NULL AND [CorporateActionEntitlementId] IS NULL AND [DealingSettlementId] IS NULL
        AND [FundExpenseId] IS NULL AND [PricingErrorId] IS NULL)
    OR ([Kind] = 5 AND [StoredValuationId] IS NULL AND [CorporateActionEntitlementId] IS NULL AND [DealingSettlementId] IS NULL
        AND [FundExpenseId] IS NOT NULL AND [PricingErrorId] IS NULL)
    OR ([Kind] = 6 AND [StoredValuationId] IS NULL AND [CorporateActionEntitlementId] IS NULL AND [DealingSettlementId] IS NULL
        AND [FundExpenseId] IS NULL AND [PricingErrorId] IS NOT NULL));
ALTER TABLE [FundValuationLines] ADD CONSTRAINT [FK_FundValuationLines_PricingErrors_TenantId_PricingErrorId]
    FOREIGN KEY ([TenantId], [PricingErrorId]) REFERENCES [PricingErrors] ([TenantId], [Id]);
CREATE UNIQUE INDEX [UX_FundValuationLines_FundValuationId_PricingErrorId]
    ON [FundValuationLines] ([FundValuationId], [PricingErrorId]) WHERE [PricingErrorId] IS NOT NULL;
');

-- R33: match method PricingErrorPayment (11). The credit line of the firm's payment names the error alone, which names the
-- Transaction.
ALTER TABLE [BankStatementLines] ADD [PricingErrorId] int NULL;
ALTER TABLE [BankStatementLines] DROP CONSTRAINT [CK_BankStatementLines_MatchMethod];
ALTER TABLE [BankStatementLines] DROP CONSTRAINT [CK_BankStatementLines_Match];
ALTER TABLE [BankStatementLines] ADD CONSTRAINT [CK_BankStatementLines_MatchMethod] CHECK ([MatchMethod] BETWEEN 0 AND 11);
EXEC(N'
ALTER TABLE [BankStatementLines] ADD CONSTRAINT [FK_BankStatementLines_PricingErrors_TenantId_PricingErrorId]
    FOREIGN KEY ([TenantId], [PricingErrorId]) REFERENCES [PricingErrors] ([TenantId], [Id]);
ALTER TABLE [BankStatementLines] ADD CONSTRAINT [CK_BankStatementLines_Match] CHECK (
    ([Status] = 1 AND [MatchMethod] IS NOT NULL AND [MatchedAt] IS NOT NULL AND [PricingErrorId] IS NOT NULL AND [MatchMethod] = 11
        AND [MatchedAccountId] IS NULL AND [MatchedTransactionId] IS NULL AND [RelatedLineId] IS NULL AND [TradeSettlementId] IS NULL
        AND [MigrationBatchId] IS NULL AND [CorporateActionId] IS NULL AND [DealingSettlementId] IS NULL AND [FundChargePaymentId] IS NULL)
    OR ([Status] = 1 AND [MatchMethod] IS NOT NULL AND [MatchedAt] IS NOT NULL AND [PricingErrorId] IS NULL AND [MatchMethod] <> 11
        AND (([MatchedAccountId] IS NOT NULL AND [MatchedTransactionId] IS NOT NULL AND [TradeSettlementId] IS NULL
                AND [MigrationBatchId] IS NULL AND [CorporateActionId] IS NULL AND [DealingSettlementId] IS NULL
                AND (([FundChargePaymentId] IS NULL AND [MatchMethod] <> 10)
                    OR ([FundChargePaymentId] IS NOT NULL AND [MatchMethod] IN (3, 10))))
            OR ([FundChargePaymentId] IS NULL AND [MatchMethod] <> 10
                AND (([MatchedAccountId] IS NULL AND [MatchedTransactionId] IS NULL AND [RelatedLineId] IS NOT NULL
                        AND [TradeSettlementId] IS NULL AND [MigrationBatchId] IS NULL AND [CorporateActionId] IS NULL
                        AND [DealingSettlementId] IS NULL)
                    OR ([MatchedAccountId] IS NULL AND [MatchedTransactionId] IS NULL AND [TradeSettlementId] IS NOT NULL
                        AND [MigrationBatchId] IS NULL AND [CorporateActionId] IS NULL AND [DealingSettlementId] IS NULL)
                    OR ([MatchedAccountId] IS NULL AND [MatchedTransactionId] IS NULL AND [TradeSettlementId] IS NULL
                        AND [MigrationBatchId] IS NOT NULL AND [CorporateActionId] IS NULL AND [DealingSettlementId] IS NULL)
                    OR ([MatchedAccountId] IS NULL AND [MatchedTransactionId] IS NULL AND [TradeSettlementId] IS NULL
                        AND [MigrationBatchId] IS NULL AND [CorporateActionId] IS NOT NULL AND [DealingSettlementId] IS NULL)
                    OR ([MatchedAccountId] IS NULL AND [MatchedTransactionId] IS NULL AND [TradeSettlementId] IS NULL
                        AND [MigrationBatchId] IS NULL AND [CorporateActionId] IS NULL AND [DealingSettlementId] IS NOT NULL)))))
    OR ([Status] <> 1 AND [MatchedAccountId] IS NULL AND [MatchedTransactionId] IS NULL
        AND [MatchMethod] IS NULL AND [MatchedAt] IS NULL AND [TradeSettlementId] IS NULL AND [MigrationBatchId] IS NULL
        AND [CorporateActionId] IS NULL AND [DealingSettlementId] IS NULL AND [FundChargePaymentId] IS NULL AND [PricingErrorId] IS NULL));
CREATE INDEX [IX_BankStatementLines_PricingErrorId] ON [BankStatementLines] ([PricingErrorId]) WHERE [PricingErrorId] IS NOT NULL;
');

-- R31: the pricing errors that a run applied.
ALTER TABLE [ValuationRuns] ADD [PricingErrorsApplied] int NOT NULL CONSTRAINT [DF_ValuationRuns_PricingErrorsApplied] DEFAULT 0;
EXEC(N'
ALTER TABLE [ValuationRuns] ADD CONSTRAINT [CK_ValuationRuns_PricingErrorsApplied] CHECK ([PricingErrorsApplied] >= 0);
');

-- R37, R39: a notice made by an event only, and a report that a person asks for. Granted to nobody: a SystemAdmin grants each to
-- a Tenant.
IF NOT EXISTS (SELECT 1 FROM [Reports] WHERE [Code] = N'customer-pricing-error-notice')
    INSERT INTO [Reports] ([PublicId], [Code], [Name], [Function], [Scope], [AllowedTriggers], [IsActive]) VALUES
        ('70938645-6afd-4381-b5cb-5844f6a2d5b5', N'customer-pricing-error-notice', N'Pricing Error Notice',
         N'A notice to a Customer of a pricing error of the firm''s managed fund, with what was done to put it right.', N'Customer', N'["event"]', 1);
IF NOT EXISTS (SELECT 1 FROM [Reports] WHERE [Code] = N'pricing-error-report')
    INSERT INTO [Reports] ([PublicId], [Code], [Name], [Function], [Scope], [AllowedTriggers], [IsActive]) VALUES
        ('259619e7-bf90-40ae-be83-931f0a9a27fb', N'pricing-error-report', N'Pricing Error Report',
         N'One pricing error of a managed fund of the firm: its cause, its size, who was affected and what was done.', N'Tenant', N'["manual"]', 1);
