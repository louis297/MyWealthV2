---
title: Holding walk and ledger check
status: accepted
language: en
owner: ""
created: 2026-11-29
last_updated: 2026-12-26
related:
  - ../roadmaps/ledger-replay-roadmap.md
  - ../future-plans.md
  - ../fixes/ledger-write-guards.md
  - posting.md
  - holdings.md
  - buy-sell.md
  - split.md
  - leg-accounts.md
  - adjustments.md
  - custody-modes.md
  - transaction-source.md
  - in-kind-transfers.md
  - corporate-actions.md
  - dividends.md
  - bank-returns.md
  - bank-reconciliation.md
  - account-valuation.md
  - tax-year-events.md
  - tax-cost-threshold.md
  - tenants.md
  - ../domain-model.md
  - ../api-design.md
  - ../architecture.md
  - ../glossary.md
  - period-close.md
  - outside-date-booking.md
  - tenant-admin-ledger-reads.md
  - managed-funds.md
  - fund-units.md
---

# Holding walk and ledger check

Step 1 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §8. It covers roadmap item **LR1** and writes the decisions **Q1** (the order of the walk), **Q2** (a reversed pair is left out), **Q12** (one function for both custody modes) and **Q13** (a spec of its own) as rules. It also answers the three points LR1 left open: one shared release function, who may call the read, and whether a Custodial account can show a difference.

The cost of a holding is path-dependent. The cost that a `Sell` or a `StockOut` releases was worked out from the `Holdings` row at the moment the Transaction was written, so it follows the order of writing. On an External account the caller sets `bookedAt`, and an entry can be dated before activity that is already posted. The order of the dates and the order of writing are then two orders, and they give two costs for the same legs (roadmap §2).

This slice works the cost out again in the order of the dates, and writes nothing. Two Domain functions walk the ledger: the **holding walk** over the security legs of one holding, and the **cash walk** over the cash of one Account. On top of them the **ledger check** is a read for one Tenant. It lists every holding whose stored cost differs from the walk, and every Account whose cash was below 0 at a step. It shows how many holdings disagree today and why, before roadmap LR2 restates anything.

New: route `GET /tenants/{tenantId}/ledger-check`; Domain types `AverageCost`, `HoldingWalk`, `CashWalk` and `HoldingCheck` with their values and enums; Application service `LedgerChecks` and query `GetLedgerCheck`. `Transaction` and `TaxCostLedger` call `AverageCost.Release` in place of their own copies of the formula; neither changes what it computes. No script, table, permission, problem code, domain event, `TransactionType`, port, job or setting. No write: no posted leg and no `Holdings` row changes. No portal page and no simulator change.

**Status is `accepted` (2026-11-29).** The thirteen points of §11 were confirmed on 2026-11-29, every one as recommended, and are written into the rules. The changes to the docs listed in §12 were made when it was accepted. It is a build contract. Landed 2026-11-29.

Notes from landing:

- §5: the fault and its step are `HoldingWalkFault(Kind, Sequence, Leg)`; `HoldingWalkResult.DifferingLegs` counts the legs that differ. `HoldingWalk.IsReleasing` (R6), `HoldingWalk.IsLeftOut` (R5) and `HoldingWalk.CostDecimalPlaces = 4` (R9) are public. `HoldingFigure(Quantity, Cost)` is the value of `legs` and of `projection` (R18).
- R14: the input of `CashWalk.Walk` is one `CashWalkLeg` per cash leg; the walk sums the legs of one Transaction itself. `LedgerChecks` already sums them per Transaction and Account in its query. A `CashStep` carries its `Sequence` too.
- §7: `ILedgerChecks.CheckAsync(tenantId, accountId)` takes internal ids and answers `LedgerCheckRead`: the platform time and every holding and Account it walked. `GetLedgerCheck` keeps what does not agree, reads the names and `PublicId`s of those only, and orders them. It is registered beside `CustomerTaxLedger`.
- R27: "its id" is the internal id of the Account and of the Instrument; names and symbols compare ordinally.
- R24: the 400 message is `accountId must be a GUID.`
- §10: the `Reversal` of example 1 is written by `LedgerCheckHttp.InsertReversalBeforeTheGuardAsync`, which calls `Transaction.Reverse` without the guard's fact and sets the `Holdings` row to the sum of the legs. The `Reversal` of B5 in example 2 goes through the API and is then moved to 30 March in the database, as tax-year-events' worked example moves its own.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| The cost a `Sell` or a `StockOut` releases | Stored on its security leg, from the `Holdings` row at the moment of writing | Unchanged. The holding walk says what the leg would carry in the order of the dates |
| A holding whose cost follows the order of writing | Not visible | Listed by the ledger check, with every step of its walk |
| A holding damaged by a reverse before the reversal guard | Left as it is, and not listed anywhere (ledger-write-guards Decision 8) | Listed. Still left as it is by the check; a ledger repair repairs it ([ledger-replay](ledger-replay.md), accepted 2026-11-29) |
| A `StockOut` dated before the `StockIn` that funds it | Accepted, and not visible | Still accepted. The holding is listed with a fault. Refused by hand on an External account since [backdated-entries](backdated-entries.md) (accepted 2026-11-29) |
| Cash below 0 on a past day | Shown by a valuation of that day, one Account and one day at a time (account-valuation R8) | Every such Account of the Tenant is listed, with the first step below 0 |
| The average-cost release formula | Two copies: `Transaction.ReleaseCost` and `TaxCostLedger.Released` | One function, `AverageCost.Release`, called by posting, the walk and the tax cost |

The rule that distinguishes this slice: it reads and reports, and changes nothing. A fact stays a fact: the quantity of every leg, and the cost of a leg that adds cost. Only the cost of a leg that releases cost is worked out again, and the result is shown beside the stored figure, not written over it.

### 1.1 Worked examples

Roadmap W10 asks for worked examples before the spec. The figures are made up; the tests use them as written. All times are UTC. Every Account is in USD and every Instrument is quoted in USD, with no fee, so that no rate or fee is part of an example. Cost has 4 decimal places; trailing zeros are left off.

**Example 1: a holding damaged before the reversal guard.** The case of [ledger-write-guards](../fixes/ledger-write-guards.md) Problem 1, on the External account E1 with `AAA`. The reverse of S1 was accepted before 2026-11-16; today it is refused.

| # | `bookedAt` | Transaction | Leg quantity | Leg cost, as stored | `Holdings` after |
| --- | --- | --- | --- | --- | --- |
| S1 | 2 Feb 2026 | `StockIn` 100, cost 1,000 | +100 | +1,000 | 100 / 1,000 |
| S2 | 3 Feb | `StockIn` 100, cost 2,000 | +100 | +2,000 | 200 / 3,000 |
| S3 | 4 Feb | `StockOut` 100 | −100 | −1,500 | 100 / 1,500 |
| S4 | 5 Feb | `Reversal` of S1 | −100 | −1,000 | no row; the legs sum to 0 / 500 |
| S5 | 6 Feb | `StockIn` 10, cost 100 | +10 | +100 | 10 / 600 |

The holding walk leaves S1 and S4 out (R5):

| Step | Leg | Quantity after | Cost after | The leg should carry | Stored |
| --- | --- | --- | --- | --- | --- |
| 1 | S2 | 100 | 2,000 | +2,000 | +2,000 |
| 2 | S3, releases 100 of 100 | 0 | 0 | **−2,000** | −1,500 |
| 3 | S5 | 10 | 100 | +100 | +100 |

The walk ends at 10 / 100. The legs sum to 10 / 600, and so does the `Holdings` row. The check lists the holding as `CostDiffers`: one leg differs, and the stored cost is 500 too high.

**Example 2: an entry dated before a sale.** The External account E2 with `BBB`. The rows are in the order of writing. B3 was entered after B2 and dated before it. B5 was entered by mistake and reversed. B6 and B7 were entered on 30 March; a Reversal is booked at the server's time.

| # | `bookedAt` | Transaction | Leg quantity | Leg cost, as stored | `Holdings` after |
| --- | --- | --- | --- | --- | --- |
| B1 | 2 Mar 2026 | `Buy` 100 at 10.00 | +100 | +1,000 | 100 / 1,000 |
| B2 | 10 Mar | `Sell` 40 | −40 | −400 | 60 / 600 |
| B3 | **5 Mar** | `Buy` 100 at 16.00 | +100 | +1,600 | 160 / 2,200 |
| B4 | 20 Mar | `Split` to 320 | +160 | 0 | 320 / 2,200 |
| B5 | 24 Mar | `StockIn` 30, cost 300 | +30 | +300 | 350 / 2,500 |
| B6 | 30 Mar | `Reversal` of B5 | −30 | −300 | 320 / 2,200 |
| B7 | 27 Mar | `Sell` 90 | −90 | −618.75 | 230 / 1,581.25 |

The holding walk, in the order of R4, with B5 and B6 left out:

| Step | Leg | Quantity after | Cost after | The leg should carry | Stored |
| --- | --- | --- | --- | --- | --- |
| 1 | B1 | 100 | 1,000 | +1,000 | +1,000 |
| 2 | B3 | 200 | 2,600 | +1,600 | +1,600 |
| 3 | B2, releases 40 of 200: 2,600 × 40 ÷ 200 | 160 | 2,080 | **−520** | −400 |
| 4 | B4 | 320 | 2,080 | 0 | 0 |
| 5 | B7, releases 90 of 320: 2,080 × 90 ÷ 320 | 230 | 1,495 | **−585** | −618.75 |

The walk ends at 230 / 1,495. The legs sum to 230 / 1,581.25. The check lists the holding as `CostDiffers`: two legs differ, and the stored cost is 86.25 too high.

**Example 3: a `StockOut` dated before its `StockIn`, and cash spent before it arrived.** The External account E3 with `CCC`. Each second row was entered after the first and dated before it. Both are accepted today (ledger-write-guards, Out of scope).

| # | `bookedAt` | Transaction | Leg | `Holdings` or cash after |
| --- | --- | --- | --- | --- |
| C1 | 10 Jun 2026 | `StockIn` 50, cost 500 | +50 / +500 | 50 / 500 |
| C2 | **1 Jun** | `StockOut` 20 | −20 / −200 | 30 / 300 |
| K1 | 10 Jun | `TransferIn` 1,000.00 | +1,000.00 | cash 1,000.00 |
| K2 | **1 Jun** | `TransferOut` 400.00 | −400.00 | cash 600.00 |

The holding walk meets C2 first: a release with nothing held. That is the fault `ReleaseFromNothing` (R11). The quantity runs −20, then 30; no cost is worked out. The check lists the holding as `Fault`.

The cash walk meets K2 first: the balance is −400.00 after it, then 600.00 after K1. The check lists the Account with K2 as its first step below 0.

What the examples show:

- **The order of the dates.** In example 2 the sale of 10 March released 10.00 a share, as if the purchase of 5 March did not exist. By the dates it releases 13.00 a share (R4, R9).
- **A fact is not worked out again.** The `Split` leg of B4 keeps its +160, and every `Buy` and `StockIn` keeps its cost (R6, R8).
- **A reversed pair is left out, and the sums still hold.** The legs of a pair are exact opposites, so the quantity of the walk equals the sum of every leg (R5).
- **The `Holdings` row can look right.** In example 1 there was no row after S4, and 500 of cost stayed in the legs. It came back with the next `StockIn`. So the check reads the legs, not only the row (R17, R18).
- **A fault is not a difference.** In example 3 there is no cost to compare. LR2 will not rebuild such a holding (roadmap LR2).

---

## 2. Scope

**In**

- Domain: `AverageCost.Release`; `HoldingWalk.Walk` with `HoldingLeg`, `HoldingWalkStep`, `HoldingWalkResult` and `HoldingWalkFaultKind`; `CashWalk.Walk` with `CashStep` and `CashWalkResult`; `HoldingCheck.Compute` with `HoldingCheckStatus`. `Transaction` and `TaxCostLedger` call `AverageCost.Release`
- Application: service `LedgerChecks`, query `GetLedgerCheck`
- HTTP: `GET /tenants/{tenantId}/ledger-check`
- Tests listed in §10

**Out**

- Any write. Restating the cost of a leg or of a `Holdings` row, a record of a restatement, a rebuild trigger and the ADR on derived cost: roadmap LR2
- A check when a Transaction is written. A backdated entry is still accepted without a check against the position on its date: LR3
- The reversal order rule. This slice left it as it was; it went with [reverse-in-any-order](reverse-in-any-order.md) (accepted 2026-11-29)
- Cost on a past day, and a walk cut at a day (roadmap Q8): `HoldingWalk.WalkAt` of [cost-on-a-past-day](cost-on-a-past-day.md) (LR5, accepted 2026-11-30)
- Period close: [period-close](period-close.md) (LR6, accepted 2026-11-30)
- A stored result: no run, no job, no mark on a holding or an Account, no history of earlier checks
- The tax cost in NZD. It is its own walk per Customer ([tax-cost-threshold.md](tax-cost-threshold.md)); only the release formula is shared
- Reserved cash and reserved quantity, unsettled cash and unsettled quantity. They are figures of now and belong to no step of a walk
- Tax lots, first in first out, and any cost rule other than the average (roadmap §6)
- A check across Accounts. A walk never leaves its Account (R3)
- Any portal or Back Office page
- An index for the read (§6)

---

## 3. Stories

1. As a SystemAdmin I read, for one Tenant, which holdings carry a cost that differs from the cost worked out in the order of the dates, and by how much.
2. As a SystemAdmin I see which holdings and which Accounts have a history that cannot be walked, and the Transaction where it breaks.
3. As a developer I work a holding out by hand on a worksheet from its legs and get the figures of every step the read returns.
4. As roadmap item LR2 I get, for each leg that releases cost, the cost it should carry, from a function that was accepted before any posted leg is changed.
5. As roadmap items LR3 and LR4 I get the quantity and the cash balance after every step, to check a write against.
6. As a TenantAdmin I read the check of my own Tenant, and get 404 for any other ([tenant-admin-ledger-reads](tenant-admin-ledger-reads.md)). As an Adviser or a Customer I cannot call the read (403). The check of one Tenant never shows a holding or an Account of another.

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Access.** `GET /tenants/{tenantId}/ledger-check` takes `ledger-check.read`, which a SystemAdmin and a TenantAdmin hold ([tenant-admin-ledger-reads](tenant-admin-ledger-reads.md) R1). Missing / dead Bearer → 401, never 302. An Adviser or a Customer → 403. `{tenantId}` is the Tenant `PublicId`; a missing Tenant → 404. A SystemAdmin reads any Tenant, and a disabled Tenant is read like any other. A TenantAdmin reads the caller's own Tenant only: any other id → 404 (tenant-admin-ledger-reads R6); a TenantAdmin of a disabled Tenant → 403. |
| R2 | **A read only.** It writes nothing, takes no lock, raises no domain event and takes no `Idempotency-Key`. No posted leg, no `Holdings` row and no Account is changed or marked. posting R10 and holdings R14 hold as they are. |

### 4.2 The holding walk

| ID | Rule |
| --- | --- |
| R3 | **One holding (roadmap W3).** A holding walk covers the security legs of one `(Account, Instrument)`, the key of the `Holdings` projection (leg-accounts R15). It never reads a leg of another Account. A `StockIn`, an in-kind transfer in and a migration batch bring their cost as a fact, so no cost flows from one Account into another. |
| R4 | **Order (roadmap Q1, W1).** The legs are walked by the `bookedAt` of their Transaction, then by the internal `Transactions.Id`, which rises in the order of writing. This is the ordering key of tax-year-events R8. A Transaction has at most one security leg on a holding (holdings §6), so a step of the walk is one leg. The function sorts its input itself. |
| R5 | **A reversed pair is left out (roadmap Q2).** A leg of a Transaction that has been reversed (`ReversedByTransactionId` is set), and a leg of a `Reversal`, are not walked, wherever the two fall. This is tax-year-events R7. The legs of a pair are exact opposites in quantity and in cost (buy-sell R16), so leaving both out changes neither sum over the legs. |
| R6 | **Fact legs and releasing legs (roadmap W2).** A **releasing leg** is the security leg of a `Sell` or a `StockOut`, whatever wrote it: a hand entry, a sell fill or an in-kind transfer out. Every other leg that is walked is a **fact leg**. The table below lists them by the type of the Transaction. |
| R7 | **The start.** Before the first leg the quantity is 0 and the cost is 0. |
| R8 | **A fact leg** changes the quantity by its stored quantity and the cost by its stored cost, both signed. The cost it should carry is the cost it has. |
| R9 | **A releasing leg** changes the quantity by its stored quantity, which is negative. The cost it should carry is `−released`, where `released = AverageCost.Release(cost before, quantity out, quantity before, 4)` (R10) and the quantity out is the leg's quantity without its sign. The cost of the walk falls by `released`. The stored cost of the leg does not move the walk; the leg **differs** when its stored cost is not equal to the cost it should carry. Example: with 3 shares at a cost of 1,000, a release of 1 removes 333.3333 and leaves 666.6667; a release of the 2 that are left removes 666.6667. |
| R10 | **One release function.** `AverageCost.Release(cost, quantityOut, quantityBefore, decimalPlaces)` is `cost` when `quantityOut` equals `quantityBefore`, and `Round(cost × quantityOut ÷ quantityBefore, decimalPlaces, AwayFromZero)` otherwise. It is the formula of buy-sell R15 and of tax-cost-threshold R7. Posting and the holding walk call it with 4 decimal places, the scale of the cost column (holdings R13); the tax cost calls it with NZD's `DecimalPlaces`. Neither posting nor the tax cost changes what it computes. |
| R11 | **Faults.** A walk has a **fault** at the first step where a row of the table below applies; the rows are tested in order. |
| R12 | **After a fault.** From the step of the fault on, no cost is worked out: the cost after the step and the cost a leg should carry are `null`, and no leg differs. The quantity is still summed at every step. The walk carries its first fault and no other. It does not start again when the quantity comes back to 0. |
| R13 | **Result.** The steps in order, each with the leg, the quantity and the cost after it, the cost the leg should carry and whether it differs; the quantity and the cost at the end; the fault, or none. The quantity at the end always equals the sum of the quantities of every security leg of the holding (R5). |

Legs by the type of the Transaction (R6):

| Type | The leg stores | In the walk |
| --- | --- | --- |
| `OpeningHoldings`, `StockIn` | + quantity, and the cost given (holdings R9; buy-sell; migration-batches R10; in-kind-transfers R25) | Fact |
| `Buy` | + quantity, and `gross + fee` as cost (holdings §5) | Fact |
| `Dividend` with a reinvestment | + quantity, and the reinvested amount as cost (dividends R40) | Fact |
| `Split`, `Bonus`, `Scrip` | The signed change of quantity, and cost 0 (split R11, R12; corporate-actions R25–R29) | Fact |
| `Adjustment` | The signed `quantityChange` and `costChange` as entered. It never called the average-cost release (adjustments R13) | Fact |
| `Sell`, `StockOut` | − quantity, and `−released` as cost (buy-sell R15) | Releasing |
| `Reversal`, and any reversed Transaction | — | Left out (R5) |

Faults of R11, in the order they are tested at a step:

| Fault | When |
| --- | --- |
| `ReleaseFromNothing` | The leg is a releasing leg and the quantity before it is 0 |
| `NegativeQuantity` | The quantity after the leg is below 0: a release of more than is held, or a fact leg with a negative quantity (a reverse split, an adjustment) that takes more than is held |
| `NegativeCost` | The cost after the leg is below 0: a fact leg with a negative cost took more cost than the walk holds |
| `CostWithoutQuantity` | The quantity after the leg is 0 and the cost after it is not 0: a fact leg took the last shares and left cost behind |

### 4.3 The cash walk

| ID | Rule |
| --- | --- |
| R14 | **One Account.** A cash walk covers the cash legs of one Account, of every role (the principal, a fee, a tax, a reinvestment). An Account has one currency. A step is one Transaction: the sum of its cash legs on the Account, because the legs of one Transaction have no order among themselves. The steps are in the order of R4. Before the first step the balance is 0. |
| R15 | **As booked.** Every Transaction with a cash leg on the Account is a step, at its own `bookedAt`: a reversed Transaction and a `Reversal` too. This is the cash of account-valuation R3 and R5 at every step, and it is not the rule of R5 here. Cash has no cost, so nothing needs the pair to be left out; and a flow may reverse an old deposit that was spent and earned back since (a recalled receipt, [bank-returns.md](bank-returns.md)). Example: a deposit of 1,000.00, a purchase for 1,000.00, a sale for 1,100.00, then the deposit is recalled and reversed. As booked the balance runs 1,000.00, 0.00, 1,100.00, 100.00 and was never below 0. With the pair left out the purchase would stand at −1,000.00, a step that never existed in the books. On an External account the pair is left out ([backdated-entries](backdated-entries.md) R33, accepted 2026-11-29): there a reverse by hand is the correction of a mistake, its Reversal is booked at the server's time, and the entry check reads the cash the same way. A Custodial account is read as booked. |
| R16 | **Result.** The balance after every step; the balance at the end, which is the cash `SUM` of posting R9; and the first step whose balance is below 0, or none. The balance is not rounded. Reserved cash and unsettled cash are not read. |

### 4.4 The ledger check

| ID | Rule |
| --- | --- |
| R17 | **What is checked.** For one Tenant: every `(Account, Instrument)` with at least one security leg, also one with no `Holdings` row today; and every Account with at least one cash leg. Accounts of any status and of both custody modes, with the same two functions (roadmap Q12). A fund account is covered as any Account of the Tenant. In the read, the `account` object of a fund account has `customerId` `null` and carries `managedFundId` and `managedFundName`, which are `null` on an Account of a Customer; the read never fails and never drops a line because an Account has no Customer ([managed-funds.md](managed-funds.md) R15, R36; accepted and landed 2026-12-25). The check also compares the unit register of each managed fund that has a unit with the holdings of its unit Instrument: for every Account of the Tenant that has a register line of the fund or a security leg of the unit Instrument, the units over every line against the sum of the quantity of every security leg. An Account where the two are not equal is a difference of the register ([fund-units.md](fund-units.md) R18, R19; accepted 2026-12-25, landed 2026-12-26). |
| R18 | **Three figures of a holding.** `legs`: the sum of the quantity and of the cost of every security leg of the holding, a reversed pair included; this is what `HoldingProjection` builds the row from (holdings R14). `projection`: the `Holdings` row, or none. `walk`: the quantity and the cost at the end of the holding walk; the cost is `null` when the walk has a fault. |
| R19 | **Status of a holding.** The first row of the table below that applies. `costDifference` is the cost of `legs` less the cost of `walk`: what the stored cost is too high by, negative when it is too low, and `null` on a fault. It can be 0 while legs differ, when two legs are wrong by opposite amounts. `differingLegs` counts the legs that differ (R9). |
| R20 | **The projection is compared too.** `projectionAgrees` is `true` when the row's quantity and cost equal those of `legs`, or when there is no row and the quantity of `legs` is 0. holdings R14 says it always holds; `false` would be a defect of the projection and not of the order. It is apart from the status. |
| R21 | **A Custodial account.** The server sets `bookedAt` after the Account lock (custody-modes R10, R12), so on a Custodial account the order of writing and the order of R4 are expected to be the same, and no holding is expected to differ. The check walks them all the same. A Custodial holding that differs is listed like any other; it means that something wrote out of the order of its dates (§11, "Found while writing"). A reverse of a Transaction that is not the last one on its holding ends with a ledger replay, so it does not make a Custodial holding differ ([reverse-in-any-order](reverse-in-any-order.md) R18). Since [outside-date-booking](outside-date-booking.md) (accepted 2026-11-30) a flow can book on its outside date, so the order of writing can differ from the order of R4 on a Custodial account; the flow's sale takes its released cost from its own place and a fill or a transfer booked there ends with a ledger replay, so the stored cost still agrees and no holding is expected to differ (its R19, R22, R42). |
| R22 | **An Account with cash below 0.** An Account is listed when its cash walk has a step below 0 (R16), with its balance now and that first step. On an External account the walk leaves a reversed pair out (R15). |
| R23 | **Nothing is stored and nothing is repaired.** The check is worked out on each call from the ledger as it stands. A listed holding stays as it is (ledger-write-guards Decision 8) until a SystemAdmin runs a ledger repair, `POST /ledger-replays` ([ledger-replay](ledger-replay.md) R27, R28), which takes its candidates from this check. No other read, write or report looks at the result of a check. On an External account a hand entry is checked along the same walks before it is written, and one with a security leg ends with a ledger replay of its holding ([backdated-entries](backdated-entries.md) R2, R18), so a holding written through the routes there does not come to differ. A reverse on either custody mode is judged along the same walks and ends with a ledger replay ([reverse-in-any-order](reverse-in-any-order.md) R8–R18). A holding whose walk has a fault at a leg booked in the closed period cannot be repaired while the period is closed, and an Account whose cash was below 0 at a closed step stays listed: the way out is to move the close date back, repair, and close again ([period-close](period-close.md) R27). Once a day of that period is stored for an External account the close date cannot move back before it, so the fault stays ([closed-day-valuations](closed-day-valuations.md) R18); a person runs the check before a close for this reason. A TenantAdmin of the Tenant can read the check, so the person who closes a period runs it first ([tenant-admin-ledger-reads](tenant-admin-ledger-reads.md) R13). The check says nothing about the close date (period-close R28). A difference between a unit register and the holdings of its unit Instrument is listed and is no candidate of a ledger repair: a replay restates derived cost and writes no register line ([fund-units.md](fund-units.md) R19; accepted 2026-12-25, landed 2026-12-26). |

Statuses of R19, in the order they are tested:

| Status | When |
| --- | --- |
| `Fault` | The holding walk has a fault (R11) |
| `CostDiffers` | At least one leg differs (R9), or the cost of `legs` is not the cost of `walk` |
| `Agrees` | None of the above |

### 4.5 The read

| ID | Rule |
| --- | --- |
| R24 | **Route.** `GET /tenants/{tenantId}/ledger-check` → 200 with the item of R25. One optional query parameter, `accountId` (Account `PublicId`): only that Account and its holdings are checked. Not a GUID → 400 `errors.AccountId`. An Account that is missing or belongs to another Tenant → 404. The `{tenantId}` of a TenantAdmin that is not the caller's own Tenant → 404, the same answer as a missing Tenant (tenant-admin-ledger-reads R6). |
| R25 | **Item.** `{ tenantId, accountId, ledgerReadAt, checked, agrees, holdings, accounts }`. `checked` is `{ holdings, accounts }`: how many holdings and how many Accounts were walked. `holdings` lists each holding whose status is not `Agrees` or whose `projectionAgrees` is `false`; `accounts` lists each Account of R22. `agrees` is `true` when both lists are empty. A holding is `{ account, instrument, status, legs, projection, projectionAgrees, walk, costDifference, differingLegs, leftOutLegs, fault, steps }`; `steps` is every step of its walk, so each figure can be checked from the figures shown; `leftOutLegs` counts the legs of R5. An Account of `accounts` is `{ account, balance, firstBelowZero }`. §8.1 shows each shape. The item also carries `unitRegisters`: one entry per difference of a unit register, `{ managedFund: { id, name }, instrument: { id, symbol }, account, registerUnits, holdingQuantity, difference }`, with `difference` = `holdingQuantity − registerUnits`, sorted by the fund's name, then as `accounts`. `checked` gains `unitRegisters`, the number of funds compared. `agrees` is `true` only when this list is empty too. With `accountId`, only that Account is compared ([fund-units.md](fund-units.md) R19; accepted 2026-12-25, landed 2026-12-26). |
| R26 | **One state of the ledger.** Every input is read in one database transaction at `SNAPSHOT` isolation, as a bank reconciliation is (bank-reconciliation R6), so the legs and the `Holdings` rows are seen together or not at all. `ledgerReadAt` is the platform time of the read. |
| R27 | **Order, and no paging.** `holdings` is sorted by the Account's name, then its id, then the Instrument's symbol, then its id. `accounts` is sorted by the Account's name, then its id. The lists are not paged: they hold only what does not agree. |

Policies: `ledger-check.read` reads the route (SystemAdmin and TenantAdmin; added by [tenant-admin-ledger-reads](tenant-admin-ledger-reads.md)).

---

## 5. Domain

New folder `src/Domain/Ledger`.

| Type | Kind | Change |
| --- | --- | --- |
| `AverageCost` | Static rule (new) | `Release(cost, quantityOut, quantityBefore, decimalPlaces)` (R10). The one place the average-cost release is worked out |
| `HoldingLeg` | Value (new) | What the walk needs of one security leg: the internal id and the `PublicId` of its Transaction, `BookedAt`, the `TransactionType`, whether the Transaction is reversed, the signed quantity and the stored cost. Application fills it. `PairBookedAt`, the `bookedAt` of the other Transaction of a reversed pair, is read by `HoldingWalk.WalkAt` only ([cost-on-a-past-day](cost-on-a-past-day.md) §5); the ledger check leaves it empty |
| `HoldingWalk` | Static (new) | `Walk(legs)` → `HoldingWalkResult`. R4–R13. It reads no clock and no store |
| `HoldingWalkStep`, `HoldingWalkResult` | Values (new) | A step: the leg, whether it releases, `QuantityAfter`, `CostAfter`, `ExpectedCost`, `Differs`. The result: the steps, `Quantity`, `Cost`, `LeftOut`, the fault with its step, or none |
| `HoldingWalkFaultKind` | Enum (new) | `ReleaseFromNothing = 0`, `NegativeQuantity = 1`, `NegativeCost = 2`, `CostWithoutQuantity = 3` |
| `CashStep`, `CashWalkResult` | Values (new) | A step: the Transaction, `BookedAt`, its type, `Amount`, `BalanceAfter`. The result: the steps, `Balance`, `FirstBelowZero` |
| `CashWalk` | Static (new) | `Walk(steps)` → `CashWalkResult`. R14–R16 |
| `HoldingCheck` | Value (new) | `Compute(legs, projection)`: the walk, the three figures, the status, `CostDifference`, `DifferingLegs`, `ProjectionAgrees` (R18–R20) |
| `HoldingCheckStatus` | Enum (new) | `Agrees = 0`, `CostDiffers = 1`, `Fault = 2` |
| `Transaction` | Aggregate (existing) | `PostSell` and `PostStockOut` take the released cost from `AverageCost.Release` with 4 places. No other change |
| `TaxCostLedger` | Static (existing) | Takes the removed cost from `AverageCost.Release` with NZD's places. No other change |
| `Holding`, `Account`, `Instrument` | Existing | No change |

```text
holding walk, one (Account, Instrument)
  order           bookedAt, then the internal Transaction id                     (R4)
  left out        a reversed Transaction and every Reversal                      (R5)
  fact leg        quantity += q;  cost += c;  should carry c                     (R8)
  releasing leg   released = AverageCost.Release(cost, -q, quantity, 4)          (R9)
                  quantity += q;  cost -= released;  should carry -released
  fault           release from nothing; quantity < 0; cost < 0; cost with no     (R11)
                  quantity. After it: quantity only                              (R12)

cash walk, one Account
  step            one Transaction: the sum of its cash legs on the Account       (R14)
  as booked       reversed Transactions and Reversals count                      (R15)
  result          balance after each step; the first step below 0                (R16)

check of a holding
  legs = sum of every leg;  projection = the Holdings row;  walk                 (R18)
  Fault, else CostDiffers when a leg differs or legs.cost <> walk.cost           (R19)
```

Invariants:

- The quantity at the end of a holding walk equals the sum of the quantities of every security leg of the holding.
- A fact leg never differs. Only a releasing leg can.
- With no fault, the cost at the end of the walk is `≥ 0`, and it is 0 whenever the quantity is 0.
- A holding has no differing leg when its legs were all written in the order of R4 and each of its reversed Transactions was reversed while it was the latest security activity (ledger-write-guards Decision 1) or was followed by a ledger replay ([reverse-in-any-order](reverse-in-any-order.md) R18).
- The balance at the end of a cash walk equals the cash `SUM` of the Account.
- A walk changes no input, and two walks of the same legs give the same result.

Domain events: none. Nothing is an entity and nothing is stored.

[domain-model.md](../domain-model.md) §8.25, "Holding walk and ledger check", holds these types.

---

## 6. Database

None. No script.

The read uses `Transactions` (`Id`, `PublicId`, `BookedAt`, `Type`, `ReversedByTransactionId`), `TransactionSecurityLegs`, `TransactionCashLegs`, `Holdings`, `Accounts` and `Instruments`. It reads every security leg and every cash leg of the Tenant, or of one Account with `accountId`. `SNAPSHOT` isolation is already allowed on the database (script `0045`).

No index is added. The read is a diagnostic for a person, not a path of a write or of a job. If it proves slow on a large Tenant, an index is a follow-up with its own script.

---

## 7. Application use cases

New folder `src/Application/LedgerChecks`.

| Kind | Name | Change |
| --- | --- | --- |
| Service | `LedgerChecks` (new) | `CheckAsync(tenant, account)`: in one `SNAPSHOT` transaction it reads the security legs with the fields of `HoldingLeg`, the `Holdings` rows, and the cash legs summed per Transaction and Account; it calls `HoldingCheck.Compute` per holding and `CashWalk.Walk` per Account. It names the Tenant in every query and does not depend on the tenant query filter, because a SystemAdmin has no Tenant. LR2 calls the same walk before it writes |
| Query | `GetLedgerCheck` (new) | R1, R24–R27: finds the Tenant and, when given, the Account; calls `LedgerChecks`; maps the item with `PublicId`s |
| Command | `CreateTransaction`, the flows that post a `Sell` or a `StockOut` (existing) | No change. The release they pass through `Transaction` comes from `AverageCost.Release` |

Where each rule lives:

| Rule | Where |
| --- | --- |
| The release formula (R10) | `AverageCost` |
| Order, what is left out, fact and releasing legs, faults (R4–R13) | `HoldingWalk.Walk` |
| Steps of cash, as booked, the first step below 0 (R14–R16) | `CashWalk.Walk` |
| The three figures and the status (R18–R20) | `HoldingCheck.Compute` |
| What is read, the snapshot (R17, R26) | `LedgerChecks` |
| Access, `accountId`, the 404 cases, the order of the lists (R1, R24, R27) | `GetLedgerCheck` |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/tenants/{tenantId}/ledger-check` | `ledger-check.read` | 200 item | 400 / 401 / 403 / 404 |

### 8.1 Bodies

`GET /tenants/{tenantId}/ledger-check` for a Tenant that holds the three examples of §1.1. The holding of example 2 in full:

```json
{
  "tenantId": "<tenant publicId>",
  "accountId": null,
  "ledgerReadAt": "2026-11-29T02:10:00Z",
  "checked": { "holdings": 3, "accounts": 3 },
  "agrees": false,
  "holdings": [
    {
      "account": { "id": "<E2 publicId>", "name": "E2", "customerId": "<customer publicId>", "custodyMode": "External", "currency": "USD" },
      "instrument": { "id": "<BBB publicId>", "symbol": "BBB", "name": "Bravo Inc", "quoteCurrency": "USD" },
      "status": "CostDiffers",
      "legs": { "quantity": 230, "cost": 1581.25 },
      "projection": { "quantity": 230, "cost": 1581.25 },
      "projectionAgrees": true,
      "walk": { "quantity": 230, "cost": 1495.00 },
      "costDifference": 86.25,
      "differingLegs": 2,
      "leftOutLegs": 2,
      "fault": null,
      "steps": [
        { "sequence": 1, "transactionId": "<B1 publicId>", "bookedAt": "2026-03-02T01:00:00Z", "type": "Buy", "releases": false, "quantity": 100, "cost": 1000.00, "expectedCost": 1000.00, "differs": false, "quantityAfter": 100, "costAfter": 1000.00 },
        { "sequence": 2, "transactionId": "<B3 publicId>", "bookedAt": "2026-03-05T01:00:00Z", "type": "Buy", "releases": false, "quantity": 100, "cost": 1600.00, "expectedCost": 1600.00, "differs": false, "quantityAfter": 200, "costAfter": 2600.00 },
        { "sequence": 3, "transactionId": "<B2 publicId>", "bookedAt": "2026-03-10T01:00:00Z", "type": "Sell", "releases": true, "quantity": -40, "cost": -400.00, "expectedCost": -520.00, "differs": true, "quantityAfter": 160, "costAfter": 2080.00 },
        { "sequence": 4, "transactionId": "<B4 publicId>", "bookedAt": "2026-03-20T01:00:00Z", "type": "Split", "releases": false, "quantity": 160, "cost": 0, "expectedCost": 0, "differs": false, "quantityAfter": 320, "costAfter": 2080.00 },
        { "sequence": 5, "transactionId": "<B7 publicId>", "bookedAt": "2026-03-27T01:00:00Z", "type": "Sell", "releases": true, "quantity": -90, "cost": -618.75, "expectedCost": -585.00, "differs": true, "quantityAfter": 230, "costAfter": 1495.00 }
      ]
    }
  ],
  "accounts": []
}
```

The holding of example 3, a fault, and its Account in `accounts`:

```json
{
  "holdings": [
    {
      "account": { "id": "<E3 publicId>", "name": "E3", "customerId": "<customer publicId>", "custodyMode": "External", "currency": "USD" },
      "instrument": { "id": "<CCC publicId>", "symbol": "CCC", "name": "Charlie Corp", "quoteCurrency": "USD" },
      "status": "Fault",
      "legs": { "quantity": 30, "cost": 300.00 },
      "projection": { "quantity": 30, "cost": 300.00 },
      "projectionAgrees": true,
      "walk": { "quantity": 30, "cost": null },
      "costDifference": null,
      "differingLegs": 0,
      "leftOutLegs": 0,
      "fault": { "kind": "ReleaseFromNothing", "sequence": 1, "transactionId": "<C2 publicId>", "bookedAt": "2026-06-01T01:00:00Z" },
      "steps": [
        { "sequence": 1, "transactionId": "<C2 publicId>", "bookedAt": "2026-06-01T01:00:00Z", "type": "StockOut", "releases": true, "quantity": -20, "cost": -200.00, "expectedCost": null, "differs": false, "quantityAfter": -20, "costAfter": null },
        { "sequence": 2, "transactionId": "<C1 publicId>", "bookedAt": "2026-06-10T01:00:00Z", "type": "StockIn", "releases": false, "quantity": 50, "cost": 500.00, "expectedCost": null, "differs": false, "quantityAfter": 30, "costAfter": null }
      ]
    }
  ],
  "accounts": [
    {
      "account": { "id": "<E3 publicId>", "name": "E3", "customerId": "<customer publicId>", "custodyMode": "External", "currency": "USD" },
      "balance": 600.00,
      "firstBelowZero": { "transactionId": "<K2 publicId>", "bookedAt": "2026-06-01T02:00:00Z", "type": "TransferOut", "amount": -400.00, "balanceAfter": -400.00 }
    }
  ]
}
```

A Tenant with nothing to list:

```json
{
  "tenantId": "<tenant publicId>",
  "accountId": null,
  "ledgerReadAt": "2026-11-29T02:10:00Z",
  "checked": { "holdings": 41, "accounts": 17 },
  "agrees": true,
  "holdings": [],
  "accounts": []
}
```

`sequence` is the place of a step in its walk, 1 for the first; the internal Transaction id is not on the wire. `projection` is `null` when the holding has no `Holdings` row. `quantity` figures have up to 8 decimal places and `cost` figures up to 4; `amount`, `balance` and `balanceAfter` have up to 4. The cost of a holding is in the Instrument's quote currency (holdings R10) and the cash in the Account's currency.

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`, no problem `code`).

| Case | Response |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| An Adviser or a Customer; a TenantAdmin of a disabled Tenant | 403 |
| A missing Tenant; for a TenantAdmin, any Tenant but the caller's; an `accountId` that is missing or belongs to another Tenant | 404 |
| `accountId` not a GUID | 400 `errors.AccountId` |

A holding that differs, a fault and cash below 0 are not errors: the answer is 200 with `agrees` `false`.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

None in this slice. A SystemAdmin calls the route from Scalar. No Customer Portal page shows a check. A TenantAdmin reads the check of the firm through the Adviser Portal BFF ([tenant-admin-ledger-reads](tenant-admin-ledger-reads.md)); its page is [adviser-portal-ledger-check](../adviser-portal/adviser-portal-ledger-check.md) (accepted 2026-11-30).

The Back Office page of the check, `/tenants/{id}/ledger-check`, is page contract work, not part of this slice. It is [back-office-ledger](../backoffice/back-office-ledger.md) (accepted 2026-11-30).

### 9.1 Seeds and hosting

No change to `TestSeed`, the demo seed, AppHost or the VPS. The functional tests write their own Transactions.

---

## 10. Tests

The tests are the executable form of the rules:

- Domain.UnitTests, `Ledger/`: `AverageCostTests` (R10), `HoldingWalkTests` (R3–R10, R13; examples 1 and 2), `HoldingWalkFaultTests` (R11, R12; example 3), `CashWalkTests` (R14–R16) and `HoldingCheckTests` (R18–R20). The examples of §1.1 are `LedgerExamples`. The buy-sell release cases and `Tax/TaxCostLedgerTests` cover the move to `AverageCost.Release`.
- Application.FunctionalTests, `LedgerChecks/`: `GetLedgerCheckTests` (R17–R27: the three examples through the API, a Tenant that agrees, a Custodial account built by a migration batch, an order fill and an adjustment request, `accountId` and the order of the lists, a holding with no row, a Closed Account, no write) and `GetLedgerCheckAccessTests` (R1, R24, §8.2, two tenants). The helpers are `LedgerCheckHttp`.

No Infrastructure.IntegrationTests: there is no script and no mapping.

---

## 11. Locked in this spec

No new ADR. The ADR on derived cost is roadmap LR2's (Q3).

| Item | Lock |
| --- | --- |
| Holding walk | One `(Account, Instrument)`; `bookedAt`, then the internal Transaction id; a reversed Transaction and every Reversal left out |
| Releasing leg | The security leg of a `Sell` or a `StockOut`. Every other leg is a fact, an `Adjustment` too |
| Release | `AverageCost.Release`, 4 decimal places in the ledger; one function for posting, the walk and the tax cost |
| Faults | `ReleaseFromNothing`, `NegativeQuantity`, `NegativeCost`, `CostWithoutQuantity`; the first one only; no cost after it |
| Cash walk | One Account; a step is one Transaction; as booked, reversed pairs included; the first step below 0 |
| Check | Every holding with a leg and every Account with a cash leg of one Tenant; both custody modes; `Fault`, `CostDiffers` or `Agrees`; the projection compared apart |
| Read | `GET /tenants/{tenantId}/ledger-check` (`ledger-check.read`, a SystemAdmin and a TenantAdmin of the Tenant, since [tenant-admin-ledger-reads](tenant-admin-ledger-reads.md)); optional `accountId`; read at `SNAPSHOT`; only what does not agree, with every step; not paged |
| Writes, stored results, scripts, permissions, problem codes, events, ports, jobs, settings | None |

### Points confirmed

Confirmed on 2026-11-29, every one as recommended. Each point states the choice, written into the rules above, and the alternative that was not taken.

1. **A SystemAdmin reads the check, per Tenant, with `tenants.manage`** (R1). Recommended by roadmap LR1. The check is a diagnostic of the platform's own books, and what it finds is a property of the write rules, not something a firm can act on before LR2. No permission is added. Alternative: a TenantAdmin too, with a new permission `ledger-checks.read`; that fits better once LR2 gives the firm a repair.
2. **The route is under the Tenant** (R24). Recommended: `GET /tenants/{tenantId}/ledger-check`, as the client money accounts and the report grants of a Tenant are. Alternative: `GET /ledger-check?tenantId=`, the shape of the run lists.
3. **One release function, with 4 decimal places in the ledger** (R10). Recommended: roadmap LR1 asks for it, and the walk must give the figure posting would have given, to the last place. The two copies in the code are the same formula today. Alternative: a third copy in the walk.
4. **Only a `Sell` and a `StockOut` release. An `Adjustment` is a fact in both its numbers** (R6). Recommended: adjustments R13 says the cost of an adjustment is the caller's number and that it does not call the average-cost release, and roadmap §2 lists its `costChange` as a fact. Alternative: an adjustment that lowers the quantity releases the average, which would restate a figure a TenantAdmin typed and a second one approved.
5. **The cash walk is as booked** (R15). This refines the roadmap, which says the cash function "does the same" as the holding walk, and Q2 leaves a reversed pair out. Recommended: cash has no cost, so nothing needs the pair out; every other reader of past cash counts a Reversal at its own `bookedAt` (account-valuation R5, the day balance of the interest run); and with the pair out a Custodial account with a recalled deposit would be listed for a step that never existed. It is also what roadmap Q8 gives when the cut is moved to every step. Alternative: the pair left out, as in the holding walk.
6. **Four faults, two more than the roadmap names** (R11). Recommended: the function must say what it does with any input, and LR2 will write its result. A cost below 0 and a cost with no quantity are states the ledger refuses on a write (adjustments R11). Alternative: the two of the roadmap only, and a cost below 0 is passed on as a figure.
7. **After a fault no cost is worked out, and the walk does not start again** (R12). Recommended: roadmap LR2 does not rebuild a holding with a fault, so nothing reads a cost after one. Alternative: the cost is known again when the quantity comes back to 0, as the tax cost is (tax-cost-threshold R12).
8. **Custodial accounts are checked too, and none is expected to differ** (R17, R21). This answers the open point of roadmap LR1. Recommended: one function for both modes (roadmap Q12), and "expected" is not "proved": two cases that could break it are in "Found while writing". Alternative: External accounts only.
9. **The `Holdings` row is compared with the sum of the legs** (R20). Recommended: the rows are read anyway to show the three figures, and target 1 of the roadmap is that the row always equals the walk. Alternative: leave it out; holdings R14 is already asserted by the functional tests of every write.
10. **The answer lists only what does not agree, with every step, and is not paged** (R25, R27). Recommended: the roadmap asks for a list of the holdings that differ, and a step list lets a person check each figure by hand (story 3). An agreeing holding has nothing to show beyond its count. Alternative: every holding, paged, with a filter on the status.
11. **Nothing is stored** (R23). Recommended: roadmap Q13 says LR1 adds no script, and a stored run would be a stored result of the past that LR2 then contradicts (roadmap W8). Alternative: a stored run with a daily job, as the two reconciliations have.
12. **The read is taken at `SNAPSHOT`** (R26). Recommended: without it a write between the query of the legs and the query of the rows shows as a projection that does not agree. The database already allows it.
13. **No Back Office page** (§9). Recommended: one caller, the platform team, and the figures are read once before LR2 is specified. Alternative: a "Ledger check" section on the Tenant page.

### Found while writing

- **Two copies of the release formula.** `Transaction.ReleaseCost` (4 places) and `TaxCostLedger.Released` (NZD's places) are the same formula written twice. R10 makes them one.
- **Two hosts write to a Custodial account, each with its own clock.** A hand write reads the clock after the Account lock (custody-modes R12), and every platform-side flow books at the platform time when it posts (custody-modes R10). `webapi` and `worker` are two hosts. If the clock of one host is behind the other's, a later write on the same Account can carry an earlier `bookedAt`, and the order of writing is then not the order of R4. Whether this has happened was not checked; the ledger check would show it where it changed a cost.
- **The test seed books at fixed instants.** `TestSeed` writes the Transactions of its demo Custodial account with `bookedAt` between January and March 2026, each one idempotent on its reference. A Transaction added to the seed later is written into an existing Development database after rows that carry a later `bookedAt`: the demo `Sell` of 17 February came with valuation-run §9.1. A Custodial holding of the seed can then differ.
- **A hand `Split` stores a change, not a ratio.** The body is the new total quantity, and the leg stores new less old at the moment of writing (split R11). R6 takes that change as a fact, as roadmap W2 does. An entry dated before the split and entered after it does not change the leg: a holding of 160 split to 320, with a purchase of 100 later dated before the split, walks to 420 and not to 520. This slice shows the walk as the facts give it. Roadmap LR3 has to say what a backdated entry before a split means.
- **A pair is not adjacent on an External account.** A Reversal is booked at the server's time and its original at the caller's. In the order of R4 other legs can fall between the two. With the pair left out this does not matter for cost.
- **Two readings of a quantity below 0.** A valuation marks a line `NegativeQuantity` as booked (account-valuation R5, R14). The holding walk leaves a reversed pair out. For a day between a Transaction and its Reversal the two can disagree.
- **`costDifference` can be 0 for a holding that differs.** Two sales with wrong releases of opposite sign leave the right total. LR2 restates the legs, not the total.
- **The check reads every leg of a Tenant.** That is fine for a diagnostic. LR3 and LR4 will walk one holding and one Account inside a write, which is a different cost.

Still open, not this slice:

- The write, the record of a restatement and the ADR on derived cost: [ledger-replay](ledger-replay.md) and [ADR 0022](../adr/0022-derived-cost-restated-in-place.md) (accepted 2026-11-29)
- The check of a backdated entry, and a `Split` before which an entry is dated: [backdated-entries](backdated-entries.md) (accepted 2026-11-29)
- Reverse in any order: [reverse-in-any-order](reverse-in-any-order.md) (accepted 2026-11-29)
- A walk cut at the end of a day (roadmap Q8): `HoldingWalk.WalkAt` of [cost-on-a-past-day](cost-on-a-past-day.md) (accepted 2026-11-30)
- A stored run and a job, if the check stays in use after LR2. The TenantAdmin reader is [tenant-admin-ledger-reads](tenant-admin-ledger-reads.md) (accepted 2026-11-30), which answers no to the stored run and the job for now. The Back Office page: [back-office-ledger](../backoffice/back-office-ledger.md) (accepted 2026-11-30)
- An index for the read on a large Tenant

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-11-29).

| Doc | Change |
| --- | --- |
| [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) | §5 LR1: the spec line. §7: Q1, Q2, Q12 and Q13 are written as rules here; the cash walk is as booked (point 5). §2: the release formula is one function; "Ordered walks that exist" gains the two walks. §8 row 1: accepted. §9: the docs this spec changed |
| [buy-sell.md](buy-sell.md) | R15: the release is `AverageCost.Release` (R10 here), and the holding walk says what a leg would carry in the order of the dates. History row |
| [holdings.md](holdings.md) | R14: the ledger check compares the projection with the sum of the legs and with the walk (R18–R20 here); the row is not changed by it. History row |
| [tax-cost-threshold.md](tax-cost-threshold.md) | R7 and §5: the removed cost comes from `AverageCost.Release`. History row |
| [fixes/ledger-write-guards.md](../fixes/ledger-write-guards.md) | Decision 8 and Out of scope: a holding with a wrong cost and a backdated entry that left a position below 0 are listed by the ledger check; neither is repaired or refused yet |
| [account-valuation.md](account-valuation.md) | R8: the Accounts and holdings a backdated entry left below 0 are listed for a Tenant by the ledger check. History row |
| [custody-modes.md](custody-modes.md) | R12: a note that the ledger check walks Custodial accounts by `bookedAt` and expects no difference (R21 here) |
| [tenants.md](tenants.md) | A line: the route under `/tenants/{tenantId}` that this spec owns |
| [api-design.md](../api-design.md) | §6 catalog row and §7.3: the route. Change log |
| [domain-model.md](../domain-model.md) | §8.25: the types and invariants of §5. §8.6: the release is `AverageCost.Release`. Change log |
| [architecture.md](../architecture.md) | §9: the Application service `LedgerChecks`. No port, job or queue |
| [glossary.md](../glossary.md) | Holding walk, Cash walk, Releasing leg, Walk fault and Ledger check become accepted. "Ledger replay": the walk exists as a read; the write is not built |
| [features/README.md](README.md), [future-plans.md](../future-plans.md) §9, [README.md](../README.md) | Status: LR1 accepted |

---

## 13. Suggested commits

Removed when the slice landed (2026-11-29). The commits are in git.

---

## 14. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/ledger-check.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-11-30 | [cost-on-a-past-day.md](cost-on-a-past-day.md) | §2 Out and "Still open": a walk cut at a day is `HoldingWalk.WalkAt` there. §5: `HoldingLeg.PairBookedAt` |
| 2026-11-30 | [outside-date-booking.md](outside-date-booking.md) | R21: the order of writing can differ on a Custodial account, and the cost still agrees |
| 2026-11-30 | [closed-day-valuations.md](closed-day-valuations.md) | R23: a fault in a closed and stored period stays. No rule changes |
| 2026-11-30 | [tenant-admin-ledger-reads.md](tenant-admin-ledger-reads.md) | R1, R24, story 6, §8, §8.2, §9, "Locked" and "Still open": the route takes `ledger-check.read`, and a TenantAdmin reads the check of the caller's own Tenant. R23: the person who closes runs the check first |
| 2026-12-25 | [managed-funds.md](managed-funds.md) | R17: a fund account is covered; the `account` object names the managed fund where it names a Customer. Accepted and landed |
| 2026-12-25 | [fund-units.md](fund-units.md) | R17, R25: the list `unitRegisters` and its count, and `agrees`. R23: a difference of a unit register is no candidate of a ledger repair. Accepted, landed 2026-12-26 |
