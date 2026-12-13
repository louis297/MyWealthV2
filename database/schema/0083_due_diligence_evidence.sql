-- Evidence of identity (docs/features/due-diligence-evidence.md §6).
-- The evidence of a party of a due diligence record: its identity documents, as fields written once; the copies of a
-- document, whose bytes are in the document store under StorageKey; the verifications, each the statement of a person
-- of the firm, with the name and the date of birth it verified; the documents a verification rests on; and each read
-- of a full document number or of a copy. A document is removed only while no verification rests on it, and its row
-- stays with its values cleared. That a verification names only documents of its own party is held by the
-- application. The country is not a foreign key: Countries is a constant list in Domain. Every FK is RESTRICT.
-- Forward only, no back-fill: no party has evidence.

CREATE TABLE [DueDiligenceDocuments] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [PartyId] int NOT NULL,
    [Type] int NOT NULL,
    [Description] nvarchar(200) NULL,
    [IssuingCountry] char(2) NULL,
    [Number] nvarchar(50) NULL,
    [NumberNormalized] nvarchar(50) NULL,
    [IssueDate] date NULL,
    [ExpiryDate] date NULL,
    [CertifierName] nvarchar(200) NULL,
    [CertifierCapacity] nvarchar(100) NULL,
    [CertifiedOn] date NULL,
    [RecordedByUserId] int NOT NULL,
    [RecordedAt] datetimeoffset NOT NULL,
    [RemovedByUserId] int NULL,
    [RemovedAt] datetimeoffset NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_DueDiligenceDocuments] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_DueDiligenceDocuments_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_DueDiligenceDocuments_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceDocuments_DueDiligenceParties_TenantId_PartyId]
        FOREIGN KEY ([TenantId], [PartyId]) REFERENCES [DueDiligenceParties] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceDocuments_Users_TenantId_RecordedByUserId]
        FOREIGN KEY ([TenantId], [RecordedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceDocuments_Users_TenantId_RemovedByUserId]
        FOREIGN KEY ([TenantId], [RemovedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    -- R8: the eleven types.
    CONSTRAINT [CK_DueDiligenceDocuments_Type] CHECK ([Type] BETWEEN 0 AND 10),
    -- R10: a number and its normalised form, or neither.
    CONSTRAINT [CK_DueDiligenceDocuments_Number] CHECK (
        ([Number] IS NULL AND [NumberNormalized] IS NULL)
        OR ([Number] IS NOT NULL AND [NumberNormalized] IS NOT NULL)),
    -- R12: the three fields of a certification, or none.
    CONSTRAINT [CK_DueDiligenceDocuments_Certification] CHECK (
        ([CertifierName] IS NULL AND [CertifierCapacity] IS NULL AND [CertifiedOn] IS NULL)
        OR ([CertifierName] IS NOT NULL AND [CertifierCapacity] IS NOT NULL AND [CertifiedOn] IS NOT NULL)),
    CONSTRAINT [CK_DueDiligenceDocuments_Removal] CHECK (
        ([RemovedByUserId] IS NULL AND [RemovedAt] IS NULL)
        OR ([RemovedByUserId] IS NOT NULL AND [RemovedAt] IS NOT NULL)),
    -- R14: a removed document keeps no value.
    CONSTRAINT [CK_DueDiligenceDocuments_RemovedHasNoValue] CHECK (
        [RemovedAt] IS NULL
        OR ([Number] IS NULL AND [Description] IS NULL AND [IssueDate] IS NULL AND [ExpiryDate] IS NULL
            AND [CertifierName] IS NULL)),
    -- R11.
    CONSTRAINT [CK_DueDiligenceDocuments_ExpiryDate] CHECK (
        [ExpiryDate] IS NULL OR [IssueDate] IS NULL OR [ExpiryDate] >= [IssueDate])
);

CREATE INDEX [IX_DueDiligenceDocuments_PartyId] ON [DueDiligenceDocuments] ([PartyId]);

-- R30: the same document under another Customer of the Tenant.
CREATE INDEX [IX_DueDiligenceDocuments_SameNumber]
    ON [DueDiligenceDocuments] ([TenantId], [Type], [IssuingCountry], [NumberNormalized])
    WHERE [NumberNormalized] IS NOT NULL;

CREATE TABLE [DueDiligenceDocumentFiles] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [DocumentId] int NOT NULL,
    [ContentType] varchar(20) NOT NULL,
    [SizeBytes] int NOT NULL,
    [Sha256] binary(32) NOT NULL,
    [StorageKey] varchar(80) NOT NULL,
    [UploadedByUserId] int NOT NULL,
    [UploadedAt] datetimeoffset NOT NULL,
    [RemovedByUserId] int NULL,
    [RemovedAt] datetimeoffset NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_DueDiligenceDocumentFiles] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_DueDiligenceDocumentFiles_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_DueDiligenceDocumentFiles_StorageKey] UNIQUE ([StorageKey]),
    CONSTRAINT [UQ_DueDiligenceDocumentFiles_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceDocumentFiles_DueDiligenceDocuments_TenantId_DocumentId]
        FOREIGN KEY ([TenantId], [DocumentId]) REFERENCES [DueDiligenceDocuments] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceDocumentFiles_Users_TenantId_UploadedByUserId]
        FOREIGN KEY ([TenantId], [UploadedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceDocumentFiles_Users_TenantId_RemovedByUserId]
        FOREIGN KEY ([TenantId], [RemovedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    -- R16: a JPEG, a PNG or a PDF.
    CONSTRAINT [CK_DueDiligenceDocumentFiles_ContentType]
        CHECK ([ContentType] IN ('image/jpeg', 'image/png', 'application/pdf')),
    CONSTRAINT [CK_DueDiligenceDocumentFiles_SizeBytes] CHECK ([SizeBytes] > 0),
    CONSTRAINT [CK_DueDiligenceDocumentFiles_Removal] CHECK (
        ([RemovedByUserId] IS NULL AND [RemovedAt] IS NULL)
        OR ([RemovedByUserId] IS NOT NULL AND [RemovedAt] IS NOT NULL))
);

CREATE INDEX [IX_DueDiligenceDocumentFiles_DocumentId] ON [DueDiligenceDocumentFiles] ([DocumentId]);

CREATE TABLE [DueDiligenceVerifications] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [PartyId] int NOT NULL,
    [SubmissionId] int NOT NULL,
    [Method] int NOT NULL,
    [VerifiesName] bit NOT NULL,
    [VerifiesDateOfBirth] bit NOT NULL,
    [FirstName] nvarchar(100) NULL,
    [MiddleNames] nvarchar(100) NULL,
    [FamilyName] nvarchar(100) NULL,
    [DateOfBirth] date NULL,
    [VerifiedOn] date NOT NULL,
    [Source] nvarchar(200) NULL,
    [SourceReference] nvarchar(100) NULL,
    [Note] nvarchar(1000) NULL,
    [VerifiedByUserId] int NOT NULL,
    [VerifiedByName] nvarchar(200) NOT NULL,
    [RecordedAt] datetimeoffset NOT NULL,
    [WithdrawnByUserId] int NULL,
    [WithdrawnAt] datetimeoffset NULL,
    [WithdrawalReason] nvarchar(1000) NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_DueDiligenceVerifications] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_DueDiligenceVerifications_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_DueDiligenceVerifications_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceVerifications_DueDiligenceParties_TenantId_PartyId]
        FOREIGN KEY ([TenantId], [PartyId]) REFERENCES [DueDiligenceParties] ([TenantId], [Id]),
    -- R5: the particulars of the party in the submission it read.
    CONSTRAINT [FK_DueDiligenceVerifications_DueDiligencePersonParticulars_SubmissionId_PartyId]
        FOREIGN KEY ([SubmissionId], [PartyId]) REFERENCES [DueDiligencePersonParticulars] ([SubmissionId], [PartyId]),
    CONSTRAINT [FK_DueDiligenceVerifications_Users_TenantId_VerifiedByUserId]
        FOREIGN KEY ([TenantId], [VerifiedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceVerifications_Users_TenantId_WithdrawnByUserId]
        FOREIGN KEY ([TenantId], [WithdrawnByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    -- R24: the four methods.
    CONSTRAINT [CK_DueDiligenceVerifications_Method] CHECK ([Method] BETWEEN 0 AND 3),
    -- R23: at least one particular.
    CONSTRAINT [CK_DueDiligenceVerifications_Verifies] CHECK ([VerifiesName] = 1 OR [VerifiesDateOfBirth] = 1),
    -- R23: a family name when it verifies the name, no name when it does not.
    CONSTRAINT [CK_DueDiligenceVerifications_Name] CHECK (
        ([VerifiesName] = 1 AND [FamilyName] IS NOT NULL)
        OR ([VerifiesName] = 0 AND [FirstName] IS NULL AND [MiddleNames] IS NULL AND [FamilyName] IS NULL)),
    -- R23: a date of birth if and only if it verifies it.
    CONSTRAINT [CK_DueDiligenceVerifications_DateOfBirth] CHECK (
        ([VerifiesDateOfBirth] = 1 AND [DateOfBirth] IS NOT NULL)
        OR ([VerifiesDateOfBirth] = 0 AND [DateOfBirth] IS NULL)),
    -- R24: a source if and only if the method is Electronic; a reference only then.
    CONSTRAINT [CK_DueDiligenceVerifications_Source] CHECK (
        ([Method] = 2 AND [Source] IS NOT NULL) OR ([Method] <> 2 AND [Source] IS NULL)),
    CONSTRAINT [CK_DueDiligenceVerifications_SourceReference] CHECK ([SourceReference] IS NULL OR [Method] = 2),
    -- R24: a note for the method Other.
    CONSTRAINT [CK_DueDiligenceVerifications_Note] CHECK ([Method] <> 3 OR [Note] IS NOT NULL),
    -- R27: who, when and why, all three or none.
    CONSTRAINT [CK_DueDiligenceVerifications_Withdrawal] CHECK (
        ([WithdrawnByUserId] IS NULL AND [WithdrawnAt] IS NULL AND [WithdrawalReason] IS NULL)
        OR ([WithdrawnByUserId] IS NOT NULL AND [WithdrawnAt] IS NOT NULL AND [WithdrawalReason] IS NOT NULL))
);

CREATE INDEX [IX_DueDiligenceVerifications_PartyId] ON [DueDiligenceVerifications] ([PartyId]);

CREATE TABLE [DueDiligenceVerificationDocuments] (
    [VerificationId] int NOT NULL,
    [DocumentId] int NOT NULL,
    [TenantId] int NOT NULL,
    CONSTRAINT [PK_DueDiligenceVerificationDocuments] PRIMARY KEY ([VerificationId], [DocumentId]),
    CONSTRAINT [FK_DueDiligenceVerificationDocuments_DueDiligenceVerifications_TenantId_VerificationId]
        FOREIGN KEY ([TenantId], [VerificationId]) REFERENCES [DueDiligenceVerifications] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceVerificationDocuments_DueDiligenceDocuments_TenantId_DocumentId]
        FOREIGN KEY ([TenantId], [DocumentId]) REFERENCES [DueDiligenceDocuments] ([TenantId], [Id])
);

-- R14, R19: whether a verification rests on a document.
CREATE INDEX [IX_DueDiligenceVerificationDocuments_DocumentId] ON [DueDiligenceVerificationDocuments] ([DocumentId]);

CREATE TABLE [DueDiligenceDocumentReads] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [DocumentId] int NOT NULL,
    [FileId] int NULL,
    [Kind] int NOT NULL,
    [ReadByUserId] int NOT NULL,
    [ReadAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_DueDiligenceDocumentReads] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_DueDiligenceDocumentReads_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceDocumentReads_DueDiligenceDocuments_TenantId_DocumentId]
        FOREIGN KEY ([TenantId], [DocumentId]) REFERENCES [DueDiligenceDocuments] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceDocumentReads_DueDiligenceDocumentFiles_TenantId_FileId]
        FOREIGN KEY ([TenantId], [FileId]) REFERENCES [DueDiligenceDocumentFiles] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceDocumentReads_Users_TenantId_ReadByUserId]
        FOREIGN KEY ([TenantId], [ReadByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    -- R33: Number or Copy.
    CONSTRAINT [CK_DueDiligenceDocumentReads_Kind] CHECK ([Kind] IN (0, 1)),
    -- R33: a copy names the file, a number names none.
    CONSTRAINT [CK_DueDiligenceDocumentReads_FileId] CHECK (
        ([Kind] = 1 AND [FileId] IS NOT NULL) OR ([Kind] = 0 AND [FileId] IS NULL))
);

CREATE INDEX [IX_DueDiligenceDocumentReads_DocumentId_ReadAt] ON [DueDiligenceDocumentReads] ([DocumentId], [ReadAt]);
