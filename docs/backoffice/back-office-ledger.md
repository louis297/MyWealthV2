---
title: Back Office — Ledger check and repair
status: accepted
language: en
created: 2026-11-30
updated: 2026-12-27
related:
  - README.md
  - back-office.md
  - back-office-instruments.md
  - ../roadmaps/ledger-replay-roadmap.md
  - ../features/ledger-check.md
  - ../features/ledger-replay.md
  - ../features/period-close.md
  - ../features/tenants.md
  - ../features/backdated-entries.md
  - ../features/reverse-in-any-order.md
  - ../adr/0022-derived-cost-restated-in-place.md
  - ../adviser-portal/adviser-portal-period-close.md
  - ../api-design.md
  - ../glossary.md
---

# Back Office — Ledger check and repair

Back Office cut for the ledger check, the ledger repair and the close date. It is step 2 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.3: the rows **PB1** (a ledger check section), **PB2** (ledger repair and the records) and **PB3** (the close date on the Tenant page) of its §10.2. It consumes [features/ledger-check.md](../features/ledger-check.md), [features/ledger-replay.md](../features/ledger-replay.md) and [features/period-close.md](../features/period-close.md), all accepted and landed. Backend contracts live in those Feature Specs. This file owns the routes, the page scope, the field bindings and the acceptance in the Back Office.

Today a SystemAdmin calls the ledger check and the ledger repair from Scalar and reads the answer as JSON. The Tenant page does not show the close date, so the platform team cannot see that a fault sits in a closed period and waits for the firm.

This cut needs **no server change**: no route, field, permission or problem code. The Back Office client reads one field it ignores today, `closedThrough` on the Tenant item. So it is a portal spec and not a Feature Spec (point 1).

**Status is `accepted`** (2026-11-30). It is the build contract of this cut. The fourteen points of "Points confirmed" were accepted as recommended, and the changes of "Changes to other docs" are made. Landed 2026-11-30.

Notes from landing:

- The pages are `src/BackOffice/Components/Pages/LedgerCheck.razor` (`/tenants/{id}/ledger-check`), `LedgerReplays.razor` (`/tenants/{id}/ledger-replays`) and `LedgerReplayDetail.razor` (`/ledger-replays/{id}`). The Tenant page is `TenantDetail.razor`. The four calls are on `IPlatformApi` / `PlatformApi`; the records mirror the server DTOs in `PlatformModels.cs`, and `TenantItem` gained `ClosedThrough`.
- `LedgerText.cs` holds the numbers, times, labels and sentences, the closed period rule (`IsInClosedPeriod`) and the message of a 400 or a 404 (`Problem`: the first validation error, else `detail`, else `title`). `LedgerRepair.cs` holds `CanRebuild`, the candidates of a `RepairScope`, the confirm sentence, the result counts and reasons, and the sentence of a failed request.
- The steps of a holding are an HTML `<details>`, so they are in the rendered page and closed until opened. The confirm step is a panel above the lists, not a dialog. "Check again" is a link to the page's own address; the page reads the check again when the address it is on is opened again, and a new address (another scope) reads it through its parameters.
- The confirm sentence of "Repair this account" names the Account ("Repair 1 holding of E1?"); that of the Tenant names the Tenant. A request that fails other than with a 400 or a 404, a time-out included, shows the sentence of a failed request and reads the check again.
- Tests: `tests/Application.FunctionalTests/BackOffice/BackOfficeLedgerPageTests.cs` (BO-L3 to BO-L10, BO-L15 to BO-L17; a partial of `BackOfficePageTests`, which has BO-L1 and BO-L2), `LedgerTextTests.cs` and `LedgerRepairTests.cs` (the wording, BO-L9, BO-L11, BO-L13, BO-L14), the four calls in `BackOfficeApiTests.cs` (BO-L12, BO-L15 to BO-L17), and the three routes in `BackOfficeLoginTests.cs` and `BackOfficeForbiddenTests.cs` (BO-L18).

Backend prerequisites (landed):

- `GET /tenants/{tenantId}/ledger-check`, with the optional query `accountId` (ledger-check R24, R25).
- `POST /ledger-replays` with `{ tenantId, accountId, instrumentId }` (ledger-replay R27, R33), `GET /ledger-replays?tenantId=` with the filters `accountId` and `instrumentId` and paging (ledger-replay R37), and `GET /ledger-replays/{id}` (ledger-replay R38).
- `closedThrough` on `GET /tenants/{id}`, which a SystemAdmin reads for any Tenant (period-close R29).
- All of them take `tenants.manage`, which a SystemAdmin holds. A SystemAdmin gets 403 on every route under `/period-close` (period-close R1).

Session is the Back Office cookie. Calls go to `webapi` with Bearer. No BFF. No new policy.

---

## Current slice

**In**

- A Ledger check page for one Tenant (`/tenants/{id}/ledger-check`): the holdings that differ or have a fault, each with every step of its walk, and the Accounts whose cash was below 0 at a step.
- The Repair action on that page, for the Tenant, for one Account or for one holding, with a confirm step and the result.
- A Ledger replays page for one Tenant (`/tenants/{id}/ledger-replays`): the records, newest first, 20 to a page.
- A page for one record (`/ledger-replays/{id}`) with its restated legs.
- The close date on the Tenant page, read only, and a mark on the Ledger check page at a fault or a cash step that is booked in the closed period.

**Out**

- Any server change. A reader for a TenantAdmin, a stored run and a job stay roadmap LF4; an index for the check stays roadmap LF15.
- Changing the close date here. A SystemAdmin has no such verb (period-close R1), and cannot read the close date changes either: the page shows the date only.
- Correcting a fault or a cash balance below 0. The Back Office has no ledger write. A person of the firm corrects the history in the Adviser Portal.
- Undoing a ledger replay. No route puts a cost back (ledger-replay §2 Out).
- A dry run. The Ledger check page is the preview of a repair (ledger-replay R34).
- A page for an Account, a holding or a Transaction. Their ids are shown as text. "Cross-tenant ledger pages" stays a later slice of [back-office.md](back-office.md).
- A check of every Tenant at once, and a nav item.
- A picker for the Account or the Instrument of a filter. A filter is reached by a link.
- The Adviser Portal page of the same reads (roadmap PA7): [adviser-portal-ledger-check](../adviser-portal/adviser-portal-ledger-check.md) (accepted 2026-11-30).

---

## Routes

| Path | Who | Notes |
| --- | --- | --- |
| `/tenants/{id}/ledger-check` | SystemAdmin | The ledger check of the Tenant and the Repair action. Optional query `accountId` |
| `/tenants/{id}/ledger-replays` | SystemAdmin | The records of the Tenant. Optional queries `accountId`, `instrumentId`, `page` |
| `/ledger-replays/{id}` | SystemAdmin | One record with its restated legs |

`{id}` of a Tenant route is the Tenant `PublicId`, as on `/tenants/{id}/config`. `{id}` of the last route is the `PublicId` of the record; the route names no Tenant, as the API route does (ledger-replay R38).

No nav item is added. The Tenant page (`/tenants/{id}`) gains two buttons beside "Configuration" and "Tenant admins": **Ledger check** and **Ledger replays**.

All routes require an authenticated SystemAdmin. Other roles that reach the host are shown `/forbidden`.

---

## Numbers and times

| Value | Shown as | Example |
| --- | --- | --- |
| An instant (`ledgerReadAt`, `bookedAt`, `replayedAt`) | UTC, `yyyy-MM-dd HH:mm UTC`, as every time of this host ([back-office.md](back-office.md) BO18) | `2026-03-10 01:00 UTC` |
| A close date (`closedThrough`) | The date as it is, with "UTC" | `2026-03-31 UTC` |
| A quantity | Up to 8 decimal places, no trailing zeros, no thousands separator | `230` |
| A cost | 2 to 4 decimal places, with the quote currency of the Instrument (`instrument.quoteCurrency`, or `costCurrency` on a record) | `1581.25 USD` |
| A cash amount or balance | 2 to 4 decimal places, with the currency of the Account | `-400.00 USD` |
| A figure pair (`legs`, `projection`, `walk`, `projectionBefore`) | Quantity, a slash, cost | `230 / 1581.25 USD` |
| A cost that is `null` | "Not known" | `30 / Not known` |
| An Account | Its name, with its custody mode and its `PublicId` under it | `E2`, `External`, the id |
| A Transaction | Its `PublicId` as text. It is the id in the address of the Adviser Portal page `/transactions/:id`, so it can be passed to the firm | |

A step is **booked in the closed period** when the Tenant has a close date and the step's `bookedAt` is before 00:00 UTC of the day after it (period-close R5). The page works this out itself from the Tenant item, as period-close R31 says a client does. Every time on these pages is UTC, so the page compares two UTC values.

The examples below are the holdings of ledger-check §1.1 and ledger-replay §1.1: `E1` with `AAA` and `E2` with `BBB` differ, `E3` with `CCC` has a fault and its cash was below 0, `E4` with `DDD` has no `Holdings` row.

---

## Field bindings

### Tenant page (`/tenants/{id}`)

`closedThrough` is read from the item of `GET /tenants/{id}`, which the page already loads. It is shown in the read-only block, after "Broker connection":

| Tenant item | The page shows |
| --- | --- |
| `closedThrough` `null` | "Close date": "No period is closed." |
| `closedThrough` a date | "Close date": "Closed through 2026-03-31 UTC." |

Under it, in both cases: "A firm administrator sets the close date in the Adviser Portal. It cannot be changed here."

The edit form does not change: `PUT /tenants/{id}` does not take the date (period-close R29). The `/tenants` list gets no column.

### Ledger check page (`/tenants/{id}/ledger-check`)

When it opens the page calls `GET /tenants/{id}` for the name and the close date, and `GET /tenants/{id}/ledger-check`, with `accountId` when the page address has one. Nothing is stored: every open and every "Check again" is a new read (ledger-check R23).

**Head**

| Item | Binding |
| --- | --- |
| Title | "Ledger check", with the Tenant's name |
| Links | "Back to tenant" (`/tenants/{id}`), "Ledger replays" (`/tenants/{id}/ledger-replays`), "Check again" (the page's own address) |
| Scope | "Whole tenant", or "Account E2 only" with a link "Whole tenant" that drops `accountId` |
| Read | "Read 2026-11-29 02:10 UTC. 4 holdings and 4 accounts walked." from `ledgerReadAt` and `checked` |
| Close date | With a close date: "Closed through 2026-03-31 UTC. A ledger repair is not stopped by the close date: a sale in the closed period whose stored cost already differs is restated too." (period-close R26). With none: nothing |
| `agrees` `true` | "The ledger agrees: no holding differs and no cash balance was below 0." No table and no Repair action |

**Holdings.** The holdings of `holdings`, in the order the server gives (ledger-check R27), in one group per Account. The group heading is the Account (name, custody mode, currency, id) and a link "Only this account" to the same page with its `accountId`.

| Column | Source |
| --- | --- |
| Instrument | `instrument.symbol` and `instrument.name` |
| Status | The table below |
| Stored | `legs` |
| Holdings row | `projection`, or "No row" for `null`. In red when `projectionAgrees` is `false` |
| Walk | `walk` |
| Difference | `costDifference`: "500.00 USD too high" above 0, "450.00 USD too low" below 0, "0.00 USD" at 0, "—" for `null` |
| Legs that differ | `differingLegs` |
| Actions | "Repair" (see below), and "Records": a link to `/tenants/{id}/ledger-replays` with the `accountId` and the `instrumentId` of the holding |

| `status` | Shown |
| --- | --- |
| `CostDiffers` | "Cost differs". With `projectionAgrees` `false` also "Holdings row differs from the legs" |
| `Fault` | "Fault at step 1: A sale or a transfer out with nothing held", from `fault.sequence` and the label of `fault.kind`, in red |
| `Agrees` (listed because `projectionAgrees` is `false`) | "Holdings row differs from the legs" |

Fault labels: `ReleaseFromNothing` "A sale or a transfer out with nothing held", `NegativeQuantity` "The quantity is below 0", `NegativeCost` "The cost is below 0", `CostWithoutQuantity` "Cost is left with no quantity".

Under a holding with a fault: "A ledger repair cannot rebuild this holding. The firm corrects the history first: it reverses the transaction at the fault, or enters the one that is missing before it." On a Custodial account the second sentence is "A fault on a Custodial account is not expected. Report it." (ledger-check R21). When the fault is booked in the closed period, one more sentence follows: "The fault is in the closed period (closed through 2026-03-31 UTC). It cannot be corrected until a firm administrator moves the close date back." (period-close R27).

**Steps.** Under each holding, closed until it is opened, the table of `steps`: every step, in order.

| Column | Source |
| --- | --- |
| Step | `sequence` |
| Booked | `bookedAt` |
| Type | `type` |
| Transaction | `transactionId` |
| Quantity | `quantity`, signed |
| Stored cost | `cost`, signed |
| Should carry | `expectedCost`, or "—" for `null` |
| Quantity after | `quantityAfter` |
| Cost after | `costAfter`, or "—" for `null` |
| Note | "Differs" when `differs`; "Fault" on the step whose `sequence` is `fault.sequence` |

Under the table, when `leftOutLegs` is above 0: "2 legs of a reversed transaction and its reversal are left out of the walk."

**Cash below 0.** The Accounts of `accounts`, in the order the server gives. With none the section says "No cash balance was below 0."

| Column | Source |
| --- | --- |
| Account | `account` |
| Balance now | `balance` |
| First step below 0 | `firstBelowZero.bookedAt`, `.type` and `.transactionId` |
| Amount | `firstBelowZero.amount` |
| Balance after | `firstBelowZero.balanceAfter`, in red |
| Note | "In the closed period. It cannot be corrected until a firm administrator moves the close date back." when the step is booked in the closed period |

Under the table: "A ledger repair does not change cash. The firm corrects the history, for example by entering the deposit that is missing before that step." (ledger-replay R36).

**Narrowing.** `?accountId=<Account PublicId>` is sent to the check as `accountId` (ledger-check R24). A value that is not a GUID is left out, and the page checks the whole Tenant. A 404 shows "The tenant or the account was not found."

### Repair (`POST /ledger-replays`)

A holding **can be rebuilt** when its `status` is not `Fault`: it is `CostDiffers`, or its `Holdings` row differs from the legs (ledger-replay R9, R12, R13).

| Action | Shown | Body |
| --- | --- | --- |
| "Repair this tenant", in the head | On the whole Tenant, when at least one listed holding can be rebuilt | `{ tenantId }` |
| "Repair this account", in the group heading | When at least one listed holding of the Account can be rebuilt | `{ tenantId, accountId }` |
| "Repair", in the row of a holding | When the holding can be rebuilt | `{ tenantId, accountId, instrumentId }` |

A member that is not in the scope is sent as `null`. The request has no `Idempotency-Key` (ledger-replay R31).

Each action opens a confirm step before the request is sent. It says what the check on the page shows for the scope: "Repair 2 holdings of Acme Wealth? The cost of 3 sales or transfers out is restated to the cost of the walk, and the Holdings rows are written again. Every change is recorded. It cannot be undone here." For one holding it starts "Repair BBB in E2?". The two numbers are the holdings of the scope that can be rebuilt and the sum of their `differingLegs`. When that sum is 0, only a `Holdings` row differs, and the sentence about the cost is left out. "Cancel" sends nothing. While the request is in flight every Repair action is disabled.

**Result.** On 200 the page shows the result above the lists, and reads the check again with the same scope.

| Item | Binding |
| --- | --- |
| Counts | "Checked 4 holdings: 3 rebuilt, 1 not rebuilt, 0 unchanged." from `checked`, the two lists and `unchanged` |
| Rebuilt | One row per item of `rebuilt`: Account, Instrument, Quantity, Cost before, Cost after, Restated legs, and "Record", a link to `/ledger-replays/{id}` |
| Not rebuilt | One row per item of `notRebuilt`: Account, Instrument and Reason. `Fault`: "Fault at step 1: A sale or a transfer out with nothing held (2026-06-01 01:00 UTC)". `Unbalanced`: "A reversed transaction and its reversal do not cancel on this holding. Report it." |
| Nothing rebuilt and nothing left | "Nothing to repair." |

The repair decides again under the lock (ledger-replay R16), so the result can differ from the check that was on the page. The result is what was done.

**A request that fails.** The page shows "The repair did not finish. Accounts repaired before the failure stay repaired. The check below shows what is left; repair again to continue." and reads the check again (ledger-replay R30). A 400 or a 404 shows its message in the same place.

### Ledger replays page (`/tenants/{id}/ledger-replays`)

`GET /ledger-replays?tenantId={id}&page={page}&pageSize=20`, with `accountId` and `instrumentId` when the page address has them. Rows in the order the server gives, the newest first. Records of every cause are listed, not only those of a repair.

| Column | Source |
| --- | --- |
| Replayed | `replayedAt` |
| Cause | `cause`: `Repair` "Ledger repair", `Entry` "Entry", `Reversal` "Reversal" |
| By | `ranBy.name`, or "The platform" for `null` |
| Account | `account`. The name is a link to this page with that `accountId` |
| Instrument | `instrument.symbol` |
| Quantity | `quantity` |
| Cost before | `costBefore` with `costCurrency` |
| Cost after | `costAfter` with `costCurrency` |
| Restated legs | `restatedLegs` |
| | "Open", a link to `/ledger-replays/{id}` |

Head: the Tenant's name, "Back to tenant" and "Ledger check". With a filter: "Records of E2" or "Records of BBB in E2", from the first row, and a link "All records" that drops the filter. A pager ("Previous", "Next", "Page 2 of 5") when `totalCount` is above 20; a link keeps the filter.

With no record: "No ledger replay has changed the ledger of this tenant." With a filter and no record: "No ledger replay for this filter." A value of `accountId`, `instrumentId` or `page` that cannot be read is left out. A 404 shows "The tenant, the account or the instrument was not found."

### Record page (`/ledger-replays/{id}`)

`GET /ledger-replays/{id}`.

| Item | Source |
| --- | --- |
| Replayed | `replayedAt` |
| Cause | The label of `cause`. With `causeTransactionId`: "Entry, transaction <id>" or "Reversal, transaction <id>" |
| By | `ranBy.name`, or "The platform" |
| Account, Instrument | `account`, `instrument` |
| Quantity | `quantity` |
| Cost | "1581.25 USD before, 1495.00 USD after" from `costBefore`, `costAfter` and `costCurrency` |
| Holdings row before | `projectionBefore`, or "No row" |
| Restated legs | `restatedLegs` |

The table of `legs`, in the order the server gives (the order of the walk): Booked (`bookedAt`), Type (`type`), Transaction (`transactionId`), Quantity (`quantity`), Cost before (`costBefore`), Cost after (`costAfter`). A record with no leg says "No leg was restated. The Holdings row was written again from the legs." (ledger-replay R13).

Links: "Ledger replays" (`/tenants/{tenantId}/ledger-replays`) and "Tenant" (`/tenants/{tenantId}`), from the item's `tenantId`. A 404 shows "This record was not found."

---

## Acceptance (BO-L)

| ID | Behaviour |
| --- | --- |
| BO-L1 | The Tenant page has the buttons "Ledger check" and "Ledger replays", which link to `/tenants/{id}/ledger-check` and `/tenants/{id}/ledger-replays`. The nav has no new item. |
| BO-L2 | The Tenant page shows "Close date": "Closed through 2026-03-31 UTC." for a date and "No period is closed." for `null`, with the sentence that a firm administrator sets it. It has no input for the date, and `PUT /tenants/{id}` does not carry it. |
| BO-L3 | `/tenants/{id}/ledger-check` calls `GET /tenants/{id}` and `GET /tenants/{id}/ledger-check` when it opens, with no `accountId`. It shows the Tenant's name, "Whole tenant", and the read line from `ledgerReadAt` and `checked`. With `agrees` `true` it shows the sentence that the ledger agrees, no table and no Repair action. |
| BO-L4 | The holdings are shown in the order of the answer, in one group per Account, with the columns above. `CostDiffers` reads "Cost differs"; a `null` `projection` reads "No row"; a `projectionAgrees` of `false` adds "Holdings row differs from the legs" and marks the row figure; a `costDifference` of 86.25 reads "86.25 USD too high", one of −450 "450.00 USD too low", and `null` "—". |
| BO-L5 | A holding with a fault reads "Fault at step 1: A sale or a transfer out with nothing held", its walk "30 / Not known", and the sentence that a ledger repair cannot rebuild it. Each of the four fault kinds has its label. On a Custodial account the sentence is the one for a Custodial account. |
| BO-L6 | Each holding has its steps, every one, with the columns above. A step with `differs` is marked "Differs", the step of the fault "Fault", and a `null` cost reads "—". A holding with `leftOutLegs` above 0 says how many legs are left out. |
| BO-L7 | "Cash below 0" lists each Account of `accounts` with its balance now and its first step below 0, and the sentence that a ledger repair does not change cash. With none it says "No cash balance was below 0." |
| BO-L8 | `/tenants/{id}/ledger-check?accountId=` sends `accountId` to the check, shows "Account E2 only" and a link back to the whole Tenant. Each group heading links to the page of its Account. A value that is not a GUID is left out. A 404 shows "The tenant or the account was not found." |
| BO-L9 | With a close date the page shows the close date line. A fault and a first step below 0 that are booked in the closed period carry their sentence: with the close date 31 March, one booked at `2026-03-31T23:59:59Z` has it and one booked at `2026-04-01T00:00:00Z` does not. With no close date nothing is marked. |
| BO-L10 | "Repair this tenant" is shown on the whole Tenant when at least one listed holding can be rebuilt; "Repair this account" in a group with one; "Repair" in the row of a holding that can be rebuilt. A holding with a fault has no Repair. A page that lists only faults and cash has no Repair action. |
| BO-L11 | A Repair action opens the confirm step with the number of holdings that can be rebuilt in its scope and the sum of their `differingLegs`; with a sum of 0 the sentence about the cost is left out. "Cancel" sends nothing. |
| BO-L12 | Confirm sends `POST /ledger-replays` with `{ tenantId }`, `{ tenantId, accountId }` or `{ tenantId, accountId, instrumentId }`, the other members `null`, and no `Idempotency-Key`. Every Repair action is disabled while the request is in flight. |
| BO-L13 | On 200 the page shows the counts, a row per rebuilt holding with a link to `/ledger-replays/{id}`, and a row per holding that was not rebuilt with its reason, `Fault` or `Unbalanced`. It then reads the check again with the same scope. |
| BO-L14 | A request that fails shows the sentence that the repair did not finish, and the check is read again. A 400 or a 404 shows its message. |
| BO-L15 | `/tenants/{id}/ledger-replays` calls `GET /ledger-replays` with `tenantId`, `page` and `pageSize=20`, and shows the columns above, the newest first. `Repair` reads "Ledger repair", `Entry` "Entry", `Reversal` "Reversal"; a `null` `ranBy` reads "The platform". A Tenant with no record shows "No ledger replay has changed the ledger of this tenant." |
| BO-L16 | `accountId` and `instrumentId` of the page address are sent as filters, each alone or both. The page says which records it shows and links to "All records". The pager is shown when `totalCount` is above 20 and keeps the filter. "Records" of a holding on the Ledger check page links here with both ids. |
| BO-L17 | `/ledger-replays/{id}` calls `GET /ledger-replays/{id}` and shows the fields above and the restated legs in the order of the answer. A record with a `causeTransactionId` names the Transaction. A record with no leg says so. It links to the records and to the Tenant of the item's `tenantId`. A 404 shows "This record was not found." |
| BO-L18 | The three routes require an authenticated SystemAdmin: an unauthenticated visit redirects to hosted login, and another role is shown `/forbidden`. No page of this cut calls a route under `/period-close`. |

---

## Tests

Back Office tests assert, from the page a `GET` renders with a stubbed platform API: the two buttons and the close date on the Tenant page; the head, the groups, the columns, the status texts, the fault labels, the steps and their marks, the cash section and the agreeing Tenant on the Ledger check page; the scope and the call with `accountId`; the two instants of BO-L9; which Repair actions are present for a mix of holdings; the columns, the labels, the filters, the pager and the empty states of the records page; and the fields and the legs of the record page. They assert that the API client sends the three repair bodies, the check with and without `accountId`, the list with its filters and paging, and the item read, and that it reads `closedThrough` from the Tenant item.

The confirm sentence, the result of a repair and the sentence of a failed request are built by code that a test can call without a browser, and are asserted there: the tests of this host render a page and do not click.

Do not re-prove here what the server decides: the walk, the status of a holding, the candidates of a repair, the outcome under the lock, the order of the lists, access by role, or tenant isolation.

---

## Messages

| Situation | Message |
| --- | --- |
| No close date | No period is closed. |
| A close date | Closed through 2026-03-31 UTC. |
| Under the close date on the Tenant page | A firm administrator sets the close date in the Adviser Portal. It cannot be changed here. |
| Close date line on the Ledger check page | Closed through 2026-03-31 UTC. A ledger repair is not stopped by the close date: a sale in the closed period whose stored cost already differs is restated too. |
| The check agrees | The ledger agrees: no holding differs and no cash balance was below 0. |
| No Account in `accounts` | No cash balance was below 0. |
| A fault, External account | A ledger repair cannot rebuild this holding. The firm corrects the history first: it reverses the transaction at the fault, or enters the one that is missing before it. |
| A fault, Custodial account | A ledger repair cannot rebuild this holding. A fault on a Custodial account is not expected. Report it. |
| A fault in the closed period | The fault is in the closed period (closed through 2026-03-31 UTC). It cannot be corrected until a firm administrator moves the close date back. |
| A cash step in the closed period | In the closed period. It cannot be corrected until a firm administrator moves the close date back. |
| Under the cash table | A ledger repair does not change cash. The firm corrects the history, for example by entering the deposit that is missing before that step. |
| Confirm, a Tenant or an Account | Repair 2 holdings of Acme Wealth? The cost of 3 sales or transfers out is restated to the cost of the walk, and the Holdings rows are written again. Every change is recorded. It cannot be undone here. |
| Confirm, one holding | Repair BBB in E2? The cost of 2 sales or transfers out is restated to the cost of the walk, and the Holdings row is written again. Every change is recorded. It cannot be undone here. |
| Result | Checked 4 holdings: 3 rebuilt, 1 not rebuilt, 0 unchanged. |
| Result with nothing rebuilt and nothing left | Nothing to repair. |
| Not rebuilt, `Unbalanced` | A reversed transaction and its reversal do not cancel on this holding. Report it. |
| A repair that fails | The repair did not finish. Accounts repaired before the failure stay repaired. The check below shows what is left; repair again to continue. |
| No record | No ledger replay has changed the ledger of this tenant. |
| No record for a filter | No ledger replay for this filter. |
| A record with no leg | No leg was restated. The Holdings row was written again from the legs. |
| 404 on the check | The tenant or the account was not found. |
| 404 on the records | The tenant, the account or the instrument was not found. |
| 404 on a record | This record was not found. |

---

## Points confirmed

Accepted 2026-11-30 as recommended. Each point states the choice, written into the sections above, and the alternative that was not taken.

1. **A portal spec of the Back Office, not a Feature Spec and not rows in the page contract.** Recommended: the cut changes no route, field, permission or table, so there is nothing for a Feature Spec to hold (roadmap §10.3). A file of its own, as the instruments pages have, could stay in `review` until it was confirmed; rows added to the accepted [back-office.md](back-office.md) would have been a build contract at once. Alternative: write the rows straight into back-office.md as `BO36` and on.
2. **Pages of their own under the Tenant, not a section of `/tenants/{id}/config`.** This refines roadmap PB1, which names a section of the configuration page. Recommended: the check reads every security leg and every cash leg of the Tenant on each call (ledger-check §6), and the configuration page loads every section when it opens and again after each write, so a report grant would run a ledger check. The routes follow the API: the check under the Tenant, the records as their own resource. Alternative: a section of the configuration page behind a "Run the check" button.
3. **The check runs when the page opens, and nothing is kept.** Recommended: the page exists to show the check, the read changes nothing, and "Check again" is the page's own address. It is also what the tests of this host can see. Alternative: an empty page with a "Run" button.
4. **One Account by a link.** Recommended: `?accountId=`, reached from the group heading. ledger-check R24 has the parameter, one Account is the natural first repair before a whole Tenant (ledger-replay point 3), and a narrowed check is the preview of the Account's repair. Alternative: the whole Tenant only.
5. **Groups per Account, and the steps under each holding, closed until opened.** Recommended: the answer is already in that order, the lists hold only what does not agree, and the steps are what lets a person check each figure by hand (ledger-check story 3). One read fills the page. Alternative: a page per holding for its steps.
6. **Repair at the three scopes of the route, each with a confirm step.** Recommended: roadmap PB2 names the three. A repair restates posted figures and no route puts a cost back, so it asks before it sends; "Disable" of this host does not, and can be undone by "Enable". Alternative: the Tenant scope only; or no confirm step.
7. **Repair is offered only where something can be rebuilt.** Recommended: a holding with a fault is never rebuilt (ledger-replay R9), so a button there would always answer "not rebuilt". The row says why and what the firm must do. Alternative: always offer it and let the answer say so.
8. **The result comes from the answer of the request, and then the check is read again.** Recommended: the answer is the only place that names a holding that was `Unbalanced`, and the second read shows what is left. Alternative: only read the check again.
9. **Records of every cause, on a page of their own, with a page per record.** Recommended: the list is the trace of every restatement of the Tenant (ledger-replay R24), and the platform team is its only reader today; a record caused by an entry or a reverse of the firm is as much a changed figure as a repair. Paging the records must not run the check again, so they are not on the Ledger check page. Alternative: a section of the Ledger check page; or records of cause `Repair` only.
10. **"The platform" for a record with no person, and the three cause labels.** Recommended: roadmap PB2 words it so. A record with no person is one that a flow caused (ledger-replay R20). Alternative: an empty cell.
11. **The close date on the Tenant page, and the note where the fault is listed.** This refines roadmap PB3, which puts the note on the Tenant page. Recommended: the Tenant page shows the date and who sets it; the Ledger check page marks the fault and the cash step that are booked in the closed period, because only there is it known that such a step exists. Alternative: one general note beside the date on the Tenant page.
12. **Ids as text and every time in UTC.** Recommended: the Back Office has no Account or Transaction page, and the id of a Transaction is the one in the address of the Adviser Portal, so the platform team can pass it to the firm. UTC is how this host shows every time, and it makes the closed period a comparison of two UTC values. Alternative: wait for the cross-tenant ledger pages and link to them.
13. **A sentence that says what the firm must do.** Recommended: for a fault, for cash below 0 and for a step in the closed period. The person who can correct the history is a TenantAdmin or an Adviser, who cannot read the check (roadmap LF4), so the platform team passes it on. Alternative: the figures only.
14. **No nav item, the acceptance ids are `BO-L`, the file is `back-office-ledger.md`, and no glossary term is added.** Recommended: both list pages need a Tenant, and the Tenant page is where a SystemAdmin already starts. "Ledger check", "Ledger repair", "Ledger replay", "Restatement", "Walk fault", "Close date" and "Closed period" are glossary terms already. Alternative: a "Ledger" nav item with a Tenant picker, as Instruments has.

### Found while writing

- **A page of this host loads its data twice.** The pages are prerendered and then run again on the circuit, and no page keeps the prerendered state. The ledger check is the heaviest read a page of this host makes, and it will run twice on a full page load. This cut does not change it; if it proves slow the fix is one for the host.
- **The tests of this host do not click.** They render a page with a `GET` against a stubbed API, and test the API client apart. So what a click does is asserted through the body the client sends and through the code that builds each sentence (Tests).
- **A SystemAdmin cannot read who closed a period, or why.** The close date changes are `period-close.manage` only. The Tenant page shows the date and nothing else.
- **The check does not show `Unbalanced`.** Such a holding is listed as `CostDiffers`, and only the answer of a repair names the reason (ledger-replay R10). So the result table is the only place the page can say it.
- **`costDifference` can be 0 for a holding that differs** (ledger-check, "Found while writing"). The row then reads "Cost differs" with a difference of "0.00 USD", and "Legs that differ" says why it is listed.
- **A repair runs inside the request** (ledger-replay R32), and the API client of this host has the default timeout of 100 seconds. A large first repair of a Tenant can pass it. The Accounts done stay done, and "Repair this account" is the smaller request.
- **The person who can reopen cannot see the fault.** period-close R27 gives the way out of a fault in a closed period: a reopening, the correction, a new close. All three are a TenantAdmin's. Since [tenant-admin-ledger-reads](../features/tenant-admin-ledger-reads.md) (roadmap LF4, accepted 2026-11-30) a TenantAdmin reads the check and the records of the firm too; a repair stays a SystemAdmin's.
- **[back-office.md](back-office.md) and the host disagree in two places.** Its Routes table has no row for `/custodian`, a page that BO31 describes and the host serves. BO30 says the Tenant page gains "Safekeeping accounts"; the section is on the configuration page. Reported here; this cut changes neither.

---

## Still open

- The same reads for a TenantAdmin in the Adviser Portal (roadmap PA7): [adviser-portal-ledger-check](../adviser-portal/adviser-portal-ledger-check.md) (accepted 2026-11-30). The server half is [tenant-admin-ledger-reads](../features/tenant-admin-ledger-reads.md) (roadmap LF4, accepted 2026-11-30), and the firm reads its own check. The sentences of point 13 can get shorter; this cut does not change them.
- Links from an Account and a Transaction id, when the Back Office gets its cross-tenant ledger pages.
- A check of every Tenant, and a mark on the `/tenants` list for a Tenant that does not agree. Both need a stored result, which [tenant-admin-ledger-reads](../features/tenant-admin-ledger-reads.md) does not add.
- Keeping the prerendered state of a page of this host, so that a page loads its data once.

---

## Changes to other docs

Made when this file was accepted (2026-11-30). Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [back-office.md](back-office.md) | Current slice: the pages of this file. Routes: the three rows, pointing here. Tenants: the close date line (BO-L2). A section "Ledger check, ledger repair and the close date" that points here. Later slices: "Cross-tenant ledger inspection" stays. History row |
| [README.md](README.md) | The row of this file: accepted |
| [features/ledger-check.md](../features/ledger-check.md) | §9 and "Still open": the Back Office page is this file |
| [features/ledger-replay.md](../features/ledger-replay.md) | §9 and "Still open": the Back Office pages are this file |
| [features/period-close.md](../features/period-close.md) | §9: the Back Office shows the close date, read only, and marks a fault in the closed period |
| [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) | §10.2 PB1 to PB3 and §10.3 step 2: accepted. PB1: pages of their own. PB3: the note is on the Ledger check page |
| [docs/README.md](../README.md) | The roadmap row: step 2 of §10.3 accepted |

---

## History

What changed in this file after it was accepted. The text of each change is in git.

| Date | With | Change |
| --- | --- | --- |
| 2026-12-27 | [back-office-managed-funds.md](back-office-managed-funds.md) | An account of a managed fund on the four pages, named with its fund; on the Ledger check page the unit registers checked and those that differ (its BO-F10, BO-F11). Accepted, landed 2026-12-27 |
