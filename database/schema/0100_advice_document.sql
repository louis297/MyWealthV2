-- The advice document (docs/features/advice-document.md §6).
-- The catalog row of the Advice Document (R1): made by an event only, granted to nobody. A SystemAdmin grants it to a Tenant.
-- Forward only: no document is made for the advice given before this script (R12).

IF NOT EXISTS (SELECT 1 FROM [Reports] WHERE [Code] = N'customer-advice-document')
    INSERT INTO [Reports] ([PublicId], [Code], [Name], [Function], [Scope], [AllowedTriggers], [IsActive]) VALUES
        ('b84d2f17-5c3a-4e69-9a0d-7f1c6e2b3d45', N'customer-advice-document', N'Advice Document',
         N'The advice a firm gave a Customer, as a document: what it covers, each recommendation with its reasons and risks, what it rests on, what it costs and the firm''s disclosure.', N'Customer', N'["event"]', 1);
