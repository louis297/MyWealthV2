---
title: Prices and rates of a closed day
status: accepted
language: en
owner: ""
created: 2026-12-01
last_updated: 2026-12-27
related:
  - ../roadmaps/ledger-replay-roadmap.md
  - ../roadmaps/valuation-roadmap.md
  - ../roadmaps/fif-roadmap.md
  - ../future-plans.md
  - period-close.md
  - market-data-history.md
  - instrument-prices.md
  - fx-rates.md
  - account-valuation.md
  - valuation-run.md
  - closed-day-valuations.md
  - valuation-history.md
  - cost-on-a-past-day.md
  - tax-year-events.md
  - tax-cost-threshold.md
  - fif-income.md
  - fif-report.md
  - income-summary.md
  - closed-tax-year.md
  - ../adviser-portal/adviser-portal-valuation-of-a-day.md
  - ../adviser-portal/adviser-portal-period-close.md
  - ../domain-model.md
  - ../api-design.md
  - ../glossary.md
  - fund-units.md
  - fund-pricing-errors.md
---

# Prices and rates of a closed day

Follow-up **LF3** of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.1: "a guard on price and rate rows of a closed day". It is the follow-up that [period-close](period-close.md) R25 and §2 Out, [closed-day-valuations](closed-day-valuations.md) R10 and [closed-tax-year](closed-tax-year.md) R7 name. It refines the roadmap row in one place: the guard is on the read, not on the insert (§11 point 1).

Since period close the Transactions of a closed day no longer change, and so the position and the cost of that day are fixed (period-close R25). The value is not. A price or a rate row of a past day is final, so it is never updated, but a missing one may still be inserted ([market-data-history](market-data-history.md) R4). When that happens the valuation read of a closed day gives another figure than the stored day, and a closed tax year gets another opening value, closing value or converted amount. It is the last cause of [tax-year-events](tax-year-events.md) R32 that a close does not remove.

This slice makes a closed day keep the prices and the rates it had when it was closed. A row that is stored later is a **late row** for that day, and a read as of that day leaves it out. The row is still stored, and it still counts for every day that is not closed and for every other Tenant.

New: `ClosedPeriod.ClosedSince`; one optional parameter on `IMarketData.TryGetPriceDetail` and on `IFxRate.GetRateDetailAsync`; a second sentence for the statement of a closed tax year on the FIF report and on the income summary. Changed: the valuation of a day, the tax year read and the fold of funds under management read a closed day with the rows stored before it was closed; `fx-rate-history-sync` reads the time before each write. No script, route, field, permission, problem code, domain event, job, setting or portal page. No row is refused, changed or deleted, and nothing is stored.

**Status is `accepted` (2026-12-01).** The twelve points of §11 were confirmed on 2026-12-01, every one as recommended. They are written into the rules. The changes to the docs listed in §12 were made when it was accepted. It is a build contract. Landed 2026-12-01.

Notes from landing:

- §5: `ClosedPeriod.ClosedSince(changes, day)` is in `src/Domain/Ledger/ClosedPeriod.cs`. It takes the changes as an `IReadOnlyList<(DateOnly? ClosedThroughAfter, DateTimeOffset ChangedAt)>`, oldest first, and walks back from the latest change while each has the day or later.
- §7: `storedBefore` is the last optional parameter of both ports: `TryGetPriceDetail(instrumentId, asOf, storedBefore)` and `GetRateDetailAsync(from, to, asOf, cancellationToken, storedBefore)`, after the token, so every caller that does not read a closed day is unchanged. The stores add `FetchedAt < storedBefore` to the query they already ran.
- §7: the helper is `ClosedDayCut` in `src/Application/PeriodClose/ClosedDayCut.cs`. `ReadAsync(db, tenantId, …)` reads the changes of the Tenant ordered by `ChangedAt`, then `Id`; `StoredBefore(day)` is `ClosedSince` of them. `ValueAccount.ForPositionAsync` reads the cut of `account.TenantId` on each call, so every caller of it is covered: the valuation read, the valuation run (inside each day's database transaction, after the Account lock and, for an External account, the shared lock on the Tenant row), the tax year values (inside the SNAPSHOT database transaction) and the Adviser Balances Report of a past date. R8's "one read serves every day of a request" holds for the tax year rates and the fold; `ValueAccount` reads the few rows once per position.
- R7 c: `GetFundsUnderManagement` reads the cut once, filters the listed rows of each pair in memory by `fetchedAt`, and reads the row before the window once more for each distinct instant of the closed days of the range.
- R9: `FxRateHistorySyncJob` passes `time.GetUtcNow()` to the write of each base; the time read at the start of the run still gives yesterday.
- §10: the store cases are in `AppliedSchema/MarketDataReadTests` (Infrastructure.IntegrationTests), where the reads are tested; the `MarketData/` and `Fx/` folders hold the job tests. The functional cases are `Valuations/ClosedDayMarketDataTests`: the rows of example 1 are written with a `fetchedAt` before the close, and a late row is written after the close through the API, at the real time. Example 2 uses an External account with no stored day in place of a Tenant with Custodial accounts only: with no stored day there is no floor, so the reopening of C3 is accepted in the same way. R12 is in `TaxYears/ClosedTaxYearTests` with a USD account, R7 c in `NetWorth/FundsUnderManagementFoldTests`, R13 in `Reports/Tax/CustomerFif/CustomerFifReportTests` and `Reports/Tax/CustomerIncomeSummary/CustomerIncomeSummaryReportTests` and in the PDF checks of `Reports/Tax/CustomerFif/GenerateCustomerFifTests` and `Reports/Tax/CustomerIncomeSummary/GenerateCustomerIncomeSummaryTests`, and R9 in `Fx/FxRateHistorySyncJobTests`. The case of closed-day-valuations is `APriceInsertedLater_ChangesNeitherTheReadNorTheStoredDay`.
- Not tested: a write in flight while a close is accepted (R9). The functional tests cannot interleave the two.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| A missing price or rate row of a past day | Inserted when the source gives it (market-data-history R4) | The same. No write changes (R2) |
| The valuation read of a closed day after such an insert | Reads the new row, and differs from before | Leaves the row out, and answers as before (R5) |
| A stored closed day of an External account, and the read of that day | Differ after a late row (closed-day-valuations R10) | Equal, for good (R11) |
| A closed tax year after a late price or rate row | A value or a converted amount changes; a figure that was `null` gets a value | No figure changes (R12) |
| The statement of a closed tax year on the two tax reports | Names a price or a rate added later as a cause | Does not: only a classification and a reopening are left (R13) |
| A figure that had no row when its day was closed | Gets a value when the row arrives | Stays without one while the day stays closed (R14) |
| The same late row, read for an open day or by another Tenant | Counted | Counted (R5, R6) |
| A reopening and a new close | — | The day is closed since the new close, so the row is no longer late (R15) |

The rule that distinguishes this slice: it is a rule of the read. Prices and rates are data of the platform, shared by every Tenant, and the close date is one Tenant's. So no row is kept out of the tables. Each closed day of each Tenant reads the rows that were there at the instant it was closed.

### 1.1 Worked examples

Roadmap W10 asks for worked examples before the spec. The figures are made up; the tests use them as written. All times are UTC.

**Example 1: a bar that arrives after the close.** Tenant T1. External account E1, in NZD, holds 100 `TTT`, quoted in USD, and no cash. The rows that are stored on Friday 10 April 2026:

| Row | Date | Value | `FetchedAt` |
| --- | --- | --- | --- |
| Price of `TTT` | Mon 30 Mar | 10.40 | 31 Mar 12:00 |
| Price of `TTT` | Tue 31 Mar | none: the source had no bar | |
| Price of `TTT` | Wed 1 Apr | 10.80 | 2 Apr 12:00 |
| Rate USD → NZD | Tue 31 Mar | 1.7100 | 1 Apr 11:30 |

What happens:

| # | When | What |
| --- | --- | --- |
| 1 | Fri 10 Apr 02:00 | A TenantAdmin closes through 31 March. The close date change has `changedAt` 10 April 02:00 |
| 2 | Fri 10 Apr 13:00 | The valuation run stores the closed days of E1, through 31 March |
| 3 | Mon 13 Apr 12:00 | The price job inserts the bar of 31 March that the source now has: 11.00, `FetchedAt` 13 April 12:00 |

The valuation of 31 March of E1:

| Read | Today | After this slice |
| --- | --- | --- |
| On Thu 9 Apr | The price of 30 March, 10.40: market value 1,040.00 USD, value 1,778.40 NZD | The same |
| The stored day (step 2) | 1,778.40 NZD | The same. The run reads the day as R5 says |
| On Tue 14 Apr | The price of 31 March, 11.00: market value 1,100.00 USD, value 1,881.00 NZD. It differs from the stored day | The price of 30 March, 10.40: 1,778.40 NZD. The bar of 31 March is late for 31 March: the day is closed since 10 April 02:00, and the row was stored on 13 April |

Around it:

- The valuation of Wednesday 1 April reads the bar of 1 April, 10.80, before and after. 1 April is not closed. Had it no bar of its own, it would read the late bar of 31 March: no row is late for a day that is not closed.
- `GET /instruments/{id}/prices?to=2026-03-31&pageSize=1` answers the bar of 31 March, 11.00, with its `fetchedAt` of 13 April. The list shows every stored row (R16).
- A Tenant T2 that lists `TTT` and has not closed reads 11.00 for 31 March from 13 April on.
- The closing value of tax year 2026 of this holding is its value on 31 March 2026. It is 1,778.40 NZD in a report of 10 April and in every later one.
- T1 cannot open 31 March again: E1 is stored through that day ([closed-day-valuations](closed-day-valuations.md) R15). So 1,778.40 is the value of that day for good.

**Example 2: the instant a day is closed since.** Tenant T3 has Custodial accounts only, so a reopening has no floor. Its close date changes:

| # | `changedAt` | Request | Close date after |
| --- | --- | --- | --- |
| C1 | 10 Apr 02:00 | Close through 31 March | 31 Mar |
| C2 | 11 May 02:00 | Close through 30 April | 30 Apr |
| C3 | 20 May 03:00 | Reopen to 15 April, with a note | 15 Apr |
| C4 | 21 May 02:00 | Close through 30 April | 30 Apr |

The change a day is closed since, after each change:

| Day | After C1 | After C2 | After C3 | After C4 |
| --- | --- | --- | --- | --- |
| 20 Mar | C1 | C1 | C1 | C1 |
| 10 Apr | not closed | C2 | C2 | C2 |
| 20 Apr | not closed | C2 | not closed | C4 |
| 5 May | not closed | not closed | not closed | not closed |

Three price rows are inserted on 15 May, between C2 and C3. How a read of the row's own day treats each:

| Row dated | After C2 | After C3 | After C4 |
| --- | --- | --- | --- |
| 20 Mar | Left out: closed since 10 April | Left out | Left out |
| 10 Apr | Left out: closed since 11 May | Left out: the reopening did not reach 10 April | Left out |
| 20 Apr | Left out: closed since 11 May | Counted: the day is not closed | Counted: closed since 21 May, and the row was stored on 15 May |

**Example 3: a closed tax year.** Example 2 of [closed-tax-year](closed-tax-year.md): tax year 2026 of a Customer who holds `TTT`, closed on 10 April. In its row 3 the price job inserts a bar of 31 March on 13 April, and the closing value of the report of 13 April differs from that of 10 April. After this slice the two reports have the same closing value, and the statement of a closed tax year no longer names a price as a cause (R13).

What the examples show:

- **A read rule.** The late bar is stored and listed. Only the read of the closed day leaves it out (example 1).
- **Per Tenant.** The same row is late for T1 and counted for T2 (example 1).
- **Per day.** Each closed day has its own instant: the change that last took it into the closed period (example 2).
- **A reopening is the way to take a late row in,** where a reopening is possible (examples 1 and 2).

---

## 2. Scope

**In**

- Domain: `ClosedPeriod.ClosedSince`
- Application: the optional `storedBefore` on `IMarketData.TryGetPriceDetail` and `IFxRate.GetRateDetailAsync`; a helper that gives the instant of R3 for a day of a Tenant; `ValueAccount`, `CustomerTaxLedger` and `GetFundsUnderManagement` read a closed day by R5; the two report builders print the sentence of R13; `FxRateHistorySyncJob` reads the time before each write (R9)
- Infrastructure: the two stores apply `storedBefore`
- Tests listed in §10

**Out**

- Refusing, holding back or deleting a price or a rate row. Every job stores what it stores today (R2)
- Changing a final row, and picking up a correction the source makes to one (market-data-history R4, §2 Out). Unchanged
- A late row that fills a figure which had none when its day was closed (§11 point 4)
- A copy of the prices and the rates of a closed day, per Tenant or per close
- A check of prices or of `complete` before a close. A close still reads nothing (period-close R10)
- A way to take a late row in without a reopening
- A field that says a day is closed, since when, or that a row was left out: on the valuation read, on a stored valuation, on the tax year read or on the two list routes (§11 point 9; roadmap LF11)
- A change to a stored valuation (valuation-run R10), to a stored PDF, or to the statement of a tax year that is not closed
- A guard on a change of an Instrument's classification (closed-tax-year R7)
- Net worth now, the Adviser Balances Report of now, an order, a rebalance and an FX quote. They read today (R7)
- Portal pages (§9)

---

## 3. Stories

1. As a TenantAdmin I close a period and the value of each of its days stays what it was, whatever a price source sends later.
2. As an Adviser I read the valuation of a closed day of an account held elsewhere, and it equals the stored day.
3. As a Customer I get the same closing value on my FIF report of a closed tax year today and next month.
4. As a Customer I read on that report what can still change it, and a price is no longer in the list.
5. As a TenantAdmin of another firm I still get the late row. Another firm's close changes nothing I read.
6. As a TenantAdmin I move the close date back, where that is still possible, when I want a closed day to take in a row that arrived late. I close again.
7. As a developer I list the stored prices of an instrument and see every row with the time it was stored, so that I can tell which rows a closed day reads.
8. As the platform I keep storing every missing row, so that an open day and a new Tenant have the full history.

---

## 4. Rules

### 4.1 Access, and what stays

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission and no new route. Every read keeps its permission, its scope, its 401, 403 and 404. |
| R2 | **No write changes.** Every rule of [market-data-history](market-data-history.md) holds. The jobs ask their sources as before and store every row they get: a final row is never updated, and a missing one is still inserted, whatever any Tenant has closed (its R4–R6). `TestSeed` and the demo seed write their rows as before. This spec refuses, delays and deletes no row. It changes which row a read as of a closed day takes. Every rule of [period-close](period-close.md) holds: this spec reads the close date changes and writes none. |

### 4.2 A late row

| ID | Rule |
| --- | --- |
| R3 | **Closed since.** A closed day `d` of a Tenant (period-close R5) is **closed since** one instant: the `changedAt` of the earliest close date change of the Tenant from which on every change, itself too, has a `closedThroughAfter` of `d` or later. That change is the close that last took `d` into the closed period. A later close, and a reopening to `d` or to a later date, leave the instant as it is. A reopening to before `d` makes `d` not closed, and the next close that reaches `d` gives it a new instant (example 2). A day that is not closed has no such instant. The instant is worked out from the close date changes on each read. They are never updated or deleted, and the latest one gives the close date (period-close R9). Nothing is stored. |
| R4 | **Late row.** A row of `InstrumentPrices` or of `FxRates` is **late** for a closed day `d` of a Tenant when its `FetchedAt` is at or after the instant `d` is closed since. A close date is not later than the last final day (period-close R7), so every row dated `d` or earlier was final when `d` was closed (market-data-history R4). A row with a later `FetchedAt` is therefore a missing row that was inserted afterwards. A row is late for a day of a Tenant, never in itself: the same row can be late for one Tenant and not for another, and late for one day and not for a later one (§11 "Found while writing"). A price row of the unit Instrument of a managed fund is written when the unit price of its day is published, which may be many days after the day. It is not late for a closed pricing day all the same: a period is not closed past a day whose unit price is not settled, so the row of a closed pricing day is stored before the close ([fund-units.md](fund-units.md) R39; accepted 2026-12-25, landed 2026-12-26). |
| R5 | **The read of a closed day.** A read of a price or of a rate as of a closed day `d` of a Tenant leaves out every row that is late for `d`. It takes the row with the latest `AsOfDate` on or before `d` among the rows whose `FetchedAt` is before the instant of R3. Everything after that is as it is: the age limit, the status of a line and the rounding are applied to the row that was taken (account-valuation R9–R11, R14–R16; tax-year-events R18, R21). A read as of a day that is not closed takes the row with the latest `AsOfDate` on or before the day among all rows, as today. A price check of a closed day reads by this rule, so it does not see a late row ([fund-pricing-errors.md](fund-pricing-errors.md) R8; accepted 2026-12-27, landed 2026-12-27). |
| R6 | **Whose close date.** The Tenant of R5 is the Tenant of what is read: of the Account that is valued, of the Customer whose tax year is read, of the funds that are folded. It is not the caller's. A SystemAdmin and a job get the answer a TenantAdmin of that Tenant gets. A price row belongs to an Instrument of that Tenant. A rate row has no Tenant (fx-rates R8), and each Tenant reads it by its own close date. |
| R7 | **Which reads.** R5 holds wherever a price or a rate is read as of a past day for a Tenant: (a) the valuation of a day (account-valuation R9, R10), and so the valuation read, a stored valuation when the run makes it (valuation-run R8, closed-day-valuations R8) and an External account on the Adviser Balances Report of a past date (valuation-history R17); (b) the tax year read: the opening and the closing value (tax-year-events R22) and the rate of each amount (tax-year-events R18), and so the threshold test, the tax cost, FIF income, the income summary and both tax reports; (c) the fold of a day of funds under management (valuation-history R10). It does not reach a read as of today: net worth now and its fold, the Adviser Balances Report of now, an order and its preview, a rebalance, an FX quote. Nor a write: a flow books on an open day, and a hand entry is not dated into the closed period (period-close R13, R14), so no Transaction takes a rate as of a closed day. |
| R8 | **Read with the close date.** A reader takes the close date changes where it takes the close date, so the two belong together. The tax year read takes them in its one SNAPSHOT database transaction (closed-tax-year R5). The store of a closed day of an External account takes them under the shared lock on the Tenant row (closed-day-valuations R7). The valuation read, the store of a day of a Custodial account and the fold take them with a plain read. One read of a Tenant's changes serves every day of a request. |
| R9 | **No lock between a store and a close.** `FetchedAt` is the platform time a job passes to its write, read before the write commits. A row whose write is in flight when a close is accepted can carry a `FetchedAt` before the close and be seen only after it. Such a row counts for the closed day (R4), so the read of that day can change once, by that one write. The gap is the time of one write: every job passes the time it reads just before each write. `fx-rate-history-sync`, which reads the time once per run today, reads it for each base before it stores the rows of that base. No lock is added (§11 point 7). |

### 4.3 What a close then guarantees

| ID | Rule |
| --- | --- |
| R10 | **The value of a closed day.** While a day stays closed, the valuation of that day of an Account of either custody mode takes the same price row and the same rate row on every read (R5), from the same position and the same cost (period-close R25). So every figure of it stays. Three things still change it. (a) A reopening (R15). (b) On a Custodial account, an entitlement posting of a corporate action whose ex-date is on or before the day (account-valuation R18): the posting is booked in the open period and puts the quantity of the day on the new basis. (c) The write of R9. The fold of a closed day of funds under management takes the same rate row on every read; it still follows the Tenant's reporting currency as it is now (valuation-history R9). |
| R11 | **A stored day and the read.** A closed day of an External account is stored after its day was closed, by a valuation that reads as R5 says. So the stored day and the valuation read of that day are equal while the day stays closed, and the floor keeps a stored day closed (closed-day-valuations R15): for good. This replaces the exception of closed-day-valuations R10. A day of a Custodial account is stored when it is final, which can be before it is closed. Its stored day and its read differ only by a row that was stored between the two, and by (b) of R10. No stored valuation is changed (valuation-run R10). |
| R12 | **A closed tax year.** Every price and every rate that the read of a closed tax year `Y` takes is read as of a closed day: 31 March of `Y − 1` and of `Y` for the two values, and the UTC date of `bookedAt` of each Transaction of `Y` or of an earlier tax year for an amount. So a price or a rate row stored later no longer changes a closed tax year. This removes cause (a) of closed-tax-year R7. Two causes are left: a change of an Instrument's classification, and a reopening. In a tax year that is not closed, the days that are closed are read by R5 too, and the others as today. |
| R13 | **The statement of a closed tax year.** Statement 7 of the FIF report and statement 8 of the income summary keep their two forms (closed-tax-year R9, R10). The form for a closed tax year gets the sentence of the table below. The form for a tax year that is not closed, the header line and every other line stay word for word. A PDF made before this slice keeps its text. |
| R14 | **A hole stays.** A line that was not valued when its day was closed, because it had no row or only one older than the age limit, stays so while the day stays closed. So does an amount that had no rate. The valuation stays incomplete, and a closed tax year that was incomplete for this reason stays incomplete. The way out is a reopening (R15). A Tenant whose External accounts are stored through the day has none (closed-day-valuations R15, R18). A close reads no price and no rate, as it reads no ledger (period-close R10): reading the valuation and the tax year before a close is advice, not a rule. |
| R15 | **A reopening takes the rows in.** After a reopening to before `d`, the day `d` is not closed, and every stored row counts for it again. A new close that reaches `d` closes it since that close (R3). A row that was late before is then older than the instant, and counts. Nothing else is done by a reopening or by a close: no row is marked, copied or read (period-close R10, R11). |

The statement of a closed tax year (R13):

| Report | Statement |
| --- | --- |
| FIF report, statement 7 | "This report shows the ledger as it was read at the time above. The ledger is closed through {closedThrough} (UTC), which covers this tax year. While it stays closed, no transaction of this tax year or of an earlier one can be entered, changed in date or reversed, and a price or a rate that is added later is not used. A report made later for the same tax year can still differ when a holding is classified differently, or when the period is opened again." |
| Income summary, statement 8 | "This report shows the ledger as it was read at the time above. The ledger is closed through {closedThrough} (UTC), which covers this tax year. While it stays closed, no payment of this tax year can be entered, changed in date or reversed, and a rate that is added later is not used. A report made later for the same tax year can still differ when a holding is classified differently, or when the period is opened again." |

### 4.4 Other reads, and existing data

| ID | Rule |
| --- | --- |
| R16 | **The two list routes do not change.** `GET /instruments/{id}/prices` and `GET /fx-rates` list every stored row with its `fetchedAt`, for every caller, late or not (market-data-history R19, R20). market-data-history R22 is narrowed: `?to={date}&pageSize=1` answers the row a read takes for a day that is not closed for the Tenant. For a closed day it is the newest listed row whose `fetchedAt` is before the instant the day is closed since. No field marks a row as late: a row is late for a day of a Tenant, and `/fx-rates` has no Tenant. |
| R17 | **No item changes.** A valuation line shows the price row and the rate row it took, with their dates and sources, as today (account-valuation §8.1), and so does a tax event (tax-year-events R18). No read gains a field. |
| R18 | **Existing data.** No script runs and nothing is stored. From the deploy on, R5 holds for every closed day of every Tenant, also for a day that was closed before the deploy. A row that was stored between a close and the deploy is late from then on, so the read of such a closed day can change once, at the deploy, back to what it was when the day was closed. A Tenant with no close date reads as today. |

Policies: none new.

---

## 5. Domain

The names of new members are working names; the landing notes fix them.

| Type | Kind | Change |
| --- | --- | --- |
| `ClosedPeriod` | Static (existing, `src/Domain/Ledger`) | Gains `ClosedSince(changes, day)`: the instant of R3, or none when the day is not closed. `changes` is the Tenant's close date changes as pairs of `ClosedThroughAfter` and `ChangedAt`. It reads no clock and no store |
| `CloseDateChange`, `Tenant` | Existing | No change. Nothing is written |
| `MarketDataRow` | Static (existing, `src/Domain/MarketData`) | No change. `IsFinal` still decides what a store may write |
| `AccountValuation`, `FxFold`, `TaxLedger`, `CustomerTaxYear` | Existing | No change. They get the rows their callers read |

```text
closed since                                                             (R3)
  the changes of the Tenant, oldest first: c1 .. cn
  d is closed       <=>  cn.closedThroughAfter >= d
  k = the smallest index with ci.closedThroughAfter >= d for every i in k .. n
  closedSince(d)     =   ck.changedAt

a price or a rate as of day d, for a Tenant                              (R5)
  d is not closed   the row with the latest AsOfDate <= d
  d is closed       the row with the latest AsOfDate <= d
                    among the rows with FetchedAt < closedSince(d)
```

Invariants:

- `ClosedSince` gives an instant exactly for the days that are closed: the days on or before the `ClosedThroughAfter` of the latest change.
- The change it names is a `Close`, and it is not later than the latest change.
- For two closed days `x ≤ d`, `closedSince(x)` is not later than `closedSince(d)`.
- With no change, no day has an instant.

Domain events: none.

[domain-model.md](../domain-model.md) has the member (§12).

---

## 6. Database

No script. No table, column, index or constraint is added or changed.

A read of a closed day adds one condition, on `FetchedAt`, to a query that already seeks by the primary key of `InstrumentPrices` or `FxRates`. `FetchedAt` is not in a key, so the seek can pass a few late rows before it finds its row. No index is added.

The close date changes of a Tenant are read by `IX_CloseDateChanges_TenantId_ChangedAt` (period-close §6.1). A Tenant has a handful of them.

---

## 7. Application use cases

The names of new helpers are working names; the landing notes fix them.

| Kind | Name | Change |
| --- | --- | --- |
| Port | `IMarketData` (existing) | `TryGetPriceDetail` gains an optional `storedBefore`: with it, only rows with an earlier `FetchedAt` are read (R5). `TryGetPrice` and `ListPricesAsync` do not change |
| Port | `IFxRate` (existing) | `GetRateDetailAsync` gains the same optional `storedBefore`. `GetRateAsync` and `ListRatesAsync` do not change |
| Helper | `ClosedDayCut` (new, `Application/PeriodClose`) | `ReadAsync(db, tenantId)`: the close date changes of the Tenant, read once. `StoredBefore(day)`: `ClosedPeriod.ClosedSince` of them, or none (R3, R8) |
| Service | `ValueAccount` (existing) | Reads the cut of the Account's Tenant and passes `StoredBefore(day)` to both ports (R7 a). Its callers do not change: the valuation read, the valuation run, the tax year read and the Adviser Balances Report |
| Service | `CustomerTaxLedger` (existing) | Reads the cut in its SNAPSHOT database transaction and passes it for the rate of each amount (R7 b, R8) |
| Query | `GetFundsUnderManagement` (existing) | The rate of each day of the series is the row of R5 for that day (R7 c) |
| Service | `CustomerFifReport`, `CustomerIncomeSummaryReport` (existing) | The sentence of R13 in the form of a closed tax year |
| Job | `FxRateHistorySyncJob` (existing) | Reads the time for each base just before it stores the rows of that base (R9) |
| Job | `InstrumentPriceSyncJob`, `FxRateSyncJob`, `SyncMarketPrices` (existing) | No change. They store as today (R2) |
| Command | `ChangeCloseDate` (existing) | No change |

Where each rule lives:

| Rule | Where |
| --- | --- |
| The instant a day is closed since (R3) | `ClosedPeriod.ClosedSince` |
| Leaving a late row out (R5) | The two stores, from `storedBefore` |
| Whose close date, and which reads (R6, R7) | `ClosedDayCut`, read by the three readers for the Tenant of what they read |
| The statements (R13) | The two report builders |

---

## 8. API

No new route, and no field on any item.

| Method | Route | Rule from this spec |
| --- | --- | --- |
| GET | `/accounts/{id}/valuation` | For a closed day of the Account's Tenant, each line takes the price row and the rate row of R5 |
| GET | `/users/customers/{customerId}/tax-years/{taxYear}` | The values and the rates of closed days are read by R5 (R12) |
| GET | `/net-worth/funds-under-management` | The rate of a closed day of the series is the row of R5 |
| POST | `/reports/request` for `customer-fif`, `customer-income-summary` and `adviser-balances` with a `date` | The figures follow the reads above. The statement of a closed tax year has the sentence of R13 |
| GET | `/instruments/{id}/prices`, `/fx-rates` | Unchanged: every stored row (R16) |

### 8.1 Bodies

No body changes. The line of `TTT` in the valuation of 31 March of example 1, read on 14 April, the fields of the two rows only (the others as account-valuation §8.1):

```json
{
  "price": { "amount": 10.40, "currency": "USD", "date": "2026-03-30", "source": "EODHD" },
  "marketValue": 1040.00,
  "fx": { "rate": 1.7100, "date": "2026-03-31", "source": "Frankfurter" },
  "value": 1778.40
}
```

The first item of `GET /instruments/{id}/prices?to=2026-03-31&pageSize=1` on the same day is the late row:

```json
{ "date": "2026-03-31", "price": 11.00, "currency": "USD", "source": "EODHD", "fetchedAt": "2026-04-13T12:00:04Z" }
```

### 8.2 Errors

No new refusal and no problem code.

Cross-tenant or wrong-collection id → **404**, not 403.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for the read of a closed day.

---

## 9. UI

None in this slice. The two PDFs change by one sentence (R13); no page does.

- **Adviser Portal.** "Value on a day" ([adviser-portal-valuation-of-a-day](../adviser-portal/adviser-portal-valuation-of-a-day.md)) shows the price and the rate of each line with their dates, as today. A sentence that a closed day keeps the prices and the rates it was closed with is page contract work: row PA12 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.2. The Period close page could say the same before a close.
- **Customer Portal.** No change. A Customer reads it on the two reports.
- **Back Office.** No change.

### 9.1 Seeds and hosting

No change to `TestSeed`, the demo seed, AppHost or the VPS. No seed gives a Tenant a close date, so no seeded day is closed and no seeded row is late.

---

## 10. Tests

| Project | Assert |
| --- | --- |
| Domain.UnitTests (`Ledger/ClosedPeriodTests`) | R3: the sixteen cells of the second table of example 2. No change gives no instant. A day after the close date has none. A reopening to the day itself keeps the instant. A reopening to none and a new close give the instant of the new close. For two closed days the earlier one is never closed since a later instant |
| Infrastructure.IntegrationTests (`MarketData/`, `Fx/`) | R5: with `storedBefore`, `TryGetPriceDetail` leaves out a row whose `FetchedAt` is at or after it, takes the newest earlier-dated row that is left, and answers none when none is left. Without it, the row of today. The same for `GetRateDetailAsync`, which throws as today when none is left |
| Application.FunctionalTests (`Valuations/ClosedDayMarketDataTests`) | Example 1 through the API, with the rows written directly: the valuation of 31 March before the close, after it, and after the bar of 31 March is inserted is 1,778.40 with the price row of 30 March, with the body of §8.1. The valuation of an open day with no bar of its own reads the late bar. The prices list has the late bar first. A rate row inserted after the close is left out in the same way. After the run, the stored day equals the read before and after the insert (R11). Two-tenant fixture: a second Tenant that has not closed reads the inserted bar of its own instrument and the inserted rate; the other Tenant's account id → 404 |
| Application.FunctionalTests (`Valuations/ClosedDayMarketDataTests`) | Example 2 through the API on a Tenant with Custodial accounts only: the three inserted rows after C2, C3 and C4 (R3, R15) |
| Application.FunctionalTests (`TaxYears/ClosedTaxYearTests`) | R12: after a close through 31 March 2026 the closing value of tax year 2026 is the same before and after a price row of 31 March is inserted, and the NZD amount of an event of March is the same before and after a rate row of its date is inserted. For a Tenant that has not closed both change, as today |
| Application.FunctionalTests (`NetWorth/`) | R7 c: the fold of a closed day is the same before and after a rate row of that day is inserted; the fold of a day that is not closed takes the new row |
| Application.UnitTests (`Reports/Tax/CustomerFif/CustomerFifReportTests`, `CustomerIncomeSummaryReportTests`) | R13: the closed form of statement 7 and of statement 8 is the sentence of §4.3, with the close date. The form of a tax year that is not closed and the header line are word for word as before |
| Application.UnitTests (`Fx/FxRateHistorySyncJobTests`) | R9: with a clock that moves between two bases, the rows of each base carry the time read before their own write |

`Valuations/ClosedDayStoredEqualsReadTests` of closed-day-valuations loses one case and gains its opposite: a price row inserted for 20 March changes neither the stored day nor the read.

No schema test: no script and no mapping changes. The partitions of this slice are `Valuations`, `TaxYears`, `NetWorth` and `Reports` on Application.FunctionalTests, and the `MarketData/` and `Fx/` folders of Infrastructure.IntegrationTests.

---

## 11. Locked in this spec

No new ADR. [ADR 0019](../adr/0019-fx-rate-source-and-refresh.md) keeps its decision: a local table, and a read path that never calls the source.

| Item | Lock |
| --- | --- |
| Where the guard is | On the read. No row is refused, changed or deleted |
| Closed since | The `changedAt` of the close that last took the day into the closed period; worked out from the close date changes; nothing stored |
| A late row | `FetchedAt` at or after that instant; late for a day of a Tenant |
| The read of a closed day | The newest row on or before the day that is not late; the age limit and the statuses as they are |
| Which reads | The valuation of a day, the tax year read, the fold of funds under management |
| A hole | Stays while the day stays closed |
| A reopening | Makes the day not closed; the next close takes the rows in |
| The two tax reports | The closed form of the statement no longer names a price or a rate |
| Script, routes, fields, permissions, problem codes, events, jobs, settings | None |

### Points confirmed

Confirmed on 2026-12-01, every one as recommended. Each point states the recommendation, written into the rules above, and the alternative that was not taken.

1. **The guard is on the read, not on the insert** (R2, R5). This refines the roadmap row, which says "a guard on price and rate rows". Recommended: `FxRates` has no Tenant and a close date is one Tenant's. A store that kept a row out because a day is closed would need one date for the platform, and the close of one Tenant would then leave every other Tenant without a rate, also after the history floor date moves back or a currency is activated. On the read each Tenant keeps its own closed days, an open day and another Tenant get the full history, and one rule serves both tables. Alternative: the two stores skip a missing row dated in a closed period, per Instrument's Tenant for a price and by the latest close date of any Tenant for a rate.
2. **The instant is worked out from the close date changes; nothing is stored** (R3). Recommended: the changes are already the record of every close, they are never changed, and a Tenant has few. Alternative: a column on the Tenant with one instant, which is wrong for a day that an earlier close took in (example 2); or a table with one row per closed day.
3. **Per day, by the close that last took the day in** (R3). Recommended: a figure of a day should stop changing when that day is closed, not when the close date last moved. With the time of the latest change as the one cut, every later close would take in the late rows of every earlier period. Alternative: one cut for the whole closed period.
4. **A hole stays** (R14). Recommended: one rule, and "the read equals the stored day" then has no exception (R11). A figure that goes from none to a number is a change of a closed day too. Alternative: a late row is taken when without it the line has no row inside the age limit, so that an incomplete closed day or tax year can still become complete. A closed figure would then never change once it has a value, and the reports would have to keep naming a price or a rate as a cause.
5. **Every read of a past day for a Tenant: the valuation of a day, the tax year read and the fold** (R7). Recommended: these are the reads that the stored days and the reports rest on, and one helper serves them. Alternative: the valuation of a day and the tax year read only, which leaves the fold of a closed day of funds under management changing with a late rate.
6. **The Tenant of what is read, not of the caller** (R6). Recommended: a SystemAdmin, a job and a TenantAdmin must get the same figure for the same account and day. Alternative: the current Tenant of the request, which a job does not have.
7. **No lock between a store and a close** (R9). Recommended: the gap is one write of a job, it can change a figure once and damages nothing, and the fix is a lock that every close and every price job would share across Tenants. `fx-rate-history-sync` reads the time before each write so that the gap is not a whole run. Alternative: an application lock that the stores take shared and the change command takes exclusively.
8. **The closed form of the two statements loses the price and the rate** (R13). Recommended: the statement says what can still make a later report differ, and after this slice a price or a rate no longer can. It says so in one clause. Alternative: leave the sentences as they are, which would warn of something that cannot happen.
9. **The list routes show every row, and no field marks a late row** (R16, R17). Recommended: a row is late for a day of a Tenant, and `/fx-rates` has no Tenant; `fetchedAt` is on each row, and the close date changes have their `changedAt`. Alternative: `closedSince` on the valuation read, or a `storedBefore` filter on the two lists, so that the row a closed day reads can be asked for.
10. **It holds for every closed day from the deploy on, also for one closed before** (R18). Recommended: one rule for every closed day, and the one change at the deploy goes back to the figure of the close. Alternative: only for a day closed after the deploy, which needs a date in configuration that every read compares.
11. **One glossary term: "Late row (market data)"** (§12). Recommended: the rules, the tests and the portal sentence need one name for it, beside "Final row (market data)". "Closed since" is explained inside it. Alternative: no term, and the long form everywhere.
12. **No portal page** (§9). Recommended: no item changes, and the reports say it where a Customer reads it. A sentence on "Value on a day" is a page contract row. Alternative: that sentence in this slice.

### Found while writing

- **The rate table has no Tenant.** `InstrumentPrices` is keyed by an Instrument, which is a Tenant's, but `FxRates` is shared (fx-rates R8). The roadmap row was written as a guard on rows; a guard on rows cannot be one Tenant's. Point 1 is the answer.
- **A row can be late for one day and not for a later one.** In example 1, suppose 1 April has no bar and T1 closes through 30 April on 11 May. The bar of 31 March, stored on 13 April, is late for 31 March (closed since 10 April) and not for 1 April (closed since 11 May). So 31 March is valued at 10.40 and 1 April at 11.00, the price "of 31 March". Each day is fixed as it read when it was closed.
- **With stored External days a hole is for good.** The valuation run stores the closed days at 13:00 UTC, and from then on the close date cannot move back before them (closed-day-valuations R15). A Tenant with an External account has less than a day to undo a close. After that, a line with no price on a closed day stays not valued, and a closed tax year that lacked a rate stays incomplete. Today the late row would complete it. Point 4 names the softer rule.
- **A close made early on its day leaves out what the jobs of that day repair.** The latest close date is the last final day, `D`. The jobs of day `D + 2` run at 11:30 and 12:00 UTC and can still insert a missing row of `D`. A close through `D` made before that leaves such a row out. In normal running the rows of `D` arrive on `D + 1`.
- **A history floor date that moves back does not reach a closed Tenant.** The rows of the new range are stored for everyone and are late for every day the Tenant has closed. market-data-history R2 says how early the floor must be for a tax year to be complete; for a Tenant that has closed that tax year, the floor has to be right before the close.
- **A stored day of a Custodial account can still differ from its read.** It is stored when it is final, the close can come later, and a row stored between the two counts for the read (R11). Before this slice the difference could appear at any time; now only until the day is closed.
- **`fx-rate-history-sync` stamps a whole run with one time** (`FxRateHistorySyncJob` reads the clock once). R9 changes it. The other three writers read the clock at each write already.
- **A late row costs a read nothing visible.** No item says that a row was left out. A person who compares a closed day with the prices list sees a newer row than the line used, and has to compare its `fetchedAt` with the close date changes, which only a TenantAdmin reads (period-close R30). Point 9 names the field that would say it.
- **The closing value of `Y` and the opening value of `Y + 1` stay equal.** Both are read as of 31 March `Y` (tax-year-events R22), and a day is closed or not for both.

Still open, not this slice:

- A late row that fills a figure which had none (point 4)
- `closedSince` on the valuation read, and a `storedBefore` filter on the two list routes (point 9)
- A sentence on "Value on a day" and on the Period close page (roadmap PA12)
- A check of `complete` before a close, as advice on the Period close page or as a rule
- A guard on a change of an Instrument's classification, the cause that is left for a closed tax year
- A correction the source makes to a final row (market-data-history §2 Out)

---

## 12. Changes to other docs

Made when this spec was accepted (2026-12-01). Each doc was changed in place.

| Doc | Change |
| --- | --- |
| [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) | §10.1 row LF3 and §10.3 step 7: accepted. §2 "Period close" and "Stored results": a closed day reads the rows it was closed with |
| [market-data-history.md](market-data-history.md) | R4: a note that a row inserted later is late for a day closed before, and is still inserted. R22: narrowed by R16 here. §2 Out and "Still open". History row |
| [instrument-prices.md](instrument-prices.md), [fx-rates.md](fx-rates.md) | The read rule of each (instrument-prices R6, fx-rates R7): for a closed day of the Tenant, the newest row that is not late. A note at instrument-prices R7 and fx-rates R8: the rows stay shared. History rows |
| [period-close.md](period-close.md) | R25: a price or a rate row inserted later is no longer in "Not guaranteed". R32: the reads of a closed day. §2 Out, "Found while writing" and "Still open": closed by this spec. History row |
| [account-valuation.md](account-valuation.md) | R9, R10: the row of R5 here for a closed day. R13: a closed day no longer changes with a late row. History row |
| [valuation-run.md](valuation-run.md), [closed-day-valuations.md](closed-day-valuations.md) | valuation-run R10: for a closed day the read no longer differs by a late row. closed-day-valuations R10: equal for good. Its §2 Out, story 7, "Found while writing" and "Still open". The test case of §10. History rows |
| [valuation-history.md](valuation-history.md) | R10: the rate of a closed day is the row of R5 here. R17: an External account of a past date. History row |
| [tax-year-events.md](tax-year-events.md) | R18, R22: the rate and the two values of a closed day. R32: a price or a rate row inserted later no longer changes a closed tax year. "Still open". History row |
| [tax-cost-threshold.md](tax-cost-threshold.md), [fif-income.md](fif-income.md) | tax-cost-threshold R26 and fif-income R27: for a closed tax year only a classification and a reopening change the answer. History rows |
| [closed-tax-year.md](closed-tax-year.md) | R7: cause (a) is removed. R9, R10 and the statement table: the sentences of R13 here. Example 2 row 3. §2 Out and "Still open": closed by this spec. A History section |
| [fif-report.md](fif-report.md), [income-summary.md](income-summary.md) | fif-report R16 and income-summary R25: the closed form of the statement. income-summary R21. History rows |
| [cost-on-a-past-day.md](cost-on-a-past-day.md) | A note at R12: with the cost, the value of a closed day is now fixed too |
| [valuation-roadmap.md](../roadmaps/valuation-roadmap.md), [fif-roadmap.md](../roadmaps/fif-roadmap.md) | valuation-roadmap §6 "Changing a past price or FX rate": a late row is left out of a closed day. fif-roadmap §1.2 and Q15: a price or a rate no longer changes a closed tax year |
| [adviser-portal-valuation-of-a-day.md](../adviser-portal/adviser-portal-valuation-of-a-day.md), [adviser-portal-period-close.md](../adviser-portal/adviser-portal-period-close.md) | "Still open": the sentence of PA12 |
| [api-design.md](../api-design.md) | §7: a note at the valuation read, the tax year read and the two list routes. Change log |
| [domain-model.md](../domain-model.md) | `ClosedPeriod.ClosedSince`. Change log |
| [glossary.md](../glossary.md) | New: "Late row (market data)". "Final row (market data)", "Closed period", "Closed tax year", "Stored valuation" and "Valuation day": a closed day keeps the rows it was closed with |
| [features/README.md](README.md), [future-plans.md](../future-plans.md) §9, [README.md](../README.md) | Status: LF3 accepted |

---

## 13. Suggested commits

Removed when the slice landed (2026-12-01). The commits are in git.

---

## 14. History

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-25 | [fund-units.md](fund-units.md) | R4: a note that the price row of a closed pricing day of a unit Instrument is stored before the close. No rule changed. Accepted, landed 2026-12-26 |
| 2026-12-27 | [fund-pricing-errors.md](fund-pricing-errors.md) | R5: a note, a price check of a closed day leaves out a late row. No rule changed. Accepted, landed 2026-12-27 |
