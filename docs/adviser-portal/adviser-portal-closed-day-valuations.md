---
title: Adviser Portal — Stored days of an External account
status: accepted
phase: 2
language: en
created: 2026-12-01
updated: 2026-12-06
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal.md
  - adviser-portal-dashboard.md
  - adviser-portal-valuation-of-a-day.md
  - adviser-portal-period-close.md
  - adviser-portal-ledger-check.md
  - adviser-portal-closed-tax-year.md
  - ../customer-portal/customer-portal.md
  - ../roadmaps/ledger-replay-roadmap.md
  - ../features/closed-day-valuations.md
  - ../features/valuation-run.md
  - ../features/valuation-history.md
  - ../features/account-valuation.md
  - ../features/cost-on-a-past-day.md
  - ../features/period-close.md
  - ../features/closed-day-market-data.md
  - ../features/accounts.md
  - ../features/bff-adviser-portal.md
  - ../features/bff-customer-portal.md
  - ../fixes/utc-instants.md
  - ../glossary.md
---

# Adviser Portal — Stored days of an External account

Portal cut for the stored days of an External account. It is the first half of step 8 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.3: the rows **PA10** (the stored days of an External account, and the floor on the Period close page, in the Adviser Portal) and **PC3** (the stored days of an account held elsewhere, in the Customer Portal) of its §10.2. It consumes [features/closed-day-valuations.md](../features/closed-day-valuations.md) (accepted and landed 2026-11-30). Backend contracts live in that Feature Spec. This file owns the page scope, the field bindings and the acceptance in the Adviser Portal, and it wrote the rows that PC3 added to [customer-portal.md](../customer-portal/customer-portal.md) (point 1).

Since closed-day-valuations the valuation run stores every closed day of an External account, and a reopening cannot move the close date back before a stored day. No page shows either. The chart of an account is drawn for a Custodial account only. "Value on a day" asks the valuation read for every day of an External account and never shows what was stored. The Period close page lets a TenantAdmin type any earlier date and learns of the floor from the 400, and it does not say that a close can be undone only until the next valuation run.

This cut needs **no server change**: no route, field, permission, problem code or BFF prefix. So it is a portal spec and not a Feature Spec (roadmap §10.3).

**Status is `accepted`** (2026-12-01). It is the build contract of this cut. The sixteen points of "Points confirmed" were accepted as recommended, and the changes of "Changes to other docs" are made. Landed 2026-12-01.

Notes from landing:

- The chart is `AccountValueSection.tsx` in `src/AdviserPortal/src/features/accounts/` and in `src/CustomerPortal/src/features/accounts/`. `AccountDetailPage.tsx` of each portal shows it for a Custodial account or when `valuedThrough` is set. The title of an External account is also the label of the SVG and of the figures table.
- The choice of the read is `whichRead` in `features/accountValuation/valuationDay.ts` (Adviser Portal) and `readsStored` in `features/accounts/valuationDay.ts` (Customer Portal). Both read `valuedThrough` alone; `custodyMode` stays in their parameter type. The read line is `ReadLine` in `AccountValuationPage.tsx`. It gets `fellBack`, so a stored 404 of an External account says "There is no stored valuation of this day." (SD8).
- The stored-through date is the query `getStoredDays` in `features/periodClose/storedThrough.ts`, with the hook `useStoredDays`. It reads the pages with a `queryFn` loop, as `features/fees/feesApi.ts` does, with `keepUnusedDataFor: 0` and `refetchOnMountOrArgChange`. It is asked once the Tenant item has answered, and its argument is the close date. So after a 201 the read happens again because the close date changed, and after a 400 on `ClosedThrough` the page calls `refetch`. A read that is pending or failed gives no line, no `min` and no change to the Remove action (SD15).
- `nextValuationRun` and `nextValuationRunText` are in `features/periodClose/closedPeriod.ts`: the first 13:00 UTC that is not before the browser clock.
- The sentence about undoing a close starts the help under the form, in the same block as "Closing does not check the ledger." (SD13).
- Tests:
  - `AccountDetailPage.test.tsx`, block D109 (SD1–SD3).
  - `AccountValuationPage.test.tsx`, "which read" (SD4, SD8), and "the stored days of an External account" (SD5–SD8), with the E1 example of 20 March 2026.
  - `valuationDay.test.ts` and `closedPeriod.test.ts`.
  - `PeriodCloseStoredDays.test.tsx` (SD9–SD16). The fixture of `PeriodClosePage.test.tsx` now answers a firm with no External account.
  - In the Customer Portal: `portal.test.tsx` (C47, C59), and `AccountValuationPage.test.tsx` with `valuationDay.test.ts` (C54).
- Found while landing: the day picker test of the Customer Portal "Value on a day" page failed now and then. It clicked Show before the first read had gone out. It now waits for that read (own commit).

Backend prerequisites (landed):

- `GET /accounts/{id}/valuations` and `GET /accounts/{id}/valuations/{date}` answer the stored days of an External account, with the items of a Custodial account (closed-day-valuations R19; valuation-run R17, R18).
- `valuedThrough` on the account item of `GET /accounts` and `GET /accounts/{id}`, on either custody mode: the last day stored, or `null` (closed-day-valuations R20).
- On an External account `valuedThrough` is never after the close date of the Tenant, and its days are stored in order without a gap (closed-day-valuations R6).
- A reopening to before the stored-through date, or to `null` while there is one, → 400 `errors.ClosedThrough`, with a message that names the day (closed-day-valuations R15, R25).
- `GET /accounts?custodyMode=External&page=&pageSize=`, at most 100 to a page, with `totalCount`. A TenantAdmin reads every Account of the Tenant, whatever its status ([accounts](../features/accounts.md)).
- The valuation run starts once a day at 13:00 UTC (valuation-run R14), and the first run after a close stores every closed day that is not stored yet (closed-day-valuations R14).
- The BFF prefix `/accounts` on both BFFs, and `/period-close` and `/tenants` on the Adviser Portal BFF ([bff-adviser-portal.md](../features/bff-adviser-portal.md) §8.3, [bff-customer-portal.md](../features/bff-customer-portal.md) R20).

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- The chart of the account page (`/accounts/:id`, D109) for an External account that has a stored day. TenantAdmin and Adviser.
- The stored valuation on "Value on a day" (`/accounts/:id/valuation`) for a stored day of an External account, with its read line. TenantAdmin and Adviser.
- On the Period close page (`/period-close`): the stored-through date, the earliest date a reopening can choose, when the next valuation run starts, and what a close then loses. TenantAdmin.
- The rows that give a Customer the chart and the stored day of an account held elsewhere (PC3).

**Out**

- Any server change. The Tenant item gets no stored-through date (point 8), and `/valuation-runs` stays off the BFF allow-list (valuation-run §9).
- A chart or a sentence on an External account that has no stored day (point 2).
- A chart of more than 90 days, a choice of the range, and a chart that mixes stored days with days worked out from the ledger.
- The Dashboard chart "Funds under management" and net worth. They count Custodial accounts only, and do not read the new rows (closed-day-valuations R22; valuation-history "Still open").
- The Adviser Balances Report of a past date. It keeps the valuation read for an External account (valuation-history R17).
- A closed mark on a day, and the sentence that a closed day keeps the prices and the rates it was closed with (roadmap PA12).
- The stored-through date on the Ledger check page (point 15).
- The valuation runs: when the last one ran, and whether it failed. A TenantAdmin has the read and no page for it.
- Removing stored days to lower the floor. No command does (closed-day-valuations R18).
- A closed tax year in the report forms (roadmap PA11, PC4): [adviser-portal-closed-tax-year](adviser-portal-closed-tax-year.md).
- Back Office pages.

---

## Routes

None is added. The cut changes `/accounts/:id`, `/accounts/:id/valuation` and `/period-close`.

---

## Session

Unchanged. BFF cookie. Missing / dead session → authorize flow. Wrong role → `/forbidden`.

---

## Dates and times

As on the pages this cut changes: a day and a close date are UTC dates and are shown as they are, with "UTC"; an instant is shown in browser local time.

| Value | Shown as | Example |
| --- | --- | --- |
| `valuedThrough` of an account, and the stored-through date of the firm | The date as it is, with "UTC" where a sentence names it | `2026-03-31 UTC` |
| The start of the next valuation run: the first 13:00 UTC that is not before the browser clock (valuation-run R14) | Browser local time, `yyyy-MM-dd HH:mm` (`formatInstant`) | `2026-04-11 01:00` in New Zealand, for a page opened on 10 April 2026 at 09:00 UTC |
| `valuedAt` of a stored valuation | Browser local time, `yyyy-MM-dd HH:mm` | `2026-04-11 01:00` |

The server decides every case. The browser clock can be wrong, and a run can store a day after the page read its figures, so the 400 of closed-day-valuations R25 is still shown.

The examples below use a browser in New Zealand, as the portal tests do (`TZ=Pacific/Auckland`), and the accounts of closed-day-valuations §1.1: the External account E1 in USD with `TTT`, a close through 31 March 2026, and the run of Friday 10 April 2026 at 13:00 UTC, which stores E1 from 2 March to 31 March.

---

## The stored-through date

The **stored-through date** of the firm is the latest `valuedThrough` of its External accounts, or none (glossary "Close date"; closed-day-valuations R15). No read gives it, so the Period close page works it out from the accounts list. It reads nothing else for it.

1. When the page opens it reads `GET /accounts?custodyMode=External&page=1&pageSize=100`. `totalCount` 0: the firm has **no External account**. There is no stored-through date, and the page is as it is today.
2. With no close date there is no stored-through date, and the page reads no further page. A day of an External account is stored only when it is closed, and the close date cannot be removed while a day is stored (closed-day-valuations R3, R15).
3. With a close date the page reads the pages in order, 100 to a page, until an item has a `valuedThrough` equal to the close date or the pages end. The stored-through date is the latest `valuedThrough` it saw, or none when no item has one. An item with the close date ends the read because no `valuedThrough` of an External account is after the close date (closed-day-valuations R6).
4. The page reads again, from the first page, after a change of the close date was accepted (201) and after one was refused with `errors.ClosedThrough`.

While the read has not answered, and when it fails, the page has no stored-through date: it shows what it shows today, with the sentence of "Messages" for a failed read.

---

## Field bindings

### The chart of an External account (`/accounts/:id`)

D109 draws a chart for a Custodial account. An External account gets the same section when its `valuedThrough` is set. Since [adviser-portal-performance.md](adviser-portal-performance.md) (accepted 2026-12-06) the chart of a Custodial account is the section "Value and return" of that file, drawn from the performance read: the column "Custodial account" below is the chart as it was. The chart of an External account is as this table has it, with one more sentence under the one of its row "Under the title": "No return is shown: a return is worked out for Custodial accounts only." (RT18).

| Item | Custodial account (unchanged) | External account |
| --- | --- | --- |
| Shown | Always | Only when `valuedThrough` is set. With `null`: no section and no request, as today |
| Title | "Value over the last 90 days" | "Value over the 90 days to 2026-03-31", with the day of `valuedThrough` |
| Read | `GET /accounts/{id}/valuations?from=&to=&pageSize=100`, `to` the account's `valuedThrough`, `from` 89 days before it | The same call |
| Under the title | — | "Stored for days in the closed period only, through 2026-03-31 UTC. For a later day, open Value on a day." "Value on a day" is a link to `/accounts/:id/valuation` |
| `valuedThrough` `null` | "Not valued yet. The first value appears two days after the account was opened." | Not shown |
| A day with `complete` `false` | The hollow marker, "Some holdings were not valued on this day." | The same |
| "Show figures" | Each date links to `/accounts/:id/valuation?date=<date>` (VD14) | The same |

The section sits where the chart of a Custodial account sits. An External account with fewer than 90 stored days shows the days it has: E1 after the run of 10 April shows 30 points, from 2 March to 31 March.

### "Value on a day": which read

The choice of the read ([adviser-portal-valuation-of-a-day](adviser-portal-valuation-of-a-day.md), "Which read", VD4) no longer reads the custody mode. `D` is the day of the page.

| Account | Day | Read |
| --- | --- | --- |
| Either custody mode, with a `valuedThrough` | `D` on or before `valuedThrough`, and no `read=ledger` in the address | The stored valuation: `GET /accounts/{id}/valuations/{D}` |
| The same | That read answers 404: the day is before the first day of the account | The valuation read: `GET /accounts/{id}/valuation?date=D` |
| Either custody mode | `D` after `valuedThrough`, or `valuedThrough` is `null`, or `read=ledger` | The valuation read |

So `read=ledger` now also changes the page of an External account, and an External account with no stored day is read as today.

### "Value on a day": the read line

The read line of that page (VD6, VD7) changes for an External account only.

| When | The page shows |
| --- | --- |
| The stored valuation of an External account | The line of a stored valuation as it is: "Stored valuation, stored 2026-04-11 01:00. It is what the platform keeps for this day, and it does not change." Then "The day is in the closed period of the firm: no transaction can be entered into it or reversed." And the link "Work this day out from the ledger now", which adds `read=ledger` |
| The valuation read of a stored day of an External account, by `read=ledger` | "Worked out now from the ledger." "It is not the stored valuation of this day." and the link "Show the stored valuation". The sentence about a transaction entered later is not shown |
| The valuation read of an External account, of a day after `valuedThrough` | "Worked out now from the ledger." "A transaction entered later with an earlier booked time changes this day." Then "This account is stored through 2026-03-31 UTC. A later day is stored once the firm has closed it." |
| The valuation read of an External account whose `valuedThrough` is `null` | As today: "Worked out now from the ledger." "A transaction entered later with an earlier booked time changes this day." |
| The stored read answers 404 | As VD5 on both custody modes: the valuation read, with "There is no stored valuation of this day." On an External account the sentence about a transaction entered later is not shown: the day is on or before `valuedThrough` |

The lines for today (UTC) and for a day after the last final day are added as today. The totals, the lines, the notes under the table and the day picker do not change. A stored line of an External account always has a cost or `WalkFault`: no day of an External account was stored before the platform kept cost, so "Not stored" does not appear there.

The stored day of 20 March 2026 of E1 (closed-day-valuations example 1), on `/accounts/:id/valuation?date=2026-03-20`:

| Cash | Holdings | Total | `TTT` quantity | Price | Value | Cost | Average cost | Unrealised gain |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 4,600.00 USD | 906.00 USD | 5,506.00 USD | 60 | 15.10 USD | 906.00 USD | 600.00 USD | 10.00 USD | 306.00 USD |

### The Period close page: the stored days

Under the close date line (CL2), when the firm has a close date and at least one External account, the page shows one of three lines. `S` is the stored-through date.

| Case | The page shows |
| --- | --- |
| No `S` | "No day of an External account is stored yet. The close date can still be moved back to any date, or removed. The valuation run stores the closed days of External accounts once a day at 13:00 UTC, next at 2026-04-11 01:00. After that the close date cannot be moved back before a stored day." |
| `S` is before the close date | "External accounts are stored through 2026-03-31 UTC. The close date can be moved back to 2026-03-31 and no further, and it cannot be removed. The valuation run stores the later closed days once a day at 13:00 UTC, next at 2026-05-09 01:00." |
| `S` is the close date | "External accounts are stored through 2026-04-30 UTC, the close date. The close date cannot be moved back, and it cannot be removed. Correct a mistake in the closed period with a new transaction in the open period." |

With no close date, and for a firm with no External account, the page shows none of them.

The three cases in closed-day-valuations examples 1 and 2:

| Page opened | Close date | `S` | Line |
| --- | --- | --- | --- |
| Fri 10 Apr 2026 10:00 UTC, after the close through 31 March and before the run | 31 Mar | none | The first, with "next at 2026-04-11 01:00" |
| Sat 11 Apr, after the run | 31 Mar | 31 Mar | The third |
| Fri 8 May 10:30 UTC, after the close through 30 April (F3) and before the run | 30 Apr | 31 Mar | The second, with "next at 2026-05-09 01:00" |
| Sat 9 May, after the run | 30 Apr | 30 Apr | The third |

### The Period close page: the change form

| Item | Binding |
| --- | --- |
| The earliest date of "Close through" | The date input's `min` is `S` when there is one. With no `S` the input has no `min`, as today |
| Check before Review | A date earlier than `S` shows the message of "Messages" at the date, and Review does not open. A date equal to `S` is a reopening the server accepts (closed-day-valuations R15), and Review opens |
| The line and the Review sentence of a reopening | Unchanged. They stay true for a reopening that is accepted |
| Review of a close, for a firm with at least one External account | The sentence of today, then: "The valuation run then stores the closed days of External accounts, next at 2026-04-11 01:00. After that the close date cannot be moved back before those days." |
| Help text under the form, for a firm with at least one External account | One more sentence, before "Closing does not check the ledger.": "A close can be undone until the valuation run has stored its days, which it does once a day at 13:00 UTC." |
| A 400 with `errors.ClosedThrough` | Shown under the date, as today (CL7). The page then reads the stored-through date again |

A firm with no External account sees no new sentence: it has no floor (closed-day-valuations R17).

### The Period close page: "Remove the close date"

The action is shown only when the Tenant has a close date **and** there is no `S`. With an `S` the server refuses a removal (closed-day-valuations R15), and the line above says that the date cannot be removed.

---

## Acceptance (SD)

| ID | Behaviour |
| --- | --- |
| SD1 | `/accounts/:id` of an External account whose `valuedThrough` is `2026-03-31` shows the chart section titled "Value over the 90 days to 2026-03-31", from `GET /accounts/{id}/valuations?from=2026-01-01&to=2026-03-31&pageSize=100`, in the account's currency, oldest day first. Under the title it shows the sentence that names the day with "UTC", with the link "Value on a day" to `/accounts/:id/valuation`. To a TenantAdmin and an Adviser. |
| SD2 | In that chart a day with `complete` `false` has the hollow marker and "Some holdings were not valued on this day.", and each date of the "Show figures" table links to `/accounts/:id/valuation?date=<date>`. |
| SD3 | An External account whose `valuedThrough` is `null` shows no chart section and sends no valuations request. A Custodial account shows the section of D109 as before: its title, and "Not valued yet. …" with `valuedThrough` `null`. |
| SD4 | On `/accounts/:id/valuation` of an External account whose `valuedThrough` is `2026-03-31`, the day `2026-03-20` is read with `GET /accounts/{id}/valuations/2026-03-20` and the day `2026-04-01` with `GET /accounts/{id}/valuation?date=2026-04-01`. With `valuedThrough` `null` every day uses the valuation read. A Custodial account is read as VD4 says. |
| SD5 | The stored day of 20 March of E1 shows the figures of the example above, the read line of a stored valuation with `valuedAt` in local time, the sentence about the closed period, and the link "Work this day out from the ledger now". |
| SD6 | That link adds `read=ledger`: the page shows the valuation read of the same day, "It is not the stored valuation of this day." and the link "Show the stored valuation", and not the sentence about a transaction entered later. Changing the day drops `read`. |
| SD7 | The valuation read of a day after `valuedThrough` of an External account shows the sentence about a transaction entered later and the sentence that names `valuedThrough`. With `valuedThrough` `null` it shows the first and not the second. |
| SD8 | When the stored read of an External account answers 404, the page asks the valuation read for the same day and shows it with "There is no stored valuation of this day.", without the sentence about a transaction entered later. |
| SD9 | `/period-close` reads `GET /accounts?custodyMode=External&page=1&pageSize=100` when it opens. With a close date it reads the next pages in order until an item has a `valuedThrough` equal to the close date or the pages end: with 250 External accounts and the close date on an item of page 2, it sends two requests; with none stored through the close date, three. With no close date it reads the first page only. |
| SD10 | With a close date and at least one External account the page shows the line of its case under the close date line: no stored day; stored through a day before the close date; stored through the close date. The first two name the start of the next valuation run in local time: at 10 April 2026 10:00 UTC it is `2026-04-11 01:00`, and at 13:00 UTC exactly it is that same instant. With no close date, and with `totalCount` 0, no line is shown. |
| SD11 | With a stored-through date of `2026-03-31` the "Close through" input has `2026-03-31` as its `min`. `2026-03-30` shows its message at the date and does not open Review. `2026-03-31`, with a close date of 30 April, opens the Review of a reopening. With no stored-through date the input has no `min`. |
| SD12 | "Remove the close date" is shown only when the Tenant has a close date and there is no stored-through date. |
| SD13 | For a firm with at least one External account the Review of a close ends with the sentence about the valuation run and its next start, and the help text under the form has the sentence about undoing a close. A firm with no External account sees neither. The Review of a reopening is as before. |
| SD14 | After a 201 and after a 400 with `errors.ClosedThrough` the page reads the External accounts again from the first page, and the line of SD10, the `min` and the Remove action follow. The 400 message is shown under the date (CL7). |
| SD15 | While the accounts read has not answered the page shows no line of SD10, no `min` and the Remove action as CL8. When it fails the page also shows the sentence of "Messages", and the form works as before. |
| SD16 | Every call goes through the BFF `/api` prefix. The page reads no valuation run and no stored valuation. |

---

## Customer Portal rows (PC3)

The row of PC3 is C59, in the section "Stored days of an account held elsewhere" of [customer-portal.md](../customer-portal/customer-portal.md#stored-days-of-an-account-held-elsewhere), with C47 and C54 changed in place and the stored valuation of either custody mode in its calls. No call and no BFF prefix was added. Since [customer-portal-performance.md](../customer-portal/customer-portal-performance.md) (accepted 2026-12-06) C59 has one more sentence, "No return is shown for an account held elsewhere." (C97), and the chart of C47 is the section "Value and return".

---

## Tests

Portal tests assert the chart section of an External account with and without `valuedThrough`, its title, its sentence and its call, and that the section of a Custodial account is unchanged; which route each case of SD4 calls, and the second call after a 404; the read line of each case of SD5 to SD8; the cells of the example; the requests of SD9 with one, two and three pages; each line of SD10 with a fixed clock, and the next run at an instant before, at and after 13:00 UTC; the `min` and the check of SD11; the Remove action with and without a stored-through date; the two sentences of SD13 with and without an External account; the second read after a 201 and after a 400; and a failed read. The Customer Portal tests assert C59 and the read of C54 for an External account. The time zone of the tests is `Pacific/Auckland`.

Do not re-prove here what the server decides: which days are stored, the first and the last day of an External account, the floor, the refusal of a reopening, when the run starts, or tenant isolation.

---

## Messages

| Situation | Message |
| --- | --- |
| "Close through" earlier than the stored-through date | Choose 2026-03-31 or later. External accounts are stored through 2026-03-31 UTC, and the close date cannot be moved back before a stored day. |
| The accounts read failed, on the Period close page | The stored days of External accounts could not be read. A date that is too early is still refused when you confirm. |
| No stored day, a close date and an External account | No day of an External account is stored yet. The close date can still be moved back to any date, or removed. The valuation run stores the closed days of External accounts once a day at 13:00 UTC, next at 2026-04-11 01:00. After that the close date cannot be moved back before a stored day. |
| Stored through a day before the close date | External accounts are stored through 2026-03-31 UTC. The close date can be moved back to 2026-03-31 and no further, and it cannot be removed. The valuation run stores the later closed days once a day at 13:00 UTC, next at 2026-05-09 01:00. |
| Stored through the close date | External accounts are stored through 2026-04-30 UTC, the close date. The close date cannot be moved back, and it cannot be removed. Correct a mistake in the closed period with a new transaction in the open period. |
| Review of a close, a firm with an External account | The valuation run then stores the closed days of External accounts, next at 2026-04-11 01:00. After that the close date cannot be moved back before those days. |
| Help under the change form, a firm with an External account | A close can be undone until the valuation run has stored its days, which it does once a day at 13:00 UTC. |
| Under the chart title of an External account | Stored for days in the closed period only, through 2026-03-31 UTC. For a later day, open Value on a day. |
| The stored valuation of an External account | The day is in the closed period of the firm: no transaction can be entered into it or reversed. |
| The valuation read of an External account, after `valuedThrough` | This account is stored through 2026-03-31 UTC. A later day is stored once the firm has closed it. |

---

## Points confirmed

Accepted 2026-12-01 as recommended. Each point states the choice, written into the sections above, and the alternative that was not taken.

1. **One portal spec for PA10 and PC3, in the Adviser Portal folder, and a second one for PA11 and PC4.** Recommended: the two halves of step 8 consume two Feature Specs that do not depend on each other, touch different pages, and can be accepted and built apart, as the two specs of step 5 were. Each carried its Customer Portal rows until it was accepted, as the valuation of a day spec did: rows added to the accepted contract then would have been a build contract at once. Alternatives: one spec for the four rows; or rows written straight into the three page contracts.
2. **An External account gets the chart only when it has a stored day.** Recommended: most firms never close a period, and their External accounts then look as they do today. A section that says "nothing is stored" on every External account explains a feature the firm does not use. Alternative: the section on every External account, with "No day is stored: an External account is stored for days in a closed period."
3. **The title names the last stored day.** Recommended: `valuedThrough` of a Custodial account is two days old, so "the last 90 days" is close enough there. On an External account it is the close date at the latest, which can be months back, and "the last 90 days" would be wrong. Alternative: one title for both custody modes, "Value over 90 days", with the dates on the axis only.
4. **The same window: 90 days up to `valuedThrough`.** Recommended: one call and one component for both custody modes, and "Value on a day" reaches every other day. Alternative: every stored day of an External account, which for an account with old history is thousands of rows over many pages.
5. **A stored day of an External account shows the stored valuation.** Recommended: it is what roadmap PA10 says, and the rule of VD4 then reads `valuedThrough` alone. The page shows when the day was stored and that it does not change. Alternative: keep the valuation read for an External account. The two are equal for a closed day (closed-day-valuations R10), so the figures would be the same and the page would never say that the day is stored.
6. **The link to the valuation read stays on a stored day of an External account.** Recommended: one page for both custody modes. The two reads agree there, and the link is how a person sees that they do. Alternative: no link on an External account, which is one more rule that reads the custody mode.
7. **The sentence about a transaction entered later follows `valuedThrough`, not the close date.** Recommended: the page reads the account item and nothing more. A stored day is a closed day, so the sentence goes where it is known to be false. For a closed day that is not stored yet it stays, until roadmap PA12 brings the close date to this page. Alternative: read `closedThrough` of the Tenant item here and say "closed" for every closed day, which is half of PA12.
8. **The Period close page works out the stored-through date from the accounts list.** Recommended: the read exists, a TenantAdmin sees every Account of the firm, and roadmap §10.3 plans this step with no Feature Spec. The server stays the judge: the 400 names the day. Alternatives: a `storedThrough` field on the Tenant item or on the close date changes read, which is one indexed query on the server in place of one or more list reads in the browser, and needs a short Feature Spec; or no date on the page, only a sentence that a reopening may be refused.
9. **The read stops at the first account that is stored through the close date.** Recommended: after the run that follows a close, every Open External account that had a day in the closed period is stored through the close date, so the read usually ends on its first page. It reads every page only between a close and the run, and for a firm none of whose External accounts reaches the close date. Alternative: always read every page, which costs one request per 100 External accounts on each open of the page.
10. **The stored-through date bounds the date input, a check stops an earlier date, and Remove is not offered.** Recommended: it is how the page treats the last final day at the other end (CL3, CL4): the person is not refused after Review. Alternative: the line alone, and the 400 as today.
11. **The page names 13:00 UTC and the next start in local time.** Recommended: "until the next valuation run" means nothing to a person who does not know when that is, and the time is a rule of valuation-run R14, not a setting. A change of that rule changes this sentence. Alternatives: "the next daily valuation run", with no time; or put `/valuation-runs` on the BFF allow-list and show the last run, which is a server change.
12. **One sentence in the Review of a close, and one in the help text.** Recommended: the close is the step that starts the clock, so the Review says what the run will do and when. The help text says it before a date is typed. Alternative: the line under the close date only, which a firm sees after its first close.
13. **A Customer sees the chart of an account held elsewhere.** Recommended: it is roadmap PC3, the read already answers a Customer (closed-day-valuations R19), and a Customer with accounts of both kinds otherwise sees a chart on one and nothing on the other with no reason given. The sentence is in the Customer's words and does not say "period close". Alternative: no chart for a Customer, since the figures are the ones "the platform has not checked" (C14).
14. **A Customer's "Value on a day" takes the same read as the Adviser's.** Recommended: an Adviser and a Customer who open the same day see the same figures (valuation of a day, point 14). The Customer's page has no read line, so no word changes. Alternative: the valuation read for every day of an External account in the Customer Portal.
15. **The Ledger check page does not change.** Recommended: its sentences about a fault in the closed period link to the Period close page, which now names the stored-through date. A fault booked on or before that date can no longer be corrected by a reopening (closed-day-valuations R18); saying so at each fault needs the accounts read on a second page. Alternative: the Ledger check page works out the date too and says "cannot be corrected by moving the close date back" at such a fault.
16. **The acceptance ids are `SD`, the Customer Portal row is C59, and no glossary term is added.** Recommended: "Stored valuation", "Valuation run", "Close date" with its stored-through date, "Closed period" and "Last final day" are glossary terms already. Alternative: "Stored-through date" as a term of its own, which closed-day-valuations point 13 did not take.

### Found while writing

- **"An External account shows no chart" is written in three places**: D109 of [adviser-portal-dashboard.md](adviser-portal-dashboard.md), C47 of [customer-portal.md](../customer-portal/customer-portal.md), and the copies of both in [valuation-history](../features/valuation-history.md) §9. All three changed when this file was accepted.
- **The stored-through date is the close date in the usual case.** The first run after a close stores every closed day, so from the next day on a firm with an Open External account reads the third line: the close date cannot be moved back at all. The second line is seen between a later close and its run.
- **Some firms keep the first or the second line for good.** A firm whose External accounts were all opened after the close date, or are all Closed with a last Transaction before it (closed-day-valuations R5), is never stored through the close date. The lines say what is stored, not what will be.
- **The accounts list has no order by `valuedThrough`.** It is sorted by name, so the page cannot ask for the latest one. Point 9 is the way round it; point 8 names the server field that would remove it.
- **The page cannot see a run.** `/valuation-runs` is on no BFF allow-list (valuation-run §9). "Next at" is the schedule: a run that fails stores nothing, and a SystemAdmin's manual run stores at once (closed-day-valuations R14). The line then reads the same until the days are stored.
- **A stored day can arrive while the page is open.** The stored-through date is of the moment the page read the accounts. A reopening typed after 13:00 UTC on a page opened before it gets the 400, and the page then reads again (SD14).
- **A reopening to the stored-through date itself is accepted** (closed-day-valuations R15), so the second line says "to 2026-03-31 and no further".
- **A Closed External account ends at the day of its last Transaction.** Its chart ends there after every later close, so the Customer's second sentence, about later days, is left out for a Closed account (C59). The Adviser's sentence names the last stored day and stays true.
- **No stored line of an External account says "Not stored".** `NotRecorded` marks a line stored before cost-on-a-past-day, and the first day of an External account was stored after it.
- **The valuation read of a closed day that is not stored still says that an entry can change it.** It cannot (period-close R14). The window is the hours between a close and the run, and the days of a Closed account after its last Transaction. Point 7.
- **The Review of a reopening promises nothing new.** "Transactions booked from … on can be entered and reversed again" is true for a reopening that is accepted, and a date the server would refuse no longer reaches Review.
- **The "Held elsewhere" note is on the account page once.** C17 puts it under the "Custody" field, so the chart of C59 does not repeat it, as C45 does not.

---

## Still open

- A chart of more than 90 days, and a choice of the range.
- Net worth of a past day and a net worth series that count External accounts ([valuation-history](../features/valuation-history.md), "Still open"). The rows exist.
- The Adviser Balances Report of a past date from the stored days of External accounts.
- A closed mark on a day of "Value on a day", and the sentence of roadmap PA12.
- The stored-through date on the Ledger check page (point 15).
- A page of the valuation runs for a TenantAdmin.
- A stored-through date from the server (point 8).

---

## Changes to other docs

Made when this file was accepted (2026-12-01). Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | D109: an External account with a `valuedThrough` shows the chart (SD1–SD3). A section "Stored days of an External account" that points here. History row |
| [adviser-portal-valuation-of-a-day.md](adviser-portal-valuation-of-a-day.md) | Backend prerequisites: the page shows the stored days of an External account. "Which read" and VD4: either custody mode. The read line, VD6 and VD7: the lines of an External account. "Out" and "Still open": the stored valuation of an External account is this file |
| [adviser-portal-period-close.md](adviser-portal-period-close.md) | Backend prerequisites: the page names the floor before the click. "The close date now" and CL2: the line of SD10. The change form, CL3, CL4 and CL5: the `min`, the check and the two sentences. "Remove the close date" and CL8: not offered with a stored-through date. Messages. "Still open": the bullet of PA10 goes |
| [adviser-portal-ledger-check.md](adviser-portal-ledger-check.md) | "Out", "Found while writing" and "Still open": the Period close page names the stored-through date; the Ledger check page does not (point 15) |
| [customer-portal.md](../customer-portal/customer-portal.md) | A section "Stored days of an account held elsewhere" with C59. C47 and C54 in place. "API calls used by the portal": the stored valuation of either custody mode. History row |
| [README.md](README.md) | The row of this file: accepted |
| [customer-portal/README.md](../customer-portal/README.md) | The sentence about C59 in `review` goes: the row is in customer-portal.md |
| [features/closed-day-valuations.md](../features/closed-day-valuations.md) | R22, §9 and "Still open": the chart, the stored day and the floor on the Period close page are this file |
| [features/valuation-history.md](../features/valuation-history.md) | §9: D109 and C47 as changed here |
| [features/valuation-run.md](../features/valuation-run.md), [features/period-close.md](../features/period-close.md) | §9: the stored days of an External account have a page in both portals, and the Period close page names the stored-through date |
| [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) | §10.2 PA10 and PC3, and §10.3 step 8: accepted |
| [docs/README.md](../README.md) | The roadmap row: the first half of step 8 of §10.3 accepted |

---

## History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/adviser-portal/adviser-portal-closed-day-valuations.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-06 | [adviser-portal-performance](adviser-portal-performance.md) | "The chart of an External account": the chart of a Custodial account is the section "Value and return" of that file; an External account has the sentence of RT18 |
| 2026-12-06 | [customer-portal-performance.md](../customer-portal/customer-portal-performance.md) | "Customer Portal rows (PC3)": C59 has the sentence of C97 |
