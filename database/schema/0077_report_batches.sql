-- Report batches (docs/features/report-batches.md §6).
-- A report batch is one instruction that makes one Customer-scoped report for every Customer it applies to (R3); it
-- has one item per Customer, which names the execution made for that Customer (R8). An automatic report is the choice,
-- per Customer and report, whether a batch makes that report for that Customer; no row means the default, off (R31).
-- A schedule may be for every Customer (R18), and a Failed execution stores the kind of its failure (R15).
-- Forward only: every stored schedule is for one Customer, no stored execution has a failure kind, no Customer has a
-- choice. The applicator runs this script without a surrounding transaction.

CREATE TABLE [ReportBatches] (
    [Id] int NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [TenantId] int NOT NULL,
    [ReportId] int NOT NULL,
    [ScheduleId] int NULL,
    [TriggerKind] nvarchar(20) NOT NULL,
    [ParametersJson] nvarchar(max) NOT NULL,
    [TriggeredByUserId] int NULL,
    [StartedAt] datetimeoffset NULL,
    [StartFailedAt] datetimeoffset NULL,
    [StartError] nvarchar(2000) NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_ReportBatches] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_ReportBatches_PublicId] UNIQUE ([PublicId]),
    CONSTRAINT [UQ_ReportBatches_TenantId_Id] UNIQUE ([TenantId], [Id]),
    CONSTRAINT [FK_ReportBatches_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_ReportBatches_Reports_ReportId] FOREIGN KEY ([ReportId]) REFERENCES [Reports] ([Id]),
    CONSTRAINT [FK_ReportBatches_ReportSchedules_TenantId_ScheduleId]
        FOREIGN KEY ([TenantId], [ScheduleId]) REFERENCES [ReportSchedules] ([TenantId], [Id]),
    CONSTRAINT [FK_ReportBatches_Users_TenantId_TriggeredByUserId]
        FOREIGN KEY ([TenantId], [TriggeredByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [CK_ReportBatches_TriggerKind] CHECK ([TriggerKind] IN (N'Manual', N'Scheduled')),
    -- R3: a schedule if and only if Scheduled, a person if and only if Manual.
    CONSTRAINT [CK_ReportBatches_Trigger] CHECK (
        ([TriggerKind] = N'Scheduled' AND [ScheduleId] IS NOT NULL AND [TriggeredByUserId] IS NULL)
        OR ([TriggerKind] = N'Manual' AND [ScheduleId] IS NULL AND [TriggeredByUserId] IS NOT NULL)),
    -- R12: the failure of a start, with its message, only while the batch has not started.
    CONSTRAINT [CK_ReportBatches_StartFailure] CHECK (
        ([StartFailedAt] IS NULL AND [StartError] IS NULL)
        OR ([StartFailedAt] IS NOT NULL AND [StartError] IS NOT NULL AND [StartedAt] IS NULL))
);

CREATE INDEX [IX_ReportBatches_TenantId_Created] ON [ReportBatches] ([TenantId], [Created]);

-- The items of a batch name executions by the tenant composite key.
ALTER TABLE [ReportExecutions] ADD CONSTRAINT [UQ_ReportExecutions_TenantId_Id] UNIQUE ([TenantId], [Id]);

CREATE TABLE [ReportBatchItems] (
    [Id] bigint NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [BatchId] int NOT NULL,
    [CustomerId] int NOT NULL,
    [ExecutionId] int NOT NULL,
    CONSTRAINT [PK_ReportBatchItems] PRIMARY KEY ([Id]),
    -- R9: one item per Customer of a batch; R13: an execution is named by at most one item.
    CONSTRAINT [UQ_ReportBatchItems_BatchId_CustomerId] UNIQUE ([BatchId], [CustomerId]),
    CONSTRAINT [UQ_ReportBatchItems_ExecutionId] UNIQUE ([ExecutionId]),
    CONSTRAINT [FK_ReportBatchItems_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_ReportBatchItems_ReportBatches_TenantId_BatchId]
        FOREIGN KEY ([TenantId], [BatchId]) REFERENCES [ReportBatches] ([TenantId], [Id]),
    CONSTRAINT [FK_ReportBatchItems_Users_TenantId_CustomerId]
        FOREIGN KEY ([TenantId], [CustomerId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_ReportBatchItems_ReportExecutions_TenantId_ExecutionId]
        FOREIGN KEY ([TenantId], [ExecutionId]) REFERENCES [ReportExecutions] ([TenantId], [Id])
);

CREATE TABLE [CustomerAutomaticReports] (
    [Id] int NOT NULL IDENTITY,
    [TenantId] int NOT NULL,
    [CustomerId] int NOT NULL,
    [ReportId] int NOT NULL,
    [Enabled] bit NOT NULL,
    [Created] datetimeoffset NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [LastModified] datetimeoffset NULL,
    [LastModifiedBy] nvarchar(450) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_CustomerAutomaticReports] PRIMARY KEY ([Id]),
    -- R31: at most one choice per Customer and report.
    CONSTRAINT [UQ_CustomerAutomaticReports_TenantId_CustomerId_ReportId] UNIQUE ([TenantId], [CustomerId], [ReportId]),
    CONSTRAINT [FK_CustomerAutomaticReports_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_CustomerAutomaticReports_Users_TenantId_CustomerId]
        FOREIGN KEY ([TenantId], [CustomerId]) REFERENCES [Users] ([TenantId], [Id]),
    CONSTRAINT [FK_CustomerAutomaticReports_Reports_ReportId] FOREIGN KEY ([ReportId]) REFERENCES [Reports] ([Id])
);

-- R18: a schedule for one Customer or for every Customer, set once. The schedules that exist are for one Customer.
ALTER TABLE [ReportSchedules] ADD [EveryCustomer] bit NOT NULL CONSTRAINT [DF_ReportSchedules_EveryCustomer] DEFAULT (0);

-- R15: the kind of the failure of a Failed execution. The executions that exist have none.
ALTER TABLE [ReportExecutions] ADD [FailureKind] nvarchar(20) NULL;

-- The script is one batch, so the statements that name the new column run through EXEC.
EXEC(N'
ALTER TABLE [ReportExecutions] ADD CONSTRAINT [CK_ReportExecutions_FailureKind]
    CHECK ([FailureKind] IN (N''Refused'', N''Faulted''));
ALTER TABLE [ReportExecutions] ADD CONSTRAINT [CK_ReportExecutions_FailureKindStatus]
    CHECK ([FailureKind] IS NULL OR [Status] = N''Failed'');
');
