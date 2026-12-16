-- The due diligence file and the register (docs/features/due-diligence-file-and-register.md §6).
-- An end of a business relationship is the statement of a TenantAdmin that a Customer stopped being a customer of the
-- firm on a day; it is withdrawn, never deleted, and a Customer has at most one in force (R4 to R6). A record of a file
-- made says who made a due diligence file of a Customer, when, for what reason and with how many copies; it is written
-- once (R17). The record keeping settings of a Tenant are a table of their own, as the monitoring settings are, and
-- every Tenant that exists gets the starting value (R11). The Due Diligence Register is a twelfth catalog report (R32),
-- inserted last so that its guarded insert can run again on its own. Every FK is RESTRICT. No Customer gets an end.

-- R4 to R6: the ends of the business relationship of a Customer.
CREATE TABLE [BusinessRelationshipEnds] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [CustomerId] int NOT NULL,
    [EndedOn] date NOT NULL,
    [Note] nvarchar(1000) NOT NULL,
    [RecordedByUserId] int NOT NULL,
    [RecordedByName] nvarchar(200) NOT NULL,
    [RecordedAt] datetimeoffset NOT NULL,
    [WithdrawnByUserId] int NULL,
    [WithdrawnByName] nvarchar(200) NULL,
    [WithdrawnAt] datetimeoffset NULL,
    [WithdrawalNote] nvarchar(1000) NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_BusinessRelationshipEnds] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_BusinessRelationshipEnds_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_BusinessRelationshipEnds_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_BusinessRelationshipEnds_Users_TenantId_CustomerId]
        FOREIGN KEY ([TenantId], [CustomerId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_BusinessRelationshipEnds_Users_TenantId_RecordedByUserId]
        FOREIGN KEY ([TenantId], [RecordedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_BusinessRelationshipEnds_Users_TenantId_WithdrawnByUserId]
        FOREIGN KEY ([TenantId], [WithdrawnByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    -- R6: a withdrawal has who, the name, when and a note, all of them.
    CONSTRAINT [CK_BusinessRelationshipEnds_Withdrawal] CHECK (
        ([WithdrawnByUserId] IS NULL AND [WithdrawnByName] IS NULL AND [WithdrawnAt] IS NULL AND [WithdrawalNote] IS NULL)
        OR ([WithdrawnByUserId] IS NOT NULL AND [WithdrawnByName] IS NOT NULL AND [WithdrawnAt] IS NOT NULL
            AND [WithdrawalNote] IS NOT NULL))
);

-- R4: at most one end in force per Customer.
CREATE UNIQUE INDEX [UX_BusinessRelationshipEnds_CustomerId_InForce] ON [BusinessRelationshipEnds] ([CustomerId])
    WHERE [WithdrawnAt] IS NULL;

-- R39: the register reads the ends of a Tenant by their day.
CREATE INDEX [IX_BusinessRelationshipEnds_TenantId_EndedOn] ON [BusinessRelationshipEnds] ([TenantId], [EndedOn]);

-- R17: the records of a file made; a row is written once.
CREATE TABLE [DueDiligenceFileExports] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [CustomerId] int NOT NULL,
    [MadeByUserId] int NOT NULL,
    [MadeByName] nvarchar(200) NOT NULL,
    [MadeAt] datetimeoffset NOT NULL,
    [Reason] nvarchar(500) NOT NULL,
    [WithCopies] bit NOT NULL,
    [CopiesIncluded] int NOT NULL,
    [CopiesMissing] int NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_DueDiligenceFileExports] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_DueDiligenceFileExports_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_DueDiligenceFileExports_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceFileExports_Users_TenantId_CustomerId]
        FOREIGN KEY ([TenantId], [CustomerId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_DueDiligenceFileExports_Users_TenantId_MadeByUserId]
        FOREIGN KEY ([TenantId], [MadeByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    -- R17: both counts 0 or more, and 0 for a file without copies.
    CONSTRAINT [CK_DueDiligenceFileExports_Copies] CHECK (
        [CopiesIncluded] >= 0 AND [CopiesMissing] >= 0
        AND ([WithCopies] = 1 OR ([CopiesIncluded] = 0 AND [CopiesMissing] = 0)))
);

CREATE INDEX [IX_DueDiligenceFileExports_CustomerId_MadeAt] ON [DueDiligenceFileExports] ([CustomerId], [MadeAt]);

-- R11: the record keeping settings of a Tenant.
CREATE TABLE [TenantRecordKeepingSettings] (
    [TenantId] int NOT NULL,
    [RetentionYears] int NOT NULL,
    [ReviewOverdueDays] int NOT NULL,
    CONSTRAINT [PK_TenantRecordKeepingSettings] PRIMARY KEY ([TenantId]),
    CONSTRAINT [FK_TenantRecordKeepingSettings_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [CK_TenantRecordKeepingSettings_RetentionYears] CHECK ([RetentionYears] BETWEEN 5 AND 50),
    CONSTRAINT [CK_TenantRecordKeepingSettings_ReviewOverdueDays] CHECK ([ReviewOverdueDays] BETWEEN 1 AND 365)
);

-- R11: every Tenant that exists gets the starting settings.
EXEC(N'
INSERT INTO [TenantRecordKeepingSettings] ([TenantId], [RetentionYears], [ReviewOverdueDays])
SELECT [Id], 5, 30 FROM [Tenants];
');

-- R32: the Due Diligence Register in the catalog. Scope Tenant, manual and scheduled. Granted to nobody.
IF NOT EXISTS (SELECT 1 FROM [Reports] WHERE [Code] = N'due-diligence-register')
    INSERT INTO [Reports] ([PublicId], [Code], [Name], [Function], [Scope], [AllowedTriggers], [IsActive]) VALUES
        ('4c9e7b15-2a6d-4f83-b1c7-8e3f0d5a2acc', N'due-diligence-register', N'Due Diligence Register',
         N'Every customer of the firm with the state of the due diligence record, the level, the risk rating, the days of the approvals and the reviews, and counts of customers for a year.', N'Tenant', N'["manual","scheduled"]', 1);
