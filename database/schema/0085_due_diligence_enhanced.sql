-- Enhanced due diligence (docs/features/due-diligence-enhanced.md §6).
-- A submission may hold an enhanced part (circumstances, a reason, what the firm examines) and a source of wealth; it
-- is then prepared, and approved, at the level Enhanced. A decision keeps the indicators the platform showed. A
-- verification may verify the address and the sources of wealth and of funds, and keeps what it verified. A document
-- may be one of seven supporting types. Each risk rating of a Tenant says whether it needs the enhanced level. A set of
-- names is stored as one bit column per name. No new table and no back-fill of a record (R32): every submission that
-- exists has no enhanced part, and every decision that exists keeps no indicator (R29).

ALTER TABLE [DueDiligenceSubmissions] ADD
    [SourceOfWealth] nvarchar(1000) NULL,
    [EnhancedReason] nvarchar(1000) NULL,
    [CircumstanceHighRiskCountry] bit NOT NULL CONSTRAINT [DF_DueDiligenceSubmissions_CircumstanceHighRiskCountry] DEFAULT (0),
    [CircumstancePoliticallyExposedPerson] bit NOT NULL CONSTRAINT [DF_DueDiligenceSubmissions_CircumstancePoliticallyExposedPerson] DEFAULT (0),
    [CircumstanceUnusualTransactions] bit NOT NULL CONSTRAINT [DF_DueDiligenceSubmissions_CircumstanceUnusualTransactions] DEFAULT (0),
    [CircumstanceAssessedRisk] bit NOT NULL CONSTRAINT [DF_DueDiligenceSubmissions_CircumstanceAssessedRisk] DEFAULT (0),
    [ExaminesSourceOfWealth] bit NOT NULL CONSTRAINT [DF_DueDiligenceSubmissions_ExaminesSourceOfWealth] DEFAULT (0),
    [ExaminesSourceOfFunds] bit NOT NULL CONSTRAINT [DF_DueDiligenceSubmissions_ExaminesSourceOfFunds] DEFAULT (0),
    [ShownAddressOverseas] bit NULL,
    [ShownTaxResidencyOverseas] bit NULL,
    [ShownHighRiskRating] bit NULL;

ALTER TABLE [DueDiligenceVerifications] ADD
    [VerifiesAddress] bit NOT NULL CONSTRAINT [DF_DueDiligenceVerifications_VerifiesAddress] DEFAULT (0),
    [VerifiesSourceOfWealth] bit NOT NULL CONSTRAINT [DF_DueDiligenceVerifications_VerifiesSourceOfWealth] DEFAULT (0),
    [VerifiesSourceOfFunds] bit NOT NULL CONSTRAINT [DF_DueDiligenceVerifications_VerifiesSourceOfFunds] DEFAULT (0),
    [AddressLine1] nvarchar(100) NULL,
    [AddressLine2] nvarchar(100) NULL,
    [AddressLine3] nvarchar(100) NULL,
    [AddressLine4] nvarchar(100) NULL,
    [AddressCountry] char(2) NULL,
    [SourceOfWealth] nvarchar(1000) NULL,
    [SourceOfFunds] nvarchar(1000) NULL;

-- R33: a flag on each rating; the script gives every rating that exists the value of its band.
ALTER TABLE [TenantRiskRatings] ADD
    [RequiresEnhanced] bit NOT NULL CONSTRAINT [DF_TenantRiskRatings_RequiresEnhanced] DEFAULT (0);

EXEC(N'
UPDATE [TenantRiskRatings] SET [RequiresEnhanced] = 1 WHERE [Band] = 2;

ALTER TABLE [DueDiligenceSubmissions] DROP CONSTRAINT [CK_DueDiligenceSubmissions_Level];

ALTER TABLE [DueDiligenceSubmissions] ADD
    -- R6 to R9: a reason with at least one circumstance and at least one examined source, or none of them.
    CONSTRAINT [CK_DueDiligenceSubmissions_Enhanced] CHECK (
        ([EnhancedReason] IS NOT NULL
            AND ([CircumstanceHighRiskCountry] = 1 OR [CircumstancePoliticallyExposedPerson] = 1
                 OR [CircumstanceUnusualTransactions] = 1 OR [CircumstanceAssessedRisk] = 1)
            AND ([ExaminesSourceOfWealth] = 1 OR [ExaminesSourceOfFunds] = 1))
        OR ([EnhancedReason] IS NULL
            AND [CircumstanceHighRiskCountry] = 0 AND [CircumstancePoliticallyExposedPerson] = 0
            AND [CircumstanceUnusualTransactions] = 0 AND [CircumstanceAssessedRisk] = 0
            AND [ExaminesSourceOfWealth] = 0 AND [ExaminesSourceOfFunds] = 0)),
    -- R4, R5: Standard or Enhanced; an approval is Enhanced exactly when the submission has an enhanced part.
    CONSTRAINT [CK_DueDiligenceSubmissions_Level] CHECK (
        [Level] IS NULL
        OR ([Level] = 0 AND [EnhancedReason] IS NULL)
        OR ([Level] = 1 AND [EnhancedReason] IS NOT NULL)),
    -- R29: the indicators a decision kept, all three or none, and only on a decision.
    CONSTRAINT [CK_DueDiligenceSubmissions_Shown] CHECK (
        ([ShownAddressOverseas] IS NULL AND [ShownTaxResidencyOverseas] IS NULL AND [ShownHighRiskRating] IS NULL)
        OR ([Status] IN (2, 3) AND [ShownAddressOverseas] IS NOT NULL AND [ShownTaxResidencyOverseas] IS NOT NULL
            AND [ShownHighRiskRating] IS NOT NULL));

ALTER TABLE [DueDiligenceVerifications] DROP CONSTRAINT [CK_DueDiligenceVerifications_Verifies];

ALTER TABLE [DueDiligenceVerifications] ADD
    -- R23: at least one of the five.
    CONSTRAINT [CK_DueDiligenceVerifications_Verifies] CHECK (
        [VerifiesName] = 1 OR [VerifiesDateOfBirth] = 1 OR [VerifiesAddress] = 1
        OR [VerifiesSourceOfWealth] = 1 OR [VerifiesSourceOfFunds] = 1),
    -- R23: the first line and the country of the address exactly when it verifies the address.
    CONSTRAINT [CK_DueDiligenceVerifications_Address] CHECK (
        ([VerifiesAddress] = 1 AND [AddressLine1] IS NOT NULL AND [AddressCountry] IS NOT NULL)
        OR ([VerifiesAddress] = 0 AND [AddressLine1] IS NULL AND [AddressLine2] IS NULL AND [AddressLine3] IS NULL
            AND [AddressLine4] IS NULL AND [AddressCountry] IS NULL)),
    CONSTRAINT [CK_DueDiligenceVerifications_AddressLines] CHECK (
        ([AddressLine2] IS NULL OR [AddressLine1] IS NOT NULL)
        AND ([AddressLine3] IS NULL OR [AddressLine2] IS NOT NULL)
        AND ([AddressLine4] IS NULL OR [AddressLine3] IS NOT NULL)),
    -- R23: each source text exactly when it verifies that source.
    CONSTRAINT [CK_DueDiligenceVerifications_SourceOfWealth] CHECK (
        ([VerifiesSourceOfWealth] = 1 AND [SourceOfWealth] IS NOT NULL)
        OR ([VerifiesSourceOfWealth] = 0 AND [SourceOfWealth] IS NULL)),
    CONSTRAINT [CK_DueDiligenceVerifications_SourceOfFunds] CHECK (
        ([VerifiesSourceOfFunds] = 1 AND [SourceOfFunds] IS NOT NULL)
        OR ([VerifiesSourceOfFunds] = 0 AND [SourceOfFunds] IS NULL)),
    -- R24: a note when it verifies a source.
    CONSTRAINT [CK_DueDiligenceVerifications_SourceNote] CHECK (
        ([VerifiesSourceOfWealth] = 0 AND [VerifiesSourceOfFunds] = 0) OR [Note] IS NOT NULL);

ALTER TABLE [DueDiligenceDocuments] DROP CONSTRAINT [CK_DueDiligenceDocuments_Type];

ALTER TABLE [DueDiligenceDocuments] ADD
    -- R20: the eleven identity types and the seven supporting types.
    CONSTRAINT [CK_DueDiligenceDocuments_Type] CHECK ([Type] BETWEEN 0 AND 17),
    -- R21: a supporting document takes no number, and has a description unless it is removed.
    CONSTRAINT [CK_DueDiligenceDocuments_Supporting] CHECK (
        [Type] < 11
        OR ([Number] IS NULL AND ([Description] IS NOT NULL OR [RemovedAt] IS NOT NULL)));
');
