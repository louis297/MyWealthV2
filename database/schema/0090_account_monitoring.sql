-- Account monitoring: alerts and suspicion records (docs/features/account-monitoring.md §6).
-- An alert puts something a Customer did in front of a person of the firm: a monitoring rule found a difference, or a
-- person wrote a note. It belongs to a Customer, is raised once per rule and fact, keeps its detail as it was found, and
-- is Open or Closed, never deleted. A suspicion record is the firm's own note of a suspicion and of its decision. Every
-- Tenant gets the starting monitoring settings and a checkedThrough of the time of this script, so that no fact from
-- before is read (R19). A review reason gains the kind MonitoringAlert (R23). A set of names is stored as one bit column
-- per name. Every FK is RESTRICT. No Customer gets an alert from the script. The settings and the state of the check are
-- tables of their own, so that a run every 15 minutes does not change the row version of a Tenant.

-- R4, R5, R8, R15, R21: an alert of a Customer; only its status and its closing change.
CREATE TABLE [MonitoringAlerts] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [CustomerId] int NOT NULL,
    [AccountId] int NULL,
    [Rule] int NOT NULL,
    [FactKey] nvarchar(100) NULL,
    [SubjectKind] int NULL,
    [SubjectTransactionId] int NULL,
    [SubjectWithdrawalId] int NULL,
    [SubjectInKindTransferId] int NULL,
    [Band] int NULL,
    [DetailJson] nvarchar(max) NULL,
    [RaisedAt] datetimeoffset NOT NULL,
    [RaisedByUserId] int NULL,
    [RaisedByName] nvarchar(200) NULL,
    [Note] nvarchar(2000) NULL,
    [Status] int NOT NULL,
    [Outcome] int NULL,
    [ClosedAt] datetimeoffset NULL,
    [ClosedByUserId] int NULL,
    [ClosedByName] nvarchar(200) NULL,
    [ClosingNote] nvarchar(2000) NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_MonitoringAlerts] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_MonitoringAlerts_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_MonitoringAlerts_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_MonitoringAlerts_Users_TenantId_CustomerId]
        FOREIGN KEY ([TenantId], [CustomerId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_MonitoringAlerts_Users_TenantId_RaisedByUserId]
        FOREIGN KEY ([TenantId], [RaisedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_MonitoringAlerts_Users_TenantId_ClosedByUserId]
        FOREIGN KEY ([TenantId], [ClosedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_MonitoringAlerts_Accounts_TenantId_AccountId]
        FOREIGN KEY ([TenantId], [AccountId]) REFERENCES [Accounts] ([TenantId], [Id]),
    CONSTRAINT [FK_MonitoringAlerts_Transactions_TenantId_SubjectTransactionId]
        FOREIGN KEY ([TenantId], [SubjectTransactionId]) REFERENCES [Transactions] ([TenantId], [Id]),
    CONSTRAINT [FK_MonitoringAlerts_Withdrawals_TenantId_SubjectWithdrawalId]
        FOREIGN KEY ([TenantId], [SubjectWithdrawalId]) REFERENCES [Withdrawals] ([TenantId], [Id]),
    CONSTRAINT [FK_MonitoringAlerts_InKindTransfers_TenantId_SubjectInKindTransferId]
        FOREIGN KEY ([TenantId], [SubjectInKindTransferId]) REFERENCES [InKindTransfers] ([TenantId], [Id]),
    -- §4.3: PayerName, ExpectedDeposits, InAndOut, NewPayee, OwnerChange, RaisedByPerson.
    CONSTRAINT [CK_MonitoringAlerts_Rule] CHECK ([Rule] BETWEEN 0 AND 5),
    -- R4: Open or Closed.
    CONSTRAINT [CK_MonitoringAlerts_Status] CHECK ([Status] BETWEEN 0 AND 1),
    -- R21: Explained or Unexplained.
    CONSTRAINT [CK_MonitoringAlerts_Outcome] CHECK ([Outcome] IS NULL OR [Outcome] BETWEEN 0 AND 1),
    -- R32: Low, Medium or High.
    CONSTRAINT [CK_MonitoringAlerts_Band] CHECK ([Band] IS NULL OR [Band] BETWEEN 0 AND 2),
    -- R4: a Transaction, a withdrawal or an in-kind transfer, and exactly the subject column of its kind.
    CONSTRAINT [CK_MonitoringAlerts_Subject] CHECK (
        ([SubjectKind] IS NULL AND [SubjectTransactionId] IS NULL AND [SubjectWithdrawalId] IS NULL
            AND [SubjectInKindTransferId] IS NULL)
        OR ([SubjectKind] = 0 AND [SubjectTransactionId] IS NOT NULL AND [SubjectWithdrawalId] IS NULL
            AND [SubjectInKindTransferId] IS NULL)
        OR ([SubjectKind] = 1 AND [SubjectWithdrawalId] IS NOT NULL AND [SubjectTransactionId] IS NULL
            AND [SubjectInKindTransferId] IS NULL)
        OR ([SubjectKind] = 2 AND [SubjectInKindTransferId] IS NOT NULL AND [SubjectTransactionId] IS NULL
            AND [SubjectWithdrawalId] IS NULL)),
    -- R5, R15: an alert by hand has a person, a name and a note, and no key, subject, band or detail; an alert of any
    -- other rule has a key, a subject and a detail, and no person.
    CONSTRAINT [CK_MonitoringAlerts_RaisedBy] CHECK (
        ([Rule] = 5 AND [RaisedByUserId] IS NOT NULL AND [RaisedByName] IS NOT NULL AND [Note] IS NOT NULL
            AND [FactKey] IS NULL AND [SubjectKind] IS NULL AND [Band] IS NULL AND [DetailJson] IS NULL)
        OR ([Rule] <> 5 AND [FactKey] IS NOT NULL AND [SubjectKind] IS NOT NULL AND [DetailJson] IS NOT NULL
            AND [RaisedByUserId] IS NULL AND [RaisedByName] IS NULL AND [Note] IS NULL)),
    -- R21: the outcome, when, who, the name and the note exactly when it is closed.
    CONSTRAINT [CK_MonitoringAlerts_Closed] CHECK (
        ([Status] = 0 AND [Outcome] IS NULL AND [ClosedAt] IS NULL AND [ClosedByUserId] IS NULL
            AND [ClosedByName] IS NULL AND [ClosingNote] IS NULL)
        OR ([Status] = 1 AND [Outcome] IS NOT NULL AND [ClosedAt] IS NOT NULL AND [ClosedByUserId] IS NOT NULL
            AND [ClosedByName] IS NOT NULL AND [ClosingNote] IS NOT NULL))
);

-- R5: at most one alert of a rule with a fact key, open or closed, for the life of the Customer.
CREATE UNIQUE INDEX [UX_MonitoringAlerts_CustomerId_Rule_FactKey]
    ON [MonitoringAlerts] ([CustomerId], [Rule], [FactKey])
    WHERE [FactKey] IS NOT NULL;

-- R34: the alerts of a firm, the one raised first at the top.
CREATE INDEX [IX_MonitoringAlerts_TenantId_Status_RaisedAt] ON [MonitoringAlerts] ([TenantId], [Status], [RaisedAt]);

-- R35: the alerts of a Customer.
CREATE INDEX [IX_MonitoringAlerts_CustomerId_Status] ON [MonitoringAlerts] ([CustomerId], [Status]);

-- R25, R26: a suspicion record of a Customer; decided once, never changed after.
CREATE TABLE [SuspicionRecords] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [CustomerId] int NOT NULL,
    [FormedOn] date NOT NULL,
    [Grounds] nvarchar(4000) NOT NULL,
    [OpenedByUserId] int NOT NULL,
    [OpenedByName] nvarchar(200) NOT NULL,
    [OpenedAt] datetimeoffset NOT NULL,
    [Status] int NOT NULL,
    [DecidedByUserId] int NULL,
    [DecidedByName] nvarchar(200) NULL,
    [DecidedAt] datetimeoffset NULL,
    [ReportedOn] date NULL,
    [Reference] nvarchar(100) NULL,
    [DecisionNote] nvarchar(4000) NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_SuspicionRecords] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_SuspicionRecords_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_SuspicionRecords_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_SuspicionRecords_Users_TenantId_CustomerId]
        FOREIGN KEY ([TenantId], [CustomerId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_SuspicionRecords_Users_TenantId_OpenedByUserId]
        FOREIGN KEY ([TenantId], [OpenedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_SuspicionRecords_Users_TenantId_DecidedByUserId]
        FOREIGN KEY ([TenantId], [DecidedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    -- R25, R26: Open, Reported or NotReported.
    CONSTRAINT [CK_SuspicionRecords_Status] CHECK ([Status] BETWEEN 0 AND 2),
    -- R26: who decided, the name and when exactly when it is decided.
    CONSTRAINT [CK_SuspicionRecords_Decided] CHECK (
        ([Status] = 0 AND [DecidedByUserId] IS NULL AND [DecidedByName] IS NULL AND [DecidedAt] IS NULL
            AND [DecisionNote] IS NULL)
        OR ([Status] <> 0 AND [DecidedByUserId] IS NOT NULL AND [DecidedByName] IS NOT NULL AND [DecidedAt] IS NOT NULL)),
    -- R26: the day and the reference of a report exactly when it was reported, the day not before the suspicion.
    CONSTRAINT [CK_SuspicionRecords_Reported] CHECK (
        ([Status] = 1 AND [ReportedOn] IS NOT NULL AND [Reference] IS NOT NULL AND [ReportedOn] >= [FormedOn])
        OR ([Status] <> 1 AND [ReportedOn] IS NULL AND [Reference] IS NULL)),
    -- R26: a decision not to report has a note.
    CONSTRAINT [CK_SuspicionRecords_NotReported] CHECK ([Status] <> 2 OR [DecisionNote] IS NOT NULL)
);

-- R28: the records of a firm, the newest first.
CREATE INDEX [IX_SuspicionRecords_TenantId_OpenedAt] ON [SuspicionRecords] ([TenantId], [OpenedAt]);

-- R28: the records of a Customer.
CREATE INDEX [IX_SuspicionRecords_CustomerId] ON [SuspicionRecords] ([CustomerId]);

-- R25: the alerts a suspicion record names.
CREATE TABLE [SuspicionRecordAlerts] (
    [SuspicionRecordId] int NOT NULL,
    [AlertId] int NOT NULL,
    [TenantId] int NOT NULL,
    CONSTRAINT [PK_SuspicionRecordAlerts] PRIMARY KEY ([SuspicionRecordId], [AlertId]),
    CONSTRAINT [FK_SuspicionRecordAlerts_SuspicionRecords_TenantId_SuspicionRecordId]
        FOREIGN KEY ([TenantId], [SuspicionRecordId]) REFERENCES [SuspicionRecords] ([TenantId], [Id]),
    CONSTRAINT [FK_SuspicionRecordAlerts_MonitoringAlerts_TenantId_AlertId]
        FOREIGN KEY ([TenantId], [AlertId]) REFERENCES [MonitoringAlerts] ([TenantId], [Id])
);

-- R28: the records that name an alert.
CREATE INDEX [IX_SuspicionRecordAlerts_AlertId] ON [SuspicionRecordAlerts] ([AlertId]);

-- R17, R19: the time through which the facts of a Tenant were checked.
CREATE TABLE [MonitoringCheckStates] (
    [TenantId] int NOT NULL,
    [CheckedThrough] datetimeoffset NOT NULL,
    CONSTRAINT [PK_MonitoringCheckStates] PRIMARY KEY ([TenantId]),
    CONSTRAINT [FK_MonitoringCheckStates_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id])
);

-- R30: the monitoring settings of a Tenant.
CREATE TABLE [TenantMonitoringSettings] (
    [TenantId] int NOT NULL,
    [RulePayerName] bit NOT NULL,
    [RuleExpectedDeposits] bit NOT NULL,
    [RuleInAndOut] bit NOT NULL,
    [RuleNewPayee] bit NOT NULL,
    [RuleOwnerChange] bit NOT NULL,
    [ExpectedDepositsPercentLow] int NOT NULL,
    [ExpectedDepositsPercentMedium] int NOT NULL,
    [ExpectedDepositsPercentHigh] int NOT NULL,
    [InAndOutDaysLow] int NOT NULL,
    [InAndOutDaysMedium] int NOT NULL,
    [InAndOutDaysHigh] int NOT NULL,
    [InAndOutPercent] int NOT NULL,
    [NewPayeeDaysLow] int NOT NULL,
    [NewPayeeDaysMedium] int NOT NULL,
    [NewPayeeDaysHigh] int NOT NULL,
    CONSTRAINT [PK_TenantMonitoringSettings] PRIMARY KEY ([TenantId]),
    CONSTRAINT [FK_TenantMonitoringSettings_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [CK_TenantMonitoringSettings_ExpectedDepositsPercent] CHECK (
        [ExpectedDepositsPercentLow] BETWEEN 100 AND 1000 AND [ExpectedDepositsPercentMedium] BETWEEN 100 AND 1000
        AND [ExpectedDepositsPercentHigh] BETWEEN 100 AND 1000),
    CONSTRAINT [CK_TenantMonitoringSettings_InAndOutDays] CHECK (
        [InAndOutDaysLow] BETWEEN 1 AND 90 AND [InAndOutDaysMedium] BETWEEN 1 AND 90 AND [InAndOutDaysHigh] BETWEEN 1 AND 90),
    CONSTRAINT [CK_TenantMonitoringSettings_InAndOutPercent] CHECK ([InAndOutPercent] BETWEEN 1 AND 100),
    CONSTRAINT [CK_TenantMonitoringSettings_NewPayeeDays] CHECK (
        [NewPayeeDaysLow] BETWEEN 1 AND 90 AND [NewPayeeDaysMedium] BETWEEN 1 AND 90 AND [NewPayeeDaysHigh] BETWEEN 1 AND 90)
);

-- R23: a review reason of the kind MonitoringAlert names its alert.
ALTER TABLE [DueDiligenceReviewReasons] ADD [AlertId] int NULL;

EXEC(N'
ALTER TABLE [DueDiligenceReviewReasons] ADD
    CONSTRAINT [FK_DueDiligenceReviewReasons_MonitoringAlerts_TenantId_AlertId]
        FOREIGN KEY ([TenantId], [AlertId]) REFERENCES [MonitoringAlerts] ([TenantId], [Id]);

-- Due-diligence-review §4.3 and R16a: the kind 7, MonitoringAlert.
ALTER TABLE [DueDiligenceReviewReasons] DROP CONSTRAINT [CK_DueDiligenceReviewReasons_Kind];
ALTER TABLE [DueDiligenceReviewReasons] ADD
    CONSTRAINT [CK_DueDiligenceReviewReasons_Kind] CHECK ([Kind] BETWEEN 0 AND 7);

-- §8.1 of that spec: each detail column for its kind, and only for it; the kind 7 has AlertId.
ALTER TABLE [DueDiligenceReviewReasons] DROP CONSTRAINT [CK_DueDiligenceReviewReasons_Detail];
ALTER TABLE [DueDiligenceReviewReasons] ADD
    CONSTRAINT [CK_DueDiligenceReviewReasons_Detail] CHECK (
        (([Kind] = 0 AND [DueOn] IS NOT NULL) OR ([Kind] <> 0 AND [DueOn] IS NULL))
        AND (([Kind] = 1 AND [ResidencyFrom] BETWEEN 0 AND 1 AND [ResidencyTo] BETWEEN 0 AND 1)
            OR ([Kind] <> 1 AND [ResidencyFrom] IS NULL AND [ResidencyTo] IS NULL))
        AND (([Kind] = 2 AND [NominatedBankAccountId] IS NOT NULL) OR ([Kind] <> 2 AND [NominatedBankAccountId] IS NULL))
        AND (([Kind] = 3 AND [HitId] IS NOT NULL) OR ([Kind] <> 3 AND [HitId] IS NULL))
        AND (([Kind] = 4 AND [VerificationId] IS NOT NULL) OR ([Kind] <> 4 AND [VerificationId] IS NULL))
        AND (([Kind] = 5 AND [RiskRatingName] IS NOT NULL) OR ([Kind] <> 5 AND [RiskRatingName] IS NULL))
        AND (([Kind] = 7 AND [AlertId] IS NOT NULL) OR ([Kind] <> 7 AND [AlertId] IS NULL)));

-- R19: every Tenant that exists is checked through the time of this script; no fact from before is read.
INSERT INTO [MonitoringCheckStates] ([TenantId], [CheckedThrough])
SELECT [Id], SYSDATETIMEOFFSET() FROM [Tenants];

-- R30: every Tenant that exists gets the starting settings.
INSERT INTO [TenantMonitoringSettings]
    ([TenantId], [RulePayerName], [RuleExpectedDeposits], [RuleInAndOut], [RuleNewPayee], [RuleOwnerChange],
     [ExpectedDepositsPercentLow], [ExpectedDepositsPercentMedium], [ExpectedDepositsPercentHigh],
     [InAndOutDaysLow], [InAndOutDaysMedium], [InAndOutDaysHigh], [InAndOutPercent],
     [NewPayeeDaysLow], [NewPayeeDaysMedium], [NewPayeeDaysHigh])
SELECT [Id], 1, 1, 1, 1, 1, 200, 150, 100, 7, 14, 30, 50, 7, 14, 30 FROM [Tenants];
');
