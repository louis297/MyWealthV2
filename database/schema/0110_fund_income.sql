-- Fund income (docs/features/fund-income.md §6).
-- The firm states the day from which a managed fund is a multi-rate PIE. From that day on the valuation run stores one fund
-- income per fund and UTC day: what the fund earned on the day, as the platform works it out for tax, with one line per holding
-- under the fair dividend rate method, dividend, interest payment, sale and fund charge. A fund income is stored once and never
-- changed. A managed fund keeps the day its income is worked out through, and a run counts the income days.
-- Forward only, no back-fill: no fund has tax settings before this script, and the three counts of an existing run are 0.
-- The applicator runs this script without a surrounding transaction. Statements that name a column added here run
-- inside EXEC, so each batch compiles before the column exists.

-- R9: the last UTC day a fund income exists for; null before the first, and never after the last valued day.
ALTER TABLE [ManagedFunds] ADD [IncomeThrough] date NULL;
EXEC(N'
ALTER TABLE [ManagedFunds] ADD CONSTRAINT [CK_ManagedFunds_IncomeThrough]
    CHECK ([IncomeThrough] IS NULL OR ([ValuedThrough] IS NOT NULL AND [IncomeThrough] <= [ValuedThrough]));
');

-- R25: the income days of a run, those that are not complete, and the funds whose income waits for a classification.
ALTER TABLE [ValuationRuns] ADD
    [FundIncomeDays] int NOT NULL CONSTRAINT [DF_ValuationRuns_FundIncomeDays] DEFAULT 0,
    [FundIncomeDaysIncomplete] int NOT NULL CONSTRAINT [DF_ValuationRuns_FundIncomeDaysIncomplete] DEFAULT 0,
    [FundsIncomeWaiting] int NOT NULL CONSTRAINT [DF_ValuationRuns_FundsIncomeWaiting] DEFAULT 0;
EXEC(N'
ALTER TABLE [ValuationRuns] ADD CONSTRAINT [CK_ValuationRuns_FundIncomeCounts]
    CHECK ([FundIncomeDays] >= 0 AND [FundIncomeDaysIncomplete] >= 0 AND [FundsIncomeWaiting] >= 0);
');

-- A line of a holding names a line of a stored valuation of its own tenant, which needs the tenant composite key.
ALTER TABLE [StoredValuationLines] ADD CONSTRAINT [UQ_StoredValuationLines_TenantId_Id] UNIQUE ([TenantId], [Id]);

-- R4 to R6: at most one row per fund, stated before its day comes and never changed after it.
CREATE TABLE [FundTaxSettings] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [ManagedFundId] int NOT NULL,
    [MultiRatePieFrom] date NOT NULL,
    [StatedByUserId] int NOT NULL,
    [StatedAt] datetimeoffset NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_FundTaxSettings] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FundTaxSettings_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_FundTaxSettings_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [UQ_FundTaxSettings_ManagedFundId] UNIQUE ([ManagedFundId]),
    CONSTRAINT [FK_FundTaxSettings_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FundTaxSettings_ManagedFunds_TenantId_ManagedFundId]
        FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]),
    CONSTRAINT [FK_FundTaxSettings_Users_TenantId_StatedByUserId]
        FOREIGN KEY ([TenantId], [StatedByUserId]) REFERENCES [Users] ([TenantId], [Id])
);

-- R18 to R20, R23: one row per managed fund and day, in NZD.
CREATE TABLE [FundIncomes] (
    [Id] bigint NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [ManagedFundId] int NOT NULL,
    [IncomeDate] date NOT NULL,
    [TaxYear] int NOT NULL,
    [DaysInTaxYear] int NOT NULL,
    [FundValuationId] bigint NOT NULL,
    [AssessableIncome] decimal(28, 8) NOT NULL,
    [Deductions] decimal(28, 8) NOT NULL,
    [NetAmount] decimal(28, 8) NOT NULL,
    [TaxableAmount] decimal(28, 8) NOT NULL,
    [NotIncomeAmount] decimal(28, 8) NOT NULL,
    [ImputationCredits] decimal(19, 2) NOT NULL,
    [ForeignTaxCredits] decimal(19, 2) NOT NULL,
    [Complete] bit NOT NULL,
    [IncompleteLines] int NOT NULL,
    [ValuationRunId] int NOT NULL,
    [WorkedOutAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_FundIncomes] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FundIncomes_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [UQ_FundIncomes_ManagedFundId_IncomeDate] UNIQUE ([ManagedFundId], [IncomeDate]),
    CONSTRAINT [FK_FundIncomes_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FundIncomes_ManagedFunds_TenantId_ManagedFundId]
        FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]),
    CONSTRAINT [FK_FundIncomes_FundValuations_TenantId_FundValuationId]
        FOREIGN KEY ([TenantId], [FundValuationId]) REFERENCES [FundValuations] ([TenantId], [Id]),
    CONSTRAINT [FK_FundIncomes_ValuationRuns_TenantId_ValuationRunId]
        FOREIGN KEY ([TenantId], [ValuationRunId]) REFERENCES [ValuationRuns] ([TenantId], [Id]),
    CONSTRAINT [CK_FundIncomes_DaysInTaxYear] CHECK ([DaysInTaxYear] IN (365, 366)),
    CONSTRAINT [CK_FundIncomes_NetAmount] CHECK ([NetAmount] = [AssessableIncome] - [Deductions]),
    -- R20: complete when every line is worked out.
    CONSTRAINT [CK_FundIncomes_Complete]
        CHECK (([Complete] = 1 AND [IncompleteLines] = 0) OR ([Complete] = 0 AND [IncompleteLines] > 0))
);

CREATE INDEX [IX_FundIncomes_ManagedFundId_TaxYear_IncomeDate] ON [FundIncomes] ([ManagedFundId], [TaxYear], [IncomeDate]);

-- R10 to R17: the lines of a fund income, each with the row it read. The amounts are stored: they hold the FIF treatment and the
-- rate as they were read.
CREATE TABLE [FundIncomeLines] (
    [Id] bigint NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [FundIncomeId] bigint NOT NULL,
    [Kind] int NOT NULL,
    [Status] int NOT NULL,
    [Reason] int NULL,
    [InstrumentId] int NULL,
    [Treatment] int NULL,
    [AccountId] int NULL,
    [StoredValuationLineId] bigint NULL,
    [CorporateActionEntitlementId] bigint NULL,
    [TransactionId] int NULL,
    [FundChargeAccrualId] bigint NULL,
    [Currency] char(3) NOT NULL,
    [SourceAmount] decimal(28, 8) NULL,
    [FxRate] decimal(18, 8) NULL,
    [FxDate] date NULL,
    [FxSource] nvarchar(50) NULL,
    [Amount] decimal(28, 8) NULL,
    [Quantity] decimal(18, 8) NULL,
    [OpeningValue] decimal(19, 2) NULL,
    [FairDividendRate] decimal(5, 4) NULL,
    [ExDay] date NULL,
    [ImputationCredit] decimal(19, 2) NULL,
    [ForeignTax] decimal(19, 2) NULL,
    CONSTRAINT [PK_FundIncomeLines] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_FundIncomeLines_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_FundIncomeLines_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_FundIncomeLines_FundIncomes_TenantId_FundIncomeId]
        FOREIGN KEY ([TenantId], [FundIncomeId]) REFERENCES [FundIncomes] ([TenantId], [Id]),
    CONSTRAINT [FK_FundIncomeLines_Instruments_TenantId_InstrumentId]
        FOREIGN KEY ([TenantId], [InstrumentId]) REFERENCES [Instruments] ([TenantId], [Id]),
    CONSTRAINT [FK_FundIncomeLines_Accounts_TenantId_AccountId]
        FOREIGN KEY ([TenantId], [AccountId]) REFERENCES [Accounts] ([TenantId], [Id]),
    CONSTRAINT [FK_FundIncomeLines_StoredValuationLines_TenantId_StoredValuationLineId]
        FOREIGN KEY ([TenantId], [StoredValuationLineId]) REFERENCES [StoredValuationLines] ([TenantId], [Id]),
    CONSTRAINT [FK_FundIncomeLines_CorporateActionEntitlements_TenantId_CorporateActionEntitlementId]
        FOREIGN KEY ([TenantId], [CorporateActionEntitlementId]) REFERENCES [CorporateActionEntitlements] ([TenantId], [Id]),
    CONSTRAINT [FK_FundIncomeLines_Transactions_TenantId_TransactionId]
        FOREIGN KEY ([TenantId], [TransactionId]) REFERENCES [Transactions] ([TenantId], [Id]),
    CONSTRAINT [FK_FundIncomeLines_FundChargeAccruals_TenantId_FundChargeAccrualId]
        FOREIGN KEY ([TenantId], [FundChargeAccrualId]) REFERENCES [FundChargeAccruals] ([TenantId], [Id]),
    CONSTRAINT [FK_FundIncomeLines_Currencies_Currency] FOREIGN KEY ([Currency]) REFERENCES [Currencies] ([Code]),
    -- FundIncomeLineKind: Holding 0, Dividend 1, Interest 2, Disposal 3, ManagementFee 4, Expense 5.
    CONSTRAINT [CK_FundIncomeLines_Kind] CHECK ([Kind] BETWEEN 0 AND 5),
    -- FundIncomeLineStatus: Income 0, Deduction 1, NotIncome 2, NotWorkedOut 3.
    CONSTRAINT [CK_FundIncomeLines_Status] CHECK ([Status] BETWEEN 0 AND 3),
    -- The status that a kind allows: a sale is never income here, only a charge is a deduction, and a charge is nothing else.
    CONSTRAINT [CK_FundIncomeLines_KindStatus] CHECK (
        ([Kind] IN (0, 2) AND [Status] IN (0, 3)) OR ([Kind] = 1 AND [Status] IN (0, 2, 3)) OR ([Kind] = 3 AND [Status] IN (2, 3))
        OR ([Kind] IN (4, 5) AND [Status] = 1) OR [Kind] NOT BETWEEN 0 AND 5 OR [Status] NOT BETWEEN 0 AND 3),
    -- FundIncomeLineReason: FairDividendRateMethod 0, ExcludedShareProceeds 1, Treatment 2, NotValued 3, NoRate 4.
    CONSTRAINT [CK_FundIncomeLines_Reason] CHECK (
        ([Status] IN (0, 1) AND [Reason] IS NULL) OR ([Status] = 2 AND [Reason] IS NOT NULL AND [Reason] IN (0, 1))
        OR ([Status] = 3 AND [Reason] IS NOT NULL AND [Reason] IN (2, 3, 4)) OR [Status] NOT BETWEEN 0 AND 3),
    -- Exactly the row of its kind.
    CONSTRAINT [CK_FundIncomeLines_Source] CHECK (
        ([Kind] = 0 AND [StoredValuationLineId] IS NOT NULL AND [CorporateActionEntitlementId] IS NULL AND [TransactionId] IS NULL
            AND [FundChargeAccrualId] IS NULL)
        OR ([Kind] = 1 AND [CorporateActionEntitlementId] IS NOT NULL AND [StoredValuationLineId] IS NULL AND [TransactionId] IS NULL
            AND [FundChargeAccrualId] IS NULL)
        OR ([Kind] IN (2, 3) AND [TransactionId] IS NOT NULL AND [StoredValuationLineId] IS NULL AND [CorporateActionEntitlementId] IS NULL
            AND [FundChargeAccrualId] IS NULL)
        OR ([Kind] IN (4, 5) AND [FundChargeAccrualId] IS NOT NULL AND [StoredValuationLineId] IS NULL
            AND [CorporateActionEntitlementId] IS NULL AND [TransactionId] IS NULL)
        OR [Kind] NOT BETWEEN 0 AND 5),
    -- An Instrument with the FIF treatment as it was read (NotForeign 1 to AttributingNoFdr 5), on the kinds that have one.
    CONSTRAINT [CK_FundIncomeLines_Instrument] CHECK (
        ([Kind] IN (0, 1, 3) AND [InstrumentId] IS NOT NULL AND [Treatment] IS NOT NULL AND [Treatment] BETWEEN 1 AND 5)
        OR ([Kind] NOT IN (0, 1, 3) AND [InstrumentId] IS NULL AND [Treatment] IS NULL)),
    CONSTRAINT [CK_FundIncomeLines_Account] CHECK (
        ([Kind] IN (4, 5) AND [AccountId] IS NULL) OR ([Kind] NOT IN (4, 5) AND [AccountId] IS NOT NULL)),
    -- Only a holding has a quantity, an opening value and a rate, and only a dividend an ex day and its tax figures.
    CONSTRAINT [CK_FundIncomeLines_Detail] CHECK (
        (([Kind] = 0 AND [Quantity] IS NOT NULL) OR ([Kind] <> 0 AND [Quantity] IS NULL AND [OpeningValue] IS NULL AND [FairDividendRate] IS NULL))
        AND (([Kind] = 1 AND [ExDay] IS NOT NULL) OR ([Kind] <> 1 AND [ExDay] IS NULL AND [ImputationCredit] IS NULL AND [ForeignTax] IS NULL))),
    -- R20: no amount if and only if the line is not worked out.
    CONSTRAINT [CK_FundIncomeLines_Amount] CHECK (([Status] = 3 AND [Amount] IS NULL) OR ([Status] <> 3 AND [Amount] IS NOT NULL)),
    -- R20: only a holding that is not worked out may have no figure of its own, and one that was not valued never has one.
    CONSTRAINT [CK_FundIncomeLines_SourceAmount] CHECK (
        ([SourceAmount] IS NOT NULL AND ([Reason] IS NULL OR [Reason] <> 3))
        OR ([SourceAmount] IS NULL AND [Kind] = 0 AND [Reason] IS NOT NULL AND [Reason] IN (2, 3))),
    CONSTRAINT [CK_FundIncomeLines_Fx] CHECK (
        ([FxRate] IS NULL AND [FxDate] IS NULL AND [FxSource] IS NULL)
        OR ([FxRate] IS NOT NULL AND [FxDate] IS NOT NULL AND [FxSource] IS NOT NULL))
);

CREATE INDEX [IX_FundIncomeLines_FundIncomeId_Kind] ON [FundIncomeLines] ([FundIncomeId], [Kind]);
-- R12 to R15: a dividend, a Transaction and an accrual is on one line, whatever the day.
CREATE UNIQUE INDEX [UX_FundIncomeLines_CorporateActionEntitlementId]
    ON [FundIncomeLines] ([CorporateActionEntitlementId]) WHERE [CorporateActionEntitlementId] IS NOT NULL;
CREATE UNIQUE INDEX [UX_FundIncomeLines_TransactionId] ON [FundIncomeLines] ([TransactionId]) WHERE [TransactionId] IS NOT NULL;
CREATE UNIQUE INDEX [UX_FundIncomeLines_FundChargeAccrualId]
    ON [FundIncomeLines] ([FundChargeAccrualId]) WHERE [FundChargeAccrualId] IS NOT NULL;
