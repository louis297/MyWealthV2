-- docs/features/performance-report.md R6, §6: the performance report in the catalog. Scope Customer, manual only. Granted to nobody.
IF NOT EXISTS (SELECT 1 FROM [Reports] WHERE [Code] = N'customer-performance')
    INSERT INTO [Reports] ([PublicId], [Code], [Name], [Function], [Scope], [AllowedTriggers], [IsActive]) VALUES
        ('2c8f5a36-9e1d-4b74-8a63-1f5d9c2e7b66', N'customer-performance', N'Performance Report',
         N'The returns of one customer over a period of days: the time-weighted and the money-weighted return of the accounts held on the platform, together and one by one, after and before the advisory fee, with charts.', N'Customer', N'["manual"]', 1);
