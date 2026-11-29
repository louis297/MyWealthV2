-- Ledger replay causes (docs/features/backdated-entries.md §6.1).
-- A hand entry on an External account and a hand reverse there cause a ledger replay in their own database transaction
-- (R18, R25). Their record names the cause, Entry 1 or Reversal 2, and the Transaction that caused it (R28).
-- Forward only, no back-fill: every existing record is a Repair (0) and names no Transaction (R34). No Transaction, leg
-- or Holdings row is touched.
-- The applicator runs this script without a surrounding transaction and in one batch, so every step only does what is
-- missing, and each statement that names the new column is dynamic, so the batch compiles before the column exists.

IF COL_LENGTH(N'LedgerReplays', N'CauseTransactionId') IS NULL
    ALTER TABLE [LedgerReplays] ADD [CauseTransactionId] int NULL;

-- R28: the entry or the Reversal, of the record's own Tenant.
IF OBJECT_ID(N'FK_LedgerReplays_Transactions_TenantId_CauseTransactionId', N'F') IS NULL
    EXEC(N'ALTER TABLE [LedgerReplays] ADD CONSTRAINT [FK_LedgerReplays_Transactions_TenantId_CauseTransactionId]
        FOREIGN KEY ([TenantId], [CauseTransactionId]) REFERENCES [Transactions] ([TenantId], [Id])');

-- R31: the ledgerReplay of the Transaction item reads the records a Transaction caused.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'LedgerReplays')
                                           AND [name] = N'IX_LedgerReplays_CauseTransactionId')
    EXEC(N'CREATE INDEX [IX_LedgerReplays_CauseTransactionId] ON [LedgerReplays] ([CauseTransactionId])
        WHERE [CauseTransactionId] IS NOT NULL');

-- R28: Repair 0, Entry 1, Reversal 2. A repair and an entry name their person; a Reversal by hand has one too, and the
-- CHECK leaves room for a flow that reverses its own write (roadmap LR4). A repair names no Transaction; an entry and a
-- reverse name theirs. The three CHECKs change together, so the last one marks the step as done.
IF OBJECT_ID(N'CK_LedgerReplays_CauseTransaction', N'C') IS NULL
BEGIN
    ALTER TABLE [LedgerReplays] DROP CONSTRAINT [CK_LedgerReplays_Cause];
    ALTER TABLE [LedgerReplays] ADD CONSTRAINT [CK_LedgerReplays_Cause] CHECK ([Cause] BETWEEN 0 AND 2);
    ALTER TABLE [LedgerReplays] DROP CONSTRAINT [CK_LedgerReplays_RanBy];
    ALTER TABLE [LedgerReplays] ADD CONSTRAINT [CK_LedgerReplays_RanBy]
        CHECK ([Cause] NOT IN (0, 1) OR [RanByUserId] IS NOT NULL);
    EXEC(N'ALTER TABLE [LedgerReplays] ADD CONSTRAINT [CK_LedgerReplays_CauseTransaction] CHECK (
        ([Cause] = 0 AND [CauseTransactionId] IS NULL) OR ([Cause] IN (1, 2) AND [CauseTransactionId] IS NOT NULL))');
END;
