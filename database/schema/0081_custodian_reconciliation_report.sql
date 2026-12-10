-- docs/features/custodian-reconciliation-report.md R1, §6: the Custodian Reconciliation Report in the catalog. Scope
-- Tenant, manual and scheduled. Granted to nobody.
IF NOT EXISTS (SELECT 1 FROM [Reports] WHERE [Code] = N'custodian-reconciliation')
    INSERT INTO [Reports] ([PublicId], [Code], [Name], [Function], [Scope], [AllowedTriggers], [IsActive]) VALUES
        ('8b2e6d47-4f9a-4c13-a8e5-7d0c2f6a1ebb', N'custodian-reconciliation', N'Custodian Reconciliation Report',
         N'One stored custodian reconciliation of a safekeeping account: the custodian''s position and the platform''s quantity in each instrument, and what explains each difference.', N'Tenant', N'["manual","scheduled"]', 1);
