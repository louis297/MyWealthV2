---
title: Adviser Portal — Outside date booking
status: accepted
phase: 2
language: en
created: 2026-11-30
updated: 2026-11-30
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal.md
  - adviser-portal-dashboard.md
  - adviser-portal-period-close.md
  - adviser-portal-valuation-of-a-day.md
  - ../customer-portal/customer-portal.md
  - ../roadmaps/ledger-replay-roadmap.md
  - ../features/outside-date-booking.md
  - ../features/backdated-entries.md
  - ../features/reverse-in-any-order.md
  - ../features/interest-run.md
  - ../features/deposit-matching.md
  - ../features/withdrawals.md
  - ../features/orders.md
  - ../features/in-kind-transfers.md
  - ../features/bff-adviser-portal.md
  - ../features/bff-customer-portal.md
  - ../fixes/utc-instants.md
  - ../glossary.md
---

# Adviser Portal — Outside date booking

Portal cut for a Transaction that a flow booked on its outside date, and for interest that is accrued through the last final day. It is step 4 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.3: the rows **PA5** (a Transaction booked on its outside date, in the Adviser Portal), **PA6** (the interest pages, in the Adviser Portal) and **PC2** (an activity row booked on its outside date, in the Customer Portal) of its §10.2. It consumes [features/outside-date-booking.md](../features/outside-date-booking.md) (accepted and landed). Backend contracts live in that Feature Spec. This file owns the field bindings, the words and the acceptance in the Adviser Portal, and it wrote the rows that [customer-portal.md](../customer-portal/customer-portal.md) got (point 1).

Since outside-date-booking a deposit, a payout, an order fill and an in-kind transfer of a Custodial account can be booked at the last instant of the outside date of their record, `23:59:59.9999999Z` of that day. The portals print every `bookedAt` in browser local time, so such a row shows a time at which nothing happened: `2026-12-08 12:59` in New Zealand for a deposit with the value date 7 December. The daily interest job now accrues through the last final day, and no page says that the accrued figure is two days behind.

This cut needs **no server change**: no route, field, permission, problem code or BFF prefix. So it is a portal spec and not a Feature Spec (roadmap §10.3). It adds no route and no request.

**Status is `accepted`** (2026-11-30). It is the build contract of this cut. The twelve points of "Points confirmed" were accepted as recommended, and the changes of "Changes to other docs" are made. Landed 2026-11-30.

Notes from landing:

- The rule of "Booked on its outside date" is `outsideDateOf` in `src/AdviserPortal/src/features/transactions/outsideDate.ts`, with `outsideDayEndText` for the end of the day in local time. It compares `Date.parse(bookedAt)` with 1 ms before 00:00 UTC of the next date (point 3).
- The cell of both lists is `BookedAtCell` next to it, used by `TransactionsListPage.tsx` and the activity of `features/accounts/AccountDetailPage.tsx`. The line of the transaction page is `BookedAtLine` in `TransactionDetailPage.tsx`, under the Source line. `laterSalesSentence` there now takes the item, so the subject follows `execution` and `inKindTransfer`.
- The interest words are `ratesHelp`, `runsNote` and `accruedInterestNote` in `features/interest/interestText.ts`. `ratesHelp` is the description of the Interest rates page and of its form, which holds the effective-from field.
- The Customer Portal has its own copy of the rule, `bookedOnOutsideDate` in `src/CustomerPortal/src/features/accounts/outsideDate.ts` (the two portals share no package), and `Activity.inKindTransfer` in its `accountsApi.ts` gained `settlementDate`, which the wire already carried (in-kind-transfers R42). C58 reuses the page's `shortDay` ("7 Dec").
- Tests: Adviser Portal `features/transactions/outsideDate.test.ts`, the "Booked at" cases (OD1–OD3) in `TransactionsListPage.test.tsx` and `features/accounts/AccountDetailPage.test.tsx`, OD4–OD7 in `TransactionDetailPage.test.tsx`, and OD8–OD10 in `features/interest/InterestPortal.test.tsx`; the records of outside-date-booking §1.1 are in `src/test/outsideDate.ts`. Customer Portal: `features/accounts/outsideDate.test.ts` and the C57, C58 cases in `portal.test.tsx`.
- The test "puts the chosen day in the address, and moves a day back and forward" of the Customer Portal `AccountValuationPage.test.tsx` can fail on its own when run alone with `-t`, on `master` too: its reads race the change of the day. It is not changed here.

Backend prerequisites (landed):

- `bookedAt` of a deposit, a payout, a fill or an in-kind transfer of a Custodial account can be the last instant of its outside date (outside-date-booking R11, R12, R40).
- The detail that holds the outside date, on the Transaction item of every caller: `bankReceipt.valueDate` (deposit-matching R36), `payment.valueDate` (withdrawals R41), `execution.tradeDate` (orders R38), `inKindTransfer.settlementDate` (in-kind-transfers R42).
- `security[].restated` and `ledgerReplay` on a Transaction of a flow (backdated-entries R31, outside-date-booking R40).
- `accruedInterest` and `interestAccruedThrough` on the account item, two days behind the clock with the daily job (interest-run R31, R35).

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- The "Booked at" cell of a Transaction booked on its outside date, in the activity of `/accounts/:id` and on `/transactions`: the day, and the end of that day in local time.
- A "Booked at" line on `/transactions/:id`, for every Transaction, with two sentences for a Transaction booked on its outside date.
- The words of the sentence about later sales (D115) for a fill and for an in-kind transfer, and the restated line (D114) on a Custodial account.
- One note at the accrued interest of an account, one sentence on the Interest rates page and one note on the Interest runs page.
- The rows that give a Customer the day of such a row with no time, and one line at the interest earned so far (PC2).

**Out**

- Any server change. A field that says which rule booked a Transaction, the time a flow's Transaction was written, and the open days of an Account (roadmap LF11).
- The day a late record reached the platform ("Received 8 Dec" in roadmap PA5). The Transaction item does not carry it (point 5).
- Why a late record was booked at the platform time. The reason is in the log only (outside-date-booking R44).
- The pages of the flows' own records: bank receipts, withdrawals, orders, in-kind transfers. Each keeps its own times.
- A daily table of the accruals that are not paid yet. No page has one (found while writing).
- The valuation of a day. A late record can change yesterday there, and the page already says that the last two days are not final ([adviser-portal-valuation-of-a-day](adviser-portal-valuation-of-a-day.md) VD7).
- Back Office pages: the steps of the ledger check, the ledger replay records and the "Run for a date" form of the interest runs.

---

## Routes

None is added. The cut changes `/accounts/:id`, `/transactions`, `/transactions/:id`, `/interest/rates` and `/interest/runs`.

---

## Session

Unchanged. BFF cookie. Missing / dead session → authorize flow. Wrong role → `/forbidden`.

---

## Booked on its outside date

The Transaction item has no field for the rule that booked it (outside-date-booking R40). The portal reads it from the item: a Transaction is **booked on its outside date** when both hold.

1. Its `type` and its detail are one row of the table below.
2. Its `bookedAt` is the last instant of that date (outside-date-booking R12): `2026-12-07T23:59:59.9999999Z` for 7 December. A browser holds an instant to the millisecond, so the test is that `bookedAt` is 1 millisecond before 00:00 UTC of the next date.

| Detail on the item | `type` | Outside date | Date name | Record |
| --- | --- | --- | --- | --- |
| `bankReceipt` | `TransferIn` | `bankReceipt.valueDate` | value date | the bank's line |
| `payment` | `TransferOut` | `payment.valueDate` | value date | the bank's line |
| `execution` | `Buy`, `Sell` | `execution.tradeDate` | trade date | the broker's fill |
| `inKindTransfer` | `StockIn`, `StockOut` | `inKindTransfer.settlementDate` | settlement date | the custodian's movement |

A `Reversal` carries the detail of its original and is booked at the platform time (outside-date-booking R37). Its type is not in the table, so it never counts. The portal does not read the custody mode for this rule: only a flow of a Custodial account writes these details.

Each portal has one function for the test, used by every place below.

---

## Dates and times

An outside date is a UTC date (outside-date-booking R5), and the portal shows every instant in browser local time. The pages keep the two apart, as the Period close page and the Value on a day page do:

| Value | Shown as | Example |
| --- | --- | --- |
| The outside date of a Transaction booked on it | The date as it is, with "UTC". Not converted to local time | `2026-12-07 UTC` |
| The end of that day: 00:00 UTC of the next date (`LedgerDay.End`) | Browser local time, `yyyy-MM-dd HH:mm` (`formatInstant`) | `2026-12-08 13:00` in New Zealand |
| `bookedAt` of every other Transaction | Browser local time, `yyyy-MM-dd HH:mm`, as today | `2026-12-08 15:00` |
| `interestAccruedThrough`, `asOfDate` of an interest run | The date as it is | `2026-12-07` |

The examples use a browser in New Zealand, as the portal tests do (`TZ=Pacific/Auckland`; UTC+13 in December), and the records of outside-date-booking §1.1: the deposits of example 1 on K1, the transfer in T1 and the sell fill F2 of example 3 on K4, and the buy fill G1, the transfer in T2 and the sell fill of 40 of example 4 on K5.

---

## Field bindings

### The "Booked at" cell

The activity table of `/accounts/:id` and the table of `/transactions` keep their "Booked at" column.

| Row | Cell |
| --- | --- |
| A Transaction booked on its outside date | The outside date with "UTC". Under it, in the small muted text of the tables: "End of the <date name>, <end of the day in local time>" |
| Every other Transaction | `bookedAt` in local time, as today |

The rows stay in the order the server gives. The portal sorts nothing.

Examples, in the order of `bookedAt`:

| Account | Record | `bookedAt` on the wire | Cell today | Cell |
| --- | --- | --- | --- | --- |
| K1 | Deposit, value date 7 Dec, processed Mon 7 Dec 21:00 UTC | `2026-12-07T21:00:00Z` | `2026-12-08 10:00` | `2026-12-08 10:00` |
| K1 | Deposit, value date 7 Dec, processed Tue 8 Dec 02:00 UTC | `2026-12-07T23:59:59.9999999Z` | `2026-12-08 12:59` | `2026-12-07 UTC`, with "End of the value date, 2026-12-08 13:00" |
| K1 | Deposit, value date 7 Dec, processed Wed 9 Dec 02:00 UTC | `2026-12-09T02:00:00Z` | `2026-12-09 15:00` | `2026-12-09 15:00` |
| K5 | G1, buy fill, trade date 7 Dec | `2026-12-07T23:50:00Z` | `2026-12-08 12:50` | `2026-12-08 12:50` |
| K5 | Sell fill of 40, trade date 7 Dec, processed Tue 8 Dec 00:15 UTC | `2026-12-07T23:59:59.9999999Z` | `2026-12-08 12:59` | `2026-12-07 UTC`, with "End of the trade date, 2026-12-08 13:00" |
| K5 | T2, transfer in, settlement date 8 Dec | `2026-12-08T00:05:00Z` | `2026-12-08 13:05` | `2026-12-08 13:05` |
| K4 | T1, transfer in, settlement date 7 Dec, processed Tue 8 Dec 00:30 UTC | `2026-12-07T23:59:59.9999999Z` | `2026-12-08 12:59` | `2026-12-07 UTC`, with "End of the settlement date, 2026-12-08 13:00" |

The Reverse action and the closed period line of a row read `bookedAt` as today ([adviser-portal-dashboard](adviser-portal-dashboard.md) D27, [adviser-portal-period-close](adviser-portal-period-close.md) CL12, CL13). Neither changes.

### The transaction page

`/transactions/:id` shows no booked time today. It gains a "Booked at" line under the type and the Source line (D26), for every Transaction.

| Transaction | "Booked at" |
| --- | --- |
| Booked on its outside date | The outside date with "UTC". Under it: "The end of the <date name>: <end of the day in local time>. The platform booked this from <record> after that day had ended." |
| Every other Transaction | `bookedAt` in local time |

For the deposit of example 1 that was processed on Tuesday: "2026-12-07 UTC", and "The end of the value date: 2026-12-08 13:00. The platform booked this from the bank's line after that day had ended."

The page asks no new request. The links to the record of the flow stay as they are: "Statement line" for a TenantAdmin (D38), "Withdrawal" (D48), "View the order" (D74) and "In-kind transfer" (D93). The record shows its own times.

### Restated cost on a Custodial account

A fill or an in-kind transfer that is booked on its outside date can restate the cost of a later sale (outside-date-booking R22, R23). The item then carries `ledgerReplay` on the Transaction that caused it and `restated` on each leg it changed, as on an External account.

| Item | Binding |
| --- | --- |
| A security leg with `restated` | The line of D114, on either custody mode: "Cost restated. Posted as 400.00." |
| A Transaction with `ledgerReplay` | The sentence of D115, with its subject from the table below |

| Transaction | Sentence |
| --- | --- |
| `type` is `Reversal` | "This reversal changed the cost of 1 later sale." |
| It has `execution` | "This trade changed the cost of 1 later sale." |
| It has `inKindTransfer` | "This transfer changed the cost of 1 later sale." |
| Every other | "This entry changed the cost of 1 later sale." |

The plural is as today: "2 later sales". For example 3: the page of T1 says "This transfer changed the cost of 1 later sale.", and the page of F2 shows the cost 520.00 with "Cost restated. Posted as 400.00." under it. The lists show no mark, as today.

### Interest

| Page | Binding |
| --- | --- |
| `/accounts/:id` of a Custodial account, the figure of D62 | Under "Interest accrued, not yet paid: 2.4000 NZD up to 2026-12-07": "The daily run adds each day two days later, when the day is final. Days are UTC days." Shown whenever the figure is shown |
| `/interest/rates` (D59) | The sentence at the effective-from field becomes: "Rates are per year. Interest is worked out on each day's closing balance, two days later, when the day is final. A month is paid by the daily run of the 2nd of the next month (UTC)." |
| `/interest/runs` and the run page (D60) | Above the table and on the run page: "The daily run works out interest up to the last final day, two days before the day it runs. The run of the 2nd pays the month before." |

The figure of the example is K1 on Wednesday 9 December after the daily run: 0.20 for each day from 1 to 6 December and 1.20 for 7 December, with the deposit that was booked on its value date.

The "Daily interest" table of an interest posting (D61) and the Close account page (D54, D62) do not change.

---

## Acceptance (OD)

| ID | Behaviour |
| --- | --- |
| OD1 | In the activity of `/accounts/:id` and on `/transactions`, a deposit, a payout, a fill and an in-kind transfer whose `bookedAt` is the last instant of its outside date shows that date with "UTC" in the "Booked at" cell, and under it "End of the value date, 2026-12-08 13:00" ("trade date" for a fill, "settlement date" for a transfer). The examples above show the cells of their rows. |
| OD2 | Every other row shows `bookedAt` in local time: a deposit that was processed on its value date, or two days after it; the Reversal of a deposit that was booked on its value date; and a Transaction with none of the four details, whatever its time. |
| OD3 | The rows stay in the order of the server. Reverse and the closed period line of a row are as before. |
| OD4 | `/transactions/:id` shows "Booked at" with `bookedAt` in local time for a Transaction that is not booked on its outside date: a hand entry on an External account, a hand transfer between Custodial accounts, an interest posting and a Reversal. |
| OD5 | `/transactions/:id` of a Transaction booked on its outside date shows the outside date with "UTC" and the two sentences, with the date name and the record of its row in "Booked on its outside date": the deposit and the payout "the bank's line", the fill "the broker's fill", the transfer "the custodian's movement". The page asks no request it did not ask before. |
| OD6 | On a Custodial account a security leg with `restated` shows the line of D114. The page of F2 shows "Cost restated. Posted as 400.00." |
| OD7 | The sentence of D115 says "This trade" on a Transaction with `execution`, "This transfer" on one with `inKindTransfer`, "This reversal" on a `Reversal`, also the Reversal of a fill, and "This entry" on every other. The page of T1 says "This transfer changed the cost of 1 later sale." |
| OD8 | The page of a Custodial account whose `accruedInterest` is above 0 shows the note under the figure of D62. An account with no accrued interest, and an External account, show neither. |
| OD9 | `/interest/rates` shows the new sentence at the effective-from field. |
| OD10 | `/interest/runs` and the page of a run show the note. An Adviser still sees neither page (D60). |

---

## Customer Portal rows (PC2)

The rows of PC2 are C57 and C58, in the section "Outside date booking" of [customer-portal.md](../customer-portal/customer-portal.md#outside-date-booking). "Instants" there has one exception: the `bookedAt` of a Transaction booked on its outside date is shown as that date (C57). C29 gains the line of C58.

---

## Tests

Portal tests assert the test of "Booked on its outside date" for each of the four details, for the last instant and for an instant 1 second earlier, for a `Reversal` and for a Transaction with no detail; the cells of the examples in both tables; the "Booked at" line of the transaction page for each of the four flows and for an ordinary Transaction; that the transaction page asks no new request; the four subjects of the sentence about later sales; the restated line on a Custodial account; the note at the accrued interest, with and without accrued interest; the sentence of the Interest rates page; and the note of the Interest runs page and of a run. The Customer Portal tests assert the rows C57 and C58. The time zone of the tests is `Pacific/Auckland`.

Do not re-prove here what the server decides: when a record is late, which day is open, whether an entry fits, the instant, the restated cost, the day a run accrues through, or tenant isolation.

---

## Words

| Situation | Words |
| --- | --- |
| The cell, second line | End of the value date, 2026-12-08 13:00 |
| The transaction page, deposit and payout | The end of the value date: 2026-12-08 13:00. The platform booked this from the bank's line after that day had ended. |
| The transaction page, fill | The end of the trade date: 2026-12-08 13:00. The platform booked this from the broker's fill after that day had ended. |
| The transaction page, in-kind transfer | The end of the settlement date: 2026-12-08 13:00. The platform booked this from the custodian's movement after that day had ended. |
| Later sales, a fill | This trade changed the cost of 1 later sale. |
| Later sales, an in-kind transfer | This transfer changed the cost of 1 later sale. |
| Accrued interest of an account | The daily run adds each day two days later, when the day is final. Days are UTC days. |
| Interest rates | Rates are per year. Interest is worked out on each day's closing balance, two days later, when the day is final. A month is paid by the daily run of the 2nd of the next month (UTC). |
| Interest runs | The daily run works out interest up to the last final day, two days before the day it runs. The run of the 2nd pays the month before. |
| Customer Portal, interest | Counted up to 7 Dec. Each day is added two days later. |

---

## Points confirmed

Accepted as recommended on 2026-11-30. Each point states the decision, written into the sections above, and the alternative that was not taken.

1. **A short portal spec carries the rows.** Roadmap §10.3 says step 4 needs "rows in the two page contracts". Recommended: the rows are written here first, because both contracts are accepted and a row added there is a build contract at once. When this file is accepted, [adviser-portal-dashboard.md](adviser-portal-dashboard.md) gets a section that points here, as for steps 1 and 3, and [customer-portal.md](../customer-portal/customer-portal.md) gets its two rows. The file is in the Adviser Portal folder and carries the Customer Portal rows, as the valuation of a day does. Alternative: the rows straight into the two contracts, with no `review`.
2. **The portal reads the rule from the item, and no field is added.** Recommended: outside-date-booking R40 says that a `bookedAt` at the last instant of the outside date is the case, and the detail with that date is on the item for every caller. Roadmap LF11 (`bookingBasis`) stays not opened. Alternative: LF11 first, which is a server change and a Feature Spec.
3. **The test is to the millisecond.** Recommended: a browser drops the last four digits of `23:59:59.9999999`, so the portal compares with 1 millisecond before the next UTC day. A record that is processed in the last millisecond of its own outside date would pass the test with a platform time; its cell is still right, and its second sentence on the transaction page is not. That is one millisecond a day. Alternative: compare the text of `bookedAt`, which ties the portal to the number of digits the server writes.
4. **The day with "UTC", and the end of the day in local time.** Recommended: the day is the fact, so the cell shows it as the bank, the broker or the custodian gave it. The end of the day is shown in local time because every other row of the column is a local time: in New Zealand a row of 7 December UTC stands between rows of 8 December, and "2026-12-08 13:00" says why. It is how the Period close page and the Value on a day page show a UTC day. Alternative: the day alone; or the local time `12:59` with a mark.
5. **No "Received 8 Dec".** Roadmap PA5 asks for the day the record was received, "from the record of the flow". Recommended: not shown. The Transaction item has no such time (outside-date-booking R40). The four records hold it under four names, on four reads; an Adviser cannot read a statement line (D34); and a fill that waited `Pending` was received on time and booked late (outside-date-booking R15), so "received" would be wrong for it. The page says "after that day had ended", which is what a `bookedAt` on the outside date proves, and it keeps the link to the record. Alternatives: read the record on `/transactions/:id` when the caller may; work the day out in the portal, since a Transaction booked on its outside date was always posted on the next UTC day (outside-date-booking R6, R7, R10), which would turn false without notice if that rule changes; or a time on the item with LF11.
6. **The transaction page gets "Booked at" for every Transaction.** Recommended: the page shows no booked time today, so there is nowhere to put the day of PA5, and a page for one Transaction should show when it is booked. Alternative: the line only for a Transaction booked on its outside date.
7. **Both lists get the same cell, and no other page changes.** Recommended: the activity of the account and `/transactions` are the two places that print `bookedAt`. The Dashboard prints none. The pages of the flows' records show their own times and stay. Alternative: also a mark on the order page and the withdrawal page.
8. **The sentence about later sales names the flow; the restated line keeps its words.** Recommended: roadmap PA5 gives "This trade changed the cost of 1 later sale." for a fill; a transfer gets "This transfer", and a Reversal keeps "This reversal", also when a flow wrote it. The page does not say which Transaction restated a leg: the records are a SystemAdmin's read (backdated-entries R31). Alternative: "This entry" for everything.
9. **Three places for interest, and no table.** Recommended: the note sits at the only figure that is two days behind, the accrued interest of an account; the Interest rates page says when interest is worked out and paid, because it already says how; the Interest runs page says why the newest run is as of two days ago. Alternative: the note at the figure only.
10. **A Customer sees the day and nothing else (PC2).** Recommended: the date is the one on the Customer's own bank statement or contract note, and the lines under the row already name it. A Customer does not need "UTC", the end of the day or a sentence about the platform. Alternative: the Adviser's cell.
11. **A Customer gets one line at the interest earned so far.** Recommended: C29 shows the amount with no date, and it now lags two days, so a Customer who paid in yesterday sees no change. Roadmap PA6 names the Adviser Portal only; this row is one more than the step lists. Alternative: nothing in the Customer Portal for interest.
12. **The acceptance ids are `OD`, the Customer Portal rows are C57 and C58, and no glossary term is added.** Recommended: "Outside date", "Open day" and "Last final day" are glossary terms already. "Booked on its outside date" is explained in this file and is not a term of the domain. Alternative: a glossary term for it.

### Found while writing

- **The time is not 23:59 on the page.** Roadmap PA5 and outside-date-booking §9 say a portal shows 23:59. The portals convert to local time, so the cell reads `12:59` of the next day in New Zealand in summer and `11:59` in winter. Only a browser in UTC shows 23:59.
- **Every activity row of the Customer Portal prints the time of `bookedAt`.** Roadmap PC2 asks to check that no row does. The table has a "Booked at" column with the local date and time on every row, and the "Instants" section of the contract says so. C57 changes the cell of a row booked on its outside date only.
- **`/transactions/:id` shows no booked time today.** The lists do; the page of one Transaction does not.
- **D114 and D115 already show on a Custodial account.** The page does not read the custody mode, so a restated leg and the sentence appear there since outside-date-booking, and the sentence could appear on the Reversal of a fill since reverse-in-any-order. Only the words ("This entry") and the text of the contract ("On a Custodial account nothing changes") are behind.
- **No page has a daily table of accruals that are not paid yet.** Roadmap PA6 and outside-date-booking §9 name "the daily table". The "Daily interest" table of D61 lists the days of one posting, a whole month, and does not lag. Only the figure of D62 is two days behind.
- **A Transaction booked on its outside date was always posted on the next UTC day.** A late record is dated before today, and an open day is after the day before yesterday (outside-date-booking R6, R7, R10). The portal does not use this (point 5).
- **In a list in local time, the row of a UTC day stands between rows of the next local date.** That is the order of `bookedAt`. The second line of the cell gives the instant in local time.
- **A manual interest run through yesterday shows in the figure.** After it, "up to" is yesterday, and the note about the daily run still holds for the days that follow. Such a run also closes yesterday for late records of that Tenant (outside-date-booking, found while writing); no page says so.
- **The Close account page needs no change.** A closure accrues through yesterday when it is requested (interest-run R33), up to one day more than the figure shows, and the page already says the payout may be higher.
- **The Back Office prints the booked time of a step of the ledger check.** A step that was booked on its outside date shows the last minute of its day there. Not changed here.

---

## Still open

- The day a late record reached the platform, and why a late record was booked at the platform time (roadmap LF11; outside-date-booking R44).
- The open days of an Account on its page (roadmap LF11).
- A daily table of the accruals of an account that are not paid yet.
- The Back Office: the booked time of a step of the ledger check, and a note at "Run for a date" that a run through yesterday closes that day for late records.
- A mark on the Value on a day page that a flow can still book on yesterday.

---

## Changes to other docs

Made when this file was accepted (2026-11-30). Each doc was changed in place.

| Doc | Change |
| --- | --- |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | Routes: `/accounts/:id`, `/transactions` and `/transactions/:id` point here for "Booked at". D59, D60, D62: the sentence and the two notes. D115: the subject of the sentence. "Backdated entries on External accounts": the sentence "On a Custodial account nothing changes" goes. A section "Outside date booking" that points here. History row |
| [customer-portal.md](../customer-portal/customer-portal.md) | "Instants": the exception. C29: the line of C58. A section "Outside date booking" with C57 and C58. History row |
| [README.md](README.md) | The row of this file: accepted |
| [customer-portal/README.md](../customer-portal/README.md) | The paragraph about the rows in `review` goes: C57 and C58 are in customer-portal.md |
| [features/outside-date-booking.md](../features/outside-date-booking.md) | §9: the portal view is this file, and the time a portal shows is a local time. "Still open": the portal hint is this file |
| [features/interest-run.md](../features/interest-run.md) | §9: the rows D59, D60 and D62 as changed, and C29 |
| [features/backdated-entries.md](../features/backdated-entries.md) | §9: D115 names the flow, and D114 and D115 apply on a Custodial account |
| [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) | §10.2 PA5, PA6 and PC2, and §10.3 step 4: accepted |
| [docs/README.md](../README.md) | The roadmap row: step 4 of §10.3 accepted |
