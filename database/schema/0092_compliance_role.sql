-- Compliance role §6 (docs/features/compliance-role.md): the sixth role ComplianceOfficer (Role = 5), a person of one
-- Tenant with no Adviser, and the setting ComplianceReserved of a Tenant, false for every Tenant that exists.
-- The applicator runs a script without a surrounding transaction, so the drop and the re-add share one here.

SET XACT_ABORT ON;
BEGIN TRANSACTION;

ALTER TABLE [Users] DROP CONSTRAINT [CK_Users_RoleShape];

ALTER TABLE [Users] ADD CONSTRAINT [CK_Users_RoleShape] CHECK (
    ([Role] IN (0, 4) AND [TenantId] IS NULL AND [AdviserId] IS NULL)
    OR ([Role] IN (1, 2, 5) AND [TenantId] IS NOT NULL AND [AdviserId] IS NULL)
    OR ([Role] = 3 AND [TenantId] IS NOT NULL AND [AdviserId] IS NOT NULL));

ALTER TABLE [Tenants] ADD [ComplianceReserved] bit NOT NULL
    CONSTRAINT [DF_Tenants_ComplianceReserved] DEFAULT (0);

COMMIT TRANSACTION;
