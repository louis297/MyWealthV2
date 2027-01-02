---
title: API design
status: accepted
language: en
created: 2026-09-11
updated: 2027-01-03
related:
  - README.md
  - glossary.md
  - function-plan.md
  - architecture.md
  - domain-model.md
  - database-design.md
  - adr/0014-openiddict-authorization-code-pkce.md
  - features/dividends.md
  - features/adjustment-review.md
  - features/period-close.md
  - features/outside-date-booking.md
  - features/compliance-role.md
  - features/due-diligence-reliance.md
  - features/managed-funds.md
  - features/fund-valuation.md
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

# API design

This document owns **HTTP conventions and the resource catalog**. Field-level contracts live in the Feature Spec for the slice. Scope and phasing live in [function-plan.md](function-plan.md). Session protocol detail lives in [ADR 0014](adr/0014-openiddict-authorization-code-pkce.md); this file only lists what each HTTP surface exposes.

**Product:** MyWealthV2.

Phase 1 closes the platform base: Adviser Portal + Scalar + the authorization-server hosted login. Phase 2 accepted and landed: `/instruments`, `/accounts`, `/transactions` (posting 2026-09-25, `79129eb`).

---

## 1. Two surfaces

Two processes, two HTTP surfaces. Do not add a custom `POST /auth/login` on `webapi` that issues tokens.

```text
Browser
  ├── authorize redirect / hosted login                  →  identity (src/IdentityHost)
  └── same-origin calls with the session cookie          →  portal BFF
        ├── token / refresh / revocation / logout        →  identity
        └── Bearer resource calls                        →  webapi (src/Web)
```

| Host | Aspire name | Role |
| --- | --- | --- |
| `src/IdentityHost` | `identity` | Authorization server: OpenIddict default paths + hosted login |
| `src/Web` | `webapi` | Resource API: Minimal API → MediatR; Scalar; Bearer validation only |

A first-party portal does not issue tokens, and its browser does not hold them. The portal's BFF is the OIDC client: it runs the authorization code flow against `identity`, keeps the access and refresh tokens server-side and calls `webapi` with Bearer ([ADR 0016](adr/0016-bff-for-first-party-portals.md), [features/bff-adviser-portal.md](features/bff-adviser-portal.md), [features/bff-customer-portal.md](features/bff-customer-portal.md)).

A third process, the simulator (`simulator`, [features/simulator.md](features/simulator.md) §8, landed 2026-11-19), has its own HTTP surfaces: a control surface for a person behind sign-in on client `simulator`, and a party surface for the platform behind an API key on an internal port. Neither is a `webapi` resource, and the conventions in this document do not apply to them.

OIDC clients and the roles each allows: `adviser-portal` (TenantAdmin, Adviser, and ComplianceOfficer: [features/compliance-role.md](features/compliance-role.md) R4; accepted 2026-12-17, landed 2026-12-17), `customer-portal` (Customer), `back-office` (SystemAdmin) and `simulator` (SimulatorOperator). The two portal clients are confidential and held by their BFF (ADR 0016). The client × role allow-list is identity-auth's: a Customer with a correct password does not receive an authorization code for `adviser-portal`. Adviser-management resource routes stay 403 for Customer.

---

## 2. Conventions (`webapi`)

Minimal API, TypedResults, endpoints dispatch MediatR only. Paths are kebab-case. JSON properties are camelCase (`System.Text.Json` default). No API versioning. Scalar at `/scalar`.

| Topic | Convention |
| --- | --- |
| Resource id | Paths and JSON use `PublicId` only. Internal `int` keys never appear in routes or JSON. Create response `{ id }` is the PublicId. A read that lists rows of several owners sends the name beside the id (`customerName` beside `customerId`), as stored at the read, so a page shows the name without one call per row ([fixes/names-not-ids.md](fixes/names-not-ids.md) Decision 3) |
| Currency | Three-letter upper-case ISO code, not an enum |
| Instants | A request instant (`DateTimeOffset`, for example `bookedAt`) carries `Z` or an offset; the server converts it to UTC. No offset → 400 (§4). Every response instant is UTC with `Z`: `yyyy-MM-ddTHH:mm:ssZ`, with fraction digits only when not zero. Date-only values (`rateAsOfDate`, report `from` / `to`) are `yyyy-MM-dd` and carry no zone. See [fixes/utc-instants.md](fixes/utc-instants.md) |
| Login key | Non-SystemAdmin must send tenantCode on the **hosted login** page, not in a resource-API body |
| Tokens | Short-lived JWT access; refresh in the OpenIddict store. The resource API does **not** issue tokens and does **not** expose `/auth/refresh` |
| Concurrency | Writes to Tenant / User accept `rowVersion`; conflict → 409 |
| Customer | May complete the authorization-server flow; management routes → 403 |
| Authorization | Named policies on endpoints; `RolePermissions` mapped in code; assignment scope in the handler (ADR 0013) |
| CORS | None. `webapi` registers no CORS policy: a portal's browser calls only its BFF, on the BFF's origin, and Scalar is served from the `webapi` origin ([features/bff-adviser-portal.md](features/bff-adviser-portal.md) R15, [architecture.md](architecture.md)) |
| Docs | `[EndpointSummary]` / `[EndpointDescription]` on every action |
| People paths | `/users` is a **namespace prefix**, not a parent resource. People collections hang under it. Do not nest advisers / customers under `/users/{id}`. Tenants, currencies, and ledger routes stay outside this prefix |
| Fee paths | `/fees` is a namespace prefix for fee configuration and calculation, like `/users`; it is not a resource. Fee transactions stay under `/transactions` (§7.9) |
| Interest paths | `/interest` is a namespace prefix for interest configuration and runs, like `/fees`; it is not a resource. Interest postings stay under `/transactions` (§7.10) |

Success codes:

| Action | HTTP |
| --- | --- |
| Create | 201 + `{ id }` (PublicId) |
| Update / disable / enable / password change | 204 |
| List / get one | 200 |
| Validation / business rule | 400 |
| Unauthenticated, invalid token, cannot complete login | 401 |
| Authenticated but policy fails | 403 |
| Cross-tenant / cross-adviser / missing | **404** (do not leak existence) |
| `RowVersion` | 409 |
| Unhandled | 500 |

`webapi` returns 401 on auth failure. It must **never** 302 to hosted login. Login-page cookies stay on the `identity` origin.

---

## 3. Authentication and visibility

The login gate is on `identity`: tenant enabled, `UserStatus = Active`, valid Identity link. The resource API then reads JWT claims and applies the dual tenant check.

JWT claims (permissions are not expanded): `sub` = user PublicId, `email`, `role`, `tenant_id` (nullable), `tenant_code` (nullable). No internal ints. Tenant claims are empty for SystemAdmin.

Protocol scopes (not permissions): `openid`, `profile`, `offline_access`, `api`. Role and tenant are claims, not scopes.

| Role | How tokens are obtained | Phase 1 resource scope |
| --- | --- | --- |
| SystemAdmin | Hosted login on `back-office`, no tenantCode. `adviser-portal` issues no code (identity-auth §4.2) | `/tenants` manage + `GET /tenants/by-code/{code}`, `/users/tenant-admins`, `/users/me`, `/currencies` |
| TenantAdmin | Hosted login on `adviser-portal` + tenantCode | `/users/advisers`, tenant `/users/customers`, `GET /tenants/by-code/{own}`, `GET /tenants/{own}/ledger-check` (another Tenant's id → 404), `/users/me`, `/currencies` |
| Adviser | Hosted login on `adviser-portal` + tenantCode | Assigned `/users/customers`, `GET /tenants/by-code/{own}`, `/users/me`, `/currencies` |
| ComplianceOfficer | Hosted login on `adviser-portal` + tenantCode ([features/compliance-role.md](features/compliance-role.md) R4; accepted 2026-12-17, landed 2026-12-17) | The Customers of the whole Tenant, read only, with their due diligence records to read, prepare and decide; the hits, alerts, suspicion records, restrictions and files of the Tenant; the Due Diligence Register; the Accounts and what moves on them, read only; `GET /tenants/by-code/{own}`, `/users/me`, `/currencies`. Every write of a Customer, an Account or money → 403 |
| Customer | Hosted login on `customer-portal` + tenantCode. `adviser-portal` issues no code | The routes §3.1 grants a Customer, for the caller's own data only. `/users/advisers`, `/users/customers`, `/users/tenant-admins`, `/tenants` including by-code → 403 |

Disable / enable for people: `POST /{id}/disable`, `POST /{id}/enable` (`Disabled` ↔ `Active`). Not a physical delete. Disabling an Adviser requires assigned non-disabled Customers to be handled first. Disabling the last TenantAdmin is allowed in Phase 1 (known gap).

Disabling a tenant does **not** bulk-update `User.Status`. Person status is independent; login checks both. After a tenant is disabled, that Code must not complete login, and existing refresh fails once the outbox delivers `TenantDisabled`. Its people get 403 from `webapi` at once (identity-auth §4.5).

Password change, disable, and logout revoke that subject’s OpenIddict tokens. The User aggregate does not hold tokens.

### 3.1 Role permissions

The only role × permission table. It matches `RolePermissions` in `src/Application/Common/Security/RolePermissions.cs`. A permission lets a role call the endpoint; the handler still checks the scope (tenant, the Adviser's assigned Customers, the Customer's own rows). Permissions are not claims in the JWT ([ADR 0013](adr/0013-roles-authorization-single-user-table.md)).

A spec that adds a permission or changes a grant updates this table in the change that accepts it. Other docs link here and do not copy it.

The fifth role `SimulatorOperator` ([ADR 0013](adr/0013-roles-authorization-single-user-table.md) amendment 2026-11-19) holds no permission and has no column. `webapi` answers 401 to its token on every route ([features/simulator.md](features/simulator.md) R3).

| Permission | SystemAdmin | TenantAdmin | Adviser | ComplianceOfficer | Customer | Owner |
| --- | --- | --- | --- | --- | --- | --- |
| `tenants.manage` | ✓ | | | | | [tenants](features/tenants.md); also the write, the reads and the preview of a risk questionnaire ([risk-profiles](features/risk-profiles.md) R1; accepted and landed 2026-12-22); also the write and the reads of a disclosure statement, and the disclosure setting of a Tenant ([advice-disclosure](features/advice-disclosure.md) R1, R30; accepted and landed 2026-12-23); also the fund bank accounts and the fund safekeeping accounts of a managed fund ([managed-funds](features/managed-funds.md) R1, R17, R18; accepted and landed 2026-12-25) |
| `tenants.read` | ✓ | ✓ | ✓ | ✓ | | [tenants](features/tenants.md) |
| `tenant-admins.manage` | ✓ | | | | | [tenant-admins](features/tenant-admins.md) |
| `compliance-officers.manage` | ✓ | | | | | [compliance-role](features/compliance-role.md) (accepted 2026-12-17, landed 2026-12-17) |
| `advisers.manage` | | ✓ | | | | [advisers](features/advisers.md); also the adviser statement of an Adviser, its write and its reads ([advice-disclosure](features/advice-disclosure.md) R1, R14, R15; accepted and landed 2026-12-23) |
| `customers.manage` | | ✓ | | | | [customers](features/customers.md) |
| `customers.manage-own` | | | ✓ | | | [customers](features/customers.md) |
| `customers.restrict` | | ✓ ¹ | | ✓ | | [due-diligence-decision](features/due-diligence-decision.md) (accepted 2026-12-14, landed 2026-12-14) |
| `due-diligence.approve` | | ✓ ¹ | | ✓ | | [due-diligence-decision](features/due-diligence-decision.md) (accepted 2026-12-14, landed 2026-12-14) |
| `due-diligence.approve-enhanced` | | ✓ ¹ | | ✓ | | [due-diligence-enhanced](features/due-diligence-enhanced.md) (accepted 2026-12-14, landed 2026-12-14) |
| `due-diligence.screen` | | ✓ ¹ | | ✓ | | [due-diligence-screening](features/due-diligence-screening.md) (accepted 2026-12-14, landed 2026-12-15) |
| `monitoring-alerts.manage` | | ✓ ¹ | | ✓ | | [account-monitoring](features/account-monitoring.md) (accepted 2026-12-16, landed 2026-12-16) |
| `suspicion-records.manage` | | ✓ ¹ | | ✓ | | [account-monitoring](features/account-monitoring.md) (accepted 2026-12-16, landed 2026-12-16) |
| `due-diligence.file` | | ✓ ¹ | | ✓ | | [due-diligence-file-and-register](features/due-diligence-file-and-register.md) (accepted 2026-12-16, landed 2026-12-17) |
| `due-diligence.register` | | ✓ ¹ | | ✓ | | [compliance-role](features/compliance-role.md) (accepted 2026-12-17, landed 2026-12-17): the Due Diligence Register, in the place of `reports.tenant.*` for that report |
| `reliance-arrangements.manage` | | ✓ ¹ | | ✓ | | [due-diligence-reliance](features/due-diligence-reliance.md) (accepted and landed 2026-12-17): write, change and end the reliance arrangements of the Tenant |
| `due-diligence.manage` | | | | ✓ | | [compliance-role](features/compliance-role.md) (accepted 2026-12-17, landed 2026-12-17): read the Customers of the whole Tenant and prepare any due diligence record; also the read of a fact find ([fact-finds](features/fact-finds.md) R1; accepted and landed 2026-12-22), and the reads of a risk questionnaire and of the risk profile of a Customer ([risk-profiles](features/risk-profiles.md) R1, R2; accepted and landed 2026-12-22). Those five reads of advice left this name for `advice.read` with [advice-records](features/advice-records.md) (R2; accepted and landed 2026-12-23) |
| `advice.read` | | ✓ | ✓ | ✓ | | [advice-records](features/advice-records.md) R1, R2 (accepted and landed 2026-12-23): read the advice records of a Customer and the list of the firm's; also the read of a fact find, the reads of the risk profile of a Customer and the reads of the firm's risk questionnaire, in the place of the three names those routes took before; also the history of an account's assignments and the advice link on the read of an account's portfolio ([advice-assignments](features/advice-assignments.md) R1; accepted and landed 2026-12-23); also the reads of the firm's disclosure statement and of the disclosure lines of a Customer ([advice-disclosure](features/advice-disclosure.md) R1; accepted and landed 2026-12-23); also the advice document on the report routes, in the place of `reports.customer.read` for that report ([advice-document](features/advice-document.md) R2; accepted and landed 2026-12-23); also the reads of the firm's projection assumptions ([goal-projections](features/goal-projections.md) R1; accepted and landed 2026-12-23); also the reads of a Customer's advice review and the list of the firm's advice review reasons ([advice-review](features/advice-review.md) R1; accepted and landed 2026-12-24) |
| `advice.manage` | | ✓ | ✓ | | | [advice-records](features/advice-records.md) R1, R2 (accepted and landed 2026-12-23): write, give, record a decision on and withdraw an advice record; also the write of a fact find, the record and the withdrawal of a risk profile assessment and the preview of a set of answers; also naming advice on the assign of a portfolio, and the advice link route ([advice-assignments](features/advice-assignments.md) R1; accepted and landed 2026-12-23); also the record, the acknowledgement and the withdrawal of a disclosure line ([advice-disclosure](features/advice-disclosure.md) R1; accepted and landed 2026-12-23); also having the advice document of a given record made ([advice-document](features/advice-document.md) R9; accepted and landed 2026-12-23); also the preview of a goal projection ([goal-projections](features/goal-projections.md) R1; accepted and landed 2026-12-23); also raising an advice review reason, the check on demand and the no-new-advice decision ([advice-review](features/advice-review.md) R1; accepted and landed 2026-12-24) |
| `users.me` | ✓ | ✓ | ✓ | ✓ | ✓ | [identity-auth](features/identity-auth.md) |
| `instruments.read` | ✓ | ✓ | ✓ | | | [instruments](features/instruments.md) |
| `instruments.create` | ✓ | ✓ | ✓ | | | [instruments](features/instruments.md) |
| `instruments.manage` | ✓ | ✓ | | | | [instruments](features/instruments.md); also the asset categories of an Instrument ([portfolio-purpose](features/portfolio-purpose.md) R1; accepted and landed 2026-12-23) |
| `accounts.read` | ✓ | ✓ | ✓ | ✓ | ✓ | [accounts](features/accounts.md); Customer: Customer Portal, 2026-11-02 |
| `accounts.create` | ✓ | ✓ | ✓ | | | [accounts](features/accounts.md) |
| `accounts.manage` | ✓ | ✓ | ✓ | | | [accounts](features/accounts.md) |
| `transactions.read` | ✓ | ✓ | ✓ | ✓ | ✓ | [posting](features/posting.md); Customer: Customer Portal, 2026-11-02 |
| `transactions.create` | ✓ | ✓ | ✓ | | | [posting](features/posting.md) |
| `transactions.adjust` | | ✓ | | | | [adjustments](features/adjustments.md) (accepted 2026-11-19); every `/adjustment-requests` route since [adjustment-review](features/adjustment-review.md) (accepted 2026-11-25) |
| `statement-lines.manage` | | ✓ | | | | [deposit-matching](features/deposit-matching.md) (accepted 2026-11-20) |
| `nominated-bank-accounts.read` | | ✓ | ✓ | ✓ | ✓ | [withdrawals](features/withdrawals.md) (accepted 2026-11-20) |
| `nominated-bank-accounts.manage` | | ✓ | ✓ | | | [withdrawals](features/withdrawals.md) (accepted 2026-11-20) |
| `nominated-bank-accounts.verify` | | ✓ | | | | [withdrawals](features/withdrawals.md) (accepted 2026-11-20) |
| `withdrawals.read` | | ✓ | ✓ | ✓ | ✓ | [withdrawals](features/withdrawals.md) (accepted 2026-11-20) |
| `withdrawals.request` | | ✓ | ✓ | | | [withdrawals](features/withdrawals.md) (accepted 2026-11-20) |
| `withdrawals.approve` | | ✓ | | | | [withdrawals](features/withdrawals.md) (accepted 2026-11-20) |
| `account-closures.read` | | ✓ | ✓ | | ✓ | [account-closure](features/account-closure.md) (accepted 2026-11-22) |
| `account-closures.request` | | ✓ | ✓ | | | [account-closure](features/account-closure.md) (accepted 2026-11-22) |
| `bank-reconciliations.manage` | | ✓ | | | | [bank-reconciliation](features/bank-reconciliation.md) (accepted 2026-11-21) |
| `interest-rates.read` | | ✓ | ✓ | | | [interest-run](features/interest-run.md) (accepted 2026-11-22) |
| `interest-rates.manage` | | ✓ | | | | [interest-run](features/interest-run.md) (accepted 2026-11-22) |
| `interest-runs.read` | ✓ | ✓ | | | | [interest-run](features/interest-run.md) (accepted 2026-11-22) |
| `interest-runs.start` | ✓ | | | | | [interest-run](features/interest-run.md) (accepted 2026-11-22) |
| `valuation-runs.read` | ✓ | ✓ | | | | [valuation-run](features/valuation-run.md) (accepted 2026-11-26) |
| `valuation-runs.start` | ✓ | | | | | [valuation-run](features/valuation-run.md) (accepted 2026-11-26) |
| `advisory-fee-runs.read` | ✓ | ✓ | | | | [advisory-fee-accrual](features/advisory-fee-accrual.md) (accepted 2026-12-01) |
| `advisory-fee-runs.start` | ✓ | | | | | [advisory-fee-accrual](features/advisory-fee-accrual.md) (accepted 2026-12-01) |
| `advisory-fee-charges.waive` | | ✓ | | | | [advisory-fee-collection](features/advisory-fee-collection.md) (accepted 2026-12-02) |
| `ledger-check.read` | ✓ | ✓ | | | | [tenant-admin-ledger-reads](features/tenant-admin-ledger-reads.md) (accepted 2026-11-30); the read is [ledger-check](features/ledger-check.md) |
| `ledger-replays.read` | ✓ | ✓ | | | | [tenant-admin-ledger-reads](features/tenant-admin-ledger-reads.md) (accepted 2026-11-30); the reads are [ledger-replay](features/ledger-replay.md). A ledger repair stays `tenants.manage` |
| `corporate-actions.read` | | ✓ | ✓ | | | [corporate-actions](features/corporate-actions.md) (accepted 2026-11-22) |
| `corporate-actions.manage` | | ✓ | | | | [corporate-actions](features/corporate-actions.md) (accepted 2026-11-22) |
| `orders.read` | | ✓ | ✓ | | ✓ | [orders](features/orders.md) (accepted 2026-11-23) |
| `orders.place` | | ✓ | ✓ | | | [orders](features/orders.md) (accepted 2026-11-23) |
| `trade-settlements.manage` | | ✓ | | | | [trade-settlement](features/trade-settlement.md) (accepted 2026-11-23) |
| `rebalances.read` | | ✓ | ✓ | | | [rebalances](features/rebalances.md) (accepted 2026-11-23) |
| `rebalances.confirm` | | ✓ | ✓ | | | [rebalances](features/rebalances.md) (accepted 2026-11-23) |
| `migration-batches.manage` | | ✓ | | | | [migration-batches](features/migration-batches.md) (accepted 2026-11-24) |
| `period-close.manage` | | ✓ | | | | [period-close](features/period-close.md) (accepted 2026-11-30) |
| `in-kind-transfers.read` | | ✓ | ✓ | ✓ | ✓ | [in-kind-transfers](features/in-kind-transfers.md) (accepted 2026-11-24) |
| `in-kind-transfers.request` | | ✓ | ✓ | | | [in-kind-transfers](features/in-kind-transfers.md) (accepted 2026-11-24) |
| `in-kind-transfers.approve` | | ✓ | | | | [in-kind-transfers](features/in-kind-transfers.md) (accepted 2026-11-24) |
| `custody-movements.manage` | | ✓ | | | | [in-kind-transfers](features/in-kind-transfers.md) (accepted 2026-11-24) |
| `custodian-reconciliations.manage` | | ✓ | | | | [in-kind-transfers](features/in-kind-transfers.md) (accepted 2026-11-24) |
| `portfolios.read` | ✓ | ✓ | ✓ | | | [portfolios](features/portfolios.md) |
| `portfolios.manage` | ✓ | ✓ | ✓ | | | [portfolios](features/portfolios.md); also the purpose of a portfolio ([portfolio-purpose](features/portfolio-purpose.md) R1; accepted and landed 2026-12-23) |
| `reports.customer.read` | | ✓ | ✓ | | ✓ | [reports](features/reports.md) |
| `reports.customer.create` | | ✓ | ✓ | | ✓ | [reports](features/reports.md); Customer: Customer Portal, 2026-11-02 |
| `reports.book.read` | | ✓ | ✓ | | | [reports](features/reports.md) |
| `reports.book.create` | | ✓ | ✓ | | | [reports](features/reports.md) |
| `reports.tenant.read` | | ✓ | | | | [reports](features/reports.md); scope `Tenant`: [bank-reconciliation](features/bank-reconciliation.md) (accepted 2026-11-21) |
| `reports.tenant.create` | | ✓ | | | | [reports](features/reports.md); scope `Tenant`: [bank-reconciliation](features/bank-reconciliation.md) (accepted 2026-11-21) |
| `fees.read` | ✓ | ✓ | ✓ | | | [trade-fees](features/trade-fees.md) (landed); also the fee income read, [fee-income-report](features/fee-income-report.md) (accepted 2026-12-10, landed 2026-12-10) |
| `fees.manage` | ✓ | ✓ | | | | [trade-fees](features/trade-fees.md) (landed) |
| `managed-funds.read` | ✓ | ✓ | | ✓ | | [managed-funds](features/managed-funds.md) R1, R2 (accepted and landed 2026-12-25): read the managed funds of the Tenant; it also puts a fund account in the caller's scope on every route that takes an Account id (R13), and without it a fund account answers 404 |
| `managed-funds.manage` | | ✓ | | | | [managed-funds](features/managed-funds.md) R1, R2 (accepted and landed 2026-12-25): open, change, close and reopen a managed fund and open its fund accounts; a write on a fund account needs it beside the permission of its route (R13) |
| `dealing-instructions.read` | | ✓ | ✓ | ✓ | ✓ | [fund-dealing](features/fund-dealing.md) R1 (accepted 2026-12-26, landed 2026-12-26): read the applications and redemptions of the accounts in the caller's scope, and the funds that can be dealt in |
| `dealing-instructions.place` | | ✓ | ✓ | | | [fund-dealing](features/fund-dealing.md) R1, R2 (accepted 2026-12-26, landed 2026-12-26): enter and cancel an application or a redemption |

¹ Unless the Tenant reserves compliance. The nine rows with this mark are the **compliance permissions**: a role holds all of them or none. While `compliance.reserved` of the Tenant is `true`, a TenantAdmin of that Tenant holds none of the nine; a ComplianceOfficer holds them under either value. The column `ComplianceOfficer`, the three new rows and this mark are accepted 2026-12-17, landed 2026-12-17 ([features/compliance-role.md](features/compliance-role.md) R8, R9, R15), so until the slice lands `RolePermissions` in code has neither. The ninth row, `reliance-arrangements.manage`, has had the mark since [features/due-diligence-reliance.md](features/due-diligence-reliance.md) R2 (accepted and landed 2026-12-17): the set in code, `RolePermissions.CompliancePermissions`, has nine.

---

## 4. Errors

| Case | HTTP | Who |
| --- | --- | --- |
| Validation / business rule (Adviser still has Customers, duplicate email, illegal reporting currency, …) | 400 | `webapi` |
| Request instant with no offset, or not an ISO 8601 date and time | 400, `errors.<Field>` (for example `errors.BookedAt`) | `webapi` |
| `bookedAt` later than the server clock plus 5 minutes ([fixes/ledger-write-guards.md](fixes/ledger-write-guards.md)) | 400, `errors.BookedAt` | `webapi` |
| Cash `amount` with more decimal places than the Account currency's `DecimalPlaces` ([fixes/ledger-write-guards.md](fixes/ledger-write-guards.md)) | 400, `errors.Amount` | `webapi` |
| A hand entry on an External account refused by the entry check: cash below 0 from its own step on, more than was held at its place, an entry before a `Split`, `Bonus` or `Scrip`, or a holding whose walk has a fault after it ([features/backdated-entries.md](features/backdated-entries.md) R35) | 400, the sentence under the empty `errors` key, no problem `code` | `webapi` |
| A reverse refused by the reverse check: a later Transaction of the holding depends on the original, a later `Split`, `Bonus` or `Scrip` counted it, or, for a hand reverse on an External account, the cash would be below 0 after its place ([features/reverse-in-any-order.md](features/reverse-in-any-order.md) R30) | 400, the sentence under the empty `errors` key, no problem `code` | `webapi` |
| Any other body that cannot be read (malformed JSON, wrong type) | 400 (415 for a wrong content type), `ProblemDetails` titled `Bad request`, in every environment | `webapi` |
| An upload of a copy of an identity document whose `Content-Type` is not `image/jpeg`, `image/png` or `application/pdf`, or whose body is longer than the host's limit ([features/due-diligence-evidence.md](features/due-diligence-evidence.md) R16; accepted 2026-12-13, landed 2026-12-14) | 415 for the type, 413 for the size; no problem `code` | `webapi` |
| Target exists but is disabled and the caller tries to create / attach / post on it (§4.1) | 400 `disabled` | `webapi` |
| Missing / invalid Bearer; calling resources after refresh was revoked | 401 | `webapi` |
| Tenant disabled, Status ≠ Active, bad password, wrong tenant (at login) | Authorization does not complete (login failure to the caller) | Gate on `identity` |
| Tenant disabled or Status ≠ Active, with a still-valid access token | 403 on every route that needs a permission (identity-auth §4.5) | `webapi` current-user load |
| Authenticated but policy fails (including Customer on adviser-management routes) | 403 | `webapi` |
| Cross-tenant / cross-adviser / missing | 404 | `webapi` |
| State conflict: stale `rowVersion`, reused `Idempotency-Key`, changed FX rate, … | 409 with a problem `code` (§4.2) | `webapi` |
| Unhandled | 500 | Either host |

Login failures do not distinguish Disabled from bad credentials: every failure at hosted login shows the same copy, `Invalid login.`, and does not enumerate the reason (identity-auth R3, §4.4; locked in §9). A disabled tenant or Disabled person at **hosted login** is not §4.1: that is a uniform failure on `identity`, not this JSON.

### 4.1 Target is disabled (shared error)

Tenant, User, and later Account can all be disabled. When the caller writes against a target that **exists but is disabled**, use one shape. Do not invent a new code per slice.

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "Tenant is disabled",
  "status": 400,
  "detail": "Cannot create a TenantAdmin while the tenant is disabled. Enable the tenant first.",
  "code": "disabled",
  "target": "tenant",
  "targetId": "<publicId>"
}
```

| Field | Rule |
| --- | --- |
| HTTP | 400. Unknown target is still 404. Not 409 / 403. |
| `code` | Always `disabled` |
| `target` | `tenant` / `user` / `account`. Phase 1 uses the first two; reserve `account` so Phase 2 does not change the contract |
| `targetId` | PublicId of the disabled target |
| `title` | Fixed per target: `Tenant is disabled` / `User is disabled` / `Account is disabled` |
| `detail` | This action (which command was rejected, what to enable) |
| `type` | Default RFC9110 400. Do not add a custom type URI namespace |

Phase 1 call site:

- `POST /users/tenant-admins` on a disabled tenant → `target=tenant` ([features/tenant-admins.md](features/tenant-admins.md))
- Create or reassign a Customer onto a disabled Adviser → `target=user` (detail in [features/customers.md](features/customers.md))
- Rejecting a disabled catalog currency as a **new** reporting currency stays a plain validation 400 (Currency has no PublicId and is not this lifecycle)

Implement as one Application `TargetDisabled` exception (kind + targetId + detail) mapped once in `webapi`. Do not assemble this JSON in three handlers.

List filters are separate: currencies and people collections use `enabledOnly` (omitted / `false` = all, `true` = enabled / Active only). Do not retrofit landed `GET /tenants?isEnabled=`.

### 4.2 Problem codes (accepted, 2026-11-13)

Status of this section: `accepted` (2026-11-13). It was built with the portfolios change of 2026-11-13 ([features/portfolios.md](features/portfolios.md) §12). Landed 2026-11-13: every code in the registry below is a `ProblemException` subclass.

**Why.** One HTTP status already carries several meanings. `webapi` returns 409 for a stale `rowVersion`, a reused `Idempotency-Key`, a changed FX rate, a report that is not ready, and a portfolio already assigned to the account. `POST /transactions/fx` alone can return two different 409s today, and only the first has a field to tell them apart (`errors.expectedRate`). Portfolios §4.1 adds a sixth. A client that branches on the status alone shows the wrong message as soon as one route can return two of them. A **problem code** names the meaning. The status stays the category.

| Id | Rule |
| --- | --- |
| C1 | Every 409 from `webapi` carries a problem `code`. Every 400 that is a named business refusal carries one too (§4.1 `disabled`, the rebalance failure codes). Field validation stays a 400 with `errors` and no `code`. 401, 403 and 404 carry no `code`. |
| C2 | `status` is the category; `code` is the meaning. A client that needs to treat two refusals differently branches on `code`. Branching on the status alone is allowed only for 401, 403, 404 and field validation 400. |
| C3 | A code is lower snake_case English and names the condition, not the remedy (`stale_row_version`, not `reload_needed`). Once a code ships it is never renamed, never given a second meaning and never moved to another status. To retire a code, stop returning it and mark its registry row retired. Do not reuse the name. |
| C4 | One meaning, one code, on every route. Several routes return the same code when the meaning is the same (`stale_row_version` on every `rowVersion` write). Do not add a slice-specific code for a meaning that already has one (same rule as §4.1). |
| C5 | Body: RFC 9110 ProblemDetails with `status`, `title`, `detail` and `code`. `title` is fixed for the code. `detail` describes this request, is safe to show to the caller, and never names or counts rows the caller cannot read. Other extension fields only when the registry row lists them. Default RFC 9110 `type`; no custom type URIs. |
| C6 | A spec that adds a code adds its registry row in the same change. It states the status, the meaning and any extra fields. It also lists the client pages on the routes that return it and says whether they need special handling. |
| C7 | A client that receives a code it does not handle, or a coded 4xx with no special handling, shows `detail` and does nothing else (no refetch, no retry, no form reset). So a new code is safe in every client without a client change. A client change is needed only for special handling, such as refetching after `stale_row_version` or fetching a new quote after `rate_changed`. |
| C8 | A page that today branches on `status === 409` stays correct while every route it calls returns one 409 code. When a spec adds a second 409 code to a route, the pages that call that route move to branching on `code` in the same change. |
| C9 | Back end: `webapi` maps coded refusals in one place. Application has one abstract exception for them, `ProblemException`, with `Kind` (`Conflict` → 409, `Rule` → 400), `Code`, `Title`, `Detail` and optional extensions. `ProblemDetailsExceptionHandler` maps every `ProblemException` in one arm. A new code is a new subclass in Application. The handler, the Web layer and other slices do not change. Application never holds HTTP status numbers. |

**Registry.** The only list of problem codes. A code that is not here must not be returned.

| `code` | Status | Meaning | Extra fields | Owner |
| --- | --- | --- | --- | --- |
| `stale_row_version` | 409 | The request's `rowVersion` is not the stored one. Reload and try again. | — | §2 Concurrency; every write that takes `rowVersion` |
| `idempotency_key_reused` | 409 | This `Idempotency-Key` was used before with a different request. | — | [ADR 0015](adr/0015-idempotency-keys.md) |
| `rate_changed` | 409 | The stored FX rate is not the request's `expectedRate`. | `errors.expectedRate` | [features/fx-conversions.md](features/fx-conversions.md) R12 |
| `report_not_ready` | 409 | The report execution has no result to download yet. | — | [features/reports.md](features/reports.md) |
| `portfolio_already_assigned` | 409 | The account's Active assignment is already this portfolio. | — | [features/portfolios.md](features/portfolios.md) §7 `AssignPortfolio` |
| `portfolio_shared` | 409 | The caller is an Adviser and the portfolio is a Shared portfolio. | — | [features/portfolios.md](features/portfolios.md) §4.1 |
| `fee_schedule_in_effect` | 409 | The trade fee schedule row may already apply to a posted trade, so it cannot be updated or deleted. Add a new row instead. | — | [features/trade-fees.md](features/trade-fees.md) R11 |
| `interest_schedule_in_effect` | 409 | The interest rate schedule row may already apply to an accrued day, so it cannot be updated or deleted. Add a new row instead. | — | [features/interest-run.md](features/interest-run.md) R13 |
| `advisory_fee_schedule_in_effect` | 409 | The advisory fee schedule row has reached its first day, so it cannot be updated or deleted. Add a new row from a later date instead. | — | [features/advisory-fee-accrual.md](features/advisory-fee-accrual.md) R6 |
| `disabled` | 400 | §4.1 | `target`, `targetId` | §4.1 |
| `missing_price`, `missing_fx`, `insufficient_cash`, `account_not_eligible`, `portfolio_inactive` | 400 | Rebalance failure | — | [features/portfolios.md](features/portfolios.md) §11 |
| `concurrent_modification` | 400 | **Retired** (C3). Not returned: a stale `rowVersion` on rebalance confirm or cancel is 409 `stale_row_version`. The name is not reused | — | [features/portfolios.md](features/portfolios.md) §11 |
| `stale_price`, `instrument_inactive`, `currency_mismatch`, `no_broker_connection` | 400 | A rebalance cannot be planned or cannot place orders: a price more than 4 days old, an inactive instrument, a target line quoted in another currency than the account's, or no configured broker connection | — | [features/rebalances.md](features/rebalances.md) R6, R8 |
| `rebalance_in_progress` | 400 | A rebalance of the account is in progress, so no new proposal or assignment is made | — | [features/rebalances.md](features/rebalances.md) R4, R23 |
| `migration_batch_not_valid` | 400 | A migration batch has validation issues, so it cannot be submitted or posted; the issues are on the batch item | — | [features/migration-batches.md](features/migration-batches.md) R17, R21 |
| `document_upload_off` | 409 | This host does not take copies of identity documents. | — | [features/due-diligence-evidence.md](features/due-diligence-evidence.md) R18 |
| `document_in_evidence` | 409 | A verification rests on the identity document, so it and its copies cannot be removed. Also while an identity check that names the document waits for its answer: the document cannot be removed then (accepted 2026-12-16, landed 2026-12-16). | — | [features/due-diligence-evidence.md](features/due-diligence-evidence.md) R14, R19; [features/due-diligence-identity-checks.md](features/due-diligence-identity-checks.md) R26 |
| `document_copy_unavailable` | 409 | The copy of an identity document is recorded, and its bytes are missing from the store or are not the bytes that were uploaded. | — | [features/due-diligence-evidence.md](features/due-diligence-evidence.md) R20 |
| `due_diligence_not_ready` | 400 | The due diligence record has something missing or unverified, so it cannot be submitted; the read of the record says what. | — | [features/due-diligence-decision.md](features/due-diligence-decision.md) R9 |
| `due_diligence_not_approved` | 400 | The Customer's due diligence record is not approved, so a Custodial account cannot be opened or reopened. | — | [features/due-diligence-decision.md](features/due-diligence-decision.md) R26, R27 |
| `customer_restricted` | 400 | The Customer is restricted, so this action is refused. The detail names the action and never the reason. | — | [features/due-diligence-decision.md](features/due-diligence-decision.md) R33, R37 |
| `advice_required` | 400 | The Tenant assigns a portfolio only on advice (`advice.assignmentNeedsAdvice`), and the assign names no recommendation for the account and the portfolio, of a record in force, given within `advice.adviceMonths` and accepted by the Customer. The detail says which part failed and names no Customer, record or person. | — | [features/advice-assignments.md](features/advice-assignments.md) R13, R14 (accepted and landed 2026-12-23) |
| `disclosure_required` | 400 | The Tenant gives advice only after its disclosure (`disclosure.adviceNeedsDisclosure`), and the first stage of the Customer's disclosure was not complete as of the day of the advice that a give names. The detail says which part failed; it names sections, and no Customer, person or text. | — | [features/advice-disclosure.md](features/advice-disclosure.md) R32 (accepted and landed 2026-12-23) |
| `business_relationship_ended` | 400 | The end of the Customer's business relationship is recorded and in force, so no account is opened or reopened for them, of either custody mode. | — | [features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md) R7 (accepted 2026-12-16, landed 2026-12-17) |
| `due_diligence_not_screened` | 400 | The due diligence record cannot be approved yet: a screening answer is missing, or a screening hit is not decided. The detail names no hit. | — | [features/due-diligence-screening.md](features/due-diligence-screening.md) R33, R34 (accepted 2026-12-14, landed 2026-12-15) |
| `unit_pricing_settings_in_effect` | 409 | The pricing settings row of a managed fund has reached its first day, so it cannot be changed or deleted. Add a new row from a later date instead. (Accepted 2026-12-25, landed 2026-12-26.) | — | [features/fund-units.md](features/fund-units.md) R11 |
| `management_fee_rate_in_effect` | 409 | The management fee rate of a managed fund has reached its first day, so it cannot be changed or deleted. Add a new rate from a later date instead. (Accepted 2026-12-26, landed 2026-12-26.) | — | [features/fund-charges.md](features/fund-charges.md) R5 |
| `fund_tax_settings_in_effect` | 409 | The day from which a managed fund is a multi-rate PIE has come, so its tax settings cannot be changed or deleted. (Accepted 2026-12-27, landed 2026-12-28.) | — | [features/fund-income.md](features/fund-income.md) R5 |
| `target_investment_mix_in_effect` | 409 | The target investment mix of a managed fund is the first row or has reached its first day, so it cannot be changed or deleted. Add a new row from a later date instead. (Accepted 2026-12-29, landed 2026-12-29.) | — | [features/fund-update.md](features/fund-update.md) R8 |
| `fund_tax_settings_ended` | 409 | The last day on which the managed fund is a multi-rate PIE has passed, so its tax settings cannot be created again, changed or deleted, and their last day cannot be changed. (Accepted 2026-12-29, landed 2026-12-29.) | — | [features/fund-limits.md](features/fund-limits.md) R24 |

The three `document_` codes (accepted 2026-12-13, landed 2026-12-14) are returned by routes that no page calls yet; the Adviser Portal pages of the KYC roadmap's KY4 read `upload.enabled` before they offer an upload, and show `detail` for the other two (C7).

The three codes of the due diligence decision (accepted 2026-12-14, landed 2026-12-14) are returned on routes that pages call today: `due_diligence_not_approved` and `customer_restricted` on the New account form and the reopen action of the Account page, and `customer_restricted` on Place order, the in-kind transfer form and its approval, and the match of a bank receipt, all in the Adviser Portal. None needs special handling: each page shows `detail` (C7). No page calls the submit route yet.

`unit_pricing_settings_in_effect` (accepted 2026-12-25, landed 2026-12-26) is returned by routes that no page calls yet: the pages of a managed fund are item MF6 of the managed fund roadmap. A client that meets it shows `detail` (C7). `management_fee_rate_in_effect` (accepted 2026-12-26, landed 2026-12-26) is one more of them, and `fund_tax_settings_in_effect` (accepted 2026-12-27, landed 2026-12-28) another, and `target_investment_mix_in_effect` (accepted 2026-12-29, landed 2026-12-29) a fourth. `fund_tax_settings_ended` (accepted 2026-12-29, landed 2026-12-29) is a fifth.

The five 409 codes above `portfolio_shared` are added to responses that exist today. Their status, `title`, `detail` and other fields do not change, so the change is additive for every client. The 400 codes already ship with these names.

---

## 5. Authorization server (`identity`)

Tables and package rules live in database design / ADR 0014. This section lists the caller-visible surface.

Protocol paths use **OpenIddict defaults. Do not remap.** Portals and `webapi` follow discovery; do not hard-code these strings in business code.

| Surface | Default path | Notes |
| --- | --- | --- |
| Discovery | `GET /.well-known/openid-configuration` | Authoritative endpoint table |
| JWKS | `GET /.well-known/jwks` | `webapi` validates Bearer; asymmetric signing |
| Authorize | `GET /connect/authorize` | Authorization code + PKCE. Unauthenticated callers hit hosted login |
| Token | `POST /connect/token` | Exchange for access / refresh; also used to refresh. No password grant |
| Revocation | `POST /connect/revocation` | Revoke refresh on logout (default name is revocation, not revoke) |
| End session | `GET/POST /connect/logout` | The client's holder sends `post_logout_redirect_uri`, the client's registered post-logout URI: `{bffOrigin}/` for a portal, `{backOfficeOrigin}/` for Back Office (identity-auth §4.2). IdentityHost passthrough requires the SignOut action in identity-auth R21 |
| Userinfo | `GET /connect/userinfo` | Library default; Phase 1 portal mainly uses access-token claims |
| Hosted login | Password page on `identity` | email + password + tenantCode (SystemAdmin omits tenantCode). **Not** a `/connect` protocol endpoint. Razor Pages at `/login` |

**Portal client**

| Item | Value |
| --- | --- |
| ClientId | `adviser-portal`. `customer-portal` has the same shape ([features/bff-customer-portal.md](features/bff-customer-portal.md) R10, R11) |
| Type | Confidential client + PKCE, held by the portal's BFF; the secret is in host configuration (ADR 0016) |
| Grant | Authorization code + refresh. Password grant off |
| Redirect | `{bffOrigin}/signin-oidc` ([features/bff-adviser-portal.md](features/bff-adviser-portal.md) R11) |
| Post-logout | `{bffOrigin}/` |

**Out (authorization server)**

- Custom `POST /auth/login`, `POST /auth/refresh`, `POST /auth/logout` as a token issuer
- Resource Owner Password Credentials
- A public client that keeps tokens in the browser (ADR 0016)
- A separate identity SQL database
- Invitation, forgot-password, MFA, external IdP

Access lifetime is 15 minutes. Refresh lifetime is 14 days absolute. Hosted login is Razor Pages at `/login`. See identity-auth.

---

## 6. Phase 1 resource catalog (`webapi`)

`/users` is the people-management namespace:

```text
/users/me
/users/tenant-admins
/users/compliance-officers
/users/advisers
/users/customers
```

This is not “a User with child collections”. Do not use `/users/{id}/advisers`. Do not expose a catch-all `GET/POST /users` that branches on `role` in the body.

| Resource | Base path | Verbs | Policy |
| --- | --- | --- | --- |
| Current user | `/users/me` | GET, PUT, PUT password | `users.me` |
| Tenant admins | `/users/tenant-admins` | list / get / create / update / disable / enable | `tenant-admins.manage` |
| Compliance officers | `/users/compliance-officers` | same ([features/compliance-role.md](features/compliance-role.md) R5 to R7; accepted 2026-12-17, landed 2026-12-17) | `compliance-officers.manage` |
| Advisers | `/users/advisers` | same; sub-resource `…/{id}/adviser-statement` GET / PUT and a version by its number, and `GET /users/me/adviser-statement` for the Adviser's own (features/advice-disclosure.md; accepted and landed 2026-12-23) | `advisers.manage`; the own read `users.me` |
| Customers | `/users/customers` | same; sub-resource `…/{customerId}/tax-profile` GET / PUT (features/interest-run.md), with `…/tax-profile/investor-rate-notices` GET / POST (features/fund-tax.md; accepted 2026-12-28, landed 2026-12-28) and `…/tax-profile/ird-number` PUT / DELETE (features/fund-tax-statements.md; accepted 2026-12-28, landed 2026-12-28); `…/{customerId}/tax-years/{taxYear}` GET (features/tax-year-events.md, its cost and threshold fields features/tax-cost-threshold.md, its FIF income fields features/fif-income.md, its closed mark features/closed-tax-year.md, `accounts.read`); `…/{id}/performance` GET (features/customer-performance.md, `accounts.read`); `…/{customerId}/due-diligence` GET / PUT (features/due-diligence-records.md; accepted 2026-12-12, landed 2026-12-12); `…/{customerId}/due-diligence/…` the evidence of identity, ten routes (features/due-diligence-evidence.md; accepted 2026-12-13, landed 2026-12-14); `…/{customerId}/due-diligence/…` the decision, six actions and two reads, and `…/{customerId}/restrictions` set / lift / list (features/due-diligence-decision.md; accepted 2026-12-14, landed 2026-12-14); `…/{customerId}/due-diligence/screening`, `…/screenings`, an own search, a request and four actions on a hit (features/due-diligence-screening.md; accepted 2026-12-14, landed 2026-12-15); `…/{customerId}/due-diligence/review`, its reasons, a check, a no-update decision and the list of those decisions (features/due-diligence-review.md; accepted 2026-12-15, landed 2026-12-15); the record, its evidence and its screenings also take a company or a trust and related parties, on the same routes (features/due-diligence-entities.md; accepted 2026-12-15, landed 2026-12-15); `…/{customerId}/due-diligence/parties/{partyId}/identity-checks` ask, `…/identity-checks/{checkId}/cancel` and `…/verifications/{verificationId}/link/complete` (features/due-diligence-identity-checks.md; accepted 2026-12-16, landed 2026-12-16); `…/{customerId}/account-activity` GET (features/account-monitoring.md; accepted 2026-12-16, landed 2026-12-16); `…/{customerId}/relationship-ends` state / withdraw / list, and `…/{customerId}/due-diligence/file` make (a PDF, or a ZIP with the copies) with `…/file/exports` the list of files made (features/due-diligence-file-and-register.md; accepted 2026-12-16, landed 2026-12-17); `…/{customerId}/fact-find` GET / PUT (features/fact-finds.md; accepted and landed 2026-12-22); `…/{customerId}/risk-profile` GET, with its assessments: record, read and withdraw (features/risk-profiles.md; accepted and landed 2026-12-22); `…/{customerId}/advice-records` list / create / get / save, with `…/discard`, `…/give`, `…/decisions` and `…/withdraw`, and `…/{customerId}/fact-find/versions/{number}` GET (features/advice-records.md; accepted and landed 2026-12-23); `…/{customerId}/disclosures` GET / POST, one line by its id, `POST …/{disclosureId}/acknowledgement` and `POST …/{disclosureId}/withdraw`, and `GET /users/me/disclosures` with one line for the Customer's own (features/advice-disclosure.md; accepted and landed 2026-12-23); `POST …/advice-records/{adviceRecordId}/document`, which has the advice document of a given record made, and `GET /users/me/advice-records/{adviceRecordId}/document`, the file for the Customer (features/advice-document.md; accepted and landed 2026-12-23); `POST …/{customerId}/goal-projections/preview`, which stores nothing (features/goal-projections.md; accepted and landed 2026-12-23); sub-resource `…/{customerId}/advice-review` GET, `…/advice-review/reasons` GET / POST, `…/advice-review/check` POST and `…/advice-review/decisions` GET / POST (features/advice-review.md; accepted and landed 2026-12-24) | `customers.manage` or `customers.manage-own`; the tax year read and the performance read `accounts.read`; approve and decline `due-diligence.approve`; a restriction `customers.restrict`; screenings and hits `due-diligence.screen`; a no-update decision `due-diligence.approve`; the end of a business relationship `customers.manage`; a due diligence file `due-diligence.file`; the read of a fact find and the reads of a risk profile also `due-diligence.manage`; the advice records `advice.read` and `advice.manage`, which the routes of the fact find and the risk profile take too when features/advice-records.md lands; the disclosure lines `advice.read` and `advice.manage`; the preview of a goal projection `advice.manage`; the reads of an advice review `advice.read`, its three writes `advice.manage` |
| Currencies | `/currencies` | GET | Authenticated |
| Countries | `/countries` | GET (the ISO 3166-1 alpha-2 list in Domain, `{ code, name }` sorted by name, no paging). See features/instrument-tax-attributes.md | Authenticated |
| FX rates | `/fx-rates` | GET (the stored rates of one directed pair; platform data). See features/market-data-history.md | Authenticated |
| Tenants | `/tenants` | list / get / create / update / disable / enable; sub-resource `…/{tenantId}/risk-questionnaire` GET / PUT, a version by its number and a preview (features/risk-profiles.md; accepted and landed 2026-12-22); sub-resource `…/{tenantId}/disclosure-statement` GET / PUT and a version by its number (features/advice-disclosure.md; accepted and landed 2026-12-23); sub-resource `…/{tenantId}/projection-assumptions` GET / PUT and a version by its number (features/goal-projections.md; accepted and landed 2026-12-23) | `tenants.manage`; the reads of a risk questionnaire also `advice.read`, and its preview `advice.manage` (features/advice-records.md; accepted and landed 2026-12-23); the reads of a disclosure statement also `advice.read`; the reads of the projection assumptions also `advice.read` |
| Client money accounts | `/tenants/{tenantId}/client-money-accounts` | list / get / create / disable / enable. See features/client-money-accounts.md; `bankConnection`, `bankFeed` in features/deposit-matching.md | `tenants.manage` |
| Firm bank accounts | `/tenants/{tenantId}/firm-bank-accounts` | list / get / create / disable / enable: the firm's own bank account per currency, into which a managed fund pays its fund charges. See features/fund-charges.md R22 (accepted 2026-12-26, landed 2026-12-26) | `tenants.manage` |
| Managed funds | `/managed-funds` | list / get / create / update / close / reopen; `POST …/{id}/accounts` opens a fund account (201 `{ id }`, the PublicId of the Account). No DELETE: a fund is never deleted. See features/managed-funds.md (accepted and landed 2026-12-25). `GET …/{id}/valuations` and `GET …/{id}/valuations/{date}`: the fund valuations of a fund, the net asset value of each day with its lines; no route writes one. See features/fund-valuation.md (accepted 2026-12-25, landed 2026-12-26) and §7.18. The unit of a fund: `POST …/{id}/unit` sets up the units (201 `{ id }`, the PublicId of the unit Instrument; once); `…/{id}/unit-pricing-settings` list / get / create / update / delete (a row in effect → 409 `unit_pricing_settings_in_effect`); `GET …/{id}/unit-prices` and `GET …/{id}/unit-prices/{date}`; `POST …/{id}/unit-prices/{date}/release`, `…/pass`, `…/stated-value`, `…/stated-value/approve` and `…/stated-value/withdraw` settle a held price; `GET …/{id}/unit-register` and `GET …/{id}/unit-register/lines`. No route writes a price row or a register line. See features/fund-units.md (accepted 2026-12-25, landed 2026-12-26) and §7.18 The fund charges of a fund: `…/{id}/management-fee-rates` list / get / create / update / delete (a rate in effect → 409 `management_fee_rate_in_effect`); `…/{id}/expenses` list / get / create / update / delete with `…/approve`, `…/stop` and `…/pay`; `GET …/{id}/fund-charge-accruals`; `GET …/{id}/fund-charge-payments`, the item and `…/pay`. See features/fund-charges.md (accepted 2026-12-26, landed 2026-12-26) and §7.18. The pricing errors of a fund: `GET …/{id}/unit-price-checks` and `…/{date}` work a past day out again and write nothing; `…/{id}/pricing-errors` list / get / create / update / delete with `…/propose`, `…/withdraw`, `…/approve` and `…/follow-up`; `GET …/{errorId}/deals`; `GET …/{errorId}/compensation-lines` with `…/{lineId}/record-payment`. See features/fund-pricing-errors.md (accepted 2026-12-27, landed 2026-12-27) and §7.18. The tax settings and the income of a fund: `…/{id}/tax-settings` get / create / update / delete (one record per fund), `GET …/{id}/income` and `…/income/{date}`; no route writes a fund income. See features/fund-income.md (accepted 2026-12-27, landed 2026-12-28) and §7.18. The tax of the unit holders: `GET …/{id}/attributions`, `…/attributions/{date}` and `…/{date}/lines`; `GET …/{id}/tax-quarters`, the item and `…/lines`, with `POST …/release` and `…/record-payment`; `GET …/{id}/unit-holder-tax-details`; no route writes an attribution or a tax line. See features/fund-tax.md (accepted 2026-12-28, landed 2026-12-28) and §7.18. The figures for Inland Revenue: `PUT …/{id}/tax-settings/ird-number`; `GET …/tax-quarters/{quarterId}/return` and `POST …/exit-notices`; `GET …/{id}/tax-years`, the item and `…/unit-holders`; `…/{id}/inland-revenue-files` list / create, which answers with the file. See features/fund-tax-statements.md (accepted 2026-12-28, landed 2026-12-28) and §7.18. The fund update: `GET …/{id}/returns`; `…/{id}/fund-update-settings` get / replace; `…/{id}/target-investment-mixes` list / get / create / update / delete (a row in effect → 409 `target_investment_mix_in_effect`); `GET …/{id}/fund-updates` and `…/{quarterEnd}`, with `POST …/release` and `…/withdraw`. See features/fund-update.md (accepted 2026-12-29, landed 2026-12-29) and §7.18. The limits of a fund: `GET …/{id}/limit-checks` and `…/{date}`; `…/{id}/limit-breaches` list / get / record, `POST …/{breachId}/end`, `…/withdraw`, `…/assessments`; `GET …/{id}/pie-requirements`; `PUT …/{id}/tax-settings/last-day` (settings whose last day has passed → 409 `fund_tax_settings_ended`). See features/fund-limits.md (accepted 2026-12-29, landed 2026-12-29) and §7.18 | `managed-funds.read` / `managed-funds.manage` |
| Dealing instructions | `/dealing-instructions` | list / get / create (an application or a redemption; `Idempotency-Key`); `POST …/{id}/cancel`. No PUT or DELETE. See features/fund-dealing.md (accepted 2026-12-26, landed 2026-12-26) and §7.18 | `dealing-instructions.read` / `dealing-instructions.place` |
| Dealing funds | `/dealing-funds` | GET (the Open funds of the Tenant that have a unit, with the last price, the next cut-off and the dealing settings). See features/fund-dealing.md R43 (accepted 2026-12-26, landed 2026-12-26). `GET …/{managedFundId}/fund-updates` and `GET …/{quarterEnd}/download`, which answers with a PDF: the released fund updates of a fund. See features/fund-update.md R42, R43 (accepted 2026-12-29, landed 2026-12-29) | `dealing-instructions.read` |
| Fund bank accounts, fund safekeeping accounts | `/tenants/{tenantId}/managed-funds/{fundId}/bank-accounts`, `…/safekeeping-accounts` | list / get / create / disable / enable. No PUT. The bank account and the account at a custodian that hold the assets of one managed fund in one currency; never returned by the client money account or the safekeeping account routes. See features/managed-funds.md R17, R18 (accepted and landed 2026-12-25) | `tenants.manage` |
| Ledger check | `/tenants/{tenantId}/ledger-check` | GET (a read of the Tenant's holdings and Accounts whose walk disagrees with the stored figures; optional `accountId`; nothing stored). It also lists the Accounts whose units on the unit register of a managed fund differ from the holding of the unit Instrument, `unitRegisters` (features/fund-units.md R19; accepted 2026-12-25, landed 2026-12-26). See features/ledger-check.md; a TenantAdmin reads the caller's own Tenant, features/tenant-admin-ledger-reads.md | `ledger-check.read` |
| Bank connections | `/bank-connections` | list (names and adapters from configuration). See features/deposit-matching.md | `tenants.manage` |
| Market data connections | `/market-data-connections` | list (names, adapters, symbol suffixes from configuration, and the state of each price feed and corporate action feed). See features/simulated-instruments.md and features/corporate-actions.md | `tenants.manage` |
| Corporate action announcements | `/corporate-action-announcements` | list (platform data, newest first; filters `connection`, `status`). See features/corporate-actions.md | `tenants.manage` |
| Broker connections | `/broker-connections` | list (names and adapters from configuration, and the state of each execution report feed). See features/orders.md | `tenants.manage` |
| Screening connections | `/screening-connections` | list (names, adapters and countries from configuration, and the state of the last check). See features/due-diligence-screening.md (accepted 2026-12-14, landed 2026-12-15) | `tenants.manage` |
| Screening hits | `/screening-hits` | list (the hits of the caller's Tenant, the one seen first at the top; filters `status`, `kind`). See features/due-diligence-screening.md (accepted 2026-12-14, landed 2026-12-15) | `due-diligence.screen` |
| Identity check connections | `/identity-check-connections` | list (names, adapters and countries from configuration, and the state of the last check). See features/due-diligence-identity-checks.md (accepted 2026-12-16, landed 2026-12-16) | `tenants.manage` |
| Review reasons | `/review-reasons` | list (the review reasons of the Customers in the caller's scope that the caller may read, the one raised first at the top; filters `status`, `kind`). See features/due-diligence-review.md (accepted 2026-12-15, landed 2026-12-15) | `customers.manage` or `customers.manage-own` |
| Monitoring alerts | `/monitoring-alerts` | list (the alerts of the caller's Tenant, the one raised first at the top; filters `status`, `rule`, `customerId`), get, `POST` (an alert by hand, 201 `{ id }`), `POST /monitoring-alerts/close` (204). See features/account-monitoring.md (accepted 2026-12-16, landed 2026-12-16) | `monitoring-alerts.manage`; an alert by hand `customers.manage` or `customers.manage-own` |
| Suspicion records | `/suspicion-records` | list (newest first; filters `customerId`, `status`), get, create (201 `{ id }`), `POST …/{id}/decide` (204, `rowVersion`). See features/account-monitoring.md (accepted 2026-12-16, landed 2026-12-16) | `suspicion-records.manage` |
| Reliance arrangements | `/reliance-arrangements` | list (the arrangements of the caller's Tenant, by firm name; filters `direction`, `status`, `basis`, `search`), get, create (201 `{ id }`), update (`rowVersion`), `POST …/{id}/end` (204, `rowVersion`). See features/due-diligence-reliance.md (accepted and landed 2026-12-17) | `reliance-arrangements.manage` to write; that, `customers.manage`, `customers.manage-own` or `due-diligence.manage` to read |
| Advice records | `/advice-records` | list (the advice records of the Customers in the caller's scope, every status, the records in preparation first and then the latest given; filters `status`, `decision`, `profileMatch`, `customerId`, and `disclosure` with features/advice-disclosure.md, accepted and landed 2026-12-23). The records themselves are a sub-resource of a Customer. See features/advice-records.md (accepted and landed 2026-12-23) | `advice.read` |
| Advice review reasons | `/advice-review-reasons` | list (the advice review reasons of the Customers in the caller's scope, the one raised first at the top; filters `status`, `kind`, `customerId`). The reasons of one Customer, the check and the no-new-advice decision are a sub-resource of a Customer. See features/advice-review.md (accepted and landed 2026-12-24) | `advice.read` |
| Execution reports | `/execution-reports` | list (platform data, newest first; filters `connection`, `status`). See features/orders.md | `tenants.manage` |
| Statement lines | `/statement-lines` | list / get; match / ignore / request-return / reopen / unmatch. See features/deposit-matching.md and features/bank-returns.md (returns, recalls, debit lines) | `statement-lines.manage` |
| Nominated bank accounts | `/nominated-bank-accounts` | list / get / create; verify / reject / remove. No PUT. See features/withdrawals.md | `nominated-bank-accounts.read` / `.manage` / `.verify` |
| Withdrawals | `/withdrawals` | list / get / create (`Idempotency-Key`); approve / reject / cancel. See features/withdrawals.md | `withdrawals.read` / `.request` / `.approve` |
| Bank reconciliations | `/bank-reconciliations` | overview / list / get / create (run now). No PUT or DELETE: a run never changes. See features/bank-reconciliation.md | `bank-reconciliations.manage` |
| Instruments | `/instruments` | list / get / create / update / disable / enable; `GET …/prices` (features/market-data-history.md); `PUT …/tax-attributes` (features/instrument-tax-attributes.md); `PUT …/asset-categories` (features/portfolio-purpose.md; accepted and landed 2026-12-23). The unit Instrument of a managed fund is created on its fund and takes no create, update, disable or enable here (features/fund-units.md R5, R6; accepted 2026-12-25, landed 2026-12-26) | `instruments.read` / `instruments.create` / `instruments.manage` |
| Accounts | `/accounts` | list / get / create / update / close / reopen; `GET …/cash-balance`; `GET …/deposit-instructions` (features/client-money-accounts.md); sub-resource `…/closures`: request (`Idempotency-Key`) / list / get (features/account-closure.md); `customerName` on the item, the `status` filter, the search by the Customer's name and the order of the list (features/accounts-list-filters.md); `GET …/interest-accruals` (features/interest-run.md); `GET …/valuation?date=` (features/account-valuation.md); `GET …/valuations`, `GET …/valuations/{date}` (features/valuation-run.md); `GET …/performance` (features/account-performance.md). An Account belongs to a Customer or to a managed fund; the list returns the accounts of Customers, and with the filter `managedFundId` the fund accounts of one managed fund, which are opened on the fund and not here (features/managed-funds.md R10 to R15; accepted and landed 2026-12-25) | `accounts.read` / `accounts.create` / `accounts.manage`; closures `account-closures.read` / `.request` |
| Transactions | `/transactions` | list (newest first) / get / create (one route per type, §7.7) / reverse | `transactions.read` / `transactions.create` |
| Net worth | `/net-worth`, `/users/customers/{id}/net-worth`, `/net-worth/funds-under-management`, `/net-worth/funds-under-management/movement` | GET. See features/net-worth.md; `breakdowns.byCustodyMode` in features/custody-mode-grouping.md; `folded` and the funds under management series (`from`, `to`) in features/valuation-history.md; `folded` on each breakdown entry and each top holding, and the order and the limit of `topHoldings`, in features/net-worth-breakdown-fold.md; the movement of funds under management (`from`, `to`, both required) in features/funds-under-management-report.md (accepted 2026-12-10, landed 2026-12-10) | `accounts.read` |
| Portfolios | `/portfolios`, `/accounts/{id}/portfolio`, `/accounts/{id}/rebalance` | list / get / create / update / disable; assign / unassign / rebalance. See features/portfolios.md. `PUT /portfolios/{id}/purpose` (features/portfolio-purpose.md; accepted and landed 2026-12-23). `POST /accounts/{id}/portfolio/advice`, the advice link of the Active assignment, and `GET /accounts/{id}/portfolio/assignments`, the history of an account's assignments (features/advice-assignments.md; accepted and landed 2026-12-23) | `portfolios.read` / `portfolios.manage` + `transactions.create`; the advice link `advice.manage`, and the history `portfolios.read` or `advice.read` |
| Fees | `/fees/trade-schedules` (namespace `/fees`) | list / get / create / update / delete. See features/trade-fees.md | `fees.read` / `fees.manage` |
| Advisory fee schedules | `/fees/advisory-schedules` (namespace `/fees`) | list / get / create / update / delete; `POST …/preview`. See features/advisory-fee-accrual.md | `fees.read` / `fees.manage` |
| Advisory fee runs | `/fees/advisory-runs` (namespace `/fees`) | list / get / create (start a run through a date). No PUT or DELETE: a run never changes. See features/advisory-fee-accrual.md | `advisory-fee-runs.read` / `.start` |
| Fee income | `/fees/income` (namespace `/fees`) | GET with `from` and `to`, both required. A read: nothing is stored. See features/fee-income-report.md (accepted 2026-12-10, landed 2026-12-10) | `fees.read` |
| Advisory fee charges | `/accounts/{accountId}/advisory-fee-charges` | list / get; `POST …/{id}/waive`. No create, update or delete: the advisory fee run writes a charge and nothing deletes one. See features/advisory-fee-collection.md | `accounts.read` / `advisory-fee-charges.waive` |
| Interest | `/interest/rate-schedules`, `/interest/runs` (namespace `/interest`) | rate schedules: list / get / create / update / delete; runs: list / get / create (start a run). See features/interest-run.md | `interest-rates.read` / `.manage`; `interest-runs.read` / `.start` |
| Valuation runs | `/valuation-runs` | list / get / create (start a run through a date). No PUT or DELETE: a run never changes. See features/valuation-run.md. A run also values each managed fund of the Tenant, as a second step (features/fund-valuation.md R22; accepted 2026-12-25, landed 2026-12-26). With the unit of a fund a run takes three steps: the fund accounts, the funds with the unit price of each pricing day, the other Accounts (features/fund-units.md R34; accepted 2026-12-25, landed 2026-12-26) | `valuation-runs.read` / `.start` |
| Ledger replays | `/ledger-replays` | list / get the records of ledger replays; POST runs a ledger repair of a Tenant, an Account or one holding (200 result, not 201). No PUT or DELETE: a record never changes. See features/ledger-replay.md; a TenantAdmin reads the records of the caller's Tenant, features/tenant-admin-ledger-reads.md | `ledger-replays.read` (GET), `tenants.manage` (POST) |
| Corporate actions | `/corporate-actions` | list / get / create / update; cancel / apply; the end of a dividend; entitlements. See features/corporate-actions.md | `corporate-actions.read` / `corporate-actions.manage` |
| Orders | `/orders` | list / get / create (`Idempotency-Key`) / preview; cancel; resolve the break of a fill, or try a break held with `PeriodClosed` again after a reopening (both `transactions.adjust`). No PUT: an order never changes. See features/orders.md, features/trade-settlement.md and features/broken-trade-retry.md. The create takes an optional `adviceRecordId`, and the item carries `adviceRecord` (features/advice-assignments.md; accepted and landed 2026-12-23) | `orders.read` / `orders.place` |
| Trade settlements | `/trade-settlements` | list / get; pay again / set aside. No create: the `worker` creates them from the broker's `Settlement` report. See features/trade-settlement.md | `trade-settlements.manage` |
| Rebalances | `/rebalances` | list / get; confirm / cancel. No create: `POST /accounts/{id}/rebalance`, assign and the rebalance job propose. See features/rebalances.md | `rebalances.read` / `rebalances.confirm` |
| Migration batches | `/migration-batches` | list / get / create / replace (PUT); submit / return / cancel / post. Funding is `POST /statement-lines/{id}/match` with `migrationBatchId`. See features/migration-batches.md | `migration-batches.manage` |
| In-kind transfers | `/in-kind-transfers` | list / get / request; approve / reject / cancel / set aside. See features/in-kind-transfers.md | `in-kind-transfers.read`, `.request`, `.approve` |
| Custody movements | `/custody-movements` | list / get; ignore / reopen. See features/in-kind-transfers.md | `custody-movements.manage` |
| Custodian reconciliations | `/custodian-reconciliations` | overview / list / get / run now. See features/in-kind-transfers.md | `custodian-reconciliations.manage` |
| Period close | `/period-close/changes` | list / get / create (a close or a reopening of the Tenant's close date, 201 `{ id }`). No PUT or DELETE: a record never changes. See features/period-close.md | `period-close.manage` |
| Adjustment requests | `/adjustment-requests` | list / get / request (`Idempotency-Key`); approve / reject / cancel. No PUT: a request never changes. See features/adjustment-review.md | `transactions.adjust` |
| Reports | `/reports` | list / request / schedules / executions / download | `reports.customer.read` / `reports.customer.create` / `reports.book.read` / `reports.book.create` / `reports.tenant.read` / `reports.tenant.create`; the report `customer-advice-document` takes `advice.read` on these routes (features/advice-document.md; accepted and landed 2026-12-23) |

Path `{id}` is always PublicId.

Phase 1 has **no** `/auth/*`, `/holdings`, `/dashboard`, invitation, or forgot-password. `/instruments`, `/accounts`, and `/transactions` are landed.

---

## 7. Endpoint notes

Field rules belong in each Feature Spec. This section only locks the catalog and cross-slice conventions.

### 7.1 Current user

| Method | Route | Success |
| --- | --- | --- |
| GET | `/users/me` | 200 profile |
| PUT | `/users/me` | 204 |
| PUT | `/users/me/password` | 204 |

- Every authenticated role may call these (including Customer and SystemAdmin). 
- `GET /users/me` also carries `compliancePermissions`, `true` or `false`, for a TenantAdmin, an Adviser and a ComplianceOfficer: whether the caller holds the eight compliance permissions at that request. `role` also takes `complianceOfficer` ([features/compliance-role.md](features/compliance-role.md) R22; accepted 2026-12-17, landed 2026-12-17).
- Profile PUT updates `name` only (may include `rowVersion`). Email / Role / TenantId / Status cannot change here.
- Password change requires the current password. On success, revoke that subject’s OpenIddict tokens. The caller must run the authorization-code flow again.
- Not a token endpoint. Do not return tokens.

### 7.2 Currencies

`GET /currencies` and `GET /currencies?enabledOnly=true|false`.

| `enabledOnly` | Behaviour |
| --- | --- |
| Omitted or `false` | All rows (including disabled) |
| `true` | Enabled rows only |
| Any other value | 400 |

Countries ([features/instrument-tax-attributes.md](features/instrument-tax-attributes.md) R6): `GET /countries` for any authenticated caller, no policy. It returns every officially assigned ISO 3166-1 alpha-2 code with its English short name as `{ code, name }`, sorted by name, without paging. The list is a constant in Domain; there is no table and no write route.

Item: `{ code, name, decimalPlaces, isActive }`. Sorted by `code`. No “disabled-only” query. No pagination. No write API. No `GET /currencies/{code}`. Column and JSON renamed 2026-09-21: `IsEnabled` → `IsActive`.

Any authenticated caller (default Authorize; no `currencies.read`). Seed: NZD, AUD, USD, EUR, GBP, JPY.

Field rules and `Money` live in [features/currencies.md](features/currencies.md).

### 7.3 Tenants

Manage verbs: SystemAdmin only (`tenants.manage`).

Lookup: `GET /tenants/by-code/{code}` uses `tenants.read` (SystemAdmin, TenantAdmin, Adviser). TenantAdmin / Adviser may read only their own code (else 404). Customer → 403.

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET | `/tenants/by-code/{code}` | `tenants.read` | 200 item |
| GET | `/tenants` | `tenants.manage` | 200 paged list |
| GET | `/tenants/{id}` | `tenants.manage` | 200 |
| POST | `/tenants` | `tenants.manage` | 201 `{ id }` |
| PUT | `/tenants/{id}` | `tenants.manage` | 204 |
| POST | `/tenants/{id}/disable` | `tenants.manage` | 204 |
| POST | `/tenants/{id}/enable` | `tenants.manage` | 204 |

- POST body: `name`, `code`, `reportingCurrency`, required `allowedCustodyModes` (array of `External` / `Custodial`, non-empty, no repeats; bad shape → 400 `errors.AllowedCustodyModes`), optional `brokerConnection` (a name from configuration, else 400 `errors.BrokerConnection`)
- PUT body: `name`, `reportingCurrency`, `rowVersion`; optional `allowedCustodyModes` and `brokerConnection` (omitted, or `null` for the connection, = unchanged)
- The item on list, get and by-code carries `allowedCustodyModes`, `clientMoneyCurrencies`, `brokerConnection` (`null` when none) and `closedThrough` (`yyyy-MM-dd`, or `null` when none; read only here, changed only by `POST /period-close/changes`, [features/period-close.md](features/period-close.md) R29). It also carries `firmDetails`, `{ name, address, contact, note }`, each a string or `null`: the lines a document for a Customer prints about the firm. `POST /tenants` and `PUT /tenants/{id}` take it as an optional member; on PUT, omitted or `null` leaves it unchanged and a value replaces all four; a text that is too long or has too many lines → 400 `errors.FirmDetails` ([features/customer-statement.md](features/customer-statement.md) R29, R30, landed 2026-12-08).
- `riskRatings` (accepted 2026-12-14, landed 2026-12-14; [features/due-diligence-decision.md](features/due-diligence-decision.md) R23 to R25): the item carries 1 to 10 `{ name, band }`, `band` being `Low`, `Medium` or `High`. Optional on POST (omitted or `null`: `Low`, `Medium`, `High`) and on PUT (omitted or `null`: unchanged; present: it replaces the list); a wrong shape → 400 `errors.RiskRatings`. Each entry also carries `requiresEnhanced`, optional on a write, `true` for the band `High` when it is left out or `null`; a value that is not `true`, `false` or `null` → 400 `errors.RiskRatings` ([features/due-diligence-enhanced.md](features/due-diligence-enhanced.md) R33; accepted 2026-12-14, landed 2026-12-14).
- `screening` (accepted 2026-12-14, landed 2026-12-15; [features/due-diligence-screening.md](features/due-diligence-screening.md) R6, R46): the item carries `{ connection, approvalWaits, repeatDays, country, countryName }`; `connection` is a configured screening connection or `null`, `repeatDays` is `null` or 1 to 366, and the country is read only. Optional on POST (omitted or `null`: no connection, `true`, 30) and on PUT (omitted or `null`: unchanged; present: its three settings replace the stored ones, and all three must be in it); an unknown connection or a wrong shape → 400 `errors.Screening`. `GET /screening-connections` (`tenants.manage`) lists `{ name, adapter, country, countryName, checks }`, where `checks` is `{ lastSucceededAt, lastFailedAt, lastFailure }` or `null`.
- `review` (accepted 2026-12-15, landed 2026-12-15; [features/due-diligence-review.md](features/due-diligence-review.md) R30, R31, R42): the item carries `{ changes, enhancedReviewMonths }`; `changes` lists none, one or both of `TaxResidencyChanged` and `BankAccountName`, and `enhancedReviewMonths` is `null` or 1 to 120. Optional on POST (omitted or `null`: both changes and 12) and on PUT (omitted or `null`: unchanged; present: it replaces both, and both must be in it); a wrong shape → 400 `errors.Review`. Each entry of `riskRatings` also carries `reviewMonths`, `null` or 1 to 120; left out on a write, it follows the band (`null` for `Low`, 24 for `Medium`, 12 for `High`); a wrong value → 400 `errors.RiskRatings`.
- `identityChecks` (accepted 2026-12-16, landed 2026-12-16; [features/due-diligence-identity-checks.md](features/due-diligence-identity-checks.md) R6, R35): the item carries `{ connection, country, countryName }`; `connection` is a configured identity check connection or `null`, and the country is read only. Optional on POST (omitted or `null`: no connection) and on PUT (omitted or `null`: unchanged; present: it replaces the setting, and `connection` must be in it); an unknown connection or a wrong shape → 400 `errors.IdentityChecks`. `GET /identity-check-connections` (`tenants.manage`) lists `{ name, adapter, country, countryName, checks }`, where `checks` is `{ lastSucceededAt, lastFailedAt, lastFailure }` or `null`.
- `monitoring` (accepted 2026-12-16, landed 2026-12-16; [features/account-monitoring.md](features/account-monitoring.md) R30 to R33): the item carries `{ rules, expectedDepositsPercent, inAndOutDays, inAndOutPercent, newPayeeDays }` for a caller who holds `tenants.manage` or `monitoring-alerts.manage`, and leaves it out for any other. `POST /tenants` and `PUT /tenants/{id}` take it as optional: omitted or `null` gives the starting value on create and leaves it unchanged on update; when sent, all five members; a wrong shape → 400 `errors.Monitoring`.
- `recordKeeping` (accepted 2026-12-16, landed 2026-12-17; [features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md) R11 to R13): the item carries `{ retentionYears, reviewOverdueDays }` for every caller who reads it: the years after the end of a business relationship for which the firm keeps its records (5 to 50, 5 to start), and the days after which a due diligence record that is due for review is overdue (1 to 365, 30 to start). `POST /tenants` and `PUT /tenants/{id}` take it as optional: omitted or `null` gives the starting value on create and leaves it unchanged on update; when sent, both members; a wrong shape → 400 `errors.RecordKeeping`.
- `compliance` (accepted 2026-12-17, landed 2026-12-17; [features/compliance-role.md](features/compliance-role.md) R14 to R17): the item carries `{ reserved }`, `true` or `false`, for every caller who reads the item. `POST /tenants` and `PUT /tenants/{id}` take it as an optional member; a wrong shape, and `"reserved": true` for a Tenant with no Active ComplianceOfficer → 400 `errors.Compliance`. While it is `true` a TenantAdmin of the Tenant holds none of the compliance permissions (§3.1).
- `advice` (accepted and landed 2026-12-23; [features/advice-assignments.md](features/advice-assignments.md) R12 to R15): the item carries `{ assignmentNeedsAdvice, adviceMonths }`, for every caller who reads it. `POST` and `PUT` take it as an option, with both members; omitted or `null` gives `false` and 12 on create and leaves it unchanged on update; a wrong shape → 400 `errors.Advice`. While `assignmentNeedsAdvice` is `true`, the assign of a portfolio needs advice (§7.6), else 400 `advice_required`.
- `disclosure` (accepted and landed 2026-12-23; [features/advice-disclosure.md](features/advice-disclosure.md) R30 to R33): the item carries `{ adviceNeedsDisclosure }`, for every caller who reads it. `POST` and `PUT` take it as an option, with that one member as a boolean; omitted or `null` gives `false` on create and leaves it unchanged on update; a wrong shape → 400 `errors.Disclosure`. While it is `true`, the give of an advice record needs the first stage of the Customer's disclosure to be complete as of the day of the advice (§7.4), else 400 `disclosure_required`.
- `adviceReview` (accepted and landed 2026-12-24; [features/advice-review.md](features/advice-review.md) R34 to R36): the item carries `{ reviewMonths, riskProfileMonths, kinds }`, for every caller who reads it. `POST` and `PUT` take it as an option, with all three members; omitted or `null` gives 12, 36 and the names `FactFindChanged`, `RiskProfileChanged` and `SuitedProfilesChanged` on create and leaves it unchanged on update; a wrong shape → 400 `errors.AdviceReview`. Each number is `null` or 1 to 120, and `kinds` holds none to all five of those three names, `PortfolioWeightsChanged` and `AssignedWithoutAdvice`. It stops nothing.
- `code` is immutable after create (login key). Reporting currency may change (no ledger balance is keyed on it).
- After disable, that Code must not complete login; existing refresh fails once the outbox delivers `TenantDisabled`. Its people get 403 from `webapi` at once. Person `Status` is not bulk-updated.
- Field rules: [features/tenants.md](features/tenants.md), [features/tenant-custody-modes.md](features/tenant-custody-modes.md), [features/orders.md](features/orders.md) R3, R4.

Sub-resources and configuration lists of a Tenant, all `tenants.manage` but the ledger check (`ledger-check.read`), the reads and the preview of the risk questionnaire and the reads of the disclosure statement, with no problem code of their own:

| Route | Verbs | Notes |
| --- | --- | --- |
| `/tenants/{tenantId}/client-money-accounts` | list, get, create (201 `{ id }`), `POST …/{id}/disable`, `POST …/{id}/enable` (`rowVersion`). No PUT | One active row per currency and an account number active on one row only, else 400 `errors.Currency` / `errors.AccountNumber`. Create requires `bankConnection`, a name from configuration (else 400 `errors.BankConnection`). The item carries `bankConnection` and `bankFeed` (`{ lastSucceededAt, lastFailedAt, lastFailure }` or `null`). [features/client-money-accounts.md](features/client-money-accounts.md), [features/deposit-matching.md](features/deposit-matching.md) |
| `/tenants/{tenantId}/safekeeping-accounts` | list, get, create, disable, enable. No PUT | One active per currency. [features/in-kind-transfers.md](features/in-kind-transfers.md) R2–R7 |
| `/tenants/{tenantId}/managed-funds/{fundId}/bank-accounts` | list, get, create (201 `{ id }`), `POST …/{id}/disable`, `POST …/{id}/enable` (`rowVersion`). No PUT | Accepted and landed 2026-12-25; [features/managed-funds.md](features/managed-funds.md) R1, R17. The fund bank accounts of one managed fund. The body and the item are those of a client money account, and the item carries `managedFundId`. At most one active row per fund and currency, else 400 `errors.Currency`; an account number active on one row only, among client money accounts and fund bank accounts together, else 400 `errors.AccountNumber`. A fund of another Tenant than `{tenantId}` → 404. Create on a Closed fund → 400; on a disabled Tenant → §4.1 `target=tenant`. `GET /tenants/{tenantId}/client-money-accounts` never returns one, and `clientMoneyCurrencies` does not count it |
| `/tenants/{tenantId}/managed-funds/{fundId}/safekeeping-accounts` | list, get, create (201 `{ id }`), disable, enable (`rowVersion`). No PUT | Accepted and landed 2026-12-25; [features/managed-funds.md](features/managed-funds.md) R1, R18. The fund safekeeping accounts of one managed fund. The body and the item are those of a safekeeping account, and the item carries `managedFundId`. At most one active row per fund and currency, else 400 `errors.Currency`; an account number active on one row only, among the rows of both kinds. `GET /tenants/{tenantId}/safekeeping-accounts` never returns one |
| `GET /tenants/{tenantId}/ledger-check` | get (200 item) | Optional `accountId` (Account `PublicId`; not a GUID → 400 `errors.AccountId`; missing or another Tenant's → 404). Lists only what does not agree, with every step; not paged; read at `SNAPSHOT`; stores nothing. `ledger-check.read`: a SystemAdmin reads any Tenant; a TenantAdmin reads the caller's own Tenant, any other id → 404. [features/ledger-check.md](features/ledger-check.md) R24–R27, [features/tenant-admin-ledger-reads.md](features/tenant-admin-ledger-reads.md) R6–R8. The item also carries `unitRegisters`, one entry per Account whose units on the unit register of a managed fund differ from its holding of the unit Instrument, and `checked.unitRegisters`; `agrees` is `true` only when that list is empty too. A ledger repair takes no such difference as a candidate ([features/fund-units.md](features/fund-units.md) R18, R19; accepted 2026-12-25, landed 2026-12-26) |
| `/tenants/{tenantId}/risk-questionnaire` | get (the current version, 200 item), `GET …/versions/{number}`, `PUT` (204), `POST …/preview` (200) | Accepted and landed 2026-12-22; [features/risk-profiles.md](features/risk-profiles.md) R1, R5 to R19. The write takes `tenants.manage`; the reads `tenants.manage` or `advice.read`, and the preview `tenants.manage` or `advice.manage` ([features/advice-records.md](features/advice-records.md) R2), for the Tenant of the caller (another Tenant's id → 404). The item: `version`, `starting`, `name`, `createdAt`, `profiles` of `{ name, description, scoreFrom }` (2 to 10, from the least risk to the most), `questions` of `{ number, kind, text, answers }` with `kind` `Tolerance` or `Capacity` (1 to 40) and answers of `{ number, text, score, ceiling }` (2 to 6), `lowestScore`, `highestScore`. `PUT` takes `name`, `profiles`, `questions` and `replaces`, the number of the current version, and makes a new version; a wrong shape → 400 `errors.Name`, `errors.Profiles` or `errors.Questions`; a stale `replaces` → 409 `stale_row_version`. A Tenant that has written none has the starting questionnaire as version 1. The preview takes `{ version, answers }` and returns `{ version, score, scoreProfile, ceiling, ceilingFrom, workedOutProfile }`; it stores nothing |
| `/tenants/{tenantId}/disclosure-statement` | get (the current version, 200 item), `GET …/versions/{number}`, `PUT` (204) | Accepted and landed 2026-12-23; [features/advice-disclosure.md](features/advice-disclosure.md) R5 to R12, R35. The firm's own texts in seven sections, `Products`, `Limits`, `Reliability`, `Fees`, `Conflicts`, `Complaints` and `Duties`, in versions from 1 that never change; version 0 while none was written. The `PUT` takes `replaces`, `sections`, `materialChanges` and `changeNote`; a stale `replaces` → 409 `stale_row_version`; a wrong shape → 400 `errors.Sections` or `errors.MaterialChanges`. The reads take `tenants.manage` or `advice.read`, with the Tenant of the token for a caller who is not a SystemAdmin (another → 404), and return the advisory fee schedules of the day beside the section `Fees` |
| `/tenants/{tenantId}/projection-assumptions` | get (the current version, 200 item), `GET …/versions/{number}`, `PUT` (204) | Accepted and landed 2026-12-23; [features/goal-projections.md](features/goal-projections.md) R1, R4 to R10. The write takes `tenants.manage`; the reads `tenants.manage` or `advice.read`. The body has `replaces`, `basis`, the three percentages and `returns`; 400 at `errors.Replaces`, `errors.Basis`, `errors.InflationPercent`, `errors.ContributionGrowthPercent`, `errors.SpendingReturnPercent` or `errors.Returns`; a stale `replaces` → 409 `stale_row_version`. A Tenant that has written none has the starting assumptions as version 1 |
| `GET /bank-connections` | list | The configured bank connections, without secrets |
| `GET /broker-connections` | list | The configured names with the state of each execution report feed and `settlementCurrencies` |
| `GET /execution-reports` | list | The stored reports (filters `connection`, `status`) |
| `GET /custodian-connections` | list | The configured custodian connections |

### 7.4 People (TenantAdmin / Adviser / Customer)

Create is a dual write: `AspNetUsers` first (`TenantId` projection), then `Users.IdentityUserId`. Responses never include the password. Create returns 201 `{ id }`.

Phase 1 create may set a password and land in `Active` (invitation is not built; that is not a reason to collapse the status machine to a boolean).

| Resource | Caller | Create required | List scope |
| --- | --- | --- | --- |
| `/users/tenant-admins` | SystemAdmin | `tenantId` (PublicId), `name`, `email`, `password` | Optional tenant filter. Field rules: [features/tenant-admins.md](features/tenant-admins.md) |
| `/users/compliance-officers` | SystemAdmin | `tenantId` (PublicId), `name`, `email`, `password` | Optional tenant filter. Disable of the last Active officer of a Tenant that reserves compliance → 400. Field rules: [features/compliance-role.md](features/compliance-role.md) R5 to R7 (accepted 2026-12-17, landed 2026-12-17) |
| `/users/advisers` | TenantAdmin | `name`, `email`, `password` | Current tenant. Field rules: [features/advisers.md](features/advisers.md) |
| `/users/customers` | TenantAdmin; Adviser (assigned) | `name`, `email`, `password`, `adviserId` | TenantAdmin: tenant; Adviser: self only. Field rules: [features/customers.md](features/customers.md). A ComplianceOfficer lists and reads the Customers of the tenant with `due-diligence.manage` and writes none; the same name is a third one, beside `customers.manage` and `customers.manage-own`, on the routes that read and prepare a due diligence record, on `GET /review-reasons`, on the alert by hand and on the account activity ([features/compliance-role.md](features/compliance-role.md) R10, R11; accepted 2026-12-17, landed 2026-12-17) |

Shared actions (`{collection}` = `tenant-admins` / `compliance-officers` / `advisers` / `customers`):

| Method | Route | Success |
| --- | --- | --- |
| GET | `/users/{collection}` | 200 paged; simple search on name / email |
| GET | `/users/{collection}/{id}` | 200 |
| POST | `/users/{collection}` | 201 `{ id }` |
| PUT | `/users/{collection}/{id}` | 204 (`name`; Customer `adviserId` is TenantAdmin only) |
| POST | `/users/{collection}/{id}/disable` | 204 |
| POST | `/users/{collection}/{id}/enable` | 204 |

Rule summary:

- Email is unique inside a tenant. SystemAdmin email is unique globally. The same email may exist in two tenants.
- Role / TenantId / Email cannot change after create.
- Disable Adviser: reject with 400 while any assigned Customer is not Disabled.
- Disable Customer: no ledger guard in Phase 1.
- An Adviser creating a Customer may only set `adviserId` to self; otherwise 400.
- An Adviser reading another Adviser’s Customer → 404. Cross-tenant is always 404.
- Customer calling `/users/advisers`, `/users/customers`, `/users/tenant-admins`, or `/tenants` → 403.
- Disable and password change revoke that person’s OpenIddict tokens.

People lists reuse the tenants envelope `{ items, page, pageSize, totalCount }` (page default 1, size default 20, max 100). Currencies, people collections, and instruments use `enabledOnly` (omit / `false` = all, `true` = enabled / Active only). Each person item includes `status`. Create on a disabled tenant uses §4.1.

Tax profile ([features/interest-run.md](features/interest-run.md) R1–R8): sub-resource `GET` / `PUT /users/customers/{customerId}/tax-profile` (`customers.manage` or `customers.manage-own`, scope as every `/users/customers` route; a Customer → 403) and `GET /users/me/tax-profile` (`users.me`; a caller who is not a Customer → 404). The item is `{ taxResidency, irdNumberHeld, rwtRatePercent, withholding: { kind, ratePercent, basis }, updatedBy, updatedAt, rowVersion }`; `PUT` takes the three attributes and `rowVersion` (`null` for the first write) and answers 204; stale → 409 `stale_row_version`. The IRD number itself may be stored, only while `irdNumberHeld` is `true`: `PUT …/tax-profile/ird-number` with `{ irdNumber }` and `DELETE …/tax-profile/ird-number` (204 each, no `rowVersion`), and the item carries `irdNumber` masked, `{ masked, storedBy, storedAt }` or `null`; a `PUT` of the profile with `irdNumberHeld` `false` while one is stored → 400 `errors.IrdNumberHeld` ([features/fund-tax-statements.md](features/fund-tax-statements.md) R4 to R6; accepted 2026-12-28, landed 2026-12-28). The item also carries `investorRate`, `investorRates` and `fundTaxRate`, and `GET` / `POST …/tax-profile/investor-rate-notices` list and record what the Customer notified for the income of a managed fund ([features/fund-tax.md](features/fund-tax.md) R4, R5, R37; accepted 2026-12-28, landed 2026-12-28).

Due diligence record (accepted 2026-12-12, landed 2026-12-12, [features/due-diligence-records.md](features/due-diligence-records.md) R1, R20–R24): sub-resource `GET` / `PUT /users/customers/{customerId}/due-diligence` (`customers.manage` or `customers.manage-own`, scope as every `/users/customers` route; a Customer and a SystemAdmin → 403) and `GET /users/me/due-diligence` (`users.me`; the caller's own particulars and what is missing when the caller is a Customer, without the relationship; any other role → 404). The item: `holderKind` (`Individual`), `parties` (one entry: `id`, `kind`, `role`, and `person` with `firstName`, `middleNames`, `familyName`, `dateOfBirth`, `address` as `lines`, `country`, `countryName`), `relationship` (`purpose`, `sourceOfFunds`, `expectedDeposits` as `{ amount, currency }`, `expectedActivity`), `missing`, `updatedBy`, `updatedAt`, `rowVersion`. `PUT` takes the whole document with `rowVersion` (`null` for the first write) → 204; a field left out is cleared; a record that is incomplete is not an error. 400 with `errors` for a reserved kind of holder, a `parties` list that is not the Customer alone, a name over 100 characters, a date of birth outside 1900-01-01 to today, an address without a line or a country of `Countries`, a text over 1,000 characters, expected deposits without amount or currency, and any other field; 409 `stale_row_version`. A Customer with no record reads as an empty item with `rowVersion` `null`, not as 404. No message repeats a value that was sent. No permission or problem code.

Evidence of identity (accepted 2026-12-13, landed 2026-12-14, [features/due-diligence-evidence.md](features/due-diligence-evidence.md) R1, R7 to R36): ten routes under `/users/customers/{customerId}/due-diligence`, with `customers.manage` or `customers.manage-own` and the scope of every `/users/customers` route (a Customer and a SystemAdmin → 403; an id of another Customer → 404). `GET …/evidence` → the parties of the record, each with `unverified`, its `documents` (the number masked as `****4321`, `expired`, `inEvidence`, `sameNumber`, `copies`) and its `verifications`, and `upload` (`enabled`, `maxFileBytes`, `contentTypes`). `POST …/parties/{partyId}/documents` → 201 `{ id }`: `type` (one of eleven), `description`, `issuingCountry`, `number`, `issueDate`, `expiryDate`, `certification`; written once. `GET …/documents/{documentId}` → the document with the number in full; every call is recorded. `DELETE …/documents/{documentId}` → 204 while no verification rests on it, else 409 `document_in_evidence`. `GET …/documents/{documentId}/reads` → an envelope of `{ kind, fileId, readBy, readAt }`, `customers.manage` only. `POST …/documents/{documentId}/files` → 201 `{ id }`: the body is the bytes of one JPEG, PNG or PDF, at most the host's limit (10 MiB unless set); 415, 413, 400 `errors.Content`, 409 `document_upload_off`. `GET …/documents/{documentId}/files/{fileId}/content` → the bytes as an attachment with `Cache-Control: no-store`; every call is recorded; 409 `document_copy_unavailable`. `DELETE …/documents/{documentId}/files/{fileId}` → 204, or 409 `document_in_evidence`. `POST …/parties/{partyId}/verifications` → 201 `{ id }`: `verifies` (`Name`, `DateOfBirth`), `method` (`InPerson`, `CertifiedCopy`, `Electronic`, `Other`), `documents`, `verifiedOn`, `source`, `sourceReference`, `note` and the `rowVersion` of the record; the body carries no name and no date of birth; 409 `stale_row_version`. `POST …/verifications/{verificationId}/withdraw` with `{ reason }` → 204. The two reads of the due diligence record get `unverified` on a party entry, and `GET /users/me/due-diligence` also `documents` as `{ type, recordedAt }`. No message repeats a value that was sent. No permission; three problem codes (§4.2).

Due diligence decision and restriction (accepted 2026-12-14, landed 2026-12-14, [features/due-diligence-decision.md](features/due-diligence-decision.md) R1, R4 to R22, R30 to R43): under `/users/customers/{customerId}/due-diligence`, six actions on the current submission of the record, each with the record's `rowVersion`: `POST …/submit`, `…/return` (`note`), `…/submissions` (201 `{ number }`: a new submission after a decision) and `…/discard` with `customers.manage` or `customers.manage-own`; `POST …/approve` (`level`, `riskRating`, `riskRatingReason`, optional `note`) and `…/decline` (`note`) with `due-diligence.approve`, refused for the person who submitted. `GET …/submissions` (envelope) and `GET …/submissions/{number}` return what each submission held and who did what. The staff read of the record gains `status` (`None`, `InPreparation`, `Submitted`, `Declined`, `Approved`), `change`, `since`, `ready`, `submission` and `approved`; the risk rating, its reason and the note of an approval are returned only to a holder of `due-diligence.approve`. The `PUT` of the record, and recording or withdrawing a verification, are refused outside preparation (400 `errors.Status`). `GET /users/me/due-diligence` gains `status`, `Approved` or `InProgress`. Under `/users/customers/{customerId}/restrictions`, with `customers.restrict`: `POST` (`reason`; 201 `{ id }`), `POST …/{id}/lift` (`note`) and `GET` (envelope, newest first). The Customer item and list gain `dueDiligence` (`{ status, change, since }`) and `restricted`, and the list the filters `dueDiligenceStatus` and `restricted`. Cases: a submit with something missing or unverified → 400 `due_diligence_not_ready`; a stale `rowVersion` → 409 `stale_row_version`; an action from a wrong status, a decision by the submitter, a second restriction in force → 400 at `errors.Status` or its field. A Customer and a SystemAdmin → 403 on every new route. `GET /users/customers` also takes `dueDiligenceSubmissionStatus`, the same names read against the current submission of the record, so that a change that waits beside an approval is listed; an unknown name → 400 `errors.DueDiligenceSubmissionStatus` (due-diligence-decision R48; accepted 2026-12-14, landed 2026-12-14).

Enhanced due diligence (accepted 2026-12-14, landed 2026-12-14, [features/due-diligence-enhanced.md](features/due-diligence-enhanced.md) R1 to R39): no new route. `PUT /users/customers/{customerId}/due-diligence` takes `relationship.sourceOfWealth` and `enhanced` (`null`, or `circumstances`, `reason` and `examines`); the staff read returns them with `level`, `indicators`, and more names in `missing` and `unverified`. `POST …/parties/{partyId}/documents` takes seven more types, and a document carries `group`. `POST …/parties/{partyId}/verifications` takes `Address`, `SourceOfWealth` and `SourceOfFunds` in `verifies`, with a note for a source. `POST …/approve` takes `level` `Enhanced`: it must be the level the submission was prepared at (400 `errors.Level`) and needs `due-diligence.approve-enhanced` as well (403); a rating whose `requiresEnhanced` is `true` is refused at `Standard` (400 `errors.Level`). The order of the checks of an approval: the validator (`level` is `Standard` or `Enhanced`), the permission (403), the Customer in scope (404), the row version (409), the rating on the Tenant's list, the level of the submission, the rating's flag, then the status and the four-eyes rule. `GET /users/me/due-diligence` does not change. No problem code is new.

Screening (accepted 2026-12-14, landed 2026-12-15, [features/due-diligence-screening.md](features/due-diligence-screening.md) R1 to R46): under `/users/customers/{customerId}/due-diligence`, all with `due-diligence.screen` (TenantAdmin; an Adviser, a Customer and a SystemAdmin → 403; an id of another Customer → 404). `GET …/screening` → the Tenant's provider, its two settings, `screened`, and for each party of the record `screened`, the screening that covers it, the one that waits and its hits. `GET …/screenings` → every screening of the record in the list envelope, newest first, with what each answer carried. `POST …/parties/{partyId}/screenings` (201 `{ id }`) records an own search: `searched`, `searchedOn`, `hits` (0 to 20, each `kind`, `name`, `listName`, `detail`, optional `dateOfBirth` and `country`) and the record's `rowVersion`. `POST …/parties/{partyId}/screenings/request` (201 `{ id }`) asks the Tenant's provider again; no provider, or a screening of the same name and date of birth that waits → 400 `errors.Screening`. A party with no family name or no date of birth → 400 `errors.Party`. A screening is `Pending` or `Answered` and keeps the name and the date of birth it screened; the `worker` sends it, never a request. A hit is `Open`, `NotAMatchProposed`, `NotAMatch` or `Match`, of the kind `PoliticallyExposedPerson` or `Sanctions`; four actions, each with the hit's `rowVersion`: `POST …/hits/{hitId}/match` (`note`; for a `Sanctions` hit also `customers.restrict`, and it sets a restriction), `…/dismiss` (`note`), `…/confirm` (by someone other than the person who dismissed, else 400 `errors.Status`) and `…/reopen` (`note`); a hit that is not in the status an action starts from → 400 `errors.Status`; stale → 409 `stale_row_version`. `GET /screening-hits` lists the hits of the caller's Tenant with their Customer, filtered by `status` and `kind`. The staff read of the record gains `screening`: `state` (`NotAsked`, `Waiting`, `Answered`) and `approvalWaits` for every caller, and `screened`, `hitsToDecide` and `matches` for a caller who holds `due-diligence.screen`; `indicators` may also name `PoliticallyExposedPersonMatch` and `SanctionsMatch` for such a caller, and each decision carries `screened`. `POST …/submit` also asks for the screenings and answers as before. `POST …/approve` answers 400 `due_diligence_not_screened` while a hit of a party is not decided, and, while the Tenant's `approvalWaits` is `true`, while a party has no screening that covers it; and 400 `errors.Level` while a party has a match as a politically exposed person and the submission is not at the level `Enhanced` with the circumstance `PoliticallyExposedPerson`. The checks of an approval run in the order of that spec's R40. `GET /users/me/due-diligence` and the Customer item do not change.

Review reasons (accepted 2026-12-15, landed 2026-12-15, [features/due-diligence-review.md](features/due-diligence-review.md) R1 to R42): under `/users/customers/{customerId}/due-diligence/review`, with `customers.manage` or `customers.manage-own` in the scope of the Customer routes unless it says otherwise (a Customer and a SystemAdmin → 403; a Customer the caller cannot see → 404). `GET …/review` → the number of the approved submission, `due`, `dueSince`, `lastReviewedAt`, `checkedAt`, the open reasons the caller may read, the oldest first, and `expiredDocuments`; a caller who holds `due-diligence.approve` also reads `nextReviewOn`. `GET …/review/reasons` → every reason of the record the caller may read, in the list envelope, newest first, with an optional `status` of `Open` or `Closed`. A reason has a `kind` (`ScheduledReview`, `TaxResidencyChanged`, `BankAccountName`, `ScreeningMatch`, `EvidenceWithdrawn`, `RiskRatingNotOnList`, `RaisedByPerson`), the detail of its kind, the submission it was raised against, the submitted submission that answers it, and how it was closed (`Approval` or `NoUpdate`). `ScreeningMatch` is read only with `due-diligence.screen` and `RiskRatingNotOnList` only with `due-diligence.approve`. `POST …/review/reasons` with `{ note }` (201 `{ id }`) raises a reason by hand. `POST …/review/check` (204) has the record checked for reasons at once; the `worker` checks every approved record once a day. `POST …/review/no-update` with `{ reasons, note }` (201 `{ id }`; `due-diligence.approve`, an Adviser → 403) closes the named open reasons with one person's statement that nothing needs to be updated; an id that is not an open reason of the record the caller may read, and a `ScreeningMatch` reason whose hit is a match → 400 `errors.Reasons`. `GET …/review/decisions` → the no-update decisions of the record, newest first; `note` only for a caller who holds `due-diligence.approve`. Each of the three writes for a Customer with no approved record → 400 `errors.Status`. `GET /review-reasons` lists the reasons of the Customers in the caller's scope with their Customer, filtered by `status` and `kind`. The staff read of the record gains `review`: `null` until the record is approved, then `due`, `dueSince`, `lastReviewedAt`, the kinds of the open reasons the caller may read and, with `due-diligence.approve`, `nextReviewOn`. `GET …/submissions/{number}` gains `answers`. `POST …/submit` also keeps the open reasons as answered by the submission, `…/return` clears them and `…/approve` closes them; no answer of the three changes. The Customer item's `dueDiligence` gains `reviewDue`, and `GET /users/customers` the filter `reviewDue` (`true` or `false`, else 400 `errors.ReviewDue`). A record that is due for review is refused nothing. `GET /users/me/due-diligence` does not change.

Companies, trusts and related parties (accepted 2026-12-15, landed 2026-12-15, [features/due-diligence-entities.md](features/due-diligence-entities.md) R1 to R45): no new route, permission or problem code. `PUT /users/customers/{customerId}/due-diligence` takes `holderKind` `Individual`, `Company` or `Trust`, and `parties` with 1 to 30 entries: one of the role `Customer` and the others of the role `Related`, each with a `person` or an `entity` (`legalName`, `legalForm`, `country`, `registrationNumber`, `formedOn`, `address`, `structure`, and for the Customer party of a trust `beneficiaryClasses` and `charitableObjects`). A related entry takes `positions`, `beneficialOwner` (`null`, or `Ownership`, `Control` or both), `actsOnBehalf`, `authority`, `holdsLogin` and `note`. `enhanced` takes the circumstances `PersonalAssetVehicle` and `NomineeArrangement` and, for a trust, `riskMitigated`. The kind changes only before a decision and before any evidence, else 400 `errors.HolderKind`. The staff read returns every party in the current submission with `underDueDiligence` and `unverified`, a related one also with `missing`; the record's `missing` and each `unverified` take more names. `POST …/parties/{partyId}/documents` takes five more types, of the group `Entity`. `POST …/parties/{partyId}/verifications` takes a party of the kind `Entity`, and `Structure` and `Authority` in `verifies`. `GET …/evidence` returns every party of the record, with `former`, and a former party with `name`, the name it had in the latest submission that held it, left out when it has none (R43; by [adviser-portal/adviser-portal-due-diligence-entities.md](adviser-portal/adviser-portal-due-diligence-entities.md) S1, accepted 2026-12-18). A submit, a repeat and `screening.state` read the persons under due diligence; a verification, a screening request and an own search for a former party → 400 `errors.Party`. `GET /users/me/due-diligence` returns the Customer party, the names and the positions of the related parties and, in full, the particulars of the party that holds the login. `GET` / `PUT …/tax-profile` and `GET /users/me/tax-profile`: `rwtRates`, and for a company the rates 28, 33 and 39 (400 `errors.RwtRatePercent` for another). `POST /reports/request` for the report `customer-fif` → 400 `errors.customerId` for a `Company` or a `Trust`. The Customer item and list do not change.

Identity checks (accepted 2026-12-16, landed 2026-12-16, [features/due-diligence-identity-checks.md](features/due-diligence-identity-checks.md) R1 to R35): under `/users/customers/{customerId}/due-diligence`, with `customers.manage` or `customers.manage-own` and the scope of the evidence routes (a Customer and a SystemAdmin → 403; an id of another Customer → 404). `POST …/parties/{partyId}/identity-checks` (201 `{ id }`) asks the Tenant's identity check provider about a party of the kind `Person`: `document` (`null`, or the id of one identity document of the party that holds a number), `consent` (`{ givenOn, how }`, required) and the record's `rowVersion`. No provider, a check of the same details that waits, or the twenty-first check of a party → 400 `errors.IdentityCheck`; an entity, a former party or a party with no family name or no date of birth → 400 `errors.Party`. A check is `Pending`, `Answered` or `Cancelled`; the `worker` sends it, never a request, and its answer is 0 to 10 results, each `{ source, name, dateOfBirth, document, detail }` with `Matched`, `NotMatched` or `NotChecked`. `POST …/identity-checks/{checkId}/cancel` (204) while it is `Pending`. `POST …/parties/{partyId}/verifications` also takes `identityChecks` (0 to 5 answered checks of the same party and particulars; 400 `errors.IdentityChecks`) and, for the method `Electronic`, `link` (`{ mechanism, note, completedOn }`, the mechanism one of `Biometric`, `FirstPayment`, `InPersonVisit` and `Other`; 400 `errors.Link`); an electronic verification names a check or a `source` (400 `errors.Source`). `POST …/verifications/{verificationId}/link/complete` (204) with `completedOn`, an optional `note` and, for `FirstPayment`, `receipt`, the id of a deposit of the Customer that came from a bank statement line (400 `errors.Receipt`). `GET …/evidence` gains `identityCheckProvider`, `identityChecks` and `linkOpen` on each party, and `identityChecks` and `link` on each verification; the staff read of the record gains `linkOpen` on each party. `DELETE …/documents/{documentId}` → 409 `document_in_evidence` also while a pending check names the document. The Customer's own read, the Customer item and the list do not change. No permission and no problem code is new.

Account monitoring (accepted 2026-12-16, landed 2026-12-16, [features/account-monitoring.md](features/account-monitoring.md) R1 to R41): the resources `/monitoring-alerts` and `/suspicion-records` (§6) and `GET /users/customers/{customerId}/account-activity`. An alert and its closing are read and written with `monitoring-alerts.manage`, and an alert by hand with `customers.manage` or `customers.manage-own` in the scope of the Customer routes; a suspicion record with `suspicion-records.manage`; both permissions are held by the TenantAdmin. An Adviser raises an alert and reads none: 403 on the reads and the closing of an alert and on every route of a suspicion record. A SystemAdmin and a Customer → 403 on every route of the spec but the tenant routes. An alert, a suspicion record or a Customer of another Tenant, an unknown id, and a Customer not assigned to the calling Adviser → 404. A closing names 1 to 50 open alerts of one Customer, else 400 `errors.Alerts`; `Unexplained` raises a review reason of the kind `MonitoringAlert` on an approved record, read and named only with `monitoring-alerts.manage`. A decision of a suspicion record takes `rowVersion` (stale → 409 `stale_row_version`). The account activity carries `alerts` only for a holder of `monitoring-alerts.manage`, and an alert item `suspicionRecords` only for a holder of `suspicion-records.manage`. No item of another resource gains a field, and no problem code is new.

The end of a business relationship, and the due diligence file (accepted 2026-12-16, landed 2026-12-17, [features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md) R1 to R31): under `/users/customers/{customerId}`. `POST …/relationship-ends` with `{ endedOn, note }` (201 `{ id }`; `customers.manage`, so an Adviser → 403) states that the Customer stopped being a customer of the firm on a day: a second one while one is in force → 400 `errors.Status`; an `Open` account of the Customer, Custodial or External → 400 `errors.Accounts`; a day before the Customer was created or after the day after the current UTC day → 400 `errors.EndedOn`. `POST …/relationship-ends/{id}/withdraw` with `{ note }` (204) withdraws it, and `GET …/relationship-ends` lists them, newest first, with their notes. The Customer item and list carry `relationship`: `null`, or `{ endedOn, keepUntil }` while an end is in force, for every caller who reads the Customer; `keepUntil` is `endedOn` plus `retentionYears` of the Tenant, and nothing is removed on it. `POST …/due-diligence/file` with `{ copies, reason }` (`due-diligence.file`, TenantAdmin) answers 200 with the due diligence file of the Customer: `application/pdf`, or with `copies` `true` `application/zip` with the PDF and each copy of each document, as an attachment with `Cache-Control: no-store`. `reason` is required, 1 to 500 characters (400 `errors.Reason`); copies above the host's limit → 400 `errors.Copies`. The file prints what the routes of the due diligence specs and of the alerts return to a caller who holds `due-diligence.approve`, `due-diligence.screen`, `customers.restrict` and `monitoring-alerts.manage`; it holds no suspicion record and no full document number. Nothing is stored but a row that says who made it, when and why, and one recorded read for each copy in an archive; `GET …/due-diligence/file/exports` lists the rows. A SystemAdmin and a Customer → 403 on every route; a Customer of another Tenant, an unknown id and an end of another Customer → 404. No read a Customer can call changes. One problem code is new, `business_relationship_ended` (§4.2, §7.6).

Reliance (accepted and landed 2026-12-17, [features/due-diligence-reliance.md](features/due-diligence-reliance.md) R13 to R29): under `/users/customers/{customerId}/due-diligence`. `POST …/parties/{partyId}/verifications` takes a fifth `method`, `Reliance`, with `relianceArrangement`, the id of an arrangement of the Tenant that is `Inward` and in force (else 400 `errors.RelianceArrangement`), and an optional `sourceReference`; it needs no document, and `source` and `link` are refused for it. It covers as every verification does, and the record is submitted and decided as before. `POST …/verifications/{verificationId}/records/request` with `{ requestedOn }` (204) and `POST …/verifications/{verificationId}/records/receive` with `{ receivedOn, documents, note }` (204) record that the firm asked the other firm for the copies of what it used to verify, and that they came; the documents named are documents the verification rests on from then on. Both take the names of the evidence routes, are allowed whatever the status of the record, and change no cover; a wrong state → 400 `errors.Records`. The evidence read returns `reliance` on a verification (the arrangement with the firm name the verification kept, and `records` with the state `NotRequested`, `Requested` or `Received`), and it and the staff read return `reliedOn` and `relianceRecordsAwaited` on each party. A review reason has a ninth kind, `RelianceEnded`, with the detail `{ verification, arrangement }`. `POST …/due-diligence/reliance-file` with `{ arrangement, copies, requestedOn, reason }` (200; `due-diligence.file`, so an Adviser → 403) makes the reliance file of a Customer whose record is `Approved` (else 400 `errors.Status`) for an `Outward` arrangement in force (else 400 `errors.Arrangement`): a PDF, or with `copies` an archive, of the particulars of the parties in the approved submission, the level, and each verification it rests on with its documents. It holds no rating, hit, alert, suspicion record or note. The platform stores no file; `GET …/due-diligence/file/exports` returns the rows of both forms, each with `form`, `arrangement` and `requestedOn`. No problem code is new.

Fact find (accepted and landed 2026-12-22, [features/fact-finds.md](features/fact-finds.md) R1, R23 to R27): sub-resource `GET` / `PUT /users/customers/{customerId}/fact-find` (the read `customers.manage`, `customers.manage-own` or `due-diligence.manage`, the write the first two; scope as every `/users/customers` route; a Customer and a SystemAdmin → 403, and a ComplianceOfficer on the `PUT`) and `GET /users/me/fact-find` (`users.me`; the caller's own fact find when the caller is a Customer, without `updatedBy` and `rowVersion`; any other role → 404). The item: `version`; four parts, each `null` or with `statedOn`: `situation` (`lines` of `{ kind, name, amount, currency }` with `kind` `Income`, `Spending`, `Asset` or `Debt`; `savingsPerYear` as `{ amount, currency }`; `note`), `needs` and `experience` (`text`), `goals` (`items` of `{ id, name, amount, targetDate, importance }` with `importance` `Essential`, `Important` or `NiceToHave`); `missing` (`FinancialSituation`, `Needs`, `Goals`); `totals` (per currency: `income`, `spending`, `assets`, `debts`, not folded); `netWorth` (`asOf`, `currencies`, `folded` and `byCustodyMode` of the Customer's net worth read); `updatedBy`, `updatedAt`, `rowVersion`. `PUT` takes the four parts with `rowVersion` (`null` for the first write) → 204; a part left out is cleared; a fact find that is incomplete is not an error. 400 with `errors` at `Situation`, `Lines`, `SavingsPerYear`, `Note`, `Needs`, `Experience`, `Goals` or `RowVersion`; a stale row version → 409 `stale_row_version`. A Customer with no fact find reads as an empty item, not as 404. Nothing of a fact find is on the Customer item or in a list. No permission and no problem code.

Risk profile (accepted and landed 2026-12-22, [features/risk-profiles.md](features/risk-profiles.md) R2, R20 to R31): sub-resource `GET /users/customers/{customerId}/risk-profile` and `GET …/risk-profile/assessments/{assessmentId}` (`customers.manage`, `customers.manage-own` or `due-diligence.manage`), `POST …/risk-profile/assessments` (201 `{ id }`) and `POST …/risk-profile/assessments/{assessmentId}/withdraw` (204; both `customers.manage` or `customers.manage-own`); scope as every `/users/customers` route; a Customer and a SystemAdmin → 403, and a ComplianceOfficer on the two writes. `GET /users/me/risk-profile` and `GET /users/me/risk-profile/assessments/{assessmentId}` (`users.me`): the caller's own when the caller is a Customer, without `recordedBy`, `currentQuestionnaireVersion` and withdrawn assessments; any other role → 404. The read of a Customer: `current` (the assessment in force with the latest stated day, or `null`), `assessments` (a line each: `id`, `statedOn`, `questionnaireVersion`, `profile`, `departure`, `recordedAt`, `withdrawn`, `current`), `currentQuestionnaireVersion`. The item of an assessment: `id`, `statedOn`, `questionnaireVersion`, `questionnaireName`, `answers` of `{ question, kind, text, answer, answerText, score, ceiling }`, `score`, `scoreProfile`, `ceiling`, `ceilingFrom`, `workedOutProfile`, `profile`, `profileDescription`, `reason`, `note`, `departure` (`None`, `Lower`, `Higher`), `aboveCeiling`, `profileOnList`, `current`, `recordedBy`, `recordedAt`, `withdrawn`. A record takes `questionnaireVersion` (the current version of the firm's risk questionnaire, §7.3, or an earlier version when `statedOn` is on or before the day in New Zealand on which the version after it was written; risk-profiles R21, 2026-12-24), `statedOn`, `answers` of `{ question, answer }` (one for each question), `profile` (`null` for the worked-out profile), `reason` (required exactly when `profile` is another profile) and `note`; refusals are 400 at `errors.QuestionnaireVersion`, `errors.Answers`, `errors.StatedOn`, `errors.Profile`, `errors.Reason` and `errors.Note`. A withdrawal takes `{ note }`; one that is withdrawn already → 400 `errors.Status`. An assessment is never changed, takes no `rowVersion` and no `Idempotency-Key`, and no message repeats a value. No problem code.

Advice records (accepted and landed 2026-12-23, [features/advice-records.md](features/advice-records.md) R1 to R48): sub-resource of a Customer, with the scope of every `/users/customers` route; the reads take `advice.read` and the writes `advice.manage` (a Customer and a SystemAdmin → 403, and a ComplianceOfficer on a write; a Customer the caller cannot see → 404). `GET /users/customers/{customerId}/advice-records` → the records of the Customer in the list envelope. `POST` on it → 201 `{ id }`, a record `InPreparation`; only `title` is required. `GET …/{adviceRecordId}` → the item: `id`, `status` (`InPreparation`, `Given`, `Withdrawn`), `title`, `scope` (`text`, `limits`, `explainedOn`), `replaces`, `replacedBy`, `changeFromEarlier`, `factFind` (`version`, `missing`), `riskProfile` (`assessmentId`, `statedOn`, `profile`, `profileDescription`, `withdrawn`), `netWorth`, `recommendations`, `otherAdvice`, `conduct` (`conflicts`, `extraCare`), `missing`, `given` (`on`, `channel`, `at`, `by`, `adviser`), `decision`, `decisions`, `withdrawn`, `updatedBy`, `updatedAt`, `rowVersion`. A recommendation: `id`, `account` (`null` for a new account), `action` (`Assign`, `Keep`, `Change`, `Remove`), `portfolio` (the portfolio item, as it is now for a record in preparation and as it was for a given one), `heldPortfolio`, `goals`, `reasons`, `benefits`, `risks`, `alternatives`, `whatChanges`, `departureReason`, `profileMatch` (`Named`, `NotNamed`, `NotStated`, `NoProfile` or `null`), `missing`. `PUT …/{adviceRecordId}` (204) takes the whole document with `rowVersion`, for a record in preparation. `POST …/discard` (204) removes a record in preparation. `POST …/give` (204) takes `givenOn`, `channel` (`InPerson`, `Phone`, `VideoCall`, `Email`, `Post`, `Other`), an optional `adviserId`, the Adviser who gave the advice when that is not the Customer's Adviser now (a TenantAdmin names any Adviser of the Tenant, an Adviser only themself, else 400 `errors.AdviserId`; accepted and landed 2026-12-24), and `rowVersion`; it is refused with a 400 at `errors.Scope`, `errors.Content`, `errors.ChangeFromEarlier`, `errors.Replaces` or `errors.Recommendations` while the record needs something, among them a `departureReason` on a recommendation whose profile match is `NotNamed` or `NotStated` (`NotStated`: accepted and landed 2026-12-25). `POST …/decisions` (204) takes `outcome` (`Accepted`, `Declined`, `AcceptedInPart`), `decidedOn`, `channel`, `understanding`, `note` and `rowVersion`, for a given record; a line is added and none is changed. `POST …/withdraw` (204) takes `note` and `rowVersion`, and refuses a record that a later given one replaces, 400 `errors.Status`. Every write after the first carries `rowVersion` (stale → 409 `stale_row_version`), and a record in the wrong status → 400 `errors.Status`. `GET /users/me/advice-records` and `GET /users/me/advice-records/{adviceRecordId}` (`users.me`): the caller's own given records when the caller is a Customer, without `conduct`, `understanding`, `recordedBy`, the `purposeStatedBy` of a portfolio, the ids of people, `missing` and `rowVersion`; a record in preparation or withdrawn → 404; any other role → 404. A version of a fact find: `GET /users/customers/{customerId}/fact-find/versions/{number}` (`advice.read`) and `GET /users/me/fact-find/versions/{number}` (`users.me`), the item of the fact find for that version without `netWorth` and `rowVersion`; the two reads of a fact find gain `kept` and `versions`. From this spec the routes of the fact find and the risk profile above take `advice.read` for a read and `advice.manage` for a write and the preview, in the place of `customers.manage`, `customers.manage-own` and `due-diligence.manage`; no role gains or loses a route. No problem code.

Disclosure (accepted and landed 2026-12-23, [features/advice-disclosure.md](features/advice-disclosure.md) R1 to R43). The adviser statement of an Adviser: `GET` and `PUT /users/advisers/{id}/adviser-statement` and `GET …/versions/{number}` (`advisers.manage`), with `financialAdviser`, `reliability`, `replaces` and `material`; a stale `replaces` → 409 `stale_row_version`; `GET /users/me/adviser-statement` (`users.me`) for a caller who is an Adviser, 404 for another role. The disclosure lines of a Customer, with the scope of every `/users/customers` route: `GET /users/customers/{customerId}/disclosures` (`advice.read`) returns what the Customer has and has not been given, a state for each section (`NotGiven`, `Given`, `Changed`), for the adviser statement of the Customer's Adviser and for each of the two stages (`Complete`, `Incomplete`), with every line; `POST` (`advice.manage`, 201 `{ id }`) records a line with `givenOn`, `channel`, `inWriting`, `writtenOffered`, `statementVersion`, `sections`, `adviserId`, `adviserVersion` and `note`; `GET …/disclosures/{disclosureId}` returns one line with the texts of its version; `POST …/{disclosureId}/acknowledgement` and `POST …/{disclosureId}/withdraw` (`advice.manage`, 204). A line is never changed. `GET /users/me/disclosures` and `GET /users/me/disclosures/{disclosureId}` (`users.me`) give a Customer the lines in force of their own, with the texts as they were given and no state; 404 for a withdrawn line and for a caller of another role. The item of an advice record gains `disclosure`, `{ natureAndScope }`, of the moment while in preparation and kept at the give; a line of the two lists gains it too, with a filter `disclosure`; `missing` may end with `Disclosure`; and `POST …/advice-records/{adviceRecordId}/give` answers 400 `disclosure_required` in a Tenant whose disclosure setting is on when the first stage was not complete as of `givenOn`. Every refusal but that one and the stale version is ordinary validation; the keys are in the spec's §8.2.

The advice document of an advice record (accepted and landed 2026-12-23, [features/advice-document.md](features/advice-document.md) R9, R31, R32). `POST /users/customers/{customerId}/advice-records/{adviceRecordId}/document` (`advice.manage`, no body, 202 `{ id }`) has the document made for a given record that has none; 400 `errors.Status` for a record in preparation or withdrawn, for a record whose document exists or is being made, and in a Tenant the report is not granted to. The item and a line of the lists of an advice record gain `document`, `null` or `{ executionId, status }`; the file is downloaded with `GET /reports/executions/{executionId}/download` (§7.8). The Customer's own item and line gain `document`, `{ madeAt }` or `null`, and `GET /users/me/advice-records/{adviceRecordId}/document` (`users.me`) gives the file, `application/pdf`, for a record that the Customer reads and whose document was made; 404 otherwise, a withdrawn record among them.

Goal projections (accepted and landed 2026-12-23, [features/goal-projections.md](features/goal-projections.md) R11 to R33). `POST /users/customers/{customerId}/goal-projections/preview` (`advice.manage`, 200 item) works out what the money that a person counts towards one goal may be worth on the goal's day, in today's money. The body has `goalId`, `currency`, `accountIds`, `otherAmount`, `contributionPerYear`, `returnProfile` and `spendingYears`; each refusal is a 400 at the key of its field, or `errors.Projection`. It stores nothing. A projection that cannot be worked out is a 200 with `result` `null` and the names of what stops it in `missing`. The document of an advice record takes `projections`, a list of the same seven fields (400 `errors.Projections`), its item and the Customer's own item return them with their result, and `POST …/advice-records/{adviceRecordId}/give` answers 400 `errors.Projections` while one of them cannot be worked out. The lists do not change. The value of an account is read, and never sent.

Review of advice (accepted and landed 2026-12-24, [features/advice-review.md](features/advice-review.md) R5 to R42). Under `/users/customers/{customerId}/advice-review`: `GET` (`advice.read`, 200 item) gives whether the Customer is due for advice review, since when, the time of the last check, the open advice review reasons, each record that is looked at with the days of its last and its next review, and the risk profile with the day it is to be asked again; `GET …/reasons` (`advice.read`, 200 envelope, filter `status`) every reason; `POST …/reasons` (`advice.manage`, 201 `{ id }`) a reason by hand, with `note`; `POST …/check` (`advice.manage`, 204) the check of that Customer in the request; `POST …/decisions` (`advice.manage`, 201 `{ id }`) a no-new-advice decision, with `reasons`, 0 to 50 ids of open reasons of the Customer, but no `AdviceNotInForce` that still holds, and `note`; `GET …/decisions` (`advice.read`, 200 envelope) the decisions. `GET /advice-review-reasons` (`advice.read`, 200 envelope, filters `status`, `kind`, `customerId`) lists the reasons of the Customers in the caller's scope, the oldest first. A reason has a `kind`, one of ten, an `adviceRecord` and an `account` that say what it is about, a `detail` by its kind, and `closed` with `how`: `NewAdvice`, `AdviceLinked`, `Ended` or `Decision`. A 400 is at `errors.Note`, `errors.Reasons`, `errors.Status` or `errors.Kind`; a decision whose fact find was written in the meantime answers 409 `stale_row_version`. The scope is that of every `/users/customers` route; a ComplianceOfficer reads and writes nothing; a Customer and a SystemAdmin → 403. The give and the withdrawal of an advice record, `POST /accounts/{id}/portfolio/advice`, and the three writes that remove an assignment close reasons and answer as before. No permission and no problem code.

Tax year ([features/tax-year-events.md](features/tax-year-events.md) R1, R4, R30–R32): `GET /users/customers/{customerId}/tax-years/{taxYear}` (`accounts.read`, the scope of `GET /users/customers/{id}/net-worth`: TenantAdmin the Tenant, Adviser an assigned Customer, a Customer themselves, SystemAdmin any Tenant; any other id → 404). For one Customer and one tax year that has ended and whose 31 March is final, per Instrument: the opening and closing quantity and NZD value and the ordered tax events. The item also carries the tax cost of each tax holding and each event and the `threshold` test of the year ([features/tax-cost-threshold.md](features/tax-cost-threshold.md) R24): the opening, highest and closing totals of the attributing tax holdings' cost in NZD, the outcome `Above`, `NotAbove` or `Unknown` and the reasons it is incomplete. It also carries `fifIncome` on the item and on each tax holding ([features/fif-income.md](features/fif-income.md) R26): the FIF income under the fair dividend rate method, with the quick sale adjustment worked out from the matched sales and purchases of the year, and under the comparative value method, per tax holding and in total, and which total is lower; no method is chosen. No query parameter, no paging, no `Idempotency-Key`. `taxYear` not an integer, before 2009, or not readable yet → 400 `errors.TaxYear`. An incomplete result is 200 with `complete` `false`; an incomplete threshold test is 200 with `threshold.complete` `false`; an incomplete FIF income is 200 with `fifIncome.complete` `false`, and its totals `null` when a tax holding that belongs in them is missing. The item also carries `interest`, the interest items of the tax year, and `income`, the income summary ([features/income-summary.md](features/income-summary.md) R1, R13); an incomplete income summary is 200 with `income.complete` `false` and the sums it cannot work out `null`. The item also carries `closed` and `closedThrough` after `ledgerReadAt` ([features/closed-tax-year.md](features/closed-tax-year.md) R4): `closedThrough` is the close date of the Tenant, or `null`, read at the same instant as the ledger, and `closed` is `true` when it is 31 March of the tax year or later. Nothing is stored; a reopening changes the next read. The values and the rates of a closed day are read with the price and rate rows stored before the day was closed ([features/closed-day-market-data.md](features/closed-day-market-data.md) R12).

Performance ([features/customer-performance.md](features/customer-performance.md) R1, R19–R21): `GET /users/customers/{id}/performance?from=&to=` (`accounts.read`, the scope of `GET /users/customers/{id}/net-worth`; any other id → 404). It gives the time-weighted and the money-weighted return of all Custodial accounts of one Customer together for a period of days, each net and gross of the advisory fee, in the Tenant's reporting currency as it is at the read, which `currency` names. The value of a day is the FX fold of the stored valuations of the day; each flow is folded at the rate of its own day; a transfer or an FX conversion between two of the Customer's Custodial accounts is listed with the effect `Internal` and is no flow. The item has the fields of the account's performance (§7.6), `accounts` with the return of each account in its own currency, `flows` with `accountId`, `currency`, `amount` and `value`, and `days` with the fold lines of each day. It also has `months`, the time-weighted return of each calendar month of the period, and `contributed` on each day ([features/performance-report.md](features/performance-report.md) R1–R4). Both dates are optional; `to` is at most the Customer's `valuedThrough` (else 400 `errors.To`), and a period covers at most 3,660 days. A Customer with no Custodial account and one not valued yet answer 200 with a `status` and no figure. Nothing is stored. The amounts of the period, and those of each entry of `accounts`, also have `fees`, the total of the advisory fees and the trade fees ([features/customer-statement.md](features/customer-statement.md) R28, landed 2026-12-08).

Automatic reports (accepted 2026-12-08, landed 2026-12-09, [features/report-batches.md](features/report-batches.md) R31–R33): `GET /users/customers/{id}/automatic-reports` (`reports.customer.read`, the scope of a Customer-scoped report: TenantAdmin the Tenant, Adviser an assigned Customer, a Customer themselves; any other id → 404) returns, per report that takes a batch, `reportId`, `reportName`, `enabled` and `chosen`. `PUT /users/customers/{id}/automatic-reports/{reportId}` with `{ enabled }` (`reports.tenant.create`, a TenantAdmin; 204; no boolean → 400 `errors.enabled`; an unknown report or one that takes no batch → 404). With no choice a report is off, and no report batch makes it for that Customer.

### 7.5 Instruments

Field rules: [features/instruments.md](features/instruments.md).

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET | `/instruments` | `instruments.read` | 200 envelope |
| GET | `/instruments/{id}` | `instruments.read` | 200 item |
| GET | `/instruments/{id}/prices` | `instruments.read` | 200 envelope of `{ date, price, currency, source, fetchedAt }`, newest first |
| POST | `/instruments` | `instruments.create` | 201 `{ id }` |
| PUT | `/instruments/{id}` | `instruments.manage` | 204 |
| POST | `/instruments/{id}/disable` | `instruments.manage` | 204 |
| POST | `/instruments/{id}/enable` | `instruments.manage` | 204 |
| PUT | `/instruments/{id}/tax-attributes` | `instruments.manage` | 204 |
| PUT | `/instruments/{id}/asset-categories` | `instruments.manage` | 204 (accepted and landed 2026-12-23) |

- TenantAdmin / Adviser: current tenant. Body / list query must omit `tenantId`.
- SystemAdmin: list and create require tenant PublicId. Get / PUT / disable / enable may cross tenants.
- Customer → 403.
- Item includes `id`, `tenantId`, `symbol`, `name`, `quoteCurrency`, `isActive`, `marketDataConnection`, `issuerCountry`, `fifTreatments`, `rowVersion`. No price. `marketDataConnection` is the name of the market data connection whose symbol suffix the symbol ends with, or `null`; it is worked out from the symbol and the configuration, and there is no filter on it ([features/simulated-instruments.md](features/simulated-instruments.md) R6).
- Create on a disabled tenant → §4.1 `target=tenant`.
- Tax attributes ([features/instrument-tax-attributes.md](features/instrument-tax-attributes.md) R16–R21): `PUT /instruments/{id}/tax-attributes` takes `{ issuerCountry, fifTreatments: [{ taxYear, treatment, note }], rowVersion }` and replaces the country and every row; both fields are required (`issuerCountry` may be `null`, `fifTreatments` may be empty) and any other field → 400. The instrument's `rowVersion` guards it: stale → 409 `stale_row_version`. The item carries `issuerCountry` (code or `null`) and `fifTreatments` sorted by `taxYear`. `POST /instruments` takes no tax attribute and `PUT /instruments/{id}` refuses one.
- Asset categories ([features/portfolio-purpose.md](features/portfolio-purpose.md) R4–R10; accepted and landed 2026-12-23): `PUT /instruments/{id}/asset-categories` takes `{ assetCategories: [{ category, percent }], assetCategoryNote, rowVersion }` and replaces every row and the note; both fields are required (`assetCategories` may be empty, `assetCategoryNote` may be `null`) and any other field → 400. `category` is one of nine fixed names, each at most once; `percent` is a whole number from 1 to 100, and with at least one row the percentages add up to 100, else 400 `errors.AssetCategories`. A row `Other` needs the note, and a note needs a row, else 400 `errors.AssetCategoryNote`. The instrument's `rowVersion` guards it: stale → 409 `stale_row_version`. The item carries `assetCategories` in the order of the nine categories and `assetCategoryNote`. `POST /instruments` takes no asset category and `PUT /instruments/{id}` refuses one. Nothing checks a category against the issuer country.
- Prices ([features/market-data-history.md](features/market-data-history.md) R19, R21–R23): optional `from` and `to` (`yyyy-MM-dd`, inclusive) and paging. The instrument is found as `GET /instruments/{id}` finds it (other Tenant or missing → 404; SystemAdmin any Tenant). An inactive instrument is readable. `?to={date}&pageSize=1` answers the row a price read as of that date chooses for a day that is not closed for the Tenant; the list shows every stored row, a late row of a closed day too ([features/closed-day-market-data.md](features/closed-day-market-data.md) R16).
- The unit of a managed fund ([features/fund-units.md](features/fund-units.md) R3 to R7; accepted 2026-12-25, landed 2026-12-26): the item carries `managedFundId` and `managedFundName`, `null` on every Instrument that is not the unit of a fund; `marketDataConnection` is `null` on a unit. A unit Instrument is created by `POST /managed-funds/{id}/unit` (§7.18). `POST /instruments` with `managedFundId` → 400 `errors.ManagedFundId`; `PUT`, disable and enable of a unit Instrument → 400 under the empty `errors` key, `The unit of a managed fund is changed on its fund.` Its prices are the published unit prices of its fund, with `source` `UnitPrice`; no price job fetches one. An order, a preview, every create route of a hand entry, an adjustment request, an in-kind transfer and a corporate action refuse a unit Instrument with 400 at `InstrumentId` (`errors.Security` on an adjustment request); a holding of a migration batch is the issue `InstrumentIsFundUnit`; a target line of a portfolio → 400 at the line.

### 7.6 Accounts

Field rules: [features/accounts.md](features/accounts.md).

The owner of an Account (accepted and landed 2026-12-25, [features/managed-funds.md](features/managed-funds.md) R10 to R15, R31): an Account belongs to one Customer or to one managed fund of its Tenant, set at open and never changed. `POST /accounts` opens an Account of a Customer; a body with `managedFundId` → 400 `errors.ManagedFundId`. A **fund account** is opened by `POST /managed-funds/{id}/accounts` (`managed-funds.manage`, 201 `{ id }` with `Location` on `/accounts/{id}`): `Custodial`, `Brokerage`, one per fund and currency, and it needs an active fund bank account of the fund in the currency (else 400 `errors.Currency`). A fund account is in scope for a caller who holds `managed-funds.read` and whose Tenant is the fund's, and for a SystemAdmin; a write on it also needs `managed-funds.manage`. For every other caller it answers 404, never 403, on every route that takes an Account id, and it is in no list. `GET /accounts` returns no fund account unless `managedFundId` is sent (a fund `PublicId`): it then returns the accounts of that fund only, sorted by currency; a fund the caller cannot see, or a caller without `managed-funds.read`, gets an empty list; `managedFundId` with `customerId` → 400 `errors.ManagedFundId`. The item carries `managedFundId` and `managedFundName`, `null` on an Account of a Customer; on a fund account `customerId` and `customerName` are `null`. The reads under `/accounts/{id}` answer for a fund account as for any Custodial account, the deposit instructions with the details of the fund bank account; `…/interest-accruals`, `…/advisory-fee-accruals` and `…/advisory-fee-charges` are empty lists and `…/advisory-fee-schedule` has `current` `null`. `PUT /accounts/{id}` renames it, `POST /accounts/{id}/close` closes an empty one (no cash, no holding, no live order, no `Pending` entitlement), and `POST /accounts/{id}/reopen` needs an Open fund. The checks on the Customer below do not apply to it. A fund account refuses a withdrawal, an account closure, a portfolio and a rebalance (400 `account_not_eligible`), an in-kind transfer, a transfer of cash (400 `errors.ToAccountId`) and `PUT …/dividend-reinvestment`; a conversion stays between two accounts of one owner (R26).

Opening and reopening a Custodial account (accepted 2026-12-14, landed 2026-12-14, [features/due-diligence-decision.md](features/due-diligence-decision.md) R26, R27, R33): `POST /accounts` with `custodyMode: "Custodial"` and `POST /accounts/{id}/reopen` of a Custodial account need a Customer who is not restricted (400 `customer_restricted`) and whose due diligence record is approved (400 `due_diligence_not_approved`), checked in that order after the other checks of the route. An External account needs neither. Before both, and for an account of either custody mode, a Customer whose business relationship has ended opens and reopens no account: 400 `business_relationship_ended`, until a TenantAdmin withdraws the end ([features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md) R7; accepted 2026-12-16, landed 2026-12-17).

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET | `/accounts` | `accounts.read` | 200 envelope |
| GET | `/accounts/{id}` | `accounts.read` | 200 item |
| POST | `/accounts` | `accounts.create` | 201 `{ id }` |
| PUT | `/accounts/{id}` | `accounts.manage` | 204 |
| POST | `/accounts/{id}/close` | `accounts.manage` | 204 |
| POST | `/accounts/{id}/reopen` | `accounts.manage` | 204 |
| GET | `/accounts/{id}/cash-balance` | `accounts.read` | 200 `{ accountId, currency, cashBalance, reservedCash, availableCash, unsettledCash, withdrawableCash }` |
| GET | `/accounts/{id}/deposit-instructions` | `accounts.read` | 200 `{ accountId, currency, reference, bankName, accountName, accountNumber }` |
| GET | `/accounts/{accountId}/interest-accruals` | `accounts.read` | 200 envelope, newest first (filters `from`, `to`, `transactionId`, `posted`) |
| GET | `/accounts/{id}/valuation?date=` | `accounts.read` | 200 item |
| GET | `/accounts/{id}/valuations` | `accounts.read` | 200 envelope, newest day first (filters `from`, `to`, `complete`) |
| GET | `/accounts/{id}/valuations/{date}` | `accounts.read` | 200 item (the stored valuation of the day) |
| GET | `/accounts/{id}/performance` | `accounts.read` | 200 item (optional `from`, `to`) |
| GET | `/accounts/{accountId}/advisory-fee-accruals` | `accounts.read` | 200 envelope, newest day first (filters `from`, `to`, `complete`) |
| GET | `/accounts/{accountId}/advisory-fee-schedule` | `accounts.read` | 200 `{ currency, current, upcoming }` |
| GET | `/accounts/{accountId}/advisory-fee-charges` | `accounts.read` | 200 envelope, latest `periodTo` first (filters `unpaid`, `from`, `to`) |
| GET | `/accounts/{accountId}/advisory-fee-charges/{id}` | `accounts.read` | 200 item with `collections` and `waiver` |
| POST | `/accounts/{accountId}/advisory-fee-charges/{id}/waive` | `advisory-fee-charges.waive` | 204 (`{ note, rowVersion }`; stale → 409 `stale_row_version`) |
| PUT | `/accounts/{accountId}/dividend-reinvestment` | `accounts.manage` | 204 |
| POST | `/accounts/{accountId}/closures` | `account-closures.request` | 201 `{ id }` (`Idempotency-Key`) |
| GET | `/accounts/{accountId}/closures`, `…/{id}` | `account-closures.read` | 200 |

Who:

- TenantAdmin / Adviser: current tenant. Body / list query must omit `tenantId`. Adviser: assigned Customers only.
- SystemAdmin: list and create require tenant PublicId. Get / PUT / close / reopen may cross tenants. SystemAdmin has neither closure permission.
- A Customer reads their own accounts (`accounts.read`, §3.1) and writes nothing.

Item: `id`, `tenantId`, `customerId`, `customerName` (the Customer's name at the read; [features/accounts-list-filters.md](features/accounts-list-filters.md) R2), `managedFundId`, `managedFundName` (both `null` on an Account of a Customer; [features/managed-funds.md](features/managed-funds.md) R15, accepted and landed 2026-12-25), `name`, `type`, `custodyMode` (`External` / `Custodial`), `currency`, `status`, `isActive`, `rowVersion`, and the computed fields below. A POST or PUT body that carries `depositReference` → 400.

| Field | Is | External account | Field rules |
| --- | --- | --- | --- |
| `cashBalance` | The cash `SUM` | — | [features/posting.md](features/posting.md) |
| `depositReference` | Server-generated on open | `null` | [features/client-money-accounts.md](features/client-money-accounts.md) |
| `reservedCash` | Open withdrawals plus live buy orders | `0` | [features/withdrawals.md](features/withdrawals.md), [features/orders.md](features/orders.md) R39 |
| `availableCash` | Cash balance minus reserved cash | The cash balance | [features/withdrawals.md](features/withdrawals.md) |
| `unsettledCash` | The net cash of posted sell fills that are not settled | `0` | [features/orders.md](features/orders.md) R44 |
| `withdrawableCash` | Available cash minus unsettled cash, never below 0 | The cash balance | [features/orders.md](features/orders.md) R44 |
| `closure` | The latest account closure, or `null` | `null` | [features/account-closure.md](features/account-closure.md) |
| `accruedInterest`, `interestAccruedThrough` | Unposted daily accruals (8 decimals); a date or `null` | `0`, `null` | [features/interest-run.md](features/interest-run.md) R33, R35, R36 |
| `reinvestDividends`, `pendingDividends` | The account's election; dividends not paid yet | — | [features/dividends.md](features/dividends.md) §8 |

Rules:

- **Create.** `custodyMode` is required; a missing or unknown value is a field 400 with no problem code. `Custodial` needs `type` `Brokerage` (else 400 `errors.Type`), a Tenant that allows the mode (else 400 `errors.CustodyMode`) and an active client money account of the Tenant in the currency (else 400 `errors.Currency`). Create on a disabled tenant → §4.1 `target=tenant`. Create or reopen on a Disabled Customer → §4.1 `target=user`. Field rules: [features/account-custody-mode.md](features/account-custody-mode.md), [features/custody-modes.md](features/custody-modes.md), [features/tenant-custody-modes.md](features/tenant-custody-modes.md).
- **Update.** A PUT body that includes `custodyMode` → 400.
- **List.** Optional filters `custodyMode` and `depositReference` (exact after trim and upper-casing; an invalid value returns an empty list). Optional `status`, `Open` or `Closed` (any other value → 400 `errors.Status`), applied with `enabledOnly` when both are sent. `search` matches the account's name, the Customer's name or the account's id, inside the caller's scope. Sorted by the account's name, the Customer's name, the type and the order of opening ([features/accounts-list-filters.md](features/accounts-list-filters.md) R5–R7).
- **Close.** On an External account close is rejected while cash `SUM ≠ 0` or a holding remains. `POST /accounts/{id}/close` on an Open Custodial account → 400 for every caller: it closes through `POST /accounts/{accountId}/closures`. The request posts the interest accrued through yesterday before the payout is worked out, and is refused while the account has a live order, a fill that is not settled or a pending dividend. After the interest it takes the advisory fee: it accrues through `valuedThrough`, bills every accrual row not billed yet and collects every unpaid charge, the payout is the cash that is left, and the request takes the optional `waiveAdvisoryFee` (`true` only from a caller with `advisory-fee-charges.waive`, else 403); when the cash does not cover the fee → 400 `errors.AccountId` unless it is `true`. The closure item has `advisoryFeeCollected` and `advisoryFeeWaived` ([features/advisory-fee-at-closure.md](features/advisory-fee-at-closure.md) R1–R8, R14). While a closure is `InProgress` the Account is closing and every hand write on it → 400. No problem code.
- **Deposit instructions.** 404 for an External or Closed account, or when the currency has no active client money account.
- **Holdings.** The item of `GET /accounts/{id}/holdings` carries `reservedQuantity`, `availableQuantity`, `unsettledQuantity` and `transferableQuantity` ([features/orders.md](features/orders.md) R40, R41; [features/in-kind-transfers.md](features/in-kind-transfers.md) R43–R45).
- **Valuation.** `GET /accounts/{id}/valuation?date=yyyy-MM-dd` values the Account for one UTC day: `{ accountId, date, currency, cash, holdings, holdingsValue, total, complete, unvaluedCount }`. `date` is required and not after today (else 400 `errors.Date`). A holding that cannot be valued has a status and no value, and the valuation is incomplete; it is never an error. Each holding carries `costStatus` (`Known`, `WalkFault`), `cost`, `costCurrency`, `averageCost` and `unrealisedGain`, in the quote currency: the holding walk cut at the end of the day ([features/cost-on-a-past-day.md](features/cost-on-a-past-day.md)). A cost that is not known is not an error and does not make the valuation incomplete. A read only, no `Idempotency-Key`. For a closed day of the Account's Tenant each line takes the price row and the rate row stored before the day was closed ([features/closed-day-market-data.md](features/closed-day-market-data.md) R5). Field rules: [features/account-valuation.md](features/account-valuation.md).
- **Stored valuations.** `GET /accounts/{id}/valuations` and `GET /accounts/{id}/valuations/{date}` read what the valuation run stored: every final day of a Custodial account, and the closed days of an External account (§7.18; [features/closed-day-valuations.md](features/closed-day-valuations.md)). The account item carries `valuedThrough`, the last day stored, on either custody mode (`null` before the first).
- **Performance.** `GET /accounts/{id}/performance?from=&to=` gives the time-weighted and the money-weighted return of a Custodial account for a period of days, each net and gross of the advisory fee, with the opening and the closing value, the amounts, every external flow and the factor and the index of each day. Both dates are optional; `to` is at most `valuedThrough` (else 400 `errors.To`), and a period covers at most 3,660 days. An External account and an account not valued yet answer 200 with a `status` and no figure; a period that starts or ends on an incomplete day has no figure either. The item also has `months`, the time-weighted return of each calendar month of the period up to its last day that has an index, and each day has `contributed`, the value at the start plus the money in less the money out up to the day ([features/performance-report.md](features/performance-report.md) R1–R4). Nothing is stored ([features/account-performance.md](features/account-performance.md)). The amounts of the period also have `fees`, the total of the advisory fees and the trade fees ([features/customer-statement.md](features/customer-statement.md) R28, landed 2026-12-08).
- **Advisory fee.** The account item has `accruedAdvisoryFee` and `advisoryFeeAccruedThrough`; `GET /accounts/{accountId}/advisory-fee-accruals` and `GET /accounts/{accountId}/advisory-fee-schedule` read the accruals and the rates of the account, the Customer included ([features/advisory-fee-accrual.md](features/advisory-fee-accrual.md) R25–R27, R30). Since [features/advisory-fee-collection.md](features/advisory-fee-collection.md) (accepted 2026-12-02) the account item and the cash balance also have `unpaidAdvisoryFee`, `availableCash` is less it and may be below 0, `accruedAdvisoryFee` counts only the rows not billed yet, and `GET /accounts` takes the filter `hasUnpaidAdvisoryFee` (R26). The charges of an account are read and waived under the Account (R27, R22). A Transaction may have type `Fee` with an `advisoryFee` object, and a fee of kind `Advisory` with `chargeId` (R29). The accrual row item has `billable` ([features/advisory-fee-at-closure.md](features/advisory-fee-at-closure.md) R16).
- **Portfolio.** `POST /accounts/{id}/portfolio` and `POST /accounts/{id}/rebalance` require a Custodial account, else 400 `account_not_eligible`. Both answer 200 `{ status, rebalanceId }` with `status` `Proposed` or `NoChange`; a failed plan is 400 with its problem code. `GET /accounts/{id}/portfolio` carries `rebalance` (`{ id, status, failure, proposedAt, endedAt }`) ([features/rebalances.md](features/rebalances.md) R10, R25).
- **Portfolio purpose** ([features/portfolio-purpose.md](features/portfolio-purpose.md) R12–R27; accepted and landed 2026-12-23). `PUT /portfolios/{id}/purpose` (`portfolios.manage`) takes `{ description, objective, suitedProfiles, rowVersion }` and replaces the three; all three are required (`description` and `objective` may be `null`, `suitedProfiles` may be empty) and any other field → 400. Each suited profile is the name of a risk profile of the firm's current risk questionnaire, each once, else 400 `errors.SuitedProfiles`. It answers 204 and never 202: no rebalance is proposed. A stale `rowVersion` → 409 `stale_row_version`; an Adviser on a Shared portfolio → 409 `portfolio_shared`. `POST /portfolios` takes the three, each optional, and `PUT /portfolios/{id}` refuses them with 400 at the field. The portfolio item carries `description`, `objective`, `suitedProfiles` (`{ name, onList }`), `purposeStatedAt`, `purposeStatedBy` (`{ id, name }` or `null`, with `id` `null` for a SystemAdmin; accepted and landed 2026-12-25) and `assetMix` (`{ categories: [{ category, share }], notCategorised, growthShare }`), and each line `assetCategories`. `GET /accounts/{id}/portfolio` does not change. No problem code is added.
- **Advice link of an assignment** ([features/advice-assignments.md](features/advice-assignments.md) R1 to R20; accepted and landed 2026-12-23). `POST /accounts/{id}/portfolio` takes `recommendationId` and `adviceNote`, both optional; naming either takes `advice.manage` (else 403), and the recommendation must be of an advice record in force of the account's Customer, for this account or for a new one (else 400 `errors.RecommendationId`). In a Tenant with `advice.assignmentNeedsAdvice` the assign needs such a recommendation for the portfolio, given within `advice.adviceMonths` and accepted, else 400 `advice_required`; a refusal writes nothing. `POST /accounts/{id}/portfolio/advice` (`advice.manage`, 204) adds a line, a recommendation, a note or both, to the Active assignment, and trades nothing; an account that follows no portfolio → 400 `errors.Assignment`. `GET /accounts/{id}/portfolio` gains `assignmentId`, `assignedAt` and, for a holder of `advice.read`, `advice`: `status` (`Follows`, `Differs`, `NotInForce`, `NoAdvice`), `recommendation`, `adviceRecord` (`id`, `title`, `givenOn`, `status`, `replaced`, `decision`), `note`, `linkedBy`, `linkedAt`. `GET /accounts/{id}/portfolio/assignments` (`portfolios.read` or `advice.read`) lists every assignment the account had: `id`, `portfolio`, `status`, `assignedAt`, `assignedBy`, `removed` (`at`, `by`, `kind`: `Unassigned`, `Replaced`, `PortfolioDisabled`), `advice` and `adviceLines`. A Customer → 403 on the two new routes, and on `GET /accounts/{id}/portfolio` of an own account reads a short `advice`, `{ portfolio: { name }, adviceRecord: { id, title, givenOn } }`, only while the link reads `Follows` and its record is given, else `null`; a caller who is neither a Customer nor a holder of `advice.read` reads none.

### 7.7 Transactions

Field rules: [features/posting.md](features/posting.md) for the aggregate, the cash types and the item; the spec of each other type is named in posting §5. The transaction item has `cash` and `security` arrays; every leg carries its own `accountId` and `customerId`, and only legs on accounts the caller can see are returned ([features/leg-accounts.md](features/leg-accounts.md) §8.1). There is no top-level `accountId` / `customerId` and no flat `amount` on the item. Each type a person enters has its own create route, with a body of only the fields of that type and no `type` ([features/transaction-create-routes.md](features/transaction-create-routes.md) R2, R3, §8.1): that spec owns the routes, the bodies and the order of the checks; the spec of each type owns its field rules. A cash type sends `amount`, above 0 on `transfer-out` and `close-out` (the server books the negative leg). A type with one Instrument sends `instrumentId`, `quantity` and, where it takes them, `price` and `cost` at the top level; only `opening-holdings` has a `security` list. `split`, `bonus` and `scrip` send the new total quantity.

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET | `/transactions` | `transactions.read` | 200 envelope |
| GET | `/transactions/{id}` | `transactions.read` | 200 item |
| POST | `/transactions/transfer-in`, `/transactions/transfer-out`, `/transactions/interest` | `transactions.create` | 201 `{ id }` with `Location` |
| POST | `/transactions/buy`, `/transactions/sell`, `/transactions/stock-in`, `/transactions/stock-out` | `transactions.create` | 201 `{ id }` with `Location` |
| POST | `/transactions/split`, `/transactions/bonus`, `/transactions/scrip` | `transactions.create` | 201 `{ id }` with `Location` |
| POST | `/transactions/opening`, `/transactions/opening-holdings`, `/transactions/close-out` | `transactions.create` | 201 `{ id }` with `Location` |
| POST | `/transactions/transfer` | `transactions.create` | 201 `{ id }` |
| POST | `/transactions/fx` | `transactions.create` | 201 `{ id }` |
| POST | `/transactions/fx/quote` | `transactions.create` | 200 quote |
| POST | `/transactions/dividend` | `transactions.create` | 201 `{ id }` |
| POST | `/transactions/{id}/reverse` | `transactions.create` | 201 `{ id }` |

`POST /transactions/adjustment` was removed on 2026-11-25: an `Adjustment` is posted only by the approval of an adjustment request (§7.15). `POST /transactions` is removed once every type has moved to its own route: a `POST` there → 405 ([features/transaction-create-routes.md](features/transaction-create-routes.md) R24).

- Create and reverse require `Idempotency-Key` ([ADR 0015](adr/0015-idempotency-keys.md)).
- TenantAdmin / Adviser omit `tenantId`. SystemAdmin list/create require tenant PublicId.
- A Customer reads the transactions of their own accounts (`transactions.read`, §3.1) and writes nothing.
- Optional list filters: `accountId`, `customerId`, `type`.
- The item has `security[].restated` (`{ postedCost, restatedAt }` on a leg a ledger replay restated, else `null`) and `ledgerReplay` (`{ restatedLegs }` on a Transaction that caused one, else `null`) ([features/backdated-entries.md](features/backdated-entries.md) R31). Create and reverse still answer `201 { id }`. The `bookedAt` of a deposit, a payout, a fill and an in-kind transfer on a Custodial account can be the last instant of the outside date in its detail ([features/outside-date-booking.md](features/outside-date-booking.md) R40); `security[].restated` and `ledgerReplay` can then be set on it too.

**By custody mode.** The custody mode of the Account decides what a person may enter and what a body may carry. All refusals here are field 400s with no problem code.

| | External account | Custodial account |
| --- | --- | --- |
| The 13 create routes of [features/transaction-create-routes.md](features/transaction-create-routes.md) | Every type; `interest` may carry `taxes` ([features/external-income.md](features/external-income.md)) | Every route refuses (400 `errors.AccountId`, transaction-create-routes R5): the platform writes these types from its flows. The matrix and the messages are [features/custody-modes.md](features/custody-modes.md) §4.2 |
| `POST /transactions/dividend` | A dividend an outside party paid: the gross, each tax withheld and the imputation credit as the caller states them, and `fxRate` when the quote currency differs from the Account currency; no tax profile, rate or holding is read ([features/external-income.md](features/external-income.md)) | Refused (400 `errors.AccountId`): dividends are paid by the platform from the corporate action |
| `bookedAt` | Required | Set by the server; a body that sends it to `/transactions/transfer`, `/transactions/fx` or `/transactions/fx/quote` → 400 `errors.BookedAt`. The create routes of transaction-create-routes refuse the Account first, whatever the body holds |
| Transfer, conversion, quote | Only with another External account, else 400 `errors.ToAccountId` | Only with another Custodial account; a transfer only between accounts of one Customer (400 `errors.ToAccountId`) |
| `Buy` / `Sell` numbers | Require `price` (the executed price, 400 `errors.Price`), accept an optional `fee`, and require `fxRate` when the instrument's quote currency differs from the Account currency; no price, rate or schedule is read ([features/external-caller-numbers.md](features/external-caller-numbers.md)) | Not entered by hand: the caller places an order (§7.12) |
| `POST /transactions/fx` | Requires both `sellAmount` and `buyAmount` and refuses `expectedRate`; the rate is derived. The quote → 400 `errors.FromAccountId` | One amount, the reference rate and `expectedRate`; the quote applies |
| Cash that may leave | Cash `SUM ≥ 0` | Every write a person starts that lowers cash is refused when it would leave available cash below 0, and available cash is less the unpaid advisory fee on a Custodial account; a write that does not lower cash is never refused for it ([features/advisory-fee-collection.md](features/advisory-fee-collection.md) R16–R18); a transfer, a conversion and the quote also refuse cash from sales that have not settled ([features/withdrawals.md](features/withdrawals.md), [features/orders.md](features/orders.md) R45) |
| `POST /transactions/{id}/reverse` | Every source. A reverse that takes cash is also checked along the cash walk, after the place of the original ([features/reverse-in-any-order.md](features/reverse-in-any-order.md) R13–R15) | Only source `Manual`; another source → 400 ([features/transaction-source.md](features/transaction-source.md)). The cash is checked as the balance of now |
| Entry check | Every hand entry on the create routes under `/transactions` is placed in the order of `bookedAt`, then the id, and checked at its own place; one with a security leg ends with a ledger replay of its holding ([features/backdated-entries.md](features/backdated-entries.md) R2–R24) | None for a hand entry: the server books at its own time. A deposit, a payout, a fill and an in-kind transfer whose record is late are booked at the last instant of its outside date when that day is open for the Account and the entry fits there; a fill or a transfer booked there ends with a ledger replay ([features/outside-date-booking.md](features/outside-date-booking.md) R11, R22) |
| Closed period | A `bookedAt` in the closed period of the Tenant → 400 `errors.BookedAt` on the create routes under `/transactions` and on the quote ([features/period-close.md](features/period-close.md) R14) | None: the server's time is always in the open period (period-close R16) |

On both custody modes: a Transaction can be reversed whatever was posted after it, when the reverse check of each of its holdings holds, and a reverse of a Transaction with a security leg is followed by a ledger replay of each of its holdings ([features/reverse-in-any-order.md](features/reverse-in-any-order.md) R4, R8–R12, R18). Reverse of an `Adjustment` → 400 for every caller ([features/adjustment-review.md](features/adjustment-review.md) R15), a reverse of a Transaction booked in the closed period of the Tenant → 400 under the empty `errors` key for every caller ([features/period-close.md](features/period-close.md) R20), and every create, quote and reverse with a leg on a closing account → 400 under the empty `errors` key ([features/account-closure.md](features/account-closure.md)).

**Item fields by source.** The item carries `source: { kind, id }`; no body or query field sets it. Every cash leg carries `role` (`Principal`, `Fee`, `Tax`, `Reinvestment`), `fee` (the fee detail on a `Fee` leg, `null` otherwise; `fee.scheduleId` is `null` for an entered fee) and `tax` (`{ kind, ratePercent, basisAmount, amount, currency }` on a `Tax` leg, `null` otherwise). `fx` is `{ baseCurrency, quoteCurrency, rate, rateAsOfDate }` when the Transaction has an FX detail, else `null` ([features/fx-conversions.md](features/fx-conversions.md) R22). Each field below is `null` on every other Transaction, and is copied to a Reversal:

| Source kind | Marks | `source.id` | Item field |
| --- | --- | --- | --- |
| `Manual` | What a person entered | `null` | — |
| `Seed` | Seed data | `null` | — |
| `Rebalance` | A rebalance trade posted before rebalances went through orders; `reference` is `null` | The rebalance handle | — |
| `BankFeed` | A deposit (`TransferIn`) | The statement line | `bankReceipt: { valueDate, reference, payerName, payerAccount }` |
| `Payment` | A payout (`TransferOut`) | The withdrawal | `payment: { valueDate, reference, payeeName, payeeAccount }` |
| `AccountClosure` | The remainder write-off (`CloseOut`) | The account closure | — |
| `InterestRun` | An interest posting | The interest run | `interest: { periodFrom, periodTo, days, accruedAmount, grossAmount }` |
| `CorporateAction` | An entitlement posting (`Split` or `Bonus`: one security leg of the quantity difference with cost 0) | The corporate action | `corporateAction: { id, kind, ratioNew, ratioHeld, exDate, recordDate, paymentDate, quantityBefore, quantityAfter }` |
| `CorporateAction` | A `Dividend` | The corporate action | `dividend` ([features/dividends.md](features/dividends.md) §8) |
| `Manual` | A hand-entered `Dividend` on an External account | `null` | `dividend` with `corporateActionId` `null` ([features/external-income.md](features/external-income.md) R26) |
| `OrderFill` | The `Buy` or `Sell` of a fill | The order | `execution: { orderId, fillId, price, tradeDate, settlementDate, brokerReference, settledAt, brokenAt, documents }`. `documents` is `{ confirmation, cancellation }`, each `{ executionId, status }` or `null` ([features/trade-confirmation.md](features/trade-confirmation.md) R25; accepted 2026-12-09, landed 2026-12-09) |
| `Migration` | An `Opening` or `OpeningHoldings` of a migration batch | The migration batch | `migration: { asOfDate, previousProvider }` |
| `InKindTransfer` | The `StockIn` or `StockOut` of an in-kind transfer | The in-kind transfer | `inKindTransfer: { transferId, direction, counterpartyName, counterpartyAccount, changesBeneficialOwner, acquiredOn, settlementDate, custodianReference }` |
| `AdjustmentRequest` | An `Adjustment` | The adjustment request | `adjustment: { reason }` |

**Type-specific create routes.** Every type a person enters has exactly one create route, `POST /transactions/{action}`, and no create route is shared. Every new type gets its own route, whatever its body shape (decided 2026-11-10). The 13 types that `POST /transactions` took each have a route named by the kebab-case of the type, with a body of only the fields of that type ([features/transaction-create-routes.md](features/transaction-create-routes.md) R2, R3); a body member the route does not have → 400 `Bad request` with no `errors`. `POST /transactions` is removed (405). Read (`GET /transactions`, `GET /transactions/{id}`) and reverse (`POST /transactions/{id}/reverse`) stay shared by every type.

The other type-specific routes: `POST /transactions/transfer` for `InternalTransfer` ([features/internal-transfers.md](features/internal-transfers.md)); `POST /transactions/fx` for `FxConversion` and the read-only `POST /transactions/fx/quote` ([features/fx-conversions.md](features/fx-conversions.md)); `POST /transactions/dividend` for a hand-entered `Dividend` on an External account ([features/external-income.md](features/external-income.md)). `Adjustment` has no create route under `/transactions`: it is requested and approved under `/adjustment-requests` ([features/adjustment-review.md](features/adjustment-review.md)). `Fee` has none either: the advisory fee run posts it ([features/advisory-fee-collection.md](features/advisory-fee-collection.md) R14). The quote is a `POST` because it takes the create body and the same validation; it writes nothing, takes no `Idempotency-Key` and holds no rate. Create confirms the quoted rate with `expectedRate`; a different stored rate → 409 with `expectedRate` in `errors`.

---

### 7.8 Reports

Field rules: [features/reports.md](features/reports.md). Accepted.

Grouping by custody mode (accepted, [features/custody-mode-grouping.md](features/custody-mode-grouping.md)) changes the content of the two PDFs only: a Custody column in both, subtotals per custody mode in Adviser Balances, a note on External rows in Customer Transactions. The routes do not change.

Bank reconciliation (accepted, [features/bank-reconciliation.md](features/bank-reconciliation.md) R22–R25) adds a third scope, `Tenant`, with policies `reports.tenant.read` and `reports.tenant.create` for TenantAdmin only, and the report `bank-reconciliation`. "By scope" in the table below includes it; Adviser and Customer get 403 on a Tenant-scoped report. The routes do not change.

The FIF report (accepted, [features/fif-report.md](features/fif-report.md)) adds the report `customer-fif`, scope `Customer`, manual only. Parameters `{ customerId, taxYear }`, both required, `taxYear` a JSON whole number. 400 at `customerId` or `taxYear` when missing; at `parameters` for a `taxYear` that is not a whole number or an unknown field; at `taxYear` below 2009 or for a year that cannot be reported yet ("Tax year {Y} can be reported from 2 April {Y}."); at `customerId` for a Customer whose tax residency is `Overseas`, after the scope check. A schedule that names it → 404. The execution has no `asOf`. The routes do not change.

The Tax Year Income Summary (accepted, [features/income-summary.md](features/income-summary.md)) adds the report `customer-income-summary`, scope `Customer`, manual only. Parameters `{ customerId, taxYear }`, with the checks and the 400 cases of the FIF report, word for word. It is not refused for an `Overseas` Customer. A schedule that names it → 404. The execution has no `asOf`. The routes do not change.

The Performance Report (accepted, [features/performance-report.md](features/performance-report.md)) adds the report `customer-performance`, scope `Customer`, manual only; a period in a report schedule (below) lets it be scheduled. Parameters `{ customerId, from?, to? }`, two optional days with the meaning of `GET /users/customers/{id}/performance`; the snapshot keeps a date only when it was sent. 400 cases: no `customerId` (`errors.customerId`); a value that is not a date or an unknown field (`errors.parameters`); `to` or `from` after the last final day, `from` after `to`, more than 3,660 days (`errors.to`, `errors.from`); and, after the scope check, a Customer with no Custodial account or not valued yet (`errors.customerId`) and a period the read would refuse (`errors.to`, `errors.from`). A period whose return has no figure is not refused: the PDF says why. A schedule that names it → 404, until the schedule period below lands. The execution has no `asOf`. The routes do not change.

A period in a report schedule (landed 2026-12-08, [features/report-schedule-period.md](features/report-schedule-period.md)) adds `parameters.period` to `POST /reports/schedules` and `PUT /reports/schedules/{id}` for three reports: a schedule period, `LastMonth`, `LastQuarter`, `LastHalfYear` or `LastYear`, the latest whole calendar period of UTC days before the day the schedule runs. `customer-transactions` takes `period` or `from` and `to`; `customer-performance` can be scheduled and takes `{ customerId, period }`; `adviser-balances` takes it as the end of the period's last day. A scheduled execution has dates in `parameters` and never `period`. `period` on `POST /reports/request` → 400 `errors.period`; a name that is none of the four → 400 `errors.period`. `to` of the Customer Transactions Report becomes the last day listed. The routes do not change.

The Customer Statement (landed 2026-12-08, [features/customer-statement.md](features/customer-statement.md)) adds the report `customer-statement`, scope `Customer`, manual and scheduled. Parameters of a request `{ customerId, from, to }`, all required, two days in the period; the snapshot is the three. 400 cases: no `customerId`, `from` or `to` (`errors.customerId`, `errors.from`, `errors.to`); a value that is not a date or an unknown field (`errors.parameters`); `period` on a request (`errors.period`); `to` or `from` after the last final day, `from` after `to`, more than 3,660 days (`errors.to`, `errors.from`); and, after the scope check, a Customer with no Custodial account or not valued yet (`errors.customerId`) and a `to` the performance read would refuse (`errors.to`). A schedule takes `{ customerId, period }`, and each run stores two dates. A statement whose last day is incomplete is not refused: the PDF says so. An execution whose figures do not add up, or whose period cannot be read at the job, is `Failed`. The execution has no `asOf`. The routes do not change.

Report batches (accepted 2026-12-08, landed 2026-12-09, [features/report-batches.md](features/report-batches.md)) add five routes for a TenantAdmin (`reports.tenant.create`, `reports.tenant.read`; any other role → 403; another Tenant's batch → 404). `POST /reports/batches` takes `{ reportId, parameters: { from, to } }`, both days required, and makes one execution of a Customer-scoped report for each Customer the report is turned on for who had a Custodial account in the period; `customer-statement` and `customer-performance` take one, any other report → 404. 400 cases: no `from` or `to`; the clock checks of the report's own request; `customerId` (`A batch names no customer.`); `period`; an unknown field; a last day the Tenant is not valued through (`errors.to`). `GET /reports/batches`, `/{id}` and `/{id}/items` give the status (`Queued`, `Running`, `Completed`, `CompletedWithFailures`, `Failed`), five counts, and per Customer the execution, its status, a failure kind and the message of a refusal. `POST /reports/batches/{id}/retry` makes a new execution for each failed one; refusals are 400 `errors.Status`. A schedule takes an optional `everyCustomer` beside `parameters`: `true` needs `reports.tenant.create`, takes `{ period }` and no `customerId`, and cannot be changed afterwards; `GET /reports/schedules` returns it and filters by it, and `GET /reports` returns it per report. No permission or problem code.

The trade confirmation (accepted 2026-12-09, landed 2026-12-09, [features/trade-confirmation.md](features/trade-confirmation.md)) adds the report `customer-trade-confirmation`, scope `Customer`, with the trigger `event` only: `POST /reports/request`, `POST /reports/schedules` and `POST /reports/batches` with its id → 404. The platform makes one execution per fill of an order when the fill is posted, for a Customer the report is turned on for, and one more when a fill that has a confirmation is broken; the snapshot is `{ customerId, orderId, fillId, document }` with `document` `Confirmation` or `Cancellation`, and `triggerKind` on the execution item is `Event`. `GET /reports/executions` takes an optional `triggerKind`, one or more of `Manual`, `Scheduled` and `Event`, comma-separated (any other value → 400 `errors.TriggerKind`); without it the list leaves an execution made by an event off. `POST /reports/executions/{id}/retry` (`reports.tenant.create`; any other role → 403; another Tenant's execution → 404) makes a `Failed` execution of an event again as a new execution and answers 202 `{ id }`; its refusals are 400 `errors.Status`. `GET /users/customers/{id}/automatic-reports` and its PUT also take a report made by an event (§7.4). The documents of a fill are read from the order and the Transaction (§7.12).

The Funds Under Management Report (accepted 2026-12-10, landed 2026-12-10, [features/funds-under-management-report.md](features/funds-under-management-report.md)) adds the report `funds-under-management`, scope `Tenant`, manual and scheduled, for a TenantAdmin (`reports.tenant.create`, `reports.tenant.read`; an Adviser, a Customer and a SystemAdmin → 403). Parameters of a request `{ from, to }`, both required, two days in the period; the snapshot is the two, with no `asOf`. 400 on `errors.from` or `errors.to`: a date missing; either after the last final day; `from` after `to`; more than 366 days; and, on `errors.to`, `The accounts of the firm are not valued through {to} yet.` when no valuation run of the Tenant has ended with a through date on or after `to`. 400 on `errors.parameters` for a value that is not a date and for an unknown field; `period` on a request → 400 `errors.period`. A schedule takes `{ period }` and no date. The report prints the movement of funds under management of the whole Tenant; it names no Adviser.

The Fee Income Report (accepted 2026-12-10, landed 2026-12-10, [features/fee-income-report.md](features/fee-income-report.md)) adds the report `fee-income`, scope `Tenant`, manual and scheduled, for a TenantAdmin (`reports.tenant.create`, `reports.tenant.read`). Parameters `{ from, to }`, both required, at most 366 days, up to the last final day: 400 `errors.from` / `errors.to`. A request while the advisory fee of the Tenant is not accrued through `to` → 400 `errors.to`. An unknown field → 400 `errors.parameters`; `period` on a request → 400 `errors.period`. A schedule takes `{ period }` and no date. The report prints the fee income of the whole Tenant; it names no Adviser.

The Custodian Reconciliation Report (accepted 2026-12-11, landed 2026-12-11, [features/custodian-reconciliation-report.md](features/custodian-reconciliation-report.md)) adds the report `custodian-reconciliation`, scope `Tenant`, manual and scheduled, for a TenantAdmin (`reports.tenant.create`, `reports.tenant.read`). Parameters `{ safekeepingAccountId, reconciliationId? }`: no `safekeepingAccountId` → 400 `errors.safekeepingAccountId`; a value that is not a GUID or an unknown field, `period` too → 400 `errors.parameters`; a safekeeping account that is not the Tenant's, or a `reconciliationId` that is not a run of it → 404. A request without `reconciliationId` for an account with no stored run → 400 `errors.safekeepingAccountId`. A schedule takes `{ safekeepingAccountId }`; `reconciliationId` on a schedule → 400 `errors.reconciliationId`. The report prints one stored custodian reconciliation, the named run or the newest; it starts none.

The Due Diligence Register (accepted 2026-12-16, landed 2026-12-17, [features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md) R32 to R48): report `due-diligence-register` (PublicId `4c9e7b15-2a6d-4f83-b1c7-8e3f0d5a2acc`), scope `Tenant`, `reports.tenant.*`, manual and scheduled. Parameters of a request: `{ to }`, optional, the last day of the year its counts are for, a day from 2000-01-01 to the current UTC day (400 `errors.to`); any other field, `from` and `period` too → 400 `errors.parameters`. A schedule takes `{}`, and `to` on a schedule → 400 `errors.to`; each run counts the year that ends on the day before it. No `asOf`. The report prints one line for every Customer of the Tenant as the platform holds them when the PDF is made, with the state of the due diligence record, the level, the risk rating, the days of the approvals and the reviews, three marks and the keep-until day, and counts of Customers of now and of the year. No route gives the register as data. Since the compliance role a request, a schedule, a list, a read and a download of this report take `due-diligence.register` in the place of `reports.tenant.create` and `reports.tenant.read`, and its executions and schedules are seen by the holders of that permission ([features/compliance-role.md](features/compliance-role.md) R13; accepted 2026-12-17, landed 2026-12-17).

The advice document (accepted and landed 2026-12-23, [features/advice-document.md](features/advice-document.md)) adds the report `customer-advice-document` (PublicId `b84d2f17-5c3a-4e69-9a0d-7f1c6e2b3d45`), scope `Customer`, with the trigger `event` only: a request, a schedule and a batch with its id → 404. It is made when the give of an advice record is delivered to the `worker`, for every Customer of a Tenant that has the grant; it has no choice per Customer, so `GET /users/customers/{id}/automatic-reports` leaves it off and the `PUT` with its id → 404. Its execution has the event key `{adviceRecordId}:Document` and the snapshot `{ customerId, adviceRecordId }`. On these routes it takes `advice.read` in the place of `reports.customer.read`, with the scope of the Customer routes: a TenantAdmin, the Adviser of the Customer and a ComplianceOfficer list, read and download an execution, and a Customer gets 404 and reads the file on a route of the record (§7.4). `POST /reports/executions/{id}/retry` makes a failed one again, and answers 400 `errors.Status` for a withdrawn record.

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET | `/reports/catalog` | `tenants.manage` | 200 every catalog row, including inactive, ordered by code. No `granted` |
| GET | `/tenants/{tenantId}/reports` | `tenants.manage` | 200 active catalog rows for that tenant, each item includes `granted`. Inactive catalog rows are omitted |
| POST | `/tenants/{tenantId}/reports` | `tenants.manage` | 201 `{ id }` the first time, 204 when the grant already exists. Inactive catalog report → 404 and no row |
| DELETE | `/tenants/{tenantId}/reports/{reportId}` | `tenants.manage` | 204 when removed or already absent |
| GET | `/reports` | `reports.customer.read`, `reports.book.read` or `reports.tenant.read` | 200 list (granted + active only) |
| PUT | `/reports/{id}` | `tenants.manage` | 204. Body may include `isActive` and/or `allowedTriggers`. Neither field → 400. Unknown trigger → 400. `isActive` false cascades revoke of every TenantReports row (schedule `IsActive` unchanged). Removing `"scheduled"` from `allowedTriggers` disables every schedule for that report (rows stay; no grant revoke) |
| POST | `/reports/schedules` | by report scope (`*.create`) | 201 `{ id }` |
| GET | `/reports/schedules` | by scope | 200 list. Optional `customerId` keeps the schedules of one Customer (reports R18) |
| PUT | `/reports/schedules/{id}` | by report scope | 204 |
| POST | `/reports/schedules/{id}/disable` | by report scope | 204 |
| POST | `/reports/request` | by report scope (`*.create`) | 202 `{ id }` |
| GET | `/reports/executions` | by scope | 200 paged list. Optional `reportId` filters to one report. Optional `customerId` keeps the executions of one Customer; an id the caller cannot see gives an empty list (reports R18). Optional `triggerKind`; without it no execution made by an event (reports R21) |
| GET | `/reports/executions/{id}` | by that execution’s report scope | 200 |
| GET | `/reports/executions/{id}/download` | by that execution’s report scope | 200 `application/pdf` |
| POST | `/reports/batches` | `reports.tenant.create` | 202 `{ id }` of the batch |
| GET | `/reports/batches`, `/reports/batches/{id}`, `/reports/batches/{id}/items` | `reports.tenant.read` | 200 paged list, item, paged list |
| POST | `/reports/batches/{id}/retry` | `reports.tenant.create` | 202 |
| POST | `/reports/executions/{id}/retry` | `reports.tenant.create` | 202 `{ id }` of the new execution, for a `Failed` execution made by an event (reports R21) |

Customer has `reports.customer.read` and `reports.customer.create`: `POST /reports/request` for their own Customer-scoped report only, and the schedule verbs stay 403 (reports R5). TenantAdmin and Adviser have the four Customer and Book policies; only TenantAdmin has the two Tenant policies (reports R6, §3.1). SystemAdmin has none of the six and cannot call `GET /reports`, request, schedule, or download. Bad parameters → 400. Unknown report, not granted, inactive catalog row, or out of scope → 404 on those firm routes. Policy fail → 403.

`GET /reports/catalog` is `tenants.manage`. It returns every catalog row, ordered by code, including inactive rows, with no `granted`. Other roles → 403. It is not `GET /reports`.

`GET /tenants/{tenantId}/reports` is `tenants.manage`. It returns the active catalog for that tenant, ordered by code, each with `granted`. Platform-inactive rows are omitted. A new tenant is not auto-granted. Unknown tenant → 404. Other roles → 403. Granting a platform-inactive report is 404 and inserts no row. Field rules are in [features/reports.md](features/reports.md).

BFF allow-list adds the `/reports` prefix. `GET /reports/catalog` and `PUT /reports/{id}` sit on that prefix and reject non-SystemAdmin callers with 403. The Adviser Portal does not call them.

Back Office tenant configuration lists the active catalog and calls the existing grant `POST` and revoke `DELETE`. It does not show a platform-inactive report. Catalog `IsActive` and `AllowedTriggers` are written with `PUT /reports/{id}` (`tenants.manage`). The platform page lists `GET /reports/catalog`. Disabling cascades a revoke of every tenant grant for that report. Scalar can call the same verbs.

---

### 7.9 Fees

`/fees` is a namespace prefix, like `/users`: there is no `GET /fees`. Fee configuration and calculation resources hang under it. Fee transactions do not: a standalone fee type gets its own `POST /transactions/{action}` route (§7.7).

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET | `/fees/trade-schedules` | `fees.read` | 200 envelope |
| GET | `/fees/trade-schedules/{id}` | `fees.read` | 200 item |
| POST | `/fees/trade-schedules` | `fees.manage` | 201 `{ id }` |
| PUT | `/fees/trade-schedules/{id}` | `fees.manage` | 204 |
| DELETE | `/fees/trade-schedules/{id}` | `fees.manage` | 204 |
| POST | `/fees/trade-schedules/preview` | `fees.read` | 200 fee preview ([features/trade-fees.md](features/trade-fees.md) R30–R33; no write) |
| GET | `/fees/advisory-schedules` | `fees.read` | 200 envelope (optional `currency`) |
| GET | `/fees/advisory-schedules/{id}` | `fees.read` | 200 item |
| POST | `/fees/advisory-schedules` | `fees.manage` | 201 `{ id }` |
| PUT | `/fees/advisory-schedules/{id}` | `fees.manage` | 204 |
| DELETE | `/fees/advisory-schedules/{id}` | `fees.manage` | 204 |
| POST | `/fees/advisory-schedules/preview` | `fees.read` | 200 advisory fee preview ([features/advisory-fee-accrual.md](features/advisory-fee-accrual.md) R10–R12; no write) |
| GET | `/fees/advisory-runs` | `advisory-fee-runs.read` | 200 envelope (SystemAdmin must send `tenantId`; filters `trigger`, `from`, `to`) |
| GET | `/fees/advisory-runs/{id}` | `advisory-fee-runs.read` | 200 item |
| POST | `/fees/advisory-runs` | `advisory-fee-runs.start` | 201 `{ id }` (`{ tenantId, throughDate }`; runs at once) |
| GET | `/fees/income?from=&to=` | `fees.read` | 200 `{ reportingCurrency, from, to, dayCount, amounts, currencies, byAdviser, byCustomer, charges, notAccruedAccounts, incompleteAccruals }` (SystemAdmin must send `tenantId`; a Customer → 403). Accepted 2026-12-10, landed 2026-12-10 ([features/fee-income-report.md](features/fee-income-report.md) R1–R21). It gains `managedFunds`, `managementFeeAccrued` and `managementFeePaid` in `amounts`, `fundsNotAccrued` and `incompleteFundAccruals` ([features/fund-charges.md](features/fund-charges.md) R32; accepted 2026-12-26, landed 2026-12-26) |

The run item gains `billingDate`, `chargesCreated` and `collectionsPosted`, and each entry of `totals` gains `chargedAmount` and `collectedAmount` ([features/advisory-fee-collection.md](features/advisory-fee-collection.md) R30). `trigger` may be `AccountClosure` (the fee step of an account closure), also in the filter, and the item has `accountId`: the Account of such a run, `null` on every other run ([features/advisory-fee-at-closure.md](features/advisory-fee-at-closure.md) R15).

Field rules: [features/trade-fees.md](features/trade-fees.md). Update or delete of a schedule row in effect → 409 `fee_schedule_in_effect`. Advisory fee schedules and runs: [features/advisory-fee-accrual.md](features/advisory-fee-accrual.md); update or delete of an advisory fee schedule row in effect → 409 `advisory_fee_schedule_in_effect`; `throughDate` after the last final day → 400 `errors.ThroughDate`. The `role` and `fee` of a cash leg are in §7.7.

### 7.10 Interest

`/interest` is a namespace prefix, like `/fees`: there is no `GET /interest`. Interest postings are Transactions (§7.7), never entered by hand on a Custodial account.

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET | `/interest/rate-schedules` | `interest-rates.read` | 200 envelope (optional `currency`) |
| GET | `/interest/rate-schedules/{id}` | `interest-rates.read` | 200 item |
| POST | `/interest/rate-schedules` | `interest-rates.manage` | 201 `{ id }` |
| PUT | `/interest/rate-schedules/{id}` | `interest-rates.manage` | 204 |
| DELETE | `/interest/rate-schedules/{id}` | `interest-rates.manage` | 204 |
| GET | `/interest/runs` | `interest-runs.read` | 200 envelope (SystemAdmin must send `tenantId`; filters `trigger`, `from`, `to`) |
| GET | `/interest/runs/{id}` | `interest-runs.read` | 200 item |
| POST | `/interest/runs` | `interest-runs.start` | 201 `{ id }` (`{ tenantId, asOfDate }`; runs at once) |

Field rules: [features/interest-run.md](features/interest-run.md). Update or delete of a rate schedule row in effect → 409 `interest_schedule_in_effect`. `asOfDate` after yesterday (UTC) → 400 `errors.AsOfDate` unless `Interest:AllowFutureAsOfDates` is on. No `Idempotency-Key` on these routes.

### 7.11 Corporate actions

A corporate action is an event of one Instrument of the caller's Tenant. Its entitlement postings are Transactions (§7.7), never entered by hand on a Custodial account. No caller names a tenant: `tenantId` in a query or body → 400. `{id}` is a GUID.

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET | `/corporate-actions` | `corporate-actions.read` | 200 envelope (filters `status`, `instrumentId`, `origin`, `kind`) |
| GET | `/corporate-actions/{id}` | `corporate-actions.read` | 200 item |
| GET | `/corporate-actions/{id}/entitlements` | `corporate-actions.read` | 200 envelope (filter `status`; an Adviser sees assigned Customers' accounts only) |
| POST | `/corporate-actions` | `corporate-actions.manage` | 201 `{ id }` |
| PUT | `/corporate-actions/{id}` | `corporate-actions.manage` | 204 |
| POST | `/corporate-actions/{id}/cancel` | `corporate-actions.manage` | 204 |
| POST | `/corporate-actions/{id}/apply` | `corporate-actions.manage` | 204 |
| POST | `/corporate-actions/{id}/pay-in-cash` | `corporate-actions.manage` | 204 (a dividend waiting for shares) |
| POST | `/corporate-actions/{id}/propose-end` | `corporate-actions.manage` | 204 (a dividend that waits for a payment; with a reason) |
| POST | `/corporate-actions/{id}/withdraw-end` | `corporate-actions.manage` | 204 |
| POST | `/corporate-actions/{id}/approve-end` | `corporate-actions.manage` | 204 (by another person than the one who proposed it) |
| GET | `/corporate-action-announcements` | `tenants.manage` | 200 envelope (filters `connection`, `status`) |

Field rules: [features/corporate-actions.md](features/corporate-actions.md). No `Idempotency-Key`: the status and `rowVersion` make a repeat a 400 or a 409 `stale_row_version`. A served instrument takes no hand entry (400 `errors.InstrumentId`); a `Feed` action cannot be changed by hand (400 `errors.Origin`). No new problem code.

Dividends ([features/dividends.md](features/dividends.md) §8): kind `Dividend` with its terms in place of a ratio on create and update; `reinvestmentPrice` only from the feed. The item carries `dividend`, `payment`, `election`, `fundPayments` and `end`; the entitlement item the dividend fields. `POST /corporate-actions/{id}/pay-in-cash` releases an accepted election whose shares did not arrive. `propose-end`, `withdraw-end` and `approve-end` end a dividend that will not be paid as it is recorded (R67 to R70); a refusal is 400 `errors.Status`. A dividend's entitlements are posted as `Dividend` Transactions (§7.7) once its receipt is matched (§7.17).

### 7.12 Orders

An order is an instruction to buy or sell a quantity of one Instrument for one Custodial account at the Tenant's broker. It is not a Transaction; each fill the broker reports is posted as a `Buy` or `Sell` (§7.7). No caller names a tenant: `tenantId` in a query or body → 400. `{id}` is a GUID.

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET | `/orders` | `orders.read` | 200 envelope (filters `accountId`, `customerId`, `instrumentId`, `side`, `status`, `pendingFill`) |
| GET | `/orders/{id}` | `orders.read` | 200 item with its fills. Each fill has `documents`, the executions of its trade confirmation and of its cancellation notice ([features/trade-confirmation.md](features/trade-confirmation.md) R25; accepted 2026-12-09, landed 2026-12-09) |
| POST | `/orders` | `orders.place` | 201 `{ id }`. Takes an optional `adviceRecordId`, a given advice record of the account's Customer (else 400 `errors.AdviceRecordId`); the item then carries `adviceRecord` ([features/advice-assignments.md](features/advice-assignments.md) R21, R22; accepted and landed 2026-12-23) |
| POST | `/orders/preview` | `orders.place` | 200 preview (writes nothing) |
| POST | `/orders/{id}/cancel` | `orders.place` | 204 |
| GET | `/broker-connections` | `tenants.manage` | 200 envelope |
| GET | `/execution-reports` | `tenants.manage` | 200 envelope (filters `connection`, `status`) |

Field rules: [features/orders.md](features/orders.md). `POST /orders` requires `Idempotency-Key` ([ADR 0015](adr/0015-idempotency-keys.md)); cancel takes `rowVersion` and no key, and a stale one is 409 `stale_row_version`. The body carries no price: the platform sets a price limit from the latest stored price, reserves the cash of a buy or the quantity of a sell, and the `worker` sends the order. Nothing is sent to the broker in the request. A Customer reads own orders and writes nothing. No new problem code.

Trade settlements and broken trades ([features/trade-settlement.md](features/trade-settlement.md)):

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET | `/trade-settlements` | `trade-settlements.manage` | 200 envelope (filters `status`, `clientMoneyAccountId`, `open`; `fundBankAccountId` in the place of `clientMoneyAccountId` for a managed fund, §7.17) |
| GET | `/trade-settlements/{id}` | `trade-settlements.manage` | 200 item with its fills and payments |
| POST | `/trade-settlements/{id}/pay` | `trade-settlements.manage` | 204 |
| POST | `/trade-settlements/{id}/set-aside` | `trade-settlements.manage` | 204 |
| POST | `/orders/{id}/fills/{fillId}/resolve-break` | `transactions.adjust` | 204 |
| POST | `/orders/{id}/fills/{fillId}/retry-break` | `transactions.adjust` | 204 |

A fill item carries `brokerSettlementId`, `tradeSettlementId` and `break`, and its `status` may be `Broken`. `retry-break` takes the order's `rowVersion` and nothing else; it makes the decision of a break again for a fill held with `PeriodClosed` once the fill is no longer booked in the closed period: the Reversal with a ledger replay, or a new hold reason; a fill with no such break, or one still booked in the closed period, → 400 `errors.Status` ([features/broken-trade-retry.md](features/broken-trade-retry.md)). The bank reconciliation run carries `openSettlements`. Writes take `rowVersion` (409 `stale_row_version`) and no `Idempotency-Key`. No new problem code.

Rebalances ([features/rebalances.md](features/rebalances.md)):

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET | `/rebalances` | `rebalances.read` | 200 envelope (filters `accountId`, `customerId`, `portfolioId`, `status`, `open`) |
| GET | `/rebalances/{id}` | `rebalances.read` | 200 item with its targets, lines and orders |
| POST | `/rebalances/{id}/confirm` | `rebalances.confirm` | 204 |
| POST | `/rebalances/{id}/cancel` | `rebalances.confirm` | 204 |

The order item carries `rebalanceId`, and `GET /orders` has the filter `rebalanceId`. `POST /orders/{id}/cancel` of a rebalance order → 400 `errors.Status`. Confirm and cancel take `rowVersion` (409 `stale_row_version`) and no `Idempotency-Key`. Nothing is sent to the broker in the request: the advance step of `broker-sync:{connection}` places the later waves. Five problem codes (§4.2).

### 7.13 Migration batches

Field rules: [features/migration-batches.md](features/migration-batches.md).

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET | `/migration-batches` | `migration-batches.manage` | 200 envelope (filter `status`) |
| GET | `/migration-batches/{id}` | `migration-batches.manage` | 200 item with control, computed and funding totals, funding lines, entries and `validation` |
| POST | `/migration-batches` | `migration-batches.manage` | 201 `{ id }` |
| PUT | `/migration-batches/{id}` | `migration-batches.manage` | 204 |
| POST | `/migration-batches/{id}/submit` | `migration-batches.manage` | 204 |
| POST | `/migration-batches/{id}/return` | `migration-batches.manage` | 204 |
| POST | `/migration-batches/{id}/cancel` | `migration-batches.manage` | 204 |
| POST | `/migration-batches/{id}/post` | `migration-batches.manage` | 204 |

An id in the body that is not in the Tenant → 400 at its place in the body. Submit and post of a batch with an issue → 400 `migration_batch_not_valid`. Post by the person who submitted → 400 `errors.Status`. Writes take `rowVersion` (409 `stale_row_version`) and no `Idempotency-Key`. A batch is funded by matching statement lines to it (§7.17).

### 7.14 In-kind transfers, custody movements and custodian reconciliations

Field rules: [features/in-kind-transfers.md](features/in-kind-transfers.md).

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET | `/in-kind-transfers` | `in-kind-transfers.read` | 200 envelope (filters `accountId`, `customerId`, `instrumentId`, `direction`, `status`) |
| GET | `/in-kind-transfers/{id}` | `in-kind-transfers.read` | 200 item |
| POST | `/in-kind-transfers` | `in-kind-transfers.request` | 201 `{ id }` (requires `Idempotency-Key`) |
| POST | `/in-kind-transfers/{id}/approve`, `…/reject`, `…/set-aside` | `in-kind-transfers.approve` | 204 |
| POST | `/in-kind-transfers/{id}/cancel` | `in-kind-transfers.request` | 204 |
| GET | `/custody-movements` | `custody-movements.manage` | 200 envelope (filters `status`, `direction`, `kind`, `instrumentId`, `safekeepingAccountId`) |
| GET | `/custody-movements/{id}` | `custody-movements.manage` | 200 item |
| POST | `/custody-movements/{id}/ignore`, `…/reopen` | `custody-movements.manage` | 204 |
| GET | `/custodian-reconciliations/overview` | `custodian-reconciliations.manage` | 200 envelope |
| GET | `/custodian-reconciliations` | `custodian-reconciliations.manage` | 200 envelope (filters `safekeepingAccountId`, `status`, `from`, `to`) |
| GET | `/custodian-reconciliations/{id}` | `custodian-reconciliations.manage` | 200 item with every line |
| POST | `/custodian-reconciliations` | `custodian-reconciliations.manage` | 201 `{ id }` |

Approve or reject by the requester → 400 `errors.Status`. Actions take `rowVersion` (409 `stale_row_version`) and no `Idempotency-Key`. No new problem code. Cross-tenant or wrong-collection id → 404.

A fund's record on these routes (accepted and landed 2026-12-25, [features/managed-funds.md](features/managed-funds.md) R18, R20, R31, R33): the custody movements and the custodian reconciliations of a fund safekeeping account are in the same lists as those of the Tenant's safekeeping accounts. A filter, and the body of `POST /custodian-reconciliations`, take `fundSafekeepingAccountId` in the place of `safekeepingAccountId`, exactly one of the two (both → 400 at the fund's field). An item that names its safekeeping account carries the id in the field of its kind, with the other `null`, and `managedFundId` and `managedFundName`, `null` in the Customers' pool. A run compares one safekeeping account with the Custodial accounts of its custody pool. The permissions do not change. `POST /in-kind-transfers` for a fund account → 400 `errors.AccountId`.

### 7.15 Adjustment requests

Field rules: [features/adjustment-review.md](features/adjustment-review.md).

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET | `/adjustment-requests` | `transactions.adjust` | 200 envelope (filters `status`, `accountId`, `customerId`) |
| GET | `/adjustment-requests/{id}` | `transactions.adjust` | 200 item |
| POST | `/adjustment-requests` | `transactions.adjust` | 201 `{ id }` (requires `Idempotency-Key`) |
| POST | `/adjustment-requests/{id}/approve`, `…/reject`, `…/cancel` | `transactions.adjust` | 204 |

The request body is: optional signed `amount`, optional `security` `{ instrumentId, quantityChange, costChange }`, required `reason` and `memo`; no `bookedAt`, `tenantId` or currency ([features/adjustments.md](features/adjustments.md)). An External account → 400 `errors.AccountId`. Approve posts the `Adjustment` in the same database transaction and may answer any 400 of the adjustment itself; the request then stays `Requested`. Approve or reject by the requester → 400 `errors.Status`. Actions take `rowVersion` (409 `stale_row_version`) and no `Idempotency-Key`. No new problem code. Cross-tenant or wrong-collection id → 404.

### 7.16 FX rates

Field rules: [features/market-data-history.md](features/market-data-history.md) R20–R22.

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET | `/fx-rates?base={code}&quote={code}` | Authenticated | 200 envelope of `{ date, base, quote, rate, source, fetchedAt }`, newest first |

Rates are platform reference data with no Tenant, read by any authenticated caller as `GET /currencies`. `base` and `quote` are required catalog codes (active or not), compared without regard to case; otherwise 400 `errors.Base` / `errors.Quote`; the same code twice → 400 `errors.Quote`. The directed pair only: the inverse pair is not used. Optional `from` and `to` (`yyyy-MM-dd`, inclusive; not a date or `from` after `to` → 400 `errors.From` / `errors.To`) and paging. No rows is an empty page. No write route. Every stored row is listed, also one that is late for a closed day of some Tenant ([features/closed-day-market-data.md](features/closed-day-market-data.md) R16).

### 7.17 Statement lines

Resource `/statement-lines` (`statement-lines.manage`, TenantAdmin only). Field rules: [features/deposit-matching.md](features/deposit-matching.md), and for each kind of match the spec in the table.

| Method | Route | Body | Success |
| --- | --- | --- | --- |
| GET | `/statement-lines` | Filters `status`, `currency`, `clientMoneyAccountId`, `direction` (`Credit`, `Debit`; else 400 `errors.Direction`), `kind` (`Transfer`, `Interest`; else 400 `errors.Kind`) | 200 envelope |
| GET | `/statement-lines/{id}` | — | 200 item |
| POST | `/statement-lines/{id}/match` | `{ accountId, rowVersion, note? }`; or `migrationBatchId` or `corporateActionId` in place of `accountId` | 204 |
| POST | `/statement-lines/{id}/ignore`, `…/request-return`, `…/unmatch` | `{ note, rowVersion }` | 204 |
| POST | `/statement-lines/{id}/reopen` | `{ rowVersion }` | 204 |

- A stale `rowVersion` → 409 `stale_row_version`. No `Idempotency-Key` on these actions. No problem code of its own.
- A match to a migration batch funds it ([features/migration-batches.md](features/migration-batches.md)). A match to a dividend is its receipt, also needs `corporate-actions.manage`, and cannot be unmatched ([features/dividends.md](features/dividends.md) §8).
- `request-return` also creates the return payment the bank sends; `reopen` of a `ReturnRequested` line is refused (400 `errors.Status`) once the bank was asked. `ignore` (from `Unmatched`) and `reopen` (from `Ignored`) apply to debit lines too. A recalled deposit is reversed by the flow, with source `BankFeed` ([features/bank-returns.md](features/bank-returns.md)).
- The item carries `kind`, `relatedLineId`, `withdrawalId`, `returnReason`, `tradeSettlementId`, `migrationBatchId` and `returnPayment: { status, attempts, lastFailure }` (`null` without a return payment). `match.accountId`, `match.customerId` and `match.transactionId` are `null` on a match with no Transaction. The statuses, unmatched reasons and match methods are listed in [domain-model.md](domain-model.md) §8.9.
- A fund's lines (accepted and landed 2026-12-25, [features/managed-funds.md](features/managed-funds.md) R20, R22, R23, R28, R33): the lines of a fund bank account are in the same list. The filter `fundBankAccountId` stands in the place of `clientMoneyAccountId`, exactly one of the two (both → 400 at the fund's field). The item carries the id of its bank account in the field of its kind, `clientMoneyAccountId` or `fundBankAccountId`, with the other `null`, and `managedFundId` and `managedFundName`, `null` in the Customers' pool. A line is matched only inside the custody pool of its bank account: a match by hand to an Account of another pool → 400 `errors.AccountId`. A credit line of kind `Interest` of a fund bank account is posted to the fund account as an `Interest` Transaction, with the match method `Interest`, or is `Unmatched` with the reason `NoFundAccount`. A match of a fund's line to a dividend needs a `Pending` entitlement of the fund with no receipt, else 400 `errors.CorporateActionId`. The trade settlement list (§7.12) and the bank reconciliation routes take `fundBankAccountId` in the same way, and their items carry the same four fields.

### 7.18 Valuations

Field rules: [features/valuation-run.md](features/valuation-run.md) and, for External accounts, [features/closed-day-valuations.md](features/closed-day-valuations.md).

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET | `/accounts/{id}/valuations` | `accounts.read` | 200 envelope of `{ date, currency, cash, holdingsValue, total, complete, unvaluedCount }`, newest day first |
| GET | `/accounts/{id}/valuations/{date}` | `accounts.read` | 200 item: the item of §7.6 valuation plus `runId` and `valuedAt`; the five cost fields of a holding as stored, `costStatus` `NotRecorded` with four `null`s on a line stored before [features/cost-on-a-past-day.md](features/cost-on-a-past-day.md) |
| GET | `/valuation-runs` | `valuation-runs.read` | 200 envelope (SystemAdmin must send `tenantId`; filters `trigger`, `from`, `to`) |
| GET | `/valuation-runs/{id}` | `valuation-runs.read` | 200 item |
| POST | `/valuation-runs` | `valuation-runs.start` | 201 `{ id }` (`{ tenantId, throughDate }`; runs at once) |

- A stored valuation is written only by the valuation run and never changes; no route writes or deletes one. A run stores a Custodial account through its through date, and an External account only through the close date of its Tenant (none with no close date); its counts cover both custody modes.
- `from` and `to` (`yyyy-MM-dd`, inclusive) on the account series filter the day; on the runs they filter the through date. Not a date, or `from` after `to` → 400 `errors.From` / `errors.To`. `{date}` not a date → 400 `errors.Date`; a day not stored → 404. An account not valued yet answers an empty page; an External account answers its stored closed days.
- `throughDate` missing, not a date, or after the last final day (today minus two days, UTC) → 400 `errors.ThroughDate`; there is no option for a later date. An unknown `trigger` → 400 `errors.Trigger`. A TenantAdmin never sends `tenantId` (400).
- No `Idempotency-Key`: a repeated run stores nothing twice and answers a run with zero counts. No problem code of its own.

**Fund valuations** ([features/fund-valuation.md](features/fund-valuation.md); accepted 2026-12-25, landed 2026-12-26):

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET | `/managed-funds/{id}/valuations` | `managed-funds.read` | 200 envelope of `{ date, baseCurrency, assets, liabilities, netAssetValue, complete, incompleteLines }`, newest day first |
| GET | `/managed-funds/{id}/valuations/{date}` | `managed-funds.read` | 200 item: the fields of the list item, `managedFundId`, `lines`, `runId` and `valuedAt` |

- A fund valuation is the stored record of the net asset value of one managed fund for one UTC day, in the fund's base currency. It is written only by the valuation run, as a second step after the Accounts, for every calendar day from the fund's start day through the through date of the run, and it never changes. No route writes or deletes one.
- A line is `{ kind, side, accountId, accountName, currency, amount, status, fx, value }`. `kind` is `Account` (with `cash`, `holdingsValue`, `valuationComplete` and `unvaluedCount` of the stored valuation it read) or `DividendReceivable` (with `corporateActionId`, `instrumentId`, `symbol`, `name`, `exDay`, `grossAmount` and `foreignTax`). `side` is `Asset` or `Liability`; no kind of liability exists yet. `status` is `Counted`, `NoRate` or `StaleRate`; `fx` is `{ rate, date, source }` or `null`; `value` is in the base currency, `null` unless `Counted`.
- `complete` is `false` when a line is not `Counted` or the stored valuation of an account line is incomplete; the totals then leave out what could not be counted. An incomplete day is stored and never worked out again.
- Filters of the series: `from` and `to` (`yyyy-MM-dd`, inclusive) and `complete` (`true` / `false`). Not a date, or `from` after `to` → 400 `errors.From` / `errors.To`; another value of `complete` → 400 `errors.Complete`. `{date}` not a date → 400 `errors.Date`; a day not stored → 404. A fund not valued yet answers an empty page.
- A SystemAdmin, a TenantAdmin and a ComplianceOfficer read; an Adviser and a Customer → 403. A fund of another Tenant → 404. A TenantAdmin and a ComplianceOfficer never send `tenantId` (400).
- The fund item of `GET /managed-funds` and `GET /managed-funds/{id}` carries `valuedThrough`. The run item of `GET /valuation-runs` carries five counts more: `fundsProcessed`, `fundsFailed`, `fundsWaiting`, `fundDaysValued` and `fundDaysIncomplete`. The daily job also starts a run for a Tenant that has a managed fund and no Custodial account. No permission and no problem code.

**The unit of a managed fund** ([features/fund-units.md](features/fund-units.md); accepted 2026-12-25, landed 2026-12-26):

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| POST | `/managed-funds/{id}/unit` | `managed-funds.manage` | 201 `{ id }`, the PublicId of the unit Instrument (`{ symbol, launchPrice, pricingWeekdays, priceDecimals, unitDecimals, priceMoveLimitPercent, rowVersion }`) |
| GET, POST | `/managed-funds/{id}/unit-pricing-settings` | `managed-funds.read`; `managed-funds.manage` | 200 envelope; 201 `{ id }` |
| GET, PUT, DELETE | `/managed-funds/{id}/unit-pricing-settings/{settingsId}` | `managed-funds.read`; `managed-funds.manage` | 200 item; 204; 204 |
| GET | `/managed-funds/{id}/unit-prices` | `managed-funds.read` | 200 envelope of `{ date, status, basis, currency, price, workedOutPrice, netAssetValue, unitsOnIssue, movePercent, holdReasons }`, newest day first |
| GET | `/managed-funds/{id}/unit-prices/{date}` | `managed-funds.read` | 200 item: the fields of the list item, the settings it used, `previous`, `allowed`, `statedValue`, `decision`, `publishedAt`, `runId`, `workedOutAt` and `rowVersion` |
| POST | `/managed-funds/{id}/unit-prices/{date}/release`, `…/pass` | `managed-funds.manage` | 204 (`{ reason, rowVersion }`) |
| POST | `/managed-funds/{id}/unit-prices/{date}/stated-value`, `…/stated-value/approve`, `…/stated-value/withdraw` | `managed-funds.manage` | 204 |
| GET | `/managed-funds/{id}/unit-register` | `managed-funds.read` | 200 `{ managedFundId, date, unitsOnIssue, items, page, pageSize, totalCount }` |
| GET | `/managed-funds/{id}/unit-register/lines` | `managed-funds.read` | 200 envelope of `{ id, accountId, accountName, customerId, customerName, date, kind, units, recordedAt }` |

- A managed fund has at most one unit: an Instrument of the Tenant's catalog that the platform creates when the units are set up, with a symbol and a launch price that never change. The set-up is refused for a Closed fund and for a fund that has a unit (400 under the empty `errors` key); a symbol that is taken, badly shaped or ends with the suffix of a market data connection → 400 `errors.Symbol`; a launch price that is not above 0 → 400 `errors.LaunchPrice`.
- Pricing settings are dated rows of `pricingWeekdays`, `priceDecimals`, `unitDecimals` and `priceMoveLimitPercent`. The first row has no `effectiveFrom`; every other has one after today. Only a pending row is changed or deleted; a row in effect → 409 `unit_pricing_settings_in_effect`.
- A unit price is the stored record of the pricing of one fund for one pricing day: the net asset value of the day ÷ the units on issue at the end of the day before, rounded to the fund's decimals, or the launch price with no unit on issue. It is worked out by the valuation run with the fund valuation of the day. `status` is `Published`, `Held` or `NotPriced`; `basis` is `Launch`, `NetAssetValue` or `StatedValue`; `holdReasons` lists `IncompleteValuation`, `NoValue`, `PriceMove` and `RegisterDiffers`. A `Published` record has a price row of the unit Instrument with the source `UnitPrice`, and it never changes.
- A `Held` record is settled by a TenantAdmin with a `reason` (1 to 500 characters) and the record's `rowVersion`: `release` publishes the price as worked out, and is refused for `IncompleteValuation` and `NoValue`; `stated-value` takes `{ netAssetValue, reason, rowVersion }` and `stated-value/approve` publishes its price, by a TenantAdmin other than the one who stated it; `stated-value/withdraw` removes it; `pass` makes the day `NotPriced`. A record that is not `Held` → 400 under the empty `errors` key; a stale `rowVersion` → 409 `stale_row_version`. `{date}` not a date → 400 `errors.Date`; no record of that day → 404.
- While a price is held, the fund is not valued past that day, and an Account that holds its units is not stored for it: the run counts them in `fundsWaiting` and `accountsWaiting`.
- The register lists, per Account whose units are not 0, the Customer with the address of the due diligence record, the units, `firstIssuedOn` and `lastChangedOn`; optional `date` gives the register at the end of that day. No route writes a register line: the valuation run does, when it deals an application or a redemption ([features/fund-dealing.md](features/fund-dealing.md) R19; accepted 2026-12-26, landed 2026-12-26).
- Filters of the prices: `status` (comma-separated; unknown → 400 `errors.Status`), `from` and `to`. Filters of the lines: `accountId`, `from` and `to`.
- A SystemAdmin, a TenantAdmin and a ComplianceOfficer read; only a TenantAdmin writes; an Adviser and a Customer → 403 on every route here. A fund of another Tenant → 404. A TenantAdmin and a ComplianceOfficer never send `tenantId` (400). No `Idempotency-Key`.
- The fund item carries `unit`: `null`, or `{ instrumentId, symbol, launchPrice, pricedThrough, heldDate, lastPrice, unitsOnIssue }`. The run item of `GET /valuation-runs` carries three counts more: `accountsWaiting`, `unitPricesPublished` and `unitPricesHeld`. For a unit Instrument the age limit of a price in a valuation is 6 days, in the place of 4.

**Applications and redemptions** ([features/fund-dealing.md](features/fund-dealing.md); accepted 2026-12-26, landed 2026-12-26):

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET, POST | `/dealing-instructions` | `dealing-instructions.read`; `dealing-instructions.place` | 200 envelope; 201 `{ id }` with `Location` |
| GET | `/dealing-instructions/{id}` | `dealing-instructions.read` | 200 item |
| POST | `/dealing-instructions/{id}/cancel` | `dealing-instructions.place` | 204 (`{ rowVersion }`) |
| GET | `/dealing-funds` | `dealing-instructions.read` | 200 envelope |
| GET | `/managed-funds/{id}/dealing-settlements`, `…/{settlementId}` | `managed-funds.read` | 200 envelope; 200 item |
| POST | `/managed-funds/{id}/dealing-settlements/{settlementId}/pay` | `managed-funds.manage` | 204 (`{ rowVersion }`) |

- An application takes `amount`; a redemption takes `form` (`Units`, `Amount` or `All`) with `units` or `amount`. A field that does not belong to the kind or the form → 400 `errors` at the field. An instruction gets the first pricing day whose cut-off is after its entry, is cancelled until that cut-off, and is dealt by the valuation run. No route deals one, and no route writes a register line.
- Scope: that of the Account, as for an order. A fund, an Account or an instruction outside it → 404, not 403. A SystemAdmin holds neither permission (403). The routes under `/managed-funds` stay closed to an Adviser and a Customer.
- Filters of the instructions: `accountId`, `customerId`, `managedFundId`, `kind`, `status`, `pricingDay`, `from` and `to`. Filters of the settlements: `status`, `direction` and `open=true`.
- Items that exist gain fields: `reservedUnits` on an account; `dealtThrough` and `waitingInstructions` on the `unit` of a fund; three fields on a pricing settings row; `reason`, `dealingInstructionId` and `transactionId` on a register line; `dealingSettlementId`, `pricingDay` and `direction` on a fund valuation line of the two dealing kinds; `dealingSettlementId` on a statement line; `instructionsDealt` and `instructionsRejected` on a valuation run; `openDealingSettlements` on a bank reconciliation; `unitDealing` on a transaction.
- No problem code is added.

**Fund charges** ([features/fund-charges.md](features/fund-charges.md); accepted 2026-12-26, landed 2026-12-26):

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET, POST | `/managed-funds/{id}/management-fee-rates` | `managed-funds.read`; `managed-funds.manage` | 200 envelope; 201 `{ id }` with `Location` |
| GET, PUT, DELETE | `/managed-funds/{id}/management-fee-rates/{rateId}` | `managed-funds.read`; `managed-funds.manage` | 200 item; 204 |
| GET, POST | `/managed-funds/{id}/expenses` | `managed-funds.read`; `managed-funds.manage` | 200 envelope; 201 `{ id }` with `Location` |
| GET, PUT, DELETE | `/managed-funds/{id}/expenses/{expenseId}` | `managed-funds.read`; `managed-funds.manage` | 200 item; 204 |
| POST | `/managed-funds/{id}/expenses/{expenseId}/approve`, `…/stop` | `managed-funds.manage` | 204 (`{ rowVersion }`; `{ lastDay, reason, rowVersion }`) |
| POST | `/managed-funds/{id}/expenses/{expenseId}/pay` | `managed-funds.manage` | 201 `{ id }`, the PublicId of the payment; no body |
| GET | `/managed-funds/{id}/fund-charge-accruals` | `managed-funds.read` | 200 envelope |
| GET | `/managed-funds/{id}/fund-charge-payments`, `…/{paymentId}` | `managed-funds.read` | 200 envelope; 200 item |
| POST | `/managed-funds/{id}/fund-charge-payments/{paymentId}/pay` | `managed-funds.manage` | 204 (`{ rowVersion }`) |

- A rate is `effectiveFrom` and `ratePercent`; only a pending one is changed or deleted. An expense is `name`, `amount`, `from`, `to` and `memo`, entered by one TenantAdmin and approved by another; an approved one is stopped, never changed.
- No route writes an accrual row, a `Fee` Transaction or a payment of the management fee: the valuation run and the bank job do. No route sets the amount of a payment.
- Filters of the expenses: `status`. Of the accruals: `kind`, `fundExpenseId`, `complete`, `from` and `to`. Of the payments: `kind`, `fundExpenseId`, `status` and `open=true`.
- Items that exist gain fields: `managementFee` and `openFundChargePayments` on a managed fund; `accrued`, `paid`, `fundExpenseId` and `fundExpenseName` on a fund valuation line of the two kinds of a fund charge, whose `accountId` and `accountName` are `null`; `fundCharge` on a transaction; `fundChargePaymentId` on a statement line; `fundChargePayments` on a valuation run; `managedFunds`, two amounts and two counts on fee income.

**Pricing errors** ([features/fund-pricing-errors.md](features/fund-pricing-errors.md); accepted 2026-12-27, landed 2026-12-27):

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET | `/managed-funds/{id}/unit-price-checks?from=&to=` | `managed-funds.read` | 200 `{ items }`, oldest day first; at most 31 days |
| GET | `/managed-funds/{id}/unit-price-checks/{date}` | `managed-funds.read` | 200 item with its lines |
| GET, POST | `/managed-funds/{id}/pricing-errors` | `managed-funds.read`; `managed-funds.manage` | 200 envelope; 201 `{ id }` with `Location` |
| GET, PUT, DELETE | `/managed-funds/{id}/pricing-errors/{errorId}` | `managed-funds.read`; `managed-funds.manage` | 200 item; 204 |
| POST | `/managed-funds/{id}/pricing-errors/{errorId}/propose`, `…/withdraw`, `…/approve` | `managed-funds.manage` | 204 (`{ outcome, reason, rowVersion }`; `{ rowVersion }`) |
| PUT | `/managed-funds/{id}/pricing-errors/{errorId}/follow-up` | `managed-funds.manage` | 204 (`{ correctedOn, preventionSteps, rowVersion }`) |
| GET | `/managed-funds/{id}/pricing-errors/{errorId}/deals`, `…/compensation-lines` | `managed-funds.read` | 200 envelope |
| POST | `/managed-funds/{id}/pricing-errors/{errorId}/compensation-lines/{lineId}/record-payment` | `managed-funds.manage` | 204 (`{ paidOn, note, rowVersion }`) |

- A price check works a past pricing day out again as the books stand now, beside the published price. It writes nothing. A day that was priced at the launch price has none (404).
- A pricing error is `cause`, `foundOn`, `noticeText` and `days`, each `{ date, correctNetAssetValue }`. The platform works out the correct price, the deals, a compensation line per account and what the firm pays, and stores them with the draft. One TenantAdmin proposes `Material` or `NotMaterial`, and another approves: the same person → 400 under the empty `errors` key.
- No route applies an error, writes a register line, a `UnitIssue` or a `UnitCompensation`, or marks the firm's payment received: the valuation run and the bank job do.
- Filters of the errors: `status` and `open=true`. Of the lines: `position`, `remedy` and `belowMinimum`.
- Items that exist gain fields: `pricingError` on a unit price; `openPricingErrors` on the `unit` of a fund; `pricingErrorThresholdPercent` and `minimumCompensationAmount` on a pricing settings row; `pricingErrorId` on a register line, a statement line and a fund valuation line of the kind `CompensationReceivable`; `compensationLines` on a dealing settlement, which may have the direction `Compensation`; `pricingErrorCompensation` and `pricingErrorPayment` on a transaction; `pricingErrorsApplied` on a valuation run.
- Two catalog reports: `customer-pricing-error-notice`, made by an event, and `pricing-error-report` (`POST /reports/request` with `{ pricingErrorId }`). No permission and no problem code is added.

**The income of a fund** ([features/fund-income.md](features/fund-income.md); accepted 2026-12-27, landed 2026-12-28):

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET, POST | `/managed-funds/{id}/tax-settings` | `managed-funds.read`; `managed-funds.manage` | 200 item; 201 `{ id }` with `Location` |
| PUT, DELETE | `/managed-funds/{id}/tax-settings` | `managed-funds.manage` | 204 |
| GET | `/managed-funds/{id}/income` | `managed-funds.read` | 200 envelope, newest day first |
| GET | `/managed-funds/{id}/income/{date}` | `managed-funds.read` | 200 item with its lines |

- The tax settings are one day, `multiRatePieFrom`, after today, for a fund in NZD. Once that day has come a change and a delete → 409 `fund_tax_settings_in_effect`. A fund that has none → 404 on GET, PUT and DELETE. The read says through which day the income is worked out, and which Instruments nobody has classified when it waits.
- No route writes a fund income: the valuation run does. A line that is not worked out has `amount` `null`.
- Filters of the income: `from`, `to`, `taxYear` and `complete`.
- Items that exist gain fields: `multiRatePieFrom` and `incomeThrough` on a managed fund; `fundIncomeDays`, `fundIncomeDaysIncomplete` and `fundsIncomeWaiting` on a valuation run. `PUT /managed-funds/{id}` refuses a `startDate` after `multiRatePieFrom`.

**The tax of the unit holders of a fund** ([features/fund-tax.md](features/fund-tax.md); accepted 2026-12-28, landed 2026-12-28):

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET, POST | `/users/customers/{customerId}/tax-profile/investor-rate-notices` | `customers.manage` or `customers.manage-own` | 200 envelope; 201 `{ id }` with `Location` (`{ ratePercent, notifiedOn }`) |
| GET | `/managed-funds/{id}/unit-holder-tax-details` | `managed-funds.read` | 200 envelope |
| GET | `/managed-funds/{id}/attributions`, `…/{date}`, `…/{date}/lines` | `managed-funds.read` | 200 envelope; 200 item; 200 envelope |
| GET | `/managed-funds/{id}/tax-quarters`, `…/{quarterId}`, `…/{quarterId}/lines` | `managed-funds.read` | 200 envelope; 200 item; 200 envelope |
| POST | `/managed-funds/{id}/tax-quarters/{quarterId}/release` | `managed-funds.manage` | 204 (`{ reason, rowVersion }`) |
| POST | `/managed-funds/{id}/tax-payments` | `managed-funds.manage` | 204 (`{ statementLineId, quarters: [{ quarterId, amount, rowVersion }], differenceReason? }`) |
| GET | `/accounts/{accountId}/fund-tax-lines` | `accounts.read` | 200 envelope, of applied quarters only |

- No route writes an attribution, a tax line or an outcome: the valuation run does. A quarter is `Held`, `Ready` or `Applied`; its payment is `None`, `Due` or `Recorded`.
- Filters: `from`, `to`, `taxYear` and `complete` of the attributions; `status`, `taxYear` and `open=true` of the quarters; `accountId`, `outcome` and `basis` of the tax lines; `basis` and `irdNumberOverdue` of the unit holders.
- Items that exist gain fields: `investorRate`, `investorRates` and `fundTaxRate` on a tax profile; `attributedThrough` and `openFundTaxQuarters` on a managed fund, the first also on its tax settings; `fundTaxLineId` on a register line and on a deal of a pricing error, whose `kind` may be `TaxCancellation` or `TaxIssue`; `fundTax` and `fundTaxPayment` on a transaction; `fundTaxQuarterIds` on a statement line; `fundTaxQuarterId`, with `taxYear` and `quarter`, on a fund valuation line of the kinds `TaxPayable` and `TaxReceivable`; `fundAttributionDays`, `fundTaxQuartersWorkedOut`, `fundTaxQuartersHeld` and `fundTaxLinesApplied` on a valuation run.
- No permission and no problem code is added.

**The tax year of a fund, and the figures for Inland Revenue** ([features/fund-tax-statements.md](features/fund-tax-statements.md); accepted 2026-12-28, landed 2026-12-28):

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| PUT, DELETE | `/users/customers/{customerId}/tax-profile/ird-number` | `customers.manage` or `customers.manage-own` | 204 (`{ irdNumber }`) |
| PUT | `/managed-funds/{id}/tax-settings/ird-number` | `managed-funds.manage` | 204 (`{ irdNumber, rowVersion }`, `irdNumber` may be `null`) |
| GET | `/managed-funds/{id}/tax-quarters/{quarterId}/return` | `managed-funds.read` | 200 item, of an applied quarter only |
| POST | `/managed-funds/{id}/tax-quarters/{quarterId}/exit-notices` | `managed-funds.manage` | 204 |
| GET | `/managed-funds/{id}/tax-years`, `…/{taxYear}`, `…/{taxYear}/unit-holders` | `managed-funds.read` | 200 envelope; 200 item; 200 envelope |
| GET, POST | `/managed-funds/{id}/inland-revenue-files` | `managed-funds.read`; `managed-funds.manage` | 200 envelope of the files made; 200 `text/csv` (`{ kind, fundTaxQuarterId }` or `{ kind, taxYear }`) |
| GET | `/accounts/{accountId}/fund-tax-summaries` | `accounts.read` | 200 envelope |

- Every figure is a sum of stored tax lines, worked out on the read. No route writes one. A tax year of a fund is `final` when its quarter 4 is `Applied`.
- The IRD number of a Customer is in full in three places only: the two documents of that Customer, and the file `InvestorCertificates`. Every read gives `****1981`. The number of a fund is read in full.
- The answer of `POST …/inland-revenue-files` is a file, with `Cache-Control: no-store`; a record of its making, with a SHA-256, is stored before it is sent. The platform files nothing with Inland Revenue.
- Filters: `accountId` and `missing` of the unit holders; `kind` and `taxYear` of the files made; `taxYear` of the summaries of an Account; `rateNotifiedInTaxYear`, `irdNumberHeld` and `irdNumberStored` of the unit holders for tax.
- Items that exist gain fields: `irdNumber` on a tax profile and on the tax settings of a fund; `documents` on a tax line; `MakeExitNotices` in `allowed` of a tax quarter; `rateNotifiedInTaxYear`, `rateLastNotifiedOn` and `irdNumberStored` on a unit holder for tax; `managedFundTax` on the tax year of a Customer.
- Three catalog reports: `customer-fund-tax-statement` (`{ customerId, taxYear }`, and a batch of `{ taxYear }`), `customer-fund-exit-notice`, made by an event, and `fund-tax-return-report` (`{ managedFundId, taxYear }`). No permission and no problem code is added.

**The fund update** ([features/fund-update.md](features/fund-update.md); accepted 2026-12-29, landed 2026-12-29):

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET | `/managed-funds/{id}/returns` | `managed-funds.read` | 200 item (`from`, `to`, both optional) |
| GET, PUT | `/managed-funds/{id}/fund-update-settings` | `managed-funds.read`; `managed-funds.manage` | 200 item, an empty record for a fund with none; 204 (the whole record, with `rowVersion` once there is one) |
| GET, POST | `/managed-funds/{id}/target-investment-mixes` | `managed-funds.read`; `managed-funds.manage` | 200 envelope; 201 `{ id }` (`{ rows }`, and `effectiveFrom` on every row but the first) |
| GET, PUT, DELETE | `/managed-funds/{id}/target-investment-mixes/{mixId}` | `managed-funds.read`; `managed-funds.manage` | 200 item; 204; 204 |
| GET | `/managed-funds/{id}/fund-updates`, `…/{quarterEnd}` | `managed-funds.read` | 200 envelope of quarter ends; 200 item, also of a quarter end that is not ready |
| POST | `/managed-funds/{id}/fund-updates/{quarterEnd}/release`, `…/withdraw` | `managed-funds.manage` | 204 (`{ executionId }`; `{ reason }`) |
| GET | `/dealing-funds/{managedFundId}/fund-updates` | `dealing-instructions.read` | 200 envelope of `{ quarterEnd, releasedAt }` |
| GET | `/dealing-funds/{managedFundId}/fund-updates/{quarterEnd}/download` | `dealing-instructions.read` | 200 `application/pdf` |

- A return and the figures of a quarter are worked out on the read. No route writes one, and nothing stores one.
- `{quarterEnd}` is a day as `yyyy-MM-dd`. A day that is no quarter end of the fund → 404.
- Items that exist gain fields: `targetInvestmentMix` and `latestFundUpdate` on a managed fund; `latestFundUpdate` on a fund that can be dealt in.
- One catalog report: `fund-update` (`{ managedFundId, quarterEnd }`), scope `Tenant`, by request only. No permission is added, and one problem code.

**The limits of a fund** ([features/fund-limits.md](features/fund-limits.md); accepted 2026-12-29, landed 2026-12-29):

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET | `/managed-funds/{id}/limit-checks` | `managed-funds.read` | 200 envelope, the latest day first (`from`, `to`, `outsideOnly`) |
| GET | `/managed-funds/{id}/limit-checks/{date}` | `managed-funds.read` | 200 item with its lines, and the investors at 5% or more |
| GET | `/managed-funds/{id}/limit-breaches` | `managed-funds.read` | 200 envelope, `Open` first (`status`, `group`, `source`, `assessed`, `from`, `to`) |
| POST | `/managed-funds/{id}/limit-breaches` | `managed-funds.manage` | 201 `{ id }` (`{ group, title, description, firstDay }`) |
| GET | `/managed-funds/{id}/limit-breaches/{breachId}` | `managed-funds.read` | 200 item with its assessments |
| POST | `/managed-funds/{id}/limit-breaches/{breachId}/end`, `…/withdraw` | `managed-funds.manage` | 204 (`{ lastDay, rowVersion }`; `{ reason, rowVersion }`), a recorded breach only |
| POST | `/managed-funds/{id}/limit-breaches/{breachId}/assessments` | `managed-funds.manage` | 201 `{ id }` |
| GET | `/managed-funds/{id}/pie-requirements` | `managed-funds.read` | 200 envelope of quarter ends, the latest first |
| PUT | `/managed-funds/{id}/tax-settings/last-day` | `managed-funds.manage` | 204 (`{ multiRatePieTo, rowVersion }`; `null` takes the day away) |

- A check is written by the valuation run and by no route. A breach that the platform measured is opened and ended by a check only.
- A row of a target investment mix gains `min` and `max`. A managed fund gains `limitsCheckedThrough`, `openLimitBreaches`, `unassessedLimitBreaches` and `multiRatePieTo`, and its item `pieRequirements`; the tax settings gain `multiRatePieTo`, `lastDayStatedBy`, `lastDayStatedAt` and `ended`; a valuation run gains three counts.
- One catalog report: `limit-breach-report` (`{ managedFundId, quarterEnd }`), scope `Tenant`, by request only. No permission is added, and one problem code.

**Read for people** ([features/valuation-history.md](features/valuation-history.md)):

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| GET | `/net-worth/funds-under-management?from=&to=` | `accounts.read` | 200 `{ reportingCurrency, from, to, days }`: one day per calendar day, oldest first, each `{ date, currencies, total, complete, accounts, incompleteAccounts, missingAccounts }` |
| GET | `/net-worth/funds-under-management/movement?from=&to=` | `accounts.read` | 200 `{ reportingCurrency, from, to, dayCount, start, end, amounts, currencies, byAdviser, largestFlows, days }`. Accepted 2026-12-10, landed 2026-12-10 ([features/funds-under-management-report.md](features/funds-under-management-report.md) R1–R21) |

- The scope is that of `GET /net-worth`: the firm, an Adviser's Customers now, a Customer's own accounts; a SystemAdmin must send `tenantId`. Custodial accounts of any status; External accounts are never counted.
- `to` defaults to the last final day and may not be after it; `from` defaults to `to` minus 89 days; at most 366 days. Not a date, `to` too late, `from` after `to`, or too long → 400 `errors.From` / `errors.To`. No paging.
- A currency line is `{ currency, total, status, fx, value }` with `status` `Folded`, `NoRate` or `StaleRate`: the fold into the Tenant's reporting currency at the stored rate of that day, with the age limit of a valuation; for a closed day of the Tenant, the rate row stored before the day was closed ([features/closed-day-market-data.md](features/closed-day-market-data.md) R7). A currency that is not folded, a missing account and an incomplete stored valuation make the day incomplete; never an error.
- `GET /net-worth` and `GET /users/customers/{id}/net-worth` carry a top-level `folded` `{ currency, total, complete, currencies }` with the same line shape, at today's rates. Each entry of `byCustomer`, `byAccountType` and `byCustodyMode` carries a `folded` of the same shape over its own `net` per currency, and each item of `topHoldings` a `folded` `{ status, fx, value }`; one rate row per currency serves the whole read. `topHoldings` is ranked by `folded.value` descending, the items that are not folded last (by `currency`, then `marketValue` descending), and holds at most 10 items. No share is sent ([features/net-worth-breakdown-fold.md](features/net-worth-breakdown-fold.md)).
- The Adviser Balances Report takes an optional `date` on a manual request (§7 reports; features/reports.md §9.2).
- The movement of funds under management (accepted 2026-12-10, landed 2026-12-10) has the scope of the series. `from` and `to` are both required days, at most 366, `to` not after the last final day; the period is kept as asked. `start` and `end` are the day before `from` and `to` as a day of the series, with `customers`; their `total` is given with `complete` `false` when the day is not complete. `amounts` is `{ moneyIn, moneyOut, netFlow, withholdingTax, advisoryFees, tradeFees, fees, income, foreignTax, gain, gainBeforeAdvisoryFees }` in the reporting currency, each leg at the value it has in the performance of its Customer; a transfer or a conversion between two accounts of the scope is in none; `gain` is `null` unless both ends are complete. `currencies` has one row per currency that adds up in that currency, with `internal`, what was exchanged from or into it. `byAdviser`, for a TenantAdmin and a SystemAdmin, is the same movement per Adviser, by the Adviser each Customer is assigned to at the read. `largestFlows` is `{ in, out, notValued }`, ten each. `days` is the series with `moneyIn`, `moneyOut`, `advisoryFees` and `contributed`. No percentage is given. All refusals are 400 with `errors.From` or `errors.To`.

### 7.19 Ledger replays

Field rules: [features/ledger-replay.md](features/ledger-replay.md) R1, R27–R39. Who reads: [features/tenant-admin-ledger-reads.md](features/tenant-admin-ledger-reads.md).

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| POST | `/ledger-replays` | `tenants.manage` | 200 result `{ tenantId, accountId, instrumentId, checked, unchanged, rebuilt, notRebuilt }` (`{ tenantId, accountId, instrumentId }`; runs at once) |
| GET | `/ledger-replays` | `ledger-replays.read` | 200 envelope of records, newest `replayedAt` first (`tenantId` required from a SystemAdmin and refused from a TenantAdmin; filters `accountId`, `instrumentId`) |
| GET | `/ledger-replays/{id}` | `ledger-replays.read` | 200 item: the record with its restated `legs` |

- The POST is a SystemAdmin's; a TenantAdmin → 403. The two reads are a SystemAdmin's and a TenantAdmin's. The routes are top-level, as `/valuation-runs` is: the POST names the Tenant in the body and a SystemAdmin's list in the query. `tenantId` missing or not a GUID → 400 `errors.TenantId`; an unknown Tenant → 404. A disabled Tenant is repaired and read by a SystemAdmin like any other.
- A TenantAdmin reads the records of the caller's Tenant and names none: `tenantId` on the list → 400 `errors.TenantId` (`tenantId cannot be set; the tenant is the caller's.`), also the caller's own. A record, an `accountId` or an `instrumentId` of another Tenant → 404. The items are the same for both readers, `ranBy` included.
- `accountId` or `instrumentId` not a GUID → 400 at its field; missing or not of that Tenant → 404. On the POST, `instrumentId` without `accountId` → 400 `errors.AccountId`.
- The POST answers 200 and not 201: a request makes no record, one or many. A holding with a walk fault, or whose left-out legs do not sum to 0, is in `notRebuilt`, never an error. A repeat changes nothing. No `Idempotency-Key`. The ledger check is the preview; there is no dry run.
- A record never changes; no route writes or deletes one. No problem code of its own.
- `cause` is `Repair`, `Entry` (a hand entry on an External account) or `Reversal` (a reverse of a Transaction with a security leg, by hand or by a flow, on either custody mode); `causeTransactionId` is the `PublicId` of the Transaction that caused the record, or `null` for a `Repair` ([features/backdated-entries.md](features/backdated-entries.md) R28, R30). `ranBy` is `null` on a record that a flow caused ([features/reverse-in-any-order.md](features/reverse-in-any-order.md) R20, R28). On a Custodial account a record with `cause` `Entry` and `ranBy` `null` was caused by a flow's Transaction booked on its outside date ([features/outside-date-booking.md](features/outside-date-booking.md) R23, R41).

### 7.20 Period close

Field rules: [features/period-close.md](features/period-close.md) R1, R8–R12, R29, R30; the floor on a reopening is [features/closed-day-valuations.md](features/closed-day-valuations.md) R15, R25.

| Method | Route | Policy | Success |
| --- | --- | --- | --- |
| POST | `/period-close/changes` | `period-close.manage` | 201 `{ id }` (`{ closedThrough, note }`) |
| GET | `/period-close/changes` | `period-close.manage` | 200 envelope of records, newest `changedAt` first |
| GET | `/period-close/changes/{id}` | `period-close.manage` | 200 item `{ id, kind, closedThroughBefore, closedThroughAfter, note, changedBy, changedAt }` |

- TenantAdmin only; a SystemAdmin → 403. The Tenant is the caller's; a body or a query that names `tenantId` → 400. Another Tenant's record → 404.
- `closedThrough` is a date `yyyy-MM-dd` or `null`. A later date is a close, an earlier one or `null` a reopening, which needs a `note`. The same value, a date after the last final day, or a reopening to before the stored-through date (the latest `valuedThrough` of the Tenant's External accounts) or to `null` while there is one → 400 `errors.ClosedThrough`. No `Idempotency-Key`: a repeat gets that 400. No problem code.
- A close on or after the next day to price of a managed fund of the Tenant that has a unit → 400 `errors.ClosedThrough`: a period is not closed past a day whose unit price is not settled. A reopening is never refused by this ([features/fund-units.md](features/fund-units.md) R39; accepted 2026-12-25, landed 2026-12-26).
- The Tenant item carries `closedThrough` (§7.3). The refusals on the create routes, the quote and reverse are in §7.7.

---

## 8. Explicitly out (until a later phase promotes them)


- `/auth/login`, `/auth/refresh`, `/auth/logout` on `webapi`
- Password grant
- A second OIDC client in Phase 1
- Currency write APIs, per-tenant currency allow-lists, FX
- `/holdings`, `/dashboard`
- Invitation, forgot-password, self-registration, MFA, external IdP
- Subdomain tenant resolution; Header-based SystemAdmin tenant switching
- Internal `int` ids in routes or JSON
- A catch-all `GET/POST /users`; fake children such as `/users/{id}/advisers`
- Putting `/tenants`, `/currencies`, or ledger routes under `/users`

Further ledger routes wait for their Feature Specs. The session stack and these conventions stay.

---

## 9. Still open in Phase 1

List page size is locked: tenants envelope (page 1 / size 20 / max 100), reused by people lists. `enabledOnly` is locked for currencies and people collections.

Locked in identity-auth: `AspNetUsers.UserName` = Domain `Users.PublicId`; uniform login failure; hosted login is Razor Pages at `/login`; access 15 minutes; refresh 14 days absolute; JWT claims `sub` / `email` / `role` / `tenant_id` / `tenant_code`.

---

## 10. Change log

One row per change. The text of each change is in git (`git log -p -- docs/api-design.md`); the last commit of the amendment form is the tag `docs-pre-consolidation`.

| Date | Change |
| --- | --- |
| 2026-09-11 – 09-14 | First draft: two HTTP surfaces, OpenIddict default paths, the `/users` namespace; identity-auth locks; currencies; §4.1 shared disabled error; people field rules; `GET /tenants/by-code/{code}` |
| 2026-09-20 – 09-25 | `/instruments` (§7.5); `isEnabled` → `isActive`; `/accounts` (§7.6); `/transactions` and `cashBalance` (§7.7) |
| 2026-10-11 – 10-26 | Security types and the item shape with `cash` + `security`; net worth; reports (§7.8) |
| 2026-11-02 | Portfolios |
| 2026-11-10 – 11-11 | Type-specific create routes (§7.7); internal transfers; FX conversions |
| 2026-11-13 – 11-16 | Per-request status check; §4.2 problem codes; UTC instants (§2); trade fees (§7.9); §3.1 role permission table; ledger write guards (§4) |
| 2026-11-17 – 11-19 | Account custody mode and custody modes (§7.6, §7.7); tenant custody modes (§7.3); External caller numbers (§7.7); grouping by custody mode (§7.8); simulator (§1, §3.1); transaction source and adjustments (§7.7) |
| 2026-11-20 – 11-21 | Client money accounts (§7.3, §7.6); statement lines and deposit matching (§7.17); nominated bank accounts and withdrawals (§6); bank returns; bank reconciliation (§7.8) |
| 2026-11-22 | Account closure (§7.6); interest (§7.10, §7.4); simulated instruments (§7.5); corporate actions (§7.11) |
| 2026-11-23 | Orders, trade settlements and rebalances (§7.12) |
| 2026-11-24 | Migration batches (§7.13); in-kind transfers (§7.14); dividends (§7.11) |
| 2026-11-25 | Adjustment requests (§7.15); `POST /transactions/adjustment` removed; price and FX rate history (§7.5, §7.16) |
| 2026-11-26 | The amendments were folded into §7. §1, §3 and §5 now describe the portal clients as [ADR 0016](adr/0016-bff-for-first-party-portals.md) and the BFF specs define them. §7.17 gathers the statement line notes. No rule changed |
| 2026-11-26 | Account valuation (§6, §7.6): `GET /accounts/{id}/valuation?date=` with `accounts.read`. No new permission or problem code |
| 2026-11-26 | Valuation run (§3.1, §6, §7.6, §7.18): `valuation-runs.read` and `valuation-runs.start`; `/valuation-runs`; `GET /accounts/{id}/valuations[/{date}]`; `valuedThrough` on the account item. No problem code |
| 2026-11-26 | Valuation history (§6, §7.18): `GET /net-worth/funds-under-management`; `folded` on the net-worth reads; `date` of the Adviser Balances Report. No permission or problem code |
| 2026-11-27 | Docs caught up with the code: §1 diagram shows the BFF between the browser and `webapi`; §2 CORS is none on `webapi`; §4 login failures are uniform (`Invalid login.`), no longer open; §7.8 the Customer's `reports.customer.create` and the Tenant pair; §4.2 `concurrent_modification` marked retired; §5 end session returns to `{bffOrigin}/` |
| 2026-11-27 | Income on External accounts (§7.7): `POST /transactions/dividend`; `taxes` on a hand `Interest`; `POST /transactions` refuses `Dividend`; a hand-entered dividend on the item. No permission or problem code |
| 2026-11-27 | Tax attributes of an Instrument (§6, §7.2, §7.5): `PUT /instruments/{id}/tax-attributes`; `issuerCountry` and `fifTreatments` on the instrument item; `GET /countries`. No permission or problem code |
| 2026-11-28 | Tax year events in NZD (§6, §7.4): `GET /users/customers/{customerId}/tax-years/{taxYear}` under `accounts.read`. No permission or problem code |
| 2026-11-28 | Cost in NZD and the threshold test (§6, §7.4): `threshold`, `holdings[].cost` and `holdings[].events[].cost` on the tax year item. No route, permission or problem code |
| 2026-11-28 | FIF income (§6, §7.4): `fifIncome` and `holdings[].fifIncome` on the tax year item. No route, permission or problem code |
| 2026-11-28 | FIF report (§7.8): the report `customer-fif`, its parameters `{ customerId, taxYear }` and its 400 cases; manual only. No route, permission or problem code |
| 2026-11-28 | Tax year income summary (§7.4, §7.8): the fields `interest` and `income` of the tax year read; the report `customer-income-summary`, its parameters `{ customerId, taxYear }` and its 400 cases; manual only; not refused for `Overseas`. No route, permission or problem code |
| 2026-11-29 | Ledger check (§6, §7.3): `GET /tenants/{tenantId}/ledger-check`, `tenants.manage`, optional `accountId`. No permission or problem code |
| 2026-11-29 | Ledger replays (§6, §7.19): `POST /ledger-replays` (a ledger repair, 200 result), `GET /ledger-replays?tenantId=` and `GET /ledger-replays/{id}`, `tenants.manage`. The security part of a Transaction shows the restated cost of a releasing leg. No permission or problem code |
| 2026-11-29 | Backdated entries (§4, §7.7, §7.19): every hand entry on an External account gets an entry check at its own place, refused with a 400 and no problem code; one with a security leg, and a hand reverse there, ends with a ledger replay. The Transaction item gains `security[].restated` and `ledgerReplay`; the ledger replay item gains `causeTransactionId` and the causes `Entry` and `Reversal`. No route, permission or problem code |
| 2026-11-29 | Reverse in any order (§4, §7.7, §7.19): the rule that only the latest security activity is reversed is replaced by the reverse check, refused with a 400 and no problem code; every reverse with a security leg ends with a ledger replay, on both custody modes; `ranBy` of a ledger replay record is `null` when a flow caused it. No route, permission or problem code |
| 2026-11-30 | Cost on a past day (§7.6, §7.18): `costStatus`, `cost`, `costCurrency`, `averageCost` and `unrealisedGain` on a holding of `GET /accounts/{id}/valuation` and of `GET /accounts/{id}/valuations/{date}`. No route, permission or problem code |
| 2026-11-30 | Period close (§3.1, §6, §7.3, §7.7, §7.20): `period-close.manage` (TenantAdmin); `POST /period-close/changes` (201 `{ id }`), `GET /period-close/changes` and `GET /period-close/changes/{id}`; `closedThrough` on the Tenant item; a `bookedAt` in the closed period → 400 `errors.BookedAt` on the four create routes and the quote, and a reverse of a Transaction booked there → 400, no problem code. See [features/period-close.md](features/period-close.md) |
| 2026-11-30 | Stored valuations of closed days (§7.6, §7.18, §7.20): the valuation run stores the closed days of External accounts; `GET /accounts/{id}/valuations[/{date}]` and `valuedThrough` answer for an External account; a reopening to before the stored-through date, or to `null` while there is one, → 400 `errors.ClosedThrough` on `POST /period-close/changes` ([features/closed-day-valuations.md](features/closed-day-valuations.md)). No route, permission, body or problem code |
| 2026-11-30 | Booking on the outside date (§4, §7.7, §7.19): the `bookedAt` of a deposit, a payout, a fill and an in-kind transfer on a Custodial account can be the last instant of its outside date; a ledger replay record can have `cause` `Entry` with `ranBy` `null`; `accruedInterest` and `interestAccruedThrough` follow the daily job two days behind ([features/outside-date-booking.md](features/outside-date-booking.md)). No route, permission, body or problem code |
| 2026-11-30 | Closed tax year (§7.4, §7.8): `closed` and `closedThrough` on the item of `GET /users/customers/{customerId}/tax-years/{taxYear}`; the PDFs of `customer-fif` and `customer-income-summary` gain a header line about the close date and a second form of the statement about a later run ([features/closed-tax-year.md](features/closed-tax-year.md)). No route, permission or problem code |
| 2026-11-30 | TenantAdmin ledger reads (§3, §3.1, §6, §7.3, §7.19): `ledger-check.read` and `ledger-replays.read` (SystemAdmin and TenantAdmin); `GET /tenants/{tenantId}/ledger-check`, `GET /ledger-replays` and `GET /ledger-replays/{id}` take them, and a TenantAdmin reads the caller's own Tenant, with no `tenantId` on the records; `POST /ledger-replays` stays `tenants.manage` ([features/tenant-admin-ledger-reads.md](features/tenant-admin-ledger-reads.md)). No route, body or problem code |
| 2026-12-01 | Prices and rates of a closed day (§7.4, §7.6, §7.16, §7.18): the valuation read, the tax year read and the funds under management series read a closed day with the price and rate rows stored before it was closed; the statement of a closed tax year on the two tax PDFs no longer names a price or a rate; the two list routes are unchanged ([features/closed-day-market-data.md](features/closed-day-market-data.md)). No route, field, permission or problem code |
| 2026-12-01 | A held broken trade tried again (§6, §7.12): `POST /orders/{id}/fills/{fillId}/retry-break` under `transactions.adjust`, 204; refusals are 400 `errors.Status` ([features/broken-trade-retry.md](features/broken-trade-retry.md)). No field, permission or problem code |
| 2026-12-01 | Advisory fee accrual (§3.1, §4.2, §6, §7.6, §7.9): `advisory-fee-runs.read` and `advisory-fee-runs.start`; `/fees/advisory-schedules` with a preview; `/fees/advisory-runs`; `GET /accounts/{accountId}/advisory-fee-accruals` and `…/advisory-fee-schedule`; `accruedAdvisoryFee` and `advisoryFeeAccruedThrough` on the account item; problem code `advisory_fee_schedule_in_effect` ([features/advisory-fee-accrual.md](features/advisory-fee-accrual.md)) |
| 2026-12-02 | Advisory fee collection (§3.1, §6, §7.6, §7.9): `advisory-fee-charges.waive`; `GET /accounts/{accountId}/advisory-fee-charges`, `…/{id}` and `POST …/{id}/waive`; `unpaidAdvisoryFee` on the account item and the cash balance, the new `availableCash`, the filter `hasUnpaidAdvisoryFee`; the type `Fee`, `advisoryFee` and `fee.chargeId` on the Transaction item; the run item's `billingDate`, counts and totals; the cash invariant counts the unpaid advisory fee ([features/advisory-fee-collection.md](features/advisory-fee-collection.md)) |
| 2026-12-02 | Advisory fee at account closure (§7.6, §7.9): `waiveAdvisoryFee` on `POST /accounts/{accountId}/closures`, 400 `errors.AccountId` when the cash does not cover the advisory fee and 403 for `waiveAdvisoryFee` without `advisory-fee-charges.waive`, no longer 400 for an unpaid fee; `advisoryFeeCollected` and `advisoryFeeWaived` on the closure item; `billable` on the accrual row; the run trigger `AccountClosure` and `accountId` on the run item ([features/advisory-fee-at-closure.md](features/advisory-fee-at-closure.md)) |
| 2026-12-03 | Fold of the net-worth breakdowns (§6, §7.18): `folded` on each entry of `byCustomer`, `byAccountType` and `byCustodyMode` and on each item of `topHoldings` of the two net-worth reads; `topHoldings` ranked by its value in the reporting currency and cut to 10 ([features/net-worth-breakdown-fold.md](features/net-worth-breakdown-fold.md)). No route, parameter, permission or problem code |
| 2026-12-03 | Accounts list filters (§6, §7.6): `customerName` on the account item of `GET /accounts` and `GET /accounts/{id}`; the `status` filter (`Open` / `Closed`, 400 `errors.Status`); `search` also matches the Customer's name; the complete order of the list ([features/accounts-list-filters.md](features/accounts-list-filters.md)) |
| 2026-12-04 | Runs and schedules of one Customer (§7.8): an optional `customerId` on `GET /reports/executions` and `GET /reports/schedules` (reports R18, with [adviser-portal/adviser-portal-page-structure.md](adviser-portal/adviser-portal-page-structure.md)) |
| 2026-12-04 | Names beside the ids (§2, §7.7, §7.8, portfolios): `accountName`, `customerName`, `symbol` and `instrumentName` on the legs of the Transaction item; `symbol` and `name` on a portfolio line; `reportName` on a report execution and a report schedule ([fixes/names-not-ids.md](fixes/names-not-ids.md)). No route, parameter, permission or problem code |
| 2026-12-05 | Account performance (§6, §7.6): `GET /accounts/{id}/performance` with `accounts.read`. No new permission or problem code ([features/account-performance.md](features/account-performance.md)) |
| 2026-12-05 | Customer performance (§6, §7.4): `GET /users/customers/{id}/performance` with `accounts.read`. No new permission or problem code ([features/customer-performance.md](features/customer-performance.md)) |
| 2026-12-06 | Performance report (§7.4, §7.6, §7.8): `months` and `days[].contributed` on the two performance reads; the report `customer-performance`, its parameters `{ customerId, from?, to? }` and its 400 cases; manual only. No route, permission or problem code ([features/performance-report.md](features/performance-report.md)) |
| 2026-12-06 | Transaction create routes (§6, §7.7): a create route per type under `/transactions` for the 13 types `POST /transactions` took (`transfer-in`, `transfer-out`, `interest`, `buy`, `sell`, `stock-in`, `stock-out`, `split`, `bonus`, `scrip`, `opening`, `opening-holdings`, `close-out`), each with a flat body and no `type`, `Idempotency-Key` and `Location` on the 201; a positive `amount` on `transfer-out` and `close-out`; a Custodial account refused at `errors.AccountId`; a body member a route does not have → 400; `POST /transactions` removed (405). No permission or problem code ([features/transaction-create-routes.md](features/transaction-create-routes.md)) |
| 2026-12-08 | A period in a report schedule (§7.8): `parameters.period` on a schedule of `customer-transactions`, `customer-performance` and `adviser-balances`; the Performance Report can be scheduled; a scheduled execution holds dates; `to` of the Customer Transactions Report is its last day. Accepted, not landed. No route, permission or problem code ([features/report-schedule-period.md](features/report-schedule-period.md)) |
| 2026-12-08 | Customer statement (§7.3, §7.4, §7.6, §7.8): the report `customer-statement`, its parameters `{ customerId, from, to }`, its schedule by a schedule period and its 400 cases; `amounts.fees` on the two performance reads; `firmDetails` on the Tenant item and on `POST /tenants` and `PUT /tenants/{id}`. Accepted, not landed. No route, permission or problem code ([features/customer-statement.md](features/customer-statement.md)) |
| 2026-12-08 | Report batches (§7.4, §7.8): `POST /reports/batches`, the three reads and the retry, for a TenantAdmin; `everyCustomer` on a schedule and on a report item; the automatic reports of a Customer under `/users/customers/{id}/automatic-reports`. Accepted, not landed. No permission or problem code ([features/report-batches.md](features/report-batches.md)) |
| 2026-12-09 | Trade confirmation (§7.7, §7.8, §7.12): the report `customer-trade-confirmation`, made by an event only; `triggerKind` on `GET /reports/executions`, which leaves an execution made by an event off without it; `POST /reports/executions/{id}/retry` for a TenantAdmin; `documents` on a fill item and on `execution` of a transaction item; a report made by an event among the automatic reports of a Customer. Accepted, not landed ([features/trade-confirmation.md](features/trade-confirmation.md)) |
| 2026-12-10 | Funds under management report (§6, §7.8, §7.18): `GET /net-worth/funds-under-management/movement`, the movement of funds under management, with the scope of the series; the report `funds-under-management`, scope `Tenant`, its parameters `{ from, to }`, its schedule by a schedule period and its 400 cases. No permission or problem code. Accepted, not landed ([features/funds-under-management-report.md](features/funds-under-management-report.md)) |
| 2026-12-10 | Fee income report (§3.1, §6, §7.8, §7.9): `GET /fees/income`, fee income, with `fees.read`; the report `fee-income`, scope `Tenant`, its parameters `{ from, to }`, its schedule by a schedule period and its 400 cases. No permission or problem code. Accepted, not landed ([features/fee-income-report.md](features/fee-income-report.md)) |
| 2026-12-11 | Custodian reconciliation report (§7.8): the report `custodian-reconciliation`, scope `Tenant`, its parameters `{ safekeepingAccountId, reconciliationId? }`, its schedule with no run and its 400 and 404 cases. No route, permission or problem code. Accepted, not landed ([features/custodian-reconciliation-report.md](features/custodian-reconciliation-report.md)) |
| 2026-12-12 | Due diligence record (§6, §7.4): `GET` / `PUT /users/customers/{customerId}/due-diligence` and `GET /users/me/due-diligence`. Accepted, not landed. No permission or problem code ([features/due-diligence-records.md](features/due-diligence-records.md)) |
| 2026-12-13 | Evidence of identity (§4, §4.2, §6, §7.4): ten routes under `/users/customers/{customerId}/due-diligence`; `unverified` on the two reads of the due diligence record and `documents` on the Customer's own; 413 and 415 on an upload; the problem codes `document_upload_off`, `document_in_evidence` and `document_copy_unavailable`. Accepted, not landed. No permission ([features/due-diligence-evidence.md](features/due-diligence-evidence.md)) |
| 2026-12-14 | Evidence of identity landed ([features/due-diligence-evidence.md](features/due-diligence-evidence.md)): the routes, the cases of 413 and 415 and the three `document_` codes say so. The list of the reads of a document is paged with `page` and `pageSize` as the other lists. No rule changed |
| 2026-12-14 | Due diligence decision (§3.1, §4.2, §6, §7.3, §7.4, §7.6): six actions and two reads under `/users/customers/{customerId}/due-diligence`, three routes under `…/restrictions`, `dueDiligence` and `restricted` on the Customer item and list with two filters, `riskRatings` on the tenant item, the gate and the restriction on opening and reopening a Custodial account; the permissions `due-diligence.approve` and `customers.restrict`; the problem codes `due_diligence_not_ready`, `due_diligence_not_approved` and `customer_restricted`. Accepted, not landed ([features/due-diligence-decision.md](features/due-diligence-decision.md)) |
| 2026-12-14 | Due diligence decision landed ([features/due-diligence-decision.md](features/due-diligence-decision.md)): the permissions, the three codes, the routes and the items say so. The list of submissions is paged with `page` and `pageSize` as the other lists. For a caller without `due-diligence.approve` the `note`, `riskRating` and `riskRatingReason` of an approval are left out of the decision; for a caller with it they are present, `null` where a decline has none. No rule changed |
| 2026-12-14 | Due diligence pages of the Adviser Portal ([adviser-portal/adviser-portal-due-diligence.md](adviser-portal/adviser-portal-due-diligence.md), "Server part"): `GET /users/customers` takes `dueDiligenceSubmissionStatus` (§7.4; due-diligence-decision R48). Accepted, not landed |
| 2026-12-14 | Due diligence pages of the Adviser Portal landed ([adviser-portal/adviser-portal-due-diligence.md](adviser-portal/adviser-portal-due-diligence.md)): the filter `dueDiligenceSubmissionStatus` of `GET /users/customers` (§7.4) says so. No rule changed |
| 2026-12-14 | Enhanced due diligence (§3.1, §7.3, §7.4): the permission `due-diligence.approve-enhanced`; `relationship.sourceOfWealth`, `enhanced`, `level` and `indicators` on the due diligence record; seven more document types and `group`; three more names in `verifies`; `level` `Enhanced` on an approval; `requiresEnhanced` on each risk rating of the tenant item. No route and no problem code. Accepted, not landed ([features/due-diligence-enhanced.md](features/due-diligence-enhanced.md)) |
| 2026-12-14 | Enhanced due diligence landed ([features/due-diligence-enhanced.md](features/due-diligence-enhanced.md)): as §3.1, §7.3 and §7.4 say. `requiresEnhanced` `null` reads as left out; the order of the checks of an approval is written in §7.4 |
| 2026-12-14 | Screening (§3.1, §4.2, §6, §7.3, §7.4): the permission `due-diligence.screen`; the code `due_diligence_not_screened`; four routes for screenings and four actions on a hit under `/users/customers/{customerId}/due-diligence`, `GET /screening-hits` and `GET /screening-connections`; `screening` on the staff read of the due diligence record and on the tenant item; two more indicators and `screened` on a decision; one more case of `errors.Level` on an approval. Accepted, not landed ([features/due-diligence-screening.md](features/due-diligence-screening.md)) |
| 2026-12-15 | Screening landed ([features/due-diligence-screening.md](features/due-diligence-screening.md)): as §3.1, §4.2, §6, §7.3 and §7.4 say. The messages the rules do not spell out are in the spec's "Found while building"; `screened`, `hitsToDecide` and `matches` are left out of `screening` for a caller who does not hold `due-diligence.screen`, as a rating is. No rule changed |
| 2026-12-15 | Review reasons (§6, §7.3, §7.4): six routes under `/users/customers/{customerId}/due-diligence/review` and `GET /review-reasons`; `review` on the staff read of the due diligence record, `answers` on one submission, `reviewDue` on the Customer item with a filter; `review` on the tenant item and `reviewMonths` on each risk rating. No permission and no problem code. Accepted, not landed ([features/due-diligence-review.md](features/due-diligence-review.md)) |
| 2026-12-15 | Review reasons landed ([features/due-diligence-review.md](features/due-diligence-review.md)): as §6, §7.3 and §7.4 say. The messages the rules do not spell out are in the spec's "Found while building"; `nextReviewOn` on the review reads and the `note` of a no-update decision are left out for a caller who does not hold `due-diligence.approve`, as a rating is. No rule changed |
| 2026-12-15 | Companies, trusts and related parties (§6, §7.4): no new route. The kinds `Company` and `Trust`, several parties, `entity`, the fields of a related party and `riskMitigated` on the write and the reads of the due diligence record; five document types; `Structure` and `Authority` on a verification; `former` on the evidence read; `rwtRates` on the tax profile and the rates of a company; no FIF report for a company or a trust. No permission and no problem code. Accepted, not landed ([features/due-diligence-entities.md](features/due-diligence-entities.md)) |
| 2026-12-15 | Companies, trusts and related parties landed ([features/due-diligence-entities.md](features/due-diligence-entities.md)): as §6 and §7.4 say. The messages the rules do not spell out are in the spec's "Found while building". No rule changed |
| 2026-12-16 | Identity checks (§4.2, §6, §7.3, §7.4): three routes under `/users/customers/{customerId}/due-diligence` and `GET /identity-check-connections`; `identityChecks` and `link` on a verification; `identityCheckProvider`, `identityChecks` and `linkOpen` on the evidence read, and `linkOpen` on the staff read of the due diligence record; `identityChecks` on the tenant item; `document_in_evidence` also while a pending check names the document. No permission and no problem code. Accepted, not landed ([features/due-diligence-identity-checks.md](features/due-diligence-identity-checks.md)) |
| 2026-12-16 | Identity checks landed ([features/due-diligence-identity-checks.md](features/due-diligence-identity-checks.md)): as §4.2, §6, §7.3 and §7.4 say. The messages the rules do not spell out are in the spec's "Found while building"; the submissions read keeps the ids of the verifications a submission rests on, so a verification's `identityChecks` and `link` are on the evidence read |
| 2026-12-16 | Account monitoring (§3.1, §6, §7.3, §7.4): the permissions `monitoring-alerts.manage` and `suspicion-records.manage` (TenantAdmin); the resources `/monitoring-alerts` and `/suspicion-records`; `GET /users/customers/{customerId}/account-activity`; `monitoring` on the Tenant; the kind `MonitoringAlert` of a review reason. No problem code. [features/account-monitoring.md](features/account-monitoring.md) (accepted 2026-12-16, landed 2026-12-17) |
| 2026-12-16 | Account monitoring landed ([features/account-monitoring.md](features/account-monitoring.md)): as §3.1, §6, §7.3 and §7.4 say. The messages the rules do not spell out are in the spec's "Found while building"; a closing that names an alert of another Tenant is 400 `errors.Alerts`, as R21 says. No rule changed |
| 2026-12-16 | The due diligence file and the register (§3.1, §4.2, §6, §7.3, §7.4, §7.6, §7.8): the permission `due-diligence.file` (TenantAdmin); the routes of an end of a business relationship and of a due diligence file under `/users/customers`; `relationship` on the Customer item; the problem code `business_relationship_ended` on opening and reopening an account; `recordKeeping` on the Tenant; the report `due-diligence-register`. [features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md) (accepted 2026-12-16, landed 2026-12-17) |
| 2026-12-17 | The due diligence file and the register landed ([features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md)): as §3.1, §4.2, §6, §7.3, §7.4, §7.6 and §7.8 say. The messages the rules do not spell out are in the spec: `Note is required and must be at most 1000 characters.` and `Copies must be true or false.`; `copies` of `null` is `false` |
| 2026-12-17 | The compliance role (§1, §3, §3.1, §6, §7.1, §7.3, §7.4, §7.8): a sixth role `ComplianceOfficer` on the client `adviser-portal`, with a column in the role table; three permissions, `compliance-officers.manage` (SystemAdmin), `due-diligence.manage` (ComplianceOfficer) and `due-diligence.register`; the eight compliance permissions, which a TenantAdmin holds unless the Tenant reserves compliance; the people routes `/users/compliance-officers`; `compliancePermissions` on `GET /users/me`; `compliance` on the tenant item; a third name on the routes that read a Customer and prepare a due diligence record; the permission of the Due Diligence Register ([features/compliance-role.md](features/compliance-role.md)). Accepted, landed 2026-12-17 |
| 2026-12-17 | The compliance role landed ([features/compliance-role.md](features/compliance-role.md)): as §1, §3, §3.1, §6, §7.1, §7.3, §7.4 and §7.8 say. `compliancePermissions` is left out of `GET /users/me` (a JSON null is not written) for a role outside the allow-list of `adviser-portal`. An execution and a schedule of the Due Diligence Register answer 404 to a caller of the Tenant without `due-diligence.register`, on a read, a download, a change and a disable; a caller without the permission of any other report still gets 403. The detail of `customer_restricted` ends `The firm can lift the restriction.` No other rule changed |
| 2026-12-17 | Due diligence done by someone else (§3.1, §6, §7.4): a ninth compliance permission, `reliance-arrangements.manage`; the resource `/reliance-arrangements`; the method `Reliance` of a verification with `relianceArrangement`, the two routes of its verification records, `reliance` on a verification and `reliedOn` and `relianceRecordsAwaited` on a party; a ninth kind of review reason, `RelianceEnded`; the reliance file, `POST …/due-diligence/reliance-file`, and `form`, `arrangement` and `requestedOn` on a row of a file made. No problem code ([features/due-diligence-reliance.md](features/due-diligence-reliance.md)). Accepted, not landed |
| 2026-12-17 | Due diligence done by someone else landed ([features/due-diligence-reliance.md](features/due-diligence-reliance.md)): as §3.1, §6 and §7.4 say. The messages the rules do not spell out are in the spec, §11 "Found while building". The party entry of the page of one submission does not gain `reliedOn` or `relianceRecordsAwaited`: R33 gives them to the staff read and the evidence read, and the submission page returns the ids of `restsOn` as before |
| 2026-12-18 | Companies, trusts and related parties (§7.4): `name` on a former party of the evidence read, by the server part of [adviser-portal/adviser-portal-due-diligence-entities.md](adviser-portal/adviser-portal-due-diligence-entities.md). Accepted, not landed |
| 2026-12-18 | The name of a former party on the evidence read landed ([adviser-portal/adviser-portal-due-diligence-entities.md](adviser-portal/adviser-portal-due-diligence-entities.md)); it is left out when the party has none. No other rule changed |
| 2026-12-22 | Fact find (§3.1, §6, §7.4): `GET` / `PUT /users/customers/{customerId}/fact-find` and `GET /users/me/fact-find`; `due-diligence.manage` is a third name on the staff read. Accepted, not landed. No permission or problem code ([features/fact-finds.md](features/fact-finds.md)) |
| 2026-12-22 | The fact find landed ([features/fact-finds.md](features/fact-finds.md)): as §3.1, §6 and §7.4 say. The messages the rules do not spell out are named in the spec, §11 "Found while building" |
| 2026-12-22 | Risk profile (§3.1, §6, §7.3, §7.4): the risk questionnaire of a Tenant, `GET` / `PUT /tenants/{tenantId}/risk-questionnaire`, a version by its number and `POST …/preview`; the risk profile of a Customer, `GET /users/customers/{customerId}/risk-profile` with the record, the read and the withdrawal of an assessment, and `GET /users/me/risk-profile` with one assessment. `due-diligence.manage` is a name on the four staff reads. Accepted, not landed. No permission or problem code ([features/risk-profiles.md](features/risk-profiles.md)) |
| 2026-12-22 | The risk profile landed ([features/risk-profiles.md](features/risk-profiles.md)): as §3.1, §6, §7.3 and §7.4 say. The messages the rules do not give are in its §11. No route, permission or problem code beyond them |
| 2026-12-23 | What a portfolio is for (§3.1, §6, §7.5, §7.6): `PUT /instruments/{id}/asset-categories` with `assetCategories` and `assetCategoryNote` on the instrument item; `PUT /portfolios/{id}/purpose`, the purpose on `POST /portfolios`, and the purpose, `purposeStatedAt` and `assetMix` on the portfolio item. Accepted, not landed. No permission or problem code ([features/portfolio-purpose.md](features/portfolio-purpose.md)) |
| 2026-12-23 | What a portfolio is for landed ([features/portfolio-purpose.md](features/portfolio-purpose.md)): as §3.1, §6, §7.5 and §7.6 say. The messages the rules do not give are in its §11. No route, permission or problem code beyond them |
| 2026-12-23 | Advice records (§3.1, §6, §7.3, §7.4): two permissions, `advice.read` (TenantAdmin, Adviser, ComplianceOfficer) and `advice.manage` (TenantAdmin, Adviser); eight routes under `/users/customers/{customerId}/advice-records`, `GET /advice-records`, `GET /users/me/advice-records` with one record, and a version of a fact find by its number on a staff route and on the Customer's own. The routes of the fact find and the risk profile take the two names in the place of the three Customer names, and `due-diligence.manage` leaves five reads; no role gains or loses a route. Accepted, not landed. No problem code ([features/advice-records.md](features/advice-records.md)) |
| 2026-12-23 | An assignment that follows advice (§3.1, §4.2, §6, §7.3, §7.6, §7.12): `recommendationId` and `adviceNote` on the assign; `POST /accounts/{id}/portfolio/advice` and `GET /accounts/{id}/portfolio/assignments`; `advice`, `assignmentId` and `assignedAt` on the read of an account's portfolio; `advice` on the tenant item; the problem code `advice_required`; `adviceRecordId` on the place of an order and `adviceRecord` on its item. No permission. Accepted, not landed ([features/advice-assignments.md](features/advice-assignments.md)) |
| 2026-12-23 | An assignment that follows advice (§7.6): a Customer reads a short `advice` on `GET /accounts/{id}/portfolio` of an own account, the name of the portfolio and the advice record it follows, only for a link that reads `Follows`. Accepted, not landed ([features/advice-assignments.md](features/advice-assignments.md) R20) |
| 2026-12-23 | Advice records landed ([features/advice-records.md](features/advice-records.md)): as §3.1, §6, §7.3 and §7.4 say. The messages the rules do not give, and the envelope of the Customer's own list, are in its §11. No route, permission or problem code beyond them |
| 2026-12-23 | An assignment that follows advice landed ([features/advice-assignments.md](features/advice-assignments.md)): as §3.1, §4.2, §6, §7.3, §7.6 and §7.12 say. A caller without `advice.read` who is no Customer, a SystemAdmin, gets the portfolio read with no `advice`, and the history with neither `advice` nor `adviceLines`. No route, permission or problem code beyond them |
| 2026-12-23 | Disclosure for advice (§3.1, §4.2, §6, §7.3, §7.4): the sub-resource `/tenants/{tenantId}/disclosure-statement`; the adviser statement under `/users/advisers/{id}` and `GET /users/me/adviser-statement`; the disclosure lines of a Customer under `/users/customers/{customerId}/disclosures`, and the Customer's own two reads; `disclosure` on the tenant item; `disclosure` on the item and the lists of an advice record, with a filter; the problem code `disclosure_required` on the give. Fourteen routes and no permission. Accepted, not landed ([features/advice-disclosure.md](features/advice-disclosure.md)) |
| 2026-12-23 | The advice document (§3.1, §6, §7.4, §7.8): the report `customer-advice-document`, made by an event only and for every Customer, with `advice.read` on the report routes; `POST /users/customers/{customerId}/advice-records/{adviceRecordId}/document` and `GET /users/me/advice-records/{adviceRecordId}/document`; `document` on the items and the lists of an advice record. Two routes; no permission and no problem code. Accepted, not landed ([features/advice-document.md](features/advice-document.md)) |
| 2026-12-23 | Disclosure for advice landed ([features/advice-disclosure.md](features/advice-disclosure.md)): as §3.1, §4.2, §6, §7.3 and §7.4 say. No route, permission or problem code beyond them |
| 2026-12-23 | The advice document landed ([features/advice-document.md](features/advice-document.md)): as §3.1, §6, §7.4 and §7.8 say. No route, permission or problem code beyond them |
| 2026-12-23 | Goal projections (§3.1, §6, §7.3, §7.4): the sub-resource `/tenants/{tenantId}/projection-assumptions`; `POST /users/customers/{customerId}/goal-projections/preview`; `projections` on the document and the items of an advice record, and `errors.Projections` on its writes and its give. Four routes; no permission and no problem code. Accepted, not landed ([features/goal-projections.md](features/goal-projections.md)) |
| 2026-12-23 | Goal projections landed (§3.1, §6, §7.3, §7.4; [features/goal-projections.md](features/goal-projections.md)) as written |
| 2026-12-24 | Review of advice (§3.1, §6, §7.3, §7.4): the routes under `/users/customers/{customerId}/advice-review`; `GET /advice-review-reasons`; `adviceReview` on the Tenant. Seven routes; no permission and no problem code. Accepted, not landed ([features/advice-review.md](features/advice-review.md)) |
| 2026-12-24 | Review of advice landed (§3.1, §6, §7.3, §7.4; [features/advice-review.md](features/advice-review.md)) as written |
| 2026-12-24 | §7.4: a no-new-advice decision that names an `AdviceNotInForce` which still holds → 400 `errors.Reasons` ([features/advice-review.md](features/advice-review.md) R29) |
| 2026-12-24 | §7.4: the withdrawal of an advice record that a later given one replaces → 400 `errors.Status` ([features/advice-records.md](features/advice-records.md) R35) |
| 2026-12-24 | §7.4: the give of an advice record takes an optional `adviserId`, the Adviser who gave the advice ([features/advice-records.md](features/advice-records.md) R25). No route, permission or problem code. Accepted and landed |
| 2026-12-24 | §7.4: a recommendation for a new account serves one account at a time, and the two refusals of one have a sentence of their own ([features/advice-assignments.md](features/advice-assignments.md) R6, R7). An assessment is recorded on an earlier version of the questionnaire for answers of its time, and the preview takes any version of the Tenant ([features/risk-profiles.md](features/risk-profiles.md) R19, R21). No route, permission or problem code |
| 2026-12-25 | §7.4: the give of an advice record asks for a `departureReason` for `NotStated` too, and the portfolio of a recommendation carries `purposeStatedBy`, not on the Customer's read ([features/advice-records.md](features/advice-records.md) R23, R27, R40). §7.6: `purposeStatedBy` on the portfolio item ([features/portfolio-purpose.md](features/portfolio-purpose.md) R20, R26). No route, permission or problem code. Accepted and landed |
| 2026-12-25 | Managed funds (§3.1, §6, §7.3, §7.6, §7.12, §7.14, §7.17): two permissions, `managed-funds.read` (SystemAdmin, TenantAdmin, ComplianceOfficer) and `managed-funds.manage` (TenantAdmin); the routes under `/managed-funds`; the fund bank accounts and the fund safekeeping accounts under `/tenants/{tenantId}/managed-funds/{fundId}` (`tenants.manage`); an Account belongs to a Customer or to a managed fund, with `managedFundId` and `managedFundName` on the item and the filter `managedFundId` on `GET /accounts`; `fundBankAccountId` and `fundSafekeepingAccountId` name a fund's record on the statement lines, the trade settlements and the two reconciliations. Accepted and landed. No problem code ([features/managed-funds.md](features/managed-funds.md)) |
| 2026-12-25 | Fund valuation (§6, §7.18): `GET /managed-funds/{id}/valuations` and `GET /managed-funds/{id}/valuations/{date}` (`managed-funds.read`); `valuedThrough` on the managed fund item; five counts more on the valuation run item, for the second step of a run that values each managed fund. Accepted, landed 2026-12-26. No permission and no problem code ([features/fund-valuation.md](features/fund-valuation.md)) |
| 2026-12-25 | Fund units (§4.2, §6, §7.3, §7.5, §7.18, §7.20): the routes of the unit of a managed fund under `/managed-funds/{id}` (`unit`, `unit-pricing-settings`, `unit-prices` with the five decisions on a held price, `unit-register`), with `managed-funds.read` and `managed-funds.manage`; the problem code `unit_pricing_settings_in_effect`; `unit` on the managed fund item; `managedFundId` and `managedFundName` on the Instrument item, and what a unit Instrument refuses; three counts more on the valuation run item; `unitRegisters` on the ledger check item; a close date is not past an unsettled unit price. No permission. Accepted, landed 2026-12-26 ([features/fund-units.md](features/fund-units.md)) |
| 2026-12-26 | Fund dealing (§3.1, §6, §7.18): two permissions, `dealing-instructions.read` (TenantAdmin, Adviser, ComplianceOfficer, Customer) and `dealing-instructions.place` (TenantAdmin, Adviser); the routes `/dealing-instructions` and `/dealing-funds`; the dealing settlements of a managed fund with `pay`; fields more on items that exist. No problem code. Accepted, landed 2026-12-26 ([features/fund-dealing.md](features/fund-dealing.md)) |
| 2026-12-26 | Fund charges (§4.2, §6, §7.9, §7.18): the routes of the management fee rate, the expenses, the accruals and the payments of a managed fund under `/managed-funds/{id}`; the firm bank accounts under `/tenants/{tenantId}`; the problem code `management_fee_rate_in_effect`; the management fee of the funds in `GET /fees/income`; fields more on items that exist. No permission. Accepted, landed 2026-12-26 ([features/fund-charges.md](features/fund-charges.md)) |
| 2026-12-27 | Pricing errors (§6, §7.18): the price checks and the pricing errors of a managed fund under `/managed-funds/{id}`, with `managed-funds.read` and `managed-funds.manage`; two catalog reports; fields more on items that exist. No permission and no problem code. Accepted, landed 2026-12-27 ([features/fund-pricing-errors.md](features/fund-pricing-errors.md)) |
| 2026-12-27 | The income of a managed fund (§4.2, §6, §7.18): the tax settings of a fund and its income of each day under `/managed-funds/{id}`, with `managed-funds.read` and `managed-funds.manage`; the problem code `fund_tax_settings_in_effect`; fields more on items that exist. No permission. Accepted 2026-12-27, landed 2026-12-28 ([features/fund-income.md](features/fund-income.md)) |
| 2026-12-28 | The tax of the unit holders of a managed fund (§6, §7.18): the investor rate notices of a tax profile; the attributions, the fund tax quarters with their lines, a release and the record of a payment, and the unit holders for tax under `/managed-funds/{id}`; `GET /accounts/{accountId}/fund-tax-lines`; fields more on items that exist. No permission and no problem code. Accepted 2026-12-28, landed 2026-12-28 ([features/fund-tax.md](features/fund-tax.md)) |
| 2026-12-28 | The tax year of a managed fund and the figures for Inland Revenue (§6, §7.18): the IRD number of a Customer and of a fund; the return figures of a quarter, the tax years of a fund with their unit holders, the Inland Revenue files and the exit notices under `/managed-funds/{id}`; `GET /accounts/{accountId}/fund-tax-summaries`; three catalog reports, one with a batch by tax year; fields more on items that exist. No permission and no problem code. Accepted 2026-12-28, landed 2026-12-28 ([features/fund-tax-statements.md](features/fund-tax-statements.md)) |
| 2026-12-29 | The fund update of a managed fund (§4.2, §6, §7.18): the returns, the fund update settings, the target investment mixes, the quarter ends with their figures and the release under `/managed-funds/{id}`; the released fund updates and their download under `/dealing-funds/{managedFundId}`; the catalog report `fund-update`; the problem code `target_investment_mix_in_effect`; fields more on items that exist. No permission. Accepted 2026-12-29, landed 2026-12-29 ([features/fund-update.md](features/fund-update.md)) |
| 2026-12-29 | The limits of a managed fund (§4.2, §6, §7.18): the fund limit checks, the limit breaches with their assessments, the quarter ends of a PIE and the last PIE day under `/managed-funds/{id}`; `min` and `max` on a row of a target investment mix; the catalog report `limit-breach-report`; the problem code `fund_tax_settings_ended`; fields more on items that exist. No permission. Accepted 2026-12-29, landed 2026-12-29 ([features/fund-limits.md](features/fund-limits.md)) |
| 2027-01-02 | The end of a dividend (§6, §7.11): `propose-end`, `withdraw-end` and `approve-end` under `/corporate-actions/{id}`; `fundPayments` and `end` on the item ([features/dividends.md](features/dividends.md) §4.14) |
| 2027-01-03 | `GET /transactions` is sorted newest first; it was oldest first (§6). [features/posting.md](features/posting.md) R14 |
