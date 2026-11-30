-- Stored valuations of closed days (docs/features/closed-day-valuations.md §6.1).
-- The valuation run stores each closed day of an External account, with the row and the marker it has for a Custodial
-- account (R6, R8), so Accounts.ValuedThrough is no longer null on an External account. The rule that it is never after
-- the close date of the Tenant reads another table, so it is held by the application (R7, R15, R16), not by a CHECK.
-- Forward only, no back-fill: no day is stored by the deploy (R24). No posted row and no stored valuation is touched.
-- The applicator runs this script without a surrounding transaction, so the step runs only while the CHECK exists.

IF EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE [parent_object_id] = OBJECT_ID(N'Accounts')
      AND [name] = N'CK_Accounts_ValuedThrough')
BEGIN
    ALTER TABLE [Accounts] DROP CONSTRAINT [CK_Accounts_ValuedThrough];
END;
