-- Advice records (docs/features/advice-records.md §6).
-- The record of one piece of advice that a person of a firm gave, or is preparing to give, to one Customer: the nature and
-- scope, the recommendations and the other advice, with what it rests on. A record that was given keeps what it was given
-- with: the fact find version, the assessment, the net worth, each portfolio as it was, and the names of the people.
-- NetWorthJson and PortfolioJson hold what a read returned, written once at the give and never queried. What a record needs
-- before it is given (R21), that a Change names another portfolio than the account follows, that a goal is of the Customer's
-- fact find and that a record is replaced by at most one given record are held by the domain. Every FK is RESTRICT.
-- Forward only, no back-fill: a Customer without a row has no advice record, and no fact find version is kept.

-- R28: when a given advice record first rested on the version. A kept version is never changed again.
ALTER TABLE [FactFindVersions] ADD [KeptAt] datetimeoffset NULL;

CREATE TABLE [AdviceRecords] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [CustomerId] int NOT NULL,
    [Status] tinyint NOT NULL,
    [Title] nvarchar(100) NOT NULL,
    [ScopeText] nvarchar(2000) NULL,
    [ScopeLimits] nvarchar(2000) NULL,
    [ScopeExplainedOn] date NULL,
    [ReplacesAdviceRecordId] int NULL,
    [ChangeFromEarlier] nvarchar(2000) NULL,
    [OtherAdvice] nvarchar(4000) NULL,
    [Conflicts] nvarchar(2000) NULL,
    [ExtraCare] nvarchar(2000) NULL,
    [UpdatedByUserId] int NOT NULL,
    [UpdatedAt] datetimeoffset NOT NULL,
    [GivenOn] date NULL,
    [GivenChannel] tinyint NULL,
    [GivenAt] datetimeoffset NULL,
    [GivenByUserId] int NULL,
    [GivenByName] nvarchar(200) NULL,
    [AdviserUserId] int NULL,
    [AdviserName] nvarchar(200) NULL,
    [FactFindVersionId] int NULL,
    [AssessmentId] int NULL,
    [ProfileName] nvarchar(50) NULL,
    [ProfileDescription] nvarchar(500) NULL,
    [NetWorthJson] nvarchar(max) NULL,
    [WithdrawnByUserId] int NULL,
    [WithdrawnByName] nvarchar(200) NULL,
    [WithdrawnAt] datetimeoffset NULL,
    [WithdrawalNote] nvarchar(1000) NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_AdviceRecords] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_AdviceRecords_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_AdviceRecords_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceRecords_Users_TenantId_CustomerId]
        FOREIGN KEY ([TenantId], [CustomerId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceRecords_Users_TenantId_UpdatedByUserId]
        FOREIGN KEY ([TenantId], [UpdatedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceRecords_Users_TenantId_GivenByUserId]
        FOREIGN KEY ([TenantId], [GivenByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceRecords_Users_TenantId_AdviserUserId]
        FOREIGN KEY ([TenantId], [AdviserUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceRecords_Users_TenantId_WithdrawnByUserId]
        FOREIGN KEY ([TenantId], [WithdrawnByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceRecords_AdviceRecords_TenantId_ReplacesAdviceRecordId]
        FOREIGN KEY ([TenantId], [ReplacesAdviceRecordId]) REFERENCES [AdviceRecords] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceRecords_FactFindVersions_TenantId_FactFindVersionId]
        FOREIGN KEY ([TenantId], [FactFindVersionId]) REFERENCES [FactFindVersions] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceRecords_RiskProfileAssessments_TenantId_AssessmentId]
        FOREIGN KEY ([TenantId], [AssessmentId]) REFERENCES [RiskProfileAssessments] ([TenantId], [Id]),
    -- R7: 0 InPreparation, 1 Given, 2 Withdrawn.
    CONSTRAINT [CK_AdviceRecords_Status] CHECK ([Status] BETWEEN 0 AND 2),
    -- R25: 0 InPerson, 1 Phone, 2 VideoCall, 3 Email, 4 Post, 5 Other.
    CONSTRAINT [CK_AdviceRecords_GivenChannel] CHECK ([GivenChannel] BETWEEN 0 AND 5),
    -- R27: what a give keeps is set with the status and not before. A record may rest on no fact find and no assessment.
    CONSTRAINT [CK_AdviceRecords_Given] CHECK (
        ([Status] = 0
            AND [GivenOn] IS NULL AND [GivenChannel] IS NULL AND [GivenAt] IS NULL
            AND [GivenByUserId] IS NULL AND [GivenByName] IS NULL
            AND [AdviserUserId] IS NULL AND [AdviserName] IS NULL
            AND [FactFindVersionId] IS NULL AND [AssessmentId] IS NULL
            AND [ProfileName] IS NULL AND [ProfileDescription] IS NULL
            AND [NetWorthJson] IS NULL)
        OR ([Status] <> 0
            AND [GivenOn] IS NOT NULL AND [GivenChannel] IS NOT NULL AND [GivenAt] IS NOT NULL
            AND [GivenByUserId] IS NOT NULL AND [GivenByName] IS NOT NULL
            AND [AdviserUserId] IS NOT NULL AND [AdviserName] IS NOT NULL
            AND [NetWorthJson] IS NOT NULL)),
    -- R10, R25: advice is given after its nature and scope was explained.
    CONSTRAINT [CK_AdviceRecords_Scope] CHECK (
        [Status] = 0
        OR ([ScopeText] IS NOT NULL AND [ScopeExplainedOn] IS NOT NULL
            AND ([GivenOn] IS NULL OR [ScopeExplainedOn] <= [GivenOn]))),
    -- R35: who, when and why, on a withdrawn record and on no other.
    CONSTRAINT [CK_AdviceRecords_Withdrawal] CHECK (
        ([Status] <> 2 AND [WithdrawnByUserId] IS NULL AND [WithdrawnByName] IS NULL
            AND [WithdrawnAt] IS NULL AND [WithdrawalNote] IS NULL)
        OR ([Status] = 2 AND [WithdrawnByUserId] IS NOT NULL AND [WithdrawnByName] IS NOT NULL
            AND [WithdrawnAt] IS NOT NULL AND [WithdrawalNote] IS NOT NULL)),
    CONSTRAINT [CK_AdviceRecords_Profile] CHECK (
        ([AssessmentId] IS NULL AND [ProfileName] IS NULL) OR ([AssessmentId] IS NOT NULL AND [ProfileName] IS NOT NULL)),
    -- R16.
    CONSTRAINT [CK_AdviceRecords_ChangeFromEarlier] CHECK (
        [ReplacesAdviceRecordId] IS NOT NULL OR [ChangeFromEarlier] IS NULL),
    CONSTRAINT [CK_AdviceRecords_Replaces] CHECK ([ReplacesAdviceRecordId] <> [Id])
);

CREATE INDEX [IX_AdviceRecords_CustomerId_Status] ON [AdviceRecords] ([CustomerId], [Status]);
CREATE INDEX [IX_AdviceRecords_TenantId_Status_GivenAt] ON [AdviceRecords] ([TenantId], [Status], [GivenAt]);
CREATE INDEX [IX_AdviceRecords_ReplacesAdviceRecordId] ON [AdviceRecords] ([ReplacesAdviceRecordId]);
CREATE INDEX [IX_AdviceRecords_UpdatedByUserId] ON [AdviceRecords] ([UpdatedByUserId]);
CREATE INDEX [IX_AdviceRecords_GivenByUserId] ON [AdviceRecords] ([GivenByUserId]);
CREATE INDEX [IX_AdviceRecords_AdviserUserId] ON [AdviceRecords] ([AdviserUserId]);
CREATE INDEX [IX_AdviceRecords_WithdrawnByUserId] ON [AdviceRecords] ([WithdrawnByUserId]);
CREATE INDEX [IX_AdviceRecords_FactFindVersionId] ON [AdviceRecords] ([FactFindVersionId]);
CREATE INDEX [IX_AdviceRecords_AssessmentId] ON [AdviceRecords] ([AssessmentId]);

-- R11: AccountId null is a new account that the Customer does not have yet.
CREATE TABLE [AdviceRecommendations] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [AdviceRecordId] int NOT NULL,
    [Position] int NOT NULL,
    [AccountId] int NULL,
    [Action] tinyint NOT NULL,
    [PortfolioId] int NULL,
    [Reasons] nvarchar(2000) NULL,
    [Benefits] nvarchar(2000) NULL,
    [Risks] nvarchar(2000) NULL,
    [Alternatives] nvarchar(2000) NULL,
    [WhatChanges] nvarchar(2000) NULL,
    [DepartureReason] nvarchar(2000) NULL,
    [ProfileMatch] tinyint NULL,
    [PortfolioJson] nvarchar(max) NULL,
    [HeldPortfolioId] int NULL,
    [HeldPortfolioName] nvarchar(200) NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_AdviceRecommendations] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_AdviceRecommendations_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_AdviceRecommendations_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [UQ_AdviceRecommendations_AdviceRecordId_Position] UNIQUE ([AdviceRecordId], [Position]),
    CONSTRAINT [FK_AdviceRecommendations_AdviceRecords_TenantId_AdviceRecordId]
        FOREIGN KEY ([TenantId], [AdviceRecordId]) REFERENCES [AdviceRecords] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceRecommendations_Accounts_TenantId_AccountId]
        FOREIGN KEY ([TenantId], [AccountId]) REFERENCES [Accounts] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceRecommendations_Portfolios_TenantId_PortfolioId]
        FOREIGN KEY ([TenantId], [PortfolioId]) REFERENCES [Portfolios] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceRecommendations_Portfolios_TenantId_HeldPortfolioId]
        FOREIGN KEY ([TenantId], [HeldPortfolioId]) REFERENCES [Portfolios] ([TenantId], [Id]),
    CONSTRAINT [CK_AdviceRecommendations_Position] CHECK ([Position] >= 0),
    -- R11: 0 Assign, 1 Keep, 2 Change, 3 Remove.
    CONSTRAINT [CK_AdviceRecommendations_Action] CHECK ([Action] BETWEEN 0 AND 3),
    CONSTRAINT [CK_AdviceRecommendations_Portfolio] CHECK ([Action] NOT IN (0, 2) OR [PortfolioId] IS NOT NULL),
    CONSTRAINT [CK_AdviceRecommendations_NewAccount] CHECK ([AccountId] IS NOT NULL OR [Action] = 0),
    -- R22: 0 Named, 1 NotNamed, 2 NotStated, 3 NoProfile.
    CONSTRAINT [CK_AdviceRecommendations_ProfileMatch] CHECK ([ProfileMatch] BETWEEN 0 AND 3),
    CONSTRAINT [CK_AdviceRecommendations_PortfolioJson] CHECK (
        ([ProfileMatch] IS NULL AND [PortfolioJson] IS NULL) OR ([ProfileMatch] IS NOT NULL AND [PortfolioJson] IS NOT NULL))
);

-- R11: an account is named by at most one recommendation of a record; several may be for a new account.
CREATE UNIQUE INDEX [UX_AdviceRecommendations_AdviceRecordId_AccountId]
    ON [AdviceRecommendations] ([AdviceRecordId], [AccountId]) WHERE [AccountId] IS NOT NULL;
CREATE INDEX [IX_AdviceRecommendations_AccountId] ON [AdviceRecommendations] ([AccountId]);
CREATE INDEX [IX_AdviceRecommendations_PortfolioId] ON [AdviceRecommendations] ([PortfolioId]);
CREATE INDEX [IX_AdviceRecommendations_HeldPortfolioId] ON [AdviceRecommendations] ([HeldPortfolioId]);

-- R13: the goals a recommendation serves.
CREATE TABLE [AdviceRecommendationGoals] (
    [RecommendationId] int NOT NULL,
    [GoalId] int NOT NULL,
    [TenantId] int NOT NULL,
    CONSTRAINT [PK_AdviceRecommendationGoals] PRIMARY KEY ([RecommendationId], [GoalId]),
    CONSTRAINT [FK_AdviceRecommendationGoals_AdviceRecommendations_TenantId_RecommendationId]
        FOREIGN KEY ([TenantId], [RecommendationId]) REFERENCES [AdviceRecommendations] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceRecommendationGoals_FactFindGoals_TenantId_GoalId]
        FOREIGN KEY ([TenantId], [GoalId]) REFERENCES [FactFindGoals] ([TenantId], [Id])
);

CREATE INDEX [IX_AdviceRecommendationGoals_GoalId] ON [AdviceRecommendationGoals] ([GoalId]);

-- R32, R33: a line is added and never changed. No PublicId and no RowVersion: a line is never addressed over HTTP, and the
-- token of the record guards the write.
CREATE TABLE [AdviceDecisions] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [AdviceRecordId] int NOT NULL,
    [Outcome] tinyint NOT NULL,
    [DecidedOn] date NOT NULL,
    [Channel] tinyint NOT NULL,
    [Understanding] nvarchar(2000) NOT NULL,
    [Note] nvarchar(2000) NULL,
    [RecordedByUserId] int NOT NULL,
    [RecordedByName] nvarchar(200) NOT NULL,
    [RecordedAt] datetimeoffset NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_AdviceDecisions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AdviceDecisions_AdviceRecords_TenantId_AdviceRecordId]
        FOREIGN KEY ([TenantId], [AdviceRecordId]) REFERENCES [AdviceRecords] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceDecisions_Users_TenantId_RecordedByUserId]
        FOREIGN KEY ([TenantId], [RecordedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    -- 0 Accepted, 1 Declined, 2 AcceptedInPart.
    CONSTRAINT [CK_AdviceDecisions_Outcome] CHECK ([Outcome] BETWEEN 0 AND 2),
    CONSTRAINT [CK_AdviceDecisions_Channel] CHECK ([Channel] BETWEEN 0 AND 5),
    -- R32: the note says which part the Customer accepted.
    CONSTRAINT [CK_AdviceDecisions_Note] CHECK ([Outcome] <> 2 OR [Note] IS NOT NULL)
);

CREATE INDEX [IX_AdviceDecisions_AdviceRecordId_RecordedAt] ON [AdviceDecisions] ([AdviceRecordId], [RecordedAt]);
CREATE INDEX [IX_AdviceDecisions_RecordedByUserId] ON [AdviceDecisions] ([RecordedByUserId]);
