-- Ongoing due diligence: reasons to review (docs/features/due-diligence-review.md §6).
-- An approved due diligence record gets review reasons: a line that says why it should be looked at again, raised once
-- per fact by the review check or by a person, Open or Closed, never deleted. A no-update decision of one person closes
-- the reasons it names; a submission keeps the reasons it answers, and its approval closes them. Each record keeps the
-- time of its last check. Every Tenant gets the review settings, and every risk rating the months of its band. A set of
-- names is stored as one bit column per name. Every FK is RESTRICT. No record gets a reason: the first check writes what
-- it finds. Nothing is added to DueDiligenceRecords, so that a check does not change the row version of a record (R19).

-- R25, R26: a no-update decision, never changed and never deleted.
CREATE TABLE [DueDiligenceNoUpdateDecisions] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [RecordId] int NOT NULL,
    [SubmissionId] int NOT NULL,
    [DecidedByUserId] int NOT NULL,
    [DecidedByName] nvarchar(200) NOT NULL,
    [DecidedAt] datetimeoffset NOT NULL,
    [Note] nvarchar(1000) NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_DueDiligenceNoUpdateDecisions] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_DueDiligenceNoUpdateDecisions_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_DueDiligenceNoUpdateDecisions_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceNoUpdateDecisions_DueDiligenceRecords_TenantId_RecordId]
        FOREIGN KEY ([TenantId], [RecordId]) REFERENCES [DueDiligenceRecords] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceNoUpdateDecisions_DueDiligenceSubmissions_TenantId_SubmissionId]
        FOREIGN KEY ([TenantId], [SubmissionId]) REFERENCES [DueDiligenceSubmissions] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceNoUpdateDecisions_Users_TenantId_DecidedByUserId]
        FOREIGN KEY ([TenantId], [DecidedByUserId]) REFERENCES [Users] ([TenantId], [Id])
);

-- R29, R37: the decisions of a record, the newest first, and the latest of them.
CREATE INDEX [IX_DueDiligenceNoUpdateDecisions_RecordId_DecidedAt]
    ON [DueDiligenceNoUpdateDecisions] ([RecordId], [DecidedAt]);

-- R4 to R6, R10 to R16, R24, R25: a review reason of a record, never deleted; only its status and what closed it change.
CREATE TABLE [DueDiligenceReviewReasons] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [RecordId] int NOT NULL,
    [Kind] int NOT NULL,
    [FactKey] nvarchar(100) NULL,
    [SubmissionId] int NOT NULL,
    [RaisedAt] datetimeoffset NOT NULL,
    [RaisedByUserId] int NULL,
    [RaisedByName] nvarchar(200) NULL,
    [Note] nvarchar(1000) NULL,
    [DueOn] date NULL,
    [ResidencyFrom] int NULL,
    [ResidencyTo] int NULL,
    [NominatedBankAccountId] int NULL,
    [HitId] int NULL,
    [VerificationId] int NULL,
    [RiskRatingName] nvarchar(50) NULL,
    [Status] int NOT NULL,
    [ClosedHow] int NULL,
    [ClosedAt] datetimeoffset NULL,
    [ClosedByUserId] int NULL,
    [ClosedByName] nvarchar(200) NULL,
    [ClosedBySubmissionId] int NULL,
    [ClosedByDecisionId] int NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_DueDiligenceReviewReasons] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_DueDiligenceReviewReasons_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_DueDiligenceReviewReasons_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceReviewReasons_DueDiligenceRecords_TenantId_RecordId]
        FOREIGN KEY ([TenantId], [RecordId]) REFERENCES [DueDiligenceRecords] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceReviewReasons_DueDiligenceSubmissions_TenantId_SubmissionId]
        FOREIGN KEY ([TenantId], [SubmissionId]) REFERENCES [DueDiligenceSubmissions] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceReviewReasons_DueDiligenceSubmissions_TenantId_ClosedBySubmissionId]
        FOREIGN KEY ([TenantId], [ClosedBySubmissionId]) REFERENCES [DueDiligenceSubmissions] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceReviewReasons_Users_TenantId_RaisedByUserId]
        FOREIGN KEY ([TenantId], [RaisedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceReviewReasons_Users_TenantId_ClosedByUserId]
        FOREIGN KEY ([TenantId], [ClosedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceReviewReasons_NominatedBankAccounts_TenantId_NominatedBankAccountId]
        FOREIGN KEY ([TenantId], [NominatedBankAccountId]) REFERENCES [NominatedBankAccounts] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceReviewReasons_DueDiligenceScreeningHits_TenantId_HitId]
        FOREIGN KEY ([TenantId], [HitId]) REFERENCES [DueDiligenceScreeningHits] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceReviewReasons_DueDiligenceVerifications_TenantId_VerificationId]
        FOREIGN KEY ([TenantId], [VerificationId]) REFERENCES [DueDiligenceVerifications] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceReviewReasons_DueDiligenceNoUpdateDecisions_TenantId_ClosedByDecisionId]
        FOREIGN KEY ([TenantId], [ClosedByDecisionId]) REFERENCES [DueDiligenceNoUpdateDecisions] ([TenantId], [Id]),
    -- §4.3: ScheduledReview, TaxResidencyChanged, BankAccountName, ScreeningMatch, EvidenceWithdrawn,
    -- RiskRatingNotOnList, RaisedByPerson.
    CONSTRAINT [CK_DueDiligenceReviewReasons_Kind] CHECK ([Kind] BETWEEN 0 AND 6),
    -- R4: Open or Closed.
    CONSTRAINT [CK_DueDiligenceReviewReasons_Status] CHECK ([Status] BETWEEN 0 AND 1),
    -- R24, R25: Approval or NoUpdate.
    CONSTRAINT [CK_DueDiligenceReviewReasons_ClosedHow] CHECK ([ClosedHow] IS NULL OR [ClosedHow] BETWEEN 0 AND 1),
    -- R6, R16: a reason a person raises has the person, the name and a note and no key; any other kind has a key and
    -- no person.
    CONSTRAINT [CK_DueDiligenceReviewReasons_RaisedBy] CHECK (
        ([Kind] = 6 AND [RaisedByUserId] IS NOT NULL AND [RaisedByName] IS NOT NULL AND [Note] IS NOT NULL
            AND [FactKey] IS NULL)
        OR ([Kind] <> 6 AND [FactKey] IS NOT NULL AND [RaisedByUserId] IS NULL AND [RaisedByName] IS NULL
            AND [Note] IS NULL)),
    -- R24, R25: how, when, who and one of the two closing ids exactly when it is closed; the submission for an
    -- approval and the decision for a no-update decision.
    CONSTRAINT [CK_DueDiligenceReviewReasons_Closed] CHECK (
        ([Status] = 0 AND [ClosedHow] IS NULL AND [ClosedAt] IS NULL AND [ClosedByUserId] IS NULL
            AND [ClosedByName] IS NULL AND [ClosedBySubmissionId] IS NULL AND [ClosedByDecisionId] IS NULL)
        OR ([Status] = 1 AND [ClosedAt] IS NOT NULL AND [ClosedByUserId] IS NOT NULL AND [ClosedByName] IS NOT NULL
            AND (([ClosedHow] = 0 AND [ClosedBySubmissionId] IS NOT NULL AND [ClosedByDecisionId] IS NULL)
                OR ([ClosedHow] = 1 AND [ClosedByDecisionId] IS NOT NULL AND [ClosedBySubmissionId] IS NULL)))),
    -- §8.1: each detail column for its kind, and only for it.
    CONSTRAINT [CK_DueDiligenceReviewReasons_Detail] CHECK (
        (([Kind] = 0 AND [DueOn] IS NOT NULL) OR ([Kind] <> 0 AND [DueOn] IS NULL))
        AND (([Kind] = 1 AND [ResidencyFrom] BETWEEN 0 AND 1 AND [ResidencyTo] BETWEEN 0 AND 1)
            OR ([Kind] <> 1 AND [ResidencyFrom] IS NULL AND [ResidencyTo] IS NULL))
        AND (([Kind] = 2 AND [NominatedBankAccountId] IS NOT NULL) OR ([Kind] <> 2 AND [NominatedBankAccountId] IS NULL))
        AND (([Kind] = 3 AND [HitId] IS NOT NULL) OR ([Kind] <> 3 AND [HitId] IS NULL))
        AND (([Kind] = 4 AND [VerificationId] IS NOT NULL) OR ([Kind] <> 4 AND [VerificationId] IS NULL))
        AND (([Kind] = 5 AND [RiskRatingName] IS NOT NULL) OR ([Kind] <> 5 AND [RiskRatingName] IS NULL)))
);

-- R6: at most one reason of a kind with a fact key, open or closed, for the life of the record.
CREATE UNIQUE INDEX [UX_DueDiligenceReviewReasons_RecordId_Kind_FactKey]
    ON [DueDiligenceReviewReasons] ([RecordId], [Kind], [FactKey])
    WHERE [FactKey] IS NOT NULL;

-- R39: the reasons of a firm, the one raised first at the top.
CREATE INDEX [IX_DueDiligenceReviewReasons_TenantId_Status_RaisedAt]
    ON [DueDiligenceReviewReasons] ([TenantId], [Status], [RaisedAt]);

-- R7, R40: the open reasons of a record.
CREATE INDEX [IX_DueDiligenceReviewReasons_RecordId_Status] ON [DueDiligenceReviewReasons] ([RecordId], [Status]);

-- R23: the reasons a submission answers, kept when it is submitted.
CREATE TABLE [DueDiligenceSubmissionReviewReasons] (
    [SubmissionId] int NOT NULL,
    [ReasonId] int NOT NULL,
    [TenantId] int NOT NULL,
    CONSTRAINT [PK_DueDiligenceSubmissionReviewReasons] PRIMARY KEY ([SubmissionId], [ReasonId]),
    CONSTRAINT [FK_DueDiligenceSubmissionReviewReasons_DueDiligenceSubmissions_TenantId_SubmissionId]
        FOREIGN KEY ([TenantId], [SubmissionId]) REFERENCES [DueDiligenceSubmissions] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceSubmissionReviewReasons_DueDiligenceReviewReasons_TenantId_ReasonId]
        FOREIGN KEY ([TenantId], [ReasonId]) REFERENCES [DueDiligenceReviewReasons] ([TenantId], [Id])
);

CREATE INDEX [IX_DueDiligenceSubmissionReviewReasons_ReasonId] ON [DueDiligenceSubmissionReviewReasons] ([ReasonId]);

-- R19, R22: when the platform last checked a record.
CREATE TABLE [DueDiligenceReviewChecks] (
    [RecordId] int NOT NULL,
    [TenantId] int NOT NULL,
    [CheckedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_DueDiligenceReviewChecks] PRIMARY KEY ([RecordId]),
    CONSTRAINT [FK_DueDiligenceReviewChecks_DueDiligenceRecords_TenantId_RecordId]
        FOREIGN KEY ([TenantId], [RecordId]) REFERENCES [DueDiligenceRecords] ([TenantId], [Id])
);

-- R31: after how many months a record with a rating is due for review again.
ALTER TABLE [TenantRiskRatings] ADD [ReviewMonths] int NULL;

-- R30: the review settings of a Tenant.
ALTER TABLE [Tenants] ADD
    [ReviewTaxResidencyChanged] bit NOT NULL CONSTRAINT [DF_Tenants_ReviewTaxResidencyChanged] DEFAULT (1),
    [ReviewBankAccountName] bit NOT NULL CONSTRAINT [DF_Tenants_ReviewBankAccountName] DEFAULT (1),
    [ReviewEnhancedMonths] int NULL;

EXEC(N'
-- R31: every rating that exists gets the value its band gives: none for Low, 24 for Medium, 12 for High.
UPDATE [TenantRiskRatings] SET [ReviewMonths] = CASE [Band] WHEN 1 THEN 24 WHEN 2 THEN 12 ELSE NULL END;

ALTER TABLE [TenantRiskRatings] ADD
    CONSTRAINT [CK_TenantRiskRatings_ReviewMonths] CHECK ([ReviewMonths] IS NULL OR [ReviewMonths] BETWEEN 1 AND 120);

-- R30: every Tenant that exists gets both changes and 12 months for the enhanced level.
UPDATE [Tenants] SET [ReviewTaxResidencyChanged] = 1, [ReviewBankAccountName] = 1, [ReviewEnhancedMonths] = 12;

ALTER TABLE [Tenants] ADD
    CONSTRAINT [CK_Tenants_ReviewEnhancedMonths] CHECK ([ReviewEnhancedMonths] IS NULL OR [ReviewEnhancedMonths] BETWEEN 1 AND 120);
');
