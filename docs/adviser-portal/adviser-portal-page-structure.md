---
title: Adviser Portal — Page structure
status: accepted
language: en
created: 2026-12-04
updated: 2027-01-03
related:
  - adviser-portal-due-diligence.md
  - README.md
  - adviser-portal.md
  - adviser-portal-dashboard.md
  - adviser-portal-reports.md
  - adviser-portal-fees.md
  - adviser-portal-advisory-fees.md
  - adviser-portal-portfolios.md
  - adviser-portal-ledger-check.md
  - adviser-portal-valuation-of-a-day.md
  - adviser-portal-performance.md
  - adviser-portal-nav-groups.md
  - adviser-portal-visual-language.md
  - adviser-portal-control-widths.md
  - frontend-conventions.md
  - ../features/reports.md
  - ../api-design.md
  - ../roadmaps/adviser-portal-interface-roadmap.md
  - ../glossary.md
  - ../features/compliance-role.md
---

# Adviser Portal — Page structure

Portal spec for how a page of the Adviser Portal is divided: which pages hold several jobs in one scroll, and how each is split by a secondary navigation, page tabs that each have an address. It is item **UI11** of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md), step 11 of its §8. It owns the rows `PS` below.

The pages of the portal were never laid out as pages. The first cut gave a Customer and an account one page each, and every later spec added its section under the last one: bank accounts, tax details and reports on the customer page; the value chart, dividends, deposit instructions, the portfolio, the advisory fee, open orders, transfers, withdrawals and adjustments on the account page. No spec asked whether the page still held one job. Where a spec did need a second view it chose its own way to reach it: a tab, a button in the heading, a link in a sentence.

This file is the review of that state (2026-12-04) and the contract that came of it. It lists what was found, names the **secondary navigation** of the portal and gives it one form (page tabs, each a route), and gives the split of each page that needs one. It includes the Reports page, which has three tabs today and was looked at on its own: "Reports" below.

**Status is `accepted`** (2026-12-04), landed 2026-12-04 in five cuts, every cut of "Cuts landed". It is the build contract of UI11. Every point of "Points confirmed" was decided on 2026-12-04, each as recommended. One rule needed a server change: a filter by Customer on the lists of report runs and schedules (PS24). It is rule R18 of [reports](../features/reports.md), added there in place when this file was accepted, and not a Feature Spec of its own; "Server part" says why and lists its tests.

## What was read

Every page component of `src/AdviserPortal/src/features` (81 files named `*Page.tsx`, behind 86 route entries of `app/router.tsx`) and the components each one draws, as a TenantAdmin and as an Adviser, on 2026-12-04. For each page: the blocks it stacks, the actions it offers, the reads it sends when it opens, and how the reader gets to a page beside it.

The pages were read in the source and **not drawn in a browser**. No height was measured. A count below is a count of blocks, buttons or calls in the code, for the account or the Customer that shows the most, before the cuts. Each cut was looked at in a browser before it landed, as the earlier cuts were.

## Findings

Ten findings. PF1 to PF4 are pages that hold several jobs. PF5 is the cause they share. PF6 to PF10 are smaller.

| # | Page | What is wrong | Weight |
| --- | --- | --- | --- |
| PF1 | The page of an account, `/accounts/:id` | Up to 13 blocks in one scroll, a row of up to 11 action links of equal weight, 16 reads when it opens | High |
| PF2 | The page of a Customer, `/customers/:id` | Five blocks that are four unrelated jobs; the last block, Reports, is three panels with a select each | High |
| PF3 | Reports, `/reports` | Three tabs with no address; the firm reports repeat the three panels under the tabs, not in them; a filter that opens a form; lists with no columns | High |
| PF4 | Reports on the customer page | The History panel lists the runs of every Customer, and no row names its Customer | High (a wrong reading, not only a layout) |
| PF5 | Secondary navigation | Five forms of it, and no shared component for any of them | Medium |
| PF6 | The page of a portfolio, `/portfolios/:id` | The page is the edit form, always open, with the assigned accounts and two bulk actions under it | Medium |
| PF7 | New transaction, `/accounts/:id/transactions/new` | One form for 11 types under a select; two of the types have no link that opens them | Medium |
| PF8 | Activity on the account page | The first 20 Transactions, with no pager and no link to the rest | Medium |
| PF9 | The page of an account | It does not say whose account it is | Low |
| PF10 | The page under an account or a Customer | Each says where it belongs in its own way, or not at all | Low |

### PF1. The page of an account

For an Open Custodial account that follows a portfolio, read by a TenantAdmin, the page stacks these blocks, in this order:

| # | Block | What it is | Added by |
| --- | --- | --- | --- |
| 1 | A notice | The account is being closed, or was closed by an account closure | D53, D55, FA33 |
| 2 | A row of action links | Place order, Transfer securities, Transfer, Convert, Adjust, Withdraw; "Close" is in the heading | D18, D44, D69, D86 |
| 3 | A card of figures | Type, Custody, Currency, Status, Cash, Reserved, Advisory fee unpaid, Available, Not settled, Available to withdraw, Deposit reference, Interest accrued: up to 12 | D6, D62, D69, FA18 |
| 4 | Value over the last 90 days | A chart | D109, closed-day valuations |
| 5 | Dividends | One checkbox, "Reinvest dividends" | D99 |
| 6 | Deposit instructions | Five lines to give to the Customer | D32 |
| 7 | Portfolio | Assign, or Unassign and Rebalance | P13, P14 |
| 8 | Advisory fee | The rates, the amount accrued, the unpaid fee, a link to a page of its own | FA19, FA20 |
| 9 | Holdings | A table, with "Value on a day" in its heading | D6, VD1 |
| 10 | Open orders | A table | D69 |
| 11 | Open transfers | A table | D86 |
| 12 | Open withdrawals | A table | D44 |
| 13 | Adjustments waiting for approval | A table, for a TenantAdmin | D105 |
| 14 | Activity | A table of Transactions | D6 |

What follows from it:

1. **The page has no order of importance.** A setting that is changed once (Dividends), a text that is read out once (Deposit instructions) and a table that is read every day (Holdings) have the same weight, and the setting comes first. Holdings, the second thing a reader comes for, is block 9.
2. **The actions are a flat row.** On an Open External account of type Brokerage the row is TransferIn, TransferOut, Buy, Sell, StockIn, StockOut, Split, Bonus, Scrip, Transfer, Convert: 11 links of the same size and colour, in the order the code lists them, plus "Close". Nothing groups the links that move cash and those that move securities.
3. **The page sends 16 reads when it opens** (the account, holdings, Transactions, currencies, the portfolio assignment, the deposit instructions, the portfolios, the target portfolio, the instruments, the valuations, the advisory fee schedule, orders twice, transfers, withdrawals, adjustment requests), most of them for a block below the first screen.
4. **Two sub-pages exist and are hidden.** "Value on a day" (`/accounts/:id/valuation`) is a button in the heading of Holdings. The advisory fee of the account (`/accounts/:id/advisory-fee`) is the link "Charges and daily amounts" at the foot of a card. They are pages of the account, and the account page has no place that lists its pages.
5. **Blocks 10 to 13 come and go.** Each is drawn only when it has a row, so the place of Activity on the page moves with the state of the account.

### PF2. The page of a Customer

Five blocks, each from a spec of its own:

| # | Block | What it is | Added by |
| --- | --- | --- | --- |
| 1 | A card of fields | Email, Status, Created, Id | cut C |
| 2 | Accounts | A table with a pager, and "New account" | D5 |
| 3 | Tax details | Three fields and a sentence, edited in place | D58 |
| 4 | Bank accounts | A table, "Show removed", "Add bank account", "Remove" with a note | D40, D43 |
| 5 | Reports | A report select with its form; Schedules, with a select, a list and a form; History, with a select, a list and a pager | adviser-portal-reports |

What follows from it:

1. **Four unrelated jobs share one scroll**: what the Customer holds, how the Customer is taxed, where the Customer is paid, and the reports of the Customer. A user who comes to add a bank account scrolls past the accounts and the tax details.
2. **The Reports block is a page inside the page.** It has three selects that each list the same reports ("Report", "Schedule report", "History report"), two forms and a pager. With the pager of Accounts the page has two pagers.
3. **The page sends 8 reads when it opens**, three of them for Reports.
4. The Reports block has the faults of PF3 and PF4 as well.

### PF3. The Reports page

`/reports` has the tabs Reports, Schedules and History, over the reports of an Adviser's book (scope `Book`). The contract is [adviser-portal-reports.md](adviser-portal-reports.md).

| # | What is seen | Where |
| --- | --- | --- |
| 1 | **The firm reports are outside the tabs.** For a TenantAdmin of a firm with a report of scope `Tenant`, a block "Firm reports" follows the tabs, with its own report select, its own Schedules and its own History, all drawn at once. The page then shows "Schedules" twice and "History" twice: once in a tab and once under the tabs | `FirmReportsSection`, D52 |
| 2 | **A tab has no address.** The tab is state of the page. A reload returns to Reports, the back button leaves the page, and no link can open History. The Fees page has tabs that are routes, drawn by a component of its own that copies the look | `ReportsPage`, `FeesTabs` |
| 3 | **The first tab has the name of the page.** The tab "Reports" of the page "Reports" holds the form that runs a report | `ReportsPage` |
| 4 | **A select picks from one report.** The scope `Book` has one report and the scope `Tenant` one. The user opens a select, chooses its only option, and the form appears. The line that says what the report shows is drawn only after the choice | `ReportCatalog` |
| 5 | **A filter opens a form.** On Schedules the select "Schedule report" filters the list. When the report chosen can be scheduled, the form "Create schedule" appears under the list. No button says "New schedule". Changing the filter changes which form is shown | `ReportSchedules` |
| 6 | **Two lists have no columns.** A schedule and a run are each a bordered row of words with no heading: "Adviser Balances · every day at 09:00 · Edit · Disable schedule". Every other list of the portal is a table. The contract of History names its columns; the page draws none | `ReportSchedules`, `ReportHistory` |
| 7 | **A run is queued on one tab and shown on another.** After "Generate now" the form is replaced by the words "Report queued". The run, its status and its Download are on History. The contract says a toast is shown and the History panel is refreshed; on `/reports` the History panel is not on the screen | `AdviserBalancesGenerate`, `ReportHistory` |
| 8 | **The page is not on the shared page components.** It draws its own title and is not inside `Page`, so it is the one page of the nav with no cap on its width. Its blocks are `h2` of a size of their own | `ReportsPage` |
| 9 | **Leaving a tab clears the choice.** The contract says so ("Switching to Schedules or History clears this selection"). It is a rule written to hide the fact that the three tabs share one piece of state | adviser-portal-reports, "Reports page" |

### PF4. Reports on the customer page

The History panel of the customer page reads `GET /reports/executions?scope=Customer`. The route has no filter by Customer, so the panel lists the runs of **every Customer the caller can see**, on the page of one Customer, and a row does not name its Customer. The contract says so ("all Customer-scoped executions the caller can see"). The Schedules panel is right only because the page filters the whole list by `parameters.customerId`; History is paged, so the page cannot do the same.

A user reads the list as the history of this Customer. It is not.

### PF5. Secondary navigation in five forms

The portal has no name for the links between the pages of one subject, so each spec drew its own. Five forms:

| Way | Where |
| --- | --- |
| Tabs that are routes | Fees: Trade fees, Advisory fees |
| Tabs that are state | Reports |
| A button in the heading | "Interest runs" on Interest rates; "Advisory fee runs" on the Advisory fees tab, and not on the Trade fees tab; "Value on a day" in the heading of Holdings |
| A link in a line of text | "Ledger replay records" and "Period close" on the ledger check; "Charges and daily amounts" on the account page |
| A link on the page of one record | The history of bank reconciliations and of custodian reconciliations, each reached only from the page of one reconciliation, for the account of that reconciliation |

The last one hides a page: no link opens `/bank-reconciliations/history` or `/custodian-reconciliations/history` for every account.

The nav knows about two of these pages (Interest runs and the ledger replay records mark the item they are reached from, nav groups NG6). The page itself shows nothing: on Interest runs, nothing on the page says that Interest rates is beside it.

### PF6. The page of a portfolio

`/portfolios/:id` shows the base currency and the status, then the form of the name and the target lines, open and ready to save, then "Assigned accounts" with "Rebalance accounts" and "Confirm proposals". A Customer, an Adviser, a fee schedule and an interest rate each have a page that is read and a form at `/edit`. A portfolio has no page that is only read: a user who opens it to look can change a weight and save.

### PF7. New transaction

`/accounts/:id/transactions/new?type=` is one form for 11 types: Buy, Sell, StockIn, StockOut, Split, Bonus, Scrip, Dividend, TransferIn, TransferOut, Interest. A select "Type" switches the fields. The title is "New transaction" for every type. The account page has a link for nine of the types; Dividend and Interest have none, so a user reaches them only by opening another type and changing the select. It is used on an External account only: on a Custodial account the page is two sentences and two links.

### PF8. Activity on the account page

The Activity table reads the first page of the Transactions of the account, 20 rows. It has no pager. It has no link to `/transactions?accountId=`, which has one. An account with more than 20 Transactions shows the latest 20 and does not say that there are more.

### PF9. The account page does not name the Customer

The account item carries `customerName` and `customerId` since [accounts-list-filters](../features/accounts-list-filters.md). The accounts list and Place order show them. The account page shows neither, so a user who arrives from the accounts list, a Transaction or an order cannot tell whose account it is, and cannot go to the Customer.

### PF10. A page under an account or a Customer

"Value on a day" and the advisory fee of an account name the account in the line under the title, as a link. Transfer and Convert name it in a sentence, with no link. Adjust and Transfer securities show its name as plain text. Close account has its name in the title. Place order has a card. Withdraw, New transaction, New account and Add bank account do not name it in the heading. The nav groups cut left "a path before the title" open and decided it for two pages, with "none".

---

## Current slice

**In**

- The secondary navigation of the portal, in one form: page tabs, one shared component, and the rules of when a page has them (PS1–PS8).
- The page of an account in tabs, with its header and its actions (PS9–PS15).
- The page of a Customer in tabs (PS16–PS18).
- The Reports page, and the reports of a Customer, in one form (PS19–PS26), with the one server change they need ("Server part").
- The sets of pages that are beside each other: Fees, Interest, the ledger check, the two reconciliations (PS27–PS30).
- The page of a portfolio as a page that is read, with its form at `/edit` (PS31).
- New transaction: a title that names the type, and the type chosen from groups (PS32).

**Out**

- Any field, any column and any sentence of a block that moves. A block moves to a tab as it is, with the words and the rules of the row that owns it. The exceptions are named: the lists of PS21 and PS22, which become tables, and the header of PS10.
- The look of a tab. It is the look of the tabs of Fees today, which the [visual language](adviser-portal-visual-language.md) already covers.
- The nav. No item is added, moved or removed. One label changes: "Interest rates" becomes "Interest" (PS28, point 7).
- The Dashboard, the accounts list and Place order, which the roadmap redrew (UI3, UI5, UI6, UI7).
- The pages of "Pages left as they are".
- A figure the page does not show today: the net worth of a Customer on the customer page, a count on a tab.
- The Customer Portal and the Back Office.

---

## Routes

No route is removed, and every address of today opens what it opened. A route in **bold** is new.

| Path | Who | Notes |
| --- | --- | --- |
| `/accounts/:id` | as today | The tab Overview |
| **`/accounts/:id/holdings`** | as `/accounts/:id` | The tab Holdings |
| **`/accounts/:id/activity`** | as `/accounts/:id` | The tab Activity |
| `/accounts/:id/valuation` | as today | The tab Valuation. The page of today, under the header of the account |
| `/accounts/:id/advisory-fee` | as today | The tab Advisory fee, for a Custodial account |
| **`/accounts/:id/settings`** | as `/accounts/:id` | The tab Settings, for a Custodial account |
| `/customers/:id` | as today | The tab Accounts |
| **`/customers/:id/accounts`** | as `/customers/:id` | The tab Accounts for a ComplianceOfficer, whose first tab is Due diligence; for a TenantAdmin and an Adviser it opens `/customers/:id` (PS4), added by [adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) (accepted 2026-12-18) |
| `/customers/:id/performance` | as `/customers/:id` | The tab Performance, added by [adviser-portal-performance.md](adviser-portal-performance.md) (RT14) |
| `/customers/:id/due-diligence`, and under it `/edit`, `/documents/new`, `/documents/:documentId`, `/verifications/new` and `/submissions/:number` | as `/customers/:id` | The tab Due diligence, its three forms and its two pages, added by [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) (DD1). The forms and the pages show the header and the tabs, with Due diligence current |
| **`/customers/:id/due-diligence/screening`** and **`/customers/:id/due-diligence/parties/:partyId/screenings/new`** | as `/customers/:id` | The Screening page and the form of an own search, under the tab Due diligence, for a holder of the compliance permissions, added by [adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md) (accepted 2026-12-17). They show the header and the tabs, with Due diligence current |
| **`/customers/:id/due-diligence/review`** | as `/customers/:id` | The Review page, under the tab Due diligence, added by [adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md) (accepted 2026-12-17). It shows the header and the tabs, with Due diligence current |
| **`/customers/:id/due-diligence/parties/new`**, **`/customers/:id/due-diligence/parties/:partyId`** and **`/customers/:id/due-diligence/parties/:partyId/edit`** | as `/customers/:id` | The form of a new related party (`?kind=person` or `?kind=entity`), the page of one party and the form that changes it, added by [adviser-portal-due-diligence-entities.md](adviser-portal-due-diligence-entities.md) (accepted 2026-12-18). They show the header and the tabs, with Due diligence current |
| **`/customers/:id/due-diligence/identity-checks/new`** and **`/customers/:id/due-diligence/verifications/:verificationId/link`** | as `/customers/:id` | The form that asks for an identity check of a person (`?party=`) and the form that completes the link of an electronic verification, added by [adviser-portal-due-diligence-identity-checks.md](adviser-portal-due-diligence-identity-checks.md) (accepted 2026-12-18). They show the header and the tabs, with Due diligence current |
| **`/customers/:id/due-diligence/verifications/:verificationId/records`** | as `/customers/:id` | The form that records the receipt of the verification records of a verification by reliance, added by [adviser-portal-due-diligence-reliance.md](adviser-portal-due-diligence-reliance.md) (accepted 2026-12-18). It shows the header and the tabs, with Due diligence current |
| **`/customers/:id/advice`**, and under it `/fact-find/edit`, `/risk-profile/new` and `/risk-profile/assessments/:assessmentId` | as `/customers/:id`; the two forms TenantAdmin and Adviser | The tab Advice with the sections Fact find and Risk profile, the form of the fact find, the form that records an assessment and the page of one assessment, added by [adviser-portal-advice.md](adviser-portal-advice.md) (AV1; accepted and landed 2026-12-23). They show the header and the tabs, with Advice current |
| **`/customers/:id/advice/records/new`**, **`/customers/:id/advice/records/:recordId`**, **`/customers/:id/advice/records/:recordId/edit`** and **`/customers/:id/advice/fact-find/versions/:number`** | as `/customers/:id`; the two forms TenantAdmin and Adviser | The form of a new advice record, the page of a record, the form of a record in preparation and the page of one version of the fact find, added by [adviser-portal-advice-records.md](adviser-portal-advice-records.md) (accepted and landed 2026-12-23). They show the header and the tabs, with Advice current |
| **`/advice-records`** | TenantAdmin, Adviser, ComplianceOfficer | The advice records in the caller's scope, the item Advice records of the group Customers and accounts, added by [adviser-portal-advice-records.md](adviser-portal-advice-records.md) (AR16; accepted and landed 2026-12-23) |
| **`/disclosure-statement`** and **`/disclosure-statement/versions/:number`** | TenantAdmin, Adviser, ComplianceOfficer | The disclosure statement of the firm and one version of it, read only, the item Disclosure statement of the group Firm setup, added by [adviser-portal-disclosure.md](adviser-portal-disclosure.md) (DS1 to DS5; accepted and landed 2026-12-24) |
| **`/advisers/:id/statement/new`** and **`/advisers/:id/statement/versions/:number`** | TenantAdmin | The form of a new version of an adviser statement and one version, added by [adviser-portal-disclosure.md](adviser-portal-disclosure.md) (DS6 to DS10; accepted and landed 2026-12-24). The page of an Adviser has a section Adviser statement |
| **`/customers/:id/advice/disclosure`**, **`/customers/:id/advice/disclosure/new`** and **`/customers/:id/advice/disclosure/:disclosureId`** | as `/customers/:id`; the form TenantAdmin and Adviser | The disclosure of a Customer, the form of a disclosure line and the page of one line, added by [adviser-portal-disclosure.md](adviser-portal-disclosure.md) (DS14 to DS25; accepted and landed 2026-12-24). They show the header and the tabs, with Advice current |
| **`/customers/:id/tax`** | as `/customers/:id` | The tab Tax details |
| **`/customers/:id/bank-accounts`** | as `/customers/:id` | The tab Bank accounts. `/customers/:id/bank-accounts/new` is its form, as today |
| **`/customers/:id/reports`** | as `/customers/:id` | The tab Reports |
| **`/screening-hits`** | A holder of the compliance permissions | The hits of the firm, the item Screening hits of the group Compliance, added by [adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md) (accepted 2026-12-17) |
| **`/review-reasons`** | TenantAdmin, Adviser, ComplianceOfficer | The review reasons in the caller's scope, the item Review reasons of the group Compliance, added by [adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md) (accepted 2026-12-17) |
| **`/monitoring-alerts`**, **`/monitoring-alerts/:id`**, **`/suspicion-records`**, **`/suspicion-records/new`** and **`/suspicion-records/:id`** | A holder of the compliance permissions | The alerts of the firm and one alert, the items Alerts of the group Compliance; the suspicion records of the firm, a new one and one record, the item Suspicion records, added by [adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md) (accepted 2026-12-18) |
| **`/reliance-arrangements`**, **`/reliance-arrangements/new`**, **`/reliance-arrangements/:id`** and **`/reliance-arrangements/:id/edit`** | TenantAdmin, Adviser, ComplianceOfficer; the form, for a holder of the compliance permissions | The reliance arrangements of the firm, a new one, one arrangement and the form that changes it, the item Reliance arrangements of the group Compliance, added by [adviser-portal-due-diligence-reliance.md](adviser-portal-due-diligence-reliance.md) (accepted 2026-12-18) |
| `/reports` | as today | The tab Reports: the reports and the form of the one chosen |
| **`/reports/schedules`** | as `/reports` | The tab Schedules |
| **`/reports/history`** | as `/reports` | The tab History |
| `/fees/trade`, `/fees/advisory` | as today | Tabs, as today |
| `/fees/advisory-runs` | TenantAdmin | A third tab of Fees |
| `/interest/rates`, `/interest/runs` | as today | Two tabs |
| `/ledger-check`, `/ledger-replays` | as today | Two tabs |
| `/bank-reconciliations`, `/bank-reconciliations/history` | as today | Two tabs |
| `/custodian-reconciliations`, `/custodian-reconciliations/history` | as today | Two tabs |
| `/portfolios/:id` | as today | The page that is read |
| **`/portfolios/:id/edit`** | as the form of today | The form of the name and the target lines |
| **`/portfolios/:id/purpose`** | TenantAdmin, Adviser | The form of what the portfolio is for ([adviser-portal-portfolios.md](adviser-portal-portfolios.md) P23; accepted and landed 2026-12-23) |
| **`/managed-funds`**, **`/managed-funds/new`**, **`/managed-funds/:id`** with `/edit`, `/valuations`, `/valuations/:date`, `/unit-prices`, `/unit-prices/:date`, `/unit/new`, `/register`, `/settings`, `/settings/pricing/new` and `/settings/pricing/:settingsId/edit` under it | TenantAdmin, ComplianceOfficer; a form, TenantAdmin | The managed funds of the firm and the page of one, added by [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) (accepted and landed 2026-12-27) |
| **`/accounts/:id/apply`**, **`/accounts/:id/redeem`**, **`/dealing-instructions`** and **`/dealing-instructions/:id`** | TenantAdmin, Adviser; the last two also a ComplianceOfficer | The two forms of dealing in units under an account, the instructions and one of them, added by [adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md) (accepted and landed 2026-12-27) |
| **`/managed-funds/:id/dealing`** and **`/managed-funds/:id/dealing/settlements/:settlementId`** | TenantAdmin, ComplianceOfficer | The tab Dealing of a fund and one dealing settlement, added by [adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md) (accepted and landed 2026-12-27) |
| **`/managed-funds/:id/charges`**, with `/rates/new`, `/rates/:rateId/edit`, `/expenses/new`, `/expenses/:expenseId`, `/expenses/:expenseId/edit`, `/accruals` and `/payments/:paymentId` under it | TenantAdmin, ComplianceOfficer; a form, TenantAdmin | The tab Charges of a fund, its forms and its pages, added by [adviser-portal-fund-charges.md](adviser-portal-fund-charges.md) (accepted and landed 2026-12-27) |
| **`/managed-funds/:id/price-checks`**, **`/managed-funds/:id/price-checks/:date`**, **`/managed-funds/:id/pricing-errors`** with `/new`, `/:errorId` and `/:errorId/edit` under it | TenantAdmin, ComplianceOfficer; a form, TenantAdmin | The price check of a fund and of one day, the pricing errors of a fund, one of them and its form, under the tab Unit prices, added by [adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) (accepted and landed 2026-12-29) |
| **`/fund-tax`**, **`/managed-funds/:id/tax`** with `/settings/new`, `/settings/edit`, `/income` and `/income/:date` under it | TenantAdmin, ComplianceOfficer; a form, TenantAdmin | The funds of the firm with the state of their tax, and the page of the tax of one, added by [adviser-portal-fund-income.md](adviser-portal-fund-income.md) (accepted and landed 2027-01-01) |
| **`/managed-funds/:id/tax/attributions`** with `/:date`, **`/managed-funds/:id/tax/quarters`** with `/:quarterId` and `/:quarterId/record-payment`, **`/managed-funds/:id/tax/unit-holders`** | TenantAdmin, ComplianceOfficer; the form, TenantAdmin | The attribution of the income of a fund, its tax quarters and its unit holders with their rates, added by [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) (accepted and landed 2027-01-01) |
| **`/accounts/:id/fund-tax`** | as `/accounts/:id` | The tax lines of an account, under the tab Holdings, added by [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) (accepted and landed 2027-01-01) |
| **`/managed-funds/:id/tax/years`** with `/:taxYear` | TenantAdmin, ComplianceOfficer | The tax years of a fund, one of them with its unit holders, and the Inland Revenue files that were made, added by [adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) (accepted and landed 2027-01-01) |
| **`/fund-updates`** with `/:managedFundId` | TenantAdmin, Adviser, ComplianceOfficer | The funds of the firm and their fund updates, and the released fund updates of one, added by [adviser-portal-fund-update.md](adviser-portal-fund-update.md) (accepted and landed 2027-01-01) |
| **`/managed-funds/:id/fund-updates`** with `/:quarterEnd`, `/returns`, `/texts`, `/texts/edit`, `/target-mix`, `/target-mix/new` and `/target-mix/:mixId/edit` under it | TenantAdmin, ComplianceOfficer; a form, TenantAdmin | The quarter ends of a fund with the figures, the document and the release of one, its returns, its texts and its target mix, added by [adviser-portal-fund-update.md](adviser-portal-fund-update.md) (accepted and landed 2027-01-01) |
| **`/fund-limits`**, **`/managed-funds/:id/limits`** with `/breaches/new`, `/breaches/:breachId`, `/breaches/:breachId/assess`, `/checks`, `/checks/:date` and `/pie-requirements` under it | TenantAdmin, ComplianceOfficer; a form, TenantAdmin | The funds of the firm with the state of their limits, and the breaches, the checks and the quarter ends of a PIE of one, added by [adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) (accepted and landed 2027-01-01) |

---

## Session

Unchanged.

---

## Calls

No call is added by the pages. A tab sends the reads of its own blocks and not those of another tab (PS5), so each page sends fewer calls when it opens.

Two reads gain an optional parameter, `customerId`: `GET /reports/executions` and `GET /reports/schedules` (PS24). That is a server change, and its rule belongs to [reports](../features/reports.md): "Server part" below. No BFF prefix changes; `/reports` is allowed already.

---

## Secondary navigation

The portal has two levels of navigation, and names both:

- **The nav** is the first level: the items of the shell, in nav groups ([adviser-portal-nav-groups.md](adviser-portal-nav-groups.md)). An item is a subject or a list of subjects: Customers, Accounts, Reports, Fees.
- **The secondary navigation** is the second level: the links between the pages of one subject, shown on the page, under the header of the subject. It has **one form, page tabs**. A button in a heading, a link in a sentence and tabs kept in the state of a page are not secondary navigation, and no page uses them as one.

There is no third level. A link to a page of another subject (the Customer of an account, Period close from the ledger check) is a link, and stays where it is read.

A spec that adds a view to a subject says which it is: a nav item, by the table of nav groups, or a tab of the subject's secondary navigation, by PS8. It does not choose a form.

| ID | Rule |
| --- | --- |
| PS1 | **Page tabs** are the secondary navigation: a row of links under the header of a page. Each tab is a route. A reload stays on the tab, the back button returns to the tab before, and a link can open any tab. A tab is current on its own route and on the routes under it. A tab may name other paths that it is current on, for pages that stand under it and whose routes are beside its own ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) point 1; accepted and landed 2026-12-29). |
| PS2 | One shared component draws them, in `components`. It replaces the tab row of Fees and the tabs of Reports. Feature code draws no tab row of its own; a test reads the sources for one, as the tests of colour and width do. |
| PS3 | **The header stays.** Above the tabs are the title of the subject, the few fields that say what it is, and the actions on the subject itself. They are the same on every tab. |
| PS4 | **The first tab is the address of the subject** (`/accounts/:id`, `/customers/:id`, `/reports`). So every link of today opens the first tab. |
| PS5 | A tab reads what it shows. A read that only another tab needs is not sent. The reads of the header are sent on every tab. |
| PS6 | A tab is shown by role and by the kind of the subject, by the rule of the block it holds. A tab with no block for this subject is not shown, and a tab is never disabled. The route of a tab that is not shown answers as it does today (the sentence for the role on `/interest/runs`, the sentence for an External account on `/accounts/:id/advisory-fee`); a new route with nothing to show opens the first tab. |
| PS7 | **One level.** A tab holds no tabs. A page has at most seven: six until the tab Advice of the customer page ([adviser-portal-advice.md](adviser-portal-advice.md), point 1; accepted and landed 2026-12-23). At a narrow window the row scrolls sideways; a tab does not wrap to a second line and is not hidden in a menu. |
| PS8 | **When a page has tabs.** A page has tabs when it holds two or more jobs that a reader does not do together, or when two pages are about one subject and each is reached from the other. A block stays a section of its tab when it is read with the blocks beside it. A form that writes stays a page of its own (`/new`, `/edit`, `/order`, `/transfer`), reached from the tab that holds what it changes, and it returns to that tab. |

The nav is not changed by the secondary navigation: the item of the subject is current on every tab, by the rule of nav groups NG6.

---

## The page of an account

| ID | Rule |
| --- | --- |
| PS9 | The account page has the tabs **Overview**, **Holdings**, **Activity**, **Valuation**, **Advisory fee** and **Settings**, in this order. An External account has the first four: it has no advisory fee, and no setting of today applies to it. A ComplianceOfficer has the first four for an account of either custody mode, read only ([adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md); accepted 2026-12-18). A fund account, whose owner is a managed fund and no Customer, has Overview, Holdings, Activity, Valuation and Settings, and no Advisory fee ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) FU34; accepted and landed 2026-12-27). |
| PS10 | **The header** holds the name of the account, a line with the Customer as a link to `/customers/:customerId`, the type, the custody tag, the currency and the status, and "Close" or "Reopen" as today. Under that line, in the muted small text, the account's own id, labelled "Id", with the button that copies it ([frontend-conventions](frontend-conventions.md), "Session"). The notice of a closure (D53, D55, FA33) is under it, on every tab. For a Customer with an end of the business relationship in force, "Reopen" of a Closed account is replaced by its sentence ([adviser-portal-due-diligence-file.md](adviser-portal-due-diligence-file.md) DF5; accepted 2026-12-18). The header of a fund account names its fund as a link in the place of the Customer ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) FU33; accepted and landed 2026-12-27). |
| PS11 | **Overview** holds the cash figures of the card of today (Cash to Interest accrued; the type, custody, currency and status moved to the header), the chart "Value over the last 90 days", which for a Custodial account is now the section "Value and return" ([adviser-portal-performance.md](adviser-portal-performance.md) RT1–RT13), and one section **In progress** with the tables of open orders, open transfers, open withdrawals and adjustments waiting for approval, each under its title, each only when it has a row, as today. When none has a row the section reads "Nothing in progress." The section In progress of a Custodial account of a Customer also has the table "Applications and redemptions" of the instructions that wait ([adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md) UD19; accepted and landed 2026-12-27). The Overview of a fund account has no "Value and return" ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) FU34). |
| PS12 | **Holdings** holds the table of holdings, with the Target column when the account follows a portfolio, and a line that says which portfolio it follows, with a link to the Settings tab. For a ComplianceOfficer, who has neither of the two and no tab Settings, it also holds the read-only block Portfolio and advice: the assignments the account had, with the advice link of each ([adviser-portal-advice-records.md](adviser-portal-advice-records.md) AR26; accepted and landed 2026-12-23). For a Custodial account of a Customer it also has "Apply for units", and "Redeem" with the reserved units on a holding of units ([adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md) UD1 to UD3; accepted and landed 2026-12-27). A Custodial account of a Customer that a managed fund worked out tax for has the section "Tax of managed funds", with a link to the page `/accounts/:id/fund-tax`, which stands under this tab and is no tab ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) FT30, FT31; accepted and landed 2027-01-01). That page has the tax summaries of the account above its tax lines ([adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) TS31; accepted and landed 2027-01-01). |
| PS13 | **Activity** holds the table of Transactions with a pager: every Transaction of the account, newest first, 20 to a page, with Reverse as today. The Type cell links to the Transaction; there is no column "Transaction" ([names-not-ids](../fixes/names-not-ids.md) P5). |
| PS14 | **Valuation** is "Value on a day", and **Advisory fee** is the page of the advisory fee of the account (FA21), which already shows the rates, the amount accrued and the unpaid fee above its charges. Both pages exist; they lose their own title and the line that names the account, which the header now does. The "Advisory fee" section of FA19 and FA20 leaves the account page: the tab says the same. The unpaid fee stays among the cash figures of Overview (FA18). The page of one charge stays a page under the Advisory fee tab. |
| PS15 | **Settings** holds Portfolio (assign, unassign, rebalance), Dividends and Deposit instructions, as three sections. The section Portfolio also holds the choice of advice in the Assign control, the advice link of the assignment with "Link advice", and the earlier assignments, folded shut ([adviser-portal-advice-records.md](adviser-portal-advice-records.md) AR17 to AR20; accepted and landed 2026-12-23). A fund account has Deposit instructions only ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) FU34; accepted and landed 2026-12-27). |

**Actions.** The row of links goes. Each action is on the tab that shows what it changes, at the right of the tab's first section, and "Close" stays in the header:

| Tab | Custodial account | External account |
| --- | --- | --- |
| Overview | Transfer, Convert, Withdraw, Adjust | Transfer, Convert, "Cash in or out" |
| Holdings | Place order, Apply for units, Transfer securities | "New transaction" |
| Activity | — | "New transaction" |

"Cash in or out" opens New transaction on TransferIn, and "New transaction" opens it on Buy; the type is chosen there (PS32). So an External account has two links where it has nine today. This is point 3. A fund account has Convert and Adjust on Overview and Place order on Holdings, and no other ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) FU34, FU35; accepted and landed 2026-12-27).

---

## The page of a managed fund

Accepted and landed 2026-12-27 ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md), [adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md), [adviser-portal-fund-charges.md](adviser-portal-fund-charges.md)).

| ID | Rule |
| --- | --- |
| PS37 | The page of a managed fund has the tabs **Overview**, **Valuation**, **Unit prices**, **Register**, **Dealing**, **Charges** and **Settings**, in this order, each a route, for a TenantAdmin and a ComplianceOfficer. Seven is the most a page may have (PS7): the next view of a fund is not an eighth tab. The page of a day, of a settlement, of an expense, of a payment and of the accruals, and each form, stand under their tab and keep the header and the tabs. The pages of the pricing errors and of the price check, `/pricing-errors` and `/price-checks` of the fund, stand under Unit prices ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) PE1; accepted and landed 2026-12-29). |
| PS38 | The tax of a managed fund is a page of its own, `/managed-funds/:id/tax`, and is not drawn under the header and the tabs of the page of the fund. It has a header, a notice and page tabs, each a route: **Overview**, **Income**, **Attribution**, **Quarters**, **Unit holders** and **Tax years**, in this order: the third to the fifth by [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) (FT1; accepted and landed 2027-01-01), the sixth by [adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) (TS1; accepted and landed 2027-01-01). A tab is shown from the cut that adds it, for every fund and for both roles, and the page of a day, the page of a quarter, the page of a tax year and the forms stand under their tab. The nav item Fund tax is current on it ([adviser-portal-fund-income.md](adviser-portal-fund-income.md) FI6, FI8; accepted and landed 2027-01-01). |
| PS39 | The fund updates of a managed fund are a page of their own, `/managed-funds/:id/fund-updates`, as its tax is (PS38). It has a header and page tabs, each a route: **Quarter ends**, **Returns**, **Texts** and **Target mix**, in this order, for every fund and for both roles. The page of a quarter end stands under Quarter ends, and each form under its tab. The nav item Fund updates is current on it ([adviser-portal-fund-update.md](adviser-portal-fund-update.md) UP2, UP8; accepted and landed 2027-01-01). |
| PS40 | The limits of a managed fund are a page of their own, `/managed-funds/:id/limits`, as its tax is (PS38). It has a header and page tabs, each a route: **Breaches**, **Checks** and **PIE requirements**, in this order, for every fund and for both roles. The page of a breach and the two forms stand under Breaches, and the check of a day under Checks. The nav item Fund limits is current on it ([adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) FL1, FL4, FL5; accepted and landed 2027-01-01). |

---

## The page of a Customer

| ID | Rule |
| --- | --- |
| PS16 | The customer page has the tabs **Accounts**, **Due diligence**, **Advice**, **Performance**, **Tax details**, **Bank accounts** and **Reports**, in this order: seven, the most a page has (PS7). Advice is the tab of [adviser-portal-advice.md](adviser-portal-advice.md) (AV1 to AV17) and of [adviser-portal-advice-records.md](adviser-portal-advice-records.md) (AR1 to AR15), both accepted and landed 2026-12-23. For a ComplianceOfficer Advice is the second of four tabs, read only, after Due diligence. Accounts, Tax details, Bank accounts and Reports each have the block of today; Performance is the tab of [adviser-portal-performance.md](adviser-portal-performance.md) (RT14–RT17); Due diligence is the tab of [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) (DD1–DD22; accepted 2026-12-14, landed 2026-12-14). An Adviser and a TenantAdmin see all six. For a ComplianceOfficer the page shows the header and the three tabs **Due diligence**, **Accounts** and **Bank accounts**, in this order, read only, and `/customers/:id` opens Due diligence ([compliance-role.md](../features/compliance-role.md) R23; accepted 2026-12-17, landed 2026-12-17; [adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md), accepted 2026-12-18). Tax details also has the section "Investor rate for managed funds" ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) FT26 to FT29; accepted and landed 2027-01-01). Its item "IRD number" has actions of its own, and under the investor rate stands the section "Managed funds in a tax year" ([adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) TS25 to TS30; accepted and landed 2027-01-01). |
| PS17 | **The header** holds the name, a line with the email and the status, and "Edit" and "Disable" or "Enable" as today. "Created" and "Id" are a line of small text under it. It also holds "Tell the firm", on every tab, for everyone who reads the Customer ([adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md) AM7; accepted 2026-12-18). For a Customer with an end of the business relationship in force it has the badge "Relationship ended" and a line with the day and the keep-until day ([adviser-portal-due-diligence-file.md](adviser-portal-due-diligence-file.md) DF1; accepted 2026-12-18). |
| PS18 | "New account" is on Accounts and "Add bank account" on Bank accounts. Each form returns to its tab. The Reports tab is PS25. |

---

## Reports

One form for the three places that show reports: `/reports` for the reports of a book and of the firm, and the Reports tab of a Customer.

| ID | Rule |
| --- | --- |
| PS19 | **Three views**, with the same components in each place: **Reports** (what can be run, and the form of the one chosen), **Schedules**, **History**. On `/reports` they are three page tabs. On the customer page they are three sections of the Reports tab, in this order, because a tab holds no tabs (PS7). For a TenantAdmin `/reports` has a fourth tab, Batches ([adviser-portal-reports](adviser-portal-reports.md) D123; accepted 2026-12-08, landed 2026-12-09). |
| PS20 | **Reports is a list, not a select.** Each report the user can run is a row: its name, what it shows (`function`), and "Run". "Run" shows the form of that report under the list, with the report named above it. A report whose form the portal does not know shows the sentence of today. |
| PS21 | **Schedules is a table**: Report, Frequency, Parameters, Status ("Active" or "Inactive", a status badge), and Edit and "Disable schedule" as today. A select "Report" filters it and does nothing else. A button **"New schedule"** opens the form: the report, from those that can be scheduled, then the fields of today. Edit opens the same form for the row. |
| PS22 | **History is a table** with the columns the contract names: Report, Status, Trigger, Created, Parameters, As of, and Download for a run that succeeded. A select "Report" filters it. It keeps its pager. |
| PS23 | **A run that was just queued is shown where it was queued.** Under the form, in place of "Report queued": the name of the report, the status of the run, read every 2 seconds as today, Download when it has succeeded, and a link to History. |
| PS24 | **On the customer page, History is the history of that Customer, and Schedules the schedules of that Customer.** Both read with the Customer as a filter: `GET /reports/executions?scope=Customer&customerId=` and `GET /reports/schedules?scope=Customer&customerId=` (reports R18, "Server part"). The page no longer filters the schedules itself. |
| PS25 | **On `/reports`, the reports of the firm are in the tabs.** For a TenantAdmin of a firm with a report of scope `Tenant`: the list of PS20 has the reports of both scopes, each with "An adviser's book" or "The firm" in a column **For**. Schedules is one table with the same column. History has a filter **For**, with "An adviser's book" first, because the runs are read by scope and are paged. The block "Firm reports" goes. The Customer-scoped reports that take a report batch, and the schedules for every Customer, are in the same list and table with "Customers who have it on" in the column **For** (D121, D122; accepted 2026-12-08, landed 2026-12-09). |
| PS26 | The Reports page is on the shared page components: `Page`, `PageHeading`, the page tabs. The rule "leaving a tab clears the choice" goes with the shared state it was written for. |

---

## Pages beside each other

Each set gets a secondary navigation: page tabs under one title. The pages keep what they show.

| ID | Set | Tabs | What goes |
| --- | --- | --- | --- |
| PS27 | Fees | Trade fees, Advisory fees, **Advisory fee runs** (TenantAdmin) | The button "Advisory fee runs" in the heading of one tab |
| PS28 | Interest | **Rates**, **Runs** (TenantAdmin) | The button "Interest runs" in the heading. The title of the page and the label of its nav item become "Interest" |
| PS29 | Ledger check | **Check**, **Replay records** | The link "Ledger replay records" in the line under the note. The link to Period close stays: it is a page of another subject |
| PS30 | Bank reconciliation, and Custodian reconciliation | **Accounts**, **History** | Nothing. History opens for every account; the link on the page of one reconciliation still opens it for that account |

"New schedule", "New interest rate" and the like stay in the heading: they act on the tab that is open and are shown on that tab only.

---

## Server part: the runs of one Customer

One rule of [reports](../features/reports.md): **R18**, added there in place when this file was accepted (2026-12-04). reports.md owns the rule; the table below says where it is written, and the text of R18 is repeated here so that cut 3 can be read from one file. If the two differ, reports.md is right.

**Why a change in place and not a Feature Spec of its own.** The change is one optional parameter on two reads. It adds no route, table, script, permission, problem code, Domain type or BFF prefix, and it changes no answer for a caller that does not send the parameter. The accounts list had a Feature Spec because it added a field, a search, a parameter and a complete order of a list. Here the rule, its place in §8.1 and its tests fit in the table below. reports.md has been changed in place by a portal contract before: its R5, by the Customer Portal (its History, 2026-11-02). The docs rule holds: the body is edited, a row is added to "History", and no "Amendment" section is appended ([README](../README.md), "Current design, not history").

| Where in reports.md | What is there |
| --- | --- |
| §4, row **R18** | `GET /reports/executions` and `GET /reports/schedules` take an optional `customerId`, the PublicId of a Customer. With it the list keeps the rows whose stored `parameters.customerId` is that id, and no other: a row of a Book-scoped or Tenant-scoped report has none and is left off. It is a filter inside what the caller can see (R5, R6, R8), applied before paging, and `totalCount` counts the filtered set. It joins `scope` and `reportId`. An id the caller cannot see (another Tenant's Customer, for an Adviser a Customer that is not assigned, for a Customer another Customer), and an id that is no Customer, give an empty list with 200: the id is a filter of a list, not a resource, so there is no 404 and no 403. A value that is not a GUID is 400. |
| §8, the rows of the two routes | "Optional `customerId`: R18" |
| §8.1, after the paragraph of each list | The parameter, in the words of R18 |
| §10, "Customer page" | "History defaults to all Customer-scoped executions" becomes: History and Schedules read with `customerId`, the page's Customer (R18) |
| §13 History | 2026-12-04, with this file: R18, §8, §8.1, §10 |

Tests, written first, in `Application.FunctionalTests`, folder `Reports/`, with the two-tenant fixture:

- A TenantAdmin with runs of two Customers: `customerId` of one gives the runs of that one, with `totalCount` of that one, across two pages.
- `customerId` with `reportId`, and with `scope=Customer`; with `scope=Book` the list is empty.
- No `customerId`: the list of today, row for row.
- An Adviser with the id of a Customer that is not assigned: 200 and an empty list. The id of another Tenant's Customer: the same. A Customer with the id of another Customer: the same.
- A value that is not a GUID: 400.
- The same cases for `GET /reports/schedules`.

[api-design.md](../api-design.md) has the parameter in the rows of the two routes (§7.8).

---

## The page of a portfolio

| ID | Rule |
| --- | --- |
| PS31 | `/portfolios/:id` is read: the base currency and the status, the target lines as a table (Instrument, Weight), and "Assigned accounts" with its two actions as today. "Edit" in the heading opens `/portfolios/:id/edit`, the form of today, which returns to the page. "Disable" stays in the heading. The page has two sections and no tabs. With [adviser-portal-portfolios.md](adviser-portal-portfolios.md) P21 to P23 (accepted and landed 2026-12-23) the first section has two more blocks above the target lines, "What it is for" and "Asset mix", and "Edit what it is for" opens a second form at `/portfolios/:id/purpose`, which returns to the page. |

---

## New transaction

| ID | Rule |
| --- | --- |
| PS32 | The title of the form names the type: "Buy", "Stock in", "Dividend". The type is chosen from a select with groups: **Trade** (Buy, Sell), **Securities in or out** (StockIn, StockOut), **Corporate action** (Split, Bonus, Scrip), **Income** (Dividend, Interest), **Cash** (TransferIn, TransferOut), with the types the account takes, as today. The route and its `type` parameter stay. |

---

## Pages left as they are

Looked at and not changed. A page of one record that shows the steps of one piece of work is long for a reason: the reader follows it from top to bottom.

| Page | Why it stays |
| --- | --- |
| The Dashboard, the accounts list, Place order | Redrawn by UI3, UI5, UI6 and UI7 |
| A Transaction, an order, a withdrawal, a transfer of securities, a trade settlement, a bank receipt, an adjustment, a rebalance, a corporate action | One record. The sections are its state, its decision and its actions, in the order they happen |
| A migration batch | One record with four sections (Totals, Issues, Entries, Bank receipts) that are checked together before Submit |
| Period close | Three sections of one job: the close date, the form that changes it, the changes made, in a list with a pager |
| The ledger check | One report, read from top to bottom, with a link per account |
| Every list with a filter bar | One table and its filters |
| Profile | A card and two small forms |
| An Adviser | A card and one link |

---

## Cuts

Five cuts, each landed alone, in this order. Each depends only on the first.

| Cut | What | Rules |
| --- | --- | --- |
| 1 | The shared page tabs, and the sets that are tabs with no other change: Fees, Interest, the ledger check, the two reconciliations | PS1–PS8, PS27–PS30 |
| 2 | Reports: the page, and the three views as components | PS19–PS23, PS25, PS26 |
| 3 | The customer page, with the server part first: reports R18 by its failing tests, then the pages | PS16–PS18, PS24, reports R18 |
| 4 | The account page | PS9–PS15 |
| 5 | The portfolio page and New transaction | PS31, PS32 |

Cut 1 is first because it proves the component on pages where nothing else moves. Cut 2 is before cut 3 because the Reports tab of a Customer is made of its components.

### Cuts landed

| Cut | Landed |
| --- | --- |
| 1 The shared page tabs and the tab sets | 2026-12-04 |
| 2 Reports | 2026-12-04 |
| 3 The customer page | 2026-12-04 |
| 4 The account page | 2026-12-04 |
| 5 The portfolio page and New transaction | 2026-12-04 |

Each cut was looked at in a browser before it landed (2026-12-04): its pages, each tab of each, at 1,440 px and 600 px, in both themes, as a TenantAdmin, with the calls answered from fixtures; the account page also at 400 px, where its row of six tabs scrolls sideways inside itself.

---

## Acceptance (PS)

The rules above are the acceptance rows; each is asserted by a portal test of its page. Across them:

| ID | Behaviour |
| --- | --- |
| PS33 | Every address of today opens a page that shows what it showed, on the first tab or on the tab that holds it. |
| PS34 | On every tab the nav item of the subject is current. |
| PS35 | A tab that is open sends no read of a block that is on another tab. |
| PS36 | No field, column or sentence of a block that moved has changed, other than those the rule names. |

---

## Tests

Portal tests, beside each page, and functional tests for the server part. For a page with tabs: the tabs a role sees, in order; the tab that is current at each route; the header on every tab; the blocks of each tab; the calls a tab does not send. For Reports: the list of reports with its "For" column, the table of schedules and "New schedule", the table of History, the run shown under the form. No test asserts a colour or a width.

| Rows | Where |
| --- | --- |
| PS1, PS6, PS7 | `components/PageTabs.test.tsx`: the tabs in order, the tab current by route and under it, a tab left out, one row that scrolls |
| PS2 | `src/pageTabs.test.ts`, which reads every source under `src/features` that is not a test, as `src/controlWidth.test.ts` does, and names the file and the line of an import of the tabs of the ui kit, a `NavLink`, a `nav` element or a tab role |
| PS9–PS15, PS35 | `features/accounts/AccountPageTabs.test.tsx`: the header, the tabs by custody mode, the blocks of each tab, the actions on their tabs, and the reads of each tab. The tests of each block are in the test file of its feature and open the tab that holds it, with `accountPageRoute` and `openAccountTab` of `src/test/accountPage.tsx` |
| PS16–PS18, PS24 | `features/customers/CustomerDetailPage.test.tsx`; the return of Add bank account in `features/nominatedBankAccounts/NominatedBankAccounts.test.tsx` |
| PS19–PS23, PS26 | `features/reports/ReportsPage.test.tsx`, with `reportRows`, `runReport` and `newSchedule` of `src/test/reports.ts` |
| PS25 | `features/bankReconciliations/BankReconciliations.test.tsx`, "The reports of the firm in the tabs of /reports" |
| PS27–PS30 | The test file of each set: `features/advisoryFees/AdvisoryFeeRunsPages.test.tsx`, `features/interest/InterestPortal.test.tsx`, `features/ledgerCheck/LedgerCheckPage.test.tsx` and `LedgerReplaysPage.test.tsx`, the two reconciliations; the label "Interest" in `layouts/ShellLayout.test.tsx` |
| PS31 | `features/portfolios/PortfolioDetailPage.test.tsx` |
| PS32 | `features/transactions/CreateTransactionPage.test.tsx`; the groups of a select in `components/SelectField.test.tsx` |
| Reports R18 | `tests/Application.FunctionalTests/Reports/ReportsCustomerFilterTests.cs`, with two firms |
| PS33, PS34, PS36 | Every other portal test, with its route and its heading where a block moved |

---

## Found while reading

Not in this slice. Each is named so that it is not lost. The first five were found while reading the pages, the others while building the cuts.

- **The Transactions list filters by an id typed by hand.** The filters "Account" and "Customer" of `/transactions` are text fields that take a PublicId. Closed by [names-not-ids](../fixes/names-not-ids.md) (2026-12-04): each filter is chosen by name.
- **Dividend and Interest on an External account cannot be reached by a link** (PF7). PS32 and the actions of the account page close it.
- **The customer page reads the report catalog three times in three components**, which the cache makes one call. The three selects are the visible form of it.
- **The schedules of a Customer are filtered in the page.** `GET /reports/schedules?scope=Customer` sends the schedules of every Customer the caller can see, and the page keeps those of its Customer. It is right while the list is not paged. R18 gives the schedules the filter of the runs, and the page stops filtering (PS24).
- **`GET /reports/executions` may be called with no scope**, and then sends the runs of every scope the caller can read. The portal never does this. PS25 could use it in place of the filter "For"; it does not, because a run of scope `Customer` carries the id of its Customer and not the name.
- **The schedules read does not check the assignment for every report of scope `Customer`.** `GetReportSchedules` checks the Customer of a Customer Transactions schedule against the Adviser's book, and lets any other schedule through for an Adviser. No other report of scope `Customer` can be scheduled today (the FIF Report and the Tax Year Income Summary are manual only), so no row is shown that should not be. R18 filters after that check, so it does not change it. The runs use `ReportExecutionVisibility` for every report; the schedules could use it too.
- **An empty `customerId=` is 400**, as for any filter bound to a GUID by a route (`?rebalanceId=`, `?reportId=`): it is not a GUID. The portal never sends it.
- **The assigned accounts of a portfolio are read one account at a time.** The page of a portfolio and its edit form read every Brokerage and Other account, then the assignment of each. It was so before PS31; the edit form now reads them too, for the confirm of a change of weights.
- **The type select of New transaction lists the types by their names**, "StockIn", while the title names the type in words, "Stock in" (PS32 names the title only).
- **An External account has no section In progress.** The open orders, transfers, withdrawals and adjustments are of a Custodial account only, as before, so Overview of an External account holds the cash figure and, once valued, the chart.
- **The Advisory fee tab opens on its charges when its summary has nothing to say**, by FA19, the rule the section of the account page had.

---

## Points confirmed

Confirmed by the owner on 2026-12-04, every one as recommended. The alternative of each is kept so that it is not proposed again.

1. **Tabs, not a second column of nav and not sections that fold.** Page tabs. A section that folds keeps the reads and the scroll; a second nav column takes width from the tables, which the portal needs (roadmap U1).
2. **The six tabs of an account and their order**, as PS9. Not taken: Valuation as a link of the Holdings tab, for five tabs.
3. **The actions of an account on the tab of what they change**, and an External account with "Cash in or out" and "New transaction" in place of nine links. Not taken: every action in the header, in two menus, "Cash" and "Securities".
4. **The four tabs of a Customer, with Accounts first.** Not taken: Tax details and Bank accounts on one tab, "Tax and bank".
5. **Reports as a list with "Run", in place of a select.** The portal has five reports, and a select hides what each one is until it is chosen.
6. **The reports of the firm in the tabs, with a column and a filter "For".** Not taken: a nav item of their own for the firm reports.
7. **The nav label "Interest rates" becomes "Interest"**, now that the page has the tabs Rates and Runs. It changes a row of the nav groups table.
8. **The form of a schedule opens under the table**, as the forms of the portal are drawn in the page. Not taken: a dialog. A page of its own if the form grows.
9. **The server part of PS24 is written now**, so that cut 3 lands with a History that is right. The owner asked whether it should be a change of the existing Feature Spec and not a spec of its own; it is: reports R18, in place ("Server part").
10. **One spec with five cuts**, as the page pass and the control widths were. Not taken: a spec for each of the account page, the customer page and Reports.
11. **"Secondary navigation" is a term**, asked by the owner on 2026-12-04, for the words only. It is the second level of navigation of the portal, under the nav, and page tabs are its one form ("Secondary navigation"). Both are glossary terms.

---

## Still open

- A way to say where a form page belongs (PF10): the account or the Customer as a link above the title of every page under it. The header of PS3 does it for a tab; a form page is not a tab.
- A count on a tab ("Bank accounts 1" for one that waits for its check).
- The net worth of a Customer on the customer page.
- The tab a user was on, kept when they open the next account.
- The Customer Portal, which has the same Reports panels in its own tree.

---

## Changes to other docs

Made when this file was accepted (2026-12-04); the last two rows, and the status in the row before them, when the cuts were built and landed (2026-12-04). Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | The route rows of `/accounts/:id` and `/customers/:id`, and the new routes under them; the tabs in the route rows of Interest, the ledger check, the two reconciliations, Fees, Valuation and Advisory fee; D5, D6, D18, D32, D40, D44, D55, D58, D59, D60, D62, D69, D86, D99, D105 and D109 name the tab of their block; a section "Page structure" |
| [adviser-portal-reports.md](adviser-portal-reports.md) | "Current slice", "Routes", "API calls", "Page structure", "Polling", "States", the role matrix: the three views, the list, the two tables, the run under the form, the firm reports in the tabs, `customerId`; R1–R3, R5, R6, R8, R9; D52, D114, D115; "Tests"; "Still open" loses the layout |
| [adviser-portal-fees.md](adviser-portal-fees.md), [adviser-portal-advisory-fees.md](adviser-portal-advisory-fees.md) | The tab row is the shared page tabs (Routes, F1); Advisory fee runs is a tab and its button goes ("The Fees page tabs", FA15); the "Advisory fee" section of an account is the summary of the tab Advisory fee, and its link goes (FA19–FA21) |
| [adviser-portal-portfolios.md](adviser-portal-portfolios.md) | Routes, P3, P12: the page of a portfolio is read, with the form at `/edit`. P5, P7: the Portfolio block of the account page is on Settings. A section "Page structure" |
| [adviser-portal-ledger-check.md](adviser-portal-ledger-check.md), [adviser-portal-valuation-of-a-day.md](adviser-portal-valuation-of-a-day.md) | Routes, the Links line and LC1: the two tabs of the ledger check. VD1, VD2: "Value on a day" is the Valuation tab, under the header of the account; the file gains a History |
| [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) | "Groups": the nav is the first level of navigation, with a pointer to the secondary navigation; "Interest rates" is "Interest" (point 7); a later spec places a nav item there and a tab here. "The current item", NG6: the two additions are tabs |
| [adviser-portal-visual-language.md](adviser-portal-visual-language.md) | "Type and measures": the page tabs as a shared component |
| [frontend-conventions.md](frontend-conventions.md) | A section "Pages": where a new block of a page goes, on the tab of its job or on a new tab of the secondary navigation, by PS8 |
| [../features/reports.md](../features/reports.md), [../api-design.md](../api-design.md) | R18, §8, §8.1, §10 and a row of §13, by "Server part"; the parameter in the rows of the two routes |
| [../glossary.md](../glossary.md) | "Secondary navigation" and "Page tabs", added on 2026-12-04, when the owner fixed the words |
| [README.md](README.md), [../README.md](../README.md), [../roadmaps/adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) | Name this file and its status: accepted, not landed; then accepted and landed (2026-12-04) |
| [adviser-portal-reports.md](adviser-portal-reports.md) | "Customer page — Reports tab": the form keeps its button under the run just queued, so that a second run can be asked (PS23) |
| [adviser-portal-advisory-fees.md](adviser-portal-advisory-fees.md) | "Files": `AdvisoryFeeSection.tsx` holds `AdvisoryFeeSummaryCard`, the summary at the head of the tab Advisory fee, in place of the section of the account page |

## History

What changed in this file after it landed. The text of each change is in git (`git log -p -- docs/adviser-portal/adviser-portal-page-structure.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-04 | [names-not-ids](../fixes/names-not-ids.md) | PS13: the Type cell links to the Transaction, no column "Transaction". "Found while reading": the filters of the Transactions list are closed |
| 2026-12-05 | [frontend-conventions](frontend-conventions.md) | PS10: the header shows the account's own id, labelled "Id", with the button that copies it |
| 2026-12-06 | [adviser-portal-performance.md](adviser-portal-performance.md) | Routes: `/customers/:id/performance`. PS11: the section "Value and return" of a Custodial account. PS16: the tab Performance, second of five |
| 2026-12-08 | [report-batches](../features/report-batches.md) | PS19, PS25: a fourth tab on `/reports` for a TenantAdmin, and a third value of the column **For**. Accepted, not landed |
| 2026-12-14 | [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) | Routes: `/customers/:id/due-diligence` and the five routes under it. PS16: the tab Due diligence, second of six. Accepted, not landed |
| 2026-12-14 | [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) | Landed: the routes of the tab Due diligence and PS16 (six tabs) as built. No rule changed |
| 2026-12-17 | [compliance-role.md](../features/compliance-role.md) | PS16: the customer page of a ComplianceOfficer has one tab. Accepted, not landed |
| 2026-12-17 | [compliance-role.md](../features/compliance-role.md) | PS16 landed as written. No rule changed |
| 2026-12-17 | [adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md) | Routes: `/screening-hits`, `/customers/:id/due-diligence/screening` and `/customers/:id/due-diligence/parties/:partyId/screenings/new`. Accepted, not landed |
| 2026-12-17 | [adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md) | The three routes landed as written. No rule changed |
| 2026-12-17 | [adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md) | Routes: `/review-reasons` and `/customers/:id/due-diligence/review`. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md) | The two routes landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-due-diligence-entities.md](adviser-portal-due-diligence-entities.md) | Routes: `/customers/:id/due-diligence/parties/new`, `/customers/:id/due-diligence/parties/:partyId` and `/customers/:id/due-diligence/parties/:partyId/edit`. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-entities.md](adviser-portal-due-diligence-entities.md) | The three routes landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-due-diligence-identity-checks.md](adviser-portal-due-diligence-identity-checks.md) | Routes: `/customers/:id/due-diligence/identity-checks/new` and `/customers/:id/due-diligence/verifications/:verificationId/link`. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-identity-checks.md](adviser-portal-due-diligence-identity-checks.md) | The two routes landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md) | Routes: `/monitoring-alerts`, `/monitoring-alerts/:id`, `/suspicion-records`, `/suspicion-records/new` and `/suspicion-records/:id`. PS17: "Tell the firm" in the header of the customer page. Accepted, not landed |
| 2026-12-18 | [adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md) | The five routes and "Tell the firm" landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-due-diligence-file.md](adviser-portal-due-diligence-file.md) | PS10: "Reopen" for a Customer with an end in force. PS17: the badge and the line of an ended relationship. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-file.md](adviser-portal-due-diligence-file.md) | The clauses of PS10 and PS17 landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-due-diligence-reliance.md](adviser-portal-due-diligence-reliance.md) | Routes: `/reliance-arrangements`, `/reliance-arrangements/new`, `/reliance-arrangements/:id`, `/reliance-arrangements/:id/edit` and `/customers/:id/due-diligence/verifications/:verificationId/records`. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-reliance.md](adviser-portal-due-diligence-reliance.md) | The five routes landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) | Routes: `/customers/:id/accounts`. PS9, PS16: the tabs of an account and of a Customer for a ComplianceOfficer. Accepted, not landed |
| 2026-12-18 | [adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) | The route and the clauses of PS9 and PS16 landed as written. No rule changed |
| 2026-12-23 | [portfolio-purpose.md](../features/portfolio-purpose.md) | Routes: `/portfolios/:id/purpose`. PS31: the two blocks and the second form of the page of a portfolio. Accepted, not landed |
| 2026-12-23 | [portfolio-purpose.md](../features/portfolio-purpose.md) | The row above landed as written. No rule changed |
| 2026-12-23 | [adviser-portal-advice.md](adviser-portal-advice.md) | Routes: `/customers/:id/advice` and the three routes under it. PS7: at most seven tabs. PS16: the tab Advice, third of seven, and second of four for a ComplianceOfficer. Accepted, not landed |
| 2026-12-23 | [adviser-portal-advice-records.md](adviser-portal-advice-records.md) | Routes: the three routes of an advice record, the page of a version of a fact find, and `/advice-records`. PS12: the block Portfolio and advice for a ComplianceOfficer. PS15: the advice link and the earlier assignments in the section Portfolio. Accepted, not landed |
| 2026-12-23 | [adviser-portal-advice.md](adviser-portal-advice.md) | The rows of the tab Advice landed as written. At a narrow window the row of tabs scrolls and the page does not (PS7), which the page of a Customer did not do with seven tabs. No rule changed |
| 2026-12-23 | [adviser-portal-advice-records.md](adviser-portal-advice-records.md) | The routes, the block Portfolio and advice on Holdings and the section Portfolio landed as written. No rule changed |
| 2026-12-24 | [adviser-portal-disclosure.md](adviser-portal-disclosure.md) | Routes: the seven routes of disclosure, and the section Adviser statement on the page of an Adviser. No rule changed. Accepted, not landed |
| 2026-12-24 | [adviser-portal-disclosure.md](adviser-portal-disclosure.md) | The seven routes and the section Adviser statement landed as written. No rule changed |
| 2026-12-27 | [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md), [adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md), [adviser-portal-fund-charges.md](adviser-portal-fund-charges.md) | Routes: the routes of the three files. A section "The page of a managed fund", PS37. PS9 to PS12, PS15 and the table of actions: a fund account, and what an account has of its units. Accepted, landed 2026-12-27 |
| 2026-12-29 | [adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) | Routes: the five routes of the file. PS1: a tab may name other paths it is current on. PS37: the pages of the pricing errors and of the price check stand under Unit prices. Accepted, landed 2026-12-29 |
| 2027-01-01 | [adviser-portal-fund-income.md](adviser-portal-fund-income.md) | Routes: the routes of the file. PS38, new: the tax of a fund is a page of its own, with its tabs and the order of those to come. Accepted, landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) | Routes: the routes of the file. PS38: the tabs Attribution, Quarters and Unit holders. PS12: the section "Tax of managed funds" on Holdings and the page under it. PS16: the investor rate on Tax details. Accepted, landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) | Routes: the routes of the file. PS38: the tab Tax years, sixth of six. PS16: the IRD number and the section of a tax year on Tax details. PS12: the tax summaries of an account on the page of its tax lines. Accepted, landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-update.md](adviser-portal-fund-update.md) | Routes: the routes of the file. PS39, new: the fund updates of a fund are a page of their own with four tabs. Accepted, landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) | Routes: the routes of the file. PS40, new: the limits of a fund are a page of their own with three tabs. Accepted, landed 2027-01-01 |
| 2027-01-03 | [posting](../features/posting.md) | PS13: the Transactions of the tab Activity are newest first |
