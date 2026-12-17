-- Due diligence done by someone else (docs/features/due-diligence-reliance.md §6).
-- A reliance arrangement is the Tenant's record of its arrangement with one other firm: a direction (0 Inward,
-- 1 Outward), a basis (0 ReportingEntity, 1 OverseasEquivalent, 2 BusinessGroupMember, 3 Agent), the other firm, the
-- day the two agreed and a note, in force until it is ended; never deleted. A verification gains the method 4,
-- Reliance, which names an inward arrangement and keeps its firm name, and the verification records: a request and a
-- receipt with typed days. A document that came with them is marked. A review reason gains the kind 8, RelianceEnded,
-- which names its verification and the arrangement. A file made gains its form (0 Whole, 1 Reliance), the arrangement
-- with the firm name it kept, and the day the other firm asked. Every FK is RESTRICT. No back-fill: every verification
-- that exists has a method from 0 to 3, and every file made is Whole.
-- The applicator runs a script as one batch, so the statements that name a new column run through EXEC.

SET XACT_ABORT ON;
BEGIN TRANSACTION;

-- R5 to R10: the arrangements of a Tenant.
CREATE TABLE [RelianceArrangements] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [Direction] int NOT NULL,
    [Basis] int NOT NULL,
    [FirmName] nvarchar(200) NOT NULL,
    [Country] char(2) NOT NULL,
    [Registration] nvarchar(100) NULL,
    [AgreedOn] date NOT NULL,
    [Note] nvarchar(2000) NULL,
    [CreatedByUserId] int NOT NULL,
    [CreatedByName] nvarchar(200) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [EndedOn] date NULL,
    [EndedByUserId] int NULL,
    [EndedByName] nvarchar(200) NULL,
    [EndedAt] datetimeoffset NULL,
    [EndNote] nvarchar(1000) NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_RelianceArrangements] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_RelianceArrangements_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_RelianceArrangements_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_RelianceArrangements_Users_TenantId_CreatedByUserId]
        FOREIGN KEY ([TenantId], [CreatedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_RelianceArrangements_Users_TenantId_EndedByUserId]
        FOREIGN KEY ([TenantId], [EndedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    -- R6, R7: the names of a direction and of a basis.
    CONSTRAINT [CK_RelianceArrangements_Direction] CHECK ([Direction] BETWEEN 0 AND 1),
    CONSTRAINT [CK_RelianceArrangements_Basis] CHECK ([Basis] BETWEEN 0 AND 3),
    -- R7, R8: an overseas equivalent is inward and resident in another country than New Zealand.
    CONSTRAINT [CK_RelianceArrangements_OverseasEquivalent] CHECK (
        [Basis] <> 1 OR ([Direction] = 0 AND [Country] <> 'NZ')),
    -- R8: an inward arrangement says what the firm did to satisfy itself.
    CONSTRAINT [CK_RelianceArrangements_Note] CHECK ([Direction] <> 0 OR [Note] IS NOT NULL),
    -- R10: an end has the day, who, the name, when and a note, all of them.
    CONSTRAINT [CK_RelianceArrangements_End] CHECK (
        ([EndedOn] IS NULL AND [EndedByUserId] IS NULL AND [EndedByName] IS NULL AND [EndedAt] IS NULL
            AND [EndNote] IS NULL)
        OR ([EndedOn] IS NOT NULL AND [EndedByUserId] IS NOT NULL AND [EndedByName] IS NOT NULL
            AND [EndedAt] IS NOT NULL AND [EndNote] IS NOT NULL)),
    -- R10: an arrangement ends on or after the day it was agreed.
    CONSTRAINT [CK_RelianceArrangements_EndedOn] CHECK ([EndedOn] IS NULL OR [EndedOn] >= [AgreedOn])
);

-- R11: the list of a Tenant, by direction and in the order of the firm name.
CREATE INDEX [IX_RelianceArrangements_TenantId_Direction_FirmName]
    ON [RelianceArrangements] ([TenantId], [Direction], [FirmName]);

-- R13 to R19: the arrangement of a verification by reliance, and its verification records.
ALTER TABLE [DueDiligenceVerifications] ADD
    [RelianceArrangementId] int NULL,
    [RelianceFirmName] nvarchar(200) NULL,
    [RecordsRequestedOn] date NULL,
    [RecordsRequestedByUserId] int NULL,
    [RecordsRequestedByName] nvarchar(200) NULL,
    [RecordsRequestedAt] datetimeoffset NULL,
    [RecordsReceivedOn] date NULL,
    [RecordsReceivedByUserId] int NULL,
    [RecordsReceivedByName] nvarchar(200) NULL,
    [RecordsReceivedAt] datetimeoffset NULL,
    [RecordsNote] nvarchar(1000) NULL;

-- R19: whether a document came with the verification records.
ALTER TABLE [DueDiligenceVerificationDocuments] ADD [WithRecords] bit NOT NULL
    CONSTRAINT [DF_DueDiligenceVerificationDocuments_WithRecords] DEFAULT (0);

-- R21: a review reason of the kind RelianceEnded names the arrangement.
ALTER TABLE [DueDiligenceReviewReasons] ADD [RelianceArrangementId] int NULL;

-- R28: the form of a file made, the arrangement with the firm name it kept, and the day the other firm asked.
ALTER TABLE [DueDiligenceFileExports] ADD
    [Form] int NOT NULL CONSTRAINT [DF_DueDiligenceFileExports_Form] DEFAULT (0),
    [RelianceArrangementId] int NULL,
    [RelianceFirmName] nvarchar(200) NULL,
    [RequestedOn] date NULL;

EXEC(N'
ALTER TABLE [DueDiligenceVerifications] ADD
    CONSTRAINT [FK_DueDiligenceVerifications_RelianceArrangements_TenantId_RelianceArrangementId]
        FOREIGN KEY ([TenantId], [RelianceArrangementId]) REFERENCES [RelianceArrangements] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceVerifications_Users_TenantId_RecordsRequestedByUserId]
        FOREIGN KEY ([TenantId], [RecordsRequestedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceVerifications_Users_TenantId_RecordsReceivedByUserId]
        FOREIGN KEY ([TenantId], [RecordsReceivedByUserId]) REFERENCES [Users] ([TenantId], [Id]);

-- R13: the fifth method, Reliance (4).
ALTER TABLE [DueDiligenceVerifications] DROP CONSTRAINT [CK_DueDiligenceVerifications_Method];
ALTER TABLE [DueDiligenceVerifications] ADD
    CONSTRAINT [CK_DueDiligenceVerifications_Method] CHECK ([Method] BETWEEN 0 AND 4);

-- R13: a reference of the other firm is taken for Electronic and for Reliance.
ALTER TABLE [DueDiligenceVerifications] DROP CONSTRAINT [CK_DueDiligenceVerifications_SourceReference];
ALTER TABLE [DueDiligenceVerifications] ADD
    CONSTRAINT [CK_DueDiligenceVerifications_SourceReference] CHECK ([SourceReference] IS NULL OR [Method] IN (2, 4));

ALTER TABLE [DueDiligenceVerifications] ADD
    -- R13, R15: the arrangement and the firm name it kept, both iff the method is Reliance.
    CONSTRAINT [CK_DueDiligenceVerifications_Reliance] CHECK (
        ([Method] = 4 AND [RelianceArrangementId] IS NOT NULL AND [RelianceFirmName] IS NOT NULL)
        OR ([Method] <> 4 AND [RelianceArrangementId] IS NULL AND [RelianceFirmName] IS NULL)),
    -- R18: the day, who, the name and when of a request, all set or all null.
    CONSTRAINT [CK_DueDiligenceVerifications_RecordsRequest] CHECK (
        ([RecordsRequestedOn] IS NULL AND [RecordsRequestedByUserId] IS NULL AND [RecordsRequestedByName] IS NULL
            AND [RecordsRequestedAt] IS NULL)
        OR ([RecordsRequestedOn] IS NOT NULL AND [RecordsRequestedByUserId] IS NOT NULL
            AND [RecordsRequestedByName] IS NOT NULL AND [RecordsRequestedAt] IS NOT NULL)),
    -- R19: the day, who, the name and when of a receipt, all set or all null.
    CONSTRAINT [CK_DueDiligenceVerifications_RecordsReceipt] CHECK (
        ([RecordsReceivedOn] IS NULL AND [RecordsReceivedByUserId] IS NULL AND [RecordsReceivedByName] IS NULL
            AND [RecordsReceivedAt] IS NULL)
        OR ([RecordsReceivedOn] IS NOT NULL AND [RecordsReceivedByUserId] IS NOT NULL
            AND [RecordsReceivedByName] IS NOT NULL AND [RecordsReceivedAt] IS NOT NULL)),
    -- R17: only a verification by reliance has verification records.
    CONSTRAINT [CK_DueDiligenceVerifications_Records] CHECK (
        [Method] = 4 OR ([RecordsRequestedOn] IS NULL AND [RecordsReceivedOn] IS NULL AND [RecordsNote] IS NULL)),
    -- R19: the note of the records only with a receipt.
    CONSTRAINT [CK_DueDiligenceVerifications_RecordsNote] CHECK ([RecordsNote] IS NULL OR [RecordsReceivedOn] IS NOT NULL),
    -- R19: a receipt is not before its request.
    CONSTRAINT [CK_DueDiligenceVerifications_RecordsOrder] CHECK (
        [RecordsReceivedOn] IS NULL OR [RecordsRequestedOn] IS NULL OR [RecordsReceivedOn] >= [RecordsRequestedOn]);

-- R11, R21: the verifications that name an arrangement.
CREATE INDEX [IX_DueDiligenceVerifications_RelianceArrangementId] ON [DueDiligenceVerifications] ([RelianceArrangementId])
    WHERE [RelianceArrangementId] IS NOT NULL;

ALTER TABLE [DueDiligenceReviewReasons] ADD
    CONSTRAINT [FK_DueDiligenceReviewReasons_RelianceArrangements_TenantId_RelianceArrangementId]
        FOREIGN KEY ([TenantId], [RelianceArrangementId]) REFERENCES [RelianceArrangements] ([TenantId], [Id]);

-- Due-diligence-review §4.3 and R16b: the kind 8, RelianceEnded.
ALTER TABLE [DueDiligenceReviewReasons] DROP CONSTRAINT [CK_DueDiligenceReviewReasons_Kind];
ALTER TABLE [DueDiligenceReviewReasons] ADD
    CONSTRAINT [CK_DueDiligenceReviewReasons_Kind] CHECK ([Kind] BETWEEN 0 AND 8);

-- Each detail column for its kind, and only for it; the kinds 4 and 8 have VerificationId, and 8 the arrangement.
ALTER TABLE [DueDiligenceReviewReasons] DROP CONSTRAINT [CK_DueDiligenceReviewReasons_Detail];
ALTER TABLE [DueDiligenceReviewReasons] ADD
    CONSTRAINT [CK_DueDiligenceReviewReasons_Detail] CHECK (
        (([Kind] = 0 AND [DueOn] IS NOT NULL) OR ([Kind] <> 0 AND [DueOn] IS NULL))
        AND (([Kind] = 1 AND [ResidencyFrom] BETWEEN 0 AND 1 AND [ResidencyTo] BETWEEN 0 AND 1)
            OR ([Kind] <> 1 AND [ResidencyFrom] IS NULL AND [ResidencyTo] IS NULL))
        AND (([Kind] = 2 AND [NominatedBankAccountId] IS NOT NULL) OR ([Kind] <> 2 AND [NominatedBankAccountId] IS NULL))
        AND (([Kind] = 3 AND [HitId] IS NOT NULL) OR ([Kind] <> 3 AND [HitId] IS NULL))
        AND (([Kind] IN (4, 8) AND [VerificationId] IS NOT NULL) OR ([Kind] NOT IN (4, 8) AND [VerificationId] IS NULL))
        AND (([Kind] = 5 AND [RiskRatingName] IS NOT NULL) OR ([Kind] <> 5 AND [RiskRatingName] IS NULL))
        AND (([Kind] = 7 AND [AlertId] IS NOT NULL) OR ([Kind] <> 7 AND [AlertId] IS NULL))
        AND (([Kind] = 8 AND [RelianceArrangementId] IS NOT NULL) OR ([Kind] <> 8 AND [RelianceArrangementId] IS NULL)));

ALTER TABLE [DueDiligenceFileExports] ADD
    CONSTRAINT [FK_DueDiligenceFileExports_RelianceArrangements_TenantId_RelianceArrangementId]
        FOREIGN KEY ([TenantId], [RelianceArrangementId]) REFERENCES [RelianceArrangements] ([TenantId], [Id]),
    -- R28: Whole or Reliance.
    CONSTRAINT [CK_DueDiligenceFileExports_Form] CHECK ([Form] BETWEEN 0 AND 1),
    -- R28: the arrangement and the firm name it kept, both iff the form is Reliance.
    CONSTRAINT [CK_DueDiligenceFileExports_Reliance] CHECK (
        ([Form] = 1 AND [RelianceArrangementId] IS NOT NULL AND [RelianceFirmName] IS NOT NULL)
        OR ([Form] = 0 AND [RelianceArrangementId] IS NULL AND [RelianceFirmName] IS NULL)),
    -- R28: the day the other firm asked, only for a reliance file.
    CONSTRAINT [CK_DueDiligenceFileExports_RequestedOn] CHECK ([RequestedOn] IS NULL OR [Form] = 1);
');

COMMIT TRANSACTION;
