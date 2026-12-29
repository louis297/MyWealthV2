---
title: "ADR 0022: Derived cost is restated in place"
status: accepted
language: en
date: 2026-11-29
updated: 2026-12-29
related:
  - ../roadmaps/ledger-replay-roadmap.md
  - ../features/ledger-replay.md
  - ../features/ledger-check.md
  - ../features/backdated-entries.md
  - ../features/reverse-in-any-order.md
  - ../features/posting.md
  - ../features/holdings.md
  - ../features/buy-sell.md
  - ../fixes/ledger-write-guards.md
  - ../domain-model.md
  - 0011-ledger-cash-holdings-reversal.md
  - 0020-account-custody-mode.md
  - ../features/period-close.md
  - ../features/fund-pricing-errors.md
  - ../features/fund-limits.md
---

# ADR 0022: Derived cost is restated in place

Status: accepted (2026-11-29), together with its first slice, [features/ledger-replay.md](../features/ledger-replay.md). It amends [ADR 0011](0011-ledger-cash-holdings-reversal.md) decision 3, and 0011 carries the amendment.

Decision Q3 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) (step 2, item LR2). It writes principles W2 to W9 and decisions Q3, Q4 and Q12 of that note as one decision. Roadmap items LR3 and LR4 build on it.

## Context

A posted row is not updated or deleted. The one exception is the single write of `ReversedByTransactionId` on the original when a Reversal is created ([ADR 0011](0011-ledger-cash-holdings-reversal.md) decision 3, [posting](../features/posting.md) R10). Every ledger spec leans on that rule.

One stored figure does not fit it. The cost that a `Sell` or a `StockOut` releases is not a fact of that Transaction. A sale does not say what the shares cost; the history before it does. The figure is worked out by the average-cost rule from the `Holdings` row at the moment of writing and stored on the security leg ([buy-sell](../features/buy-sell.md) R15). The `Holdings` cost is the sum of the cost of the legs ([holdings](../features/holdings.md) R14).

So the figure follows the order of writing. The cost of a holding should follow the order of the dates (`bookedAt`, then the internal Transaction id; roadmap Q1). The two orders differ in three cases:

- On an External account the caller sets `bookedAt`, and an entry can be dated before activity that is already posted.
- A Transaction that is not the latest security activity on its holding is taken out by a Reversal. This was refused when this ADR was written ([ledger-write-guards](../fixes/ledger-write-guards.md) Decision 1), and holdings damaged before that guard carried a wrong cost. Since [reverse-in-any-order](../features/reverse-in-any-order.md) (accepted 2026-11-29) such a reverse is accepted and ends with a ledger replay.
- Two hosts write to a Custodial account, each with its own clock ([ledger-check](../features/ledger-check.md), "Found while writing").

The holding walk already gives the cost each releasing leg should carry in the order of the dates, and the ledger check lists the holdings whose stored cost differs ([ledger-check](../features/ledger-check.md), landed 2026-11-29). It writes nothing. To make the stored cost right, the stored figure must change, move, or be corrected by a new entry. The choice must be made once, before the first write (LR2), because backdated entries (LR3) and reverse in any order (LR4) depend on the same answer.

## Decision

The cost of a releasing leg is a derived figure. A ledger replay restates it in place, on the posted leg, and records every restatement. This is the second named exception to "a posted row is not updated".

### Facts and derived figures

1. **Facts (roadmap W2).** The quantity of every security leg, the cost of a fact leg, every cash leg, the header of a Transaction and every detail row are facts. Nothing restates a fact. A correction of a fact is a Reversal and a new entry, as today.
2. **Derived figures.** The cost of a releasing leg (the security leg of a `Sell` or a `StockOut`, [ledger-check](../features/ledger-check.md) R6) and the `Holdings` row are derived from the facts before them in the order of the dates.

### The exception

3. **What may change.** The cost of a releasing leg whose Transaction has not been reversed may be updated. Nothing else on that leg, on any other leg, on the header or on a detail row changes. A leg of a reversed Transaction and a leg of a Reversal are never restated: the two stay exact opposites.
4. **Only a ledger replay restates.** The new cost is the cost the holding walk says the leg should carry. No route, script or person sets the cost of a posted leg. The walk is one Domain function with no I/O (roadmap W4), accepted before any leg was changed (roadmap Q13).
5. **The first exception stays as it is.** The single write of `ReversedByTransactionId` is unchanged.

### How a ledger replay writes

6. **One holding (roadmap W3).** A ledger replay covers one `(Account, Instrument)` and never crosses Accounts.
7. **With its cause (roadmap W5).** It runs in the same database transaction as what caused it, under the Account lock. The projection is never out of step with the legs.
8. **Cost only (roadmap W6).** A later Transaction keeps its cash, its fee, its FX rate and its tax as posted.
9. **The sum still holds (roadmap W7).** After a ledger replay the cost of the `Holdings` row equals the cost of the walk and the sum of the cost of the legs. Every reader and test that uses the sum keeps working.
10. **A fault is not restated.** A holding whose walk has a fault is reported and left as it is. The walk has no cost to store.
11. **Both custody modes (roadmap Q12).** One function and one rule for External and Custodial accounts.

### The record

12. **Every restatement is recorded (roadmap W9, Q4).** One row per ledger replay with its cause, and one row per changed leg with the cost before and after. The rows are written in the same database transaction as the change and are never updated or deleted.
13. **The posted figure is never lost.** The first record of a leg holds the cost it was posted with. The cost of a leg at any earlier time can be read from its records.

### What is not restated

14. **A stored result of the past (roadmap W8).** A stored valuation, an interest accrual, an entitlement and a stored report execution stay as written. A later figure that copies the cost of a releasing leg must say in its own spec what a restatement does to it. Pointer added 2026-12-27: a unit price of a managed fund that was wrong is not restated either; a pricing error records the correct price beside it and compensates ([fund-pricing-errors](../features/fund-pricing-errors.md) R9, R11, R17). Pointer added 2026-12-29: a fund limit check of a managed fund, with what it measured and the breaches it opened and ended, stays as written ([fund-limits](../features/fund-limits.md) R8).

The Feature Spec of each slice holds the tables, the routes and the checks. This ADR holds only what must not be decided again.

## Alternatives considered

| Option | Why not |
| --- | --- |
| Move the released cost into its own table, so that a leg holds only facts | Every writer and reader of leg cost changes: the projection and its nine callers, `Reverse`, the Transaction reads, the ledger check and the tests that use the sum. The sum of the legs would stop being the cost of the holding. A changed row in the new table would still be an update of a stored figure, so the question comes back in another table |
| Never restate. Post a cost-only correction Transaction in the present | The past stays wrong: the leg of the old sale keeps a figure nobody stands behind. Each backdated entry adds Transactions that every walk must leave out. It needs a new `TransactionType` with no cash and no quantity. Cost on a past day (LR5) could not be read from the legs |
| Do not store a derived cost. Walk the legs on every read | The `Holdings` row is read by valuations, reports, net worth and every release at posting. Each reader would walk. The projection as a sum of the legs (holdings R14) would go |
| Keep versions of a leg: insert a new leg and mark the old one as replaced | Every query over the legs would need a "current" filter, and the plain sums of quantity and cost would break |
| Restate in place with no record | A changed figure with no trace is not acceptable in a ledger (roadmap W9) |
| Leave the cost as it was written | Holdings damaged before the reversal guard stay wrong for ever, and LR3 and LR4 cannot be built |

## Consequences

- "A posted row is not updated" now has two named exceptions. A reader of a releasing leg must know that its cost can change. A reader of any other figure can rely on the rule as before.
- The record tables are part of the ledger. An audit of a cost reads the legs and the records together.
- A restated leg gets a new `LastModified`, `LastModifiedBy` and `RowVersion`. The header of its Transaction does not change.
- A figure that was copied out before a restatement (a stored report file) can differ from the ledger after it. That is accepted (rule 14).
- The gain of a sale becomes a read: proceeds less the released cost of the leg. It can change when a later ledger replay restates the leg. Period close (roadmap LR6) is what would bound that. [period-close](../features/period-close.md) R26 (accepted 2026-11-30) says how far: a releasing leg booked in the closed period is restated only when its stored cost already differed from the walk, once, and does not differ again while the period stays closed.
- LR3 and LR4 call the same write inside the database transaction of the entry or the Reversal that causes it. Both have a spec: [backdated-entries](../features/backdated-entries.md) and [reverse-in-any-order](../features/reverse-in-any-order.md). LR5 reads the walk and needs no write.
- On a Custodial account a flow's Transaction booked on its outside date (LR7, [outside-date-booking](../features/outside-date-booking.md), accepted 2026-11-30) is one more cause: a fill or an in-kind transfer placed before a sale that is already booked restates that sale, in the database transaction of the flow, with a record of the cause `Entry` and no person. The order of writing and the order of the dates can then differ on a Custodial account too, and rule 9 keeps the `Holdings` row equal to the walk.
- No database trigger enforces either exception. The rule is held by the Domain, as posting R10 is today: one Domain member changes the cost of a posted leg.

## Links

- Feature specs: [features/ledger-replay.md](../features/ledger-replay.md) (first slice), [features/backdated-entries.md](../features/backdated-entries.md) and [features/reverse-in-any-order.md](../features/reverse-in-any-order.md) (the two writes that cause a ledger replay), [features/ledger-check.md](../features/ledger-check.md) (the walk), [features/posting.md](../features/posting.md) R10, [features/holdings.md](../features/holdings.md) R14, [features/buy-sell.md](../features/buy-sell.md) R15
- Related ADRs: [0011](0011-ledger-cash-holdings-reversal.md) (decision 3, which this ADR amends), [0020](0020-account-custody-mode.md)
- Plan: [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §4, §7
