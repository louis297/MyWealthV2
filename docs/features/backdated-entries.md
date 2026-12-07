---
title: Backdated entries on External accounts
status: accepted
language: en
owner: ""
created: 2026-11-29
last_updated: 2026-12-06
related:
  - ../roadmaps/ledger-replay-roadmap.md
  - ../adr/0022-derived-cost-restated-in-place.md
  - ../future-plans.md
  - ../fixes/ledger-write-guards.md
  - ledger-check.md
  - ledger-replay.md
  - reverse-in-any-order.md
  - posting.md
  - holdings.md
  - buy-sell.md
  - split.md
  - leg-accounts.md
  - custody-modes.md
  - external-caller-numbers.md
  - external-income.md
  - internal-transfers.md
  - fx-conversions.md
  - transaction-source.md
  - account-valuation.md
  - tax-year-events.md
  - ../adviser-portal/adviser-portal-dashboard.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - period-close.md
  - outside-date-booking.md
  - transaction-create-routes.md
---

# Backdated entries on External accounts

Step 3 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §8. It covers roadmap item **LR3** and writes the decision **Q5** (what a backdated entry is checked against) as rules. It answers the three points LR3 left open: posted rows that already fail the check, a Transaction with legs on two Accounts, and whether the response says that later legs were restated. It also answers the two points the specs before it passed on: what an entry dated before a `Split` means ([ledger-check](ledger-check.md), "Found while writing"), and what the Transaction item shows for a restated leg ([ledger-replay](ledger-replay.md) point 12).

On an External account the caller sets `bookedAt` (custody-modes R11). Today such an entry is checked against the position of now only, and a `Sell` takes its released cost from the `Holdings` row of now. So an entry dated in the past can spend cash or sell shares that were not there on its date, and the cost of the holding follows the order of writing. A ledger repair puts the cost right, and the next backdated entry makes it differ again (ledger-replay R35).

This slice closes that. A **backdated entry** is a hand entry on an External account that is booked before activity already posted on its holding or on the cash of its Account. Every hand entry on an External account gets an **entry check**: it is placed in the order of the dates, and it is accepted only when no cash balance and no quantity is below 0 from its own place on. A `Sell`, a `StockOut` and a `Split` take their figures from the holding as it stood at their own place, not from the `Holdings` row. An entry with a security leg ends with a ledger replay of its holding in the same database transaction. From then on the cost of an External holding follows the dates.

New: script `0065_ledger_replay_causes.sql` (one column and three CHECKs on `LedgerReplays`); Domain members `HoldingWalk.PositionAt` and `CashWalkResult.FirstBelowZeroFrom`, the value `HoldingPosition`, two values of `LedgerReplayCause` and `LedgerReplay.CauseTransactionId`; two fields on the Transaction item and one on the ledger replay item. Changed: the handlers of `POST /transactions` (since 2026-12-06 the create routes of [transaction-create-routes.md](transaction-create-routes.md)), `/transactions/transfer`, `/transactions/fx`, `/transactions/dividend` and `/transactions/{id}/reverse`, and the cash reading of the ledger check on External accounts. No route, permission, problem code, domain event, `TransactionType`, port, job or setting. No posted row is changed by a script.

**Status is `accepted` (2026-11-29).** The eighteen points of §11 were confirmed on 2026-11-29, every one as recommended. They are written into the rules. The changes to the docs listed in §12 were made when it was accepted. It is a build contract. Landed 2026-11-29.

Notes from landing:

- §5: `HoldingPosition(Quantity, Cost, FaultBefore, LaterStatedQuantity, Backdated)` and `HoldingWalk.PositionAt` are in `src/Domain/Ledger/HoldingWalk.cs`, with `HoldingWalk.IsStatedQuantity` for the types of R16. `CashWalkResult.FirstBelowZeroFrom` answers none for a Transaction that has no step. `LedgerReplay.Record(plan, …, costCurrency, causeTransactionId)` accepts a `Reversal` with no person, as the CHECK of §6 does.
- §6: the key is `FK_LedgerReplays_Transactions_TenantId_CauseTransactionId` and the index `IX_LedgerReplays_CauseTransactionId`, filtered to `[CauseTransactionId] IS NOT NULL`. The three CHECKs are replaced together, and the step is skipped when `CK_LedgerReplays_CauseTransaction` exists, so the script runs again with no change.
- §7: the helpers are `EntryCashCheck` (R6–R9), `HoldingPositions` (the legs of one holding as `HoldingLeg`s, and `PositionAtAsync`; `LedgerReplays` reads its legs through it too) and `EntryHoldingCheck` (`EnsureWalkable` R17, `EnsureNoLaterStatedQuantity` R16, `EnsureHeld` R13, `EnsureRebuilt` R19), all in `Application/Transactions`. `ILedgerReplays.ReplayHoldingAsync(…, cancellationToken, causeTransactionId)` takes the cause as its last parameter; with one it plans with the sum of the legs as the row and keeps the row as read for `projectionBefore`. `CreateDividend` runs `EntryCashCheck` too; it finds nothing to refuse.
- R8, R35: the entry check runs after the save and before the check of now. An entry that also takes the balance of now below 0 is refused by the check of now, before the save, with `Cash balance cannot become negative.` (`PostBuy`, `PostInternalTransfer` and the conversion read the cash of now), as R35 allows.
- R13: the backdated message names the date of the entry's own `bookedAt`. R19: a fault that the walk without the entry also has is reported as "cannot be walked" with the date of that fault; any other fault as "would leave the holding below zero" with the date of the leg at which the walk breaks.
- R31: `restated` is read per Transaction, Account and Instrument of the records; `postedCost` is the `CostBefore` of the first record and `restatedAt` the `replayedAt` of the last. `ledgerReplay.restatedLegs` sums the records the Transaction caused.
- §9: `/transactions/:id` had no list of security legs. It now has one (D114): the account, the quantity, the cost and the cost currency of each leg, with the restated line under the cost.
- §10: the rows posted before this slice are written by `LedgerChecks/PostedBeforeTheEntryCheck` (`InsertCashAsync`, `InsertSecurityAsync`), which posts through the factories with the cash and the `Holdings` row of now, as the routes did. Besides the ledger check and ledger replay fixtures, two tests post a `Buy` dated before a split, which R16 now refuses, and insert it the same way: `TaxYears/GetCustomerTaxYearTests.AnEntryBackdatedOnTheExternalAccount_ChangesTheNextRead` and `Reports/Tax/CustomerFif/GenerateCustomerFifTests.AnEntryBackdatedAfterTheFirstReport…`. `RepairLedgerTests` example 4 no longer expects its `StockIn` to be refused before the repair: the entry now ends with a ledger replay of its own. The tests are `Ledger/HoldingPositionTests`, `Ledger/BackdatedRebuildTests`, the new cases of `Ledger/CashWalkTests` and `Entities/LedgerReplayTests`, `Transactions/Backdated*Tests`, `Transactions/RestatedItemTests`, `Custody/CustodialNoEntryCheckTests`, the new cases of `LedgerChecks/GetLedgerCheckTests` and `LedgerReplays/GetLedgerReplaysTests`, and `AppliedSchema/LedgerReplayCausesSchemaTests`.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| A hand entry that takes cash, dated in the past | Checked against the cash balance of now | Checked at its own place and at every later step (R8). Refused when one is below 0 |
| A `StockOut` or a `Sell` dated before the shares arrived | Accepted when the quantity of now covers it | Refused: the quantity at its own place decides (R13) |
| The cost a backdated `Sell` or `StockOut` releases | From the `Holdings` row of now | From the holding at its own place (R13) |
| The legs booked after a backdated entry | Keep their cost. The holding differs until a ledger repair | Restated in the same database transaction, with a record (R21) |
| A backdated `Split`, `Bonus` or `Scrip` | The new total is compared with the quantity of now | The new total is the quantity of the holding from that date (R14) |
| An entry dated before a `Split`, `Bonus` or `Scrip` | Accepted. The split keeps its stored change, and the quantity is then wrong | Refused (R16) |
| An entry that adds cash or shares, dated in the past | Accepted | Accepted. It is never refused by the cash check, and it can repair a past that was below 0 (R9, example 4) |
| A hand reverse of a security Transaction on an External account | Posts the Reversal. Later legs keep their cost | The same rules, and then a ledger replay of the holding (R25) |
| A holding or an Account that already fails the check | Listed by the ledger check | Unchanged. No script touches it (R34) |
| A write on a Custodial account | The server books it at its own time | Unchanged (R3) |

The rule that distinguishes this slice: an entry is judged at its own place in the order of the dates, not at the end. What it derives from the holding comes from that place, and what it changes after that place is put right in the same database transaction.

### 1.1 Worked examples

Roadmap W10 asks for worked examples before the spec. The figures are made up; the tests use them as written. All times are UTC. Every Account is an External account in USD and every Instrument is quoted in USD, with no fee. Cost has 4 decimal places; trailing zeros are left off. "Today" is the behaviour before this slice.

**Example 1: a purchase entered late.** Account F1 with `EEE`. The rows as they were written:

| # | `bookedAt` | Transaction | Cash | Cash after | Leg quantity | Leg cost | `Holdings` after |
| --- | --- | --- | --- | --- | --- | --- | --- |
| T1 | 1 Mar 2026 | `TransferIn` | +5,000 | 5,000 | | | |
| T2 | 2 Mar | `Buy` 100 at 10.00 | −1,000 | 4,000 | +100 | +1,000 | 100 / 1,000 |
| T3 | 10 Mar | `Sell` 40 at 15.00 | +600 | 4,600 | −40 | −400 | 60 / 600 |
| T4 | 27 Mar | `Sell` 30 at 14.00 | +420 | 5,020 | −30 | −300 | 30 / 300 |

The entry T5 is a `Buy` of 100 at 16.00 with a `bookedAt` of **5 March**. It takes 1,600 of cash and falls between T2 and T3.

| Step | Transaction | Cash after | Quantity after | Cost after | The leg should carry | Stored |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | T1 | 5,000 | | | | |
| 2 | T2 | 4,000 | 100 | 1,000 | +1,000 | +1,000 |
| 3 | **T5** | 2,400 | 200 | 2,600 | +1,600 | +1,600 |
| 4 | T3, releases 40 of 200: 2,600 × 40 ÷ 200 | 3,000 | 160 | 2,080 | **−520** | −400 |
| 5 | T4, releases 30 of 160: 2,080 × 30 ÷ 160 | 3,420 | 130 | 1,690 | **−390** | −300 |

No cash step from T5 on is below 0, and the walk has no fault, so the entry is accepted. In the same database transaction the ledger replay restates T3 from −400 to −520 and T4 from −300 to −390, and the row reads 130 / 1,690. The record has cause `Entry`, the Transaction T5, `costBefore` 1,900 (the legs as read, T5 included), `costAfter` 1,690, `projectionBefore` 30 / 300 and two leg rows. Today the entry is accepted too, the row reads 130 / 1,900, and the holding is listed by the ledger check until somebody repairs it.

**Example 2: a sale entered late.** Account F2 with `FFF`.

| # | `bookedAt` | Transaction | Cash after | Leg quantity | Leg cost | `Holdings` after |
| --- | --- | --- | --- | --- | --- | --- |
| U1 | 1 Apr 2026 | `TransferIn` 10,000 | 10,000 | | | |
| U2 | 2 Apr | `Buy` 100 at 10.00 | 9,000 | +100 | +1,000 | 100 / 1,000 |
| U3 | 10 Apr | `Buy` 100 at 20.00 | 7,000 | +100 | +2,000 | 200 / 3,000 |
| U4 | 20 Apr | `Sell` 100 at 22.00 | 9,200 | −100 | −1,500 | 100 / 1,500 |

The entry U5 is a `Sell` of 50 at 12.00 with a `bookedAt` of **5 April**. At its own place the holding is 100 / 1,000, so it releases 1,000 × 50 ÷ 100 = 500. Today it would release 750, from the row of now (1,500 × 50 ÷ 100).

| Step | Leg | Quantity after | Cost after | The leg should carry | Stored |
| --- | --- | --- | --- | --- | --- |
| 1 | U2 | 100 | 1,000 | +1,000 | +1,000 |
| 2 | **U5**, releases 50 of 100 | 50 | 500 | −500 | −500 |
| 3 | U3 | 150 | 2,500 | +2,000 | +2,000 |
| 4 | U4, releases 100 of 150: 2,500 × 100 ÷ 150 | 50 | 833.3333 | **−1,666.6667** | −1,500 |

U5 adds cash, so the cash check does not apply. The ledger replay restates U4 from −1,500 to −1,666.6667. The row reads 50 / 833.3333. The record has `costBefore` 1,000, `costAfter` 833.3333, `projectionBefore` 100 / 1,500 and one leg row. U5 itself is not restated: it was posted with the cost the walk gives it.

**Example 3: refused.** Account F3 with `GGG`.

| # | `bookedAt` | Transaction | Cash after | `Holdings` after |
| --- | --- | --- | --- | --- |
| V1 | 1 May 2026 | `TransferIn` 3,000 | 3,000 | |
| V2 | 2 May | `Buy` 100 at 10.00 | 2,000 | 100 / 1,000 |
| V3 | 10 May | `Sell` 100 at 12.00 | 3,200 | no row |
| V4 | 20 May | `Buy` 100 at 11.00 | 2,100 | 100 / 1,100 |
| V5 | 25 May | `TransferIn` 4,000 | 6,100 | 100 / 1,100 |

Each entry below is refused with 400 and writes nothing. Today each is accepted, because the cash of now is 6,100 and the quantity of now is 100.

| Entry | At its own place | Why it is refused |
| --- | --- | --- |
| `StockOut` 60, booked 30 April | Nothing is held | It takes more than was held on its date (R13) |
| `Sell` 50 at 12.00, booked 5 May | 100 held; 50 left after it | V3 on 10 May sells 100 and would find 50 (R19) |
| `TransferOut` 2,500, booked 5 May | Cash 2,000; −500 after it | The cash is below 0 at its own step (R8) |
| `TransferOut` 2,500, booked 15 May | Cash 3,200; 700 after it | V4 on 20 May takes 1,100 and would leave −400 (R8) |

A `TransferOut` of 700 booked 15 May is accepted: the cash runs 2,500, then 1,400 after V4, then 5,400. A `TransferOut` of 2,500 booked 26 May is accepted: nothing is booked after it, and 3,600 is left.

**Example 4: an entry that adds repairs the past.** The Account E3 with `CCC` of [ledger-check](ledger-check.md) example 3, as rows posted before this slice: the `StockIn` C1 of 50 at a cost of 500 on 10 June, the `StockOut` C2 of 20 on 1 June (stored cost −200), the `TransferIn` K1 of 1,000 on 10 June and the `TransferOut` K2 of 400 on 1 June. The ledger check lists the holding with the fault `ReleaseFromNothing`, and the Account for cash below 0 at K2. No script changes them (R34).

- A `StockIn` of 10 at a cost of 100, booked today, is refused: the walk of the holding breaks on 1 June, before the entry, and the entry cannot change that (R17).
- A `TransferIn` of 400 booked 31 May is accepted. An entry that adds cash is never refused by the cash check (R7). The cash then runs 400, 0 after K2, 1,000 after K1, and the ledger check no longer lists the Account.
- A `StockIn` of 20 at a cost of 300 booked 31 May is accepted. The walk is then 20 / 300; C2 releases 20 of 20, so it should carry −300; C1 gives 50 / 500. There is no fault. The ledger replay restates C2 from −200 to −300 and the row stays 50 / 500. The record has `costBefore` 600, `costAfter` 500 and `projectionBefore` 30 / 300. The ledger check no longer lists the holding, and the `StockIn` of the first bullet is then accepted.

**Example 5: a split entered late.** Account F4 with `HHH`.

| # | `bookedAt` | Transaction | Leg quantity | Leg cost | `Holdings` after |
| --- | --- | --- | --- | --- | --- |
| W1 | 2 Jun 2026 | `StockIn` 100, cost 1,000 | +100 | +1,000 | 100 / 1,000 |
| W2 | 20 Jun | `StockIn` 50, cost 900 | +50 | +900 | 150 / 1,900 |
| W3 | 25 Jun | `StockOut` 30 | −30 | −380 | 120 / 1,520 |

The entry W4 is a `Split` with quantity 200 and a `bookedAt` of **10 June**. At its own place the holding is 100, so the leg stores +100. Today it would store +80, the new total less the 120 of now.

| Step | Leg | Quantity after | Cost after | The leg should carry | Stored |
| --- | --- | --- | --- | --- | --- |
| 1 | W1 | 100 | 1,000 | +1,000 | +1,000 |
| 2 | **W4** | 200 | 1,000 | 0 | 0 |
| 3 | W2 | 250 | 1,900 | +900 | +900 |
| 4 | W3, releases 30 of 250: 1,900 × 30 ÷ 250 | 220 | 1,672 | **−228** | −380 |

The ledger replay restates W3 from −380 to −228, and the row reads 220 / 1,672. Three more cases on this holding:

- Before W4 is entered, a `Split` with quantity 100 booked 10 June is refused: 100 is the quantity at its own place (R14). Today it is accepted as a consolidation from 120 to 100.
- After W4, a `StockIn` of 10 at a cost of 100 booked **5 June** is refused: the split of 10 June set the holding to 200, and an entry before it would make that figure mean something else (R16).
- After W4, the same `StockIn` with the exact `bookedAt` of W4 is accepted: of two entries of one instant, the one written later falls later (R4). The walk is then 100, 200, 210 / 1,100, 260 / 2,000, and W3 releases 2,000 × 30 ÷ 260 = 230.7692. W3 is restated from −228 to −230.7692, and the row reads 230 / 1,769.2308.

**Example 6: the entry of example 1 is reversed.** T5 is the Transaction written last on its holding, which the order rule asked for when this slice landed; since [reverse-in-any-order](reverse-in-any-order.md) any Transaction can be reversed when the reverse check holds. The Reversal X1 is booked at the server's time, with a leg of −100 / −1,600 and +1,600 of cash. The walk leaves T5 and X1 out: T2 gives 100 / 1,000, T3 releases 400, T4 releases 300, and the walk ends at 30 / 300. The ledger replay restates T3 from −520 to −400 and T4 from −390 to −300, and the row reads 30 / 300. The record has cause `Reversal`, the Transaction X1, `costBefore` 90 (the legs as read, X1 included), `costAfter` 300 and `projectionBefore` 130 / 1,690. T3 now has two leg rows, in two records: −400 to −520, then −520 to −400. Without the ledger replay after the reverse, T3 and T4 would keep the cost they got for T5, and the row would read 30 / 90.

**Example 7: a correction.** Account F5, cash only. The `TransferIn` Y1 of 3,000 is booked 1 July. A `TransferOut` Y2 of 2,000 is entered with a `bookedAt` of 5 July; the amount is a mistake. It is reversed on 29 November: the Reversal is booked that day (posting R11). The right entry, a `TransferOut` of 1,500 booked 5 July, is then accepted. The entry check leaves Y2 and its Reversal out (R6), so the cash runs 3,000, then 1,500. Read as booked, the cash would run 3,000, 1,000, then −500 until 29 November, and the correction would be refused.

What the examples show:

- **The place, not the end.** An entry is refused for what the Account or the holding held on its date and after it, whatever is held now (example 3).
- **The figures of its own place.** A sale releases the average of its own date, and a split states the quantity of its own date (examples 2 and 5).
- **The cost follows the dates at once.** Every leg the entry changes is restated in the same database transaction, and the ledger check has nothing to list afterwards (examples 1, 2 and 5).
- **Only what takes is checked for cash.** An entry that adds cash is never refused, and it can repair a past that was below 0 (example 4).
- **A fact is not restated.** A `Split` keeps the change it stored. So an entry before it is refused (example 5).
- **The posted figure is never lost.** The leg rows of T3 form a chain back to the cost it was posted with (example 6; ledger-replay R24).
- **A mistake that was reversed does not block its correction** (example 7).

---

## 2. Scope

**In**

- Domain: `HoldingWalk.PositionAt` with `HoldingPosition`; `CashWalkResult.FirstBelowZeroFrom`; `LedgerReplayCause.Entry` and `LedgerReplayCause.Reversal`; `LedgerReplay.CauseTransactionId`
- Database: script `0065_ledger_replay_causes.sql`
- Application: the entry check and the ledger replay in the steps the create commands of transaction-create-routes share (`HandEntry`), `CreateInternalTransfer`, `CreateFxConversion` and `CreateDividend`; the ledger replay in `ReverseTransaction`; `LedgerReplays.ReplayHoldingAsync` takes the Transaction that causes it; the cash reading of `LedgerChecks` on External accounts
- HTTP: no route. New 400s on the create routes under `/transactions`; two fields on the Transaction item; one field on the ledger replay item
- Adviser Portal: the label of the split form and two lines on the Transaction page (§9)
- Tests listed in §10

**Out**

- A write on a Custodial account. The server books it at its own time, and its checks of now stay (R3). Booking a flow at its outside date is roadmap LR7, which is not opened (Q11)
- The reversal order rule. This slice left it as it was; it went with [reverse-in-any-order](reverse-in-any-order.md) (accepted 2026-11-29)
- A check of a reverse along a walk, and the `bookedAt` of a Reversal: [reverse-in-any-order](reverse-in-any-order.md) (R26, R27)
- Cost on a past day: [cost-on-a-past-day](cost-on-a-past-day.md) (LR5, accepted 2026-11-30). A date before which nothing is written: [period-close](period-close.md) (LR6, accepted 2026-11-30), which bounds R5
- Changing or removing a posted row that already fails the check (R34)
- Restating a fact: the change a `Split` stored, a quantity, a cash amount, a fee, an FX rate, a tax amount (ledger-replay R3)
- Restating a stored result of the past: a stored report execution keeps its file (ledger-replay R19)
- The valuation of a past day. It reads the ledger as booked, as today (account-valuation R5)
- The Transactions the seeds and the platform-side flows build through the Domain factories (R3)
- Review of a backdated entry by a second person (roadmap §6)
- A TenantAdmin or Adviser reader of the ledger replay records. They see the two fields of the Transaction item (R31)
- A problem code for a refusal (§11, point 14)
- The Customer Portal

---

## 3. Stories

1. As an Adviser I enter a trade I forgot, with its real date, on an External account. The cost of the later sales is put right at once, and I see which sales changed.
2. As an Adviser I cannot enter a withdrawal or a sale dated before the money or the shares arrived (400), also when the account holds enough today.
3. As an Adviser I enter a deposit or a purchase I forgot, with its real date, and it is accepted whatever was posted after it.
4. As an Adviser I enter a split I forgot, with its real date and the quantity the holding had from that date.
5. As an Adviser I reverse an entry I made by mistake and enter it again, and the mistake does not stand in the way.
6. As a SystemAdmin I read, in the ledger replay records, which entry or which reverse caused a restatement.
7. As a developer I work an entry out by hand on a worksheet and get the refusal or the figures the platform gives.
8. As an Adviser on a Custodial account nothing changes for me.

---

## 4. Rules

### 4.1 Which writes, and the place of an entry

| ID | Rule |
| --- | --- |
| R1 | **Access.** No route, policy or permission is added. The create routes and reverse keep every rule of the specs that own them (posting R1–R7, R21–R24; leg-accounts R6–R8; custody-modes R5–R11). The checks of this spec run in the handler, inside the database transaction, after every leg account is locked (leg-accounts R11) and after the checks that exist today. An Account the caller cannot see is still 404. |
| R2 | **Which writes.** The entry check covers every hand entry on an External account: the 13 create routes of [transaction-create-routes.md](transaction-create-routes.md) (`POST /transactions/transfer-in` and the others, R4 there), `POST /transactions/transfer`, `POST /transactions/fx` and `POST /transactions/dividend`. These are the create routes on which the caller sets `bookedAt` (custody-modes R11). It applies to every caller, a SystemAdmin too, and to every entry, backdated or not: for an entry with nothing booked after it, the check is the check of now (R8, R13). |
| R3 | **Not covered.** A write on a Custodial account is not checked along a walk and causes no ledger replay: the server sets its `bookedAt` after the Account lock (custody-modes R10, R12), and posting R9 and holdings R13 hold for it as they are. The `Transaction` factories do not change and do not run the check: the seeds and the platform-side flows build Transactions directly (custody-modes R7, R13), as in [ledger-write-guards](../fixes/ledger-write-guards.md) Decision 7. Since [outside-date-booking](outside-date-booking.md) (accepted 2026-11-30) one case is covered on a Custodial account: a flow's Transaction booked on its outside date is checked along the cash as booked and the walk of its holding before it is placed, and a fill or an in-kind transfer booked there ends with a ledger replay of its holding (its R16–R22). |
| R4 | **The place of an entry.** The order is that of the walks (ledger-check R4): `bookedAt`, then the internal Transaction id. A new Transaction gets the highest id. So an entry falls after every posted Transaction with the same or an earlier `bookedAt`, and before every posted Transaction with a later one. Of two entries of one instant, the one written later falls later. To fund an entry of the same instant, an earlier entry must be written first or dated earlier. |
| R5 | **Backdated entry.** An entry is **backdated** on a holding, or on the cash of an Account, when a Transaction that the walk counts there is booked later than it. How far back an entry is dated is bounded only by the close date of its Tenant: a `bookedAt` in the closed period → 400 `errors.BookedAt` ([period-close](period-close.md) R14, accepted 2026-11-30). An entry dated before its Account was created on the platform is accepted: an External account records an account held elsewhere, which can be older than its record here. `bookedAt` keeps the rules of posting R24. |

### 4.2 The cash check

| ID | Rule |
| --- | --- |
| R6 | **What is walked.** The cash of one Account in the order of R4, one step per Transaction: the sum of its cash legs on the Account, of every role (ledger-check R14). A reversed Transaction and its Reversal are left out (roadmap Q2), as in the holding walk. This is not the reading "as booked" of ledger-check R15. A reverse by hand on an External account is a correction of a mistake, and its Reversal is booked at the server's time, long after the original. Read as booked, the mistake would stand in the past until the day it was reversed and would refuse its own correction (example 7). |
| R7 | **Which entry is checked.** An entry whose step on the Account is below 0: it takes cash. A `TransferOut`, a `CloseOut`, a `Buy`, an `Interest` with a negative amount, and the from side of a transfer or a conversion. An entry whose step is 0 or more is never refused by the cash check, wherever it is dated: it lowers no balance. A hand `Dividend` and an `Interest` with tax add their net, which is `≥ 0` (external-income R7), so neither can be refused. |
| R8 | **The check.** With the entry in its place, the balance after its own step and after every later step is `≥ 0`. Else 400, and nothing is written. For an entry with nothing booked after it, its own step is the last one and the check is posting R9. |
| R9 | **Steps before the entry are not read.** A step below 0 that is earlier than the entry's place does not refuse it; the entry did not cause it and cannot change it. A step below 0 after its place refuses an entry that takes cash, also when that step was below 0 before: the entry would lower it further. It never refuses an entry that adds cash, so a deposit dated before such a step repairs it (example 4). |
| R10 | **Two Accounts.** A transfer and a conversion have a cash leg on two Accounts. Each Account has its own walk and is judged by its own leg. The from Account is checked (R7, R8). The to Account receives cash and is not. Both rows are locked, as today (leg-accounts R11). Both Accounts are External (custody-modes R8). |
| R11 | **The rules of now stay.** posting R9 still holds after every write. The decimal places of an amount (posting R8), the cash `Opening` rule (posting R19) and the `CloseOut` rule (posting R17) are unchanged: a `CloseOut` still equals the balance of now, and it is checked along the walk like any entry that takes cash. |

### 4.3 The position at the entry's place

| ID | Rule |
| --- | --- |
| R12 | **Position.** The **position** of a holding at the place of an entry is the quantity and the cost of its holding walk (ledger-check R3–R13) after every leg that falls before the entry (R4). It is read under the Account lock. The walk works the cost out itself, so the position does not depend on a stored cost that differs. |
| R13 | **`Sell` and `StockOut`.** The quantity must not exceed the quantity of the position; nothing held → 400 (buy-sell R14, now at the entry's place). The released cost is `AverageCost.Release(cost of the position, quantity, quantity of the position, 4)` (ledger-check R10). The `Holdings` row is not read for either. For an entry that is not backdated the position is the row, and nothing changes. |
| R14 | **`Split`, `Bonus` and `Scrip`.** The body's `quantity` is the new total of the holding from the entry's `bookedAt`. The leg stores the new total less the quantity of the position. The position must hold a quantity above 0, and the new total must differ from it (split R10, R11, now at the entry's place). The cost of the leg is 0, as today (split R12). |
| R15 | **`Buy`, `StockIn` and `OpeningHoldings`** take nothing from the position: their quantity and cost are the caller's (buy-sell R11, holdings R9). `OpeningHoldings` is still the first security activity written for each of its Instruments on the Account (holdings R11), so it is never backdated on a holding. |
| R16 | **Before a `Split`, `Bonus` or `Scrip`.** An entry with a security leg that falls before a `Split`, `Bonus` or `Scrip` leg which the walk of its holding counts → 400. Nothing is written. Such a leg stores a change of quantity that was worked out from a stated total (R14), and the change is a fact that nothing restates (roadmap W2). An entry before it would leave a quantity that neither the caller nor the split stated (ledger-check, "Found while writing"). The way through is to reverse the later entry, enter this one, and enter the later one again. An entry of the same instant falls after it and is accepted (R4). |
| R17 | **A fault before the entry.** When the holding walk has a fault at a leg that falls before the entry (ledger-check R11), the position has no cost and the entry cannot remove the fault → 400. Nothing is written. |

### 4.4 The holding check and the ledger replay

| ID | Rule |
| --- | --- |
| R18 | **A ledger replay in the same database transaction (roadmap W5).** After the Transaction and its legs are written, the handler runs a ledger replay of each holding the entry has a security leg on (ledger-replay R15), under the Account lock it already holds. The replay takes the place of the projection upsert of holdings R14: it plans from every security leg of the holding, the new one included, and writes the `Holdings` row last. |
| R19 | **The holding check.** An entry is accepted only when the walk of its holding has no fault after it: the plan is not `Fault` (ledger-replay R9). A fault at a later leg means that the entry took a quantity which a later leg needs (example 3). A fault that was there before the entry, and that the entry does not remove, refuses it too (example 4). A plan that is `Unbalanced` (ledger-replay R10) also refuses it. Each → 400; the Transaction is not written. This is where the rule "no quantity below 0 at any step" of roadmap Q5 lives; it is stricter than Q5 (§11, point 4). |
| R20 | **Nothing to restate.** When no leg differs, the `Holdings` row is written from the sum of the legs, as before this slice, and no record is written (ledger-replay R25). This is every entry that is not backdated on a holding that agrees, and a backdated entry with no releasing leg after it. |
| R21 | **Restated legs.** When a leg differs, each one is restated to the cost the walk says it should carry (ledger-replay R3–R5), the row is written, and one record is added with the entry as its cause (R28). The replay covers the whole holding. A leg that differed before the entry is restated with the others, so a holding that the ledger check listed as `CostDiffers` is rebuilt by the next entry on it. |
| R22 | **The new leg is not restated.** The entry's own releasing leg was posted with the cost of R13, which is the cost the walk gives it. It has no leg row in the record it causes. |
| R23 | **Afterwards.** After an accepted entry with a security leg, the ledger check of its holding answers `Agrees` with `projectionAgrees` `true` (ledger-replay R14). A holding on an External account that is written through the routes then never comes to differ, and never gets a fault. |
| R24 | **Cost only (roadmap W6, W8).** A restated Transaction keeps its cash, its fee, its FX rate, its tax and its `bookedAt`. No stored result of the past is restated, and nothing but the two fields of R31 says that a figure changed (ledger-replay R19). The entry raises `TransactionPosted` as today; the replay raises no event. |

### 4.5 Reverse

| ID | Rule |
| --- | --- |
| R25 | **A ledger replay after a hand reverse.** `POST /transactions/{id}/reverse` of a Transaction with a security leg on an External account posts the Reversal by the rules of posting R11 and then, in the same database transaction, runs a ledger replay of each of those holdings, as in R18. The pair is left out of the walk, so the legs that were restated because of the original get the cost of the walk without it (example 6). The record has the cause `Reversal` and the Reversal as its Transaction. Since [reverse-in-any-order](reverse-in-any-order.md) (accepted 2026-11-29) the original need not be the latest security activity, and the same replay follows a reverse on a Custodial account and a flow's reverse (its R4, R18). |
| R26 | **A reverse on a holding with a fault.** Changed 2026-11-29 ([reverse-in-any-order](reverse-in-any-order.md) R10, R19): a reverse whose plan is `Fault` or `Unbalanced` is refused with 400 and nothing is written; a reverse that removes the fault is accepted. Before that, the Reversal stood, the row was written from the sum of the legs, and no leg was restated. That held while only the last Transaction written on a holding could be reversed: such a reverse could bring back a fault that was there and could not make a new one. |
| R27 | **The cash of a reverse.** The balance of now stays `≥ 0` (posting R11). A Reversal is booked at the server's time and is not placed in the past. Since [reverse-in-any-order](reverse-in-any-order.md) (R13–R18) a hand reverse on an External account that takes cash is also checked along the cash walk, after the place of the original, and a reverse on a Custodial account of a Transaction with a security leg causes a ledger replay too. A reverse of a Transaction with cash legs only causes none. |

### 4.6 The record and the reads

| ID | Rule |
| --- | --- |
| R28 | **Cause.** `LedgerReplayCause` gains `Entry` (a hand entry, R21) and `Reversal` (a hand reverse, R25). A record with one of them names the Transaction that caused it, `CauseTransactionId`: the entry, or the Reversal. A `Repair` names none (ledger-replay R26). The person is the caller of the entry or the reverse. Since [outside-date-booking](outside-date-booking.md) (accepted 2026-11-30) `Entry` also names a flow's Transaction booked on its outside date on a Custodial account; such a record has no person (its R23). |
| R29 | **The figures of the record** are those of ledger-replay R20, read after the legs of the cause were written. `quantity` and `costBefore` are the sums over the legs, the new leg included, each at the cost it stored before the replay. `costAfter` is the cost of the walk. `projectionBefore` is the `Holdings` row before the entry or the Reversal was written, or none: it does not count the new leg. `replayedAt` is the platform time. |
| R30 | **Ledger replay reads.** The item of `GET /ledger-replays` and `GET /ledger-replays/{id}` gains `causeTransactionId`: the `PublicId` of the Transaction, or `null` for a `Repair`. `cause` is `Repair`, `Entry` or `Reversal`. The routes and their filters are unchanged (ledger-replay R37, R38). The two reads are read by a SystemAdmin and by a TenantAdmin of the Tenant ([tenant-admin-ledger-reads](tenant-admin-ledger-reads.md) R1, R9, R10). |
| R31 | **Transaction item.** Two fields, on `GET /transactions` and `GET /transactions/{id}`, for every caller who can read the Transaction. `security[].restated` is `null`, or `{ postedCost, restatedAt }` on a leg that a ledger replay of any cause has restated: the cost the leg was posted with, and the time of its last restatement (ledger-replay R24). `cost` is the cost the leg stores now. `ledgerReplay` is `null`, or `{ restatedLegs }` on a Transaction that caused a ledger replay: the number of legs it restated. Neither field carries the id of a record. The records are read by a SystemAdmin and by a TenantAdmin of the Tenant, who finds the records of a holding with the filters `accountId` and `instrumentId` ([tenant-admin-ledger-reads](tenant-admin-ledger-reads.md) R14). |
| R32 | **Response and idempotency.** Create and reverse still answer `201 { "id" }` (posting R2). The response does not say that legs were restated; the item does (R31). A replay of the same `Idempotency-Key` returns the original id and runs no check and no ledger replay again. A refused request stores no idempotency record, as every 400 of these routes. |
| R33 | **The ledger check.** On an External account the cash walk of the ledger check leaves a reversed pair out, as R6 does. On a Custodial account it stays as booked (ledger-check R15), where a flow reverses its own write as an event of its own day. The entry check and the ledger check then read the cash of an External account the same way. |

### 4.7 Existing data and refusals

| ID | Rule |
| --- | --- |
| R34 | **Existing data.** No posted row is changed or removed by this slice, and the script touches no Transaction. An Account whose cash was below 0 at a step, and a holding whose walk has a fault, stay as they are ([ledger-write-guards](../fixes/ledger-write-guards.md) Decision 8) and stay listed by the ledger check. A holding that differs is rebuilt by a ledger repair or by the next entry on it (R21). Existing records keep the cause `Repair` and no Transaction. A fault or a cash balance below 0 in a period that is closed and stored for an External account stays for good: the close date cannot move back before a stored day ([closed-day-valuations](closed-day-valuations.md) R18). |
| R35 | **Refusals.** Every refusal of this spec is a 400 with the message of the table below under the empty `errors` key, as the `≥ 0` refusals of posting are. No problem code. Nothing is written. A date in a message is the UTC date of the `bookedAt` of the step it names. When two rules refuse one entry, which message the response carries is not fixed. |

Messages of R35:

| Rule | Case | Message |
| --- | --- | --- |
| R8 | The step below 0 is the entry's own and nothing is booked after it | `Cash balance cannot become negative.` (as today) |
| R8 | Any other step from the entry's own on | `The cash balance would be below zero on 2026-05-20 (UTC).` |
| R13 | The entry is not backdated | `Quantity cannot exceed the holding quantity.` (as today) |
| R13 | The entry is backdated | `Quantity cannot exceed the quantity held on 2026-04-30 (UTC).` |
| R14 | Nothing held at its place; the new total equals the quantity at its place | `A holding must already exist.` and `New quantity must differ from the current quantity.` (as today) |
| R16 | A later `Split`, `Bonus` or `Scrip` | `A split, bonus or scrip booked on 2026-06-10 (UTC) set this holding to a stated quantity. Reverse it, enter this transaction, then enter it again.` |
| R17, R19 | A fault that was there before the entry | `The history of this holding cannot be walked from 2026-06-01 (UTC). Enter the missing earlier transaction, or reverse the one booked then.` |
| R19 | A fault the entry causes at a later leg | `This entry would leave the holding below zero on 2026-05-10 (UTC).` |
| R19 | `Unbalanced` | `This holding cannot be rebuilt: a reversed transaction and its reversal do not cancel.` |

Policies: none added. `transactions.create` covers the five routes, as today.

---

## 5. Domain

The walks are in `src/Domain/Ledger`. No aggregate is added.

| Type | Kind | Change |
| --- | --- | --- |
| `HoldingWalk` | Static (existing) | New member `PositionAt(legs, bookedAt)` → `HoldingPosition`: the walk of ledger-check R4–R13, cut after every leg whose `BookedAt` is not later than `bookedAt` (R4, R12). It reads no clock and no store |
| `HoldingPosition` | Value (new) | `Quantity`; `Cost`, `null` when the walk has a fault before the place; `FaultBefore`, that fault or none (R17); `LaterStatedQuantity`, the first walked `Split`, `Bonus` or `Scrip` leg after the place, or none (R16); `Backdated`, whether a walked leg falls after the place (R5) |
| `CashWalkResult` | Value (existing) | New member `FirstBelowZeroFrom(transactionId)`: the first step at or after the step of that Transaction whose balance is below 0, or none (R8) |
| `CashWalk` | Static (existing) | No change. It walks the legs it is given; the caller leaves a reversed pair out or not (R6, R33) |
| `LedgerReplayCause` | Enum (existing) | New values `Entry = 1`, `Reversal = 2` |
| `LedgerReplay` | Aggregate (existing) | New `CauseTransactionId?`. `Record` takes it and refuses an `Entry` or a `Reversal` without one, a `Repair` with one, and an `Entry` with no person |
| `Transaction` | Aggregate (existing) | No change. `PostSell`, `PostStockOut` and `PostSplit` already take the quantity and the cost of the holding as parameters; Application passes the position (R13, R14). `Reverse` is unchanged |
| `HoldingRebuild`, `HoldingCheck`, `AverageCost`, `Holding` | Existing | No change |

```text
entry check, one hand entry on an External account
  place           after every posted Transaction with bookedAt <= its own             (R4)
  cash            walk of the Account, reversed pairs left out;                       (R6)
                  when its step < 0: no balance < 0 from its own step on              (R7, R8)
  position        the holding walk cut at its place                                   (R12)
  Sell, StockOut  quantity <= position.quantity; release from the position            (R13)
  Split ...       leg = new total - position.quantity                                 (R14)
  refused         a Split, Bonus or Scrip after its place; a fault before it          (R16, R17)

after the legs are written, per holding                                               (R18)
  plan            HoldingRebuild.Plan over every leg, the new one included
  Fault, Unbalanced   400                                                             (R19)
  no leg differs      the row from the legs; no record                                (R20)
  a leg differs       restate; the row; the record with cause Entry                   (R21)
```

Invariants:

- The position at the place of an entry with nothing booked after it equals the sum of the legs, and the `Holdings` row, when the holding agrees.
- An entry that passes R13 and R19 gives a holding walk with no fault.
- A plan made from the legs after an accepted entry and its restatements is `Unchanged`.
- A cash walk with an entry whose step is `≥ 0` has no step below 0 that it did not have without the entry.
- `PositionAt` and `FirstBelowZeroFrom` change no input.

Domain events: none added.

[domain-model.md](../domain-model.md) §8.25 and §8.26 got these members when this spec was accepted (§12).

---

## 6. Database

Forward only. Do not add EF migrations.

### 6.1 Script `0065_ledger_replay_causes.sql`

| Table | Change | Index / FK |
| --- | --- | --- |
| `LedgerReplays` | Add `CauseTransactionId int NULL`: the entry or the Reversal that caused the ledger replay (R28) | FK `(TenantId, CauseTransactionId)` → `Transactions (TenantId, Id)`, RESTRICT. Index `(CauseTransactionId)`, filtered to rows where it is set, for the `ledgerReplay` of the item (R31) |
| `LedgerReplays` | `CK_LedgerReplays_Cause` is replaced: 0–2 | |
| `LedgerReplays` | `CK_LedgerReplays_RanBy` is replaced: `RanByUserId` is not null when `Cause` is 0 or 1. A `Reversal` by hand has a person too; the CHECK leaves room for a flow that reverses its own write (roadmap LR4) | |
| `LedgerReplays` | New `CK_LedgerReplays_CauseTransaction`: `CauseTransactionId` is null when `Cause = 0` and not null when `Cause` is 1 or 2 | |
| `LedgerReplayLegs`, `Transactions`, `TransactionSecurityLegs`, `TransactionCashLegs`, `Holdings` | None | |

No back-fill: every existing row has `Cause = 0` and no Transaction. The script is safe to run again.

The entry check adds no table and no column. It reads `TransactionCashLegs` and `TransactionSecurityLegs` with their `Transactions` (`Id`, `BookedAt`, `Type`, `ReversedByTransactionId`) for one Account or one holding. No index is added for it (§11, "Found while writing").

[database-design.md](../database-design.md) got the column, the CHECKs and the script when this spec was accepted (§12).

---

## 7. Application use cases

The names of new helpers are working names; the landing notes fix them.

| Kind | Name | Change |
| --- | --- | --- |
| Command | The create commands of [transaction-create-routes.md](transaction-create-routes.md) §7, in the steps they share (`HandEntry`) | On an External account: the position at the entry's place for a `Sell`, a `StockOut`, a `Split`, a `Bonus` and a `Scrip`, in place of the `Holdings` row (R12–R14); R16 and R17 before the factory is called; after the save, the ledger replay of R18–R21 in place of `HoldingProjection.SyncAsync`; then the cash check (R6–R9) beside the check of now |
| Command | `CreateInternalTransfer`, `CreateFxConversion` | Between two External accounts: the cash check on the from Account (R10) |
| Command | `CreateDividend` | No check can refuse it (R7). A test proves that a backdated dividend is accepted and changes no other row |
| Command | `ReverseTransaction` | On an External account, for an original with a security leg: after the save, the ledger replay of R25 in place of `HoldingProjection.SyncAsync`; on `Fault` or `Unbalanced` the row is written as today (R26) |
| Service | `LedgerReplays` (existing) | `ReplayHoldingAsync` takes the Transaction that causes the replay, or none. With one, it does not compare the `Holdings` row, which the new leg has made stale: it plans as if the row agreed, writes the row from the legs when nothing is restated (R20), and records the row it read as `projectionBefore` (R29). On `Fault` or `Unbalanced` it writes nothing and answers the plan; the caller decides (R19, R26). A ledger repair calls it with no Transaction and is unchanged |
| Static | `EntryCashCheck` (new, `Application/Transactions`) | R6–R9 for one Account and one saved Transaction: reads the cash legs of the Account with a reversed pair left out, calls `CashWalk.Walk` and `FirstBelowZeroFrom`, and throws the 400 of R35 |
| Static | `HoldingPositions` (new, `Application/Transactions`) | R12: reads the security legs of one holding as `HoldingLeg`s under the lock and calls `HoldingWalk.PositionAt` |
| Service | `LedgerChecks` (existing) | The cash legs of an External account are read with a reversed pair left out (R33) |
| Query | `GetTransactions`, `GetTransactionById` | The two fields of R31, read from `LedgerReplayLegs` and `LedgerReplays` for the Transactions of the page |
| Query | `GetLedgerReplays`, `GetLedgerReplayById` | `causeTransactionId` (R30) |

Where each rule lives:

| Rule | Where |
| --- | --- |
| The place, the position, a later stated quantity, a fault before (R4, R12, R16, R17) | `HoldingWalk.PositionAt` |
| The first step below 0 from a step on (R8) | `CashWalkResult.FirstBelowZeroFrom` |
| The quantity test, the release and the change of a split (R13, R14) | The existing `Transaction` factories, given the position |
| The outcome of the holding check (R19–R21) | `HoldingRebuild.Plan` |
| Which entry is checked, the reading of cash, the messages (R6, R7, R35) | `EntryCashCheck` and the handlers |
| The replay with its cause, the record (R18, R25, R28, R29) | `LedgerReplays` |
| External only (R2, R3) | The handlers, by the custody mode of the leg accounts, where `BookedAtByCustody` already branches |

Why the replay takes the place of the projection upsert: between the write of the new leg and the restatement of the later ones, the legs can sum to a cost below 0, and `Holding` refuses such a row. An example: a `Buy` of 100 at a cost of 1,000, then a `Buy` of 110 at a cost of 110, then a `Sell` of 100 that released 528.5714 from the row of 210 / 1,110. A `Sell` of 100 is now entered with a date between the two purchases. At its place the holding is 100 / 1,000, so it releases 1,000. The legs then sum to 10 / −418.5714. The walk ends at 10 / 10, because the later `Sell` should carry −100. So the restated legs are saved first, and the row is written from them.

A refused request stores no idempotency record: every check throws inside the command's database transaction.

---

## 8. API

No route is added. Rules of this spec on existing routes:

| Method | Route | Rule from this spec |
| --- | --- | --- |
| POST | `/transactions` | On an External account: the entry check (R6–R19) and the ledger replay (R18–R21) |
| POST | `/transactions/transfer`, `/transactions/fx` | Between two External accounts: the cash check on the from Account (R10) |
| POST | `/transactions/dividend` | Covered, and never refused by it (R7) |
| POST | `/transactions/{id}/reverse` | On an External account: the ledger replay after the Reversal (R25–R27) |
| GET | `/transactions`, `/transactions/{id}` | `security[].restated` and `ledgerReplay` (R31) |
| GET | `/ledger-replays`, `/ledger-replays/{id}` | `cause` `Entry` and `Reversal`; `causeTransactionId` (R30) |
| GET | `/tenants/{tenantId}/ledger-check` | The cash of an External account with a reversed pair left out (R33) |

### 8.1 Bodies

This spec does not change the create bodies; they are those of [transaction-create-routes.md](transaction-create-routes.md) §8.1. The entry T5 of example 1, `POST /transactions/buy`:

```json
{
  "accountId": "<F1 publicId>",
  "instrumentId": "<EEE publicId>",
  "quantity": 100,
  "price": 16.00,
  "bookedAt": "2026-03-05T01:00:00Z"
}
```

It answers `201 { "id": "<T5 publicId>" }`. The item of T5 then carries (other fields as posting §8.1):

```json
{
  "id": "<T5 publicId>",
  "type": "Buy",
  "bookedAt": "2026-03-05T01:00:00Z",
  "security": [
    { "accountId": "<F1 publicId>", "customerId": "<customer publicId>", "instrumentId": "<EEE publicId>", "quantity": 100, "cost": 1600.00, "costCurrency": "USD", "restated": null }
  ],
  "ledgerReplay": { "restatedLegs": 2 }
}
```

The item of T3, a leg it restated:

```json
{
  "id": "<T3 publicId>",
  "type": "Sell",
  "bookedAt": "2026-03-10T01:00:00Z",
  "security": [
    {
      "accountId": "<F1 publicId>",
      "customerId": "<customer publicId>",
      "instrumentId": "<EEE publicId>",
      "quantity": -40,
      "cost": -520.00,
      "costCurrency": "USD",
      "restated": { "postedCost": -400.00, "restatedAt": "2026-11-30T02:10:00Z" }
    }
  ],
  "ledgerReplay": null
}
```

`GET /ledger-replays/{id}`, the record of example 1:

```json
{
  "id": "<ledger replay publicId>",
  "tenantId": "<tenant publicId>",
  "account": { "id": "<F1 publicId>", "name": "F1", "customerId": "<customer publicId>", "custodyMode": "External", "currency": "USD" },
  "instrument": { "id": "<EEE publicId>", "symbol": "EEE", "name": "Echo Ltd", "quoteCurrency": "USD" },
  "cause": "Entry",
  "causeTransactionId": "<T5 publicId>",
  "replayedAt": "2026-11-30T02:10:00Z",
  "ranBy": { "id": "<user publicId>", "name": "Alex Adviser" },
  "quantity": 130,
  "costCurrency": "USD",
  "costBefore": 1900.00,
  "costAfter": 1690.00,
  "projectionBefore": { "quantity": 30, "cost": 300.00 },
  "restatedLegs": 2,
  "legs": [
    { "transactionId": "<T3 publicId>", "bookedAt": "2026-03-10T01:00:00Z", "type": "Sell", "quantity": -40, "costBefore": -400.00, "costAfter": -520.00 },
    { "transactionId": "<T4 publicId>", "bookedAt": "2026-03-27T01:00:00Z", "type": "Sell", "quantity": -30, "costBefore": -300.00, "costAfter": -390.00 }
  ]
}
```

After the reverse of example 6, T3 stores −400 again and still has `restated`, with `postedCost` −400 and the time of the second restatement: the field says that the leg has records, not that its cost differs from the posted one.

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`, no problem `code`), with the messages of R35 under the empty `errors` key.

| Case | Response |
| --- | --- |
| An entry that takes cash and leaves a step below 0 from its own on | 400 |
| A `Sell` or a `StockOut` of more than was held at its place | 400 |
| A `Split`, `Bonus` or `Scrip` with nothing held at its place, or with the quantity of its place | 400 |
| An entry with a security leg that falls before a `Split`, `Bonus` or `Scrip` of its holding | 400 |
| An entry on a holding whose walk has a fault after it, or cannot be rebuilt | 400 |

Cross-tenant or wrong-collection id → **404**, not 403, before any rule of this spec is evaluated.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

Page contract: [adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md). It got the rows below when this spec was accepted (§12).

**Adviser Portal**

- The transaction, transfer and convert forms of an External account already show the sentence of a 400 under the empty `errors` key. The new refusals need no change there.
- The `Split`, `Bonus` and `Scrip` form (D12) labels its quantity "New total quantity from the booked date", with the help text "The quantity the holding had after this event, on the date you book it." The form does not compare the value with the quantity held now.
- `/transactions/:id`: a security leg with `restated` shows "Cost restated. Posted as 400.00." under its cost. A Transaction with `ledgerReplay` shows "This entry changed the cost of 2 later sales." (or "This reversal changed …" on a Reversal). The transactions list shows no mark. For a TenantAdmin a restated leg, and each security leg of a Transaction with `ledgerReplay`, has a link "Ledger replay records" to the records of its holding ([adviser-portal-ledger-check](../adviser-portal/adviser-portal-ledger-check.md) LC17, accepted 2026-11-30).
- Both rows apply on a Custodial account too: a fill or an in-kind transfer booked on its outside date can restate a later sale ([outside-date-booking](outside-date-booking.md) R22, R23). The sentence names the flow: "This trade" on a Transaction with `execution`, "This transfer" on one with `inKindTransfer` ([adviser-portal-outside-date](../adviser-portal/adviser-portal-outside-date.md), accepted 2026-11-30).

**Customer Portal**

None. It does not show the cost of a leg.

### 9.1 Seeds and hosting

No change to `TestSeed`, the demo seed, AppHost or the VPS. The seeds build their Transactions through the Domain factories and are not checked (R3). No ledger replay runs at start-up.

---

## 10. Tests

| Project | Assert |
| --- | --- |
| Domain.UnitTests (`Ledger/HoldingPositionTests`) | The position of each example: 100 / 1,000 for U5, nothing for the `StockOut` of example 3, 100 for W4. A leg of the same instant falls before the place; a later one after it. `Backdated` for a later leg, and not for a later reversed pair. `LaterStatedQuantity` for a later `Split`, `Bonus` and `Scrip`, not for one of the same instant and not for a reversed one. `FaultBefore` with a `null` cost for example 4 at a place after C2, and none at a place before it. The position is worked out from the walk when a stored cost differs. An empty input gives 0 / 0 |
| Domain.UnitTests (`Ledger/CashWalkTests`) | `FirstBelowZeroFrom`: the entry's own step and a later step of example 3; none for the two accepted entries; a step below 0 before the Transaction is not answered; a step at exactly 0 is not below 0 |
| Domain.UnitTests (`Ledger/HoldingRebuildTests`, `LedgerExamples`) | The plans of examples 1, 2, 4, 5 and 6 from their legs, with the restatements and the figures before and after. The example of §7: legs that sum to 10 / −418.5714 give `Rebuilt` with one restatement to −100 and 10 / 10 after |
| Domain.UnitTests (`Entities/LedgerReplayTests`) | `Record` with cause `Entry` and with `Reversal` keeps the Transaction. It refuses either without one, a `Repair` with one, and an `Entry` with no person |
| Application.FunctionalTests (`Transactions/BackdatedCashEntryTests`) | Example 3: the two `TransferOut`s → 400 with the message and its date, and no Transaction or idempotency record is written; the two accepted ones → 201. A backdated `Buy` that takes more cash than a later step leaves → 400. A backdated negative `Interest` and a `CloseOut` are checked. Example 4: a `TransferIn` dated before a step below 0 is accepted. A backdated `TransferOut` after an earlier step below 0 is accepted when its own steps hold. Example 7: the correction is accepted. A transfer and a conversion between two External accounts: the from Account is checked, the to Account is not. A backdated dividend is accepted and changes no other row. An entry dated before the Account was created is accepted. Two entries of one instant: the second cannot fund the first |
| Application.FunctionalTests (`Transactions/BackdatedSecurityEntryTests`) | Example 1 through the API: T3 and T4 store −520 and −390, the row reads 130 / 1,690, the record of §8.1, the ledger check answers `agrees` `true`. Example 2: U5 stores −500, U4 is restated, U5 has no leg row. Example 3: the `StockOut` and the `Sell` → 400, nothing written. Example 4: the refused `StockIn`, the `StockIn` that removes the fault, then the first one accepted. An entry that is not backdated writes no record and leaves the `LastModified` of every other leg. A holding that differed before (rows inserted directly) is rebuilt by a plain `StockIn`. The entry of the example in §7 is accepted, and the row reads 10 / 10. Nothing else changes: every cash leg, every quantity, the `rowVersion` of each restated Transaction's header, the outbox. A replay of the `Idempotency-Key` returns the id and adds no record |
| Application.FunctionalTests (`Transactions/BackdatedSplitTests`) | Example 5: W4 stores +100 and W3 is restated to −228; the `Split` with the quantity of its place → 400; a `StockIn` before W4 → 400 with the date of the split; a `StockIn` of the same instant is accepted and the row reads 230 / 1,769.2308. The same for a `Bonus` and a `Scrip`. A `Split` dated before any leg of the holding → 400. After the later split is reversed, the entry before it is accepted |
| Application.FunctionalTests (`Transactions/BackdatedReverseTests`) | Example 6: the legs go back to −400 and −300, the row reads 30 / 300, the record has cause `Reversal` and the Reversal, and T3 has two leg rows that form a chain. A reverse on a holding whose walk still has a fault was accepted and wrote no record; since reverse-in-any-order it is refused (R26). A reverse of a cash Transaction and a reverse on a Custodial account write no record |
| Application.FunctionalTests (`Transactions/RestatedItemTests`) | `security[].restated` and `ledgerReplay` on the items of example 1, on the list and on the get, for an Adviser and for the Customer; `null` on a Transaction that no replay touched; after example 6, `postedCost` −400 with the later `restatedAt` |
| Application.FunctionalTests (`LedgerReplays/GetLedgerReplaysTests`) | `cause` and `causeTransactionId` on the list and the item, for an `Entry`, a `Reversal` and a `Repair` |
| Application.FunctionalTests (`LedgerChecks/GetLedgerCheckTests`) | An External account with a reversed backdated `TransferOut` and its correction (example 7) is not listed. A Custodial account is still read as booked |
| Application.FunctionalTests (`Custody/`) | A Custodial account: a transfer between two Custodial accounts runs no entry check and writes no record |
| Infrastructure.IntegrationTests (`AppliedSchema/LedgerReplayCausesSchemaTests`) | Script `0065` applies and runs again with no change. The cause range 0–2. A person with cause 0 and 1. A Transaction with cause 1 and 2, and none with cause 0. The tenant composite key: a record with a cause Transaction of another Tenant is refused. A record with a cause Transaction round-trips through EF |

The cross-tenant cases of the routes do not change: another tenant's Account or Transaction id is 404 before any rule of this spec, and the existing isolation tests of `Transactions/` prove it.

The partitions of this slice are `Transactions`, `LedgerReplays` and `LedgerChecks` on Application.FunctionalTests, and all of Infrastructure.IntegrationTests, because it adds a script.

**Tests that change first.** Some functional tests build a holding or an Account out of the order of its dates through the API, to have something for the ledger check or a ledger repair to find: examples 2 and 3 of [ledger-check](ledger-check.md) and example 5 of [ledger-replay](ledger-replay.md). After this slice the API refuses or repairs those entries. One test-only commit, before the first red commit, makes them insert those rows directly, as rows posted before this slice, the way `LedgerCheckHttp.InsertReversalBeforeTheGuardAsync` does. Their assertions do not change. This is the step [ledger-write-guards](../fixes/ledger-write-guards.md) B3 took for the future `bookedAt`.

---

## 11. Locked in this spec

No new ADR. [ADR 0022](../adr/0022-derived-cost-restated-in-place.md) already says that a ledger replay runs in the same database transaction as its cause (rule 7), and this spec is the first to do so.

| Item | Lock |
| --- | --- |
| Covered | Every hand entry on an External account, on the create routes under `/transactions`. Custodial writes, flows and seeds are not |
| Place | `bookedAt`, then the internal Transaction id; a new entry falls after every posted Transaction of its instant |
| Cash check | The walk of the Account with reversed pairs left out; only an entry that takes cash; no balance below 0 from its own step on |
| Position | The holding walk cut at the entry's place. A `Sell` and a `StockOut` take their quantity test and their release from it; a `Split`, `Bonus` or `Scrip` its change of quantity |
| Refused | More than was held at its place; an entry before a `Split`, `Bonus` or `Scrip`; a holding whose walk has a fault after the entry |
| Ledger replay | In the database transaction of the entry, in place of the projection upsert; the whole holding; a record only when a leg is restated |
| Reverse | A ledger replay of the holding after a hand reverse on an External account. The order rule, the refusal on a fault and the cash walk of a reverse are [reverse-in-any-order](reverse-in-any-order.md) |
| Record | `LedgerReplayCause` `Entry` and `Reversal`, with `CauseTransactionId` |
| Reads | `security[].restated` and `ledgerReplay` on the Transaction item; `causeTransactionId` on the ledger replay item; create still answers `201 { id }` |
| Script | `0065_ledger_replay_causes.sql`; no Transaction is touched |
| Routes, permissions, problem codes, events, ports, jobs, settings | None |

### Points confirmed

Confirmed on 2026-11-29, every one as recommended. Each point states the choice, written into the rules above, and the alternative that was not taken.

1. **Every hand entry on an External account is checked, not only a backdated one** (R2). Recommended: one rule and one path through the handler. For an entry with nothing booked after it the check is the check of now, so nothing changes for it. Alternative: decide first whether the entry is backdated, and keep the old path for the rest.
2. **Only an entry that takes cash is checked for cash, from its own step on** (R7–R9). This is roadmap Q5, with one addition: a step below 0 before the entry is not read. Recommended: an entry that adds cash can only help, and it is the way to repair an Account that the ledger check lists. Alternative: refuse every entry on an Account with any step below 0, until the past is repaired.
3. **The cash is read with a reversed pair left out, and the ledger check reads an External account the same way** (R6, R33). This refines [ledger-check](ledger-check.md) point 5, which chose "as booked" for the listing. Recommended: a hand reverse on an External account is a correction, and its Reversal is booked at the server's time; as booked, a reversed mistake would refuse its own correction (example 7). The reason for "as booked" was a flow on a Custodial account that reverses an old deposit, and that stays. Alternatives: as booked on both, with the correction refused; or leave the ledger check as booked, so that it lists an Account whose every entry passed the check; or book a hand Reversal at the instant of its original, which is roadmap LR4's question.
4. **An entry is accepted only when the walk of its holding has no fault after it, wherever the fault is** (R17, R19). This is stricter than roadmap Q5, which looks at the steps from the entry on. Recommended: a holding with a fault has no cost, so a `Sell` on it has nothing to release and a ledger replay cannot run; and the rule gives one result, "after an accepted entry the holding agrees" (R23). The holdings with a fault are a fixed set of rows from before this slice, and each has a way out (example 4). Alternative: refuse only a fault the entry causes, and post an entry on a holding with an older fault as today, from the `Holdings` row and with no replay.
5. **A `Sell` and a `StockOut` take their quantity test and their release from the position at their own place** (R13). Recommended by roadmap LR3. Alternative: none that keeps the leg right; the release from the row is what made the cost follow the order of writing.
6. **The quantity of a `Split`, `Bonus` or `Scrip` is the new total from its `bookedAt`** (R14). Recommended: it is the same rule as point 5, and it is what a statement of the outside account says ("after the split of 10 June the holding was 200"). Alternative: a `Split`, `Bonus` or `Scrip` cannot be backdated at all.
7. **An entry before a `Split`, `Bonus` or `Scrip` is refused** (R16). This answers the point [ledger-check](ledger-check.md) and [ledger-replay](ledger-replay.md) passed on. Recommended: the stored change is a fact (roadmap W2), and with an entry before it the holding ends at a quantity that nobody stated: a holding of 160 split to 320, with a purchase of 100 dated before, would read 420 and not 520. Alternatives: accept the entry and keep the change as stored; or store a ratio on a hand split and restate its change, which makes a quantity a derived figure and reopens ADR 0022.
8. **The ledger replay covers the whole holding and runs after every entry with a security leg** (R18, R21). Recommended: the cost of a leg depends on every leg before it, so a part of a holding cannot be restated; and the first entry on a holding that differs repairs it. ledger-replay R32 said that nothing but a person starts a ledger replay; it changes to say that a hand entry and a hand reverse on an External account cause one. Alternative: run it only for a backdated entry, and leave an older difference to a ledger repair.
9. **A record is written only when a leg is restated, with the cause `Entry` and the Transaction** (R20, R28). This is the open point of ledger-replay point 14. Recommended: an ordinary entry writes the row as it always did and leaves no record. Alternative: a record for every entry on a holding, which would be one row per trade.
10. **A hand reverse on an External account is followed by a ledger replay; the order rule stays** (R25–R27). The roadmap gives the replay inside a reverse to LR4. Recommended: without it, target 1 of the roadmap fails at the simplest case, an entry that is made by mistake and reversed (example 6: the row would read 30 / 90). The method exists, and the order rule is not touched. Alternative: leave it to LR4; until then the ledger check lists the holding, and the next entry on it rebuilds it.
11. **The response stays `201 { id }`; the Transaction item says what was restated** (R31, R32). This answers the open point of roadmap LR3 and of ledger-replay point 12. Recommended: the body of a create is stored for an idempotent replay and is the same for every type; a field on the item reaches every reader of the Transaction, also later. Alternatives: `201 { id, restatedLegs }`; or no mark at all, with the records for a SystemAdmin only; or the records readable by a TenantAdmin.
12. **Posted rows that already fail the check stay** (R34). Recommended by roadmap LR3 and by ledger-write-guards Decision 8. The ledger check lists them, and R9 and example 4 give the way to repair each. Alternative: a script that reverses or marks them.
13. **No bound on how far back** (R5). Recommended: the bound is the period close of roadmap LR6, with its own questions. Closed by [period-close](period-close.md) (accepted 2026-11-30): the close date is that bound. An entry dated before the Account's own `Created` is accepted. Alternative: no entry before the Account was created, which would stop a firm from recording the history of an outside account it starts to track today.
14. **The refusals are ordinary 400s with a sentence that names a UTC date** (R35). Recommended: every `≥ 0` refusal of the ledger is one today, and the forms already show the sentence. The server has no tenant time zone, so the date is marked UTC, as other messages do. Alternative: a problem `code` with the step as fields, for the portal to format.
15. **Two entries of one instant fall in the order they were written** (R4). This is the first risk roadmap LR3 names. Recommended: it is the ordering key of every walk (roadmap W1), and no other key exists. Alternative: none.
16. **A Transaction with legs on two Accounts is judged per Account, by its own leg** (R10). This answers the open point of roadmap LR3. Recommended: a walk never leaves its Account (roadmap W3), and only the side that gives cash can fall below 0.
17. **The Adviser Portal shows a restated leg and the entry that caused it** (§9). Recommended: an Adviser's own entry now changes the cost of another Transaction, and should say so where the Adviser looks. Alternative: no portal change in this slice.
18. **No domain event** (R24). Recommended: nothing subscribes to a change of cost, and the record is the trace (ledger-replay point 15).

### Found while writing

- **The projection upsert cannot run before the restatement.** Between the new leg and the restated ones the legs can sum to a cost below 0 (§7). The replay takes its place.
- **Tests build damaged holdings through the API today.** They change first (§10).
- **A reverse of a deposit can leave a step below 0.** A deposit that was spent and earned back can be reversed: the balance of now holds (posting R11). With the pair left out, the step that spent it is below 0, and the ledger check then lists the Account (R33). Closed by [reverse-in-any-order](reverse-in-any-order.md) R13–R15 (accepted 2026-11-29): a hand reverse on an External account that takes cash is checked along the walk.
- **A valuation of a past day still reads as booked.** A day between a mistaken entry and its Reversal shows the mistake (account-valuation R5). The entry check and the ledger check leave the pair out on an External account. The two readings were already apart for a quantity (ledger-check, "Found while writing").
- **The position of a past day still changes on an External account.** A backdated entry changes the cash and the quantity of every day from its date on (account-valuation R8), and the tax year read with them. What changes is that a new entry can no longer leave a day below 0. A stored report execution keeps its file (roadmap W8); a reported tax year can still change until a period close (fif-roadmap Q15). Since [period-close](period-close.md) (accepted 2026-11-30) a closed day and a closed tax year no longer change by an entry.
- **"First" stays the order of writing in two rules.** A cash `Opening` and an `OpeningHoldings` must be the first Transaction written on the Account or the holding (posting R19, holdings R11). An entry can afterwards be dated before either. Nothing breaks: the walks take both as facts.
- **A `CloseOut` can be backdated.** Its amount is the balance of now, and it is checked along the walk like any entry that takes cash. One that is dated before a later deposit is usually refused.
- **A hand dividend cannot be refused by the check.** It has no security leg and never lowers cash (R7). The roadmap lists its route; the rule covers it and finds nothing to do.
- **Each entry reads the legs of one holding, and each entry that takes cash reads the cash legs of one Account.** That is the cost [ledger-check](ledger-check.md) expected for LR3. An Account with a very long cash history would want the sum before the entry's place from SQL and a walk of the later legs only; that is a change of the reader, not of a rule.
- **A fault at the entry's own instant cannot be repaired with the same instant.** An entry dated at the exact `bookedAt` of a `StockOut` falls after it (R4). To fund it, the entry is dated earlier.
- **The seeds are not checked.** `TestSeed` and the demo seed write External Transactions through the factories, each idempotent on its reference. A Transaction added to a seed later can still be written after rows with a later `bookedAt` (ledger-check, "Found while writing"). The ledger check shows it.
- **`ledger-check.md` §10 carries a leftover.** Below its test list there is a fragment of the table it had before it landed. It changes no rule; it is reported here and not changed by this spec.

Still open, not this slice:

- Reverse in any order, a check of a reverse along the walks, and the `bookedAt` of a Reversal: [reverse-in-any-order](reverse-in-any-order.md) (accepted 2026-11-29)
- Cost on a past day: [cost-on-a-past-day](cost-on-a-past-day.md) (LR5, accepted 2026-11-30)
- Period close, which would bound how far back an entry and its restatements reach: LR6. Closed by [period-close](period-close.md) (accepted 2026-11-30)
- A TenantAdmin reader of the ledger replay records, and a Back Office page
- A ratio on a hand `Split`, if refusing an entry before one proves too strict
- An index or a SQL sum for the cash check on a long Account
- A check on a Custodial account: a flow booked on its outside date is checked by [outside-date-booking](outside-date-booking.md) (LR7, accepted 2026-11-30)

---

## 12. Changes to other docs

Made when this spec was accepted (2026-11-29). Each doc was changed in place.

| Doc | Change |
| --- | --- |
| [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) | §5 LR3: the spec line. §7: Q5 is written as rules here, with its refinements (points 2 to 4). §2: "`bookedAt` on an External account", "A leg that releases cost", "Two orders" and "Position of a past day". §8 row 3: accepted. §9: the docs this spec changed |
| [posting.md](posting.md) | R9: on an External account an entry that takes cash is checked from its own step on. R11: a hand reverse on an External account is followed by a ledger replay. R24: a past `bookedAt` is checked along the walks. §8.1: `security[].restated` and `ledgerReplay` in the item and in the table of owners. History row |
| [custody-modes.md](custody-modes.md) | R11: the entry check. §2 "Out — not built": the backdating line is closed. The paragraph under R13: the ledger can check a balance as of a date on an External account; a Custodial account keeps the server's time (roadmap Q11). History row |
| [buy-sell.md](buy-sell.md) | R13, R14: the quantity at the entry's place on an External account. R15: the release of a hand `Sell` or `StockOut` comes from the position at its place, and the entry ends with a ledger replay. R16: a hand reverse on an External account is followed by one. History row |
| [holdings.md](holdings.md) | R13: the quantity at every later step. R14: on an External account the row is written by the ledger replay of the entry. R15: reverse. History row |
| [split.md](split.md) | R10, R11, R13: the new total and the holding at the entry's place. A new sentence: an entry before a `Split`, `Bonus` or `Scrip` is refused. R14: reverse. History row |
| [internal-transfers.md](internal-transfers.md), [fx-conversions.md](fx-conversions.md) | R10 and R15: between two External accounts the from Account is checked from the entry's own step on. History rows |
| [external-income.md](external-income.md) | R18: a hand dividend and an interest with tax are covered by the entry check and cannot be refused by it. History row |
| [ledger-check.md](ledger-check.md) | R15, R22: on an External account the cash walk of the check leaves a reversed pair out. Summary and R23: a hand entry is checked and causes a ledger replay. §11 "Still open": the check of a backdated entry is this spec. The leftover in §10 is removed |
| [ledger-replay.md](ledger-replay.md) | R15: the create and the reverse call it. R20, R26: the causes and the cause Transaction. R32: a hand entry and a hand reverse on an External account cause a ledger replay. R35: a repair now lasts on an External account. R37, R38 and §8.1: `causeTransactionId`. §6: the column and the CHECKs of script `0065`. §11 "Still open" |
| [fixes/ledger-write-guards.md](../fixes/ledger-write-guards.md) | Out of scope, "Backdating": closed by this spec. Decision 8: a row that already fails the check stays |
| [account-valuation.md](account-valuation.md) | R8: a new entry can no longer leave the cash or a quantity of a past day below 0; rows posted before can. History row |
| [adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md) | D12: the label of the split form. New rows for the two lines of `/transactions/:id` (§9). History row |
| [api-design.md](../api-design.md) | §4: a row for the refusals of the entry check. §7.7: the entry check and the two item fields. §7.19: `causeTransactionId`. Change log |
| [domain-model.md](../domain-model.md) | §8.25: `HoldingWalk.PositionAt`, `HoldingPosition`, `FirstBelowZeroFrom`. §8.26: the two causes and `CauseTransactionId`. §8.6: a hand entry on an External account is posted from the position at its place. Change log |
| [database-design.md](../database-design.md) | The `LedgerReplays` section: the column and the CHECKs. §9: script `0065`. Change log |
| [glossary.md](../glossary.md) | Backdated entry and Entry check become accepted. "Ledger replay": a hand entry on an External account causes one. "Cash walk": the caller leaves a reversed pair out or not. "Ledger repair": a ledger replay caused by an entry or a reverse is built |
| [features/README.md](README.md), [future-plans.md](../future-plans.md) §9, [README.md](../README.md) | Status: LR3 accepted |

---

## 13. Suggested commits

Removed when the slice landed (2026-11-29). The commits are in git. The domain record and its causes came before the script, with the new property left unmapped until the script added its column.

---

## 14. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/backdated-entries.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-11-30 | [tenant-admin-ledger-reads.md](tenant-admin-ledger-reads.md) | R30, R31: the ledger replay records are read by a SystemAdmin and by a TenantAdmin of the Tenant. The two fields of the Transaction item do not change |
| 2026-11-30 | [adviser-portal-ledger-check.md](../adviser-portal/adviser-portal-ledger-check.md) | §9: a TenantAdmin gets a link from a restated leg to the records of its holding |
| 2026-12-06 | [transaction-create-routes.md](transaction-create-routes.md) | R2, §2, §7, §11: the create routes under `/transactions` in place of `POST /transactions` and "the four create routes" |
