-- Advisory fee at account closure (docs/features/advisory-fee-at-closure.md §6.1).
-- The request of an account closure takes the advisory fee before it works out the payout. Its fee step is stored as an
-- advisory fee run with the trigger AccountClosure (2), which names the Account and the requester (R6). The closure keeps
-- the advisory fee it collected and the advisory fee it waived; only a closure without a payout waives (R7, R8, R14).
-- Forward only, no back-fill: every existing run names no Account, and every existing closure collected and waived 0.
-- The applicator runs this script without a surrounding transaction.

-- R6: the Account of a closure run.
ALTER TABLE [AdvisoryFeeRuns] ADD [AccountId] int NULL;

-- R14: what the request of a closure collected and waived.
ALTER TABLE [AccountClosures] ADD
    [AdvisoryFeeCollected] decimal(18, 4) NOT NULL CONSTRAINT [DF_AccountClosures_AdvisoryFeeCollected] DEFAULT 0,
    [AdvisoryFeeWaived] decimal(18, 4) NOT NULL CONSTRAINT [DF_AccountClosures_AdvisoryFeeWaived] DEFAULT 0;

-- R6: trigger AccountClosure = 2. CK_AdvisoryFeeRuns_RanBy stays: a closure run has a person.
ALTER TABLE [AdvisoryFeeRuns] DROP CONSTRAINT [CK_AdvisoryFeeRuns_Trigger];
ALTER TABLE [AdvisoryFeeRuns] ADD CONSTRAINT [CK_AdvisoryFeeRuns_Trigger] CHECK ([Trigger] BETWEEN 0 AND 2);

-- The script is one batch, so the statements that name the new columns run through EXEC.
EXEC(N'
ALTER TABLE [AdvisoryFeeRuns] ADD CONSTRAINT [FK_AdvisoryFeeRuns_Accounts_TenantId_AccountId]
    FOREIGN KEY ([TenantId], [AccountId]) REFERENCES [Accounts] ([TenantId], [Id]);
-- R6: a run names an Account if and only if its trigger is AccountClosure.
ALTER TABLE [AdvisoryFeeRuns] ADD CONSTRAINT [CK_AdvisoryFeeRuns_Account] CHECK (
    ([Trigger] = 2 AND [AccountId] IS NOT NULL) OR ([Trigger] <> 2 AND [AccountId] IS NULL));

ALTER TABLE [AccountClosures] ADD CONSTRAINT [CK_AccountClosures_AdvisoryFeeCollected] CHECK ([AdvisoryFeeCollected] >= 0);
ALTER TABLE [AccountClosures] ADD CONSTRAINT [CK_AccountClosures_AdvisoryFeeWaived] CHECK ([AdvisoryFeeWaived] >= 0);
-- R8: a closure that waived has no payout.
ALTER TABLE [AccountClosures] ADD CONSTRAINT [CK_AccountClosures_WaivedWithoutPayout]
    CHECK ([AdvisoryFeeWaived] = 0 OR [PayoutAmount] = 0);
');
