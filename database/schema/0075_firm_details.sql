-- Firm details (docs/features/customer-statement.md R29, §6).
-- Four optional texts on a Tenant: the lines a document for a Customer prints about the firm. A Tenant created before
-- this script has none of them. The applicator runs this script without a surrounding transaction and in one batch, so
-- every step only does what is missing.

IF COL_LENGTH(N'Tenants', N'FirmName') IS NULL
    ALTER TABLE [Tenants] ADD [FirmName] nvarchar(200) NULL;

IF COL_LENGTH(N'Tenants', N'FirmAddress') IS NULL
    ALTER TABLE [Tenants] ADD [FirmAddress] nvarchar(400) NULL;

IF COL_LENGTH(N'Tenants', N'FirmContact') IS NULL
    ALTER TABLE [Tenants] ADD [FirmContact] nvarchar(200) NULL;

IF COL_LENGTH(N'Tenants', N'FirmNote') IS NULL
    ALTER TABLE [Tenants] ADD [FirmNote] nvarchar(200) NULL;
