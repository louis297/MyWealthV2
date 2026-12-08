---
title: Cost on a past day
status: accepted
language: en
owner: ""
created: 2026-11-30
last_updated: 2026-12-08
related:
  - ../roadmaps/ledger-replay-roadmap.md
  - ../roadmaps/valuation-roadmap.md
  - ../adr/0022-derived-cost-restated-in-place.md
  - ../future-plans.md
  - ledger-check.md
  - ledger-replay.md
  - backdated-entries.md
  - reverse-in-any-order.md
  - account-valuation.md
  - valuation-run.md
  - valuation-history.md
  - reports.md
  - holdings.md
  - buy-sell.md
  - split.md
  - posting.md
  - custody-modes.md
  - corporate-actions.md
  - tax-year-events.md
  - tax-cost-threshold.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - period-close.md
  - outside-date-booking.md
---

# Cost on a past day

Item **LR5** of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §8 ("any time after 1"). It writes the decision **Q8** (how a reversed pair is read on a past day) as rules, and answers the point LR5 left open: a stored valuation carries cost from the day this lands. It closes the first row of [valuation-roadmap.md](../roadmaps/valuation-roadmap.md) §6, without tax lots and without cost in NZD.

Today a valuation of a day has no cost ([account-valuation](account-valuation.md) R17). The quantity of a past day is a sum of the security legs, but the cost is not a sum: it depends on the order of everything before it. The `Holdings` row has the cost of now only. So a reader can see what a holding was worth on 12 March, and not what it had cost by then or what the gain was.

The holding walk ([ledger-check](ledger-check.md) R3–R13) already works the cost of a holding out from its legs in the order of the dates. This slice cuts that walk at the end of a valuation day. Each line of a valuation gets the **cost of the day**, the **average cost** and the **unrealised gain**, in the Instrument's quote currency. The valuation run stores them with the line. It is a read: no posted leg, no `Holdings` row and no stored valuation that exists is changed.

New: Domain function `HoldingWalk.WalkAt` and enum `ValuationCostStatus`; five fields on a valuation line and on a stored valuation line; script `0066_stored_valuation_cost.sql` (five columns on `StoredValuationLines`). Changed: `AccountPositions` reads the security legs of the Account once and takes the ledger quantity and the cost of each line from that one read. No route, query parameter, permission, problem code, domain event, `TransactionType`, port, job or setting. No portal page and no simulator change.

**Status is `accepted` (2026-11-30).** The fourteen points of §11 were confirmed on 2026-11-30, every one as recommended. They are written into the rules. The changes to the docs listed in §12 were made when it was accepted. It is a build contract. Landed 2026-11-30.

Notes from landing:

- §5: `HoldingLeg` gained the optional last member `PairBookedAt`; `HoldingWalk.WalkAt(legs, cutAt)` is in `src/Domain/Ledger/HoldingWalk.cs` and shares the steps of `Walk`. It throws a `DomainException` when a reversed leg or a Reversal in the cut has no `PairBookedAt`. `ValuationCostStatus` is in `src/Domain/Valuations/ValuationCostStatus.cs`. `PositionCost(Amount, Currency)` is in `AccountPosition.cs`, with `Amount` `null` for a walk fault; `PositionLine` gained the optional `Cost`. `ValuationLine` gained `CostStatus` (default `NotRecorded`), `Cost`, `CostCurrency`, `AverageCost` and `UnrealisedGain` as optional last members, and `AccountValuation.AverageCostDecimalPlaces` is 8. `StoredValuationLine.From` throws a `DomainException` when the five fields break the invariants of the CHECKs of §6.1.
- §7: `AccountPositions.ReadAsync` reads the legs with a left join to the other Transaction of the pair on `ReversedByTransactionId ?? OriginalTransactionId`, and the quote currency from `Instruments`. The two queries map the five fields onto `AccountValuationHoldingDto`, so both routes carry them in the order of §8.1.
- §6.1: the default of `CostStatus` is the named constraint `DF_StoredValuationLines_CostStatus`; the CHECKs are `CK_StoredValuationLines_CostStatus`, `_Cost`, `_CostFigures` and `_UnrealisedGain`, and the FK is `FK_StoredValuationLines_Currencies_CostCurrency`. EF does not map the FK, as it does not map that of `PriceCurrency`.
- §10: the domain cases are `Ledger/HoldingWalkAtTests` (the legs of examples 1 and 3 are `CostExample1` and `CostExample3` in `Ledger/LedgerExamples`; example 4 is ledger-check's `Example3`), `Valuations/AccountValuationCostTests` and two cases of `Valuations/StoredValuationTests`. The functional cases are `Valuations/GetAccountValuationCostTests` (examples 1, 2 and 4, today's date, the Customer), `Valuations/StoredValuationCostTests` (example 3, the stored walk fault, a line stored before) and the cost of `CCC` in `GetStoredValuationsTests`; the field lists of `GetAccountValuationTests` and `GetStoredValuationsTests` gained the five names. The schema cases are `AppliedSchema/StoredValuationCostSchemaTests`.
- Example 3 runs on the Custodial account of the order world, which is in USD, not NZD: the stored line has no rate and a value of 3,300.00. The cost, the average cost, the market value and the gain are those of the table. The fills are booked by the server, so the test moves them to 3, 4 and 5 August and the Reversal of the break to 6 August.
- Today's date on example 1 is `StalePrice` (the last price is that of 30 March), so the test of R11 also shows R16: a cost and an average with no gain.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| The cost of a holding on a past day | Not available (account-valuation R17) | On the line of `GET /accounts/{id}/valuation?date=`: the holding walk cut at the end of that day (R3–R9) |
| Average cost and unrealised gain | On no read, not for now either | On the same line, in the quote currency (R14, R15) |
| A day between a Transaction and its Reversal | The quantity shows the original (account-valuation R5) | The cost shows it too, so the two figures are of the same holding (R5) |
| A leg that a ledger replay restated later | — | It does not change the cost of an earlier day: the walk reads facts only (R7) |
| A holding whose history cannot be walked | The line is valued, or `NegativeQuantity` | Unchanged, and the line says that its cost is not known (R10) |
| A stored valuation | The value of each line with its price and rate | Also the cost, the average cost and the unrealised gain, from the first run after the deploy (R21). Earlier rows stay without (R22) |
| `complete`, `unvaluedCount`, `holdingsValue`, `total` | — | Unchanged. A cost that is not known never makes a valuation incomplete (R2) |

The rule that distinguishes this slice: the cost of a day comes from the same legs as the quantity of that day, cut at the same instant. It is worked out from facts only, so it does not follow a restatement, and on a Custodial account it never changes.

### 1.1 Worked examples

Roadmap W10 asks for worked examples before the spec. The figures are made up; the tests use them as written. All times are UTC, and every Transaction is booked at 01:00 of its day. There is no fee, and each account is funded before its first row, so no cash check refuses a row. Cost has 4 decimal places; trailing zeros are left off. Accounts L1, L2 and L3 are External accounts in USD; M1 is a Custodial account in NZD. Every Instrument is quoted in USD.

**Example 1: the cost of each day of one holding.** Account L1 with `PPP`. The rows were written in the order of their dates. A5 was entered by mistake and reversed on 27 March.

| # | `bookedAt` | Transaction | Leg quantity | Leg cost, as posted | `Holdings` after |
| --- | --- | --- | --- | --- | --- |
| A1 | Mon 2 Mar 2026 | `Buy` 100 at 10.00 | +100 | +1,000 | 100 / 1,000 |
| A2 | Thu 5 Mar | `Buy` 100 at 16.00 | +100 | +1,600 | 200 / 2,600 |
| A3 | Tue 10 Mar | `Sell` 40 at 15.00 | −40 | −520 | 160 / 2,080 |
| A4 | Mon 16 Mar | `Split` to 320 | +160 | 0 | 320 / 2,080 |
| A5 | Wed 18 Mar | `StockIn` 30, cost 300 | +30 | +300 | 350 / 2,380 |
| A6 | Tue 24 Mar | `Sell` 90 at 8.00 | −90 | −612 | 260 / 1,768 |
| A7 | Fri 27 Mar | `Reversal` of A5 | −30 | −300 | 230 / 1,495 |

The reverse of A5 ends with a ledger replay ([reverse-in-any-order](reverse-in-any-order.md) R18). Without the pair, A6 releases 2,080 × 90 ÷ 320 = 585, so its leg is restated from −612 to −585.

The valuations below are read on 31 March, after the reverse.

| Day | Legs walked | Quantity | Cost | Average cost | Price | Market value | Unrealised gain |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Mon 9 Mar | A1, A2 | 200 | 2,600 | 13.00 | 14.00 | 2,800.00 | 200.00 |
| Thu 12 Mar | A1 to A3 | 160 | 2,080 | 13.00 | 15.50 | 2,480.00 | 400.00 |
| Tue 17 Mar | A1 to A4 | 320 | 2,080 | 6.50 | 7.90 | 2,528.00 | 448.00 |
| Fri 20 Mar | A1 to A5 | 350 | 2,380 | 6.80 | 8.10 | 2,835.00 | 455.00 |
| Wed 25 Mar | A1 to A6 | 260 | 1,768 | 6.80 | 8.00 | 2,080.00 | 312.00 |
| Mon 30 Mar | A1 to A4, A6 | 230 | 1,495 | 6.50 | 8.20 | 1,886.00 | 391.00 |

- *Friday 20 March.* A5 was reversed a week later. Its Reversal is booked after the day ended, so the day shows A5: 350 shares at a cost of 2,380 (R5).
- *Wednesday 25 March.* A5 still counts. The walk reaches A6 with 350 / 2,380 and releases 2,380 × 90 ÷ 350 = 612. The leg of A6 stores −585 today. The stored costs of the legs booked before the day ended sum to 1,000 + 1,600 − 520 + 0 + 300 − 585 = 1,795. The cost of the day is 1,768, the figure the `Holdings` row had on that day (R7).
- *Monday 30 March.* A5 and A7 are both booked before the day ended and are left out. The walk is that of the ledger check, and the cost is the `Holdings` row of today.

**Example 2: a backdated entry changes the cost of past days on an External account.** Account L2 with `QQQ`.

| # | `bookedAt` | Entered | Transaction | Leg quantity | Leg cost |
| --- | --- | --- | --- | --- | --- |
| B1 | Thu 2 Apr 2026 | 2 Apr | `Buy` 100 at 10.00 | +100 | +1,000 |
| B2 | Fri 10 Apr | 10 Apr | `Sell` 40 at 15.00 | −40 | −400, then −520 |
| B3 | **Mon 6 Apr** | 20 Apr | `Buy` 100 at 16.00 | +100 | +1,600 |

The price of Monday 13 April is 15.20.

| Read on | Valuation of 13 April | Quantity | Cost | Average cost | Market value | Unrealised gain |
| --- | --- | --- | --- | --- | --- | --- |
| 15 April | B1, B2 | 60 | 600 | 10.00 | 912.00 | 312.00 |
| 21 April | B1, B3, B2 | 160 | 2,080 | 13.00 | 2,432.00 | 352.00 |

B3 passes the entry check, and its ledger replay restates B2 from −400 to −520 ([backdated-entries](backdated-entries.md) R18). The valuation of 13 April is the ledger as it stands when it is read (account-valuation R8), and the cost follows the quantity.

**Example 3: a stored valuation, and a fill broken afterwards.** The Custodial account M1 in NZD with `RRR.SIM`. The server books every row. This is example 6 of reverse-in-any-order with a rate.

| # | `bookedAt` | Transaction | Leg quantity | Leg cost | `Holdings` after |
| --- | --- | --- | --- | --- | --- |
| F1 | Mon 3 Aug 2026 | Buy fill, 100 at 10.00 | +100 | +1,000 | 100 / 1,000 |
| F2 | Tue 4 Aug | Buy fill, 100 at 20.00 | +100 | +2,000 | 200 / 3,000 |
| F3 | Wed 5 Aug | Sell fill, 50 at 22.00 | −50 | −750, then −1,000 | 150 / 2,250 |
| X1 | Thu 6 Aug | `Reversal` of F1 (the broker broke the fill) | −100 | −1,000 | 50 / 1,000 |

The break restates F3 from −750 to −1,000 (reverse-in-any-order R23). The valuation run stores a day two days later (valuation-run R4): Wednesday 5 August is stored on Friday 7 August, after the break.

| Stored day | Stored on | Legs walked | Quantity | Cost (USD) | Average cost | Price | Market value (USD) | Unrealised gain (USD) | Rate | Value (NZD) |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Wed 5 Aug | Fri 7 Aug | F1, F2, F3 | 150 | 2,250 | 15.00 | 22.00 | 3,300.00 | 1,050.00 | 1.7000 | 5,610.00 |
| Thu 6 Aug | Sat 8 Aug | F2, F3 | 50 | 1,000 | 20.00 | 21.00 | 1,050.00 | 50.00 | 1.7100 | 1,795.50 |

Wednesday is stored with F1 in it, as booked: 150 shares, and a cost of 2,250 from a release of 750 at F3. The leg of F3 says −1,000 by then; the walk does not read it. The cost and the gain are in USD. Only the value is in the Account's currency (R15).

**Example 4: a history that cannot be walked.** Account L3 with `SSS`. Both rows were posted before backdated-entries; today the second is refused.

| # | `bookedAt` | Transaction | Leg |
| --- | --- | --- | --- |
| C1 | Wed 10 Jun 2026 | `StockIn` 50, cost 500 | +50 / +500 |
| C2 | **Mon 1 Jun** | `StockOut` 20 | −20 / −200 |

- *Friday 5 June.* The ledger quantity is −20. The line is `NegativeQuantity` as today. The walk meets C2 with nothing held: `costStatus` is `WalkFault` and there is no cost.
- *Friday 12 June,* price 11.00. The quantity is 30 and the line is `Valued` at 330.00. The walk still has its fault at C2, so `costStatus` is `WalkFault`, and `cost`, `averageCost` and `unrealisedGain` are `null`. The valuation is `complete`: the value of the account is known.

What the examples show:

- **The same legs as the quantity.** A day shows a mistake in its quantity and in its cost, or in neither (example 1).
- **A walk, not a sum.** The cost of a day is not the sum of the stored cost of the legs booked before it. A restatement moves that sum and not the cost of the day (examples 1 and 3).
- **Each custody mode's past.** On an External account a backdated entry changes the cost of every day from its date on, as it changes the quantity (example 2). On a Custodial account the cost of a past day never changes (example 3).
- **A split changes the average and not the cost** (example 1, 17 March).
- **No cost in the Account's currency.** The gain is market value less cost, both in the quote currency (example 3).
- **No invented number.** A holding with a fault has no cost, and says so. Its value is not affected (example 4).

---

## 2. Scope

**In**

- Domain: `HoldingWalk.WalkAt`; `HoldingLeg.PairBookedAt`; `ValuationCostStatus`; `PositionCost` on `PositionLine`; the cost fields of `ValuationLine` in `AccountValuation.Compute`; the cost fields of `StoredValuationLine`
- Application: `AccountPositions` (one read of the security legs); the maps of `GetAccountValuation` and `GetStoredValuation`
- Infrastructure: the EF mapping of the five columns
- Script: `database/schema/0066_stored_valuation_cost.sql`
- HTTP: five fields on a holding of `GET /accounts/{id}/valuation` and of `GET /accounts/{id}/valuations/{date}`
- Tests listed in §10

**Out**

- Tax lots, first in first out and any cost rule other than the average (roadmap §6)
- Cost in NZD, and cost in the Account's currency. The tax cost stays its own figure, per Customer ([tax-cost-threshold](tax-cost-threshold.md))
- Realised gain per sale, and a realised gain report (roadmap §6)
- A total of cost or of gain for an Account, a Customer or a Tenant (R17)
- Back-filling the cost of stored valuations that exist (R22)
- A cost column on the Adviser Balances Report for a past date ([valuation-history](valuation-history.md) R18), and cost in the funds under management series or in net worth (R27)
- Cost, average cost or unrealised gain on `GET /accounts/{id}/holdings`. That read keeps the cost of the `Holdings` row
- Reserved, available, unsettled and transferable quantity on a past day. They stay figures of now (account-valuation R17)
- Changing any rule of a valuation: the position, the price, the rate, the age limit, the statuses, the amounts, the totals and the ex-date rule
- Period close: [period-close](period-close.md) (LR6, accepted 2026-11-30). The cost of a closed day of an External account no longer changes (R12)
- A checkpoint or a snapshot to shorten the walk (roadmap §6), and an index for the read (§6)
- Any portal or Back Office page

---

## 3. Stories

1. As an Adviser I read what a holding had cost at the end of a past day, its average cost and its unrealised gain, beside its value of that day.
2. As a Customer I read the same for my own account.
3. As a reader of a valuation I see a quantity and a cost that belong together: a day that still shows a mistaken entry shows its cost too.
4. As a reader I can see when the cost of a line is not known, and the value of the account is not marked incomplete because of it.
5. As the platform I store the cost with each stored valuation line, so that a later step reads the gain of a day from a figure that never changes.
6. As a developer I work the cost of a day out by hand on a worksheet from the Transactions booked up to that day, and get the figure the read returns.
7. As anybody who could not read the valuation of an Account before, I still cannot (404).

---

## 4. Rules

### 4.1 Access, and what stays

| ID | Rule |
| --- | --- |
| R1 | **Access.** No route, policy or permission is added. `GET /accounts/{id}/valuation` and `GET /accounts/{id}/valuations/{date}` keep their rules (account-valuation R1, valuation-run R1). Whoever may read the Account sees the cost fields, the Customer included, as the cost on `GET /accounts/{id}/holdings` is seen today. An Account the caller cannot see is still 404. |
| R2 | **A valuation is otherwise unchanged.** The cash and the ledger quantity of a day, the price, the rate, the age limit, the status of a line, `marketValue`, `value`, `holdingsValue`, `total`, `complete`, `unvaluedCount` and the ex-date rule are those of account-valuation R2–R19. A cost that is not known (R10, R22) never changes the status of a line, `complete` or `unvaluedCount`. |

### 4.2 The cost of a day

| ID | Rule |
| --- | --- |
| R3 | **One holding, one walk.** For each line of the position of a day, the cost is worked out by the holding walk of ledger-check R3–R13 over the security legs of `(Account, Instrument)`, cut at the instant the position was cut at: the end of the day (account-valuation R2). It never reads a leg of another Account (roadmap W3). |
| R4 | **The cut.** A security leg is **in the cut** when its Transaction is booked before the cut instant. This is the test of account-valuation R4 for the quantity. A leg booked at or after it is not read. |
| R5 | **A reversed pair (roadmap Q8).** A reversed Transaction and its Reversal are left out of the walk only when both are in the cut. A reversed Transaction whose Reversal is booked at or after the cut is walked as its type says: a fact leg, or a releasing leg that takes the average at its own step. So a day between the two shows the original, with its quantity and its cost, as account-valuation R5 shows its quantity. With the cut at now or later every pair is left out, and the walk is that of ledger-check R5 (roadmap Q2). |
| R6 | **A Reversal without its original.** A Reversal in the cut whose original is not in the cut is walked as a fact leg with its stored quantity and cost. The position of the day counts its quantity (account-valuation R5), so the walk does too. A Reversal is booked at the server's time (reverse-in-any-order R6) and its original not later than 5 minutes after the server clock (posting R24), so this can happen only for a hand entry dated a few minutes ahead across midnight UTC and reversed at once, on the one day between the two. |
| R7 | **Facts only.** The order of the walk, the fact legs, the releasing legs, the release function and the faults are those of ledger-check R4 and R6–R12. The walk reads the quantity of every leg and the cost of a fact leg. It does not read the stored cost of a releasing leg: it works the release out at each step. So a restatement by a ledger replay ([ledger-replay](ledger-replay.md) R3) never changes the cost of a day, and the cost of a day is not the sum of the stored cost of the legs in the cut (examples 1 and 3). |
| R8 | **The same quantity.** The quantity at the end of the cut walk equals the ledger quantity of the line. R4–R6 leave out only pairs whose two legs are both in the cut, and those cancel. |
| R9 | **The cost of a day** is the cost at the end of the cut walk, when the walk has no fault. It is in the Instrument's quote currency, with 4 decimal places (holdings R10, R13). The line has `costStatus` `Known`. It is `≥ 0`. |
| R10 | **A fault.** When the cut walk has a fault (ledger-check R11), at any step, the line has `costStatus` `WalkFault` and no cost, average cost or unrealised gain. No cost is worked out after a fault (ledger-check R12), also when the quantity is above 0 again on that day. A line with the status `NegativeQuantity` always has `WalkFault`. Which fault it is and where is not on the line; the ledger check shows it to a SystemAdmin (ledger-check R25). |
| R11 | **Today.** For today's date the cut is after now, so the walk is the walk of now. Its cost equals the cost of the `Holdings` row whenever the ledger check answers `Agrees` for the holding. The row is not read. A holding that the ledger check lists as `CostDiffers` shows the cost of the walk here and the stored cost on `GET /accounts/{id}/holdings`, until a ledger repair (ledger-replay R27). |
| R12 | **The past of each custody mode.** On a Custodial account the server sets `bookedAt` (custody-modes R10), a Reversal counts from its own `bookedAt` (R5), and a restatement is not read (R7): the cost of a day does not change once the day is not an open day of the Account; while it is, a flow can book a late record on it ([outside-date-booking](outside-date-booking.md) R32, accepted 2026-11-30). On an External account the cost of a past day is the ledger as it stands when it is read, as the quantity is (account-valuation R8): a hand entry with an earlier `bookedAt` changes the cost of every day from that date on (example 2). The cost of a closed day of an External account no longer changes ([period-close](period-close.md) R25, accepted 2026-11-30). With the cost, the value of a closed day is now fixed too: it is read with the price and rate rows it was closed with ([closed-day-market-data](closed-day-market-data.md) R10, accepted 2026-12-01). |

### 4.3 The figures of a line

| ID | Rule |
| --- | --- |
| R13 | **`cost` and `costCurrency`.** The cost of the day (R9) and the Instrument's quote currency. Both are `null` when `costStatus` is not `Known`. |
| R14 | **`averageCost`** `= Round(cost ÷ quantity, 8, AwayFromZero)`, where `quantity` is the quantity the line is valued with: the ledger quantity, or the restated quantity on a day the ex-date rule restated it (account-valuation R18). The average cost and the price of a line are then on the same basis. A split or a bonus leaves the cost as it is and changes the average (split R12). Set whenever `cost` is. Example: a cost of 1,000 over 3 shares is 333.33333333. |
| R15 | **`unrealisedGain`** `= marketValue − cost`, in the quote currency, not rounded again. It is set whenever both are: on a `Valued` line, and on a `NoRate` or `StaleRate` line, which has a market value. It is negative for a loss. There is no gain in the Account's currency: the ledger keeps no cost in it, and a cost converted at the rate of the valuation day would be an invented number (account-valuation §1). |
| R16 | **A line that is not valued** still has its cost and its average cost: they need no price. `NoPrice`, `StalePrice` and `PriceBeforeCorporateAction` have `unrealisedGain` `null`. |
| R17 | **No totals.** A valuation has no total cost and no total gain. The lines of one Account can be quoted in several currencies. `holdingsValue` and `total` are unchanged. |

### 4.4 The valuation read

| ID | Rule |
| --- | --- |
| R18 | **Fields.** Each holding of `GET /accounts/{id}/valuation?date=` gains `costStatus`, `cost`, `costCurrency`, `averageCost` and `unrealisedGain` (account-valuation R21). They are always there; there is no query parameter. `costStatus` is `Known` or `WalkFault` on this read. |
| R19 | **One read of the legs.** The ledger quantity and the cost of every line come from one read of the security legs of the Account that are in the cut. The quantity is their sum per Instrument, as account-valuation R4 says, and an Instrument whose sum is 0 is left out. So R8 holds also when a write lands while the valuation is read. The cash is read as today. |
| R20 | **A read only.** It writes nothing, takes no lock, raises no domain event and takes no `Idempotency-Key` (account-valuation R22). |

### 4.5 The stored valuation

| ID | Rule |
| --- | --- |
| R21 | **A stored line carries the cost.** From the first valuation run after the deploy, each stored valuation line keeps `costStatus`, `cost`, `costCurrency`, `averageCost` and `unrealisedGain` as `ValueAccount` returned them, nothing recomputed (valuation-run R8). At the moment it is stored the line equals the valuation read of that account and day, in these fields too (valuation-run R10). |
| R22 | **Earlier rows are not back-filled (roadmap W8).** A stored valuation line that was stored before this slice has `costStatus` `NotRecorded` and no cost figures. It stays so: a stored valuation is never changed (valuation-run R10). The valuation read answers the cost of such a day when asked. |
| R23 | **Never changed.** A stored cost stays as stored when a Transaction is reversed later, when a ledger replay restates a leg, or when an adjustment is posted. On a Custodial account the read of the same day keeps answering the same cost (R12), so the two do not come to differ by cost. A stored line of an External account carries the cost of its closed day ([closed-day-valuations](closed-day-valuations.md) R8, accepted 2026-11-30); that cost no longer changes while the day stays closed (R12), and the floor of a reopening keeps it closed (closed-day-valuations R15), so there too the two do not differ by cost. |
| R24 | **Reads.** Each holding of `GET /accounts/{id}/valuations/{date}` gains the five fields (valuation-run R18). The series `GET /accounts/{id}/valuations` does not change: its items have no line. |
| R25 | **The run.** Which accounts and days a valuation run stores, its counts and its marker do not change (valuation-run R2–R16). A line with no cost does not make a stored day incomplete, and `daysIncomplete` does not count it. |

### 4.6 Other readers, and existing data

| ID | Rule |
| --- | --- |
| R26 | **The tax year read** values positions it builds itself, in NZD, through `ValueAccount.ForPositionAsync` ([tax-year-events](tax-year-events.md) R22). Such a position carries no cost, and its lines have `costStatus` `NotRecorded`. Nothing of tax-year-events, tax-cost-threshold, fif-income or fif-report changes. |
| R27 | **Unchanged readers.** The Adviser Balances Report for a past date keeps no cost column (valuation-history R18). The funds under management series, net worth, the holdings read, the ledger check and the ledger replay reads do not change. A later reader: the Customer statement prints the cost and the unrealised gain of each stored line of its last day, "not available" for a line that is not `Known`, and no total of either ([customer-statement.md](customer-statement.md) R17; accepted 2026-12-08, not landed). |
| R28 | **Existing data.** No posted row is changed. The script adds columns only; the stored valuation lines that exist get `NotRecorded` and keep every figure they have. |

Statuses of `costStatus`:

| Status | When | `cost`, `costCurrency`, `averageCost` | `unrealisedGain` |
| --- | --- | --- | --- |
| `Known` | The cut walk has no fault (R9) | set | set when the line has a `marketValue` |
| `WalkFault` | The cut walk has a fault (R10) | `null` | `null` |
| `NotRecorded` | No cost was read: a stored valuation line from before this slice (R22), and a position valued without cost (R26). Never on the valuation read | `null` | `null` |

Policies: none added. `accounts.read` reads both routes, as today.

---

## 5. Domain

The names of new members are working names; the landing notes fix them.

| Type | Kind | Change |
| --- | --- | --- |
| `HoldingLeg` | Value (existing, `src/Domain/Ledger`) | New member `PairBookedAt`: the `bookedAt` of the Reversal of its Transaction, or of the original when the leg is of a Reversal, or none. Only `WalkAt` reads it; `Walk`, `PositionAt` and the checks do not |
| `HoldingWalk` | Static (existing) | New `WalkAt(legs, cutAt)` → `HoldingWalkResult`: the legs in the cut (R4), a pair left out only when both are in it (R5), a Reversal without its original as a fact leg (R6), then the steps, the release and the faults of `Walk` (R7). `Walk` does not change |
| `ValuationCostStatus` | Enum (new, `src/Domain/Valuations`) | `Known = 0`, `WalkFault = 1`, `NotRecorded = 2` |
| `PositionCost` | Value (new) | What a position knows of the cost of one line: the cost at the end of the cut walk or none, the quote currency, and whether the walk has a fault |
| `PositionLine` | Value (existing) | Gains `Cost`, a `PositionCost` or none. None for a position that was built without cost (R26) |
| `ValuationLine` | Value (existing) | Gains `CostStatus`, `Cost`, `CostCurrency`, `AverageCost`, `UnrealisedGain` |
| `AccountValuation` | Value (existing) | `Compute` fills the cost fields of each line from its `PositionCost` (R9–R16). Its parameters, the statuses and the totals do not change |
| `StoredValuationLine` | Entity (existing) | Gains the same five members. `StoredValuation.From` copies them (R21) |
| `AccountPosition`, `LedgerDay`, `ValuationRules`, `ValuationLineStatus`, `BasisChange` | Existing | No change |
| `AverageCost`, `HoldingRebuild`, `HoldingReverse`, `HoldingCheck`, `CashWalk` | Existing | No change |

```text
cost of one line, day d, cut = LedgerDay.End(d)
  in the cut      legs of (Account, Instrument) booked before the cut                 (R4)
  left out        a reversed Transaction and its Reversal, when both are in the cut   (R5)
  walked          every other leg: a reversed Transaction as its type says;           (R5)
                  a Reversal without its original as a fact leg                       (R6)
  walk            ledger-check R4, R6-R12; the stored cost of a releasing leg is      (R7)
                  not read
  no fault        cost = the cost at the end;          costStatus Known               (R9)
                  averageCost = Round(cost / quantity, 8)                             (R14)
                  unrealisedGain = marketValue - cost, when marketValue is set        (R15)
  fault           no cost figure;                      costStatus WalkFault           (R10)
```

Invariants:

- The quantity at the end of `WalkAt` equals the sum of the quantities of the legs in the cut.
- With a cut after every leg, `WalkAt` gives the result of `Walk`.
- Two cut walks of the same facts give the same cost, whatever cost the releasing legs store.
- A line has `cost`, `costCurrency` and `averageCost` if and only if its `costStatus` is `Known`.
- A line has `unrealisedGain` if and only if it has `cost` and `marketValue`, and then `unrealisedGain = marketValue − cost`.
- `cost` is `≥ 0`, and `averageCost × quantity` differs from `cost` by rounding only.
- `WalkAt` changes no input.

Domain events: none.

[domain-model.md](../domain-model.md) §8.22, §8.23 and §8.25 have these changes (§12).

---

## 6. Database

Forward only. Do not add EF migrations.

### 6.1 Script `0066_stored_valuation_cost.sql`

| Table | Change | Index / FK |
| --- | --- | --- |
| `StoredValuationLines` | Add the five columns below | FK `CostCurrency` → `Currencies`, RESTRICT. No index |

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| CostStatus | int | no | `ValuationCostStatus`, CHECK 0–2. Default 2 (`NotRecorded`), which the rows that exist take (R22) |
| Cost | decimal(18,4) | yes | CHECK `≥ 0`. With `CostCurrency` and `AverageCost`: all three set when `CostStatus = 0`, all three null otherwise (CHECK) |
| CostCurrency | char(3) | yes | The Instrument's quote currency |
| AverageCost | decimal(18,8) | yes | |
| UnrealisedGain | decimal(18,4) | yes | Set if and only if `Cost` and `MarketValue` are both set, and then equal to `MarketValue − Cost` (CHECK) |

No other table changes. `StoredValuations`, `ValuationRuns` and `Accounts.ValuedThrough` stay as they are. No posted row and no figure of a stored row is changed by the script.

The read of a day now takes every security leg of the Account booked before the day ended, with the `Id`, `BookedAt`, `Type`, `ReversedByTransactionId` and `OriginalTransactionId` of its Transaction and the `BookedAt` of the other Transaction of a pair. Before, it was one grouped sum. The legs are already indexed by `AccountId`. No index is added.

[database-design.md](../database-design.md) §11.22 has the columns (§12).

---

## 7. Application use cases

The names of new helpers are working names; the landing notes fix them.

| Kind | Name | Change |
| --- | --- | --- |
| Service | `AccountPositions` (existing) | `ReadAsync(account, day)`: the grouped sum of quantities goes. One read of the security legs of the Account booked before the end of the day, with the fields of `HoldingLeg` and `PairBookedAt`; per Instrument the ledger quantity is their sum and the cost comes from `HoldingWalk.WalkAt`; a line per Instrument whose quantity is not 0, each with its `PositionCost` (R19). The cash and the basis changes are read as today |
| Service | `ValueAccount` (existing) | No change of rule. `ForDayAsync` passes the position on; `ForPositionAsync` values a position whose lines have no cost as before, and those lines get `NotRecorded` (R26) |
| Query | `GetAccountValuation` (existing) | Maps the five fields (R18) |
| Query | `GetStoredValuation` (existing) | Maps the five fields (R24) |
| Service | `StoreAccountValuations`, `RunValuations` (existing) | No change. `StoredValuation.From` copies the fields |
| Service | `CustomerTaxLedger`, the Adviser Balances generator (existing) | No change (R26, R27) |
| Service | `LedgerChecks`, `HoldingPositions`, `LedgerReplays` (existing) | No change. They leave `PairBookedAt` empty |

Where each rule lives:

| Rule | Where |
| --- | --- |
| The cut, a pair, a Reversal without its original (R4–R6) | `HoldingWalk.WalkAt` |
| The steps, the release, the faults (R7) | `HoldingWalk`, as today |
| Cost, average cost, unrealised gain, `costStatus` (R9–R16) | `AccountValuation.Compute` |
| One read of the legs (R19) | `AccountPositions` |
| What is stored (R21) | `StoredValuation.From` |
| Scope and the 404 (R1) | The Account lookup both queries already use |

---

## 8. API

No route is added. Rules of this spec on existing routes:

| Method | Route | Rule from this spec |
| --- | --- | --- |
| GET | `/accounts/{id}/valuation` | Each holding gains `costStatus`, `cost`, `costCurrency`, `averageCost`, `unrealisedGain` (R18) |
| GET | `/accounts/{id}/valuations/{date}` | The same five fields, as stored (R24) |
| GET | `/accounts/{id}/valuations` | No change |

### 8.1 Bodies

`GET /accounts/{id}/valuation?date=2026-03-25`, the `PPP` line of example 1 (the other fields of the item as account-valuation §8.1):

```json
{
  "instrumentId": "<PPP publicId>",
  "symbol": "PPP",
  "name": "Papa Ltd",
  "quantity": 260,
  "ledgerQuantity": 260,
  "status": "Valued",
  "price": { "amount": 8.00, "currency": "USD", "date": "2026-03-25", "source": "EODHD" },
  "marketValue": 2080.00,
  "fx": null,
  "value": 2080.00,
  "costStatus": "Known",
  "cost": 1768.00,
  "costCurrency": "USD",
  "averageCost": 6.80,
  "unrealisedGain": 312.00
}
```

`GET /accounts/{id}/valuations/2026-08-05`, the stored line of example 3:

```json
{
  "instrumentId": "<RRR.SIM publicId>",
  "symbol": "RRR.SIM",
  "name": "Romeo Ltd",
  "quantity": 150,
  "ledgerQuantity": 150,
  "status": "Valued",
  "price": { "amount": 22.00, "currency": "USD", "date": "2026-08-05", "source": "Simulator" },
  "marketValue": 3300.00,
  "fx": { "rate": 1.70, "date": "2026-08-05", "source": "Frankfurter" },
  "value": 5610.00,
  "costStatus": "Known",
  "cost": 2250.00,
  "costCurrency": "USD",
  "averageCost": 15.00,
  "unrealisedGain": 1050.00
}
```

`?date=2026-06-12`, the `SSS` line of example 4:

```json
{
  "symbol": "SSS",
  "quantity": 30,
  "ledgerQuantity": 30,
  "status": "Valued",
  "marketValue": 330.00,
  "value": 330.00,
  "costStatus": "WalkFault",
  "cost": null,
  "costCurrency": null,
  "averageCost": null,
  "unrealisedGain": null
}
```

A stored valuation line from before this slice has `"costStatus": "NotRecorded"` and the same four `null`s.

`cost` and `unrealisedGain` are JSON numbers with up to 4 decimal places; `averageCost` has up to 8. `costStatus` is a string. The cost is in `costCurrency`, which is the currency of `marketValue`.

### 8.2 Errors

None added. A cost that is not known is not an error: the answer is 200 with the `costStatus` of the line.

Cross-tenant or wrong-collection id → **404**, not 403, as today.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these fields.

---

## 9. UI

None in this slice. The portal view of a valuation of a day with its cost is [adviser-portal-valuation-of-a-day](../adviser-portal/adviser-portal-valuation-of-a-day.md) (accepted 2026-11-30): a "Value on a day" page of an account in the Adviser Portal (VD1–VD15) and in the Customer Portal (C53–C56), with the cost, the average cost and the unrealised gain of each line, and no total of either. The account page chart reads the series, which has no line (D109 and C47 of the page contracts). Both BFFs already proxy the prefix `/accounts`, so the new fields reach a signed-in user who calls the routes.

### 9.1 Seeds and hosting

No change to `TestSeed`, the demo seed, AppHost or the VPS. Nothing runs at start-up. A database that has stored valuations keeps them, with `NotRecorded` on their lines; the next daily run stores its days with cost.

---

## 10. Tests

| Project | Assert |
| --- | --- |
| Domain.UnitTests (`Ledger/HoldingWalkAtTests`, `LedgerExamples`) | Example 1: the quantity and the cost at the six cuts, with the leg of A6 stored as −585 and as −612, the same result. Example 3: 150 / 2,250 at the cut of 5 August with the leg of F3 stored as −1,000; 50 / 1,000 at the cut of 6 August. Example 4: `ReleaseFromNothing` at both cuts. A cut after every leg gives the result of `Walk`. A leg booked exactly at the cut is not in it. A reversed `Sell` whose Reversal is after the cut releases at its own step. A Reversal in the cut whose original is after it is walked as a fact leg, and the quantity equals the sum of the legs in the cut. A pair is left out when both are in the cut, wherever other legs fall between them. The input is not changed |
| Domain.UnitTests (`Valuations/AccountValuationCostTests`) | R9–R16: `Known` with the three figures; 1,000 over 3 shares gives an average of 333.33333333; the average on the restated quantity of the ex-date rule; `unrealisedGain` on a `NoRate` and a `StaleRate` line; cost and average with no gain on `NoPrice`, `StalePrice` and `PriceBeforeCorporateAction`; a loss is negative; `WalkFault` gives four `null`s and leaves the status of the line, `complete` and `unvaluedCount` as they are; a line with no `PositionCost` gives `NotRecorded`; a cost of 0 is `Known`. The existing figures of `AccountValuationTests` do not change |
| Domain.UnitTests (`Valuations/StoredValuationTests`) | `From` copies the five fields of every line |
| Application.FunctionalTests (`Valuations/GetAccountValuationCostTests`) | Example 1 through the API on an External account: the six days of the table after the reverse of A5, with the line of §8.1 for 25 March; the leg of A6 reads −585 on the Transaction item. Example 2: the valuation of 13 April before and after B3. Example 4 with rows inserted directly: both days. Today's date gives the cost of the `Holdings` row. A Customer sees the fields on their own Account. The existing cases of `GetAccountValuationTests` keep their figures |
| Application.FunctionalTests (`Valuations/ValuationRunTests`, `GetStoredValuationsTests`) | Example 3: the days of 5 and 6 August are stored with the figures of the table, and the item of §8.1; `complete` is `true`. A later reverse and its ledger replay change no stored line. A stored line with `WalkFault` leaves the day complete and `daysIncomplete` as it is. A line inserted with `NotRecorded` reads with four `null`s. The series has no new field |
| Application.FunctionalTests (`TaxYears/`, `Reports/`) | Unchanged and green: the tax year read and the Adviser Balances Report for a past date give the figures they gave |
| Infrastructure.IntegrationTests (`AppliedSchema/StoredValuationCostSchemaTests`) | The five columns, the default, the FK and each CHECK of §6.1: a `Known` row without a cost, a cost on a `WalkFault` row, a gain that is not `MarketValue − Cost`, a gain with no market value, a cost below 0 |

The cross-tenant cases of the two routes do not change: another tenant's Account id is 404 before any field is read, and `GetAccountValuationAccessTests` and `StoredValuationAccessTests` prove it.

The partitions of this slice are `Valuations`, `TaxYears`, `Reports`, `LedgerChecks` and `Transactions` on Application.FunctionalTests, and all of Infrastructure.IntegrationTests, because it adds a script.

---

## 11. Locked in this spec

No new ADR. [ADR 0022](../adr/0022-derived-cost-restated-in-place.md) says that the cost of a releasing leg is derived; this spec derives it again for a cut, and writes nothing to a leg.

| Item | Lock |
| --- | --- |
| The cost of a day | The holding walk of one `(Account, Instrument)`, cut at the end of the valuation day; in the quote currency |
| A reversed pair | Left out only when both are booked before the cut (roadmap Q8) |
| Inputs | Facts only: the quantity of every leg and the cost of a fact leg. The stored cost of a releasing leg is not read |
| A fault | No cost; `costStatus` `WalkFault`; the value of the line and `complete` are not affected |
| Figures | `cost`, `averageCost = Round(cost ÷ quantity, 8)`, `unrealisedGain = marketValue − cost`; no figure in the Account's currency; no totals |
| Reads | The five fields on a holding of `GET /accounts/{id}/valuation` and of `GET /accounts/{id}/valuations/{date}` |
| Stored | With each stored valuation line from the first run after the deploy; never changed; earlier rows `NotRecorded` |
| Script | `0066_stored_valuation_cost.sql` |
| Routes, permissions, problem codes, events, ports, jobs, settings | None |

### Points confirmed

Confirmed on 2026-11-30, every one as recommended. Each point states the recommendation, written into the rules above, and the alternative that was not taken.

1. **The cost of a day is the holding walk cut at the end of the day, and a pair is left out only when both are booked before the cut** (R3–R5). This is roadmap Q8. Recommended: the quantity of a day is read as booked (account-valuation R5), and a cost that left the pair out would be the cost of a different holding: on 20 March of example 1 the line would show 350 shares and the cost of 320. Alternative: leave every reversed pair out, as the ledger check does (roadmap Q2), and accept that the two figures of such a day do not belong together.
2. **The walk reads facts only** (R7). Recommended: the stored cost of a releasing leg is the cost of the walk of now, and a reverse made later restates it; read on an earlier day it gives a figure that never was (1,795 on 25 March of example 1). With facts only, the cost of a past day of a Custodial account never changes, which is what lets it be stored (R23). Alternative: sum the stored cost of the legs booked before the day, which is cheaper and wrong after any restatement.
3. **A Reversal without its original in the cut is walked as a fact leg** (R6). Recommended: the position of the day counts it, so R8 holds for every input and no third status is needed. It can only happen in a window of minutes around midnight. Alternative: leave it out and let the quantity of the walk differ from the line for that one day, with a status of its own.
4. **A fault gives no cost, with a status, and does not touch `complete`** (R10, R2). Recommended: no invented number, as for a value; and `complete` is what a fee reads to know whether the value of the account is whole (valuation-run R25), which a missing cost does not change. Alternative: one mark for both, so that a line without a cost makes the valuation incomplete.
5. **`costStatus` does not say which fault** (R10). Recommended: the reader of a valuation is an Adviser or a Customer, who cannot repair a walk; the ledger check shows the step to a SystemAdmin. Alternative: `costFault` with the kind and the date of the step.
6. **Cost, average cost and unrealised gain are in the quote currency; there is no figure in the Account's currency and no total** (R13–R17). The roadmap closes this item "without cost in NZD". Recommended: the ledger keeps cost in the quote currency only (holdings R10), and a cost converted at the rate of the valuation day mixes a past price with a present rate. Alternative: also `unrealisedGainValue = Round(unrealisedGain × rate)`, in the Account's currency, with a note that it leaves the currency gain out; and totals in that currency.
7. **Average cost on the quantity the line is valued with, to 8 decimal places; the gain is not rounded again** (R14, R15). Recommended: a price has up to 8 decimal places, and the average is read beside it; `marketValue − cost` is exact in 4 places and can be checked from the figures shown. Alternative: round both to the decimal places of the quote currency.
8. **The gain is set on a `NoRate` and a `StaleRate` line, and the cost on every line that has a walk without a fault** (R15, R16). Recommended: each figure is shown as soon as its own inputs are there; the gain needs no rate and the cost needs no price. Alternative: cost figures on a `Valued` line only.
9. **The fields are always on the line, for every caller who may read the Account** (R1, R18). Recommended: a Customer already sees the cost of each holding on `GET /accounts/{id}/holdings`, and a switch would give two shapes of one item. The price is one read of the legs of the Account in place of a grouped sum. Alternative: `?cost=true`, or staff only.
10. **The ledger quantity and the cost come from one read of the legs** (R19). Recommended: two reads could see two states of the ledger while a write lands, and the line would show a quantity and a cost of two different moments. Alternative: keep the grouped sum and add a second read, at `SNAPSHOT` isolation as the ledger check does.
11. **A stored valuation carries the cost from the first run after the deploy, as the read returned it** (R21). This answers the open point of roadmap LR5 as it recommends. All five fields are stored, with CHECKs, as `Total` is stored beside `Cash` and `HoldingsValue`. Recommended: a later step reads the gain of a day from a stored figure, and the stored row can be checked from the row alone. Alternative: store `cost` and `costStatus` only, and work the average and the gain out on read.
12. **Earlier stored rows are not back-filled** (R22). Recommended: roadmap W8 and valuation-run R10: a stored valuation is never changed, for any reason. On a Custodial account a back-fill would give the right figures, because the cost of a past day does not change (R12); the rule is kept all the same, and the valuation read answers such a day. Alternative: a one-time back-fill by the first run, which writes to rows that step 4 of the business roadmap may already read.
13. **The Adviser Balances Report for a past date, the series and the portals do not change** (R27, §9). Recommended: the report dropped its cost column for a past date because the figure did not exist (valuation-history R18); putting it back is a change to a PDF layout and to its tests, and is a follow-up of that spec. No page shows a valuation line. Alternative: the cost column on the report in this slice.
14. **Three glossary terms: "Cost of a day", "Average cost" and "Unrealised gain"** (§12). Recommended: the first names the new figure beside "Position of a day"; the other two are used by several specs and appear on the wire here for the first time. Alternative: "Cost of a day" only.

### Found while writing

- **Average cost and unrealised gain are on no read today.** account-valuation R17 calls them "figures of now (holdings §8.1)", but the holdings item carries `cost` only. With this slice the valuation of today's date is the first read of the unrealised gain of now.
- **The cost of a day is not the sum of the stored cost of its legs.** Since reverse-in-any-order a reverse restates the legs after its original, and those legs are booked on days before the Reversal. A reader who sums `security[].cost` of the Transactions up to a day gets the walk of now, not the cost of that day (example 1).
- **The valuation of today and the holdings read can differ.** A holding from before backdated-entries that the ledger check lists as `CostDiffers` shows the cost of the walk in a valuation and the stored cost on the holdings read, until a ledger repair (R11).
- **A Reversal can be booked before its original.** posting R24 allows a `bookedAt` up to 5 minutes after the server clock, and a Reversal is booked at the server's time. account-valuation R5 already counts the two on their own days; R6 makes the cost do the same.
- **The roadmap's caveat on LR3 no longer applies.** LR5 says that until LR3 lands a figure of an External account can differ from the `Holdings` row of today. LR3 and LR4 have landed, so it differs only for a holding that the ledger check lists.
- **The first read of a day now walks every leg of the Account up to that day.** The first valuation run after a long gap values many days, each with one read of the legs. Roadmap §6 leaves a checkpoint out until a holding grows long enough to matter.
- **The worked example of account-valuation has no cost.** Its account was opened by a migration batch whose cost the example does not state. The examples here use their own accounts; that example keeps its figures.
- **A trade between an ex-date and the posting of its entitlement** is multiplied again by the entitlement (account-valuation, "Found while writing"). The cost of such a day is the cost of the legs as booked, and the average cost on the restated quantity inherits the error.
- **An in-kind transfer in brings its cost as a fact.** When the leg of the transfer out is restated later, the leg of the transfer in keeps the cost it was given (roadmap W3). The cost of a day of the receiving Account does not change.
- **Realised gain is one step away.** The release at each step of a cut walk is what a sale of that day realised. It is not returned here (roadmap §6).

Still open, not this slice:

- A cost column on the Adviser Balances Report for a past date ([valuation-history](valuation-history.md))
- A portal view of a valuation of a day with its cost. Accepted as [adviser-portal-valuation-of-a-day](../adviser-portal/adviser-portal-valuation-of-a-day.md) (2026-11-30)
- Unrealised gain in the Account's currency, and a total gain
- Realised gain per sale
- Period close, which would stop the cost of a past day of an External account from changing: LR6. Accepted as [period-close](period-close.md) (2026-11-30)
- A checkpoint for a long holding, and an index for the read

---

## 12. Changes to other docs

Made when this spec was accepted (2026-11-30). Each doc was changed in place.

| Doc | Change |
| --- | --- |
| [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) | §5 LR5: the spec line. §7: Q8 is written as a rule here. §2: "Cost on a past day" and "Ordered walks that exist". §8 row LR5: accepted. §9: the docs this spec changed |
| [valuation-roadmap.md](../roadmaps/valuation-roadmap.md) | §2: "Cost on a past day" is a read. §5 V2, "Also decide": cost on a past day came with this spec. §6 first row: cost and unrealised gain are closed here; tax lots and cost in NZD stay out |
| [account-valuation.md](account-valuation.md) | R17: a line carries cost, average cost and unrealised gain by R9–R16 here; reserved, available, unsettled and transferable quantity stay figures of now. R4, §6 and §7: the quantity comes from the one read of the legs. R13: the cost of a past day of a Custodial account does not change. R21, §5 and §8.1: the five fields. §2 Out and "Still open": closed by this spec. History row |
| [valuation-run.md](valuation-run.md) | R8 and R18: the five fields. R10: a later reverse or ledger replay does not change a stored cost. §5: `StoredValuationLine`. §6: script `0066` and its columns. §2 Out and "Still open": closed by this spec. A History section |
| [valuation-history.md](valuation-history.md) | R18: the report shows no cost column; the figure exists on the valuation line and the report does not show it yet. §2 Out and "Still open". History row |
| [ledger-check.md](ledger-check.md) | §2 Out and "Still open": a walk cut at a day is `WalkAt` here. §5: `HoldingLeg.PairBookedAt`. History row |
| [reverse-in-any-order.md](reverse-in-any-order.md), [backdated-entries.md](backdated-entries.md), [ledger-replay.md](ledger-replay.md) | §2 Out and "Still open": cost on a past day points here. reverse-in-any-order R6: a read as booked shows the cost of the original too |
| [holdings.md](holdings.md) | A note under R14: the cost of a past day is read by the cut walk, not from the row. History row |
| [reports.md](reports.md), [tax-year-events.md](tax-year-events.md), [tax-cost-threshold.md](tax-cost-threshold.md) | None. Cited and unchanged |
| [api-design.md](../api-design.md) | §7.6: the valuation item. §7.18: the stored item. Change log |
| [domain-model.md](../domain-model.md) | §8.22: `ValuationCostStatus`, `PositionCost`, the cost fields and their invariants. §8.23: `StoredValuationLine`. §8.25: `HoldingWalk.WalkAt` and `PairBookedAt`. Change log |
| [database-design.md](../database-design.md) | §11.22: the five columns of `StoredValuationLines`. Change log |
| [glossary.md](../glossary.md) | "Cost of a day", "Average cost" and "Unrealised gain" become accepted. "Position of a day", "Valuation (of an Account)", "Stored valuation" and "Holding walk": the cost of a day. "Ledger replay": cost on a past day is built |
| [features/README.md](README.md), [future-plans.md](../future-plans.md) §9, [README.md](../README.md) | Status: LR5 accepted |

---

## 13. Suggested commits

Removed when the slice landed (2026-11-30). The commits are in git.

---

## 14. History

What changed in this file after it landed. The text of each change is in git (`git log -p -- docs/features/cost-on-a-past-day.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-08 | [customer-statement.md](customer-statement.md) | R27: the Customer statement prints the stored cost of a line (note). Accepted, not landed |
