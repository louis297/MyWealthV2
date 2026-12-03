---
title: Adviser Portal — Period close
status: accepted
phase: 2
language: en
created: 2026-11-30
updated: 2026-12-03
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal.md
  - adviser-portal-dashboard.md
  - adviser-portal-fees.md
  - adviser-portal-nav-groups.md
  - ../roadmaps/ledger-replay-roadmap.md
  - ../features/period-close.md
  - ../features/tenants.md
  - ../features/posting.md
  - ../features/custody-modes.md
  - ../features/backdated-entries.md
  - ../features/reverse-in-any-order.md
  - ../features/transaction-source.md
  - ../features/trade-settlement.md
  - ../features/orders.md
  - ../features/bff-adviser-portal.md
  - ../fixes/utc-instants.md
  - ../api-design.md
  - ../glossary.md
---

# Adviser Portal — Period close

Portal cut for period close. It is step 1 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.3: the rows **PA1** (a close date page), **PA2** (the closed period on entry and on reverse) and **PA3** (the hold reason `PeriodClosed`) of its §10.2. It consumes [features/period-close.md](../features/period-close.md) (accepted and landed 2026-11-30). Backend contracts live in that Feature Spec. This file owns the route, the page scope, the field bindings and the acceptance in the Adviser Portal.

Today a TenantAdmin can change the close date only by calling the routes by hand, and nobody sees the date before a request is refused. An entry dated in the closed period and a reverse of a closed Transaction show the sentence of their 400 after the click. A broken fill held with `PeriodClosed` shows the raw value.

This cut needs **no server change**: no route, field, permission, problem code or BFF prefix. So it is a portal spec and not a Feature Spec (point 1).

**Status is `accepted`** (2026-11-30). It is the build contract of this cut. The twelve points of "Points confirmed" were accepted as recommended, and the changes of "Changes to other docs" are made. Landed 2026-11-30.

Notes from landing:

- The page is `src/AdviserPortal/src/features/periodClose/PeriodClosePage.tsx`; the two routes are in `periodCloseApi.ts` next to it (tag `CloseDateChange`; a change invalidates it and `Tenant`). `canManagePeriodClose` is in `features/session/roles.ts`. "Remove the close date" reuses the note dialog of the bank receipts (`features/statementLines/NoteDialog.tsx`), which gained a `label` for "Why".
- `closedPeriod.ts` holds the rules of "Dates and times": `opensAt`, `opensAtText`, `changeKind`, `localInputValue` (the `min`, built from the instant), `bookedAtRefusal`, `splitBookedAtErrors` and `isBookedInClosedPeriod`. `useClosedThrough(fresh)` reads the Tenant item again with `refetchOnMountOrArgChange` when `fresh`; the shell's `RequireSession` uses the same cache entry, so its copy follows. The two lists call it with `fresh` false.
- `BookedAtInput.tsx` is the "Booked at" input of the three forms on an External account. The transaction form is an HTML form, so the browser checks the `min` before the submit handler: the input takes the `invalid` event of a value in the closed period, keeps the browser's bubble away and shows the message of CL11, as the transfer and convert forms do at Review.
- `ListReverseAction` in `features/transactions/ReverseTransactionButton.tsx` is the Reverse cell of `/transactions` and of the account activity. The account activity still hides it while the account is closing.
- `Tenant.closedThrough` is optional in `shared/types/tenant.ts`, so that the fixtures written before it stay valid; a missing value reads as no close date.
- Tests: `features/periodClose/PeriodClosePage.test.tsx` (CL2–CL9, CL15), `closedPeriod.test.ts`, `BookedAtBound.test.tsx` (CL10, CL11, CL15 on each form), `ClosedReverse.test.tsx` (CL12, CL13, CL15 on each page), the nav and route cases in `ShellLayout.test.tsx` and `router.test.tsx` (CL1), and the `PeriodClosed` cases in `tradeSettlements/TradeSettlements.test.tsx` (CL14).

Backend prerequisites (landed):

- `closedThrough` on the Tenant item of `GET /tenants/by-code/{code}`, for a TenantAdmin and an Adviser of the Tenant (period-close R29). The shell already loads that item.
- `POST /period-close/changes` and `GET /period-close/changes`, policy `period-close.manage`, TenantAdmin only (period-close R1, R8, R30).
- The 400 of a hand entry dated in the closed period, under `errors.BookedAt`, and the 400 of a reverse of a Transaction booked there, under the empty key (period-close R14, R20, R34).
- `break.holdReason` `PeriodClosed` on the fill item (period-close R22).
- The BFF prefix `/period-close` ([bff-adviser-portal.md](../features/bff-adviser-portal.md) §8.3).
- Since [closed-day-valuations](../features/closed-day-valuations.md) (accepted 2026-11-30): a reopening to before the stored-through date, the latest `valuedThrough` of the Tenant's External accounts, or to `null` while there is one, → 400 `errors.ClosedThrough` (its R15, R25). The page shows the message under the date, as every 400 with that key (CL7). Since [adviser-portal-closed-day-valuations](adviser-portal-closed-day-valuations.md) (accepted 2026-12-01) the page also works out the stored-through date from `GET /accounts?custodyMode=External` and names the floor before the click (SD9–SD16).

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- A Period close page (`/period-close`): the close date now, a form to close through a date or to move the date back, an action to remove the date, and the list of changes. TenantAdmin.
- The closed period on the entry forms of an External account: a hint under "Booked at", a lower bound on the input, and a check before the request is sent. TenantAdmin and Adviser.
- Reverse is not offered for a Transaction booked in the closed period, and `/transactions/:id` says why. TenantAdmin and Adviser.
- The label of the hold reason `PeriodClosed` in the fills table of `/orders/:id`. TenantAdmin and Adviser.

**Out**

- Any server change. The Transaction item gets no `closed` and no `reversible` field (roadmap LF11); the portal compares two values it already has (period-close R31).
- Reading the ledger check on this page. The check is a page of its own, [adviser-portal-ledger-check](adviser-portal-ledger-check.md), linked from the sentence under the form.
- A page for an Adviser. The records are `period-close.manage` only; an Adviser sees the date on the entry forms and on a Transaction.
- A page for one change. `GET /period-close/changes/{id}` is not called; the list shows every field.
- Which tax years are closed, and a closed day on a valuation or a report (roadmap LF1, LF2).
- Trying a held broken fill again after a reopening (roadmap LF5).
- Review of a close or a reopening by a second person (roadmap LF6).
- A close on a schedule. A person closes (period-close §2 Out).
- The forms of a Custodial account. They have no "Booked at" input ([adviser-portal-dashboard](adviser-portal-dashboard.md) D19), and nothing changes there.
- Back Office (roadmap PB3) and Customer Portal pages.

---

## Routes

| Route | Who | Purpose |
| --- | --- | --- |
| `/period-close` | TenantAdmin | The close date, the change form and the list of changes. Adviser → `/forbidden`. |

Nav: a **Period close** item, visible to a TenantAdmin only. Its place is the group "Ledger" of [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md).

No other route is added. The entry forms, the transaction pages and the order page keep their routes.

---

## Session

Unchanged. BFF cookie. Missing / dead session → authorize flow. Wrong role → `/forbidden`.

---

## Dates and times

The close date is a UTC date, and "Booked at" is typed in browser local time. The page keeps the two apart:

| Value | Shown as | Example |
| --- | --- | --- |
| A close date (`closedThrough`, `closedThroughBefore`, `closedThroughAfter`) | The date as it is, with "UTC". Not converted to local time | `2026-03-31 UTC` |
| The **first open instant**: 00:00 UTC of the day after the close date, the first `bookedAt` the server accepts (period-close R5, `ClosedPeriod.OpensAt`) | Browser local time, `yyyy-MM-dd HH:mm` (`formatInstant`) | `2026-04-01 13:00` in New Zealand |
| The last final day: the UTC date of the browser clock minus 2 days (period-close R7; `lastFinalDay` in `shared/time/days.ts`) | The date as it is | `2026-04-08` on 10 April 2026 |
| `changedAt` of a change | Browser local time, `yyyy-MM-dd HH:mm` | `2026-04-20 14:14` |

A Transaction is **booked in the closed period** when the Tenant has a close date and the item's `bookedAt` is before the first open instant. The portal works this out itself, from the item and the Tenant item (period-close R31).

The server decides every case. The browser clock and a Tenant item that is a few minutes old can be wrong, so a 400 of period-close R34 is still shown as it is today.

The examples below use the close date `2026-03-31` and a browser in New Zealand, as the portal tests do (`TZ=Pacific/Auckland`).

---

## Field bindings

### The Tenant item

`closedThrough` (`yyyy-MM-dd` or `null`) is read from the Tenant item the shell loads with `GET /tenants/by-code/{code}`. The Period close page, the three entry forms and `/transactions/:id` read the item again when they open. `/transactions` and the activity of `/accounts/:id` use the copy the shell holds. After an accepted change the page reads the item again, so every other page of the same browser has the new date.

### The close date now

| Tenant item | The page shows |
| --- | --- |
| `closedThrough` `null` | "No period is closed." |
| `closedThrough` a date | "Closed through 2026-03-31 UTC." and "No transaction can be entered or reversed with a booked time before 2026-04-01 13:00." |

Under it, for a firm with at least one External account, the line of the stored days of External accounts: none stored yet, stored through a day before the close date, or stored through the close date ([adviser-portal-closed-day-valuations](adviser-portal-closed-day-valuations.md), "The Period close page: the stored days", SD10).

### Change form (`POST /period-close/changes`)

| Field | Binding | Rules shown in the form |
| --- | --- | --- |
| Close through | `closedThrough`, a date input | Required. The latest date offered is the last final day. Not the current close date. Not earlier than the stored-through date, which is also the input's `min` (SD11). |
| Note | `note` | Up to 200 characters after the trim. Optional on a close, required on a reopening. A blank note is sent as `null`. |

The page works out the kind from the current close date and the date typed (period-close R8):

| Typed date | Kind | The form shows |
| --- | --- | --- |
| Later than the current close date, or there is none | A close | Under the date: "Closes everything booked before 2026-04-01 13:00." The note is labelled "Note (optional)". |
| Earlier than the current close date | A reopening | Under the date: "Moves the close date back. Transactions booked from 2026-03-01 13:00 on can be entered and reversed again." The note is labelled "Why (required)". |

Help text under the date: "Dates are UTC days. The latest day you can close is 2026-04-08: a day can be closed two days after it ends. To close a New Zealand tax year, close through its 31 March." Under the form: "Closing does not check the ledger. Run the ledger check first: a holding with a fault in a closed period cannot be corrected until the close date is moved back." "Run the ledger check" is a link to `/ledger-check` ([adviser-portal-ledger-check](adviser-portal-ledger-check.md) LC16). The page reads no check.

For a firm with at least one External account the help under the form starts with "A close can be undone until the valuation run has stored its days, which it does once a day at 13:00 UTC.", and the Review of a close ends with the sentence about the next valuation run (SD13).

The page checks these rules before Review, and still shows any server `errors` at the same fields.

Review, for a close: "Close through 2026-03-31 UTC. No transaction can then be entered or reversed with a booked time before 2026-04-01 13:00. The change is recorded with your name." For a reopening: "Move the close date back from 2026-03-31 UTC to 2026-02-28 UTC. Transactions booked from 2026-03-01 13:00 on can be entered and reversed again. The change is recorded with your name and your note."

Confirm posts `{ closedThrough, note }`. The body has no `tenantId`, and the request has no `Idempotency-Key` (period-close R12). Confirm is disabled while the request is in flight.

### Remove the close date

A "Remove the close date" action, shown only when the Tenant has a close date and no day of an External account is stored (SD12). It opens a dialog: "Remove the close date? Every period is open again: a transaction of any date can be entered and reversed. The change is recorded with your name and your note." with a required "Why" input. Confirm posts `{ "closedThrough": null, "note": "<the note>" }`.

### Changes list (`GET /period-close/changes?page=&pageSize=20`)

Rows in the order the server gives, the newest first. A pager when there is more than one page.

| Column | Source |
| --- | --- |
| Changed | `changedAt`, in local time |
| Change | `kind`: `Close` "Close", `Reopen` "Reopening" |
| From | `closedThroughBefore` with "UTC", or "None" |
| To | `closedThroughAfter` with "UTC", or "None" |
| Note | `note`, or "—" |
| By | `changedBy.name` |

### "Booked at" on the entry forms

The forms with a "Booked at" input: `/accounts/:id/transactions/new` (every type, the dividend and the interest forms too), `/accounts/:id/transfer` and `/accounts/:id/convert`, on an External account (D19). With no close date nothing changes.

| Item | Binding |
| --- | --- |
| Hint under the input | "Closed through 2026-03-31 UTC. Use 2026-04-01 13:00 or later." |
| Lower bound | The input's `min` is the first open instant in local time (`2026-04-01T13:00`) |
| Check before sending | A value before the first open instant shows the message of the table below at the input, and no request is sent |
| A 400 with `errors.BookedAt` | Shown under the input (period-close R14). The Tenant item is read again, so the hint follows the new date |

### Reverse

Reverse is offered only when [adviser-portal-dashboard](adviser-portal-dashboard.md) D27 offers it **and** the Transaction is not booked in the closed period. It holds on `/transactions`, `/transactions/:id` and the activity of `/accounts/:id`, on both custody modes (period-close R20).

| Page | When D27 would offer Reverse and the Transaction is booked in the closed period |
| --- | --- |
| `/transactions/:id` | In place of the button: "Booked in a period that is closed through 2026-03-31 UTC, so it cannot be reversed. Enter the correction as a new transaction." A TenantAdmin also sees a link "Period close" to `/period-close`. |
| `/transactions`, activity of `/accounts/:id` | In place of the button: "Closed period" in muted text. |

A Transaction that D27 would not offer Reverse for shows nothing new. A 400 from a reverse still shows its sentence (D27).

### Hold reason of a broken fill

The fills table of `/orders/:id` (D77) gains one label: `PeriodClosed` "The trade is in a closed period". The line reads "Could not be reversed: The trade is in a closed period". For a TenantAdmin the sentence of D77 follows as for every other reason, with one more sentence for this reason: "Moving the close date back does not reverse this trade." (period-close R22).

---

## Acceptance (CL)

| ID | Behaviour |
| --- | --- |
| CL1 | A TenantAdmin sees "Period close" in the nav, in the group "Ledger" ([adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) NG1). An Adviser does not, and `/period-close` renders `/forbidden` for an Adviser. |
| CL2 | `/period-close` shows the close date now from the Tenant item: "No period is closed." for `null`; for a date, "Closed through 2026-03-31 UTC." with the sentence that names the first open instant in local time. Under it the line of the stored days of External accounts (SD10). |
| CL3 | The change form has a date input whose latest date is the last final day and whose earliest date is the stored-through date, when there is one (SD11), and a note. Under the date it shows the line of a close or of a reopening, worked out from the current close date and the typed date, and the note label follows the kind. |
| CL4 | The form does not open Review while the date is missing, later than the last final day, earlier than the stored-through date (SD11) or equal to the current close date, while a reopening has no note, or while the note is longer than 200 characters. Each case shows its message at its field. |
| CL5 | Review shows the sentence of a close or of a reopening, and for a firm with an External account the Review of a close ends with the sentence about the valuation run (SD13). Confirm sends `POST /period-close/changes` with `{ closedThrough, note }`, a blank note as `null`, no `tenantId` and no `Idempotency-Key`. Confirm is disabled while the request is in flight. |
| CL6 | On 201 the page reads the Tenant item again, reloads the list from its first page, clears the form and shows "Closed through 2026-03-31 UTC." or "The close date is now 2026-02-28 UTC." The close date line of CL2 shows the new date. |
| CL7 | A 400 with `errors.ClosedThrough` is shown under the date and one with `errors.Note` under the note; the form stays as typed. A 403 shows "Only a firm administrator can change the close date." |
| CL8 | "Remove the close date" is shown only when the Tenant has a close date and there is no stored-through date (SD12). Its dialog needs a note. Confirm sends `{ "closedThrough": null, "note" }`. On 201 the page behaves as CL6 and shows "The close date was removed." |
| CL9 | The list shows `GET /period-close/changes` with the columns above, the newest first, 20 to a page. A Tenant with no change shows "The close date has never been changed." |
| CL10 | On an External account of a Tenant with a close date, the "Booked at" input of the transaction form, the transfer form and the convert form shows the hint and has the first open instant as its `min`. With no close date, and on a Custodial account, the forms are as before. |
| CL11 | A "Booked at" before the first open instant shows its message at the input and sends no request: `2026-04-01 12:59` is refused and `2026-04-01 13:00` is sent as `2026-04-01T00:00:00Z`. A 400 with `errors.BookedAt` is shown under the input. |
| CL12 | Reverse is not offered on `/transactions`, `/transactions/:id` and the activity of `/accounts/:id` for a Transaction booked in the closed period: with the close date 31 March, one booked at `2026-03-31T23:59:59Z` has no button and one booked at `2026-04-01T00:00:00Z` has it. With no close date D27 decides alone. |
| CL13 | Where D27 would offer Reverse and the Transaction is booked in the closed period, `/transactions/:id` shows the sentence that names the close date, with the link to `/period-close` for a TenantAdmin only; the two lists show "Closed period". |
| CL14 | The fills table of `/orders/:id` shows a `NotApplied` break with the hold reason `PeriodClosed` as "Could not be reversed: The trade is in a closed period", and a TenantAdmin also sees "Moving the close date back does not reverse this trade." |
| CL15 | The Period close page, the three entry forms and `/transactions/:id` read the Tenant item again when they open. Every call goes through the BFF `/api` prefix. |

---

## Tests

Portal tests assert the nav and route role gates; the close date line for `null` and for a date; the kind and its lines from a fixed current date and typed date; each check of CL4 with a fixed clock; the bodies sent by a close, a reopening and a removal; that the Tenant item is read again after a change; the list columns and the empty list; the hint, the `min` and the two instants of CL11 on each of the three forms; the two instants of CL12 on each of the three pages; the sentence and the link of CL13 by role; and the label of CL14. The time zone of the tests is `Pacific/Auckland`.

Do not re-prove here what the server decides: the last final day, the kind of a change, the lock on the Tenant row, the refusals of an entry and of a reverse, or tenant isolation.

---

## Messages

| Situation | Message |
| --- | --- |
| No close date | No period is closed. |
| No changes | The close date has never been changed. |
| Date missing | Choose a date. |
| Later than the last final day | Choose 2026-04-08 or earlier. A day can be closed two days after it ends (UTC). |
| The same date as now | The period is already closed through 2026-03-31. |
| A reopening without a note | Say why the close date moves back. |
| Note too long | The note can have at most 200 characters. |
| A close accepted | Closed through 2026-03-31 UTC. |
| A reopening accepted | The close date is now 2026-02-28 UTC. |
| The date removed | The close date was removed. |
| 403 on a change | Only a firm administrator can change the close date. |
| "Booked at" in the closed period (form check) | Booked at must be 2026-04-01 13:00 or later. The period is closed through 2026-03-31 UTC. |

The messages of the stored days of External accounts are in [adviser-portal-closed-day-valuations](adviser-portal-closed-day-valuations.md), "Messages".

---

## Points confirmed

Accepted 2026-11-30 as recommended. Each point states the choice, written into the sections above, and the alternative that was not taken.

1. **A portal spec, not a Feature Spec.** Recommended: the cut changes no route, field, permission or table, and [features/README.md](../features/README.md) says the Adviser Portal is not a backend slice. A file of its own, as the fees and the portfolios pages have, could stay in `review` until it was confirmed; rows added to the accepted page contract would have been a build contract at once. Alternative: write the rows straight into [adviser-portal-dashboard.md](adviser-portal-dashboard.md) as `D116` and on, as roadmap §10.2 words it.
2. **The page is for a TenantAdmin only.** Recommended: the change and the records are `period-close.manage`, so an Adviser gets a 403 from both. An Adviser reads the date where it matters, on the entry forms and on a Transaction (period-close story 6). Alternative: a read-only page for an Adviser that shows the date and no list.
3. **One form for a close and a reopening, and a separate action to remove the date.** Recommended: the server has one command and the kind follows from the direction (period-close R8); the form says which kind it is before Review. Removing the date opens everything, so it is its own action with its own dialog. Alternative: two forms, "Close" and "Move back".
4. **A Review step before the request.** Recommended: a close stops every Adviser of the firm from entering into the period, and the transfer and convert forms already use Review. Alternative: post from the form.
5. **A close date is shown as a UTC date, and the first open instant in local time.** Recommended: the fees and interest pages show a UTC date as it is, with "UTC", and "Booked at" is typed in local time, so the hint must name a local time. This refines roadmap PA2, which says "Closed through 31 Mar 2026" and "the date picker starts the day after": in New Zealand the first open instant is 13:00 on 1 April, and in a zone west of UTC it is on 31 March. Alternative: show everything in UTC and leave the person to convert.
6. **The entry forms check "Booked at" themselves.** Recommended: the hint, the `min` and a check before sending, so that a person is not refused after a full form. The server is still the judge. Alternative: the hint only, and the 400 of period-close R14 as today.
7. **Reverse is not offered, with a sentence on the transaction page and two words in the lists.** Recommended: it is how D27 treats every other Transaction that cannot be reversed, and the sentence tells the person what to do instead. Alternative: a disabled button with a tooltip.
8. **The portal works out "booked in the closed period" itself.** Recommended: period-close R31 says a client compares `bookedAt` with `closedThrough`; one comparison, with no server field. Roadmap LF11 stays not opened. Alternative: open LF11 first and read a `closed` field.
9. **The Tenant item is read again when a page that uses the date opens.** Recommended: the shell loads the item once at sign-in, so an Adviser who stays signed in would not see a close made by the TenantAdmin. One small `GET` per page open. The two lists use the copy the shell holds; a click on a stale Reverse button gets the 400. Alternative: read it at sign-in only.
10. **One help sentence about the ledger check.** Recommended: a TenantAdmin cannot read the ledger check, and a fault in a closed period is locked in until a reopening (period-close R27). The sentence says so until PA7 gives the read. Alternative: say nothing on the page. Since [adviser-portal-ledger-check](adviser-portal-ledger-check.md) (accepted 2026-11-30) the sentence links to the Ledger check page and no longer names the platform team (its LC16).
11. **The label of `PeriodClosed`, and one more sentence for a TenantAdmin.** Recommended: "The trade is in a closed period", and "Moving the close date back does not reverse this trade.", because a held break is not tried again (period-close R22). Alternative: the label alone.
12. **The nav item sits in the group "Ledger" of [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md), the acceptance ids are `CL`, and no glossary term is added.** Recommended: the date bounds what can be entered and reversed in the ledger, so the item sits with the other work on the ledger. "Close date", "Closed period", "Period close" and "Last final day" are glossary terms already; "first open instant" is a phrase of this file for `ClosedPeriod.OpensAt`. Alternative: the item at the end of the TenantAdmin items; a glossary term "First open instant".

### Found while writing

- **The local day of the first open instant is not always the day after the close date.** East of UTC it is the day after, at a time of day that changes with daylight saving (13:00 in New Zealand in summer, 12:00 in winter). West of UTC it is the close date itself. So the hint and the `min` are built from the instant and never from a date.
- **"Booked at" has no seconds.** The input works in minutes, so the check of the form is exact: 12:59 local is 23:59 UTC and is closed, 13:00 is the first open instant.
- **The shell holds one copy of the Tenant item for the whole session.** The custody mode choice of D21 reads the same copy. Reading it again on a page open (point 9) also makes that choice follow a change sooner; D21 itself does not change.
- **An Adviser cannot see who closed, or why.** The records are a TenantAdmin's read. The sentence on `/transactions/:id` names the date only.
- **The convert form of an External account sends no quote** (D23), so the 400 of the quote route (period-close R14) is never met by this portal: a Custodial account has no "Booked at".
- **The portal has no label for a new hold reason until a cut like this one adds it.** `/orders/:id` prints the raw value for a reason it does not know, so `PeriodClosed` shows as "Could not be reversed: PeriodClosed" today.

---

## Still open

- The ledger check and the ledger replay records for a TenantAdmin (roadmap LF4, PA7): [adviser-portal-ledger-check](adviser-portal-ledger-check.md) (accepted 2026-11-30). The help sentence of point 10 links to that page.
- A list of the tax years a close date closes (roadmap LF2). The tax year form of the Customer page marks a closed tax year ([adviser-portal-closed-tax-year](adviser-portal-closed-tax-year.md)); a list on this page stays open.
- A closed mark on a Transaction that D27 would not let a person reverse anyway.
- The "Try again" action on a break held with `PeriodClosed` (roadmap PA13; [broken-trade-retry](../features/broken-trade-retry.md)). The route can be called through the BFF already. The sentence of CL14 stays true until then: a reopening does not reverse the trade by itself.
- A sentence before a close that a closed day keeps the prices and the rates it was closed with, and that a figure with no price or rate then stays so until a reopening (roadmap PA12; [closed-day-market-data](../features/closed-day-market-data.md) R14).

---

## Changes to other docs

Made when this file was accepted (2026-11-30). Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | Routes: the row `/period-close`, pointing here. D13 and D27: Reverse is also not offered for a Transaction booked in the closed period (CL12, CL13). D19: the hint and the lower bound of "Booked at" on an External account (CL10, CL11). D77: the label of `PeriodClosed` (CL14). A section "Period close" that points here. History row |
| [README.md](README.md) | The row of this file: accepted |
| [features/period-close.md](../features/period-close.md) | §9 and "Still open": the page, the hint and the Reverse button are this file |
| [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) | §10.2 PA1 to PA3 and §10.3 step 1: accepted. PA2: the hint names the first open instant in local time |
| [docs/README.md](../README.md) | The roadmap row: step 1 of §10.3 accepted |

---

## History

What changed in this file after it was accepted. Each row is a section above. The text of each change is in git (`git log -p -- docs/adviser-portal/adviser-portal-period-close.md`).

| Date | With | Section |
| --- | --- | --- |
| 2026-12-03 | [adviser-portal-nav-groups](adviser-portal-nav-groups.md) | Routes, CL1, point 12: the place of the nav item |
