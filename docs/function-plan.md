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
  - adr/0014-openiddict-authorization-code-pkce.md
  - features/dividends.md
  - features/adjustment-review.md
  - roadmaps/valuation-roadmap.md
---

# Function plan

**Product:** MyWealthV2  
**Status:** draft  
**Updated:** 2026-10-25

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
- Product frontend is the React Adviser Portal only.

---

## 1. Purpose by phase

- **Phase 1:** platform foundation. The vertical cut stops at “people in a firm + currency catalog”. Session uses the same OIDC shape a second portal will reuse.
- **Phase 2:** ledger domain (instrument catalog first, then account container, cash ledger, securities / holdings, posting and reversal, read models). One domain, several slices. Model it as real sub-ledgers. Do not ship a throwaway single-row `Transactions` design that pretends to be both cash and securities.
- **Phase 3+:** one domain at a time (Customer Portal as a second BFF + OIDC client — accepted 2026-11-02, KYC, household groups, advice documents, and so on).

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

Phase 3+ Other domains, one at a time
         Customer Portal = second BFF + client on the same authorization server (accepted 2026-11-02)
         Invitation delivery, KYC, households, advice documents, custody, tax, …
```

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
6. Split / Bonus / Scrip (accepted 2026-10-12: [features/split.md](features/split.md), `0017_transaction_type_split.sql`)
7. Net-worth read model (accepted and landed 2026-10-12 `af422c2`: [features/net-worth.md](features/net-worth.md); `GET /net-worth` + `GET /users/customers/{id}/net-worth`). Adviser Portal Dashboard and ledger pages accepted: [adviser-portal/adviser-portal-dashboard.md](adviser-portal/adviser-portal-dashboard.md).
8. Portfolios (accepted 2026-11-02: [features/portfolios.md](features/portfolios.md)). Model portfolios with base currency and target weights. Assign rebalances synchronously. Weight change and bulk rebalance are async. While assigned, manual security trades rejected. One Active assignment per Brokerage/Other account. No new Account.Type. Adviser Portal pages: [adviser-portal/adviser-portal-portfolios.md](adviser-portal/adviser-portal-portfolios.md) (accepted).
9. Custody modes (opened 2026-11-17; ADR 0020 accepted). Every Account is `External` (assets held elsewhere, the platform records them) or `Custodial` (assets held and traded by the platform). The mode is on the Account, set at open and immutable. First slice, attribute only and no behaviour change: [features/account-custody-mode.md](features/account-custody-mode.md) (accepted, landed 2026-11-17). Second slice, the rules that let a Custodial account be opened (account type, manual entry matrix, same custody mode on every leg account, server-set `bookedAt`, portfolios on Custodial accounts only): [features/custody-modes.md](features/custody-modes.md) (accepted, landed 2026-11-17). Third slice, the tenant setting for which custody modes a firm's new accounts may be opened with, checked on `POST /accounts` only: [features/tenant-custody-modes.md](features/tenant-custody-modes.md) (accepted, landed 2026-11-18). Fourth slice, External accounts take the caller's numbers (executed price, fee and FX rate on `Buy` / `Sell`, both amounts on an `FxConversion`), so server pricing, trade fee schedules and the reference rate apply to Custodial accounts only: [features/external-caller-numbers.md](features/external-caller-numbers.md) (accepted, landed 2026-11-18). Fifth slice, read side: net worth gains `byCustodyMode`, the Adviser Balances and Customer Transactions reports show each account's custody mode, the Adviser Portal Dashboard shows funds under management and External assets, and the Customer Portal groups accounts and notes that External figures are not checked: [features/custody-mode-grouping.md](features/custody-mode-grouping.md) (accepted 2026-11-18, landed 2026-11-19). The slices are listed in [future-plans.md](future-plans.md) §9. The next work, making Custodial accounts flow-driven, is planned in [custodial-roadmap.md](roadmaps/custodial-roadmap.md) (`note`); its first step, the source of every Transaction and the reverse rule by source, is [features/transaction-source.md](features/transaction-source.md) (accepted, landed 2026-11-19); its third step, the controlled adjustment (a TenantAdmin-only correction of cash or one holding on a Custodial account, with a reason), is [features/adjustments.md](features/adjustments.md) (accepted, landed 2026-11-19); its fourth step, the firm's client money accounts per currency (a Custodial account opens only in a covered currency) and a deposit reference on every Custodial account, is [features/client-money-accounts.md](features/client-money-accounts.md) (accepted, landed 2026-11-20); its fifth step, reading the bank statement of each client money account and matching receipts to Custodial accounts by deposit reference, with suspense for a TenantAdmin (a hand `TransferIn` on a Custodial account is then refused), is [features/deposit-matching.md](features/deposit-matching.md) (accepted, landed 2026-11-20); its sixth step, the Customer's nominated bank accounts verified by a second person, withdrawals approved by a TenantAdmin other than the requester and paid by the bank through the first outgoing port, with available cash reserved for open withdrawals (a hand `TransferOut` on a Custodial account is then refused, a hand `CloseOut` limited to a rounding remainder, and an `InternalTransfer` between two Customers' Custodial accounts refused), is [features/withdrawals.md](features/withdrawals.md) (accepted 2026-11-20, landed 2026-11-21). The rest of the bank statement work (sending a receipt back to its payer, recalls and dishonours of receipts, and debit lines the platform did not cause, which go to suspense) is step 6b, [features/bank-returns.md](features/bank-returns.md) (accepted 2026-11-21, landed 2026-11-21). Its seventh step, a daily bank reconciliation of each client money account against the statement balance the bank sends with the feed, listing every break, timing and known difference, with a TenantAdmin page and a new Tenant-scoped report, is [features/bank-reconciliation.md](features/bank-reconciliation.md) (accepted and landed 2026-11-21). The account closure flow, which pays out a Custodial account's balance as a withdrawal, writes off the remainder below the minor unit and closes the account, so no person enters a `CloseOut` or closes a Custodial account by hand, is [features/account-closure.md](features/account-closure.md) (accepted and landed 2026-11-22). Its ninth step, the Customer tax profile, a daily interest accrual on every Custodial account from the Tenant's interest rate schedule, posted monthly as `Interest` with a withholding tax cash leg, and the bank's interest on the trust account set aside and shown in the bank reconciliation, is [features/interest-run.md](features/interest-run.md) (accepted and landed 2026-11-22). Step 10a, market data connections in configuration with a symbol suffix (`.SIM`) that prices every instrument ending with it through the simulator market instead of EODHD, stored under the platform's date, is [features/simulated-instruments.md](features/simulated-instruments.md) (accepted and landed 2026-11-22). Step 10b, corporate actions (a split, consolidation or bonus issue of one Instrument, from the market data connection's feed or entered by a TenantAdmin, applied to every Custodial holding of it as one `Split` or `Bonus` with source `CorporateAction`, so no person enters a split on a Custodial account), is [features/corporate-actions.md](features/corporate-actions.md) (accepted and landed 2026-11-22). Step 11, orders and settlement (an Adviser places an order on a Custodial account; the `worker` sends it to the firm's broker; each fill the broker reports is posted as a `Buy` or `Sell` with source `OrderFill` at the broker's price; a buy reserves cash and a sell reserves shares; the proceeds of a sale can be withdrawn only after the broker reports the fill settled; no person enters a `Buy` or `Sell` on a Custodial account), is [features/orders.md](features/orders.md) (accepted and landed 2026-11-23). Step 11b, trade settlement and broken trades (the net cash of each broker settlement is paid from or received into the client money account and matched to the statement line, with no Transaction; the bank reconciliation explains order fills by their settlement; a fill the broker breaks is reversed by the flow or resolved by a TenantAdmin after an adjustment), is [features/trade-settlement.md](features/trade-settlement.md) (accepted 2026-11-23). Step 12, rebalance through orders (a rebalance is a stored proposal that an Adviser or TenantAdmin confirms; the platform then places ordinary orders in waves, the sells first and the buys from the cash the sells leave, so no Transaction is written with source `Rebalance` any more and a rebalance trade is not reversed by hand), is [features/rebalances.md](features/rebalances.md) (accepted 2026-11-23). Step 13, migration batches (a TenantAdmin loads opening cash and holdings for empty Custodial accounts from a previous provider, checked against typed control totals and funded by the provider's bulk transfer on the bank statement; a second TenantAdmin posts the batch as `Opening` and `OpeningHoldings` Transactions with source `Migration`, all entries or none), is [features/migration-batches.md](features/migration-batches.md) (accepted 2026-11-24). Step 14, in-kind transfers and the custodian reconciliation (a firm's safekeeping account per currency at a custodian, read through a custodian feed of movements and positions; an Adviser requests a transfer of a Customer's shares in or out, a TenantAdmin approves it, the `worker` instructs the custodian, and the custodian's movement posts a `StockIn` or `StockOut` with source `InKindTransfer`; a daily run compares the custodian's position per instrument with the Custodial holdings), is [features/in-kind-transfers.md](features/in-kind-transfers.md) (accepted 2026-11-24). Step 15, dividends and dividend reinvestment on Custodial accounts (a dividend is a fourth kind of corporate action; going ex fixes the entitled accounts, the custodian's receipt pays them, each gets a `Dividend` with its gross, foreign tax, RWT or NRWT and imputation credit; an account may reinvest dividends under a company's plan through an election to the custodian), is [features/dividends.md](features/dividends.md) (accepted 2026-11-24). Step 17, the review of an adjustment by a second person (an adjustment request that another TenantAdmin approves before the `Adjustment` is posted; a Transaction gets no status), is [features/adjustment-review.md](features/adjustment-review.md) (accepted and landed 2026-11-25). This is an attribute of the ledger; it is not the custody or bank connectivity of §6, which stays later.

Session edge is [features/bff-adviser-portal.md](features/bff-adviser-portal.md) (accepted 2026-10-01, landed `5e85e9c`). Resource API auth does not change. Add ledger policy names only.

### 5.1 In scope (agreed 2026-09-17)

- Tenant instrument catalog (accepted, landed `9ea2f2a`). `IMarketData` reads `InstrumentPrices`. `IFxRate` reads `FxRates`.
- Account container under a Customer.
- **Phase 2 may open:** Bank, Cash, Brokerage, Other.
- **Reserved names, not selectable in Phase 2:** Property, Credit (personal loans, cards, real property). Keep the names and the capability matrix so a later phase can add them without reshaping Account.
- Cash sub-ledger (owned by the posting spec, not a separate Feature Spec). Holdings. Posting with cash and/or security legs. Full reversal. Opening (initial cash and initial holdings).
- Net worth as a per-currency array (no FX fold). Adviser Portal pages: Dashboard, Accounts, holdings, activity/postings. Instruments catalog is not a portal page — consumed only as a picker on write forms; management stays Scalar / later Back Office.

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

### 5.4 Not locked (do not invent tables from this list)

Transaction header + cash-leg shape: [features/posting.md](features/posting.md) (accepted, landed). Holdings Opening: [features/holdings.md](features/holdings.md) (accepted, landed 2026-10-11 `676e77a`). Buy / Sell / StockIn / StockOut: [features/buy-sell.md](features/buy-sell.md) (accepted, landed 2026-10-12 `821c715`, `0016_transaction_type_stock_in_out.sql`). Split / Bonus / Scrip: [features/split.md](features/split.md) (accepted 2026-10-12; new total quantity, total cost unchanged, no ratio on this write, `0017_transaction_type_split.sql`). Net-worth read model: [features/net-worth.md](features/net-worth.md) (accepted and landed 2026-10-12 `af422c2`; current point-in-time, per-currency arrays, no script). Adviser Portal Dashboard and ledger pages accepted: [adviser-portal/adviser-portal-dashboard.md](adviser-portal/adviser-portal-dashboard.md). Daily snapshots: the stored valuations of [features/valuation-run.md](features/valuation-run.md) (accepted 2026-11-26; valuation roadmap V3). Historical series: the funds under management series, `folded` on net worth and the Adviser Balances Report for a past date, [features/valuation-history.md](features/valuation-history.md) (accepted 2026-11-26; valuation roadmap V4). The breakdowns of net worth now are folded too, and the top holdings ranked by their value in the reporting currency and cut to 10: [features/net-worth-breakdown-fold.md](features/net-worth-breakdown-fold.md) (accepted 2026-12-03; interface roadmap UI4). Close requires cash zero and no holdings.

### 5.5 Out of Phase 2

Live market data / live FX, Customer Portal, invitation delivery, KYC, households, advice documents, custody, fees. Adviser Portal portfolio pages. Opening Property or Credit accounts. Property address / appraisal workflow, credit limits / billing cycles, linking a loan to a property.

Invitation delivery, Customer Portal, audit query, and custom role tables may run in parallel with the ledger or later. They are not prerequisites of the ledger domain.

---

## 6. Phase 3 — Reports (accepted)

Phase 3 focuses on the Reports domain. Smaller platform pieces (Invitation / Activation, Fees) are deferred.

- Background worker: general-purpose Aspire resource `worker` hosting Hangfire (ADR 0017). One worker for reports and later async work (email, etc.). Not one project per task type.
- Report catalog is a platform table (PublicId + stable Code, IsActive, AllowedTriggers). SystemAdmin writes both with `PUT /reports/{id}` (`tenants.manage`). `isActive` false deletes every TenantReports row for that report and removes the related Hangfire jobs. Schedule and execution rows stay. Re-enable restores no grants. A TenantReports row is required before a tenant can use a report; the generator checks both IsActive and the grant. Requests send reportId + parameters JSON (max 8 KB, known fields only). PDF via QuestPDF. Aspire mounts a shared volume for worker and webapi; `ResultStorageKey` stores the relative key including the file name.
- Policies: `reports.customer.read` / `reports.customer.create` and `reports.book.read` / `reports.book.create`. Customer has `reports.customer.read` and `reports.customer.create` (a request for self only; reports R5). TenantAdmin and Adviser have all four; TenantAdmin also has `reports.tenant.read` / `reports.tenant.create`. SystemAdmin has none of them and cannot call `GET /reports`. `GET /reports/catalog` (`tenants.manage`) returns every catalog row, including inactive, with no `granted`. `GET /tenants/{tenantId}/reports` (`tenants.manage`) returns active catalog rows ordered by code, each with `granted`. Granting a platform-inactive report is 404. New tenants are not auto-granted. Back Office `/reports` is the platform page. Tenant configuration lists the active catalog and enables or disables each report. Scalar can call the same verbs.
- First phase reports: Customer Transactions Report (Customer scope; required date range; includeClosedAccounts default false; reversals next to original) and Adviser Balances Report (Book scope; server-set asOf; cash + holding lines; zero cash omitted; quantity ≤ 0 omitted; subtotals). Both manual + recurring. PDF via code layout. Event plumbing only.
- Later reports: the Bank Reconciliation Report (Tenant scope; [features/bank-reconciliation.md](features/bank-reconciliation.md)) and the FIF Report (Customer scope; one New Zealand tax year that has ended; manual only; the threshold test and FIF income under both methods, in New Zealand time; refused for an `Overseas` Customer; [features/fif-report.md](features/fif-report.md), accepted 2026-11-28). The Tax Year Income Summary beside it (Customer scope; the dividends and interest of one tax year that has ended, in NZD, with the tax taken and the imputation credits; manual only; also for an `Overseas` Customer; [features/income-summary.md](features/income-summary.md), accepted 2026-11-28). The Performance Report (Customer scope; the time-weighted and the money-weighted return of one Customer's Custodial accounts over a period of days, after and before the advisory fee, with the return of each month and of each account and three charts; manual only, with two optional days; the first report that draws a chart; [features/performance-report.md](features/performance-report.md), accepted 2026-12-06).
- Accepted: [features/reports.md](features/reports.md). ADR 0017 accepted.
- Platform caches: [features/fx-rates.md](features/fx-rates.md) (ADR 0019) is an hourly Hangfire job into `FxRates`. [features/instrument-prices.md](features/instrument-prices.md) (follows ADR 0019 pattern) runs daily at 12:00 UTC into `InstrumentPrices`.

Still later (not Phase 3):

- Invitation / Activation delivery
- Fees. Trade fees on `Buy` / `Sell` accepted 2026-11-15 ([features/trade-fees.md](features/trade-fees.md)). The advisory fee schedule and its daily accrual accepted 2026-12-01 ([features/advisory-fee-accrual.md](features/advisory-fee-accrual.md)); its collection accepted 2026-12-02 ([features/advisory-fee-collection.md](features/advisory-fee-collection.md)): a charge per calendar month, a standalone `Fee` Transaction, the unpaid advisory fee in available cash; the fee at account closure accepted 2026-12-02 ([features/advisory-fee-at-closure.md](features/advisory-fee-at-closure.md)): an account closure accrues, bills and collects the fee before the payout, and a TenantAdmin may waive what the cash does not cover; the pages are roadmap AF4: the Adviser Portal pages accepted 2026-12-02 ([adviser-portal/adviser-portal-advisory-fees.md](adviser-portal/adviser-portal-advisory-fees.md)): the Advisory fees tab of the Fees page, the runs for a TenantAdmin, and the fee on the account, transaction, Close account and reconciliation pages with the waiver of a charge; the Customer Portal rows accepted 2026-12-02 ([customer-portal/customer-portal-advisory-fees.md](customer-portal/customer-portal-advisory-fees.md)): the fee owed, the rates, the fee so far and the charges on the account page; the Back Office run section accepted 2026-12-02 ([backoffice/back-office-advisory-fees.md](backoffice/back-office-advisory-fees.md)). Other standalone fees come later ([future-plans.md](future-plans.md) §1)
- KYC / AML. Tax residency and whether the firm holds a Customer's IRD number exist since 2026-11-22 as the tax profile of [features/interest-run.md](features/interest-run.md); the IRD number itself is not stored
- Households / joint / trusts
- Advice documents / SoA
- Custody / bank connectivity
- Live (real-time) market data / live FX / cross-currency legs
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

Phase 1 platform slices are accepted and tested (A1–A10, B1–B11, C1–C15). Phase 2 is open. Feature map in §5 is agreed. Instruments is accepted and landed (`9ea2f2a`). IsActive rename + `Users.IsActive` landed (`bbd0f26`, `0011`). Accounts is accepted and landed (`3e8b8f3`, `0012_accounts.sql`, `/accounts`). Posting is accepted and landed 2026-09-25 (`docs/features/posting.md`, script `0013_transactions.sql`, `/transactions`, master `79129eb`). Holdings Opening is accepted and landed 2026-10-11 (`docs/features/holdings.md`, `0014_holdings.sql`, `0015_transaction_type_opening_holdings.sql`, `GET /accounts/{id}/holdings`, master `676e77a`). Buy / Sell / StockIn / StockOut accepted and landed 2026-10-12 (`docs/features/buy-sell.md`, `0016_transaction_type_stock_in_out.sql`, master `821c715`). Split / Bonus / Scrip accepted 2026-10-12 (`docs/features/split.md`, `0017_transaction_type_split.sql`). Net-worth read model accepted and landed 2026-10-12 (`docs/features/net-worth.md`, master `af422c2`). Adviser Portal Dashboard and ledger pages accepted (`docs/adviser-portal/adviser-portal-dashboard.md`). Next: implement the portal cut. Implement further ledger slices from a new Feature Spec, not from ADR 0011 alone.
