---
title: Database design
status: draft
language: en
created: 2026-09-11
updated: 2027-01-02
related:
  - README.md
  - glossary.md
  - function-plan.md
  - domain-model.md
  - adr/0014-openiddict-authorization-code-pkce.md
  - features/dividends.md
  - features/adjustment-review.md
  - features/period-close.md
  - features/outside-date-booking.md
  - features/compliance-role.md
  - features/due-diligence-reliance.md
  - features/managed-funds.md
  - features/fund-units.md
  - features/fund-dealing.md
  - features/fund-charges.md
  - features/fund-pricing-errors.md
  - features/fund-income.md
  - features/fund-tax.md
  - features/fund-tax-statements.md
  - features/fund-update.md
  - features/fund-limits.md
---

# Database design

This document owns **accepted tables, keys, indexes, constraints, and script order**. Scripts themselves live in `database/schema/`. Aggregates and invariants live in [domain-model.md](domain-model.md). Scope lives in [function-plan.md](function-plan.md). Field rules for Instruments live in [features/instruments.md](features/instruments.md). Field rules for Accounts live in [features/accounts.md](features/accounts.md). Field rules for Transactions live in [features/posting.md](features/posting.md). Boolean catalog flags are `IsActive` (renamed 2026-09-21, script `0011`).

**Product:** MyWealthV2.

Phase 1 scripts create the platform base. Phase 2 accepted and landed: `Instruments` (`0010`), `Accounts` (`0012`), posting (`0013_transactions.sql`, `79129eb`), holdings (`0014`, `0015`), the StockIn / StockOut type check (`0016`), and the Split / Bonus / Scrip type check (`0017`). Do **not** create a second Journal / CashLedger table. There is no custom `RefreshTokens` table; refresh lives in the OpenIddict token store. Demo rows are `TestSeed`, not the schema script.

Every tenant-scoped child row carries its own `TenantId`, and FKs between tenant rows are tenant composite keys `(TenantId, <column>)` → `(TenantId, Id)` ([fixes/tenant-composite-keys.md](fixes/tenant-composite-keys.md), scripts `0027_child_tenant_ids.sql` and `0028_tenant_composite_keys.sql`).

---

## 1. Platform

| Item | Choice |
| --- | --- |
| Engine | SQL Server (Aspire container `dbserver`) |
| Database | `MyWealthDbV2` |
| Access | EF Core 10 `UseSqlServer` |
| Schema truth | Versioned SQL under `database/schema/NNNN_description.sql` |
| Version ledger | `SchemaVersions(Id, ScriptName, AppliedAt)` |
| EF | Fluent mapping only. No EF migrations. Domain is not scaffolded from the database. |
| Naming | Pascal-case tables aligned with CLR. OpenIddict and Identity keep package names. |
| Context | `ApplicationDbContext` includes Identity **user** store + OpenIddict EF stores. Shared by `identity` and `webapi`. Do not use `IdentityRole`. |

Identity password seed goes through `UserManager`. OpenIddict clients may be inserted in SQL or in a startup seed.

---

## 2. Lifecycle

- Startup: schema applicator runs scripts not yet in `SchemaVersions`. The default path does **not** drop the database.
- Local reset: explicit drop → all scripts → seed (`UserManager` for passwords; OpenIddict clients in SQL or startup).
- CI: empty database applies the full script set; mapping and FK tests run against that database.

---

## 3. Conventions

| Topic | Convention |
| --- | --- |
| Primary key | `Id int` identity, clustered. Internal only. |
| Public id | `PublicId uniqueidentifier NOT NULL` unique on resources that appear in HTTP. Default `NEWSEQUENTIALID()` or an app-generated UUID. Not the PK. |
| Tables with PublicId | `Tenants`, `Users`, `Instruments`, `Accounts`, `Transactions` |
| Tables without PublicId | `Currencies` (natural key `Code`), `SchemaVersions`, `UserTokens` (caller holds the raw token; store stores the hash), Identity string keys, OpenIddict package keys |
| Tenancy | Business tables carry `TenantId`. Null only on `Users` for SystemAdmin. FK `Users.TenantId` → `Tenants`. Child tables of a tenant row carry `TenantId` too (`0027`). Every reference between two tenant rows is a tenant composite FK `(TenantId, XId)` → `(TenantId, Id)` (`0028`). See [fixes/tenant-composite-keys.md](fixes/tenant-composite-keys.md). |
| Instants | Every `datetimeoffset` column holds offset `+00:00` (UTC). The application converts before it writes; `0029` converted existing `Transactions.BookedAt` rows. Date-only columns (`AsOfDate`, `RateAsOfDate`) are `date`, UTC business dates. See [fixes/utc-instants.md](fixes/utc-instants.md). |
| Audit | `Created datetimeoffset`, `CreatedBy nvarchar(450)`, `LastModified datetimeoffset`, `LastModifiedBy nvarchar(450)` on `Tenants`, `Users`, `Instruments`, `Accounts`, `Transactions`, and `TransactionCashLegs`. `CreatedBy` stores the actor’s Identity id or a system name. |
| Concurrency | `RowVersion rowversion` on `Tenants`, `Users`, `Instruments`, `Accounts`, `Transactions`, and `TransactionCashLegs`. Transaction reverse does not require a client `rowVersion`. |
| Soft delete | Not used. |
| Status + IsActive | Rows that have a **status machine** store both: `Status` (source of truth) and `IsActive` (filter bit). `IsActive` is **derived**, never written by HTTP. Preferred SQL: persisted computed column from `Status`. Catalog rows (Tenant, Currency, Instrument) have `IsActive` only — no status machine. Never `IsEnabled`. |
| Money | No money columns in Phase 1. When the ledger exists: `decimal(18,4)` + `char(3)` FK to `Currencies`. |
| Strings | `nvarchar` + explicit max length. Email / Name / Code uniqueness is case-insensitive (`SQL_Latin1_General_CP1_CI_AS` or an equivalent CI collation). |
| Enums | `int` on `Users.Role`, `Users.Status`, `UserTokens.Purpose`, `Accounts.Type`, `Accounts.Status`, `Transactions.Type`. Also `Accounts.CustodyMode` (`0031`). |
| Delete | `RESTRICT` (no cascade) on Phase-1 business FKs. |

---

## 4. Phase 1 table list

```text
SchemaVersions
Currencies
AspNetUsers / AspNetUserClaims / AspNetUserLogins / AspNetUserTokens
  (Identity user store only — no AspNetRoles / AspNetUserRoles / AspNetRoleClaims)
OpenIddictApplications / OpenIddictAuthorizations / OpenIddictScopes / OpenIddictTokens
  (plus any extra table the chosen OpenIddict EF package maps, e.g. Sessions — follow the package)
Tenants
Users
UserTokens
Instruments                  -- Phase 2 instruments slice (`0010`)
```

Not in Phase 1:

- Custom `RefreshTokens`
- `AspNetRoles` and related role tables
- Ledger tables
- Empty placeholder Journal / CashLedger tables

---

## 5. Relationships

```mermaid
erDiagram
  Currencies ||--o{ Tenants : ReportingCurrency
  Tenants ||--o{ Users : TenantId
  Users ||--o{ Users : AdviserId
  AspNetUsers ||--o{ Users : IdentityUserId

  Currencies {
    char Code PK
    nvarchar Name
    tinyint DecimalPlaces
    bit IsActive
  }
  Tenants {
    int Id PK
    uniqueidentifier PublicId
    nvarchar Name
    nvarchar Code
    char ReportingCurrency FK
    bit IsActive
  }
  Users {
    int Id PK
    uniqueidentifier PublicId
    int TenantId FK "null SystemAdmin"
    nvarchar Name
    nvarchar Email
    int Role
    int Status
    bit IsActive
    int AdviserId FK "null except Customer"
    nvarchar IdentityUserId FK
  }
  UserTokens {
    int Id PK
    int Purpose
    int TenantId "null ok, no FK"
    nvarchar Email
    nvarchar IdentityUserId "null ok, no FK"
    nvarchar TokenHash
  }
```

`AspNetUsers.TenantId` is a projection column. It is **not** drawn as an FK.

---

## 6. Columns

### 6.1 SchemaVersions

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | int identity | no | PK |
| ScriptName | nvarchar(200) | no | Unique. File name of the applied script |
| AppliedAt | datetimeoffset | no | |

### 6.2 Currencies

Platform catalog. No audit, no `RowVersion`, no `PublicId`.

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Code | char(3) | no | PK, ISO 4217 upper case |
| Name | nvarchar(100) | no | |
| DecimalPlaces | tinyint | no | ISO minor units for display / validation (JPY = 0, NZD = 2). Not the Phase-2 money-column scale (`decimal(18,4)`) |
| IsActive | bit | no | Default 1. **Platform** flag. Not per tenant. Disable does not rewrite `Tenants.ReportingCurrency`. Renamed from `IsEnabled` in `0011`. |

Seed: NZD, AUD, USD, EUR, GBP, JPY.

No `NumericCode` column (not required by the catalog ADR).

### 6.3 Identity user store (`AspNetUsers` + siblings)

Use the ASP.NET Identity schema for a **user-only** store (`IdentityUserContext<ApplicationUser>` / equivalent). Do not create role tables.

`ApplicationUser` maps to `AspNetUsers` and adds **one** business column:

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| TenantId | int | yes | Projection. Null for SystemAdmin. **No FK** to `Tenants` |

Do **not** add on `AspNetUsers`:

- `DomainUserId` — reverse pointer. Lookup is `Users.IdentityUserId` (unique). A reverse FK would cycle with `Users.IdentityUserId → AspNetUsers`.
- `Role` — truth is `Users.Role`. Login already loads `Users` for `Status` and tenant.
- `DisplayName` — truth is `Users.Name`.
- `AdviserId` / `Status` — Domain only.

Identity’s own `Email` column stays (framework). Turn **off** `RequireUniqueEmail`. Uniqueness is on `Users`.

`AspNetUserTokens` is Identity’s authenticator / provider token table. It is **not** `UserTokens`.

### 6.4 OpenIddict stores

Library-owned. Register with `UseEntityFrameworkCore()` and keep package column names.

Default tables:

| Table | Holds |
| --- | --- |
| `OpenIddictApplications` | Clients. Phase 1 row: public client `adviser-portal` |
| `OpenIddictAuthorizations` | Grants |
| `OpenIddictScopes` | `openid`, `profile`, `offline_access`, `api` |
| `OpenIddictTokens` | Authorization codes, access tokens, **refresh tokens** |

Do not add business columns to these tables. Do not replace `OpenIddictTokens` with a custom refresh table.

Client seed: SQL insert or startup seed. Both are allowed.

### 6.5 Tenants

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | int identity | no | PK |
| PublicId | uniqueidentifier | no | Unique |
| Name | nvarchar(200) | no | Unique CI |
| Code | nvarchar(50) | no | Login code, unique CI, `[a-z0-9-]{2,50}` |
| ReportingCurrency | char(3) | no | Added by the currencies slice (`0009`). FK → `Currencies.Code`. No column default after apply |
| IsActive | bit | no | Default 1. Renamed from `IsEnabled` in `0011`. |
| AllowsExternalAccounts | bit | no | Named DEFAULT 1, kept (`0033`). [features/tenant-custody-modes.md](features/tenant-custody-modes.md) §6 |
| AllowsCustodialAccounts | bit | no | Named DEFAULT 1, kept (`0033`). `CK_Tenants_AllowedCustodyModes`: at least one of the two is 1 |
| BrokerConnection | nvarchar(50) | yes | The name of the Tenant's broker connection in configuration (`0051`, existing rows `'simulator'`). No FK: the name is checked against configuration when it is set. [features/orders.md](features/orders.md) §6.1 |
| ClosedThrough | date | yes | The close date ([features/period-close.md](features/period-close.md) R4, `0067`). No default; existing rows `NULL`. Changed only with a row of `CloseDateChanges` |
| FirmName, FirmAddress, FirmContact, FirmNote | nvarchar(200), nvarchar(400), nvarchar(200), nvarchar(200) | yes | Script `0075`, landed 2026-12-08: the firm details, the lines a document for a Customer prints about the firm ([features/customer-statement.md](features/customer-statement.md) R29, §6). No default; existing rows `NULL` |
| RowVersion | rowversion | no | |
| Created / CreatedBy / LastModified / LastModifiedBy | audit | | |

No rule ties `Accounts.CustodyMode` to the two allowed-mode columns, because narrowing the setting leaves existing accounts alone.

`Code` is treated as immutable after create by the Tenants slice (no update API). The column itself is ordinary.

identity-auth created `Tenants` **without** `ReportingCurrency`. Login only needs `Code` and the active flag. The currencies slice adds the catalog (`0008`) and then `Tenants.ReportingCurrency` (`0009`). `0011` renames `IsEnabled` → `IsActive` on `Currencies`, `Tenants`, and `Instruments`. Do not back-fill `0002` / `0005` / `0008` / `0010`.

### 6.6 Users

One table for all five roles. Credentials live on `AspNetUsers`.

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | int identity | no | PK |
| PublicId | uniqueidentifier | no | Unique. JWT subject uses this |
| TenantId | int | yes | FK → `Tenants`. Null only for SystemAdmin and SimulatorOperator |
| Name | nvarchar(200) | no | |
| Email | nvarchar(256) | no | Unique inside a tenant; platform-level people (SystemAdmin, SimulatorOperator) unique among themselves (`UQ_Users_SystemAdmin_Email`, `WHERE TenantId IS NULL`) |
| Role | int | no | 0 SystemAdmin, 1 TenantAdmin, 2 Adviser, 3 Customer, 4 SimulatorOperator (`0036`) |
| Status | int | no | 0 PendingActivation, 1 Active, 2 Disabled. Source of truth |
| IsActive | bit | no | Derived. `1` iff `Status = Active`. `0011` persisted computed column (landed `bbd0f26`) |
| AdviserId | int | yes | Required for Customer. FK → `Users.Id` |
| IdentityUserId | nvarchar(450) | no | FK → `AspNetUsers.Id`. Unique. One-to-one |
| RowVersion | rowversion | no | |
| Created / CreatedBy / LastModified / LastModifiedBy | audit | | |

Uniqueness:

- Filtered unique `(TenantId, Email)` WHERE `TenantId IS NOT NULL`
- Unique `Email` WHERE `TenantId IS NULL` (SystemAdmin)
- Unique `IdentityUserId`
- Unique `PublicId`

CHECK (in SQL; tests cover the same):

- `Role = SystemAdmin` → `TenantId IS NULL AND AdviserId IS NULL`
- `Role IN (TenantAdmin, Adviser)` → `TenantId IS NOT NULL AND AdviserId IS NULL`
- `Role = Customer` → `TenantId IS NOT NULL AND AdviserId IS NOT NULL`

Same-tenant Adviser for a Customer is enforced by the tenant composite FK `(TenantId, AdviserId)` → `Users (TenantId, Id)` since `0028` ([fixes/tenant-composite-keys.md](fixes/tenant-composite-keys.md)). The application checks it too.

**One-way FK only:** `Users.IdentityUserId` → `AspNetUsers.Id`. No `AspNetUsers` → `Users` FK.

### 6.7 UserTokens

Reserved seam for invite / password-reset. Phase 1 **creates the table and has no write API**.

The token follows the **login principal** (`AspNetUsers.Id`), which is the usual shape for reset and matches Phase-1 create (Identity row already exists when a person is created). `IdentityUserId` is nullable so an email-first invite can be stored later without a migration that changes meaning.

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | int identity | no | PK |
| Purpose | int | no | 0 Invite, 1 PasswordReset |
| TenantId | int | yes | Null for SystemAdmin reset. **No FK** |
| Email | nvarchar(256) | no | Denormalised; login key with tenant |
| IdentityUserId | nvarchar(450) | yes | Logical pointer to `AspNetUsers.Id`. **No FK** |
| TokenHash | nvarchar(128) | no | Store hash only. Unique |
| ExpiresAt | datetimeoffset | no | |
| ConsumedAt | datetimeoffset | yes | Null = unused |
| Created | datetimeoffset | no | |
| CreatedBy | nvarchar(450) | no | |

No `PublicId`, no `RowVersion`, no `LastModified`. Consume sets `ConsumedAt`.

Why no FK on `IdentityUserId` / `TenantId`: this is a seam table. A reverse or extra FK would couple token rows to Identity / tenant delete order before any write use case exists. Lookup is by hash (unique) or `(TenantId, Email)`.

---

## 7. Foreign keys and delete (Phase 1)

| Parent → child | Child column | On delete |
| --- | --- | --- |
| `Currencies` → `Tenants` | `ReportingCurrency` | RESTRICT (added in `0009`) |
| `Currencies` → `Instruments` | `QuoteCurrency` | RESTRICT (`0010`) |
| `Tenants` → `Instruments` | `TenantId` | RESTRICT |
| `Tenants` → `Users` | `TenantId` | RESTRICT |
| `Users` → `Users` | `TenantId`, `AdviserId` (tenant composite FK since `0028`) | RESTRICT |
| `AspNetUsers` → `Users` | `IdentityUserId` | RESTRICT |
| OpenIddict package FKs | as shipped | as shipped |
| Identity package FKs | as shipped | as shipped |

Since `0028`, every FK from one tenant row to another is a tenant composite FK. The full list is in [fixes/tenant-composite-keys.md](fixes/tenant-composite-keys.md). FKs to `Tenants`, `Currencies`, `Reports` and `AspNetUsers` stay single-column.

No FK:

- `AspNetUsers.TenantId`
- `UserTokens.TenantId`
- `UserTokens.IdentityUserId`

---

## 8. Indexes (Phase 1)

Beyond PK / unique constraints already listed:

- `Tenants(Code)`, `Tenants(Name)`, `Tenants(PublicId)`, `Tenants(IsActive)`
- `Users(TenantId, Email)`, `Users(TenantId, Role)`, `Users(AdviserId)`, `Users(PublicId)`, `Users(IdentityUserId)`, `Users(Status)`, `Users(TenantId, IsActive)`
- `UserTokens(TokenHash)`, `UserTokens(TenantId, Email)`, `UserTokens(IdentityUserId)`
- OpenIddict / Identity: keep package indexes
- `Instruments(PublicId)`, `Instruments(TenantId, Symbol)` CI unique, `Instruments(TenantId, IsActive)`
- `Accounts(PublicId)`, `Accounts(TenantId, CustomerId)`, `Accounts(TenantId, IsActive)`
- `Transactions(PublicId)`, `Transactions(TenantId, BookedAt)`, unique filtered `Transactions(ReversedByTransactionId)` where not null (`0018`)
- `TransactionCashLegs(AccountId)` INCLUDE `Amount`, unique `TransactionCashLegs(TransactionId, AccountId)` (`0024`)
- `TransactionSecurityLegs(AccountId, InstrumentId)` INCLUDE `Quantity, CostAmount`, unique `TransactionSecurityLegs(TransactionId, AccountId, InstrumentId)` (`0024`)

---

## 9. Script order

```text
0001_schema_versions.sql
0003_identity.sql            -- user store only; AspNetUsers.TenantId
0004_openiddict.sql          -- package tables
0005_tenants.sql             -- no ReportingCurrency
0006_users.sql               -- FKs to Tenants and AspNetUsers
0007_user_tokens.sql
0008_currencies.sql          -- platform catalog + seed
0009_tenants_reporting_currency.sql  -- ALTER Tenants.ReportingCurrency + FK
0010_instruments.sql         -- tenant catalog; no demo rows; shipped as IsEnabled
0011_rename_is_enabled_to_is_active.sql  -- catalog IsEnabled → IsActive; add Users.IsActive derived from Status
0012_accounts.sql            -- Account container; no demo rows; Status + derived IsActive
0013_transactions.sql        -- Transactions + TransactionCashLegs + IdempotencyRecords; no demo rows
0014_holdings.sql            -- TransactionSecurityLegs + Holdings
0015_transaction_type_opening_holdings.sql  -- CK_Transactions_Type widened to 0–9
0016_transaction_type_stock_in_out.sql      -- CK_Transactions_Type widened to 0–11
0017_transaction_type_split.sql             -- CK_Transactions_Type widened to 0–14
0018_transaction_reversed_by.sql            -- ALTER Transactions.ReversedByTransactionId + FK + unique filtered index
...
0024_leg_accounts.sql                       -- AccountId onto both leg tables (back-filled); drop Transactions.AccountId
0025_transaction_type_internal_transfer.sql -- CK_Transactions_Type widened to 0–15
0026_fx_conversions.sql                     -- CK_Transactions_Type widened to 0–16; TransactionFxDetails
0027_child_tenant_ids.sql                   -- TenantId onto leg tables, TransactionFxDetails, PortfolioLines (back-filled)
0028_tenant_composite_keys.sql              -- read-only pre-check; UNIQUE (TenantId, Id) on parents; tenant composite FKs replace single-column FKs
0029_transactions_booked_at_utc.sql         -- SWITCHOFFSET(BookedAt, '+00:00') on rows with a non-zero offset; instant unchanged
0030_trade_fees.sql                         -- TransactionCashLegs.Role; TradeFeeSchedules, TradeFeeBands, TransactionFeeDetails
0031_accounts_custody_mode.sql              -- Accounts.CustodyMode (existing rows 0 = External); CHECK 0–1; no default left
0032_remove_external_portfolio_assignments.sql -- data only; Active assignments on External accounts become Removed
0033_tenants_allowed_custody_modes.sql      -- Tenants.AllowsExternalAccounts / AllowsCustodialAccounts (DEFAULT 1 kept); CHECK at least one
0034_entered_trade_fees.sql                 -- drop CK_TransactionFeeDetails_BrokerageSchedule (a Brokerage fee may have no schedule)
0035_transaction_source.sql                 -- Transactions.SourceKind / SourcePublicId, back-filled; rebalance trades lose the rb: reference
0036_users_role_simulator_operator.sql      -- CK_Users_RoleShape lets Role 4 (SimulatorOperator) have no tenant and no adviser
0037_adjustments.sql                        -- CK_Transactions_Type 0–17 (Adjustment); TransactionAdjustmentDetails
0038_client_money_accounts.sql              -- ClientMoneyAccounts; one active per (TenantId, Currency); account number unique among active rows
0039_accounts_deposit_reference.sql         -- Accounts.DepositReference char(9), back-filled on Custodial rows; CHECK iff Custodial; unique filtered index
0040_client_money_accounts_bank_connection.sql -- ClientMoneyAccounts.BankConnection nvarchar(50), existing rows 'simulator'
0041_bank_statement_lines.sql               -- BankFeedCursors, BankStatementLines, TransactionBankReceiptDetails; CK_Transactions_SourceKind 0–3
0042_nominated_bank_accounts.sql            -- NominatedBankAccounts
0043_withdrawals.sql                        -- Withdrawals, OutgoingPayments, TransactionPaymentDetails; BankStatementLines payout columns; CK_Transactions_SourceKind 0–4
0044_bank_returns.sql                       -- OutgoingPayments.Kind and ReturnOfLineId; BankStatementLines statuses 0–6, reasons 0–11, methods 0–4, new Matched CHECK
0045_bank_reconciliations.sql               -- ALLOW_SNAPSHOT_ISOLATION; BankFeedCursors balance columns; BankReconciliations, BankReconciliationItems; CK_Reports_Scope adds Tenant; report bank-reconciliation
0046_account_closures.sql                   -- AccountClosures; BankStatementLines reasons 0–12; CK_Transactions_SourceKind 0–5
0047_customer_tax_profiles.sql              -- CustomerTaxProfiles
0048_interest.sql                           -- InterestRateSchedules, InterestRateBands, InterestAccruals, InterestRuns, TransactionTaxDetails, TransactionInterestDetails; Accounts.InterestAccruedThrough; cash leg Role 0–2; CK_Transactions_SourceKind 0–6; BankStatementLines.Kind; reconciliation item kinds 0–14
0049_market_data_feeds.sql                  -- MarketDataFeeds (platform data, PK (Connection, Kind))
0050_corporate_actions.sql                  -- CorporateActionAnnouncements (platform data), CorporateActions, CorporateActionEntitlements, TransactionCorporateActionDetails; CK_Transactions_SourceKind 0–7; MarketDataFeeds Kind 0–1, LastFailure 0–5
0051_orders.sql                             -- Orders, OrderFills, ExecutionReports (platform data), BrokerFeeds (platform data), TransactionExecutionDetails; Tenants.BrokerConnection (back-filled 'simulator'); CK_Transactions_SourceKind 0–8
0052_trade_settlement.sql                   -- TradeSettlements; settlement columns on Orders, OrderFills, ExecutionReports, OutgoingPayments, BankStatementLines; BankReconciliations open settlements
0053_rebalances.sql                         -- Rebalances, RebalanceTargets, RebalanceLines; Orders.RebalanceId; UQ_AccountPortfolioAssignments_TenantId_Id; drops the three LastRebalance columns of AccountPortfolioAssignments
0054_migration_batches.sql                  -- MigrationBatches, MigrationBatchControlTotals, MigrationBatchEntries, MigrationBatchHoldings, TransactionMigrationDetails; BankStatementLines.MigrationBatchId; source kind 9, match method 6, reconciliation item kind 19
0055_custodian.sql                          -- SafekeepingAccounts, CustodianFeedCursors, CustodianPositions, CustodyMovements, InKindTransfers, TransactionInKindTransferDetails; Orders safekeeping account columns; UQ_OrderFills_TenantId_Id; source kind 10
0056_custodian_reconciliations.sql          -- CustodianReconciliations, CustodianReconciliationLines
0057_dividends.sql                          -- dividend terms, receipt, payment and election on CorporateActions and the terms on CorporateActionAnnouncements (ratio nullable, kind 3); dividend fields on CorporateActionEntitlements; TransactionDividendDetails; cash leg role 3, tax kind 2; Accounts.ReinvestDividends; BankStatementLines.CorporateActionId, match method 7, unmatched reason 14; reconciliation item kinds 20–21
0058_adjustment_requests.sql                -- AdjustmentRequests; source kind 11 (AdjustmentRequest)
0059_stored_valuations.sql                  -- ValuationRuns, StoredValuations, StoredValuationLines; Accounts.ValuedThrough
0060_external_income.sql                    -- TransactionDividendDetails.AmountPerShare and ExDate nullable; CK_TransactionDividendDetails_AmountPerShare allows NULL
0061_instrument_tax_attributes.sql          -- Instruments.IssuerCountry char(2) NULL + CHECK; InstrumentFifTreatments (tenant composite FK to Instruments)
0062_fif_report.sql                         -- report customer-fif (one Reports row, manual only); no table, column or index
0063_income_summary_report.sql              -- report customer-income-summary (one Reports row, manual only); no table, column or index
0064_ledger_replays.sql                     -- LedgerReplays, LedgerReplayLegs (tenant composite FKs to Accounts, Instruments, Transactions); no change to TransactionSecurityLegs, Holdings or Transactions
0065_ledger_replay_causes.sql               -- LedgerReplays.CauseTransactionId (tenant composite FK to Transactions); CK_LedgerReplays_Cause 0–2, CK_LedgerReplays_RanBy, CK_LedgerReplays_CauseTransaction
0066_stored_valuation_cost.sql              -- StoredValuationLines.CostStatus (default 2), Cost, CostCurrency (FK to Currencies), AverageCost, UnrealisedGain + CHECKs
0067_period_close.sql                       -- Tenants.ClosedThrough; CloseDateChanges + CHECKs; CK_OrderFills_BreakHoldReason widened to 0-3
0068_flow_ledger_replays.sql                -- CK_LedgerReplays_RanBy asks a person only of a Repair
0069_closed_day_valuations.sql              -- drops CK_Accounts_ValuedThrough, so that an External account has ValuedThrough for its closed days
0070_advisory_fee_accruals.sql              -- AdvisoryFeeSchedules, AdvisoryFeeBands, AdvisoryFeeRuns, AdvisoryFeeAccruals; Accounts.AdvisoryFeeAccruedThrough
0071_advisory_fee_collection.sql            -- AdvisoryFeeCharges; the charge of an accrual and of a fee detail; the run's counts; type, source kind, fee kind and item kind checks widened
0072_advisory_fee_at_closure.sql            -- AdvisoryFeeRuns.AccountId (trigger 2 only) and CK_AdvisoryFeeRuns_Trigger 0-2; AccountClosures.AdvisoryFeeCollected, AdvisoryFeeWaived + CHECKs
0073_performance_report.sql                 -- report customer-performance (one Reports row, manual only); no table, column or index
0074_performance_report_scheduled.sql       -- AllowedTriggers of customer-performance gains "scheduled" where the row still reads ["manual"]; no table, column or index
0075_firm_details.sql                       -- Tenants.FirmName, FirmAddress, FirmContact, FirmNote, all NULL
0076_customer_statement.sql                 -- report customer-statement (one Reports row, manual and scheduled); no table or index
0077_report_batches.sql                     -- ReportBatches, ReportBatchItems, CustomerAutomaticReports; ReportSchedules.EveryCustomer; ReportExecutions.FailureKind
0078_trade_confirmation.sql                 -- ReportExecutions.EventKey with its CHECK and two indexes; report customer-trade-confirmation (one Reports row, event only)
0079_funds_under_management_report.sql      -- report funds-under-management (one Reports row, scope Tenant, manual and scheduled); no table or index
0080_fee_income_report.sql                  -- report fee-income (one Reports row, scope Tenant); no table or index
0081_custodian_reconciliation_report.sql    -- report custodian-reconciliation (one Reports row, scope Tenant); no table or index
0082_due_diligence_records.sql              -- DueDiligenceRecords, DueDiligenceSubmissions, DueDiligenceParties, DueDiligencePersonParticulars
0083_due_diligence_evidence.sql             -- DueDiligenceDocuments, DueDiligenceDocumentFiles, DueDiligenceVerifications, DueDiligenceVerificationDocuments, DueDiligenceDocumentReads
0084_due_diligence_decision.sql             -- DueDiligenceRecords.Status / ChangeStatus / StatusAt; status, submit, return, decision and discard columns on DueDiligenceSubmissions; DueDiligenceSubmissionVerifications, TenantRiskRatings, CustomerRestrictions; CK_BankStatementLines_UnmatchedReason widened to 15
0085_due_diligence_enhanced.sql             -- SourceOfWealth, the enhanced part and the shown indicators on DueDiligenceSubmissions, Level 0 or 1; address and source columns on DueDiligenceVerifications; DueDiligenceDocuments.Type 0 to 17; TenantRiskRatings.RequiresEnhanced
0086_due_diligence_screening.sql            -- DueDiligenceScreenings, DueDiligenceScreeningHits, DueDiligenceScreeningResults, DueDiligenceScreeningHitActions, ScreeningConnectionStates; Tenants.ScreeningConnection / ScreeningApprovalWaits / ScreeningRepeatDays; three more Shown columns on DueDiligenceSubmissions
0087_due_diligence_review.sql               -- DueDiligenceReviewReasons, DueDiligenceNoUpdateDecisions, DueDiligenceSubmissionReviewReasons, DueDiligenceReviewChecks; TenantRiskRatings.ReviewMonths; Tenants.ReviewTaxResidencyChanged / ReviewBankAccountName / ReviewEnhancedMonths
0088_due_diligence_entities.sql             -- DueDiligenceSubmissionParties, DueDiligenceEntityParticulars; HolderKind 0-2, party Kind and Role 0-1; two circumstances and RiskMitigated; Structure and Authority on a verification; document types 18-22; RWT rate 28
0089_due_diligence_identity_checks.sql      -- DueDiligenceIdentityChecks, DueDiligenceIdentityCheckResults, DueDiligenceVerificationIdentityChecks, IdentityCheckConnectionStates; the link columns of DueDiligenceVerifications and its CHECK on Source; Tenants.IdentityCheckConnection
0090_account_monitoring.sql                 -- MonitoringAlerts, SuspicionRecords, SuspicionRecordAlerts, MonitoringCheckStates, TenantMonitoringSettings; DueDiligenceReviewReasons.AlertId and kind 7
0091_due_diligence_file_and_register.sql    -- BusinessRelationshipEnds, DueDiligenceFileExports, TenantRecordKeepingSettings; the row due-diligence-register in Reports
0092_compliance_role.sql                    -- CK_Users_RoleShape lets Role 5 (ComplianceOfficer) have a tenant and no adviser; Tenants.ComplianceReserved
0093_due_diligence_reliance.sql             -- RelianceArrangements; Method 0-4, the arrangement and the verification records on DueDiligenceVerifications; WithRecords on DueDiligenceVerificationDocuments; review reason Kind 0-8 with RelianceArrangementId; Form and the arrangement on DueDiligenceFileExports
0094_fact_finds.sql                         -- FactFinds, FactFindVersions, FactFindLines, FactFindGoals, FactFindVersionGoals
0095_risk_profiles.sql                      -- RiskQuestionnaireVersions, RiskQuestionnaireProfiles, RiskQuestionnaireQuestions, RiskQuestionnaireAnswers, RiskProfileAssessments, RiskProfileAssessmentAnswers
0096_portfolio_purpose.sql                  -- Instruments.AssetCategoryNote, InstrumentAssetCategories; Portfolios.Description, Objective, PurposeStatedAt, PortfolioSuitedProfiles
0097_advice_records.sql                     -- AdviceRecords, AdviceRecommendations, AdviceRecommendationGoals, AdviceDecisions; FactFindVersions.KeptAt
0098_advice_assignments.sql                 -- AssignmentAdviceLinks; AccountPortfolioAssignments.RemovedAt, RemovedBy, RemovalKind; Tenants.AssignmentNeedsAdvice, AdviceMonths; Orders.AdviceRecordId
0099_advice_disclosure.sql                  -- DisclosureStatementVersions, DisclosureStatementSections, AdviserStatementVersions, DisclosureLines, DisclosureLineSections; Tenants.AdviceNeedsDisclosure; AdviceRecords.DisclosureState
0100_advice_document.sql                    -- report customer-advice-document (one Reports row)
0101_goal_projections.sql                   -- ProjectionAssumptionVersions, ProjectionAssumptionReturns, AdviceProjections, AdviceProjectionAccounts
0102_advice_review.sql                      -- AdviceReviewReasons, AdviceReviewDecisions, AdviceReviewChecks; Tenants.AdviceReviewMonths, RiskProfileReviewMonths and five AdviceReview… bit columns
0103_portfolio_purpose_stated_by.sql        -- Portfolios.PurposeStatedByUserId, PurposeStatedByName
0104_managed_funds.sql                      -- ManagedFunds; Accounts.CustomerId nullable and ManagedFundId; ManagedFundId on ClientMoneyAccounts and SafekeepingAccounts; CorporateActionEntitlements.ReceiptLineId, ReceivedAmount; one more value in two CHECKs of BankStatementLines
0105_fund_valuations.sql                    -- FundValuations, FundValuationLines; ManagedFunds.ValuedThrough; five fund counts on ValuationRuns
0106_fund_units.sql                         -- UnitPricingSettings, UnitRegisterLines, UnitPrices; ManagedFunds.LaunchPrice and PricedThrough; Instruments.ManagedFundId; three counts on ValuationRuns
0107_fund_dealing.sql                       -- DealingInstructions, DealingSettlements, TransactionUnitDealingDetails; columns on eight tables; a Reports row
0108_fund_charges.sql                       -- ManagementFeeRates, FundExpenses, FundChargeAccruals, FundChargePayments, FirmBankAccounts; columns on five tables; the function text of a Reports row
0109_fund_pricing_errors.sql                -- PricingErrors, PricingErrorDays, PricingErrorDeals, PricingErrorCompensationLines; columns on five tables; two Reports rows
0110_fund_income.sql                       -- FundTaxSettings, FundIncomes, FundIncomeLines; a column on ManagedFunds, three on ValuationRuns, a key on StoredValuationLines
0111_fund_tax.sql                          -- CustomerInvestorRateNotices, FundAttributions, FundAttributionLines, FundTaxQuarters, FundTaxLines; columns on six tables; the source kinds of Transactions
0112_fund_tax_statements.sql               -- InlandRevenueFiles; three columns on CustomerTaxProfiles, one on FundTaxSettings; three Reports rows
0113_fund_update.sql                       -- FundUpdateSettings, FundKeyPersonnel, FundTargetInvestmentMixes, FundTargetInvestmentMixRows, FundUpdateReleases; one Reports row
0114_fund_limits.sql                       -- FundLimitChecks, FundLimitCheckLines, FundLimitBreaches, FundLimitBreachAssessments; columns on FundTargetInvestmentMixRows, FundTaxSettings, ManagedFunds, ValuationRuns; one Reports row
0115_dividend_ends.sql                     -- the end of a dividend on CorporateActions; EntitlementReason 0–3 on CorporateActionEntitlements
0116_fund_tax_payments.sql                 -- FundTaxPayments, FundTaxPaymentParts; PaidAmount on FundTaxQuarters, which loses three columns; FundTaxPaymentId on BankStatementLines
```

Do **not** back-fill `0002_currencies.sql`. identity-auth stopped at `0007`. Currencies scripts are forward-only `0008` / `0009`.

OpenIddict client / scope seed may sit in `0004` or in a later seed script / startup. Identity users are **not** inserted as raw password hashes in SQL.

---

## 10. Dual-write rules (not extra columns)

Creating any login-capable person, one transaction:

1. Insert `AspNetUsers` (`TenantId` projection set or null).
2. Insert `Users` with `IdentityUserId`.
3. Do not write a reverse key on Identity.

Login: resolve `Users` by `tenantCode + email` (SystemAdmin: email only), then verify the password on that `IdentityUserId`. Do not `FindByEmail` across tenants.

Name, Role, Status, AdviserId change only on `Users`. After password change, disable, or logout, revoke OpenIddict tokens for that subject — no extra business table.

---

## 11. Phase 2 tables

### 11.1 Instruments (accepted)

Script `0010_instruments.sql`. Columns and uniqueness: [features/instruments.md](features/instruments.md) §6. No ISIN / Exchange / Kind / price. No seed in the script — `TestSeed` only.

Tax attributes (`0061_instrument_tax_attributes.sql`, [features/instrument-tax-attributes.md](features/instrument-tax-attributes.md) §6):

- `Instruments.IssuerCountry char(2) NULL`. `CK_Instruments_IssuerCountry`: `NULL` or two upper-case letters `A`–`Z` (a binary collation, so `nz` is refused). No back-fill.
- `InstrumentFifTreatments` — `Id` (internal PK, no `PublicId`), `TenantId`, `InstrumentId`, `TaxYear smallint` (CHECK 2008–2199), `Treatment tinyint` (CHECK 1–5: `NotClassified` is never stored), `Note nvarchar(500) NULL` (CHECK not `NULL` when `Treatment = 3`), audit. No `RowVersion`: the Instrument's guards the write. Unique `(InstrumentId, TaxYear)`. Tenant composite FK `(TenantId, InstrumentId)` → `Instruments (TenantId, Id)` RESTRICT; FK `TenantId` → `Tenants` RESTRICT. The agreement of the rows with the issuer country spans two tables and is held by `Instrument.SetTaxAttributes`.

Asset categories ([features/portfolio-purpose.md](features/portfolio-purpose.md) §6; accepted and landed 2026-12-23): `Instruments.AssetCategoryNote` and the table `InstrumentAssetCategories`, in §11.40.

The unit of a managed fund (§11.48; accepted 2026-12-25, landed 2026-12-26; script `0106`): `Instruments.ManagedFundId int NULL`, FK `(TenantId, ManagedFundId)` → `ManagedFunds (TenantId, Id)` RESTRICT, unique filtered `(ManagedFundId) WHERE ManagedFundId IS NOT NULL`. No back-fill: no Instrument has a fund.

### 11.2 Naming amendment `IsEnabled` → `IsActive` + Users derived bit

Script `0011_rename_is_enabled_to_is_active.sql`. **Landed** in GitHub master `bbd0f26` (2026-09-20). Forward ALTER only. Do not edit `0005` / `0006` / `0008` / `0010`.

As shipped: `sp_rename` on `Currencies` / `Tenants` / `Instruments` columns, defaults, and indexes. `Users.IsActive` is a persisted computed column:

```sql
ALTER TABLE [Users] ADD [IsActive] AS ISNULL(CAST(CASE WHEN [Status] = 1 THEN 1 ELSE 0 END AS bit), 0) PERSISTED;
CREATE INDEX [IX_Users_TenantId_IsActive] ON [Users] ([TenantId], [IsActive]);
```

| Table | Change |
| --- | --- |
| `Currencies` | `IsEnabled` → `IsActive` |
| `Tenants` | `IsEnabled` → `IsActive`; index `Tenants(IsActive)` |
| `Instruments` | `IsEnabled` → `IsActive`; index `(TenantId, IsActive)` |
| `Users` | add `IsActive` derived from `Status`: `Active` → 1; `PendingActivation` and `Disabled` → 0. Prefer persisted computed column. Index `(TenantId, IsActive)` |

`IsActive` on Users is a filter projection. Login and disable still use `UserStatus`. HTTP disable / enable do not accept `isActive` in the body.

People list items may include `isActive` alongside `status` after `0011`. Filter stays `enabledOnly` (true = `IsActive = 1`).

### 11.3 Accounts (accepted)

Script `0012_accounts.sql`. Columns: [features/accounts.md](features/accounts.md) §6. `Status` Open=0 / Closed=1. `IsActive` persisted computed (`Status = 0` → 1). No balance, institution or account-number column. No seed in the script — `TestSeed` only.

Columns added by later scripts, each forward only (`0012` is not edited):

| Column | Script | Notes |
| --- | --- | --- |
| `CustodyMode int NOT NULL` | `0031` | 0 External, 1 Custodial; CHECK 0–1. Existing rows became External. No default is left: an insert that does not name the column fails. No index, no FK. [features/account-custody-mode.md](features/account-custody-mode.md) §6 |
| `DepositReference char(9) NULL` | `0039` | `CK_Accounts_DepositReference`: not null iff `CustodyMode = 1`. Unique `UX_Accounts_DepositReference` WHERE not null. The script gave every existing Custodial row a reference (random, Luhn mod 32 check symbol, redrawn while used). [features/client-money-accounts.md](features/client-money-accounts.md) §6.2 |
| `InterestAccruedThrough date NULL` | `0048` | The last UTC day the account was accrued through, set under the Account lock (§11.14). No index, no back-fill. [features/interest-run.md](features/interest-run.md) §6.2 |
| `ReinvestDividends bit NOT NULL` | `0057` | Default 0. `CK_Accounts_ReinvestDividends`: 1 only on a Custodial account. With `ReinvestDividendsChangedByUserId` (tenant composite FK → `Users`) and `ReinvestDividendsChangedAt`. [features/dividends.md](features/dividends.md) §6.1 |
| `ValuedThrough date NULL` | `0059` | The last UTC day a stored valuation exists for, set under the Account lock one day at a time (§11.22). Since `0069` on either custody mode: `CK_Accounts_ValuedThrough` (null unless `CustodyMode = 1`) is dropped, and on an External account the date is never after the close date of the Tenant, held by the application ([features/closed-day-valuations.md](features/closed-day-valuations.md) §6.1). No index, no back-fill. [features/valuation-run.md](features/valuation-run.md) §6.1 |
| `AdvisoryFeeAccruedThrough date NULL` | `0070` | The last UTC day the advisory fee was accrued through, set under the Account lock (§11.25). `CK_Accounts_AdvisoryFeeAccruedThrough`: null, or on a Custodial account with `ValuedThrough` set and not after it. No index, no back-fill. [features/advisory-fee-accrual.md](features/advisory-fee-accrual.md) §6.1 |
| `ManagedFundId int NULL`; `CustomerId` becomes `NULL` | `0104` | The owner of an Account (§11.46; accepted and landed 2026-12-25). FK `(TenantId, ManagedFundId)` → `ManagedFunds (TenantId, Id)` RESTRICT. CHECK: exactly one of `CustomerId` and `ManagedFundId` is set. CHECK: `ManagedFundId IS NULL OR (CustodyMode = 1 AND Type = 2)`. Unique filtered `(ManagedFundId, Currency) WHERE ManagedFundId IS NOT NULL`. The FK to `Users` and the index `(TenantId, CustomerId)` stay. No back-fill: every existing row belongs to a Customer. [features/managed-funds.md](features/managed-funds.md) §6 |

The closures of an Account are rows of `AccountClosures` (§11.13), not a column; the account item's `closure` is the latest of them.

### 11.4 Transactions (accepted spec; landed)

Rules: [features/posting.md](features/posting.md) §6. Idempotency table in `0013` ([ADR 0015](adr/0015-idempotency-keys.md)). No `Accounts.Balance`. No seed in the scripts — `TestSeed` only. Every script below is forward only and edits no earlier script.

`Transactions` (`0013`) — the header. It has `TenantId` and no Account or Customer: `0024` dropped `AccountId` with its FK and index, and the header index is `(TenantId, BookedAt)`.

| Column or constraint | Script | Notes |
| --- | --- | --- |
| `ReversedByTransactionId` NULL | `0018` | FK → `Transactions` RESTRICT; unique filtered index `WHERE ReversedByTransactionId IS NOT NULL`. The original stores it; the Reversal stores `OriginalTransactionId` |
| `CK_Transactions_Type` | `0037` | 0–17. Widened by `0015` (9), `0016` (11), `0017` (14), `0025` (15), `0026` (16) and `0037` (17) |
| `UNIQUE (TenantId, Id)` | `0028` | The target of every tenant composite FK from a leg or a detail |
| `BookedAt` | `0029` | Every row holds `+00:00` |
| `SourceKind int NOT NULL` | `0035` | `CK_Transactions_SourceKind` 0–11, widened by `0041` (3), `0043` (4), `0046` (5), `0048` (6), `0050` (7), `0051` (8), `0054` (9), `0055` (10) and `0058` (11). No default is left. [features/transaction-source.md](features/transaction-source.md) §6 |
| `SourcePublicId uniqueidentifier NULL` | `0035` | No FK, no index. `CK_Transactions_SourcePublicId`: null for kinds 0 and 1 (`Manual`, `Seed`), set for kinds 2–11 |

`0035` back-filled the source once: rebalance trades (reference `rb:{32 hex}:{B|S}:{digits}`) became `Rebalance` with the parsed handle and a null `Reference`, rows with a listed seed reference became `Seed`, the rest `Manual`. No later script back-fills a source: an adjustment posted before `0058` keeps `SourceKind` 0.

`TransactionCashLegs` (`0013`):

| Column or constraint | Script | Notes |
| --- | --- | --- |
| `AccountId int NOT NULL` | `0024` | FK → `Accounts` RESTRICT, back-filled from the header |
| `TenantId int NOT NULL` | `0027` | FK → `Tenants` RESTRICT, back-filled from the header; the Domain copies the header's `TenantId` onto every leg and detail. `UNIQUE (TenantId, Id)` (`0030`) |
| `Role int NOT NULL` | `0030` | Default 0 = `Principal`. `CK_TransactionCashLegs_Role` 0–3: `Fee` (`0030`), `Tax` (`0048`), `Reinvestment` (`0057`) |
| Unique `(TransactionId, AccountId) WHERE Role = 0` | `0030` | Replaces the unique `(TransactionId, AccountId)` of `0024` |

`TransactionSecurityLegs` (`0014`, §11.5) has the same `AccountId` (`0024`) and `TenantId` (`0027`); unique `(TransactionId, AccountId, InstrumentId)`. The `CostAmount` of the leg of a `Sell` or a `StockOut` that is not reversed may be updated by a ledger replay, through EF, with its audit columns and `RowVersion` ([ADR 0022](adr/0022-derived-cost-restated-in-place.md), [features/ledger-replay.md](features/ledger-replay.md) R3–R6); each update has a row in `LedgerReplayLegs` (§11.23). No trigger or constraint holds this; the Domain does.

Detail tables. Each row is part of an immutable Transaction: no `PublicId`, no `RowVersion`, no back-fill, all FKs RESTRICT. Unless the row says otherwise the key is `TransactionId` (PK; at most one row per Transaction) with `TenantId` and FK `(TenantId, TransactionId)` → `Transactions (TenantId, Id)`. Which Transactions carry a detail is held by the Domain ([domain-model.md](domain-model.md) §8.6).

| Table | Script | Columns and CHECKs |
| --- | --- | --- |
| `TransactionFxDetails` | `0026` | `BaseCurrency char(3)` and `QuoteCurrency char(3)` (FK → `Currencies.Code`; CHECK `BaseCurrency <> QuoteCurrency`), `Rate decimal(18,8)` (CHECK `> 0`), `RateAsOfDate date`, `RateSource nvarchar(50)` (`'Caller'` for a rate the caller entered). `TenantId` from `0027`. [features/fx-conversions.md](features/fx-conversions.md) §6 |
| `TransactionFeeDetails` | `0030` | One row per `Fee` cash leg: PK and FK `CashLegId`. `TenantId`, `TransactionId`, `Kind int` (CHECK 0–0, `Brokerage`), `TradeFeeScheduleId NULL` (FK; null on a fee the caller entered on an External account: `0034` dropped `CK_TransactionFeeDetails_BrokerageSchedule`, and no CHECK replaces it, because which fees may lack a schedule depends on the Account), `BasisAmount` and `FeeAmount decimal(18,4)` (CHECK `> 0`), `Currency char(3)`. UQ `(TransactionId, Kind)`. [features/trade-fees.md](features/trade-fees.md) §6 |
| `TransactionAdjustmentDetails` | `0037` | `Reason int` (CHECK 0–3: `EntryError`, `CorporateAction`, `ReconciliationBreak`, `Other`). Index on `TenantId`. [features/adjustments.md](features/adjustments.md) §6 |
| `TransactionBankReceiptDetails` | `0041` | `ValueDate date`, `Reference nvarchar(140) NULL`, `PayerName nvarchar(140) NULL`, `PayerAccount nvarchar(40) NULL` (masked). [features/deposit-matching.md](features/deposit-matching.md) §6.2 |
| `TransactionPaymentDetails` | `0043` | `ValueDate date NOT NULL`, `Reference nvarchar(18) NULL`, `PayeeName nvarchar(140) NULL`, `PayeeAccount nvarchar(40) NULL` (masked). [features/withdrawals.md](features/withdrawals.md) §6.2 |
| `TransactionTaxDetails` | `0048` | One row per `Tax` cash leg: PK `CashLegId`, FK `(TenantId, CashLegId)` → `TransactionCashLegs`. `TenantId`, `TransactionId`, `Kind int` (CHECK 0–2: `Rwt`, `Nrwt`, and `ForeignWithholding` from `0057`), `RatePercent decimal(5,2)` (CHECK `> 0` and `≤ 100`), `BasisAmount` and `TaxAmount decimal(18,4)` (CHECK `> 0`), `Currency char(3)` (FK). UQ `(TransactionId, Kind)`. [features/interest-run.md](features/interest-run.md) §6.2 |
| `TransactionInterestDetails` | `0048` | `PeriodFrom` and `PeriodTo date` (CHECK from `≤` to), `Days int` (CHECK `≥ 1`), `AccruedAmount decimal(18,8)` and `GrossAmount decimal(18,4)` (CHECK `> 0`) |
| `TransactionCorporateActionDetails` | `0050` | `Kind int` (CHECK 0–2), `RatioNew int`, `RatioHeld int` (CHECK `≥ 1`), `ExDate date`, `RecordDate date NULL`, `PaymentDate date NULL`, `QuantityBefore decimal(18,8)`, `QuantityAfter decimal(18,8)` (CHECK both `> 0`). [features/corporate-actions.md](features/corporate-actions.md) §6.1 |
| `TransactionExecutionDetails` | `0051` | `FillPublicId uniqueidentifier`, `Price decimal(18,8)` (CHECK `> 0`), `TradeDate date`, `SettlementDate date` (CHECK `≥ TradeDate`), `BrokerReference nvarchar(50) NULL`. No `Buy` or `Sell` posted before `0051` has a row. [features/orders.md](features/orders.md) §6.1 |
| `TransactionMigrationDetails` | `0054` | `AsOfDate date`, `PreviousProvider nvarchar(100)`. [features/migration-batches.md](features/migration-batches.md) §6 |
| `TransactionInKindTransferDetails` | `0055` | `TransferPublicId`, `CounterpartyName nvarchar(100)`, `CounterpartyAccountMasked nvarchar(34)`, `ChangesBeneficialOwner bit`, `AcquiredOn date NULL`, `SettlementDate date`, `CustodianReference nvarchar(100)`. No audit columns. [features/in-kind-transfers.md](features/in-kind-transfers.md) §6.1 |
| `TransactionDividendDetails` | `0057` | `InstrumentId` (tenant composite FK), `Quantity decimal(18,8)` (CHECK `> 0`), `AmountPerShare decimal(18,8) NULL` (CHECK `NULL` or `> 0`, nullable from `0060`), `Currency char(3)` (FK), `TaxSource int`, `ImputationCredit decimal(18,4)`, `ReinvestedQuantity` and `ReinvestmentPrice decimal(18,8) NULL`, `ExDate date NULL` (nullable from `0060`), `RecordDate date NULL`, `PaymentDate date NULL`. A corporate action's dividend has both the amount per share and the ex-date; a hand-entered one may have neither ([features/dividends.md](features/dividends.md) §6.1, [features/external-income.md](features/external-income.md) §6) |

### 11.5 Holdings (accepted, landed)

Scripts `0014_holdings.sql` and `0015_transaction_type_opening_holdings.sql`. Columns: [features/holdings.md](features/holdings.md) §6. `0016_transaction_type_stock_in_out.sql` widens `CK_Transactions_Type` to 0–11 for `StockIn` (10) and `StockOut` (11). `0017_transaction_type_split.sql` widens that check to 0–14 for `Split` (12), `Bonus` (13), and `Scrip` (14). No new column. No seed in the scripts — `TestSeed` only.

---


### 11.6 Portfolios (accepted)

Feature spec: [features/portfolios.md](features/portfolios.md) (accepted 2026-11-02).

Script `0023_portfolios.sql`:

- `Portfolios` — TenantId, Name, BaseCurrency (immutable), IsActive, drift / minimum-trade / cash-residual settings, PublicId, audit, RowVersion
- `PortfolioLines` — PortfolioId, InstrumentId, TargetWeight (decimal 2 places), SortOrder. `TenantId` (copied from the Portfolio) since `0027_child_tenant_ids.sql`, [fixes/tenant-composite-keys.md](fixes/tenant-composite-keys.md).
- `AccountPortfolioAssignments` — TenantId, AccountId, PortfolioId, Status (Active/Removed), AssignedAt, AssignedBy; filtered unique on AccountId where Status = Active; `UQ_AccountPortfolioAssignments_TenantId_Id` on `(TenantId, Id)` for the tenant composite FK from `Rebalances` (`0053`). The outcome of a rebalance is on its `Rebalances` row (§11.18): `0053` dropped `LastRebalanceAt`, `LastRebalanceStatus` and `LastRebalanceMessage` with no back-fill ([features/rebalances.md](features/rebalances.md) §6). The script of an assignment that follows advice adds `RemovedAt`, `RemovedBy` and `RemovalKind`, and the table of its advice lines (§11.42; accepted and landed 2026-12-23).

The purpose of a portfolio ([features/portfolio-purpose.md](features/portfolio-purpose.md) §6; accepted and landed 2026-12-23): `Portfolios.Description`, `Objective` and `PurposeStatedAt`, and the table `PortfolioSuitedProfiles`, in §11.40; and `Portfolios.PurposeStatedByUserId` and `PurposeStatedByName`, there too (accepted and landed 2026-12-25).

No seed in the script. Development / TestAppHost `TestSeed` adds one demo portfolio and one assignment, on the Custodial demo account, and posts no rebalance trades.

An Active assignment exists only on a Custodial account. That is kept by Application, not by a constraint. Script `0032_remove_external_portfolio_assignments.sql` changed data only: every row with `Status = 0` (Active) whose Account had `CustodyMode = 0` (External) got `Status = 1` (Removed), with `LastModified` and `LastModifiedBy` filled. One `UPDATE`, safe to run again; holdings and transactions were not touched ([features/custody-modes.md](features/custody-modes.md) §6).

### 11.7 Trade fee schedules (accepted)

Feature spec: [features/trade-fees.md](features/trade-fees.md) (accepted 2026-11-15). Script `0030_trade_fees.sql`:

- `TradeFeeSchedules` — TenantId, PublicId, QuoteCurrency (FK `Currencies`), EffectiveFrom (`date`), MinimumAmount, CapAmount (nullable), audit, RowVersion. UQ `(TenantId, QuoteCurrency, EffectiveFrom)`. CHECK minimum `≥ 0`; cap null or `> 0` and `≥` minimum.
- `TradeFeeBands` — TenantId, TradeFeeScheduleId (tenant composite FK), FromAmount, RatePercent `decimal(7,4)`. UQ `(TradeFeeScheduleId, FromAmount)`. CHECK from `≥ 0`, rate 0–100.

No seed in the script. Development / TestAppHost `TestSeed` adds one schedule.

### 11.8 Client money accounts (accepted, landed)

Feature spec: [features/client-money-accounts.md](features/client-money-accounts.md) (accepted, landed 2026-11-20). Script `0038_client_money_accounts.sql`:

- `ClientMoneyAccounts` — TenantId (FK `Tenants`), PublicId (unique), Currency (FK `Currencies`), BankName `nvarchar(100)`, AccountName `nvarchar(140)`, AccountNumber `nvarchar(34)`, `BankConnection nvarchar(50) NOT NULL` (the name of a bank connection in configuration; `0040_client_money_accounts_bank_connection.sql`, existing rows `'simulator'`; [features/deposit-matching.md](features/deposit-matching.md) §6.1), IsActive, audit, RowVersion. Unique `(TenantId, Currency)` WHERE `IsActive = 1`; unique `(AccountNumber)` WHERE `IsActive = 1`; index `(TenantId)`. No column changes after insert except `IsActive`.

No seed in the script. Development / TestAppHost `TestSeed` adds a USD and an NZD row per firm.

Fund bank accounts (§11.46; accepted and landed 2026-12-25; script `0104`). `ClientMoneyAccounts` gains `ManagedFundId int NULL`, FK `(TenantId, ManagedFundId)` → `ManagedFunds (TenantId, Id)` RESTRICT, set at insert and never changed. A row with a fund is a fund bank account, not a client money account. `UX_ClientMoneyAccounts_TenantId_Currency_Active` is replaced by the same index with `AND ManagedFundId IS NULL`, so the rule of one active client money account per Tenant and currency counts the rows with no fund. New unique filtered `(ManagedFundId, Currency) WHERE IsActive = 1 AND ManagedFundId IS NOT NULL`. The unique index on the active account number stays, over both kinds. No back-fill: every existing row has no fund. `BankFeedCursors`, `BankStatementLines`, the outgoing payments, the trade settlements and the bank reconciliations hang on this table and get no column: their custody pool is read from the fund of the row they hang on.

### 11.9 Bank statement lines (accepted)

Feature spec: [features/deposit-matching.md](features/deposit-matching.md) (accepted and landed 2026-11-20) §6.2. Script `0041_bank_statement_lines.sql`, with columns and CHECKs from the later scripts named below.

- `BankFeedCursors` — PK and FK `ClientMoneyAccountId` → `ClientMoneyAccounts` RESTRICT; `Cursor nvarchar(500) NULL` (opaque); `LastSucceededAt`, `LastFailedAt`; `LastFailure int NULL` (CHECK 0–6); RowVersion. One row per client money account, written by the `worker` only. From `0045` ([features/bank-reconciliation.md](features/bank-reconciliation.md) §6.1): `Balance decimal(18,4) NULL` and `BalanceAt datetimeoffset NULL` (both null or both set, `CK_BankFeedCursors_Balance`) and `OpeningBalance decimal(18,4) NULL` (set whenever `Balance` is, `CK_BankFeedCursors_Opening`). No back-fill: the first page after the script set them.
- `BankStatementLines` — the bank's inbound records ([ADR 0021](adr/0021-outside-parties-behind-ports.md) rule 7). TenantId, PublicId (unique), ClientMoneyAccountId, `Connection nvarchar(50)`, `OutsideId nvarchar(100)`; unique `(Connection, OutsideId)`. ValueDate, Direction (CHECK 0–1), `Amount decimal(18,4)` (CHECK `> 0`), Currency (FK), PayerName, `PayerAccountMasked nvarchar(40)`, ReferenceText, ReceivedAt. Status, UnmatchedReason, the match columns, the last action columns (action, note, person, time), audit, RowVersion. FKs RESTRICT. Indexes `(TenantId, Status, ReceivedAt DESC)` and `(Connection, Status, ReceivedAt)`. The columns from the port never change after insert.
- `TransactionBankReceiptDetails` — §11.4.

Columns of `BankStatementLines` added after `0041`. Existing lines kept null, or the default, in each:

| Column | Script | Notes |
| --- | --- | --- |
| `EndToEndId nvarchar(100) NULL`, `ReturnOfOutsideId nvarchar(100) NULL`, `ReturnReason nvarchar(140) NULL` | `0043` | From the port. Filtered indexes on `(Connection, EndToEndId)` and `(Connection, ReturnOfOutsideId)`. [features/withdrawals.md](features/withdrawals.md) §6.2 |
| `RelatedLineId int NULL` | `0043` | FK `(TenantId, RelatedLineId)` → `BankStatementLines` RESTRICT |
| `WithdrawalId int NULL` | `0043` | FK `(TenantId, WithdrawalId)` → `Withdrawals` RESTRICT |
| `Kind int NOT NULL` | `0048` | Default 0 `Transfer`; 1 is `Interest`; CHECK 0–1. [features/interest-run.md](features/interest-run.md) §6.2 |
| `TradeSettlementId int NULL` | `0052` | FK `(TenantId, TradeSettlementId)` → `TradeSettlements` RESTRICT. [features/trade-settlement.md](features/trade-settlement.md) §6.1 |
| `MigrationBatchId int NULL` | `0054` | FK `(TenantId, MigrationBatchId)` → `MigrationBatches` RESTRICT; filtered index where set. [features/migration-batches.md](features/migration-batches.md) §6 |
| `CorporateActionId int NULL` | `0057` | The dividend a line is the receipt of. [features/dividends.md](features/dividends.md) §6.1 |

CHECKs of `BankStatementLines` as they are now:

| CHECK | Range or rule | Last widened by |
| --- | --- | --- |
| `Status` | 0–6 | `0044` ([features/bank-returns.md](features/bank-returns.md) §6.1) |
| `UnmatchedReason` | 0–16 | `0104`, `NoFundAccount` (§11.46; accepted and landed 2026-12-25); before it `0043` (7), `0044` (11), `0046` (12), `0052` (13), `0057` (14), `0084` (15) |
| `MatchMethod` | 0–8 | `0104`, `Interest` (§11.46; accepted and landed 2026-12-25); before it `0043` (3), `0044` (4), `0052` (5), `0054` (6), `0057` (7) |
| `CK_BankStatementLines_Match` | `Status = 1` needs `MatchMethod`, `MatchedAt` and exactly one of five targets: an Account and a Transaction; a related line with no Account; a trade settlement; a migration batch; a corporate action. Any other status has no match column | `0057`; replaced before by `0044`, `0052` and `0054` |

Unmatched receipts are not in any ledger table (roadmap D7). No seed.

### 11.10 Nominated bank accounts (accepted)

Feature spec: [features/withdrawals.md](features/withdrawals.md) (accepted 2026-11-20, landed 2026-11-21) §6.1. Script `0042_nominated_bank_accounts.sql`:

- `NominatedBankAccounts` — TenantId, PublicId (unique), `CustomerId` (FK `(TenantId, CustomerId)` → `Users`), `Currency char(3)` (FK → `Currencies`), `BankName nvarchar(100)`, `AccountName nvarchar(140)`, `AccountNumber nvarchar(34)` (full, as entered), `AccountNumberKey nvarchar(34)` (upper case, no spaces or hyphens), `Status int` (CHECK 0–3); added by and at; reviewed by, at and note (set together, CHECK by status); removed by, at and note (all set iff `Status = 3`); audit; RowVersion. Every user FK is a tenant composite key, RESTRICT. Unique filtered `UX_NominatedBankAccounts_Customer_Number` on `(TenantId, CustomerId, AccountNumberKey, Currency) WHERE Status IN (0, 1)`. No seed in the script.

### 11.11 Withdrawals and outgoing payments (accepted)

Feature spec: [features/withdrawals.md](features/withdrawals.md) (accepted 2026-11-20, landed 2026-11-21) §6.2. Script `0043_withdrawals.sql`:

- `Withdrawals` — TenantId, PublicId (unique), AccountId, NominatedBankAccountId, `Amount decimal(18,4)` (CHECK `> 0`), Currency, `Reference nvarchar(18)`, `Memo nvarchar(200) NULL`, `Status int` (CHECK 0–7), requested by and at, decision (action CHECK 0–2, by, at, note; all null or all but the note set), `PayoutTransactionId` (set iff `Status IN (3, 7)`), `ReturnTransactionId` (set iff `Status = 7`), `FailureReason` (set iff `Status = 6`), `ReturnReason nvarchar(140) NULL`, audit, RowVersion. Tenant composite FKs, RESTRICT. Index `(TenantId, AccountId, Status)` for reserved cash.
- `OutgoingPayments` — TenantId, PublicId (unique), ClientMoneyAccountId, `Connection nvarchar(50)`, `InstructionPublicId uniqueidentifier` (unique), `Kind int NOT NULL` (CHECK 0–2: `Withdrawal`, `ReceiptReturn`, `TradeSettlement`), the target, Amount, Currency, `Reference nvarchar(18) NULL`, `Status int` (CHECK 0–5), `Attempts int`, `LastAttemptAt`, `LastFailure int NULL` (CHECK 0–5), `BankPaymentId nvarchar(100) NULL`, `AcceptedAt`, `RejectReason int NULL` (CHECK 0–4), audit, RowVersion. Index `(Connection, Status, Id)` for the send step.
- `TransactionPaymentDetails` — §11.4. The `BankStatementLines` columns — §11.9.

The target of an `OutgoingPayments` row is one of three nullable columns, and `CK_OutgoingPayments_Target` requires exactly the one of its `Kind`:

| Kind | Column | Script | Notes |
| --- | --- | --- | --- |
| 0 `Withdrawal` | `WithdrawalId` | `0043` | NULL since `0044` |
| 1 `ReceiptReturn` | `ReturnOfLineId` | `0044` | FK `(TenantId, ReturnOfLineId)` → `BankStatementLines` RESTRICT. Unique filtered `UX_OutgoingPayments_ReturnOfLineId_Open` on `ReturnOfLineId WHERE Kind = 1 AND Status IN (0, 1)`. [features/bank-returns.md](features/bank-returns.md) §6.1 |
| 2 `TradeSettlement` | `TradeSettlementId` | `0052` | FK → `TradeSettlements` RESTRICT. Filtered unique `WHERE Kind = 2 AND Status IN (0, 1)`. [features/trade-settlement.md](features/trade-settlement.md) §6.1 |

Reserved cash is computed from `Withdrawals`, not stored. No seed in the script.

### 11.12 Bank reconciliations (accepted)

Feature spec: [features/bank-reconciliation.md](features/bank-reconciliation.md) (accepted 2026-11-21) §6.1. Script `0045_bank_reconciliations.sql`:

- The database allows `SNAPSHOT` isolation (`ALTER DATABASE CURRENT SET ALLOW_SNAPSHOT_ISOLATION ON`); only the reconciliation read uses it. Existing reads keep `READ COMMITTED`.
- `BankReconciliations` — one stored run: TenantId, PublicId (unique), ClientMoneyAccountId (FK RESTRICT), Currency, `Trigger int` (CHECK 0–1), RanAt, `RanByUserId` (FK `(TenantId, RanByUserId)` → `Users`; null iff `Trigger = 0`), `Status int` (CHECK 0–2), `BankBalance`, `BalanceAt`, `OpeningBalance`, `StatementLinesTotal`, `Difference` (all null iff `Status = 2`), `CustodialCash`, counts and totals per class, `ReservedCash`, payments in flight, feed status, `OpenSettlementsCount int NOT NULL` and `OpenSettlementsAmount decimal(18,4) NOT NULL` (`0052`, default 0 for existing rows); audit, written once. Unique `(TenantId, Id)`. Indexes `(TenantId, ClientMoneyAccountId, RanAt DESC)` and `(TenantId, RanAt DESC)`.
- `BankReconciliationItems` — `(TenantId, ReconciliationId)` FK → `BankReconciliations`, `Position` (unique with the run), `Kind int`, `Class int` (CHECK 0–2), signed `Amount decimal(18,4)`, `Count`; the line snapshot (`StatementLineId` FK `(TenantId, StatementLineId)` → `BankStatementLines`; `Direction`, `LineStatus`, `UnmatchedReason`, `ValueDate`, `Note`); `OtherClientMoneyAccountId` (FK, set iff `Kind = 11`).

CHECKs of `BankReconciliationItems` as they are now:

| CHECK | Rule | Widened by |
| --- | --- | --- |
| `CK_BankReconciliationItems_Kind` | 0–21 | `0048` (14), `0052` (18), `0054` (19), `0057` (21) |
| `CK_BankReconciliationItems_Line` | The line snapshot is set iff `Kind IN (2, 3, 4, 6, 12, 19)` | `0048` (12), `0054` (19) |

No back-fill. A run and its items are never updated or deleted; no purge.

### 11.13 Account closures (accepted)

Feature spec: [features/account-closure.md](features/account-closure.md) (accepted 2026-11-22) §6. Script `0046_account_closures.sql`:

- `AccountClosures` — TenantId, PublicId (unique), `(TenantId, AccountId)` FK → `Accounts`, `Status int` (CHECK 0–2), `CancelReason int NULL` (CHECK 0–3, set iff `Status = 2`), `Memo nvarchar(200)`, `RequestedByUserId` (FK `(TenantId, RequestedByUserId)` → `Users`), `RequestedAt`, `Currency char(3)`, `CashBalanceAtRequest` and `PayoutAmount` (`decimal(18,4)`, CHECK `≥ 0`), `NominatedBankAccountId` and `WithdrawalId` (FKs to `NominatedBankAccounts` and `Withdrawals`, both set iff `PayoutAmount > 0`), `WriteOffAmount decimal(18,4) NULL` (CHECK `> 0`) with `WriteOffTransactionId` (FK → `Transactions`, set together), `CompletedAt` (set iff `Status = 1`), `EndedAt` (set iff `Status = 2`), audit, `RowVersion`. All FKs RESTRICT. Unique filtered `UX_AccountClosures_InProgress` on `(TenantId, AccountId) WHERE Status = 0`; unique filtered `UX_AccountClosures_Withdrawal` on `WithdrawalId WHERE WithdrawalId IS NOT NULL`; index `(TenantId, Status, RequestedAt DESC)`.

No back-fill: Accounts closed before the script have no closure.

Script `0072_advisory_fee_at_closure.sql` ([features/advisory-fee-at-closure.md](features/advisory-fee-at-closure.md), accepted 2026-12-02, §6.1) adds `AdvisoryFeeCollected` and `AdvisoryFeeWaived` — `decimal(18,4) NOT NULL DEFAULT 0`, each CHECK `≥ 0`, and CHECK `AdvisoryFeeWaived = 0 OR PayoutAmount = 0`. Every closure before it reads `0` for both.

### 11.14 Tax profiles and interest (accepted)

Feature spec: [features/interest-run.md](features/interest-run.md) (accepted 2026-11-22) §6. Scripts `0047_customer_tax_profiles.sql` and `0048_interest.sql`:

- `CustomerTaxProfiles` (`0047`) — PK `UserId` (the Customer), `TenantId`, `TaxResidency int` (CHECK 0–1), `IrdNumberHeld bit`, `RwtRatePercent decimal(5,2) NULL` (CHECK `IN (10.5, 17.5, 30, 33, 39)`; CHECK null unless `TaxResidency = 0 AND IrdNumberHeld = 1`), `UpdatedByUserId`, `UpdatedAt`, audit, `RowVersion`. FKs `(TenantId, UserId)` and `(TenantId, UpdatedByUserId)` → `Users (TenantId, Id)` RESTRICT. No back-fill: a Customer without a row is "not provided". Script `0112` adds `IrdNumber char(9) NULL`, `IrdNumberStoredByUserId` and `IrdNumberStoredAt` (§11.54; accepted 2026-12-28, landed 2026-12-28).
- `InterestRateSchedules` — `Id`, `PublicId` (unique), `TenantId`, `Currency char(3)` (FK `Currencies`), `EffectiveFrom date`, audit, `RowVersion`. UQ `(TenantId, Currency, EffectiveFrom)`, UQ `(TenantId, Id)`.
- `InterestRateBands` — `TenantId`, `InterestRateScheduleId` (tenant composite FK), `FromAmount decimal(18,4)` (CHECK `≥ 0`), `RatePercent decimal(7,4)` (CHECK 0–100). UQ `(InterestRateScheduleId, FromAmount)`.
- `InterestAccruals` — `Id bigint`, `TenantId`, `AccountId`, `AccrualDate date`, `Balance decimal(18,4)` (CHECK `> 0`), `InterestRateScheduleId`, `EffectiveRatePercent decimal(7,4)`, `Amount decimal(18,8)` (CHECK `> 0`), `PostedTransactionId NULL` (set once). Tenant composite FKs to `Accounts`, `InterestRateSchedules` and `Transactions`, RESTRICT. UQ `(AccountId, AccrualDate)`; filtered index `(AccountId, AccrualDate) WHERE PostedTransactionId IS NULL`; index `(PostedTransactionId)`. Rows are never deleted; the only update is the stamp.
- `InterestRuns` — `Id`, `PublicId` (unique, the source id of its Transactions), `TenantId`, `AsOfDate date`, `Trigger int` (CHECK 0–2), `RanByUserId NULL` (FK `Users (Id)`, not composite: a SystemAdmin has no tenant; null iff `Trigger = 0`), `AccountId NULL` (FK `(TenantId, AccountId)` → `Accounts`; set iff `Trigger = 2`), `StartedAt`, `CompletedAt NULL`, `AccountsProcessed`, `AccountsFailed`, `PostingCount`, audit. Index `(TenantId, StartedAt DESC)`. Never changed after it ends.
- `Accounts.InterestAccruedThrough` (§11.3); `TransactionTaxDetails`, `TransactionInterestDetails`, the cash leg role and the source kind (§11.4); `BankStatementLines.Kind` (§11.9); the reconciliation item kinds (§11.12).

No back-fill: no account was accrued before `0048`.

### 11.15 Corporate actions (accepted)

Feature spec: [features/corporate-actions.md](features/corporate-actions.md) (accepted 2026-11-22) §6.1. Script `0050_corporate_actions.sql`:

- `CorporateActionAnnouncements` — platform data, no `TenantId`. `Id`, `PublicId` (unique), `Connection nvarchar(50)`, `OutsideId nvarchar(100)`, `PartyActionId nvarchar(100)`, `Version int` (CHECK `≥ 1`), `PartyStatus int` (CHECK 0–2), `Symbol nvarchar(32)`, `Currency char(3)` (no FK: the party's text), `Kind int NULL` (CHECK 0–2), `RatioNew`, `RatioHeld int` (CHECK `≥ 1`), `ExDate date`, `RecordDate`, `PaymentDate date NULL`, `ReceivedAt`, `Status int` (CHECK 0–2), `SkipReason int NULL` (CHECK 0–4, set iff `Status = 2`), `ProcessedAt NULL`, `RowVersion`. UQ `(Connection, OutsideId)`; index `(Connection, Status, ReceivedAt)`.
- `CorporateActions` — `Id`, `PublicId` (unique, the source id of its Transactions), `TenantId`, `InstrumentId` (tenant composite FK, immutable), `Kind int` (CHECK 0–2), `RatioNew`, `RatioHeld int` (CHECK 1–10000), `ExDate date`, `RecordDate`, `PaymentDate date NULL`, `Origin int` (CHECK 0–1), `Connection`, `PartyActionId`, `FeedVersion` (set iff `Origin = 1`), `Status int` (CHECK 0–3), `Memo nvarchar(200) NULL`, `EffectiveAt` (set iff `Status IN (1, 2)`), `EffectiveByUserId NULL`, `AppliedAt` (set iff `Status = 2`), `CancelledAt` (set iff `Status = 3`), `CancelledByUserId NULL`, `CancelNote nvarchar(200) NULL`, audit, `RowVersion`. Filtered UQ `(InstrumentId, Connection, PartyActionId) WHERE Origin = 1`; filtered UQ `(InstrumentId, Kind, ExDate) WHERE Origin = 0 AND Status <> 3`; index `(TenantId, ExDate DESC)`; index `(Status, EffectiveAt)`.
- `CorporateActionEntitlements` — `Id bigint`, `TenantId`, `CorporateActionId`, `AccountId` (tenant composite FKs), `Status int` (CHECK 0–2), `Reason int NULL` (CHECK 0–1, set iff `Status = 2`), `QuantityBefore`, `QuantityAfter decimal(18,8) NULL` and `TransactionId NULL` (set iff `Status = 1`), `PostedAt NULL`, `RowVersion`. UQ `(CorporateActionId, AccountId)`; since script `0105` UQ `(TenantId, Id)`; filtered index `WHERE Status = 0`.
- `TransactionCorporateActionDetails` and the source kind (§11.4); `MarketDataFeeds` Kind 0–1 and LastFailure 0–5 (§14.3).

No back-fill: no corporate action exists before `0050`.

Dividends ([features/dividends.md](features/dividends.md) §6.1, script `0057_dividends.sql`) changed the three tables:

- `CorporateActions` and `CorporateActionAnnouncements` have nullable ratios, `Kind` 0–3 and the five term columns (`AmountPerShare`, `TaxSource`, `ImputationCreditPerShare`, `ForeignTaxRatePercent`, `ReinvestmentPrice`); a dividend has terms and no ratio, any other kind a ratio and no terms.
- `CorporateActions` also has the receipt (`ReceiptLineId`, filtered unique; `ReceivedAmount`), `PaidAt` and the election columns (status, quantity, safekeeping account, attempts, reason, shares movement and quantity, release).
- `CorporateActionEntitlements` has `EntitledQuantity`, `GrossAmount`, `ImputationCredit`, `ForeignTax`, `Reinvests`, `ParticipatingQuantity`, `ReinvestedQuantity`, `NetAmount`, `NetCurrency`, `Reason` 0–2, and a `Posted` CHECK that takes either both quantities or the dividend's net.
- `TransactionDividendDetails` (§11.4), `Accounts.ReinvestDividends` (§11.3) and `BankStatementLines.CorporateActionId` (§11.9).

The receipt of a fund account's entitlement (§11.46; accepted and landed 2026-12-25; script `0104`). `CorporateActionEntitlements` gains `ReceiptLineId int NULL` and `ReceivedAmount decimal(18,4) NULL`: FK `(TenantId, ReceiptLineId)` → `BankStatementLines` RESTRICT; unique filtered `(ReceiptLineId) WHERE ReceiptLineId IS NOT NULL`; CHECK both set or both null. They are set only on the entitlement of a fund account, by a line of the fund bank account. The receipt columns of `CorporateActions` stay the receipt of the Customers' pool. No back-fill.

The end of a dividend ([features/dividends.md](features/dividends.md) §6.3; script `0115`). `CorporateActions` gains `EndReason nvarchar(200) NULL`, `EndProposedByUserId int NULL`, `EndProposedAt datetimeoffset NULL`, `EndedByUserId int NULL`, `EndedAt datetimeoffset NULL`: FKs `(TenantId, EndProposedByUserId)` and `(TenantId, EndedByUserId)` → `Users` RESTRICT; `CK_CorporateActions_End` (only on a dividend, the proposal whole, the end only with a proposal and by another person). `CK_CorporateActions_EffectiveAt` lets a `Cancelled` row keep `EffectiveAt` if and only if it was ended. On `CorporateActionEntitlements` `Reason` is 0–3, and 3 (`Ended`) only on an entitlement of a dividend with no receipt.

### 11.16 Orders and execution reports (accepted)

Feature spec: [features/orders.md](features/orders.md) (accepted 2026-11-23) §6.1. Script `0051_orders.sql`:

- `Orders` — `Id`, `PublicId` (unique; the client order id and the source id of its Transactions), `TenantId`, `AccountId`, `InstrumentId` (tenant composite FKs, immutable), `Side int` (CHECK 0–1), `Type int`, `TimeInForce int` (CHECK `= 0` each), `Quantity decimal(18,8)` (CHECK `> 0`), `Currency char(3)`, `ReferencePrice`, `PriceLimit decimal(18,8)` (CHECK `> 0`), `ReferencePriceDate date`, `TradeFeeScheduleId NULL` (tenant composite FK), `Connection nvarchar(50)`, `Status int` (CHECK 0–6), `FilledQuantity decimal(18,8)` (CHECK `≥ 0` and `≤ Quantity`), `PostedGross`, `FeeCharged decimal(18,4)`, `ReservedCash decimal(18,4)`, `ReservedQuantity decimal(18,8)` (CHECK `≥ 0` each), `Memo nvarchar(200) NULL`, `PlacedByUserId`, `PlacedAt`, `Attempts`, `LastAttemptAt NULL`, `AcceptedAt NULL`, `LastFailure int NULL` (CHECK 0–4), `BrokerOrderId nvarchar(100) NULL`, `RejectReason int NULL` (CHECK 0–3, set iff `Status = 5`), `CancelRequestedAt`, `CancelRequestedByUserId`, `CancelNote nvarchar(200)`, `CancelAnsweredAt` (all NULL; the person is `NULL` for the platform's request), `ClosedAt` (set iff `Status IN (3, 4, 5, 6)`), `CloseReason nvarchar(140) NULL`, audit, `RowVersion`. UQ `(TenantId, Id)`; index `(TenantId, PlacedAt DESC)`; index `(AccountId, Status)`; filtered index `(Connection, Id) WHERE Status IN (0, 1, 2)`.
- `OrderFills` — `Id bigint`, `PublicId` (unique), `TenantId`, `OrderId` (tenant composite FK), `ExecutionReportId` (FK, unique: one fill per report), `Quantity`, `Price decimal(18,8)` (CHECK `> 0` each), `TradeDate`, `SettlementDate date`, `BrokerReference nvarchar(50) NULL`, `Status int` (CHECK 0–1), `HoldReason int NULL` (CHECK 0–3, `NULL` when `Status = 1`), `TransactionId NULL` (tenant composite FK) and `NetCash decimal(18,4) NULL` (set iff `Status = 1`), `PostedAt NULL`, `SettledAt`, `SettledDate` (both or neither), `RowVersion`. Index `(OrderId)`; filtered index `WHERE Status = 0`; filtered index `(TenantId, OrderId) WHERE Status = 1 AND SettledAt IS NULL`.
- `ExecutionReports` — platform data, no `TenantId`. `Id bigint`, `PublicId` (unique), `Connection nvarchar(50)`, `OutsideId nvarchar(100)`, `Kind int NULL` (CHECK 0–3), `ClientOrderId`, `BrokerOrderId nvarchar(100) NULL`, `Quantity`, `Price decimal(18,8) NULL`, `TradeDate`, `SettlementDate`, `SettledDate date NULL`, `ContractNote nvarchar(50) NULL`, `FillOutsideId nvarchar(100) NULL`, `Reason nvarchar(140) NULL`, `ReceivedAt`, `Status int` (CHECK 0–2), `SkipReason int NULL` (CHECK 0–4, set iff `Status = 2`), `ProcessedAt NULL`, `RowVersion`. UQ `(Connection, OutsideId)`; index `(Connection, Status, ReceivedAt)`.
- `BrokerFeeds` — platform data. `Connection nvarchar(50)` (PK), `Cursor nvarchar(500) NULL`, `LastSucceededAt NULL`, `LastFailedAt NULL`, `LastFailure int NULL` (CHECK 0–5), `RowVersion`. One row per broker connection.
- `TransactionExecutionDetails` and the source kind (§11.4); `Tenants.BrokerConnection` (§6.5).

Reserved cash, reserved quantity, unsettled cash and withdrawable cash of an Account are sums over `Orders`, `OrderFills` and `Withdrawals`; no column on `Accounts` or `Holdings` stores them. No back-fill: no order exists before `0051`.

Columns added after `0051`. No back-fill; existing orders have none of them:

| Table | Script | Columns |
| --- | --- | --- |
| `Orders` | `0052` | `ClientMoneyAccountId` and `SettlementAccountNumber` (both or neither). [features/trade-settlement.md](features/trade-settlement.md) §6.1 |
| `OrderFills` | `0052` | The broker settlement id, the trade settlement and the break columns; `Status` CHECK 0–2; the `TransactionId` CHECK replaced |
| `ExecutionReports` | `0052` | The five settlement fields; `Kind` CHECK 0–5; `SkipReason` CHECK 0–7 |
| `Orders` | `0053` | `RebalanceId int NULL`: FK `(TenantId, RebalanceId)` → `Rebalances` RESTRICT; filtered index `WHERE RebalanceId IS NOT NULL`. [features/rebalances.md](features/rebalances.md) §6 |
| `Orders` | `0055` | `SafekeepingAccountId int NULL` and `SafekeepingAccountNumber nvarchar(34) NULL` (CHECK both or neither; FK `(TenantId, SafekeepingAccountId)` → `SafekeepingAccounts` RESTRICT). [features/in-kind-transfers.md](features/in-kind-transfers.md) §6.1 |
| `OrderFills` | `0055` | `UQ_OrderFills_TenantId_Id` |

### 11.17 Trade settlements (accepted)

Feature spec: [features/trade-settlement.md](features/trade-settlement.md) (accepted 2026-11-23) §6.1. Script `0052_trade_settlement.sql`:

- `TradeSettlements` — `Id`, `PublicId` (unique), `TenantId`, `ClientMoneyAccountId` (tenant composite FK), `Connection nvarchar(50)`, `BrokerSettlementId nvarchar(100)`, `Currency`, `SettledDate`, the platform's `FillCount` and `NetAmount decimal(18,4)`, the broker's `BrokerFillCount`, `BrokerNetAmount` and `BrokerSettlementAccount nvarchar(34)`, `ExecutionReportId` (FK), `Status int` (CHECK 0–5), `Failure int NULL` (CHECK 0–2, set iff `Status = 3`), `FailureDetail nvarchar(140) NULL`, `CompletedAt` (set iff `Status = 2`), set aside by, at and note (all set iff `Status = 5`), audit columns, `RowVersion`. Unique `(Connection, BrokerSettlementId, ClientMoneyAccountId)`; index `(TenantId, Status, Id DESC)`.

A trade settlement writes no Transaction. No back-fill.

### 11.18 Rebalances (accepted)

Feature spec: [features/rebalances.md](features/rebalances.md) (accepted 2026-11-23) §6. Script `0053_rebalances.sql`:

- `Rebalances` — `Id`, `PublicId` (unique; the `handle` of the 202 body), `TenantId`, `AccountId`, `PortfolioId`, `AssignmentId` (tenant composite FKs, RESTRICT), `Trigger` (CHECK 0–3), `Status` (CHECK 0–7), `BaseCurrency char(3)`, `TotalValue` and `Cash decimal(18,4) NULL` (`NULL` on a `Failed` rebalance), `MinimumTrade decimal(18,4)`, `CashResidualPercent decimal(5,2)`, `Connection nvarchar(50) NULL`, `Waves`, `BuyWaves` (CHECK `BuyWaves <= 2 AND BuyWaves <= Waves`), `FailureCode nvarchar(50)` and `FailureMessage nvarchar(500)` (both set iff `Status IN (4, 7)`), proposed by and at, `ExpiresAt`, confirmed by and at (both or neither; required when `Status IN (1, 2, 3, 4)`), cancel requested at, by and note, `CancelReason` (CHECK 0–2, set iff `Status = 5`), `FollowUp bit`, `EndedAt` (set iff `Status >= 3`), audit columns, `RowVersion`. The three user columns have tenant composite FKs to `Users`. Filtered unique `(AccountId) WHERE Status IN (0, 1, 2)`; index `(TenantId, ProposedAt DESC)`; index `(PortfolioId, Status)`; filtered index `(Connection, Id) WHERE Status IN (1, 2)`.
- `RebalanceTargets` — `Id`, `TenantId`, `RebalanceId`, `InstrumentId` (tenant composite FKs), `TargetWeight decimal(5,2)`, `SortOrder`. Unique `(RebalanceId, InstrumentId)`.
- `RebalanceLines` — `Id`, `TenantId`, `RebalanceId`, `InstrumentId` (tenant composite FKs), `Quantity decimal(18,8)`, `Weight decimal(5,2)`, `TargetWeight decimal(5,2) NULL`, `Side int NULL` (CHECK 0–1), `TradeQuantity decimal(18,8) NULL`, `ReferencePrice decimal(18,8) NULL`, `ReferencePriceDate date NULL`, `EstimatedGross` and `EstimatedFee decimal(18,4) NULL` (the five trade columns set iff `Side` is set), `Currency char(3)`. Unique `(RebalanceId, InstrumentId)`.

A rebalance writes no Transaction. No back-fill: no rebalance is created for a run before `0053`, and existing Transactions keep source `Rebalance`. No simulator script.

### 11.19 Migration batches (accepted)

Feature spec: [features/migration-batches.md](features/migration-batches.md) (accepted 2026-11-24) §6. Script `0054_migration_batches.sql`:

- `MigrationBatches` — `Id`, `PublicId` (unique), `TenantId`, `Status` (CHECK 0–3), `Name` and `PreviousProvider nvarchar(100)`, `AsOfDate date`, `ControlAccountCount int` (CHECK `≥ 0`), submitted by and at (both set when `Status` is 1 or 2, both null when 0), returned by, at and note (all or none), posted by and at (set iff `Status = 2`, poster ≠ submitter), cancelled by, at and note (set iff `Status = 3`), audit columns, `RowVersion`. The user columns have tenant composite FKs to `Users`. Unique `(TenantId, Id)`; index `(TenantId, Status, Created DESC)`.
- `MigrationBatchControlTotals` — `Id`, `TenantId`, `MigrationBatchId` (CASCADE), `Kind` (CHECK 0–2: `Cash`, `Quantity`, `Cost`), `Currency char(3) NULL`, `InstrumentId int NULL` (currency for kinds 0 and 2, instrument for kind 1), `Amount decimal(26,8)` (CHECK `≥ 0`). Unique `(MigrationBatchId, Kind, Currency, InstrumentId)`.
- `MigrationBatchEntries` — `Id`, `TenantId`, `MigrationBatchId` (CASCADE), `Position`, `AccountId`, `ExternalReference nvarchar(100) NULL`, `CashAmount decimal(18,4) NULL` (CHECK `> 0`), `OpeningTransactionId` and `OpeningHoldingsTransactionId int NULL` (FKs to `Transactions`). Unique `(MigrationBatchId, AccountId)` and `(MigrationBatchId, Position)`; index `(TenantId, AccountId)`.
- `MigrationBatchHoldings` — `Id`, `TenantId`, `MigrationBatchEntryId` (CASCADE), `InstrumentId`, `Quantity decimal(18,8)` (CHECK `> 0`), `Cost decimal(18,4)` (CHECK `≥ 0`). Unique `(MigrationBatchEntryId, InstrumentId)`.

The rule "at least cash or one holding" spans two tables and is held by the aggregate. No back-fill. No simulator script.

### 11.20 Safekeeping accounts, custody movements, in-kind transfers and custodian reconciliations (accepted)

Feature spec: [features/in-kind-transfers.md](features/in-kind-transfers.md) (accepted 2026-11-24) §6. Script `0055_custodian.sql`:

- `SafekeepingAccounts` — `Id`, `PublicId` (unique), `TenantId`, `Currency char(3)`, `CustodianName nvarchar(100)`, `AccountName nvarchar(140)`, `AccountNumber nvarchar(34)`, `CustodianConnection nvarchar(50)`, `IsActive`, audit, `RowVersion`. Unique `(TenantId, Id)`; filtered unique `(TenantId, Currency) WHERE IsActive = 1` and `(AccountNumber) WHERE IsActive = 1`. With `0104` (§11.46; accepted and landed 2026-12-25): `ManagedFundId int NULL`, FK `(TenantId, ManagedFundId)` → `ManagedFunds (TenantId, Id)` RESTRICT; a row with a fund is a fund safekeeping account. The filtered unique index on `(TenantId, Currency)` is replaced by the same index with `AND ManagedFundId IS NULL`, and a new unique filtered `(ManagedFundId, Currency) WHERE IsActive = 1 AND ManagedFundId IS NOT NULL` is added. The unique index on the active account number stays, over both kinds. No back-fill.
- `CustodianFeedCursors` — `SafekeepingAccountId` (PK), `TenantId`, `Cursor nvarchar(500) NULL`, `LastSucceededAt`, `LastFailedAt`, `PositionsAt`, `LastFailure int NULL` (CHECK 0–6), `RowVersion`.
- `CustodianPositions` — `Id`, `TenantId`, `SafekeepingAccountId`, `Symbol nvarchar(32)`, `Quantity decimal(18,8)`. Unique `(SafekeepingAccountId, Symbol)`.
- `CustodyMovements` — the custodian's inbound records; unique `(Connection, OutsideId)`; status, match method and unmatched reason with CHECKs that tie each method to its links; filtered unique `(OrderFillId)` where set.
- `InKindTransfers` — the instructions; CHECKs: cost iff `In`, no acquired on for `Out`, the decision maker is not the requester on an approve or reject, a safekeeping account from the approval on, a failure reason iff `Failed`, set aside iff `SetAside`, a Transaction and a completion time iff `Completed`.

Script `0056_custodian_reconciliations.sql`:

- `CustodianReconciliations` — `Id`, `PublicId`, `TenantId`, `SafekeepingAccountId`, `Currency`, `Trigger` (CHECK 0–1), `RanAt`, `RanByUserId` (null iff `Scheduled`), `Status` (CHECK 0–2), `PositionsAt` (null iff `NoPositions`), the line counts, `TransfersInFlight`, `FillsNotDelivered`, the feed status, audit.
- `CustodianReconciliationLines` — `Id`, `TenantId`, `ReconciliationId`, `Position`, `Symbol`, `InstrumentId NULL`, the quantities and the five components (`decimal(26,8)`), `Class` (CHECK 0–2). CHECKs: `Difference = CustodianQuantity − PlatformQuantity`; the five components add up to `Difference`.

No back-fill.

### 11.21 Adjustment requests (accepted)

Feature spec: [features/adjustment-review.md](features/adjustment-review.md) (accepted 2026-11-25) §6. Script `0058_adjustment_requests.sql`:

- `AdjustmentRequests` — `Id`, `PublicId` (unique), `TenantId`, `AccountId`, `Reason` (CHECK 0–3), `Memo nvarchar(200)`, `Reference nvarchar(100) NULL`, `CashAmount decimal(18,4) NULL`, `InstrumentId NULL`, `QuantityChange decimal(18,8) NULL`, `CostChange decimal(18,4) NULL`, `Status` (CHECK 0–3), `RequestedByUserId`, `RequestedAt`, `DecisionAction NULL` (CHECK 1–3), `DecisionByUserId NULL`, `DecisionAt NULL`, `DecisionNote nvarchar(200) NULL`, `TransactionId NULL`, audit, `RowVersion`. Unique `(TenantId, Id)`. FKs with `TenantId` to `Accounts`, `Instruments`, `Transactions` and `Users` (twice), RESTRICT. CHECKs: a cash amount or an instrument, the amount not 0; the instrument and its two changes all null or all set, not both changes 0; a decision exactly when `Status` is not 0, with `DecisionAction = Status`; a Transaction exactly when `Status = 1`; the decision maker is not the requester on an approve or reject. Index `(TenantId, RequestedAt DESC)`; index `(AccountId, Status)`; filtered unique `(TransactionId) WHERE TransactionId IS NOT NULL`.

No back-fill.

### 11.22 Stored valuations and valuation runs (accepted)

Feature spec: [features/valuation-run.md](features/valuation-run.md) (accepted 2026-11-26) §6. Script `0059_stored_valuations.sql`:

- `ValuationRuns` — `Id`, `PublicId` (unique), `TenantId`, `ThroughDate date`, `Trigger` (CHECK 0–1), `RanByUserId NULL` (null iff `Trigger = 0`; FK → `Users (Id)`, no composite key because a SystemAdmin has no tenant), `StartedAt`, `CompletedAt NULL`, `AccountsProcessed`, `AccountsFailed`, `DaysValued`, `DaysIncomplete` (CHECK ≥ 0, `DaysIncomplete ≤ DaysValued`), audit. Unique `(TenantId, Id)`. Index `(TenantId, StartedAt DESC)`.
- `StoredValuations` — `Id bigint`, `TenantId`, `AccountId`, `ValuationDate date`, `Currency char(3)`, `Cash`, `HoldingsValue`, `Total` (`decimal(18,4)`; CHECK `Total = Cash + HoldingsValue`), `Complete bit`, `UnvaluedCount` (CHECK complete iff the count is 0), `ValuationRunId`, `ValuedAt`. No audit columns. Unique `(AccountId, ValuationDate)` and `(TenantId, Id)`. FKs with `TenantId` to `Accounts` and `ValuationRuns`; `Currency` → `Currencies`; RESTRICT. Index `(TenantId, ValuationDate)` INCLUDE `(AccountId, Currency, Total, Complete)` for funds under management of a past day.
- `StoredValuationLines` — `Id bigint`, `TenantId`, `StoredValuationId`, `InstrumentId`, `Quantity`, `LedgerQuantity` (`decimal(18,8)`), `Status` (CHECK 0–6), `PriceAmount decimal(18,8)`, `PriceCurrency char(3)`, `PriceDate date`, `PriceSource nvarchar(50)` (all four set or all null), `MarketValue decimal(18,4) NULL`, `FxRate decimal(18,8)`, `FxDate date`, `FxSource nvarchar(50)` (all three set or all null), `Value decimal(18,4) NULL` (set iff `Status = 0`); from script `0066`, `CostStatus int` (CHECK 0–2, default 2 `NotRecorded` for the rows that exist), `Cost decimal(18,4) NULL` (`≥ 0`), `CostCurrency char(3) NULL`, `AverageCost decimal(18,8) NULL` (the three set iff `CostStatus = 0`), `UnrealisedGain decimal(18,4) NULL` (set iff `Cost` and `MarketValue` are, and then `MarketValue − Cost`) ([features/cost-on-a-past-day.md](features/cost-on-a-past-day.md) §6.1). Unique `(StoredValuationId, InstrumentId)`. FKs with `TenantId` to `StoredValuations` and `Instruments`; `PriceCurrency` and `CostCurrency` → `Currencies`; RESTRICT.

Since script `0105_fund_valuations.sql` `ValuationRuns` also has `FundsProcessed`, `FundsFailed`, `FundsWaiting`, `FundDaysValued` and `FundDaysIncomplete`, each `int NOT NULL DEFAULT 0`, CHECK each `≥ 0` and CHECK `FundDaysIncomplete ≤ FundDaysValued` (§11.47), and since `0106_fund_units.sql` `AccountsWaiting`, `UnitPricesPublished` and `UnitPricesHeld`, each `int NOT NULL DEFAULT 0`, CHECK each `≥ 0` (§11.48; accepted 2026-12-25, landed 2026-12-26).

No back-fill: `ValuedThrough` starts null and the first run values the past. No row is updated or deleted by the platform. Since script `0069_closed_day_valuations.sql` ([features/closed-day-valuations.md](features/closed-day-valuations.md), accepted 2026-11-30) a row can be of an External account, for a closed day of its Tenant; no table changes shape.

### 11.23 Ledger replays (accepted)

Feature spec: [features/ledger-replay.md](features/ledger-replay.md) (accepted 2026-11-29) §6, [ADR 0022](adr/0022-derived-cost-restated-in-place.md). Script `0064_ledger_replays.sql`:

- `LedgerReplays` — `Id`, `PublicId` (unique), `TenantId`, `AccountId`, `InstrumentId` (tenant composite FKs to `Accounts` and `Instruments`; `UNIQUE (TenantId, Id)`), `Cause` (CHECK 0–0, widened to 0–2 by `0065`), `RanByUserId NULL` (not null when `Cause = 0`; FK → `Users (Id)`, no composite key because a SystemAdmin has no tenant), `ReplayedAt`, `Quantity decimal(18,8)` (CHECK `≥ 0`), `CostCurrency char(3)` (FK → `Currencies`), `CostBefore`, `CostAfter` (`decimal(18,4)`; CHECK `CostAfter ≥ 0` and `Quantity > 0 OR CostAfter = 0`), `ProjectionQuantityBefore NULL`, `ProjectionCostBefore NULL` (both set or both null), `RestatedLegs` (CHECK `≥ 0`), audit columns. No `RowVersion`. Indexes `(TenantId, ReplayedAt DESC)` and `(AccountId, InstrumentId, ReplayedAt DESC)`. Script `0065_ledger_replay_causes.sql` ([features/backdated-entries.md](features/backdated-entries.md) §6.1, accepted 2026-11-29) adds `CauseTransactionId int NULL` (tenant composite FK `(TenantId, CauseTransactionId)` → `Transactions (TenantId, Id)`; filtered index `(CauseTransactionId)` where it is set), widens `Cause` to 0–2 (`Repair`, `Entry`, `Reversal`), requires `RanByUserId` when `Cause` is 0 or 1, and adds `CK_LedgerReplays_CauseTransaction`: `CauseTransactionId` is null when `Cause = 0` and not null when it is 1 or 2. No back-fill. Script `0068_flow_ledger_replays.sql` ([features/outside-date-booking.md](features/outside-date-booking.md) §6.1, accepted 2026-11-30) changes `CK_LedgerReplays_RanBy` to `[Cause] <> 0 OR [RanByUserId] IS NOT NULL`: only a `Repair` must name a person; an `Entry` of a flow has none.
- `LedgerReplayLegs` — `Id bigint`, `TenantId`, `LedgerReplayId`, `TransactionId` (tenant composite FKs to `LedgerReplays` and `Transactions`), `CostBefore`, `CostAfter` (`decimal(18,4)`; CHECK `CostAfter ≤ 0` and `CostBefore <> CostAfter`). Unique `(LedgerReplayId, TransactionId)`; index `(TransactionId)`. No audit columns, `PublicId` or `RowVersion`.

All FKs RESTRICT. No back-fill. No row of either table is updated or deleted by the platform. `TransactionSecurityLegs`, `Holdings` and `Transactions` get no column, constraint, index or trigger.

### 11.24 Period close (accepted)

Feature spec: [features/period-close.md](features/period-close.md) (accepted 2026-11-30) §6. Script `0067_period_close.sql`:

- `Tenants.ClosedThrough date NULL` (§6.5).
- `CloseDateChanges` — `Id`, `PublicId` (unique), `TenantId` (FK → `Tenants`; `UNIQUE (TenantId, Id)`), `Kind` (CHECK 0–1: `Close`, `Reopen`), `ClosedThroughBefore date NULL`, `ClosedThroughAfter date NULL`, `Note nvarchar(200) NULL`, `ChangedByUserId` (tenant composite FK → `Users (TenantId, Id)`), `ChangedAt`, audit. A `Close` has a date after, and a date before that is null or earlier; a `Reopen` has a date before, a date after that is null or earlier, and a note. Index `(TenantId, ChangedAt DESC)`.
- `OrderFills`: `CK_OrderFills_BreakHoldReason` becomes `BETWEEN 0 AND 3` (`PeriodClosed`).

All FKs RESTRICT. No back-fill: every Tenant starts with no close date. No row of `CloseDateChanges` is updated or deleted. `Transactions` and its legs get no column, constraint or trigger: the guard is in the handlers.

### 11.25 Advisory fee schedules, accruals, runs and charges (accepted)

Feature spec: [features/advisory-fee-accrual.md](features/advisory-fee-accrual.md) (accepted 2026-12-01) §6. Script `0070_advisory_fee_accruals.sql`:

- `AdvisoryFeeSchedules` — `Id`, `PublicId` (unique), `TenantId`, `Currency char(3)` (FK `Currencies`), `EffectiveFrom date`, audit, `RowVersion`. UQ `(TenantId, Currency, EffectiveFrom)`, UQ `(TenantId, Id)`.
- `AdvisoryFeeBands` — `TenantId`, `AdvisoryFeeScheduleId` (tenant composite FK), `FromAmount decimal(18,4)` (CHECK `≥ 0`), `RatePercent decimal(7,4)` (CHECK 0–100). UQ `(AdvisoryFeeScheduleId, FromAmount)`.
- `AdvisoryFeeRuns` — `Id`, `PublicId` (unique), `TenantId`, `ThroughDate date`, `Trigger` (CHECK 0–1), `RanByUserId NULL` (null iff `Trigger = 0`; FK → `Users (Id)`, no composite key because a SystemAdmin has no tenant), `StartedAt`, `CompletedAt NULL`, `AccountsProcessed`, `AccountsFailed`, `DaysAccrued`, `DaysIncomplete` (CHECK ≥ 0, `DaysIncomplete ≤ DaysAccrued`), audit. UQ `(TenantId, Id)`. Index `(TenantId, StartedAt DESC)`.
- `AdvisoryFeeAccruals` — `Id bigint`, `TenantId`, `AccountId`, `AccrualDate date`, `StoredValuationId bigint`, `Value decimal(18,4)` (CHECK `> 0`), `Complete bit`, `AdvisoryFeeScheduleId`, `EffectiveRatePercent decimal(7,4)`, `Amount decimal(18,8)` (CHECK `> 0`), `AdvisoryFeeRunId`, `AccruedAt`. No audit columns. UQ `(AccountId, AccrualDate)`. Tenant composite FKs to `Accounts`, `StoredValuations`, `AdvisoryFeeSchedules` and `AdvisoryFeeRuns`, RESTRICT. Index `(AdvisoryFeeRunId)`.
- `Accounts.AdvisoryFeeAccruedThrough` (§11.3).

No back-fill: no schedule exists and no account was accrued before `0070`. No accrual row is updated or deleted by the platform.

Script `0071_advisory_fee_collection.sql` ([features/advisory-fee-collection.md](features/advisory-fee-collection.md), accepted 2026-12-02, §6.1):

- `AdvisoryFeeCharges` — `Id`, `PublicId` (unique), `TenantId`, `AccountId`, `AdvisoryFeeRunId`, `Currency char(3)`, `PeriodFrom date`, `PeriodTo date` (CHECK `PeriodFrom ≤ PeriodTo`), `Days` (CHECK `≥ 1`), `AverageValue decimal(18,4)`, `AccruedAmount decimal(18,8)`, `Amount decimal(18,4)` (each CHECK `> 0`), `CollectedAmount` and `WaivedAmount decimal(18,4)` (default 0, CHECK `≥ 0`, CHECK `CollectedAmount + WaivedAmount ≤ Amount`), `WaivedByUserId`, `WaivedAt`, `WaiveNote nvarchar(500)` (all null, or all set with `WaivedAmount > 0`), `ChargedAt`, audit, `RowVersion`. UQ `(TenantId, Id)`. Tenant composite FKs to `Accounts` and `AdvisoryFeeRuns`; FK `WaivedByUserId` → `Users (Id)`. Index `(TenantId, AccountId, PeriodTo)`.
- `AdvisoryFeeAccruals.AdvisoryFeeChargeId int NULL` — tenant composite FK to `AdvisoryFeeCharges`; index on it; filtered index `(AccountId, AccrualDate) WHERE AdvisoryFeeChargeId IS NULL`.
- `AdvisoryFeeRuns.ChargesCreated`, `CollectionsPosted` — `int NOT NULL DEFAULT 0`, CHECK `≥ 0`.
- `TransactionFeeDetails.AdvisoryFeeChargeId int NULL` — tenant composite FK to `AdvisoryFeeCharges`, index; `CK_TransactionFeeDetails_Kind` 0–1; CHECK: kind 1 has a charge and no trade fee schedule, any other kind no charge.
- `CK_Transactions_Type` 0–18, `CK_Transactions_SourceKind` 0–12 (with `CK_Transactions_SourcePublicId`), `CK_BankReconciliationItems_Kind` 0–22.

No back-fill: no charge exists before the first advisory fee run after the deploy.

Script `0072_advisory_fee_at_closure.sql` ([features/advisory-fee-at-closure.md](features/advisory-fee-at-closure.md), accepted 2026-12-02, §6.1):

- `AdvisoryFeeRuns.AccountId int NULL` — FK `(TenantId, AccountId)` → `Accounts`; `CK_AdvisoryFeeRuns_Trigger` 0–2 (`AccountClosure` = 2); CHECK an Account if and only if `Trigger = 2`. `CK_AdvisoryFeeRuns_RanBy` is unchanged: a closure run has a person.
- `AccountClosures.AdvisoryFeeCollected`, `AdvisoryFeeWaived` (§11.13).

No back-fill: every existing run gets `AccountId` `NULL` and every existing closure `0` for both amounts. No index is added.

### 11.26 Due diligence records (accepted 2026-12-12, landed 2026-12-12)

Feature spec: [features/due-diligence-records.md](features/due-diligence-records.md) §6. Script `0082_due_diligence_records.sql`:

- `DueDiligenceRecords` — `Id`, `TenantId`, `CustomerId` (unique; FK `(TenantId, CustomerId)` → `Users (TenantId, Id)`), `HolderKind int` (CHECK `= 0`), audit, `RowVersion`. UQ `(TenantId, Id)`. No PublicId: a record is reached through its Customer.
- `DueDiligenceSubmissions` — `Id`, `TenantId`, `RecordId` (tenant composite FK), `Number int` (CHECK `≥ 1`; UQ `(RecordId, Number)`), `Purpose nvarchar(1000) NULL`, `SourceOfFunds nvarchar(1000) NULL`, `ExpectedDepositsAmount decimal(18,4) NULL` (CHECK `≥ 0`) and `ExpectedDepositsCurrency char(3) NULL` (FK `Currencies`; both set or both null), `ExpectedActivity nvarchar(1000) NULL`, `UpdatedByUserId` (FK `(TenantId, UpdatedByUserId)` → `Users`), `UpdatedAt`, audit. UQ `(TenantId, Id)`.
- `DueDiligenceParties` — `Id`, `PublicId` (unique), `TenantId`, `RecordId` (tenant composite FK), `Kind int` (CHECK `= 0`), `Role int` (CHECK `= 0`), audit. UQ `(TenantId, Id)`. Unique filtered `(RecordId) WHERE Role = 0`.
- `DueDiligencePersonParticulars` — PK `(SubmissionId, PartyId)`, `TenantId`, tenant composite FKs to the submission and the party, `FirstName`, `MiddleNames`, `FamilyName` (each `nvarchar(100) NULL`; middle names only with a first name), `DateOfBirth date NULL` (CHECK `≥ 1900-01-01`), `AddressLine1` to `AddressLine4 nvarchar(100) NULL` (a later line only when the line before it is set), `AddressCountry char(2) NULL` (set iff `AddressLine1` is set; a code of the constant list `Countries`, no FK). Index `IX_DueDiligencePersonParticulars_PartyId`, for the FK to the party.

All FKs RESTRICT. No back-fill: a Customer without a row has no record. The CHECKs on `HolderKind`, `Kind` and `Role` allow one value each; the item that opens a reserved name widens its CHECK. The particulars are plain columns; nothing encrypts them in the application.

### 11.27 Evidence of identity (accepted 2026-12-13, landed 2026-12-14)

Feature spec: [features/due-diligence-evidence.md](features/due-diligence-evidence.md) §6. Script `0083_due_diligence_evidence.sql`:

- `DueDiligenceDocuments` — `Id`, `PublicId` (unique), `TenantId`, `PartyId` (tenant composite FK → `DueDiligenceParties`), `Type int` (CHECK 0 to 10), `Description nvarchar(200) NULL`, `IssuingCountry char(2) NULL` (a code of the constant list `Countries`, no FK), `Number nvarchar(50) NULL` and `NumberNormalized nvarchar(50) NULL` (both set or both null), `IssueDate date NULL`, `ExpiryDate date NULL` (not before `IssueDate`), `CertifierName nvarchar(200) NULL`, `CertifierCapacity nvarchar(100) NULL`, `CertifiedOn date NULL` (all three set or all null), `RecordedByUserId`, `RecordedAt`, `RemovedByUserId NULL`, `RemovedAt NULL` (both set or both null; a removed row has no number, description, date or certification), audit, `RowVersion`. UQ `(TenantId, Id)`. Index `(PartyId)`. Filtered index `(TenantId, Type, IssuingCountry, NumberNormalized) WHERE NumberNormalized IS NOT NULL`, for the same number under another Customer.
- `DueDiligenceDocumentFiles` — `Id`, `PublicId` (unique), `TenantId`, `DocumentId` (tenant composite FK), `ContentType varchar(20)` (CHECK one of `image/jpeg`, `image/png`, `application/pdf`), `SizeBytes int` (CHECK `> 0`), `Sha256 binary(32)`, `StorageKey varchar(80)` (unique), `UploadedByUserId`, `UploadedAt`, `RemovedByUserId NULL`, `RemovedAt NULL` (both set or both null), audit. UQ `(TenantId, Id)`. Index `(DocumentId)`. The bytes are not in the database.
- `DueDiligenceVerifications` — `Id`, `PublicId` (unique), `TenantId`, `PartyId` (tenant composite FK → `DueDiligenceParties`), `SubmissionId` (FK `(SubmissionId, PartyId)` → `DueDiligencePersonParticulars`), `Method int` (CHECK 0 to 3), `VerifiesName bit`, `VerifiesDateOfBirth bit` (at least one), `FirstName`, `MiddleNames`, `FamilyName` (each `nvarchar(100) NULL`; `FamilyName` set when `VerifiesName = 1`, all three null when it is 0), `DateOfBirth date NULL` (set iff `VerifiesDateOfBirth = 1`), `VerifiedOn date`, `Source nvarchar(200) NULL` (set iff `Method = 2`), `SourceReference nvarchar(100) NULL` (only when `Method = 2`), `Note nvarchar(1000) NULL` (set when `Method = 3`), `VerifiedByUserId`, `VerifiedByName nvarchar(200)`, `RecordedAt`, `WithdrawnByUserId NULL`, `WithdrawnAt NULL`, `WithdrawalReason nvarchar(1000) NULL` (all three set or all null), audit, `RowVersion`. UQ `(TenantId, Id)`. Index `(PartyId)`.
- `DueDiligenceVerificationDocuments` — PK `(VerificationId, DocumentId)`, `TenantId`, tenant composite FKs to the verification and the document. Index `(DocumentId)`, for "a verification rests on it".
- `DueDiligenceDocumentReads` — `Id`, `TenantId`, `DocumentId` (tenant composite FK), `FileId NULL` (tenant composite FK → `DueDiligenceDocumentFiles`), `Kind int` (CHECK 0 or 1; `FileId` set iff `Kind = 1`), `ReadByUserId`, `ReadAt`. UQ `(TenantId, Id)`. Index `(DocumentId, ReadAt)`. Rows are only inserted.

All FKs RESTRICT; every user column is a tenant composite FK to `Users`. No back-fill: no party has evidence. That a verification names only documents of its own party is held by the domain and the handler, not by the tables. The number of a document and the verified name are plain columns; nothing encrypts them in the application.

### 11.28 Due diligence decision, risk ratings and restrictions (accepted 2026-12-14, landed 2026-12-14)

Feature spec: [features/due-diligence-decision.md](features/due-diligence-decision.md) §6. Script `0084_due_diligence_decision.sql`:

- `DueDiligenceRecords` — gains `Status int` (CHECK 0 to 3: `InPreparation`, `Submitted`, `Approved`, `Declined`; 0 for every row that exists), `ChangeStatus int NULL` (0, 1 or 3, and only when `Status = 2`) and `StatusAt datetimeoffset` (the row's last change for every row that exists). `Status` and `StatusAt` have defaults (0 and the time of the insert). Index `(TenantId, Status)`.
- `DueDiligenceSubmissions` — gains `Status int` (CHECK 0 to 4, the four above and `Discarded`; 0 for every row that exists); `SubmittedByUserId`, `SubmittedByName nvarchar(200)`, `SubmittedAt` (all set when `Status` is 1, 2 or 3, all null otherwise); `ReturnedByUserId`, `ReturnedByName`, `ReturnedAt`, `ReturnNote nvarchar(1000)` (all set or all null); `DecidedByUserId`, `DecidedByName`, `DecidedAt`, `AdviserUserId`, `AdviserName` (set exactly when `Status` is 2 or 3), `DecisionNote nvarchar(1000) NULL` (set when `Status = 3`); `Level int` (CHECK `= 0`), `RiskRatingName nvarchar(50)`, `RiskRatingBand int` (CHECK 0 to 2), `RiskRatingReason nvarchar(1000)` (all set when `Status = 2`, all null otherwise); `DiscardedByUserId`, `DiscardedAt` (set exactly when `Status = 4`, and then `Number > 1`). Every user column is a tenant composite FK to `Users`. Unique filtered `(RecordId) WHERE Status IN (0, 1)`: one open submission per record.
- `DueDiligenceSubmissionVerifications` — PK `(SubmissionId, VerificationId)`, `TenantId`, tenant composite FKs to the submission and to `DueDiligenceVerifications`. Index `(VerificationId)`. What a submission rests on.
- `TenantRiskRatings` — PK `(TenantId, Position)` (CHECK `Position` 0 to 9), `Name nvarchar(50)` (UQ `(TenantId, Name)`), `Band int` (CHECK 0 to 2). FK `TenantId` → `Tenants`. Three rows for every Tenant that exists: `Low`, `Medium`, `High`.
- `CustomerRestrictions` — `Id`, `PublicId` (unique), `TenantId`, `CustomerId` (tenant composite FK → `Users`), `Reason nvarchar(1000)`, `SetByUserId`, `SetByName nvarchar(200)`, `SetAt`, `LiftedByUserId NULL`, `LiftedByName NULL`, `LiftedAt NULL`, `LiftNote nvarchar(1000) NULL` (all four set or all null), audit, `RowVersion`. UQ `(TenantId, Id)`. Unique filtered `(CustomerId) WHERE LiftedAt IS NULL`: one restriction in force. Index `(CustomerId, SetAt)`.
- `BankStatementLines` — `CK_BankStatementLines_UnmatchedReason` allows 15 (`CustomerRestricted`).

All FKs RESTRICT. No Customer gets a record and no record gets a decision from the script. A discarded submission keeps its rows in `DueDiligencePersonParticulars` with every value null. A risk rating has no id: an approval copies its name and its band, so a change of the list touches no decision.

### 11.29 Enhanced due diligence (accepted 2026-12-14, landed 2026-12-14)

Feature spec: [features/due-diligence-enhanced.md](features/due-diligence-enhanced.md) §6. Script `0085_due_diligence_enhanced.sql`. It alters four tables and adds none:

- `DueDiligenceSubmissions` — gains `SourceOfWealth nvarchar(1000) NULL`; `EnhancedReason nvarchar(1000) NULL`; `CircumstanceHighRiskCountry`, `CircumstancePoliticallyExposedPerson`, `CircumstanceUnusualTransactions`, `CircumstanceAssessedRisk`, `ExaminesSourceOfWealth` and `ExaminesSourceOfFunds`, each `bit NOT NULL` with the default 0; `ShownAddressOverseas`, `ShownTaxResidencyOverseas` and `ShownHighRiskRating`, each `bit NULL`. `CK_DueDiligenceSubmissions_Level` becomes `Level` null, 0 without `EnhancedReason` or 1 with it: one CHECK holds both rules. CHECKs: `CK_DueDiligenceSubmissions_Enhanced`, `EnhancedReason` set with at least one circumstance bit and one examines bit, or null with all six 0; `CK_DueDiligenceSubmissions_Shown`, the three `Shown` columns all set or all null, and null unless `Status` is 2 or 3.
- `DueDiligenceVerifications` — gains `VerifiesAddress`, `VerifiesSourceOfWealth` and `VerifiesSourceOfFunds`, each `bit NOT NULL` with the default 0; `AddressLine1` to `AddressLine4 nvarchar(100) NULL`, `AddressCountry char(2) NULL`; `SourceOfWealth` and `SourceOfFunds nvarchar(1000) NULL`. `CK_DueDiligenceVerifications_Verifies` becomes "at least one of the five bits". CHECKs: the address kept exactly when `VerifiesAddress = 1`, a later line only after the line before it; each source text kept exactly when its bit is 1; `Note` set when a source bit is 1.
- `DueDiligenceDocuments` — `CK_DueDiligenceDocuments_Type` becomes 0 to 17. CHECK: a row of the types 11 to 17 has no `Number`, and has a `Description` unless it is removed.
- `TenantRiskRatings` — gains `RequiresEnhanced bit NOT NULL`: 1 for every row that exists with `Band = 2`, 0 for the others. It keeps the default 0 (`DF_TenantRiskRatings_RequiresEnhanced`) that adds the column; the application always writes the value.

No back-fill of a record: every submission that exists has no enhanced part and the level it had, and every decision that exists keeps no indicator. A set of names is one `bit` column per name, as `VerifiesName` and `VerifiesDateOfBirth` are.

### 11.30 Screening (accepted 2026-12-14, landed 2026-12-15)

Feature spec: [features/due-diligence-screening.md](features/due-diligence-screening.md) §6.1. Script `0086_due_diligence_screening.sql`. It adds five tables and alters two:

- `DueDiligenceScreenings` — one check of a party: `PublicId`, `TenantId`, `RecordId`, `PartyId`, `Kind` (0 provider, 1 own search), `Status` (0 pending, 1 answered), the screened `FirstName`, `MiddleNames`, `FamilyName` and `DateOfBirth`, `SubmissionId`, `Trigger`, `Connection`, when and by whom it was asked for, `Attempts`, `LastAttemptAt`, `LastFailure`, `AnsweredAt`, `Reference`, `MoreHits`, and for an own search `Searched` and `SearchedOn`. Row version and audit. Indexes `(Connection, Status, RequestedAt)` and `(PartyId, RequestedAt)`. CHECKs hold the shape of each kind and that the answer columns are set exactly when it is answered.
- `DueDiligenceScreeningHits` — a possible match of a party: `PublicId`, `TenantId`, `RecordId`, `PartyId`, `Kind` (0 politically exposed person, 1 sanctions), `Connection` and `OutsideId` (both null for an own search), `Status` 0 to 3, `FirstSeenAt`, `LastSeenAt`, `LatestScreeningId`, `RestrictionId`. Row version and audit. Unique filtered `(PartyId, Connection, OutsideId)`; index `(TenantId, Status, FirstSeenAt)`.
- `DueDiligenceScreeningResults` — what one answer carried for one hit, written once: PK `(ScreeningId, HitId)`, the outside id, kind, name, date of birth, country, list name, detail and score.
- `DueDiligenceScreeningHitActions` — the kept actions of a hit: the action, who with the kept name (null when the platform reopened it), when and the note.
- `ScreeningConnectionStates` — one row per screening connection: `LastSucceededAt`, `LastFailedAt`, `LastFailure`. Not tenant-scoped.
- `Tenants` — gains `ScreeningConnection nvarchar(50) NULL`, `ScreeningApprovalWaits bit NOT NULL` and `ScreeningRepeatDays int NULL` (null or 1 to 366). Every row that exists gets `simulator`, 1 and 30.
- `DueDiligenceSubmissions` — gains `ShownScreened`, `ShownPoliticallyExposedPersonMatch` and `ShownSanctionsMatch`, each `bit NULL`: all set or all null, and null unless `Status` is 2 or 3.

Every FK is RESTRICT and carries `TenantId` where the table has it. No Customer gets a screening from the script.

As built, the CHECKs are named `CK_DueDiligenceScreenings_Kind`, `_Status`, `_Trigger`, `_LastFailure`, `_Source` (the shape of a provider screening and of an own search), `_RequestedBy` (who asked, exactly for a request and an own search), `_Answer` and `_Reference`; `CK_DueDiligenceScreeningHits_Kind`, `_Status`, `_Outside` and `_Restriction`; `CK_DueDiligenceScreeningResults_Kind` and `_Score`; `CK_DueDiligenceScreeningHitActions_Action`, `_By` and `_Nobody`; `CK_ScreeningConnectionStates_LastFailure`; `CK_Tenants_ScreeningRepeatDays`; `CK_DueDiligenceSubmissions_ShownScreening`. The unique filtered index of a hit's outside id is `UX_DueDiligenceScreeningHits_PartyId_Connection_OutsideId`; `DueDiligenceScreenings.Attempts` and `MoreHits` and `Tenants.ScreeningApprovalWaits` keep the defaults that add them.

### 11.31 Review reasons (accepted 2026-12-15, landed 2026-12-15)

Feature spec: [features/due-diligence-review.md](features/due-diligence-review.md) §6. Script `0087_due_diligence_review.sql`. It adds four tables and alters two:

- `DueDiligenceReviewReasons` — why an approved record should be looked at again: `PublicId`, `TenantId`, `RecordId`, `Kind` 0 to 6, `FactKey` (null for a reason a person raised), `SubmissionId` (the approved submission it was raised against), `RaisedAt`, who raised it with the kept name (null for a reason the check wrote), `Note`, one detail column per kind (`DueOn`, `ResidencyFrom` and `ResidencyTo`, `NominatedBankAccountId`, `HitId`, `VerificationId`, `RiskRatingName`), `Status` (0 open, 1 closed), and how it was closed: `ClosedHow` (0 approval, 1 no-update), when, who with the kept name, and the submission or the decision. Row version and audit. Unique filtered `(RecordId, Kind, FactKey)`; indexes `(TenantId, Status, RaisedAt)` and `(RecordId, Status)`. CHECKs hold the shape of a reason a person raised and of one the check wrote, of an open and of a closed row, and each detail column to its kind.
- `DueDiligenceNoUpdateDecisions` — one person's decision that nothing needs to be updated: `PublicId`, `TenantId`, `RecordId`, `SubmissionId` (the approved submission of that moment), who decided with the kept name, when, and the note. Index `(RecordId, DecidedAt)`.
- `DueDiligenceSubmissionReviewReasons` — the reasons a submission answers: PK `(SubmissionId, ReasonId)`, as `DueDiligenceSubmissionVerifications` holds what it rests on.
- `DueDiligenceReviewChecks` — one row per record: PK `(RecordId)`, `CheckedAt`. It is a table of its own so that a check does not change the row version of `DueDiligenceRecords`.
- `TenantRiskRatings` — gains `ReviewMonths int NULL` (null or 1 to 120). Every row that exists gets the value of its band: null, 24 or 12.
- `Tenants` — gains `ReviewTaxResidencyChanged bit NOT NULL`, `ReviewBankAccountName bit NOT NULL` and `ReviewEnhancedMonths int NULL` (null or 1 to 120). Every row that exists gets 1, 1 and 12.

Every FK is RESTRICT and carries `TenantId`. No record gets a reason from the script, and `DueDiligenceRecords` gains no column.

As built, the CHECKs are named `CK_DueDiligenceReviewReasons_Kind`, `_Status`, `_ClosedHow`, `_RaisedBy` (a person, a name and a note and no key for a reason a person raised; a key and no person for any other), `_Closed` (how, when, who and exactly one closing id exactly when it is closed, the submission for an approval and the decision for a no-update decision) and `_Detail` (each detail column for its kind and only for it); `CK_TenantRiskRatings_ReviewMonths` and `CK_Tenants_ReviewEnhancedMonths`. The once-per-fact index is `UX_DueDiligenceReviewReasons_RecordId_Kind_FactKey`, filtered on `FactKey IS NOT NULL`.

### 11.32 Companies, trusts and related parties (accepted 2026-12-15, landed 2026-12-15)

Feature spec: [features/due-diligence-entities.md](features/due-diligence-entities.md) §6. Script `0088_due_diligence_entities.sql`. It adds two tables and alters seven:

- `DueDiligenceSubmissionParties` — a party in a submission, and what a related party is to the Customer: PK `(SubmissionId, PartyId)`, one `bit` per position (eight), `OwnerByOwnership`, `OwnerByControl`, `ActsOnBehalf`, `HoldsLogin`, `Authority`, `Note`. At most one row of a submission holds the login. Every row of `DueDiligencePersonParticulars` that exists gets one, with every bit 0.
- `DueDiligenceEntityParticulars` — the particulars of an entity in a submission: PK `(SubmissionId, PartyId)`, `LegalName`, `LegalForm`, `Country`, `RegistrationNumber`, `FormedOn`, four address lines and a country, `Structure`, `BeneficiaryClasses`, `CharitableObjects`.
- `DueDiligenceRecords` — `HolderKind` 0 to 2.
- `DueDiligenceParties` — `Kind` 0 or 1, `Role` 0 or 1. One Customer party per record, as before.
- `DueDiligencePersonParticulars` — gains the FK to `DueDiligenceSubmissionParties`.
- `DueDiligenceSubmissions` — gains `CircumstancePersonalAssetVehicle`, `CircumstanceNomineeArrangement` and `RiskMitigated nvarchar(1000) NULL`, which is set only with the first circumstance alone.
- `DueDiligenceVerifications` — gains `VerifiesStructure`, `VerifiesAuthority`, and what each kept: `LegalName`, `RegistrationNumber`, `LegalForm`, `Country`, `FormedOn`, `Structure`, `Authority`. Its FK to the particulars of a person becomes one to `DueDiligenceSubmissionParties`.
- `DueDiligenceDocuments` — `Type` 0 to 22; the types 11 to 22 take no number and need a description.
- `CustomerTaxProfiles` — `RwtRatePercent` may also be 28.

Every FK is RESTRICT and carries `TenantId`. No record gets a kind, a party or a circumstance from the script: every record that exists stays `Individual` with one party.

As built, the new CHECKs are named `CK_DueDiligenceSubmissionParties_Authority` (an authority only with `ActsOnBehalf`), `CK_DueDiligenceSubmissionParties_HoldsLogin` (the login only with `ActsOnBehalf`), `CK_DueDiligenceEntityParticulars_FormedOn`, `_Address` and `_AddressLines`, `CK_DueDiligenceSubmissions_RiskMitigated`, and `CK_DueDiligenceVerifications_Structure`, `_Authority` and `_StructureNote`; the unique filtered index is `UX_DueDiligenceSubmissionParties_SubmissionId_HoldsLogin`, and the FKs to `DueDiligenceSubmissionParties` are named `FK_<Table>_DueDiligenceSubmissionParties_SubmissionId_PartyId`. `CK_DueDiligenceRecords_HolderKind`, `CK_DueDiligenceParties_Kind` and `_Role`, `CK_DueDiligenceSubmissions_Enhanced`, `CK_DueDiligenceVerifications_Verifies` and `_Name`, `CK_DueDiligenceDocuments_Type` and `_Supporting`, and `CK_CustomerTaxProfiles_RwtRatePercent` keep their names. The script also adds the index `IX_DueDiligenceParties_RecordId`. In EF the record's parties, and a party's rows in a submission, are mapped with a client-side cascade, so that a party the record drops (due-diligence-entities R9) is deleted with its rows; the database keeps RESTRICT.

### 11.33 Identity checks (accepted 2026-12-16, landed 2026-12-16)

Feature spec: [features/due-diligence-identity-checks.md](features/due-diligence-identity-checks.md) §6.1. Script `0089_due_diligence_identity_checks.sql`. It adds four tables and alters two:

- `DueDiligenceIdentityChecks` — one question about a party: `PublicId`, `TenantId`, `RecordId`, `PartyId`, `SubmissionId`, `Status` (0 pending, 1 answered, 2 cancelled), the checked `FirstName`, `MiddleNames`, `FamilyName` and `DateOfBirth`, `DocumentId` (the document it names; no number is kept), `ConsentGivenOn`, `ConsentHow`, `Connection`, `ProviderCountry`, who asked and when, `Attempts`, `LastAttemptAt`, `LastFailure`, `AnsweredAt`, `Reference`, and who cancelled and when. Row version and audit. Indexes `(Connection, Status, RequestedAt)`, `(PartyId, RequestedAt)` and `(DocumentId)`. CHECKs hold that the answer columns are set exactly when it is answered, and the cancellation columns exactly when it is cancelled.
- `DueDiligenceIdentityCheckResults` — what one source said, written once: PK `(IdentityCheckId, Position)`, `Source`, `NameOutcome`, `DateOfBirthOutcome` and `DocumentOutcome` (each 0 matched, 1 not matched, 2 not checked), and `Detail`. Unique `(IdentityCheckId, Source)`.
- `DueDiligenceVerificationIdentityChecks` — the checks a verification rests on: PK `(VerificationId, IdentityCheckId)`; index `(IdentityCheckId)`.
- `IdentityCheckConnectionStates` — one row per identity check connection: `LastSucceededAt`, `LastFailedAt`, `LastFailure`. Not tenant-scoped.
- `DueDiligenceVerifications` — gains the link: `LinkMechanism` (null, or 0 to 3, and null unless `Method = 2`), `LinkNote`, `LinkCompletedOn`, `LinkCompletedByUserId`, `LinkCompletedByName`, `LinkCompletedAt`, `LinkCompletionNote`, and the receipt of a first payment, `LinkReceiptTransactionId`, `LinkReceiptValueDate`, `LinkReceiptPayerName` and `LinkReceiptPayerAccount`. The CHECK that set `Source` exactly when `Method = 2` now sets it only when `Method = 2`: an electronic verification may rest on a check and name no source.
- `Tenants` — gains `IdentityCheckConnection nvarchar(50) NULL`. Every row that exists gets `simulator`.

Every FK is RESTRICT and carries `TenantId` where the table has it. No Customer gets a check from the script, and every verification that exists has no link.

As built, the CHECKs are named `CK_DueDiligenceIdentityChecks_Status`, `_LastFailure`, `_Answer` (the time and the reference exactly when answered) and `_Cancelled` (who, the name and when exactly when cancelled); `CK_DueDiligenceIdentityCheckResults_Outcomes` and `_Position` with the unique key `UQ_DueDiligenceIdentityCheckResults_IdentityCheckId_Source`; `CK_IdentityCheckConnectionStates_LastFailure`; and on `DueDiligenceVerifications` `CK_DueDiligenceVerifications_Source` (replaced: a source only on an electronic verification), `_LinkMechanism` (the four values, on an electronic verification only), `_Link` (no link column without a mechanism; `Other` has a note), `_LinkCompletion` (the day, who, the name and when together; the note of a completion only with them) and `_LinkReceipt` (the receipt with its value date, on a completed link by first payment only).

### 11.34 Account monitoring (accepted 2026-12-16, landed 2026-12-16)

Feature spec: [features/account-monitoring.md](features/account-monitoring.md) §6. Script `0090_account_monitoring.sql`. It adds five tables and alters one:

- `MonitoringAlerts` — an alert of a Customer: `PublicId`, `TenantId`, `CustomerId`, `AccountId` (null for an alert by hand without one), `Rule` 0 to 5, `FactKey` (null for an alert by hand), `SubjectKind` and one subject column per kind (`SubjectTransactionId`, `SubjectWithdrawalId`, `SubjectInKindTransferId`), `Band`, `DetailJson` (the detail as it was found, written once), `RaisedAt`, who raised it with the kept name (null for an alert the check wrote), `Note`, `Status` (0 open, 1 closed), and the closing: `Outcome`, `ClosedAt`, who with the kept name, `ClosingNote`. Row version and audit. Unique filtered `(CustomerId, Rule, FactKey)`; indexes `(TenantId, Status, RaisedAt)` and `(CustomerId, Status)`. CHECKs hold the shape of an alert by hand and of one the check wrote, the subject column of its kind, and the closing columns exactly when closed.
- `SuspicionRecords` — the firm's note of a suspicion: `PublicId`, `TenantId`, `CustomerId`, `FormedOn date`, `Grounds`, who opened it with the kept name and when, `Status` (0 open, 1 reported, 2 not reported), who decided with the kept name and when, `ReportedOn`, `Reference`, `DecisionNote`. Row version and audit. Indexes `(TenantId, OpenedAt)` and `(CustomerId)`. CHECKs hold the decision columns per status, and `ReportedOn` not before `FormedOn`.
- `SuspicionRecordAlerts` — the alerts a record names: PK `(SuspicionRecordId, AlertId)`; index `(AlertId)`.
- `MonitoringCheckStates` — one row per Tenant: PK `(TenantId)`, `CheckedThrough`. A table of its own, so that a run every 15 minutes does not change the row version of `Tenants`. Every Tenant that exists gets the time of the script.
- `TenantMonitoringSettings` — one row per Tenant: PK `(TenantId)`, one `bit` per rule and one `int` per number and band (CHECKs within the limits of the spec's R30). Every Tenant that exists gets the starting value.
- `DueDiligenceReviewReasons` — gains `AlertId` with the FK `(TenantId, AlertId)` → `MonitoringAlerts`; `Kind` 0 to 7, and the kind 7 is a kind with a key, no person and the one detail column `AlertId`.

Every FK is RESTRICT and carries `TenantId`. No Customer gets an alert from the script, and no fact from before it is read.

As built, the CHECKs are named `CK_MonitoringAlerts_Rule`, `_Status`, `_Outcome`, `_Band`, `_Subject` (the kind and exactly the subject column of it, or neither), `_RaisedBy` (a person, a name and a note and no key, subject, band or detail for an alert by hand; a key, a subject and a detail and no person for any other) and `_Closed` (the outcome, when, who, the name and the note exactly when closed); `CK_SuspicionRecords_Status`, `_Decided` (who, the name and when exactly when decided; no note while open), `_Reported` (the day, not before `FormedOn`, and the reference exactly when reported) and `_NotReported` (a note); `CK_TenantMonitoringSettings_ExpectedDepositsPercent`, `_InAndOutDays`, `_InAndOutPercent` and `_NewPayeeDays`. The once-per-fact index is `UX_MonitoringAlerts_CustomerId_Rule_FactKey`, filtered on `FactKey IS NOT NULL`. On `DueDiligenceReviewReasons`, `CK_DueDiligenceReviewReasons_Kind` and `_Detail` are replaced with the kind 7 and `AlertId`; `_RaisedBy` keeps its words, since the kind 7 is a kind with a key and no person. In EF the settings are an owned type of `Tenant` in their own table, and the tenant query filter leaves owned types to their owner.

### 11.35 The end of a business relationship, files made and record keeping (accepted 2026-12-16, landed 2026-12-17)

Feature spec: [features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md) §6. Script `0091_due_diligence_file_and_register.sql`. It adds three tables and one row:

- `BusinessRelationshipEnds` — the statement that a Customer has left: `PublicId`, `TenantId`, `CustomerId`, `EndedOn date`, `Note`, who stated it with the kept name and when, and the withdrawal: who with the kept name, when, `WithdrawalNote`. Row version and audit. Unique filtered `(CustomerId) WHERE WithdrawnAt IS NULL`, so a Customer has one in force; index `(TenantId, EndedOn)`. A CHECK holds the four withdrawal columns set together or not at all.
- `DueDiligenceFileExports` — one row per due diligence file made, written once: `PublicId`, `TenantId`, `CustomerId`, who made it with the kept name, `MadeAt`, `Reason`, `WithCopies`, `CopiesIncluded`, `CopiesMissing`. Audit, no row version. Index `(CustomerId, MadeAt)`. CHECKs hold both counts at 0 or more, and at 0 without copies. The file itself is in no table and in no store.
- `TenantRecordKeepingSettings` — one row per Tenant: PK `(TenantId)`, `RetentionYears` (CHECK 5 to 50), `ReviewOverdueDays` (CHECK 1 to 365). Every Tenant that exists gets 5 and 30.
- `Reports` — the row `due-diligence-register`, inserted when no row has the code.

Every FK is RESTRICT and carries `TenantId` where the table has it. No Customer gets an end from the script. No column is added to `Users`, `Accounts` or a table of due diligence: the keep-until day and "overdue" are worked out at a read. An archive of a file writes rows of the kind `Copy` to `DueDiligenceDocumentReads` (§11.27), whose shape does not change.

As built, the CHECKs are named `CK_BusinessRelationshipEnds_Withdrawal` (who, the name, when and the note of a withdrawal, all or none), `CK_DueDiligenceFileExports_Copies` (both counts 0 or more, and 0 for a file without copies), `CK_TenantRecordKeepingSettings_RetentionYears` and `CK_TenantRecordKeepingSettings_ReviewOverdueDays`; the unique index of an end in force is `UX_BusinessRelationshipEnds_CustomerId_InForce`, and the indexes are `IX_BusinessRelationshipEnds_TenantId_EndedOn` and `IX_DueDiligenceFileExports_CustomerId_MadeAt`. The settings of the Tenants that exist are written in a batch of their own, and the catalog row is the last statement, so that its guarded insert can run again alone.

### 11.36 The compliance role (accepted 2026-12-17, landed 2026-12-17)

Feature spec: [features/compliance-role.md](features/compliance-role.md) §6. Script `0092_compliance_role.sql`. It adds no table:

- `Users` — `CK_Users_RoleShape` is dropped and added again: `Role IN (0, 4)` with no Tenant and no Adviser; `Role IN (1, 2, 5)` with a Tenant and no Adviser; `Role = 3` with both. Role 5 is `ComplianceOfficer`. The unique index of an email inside a Tenant covers the role.
- `Tenants` — `ComplianceReserved bit NOT NULL`, with a default of `0`, so that every Tenant that exists gets `false`.

The permissions of the role are code (`RolePermissions`); nothing of them is in the database.

As built, the check keeps its name `CK_Users_RoleShape`; the script drops it and adds it again inside one transaction, since the applicator runs a script without a surrounding one. The column has the default constraint `DF_Tenants_ComplianceReserved` (`0`). In EF `Tenant.ComplianceReserved` maps to the column.

### 11.37 Reliance (accepted and landed 2026-12-17)

Feature spec: [features/due-diligence-reliance.md](features/due-diligence-reliance.md) §6. Script `0093_due_diligence_reliance.sql`. It adds one table and alters four:

- `RelianceArrangements` — the Tenant's record of an arrangement with one other firm: `PublicId`, `TenantId`, `Direction` (0 `Inward`, 1 `Outward`), `Basis` (0 to 3), `FirmName`, `Country char(2)`, `Registration`, `AgreedOn date`, `Note`, who wrote it with the kept name and when, and the end: `EndedOn`, who with the kept name, when, `EndNote`. Row version and audit. Index `(TenantId, Direction, FirmName)`. CHECKs hold the basis 1 to `Direction = 0` and a country other than `NZ`, a note on every inward row, the five columns of an end set together or not at all, and `EndedOn >= AgreedOn`.
- `DueDiligenceVerifications` (§11.27) — `RelianceArrangementId`, `RelianceFirmName`, and the verification records: `RecordsRequestedOn` with who, the kept name and when; `RecordsReceivedOn` with who, the kept name and when; `RecordsNote`. `Method` takes 0 to 4, and `SourceReference` is allowed for the methods 2 and 4. CHECKs hold the arrangement and its name set exactly for the method 4, no column of the records on another method, each group of four set together or not at all, a note only with a receipt, and a receipt not before a request.
- `DueDiligenceVerificationDocuments` (§11.27) — `WithRecords bit NOT NULL`, default `0`: the document came with the verification records.
- `DueDiligenceReviewReasons` (§11.31) — `RelianceArrangementId`. `Kind` takes 0 to 8; the detail check is dropped and added again, so that `VerificationId` is set for the kinds 4 and 8 and `RelianceArrangementId` for the kind 8 only.
- `DueDiligenceFileExports` (§11.35) — `Form` (0 `Whole`, 1 `Reliance`), default `0`; `RelianceArrangementId`, `RelianceFirmName` and `RequestedOn`, set only for the form 1.

Every FK is RESTRICT and carries `TenantId`. Nothing is back-filled: every verification that exists has a method from 0 to 3, and every file made is `Whole`. The reliance file itself is in no table and in no store.

### 11.38 Fact finds (accepted and landed 2026-12-22)

Feature spec: [features/fact-finds.md](features/fact-finds.md) §6. Script `0094_fact_finds.sql`. It adds five tables:

- `FactFinds` — `Id`, `TenantId`, `CustomerId` (unique; FK `(TenantId, CustomerId)` → `Users (TenantId, Id)`), audit, `RowVersion`. UQ `(TenantId, Id)`. No PublicId: a fact find is reached through its Customer.
- `FactFindVersions` — `Id`, `TenantId`, `FactFindId` (tenant composite FK), `Number int` (CHECK `≥ 1`; UQ `(FactFindId, Number)`), `SituationStatedOn date NULL`, `SavingsPerYearAmount decimal(18,4) NULL` (CHECK `≥ 0`) and `SavingsPerYearCurrency char(3) NULL` (FK `Currencies`; both set or both null), `SituationNote nvarchar(2000) NULL` (savings and note only when `SituationStatedOn` is set), `NeedsStatedOn date NULL` and `Needs nvarchar(2000) NULL` (both set or both null), `ExperienceStatedOn date NULL` and `Experience nvarchar(2000) NULL` (the same), `GoalsStatedOn date NULL`, `UpdatedByUserId` (FK `(TenantId, UpdatedByUserId)` → `Users`), `UpdatedAt`, audit. UQ `(TenantId, Id)`.
- `FactFindLines` — `Id`, `TenantId`, `VersionId` (tenant composite FK), `Position int` (CHECK `≥ 0`; UQ `(VersionId, Position)`), `Kind int` (0 `Income`, 1 `Spending`, 2 `Asset`, 3 `Debt`), `Name nvarchar(100)`, `Amount decimal(18,4)` (CHECK `> 0`), `Currency char(3)` (FK `Currencies`).
- `FactFindGoals` — `Id`, `PublicId` (unique), `TenantId`, `FactFindId` (tenant composite FK), audit. UQ `(TenantId, Id)`. The goal as a thing that stays across versions.
- `FactFindVersionGoals` — PK `(VersionId, GoalId)`, `TenantId`, tenant composite FKs to the version and the goal, `Position int` (CHECK `≥ 0`; UQ `(VersionId, Position)`), `Name nvarchar(100)`, `Amount decimal(18,4) NULL` (CHECK `> 0`) and `Currency char(3) NULL` (FK `Currencies`; both set or both null), `TargetDate date NULL`, `Importance int` (0 `Essential`, 1 `Important`, 2 `NiceToHave`). An index for the FK to the goal.

All FKs RESTRICT. No back-fill: a Customer without a row has no fact find. That a line or a goal is in a version whose part has a stated day, and that a version names only goals of its own fact find, are held by the domain: the rows are in other tables. The content is plain columns; nothing encrypts it in the application. `FactFindVersions` has `KeptAt datetimeoffset NULL` since the script of the advice record (§11.41; accepted and landed 2026-12-23): set once, when a given advice record first rests on the version.

### 11.39 Risk profiles (accepted and landed 2026-12-22)

Feature spec: [features/risk-profiles.md](features/risk-profiles.md) §6. Script `0095_risk_profiles.sql`. It adds six tables:

- `RiskQuestionnaireVersions` — `Id`, `TenantId` (FK `Tenants`), `Number int` (CHECK `≥ 1`; UQ `(TenantId, Number)`), `Name nvarchar(100)`, audit. UQ `(TenantId, Id)`. No PublicId: a version is reached through its Tenant and its number.
- `RiskQuestionnaireProfiles` — `Id`, `TenantId`, `VersionId` (tenant composite FK), `Position int` (0 to 9; UQ `(VersionId, Position)`), `Name nvarchar(50)` (UQ `(VersionId, Name)`), `Description nvarchar(500) NULL`, `ScoreFrom int NULL` (0 to 4000). UQ `(TenantId, Id)`.
- `RiskQuestionnaireQuestions` — `Id`, `TenantId`, `VersionId` (tenant composite FK), `Number int` (1 to 40; UQ `(VersionId, Number)`), `Kind int` (0 `Tolerance`, 1 `Capacity`), `Text nvarchar(300)`. UQ `(TenantId, Id)`.
- `RiskQuestionnaireAnswers` — `Id`, `TenantId`, `QuestionId` (tenant composite FK), `Number int` (1 to 6; UQ `(QuestionId, Number)`), `Text nvarchar(200)`, `Score int NULL` (0 to 100), `CeilingProfileId NULL` (tenant composite FK to `RiskQuestionnaireProfiles`). CHECK not both `Score` and `CeilingProfileId`. UQ `(TenantId, Id)`.
- `RiskProfileAssessments` — `Id`, `PublicId` (unique), `TenantId`, `CustomerId` (FK `(TenantId, CustomerId)` → `Users (TenantId, Id)`), `VersionId` (tenant composite FK), `StatedOn date`, `Score int` (CHECK `≥ 0`), `ScoreProfileId`, `CeilingProfileId NULL`, `WorkedOutProfileId`, `ProfileId` (each a tenant composite FK to `RiskQuestionnaireProfiles`), `Reason nvarchar(1000) NULL` (CHECK set exactly when `ProfileId <> WorkedOutProfileId`), `Note nvarchar(1000) NULL`, `RecordedByUserId` and `RecordedAt`, `WithdrawnByUserId NULL`, `WithdrawnAt NULL` and `WithdrawalNote nvarchar(1000) NULL` (all three set or all null; both users by tenant composite FK), audit, `RowVersion`. UQ `(TenantId, Id)`. Index `(CustomerId, StatedOn)`.
- `RiskProfileAssessmentAnswers` — PK `(AssessmentId, QuestionId)`, `AnswerId`, `TenantId`, tenant composite FKs to the assessment, the question and the answer.

All FKs RESTRICT, and each FK column that no key leads with has an index. No back-fill: a Tenant without a row has the starting questionnaire, which is stored for it the first time an assessment or a write of a version needs the row, and a Customer without a row has no assessment. The rows of a version are never updated; an assessment names its profiles by those rows and reads their names from them. These are held by the domain, since the rows are in other tables: a tolerance answer has a score and a capacity answer has none; the ceiling of an answer is a profile of the answer's own version; an assessment answers every question of its version once, with an answer of that question; the four profiles of an assessment are profiles of its version. The content is plain columns; nothing encrypts it in the application.

### 11.40 Portfolio purpose and asset categories (accepted and landed 2026-12-23)

Feature spec: [features/portfolio-purpose.md](features/portfolio-purpose.md) §6. Script `0096_portfolio_purpose.sql`. It adds four columns and two tables:

- `Instruments.AssetCategoryNote nvarchar(500) NULL`.
- `InstrumentAssetCategories` — `Id` (internal PK, no `PublicId`), `TenantId`, `InstrumentId`, `Category tinyint` (CHECK 1 to 9), `Percent tinyint` (CHECK 1 to 100), audit. No `RowVersion`: the Instrument's guards the write. Unique `(InstrumentId, Category)`. Tenant composite FK `(TenantId, InstrumentId)` → `Instruments (TenantId, Id)`; FK `TenantId` → `Tenants`.
- `Portfolios.Description nvarchar(1000) NULL`, `Portfolios.Objective nvarchar(1000) NULL`, `Portfolios.PurposeStatedAt datetimeoffset NULL`.
- `Portfolios.PurposeStatedByUserId int NULL`, `Portfolios.PurposeStatedByName nvarchar(200) NULL` (accepted and landed 2026-12-25; script `0103_portfolio_purpose_stated_by.sql`): who stated the purpose last, with the name as it was then. Tenant composite FK `(TenantId, PurposeStatedByUserId)` → `Users (TenantId, Id)`, RESTRICT; index on `PurposeStatedByUserId`. CHECK `CK_Portfolios_PurposeStatedBy`: an id has a name, and a name has a `PurposeStatedAt`. The id is null for a SystemAdmin, who has no Tenant. No back-fill.
- `PortfolioSuitedProfiles` — `Id` (internal PK, no `PublicId`), `TenantId`, `PortfolioId`, `Name nvarchar(50)`, audit. No `RowVersion`. Unique `(PortfolioId, Name)`. Tenant composite FK `(TenantId, PortfolioId)` → `Portfolios (TenantId, Id)`; FK `TenantId` → `Tenants`.

All FKs RESTRICT. No back-fill: an Instrument without a row is not categorised, and a portfolio without one has no suited profile; the seeds categorise the demo catalog. A suited profile is a name and not a key to `RiskQuestionnaireProfiles`: the rows of a questionnaire belong to one version, and a new version has new rows. These are held by the domain, since they span rows: the percentages of an Instrument add up to 100, and a note goes with an `Other` row and with no empty list. The asset mix of a portfolio is worked out at each read and has no column.

### 11.41 Advice records (accepted and landed 2026-12-23)

Feature spec: [features/advice-records.md](features/advice-records.md) §6. Script `0097_advice_records.sql`. It adds four tables and one column:

- `AdviceRecords` — `Id`, `PublicId` (unique), `TenantId`, `CustomerId` (FK `(TenantId, CustomerId)` → `Users (TenantId, Id)`), `Status tinyint` (0 `InPreparation`, 1 `Given`, 2 `Withdrawn`), `Title nvarchar(100)`, `ScopeText nvarchar(2000) NULL`, `ScopeLimits nvarchar(2000) NULL`, `ScopeExplainedOn date NULL`, `ReplacesAdviceRecordId NULL` (tenant composite FK to this table; CHECK not itself), `ChangeFromEarlier nvarchar(2000) NULL` (null when nothing is replaced), `OtherAdvice nvarchar(4000) NULL`, `Conflicts nvarchar(2000) NULL`, `ExtraCare nvarchar(2000) NULL`, `UpdatedByUserId` and `UpdatedAt`. Kept at the give, all null before it: `GivenOn date`, `GivenChannel tinyint` (0 to 5), `GivenAt`, `GivenByUserId` and `GivenByName nvarchar(200)`, `AdviserUserId` and `AdviserName nvarchar(200)`, `FactFindVersionId` (tenant composite FK to `FactFindVersions`), `AssessmentId` (tenant composite FK to `RiskProfileAssessments`), `ProfileName nvarchar(50)` and `ProfileDescription nvarchar(500)` (the name set exactly when the assessment is), `NetWorthJson nvarchar(max)`. The withdrawal, all four set when `Status` is 2 and null otherwise: `WithdrawnByUserId`, `WithdrawnByName nvarchar(200)`, `WithdrawnAt`, `WithdrawalNote nvarchar(1000)`. Every user by tenant composite FK. Audit, `RowVersion`. UQ `(TenantId, Id)`. Indexes `(CustomerId, Status)`, `(TenantId, Status, GivenAt)` and on `ReplacesAdviceRecordId`. CHECKs: the given day, channel, time, person, the two names, the Adviser and `NetWorthJson` all set when `Status` is 1 or 2 and all null when it is 0; the scope text and its day set, and the day not after `GivenOn`, when `Status` is 1 or 2.
- `AdviceRecommendations` — `Id`, `PublicId` (unique), `TenantId`, `AdviceRecordId` (tenant composite FK), `Position int` (CHECK `≥ 0`; UQ `(AdviceRecordId, Position)`), `AccountId NULL` (tenant composite FK to `Accounts`; null is a new account; unique filtered `(AdviceRecordId, AccountId)` where it is not null), `Action tinyint` (0 `Assign`, 1 `Keep`, 2 `Change`, 3 `Remove`), `PortfolioId NULL` (tenant composite FK to `Portfolios`), `Reasons`, `Benefits`, `Risks`, `Alternatives`, `WhatChanges` and `DepartureReason`, each `nvarchar(2000) NULL`. Kept at the give: `ProfileMatch tinyint NULL` (0 `Named`, 1 `NotNamed`, 2 `NotStated`, 3 `NoProfile`), `PortfolioJson nvarchar(max) NULL` (set exactly when `ProfileMatch` is), `HeldPortfolioId NULL` (tenant composite FK to `Portfolios`) and `HeldPortfolioName nvarchar(200) NULL`. Audit. UQ `(TenantId, Id)`. CHECKs: a portfolio for `Assign` and `Change`; `Assign` when `AccountId` is null.
- `AdviceRecommendationGoals` — PK `(RecommendationId, GoalId)`, `TenantId`, tenant composite FKs to the recommendation and to `FactFindGoals`.
- `AdviceDecisions` — `Id`, `TenantId`, `AdviceRecordId` (tenant composite FK), `Outcome tinyint` (0 `Accepted`, 1 `Declined`, 2 `AcceptedInPart`), `DecidedOn date`, `Channel tinyint` (0 to 5), `Understanding nvarchar(2000)`, `Note nvarchar(2000) NULL` (CHECK set for `AcceptedInPart`), `RecordedByUserId` (tenant composite FK) and `RecordedByName nvarchar(200)`, `RecordedAt`, audit. Index `(AdviceRecordId, RecordedAt)`. No PublicId and no RowVersion: a line is never addressed over HTTP and never changed.
- `FactFindVersions` gains `KeptAt datetimeoffset NULL` (§11.38).

All FKs RESTRICT, and each FK column that no key leads with has an index. No back-fill: a Customer without a row has no advice record, and every fact find version that exists is not kept. `NetWorthJson` and `PortfolioJson` hold what a read returned at the give, written once and never queried, as `MonitoringAlerts.DetailJson` holds the detail of an alert; what a rule compares, a list filters on or a later item joins on is a column. `PortfolioId` of a given recommendation points at the portfolio of today, and `PortfolioJson` holds it as it was. A discard deletes the row of a record in preparation with its recommendations and their goal rows; no row of a given record is ever deleted. These are held by the domain, since they span rows or need a read: what a record needs to be given; that a `Change` names another portfolio than the one the account follows; that the goals of a recommendation are goals of the Customer's fact find; that a record is replaced by at most one given record. The content is plain columns; nothing encrypts it in the application. The script of disclosure for advice adds `AdviceRecords.DisclosureState` (§11.43; accepted and landed 2026-12-23).

### 11.42 Assignments that follow advice (accepted and landed 2026-12-23)

Feature spec: [features/advice-assignments.md](features/advice-assignments.md) §6. Script `0098_advice_assignments.sql`. It adds one table and six columns:

- `AccountPortfolioAssignments` (§11.6) gains `RemovedAt datetimeoffset NULL`, `RemovedBy nvarchar(450) NULL` (the PublicId of the caller, as `AssignedBy`) and `RemovalKind tinyint NULL` (0 `Unassigned`, 1 `Replaced`, 2 `PortfolioDisabled`). CHECKs: `RemovedAt` and `RemovalKind` both set or both null, and both null while the row is Active.
- `AssignmentAdviceLinks` — `Id`, `TenantId`, `AssignmentId` (tenant composite FK to `AccountPortfolioAssignments`), `RecommendationId NULL` (tenant composite FK to `AdviceRecommendations`), `Note nvarchar(1000) NULL` (CHECK one of the two is set), `LinkedByUserId` (tenant composite FK to `Users`) and `LinkedByName nvarchar(200)`, `LinkedAt`, audit. Index `(AssignmentId, LinkedAt)` and on `RecommendationId`. No PublicId and no RowVersion: a line is never addressed over HTTP and never changed.
- `Tenants` gains `AssignmentNeedsAdvice bit NOT NULL` default 0 and `AdviceMonths int NOT NULL` default 12 (CHECK 1 to 120).
- `Orders` gains `AdviceRecordId NULL` (tenant composite FK to `AdviceRecords`), with an index.

All FKs RESTRICT. No back-fill: the script writes no line; an assignment removed before it has no time, no caller and no kind; every Tenant has 0 and 12. `RemovedBy` is a text because a SystemAdmin, who has no Tenant, removes assignments too; `LinkedByUserId` is a key because only a person of the Tenant adds a line. These are held by Application, since they need a read: that a recommendation is of a record in force of the account's Customer, for that account or for a new one; that a recommendation for a new account serves one account at a time, which is read from the last line of the Active assignments, and no account that its record has a recommendation for; that the advice record of an order is given and of the account's Customer.

### 11.43 Disclosure for advice (accepted and landed 2026-12-23)

Feature spec: [features/advice-disclosure.md](features/advice-disclosure.md) §6. Script `0099_advice_disclosure.sql`. It adds five tables and two columns:

- `DisclosureStatementVersions` — `Id`, `TenantId`, `Number int` (CHECK from 1), `ChangeNote nvarchar(1000) NULL`, audit, which holds the time of the write. Unique `(TenantId, Number)` and `(TenantId, Id)`. No PublicId: a version is reached through its Tenant and its number.
- `DisclosureStatementSections` — `Id`, `TenantId`, `VersionId` (tenant composite FK), `Section tinyint` (0 to 6), `Text nvarchar(4000)`, `ChangedIn int` (CHECK from 1). Unique `(VersionId, Section)`. A section with no text has no row.
- `AdviserStatementVersions` — `Id`, `TenantId`, `AdviserId` (tenant composite FK to `Users`), `Number int`, `FinancialAdviser bit`, `Reliability nvarchar(2000) NULL`, `ChangedIn int` (CHECK from 1 to `Number`), `WrittenByUserId` (tenant composite FK to `Users`), `WrittenByName nvarchar(200)`, `WrittenAt`, audit. Unique `(AdviserId, Number)` and `(TenantId, Id)`.
- `DisclosureLines` — `Id`, `PublicId`, `TenantId`, `CustomerId`, `GivenOn date`, `Channel tinyint` (0 to 5), `InWriting bit`, `WrittenOffered bit NULL` (CHECK set exactly when `InWriting` is 0), `StatementVersionId NULL`, `AdviserStatementVersionId NULL` (CHECK one of the two is set), `AdviserName nvarchar(200) NULL` (CHECK set exactly when the adviser statement is), `Note nvarchar(1000) NULL`, `RecordedByUserId`, `RecordedByName`, `RecordedAt`; the acknowledgement, `AcknowledgedOn date`, `AcknowledgedChannel tinyint`, `AcknowledgementNote nvarchar(1000)`, `AcknowledgedByUserId`, `AcknowledgedByName`, `AcknowledgedAt`, all `NULL` until it is recorded (CHECK all but the note set or all null, and `AcknowledgedOn >= GivenOn`); the withdrawal, `WithdrawnByUserId`, `WithdrawnByName`, `WithdrawnAt`, `WithdrawalNote nvarchar(1000)` (CHECK all set or all null). RowVersion and audit. Index `(CustomerId, GivenOn)`. Tenant composite FKs to `Users` for the Customer and the three people, to `DisclosureStatementVersions` and to `AdviserStatementVersions`.
- `DisclosureLineSections` — `LineId`, `Section tinyint` (0 to 6), `TenantId`. PK `(LineId, Section)`; tenant composite FK to `DisclosureLines`.
- `Tenants` gains `AdviceNeedsDisclosure bit NOT NULL` default 0.
- `AdviceRecords` (§11.41) gains `DisclosureState tinyint NULL` (0 `Complete`, 1 `Incomplete`; CHECK null while the record is in preparation).

All FKs RESTRICT. No back-fill: a Tenant without a row has version 0, an Adviser without a row has no adviser statement, a Customer without a row has no line, every Tenant gets 0, and every advice record that exists gets `NULL`. The writer of a disclosure statement is a SystemAdmin, who has no Tenant, so that table has no key to `Users` for the person; the writer of an adviser statement is a TenantAdmin and is a key. The token of a line is on no route: the acknowledgement and the withdrawal use it. These are held by the domain or by Application: that a section of a line has a text in the line's version, that `ChangedIn` follows from the version before, and that `GivenOn` is not before a version was written.

### 11.44 Goal projections (accepted and landed 2026-12-23)

Feature spec: [features/goal-projections.md](features/goal-projections.md) §6. Script `0101_goal_projections.sql`. It adds four tables:

- `ProjectionAssumptionVersions` — `Id`, `TenantId`, `Number int` (CHECK from 1), `Basis nvarchar(500) NULL`, `InflationPercent`, `ContributionGrowthPercent` and `SpendingReturnPercent`, each `decimal(5,2)` (CHECK 0 to 20), audit, which holds the time of the write. Unique `(TenantId, Number)` and `(TenantId, Id)`. No PublicId: a version is reached through its Tenant and its number.
- `ProjectionAssumptionReturns` — `VersionId`, `TenantId`, `Position int`, `ProfileName nvarchar(50)`, `ReturnPercent decimal(5,2)` (CHECK 0 to 20). PK `(VersionId, Position)`, unique `(VersionId, ProfileName)`, tenant composite FK to the version.
- `AdviceProjections` — `Id`, `TenantId`, `AdviceRecordId` (tenant composite FK), `Position int`, `GoalId` (tenant composite FK to `FactFindGoals`), `CurrencyCode` (FK to `Currencies`), `OtherAmount` and `ContributionPerYear`, each `decimal(19,4) NULL`, `ReturnProfile nvarchar(50)`, `SpendingYears int NULL` (CHECK 1 to 60); set at the give and null before it: `AsOf date`, `Years int` (CHECK 1 to 100), `AssumptionsVersionId` (tenant composite FK), the four percentages, `StartingAmount decimal(19,4)`, `StartingComplete bit`, `Projected decimal(28,4)`, `Comparison tinyint` (0 `NoAmount`, 1 `OtherCurrency`, 2 `Reaches`, 3 `Short`), `Difference decimal(28,4) NULL`, `Weekly decimal(28,4) NULL`; audit. Unique `(TenantId, Id)`, `(AdviceRecordId, Position)` and `(AdviceRecordId, GoalId)`.
- `AdviceProjectionAccounts` — `ProjectionId`, `TenantId`, `AdviceRecordId`, `AccountId`, `Value decimal(19,4) NULL` and `Complete bit NULL`, set at the give. PK `(ProjectionId, AccountId)`, unique `(AdviceRecordId, AccountId)`, tenant composite FKs to the projection and to `Accounts`.

All FKs RESTRICT, and each FK column that no key leads with has an index. No back-fill: a Tenant without a row has the starting assumptions as version 1, and an advice record that exists has no projection. The writer of the assumptions is a SystemAdmin, who has no Tenant, so that table has no key to `Users`.

### 11.45 Review of advice (accepted and landed 2026-12-24)

Feature spec: [features/advice-review.md](features/advice-review.md) §6. Script `0102_advice_review.sql`. It adds three tables and seven columns:

- `AdviceReviewReasons` — `Id`, `PublicId`, `TenantId`, `CustomerId`, `Kind tinyint` (CHECK 0 to 9), `FactKey nvarchar(200) NULL`, `AdviceRecordId NULL`, `AssignmentId NULL`, `RaisedAt`, `RaisedByUserId NULL`, `RaisedByName nvarchar(200) NULL`, `Note nvarchar(1000) NULL`, `DetailJson nvarchar(max) NULL`, `Status tinyint` (CHECK 0 to 1), `ClosedHow tinyint NULL` (CHECK 0 to 3), `ClosedAt NULL`, `ClosedBy nvarchar(450) NULL`, `ClosedByName nvarchar(200) NULL`, `ClosedByAdviceRecordId NULL`, `ClosedByDecisionId NULL`, RowVersion, audit. `PublicId` unique; unique `(TenantId, Id)`; unique filtered `(CustomerId, Kind, FactKey)` where the key is set. Tenant composite FKs to `Users` (the Customer and the person who raised it), `AdviceRecords` (twice), `AccountPortfolioAssignments` and `AdviceReviewDecisions`. Index `(TenantId, Status, RaisedAt)`, `(CustomerId, Status)`, and on `AdviceRecordId` and `AssignmentId`; and one on each other FK column, `RaisedByUserId`, `ClosedByAdviceRecordId` and `ClosedByDecisionId`. CHECKs: a person, a name, a note and no key exactly for the kind 9; the four closing columns exactly when closed, with the record for `ClosedHow` 0 and the decision for 3; the record and the assignment as the kind asks. `ClosedBy` is a text, the PublicId of the caller, as `RemovedBy` of an assignment is.
- `AdviceReviewDecisions` — `Id`, `PublicId`, `TenantId`, `CustomerId`, `DecidedByUserId`, `DecidedByName nvarchar(200)`, `DecidedAt`, `Note nvarchar(2000)`, `FactFindVersionId NULL`, `AssessmentId NULL`, audit. `PublicId` unique; unique `(TenantId, Id)`; tenant composite FKs to `Users` (twice), `FactFindVersions` and `RiskProfileAssessments`. Index `(CustomerId, DecidedAt)`, and one on each other FK column, `DecidedByUserId`, `FactFindVersionId` and `AssessmentId`.
- `AdviceReviewChecks` — `CustomerId` (PK), `TenantId`, `CheckedAt`; tenant composite FK to `Users`.
- `Tenants` — `AdviceReviewMonths int NULL` and `RiskProfileReviewMonths int NULL` (CHECK each null or 1 to 120), and five `bit NOT NULL` columns, `AdviceReviewFactFindChanged`, `AdviceReviewRiskProfileChanged`, `AdviceReviewSuitedProfilesChanged`, `AdviceReviewPortfolioWeightsChanged` and `AdviceReviewAssignedWithoutAdvice`. Every row that exists gets 12, 36, 1, 1, 1, 0 and 0.

All FKs RESTRICT. No reason is written by the script: the first check writes what it finds. Nothing is added to `AdviceRecords`, `AccountPortfolioAssignments` or `FactFinds`, so a check and a closing change no row version of them; a decision marks a row of `FactFindVersions` as kept through the column that exists (`KeptAt`). `DetailJson` holds the detail of a kind as its read returns it, written once and never queried.

### 11.46 Managed funds (accepted and landed 2026-12-25)

Feature spec: [features/managed-funds.md](features/managed-funds.md) §6, with [ADR 0023](adr/0023-accounts-of-a-managed-fund.md). Script `0104_managed_funds.sql`. It adds one table and changes five:

- `ManagedFunds` — `Id`, `PublicId` (unique), `TenantId` (FK `Tenants`), `Name nvarchar(200)`, `BaseCurrency char(3)` (FK `Currencies`), `StartDate date`, `SupervisorName nvarchar(200) NULL`, `CustodianName nvarchar(200) NULL`, `Status int` (CHECK 0–1: 0 `Open`, 1 `Closed`), `IsActive` (persisted computed, `1` iff `Status = 0`), `RowVersion`, audit. Unique `(TenantId, Name)`. Unique `(TenantId, Id)`. Since script `0105` `ValuedThrough date NULL` (§11.47). Since script `0106` `LaunchPrice decimal(18,8) NULL` and `PricedThrough date NULL` (§11.48).
- `Accounts` — `CustomerId` becomes `NULL`; `ManagedFundId int NULL` with FK `(TenantId, ManagedFundId)` → `ManagedFunds (TenantId, Id)`. CHECK: exactly one of `CustomerId` and `ManagedFundId` is set. CHECK: `ManagedFundId IS NULL OR (CustodyMode = 1 AND Type = 2)`. Unique filtered `(ManagedFundId, Currency) WHERE ManagedFundId IS NOT NULL`. The existing FK to `Users` and the index `(TenantId, CustomerId)` stay (§11.3).
- `ClientMoneyAccounts` — `ManagedFundId int NULL` with FK `(TenantId, ManagedFundId)` → `ManagedFunds`. `UX_ClientMoneyAccounts_TenantId_Currency_Active` is replaced by the same index with `AND ManagedFundId IS NULL`. New unique filtered `(ManagedFundId, Currency) WHERE IsActive = 1 AND ManagedFundId IS NOT NULL`. The unique index on the active account number stays, over both kinds (§11.8).
- `SafekeepingAccounts` — as `ClientMoneyAccounts`, on its two filtered unique indexes (§11.20).
- `CorporateActionEntitlements` — `ReceiptLineId int NULL`, `ReceivedAmount decimal(18,4) NULL`. FK `(TenantId, ReceiptLineId)` → `BankStatementLines`. Unique filtered `(ReceiptLineId) WHERE ReceiptLineId IS NOT NULL`. CHECK both set or both null (§11.15).
- `BankStatementLines` — the CHECKs on `MatchMethod` and on `UnmatchedReason` take one more value each: the method `Interest` and the reason `NoFundAccount`, each with the next free value (§11.9).

All FKs RESTRICT. No back-fill: every Account, every client money account and every safekeeping account that exists has no fund, and no entitlement has a receipt. No table gets a custody pool column: a pool is read from the fund of the row, or of the bank account, the safekeeping account or the Account the row hangs on. The eight tables that refer to a client money account or a safekeeping account (cursors, statement lines, outgoing payments, trade settlements, bank reconciliations, custody movements, positions, custodian reconciliations) do not change. These are held by the domain and the application, since they span rows or need a read: that a fund's name is unique without regard to case; that a Closed fund has no Open account; that the leg accounts of a Transaction are in one custody pool; that a statement line is matched only inside the pool of its bank account. No seed: no seeded Tenant gets a fund.

### 11.47 Fund valuations (accepted 2026-12-25, landed 2026-12-26)

Feature spec: [features/fund-valuation.md](features/fund-valuation.md) §6. Script `0105_fund_valuations.sql`. It adds two tables and changes three:

- `ManagedFunds` — `ValuedThrough date NULL`: the last day a fund valuation is stored for (§11.46).
- `ValuationRuns` — `FundsProcessed`, `FundsFailed`, `FundsWaiting`, `FundDaysValued`, `FundDaysIncomplete`, each `int NOT NULL DEFAULT 0`. CHECK each `≥ 0`; CHECK `FundDaysIncomplete ≤ FundDaysValued` (§11.22).
- `FundValuations` — `Id bigint`, `TenantId`, `ManagedFundId`, `ValuationDate date`, `BaseCurrency char(3)`, `Assets`, `Liabilities` (CHECK `≥ 0`), `NetAssetValue` (`decimal(18,4)`; CHECK `NetAssetValue = Assets − Liabilities`), `Complete bit`, `IncompleteLines int` (CHECK complete iff the count is 0), `ValuationRunId`, `ValuedAt`. No audit columns. Unique `(ManagedFundId, ValuationDate)` and `(TenantId, Id)`. FK `(TenantId, ManagedFundId)` → `ManagedFunds (TenantId, Id)`, `(TenantId, ValuationRunId)` → `ValuationRuns`, `BaseCurrency` → `Currencies`. Index `(TenantId, ValuationDate)`.
- `FundValuationLines` — `Id bigint`, `TenantId`, `FundValuationId`, `Kind int` (CHECK 0–1: 0 `Account`, 1 `DividendReceivable`), `AccountId`, `StoredValuationId bigint NULL` (set iff `Kind = 0`, CHECK), `CorporateActionEntitlementId NULL` (set iff `Kind = 1`, CHECK), `Currency char(3)`, `Amount decimal(18,4)` (CHECK `≥ 0`), `Status int` (CHECK 0–2: 0 `Counted`, 1 `NoRate`, 2 `StaleRate`), `FxRate decimal(18,8)`, `FxDate date`, `FxSource nvarchar(50)` (all three set or all null), `Value decimal(18,4) NULL` (set iff `Status = 0`). FK `(TenantId, FundValuationId)` → `FundValuations (TenantId, Id)`, `(TenantId, AccountId)` → `Accounts`, `(TenantId, StoredValuationId)` → `StoredValuations (TenantId, Id)`, `(TenantId, CorporateActionEntitlementId)` → `CorporateActionEntitlements`, `Currency` → `Currencies`. Unique filtered `(FundValuationId, StoredValuationId)` and `(FundValuationId, CorporateActionEntitlementId)`, each where its second column is not null. Index `(FundValuationId)`: the filtered ones do not serve a read of the lines of a day.
- `CorporateActionEntitlements` — unique `(TenantId, Id)`, which the FK of a line needs (§11.15).

All FKs RESTRICT. No back-fill: no fund was valued before the script, `ValuedThrough` starts null, and the five counts of an existing run are 0. No row of the two tables is updated or deleted by the platform. The figures of a stored valuation and of an entitlement are not copied onto a line: neither ever changes, and a read takes them from the row the line names. Size: one `FundValuations` row per fund and day, and one line per fund account and per dividend that waits for its payment.

### 11.48 Fund units (accepted 2026-12-25, landed 2026-12-26)

Feature spec: [features/fund-units.md](features/fund-units.md) §6. Script `0106_fund_units.sql`. It adds three tables and changes three:

- `ManagedFunds` — `LaunchPrice decimal(18,8) NULL`, `PricedThrough date NULL`. CHECK `LaunchPrice IS NULL OR LaunchPrice > 0`. CHECK `PricedThrough IS NULL OR LaunchPrice IS NOT NULL` (§11.46).
- `Instruments` — `ManagedFundId int NULL`. FK `(TenantId, ManagedFundId)` → `ManagedFunds (TenantId, Id)`. Unique filtered `(ManagedFundId) WHERE ManagedFundId IS NOT NULL` (§11.1).
- `ValuationRuns` — `AccountsWaiting`, `UnitPricesPublished`, `UnitPricesHeld`, each `int NOT NULL DEFAULT 0`. CHECK each `≥ 0` (§11.22).
- `UnitPricingSettings` — `Id`, `PublicId` (unique), `TenantId`, `ManagedFundId`, `EffectiveFrom date NULL` (`NULL` on the first row of a fund), `PricingWeekdays int` (a bit per weekday, Monday = 1 to Sunday = 64; CHECK 1–127), `PriceDecimals int` (CHECK 0–8), `UnitDecimals int` (CHECK 0–8), `PriceMoveLimitPercent decimal(5,2)` (CHECK `> 0 AND ≤ 100`), `RowVersion`, audit. Unique `(TenantId, Id)`. FK `(TenantId, ManagedFundId)` → `ManagedFunds`. Unique filtered `(ManagedFundId, EffectiveFrom) WHERE EffectiveFrom IS NOT NULL`; unique filtered `(ManagedFundId) WHERE EffectiveFrom IS NULL`.
- `UnitRegisterLines` — `Id bigint`, `PublicId` (unique), `TenantId`, `ManagedFundId`, `AccountId`, `EffectiveDate date`, `Kind int` (CHECK 0–1: 0 `Issue`, 1 `Cancellation`), `Units decimal(18,8)` (CHECK `> 0`), `RecordedAt datetimeoffset`. No audit columns and no `RowVersion`: a line is never changed. FK `(TenantId, ManagedFundId)` → `ManagedFunds`, `(TenantId, AccountId)` → `Accounts`. Index `(ManagedFundId, EffectiveDate)` INCLUDE `(AccountId, Kind, Units)`; index `(TenantId, AccountId)`.
- `UnitPrices` — `Id`, `PublicId` (unique), `TenantId`, `ManagedFundId`, `PriceDate date`, `Status int` (CHECK 0–2: 0 `Held`, 1 `Published`, 2 `NotPriced`), `Basis int` (CHECK 0–2: 0 `Launch`, 1 `NetAssetValue`, 2 `StatedValue`), `FundValuationId bigint`, `UnitPricingSettingsId`, `PriceDecimals int` (CHECK 0–8), `UnitsOnIssue decimal(18,8)` (CHECK `≥ 0`), `NetAssetValue decimal(18,4)`, `WorkedOutPrice decimal(18,8) NULL`, `PreviousPrice decimal(18,8) NULL` and `PreviousPriceDate date NULL` (both set or both null), `HoldReasons int` (flags, CHECK 0–15; CHECK `Status <> 0 OR HoldReasons > 0`), `Price decimal(18,8) NULL` (CHECK `(Status = 1 AND Price > 0) OR (Status <> 1 AND Price IS NULL)`), `PublishedAt datetimeoffset NULL` (set iff `Status = 1`), the stated value (`StatedNetAssetValue decimal(18,4)`, `StatedPrice decimal(18,8)`, `StatedByUserId`, `StatedAt`, `StatedReason nvarchar(500)`: all five set or all five null), the decision (`DecisionKind int`, CHECK 0–2: 0 `Released`, 1 `StatedValueApproved`, 2 `PassedOver`; `DecidedByUserId`, `DecidedAt`, `DecisionReason nvarchar(500)`: all four set or all four null), `ValuationRunId`, `WorkedOutAt datetimeoffset`, `RowVersion`, audit. CHECK `Basis <> 2 OR (Status = 1 AND DecisionKind = 1)`; CHECK `DecisionKind <> 1 OR StatedByUserId <> DecidedByUserId`. Unique `(ManagedFundId, PriceDate)` and `(TenantId, Id)`. Unique filtered `(ManagedFundId) WHERE Status = 0`: a fund has at most one held price. FK `(TenantId, ManagedFundId)` → `ManagedFunds`, `(TenantId, FundValuationId)` → `FundValuations (TenantId, Id)`, `(TenantId, UnitPricingSettingsId)` → `UnitPricingSettings`, `(TenantId, ValuationRunId)` → `ValuationRuns`, `(TenantId, StatedByUserId)` and `(TenantId, DecidedByUserId)` → `Users (TenantId, Id)`. Index `(TenantId, Status)`.

All FKs RESTRICT. `InstrumentPrices` does not change: a row of a unit Instrument has `Source` = `UnitPrice` (§14.3). No back-fill: no fund has a unit before the script, `LaunchPrice` and `PricedThrough` start null, no Instrument has a fund, and the three counts of an existing run are 0. No register line and no `Published` or `NotPriced` unit price is updated or deleted by the platform. These are held by the domain and the application, since they span rows or need a read: that a unit Instrument is quoted in the base currency of its fund; that a register line names a Custodial account of a Customer; that the units of an Account are never below 0; that a line is not dated before the latest priced day; that a `Published` unit price has its one price row. Size: one `UnitPrices` row per fund and pricing day, about 260 a year; a handful of settings rows per fund; one register line per issue or cancellation.

### 11.49 Fund dealing (accepted 2026-12-26, landed 2026-12-26)

Feature spec: [features/fund-dealing.md](features/fund-dealing.md) §6, which has every column of the two new tables. Script `0107_fund_dealing.sql`. It adds three tables, changes the columns of eight and inserts one catalog row:

- `DealingInstructions` — one row per application or redemption. `PublicId` (unique), `TenantId`, `ManagedFundId`, `AccountId`, `Kind int` (CHECK 0–1), `Form int NULL` (CHECK 0–2; set iff `Kind = 1`), `RequestedAmount decimal(18,4) NULL`, `RequestedUnits decimal(18,8) NULL`, `PricingDay date`, `FirstPricingDay date`, `CutOffAt datetimeoffset`, `Status int` (CHECK 0–3), the deal (`Units`, `Price`, `Amount`, `AllUnits`, `DealtAt`, `TransactionId`, `UnitRegisterLineId`, `DealingSettlementId`), `RejectedReason int NULL`, the two people with their times, `Memo nvarchar(200) NULL`, `RowVersion`, audit. Unique `(TenantId, Id)`.
- `DealingSettlements` — one row per fund, pricing day and direction. `PublicId` (unique), `TenantId`, `ManagedFundId`, `PricingDay date`, `Direction int` (CHECK 0–1), `Currency char(3)`, `Amount decimal(18,4)` (CHECK `> 0`), `ClientMoneyAccountId int NULL`, `FundBankAccountId int NULL`, `Reference varchar(18)`, `Status int` (CHECK 0–4), `Failure int NULL` (CHECK 0–2), `PaidAt`, `ReceivedAt`, `RowVersion`, audit. Unique `(TenantId, Id)`, `(ManagedFundId, PricingDay, Direction)` and `(TenantId, Reference)`.
- `TransactionUnitDealingDetails` — `TransactionId` (PK, FK), `TenantId`, `ManagedFundId`, `PricingDay date`, `UnitPrice decimal(18,8)`, `Units decimal(18,8)`. One row per `UnitIssue` and `UnitCancellation` (§11.4).
- `UnitPricingSettings` — `CutOffTime time(0) NOT NULL DEFAULT '02:00'`, `MinimumApplicationAmount decimal(18,4) NOT NULL DEFAULT 0`, `MinimumHoldingUnits decimal(18,8) NOT NULL DEFAULT 0` (§11.48).
- `UnitRegisterLines` — `Reason int NOT NULL` (CHECK 0–1), `DealingInstructionId int NULL` (unique filtered), `TransactionId int NOT NULL` (§11.48).
- `ManagedFunds` — `DealtThrough date NULL`, CHECK set only with `PricedThrough` and never after it (§11.46). A fund that has a unit when the script runs gets `DealtThrough` = `PricedThrough`.
- `FundValuationLines` — `DealingSettlementId int NULL`, and the two line kinds in its CHECKs (§11.47). `UnitPrices` — CHECK `HoldReasons` 0–31 (§11.48).
- `OutgoingPayments` — `DealingSettlementId int NULL`, a fourth arm of `CK_OutgoingPayments_Target`, and a unique filtered index for one open payment per settlement (§11.11). `BankStatementLines` — `DealingSettlementId int NULL`, a sixth arm of `CK_BankStatementLines_Match`, and one value more for `MatchMethod` and for `UnmatchedReason` (§11.9).
- `ValuationRuns` — `InstructionsDealt`, `InstructionsRejected`, each `int NOT NULL DEFAULT 0`, CHECK each `≥ 0` (§11.22). `BankReconciliations` — `OpenDealingSettlementsCount int NOT NULL DEFAULT 0`, `OpenDealingSettlementsAmount decimal(18,4) NOT NULL DEFAULT 0`; `BankReconciliationItems` — CHECK `Kind` 0–23.
- `Transactions` — the CHECKs on `Type` and on `SourceKind` take two values more each (§11.4). `Reports` — the row `customer-unit-confirmation` (§14).

All FKs RESTRICT. No other back-fill. Size: a few instructions per Customer and year, at most two settlements per fund and pricing day.

### 11.50 Fund charges (accepted 2026-12-26, landed 2026-12-26)

Feature spec: [features/fund-charges.md](features/fund-charges.md) §6, which has every column of the new tables. Script `0108_fund_charges.sql`; it runs after the script of §11.49. It adds five tables, changes five and updates one catalog text:

- `ManagementFeeRates` — one row per fund and first day. `PublicId` (unique), `TenantId`, `ManagedFundId`, `EffectiveFrom date`, `RatePercent decimal(7,4)` (CHECK 0–100), `RowVersion`, audit. Unique `(TenantId, Id)` and `(ManagedFundId, EffectiveFrom)`.
- `FundExpenses` — one row per expense. `PublicId` (unique), `TenantId`, `ManagedFundId`, `Name nvarchar(200)`, `Currency char(3)`, `Amount decimal(18,4)` (CHECK `> 0`), `FromDate`, `ToDate` (CHECK in order, at most 366 days), `LastDay` (CHECK `<= ToDate`), `DailyAmount decimal(18,8)` (CHECK `> 0`), `Status int` (CHECK 0–1), `Memo nvarchar(500) NULL`, the people and the times of entry, approval and stop, `StopReason nvarchar(500) NULL`, `RowVersion`, audit. CHECK that the person who approved is not the one who entered. Unique `(TenantId, Id)`. Index `(ManagedFundId, Status, FromDate)`.
- `FundChargeAccruals` — one row per charge and day, `bigint` id, never updated. `TenantId`, `ManagedFundId`, `AccrualDate date`, `Kind int` (CHECK 0–1), `FundExpenseId int NULL`, `ManagementFeeRateId int NULL`, `FundValuationId bigint`, `Base decimal(18,4) NULL`, `RatePercent decimal(7,4) NULL`, `Amount decimal(18,8)` (CHECK `> 0`), `Complete bit`, `AccruedAt`. Unique filtered `(ManagedFundId, AccrualDate)` for the management fee and `(FundExpenseId, AccrualDate)` for an expense.
- `FundChargePayments` — one row per payment of a charge. `PublicId` (unique), `TenantId`, `ManagedFundId`, `Kind`, `FundExpenseId int NULL`, `PeriodFrom`, `PeriodTo`, `Days`, `AccruedAmount decimal(18,8)`, `AverageBase decimal(18,4) NULL`, `Currency`, `Amount decimal(18,4)` (CHECK `> 0`), `FundBankAccountId int NULL`, `FirmBankAccountId int NULL`, `Reference varchar(18)`, `Status int` (CHECK 0–3), `Failure int NULL` (CHECK 0–2), `PaidAt`, `FeeTransactionId`, `RequestedByUserId`, `ValuationRunId`, `RowVersion`, audit. Unique `(TenantId, Id)`, `(TenantId, Reference)` and, for the management fee, `(ManagedFundId, PeriodTo)`.
- `FirmBankAccounts` — the shapes of `ClientMoneyAccounts` (§11.8) with no connection. Unique filtered `(TenantId, Currency)` and `(AccountNumber)`, each where `IsActive = 1`.
- `FundValuationLines` — `AccountId` becomes `NULL`, `FundExpenseId int NULL`, and the two line kinds in its CHECKs (§11.47).
- `TransactionFeeDetails` — `FundChargePaymentId int NULL`, and the two fee kinds in its CHECKs. `Transactions` — the CHECKs on `SourceKind` take one value more (§11.4).
- `OutgoingPayments` — `FundChargePaymentId int NULL`, a fifth arm of `CK_OutgoingPayments_Target`, and a unique filtered index for one open payment per fund charge payment (§11.11). `BankStatementLines` — `FundChargePaymentId int NULL`, a seventh arm of `CK_BankStatementLines_Match`, and one value more for `MatchMethod` (§11.9).
- `ValuationRuns` — `FundChargePayments int NOT NULL DEFAULT 0`, CHECK `≥ 0` (§11.22). `Reports` — the function text of the row `fee-income`.

All FKs RESTRICT. No back-fill. Size: about 365 accrual rows per fund and per expense a year, and one payment per fund and month.

### 11.51 Fund pricing errors (accepted 2026-12-27, landed 2026-12-27)

Feature spec: [features/fund-pricing-errors.md](features/fund-pricing-errors.md) §6, which has every column of the new tables. Script `0109_fund_pricing_errors.sql`; it runs after the script of §11.50. It adds four tables, changes seven and inserts two catalog rows:

- `PricingErrors` — one row per error. The cause, the texts and the days it was found and put right; `FirstDay`, `LastDay`; `Status int` (CHECK 0–4); the minimum and the unit decimals of the settings of its last day; `FundLoss`, `ManagementFeeExcess decimal(18,8)`, `FirmPaymentAmount`; the proposal and the approval (CHECK that the two people differ); the day, the time and the run it was applied; the firm compensation payment. Unique `PublicId`, `(TenantId, Id)`, `(TenantId, FirmPaymentReference)`. Index `(ManagedFundId, Status, LastDay)`.
- `PricingErrorDays` — one row per day, with the unit price it names and the figures of both prices. Unique `(PricingErrorId, PriceDate)`; unique filtered `(UnitPriceId) WHERE Live = 1`, so a price is in one error that counts.
- `PricingErrorDeals` — one row per dealt instruction of the days, `bigint` id. Unique `(PricingErrorId, DealingInstructionId)`.
- `PricingErrorCompensationLines` — one row per Account, with its loss, its remedy and what paid it. Unique `PublicId`, `(TenantId, Id)`, `(PricingErrorId, AccountId)`.
- `UnitPricingSettings` — `PricingErrorThresholdPercent decimal(5,2) NOT NULL DEFAULT 0.30` (CHECK above 0, at most 100) and `MinimumCompensationAmount decimal(18,4) NOT NULL DEFAULT 0` (CHECK `≥ 0`) (§11.48).
- `UnitRegisterLines` — `PricingErrorCompensationLineId int NULL`, the reason 2 in its CHECKs, and a unique filtered index for one line per compensation line (§11.48, §11.49).
- `Transactions` — the CHECKs on `Type` and `SourceKind` take one and two values more (§11.4). `DealingSettlements` — the direction 2, which may await cash (§11.49).
- `FundValuationLines` — `PricingErrorId int NULL` and the two line kinds in its CHECKs (§11.47). `BankStatementLines` — `PricingErrorId int NULL`, one arm more of `CK_BankStatementLines_Match`, and one value more for `MatchMethod` (§11.9).
- `ValuationRuns` — `PricingErrorsApplied int NOT NULL DEFAULT 0`, CHECK `≥ 0` (§11.22). `Reports` — the rows `customer-pricing-error-notice` and `pricing-error-report`.

All FKs RESTRICT. No back-fill beyond the defaults. Size: errors are rare.

### 11.52 Fund income (accepted 2026-12-27, landed 2026-12-28)

Feature spec: [features/fund-income.md](features/fund-income.md) §6, which has every column of the new tables. Script `0110_fund_income.sql`; it runs after the script of §11.51. It adds three tables and changes three:

- `FundTaxSettings` — one row per fund. `PublicId` (unique), `TenantId`, `ManagedFundId` (unique), `MultiRatePieFrom date`, `StatedByUserId`, `StatedAt`, `RowVersion`, audit. Unique `(TenantId, Id)`. It is updated and deleted only before its day.
- `FundIncomes` — one row per fund and day, `bigint` id, never updated. `IncomeDate date`, `TaxYear int`, `DaysInTaxYear int` (CHECK 365 or 366), `FundValuationId bigint`, `AssessableIncome`, `Deductions`, `NetAmount` (CHECK `AssessableIncome − Deductions`), `TaxableAmount`, `NotIncomeAmount` (`decimal(28,8)`), `ImputationCredits`, `ForeignTaxCredits` (`decimal(19,2)`), `Complete bit`, `IncompleteLines int` (CHECK complete iff the count is 0), `ValuationRunId`, `WorkedOutAt`. Unique `(TenantId, Id)` and `(ManagedFundId, IncomeDate)`. Index `(ManagedFundId, TaxYear, IncomeDate)`.
- `FundIncomeLines` — `bigint` id, never updated. `Kind int` (CHECK 0–5), `Status int` (CHECK 0–3), `Reason int NULL` (CHECK 0–4), and exactly the one source row of the kind: `StoredValuationLineId`, `CorporateActionEntitlementId`, `TransactionId` or `FundChargeAccrualId`. `Amount decimal(28,8) NULL`, null iff the status is 3 `NotWorkedOut`. Unique filtered on `CorporateActionEntitlementId`, on `TransactionId` and on `FundChargeAccrualId`, so each is counted once. Index `(FundIncomeId, Kind)`.
- `ManagedFunds` — `IncomeThrough date NULL`, CHECK never after `ValuedThrough` (§11.46). `ValuationRuns` — `FundIncomeDays`, `FundIncomeDaysIncomplete`, `FundsIncomeWaiting`, each `int NOT NULL DEFAULT 0`, CHECK each `≥ 0` (§11.22). `StoredValuationLines` — unique `(TenantId, Id)`, for the foreign key of a holding line (§11.22).

All FKs RESTRICT. No back-fill: no fund has tax settings before the script. Size: about 365 rows per fund a year, with a line per holding under the periodic method and per charge on each.

### 11.53 Fund tax (accepted 2026-12-28, landed 2026-12-28)

Feature spec: [features/fund-tax.md](features/fund-tax.md) §6, which has every column of the new tables. Script `0111_fund_tax.sql`; it runs after the script of §11.52. It adds five tables and changes seven:

- `CustomerInvestorRateNotices` — one row per notice, never updated. `RatePercent decimal(4,1)` (CHECK in 0, 10.5, 17.5, 28), `NotifiedOn date`, who recorded it and when. Unique `PublicId`, `(TenantId, Id)`. Index `(UserId, NotifiedOn, Id)`.
- `FundAttributions` — one row per fund and day, `bigint` id, never updated. The units on issue, the three figures shared, `AttributedAmount` and `UnattributedAmount` (CHECK they add up to `TaxableAmount`), `Complete`, `LineCount`. Unique `(TenantId, Id)`, `(ManagedFundId, AttributionDate)` and `(FundIncomeId)`. Index `(ManagedFundId, TaxYear, AttributionDate)`.
- `FundAttributionLines` — one row per attribution and Account, `bigint` id, never updated. `Units decimal(18,8)` (CHECK `> 0`), the three shares `decimal(28,8)`. Unique `(FundAttributionId, AccountId)`. Index `(AccountId, FundAttributionId)`.
- `FundTaxQuarters` — one row per fund, tax year and quarter (unique). The release and what was applied are each all null or all set, by `Status`. `PaidAmount decimal(19,2)` with the sign of `TaxPayable`, equal to it if and only if `PaymentStatus` is `Recorded`, which has `PaymentRecordedAt`. `RowVersion`, audit.
- `FundTaxPayments` (script `0116_fund_tax_payments.sql`, 2027-01-02) — one row per line of the bank that was recorded as tax, never updated: the line and the Transaction (each unique), `Amount` and `Difference` `decimal(19,2)`, `DifferenceReason nvarchar(200) NULL` if and only if there is a difference, who recorded it and when. CHECK that a payment out settles at most 1.00 more than its line. `FundTaxPaymentParts` — what it settles of each quarter, unique per payment and quarter. Back-filled from the payments that were recorded before, with the PublicId of their quarter
- `FundTaxLines` — one row per quarter and Account (unique). The figures of the tax and its credits `decimal(19,2)`, and the outcome, set once: all null or all set, with a Transaction if and only if units moved. Index `(AccountId, FundTaxQuarterId)`.
- `ManagedFunds` — `AttributedThrough date NULL`, CHECK never after `IncomeThrough` (§11.46). `ValuationRuns` — `FundAttributionDays`, `FundTaxQuartersWorkedOut`, `FundTaxQuartersHeld`, `FundTaxLinesApplied`, each `int NOT NULL DEFAULT 0`, CHECK each `≥ 0` (§11.22).
- `UnitRegisterLines` — `FundTaxLineId int NULL`, the reasons 3 and 4 in its CHECKs, and a unique filtered index for one line per tax line (§11.48). `FundValuationLines` — `FundTaxQuarterId int NULL` and the line kinds 8 and 9 (§11.47). `BankStatementLines` — `FundTaxPaymentId int NULL` (since `0116`; `FundTaxQuarterId` before) and the `MatchMethod` 12 (§11.9). `Transactions` — the source kinds 18 and 19 (§11.4).
- `PricingErrorDeals` — `Kind int` (0 for the rows that exist), `FundTaxLineId int NULL`, and `DealingInstructionId` may be `NULL`: exactly one of the two by `Kind`. The unique constraint on the instruction becomes a filtered unique index, with one more on the tax line (§11.51).

All FKs RESTRICT and with `TenantId`. No back-fill beyond the defaults. Size: a row per fund and day with a line per unit holder, about 365 lines a year for each Account that holds units.

### 11.54 Fund tax statements (accepted 2026-12-28, landed 2026-12-28)

Feature spec: [features/fund-tax-statements.md](features/fund-tax-statements.md) §6. Script `0112_fund_tax_statements.sql`; it runs after the script of §11.53. It adds one table and changes two:

- `InlandRevenueFiles` — one row per Inland Revenue file that was made, never updated. `ManagedFundId`, `Kind` (CHECK 0 to 2), `TaxYear`, `FundTaxQuarterId` (set if and only if `Kind` is 0), `PeriodEnd`, `Lines` (CHECK ≥ 1), `InvestorNumbersMissing` (CHECK 0 to `Lines`), `Sha256 binary(32)`, `MadeByUserId`, `MadeByName`, `MadeAt`. Unique `PublicId` and `(TenantId, Id)`. Index `(ManagedFundId, TaxYear, MadeAt)`. The bytes of a file are not stored.
- `CustomerTaxProfiles` — `IrdNumber char(9) NULL` (CHECK nine digits; CHECK only while `IrdNumberHeld = 1`), `IrdNumberStoredByUserId int NULL` and `IrdNumberStoredAt datetimeoffset NULL` (CHECK both set if and only if the number is).
- `FundTaxSettings` — `IrdNumber char(9) NULL` (CHECK nine digits).
- `Reports` — the rows `customer-fund-tax-statement`, `customer-fund-exit-notice` and `fund-tax-return-report`.

All FKs RESTRICT and with `TenantId`. No back-fill. A tax summary and a figure of a return are worked out on the read, and no table holds one.

### 11.55 Fund update (accepted 2026-12-29, landed 2026-12-29)

Feature spec: [features/fund-update.md](features/fund-update.md) §6. Script `0113_fund_update.sql`; it runs after the script of §11.54. It adds five tables:

- `FundUpdateSettings` — at most one row per fund (unique `ManagedFundId`), written in place. `SchemeName`, `Description`, `RiskProfileUrl`, `OfferRegisterUrl`, `CurrencyHedging` and `Notes`, all NULL; `StatedRiskCategory tinyint NULL` (CHECK 1 to 7) with `StatedRiskBasis` (CHECK both or neither); `PreparedUnderActStated bit`; `UpdatedByUserId`, `UpdatedByName`, `UpdatedAt`; `RowVersion`.
- `FundKeyPersonnel` — one row per person of the settings. `Position` (CHECK 1 to 5; unique in the settings), `Name`, `Title`, `PositionSince`, and the four columns of another position (CHECK all or none; `OtherMonths` 0 to 1,200).
- `FundTargetInvestmentMixes` — dated rows. `EffectiveFrom date NULL`: the first row of a fund has none (a filtered unique index), and two rows never have the same day (another). `CreatedByUserId`, `CreatedAt`, `RowVersion`.
- `FundTargetInvestmentMixRows` — one row per asset category of a mix. `Category tinyint` (CHECK 1 to 9; unique in the mix), `PercentValue tinyint` (CHECK 1 to 100). The sum of 100 is held by the Domain.
- `FundUpdateReleases` — the released executions, never deleted. `QuarterEnd` (CHECK a quarter end), `ReportExecutionId`, who released it and when, `ReplacedAt`, and the four columns of a withdrawal (CHECK all or none; not with `ReplacedAt`). A filtered unique index on `(ManagedFundId, QuarterEnd)`: one current release.
- `Reports` — the row `fund-update`.

All FKs RESTRICT and with `TenantId`. No back-fill. A return, a figure and a risk indicator are worked out on the read, and no table holds one.

### 11.56 Fund limits (accepted 2026-12-29, landed 2026-12-29)

Feature spec: [features/fund-limits.md](features/fund-limits.md) §6. Script `0114_fund_limits.sql`; it runs after the script of §11.55. It adds four tables:

- `FundLimitChecks` — one row per fund and day (unique `(ManagedFundId, CheckDate)`), never updated. `UnitsOnIssue`, `InvestorCount`, `LargestInvestorPercent decimal(9,4) NULL`, `InvestorsAtFivePercent`, `MixTotal` and `UnknownPercent` (both NULL when no mix was worked out), `FundTargetInvestmentMixId NULL`, `Complete`, `ValuationRunId`, `CreatedAt`. The key is `bigint`.
- `FundLimitCheckLines` — one row per limit of a check (unique `(FundLimitCheckId, Kind, Category)`). `Measured decimal(9,4) NULL`, `MinValue`, `MaxValue`, `Status`, `Reason NULL`, `FundLimitBreachId NULL`. CHECK: a category only and always on `MixRange`; no measure only and always on `NotChecked`, which has a reason; a breach only on `Outside`.
- `FundLimitBreaches` — never deleted. `Source`, `LimitGroup`, `Kind NULL`, `Category NULL`, `Title NULL`, `Description NULL`, `Status`, `EndReason NULL`, `FirstDay`, `LastDay NULL`, the range and the three measures (NULL on a recorded breach), `NetAssetValueOnFirstDay NULL`, `FoundAt`, who recorded it, the four columns of a withdrawal, `RowVersion`. A filtered unique index on `(ManagedFundId, Kind, Category)`: one open measured breach per limit.
- `FundLimitBreachAssessments` — rows that are never updated. `Outcome`, `AwareOn`, `Cause`, `Reason`, `CorrectionSteps NULL`, `PreventionSteps NULL`, `Timeframe NULL`, `ReportedOn NULL` (CHECK on or after `AwareOn`), who and when. That the outcome is one of the breach's group is held by the Domain.
- `FundTargetInvestmentMixRows` — gains `MinPercent` and `MaxPercent`, `tinyint NULL`; its CHECK allows a `PercentValue` of 0 with a range.
- `FundTaxSettings` — gains `MultiRatePieTo date NULL` (CHECK on or after `MultiRatePieFrom`) and who stated it and when.
- `ManagedFunds` — gains `LimitsCheckedThrough date NULL`. `ValuationRuns` — gains `FundLimitChecks`, `FundLimitBreachesOpened` and `FundLimitBreachesEnded`.
- `Reports` — the row `limit-breach-report`.

All FKs with `TenantId`; RESTRICT. No back-fill: the first run after the deploy stores the checks of the past days. No table holds a quarter end of a PIE or a count of days.

## 12. Still not a schema decision

These stay open in the function plan and do not change tables:

- Default list page size

Locked in identity-auth (do not reopen here): `AspNetUsers.UserName` = Domain `Users.PublicId` string; hosted login is Razor Pages at `/login`; login failures are uniform; access 15 minutes; refresh 14 days absolute.

---

## 13. Change log

One row per change. §9 lists what each script did. The text of each change is in git (`git log -p -- docs/database-design.md`); the last commit of the amendment form is the tag `docs-pre-consolidation`.

| Date | Scripts | Change |
| --- | --- | --- |
| 2026-09-11 – 09-13 | `0001`–`0009` | First draft: identity and OpenIddict stores, `Tenants`, `Users`, `UserTokens`; currencies |
| 2026-09-20 – 09-21 | `0010`–`0012` | `Instruments`; `IsEnabled` → `IsActive`; `Accounts` |
| 2026-09-25 | `0013` | `Transactions`, `TransactionCashLegs`, the idempotency table |
| 2026-10-11 – 10-13 | `0014`–`0018` | Holdings; the type checks for the security types; the reverse link |
| 2026-11-02 | `0023` | Portfolios |
| 2026-11-10 – 11-11 | `0024`–`0026` | Leg accounts; `InternalTransfer`; FX conversions |
| 2026-11-13 – 11-14 | `0027`–`0029` | Child tenant ids and tenant composite keys; UTC instants |
| 2026-11-15 | `0030` | Trade fees |
| 2026-11-17 – 11-18 | `0031`–`0034` | Account custody mode; custody modes; tenant custody modes; entered trade fees |
| 2026-11-19 | `0035`–`0037` | Transaction source; role `SimulatorOperator` and the simulator database (§15); adjustments. `worker` also runs the applicator (ADR 0008) |
| 2026-11-20 – 11-21 | `0038`–`0045` | Client money accounts; bank statement lines; nominated bank accounts and withdrawals; bank returns; bank reconciliations |
| 2026-11-22 | `0046`–`0050` | Account closures; tax profiles and interest; market data feeds; corporate actions |
| 2026-11-23 | `0051`–`0053` | Orders; trade settlements; rebalances |
| 2026-11-24 | `0054`–`0057` | Migration batches; the custodian tables and reconciliations; dividends |
| 2026-11-25 | `0058` | Adjustment requests |
| 2026-11-26 | — | The amendments were folded into §6.5, §11 and §14. No table changed |
| 2026-11-26 | `0059` | Stored valuations and valuation runs (§11.22); `Accounts.ValuedThrough` (§11.3) |
| 2026-11-27 | `0060` | Income on External accounts: `TransactionDividendDetails.AmountPerShare` and `ExDate` nullable |
| 2026-11-27 | `0061` | Tax attributes of an Instrument (§11.1): `Instruments.IssuerCountry`, `InstrumentFifTreatments` |
| 2026-11-28 | `0062` | FIF report (§14): the catalog row `customer-fif` ([features/fif-report.md](features/fif-report.md) §6) |
| 2026-11-28 | `0063` | Tax year income summary (§14): the catalog row `customer-income-summary`; five demo grants ([features/income-summary.md](features/income-summary.md) §6) |
| 2026-11-29 | `0064` | Ledger replays (§11.23): `LedgerReplays`, `LedgerReplayLegs`; the cost of a releasing leg may be updated by a ledger replay (§11.4, [ADR 0022](adr/0022-derived-cost-restated-in-place.md)) |
| 2026-11-29 | `0065` | Backdated entries (§11.23): `LedgerReplays.CauseTransactionId`; the causes `Entry` and `Reversal` ([features/backdated-entries.md](features/backdated-entries.md) §6) |
| 2026-11-30 | `0066` | Cost on a past day (§11.22): `StoredValuationLines.CostStatus`, `Cost`, `CostCurrency`, `AverageCost`, `UnrealisedGain` ([features/cost-on-a-past-day.md](features/cost-on-a-past-day.md) §6) |
| 2026-11-30 | `0067` | Period close (§6.5, §11.24): `Tenants.ClosedThrough`, `CloseDateChanges`, `CK_OrderFills_BreakHoldReason` 0–3 ([features/period-close.md](features/period-close.md)) |
| 2026-11-30 | `0068` | Booking on the outside date (§11.23): `CK_LedgerReplays_RanBy` asks a person only of a `Repair` ([features/outside-date-booking.md](features/outside-date-booking.md)) |
| 2026-11-30 | `0069` | Stored valuations of closed days (§11.3, §11.22): `CK_Accounts_ValuedThrough` is dropped ([features/closed-day-valuations.md](features/closed-day-valuations.md)) |
| 2026-12-01 | `0070` | Advisory fee accrual (§11.3, §11.25): `AdvisoryFeeSchedules`, `AdvisoryFeeBands`, `AdvisoryFeeRuns`, `AdvisoryFeeAccruals`, `Accounts.AdvisoryFeeAccruedThrough` ([features/advisory-fee-accrual.md](features/advisory-fee-accrual.md)) |
| 2026-12-02 | `0071` | Advisory fee collection (§11.25): `AdvisoryFeeCharges`, the charge of an accrual and of a fee detail, the run's counts, the widened type, source kind, fee kind and reconciliation item kind checks ([features/advisory-fee-collection.md](features/advisory-fee-collection.md)) |
| 2026-12-02 | `0072` | Advisory fee at account closure (§11.13, §11.25): `AdvisoryFeeRuns.AccountId` with the trigger `AccountClosure` (2); `AccountClosures.AdvisoryFeeCollected` and `AdvisoryFeeWaived` ([features/advisory-fee-at-closure.md](features/advisory-fee-at-closure.md)) |
| 2026-12-06 | `0073` | Performance report (§14): the catalog row `customer-performance`; six demo grants ([features/performance-report.md](features/performance-report.md) §6) |
| 2026-12-08 | `0074` | A period in a report schedule (§14): `AllowedTriggers` of `customer-performance` becomes `["manual","scheduled"]` where it still reads `["manual"]`; `ReportSchedules.ParametersJson` may hold `period`. No table, column or index. Accepted, not landed; the number is the next free one when it is built ([features/report-schedule-period.md](features/report-schedule-period.md) §6) |
| 2026-12-08 | `0075`, `0076`, not written yet | Customer statement (§6.5, §14): four nullable columns on `Tenants` for the firm details; the catalog row `customer-statement`; seven demo grants. No table or index. Accepted, not landed; the numbers are the next free ones when it is built ([features/customer-statement.md](features/customer-statement.md) §6) |
| 2026-12-08 | `0077` | Report batches (§14): tables `ReportBatches`, `ReportBatchItems` and `CustomerAutomaticReports`; `ReportSchedules.EveryCustomer bit NOT NULL DEFAULT 0`; `ReportExecutions.FailureKind nvarchar(20) NULL`. Accepted, not landed; the number is the next free one when it is built ([features/report-batches.md](features/report-batches.md) §6) |
| 2026-12-09 | `0078` | Trade confirmation (§14): `ReportExecutions.EventKey nvarchar(100) NULL` with a CHECK against `TriggerKind`, a unique filtered index and a lookup index; the catalog row `customer-trade-confirmation`; eight demo grants. No table. Accepted, not landed; the number is the next free one when it is built ([features/trade-confirmation.md](features/trade-confirmation.md)) |
| 2026-12-10 | `0079` | Funds under management report (§14): the catalog row `funds-under-management`, scope `Tenant`; nine demo grants. No table, column or index; the read stores nothing. Accepted, not landed; the number is the next free one when it is built ([features/funds-under-management-report.md](features/funds-under-management-report.md) §6) |
| 2026-12-10 | `0080` | Fee income report (§14): the catalog row `fee-income`, scope `Tenant`; ten demo grants. No table, column or index; the read stores nothing. Accepted, not landed; the number is the next free one when it is built ([features/fee-income-report.md](features/fee-income-report.md) §6) |
| 2026-12-12 | `0082` | Due diligence records (§11.26): tables `DueDiligenceRecords`, `DueDiligenceSubmissions`, `DueDiligenceParties` and `DueDiligencePersonParticulars`. Accepted and landed on that day ([features/due-diligence-records.md](features/due-diligence-records.md) §6). §9 also lists `0080` and `0081`, which it had missed |
| 2026-12-16 | `0090` | Account monitoring (§11.34) landed: the script is written as §11.34 says, with the CHECK names that section gives. The schema test of script `0087` that took kind 7 as out of range takes kind 8 |
| 2026-12-16 | `0090`, not written yet | Account monitoring (§11.34): tables `MonitoringAlerts`, `SuspicionRecords`, `SuspicionRecordAlerts`, `MonitoringCheckStates` and `TenantMonitoringSettings`; `DueDiligenceReviewReasons.AlertId` and the kind 7. [features/account-monitoring.md](features/account-monitoring.md) (accepted 2026-12-16, landed 2026-12-17) |
| 2026-12-17 | `0091` | The due diligence file and the register (§11.35) landed: the script is written as §11.35 says, with the CHECK names that section gives. The integration tests that delete their Tenants delete the Tenant's record keeping settings first |
| 2026-12-16 | `0091`, not written yet | The due diligence file and the register (§11.35): tables `BusinessRelationshipEnds`, `DueDiligenceFileExports` and `TenantRecordKeepingSettings`; the catalog row `due-diligence-register`. [features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md) (accepted 2026-12-16, landed 2026-12-17) |
| 2026-12-16 | `0089` | Identity checks (§11.33, §15) landed: the script is written as §11.33 says, with the CHECK names that section gives, and the simulator's `0016_identity_checks.sql` with `IdentityRecords`, `IdentityChecks` (with `BodyHash binary(32)` and the number masked) and the one row of `IdentityCheckSettings` |
| 2026-12-16 | `0089`, not written yet | Identity checks (§11.33, §15): tables `DueDiligenceIdentityChecks`, `DueDiligenceIdentityCheckResults`, `DueDiligenceVerificationIdentityChecks` and `IdentityCheckConnectionStates`; the link columns of `DueDiligenceVerifications` and its CHECK on `Source`; `Tenants.IdentityCheckConnection`; the simulator's `0016_identity_checks.sql`. Accepted, not landed; the numbers are the next free ones when they are written ([features/due-diligence-identity-checks.md](features/due-diligence-identity-checks.md)) |
| 2026-12-15 | `0088`, not written yet | Companies, trusts and related parties (§11.32): tables `DueDiligenceSubmissionParties` and `DueDiligenceEntityParticulars`; the wider CHECKs on `HolderKind`, on a party's `Kind` and `Role` and on a document's `Type`; two circumstances and `RiskMitigated` on a submission; what a verification keeps of an entity, a structure and an authority; the rate 28 on a tax profile. Accepted, not landed; the number is the next free one ([features/due-diligence-entities.md](features/due-diligence-entities.md)) |
| 2026-12-15 | `0088` | Companies, trusts and related parties (§11.32) landed: the script is written as §11.32 says, with the CHECK names that section gives ([features/due-diligence-entities.md](features/due-diligence-entities.md)) |
| 2026-12-15 | `0087` | Review reasons (§11.31) landed: the script is written as §11.31 says, with the CHECK names that section gives ([features/due-diligence-review.md](features/due-diligence-review.md)) |
| 2026-12-15 | `0087`, not written yet | Review reasons (§11.31): tables `DueDiligenceReviewReasons`, `DueDiligenceNoUpdateDecisions`, `DueDiligenceSubmissionReviewReasons` and `DueDiligenceReviewChecks`; `TenantRiskRatings.ReviewMonths`; the three review columns of `Tenants`. Accepted, not landed; the number is the next free one when it is written ([features/due-diligence-review.md](features/due-diligence-review.md)) |
| 2026-12-15 | `0086` | Screening (§11.30, §15) landed: the script is written as §11.30 says, with the CHECK names that section gives, and the simulator's `0015_screening.sql` with `ScreeningEntries`, `ScreeningChecks` and the one row of `ScreeningSettings` ([features/due-diligence-screening.md](features/due-diligence-screening.md)) |
| 2026-12-14 | `0086`, not written yet | Screening (§11.30, §15): tables `DueDiligenceScreenings`, `DueDiligenceScreeningHits`, `DueDiligenceScreeningResults`, `DueDiligenceScreeningHitActions` and `ScreeningConnectionStates`; the three screening columns of `Tenants`; three more `Shown` columns on `DueDiligenceSubmissions`; the simulator's `0015_screening.sql`. Accepted, not landed; the numbers are the next free ones when they are written ([features/due-diligence-screening.md](features/due-diligence-screening.md)) |
| 2026-12-14 | `0085` | Enhanced due diligence (§11.29) landed: the script is written as §11.29 says. The rule on `Level` is one CHECK under the old name `CK_DueDiligenceSubmissions_Level`; the others are `CK_DueDiligenceSubmissions_Enhanced` and `_Shown`; `CK_DueDiligenceVerifications_Verifies`, `_Address`, `_AddressLines`, `_SourceOfWealth`, `_SourceOfFunds` and `_SourceNote`; `CK_DueDiligenceDocuments_Type` and `_Supporting`. `TenantRiskRatings.RequiresEnhanced` keeps its default 0 |
| 2026-12-14 | `0085`, not written yet | Enhanced due diligence (§11.29): `SourceOfWealth`, the enhanced part and the shown indicators on `DueDiligenceSubmissions`, with `Level` 0 or 1; the address and the source columns on `DueDiligenceVerifications`; `DueDiligenceDocuments.Type` 0–17; `TenantRiskRatings.RequiresEnhanced`. No table. Accepted, not landed; the number is the next free one when it is written ([features/due-diligence-enhanced.md](features/due-diligence-enhanced.md)) |
| 2026-12-14 | `0084` | Due diligence decision (§11.28) landed: the script is written as §11.28 says, with `StatusAt` a `datetimeoffset`, defaults on `Status` and `StatusAt` (`DF_DueDiligenceRecords_Status`, `DF_DueDiligenceRecords_StatusAt`, `DF_DueDiligenceSubmissions_Status`), and the names `UX_DueDiligenceSubmissions_RecordId_Open` and `UX_CustomerRestrictions_CustomerId_InForce` for the two filtered unique indexes. No table changed |
| 2026-12-14 | `0083` | Evidence of identity (§11.27) landed: the script is written as §11.27 says, with the names `IX_DueDiligenceDocuments_SameNumber` for the filtered index and `FK_DueDiligenceVerifications_DueDiligencePersonParticulars_SubmissionId_PartyId` for the key to the particulars. No table changed |
| 2026-12-14 | `0084`, not written yet | Due diligence decision (§11.28): status columns on `DueDiligenceRecords`; status, submit, return, decision and discard columns on `DueDiligenceSubmissions`; tables `DueDiligenceSubmissionVerifications`, `TenantRiskRatings` and `CustomerRestrictions`; `CK_BankStatementLines_UnmatchedReason` 0–15. Accepted, not landed; the number is the next free one when it is written ([features/due-diligence-decision.md](features/due-diligence-decision.md)) |
| 2026-12-13 | `0083`, not written yet | Evidence of identity (§11.27): tables `DueDiligenceDocuments`, `DueDiligenceDocumentFiles`, `DueDiligenceVerifications`, `DueDiligenceVerificationDocuments` and `DueDiligenceDocumentReads`. Accepted, not landed; the number is the next free one when it is built ([features/due-diligence-evidence.md](features/due-diligence-evidence.md) §6) |
| 2026-12-11 | `0081` | Custodian reconciliation report (§14): the catalog row `custodian-reconciliation`, scope `Tenant`; eleven demo grants. No table, column or index: the newest run of an account is read through the index of `0056`. Accepted, not landed; the number is the next free one when it is built ([features/custodian-reconciliation-report.md](features/custodian-reconciliation-report.md) §6) |
| 2026-12-17 | `0092`, not written yet | The compliance role (§11.36): `CK_Users_RoleShape` takes Role 5 with a Tenant and no Adviser; `Tenants.ComplianceReserved`. No table. [features/compliance-role.md](features/compliance-role.md). Accepted, landed 2026-12-17 |
| 2026-12-17 | `0092` | The compliance role (§11.36) landed: the script is written as §11.36 says, with `CK_Users_RoleShape` dropped and added again in one transaction and the default constraint `DF_Tenants_ComplianceReserved` |
| 2026-12-17 | `0093`, not written yet | Reliance (§11.37): the table `RelianceArrangements`; the method 4, the arrangement and the verification records on `DueDiligenceVerifications`; `WithRecords` on `DueDiligenceVerificationDocuments`; the kind 8 and `RelianceArrangementId` on `DueDiligenceReviewReasons`; `Form` and the arrangement on `DueDiligenceFileExports`. [features/due-diligence-reliance.md](features/due-diligence-reliance.md). Accepted, not landed |
| 2026-12-17 | `0093` | Reliance (§11.37) landed: the script is written as §11.37 says, in one transaction, with the statements that name a new column run through `EXEC`. The CHECKs are `CK_RelianceArrangements_Direction`, `_Basis`, `_OverseasEquivalent`, `_Note`, `_End` and `_EndedOn`; on `DueDiligenceVerifications` `CK_…_Method` (0 to 4) and `CK_…_SourceReference` (2 or 4) dropped and added again, with `CK_…_Reliance`, `_RecordsRequest`, `_RecordsReceipt`, `_Records`, `_RecordsNote` and `_RecordsOrder`; `CK_DueDiligenceReviewReasons_Kind` (0 to 8) and `_Detail` dropped and added again; `CK_DueDiligenceFileExports_Form`, `_Reliance` and `_RequestedOn`; defaults `DF_DueDiligenceVerificationDocuments_WithRecords` and `DF_DueDiligenceFileExports_Form`. No FK to `Tenants`: the composite FKs to `Users` hold the Tenant |
| 2026-12-22 | `0094`, not written yet | Fact finds (§11.38): tables `FactFinds`, `FactFindVersions`, `FactFindLines`, `FactFindGoals` and `FactFindVersionGoals`. Accepted, not landed; the number is the next free one when it is built ([features/fact-finds.md](features/fact-finds.md) §6) |
| 2026-12-22 | `0094` | Fact finds (§11.38) landed: the script is written as §11.38 says. The CHECKs are `CK_FactFindVersions_Number`, `_SavingsPerYear` (both or neither), `_SavingsPerYearAmount`, `_Situation`, `_Needs` and `_Experience`; `CK_FactFindLines_Position`, `_Kind` and `_Amount`; `CK_FactFindVersionGoals_Position`, `_AmountCurrency` (both or neither), `_Amount` and `_Importance`. The index is `IX_FactFindVersionGoals_GoalId` |
| 2026-12-22 | `0095`, not written yet | Risk profiles (§11.39): tables `RiskQuestionnaireVersions`, `RiskQuestionnaireProfiles`, `RiskQuestionnaireQuestions`, `RiskQuestionnaireAnswers`, `RiskProfileAssessments` and `RiskProfileAssessmentAnswers`. Accepted, not landed; the number is the next free one when it is built ([features/risk-profiles.md](features/risk-profiles.md) §6) |
| 2026-12-22 | `0095` | Risk profiles (§11.39) landed: the script is written as §11.39 says. The CHECKs are `CK_RiskQuestionnaireVersions_Number`; `CK_RiskQuestionnaireProfiles_Position` and `_ScoreFrom`; `CK_RiskQuestionnaireQuestions_Number` and `_Kind`; `CK_RiskQuestionnaireAnswers_Number`, `_Score` and `_ScoreOrCeiling` (not both); `CK_RiskProfileAssessments_Score`, `_Reason` (set exactly when the profile set is not the worked-out one) and `_Withdrawal` (all three or none). The index of the reads is `IX_RiskProfileAssessments_CustomerId_StatedOn` |
| 2026-12-23 | `0096`, not written yet | Portfolio purpose and asset categories (§11.40): `Instruments.AssetCategoryNote` and the table `InstrumentAssetCategories`; `Portfolios.Description`, `Objective` and `PurposeStatedAt` and the table `PortfolioSuitedProfiles`. Accepted, not landed; the number is the next free one when it is built ([features/portfolio-purpose.md](features/portfolio-purpose.md) §6) |
| 2026-12-23 | `0096` | Portfolio purpose and asset categories (§11.40) landed: the script is written as §11.40 says. The CHECKs are `CK_InstrumentAssetCategories_Category` and `_Percent`; the unique keys are `UQ_InstrumentAssetCategories_InstrumentId_Category` and `UQ_PortfolioSuitedProfiles_PortfolioId_Name`. No back-fill |
| 2026-12-23 | `0097`, not written yet | Advice records (§11.41): tables `AdviceRecords`, `AdviceRecommendations`, `AdviceRecommendationGoals` and `AdviceDecisions`; `FactFindVersions.KeptAt` (§11.38). Accepted, not landed; the number is the next free one when it is built ([features/advice-records.md](features/advice-records.md) §6) |
| 2026-12-23 | `0098`, not written yet | Assignments that follow advice (§11.42): table `AssignmentAdviceLinks`; `AccountPortfolioAssignments.RemovedAt`, `RemovedBy`, `RemovalKind` (§11.6); `Tenants.AssignmentNeedsAdvice`, `AdviceMonths`; `Orders.AdviceRecordId`. Accepted, not landed; the number is the next free one when it is built ([features/advice-assignments.md](features/advice-assignments.md) §6) |
| 2026-12-23 | `0097` | Advice records (§11.41) landed: the script is written as §11.41 says. The CHECKs are `CK_AdviceRecords_Status`, `_Scope`, `_Replaces`, `_ChangeFromEarlier`, `_Given`, `_GivenChannel`, `_Profile` and `_Withdrawal`; `CK_AdviceRecommendations_Position`, `_Action`, `_Portfolio`, `_NewAccount`, `_ProfileMatch` and `_PortfolioJson`; `CK_AdviceDecisions_Outcome`, `_Channel` and `_Note`. The filtered unique index is `UX_AdviceRecommendations_AdviceRecordId_AccountId`. No back-fill |
| 2026-12-23 | `0098` | Assignments that follow advice (§11.42) landed: the script is written as §11.42 says. The CHECKs are `CK_AccountPortfolioAssignments_RemovalKind` and `_Removal`, `CK_AssignmentAdviceLinks_Line` and `CK_Tenants_AdviceMonths`. An index on `LinkedByUserId` too. No back-fill |
| 2026-12-23 | `0099`, not written yet | Disclosure for advice (§11.43): tables `DisclosureStatementVersions`, `DisclosureStatementSections`, `AdviserStatementVersions`, `DisclosureLines`, `DisclosureLineSections`; `Tenants.AdviceNeedsDisclosure`; `AdviceRecords.DisclosureState` (§11.41). Accepted, not landed; the number is the next free one when it is built ([features/advice-disclosure.md](features/advice-disclosure.md) §6) |
| 2026-12-23 | `0100`, not written yet | The advice document (§14): one `Reports` row, `customer-advice-document`. No table, no column and no back-fill. Accepted, not landed; the number is the next free one when it is built ([features/advice-document.md](features/advice-document.md) §6) |
| 2026-12-23 | `0099` | Disclosure for advice (§11.43) landed: the script is written as §11.43 says, which had the two values of `DisclosureState` the other way round. The CHECKs of the acknowledgement and of the withdrawal are of the shape of `AdviceRecords`. Each FK column that no key leads with has an index. No back-fill |
| 2026-12-23 | `0100` | The advice document (§14) landed: the script is written as §14 says. No back-fill |
| 2026-12-23 | `0101`, not written yet | Goal projections (§11.44): tables `ProjectionAssumptionVersions`, `ProjectionAssumptionReturns`, `AdviceProjections` and `AdviceProjectionAccounts`. No column of a table that exists and no back-fill. Accepted, not landed; the number is the next free one when it is built ([features/goal-projections.md](features/goal-projections.md) §6) |
| 2026-12-23 | `0101` | Goal projections (§11.44) landed: the script is written as §11.44 says. No back-fill |

---

## 14. Phase 3 tables — Reports (accepted)

Script `0019_reports.sql`. Field rules: [features/reports.md](features/reports.md) §6.

| Table | Notes |
| --- | --- |
| `Reports` | Platform catalog. No TenantId and no audit. `PublicId` unique, `Code` nvarchar(64) unique, `Name` nvarchar(200), `Function` nvarchar(500), `Scope` nvarchar(20) check `Customer` \| `Book` \| `Tenant` (`Tenant` from `0045`), `AllowedTriggers` nvarchar(200) JSON array, `IsActive` bit default 1. Seed `customer-transactions` (`8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f11`) and `adviser-balances` (`5a9d3c70-2e84-4b1f-8c36-7f1e0a9d5b22`), both `["manual","scheduled"]`. `0045` adds `bank-reconciliation` (`3e7b9d14-6c2a-4f58-b0e1-9a4d2c7f8e33`, `Tenant`, `["manual","scheduled"]`) and `0062` adds `customer-fif` (`7d2f6b48-1a9c-4e35-a7d0-5c8e3b1f9a44`, `Customer`, `["manual"]`; [features/fif-report.md](features/fif-report.md) R1) and `0073` adds `customer-performance` (`2c8f5a36-9e1d-4b74-8a63-1f5d9c2e7b66`, `Customer`, `["manual"]`; [features/performance-report.md](features/performance-report.md) R6), and `0063` adds `customer-income-summary` (`4b6e2d91-3f7a-4c18-9d52-8a1e7c0b6f55`, `Customer`, `["manual"]`; [features/income-summary.md](features/income-summary.md) R15), each when no row has the code. A script of [features/customer-statement.md](features/customer-statement.md) adds `customer-statement` (`9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77`, `Customer`, `["manual","scheduled"]`; R1 there, landed 2026-12-08). A script of [features/funds-under-management-report.md](features/funds-under-management-report.md) adds `funds-under-management` (`1f4c7a92-8d3e-4b65-9c07-6a2e5d8b3c99`, `Tenant`, `["manual","scheduled"]`; R22 there, accepted 2026-12-10, landed 2026-12-10). A script of [features/fee-income-report.md](features/fee-income-report.md) adds `fee-income` (`5d8a2f60-3c1e-4a97-b2d4-9e6f1c7a3baa`, `Tenant`, `["manual","scheduled"]`; R22 there, accepted 2026-12-10, landed 2026-12-10). A script of [features/custodian-reconciliation-report.md](features/custodian-reconciliation-report.md) adds `custodian-reconciliation` (`8b2e6d47-4f9a-4c13-a8e5-7d0c2f6a1ebb`, `Tenant`, `["manual","scheduled"]`; R1 there, accepted 2026-12-11, landed 2026-12-11). A script of [features/advice-document.md](features/advice-document.md) adds `customer-advice-document` (`b84d2f17-5c3a-4e69-9a0d-7f1c6e2b3d45`, `Customer`, `["event"]`; R1 there, accepted and landed 2026-12-23); it adds no table and no column, and its executions use `ReportExecutions.EventKey`. |
| `TenantReports` | `TenantId` + `ReportId` unique. Presence = configured for that tenant. No auto-grant. No audit. Development / TestAppHost `TestSeed` and `webapi --seed-demo` grant the seven seeded reports to the demo tenant, the seventh `customer-statement` ([features/customer-statement.md](features/customer-statement.md) R37, landed 2026-12-08). A ninth grant is `funds-under-management` ([features/funds-under-management-report.md](features/funds-under-management-report.md) R45; accepted 2026-12-10, landed 2026-12-10). A tenth grant is `fee-income` ([features/fee-income-report.md](features/fee-income-report.md) R44; accepted 2026-12-10, landed 2026-12-10). An eleventh grant is `custodian-reconciliation` ([features/custodian-reconciliation-report.md](features/custodian-reconciliation-report.md) R20; accepted 2026-12-11, landed 2026-12-11). Idempotent on that pair. |
| `ReportSchedules` | `PublicId` unique, `ReportId`, `TenantId`, `ParametersJson` nvarchar(max), `IsActive`, `Cron` nvarchar(100). Index `(TenantId, ReportId)`. RowVersion + audit. `ParametersJson` may name a schedule period in `period`; the execution of a run holds dates ([features/report-schedule-period.md](features/report-schedule-period.md), landed 2026-12-08). |
| `ReportExecutions` | `PublicId` unique, `ReportId`, `ScheduleId` nullable, `TenantId`, `TriggerKind` nvarchar(20) check `Manual` \| `Scheduled` \| `Event`, `Status` nvarchar(20) check `Queued` \| `Running` \| `Succeeded` \| `Failed`, `ParametersJson` nvarchar(max), `AsOf` nullable, `TriggeredByUserId` nullable, `ResultStorageKey` nvarchar(500) nullable, `ErrorMessage` nvarchar(2000) nullable. Index `(TenantId, ReportId)`. RowVersion + audit. FKs do not cascade. |
| `ReportBatches` | Accepted 2026-12-08, landed 2026-12-09 ([features/report-batches.md](features/report-batches.md) §6). `PublicId` unique, `TenantId`, `ReportId`, `ScheduleId` nullable, `TriggerKind` check `Manual` \| `Scheduled`, `ParametersJson`, `TriggeredByUserId` nullable, `StartedAt`, `StartFailedAt`, `StartError` nullable. A schedule if and only if `Scheduled`, a person if and only if `Manual`. Composite tenant keys. RowVersion + audit. |
| `ReportBatchItems` | Accepted 2026-12-08, landed 2026-12-09. `TenantId`, `BatchId`, `CustomerId`, `ExecutionId`. Unique `(BatchId, CustomerId)` and `(ExecutionId)`. Composite tenant keys to the batch, the Customer and the execution. |
| `CustomerAutomaticReports` | Accepted 2026-12-08, not landed. `TenantId`, `CustomerId`, `ReportId`, `Enabled bit`. Unique `(TenantId, CustomerId, ReportId)`. No row means off. RowVersion + audit. |
| `ReportSchedules.EveryCustomer`, `ReportExecutions.FailureKind` | Accepted 2026-12-08, landed 2026-12-09. `bit NOT NULL DEFAULT 0`; `nvarchar(20) NULL`, check `Refused` \| `Faulted`, set only when `Status` is `Failed`. |
| `ReportExecutions.EventKey` | Accepted 2026-12-09, landed 2026-12-09 ([features/trade-confirmation.md](features/trade-confirmation.md) §6). `nvarchar(100) NULL`. Check: set if and only if `TriggerKind` is `Event`. Unique `(TenantId, ReportId, EventKey)` where it is not null and `Status` is not `Failed`; index `(TenantId, EventKey)` where it is not null. The same script inserts the catalog row `customer-trade-confirmation`. |

`ResultStorageKey` is the relative file key `{tenantPublicId}/{executionPublicId}.pdf`. PDF bytes live on the Aspire-mounted volume shared by `worker` and `webapi`, not in SQL.

Hangfire tables are created by Hangfire in schema `Hangfire` (documented exception to script-only schema).

### 14.1 Outbox (accepted — ADR 0018, features/outbox.md)

Script `0020_outbox.sql`. Table `OutboxMessages` in the application schema (not `Hangfire`).

| Column | Notes |
| --- | --- |
| `Id` | uniqueidentifier |
| `Type` | `nvarchar(200)`. Event class full name |
| `Payload` | `nvarchar(max)`. Serialised domain event |
| `OccurredAt` | datetimeoffset |
| `TenantId` | nullable |
| `Status` | `nvarchar(20)` check `Pending` \| `Processing` \| `Processed` \| `Failed` \| `DeadLettered` |
| `ProcessedAt` | nullable |
| `Error` | `nvarchar(2000)` nullable |
| `RetryCount` | int |
| audit + `RowVersion` | `RowVersion` used when claiming |

Index `(Status, OccurredAt)`. No FK. No `JobId`, `CorrelationId`, or `AggregateId`.

### 14.2 FX Rates (accepted — ADR 0019, features/fx-rates.md)

Script `0021_fx_rates.sql`. Table `FxRates` in the application schema. Platform data, no `TenantId`.

| Column | Notes |
| --- | --- |
| `BaseCurrency` | `char(3)` FK → `Currencies.Code` (RESTRICT) |
| `QuoteCurrency` | `char(3)` FK → `Currencies.Code` (RESTRICT) |
| `Rate` | `decimal(18,8)`. How many QuoteCurrency per 1 BaseCurrency |
| `AsOfDate` | `date`. Date the source published |
| `Source` | `nvarchar(50)`. `'Frankfurter'` |
| `FetchedAt` | `datetimeoffset`. When the job wrote the row |

PK `(BaseCurrency, QuoteCurrency, AsOfDate)`. Index on `FetchedAt`. No PublicId. No RowVersion. No audit columns beyond `FetchedAt`. No seed in the script — the hourly job populates it. Development / TestAppHost uses `TestSeed` with round, obviously-fake rates.

Hourly Hangfire job (UTC) fetches actual directed pairs for active catalog currencies when today's UTC date is not already stored for every pair. One Frankfurter call per base (`/v2/rates?base=X&quotes=...`). On the same `AsOfDate`, update `Rate` and `FetchedAt`. Fetch failure logs and leaves previous rows. `IFxRate` reads the table: same currency = 1; no row for the pair → `FxRateNotFoundException` (carries base, quote, as-of).

### 14.3 Instrument Prices (accepted — features/instrument-prices.md)

Script `0022_instrument_prices.sql`. Table `InstrumentPrices` in the application schema. Platform data, no `TenantId`.

| Column | Notes |
| --- | --- |
| `InstrumentId` | `int` FK → `Instruments.Id` (RESTRICT) |
| `Price` | `decimal(18,8)`. In the instrument’s QuoteCurrency |
| `AsOfDate` | `date`. Date the source published |
| `Source` | `nvarchar(50)`. `'EODHD'`, or the adapter name of a market data connection (`'Simulator'`), or `'UnitPrice'` on a row of the unit Instrument of a managed fund, which the platform inserts when it publishes a unit price (§11.48; accepted 2026-12-25, landed 2026-12-26) |
| `FetchedAt` | `datetimeoffset`. When the job wrote the row |

PK `(InstrumentId, AsOfDate)`. Index on `FetchedAt`. No PublicId. No RowVersion. No audit columns beyond `FetchedAt`. No seed in the script — the daily job populates it. Development / TestAppHost uses `TestSeed` with round, obviously-fake prices (several instruments per seed currency).

Daily Hangfire job at 12:00 UTC fetches EOD prices from EODHD for instruments that are active in at least one tenant when today's UTC date is not already stored for every active instrument. Same symbol + quote currency across tenants is fetched once and written to every matching `InstrumentId`. On the same `AsOfDate`, update `Price` and `FetchedAt`. Fetch failure logs and leaves previous rows. `IMarketData` reads the table: latest row with `AsOfDate` ≤ requested date (or today if omitted); no row → empty (not 0).

History ([features/market-data-history.md](features/market-data-history.md) §6): `InstrumentPrices` and `FxRates` hold a row for every source date from the history floor date (`MarketDataHistory:FloorDate` on `worker`), not only from the first run. A row whose `AsOfDate` is two or more days before the platform's UTC date is final: it is never updated or deleted, and a missing one may be inserted. `FetchedAt` of a final row is the time it was last written. No script; both primary keys serve the range reads. Growth: about 250 price rows per instrument and 365 rate rows per directed pair a year.

Simulated instruments ([features/simulated-instruments.md](features/simulated-instruments.md) §6.1): an instrument whose symbol ends with a market data connection's suffix gets its rows from that connection's `worker` job, not from EODHD: `Source` = the adapter name (`Simulator`), `AsOfDate` = the platform's UTC date at the run (never the party's date). The table does not change. Script `0049_market_data_feeds.sql` adds `MarketDataFeeds`, platform data with no `TenantId`:

| Column | Notes |
| --- | --- |
| `Connection` | `nvarchar(50)`. The configured connection name |
| `Kind` | `int`. `MarketDataFeedKind`, CHECK 0–1 (`Prices`, `CorporateActions`; `0050`) |
| `Cursor` | `nvarchar(500) NULL`. Not used by `Prices`; the party's cursor of the `CorporateActions` feed |
| `LastSucceededAt`, `LastFailedAt` | `datetimeoffset NULL` |
| `LastFailure` | `int NULL`. `MarketDataFailure`, CHECK 0–5 (`InvalidItem` = 5; `0050`) |
| `RowVersion` | `rowversion` |

PK `(Connection, Kind)`. No FK: a connection lives in configuration.

### Change log

| Date | Change |
| --- | --- |
| 2026-10-14 | Reports tables accepted (`0019_reports.sql`). |
| 2026-10-15 | `0019_reports.sql` landed. AllowedTriggers is a JSON array. No grant rows in the script. |
| 2026-10-16 | Demo tenant grants for both seeded reports live in `TestSeed`, not in `0019_reports.sql`. |
| 2026-11-01 | Proposed `OutboxMessages` columns recorded (ADR 0018). No script yet. |
| 2026-11-01 | Outbox feature accepted. Script name `0020_outbox.sql`. Lengths and index locked. |
| 2026-11-02 | FX rates accepted. Script name `0021_fx_rates.sql`. Table `FxRates`. ADR 0019. |
| 2026-11-02 | `0021_fx_rates.sql` landed. No seed rows in the script. |
| 2026-11-02 | Instrument prices accepted. Script name `0022_instrument_prices.sql`. Table `InstrumentPrices`. Source Twelve Data. |
| 2026-11-08 | Source switched to EODHD. Column value `'EODHD'`. |
| 2026-11-08 | Instrument price sync runs daily at 12:00 UTC. |
| 2026-11-02 | `0022_instrument_prices.sql` landed. No seed rows in the script. TestSeed writes the fake prices. |
| 2026-11-21 | `CK_Reports_Scope` accepts `Tenant`; `0045` inserts the third catalog row `bank-reconciliation` ([features/bank-reconciliation.md](features/bank-reconciliation.md)). |
| 2026-11-22 | Simulated instruments (`0049`): `MarketDataFeeds`; `InstrumentPrices.Source` also holds `Simulator` ([features/simulated-instruments.md](features/simulated-instruments.md)). |
| 2026-12-24 | `0102`, not written yet | Review of advice (§11.45): tables `AdviceReviewReasons`, `AdviceReviewDecisions` and `AdviceReviewChecks`; seven columns on `Tenants`, with the starting values on every row. No reason is back-filled. Accepted, not landed; the number is the next free one when it is built ([features/advice-review.md](features/advice-review.md) §6) |
| 2026-12-24 | `0102` | Review of advice (§11.45) landed: the script is written as §11.45 says, with an index on each FK column that had none. No back-fill of a reason |
| 2026-12-25 | `0103` | Who stated the purpose of a portfolio (§11.40): `Portfolios.PurposeStatedByUserId` and `PurposeStatedByName`, with a tenant composite FK, an index and a CHECK. No back-fill. Accepted and landed ([features/portfolio-purpose.md](features/portfolio-purpose.md) R20) |
| 2026-12-25 | `0104` | Managed funds (§11.46): table `ManagedFunds`; `Accounts.CustomerId` nullable and `Accounts.ManagedFundId` with two CHECKs and a filtered unique index (§11.3); `ManagedFundId` on `ClientMoneyAccounts` (§11.8) and `SafekeepingAccounts` (§11.20), each with its filtered unique indexes; `CorporateActionEntitlements.ReceiptLineId` and `ReceivedAmount` (§11.15); one more value in the CHECKs on `MatchMethod` and `UnmatchedReason` of `BankStatementLines` (§11.9). No back-fill. Accepted and landed; the number is the next free one when it is built ([features/managed-funds.md](features/managed-funds.md) §6) |
| 2026-12-25 | `0105` | Fund valuations (§11.47): tables `FundValuations` and `FundValuationLines`; `ManagedFunds.ValuedThrough` (§11.46); five fund counts on `ValuationRuns` with two CHECKs (§11.22); unique `(TenantId, Id)` on `CorporateActionEntitlements` (§11.15). No back-fill. Accepted, landed 2026-12-26 ([features/fund-valuation.md](features/fund-valuation.md)) |
| 2026-12-25 | `0106` | Fund units (§11.48): tables `UnitPricingSettings`, `UnitRegisterLines` and `UnitPrices`; `ManagedFunds.LaunchPrice` and `PricedThrough` with two CHECKs (§11.46); `Instruments.ManagedFundId` with a filtered unique index (§11.1); three counts on `ValuationRuns` (§11.22); `InstrumentPrices.Source` also holds `UnitPrice` (§14.3). Accepted, landed 2026-12-26 ([features/fund-units.md](features/fund-units.md)) |
| 2026-12-26 | `0107` | Fund dealing (§11.49): tables `DealingInstructions`, `DealingSettlements` and `TransactionUnitDealingDetails`; columns on eight tables; more values in the CHECKs of `Transactions`, `OutgoingPayments`, `BankStatementLines`, `FundValuationLines`, `UnitPrices` and `BankReconciliationItems`; one `Reports` row. Accepted, landed 2026-12-26 ([features/fund-dealing.md](features/fund-dealing.md)) |
| 2026-12-26 | `0108` | Fund charges (§11.50): tables `ManagementFeeRates`, `FundExpenses`, `FundChargeAccruals`, `FundChargePayments` and `FirmBankAccounts`; columns on `FundValuationLines` (whose `AccountId` may be null), `TransactionFeeDetails`, `OutgoingPayments`, `BankStatementLines` and `ValuationRuns`; more values in their CHECKs and in those of `Transactions`; the function text of the `Reports` row `fee-income`. Accepted, landed 2026-12-26 ([features/fund-charges.md](features/fund-charges.md)) |
| 2026-12-27 | `0109` | Fund pricing errors (§11.51): tables `PricingErrors`, `PricingErrorDays`, `PricingErrorDeals` and `PricingErrorCompensationLines`; columns on `UnitPricingSettings`, `UnitRegisterLines`, `FundValuationLines`, `BankStatementLines` and `ValuationRuns`; more values in their CHECKs and in those of `Transactions` and `DealingSettlements`; two `Reports` rows. Accepted, landed 2026-12-27 ([features/fund-pricing-errors.md](features/fund-pricing-errors.md)) |
| 2026-12-27 | `0110` | Fund income (§11.52): tables `FundTaxSettings`, `FundIncomes` and `FundIncomeLines`; `ManagedFunds.IncomeThrough` (§11.46); three counts on `ValuationRuns` (§11.22); unique `(TenantId, Id)` on `StoredValuationLines` (§11.22). No back-fill. Accepted 2026-12-27, landed 2026-12-28 ([features/fund-income.md](features/fund-income.md)) |
| 2026-12-28 | `0111` | Fund tax (§11.53): tables `CustomerInvestorRateNotices`, `FundAttributions`, `FundAttributionLines`, `FundTaxQuarters` and `FundTaxLines`; columns on `ManagedFunds`, `UnitRegisterLines`, `FundValuationLines`, `BankStatementLines`, `PricingErrorDeals` and `ValuationRuns`; more values in their CHECKs and in that of the source kind of `Transactions`. Accepted 2026-12-28, landed 2026-12-28 ([features/fund-tax.md](features/fund-tax.md)) |
| 2026-12-28 | `0112` | Fund tax statements (§11.54): table `InlandRevenueFiles`; an IRD number on `CustomerTaxProfiles` and on `FundTaxSettings`; three `Reports` rows. No back-fill. Accepted 2026-12-28, landed 2026-12-28 ([features/fund-tax-statements.md](features/fund-tax-statements.md)) |
| 2026-12-29 | `0113` | Fund update (§11.55): tables `FundUpdateSettings`, `FundKeyPersonnel`, `FundTargetInvestmentMixes`, `FundTargetInvestmentMixRows` and `FundUpdateReleases`; one `Reports` row. No back-fill. Accepted 2026-12-29, landed 2026-12-29 ([features/fund-update.md](features/fund-update.md)) |
| 2026-12-29 | `0114` | Fund limits (§11.56): tables `FundLimitChecks`, `FundLimitCheckLines`, `FundLimitBreaches` and `FundLimitBreachAssessments`; columns on `FundTargetInvestmentMixRows`, `FundTaxSettings`, `ManagedFunds` and `ValuationRuns`; one `Reports` row. No back-fill. Accepted 2026-12-29, landed 2026-12-29 ([features/fund-limits.md](features/fund-limits.md)) |
| 2027-01-02 | `0115` | The end of a dividend (§11.15): five columns with two FKs and a CHECK on `CorporateActions`, its `EffectiveAt` CHECK replaced, and the `Reason` CHECK of `CorporateActionEntitlements` widened, with a second CHECK. No back-fill ([features/dividends.md](features/dividends.md) §4.14) |
| 2027-01-02 | `0116` | The payments of the tax of a fund (§11.53): tables `FundTaxPayments` and `FundTaxPaymentParts`; `PaidAmount` on `FundTaxQuarters`, which loses the line, the Transaction and the person of its payment; `FundTaxPaymentId` in the place of `FundTaxQuarterId` on `BankStatementLines`. Back-fill of the payments recorded before ([features/fund-tax.md](features/fund-tax.md) R29, R46) |

---

## 15. Simulator database

Owner: [features/simulator.md](features/simulator.md) §6.2, [ADR 0021](adr/0021-outside-parties-behind-ports.md) rule 22.

- Database `MyWealthSimulatorDb` on the same SQL Server as `MyWealthDbV2`. Connection string `ConnectionStrings:MyWealthSimulatorDb`, given only to `simulator`.
- Scripts in `database/simulator/NNNN_*.sql`, numbered from `0001`, recorded in that database's own `SchemaVersions`. Applied only by `simulator` at its start-up, with the same schema applicator (moved to `src/Schema`). Never applied to `MyWealthDbV2`; platform scripts are never applied to it.
- No platform host connects to it, and the simulator does not connect to `MyWealthDbV2`. No cross-database query, view or synonym.
- S0 tables: `World` (one row, `CHECK (Id = 1)`) and `ControlLog`. Each party (S1–S4) adds its tables with its own amendment.
- S1 receipts ([features/deposit-matching.md](features/deposit-matching.md) §6.3, accepted and landed 2026-11-20; `0003_bank.sql`): `BankAccounts` (account number unique), `BankLines` (outside id unique; available-at instant), `BankFeedPlaces` (one row per place in an account's feed, two for a line delivered twice), and `World.NextLineNumber`. A reset empties the three bank tables.
- S1 payments ([features/withdrawals.md](features/withdrawals.md) §6.3, accepted 2026-11-20, landed 2026-11-21; `0004_bank_payments.sql`): `BankPayments` (payment id unique; `(BankAccountId, InstructionId)` unique, with the request hash), `BankLines` gains `EndToEndId`, `ReturnOfLineId` and `ReturnReason`, and `World` gains `NextPaymentNumber`, `BankPaymentMode` and `BankPaymentRejectReason`. A reset empties `BankPayments` and sets the mode to `Execute`.
- S1 returns and recalls ([features/bank-returns.md](features/bank-returns.md) §6.2, accepted and landed 2026-11-21; `0005_bank_returns.sql`): `BankPayments.PayeeAccountNumber` and `PayeeName` become NULL and `BankPayments` gains `ReturnOf` (the outside id as sent) and `ReturnOfLineId` (FK `BankLines`, the line when the account has it), with a CHECK of exactly one of a payee and `ReturnOf`. A recall is a `BankLines` row with `ReturnOfLineId`. A reset is unchanged.
- S1 balances ([features/bank-reconciliation.md](features/bank-reconciliation.md) §6.2, accepted and landed 2026-11-21; `0006_bank_balances.sql`): `BankLines.OmitFromFeed bit NOT NULL DEFAULT 0`. The feed's `balance` and the account list's `statementBalance` are computed from the lines and their places, not stored. A reset is unchanged.
- S1 trust interest ([features/interest-run.md](features/interest-run.md) §6.3, accepted 2026-11-22; `0007_bank_line_kind.sql`): `BankLines.Kind int NOT NULL DEFAULT 0` (`0` transfer, `1` interest), CHECK 0–1. Existing lines are transfers. A reset is unchanged.
- S4 market, data vendor half ([features/simulated-instruments.md](features/simulated-instruments.md) §6.2, accepted 2026-11-22; `0008_market.sql`): `MarketInstruments` (symbol unique, ending in `.SIM`; currency; `DailyMovePercent decimal(5,2)` CHECK 0–20; the current `Price decimal(18,4)` CHECK `> 0` and its `PriceDate`; RowVersion) and `MarketPrices` (PK `(InstrumentId, PriceDate)`, FK `MarketInstruments`, `Price` CHECK `> 0`, `IsSet bit` for a price the operator typed). A reset empties both and adds the standing instruments again.
- S4 market, issuer half ([features/corporate-actions.md](features/corporate-actions.md) §6.2, accepted 2026-11-22; `0009_market_corporate_actions.sql`): `MarketCorporateActions` (`Number` unique, the `n` of the party action id; FK `MarketInstruments`; `Kind` CHECK 0–2; ratio; dates; `Status` CHECK 0–2; current `Version`; `RowVersion`) and `MarketCorporateActionVersions` (`Id bigint` identity, the place in the feed; FK the action; `Version`, `Status`, ratio and dates; UQ `(ActionId, Version)`). A reset empties both.
- S2 broker ([features/orders.md](features/orders.md) §6.2, accepted 2026-11-23; `0010_broker.sql`): `BrokerSettings` (one row: order mode, fill percent, reject reason, slippage percent, settlement days), `BrokerOrders` (`Number` unique, the `n` of the broker order id; `ClientOrderId` unique; body hash; symbol, currency, side, quantity, price limit, reference price; `Status` CHECK 0–4; filled quantity; accepted day), `BrokerFills` (`Number` unique, the `n` of the contract note; FK the order; quantity, price, trade date, settlement date, settled flag) and `BrokerReports` (`Id bigint` identity, the place in the feed; kind; FK the order and the fill). A reset empties the three and restores the settings.
- S2 broker settlements and broken trades ([features/trade-settlement.md](features/trade-settlement.md) §6.2, accepted 2026-11-23; `0011_broker_settlement.sql`): `BrokerSettings.SettlementMode` (CHECK 0–1, default `Pay`), `BrokerOrders.SettlementAccount`, `BrokerSettlements` (`Number` unique, the `n` of the settlement id; settlement account, currency, settlement date, net, fill count, paid amount), `BrokerFills.Broken` and `SettlementId`, `BrokerReports.SettlementId`, and the `Kind` CHECK widened to the two new kinds.
- S3 custodian ([features/in-kind-transfers.md](features/in-kind-transfers.md) §6.3, accepted 2026-11-24; `0012_custodian.sql`): `CustodianAccounts` (account number unique), `CustodianMovements` (`Number`, its place in the account's feed, `OmitFromFeed`), `CustodianTransfers` (`InstructionId` unique with the account, the body and its hash, status, mode at receipt), `CustodianSettings` (one row: transfer mode, reject reason, rounding mode); `BrokerOrders.SafekeepingAccount nvarchar(34) NULL`.
- S3 and S4 dividends ([features/dividends.md](features/dividends.md) §6.2, accepted 2026-11-24; `0014_dividends.sql`): `MarketCorporateActions` and `MarketCorporateActionVersions` get nullable ratios, `Kind` 0–3 and the five term columns, and `MarketCorporateActions.PaidOn`; `CustodianAccounts.IncomeAccountNumber`; `CustodianDividendPayments` (one per dividend and custodian account: entitled position, election, shares, cash, status `Due`, `Held`, `Paid`, the bank line and movement); `CustodianRejectedElections`; `CustodianSettings.IncomeMode`.
- Screening provider ([features/due-diligence-screening.md](features/due-diligence-screening.md) §6.2, accepted 2026-12-14, landed 2026-12-15; `0015_screening.sql`): `ScreeningEntries` (`EntryId` unique, the kind, the names, the date of birth, the country, the list name, the detail, `RemovedAt`), `ScreeningChecks` (`CheckId` unique, what was asked, `Reference` unique, the stored answer) and `ScreeningSettings` (one row: `Mode`).
- Identity check provider ([features/due-diligence-identity-checks.md](features/due-diligence-identity-checks.md) §6.2, accepted 2026-12-16, landed 2026-12-16; `0016_identity_checks.sql`): `IdentityRecords` (`RecordId` unique, the source, the names, the date of birth, the document, the detail, `RemovedAt`), `IdentityChecks` (`CheckId` unique, a hash of the body, what was asked with the document number masked, `Reference` unique, the stored answer) and `IdentityCheckSettings` (one row: `Mode`).
- Development: Aspire creates the database. VPS: created by hand once, like `MyWealthDbV2` ([deployment.md](deployment.md) §15).

