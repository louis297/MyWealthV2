---
title: Booking on the outside date
status: accepted
language: en
owner: ""
created: 2026-11-30
last_updated: 2026-12-27
related:
  - ../roadmaps/ledger-replay-roadmap.md
  - ../roadmaps/custodial-roadmap.md
  - ../roadmaps/valuation-roadmap.md
  - ../known-issues/custodial-account-gaps.md
  - ../adr/0021-outside-parties-behind-ports.md
  - ../adr/0022-derived-cost-restated-in-place.md
  - ../future-plans.md
  - custody-modes.md
  - backdated-entries.md
  - reverse-in-any-order.md
  - ledger-check.md
  - ledger-replay.md
  - cost-on-a-past-day.md
  - period-close.md
  - posting.md
  - transaction-source.md
  - deposit-matching.md
  - withdrawals.md
  - bank-returns.md
  - orders.md
  - trade-settlement.md
  - in-kind-transfers.md
  - migration-batches.md
  - corporate-actions.md
  - dividends.md
  - interest-run.md
  - account-closure.md
  - account-valuation.md
  - valuation-run.md
  - tax-year-events.md
  - bank-reconciliation.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - fund-dealing.md
  - fund-charges.md
  - fund-pricing-errors.md
---

# Booking on the outside date

Item **LR7** of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §8, "the past of Custodial accounts". The roadmap decided on 2026-11-29 not to open it (its **Q11**). It was opened by choice on 2026-11-30, and this spec is the answer the roadmap asked for: one rule for every stored result that relies on a past that does not change. It is the revisit of [custodial-roadmap.md](../roadmaps/custodial-roadmap.md) **D2** and of [ADR 0021](../adr/0021-outside-parties-behind-ports.md) rule 10.

Today every flow on a Custodial account books its Transaction at the platform time, the moment it processes its record (ADR 0021 rule 10). The date the outside party gave (the value date of a bank line, the trade date of a fill, the settlement date of a custody movement) is kept in a detail row and decides nothing. A deposit that the bank valued on Monday and the platform processed on Tuesday is in the ledger from Tuesday: it earns no interest for Monday, and the valuation of Monday does not show it.

This slice lets a flow book on the **outside date** of its record, while that day is still an **open day** of the Account: a day for which nothing has been stored yet. In normal running the open days are yesterday and today. A record that arrives after its day is booked at the last instant of that day, when it fits there. In every other case the flow books at the platform time, as today. No stored result is restated (roadmap W8), no person chooses a date, and no record is refused or held because of this slice.

It covers the first half of roadmap LR7, "a flow books at its outside date". It does not let history be entered on a Custodial account (§2 Out, §11 point 1).

New: `LedgerDay.Last`, `OpenDays` and `OutsideDateBooking` in Domain; script `0068_flow_ledger_replays.sql` (one CHECK). Changed: the posting of a deposit, of a payout, of an order fill and of an in-kind transfer; the daily interest job, which accrues through the last final day instead of yesterday. No route, permission, problem code, domain event, `TransactionType`, port, job or setting. No posted row is changed.

**Status is `accepted` (2026-11-30).** The eighteen points of §11 were confirmed on 2026-11-30, every one as recommended. They are written into the rules. The changes to the docs listed in §12 were made when it was accepted. It is a build contract. Landed 2026-11-30.

Notes from landing:

- §5: `LedgerDay.Last` is in `src/Domain/Valuations/LedgerDay.cs`. `OpenDays` (`First`, `Contains`) and `OutsideDateBooking` are in `src/Domain/Ledger`. `OutsideDateBooking` has `IsLate`, `Candidate`, `FitsCash` and `FitsHolding`; the candidate entry takes the internal id `OutsideDateBooking.CandidateTransactionId` (`int.MaxValue`), so it falls after every leg already booked at the same instant (R13). `FitsHolding` answers a `HoldingFit`: whether the leg fits, the position at the candidate, the leg with its cost (a release at `AverageCost.Release` of that position) and the plan of the holding with the leg. `LedgerReplay.Record` no longer refuses an `Entry` with no person; a `Repair` still needs one.
- §6.1: the script drops and adds `CK_LedgerReplays_RanBy` again only while its definition is not yet `([Cause]<>(0) OR [RanByUserId] IS NOT NULL)`, so a second apply changes nothing.
- §7: `FlowBookedAt` is a scoped service in `src/Application/Transactions/FlowBookedAt.cs`, with the records `FlowEntry`, `FlowSecurityLeg` and `FlowBooking` and the enum `FlowBookingReason` (R44, logged only). `DecideAsync` reads the clock once after the caller's Account lock, the dates of R6 (the latest `Completed` closure's `CompletedAt` among them), and on the dated path, in this order: the rate of the outside date when the record is in another currency (`IFxRate.GetRateDetailAsync`, stale by `FxConversionPricing.IsStale`, R21), the cash as booked (`EntryCashCheck.ReadAsync` with the reversed pairs kept, R16), the holding (`HoldingPositions.ReadLegsAsync`, R19, R20), an `Effective` or `Applied` corporate action of the Instrument with an `effectiveAt` after the candidate (R29), and the close date under the lock of period-close R15 (R30). `FlowEntry.CashAt` gives the cash step for a rate, so that a sale in another currency is checked at the rate of its day. The deposit (`BankDeposits.Entry`, both match paths), the payout (`BankPayouts`), the fill (`PostOrderFills.PostAsync`) and the in-kind transfer (`ProcessCustodyMovements`) call it; each keeps its checks of now as before and stamps every other time with `FlowBooking.Now`. A fill or a transfer booked on its outside date ends with `FlowLedgerReplay.AfterEntryAsync` (`src/Application/LedgerReplays`), which calls `ILedgerReplays.ReplayHoldingAsync` with the cause `Entry`, the Transaction and no person, and throws when the plan is `Fault` or `Unbalanced`. The daily job is `src/Infrastructure/Interest/InterestRunJob.cs`.
- §10: the domain cases are `Valuations/LedgerDayTests`, `Ledger/OpenDaysTests`, `Ledger/OutsideDateBookingTests`, `Ledger/OutsideDateFitTests` (the fit cases of `OutsideDateBookingTests` in §10) and `Entities/LedgerReplayTests`. The functional cases are:
  - `BankFeed/OutsideDateDepositTests` (example 1, the match by hand and the two-tenant case) and `BankFeed/OutsideDatePayoutTests` (example 2 and the two Reversals);
  - `Broker/OutsideDateFillTests` (example 4, the cash fit, a `Pending` sale in another currency posted later at the rate of its trade date, and the corporate action of example 5);
  - `InKindTransfers/OutsideDateTransferTests` (example 3, with the ledger check);
  - `Interest/InterestRunTests.AnAccountAccruedThroughYesterday_IsLeftAsItIs_ByARunForTheLastFinalDay`;
  - `Custody/ClosedPeriodFlowTests` (R30), `Custody/CustodialBookedAtTests` (R39) and `Custody/CustodialHandEntryTests`, which replaces `CustodialNoEntryCheckTests`.

  The daily job's as-of date is tested in `Infrastructure.IntegrationTests` `AppliedSchema/InterestRunJobTests`, where the job runs, not in the Interest folder of the functional tests: the run for today less two days, and a run on the 2nd of a month for the month end before. The schema cases are in `AppliedSchema/LedgerReplayCausesSchemaTests`.
- The functional tests use the platform clock. They read "today" once per fixture and move `Accounts.Created` five days back with the helper of the interest tests, since an account opened today has no open day before today (R6). Example 2 and example 4 move the rows that the platform books now to the day before with a direct update of `bookedAt`, and in example 4 T2 is a buy of 30 at 22.00 instead of a transfer. In example 3 F1 is written straight to the database as a buy of 100 at 10.00 and F2 is a sell fill of the order world, whose fee changes its cash and not its released cost.
- The tests of example 5 and of R30, R39 were green as written, since `FlowBookedAt` already held the guards; the corporate action case fails when the guard of R29 is switched off.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| `bookedAt` of a deposit, a payout, a fill and an in-kind transfer on a Custodial account | The platform time when the record is processed | The last instant of the record's outside date, when the record is late, the day is open and the entry fits there (R11). Else the platform time |
| A record processed on its own day, or dated after today | The platform time | Unchanged (R11) |
| How far back a flow can book | Never | At most to yesterday (R7) |
| Who chooses the date | The server | The server, from the outside party's record. Never a person (R3) |
| A record that cannot be booked on its day | — | Booked at the platform time. Nothing is refused or held (R14) |
| The cost a late sell fill releases | From the `Holdings` row | From the holding at its own place (R19) |
| A late buy or transfer in before a sale that is already booked | Cannot happen | The sale's released cost is restated, with a record (R22, R23) |
| A stored valuation, an accrual row, an entitlement, a closed period | Rely on a past that never changes | Not touched: each one closes its day for a later booking (R25–R30) |
| The daily interest job | Accrues through yesterday | Accrues through the last final day, so that yesterday stays open (R28) |
| The position and the cost of a past day of a Custodial account | Never change | Do not change once the day is no longer open: from two days later (R32) |
| History on a Custodial account | Cannot be entered | Still cannot (§2 Out) |

The rule that distinguishes this slice: it never restates a stored result and never invents a date. A Transaction of a flow is booked on its outside date or at the platform time, and on no third date. What decides between the two is whether anything stored already counts the day.

### 1.1 Worked examples

Roadmap W10 asks for worked examples before the spec. The figures are made up; the tests use them as written, with days taken from the clock of the run. All times are UTC. There is no fee. Cost has 4 decimal places; trailing zeros are left off. Every Account is a Custodial account of one Tenant. `…:59.9999999` stands for the last instant of a day, `23:59:59.9999999Z` (R12). "Today" is the behaviour before this slice.

**Example 1: a deposit that is processed after its value date.** Account K1 in NZD holds 2,000.00 since 1 December 2026. The Tenant's interest rate for NZD is 3.65 % a year, one band, so a balance of 10,000.00 earns 1.00 a day. The bank values a receipt of 10,000.00 on Monday 7 December. The table shows where the deposit is booked, by the time the line is processed.

| Processed at | Open days then | `bookedAt` | Why |
| --- | --- | --- | --- |
| Mon 7 Dec 21:00 | 6 and 7 Dec | Mon 7 Dec 21:00 | The value date is today: the platform time, as today |
| Tue 8 Dec 02:00 | 7 and 8 Dec | Mon 7 Dec …:59.9999999 | The record is late and Monday is open |
| Wed 9 Dec 02:00 | 8 and 9 Dec | Wed 9 Dec 02:00 | Monday is the last final day of Wednesday: it is no longer open |

For the line processed on Tuesday at 02:00:

| | Today | After this slice |
| --- | --- | --- |
| `bookedAt` | `2026-12-08T02:00:00Z` | `2026-12-07T23:59:59.9999999Z` |
| Day balance of Monday | 2,000.00 | 12,000.00 |
| Accrual of Monday | 0.20 | 1.20 |
| Valuation of Monday, cash | 2,000.00 | 12,000.00 |

The accrual row of Monday is written by the interest job of Wednesday 00:30, which now accrues through the last final day (R28). The stored valuation of Monday is made by the valuation run of Wednesday 13:00. Both read the deposit, because it was booked before they ran. Neither is ever changed.

A line with the value date Wednesday 9 December that is processed on Tuesday (the bank's date is ahead of UTC, or the simulator clock is) is booked on Tuesday at the platform time.

**Example 2: an entry that takes cash.** A payout is booked on its value date only when the balance of that day covers it.

| Account | Balance at the end of Mon 7 Dec | Booked on Tue 8 Dec before the line | Debit line of the payout | `bookedAt` of the payout |
| --- | --- | --- | --- | --- |
| K2 | 500.00 | nothing | 400.00, value date Mon 7 Dec, processed Tue 01:00 | Mon 7 Dec …:59.9999999. The balance after it is 100.00 |
| K3 | 100.00 | a deposit of 300.00 at 00:10 | 400.00, value date Mon 7 Dec, processed Tue 01:00 | Tue 8 Dec 01:00. On Monday the balance would be −300.00 (R16) |

On K3 the withdrawal was requested on Tuesday at 00:20, after the deposit. The bank's value date is behind the UTC date. The payout is posted as today; it is only not placed in the past.

**Example 3: a transfer in that lands before a sale.** Account K4 in USD, Instrument `UUU.SIM` quoted in USD.

| # | Record | Outside date | Processed at | `bookedAt` | Leg quantity | Leg cost, as posted |
| --- | --- | --- | --- | --- | --- | --- |
| F1 | Buy fill, 100 at 10.00 | Fri 4 Dec | Fri 4 Dec 15:00 | Fri 4 Dec 15:00 | +100 | +1,000 |
| F2 | Sell fill, 40 at 15.00 | Tue 8 Dec | Tue 8 Dec 00:10 | Tue 8 Dec 00:10 | −40 | −400 |
| T1 | Custody movement of an in-kind transfer in, 100 with cost 1,600 | Mon 7 Dec | Tue 8 Dec 00:30 | Mon 7 Dec …:59.9999999 | +100 | +1,600 |

After F2 the `Holdings` row is 60 / 600. T1 is late, Monday is open, and adding a quantity cannot leave a later step below 0, so T1 is booked on Monday. In the order of the walk it now falls before F2:

| Step | Quantity after | Cost after | Cost of the leg by the walk |
| --- | --- | --- | --- |
| F1 | 100 | 1,000 | +1,000 |
| T1 | 200 | 2,600 | +1,600 |
| F2 | 160 | 2,080 | −520 (2,600 × 40 ÷ 200) |

The ledger replay that ends the posting of T1 restates F2 from −400 to −520 and writes the row 160 / 2,080. Its record has the cause `Entry`, T1 as its Transaction, no person, one restated leg, `costBefore` 2,200 and `costAfter` 2,080. The cash of F2, its price and its `bookedAt` do not change. The valuation of Monday shows 200 shares with a cost of the day of 2,600. Today T1 is booked on Tuesday at 00:30, F2 keeps −400, and the row reads 160 / 2,200.

**Example 4: a sale at its own place.** Account K5 in USD, Instrument `VVV.SIM`. The broker trades in New York: a fill late on Monday evening there is reported after midnight UTC with the trade date Monday.

| # | Record | Outside date | Processed at | `bookedAt` | `Holdings` after, in the order of writing |
| --- | --- | --- | --- | --- | --- |
| G1 | Buy fill, 50 at 20.00 | Mon 7 Dec | Mon 7 Dec 23:50 | Mon 7 Dec 23:50 | 50 / 1,000 |
| T2 | Transfer in, 30 with cost 660 | Tue 8 Dec | Tue 8 Dec 00:05 | Tue 8 Dec 00:05 | 80 / 1,660 |

Then one of two sell fills arrives, at 22.00, with the trade date Monday 7 December, processed on Tuesday at 00:15:

| Sell fill | Position at the end of Monday | `bookedAt` | Released cost | `Holdings` after |
| --- | --- | --- | --- | --- |
| 40 | 50 / 1,000 | Mon 7 Dec …:59.9999999 | 800 (1,000 × 40 ÷ 50) | 40 / 860 |
| 70 | 50 / 1,000 | Tue 8 Dec 00:15 | 1,452.50 (1,660 × 70 ÷ 80) | 10 / 207.50 |

The sale of 40 fits on Monday. It releases the average of Monday, 20.00 a share, not the average of the row, 20.75. It falls before T2, no releasing leg follows it, and no leg is restated. Today it releases 830 and leaves 40 / 830. The sale of 70 does not fit on Monday, when 50 were held (R19), so it is booked at the platform time and nothing differs from today.

**Example 5: what closes a day.** Each line starts from example 1 or 3.

- *Interest accrued by hand.* On Tuesday at 09:00 a SystemAdmin runs interest for the as-of date Monday 7 December. K1 is accrued through Monday on 2,000.00. A second line with the value date Monday, processed on Tuesday at 10:00, is booked on Tuesday at 10:00: Monday is no longer open for K1 (R28). The accrual row of Monday stays 0.20.
- *An entitlement.* A dividend of `UUU.SIM` goes ex and becomes effective on Tuesday at 00:20; the entitlement of K4 is fixed on the 60 shares it holds then. The movement T1 is processed at 00:30. Its last instant of Monday is before the dividend took effect, and the fixing did not count its shares. T1 is booked on Tuesday at 00:30 (R29), and F2 is not restated.
- *A stored valuation.* No flow can book on a stored day: a day is stored only when it is the last final day or earlier, and an open day is later than that (R27).
- *The closed period.* A close date is at most the last final day ([period-close](period-close.md) R7), so an open day is always in the open period (R30).

What the examples show:

- **Two dates, never a third.** The outside date when the day is open and the entry fits, else the platform time (examples 1, 2).
- **At most yesterday.** The day before yesterday is already the last final day (example 1).
- **The last instant of the day.** A late record falls after everything already booked on its day and before everything of the next day (examples 3, 4).
- **The walk decides the cost.** A late sale releases the cost of its own place; a late arrival restates the sales after it (examples 3, 4).
- **A stored result closes its day.** Nothing stored is contradicted, and nothing is restated but derived cost (example 5).

---

## 2. Scope

**In**

- Domain: `LedgerDay.Last`; `OpenDays`; `OutsideDateBooking`; `LedgerReplay.Record` accepts the cause `Entry` with no person
- Application: the booking instant of R11 in the posting of a deposit (by reference and by hand), of a payout, of an order fill and of an in-kind transfer; the fit checks of R16–R21; the ledger replay of R22; the daily interest job through the last final day (R28)
- Infrastructure: no new read. The lock on the Tenant row of period-close R15 is reused (R30)
- Script: `database/schema/0068_flow_ledger_replays.sql`
- HTTP: none. No route, body or item changes shape
- Tests listed in §10

**Out**

- **History on a Custodial account.** Nothing can be booked before the open days, so no past activity can be entered, by a flow, by a migration batch or by a person. A migration batch keeps booking at its posting time, with `asOfDate` in its detail (migration-batches R22). The past of an account before the platform held its assets belongs to another provider's books; an External account can record it with dated entries. This is the second half of roadmap LR7 and stays not planned (§11 point 1)
- A hand entry on a Custodial account with a `bookedAt`. `InternalTransfer` and `FxConversion` keep the platform time, and a body that sends `bookedAt` is still refused (custody-modes R10)
- An adjustment with an effective date. The approval books at the platform time (adjustment-review R9)
- The Reversal of a flow on the date of the record that caused it: the recall of a deposit, a returned payout, the undo of a match, a broken trade. A Reversal keeps the platform time ([reverse-in-any-order](reverse-in-any-order.md) R6)
- A dividend on the value date of its receipt, an entitlement posting on its ex-date, an interest posting on the last day of its month. Each keeps the platform time (R38)
- Restating a stored valuation, an accrual row, an entitlement or a report execution (roadmap W8). A correcting accrual for a deposit that is valued before the open days
- A day older than yesterday. Holding a record until its day can be decided, or booking it on the first open day in place of its own (§11 points 6, 7)
- A time zone per outside party. An outside date is read as a UTC date (R5)
- A field on the Transaction item that says which rule booked it, and a read of the open days on the Account item (§11 point 13)
- A setting per Tenant that keeps the booking of today
- External accounts: nothing changes there
- Any change to the simulator, to a port or to a wire item
- Portal pages. The pages already show the value date, the trade date and the settlement date

---

## 3. Stories

1. As a Customer whose deposit reached the bank on Monday, I earn interest for Monday when the platform reads the bank's line on Tuesday.
2. As a Customer I see a trade in the valuation of its trade date, also when the broker's report came in after midnight.
3. As an Adviser I read a holding whose cost follows the dates of its trades, not the order in which the reports arrived.
4. As a TenantAdmin I rely on a stored valuation, an accrual row and a closed period exactly as before: no flow writes into a day that one of them already counts.
5. As the platform I never stop a deposit, a payout, a fill or a transfer because of its date. A record that does not fit on its day is booked now.
6. As an Adviser or a TenantAdmin I still cannot choose the booking time of anything on a Custodial account.
7. As a developer I can tell from one rule which days of a Custodial account can still change: the open days.

---

## 4. Rules

### 4.1 Access, and what stays

| ID | Rule |
| --- | --- |
| R1 | **Access.** No route, policy or permission is added. The flows run in the `worker` with no caller. The match of a statement line by hand keeps its route and its access (deposit-matching R26); the person chooses the Account, not the date. |
| R2 | **What stays.** Every rule of the four flows that does not set `bookedAt`: how a record is pulled, stored and processed once (ADR 0021 rules 5–9), how it is matched, when it waits and with which reason, the source and the detail of its Transaction, the available cash rule (withdrawals R36), the reservations (orders R39, R40) and every status change. This spec changes one argument of each posting, `bookedAt`, and what follows from it. |
| R3 | **No person chooses the date.** On a Custodial account the server decides the booking time (custody-modes I3). It still does: it takes the date from the outside party's stored record, by the rules below. A body that sends `bookedAt` for a Custodial account is still refused (custody-modes R10). |

### 4.2 Outside date and open days

| ID | Rule |
| --- | --- |
| R4 | **Outside date.** The outside date of a record is the date the outside party gave for the movement itself. It is one date per record, already stored with it and already copied to the detail of its Transaction: the table below. A deal of units has no outside date: it is booked at the platform time. The `TransferIn` and the `TransferOut` of a dealing settlement take the booking time of a deposit and of a payout, by the value date of the line ([fund-dealing.md](fund-dealing.md) R20, R27, R28; accepted 2026-12-26, landed 2026-12-26). A compensation for a pricing error has none either. The `TransferIn` of the firm's payment books as a deposit ([fund-pricing-errors.md](fund-pricing-errors.md) R30, R33; accepted 2026-12-27, landed 2026-12-27). |
| R5 | **Read as a UTC date.** A day is a UTC date everywhere on the platform ([utc-instants](../fixes/utc-instants.md), account-valuation R2), and an outside date is compared with the platform's UTC date as it is written. The platform holds no time zone, calendar or cut-off time of a party (ADR 0021 rule 11). So the date of a party east of UTC is often tomorrow, and that of a party west of UTC is sometimes yesterday; R11 gives the first the platform time and the second its own day. |
| R6 | **Open day.** For a Custodial account at the platform time `t`, the **first open day** is the day after the latest of: the last final day at `t` (`ValuationRules.LastFinalDay`, the UTC date of `t` minus 2 days; valuation-run R4), the Account's `valuedThrough` (valuation-run R5), the Account's `interestAccruedThrough` (interest-run R19), the Account's `advisoryFeeAccruedThrough` (advisory-fee-accrual R17), and the UTC date on which its latest account closure completed (account-closure R9, R17); a date that is `null` does not count. It is never before the UTC date of `Accounts.Created`, the first day of the Account (valuation-run R3). A day `d` is an **open day** of the Account when it is not before the first open day and not after the UTC date of `t`. An External account has no open days: the term is not used there. |
| R7 | **At most yesterday and today.** The last final day is the day before yesterday, so no day before yesterday is ever open. Yesterday is open unless a stored-through date of the Account has reached it, the Account was created today, or its account closure completed yesterday or today. Today is open unless a stored-through date has reached it, which only a manual interest run with `Interest:AllowFutureAsOfDates` can do (interest-run R32). When no day is open, every flow books at the platform time, which is never refused by this spec (R14). |
| R8 | **A later stored result adds its date.** A later slice that stores a result per Account and day (an advisory fee accrual, for example) adds its through date to R6, in the change that accepts it (roadmap W8). The first was the advisory fee accrual ([advisory-fee-accrual.md](advisory-fee-accrual.md) R24, accepted 2026-12-01). |
| R9 | **Read under the Account lock.** A flow locks the Account row as every posting does (posting R22), then reads the clock once, then reads the dates of R6 from the locked row and from the Account's closures. The valuation run and the interest run store a day under the same lock (valuation-run R6, interest-run R19). So a flow and a run never pass each other: the run stored the day first and the flow sees its date, or the flow is committed first and the run reads its Transaction. |

Outside date of each record (R4):

| Flow | Stored record | Outside date | Detail that already shows it |
| --- | --- | --- | --- |
| Deposit | Bank statement line, credit | Value date | `bankReceipt.valueDate` (deposit-matching R36) |
| Payout | Bank statement line, the debit of a payment | Value date | `payment.valueDate` (withdrawals R41) |
| Order fill | Execution report of kind `Fill` | Trade date | `execution.tradeDate` (orders R38) |
| In-kind transfer | Custody movement that confirms the transfer | Settlement date | `inKindTransfer.settlementDate` (in-kind-transfers R42) |

### 4.3 The booking instant

| ID | Rule |
| --- | --- |
| R10 | **Late record.** A record is **late** when its outside date is before the UTC date of the platform time at which its Transaction is posted. |
| R11 | **The booking instant.** The `bookedAt` of the Transaction a flow of R4 posts is: (1) the platform time, when the record is not late: its outside date is today or later; (2) the last instant of its outside date (R12), when the record is late, the outside date is an open day of the Account (R6), and the entry fits there (R16–R21, R29, R30); (3) the platform time in every other case. The platform time is the instant of custody-modes R12, read after the lock. |
| R12 | **The last instant of a day.** `LedgerDay.Last(d)` is `LedgerDay.End(d)` less one tick of 100 nanoseconds, the smallest step a stored `bookedAt` holds: `2026-12-07T23:59:59.9999999Z` for 7 December. A Transaction booked there counts in day `d` for every read (account-valuation R2, interest-run R16). |
| R13 | **Its place.** The order is that of the walks: `bookedAt`, then the internal Transaction id (ledger-check R4). So a late record falls after every Transaction already booked on its day and before every Transaction of the next day. Two late records of one day share one instant and fall in the order they were processed. This keeps the order of the dates as close to the order of writing as the day allows, and restates the fewest legs. |
| R14 | **Never a refusal, never a wait.** This spec refuses nothing and holds nothing. When a record cannot be booked on its outside date it is booked at the platform time, and from there every rule of its flow decides as today: whether it posts, waits or goes to suspense, and with which reason (R2). |
| R15 | **Decided when the Transaction is posted.** The instant is worked out in the database transaction that posts the Transaction, with the clock and the dates of that moment. A fill that waits `Pending` (orders R36) is decided again at each try, so a fill posted a day after its report can still take its trade date, and one posted three days later takes the platform time. A posted Transaction never changes its `bookedAt`. |

```text
bookedAt of a deposit, a payout, a fill or an in-kind transfer            (R11)
  t  = the platform time, read after the Account lock                     (R9)
  o  = the outside date of the record                                     (R4)

  o >= the UTC date of t                 -> t          not late
  o <  the first open day                -> t          the day is not open  (R6)
  the entry does not fit at Last(o)      -> t          (R16-R21, R29, R30)
  otherwise                              -> Last(o)    23:59:59.9999999Z of o
```

### 4.4 Whether the entry fits

The checks below run only for a late record whose outside date is open. `c` is the candidate instant, `LedgerDay.Last` of the outside date. An entry **fits** when none of R16, R19, R20, R21, R29 and R30 says it does not.

| ID | Rule |
| --- | --- |
| R16 | **Cash.** An entry whose step on the Account is below 0 takes cash: a payout, and a buy fill with its fee. With the entry placed at `c`, the balance after its own step and after every later step must be `≥ 0`. Else it does not fit. The cash is walked **as booked**: every Transaction with a cash leg is a step at its own `bookedAt`, a reversed Transaction and a Reversal too (ledger-check R15). This is the reading every other rule has for the cash of a Custodial account (account-valuation R5, period-close R23), and it is not the reading of the entry check on an External account, which leaves a reversed pair out (backdated-entries R6). |
| R17 | **An entry that adds cash always fits for cash.** A deposit, and a sell fill whose net is 0 or more, lower no balance at any step. A step that was below 0 before is not read. |
| R18 | **The rules of now stay.** The balance of now and available cash are sums over every posted leg and do not depend on `bookedAt`. They are checked as today, whatever instant R11 gives (posting R9, withdrawals R36, orders R36). |
| R19 | **A sell fill and a transfer out.** The quantity must not exceed the quantity of the position at `c`: the holding walk after every leg that falls before the entry (backdated-entries R12). Else it does not fit. When it fits, the released cost is `AverageCost.Release` on the position at `c` (ledger-check R10), not on the `Holdings` row. The reserved and the transferable quantity are figures of now and are checked as today (orders R40, in-kind-transfers R39, R43). |
| R20 | **The walk of the holding.** An entry with a security leg does not fit when, with its leg placed at `c`: the walk has a fault at a leg before it (ledger-check R11); a `Split`, `Bonus` or `Scrip` leg that the walk counts falls after it (backdated-entries R16); or the plan of the holding with the leg is `Fault` or `Unbalanced` (ledger-replay R9, R10). A buy fill and a transfer in take nothing from the position and add a quantity, so only the first two can stop them. |
| R21 | **The FX rate.** A sell fill in another currency than the Account's is converted with the rate for the UTC date of its `bookedAt` (orders R34). When that rate is missing or too old for the outside date, the entry does not fit; at the platform time the rule of today decides, `NoFxRate` included. |

### 4.5 The ledger replay

| ID | Rule |
| --- | --- |
| R22 | **A ledger replay in the same database transaction (roadmap W5).** A fill or an in-kind transfer that is booked on its outside date ends with a ledger replay of its holding (ledger-replay R15), after the Transaction and its legs are written, under the Account lock the flow already holds. The replay takes the place of the projection upsert of holdings R14 and writes the `Holdings` row last. A Transaction booked at the platform time is the last step of its walk and keeps the upsert of today. |
| R23 | **The record.** When a leg differs, each is restated to the cost the walk gives it and one `LedgerReplay` is added: the cause `Entry`, the Transaction of the flow as `CauseTransactionId`, and no person (`ranBy` `null`), as a record that a flow's reverse caused has none (reverse-in-any-order R20). `Entry` is no longer only a hand entry. When no leg differs, no record is written (ledger-replay R25). The entry's own releasing leg is posted with the cost of R19 and is not a restated leg (backdated-entries R22). |
| R24 | **Cost only (roadmap W6).** A restated Transaction keeps its cash, its fee, its FX rate, its tax and its `bookedAt`. The flow raises `TransactionPosted` as today; the replay raises no event. |
| R25 | **The check before the write.** Whether the entry fits is decided before the Transaction is built, because its `bookedAt` is an argument of the factory. The Domain plans the holding with the candidate leg added to the legs as read. Nothing is written and rolled back to find the instant. |

### 4.6 The stored results

Roadmap LR7 asks for an answer for every stored result that was written on the rule that the past of a Custodial account does not change. The answer is the same for each: the stored result is never restated (roadmap W8), and a day that it already counts is not open.

| ID | Rule |
| --- | --- |
| R26 | **One answer.** No stored valuation, accrual row, entitlement, reconciliation run or report execution is changed or made again by a late record. A flow books on a past day only when no stored result of the Account counts that day yet; then the result is stored later, with the Transaction in it. |
| R27 | **Stored valuations.** A day up to `valuedThrough` is not open (R6). A valuation is stored only for a day that is the last final day or earlier (valuation-run R4, R15), so `valuedThrough` never passes the last final day and the first term of R6 already covers it. The date stays in R6 so that the rule does not depend on that. The valuation run does not change. In the same way `advisoryFeeAccruedThrough` is never after `valuedThrough` (advisory-fee-accrual R17), so it changes no open day, and it is in R6 for the same reason. |
| R28 | **Interest accruals.** A day up to `interestAccruedThrough` is not open (R6): the accrual row of that day was worked out on its day balance (interest-run R16–R18) and is never changed. So that yesterday stays open, the daily job `interest-run` starts its run with the as-of date `D` = the last final day, not yesterday (this changes interest-run R31). The accrual of a day is then written two days later, with the stored valuation of that day, and the run of the 2nd of a month posts the month before. A manual run still takes an as-of date up to yesterday (interest-run R32), and an account closure still accrues through yesterday (interest-run R33): each closes yesterday for the accounts it accrues (example 5). Nothing else of the interest run changes. |
| R29 | **Entitlements.** The entitlements of a corporate action are fixed from the `Holdings` rows at its `effectiveAt` (corporate-actions R22; a dividend's entitled quantity too, dividends). An entry with a security leg does not fit when a corporate action of its Tenant in its Instrument, `Effective` or `Applied`, of any kind, has an `effectiveAt` after `c`: the fixing did not count the leg, and the ledger must not say that the shares were held then. It is booked at the platform time, as today. An entry with cash legs only is not concerned. |
| R30 | **The closed period.** A close date is at most the last final day when it is set (period-close R7), and an open day is after the last final day, so an open day is in the open period. To leave no gap when a flow and a close meet at midnight, a flow that is about to book on a day before today reads the close date with the lock of period-close R15, after the Account lock, and an instant in the closed period does not fit. A flow that books at the platform time takes no lock on the Tenant row, as today (period-close R16). |
| R31 | **The tax year, the runs and the reports.** The tax year read answers only from 2 April, when 31 March is final (tax-year-events R4); no open day is in a tax year that can be read. A bank or custodian reconciliation run compares sums of an instant and reads no date of a leg, so a late record changes no run. A report execution stays as it was written (roadmap W8); a report for a period that includes yesterday can differ when it is run again, as a valuation of yesterday can (account-valuation R13). |
| R32 | **What no longer changes, and from when.** The position and the cost of a day `d` of a Custodial account no longer change by a new Transaction once `d` is not an open day: at the latest from 00:00 UTC of `d + 2`. This replaces "the position of a past day never changes" (account-valuation R8, cost-on-a-past-day R12, interest-run R16). It is the same moment at which the price and rate rows of `d` become final (market-data-history R4). |

Each stored result, in one table:

| Stored result | Written when | What keeps a late record away from it |
| --- | --- | --- |
| Stored valuation of day `d` | By the valuation run, when `d` is the last final day or earlier | The last final day and `valuedThrough` (R27) |
| Accrual row of day `d` | By the daily job two days later; by a manual run or an account closure up to the next day | `interestAccruedThrough` (R28) |
| Entitlement | When its corporate action becomes effective | `effectiveAt`, for an entry with a security leg (R29) |
| Close date | By a TenantAdmin, for a day up to the last final day | The last final day, and the lock (R30) |
| Tax year read, FIF income, income summary | Read from 2 April for a year that ended 31 March | The last final day (R31) |
| Bank and custodian reconciliation run | At an instant, from sums | Nothing is needed (R31) |
| Report execution | When a person or a job runs it | Nothing; it is not restated (R31) |

### 4.7 The four flows

| ID | Rule |
| --- | --- |
| R33 | **Deposit.** The `TransferIn` of a matched receipt (deposit-matching R32) is booked by R11 with the line's value date, for a match by reference and for a match by hand. It adds cash, so it fits whenever its day is open (R17). The line's match time and `ReceivedAt` stay the platform time. |
| R34 | **Payout.** The `TransferOut` of a paid withdrawal (withdrawals R40, R41) is booked by R11 with the debit line's value date, when the cash check of R16 holds. The remainder write-off and the completion of an account closure that follow a payout in the same database transaction (account-closure R17, R18) keep the platform time. The `Fee` of a fund charge is booked as a payout is, by the value date of its debit line ([fund-charges.md](fund-charges.md) R30; accepted 2026-12-26, landed 2026-12-26). |
| R35 | **Order fill.** The `Buy` or `Sell` of a fill (orders R31, R32) is booked by R11 with the fill's trade date: a buy when the cash check holds, a sell when the position covers it, each with the checks of R20, R21 and R29. The fee is the order's (orders R33) and does not depend on the date. The fill's `postedAt` stays the platform time. Settlement still writes nothing to the ledger (orders R43). |
| R36 | **In-kind transfer.** The `StockIn` or `StockOut` of a confirmed transfer (in-kind-transfers R36, R37) is booked by R11 with the movement's settlement date, a transfer out when the position covers it, each with the checks of R20 and R29. The transfer's completion time stays the platform time. |

### 4.8 What does not change

| ID | Rule |
| --- | --- |
| R37 | **A Reversal keeps the platform time.** The recall of a deposit (bank-returns R3), a returned payout (withdrawals R42), the undo of a match (deposit-matching R30) and a broken trade (trade-settlement R29) post their Reversal at the platform time, whatever date the returning record carries ([reverse-in-any-order](reverse-in-any-order.md) R6). A Reversal is an event of the day it is made in every read as booked. |
| R38 | **Flows with no outside date of the movement.** An interest posting, an entitlement posting, a dividend, the Transactions of a migration batch, the remainder write-off of an account closure and the approval of an adjustment keep the platform time. A dividend is posted when several things have happened (its receipt, its election; dividends R29), and no single record dates it; it stays in the tax year of the instant it was posted (tax-year-events R11). A `Fee` Transaction of the advisory fee run keeps the platform time too ([advisory-fee-collection.md](advisory-fee-collection.md) R10). |
| R39 | **Hand entries and External accounts.** A hand `InternalTransfer` or `FxConversion` between Custodial accounts keeps the platform time (custody-modes R10, R12): a person who could choose the instant could choose the rate. On an External account every rule stays as it is: the caller sets `bookedAt`, and the entry check of [backdated-entries](backdated-entries.md) and the close date bound it. |

### 4.9 Reads, existing data

| ID | Rule |
| --- | --- |
| R40 | **The Transaction item does not change shape.** `bookedAt` of a Transaction of R33–R36 can be the last instant of a day. The detail shows the outside date, and the record of the flow shows when it was processed (the match time of a line, `postedAt` of a fill, the completion time of a transfer). No field says which case of R11 applied: a `bookedAt` at the last instant of the outside date is case 2. `security[].restated` and `ledgerReplay` are those of backdated-entries R31, now also on a Transaction of a flow. |
| R41 | **Ledger replay reads.** `GET /ledger-replays` and `GET /ledger-replays/{id}` can return a record with `cause` `Entry` and `ranBy` `null` (R23). Routes, access and filters are unchanged. |
| R42 | **The ledger check.** A Custodial account is still expected to show nothing (ledger-check R21). The order of writing can now differ from the order of the walk there, and R19 and R22 keep the stored cost equal to the walk. The cash walk of a Custodial account stays as booked, and R16 keeps it at 0 or above from a dated entry on. |
| R43 | **Existing data.** No posted row is changed by this slice. A Transaction posted before it keeps its `bookedAt`. A record that is stored and not processed, and a fill that is `Pending`, are booked by R11 when they are posted. The script changes one CHECK. An Account that the daily job accrued through yesterday before the deploy has yesterday closed on that day only. |
| R44 | **A reason in the log.** When a late record is booked at the platform time, the flow logs the record's PublicId and why: `DayNotOpen`, `Cash`, `Holding`, `FxRate`, `CorporateAction` or `ClosedPeriod`. The reason is not stored and is on no read. |

Policies: none added.

---

## 5. Domain

The names of new types and members are working names; the landing notes fix them.

| Type | Kind | Change |
| --- | --- | --- |
| `LedgerDay` | Static (existing, `src/Domain/Valuations`) | Gains `Last(day)`: `End(day)` less one tick (R12) |
| `OpenDays` | Static (new, `src/Domain/Ledger`) | `First(lastFinalDay, valuedThrough, interestAccruedThrough, closureCompletedOn, createdOn)`: the day after the latest of the first four, a `null` left out, and not before `createdOn` (R6). `Contains(first, today, day)`. It reads no clock and no store |
| `OutsideDateBooking` | Static (new, `src/Domain/Ledger`) | `Candidate(outsideDate, now, firstOpenDay)`: `LedgerDay.Last(outsideDate)` when the record is late and its day is open, else none (R10, R11). `FitsCash(steps, candidate, amount)`: R16, on the cash steps as booked. `FitsHolding(legs, candidateLeg)`: R19, R20, from `HoldingWalk.PositionAt` and `HoldingRebuild.Plan` with the candidate leg added |
| `LedgerReplay` | Entity (existing) | `Record` accepts the cause `Entry` with no person (R23). A `Repair` still needs one |
| `LedgerReplayCause` | Enum (existing) | No new value. `Entry = 1` now also names a flow's Transaction booked on its outside date |
| `Transaction` | Aggregate (existing) | No change. `PostBankDeposit`, `PostPayout`, `PostBuy`, `PostSell`, `PostTransferIn` and `PostTransferOut` keep their `bookedAt` parameter and do not know how it was chosen (custody-modes R13) |
| `Account` | Aggregate (existing) | No change. `ValuedThrough` and `InterestAccruedThrough` are read |
| `HoldingWalk`, `CashWalk`, `HoldingRebuild`, `AverageCost`, `ClosedPeriod`, `ValuationRules` | Existing | No change |

Invariants:

- The `bookedAt` of a Transaction of a flow of R4 is the platform time at which it was posted, or `LedgerDay.Last` of the outside date in its detail.
- A Transaction is never booked on a day that was not an open day of its Account when it was posted, except at the platform time.
- At the moment a stored valuation or an accrual row of day `d` is written, it counts every Transaction that will ever be booked on `d` or earlier on that Account.
- After a Transaction with a security leg is booked on its outside date, the ledger check of its holding answers `Agrees`.
- No Transaction is written with a `bookedAt` in the closed period of its Tenant (period-close R13).

Domain events: none.

[domain-model.md](../domain-model.md) has `LedgerDay.Last`, `OpenDays` and `OutsideDateBooking` (§12).

---

## 6. Database

Forward only. Do not add EF migrations.

### 6.1 Script `0068_flow_ledger_replays.sql`

| Table | Change | Index / FK |
| --- | --- | --- |
| `LedgerReplays` | `CK_LedgerReplays_RanBy` becomes `[Cause] <> 0 OR [RanByUserId] IS NOT NULL`: only a `Repair` must name a person (R23). Today an `Entry` must too | None |

No column is added. `Transactions.BookedAt` already holds 7 decimal places of a second. No table stores which case of R11 applied or the first open day of an Account: both follow from data that is already stored.

No change to `Accounts`, `InterestAccruals`, `StoredValuations` or the tables of the flows.

[database-design.md](../database-design.md) has the CHECK (§12).

---

## 7. Application use cases

The names of new helpers are working names; the landing notes fix them.

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Helper | `FlowBookedAt` (new, `Application/Transactions`) | The instant of R11, and the reason when a late record gets the platform time | With the Account locked: reads the clock, the dates of R6 and, for a late record with an open day, the cash steps as booked or the legs of the holding (`HoldingPositions`), the corporate actions of the Instrument (R29) and the close date under the lock of period-close R15 (`ClosedPeriodGuard.ReadAsync`) |
| Service | `ProcessStatementLines`, and the match by hand (existing) | unchanged | The deposit takes its `bookedAt` from `FlowBookedAt` with the line's value date (R33) |
| Service | `BankPayouts` (existing) | unchanged | The payout takes its `bookedAt` from `FlowBookedAt` with the debit line's value date and its amount (R34) |
| Service | `PostOrderFills` (existing) | unchanged | The fill takes its `bookedAt` from `FlowBookedAt` with the trade date; a sell booked on its trade date releases the cost of R19; a fill booked there ends with `ILedgerReplays.ReplayHoldingAsync` with the Transaction as the cause, in place of `HoldingProjection` (R35, R22) |
| Service | The posting of a confirmed in-kind transfer (existing) | unchanged | As a fill, with the movement's settlement date (R36) |
| Service | `ILedgerReplays.ReplayHoldingAsync` (existing) | unchanged | Accepts a cause Transaction with no person (R23) |
| Job | `InterestRunRecurringJob` (existing) | unchanged | Starts each run with `D` = `ValuationRules.LastFinalDay` (R28). `StartInterestRun` keeps "at most yesterday" |
| Service | `BankRecalls`, the returned payout, `UnmatchStatementLine`, the break of a fill, `RunInterest`, the apply step of corporate actions, the post of a migration batch, the approval of an adjustment (existing) | unchanged | No change (R37, R38) |
| Command | `CreateInternalTransfer`, `CreateFxConversion` (existing) | unchanged | No change (R39) |

Where each rule lives:

| Rule | Where |
| --- | --- |
| The last instant of a day (R12) | `LedgerDay.Last` |
| The first open day (R6) | `OpenDays.First` |
| Late, open, the candidate (R10, R11) | `OutsideDateBooking.Candidate` |
| Cash and holding fit (R16, R19, R20) | `OutsideDateBooking.FitsCash`, `FitsHolding` |
| The FX rate, the entitlement, the closed period (R21, R29, R30) | `FlowBookedAt` |
| The released cost at its place (R19) | The flow, from `HoldingPositions.PositionAtAsync`, as `EntryHoldingCheck` does for a hand `Sell` |
| The ledger replay and its record (R22, R23) | `ILedgerReplays`, called by the two flows with a security leg |
| The as-of date of the daily interest job (R28) | `InterestRunRecurringJob` |

---

## 8. API

No route is added and no body or item changes shape.

Rules of this spec on existing routes:

| Method | Route | Rule from this spec |
| --- | --- | --- |
| GET | `/transactions`, `/transactions/{id}` and every read with a Transaction item | `bookedAt` of a deposit, a payout, a fill or an in-kind transfer on a Custodial account can be the last instant of its outside date (R11, R40). `security[].restated` and `ledgerReplay` can be set on a Transaction of a flow |
| GET | `/ledger-replays`, `/ledger-replays/{id}` | `cause` `Entry` with `ranBy` `null` (R41) |
| GET | `/accounts/{id}`, `/accounts/{id}/interest-accruals` | `accruedInterest`, `interestAccruedThrough` and the accrual rows follow the daily job two days behind the clock, not one (R28) |
| GET | `/accounts/{id}/valuation?date=` | The valuation of yesterday can change with a late record (R32) |
| POST | `/statement-lines/{id}/match` | The deposit is booked by R11 (R33) |
| POST | `/transactions`, `/transactions/transfer`, `/transactions/fx`, `/transactions/fx/quote` | Unchanged. `bookedAt` for a Custodial account → 400 (custody-modes R10) |

### 8.1 Bodies

The deposit of example 1, processed on Tuesday at 02:00, on `GET /transactions/{id}` (the other fields as deposit-matching §8.1):

```json
{
  "type": "TransferIn",
  "bookedAt": "2026-12-07T23:59:59.9999999Z",
  "source": { "kind": "BankFeed", "id": "<statement line publicId>" },
  "bankReceipt": { "valueDate": "2026-12-07", "reference": "K7M3Q9PXB", "payerName": "J Smith", "payerAccount": "****8900" }
}
```

The record of example 3, on `GET /ledger-replays/{id}` (the other fields as ledger-replay §8.1):

```json
{
  "cause": "Entry",
  "causeTransactionId": "<publicId of T1>",
  "ranBy": null,
  "restatedLegs": 1,
  "costBefore": 2200.0000,
  "costAfter": 2080.0000
}
```

### 8.2 Errors

None. This spec adds no refusal and no problem code (R14).

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for field rules.

---

## 9. UI

None in this slice. The Adviser Portal and the Customer Portal already show the value date of a deposit and of a payout, the trade date of a fill and the settlement date of a transfer under the row, and they sort activity by `bookedAt`. A row booked on its outside date moves to that day. The portals print `bookedAt` in browser local time, so such a row would show the last minute of its day in local time (`12:59` of the next day in New Zealand in summer), not 23:59.

"Accrued interest" shows one day less than before at any moment (R28).

The portal view is [adviser-portal-outside-date](../adviser-portal/adviser-portal-outside-date.md) (accepted 2026-11-30): the "Booked at" of a Transaction booked on its outside date shows that date with "UTC" and the end of the day in local time in the Adviser Portal, and the date alone in the Customer Portal (C57); the interest pages and the Customer's account page say that interest is accrued through the last final day.

### 9.1 Seeds, hosting and the simulator

No change to `TestSeed`, the demo seed, AppHost or the VPS. The seeds build dated Transactions directly, as before (custody-modes R13).

The simulator does not change. A receipt can already be given a value date before the simulator day (deposit-matching R41), and a line or a report that is pulled after midnight UTC is late by itself. The simulator clock is never behind the real clock, so a date it stamps is today or later for the platform unless the record is processed on a later day.

The `worker` job `interest-run` keeps its schedule, 00:30 UTC. Only the as-of date of its runs changes.

---

## 10. Tests

| Project | Assert |
| --- | --- |
| Domain.UnitTests (`Valuations/LedgerDayTests`) | R12: `Last(2026-12-07)` is `2026-12-07T23:59:59.9999999Z`; it is before `End` of the day and after every other instant of the day; `LedgerDay.Of(Last(d))` is `d` |
| Domain.UnitTests (`Ledger/OpenDaysTests`) | R6, R7: with the clock on Tue 8 Dec, the first open day is Mon 7 Dec for an Account with no dates, with `valuedThrough` 5 Dec, and with `interestAccruedThrough` 6 Dec; it is Tue 8 Dec with `interestAccruedThrough` 7 Dec; it is Wed 9 Dec with `interestAccruedThrough` 8 Dec, and then no day is open; it is Tue 8 Dec for an Account created on 8 Dec, and for one whose closure completed on 7 Dec; a day after today is not open |
| Domain.UnitTests (`Ledger/OutsideDateBookingTests`) | R10, R11: the three rows of example 1, and the line dated after today; a record of today has no candidate. R16, R17: the two rows of example 2; a deposit fits whatever the balance; a later step that was already below 0 stops an entry that takes cash; a reversed pair counts as booked. R19, R20: the two sell fills of example 4 with the released cost 800; T1 of example 3 fits and its plan restates F2 to −520; a leg before a `Split` does not fit; a fault before the place does not fit; a sale that a later sale needs does not fit |
| Domain.UnitTests (`Entities/LedgerReplayTests`) | R23: a record with the cause `Entry` and no person is accepted; a `Repair` with no person is still refused |
| Application.FunctionalTests (`BankFeed/OutsideDateDepositTests`, `StatementLines/`) | Example 1 with days taken from the clock of the run: a line valued yesterday is booked at the last instant of yesterday, by reference and by hand; a line valued today, tomorrow or three days ago is booked at the platform time; the position of yesterday on `GET /accounts/{id}/valuation` counts the deposit; the item of §8.1. After a manual interest run for yesterday the next line valued yesterday is booked at the platform time (example 5). Two-tenant fixture: a line of one Tenant changes nothing of the other |
| Application.FunctionalTests (`BankFeed/OutsideDatePayoutTests`) | Example 2: the payout of K2 is booked at the last instant of yesterday and the withdrawal is `Paid`; the payout of K3 is booked at the platform time and is `Paid` too. A returned payout and a recalled deposit post their Reversal at the platform time (R37) |
| Application.FunctionalTests (`Broker/OutsideDateFillTests`) | Example 4: the sell fill of 40 dated yesterday releases 800 and leaves 40 / 860 with no ledger replay record; the fill of 70 is booked at the platform time and releases 1,452.50. A buy fill dated yesterday that yesterday's balance does not cover is booked at the platform time. A `Pending` fill posted on the next day takes its trade date. A fill dated yesterday in an Instrument whose corporate action became effective today is booked at the platform time (example 5). The fill's `postedAt` is the platform time in every case |
| Application.FunctionalTests (`InKindTransfers/OutsideDateTransferTests`, `LedgerReplays/`) | Example 3: T1 is booked at the last instant of yesterday, F2 is restated to −520, the row is 160 / 2,080, the record has the cause `Entry`, T1, no person and the figures of §8.1, and the Transaction item of T1 has `ledgerReplay.restatedLegs` 1. The ledger check of the Tenant lists nothing afterwards |
| Application.FunctionalTests (`Interest/`) | R28: the daily job starts its runs with the last final day as the as-of date; an account already accrued through yesterday is left as it is; the run of the 2nd of a month posts the month before; a manual run still accepts yesterday and refuses today. Example 1: the accrual of the day of a late deposit is 1.20 |
| Application.FunctionalTests (`Custody/`) | R39: a hand transfer and a conversion between Custodial accounts keep the platform time, and a body with `bookedAt` → 400. R30: with the close date on the last final day, a line valued yesterday is booked yesterday. `CustodialNoEntryCheckTests` is replaced: a write at the platform time still reads no walk |
| Infrastructure.IntegrationTests (`AppliedSchema/LedgerReplayCausesSchemaTests`) | `LedgerReplays` takes a row with cause 1 and no person, and still refuses a row with cause 0 and no person. A second apply changes nothing |

The functional tests use the platform clock. They take "yesterday" from the `bookedAt` they read back or from one read of the clock, so that a run across midnight UTC does not fail them.

The partitions of this slice are `BankFeed`, `StatementLines`, `Withdrawals`, `Broker`, `Orders`, `InKindTransfers`, `Interest`, `Custody`, `LedgerReplays`, `LedgerChecks` and `Transactions` on Application.FunctionalTests, and all of Infrastructure.IntegrationTests, because it adds a script.

---

## 11. Locked in this spec

No new ADR. [ADR 0021](../adr/0021-outside-parties-behind-ports.md) rule 10 has a dated amendment (§12): its body is not rewritten. [ADR 0022](../adr/0022-derived-cost-restated-in-place.md) is edited in place, as the roadmap allows for this ADR: a flow's Transaction booked on its outside date is one more cause of a restatement.

| Item | Lock |
| --- | --- |
| The two instants | The platform time, or the last instant of the outside date. No third date |
| The outside date | The value date of a bank line, the trade date of a fill, the settlement date of a custody movement; read as a UTC date |
| Open day | After the last final day, after `valuedThrough` and `interestAccruedThrough` of the Account and after the day its latest closure completed; not before the day it was created; up to today |
| Fit | Cash as booked from the entry's step on; the position at its place for a sale or a transfer out; the walk of the holding; the FX rate; no corporate action effective after it; not in the closed period |
| When it does not fit | The platform time, with the rules of today. Nothing refused, nothing held |
| Cost | A late sale releases the cost of its own place; a ledger replay follows a fill or a transfer booked on its outside date; the record has the cause `Entry` and no person |
| Stored results | Never restated. The daily interest job accrues through the last final day |
| Who | No person chooses a date. Hand entries on a Custodial account keep the platform time |
| Script | `0068_flow_ledger_replays.sql` |
| Routes, permissions, problem codes, events, ports, jobs, settings | None |

### Points confirmed

Confirmed on 2026-11-30, every one as recommended. Each point states the recommendation, written into the rules above, and the alternative that was not taken.

1. **This spec is the first half of roadmap LR7; history is still not entered** (§2 Out). Roadmap LR7 names two things: a flow books at its outside date, and history can be entered. Recommended: only the first. Under roadmap W8 a write can only go where nothing is stored yet, and that is at most yesterday. Older history of a Custodial account is the history of another provider's books, which the platform did not keep and cannot check; an External account records it with dated entries, and a migration batch brings the balances. Alternative: a dated migration, which books a batch at its `asOfDate` on an account that has no stored result yet. It needs the valuation run and the interest run to leave an unused account alone, a new first day of an account, and its own worked example; it would be a spec of its own.
2. **The floor is the last final day and every stored-through date of the Account** (R6). Roadmap Q11 gives the starting point "no earlier than the day after the earliest stored-through marker". This refines it in two places: it is the latest date that counts, because a day that any stored result counts is closed; and the last final day is a floor for every Account, also one with no stored result. Recommended: a day is then final for prices, rates, valuations, accruals and the close date at one moment, and no flow needs the close date in normal running. Alternative: the dates of the Account only, which leaves a new account open back to the close date and makes every flow read the close date under the lock.
3. **The daily interest job accrues through the last final day** (R28). Recommended: with the job at yesterday, yesterday is closed for every Account 30 minutes after midnight and this spec would change almost nothing; an accrual is a stored result, and it should wait until its day is final, as a stored valuation does. The cost: accrued interest is shown a day later, and a month is posted on the 2nd. Alternatives: keep yesterday and run the job late in the day; or keep yesterday and store a correcting accrual row when a late record changes an accrued day, which gives a second row per day and an interest posting that can be negative.
4. **An outside date is a UTC date, and a date after today is the platform time** (R5, R11). Recommended: the platform has no time zone of a party and should not guess one. It also keeps a simulator whose clock is ahead from booking in the future. Alternative: a time zone per connection, and the party's local day mapped to instants.
5. **A late record is booked at the last instant of its day; a record of today at the platform time** (R11–R13). Recommended: the record then falls after everything that was already booked on its day, the order of the dates stays closest to the order of writing, and a sale reported after midnight still finds the purchase of that evening. The common case, a record processed on its own day, does not change at all. Alternatives: the first instant of the day, which puts a late record before everything of its day and makes most late sales not fit; `23:59:59Z`, which a hand transfer of that second could follow; noon.
6. **A record older than the open days is booked at the platform time, not on the first open day** (R11). Recommended: a Transaction is then booked on a date that someone gave, the party or the platform. Alternative: the first open day, which gives a deposit valued on Friday and read on Monday one more day of interest, on a date nobody stated.
7. **Nothing is refused or held** (R14). Recommended: a deposit is a fact of the bank, and a flow that waits for a date would need a new reason, a retry and a person to clear it. Booking now is what happens today. Alternative: hold a late record that does not fit, as a fill waits for cash.
8. **Four flows: deposit, payout, fill, in-kind transfer** (R4, R33–R38). Recommended: each posts one Transaction from one stored record that carries the party's date of the movement. A Reversal keeps the platform time because every read as booked treats it as an event of its own day (reverse-in-any-order R6). A dividend, an entitlement posting, an interest posting and a migration batch have no single record that dates them. Alternative: also the dividend on the value date of its receipt, which would move a dividend into the tax year the money arrived in when the two differ by a day.
9. **The cash of a Custodial account is checked as booked** (R16). Recommended: it is how the valuation, the day balance and the ledger check read that cash, and a flow's Reversal there is an event of its own day. Alternative: a reversed pair left out, as on an External account, which would let a payout be placed before a deposit that was later recalled.
10. **A security leg is not booked before a corporate action took effect** (R29). Recommended: the set of entitled accounts is fixed once and never grows (corporate-actions R22); a holding that appears before the fixing afterwards would show an account that held the shares and got nothing. Alternative: book it there and fix the entitlement again, which restates a stored result.
11. **The close date is read under the lock only on the dated path** (R30). Recommended: the guarantee of period-close R13 then has no gap, at the cost of one shared lock on a rare path. Alternative: no read, and accept that a flow and a close can pass each other in the second around midnight.
12. **The cause `Entry` with no person, and one CHECK** (R23, §6). Recommended: it is an entry placed in the past, as a hand entry is, and a flow's reverse already writes `Reversal` with no person. Alternative: a new cause, `FlowEntry`, which every reader of the cause must learn.
13. **No new field on the Transaction item, and nothing stored about the choice** (R40, R44). Recommended: the detail shows the outside date, the flow's record shows the processing time, and the `bookedAt` shows which was used. The reason a late record got the platform time is in the log. Alternative: `bookingBasis` on the item (`PlatformTime`, `OutsideDate`) with the reason, in a new column.
14. **No setting** (§2 Out). Recommended: one rule for every Tenant; a firm cannot choose how its ledger is dated. Alternative: a Tenant option that keeps the booking of today.
15. **ADR 0021 rule 10 is amended with a date, not rewritten** (§12). Recommended: the rule of docs/README.md for ADRs. Custodial roadmap P4 and D2 point here.
16. **Two glossary terms: "Outside date" and "Open day"** (§12). Recommended: other docs already write "outside date" without an entry, and "open day" is what the rules test. "Late record" and "first open day" are explained inside them. "Open day" is an attribute of a Custodial account for its flows; the "open period" of a Tenant is every instant after its close date, and an open day is always in it. Alternative: "Booking day" for the first, "Unfinal day" for the second.
17. **The known issue keeps its row, with a narrower text** (§12). Recommended: "a deposit entered today cannot be dated yesterday" is closed for a record of the bank; "no past activity can be built through the API" stays, and stays not planned. Alternative: close the known issue and move the second sentence to custody-modes as a rule.
18. **The simulator does not change** (§9.1). Recommended: a late record can already be made, with a value date or by waiting for midnight. Alternative: a control that gives a fill a trade date.

### Found while writing

- **The gain is one day, and mostly after an outage.** A New Zealand bank's value date is today or tomorrow in UTC for most of its day, so its lines are rarely late. A record is late after a feed outage, when a fill waited, when a job run crosses midnight, and for a party west of UTC. Roadmap Q11 said the cost of the gap was small; this spec closes that gap and no more.
- **The existing docs already treat yesterday as not final.** A price row of yesterday can change, a stored valuation waits two days, and the tax year read waits until 2 April (account-valuation R13, valuation-run R4, tax-year-events R4). Only the interest accrual and the sentence "the position of a past day never changes" did not.
- **A tax year ends inside a UTC day.** A late fill with the trade date 31 March is booked at 23:59:59.9999999 UTC, which is in the next tax year, because the year ends at 11:00 UTC (tax-year-events R3). A fill processed on 31 March before 11:00 UTC is in the old one. It is the same limit as the first 13 hours of period-close R6: a day is a UTC date.
- **Each flow already keeps its processing time.** The match time of a line, `postedAt` of a fill, the paid time of a withdrawal and the completion time of a transfer are platform times. That is why the Transaction needs no second time.
- **A late fill is still not entitled.** A buy fill with a trade date before an ex-date, processed after the action took effect, gets no entitlement today and gets none after this slice (corporate-actions R22). R29 only keeps the ledger from saying that the shares were held at the fixing.
- **A valuation of yesterday can now change by a Transaction, not only by a price.** `GET /accounts/{id}/valuation?date=` of yesterday carries no "final" mark today and needs none.
- **`Custody/CustodialNoEntryCheckTests` holds the rule this spec changes** (backdated-entries R3: a write on a Custodial account is not checked along a walk). It is replaced by the tests of §10.
- **The interest job and the valuation run now fix the same day on the same day,** at 00:30 and at 13:00 UTC. The interest job could move behind the valuation run; nothing needs it.
- **The manual interest run closes yesterday for a whole Tenant.** A SystemAdmin who catches up through yesterday gives every later record of that day the platform time until midnight. It is right by W8, and it is visible only in the log (R44).
- **Two more floors came from the valuation run.** Its first day of an Account is the day the Account was created, and a day on which a closure completed is the last day of a Closed account (valuation-run R3). A receipt that waited in suspense and is matched by hand to an Account opened today, and a fill that waited on a Closed account until it was reopened, would otherwise be booked on a day the Account did not exist or ended Closed. Both are in R6.
- **Withdrawable and unsettled cash are not touched.** They are sums of now over posted fills and do not read `bookedAt` (orders R44).

Still open, not this slice:

- History on a Custodial account: a dated migration, and a link from a migration batch to the External account that holds the earlier history
- A dividend on the value date of its receipt; an entitlement posting on its ex-date; an interest posting on the last day of its month
- The Reversal of a flow on the date of the returning record
- An adjustment with an effective date
- A correcting accrual for a deposit that is valued before the open days
- A time zone per outside party
- `bookingBasis` on the Transaction item, and the open days on the Account item
- A portal hint that a row was booked on its outside date: [adviser-portal-outside-date](../adviser-portal/adviser-portal-outside-date.md) (accepted 2026-11-30)

---

## 12. Changes to other docs

Made when this spec was accepted (2026-11-30). Each doc was changed in place.

| Doc | Change |
| --- | --- |
| [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) | §5 LR7: the spec line. §7 Q11: the answer of 2026-11-29 is replaced for flows and stands for history; the refinement of the starting point. §2: "`bookedAt` on a Custodial account", "Stored results that rely on a past that does not change" and "History on a Custodial account". §3 target 6. §8 row LR7: accepted. §9: the docs this spec changed |
| [custodial-roadmap.md](../roadmaps/custodial-roadmap.md) | P4 and D2: a flow books on its outside date while that day is open. X2 and the tracking rows: LR7 accepted for flows; "History cannot be entered" stays for history |
| [adr/0021](../adr/0021-outside-parties-behind-ports.md) | A dated amendment to rule 10, and the row "Book a flow's Transaction at the outside date" of the alternatives |
| [adr/0022](../adr/0022-derived-cost-restated-in-place.md) | In place: a flow's Transaction booked on its outside date causes a restatement, on a Custodial account too |
| [known-issues/custodial-account-gaps.md](../known-issues/custodial-account-gaps.md) | The row "History cannot be entered": a flow dates a late record up to one day back; older history stays not planned |
| [custody-modes.md](custody-modes.md) | I3 and the summary table: the server takes the booking time from the outside party's record. R10 and R12: the four flows and R11 here. R13 and "Why the server sets the time". History row |
| [posting.md](posting.md) | R9: a flow's entry booked on its outside date is checked from its own step on, as booked. R24: `bookedAt` of a flow. History row |
| [backdated-entries.md](backdated-entries.md) | R3: a flow's Transaction booked on its outside date is checked and ends with a ledger replay, by this spec. R28: `Entry` is also a flow's Transaction, with no person. "Still open" |
| [ledger-check.md](ledger-check.md), [ledger-replay.md](ledger-replay.md) | ledger-check R21: the order of writing can differ on a Custodial account, and the cost still agrees. ledger-replay R20, R26 and §6: `Entry` with no person, and the CHECK |
| [reverse-in-any-order.md](reverse-in-any-order.md) | R6 and R17: unchanged, with a note that an original can be booked on its outside date |
| [period-close.md](period-close.md) | R13 and R16: a flow books at the platform time or on an open day, which is after the last final day; the lock on the dated path. R25: the position of a day of a Custodial account |
| [interest-run.md](interest-run.md) | R16: the day balance of a day no longer changes once the day is not open. R31: the daily job accrues through the last final day, and the 2nd posts the month. R35: the two fields follow two days behind. History row |
| [valuation-run.md](valuation-run.md), [account-valuation.md](account-valuation.md), [cost-on-a-past-day.md](cost-on-a-past-day.md) | valuation-run R2 and R10, account-valuation R8 and R13, cost-on-a-past-day R12: the position and the cost of a day of a Custodial account can change while the day is open, and not after |
| [deposit-matching.md](deposit-matching.md), [withdrawals.md](withdrawals.md), [orders.md](orders.md), [in-kind-transfers.md](in-kind-transfers.md) | deposit-matching R32, withdrawals R41, orders R32, R34 and R42, in-kind-transfers R37: `bookedAt` by R11 here. History rows |
| [bank-returns.md](bank-returns.md), [trade-settlement.md](trade-settlement.md), [migration-batches.md](migration-batches.md), [dividends.md](dividends.md) | A note at bank-returns R3, trade-settlement R29, migration-batches R22 and dividends R37: the platform time stays (R37, R38 here). No rule changes |
| [corporate-actions.md](corporate-actions.md) | R22: a late fill or transfer is not booked before `effectiveAt` (R29 here) |
| [tax-year-events.md](tax-year-events.md) | R32: on a Custodial account a flow can book up to one day back, never into a tax year that can be read |
| [api-design.md](../api-design.md) | §7: `bookedAt` of a flow's Transaction. Change log |
| [domain-model.md](../domain-model.md) | `LedgerDay.Last`, `OpenDays`, `OutsideDateBooking`; `LedgerReplayCause.Entry`. Change log |
| [database-design.md](../database-design.md) | The CHECK of `LedgerReplays`. Change log |
| [glossary.md](../glossary.md) | "Outside date" and "Open day" are added. "Day balance", "Daily accrual", "Position of a day", "Cost of a day", "Last final day", "Backdated entry", "Ledger replay" and "Simulator clock": the open days |
| [features/README.md](README.md), [future-plans.md](../future-plans.md) §9, [README.md](../README.md) | Status: LR7 accepted |

---

## 13. Suggested commits

Removed when the slice landed (2026-11-30). The commits are in git.

---

## 14. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/outside-date-booking.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-01 | [advisory-fee-accrual.md](advisory-fee-accrual.md) | R6: `advisoryFeeAccruedThrough`. R8: the first slice that added a date. R27: a note on the new date |
| 2026-12-02 | [advisory-fee-collection.md](advisory-fee-collection.md) | R38: a `Fee` Transaction keeps the platform time |
| 2026-12-26 | [fund-dealing.md](fund-dealing.md) | R4: a deal of units has no outside date; the two entries of a dealing settlement book as a deposit and a payout. Accepted, landed 2026-12-26 |
| 2026-12-26 | [fund-charges.md](fund-charges.md) | R34: the `Fee` of a fund charge takes the booking time of a payout. Accepted, landed 2026-12-26 |
| 2026-12-27 | [fund-pricing-errors.md](fund-pricing-errors.md) | R4: a compensation has no outside date; the firm's payment books as a deposit. Accepted, landed 2026-12-27 |
