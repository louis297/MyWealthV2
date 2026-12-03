---
title: Adviser Portal
status: review
language: en
created: 2026-09-12
updated: 2026-12-03
related:
  - ../README.md
  - ../function-plan.md
  - ../adr/0003-react-redux-typescript-vite-tailwind-frontend.md
  - ../adr/0014-openiddict-authorization-code-pkce.md
---

# Adviser Portal

UI and OIDC-client contracts for the Adviser Portal. Backend handlers stay in [features/](../features/README.md).

Phase 1 frontend lives here. Customer Portal lives in [../customer-portal/](../customer-portal/) (accepted). Back Office lives in [../backoffice/](../backoffice/) and is independent of this folder.

| Doc | Owns |
| --- | --- |
| [adviser-portal.md](adviser-portal.md) | Aspire SPA resource, routes, page slices. OIDC client is held by the BFF |
| [adviser-portal-bff-cut.md](adviser-portal-bff-cut.md) | Landed SPA cut record (`6aae5c7`). Not a second feature spec |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | Phase 2 Dashboard, ledger pages, and write forms (Buy / Sell / Split / Reverse) (accepted). Consumes net-worth and existing ledger endpoints |
| [adviser-portal-reports.md](adviser-portal-reports.md) | Phase 3 Reports UI (accepted). Detailed page contract for Customer page section + Reports tab (routes, field bindings, states, polling, acceptance). |
| [adviser-portal-portfolios.md](adviser-portal-portfolios.md) | Phase 2 Portfolios UI (accepted). List / create / edit / disable, assign / unassign, manual and bulk rebalance, trade lock. Consumes landed portfolios feature. |
| [adviser-portal-fees.md](adviser-portal-fees.md) | Fees UI (accepted, landed 2026-11-15). Trade fee schedules list / create / edit / delete, and fee display on the transaction and account pages. Consumes [trade-fees](../features/trade-fees.md). |
| [adviser-portal-period-close.md](adviser-portal-period-close.md) | Period close UI (accepted, landed 2026-11-30). The close date page, the closed period on the entry forms and on Reverse, and the hold reason `PeriodClosed`. Consumes [period-close](../features/period-close.md); no server change. Step 1 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.3. |
| [adviser-portal-valuation-of-a-day.md](adviser-portal-valuation-of-a-day.md) | Valuation of a day UI (accepted, landed 2026-11-30). The "Value on a day" page of an account: the cash, each holding with its price, value, cost of the day, average cost and unrealised gain, and the total; the stored valuation for a stored day of a Custodial account. It also wrote the rows of the same page in the Customer Portal contract (C53–C56). Consumes [account-valuation](../features/account-valuation.md), [valuation-run](../features/valuation-run.md) and [cost-on-a-past-day](../features/cost-on-a-past-day.md); no server change. Step 3 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.3. |
| [adviser-portal-outside-date.md](adviser-portal-outside-date.md) | Outside date booking UI (accepted, landed 2026-11-30). The "Booked at" of a deposit, a payout, a fill or an in-kind transfer that a flow booked on its outside date: the day and the end of that day in local time, in the two activity lists and on the transaction page; the sentence about later sales for a fill and a transfer; and the notes that say interest is accrued through the last final day. It also wrote the rows of the Customer Portal contract (C57, C58). Consumes [outside-date-booking](../features/outside-date-booking.md); no server change. Step 4 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.3. |
| [adviser-portal-ledger-check.md](adviser-portal-ledger-check.md) | Ledger check UI (accepted 2026-11-30, landed 2026-12-01). For a TenantAdmin: the ledger check of the firm with every step of each walk, what to do about a fault, a cost that differs and cash below 0, and whether each sits in the closed period or would sit in the next one; the ledger replay records and a page for one record; a link from the Period close page and from a restated leg on the transaction page. No Repair action. Consumes [tenant-admin-ledger-reads](../features/tenant-admin-ledger-reads.md), in `review`, which is its one server change; it is accepted after that spec. Step 6 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.3 (PA7). |
| [adviser-portal-closed-day-valuations.md](adviser-portal-closed-day-valuations.md) | Stored days of an External account UI (accepted and landed 2026-12-01). The chart of the account page for an External account that has a stored day; the stored valuation on "Value on a day" for a stored day of either custody mode; and on the Period close page the stored-through date, the earliest date a reopening can choose, and when the next valuation run starts. It wrote the row C59 of the Customer Portal contract, with C47 and C54 changed in place. Consumes [closed-day-valuations](../features/closed-day-valuations.md); no server change. Step 8 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.3 (PA10, PC3). |
| [adviser-portal-closed-tax-year.md](adviser-portal-closed-tax-year.md) | Closed tax year UI (accepted and landed 2026-12-01). In the tax year form of the Customer page, a mark at each closed tax year and a line about the selected one, worked out from the close date of the Tenant item. It wrote the row C60 of the Customer Portal contract for the same form, which reads the close date from the tax year read. Consumes [closed-tax-year](../features/closed-tax-year.md); no server change. Step 8 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.3 (PA11, PC4). |
| [adviser-portal-advisory-fees.md](adviser-portal-advisory-fees.md) | Advisory fees UI (accepted and landed 2026-12-02). An Advisory fees tab on the Fees page: the schedules, create, edit and delete of a pending row, and the server's preview; the firm's advisory fee runs for a TenantAdmin. On the page of a Custodial account, the unpaid fee among the cash figures with "Available" below 0 explained, and a section with the rates, the amount accrued and the unpaid fee. A page for the advisory fee of an account (charges and daily amounts) and one for a charge, with Waive for a TenantAdmin. The words of a `Fee` Transaction, the unpaid fee on the forms that show available cash, a filter on the accounts list, the fee and the waive option on the Close account page, and the reconciliation label. Consumes [advisory-fee-accrual](../features/advisory-fee-accrual.md), [advisory-fee-collection](../features/advisory-fee-collection.md) and [advisory-fee-at-closure](../features/advisory-fee-at-closure.md); no server change. Step 4 of [advisory-fee-roadmap.md](../roadmaps/advisory-fee-roadmap.md) §8 (AF4), with [the Customer Portal part](../customer-portal/customer-portal-advisory-fees.md) and [the Back Office part](../backoffice/back-office-advisory-fees.md). |
| [../features/bff-adviser-portal.md](../features/bff-adviser-portal.md) | Session edge (accepted, landed `5e85e9c`). Not a page spec |
| [adviser-portal-visual-language.md](adviser-portal-visual-language.md) | Visual language (accepted and landed 2026-12-03). The theme tokens of the light and the dark set, the measures of the shared components, the status tones, the numeric cell and the rule that feature code names no colour. No route and no server change. Step 1 of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) §8 (UI1). |
| [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) | Nav groups (accepted and landed 2026-12-03). The nav items in seven named groups with one order; a group that folds, with its state kept in the browser and the sum of its counts when folded; the current item of a page with no item of its own; a menu on the user's name with Profile and Sign out. No route and no server change. Step 2 of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) §8 (UI2). |
| [adviser-portal-dashboard-work-first.md](adviser-portal-dashboard-work-first.md) | Dashboard, work first and comparable currencies (accepted and landed 2026-12-03). A first row with the "Waiting for someone" panel, the net worth total in the reporting currency and the chart of funds under management; the table of totals per currency with the value of each in the reporting currency and its share, the largest first; a currency that is not converted. Consumes the `folded` of [net-worth](../features/net-worth.md); no server change. Step 3 of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) §8 (UI3). |
| [adviser-portal-dashboard-net-worth-parts.md](adviser-portal-dashboard-net-worth-parts.md) | Dashboard, net worth in two parts, customers and holdings (accepted and landed 2026-12-03). Under the total of the net worth card, a bar and two lines, funds under management and External assets, each with its value in the reporting currency, its share and its amounts per currency; By customer with one value per customer, the largest first, and the first 10 rows; By account type in the same form with the share; Top holdings with the value and the share in the order sent; what each shows when a currency is not converted. Consumes the `folded` of each breakdown entry and each top holding of [net-worth-breakdown-fold](../features/net-worth-breakdown-fold.md); no server change. Step 5 of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) §8 (UI5). |
| [adviser-portal-accounts-list.md](adviser-portal-accounts-list.md) | Accounts list (accepted and landed 2026-12-03). A Customer column with a link to the customer; a row of filters, a search by account or customer name, Type, Custody, Status and the checkbox "Unpaid advisory fee", each kept in the address; the list opens on the Open accounts; "Clear filters" and a sentence for a list with no row; the cash balance as a numeric cell, Custodial as a tag and the status with its tone. Consumes [accounts-list-filters](../features/accounts-list-filters.md), accepted and landed, which is its one server change; it is accepted after that spec. Step 7 of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) §8 (UI6). |
| [adviser-portal-place-order.md](adviser-portal-place-order.md) | Place order page (accepted and landed 2026-12-03). Two columns: the form, with Side as two segments, the instrument as one field with the matching rows under it, the order in words beside "Review order" and at Review, and "Cancel"; and the account, with a card for the account, one for its cash with "Available after this order is placed" for a buy, and one for its holdings with the quantity now and when the order is filled. The preview sentence, the limit sentence and the calls of D70 stay. Consumes the account, holding and preview reads of [orders](../features/orders.md); no server change. Step 6 of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) §8 (UI7). |
| [adviser-portal-page-pass.md](adviser-portal-page-pass.md) | Page pass (`accepted`, landed 2026-12-03). For the pages no other cut of the interface roadmap redraws: a table that gives every status its tone, and a tone passed by every status badge; four statuses that were plain text as a status badge; `numeric` on every column of figures; every amount of money in the format of the portal; the custody tag on the account page and the customer page. Seven passes, one per nav group, each landed alone. It adds no rule of look: the measures and colours stay in [adviser-portal-visual-language.md](adviser-portal-visual-language.md). No route and no server change. Step 8 of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) §8 (UI8). |
| [frontend-conventions.md](frontend-conventions.md) | Folder layout, naming, session state, API client |
| [../roadmaps/adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) | Plan for the redesign of the interface (`note`, 2026-12-03): the visual language, the nav in groups, the Dashboard, the accounts list and Place order. Not a page contract. UI1 is [adviser-portal-visual-language.md](adviser-portal-visual-language.md), accepted and landed. UI2 is [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md), accepted and landed. UI3 is [adviser-portal-dashboard-work-first.md](adviser-portal-dashboard-work-first.md), accepted and landed. UI4, the one server item, is the Feature Spec [../features/net-worth-breakdown-fold.md](../features/net-worth-breakdown-fold.md), accepted and landed. UI5 is [adviser-portal-dashboard-net-worth-parts.md](adviser-portal-dashboard-net-worth-parts.md), accepted and landed. UI6 has two specs: the Feature Spec [../features/accounts-list-filters.md](../features/accounts-list-filters.md) and the page, [adviser-portal-accounts-list.md](adviser-portal-accounts-list.md), both accepted and landed. UI7 is [adviser-portal-place-order.md](adviser-portal-place-order.md), accepted and landed. UI8, the page pass, is [adviser-portal-page-pass.md](adviser-portal-page-pass.md), accepted and landed |
| [frontend-implementation-notes.md](frontend-implementation-notes.md) | Page-by-page construction for the current pages cut |

[adviser-portal.md](adviser-portal.md) is **accepted** (shell + pages cut C). Dashboard cut is **accepted**. Conventions and construction notes stay `review`. Customer Portal is independent and accepted: [../customer-portal/](../customer-portal/). Back Office is independent and accepted: [../backoffice/](../backoffice/).

---

## Change summary (2026-11-02)

Folder renamed from `docs/portals/` to `docs/adviser-portal/`. Customer Portal moved to `docs/customer-portal/`.

---

## Change summary (2026-11-02, earlier)

Customer Portal opened for design.

- New portal contract: [../customer-portal/customer-portal.md](../customer-portal/customer-portal.md) (draft). Customer login, own accounts / holdings / activity / net worth, own Customer-scoped reports (list / generate / download). No ledger writes, no schedules.
- New BFF: [../features/bff-customer-portal.md](../features/bff-customer-portal.md) (draft). Aspire `bff-customer-portal`, confidential client `customer-portal`, cookie `__Host-bff-customer-portal`, prefix allow-list `/users` `/accounts` `/transactions` `/net-worth` `/reports`.
- Required backend amendments listed in the portal doc (identity-auth client + allow-list, self-scope on accounts / transactions / net-worth, reports.customer.create for request only).

---

## Change summary (2026-10-26)

Reports page and catalog configuration updates to support multiple reports and platform-level control.

**Adviser Portal** ([adviser-portal-reports.md](adviser-portal-reports.md))

- The customer page Reports section keeps Generate, Schedules, and History in one section. `/reports` shows those panels on three tabs: Reports, Schedules, and History. Reports is selected by default.
- Generate: report dropdown (`GET /reports?scope=…`). Selecting a report shows its hard-coded parameter form and Generate button.
- History: separate panel. Defaults to paged list of all reports in the scope. Optional report filter adds `reportId` to `GET /reports/executions`.
- Schedule create is shown only when the selected report’s `allowedTriggers` includes `"scheduled"`.

**Backend / Back Office** (see [../features/reports.md](../features/reports.md) and [../backoffice/back-office.md](../backoffice/back-office.md))

- `PUT /reports/{id}` (`tenants.manage`) writes catalog `isActive` and/or `allowedTriggers`.
- `isActive` false cascades revoke of every `TenantReports` row for that report (Hangfire cleaned; schedule and execution rows stay). Re-enable restores no grants.
- Removing `"scheduled"` from `allowedTriggers` disables every existing schedule for that report (rows stay; no grant revoke). Adding it does not re-enable those schedules.
- Back Office `/reports` page configures both switches. Tenant grants remain on `/tenants/{id}/config`.
- `GET /reports/executions` accepts optional `reportId` (filter then `totalCount`).
