---
title: Adviser Portal — Page structure
status: review
phase: 2
language: en
created: 2026-12-04
updated: 2026-12-04
related:
  - README.md
  - adviser-portal.md
  - adviser-portal-dashboard.md
  - adviser-portal-reports.md
  - adviser-portal-fees.md
  - adviser-portal-advisory-fees.md
  - adviser-portal-portfolios.md
  - adviser-portal-ledger-check.md
  - adviser-portal-valuation-of-a-day.md
  - adviser-portal-nav-groups.md
  - adviser-portal-visual-language.md
  - adviser-portal-control-widths.md
  - frontend-conventions.md
  - ../features/reports.md
  - ../roadmaps/adviser-portal-interface-roadmap.md
  - ../glossary.md
---

# Adviser Portal — Page structure

Portal spec for how a page of the Adviser Portal is divided: which pages hold several jobs in one scroll, and how each is split into tabs with an address. It is item **UI11** of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md), step 11 of its §8. It owns the rows `PS` below.

The pages of the portal were never laid out as pages. The first cut gave a Customer and an account one page each, and every later spec added its section under the last one: bank accounts, tax details and reports on the customer page; the value chart, dividends, deposit instructions, the portfolio, the advisory fee, open orders, transfers, withdrawals and adjustments on the account page. No spec asked whether the page still held one job. Where a spec did need a second view it chose its own way to reach it: a tab, a button in the heading, a link in a sentence.

This file is the review of that state (2026-12-04) and a proposal. It lists what was found, proposes one way to split a page (page tabs, each a route), and gives the split of each page that needs one. It includes the Reports page, which has three tabs today and was looked at on its own: "Reports" below.

**Status is `review`.** It is not a build contract. "Points to confirm" lists what the owner decides before it is accepted. One point needs a server change, which this file does not own: a filter by Customer on the list of report runs (PS24). It needs a Feature Spec of its own, as the accounts list did.

## What was read

Every page component of `src/AdviserPortal/src/features` (81 files named `*Page.tsx`, behind 86 route entries of `app/router.tsx`) and the components each one draws, as a TenantAdmin and as an Adviser, on 2026-12-04. For each page: the blocks it stacks, the actions it offers, the reads it sends when it opens, and how the reader gets to a page beside it.

The pages were read in the source and **not drawn in a browser**. No height was measured. A count below is a count of blocks, buttons or calls in the code, for the account or the Customer that shows the most. Each cut looks at its pages in a browser before it lands, as the earlier cuts did.

## Findings

Ten findings. PF1 to PF4 are pages that hold several jobs. PF5 is the cause they share. PF6 to PF10 are smaller.

| # | Page | What is wrong | Weight |
| --- | --- | --- | --- |
| PF1 | The page of an account, `/accounts/:id` | Up to 13 blocks in one scroll, a row of up to 11 action links of equal weight, 16 reads when it opens | High |
| PF2 | The page of a Customer, `/customers/:id` | Five blocks that are four unrelated jobs; the last block, Reports, is three panels with a select each | High |
| PF3 | Reports, `/reports` | Three tabs with no address; the firm reports repeat the three panels under the tabs, not in them; a filter that opens a form; lists with no columns | High |
| PF4 | Reports on the customer page | The History panel lists the runs of every Customer, and no row names its Customer | High (a wrong reading, not only a layout) |
| PF5 | Pages beside each other | Five ways to reach a sibling page, and no shared component for any of them | Medium |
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

### PF5. Pages beside each other

Five ways to reach a page that belongs to the same subject:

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

- Page tabs: one shared component, and the rules of when a page has them (PS1–PS8).
- The page of an account in tabs, with its header and its actions (PS9–PS15).
- The page of a Customer in tabs (PS16–PS18).
- The Reports page, and the reports of a Customer, in one form (PS19–PS26).
- The sets of pages that are beside each other: Fees, Interest, the ledger check, the two reconciliations (PS27–PS30).
- The page of a portfolio as a page that is read, with its form at `/edit` (PS31).
- New transaction: a title that names the type, and the type chosen from groups (PS32).

**Out**

- Any field, any column and any sentence of a block that moves. A block moves to a tab as it is, with the words and the rules of the row that owns it. The exceptions are named: the lists of PS21 and PS22, which become tables, and the header of PS10.
- The look of a tab. It is the look of the tabs of Fees today, which the [visual language](adviser-portal-visual-language.md) already covers.
- The nav. No item is added, moved or removed. One label is a point to confirm ("Interest", point 7).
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
| **`/customers/:id/tax`** | as `/customers/:id` | The tab Tax details |
| **`/customers/:id/bank-accounts`** | as `/customers/:id` | The tab Bank accounts. `/customers/:id/bank-accounts/new` is its form, as today |
| **`/customers/:id/reports`** | as `/customers/:id` | The tab Reports |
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

---

## Session

Unchanged.

---

## Calls

No call is added by the pages. A tab sends the reads of its own blocks and not those of another tab (PS5), so each page sends fewer calls when it opens.

One call needs a parameter it does not have: `GET /reports/executions` filtered by a Customer (PS24). That is a server change. A portal spec adds no parameter, so it needs a Feature Spec that amends [reports](../features/reports.md). Until it lands, the History of a Customer cannot be right.

---

## Page tabs

The one way a page of the portal is divided.

| ID | Rule |
| --- | --- |
| PS1 | **Page tabs** are a row of links under the header of a page. Each tab is a route. A reload stays on the tab, the back button returns to the tab before, and a link can open any tab. |
| PS2 | One shared component draws them, in `components`. It replaces the tab row of Fees and the tabs of Reports. Feature code draws no tab row of its own; a test reads the sources for one, as the tests of colour and width do. |
| PS3 | **The header stays.** Above the tabs are the title of the subject, the few fields that say what it is, and the actions on the subject itself. They are the same on every tab. |
| PS4 | **The first tab is the address of the subject** (`/accounts/:id`, `/customers/:id`, `/reports`). So every link of today opens the first tab. |
| PS5 | A tab reads what it shows. A read that only another tab needs is not sent. The reads of the header are sent on every tab. |
| PS6 | A tab is shown by role and by the kind of the subject, by the rule of the block it holds. A tab with no block for this subject is not shown, and a tab is never disabled. The route of a tab that is not shown answers as it does today (the sentence for the role on `/interest/runs`, the sentence for an External account on `/accounts/:id/advisory-fee`); a new route with nothing to show opens the first tab. |
| PS7 | **One level.** A tab holds no tabs. A page has at most six. At a narrow window the row scrolls sideways; a tab does not wrap to a second line and is not hidden in a menu. |
| PS8 | **When a page has tabs.** A page has tabs when it holds two or more jobs that a reader does not do together, or when two pages are about one subject and each is reached from the other. A block stays a section of its tab when it is read with the blocks beside it. A form that writes stays a page of its own (`/new`, `/edit`, `/order`, `/transfer`), reached from the tab that holds what it changes, and it returns to that tab. |

The nav is not changed by a tab: the item of the subject is current on every tab, by the rule of nav groups NG6.

---

## The page of an account

| ID | Rule |
| --- | --- |
| PS9 | The account page has the tabs **Overview**, **Holdings**, **Activity**, **Valuation**, **Advisory fee** and **Settings**, in this order. An External account has the first four: it has no advisory fee, and no setting of today applies to it. |
| PS10 | **The header** holds the name of the account, a line with the Customer as a link to `/customers/:customerId`, the type, the custody tag, the currency and the status, and "Close" or "Reopen" as today. The notice of a closure (D53, D55, FA33) is under it, on every tab. |
| PS11 | **Overview** holds the cash figures of the card of today (Cash to Interest accrued; the type, custody, currency and status moved to the header), the chart "Value over the last 90 days", and one section **In progress** with the tables of open orders, open transfers, open withdrawals and adjustments waiting for approval, each under its title, each only when it has a row, as today. When none has a row the section reads "Nothing in progress." |
| PS12 | **Holdings** holds the table of holdings, with the Target column when the account follows a portfolio, and a line that says which portfolio it follows, with a link to the Settings tab. |
| PS13 | **Activity** holds the table of Transactions with a pager: every Transaction of the account, 20 to a page, with Reverse as today. |
| PS14 | **Valuation** is "Value on a day", and **Advisory fee** is the page of the advisory fee of the account (FA21), which already shows the rates, the amount accrued and the unpaid fee above its charges. Both pages exist; they lose their own title and the line that names the account, which the header now does. The "Advisory fee" section of FA19 and FA20 leaves the account page: the tab says the same. The unpaid fee stays among the cash figures of Overview (FA18). The page of one charge stays a page under the Advisory fee tab. |
| PS15 | **Settings** holds Portfolio (assign, unassign, rebalance), Dividends and Deposit instructions, as three sections. |

**Actions.** The row of links goes. Each action is on the tab that shows what it changes, at the right of the tab's first section, and "Close" stays in the header:

| Tab | Custodial account | External account |
| --- | --- | --- |
| Overview | Transfer, Convert, Withdraw, Adjust | Transfer, Convert, "Cash in or out" |
| Holdings | Place order, Transfer securities | "New transaction" |
| Activity | — | "New transaction" |

"Cash in or out" opens New transaction on TransferIn, and "New transaction" opens it on Buy; the type is chosen there (PS32). So an External account has two links where it has nine today. This is point 3.

---

## The page of a Customer

| ID | Rule |
| --- | --- |
| PS16 | The customer page has the tabs **Accounts**, **Tax details**, **Bank accounts** and **Reports**, in this order, each with the block of today. An Adviser and a TenantAdmin see all four. |
| PS17 | **The header** holds the name, a line with the email and the status, and "Edit" and "Disable" or "Enable" as today. "Created" and "Id" are a line of small text under it. |
| PS18 | "New account" is on Accounts and "Add bank account" on Bank accounts. Each form returns to its tab. The Reports tab is PS25. |

---

## Reports

One form for the three places that show reports: `/reports` for the reports of a book and of the firm, and the Reports tab of a Customer.

| ID | Rule |
| --- | --- |
| PS19 | **Three views**, with the same components in each place: **Reports** (what can be run, and the form of the one chosen), **Schedules**, **History**. On `/reports` they are three page tabs. On the customer page they are three sections of the Reports tab, in this order, because a tab holds no tabs (PS7). |
| PS20 | **Reports is a list, not a select.** Each report the user can run is a row: its name, what it shows (`function`), and "Run". "Run" shows the form of that report under the list, with the report named above it. A report whose form the portal does not know shows the sentence of today. |
| PS21 | **Schedules is a table**: Report, Frequency, Parameters, Status ("Active" or "Inactive", a status badge), and Edit and "Disable schedule" as today. A select "Report" filters it and does nothing else. A button **"New schedule"** opens the form: the report, from those that can be scheduled, then the fields of today. Edit opens the same form for the row. |
| PS22 | **History is a table** with the columns the contract names: Report, Status, Trigger, Created, Parameters, As of, and Download for a run that succeeded. A select "Report" filters it. It keeps its pager. |
| PS23 | **A run that was just queued is shown where it was queued.** Under the form, in place of "Report queued": the name of the report, the status of the run, read every 2 seconds as today, Download when it has succeeded, and a link to History. |
| PS24 | **On the customer page, History is the history of that Customer.** It reads the runs with the Customer as a filter. This needs the server change of "Calls". Until it lands this rule is not met, and the panel says "Runs for every customer you can see." above the list. |
| PS25 | **On `/reports`, the reports of the firm are in the tabs.** For a TenantAdmin of a firm with a report of scope `Tenant`: the list of PS20 has the reports of both scopes, each with "An adviser's book" or "The firm" in a column **For**. Schedules is one table with the same column. History has a filter **For**, with "An adviser's book" first, because the runs are read by scope and are paged. The block "Firm reports" goes. |
| PS26 | The Reports page is on the shared page components: `Page`, `PageHeading`, the page tabs. The rule "leaving a tab clears the choice" goes with the shared state it was written for. |

---

## Pages beside each other

Each set becomes page tabs under one title. The pages keep what they show.

| ID | Set | Tabs | What goes |
| --- | --- | --- | --- |
| PS27 | Fees | Trade fees, Advisory fees, **Advisory fee runs** (TenantAdmin) | The button "Advisory fee runs" in the heading of one tab |
| PS28 | Interest | **Rates**, **Runs** (TenantAdmin) | The button "Interest runs" in the heading |
| PS29 | Ledger check | **Check**, **Replay records** | The link "Ledger replay records" in the line under the note. The link to Period close stays: it is a page of another subject |
| PS30 | Bank reconciliation, and Custodian reconciliation | **Accounts**, **History** | Nothing. History opens for every account; the link on the page of one reconciliation still opens it for that account |

"New schedule", "New interest rate" and the like stay in the heading: they act on the tab that is open and are shown on that tab only.

---

## The page of a portfolio

| ID | Rule |
| --- | --- |
| PS31 | `/portfolios/:id` is read: the base currency and the status, the target lines as a table (Instrument, Weight), and "Assigned accounts" with its two actions as today. "Edit" in the heading opens `/portfolios/:id/edit`, the form of today, which returns to the page. "Disable" stays in the heading. The page has two sections and no tabs. |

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
| 3 | The customer page | PS16–PS18, and PS24 when its server part has landed |
| 4 | The account page | PS9–PS15 |
| 5 | The portfolio page and New transaction | PS31, PS32 |

Cut 1 is first because it proves the component on pages where nothing else moves. Cut 2 is before cut 3 because the Reports tab of a Customer is made of its components.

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

Portal tests, beside each page. For a page with tabs: the tabs a role sees, in order; the tab that is current at each route; the header on every tab; the blocks of each tab; the calls a tab does not send. For Reports: the list of reports with its "For" column, the table of schedules and "New schedule", the table of History, the run shown under the form. A test of the sources fails for a tab row drawn in feature code (PS2). No test asserts a colour or a width.

---

## Found while reading

Not in this slice. Each is named so that it is not lost.

- **The Transactions list filters by an id typed by hand.** The filters "Account" and "Customer" of `/transactions` are text fields that take a PublicId. A select of names, or a search, is the work of a cut of its own.
- **Dividend and Interest on an External account cannot be reached by a link** (PF7). PS32 and the actions of the account page close it.
- **The customer page reads the report catalog three times in three components**, which the cache makes one call. The three selects are the visible form of it.
- **The schedules of a Customer are filtered in the page.** `GET /reports/schedules?scope=Customer` sends the schedules of every Customer the caller can see, and the page keeps those of its Customer. It is right while the list is not paged. The Feature Spec of PS24 can give the schedules the same filter.
- **`GET /reports/executions` may be called with no scope**, and then sends the runs of every scope the caller can read. The portal never does this. PS25 could use it in place of the filter "For"; it does not, because a run of scope `Customer` carries the id of its Customer and not the name.

---

## Points to confirm

Each has a recommendation. The file is accepted with them or with the owner's change.

1. **Tabs, not a second column of nav and not sections that fold.** Recommended: page tabs. A section that folds keeps the reads and the scroll; a second nav column takes width from the tables, which the portal needs (roadmap U1).
2. **The six tabs of an account and their order.** Recommended as PS9. The alternative keeps Valuation as a link of the Holdings tab, for five tabs.
3. **The actions of an account on the tab of what they change**, and an External account with "Cash in or out" and "New transaction" in place of nine links. Recommended. The alternative keeps every action in the header, in two menus, "Cash" and "Securities".
4. **The four tabs of a Customer, with Accounts first.** Recommended. The alternative puts Tax details and Bank accounts on one tab, "Tax and bank".
5. **Reports as a list with "Run", in place of a select.** Recommended: the portal has five reports, and a select hides what each one is until it is chosen.
6. **The reports of the firm in the tabs, with a column and a filter "For".** Recommended. The alternative gives the firm reports a nav item of their own.
7. **The nav label "Interest rates" becomes "Interest"** when the page has the tabs Rates and Runs. Recommended; it changes a row of the nav groups table.
8. **The form of a schedule opens under the table, or in a dialog, or on a page of its own.** Recommended: under the table, as the forms of the portal are drawn in the page; a page of its own if the form grows.
9. **The server part of PS24 is written now**, as a small Feature Spec, so that cut 3 lands with a History that is right. Recommended. The alternative lands cut 3 with the sentence of PS24 and writes the Feature Spec later.
10. **One spec with five cuts**, as the page pass and the control widths were. Recommended. The alternative is a spec for each of the account page, the customer page and Reports, with this file as their review.

---

## Still open

- A way to say where a form page belongs (PF10): the account or the Customer as a link above the title of every page under it. The header of PS3 does it for a tab; a form page is not a tab.
- A count on a tab ("Bank accounts 1" for one that waits for its check).
- The net worth of a Customer on the customer page.
- The tab a user was on, kept when they open the next account.
- The Customer Portal, which has the same Reports panels in its own tree.

---

## Changes to other docs

The plan. Each doc is changed in place when this file is accepted, and the list is then a record.

| Doc | Change |
| --- | --- |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | The route rows of `/accounts/:id` and `/customers/:id`, and the new routes under them; D5, D6, D32, D40, D58, D59, D60 and the rows that add a block to the account page name the tab of the block; "Still open" |
| [adviser-portal-reports.md](adviser-portal-reports.md) | "Routes", "Customer page — Reports section" and "Reports page": the three views, the list, the two tables, the run under the form, the firm reports in the tabs; R6; D52 |
| [adviser-portal-fees.md](adviser-portal-fees.md), [adviser-portal-advisory-fees.md](adviser-portal-advisory-fees.md) | The tab row is the shared page tabs; Advisory fee runs is a tab (FA1, FA15); the Advisory fee section and page of an account are a tab (FA19–FA21) |
| [adviser-portal-portfolios.md](adviser-portal-portfolios.md) | The page of a portfolio is read, with the form at `/edit`; the Portfolio block of the account page is on Settings (P13, P14) |
| [adviser-portal-ledger-check.md](adviser-portal-ledger-check.md), [adviser-portal-valuation-of-a-day.md](adviser-portal-valuation-of-a-day.md) | The two tabs of the ledger check; "Value on a day" is the Valuation tab (VD1) |
| [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) | NG6 names the page tabs; the label of point 7 |
| [adviser-portal-visual-language.md](adviser-portal-visual-language.md) | "Type and measures": the page tabs as a shared component |
| [frontend-conventions.md](frontend-conventions.md) | Where a new block of a page goes: on the tab of its job, or on a new tab, by PS8 |
| [../features/reports.md](../features/reports.md) | By its own Feature Spec: the filter by Customer on the list of runs |
| [../glossary.md](../glossary.md) | "Page tabs" |
| [README.md](README.md), [../README.md](../README.md), [../roadmaps/adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) | Name this file and its status |
