-- docs/features/customer-statement.md R1, §6: the Customer Statement in the catalog. Scope Customer, manual and
-- scheduled. Granted to nobody.
IF NOT EXISTS (SELECT 1 FROM [Reports] WHERE [Code] = N'customer-statement')
    INSERT INTO [Reports] ([PublicId], [Code], [Name], [Function], [Scope], [AllowedTriggers], [IsActive]) VALUES
        ('9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77', N'customer-statement', N'Customer Statement',
         N'What the firm held for one customer on the platform at the end of a period and everything that happened in it: the value at the start and the end, the holdings and the cash, every entry with its source, the income, the tax and the fees.', N'Customer', N'["manual","scheduled"]', 1);
