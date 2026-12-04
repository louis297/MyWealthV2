---
title: Fix - Names in place of PublicIds on the Adviser Portal pages
status: accepted
language: en
created: 2026-12-04
updated: 2026-12-04
related:
  - ../adviser-portal/adviser-portal-dashboard.md
  - ../adviser-portal/adviser-portal-page-structure.md
  - ../adviser-portal/adviser-portal-portfolios.md
  - ../adviser-portal/adviser-portal-reports.md
  - ../adviser-portal/adviser-portal-place-order.md
  - ../adviser-portal/frontend-conventions.md
  - ../adviser-portal/frontend-implementation-notes.md
  - ../features/leg-accounts.md
  - ../features/posting.md
  - ../features/portfolios.md
  - ../features/reports.md
  - ../features/accounts-list-filters.md
  - ../features/customers.md
  - ../api-design.md
---

# Fix: Names in place of PublicIds on the Adviser Portal pages

Status: accepted (2026-12-04). Build contract. Not landed.

Some pages of the Adviser Portal write a PublicId where the reader needs a name. The Transactions list is the plainest case: its Account and Customer columns are two columns of GUIDs. This fix gives the portal one rule about ids on a page, adds a name beside the id on three reads of `webapi`, and changes the pages that break the rule.

No script, no new route, no new policy, no new BFF prefix. The three server changes add fields to an item; they remove and rename nothing.

## Problem

**How the pages were checked.** Every `.tsx` file under `src/AdviserPortal/src/features` (173 files, tests left out) was searched for an id written as the text of a page: an id as a child of an element, an id inside a text template, and a `name ?? id` fallback. The API types of each feature were read for an id that has no name beside it. The findings are read from the code, not from a running portal.

### An id where a name exists

| # | Page | What it shows | Why |
| --- | --- | --- | --- |
| P1 | `/transactions` | The Account column and the Customer column write the PublicId of each leg account and of its Customer, as the text of the link | A leg of the transaction item carries `accountId` and `customerId` and no name ([leg-accounts](../features/leg-accounts.md) §8.1). The row of `/transactions` in [adviser-portal-dashboard](../adviser-portal/adviser-portal-dashboard.md) says the columns "list every visible leg account and its Customer" and does not say how |
| P2 | `/transactions/:id` | The tables "Cash legs" and "Security legs" write the PublicId of the Account in the column Account. The Customer is not shown | The same item |
| P3 | `/transactions`, `/transactions/:id` | The instrument of a security leg is not shown. The Security column of the list reads `50 750.00 USD`; the table "Security legs" has Account, Quantity, Cost and Currency. The page of a `Buy` entered by hand does not say what was bought | A security leg carries `instrumentId` and no symbol. No id is on the screen here, but the cause is the same as P1 |
| P4 | `/transactions` | The filters "Account" and "Customer" are text fields that take a PublicId. No page links to `/transactions?accountId=` or `?customerId=`, so the one way to filter is to copy an id out of the address of another page. A chosen filter shows the GUID in the field | Listed in [adviser-portal-page-structure](../adviser-portal/adviser-portal-page-structure.md) "Found while reading" as the work of a cut of its own |

### An id where the record has no name

| # | Page | What it shows |
| --- | --- | --- |
| P5 | `/accounts/:id/activity` | The first column, "Transaction", writes the PublicId of the Transaction as the text of its link. The Transactions list links the type |
| P6 | Reverse, on `/transactions`, `/transactions/:id` and the Activity tab | After a reverse that worked, the PublicId of the new Reversal is written as plain text beside the button. It is not a link |

### An id as the fallback when the name is not read

| # | Page | When the id shows | Why |
| --- | --- | --- | --- |
| P7 | `/portfolios/:id`, the table of lines | A line whose instrument is disabled, or is not among the first 100 enabled instruments of the firm, shows the PublicId of the instrument | A portfolio line carries `instrumentId` and `targetWeight` only. The page reads the symbols from `GET /instruments?enabledOnly=true&page=1&pageSize=100`. For the same line the Holdings tab of the account page writes "—" for the symbol and for the name |
| P8 | `/reports/history`, `/reports/schedules`, and the Reports tab of a Customer | The Report column, and the heading of the schedule form in edit, show the PublicId of a report the firm no longer has | A run and a schedule carry `reportId`. The page reads the name from `GET /reports?scope=`, which lists the reports that are active and granted to the firm. The runs and the schedules of a report stay when it is revoked or made inactive ([reports](../features/reports.md)) |
| P9 | `/adjustments/:id`, `/withdrawals/:id`, `/transfers/:id` | The Account link shows the PublicId of the Account until `GET /accounts/{id}` answers, and for good when that call fails | The item carries `accountId`; the page reads the name by a second call and writes `name ?? id` |
| P10 | `/statement-lines/:id` | The same for the Account and the Customer of a match, and where a sentence of the page names the Account | The same |

### Not a defect

- **The record's own id on its own page.** `/customers/:id` writes "Created 2026-11-02 · Id …", `/advisers/:id` and `/profile` have an item "Id", and `/transactions/:id` has the id as its first line. It is the default 13.14 of [frontend-implementation-notes](../adviser-portal/frontend-implementation-notes.md), "PublicId on detail only". Decision 1 keeps it and gives the line of the transaction page its label.
- **An outside party's reference.** The broker's settlement id on the trade settlements pages and the custodian's id on a transfer are not PublicIds. They are the references the firm quotes to that party.
- **A link whose text is a word.** "View the account" on the advisory fee runs, "Account" on an issue of a migration batch, "Transfer", "Order", "Corporate action" on the custody movements. No id is shown. A name would say more for the first two; see "Found while reading".

## Decision

1. **No PublicId as the text of a page.** The Adviser Portal does not write a PublicId where a person reads it: not as the text of a link, of a cell, of a field or of a sentence. An id stays in an address, in a key and in the body of a request. One exception: the detail page of a record may show the record's own id, labelled "Id", for a person who has to quote it. No list shows an id.
2. **What stands in for a name that is not known.** While the read of a name is in flight the page writes nothing in its place. When the read failed, or the name is not on the item, it writes the kind of the record in words, "Account", "Customer", "Instrument", "Report", as a link where the name would have been one. `name ?? id` is not written in feature code.
3. **A read that lists rows of several owners sends the name beside the id.** The page does not make one call per row to learn a name. This is the form of `customerName` on the account item ([accounts-list-filters](../features/accounts-list-filters.md) R2): the id stays, the name is beside it, and it is the name as it is stored at the read. Three reads change (S1–S3 below).
4. **The Transactions list and the transaction page show names.** P1–P3, by the fields of S1.
5. **The filters of the Transactions list are chosen by name.** P4.
6. **A Transaction is linked by its type.** P5, P6. A Transaction has no name. The text of a link to one is its type label, or a word for what it is to the page ("Reversal", "Deposit").
7. **The three fallbacks stop writing an id.** P7 and P8 by the fields of S2 and S3; P9 and P10 by Decision 2.

### Server: a name beside the id

Each field is on a read only. A write answers `{ id }` as today, and the page reads the item after it. No new join is needed for S1 and S3: the leg reader joins the Account, the Customer and the Instrument of each leg to send their PublicIds, and the list of runs joins the report.

| # | Read | Fields added | Rules |
| --- | --- | --- | --- |
| S1 | The transaction item, on `GET /transactions` and `GET /transactions/{id}` | On each cash leg and each security leg: `accountName` and `customerName`. On each security leg: `symbol` and `instrumentName` | The names as they are stored at the read: an Account renamed after the posting shows its new name. None is `null` or empty: a leg has one Account, an Account one Customer, a security leg one Instrument, and each has a required name. Visibility does not change: a leg on an Account the caller cannot see is still left out ([leg-accounts](../features/leg-accounts.md) R7), so no name of such an Account is sent. A Customer receives the same fields for their own legs |
| S2 | The portfolio line, on `GET /portfolios` and `GET /portfolios/{id}` | `symbol` and `name` of the line's Instrument | As stored at the read, for a disabled Instrument too. The bodies of create and edit do not change: a line is still sent as `instrumentId` and `targetWeight` |
| S3 | The report run and the report schedule, on `GET /reports/executions`, `GET /reports/executions/{id}` and `GET /reports/schedules` | `reportName` | The `Name` of the report as stored at the read, whether or not the report is still active or granted to the firm. `reportId` stays |

`symbol` and `instrumentName` on a leg follow the holding item, which has `symbol` and `name`; the name of the instrument has a prefix here because the leg has three names.

### Pages

| Page | Change |
| --- | --- |
| `/transactions`, columns | **Account**: one link per distinct visible leg account, in leg order as today, with `accountName` as its text. **Customer**: one link per distinct Customer, with `customerName`. **Security**: each leg reads `<symbol> <quantity> <cost>`, for example `BBB 50 750.00 USD`; the quantity and the cost are written as today (page pass PP6), the cost as an amount then its currency |
| `/transactions/:id`, the two tables | "Cash legs": the Account column links `accountName`; a new column **Customer** after it links `customerName` to `/customers/:id`. "Security legs": the same two columns, then a new column **Instrument** with the symbol and, under it in the muted small text, the instrument's name. The other columns stay |
| `/transactions/:id`, the id | Stays, by the exception of Decision 1. It moves to the end of the card as an item "Id" |
| `/transactions`, the filters | See "The filters of the Transactions list" |
| `/accounts/:id/activity` | The column "Transaction" goes. The Type cell becomes the link to `/transactions/:id`, with the text it has today |
| Reverse | After a reverse that worked the button's place reads "Reversed." with a link "View the reversal" to `/transactions/<id of the Reversal>`. The id is not written |
| `/portfolios/:id` | The Instrument cell of a line is `symbol` of the line. The page no longer reads `GET /instruments` for its table of lines |
| `/accounts/:id/holdings` | A line of the target portfolio that the account does not hold reads its `symbol` and `name` from the line, not from the catalog of instruments, so a disabled instrument is named and not "—" |
| `/reports/history`, `/reports/schedules`, the Reports tab of a Customer | The Report cell, and the heading of the schedule form in edit, are `reportName` of the row. The catalog read stays for the filter "Report" and for the forms |
| `/adjustments/:id`, `/withdrawals/:id`, `/transfers/:id`, `/statement-lines/:id` | The Account link and the Customer item follow Decision 2: nothing while the read is in flight, "Account" or "Customer" when it failed. A sentence of the statement line page that names the Account writes "the account" when it has no name |

### The filters of the Transactions list

The two filters keep their labels, their widths (`long`) and their place in the address: `accountId` and `customerId` are still PublicIds there, so a kept link works as before.

- **Customer.** A field with a `listbox` under it, drawn as the Instrument field of Place order ([adviser-portal-place-order](../adviser-portal/adviser-portal-place-order.md) PO3). That field filters a list the page already holds; this one reads the server. 300 ms after the last key, with text that is not empty, the page calls `GET /users/customers?search=<text>&pageSize=10` and lists the Customers by name, the disabled ones too: a disabled Customer has Transactions. The delay and the read are those of the Customer search of the internal transfer form, which lists the enabled ones only. A press on a row sets `customerId` in the address and writes the name in the field. A TenantAdmin finds every Customer of the firm, an Adviser those of their book, by the scope of the read.
- **Account.** The same form, with `GET /accounts?search=<text>&pageSize=10` ([accounts-list-filters](../features/accounts-list-filters.md) R5), of every status, and with `customerId=` when a Customer is chosen. A row shows the account's name, the Customer's name and the currency. A press sets `accountId`.
- **Clearing.** Emptying a field removes its parameter. The page goes back to page 1, as today.
- **A page opened with an id in its address.** The field shows the name, read by `GET /accounts/{id}` or `GET /users/customers/{id}`. While that read is in flight the field is empty. A 404 shows "Not found" in place of the table, as today.
- **No id in a field.** A GUID typed or pasted into a field is text to search by, as any other. The Account search finds an account by its id (R5), and the Customer search a Customer by theirs (`GetCustomers`).

### Where each rule lives

| Rule | Where |
| --- | --- |
| S1 | `TransactionLegReader`: the two leg queries select the names; `TransactionCashDto` and `TransactionSecurityDto` carry them |
| S2 | `PortfolioLineDto`, and the read that builds it |
| S3 | `GetReportExecutions`, `GetReportExecution` and `GetReportSchedules` |
| Decisions 1 and 2 | [frontend-conventions](../adviser-portal/frontend-conventions.md), beside "Resource ids in the UI are PublicId values only" |
| The pages | The feature folders `transactions`, `accounts`, `portfolios`, `reports`, `adjustmentRequests`, `withdrawals`, `inKindTransfers` and `statementLines` |

## Out of scope

- **The lists that read a name per row.** Orders, withdrawals, in-kind transfers, adjustment requests, rebalances and the bank account checks show the Customer and the Account by name today. Each row reads them with `GET /users/customers/{id}` and `GET /accounts/{id}`, so a page of 20 rows may send 40 calls, and a cell is empty until its call answers. They break Decision 3 and show no id. Moving them is a name on six more items of accepted specs; it is not done here.
- A snapshot of a name at the posting. The ledger stores ids; a name is read when the page is read.
- The Customer Portal pages. The item of S1 reaches them with the new fields. The same search found no id written as text in the Customer Portal, and no page of it changes.
- The Back Office. See "Found while reading".
- The parameters of a run or a schedule in words. A run of the Adviser Balances Report does not say which Adviser, and one of the Bank Reconciliation Report does not say which client money account. No id is shown; the cell is empty.
- A search by the Customer's email or id in the Account filter.
- A test that reads the source of the feature code for an id written as text, in the way "No colour in feature code" is checked. An id reaches the page through too many forms for a pattern to find them.

## Behaviours

The tree compiles after every commit. Each behaviour is a red commit and a green commit. B1–B3 are on the server and do not depend on each other. B4–B7 are in the portal; B4 needs B1, and B7 needs B2 and B3.

### B1. A leg carries the names (S1)

Functional, in the Transactions partition, with the two-tenant fixture where it applies:

- A `Buy` read by `GET /transactions/{id}` and found in `GET /transactions`: the cash leg has `accountName` and `customerName`; the security leg has them and `symbol` and `instrumentName`. For a TenantAdmin, the Adviser of the Customer, and the Customer.
- An Account renamed after the posting: the item shows the new name. The same for a renamed Customer and a renamed Instrument.
- An internal transfer between the Accounts of two Advisers' Customers, read by one Adviser: the item has one leg, with the names of that Adviser's side, and the name of the other Account is nowhere in the response.
- A Transaction of another Tenant → 404, as today.

### B2. A portfolio line carries the symbol and the name (S2)

Functional, in the Portfolios partition:

- `GET /portfolios/{id}` and each item of `GET /portfolios`: every line has `symbol` and `name`.
- An Instrument disabled after the portfolio was saved: the line still has both.

### B3. A run and a schedule carry the report's name (S3)

Functional, in the Reports partition:

- A run and a schedule of a granted report: `reportName` is the name of the report, on the list and on the get.
- The report's grant revoked, and in a second case the report made inactive: the runs that stay on `GET /reports/executions` have `reportName`. The catalog `GET /reports` no longer lists the report.

### B4. The Transactions list and the transaction page show names (P1–P3)

Portal tests, `TransactionsListPage.test.tsx` and `TransactionDetailPage.test.tsx`:

- A row with two leg accounts of two Customers: two links in each column, by name, to `/accounts/:id` and `/customers/:id`. No cell of the table holds a GUID.
- A `Buy`: the Security cell reads `BBB 50 750.00 USD`.
- The transaction page of the same `Buy`: the Account, Customer and Instrument cells of both tables; the item "Id" is the last of the card.

### B5. The filters of the Transactions list (P4)

Portal tests:

- Text typed in "Customer": one call 300 ms after the last key, none for an empty field; a press on a row sets `customerId` in the address and the name in the field; the list is read with `customerId`.
- The same for "Account", with `customerId=` on the search when a Customer is chosen, and the three parts of a row.
- A page opened at `/transactions?accountId=<id>`: the field shows the account's name and the list is read with `accountId`.
- An emptied field removes the parameter and sets page 1.

### B6. A Transaction is linked by its type (P5, P6)

Portal tests:

- The Activity tab has no column "Transaction"; the Type cell links to `/transactions/:id`.
- After a reverse that answered 201: "Reversed." and a link "View the reversal" to the new Transaction; the id is not on the page.

### B7. The fallbacks (P7–P10)

Portal tests:

- `/portfolios/:id` with a line whose instrument is not in the catalog read: the cell is the line's `symbol`. The page sends no `GET /instruments`.
- The Holdings tab with such a line in the target portfolio: the symbol and the name of the line.
- `/reports/history` with a run of a report that the catalog does not list: the cell is `reportName`.
- `/adjustments/:id` whose `GET /accounts/{id}` answers 404: the link reads "Account". The same case on the three other pages of P9 and P10.

## Points to confirm

Each is written into the Decision as recommended. The alternative is kept so that it is not proposed again.

1. **The server sends the names** (Decision 3). Recommended: the query already joins the rows; the page shows the name with the row; one call, not one per row. It is how the account item got `customerName` on 2026-12-03. Alternative: the portal reads each name, as the six lists of "Out of scope" do. No server change, at the cost of up to 40 calls for a page of the Transactions list, an empty cell until each answers, and a third call per security leg for the symbol.
2. **The name as stored at the read** (S1). Recommended: it is the rule of `customerName` (R2), and the link goes to a page headed by that same name. Alternative: the name at the posting, which needs columns on the legs and a script.
3. **A record's own id stays on its own page** (Decision 1). Recommended: a person who reports a problem has something to quote, and it is one labelled line. Alternative: no id on any page; a person copies it from the address.
4. **The filters are in this fix** (Decision 5). Recommended: the columns and the filters are the same defect on the same page, and both reads the filters need exist. Alternative: a cut of its own, as the page structure doc filed it; then a filter chosen from a kept link would still show a GUID in its field after this fix.
5. **The six lists that read a name per row are left out.** Recommended: they show names, and this fix is about ids on the page. Alternative: add the names to those six items here, which makes the fix a change to their specs too.

## Found while reading

Not in this fix. Each is named so that it is not lost.

- **Six copies of `AccountName`.** `OrdersTable`, `WithdrawalsTable`, `TransfersTable`, `AdjustmentRequestsTable`, `RebalancesListPage` and `RebalanceDetailPage` each define a component of that name; five write nothing when the name is not read and one writes "Account". `CustomerName` is one component, exported from the bank account checks page.
- **A link whose text is a word where a name is known or could be.** "View the account" on `/fees/advisory-runs` and on the page of a run; "Account" on an issue of a migration batch.
- **A total of a migration batch for an instrument that no entry holds is labelled "Instrument".** The totals carry `instrumentId` and no symbol; the page reads the symbols from the entries of the batch.
- **The portfolio edit form offers the first 100 enabled instruments.** What its select shows for a line on an instrument outside that list was not checked in a browser. S2 gives the form the symbol of such a line.
- **The Back Office instrument page writes the PublicId of the Tenant** as the text of its link to the tenant (`InstrumentDetail.razor`). The tenant admin page reads the tenant's name for the same link.

## Doc changes when this is accepted

Each doc is changed in place, with a row in its History.

- [leg-accounts](../features/leg-accounts.md) §8.1: the four fields in the item JSON, and one sentence on the name at the read. §9: the pages read the names from the legs.
- [posting](../features/posting.md) §8: the fields of a leg.
- [portfolios](../features/portfolios.md) §8.1: `symbol` and `name` on a line of the response; the bodies as they are.
- [reports](../features/reports.md) §8.1: `reportName` on the run and on the schedule.
- [api-design.md](../api-design.md) §2, row "Resource id": a read that lists rows of several owners sends the name beside the id.
- [adviser-portal-dashboard](../adviser-portal/adviser-portal-dashboard.md): the rows of `/transactions` and `/transactions/:id`, and D7, name the columns and the filters by name.
- [adviser-portal-page-structure](../adviser-portal/adviser-portal-page-structure.md): PS13, the Activity table links the type and has no column "Transaction"; the first item of "Found while reading" is closed by this fix.
- [adviser-portal-portfolios](../adviser-portal/adviser-portal-portfolios.md) and [adviser-portal-reports](../adviser-portal/adviser-portal-reports.md): the Instrument cell and the Report cell read the name from the row.
- [frontend-conventions](../adviser-portal/frontend-conventions.md): Decisions 1 and 2, beside the line on resource ids. [frontend-implementation-notes](../adviser-portal/frontend-implementation-notes.md) 13.14 points to it.
