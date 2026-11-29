-- Period close (docs/features/period-close.md §6.1).
-- Each Tenant has a close date, or none (R4). A TenantAdmin changes it with one command, and every change leaves one
-- CloseDateChanges row in the same database transaction (R8, R9). No row of that table is updated or deleted.
-- No change to Transactions or its legs: the guard on bookedAt and on reverse is in the handlers (R14, R20), since a
-- CHECK cannot read another table and the seeds write dated rows directly (R19).
-- Forward only, no back-fill: every Tenant that exists starts with no close date (R33).
-- The applicator runs this script without a surrounding transaction.

-- R4: the close date, a date or none. No default.
ALTER TABLE [Tenants] ADD [ClosedThrough] date NULL;

CREATE TABLE [CloseDateChanges] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [Kind] int NOT NULL,
    [ClosedThroughBefore] date NULL,
    [ClosedThroughAfter] date NULL,
    [Note] nvarchar(200) NULL,
    [ChangedByUserId] int NOT NULL,
    [ChangedAt] datetimeoffset NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_CloseDateChanges] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_CloseDateChanges_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_CloseDateChanges_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_CloseDateChanges_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    -- R1: a TenantAdmin of the Tenant changes the date.
    CONSTRAINT [FK_CloseDateChanges_Users_TenantId_ChangedByUserId]
        FOREIGN KEY ([TenantId], [ChangedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    -- CloseDateChangeKind: Close 0, Reopen 1.
    CONSTRAINT [CK_CloseDateChanges_Kind] CHECK ([Kind] BETWEEN 0 AND 1),
    -- R8: a close sets a date later than the one before, or the first date.
    CONSTRAINT [CK_CloseDateChanges_Close] CHECK (
        [Kind] <> 0
        OR ([ClosedThroughAfter] IS NOT NULL
            AND ([ClosedThroughBefore] IS NULL OR [ClosedThroughBefore] < [ClosedThroughAfter]))),
    -- R8: a reopening moves a date back, or to none, and has a note.
    CONSTRAINT [CK_CloseDateChanges_Reopen] CHECK (
        [Kind] <> 1
        OR ([ClosedThroughBefore] IS NOT NULL AND [Note] IS NOT NULL
            AND ([ClosedThroughAfter] IS NULL OR [ClosedThroughAfter] < [ClosedThroughBefore])))
);

-- R30: the records of a Tenant, newest first.
CREATE INDEX [IX_CloseDateChanges_TenantId_ChangedAt] ON [CloseDateChanges] ([TenantId], [ChangedAt] DESC);

-- R22: FillBreakHoldReason gains PeriodClosed 3 (AccountClosed 0, LaterActivity 1, InsufficientCash 2).
ALTER TABLE [OrderFills] DROP CONSTRAINT [CK_OrderFills_BreakHoldReason];
ALTER TABLE [OrderFills] ADD CONSTRAINT [CK_OrderFills_BreakHoldReason] CHECK ([BreakHoldReason] BETWEEN 0 AND 3);
