-- Assignments that follow advice (docs/features/advice-assignments.md §6).
-- How an assignment ended, the lines that say which advice an assignment follows, the setting of a Tenant that a portfolio is
-- assigned only on advice, and the advice record an order comes from. That a recommendation is of a record in force of the
-- account's Customer, for that account or for a new one, that a recommendation for a new account serves one account, and that
-- the advice record of an order is given and of the account's Customer need a read and are held by Application. Every FK is
-- RESTRICT. Forward only, no back-fill (R17): an assignment removed before this script has no time, no caller and no kind, no
-- assignment has a line, no order names a record, and every Tenant has the setting off with 12 months.

-- R16: when an assignment ended, who ended it and how. RemovedBy is a text, as AssignedBy is: a SystemAdmin, who has no
-- Tenant, removes assignments too.
ALTER TABLE [AccountPortfolioAssignments] ADD
    [RemovedAt] datetimeoffset NULL,
    [RemovedBy] nvarchar(450) NULL,
    [RemovalKind] tinyint NULL,
    -- 0 Unassigned, 1 Replaced, 2 PortfolioDisabled.
    CONSTRAINT [CK_AccountPortfolioAssignments_RemovalKind] CHECK ([RemovalKind] BETWEEN 0 AND 2),
    CONSTRAINT [CK_AccountPortfolioAssignments_Removal] CHECK (
        ([RemovedAt] IS NULL AND [RemovalKind] IS NULL)
        OR ([Status] <> 0 AND [RemovedAt] IS NOT NULL AND [RemovalKind] IS NOT NULL));

-- R4, R5: a line is added and never changed. No PublicId and no RowVersion: a line is never addressed over HTTP.
CREATE TABLE [AssignmentAdviceLinks] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [AssignmentId] int NOT NULL,
    [RecommendationId] int NULL,
    [Note] nvarchar(1000) NULL,
    [LinkedByUserId] int NOT NULL,
    [LinkedByName] nvarchar(200) NOT NULL,
    [LinkedAt] datetimeoffset NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_AssignmentAdviceLinks] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AssignmentAdviceLinks_AccountPortfolioAssignments_TenantId_AssignmentId]
        FOREIGN KEY ([TenantId], [AssignmentId]) REFERENCES [AccountPortfolioAssignments] ([TenantId], [Id]),
    CONSTRAINT [FK_AssignmentAdviceLinks_AdviceRecommendations_TenantId_RecommendationId]
        FOREIGN KEY ([TenantId], [RecommendationId]) REFERENCES [AdviceRecommendations] ([TenantId], [Id]),
    CONSTRAINT [FK_AssignmentAdviceLinks_Users_TenantId_LinkedByUserId]
        FOREIGN KEY ([TenantId], [LinkedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [CK_AssignmentAdviceLinks_Line] CHECK ([RecommendationId] IS NOT NULL OR [Note] IS NOT NULL)
);

CREATE INDEX [IX_AssignmentAdviceLinks_AssignmentId_LinkedAt] ON [AssignmentAdviceLinks] ([AssignmentId], [LinkedAt]);
CREATE INDEX [IX_AssignmentAdviceLinks_RecommendationId] ON [AssignmentAdviceLinks] ([RecommendationId]);
CREATE INDEX [IX_AssignmentAdviceLinks_LinkedByUserId] ON [AssignmentAdviceLinks] ([LinkedByUserId]);

-- R12: the advice settings of a Tenant.
ALTER TABLE [Tenants] ADD
    [AssignmentNeedsAdvice] bit NOT NULL CONSTRAINT [DF_Tenants_AssignmentNeedsAdvice] DEFAULT (0),
    [AdviceMonths] int NOT NULL CONSTRAINT [DF_Tenants_AdviceMonths] DEFAULT (12),
    CONSTRAINT [CK_Tenants_AdviceMonths] CHECK ([AdviceMonths] BETWEEN 1 AND 120);

-- R21: the advice record an order comes from.
ALTER TABLE [Orders] ADD
    [AdviceRecordId] int NULL,
    CONSTRAINT [FK_Orders_AdviceRecords_TenantId_AdviceRecordId]
        FOREIGN KEY ([TenantId], [AdviceRecordId]) REFERENCES [AdviceRecords] ([TenantId], [Id]);

CREATE INDEX [IX_Orders_AdviceRecordId] ON [Orders] ([AdviceRecordId]);
