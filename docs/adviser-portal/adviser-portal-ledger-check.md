---
title: Adviser Portal — Ledger check
status: accepted
language: en
created: 2026-11-30
updated: 2026-12-27
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal.md
  - adviser-portal-dashboard.md
  - adviser-portal-period-close.md
  - adviser-portal-nav-groups.md
  - ../backoffice/back-office-ledger.md
  - ../roadmaps/ledger-replay-roadmap.md
  - ../features/tenant-admin-ledger-reads.md
  - ../features/ledger-check.md
  - ../features/ledger-replay.md
  - ../features/backdated-entries.md
  - ../features/reverse-in-any-order.md
  - ../features/period-close.md
  - ../features/closed-day-valuations.md
  - adviser-portal-closed-day-valuations.md
  - ../features/tenants.md
  - ../features/bff-adviser-portal.md
  - ../fixes/utc-instants.md
  - ../api-design.md
  - ../glossary.md
  - adviser-portal-page-structure.md
---

# Adviser Portal — Ledger check

Portal cut for the ledger check and the ledger replay records of a firm. It is the page half of step 6 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.3: the row **PA7** ("Ledger health") of its §10.2. It consumes [features/tenant-admin-ledger-reads.md](../features/tenant-admin-ledger-reads.md) (roadmap LF4), which gives a TenantAdmin the three reads, and through it [features/ledger-check.md](../features/ledger-check.md) and [features/ledger-replay.md](../features/ledger-replay.md). Backend contracts live in those Feature Specs. This file owns the routes, the page scope, the field bindings and the acceptance in the Adviser Portal.

Today a TenantAdmin closes a period without a look at the ledger: the Period close page says "ask the platform team to run the ledger check first". A fault that sits in a closed period cannot be corrected until the close date moves back, and the date cannot always move back. A TenantAdmin also sees "Cost restated" on a Transaction and cannot read the record behind it.

This cut needs **one server change, and it is not in this file**: the reads of tenant-admin-ledger-reads, with its BFF prefix. This file adds no route, field, permission or problem code of its own. So it is a portal spec and not a Feature Spec (roadmap §10.3).

**Status is `accepted`** (2026-11-30). It is the build contract of this cut. The thirteen points of "Points confirmed" were accepted as recommended, and the changes of "Changes to other docs" are made. It was built after tenant-admin-ledger-reads landed. Landed 2026-12-01.

Notes from landing:

- The pages are in `src/AdviserPortal/src/features/ledgerCheck/`: `LedgerCheckPage.tsx`, `LedgerReplaysPage.tsx` and `LedgerReplayPage.tsx`. The three reads are in `ledgerApi.ts` next to them; the check has `keepUnusedDataFor: 0` and every page open asks it again (`refetchOnMountOrArgChange`), so no answer is reused (LC3). The list path is built by `ledgerReplaysPath`, which never adds `tenantId`. The words, the labels, the sentences and the counts of "Before you close" are in `ledgerText.ts`. `canReadLedgerCheck` is in `features/session/roles.ts`.
- LC2: the page reads the Tenant item with `useGetTenantByCodeQuery` and `refetchOnMountOrArgChange`, and asks the check only when that read is done, with the `id` it answered. It does not use `useClosedThrough`, which falls back to the item the shell holds while the read runs.
- The closed period uses `isBookedInClosedPeriod` of `features/periodClose/closedPeriod.ts`; the UTC day of a step is `utcDay` in `ledgerText.ts`. A fault on a Custodial account is counted in "Before you close" like any other; its sentence says to report it.
- "Before you close" uses the singular for one fault or one cash step ("1 fault is in the open period. Correct it …"), and the plural of the Messages table otherwise.
- The label of a step's `type` is the type as it is, which is what the transactions list shows for a Transaction with no corporate action and no dividend.
- With an `accountId` scope the page names the Account from the first listed holding or Account; when nothing is listed it says "One account only". With a filter and no record, the records page says "Records of this filter".
- Tests: `LedgerCheckPage.test.tsx` (LC2–LC5, LC7, LC11, LC12, LC18), `LedgerCheckGuidance.test.tsx` (LC6, LC8–LC10), `LedgerReplaysPage.test.tsx` (LC13, LC14), `LedgerReplayPage.test.tsx` (LC15), with the examples of ledger-check and ledger-replay §1.1 in `ledgerFixtures.ts`; the nav and route cases in `ShellLayout.test.tsx` and `router.test.tsx` (LC1); LC16 in `PeriodClosePage.test.tsx`; LC17 in `TransactionDetailPage.test.tsx`.
- Found while landing: `router.test.tsx` "sends an Adviser on /advisers to /forbidden" fails now and then on a full run, and a jsdom `requestAnimationFrame` error is reported from another file now and then. Both happen on the commit before this cut too; neither is touched here. The second was fixed on 2026-12-26 (`src/test/timers.ts`).

Backend prerequisites:

- **Landed 2026-12-01:** `GET /tenants/{tenantId}/ledger-check` for a TenantAdmin of the Tenant, with the optional query `accountId` (tenant-admin-ledger-reads R6–R8; ledger-check R24, R25). `GET /ledger-replays` with no `tenantId`, the filters `accountId` and `instrumentId` and paging, and `GET /ledger-replays/{id}` (tenant-admin-ledger-reads R9–R11; ledger-replay R37, R38). The BFF prefix `/ledger-replays` (tenant-admin-ledger-reads R16).
- Landed: `id` and `closedThrough` on the Tenant item of `GET /tenants/by-code/{code}` (period-close R29). The shell already loads that item.
- Landed: `security[].restated` and `ledgerReplay` on the Transaction item, and `accountId` and `instrumentId` on each of its security legs (backdated-entries R31, leg-accounts §8.1).
- A TenantAdmin gets 403 on `POST /ledger-replays` (tenant-admin-ledger-reads R12). No page of this cut calls it.

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- A Ledger check page (`/ledger-check`): the holdings whose cost differs or whose walk has a fault, each with every step of its walk, and the Accounts whose cash was below 0 at a step. For each, what the firm does about it, and whether it sits in the closed period or would sit in the next one. TenantAdmin.
- A Ledger replays page (`/ledger-replays`): the records of the firm, newest first, 20 to a page. TenantAdmin.
- A page for one record (`/ledger-replays/:id`) with its restated legs. TenantAdmin.
- On the Period close page: a link to the Ledger check in place of the sentence that names the platform team.
- On `/transactions/:id`: a link from a restated leg to the records of its holding, for a TenantAdmin.

**Out**

- A Repair action. A ledger repair is a SystemAdmin's (tenant-admin-ledger-reads R12); the page says who repairs.
- Reading the check inside the Period close page, at Review or anywhere else. A close reads no ledger (period-close R10; point 8).
- A page for an Adviser. Both reads are a TenantAdmin's (tenant-admin-ledger-reads R1).
- A stored result: a count in the nav, a mark on the Dashboard, the time of the last check. Nothing is stored (tenant-admin-ledger-reads R15).
- Correcting a fault from the page. The page links to the Transaction and to the Account; the reverse and the entry forms are where they are.
- A picker for the Account or the Instrument of a filter. A filter is reached by a link.
- The earliest date a reopening can choose, and the days already stored for an External account. The Period close page names the stored-through date; this page does not ([adviser-portal-closed-day-valuations](adviser-portal-closed-day-valuations.md), point 15).
- A link from a refused entry to the check. The 400 of a holding with a fault shows its sentence as today (backdated-entries R17).
- Back Office and Customer Portal pages. The Back Office pages of [back-office-ledger](../backoffice/back-office-ledger.md) do not change.

---

## Routes

| Route | Who | Purpose |
| --- | --- | --- |
| `/ledger-check` | TenantAdmin | The tab **Check** of the page "Ledger check" ([adviser-portal-page-structure.md](adviser-portal-page-structure.md) PS29): the ledger check of the firm. Optional query `accountId`. Adviser → `/forbidden`. |
| `/ledger-replays` | TenantAdmin | The tab **Replay records** of the same page (PS29): the ledger replay records of the firm. Optional queries `accountId`, `instrumentId`, `page`. Adviser → `/forbidden`. |
| `/ledger-replays/:id` | TenantAdmin | One record with its restated legs. Adviser → `/forbidden`. |

Nav: a **Ledger check** item, visible to a TenantAdmin only. Its place is the group "Ledger" of [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md). The records have no nav item; they are reached from the Ledger check page, and on them "Ledger check" is the current item (NG6).

No other route is added. `/period-close` and `/transactions/:id` keep their routes.

---

## Session

Unchanged. BFF cookie. Missing / dead session → authorize flow. Wrong role → `/forbidden`.

---

## Numbers, dates and times

| Value | Shown as | Example |
| --- | --- | --- |
| An instant (`ledgerReadAt`, `bookedAt`, `replayedAt`) | Browser local time, `yyyy-MM-dd HH:mm` (`formatInstant`), as every instant of this portal | `2026-06-01 13:00` in New Zealand for `2026-06-01T01:00:00Z` |
| A close date (`closedThrough`) | The date as it is, with "UTC". Not converted to local time | `2026-03-31 UTC` |
| The **UTC day** of a step: the UTC date of its `bookedAt` | The date as it is, with "UTC" | `2026-06-01 UTC` |
| A quantity | `formatAmount`: grouped, up to 8 decimal places, no trailing zeros | `230` |
| A cost | `formatMoney` with at least 2 decimal places and the quote currency of the Instrument (`instrument.quoteCurrency`, or `costCurrency` on a record). A third and a fourth place are shown when they are not 0 | `1,581.25 USD`, `2,577.1429 USD` |
| A cash amount or balance | `formatMoney` with at least 2 decimal places and the currency of the Account | `-400.00 USD` |
| A figure pair (`legs`, `projection`, `walk`, `projectionBefore`) | Quantity, a slash, cost | `230 / 1,581.25 USD` |
| A cost that is `null` | "Not known" | `30 / Not known` |
| An Account | Its name, a link to `/accounts/:id`, with its custody mode under it | `E2`, `External` |
| A Transaction | A link "Open" to `/transactions/:id` | |

A step is **booked in the closed period** when the Tenant has a close date and the step's `bookedAt` is before the first open instant, 00:00 UTC of the day after the close date. It is the rule and the function of [adviser-portal-period-close](adviser-portal-period-close.md), "Dates and times" (`isBookedInClosedPeriod`). The portal works it out from the Tenant item; the check says nothing about the close date (period-close R28).

A step that is not booked in the closed period would be in it after a close through its UTC day or a later day. The page names that day, so that a person who is about to close knows which close reaches the step.

The examples below are the holdings of ledger-check §1.1 and ledger-replay §1.1, in a browser in New Zealand, as the portal tests are (`TZ=Pacific/Auckland`): `E1` with `AAA` and `E2` with `BBB` differ, `E3` with `CCC` has a fault and its cash was below 0, `E4` with `DDD` has no `Holdings` row.

---

## Field bindings

### Ledger check page (`/ledger-check`)

When it opens the page reads the Tenant item again, as the Period close page does ([adviser-portal-period-close](adviser-portal-period-close.md) CL15), for its `id` and its `closedThrough`. It then calls `GET /api/tenants/{id}/ledger-check`, with `accountId` when the page address has one. The answer is not kept: every open of the page and every "Check again" is a new read (ledger-check R23). While the read runs the page shows "Checking the ledger…".

**Head**

| Item | Binding |
| --- | --- |
| Title | "Ledger check" |
| Under the title | "The check works out the cost of every holding again in date order and follows the cash of every account. It changes nothing." |
| Links | "Check again" (reads again) and "Period close" (`/period-close`). The ledger replay records are the tab "Replay records" of the page (page structure PS29), not a link of this line |
| Scope | "All accounts", or "Account E2 only" with a link "All accounts" that drops `accountId` |
| Read | "Read 2026-11-29 15:10. 4 holdings and 4 accounts checked." from `ledgerReadAt` and `checked` |
| Close date | "Closed through 2026-03-31 UTC." or "No period is closed.", from the Tenant item |
| `agrees` `true` | "The ledger agrees: no holding differs and no cash balance was below 0." No table |

**Before you close.** When the check lists at least one fault or one cash step that is not booked in the closed period, a block above the lists says: "1 fault and 1 cash balance below 0 are in the open period. Correct them before you close a period that holds them. After a close they cannot be corrected until the close date is moved back, and the date cannot always be moved back." The two numbers count the holdings with a fault and the Accounts of `accounts` whose step is not booked in the closed period; a number that is 0 is left out of the sentence. A holding whose cost differs is not counted: a ledger repair is not stopped by a close date (period-close R26).

**Holdings.** The holdings of `holdings`, in the order the server gives (ledger-check R27), in one group per Account. The group heading is the Account (name, custody mode, currency) and a link "Only this account" to the same page with its `accountId`.

| Column | Source |
| --- | --- |
| Instrument | `instrument.symbol` and `instrument.name` |
| Status | The first table below |
| Stored | `legs` |
| Holdings row | `projection`, or "No row" for `null`. In red when `projectionAgrees` is `false` |
| In date order | `walk` |
| Difference | `costDifference`: "500.00 USD too high" above 0, "450.00 USD too low" below 0, "0.00 USD" at 0, "—" for `null` |
| Sales that differ | `differingLegs` |
| | "Records": a link to `/ledger-replays` with the `accountId` and the `instrumentId` of the holding |

| `status` | Shown |
| --- | --- |
| `CostDiffers` | "Cost differs". With `projectionAgrees` `false` also "Holdings row differs from the legs" |
| `Fault` | "Fault at step 1: A sale or a transfer out with nothing held", from `fault.sequence` and the label of `fault.kind`, in red, with "Open" to the Transaction of `fault.transactionId` |
| `Agrees` (listed because `projectionAgrees` is `false`) | "Holdings row differs from the legs" |

Fault labels, as in the Back Office: `ReleaseFromNothing` "A sale or a transfer out with nothing held", `NegativeQuantity` "The quantity is below 0", `NegativeCost` "The cost is below 0", `CostWithoutQuantity` "Cost is left with no quantity".

Under each holding, what to do. The first row of the table that applies:

| Holding | Sentences |
| --- | --- |
| `Fault`, on a Custodial account | "A fault on a Custodial account is not expected. Report it to the platform team." (ledger-check R21) |
| `Fault`, on an External account, booked in the closed period | "The cost of this holding is not known, and new entries on it are refused. The fault is in the closed period (closed through 2026-03-31 UTC). It cannot be corrected until the close date is moved back." with a link "Period close" |
| `Fault`, on an External account, any other | "The cost of this holding is not known, and new entries on it are refused. Reverse the transaction at the fault and enter it again with the right date, or enter the transaction that is missing before it. Correct it before you close through 2026-06-01 UTC or a later day." The day is the UTC day of `fault.bookedAt` |
| `projectionAgrees` `false` | "The Holdings row is not the sum of its legs. This is not expected. Report it to the platform team." |
| `CostDiffers` | "The stored cost of a sale or a transfer out is not its cost in date order. No quantity and no cash is wrong. The platform team puts it right with a ledger repair: ask them, and name this account and this instrument." |

**Steps.** Under each holding, closed until it is opened ("Show the 5 steps"), the table of `steps`: every step, in order.

| Column | Source |
| --- | --- |
| Step | `sequence` |
| Booked | `bookedAt`, in local time |
| Type | `type`, with the label the transactions list shows for it |
| Transaction | "Open", a link to `/transactions/:id` with `transactionId` |
| Quantity | `quantity`, signed |
| Stored cost | `cost`, signed |
| Should carry | `expectedCost`, or "—" for `null` |
| Quantity after | `quantityAfter` |
| Cost after | `costAfter`, or "—" for `null` |
| Note | "Differs" when `differs`; "Fault" on the step whose `sequence` is `fault.sequence` |

Under the table, when `leftOutLegs` is above 0: "2 legs of a reversed transaction and its reversal are left out."

**Cash below 0.** The Accounts of `accounts`, in the order the server gives. With none the section says "No cash balance was below 0."

| Column | Source |
| --- | --- |
| Account | `account` |
| Balance now | `balance` |
| First step below 0 | `firstBelowZero.bookedAt` in local time, the label of `.type`, and "Open" to the Transaction of `.transactionId` |
| Amount | `firstBelowZero.amount` |
| Balance after | `firstBelowZero.balanceAfter`, in red |
| What to do | The first row of the table below that applies |

| Account | Sentence |
| --- | --- |
| Custodial | "Not expected on a Custodial account. Report it to the platform team." |
| External, the step booked in the closed period | "In the closed period (closed through 2026-03-31 UTC). It cannot be corrected until the close date is moved back." |
| External, any other | "Enter the deposit or the transfer in that is missing before this step, or reverse this transaction and enter it again with the right date. Correct it before you close through 2026-06-01 UTC or a later day." The day is the UTC day of `firstBelowZero.bookedAt` |

Under the table: "Only the first step below 0 of each account is shown. Check again after a correction."

**Narrowing.** `?accountId=<Account PublicId>` is sent to the check as `accountId` (ledger-check R24). A value that is not a GUID is left out, and the page checks the whole firm. A 404 shows "The account was not found."

**A read that fails.** A 403 shows "Only a firm administrator can see the ledger check." Any other failure, a time-out included, shows "The ledger check could not be read. Try again." with "Check again".

### Ledger replays page (`/ledger-replays`)

`GET /api/ledger-replays?page={page}&pageSize=20`, with `accountId` and `instrumentId` when the page address has them. The request never has `tenantId` (tenant-admin-ledger-reads R9). Rows in the order the server gives, the newest first. Records of every cause are listed.

Under the title: "A ledger replay works the cost of one holding out again in date order and restates the cost of the sales and transfers out that differ. Each row is one replay. No quantity and no cash is changed by it."

| Column | Source |
| --- | --- |
| Replayed | `replayedAt`, in local time |
| Cause | `cause`: `Repair` "Ledger repair", `Entry` "Entry", `Reversal` "Reversal". With `causeTransactionId` the label is a link to `/transactions/:id` |
| By | `Repair`: "The platform team". `Entry` and `Reversal`: `ranBy.name`, or "The platform" for `null` |
| Account | `account` |
| Instrument | `instrument.symbol` |
| Quantity | `quantity` |
| Cost before | `costBefore` with `costCurrency` |
| Cost after | `costAfter` with `costCurrency` |
| Restated legs | `restatedLegs` |
| | "Open", a link to `/ledger-replays/:id` |

Head: links "Ledger check" (`/ledger-check`). With a filter: "Records of E2" or "Records of BBB in E2", from the first row, and a link "All records" that drops the filter. A pager when `totalCount` is above 20; a link of the pager keeps the filter.

With no record: "No ledger replay has changed the ledger of your firm." With a filter and no record: "No ledger replay for this filter." A value of `accountId`, `instrumentId` or `page` that cannot be read is left out. A 404 shows "The account or the instrument was not found." A 403 shows "Only a firm administrator can see ledger replay records."

### Record page (`/ledger-replays/:id`)

`GET /api/ledger-replays/{id}`.

| Item | Source |
| --- | --- |
| Replayed | `replayedAt`, in local time |
| Cause | The label of `cause`. With `causeTransactionId`: "Entry" or "Reversal" with a link "Open the transaction" to `/transactions/:id` |
| By | As in the list |
| Account, Instrument | `account`, `instrument.symbol` and `instrument.name` |
| Quantity | `quantity` |
| Cost | "1,581.25 USD before, 1,495.00 USD after" from `costBefore`, `costAfter` and `costCurrency` |
| Holdings row before | `projectionBefore`, or "No row" |
| Restated legs | `restatedLegs` |

The table of `legs`, in the order the server gives (the order of the walk): Booked (`bookedAt`, in local time), Type (the label of `type`), Transaction ("Open", a link to `/transactions/:id`), Quantity (`quantity`), Cost before (`costBefore`), Cost after (`costAfter`). A record with no leg says "No leg was restated. The Holdings row was written again from the legs." (ledger-replay R13).

Links: "All records of this holding" (`/ledger-replays` with the `accountId` and the `instrumentId` of the item) and "Ledger replay records" (`/ledger-replays`). A 404 shows "This record was not found."

### Period close page (`/period-close`)

The sentence under the change form ([adviser-portal-period-close](adviser-portal-period-close.md), "Change form") is replaced:

| Today | After this cut |
| --- | --- |
| "Closing does not check the ledger. If you are not sure the period is right, ask the platform team to run the ledger check first: a holding with a fault in a closed period cannot be repaired until the date is moved back." | "Closing does not check the ledger. Run the ledger check first: a holding with a fault in a closed period cannot be corrected until the close date is moved back." "Run the ledger check" is a link to `/ledger-check` |

The page reads no check, and Review and Confirm are as they are (CL4, CL5).

### Transaction page (`/transactions/:id`)

For a TenantAdmin, each security leg of the list of [adviser-portal-dashboard](adviser-portal-dashboard.md) D114 gets a link "Ledger replay records" to `/ledger-replays` with the `accountId` and the `instrumentId` of the leg, when the leg has `restated` or the Transaction has `ledgerReplay` (D115). An Adviser sees D114 and D115 as today, with no link. The Transaction item carries no id of a record (tenant-admin-ledger-reads R14), so the link goes to the records of the holding and not to one record.

---

## Acceptance (LC)

| ID | Behaviour |
| --- | --- |
| LC1 | A TenantAdmin sees "Ledger check" in the nav, in the group "Ledger" ([adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) NG1). An Adviser does not, and `/ledger-check`, `/ledger-replays` and `/ledger-replays/:id` render `/forbidden` for an Adviser. The records have no nav item; on them "Ledger check" is the current item (NG6). `/ledger-check` and `/ledger-replays` are the two tabs of one page, Check and Replay records (page structure PS29). |
| LC2 | `/ledger-check` reads the Tenant item again when it opens and then calls `GET /api/tenants/{id}/ledger-check` with the `id` of that item and no `accountId`. It shows "Checking the ledger…" while the read runs, then "All accounts", the read line from `ledgerReadAt` in local time and `checked`, and the close date line. With `agrees` `true` it shows the sentence that the ledger agrees and no table. |
| LC3 | "Check again" reads the check again, and an open of the page after another page was visited reads it again too: no answer is reused. |
| LC4 | The holdings are shown in the order of the answer, in one group per Account, with the columns above. `CostDiffers` reads "Cost differs"; a `null` `projection` reads "No row"; a `projectionAgrees` of `false` adds "Holdings row differs from the legs" and marks the row figure; a `costDifference` of 86.25 reads "86.25 USD too high", one of −450 "450.00 USD too low", and `null` "—". The Account name links to `/accounts/:id`, and "Records" to `/ledger-replays` with both ids. |
| LC5 | A holding with a fault reads "Fault at step 1: A sale or a transfer out with nothing held", with a link to the Transaction of the fault, and its walk reads "30 / Not known". Each of the four fault kinds has its label. |
| LC6 | Each holding has its sentences by the table above: a fault on a Custodial account; a fault on an External account in the closed period, with the close date and the link to `/period-close`; any other fault on an External account, with the UTC day of the fault; a Holdings row that differs; a cost that differs. A holding has the sentences of one row only. |
| LC7 | Each holding has its steps, every one, closed until opened, with the columns above. A step links to its Transaction. A step with `differs` is marked "Differs", the step of the fault "Fault", and a `null` cost reads "—". A holding with `leftOutLegs` above 0 says how many legs are left out. |
| LC8 | "Cash below 0" lists each Account of `accounts` with its balance now, its first step below 0 with a link to the Transaction, and its sentence by the table above. Under the table it says that only the first step is shown. With none it says "No cash balance was below 0." |
| LC9 | With the close date 31 March, a fault and a first step below 0 booked at `2026-03-31T23:59:59Z` have the sentence of the closed period, and ones booked at `2026-04-01T00:00:00Z` have the sentence that names `2026-04-01 UTC`. With no close date every fault and every cash step of an External account has the sentence that names its UTC day. |
| LC10 | The "Before you close" block is shown when at least one fault or one cash step is not booked in the closed period, with the two counts; a count of 0 is left out. It is not shown when every listed holding only differs in cost, and not when every fault and cash step is booked in the closed period. |
| LC11 | `/ledger-check?accountId=` sends `accountId` to the check, shows "Account E2 only" and a link back to all accounts. Each group heading links to the page of its Account. A value that is not a GUID is left out. A 404 shows "The account was not found." |
| LC12 | The page has no Repair action, and no page of this cut sends `POST /ledger-replays`. A 403 on the check shows its message; any other failure shows "The ledger check could not be read. Try again." |
| LC13 | `/ledger-replays` calls `GET /api/ledger-replays` with `page` and `pageSize=20` and no `tenantId`, and shows the columns above, the newest first, with the times in local time. `Repair` reads "Ledger repair" and "The platform team", whatever `ranBy` holds; `Entry` and `Reversal` read their label, linked to the Transaction of `causeTransactionId`, and `ranBy.name`, or "The platform" for `null`. A firm with no record shows "No ledger replay has changed the ledger of your firm." |
| LC14 | `accountId` and `instrumentId` of the page address are sent as filters, each alone or both. The page says which records it shows and links to "All records". The pager is shown when `totalCount` is above 20 and keeps the filter. A 404 shows "The account or the instrument was not found." |
| LC15 | `/ledger-replays/:id` calls `GET /api/ledger-replays/{id}` and shows the fields above and the restated legs in the order of the answer, each with a link to its Transaction. A record with a `causeTransactionId` links to that Transaction. A record with no leg says so. It links to the records of its holding and to all records. A 404 shows "This record was not found." |
| LC16 | The Period close page shows the new sentence under the change form, with "Run the ledger check" as a link to `/ledger-check`. It sends no request to the check. |
| LC17 | On `/transactions/:id` a TenantAdmin sees "Ledger replay records" at a security leg with `restated`, and at each security leg of a Transaction with `ledgerReplay`; the link goes to `/ledger-replays` with the `accountId` and the `instrumentId` of the leg. An Adviser sees no such link. A Transaction with neither field has none. |
| LC18 | Every call goes through the BFF `/api` prefix. |

---

## Tests

Portal tests assert the nav and route role gates; the calls of LC2 with the `id` of the Tenant item, and that the item is read again; that an answer is not reused (LC3); the head, the groups, the columns, the status texts, the fault labels, the steps and their marks, the cash section and the agreeing firm; each row of the two "what to do" tables from a fixed check and a fixed close date; the two instants of LC9; the "Before you close" block for a mix of holdings; the scope and the call with `accountId`; that no request is a POST to `/ledger-replays`; the columns, the labels, the "By" cell of each cause, the filters, the pager and the empty states of the records page, and that its request has no `tenantId`; the fields, the legs and the links of the record page; the sentence and the link of LC16; and the link of LC17 by role. The time zone of the tests is `Pacific/Auckland`.

Do not re-prove here what the server decides: the walk, the status of a holding, the order of the lists, who may read, the 404 of another Tenant, or tenant isolation.

---

## Messages

| Situation | Message |
| --- | --- |
| Under the title of the Ledger check page | The check works out the cost of every holding again in date order and follows the cash of every account. It changes nothing. |
| While the check runs | Checking the ledger… |
| The check agrees | The ledger agrees: no holding differs and no cash balance was below 0. |
| No Account in `accounts` | No cash balance was below 0. |
| Before you close | 1 fault and 1 cash balance below 0 are in the open period. Correct them before you close a period that holds them. After a close they cannot be corrected until the close date is moved back, and the date cannot always be moved back. |
| A fault, Custodial account | A fault on a Custodial account is not expected. Report it to the platform team. |
| A fault, External account, in the closed period | The cost of this holding is not known, and new entries on it are refused. The fault is in the closed period (closed through 2026-03-31 UTC). It cannot be corrected until the close date is moved back. |
| A fault, External account, any other | The cost of this holding is not known, and new entries on it are refused. Reverse the transaction at the fault and enter it again with the right date, or enter the transaction that is missing before it. Correct it before you close through 2026-06-01 UTC or a later day. |
| The Holdings row differs | The Holdings row is not the sum of its legs. This is not expected. Report it to the platform team. |
| The cost differs | The stored cost of a sale or a transfer out is not its cost in date order. No quantity and no cash is wrong. The platform team puts it right with a ledger repair: ask them, and name this account and this instrument. |
| Legs left out | 2 legs of a reversed transaction and its reversal are left out. |
| Cash, Custodial account | Not expected on a Custodial account. Report it to the platform team. |
| Cash, External account, in the closed period | In the closed period (closed through 2026-03-31 UTC). It cannot be corrected until the close date is moved back. |
| Cash, External account, any other | Enter the deposit or the transfer in that is missing before this step, or reverse this transaction and enter it again with the right date. Correct it before you close through 2026-06-01 UTC or a later day. |
| Under the cash table | Only the first step below 0 of each account is shown. Check again after a correction. |
| 404 on the check | The account was not found. |
| 403 on the check | Only a firm administrator can see the ledger check. |
| Any other failure of the check | The ledger check could not be read. Try again. |
| Under the title of the records page | A ledger replay works the cost of one holding out again in date order and restates the cost of the sales and transfers out that differ. Each row is one replay. No quantity and no cash is changed by it. |
| No record | No ledger replay has changed the ledger of your firm. |
| No record for a filter | No ledger replay for this filter. |
| 404 on the records | The account or the instrument was not found. |
| 403 on the records | Only a firm administrator can see ledger replay records. |
| A record with no leg | No leg was restated. The Holdings row was written again from the legs. |
| 404 on a record | This record was not found. |
| Under the change form of the Period close page | Closing does not check the ledger. Run the ledger check first: a holding with a fault in a closed period cannot be corrected until the close date is moved back. |

---

## Points confirmed

Accepted 2026-11-30 as recommended. Each point states the choice, written into the sections above, and the alternative that was not taken.

1. **A portal spec that waits for a Feature Spec.** Recommended: roadmap §10.3 asks a Feature Spec for LF4 and a portal spec for PA7. The two are written together so that the server change is judged with the page it is for; this file is accepted after [tenant-admin-ledger-reads](../features/tenant-admin-ledger-reads.md) and built after it has landed. Alternative: write the pages into the Feature Spec's §9, which [features/README.md](../features/README.md) does not allow for the Adviser Portal.
2. **The page is called "Ledger check", not "Ledger health".** This refines roadmap PA7. Recommended: "Ledger check" is the glossary term, the name of the read and the name of the Back Office page, so the firm and the platform team use one word. Alternative: "Ledger health", with a glossary term for it.
3. **A nav item for a TenantAdmin, beside Period close in the group "Ledger" of [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md); the records are reached from the page.** Recommended: a close is the moment the check is for, and the item sits beside it. One item, not two: the records are the trace of the same subject. Alternative: no nav item, and only the link on the Period close page; or two nav items.
4. **The check runs when the page opens, and nothing is kept.** Recommended: as the Back Office page (back-office-ledger point 3). The page exists to show the check, and a kept answer would show a ledger that a correction has changed since. Alternative: an empty page with a "Run the check" button, so that a click on the nav item does not read every leg of the firm.
5. **No Repair action, and a sentence that says who repairs.** Recommended: a ledger repair is a SystemAdmin's (tenant-admin-ledger-reads point 9). The sentence says that no quantity and no cash is wrong, so that the firm does not take a cost that differs for a reason not to close. Alternative: a "Request a repair" action, which needs a server record of the request.
6. **A sentence that says what to do, by status and by custody mode, with links to the Transaction and the Account.** Recommended: the reader is the person who can correct the history. On a Custodial account no hand write corrects a fault, so the sentence says to report it. Alternative: the figures only, as a diagnostic.
7. **The closed period is marked, and an open fault names the close that would reach it.** Recommended: "before a close" is what roadmap PA7 is for. The UTC day of the step is the first close date that locks it in, and the page can work it out from the answer with no input. Only faults and cash steps are counted, because a cost that differs can be repaired after a close. Alternative: a date input, "Check for a close through", that marks what a close through that date would lock in.
8. **The Period close page gets a link and reads no check.** Recommended: a close reads no ledger (period-close R10), the check reads every leg of the firm, and a Review step that waited for it would make a close as slow as the check. The link sits where the sentence about the platform team is today. Alternative: Review reads the check and warns when a fault or a cash step falls on or before the typed date.
9. **Instants in local time, the close date and the day of a step as UTC dates.** Recommended: every instant of this portal is local time, and the Period close page already shows a close date as a UTC date. The Back Office page shows everything in UTC; a person who compares the two pages sees the same Transactions, by link here and by id there. Alternative: UTC throughout, as the Back Office.
10. **Records of every cause, and "The platform team" for a repair.** Recommended: the list is the trace of every changed cost of the firm. A `Repair` shows "The platform team" and not the name in `ranBy`, as the interest runs page shows "Run by the platform team" (D60); an entry or a reverse shows the person of the firm. Alternative: the name of the SystemAdmin, as the item carries it.
11. **A page for one record, with links to its Transactions.** Recommended: the legs are what was restated, and each is a Transaction the firm can open. Alternative: the legs under each row of the list, which makes the list one request per row.
12. **A link from a restated leg on the transaction page, for a TenantAdmin.** Recommended: "Cost restated" is where the question "by what?" comes up. The link goes to the records of the holding, because the item names no record (tenant-admin-ledger-reads point 12). Alternative: no link until the item carries the id of a record (roadmap LF11).
13. **The acceptance ids are `LC`, the file is `adviser-portal-ledger-check.md`, and no glossary term is added.** Recommended: "Ledger check", "Ledger repair", "Ledger replay", "Restatement", "Walk fault", "Close date" and "Closed period" are glossary terms already. "UTC day of a step" is a phrase of this file. Alternative: none.

### Found while writing

- **The check is the heaviest read a page of this portal makes.** It reads every security leg and every cash leg of the firm (ledger-check §6), and the page runs it on each open. The Back Office page does the same for one reader. If it proves slow here, the answers are a "Run" button (point 4), an index (roadmap LF15) or a stored run (tenant-admin-ledger-reads point 10).
- **"The date cannot always be moved back" is as much as the page can say.** A reopening is refused to before the stored-through date, the latest `valuedThrough` of the firm's External accounts ([closed-day-valuations](../features/closed-day-valuations.md) R15). This page does not read that date. The Period close page names it since [adviser-portal-closed-day-valuations](adviser-portal-closed-day-valuations.md) (accepted 2026-12-01), and the sentences here link to that page.
- **Only the first step below 0 of an Account is given** (ledger-check R16), and only the first fault of a holding (ledger-check R12). A correction can uncover the next one, so the page says to check again.
- **A fault on an External account refuses new entries, and a reverse can still remove it.** backdated-entries R17 and R19 refuse an entry on a holding with a fault; reverse-in-any-order R10 accepts the reverse that leaves no fault. The sentence says "new entries on it are refused" and names the reverse as the way out.
- **A TenantAdmin cannot see why a repair did not rebuild a holding.** `Unbalanced` is named only in the answer of a repair, which goes to the SystemAdmin (ledger-replay R33). The check lists such a holding as "Cost differs" before and after.
- **The transaction page shows two kinds of restatement.** A leg with `restated` was restated by some replay; a Transaction with `ledgerReplay` caused one. Both link to the records of the holding, and the record page tells them apart by `causeTransactionId` and by its legs.
- **The Period close cut reads the Tenant item again on a page open** (CL15, `useClosedThrough`). The Ledger check page uses the same read for the Tenant's `id`, so it needs no new call for it.
- **The Back Office sentences still name the firm as the one who corrects.** They stay true. One of them could now add that a firm administrator sees the same check in the Adviser Portal; this cut does not change the Back Office.

---

## Still open

- A Repair action, or a request for one, in the Adviser Portal (tenant-admin-ledger-reads, "Still open").
- A warning at the Review step of a close (point 8), and a date input on the Ledger check page (point 7).
- A count of what does not agree in the nav or on the Dashboard, which needs a stored result.
- A link from a refused entry on a holding with a fault to the Ledger check.
- The stored-through date beside the sentence about moving the close date back. The Period close page names it ([adviser-portal-closed-day-valuations](adviser-portal-closed-day-valuations.md)); this page would need the accounts read too (its point 15).
- A link from a Transaction to one record, when the item carries its id (roadmap LF11).
- The Back Office sentence that a firm administrator sees the same check.

---

## Changes to other docs

Made when this file was accepted (2026-11-30). Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | Routes: the rows `/ledger-check`, `/ledger-replays` and `/ledger-replays/:id`, pointing here. D114 and D115: the link to the records for a TenantAdmin (LC17). A section "Ledger check" that points here. History row |
| [adviser-portal-period-close.md](adviser-portal-period-close.md) | "Change form": the sentence under the form (LC16). Out, point 10 and "Still open": the read exists and the page links to it |
| [README.md](README.md) | The row of this file: accepted |
| [features/tenant-admin-ledger-reads.md](../features/tenant-admin-ledger-reads.md) | §9: the pages are this file, accepted |
| [features/ledger-check.md](../features/ledger-check.md), [features/ledger-replay.md](../features/ledger-replay.md) | §9: the Adviser Portal pages are this file |
| [features/backdated-entries.md](../features/backdated-entries.md) | §9: a TenantAdmin gets a link from a restated leg to the records of its holding |
| [backoffice/back-office-ledger.md](../backoffice/back-office-ledger.md) | Out and "Still open": the Adviser Portal page of the same reads is this file |
| [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) | §10.2 PA7 and §10.3 step 6: accepted. PA7: the page is called "Ledger check" |
| [docs/README.md](../README.md) | The roadmap row: step 6 of §10.3 accepted |

---

## History

What changed in this file after it was accepted. Each row is a section above. The text of each change is in git (`git log -p -- docs/adviser-portal/adviser-portal-ledger-check.md`).

| Date | With | Section |
| --- | --- | --- |
| 2026-12-03 | [adviser-portal-nav-groups](adviser-portal-nav-groups.md) | Routes, LC1, point 3: the place of the nav item; the records mark the item |
| 2026-12-04 | [adviser-portal-page-structure](adviser-portal-page-structure.md) | Routes, the Links line of the check, LC1: the check and the records are two tabs of one page |
| 2026-12-27 | [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) | The line of what was checked: the unit registers. A section "Unit registers that differ", and the name of the fund for a fund account (its FU41). Accepted, landed 2026-12-27 |
