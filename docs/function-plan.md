---
title: Function plan
status: draft
language: en
created: 2026-09-05
updated: 2026-12-06
related:
  - README.md
  - glossary.md
  - architecture.md
  - future-plans.md
  - features/README.md
  - roadmaps/custodial-roadmap.md
  - roadmaps/ledger-replay-roadmap.md
  - adr/0014-openiddict-authorization-code-pkce.md
  - features/dividends.md
  - features/adjustment-review.md
  - roadmaps/valuation-roadmap.md
---

# Function plan

**Product:** MyWealthV2  
**Status:** draft  
**Updated:** 2026-12-06

This document owns **what / who / when**. How for the current phase lives in architecture, domain model, database design, API design, and Feature Specs.

**Phasing rule:** if a later phase will use it and today’s design would have to change, ship the final infrastructure now. If later use or shape is not decided, wait. Phase 1 is the platform base that should still be there later. The ledger is one Phase-2 domain, sliced internally. From Phase 3 onward, one domain at a time.

How this file relates to the rest of the tree is in [README.md](README.md). This file shows every phase. Phase 1 is written in enough detail to schedule work. Later phases list only what has already been discussed. Do not invent the rest.

---

## 0. Locked (do not reopen)

- Stack: Aspire + Clean Architecture + React / Redux / TypeScript + .NET 10 + EF Core + SQL Server.
- Schema: versioned SQL scripts are the source of truth. Do not use `EnsureDeleted` as the normal boot path.
- Tenancy: shared database + dual check + isolation tests. Login carries **tenantCode** (no subdomain). Email is unique inside a tenant.
- Identity: ASP.NET Identity stores users and password hashes. **OpenIddict** lives in Aspire resource `identity` (`src/IdentityHost`). Authorization code + PKCE + revocable refresh. The Adviser Portal client is confidential and held by `bff-adviser-portal` (ADR 0016). No custom `/auth/login` token issuer. Invitation and forgot-password are not in Phase 1. Keep `UserStatus`, `UserTokens`, and the email port. One database (`MyWealthDbV2`); not a separate identity SQL database.
- Customer: may obtain tokens through the authorization server. No Customer Portal client in Phase 1.
- Roles: four. One Domain `Users` table and one `ApplicationUser` table hold all four. Named endpoint policies, code-mapped role → permission, handler scope checks (ADR 0013).
- Identity link: only `Users.IdentityUserId` → `AspNetUsers`. No reverse database FK.
- Keys: internal `int` identity, external `PublicId` UUID.
- Currency: platform `Currencies` table, not an enum. Ships in Phase 1.
- Instrument catalog, accounts, holdings, transactions, and net worth are the **Phase-2 ledger domain**. Phase 1 does not create those tables or expose those APIs.
- Phase 1 product frontend is the React Adviser Portal only. The Customer Portal and the Back Office came later (§3).

---

## 1. Purpose by phase

- **Phase 1:** platform foundation. The vertical cut stops at “people in a firm + currency catalog”. Session uses the same OIDC shape a second portal will reuse.
- **Phase 2:** ledger domain (instrument catalog first, then account container, cash ledger, securities / holdings, posting and reversal, read models). One domain, several slices. Model it as real sub-ledgers. Do not ship a throwaway single-row `Transactions` design that pretends to be both cash and securities.
- **Phase 3:** Reports (§6), with the `worker` and the platform caches of FX rates and instrument prices.
- **Phase 3+:** one domain at a time (Customer Portal as a second BFF + OIDC client — landed; KYC, household groups, advice documents, and so on).
- **From 2026-11-15:** work follows the business domain roadmap of [future-plans.md](future-plans.md) §1 and the ledger roadmaps (§5), not a phase number.

---

## 2. Roles

| Role | Can log in | Phase 1 UI | Notes |
| --- | --- | --- | --- |
| SystemAdmin | Yes, no tenantCode | Back Office ([backoffice/back-office.md](backoffice/back-office.md)). Scalar remains. `adviser-portal` allow-list no (identity-auth §4.2). | Platform-level. No TenantId. Tenant manage is not the Adviser Portal. |
| TenantAdmin | Yes + tenantCode | Adviser Portal | Highest authority inside the tenant. |
| Adviser | Yes + tenantCode | Adviser Portal | Manages assigned Customers. No ledger yet in Phase 1. |
| Customer | Yes + tenantCode | Customer Portal (accepted) | Login principal. `adviser-portal` issues no code. Client `customer-portal` is accepted ([customer-portal/customer-portal.md](customer-portal/customer-portal.md)). |

---

## 3. Phase map

```text
Phase 1  Platform foundation
         schema / currency catalog → OpenIddict + hosted login + policies
         → tenants → TenantAdmin → Adviser → Customer
         Portal: OIDC shell + callback first; Profile / Customers / Advisers after people APIs

Phase 2  Ledger domain (one domain, several slices)
         Instruments first, then account container → cash ledger
         → securities / holdings → posting and reversal → net-worth read model
         Tendencies in §5. Table shape is locked when that phase opens.
         Session stack: portal browser talks to `bff-adviser-portal` (ADR 0016). Resource API session does not change.

Phase 3  Reports
         `worker` (Hangfire) → report catalog → six catalog reports
         Platform caches: FX rates, instrument prices

Phase 3+ Other domains, one at a time
         Customer Portal = second BFF + client on the same authorization server (landed)
         Back Office for SystemAdmin (landed)
         Invitation delivery, KYC, households, advice documents, …

From 2026-11-15, beside the phases
         Ledger roadmaps: custody modes → Custodial flows → ledger replay and period close
         Business domain: fees → income → historical valuation → advisory fee → performance → FIF tax
```

Where work stands (2026-12-06): Phase 1 and the Phase 2 slices of §5 have landed. Phase 3 has landed with six catalog reports (§6). The Customer Portal and the Back Office have landed. Every step of the business domain roadmap ([future-plans.md](future-plans.md) §1) and of the ledger roadmaps in §5 has landed, except what those plans name as open or parked. What each plan leaves open is in [future-plans.md](future-plans.md). Every spec and its status is in [features/README.md](features/README.md).

---

## 4. Phase 1 (detailed)

### 4.1 Platform and data lifecycle

| Capability | Notes | UI | Who |
| --- | --- | --- | --- |
| Versioned SQL schema | `database/schema/`. identity-auth: Identity, OpenIddict, Tenants (no ReportingCurrency), Users, UserTokens. Currencies + ReportingCurrency in the currencies slice. | None | Engineering |
| Apply on startup | `SchemaVersions`. Default path does not drop the database. | None | Engineering |
| Explicit local reset | drop → scripts → seed (Identity through `UserManager`; OpenIddict clients in SQL or startup seed) | None | Development |
| Tenant isolation tests | Cross-tenant read/write must fail. From Tenants onward, every business slice. CI gate. | None | Engineering |
| Concurrency | `RowVersion` on Tenant and User. | None | Built-in |

Phase 1 scripts **do not** include Instruments, Accounts, Holdings, or Transactions. There is no custom `RefreshTokens` table; refresh lives in the OpenIddict token store.

### 4.2 Identity and session

| Capability | Notes | UI | Who |
| --- | --- | --- | --- |
| Authorization server | OpenIddict in `identity`. Library default paths, do not remap: discovery, JWKS, `/connect/authorize`, `/connect/token`, `/connect/revocation`, `/connect/logout`. | Hosted login page on `identity` | Engineering |
| OIDC client | `adviser-portal`, confidential, held by `bff-adviser-portal`. Authorization code + PKCE + refresh. | Portal cookie; no tokens in the browser | Adviser Portal |
| Login | Hosted page: email + password + tenantCode (SystemAdmin omits tenantCode). | Hosted login | Login-capable roles |
| Logout | End session + revoke refresh. | Global | Authenticated |
| Refresh | OpenIddict token endpoint. Invalidated on password change, disable, logout. | None | Authenticated |
| `/users/me` | Resource API under the `/users` namespace. Read/update non-password profile. Password change requires the current password. | Profile page | Authenticated |
| UserStatus | `PendingActivation` / `Active` / `Disabled`. Non-Active cannot complete login. | None | Built-in |
| Activation seams | `UserTokens` + no-op `IEmailSender` | None | Reserved |
| Customer tokens | Login principal remains. `adviser-portal` issues no code. Tokens wait for `customer-portal`. Adviser-management routes stay 403. | None | Customer |

Scopes in Phase 1: `openid`, `profile`, `offline_access`, `api`. Roles and tenant claims are JWT claims, not scopes. Permissions are not expanded into the token (ADR 0013, ADR 0014).

**Out:** invitation, forgot password, MFA, external IdP / SSO, self-registration, password grant, a second OIDC client, a separate identity SQL database, custom `/auth/login` as the token issuer.

### 4.3 Tenants and people

| Capability | Notes | UI | Who |
| --- | --- | --- | --- |
| Tenant CRUD / enable-disable | `/tenants`. Name, Code, ReportingCurrency, IsActive | API / Scalar | SystemAdmin |
| TenantAdmin CRUD / disable | `/users/tenant-admins`. May set a password and land in Active. Email unique inside the tenant. | API / Scalar | SystemAdmin |
| Adviser CRUD / disable | `/users/advisers`. Same password path. Assigned Customers must be handled before disable. | Adviser list | TenantAdmin |
| Customer CRUD / disable | `/users/customers`. `AdviserId` required. An Adviser caller may only assign self. Create also creates Identity. | Customer list / detail | TenantAdmin, Adviser (assigned) |

Disabling the last TenantAdmin is allowed in Phase 1 (known gap). After a tenant is disabled, login with that Code fails. Password change, disable, and logout revoke OpenIddict tokens for that subject.

### 4.4 Currency catalog

| Capability | Notes | UI | Who |
| --- | --- | --- | --- |
| Platform currency list | Seed NZD, AUD, USD, EUR, GBP, JPY. `GET /currencies?enabledOnly=` omitted/`false` = all; `true` = enabled only. Item includes `isActive`. | None | Authenticated, read-only |
| References | Phase 1 consumer: `Tenant.ReportingCurrency` | None | Built-in |
| In-memory catalog | `ICurrencyCatalog`. Hot path does not JOIN. | None | Built-in |

**Out:** per-tenant allow-lists, FX, currency write APIs.

### 4.5 Phase 1 frontend

Adviser Portal only. Split in two implementation slices (see [adviser-portal/adviser-portal.md](adviser-portal/adviser-portal.md)):

1. **Shell + callback (landed in repo 2026-09-13):** Vite on Aspire `adviser-portal`, authorize redirect, `/callback`, session probe via `GET /users/me`, 401 refresh-once. No password form. SystemAdmin may use the probe (Development seed). OpenIddict redirect URIs upsert from the portal origin, including the Aspire dashboard alias.
2. **Pages (cut C, accepted, landed 2026-09-14):** role-filtered shell, Profile, Customers, Advisers. Default home = Customers. IdentityHost refuses Customer on this client. SystemAdmin uses Scalar for tenant manage. Shell name from `GET /tenants/by-code/{code}`. Construction notes (`review`): [adviser-portal/frontend-implementation-notes.md](adviser-portal/frontend-implementation-notes.md).

**Out:** Accounts, Instruments, Transactions, Dashboard. No Customer Portal client in Phase 1.

---

## 5. Phase 2 — ledger domain (feature map; not a table contract)

One domain. Feature Specs come after this map. Suggested internal slice order (not a locked table design):

1. Instruments (accepted, landed 2026-09-20 `9ea2f2a`)
2. Account container (accepted, landed `3e8b8f3`: [features/accounts.md](features/accounts.md))
3. Posting (accepted 2026-09-25, landed: `/transactions` + cash legs; no standalone cash Feature Spec — [features/posting.md](features/posting.md))
4. Holdings / securities ledger / Opening of holdings (accepted, landed 2026-10-11 `676e77a`)
5. Buy / Sell / StockIn / StockOut (accepted 2026-10-11, landed `821c715`: [features/buy-sell.md](features/buy-sell.md))
6. Split / Bonus / Scrip (accepted 2026-10-12, landed: [features/split.md](features/split.md), `0017_transaction_type_split.sql`)
7. Net-worth read model (accepted and landed 2026-10-12 `af422c2`: [features/net-worth.md](features/net-worth.md); `GET /net-worth` + `GET /users/customers/{id}/net-worth`). Adviser Portal Dashboard and ledger pages accepted: [adviser-portal/adviser-portal-dashboard.md](adviser-portal/adviser-portal-dashboard.md).
8. Portfolios (accepted 2026-11-02, landed: [features/portfolios.md](features/portfolios.md)). Model portfolios with base currency and target weights. While assigned, manual security trades rejected. One Active assignment per Brokerage/Other account. No new Account.Type. A rebalance is now a proposal confirmed by a person and traded through orders ([features/rebalances.md](features/rebalances.md)). Adviser Portal pages: [adviser-portal/adviser-portal-portfolios.md](adviser-portal/adviser-portal-portfolios.md) (accepted, landed).
9. Custody modes (opened 2026-11-17; ADR 0020 accepted). Every Account is `External` (assets held elsewhere, the platform records them) or `Custodial` (assets held and traded by the platform). The mode is on the Account, set at open and immutable. Five slices, landed 2026-11-17 to 2026-11-19: [features/account-custody-mode.md](features/account-custody-mode.md), [features/custody-modes.md](features/custody-modes.md), [features/tenant-custody-modes.md](features/tenant-custody-modes.md), [features/external-caller-numbers.md](features/external-caller-numbers.md) and [features/custody-mode-grouping.md](features/custody-mode-grouping.md); they are listed in [future-plans.md](future-plans.md) §9.
10. Custodial flows (opened 2026-11-19): [custodial-roadmap.md](roadmaps/custodial-roadmap.md) (`note`). Each step replaces a hand entry on a Custodial account with a flow: the source of a Transaction, the controlled adjustment and its review by a second person, client money accounts, deposit matching, withdrawals, bank returns, bank reconciliation, account closure, the interest run, corporate actions, orders and trade settlement, rebalance through orders, migration batches, in-kind transfers with the custodian reconciliation, and dividends. Steps 1 to 15 and 17 landed 2026-11-19 to 2026-11-25; its §13 lists each step with its spec. The outside parties are behind ports and driven by the simulator ([ADR 0021](adr/0021-outside-parties-behind-ports.md)); real custody and bank connections stay later (§6).
11. Ledger replay and period close (opened 2026-11-29): [ledger-replay-roadmap.md](roadmaps/ledger-replay-roadmap.md) (`note`). The ledger check and replay, backdated entries, reverse in any order, the cost on a past day, period close and booking on the outside date (LR1 to LR7), then the follow-ups and the pages of its §10.3 steps 1 to 8, landed 2026-11-29 to 2026-12-01.
12. Type-specific create routes: [features/transaction-create-routes.md](features/transaction-create-routes.md) (landed 2026-12-06). Every hand-entered type has its own `POST /transactions/{action}` route; `POST /transactions` is removed.

The business domain work (fees, income events, historical valuation, the advisory fee, performance, the FIF tax report) is ordered in [future-plans.md](future-plans.md) §1, with a plan or spec per step.

Session edge is [features/bff-adviser-portal.md](features/bff-adviser-portal.md) (accepted 2026-10-01, landed `5e85e9c`). Resource API auth does not change. Add ledger policy names only.

### 5.1 In scope (agreed 2026-09-17)

- Tenant instrument catalog (accepted, landed `9ea2f2a`). `IMarketData` reads `InstrumentPrices`. `IFxRate` reads `FxRates`.
- Account container under a Customer.
- **Phase 2 may open:** Bank, Cash, Brokerage, Other.
- **Reserved names, not selectable in Phase 2:** Property, Credit (personal loans, cards, real property). Keep the names and the capability matrix so a later phase can add them without reshaping Account.
- Cash sub-ledger (owned by the posting spec, not a separate Feature Spec). Holdings. Posting with cash and/or security legs. Full reversal. Opening (initial cash and initial holdings).
- Net worth as a per-currency array (no FX fold). Adviser Portal pages: Dashboard, Accounts, holdings, activity/postings. Instruments catalog is not an Adviser Portal page — consumed only as a picker on write forms; management is Scalar and the Back Office ([backoffice/back-office-instruments.md](backoffice/back-office-instruments.md)).

**Account type is a capability gate, not a separate product module.** Do not use Other as a stand-in for Property or Credit.

| Type | Phase 2 | Means | Cash book | Holdings (any Instrument) | Net worth |
| --- | --- | --- | --- | --- | --- |
| Bank | Open | Deposit-style cash at a bank (current / savings and similar). Not “the bank as an institution”. | Yes | Forbidden | Asset = cash |
| Cash | Open | Physical or not-yet-banked cash | Yes | Forbidden | Asset = cash |
| Brokerage | Open | Equities, funds, ETFs, and similar | Yes | Allowed | Asset = cash + holding market value |
| Other | Open | Catch-all. Not a substitute for Property or Credit. | Yes | Allowed | Asset = cash + holding market value |
| Property | Reserved | Real property held as instruments in this account | Yes | Allowed | Asset = cash + holding market value |
| Credit | Reserved | Cards and loans | Yes; may be negative | Forbidden | Liability = cash |

- “No holdings” means **no Holding of any Instrument** — not only listed equities.
- `Account.Type` is immutable after open.
- `Account.Currency` remains the cash-book currency and is immutable after open.
- Non-cash value lives only on holdings. Do not add a hand-edited account-level `CurrentValue`.
- Phase 2 has no Credit accounts, so posted cash must not go negative. The Credit exception stays written for the reserved type; do not invent a second cash rule later.

### 5.2 Locked way of thinking (still not columns)

- Do not ship one `Type` row that pretends to be both cash and securities. Think cash legs and security legs.
- Booked rows are not `UPDATE`/`DELETE`. Correction tends to be a full reversal posting.
- After a posting, cash must not go negative on non-Credit accounts. Credit may be negative when that type is opened in a later phase. Phase 2 selectable types are all non-Credit.
- Day-to-day holding quantity and cost are not edited by hand. Opening is the only direct write of quantity and cost.
- Splits / bonus / scrip are security-only postings (no cash, total cost unchanged). Client sends the new total quantity. Do not fake them with manual holding edits or with `StockIn` / `StockOut`. Accepted: [features/split.md](features/split.md). On a Custodial account a split, consolidation or bonus comes from a corporate action, which posts the quantity change from a ratio ([features/corporate-actions.md](features/corporate-actions.md), accepted 2026-11-22); the hand entry stays for External accounts.
- Same-currency FX is 1. Cross-currency is never treated as 1.
- Customer has no ledger-write policy. Disable Customer rejects while an account is still open.

### 5.3 Phase 2 conventions (agreed 2026-09-20)

- **SystemAdmin on ledger APIs.** Phase 2 resource APIs grant SystemAdmin the same write surface as TenantAdmin (and read). The caller has no `TenantId`; list and create take the target tenant’s PublicId. Get / update / disable by resource PublicId may cross tenants. Cross-tenant 404 applies to TenantAdmin / Adviser only. Adviser Portal still has no SystemAdmin ledger screens — Scalar now, Back Office later. Do not reopen Phase 1 people routes (`/users/advisers`, `/users/customers`) for SystemAdmin in this phase.
- **Test seed per slice.** Each Phase 2 Feature Spec adds rows to a dedicated Development / TestAppHost seeder (`TestSeed`). Not a schema script. Not production. Idempotent on natural keys. Functional tests still create their own isolation data; the seeder is for local Scalar / host smoke.

### 5.4 Where the ledger shapes are locked

Every shape that this list once left open now has a spec. Do not invent tables from this list; read the spec. Transaction header + cash-leg shape: [features/posting.md](features/posting.md) (accepted, landed). Holdings Opening: [features/holdings.md](features/holdings.md) (accepted, landed 2026-10-11 `676e77a`). Buy / Sell / StockIn / StockOut: [features/buy-sell.md](features/buy-sell.md) (accepted, landed 2026-10-12 `821c715`, `0016_transaction_type_stock_in_out.sql`). Split / Bonus / Scrip: [features/split.md](features/split.md) (accepted 2026-10-12, landed; new total quantity, total cost unchanged, no ratio on this write, `0017_transaction_type_split.sql`). Net-worth read model: [features/net-worth.md](features/net-worth.md) (accepted and landed 2026-10-12 `af422c2`; current point-in-time, per-currency arrays, no script). Adviser Portal Dashboard and ledger pages accepted: [adviser-portal/adviser-portal-dashboard.md](adviser-portal/adviser-portal-dashboard.md). Daily snapshots: the stored valuations of [features/valuation-run.md](features/valuation-run.md) (accepted and landed 2026-11-26; valuation roadmap V3). Historical series: the funds under management series, `folded` on net worth and the Adviser Balances Report for a past date, [features/valuation-history.md](features/valuation-history.md) (accepted and landed 2026-11-26; valuation roadmap V4). The breakdowns of net worth now are folded too, and the top holdings ranked by their value in the reporting currency and cut to 10: [features/net-worth-breakdown-fold.md](features/net-worth-breakdown-fold.md) (accepted and landed 2026-12-03; interface roadmap UI4). Close requires cash zero and no holdings.

### 5.5 Out of Phase 2

Live market data / live FX, invitation delivery, KYC, households, advice documents. Opening Property or Credit accounts. Property address / appraisal workflow, credit limits / billing cycles, linking a loan to a property.

Out of Phase 2 when it opened, landed since: the Customer Portal, Custodial accounts (§5 items 9 to 11), trade fees and the advisory fee ([future-plans.md](future-plans.md) §1), and the Adviser Portal portfolio pages.

Invitation delivery, Customer Portal, audit query, and custom role tables may run in parallel with the ledger or later. They are not prerequisites of the ledger domain.

---

## 6. Phase 3 — Reports (accepted)

Phase 3 focuses on the Reports domain. Smaller platform pieces (Invitation / Activation, Fees) are deferred.

- Background worker: general-purpose Aspire resource `worker` hosting Hangfire (ADR 0017). One worker for reports and later async work (email, etc.). Not one project per task type.
- Report catalog is a platform table (PublicId + stable Code, IsActive, AllowedTriggers). SystemAdmin writes both with `PUT /reports/{id}` (`tenants.manage`). `isActive` false deletes every TenantReports row for that report and removes the related Hangfire jobs. Schedule and execution rows stay. Re-enable restores no grants. A TenantReports row is required before a tenant can use a report; the generator checks both IsActive and the grant. Requests send reportId + parameters JSON (max 8 KB, known fields only). PDF via QuestPDF. Aspire mounts a shared volume for worker and webapi; `ResultStorageKey` stores the relative key including the file name.
- Policies: `reports.customer.read` / `reports.customer.create` and `reports.book.read` / `reports.book.create`. Customer has `reports.customer.read` and `reports.customer.create` (a request for self only; reports R5). TenantAdmin and Adviser have all four; TenantAdmin also has `reports.tenant.read` / `reports.tenant.create`. SystemAdmin has none of them and cannot call `GET /reports`. `GET /reports/catalog` (`tenants.manage`) returns every catalog row, including inactive, with no `granted`. `GET /tenants/{tenantId}/reports` (`tenants.manage`) returns active catalog rows ordered by code, each with `granted`. Granting a platform-inactive report is 404. New tenants are not auto-granted. Back Office `/reports` is the platform page. Tenant configuration lists the active catalog and enables or disables each report. Scalar can call the same verbs.
- First phase reports: Customer Transactions Report (Customer scope; required date range; includeClosedAccounts default false; reversals next to original) and Adviser Balances Report (Book scope; server-set asOf; cash + holding lines; zero cash omitted; quantity ≤ 0 omitted; subtotals). Both manual + recurring. PDF via code layout. Event plumbing only.
- Later reports: the Bank Reconciliation Report (Tenant scope; [features/bank-reconciliation.md](features/bank-reconciliation.md)) and the FIF Report (Customer scope; one New Zealand tax year that has ended; manual only; the threshold test and FIF income under both methods, in New Zealand time; refused for an `Overseas` Customer; [features/fif-report.md](features/fif-report.md), accepted 2026-11-28). The Tax Year Income Summary beside it (Customer scope; the dividends and interest of one tax year that has ended, in NZD, with the tax taken and the imputation credits; manual only; also for an `Overseas` Customer; [features/income-summary.md](features/income-summary.md), accepted 2026-11-28). The Performance Report (Customer scope; the time-weighted and the money-weighted return of one Customer's Custodial accounts over a period of days, after and before the advisory fee, with the return of each month and of each account and three charts; manual only, with two optional days; the first report that draws a chart; [features/performance-report.md](features/performance-report.md), accepted 2026-12-06). All six catalog reports have landed.
- Accepted: [features/reports.md](features/reports.md). ADR 0017 accepted.
- Platform caches: [features/fx-rates.md](features/fx-rates.md) (ADR 0019) is an hourly Hangfire job into `FxRates`. [features/instrument-prices.md](features/instrument-prices.md) (follows ADR 0019 pattern) runs daily at 12:00 UTC into `InstrumentPrices`.

Still later (not Phase 3):

- Invitation / Activation delivery
- Fees. Trade fees on `Buy` / `Sell` ([features/trade-fees.md](features/trade-fees.md)) and the advisory fee with its accrual, collection, closure rule and pages ([advisory-fee-roadmap.md](roadmaps/advisory-fee-roadmap.md)) have landed. GST on the advisory fee, a fee sweep and other standalone fees come later ([future-plans.md](future-plans.md) §1)
- KYC / AML. Tax residency and whether the firm holds a Customer's IRD number exist since 2026-11-22 as the tax profile of [features/interest-run.md](features/interest-run.md); the IRD number itself is not stored
- Households / joint / trusts
- Advice documents / SoA
- Real custody / bank connectivity. Custodial accounts reach the outside parties through ports, driven by the simulator (§5 item 10)
- Live (real-time) market data / live FX / cross-currency legs ([future-plans.md](future-plans.md) §3, §5)
- NZ regulation and record retention
- External IdP (for example Entra) attached only to the authorization server
- Identity remains the `identity` Aspire resource; external IdP attaches there

---

## 7. Explicitly out (until a later phase promotes them)

- Avatars, in-app notifications, social login, MFA
- Subdomain tenant resolution in Phase 1
- Database-per-tenant or schema-per-tenant
- Customer without an `ApplicationUser`
- Any ledger API or ledger table in Phase 1
- Resource Owner Password Credentials grant
- A custom resource-API login that issues tokens
- A public `customer-portal` OIDC client. `back-office` is the SystemAdmin confidential client and is registered
- A separate identity SQL database in Phase 1

---

## 8. Phase 1 slice order

```text
schema
    └── identity-auth          (OpenIddict, hosted login, policies, UserTokens no-op; Tenants+Users tables, no Currencies)
            └── currencies     (catalog + Tenants.ReportingCurrency)
                    └── tenants
                            └── tenant-admins
                                    └── advisers
                                            └── customers
                                                    └── A allow-list / B tenants.read / C portal pages  (landed)
isolation-tests                (add from tenants onward on every business slice)
```

---

## 9. Locked from Phase 1 / open in Phase 2

List page size is locked in tenants and reused by people lists (page 1 / size 20 / max 100). People lists use `enabledOnly` like currencies.

Locked in identity-auth: `AspNetUsers.UserName` = Domain `Users.PublicId`; uniform login failure; hosted login is Razor Pages at `/login`; access 15 minutes; refresh 14 days absolute.

Phase 1 platform slices are accepted and tested (A1–A10, B1–B11, C1–C15). The Phase 2 slices of §5 have landed; where work stands is in §3. Implement further ledger slices from a new Feature Spec, not from ADR 0011 alone.
