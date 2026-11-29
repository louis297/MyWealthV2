-- Cost on a past day (docs/features/cost-on-a-past-day.md §6.1).
-- Each stored valuation line keeps the cost of its day, the average cost and the unrealised gain, in the Instrument's
-- quote currency, as the valuation returned them (R21). The lines that exist were stored without a cost: they take
-- CostStatus 2 (NotRecorded) and keep every figure they have (R22, R28). No other table changes.
-- The applicator runs this script without a surrounding transaction and in one batch, so every step only does what is
-- missing, and each statement that names a new column is dynamic, so the batch compiles before the column exists.

IF COL_LENGTH(N'StoredValuationLines', N'CostStatus') IS NULL
    ALTER TABLE [StoredValuationLines] ADD [CostStatus] int NOT NULL
        CONSTRAINT [DF_StoredValuationLines_CostStatus] DEFAULT 2;

IF COL_LENGTH(N'StoredValuationLines', N'Cost') IS NULL
    ALTER TABLE [StoredValuationLines] ADD [Cost] decimal(18, 4) NULL;

IF COL_LENGTH(N'StoredValuationLines', N'CostCurrency') IS NULL
    ALTER TABLE [StoredValuationLines] ADD [CostCurrency] char(3) NULL;

IF COL_LENGTH(N'StoredValuationLines', N'AverageCost') IS NULL
    ALTER TABLE [StoredValuationLines] ADD [AverageCost] decimal(18, 8) NULL;

IF COL_LENGTH(N'StoredValuationLines', N'UnrealisedGain') IS NULL
    ALTER TABLE [StoredValuationLines] ADD [UnrealisedGain] decimal(18, 4) NULL;

-- R13: the Instrument's quote currency.
IF OBJECT_ID(N'FK_StoredValuationLines_Currencies_CostCurrency', N'F') IS NULL
    EXEC(N'ALTER TABLE [StoredValuationLines] ADD CONSTRAINT [FK_StoredValuationLines_Currencies_CostCurrency]
        FOREIGN KEY ([CostCurrency]) REFERENCES [Currencies] ([Code])');

-- ValuationCostStatus: Known 0, WalkFault 1, NotRecorded 2.
IF OBJECT_ID(N'CK_StoredValuationLines_CostStatus', N'C') IS NULL
    EXEC(N'ALTER TABLE [StoredValuationLines] ADD CONSTRAINT [CK_StoredValuationLines_CostStatus]
        CHECK ([CostStatus] BETWEEN 0 AND 2)');

-- R9: a cost is not below 0.
IF OBJECT_ID(N'CK_StoredValuationLines_Cost', N'C') IS NULL
    EXEC(N'ALTER TABLE [StoredValuationLines] ADD CONSTRAINT [CK_StoredValuationLines_Cost] CHECK ([Cost] >= 0)');

-- R13, R14: the cost, its currency and the average cost are all set when the cost is Known, and all null otherwise.
IF OBJECT_ID(N'CK_StoredValuationLines_CostFigures', N'C') IS NULL
    EXEC(N'ALTER TABLE [StoredValuationLines] ADD CONSTRAINT [CK_StoredValuationLines_CostFigures] CHECK (
        ([CostStatus] = 0 AND [Cost] IS NOT NULL AND [CostCurrency] IS NOT NULL AND [AverageCost] IS NOT NULL)
        OR ([CostStatus] <> 0 AND [Cost] IS NULL AND [CostCurrency] IS NULL AND [AverageCost] IS NULL))');

-- R15: the gain is set if and only if the cost and the market value are, and it is the market value less the cost.
IF OBJECT_ID(N'CK_StoredValuationLines_UnrealisedGain', N'C') IS NULL
    EXEC(N'ALTER TABLE [StoredValuationLines] ADD CONSTRAINT [CK_StoredValuationLines_UnrealisedGain] CHECK (
        ([UnrealisedGain] IS NULL AND ([Cost] IS NULL OR [MarketValue] IS NULL))
        OR ([UnrealisedGain] IS NOT NULL AND [Cost] IS NOT NULL AND [MarketValue] IS NOT NULL
            AND [UnrealisedGain] = [MarketValue] - [Cost]))');
