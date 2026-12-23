-- Review of advice: reasons to look again (docs/features/advice-review.md §6).
-- A Customer gets advice review reasons: a line that says why their advice should be looked at again, raised once per fact by
-- the advice review check or by a person, Open or Closed, never deleted. A no-new-advice decision of one person closes the
-- reasons it names and keeps the fact find version and the assessment that person had in front of them. Each Customer keeps
-- the time of the last check, and every Tenant gets the advice review settings, one bit column per name. That a named reason
-- is of the Customer and open, that the record or the assignment of a reason is the Customer's, and that a decision with no
-- reason is for a Customer whose advice is looked at need a read and are held by Application. Every FK is RESTRICT. Forward
-- only, no back-fill of a reason: the first check writes what it finds. Nothing is added to AdviceRecords or to
-- AccountPortfolioAssignments, so that a check and a closing change no row version of them (R22).

-- R29 to R31: a no-new-advice decision, never changed and never deleted.
CREATE TABLE [AdviceReviewDecisions] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [CustomerId] int NOT NULL,
    [DecidedByUserId] int NOT NULL,
    [DecidedByName] nvarchar(200) NOT NULL,
    [DecidedAt] datetimeoffset NOT NULL,
    [Note] nvarchar(2000) NOT NULL,
    [FactFindVersionId] int NULL,
    [AssessmentId] int NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_AdviceReviewDecisions] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_AdviceReviewDecisions_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_AdviceReviewDecisions_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceReviewDecisions_Users_TenantId_CustomerId]
        FOREIGN KEY ([TenantId], [CustomerId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceReviewDecisions_Users_TenantId_DecidedByUserId]
        FOREIGN KEY ([TenantId], [DecidedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceReviewDecisions_FactFindVersions_TenantId_FactFindVersionId]
        FOREIGN KEY ([TenantId], [FactFindVersionId]) REFERENCES [FactFindVersions] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceReviewDecisions_RiskProfileAssessments_TenantId_AssessmentId]
        FOREIGN KEY ([TenantId], [AssessmentId]) REFERENCES [RiskProfileAssessments] ([TenantId], [Id])
);

-- R33, R39: the decisions of a Customer, the newest first, and the latest of them.
CREATE INDEX [IX_AdviceReviewDecisions_CustomerId_DecidedAt] ON [AdviceReviewDecisions] ([CustomerId], [DecidedAt]);
CREATE INDEX [IX_AdviceReviewDecisions_DecidedByUserId] ON [AdviceReviewDecisions] ([DecidedByUserId]);
CREATE INDEX [IX_AdviceReviewDecisions_FactFindVersionId] ON [AdviceReviewDecisions] ([FactFindVersionId]);
CREATE INDEX [IX_AdviceReviewDecisions_AssessmentId] ON [AdviceReviewDecisions] ([AssessmentId]);

-- R5, R7, R11 to R20, R26 to R29: an advice review reason of a Customer, never deleted; only its status and what closed it
-- change. ClosedBy is a text, as RemovedBy of an assignment is: a SystemAdmin, who has no Tenant, removes assignments too.
-- DetailJson is the detail of the kind as its read returns it, written once and never queried.
CREATE TABLE [AdviceReviewReasons] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [CustomerId] int NOT NULL,
    [Kind] tinyint NOT NULL,
    [FactKey] nvarchar(200) NULL,
    [AdviceRecordId] int NULL,
    [AssignmentId] int NULL,
    [RaisedAt] datetimeoffset NOT NULL,
    [RaisedByUserId] int NULL,
    [RaisedByName] nvarchar(200) NULL,
    [Note] nvarchar(1000) NULL,
    [DetailJson] nvarchar(max) NULL,
    [Status] tinyint NOT NULL,
    [ClosedHow] tinyint NULL,
    [ClosedAt] datetimeoffset NULL,
    [ClosedBy] nvarchar(450) NULL,
    [ClosedByName] nvarchar(200) NULL,
    [ClosedByAdviceRecordId] int NULL,
    [ClosedByDecisionId] int NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_AdviceReviewReasons] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_AdviceReviewReasons_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_AdviceReviewReasons_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceReviewReasons_Users_TenantId_CustomerId]
        FOREIGN KEY ([TenantId], [CustomerId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceReviewReasons_Users_TenantId_RaisedByUserId]
        FOREIGN KEY ([TenantId], [RaisedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceReviewReasons_AdviceRecords_TenantId_AdviceRecordId]
        FOREIGN KEY ([TenantId], [AdviceRecordId]) REFERENCES [AdviceRecords] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceReviewReasons_AccountPortfolioAssignments_TenantId_AssignmentId]
        FOREIGN KEY ([TenantId], [AssignmentId]) REFERENCES [AccountPortfolioAssignments] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceReviewReasons_AdviceRecords_TenantId_ClosedByAdviceRecordId]
        FOREIGN KEY ([TenantId], [ClosedByAdviceRecordId]) REFERENCES [AdviceRecords] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviceReviewReasons_AdviceReviewDecisions_TenantId_ClosedByDecisionId]
        FOREIGN KEY ([TenantId], [ClosedByDecisionId]) REFERENCES [AdviceReviewDecisions] ([TenantId], [Id]),
    -- §4.3: 0 ScheduledReview, 1 FactFindChanged, 2 RiskProfileChanged, 3 RiskProfileAge, 4 AssessmentWithdrawn,
    -- 5 SuitedProfilesChanged, 6 PortfolioWeightsChanged, 7 AssignedWithoutAdvice, 8 AdviceNotInForce, 9 RaisedByPerson.
    CONSTRAINT [CK_AdviceReviewReasons_Kind] CHECK ([Kind] BETWEEN 0 AND 9),
    -- R5: 0 Open, 1 Closed.
    CONSTRAINT [CK_AdviceReviewReasons_Status] CHECK ([Status] BETWEEN 0 AND 1),
    -- R26 to R29: 0 NewAdvice, 1 AdviceLinked, 2 Ended, 3 Decision.
    CONSTRAINT [CK_AdviceReviewReasons_ClosedHow] CHECK ([ClosedHow] IS NULL OR [ClosedHow] BETWEEN 0 AND 3),
    -- R7, R20: a reason a person raises has the person, the name and a note and no key; any other kind has a key and none of
    -- the three.
    CONSTRAINT [CK_AdviceReviewReasons_RaisedBy] CHECK (
        ([Kind] = 9 AND [RaisedByUserId] IS NOT NULL AND [RaisedByName] IS NOT NULL AND [Note] IS NOT NULL
            AND [FactKey] IS NULL)
        OR ([Kind] <> 9 AND [FactKey] IS NOT NULL AND [RaisedByUserId] IS NULL AND [RaisedByName] IS NULL
            AND [Note] IS NULL)),
    -- R5: the record and the assignment as the kind asks. AdviceNotInForce names the record that is no longer in force as
    -- information (R19).
    CONSTRAINT [CK_AdviceReviewReasons_About] CHECK (
        ([Kind] IN (0, 1, 2, 4) AND [AdviceRecordId] IS NOT NULL AND [AssignmentId] IS NULL)
        OR ([Kind] IN (5, 6, 8) AND [AdviceRecordId] IS NOT NULL AND [AssignmentId] IS NOT NULL)
        OR ([Kind] = 7 AND [AdviceRecordId] IS NULL AND [AssignmentId] IS NOT NULL)
        OR ([Kind] IN (3, 9) AND [AdviceRecordId] IS NULL AND [AssignmentId] IS NULL)),
    -- R26 to R29: how, when and who exactly when it is closed; the advice record exactly for NewAdvice and the decision
    -- exactly for Decision.
    CONSTRAINT [CK_AdviceReviewReasons_Closed] CHECK (
        ([Status] = 0 AND [ClosedHow] IS NULL AND [ClosedAt] IS NULL AND [ClosedBy] IS NULL AND [ClosedByName] IS NULL
            AND [ClosedByAdviceRecordId] IS NULL AND [ClosedByDecisionId] IS NULL)
        OR ([Status] = 1 AND [ClosedHow] IS NOT NULL AND [ClosedAt] IS NOT NULL AND [ClosedBy] IS NOT NULL
            AND [ClosedByName] IS NOT NULL
            AND (([ClosedHow] = 0 AND [ClosedByAdviceRecordId] IS NOT NULL)
                OR ([ClosedHow] <> 0 AND [ClosedByAdviceRecordId] IS NULL))
            AND (([ClosedHow] = 3 AND [ClosedByDecisionId] IS NOT NULL)
                OR ([ClosedHow] <> 3 AND [ClosedByDecisionId] IS NULL))))
);

-- R7: at most one reason of a kind with a fact key, open or closed, for good.
CREATE UNIQUE INDEX [UX_AdviceReviewReasons_CustomerId_Kind_FactKey]
    ON [AdviceReviewReasons] ([CustomerId], [Kind], [FactKey])
    WHERE [FactKey] IS NOT NULL;

-- R40: the reasons of a firm, the one raised first at the top.
CREATE INDEX [IX_AdviceReviewReasons_TenantId_Status_RaisedAt] ON [AdviceReviewReasons] ([TenantId], [Status], [RaisedAt]);

-- R8, R37: the open reasons of a Customer.
CREATE INDEX [IX_AdviceReviewReasons_CustomerId_Status] ON [AdviceReviewReasons] ([CustomerId], [Status]);

-- R26 to R28: the open reasons about a record and about an assignment.
CREATE INDEX [IX_AdviceReviewReasons_AdviceRecordId] ON [AdviceReviewReasons] ([AdviceRecordId]);
CREATE INDEX [IX_AdviceReviewReasons_AssignmentId] ON [AdviceReviewReasons] ([AssignmentId]);
CREATE INDEX [IX_AdviceReviewReasons_RaisedByUserId] ON [AdviceReviewReasons] ([RaisedByUserId]);
CREATE INDEX [IX_AdviceReviewReasons_ClosedByAdviceRecordId] ON [AdviceReviewReasons] ([ClosedByAdviceRecordId]);
CREATE INDEX [IX_AdviceReviewReasons_ClosedByDecisionId] ON [AdviceReviewReasons] ([ClosedByDecisionId]);

-- R22, R25: when the platform last looked at the advice of a Customer.
CREATE TABLE [AdviceReviewChecks] (
    [CustomerId] int NOT NULL,
    [TenantId] int NOT NULL,
    [CheckedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_AdviceReviewChecks] PRIMARY KEY ([CustomerId]),
    CONSTRAINT [FK_AdviceReviewChecks_Users_TenantId_CustomerId]
        FOREIGN KEY ([TenantId], [CustomerId]) REFERENCES [Users] ([TenantId], [Id])
);

-- R34: the advice review settings of a Tenant.
ALTER TABLE [Tenants] ADD
    [AdviceReviewMonths] int NULL,
    [RiskProfileReviewMonths] int NULL,
    [AdviceReviewFactFindChanged] bit NOT NULL CONSTRAINT [DF_Tenants_AdviceReviewFactFindChanged] DEFAULT (1),
    [AdviceReviewRiskProfileChanged] bit NOT NULL CONSTRAINT [DF_Tenants_AdviceReviewRiskProfileChanged] DEFAULT (1),
    [AdviceReviewSuitedProfilesChanged] bit NOT NULL CONSTRAINT [DF_Tenants_AdviceReviewSuitedProfilesChanged] DEFAULT (1),
    [AdviceReviewPortfolioWeightsChanged] bit NOT NULL CONSTRAINT [DF_Tenants_AdviceReviewPortfolioWeightsChanged] DEFAULT (0),
    [AdviceReviewAssignedWithoutAdvice] bit NOT NULL CONSTRAINT [DF_Tenants_AdviceReviewAssignedWithoutAdvice] DEFAULT (0),
    CONSTRAINT [CK_Tenants_AdviceReviewMonths] CHECK ([AdviceReviewMonths] IS NULL OR [AdviceReviewMonths] BETWEEN 1 AND 120),
    CONSTRAINT [CK_Tenants_RiskProfileReviewMonths]
        CHECK ([RiskProfileReviewMonths] IS NULL OR [RiskProfileReviewMonths] BETWEEN 1 AND 120);

EXEC(N'
-- R34, R35: every Tenant that exists gets 12 months for advice and 36 for a risk profile; the defaults give the names.
UPDATE [Tenants] SET [AdviceReviewMonths] = 12, [RiskProfileReviewMonths] = 36;
');
