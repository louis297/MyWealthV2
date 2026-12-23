-- Disclosure for advice (docs/features/advice-disclosure.md §6).
-- The disclosure statement of a Tenant and the adviser statement of an Adviser, each in versions that are never updated or
-- deleted; the disclosure lines of a Customer, which say what a person gave them on which day; the setting of a Tenant that
-- advice is given only after its disclosure; and the disclosure state a given advice record keeps.
-- A line is never changed after it is recorded, apart from its acknowledgement and its withdrawal, each set once (R17).
-- Held by the domain or by Application, since they span rows or need a read: a section of a line has a text in the line's
-- version; ChangedIn follows from the version before (R9, R14); a line is not given before its versions were written (R18).
-- The writer of a disclosure statement is a SystemAdmin, who has no Tenant, so the audit columns alone hold who and when.
-- Every FK is RESTRICT. Forward only, no back-fill: a Tenant without a row has version 0, an Adviser without a row has no
-- adviser statement, a Customer without a row has no line, every Tenant has the setting off, and every advice record that
-- exists keeps no state (R31).

CREATE TABLE [DisclosureStatementVersions] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [Number] int NOT NULL,
    [ChangeNote] nvarchar(1000) NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_DisclosureStatementVersions] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_DisclosureStatementVersions_TenantId_Number] UNIQUE ([TenantId], [Number]),
    CONSTRAINT [UQ_DisclosureStatementVersions_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_DisclosureStatementVersions_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [CK_DisclosureStatementVersions_Number] CHECK ([Number] >= 1)
);

-- R6: a row for each section that has a text. R9: ChangedIn is the number of the version that last changed it materially.
CREATE TABLE [DisclosureStatementSections] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [VersionId] int NOT NULL,
    [Section] tinyint NOT NULL,
    [Text] nvarchar(4000) NOT NULL,
    [ChangedIn] int NOT NULL,
    CONSTRAINT [PK_DisclosureStatementSections] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_DisclosureStatementSections_VersionId_Section] UNIQUE ([VersionId], [Section]),
    CONSTRAINT [FK_DisclosureStatementSections_DisclosureStatementVersions_TenantId_VersionId]
        FOREIGN KEY ([TenantId], [VersionId]) REFERENCES [DisclosureStatementVersions] ([TenantId], [Id]),
    -- 0 Products, 1 Limits, 2 Reliability, 3 Fees, 4 Conflicts, 5 Complaints, 6 Duties.
    CONSTRAINT [CK_DisclosureStatementSections_Section] CHECK ([Section] BETWEEN 0 AND 6),
    CONSTRAINT [CK_DisclosureStatementSections_ChangedIn] CHECK ([ChangedIn] >= 1)
);

-- R13, R14: what the firm states about one Adviser.
CREATE TABLE [AdviserStatementVersions] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [AdviserId] int NOT NULL,
    [Number] int NOT NULL,
    [FinancialAdviser] bit NOT NULL,
    [Reliability] nvarchar(2000) NULL,
    [ChangedIn] int NOT NULL,
    [WrittenByUserId] int NOT NULL,
    [WrittenByName] nvarchar(200) NOT NULL,
    [WrittenAt] datetimeoffset NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_AdviserStatementVersions] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_AdviserStatementVersions_AdviserId_Number] UNIQUE ([AdviserId], [Number]),
    CONSTRAINT [UQ_AdviserStatementVersions_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_AdviserStatementVersions_Users_TenantId_AdviserId]
        FOREIGN KEY ([TenantId], [AdviserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_AdviserStatementVersions_Users_TenantId_WrittenByUserId]
        FOREIGN KEY ([TenantId], [WrittenByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [CK_AdviserStatementVersions_Number] CHECK ([Number] >= 1),
    -- A number below 1 is the check above, so that each check names one mistake.
    CONSTRAINT [CK_AdviserStatementVersions_ChangedIn] CHECK (
        [Number] < 1 OR ([ChangedIn] >= 1 AND [ChangedIn] <= [Number]))
);

CREATE INDEX [IX_AdviserStatementVersions_WrittenByUserId] ON [AdviserStatementVersions] ([WrittenByUserId]);

CREATE TABLE [DisclosureLines] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [CustomerId] int NOT NULL,
    [GivenOn] date NOT NULL,
    [Channel] tinyint NOT NULL,
    [InWriting] bit NOT NULL,
    [WrittenOffered] bit NULL,
    [StatementVersionId] int NULL,
    [AdviserStatementVersionId] int NULL,
    [AdviserName] nvarchar(200) NULL,
    [Note] nvarchar(1000) NULL,
    [RecordedByUserId] int NOT NULL,
    [RecordedByName] nvarchar(200) NOT NULL,
    [RecordedAt] datetimeoffset NOT NULL,
    [AcknowledgedOn] date NULL,
    [AcknowledgedChannel] tinyint NULL,
    [AcknowledgementNote] nvarchar(1000) NULL,
    [AcknowledgedByUserId] int NULL,
    [AcknowledgedByName] nvarchar(200) NULL,
    [AcknowledgedAt] datetimeoffset NULL,
    [WithdrawnByUserId] int NULL,
    [WithdrawnByName] nvarchar(200) NULL,
    [WithdrawnAt] datetimeoffset NULL,
    [WithdrawalNote] nvarchar(1000) NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_DisclosureLines] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_DisclosureLines_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_DisclosureLines_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_DisclosureLines_Users_TenantId_CustomerId]
        FOREIGN KEY ([TenantId], [CustomerId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_DisclosureLines_Users_TenantId_RecordedByUserId]
        FOREIGN KEY ([TenantId], [RecordedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_DisclosureLines_Users_TenantId_AcknowledgedByUserId]
        FOREIGN KEY ([TenantId], [AcknowledgedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_DisclosureLines_Users_TenantId_WithdrawnByUserId]
        FOREIGN KEY ([TenantId], [WithdrawnByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_DisclosureLines_DisclosureStatementVersions_TenantId_StatementVersionId]
        FOREIGN KEY ([TenantId], [StatementVersionId]) REFERENCES [DisclosureStatementVersions] ([TenantId], [Id]),
    CONSTRAINT [FK_DisclosureLines_AdviserStatementVersions_TenantId_AdviserStatementVersionId]
        FOREIGN KEY ([TenantId], [AdviserStatementVersionId]) REFERENCES [AdviserStatementVersions] ([TenantId], [Id]),
    -- R18, R21: 0 InPerson, 1 Phone, 2 VideoCall, 3 Email, 4 Post, 5 Other.
    CONSTRAINT [CK_DisclosureLines_Channel] CHECK ([Channel] BETWEEN 0 AND 5),
    CONSTRAINT [CK_DisclosureLines_AcknowledgedChannel] CHECK ([AcknowledgedChannel] BETWEEN 0 AND 5),
    -- R19: whether it was offered in writing is said exactly when it was not given in writing.
    CONSTRAINT [CK_DisclosureLines_WrittenOffered] CHECK (
        ([InWriting] = 1 AND [WrittenOffered] IS NULL) OR ([InWriting] = 0 AND [WrittenOffered] IS NOT NULL)),
    -- R17: some sections, the statement of an Adviser, or both.
    CONSTRAINT [CK_DisclosureLines_Given] CHECK ([StatementVersionId] IS NOT NULL OR [AdviserStatementVersionId] IS NOT NULL),
    CONSTRAINT [CK_DisclosureLines_AdviserName] CHECK (
        ([AdviserStatementVersionId] IS NULL AND [AdviserName] IS NULL)
        OR ([AdviserStatementVersionId] IS NOT NULL AND [AdviserName] IS NOT NULL)),
    -- R21: whole or not there, and not before the day of the line. The note may be left out.
    CONSTRAINT [CK_DisclosureLines_Acknowledgement] CHECK (
        ([AcknowledgedOn] IS NULL AND [AcknowledgedChannel] IS NULL AND [AcknowledgementNote] IS NULL
            AND [AcknowledgedByUserId] IS NULL AND [AcknowledgedByName] IS NULL AND [AcknowledgedAt] IS NULL)
        OR ([AcknowledgedOn] IS NOT NULL AND [AcknowledgedChannel] IS NOT NULL
            AND [AcknowledgedByUserId] IS NOT NULL AND [AcknowledgedByName] IS NOT NULL AND [AcknowledgedAt] IS NOT NULL
            AND [AcknowledgedOn] >= [GivenOn])),
    -- R22: who, when and why, or none of them.
    CONSTRAINT [CK_DisclosureLines_Withdrawal] CHECK (
        ([WithdrawnByUserId] IS NULL AND [WithdrawnByName] IS NULL AND [WithdrawnAt] IS NULL AND [WithdrawalNote] IS NULL)
        OR ([WithdrawnByUserId] IS NOT NULL AND [WithdrawnByName] IS NOT NULL AND [WithdrawnAt] IS NOT NULL
            AND [WithdrawalNote] IS NOT NULL))
);

CREATE INDEX [IX_DisclosureLines_CustomerId_GivenOn] ON [DisclosureLines] ([CustomerId], [GivenOn]);
CREATE INDEX [IX_DisclosureLines_StatementVersionId] ON [DisclosureLines] ([StatementVersionId]);
CREATE INDEX [IX_DisclosureLines_AdviserStatementVersionId] ON [DisclosureLines] ([AdviserStatementVersionId]);
CREATE INDEX [IX_DisclosureLines_RecordedByUserId] ON [DisclosureLines] ([RecordedByUserId]);
CREATE INDEX [IX_DisclosureLines_AcknowledgedByUserId] ON [DisclosureLines] ([AcknowledgedByUserId]);
CREATE INDEX [IX_DisclosureLines_WithdrawnByUserId] ON [DisclosureLines] ([WithdrawnByUserId]);

-- R18: the sections of the version that were given.
CREATE TABLE [DisclosureLineSections] (
    [LineId] int NOT NULL,
    [Section] tinyint NOT NULL,
    [TenantId] int NOT NULL,
    CONSTRAINT [PK_DisclosureLineSections] PRIMARY KEY ([LineId], [Section]),
    CONSTRAINT [FK_DisclosureLineSections_DisclosureLines_TenantId_LineId]
        FOREIGN KEY ([TenantId], [LineId]) REFERENCES [DisclosureLines] ([TenantId], [Id]),
    CONSTRAINT [CK_DisclosureLineSections_Section] CHECK ([Section] BETWEEN 0 AND 6)
);

-- R30: the disclosure setting of a Tenant.
ALTER TABLE [Tenants] ADD
    [AdviceNeedsDisclosure] bit NOT NULL CONSTRAINT [DF_Tenants_AdviceNeedsDisclosure] DEFAULT (0);

-- R34: what a give keeps. A record that was given before this script has none, so a given record may have none.
ALTER TABLE [AdviceRecords] ADD
    [DisclosureState] tinyint NULL,
    -- 0 Complete, 1 Incomplete.
    CONSTRAINT [CK_AdviceRecords_DisclosureState] CHECK ([DisclosureState] BETWEEN 0 AND 1),
    CONSTRAINT [CK_AdviceRecords_DisclosureStateKept] CHECK ([Status] <> 0 OR [DisclosureState] IS NULL);
