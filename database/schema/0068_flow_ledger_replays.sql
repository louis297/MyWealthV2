-- Flow ledger replays (docs/features/outside-date-booking.md §6.1).
-- A fill or an in-kind transfer of a Custodial account that is booked on its outside date ends with a ledger replay of
-- its holding, recorded with the cause Entry 1, the flow's Transaction and no person (R22, R23). Only a Repair 0 must
-- name the person who ran it; before this script an Entry had to as well.
-- Forward only, no back-fill: every existing record already satisfies the new CHECK (R43). No Transaction, leg or
-- Holdings row is touched.
-- The applicator runs this script without a surrounding transaction and in one batch, so the step runs only when the
-- CHECK still has its old definition.

IF EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE [parent_object_id] = OBJECT_ID(N'LedgerReplays')
      AND [name] = N'CK_LedgerReplays_RanBy'
      AND [definition] <> N'([Cause]<>(0) OR [RanByUserId] IS NOT NULL)')
BEGIN
    ALTER TABLE [LedgerReplays] DROP CONSTRAINT [CK_LedgerReplays_RanBy];
    ALTER TABLE [LedgerReplays] ADD CONSTRAINT [CK_LedgerReplays_RanBy] CHECK ([Cause] <> 0 OR [RanByUserId] IS NOT NULL);
END;
