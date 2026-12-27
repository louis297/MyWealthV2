---
title: Function plan
status: draft
language: en
created: 2026-09-05
updated: 2026-12-27
related:
  - README.md
  - glossary.md
  - architecture.md
  - future-plans.md
  - features/README.md
  - roadmaps/custodial-roadmap.md
  - roadmaps/ledger-replay-roadmap.md
  - roadmaps/valuation-roadmap.md
  - roadmaps/advisory-fee-roadmap.md
  - roadmaps/performance-roadmap.md
  - roadmaps/fif-roadmap.md
  - roadmaps/kyc-roadmap.md
  - roadmaps/advice-roadmap.md
  - roadmaps/managed-fund-roadmap.md
  - adr/0013-roles-authorization-single-user-table.md
  - adr/0014-openiddict-authorization-code-pkce.md
  - adr/0016-bff-for-first-party-portals.md
  - adr/0020-account-custody-mode.md
---

# Function plan

**Product:** MyWealthV2  
**Status:** draft  
**Updated:** 2026-12-06

This document owns **what and who**: what the product does today, who uses it, what is locked, and what is not built. How it works is in architecture, domain model, database design, API design and the Feature Specs. What may come next is in [future-plans.md](future-plans.md).

It is a map, not a contract. Each row points to the spec or plan that owns the rules. Every spec and its status is in [features/README.md](features/README.md).

---

## 0. Locked (do not reopen)

- Stack: Aspire + Clean Architecture + React / Redux / TypeScript + .NET 10 + EF Core + SQL Server.
- Schema: versioned SQL scripts are the source of truth. Do not use `EnsureDeleted` as the normal boot path.
- Tenancy: shared database + dual check + isolation tests. Login carries **tenantCode** (no subdomain). Email is unique inside a tenant.
- Identity: ASP.NET Identity stores users and password hashes. **OpenIddict** lives in Aspire resource `identity` (`src/IdentityHost`). Authorization code + PKCE + revocable refresh. No custom `/auth/login` token issuer. One database (`MyWealthDbV2`); not a separate identity SQL database.
- Session: each portal's OIDC client is confidential and held by a server host, never by the browser: `bff-adviser-portal`, `bff-customer-portal` and `back-office` (ADR 0016). The resource API takes a Bearer token and does not change with the portal.
- Roles: four. One Domain `Users` table and one `ApplicationUser` table hold all four. Named endpoint policies, code-mapped role → permission, handler scope checks (ADR 0013). Two more values came by dated amendments of ADR 0013: `SimulatorOperator`, and `ComplianceOfficer` ([features/compliance-role.md](features/compliance-role.md), accepted 2026-12-17, landed 2026-12-17); the decision of the ADR stands.
- Identity link: only `Users.IdentityUserId` → `AspNetUsers`. No reverse database FK.
- Customer: a login principal, not a business row without identity.
- Keys: internal `int` identity, external `PublicId` UUID.
- Currency: platform `Currencies` table, not an enum.
- Activation seams: `UserStatus`, `UserTokens` and the email port stay, although invitation and forgot-password are not built (§7).

---

## 1. How work is planned

**The word "phase" is no longer used for work** (decided 2026-12-06). The first three months were planned as Phase 1, Phase 2 and Phase 3. From 2026-11-15 work followed roadmaps instead, and no later work has a phase number. New work is not called a phase and does not get a number.

Older docs still say "Phase 1", "Phase 2" or "Phase 3". Read each as the name of a past period:

| Label in older docs | What it was | When | Where it is now |
| --- | --- | --- | --- |
| Phase 1 | Platform foundation: schema, identity, tenants, people, the currency catalog, the first Adviser Portal pages | From 2026-09-05 | §4 |
| Phase 2 | Ledger domain, instruments through portfolios | Opened 2026-09-15 | §5 items 1 to 8 |
| Phase 3 | Reports, with the `worker` and the platform caches | Opened for design 2026-10-12 | §6 |
| Phase 3+ | "One domain at a time": the Customer Portal, the Back Office | From 2026-11-02 | §3 |

The `phase:` field that specs once carried in their front matter was the same label. It was removed from every doc on 2026-12-06.

All of them have landed. Their specs stay accepted. Do not reopen them; change a landed rule through a new Feature Spec.

How a function opens now:

1. **Discuss it.** A large direction that is not ready is a section of [future-plans.md](future-plans.md). It is not a build contract.
2. **Plan it** when it needs more than one slice: a roadmap under `docs/roadmaps/` (`note`) that names its items and their order.
3. **Write one Feature Spec or portal spec per slice.** `draft` and `review` are not build contracts.
4. **Build what is `accepted`.** The work that is open at any time is the set of accepted specs that have not landed. [README.md](README.md) names it.

When a function lands, its row is added to §3 here and its section leaves future-plans.

Whether to build infrastructure early is the "Once, not twice" rule of [README.md](README.md): build the final shape now when a later function is sure to use it and today's design would have to change; wait when the later use or shape is not decided.

---

## 2. Roles

| Role | Logs in with | UI | Notes |
| --- | --- | --- | --- |
| SystemAdmin | Email + password, no tenantCode | Back Office ([backoffice/back-office.md](backoffice/back-office.md)); Scalar | Platform-level. No `TenantId`. Manages tenants, TenantAdmins, the platform catalogs and the platform runs. Refused on the `adviser-portal` client. |
| TenantAdmin | Email + password + tenantCode | Adviser Portal | Highest authority inside the tenant. |
| Adviser | Email + password + tenantCode | Adviser Portal | Manages assigned Customers and their ledger. |
| ComplianceOfficer | Email + password + tenantCode | Adviser Portal | Accepted 2026-12-17, landed 2026-12-17 ([features/compliance-role.md](features/compliance-role.md)). Decides on due diligence records, hits and alerts, keeps suspicion records, restricts Customers and makes files; reads every Customer of the tenant and the accounts; writes nothing about a Customer's login, an account or money. Created by a SystemAdmin. |
| Customer | Email + password + tenantCode | Customer Portal ([customer-portal/customer-portal.md](customer-portal/customer-portal.md)) | Reads own data and requests own reports. No ledger-write policy. Refused on the `adviser-portal` client. |

---

## 3. What is built

Where work stands (2026-12-08): everything in this table has landed. Nothing is open.

| Area | What it does | Where |
| --- | --- | --- |
| Platform foundation | Schema applicator, identity and session, tenants, people, the currency catalog | §4 |
| Ledger: hand entry | Instruments, accounts, posting, holdings, trades, splits, transfers, FX conversions, net worth, portfolios, one create route per transaction type | §5 items 1 to 8, 12, 13 |
| Ledger: custody modes | Every Account is `External` or `Custodial` | §5 item 9 |
| Ledger: Custodial flows | Deposits, withdrawals, bank reconciliation, account closure, interest, corporate actions, orders and settlement, rebalance through orders, migration, in-kind transfers, dividends; the simulator of the outside parties | §5 item 10 |
| Ledger: replay and period close | The ledger check and replay, backdated entries, reverse in any order, the cost on a past day, period close | §5 item 11 |
| Reports | The `worker`, the report catalog, twelve catalog reports, the FX rate and instrument price caches | §6 |
| Business domain | Trade fees, income events and their tax, historical valuation, the advisory fee, performance, the FIF tax report | §8 |
| Advice | The fact find of a Customer: what the firm learned about the Customer for its advice. The risk questionnaire of a firm, and the risk profile of a Customer from the answers to it. The advice record: what the firm advised a Customer, with recommendations for accounts, what the advice rested on as it was, and the Customer's decision. The advice an assignment of a portfolio follows, with the history of an account's assignments, a Tenant setting that makes advice a condition of the assign, and the advice record of an order. Disclosure: the firm's disclosure statement and what it states about each Adviser, both in versions, the lines that say what a Customer was given and what the Customer has not been given, and a Tenant setting that makes the first stage of it a condition of the give of an advice record; a SystemAdmin writes the first and the setting on the page Advice of a Tenant in the Back Office, the firm works with the rest in the Adviser Portal, and the Customer reads what they were given in the Customer Portal. The advice document, a PDF that the platform makes of each advice record that is given: the firm downloads it on the page of the record, and the Customer on theirs. The projection of a goal: on an advice record, an estimate of what the money that a person counts towards a goal may be worth on its day, in today's money, which the give keeps and the document prints, from the projection assumptions of the firm. The review of advice: reasons to look at given advice again, which the platform finds once a day or a person writes, how each was closed, and the decision that no new advice was needed, by the settings of the firm; the firm works with it in the Adviser Portal, on a list with a count and on the Review page of a Customer. A firm works with the first four in the Adviser Portal: the tab Advice of a Customer, the advice records of the firm, the advice of an assignment on the page of an account, and that of an order. The Customer reads their own in the Customer Portal, and on the page of an account which advice its portfolio follows. A SystemAdmin writes the questionnaire, the projection assumptions, the review settings and the setting of the assign on the page Advice of a Tenant in the Back Office. What a model portfolio is for: the asset categories of an Instrument, the purpose of a portfolio and its asset mix, with pages in the Back Office and the Adviser Portal | §7, [advice-roadmap.md](roadmaps/advice-roadmap.md) |
| Managed funds | A managed fund as a record of a Tenant that owns accounts of its own, in a custody pool with its own bank account and its own account at a custodian; its deposits, orders, corporate actions and dividends; two reconciliations per pool. In no figure about Customers | [features/managed-funds.md](features/managed-funds.md) |
| Fund valuation | The net asset value of a managed fund for every UTC day, in its base currency: one stored record per fund and day with its lines, never changed, worked out by the valuation run from the stored valuations of the fund's accounts and the dividends that have gone ex. Read by day and as a series | [features/fund-valuation.md](features/fund-valuation.md) |
| Fund units | The unit of a managed fund: an Instrument of the catalog that a TenantAdmin sets up with a symbol and a launch price and that only the platform prices and moves. Dated pricing settings of a fund; a unit register of lines that issue and cancel units; a unit price for each pricing day, the net asset value of the day divided by the units on issue at the end of the day before, published as a final price row or held for a TenantAdmin, who releases it, states a net asset value that a second person approves, or passes the day over. A fund and the Accounts that hold its units wait at a held price, and a period is not closed past one | [features/fund-units.md](features/fund-units.md) |
| Fund dealing | Applications by amount and redemptions by units, by amount or of all the units, entered by an Adviser or a TenantAdmin for a Custodial account of a Customer and cancelled until the cut-off of their pricing day. Each keeps its cash or its units reserved and is dealt by the valuation run at the unit price of that day, with a line of the unit register. One dealing settlement per fund, pricing day and direction moves the money between the client money account and the fund bank account; what is not booked yet is a line of the fund valuation, an item of the bank reconciliation and, for a redemption, unsettled cash. Each deal makes a Unit Confirmation | [features/fund-dealing.md](features/fund-dealing.md) |
| Fund charges | The management fee of a managed fund, a dated rate in percent a year that a TenantAdmin sets, and the expenses of a fund, each an amount for a period of days that one TenantAdmin enters and a second approves. Each charge accrues for every calendar day in the valuation run and is a liability of the fund valuation, so it is in the unit price of its day. The management fee is paid from the fund bank account to the firm bank account after each calendar month, and an expense when a TenantAdmin asks. A payment has a `Fee` Transaction on the fund account from the bank's debit line. The management fee is a part of fee income and of the Fee Income Report | [features/fund-charges.md](features/fund-charges.md) |
| Pages of a managed fund | In the Adviser Portal, the funds of the firm with their valuations, unit prices, register, dealing, charges and settings, the three ways out of a held price, the forms of an application and a redemption, and a row of a fund on every page that lists accounts, orders, or bank and custodian records. In the Customer Portal, the fund and its last published price on a holding of units, and the Customer's applications and redemptions. In the Back Office, the bank accounts and the accounts at a custodian of a fund, the firm bank account, and the counts of a run about funds. The rich seed has a fund with a past | [adviser-portal/adviser-portal-managed-funds.md](adviser-portal/adviser-portal-managed-funds.md), [adviser-portal/adviser-portal-fund-dealing.md](adviser-portal/adviser-portal-fund-dealing.md), [adviser-portal/adviser-portal-fund-charges.md](adviser-portal/adviser-portal-fund-charges.md), [customer-portal/customer-portal-fund-units.md](customer-portal/customer-portal-fund-units.md), [backoffice/back-office-managed-funds.md](backoffice/back-office-managed-funds.md) |
| Pricing errors of a fund | The firm's record that the published unit price of one or more pricing days of a managed fund was wrong. A price check works a past day out again as the books stand now, beside its published price. A TenantAdmin states the net asset value each day should have had, the cause and the day it was found; the platform works out the correct price, every instruction that was dealt at a wrong one and what each account got too little or too much; and a second TenantAdmin approves whether the error is material. The published price stays. The valuation run applies a material error: units for an account that still holds some, money for one that does not, and a payment of the firm outside the platform when nothing can be posted. The firm pays the fund what it lost, matched by a reference. Two reports: a notice for each person who got too little, and the Pricing Error Report. The pages have no spec yet | [features/fund-pricing-errors.md](features/fund-pricing-errors.md) |
| Adviser Portal | The pages of TenantAdmin and Adviser for everything above; for a ComplianceOfficer, the Customers, the tab Due diligence and the Due Diligence Register; and the interface redesign ([adviser-portal-interface-roadmap.md](roadmaps/adviser-portal-interface-roadmap.md)) | [adviser-portal/](adviser-portal/README.md) |
| Customer Portal | A Customer's own accounts, net worth, value on a day, withdrawals, reports, advisory fees, performance and advice, all read-only except a report request | [customer-portal/](customer-portal/README.md) |
| Back Office | SystemAdmin pages: tenants, TenantAdmins, compliance officers, tenant configuration, the catalogs, the platform runs, the ledger check | [backoffice/](backoffice/README.md) |
| Hosting | The public showcase on a VPS, the smoke test, the demo tenant and its seeds | [deployment.md](deployment.md), [smoke-test.md](smoke-test.md), [features/production-hosting.md](features/production-hosting.md) |

---

## 4. Platform foundation

The rules are in the specs. This table says only what exists.

| Capability | What exists | Spec |
| --- | --- | --- |
| Schema | Versioned SQL under `database/schema/`, applied on startup and recorded in `SchemaVersions`. The default path does not drop the database. A local reset is explicit. | [database-design.md](database-design.md), ADR 0008 |
| Identity and session | Hosted login on `identity` (email, password, tenantCode). Authorization code + PKCE, refresh, logout and revocation on the OpenIddict default paths. `UserStatus` gates login. `/users/me` for the profile and the password. | [features/identity-auth.md](features/identity-auth.md), ADR 0014 |
| Session edge | One BFF per portal holds the tokens; the browser holds a cookie. | [features/bff-adviser-portal.md](features/bff-adviser-portal.md), [features/bff-customer-portal.md](features/bff-customer-portal.md), ADR 0016 |
| Tenants | `/tenants`: create, update, enable and disable, with the reporting currency and the tenant settings later slices added. | [features/tenants.md](features/tenants.md) |
| People | `/users/tenant-admins`, `/users/advisers`, `/users/customers`. A Customer has one Adviser. An Adviser caller may assign only self. A Customer has at most one due diligence record ([features/due-diligence-records.md](features/due-diligence-records.md)), and its party the evidence of identity: documents as fields, copies in a document store of their own on `webapi`, and verifications ([features/due-diligence-evidence.md](features/due-diligence-evidence.md)). A record is submitted and approved or declined by a second person with a risk rating from the Tenant's list; a Custodial account opens only for a Customer whose record is approved; a TenantAdmin can restrict a Customer ([features/due-diligence-decision.md](features/due-diligence-decision.md)). A record may be prepared and approved at the enhanced level, with the source of wealth, supporting documents and verifications of the address and of a source ([features/due-diligence-enhanced.md](features/due-diligence-enhanced.md)). Each party of a record is screened against lists of politically exposed persons and of sanctions, and a TenantAdmin decides each hit ([features/due-diligence-screening.md](features/due-diligence-screening.md)). An approved record gets review reasons, from a daily check or a person, which a new approval or a no-update decision closes ([features/due-diligence-review.md](features/due-diligence-review.md)). A Customer may be a company or a trust, with related parties on its record and one login that a party acting on its behalf holds ([features/due-diligence-entities.md](features/due-diligence-entities.md)). A person of the firm asks an identity check provider about a person of a record, a verification may rest on the answer, and an electronic verification says what links the person to the identity, open or complete ([features/due-diligence-identity-checks.md](features/due-diligence-identity-checks.md)). The `worker` raises alerts of account monitoring from five rules over what a Customer does on Custodial accounts, a person raises one by hand, a TenantAdmin closes them, and a TenantAdmin records a suspicion and whether the firm reported it ([features/account-monitoring.md](features/account-monitoring.md)). A TenantAdmin states and withdraws the end of the business relationship of a Customer, after which no account opens for the Customer and the item shows the keep-until day, and makes the due diligence file of a Customer ([features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md)). `/users/compliance-officers`: the people of a sixth role, `ComplianceOfficer`, whom a SystemAdmin manages; they hold the compliance permissions and read every Customer of the Tenant, and a Tenant that reserves compliance keeps those permissions from its TenantAdmins ([features/compliance-role.md](features/compliance-role.md)). `/reliance-arrangements`: the firms a Tenant relies on for due diligence and those that rely on it; a verification may rest on another firm's due diligence, with its verification records, and a holder of `due-diligence.file` makes a reliance file of an approved record for a firm that relies on the Tenant ([features/due-diligence-reliance.md](features/due-diligence-reliance.md)). | [features/tenant-admins.md](features/tenant-admins.md), [features/advisers.md](features/advisers.md), [features/customers.md](features/customers.md), [features/compliance-role.md](features/compliance-role.md), [features/due-diligence-reliance.md](features/due-diligence-reliance.md) |
| Currency catalog | Platform list, read-only over HTTP, held in memory by `ICurrencyCatalog`. | [features/currencies.md](features/currencies.md), ADR 0009 |
| Authorization | Named policies per endpoint, role → permission in code, scope checks in handlers. Roles and the tenant are JWT claims, not scopes. | ADR 0013 |
| Tenant isolation | Cross-tenant reads and writes fail as 404. Every tenant-scoped slice has isolation tests. | ADR 0005 |
| Background work | One `worker` host with Hangfire, and the outbox for events. | ADR 0017, [features/outbox.md](features/outbox.md) |

---

## 5. Ledger domain

One domain, built in slices. Item numbers stay, because other docs cite them.

| Item | Slice | Spec or plan | Landed |
| --- | --- | --- | --- |
| 1 | Instruments: the tenant instrument catalog | [features/instruments.md](features/instruments.md) | 2026-09-20 |
| 2 | Account container | [features/accounts.md](features/accounts.md) | 2026-09-21 |
| 3 | Posting: `/transactions` and cash legs. The cash ledger has no spec of its own | [features/posting.md](features/posting.md) | 2026-09-25 |
| 4 | Holdings, the securities ledger, Opening of holdings | [features/holdings.md](features/holdings.md) | 2026-10-11 |
| 5 | Buy / Sell / StockIn / StockOut | [features/buy-sell.md](features/buy-sell.md) | 2026-10-12 |
| 6 | Split / Bonus / Scrip | [features/split.md](features/split.md) | 2026-10-12 |
| 7 | Net-worth read model: `GET /net-worth` and `GET /users/customers/{id}/net-worth` | [features/net-worth.md](features/net-worth.md) | 2026-10-12 |
| 8 | Portfolios: model portfolios with a base currency and target weights. While an account is assigned, manual security trades are rejected. One Active assignment per Brokerage or Other account. A rebalance is a proposal confirmed by a person and traded through orders | [features/portfolios.md](features/portfolios.md), [features/rebalances.md](features/rebalances.md) | 2026-11-02 |
| 9 | Custody modes: every Account is `External` (assets held elsewhere, the platform records them) or `Custodial` (assets held and traded by the platform). The mode is on the Account, set at open and immutable. Five slices | [ADR 0020](adr/0020-account-custody-mode.md); [features/account-custody-mode.md](features/account-custody-mode.md), [features/custody-modes.md](features/custody-modes.md), [features/tenant-custody-modes.md](features/tenant-custody-modes.md), [features/external-caller-numbers.md](features/external-caller-numbers.md), [features/custody-mode-grouping.md](features/custody-mode-grouping.md) | 2026-11-17 to 2026-11-19 |
| 10 | Custodial flows: each step replaces a hand entry on a Custodial account with a flow. The outside parties are behind ports and driven by the simulator ([ADR 0021](adr/0021-outside-parties-behind-ports.md)) | [custodial-roadmap.md](roadmaps/custodial-roadmap.md); its §13 lists each step with its spec | 2026-11-19 to 2026-11-25 (steps 1 to 15 and 17); step 16, the end-to-end run, by hand, accepted 2026-12-07 |
| 11 | Ledger replay and period close: the ledger check and replay, backdated entries, reverse in any order, the cost on a past day, period close, booking on the outside date, then the follow-ups and pages | [ledger-replay-roadmap.md](roadmaps/ledger-replay-roadmap.md) (LR1 to LR7 and its §10.3 steps 1 to 8) | 2026-11-29 to 2026-12-01 |
| 12 | Type-specific create routes: every hand-entered type has its own `POST /transactions/{action}` route; `POST /transactions` is removed | [features/transaction-create-routes.md](features/transaction-create-routes.md) | 2026-12-06 |
| 13 | Leg accounts, internal transfers between two Accounts of one Customer, and FX conversions | [features/leg-accounts.md](features/leg-accounts.md), [features/internal-transfers.md](features/internal-transfers.md), [features/fx-conversions.md](features/fx-conversions.md) | 2026-11-10 to 2026-11-11 |

### 5.1 Account types

**Account type is a capability gate, not a separate product module.** Do not use Other as a stand-in for Property or Credit.

| Type | Status | Means | Cash book | Holdings (any Instrument) | Net worth |
| --- | --- | --- | --- | --- | --- |
| Bank | Open | Deposit-style cash at a bank (current / savings and similar). Not “the bank as an institution”. | Yes | Forbidden | Asset = cash |
| Cash | Open | Physical or not-yet-banked cash | Yes | Forbidden | Asset = cash |
| Brokerage | Open | Equities, funds, ETFs, and similar | Yes | Allowed | Asset = cash + holding market value |
| Other | Open | Catch-all. Not a substitute for Property or Credit. | Yes | Allowed | Asset = cash + holding market value |
| Property | Reserved | Real property held as instruments in this account | Yes | Allowed | Asset = cash + holding market value |
| Credit | Reserved | Cards and loans | Yes; may be negative | Forbidden | Liability = cash |

- Open types can be selected when an Account is opened. Reserved names cannot. They keep their row so that a later function can add them without reshaping Account.
- “No holdings” means **no Holding of any Instrument**, not only listed equities.
- `Account.Type` is immutable after open.
- `Account.Currency` is the cash-book currency and is immutable after open.
- Non-cash value lives only on holdings. Do not add a hand-edited account-level `CurrentValue`.
- There are no Credit accounts, so posted cash must not go negative. The Credit exception stays written for the reserved type; do not invent a second cash rule later.
- The instrument catalog is not an Adviser Portal page. It is a picker on write forms; it is managed in the Back Office ([backoffice/back-office-instruments.md](backoffice/back-office-instruments.md)) and Scalar.

### 5.2 Locked way of thinking

- Do not ship one `Type` row that pretends to be both cash and securities. Think cash legs and security legs.
- Booked rows are not `UPDATE`/`DELETE`. A correction is a full reversal posting.
- After a posting, cash must not go negative on non-Credit accounts.
- Day-to-day holding quantity and cost are not edited by hand. Opening is the only direct write of quantity and cost.
- Splits / bonus / scrip are security-only postings (no cash, total cost unchanged). The client sends the new total quantity. Do not fake them with manual holding edits or with `StockIn` / `StockOut` ([features/split.md](features/split.md)). On a Custodial account a split, consolidation or bonus comes from a corporate action, which posts the quantity change from a ratio ([features/corporate-actions.md](features/corporate-actions.md)); the hand entry stays for External accounts.
- Same-currency FX is 1. Cross-currency is never treated as 1.
- Customer has no ledger-write policy. Disabling a Customer is rejected while an account is still open.
- An Account closes only with zero cash and no holdings.
- An Account belongs to one Customer or to one managed fund, for good. A figure about Customers reads the Accounts of Customers only, and nothing that reads one custody pool counts another ([features/managed-funds.md](features/managed-funds.md) R10, R16, R35).

### 5.3 Conventions

- **SystemAdmin on ledger APIs.** Ledger resource APIs grant SystemAdmin the same write surface as TenantAdmin, and read. The caller has no `TenantId`; list and create take the target tenant’s PublicId. Get / update / disable by resource PublicId may cross tenants. Cross-tenant 404 applies to TenantAdmin and Adviser only. The Adviser Portal has no SystemAdmin screens; SystemAdmin uses the Back Office and Scalar. The people routes `/users/advisers` and `/users/customers` stay closed to SystemAdmin.
- **Test seed per slice.** Each Feature Spec adds rows to a dedicated Development / TestAppHost seeder (`TestSeed`). Not a schema script. Not production. Idempotent on natural keys. Functional tests still create their own isolation data; the seeder is for local Scalar and host smoke.

### 5.4 Where the ledger shapes are locked

Do not invent tables from this document; read the spec.

| Shape | Spec |
| --- | --- |
| Transaction header and cash legs | [features/posting.md](features/posting.md) |
| Holdings and their Opening | [features/holdings.md](features/holdings.md) |
| Buy / Sell / StockIn / StockOut | [features/buy-sell.md](features/buy-sell.md) |
| Split / Bonus / Scrip: new total quantity, total cost unchanged, no ratio on the hand entry | [features/split.md](features/split.md) |
| Net worth now: per-currency arrays, with `folded` into the reporting currency | [features/net-worth.md](features/net-worth.md), [features/net-worth-breakdown-fold.md](features/net-worth-breakdown-fold.md) |
| Daily snapshots: the stored valuations | [features/valuation-run.md](features/valuation-run.md) |
| Historical series: funds under management, and net worth and the Adviser Balances Report on a past date | [features/valuation-history.md](features/valuation-history.md) |

---

## 6. Reports

- Background worker: one Aspire resource `worker` hosting Hangfire (ADR 0017), for reports and all later asynchronous work. Not one project per task type.
- The report catalog is a platform table that SystemAdmin manages. A tenant can use a report only with a grant. New tenants are not auto-granted. A report has a scope: Customer, Book or Tenant. Requests are manual or recurring. A recurring schedule may name a schedule period, the last month, quarter, half year or year, which each run turns into two dates ([features/report-schedule-period.md](features/report-schedule-period.md)). PDFs are built in code with QuestPDF. The rules, the policies and the routes are in [features/reports.md](features/reports.md).
- A Customer-scoped report that takes a batch (the Customer Statement and the Performance Report) can be made for every Customer it is turned on for, by hand or by a schedule for every Customer: a report batch, one execution per Customer, which a TenantAdmin reads and retries ([features/report-batches.md](features/report-batches.md)). Every report is off for every Customer until a TenantAdmin turns it on.
- A report can be of the firm about itself: the Funds Under Management Report prints the movement of funds under management of the whole Tenant over a period, a read with its own route, `GET /net-worth/funds-under-management/movement`, for whoever may read the series of funds under management ([features/funds-under-management-report.md](features/funds-under-management-report.md)).
- The Fee Income Report is the second: it prints the fee income of the whole Tenant over a period, a read with its own route, `GET /fees/income`, for whoever holds `fees.read`; every figure is a sum of records the platform keeps, counted on the day the record says ([features/fee-income-report.md](features/fee-income-report.md)).
- The Custodian Reconciliation Report is the third: it prints one stored custodian reconciliation of one safekeeping account, the run a TenantAdmin names or the newest one, by hand or by a schedule after the daily run; it starts no run and prints the run as its route gives it ([features/custodian-reconciliation-report.md](features/custodian-reconciliation-report.md)).
- The Due Diligence Register is the fourth: one line per Customer of the firm as the platform holds them when it is made, and counts of a year that ends on a day the firm names, or on the day before a scheduled run; it prints counts, not the answers of the firm's annual report ([features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md)).
- A report can be made by an event: a domain event goes through the outbox to a handler on the `worker`, which stores an execution with an event key, so each document is made once. The first is the Trade Confirmation ([features/trade-confirmation.md](features/trade-confirmation.md)).
- Platform caches: [features/fx-rates.md](features/fx-rates.md) (ADR 0019) is an hourly job into `FxRates`. [features/instrument-prices.md](features/instrument-prices.md) runs daily at 12:00 UTC into `InstrumentPrices`.

The twelve catalog reports:

| Report | Scope | Spec |
| --- | --- | --- |
| Customer Transactions Report | Customer | [features/reports.md](features/reports.md) |
| Adviser Balances Report | Book | [features/reports.md](features/reports.md) |
| Bank Reconciliation Report | Tenant | [features/bank-reconciliation.md](features/bank-reconciliation.md) |
| FIF Report: one New Zealand tax year that has ended; manual only | Customer | [features/fif-report.md](features/fif-report.md) |
| Tax Year Income Summary: the dividends and interest of one tax year that has ended; manual only | Customer | [features/income-summary.md](features/income-summary.md) |
| Performance Report: the time-weighted and the money-weighted return over a period of days; manual, or scheduled by a schedule period; the first report that draws a chart | Customer | [features/performance-report.md](features/performance-report.md) |
| Customer Statement: what the firm held for one Customer at the end of a period and every entry of the period, with the fees and a total; manual, or scheduled by a schedule period | Customer | [features/customer-statement.md](features/customer-statement.md) |
| Trade Confirmation: a page per fill of an order, and a cancellation notice when the broker takes a confirmed trade back; made by an event only, for a Customer it is turned on for | Customer | [features/trade-confirmation.md](features/trade-confirmation.md) |
| Funds Under Management Report: how the funds under management of the firm moved over a period, per currency and per Adviser, with the largest payments and a chart; manual, or scheduled by a schedule period; the first report of the firm about itself | Tenant | [features/funds-under-management-report.md](features/funds-under-management-report.md) |
| Fee Income Report: the advisory fee of the firm over a period, accrued, billed, collected, waived and unpaid at each end, and the brokerage charged, per currency, per Adviser and per Customer, with the charges by billing month and the fees taken to date; manual, or scheduled by a schedule period; the second report of the firm about itself | Tenant | [features/fee-income-report.md](features/fee-income-report.md) |
| Custodian Reconciliation Report: one stored custodian reconciliation of one safekeeping account, the run named or the newest, every line under its class; manual, or scheduled after the daily run | Tenant | [features/custodian-reconciliation-report.md](features/custodian-reconciliation-report.md) |
| Due Diligence Register: every Customer of the firm on one line with the state of the due diligence record, the level, the risk rating, the days of the approvals and the reviews, the marks and the keep-until day, and counts of the Customers of a year beside the questions of the annual report; manual, or scheduled yearly; the fourth report of the firm about itself | Tenant | [features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md) |

---

## 7. Not built

Not built, and not decided. A row with a section in [future-plans.md](future-plans.md) is discussed there.

- Invitation and activation delivery, forgot password. The seams exist (§0).
- MFA, self-registration, social login, an external IdP or SSO. An external IdP (for example Entra) would attach only to the authorization server `identity`.
- KYC / AML. The tax profile of a Customer exists: tax residency and whether the firm holds the IRD number ([features/interest-run.md](features/interest-run.md)). The IRD number itself is not stored. Customer due diligence is planned in [kyc-roadmap.md](roadmaps/kyc-roadmap.md) (`note`); its first item, the due diligence record of a Customer, is built ([features/due-diligence-records.md](features/due-diligence-records.md), landed 2026-12-12): who a Customer is and why they are with the firm, written by an Adviser or a TenantAdmin and read by the Customer, with what is still missing. It verifies nothing, nobody approves it and it stops no flow. Its second item, the evidence of identity, is built ([features/due-diligence-evidence.md](features/due-diligence-evidence.md), landed 2026-12-14): the documents a firm saw, copies of them and who verified what, with what is still unverified on each party. The platform judges no document, and nothing depends on what is unverified. Its third item, the decision and the gate, is built ([features/due-diligence-decision.md](features/due-diligence-decision.md), landed 2026-12-14): a second person approves a record with a risk rating from the Tenant's list, a Custodial account opens only for an approved Customer, and a TenantAdmin can restrict a Customer. The platform computes no rating. Its fourth item, the pages, is built ([adviser-portal/adviser-portal-due-diligence.md](adviser-portal/adviser-portal-due-diligence.md) and [customer-portal/customer-portal-due-diligence.md](customer-portal/customer-portal-due-diligence.md), landed 2026-12-14): the staff write, decide and restrict on the tab Due diligence of the Adviser Portal, and a Customer reads their details and the status on the Profile page. So customer due diligence is built for one person, with its pages; the rest of the roadmap is planned. Its fifth item, enhanced due diligence, is built on the server ([features/due-diligence-enhanced.md](features/due-diligence-enhanced.md), landed 2026-12-14): the enhanced level of a record, the source of wealth, supporting documents and a verification of the address and of a source, three indicators kept on each decision, a permission of its own for an approval at that level, and a rating of the Tenant's list that needs it. No flow reads the level. Its pages are built ([adviser-portal/adviser-portal-due-diligence-enhanced.md](adviser-portal/adviser-portal-due-diligence-enhanced.md), landed 2026-12-17): the level, the enhanced part and the source of wealth on the form of the record and the tab Due diligence, supporting documents, verifications of the address and of a source, and an approval at the enhanced level on the decision card. Its sixth item, screening for politically exposed persons and sanctions, is built on the server ([features/due-diligence-screening.md](features/due-diligence-screening.md), landed 2026-12-15): a screening provider behind a port, which the simulator plays, a screening of each party on submit, on a repeat and on request, or an own search a person records, hits that a TenantAdmin decides with the four-eyes rule for "not a match", an approval that waits for them, and what a match leads to: the enhanced level for a politically exposed person, a restriction for a sanctions list. Its pages are built ([adviser-portal/adviser-portal-due-diligence-screening.md](adviser-portal/adviser-portal-due-diligence-screening.md), landed 2026-12-17): the state of the screening on the tab Due diligence, a Screening page for each Customer with the four actions on a hit, "Ask again" and an own search, what holds an approval on the decision card, and the list of the firm's hits in a nav group Compliance with its count. Its seventh item, ongoing due diligence, is built on the server ([features/due-diligence-review.md](features/due-diligence-review.md), landed 2026-12-15): review reasons of an approved record that the `worker` raises once a day or a person raises by hand, a date of the next review by the risk rating, and two ways to close a reason, a new approval or one person's decision that no update is needed; a list of the firm's reasons and a mark on the Customers list. A record that is due for review stops nothing. Its pages are built ([adviser-portal/adviser-portal-due-diligence-review.md](adviser-portal/adviser-portal-due-diligence-review.md), landed 2026-12-18): that a record is due and why on the tab Due diligence, a Review page with "Raise a reason", "Check now" and the no-update decision, what an approval closes on the decision card, the mark and the filter on the Customers list, and the list Review reasons with its count, for an Adviser too. Its eighth item, companies, trusts and the people behind them, is built on the server ([features/due-diligence-entities.md](features/due-diligence-entities.md), landed 2026-12-15): a Customer may be a company or a trust, with the entity as the Customer party and related parties behind it, each with positions, a beneficial ownership that the firm states and an authority to act; the record asks the Customer, the beneficial owners and the people acting on behalf for particulars, verifications and a screening, and the others for a name; a trust and a company with a nominee are prepared at the enhanced level; a company has its own RWT rates, and a company or a trust gets no FIF report. Its pages are built ([adviser-portal/adviser-portal-due-diligence-entities.md](adviser-portal/adviser-portal-due-diligence-entities.md), landed 2026-12-18): the kind of holder and an entity on the form of the record, a form and a page for each related party with its evidence, the related and the former parties on the tab, and the rates of a company on the tax profile form. Its ninth item, electronic identity verification, is built on the server ([features/due-diligence-identity-checks.md](features/due-diligence-identity-checks.md), landed 2026-12-16): a person of the firm asks the Tenant's identity check provider, which the simulator plays, about a person of a record with a stated consent, the `worker` sends it and keeps the answer, one result per source; a verification may rest on answered checks, an electronic verification says what links the person to the identity that was checked, open or complete, and a first deposit can complete a link by first payment. The platform asks for no check by itself and reads no result. Its pages are built ([adviser-portal/adviser-portal-due-diligence-identity-checks.md](adviser-portal/adviser-portal-due-diligence-identity-checks.md), landed 2026-12-18): the checks of a person with what each source said, "Ask for a check" and "Cancel", the checks and the link on the form of a verification, "Complete the link" with the choice of a deposit, and an open link where a person decides. Its tenth item, account monitoring, is built on the server ([features/account-monitoring.md](features/account-monitoring.md), landed 2026-12-16): the `worker` checks the new deposits, withdrawals and in-kind transfers of each Tenant every 15 minutes and raises an alert of a Customer once per rule and fact, from five rules whose numbers follow the band of the risk rating; a person raises one by hand; a TenantAdmin closes alerts, and one that is not explained makes the approved record due for review; a TenantAdmin records a suspicion and whether the firm reported it, and the platform sends nothing. An alert stops nothing. Its pages are built ([adviser-portal/adviser-portal-account-monitoring.md](adviser-portal/adviser-portal-account-monitoring.md), landed 2026-12-18): the alerts of the firm with a count and their closing, "Tell the firm" on the customer page, the account activity beside the expectation, and the suspicion records. Its eleventh and last item, the file and the register, is built ([features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md), landed 2026-12-17): a TenantAdmin states the end of a business relationship, after which no account opens for the Customer and the day until which the records are kept is shown; a TenantAdmin makes the due diligence file of one Customer, as a PDF or as an archive with the copies, which the platform does not store; and the Due Diligence Register, a twelfth catalog report, lists every Customer with the state of the record and counts the Customers of a year beside the questions of the annual report. Nothing is removed by a date. The pages of the file and of the end are built ([adviser-portal/adviser-portal-due-diligence-file.md](adviser-portal/adviser-portal-due-diligence-file.md), landed 2026-12-18): the end of a relationship in the header and on the tab with its two actions, no account while an end is in force said before a form is sent, and the file made on the tab with the files made. Every item of the roadmap's order now has a spec. Of its candidates KY12 to KY16, KY15, a compliance role, is built ([features/compliance-role.md](features/compliance-role.md), landed 2026-12-17): a role `ComplianceOfficer` that a SystemAdmin creates, in the Back Office, and that signs in to the Adviser Portal; the seven permissions of the roadmap and one for the Due Diligence Register as one set; and a setting of the Tenant that reserves the set to that role, so that no firm administrator decides on a due diligence record or reads a rating, a hit, an alert or a suspicion record. KY14, due diligence done by someone else, is built ([features/due-diligence-reliance.md](features/due-diligence-reliance.md), landed 2026-12-17): a reliance arrangement with another firm, a verification by reliance with its verification records, and a reliance file for a firm that relies on the Tenant's firm. Its pages are built ([adviser-portal/adviser-portal-due-diligence-reliance.md](adviser-portal/adviser-portal-due-diligence-reliance.md), landed 2026-12-18): the reliance arrangements of the firm in the group Compliance, the method "Another firm verified" on the form of a verification, the verification records under a verification with the request and the receipt, the marks of a party that rests on another firm, and a file for another firm in the section of the due diligence file. The other three have none. The account pages that KY15 left for a ComplianceOfficer are built ([adviser-portal/adviser-portal-compliance-officer-accounts.md](adviser-portal/adviser-portal-compliance-officer-accounts.md), landed 2026-12-18): the accounts and the bank accounts of a Customer, the page of an account and the pages of a Transaction, a withdrawal and a transfer, read only. The settings of a Tenant for due diligence and the lists of screening and identity check connections have their Back Office pages ([backoffice/back-office-due-diligence.md](backoffice/back-office-due-diligence.md), landed 2026-12-18): a page "Due diligence settings" of a Tenant with a Save per group, and a page "Due diligence providers".
- Households and joint accounts. A trust or a company as a Customer is built for due diligence ([features/due-diligence-entities.md](features/due-diligence-entities.md), landed 2026-12-15): what it is and who is behind it. Its tax, beyond the RWT rates of a company, is not built: the tax-year features are those of one person.
- Advice documents / SoA, and what an advice rests on: a fact find, a risk profile, suitability. Planned in [advice-roadmap.md](roadmaps/advice-roadmap.md) (`note`), whose answers were confirmed on 2026-12-22. Its first item, the fact find of a Customer, is built ([features/fact-finds.md](features/fact-finds.md), landed 2026-12-22). Its second, the risk profile of a Customer from the firm's questionnaire, is built too ([features/risk-profiles.md](features/risk-profiles.md), landed 2026-12-22). Its third, what a model portfolio is for, is built too ([features/portfolio-purpose.md](features/portfolio-purpose.md), landed 2026-12-23): the asset categories of an Instrument, and the purpose and the asset mix of a portfolio. Its fourth, the advice record, is built too ([features/advice-records.md](features/advice-records.md), landed 2026-12-23): what the firm advised a Customer, with recommendations for accounts, the profile match of each recommended portfolio, and a give that keeps what the advice rested on. Its fifth, an assignment that follows advice, is built too ([features/advice-assignments.md](features/advice-assignments.md), landed 2026-12-23): the advice link of an assignment, a Tenant setting that makes advice a condition of the assign, and the history of an account's assignments. Its sixth, the pages in the Adviser Portal, the Customer Portal and the Back Office, is built too (four portal specs, landed 2026-12-23). Its seventh, disclosure, is built too ([features/advice-disclosure.md](features/advice-disclosure.md), landed 2026-12-23): the disclosure statement of a firm in seven sections with versions, the adviser statement of an Adviser, a disclosure line each time a Customer is given disclosure, what a Customer has and has not been given, and a Tenant setting under which an advice record is given only after the disclosure of the first stage. Its pages in the Back Office, the Adviser Portal and the Customer Portal are built too (three portal specs, landed 2026-12-24). Its eighth, the advice document, is built too ([features/advice-document.md](features/advice-document.md), landed 2026-12-23): a catalog report made by an event when an advice record is given, a PDF of the record as it was given with what it rests on, the fees of the given day and the firm's disclosure statement, made once for every Customer of a Tenant that has the grant. Its ninth, the projection of a goal, is built too ([features/goal-projections.md](features/goal-projections.md), landed 2026-12-23): an estimate of what the money that counts towards a goal may be worth on its day, in today's money, from the firm's own projection assumptions, as a part of an advice record that the give keeps and the document prints. Its tenth and last, the review of advice, is built too ([features/advice-review.md](features/advice-review.md), landed 2026-12-24): reasons to look at given advice again, a daily check, a no-new-advice decision and the firm's settings for both. Every item of the order is built; the candidates have no spec.
- A managed fund of the firm: unit pricing, a register of units, the tax of a PIE (future-plans §15). Planned in [managed-fund-roadmap.md](roadmaps/managed-fund-roadmap.md) (`note`). Its first item, the fund and its accounts, is built and is in §3 ([features/managed-funds.md](features/managed-funds.md), accepted and landed 2026-12-25, with [ADR 0023](adr/0023-accounts-of-a-managed-fund.md)): a managed fund of a Tenant that owns fund accounts, in a custody pool of its own with its own bank account and account at a custodian, counted in no figure about Customers. The answers of the roadmap's §8 that it writes as rules are confirmed; no other is. Its second item, the net asset value of a day, is built and is in §3 too ([features/fund-valuation.md](features/fund-valuation.md), accepted 2026-12-25, landed 2026-12-26): one stored fund valuation per managed fund and day, in the fund's base currency, from the stored valuations of the fund's accounts and a line for each dividend that has gone ex, worked out by the valuation run as a second step and never changed. Q6 of the roadmap is confirmed with it, and Q7 as it refines it. Its third item, the unit, the register and the unit price, is built and is in §3 too ([features/fund-units.md](features/fund-units.md), accepted 2026-12-25, landed 2026-12-26): a unit as an Instrument of the catalog that the platform creates and prices, a unit register of lines that issue and cancel units, and a unit price for each pricing day, the net asset value of the day divided by the units on issue at the end of the day before, published as a final price row or held for a TenantAdmin. Q1, Q8 and Q10 of the roadmap are confirmed with it, Q12 for a price, and the setting of Q7. Its fourth item, applications and redemptions, is built and is in §3 ([features/fund-dealing.md](features/fund-dealing.md), accepted 2026-12-26, landed 2026-12-26): an application by amount and a redemption by units, by amount or of all the units, dealt by the valuation run at the unit price of a pricing day whose cut-off is after the entry, with a dealing settlement that moves the money between the client money account and the fund bank account, and a Unit Confirmation. Q5 and Q9 of the roadmap are confirmed with it. Its fifth item, the management fee, is built and is in §3 ([features/fund-charges.md](features/fund-charges.md), accepted and landed 2026-12-26): a management fee as a dated rate on the assets of each day and the expenses of a fund, accrued by the day inside the net asset value and paid from the fund bank account to a bank account of the firm's own. Q13 and Q14 of the roadmap are confirmed with it. Its sixth item, the pages, is built and is in §3, by five portal specs accepted and landed 2026-12-27, for the Adviser Portal, the Customer Portal and the Back Office: [adviser-portal/adviser-portal-managed-funds.md](adviser-portal/adviser-portal-managed-funds.md), [adviser-portal/adviser-portal-fund-dealing.md](adviser-portal/adviser-portal-fund-dealing.md), [adviser-portal/adviser-portal-fund-charges.md](adviser-portal/adviser-portal-fund-charges.md), [customer-portal/customer-portal-fund-units.md](customer-portal/customer-portal-fund-units.md) and [backoffice/back-office-managed-funds.md](backoffice/back-office-managed-funds.md). Its seventh item, pricing errors, is built and is in §3 ([features/fund-pricing-errors.md](features/fund-pricing-errors.md), accepted 2026-12-27, landed 2026-12-27): a pricing error that records the correct price of a day beside the published one, a price check of a past day, compensation by units or by money for those who dealt at a wrong price and got too little, a payment of the firm into the fund for what the fund lost, a notice and a report. Q11 and the rest of Q12 of the roadmap are confirmed with it. Its eighth item, the income of the fund, is open ([features/fund-income.md](features/fund-income.md), accepted 2026-12-27, not landed): tax settings in which the firm states the day from which a fund is a multi-rate PIE, and the income of the fund for each day from then on, in lines: the amount of the fair dividend rate periodic method for each holding under the foreign investment fund rules, dividends with their credits, interest, the fund charges as deductions, and beside them what is not income. Q15 and Q17 of the roadmap are confirmed with it. No other item has a spec.
- A benchmark beside a return, contribution and attribution, risk figures ([performance-roadmap.md](roadmaps/performance-roadmap.md) §7; future-plans §16).
- Real custody and bank connections. Custodial accounts reach the outside parties through ports, driven by the simulator (§5 item 10).
- Live (real-time) market data and live FX.
- Cross-currency security trades and multi-currency cash in one Account (future-plans §5, §11).
- Opening Property or Credit accounts: property address and appraisal, credit limits and billing cycles, linking a loan to a property (future-plans §13).
- GST on the advisory fee, a fee sweep, other standalone fees (future-plans §10).
- Automatic rebalance, a login for showcase visitors, an Adviser mobile app, platform billing (future-plans §2, §6, §7, §8).
- NZ regulation and record retention. For customer due diligence a day is built and acted on by nothing: the keep-until day of a Customer who has left, shown on the Customer item, in the due diligence file and in the Due Diligence Register ([features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md), landed 2026-12-17). The removal after it is candidate KY16 of [kyc-roadmap.md](roadmaps/kyc-roadmap.md).
- Per-tenant currency allow-lists, currency write APIs.
- Audit query, custom role tables.
- Avatars, in-app notifications.

Out by decision. Reopen only with an ADR:

- Subdomain tenant resolution.
- Database-per-tenant or schema-per-tenant.
- A separate identity SQL database.
- A Customer without an `ApplicationUser`.
- The Resource Owner Password Credentials grant.
- A custom resource-API login that issues tokens.
- A public OIDC client for a portal. Every portal client is confidential (§0).
- A general ledger module in the Customer ledger (§8).

---

## 8. Business domain roadmap

Decided in discussion (2026-11-15): pause new technical infrastructure and move to the business side of the wealth platform. MyWealthV2 stays a learning project. The goal is finance domain knowledge for a developer, shown by reports that follow real rules, not a release.

Scope of the direction. It holds for later business work too:

- **Jurisdiction:** New Zealand. Rule sources are IRD guidance, the FMA and the GIPS standards. Each tax rule is checked against the primary source when its spec is written. This document does not settle any rate or threshold.
- **Focus:** algorithmic topics first, where published worked examples can become tests. Content-type reports (what a client statement must contain, adviser conduct duties) come later. The client statement and the reports of the firm were then planned in [reports-roadmap.md](roadmaps/reports-roadmap.md), and every item of its order has landed (2026-12-11); adviser conduct duties stay in [future-plans.md](future-plans.md) §10.
- **Not the main line:** a general ledger. A one-off exercise that maps existing postings to debit and credit entries and a trial balance may check that the ledger is consistent. It does not add a GL module.
- **Working method:** work each topic out by hand in a spreadsheet with a real or synthetic data set before its spec is written. The worked numbers become the tests.

Fees are two topics. A **trade fee** is an extra cash leg on a Transaction (brokerage on a trade, FX spread, transfer fee); it depends only on posting. An **advisory fee** is computed over a period from account value, then posted as its own Transaction; it depends on historical valuation.

The six steps. Each depended only on earlier steps. All have landed. No seventh step is decided; what these steps left open is in [future-plans.md](future-plans.md) §10.

| Step | Topic | Where it lives | Landed |
| --- | --- | --- | --- |
| 1 | Trade fee leg | [features/trade-fees.md](features/trade-fees.md) | 2026-11-15 |
| 2 | Income events: interest, dividends, their tax | [features/interest-run.md](features/interest-run.md) and [features/dividends.md](features/dividends.md) for Custodial accounts; [features/external-income.md](features/external-income.md) for External accounts | 2026-11-27 |
| 3 | Historical valuation (V1 to V4) | [valuation-roadmap.md](roadmaps/valuation-roadmap.md) | 2026-11-26 |
| 4 | Advisory fee (AF1 to AF4) | [advisory-fee-roadmap.md](roadmaps/advisory-fee-roadmap.md) | 2026-12-02 |
| 5 | Performance report (PF1 to PF4) | [performance-roadmap.md](roadmaps/performance-roadmap.md) | 2026-12-06 |
| 6 | FIF tax report (TR1 to TR6) | [fif-roadmap.md](roadmaps/fif-roadmap.md) | 2026-11-29 |

---

## 9. Locked conventions

- List page size is locked in tenants and reused by every people list: page 1, size 20, max 100. People lists use `enabledOnly` like currencies.
- Locked in identity-auth: `AspNetUsers.UserName` = Domain `Users.PublicId`; a uniform login failure; hosted login is Razor Pages at `/login`; access lasts 15 minutes; refresh lasts 14 days absolute.
- A further ledger slice is built from a new Feature Spec, not from ADR 0011 alone.

---

## History

| Date | Change |
| --- | --- |
| 2026-12-26 | MF3 landed: a row "Fund units" in §3, and the row of §7 |
| 2026-12-26 | MF2 landed: a row "Fund valuation" in §3, and the row of §7 |
| 2026-12-25 | MF1 landed: a row "Managed funds" in §3, the owner of an Account in §5.2, and the row of §7 |
| 2026-12-25 | §7: the row "A managed fund of the firm" names the spec in review of the roadmap's first item ([features/managed-funds.md](features/managed-funds.md)). Nothing is built and no rule changed |
| 2026-12-25 | §7: the row "A managed fund of the firm" names the spec in review of the roadmap's second item, MF2 ([features/fund-valuation.md](features/fund-valuation.md)). Nothing is built and no rule changed |
| 2026-12-25 | §7: the row "A managed fund of the firm" names the spec of the roadmap's first item, MF1, accepted on that day and not built, with ADR 0023. No rule changed |
| 2026-12-25 | §7: the row "A managed fund of the firm" names the spec of the roadmap's second item, MF2, accepted on that day and not built ([features/fund-valuation.md](features/fund-valuation.md)). No rule changed |
| 2026-12-25 | §7: the row "A managed fund of the firm" names the spec in review of the roadmap's third item, MF3 ([features/fund-units.md](features/fund-units.md)). Nothing is built and no rule changed |
| 2026-12-25 | §7: the row "A managed fund of the firm" points to the managed fund roadmap ([roadmaps/managed-fund-roadmap.md](roadmaps/managed-fund-roadmap.md), `note`). Nothing is built and no rule changed |
| 2026-12-24 | §7: the pages of disclosure of the Customer Portal landed ([customer-portal/customer-portal-disclosure.md](customer-portal/customer-portal-disclosure.md)), and with them every page of the roadmap's seventh item. No rule changed |
| 2026-12-24 | §7: the pages of disclosure of the Adviser Portal landed ([adviser-portal/adviser-portal-disclosure.md](adviser-portal/adviser-portal-disclosure.md)), and disclosure in the rich seed. No rule changed |
| 2026-12-24 | §7: the pages of disclosure of the Back Office landed ([backoffice/back-office-disclosure.md](backoffice/back-office-disclosure.md)). No rule changed |
| 2026-12-24 | §7: the three portal specs for the pages of disclosure (AD7) are accepted and not landed. No rule changed |
| 2026-12-24 | §7: the row "Advice documents / SoA" names the three portal specs in review for the pages of the roadmap's seventh item, AD7, disclosure ([backoffice/back-office-disclosure.md](backoffice/back-office-disclosure.md), [adviser-portal/adviser-portal-disclosure.md](adviser-portal/adviser-portal-disclosure.md), [customer-portal/customer-portal-disclosure.md](customer-portal/customer-portal-disclosure.md)). Nothing of them is built and no rule changed |
| 2026-12-24 | §7: the row "Advice documents / SoA" no longer points to §14 of future-plans, whose direction has landed. The rows of 2026-12-23 below stand in their order. No rule changed |
| 2026-12-24 | §3, §7: the review of advice landed ([features/advice-review.md](features/advice-review.md)), and with it every item of the order of the advice roadmap. The row "Advice" of §3 names it. No rule changed |
| 2026-12-24 | §7: the row "Advice documents / SoA" names the spec of the roadmap's tenth item, AD10, the review of advice ([features/advice-review.md](features/advice-review.md)), accepted and not landed. Nothing of it is built and no rule changed |
| 2026-12-24 | §7: the row "Advice documents / SoA" names the spec in review of the roadmap's tenth item, AD10, the review of advice ([features/advice-review.md](features/advice-review.md)). Nothing of it is built and no rule changed |
| 2026-12-23 | §3, §7: the projection of a goal landed ([features/goal-projections.md](features/goal-projections.md)). The row "Advice" of §3 names it. No rule changed |
| 2026-12-23 | §7: the row "Advice documents / SoA" names the spec of the roadmap's ninth item, AD9, the projection of a goal ([features/goal-projections.md](features/goal-projections.md)), accepted on that day and not built. No rule changed |
| 2026-12-23 | §7: the row "Advice documents / SoA" names the spec in review of the roadmap's ninth item, AD9, the projection of a goal ([features/goal-projections.md](features/goal-projections.md)). Nothing of it is built and no rule changed |
| 2026-12-23 | §3, §7: the advice document landed ([features/advice-document.md](features/advice-document.md)). The row "Advice" of §3 names it. No rule changed |
| 2026-12-23 | §3, §7: disclosure for advice landed ([features/advice-disclosure.md](features/advice-disclosure.md)). The row "Advice" of §3 names it. No rule changed |
| 2026-12-23 | §7: the row "Advice documents / SoA" names the spec of the roadmap's eighth item, AD8, the advice document ([features/advice-document.md](features/advice-document.md)), accepted on that day and not built. No rule changed |
| 2026-12-23 | §7: the row "Advice documents / SoA" names the spec in review of the roadmap's eighth item, AD8, the advice document ([features/advice-document.md](features/advice-document.md)). Nothing of it is built and no rule changed |
| 2026-12-23 | §7: the row "Advice documents / SoA" names the spec of the roadmap's seventh item, AD7, disclosure ([features/advice-disclosure.md](features/advice-disclosure.md)), accepted on that day and not built. No rule changed |
| 2026-12-23 | §7: the row "Advice documents / SoA" names the spec in review of the roadmap's seventh item, AD7, disclosure ([features/advice-disclosure.md](features/advice-disclosure.md)). Nothing of it is built and no rule changed |
| 2026-12-23 | §3, §7: the page Advice of a Tenant in the Back Office landed ([back-office-advice.md](backoffice/back-office-advice.md)), and with it the roadmap's sixth item, AD6. No rule changed |
| 2026-12-23 | §3, §7: the pages of advice of the Customer Portal landed ([customer-portal-advice.md](customer-portal/customer-portal-advice.md)). No rule changed |
| 2026-12-23 | §3, §7: the pages of advice of the Adviser Portal landed ([adviser-portal-advice.md](adviser-portal/adviser-portal-advice.md), [adviser-portal-advice-records.md](adviser-portal/adviser-portal-advice-records.md)). No rule changed |
| 2026-12-23 | §7: the row "Advice documents / SoA" names the four portal specs of the roadmap's sixth item, AD6, the pages, accepted on that day and not built. No rule changed |
| 2026-12-23 | §7: the row "Advice documents / SoA" names the four portal specs in review of the roadmap's sixth item, AD6, the pages. Nothing of them is built and no rule changed |
| 2026-12-23 | §3, §7: an assignment that follows advice landed ([features/advice-assignments.md](features/advice-assignments.md)). The row "Advice" of §3 names it. No rule changed |
| 2026-12-23 | §7: the row "Advice documents / SoA" names the spec of the roadmap's fifth item, AD5, an assignment that follows advice ([features/advice-assignments.md](features/advice-assignments.md)), accepted on that day and not built. No rule changed |
| 2026-12-23 | §7: the row "Advice documents / SoA" names the spec in review of the roadmap's fifth item, AD5, an assignment that follows advice ([features/advice-assignments.md](features/advice-assignments.md)). Nothing of it is built and no rule changed |
| 2026-12-23 | §3, §7: the advice record landed ([features/advice-records.md](features/advice-records.md)). The row "Advice" of §3 names it. No rule changed |
| 2026-12-23 | §7: the row "Advice documents / SoA" names the spec of the roadmap's fourth item, AD4, the advice record ([features/advice-records.md](features/advice-records.md)), accepted on that day and not built. No rule changed |
| 2026-12-23 | §7: the row "Advice documents / SoA" names the spec in review of the roadmap's fourth item, AD4, the advice record ([features/advice-records.md](features/advice-records.md)). Nothing of it is built and no rule changed |
| 2026-12-23 | §3, §7: what a portfolio is for landed ([features/portfolio-purpose.md](features/portfolio-purpose.md)). The row "Advice" of §3 names it. No rule changed |
| 2026-12-23 | §7: the row "Advice documents / SoA" names the spec of the roadmap's third item, AD3, what a portfolio is for ([features/portfolio-purpose.md](features/portfolio-purpose.md)), accepted on that day and not built. No rule changed |
| 2026-12-22 | §7: the row "Advice documents / SoA" names the spec in review of the roadmap's third item, AD3, what a portfolio is for ([features/portfolio-purpose.md](features/portfolio-purpose.md)). Nothing of it is built and no rule changed |
| 2026-12-22 | §3, §7: the risk profile of a Customer landed ([features/risk-profiles.md](features/risk-profiles.md)). The row "Advice" of §3 names it. No rule changed |
| 2026-12-22 | §7: the row "Advice documents / SoA" names the spec of the roadmap's second item, AD2, the risk profile ([features/risk-profiles.md](features/risk-profiles.md)), accepted on that day and not built. No rule changed |
| 2026-12-22 | §7: the row "Advice documents / SoA" names the spec of the roadmap's first item, AD1, the fact find ([features/fact-finds.md](features/fact-finds.md)), accepted on that day and not built. No rule changed |
| 2026-12-22 | §7: the row "Advice documents / SoA" points to the advice roadmap ([roadmaps/advice-roadmap.md](roadmaps/advice-roadmap.md), `note`). Nothing is built and no rule changed |
| 2026-12-22 | §3, §7: the fact find of a Customer landed ([features/fact-finds.md](features/fact-finds.md)). §3 gains the row "Advice" |
| 2026-12-22 | §7: three rows point to new sections of [future-plans.md](future-plans.md): advice (§14), a managed fund of the firm (§15) and the performance follow-ups (§16). Nothing is built and no rule changed |
| 2026-12-18 | §7: the Back Office pages of the due diligence settings landed ([backoffice/back-office-due-diligence.md](backoffice/back-office-due-diligence.md)). No rule of a built feature changed |
| 2026-12-18 | §7: the row "KYC / AML" says that the Back Office portal spec of the due diligence settings is accepted and not built ([backoffice/back-office-due-diligence.md](backoffice/back-office-due-diligence.md)). No rule of a built feature changed |
| 2026-12-18 | §7: the account pages for a compliance officer landed ([adviser-portal/adviser-portal-compliance-officer-accounts.md](adviser-portal/adviser-portal-compliance-officer-accounts.md)); the row "KYC / AML" says what they draw. No rule of a built feature changed |
| 2026-12-18 | §7: the row "KYC / AML" says that the portal spec of the account pages for a compliance officer is accepted and not built ([adviser-portal/adviser-portal-compliance-officer-accounts.md](adviser-portal/adviser-portal-compliance-officer-accounts.md)). No rule of a built feature changed |
| 2026-12-18 | §7: the reliance pages landed ([adviser-portal/adviser-portal-due-diligence-reliance.md](adviser-portal/adviser-portal-due-diligence-reliance.md)); the row "KYC / AML" says what they draw. No rule of a built feature changed |
| 2026-12-18 | §7: the row "KYC / AML" says that the portal spec of the reliance pages is accepted and not built ([adviser-portal/adviser-portal-due-diligence-reliance.md](adviser-portal/adviser-portal-due-diligence-reliance.md)). No rule of a built feature changed |
| 2026-12-18 | §7: the pages of the due diligence file and of the end of a relationship landed ([adviser-portal/adviser-portal-due-diligence-file.md](adviser-portal/adviser-portal-due-diligence-file.md)); the row "KYC / AML" says what they draw. No rule of a built feature changed |
| 2026-12-18 | §7: the row "KYC / AML" says that the portal spec of the pages of the due diligence file and of the end of a relationship is accepted and not built ([adviser-portal/adviser-portal-due-diligence-file.md](adviser-portal/adviser-portal-due-diligence-file.md)). No rule of a built feature changed |
| 2026-12-18 | §7: the account monitoring pages landed ([adviser-portal/adviser-portal-account-monitoring.md](adviser-portal/adviser-portal-account-monitoring.md)); the row "KYC / AML" says what they draw. No rule of a built feature changed |
| 2026-12-18 | §7: the row "KYC / AML" says that the portal spec of the account monitoring pages is accepted and not built ([adviser-portal/adviser-portal-account-monitoring.md](adviser-portal/adviser-portal-account-monitoring.md)). No rule of a built feature changed |
| 2026-12-18 | §7: the identity check pages landed ([adviser-portal/adviser-portal-due-diligence-identity-checks.md](adviser-portal/adviser-portal-due-diligence-identity-checks.md)); the row "KYC / AML" says what they draw. No rule of a built feature changed |
| 2026-12-18 | §7: the row "KYC / AML" says that the portal spec of the identity check pages is accepted and not built ([adviser-portal/adviser-portal-due-diligence-identity-checks.md](adviser-portal/adviser-portal-due-diligence-identity-checks.md)). No rule of a built feature changed |
| 2026-12-18 | §7: the company and trust pages landed ([adviser-portal/adviser-portal-due-diligence-entities.md](adviser-portal/adviser-portal-due-diligence-entities.md)); the row "KYC / AML" says what they draw. No rule of a built feature changed |
| 2026-12-18 | §7: the row "KYC / AML" says that the portal spec of the company and trust pages is accepted and not built ([adviser-portal/adviser-portal-due-diligence-entities.md](adviser-portal/adviser-portal-due-diligence-entities.md)). No rule of a built feature changed |
| 2026-12-18 | §7: the review pages landed ([adviser-portal/adviser-portal-due-diligence-review.md](adviser-portal/adviser-portal-due-diligence-review.md)); the row "KYC / AML" says what they draw. No rule of a built feature changed |
| 2026-12-17 | §7: the row "KYC / AML" says that the portal spec of the review pages is accepted and not built ([adviser-portal/adviser-portal-due-diligence-review.md](adviser-portal/adviser-portal-due-diligence-review.md)). No rule of a built feature changed |
| 2026-12-17 | §7: the screening pages landed ([adviser-portal/adviser-portal-due-diligence-screening.md](adviser-portal/adviser-portal-due-diligence-screening.md)); the row "KYC / AML" says what they draw. No rule of a built feature changed |
| 2026-12-17 | §7: the row "KYC / AML" says that the portal spec of the screening pages is accepted and not built ([adviser-portal/adviser-portal-due-diligence-screening.md](adviser-portal/adviser-portal-due-diligence-screening.md)). No rule of a built feature changed |
| 2026-12-17 | §7: the pages of enhanced due diligence landed ([adviser-portal/adviser-portal-due-diligence-enhanced.md](adviser-portal/adviser-portal-due-diligence-enhanced.md)); the row "KYC / AML" says what they draw. No rule of a built feature changed |
| 2026-12-17 | §7: the row "KYC / AML" says that the portal spec of the pages of enhanced due diligence is accepted and not built ([adviser-portal/adviser-portal-due-diligence-enhanced.md](adviser-portal/adviser-portal-due-diligence-enhanced.md)). No rule of a built feature changed |
| 2026-12-17 | §7: the row "KYC / AML" says that the spec of the roadmap's candidate KY14, due diligence done by someone else, is accepted and not built ([features/due-diligence-reliance.md](features/due-diligence-reliance.md)). No rule of a built feature changed |
| 2026-12-17 | §7: the row "KYC / AML" names the spec in review of the roadmap's candidate KY14, due diligence done by someone else ([features/due-diligence-reliance.md](features/due-diligence-reliance.md)). Nothing of it is built and no rule changed |
| 2026-12-17 | §3, §4, §7: the compliance role landed ([features/compliance-role.md](features/compliance-role.md)); the rows "Adviser Portal" and "Back Office" name the pages of the role and of its people, the row "People" names the compliance officers, and the row "KYC / AML" says what is built. |
| 2026-12-17 | §0, §2, §4, §7: the spec of the roadmap's candidate KY15, a compliance role, is accepted and not built ([features/compliance-role.md](features/compliance-role.md)): a sixth role `ComplianceOfficer`, the people row, and the row "KYC / AML". No rule of a built feature changed |
| 2026-12-17 | §7: the row "KYC / AML" names the spec in review of the roadmap's candidate KY15, a compliance role ([features/compliance-role.md](features/compliance-role.md)). Nothing of it is built and no rule changed |
| 2026-12-17 | §3, §6, §7: the file and the register landed on the server ([features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md)); the row "People" names the end of a business relationship and the file, the reports are twelve with the Due Diligence Register, and the rows "KYC / AML" and "NZ regulation and record retention" say what is built. |
| 2026-12-17 | §3, §7: due diligence done by someone else landed ([features/due-diligence-reliance.md](features/due-diligence-reliance.md)); the row "People" names the reliance arrangements and the reliance file, and the row "KYC / AML" says what is built. |
| 2026-12-16 | §7: the row "KYC / AML" says that the spec of the roadmap's eleventh item, the file and the register, is accepted and not built ([features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md)), and the row "NZ regulation and record retention" points to its keep-until day. No rule changed |
| 2026-12-16 | §7: the row "KYC / AML" names the spec in review of the roadmap's eleventh item, the file and the register ([features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md)). Nothing of it is built and no rule changed |
| 2026-12-16 | §3, §7: account monitoring landed on the server ([features/account-monitoring.md](features/account-monitoring.md)); the row "People" names it and the row "KYC / AML" says what it holds and that its pages need a portal spec of their own. |
| 2026-12-16 | §7: the row "KYC / AML" says that the spec of the roadmap's tenth item, account monitoring, is accepted and not built ([features/account-monitoring.md](features/account-monitoring.md)). No rule changed |
| 2026-12-16 | §7: the row "KYC / AML" names the spec in review of the roadmap's tenth item, account monitoring ([features/account-monitoring.md](features/account-monitoring.md)). Nothing of it is built and no rule changed |
| 2026-12-16 | §3, §7: electronic identity verification landed on the server ([features/due-diligence-identity-checks.md](features/due-diligence-identity-checks.md)); the row "People" names it and the row "KYC / AML" says what it holds and that its pages need a portal spec of their own. |
| 2026-12-16 | §7: the row "KYC / AML" says that the spec of the roadmap's ninth item, electronic identity verification, is accepted and not built ([features/due-diligence-identity-checks.md](features/due-diligence-identity-checks.md)). No rule changed |
| 2026-12-16 | §7: the row "KYC / AML" names the spec in review of the roadmap's ninth item, electronic identity verification ([features/due-diligence-identity-checks.md](features/due-diligence-identity-checks.md)). Nothing of it is built and no rule changed |
| 2026-12-15 | §3, §7: companies, trusts and the people behind them landed on the server ([features/due-diligence-entities.md](features/due-diligence-entities.md)); the row "People" names it and the row "KYC / AML" says what it holds and that its pages need a portal spec. No rule changed |
| 2026-12-15 | §7: the row "KYC / AML" says that the spec of the roadmap's eighth item, companies, trusts and the people behind them, is accepted and not built ([features/due-diligence-entities.md](features/due-diligence-entities.md)); the row "Households, joint accounts, trusts" says that a trust or a company can be a Customer for due diligence, and that its tax is not built. No rule changed |
| 2026-12-15 | §7: the row "KYC / AML" names the spec in review of the roadmap's eighth item, companies, trusts and the people behind them ([features/due-diligence-entities.md](features/due-diligence-entities.md)). Nothing of it is built and no rule changed |
| 2026-12-15 | §4, §7: ongoing due diligence landed on the server ([features/due-diligence-review.md](features/due-diligence-review.md)); the row "People" names it and the row "KYC / AML" says what it holds and that its pages need a portal spec. No rule changed |
| 2026-12-15 | §7: the row "KYC / AML" says that the spec of the roadmap's seventh item, ongoing due diligence, is accepted and not built ([features/due-diligence-review.md](features/due-diligence-review.md)). No rule changed |
| 2026-12-15 | §7: the row "KYC / AML" names the spec in review of the roadmap's seventh item, ongoing due diligence ([features/due-diligence-review.md](features/due-diligence-review.md)). Nothing of it is built and no rule changed |
| 2026-12-15 | §4, §7: screening for politically exposed persons and sanctions landed on the server ([features/due-diligence-screening.md](features/due-diligence-screening.md)); the row "People" names it and the row "KYC / AML" says what it holds and that its pages need a portal spec. No rule changed |
| 2026-12-14 | §7: the row "KYC / AML" says that the spec of the roadmap's sixth item, screening for politically exposed persons and sanctions, is accepted and not built ([features/due-diligence-screening.md](features/due-diligence-screening.md)). No rule changed |
| 2026-12-14 | §7: the row "KYC / AML" names the spec in review of the roadmap's sixth item, screening for politically exposed persons and sanctions ([features/due-diligence-screening.md](features/due-diligence-screening.md)). Nothing of it is built and no rule changed |
| 2026-12-14 | §4, §7: enhanced due diligence landed on the server ([features/due-diligence-enhanced.md](features/due-diligence-enhanced.md)); the row "People" names it and the row "KYC / AML" says what it holds and that its pages need a portal spec. No rule changed |
| 2026-12-14 | §7: the row "KYC / AML" says that the spec of the roadmap's fifth item, enhanced due diligence, is accepted and not built ([features/due-diligence-enhanced.md](features/due-diligence-enhanced.md)). No rule changed |
| 2026-12-14 | §7: the row "KYC / AML" names the spec in review of the roadmap's fifth item, enhanced due diligence ([features/due-diligence-enhanced.md](features/due-diligence-enhanced.md)). Nothing of it is built and no rule changed |
| 2026-12-14 | §7: the pages of the roadmap's fourth item landed ([adviser-portal/adviser-portal-due-diligence.md](adviser-portal/adviser-portal-due-diligence.md), [customer-portal/customer-portal-due-diligence.md](customer-portal/customer-portal-due-diligence.md)); the row "KYC / AML" says that customer due diligence is built with its pages. No rule changed |
| 2026-12-14 | §7: the row "KYC / AML" names the two portal specs of the roadmap's fourth item, the pages ([adviser-portal/adviser-portal-due-diligence.md](adviser-portal/adviser-portal-due-diligence.md) and [customer-portal/customer-portal-due-diligence.md](customer-portal/customer-portal-due-diligence.md)), both accepted and not built |
| 2026-12-14 | §4, §7: the decision and the gate landed ([features/due-diligence-decision.md](features/due-diligence-decision.md)); the row "People" names them and the row "KYC / AML" says that customer due diligence is built for one person. No rule changed |
| 2026-12-14 | §7: the row "KYC / AML" says that the spec of the roadmap's third item, the decision and the gate, is accepted and not built ([features/due-diligence-decision.md](features/due-diligence-decision.md)). No rule changed |
| 2026-12-14 | §7: the row "KYC / AML" names the spec in review of the roadmap's third item, the decision and the gate ([features/due-diligence-decision.md](features/due-diligence-decision.md)). Nothing of it is built and no rule changed |
| 2026-12-14 | §4, §7: the evidence of identity landed ([features/due-diligence-evidence.md](features/due-diligence-evidence.md)); the row "People" names it and the row "KYC / AML" says it is built. No rule changed |
| 2026-12-13 | §7: the row "KYC / AML" names the spec of the roadmap's second item, the evidence of identity ([features/due-diligence-evidence.md](features/due-diligence-evidence.md)), accepted on that day and not built. No rule changed |
| 2026-12-12 | §4, §7: the due diligence record of a Customer landed ([features/due-diligence-records.md](features/due-diligence-records.md)); the row "KYC / AML" says it is built and the rest is planned. No rule changed |
| 2026-12-11 | §7: the row "KYC / AML" points to the KYC roadmap ([roadmaps/kyc-roadmap.md](roadmaps/kyc-roadmap.md), `note`). Nothing is built and no rule changed |
| 2026-12-12 | §7: the row "KYC / AML" names the spec of the roadmap's first item ([features/due-diligence-records.md](features/due-diligence-records.md)), accepted on that day and not built. No rule changed |
| 2026-12-11 | §8: the content-type reports that came later were planned in the reports roadmap, whose order has landed. No rule changed |
| 2026-12-11 | §3, §6: an eleventh report, the third of the firm about itself, the Custodian Reconciliation Report, which prints a stored custodian reconciliation ([features/custodian-reconciliation-report.md](features/custodian-reconciliation-report.md), landed). The table of catalog reports gets it; §3 counts eleven catalog reports. |
| 2026-12-10 | §3, §6: a tenth report, the second of the firm about itself, the Fee Income Report, and the fee income it prints ([features/fee-income-report.md](features/fee-income-report.md), landed). The table of catalog reports gets it; §3 counts ten catalog reports. |
| 2026-12-10 | §3, §6: a ninth report, the first of the firm about itself, the Funds Under Management Report, and the movement of funds under management it prints ([features/funds-under-management-report.md](features/funds-under-management-report.md), landed). The table of catalog reports gets it; §3 counts nine catalog reports. |
| 2026-12-09 | §6: an eighth report, the first made by an event, the Trade Confirmation ([features/trade-confirmation.md](features/trade-confirmation.md), landed). The table of catalog reports gets its row and its heading counts eight. |
| 2026-12-09 | §6: a report for every Customer it is turned on for, by hand or on a schedule ([features/report-batches.md](features/report-batches.md), landed). |
| 2026-12-06 | Cleaned to the current state. Phase numbers are retired (§1). The Phase 1 detail of §4 and the Phase 1 slice order of §8 are removed; the specs own them. §3 is the map of what is built. §5.5 and the "still later" list of §6 are merged into §7. §8 now holds the business domain roadmap, moved from future-plans §1. §5 gains item 13. Sections 0, 5, 5.1 to 5.4, 6 and 9 keep their numbers and their subject. No rule changed. The `phase:` front matter field is removed from every doc. |
| 2026-12-25 | §7: the row "A managed fund of the firm" names the spec of the roadmap's third item, MF3, accepted on that day and not built ([features/fund-units.md](features/fund-units.md)). No rule changed |
| 2026-12-25 | §7: the row "A managed fund of the firm" names the spec in review of the roadmap's fourth item, MF4 ([features/fund-dealing.md](features/fund-dealing.md)). Nothing is built and no rule changed |
| 2026-12-26 | §7: the row "A managed fund of the firm" names the spec of the roadmap's fourth item, MF4, accepted on that day and not built ([features/fund-dealing.md](features/fund-dealing.md)). No rule changed |
| 2026-12-26 | MF4 landed: a row "Fund dealing" in §3, and the row of §7 |
| 2026-12-26 | §7: the row "A managed fund of the firm" names the spec in review of the roadmap's fifth item, MF5 ([features/fund-charges.md](features/fund-charges.md)). Nothing is built and no rule changed |
| 2026-12-26 | §7: the row "A managed fund of the firm": the spec of the roadmap's fifth item, MF5, is accepted and not built ([features/fund-charges.md](features/fund-charges.md)). No rule changed |
| 2026-12-26 | MF5 landed: a row "Fund charges" in §3, and the row of §7 |
| 2026-12-27 | §7: the row "A managed fund of the firm" names the five portal specs in review of the roadmap's sixth item, MF6, the pages. Nothing of them is built and no rule changed |
| 2026-12-27 | §7: the row "A managed fund of the firm": the five portal specs of the roadmap's sixth item, MF6, are accepted and not built. No rule changed |
| 2026-12-27 | MF6 landed: a row "Pages of a managed fund" in §3, the five rows of the fund that said "Through the API only", and the row of §7 |
| 2026-12-27 | §7: the row "A managed fund of the firm" names the spec in review of the roadmap's seventh item, MF7 ([features/fund-pricing-errors.md](features/fund-pricing-errors.md)). Nothing is built and no rule changed |
| 2026-12-27 | §7: the row "A managed fund of the firm": the spec of the roadmap's seventh item, MF7 ([features/fund-pricing-errors.md](features/fund-pricing-errors.md)), is accepted and not built. No rule changed |
| 2026-12-27 | MF7 landed: a row "Pricing errors of a fund" in §3, and the row of §7 |
| 2026-12-27 | §7: the row "A managed fund of the firm" names the spec in review of the roadmap's eighth item, MF8 ([features/fund-income.md](features/fund-income.md)). Nothing is built and no rule changed |
| 2026-12-27 | §7: the row "A managed fund of the firm" says that MF8, the income of the fund, is accepted and open ([features/fund-income.md](features/fund-income.md)). Q15 and Q17 of the roadmap are confirmed |
