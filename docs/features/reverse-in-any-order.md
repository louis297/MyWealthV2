---
title: Reverse in any order
status: accepted
language: en
owner: ""
created: 2026-11-29
last_updated: 2027-01-02
related:
  - ../roadmaps/ledger-replay-roadmap.md
  - ../adr/0022-derived-cost-restated-in-place.md
  - ../future-plans.md
  - ../fixes/ledger-write-guards.md
  - ledger-check.md
  - ledger-replay.md
  - backdated-entries.md
  - posting.md
  - holdings.md
  - buy-sell.md
  - split.md
  - leg-accounts.md
  - custody-modes.md
  - transaction-source.md
  - adjustments.md
  - orders.md
  - trade-settlement.md
  - corporate-actions.md
  - bank-returns.md
  - account-valuation.md
  - tax-year-events.md
  - ../adviser-portal/adviser-portal-dashboard.md
  - ../domain-model.md
  - ../api-design.md
  - ../glossary.md
  - period-close.md
  - outside-date-booking.md
---

# Reverse in any order

Step 4 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §8. It covers roadmap item **LR4** and writes the decisions **Q6** (nobody new may reverse) and **Q7** ("cancel and rebook" stays two requests) as rules. It answers the point LR4 left open, the `bookedAt` of a Reversal, and the point [backdated-entries](backdated-entries.md) passed on: a check of a reverse along the walks.

Today a Transaction with a security leg can be reversed only while it is the latest security activity on each of its holdings ([ledger-write-guards](../fixes/ledger-write-guards.md) Decision 1). The rule was a guard: a Reversal copies the cost of its original with the opposite sign, and the cost a later `Sell` released depended on the original, so a reverse in the middle left the holding with a wrong cost. To take out an older Transaction a person reverses every later one first, newest first, and enters them again. A broken trade whose holding has later activity is not reversed at all; a TenantAdmin corrects the account with an adjustment (trade-settlement R30).

A ledger replay removes the need for the guard. This slice takes the order rule away. A reverse of a Transaction with a security leg posts the Reversal and then runs a ledger replay of each of its holdings in the same database transaction, so every later leg gets the cost of the walk without the pair. What decides is the **reverse check**: the reverse is refused only when the walk of a holding without the pair has a fault, when a later `Split`, `Bonus` or `Scrip` counted the original, or, for a hand reverse on an External account, when the cash of the Account without the pair is below 0 at a later step.

New: Domain function `HoldingReverse.Check` with the value `HoldingReverseCheck`, and the member `CashWalkResult.FirstBelowZeroAfter`. Changed: the handler of `POST /transactions/{id}/reverse`, the break of a fill in the broker flow, and the meaning of the hold reason `LaterActivity`. Removed: the order rule, its parameter on `Transaction.Reverse` and its message. No script, route, permission, problem code, domain event, `TransactionType`, port, job or setting. No posted row is changed by a script.

**Status is `accepted` (2026-11-29).** The fourteen points of §11 were confirmed on 2026-11-29, every one as recommended. They are written into the rules. The changes to the docs listed in §12 were made when it was accepted. It is a build contract. Landed 2026-11-29.

Notes from landing:

- §5: `HoldingReverse.Check(legs, transactionId)` and `HoldingReverseCheck(LaterStatedQuantity, Fault, FaultAlready, Balanced)` with `Allowed` are in `src/Domain/Ledger/HoldingReverse.cs`. `Check` throws a `DomainException` when the Transaction has no walked leg among the legs (it is not there, it is reversed, or it is a Reversal). `FaultAlready` is `true` when the walk with the leg in has a fault of the same kind at the same leg. `Balanced` sums the legs already left out, not counting the original, whose Reversal cancels it by construction. `CashWalkResult.FirstBelowZeroAfter(bookedAt, transactionId)` is in `src/Domain/Ledger/CashWalk.cs`. `Transaction.Reverse` lost `hasLaterSecurityActivity` and its message.
- §7: the helpers are `ReverseHoldingCheck` (`EnsureAsync` over every holding of the original before anything is written, `Ensure` for the messages of R30, `EnsureRebuilt` for a plan that is `Fault` or `Unbalanced`) and `ReverseCashCheck` (R13–R16), both in `Application/Transactions`. `EntryHoldingCheck.CannotBeWalkedMessage` is shared. `ILedgerReplays.ReplayHoldingAsync` gained a last parameter `createdBy`: the break of a fill passes the worker's system name, which the `Holdings` row and the record carry.
- R1, R30: the handler runs `Transaction.Reverse` (the cash and the quantity of now) first, then the holding check, then the cash check on an External account. A reverse that fails a check of now gets the message of now. Within the holding check the order is R9, then R10 (fault), then R10 (unbalanced).
- R24: `PostOrderFills.BreakAsync` reads the legs through `HoldingPositions` and holds the fill with `LaterActivity` when `HoldingReverse.Check` is not `Allowed`. A replay plan of `Fault` or `Unbalanced` after the Reversal throws, which rolls back the report's database transaction; it does not occur after the check.
- §10: the domain cases are `Ledger/HoldingReverseCheckTests`, the new cases of `Ledger/CashWalkTests`, the reverse examples in `Ledger/HoldingRebuildTests` (legs in `Ledger/LedgerExamples`) and two cases of `Entities/TransactionTests`. The functional cases are `Transactions/ReverseAnyOrderTests`, `Transactions/ReverseCashCheckTests`, the changed cases of `Transactions/BackdatedReverseTests` and `Transactions/AdjustmentReverseTests`, `Custody/CustodialReverseInAnyOrderTests` (the Custodial `Manual` `Buy` with a later sell fill), the new cases of `TradeSettlements/BrokenTradeDecisionTests` and `LedgerReplays/GetLedgerReplaysTests`. Two more tests pinned the order rule and were changed: `Broker/PostOrderFillsTests` (a later fill no longer blocks the hand reverse of an earlier trade, orders R37) and `TradeSettlements/BrokenTradeDecisionTests.InTheReconciliation_AWaitingBreak…`, whose break now waits because of a later split rather than a later fill.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| A reverse of a security Transaction that is not the latest security activity on its holding | 400 (ledger-write-guards Decision 1) | The Reversal is posted and the holding is rebuilt without the pair (R4, R18). Only the reverse check refuses it |
| The legs booked after the original | None can be there, but on an External account, where a ledger replay restates them (backdated-entries R25) | Restated in the same database transaction, with a record, on both custody modes (R18–R20) |
| A reverse that takes away shares a later sale needed | Refused by the order rule. For the latest security activity, only the quantity of now is tested | Refused: the walk without the pair has a fault, also when the quantity of now holds (R10, example 3) |
| A reverse of a Transaction that a later `Split`, `Bonus` or `Scrip` counted | Refused by the order rule | Refused by its own rule (R9) |
| A hand reverse on an External account that takes cash a later step spent | Accepted when the balance of now holds. The ledger check then lists the Account | Refused (R15, example 5) |
| A hand reverse on a holding whose walk has a fault | Accepted for the latest security activity; the Reversal stands and nothing is restated (backdated-entries R26) | Refused, unless the reverse removes the fault (R10) |
| A broken trade with later activity on its holding | `NotApplied` with `LaterActivity`. A TenantAdmin adjusts and resolves | The flow reverses it and the later legs are restated (R23). `LaterActivity` only when the reverse check fails (R24) |
| A reverse on a Custodial account | No ledger replay | A ledger replay, as on an External account (R18) |
| The `bookedAt` of a Reversal | The server's time | Unchanged (R6) |
| Who may reverse what | transaction-source R13; a flow reverses its own write | Unchanged (R3) |
| A reverse of a Transaction with cash legs only on a Custodial account, by hand or by a flow | The balance of now | Unchanged (R17) |

The rule that distinguishes this slice: a reverse is judged by the history it leaves, not by what was written last. The order in which Transactions are reversed no longer matters for the cost.

### 1.1 Worked examples

Roadmap W10 asks for worked examples before the spec. The figures are made up; the tests use them as written. All times are UTC. Every Account is in USD and every Instrument is quoted in USD, with no fee. Accounts G1 to G5 are External accounts; C1 is a Custodial account. Each Transaction was written in the order of its date. Cost has 4 decimal places; trailing zeros are left off. "Today" is the behaviour before this slice. A Reversal is booked at the server's time, after every row shown.

**Example 1: the case of ledger-write-guards Problem 1.** Account G1 with `JJJ`.

| # | `bookedAt` | Transaction | Leg quantity | Leg cost | `Holdings` after |
| --- | --- | --- | --- | --- | --- |
| P1 | 2 Feb 2026 | `StockIn` 100, cost 1,000 | +100 | +1,000 | 100 / 1,000 |
| P2 | 3 Feb | `StockIn` 100, cost 2,000 | +100 | +2,000 | 200 / 3,000 |
| P3 | 4 Feb | `StockOut` 100 | −100 | −1,500 | 100 / 1,500 |

P1 is reversed. Today this is refused: P2 and P3 are later. After this slice the Reversal Q1 is posted with a leg of −100 / −1,000. The walk leaves P1 and Q1 out: P2 gives 100 / 2,000, and P3 releases all 100, so it should carry −2,000. There is no fault. The ledger replay restates P3 from −1,500 to −2,000. The legs sum to 0 / 0 and there is no row. The record has cause `Reversal`, the Transaction Q1, quantity 0, `costBefore` 500 (the legs as read, Q1 included), `costAfter` 0, `projectionBefore` 100 / 1,500 and one leg row. A `StockIn` of 10 at a cost of 100 then reads 10 / 100. Before the reversal guard the same steps left 10 / 600.

With a cost of 100 on P2 the row before the reverse is 100 / 550, and P3 stores −550. After the reverse the legs sum to 0 / −450 until P3 is restated to −100. This is why the ledger replay takes the place of the projection upsert (backdated-entries §7).

**Example 2: a purchase and a sale in the middle.** Account G2 with `KKK`.

| # | `bookedAt` | Transaction | Cash | Cash after | Leg quantity | Leg cost | `Holdings` after |
| --- | --- | --- | --- | --- | --- | --- | --- |
| A1 | 1 Mar 2026 | `TransferIn` | +5,000 | 5,000 | | | |
| A2 | 2 Mar | `Buy` 100 at 10.00 | −1,000 | 4,000 | +100 | +1,000 | 100 / 1,000 |
| A3 | 5 Mar | `Buy` 100 at 16.00 | −1,600 | 2,400 | +100 | +1,600 | 200 / 2,600 |
| A4 | 10 Mar | `Sell` 40 at 15.00 | +600 | 3,000 | −40 | −520 | 160 / 2,080 |
| A5 | 27 Mar | `Sell` 30 at 14.00 | +420 | 3,420 | −30 | −390 | 130 / 1,690 |

*A2 is reversed.* It took cash, so the cash check does not apply. The walk without it:

| Step | Leg | Quantity after | Cost after | The leg should carry | Stored |
| --- | --- | --- | --- | --- | --- |
| 1 | A3 | 100 | 1,600 | +1,600 | +1,600 |
| 2 | A4, releases 40 of 100: 1,600 × 40 ÷ 100 | 60 | 960 | **−640** | −520 |
| 3 | A5, releases 30 of 60: 960 × 30 ÷ 60 | 30 | 480 | **−480** | −390 |

There is no fault. The ledger replay restates A4 from −520 to −640 and A5 from −390 to −480. The row reads 30 / 480 and the cash 4,420. The record has quantity 30, `costBefore` 690, `costAfter` 480, `projectionBefore` 130 / 1,690 and two leg rows.

*A4 is reversed instead, from the rows of the table.* It added 600 of cash, so the cash is walked without it: 5,000, 4,000, 2,400, then 2,820 after A5. No step is below 0. The holding without A4 is 200 / 2,600 when A5 is reached, and A5 releases 2,600 × 30 ÷ 200 = 390, the cost it stores. Nothing is restated: the row is written from the legs, 170 / 2,210, and no record is written. A sale at the average leaves the average as it was, so taking one out changes no later release.

**Example 3: refused.** Account G3 with `LLL`.

| # | `bookedAt` | Transaction | Cash after | `Holdings` after |
| --- | --- | --- | --- | --- |
| V1 | 1 May 2026 | `TransferIn` 3,000 | 3,000 | |
| V2 | 2 May | `Buy` 100 at 10.00 | 2,000 | 100 / 1,000 |
| V3 | 10 May | `Sell` 100 at 12.00 | 3,200 | no row |
| V4 | 20 May | `Buy` 200 at 11.00 | 1,000 | 200 / 2,200 |
| V5 | 25 May | `TransferIn` 4,000 | 5,000 | 200 / 2,200 |

Each reverse below starts from the rows of the table.

| Reverse of | The figures of now after it | Along the walk without it | Result |
| --- | --- | --- | --- |
| V2, the `Buy` of 100 | Quantity 100, cash 6,000: both hold | V3 on 10 May sells 100 and finds nothing | 400 (R10) |
| V3, the `Sell` of 100 | Cash 3,800: holds | Without its 1,200, V4 on 20 May leaves −200 | 400 (R15) |
| V1, the `TransferIn` of 3,000 | Cash 2,000: holds | V2 on 2 May leaves −1,000 | 400 (R15) |
| V4, the `Buy` of 200 | Cash 7,200, no row | No fault; V3 keeps its −1,000 | 201; no record |
| V5, the `TransferIn` of 4,000 | Cash 1,000 | Nothing is booked after it | 201 |

Today the reverses of V2 and V3 are refused by the order rule, and the reverse of V1 is accepted.

**Example 4: a stated quantity.** Account G4 with `MMM`.

| # | `bookedAt` | Transaction | Leg quantity | Leg cost | `Holdings` after |
| --- | --- | --- | --- | --- | --- |
| W1 | 2 Jun 2026 | `StockIn` 100, cost 1,000 | +100 | +1,000 | 100 / 1,000 |
| W2 | 10 Jun | `Split` to 200 | +100 | 0 | 200 / 1,000 |
| W3 | 20 Jun | `StockIn` 50, cost 900 | +50 | +900 | 250 / 1,900 |
| W4 | 25 Jun | `StockOut` 30 | −30 | −228 | 220 / 1,672 |

Each case starts from the rows of the table.

- *W1 is reversed.* Refused: the split of 10 June stated a total of 200 for a holding that counted W1 (R9). Without W1 the legs would give a split of nothing.
- *W3 is reversed.* The walk without it is 100 / 1,000, then 200 / 1,000, and W4 releases 1,000 × 30 ÷ 200 = 150. W4 is restated from −228 to −150 and the row reads 170 / 850. The record has `costBefore` 772 and `costAfter` 850.
- *W2 is reversed.* No `Split`, `Bonus` or `Scrip` comes after it. The walk without it is 100 / 1,000, then 150 / 1,900, and W4 releases 1,900 × 30 ÷ 150 = 380. W4 is restated from −228 to −380 and the row reads 120 / 1,520. W1 can then be reversed too: the walk is 50 / 900, W4 releases 900 × 30 ÷ 50 = 540, and the row reads 20 / 360. This is the way through for the first case: reverse the split, reverse W1, enter the right `StockIn`, and enter the split again with its date (backdated-entries R14).

**Example 5: a deposit entered with the wrong amount.** Account G5, cash only.

| # | `bookedAt` | Transaction | Cash after |
| --- | --- | --- | --- |
| Y1 | 1 Jul 2026 | `TransferIn` 3,000 | 3,000 |
| Y2 | 5 Jul | `TransferOut` 2,400 | 600 |
| Y3 | 20 Jul | `TransferIn` 5,000 | 5,600 |

Y1 should have been 2,500. Its reverse is refused: without Y1 the cash is −2,400 on 5 July (R15). Today it is accepted, because the balance of now would be 2,600, and the ledger check then lists the Account. The way through is the other order: the right `TransferIn` of 2,500 booked 1 July is entered first, which the entry check accepts because it adds cash (backdated-entries R7). The reverse of Y1 is then accepted: the cash runs 2,500, 100, then 5,100.

**Example 6: a broken trade with later activity.** The Custodial account C1 with `NNN.SIM`, funded by a matched deposit of 10,000. The server books every row.

| # | `bookedAt` | Transaction | Cash after | Leg quantity | Leg cost | `Holdings` after |
| --- | --- | --- | --- | --- | --- | --- |
| F1 | 3 Aug 2026 | Buy fill, 100 at 10.00 | 9,000 | +100 | +1,000 | 100 / 1,000 |
| F2 | 4 Aug | Buy fill, 100 at 20.00 | 7,000 | +100 | +2,000 | 200 / 3,000 |
| F3 | 5 Aug | Sell fill, 50 at 22.00 | 8,100 | −50 | −750 | 150 / 2,250 |

On 6 August the broker breaks the fill of F1. Today the fill ends `NotApplied` with `LaterActivity`. After this slice the walk without F1 is 100 / 2,000, and F3 releases 2,000 × 50 ÷ 100 = 1,000, with no fault. The flow posts the Reversal, the ledger replay restates F3 from −750 to −1,000, the row reads 50 / 1,000 and the cash 9,100. The fill is `Broken` with outcome `Reversed`. The record has cause `Reversal`, the Reversal as its Transaction, no person, `costBefore` 1,250, `costAfter` 1,000, `projectionBefore` 150 / 2,250 and one leg row.

Had F3 sold 150, the walk without F1 would hold 100 when 150 are sold. The fill is then `NotApplied` with `LaterActivity`, nothing is posted, and a TenantAdmin corrects the account with an adjustment and resolves the break, as today.

What the examples show:

- **The order of reversing no longer matters for the cost.** Every later leg is restated in the same database transaction, and the ledger check has nothing to list afterwards (examples 1, 2 and 6).
- **The history, not the end.** A reverse is refused for what the holding or the Account would have held on a date, whatever is held now (example 3).
- **Often nothing changes.** A reverse with no releasing leg after it, or of a sale at the average, restates nothing and writes no record (examples 2 and 3).
- **A fact is not restated.** A `Split` keeps the change it stored, so a Transaction it counted cannot be taken out from under it (example 4).
- **A reverse that takes cash is checked like an entry that takes cash.** The correction goes in first when the mistake brought the cash that was spent (example 5).
- **One rule for both custody modes and for a flow.** A broken trade is reversed by the same check and the same ledger replay (example 6).

---

## 2. Scope

**In**

- Domain: `HoldingReverse.Check` with `HoldingReverseCheck`; `CashWalkResult.FirstBelowZeroAfter`; `Transaction.Reverse` without the order parameter
- Application: the reverse check and the ledger replay in `ReverseTransaction`, on both custody modes; the reverse check and the ledger replay in the break of a fill (`PostOrderFills`)
- HTTP: no route. On `POST /transactions/{id}/reverse` one 400 goes and new ones come; `ranBy` of a ledger replay record can be `null`
- Adviser Portal: none in code. The page contract loses the sentence of the order rule (§9)
- Tests listed in §10

**Out**

- Who may reverse. A person reverses what transaction-source R13 allows; a flow reverses its own write (roadmap Q6). A fill, an in-kind transfer, an entitlement posting, a migrated row and an `Adjustment` are still not reversed by hand
- One command for "cancel and rebook" (roadmap Q7). A reverse and a new entry stay two requests
- A Reversal of a Reversal, and a partial reverse (posting R11, leg-accounts R12)
- A Reversal booked in the past (R6)
- A new flow that reverses its own write. An in-kind transfer and an entitlement posting are still not reversed by any flow (in-kind-transfers R41)
- Trying again a broken trade that already ended `NotApplied` (R25)
- A fill broken after it settled (trade-settlement R27)
- The cash of a reverse on a Custodial account along a walk. It stays the balance of now and available cash (R17)
- Cost on a past day: [cost-on-a-past-day](cost-on-a-past-day.md) (roadmap LR5, accepted 2026-11-30). A date before which nothing is reversed: [period-close](period-close.md) (LR6, Q10, accepted 2026-11-30), which bounds R4
- Changing or removing a posted row that already fails a check (R29)
- Restating a fact or a stored result of the past (ledger-replay R3, R19)
- The valuation of a past day. It reads the ledger as booked: a day between a Transaction and its Reversal shows the original (account-valuation R5)
- A `reversible` field on the Transaction item, and a problem code for a refusal (§11, points 11 and 12)
- The Customer Portal

---

## 3. Stories

1. As an Adviser I reverse a trade I entered by mistake some time ago on an External account, without reversing every later trade first. The cost of the later sales is put right at once, and I see how many changed.
2. As an Adviser I cannot reverse a purchase whose shares were sold later, or a deposit whose money was spent later (400), also when the account holds enough today. The message names the date.
3. As an Adviser I correct a deposit with a wrong amount by entering the right one first and then reversing the wrong one.
4. As an Adviser I cannot take a Transaction out from under a split that counted it; I reverse the split first.
5. As a TenantAdmin I no longer adjust an account by hand because a broken trade had later activity on its holding. The flow reverses the fill, and I act only when a later sale needed its shares.
6. As a SystemAdmin I read, in the ledger replay records, which Reversal caused a restatement, also when a flow posted it.
7. As a developer I work a reverse out by hand on a worksheet and get the refusal or the figures the platform gives.
8. As anybody who could not reverse a Transaction before, I still cannot.

---

## 4. Rules

### 4.1 Which reverses, and what stays

| ID | Rule |
| --- | --- |
| R1 | **Access.** No route, policy or permission is added. `POST /transactions/{id}/reverse` keeps every rule of the specs that own it: posting R1–R7 and R11, leg-accounts R6, R11 and R12, transaction-source R13 and R14, adjustment-review R15, account-closure R12, portfolios R18. The checks of this spec run in the handler, inside the database transaction, after every leg account is locked and after the checks that exist today. A Transaction the caller cannot see is still 404. |
| R2 | **Which reverses.** Every reverse of a Transaction: a hand reverse on either custody mode, and a flow that reverses its own write. One flow reverses a Transaction with a security leg, the break of a fill (trade-settlement R29). The flows that reverse a Transaction with cash legs only (a recalled deposit, a returned payout, an unmatched statement line) are not changed by this spec. |
| R3 | **Who may reverse (roadmap Q6).** Nobody new. By hand: every source on an External account, source `Manual` on a Custodial account, and never an `Adjustment` (transaction-source R13, R15; adjustment-review R15). A flow reverses its own write through the Domain. Only the order rule goes. |
| R4 | **The order rule goes.** [ledger-write-guards](../fixes/ledger-write-guards.md) Decision 1 is replaced. A Transaction with a security leg can be reversed whatever was written or booked after it on its holdings, when the reverse check holds: R8–R12 for each holding, and R13–R16 for the cash of a hand reverse on an External account. "Latest security activity" names no rule any more. A Transaction booked in the closed period of its Tenant is not reversed by hand, whatever the reverse check says ([period-close](period-close.md) R20). |
| R5 | **One Reversal; two requests (roadmap Q7).** A reverse posts one Reversal with one opposite leg per original leg. There is one Reversal per original, a Reversal is not reversed, and there is no partial reverse (posting R11, leg-accounts R12). "Cancel and rebook" is a reverse and a new entry, in the order that the checks allow (examples 4 and 5). |
| R6 | **The `bookedAt` of a Reversal** is the platform time, read after the Account locks, on both custody modes, by hand and by a flow, as today. A Reversal is an event of the day it is made and is never placed in the past. The holding walk and the cash walk of an External account leave the pair out, so they do not read it. A read as booked shows the original from its own `bookedAt` to that of its Reversal, with its quantity and its cost (account-valuation R5, [cost-on-a-past-day](cost-on-a-past-day.md) R5, roadmap Q8). Unchanged by [outside-date-booking](outside-date-booking.md) (accepted 2026-11-30): the original can be booked on its outside date, and its Reversal still takes the platform time (its R37). |
| R7 | **The place of the original.** The order is that of the walks (ledger-check R4): `bookedAt`, then the internal Transaction id. A leg or a step **after the original** is one that falls later in this order. |

### 4.2 The holding check

| ID | Rule |
| --- | --- |
| R8 | **What is walked.** For each holding the original has a security leg on: the holding walk (ledger-check R3–R13) with the leg of the original left out, beside every reversed pair. It is the walk as it will stand once the Reversal is written. The legs are read under the Account lock, on both custody modes. |
| R9 | **A later stated quantity.** A reverse is refused when a `Split`, `Bonus` or `Scrip` leg that the walk counts falls after the original (R7) and was written after it (its Transaction has the higher id). Such a leg stores a change of quantity that was worked out from a total which counted the original (split R11, backdated-entries R14), and the change is a fact that nothing restates (roadmap W2). Without the original the holding would end at a quantity nobody stated. The way through is to reverse that later Transaction first, then this one, and to enter the later one again (example 4). An entitlement posting of a corporate action is such a leg (corporate-actions R26), and no person or flow reverses one, so a Transaction it counted stays. A `Split` that was written before the original did not count it and does not refuse its reverse. |
| R10 | **No fault without the pair.** A reverse is accepted only when the walk of R8 has no fault (ledger-check R11), wherever the fault is, and the plan of the holding is not `Unbalanced` (ledger-replay R10). A fault at a later leg means that the leg needs what the original brought (example 3). A fault that the walk already has with the original in it, and that the reverse does not remove, refuses the reverse too: such a holding has no cost to restate. A reverse that removes the fault is accepted, and is one way to repair a holding that the ledger check lists. |
| R11 | **The quantity of now stays a rule.** After the Reversal the quantity of the holding is `≥ 0`, and `> 0` for the reverse of a `Split`, `Bonus` or `Scrip` (holdings R15, split R14). With no fault the walk ends at the quantity of now, so only the second part adds to R10. On a Custodial account reserved quantity is not read by a reverse, as today. |
| R12 | **All or nothing.** A Transaction with a security leg on several holdings (an `OpeningHoldings`) is checked on each. One holding that fails refuses the whole reverse, and nothing is written (leg-accounts R12). |

### 4.3 The cash check

| ID | Rule |
| --- | --- |
| R13 | **Which reverse is checked.** A hand reverse on an External account, for each leg account on which the step of the original is above 0: the original added cash there, and its reverse takes it away. A `TransferIn`, a `Sell`, a hand `Dividend`, an `Interest` above 0, a cash `Opening`, and the to side of a transfer or a conversion. A reverse of a Transaction that took cash or moved none is never refused by the cash check: it lowers no balance. |
| R14 | **What is walked.** The cash of the Account in the order of R7, one step per Transaction, with every reversed pair left out (backdated-entries R6) and the original left out too. |
| R15 | **The check.** The balance after every step that falls after the original is `≥ 0`. Else 400, and nothing is written. A step before the original keeps its balance and is not read. A later step that was already below 0 refuses the reverse too: the reverse would lower it further. With no step after the original, the check is the balance of now (posting R11). |
| R16 | **Two Accounts.** A transfer and a conversion have a cash leg on two Accounts. Each Account has its own walk and is judged by its own leg: the Account that received is checked, the Account that gave is not. Both are External (custody-modes R8) and both are locked (leg-accounts R11). |
| R17 | **What stays.** The balance of now is `≥ 0` after every reverse (posting R9, R11). On a Custodial account the cash of a reverse is checked as today and no walk is read: the balance of now and available cash (withdrawals R36), by hand and by a flow. A Custodial account is read as booked (ledger-check R15), so a Reversal there is an event of its own day. An original that a flow booked on its outside date is reversed the same way ([outside-date-booking](outside-date-booking.md) R37). |

### 4.4 The ledger replay

| ID | Rule |
| --- | --- |
| R18 | **After every reverse with a security leg.** After the Reversal and its legs are written, the reverse runs a ledger replay of each holding the original has a security leg on (ledger-replay R15), in the same database transaction and under the Account lock it already holds. This holds on both custody modes, for a hand reverse and for a flow (roadmap Q12). The replay takes the place of the projection upsert of holdings R14 and writes the `Holdings` row last. |
| R19 | **Outcome.** `Unchanged`: the row is written from the sum of the legs and no record is written (backdated-entries R20). `Rebuilt`: each leg that differs is restated to the cost the walk gives it, the row is written, and one record is added (R20). A leg that differed before the reverse is restated with the others. `Fault` and `Unbalanced` do not occur after R10; a hand reverse whose plan is one of them is refused with 400 and nothing is written, and a flow decides before it posts (R24). |
| R20 | **The record** has the cause `Reversal` and the Reversal as its `CauseTransactionId` (backdated-entries R28). The person is the caller of a hand reverse; a record caused by a flow has no person. The figures are those of backdated-entries R29: `costBefore` is the sum of the legs as read, the Reversal included; `projectionBefore` is the row before the Reversal was written. |
| R21 | **Afterwards.** After an accepted reverse the ledger check of each of its holdings answers `Agrees` with `projectionAgrees` `true` (ledger-replay R14). After an accepted hand reverse on an External account the cash walk of each leg account has no step below 0 that it did not have before. |
| R22 | **Cost only (roadmap W6, W8).** A restated Transaction keeps its cash, its fee, its FX rate, its tax and its `bookedAt`. No stored result of the past is restated (ledger-replay R19). The Reversal raises `TransactionPosted` as today; the replay raises no event. |

### 4.5 A flow that reverses its own write: the broken trade

| ID | Rule |
| --- | --- |
| R23 | **A posted fill is reversed whatever was posted after it.** The flow of trade-settlement R29 posts the Reversal of the fill's Transaction and then runs the ledger replay of R18 in the report's database transaction, under the Account lock. Later fills, in-kind transfers, dividends and adjustments on the holding do not stop it. |
| R24 | **`LaterActivity`.** The hold reason of trade-settlement R30 keeps its name and its value and gets a narrower meaning: the reverse check of the holding fails. A later `Split` or `Bonus` counted the fill (R9), or the walk without the fill has a fault or the holding is unbalanced (R10). The flow decides it before anything is posted, from the legs read under the lock. Nothing is posted and the fill is `Broken` with outcome `NotApplied`. The reasons are tested in the order `AccountClosed`, `PeriodClosed`, `LaterActivity`, `InsufficientCash`: a fill booked in the closed period is held with `PeriodClosed` before the reverse check runs ([period-close](period-close.md) R22). Such a fill gets the reverse check when a TenantAdmin has it tried again after a reopening, and is then held with `LaterActivity` when the check fails ([broken-trade-retry](broken-trade-retry.md) R7, R9). |
| R25 | **Decided once.** A break is decided when its report is processed and is not tried again (trade-settlement R30), but a break held with `PeriodClosed`, which a TenantAdmin can have tried again after a reopening ([broken-trade-retry](broken-trade-retry.md) R4). A fill that ended `NotApplied` before this slice stays so, with the reason it has, until a TenantAdmin resolves it (trade-settlement R31). |
| R26 | **The cash of a break** is checked as that of a fill: a broken sell must leave the cash that stays reserved by [orders.md](orders.md) R36, else `InsufficientCash`. The portfolio trade lock and reserved quantity are not checked, as today (trade-settlement R29). |

### 4.6 Reads, existing data and refusals

| ID | Rule |
| --- | --- |
| R27 | **Response and idempotency.** A reverse still answers `201 { "id" }`. The item of the Reversal carries `ledgerReplay` when it caused a restatement, and each restated leg carries `restated` (backdated-entries R31). A replay of the same `Idempotency-Key` returns the original id and runs no check and no ledger replay again. A refused request stores no idempotency record. |
| R28 | **Ledger replay reads.** No field is added. `ranBy` is `null` on a record that a flow caused (R20). `cause` and `causeTransactionId` are as backdated-entries R30. |
| R29 | **Existing data.** No posted row is changed or removed by this slice, and there is no script. A holding whose walk has a fault stays listed by the ledger check; a reverse on it is refused unless it removes the fault (R10), where before the reverse of its latest security activity was accepted (backdated-entries R26). An Account whose cash is below 0 at a step stays listed. A Transaction that could not be reversed because of the order rule can be reversed from the day this slice is deployed. |
| R30 | **Refusals.** Every refusal of a hand reverse by this spec is a 400 with the message of the table below under the empty `errors` key, as the other refusals of reverse are (posting §8.2). No problem code. Nothing is written. A date in a message is the UTC date of the `bookedAt` of the step it names. When two rules refuse one reverse, which message the response carries is not fixed. The message of ledger-write-guards Decision 2 is no longer sent. |

Messages of R30:

| Rule | Case | Message |
| --- | --- | --- |
| R9 | A later `Split`, `Bonus` or `Scrip` counted the original | `A split, bonus or scrip booked on 2026-06-10 (UTC) set this holding to a stated quantity. Reverse it first, reverse this transaction, then enter it again.` |
| R10 | A fault that the reverse causes | `A later transaction on this holding, booked on 2026-05-10 (UTC), depends on this one. Reverse that transaction first.` |
| R10 | A fault that was there before and stays | `The history of this holding cannot be walked from 2026-06-01 (UTC). Enter the missing earlier transaction, or reverse the one booked then.` (as backdated-entries R35) |
| R10 | `Unbalanced` | `This holding cannot be rebuilt: a reversed transaction and its reversal do not cancel.` (as backdated-entries R35) |
| R11 | The quantity of now | `Holding quantity cannot become negative.` and `Holding quantity must stay greater than zero.` (as today) |
| R15 | A step after the original | `Reversing this transaction would leave the cash balance below zero on 2026-05-20 (UTC).` |
| R17 | The balance of now | `Cash balance cannot become negative.` (as today) |

Policies: none added. `transactions.create` covers the reverse route, as today.

---

## 5. Domain

The walks are in `src/Domain/Ledger`. No aggregate is added. The names of new members are working names; the landing notes fix them.

| Type | Kind | Change |
| --- | --- | --- |
| `HoldingReverse` | Static (new) | `Check(legs, transactionId)` → `HoldingReverseCheck`. It takes every security leg of one holding (the input of `HoldingWalk.Walk`) and the internal id of the Transaction to reverse, which must have a walked leg among them. R8–R10. It reads no clock and no store |
| `HoldingReverseCheck` | Value (new) | `LaterStatedQuantity`: the first walked `Split`, `Bonus` or `Scrip` leg that falls after the original and has the higher Transaction id, or none (R9). `Fault`: the fault of the walk with the leg of the original left out, or none (R10). `FaultAlready`: whether the walk with the leg in has the same fault, for the message (R30). `Balanced`: whether the legs left out sum to 0 in quantity and in cost (R10). `Allowed`: none of the three refuses |
| `CashWalkResult` | Value (existing) | New member `FirstBelowZeroAfter(bookedAt, transactionId)`: the first step that falls after that place whose balance is below 0, or none (R15). The caller walks the legs with the original left out (R14) |
| `Transaction` | Aggregate (existing) | `Reverse` loses the parameter `hasLaterSecurityActivity` and the refusal that went with it. It keeps the tests of the cash and the quantity of now (R11, R17) |
| `FillBreakHoldReason` | Enum (existing) | No value changes. `LaterActivity = 1` now means that the reverse check fails (R24) |
| `HoldingWalk`, `CashWalk`, `HoldingRebuild`, `AverageCost` | Existing | No change. `HoldingReverse.Check` calls `HoldingWalk.Walk` |
| `LedgerReplay`, `LedgerReplayCause` | Existing | No change. `Record` already takes a `Reversal` with no person (backdated-entries, landing notes) |

```text
reverse check of one Transaction
  per holding of the original                                                   (R8)
    stated      a walked Split, Bonus or Scrip after it, written after it       (R9)
    fault       the walk with its leg left out has a fault                      (R10)
    unbalanced  the legs left out do not sum to 0                               (R10)
  per leg account, hand reverse on an External account                          (R13)
    cash        walk without reversed pairs and without the original;           (R14)
                when its step > 0: no balance < 0 after its place               (R15)

after the Reversal is written, per holding                                      (R18)
  plan          HoldingRebuild.Plan over every leg, the pair included
  no leg differs    the row from the legs; no record                            (R19)
  a leg differs     restate; the row; the record with cause Reversal            (R19, R20)
```

Invariants:

- A reverse that passes R9 and R10 gives a holding walk with no fault, and a plan that is `Unchanged` or `Rebuilt`.
- A plan made from the legs after an accepted reverse and its restatements is `Unchanged`.
- The check of a Transaction whose leg is the last one walked on a holding with no fault finds no fault: the walk without it is the walk before it.
- A cash walk without an original whose step was `≤ 0` has no step below 0 that it did not have with it.
- `HoldingReverse.Check` and `FirstBelowZeroAfter` change no input.

Domain events: none added.

[domain-model.md](../domain-model.md) §8.6, §8.16 and §8.25 got these changes when this spec was accepted (§12).

---

## 6. Database

No script. No table, column, constraint or index changes.

- `LedgerReplays` already allows a record with cause `Reversal` and no person: `CK_LedgerReplays_RanBy` asks for a person only for the causes `Repair` and `Entry` (script `0065`, written with this slice in mind).
- The hold reason of a fill keeps its stored values.
- The reverse check reads `TransactionSecurityLegs` and `TransactionCashLegs` with their `Transactions`, for one holding or one Account, as the entry check does. No index is added for it.

[database-design.md](../database-design.md) does not change.

---

## 7. Application use cases

The names of new helpers are working names; the landing notes fix them.

| Kind | Name | Change |
| --- | --- | --- |
| Command | `ReverseTransaction` | The query for a later live security leg goes. Under the locks and after the checks of today: for each holding of the original, `HoldingReverse.Check` from the legs read through `HoldingPositions`, and the 400s of R9 and R10; on an External account, the cash check of R13–R15 for each leg account. After the save, the ledger replay of R18 on both custody modes, in place of `HoldingProjection.SyncAsync`; a plan that is `Fault` or `Unbalanced` is a 400, and the row is no longer written from the legs in that case |
| Service | `PostOrderFills` (existing, `Application/Broker`) | `BreakAsync`: the hold reason `LaterActivity` comes from `HoldingReverse.Check` (R24), not from a query for a later leg. After the Reversal is saved, `LedgerReplays.ReplayHoldingAsync` with the cause `Reversal`, no person and the Reversal, in place of `HoldingProjection.SyncAsync`. The rows it writes carry the worker's system name, as the Reversal does |
| Static | `ReverseCashCheck` (new, `Application/Transactions`) | R13–R15 for one Account and one original: reads the cash legs of the Account with reversed pairs and the original left out, calls `CashWalk.Walk` and `FirstBelowZeroAfter`, and throws the 400 of R30 |
| Service | `LedgerReplays` (existing) | No change of rule. It is now called for a Custodial holding inside a reverse, and with no person by a flow |
| Query | `GetLedgerReplays`, `GetLedgerReplayById` | No change. `ranBy` is already `null` for a record with no person |
| Query | `GetTransactions`, `GetTransactionById` | No change. `ledgerReplay` and `restated` already read every record |

Where each rule lives:

| Rule | Where |
| --- | --- |
| A later stated quantity, the fault without the pair, the balance of the legs left out (R8–R10) | `HoldingReverse.Check` |
| The first step below 0 after a place (R15) | `CashWalkResult.FirstBelowZeroAfter` |
| The cash and the quantity of now (R11, R17) | `Transaction.Reverse`, as today |
| Which reverse is checked for cash, the reading of cash, the messages (R13, R14, R30) | `ReverseCashCheck` and the handler |
| The replay with its cause, the record (R18–R20) | `LedgerReplays` |
| A flow decides before it posts (R24) | `PostOrderFills.BreakAsync` |
| Who may reverse (R3) | `CustodyRules.AllowsHandReverse` and the handler, unchanged |

A refused hand reverse stores no idempotency record: every check throws inside the command's database transaction.

---

## 8. API

No route is added. Rules of this spec on existing routes:

| Method | Route | Rule from this spec |
| --- | --- | --- |
| POST | `/transactions/{id}/reverse` | The order rule goes (R4). The reverse check (R8–R16) and the ledger replay on both custody modes (R18) |
| GET | `/transactions`, `/transactions/{id}` | No new field. A Reversal of an older Transaction can now carry `ledgerReplay` (R27) |
| GET | `/ledger-replays`, `/ledger-replays/{id}` | `ranBy` is `null` on a record that a flow caused (R28) |
| GET | `/orders/{id}` and the other reads of a fill | No new field. `LaterActivity` has the meaning of R24 |

### 8.1 Bodies

The reverse takes no body. The reverse of A2 in example 2 answers `201 { "id": "<X1 publicId>" }`. The item of the Reversal then carries (other fields as posting §8.1):

```json
{
  "id": "<X1 publicId>",
  "type": "Reversal",
  "originalTransactionId": "<A2 publicId>",
  "security": [
    { "accountId": "<G2 publicId>", "customerId": "<customer publicId>", "instrumentId": "<KKK publicId>", "quantity": -100, "cost": -1000.00, "costCurrency": "USD", "restated": null }
  ],
  "ledgerReplay": { "restatedLegs": 2 }
}
```

`GET /ledger-replays/{id}`, the record of example 6, which a flow caused:

```json
{
  "id": "<ledger replay publicId>",
  "tenantId": "<tenant publicId>",
  "account": { "id": "<C1 publicId>", "name": "C1", "customerId": "<customer publicId>", "custodyMode": "Custodial", "currency": "USD" },
  "instrument": { "id": "<NNN.SIM publicId>", "symbol": "NNN.SIM", "name": "November Ltd", "quoteCurrency": "USD" },
  "cause": "Reversal",
  "causeTransactionId": "<Reversal publicId>",
  "replayedAt": "2026-08-06T02:10:00Z",
  "ranBy": null,
  "quantity": 50,
  "costCurrency": "USD",
  "costBefore": 1250.00,
  "costAfter": 1000.00,
  "projectionBefore": { "quantity": 150, "cost": 2250.00 },
  "restatedLegs": 1,
  "legs": [
    { "transactionId": "<F3 publicId>", "bookedAt": "2026-08-05T01:00:00Z", "type": "Sell", "quantity": -50, "costBefore": -750.00, "costAfter": -1000.00 }
  ]
}
```

A refused reverse, the first row of example 3, answers 400 with one message under the empty `errors` key, in the body every refusal of reverse has today: `A later transaction on this holding, booked on 2026-05-10 (UTC), depends on this one. Reverse that transaction first.`

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`, no problem `code`), with the messages of R30 under the empty `errors` key.

| Case | Response |
| --- | --- |
| A reverse of a Transaction that a later `Split`, `Bonus` or `Scrip` of its holding counted | 400 |
| A reverse that leaves the walk of a holding with a fault, or a holding that cannot be rebuilt | 400 |
| A hand reverse on an External account that leaves a cash step after the original below 0 | 400 |
| A reverse of a security Transaction that is not the latest security activity on its holding | No longer an error |

Cross-tenant or wrong-collection id → **404**, not 403, before any rule of this spec is evaluated.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

Page contract: [adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md). It got the change below when this spec was accepted (§12).

**Adviser Portal**

- No code changes. The transactions list and the Transaction page already show the sentence of a 400 on reverse, and the Reverse button already shows on every Transaction that is not reversed and is not a Reversal (D13). The server answers.
- D13 loses "A security transaction that is not the latest security activity on its holding → 400" and names the refusals of R30 in its place.
- `/transactions/:id` already shows "This reversal changed the cost of 2 later sales." on a Reversal with `ledgerReplay`, and "Cost restated. Posted as 520.00." on a restated leg (D114).
- The fills table of `/orders/:id` keeps the label "Later activity on this holding" for `LaterActivity` (D77).

**Customer Portal**

None.

### 9.1 Seeds and hosting

No change to `TestSeed`, the demo seed, AppHost or the VPS. Nothing runs at start-up, and no waiting break is tried again (R25).

---

## 10. Tests

| Project | Assert |
| --- | --- |
| Domain.UnitTests (`Ledger/HoldingReverseCheckTests`) | Example 1: no fault for P1. Example 3: `ReleaseFromNothing` at V3 for V2, with `FaultAlready` `false`; nothing for V4. Example 4: `LaterStatedQuantity` W2 for W1; none for W3 and for W2. The same for a `Bonus` and a `Scrip`. A split that is reversed is not counted. A split written before the original and booked after it is not counted. A holding that already has a fault: an original after the fault gives the same fault with `FaultAlready` `true`; the reverse of the leg that breaks the walk gives no fault. `Balanced` is `false` when a left-out pair does not cancel in cost, and in quantity. A Transaction with no walked leg among the legs is refused. The input is not changed |
| Domain.UnitTests (`Ledger/CashWalkTests`) | `FirstBelowZeroAfter` on the legs of example 3 without the original: the step of V4 for V3, the step of V2 for V1, none for V5. A step below 0 before the place is not answered. A step of the same instant with a lower id is before the place, one with a higher id after it. A step at exactly 0 is not below 0 |
| Domain.UnitTests (`Ledger/HoldingRebuildTests`, `LedgerExamples`) | The plans of examples 1, 2, 4 and 6 from their legs with the pair in place, with the restatements and the figures before and after. Example 1 with a cost of 100 on P2: legs that sum to 0 / −450 give `Rebuilt` with one restatement to −100 and 0 / 0 after. The reverse of A4 in example 2 gives `Unchanged` |
| Domain.UnitTests (`Entities/ReverseOrderTests`, `TransactionTests`) | `ReverseOrderTests` goes with the parameter. `Reverse` of a Transaction with a security leg builds the Reversal whatever came after it, and still refuses a quantity or a cash balance of now below 0 |
| Application.FunctionalTests (`Transactions/ReverseAnyOrderTests`, in place of `ReverseOrderTests`) | Example 1 through the API: the reverse of P1 → 201, P3 stores −2,000, no row, the record of §1.1, and a `StockIn` of 10 at a cost of 100 then reads 10 / 100. Example 1 with a cost of 100 on P2. Example 2: both reverses, the item of §8.1, and no record for A4. Example 3: the reverse of V2 → 400 with the message and its date, with no Transaction, no idempotency record and the row as before; the reverse of V4 → 201 with no record. Example 4: W1 → 400 with the date of the split; W3; W2 and then W1. An `OpeningHoldings` with two Instruments, one of which fails the check → 400 and nothing written for either. The same Instrument on another Account is not read. Reversed newest first still works and writes no record. Nothing else changes: every cash leg, every quantity, the `rowVersion` of each restated Transaction's header, the outbox. A replay of the `Idempotency-Key` returns the id and adds no record. The ledger check then answers `agrees` `true` |
| Application.FunctionalTests (`Transactions/ReverseCashCheckTests`) | Example 3: the reverses of V3 and V1 → 400 with the message and its date; the reverse of V5 → 201. Example 5: the reverse of Y1 → 400, the `TransferIn` of 2,500 → 201, the reverse of Y1 → 201, and the ledger check does not list the Account. A reverse of a `TransferOut` and of a `Buy` is never refused by the cash check. A later step that was already below 0 (rows inserted directly) refuses a reverse that takes cash. A transfer and a conversion between two External accounts: the Account that received is checked, the other is not. A transfer between two Custodial accounts is reversed by the balance of now only |
| Application.FunctionalTests (`Transactions/BackdatedReverseTests`) | Changed: a reverse on a holding whose walk still has a fault → 400 with the "cannot be walked" message, and nothing is written. New: a reverse that removes the fault → 201, and the ledger check no longer lists the holding. Example 6 of backdated-entries is unchanged |
| Application.FunctionalTests (`Transactions/AdjustmentReverseTests`, `Custody/`) | A hand `Buy` on a Custodial account (source `Manual`) with a later sell fill on its holding is reversed: the fill's leg is restated and the record has cause `Reversal` and the caller. A later adjustment on the holding no longer refuses the reverse by being later: the reverse is refused when the walk without the `Buy` has a fault (an adjustment that adds cost to a holding of nothing), with the message of R10, and accepted otherwise. A source other than `Manual` is still refused |
| Application.FunctionalTests (`TradeSettlements/BrokenTradeDecisionTests`) | Example 6: the break of F1 → `Reversed`, F3 stores −1,000, the row reads 50 / 1,000, the record of §8.1 with `ranBy` `null`, and the item of the Reversal has `ledgerReplay`. With F3 selling 150 → `NotApplied` with `LaterActivity`, nothing is posted, and a second run posts nothing. A fill with a later entitlement posting on its holding → `NotApplied` with `LaterActivity`. A broken sell with later fills is reversed and restates them. `AccountClosed` and `InsufficientCash` are unchanged. A fill that ended `NotApplied` before is not tried again |
| Application.FunctionalTests (`LedgerReplays/GetLedgerReplaysTests`) | `ranBy` is `null` on the list and on the item for a record that a flow caused |

The cross-tenant cases of the routes do not change: another tenant's Transaction id is 404 before any rule of this spec, and the existing isolation tests of `Transactions/` prove it.

The partitions of this slice are `Transactions`, `Broker`, `TradeSettlements`, `Orders`, `LedgerReplays` and `LedgerChecks` on Application.FunctionalTests. It adds no script and changes nothing under `src/Infrastructure/`.

**Tests that pin the order rule.** Some tests assert a refusal that this slice removes or changes: four of the eight cases of the functional `Transactions/ReverseOrderTests` (an older `StockIn`, an older `Buy`, an `OpeningHoldings` and a `Split` with later activity), the Domain tests of `Entities/ReverseOrderTests`, and one case each of `Transactions/AdjustmentReverseTests` (the order message), `Transactions/BackdatedReverseTests` (a reverse on a holding that keeps its fault) and `TradeSettlements/BrokenTradeDecisionTests` (a fill with later activity). They are rewritten in the red commit of the behaviour that changes them (§13), not before it: each new assertion fails on the old rule.

---

## 11. Locked in this spec

No new ADR. [ADR 0022](../adr/0022-derived-cost-restated-in-place.md) names this case in its context ("a Transaction that is not the latest security activity on its holding is taken out by a Reversal") and already says that a ledger replay runs in the same database transaction as its cause (rule 7). Its context and links were brought up to date with this spec (§12); its decision stands as written.

| Item | Lock |
| --- | --- |
| Covered | Every reverse of a Transaction with a security leg, by hand or by a flow, on both custody modes; and the cash of a hand reverse on an External account |
| Order rule | Gone. ledger-write-guards Decision 1 is replaced |
| Who | Unchanged (roadmap Q6). A reverse and a new entry stay two requests (Q7) |
| Reversal | Booked at the platform time, never in the past |
| Holding check | The walk with the leg of the original left out has no fault; the holding is balanced; no `Split`, `Bonus` or `Scrip` after the original counted it |
| Cash check | A hand reverse on an External account that takes cash: the walk without reversed pairs and without the original has no balance below 0 after the place of the original |
| Ledger replay | After every reverse with a security leg, in its database transaction, in place of the projection upsert; a record only when a leg is restated, with the cause `Reversal` and the Reversal |
| Broken trade | Reversed whatever was posted after it. `LaterActivity` means that the reverse check fails. Decided once |
| Script, routes, permissions, problem codes, events, ports, jobs, settings | None |

### Points confirmed

Confirmed on 2026-11-29, every one as recommended. Each point states the choice, written into the rules above, and the alternative that was not taken.

1. **The order rule goes on both custody modes, for a hand reverse and for a flow** (R2, R4). Recommended: roadmap Q12 says one engine for both modes and that a Custodial account restates only after LR4, and the roadmap names the broken trade. Alternative: External accounts only, with the broken trade left as it is.
2. **A Reversal keeps the server's time** (R6). This answers the open point of roadmap LR4. Recommended: a Reversal booked in the past would be a write in the past on a Custodial account, which roadmap Q11 keeps closed and every stored result relies on (roadmap W8); roadmap Q8 already decided how a pair is read on a past day, on the premise that the two have different dates; and neither walk needs it, because both leave the pair out. Alternative: on an External account book a hand Reversal at the instant of its original, so that no day as booked ever shows the mistake. It would reopen Q8, make a reverse change every past day between the two dates, and give the two custody modes different Reversals.
3. **A reverse is refused when the walk without the pair has a fault, wherever the fault is** (R10). This is the rule of roadmap LR4, and it changes backdated-entries R26, which let the reverse of the latest security activity stand on a holding with a fault. Recommended: once any Transaction can be reversed, "the reverse cannot make a new fault" no longer holds; a holding with a fault has no cost, so nothing can be restated; and it gives one result, "after an accepted reverse the holding agrees" (R21), as backdated-entries point 4 gives for an entry. The holdings with a fault are a fixed set of rows from before backdated-entries, and each has a way out: an earlier entry that adds, or the reverse of the leg that breaks the walk. Alternative: refuse only a fault that the reverse causes, and let a reverse stand on a holding with an older fault, with no replay.
4. **A Transaction that a later `Split`, `Bonus` or `Scrip` counted cannot be reversed** (R9). This is backdated-entries R16 for a reverse, and it keeps what corporate-actions R31 asks for: a changed share basis blocks the reverse of an earlier trade. Recommended: the stored change is a fact, and the holding would end at a quantity nobody stated. The test on the order of writing keeps one case open that is allowed today: a row from before backdated-entries that was dated before a split and written after it. Alternatives: accept the reverse and keep the change as stored; or store a ratio on a split and restate its change, which makes a quantity a derived figure and reopens ADR 0022.
5. **A hand reverse on an External account that takes cash is checked along the cash walk** (R13–R15). The roadmap does not name it; backdated-entries passed it on ("Found while writing" and "Still open"). Recommended: it is the entry check for a reverse, with the same reading of cash and the same limit to what takes cash. With it, an External account that is written through the routes never comes to be listed by the ledger check, for cash or for a holding. It is stricter than today for one case: a deposit that was spent and earned back can no longer be reversed until its correction is entered (example 5). Alternative: keep the balance of now as the only cash test, and let the ledger check list such an Account.
6. **The cash of a reverse on a Custodial account stays the balance of now** (R17). Recommended: a Custodial account is read as booked (ledger-check R15, point 5 there), a Reversal there is an event of its own day, and a flow reverses a deposit that was spent and earned back by design (bank-returns). Alternative: the cash walk on both custody modes, which would refuse a recall.
7. **Every reverse with a security leg ends with a ledger replay, on a Custodial account too** (R18). This changes backdated-entries R27. Recommended: it is what makes the order rule unnecessary, and roadmap Q12 expects it. Alternative: none that keeps the cost right.
8. **`LaterActivity` keeps its name and its stored value, with a narrower meaning** (R24). The roadmap says that a broken trade no longer ends as `LaterActivity`. Recommended: that holds for every break whose holding can be walked without the fill. The cases left are still later activity on the holding that stands in the way (a sale that needed the shares, a split that counted them), the portal label still fits, and no stored row or enum changes. Alternative: a new value such as `HoldingNeedsFill`, with a new label, while old rows keep `LaterActivity`.
9. **A break that already ended `NotApplied` is not tried again** (R25). Recommended: trade-settlement R30 decides once, a person may already have adjusted the account, and a second attempt after an adjustment would take the shares or the cash away twice. Alternative: a one-time retry of the waiting breaks with `LaterActivity`, or a "try again" action for a TenantAdmin.
10. **A record that a flow caused has no person** (R20, R28). Recommended: script `0065` left room for it, the Reversal names the flow through its source, and `ranBy` is already nullable in the read. Alternative: a system user as the person.
11. **The refusals are ordinary 400s with a sentence that names a UTC date** (R30). Recommended: every refusal of reverse is one today, backdated-entries point 14 chose the same for an entry, and the pages already show the sentence. Alternative: a problem `code` with the step as fields.
12. **No `reversible` field and no portal change** (§9). Recommended: whether a reverse is allowed now needs a walk of each holding and of the cash, per Transaction, which a list cannot afford; the server answers with a sentence that says what to do. Alternative: `reversible` on `GET /transactions/{id}` only, worked out on read.
13. **The glossary keeps "Latest security activity" as a term that names no rule, and gains "Reverse check"** (§12). Recommended: accepted docs and the history of the fix still use the old term, so its row stays and says that the rule was replaced. Alternative: delete the row.
14. **No script and no domain event** (§6, R22). Recommended: the record is the trace, and nothing subscribes to a change of cost (ledger-replay point 15).

### Found while writing

- **Taking a sale out often restates nothing.** A sale at the average leaves the average as it was, so the releases after it keep their cost unless a purchase falls between and the rounding differs (example 2). Taking a purchase out restates every later release.
- **The quantity of now adds nothing for most types.** With no fault the walk ends at the quantity of now, so R11 only adds "above 0" for the reverse of a `Split`, `Bonus` or `Scrip`. The tests of now stay in `Transaction.Reverse`, where the seeds and the flows meet them.
- **Reserved quantity is not read by a reverse.** A hand reverse of an old `Buy` on a Custodial account can take the holding below what open sell orders and transfers out have reserved (orders R40 names a sell order and an adjustment only). This was so before this slice, for the latest security activity, and is not changed here.
- **Income paid on shares that are taken back stays paid.** A dividend, cash or reinvested, that was paid on a holding stays as posted when an earlier purchase on the holding is reversed or its fill is broken: a stored result of the past is not restated (roadmap W8). Before this slice a reinvested dividend blocked the reverse, because it put a leg on the holding, and a cash dividend did not.
- **A reverse can now reach far back.** The tax year read leaves a reversed pair out (tax-year-events R7), so the reverse of an old Transaction changes the tax year it was booked in. This was already so for the latest security activity. A reported tax year can change until a period close (roadmap Q10, fif-roadmap Q15); a stored report execution keeps its file. Since [period-close](period-close.md) (accepted 2026-11-30) no Transaction booked in the closed period is reversed by hand.
- **A valuation of a past day still reads as booked.** A day between a Transaction and its Reversal shows the original, and with any Transaction reversible that span can be long (account-valuation R5, roadmap Q8).
- **A split entered late, before backdated-entries, counted legs dated after it.** Its change was the new total less the quantity of now. R9 tests the order of the walk and the order of writing, so the reverse of a leg that was written before such a split and dated after it is not refused by R9, and the holding then ends at a quantity the split did not state. Such rows are a fixed set, and the ledger check does not list them: a quantity that nobody stated is not a fault.
- **The Reverse button shows on a Transaction that will be refused.** It did before, for the order rule. The sentence of the 400 now says which date stands in the way.
- **ADR 0022 says "this is refused today".** The second case of its context names the order rule as a refusal of today. The ADR was written on 2026-11-29 for this roadmap and is edited in place while the roadmap is worked through, so the sentence changed with this spec (§12). No decision of the ADR changed.
- **Each reverse reads the legs of each of its holdings once for the check and once for the replay**, and a hand reverse that takes cash on an External account reads the cash legs of its Account. That is the cost backdated-entries accepted for an entry.
- **A fault has a second way out.** ledger-replay ("Found while writing") said that a person can reverse the entry that breaks a walk only while it is the latest security activity. From this slice on that entry can be reversed in any position, when no other fault is left (R10).

Still open, not this slice:

- Cost on a past day: [cost-on-a-past-day](cost-on-a-past-day.md) (LR5, accepted 2026-11-30)
- Period close, which would bound how far back a reverse reaches (roadmap Q10): LR6. Closed by [period-close](period-close.md) (accepted 2026-11-30)
- One command for "cancel and rebook", when a portal page needs it (roadmap Q7)
- A `reversible` field, if the sentence of the 400 proves not enough
- A flow that reverses an in-kind transfer or an entitlement posting
- A ratio on a hand `Split`, if R9 here and backdated-entries R16 prove too strict
- Reserved quantity on a hand reverse on a Custodial account

---

## 12. Changes to other docs

Made when this spec was accepted (2026-11-29). Each doc was changed in place.

| Doc | Change |
| --- | --- |
| [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) | §5 LR4: the spec line. §7: Q6 and Q7 are written as rules here, and the `bookedAt` of a Reversal is answered. §1.3: the third bullet is closed. §2: "Reversal". §8 row 4: accepted. §9: the docs this spec changed |
| [adr/0022](../adr/0022-derived-cost-restated-in-place.md) | Context, the second case: a Transaction that is not the latest security activity is taken out by a Reversal, which this spec allows and follows with a ledger replay. Consequences: LR4 is built. Links: this spec. No rule of the decision changes |
| [fixes/ledger-write-guards.md](../fixes/ledger-write-guards.md) | Decision 1: replaced by this spec; its row stays. Decision 2: the message is no longer sent. Decision 3: the place of the check is that of R1 here. "Client pages": the Reverse sentence. Out of scope, "Rebuilding a holding's cost": the reverse it refused is now accepted |
| [posting.md](posting.md) | R11: the order rule goes; the reverse check; a ledger replay after every reverse with a security leg, on both custody modes; on an External account the cash of a hand reverse is checked after the place of the original. History row |
| [holdings.md](holdings.md), [buy-sell.md](buy-sell.md), [split.md](split.md) | R15, R16 and R14: the sentence "only the latest security activity on a holding can be reversed" is replaced by the reverse check; the ledger replay follows on both custody modes. buy-sell R16 and holdings R15: a fill, an in-kind transfer, an entitlement posting and a reinvested dividend no longer block a reverse by being later. History rows |
| [backdated-entries.md](backdated-entries.md) | R25: the order rule is gone, and the replay runs on both custody modes. R26: a reverse whose plan is `Fault` or `Unbalanced` is refused. R27: the cash of a hand reverse on an External account is checked along the walk; a reverse on a Custodial account causes a ledger replay. Example 6: T5 need not be the latest. §2 Out, "Found while writing" (a reverse of a deposit) and "Still open": closed by this spec |
| [ledger-replay.md](ledger-replay.md) | Summary: the last row. R15, R32: every reverse with a security leg calls it, by hand or by a flow, on both custody modes. R20, R26: a `Reversal` record of a flow has no person. R37: `ranBy` can be `null`. "Found while writing" (a fault has no repair) and "Still open" |
| [ledger-check.md](ledger-check.md) | R21, R23: a reverse on either custody mode ends with a ledger replay, so a holding does not come to differ by one. §5: the invariant on reversed Transactions. §11 "Still open" |
| [trade-settlement.md](trade-settlement.md) | R29: a ledger replay of the holding follows the Reversal. R30: the meaning of `LaterActivity`. §5: the invariant "only while the fill's Transaction is the latest security activity". §11: the row "Broken trade". History row |
| [orders.md](orders.md) | R37: a fill no longer blocks the hand reverse of an earlier trade by being later. R48: a `Buy` or `Sell` typed before can be reversed by hand when the reverse check holds. History row |
| [corporate-actions.md](corporate-actions.md) | R31: an entitlement posting refuses the reverse of a Transaction it counted, by R9 here. History row |
| [adjustments.md](adjustments.md) | "Why now": a hand entry that is not the latest security activity is no longer an example of what cannot be reversed |
| [transaction-source.md](transaction-source.md), [custody-modes.md](custody-modes.md) | None. R13 and the matrix row "Reversal" are cited and unchanged |
| [adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md) | D13: the refusals of a reverse. History row |
| [api-design.md](../api-design.md) | §4: a row for the refusals of the reverse check. §7.7: the reverse row of the custody table and the note on reverse. §7.19: `ranBy` can be `null`. Change log |
| [domain-model.md](../domain-model.md) | §8.6: the invariant on the latest security activity is replaced by the reverse check; `Reverse` loses its parameter. §8.16: the meaning of `LaterActivity`. §8.25: `HoldingReverse.Check`, `HoldingReverseCheck`, `FirstBelowZeroAfter`, and the invariant on reversed Transactions. Change log |
| [glossary.md](../glossary.md) | "Reverse check" becomes accepted. "Latest security activity": names no rule since this spec. "Reversal": the sentence on the latest security activity. "Broken trade": reversed whatever was posted after it, unless the reverse check fails. "Ledger replay": every reverse with a security leg ends with one; the sentence "until it exists the ledger avoids needing it" loses its second case |
| [features/README.md](README.md), [future-plans.md](../future-plans.md) §9, [README.md](../README.md) | Status: LR4 accepted, not landed. The row of trade-settlement in the features index |
| [custodial-roadmap.md](../roadmaps/custodial-roadmap.md) | Step 11b: the broken trade is reversed whatever was posted after it |

---

## 13. Suggested commits

Removed when the slice landed (2026-11-29). The commits are in git.

---

## 14. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/reverse-in-any-order.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-01 | [broken-trade-retry.md](broken-trade-retry.md) | R24: a fill that leaves `PeriodClosed` by a try gets the reverse check then. R25: decided once, but a `PeriodClosed` break |
| 2027-01-02 | [orders.md](orders.md) | R26: what stays reserved on a fund account |
