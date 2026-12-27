---
title: Ledger replay - rebuild and repair
status: accepted
language: en
owner: ""
created: 2026-11-29
last_updated: 2026-12-27
related:
  - ../roadmaps/ledger-replay-roadmap.md
  - ../adr/0022-derived-cost-restated-in-place.md
  - ../adr/0011-ledger-cash-holdings-reversal.md
  - ../future-plans.md
  - ../fixes/ledger-write-guards.md
  - ledger-check.md
  - backdated-entries.md
  - reverse-in-any-order.md
  - posting.md
  - holdings.md
  - buy-sell.md
  - split.md
  - leg-accounts.md
  - adjustments.md
  - custody-modes.md
  - transaction-source.md
  - account-valuation.md
  - valuation-run.md
  - tax-year-events.md
  - tax-cost-threshold.md
  - reports.md
  - tenants.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../architecture.md
  - ../glossary.md
  - period-close.md
  - outside-date-booking.md
  - tenant-admin-ledger-reads.md
  - managed-funds.md
  - fund-pricing-errors.md
---

# Ledger replay: rebuild and repair

Step 2 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §8. It covers roadmap item **LR2** and writes the decisions **Q3** (a restated cost lives on the leg), **Q4** (every restatement is recorded) and **Q12** (one engine for both custody modes) as rules. Q3 is also [ADR 0022](../adr/0022-derived-cost-restated-in-place.md), accepted with this spec. It answers the two points LR2 left open: what happens to a reader that kept an old figure, and whether the trigger is a route or a script.

[ledger-check](ledger-check.md) works the cost of a holding out again in the order of the dates and shows it beside the stored figures. It writes nothing. This slice is the write. A **ledger replay** stores the result of the holding walk for one holding: the cost of each releasing leg, and the `Holdings` row. Every changed leg is a **restatement**, and every ledger replay leaves a record with the cost before and after. A **ledger repair** is the manual trigger: a SystemAdmin runs a ledger replay for one holding, for one Account or for every holding of a Tenant that the ledger check lists.

New: script `0064_ledger_replays.sql` with the tables `LedgerReplays` and `LedgerReplayLegs`; routes `POST /ledger-replays`, `GET /ledger-replays` and `GET /ledger-replays/{id}`; Domain types `HoldingRebuild`, `LedgerReplay` and `LedgerReplayLeg` with their values and enums, and the member `Transaction.RestateReleasedCost`; Application service `LedgerReplays`, command `RepairLedger`, queries `GetLedgerReplays` and `GetLedgerReplayById`; ADR 0022. No permission, problem code, domain event, `TransactionType`, port, job or setting. No Transaction is posted. No portal page and no simulator change.

**Status is `accepted` (2026-11-29).** The sixteen points of §11 were confirmed on 2026-11-29: point 2 with a change made in discussion (the routes are top-level, `/ledger-replays`, with the Tenant in the body or the query), every other one as recommended. They are written into the rules. ADR 0022 was accepted with this spec. The changes to the docs listed in §12 were made when it was accepted. It is a build contract. Landed 2026-11-29.

Notes from landing:

- §5: `HoldingRebuild` is in `src/Domain/Ledger/HoldingRebuild.cs`. `HoldingRebuildPlan(Outcome, Check, Restatements, Before, After, ProjectionBefore)` and `LegRestatement(Leg, CostBefore, CostAfter)` are records; `Before` is `Check.Legs`. `LedgerReplay.Record(plan, tenantId, accountId, instrumentId, cause, ranByUserId, replayedAt, costCurrency)` also refuses a `Repair` with no person, as the CHECK of §6 does. The cost setter of `TransactionSecurityLeg` is `RestateCost`, `internal`. The test that lists the public members of `Transaction` (`TransactionTests.PostedHeader_ExposesNoMutator`) now names `RestateReleasedCost` beside `Reverse`, and checks that `TransactionSecurityLeg` has no public mutator.
- R6: confirmed. A restated leg gets a `LastModified` later than its `Created`, a `LastModifiedBy` and a new `RowVersion`; the header of its Transaction keeps its `LastModified` and its `rowVersion`.
- §6: both tables also have an FK to `Tenants (Id)`, as `ValuationRuns` has. The CHECKs are `CK_LedgerReplays_Cause`, `_RanBy`, `_Quantity`, `_CostAfter`, `_NoCostAtQuantity0`, `_ProjectionBefore` and `_RestatedLegs`, and `CK_LedgerReplayLegs_CostAfter` and `_CostChanged`.
- §7: `ILedgerReplays.ReplayHoldingAsync(tenantId, accountId, instrumentId, cause, ranByUserId)` takes internal ids and answers `LedgerReplayResult(Plan, Record)`, with the record `null` unless the holding was rebuilt. It saves twice inside the caller's database transaction: the restated legs first, because `HoldingProjection.SyncAsync` reads the legs from the database, then the row and the record. It is registered beside `LedgerChecks`.
- R27, R37: the ids of the body and of the query are read as strings, so a value that is not a GUID is a 400 at its field; the body refuses an unknown member. The messages are `tenantId is required.`, `tenantId must be a GUID.`, `accountId must be a GUID.`, `instrumentId must be a GUID.` and `accountId is required with instrumentId.`.
- R33: `account` and `instrument` are the reference objects of the ledger check. A candidate that is `Unchanged` when it is planned again under the lock counts in `unchanged`.
- §10: the `Reversal` of examples 1 and 4 is written by `LedgerCheckHttp.InsertReversalBeforeTheGuardAsync`. The tax year read is compared before and after without its `ledgerReadAt`.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| The cost on a posted `Sell` or `StockOut` leg | Never changes (posting R10) | A ledger replay may restate it. It is the second named exception to posting R10 (ADR 0022) |
| A holding the ledger check lists as `CostDiffers` | Left as it is (ledger-check R23) | A ledger repair restates its releasing legs and writes its `Holdings` row. The check then answers `Agrees` |
| A holding damaged by a reverse before the reversal guard | Listed, not repaired (ledger-write-guards Decision 8) | Repaired by a ledger repair |
| A holding whose legs sum to a cost below 0, so that every add is refused | Stays refused | Accepts adds again after a ledger repair (example 4) |
| A holding whose walk has a fault | Listed | Still listed. It is reported by the ledger repair and not rebuilt |
| A record of a changed figure | There is no changed figure | One row per ledger replay and one row per restated leg, with the cost before and after |
| A backdated entry on an External account | Accepted with no check. The cost follows the order of writing | Unchanged. The holding can differ again, and a ledger repair repairs it again. The check on the write is roadmap LR3 |
| Reversing a Transaction that is not the latest security activity | Refused (ledger-write-guards Decision 1) | Unchanged by this slice. Accepted since [reverse-in-any-order](reverse-in-any-order.md) (2026-11-29) |

The rule that distinguishes this slice: it changes derived figures only, and never without a record. A fact stays a fact: the quantity of every leg, the cost of a fact leg, every cash leg. A ledger replay posts no Transaction.

### 1.1 Worked examples

Roadmap W10 asks for worked examples before the spec. Examples 1 to 3 are the holdings of [ledger-check](ledger-check.md) §1.1, continued. The figures are made up; the tests use them as written. All times are UTC. Every Account is in USD and every Instrument is quoted in USD, with no fee. Cost has 4 decimal places; trailing zeros are left off.

**Example 1: the holding damaged before the reversal guard.** The External account E1 with `AAA`. The ledger check lists it as `CostDiffers`: one leg differs, and the stored cost is 500 too high.

| Leg | Cost before | Cost after |
| --- | --- | --- |
| S1 `StockIn` 100, cost 1,000 (reversed) | +1,000 | +1,000 |
| S2 `StockIn` 100, cost 2,000 | +2,000 | +2,000 |
| S3 `StockOut` 100 | −1,500 | **−2,000** |
| S4 `Reversal` of S1 | −1,000 | −1,000 |
| S5 `StockIn` 10, cost 100 | +100 | +100 |
| The sum of the legs | 10 / 600 | 10 / 100 |
| The `Holdings` row | 10 / 600 | 10 / 100 |

The ledger replay restates one leg, S3. Its record has `costBefore` 600, `costAfter` 100 and one leg row: S3, −1,500 to −2,000.

**Example 2: the entry dated before a sale.** The External account E2 with `BBB`. The ledger check lists it as `CostDiffers`: two legs differ, and the stored cost is 86.25 too high.

| Leg | Cost before | Cost after |
| --- | --- | --- |
| B1 `Buy` 100 at 10.00 | +1,000 | +1,000 |
| B2 `Sell` 40 | −400 | **−520** |
| B3 `Buy` 100 at 16.00 | +1,600 | +1,600 |
| B4 `Split` to 320 | 0 | 0 |
| B5 `StockIn` 30, cost 300 (reversed) | +300 | +300 |
| B6 `Reversal` of B5 | −300 | −300 |
| B7 `Sell` 90 | −618.75 | **−585** |
| The sum of the legs | 230 / 1,581.25 | 230 / 1,495 |
| The `Holdings` row | 230 / 1,581.25 | 230 / 1,495 |

The record has `costBefore` 1,581.25, `costAfter` 1,495 and two leg rows.

**Example 3: a fault.** The External account E3 with `CCC`. The walk meets a `StockOut` with nothing held: `ReleaseFromNothing`. The ledger repair reports the holding as not rebuilt, with its fault. No leg and no row changes, and no record is written. The cash of E3, which was below 0 at a step, is not part of this slice: cash is a plain sum and nothing in it is derived.

**Example 4: a holding with no row, whose legs sum to a cost below 0.** The second case of [ledger-write-guards](../fixes/ledger-write-guards.md) Problem 1, on the External account E4 with `DDD`. The reverse of D1 was accepted before 2026-11-16.

| # | `bookedAt` | Transaction | Leg quantity | Leg cost, as stored | `Holdings` after |
| --- | --- | --- | --- | --- | --- |
| D1 | 2 Feb 2026 | `StockIn` 100, cost 1,000 | +100 | +1,000 | 100 / 1,000 |
| D2 | 3 Feb | `StockIn` 100, cost 100 | +100 | +100 | 200 / 1,100 |
| D3 | 4 Feb | `StockOut` 100 | −100 | −550 | 100 / 550 |
| D4 | 5 Feb | `Reversal` of D1 | −100 | −1,000 | no row; the legs sum to 0 / −450 |

Today a `StockIn` of 10 with cost 100 on this holding is refused with 400 `Holding cost cannot be negative.`: the legs would sum to −350. The holding walk leaves D1 and D4 out. D2 gives 100 / 100. D3 releases all 100, so it should carry −100. The ledger replay restates D3 from −550 to −100. The legs then sum to 0 / 0. There is no row before and none after. The record has `costBefore` −450, `costAfter` 0 and `projectionBefore` `null`. The same `StockIn` is then accepted, and the holding reads 10 / 100.

**Example 5: the holding of example 2 differs again.** After the ledger repair of example 2, a `Buy` of 100 at 12.00 is entered on E2 with a `bookedAt` of 22 March (B8). It is accepted as today (roadmap LR3 is not built). Posting adds 1,200 to the row: 330 / 2,695. In the order of the dates B8 falls between the `Split` of 20 March and the `Sell` of 27 March:

| Step | Leg | Quantity after | Cost after | The leg should carry | Stored |
| --- | --- | --- | --- | --- | --- |
| 1 | B1 | 100 | 1,000 | +1,000 | +1,000 |
| 2 | B3 | 200 | 2,600 | +1,600 | +1,600 |
| 3 | B2, releases 40 of 200 | 160 | 2,080 | −520 | −520 |
| 4 | B4 | 320 | 2,080 | 0 | 0 |
| 5 | B8 | 420 | 3,280 | +1,200 | +1,200 |
| 6 | B7, releases 90 of 420: 3,280 × 90 ÷ 420 | 330 | 2,577.1429 | **−702.8571** | −585 |

The ledger check lists the holding again. A second ledger repair restates B7 from −585 to −702.8571, and the row reads 330 / 2,577.1429. B7 now has two leg rows, in two records: −618.75 to −585, then −585 to −702.8571. B2 has one.

What the examples show:

- **Only releasing legs change.** Every `StockIn`, `Buy` and `Split` keeps its figures, and so does a reversed Transaction and its Reversal (R3).
- **The sum still holds.** After each ledger replay the sum of the legs, the `Holdings` row and the walk give the same cost (R14).
- **A repair can unblock a holding.** In example 4 the holding refused every add. After the repair it accepts them (R14).
- **A fault is not rebuilt.** The walk of example 3 has no cost to store (R9).
- **The posted figure is never lost.** In example 5 the two rows of B7 form a chain back to the cost it was posted with (R24).
- **A repair does not last on an External account.** Until LR3 checks a backdated entry and replays in the same database transaction, a holding can differ again (R35).

---

## 2. Scope

**In**

- ADR: [0022](../adr/0022-derived-cost-restated-in-place.md) (accepted), the second exception to posting R10
- Domain: `HoldingRebuild.Plan` with `HoldingRebuildPlan`, `LegRestatement` and `HoldingRebuildOutcome`; `Transaction.RestateReleasedCost`; the aggregate `LedgerReplay` with `LedgerReplayLeg` and `LedgerReplayCause`
- Database: script `0064_ledger_replays.sql`
- Application: service `LedgerReplays`, command `RepairLedger`, queries `GetLedgerReplays` and `GetLedgerReplayById`
- HTTP: `POST /ledger-replays`, `GET /ledger-replays`, `GET /ledger-replays/{id}`
- Tests listed in §10

**Out**

- A check when a Transaction is written, and a ledger replay inside a create. A backdated entry is still accepted with no check, and its release still comes from the `Holdings` row: roadmap LR3
- The reversal order rule. This slice left it as it was; it went with [reverse-in-any-order](reverse-in-any-order.md) (accepted 2026-11-29)
- Cost on a past day: [cost-on-a-past-day](cost-on-a-past-day.md) (LR5, accepted 2026-11-30). Period close: [period-close](period-close.md) (LR6, accepted 2026-11-30)
- Repairing a holding whose walk has a fault. It is reported (R9)
- Cash. An Account whose cash was below 0 at a step stays listed by the ledger check. Nothing in cash is derived (R36)
- Restating a fact: a quantity, the cost of a fact leg, a cash amount, a fee, an FX rate, a tax amount, a `bookedAt` (R3)
- Restating a stored result of the past: a stored valuation, an interest accrual, an entitlement, a stored report execution (R19)
- Undoing a ledger replay. The record says what changed; no route puts a cost back
- A scheduled or automatic repair, a job, and a stored run for a repair request (§11, points 4 and 5)
- A mark on the Transaction item, a TenantAdmin reader of the records, and a notice to anybody (§11, point 12). The TenantAdmin reader of the records is [tenant-admin-ledger-reads](tenant-admin-ledger-reads.md) (accepted 2026-11-30); a ledger repair stays a SystemAdmin's
- The tax cost in NZD. It is its own walk per Customer and reads no releasing leg ([tax-cost-threshold.md](tax-cost-threshold.md))
- Tax lots and any cost rule other than the average (roadmap §6)
- Any portal or Back Office page

---

## 3. Stories

1. As a SystemAdmin I repair one holding, one Account or every holding of a Tenant that the ledger check lists, so that the stored cost follows the order of the dates.
2. As a SystemAdmin I see which holdings were rebuilt, which could not be and why, and I read afterwards which legs changed and by how much.
3. As a SystemAdmin I run the same repair twice and the second run changes nothing.
4. As a developer I work a holding out by hand on a worksheet and get the cost of every leg the repair stores.
5. As an auditor I read the cost a leg was posted with, and every figure it carried since, from the records.
6. As roadmap items LR3 and LR4 I call one method that replays one holding inside my own database transaction, with my own cause.
7. As a TenantAdmin I read the records of my own Tenant and cannot run a repair (403) ([tenant-admin-ledger-reads](tenant-admin-ledger-reads.md)). As an Adviser or a Customer I cannot call the routes (403). A repair or a list for one Tenant never changes or shows a holding of another.

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Access.** `POST /ledger-replays` takes `tenants.manage`, which only a SystemAdmin holds. `GET /ledger-replays` and `GET /ledger-replays/{id}` take `ledger-replays.read`, which a SystemAdmin and a TenantAdmin hold ([tenant-admin-ledger-reads](tenant-admin-ledger-reads.md) R1). Missing / dead Bearer → 401, never 302. An Adviser or a Customer → 403 on the three routes; a TenantAdmin → 403 on the POST. The routes are top-level, as `/valuation-runs` is: a SystemAdmin has no Tenant, so the POST and a SystemAdmin's list name one with `tenantId` (the Tenant `PublicId`), in the body and in the query. Missing or not a GUID → 400 `errors.TenantId`; an unknown Tenant → 404. A disabled Tenant is repaired and read by a SystemAdmin like any other. A TenantAdmin reads the caller's own Tenant and never names one (R37, R38); a TenantAdmin of a disabled Tenant → 403. |
| R2 | **Ids.** Path `{id}`, `tenantId`, `accountId`, `instrumentId`, `transactionId` and every JSON `id` are `PublicId`. Internal ints never appear. |

### 4.2 What a ledger replay may change

| ID | Rule |
| --- | --- |
| R3 | **Derived figures only (ADR 0022 rules 1–3).** A ledger replay of a holding changes two things: the cost of a releasing leg (ledger-check R6) that the walk does not leave out, and the `Holdings` row of the holding. It changes nothing else: no quantity, no cost of a fact leg, no leg of a reversed Transaction or of a `Reversal`, no cash leg, no field of a Transaction header, no detail row, no `bookedAt`, no cost currency. |
| R4 | **Only a ledger replay restates (ADR 0022 rule 4).** No route, script or other code path updates the cost of a posted leg. This is the second named exception to posting R10. The first, the single write of `ReversedByTransactionId`, is unchanged. |
| R5 | **The new cost** of a restated leg is the cost the holding walk says it should carry (ledger-check R9): `−released`, from `AverageCost.Release` with 4 decimal places. It is `≤ 0`. |
| R6 | **The mark on a leg.** The audit interceptor writes the `LastModified` and `LastModifiedBy` of a restated leg, and its `RowVersion` changes. The header of its Transaction is not touched: its `LastModified`, its `rowVersion` and its `ReversedByTransactionId` stay. No column is added to a leg. |

### 4.3 The plan

| ID | Rule |
| --- | --- |
| R7 | **A function first (roadmap W4).** `HoldingRebuild.Plan(legs, projection)` takes the input of `HoldingCheck.Compute` (ledger-check R18): every security leg of one `(Account, Instrument)` and its `Holdings` row, or none. It calls `HoldingCheck.Compute` and answers a plan: the outcome, the restatements, and the figures before and after. It reads no clock and no store. |
| R8 | **Outcome.** The first row of the table below that applies. Only `Rebuilt` leads to a write. |
| R9 | **`Fault`: reported, not rebuilt (roadmap LR2, ADR 0022 rule 10).** A holding whose walk has a fault (ledger-check R11) is not changed at all: no leg, and not its row, also when the row does not agree with the legs. The walk has no cost to store. The plan carries the fault. |
| R10 | **`Unbalanced`: reported, not rebuilt.** The legs that the walk leaves out (ledger-check R5) do not sum to 0 in quantity or in cost. Restating the releasing legs cannot then make the sum of the legs equal the walk (R14). It is not expected: a `Reversal` is the exact opposite of its original (buy-sell R16), and R3 never changes either of them. The function must still say what it does with such an input. |
| R11 | **`Unchanged`.** No leg differs and the row agrees with the legs (`projectionAgrees`, ledger-check R20). Nothing is written. |
| R12 | **`Rebuilt`.** One restatement per leg that differs (ledger-check R9): the leg, the cost it stores and the cost it should carry. `before` is the sum of the legs as read (the `legs` of ledger-check R18). `after` is the quantity of `before` with the cost of the walk. The row after is `after`, or no row when the quantity is 0. |
| R13 | **The row alone.** A holding with no leg that differs, whose row does not agree with the legs, is `Rebuilt` with no restatement: the row is written from the legs. holdings R14 says this never happens; if it does, the repair corrects it and the record shows it. |
| R14 | **The sum still holds (roadmap W7).** After a ledger replay the sum of the cost of every security leg of the holding, the cost of the `Holdings` row and the cost at the end of the walk are equal. The quantity is unchanged. The cost is `≥ 0`, and 0 with no row when the quantity is 0. A ledger check of the holding then answers `Agrees` with `projectionAgrees` `true`. A write that was refused because the legs summed to a cost below 0 is accepted again (example 4). |

Outcomes of R8, in the order they are tested:

| Outcome | When | Written |
| --- | --- | --- |
| `Fault` | The holding walk has a fault | Nothing |
| `Unbalanced` | The quantity or the cost of the legs left out does not sum to 0 | Nothing |
| `Unchanged` | No leg differs, and the row agrees with the legs | Nothing |
| `Rebuilt` | Anything else: at least one leg differs, or the row does not agree with the legs | The restated legs, the row and the record |

### 4.4 The write

| ID | Rule |
| --- | --- |
| R15 | **One holding, under the Account lock, in one database transaction (roadmap W3, W5).** `LedgerReplays.ReplayHoldingAsync` runs inside a database transaction that already holds the lock on the Account row (leg-accounts R11). It reads every security leg of the holding and its `Holdings` row, calls `HoldingRebuild.Plan`, and on `Rebuilt` restates each leg through `Transaction.RestateReleasedCost`, writes the row with `HoldingProjection` and adds the record (R20). The three writes commit together or not at all. Roadmap LR3 and LR4 call the same method inside the database transaction of the entry or the Reversal that causes the replay. The create routes and the reverse route call it too, on an External account, inside the database transaction of the entry or the Reversal, with the Transaction that causes it ([backdated-entries](backdated-entries.md) R18, R25). Every reverse of a Transaction with a security leg calls it, by hand or by a flow and on either custody mode ([reverse-in-any-order](reverse-in-any-order.md) R18). |
| R16 | **Decided under the lock.** The plan is made from the legs read after the lock is taken. A figure read earlier, by the ledger check or by a caller, never decides what is written. |
| R17 | **Both custody modes (roadmap Q12).** An External and a Custodial holding are replayed by the same function and the same rule. A Custodial holding is expected to have nothing to restate (ledger-check R21); one that the check lists is rebuilt like any other. A reverse on a Custodial account restates the later legs of its holding (reverse-in-any-order R18). |
| R18 | **No status is checked.** A ledger replay posts no Transaction, so the rules of a write do not apply to it. A holding is rebuilt on a Closed Account, for a Disabled Customer, in a disabled Tenant, on an Account with a portfolio assignment, and beside open orders, open transfers and reserved quantity. None of them reads a cost. |
| R19 | **No Transaction, no event, no stored result (roadmap W8, ADR 0022 rule 14).** A ledger replay adds no Transaction and no leg, raises no domain event, writes no outbox message and no idempotency record. It restates no stored result of the past: a stored valuation, an interest accrual, an entitlement and a stored report execution with its file stay as written. A reader of now shows the new figure from the next read on: the `cost` of the holdings reads (holdings §8.1) and every figure a reader works out from it, a report generated later, and the `cost` of the security part of a Transaction on `GET /transactions`. A valuation of a day has no cost (account-valuation R17) and does not change. No tax figure changes: the tax year read and the tax cost take cost only from fact legs (tax-year-events R14, R16; tax-cost-threshold R5–R9). A replay on a fund account changes no unit price and shows no difference in a price check: a cost is in no net asset value ([fund-pricing-errors.md](fund-pricing-errors.md) R8, R47; accepted 2026-12-27, landed 2026-12-27). |

### 4.5 The record

| ID | Rule |
| --- | --- |
| R20 | **One record per ledger replay (roadmap Q4, W9).** A `Rebuilt` holding gets one `LedgerReplay`: the Tenant, the Account, the Instrument, the cause (R26), `replayedAt` (the platform time, read after the lock), the person who caused it, the quantity of the holding, the cost currency, `costBefore` and `costAfter` (the cost of `before` and of `after`, R12), the `Holdings` row before (its quantity and cost, or none), and the number of restated legs. A record caused by a hand entry or a hand reverse also names that Transaction, `CauseTransactionId` ([backdated-entries](backdated-entries.md) R28, R29). A record that a flow's reverse caused has no person (reverse-in-any-order R20). A record caused by a flow's Transaction booked on its outside date has no person either ([outside-date-booking](outside-date-booking.md) R23, accepted 2026-11-30). |
| R21 | **One row per restated leg.** A `LedgerReplayLeg`: the Transaction of the leg, `costBefore` and `costAfter`. The two differ. A leg that was not restated has no row. A Transaction has at most one security leg on a holding (holdings §6), so the Transaction names the leg. |
| R22 | **Written with the change.** The record and the restated legs are written in the same database transaction (R15). There is no restated leg without a row, and no row without a restated leg. |
| R23 | **Never changed.** A `LedgerReplay` and its legs are not updated or deleted. No route changes one. |
| R24 | **The posted figure is never lost (ADR 0022 rule 13).** For one leg, the `costBefore` of each row equals the `costAfter` of the row before it, in the order of `replayedAt`. The first `costBefore` is the cost the leg was posted with. The last `costAfter` is the cost the leg stores now. |
| R25 | **Nothing is recorded when nothing changes.** `Unchanged`, `Fault` and `Unbalanced` write no record. |
| R26 | **Cause.** `LedgerReplayCause` has one value in this slice: `Repair`, a ledger repair by a person (R27). Roadmap LR3 and LR4 add their own causes, with the Transaction that caused the replay. [backdated-entries](backdated-entries.md) R28 adds `Entry` (a hand entry on an External account) and `Reversal` (a hand reverse there), each with the Transaction that caused it; a `Repair` names none. `Reversal` is also the cause of a reverse on a Custodial account and of a flow's reverse (reverse-in-any-order R20). `Entry` is also the cause of a flow's Transaction booked on its outside date on a Custodial account, with no person ([outside-date-booking](outside-date-booking.md) R23, accepted 2026-11-30); `CK_LedgerReplays_RanBy` then asks a person only of a `Repair` (script `0068`). |

### 4.6 The ledger repair

| ID | Rule |
| --- | --- |
| R27 | **Route.** `POST /ledger-replays` with `{ tenantId, accountId, instrumentId }` → 200 with the result of R33. `tenantId` is required (R1); the other two are optional. The scope is every holding of the Tenant; with `accountId`, every holding of that Account; with both, one holding. `instrumentId` without `accountId` → 400 `errors.AccountId` (`accountId is required with instrumentId.`). An id that is not a GUID → 400 at its field. An Account or an Instrument that is missing, or does not belong to the Tenant of `tenantId`, → 404. A scope with no security leg is not an error: `checked` is 0. The holdings of a fund account are in the scope as those of any Account of the Tenant, and `accountId` may name a fund account. In the result and in a ledger replay record, the `account` object of a fund account names the managed fund where it names a Customer (ledger-check R17) ([managed-funds.md](managed-funds.md) R15, R36; accepted and landed 2026-12-25). |
| R28 | **Candidates.** The command reads the ledger check of the scope (ledger-check R17, R26: one read at `SNAPSHOT`). A **candidate** is a holding that the check does not answer `Agrees` for, or whose `projectionAgrees` is `false`. `checked` is the number of holdings that read walked. A holding that is not a candidate is not locked and not read again. |
| R29 | **One database transaction per Account.** For each Account with a candidate, in ascending internal Account id: one database transaction that locks the Account row and runs R15 for each of its candidates, in ascending internal Instrument id, with cause `Repair` and the caller as the person. |
| R30 | **Each Account on its own.** The repair is all-or-nothing per Account, not per request. When the database transaction of one Account fails, the request fails and the Accounts before it stay rebuilt. Every Account is left consistent (R14), and a repeat continues with what is left. |
| R31 | **A repeat changes nothing.** A second request with the same scope finds no leg that differs, restates nothing and writes no record. The route takes no `Idempotency-Key`. |
| R32 | **Never automatic.** The repair runs on `webapi`, inside the request, when a person asks for it. There is no job, no schedule and no trigger from another write. A hand entry on an External account, and every reverse of a Transaction with a security leg, cause a ledger replay of their holding in their own database transaction ([backdated-entries](backdated-entries.md) R18, [reverse-in-any-order](reverse-in-any-order.md) R18); nothing else does. A repair is not refused by a close date ([period-close](period-close.md) R26). |
| R33 | **Result.** `{ tenantId, accountId, instrumentId, checked, unchanged, rebuilt, notRebuilt }`. `rebuilt` lists each holding with outcome `Rebuilt`: `{ id, account, instrument, quantity, costCurrency, costBefore, costAfter, restatedLegs }`, where `id` is the `LedgerReplay`. `notRebuilt` lists each candidate with outcome `Fault` or `Unbalanced`: `{ account, instrument, reason, fault }`; `fault` is the fault of ledger-check R25, or `null` for `Unbalanced`. `unchanged` is `checked` less the two lists. Both lists are sorted as ledger-check R27 and are not paged. The answer is 200 and not 201: a request makes no record, one or many. §8.1 shows each shape. |
| R34 | **The ledger check is the preview.** There is no dry run. `GET /tenants/{tenantId}/ledger-check` with the same `accountId` shows every step of every candidate and the cost each leg would get (ledger-check R25). |
| R35 | **A repair does not stop a holding from differing again.** Until roadmap LR3, a backdated entry on an External account takes its release from the `Holdings` row and leaves later legs as they are (buy-sell R15). The ledger check lists the holding again, and a new repair restates it again (example 5). From LR3 on a repair lasts on an External account: every later hand entry on the holding is placed in the order of the dates and ends with a ledger replay ([backdated-entries](backdated-entries.md) R18–R23). A releasing leg booked in the closed period is restated only when its stored cost already differed from the walk, once; while the period stays closed it does not differ again ([period-close](period-close.md) R26). |
| R36 | **Cash is not repaired.** An Account that the ledger check lists for cash below 0 at a step (ledger-check R22) is not changed and not reported here. |

### 4.7 The reads

| ID | Rule |
| --- | --- |
| R37 | **List.** `GET /ledger-replays?tenantId=` → the list envelope of `{ id, tenantId, account, instrument, cause, replayedAt, ranBy, quantity, costCurrency, costBefore, costAfter, projectionBefore, restatedLegs }`, newest `replayedAt` first, then the newest record. `tenantId` is required from a SystemAdmin (R1). A TenantAdmin sends no `tenantId` and reads the records of the caller's Tenant; `tenantId` from a TenantAdmin → 400 `errors.TenantId`, also when it is the caller's own (tenant-admin-ledger-reads R9). Records of every cause are listed for both readers. Optional filters `accountId` and `instrumentId` (each a `PublicId`; not a GUID → 400 at its field; missing or not of that Tenant → 404); either may be sent alone. `ranBy` is `{ id, name }`, or `null` on a record that a flow caused (reverse-in-any-order R28). `projectionBefore` is `{ quantity, cost }` or `null`. The item also has `causeTransactionId`: the Transaction that caused the record, or `null` for a `Repair` ([backdated-entries](backdated-entries.md) R30). |
| R38 | **Item.** `GET /ledger-replays/{id}` → the list item with `legs`: each restated leg as `{ transactionId, bookedAt, type, quantity, costBefore, costAfter }`, in the order of the walk (ledger-check R4). The route names no Tenant: a SystemAdmin reads the record of any Tenant by its id, as a Transaction is read (posting R1), and a TenantAdmin reads a record of the caller's Tenant; a record of another Tenant → 404 for a TenantAdmin (tenant-admin-ledger-reads R10). The item says which Tenant it is in, and is the same for both readers. A missing record → 404. With `causeTransactionId` (R37). |
| R39 | **Reads only.** R37 and R38 write nothing, take no lock and take no `Idempotency-Key`. They read the records as stored and walk nothing. |

Policies: `tenants.manage` covers the POST. `ledger-replays.read` (SystemAdmin and TenantAdmin; added by [tenant-admin-ledger-reads](tenant-admin-ledger-reads.md)) covers the two reads.

---

## 5. Domain

`HoldingRebuild` is in `src/Domain/Ledger`, beside the walk. `LedgerReplay` and `LedgerReplayLeg` are entities.

| Type | Kind | Change |
| --- | --- | --- |
| `HoldingRebuild` | Static (new) | `Plan(legs, projection)` → `HoldingRebuildPlan`. R7–R14. It reads no clock and no store |
| `HoldingRebuildPlan` | Value (new) | `Outcome`, the `HoldingCheck` it was made from, `Restatements`, `Before` and `After` (`HoldingFigure`; `After` is `null` unless the outcome is `Rebuilt`), `ProjectionBefore` |
| `LegRestatement` | Value (new) | The `HoldingLeg`, `CostBefore`, `CostAfter` |
| `HoldingRebuildOutcome` | Enum (new) | `Unchanged = 0`, `Rebuilt = 1`, `Fault = 2`, `Unbalanced = 3` |
| `Transaction` | Aggregate (existing) | New member `RestateReleasedCost(accountId, instrumentId, cost)`: sets the cost of its security leg on that holding. It refuses a Transaction that is not a `Sell` or a `StockOut`, one that has been reversed, a missing leg, a cost above 0, a cost with more than 4 decimal places and a cost equal to the stored one. It is the one member that changes a posted leg (R4) |
| `TransactionSecurityLeg` | Entity (existing) | An internal setter for the cost, called only by `RestateReleasedCost` |
| `LedgerReplay` | Aggregate (new) | `TenantId`, `PublicId`, `AccountId`, `InstrumentId`, `Cause`, `RanByUserId?`, `ReplayedAt`, `Quantity`, `CostCurrency`, `CostBefore`, `CostAfter`, `ProjectionQuantityBefore?`, `ProjectionCostBefore?`, `RestatedLegs`, and its `Legs`. `Record(plan, …)` builds it from a `Rebuilt` plan and refuses any other outcome. No member changes it |
| `LedgerReplayLeg` | Entity (new) | `TransactionId`, `CostBefore`, `CostAfter` |
| `LedgerReplayCause` | Enum (new) | `Repair = 0` |
| `Holding` | Existing | No change. The row is written through `ReplaceTotals`, as the projection does today |
| `HoldingWalk`, `HoldingCheck`, `AverageCost` | Existing | No change |

```text
plan of one holding
  check           HoldingCheck.Compute(legs, projection)                         (R7)
  Fault           the walk has a fault: nothing                                  (R9)
  Unbalanced      the legs left out do not sum to 0: nothing                     (R10)
  Unchanged       no leg differs and the row agrees: nothing                     (R11)
  Rebuilt         one restatement per leg that differs: stored -> should carry   (R12)
                  after = (quantity of the legs, cost of the walk)
                  row after = after, or none at quantity 0

ledger replay of one holding, under the Account lock                             (R15)
  read legs and row;  plan;  on Rebuilt:
    each restated leg   Transaction.RestateReleasedCost
    the row             HoldingProjection
    the record          LedgerReplay with one LedgerReplayLeg per restated leg   (R20, R21)
```

Invariants:

- A plan never restates a fact leg, a leg of a reversed Transaction or a leg of a `Reversal`.
- The `CostAfter` of a restatement is `≤ 0` and differs from its `CostBefore`.
- For a `Rebuilt` plan, `After.Cost` equals `Before.Cost` plus the sum of `CostAfter − CostBefore` over the restatements, and equals the cost of the walk. `After.Quantity` equals `Before.Quantity`.
- A plan made again from the legs after its restatements is `Unchanged`, when the row was written too.
- A `LedgerReplay` has `RestatedLegs` equal to the number of its legs, `CostAfter ≥ 0`, and `CostAfter = 0` when `Quantity = 0`.
- A plan changes no input, and two plans of the same input are equal.

Domain events: none. A ledger replay has no side effect outside the ledger, and nothing subscribes to a change of cost.

[domain-model.md](../domain-model.md) §8.26, "Ledger replay", holds these types, and §8.6 names the second exception.

---

## 6. Database

Forward only. Do not add EF migrations.

### 6.1 Script `0064_ledger_replays.sql`

| Table | Change | Index / FK |
| --- | --- | --- |
| `LedgerReplays` | Add (columns below) | PK `Id`. UQ `PublicId`. UQ `(TenantId, Id)`. FK `(TenantId, AccountId)` → `Accounts (TenantId, Id)`, `(TenantId, InstrumentId)` → `Instruments (TenantId, Id)`, `RanByUserId` → `Users (Id)` (a SystemAdmin has no tenant, so no composite key), `CostCurrency` → `Currencies`, RESTRICT. Index `(TenantId, ReplayedAt DESC)`. Index `(AccountId, InstrumentId, ReplayedAt DESC)` |
| `LedgerReplayLegs` | Add (columns below) | PK `Id`. UQ `(LedgerReplayId, TransactionId)`. FK `(TenantId, LedgerReplayId)` → `LedgerReplays (TenantId, Id)`, `(TenantId, TransactionId)` → `Transactions (TenantId, Id)`, RESTRICT. Index `(TransactionId)` for the records of one leg (R24) |
| `TransactionSecurityLegs`, `Holdings`, `Transactions` | None | No column, constraint or index. A ledger replay updates `CostAmount` and the audit columns of a leg through EF |

`LedgerReplays`:

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | int identity | no | |
| PublicId | uniqueidentifier | no | |
| TenantId | int | no | Tenant query filter |
| AccountId | int | no | |
| InstrumentId | int | no | |
| Cause | int | no | `LedgerReplayCause`, CHECK 0–0. Script `0065` widens it to 0–2 ([backdated-entries](backdated-entries.md) §6.1) |
| RanByUserId | int | yes | The person. CHECK: not null when `Cause = 0`; from script `0065`, when `Cause` is 0 or 1 |
| CauseTransactionId | int | yes | Added by script `0065`: the entry or the Reversal that caused the record. FK `(TenantId, CauseTransactionId)` → `Transactions (TenantId, Id)`. CHECK: null when `Cause = 0`, not null when `Cause` is 1 or 2 |
| ReplayedAt | datetimeoffset | no | Platform time, read after the Account lock |
| Quantity | decimal(18,8) | no | The sum of the quantities of the legs. CHECK `≥ 0` |
| CostCurrency | char(3) | no | The Instrument's quote currency (holdings R10) |
| CostBefore | decimal(18,4) | no | The sum of the cost of the legs before. It may be below 0 (example 4) |
| CostAfter | decimal(18,4) | no | CHECK `≥ 0`; CHECK `Quantity > 0 OR CostAfter = 0` |
| ProjectionQuantityBefore | decimal(18,8) | yes | The `Holdings` row before. With `ProjectionCostBefore`: both set or both null (CHECK). Null when there was no row |
| ProjectionCostBefore | decimal(18,4) | yes | |
| RestatedLegs | int | no | CHECK `≥ 0` |
| Created, CreatedBy, LastModified, LastModifiedBy | audit | | |

No `RowVersion`: the row never changes. The row after is not stored: it is `Quantity` / `CostAfter`, or no row when `Quantity` is 0 (R12).

`LedgerReplayLegs`:

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | bigint identity | no | |
| TenantId | int | no | Tenant query filter |
| LedgerReplayId | int | no | |
| TransactionId | int | no | The Transaction of the restated leg. The Account and the Instrument are those of the `LedgerReplay` |
| CostBefore | decimal(18,4) | no | |
| CostAfter | decimal(18,4) | no | CHECK `≤ 0`; CHECK `CostBefore <> CostAfter` |

No audit columns, no `PublicId`, no `RowVersion`.

No back-fill: no leg was restated before this script. No row of either table is updated or deleted by the platform. No trigger is added to `TransactionSecurityLegs`: posting R10 and its two exceptions are held by the Domain (ADR 0022).

[database-design.md](../database-design.md) holds the two tables and the script.

---

Since [outside-date-booking](outside-date-booking.md) (accepted 2026-11-30, script `0068_flow_ledger_replays.sql`), `CK_LedgerReplays_RanBy` is `[Cause] <> 0 OR [RanByUserId] IS NOT NULL`: only a `Repair` must name a person.

## 7. Application use cases

New folder `src/Application/LedgerReplays`.

| Kind | Name | Change |
| --- | --- | --- |
| Service | `LedgerReplays` (new) | `ReplayHoldingAsync(tenant, account, instrument, cause, ranBy)`: R15, R16, R20–R22. It must be called inside a database transaction that holds the Account lock, and it does not commit. It names the Tenant in every query and does not depend on the tenant query filter, because a SystemAdmin has no Tenant. It answers the plan and, on `Rebuilt`, the record. LR3 and LR4 call it |
| Command | `RepairLedger` (new) | R1, R27–R33: finds the Tenant and, when given, the Account and the Instrument; reads the candidates with `LedgerChecks.CheckAsync`; per Account opens the database transaction, takes the Account lock and calls `LedgerReplays`; maps the result with `PublicId`s |
| Query | `GetLedgerReplays` (new) | R37 |
| Query | `GetLedgerReplayById` (new) | R38 |
| Service | `LedgerChecks` (existing) | No change. `RepairLedger` calls `CheckAsync` for the candidates |
| Static | `HoldingProjection` (existing) | No change. It writes the row after the restated legs are saved, inside the same database transaction; the row is then the sum of the legs, which is the walk (R14) |

Where each rule lives:

| Rule | Where |
| --- | --- |
| The outcome, the restatements, before and after (R7–R14) | `HoldingRebuild.Plan` |
| What may be restated on a Transaction (R3–R5) | `Transaction.RestateReleasedCost` |
| The shape of a record (R20, R21) | `LedgerReplay.Record` |
| Reading under the lock, the three writes together (R15, R16, R22) | `LedgerReplays` |
| The scope, the candidates, one database transaction per Account, the result (R27–R33) | `RepairLedger` |
| Access and the 404 cases (R1) | The endpoints and the three handlers |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| POST | `/ledger-replays` | `tenants.manage` | 200 result | 400 / 401 / 403 / 404 |
| GET | `/ledger-replays` | `ledger-replays.read` | 200 envelope | 400 / 401 / 403 / 404 |
| GET | `/ledger-replays/{id}` | `ledger-replays.read` | 200 item | 401 / 403 / 404 |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20, max 100.

### 8.1 Bodies

`POST /ledger-replays` for a Tenant that holds examples 1 to 4 of §1.1. The request repairs the whole Tenant:

```json
{ "tenantId": "<tenant publicId>", "accountId": null, "instrumentId": null }
```

```json
{
  "tenantId": "<tenant publicId>",
  "accountId": null,
  "instrumentId": null,
  "checked": 4,
  "unchanged": 0,
  "rebuilt": [
    {
      "id": "<ledger replay publicId>",
      "account": { "id": "<E1 publicId>", "name": "E1", "customerId": "<customer publicId>", "custodyMode": "External", "currency": "USD" },
      "instrument": { "id": "<AAA publicId>", "symbol": "AAA", "name": "Alpha Ltd", "quoteCurrency": "USD" },
      "quantity": 10,
      "costCurrency": "USD",
      "costBefore": 600.00,
      "costAfter": 100.00,
      "restatedLegs": 1
    },
    {
      "id": "<ledger replay publicId>",
      "account": { "id": "<E2 publicId>", "name": "E2", "customerId": "<customer publicId>", "custodyMode": "External", "currency": "USD" },
      "instrument": { "id": "<BBB publicId>", "symbol": "BBB", "name": "Bravo Inc", "quoteCurrency": "USD" },
      "quantity": 230,
      "costCurrency": "USD",
      "costBefore": 1581.25,
      "costAfter": 1495.00,
      "restatedLegs": 2
    },
    {
      "id": "<ledger replay publicId>",
      "account": { "id": "<E4 publicId>", "name": "E4", "customerId": "<customer publicId>", "custodyMode": "External", "currency": "USD" },
      "instrument": { "id": "<DDD publicId>", "symbol": "DDD", "name": "Delta Plc", "quoteCurrency": "USD" },
      "quantity": 0,
      "costCurrency": "USD",
      "costBefore": -450.00,
      "costAfter": 0,
      "restatedLegs": 1
    }
  ],
  "notRebuilt": [
    {
      "account": { "id": "<E3 publicId>", "name": "E3", "customerId": "<customer publicId>", "custodyMode": "External", "currency": "USD" },
      "instrument": { "id": "<CCC publicId>", "symbol": "CCC", "name": "Charlie Corp", "quoteCurrency": "USD" },
      "reason": "Fault",
      "fault": { "kind": "ReleaseFromNothing", "sequence": 1, "transactionId": "<C2 publicId>", "bookedAt": "2026-06-01T01:00:00Z" }
    }
  ]
}
```

The same request again:

```json
{
  "tenantId": "<tenant publicId>",
  "accountId": null,
  "instrumentId": null,
  "checked": 4,
  "unchanged": 3,
  "rebuilt": [],
  "notRebuilt": [
    {
      "account": { "id": "<E3 publicId>", "name": "E3", "customerId": "<customer publicId>", "custodyMode": "External", "currency": "USD" },
      "instrument": { "id": "<CCC publicId>", "symbol": "CCC", "name": "Charlie Corp", "quoteCurrency": "USD" },
      "reason": "Fault",
      "fault": { "kind": "ReleaseFromNothing", "sequence": 1, "transactionId": "<C2 publicId>", "bookedAt": "2026-06-01T01:00:00Z" }
    }
  ]
}
```

One Account, then one holding:

```json
{ "tenantId": "<tenant publicId>", "accountId": "<E2 publicId>", "instrumentId": null }
```

```json
{ "tenantId": "<tenant publicId>", "accountId": "<E2 publicId>", "instrumentId": "<BBB publicId>" }
```

`GET /ledger-replays/{id}`, the record of example 2:

```json
{
  "id": "<ledger replay publicId>",
  "tenantId": "<tenant publicId>",
  "account": { "id": "<E2 publicId>", "name": "E2", "customerId": "<customer publicId>", "custodyMode": "External", "currency": "USD" },
  "instrument": { "id": "<BBB publicId>", "symbol": "BBB", "name": "Bravo Inc", "quoteCurrency": "USD" },
  "cause": "Repair",
  "causeTransactionId": null,
  "replayedAt": "2026-11-30T02:10:00Z",
  "ranBy": { "id": "<user publicId>", "name": "Sam Admin" },
  "quantity": 230,
  "costCurrency": "USD",
  "costBefore": 1581.25,
  "costAfter": 1495.00,
  "projectionBefore": { "quantity": 230, "cost": 1581.25 },
  "restatedLegs": 2,
  "legs": [
    { "transactionId": "<B2 publicId>", "bookedAt": "2026-03-10T01:00:00Z", "type": "Sell", "quantity": -40, "costBefore": -400.00, "costAfter": -520.00 },
    { "transactionId": "<B7 publicId>", "bookedAt": "2026-03-27T01:00:00Z", "type": "Sell", "quantity": -90, "costBefore": -618.75, "costAfter": -585.00 }
  ]
}
```

A list item is the same without `legs`. `account` and `instrument` are the objects of ledger-check §8.1. `quantity` figures have up to 8 decimal places and `cost` figures up to 4. Every cost is in the Instrument's quote currency (holdings R10).

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`, no problem `code`).

| Case | Response |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| An Adviser or a Customer; a TenantAdmin on the POST; a TenantAdmin of a disabled Tenant | 403 |
| An unknown `tenantId`; an `accountId` or an `instrumentId` that is missing or does not belong to that Tenant; a record `{id}` that is missing, or for a TenantAdmin of another Tenant | 404 |
| `tenantId` missing or not a GUID, on the POST and on a SystemAdmin's list | 400 `errors.TenantId` |
| `tenantId` on a TenantAdmin's list | 400 `errors.TenantId` |
| `accountId` or `instrumentId` not a GUID | 400 `errors.AccountId` / `errors.InstrumentId` |
| `instrumentId` without `accountId` on the POST | 400 `errors.AccountId` |

A holding with a fault and an unbalanced holding are not errors: the answer is 200 and the holding is in `notRebuilt`.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

None in this slice. A SystemAdmin calls the routes from Scalar. No Customer Portal page shows a ledger replay. A TenantAdmin reads the records of the firm through the Adviser Portal BFF ([tenant-admin-ledger-reads](tenant-admin-ledger-reads.md)); the pages are [adviser-portal-ledger-check](../adviser-portal/adviser-portal-ledger-check.md) (accepted 2026-11-30). A Transaction page of a portal shows the cost of a restated leg as it is now, with no mark (§11, point 12).

The Back Office pages of a repair and of the records, the Repair action on `/tenants/{id}/ledger-check`, `/tenants/{id}/ledger-replays` and `/ledger-replays/{id}`, are page contract work, not part of this slice. They are [back-office-ledger](../backoffice/back-office-ledger.md) (accepted 2026-11-30).

### 9.1 Seeds and hosting

No change to `TestSeed`, the demo seed, AppHost or the VPS. No repair runs at start-up. The functional tests write their own Transactions.

---

## 10. Tests

The tests are the executable form of the rules: Domain.UnitTests `Ledger/HoldingRebuildTests` (with examples 4 and 5 in `LedgerExamples`), `Entities/TransactionRestateTests` and `Entities/LedgerReplayTests`; Application.FunctionalTests `LedgerReplays/` (`RepairLedgerTests`, `GetLedgerReplaysTests`, `LedgerReplayAccessTests`, helpers in `LedgerReplayHttp`); Infrastructure.IntegrationTests `AppliedSchema/LedgerReplaysSchemaTests`, with the four tenant composite keys in `TenantCompositeKeysSchemaTests`. The table below is what they assert.

| Project | Assert |
| --- | --- |
| Domain.UnitTests (`Ledger/HoldingRebuildTests`) | Example 1: `Rebuilt`, one restatement (S3, −1,500 to −2,000), before 10 / 600, after 10 / 100. Example 2: two restatements, before 230 / 1,581.25, after 230 / 1,495. Example 3: `Fault` with the fault, no restatement, `After` `null`. Example 4: `Rebuilt` with before 0 / −450, after 0 / 0 and no row before or after. Example 5: one restatement to −702.8571, after 330 / 2,577.1429. A fact leg, a reversed Transaction and a `Reversal` are never restated. `Unchanged` for a holding written in order. The row alone: `Rebuilt` with no restatement. `Unbalanced` when the legs left out do not sum to 0 in cost, and in quantity; `Fault` wins over `Unbalanced`. A fault with a row that does not agree is `Fault`. The plan made again from the legs after its restatements is `Unchanged`. `After.Cost` equals `Before.Cost` plus the changes |
| Domain.UnitTests (`Entities/TransactionRestateTests`) | `RestateReleasedCost` sets the cost of the leg of a `Sell` and of a `StockOut` and nothing else. It refuses a `Buy`, a `StockIn`, a `Split`, an `Adjustment` and a `Reversal`; a reversed `Sell`; a holding the Transaction has no leg on; a cost above 0; a cost with 5 decimal places; the stored cost |
| Domain.UnitTests (`Entities/LedgerReplayTests`) | `Record` builds the record of example 2 from its plan: the figures, the two legs, `RestatedLegs` 2. It refuses a plan that is not `Rebuilt`. The row alone gives a record with no leg |
| Application.FunctionalTests (`LedgerReplays/RepairLedgerTests`) | Example 2 through the API on an External account: the result of §8.1; B2 and B7 store −520 and −585; every other leg, a reversed pair included, is as before; the `Holdings` row reads 230 / 1,495; the ledger check then answers `agrees` `true`. Example 1 with its `Reversal` inserted directly by the test, as a row from before the reversal guard. Example 3: `notRebuilt` with the fault; no leg, row or record changes. Example 4: no row before or after, and the `StockIn` that was refused is then accepted and reads 10 / 100. Example 5: a backdated `Buy` after the repair, a second repair, and two leg rows for B7 that form a chain. The same request again: `unchanged`, no record, and the `LastModified` of the legs as after the first. Scope: `accountId` alone repairs that Account and no other; both ids repair one holding; a scope with no leg answers `checked` 0. A fault and a holding that differs on one Account: one is rebuilt, the other reported. The row alone, set wrong directly by the test: rebuilt with no restated leg. `Unbalanced`, with a `Reversal` leg changed directly by the test. A Closed Account, a Custodial holding made to differ directly by the test, and a disabled Tenant are rebuilt. Nothing else changes: the Transaction count, every cash leg, every quantity, the `rowVersion` of each Transaction header, the outbox. The tax year read of the Customer answers the same before and after |
| Application.FunctionalTests (`LedgerReplays/GetLedgerReplaysTests`) | The item of §8.1 with its legs in the order of the walk; the list newest first; the filters `accountId` and `instrumentId`, each alone and together; paging; `ranBy` is the caller; `projectionBefore` `null` for example 4 |
| Application.FunctionalTests (`LedgerReplays/LedgerReplayAccessTests`) | For the three routes: no Bearer → 401 not 302; a TenantAdmin, an Adviser and a Customer → 403. On the POST and the list: `tenantId` missing or not a GUID → 400 `errors.TenantId`; an unknown Tenant → 404. `accountId` or `instrumentId` not a GUID → 400 at its field; `instrumentId` without `accountId` on the POST → 400 `errors.AccountId`. A missing record id → 404. Two-tenant fixture: a repair of one Tenant changes no leg, row or record of the other; with the `tenantId` of one Tenant, the other Tenant's `accountId` and `instrumentId` → 404 on the POST and on the list; the list of one Tenant shows no record of the other; a record is read by its id with its own `tenantId` |
| Infrastructure.IntegrationTests (`AppliedSchema/LedgerReplaysSchemaTests`) | Script `0064` applies and runs again with no change. The CHECKs of both tables: the cause range, a person with cause `Repair`, `CostAfter ≥ 0`, no cost after at quantity 0, the two projection columns together, `CostAfter ≤ 0` and a changed cost on a leg row. The unique keys. The tenant composite keys: a record with an Account of another Tenant, and a leg row with a Transaction of another Tenant, are refused. A `LedgerReplay` with its legs round-trips through EF |

The partition of this slice is `LedgerReplays` on Application.FunctionalTests and Infrastructure.IntegrationTests. It touches `Transaction`, so the partitions `Transactions` and `LedgerChecks` run too.

---

## 11. Locked in this spec

New ADR: [adr/0022-derived-cost-restated-in-place.md](../adr/0022-derived-cost-restated-in-place.md), accepted with this spec (2026-11-29). It amends ADR 0011 decision 3.

| Item | Lock |
| --- | --- |
| Restated | The cost of a releasing leg that the walk does not leave out, and the `Holdings` row. Nothing else |
| New cost | The cost the holding walk says the leg should carry; `AverageCost.Release`, 4 decimal places |
| Outcomes | `Fault`, `Unbalanced`, `Unchanged`, `Rebuilt`, tested in that order. Only `Rebuilt` writes |
| Write | One holding; under the Account lock; the legs, the row and the record in one database transaction; both custody modes; no status checked |
| Record | `LedgerReplays`: one row per ledger replay with its cause, the person, the cost before and after and the row before. `LedgerReplayLegs`: one row per restated leg with the cost before and after. Never changed |
| Ledger repair | `POST /ledger-replays` (`tenants.manage`) with `tenantId` in the body; a Tenant, an Account or one holding; candidates from the ledger check; one database transaction per Account; 200 with the result; a repeat changes nothing |
| Reads | `GET /ledger-replays?tenantId=` and `GET /ledger-replays/{id}` (`ledger-replays.read`, a SystemAdmin and a TenantAdmin of the Tenant, since [tenant-admin-ledger-reads](tenant-admin-ledger-reads.md); a TenantAdmin sends no `tenantId`) |
| Script | `0064_ledger_replays.sql`; no change to `TransactionSecurityLegs`, `Holdings` or `Transactions` |
| Transactions posted, permissions, problem codes, events, ports, jobs, settings | None |

### Points confirmed

Confirmed on 2026-11-29. Point 2 was changed in discussion; every other one is as recommended. Each point states the choice, written into the rules above, and the alternative that was not taken.

1. **The trigger is a route for a SystemAdmin, with `tenants.manage`** (R1, R27). This answers the open point of roadmap LR2. Recommended: the new cost comes from a Domain function (roadmap W4), and a schema script is SQL, so a script would need a second copy of the walk. The ledger check, which shows what a repair will do, is read by the same person. No permission is added. Alternatives: a schema script, run once; or a TenantAdmin too, with new permissions `ledger-replays.read` and `ledger-replays.run`, as ledger-check point 1 looked ahead to.
2. **The resource is the record, at the top level** (R1, R27, R37, R38). Decided in discussion: `/ledger-replays`, with the Tenant in the body of the POST and in the query of the list, the shape of `/valuation-runs`. A repair can cover one Account or one holding, and a path under the Tenant would name only the widest of the three scopes; in the body the three stand side by side. The POST answers 200 with a result, because a request makes no record, one or many. The ledger check stays at `/tenants/{tenantId}/ledger-check`: it is a read of one Tenant, and it has landed. Not taken: `/tenants/{tenantId}/ledger-replays`, which was the first recommendation; one path per scope, under `/tenants/{tenantId}` and under `/accounts/{id}`; `/ledger-replays/tenant/{id}` and `/ledger-replays/account/{id}`, a path shape no other route has; `POST /tenants/{tenantId}/ledger-check/repair`, an action on the check.
3. **The scope is a Tenant, an Account or one holding** (R27). The roadmap names one holding or a Tenant. Recommended: an Account too. The ledger check already narrows by `accountId`, and one Account is the natural first repair before a whole Tenant. Alternative: the two scopes of the roadmap only.
4. **No stored run for a repair request** (R25, R33). Recommended: what a request changed is in the records, and what it could not change is in its answer and in the ledger check at any time. A request that changes nothing leaves no trace. Alternative: a `LedgerRepairs` row per request with its scope and counts, and 201 `{ id }`, as a valuation run has.
5. **The repair runs inside the request, with one database transaction per Account** (R29, R30, R32). Recommended: the candidates are few, a repair is rare, and a partial repair is consistent and can be repeated. Alternatives: a `worker` job with a stored run; or one database transaction for the whole request, which holds the lock of every Account until the last one is done.
6. **Candidates come from the ledger check; the decision is made under the lock** (R16, R28). Recommended: only Accounts with something to repair are locked, and a write between the read and the lock cannot lead to a wrong figure. Alternative: lock and read every Account of the scope.
7. **Both custody modes** (R17). Roadmap Q12 says one function for both, and that a Custodial account restates only after LR4. Recommended: a Custodial holding that the check lists today is rebuilt like any other. ledger-check names two ways one can come to differ, and leaving it listed for ever helps nobody. No stored result of a Custodial account holds a cost (R19). Alternative: External accounts only; a Custodial candidate is reported.
8. **No status is checked** (R18). Recommended: a ledger replay is not a write of a Customer's business. A holding on a Closed Account can still carry a wrong cost in its legs, and a later read of realised gains would use it. Alternative: Open Accounts only.
9. **The row alone is corrected** (R13). Recommended: target 1 of the roadmap is that the row always equals the walk, and the repair writes the row anyway. Alternative: a row that disagrees with legs that are right is left to the ledger check, as a defect to investigate first.
10. **A fourth outcome, `Unbalanced`** (R10). The roadmap names the fault only. Recommended: the function must say what it does with any input, and writing a row that the walk does not support would break R14. Alternative: restate the releasing legs anyway and write the row as the sum of the legs.
11. **A fault is not touched at all** (R9). Recommended by roadmap LR2. Also the row of such a holding is left alone, so that "not rebuilt" has one meaning. Alternative: write the row from the legs when it disagrees.
12. **The mark on a restated leg is its audit columns; the Transaction item does not change** (R6, §9). Recommended: one caller repairs and reads the records today. When roadmap LR3 makes a restatement the result of an Adviser's own entry, that spec decides what the Transaction item and the portals show; the roadmap already lists it as open there. Alternative: a `costRestated` flag on the security part of the Transaction item now, and the records readable by a TenantAdmin.
13. **The record holds the cost before and after, not the steps of the walk** (R20, R21). Recommended by roadmap Q4. The steps can be worked out again from the legs, and the ledger check shows them before a repair. Alternative: one row per step, so that a record explains itself without the legs.
14. **`Cause` is stored now with one value; the Transaction that causes a replay comes with LR3 and LR4** (R26). Recommended: roadmap Q4 asks for the cause, and a CHECK is widened by a later script as `CK_Transactions_Type` was. A column for a Transaction that no row can fill yet would be empty. Alternative: add `CauseTransactionId` now.
15. **No domain event** (§5). Recommended: nothing subscribes to a change of cost, and the record is the trace. Alternative: `HoldingCostRestated` through the outbox, for a later notice.
16. **A reader that kept an old figure is not corrected** (R19). This answers the open point of roadmap LR2, as W8 says. Recommended: a stored report file is what was reported on its day. No stored valuation, accrual or entitlement holds a cost. Alternative: mark the report executions generated before a ledger replay of a holding they show.

### Found while writing

- **Nothing in the database forbids an update of a leg.** No trigger and no constraint holds posting R10; the Domain does, by having no member that changes a posted leg. This slice adds one such member, and R4 keeps it the only one.
- **No tax figure reads a releasing leg.** `TaxLedger` takes the cost of a leg only for `OpeningHoldings`, `StockIn` and `Adjustment`. The tax cost in NZD is its own walk. So a restatement changes no tax year read and no FIF report.
- **The Transaction reads show the leg cost.** `GET /transactions` and `GET /transactions/{id}` return `cost` on the security part. After a ledger replay a `Sell` shows a new figure there, with no mark (point 12).
- **`LastModified` is not empty on a leg that was never restated.** posting §6 says the `LastModified` columns of a posted row stay null. The audit interceptor fills them on insert too, with the same instant as `Created`. So the mark of R6 is a `LastModified` later than `Created`, not a `LastModified` that is set. The disagreement between posting §6 and the code is reported here and not changed by this spec.
- **A stored Adviser Balances report prints the `Holdings` cost.** An execution generated before a repair keeps its file, and a new one shows the new cost (R19).
- **A fault has no repair here.** On an External account a person can reverse the entry that breaks the walk, when it is still the latest security activity, and enter it again. Otherwise the holding stays listed until LR3 and LR4. Since [reverse-in-any-order](reverse-in-any-order.md) (accepted 2026-11-29) that entry can be reversed in any position, when no other fault is left.
- **The request reads the legs of the scope, then the legs of each candidate again.** That is fine for a repair. LR3 and LR4 call `ReplayHoldingAsync` for one holding inside a write and read its legs once.
- **A large first repair runs in one request.** A Tenant with many damaged Accounts takes one database transaction per Account. `accountId` narrows it, and a request that times out can be sent again (R30).
- **A `Split` before which an entry is dated is still walked as its stored change** (ledger-check, "Found while writing"). A ledger replay stores what the walk gives. LR3 has to say what such an entry means.
- **The cost of a sale is now a figure that can change.** Realised gain as "proceeds less the released cost of the leg" (roadmap §6) reads the new figure after a ledger replay. Nothing stores a gain today.

Still open, not this slice:

- The check of a backdated entry, a ledger replay inside a create and inside a hand reverse on an External account, the Transaction that causes it on the record, and what the Transaction item and the Adviser Portal show for a restated leg: [backdated-entries](backdated-entries.md) (accepted 2026-11-29)
- Reverse in any order: [reverse-in-any-order](reverse-in-any-order.md) (accepted 2026-11-29)
- A stored run and a job, if a repair stays in use after LR4. The TenantAdmin reader is [tenant-admin-ledger-reads](tenant-admin-ledger-reads.md) (accepted 2026-11-30); a repair by a TenantAdmin is still open there. The Back Office pages: [back-office-ledger](../backoffice/back-office-ledger.md) (accepted 2026-11-30)
- Cost on a past day: [cost-on-a-past-day](cost-on-a-past-day.md) (LR5, accepted 2026-11-30). Period close, which would bound how far back a restatement reaches: LR6. Accepted as [period-close](period-close.md) (2026-11-30): a closed leg is restated only when it already differed (its R26)

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-11-29).

| Doc | Change |
| --- | --- |
| [adr/0022](../adr/0022-derived-cost-restated-in-place.md), [adr/0011](../adr/0011-ledger-cash-holdings-reversal.md), [adr/README.md](../adr/README.md) | 0022 becomes `accepted`. 0011 gets a dated amendment of decision 3: the cost of a releasing leg is a second exception. The index row |
| [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) | §5 LR2: the spec line. §7: Q3, Q4 and Q12 are written as rules here. §2: "Posted rows" and "Holdings damaged before the reversal guard". §8 row 2: accepted. §9: the docs this spec changed |
| [posting.md](posting.md) | R10: the second exception, with ADR 0022. §6: a restated security leg gets a new `LastModified` and `RowVersion`. History row |
| [holdings.md](holdings.md) | R14: a ledger replay writes the row, and after it the row equals the walk. R15: "posted rows are not updated", except the cost of a releasing leg. History row |
| [buy-sell.md](buy-sell.md) | R15: the released cost on a leg is derived and may be restated by a ledger replay. R16: the same exception. History row |
| [ledger-check.md](ledger-check.md) | R23 and Summary: a listed holding is repaired by a ledger repair. §11 "Still open": the write is this spec |
| [fixes/ledger-write-guards.md](../fixes/ledger-write-guards.md) | Decision 8: a holding with a wrong cost is repaired by a ledger repair. Out of scope: the two repair lines are closed |
| [api-design.md](../api-design.md) | §6: a catalog row for `/ledger-replays`. §7: a new section for the three routes. Change log |
| [domain-model.md](../domain-model.md) | A new section "Ledger replay" with the types and invariants of §5. §8.6: the second exception in the invariants, and `RestateReleasedCost`. Change log |
| [database-design.md](../database-design.md) | A new section with the two tables. §9: script `0064`. §11.4: a leg's cost may be updated by a ledger replay. Change log |
| [architecture.md](../architecture.md) | §9: the Application service `LedgerReplays`. No port, job or queue |
| [glossary.md](../glossary.md) | Restatement and Ledger repair become accepted. "Ledger replay": the write is built as a repair. "Reversal": economic legs are never updated, except the cost of a releasing leg |
| [features/README.md](README.md), [future-plans.md](../future-plans.md) §9, [README.md](../README.md) | Status: LR2 accepted |

---

## 13. Suggested commits

Removed when the slice landed (2026-11-29). The commits are in git. The Domain steps (2 to 4) came before the script (1), so that the EF round trip of the script could build a record from a plan.

---

## 14. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/ledger-replay.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-11-30 | [tenant-admin-ledger-reads.md](tenant-admin-ledger-reads.md) | R1, R37, R38, story 7, §2 Out, §8, §8.2, §9, "Locked" and "Still open": the two reads take `ledger-replays.read`, and a TenantAdmin reads the records of the caller's own Tenant with no `tenantId`. The POST keeps `tenants.manage` |
| 2026-12-25 | [managed-funds.md](managed-funds.md) | R27: a fund account is in the scope of a ledger replay and a ledger repair; the `account` object names the managed fund. Accepted and landed |
| 2026-12-27 | [fund-pricing-errors.md](fund-pricing-errors.md) | R19: a note, a replay changes no unit price. No rule changed. Accepted, landed 2026-12-27 |
