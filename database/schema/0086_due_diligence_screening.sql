-- Screening for politically exposed persons and sanctions (docs/features/due-diligence-screening.md §6.1).
-- A party of a due diligence record gets screenings: a check of a screening provider, asked for by the worker, or an own
-- search a person of the firm records. A possible match is a hit of the party, with a result for each answer that
-- carried it and the actions of the people who decided it. A screening connection keeps the state of its last send.
-- Every Tenant gets the screening settings; a decision keeps whether the record was screened and the two matches. A
-- set of names is stored as one bit column per name. Every FK is RESTRICT. No Customer gets a screening; every Tenant
-- that exists gets the connection simulator, "approval waits" and 30 days (R6).

-- R9, R10, R15, R18: a screening of a party, never changed after its answer and never deleted.
CREATE TABLE [DueDiligenceScreenings] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [RecordId] int NOT NULL,
    [PartyId] int NOT NULL,
    [Kind] int NOT NULL,
    [Status] int NOT NULL,
    [FirstName] nvarchar(100) NULL,
    [MiddleNames] nvarchar(100) NULL,
    [FamilyName] nvarchar(100) NOT NULL,
    [DateOfBirth] date NOT NULL,
    [SubmissionId] int NOT NULL,
    [Trigger] int NULL,
    [Connection] nvarchar(50) NULL,
    [RequestedAt] datetimeoffset NOT NULL,
    [RequestedByUserId] int NULL,
    [RequestedByName] nvarchar(200) NULL,
    [Attempts] int NOT NULL CONSTRAINT [DF_DueDiligenceScreenings_Attempts] DEFAULT (0),
    [LastAttemptAt] datetimeoffset NULL,
    [LastFailure] int NULL,
    [AnsweredAt] datetimeoffset NULL,
    [Reference] nvarchar(100) NULL,
    [MoreHits] bit NOT NULL CONSTRAINT [DF_DueDiligenceScreenings_MoreHits] DEFAULT (0),
    [Searched] nvarchar(1000) NULL,
    [SearchedOn] date NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_DueDiligenceScreenings] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_DueDiligenceScreenings_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_DueDiligenceScreenings_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceScreenings_DueDiligenceRecords_TenantId_RecordId]
        FOREIGN KEY ([TenantId], [RecordId]) REFERENCES [DueDiligenceRecords] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceScreenings_DueDiligenceParties_TenantId_PartyId]
        FOREIGN KEY ([TenantId], [PartyId]) REFERENCES [DueDiligenceParties] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceScreenings_DueDiligenceSubmissions_TenantId_SubmissionId]
        FOREIGN KEY ([TenantId], [SubmissionId]) REFERENCES [DueDiligenceSubmissions] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceScreenings_Users_TenantId_RequestedByUserId]
        FOREIGN KEY ([TenantId], [RequestedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    -- R9: Provider or OwnSearch; Pending or Answered.
    CONSTRAINT [CK_DueDiligenceScreenings_Kind] CHECK ([Kind] BETWEEN 0 AND 1),
    CONSTRAINT [CK_DueDiligenceScreenings_Status] CHECK ([Status] BETWEEN 0 AND 1),
    -- R10: Submission, Repeat or Request.
    CONSTRAINT [CK_DueDiligenceScreenings_Trigger] CHECK ([Trigger] IS NULL OR [Trigger] BETWEEN 0 AND 2),
    -- R19: Unreachable, Timeout, Unauthorized, Unavailable, BadResponse, InvalidAnswer.
    CONSTRAINT [CK_DueDiligenceScreenings_LastFailure] CHECK ([LastFailure] IS NULL OR [LastFailure] BETWEEN 0 AND 5),
    -- R10, R15: a provider screening has a connection and a trigger and no search; an own search has what was searched,
    -- the day and who, is answered at once, and has no connection, trigger or attempt.
    CONSTRAINT [CK_DueDiligenceScreenings_Source] CHECK (
        ([Kind] = 0 AND [Connection] IS NOT NULL AND [Trigger] IS NOT NULL AND [Searched] IS NULL AND [SearchedOn] IS NULL)
        OR ([Kind] = 1 AND [Status] = 1 AND [Connection] IS NULL AND [Trigger] IS NULL
            AND [Searched] IS NOT NULL AND [SearchedOn] IS NOT NULL AND [RequestedByUserId] IS NOT NULL
            AND [Attempts] = 0 AND [LastAttemptAt] IS NULL AND [LastFailure] IS NULL)),
    -- R10, R12: who asked, with the name, exactly for a request and an own search.
    CONSTRAINT [CK_DueDiligenceScreenings_RequestedBy] CHECK (
        ([RequestedByUserId] IS NULL AND [RequestedByName] IS NULL AND [Trigger] IN (0, 1))
        OR ([RequestedByUserId] IS NOT NULL AND [RequestedByName] IS NOT NULL AND ([Trigger] = 2 OR [Kind] = 1))),
    -- R21: the time of the answer exactly when it is answered; a reference and more hits only then.
    CONSTRAINT [CK_DueDiligenceScreenings_Answer] CHECK (
        ([Status] = 1 AND [AnsweredAt] IS NOT NULL)
        OR ([Status] = 0 AND [AnsweredAt] IS NULL AND [Reference] IS NULL AND [MoreHits] = 0)),
    -- R21: an answered provider screening has the provider's reference; an own search has none.
    CONSTRAINT [CK_DueDiligenceScreenings_Reference] CHECK (
        ([Kind] = 0 AND ([Status] = 0 OR [Reference] IS NOT NULL))
        OR ([Kind] = 1 AND [Reference] IS NULL))
);

-- R18: the send step reads the pending screenings of a connection, oldest first.
CREATE INDEX [IX_DueDiligenceScreenings_Connection_Status_RequestedAt]
    ON [DueDiligenceScreenings] ([Connection], [Status], [RequestedAt]);

CREATE INDEX [IX_DueDiligenceScreenings_PartyId_RequestedAt] ON [DueDiligenceScreenings] ([PartyId], [RequestedAt]);

-- R24, R25, R36: a hit of a party, never deleted; one per party, connection and outside id.
CREATE TABLE [DueDiligenceScreeningHits] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [RecordId] int NOT NULL,
    [PartyId] int NOT NULL,
    [Kind] int NOT NULL,
    [Connection] nvarchar(50) NULL,
    [OutsideId] nvarchar(100) NULL,
    [Status] int NOT NULL,
    [FirstSeenAt] datetimeoffset NOT NULL,
    [LastSeenAt] datetimeoffset NOT NULL,
    [LatestScreeningId] int NOT NULL,
    [RestrictionId] int NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_DueDiligenceScreeningHits] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_DueDiligenceScreeningHits_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_DueDiligenceScreeningHits_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceScreeningHits_DueDiligenceRecords_TenantId_RecordId]
        FOREIGN KEY ([TenantId], [RecordId]) REFERENCES [DueDiligenceRecords] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceScreeningHits_DueDiligenceParties_TenantId_PartyId]
        FOREIGN KEY ([TenantId], [PartyId]) REFERENCES [DueDiligenceParties] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceScreeningHits_DueDiligenceScreenings_TenantId_LatestScreeningId]
        FOREIGN KEY ([TenantId], [LatestScreeningId]) REFERENCES [DueDiligenceScreenings] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceScreeningHits_CustomerRestrictions_TenantId_RestrictionId]
        FOREIGN KEY ([TenantId], [RestrictionId]) REFERENCES [CustomerRestrictions] ([TenantId], [Id]),
    -- R24: PoliticallyExposedPerson or Sanctions.
    CONSTRAINT [CK_DueDiligenceScreeningHits_Kind] CHECK ([Kind] BETWEEN 0 AND 1),
    -- R25: Open, NotAMatchProposed, NotAMatch, Match.
    CONSTRAINT [CK_DueDiligenceScreeningHits_Status] CHECK ([Status] BETWEEN 0 AND 3),
    -- R24: a hit of a provider has a connection and an outside id; a hit of an own search has neither.
    CONSTRAINT [CK_DueDiligenceScreeningHits_Outside] CHECK (
        ([Connection] IS NULL AND [OutsideId] IS NULL) OR ([Connection] IS NOT NULL AND [OutsideId] IS NOT NULL)),
    -- R36: only a hit on a sanctions list names the restriction it set.
    CONSTRAINT [CK_DueDiligenceScreeningHits_Restriction] CHECK ([RestrictionId] IS NULL OR [Kind] = 1)
);

CREATE UNIQUE INDEX [UX_DueDiligenceScreeningHits_PartyId_Connection_OutsideId]
    ON [DueDiligenceScreeningHits] ([PartyId], [Connection], [OutsideId])
    WHERE [OutsideId] IS NOT NULL;

-- R44: the hits of a firm that wait, the one seen first at the top.
CREATE INDEX [IX_DueDiligenceScreeningHits_TenantId_Status_FirstSeenAt]
    ON [DueDiligenceScreeningHits] ([TenantId], [Status], [FirstSeenAt]);

-- R21, R24: what an answer carried for a hit, as the provider gave it; written once.
CREATE TABLE [DueDiligenceScreeningResults] (
    [ScreeningId] int NOT NULL,
    [HitId] int NOT NULL,
    [TenantId] int NOT NULL,
    [OutsideId] nvarchar(100) NULL,
    [Kind] int NOT NULL,
    [Name] nvarchar(200) NOT NULL,
    [DateOfBirth] date NULL,
    [Country] char(2) NULL,
    [ListName] nvarchar(200) NOT NULL,
    [Detail] nvarchar(1000) NULL,
    [Score] int NULL,
    CONSTRAINT [PK_DueDiligenceScreeningResults] PRIMARY KEY ([ScreeningId], [HitId]),
    CONSTRAINT [FK_DueDiligenceScreeningResults_DueDiligenceScreenings_TenantId_ScreeningId]
        FOREIGN KEY ([TenantId], [ScreeningId]) REFERENCES [DueDiligenceScreenings] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceScreeningResults_DueDiligenceScreeningHits_TenantId_HitId]
        FOREIGN KEY ([TenantId], [HitId]) REFERENCES [DueDiligenceScreeningHits] ([TenantId], [Id]),
    CONSTRAINT [CK_DueDiligenceScreeningResults_Kind] CHECK ([Kind] BETWEEN 0 AND 1),
    -- R20: a score from 0 to 100; an own search gives none.
    CONSTRAINT [CK_DueDiligenceScreeningResults_Score] CHECK ([Score] IS NULL OR [Score] BETWEEN 0 AND 100)
);

CREATE INDEX [IX_DueDiligenceScreeningResults_HitId] ON [DueDiligenceScreeningResults] ([HitId]);

-- R30, R31: the actions on a hit, oldest first, never changed.
CREATE TABLE [DueDiligenceScreeningHitActions] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [HitId] int NOT NULL,
    [Action] int NOT NULL,
    [ByUserId] int NULL,
    [ByName] nvarchar(200) NULL,
    [At] datetimeoffset NOT NULL,
    [Note] nvarchar(1000) NULL,
    CONSTRAINT [PK_DueDiligenceScreeningHitActions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_DueDiligenceScreeningHitActions_DueDiligenceScreeningHits_TenantId_HitId]
        FOREIGN KEY ([TenantId], [HitId]) REFERENCES [DueDiligenceScreeningHits] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceScreeningHitActions_Users_TenantId_ByUserId]
        FOREIGN KEY ([TenantId], [ByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    -- R30: Matched, Dismissed, Confirmed, Reopened.
    CONSTRAINT [CK_DueDiligenceScreeningHitActions_Action] CHECK ([Action] BETWEEN 0 AND 3),
    CONSTRAINT [CK_DueDiligenceScreeningHitActions_By] CHECK (
        ([ByUserId] IS NULL AND [ByName] IS NULL) OR ([ByUserId] IS NOT NULL AND [ByName] IS NOT NULL)),
    -- R31: an action that names nobody is a reopening by an answer, with its note.
    CONSTRAINT [CK_DueDiligenceScreeningHitActions_Nobody] CHECK (
        [ByUserId] IS NOT NULL OR ([Action] = 3 AND [Note] IS NOT NULL))
);

CREATE INDEX [IX_DueDiligenceScreeningHitActions_HitId_Id] ON [DueDiligenceScreeningHitActions] ([HitId], [Id]);

-- R23: the last send of a connection. Not tenant-scoped: a connection serves every Tenant that names it.
CREATE TABLE [ScreeningConnectionStates] (
    [Connection] nvarchar(50) NOT NULL,
    [LastSucceededAt] datetimeoffset NULL,
    [LastFailedAt] datetimeoffset NULL,
    [LastFailure] int NULL,
    CONSTRAINT [PK_ScreeningConnectionStates] PRIMARY KEY ([Connection]),
    CONSTRAINT [CK_ScreeningConnectionStates_LastFailure] CHECK ([LastFailure] IS NULL OR [LastFailure] BETWEEN 0 AND 5)
);

-- R6: the screening settings of a Tenant.
ALTER TABLE [Tenants] ADD
    [ScreeningConnection] nvarchar(50) NULL,
    [ScreeningApprovalWaits] bit NOT NULL CONSTRAINT [DF_Tenants_ScreeningApprovalWaits] DEFAULT (1),
    [ScreeningRepeatDays] int NULL;

-- R39: what a decision keeps of the screening.
ALTER TABLE [DueDiligenceSubmissions] ADD
    [ShownScreened] bit NULL,
    [ShownPoliticallyExposedPersonMatch] bit NULL,
    [ShownSanctionsMatch] bit NULL;

EXEC(N'
-- R6, custodial-roadmap D19: every Tenant that exists gets simulator, "approval waits" and 30 days.
UPDATE [Tenants] SET [ScreeningConnection] = N''simulator'', [ScreeningApprovalWaits] = 1, [ScreeningRepeatDays] = 30;

ALTER TABLE [Tenants] ADD
    CONSTRAINT [CK_Tenants_ScreeningRepeatDays] CHECK ([ScreeningRepeatDays] IS NULL OR [ScreeningRepeatDays] BETWEEN 1 AND 366);

-- R39: the three all set or all null, and only on a decision. A decision from before this slice keeps none, beside the
-- three Shown columns of script 0085, so the two groups are checked apart.
ALTER TABLE [DueDiligenceSubmissions] ADD
    CONSTRAINT [CK_DueDiligenceSubmissions_ShownScreening] CHECK (
        ([ShownScreened] IS NULL AND [ShownPoliticallyExposedPersonMatch] IS NULL AND [ShownSanctionsMatch] IS NULL)
        OR ([Status] IN (2, 3) AND [ShownScreened] IS NOT NULL AND [ShownPoliticallyExposedPersonMatch] IS NOT NULL
            AND [ShownSanctionsMatch] IS NOT NULL));
');
