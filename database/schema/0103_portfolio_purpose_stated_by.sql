-- Who stated what a portfolio is for (docs/features/portfolio-purpose.md R20, §6).
-- The person of the last write of the purpose, with the name as it was then. A SystemAdmin has no Tenant, so for one the name
-- is kept and the id is empty. No back-fill: LastModifiedBy holds the last person who wrote the portfolio for any reason, so it
-- does not say who stated the purpose. Forward only.

ALTER TABLE [Portfolios] ADD
    [PurposeStatedByUserId] int NULL,
    [PurposeStatedByName] nvarchar(200) NULL,
    CONSTRAINT [FK_Portfolios_Users_TenantId_PurposeStatedByUserId]
        FOREIGN KEY ([TenantId], [PurposeStatedByUserId]) REFERENCES [Users] ([TenantId], [Id]),
    -- A person has a name, and stated the purpose at a time.
    CONSTRAINT [CK_Portfolios_PurposeStatedBy] CHECK (
        ([PurposeStatedByUserId] IS NULL OR [PurposeStatedByName] IS NOT NULL)
        AND ([PurposeStatedByName] IS NULL OR [PurposeStatedAt] IS NOT NULL));

CREATE INDEX [IX_Portfolios_PurposeStatedByUserId] ON [Portfolios] ([PurposeStatedByUserId]);
