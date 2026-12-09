-- Trade confirmation (docs/features/trade-confirmation.md §6).
-- An execution made for an event stores an event key, which names the document within its report (R7). It has one if
-- and only if its trigger kind is Event (R8). Among the executions of a Tenant and a report that are not Failed, an
-- event key is unique, so an event delivered twice makes one document. The second index serves the read from a fill to
-- its documents (R25). The catalog row of the Trade Confirmation (R1), granted to nobody.
-- Forward only: no stored execution has an event key. The applicator runs this script without a surrounding
-- transaction.

ALTER TABLE [ReportExecutions] ADD [EventKey] nvarchar(100) NULL;

EXEC(N'ALTER TABLE [ReportExecutions] ADD CONSTRAINT [CK_ReportExecutions_EventKey] CHECK (
    ([TriggerKind] = N''Event'' AND [EventKey] IS NOT NULL)
    OR ([TriggerKind] <> N''Event'' AND [EventKey] IS NULL));

CREATE UNIQUE INDEX [UX_ReportExecutions_TenantId_ReportId_EventKey]
    ON [ReportExecutions] ([TenantId], [ReportId], [EventKey])
    WHERE [EventKey] IS NOT NULL AND [Status] <> N''Failed'';

CREATE INDEX [IX_ReportExecutions_TenantId_EventKey]
    ON [ReportExecutions] ([TenantId], [EventKey])
    WHERE [EventKey] IS NOT NULL;');

IF NOT EXISTS (SELECT 1 FROM [Reports] WHERE [Code] = N'customer-trade-confirmation')
    INSERT INTO [Reports] ([PublicId], [Code], [Name], [Function], [Scope], [AllowedTriggers], [IsActive]) VALUES
        ('6e1b4c83-7a2f-4d96-a5c8-0b3e9f7d1a88', N'customer-trade-confirmation', N'Trade Confirmation',
         N'A confirmation of each trade the firm makes for a Customer on an account held on the platform, and a notice when the broker cancels a trade.', N'Customer', N'["event"]', 1);
