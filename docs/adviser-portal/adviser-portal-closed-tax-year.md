---
title: Adviser Portal — Closed tax year
status: review
phase: 2
language: en
created: 2026-12-01
updated: 2026-12-01
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal.md
  - adviser-portal-reports.md
  - adviser-portal-period-close.md
  - adviser-portal-closed-day-valuations.md
  - ../customer-portal/customer-portal.md
  - ../roadmaps/ledger-replay-roadmap.md
  - ../roadmaps/fif-roadmap.md
  - ../features/closed-tax-year.md
  - ../features/period-close.md
  - ../features/tax-year-events.md
  - ../features/fif-report.md
  - ../features/income-summary.md
  - ../features/tenants.md
  - ../features/bff-adviser-portal.md
  - ../features/bff-customer-portal.md
  - ../glossary.md
---

# Adviser Portal — Closed tax year

Portal cut for a closed tax year in the report forms. It is the second half of step 8 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.3: the rows **PA11** (a closed tax year in the tax year form of the Adviser Portal) and **PC4** (the same in the Customer Portal) of its §10.2. It consumes [features/closed-tax-year.md](../features/closed-tax-year.md) (accepted and landed 2026-11-30). Backend contracts live in that Feature Spec. This file owns the field bindings and the acceptance in the Adviser Portal, and it carries the row that PC4 adds to [customer-portal.md](../customer-portal/customer-portal.md) (point 1).

Since closed-tax-year the FIF report and the income summary print whether their tax year is closed, and their statement about a later run has a second form for a closed tax year. A person learns it from the PDF, after the report is made. The tax year form lists every tax year in the same words, closed or not.

This cut needs **no server change**: no route, field, permission, problem code or BFF prefix. So it is a portal spec and not a Feature Spec (roadmap §10.3).

**Status is `review`.** It is not a build contract. The twelve points of "Points to confirm" are recommendations. The changes listed in "Changes to other docs" are a plan; they are made when this file is accepted.

Backend prerequisites (landed):

- `closedThrough` on the Tenant item of `GET /tenants/by-code/{code}`, for a TenantAdmin and an Adviser of the Tenant (period-close R29). The shell already loads that item.
- A tax year `Y` is closed when the close date is 31 March `Y` or later; with no close date none is; when `Y` is closed, every earlier tax year is closed too (closed-tax-year R3).
- `closed` and `closedThrough` on the item of `GET /users/customers/{customerId}/tax-years/{taxYear}` (closed-tax-year R4), policy `accounts.read` with the Customer's scope: a Customer reads their own (tax-year-events R1). `closedThrough` is given whether or not that tax year is closed. Tax year `Y` can be read from 2 April `Y` (UTC) on (tax-year-events R4), the day the form first offers it.
- The two PDFs print the header line and the statement of a closed tax year (closed-tax-year R9, R10). A report of a tax year that is not closed is still made (closed-tax-year R11).
- The BFF prefix `/tenants` on the Adviser Portal BFF and `/users` on the Customer Portal BFF ([bff-adviser-portal.md](../features/bff-adviser-portal.md) §8.3, [bff-customer-portal.md](../features/bff-customer-portal.md) R20).

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- A mark at each closed tax year in the tax year form of the Customer page (`/customers/:id`, Reports section), and one line under the select about the tax year that is selected. TenantAdmin and Adviser. The form serves the FIF Report and the Tax Year Income Summary ([adviser-portal-reports.md](adviser-portal-reports.md) D114, D115).
- A link from that line to the Period close page, for a TenantAdmin.
- The row that gives a Customer the same mark and a line in the Customer's words, in the tax year form of the Reports page (PC4).

**Out**

- Any server change.
- Stopping a report of a tax year that is not closed, or a step that asks "are you sure". A report is made either way (closed-tax-year R11).
- A closed mark in the History panel. An execution does not say whether its tax year was closed; the PDF does (closed-tax-year R11).
- A page that shows the tax year read: its events, the threshold test or the income items (tax-year-events §9).
- What can still change a closed tax year, in full. The PDF names it (closed-tax-year R9, R10); the form says "while it stays closed".
- A list of the tax years a close date closes on the Period close page ([adviser-portal-period-close](adviser-portal-period-close.md), "Still open").
- The Customer Transactions report, the Reports tab (`/reports`) and the schedules. None of them has a tax year.
- The stored days of an External account (roadmap PA10, PC3): [adviser-portal-closed-day-valuations](adviser-portal-closed-day-valuations.md).
- Back Office pages.

---

## Routes

None is added. The cut changes the Reports section of `/customers/:id`.

---

## Session

Unchanged. BFF cookie. Missing / dead session → authorize flow. Wrong role → `/forbidden`.

---

## A closed tax year in the portal

The portal works out the mark itself, with the rule of closed-tax-year R3: tax year `Y` is closed when there is a close date and it is `Y-03-31` or later. Both values are `yyyy-MM-dd` dates with no zone, so the comparison is one of two strings.

| Close date | Tax year 2025 | Tax year 2026 | Tax year 2027 |
| --- | --- | --- | --- |
| none | not closed | not closed | not closed |
| `2026-03-30` | closed | not closed | not closed |
| `2026-03-31` | closed | closed | not closed |
| `2026-12-31` | closed | closed | not closed |

Where the close date comes from:

| Portal | Source | When it is read |
| --- | --- | --- |
| Adviser Portal | `closedThrough` of the Tenant item | Again each time the tax year form is shown, as the pages of period close do (CL15) |
| Customer Portal | `closedThrough` of the tax year read of the Customer themselves, for the latest tax year the form offers | Once, when a report with the tax year form is first selected after the Reports page opened |

The server decides what the report prints: each PDF takes the close date from its own read of the ledger (closed-tax-year R8). The mark in the form is of the moment the form read the date.

The close date is shown as it is, with "UTC" (`2026-03-31 UTC`), as on the Period close page.

---

## Field bindings

### The tax year form of the Customer page

The form of D114 and D115: one field, "Tax year", a select of every tax year that can be reported today, the latest first and selected. The list, the selected year, the body of Generate and the schedule rule do not change.

| Item | Binding |
| --- | --- |
| An option of a closed tax year | The label of today, then ", closed": "2026 (1 April 2025 to 31 March 2026), closed" |
| An option of a tax year that is not closed | The label of today |
| Line under the select | About the selected tax year, by the table below. It follows the selection |
| For a TenantAdmin, after the line | A link "Period close" to `/period-close`. An Adviser sees no link |
| While the Tenant item has not answered, or when the read fails | No mark and no line. The form works as today |
| Generate | Sends `{ reportId, parameters: { customerId, taxYear } }` as today, for a closed tax year and for one that is not. No confirm step |

The line under the select:

| The selected tax year | Line |
| --- | --- |
| Closed | "Tax year 2026 is closed: the ledger is closed through 2026-03-31 UTC. While it stays closed, no transaction of this tax year can be entered, changed in date or reversed. The report says so." |
| Not closed, and the firm has a close date | "Tax year 2026 is not closed: the ledger is closed through 2026-02-28 UTC, and this tax year ends on 31 March 2026. A report made later can differ, when a transaction is entered, changed in date or reversed. The report says so." |
| Not closed, and the firm has no close date | "Tax year 2026 is not closed: no period is closed. A report made later can differ, when a transaction is entered, changed in date or reversed. The report says so." |

The line is the same for the FIF Report and for the Tax Year Income Summary.

---

## Acceptance (TY)

| ID | Behaviour |
| --- | --- |
| TY1 | On `/customers/:id`, when `customer-fif` or `customer-income-summary` is selected, the Tenant item is read again and the tax year form shows the mark and the line from its `closedThrough`. To a TenantAdmin and an Adviser. The Customer Transactions form shows neither. |
| TY2 | With the close date `2026-03-31` and a clock of 10 April 2026, the options of tax year 2026 and of every earlier tax year end with ", closed". With `2026-03-30`, tax year 2026 has no mark and tax year 2025 has it. With no close date no option has a mark. |
| TY3 | Under the select the form shows the line of the selected tax year: closed, with the close date and "UTC"; not closed with a close date, which names the close date and 31 March of the tax year; not closed with no close date. Choosing another tax year changes the line. |
| TY4 | A TenantAdmin sees the link "Period close" to `/period-close` after the line, in each of its three forms. An Adviser sees no link. |
| TY5 | Generate sends `{ reportId, parameters: { customerId: <page customer>, taxYear: <Y> } }`, `taxYear` a number, for a closed tax year and for one that is not, with no step in between. The schedule rule, the History panel and its "Tax year <taxYear>" summary are as before. |
| TY6 | While the Tenant item has not answered, and when its read fails, the form shows no mark and no line, and Generate works. Every call goes through the BFF `/api` prefix, and the form calls no tax year read. |

---

## Customer Portal row (PC4)

A plan while this file is in `review`. When it is accepted, the row below becomes a section "Closed tax year" of [customer-portal.md](../customer-portal/customer-portal.md), the rows named under it are changed in place, and this section keeps only the pointer.

One call is added, under the existing `/users` prefix: `GET /users/customers/{customerId}/tax-years/{taxYear}`, with `customerId` the Customer themselves and `taxYear` the latest tax year the form offers. The portal reads `closedThrough` of the answer and nothing else. No BFF prefix is added.

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C60 | A Customer, the FIF Report or the Tax Year Income Summary granted | Reports page, one of the two selected (C50, C52) | The page reads the tax year read of the latest tax year of the select, once after the page opened, and takes its `closedThrough`. Each option of a tax year that is closed by it (TY2) ends with ", closed". Under the select, about the selected tax year: "Closed: your adviser's firm has closed its records for this tax year. While they stay closed, no transaction of this tax year can be added, changed or removed." or "Not closed yet: your adviser's firm can still add or correct transactions of this tax year, so a report made later can differ." The line follows the selection. While the read has not answered, and when it fails, there is no mark and no line, and the form works. Generate sends the body of C50 either way. The close date is not shown, and there is no link. |

Changed in place:

| Row | Change |
| --- | --- |
| C50, C52 | The select marks a closed tax year and has a line under it: C60. |
| "Reports page (field bindings)", `taxYear` | A select of the tax years that can be reported today (C50), a closed one marked (C60). |
| "API calls used by the portal" | `GET /users/customers/{id}/tax-years/{taxYear}`: Reports page, the tax year form. Self only; the close date for C60. |
| "Still open" | The bullet about a mark beside a closed tax year goes. |

---

## Tests

Portal tests assert that the form reads the Tenant item again; the options of TY2 for the three close dates with a fixed clock; the three lines of TY3 and that the line follows the selection; the link of TY4 by role; the body of TY5 for a closed tax year and for one that is not; the form of TY6 while the read is pending and after it failed; and that the Customer Transactions form is unchanged. The Customer Portal tests assert C60: the one call with the Customer's id and the latest tax year, the marks, the two lines, no second call when the selection or the report changes, and the form after a failed read. The time zone of the tests is `Pacific/Auckland`.

Do not re-prove here what the server decides: when a tax year is closed, what the PDF prints, which tax years can be read, or tenant isolation.

---

## Messages

| Situation | Message |
| --- | --- |
| The mark of an option | , closed |
| Adviser Portal, a closed tax year | Tax year 2026 is closed: the ledger is closed through 2026-03-31 UTC. While it stays closed, no transaction of this tax year can be entered, changed in date or reversed. The report says so. |
| Adviser Portal, not closed, with a close date | Tax year 2026 is not closed: the ledger is closed through 2026-02-28 UTC, and this tax year ends on 31 March 2026. A report made later can differ, when a transaction is entered, changed in date or reversed. The report says so. |
| Adviser Portal, not closed, no close date | Tax year 2026 is not closed: no period is closed. A report made later can differ, when a transaction is entered, changed in date or reversed. The report says so. |
| Customer Portal, a closed tax year | Closed: your adviser's firm has closed its records for this tax year. While they stay closed, no transaction of this tax year can be added, changed or removed. |
| Customer Portal, not closed | Not closed yet: your adviser's firm can still add or correct transactions of this tax year, so a report made later can differ. |

---

## Points to confirm

Each point states the recommendation, written into the sections above, and the alternative that is not taken.

1. **A portal spec of its own, in the Adviser Portal folder, which carries the Customer Portal row.** Recommended: this half of step 8 consumes closed-tax-year alone and can be accepted and built apart from the stored days of an External account ([adviser-portal-closed-day-valuations](adviser-portal-closed-day-valuations.md), point 1). A row added to an accepted page contract now would be a build contract at once. Alternatives: one spec for the four rows of step 8; or a row straight into [adviser-portal-reports.md](adviser-portal-reports.md) and [customer-portal.md](../customer-portal/customer-portal.md).
2. **A mark in each option and one line under the select.** Recommended: the mark is what roadmap PA11 names, and it shows at a glance how far the firm has closed. The line says what "closed" means for the report about to be made, and what "not closed" risks. Alternatives: the line alone; or a list of the closed tax years beside the form.
3. **The Adviser Portal works the mark out from the Tenant item.** Recommended: closed-tax-year §9 says a TenantAdmin and an Adviser can, the rule is one comparison of two dates, and the shell already holds the item. Alternative: the tax year read of the page's Customer for the selected tax year, which answers `closed` from the server and works out a whole tax year to do it, on each selection.
4. **The Tenant item is read again when the form is shown.** Recommended: the shell loads the item once at sign-in, and a close made by the TenantAdmin since then would not be seen. It is the rule of the pages of period close (CL15). Alternative: the copy the shell holds.
5. **The words are "closed" and "while it stays closed", never "final".** Recommended: closed-tax-year says closed, not final: a classification and a reopening still change the figures, and the PDF names both. The form points to the report for the rest. Alternative: the form repeats the statement of the PDF in full.
6. **A tax year that is not closed gets a line too.** Recommended: it is the case a person should notice before sending a report to a Customer, and the words are those of statement 7 of the report as it is today. Alternative: a line for a closed tax year only.
7. **Generate is not stopped and asks nothing.** Recommended: closed-tax-year R11 keeps a report of a tax year that is not closed, and most firms never close. Alternative: a confirm step for a tax year that is not closed.
8. **A link to the Period close page for a TenantAdmin.** Recommended: the TenantAdmin is the one who can close the tax year before making the report, and the transaction page has the same link for the same role (CL13). Alternative: no link.
9. **The Customer Portal reads the tax year read once, for the latest tax year, and works the marks out from `closedThrough`.** Recommended: a Customer has no read of the Tenant item, and the tax year read gives the close date whether or not its tax year is closed (closed-tax-year R4). One read marks every option by the rule the Adviser Portal uses, and the latest tax year is always one the read accepts. This refines roadmap PC4, which names `closed` of the read. Alternatives: read the selected tax year on each selection and show `closed` as sent, which gives a line and no marks and works out a tax year each time; or one read per option, eighteen today.
10. **The Customer's words do not show the close date.** Recommended: the Customer needs to know whether the report can still change, and the PDF prints the date. Alternative: "closed through 2026-03-31", as the Adviser's line.
11. **History does not say whether a tax year was closed.** Recommended: nothing stores it (closed-tax-year R7, R11), so a mark there would be the close date of now beside a report of then. Alternative: a mark from the close date of now.
12. **The acceptance ids are `TY`, the Customer Portal row is C60, and no glossary term is added.** Recommended: "Closed tax year", "Tax year", "Close date" and "Period close" are glossary terms already. Alternative: none.

### Found while writing

- **The ids D114 and D115 name rows of two files.** In [adviser-portal-reports.md](adviser-portal-reports.md) they are the two tax year forms, which roadmap PA11 means. In [adviser-portal-dashboard.md](adviser-portal-dashboard.md) they are the restated leg and the sentence about later sales on `/transactions/:id`. This file names them with their file. Ids do not move, so neither file changes for it.
- **No page calls the tax year read today** (tax-year-events §9). C60 is its first caller in a portal, and it reads one field of the answer.
- **The tax year read works out a whole tax year to answer a date.** It reads the Customer's ledger and values the opening and the closing of each holding. So C60 reads it once and after the report is selected, not when the page opens, and the form does not wait for it.
- **A close through 30 March closes no tax year.** The last 11 hours of the tax year are open (closed-tax-year example 1). The line of that case names the close date and 31 March, and the help text of the Period close page already says "close through its 31 March".
- **A tax year can be closed on the first day it can be reported.** Tax year `Y` is offered from 2 April `Y`, the day 31 March `Y` becomes the last final day, which is the latest close date (period-close R7).
- **The mark and the PDF can disagree.** A close or a reopening between the read of the form and the read of the report changes the PDF and not the form. The PDF is the record; the Adviser Portal reads the date again when the form is shown, and the Customer Portal when the page is opened again.
- **A Customer learns of the close only here and on the report** (closed-tax-year R14). The Customer Portal has nothing else about period close (roadmap §10.2).
- **An `Overseas` Customer sees the mark too.** The tax year read does not read the tax profile (tax-year-events R2), and the Tax Year Income Summary is made for every Customer (C52).

---

## Still open

- A closed mark on the page of a tax year, if one is ever built (tax-year-events §9).
- A list of the tax years a close date closes, on the Period close page.
- Whether a stored report was made for a closed tax year, in History. Nothing stores it.
- A close date a Customer can read without the tax year read (point 9).

---

## Changes to other docs

A plan while this file is in `review`. The changes are made when it is accepted. Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [adviser-portal-reports.md](adviser-portal-reports.md) | D114 and D115: the mark and the line (TY1–TY6). A section "Closed tax year" that points here. "Still open": the bullet of PA11 goes. History row |
| [customer-portal.md](../customer-portal/customer-portal.md) | A section "Closed tax year" with C60. C50, C52, "Reports page (field bindings)" and "API calls used by the portal" in place. "Still open": the bullet of PC4 goes. History row |
| [adviser-portal-period-close.md](adviser-portal-period-close.md) | "Still open": the tax year form marks a closed tax year; a list on the Period close page stays open |
| [README.md](README.md) | The row of this file: accepted |
| [customer-portal/README.md](../customer-portal/README.md) | The sentence about C60 in `review` goes: the row is in customer-portal.md |
| [features/closed-tax-year.md](../features/closed-tax-year.md) | §2 Out, §9 and "Still open": the mark in the two report forms is this file |
| [features/fif-report.md](../features/fif-report.md), [features/income-summary.md](../features/income-summary.md) | The rules of the two portal forms and §9: a closed tax year is marked, by this file |
| [features/tax-year-events.md](../features/tax-year-events.md) | §9: the Customer Portal calls the read for the close date (C60); no page shows a tax year |
| [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) | §10.2 PA11 and PC4, and §10.3 step 8: accepted. PC4: the mark reads `closedThrough` of one read |
| [docs/README.md](../README.md) | The roadmap row: the second half of step 8 of §10.3 accepted |
