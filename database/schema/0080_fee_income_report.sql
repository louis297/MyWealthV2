-- docs/features/fee-income-report.md R22, §6: the Fee Income Report in the catalog. Scope Tenant, manual and
-- scheduled. Granted to nobody.
IF NOT EXISTS (SELECT 1 FROM [Reports] WHERE [Code] = N'fee-income')
    INSERT INTO [Reports] ([PublicId], [Code], [Name], [Function], [Scope], [AllowedTriggers], [IsActive]) VALUES
        ('5d8a2f60-3c1e-4a97-b2d4-9e6f1c7a3baa', N'fee-income', N'Fee Income Report',
         N'The fees of the firm over a period: the advisory fee accrued, billed, collected, waived and unpaid, and the brokerage charged, per currency, per adviser and per customer.', N'Tenant', N'["manual","scheduled"]', 1);
