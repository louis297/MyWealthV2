-- The payments of the tax of a fund (docs/features/fund-tax.md §6, R29, R46).
-- A line of the bank that paid Inland Revenue, or brought a refund, settles a part of a fund tax quarter, a whole one or several, and what it
-- moved beyond that is its difference, with a reason. A quarter keeps what was settled of it in the place of the one line, Transaction and
-- person it had, and a statement line names the payment in the place of the quarter.
-- Back-fill: a payment that was recorded before becomes a payment of one quarter with no difference. It has the PublicId of its quarter,
-- because its Transaction names that id as its source.
-- The applicator runs this script without a surrounding transaction. Statements that name a column added here run inside EXEC, so each
-- batch compiles before the column exists.

-- R29, R46: one row per line of the bank, never changed. An amount above 0 goes to Inland Revenue, and one below 0 comes from it.
CREATE TABLE [FundTaxPayments] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [ManagedFundId] int NOT NULL,
    [StatementLineId] int NOT NULL,
    [TransactionId] int NOT NULL,
    [Amount] decimal(19, 2) NOT NULL,
    [Difference] decimal(19, 2) NOT NULL,
    [DifferenceReason] nvarchar(200) NULL,
    [RecordedByUserId] int NOT NULL,
    [RecordedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_FundTaxPayments] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FundTaxPayments_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_FundTaxPayments_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [UQ_FundTaxPayments_StatementLineId] UNIQUE ([StatementLineId]),
    CONSTRAINT [UQ_FundTaxPayments_TransactionId] UNIQUE ([TransactionId]),
    CONSTRAINT [FK_FundTaxPayments_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FundTaxPayments_ManagedFunds_TenantId_ManagedFundId]
        FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]),
    CONSTRAINT [FK_FundTaxPayments_BankStatementLines_TenantId_StatementLineId]
        FOREIGN KEY ([TenantId], [StatementLineId]) REFERENCES [BankStatementLines] ([TenantId], [Id]),
    CONSTRAINT [FK_FundTaxPayments_Transactions_TenantId_TransactionId]
        FOREIGN KEY ([TenantId], [TransactionId]) REFERENCES [Transactions] ([TenantId], [Id]),
    CONSTRAINT [FK_FundTaxPayments_Users_TenantId_RecordedByUserId]
        FOREIGN KEY ([TenantId], [RecordedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [CK_FundTaxPayments_Amount] CHECK ([Amount] <> 0),
    CONSTRAINT [CK_FundTaxPayments_Reason] CHECK (
        ([Difference] = 0 AND [DifferenceReason] IS NULL) OR ([Difference] <> 0 AND [DifferenceReason] IS NOT NULL)),
    -- R46: what is settled without money of the bank raises the unit price.
    CONSTRAINT [CK_FundTaxPayments_Shortfall] CHECK ([Amount] < 0 OR [Difference] >= -1.00)
);

CREATE INDEX [IX_FundTaxPayments_ManagedFundId_Id] ON [FundTaxPayments] ([ManagedFundId], [Id]);

-- R29: what a payment settled of each quarter, with the sign of the tax of that quarter.
CREATE TABLE [FundTaxPaymentParts] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [FundTaxPaymentId] int NOT NULL,
    [FundTaxQuarterId] int NOT NULL,
    [Amount] decimal(19, 2) NOT NULL,
    CONSTRAINT [PK_FundTaxPaymentParts] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FundTaxPaymentParts_FundTaxPaymentId_FundTaxQuarterId] UNIQUE ([FundTaxPaymentId], [FundTaxQuarterId]),
    CONSTRAINT [FK_FundTaxPaymentParts_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FundTaxPaymentParts_FundTaxPayments_TenantId_FundTaxPaymentId]
        FOREIGN KEY ([TenantId], [FundTaxPaymentId]) REFERENCES [FundTaxPayments] ([TenantId], [Id]),
    CONSTRAINT [FK_FundTaxPaymentParts_FundTaxQuarters_TenantId_FundTaxQuarterId]
        FOREIGN KEY ([TenantId], [FundTaxQuarterId]) REFERENCES [FundTaxQuarters] ([TenantId], [Id]),
    CONSTRAINT [CK_FundTaxPaymentParts_Amount] CHECK ([Amount] <> 0)
);

CREATE INDEX [IX_FundTaxPaymentParts_FundTaxQuarterId] ON [FundTaxPaymentParts] ([FundTaxQuarterId]);

ALTER TABLE [FundTaxQuarters] ADD [PaidAmount] decimal(19, 2) NOT NULL CONSTRAINT [DF_FundTaxQuarters_PaidAmount] DEFAULT 0;
ALTER TABLE [BankStatementLines] ADD [FundTaxPaymentId] int NULL;

-- The payments recorded before: one quarter each, for its whole tax.
EXEC(N'
INSERT INTO [FundTaxPayments]
    ([PublicId], [TenantId], [ManagedFundId], [StatementLineId], [TransactionId], [Amount], [Difference], [DifferenceReason], [RecordedByUserId],
     [RecordedAt])
SELECT [PublicId], [TenantId], [ManagedFundId], [PaymentStatementLineId], [PaymentTransactionId], [TaxPayable], 0, NULL, [PaymentRecordedByUserId],
    [PaymentRecordedAt]
FROM [FundTaxQuarters]
WHERE [PaymentStatus] = 2
ORDER BY [Id];
INSERT INTO [FundTaxPaymentParts] ([TenantId], [FundTaxPaymentId], [FundTaxQuarterId], [Amount])
SELECT payment.[TenantId], payment.[Id], quarter.[Id], payment.[Amount]
FROM [FundTaxPayments] payment
JOIN [FundTaxQuarters] quarter ON quarter.[PublicId] = payment.[PublicId]
ORDER BY payment.[Id];
UPDATE line
SET [FundTaxPaymentId] = payment.[Id]
FROM [BankStatementLines] line
JOIN [FundTaxPayments] payment ON payment.[StatementLineId] = line.[Id];
UPDATE [FundTaxQuarters] SET [PaidAmount] = [TaxPayable] WHERE [PaymentStatus] = 2;
');

-- R24, R29: FundTaxPaymentStatus None 0, Due 1, Recorded 2. What is paid has the sign of the tax and is never more; the quarter is recorded
-- when nothing is left.
ALTER TABLE [FundTaxQuarters] DROP CONSTRAINT [CK_FundTaxQuarters_Payment];
ALTER TABLE [FundTaxQuarters] DROP CONSTRAINT [FK_FundTaxQuarters_BankStatementLines_TenantId_PaymentStatementLineId];
ALTER TABLE [FundTaxQuarters] DROP CONSTRAINT [FK_FundTaxQuarters_Transactions_TenantId_PaymentTransactionId];
ALTER TABLE [FundTaxQuarters] DROP CONSTRAINT [FK_FundTaxQuarters_Users_TenantId_PaymentRecordedByUserId];
ALTER TABLE [FundTaxQuarters] DROP COLUMN [PaymentStatementLineId], [PaymentTransactionId], [PaymentRecordedByUserId];
EXEC(N'
ALTER TABLE [FundTaxQuarters] ADD CONSTRAINT [CK_FundTaxQuarters_Payment] CHECK (
    ([PaymentStatus] = 0 AND ([TaxPayable] IS NULL OR [TaxPayable] = 0) AND [PaidAmount] = 0 AND [PaymentRecordedAt] IS NULL)
    OR ([PaymentStatus] = 1 AND [TaxPayable] IS NOT NULL AND [PaymentRecordedAt] IS NULL
        AND (([TaxPayable] > 0 AND [PaidAmount] >= 0 AND [PaidAmount] < [TaxPayable])
            OR ([TaxPayable] < 0 AND [PaidAmount] <= 0 AND [PaidAmount] > [TaxPayable])))
    OR ([PaymentStatus] = 2 AND [TaxPayable] IS NOT NULL AND [TaxPayable] <> 0 AND [PaidAmount] = [TaxPayable] AND [PaymentRecordedAt] IS NOT NULL));
');

-- R29: match method FundTaxPayment (12). The line names the account, the Transaction and the payment.
DROP INDEX [IX_BankStatementLines_FundTaxQuarterId] ON [BankStatementLines];
ALTER TABLE [BankStatementLines] DROP CONSTRAINT [CK_BankStatementLines_Match];
ALTER TABLE [BankStatementLines] DROP CONSTRAINT [FK_BankStatementLines_FundTaxQuarters_TenantId_FundTaxQuarterId];
ALTER TABLE [BankStatementLines] DROP COLUMN [FundTaxQuarterId];
EXEC(N'
ALTER TABLE [BankStatementLines] ADD CONSTRAINT [FK_BankStatementLines_FundTaxPayments_TenantId_FundTaxPaymentId]
    FOREIGN KEY ([TenantId], [FundTaxPaymentId]) REFERENCES [FundTaxPayments] ([TenantId], [Id]);
ALTER TABLE [BankStatementLines] ADD CONSTRAINT [CK_BankStatementLines_Match] CHECK (
    ([Status] = 1 AND [MatchMethod] IS NOT NULL AND [MatchedAt] IS NOT NULL AND [FundTaxPaymentId] IS NOT NULL AND [MatchMethod] = 12
        AND [MatchedAccountId] IS NOT NULL AND [MatchedTransactionId] IS NOT NULL AND [RelatedLineId] IS NULL AND [TradeSettlementId] IS NULL
        AND [MigrationBatchId] IS NULL AND [CorporateActionId] IS NULL AND [DealingSettlementId] IS NULL AND [FundChargePaymentId] IS NULL
        AND [PricingErrorId] IS NULL)
    OR ([Status] = 1 AND [MatchMethod] IS NOT NULL AND [MatchedAt] IS NOT NULL AND [FundTaxPaymentId] IS NULL AND [PricingErrorId] IS NOT NULL
        AND [MatchMethod] = 11
        AND [MatchedAccountId] IS NULL AND [MatchedTransactionId] IS NULL AND [RelatedLineId] IS NULL AND [TradeSettlementId] IS NULL
        AND [MigrationBatchId] IS NULL AND [CorporateActionId] IS NULL AND [DealingSettlementId] IS NULL AND [FundChargePaymentId] IS NULL)
    OR ([Status] = 1 AND [MatchMethod] IS NOT NULL AND [MatchedAt] IS NOT NULL AND [FundTaxPaymentId] IS NULL AND [PricingErrorId] IS NULL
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
        AND [FundTaxPaymentId] IS NULL));
CREATE INDEX [IX_BankStatementLines_FundTaxPaymentId] ON [BankStatementLines] ([FundTaxPaymentId]) WHERE [FundTaxPaymentId] IS NOT NULL;
');
