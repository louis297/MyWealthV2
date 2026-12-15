-- Electronic identity checks (docs/features/due-diligence-identity-checks.md §6.1).
-- A party of a due diligence record gets identity checks: one question to the Tenant's identity check provider, asked
-- for by a person of the firm with a stated consent and sent by the worker. An answer is up to ten results, one per
-- source. A verification may rest on identity checks, and an electronic one may carry a link, open or complete, with
-- the receipt of a first payment copied. An identity check connection keeps the state of its last send. A check keeps
-- no document number. Every FK is RESTRICT. No Customer gets a check, every verification that exists has no link, and
-- every Tenant that exists gets the connection simulator (R6).

-- R9, R10, R14, R18: an identity check of a party, never changed after its answer and never deleted.
CREATE TABLE [DueDiligenceIdentityChecks] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [RecordId] int NOT NULL,
    [PartyId] int NOT NULL,
    [SubmissionId] int NOT NULL,
    [Status] int NOT NULL,
    [FirstName] nvarchar(100) NULL,
    [MiddleNames] nvarchar(100) NULL,
    [FamilyName] nvarchar(100) NOT NULL,
    [DateOfBirth] date NOT NULL,
    [DocumentId] int NULL,
    [ConsentGivenOn] date NOT NULL,
    [ConsentHow] nvarchar(500) NOT NULL,
    [Connection] nvarchar(50) NOT NULL,
    [ProviderCountry] char(2) NOT NULL,
    [RequestedByUserId] int NOT NULL,
    [RequestedByName] nvarchar(200) NOT NULL,
    [RequestedAt] datetimeoffset NOT NULL,
    [Attempts] int NOT NULL CONSTRAINT [DF_DueDiligenceIdentityChecks_Attempts] DEFAULT (0),
    [LastAttemptAt] datetimeoffset NULL,
    [LastFailure] int NULL,
    [AnsweredAt] datetimeoffset NULL,
    [Reference] nvarchar(100) NULL,
    [CancelledByUserId] int NULL,
    [CancelledByName] nvarchar(200) NULL,
    [CancelledAt] datetimeoffset NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_DueDiligenceIdentityChecks] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_DueDiligenceIdentityChecks_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_DueDiligenceIdentityChecks_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceIdentityChecks_DueDiligenceRecords_TenantId_RecordId]
        FOREIGN KEY ([TenantId], [RecordId]) REFERENCES [DueDiligenceRecords] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceIdentityChecks_DueDiligenceParties_TenantId_PartyId]
        FOREIGN KEY ([TenantId], [PartyId]) REFERENCES [DueDiligenceParties] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceIdentityChecks_DueDiligenceSubmissions_TenantId_SubmissionId]
        FOREIGN KEY ([TenantId], [SubmissionId]) REFERENCES [DueDiligenceSubmissions] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceIdentityChecks_DueDiligenceDocuments_TenantId_DocumentId]
        FOREIGN KEY ([TenantId], [DocumentId]) REFERENCES [DueDiligenceDocuments] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceIdentityChecks_Users_TenantId_RequestedByUserId]
        FOREIGN KEY ([TenantId], [RequestedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceIdentityChecks_Users_TenantId_CancelledByUserId]
        FOREIGN KEY ([TenantId], [CancelledByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    -- R9: Pending, Answered or Cancelled.
    CONSTRAINT [CK_DueDiligenceIdentityChecks_Status] CHECK ([Status] BETWEEN 0 AND 2),
    -- R19: Unreachable, Timeout, Unauthorized, Unavailable, BadResponse, InvalidAnswer.
    CONSTRAINT [CK_DueDiligenceIdentityChecks_LastFailure] CHECK ([LastFailure] IS NULL OR [LastFailure] BETWEEN 0 AND 5),
    -- R21: the time and the reference of the answer exactly when it is answered.
    CONSTRAINT [CK_DueDiligenceIdentityChecks_Answer] CHECK (
        ([Status] = 1 AND [AnsweredAt] IS NOT NULL AND [Reference] IS NOT NULL)
        OR ([Status] <> 1 AND [AnsweredAt] IS NULL AND [Reference] IS NULL)),
    -- R14: who cancelled, with the name, and when, exactly when it is cancelled.
    CONSTRAINT [CK_DueDiligenceIdentityChecks_Cancelled] CHECK (
        ([Status] = 2 AND [CancelledByUserId] IS NOT NULL AND [CancelledByName] IS NOT NULL AND [CancelledAt] IS NOT NULL)
        OR ([Status] <> 2 AND [CancelledByUserId] IS NULL AND [CancelledByName] IS NULL AND [CancelledAt] IS NULL))
);

-- R18: the send step reads the pending checks of a connection, oldest first.
CREATE INDEX [IX_DueDiligenceIdentityChecks_Connection_Status_RequestedAt]
    ON [DueDiligenceIdentityChecks] ([Connection], [Status], [RequestedAt]);

CREATE INDEX [IX_DueDiligenceIdentityChecks_PartyId_RequestedAt] ON [DueDiligenceIdentityChecks] ([PartyId], [RequestedAt]);

-- R26: a document that a pending check names is not removed.
CREATE INDEX [IX_DueDiligenceIdentityChecks_DocumentId] ON [DueDiligenceIdentityChecks] ([DocumentId]);

-- R20, R21: the results of an answer, one per source, in the order of the answer; written once.
CREATE TABLE [DueDiligenceIdentityCheckResults] (
    [IdentityCheckId] int NOT NULL,
    [Position] int NOT NULL,
    [TenantId] int NOT NULL,
    [Source] nvarchar(200) NOT NULL,
    [NameOutcome] int NOT NULL,
    [DateOfBirthOutcome] int NOT NULL,
    [DocumentOutcome] int NOT NULL,
    [Detail] nvarchar(500) NULL,
    CONSTRAINT [PK_DueDiligenceIdentityCheckResults] PRIMARY KEY ([IdentityCheckId], [Position]),
    CONSTRAINT [UQ_DueDiligenceIdentityCheckResults_IdentityCheckId_Source] UNIQUE ([IdentityCheckId], [Source]),
    CONSTRAINT [FK_DueDiligenceIdentityCheckResults_DueDiligenceIdentityChecks_TenantId_IdentityCheckId]
        FOREIGN KEY ([TenantId], [IdentityCheckId]) REFERENCES [DueDiligenceIdentityChecks] ([TenantId], [Id]),
    -- R20: Matched, NotMatched or NotChecked.
    CONSTRAINT [CK_DueDiligenceIdentityCheckResults_Outcomes] CHECK (
        [NameOutcome] BETWEEN 0 AND 2 AND [DateOfBirthOutcome] BETWEEN 0 AND 2 AND [DocumentOutcome] BETWEEN 0 AND 2),
    -- R20: at most 10 results.
    CONSTRAINT [CK_DueDiligenceIdentityCheckResults_Position] CHECK ([Position] BETWEEN 0 AND 9)
);

-- R23: the identity checks a verification rests on.
CREATE TABLE [DueDiligenceVerificationIdentityChecks] (
    [VerificationId] int NOT NULL,
    [IdentityCheckId] int NOT NULL,
    [TenantId] int NOT NULL,
    CONSTRAINT [PK_DueDiligenceVerificationIdentityChecks] PRIMARY KEY ([VerificationId], [IdentityCheckId]),
    CONSTRAINT [FK_DueDiligenceVerificationIdentityChecks_DueDiligenceVerifications_TenantId_VerificationId]
        FOREIGN KEY ([TenantId], [VerificationId]) REFERENCES [DueDiligenceVerifications] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceVerificationIdentityChecks_DueDiligenceIdentityChecks_TenantId_IdentityCheckId]
        FOREIGN KEY ([TenantId], [IdentityCheckId]) REFERENCES [DueDiligenceIdentityChecks] ([TenantId], [Id])
);

-- R23: whether a verification rests on a check (inEvidence).
CREATE INDEX [IX_DueDiligenceVerificationIdentityChecks_IdentityCheckId]
    ON [DueDiligenceVerificationIdentityChecks] ([IdentityCheckId]);

-- R22: the last send of a connection. Not tenant-scoped: a connection serves every Tenant that names it.
CREATE TABLE [IdentityCheckConnectionStates] (
    [Connection] nvarchar(50) NOT NULL,
    [LastSucceededAt] datetimeoffset NULL,
    [LastFailedAt] datetimeoffset NULL,
    [LastFailure] int NULL,
    CONSTRAINT [PK_IdentityCheckConnectionStates] PRIMARY KEY ([Connection]),
    CONSTRAINT [CK_IdentityCheckConnectionStates_LastFailure] CHECK ([LastFailure] IS NULL OR [LastFailure] BETWEEN 0 AND 5)
);

-- R27 to R29: the link of an electronic verification, its completion and the receipt of a first payment.
ALTER TABLE [DueDiligenceVerifications] ADD
    [LinkMechanism] int NULL,
    [LinkNote] nvarchar(1000) NULL,
    [LinkCompletedOn] date NULL,
    [LinkCompletedByUserId] int NULL,
    [LinkCompletedByName] nvarchar(200) NULL,
    [LinkCompletedAt] datetimeoffset NULL,
    [LinkCompletionNote] nvarchar(1000) NULL,
    [LinkReceiptTransactionId] int NULL,
    [LinkReceiptValueDate] date NULL,
    [LinkReceiptPayerName] nvarchar(140) NULL,
    [LinkReceiptPayerAccount] nvarchar(40) NULL;

-- R6: the identity check setting of a Tenant.
ALTER TABLE [Tenants] ADD [IdentityCheckConnection] nvarchar(50) NULL;

EXEC(N'
-- R6, custodial-roadmap D19: every Tenant that exists gets simulator.
UPDATE [Tenants] SET [IdentityCheckConnection] = N''simulator'';

-- R24: an electronic verification names a check or a source, so a source is set only on an electronic one.
ALTER TABLE [DueDiligenceVerifications] DROP CONSTRAINT [CK_DueDiligenceVerifications_Source];
ALTER TABLE [DueDiligenceVerifications] ADD
    CONSTRAINT [CK_DueDiligenceVerifications_Source] CHECK ([Source] IS NULL OR [Method] = 2);

ALTER TABLE [DueDiligenceVerifications] ADD
    CONSTRAINT [FK_DueDiligenceVerifications_Users_TenantId_LinkCompletedByUserId]
        FOREIGN KEY ([TenantId], [LinkCompletedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceVerifications_Transactions_TenantId_LinkReceiptTransactionId]
        FOREIGN KEY ([TenantId], [LinkReceiptTransactionId]) REFERENCES [Transactions] ([TenantId], [Id]),
    -- R27: Biometric, FirstPayment, InPersonVisit or Other, on an electronic verification only.
    CONSTRAINT [CK_DueDiligenceVerifications_LinkMechanism] CHECK (
        [LinkMechanism] IS NULL OR ([LinkMechanism] BETWEEN 0 AND 3 AND [Method] = 2)),
    -- R27: no link column without a mechanism; Other has a note.
    CONSTRAINT [CK_DueDiligenceVerifications_Link] CHECK (
        ([LinkMechanism] IS NULL AND [LinkNote] IS NULL AND [LinkCompletedOn] IS NULL AND [LinkCompletedByUserId] IS NULL
            AND [LinkCompletedByName] IS NULL AND [LinkCompletedAt] IS NULL AND [LinkCompletionNote] IS NULL
            AND [LinkReceiptTransactionId] IS NULL AND [LinkReceiptValueDate] IS NULL AND [LinkReceiptPayerName] IS NULL
            AND [LinkReceiptPayerAccount] IS NULL)
        OR ([LinkMechanism] IS NOT NULL AND ([LinkMechanism] <> 3 OR [LinkNote] IS NOT NULL))),
    -- R28: the day, who and when of a completion all set or all null; its note only on a completed link.
    CONSTRAINT [CK_DueDiligenceVerifications_LinkCompletion] CHECK (
        ([LinkCompletedOn] IS NULL AND [LinkCompletedByUserId] IS NULL AND [LinkCompletedByName] IS NULL
            AND [LinkCompletedAt] IS NULL AND [LinkCompletionNote] IS NULL)
        OR ([LinkCompletedOn] IS NOT NULL AND [LinkCompletedByUserId] IS NOT NULL AND [LinkCompletedByName] IS NOT NULL
            AND [LinkCompletedAt] IS NOT NULL)),
    -- R29: a receipt only on a completed link by first payment, with the value date of the Transaction.
    CONSTRAINT [CK_DueDiligenceVerifications_LinkReceipt] CHECK (
        ([LinkReceiptTransactionId] IS NULL AND [LinkReceiptValueDate] IS NULL AND [LinkReceiptPayerName] IS NULL
            AND [LinkReceiptPayerAccount] IS NULL)
        OR ([LinkReceiptTransactionId] IS NOT NULL AND [LinkReceiptValueDate] IS NOT NULL AND [LinkMechanism] = 1
            AND [LinkCompletedOn] IS NOT NULL));
');
