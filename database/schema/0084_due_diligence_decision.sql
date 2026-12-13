-- Due diligence decision and the gate (docs/features/due-diligence-decision.md §6).
-- A submission gets a status: in preparation, submitted, approved, declined or discarded. It keeps who submitted,
-- returned, decided and discarded it, each with the name as it was, the level and the risk rating of an approval, the
-- Adviser at the decision, and the verifications it rests on. A record keeps its status, the state of a change that
-- waits beside an approval, and the time either last changed. Every Tenant gets a list of risk ratings; a Customer
-- may get restrictions. Every FK is RESTRICT. No back-fill beyond what the columns need: every record and submission
-- that exists is in preparation, every Tenant that exists gets the starting list, nobody is approved or restricted
-- (R29).

ALTER TABLE [DueDiligenceRecords] ADD
    [Status] int NOT NULL CONSTRAINT [DF_DueDiligenceRecords_Status] DEFAULT (0),
    [ChangeStatus] int NULL,
    [StatusAt] datetimeoffset NOT NULL CONSTRAINT [DF_DueDiligenceRecords_StatusAt] DEFAULT (SYSDATETIMEOFFSET());

EXEC(N'
UPDATE [DueDiligenceRecords] SET [StatusAt] = COALESCE([LastModified], [Created]);

-- R5: a record is InPreparation, Submitted, Approved or Declined; a change waits only beside an approval and is
-- InPreparation, Submitted or Declined.
ALTER TABLE [DueDiligenceRecords] ADD
    CONSTRAINT [CK_DueDiligenceRecords_Status] CHECK ([Status] BETWEEN 0 AND 3),
    CONSTRAINT [CK_DueDiligenceRecords_ChangeStatus] CHECK (
        [ChangeStatus] IS NULL OR ([Status] = 2 AND [ChangeStatus] IN (0, 1, 3)));

CREATE INDEX [IX_DueDiligenceRecords_TenantId_Status] ON [DueDiligenceRecords] ([TenantId], [Status]);
');

ALTER TABLE [DueDiligenceSubmissions] ADD
    [Status] int NOT NULL CONSTRAINT [DF_DueDiligenceSubmissions_Status] DEFAULT (0),
    [SubmittedByUserId] int NULL,
    [SubmittedByName] nvarchar(200) NULL,
    [SubmittedAt] datetimeoffset NULL,
    [ReturnedByUserId] int NULL,
    [ReturnedByName] nvarchar(200) NULL,
    [ReturnedAt] datetimeoffset NULL,
    [ReturnNote] nvarchar(1000) NULL,
    [DecidedByUserId] int NULL,
    [DecidedByName] nvarchar(200) NULL,
    [DecidedAt] datetimeoffset NULL,
    [DecisionNote] nvarchar(1000) NULL,
    [Level] int NULL,
    [RiskRatingName] nvarchar(50) NULL,
    [RiskRatingBand] int NULL,
    [RiskRatingReason] nvarchar(1000) NULL,
    [AdviserUserId] int NULL,
    [AdviserName] nvarchar(200) NULL,
    [DiscardedByUserId] int NULL,
    [DiscardedAt] datetimeoffset NULL;

EXEC(N'
ALTER TABLE [DueDiligenceSubmissions] ADD
    CONSTRAINT [FK_DueDiligenceSubmissions_Users_TenantId_SubmittedByUserId]
        FOREIGN KEY ([TenantId], [SubmittedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceSubmissions_Users_TenantId_ReturnedByUserId]
        FOREIGN KEY ([TenantId], [ReturnedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceSubmissions_Users_TenantId_DecidedByUserId]
        FOREIGN KEY ([TenantId], [DecidedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceSubmissions_Users_TenantId_AdviserUserId]
        FOREIGN KEY ([TenantId], [AdviserUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceSubmissions_Users_TenantId_DiscardedByUserId]
        FOREIGN KEY ([TenantId], [DiscardedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    -- R4: five statuses.
    CONSTRAINT [CK_DueDiligenceSubmissions_Status] CHECK ([Status] BETWEEN 0 AND 4),
    -- R9, R10: who submitted and when, exactly while it is submitted or decided.
    CONSTRAINT [CK_DueDiligenceSubmissions_Submit] CHECK (
        ([Status] IN (1, 2, 3) AND [SubmittedByUserId] IS NOT NULL AND [SubmittedByName] IS NOT NULL AND [SubmittedAt] IS NOT NULL)
        OR ([Status] NOT IN (1, 2, 3) AND [SubmittedByUserId] IS NULL AND [SubmittedByName] IS NULL AND [SubmittedAt] IS NULL)),
    -- R10: the last return, whole or not at all.
    CONSTRAINT [CK_DueDiligenceSubmissions_Return] CHECK (
        ([ReturnedByUserId] IS NULL AND [ReturnedByName] IS NULL AND [ReturnedAt] IS NULL AND [ReturnNote] IS NULL)
        OR ([ReturnedByUserId] IS NOT NULL AND [ReturnedByName] IS NOT NULL AND [ReturnedAt] IS NOT NULL AND [ReturnNote] IS NOT NULL)),
    -- R20: who decided, when, and the Adviser of that day, exactly when it is decided.
    CONSTRAINT [CK_DueDiligenceSubmissions_Decision] CHECK (
        ([Status] IN (2, 3) AND [DecidedByUserId] IS NOT NULL AND [DecidedByName] IS NOT NULL AND [DecidedAt] IS NOT NULL
            AND [AdviserUserId] IS NOT NULL AND [AdviserName] IS NOT NULL)
        OR ([Status] NOT IN (2, 3) AND [DecidedByUserId] IS NULL AND [DecidedByName] IS NULL AND [DecidedAt] IS NULL
            AND [DecisionNote] IS NULL AND [AdviserUserId] IS NULL AND [AdviserName] IS NULL)),
    -- R15, R16, R18, R19: an approval has a level, a rating with its band and a reason; a decline none of them.
    CONSTRAINT [CK_DueDiligenceSubmissions_Approval] CHECK (
        ([Status] = 2 AND [Level] IS NOT NULL AND [RiskRatingName] IS NOT NULL AND [RiskRatingBand] IS NOT NULL AND [RiskRatingReason] IS NOT NULL)
        OR ([Status] <> 2 AND [Level] IS NULL AND [RiskRatingName] IS NULL AND [RiskRatingBand] IS NULL AND [RiskRatingReason] IS NULL)),
    -- R18: Standard only; Enhanced and Simplified are reserved.
    CONSTRAINT [CK_DueDiligenceSubmissions_Level] CHECK ([Level] = 0),
    CONSTRAINT [CK_DueDiligenceSubmissions_RiskRatingBand] CHECK ([RiskRatingBand] BETWEEN 0 AND 2),
    -- R16: a decline says why.
    CONSTRAINT [CK_DueDiligenceSubmissions_DecisionNote] CHECK ([Status] <> 3 OR [DecisionNote] IS NOT NULL),
    -- R12: who discarded it and when, exactly when it is discarded; never the first submission.
    CONSTRAINT [CK_DueDiligenceSubmissions_Discard] CHECK (
        ([Status] = 4 AND [DiscardedByUserId] IS NOT NULL AND [DiscardedAt] IS NOT NULL)
        OR ([Status] <> 4 AND [DiscardedByUserId] IS NULL AND [DiscardedAt] IS NULL)),
    CONSTRAINT [CK_DueDiligenceSubmissions_DiscardedNumber] CHECK ([Status] <> 4 OR [Number] > 1);

-- R4: at most one submission of a record is in preparation or submitted.
CREATE UNIQUE INDEX [UX_DueDiligenceSubmissions_RecordId_Open] ON [DueDiligenceSubmissions] ([RecordId])
    WHERE [Status] IN (0, 1);
');

-- R9: the verifications a submission rests on.
CREATE TABLE [DueDiligenceSubmissionVerifications] (
    [SubmissionId] int NOT NULL,
    [VerificationId] int NOT NULL,
    [TenantId] int NOT NULL,
    CONSTRAINT [PK_DueDiligenceSubmissionVerifications] PRIMARY KEY ([SubmissionId], [VerificationId]),
    CONSTRAINT [FK_DueDiligenceSubmissionVerifications_DueDiligenceSubmissions_TenantId_SubmissionId]
        FOREIGN KEY ([TenantId], [SubmissionId]) REFERENCES [DueDiligenceSubmissions] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceSubmissionVerifications_DueDiligenceVerifications_TenantId_VerificationId]
        FOREIGN KEY ([TenantId], [VerificationId]) REFERENCES [DueDiligenceVerifications] ([TenantId], [Id])
);

CREATE INDEX [IX_DueDiligenceSubmissionVerifications_VerificationId]
    ON [DueDiligenceSubmissionVerifications] ([VerificationId]);

-- R23: the risk ratings of a Tenant, 1 to 10 in an order, each name once.
CREATE TABLE [TenantRiskRatings] (
    [TenantId] int NOT NULL,
    [Position] int NOT NULL,
    [Name] nvarchar(50) NOT NULL,
    [Band] int NOT NULL,
    CONSTRAINT [PK_TenantRiskRatings] PRIMARY KEY ([TenantId], [Position]),
    CONSTRAINT [UQ_TenantRiskRatings_TenantId_Name] UNIQUE ([TenantId], [Name]),
    CONSTRAINT [FK_TenantRiskRatings_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [CK_TenantRiskRatings_Position] CHECK ([Position] BETWEEN 0 AND 9),
    CONSTRAINT [CK_TenantRiskRatings_Band] CHECK ([Band] BETWEEN 0 AND 2)
);

-- R24: every Tenant that exists gets the starting list.
INSERT INTO [TenantRiskRatings] ([TenantId], [Position], [Name], [Band])
SELECT [t].[Id], [r].[Position], [r].[Name], [r].[Band]
FROM [Tenants] AS [t]
CROSS JOIN (VALUES (0, N'Low', 0), (1, N'Medium', 1), (2, N'High', 2)) AS [r] ([Position], [Name], [Band]);

-- R30, R31: the restrictions of a Customer, never deleted; at most one in force.
CREATE TABLE [CustomerRestrictions] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [CustomerId] int NOT NULL,
    [Reason] nvarchar(1000) NOT NULL,
    [SetByUserId] int NOT NULL,
    [SetByName] nvarchar(200) NOT NULL,
    [SetAt] datetimeoffset NOT NULL,
    [LiftedByUserId] int NULL,
    [LiftedByName] nvarchar(200) NULL,
    [LiftedAt] datetimeoffset NULL,
    [LiftNote] nvarchar(1000) NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_CustomerRestrictions] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_CustomerRestrictions_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_CustomerRestrictions_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_CustomerRestrictions_Users_TenantId_CustomerId]
        FOREIGN KEY ([TenantId], [CustomerId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_CustomerRestrictions_Users_TenantId_SetByUserId]
        FOREIGN KEY ([TenantId], [SetByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_CustomerRestrictions_Users_TenantId_LiftedByUserId]
        FOREIGN KEY ([TenantId], [LiftedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    -- R31: a lift has who, when and a note, all of them.
    CONSTRAINT [CK_CustomerRestrictions_Lift] CHECK (
        ([LiftedByUserId] IS NULL AND [LiftedByName] IS NULL AND [LiftedAt] IS NULL AND [LiftNote] IS NULL)
        OR ([LiftedByUserId] IS NOT NULL AND [LiftedByName] IS NOT NULL AND [LiftedAt] IS NOT NULL AND [LiftNote] IS NOT NULL))
);

CREATE UNIQUE INDEX [UX_CustomerRestrictions_CustomerId_InForce] ON [CustomerRestrictions] ([CustomerId])
    WHERE [LiftedAt] IS NULL;

CREATE INDEX [IX_CustomerRestrictions_CustomerId_SetAt] ON [CustomerRestrictions] ([CustomerId], [SetAt]);

-- R33: the unmatched reason CustomerRestricted (15).
ALTER TABLE [BankStatementLines] DROP CONSTRAINT [CK_BankStatementLines_UnmatchedReason];

ALTER TABLE [BankStatementLines] ADD CONSTRAINT [CK_BankStatementLines_UnmatchedReason] CHECK ([UnmatchedReason] BETWEEN 0 AND 15);
