-- Fund charges (docs/features/fund-charges.md §6).
-- A fund charge is the management fee of a managed fund, a dated rate a year on its assets, or one fund expense, an amount
-- for a period that one person enters and another approves. Each accrues by the day in the transaction that stores the fund
-- valuation of the day, and is a liability line of it until a payment has left the fund account. A payment goes from the
-- fund bank account to the firm bank account: an outgoing payment, a statement line and the fee detail of a Transaction name
-- it.
-- Forward only, no back-fill: no fund has a rate or an expense before this script, and every line of a fund valuation that
-- exists keeps its account.
-- The applicator runs this script without a surrounding transaction. Statements that name a column added here run
-- inside EXEC, so each batch compiles before the column exists.

-- R22: the bank account of the firm itself, one active per currency. No bank connection: the platform does not read it.
CREATE TABLE [FirmBankAccounts] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [Currency] char(3) NOT NULL,
    [BankName] nvarchar(100) NOT NULL,
    [AccountName] nvarchar(140) NOT NULL,
    [AccountNumber] nvarchar(34) NOT NULL,
    [IsActive] bit NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_FirmBankAccounts] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FirmBankAccounts_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_FirmBankAccounts_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_FirmBankAccounts_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FirmBankAccounts_Currencies_Currency] FOREIGN KEY ([Currency]) REFERENCES [Currencies] ([Code])
);

CREATE UNIQUE INDEX [UX_FirmBankAccounts_TenantId_Currency_Active] ON [FirmBankAccounts] ([TenantId], [Currency]) WHERE [IsActive] = 1;
-- An account number is active on one firm bank account of the platform. That it is not one of an active client money
-- account is held by the application.
CREATE UNIQUE INDEX [UX_FirmBankAccounts_AccountNumber_Active] ON [FirmBankAccounts] ([AccountNumber]) WHERE [IsActive] = 1;

-- R4: the rate of a day is the row with the latest EffectiveFrom on or before it.
CREATE TABLE [ManagementFeeRates] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [ManagedFundId] int NOT NULL,
    [EffectiveFrom] date NOT NULL,
    [RatePercent] decimal(7, 4) NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_ManagementFeeRates] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_ManagementFeeRates_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_ManagementFeeRates_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [UQ_ManagementFeeRates_ManagedFundId_EffectiveFrom] UNIQUE ([ManagedFundId], [EffectiveFrom]),
    CONSTRAINT [FK_ManagementFeeRates_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_ManagementFeeRates_ManagedFunds_TenantId_ManagedFundId]
        FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]),
    CONSTRAINT [CK_ManagementFeeRates_RatePercent] CHECK ([RatePercent] BETWEEN 0 AND 100)
);

-- R7 to R11: an amount for a period of days, entered by one person and approved by another.
CREATE TABLE [FundExpenses] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [ManagedFundId] int NOT NULL,
    [Name] nvarchar(200) NOT NULL,
    [Currency] char(3) NOT NULL,
    [Amount] decimal(18, 4) NOT NULL,
    [FromDate] date NOT NULL,
    [ToDate] date NOT NULL,
    [LastDay] date NOT NULL,
    [DailyAmount] decimal(18, 8) NOT NULL,
    [Status] int NOT NULL,
    [Memo] nvarchar(500) NULL,
    [EnteredByUserId] int NOT NULL,
    [EnteredAt] datetimeoffset NOT NULL,
    [ApprovedByUserId] int NULL,
    [ApprovedAt] datetimeoffset NULL,
    [StoppedByUserId] int NULL,
    [StoppedAt] datetimeoffset NULL,
    [StopReason] nvarchar(500) NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_FundExpenses] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FundExpenses_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_FundExpenses_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_FundExpenses_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FundExpenses_ManagedFunds_TenantId_ManagedFundId]
        FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]),
    CONSTRAINT [FK_FundExpenses_Currencies_Currency] FOREIGN KEY ([Currency]) REFERENCES [Currencies] ([Code]),
    CONSTRAINT [FK_FundExpenses_Users_TenantId_EnteredByUserId]
        FOREIGN KEY ([TenantId], [EnteredByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_FundExpenses_Users_TenantId_ApprovedByUserId]
        FOREIGN KEY ([TenantId], [ApprovedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_FundExpenses_Users_TenantId_StoppedByUserId]
        FOREIGN KEY ([TenantId], [StoppedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [CK_FundExpenses_Amount] CHECK ([Amount] > 0),
    CONSTRAINT [CK_FundExpenses_DailyAmount] CHECK ([DailyAmount] > 0),
    -- At most 366 days, from the first to the last.
    CONSTRAINT [CK_FundExpenses_Period] CHECK ([ToDate] >= [FromDate] AND DATEDIFF(day, [FromDate], [ToDate]) <= 365),
    CONSTRAINT [CK_FundExpenses_LastDay] CHECK ([LastDay] <= [ToDate]),
    -- FundExpenseStatus: Proposed 0, Approved 1.
    CONSTRAINT [CK_FundExpenses_Status] CHECK ([Status] BETWEEN 0 AND 1),
    CONSTRAINT [CK_FundExpenses_Approved] CHECK (
        ([Status] = 1 AND [ApprovedByUserId] IS NOT NULL AND [ApprovedAt] IS NOT NULL)
        OR ([Status] <> 1 AND [ApprovedByUserId] IS NULL AND [ApprovedAt] IS NULL)),
    -- R9: four eyes.
    CONSTRAINT [CK_FundExpenses_TwoPeople] CHECK ([ApprovedByUserId] IS NULL OR [ApprovedByUserId] <> [EnteredByUserId]),
    -- R10: only an approved expense is stopped, and only a stop moves its last day.
    CONSTRAINT [CK_FundExpenses_Stopped] CHECK (
        ([Status] = 1 AND [StoppedByUserId] IS NOT NULL AND [StoppedAt] IS NOT NULL AND [StopReason] IS NOT NULL)
        OR ([StoppedByUserId] IS NULL AND [StoppedAt] IS NULL AND [StopReason] IS NULL AND [LastDay] = [ToDate]))
);

CREATE INDEX [IX_FundExpenses_ManagedFundId_Status_FromDate] ON [FundExpenses] ([ManagedFundId], [Status], [FromDate]);

-- R16: one row per fund charge and day, written once.
CREATE TABLE [FundChargeAccruals] (
    [Id] bigint NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [ManagedFundId] int NOT NULL,
    [AccrualDate] date NOT NULL,
    [Kind] int NOT NULL,
    [FundExpenseId] int NULL,
    [ManagementFeeRateId] int NULL,
    [FundValuationId] bigint NOT NULL,
    [Base] decimal(18, 4) NULL,
    [RatePercent] decimal(7, 4) NULL,
    [Amount] decimal(18, 8) NOT NULL,
    [Complete] bit NOT NULL,
    [AccruedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_FundChargeAccruals] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FundChargeAccruals_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_FundChargeAccruals_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FundChargeAccruals_ManagedFunds_TenantId_ManagedFundId]
        FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]),
    CONSTRAINT [FK_FundChargeAccruals_FundValuations_TenantId_FundValuationId]
        FOREIGN KEY ([TenantId], [FundValuationId]) REFERENCES [FundValuations] ([TenantId], [Id]),
    CONSTRAINT [FK_FundChargeAccruals_FundExpenses_TenantId_FundExpenseId]
        FOREIGN KEY ([TenantId], [FundExpenseId]) REFERENCES [FundExpenses] ([TenantId], [Id]),
    CONSTRAINT [FK_FundChargeAccruals_ManagementFeeRates_TenantId_ManagementFeeRateId]
        FOREIGN KEY ([TenantId], [ManagementFeeRateId]) REFERENCES [ManagementFeeRates] ([TenantId], [Id]),
    -- FundChargeKind: ManagementFee 0, Expense 1.
    CONSTRAINT [CK_FundChargeAccruals_Kind] CHECK ([Kind] BETWEEN 0 AND 1),
    CONSTRAINT [CK_FundChargeAccruals_Expense] CHECK (
        ([Kind] = 1 AND [FundExpenseId] IS NOT NULL) OR ([Kind] <> 1 AND [FundExpenseId] IS NULL)),
    CONSTRAINT [CK_FundChargeAccruals_Rate] CHECK (
        ([Kind] = 0 AND [ManagementFeeRateId] IS NOT NULL AND [Base] IS NOT NULL AND [RatePercent] IS NOT NULL)
        OR ([Kind] <> 0 AND [ManagementFeeRateId] IS NULL AND [Base] IS NULL AND [RatePercent] IS NULL)),
    CONSTRAINT [CK_FundChargeAccruals_Base] CHECK ([Base] IS NULL OR [Base] >= 0),
    CONSTRAINT [CK_FundChargeAccruals_Amount] CHECK ([Amount] > 0),
    -- R17: only the management fee depends on what the day could count.
    CONSTRAINT [CK_FundChargeAccruals_Complete] CHECK ([Kind] = 0 OR [Complete] = 1)
);

CREATE UNIQUE INDEX [UX_FundChargeAccruals_ManagedFundId_AccrualDate_ManagementFee]
    ON [FundChargeAccruals] ([ManagedFundId], [AccrualDate]) WHERE [Kind] = 0;
CREATE UNIQUE INDEX [UX_FundChargeAccruals_FundExpenseId_AccrualDate_Expense]
    ON [FundChargeAccruals] ([FundExpenseId], [AccrualDate]) WHERE [Kind] = 1;
CREATE INDEX [IX_FundChargeAccruals_ManagedFundId_Kind_AccrualDate] ON [FundChargeAccruals] ([ManagedFundId], [Kind], [AccrualDate]);

-- R23 to R29: one payment of one fund charge, from a fund bank account to the firm bank account.
CREATE TABLE [FundChargePayments] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [ManagedFundId] int NOT NULL,
    [Kind] int NOT NULL,
    [FundExpenseId] int NULL,
    [PeriodFrom] date NOT NULL,
    [PeriodTo] date NOT NULL,
    [Days] int NOT NULL,
    [AccruedAmount] decimal(18, 8) NOT NULL,
    [AverageBase] decimal(18, 4) NULL,
    [Currency] char(3) NOT NULL,
    [Amount] decimal(18, 4) NOT NULL,
    [FundBankAccountId] int NULL,
    [FirmBankAccountId] int NULL,
    [Reference] varchar(18) NOT NULL,
    [Status] int NOT NULL,
    [Failure] int NULL,
    [PaidAt] datetimeoffset NULL,
    [FeeTransactionId] int NULL,
    [RequestedByUserId] int NULL,
    [ValuationRunId] int NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_FundChargePayments] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FundChargePayments_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_FundChargePayments_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [UQ_FundChargePayments_TenantId_Reference] UNIQUE ([TenantId], [Reference]),
    CONSTRAINT [FK_FundChargePayments_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FundChargePayments_ManagedFunds_TenantId_ManagedFundId]
        FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]),
    CONSTRAINT [FK_FundChargePayments_FundExpenses_TenantId_FundExpenseId]
        FOREIGN KEY ([TenantId], [FundExpenseId]) REFERENCES [FundExpenses] ([TenantId], [Id]),
    -- A fund bank account is a client money account that names the fund (managed-funds §6).
    CONSTRAINT [FK_FundChargePayments_ClientMoneyAccounts_TenantId_FundBankAccountId]
        FOREIGN KEY ([TenantId], [FundBankAccountId]) REFERENCES [ClientMoneyAccounts] ([TenantId], [Id]),
    CONSTRAINT [FK_FundChargePayments_FirmBankAccounts_TenantId_FirmBankAccountId]
        FOREIGN KEY ([TenantId], [FirmBankAccountId]) REFERENCES [FirmBankAccounts] ([TenantId], [Id]),
    CONSTRAINT [FK_FundChargePayments_Transactions_TenantId_FeeTransactionId]
        FOREIGN KEY ([TenantId], [FeeTransactionId]) REFERENCES [Transactions] ([TenantId], [Id]),
    CONSTRAINT [FK_FundChargePayments_ValuationRuns_TenantId_ValuationRunId]
        FOREIGN KEY ([TenantId], [ValuationRunId]) REFERENCES [ValuationRuns] ([TenantId], [Id]),
    CONSTRAINT [FK_FundChargePayments_Users_TenantId_RequestedByUserId]
        FOREIGN KEY ([TenantId], [RequestedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_FundChargePayments_Currencies_Currency] FOREIGN KEY ([Currency]) REFERENCES [Currencies] ([Code]),
    -- FundChargeKind: ManagementFee 0, Expense 1.
    CONSTRAINT [CK_FundChargePayments_Kind] CHECK ([Kind] BETWEEN 0 AND 1),
    CONSTRAINT [CK_FundChargePayments_Expense] CHECK (
        ([Kind] = 1 AND [FundExpenseId] IS NOT NULL) OR ([Kind] <> 1 AND [FundExpenseId] IS NULL)),
    CONSTRAINT [CK_FundChargePayments_Period] CHECK ([PeriodTo] >= [PeriodFrom]),
    CONSTRAINT [CK_FundChargePayments_Days] CHECK ([Days] > 0),
    CONSTRAINT [CK_FundChargePayments_AccruedAmount] CHECK ([AccruedAmount] > 0),
    CONSTRAINT [CK_FundChargePayments_AverageBase] CHECK (
        ([Kind] = 0 AND [AverageBase] IS NOT NULL) OR ([Kind] <> 0 AND [AverageBase] IS NULL)),
    CONSTRAINT [CK_FundChargePayments_Amount] CHECK ([Amount] > 0),
    -- R24, R25: a run stores the payment of a management fee, and a person asks for that of an expense.
    CONSTRAINT [CK_FundChargePayments_AskedBy] CHECK (
        ([Kind] = 0 AND [ValuationRunId] IS NOT NULL AND [RequestedByUserId] IS NULL)
        OR ([Kind] <> 0 AND [ValuationRunId] IS NULL AND [RequestedByUserId] IS NOT NULL)),
    -- FundChargePaymentStatus: AwaitingCash 0, AwaitingPayment 1, PaymentFailed 2, Paid 3.
    CONSTRAINT [CK_FundChargePayments_Status] CHECK ([Status] BETWEEN 0 AND 3),
    -- FundChargePaymentFailure: NoBankAccount 0, PaymentRejected 1, PaymentReturned 2.
    CONSTRAINT [CK_FundChargePayments_Failure] CHECK (
        ([Status] = 2 AND [Failure] IS NOT NULL AND [Failure] BETWEEN 0 AND 2) OR ([Status] <> 2 AND [Failure] IS NULL)),
    -- R26: a side with no active bank account when the payment was started.
    CONSTRAINT [CK_FundChargePayments_BankAccounts] CHECK (
        ([FundBankAccountId] IS NOT NULL AND [FirmBankAccountId] IS NOT NULL)
        OR ([Failure] IS NOT NULL AND [Failure] = 0)),
    CONSTRAINT [CK_FundChargePayments_Paid] CHECK (
        ([Status] = 3 AND [PaidAt] IS NOT NULL AND [FeeTransactionId] IS NOT NULL)
        OR ([Status] <> 3 AND [PaidAt] IS NULL AND [FeeTransactionId] IS NULL))
);

-- R24: a month of a fund is paid once.
CREATE UNIQUE INDEX [UX_FundChargePayments_ManagedFundId_PeriodTo_ManagementFee]
    ON [FundChargePayments] ([ManagedFundId], [PeriodTo]) WHERE [Kind] = 0;
CREATE INDEX [IX_FundChargePayments_TenantId_Status] ON [FundChargePayments] ([TenantId], [Status]);
CREATE INDEX [IX_FundChargePayments_ManagedFundId_Kind_FundExpenseId_PeriodTo]
    ON [FundChargePayments] ([ManagedFundId], [Kind], [FundExpenseId], [PeriodTo]);

-- R19: line kinds ManagementFeePayable (4) and ExpensePayable (5) are on no account, and the second names its expense.
ALTER TABLE [FundValuationLines] ALTER COLUMN [AccountId] int NULL;
ALTER TABLE [FundValuationLines] ADD [FundExpenseId] int NULL;
ALTER TABLE [FundValuationLines] DROP CONSTRAINT [CK_FundValuationLines_Kind];
ALTER TABLE [FundValuationLines] DROP CONSTRAINT [CK_FundValuationLines_Source];
ALTER TABLE [FundValuationLines] ADD CONSTRAINT [CK_FundValuationLines_Kind] CHECK ([Kind] BETWEEN 0 AND 5);
ALTER TABLE [FundValuationLines] ADD CONSTRAINT [CK_FundValuationLines_Account] CHECK (
    ([Kind] IN (4, 5) AND [AccountId] IS NULL) OR ([Kind] NOT IN (4, 5) AND [AccountId] IS NOT NULL));
EXEC(N'
ALTER TABLE [FundValuationLines] ADD CONSTRAINT [CK_FundValuationLines_Source] CHECK (
    ([Kind] = 0 AND [StoredValuationId] IS NOT NULL AND [CorporateActionEntitlementId] IS NULL AND [DealingSettlementId] IS NULL
        AND [FundExpenseId] IS NULL)
    OR ([Kind] = 1 AND [StoredValuationId] IS NULL AND [CorporateActionEntitlementId] IS NOT NULL AND [DealingSettlementId] IS NULL
        AND [FundExpenseId] IS NULL)
    OR ([Kind] IN (2, 3) AND [StoredValuationId] IS NULL AND [CorporateActionEntitlementId] IS NULL
        AND [DealingSettlementId] IS NOT NULL AND [FundExpenseId] IS NULL)
    OR ([Kind] = 4 AND [StoredValuationId] IS NULL AND [CorporateActionEntitlementId] IS NULL AND [DealingSettlementId] IS NULL
        AND [FundExpenseId] IS NULL)
    OR ([Kind] = 5 AND [StoredValuationId] IS NULL AND [CorporateActionEntitlementId] IS NULL AND [DealingSettlementId] IS NULL
        AND [FundExpenseId] IS NOT NULL));
ALTER TABLE [FundValuationLines] ADD CONSTRAINT [FK_FundValuationLines_FundExpenses_TenantId_FundExpenseId]
    FOREIGN KEY ([TenantId], [FundExpenseId]) REFERENCES [FundExpenses] ([TenantId], [Id]);
CREATE UNIQUE INDEX [UX_FundValuationLines_FundValuationId_FundExpenseId]
    ON [FundValuationLines] ([FundValuationId], [FundExpenseId]) WHERE [FundExpenseId] IS NOT NULL;
');
CREATE UNIQUE INDEX [UX_FundValuationLines_FundValuationId_ManagementFeePayable]
    ON [FundValuationLines] ([FundValuationId]) WHERE [Kind] = 4;

-- R30: fee kinds Management (2) and FundExpense (3) name the payment, and no schedule and no advisory fee charge.
ALTER TABLE [TransactionFeeDetails] ADD [FundChargePaymentId] int NULL;
ALTER TABLE [TransactionFeeDetails] DROP CONSTRAINT [CK_TransactionFeeDetails_Kind];
ALTER TABLE [TransactionFeeDetails] ADD CONSTRAINT [CK_TransactionFeeDetails_Kind] CHECK ([Kind] BETWEEN 0 AND 3);
EXEC(N'
ALTER TABLE [TransactionFeeDetails] ADD CONSTRAINT [FK_TransactionFeeDetails_FundChargePayments_TenantId_FundChargePaymentId]
    FOREIGN KEY ([TenantId], [FundChargePaymentId]) REFERENCES [FundChargePayments] ([TenantId], [Id]);
ALTER TABLE [TransactionFeeDetails] ADD CONSTRAINT [CK_TransactionFeeDetails_FundChargePayment] CHECK (
    ([Kind] IN (2, 3) AND [FundChargePaymentId] IS NOT NULL AND [TradeFeeScheduleId] IS NULL)
    OR ([Kind] NOT IN (2, 3) AND [FundChargePaymentId] IS NULL));
CREATE INDEX [IX_TransactionFeeDetails_FundChargePaymentId] ON [TransactionFeeDetails] ([FundChargePaymentId]);
');

-- R30: Transaction source kind FundChargePayment (15), with the payment's PublicId as source id.
ALTER TABLE [Transactions] DROP CONSTRAINT [CK_Transactions_SourceKind];
ALTER TABLE [Transactions] DROP CONSTRAINT [CK_Transactions_SourcePublicId];
ALTER TABLE [Transactions] ADD CONSTRAINT [CK_Transactions_SourceKind] CHECK ([SourceKind] BETWEEN 0 AND 15);
ALTER TABLE [Transactions] ADD CONSTRAINT [CK_Transactions_SourcePublicId] CHECK (
    ([SourceKind] IN (0, 1) AND [SourcePublicId] IS NULL)
    OR ([SourceKind] BETWEEN 2 AND 15 AND [SourcePublicId] IS NOT NULL));

-- R26: payment kind FundCharge (4), and at most one open outgoing payment per fund charge payment.
ALTER TABLE [OutgoingPayments] ADD [FundChargePaymentId] int NULL;
ALTER TABLE [OutgoingPayments] DROP CONSTRAINT [CK_OutgoingPayments_Kind];
ALTER TABLE [OutgoingPayments] DROP CONSTRAINT [CK_OutgoingPayments_Target];
ALTER TABLE [OutgoingPayments] ADD CONSTRAINT [CK_OutgoingPayments_Kind] CHECK ([Kind] BETWEEN 0 AND 4);
EXEC(N'
ALTER TABLE [OutgoingPayments] ADD CONSTRAINT [CK_OutgoingPayments_Target] CHECK (
    ([Kind] = 0 AND [WithdrawalId] IS NOT NULL AND [ReturnOfLineId] IS NULL AND [TradeSettlementId] IS NULL AND [DealingSettlementId] IS NULL
        AND [FundChargePaymentId] IS NULL)
    OR ([Kind] = 1 AND [WithdrawalId] IS NULL AND [ReturnOfLineId] IS NOT NULL AND [TradeSettlementId] IS NULL AND [DealingSettlementId] IS NULL
        AND [FundChargePaymentId] IS NULL)
    OR ([Kind] = 2 AND [WithdrawalId] IS NULL AND [ReturnOfLineId] IS NULL AND [TradeSettlementId] IS NOT NULL AND [DealingSettlementId] IS NULL
        AND [FundChargePaymentId] IS NULL)
    OR ([Kind] = 3 AND [WithdrawalId] IS NULL AND [ReturnOfLineId] IS NULL AND [TradeSettlementId] IS NULL AND [DealingSettlementId] IS NOT NULL
        AND [FundChargePaymentId] IS NULL)
    OR ([Kind] = 4 AND [WithdrawalId] IS NULL AND [ReturnOfLineId] IS NULL AND [TradeSettlementId] IS NULL AND [DealingSettlementId] IS NULL
        AND [FundChargePaymentId] IS NOT NULL));
ALTER TABLE [OutgoingPayments] ADD CONSTRAINT [FK_OutgoingPayments_FundChargePayments_TenantId_FundChargePaymentId]
    FOREIGN KEY ([TenantId], [FundChargePaymentId]) REFERENCES [FundChargePayments] ([TenantId], [Id]);
CREATE UNIQUE INDEX [UX_OutgoingPayments_FundChargePaymentId_Open]
    ON [OutgoingPayments] ([FundChargePaymentId]) WHERE [Kind] = 4 AND [Status] IN (0, 1);
');

-- R28, R29: match method FundCharge (10). The debit line of a payment, and the credit line (PaymentReturn, 3) that brings its
-- money back, name the account, the Transaction and the payment.
ALTER TABLE [BankStatementLines] ADD [FundChargePaymentId] int NULL;
ALTER TABLE [BankStatementLines] DROP CONSTRAINT [CK_BankStatementLines_MatchMethod];
ALTER TABLE [BankStatementLines] DROP CONSTRAINT [CK_BankStatementLines_Match];
ALTER TABLE [BankStatementLines] ADD CONSTRAINT [CK_BankStatementLines_MatchMethod] CHECK ([MatchMethod] BETWEEN 0 AND 10);
EXEC(N'
ALTER TABLE [BankStatementLines] ADD CONSTRAINT [FK_BankStatementLines_FundChargePayments_TenantId_FundChargePaymentId]
    FOREIGN KEY ([TenantId], [FundChargePaymentId]) REFERENCES [FundChargePayments] ([TenantId], [Id]);
ALTER TABLE [BankStatementLines] ADD CONSTRAINT [CK_BankStatementLines_Match] CHECK (
    ([Status] = 1 AND [MatchMethod] IS NOT NULL AND [MatchedAt] IS NOT NULL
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
        AND [CorporateActionId] IS NULL AND [DealingSettlementId] IS NULL AND [FundChargePaymentId] IS NULL));
CREATE INDEX [IX_BankStatementLines_FundChargePaymentId] ON [BankStatementLines] ([FundChargePaymentId])
    WHERE [FundChargePaymentId] IS NOT NULL;
');

-- R24: the payments of a management fee that a run stored.
ALTER TABLE [ValuationRuns] ADD [FundChargePayments] int NOT NULL CONSTRAINT [DF_ValuationRuns_FundChargePayments] DEFAULT 0;
EXEC(N'
ALTER TABLE [ValuationRuns] ADD CONSTRAINT [CK_ValuationRuns_FundChargePayments] CHECK ([FundChargePayments] >= 0);
');

-- R33: the Fee Income Report prints the management fee of the firm's managed funds.
UPDATE [Reports]
SET [Function] = N'The fees of the firm over a period: the advisory fee accrued, billed, collected, waived and unpaid, and the brokerage charged, per currency, per adviser and per customer, and the management fee of the firm''s managed funds.'
WHERE [Code] = N'fee-income';
