-- Fund tax (docs/features/fund-tax.md §6).
-- A Customer tells the firm a rate for the income of a multi-rate PIE. The valuation run shares the income of each day of a
-- managed fund among the accounts that held units at the end of the day before, works out the tax of each account for a quarter,
-- and applies it on a pricing day: units are cancelled for it, or issued for a credit. The fund then owes Inland Revenue the sum
-- until a person records the bank's line that paid it. A register line, a line of a fund valuation, a statement line, a deal of a
-- pricing error and two kinds of Transaction source come from it.
-- Forward only, no back-fill beyond the defaults: no fund has an attribution before this script, every deal of a pricing error that
-- exists is an instruction, and the four counts of an existing run are 0.
-- The applicator runs this script without a surrounding transaction. Statements that name a column added here run
-- inside EXEC, so each batch compiles before the column exists.

-- R9: the last UTC day whose income is attributed; null before the first, and never after the last day of income.
ALTER TABLE [ManagedFunds] ADD [AttributedThrough] date NULL;
EXEC(N'
ALTER TABLE [ManagedFunds] ADD CONSTRAINT [CK_ManagedFunds_AttributedThrough]
    CHECK ([AttributedThrough] IS NULL OR ([IncomeThrough] IS NOT NULL AND [AttributedThrough] <= [IncomeThrough]));
');

-- R26: the days a run attributed, the quarters it worked out, those of them that are held, and the tax lines it applied.
ALTER TABLE [ValuationRuns] ADD
    [FundAttributionDays] int NOT NULL CONSTRAINT [DF_ValuationRuns_FundAttributionDays] DEFAULT 0,
    [FundTaxQuartersWorkedOut] int NOT NULL CONSTRAINT [DF_ValuationRuns_FundTaxQuartersWorkedOut] DEFAULT 0,
    [FundTaxQuartersHeld] int NOT NULL CONSTRAINT [DF_ValuationRuns_FundTaxQuartersHeld] DEFAULT 0,
    [FundTaxLinesApplied] int NOT NULL CONSTRAINT [DF_ValuationRuns_FundTaxLinesApplied] DEFAULT 0;
EXEC(N'
ALTER TABLE [ValuationRuns] ADD CONSTRAINT [CK_ValuationRuns_FundTaxCounts]
    CHECK ([FundAttributionDays] >= 0 AND [FundTaxQuartersWorkedOut] >= 0 AND [FundTaxQuartersHeld] >= 0 AND [FundTaxLinesApplied] >= 0);
');

-- R4, R5: one row per notice, never changed.
CREATE TABLE [CustomerInvestorRateNotices] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [UserId] int NOT NULL,
    [RatePercent] decimal(4, 1) NOT NULL,
    [NotifiedOn] date NOT NULL,
    [RecordedByUserId] int NOT NULL,
    [RecordedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_CustomerInvestorRateNotices] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_CustomerInvestorRateNotices_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_CustomerInvestorRateNotices_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_CustomerInvestorRateNotices_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_CustomerInvestorRateNotices_Users_TenantId_UserId]
        FOREIGN KEY ([TenantId], [UserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_CustomerInvestorRateNotices_Users_TenantId_RecordedByUserId]
        FOREIGN KEY ([TenantId], [RecordedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [CK_CustomerInvestorRateNotices_RatePercent] CHECK ([RatePercent] IN (0, 10.5, 17.5, 28))
);

CREATE INDEX [IX_CustomerInvestorRateNotices_UserId_NotifiedOn_Id] ON [CustomerInvestorRateNotices] ([UserId], [NotifiedOn], [Id]);

-- R9 to R12: one row per fund income, never changed. In NZD.
CREATE TABLE [FundAttributions] (
    [Id] bigint NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [ManagedFundId] int NOT NULL,
    [AttributionDate] date NOT NULL,
    [TaxYear] int NOT NULL,
    [FundIncomeId] bigint NOT NULL,
    [UnitsOnIssue] decimal(18, 8) NOT NULL,
    [TaxableAmount] decimal(28, 8) NOT NULL,
    [AttributedAmount] decimal(28, 8) NOT NULL,
    [UnattributedAmount] decimal(28, 8) NOT NULL,
    [ImputationCredits] decimal(19, 2) NOT NULL,
    [ForeignTaxCredits] decimal(19, 2) NOT NULL,
    [Complete] bit NOT NULL,
    [LineCount] int NOT NULL,
    [ValuationRunId] int NOT NULL,
    [AttributedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_FundAttributions] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FundAttributions_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [UQ_FundAttributions_ManagedFundId_AttributionDate] UNIQUE ([ManagedFundId], [AttributionDate]),
    CONSTRAINT [UQ_FundAttributions_FundIncomeId] UNIQUE ([FundIncomeId]),
    CONSTRAINT [FK_FundAttributions_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FundAttributions_ManagedFunds_TenantId_ManagedFundId]
        FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]),
    CONSTRAINT [FK_FundAttributions_FundIncomes_TenantId_FundIncomeId]
        FOREIGN KEY ([TenantId], [FundIncomeId]) REFERENCES [FundIncomes] ([TenantId], [Id]),
    CONSTRAINT [FK_FundAttributions_ValuationRuns_TenantId_ValuationRunId]
        FOREIGN KEY ([TenantId], [ValuationRunId]) REFERENCES [ValuationRuns] ([TenantId], [Id]),
    CONSTRAINT [CK_FundAttributions_UnitsOnIssue] CHECK ([UnitsOnIssue] >= 0),
    CONSTRAINT [CK_FundAttributions_Amounts] CHECK ([TaxableAmount] = [AttributedAmount] + [UnattributedAmount])
);

CREATE INDEX [IX_FundAttributions_ManagedFundId_TaxYear_AttributionDate]
    ON [FundAttributions] ([ManagedFundId], [TaxYear], [AttributionDate]);

-- R10, R11: the share of each account that held units at the end of the day before.
CREATE TABLE [FundAttributionLines] (
    [Id] bigint NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [FundAttributionId] bigint NOT NULL,
    [AccountId] int NOT NULL,
    [Units] decimal(18, 8) NOT NULL,
    [Amount] decimal(28, 8) NOT NULL,
    [ImputationCredit] decimal(28, 8) NOT NULL,
    [ForeignTaxCredit] decimal(28, 8) NOT NULL,
    CONSTRAINT [PK_FundAttributionLines] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FundAttributionLines_FundAttributionId_AccountId] UNIQUE ([FundAttributionId], [AccountId]),
    CONSTRAINT [FK_FundAttributionLines_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FundAttributionLines_FundAttributions_TenantId_FundAttributionId]
        FOREIGN KEY ([TenantId], [FundAttributionId]) REFERENCES [FundAttributions] ([TenantId], [Id]),
    CONSTRAINT [FK_FundAttributionLines_Accounts_TenantId_AccountId]
        FOREIGN KEY ([TenantId], [AccountId]) REFERENCES [Accounts] ([TenantId], [Id]),
    CONSTRAINT [CK_FundAttributionLines_Units] CHECK ([Units] > 0)
);

CREATE INDEX [IX_FundAttributionLines_AccountId_FundAttributionId] ON [FundAttributionLines] ([AccountId], [FundAttributionId]);

-- R13 to R18, R24, R29: one row per fund and quarter. It changes with a release, with its application and with its payment.
CREATE TABLE [FundTaxQuarters] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [ManagedFundId] int NOT NULL,
    [TaxYear] int NOT NULL,
    [Quarter] tinyint NOT NULL,
    [FromDate] date NOT NULL,
    [ToDate] date NOT NULL,
    [Status] int NOT NULL,
    [Complete] bit NOT NULL,
    [ReleaseReason] nvarchar(500) NULL,
    [ReleasedByUserId] int NULL,
    [ReleasedAt] datetimeoffset NULL,
    [AttributedAmount] decimal(28, 8) NOT NULL,
    [AppliedDay] date NULL,
    [Price] decimal(18, 8) NULL,
    [AppliedAt] datetimeoffset NULL,
    [AppliedRunId] int NULL,
    [UnitsCancelled] decimal(18, 8) NULL,
    [UnitsIssued] decimal(18, 8) NULL,
    [TaxPayable] decimal(19, 2) NULL,
    [PaymentStatus] int NOT NULL,
    [PaymentStatementLineId] int NULL,
    [PaymentTransactionId] int NULL,
    [PaymentRecordedByUserId] int NULL,
    [PaymentRecordedAt] datetimeoffset NULL,
    [WorkedOutRunId] int NOT NULL,
    [WorkedOutAt] datetimeoffset NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_FundTaxQuarters] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FundTaxQuarters_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_FundTaxQuarters_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [UQ_FundTaxQuarters_ManagedFundId_TaxYear_Quarter] UNIQUE ([ManagedFundId], [TaxYear], [Quarter]),
    CONSTRAINT [FK_FundTaxQuarters_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FundTaxQuarters_ManagedFunds_TenantId_ManagedFundId]
        FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]),
    CONSTRAINT [FK_FundTaxQuarters_ValuationRuns_TenantId_WorkedOutRunId]
        FOREIGN KEY ([TenantId], [WorkedOutRunId]) REFERENCES [ValuationRuns] ([TenantId], [Id]),
    CONSTRAINT [FK_FundTaxQuarters_ValuationRuns_TenantId_AppliedRunId]
        FOREIGN KEY ([TenantId], [AppliedRunId]) REFERENCES [ValuationRuns] ([TenantId], [Id]),
    CONSTRAINT [FK_FundTaxQuarters_Users_TenantId_ReleasedByUserId]
        FOREIGN KEY ([TenantId], [ReleasedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_FundTaxQuarters_Users_TenantId_PaymentRecordedByUserId]
        FOREIGN KEY ([TenantId], [PaymentRecordedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_FundTaxQuarters_BankStatementLines_TenantId_PaymentStatementLineId]
        FOREIGN KEY ([TenantId], [PaymentStatementLineId]) REFERENCES [BankStatementLines] ([TenantId], [Id]),
    CONSTRAINT [FK_FundTaxQuarters_Transactions_TenantId_PaymentTransactionId]
        FOREIGN KEY ([TenantId], [PaymentTransactionId]) REFERENCES [Transactions] ([TenantId], [Id]),
    -- Quarter 1 is April to June, and quarter 4 January to March.
    CONSTRAINT [CK_FundTaxQuarters_Quarter] CHECK ([Quarter] BETWEEN 1 AND 4),
    CONSTRAINT [CK_FundTaxQuarters_Days] CHECK ([FromDate] <= [ToDate]),
    -- FundTaxQuarterStatus: Held 0, Ready 1, Applied 2.
    CONSTRAINT [CK_FundTaxQuarters_Status] CHECK ([Status] BETWEEN 0 AND 2),
    -- R18: only a quarter that is not complete is held, and it leaves that status by a release, which is whole.
    CONSTRAINT [CK_FundTaxQuarters_Release] CHECK (
        ([Complete] = 1 AND [Status] <> 0 AND [ReleaseReason] IS NULL AND [ReleasedByUserId] IS NULL AND [ReleasedAt] IS NULL)
        OR ([Complete] = 0 AND [Status] = 0 AND [ReleaseReason] IS NULL AND [ReleasedByUserId] IS NULL AND [ReleasedAt] IS NULL)
        OR ([Complete] = 0 AND [Status] <> 0 AND [ReleaseReason] IS NOT NULL AND [ReleasedByUserId] IS NOT NULL AND [ReleasedAt] IS NOT NULL)),
    -- R24: an applied quarter has every figure, and no other has one. A status outside the list is left to its own check.
    CONSTRAINT [CK_FundTaxQuarters_Applied] CHECK (
        ([Status] = 2 AND [AppliedDay] IS NOT NULL AND [Price] IS NOT NULL AND [AppliedAt] IS NOT NULL AND [AppliedRunId] IS NOT NULL
            AND [UnitsCancelled] IS NOT NULL AND [UnitsIssued] IS NOT NULL AND [TaxPayable] IS NOT NULL)
        OR ([Status] <> 2 AND [AppliedDay] IS NULL AND [Price] IS NULL AND [AppliedAt] IS NULL AND [AppliedRunId] IS NULL
            AND [UnitsCancelled] IS NULL AND [UnitsIssued] IS NULL AND [TaxPayable] IS NULL)),
    CONSTRAINT [CK_FundTaxQuarters_Price] CHECK ([Price] IS NULL OR [Price] > 0),
    CONSTRAINT [CK_FundTaxQuarters_Units] CHECK (
        ([UnitsCancelled] IS NULL OR [UnitsCancelled] >= 0) AND ([UnitsIssued] IS NULL OR [UnitsIssued] >= 0)),
    -- R24, R29: FundTaxPaymentStatus None 0, Due 1, Recorded 2. There is a payment if and only if an amount is owed one way or the
    -- other, and a recorded one names the bank's line, the entry and the person.
    CONSTRAINT [CK_FundTaxQuarters_Payment] CHECK (
        ([PaymentStatus] = 0 AND ([TaxPayable] IS NULL OR [TaxPayable] = 0) AND [PaymentStatementLineId] IS NULL
            AND [PaymentTransactionId] IS NULL AND [PaymentRecordedByUserId] IS NULL AND [PaymentRecordedAt] IS NULL)
        OR ([PaymentStatus] = 1 AND [TaxPayable] IS NOT NULL AND [TaxPayable] <> 0 AND [PaymentStatementLineId] IS NULL
            AND [PaymentTransactionId] IS NULL AND [PaymentRecordedByUserId] IS NULL AND [PaymentRecordedAt] IS NULL)
        OR ([PaymentStatus] = 2 AND [TaxPayable] IS NOT NULL AND [TaxPayable] <> 0 AND [PaymentStatementLineId] IS NOT NULL
            AND [PaymentTransactionId] IS NOT NULL AND [PaymentRecordedByUserId] IS NOT NULL AND [PaymentRecordedAt] IS NOT NULL))
);

-- R14 to R17, R20 to R22: one row per account that was attributed income in the quarter. Its outcome is set once.
CREATE TABLE [FundTaxLines] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [FundTaxQuarterId] int NOT NULL,
    [AccountId] int NOT NULL,
    [CustomerUserId] int NOT NULL,
    [AttributedAmount] decimal(28, 8) NOT NULL,
    [RatePercent] decimal(4, 1) NOT NULL,
    [RateBasis] int NOT NULL,
    [InvestorRateNoticeId] int NULL,
    [Tax] decimal(19, 2) NOT NULL,
    [ImputationCredits] decimal(19, 2) NOT NULL,
    [ImputationCreditsUsed] decimal(19, 2) NOT NULL,
    [ForeignTaxCredits] decimal(19, 2) NOT NULL,
    [ForeignTaxCreditsBroughtForward] decimal(19, 2) NOT NULL,
    [ForeignTaxCreditsUsed] decimal(19, 2) NOT NULL,
    [ForeignTaxCreditsCarriedForward] decimal(19, 2) NOT NULL,
    [ForeignTaxCreditsForfeited] decimal(19, 2) NOT NULL,
    [NetTax] decimal(19, 2) NOT NULL,
    [Outcome] int NULL,
    [AppliedRatePercent] decimal(4, 1) NULL,
    [Price] decimal(18, 8) NULL,
    [HeldBefore] decimal(18, 8) NULL,
    [Units] decimal(18, 8) NULL,
    [Amount] decimal(19, 2) NULL,
    [TransactionId] int NULL,
    [AppliedAt] datetimeoffset NULL,
    CONSTRAINT [PK_FundTaxLines] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FundTaxLines_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_FundTaxLines_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [UQ_FundTaxLines_FundTaxQuarterId_AccountId] UNIQUE ([FundTaxQuarterId], [AccountId]),
    CONSTRAINT [FK_FundTaxLines_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FundTaxLines_FundTaxQuarters_TenantId_FundTaxQuarterId]
        FOREIGN KEY ([TenantId], [FundTaxQuarterId]) REFERENCES [FundTaxQuarters] ([TenantId], [Id]),
    CONSTRAINT [FK_FundTaxLines_Accounts_TenantId_AccountId]
        FOREIGN KEY ([TenantId], [AccountId]) REFERENCES [Accounts] ([TenantId], [Id]),
    CONSTRAINT [FK_FundTaxLines_Users_TenantId_CustomerUserId]
        FOREIGN KEY ([TenantId], [CustomerUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_FundTaxLines_CustomerInvestorRateNotices_TenantId_InvestorRateNoticeId]
        FOREIGN KEY ([TenantId], [InvestorRateNoticeId]) REFERENCES [CustomerInvestorRateNotices] ([TenantId], [Id]),
    CONSTRAINT [FK_FundTaxLines_Transactions_TenantId_TransactionId]
        FOREIGN KEY ([TenantId], [TransactionId]) REFERENCES [Transactions] ([TenantId], [Id]),
    CONSTRAINT [CK_FundTaxLines_RatePercent] CHECK ([RatePercent] IN (0, 10.5, 17.5, 28)),
    -- InvestorRateBasis: Notified 0, NotNotified 1, NoIrdNumber 2, NonResident 3. Only a notified rate names its notice.
    CONSTRAINT [CK_FundTaxLines_RateBasis] CHECK ([RateBasis] BETWEEN 0 AND 3),
    CONSTRAINT [CK_FundTaxLines_InvestorRateNotice] CHECK (
        ([RateBasis] = 0 AND [InvestorRateNoticeId] IS NOT NULL) OR ([RateBasis] <> 0 AND [InvestorRateNoticeId] IS NULL)),
    -- FundTaxLineOutcome: UnitsCancelled 0, UnitsIssued 1, NothingToAdjust 2, ZeroRated 3, Exited 4.
    CONSTRAINT [CK_FundTaxLines_Outcome] CHECK ([Outcome] IS NULL OR [Outcome] BETWEEN 0 AND 4),
    CONSTRAINT [CK_FundTaxLines_Applied] CHECK (
        ([Outcome] IS NULL AND [AppliedRatePercent] IS NULL AND [Price] IS NULL AND [HeldBefore] IS NULL AND [Units] IS NULL
            AND [Amount] IS NULL AND [AppliedAt] IS NULL)
        OR ([Outcome] IS NOT NULL AND [AppliedRatePercent] IS NOT NULL AND [Price] IS NOT NULL AND [HeldBefore] IS NOT NULL
            AND [Units] IS NOT NULL AND [Amount] IS NOT NULL AND [AppliedAt] IS NOT NULL)),
    CONSTRAINT [CK_FundTaxLines_Units] CHECK ([Units] IS NULL OR [Units] >= 0),
    -- R23: units move by a Transaction, and nothing else has one.
    CONSTRAINT [CK_FundTaxLines_Transaction] CHECK (
        ([TransactionId] IS NOT NULL AND [Units] IS NOT NULL AND [Units] > 0)
        OR ([TransactionId] IS NULL AND ([Units] IS NULL OR [Units] <= 0)))
);

CREATE INDEX [IX_FundTaxLines_AccountId_FundTaxQuarterId] ON [FundTaxLines] ([AccountId], [FundTaxQuarterId]);

-- R23: UnitRegisterLineReason Tax (3) cancels units and TaxCredit (4) issues them; both name a tax line in the place of an
-- instruction.
ALTER TABLE [UnitRegisterLines] ADD [FundTaxLineId] int NULL;
ALTER TABLE [UnitRegisterLines] DROP CONSTRAINT [CK_UnitRegisterLines_Reason];
ALTER TABLE [UnitRegisterLines] DROP CONSTRAINT [CK_UnitRegisterLines_Instruction];
ALTER TABLE [UnitRegisterLines] ADD CONSTRAINT [CK_UnitRegisterLines_Reason] CHECK ([Reason] BETWEEN 0 AND 4);
EXEC(N'
ALTER TABLE [UnitRegisterLines] ADD CONSTRAINT [FK_UnitRegisterLines_FundTaxLines_TenantId_FundTaxLineId]
    FOREIGN KEY ([TenantId], [FundTaxLineId]) REFERENCES [FundTaxLines] ([TenantId], [Id]);
ALTER TABLE [UnitRegisterLines] ADD CONSTRAINT [CK_UnitRegisterLines_Instruction] CHECK (
    ([Reason] IN (0, 1) AND [DealingInstructionId] IS NOT NULL AND [PricingErrorCompensationLineId] IS NULL AND [FundTaxLineId] IS NULL)
    OR ([Reason] = 2 AND [Kind] = 0 AND [DealingInstructionId] IS NULL AND [PricingErrorCompensationLineId] IS NOT NULL
        AND [FundTaxLineId] IS NULL)
    OR ((([Reason] = 3 AND [Kind] = 1) OR ([Reason] = 4 AND [Kind] = 0)) AND [DealingInstructionId] IS NULL
        AND [PricingErrorCompensationLineId] IS NULL AND [FundTaxLineId] IS NOT NULL));
CREATE UNIQUE INDEX [UX_UnitRegisterLines_FundTaxLineId] ON [UnitRegisterLines] ([FundTaxLineId]) WHERE [FundTaxLineId] IS NOT NULL;
');

-- R23, R29: source kinds FundTax (18), with the PublicId of the tax line, and FundTaxPayment (19), with that of the quarter.
ALTER TABLE [Transactions] DROP CONSTRAINT [CK_Transactions_SourceKind];
ALTER TABLE [Transactions] DROP CONSTRAINT [CK_Transactions_SourcePublicId];
ALTER TABLE [Transactions] ADD CONSTRAINT [CK_Transactions_SourceKind] CHECK ([SourceKind] BETWEEN 0 AND 19);
ALTER TABLE [Transactions] ADD CONSTRAINT [CK_Transactions_SourcePublicId] CHECK (
    ([SourceKind] IN (0, 1) AND [SourcePublicId] IS NULL)
    OR ([SourceKind] BETWEEN 2 AND 19 AND [SourcePublicId] IS NOT NULL));

-- R27: line kinds TaxPayable (8) and TaxReceivable (9), which name a tax quarter; both are on the account of the fund.
ALTER TABLE [FundValuationLines] ADD [FundTaxQuarterId] int NULL;
ALTER TABLE [FundValuationLines] DROP CONSTRAINT [CK_FundValuationLines_Kind];
ALTER TABLE [FundValuationLines] DROP CONSTRAINT [CK_FundValuationLines_Source];
ALTER TABLE [FundValuationLines] ADD CONSTRAINT [CK_FundValuationLines_Kind] CHECK ([Kind] BETWEEN 0 AND 9);
EXEC(N'
ALTER TABLE [FundValuationLines] ADD CONSTRAINT [CK_FundValuationLines_Source] CHECK (
    ([FundTaxQuarterId] IS NULL
        AND (([Kind] = 0 AND [StoredValuationId] IS NOT NULL AND [CorporateActionEntitlementId] IS NULL AND [DealingSettlementId] IS NULL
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
                AND [FundExpenseId] IS NULL AND [PricingErrorId] IS NOT NULL)))
    OR ([Kind] IN (8, 9) AND [FundTaxQuarterId] IS NOT NULL AND [StoredValuationId] IS NULL AND [CorporateActionEntitlementId] IS NULL
        AND [DealingSettlementId] IS NULL AND [FundExpenseId] IS NULL AND [PricingErrorId] IS NULL));
ALTER TABLE [FundValuationLines] ADD CONSTRAINT [FK_FundValuationLines_FundTaxQuarters_TenantId_FundTaxQuarterId]
    FOREIGN KEY ([TenantId], [FundTaxQuarterId]) REFERENCES [FundTaxQuarters] ([TenantId], [Id]);
CREATE UNIQUE INDEX [UX_FundValuationLines_FundValuationId_FundTaxQuarterId]
    ON [FundValuationLines] ([FundValuationId], [FundTaxQuarterId]) WHERE [FundTaxQuarterId] IS NOT NULL;
');

-- R29: match method FundTaxPayment (12). The line of a payment, or of a refund, names the account, the Transaction and the quarter.
ALTER TABLE [BankStatementLines] ADD [FundTaxQuarterId] int NULL;
ALTER TABLE [BankStatementLines] DROP CONSTRAINT [CK_BankStatementLines_MatchMethod];
ALTER TABLE [BankStatementLines] DROP CONSTRAINT [CK_BankStatementLines_Match];
ALTER TABLE [BankStatementLines] ADD CONSTRAINT [CK_BankStatementLines_MatchMethod] CHECK ([MatchMethod] BETWEEN 0 AND 12);
EXEC(N'
ALTER TABLE [BankStatementLines] ADD CONSTRAINT [FK_BankStatementLines_FundTaxQuarters_TenantId_FundTaxQuarterId]
    FOREIGN KEY ([TenantId], [FundTaxQuarterId]) REFERENCES [FundTaxQuarters] ([TenantId], [Id]);
ALTER TABLE [BankStatementLines] ADD CONSTRAINT [CK_BankStatementLines_Match] CHECK (
    ([Status] = 1 AND [MatchMethod] IS NOT NULL AND [MatchedAt] IS NOT NULL AND [FundTaxQuarterId] IS NOT NULL AND [MatchMethod] = 12
        AND [MatchedAccountId] IS NOT NULL AND [MatchedTransactionId] IS NOT NULL AND [RelatedLineId] IS NULL AND [TradeSettlementId] IS NULL
        AND [MigrationBatchId] IS NULL AND [CorporateActionId] IS NULL AND [DealingSettlementId] IS NULL AND [FundChargePaymentId] IS NULL
        AND [PricingErrorId] IS NULL)
    OR ([Status] = 1 AND [MatchMethod] IS NOT NULL AND [MatchedAt] IS NOT NULL AND [FundTaxQuarterId] IS NULL AND [PricingErrorId] IS NOT NULL
        AND [MatchMethod] = 11
        AND [MatchedAccountId] IS NULL AND [MatchedTransactionId] IS NULL AND [RelatedLineId] IS NULL AND [TradeSettlementId] IS NULL
        AND [MigrationBatchId] IS NULL AND [CorporateActionId] IS NULL AND [DealingSettlementId] IS NULL AND [FundChargePaymentId] IS NULL)
    OR ([Status] = 1 AND [MatchMethod] IS NOT NULL AND [MatchedAt] IS NOT NULL AND [FundTaxQuarterId] IS NULL AND [PricingErrorId] IS NULL
        AND [MatchMethod] NOT IN (11, 12)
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
        AND [CorporateActionId] IS NULL AND [DealingSettlementId] IS NULL AND [FundChargePaymentId] IS NULL AND [PricingErrorId] IS NULL
        AND [FundTaxQuarterId] IS NULL));
CREATE INDEX [IX_BankStatementLines_FundTaxQuarterId] ON [BankStatementLines] ([FundTaxQuarterId]) WHERE [FundTaxQuarterId] IS NOT NULL;
');

-- R33: PricingErrorDealKind Instruction (0), TaxCancellation (1), TaxIssue (2). A deal names an instruction or a tax line, each once
-- in an error. A UNIQUE constraint takes two NULLs as equal, so the one on the instruction becomes a filtered index.
ALTER TABLE [PricingErrorDeals] DROP CONSTRAINT [UQ_PricingErrorDeals_PricingErrorId_DealingInstructionId];
ALTER TABLE [PricingErrorDeals] ALTER COLUMN [DealingInstructionId] int NULL;
ALTER TABLE [PricingErrorDeals] ADD
    [Kind] int NOT NULL CONSTRAINT [DF_PricingErrorDeals_Kind] DEFAULT 0,
    [FundTaxLineId] int NULL;
EXEC(N'
ALTER TABLE [PricingErrorDeals] ADD CONSTRAINT [FK_PricingErrorDeals_FundTaxLines_TenantId_FundTaxLineId]
    FOREIGN KEY ([TenantId], [FundTaxLineId]) REFERENCES [FundTaxLines] ([TenantId], [Id]);
ALTER TABLE [PricingErrorDeals] ADD CONSTRAINT [CK_PricingErrorDeals_Kind] CHECK ([Kind] BETWEEN 0 AND 2);
ALTER TABLE [PricingErrorDeals] ADD CONSTRAINT [CK_PricingErrorDeals_Source] CHECK (
    ([Kind] = 0 AND [DealingInstructionId] IS NOT NULL AND [FundTaxLineId] IS NULL)
    OR ([Kind] <> 0 AND [DealingInstructionId] IS NULL AND [FundTaxLineId] IS NOT NULL));
CREATE UNIQUE INDEX [UX_PricingErrorDeals_PricingErrorId_DealingInstructionId]
    ON [PricingErrorDeals] ([PricingErrorId], [DealingInstructionId]) WHERE [DealingInstructionId] IS NOT NULL;
CREATE UNIQUE INDEX [UX_PricingErrorDeals_PricingErrorId_FundTaxLineId]
    ON [PricingErrorDeals] ([PricingErrorId], [FundTaxLineId]) WHERE [FundTaxLineId] IS NOT NULL;
');
