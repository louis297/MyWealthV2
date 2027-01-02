-- A dividend that two people end after it went ex (docs/features/dividends.md §4.14, §6.3).
-- The proposal and the approval on the dividend, and the reason of an entitlement that was ended. A dividend that was ended with nothing
-- booked from it is Cancelled and keeps the time at which it went ex, so the ex-date is free for the right one (the filtered unique index
-- of script 0050 leaves out what is Cancelled). Forward only, no back-fill: no dividend was ended before.

-- R67, R68: why, who proposed it, and the second person who approved it.
ALTER TABLE [CorporateActions] ADD
    [EndReason] nvarchar(200) NULL,
    [EndProposedByUserId] int NULL,
    [EndProposedAt] datetimeoffset NULL,
    [EndedByUserId] int NULL,
    [EndedAt] datetimeoffset NULL;
ALTER TABLE [CorporateActions] DROP CONSTRAINT [CK_CorporateActions_EffectiveAt];
EXEC(N'
ALTER TABLE [CorporateActions] ADD CONSTRAINT [FK_CorporateActions_Users_TenantId_EndProposedByUserId]
    FOREIGN KEY ([TenantId], [EndProposedByUserId]) REFERENCES [Users] ([TenantId], [Id]);
ALTER TABLE [CorporateActions] ADD CONSTRAINT [FK_CorporateActions_Users_TenantId_EndedByUserId]
    FOREIGN KEY ([TenantId], [EndedByUserId]) REFERENCES [Users] ([TenantId], [Id]);
ALTER TABLE [CorporateActions] ADD CONSTRAINT [CK_CorporateActions_End] CHECK (
    ([EndReason] IS NULL AND [EndProposedByUserId] IS NULL AND [EndProposedAt] IS NULL AND [EndedByUserId] IS NULL AND [EndedAt] IS NULL)
    OR ([Kind] = 3 AND [EndReason] IS NOT NULL AND [EndProposedByUserId] IS NOT NULL AND [EndProposedAt] IS NOT NULL
        AND (([EndedByUserId] IS NULL AND [EndedAt] IS NULL)
            OR ([EndedByUserId] IS NOT NULL AND [EndedAt] IS NOT NULL AND [EndedByUserId] <> [EndProposedByUserId]))));
-- R69: Cancelled before it took effect, or an ended dividend, which had.
ALTER TABLE [CorporateActions] ADD CONSTRAINT [CK_CorporateActions_EffectiveAt] CHECK (
    ([Status] IN (1, 2) AND [EffectiveAt] IS NOT NULL) OR ([Status] = 0 AND [EffectiveAt] IS NULL)
    OR ([Status] = 3 AND (([EffectiveAt] IS NULL AND [EndedAt] IS NULL) OR ([EffectiveAt] IS NOT NULL AND [EndedAt] IS NOT NULL))));
');

-- R68. EntitlementReason: NoHolding 0, TooSmall 1, NothingToPay 2, Ended 3. Only an entitlement of a dividend that has no receipt is ended.
ALTER TABLE [CorporateActionEntitlements] DROP CONSTRAINT [CK_CorporateActionEntitlements_Reason];
ALTER TABLE [CorporateActionEntitlements] ADD CONSTRAINT [CK_CorporateActionEntitlements_Reason] CHECK ([Reason] BETWEEN 0 AND 3);
ALTER TABLE [CorporateActionEntitlements] ADD CONSTRAINT [CK_CorporateActionEntitlements_Ended] CHECK (
    [Reason] IS NULL OR [Reason] <> 3 OR ([EntitledQuantity] IS NOT NULL AND [ReceiptLineId] IS NULL));
