---
title: Accounts
status: accepted
language: en
owner: ""
created: 2026-09-21
last_updated: 2026-12-26
related:
  - ../function-plan.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../architecture.md
  - ../adr/0004-money-as-decimal-with-currency.md
  - ../adr/0009-currencies-catalog.md
  - ../adr/0011-ledger-cash-holdings-reversal.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - instruments.md
  - customers.md
  - posting.md
  - account-custody-mode.md
  - ../adr/0020-account-custody-mode.md
  - custody-modes.md
  - tenant-custody-modes.md
  - client-money-accounts.md
  - deposit-matching.md
  - withdrawals.md
  - account-closure.md
  - interest-run.md
  - dividends.md
  - due-diligence-file-and-register.md
  - compliance-role.md
  - managed-funds.md
  - fund-dealing.md
---

# Accounts

Account container on `webapi`: list / get / open / rename / close / reopen. Second Phase-2 ledger slice. Adds script `0012_accounts.sql`, policies `accounts.read` / `accounts.create` / `accounts.manage`, aggregate `Account`, and the Disable-Customer open-account guard.

No balance column is stored. [posting.md](posting.md) computes `cashBalance` on list/get and adds `GET /accounts/{id}/cash-balance`. Every Account has a custody mode, `External` or `Custodial` ([account-custody-mode.md](account-custody-mode.md)); what a Custodial account accepts (transaction types, `bookedAt`, transfers, portfolios) is in [custody-modes.md](custody-modes.md) §4, not in this file.

**Status is `accepted` and landed.** This file states the rules as they are today. §12 lists what changed here, by date.

Landed in GitHub `louis297/MyWealthV2` master 2026-09-21, last slice commit `3e8b8f3`. Slice commits `1b7f4af` … `3e8b8f3` (`0012_accounts.sql`, `/accounts`, Disable-Customer guard, TestSeed). Depends on accepted [instruments](instruments.md) (landed `9ea2f2a`) and the IsActive rename (`bbd0f26`, `0011`) only as prior slices. Accounts do not reference `InstrumentId`.

---

## 1. Summary

A TenantAdmin or Adviser opens an account under a **Customer** in the current tenant (`name`, `type`, `currency`, `customerId`). SystemAdmin does the same for a chosen tenant (`tenantId` on create and on the list query). `Type` and `Currency` are immutable after open. `Currency` is the cash-book currency (must be an enabled platform code). Phase 2 may open **Bank, Cash, Brokerage, Other** only. Property and Credit stay reserved type names; the body must not select them.

The container is per-Customer, not per-Adviser. Adviser visibility is the existing `AdviserId` assignment — no second adviser FK on Account. Customer receives 403. TenantAdmin / Adviser crossing tenants or an Adviser touching an unassigned Customer → 404. SystemAdmin may read and write any tenant’s row (Scalar now; Back Office later). Adviser Portal has no Accounts page in this slice.

Close / reopen change `Status` (`Open` ↔ `Closed`). `IsActive` follows: Open = 1, Closed = 0. Never an `IsEnabled` column. Never write `IsActive` from HTTP. No physical delete. Disable Customer rejects while any account for that person is still active (guard added here; the customers spec reserved it).

Confirmed 2026-09-21: (1) Adviser may read / open / rename / close / reopen accounts of assigned Customers; (2) HTTP verbs are close / reopen; (3) TestSeed creates demo Customer `customer@localhost` when the demo tenant exists.

An account belongs to one Customer or to one managed fund. This file is about an Account of a Customer, which `POST /accounts` opens. An Account of a managed fund is a **fund account**: it is opened on its fund, and what it takes and refuses is in [managed-funds.md](managed-funds.md) ([managed-funds.md](managed-funds.md) R10 to R15; accepted and landed 2026-12-25).

---

## 2. Scope

**In**

- Application: `CreateAccount`, `UpdateAccount`, `CloseAccount`, `ReopenAccount`, `GetAccounts`, `GetAccountById`
- Application: Disable Customer rejects while the Customer has an active account (handler / guard on the existing `DisableCustomer` path)
- Domain: `Account` aggregate; `AccountType` (all six names); `AccountStatus` (`Open` / `Closed`)
- Script `0012_accounts.sql` + EF mapping
- Policies `accounts.read`, `accounts.create`, `accounts.manage` (register on ADR 0013 Phase-2 list)
- `webapi` `/accounts` (root, not under `/users`)
- List envelope + `enabledOnly` (filters `IsActive`) + optional `customerId` / `type` + isolation tests
- `TestSeed` rows for Development / TestAppHost (not the schema script)

**Out**

- Cash ledger, holdings, postings, Opening, reversals, net worth, Dashboard
- Balance, quantity, or price on the account row
- Institution name, account number, sort code, IBAN
- A hand-edited `CurrentValue`
- Selecting Property or Credit
- Changing `Type` or `Currency` after open
- Close-and-liquidate (still open; this slice always allows close because there is no cash / holding yet)
- Physical delete
- Customer Portal or ledger-write for Customer

- Adviser Portal Accounts page (portal cut later)
- SystemAdmin ledger screens on `adviser-portal`
- Empty Holding / Journal / CashLedger tables “for later”
- Seeding accounts from `0012_accounts.sql` or in Production
- Reopening Phase 1 people routes for SystemAdmin

---

## 3. Stories

1. As an Adviser I open a Bank / Cash / Brokerage / Other account under an assigned Customer so later cash and holdings have a container.
2. As a TenantAdmin I open the same way for any Customer in my firm, and I rename, close, or reopen that account.
3. As an Adviser I list and open accounts for assigned Customers (default = all rows, each item has `status` and `isActive`; `enabledOnly=true` for active only).
4. As an Adviser I cannot see or write another Adviser’s Customer’s account (404).
5. As a TenantAdmin in another firm I receive 404 for someone else’s account id.
6. As a SystemAdmin I list / open / rename / close accounts for a chosen tenant on Scalar (and later Back Office), not on Adviser Portal.
7. As a Customer I receive 403 on every `/accounts` verb.
8. As a TenantAdmin I cannot disable a Customer who still has an active account (400). Closed accounts do not block disable.
9. As a later cash / holdings slice I attach postings to `AccountId` only. Bank and Cash must refuse holdings when that slice exists.

---

## 4. Rules

| ID | Rule |
| --- | --- |
| R1 | Missing / dead Bearer → 401, never 302. Policy fail → 403. For TenantAdmin / Adviser: other-tenant, unassigned Customer, or missing id → 404, not 403. SystemAdmin: missing id → 404; another tenant’s id is allowed. A ComplianceOfficer holds `accounts.read` and none of the permissions that write: it reads the rows of the whole Tenant, as a TenantAdmin does, and a row of another Tenant or an unknown id → 404 ([compliance-role.md](compliance-role.md) R9, R12; accepted 2026-12-17, landed 2026-12-17). A fund account is in scope for a caller who holds `managed-funds.read` and whose Tenant is the fund's, and for a SystemAdmin, who reads the fund accounts of any Tenant; a write on it needs `managed-funds.manage` beside the permission of its route. For every other caller a fund account is an account that is not theirs: 404, never 403, on every route that takes an Account id, and no row of it in any list. The scope of an Account of a Customer does not change ([managed-funds.md](managed-funds.md) R13; accepted and landed 2026-12-25). |
| R2 | Path `{id}` and JSON `id` are `PublicId`. Internal ints never appear. Create returns `201 { "id" }` only. |
| R3 | Routes live at `/accounts`. Not under `/users`. Not `/users/customers/{id}/accounts`. |
| R4 | TenantAdmin / Adviser: tenant = current user’s `TenantId`. Create / list body or query must **not** include `tenantId` (400). Missing current tenant → 404. Current tenant disabled → 403 on every verb, reads included (identity-auth §4.5). SystemAdmin naming a disabled tenant on **create** → 400 `disabled` / `target=tenant`. |
| R4a | SystemAdmin: no tenant on the token. Create **requires** `tenantId` (tenant PublicId). List **requires** `tenantId`. Omitted → 400. Unknown tenant → 404. Get / PUT / close / reopen use the account PublicId only and may cross tenants. |
| R5 | An account belongs to one Customer or to one managed fund of its tenant, never to both and never to neither. The owner is set when the account is opened and never changes. `POST /accounts` opens an Account of a Customer: `customerId` is the Customer PublicId. Target must exist, Role = Customer, same tenant; else 404. Adviser: that Customer must be assigned to the caller; else 404. A body with `managedFundId` → 400 `errors.ManagedFundId`, `A fund account is opened on its fund.` A fund account is opened by `POST /managed-funds/{id}/accounts` ([managed-funds.md](managed-funds.md) R10, R12; accepted and landed 2026-12-25). |
| R6 | Create or reopen while the Customer is Disabled → 400 `disabled` / `target=user` (api-design §4.1). Close / rename / get / list of existing rows still work. Create or reopen of a **Custodial** account also needs a Customer who is not restricted (400 `customer_restricted`) and whose due diligence record is approved (400 `due_diligence_not_approved`), in that order: on a create after the checks of R22, on a reopen after the Disabled-Customer check. An External account needs neither ([due-diligence-decision.md](due-diligence-decision.md) R26, R27, R33; accepted 2026-12-14, landed 2026-12-14). Create or reopen of an account of either custody mode for a Customer whose business relationship has ended is refused with 400 `business_relationship_ended`, before those two checks, until a TenantAdmin withdraws the end ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R7; accepted 2026-12-16, landed 2026-12-17). Every check of this rule reads the Customer, so it applies to an Account of a Customer only. A fund account has no Customer: it is opened on the checks of its own rule, and its reopen needs an Open fund (else 400, `The fund is closed.`) ([managed-funds.md](managed-funds.md) R12, R14; accepted and landed 2026-12-25). |
| R7 | `Name` is the display name. Required, 1–200, trim, preserve caller casing. Duplicate names under one Customer are allowed. |
| R8 | `Type` required on create. Phase 2 allowed: `Bank`, `Cash`, `Brokerage`, `Other`. `Property` or `Credit` → 400. Unknown value → 400. Immutable after create. Body on PUT that includes `type` → 400. `custodyMode` is required too (R22). |
| R9 | `Currency` required on create. Must exist in `ICurrencyCatalog` and be **enabled**. Stored upper-case `char(3)`. Immutable after create. Body on PUT that includes `currency` → 400. This is the cash-book currency, not instrument quote currency. |
| R10 | A later disable of that catalog currency does not rewrite `Currency`. New opens still require an enabled code. |
| R11 | Account has **both** `Status` and `IsActive`. `Status` is the machine: `Open` / `Closed`. `IsActive` is derived: `Open` → 1, `Closed` → 0. Close / reopen are `POST …/close` and `POST …/reopen`. Not fields on PUT. Create lands `Open` / `IsActive = 1`. HTTP never accepts `status` or `isActive` as a writable body field. |
| R12 | HTTP idempotent: already closed + close, or already open + reopen → 204, no second event. |
| R13 | PUT / close / reopen require `rowVersion`. Conflict 409. Missing 400. Same encoding as people / instruments. |
| R14 | PUT updates `name` only. Other fields in the body → 400. A body that carries `custodyMode`, `depositReference` or `reinvestDividends` → 400. |
| R15 | No physical delete. Close is the only way to take a row out of “open” pickers. |
| R16 | **Close.** `CloseAccount` rejects while cash `SUM ≠ 0` or any holdings quantity remains (400 ordinary `errors`; [posting.md](posting.md) R12, [holdings.md](holdings.md) R16). Both flat (including never booked) may close. Do not write cash or holdings inside `Account.Close()`. An Open **Custodial** account is closed only through an account closure, which pays out the balance as a withdrawal, writes off a remainder below the minor unit and closes the Account (account-closure R7–R9, R17): `POST /accounts/{id}/close` on it → 400 with the message `A Custodial account is closed with an account closure.` under the empty `errors` key, for every caller, SystemAdmin included (account-closure R22). An already Closed Custodial account → 204 (R12). While a closure is `InProgress` the Account is **closing**: it is Open but accepts no hand write (account-closure R11–R13). Reopen, rename and the Disable-Customer guard do not change; a Closed account keeps its closures, and a later closure is a new row. The rule that a Custodial account closes through an account closure applies to an Account of a Customer only. A fund account closes with `POST /accounts/{id}/close` when it has no cash, no holding, no live order and no `Pending` dividend entitlement; else 400 under the empty `errors` key ([managed-funds.md](managed-funds.md) R14; accepted and landed 2026-12-25). |
| R17 | List is one tenant. TenantAdmin: current tenant, every Customer. Adviser: current tenant, assigned Customers only. SystemAdmin: `tenantId` query. Every item includes `status`, `isActive`, `tenantId`, `customerId`, `customerName`, `type`, `currency`; `customerName` is the Customer's name as stored at the read, never stored on the Account ([accounts-list-filters.md](accounts-list-filters.md) R2–R4). `enabledOnly` omitted/`false` = all; `true` = `IsActive` only; any other value 400. Optional `status` (`Open` / `Closed`, exact enum name; any other value, an empty one too, → 400 `errors.Status`), combined with `enabledOnly` by "and" ([accounts-list-filters.md](accounts-list-filters.md) R6). Optional `customerId` (Customer PublicId). Optional `type` (exact enum name). `page` default 1, `pageSize` default 20 max 100. Optional `search`: the account's name contains (CI), the Customer's name contains (CI), or the account's PublicId exact, inside the caller's scope ([accounts-list-filters.md](accounts-list-filters.md) R5). Sort by the account's name, then the Customer's name, then type, then the order of opening (the internal id), a complete order ([accounts-list-filters.md](accounts-list-filters.md) R7). Every item also includes `custodyMode` and the computed fields of R23. Optional `custodyMode` filter. Optional `depositReference`, matched exactly after trim and upper-casing, with the visibility of the list: it returns at most one Account, and an invalid value returns an empty list, not a 400 (used by the TenantAdmin's manual match of a bank receipt). Optional filter `hasUnpaidAdvisoryFee` (`true` / `false`; any other value → 400) ([advisory-fee-collection.md](advisory-fee-collection.md) R26). The list is the list of the Accounts of Customers: it returns no fund account unless the caller sends `managedFundId` (a fund PublicId). It then returns the accounts of that fund and no other, with the other filters applied, sorted by currency. A fund the caller cannot see, or a caller without `managed-funds.read` → an empty list, not a 403. `managedFundId` with `customerId` → 400 `errors.ManagedFundId`. Every item also includes `managedFundId` and `managedFundName` (R23) ([managed-funds.md](managed-funds.md) R14, R15; accepted and landed 2026-12-25). |
| R18 | A Customer has `accounts.read`: list, get, cash-balance and holdings reads for the caller's own accounts only; another Customer's account id → 404. A Customer has no `accounts.create` or `accounts.manage` → 403 on every write. SystemAdmin has all three account policies. Adviser Portal does not add SystemAdmin ledger nav. A fund account is no Customer's: a Customer gets 404 on its id and never finds it in a list ([managed-funds.md](managed-funds.md) R13; accepted and landed 2026-12-25). |
| R19 | Disable Customer (existing people route): if any Account for that Customer has `IsActive = true` → 400 ordinary `errors` (not §4.1). Closed-only Customers may be disabled. Do not bulk-close on disable. A fund account belongs to no Customer and is never counted here ([managed-funds.md](managed-funds.md) R10; accepted and landed 2026-12-25). |
| R20 | Bank / Cash (and reserved Credit) must not hold instruments **when holdings exist**. This slice does not create holdings and does not need a holdings guard. Brokerage / Other (and reserved Property) may hold later. |
| R21 | Type is a capability gate, not a product module. Do not use Other as a stand-in for Property or Credit. |
| R22 | **Custody mode.** `custodyMode` is required on create: `External` or `Custodial`, matched by exact enum name, no default. It is immutable like `Type` and `Currency` (script `0031`; existing accounts became `External`). A Custodial account has type `Brokerage`; `Custodial` with `Bank`, `Cash` or `Other` → 400 `errors.Type` (custody-modes R3). These two are validator rules. Then, in the handler after the Tenant, the Customer and the currency checks: a `custodyMode` the account's Tenant does not allow → 400 `errors.CustodyMode` (tenant-custody-modes R7, R8); directly after it, `Custodial` in a currency where the Tenant has no active client money account → 400 `errors.Currency` (client-money-accounts R11, R12); directly after it, for `Custodial`, the restriction and the due diligence gate of R6. Close, reopen and rename do not read the Tenant's setting or its client money accounts: a Tenant that stops allowing a custody mode keeps its accounts of that mode, and they may still be reopened. `Account.Create` takes the custody mode and holds the Brokerage rule. The checks of this rule are those of `POST /accounts`, so of an Account of a Customer. A fund account is always `Custodial` and `Brokerage`, and its open has checks of its own: the Tenant must allow `Custodial`, and the fund needs an active fund bank account in the currency, in the place of the client money account ([managed-funds.md](managed-funds.md) R11, R12; accepted and landed 2026-12-25). |
| R23 | **Computed and server-set fields.** The item on list and get carries the fields of the table below. None is a body field. |

| Field | On a Custodial account | On an External account | Field rules |
| --- | --- | --- | --- |
| `depositReference` | Server-generated when opened: nine characters, unique on the platform, never changed (script `0039`) | `null` | client-money-accounts R14 |
| `reservedCash` | The sum of the Account's open withdrawals (`Requested`, `Approved`, `Sent`) plus the reserved cash of its live buy orders | `0` | withdrawals R35, orders R39 |
| `availableCash` | Cash balance minus reserved cash minus the unpaid advisory fee; may be below 0 | The cash balance | withdrawals R35, advisory-fee-collection R16 |
| `unsettledCash` | The net cash of the account's posted sell fills that are not settled | `0` | orders R44 |
| `withdrawableCash` | Available cash minus unsettled cash, never below 0 | The cash balance | orders R44, advisory-fee-collection R16 |
| `closure` | The latest account closure as `{ id, status, payoutAmount, withdrawalId, requestedAt, completedAt }`, or `null` | `null` | account-closure §4.6 |
| `accruedInterest` | The sum of the account's daily accrual rows not yet posted, 8 decimals | `0` | interest-run R35 |
| `interestAccruedThrough` | The last UTC day its daily accrual was worked out for; `null` before the first time. It only moves forward | `null` | interest-run R19 |
| `valuedThrough` | The last UTC day a stored valuation exists for, on either custody mode; `null` before the first. On an External account it is never after the close date of the Tenant. It only moves forward, one day at a time | `null` | valuation-run R5, R20; closed-day-valuations R6, R20 |
| `accruedAdvisoryFee` | The sum of the account's advisory fee accrual rows that no charge has billed and that may still be billed, 8 decimals. `0` on an External account | `0` | advisory-fee-accrual R25, advisory-fee-collection R26 |
| `unpaidAdvisoryFee` | The sum of the unpaid parts of the account's advisory fee charges. `0` on an External account, and `0` on a closing or a Closed Custodial account ([advisory-fee-at-closure.md](advisory-fee-at-closure.md) R10, R18) | `0` | advisory-fee-collection R15, R26 |
| `advisoryFeeAccruedThrough` | The last UTC day its advisory fee was accrued through; `null` before the first time and on an External account. Never after `valuedThrough`. It only moves forward | `null` | advisory-fee-accrual R17, R25 |
| `reinvestDividends` | `false` when opened; set by `PUT /accounts/{accountId}/dividend-reinvestment`, with who last changed it and when | `false` | dividends R17 |
| `pendingDividends` | The number of `Pending` dividend entitlements | `0` | dividends R52 |
| `reservedUnits` | A list of `{ managedFundId, symbol, units }`: the units that waiting redemptions reserve, empty when there are none | An empty list | [fund-dealing.md](fund-dealing.md) R10, R45 (accepted 2026-12-26, landed 2026-12-26) |

`GET /accounts/{id}/cash-balance` carries the four cash fields too.

The item also carries `managedFundId` and `managedFundName`, the owner of a fund account; both are `null` on an Account of a Customer. On a fund account `customerId` and `customerName` are `null`. The fields of the table are worked out on a fund account as on any Custodial account, with `closure` `null`, `accruedInterest` `0`, `interestAccruedThrough` `null`, `accruedAdvisoryFee` `0`, `unpaidAdvisoryFee` `0`, `advisoryFeeAccruedThrough` `null` and `reinvestDividends` `false` ([managed-funds.md](managed-funds.md) R15; accepted and landed 2026-12-25).

Policies (register now; map in `RolePermissions`):

`accounts.read`, `accounts.create`, `accounts.manage`. Grants per role are in the role permission table, [api-design.md](../api-design.md) §3.1 (moved there 2026-11-15).

Adviser `manage` is assigned-Customer scope in the handler (same 404 rule as read / create). This is wider than instruments `manage` because the Adviser operates the Customer’s book. Catalog rename / disable stays TenantAdmin-only.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `Account` | Aggregate | Container under a Customer or under a managed fund ([managed-funds.md](managed-funds.md) R10; accepted and landed 2026-12-25). Not a cash row. Not a holding. |
| `AccountStatus` | Enum | `Open`, `Closed`. Phase 2 has no third state. |
| `AccountType` | Enum | `Bank`, `Cash`, `Brokerage`, `Other`, `Property`, `Credit`. All six names exist so a later phase does not reshape the type. |
| `AccountOpened` / `AccountClosed` / `AccountReopened` | Event | Raise even with no subscriber yet. Rename raises nothing in this slice. |

Invariants:

- `TenantId` required. Exactly one owner: `CustomerId` or `ManagedFundId`, never both and never neither, set at open and never changed ([managed-funds.md](managed-funds.md) R10; accepted and landed 2026-12-25). An Account of a Customer has the same tenant as the Customer row (application dual check); a fund account has the tenant of its fund.
- `Type` and `Currency` set on create, then immutable.
- Lifecycle is `Status`. `IsActive` always equals (`Status == Open`). Do not set the bit independently.
- No balance field. No `InstrumentId`.

```text
Create(tenantId, customerId, name, type, currency)
  currency must be supplied by the application as an enabled catalog code
  type is any AccountType; Application rejects Property / Credit in Phase 2
  Status = Open
  IsActive = true   // derived
  raise AccountOpened

Rename(name)
  name non-empty after trim

Close()
  already Closed → no-op
  else Status = Closed, IsActive = false, raise AccountClosed

Reopen()
  already Open → no-op
  else Status = Open, IsActive = true, raise AccountReopened
```

The entity does not call `ICurrencyCatalog`. Application looks up the currency and the Customer, then calls `Create`.

`Create` stays the factory for an Account of a Customer. A second factory, `CreateForFund(tenantId, managedFundId, name, currency, depositReference)`, makes a fund account: `Custodial`, `Brokerage`, with no Customer. `IsFundAccount` says which of the two an Account is ([managed-funds.md](managed-funds.md) §5; accepted and landed 2026-12-25).

Capability matrix (product; holdings slice enforces the holdings column):

| Type | Phase 2 selectable | Cash book | Holdings (later) | Net worth (later) |
| --- | --- | --- | --- | --- |
| Bank | Yes | Yes | Forbidden | Asset = cash |
| Cash | Yes | Yes | Forbidden | Asset = cash |
| Brokerage | Yes | Yes | Allowed | Asset = cash + holding market value |
| Other | Yes | Yes | Allowed | Asset = cash + holding market value |
| Property | No | Yes | Allowed | Asset = cash + holding market value |
| Credit | No | Yes; may be negative later | Forbidden | Liability = cash |

Bank means deposit-style cash (current / savings), not an institution and not a brokerage.

Keep [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

Script: `database/schema/0012_accounts.sql`.

`0011` is the last applied script. Do not back-fill. Do not add EF migrations.

| Table | Change | Index / FK |
| --- | --- | --- |
| `Accounts` | add | PK `Id`. Unique `PublicId`. FK `TenantId` → `Tenants` RESTRICT. FK `CustomerId` → `Users` RESTRICT. FK `Currency` → `Currencies.Code` RESTRICT. Index `(TenantId, CustomerId)`. Index `(TenantId, IsActive)`. CHECK `Type` in 0–5. CHECK `Status` in 0–1 |

### 6.1 `Accounts`

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | int identity | no | Internal PK |
| PublicId | uniqueidentifier | no | Default `NEWSEQUENTIALID()` or app UUID. HTTP id |
| TenantId | int | no | FK Tenants. Denormalised from Customer for isolation / list |
| CustomerId | int | yes | FK Users. Application: Role = Customer, same TenantId. `NULL` on a fund account (see the note under the table) |
| ManagedFundId | int | yes | FK `(TenantId, ManagedFundId)` → `ManagedFunds (TenantId, Id)`. Set on a fund account, `NULL` on an Account of a Customer (see the note under the table) |
| Name | nvarchar(200) | no | Display name |
| Type | int | no | 0 Bank, 1 Cash, 2 Brokerage, 3 Other, 4 Property, 5 Credit |
| Status | int | no | 0 Open, 1 Closed. Source of truth |
| Currency | char(3) | no | FK Currencies. Immutable in Domain |
| IsActive | bit | no | Derived persisted computed. `1` iff `Status = 0` (Open). Same pattern as `Users.IsActive` |
| Created | datetimeoffset | no | |
| CreatedBy | nvarchar(450) | no | |
| LastModified | datetimeoffset | yes | |
| LastModifiedBy | nvarchar(450) | yes | |
| RowVersion | rowversion | no | |

```sql
[IsActive] AS ISNULL(CAST(CASE WHEN [Status] = 0 THEN 1 ELSE 0 END AS bit), 0) PERSISTED
```

No balance, institution, account-number, InstrumentId, or value columns.

`CustomerId` is nullable and `ManagedFundId` exists since script `0104_managed_funds.sql` ([managed-funds.md](managed-funds.md) §6; accepted and landed 2026-12-25). With it came three constraints: a CHECK that exactly one of `CustomerId` and `ManagedFundId` is set; a CHECK that a row with `ManagedFundId` has `CustodyMode = 1` and `Type = 2`; and a unique filtered index on `(ManagedFundId, Currency)` where `ManagedFundId` is not null. The FK to `Users` and the index `(TenantId, CustomerId)` stay. Every Account that existed when the script ran belongs to a Customer.

Keep [database-design.md](../database-design.md) in the same change.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `CreateAccount` | PublicId | `accounts.create`; tenant from caller or SystemAdmin `tenantId`; Customer in that tenant; Adviser assigned; enabled currency; Phase-2 type |
| Command | `UpdateAccount` | void | `accounts.manage`; `rowVersion`; name only; Adviser assigned; SystemAdmin may cross tenants |
| Command | `CloseAccount` | void | `accounts.manage`; `rowVersion`; idempotent |
| Command | `ReopenAccount` | void | `accounts.manage`; `rowVersion`; idempotent; Customer not Disabled |
| Query | `GetAccounts` | list envelope | `accounts.read`; one tenant; Adviser assigned filter; `enabledOnly`; `status`; `customerId`; `type`; search by the account's or the Customer's name; the complete order of R17; page |
| Query | `GetAccountById` | one item | `accounts.read`; TenantAdmin same tenant; Adviser assigned; SystemAdmin any tenant |
| Command | `DisableCustomer` (existing) | void | add open-account guard; 400 while any `IsActive` |

### 7.1 No new ports

Do not add `IMarketData` / `IFxRate` callers. Those ports already shipped with instruments.

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/accounts` | `accounts.read` | 200 envelope | 401 / 403 / 400 |
| GET | `/accounts/{id}` | `accounts.read` | 200 item | 401 / 403 / 404 |
| POST | `/accounts` | `accounts.create` | 201 `{ "id" }` | 401 / 403 / 400 / 404 |
| PUT | `/accounts/{id}` | `accounts.manage` | 204 | 401 / 403 / 400 / 404 / 409 |
| POST | `/accounts/{id}/close` | `accounts.manage` | 204 | 401 / 403 / 400 / 404 / 409 |
| POST | `/accounts/{id}/reopen` | `accounts.manage` | 204 | 401 / 403 / 400 / 404 / 409 |

List envelope: `{ items, page, pageSize, totalCount }`.

Sub-resources and reads added by other specs:

| Method | Route | Policy | Notes |
| --- | --- | --- | --- |
| POST | `/managed-funds/{id}/accounts` | `managed-funds.manage` | Opens a fund account in a currency; 201 `{ "id" }` with `Location` on `/accounts/{id}` ([managed-funds.md](managed-funds.md) R12; accepted and landed 2026-12-25) |
| GET | `/accounts/{id}/deposit-instructions` | `accounts.read` | The account's reference and the active client money account in its currency. 404 for an External or Closed account, or when the currency has none ([client-money-accounts.md](client-money-accounts.md)). For a fund account, the details of its fund bank account ([managed-funds.md](managed-funds.md) R14; accepted and landed 2026-12-25) |
| POST / GET | `/accounts/{accountId}/closures`, `GET …/{id}` | `account-closures.request` / `account-closures.read` | Request (`Idempotency-Key`), list, get ([account-closure.md](account-closure.md) §4.2, §4.6) |
| GET | `/accounts/{accountId}/interest-accruals` | `accounts.read` | The daily accrual rows, newest day first; filters `from`, `to`, `transactionId`, `posted`. An External account → an empty list ([interest-run.md](interest-run.md) R36) |
| GET | `/accounts/{accountId}/advisory-fee-accruals` | `accounts.read` | The daily advisory fee accrual rows, newest day first; filters `from`, `to`, `complete`. An External account → an empty list ([advisory-fee-accrual.md](advisory-fee-accrual.md) R26) |
| GET | `/accounts/{accountId}/advisory-fee-schedule` | `accounts.read` | The advisory fee rates that apply to the account: `current` and `upcoming`. An External account → `current` `null`, `upcoming` empty ([advisory-fee-accrual.md](advisory-fee-accrual.md) R27) |
| GET | `/accounts/{accountId}/advisory-fee-charges`, `…/{id}` | `accounts.read` | The advisory fee charges of the account, latest `periodTo` first; filters `unpaid`, `from`, `to`. An External account → an empty list ([advisory-fee-collection.md](advisory-fee-collection.md) R27) |
| POST | `/accounts/{accountId}/advisory-fee-charges/{id}/waive` | `advisory-fee-charges.waive` | A TenantAdmin waives the unpaid part of a charge with a note ([advisory-fee-collection.md](advisory-fee-collection.md) R22) |
| GET | `/accounts/{id}/performance` | `accounts.read` | The time-weighted and the money-weighted return of a Custodial account over a period, each net and gross of the advisory fee, with its flows and its days; optional `from` and `to`. An External account → `status` `NotCustodial` and no figure ([account-performance.md](account-performance.md) R24, R25) |
| PUT | `/accounts/{accountId}/dividend-reinvestment` | `accounts.manage` | `{ reinvest, rowVersion }`. An External account → 400 `errors.AccountId` ([dividends.md](dividends.md) R17) |

### 8.1 Bodies

Create (TenantAdmin / Adviser):

```json
{
  "customerId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "name": "Everyday spending",
  "type": "Bank",
  "currency": "NZD"
}
```

Create (SystemAdmin — `tenantId` required):

```json
{
  "tenantId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "customerId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "name": "Everyday spending",
  "type": "Bank",
  "currency": "NZD"
}
```

PUT:

```json
{
  "name": "Everyday spending",
  "rowVersion": "<base64>"
}
```

Close / reopen body:

```json
{
  "rowVersion": "<base64>"
}
```

List / get item:

```json
{
  "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "tenantId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "customerId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "customerName": "Jack Harris",
  "managedFundId": null,
  "managedFundName": null,
  "name": "Everyday spending",
  "type": "Bank",
  "currency": "NZD",
  "status": "Open",
  "isActive": true,
  "cashBalance": 0.00,
  "rowVersion": "<base64>"
}
```

`cashBalance` is computed (`SUM` of posted cash legs). Added by [posting.md](posting.md); not a column on `Accounts`. Also `GET /accounts/{id}/cash-balance`.

`managedFundId` and `managedFundName` are `null` on an Account of a Customer. On a fund account they name the fund, and `customerId` and `customerName` are `null` (R23; [managed-funds.md](managed-funds.md) R15, §8.1; accepted and landed 2026-12-25).

`GET /accounts` for SystemAdmin requires `?tenantId=`. TenantAdmin / Adviser must omit it.

`type` and `status` in JSON are enum names, not ints.

### 8.2 Errors

Ordinary validation (bad type, reserved type, disabled currency, extra PUT fields, open accounts on Disable Customer) → 400 `errors`.

SystemAdmin create while the named tenant is disabled → §4.1 `code=disabled`, `target=tenant`. A TenantAdmin / Adviser of a disabled tenant gets 403 first (identity-auth §4.5).

Create or reopen while the target Customer is Disabled → §4.1 `code=disabled`, `target=user`.

Unknown id → 404. Other-tenant / unassigned id → 404 for TenantAdmin / Adviser; 200 / 204 for SystemAdmin when the row exists.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for field rules.

---

## 9. UI

None in this slice.

Adviser Portal Accounts page is a later portal cut. Do not invent nav or form layout here. The accounts list is now [adviser-portal-accounts-list.md](../adviser-portal/adviser-portal-accounts-list.md) (2026-12-03); its rules on the server change by [accounts-list-filters.md](accounts-list-filters.md), not by that file.

SystemAdmin uses Scalar (and later Back Office), not this portal.

### 9.1 Test seed

Contribute to host `TestSeed` (Development and TestAppHost only). Not `0012_accounts.sql`. Not Production.

If the Development demo tenant (`DevelopmentIdentitySeeder.DemoTenantCode` = `demo`) is missing, return (same no-op as instruments). TestAppHost skips the demo tenant today.

If the demo tenant exists and the demo Adviser (`adviser@localhost`) exists but Customer `customer@localhost` does not, create that Customer (Active, assigned to the demo Adviser, password same pattern as the demo people, idempotent on email). Do not seed a Customer when the demo tenant is absent.

Then ensure accounts idempotent on `(CustomerId, Name)`:

| Name | Type | Custody mode | Currency | Status | IsActive |
| --- | --- | --- | --- | --- | --- |
| Demo everyday bank | Bank | External | NZD | Open | true |
| Demo brokerage | Brokerage | External | USD | Open | true |
| Demo cash tin | Cash | External | NZD | Open | true |
| Demo closed other | Other | External | NZD | Closed | false |
| Demo custodial brokerage | Brokerage | Custodial | USD | Open | true |

The Custodial account's transactions, holdings and `Demo Growth` assignment are in [custody-modes.md](custody-modes.md) §9.1.

CreatedBy = `TestSeed.CreatedBy` (`system`).

Functional tests do **not** rely on these rows for isolation; they create their own accounts and Customers. One smoke test may assert the five names exist after a host start that includes the demo tenant.

---

## 10. Tests

The tests are the executable form of §4. Where they live:

| Project | Where |
| --- | --- |
| Domain.UnitTests | `Entities/AccountTests.cs` |
| Application.FunctionalTests | Folder `Accounts/` |
| Infrastructure.IntegrationTests | `AppliedSchema/AccountsSchemaTests.cs`, `CustodyModeSchemaTests.cs`, `DepositReferenceSchemaTests.cs`, `TestSeedAccountsTests.cs` |

---

## 11. Locked in this spec

No new ADR. Expand [ADR 0011](../adr/0011-ledger-cash-holdings-reversal.md) for the container (Customer parent, immutable type + currency, `Status` + derived `IsActive`, capability matrix). Do not implement from 0011 alone.

| Item | Lock |
| --- | --- |
| Scope | Container under a Customer, or under a managed fund ([managed-funds.md](managed-funds.md), [ADR 0023](../adr/0023-accounts-of-a-managed-fund.md); accepted and landed 2026-12-25). No cash or holding columns |
| Callers | Adviser read / create / manage assigned Customers. TenantAdmin all in tenant. SystemAdmin all verbs, Scalar. Customer 403 |
| `Type` / `Currency` | Immutable after open. Phase 2 selectable: Bank, Cash, Brokerage, Other |
| HTTP namespace | `/accounts` at the root |
| Lifecycle | `Status` Open / Closed. Derived `IsActive` persisted computed. Close / reopen + `rowVersion`. No physical delete |
| Script | `0012_accounts.sql` |
| Policies | `accounts.read` / `accounts.create` / `accounts.manage`. SystemAdmin has all three. Adviser has all three (assigned scope) |
| Disable Customer | Reject while any account is active |
| Portal | No page in this slice. SystemAdmin uses Scalar |
| TestSeed | Demo Customer `customer@localhost` if missing; four named accounts on the demo tenant |

Still open, not this slice:

- Cash / holding / posting / Opening / net-worth / Dashboard
- Whether close of an account forces liquidation
- Institution / account-number columns
- Live market data
- Opening Property or Credit
- Adviser Portal Accounts page: the list is [adviser-portal-accounts-list.md](../adviser-portal/adviser-portal-accounts-list.md); the account page is the Dashboard contract, D6

---

## 12. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/accounts.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-09-25 | [posting.md](posting.md) | `cashBalance`; R16: close needs cash `SUM = 0` |
| 2026-10-05 | [holdings.md](holdings.md) | R16: close also needs no holding |
| 2026-11-02 | [customer-portal.md](../customer-portal/customer-portal.md) | R18: a Customer reads their own accounts |
| 2026-11-17 | [account-custody-mode.md](account-custody-mode.md), [custody-modes.md](custody-modes.md) | R22: the custody mode; a Custodial account can be opened. §9.1: a fifth demo account |
| 2026-11-18 | [tenant-custody-modes.md](tenant-custody-modes.md) | R22: the Tenant must allow the custody mode |
| 2026-11-20 | [client-money-accounts.md](client-money-accounts.md), [deposit-matching.md](deposit-matching.md), [withdrawals.md](withdrawals.md) | R22: a client money account in the currency. R23: `depositReference`, reserved and available cash. R17: the `depositReference` filter. §8: deposit instructions |
| 2026-11-22 | [account-closure.md](account-closure.md), [interest-run.md](interest-run.md) | R16: a Custodial account closes through an account closure. R23: `closure`, accrued interest. §8: closures, interest accruals |
| 2026-11-23 | [orders.md](orders.md) | R23: unsettled and withdrawable cash; reserved cash counts buy orders |
| 2026-11-24 | [dividends.md](dividends.md) | R23: `reinvestDividends`, `pendingDividends`. §8: dividend reinvestment |
| 2026-11-26 | — | The changes above were folded into the body. No rule changed |
| 2026-11-30 | [closed-day-valuations.md](closed-day-valuations.md) | The account item: `valuedThrough` on either custody mode |
| 2026-12-01 | [advisory-fee-accrual.md](advisory-fee-accrual.md) | The account item: `accruedAdvisoryFee`, `advisoryFeeAccruedThrough`. §8: the two routes under the Account |
| 2026-12-02 | [advisory-fee-collection.md](advisory-fee-collection.md) | The account item: `unpaidAdvisoryFee`, the new `availableCash`, `withdrawableCash` and `accruedAdvisoryFee`. R17: the filter `hasUnpaidAdvisoryFee`. §8: the charge routes |
| 2026-12-02 | [advisory-fee-at-closure.md](advisory-fee-at-closure.md) | The closure item gains `advisoryFeeCollected` and `advisoryFeeWaived`; the accrual row gains `billable`; `unpaidAdvisoryFee` is 0 on a closing and a Closed account (note) |
| 2026-12-03 | [accounts-list-filters.md](accounts-list-filters.md) | The account item: `customerName`. R17: the `status` filter, `search` by the Customer's name too, and the complete order. §7: `GetAccounts`. §8.1: the item |
| 2026-12-03 | [adviser-portal-accounts-list.md](../adviser-portal/adviser-portal-accounts-list.md) | §9 and Still open: the accounts list of the Adviser Portal is that file |
| 2026-12-05 | [account-performance.md](account-performance.md) | §8: the route under the Account |
| 2026-12-14 | [due-diligence-decision.md](due-diligence-decision.md) | R6, R22: a Custodial account is opened or reopened only for a Customer who is not restricted and whose due diligence record is approved. Accepted, not landed |
| 2026-12-16 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | R6: no account is opened or reopened for a Customer whose business relationship has ended. Accepted, not landed |
| 2026-12-17 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | R6: landed as written. A reopen of an Account that is already `Open` reads no end, as before. No rule changed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | R1: a ComplianceOfficer reads the Accounts of the Tenant and writes none. No rule changed. Accepted, not landed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | R1: landed as written. No rule changed |
| 2026-12-25 | [managed-funds.md](managed-funds.md) | §1, R5, §5, §11: an account belongs to one Customer or to one managed fund; `POST /accounts` opens an Account of a Customer. R1, R17, R18: the scope of a fund account; the `managedFundId` filter; the list leaves fund accounts out. R6, R19, R22: the checks on the Customer and on the client money account are for an Account of a Customer. R16: a fund account closes by the plain close. R23, §8, §8.1: `managedFundId`, `managedFundName`; the fields on a fund account; the route that opens one. §6.1: `CustomerId` nullable, `ManagedFundId`. Accepted and landed |
| 2026-12-26 | [fund-dealing.md](fund-dealing.md) | R23: `reservedUnits` on the account item. Accepted, landed 2026-12-26 |
