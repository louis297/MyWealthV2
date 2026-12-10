-- docs/features/funds-under-management-report.md R22, §6: the Funds Under Management Report in the catalog. Scope
-- Tenant, manual and scheduled. Granted to nobody.
IF NOT EXISTS (SELECT 1 FROM [Reports] WHERE [Code] = N'funds-under-management')
    INSERT INTO [Reports] ([PublicId], [Code], [Name], [Function], [Scope], [AllowedTriggers], [IsActive]) VALUES
        ('1f4c7a92-8d3e-4b65-9c07-6a2e5d8b3c99', N'funds-under-management', N'Funds Under Management Report',
         N'How the funds under management of the firm moved over a period: the value at the start and the end, what customers paid in and took out, the advisory fees and the investment result, per currency and per adviser, with the largest payments and a chart.', N'Tenant', N'["manual","scheduled"]', 1);
