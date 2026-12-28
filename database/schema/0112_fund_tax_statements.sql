-- Fund tax statements (docs/features/fund-tax-statements.md §6).
-- The tax year of a unit holder of a managed fund, and the figures of the fund for Inland Revenue, are summed on the read from the
-- rows of script 0111: no table holds one. This script adds what the documents and the files need beside them: the IRD number of a
-- Customer on the tax profile, the IRD number of a fund on its tax settings, the record that an Inland Revenue file was made, and
-- the catalog rows of three reports. It grants no report.
-- Forward only, no back-fill: no number is stored before this script.
-- The applicator runs this script without a surrounding transaction. Statements that name a column added here run
-- inside EXEC, so each batch compiles before the column exists.

-- R4, R5: the number, who stored it and when. Only while the firm states that it holds the number.
ALTER TABLE [CustomerTaxProfiles] ADD
    [IrdNumber] char(9) NULL,
    [IrdNumberStoredByUserId] int NULL,
    [IrdNumberStoredAt] datetimeoffset NULL;
EXEC(N'
ALTER TABLE [CustomerTaxProfiles] ADD
    CONSTRAINT [FK_CustomerTaxProfiles_Users_TenantId_IrdNumberStoredByUserId]
        FOREIGN KEY ([TenantId], [IrdNumberStoredByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [CK_CustomerTaxProfiles_IrdNumber]
        CHECK ([IrdNumber] LIKE ''[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]''),
    CONSTRAINT [CK_CustomerTaxProfiles_IrdNumberNeedsHeld] CHECK ([IrdNumber] IS NULL OR [IrdNumberHeld] = 1),
    CONSTRAINT [CK_CustomerTaxProfiles_IrdNumberStored] CHECK (
        ([IrdNumber] IS NULL AND [IrdNumberStoredByUserId] IS NULL AND [IrdNumberStoredAt] IS NULL)
        OR ([IrdNumber] IS NOT NULL AND [IrdNumberStoredByUserId] IS NOT NULL AND [IrdNumberStoredAt] IS NOT NULL));
');

-- R7: the number Inland Revenue gave the fund.
ALTER TABLE [FundTaxSettings] ADD [IrdNumber] char(9) NULL;
EXEC(N'
ALTER TABLE [FundTaxSettings] ADD CONSTRAINT [CK_FundTaxSettings_IrdNumber]
    CHECK ([IrdNumber] LIKE ''[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]'');
');

-- R39: one row per file made, never changed. The file itself is not kept.
CREATE TABLE [InlandRevenueFiles] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [ManagedFundId] int NOT NULL,
    [Kind] int NOT NULL,
    [TaxYear] int NOT NULL,
    [FundTaxQuarterId] int NULL,
    [PeriodEnd] date NOT NULL,
    [Lines] int NOT NULL,
    [InvestorNumbersMissing] int NOT NULL,
    [Sha256] binary(32) NOT NULL,
    [MadeByUserId] int NOT NULL,
    [MadeByName] nvarchar(200) NOT NULL,
    [MadeAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_InlandRevenueFiles] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_InlandRevenueFiles_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_InlandRevenueFiles_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_InlandRevenueFiles_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_InlandRevenueFiles_ManagedFunds_TenantId_ManagedFundId]
        FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]),
    CONSTRAINT [FK_InlandRevenueFiles_FundTaxQuarters_TenantId_FundTaxQuarterId]
        FOREIGN KEY ([TenantId], [FundTaxQuarterId]) REFERENCES [FundTaxQuarters] ([TenantId], [Id]),
    CONSTRAINT [FK_InlandRevenueFiles_Users_TenantId_MadeByUserId]
        FOREIGN KEY ([TenantId], [MadeByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    -- 0 periodic return, 1 annual reconciliation, 2 investor certificates.
    CONSTRAINT [CK_InlandRevenueFiles_Kind] CHECK ([Kind] BETWEEN 0 AND 2),
    CONSTRAINT [CK_InlandRevenueFiles_Quarter] CHECK (
        ([Kind] = 0 AND [FundTaxQuarterId] IS NOT NULL) OR ([Kind] <> 0 AND [FundTaxQuarterId] IS NULL)),
    CONSTRAINT [CK_InlandRevenueFiles_Lines] CHECK ([Lines] >= 1),
    CONSTRAINT [CK_InlandRevenueFiles_InvestorNumbersMissing] CHECK ([InvestorNumbersMissing] BETWEEN 0 AND [Lines])
);

CREATE INDEX [IX_InlandRevenueFiles_ManagedFundId_TaxYear_MadeAt] ON [InlandRevenueFiles] ([ManagedFundId], [TaxYear], [MadeAt]);
CREATE INDEX [IX_InlandRevenueFiles_FundTaxQuarterId] ON [InlandRevenueFiles] ([FundTaxQuarterId]);
CREATE INDEX [IX_InlandRevenueFiles_MadeByUserId] ON [InlandRevenueFiles] ([MadeByUserId]);

-- R15, R23, R40: a statement that a person asks for, a notice made by an event only, and a report of the firm.
IF NOT EXISTS (SELECT 1 FROM [Reports] WHERE [Code] = N'customer-fund-tax-statement')
    INSERT INTO [Reports] ([PublicId], [Code], [Name], [Function], [Scope], [AllowedTriggers], [IsActive]) VALUES
        ('431c6a98-275f-4e9a-960e-dafd251fc316', N'customer-fund-tax-statement', N'Fund Tax Statement',
         N'The income that the firm''s managed funds attributed to one Customer in one tax year, with the rate, the tax paid for them and the credits.', N'Customer', N'["manual"]', 1);
IF NOT EXISTS (SELECT 1 FROM [Reports] WHERE [Code] = N'customer-fund-exit-notice')
    INSERT INTO [Reports] ([PublicId], [Code], [Name], [Function], [Scope], [AllowedTriggers], [IsActive]) VALUES
        ('31083fa9-e73d-4366-bdb1-1bf4709e8575', N'customer-fund-exit-notice', N'Fund Exit Notice',
         N'A notice to a Customer who left a managed fund of the firm of the income of the quarter that the fund did not tax.', N'Customer', N'["event"]', 1);
IF NOT EXISTS (SELECT 1 FROM [Reports] WHERE [Code] = N'fund-tax-return-report')
    INSERT INTO [Reports] ([PublicId], [Code], [Name], [Function], [Scope], [AllowedTriggers], [IsActive]) VALUES
        ('51870a5a-dcb7-4361-aa6b-96f56bca8c9b', N'fund-tax-return-report', N'Fund Tax Return Report',
         N'The tax of one managed fund of the firm for one tax year: the figures of each quarter and of the year, as the firm returns them to Inland Revenue.', N'Tenant', N'["manual"]', 1);
