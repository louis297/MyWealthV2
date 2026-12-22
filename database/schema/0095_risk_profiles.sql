-- Risk profiles (docs/features/risk-profiles.md §6).
-- The risk questionnaire of a Tenant and the risk profile assessments of its Customers. A questionnaire has versions,
-- each one whole document: the firm's list of risk profiles from the least risk to the most, and its questions with their
-- answers. The rows of a version are never updated or deleted, so an assessment, which names them, reads the same for
-- good (R6, R25). An assessment is created whole and never changed; a wrong one is withdrawn (R26).
-- Held by the domain, since the rows are in other tables: a tolerance answer has a score and a capacity answer has none;
-- a ceiling and the four profiles of an assessment are profiles of its own version; an assessment answers every question
-- of its version once, with an answer of that question. Every FK is RESTRICT.
-- Forward only, no back-fill: a Tenant without a row has the starting questionnaire, which is a constant in the code until
-- something needs the row (R7), and a Customer without a row has no assessment.

CREATE TABLE [RiskQuestionnaireVersions] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [Number] int NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_RiskQuestionnaireVersions] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_RiskQuestionnaireVersions_TenantId_Number] UNIQUE ([TenantId], [Number]),
    CONSTRAINT [UQ_RiskQuestionnaireVersions_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_RiskQuestionnaireVersions_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [CK_RiskQuestionnaireVersions_Number] CHECK ([Number] >= 1)
);

-- R9: ScoreFrom is the lowest sum that gives the profile, or null when no sum gives it.
CREATE TABLE [RiskQuestionnaireProfiles] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [VersionId] int NOT NULL,
    [Position] int NOT NULL,
    [Name] nvarchar(50) NOT NULL,
    [Description] nvarchar(500) NULL,
    [ScoreFrom] int NULL,
    CONSTRAINT [PK_RiskQuestionnaireProfiles] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_RiskQuestionnaireProfiles_VersionId_Position] UNIQUE ([VersionId], [Position]),
    CONSTRAINT [UQ_RiskQuestionnaireProfiles_VersionId_Name] UNIQUE ([VersionId], [Name]),
    CONSTRAINT [UQ_RiskQuestionnaireProfiles_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_RiskQuestionnaireProfiles_RiskQuestionnaireVersions_TenantId_VersionId]
        FOREIGN KEY ([TenantId], [VersionId]) REFERENCES [RiskQuestionnaireVersions] ([TenantId], [Id]),
    CONSTRAINT [CK_RiskQuestionnaireProfiles_Position] CHECK ([Position] BETWEEN 0 AND 9),
    CONSTRAINT [CK_RiskQuestionnaireProfiles_ScoreFrom] CHECK ([ScoreFrom] BETWEEN 0 AND 4000)
);

CREATE TABLE [RiskQuestionnaireQuestions] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [VersionId] int NOT NULL,
    [Number] int NOT NULL,
    [Kind] int NOT NULL,
    [Text] nvarchar(300) NOT NULL,
    CONSTRAINT [PK_RiskQuestionnaireQuestions] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_RiskQuestionnaireQuestions_VersionId_Number] UNIQUE ([VersionId], [Number]),
    CONSTRAINT [UQ_RiskQuestionnaireQuestions_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_RiskQuestionnaireQuestions_RiskQuestionnaireVersions_TenantId_VersionId]
        FOREIGN KEY ([TenantId], [VersionId]) REFERENCES [RiskQuestionnaireVersions] ([TenantId], [Id]),
    CONSTRAINT [CK_RiskQuestionnaireQuestions_Number] CHECK ([Number] BETWEEN 1 AND 40),
    -- R10: 0 Tolerance, 1 Capacity.
    CONSTRAINT [CK_RiskQuestionnaireQuestions_Kind] CHECK ([Kind] BETWEEN 0 AND 1)
);

-- R10: a score, a ceiling, or neither for a capacity answer that caps nothing.
CREATE TABLE [RiskQuestionnaireAnswers] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [QuestionId] int NOT NULL,
    [Number] int NOT NULL,
    [Text] nvarchar(200) NOT NULL,
    [Score] int NULL,
    [CeilingProfileId] int NULL,
    CONSTRAINT [PK_RiskQuestionnaireAnswers] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_RiskQuestionnaireAnswers_QuestionId_Number] UNIQUE ([QuestionId], [Number]),
    CONSTRAINT [UQ_RiskQuestionnaireAnswers_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_RiskQuestionnaireAnswers_RiskQuestionnaireQuestions_TenantId_QuestionId]
        FOREIGN KEY ([TenantId], [QuestionId]) REFERENCES [RiskQuestionnaireQuestions] ([TenantId], [Id]),
    CONSTRAINT [FK_RiskQuestionnaireAnswers_RiskQuestionnaireProfiles_TenantId_CeilingProfileId]
        FOREIGN KEY ([TenantId], [CeilingProfileId]) REFERENCES [RiskQuestionnaireProfiles] ([TenantId], [Id]),
    CONSTRAINT [CK_RiskQuestionnaireAnswers_Number] CHECK ([Number] BETWEEN 1 AND 6),
    CONSTRAINT [CK_RiskQuestionnaireAnswers_Score] CHECK ([Score] BETWEEN 0 AND 100),
    CONSTRAINT [CK_RiskQuestionnaireAnswers_ScoreOrCeiling] CHECK ([Score] IS NULL OR [CeilingProfileId] IS NULL)
);

CREATE INDEX [IX_RiskQuestionnaireAnswers_CeilingProfileId] ON [RiskQuestionnaireAnswers] ([CeilingProfileId]);

CREATE TABLE [RiskProfileAssessments] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [CustomerId] int NOT NULL,
    [VersionId] int NOT NULL,
    [StatedOn] date NOT NULL,
    [Score] int NOT NULL,
    [ScoreProfileId] int NOT NULL,
    [CeilingProfileId] int NULL,
    [WorkedOutProfileId] int NOT NULL,
    [ProfileId] int NOT NULL,
    [Reason] nvarchar(1000) NULL,
    [Note] nvarchar(1000) NULL,
    [RecordedByUserId] int NOT NULL,
    [RecordedAt] datetimeoffset NOT NULL,
    [WithdrawnByUserId] int NULL,
    [WithdrawnAt] datetimeoffset NULL,
    [WithdrawalNote] nvarchar(1000) NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_RiskProfileAssessments] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_RiskProfileAssessments_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_RiskProfileAssessments_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_RiskProfileAssessments_Users_TenantId_CustomerId]
        FOREIGN KEY ([TenantId], [CustomerId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_RiskProfileAssessments_Users_TenantId_RecordedByUserId]
        FOREIGN KEY ([TenantId], [RecordedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_RiskProfileAssessments_Users_TenantId_WithdrawnByUserId]
        FOREIGN KEY ([TenantId], [WithdrawnByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_RiskProfileAssessments_RiskQuestionnaireVersions_TenantId_VersionId]
        FOREIGN KEY ([TenantId], [VersionId]) REFERENCES [RiskQuestionnaireVersions] ([TenantId], [Id]),
    CONSTRAINT [FK_RiskProfileAssessments_RiskQuestionnaireProfiles_TenantId_ScoreProfileId]
        FOREIGN KEY ([TenantId], [ScoreProfileId]) REFERENCES [RiskQuestionnaireProfiles] ([TenantId], [Id]),
    CONSTRAINT [FK_RiskProfileAssessments_RiskQuestionnaireProfiles_TenantId_CeilingProfileId]
        FOREIGN KEY ([TenantId], [CeilingProfileId]) REFERENCES [RiskQuestionnaireProfiles] ([TenantId], [Id]),
    CONSTRAINT [FK_RiskProfileAssessments_RiskQuestionnaireProfiles_TenantId_WorkedOutProfileId]
        FOREIGN KEY ([TenantId], [WorkedOutProfileId]) REFERENCES [RiskQuestionnaireProfiles] ([TenantId], [Id]),
    CONSTRAINT [FK_RiskProfileAssessments_RiskQuestionnaireProfiles_TenantId_ProfileId]
        FOREIGN KEY ([TenantId], [ProfileId]) REFERENCES [RiskQuestionnaireProfiles] ([TenantId], [Id]),
    CONSTRAINT [CK_RiskProfileAssessments_Score] CHECK ([Score] >= 0),
    -- R23: a reason exactly when the profile set is not the worked-out one.
    CONSTRAINT [CK_RiskProfileAssessments_Reason] CHECK (
        ([ProfileId] = [WorkedOutProfileId] AND [Reason] IS NULL)
        OR ([ProfileId] <> [WorkedOutProfileId] AND [Reason] IS NOT NULL)),
    -- R26: who, when and why, or none of them.
    CONSTRAINT [CK_RiskProfileAssessments_Withdrawal] CHECK (
        ([WithdrawnByUserId] IS NULL AND [WithdrawnAt] IS NULL AND [WithdrawalNote] IS NULL)
        OR ([WithdrawnByUserId] IS NOT NULL AND [WithdrawnAt] IS NOT NULL AND [WithdrawalNote] IS NOT NULL))
);

CREATE INDEX [IX_RiskProfileAssessments_CustomerId_StatedOn] ON [RiskProfileAssessments] ([CustomerId], [StatedOn]);
CREATE INDEX [IX_RiskProfileAssessments_VersionId] ON [RiskProfileAssessments] ([VersionId]);
CREATE INDEX [IX_RiskProfileAssessments_ScoreProfileId] ON [RiskProfileAssessments] ([ScoreProfileId]);
CREATE INDEX [IX_RiskProfileAssessments_CeilingProfileId] ON [RiskProfileAssessments] ([CeilingProfileId]);
CREATE INDEX [IX_RiskProfileAssessments_WorkedOutProfileId] ON [RiskProfileAssessments] ([WorkedOutProfileId]);
CREATE INDEX [IX_RiskProfileAssessments_ProfileId] ON [RiskProfileAssessments] ([ProfileId]);
CREATE INDEX [IX_RiskProfileAssessments_RecordedByUserId] ON [RiskProfileAssessments] ([RecordedByUserId]);
CREATE INDEX [IX_RiskProfileAssessments_WithdrawnByUserId] ON [RiskProfileAssessments] ([WithdrawnByUserId]);

-- R25: the answer chosen to each question.
CREATE TABLE [RiskProfileAssessmentAnswers] (
    [AssessmentId] int NOT NULL,
    [QuestionId] int NOT NULL,
    [AnswerId] int NOT NULL,
    [TenantId] int NOT NULL,
    CONSTRAINT [PK_RiskProfileAssessmentAnswers] PRIMARY KEY ([AssessmentId], [QuestionId]),
    CONSTRAINT [FK_RiskProfileAssessmentAnswers_RiskProfileAssessments_TenantId_AssessmentId]
        FOREIGN KEY ([TenantId], [AssessmentId]) REFERENCES [RiskProfileAssessments] ([TenantId], [Id]),
    CONSTRAINT [FK_RiskProfileAssessmentAnswers_RiskQuestionnaireQuestions_TenantId_QuestionId]
        FOREIGN KEY ([TenantId], [QuestionId]) REFERENCES [RiskQuestionnaireQuestions] ([TenantId], [Id]),
    CONSTRAINT [FK_RiskProfileAssessmentAnswers_RiskQuestionnaireAnswers_TenantId_AnswerId]
        FOREIGN KEY ([TenantId], [AnswerId]) REFERENCES [RiskQuestionnaireAnswers] ([TenantId], [Id])
);

CREATE INDEX [IX_RiskProfileAssessmentAnswers_QuestionId] ON [RiskProfileAssessmentAnswers] ([QuestionId]);
CREATE INDEX [IX_RiskProfileAssessmentAnswers_AnswerId] ON [RiskProfileAssessmentAnswers] ([AnswerId]);
