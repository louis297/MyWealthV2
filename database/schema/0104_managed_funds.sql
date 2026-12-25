-- Managed funds (docs/features/managed-funds.md §6, ADR 0023).
-- A managed fund is a record of a Tenant. An Account belongs to one Customer or to one fund, never to both and never to
-- neither. A bank account row and a safekeeping account row belong to the Tenant's own pool, or to the pool of a fund.
-- The dividend receipt of a fund is stored on the entitlement of its account. Statement lines gain the match method
-- Interest (8) and the unmatched reason NoFundAccount (16). No back-fill: every existing row has no fund. Forward only.
-- The applicator runs this script without a surrounding transaction. Statements that name a column added here run
-- inside EXEC, so each batch compiles before the column exists.

-- R3, R4, R7. The database collation compares the name without regard to case.
CREATE TABLE [ManagedFunds] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [Name] nvarchar(200) NOT NULL,
    [BaseCurrency] char(3) NOT NULL,
    [StartDate] date NOT NULL,
    [SupervisorName] nvarchar(200) NULL,
    [CustodianName] nvarchar(200) NULL,
    [Status] int NOT NULL,
    [IsActive] AS ISNULL(CAST(CASE WHEN [Status] = 0 THEN 1 ELSE 0 END AS bit), 0) PERSISTED,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_ManagedFunds] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_ManagedFunds_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_ManagedFunds_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [UQ_ManagedFunds_TenantId_Name] UNIQUE ([TenantId], [Name]),
    CONSTRAINT [FK_ManagedFunds_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_ManagedFunds_Currencies_BaseCurrency] FOREIGN KEY ([BaseCurrency]) REFERENCES [Currencies] ([Code]),
    CONSTRAINT [CK_ManagedFunds_Status] CHECK ([Status] BETWEEN 0 AND 1)
);

-- R10: CustomerId becomes optional; its index and FK are dropped while the column changes.
ALTER TABLE [Accounts] DROP CONSTRAINT [FK_Accounts_Users_TenantId_CustomerId];
DROP INDEX [IX_Accounts_TenantId_CustomerId] ON [Accounts];
ALTER TABLE [Accounts] ALTER COLUMN [CustomerId] int NULL;
ALTER TABLE [Accounts] ADD CONSTRAINT [FK_Accounts_Users_TenantId_CustomerId]
    FOREIGN KEY ([TenantId], [CustomerId]) REFERENCES [Users] ([TenantId], [Id]);
CREATE INDEX [IX_Accounts_TenantId_CustomerId] ON [Accounts] ([TenantId], [CustomerId]);

ALTER TABLE [Accounts] ADD [ManagedFundId] int NULL;
EXEC(N'
ALTER TABLE [Accounts] ADD CONSTRAINT [FK_Accounts_ManagedFunds_TenantId_ManagedFundId]
    FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]);
-- R10: exactly one owner.
ALTER TABLE [Accounts] ADD CONSTRAINT [CK_Accounts_Owner] CHECK (
    ([CustomerId] IS NOT NULL AND [ManagedFundId] IS NULL) OR ([CustomerId] IS NULL AND [ManagedFundId] IS NOT NULL));
-- R11: a fund account is Custodial (1) and Brokerage (2), one per fund and currency, Open or Closed.
ALTER TABLE [Accounts] ADD CONSTRAINT [CK_Accounts_FundAccount] CHECK (
    [ManagedFundId] IS NULL OR ([CustodyMode] = 1 AND [Type] = 2));
CREATE UNIQUE INDEX [UX_Accounts_ManagedFundId_Currency] ON [Accounts] ([ManagedFundId], [Currency])
    WHERE [ManagedFundId] IS NOT NULL;
');

-- R17: a fund bank account is a row beside the client money accounts. One active per pool and currency; the unique
-- index on the active account number stays, over both kinds.
ALTER TABLE [ClientMoneyAccounts] ADD [ManagedFundId] int NULL;
DROP INDEX [UX_ClientMoneyAccounts_TenantId_Currency_Active] ON [ClientMoneyAccounts];
EXEC(N'
ALTER TABLE [ClientMoneyAccounts] ADD CONSTRAINT [FK_ClientMoneyAccounts_ManagedFunds_TenantId_ManagedFundId]
    FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]);
CREATE UNIQUE INDEX [UX_ClientMoneyAccounts_TenantId_Currency_Active] ON [ClientMoneyAccounts] ([TenantId], [Currency])
    WHERE [IsActive] = 1 AND [ManagedFundId] IS NULL;
CREATE UNIQUE INDEX [UX_ClientMoneyAccounts_ManagedFundId_Currency_Active] ON [ClientMoneyAccounts] ([ManagedFundId], [Currency])
    WHERE [IsActive] = 1 AND [ManagedFundId] IS NOT NULL;
');

-- R18: a fund safekeeping account, in the same way.
ALTER TABLE [SafekeepingAccounts] ADD [ManagedFundId] int NULL;
DROP INDEX [UX_SafekeepingAccounts_TenantId_Currency_Active] ON [SafekeepingAccounts];
EXEC(N'
ALTER TABLE [SafekeepingAccounts] ADD CONSTRAINT [FK_SafekeepingAccounts_ManagedFunds_TenantId_ManagedFundId]
    FOREIGN KEY ([TenantId], [ManagedFundId]) REFERENCES [ManagedFunds] ([TenantId], [Id]);
CREATE UNIQUE INDEX [UX_SafekeepingAccounts_TenantId_Currency_Active] ON [SafekeepingAccounts] ([TenantId], [Currency])
    WHERE [IsActive] = 1 AND [ManagedFundId] IS NULL;
CREATE UNIQUE INDEX [UX_SafekeepingAccounts_ManagedFundId_Currency_Active] ON [SafekeepingAccounts] ([ManagedFundId], [Currency])
    WHERE [IsActive] = 1 AND [ManagedFundId] IS NOT NULL;
');

-- R28: the receipt of a fund account's dividend entitlement, a line of the fund's bank account, with its amount.
ALTER TABLE [CorporateActionEntitlements] ADD
    [ReceiptLineId] int NULL,
    [ReceivedAmount] decimal(18, 4) NULL;
EXEC(N'
ALTER TABLE [CorporateActionEntitlements] ADD CONSTRAINT [FK_CorporateActionEntitlements_BankStatementLines_TenantId_ReceiptLineId]
    FOREIGN KEY ([TenantId], [ReceiptLineId]) REFERENCES [BankStatementLines] ([TenantId], [Id]);
ALTER TABLE [CorporateActionEntitlements] ADD CONSTRAINT [CK_CorporateActionEntitlements_Receipt] CHECK (
    ([ReceiptLineId] IS NULL AND [ReceivedAmount] IS NULL) OR ([ReceiptLineId] IS NOT NULL AND [ReceivedAmount] IS NOT NULL));
CREATE UNIQUE INDEX [UX_CorporateActionEntitlements_ReceiptLineId] ON [CorporateActionEntitlements] ([ReceiptLineId])
    WHERE [ReceiptLineId] IS NOT NULL;
');

-- R23: the match method Interest (8) and the unmatched reason NoFundAccount (16).
ALTER TABLE [BankStatementLines] DROP CONSTRAINT [CK_BankStatementLines_MatchMethod];
ALTER TABLE [BankStatementLines] DROP CONSTRAINT [CK_BankStatementLines_UnmatchedReason];
ALTER TABLE [BankStatementLines] ADD CONSTRAINT [CK_BankStatementLines_MatchMethod] CHECK ([MatchMethod] BETWEEN 0 AND 8);
ALTER TABLE [BankStatementLines] ADD CONSTRAINT [CK_BankStatementLines_UnmatchedReason] CHECK ([UnmatchedReason] BETWEEN 0 AND 16);
