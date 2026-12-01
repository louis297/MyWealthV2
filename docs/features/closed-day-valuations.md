---
title: Stored valuations of closed days
status: accepted
phase: 3
language: en
owner: ""
created: 2026-11-30
last_updated: 2026-12-01
related:
  - ../roadmaps/ledger-replay-roadmap.md
  - ../roadmaps/valuation-roadmap.md
  - ../future-plans.md
  - period-close.md
  - valuation-run.md
  - account-valuation.md
  - cost-on-a-past-day.md
  - valuation-history.md
  - backdated-entries.md
  - ledger-check.md
  - accounts.md
  - account-custody-mode.md
  - custody-modes.md
  - posting.md
  - net-worth.md
  - closed-tax-year.md
  - ../adviser-portal/adviser-portal-period-close.md
  - ../adviser-portal/adviser-portal-valuation-of-a-day.md
  - ../backoffice/back-office.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
---

# Stored valuations of closed days

Follow-up **LF1** of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.1, the first half of step 5 of its §10.3. It is the follow-up that [period-close](period-close.md) R11 and [valuation-run](valuation-run.md) §2 name, and it answers [valuation-roadmap.md](../roadmaps/valuation-roadmap.md) **Q6** again: an External account is stored, for its closed days.

Today the valuation run stores Custodial accounts only (valuation-run R2). An External account is valued on read, because a caller could date an entry into any past day, so a stored day could stop matching the ledger. Since period close that is no longer true for a closed day: no Transaction is booked in the closed period and none booked there is reversed by hand, so the position and the cost of a closed day of an External account no longer change (period-close R25). But the close date can still move back, to any date (period-close R11).

This slice does two things. The valuation run stores each closed day of each External account, with the row and the rules it has for a Custodial account. And a reopening gets a floor: the close date cannot move back to before a day that is stored for an External account. A stored valuation is never changed (valuation-run R10), so the close under it must stay.

New: script `0069_closed_day_valuations.sql`, which drops one CHECK. Changed: the valuation run and its daily job; `Account.MarkValued`; `Tenant.ChangeCloseDate` and `POST /period-close/changes`, which gets one more 400; the two stored valuation reads and `valuedThrough` on the account item, which now answer for an External account. No route, permission, problem code, domain event, `TransactionType`, port, job, setting or portal page. No posted row is changed.

**Status is `accepted` (2026-11-30).** The fourteen points of §11 were confirmed on 2026-11-30, every one as recommended. They are written into the rules. The changes to the docs listed in §12 were made when it was accepted. It is a build contract. Landed 2026-11-30.

Notes from landing:

- §5: `ValuationRules.FirstDay(custodyMode, created, earliestBookedAt)` and `ValuationRules.LastDay(custodyMode, status, throughDate, closedThrough, closureCompletedAt, firstDay, latestBookedAt)` are in `src/Domain/Valuations/ValuationRules.cs`. `LastDay` takes the first day as well, which a Closed External account with no Transaction ends on (R5); it answers none for an External account with no close date. `Account.MarkValued(day, closedThrough)` takes the close date; a Custodial account passes none and does not read it. `Tenant.ChangeCloseDate(closedThrough, note, lastFinalDay, storedThrough, changedBy, changedAt)`: the floor is checked after the same-date and last-final-day checks and before the note check. When a reopening has no note and is under the floor, the floor's message is the one sent (period-close R34 leaves the order open).
- §6.1: the script drops `CK_Accounts_ValuedThrough` only while it exists, so a second apply changes nothing.
- §7: `StoreAccountValuations` works out the first and the last day of an External account from a plain read of the close date and the least and greatest `BookedAt` of the Transactions with a cash or a security leg on the Account. Each day's database transaction then reads the close date again with `ClosedPeriodGuard.ReadAsync` after `LockAccountAsync`, and a day after it stops the account without a failure (R7). `RunValuations` takes every Account of the Tenant. `ValuationRunJob` takes a Tenant with an Account that is Custodial, or any Account when the Tenant has a close date. `ChangeCloseDate` reads the stored-through date as the greatest `ValuedThrough` of the Tenant's External accounts with a query on `IApplicationDbContext.Accounts`, so the port gains no member. `LockTenantAsync` takes `XLOCK, ROWLOCK, HOLDLOCK` in place of `UPDLOCK, ROWLOCK`; only `ChangeCloseDate` calls it.
- §10: the domain cases are `Valuations/ValuationDaysTests`, `Valuations/AccountValuedThroughTests` and `Entities/TenantCloseDateTests`. The functional cases are `Valuations/ClosedDayValuationRunTests` (examples 1 and 3, the manual run, the `NegativeQuantity` day), `Valuations/GetStoredValuationsTests` and `Valuations/StoredValuationAccessTests` (R19, R20), `PeriodClose/ReopenFloorTests` (example 2) and `Valuations/ClosedDayStoredEqualsReadTests` (R9, R10). They share the world `Valuations/ClosedDayWorld`. The job cases are in `Infrastructure.IntegrationTests` `AppliedSchema/ValuationRunJobTests`, and the schema cases in `AppliedSchema/StoredValuationsSchemaTests`.
- The tests of the reads (R19, R20) and of R9, R10 were green as written: the reads have no branch on the custody mode, and the guards of period close already held. The read tests failed before the run stored External accounts. The late price row of R10 is inserted for Saturday 21 March, which has no bar and was valued with the bar of 20 March. The `NegativeQuantity` day is made by a direct update of the quantity of the sale of 20 March, as a row posted before the entry check.
- Not tested: a store and a reopening at the same time ("Found while writing"). The lock order is the one every entry uses, the Account row first and then the Tenant row.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| A closed day of an External account | Valued on each read; differs when a price row is inserted later | Stored once by the valuation run, with the price and the rate each line used, and never changed (R8, R9). The read equals it while the day stays closed ([closed-day-market-data](closed-day-market-data.md) R11) |
| A day of an External account that is not closed | Valued on read | Unchanged: valued on read, never stored (R3) |
| The advisory fee | — | A stored closed day of an External account is no fee base: an External account is never accrued ([advisory-fee-accrual](advisory-fee-accrual.md) R18) |
| An External account of a Tenant with no close date | Valued on read | Unchanged (R3) |
| `GET /accounts/{id}/valuations` of an External account | An empty page | Its stored days (R19) |
| `valuedThrough` of an External account | Always `null` | The last day stored, at most the close date (R6, R20) |
| A reopening | To any date, or to none (period-close R11) | Not to before a stored day of an External account: 400 (R15) |
| A wrong close | Undone at any time by a reopening | Undone until the next valuation run stores its days (R17) |
| A Custodial account | Stored through the last final day | Unchanged (R2) |
| Funds under management, net worth, the Adviser Balances Report | — | Unchanged. Reading the new rows is a follow-up to each (R22) |

The rule that distinguishes this slice: a stored valuation is made only for a day that can no longer change. For a Custodial account that is a day that is not open. For an External account it is a closed day, and the close must then stay closed.

### 1.1 Worked examples

Roadmap W10 asks for worked examples before the spec. The figures are made up; the tests use them as written. All times are UTC, and every hand entry is booked at 01:00 of its day. There is no fee. Accounts E1 and E2 are External accounts in USD; `TTT` is quoted in USD, so a line needs no rate. K1 is a Custodial account. All are in one Tenant, which has no close date at the start.

**Example 1: a close, and the run after it.** E1 was created on the platform on Thursday 5 March 2026. Its first two entries were typed in that day with earlier dates. E2 was created on Monday 6 April.

| # | Account | `bookedAt` | Transaction | Cash after | `TTT` after |
| --- | --- | --- | --- | --- | --- |
| H1 | E1 | Mon 2 Mar 2026 | `TransferIn` 5,000 | 5,000 | |
| H2 | E1 | Tue 3 Mar | `Buy` 100 at 10.00 | 4,000 | 100, cost 1,000 |
| H3 | E1 | Fri 20 Mar | `Sell` 40 at 15.00 | 4,600 | 60, cost 600 |
| G1 | E2 | Mon 6 Apr | `TransferIn` 2,000 | 2,000 | |
| H4 | E1 | Tue 14 Apr | `Sell` 20 at 16.00 | 4,920 | 40, cost 400 |

`TTT` closes at 10.20 on 3 March, 15.10 on 20 March, 15.50 on 31 March and 16.20 on 14 April. Every other weekday has a bar too; their prices do not matter here.

| When | What happens | E1 `valuedThrough` | E2 `valuedThrough` |
| --- | --- | --- | --- |
| Thu 9 Apr 13:00 | The daily run, through Tue 7 Apr. The Tenant has no close date: K1 gets its day, E1 and E2 get nothing (R3) | `null` | `null` |
| Fri 10 Apr 09:00 | A TenantAdmin closes through 31 March (period-close example 3, C1) | `null` | `null` |
| Fri 10 Apr 13:00 | The daily run, through Wed 8 Apr. K1: one day. E1: every day from 2 March to 31 March, 30 days (R4, R5). E2: nothing, its first day is 6 April | 31 Mar | `null` |
| Sat 11 Apr 13:00 | The daily run. E1 is valued through the close date: nothing | 31 Mar | `null` |

Four of the stored days of E1:

| Day | Cash | `TTT` quantity | Price | Value | Total | Cost of the day | Unrealised gain |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Mon 2 Mar | 5,000.00 | none | | | 5,000.00 | | |
| Tue 3 Mar | 4,000.00 | 100 | 10.20 | 1,020.00 | 5,020.00 | 1,000.00 | 20.00 |
| Fri 20 Mar | 4,600.00 | 60 | 15.10 | 906.00 | 5,506.00 | 600.00 | 306.00 |
| Tue 31 Mar | 4,600.00 | 60 | 15.50 | 930.00 | 5,530.00 | 600.00 | 330.00 |

The first stored day is 2 March, three days before the account was created on the platform: an External account can hold history from before that day (R4). The run item of Friday 10 April has `accountsProcessed` 2 (K1 and E1) and `daysValued` 31.

**Example 2: the floor.** The Tenant of example 1, from Monday 20 April on.

| # | Made on | Request | Close date before | Result | Close date after |
| --- | --- | --- | --- | --- | --- |
| | Mon 20 Apr | `closedThrough` `2026-02-28`, note "Sale of 20 March has the wrong quantity" | 31 Mar | 400 `errors.ClosedThrough`: E1 is stored through 31 March (R15). In period-close example 3 this request is C2, and it was accepted | 31 Mar |
| | Mon 20 Apr | `closedThrough` `null`, with a note | 31 Mar | 400, the same message | 31 Mar |
| F1 | Fri 8 May 09:00 | `closedThrough` `2026-04-30` | 31 Mar | 201, a close. A close has no floor | 30 Apr |
| F2 | Fri 8 May 09:30 | `closedThrough` `2026-03-31`, note "April is not reconciled yet" | 30 Apr | 201, a reopening. No External account has a stored day after 31 March yet | 31 Mar |
| F3 | Fri 8 May 10:00 | `closedThrough` `2026-04-30` | 31 Mar | 201 | 30 Apr |
| | Fri 8 May 13:00 | The daily run, through Wed 6 May. E1: 1 April to 30 April, 30 days. E2: 6 April to 30 April, 25 days | | E1 and E2 are valued through 30 April | 30 Apr |
| | Mon 11 May | `closedThrough` `2026-04-15`, with a note | 30 Apr | 400: stored through 30 April | 30 Apr |

The stored day of 14 April of E1 has cash 4,920.00, 40 `TTT` at 16.20, value 648.00, total 5,568.00, cost 400.00 and an unrealised gain of 248.00.

The mistake of the first row is still corrected, in the open period: an adjustment request on E1, or a `Buy` of 10 at 15.00 with a date in the open period. The stored days of March keep the sale of 40.

**Example 3: a Closed account.** External account E3 of the same Tenant holds 300.00 from 12 January 2026. On 16 March a `CloseOut` of 300.00 brings its cash to 0, and it is closed the same day. In the run of Friday 10 April it is stored from 12 January to 16 March, the day of its last Transaction, and not for 17 to 31 March (R5). The day of 16 March is an empty day: cash 0, no line, complete.

What the examples show:

- **Closed days only.** Without a close date nothing is stored for an External account, and a day after the close date is never stored (example 1).
- **The first day follows the ledger, not the day the account was created** (example 1).
- **A reopening stops at a stored day.** Before the run stores the days of a close, the close can be undone. After it, the date cannot move back past them (example 2).
- **The correction is a new entry in the open period,** as it is on a Custodial account (example 2).
- **A Closed account ends at its last Transaction** (example 3).

---

## 2. Scope

**In**

- Domain: `Account.MarkValued` on an External account; `Tenant.ChangeCloseDate` with the floor; `ValuationRules.FirstDay` and `ValuationRules.LastDay` for both custody modes
- Application: `StoreAccountValuations` and `RunValuations` for an External account; `ChangeCloseDate` reads the floor; `GetStoredValuations`, `GetStoredValuation` and the account reads need no rule of their own
- Infrastructure: the daily job starts a run for a Tenant that has a close date and an External account
- Script: `database/schema/0069_closed_day_valuations.sql`
- HTTP: one more 400 on `POST /period-close/changes`; no new route
- Tests listed in §10

**Out**

- Storing a day of an External account that is not closed, and storing anything for a Tenant with no close date (R3)
- Changing or deleting a stored valuation, for any reason, and a command that removes stored days to lower the floor (R18)
- A waiting time between a close and the run that stores its days (R17; §11 point 7)
- A net worth series or a net worth of a past day that counts External accounts ([valuation-history](valuation-history.md), "Still open"). The rows it would read exist after this slice
- Funds under management: they are the Custodial accounts by definition, and do not change
- The Adviser Balances Report of a past date reading a stored day of an External account (valuation-history R17). It keeps the valuation read
- A guard on a price or a rate row inserted later for a closed day (roadmap LF3): [closed-day-market-data](closed-day-market-data.md) (accepted 2026-12-01). Since then such a row no longer makes the valuation read differ from the stored day
- The ledger check for a TenantAdmin before a close (roadmap LF4)
- A close that the platform makes by itself, and a close date per Account
- Portal pages: the chart and the stored day of an External account, and a line about the floor on the Period close page (§9)

---

## 3. Stories

1. As the platform I store the value of every External account for every closed day, once, so that a later read of that day gives the same figures.
2. As a TenantAdmin I close a period and find the daily values of my Customers' outside accounts stored for it the next day.
3. As an Adviser or a Customer I read the stored daily values of an External account I may read, up to the close date of the firm.
4. As a TenantAdmin I undo a wrong close the same morning, before the daily run has stored its days.
5. As a TenantAdmin I cannot move the close date back to before a day that is stored (400). The message names the day. I correct with a new entry in the open period.
6. As a SystemAdmin I run the valuations of a Tenant by hand after a close, and the External accounts are stored at once.
7. As a developer I compare a stored day of an External account with the valuation read of the same day, and they agree while the day stays closed: a price or a rate row inserted after the day was closed is left out of the read ([closed-day-market-data](closed-day-market-data.md) R11).
8. As an Adviser I cannot read the stored valuations of another Adviser's Customer, and a firm cannot read another firm's (404).

---

## 4. Rules

### 4.1 Access, and what stays

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission. The stored valuation reads take `accounts.read` with the Account's scope (valuation-run R1). The runs take `valuation-runs.read` and `valuation-runs.start`. A change of the close date takes `period-close.manage` (period-close R1). Missing / dead Bearer → 401, never 302. Policy fail → 403. An Account, a run or a record of another Tenant, or a missing id → 404. Ids are `PublicId`. |
| R2 | **What stays.** Every rule of [valuation-run](valuation-run.md) holds for a Custodial account as it is: its days, the last final day, `valuedThrough`, what is stored, and that it is never changed. Every rule of [account-valuation](account-valuation.md) holds: this spec adds no valuation rule. Every rule of [period-close](period-close.md) holds but R11, which R15 here replaces. |

### 4.2 The days of an External account

| ID | Rule |
| --- | --- |
| R3 | **Closed days only.** A day `d` of an External account is stored only when it is a closed day of its Tenant: `d ≤ closedThrough` (period-close R5). A Tenant with no close date has no closed day, so nothing is stored for its External accounts. A close date is not later than the last final day when it is set (period-close R7), and the last final day never moves back, so a closed day is always a final day (valuation-run R4). This answers valuation-roadmap Q6 again: an External account is stored where its past cannot change (roadmap H7). |
| R4 | **The first day.** The first day of an External account is the earlier of the UTC date of `Accounts.Created` and the UTC date of the earliest `bookedAt` of a Transaction with a leg on the Account, a reversed one and a Reversal too. A caller can date an entry before the day the Account was created on the platform (backdated-entries R5), so the ledger of an External account can start before that day (example 1). The first day of a Custodial account stays the UTC date of `Accounts.Created` (valuation-run R3). |
| R5 | **The last day.** For a run through date `D`, the last day of an External account is the earlier of `D` and the close date. For a Closed External account it is also not later than the UTC date of the latest `bookedAt` of a Transaction with a leg on the Account, or its first day when it has none. A Closed account has cash 0 and no holding (accounts R16) and takes no new Transaction (posting R6), so every later day is empty (example 3). An account that is Open again goes on from the day after its `valuedThrough`, and the days it was Closed are stored as empty days, as for a Custodial account. The status of the Customer and of the Tenant is not read. |
| R6 | **Valued through.** valuation-run R5 holds for an External account: the days are stored in order, without a gap, and `valuedThrough` moves one day forward with each stored valuation. It is never after the close date of the Tenant (R7, R15). Custody mode cannot change (account-custody-mode R2), so an Account never moves from one rule to the other. |

### 4.3 Storing a day

| ID | Rule |
| --- | --- |
| R7 | **Under two locks.** A day `d` of an External account is stored as valuation-run R6 says, with one more step. In the database transaction of the day, after the Account row is locked, the platform reads the close date with the shared lock on the Tenant row and keeps it until the database transaction ends (period-close R15). When `d` is after the close date, or there is none, it stores nothing and stops the account. So a store and a reopening never pass each other: the store is committed before the reopening reads the floor, or it sees the new date (R16). The Account row is locked first, then the Tenant row, as every entry does. A Custodial account takes no lock on the Tenant row. |
| R8 | **The same row.** What is stored is what valuation-run R8 says, in the same two tables: the valuation as `ValueAccount` returned it for the day, with each line, the price and the rate rows it read, and the five cost fields of [cost-on-a-past-day](cost-on-a-past-day.md) R21. An empty day and an incomplete day are stored (valuation-run R9, R11). A cash balance below 0 and a line with a quantity below 0, which rows posted before the entry check can leave (account-valuation R8), are stored as the read gives them: the cash as it is, the line `NegativeQuantity` with no value, the day incomplete. A line whose walk has a fault is stored with `costStatus` `WalkFault` and no cost. Such a day is not valued again. |
| R9 | **Never changed.** valuation-run R10 holds for a stored day of an External account. Why that is safe: while a day is closed, no Transaction is booked on or before it (period-close R13) and none booked there is reversed by hand (period-close R20), and no flow reverses a Transaction of an External account. The cost of a day reads facts only, so a ledger replay that restates a closed leg does not change it (cost-on-a-past-day R12, period-close R26). So the position and the cost of the day stay what was stored, as long as the day stays closed, and R15 keeps it closed. |
| R10 | **Equal to the read.** At the moment it is stored, a stored day equals `GET /accounts/{id}/valuation?date=` of that Account and day. Afterwards they stay equal: a missing price or rate row inserted later (market-data-history R4) is a late row for the closed day, and the read leaves it out ([closed-day-market-data](closed-day-market-data.md) R5, R11). The floor keeps the day closed (R15), so the two are equal for good. The rule of the ex-date (account-valuation R18) reads entitlement postings, which an External account does not have. |

### 4.4 The valuation run

| ID | Rule |
| --- | --- |
| R11 | **One run for both custody modes.** A valuation run for a Tenant and a through date `D` takes every Account of the Tenant, in `Id` order, whatever its status. A Custodial account is valued through `D` (valuation-run R6). An External account is valued through its last day (R5), which needs a close date. The run has no new field and no new trigger; its four counts cover both custody modes. An External account with no day to value is not counted, as today (valuation-run R13). |
| R12 | **Daily job.** The job `valuation-run` starts a run for every Tenant that has at least one Custodial account, or a close date and at least one External account. Time, queue, through date and failure handling stay as valuation-run R14 says. |
| R13 | **Manual run.** `POST /valuation-runs` is unchanged (valuation-run R15). `throughDate` bounds an External account as it bounds a Custodial one: with a `throughDate` before the close date, the External accounts are stored through `throughDate`. No option stores a day that is not closed. |
| R14 | **The run after a close.** The first run after a close stores every closed day of each External account that is not stored yet, from its first day (R4). That can be years of days for an account with old history. Each day is its own database transaction (valuation-run R6), so a failure keeps the days already stored, and the next run goes on (valuation-run R12). A day before the first stored price of an Instrument stores that line as `NoPrice` (valuation-run R16). The daily job runs at 13:00 UTC, so the days of a close made in the morning are stored the same day; a SystemAdmin can store them at once with a manual run. |

### 4.5 The floor on a reopening

| ID | Rule |
| --- | --- |
| R15 | **The floor.** The **stored-through date** of a Tenant is the latest `valuedThrough` of its External accounts, or none when no External account has one. A reopening to a date earlier than the stored-through date, or to `null` while there is one, → 400 `errors.ClosedThrough` with the message of R25. Nothing is written. A reopening to the stored-through date itself, or to a later date, is accepted. A close has no floor. The `valuedThrough` of a Custodial account is not read: its stored days do not rely on the close date. This replaces period-close R11, which said that a reopening needs no check. |
| R16 | **Read under the exclusive lock.** The change command reads the stored-through date after it holds the Tenant row exclusively, in the same database transaction as the change. A store of an External day holds the shared lock on that row until it commits (R7). So no day after the new close date is stored while the command decides, and the invariant of R6 has no gap. |
| R17 | **A close becomes final when its days are stored.** After a run has stored an External account through the close date, that close date cannot move back. In normal running that is the next daily job, at 13:00 UTC: a wrong close can be undone until then, and not afterwards (example 2). This narrows roadmap Q9, which gave a way out of a wrong close at any time. A Tenant with no External account, or whose External accounts have no stored day, has no floor and reopens as before. |
| R18 | **No way under the floor.** No command removes a stored valuation or moves `valuedThrough` back (valuation-run R10, roadmap W8). A mistake in a closed and stored period is corrected by a new entry in the open period: a hand entry dated there, or an adjustment request ([adjustments](adjustments.md)). A holding whose walk has a fault in such a period can no longer be repaired by entering the missing Transaction (period-close R27): its cost stays not known, and a new entry or reverse on it stays refused (backdated-entries R17). A person runs the ledger check before a close for this reason; it is advice, not a rule (period-close R10). The person who closes, a TenantAdmin, reads the check of the Tenant ([tenant-admin-ledger-reads](tenant-admin-ledger-reads.md)). A broken trade held with `PeriodClosed` in a closed and stored period is corrected with an adjustment too: the reopening that a try needs is refused ([broken-trade-retry](broken-trade-retry.md) example 3). |

### 4.6 Reads, existing data and refusals

| ID | Rule |
| --- | --- |
| R19 | **The stored valuation reads.** `GET /accounts/{id}/valuations` and `GET /accounts/{id}/valuations/{date}` answer the stored days of an External account, with the items of valuation-run R17 and R18. An External account with no stored day answers an empty page, and a day that is not stored → 404, as today. Whoever may read the Account sees every field, the Customer too. |
| R20 | **The account item.** `valuedThrough` is the last day stored, for an Account of either custody mode; `null` before the first. |
| R21 | **The valuation read does not change.** `GET /accounts/{id}/valuation?date=` works a day out from the ledger, the prices and the rates as they stand, for any day, stored or not (account-valuation R20). |
| R22 | **Other reads do not change.** The funds under management series counts Custodial accounts only (valuation-history R4). Net worth is a figure of now. The Adviser Balances Report of a past date keeps the valuation read for an External account (valuation-history R17). The run item and the Tenant item keep their fields. The portal pages showed no stored day of an External account until a page row said so; [adviser-portal-closed-day-valuations](../adviser-portal/adviser-portal-closed-day-valuations.md) is that row (§9). What each does with the new rows is a follow-up to its own spec. |
| R23 | **A close stores nothing.** `POST /period-close/changes` writes the date and its record, as before (period-close R28). The run stores, later. A close still reads no ledger (period-close R10). |
| R24 | **Existing data.** No posted row and no stored valuation is changed. The script drops one CHECK. No day is stored by the deploy. A Tenant that already has a close date gets the closed days of its External accounts stored by the first run after the deploy, and has its floor from then on (R17). |
| R25 | **Refusals.** One refusal is added, a 400 with the message below under `errors.ClosedThrough`. No problem code. Nothing is written. The date is a UTC date. |

Message of R25:

| Rule | Case | Key | Message |
| --- | --- | --- | --- |
| R15 | A reopening to before the stored-through date, or to `null` | `ClosedThrough` | `The close date cannot move back before 2026-03-31 (UTC): valuations of External accounts are stored through that day.` |

Policies: none new.

---

## 5. Domain

The names of new members are working names; the landing notes fix them.

| Type | Kind | Change |
| --- | --- | --- |
| `Account` | Aggregate (existing) | `MarkValued(day, closedThrough)`: on a Custodial account as today. On an External account it also needs `day ≤ closedThrough`; with no close date it throws (R3, R6). `ValuedThrough` can be set on either custody mode |
| `Tenant` | Aggregate (existing) | `ChangeCloseDate` gains `storedThrough`, a date or none. A reopening to a date before it, or to none while it is set, throws `CloseDateChangeException` with the field `ClosedThrough` (R15). A close does not read it |
| `ValuationRules` | Static (existing) | `FirstDay(custodyMode, created, earliestBookedAt)` (R4) and `LastDay(custodyMode, status, throughDate, closedThrough, closureCompletedAt, latestBookedAt)` (R5; valuation-run R3 for a Custodial account). They read no clock and no store |
| `StoredValuation`, `StoredValuationLine`, `ValuationRun` | Existing | No change. A stored valuation does not say which custody mode its Account has |
| `ClosedPeriod`, `CloseDateChange`, `LedgerDay` | Existing | No change |
| `AccountValuation`, `ValueAccount`, `HoldingWalk` | Existing | No change |

```text
one External account, run through D  (D <= LastFinalDay(today))               (R3-R7)
  no close date                                 nothing
  first = min(day of Created, day of the earliest bookedAt)
  last  = min(D, closedThrough)                 Open
        = min(D, closedThrough,
              max(first, day of the latest bookedAt))   Closed
  for d = (ValuedThrough + 1, or first) .. last:
      one database transaction:
          lock the Account row
          read closedThrough with the shared lock on the Tenant row
          d > closedThrough, or none ?  -> stop
          ValuedThrough still d - 1 ?   no -> stop
          v = ValueAccount.ForDayAsync(account, d)
          StoredValuation.From(v) + its lines
          Account.MarkValued(d, closedThrough)

change of the close date                                                       (R15, R16)
  hold the Tenant row exclusively
  storedThrough = the latest ValuedThrough of the Tenant's External accounts
  a reopening to before storedThrough, or to none   refused
  everything else                                   as period-close R7, R8
```

Invariants:

- No stored valuation of an External account is of a day after the close date of its Tenant. Held by R7, R15 and R16.
- A Tenant with a stored valuation of an External account has a close date.
- The stored valuations of an Account of either custody mode cover every day from its first day to `ValuedThrough`, without a gap (valuation-run §5).
- No Transaction is booked on or before a stored day of an External account after that day was stored. Held by the first invariant and period-close R13.
- A stored valuation is never changed (valuation-run §5).

Domain events: none.

[domain-model.md](../domain-model.md) has the new members (§12).

---

## 6. Database

Forward only. Do not add EF migrations.

### 6.1 Script `0069_closed_day_valuations.sql`

| Table | Change | Index / FK |
| --- | --- | --- |
| `Accounts` | Drop `CK_Accounts_ValuedThrough` (`ValuedThrough IS NULL OR CustodyMode = 1`), so that an External account can be valued through a day | None |
| `StoredValuations`, `StoredValuationLines`, `ValuationRuns` | No change | None |
| `Tenants`, `CloseDateChanges` | No change | None |

The floor is not a constraint: a CHECK cannot read another table. It is held by R15 and R16.

The stored-through date is read as the greatest `ValuedThrough` of the External accounts of one Tenant. A Tenant has few Accounts next to its legs, and a change of the close date is rare. No index is added.

The first day and the last day of an External account read the least and the greatest `BookedAt` of the Transactions with a leg on the Account. The legs are indexed by `AccountId` (account-valuation §6). No index is added.

Size: one `StoredValuations` row per External account and closed day, and one line per holding of the day, as for a Custodial account (valuation-run §6.1). The first run after a close can write many days at once (R14).

[database-design.md](../database-design.md) no longer has the CHECK (§12).

---

## 7. Application use cases

| Kind | Name | Change |
| --- | --- | --- |
| Service | `StoreAccountValuations` (existing) | `ValueThroughAsync` takes an External account: R4–R8. It reads the earliest and the latest `bookedAt` of the Account, and reads the close date with `ClosedPeriodGuard.ReadAsync` inside each day's database transaction, after the Account lock (R7). A Custodial account runs as today |
| Service | `RunValuations` (existing) | Takes every Account of the Tenant, not the Custodial ones only (R11) |
| Job | `ValuationRunJob` (existing, Infrastructure) | The Tenants of R12 |
| Command | `ChangeCloseDate` (existing) | Holds the Tenant row exclusively, reads the stored-through date and passes it to `Tenant.ChangeCloseDate` (R15, R16). Today the command takes an update lock, which a shared reader passes; see "Found while writing" |
| Command | `StartValuationRun` (existing) | No change (R13) |
| Query | `GetStoredValuations`, `GetStoredValuation`, `GetAccounts`, `GetAccountById` (existing) | No rule changes. They answer what is stored (R19, R20); a branch on the custody mode, if one exists, goes |
| Query | `GetAccountValuation`, `GetFundsUnderManagement`, the Adviser Balances generator (existing) | No change (R21, R22) |
| Port | `IApplicationDbContext` (existing) | Gains a read of the stored-through date of a Tenant, and an exclusive lock on the Tenant row if `LockTenantAsync` does not become one |

Where each rule lives:

| Rule | Where |
| --- | --- |
| The first and the last day (R4, R5) | `ValuationRules`, with the dates `StoreAccountValuations` reads |
| Closed days only (R3, R6) | `Account.MarkValued`, and the check in `StoreAccountValuations` under the lock |
| The two locks (R7) | `StoreAccountValuations`, with `LockAccountAsync` and `ClosedPeriodGuard.ReadAsync` |
| The floor (R15) | `Tenant.ChangeCloseDate` |
| The exclusive lock (R16) | `ChangeCloseDate` and the Infrastructure lock |
| Which Tenants get a daily run (R12) | `ValuationRunJob` |

---

## 8. API

No new route.

| Method | Route | Rule from this spec |
| --- | --- | --- |
| POST | `/period-close/changes` | A reopening to before the stored-through date, or to `null` while there is one → 400 `errors.ClosedThrough` (R15) |
| GET | `/accounts/{id}/valuations`, `/accounts/{id}/valuations/{date}` | Answer the stored days of an External account (R19) |
| GET | `/accounts`, `/accounts/{id}` | `valuedThrough` can be set on an External account (R20) |
| POST | `/valuation-runs` | The run also stores the closed days of External accounts, up to `throughDate` (R11, R13) |
| GET | `/valuation-runs`, `/valuation-runs/{id}` | The counts cover both custody modes (R11) |

### 8.1 Bodies

No body changes its shape.

`GET /accounts/{id}/valuations?from=2026-03-20&to=2026-03-20` of E1, after the run of Friday 10 April (example 1):

```json
{
  "items": [
    { "date": "2026-03-20", "currency": "USD", "cash": 4600.00, "holdingsValue": 906.00, "total": 5506.00, "complete": true, "unvaluedCount": 0 }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 1
}
```

The account item of E1 (other fields unchanged): `"custodyMode": "External"`, `"valuedThrough": "2026-03-31"`.

The run item of Friday 10 April:

```json
{
  "id": "<run publicId>",
  "throughDate": "2026-04-08",
  "trigger": "Scheduled",
  "ranBy": null,
  "startedAt": "2026-04-10T13:00:01Z",
  "completedAt": "2026-04-10T13:00:04Z",
  "accountsProcessed": 2,
  "accountsFailed": 0,
  "daysValued": 31,
  "daysIncomplete": 0
}
```

### 8.2 Errors

No problem code. The refused reopening of example 2:

```json
{
  "status": 400,
  "errors": {
    "ClosedThrough": ["The close date cannot move back before 2026-03-31 (UTC): valuations of External accounts are stored through that day."]
  }
}
```

Cross-tenant or wrong-collection id → **404**, not 403.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

None in this slice.

- **Adviser Portal, Period close page** ([adviser-portal-period-close](../adviser-portal/adviser-portal-period-close.md)). A refused reopening shows the message of R25 under the date, as every 400 with `errors.ClosedThrough` does (its CL7). Since [adviser-portal-closed-day-valuations](../adviser-portal/adviser-portal-closed-day-valuations.md) (accepted 2026-12-01) the page works out the stored-through date from the list of External accounts, names it, bounds the date of a reopening by it, and says when the next valuation run starts (SD9–SD16).
- **Both portals, the account page and "Value on a day".** An External account that has a stored day gets the chart of D109 and C47, and "Value on a day" shows the stored valuation of a stored day of either custody mode ([adviser-portal-closed-day-valuations](../adviser-portal/adviser-portal-closed-day-valuations.md) SD1–SD8, C59, C54).
- **Back Office.** The "Valuation runs" section (BO34, BO35) does not change. Its counts cover both custody modes.

The page work is rows PA10 and PC3 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.2, written in [adviser-portal-closed-day-valuations](../adviser-portal/adviser-portal-closed-day-valuations.md) (accepted 2026-12-01). Both BFFs already proxy the prefix `/accounts`, and the Adviser Portal BFF the prefix `/period-close`.

### 9.1 Seeds and hosting

No change to `TestSeed`, the demo seed, AppHost or the VPS. No seed gives a Tenant a close date, so no seeded External account is stored. The first daily run after the deploy stores the closed days of the External accounts of a Tenant that a person has closed (R24).

---

## 10. Tests

| Project | Assert |
| --- | --- |
| Domain.UnitTests (`Valuations/ValuationDaysTests`) | R4: the first day of E1 is 2 March with `Created` on 5 March; with no Transaction it is the day of `Created`; a Custodial account ignores the earliest `bookedAt`. R5: the last day is the earlier of the through date and the close date; none with no close date; a Closed External account ends at the day of its latest Transaction (example 3), or at its first day with none; a Custodial account as valuation-run R3 |
| Domain.UnitTests (`Valuations/AccountValuedThroughTests`) | R6: an External account is marked through a closed day; a day after the close date and a mark with no close date throw; the order rule of valuation-run R5 holds for both custody modes |
| Domain.UnitTests (`Entities/TenantCloseDateTests`) | R15: the rows of example 2 as calls: a reopening to before the stored-through date and to none are refused with the field `ClosedThrough`; a reopening to the stored-through date itself is accepted; a close is accepted whatever the stored-through date; with no stored-through date every row of period-close example 3 is as before |
| Application.FunctionalTests (`Valuations/ClosedDayValuationRunTests`) | Example 1 as a sequence of runs, with the clock of the run: no close date stores nothing for E1 and E2; after the close, E1 has 30 stored days with the four rows of the table, the cost fields too, and `valuedThrough` 31 March; E2 has none; the run item has the counts of §8.1; a repeat run stores nothing. A manual run with a `throughDate` before the close date stores through `throughDate`. Example 3. A day with a `NegativeQuantity` line is stored incomplete. A Tenant with only External accounts and a close date gets a run from the job; one with no close date gets none |
| Application.FunctionalTests (`Valuations/GetStoredValuationsTests`, `StoredValuationAccessTests`) | R19, R20: the series and the day of §8.1 for E1; a day after the close date → 404; `valuedThrough` on the item. A Customer reads their own External account; an unassigned Adviser and the other Tenant → 404 |
| Application.FunctionalTests (`PeriodClose/ReopenFloorTests`) | Example 2 through the API: each row with its status, the body of §8.2 for the first, and no record for a refused change. F2 before the run is accepted. A Tenant whose only stored days are of a Custodial account reopens to any date. Two-tenant fixture: the stored days of one Tenant do not bound the other's reopening |
| Application.FunctionalTests (`Valuations/ClosedDayStoredEqualsReadTests`) | R9, R10: after the run, an entry dated 20 March and a reverse of H3 are refused, and the valuation read of 20 March equals the stored day; a price row inserted for 20 March after the close changes neither the read nor the stored day ([closed-day-market-data](closed-day-market-data.md) R11); a ledger repair that restates a closed leg does not change the stored cost |
| Infrastructure.IntegrationTests (`AppliedSchema/StoredValuationsSchemaTests`) | `CK_Accounts_ValuedThrough` is gone: an External account takes a `ValuedThrough` |
| Infrastructure.IntegrationTests (`ValuationRunJobTests`) | R12: the Tenants the job starts a run for |

The partitions of this slice are `Valuations`, `PeriodClose` and `Accounts` on Application.FunctionalTests, and all of Infrastructure.IntegrationTests, because it adds a script.

---

## 11. Locked in this spec

No new ADR. Roadmap W8 (a stored result of the past is not restated) is the principle behind the floor.

| Item | Lock |
| --- | --- |
| Which days of an External account | Its closed days, from the earlier of its creation day and its first Transaction, without a gap; a Closed account through the day of its last Transaction |
| What is stored | The row of valuation-run R8, in the same tables, never changed |
| Marker | `Accounts.ValuedThrough`, on both custody modes; on an External account never after the close date |
| Run | The same valuation run and daily job, for both custody modes |
| The floor | A reopening is refused to before the latest `valuedThrough` of the Tenant's External accounts. A close has none |
| Locks | A store reads the close date under the shared lock on the Tenant row; the change command reads the floor under the exclusive one |
| Reads | The two stored valuation reads and `valuedThrough` answer for an External account; nothing else changes |
| Script | `0069_closed_day_valuations.sql` |
| Routes, permissions, problem codes, events, ports, jobs, settings | None new |

### Points confirmed

Confirmed on 2026-11-30, every one as recommended. Each point states the recommendation, written into the rules above, and the alternative that was not taken.

1. **The valuation run stores the closed days; a close stores nothing** (R11, R23). Recommended: one place stores a valuation, with its catch-up, its failure rule and its record; a close stays one small write that reads no ledger (period-close R10). Alternative: the close command stores the days itself, which makes a close slow and able to fail for one old row; or a second job for External accounts.
2. **The first day is the earlier of the creation day and the first Transaction** (R4). Recommended: an External account is often created to record history, and the stored days should cover what the ledger holds. Alternative: the creation day, as for a Custodial account, which leaves the earlier days valued on read only; or never before the history floor date of the prices, which leaves out days whose cash is known.
3. **A Closed External account ends at the day of its last Transaction** (R5). Recommended: an External account has no account closure with a completion time, a Closed account takes no Transaction, and its cash and holdings are 0, so every later day is empty. valuation-run point 4 refused an empty row a day for ever for the same reason. Alternative: store every closed day whatever the status, which is one rule fewer and one empty row per day and Closed account.
4. **The same tables and the same marker** (R6, R8). Recommended: a stored valuation is the same thing on both custody modes, the two reads and a later series need no second shape, and custody mode cannot change. Alternative: a table of its own for External accounts, so that a reader can never mix a row that relies on a close with one that does not.
5. **A store reads the close date under the shared lock** (R7). Recommended: without it a day could be stored just after a reopening that was judged without it, and the stored day would then be open. period-close point 9 chose the lock so that a follow-up has no gap. Alternative: a plain read, and accept the gap of one request.
6. **The floor: a reopening is refused to before a stored day** (R15). This is what the roadmap row and period-close R11 name. Recommended: a stored valuation is never changed (valuation-run R10, roadmap W8), so what it relies on must stay. Alternatives: a reopening deletes the stored days of External accounts after the new date and moves `valuedThrough` back, which keeps roadmap Q9 whole and makes a stored valuation of an External account something that can disappear; or no floor, with stored days that may no longer match the ledger, which is what roadmap H7 refused.
7. **No waiting time: the next run stores the days** (R14, R17). Recommended: one rule, and the figures are there the day after a close. The cost is that a wrong close can be undone only until 13:00 UTC of that day or the next. Alternative: store a closed day only when the close date change that closed it is a set number of days old, which gives a window for second thoughts and needs the run to read the records of the changes.
8. **No command removes a stored valuation** (R18). Recommended: valuation-run point 12 refused it for a Custodial account, and nothing that reads the rows could tell that a day had been stored twice. Alternative: a SystemAdmin command that deletes the stored days of External accounts from a date, as the way out that Q9 asked for.
9. **Only the two stored valuation reads change** (R19–R22). Recommended: this slice makes the rows; what the Adviser Balances Report, a net worth series or a page does with them is a decision of each reader, the line period-close point 16 took. Alternative: the Adviser Balances Report of a past date reads a stored day of an External account in this slice, so that a repeat gives the same figures.
10. **One run for both custody modes, with no new field** (R11, R12). Recommended: a run is "the valuation work of a Tenant through a date", and its counts already say how many accounts and days. Alternative: counts per custody mode on the run item, or a trigger of its own for the run after a close.
11. **A Tenant that is already closed gets its floor at the first run after the deploy** (R24). Recommended: no setting, and one rule for every Tenant. Before the deploy a firm that wants a way back moves its close date back. Alternative: an option per Tenant that turns storing on, which is a second switch beside the close date.
12. **A 400 with a message, no problem code** (R25). Recommended: as every refusal of period close. The message names the day. Alternative: the code `close-date-floor`, for a page that wants to explain it before the click.
13. **No new glossary term** (§12). Recommended: "Stored valuation", "Valuation run", "Close date", "Closed period" and "Period close" are reworded; the stored-through date is explained inside "Close date". Alternative: "Stored-through date" as a term of its own.
14. **No portal page** (§9). Recommended: nothing breaks, because the pages read the custody mode, and the refused reopening already shows its message. The chart of an External account and the line about the floor are page contract rows. Alternative: the Period close page gets its line in this slice, because the floor changes what its Review step promises.

### Found while writing

- **The floor makes a close final within a day.** roadmap Q9 says that a learning project needs a way out of a wrong close. After this slice the way out lasts until the next daily run (R17). Points 6 to 8 are the three ways to keep more of it.
- **A fault in a closed period can become permanent.** period-close R27 gives a holding with a fault in the closed period one way out: a reopening, the repair, and a new close. Once the days are stored, the reopening is refused (R18). A TenantAdmin cannot read the ledger check (roadmap LF4), so the person who closes cannot see such a fault first. This slice makes LF4 more useful.
- **The change command takes an update lock today.** `LockTenantAsync` reads the Tenant row with `UPDLOCK`, and a handler that reads the close date takes a shared lock, which an update lock lets pass. For period-close R15 that is enough: the entry commits before the date is written. For the floor it is not: a day could be stored between the read of the stored-through date and the write of the date. R16 asks for the exclusive lock first. How it is taken (a lock hint, or the write before the read) is for the landing notes.
- **The change command now reads `Accounts` rows while it holds the Tenant row.** A writer that changed an Account row before it asked for the Tenant row could block it in a circle. Every handler that reads the close date does so before its first write, after the Account lock, which is an update lock and lets the read pass. A test with a store and a reopening at the same time should show it.
- **An old External account can bring thousands of days.** An `Opening` dated ten years back gives about 3,650 stored days on the first run after a close, most of them before any stored price and so incomplete (R14). The manual run does this work inside one request (valuation-run point 7).
- **A stored day can carry a cash balance below 0.** Rows posted before the entry check stay (backdated-entries R34). The ledger check lists them, and a close does not read it (period-close R10).
- **The stored day and the valuation read still differ after a late price row.** That is the last cause, on both custody modes. Roadmap LF3 removes it for a closed day: [closed-day-market-data](closed-day-market-data.md) (accepted 2026-12-01).
- **The Period close page promises more than a reopening can now give.** Its Review step says that transactions "can be entered and reversed again" (adviser-portal-period-close). The sentence stays true for an accepted reopening; the page does not say that some dates can no longer be chosen.
- **A stored valuation of an External account relies on the close date; one of a Custodial account does not.** The row does not say which it is. A reader that needs to know reads the custody mode of the Account.

Still open, not this slice:

- A net worth series, and a net worth of a past day, that count External accounts ([valuation-history](valuation-history.md))
- The Adviser Balances Report of a past date from the stored days of External accounts
- A guard on price and rate rows of a closed day (roadmap LF3): [closed-day-market-data](closed-day-market-data.md) (accepted 2026-12-01)
- The ledger check for a TenantAdmin before a close (roadmap LF4)
- The chart and the stored day of an External account in both portals, and the floor on the Period close page (roadmap PA10, PC3): [adviser-portal-closed-day-valuations](../adviser-portal/adviser-portal-closed-day-valuations.md) (accepted 2026-12-01)
- Moving the manual run to the `worker` queue (valuation-run point 7)

---

## 12. Changes to other docs

Made when this spec was accepted (2026-11-30). Each doc was changed in place.

| Doc | Change |
| --- | --- |
| [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) | §10.1 row LF1 and §10.3 step 5: accepted. §2 "Period close" and "Stored results that rely on a past that does not change": the stored days of External accounts and the floor. §7 Q9: narrowed by R17 here |
| [valuation-roadmap.md](../roadmaps/valuation-roadmap.md) | H7, §6 "Period close" and Q6: an External account is stored for its closed days |
| [valuation-run.md](valuation-run.md) | Intro and §1: both custody modes. R2: External accounts for closed days. R3: the first and the last day of an External account. R5: `valuedThrough` on an External account. R6: the second lock. R13, R14: every Account; the Tenants of the job. R17, R20: the reads. §2 Out and "Still open": closed by this spec. §5, §6.1: `MarkValued`, the CHECK. History row |
| [period-close.md](period-close.md) | R11: replaced by the floor. R8 and the table of R34: the new 400. R9, R12: unchanged, cited. R25: a closed day of an External account is stored. R27: a fault in a closed and stored period. R28, R32: a close stores nothing, the run does. §2 Out, point 7 and "Still open": closed by this spec. §5, §7: `ChangeCloseDate`. History row |
| [account-valuation.md](account-valuation.md) | R8, R13: a closed day of an External account is stored, and the read can then differ from it only by a late price or rate row. "Still open". History row |
| [cost-on-a-past-day.md](cost-on-a-past-day.md) | R21–R23: a stored line of an External account carries the cost of its closed day |
| [valuation-history.md](valuation-history.md) | §1, R4, R17 and point 1: External accounts have stored days for closed days; the series and the report do not read them yet. "Still open" |
| [accounts.md](accounts.md) | The account item: `valuedThrough` on either custody mode |
| [backdated-entries.md](backdated-entries.md), [ledger-check.md](ledger-check.md) | A note: a fault or a balance below 0 in a closed and stored period stays (R18 here). No rule changes |
| [adviser-portal-period-close.md](../adviser-portal/adviser-portal-period-close.md), [adviser-portal-valuation-of-a-day.md](../adviser-portal/adviser-portal-valuation-of-a-day.md), [back-office.md](../backoffice/back-office.md) | Backend prerequisites and "Still open": the floor; the stored days of an External account exist and the pages do not read them; the run counts cover both custody modes |
| [api-design.md](../api-design.md) | §7: the 400 on `POST /period-close/changes`; the stored valuation reads and `valuedThrough` for an External account. Change log |
| [domain-model.md](../domain-model.md) | §8.5: `ValuedThrough` and `MarkValued` on both custody modes. The Tenant section: the floor in `ChangeCloseDate`. §8.23: the first and the last day. Change log |
| [database-design.md](../database-design.md) | `Accounts`: the CHECK on `ValuedThrough` is dropped. Change log |
| [glossary.md](../glossary.md) | "Stored valuation" and "Valuation run": an account of either custody mode; an External account for its closed days. "Close date" and "Period close": a reopening has a floor, the stored-through date. "Closed period", "Valuation day": a closed day of an External account is stored |
| [features/README.md](README.md), [future-plans.md](../future-plans.md) §9, [README.md](../README.md) | Status: LF1 accepted |

---

## 13. Suggested commits

Removed when the slice landed (2026-11-30). The commits are in git.

---

## 14. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/closed-day-valuations.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-01 | [closed-day-market-data.md](closed-day-market-data.md) | R10: the stored day and the read are equal for good. §1, §2 Out, story 7, "Found while writing" and "Still open". The test case of §10 |
| 2026-12-01 | [broken-trade-retry.md](broken-trade-retry.md) | R18: a held broken trade of a closed and stored period is corrected with an adjustment, since the reopening a try needs is refused |
| 2026-12-01 | [advisory-fee-accrual.md](advisory-fee-accrual.md) | §1: a stored closed day of an External account is no fee base (note) |
