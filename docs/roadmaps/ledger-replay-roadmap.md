---
title: Ledger replay roadmap
status: note
language: en
created: 2026-11-29
updated: 2026-12-01
related:
  - ../future-plans.md
  - ../glossary.md
  - custodial-roadmap.md
  - valuation-roadmap.md
  - fif-roadmap.md
  - ../fixes/ledger-write-guards.md
  - ../known-issues/custodial-account-gaps.md
  - ../adr/0021-outside-parties-behind-ports.md
  - ../adr/0022-derived-cost-restated-in-place.md
  - ../features/ledger-check.md
  - ../features/ledger-replay.md
  - ../features/backdated-entries.md
  - ../features/reverse-in-any-order.md
  - ../features/cost-on-a-past-day.md
  - ../features/period-close.md
  - ../features/outside-date-booking.md
  - ../features/closed-day-valuations.md
  - ../features/closed-tax-year.md
  - ../features/tenant-admin-ledger-reads.md
  - ../features/closed-day-market-data.md
  - ../features/broken-trade-retry.md
  - ../features/market-data-history.md
  - ../features/posting.md
  - ../features/holdings.md
  - ../features/buy-sell.md
  - ../features/split.md
  - ../features/leg-accounts.md
  - ../features/custody-modes.md
  - ../features/adjustments.md
  - ../features/transaction-source.md
  - ../features/trade-settlement.md
  - ../features/in-kind-transfers.md
  - ../features/corporate-actions.md
  - ../features/interest-run.md
  - ../features/account-valuation.md
  - ../features/valuation-run.md
  - ../features/tax-year-events.md
  - ../features/tax-cost-threshold.md
  - ../features/fif-report.md
  - ../features/valuation-history.md
  - ../features/income-summary.md
  - ../features/migration-batches.md
  - ../adviser-portal/adviser-portal-dashboard.md
  - ../adviser-portal/adviser-portal-period-close.md
  - ../adviser-portal/adviser-portal-valuation-of-a-day.md
  - ../adviser-portal/adviser-portal-outside-date.md
  - ../adviser-portal/adviser-portal-ledger-check.md
  - ../adviser-portal/adviser-portal-closed-day-valuations.md
  - ../adviser-portal/adviser-portal-closed-tax-year.md
  - ../backoffice/back-office.md
  - ../backoffice/back-office-ledger.md
  - ../customer-portal/customer-portal.md
---

# Ledger replay roadmap

This document plans ledger replay: rebuilding the cost of a holding by walking its Transactions again in order, and the things that need it. These are the items X2 ("cancel and rebook, replay") and X3 (period close) that [custodial-roadmap.md](custodial-roadmap.md) §13.1 moved out of the custodial plan on 2026-11-25, because they are not about Custodial accounts only.

It was written to answer one question first: is ledger replay one feature, or something heavier? The answer is heavier (§1). The rest of the document plans it.

How to use this document:

- It is a `note`, not a build contract. Each item in §5 needs its own discussion and Feature Spec (or ADR) before any work starts. Do not create tables, routes or handlers from this file.
- Names in this file are working names. They become glossary terms only when a spec adopts them. "Ledger replay" and "Latest security activity" are glossary terms already; the spec of LR1 added "Holding walk", "Cash walk", "Releasing leg", "Walk fault" and "Ledger check" (accepted 2026-11-29); the spec of LR2 added "Restatement" and "Ledger repair" (accepted 2026-11-29); the spec of LR3 added "Backdated entry" and "Entry check" (accepted 2026-11-29); the spec of LR4 added "Reverse check" (accepted 2026-11-29), and "Latest security activity" names no rule since then; the spec of LR5 added "Cost of a day", "Average cost" and "Unrealised gain" (accepted 2026-11-30); the spec of LR6 added "Period close", "Close date" and "Closed period" (accepted 2026-11-30); the spec of LR7 added "Outside date" and "Open day" (accepted 2026-11-30); the spec of LF2 added "Closed tax year" (accepted 2026-11-30).
- The decisions in §7 were confirmed in discussion on 2026-11-29, every one as recommended. The first spec that needs one writes it as a rule and may refine it.
- The order in §8 is a recommendation. LR1 was opened by choice on 2026-11-29; its spec was accepted and landed the same day. LR2 was opened on 2026-11-29; its spec and ADR 0022 were accepted and landed the same day. LR3 was opened on 2026-11-29; its spec was accepted and landed the same day. LR4 was opened on 2026-11-29; its spec was accepted and landed the same day. LR5 was opened on 2026-11-30; its spec was accepted and landed the same day. LR6 was opened on 2026-11-30; its spec, [period-close](../features/period-close.md), was accepted and landed the same day. LR7 was opened by choice on 2026-11-30, against the answer of Q11; its spec, [outside-date-booking](../features/outside-date-booking.md), was accepted and landed the same day and covers the first half of the item. No step of the business roadmap needs any of it (§1.3). When an item gets a spec, or lands, update its row in §8.
- §10 lists what is left once LR7 has landed: the follow-ups that the seven specs name and did not build, and the portal pages. §10.3 says which kind of document each step needs. Step 1 (PA1 to PA3) was opened on 2026-11-30: its portal spec, [adviser-portal-period-close](../adviser-portal/adviser-portal-period-close.md), is accepted and landed (2026-11-30). Step 2 (PB1 to PB3) was opened on 2026-11-30: its portal spec, [back-office-ledger](../backoffice/back-office-ledger.md), is accepted and landed (2026-11-30). Step 3 (PA4, PC1) was opened on 2026-11-30: its portal spec, [adviser-portal-valuation-of-a-day](../adviser-portal/adviser-portal-valuation-of-a-day.md), is accepted and landed (2026-11-30). Step 4 (PA5, PA6, PC2) was opened on 2026-11-30: its portal spec, [adviser-portal-outside-date](../adviser-portal/adviser-portal-outside-date.md), is accepted and landed (2026-11-30). Step 5 (LF1, LF2) was opened on 2026-11-30: its two specs are [closed-day-valuations](../features/closed-day-valuations.md), accepted and landed (2026-11-30), and [closed-tax-year](../features/closed-tax-year.md), accepted and landed (2026-11-30). Step 6 (LF4, PA7) was opened on 2026-11-30: its Feature Spec, [tenant-admin-ledger-reads](../features/tenant-admin-ledger-reads.md), is accepted (2026-11-30) and landed (2026-12-01), and its portal spec, [adviser-portal-ledger-check](../adviser-portal/adviser-portal-ledger-check.md), is accepted (2026-11-30) and landed (2026-12-01). Step 7 (LF3, LF5) was opened by choice on 2026-12-01: its two specs are [closed-day-market-data](../features/closed-day-market-data.md) and [broken-trade-retry](../features/broken-trade-retry.md), both accepted and landed (2026-12-01). Step 8 (PA10, PA11, PC3, PC4) was opened on 2026-12-01: its two portal specs are [adviser-portal-closed-day-valuations](../adviser-portal/adviser-portal-closed-day-valuations.md) for PA10 and PC3, accepted and landed (2026-12-01), and [adviser-portal-closed-tax-year](../adviser-portal/adviser-portal-closed-tax-year.md) for PA11 and PC4, accepted (2026-12-01). Nothing else in it is opened.

---

## 1. Assessment

### 1.1 One feature or several

**Several.** Ledger replay is seven items. The first two are the engine. The other five are what the engine is for. Of those, LR6 is a choice. LR7 was decided not to open (Q11, 2026-11-29) and was then opened by choice (2026-11-30); its spec was accepted on 2026-11-30 for the flows, and history stays out. Reasons:

1. **The engine is the small part.** Walking the legs of one holding in order and releasing cost at the average is a short Domain function. `TaxCostLedger` already does it per Customer in NZD ([tax-cost-threshold](../features/tax-cost-threshold.md) R5–R9). The work is in what each use changes.
2. **Ledger replay has no behaviour of its own.** Nobody asks for "a replay". They ask to enter an old trade, to reverse a trade that is not the last one, to see the cost on a past day, or to close a year. Each is a behaviour change with its own rules, callers, refusals and tests.
3. **It changes a rule that every ledger spec leans on.** Posted legs are never updated ([posting](../features/posting.md) R10). The cost that a `Sell` or a `StockOut` releases is stored on its security leg, and the `Holdings` cost is the sum of the legs ([holdings](../features/holdings.md) R14). A rebuild must restate those legs or move that figure somewhere else (Q3). The projection is updated from nine places today. That decision needs an ADR before any spec.
4. **The two custody modes need opposite things.** On an External account the past already changes, because the caller sets `bookedAt`, and nothing is stored about the past. Ledger replay there repairs figures that are wrong today (§2). On a Custodial account the past never changes, and several kinds of stored result rely on that (§2). A write in the past there needs one rule per stored result.
5. **An accepted spec is a build contract.** One spec would fix how cost is restated, what a backdated entry is checked against, when a reverse is allowed and what a closed period refuses, before the first of them has been checked against a worked example.

### 1.2 Two things under one name

Earlier documents say "replay" for two different things. This plan keeps them apart.

| | Ledger replay | A write in the past |
| --- | --- | --- |
| What it is | Working out the cost of one holding again from its legs, in order | A Transaction whose `bookedAt` is earlier than activity that is already posted |
| What it changes | Cost only: the cost of each leg that releases cost, and the cost of the `Holdings` row | The cash and the quantities of every day from that date on, and so everything computed from them |
| What it never changes | Cash, quantity, a fee, an FX rate, a tax amount | — |
| Where it happens today | Nowhere | On External accounts, unchecked (§2). Never on Custodial accounts |

Ledger replay makes the cost right after a write in the past, or after a Transaction is taken out of the middle. It does not decide whether that write is allowed. That is a separate rule in LR3, LR4, LR6 and LR7.

Cash never needs a ledger replay. A cash balance is a plain sum, and there is no stored balance column ([posting](../features/posting.md) R9). What cash needs is a check along the same ordered walk: was the balance below 0 at any step?

### 1.3 What forces it

**Nothing on the business roadmap.** [future-plans.md](../future-plans.md) §9 says ledger replay opens when §1 needs a write in the past. Step 6 did not ([fif-roadmap.md](fif-roadmap.md) §1.2). The two steps left do not either: the advisory fee (step 4) reads the stored valuations of Custodial accounts, and the performance report (step 5), as its row describes it, needs values and cash flows, not cost. Step 5 has no plan yet, so this is to be checked when it opens.

So this plan is a choice, not a precondition. What it would fix is real, and all of it exists today:

- The cost of a holding on an External account follows the order of writing, not the dates (§2).
- A backdated entry is not checked against the position on its date ([ledger-write-guards](../fixes/ledger-write-guards.md), Out of scope).
- A security Transaction can be reversed only while it is the latest security activity on its holding. A broken trade that is not the latest is left for a person to adjust ([trade-settlement](../features/trade-settlement.md) R30, `LaterActivity`). Closed by [reverse-in-any-order](../features/reverse-in-any-order.md) (accepted 2026-11-29).
- A reported tax year can still change on an External account ([fif-roadmap.md](fif-roadmap.md) Q15).

---

## 2. Where we start (2026-11-29)

| Area | Today | Where |
| --- | --- | --- |
| Cash balance | The sum of the cash legs. No stored column. Checked `≥ 0` as it is now, when a write lands | posting R9 |
| Quantity of a holding | The sum of the signed quantities of the security legs. Checked `≥ 0` as it is now | holdings R13, R14 |
| Cost of a holding | `Holdings` cost is the sum of the cost of the security legs. `HoldingProjection.SyncAsync` writes it, called from nine places | holdings R14 |
| A leg that adds cost | Its cost is a fact: price × quantity on a `Buy`, the caller's cost on `StockIn`, `OpeningHoldings`, an in-kind transfer `In` and a migration batch, the signed `costChange` of an `Adjustment` | buy-sell R15, in-kind-transfers R25, adjustments R10 |
| A leg that releases cost | `Sell`, `StockOut`, a sell fill and an in-kind transfer `Out` store `−released`: `released = Round(cost × quantity ÷ quantity held, 4)`. A flow works it out from the `Holdings` row at the moment of writing; a hand `Sell` or `StockOut` on an External account from the holding walk at its own place, and the entry ends with a ledger replay of its holding (accepted 2026-11-29). One function, `AverageCost.Release`, for posting, the holding walk and the tax cost | buy-sell R15; ledger-check R10; backdated-entries R13, R18 |
| A leg with no cost | `Split`, `Bonus`, `Scrip` and a corporate action entitlement store cost `0` | split R12 |
| Posted rows | Never updated or deleted. Two named exceptions: the single write of `ReversedByTransactionId`, and the cost of a releasing leg, which a ledger replay restates with a record (accepted 2026-11-29, ADR 0022) | posting R10; ledger-replay R3, R4 |
| Reversal | Opposite legs; the cost is copied with the opposite sign. Booked at the server's time. A Transaction can be reversed whatever was posted after it, when the reverse check holds: the walk of each holding without the pair has no fault, no later `Split`, `Bonus` or `Scrip` counted the original, and a hand reverse on an External account leaves no cash balance below 0 after the place of the original. The reverse ends with a ledger replay of each holding, on both custody modes (accepted 2026-11-29). A Transaction booked in the closed period is not reversed by hand, and a broken trade there is held; a deposit or a payout of a Custodial account taken back by its flow is not refused (accepted 2026-11-30). A held broken trade can be tried again by a TenantAdmin after a reopening that takes it out of the closed period (accepted 2026-12-01) | posting R11; reverse-in-any-order R4–R18; period-close R20–R23; broken-trade-retry R4–R15 |
| `bookedAt` on an External account | The caller's, any instant up to now. Every hand entry gets an entry check at its own place: an entry that takes cash leaves no balance below 0 from its own step on, and no quantity of its holding is below 0 at any step (accepted 2026-11-29). A `StockOut` dated before the `StockIn` that funds it is refused. Not in the closed period of the Tenant: 400 (accepted 2026-11-30) | custody-modes R11; backdated-entries R2–R19; period-close R14 |
| `bookedAt` on a Custodial account | The server's, read after the Account lock. A deposit, a payout, an order fill and an in-kind transfer book at the last instant of the outside date of their record when the record is late, the day is an open day of the Account and the entry fits there; every other write, and every flow in every other case, at the time it processes its record (accepted 2026-11-30). No person chooses the date | custody-modes R10, R12; outside-date-booking R11; ADR 0021 rule 10 |
| **Two orders** | The released cost on a leg follows the order of writing (`Transactions.Id`) for a flow. The tax cost follows `bookedAt`, then the id. On an External account a hand entry ends with a ledger replay of its holding, so from LR3 on the two walks give the same cost there; a holding that differed before is rebuilt by its next entry or by a ledger repair (accepted 2026-11-29) | tax-year-events R8; backdated-entries R18, R21 |
| Ordered walks that exist | `TaxLedger` and `TaxCostLedger`: per Customer, in NZD, a reversed Transaction and its Reversal left out. The holding walk, per `(Account, Instrument)` in the quote currency, a reversed pair left out; the same walk cut at the end of a valuation day, a pair left out only when both are booked before the cut (accepted 2026-11-30); the cash walk, per Account, as booked. Reads; they write nothing | tax-year-events R7, R8; tax-cost-threshold R5; ledger-check R3–R16; cost-on-a-past-day R3–R8 |
| Position of a past day | Cash and quantity as sums of the legs booked before the day ended, as booked. On an External account a new entry can no longer leave it below 0; rows posted before LR3 can be, and such a quantity is not valued | account-valuation R4, R5, R8; backdated-entries R34 |
| Cost on a past day | A read: each line of a valuation of a day has the cost of the day, the average cost and the unrealised gain, in the quote currency, from the holding walk cut at the end of the day, facts only. A stored valuation line carries them from the first run after the deploy (accepted 2026-11-30) | cost-on-a-past-day R3–R25 |
| Stored results that rely on a past that does not change | On Custodial accounts: interest accruals and `interestAccruedThrough`; stored valuations and `valuedThrough`; entitlements, fixed from the `Holdings` rows when an action becomes effective; the runs of the bank and custodian reconciliations. On External accounts: stored valuations and `valuedThrough` of closed days only, kept closed by the floor on a reopening (accepted 2026-11-30). A closed day reads the price and rate rows it was closed with, so a stored closed day of an External account equals its read for good (accepted 2026-12-01). On both modes: report executions. None is restated: a day that one of them counts is not an open day, and the daily interest job accrues through the last final day so that yesterday stays open (accepted 2026-11-30) | interest-run R16–R19, R31; valuation-run R5, R10; corporate-actions R22; bank-reconciliation R15; outside-date-booking R26–R32; closed-day-valuations R3–R18; closed-day-market-data R11 |
| Holdings damaged before the reversal guard | Listed by the ledger check and repaired by a ledger repair, `POST /ledger-replays` (accepted 2026-11-29). A SystemAdmin and a TenantAdmin of the Tenant read the check and the ledger replay records; a repair stays a SystemAdmin's (accepted 2026-11-30) | ledger-write-guards Decision 8; ledger-replay R27; tenant-admin-ledger-reads R1 |
| History on a Custodial account | Cannot be entered through the API. The seed builds it. A flow dates a late record at most one day back; older history is not planned | [known-issues/custodial-account-gaps.md](../known-issues/custodial-account-gaps.md); outside-date-booking §2 Out |
| Period close | One close date per Tenant, `closedThrough`, set by a TenantAdmin with a record of each change. No Transaction is booked on or before it, and none booked there is reversed by hand (accepted 2026-11-30). The valuation run stores the closed days of External accounts, and a reopening cannot move the date back before the latest stored day of an External account, the stored-through date (accepted 2026-11-30). The tax year read, the FIF report and the income summary mark a closed tax year, worked out on each read; nothing stores it, and the stored report execution is still the only record of what was reported (accepted 2026-11-30). A closed day keeps the prices and the rates it was closed with: a price or a rate row stored after the day was closed is a late row for it, and a read as of that day leaves it out; every row is still stored (accepted 2026-12-01) | period-close R4–R28; closed-day-valuations R15–R18; closed-tax-year R3–R12; fif-report R11; closed-day-market-data R3–R15 |

---

## 3. Target

The plan is done, as far as it is opened, when these hold:

1. **One order.** The cost of a holding is the result of one walk in the order of [tax-year-events](../features/tax-year-events.md) R8, on either custody mode, and the `Holdings` row always equals it (LR1, LR2).
2. **A checked past.** A Transaction with a `bookedAt` earlier than posted activity is accepted only when no cash balance and no quantity falls below 0 at any later step (LR3).
3. **Reverse in any order.** A Transaction that may be reversed can be reversed whatever was posted after it, unless what is left would be invalid (LR4).
4. **Cost on a past day** is a read (LR5).
5. **A closed period stays closed** (LR6, a choice; [period-close](../features/period-close.md), accepted 2026-11-30).
6. **The past of Custodial accounts changes only while a day is open.** A flow books on the outside date of its record while that day is an open day of the Account, at most one day back, and at the time it processes its record otherwise; no stored result is restated, and history is not entered ([outside-date-booking](../features/outside-date-booking.md), accepted 2026-11-30).

---

## 4. Principles

Working rules the plan assumes. Each is open to change in the spec that first needs it.

| # | Principle | Why |
| --- | --- | --- |
| W1 | **One ordering key:** `bookedAt`, then the internal Transaction id. | Decided by tax-year-events R8 for this purpose. Cost, the checks and the tax year then read the same history. |
| W2 | **Facts and derived figures.** The quantity of every leg and the cost of a leg that adds cost are facts. The cost of a leg that releases cost, and the `Holdings` row, are derived. Only ledger replay restates a derived figure, and nothing restates a fact. | A sale does not say what the shares cost. The history before it does. |
| W3 | **The scope is one holding**, an `(Account, Instrument)`. A ledger replay never crosses Accounts. | The average is per holding. A `StockIn`, an in-kind transfer and a migration batch bring their cost as a fact, so nothing flows from one Account's cost into another's. |
| W4 | **A function first.** The walk is a Domain function with no I/O, as `TaxLedger` is. The write stores what the function returns. | It can be tested from a worksheet before any posted row is touched. |
| W5 | **In the same database transaction as its cause**, under the Account lock. | holdings R14. The projection is never out of step with the legs. |
| W6 | **A ledger replay changes cost only.** A later Transaction keeps its cash, its fee, its FX rate and its tax as posted. | They were facts when they were booked: the price paid, the fee charged. |
| W7 | **The sum still holds.** After a ledger replay the `Holdings` cost equals both the walk and the sum of the cost of the legs. | Every test and reader that uses the sum keeps working (holdings R14). |
| W8 | **A stored result of the past is not restated.** A stored valuation, an interest accrual, an entitlement and a report execution stay as written. A write that would contradict one is refused or is corrected by a new entry in the present. | valuation-run R10, interest-run R18. A fee or a tax figure must be explained later by the same numbers. |
| W9 | **Every restatement leaves a record:** what caused it, which legs changed, the cost before and after. | It is the second exception to posting R10. A changed figure with no trace is not acceptable in a ledger. |
| W10 | **Worked example first.** Each item is worked by hand before its spec is written, and the numbers become the tests. | The working method of future-plans §1. |

---

## 5. Items

### LR1. Holding walk and ledger check

- **What:** a Domain function that walks the security legs of one holding in the order of W1. It returns the quantity and the cost after each leg, the cost each releasing leg should carry, and any fault: a quantity below 0 at a step, or a release from nothing. A second function does the same for the cash of an Account and returns the first step below 0. On top of them, a read that lists the holdings whose stored cost differs from the walk, and the Accounts with a fault. No write.
- **Why first:** it shows how many holdings disagree today and why, before anything is restated. It also proves the function against the worksheet.
- **Depends on:** nothing.
- **Decided:** a reversed pair is left out of the walk (Q2); this item is a spec of its own (Q13).
- **Also decide:** one shared release function for posting, the walk and the tax cost; who may call the read (recommended: SystemAdmin, per Tenant); whether a Custodial account can show a difference at all, since the order of writing and the order of W1 should be the same there.
- **Worked example:** the case of [ledger-write-guards](../fixes/ledger-write-guards.md) Problem 1; one holding with a buy, a sell, a buy entered later and dated earlier, a split and a reversed pair; a `StockOut` dated before its `StockIn`.
- **Spec:** [ledger-check](../features/ledger-check.md) (`accepted` 2026-11-29, landed 2026-11-29). Two Domain functions with no I/O: the holding walk over the security legs of one `(Account, Instrument)`, and the cash walk over the cash of one Account. A releasing leg is the leg of a `Sell` or a `StockOut`; every other leg is a fact, an `Adjustment` too. The walk gives the cost each releasing leg should carry and says whether the stored cost differs. Four faults, two more than this item names: a release from nothing, a quantity below 0, a cost below 0 and a cost left with no quantity; after the first one no cost is worked out. One release function, `AverageCost.Release`, for posting, the walk and the tax cost. The ledger check is `GET /tenants/{tenantId}/ledger-check` for a SystemAdmin (`tenants.manage`, no new permission): it lists the holdings that differ or have a fault, with every step, and the Accounts whose cash was below 0 at a step. Both custody modes are walked; a Custodial account is expected to show nothing, and the spec names two cases that could break that. It refines one point of this plan: the cash walk is as booked and counts a reversed pair, where the holding walk leaves it out (its point 5). Nothing is stored and nothing is written. Its points 1 to 13 were confirmed on 2026-11-29, every one as recommended.

### LR2. Rebuild and repair

- **What:** the write. For one holding it stores the result of LR1: the cost of each releasing leg and the `Holdings` row, with a record of the restatement (W9). A manual trigger rebuilds one holding or every holding of a Tenant.
- **Changes:** an ADR on derived cost and posting R10 (Q3); the record of a restatement (Q4); a holding whose walk has a fault is reported and not rebuilt.
- **Closes:** "Repairing holdings that an earlier out-of-order reverse already left with a wrong cost" and "Rebuilding a holding's cost by replaying its transactions in order" (ledger-write-guards, Out of scope).
- **Depends on:** LR1.
- **Also decide:** what happens to a reader that kept an old figure, such as a stored report execution (W8: nothing); whether the trigger is a SystemAdmin route or a script.
- **Amends:** posting R10, holdings R14 and R15, buy-sell R15 and R16, domain-model §8.6.
- **Spec:** [ledger-replay](../features/ledger-replay.md) (`accepted` 2026-11-29, landed 2026-11-29), with [ADR 0022](../adr/0022-derived-cost-restated-in-place.md) (`accepted` 2026-11-29) for Q3. A ledger replay stores the result of the holding walk for one holding: it restates the cost of each releasing leg that differs and writes the `Holdings` row, under the Account lock, in one database transaction, on both custody modes. A Domain function, `HoldingRebuild.Plan`, gives one of four outcomes: `Fault` and `Unbalanced` are reported and not rebuilt, `Unchanged` writes nothing, `Rebuilt` writes. `Unbalanced` is one more than this item names: the legs left out of the walk do not sum to 0. The record is two tables: `LedgerReplays`, one row per ledger replay with its cause, the person and the cost before and after, and `LedgerReplayLegs`, one row per restated leg. The trigger is a route for a SystemAdmin (`tenants.manage`, no new permission): `POST /ledger-replays` repairs a Tenant, one Account or one holding, named in the body, takes its candidates from the ledger check, runs one database transaction per Account and changes nothing on a repeat. Two reads list the records. A reader that kept an old figure is not corrected (W8). It posts no Transaction and adds no permission, problem code, event or job. It does not stop a holding on an External account from differing again; that is LR3. Its points 1 to 16 were confirmed on 2026-11-29, every one as recommended but point 2: the routes are top-level (`/ledger-replays`, with the Tenant in the body or the query) and not under `/tenants/{tenantId}`.

### LR3. Backdated entries on External accounts

- **What:** a hand entry whose `bookedAt` is earlier than posted activity on its holding or on its Account's cash is checked along the walk and, when it has a security leg, followed by a ledger replay of the holding in the same database transaction. From then on the cost of an External holding follows the dates.
- **Changes:** the check (Q5): no quantity and no cash balance below 0 at any step from the entry's instant on, else 400 and nothing is written; the released cost of the new leg comes from the walk at its own place, not from the `Holdings` row; every create route with a `bookedAt` (`/transactions`, `/transactions/transfer`, `/transactions/fx`, `/transactions/dividend`).
- **Closes:** "Backdating" (ledger-write-guards, Out of scope; custody-modes, Out).
- **Depends on:** LR2.
- **Also decide:** posted rows that already fail the check (recommended: they stay, as ledger-write-guards Decision 8, and LR1 lists them); a Transaction with legs on two Accounts; whether the response says that later legs were restated.
- **Risk to test:** two entries of the same instant; an entry dated before the Account was created.
- **Spec:** [backdated-entries](../features/backdated-entries.md) (`accepted` 2026-11-29, landed 2026-11-29). Every hand entry on an External account gets an entry check: it is placed in the order of W1 and is accepted only when nothing is below 0 from its own place on. For cash, only an entry that takes cash is checked, and a reversed pair is left out of the walk. A `Sell` and a `StockOut` take their quantity test and their released cost from the holding at their own place, and a `Split`, `Bonus` or `Scrip` its change of quantity. An entry with a security leg ends with a ledger replay of its holding in the same database transaction, with the cause `Entry` and the Transaction on the record. It adds four things this item does not name: an entry is refused when the walk of its holding has a fault anywhere after it, not only from its own step on; an entry dated before a `Split`, `Bonus` or `Scrip` is refused; a hand reverse on an External account is followed by a ledger replay, with the order rule unchanged; and the ledger check reads the cash of an External account with a reversed pair left out. Posted rows that already fail the check stay. A Transaction with legs on two Accounts is judged per Account. The response stays `201 { id }`, and the Transaction item says what was restated. Its eighteen points were confirmed on 2026-11-29, every one as recommended.

### LR4. Reverse in any order

- **What:** the rule "only the latest security activity can be reversed" goes. A reverse of an older security Transaction posts the Reversal and rebuilds the holding without the pair. It is refused only when the walk without the pair has a fault.
- **Changes:** ledger-write-guards Decision 1 is replaced; the broken trade of trade-settlement R30 no longer ends as `LaterActivity`; the glossary term "Latest security activity" loses its use.
- **Depends on:** LR2. On an External account also LR3, for the check.
- **Decided:** nobody new may reverse: a person reverses the sources that are hand-reversible today, and a flow reverses its own write (Q6); "cancel and rebook" stays two requests (Q7).
- **Also decide:** the `bookedAt` of the Reversal (today the server's time).
- **Amends:** posting R11, holdings R15, buy-sell R16, split R14, trade-settlement R30, transaction-source R13 (unchanged, cited).
- **Spec:** [reverse-in-any-order](../features/reverse-in-any-order.md) (`accepted` 2026-11-29, landed 2026-11-29). The order rule goes on both custody modes, for a hand reverse and for a flow. A reverse of a Transaction with a security leg posts the Reversal and ends with a ledger replay of each of its holdings in the same database transaction, with the cause `Reversal` and the Reversal on the record; a record that a flow caused has no person. The reverse check decides: the walk of each holding with the leg of the original left out has no fault, and the holding is balanced. A Reversal keeps the server's time as its `bookedAt`, which answers the point this item left open. It adds four things this item does not name: a Transaction that a later `Split`, `Bonus` or `Scrip` counted cannot be reversed; a hand reverse on an External account that takes cash is checked along the cash walk, after the place of the original; a reverse on a holding that keeps a fault is refused, where backdated-entries let it stand; and the hold reason `LaterActivity` of a broken trade keeps its name with a narrower meaning, the reverse check fails, and a break that already ended `NotApplied` is not tried again. No script, route, permission or problem code. Its fourteen points were confirmed on 2026-11-29, every one as recommended.

### LR5. Cost on a past day

- **What:** a read. A line of a valuation of a past day gets its cost, average cost and unrealised gain, from the walk cut at the end of that day.
- **Depends on:** LR1 only. It writes nothing, so it can open before LR2. LR3 and LR4 have landed, so the figure of today differs from the `Holdings` row only for a holding that the ledger check lists (cost-on-a-past-day R11).
- **Decided:** a reversed pair is read as booked: a day between the two shows the original (Q8).
- **Also decide:** whether a stored valuation carries cost from the day this lands (recommended: yes, from that day on; earlier rows are not back-filled, W8).
- **Closes:** the first row of [valuation-roadmap.md](valuation-roadmap.md) §6, without tax lots and without cost in NZD.
- **Amends:** account-valuation R17, valuation-run R8.
- **Spec:** [cost-on-a-past-day](../features/cost-on-a-past-day.md) (`accepted` 2026-11-30, landed 2026-11-30). Each line of a valuation of a day gets the cost of the day, the average cost and the unrealised gain, in the Instrument's quote currency, on `GET /accounts/{id}/valuation` and on a stored valuation line. The cost is the holding walk of the line's `(Account, Instrument)`, cut at the end of the day; a reversed pair is left out only when both are booked before the cut (Q8). A stored valuation carries the cost from the first run after the deploy, with earlier rows left as they are, which answers the point this item left open as it recommends. It adds five things this item does not name: the walk reads facts only and not the stored cost of a releasing leg, so a later restatement never changes the cost of a day, and on a Custodial account the cost of a past day does not change; a line whose walk has a fault has no cost and says so, and the valuation is not made incomplete by it; a Reversal booked before its original is walked as a fact leg; there is no figure in the Account's currency and no total; and the ledger quantity and the cost of a line come from one read of the legs. Script `0066` (five columns on `StoredValuationLines`). No route, permission or problem code. Its fourteen points were confirmed on 2026-11-30, every one as recommended.

### LR6. Period close

- **What:** a date per Tenant. No Transaction is written with a `bookedAt` on or before it.
- **Why its own item:** it is a guard on `bookedAt`, not a use of the engine. It bounds how far back LR3 and LR4 can reach.
- **Depends on:** nothing. It is most useful after LR3.
- **Decided:** a TenantAdmin sets it, and it can move back with a record (Q9); a Transaction booked in a closed period cannot be reversed (Q10).
- **Also decide:** the unit: a date, a month end or a tax year. Answered by period-close R5 and R6: a UTC date.
- **After it:** stored valuations of External accounts become possible for closed days ([valuation-roadmap.md](valuation-roadmap.md) Q6), and a reported tax year stops changing ([fif-roadmap.md](fif-roadmap.md) Q15). Each is a follow-up to its own spec, not part of this item.
- **Spec:** [period-close](../features/period-close.md) (`accepted` 2026-11-30, landed 2026-11-30). One close date per Tenant, `closedThrough`, a UTC date that is not later than the last final day, for every Account of both custody modes; this answers the unit. A TenantAdmin changes it with one command for a close and a reopening (`POST /period-close/changes`, new permission `period-close.manage`), a reopening needs a note, and every change leaves a record (Q9). A hand entry on an External account with a `bookedAt` in the closed period is refused, under a shared lock on the Tenant row; every other write books at the platform time and needs no check. A hand reverse of a Transaction booked in the closed period is refused, and a broken trade there is held with the new reason `PeriodClosed` (Q10). It refines Q10 in one place: the flows that take back a deposit or a payout on a Custodial account are not refused, because such a Reversal is an event of its own day in every read. Derived cost is not guarded: a ledger repair can still restate a closed leg that already differed. Script `0067`. Its eighteen points were confirmed on 2026-11-30, every one as recommended.

### LR7. The past of Custodial accounts

- **What:** a flow books at its outside date (the value date of a deposit, the trade date of a fill) instead of the time it was processed, and history can be entered. This is the revisit of custodial-roadmap D2 and the last row of the known issue.
- **Why it is the heavy one:** every stored result of §2 was written on the rule that the past of a Custodial account does not change. Each needs an answer: a deposit dated before `interestAccruedThrough` changes day balances that were already accrued; a fill dated before `valuedThrough` contradicts a stored valuation; a holding that appears on a past day was not there when an entitlement set was fixed.
- **Depends on:** LR2, LR6.
- **Decided:** not opened (Q11, 2026-11-29). Opened by choice on 2026-11-30.
- **Spec:** [outside-date-booking](../features/outside-date-booking.md) (`accepted` 2026-11-30, landed 2026-11-30). It covers the first half of this item, a flow that books at its outside date, and leaves history out. A deposit, a payout, an order fill and an in-kind transfer are booked at the last instant of the outside date of their record (the value date, the trade date, the settlement date) when the record is processed on a later day, that day is still an open day of the Account, and the entry fits there; in every other case at the platform time, as today. An open day is a day after the last final day and after `valuedThrough` and `interestAccruedThrough` of the Account, so in normal running yesterday and today. This is the answer for every stored result: none is restated (W8), and a day that one of them counts is closed for a flow. It refines the starting point of Q11 in two places: the latest stored-through date counts, not the earliest, and the last final day is a floor for every Account. So that yesterday stays open, the daily interest job accrues through the last final day instead of yesterday. An entry that takes cash is checked along the cash of the Account as booked, a sale takes its released cost from the holding at its own place, and a fill or a transfer booked on its outside date ends with a ledger replay of its holding, with the cause `Entry` and no person. A security leg is not booked before a corporate action of its Instrument took effect. Nothing is refused or held, and no person chooses a date: a hand entry on a Custodial account keeps the platform time, and so does every Reversal. History is still not entered on a Custodial account: nothing can be booked before the open days, and a migration batch keeps its posting time. Script `0068` (one CHECK). No route, permission, problem code, event, job or setting. Its eighteen points were confirmed on 2026-11-30, every one as recommended.

---

## 6. What this plan leaves out

| Item | Where it goes |
| --- | --- |
| Tax lots, first in first out, any cost rule other than the average | Not planned. The threshold test uses the average ([tax-cost-threshold](../features/tax-cost-threshold.md) R7) |
| Realised gain per sale, and a realised gain report | Not planned. After LR2 it is a read: proceeds less the released cost of the leg |
| Cost in NZD | It exists as a read for the threshold test (tax-cost-threshold). No stored figure |
| Restating a stored valuation, an accrual or a report execution | Never (W8) |
| A checkpoint or a snapshot to shorten the walk | Not planned. A walk reads the legs of one holding. Revisit only if a holding grows long enough to matter |
| Editing a posted Transaction in place | Never. A correction is a Reversal and a new entry (posting R10) |
| A Reversal of a Reversal | Unchanged: refused (posting R11) |
| Review of a backdated entry by a second person | Not planned |
| Changing a past price or FX rate | Unchanged ([valuation-roadmap.md](valuation-roadmap.md) §6) |

---

## 7. Decisions

Every question is **decided** (2026-11-29), as recommended; Q11 was reopened by choice on 2026-11-30 and answered again for the flows by [outside-date-booking](../features/outside-date-booking.md) the same day. Q1 was decided earlier, by tax-year-events R8. The answer is what the items in §5 assume; the first spec that needs one writes it as a rule and may refine it. [ledger-check](../features/ledger-check.md) writes Q1 (R4), Q2 (R5), Q12 (R17, R21; one function for both modes, as a read) and Q13 as rules. It refines one point: the cash walk is as booked, and a reversed pair counts there (ledger-check R15). [ledger-replay](../features/ledger-replay.md) writes Q3 (R3–R6, ADR 0022), Q4 (R20–R25) and Q12 (R17; one function for both modes, as a write) as rules. It refines one point: a fourth outcome, `Unbalanced`, is reported and not rebuilt (its point 10). [reverse-in-any-order](../features/reverse-in-any-order.md) writes Q6 (R3) and Q7 (R5) as rules, and answers the point LR4 left open: a Reversal keeps the server's time (R6). [cost-on-a-past-day](../features/cost-on-a-past-day.md) writes Q8 (R4–R6) as rules, and answers the point LR5 left open: a stored valuation carries the cost from the first run after the deploy (R21, R22). [period-close](../features/period-close.md) writes Q9 (R8–R11) and Q10 (R20–R22) as rules, and answers the point LR6 left open: the unit is a UTC date (R5, R6). It refines Q10 in one place: the flows that take back a deposit or a payout on a Custodial account are not refused (R23).

| # | Question | Answer | First needed by |
| --- | --- | --- | --- |
| Q1 | In which order are the legs walked? | `bookedAt`, then the internal Transaction id (tax-year-events R8, 2026-11-28) | LR1 |
| Q2 | Does a reversed Transaction count in the walk? | No. The Transaction and its Reversal are both left out, as in tax-year-events R7. Their legs stay exact opposites, so they cancel in the sum (W7) | LR1 |
| Q3 | Where does a restated cost live? | On the leg, restated in place: a second named exception to posting R10, for the cost of a releasing leg only, written in an ADR. Rejected: moving the released cost into its own table (every writer and reader of leg cost changes); never restating and posting a cost-only correction in the present (the past stays wrong, and each backdated entry adds Transactions that every walk must ignore) | LR2 |
| Q4 | Is a restatement recorded? | Yes: one row per ledger replay with its cause, and one row per changed leg with the cost before and after (W9) | LR2 |
| Q5 | What is a backdated entry checked against? | Every step of the walk from its instant on: no quantity of the holding and no cash balance of the Account below 0. Refused otherwise. Rejected: accepting it with a mark, which is what happens today without the mark. Written as rules by [backdated-entries](../features/backdated-entries.md) R6–R19 (accepted 2026-11-29), with three refinements: only an entry that takes cash is checked for cash, and a step below 0 before it is not read; the cash is walked with a reversed pair left out; and a fault anywhere in the walk of the holding refuses the entry (its points 2 to 4) | LR3 |
| Q6 | Who may reverse out of order? | Nobody new. A person reverses what transaction-source R13 allows today. A flow reverses its own write. Only the order rule goes | LR4 |
| Q7 | Is "cancel and rebook" one command? | No. A reverse and a new entry stay two requests. LR4 only makes the first one possible. Add one command only when a portal page needs it | LR4 |
| Q8 | How is a reversed pair read on a past day? | As booked: the walk is cut at the end of the day, and a pair is left out only when both fall before the cut. A day between the two shows the original, with its quantity and its cost, as account-valuation R5 does for the quantity. With the cut at now this is Q2 | LR5 |
| Q9 | Who sets the close date, and can it move back? | A TenantAdmin sets it. It can move back, with a record of who and when. A learning project needs a way out of a wrong close. Narrowed on 2026-11-30 by [closed-day-valuations](../features/closed-day-valuations.md) R15–R17: it cannot move back before a stored day of an External account, so a wrong close can be undone until the next valuation run has stored its days | LR6 |
| Q10 | Can a Transaction of a closed period be reversed? | No. The tax year read leaves a reversed pair out, so a reverse would change a closed year. The correction is a new entry in the open period | LR6 |
| Q11 | Does LR7 open? | No. Custodial accounts keep booking at the time of processing. The outside dates are already kept in detail rows, and the cost of the gap is small: interest starts a day late, and a migration batch brings balances, not history. If it is ever reopened, the starting point is that a write may be dated no earlier than the day after the earliest stored-through marker of its Account. **Reopened by choice on 2026-11-30 and answered again:** [outside-date-booking](../features/outside-date-booking.md) (accepted 2026-11-30) replaces this answer for the flows: a flow books on its outside date while that day is an open day of its Account. The answer stands for history. It refines the starting point in two places: the latest stored-through date counts, not the earliest, and the last final day is a floor for every Account | LR7 |
| Q12 | Does the same engine run on Custodial accounts? | Yes, one function for both modes. On a Custodial account it restates only after LR4, because there the order of writing is the order of W1 | LR2 |
| Q13 | Is LR1 a spec of its own or part of LR2? | Its own. It adds no script, and its numbers should be accepted before any posted leg is changed | LR1 |

---

## 8. Recommended order and tracking

Each step depends only on earlier steps. Steps 1, 2, 3 and 4 landed (2026-11-29). LR5, LR6 and LR7, for the flows, landed (2026-11-30).

| Step | Item | Closes | Spec | Status |
| --- | --- | --- | --- | --- |
| 1 | LR1 holding walk and ledger check | — | [ledger-check](../features/ledger-check.md) | accepted and landed (2026-11-29) |
| 2 | LR2 rebuild and repair, with the ADR of Q3 | The two repair lines of ledger-write-guards, Out of scope | [ledger-replay](../features/ledger-replay.md), [ADR 0022](../adr/0022-derived-cost-restated-in-place.md) | accepted and landed, with ADR 0022 (2026-11-29) |
| 3 | LR3 backdated entries on External accounts | "Backdating" (ledger-write-guards, custody-modes) | [backdated-entries](../features/backdated-entries.md) | accepted and landed (2026-11-29) |
| 4 | LR4 reverse in any order | ledger-write-guards Decision 1; `LaterActivity` of trade-settlement R30 | [reverse-in-any-order](../features/reverse-in-any-order.md) | accepted and landed (2026-11-29) |
| any time after 1 | LR5 cost on a past day | valuation-roadmap §6, first row | [cost-on-a-past-day](../features/cost-on-a-past-day.md) | accepted and landed (2026-11-30) |
| any time | LR6 period close | valuation-roadmap Q6, fif-roadmap Q15 (each through a follow-up) | [period-close](../features/period-close.md) | accepted and landed (2026-11-30) |
| opened by choice | LR7 the past of Custodial accounts | custodial-roadmap D2 for the flows. "History cannot be entered" stays for history older than one day | [outside-date-booking](../features/outside-date-booking.md) | accepted and landed (2026-11-30), for the flows. Q11 decided against it on 2026-11-29 |

Steps 1 to 4 are the part that repairs what is wrong or refused today. They can stop after any step: each leaves the ledger consistent.

Steps 4 and 5 of the business roadmap ([future-plans.md](../future-plans.md) §1) do not depend on this plan, and this plan does not depend on them.

What is left after the seven items is in §10.

---

## 9. Existing documents each item touches

| Document | Change | Item |
| --- | --- | --- |
| [features/posting.md](../features/posting.md) | R10: the second exception. R11: the order rule goes. R24: a past `bookedAt` is checked | LR2, LR4, LR3 |
| [features/holdings.md](../features/holdings.md), [features/buy-sell.md](../features/buy-sell.md), [features/split.md](../features/split.md) | The released cost of a leg is derived; reverse in any order | LR2, LR4 |
| [fixes/ledger-write-guards.md](../fixes/ledger-write-guards.md) | Decision 1 replaced; three lines of Out of scope closed | LR2, LR3, LR4 |
| [features/custody-modes.md](../features/custody-modes.md) | R11: the check on a past `bookedAt`. R10 stays (Q11) | LR3 |
| [features/trade-settlement.md](../features/trade-settlement.md) | R30: a broken trade with later activity is reversed | LR4 |
| [features/account-valuation.md](../features/account-valuation.md), [features/valuation-run.md](../features/valuation-run.md) | Cost on a line; stored valuations of External accounts after a close | LR5, LR6 |
| [features/tax-year-events.md](../features/tax-year-events.md), [features/fif-report.md](../features/fif-report.md) | A closed tax year no longer changes | LR6 |
| [features/custody-modes.md](../features/custody-modes.md) I3, R10, R12, R13, [features/posting.md](../features/posting.md) R9, R24, [features/backdated-entries.md](../features/backdated-entries.md) R3, R28, [features/ledger-check.md](../features/ledger-check.md) R21, [features/ledger-replay.md](../features/ledger-replay.md) R20, R26, [features/reverse-in-any-order.md](../features/reverse-in-any-order.md) R6, [features/period-close.md](../features/period-close.md) R13, R16, R25, [features/interest-run.md](../features/interest-run.md) R16, R31, R35, [features/valuation-run.md](../features/valuation-run.md), [features/account-valuation.md](../features/account-valuation.md) R8, R13, [features/cost-on-a-past-day.md](../features/cost-on-a-past-day.md) R12, [features/deposit-matching.md](../features/deposit-matching.md) R32, [features/withdrawals.md](../features/withdrawals.md) R41, [features/orders.md](../features/orders.md) R32, R34, R42, [features/in-kind-transfers.md](../features/in-kind-transfers.md) R37, [features/bank-returns.md](../features/bank-returns.md) R3, [features/trade-settlement.md](../features/trade-settlement.md) R29, [features/migration-batches.md](../features/migration-batches.md) R22, [features/dividends.md](../features/dividends.md) R37, [features/corporate-actions.md](../features/corporate-actions.md) R22, [features/tax-year-events.md](../features/tax-year-events.md) R32, [adr/0021](../adr/0021-outside-parties-behind-ports.md) rule 10 (dated amendment), [adr/0022](../adr/0022-derived-cost-restated-in-place.md) | A flow books on its outside date while that day is open; the daily interest job accrues through the last final day; a security leg is not booked before a corporate action took effect (changed by outside-date-booking, 2026-11-30) | LR7 |
| [known-issues/custodial-account-gaps.md](../known-issues/custodial-account-gaps.md), [custodial-roadmap.md](custodial-roadmap.md) D2 | "History cannot be entered" is narrowed: a flow dates a late record up to one day back, and older history is not planned to close. D2 points to outside-date-booking (2026-11-30) | LR7 |
| [adr/0011](../adr/0011-ledger-cash-holdings-reversal.md) decision 3, [features/posting.md](../features/posting.md) R10 and §6, [features/holdings.md](../features/holdings.md) R14 and R15, [features/buy-sell.md](../features/buy-sell.md) R15 and R16, [features/ledger-check.md](../features/ledger-check.md) R23, [fixes/ledger-write-guards.md](../fixes/ledger-write-guards.md) Decision 8 and Out of scope, [architecture.md](../architecture.md) §9 | The cost of a releasing leg is derived and restated by a ledger replay, with a record; a listed holding is repaired by a ledger repair (changed by ledger-replay, 2026-11-29) | LR2 |
| [features/buy-sell.md](../features/buy-sell.md) R15, [features/holdings.md](../features/holdings.md) R14, [features/tax-cost-threshold.md](../features/tax-cost-threshold.md) R7, [fixes/ledger-write-guards.md](../fixes/ledger-write-guards.md) Decision 8, [features/account-valuation.md](../features/account-valuation.md) R8, [features/custody-modes.md](../features/custody-modes.md) R12, [features/tenants.md](../features/tenants.md), [architecture.md](../architecture.md) §9 | The shared release function; the ledger check lists what is wrong and repairs nothing (changed by ledger-check, 2026-11-29) | LR1 |
| [features/posting.md](../features/posting.md) R9, R11, R24 and §8.1, [features/custody-modes.md](../features/custody-modes.md) R11 and §2, [features/buy-sell.md](../features/buy-sell.md) R13–R16, [features/holdings.md](../features/holdings.md) R13–R15, [features/split.md](../features/split.md) R10–R14, [features/internal-transfers.md](../features/internal-transfers.md) R10, [features/fx-conversions.md](../features/fx-conversions.md) R15, [features/external-income.md](../features/external-income.md) R18, [features/ledger-check.md](../features/ledger-check.md) R15, R22, R23, [features/ledger-replay.md](../features/ledger-replay.md) R15, R20, R26, R32, R35, R37, R38, [fixes/ledger-write-guards.md](../fixes/ledger-write-guards.md) Out of scope, [features/account-valuation.md](../features/account-valuation.md) R8, [adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md) D12 | A hand entry on an External account is checked at its own place and ends with a ledger replay of its holding; a hand reverse there is followed by one (changed by backdated-entries, 2026-11-29) | LR3 |
| [fixes/ledger-write-guards.md](../fixes/ledger-write-guards.md) Decisions 1 to 3, [features/posting.md](../features/posting.md) R11, [features/holdings.md](../features/holdings.md) R15, [features/buy-sell.md](../features/buy-sell.md) R16, [features/split.md](../features/split.md) R14, [features/backdated-entries.md](../features/backdated-entries.md) R25–R27, [features/ledger-replay.md](../features/ledger-replay.md) R15, R17, R20, R26, R32, R37, [features/ledger-check.md](../features/ledger-check.md) R21, R23, [features/trade-settlement.md](../features/trade-settlement.md) R29, R30, [features/orders.md](../features/orders.md) R37, R48, [features/corporate-actions.md](../features/corporate-actions.md) R31, [features/adjustments.md](../features/adjustments.md), [adr/0022](../adr/0022-derived-cost-restated-in-place.md) context, [adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md) D13 | The order rule is replaced by the reverse check; every reverse with a security leg ends with a ledger replay, on both custody modes and for a flow (changed by reverse-in-any-order, 2026-11-29) | LR4 |
| [features/account-valuation.md](../features/account-valuation.md) R4, R13, R17, R21, [features/valuation-run.md](../features/valuation-run.md) R8, R10, R18, [features/valuation-history.md](../features/valuation-history.md) R18, [features/ledger-check.md](../features/ledger-check.md) §5, [features/reverse-in-any-order.md](../features/reverse-in-any-order.md) R6, [features/holdings.md](../features/holdings.md) R14, [valuation-roadmap.md](valuation-roadmap.md) §2, §5, §6 | A valuation line carries the cost of the day, the average cost and the unrealised gain; a stored line keeps them (changed by cost-on-a-past-day, 2026-11-30) | LR5 |
| [features/posting.md](../features/posting.md) R11, R24, [features/custody-modes.md](../features/custody-modes.md) R11, R12, [features/backdated-entries.md](../features/backdated-entries.md) R5, [features/reverse-in-any-order.md](../features/reverse-in-any-order.md) R4, R24, [features/trade-settlement.md](../features/trade-settlement.md) R30, [features/orders.md](../features/orders.md), [features/internal-transfers.md](../features/internal-transfers.md), [features/fx-conversions.md](../features/fx-conversions.md), [features/external-income.md](../features/external-income.md), [features/tenants.md](../features/tenants.md), [features/bank-returns.md](../features/bank-returns.md) R3, [features/deposit-matching.md](../features/deposit-matching.md) R30, [features/withdrawals.md](../features/withdrawals.md) R42, [features/tax-year-events.md](../features/tax-year-events.md) R32, [features/fif-report.md](../features/fif-report.md), [features/fif-income.md](../features/fif-income.md), [features/tax-cost-threshold.md](../features/tax-cost-threshold.md), [features/income-summary.md](../features/income-summary.md), [features/account-valuation.md](../features/account-valuation.md) R8, [features/cost-on-a-past-day.md](../features/cost-on-a-past-day.md) R12, [features/valuation-run.md](../features/valuation-run.md), [features/ledger-check.md](../features/ledger-check.md) R23, [features/ledger-replay.md](../features/ledger-replay.md) R32, R35, [adr/0022](../adr/0022-derived-cost-restated-in-place.md) consequences, [bff-adviser-portal.md](../features/bff-adviser-portal.md) §8.3, [valuation-roadmap.md](valuation-roadmap.md) §6 and Q6, [fif-roadmap.md](fif-roadmap.md) §1.2 and Q15, [custodial-roadmap.md](custodial-roadmap.md) X3 | A close date per Tenant: no entry is dated into the closed period and no Transaction booked there is reversed by hand (changed by period-close, 2026-11-30) | LR6 |
| [domain-model.md](../domain-model.md), [database-design.md](../database-design.md), [api-design.md](../api-design.md), [glossary.md](../glossary.md) | With each spec | all |
| [future-plans.md](../future-plans.md) §9, [custodial-roadmap.md](custodial-roadmap.md) X2 and X3, [glossary.md](../glossary.md) "Ledger replay", [README.md](../README.md) | Point here | now |

---

## 10. What is left after LR7

[outside-date-booking](../features/outside-date-booking.md) was accepted and landed on 2026-11-30. With it, the seven items of §5 are done as far as they were opened, and the targets of §3 hold.

What is left is of two kinds. The seven specs each name things they did not build ("Still open, not this slice"); §10.1 collects them. And the items shipped almost no page: a SystemAdmin calls the ledger check and the ledger repair from Scalar, and a TenantAdmin sets the close date through the BFF with no page; §10.2 is the plan for the portals.

Nothing here is opened but steps 1 to 5 of §10.3 (2026-11-30), which have landed, step 6, whose two specs are accepted (2026-11-30) and landed (2026-12-01), step 7, whose two Feature Specs are accepted and landed (2026-12-01), and step 8, whose two portal specs are accepted (2026-12-01); the spec of PA10 and PC3 has landed (2026-12-01). A row of §10.1 needs a Feature Spec of its own, or an amendment to the spec named in its last column, before any work starts. A row of §10.2 needs a portal spec, or its rows in the page contract of its portal; it needs no Feature Spec while its last column says "None" (§10.3). The ids are working ids of this section. Do not create tables, routes, handlers or pages from this section.

### 10.1 Follow-ups on the server

| # | Item | Named by | Needs | Where it goes |
| --- | --- | --- | --- | --- |
| LF1 | **Stored valuations of External accounts for closed days.** The valuation run stores a day of an External account once the day is closed, and a reopening gets a floor: the close date cannot move back past a stored day | period-close "Still open"; [valuation-roadmap.md](valuation-roadmap.md) Q6 | LR6 | A follow-up to [valuation-run](../features/valuation-run.md) (its R2) and [period-close](../features/period-close.md) (its R11). Funds under management and net worth of a past day could then count External accounts. Spec: [closed-day-valuations](../features/closed-day-valuations.md) (`accepted` and landed, 2026-11-30) |
| LF2 | **A closed tax year is marked.** The tax year read, the FIF report and the income summary say that a tax year is closed, and the printed statement about a later run changes for such a year | period-close "Still open"; [fif-roadmap.md](fif-roadmap.md) Q15 | LR6 | A follow-up to [tax-year-events](../features/tax-year-events.md), [fif-report](../features/fif-report.md) and [income-summary](../features/income-summary.md). period-close R6 already says when a tax year is closed. Spec: [closed-tax-year](../features/closed-tax-year.md) (`accepted` and landed, 2026-11-30) |
| LF3 | **A guard on price and rate rows of a closed day.** A missing row inserted later still changes a valuation and a tax year that is read again | period-close "Still open" | LR6 | market-data-history. It is the last cause of tax-year-events R32 that a close does not remove. Spec: [closed-day-market-data](../features/closed-day-market-data.md) (`accepted` and landed, 2026-12-01) |
| LF4 | **The ledger check and the ledger replay records for a TenantAdmin.** Today both are a SystemAdmin's reads, so the person who closes a period cannot see a fault first. With it, if the check stays in use: a stored run and a job | ledger-check, ledger-replay, backdated-entries and period-close "Still open" | LR1, LR2 | An amendment to [ledger-check](../features/ledger-check.md) and [ledger-replay](../features/ledger-replay.md), with a permission. PA7 waits for it. Spec: [tenant-admin-ledger-reads](../features/tenant-admin-ledger-reads.md) (`accepted` 2026-11-30, landed 2026-12-01) |
| LF5 | **A broken trade held with `PeriodClosed` is tried again after a reopening** | period-close §2 Out | LR6 | [trade-settlement](../features/trade-settlement.md) R30. Today a TenantAdmin corrects with an adjustment. Spec: [broken-trade-retry](../features/broken-trade-retry.md) (`accepted` and landed, 2026-12-01) |
| LF6 | **Review by a second person** of a close, of a reopening and of a backdated entry | period-close "Still open"; §6 here | LR3, LR6 | Not planned. The pattern is adjustment-review |
| LF7 | **History on a Custodial account.** A dated migration: a batch booked at its `asOfDate` on an account that has no stored result yet, with the valuation run and the interest run leaving an unused account alone; and a link from a migration batch to the External account that holds the earlier history | outside-date-booking §2 Out and point 1; the second half of LR7 | LR7 | A spec of its own. Not planned: the known issue keeps its row for it |
| LF8 | **More writes on the outside date:** a dividend on the value date of its receipt, an entitlement posting on its ex-date, an interest posting on the last day of its month, and the Reversal of a flow on the date of the returning record | outside-date-booking "Still open" | LR7 | Amendments to dividends, corporate-actions, interest-run, and to reverse-in-any-order R6 for the last one |
| LF9 | **An adjustment with an effective date** | outside-date-booking "Still open" | LR7 | adjustments, adjustment-review. It would be the first date on a Custodial account that a person chooses |
| LF10 | **Interest for a deposit valued before the open days** (a correcting accrual), and **a time zone per outside party** for its dates | outside-date-booking "Still open" | LR7 | interest-run; ADR 0021 rule 11 |
| LF11 | **Fields that say why.** `bookingBasis` on the Transaction item and the open days on the Account item; a `reversible` field in place of trying a reverse; a `closed` mark on a Transaction | outside-date-booking, reverse-in-any-order and period-close "Still open" | LR4, LR6, LR7 | The item of [posting](../features/posting.md) and of accounts. Add one only when a page of §10.2 needs it |
| LF12 | **Gain reads.** The unrealised gain in the Account's currency and a total per Account; the realised gain of a sale (proceeds less the released cost of its leg) and a report of it; a cost column on the Adviser Balances Report for a past date | cost-on-a-past-day "Still open"; §6 here | LR2, LR5 | A follow-up to [cost-on-a-past-day](../features/cost-on-a-past-day.md) and [valuation-history](../features/valuation-history.md). PA9 waits for it. The performance report, step 5 of the business roadmap, may ask for part of it |
| LF13 | **One command for "cancel and rebook"** | Q7; reverse-in-any-order "Still open" | LR4 | Only when a portal page needs it (PA8). A reverse and a new entry stay two requests until then |
| LF14 | **What a reverse still cannot do:** a flow that reverses an in-kind transfer or an entitlement posting; the reserved quantity on a hand reverse on a Custodial account; a ratio on a hand `Split`, if refusing an entry or a reverse before one proves too strict | reverse-in-any-order and backdated-entries "Still open" | LR3, LR4 | in-kind-transfers, corporate-actions, split |
| LF15 | **Speed:** a checkpoint at the close date for the walks, an index for the ledger check on a large Tenant, a SQL sum for the cash check on a long Account | ledger-check, backdated-entries, cost-on-a-past-day and period-close "Still open"; §6 here | — | Only after a measurement shows a need |

The rows of §6 that say "never" or "not planned" stay so: tax lots, a stored cost in NZD, restating a stored result, editing a posted Transaction, a Reversal of a Reversal, changing a past price or rate.

LF1 is written as a Feature Spec: [closed-day-valuations](../features/closed-day-valuations.md) (`accepted` and landed, 2026-11-30). What it decides: the valuation run stores each closed day of each External account, with the row, the tables and the marker `valuedThrough` it has for a Custodial account; the first day of an External account is the earlier of its creation day and its first Transaction, and a Closed one ends at the day of its last Transaction; a store reads the close date under the shared lock on the Tenant row. The floor: a reopening is refused to before the latest `valuedThrough` of the Tenant's External accounts, read under the exclusive lock on the Tenant row. The two stored valuation reads and `valuedThrough` then answer for an External account; funds under management, net worth and the Adviser Balances Report do not change. Script `0069` (one CHECK dropped). No route, permission or problem code. It narrows Q9 in one place: a wrong close can be undone only until the next valuation run has stored its days, at 13:00 UTC, and a fault in a closed and stored period can no longer be repaired by a reopening. Its fourteen points were confirmed on 2026-11-30, every one as recommended; points 6 to 8 named the ways to keep more of Q9, and none was taken.

LF2 is written as a Feature Spec: [closed-tax-year](../features/closed-tax-year.md) (`accepted` and landed, 2026-11-30). What it decides: the tax year read gains `closed` and `closedThrough`, worked out on each read by period-close R6, with nothing stored; the close date and the ledger are read in one SNAPSHOT database transaction, so the mark belongs to the figures beside it; the FIF report and the income summary gain a header line, and their statement about a later run gets a second form for a closed tax year. It says "closed", not "final": a price or a rate added later, a holding classified differently and a reopening still change the figures, and the statement names the three. A report of a tax year that is not closed is still made. No script, route, permission or problem code. It names one cause that the statement of today leaves out: a change of an Instrument's classification for a past tax year. Its twelve points were confirmed on 2026-11-30, every one as recommended.

LF4 is written as a Feature Spec: [tenant-admin-ledger-reads](../features/tenant-admin-ledger-reads.md) (`accepted` 2026-11-30, landed 2026-12-01). What it decides: two permissions, `ledger-check.read` and `ledger-replays.read`, each for a SystemAdmin and a TenantAdmin; the three reads keep their routes, and a TenantAdmin reads the caller's own Tenant, with the Tenant's id in the path of the check and no `tenantId` on the records; another Tenant is a 404; the items are the same for both readers. A SystemAdmin's calls do not change. It answers the second half of this row with no: no stored run and no job, because the check serves a person at a moment, before a close. A ledger repair stays a SystemAdmin's, and a close still reads no ledger. The Adviser Portal BFF gets the prefix `/ledger-replays`. No script, route, field or problem code. Its fourteen points were confirmed on 2026-11-30, every one as recommended.

LF3 is written as a Feature Spec: [closed-day-market-data](../features/closed-day-market-data.md) (`accepted` and landed, 2026-12-01). What it decides: a closed day keeps the prices and the rates it was closed with. A row of `InstrumentPrices` or `FxRates` that is stored after a day was closed is a late row for that day, and a read as of that day leaves it out: the valuation of a day, and so a stored valuation, the tax year read with the two tax reports, and the fold of funds under management. The instant a day is closed since is worked out from the close date changes; nothing is stored. It refines this row in one place: the guard is on the read and not on the insert, because the rate table has no Tenant and a close date is one Tenant's. So every row is still stored, and it counts for a day that is not closed and for every other Tenant. A figure that had no row when its day was closed stays without one until a reopening, and the statement of a closed tax year on the two tax reports no longer names a price or a rate as a cause. No script, route, field, permission or problem code. Its twelve points were confirmed on 2026-12-01, every one as recommended; point 1 is the refinement, and point 4 names the softer rule for a hole, which was not taken.

LF5 is written as a Feature Spec: [broken-trade-retry](../features/broken-trade-retry.md) (`accepted` and landed, 2026-12-01). What it decides: after a reopening that takes the fill out of the closed period, a TenantAdmin asks for the break to be tried again, with `POST /orders/{id}/fills/{fillId}/retry-break` (`transactions.adjust`, the permission of "resolve by hand"). The platform makes the decision of trade-settlement R30 again in full: it posts the Reversal with a ledger replay of the holding, or the fill stays held with the reason that applies now. While the fill is still booked in the closed period the request is refused. It answers the point this row leaves open, who tries again: a person, with one request, and not a job or the reopening, because the account may already have been corrected with an adjustment. A reopening still changes nothing but the date. Only a break held with `PeriodClosed` can be tried. No script, field, permission or problem code. Its eleven points were confirmed on 2026-12-01, every one as recommended.

### 10.2 Portal plan

What the portals have today from this plan: the label of the `Split`, `Bonus` and `Scrip` quantity (D12), the Reverse button with the refusals of the reverse check (D13), the restated line of a security leg and the sentence about later sales on `/transactions/:id` (D114), and the reason `LaterActivity` of a broken fill (D77). Every other route of the seven specs has no page. A refused request already shows the sentence of its 400, so nothing is broken; a person cannot see why before trying.

The page contracts are [adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md), [back-office.md](../backoffice/back-office.md) and [customer-portal.md](../customer-portal/customer-portal.md). A row below becomes rows there (`D`, `BO`, `C`) before it is built, or a portal spec of its own in the folder of its portal, as the fees and the portfolios pages have; a portal spec can stay in `review` until its points are confirmed, and it lists the rows of the page contract that it changes. A row that needs no server change says "none": the route and the BFF prefix exist.

**Adviser Portal**

| # | Page work | Who | Reads and writes | Server change |
| --- | --- | --- | --- | --- |
| PA1 | **A close date page.** The close date now, a form to close through a date (at most the last final day) or to move the date back with a note, and the list of changes with the person and the time | TenantAdmin | `closedThrough` on the Tenant item; `POST /period-close/changes`, `GET /period-close/changes` (period-close R8, R29, R30) | None. The BFF prefix `/period-close` exists |
| PA2 | **The closed period on entry and on reverse.** Under `bookedAt` on the forms of an External account: "Closed through 2026-03-31 UTC", and the input starts at the first open instant, in local time. The Reverse button is not offered for a Transaction booked in the closed period, with a line that says why | TenantAdmin, Adviser | `closedThrough` compared with `bookedAt` (period-close R31) | None |
| PA3 | **The hold reason `PeriodClosed`** in the fills table of `/orders/:id` (D77), which has no label for it yet | TenantAdmin, Adviser | `break.holdReason` (period-close R22) | None |
| PA4 | **The valuation of a day.** On `/accounts/:id`, pick a day and see the position line by line: quantity, price, value, cost of the day, average cost and unrealised gain, with the words for a line that is not valued or has no cost. A stored day of a Custodial account shows the stored figures | TenantAdmin, Adviser | `GET /accounts/{id}/valuation?date=`, `GET /accounts/{id}/valuations/{date}` (cost-on-a-past-day R9–R16, R24) | None |
| PA5 | **A Transaction booked on its outside date.** The activity and `/transactions/:id` show the day of `bookedAt` without the time 23:59 and say "Received 8 Dec" from the record of the flow. The restated line and the sentence of D114 also appear on a Custodial account, with words for a flow ("This trade changed the cost of 1 later sale.") | TenantAdmin, Adviser | The Transaction item (outside-date-booking R40) | None; LF11 if the page should name the rule |
| PA6 | **The interest pages** say that accrued interest and the daily table run through the last final day, two days behind | TenantAdmin, Adviser | `accruedInterest`, `interestAccruedThrough` (outside-date-booking R28) | None |
| PA7 | **Ledger health** (the page is called "Ledger check"). The holdings that differ or have a fault and the Accounts whose cash was below 0, before a close; the ledger replay records of the firm | TenantAdmin | The ledger check and the ledger replay reads | LF4 |
| PA8 | **"Correct this transaction"**: reverse and enter again in one step | TenantAdmin, Adviser | — | LF13 |
| PA9 | **Gains.** A total unrealised gain on the account page, and the realised gain of a sale on `/transactions/:id` | TenantAdmin, Adviser | — | LF12 |
| PA10 | **The stored days of an External account.** The chart of D109 and the stored valuation on "Value on a day" for an External account, up to its `valuedThrough`. On the Period close page, the earliest date a reopening can choose, and that a close can be undone only until the next valuation run | TenantAdmin, Adviser | `GET /accounts/{id}/valuations`, `GET /accounts/{id}/valuations/{date}`, `valuedThrough` (closed-day-valuations R15, R19, R20) | LF1 |
| PA11 | **A closed tax year in the report forms.** A mark beside each closed tax year in the tax year form of the Customer page (D114, D115) | TenantAdmin, Adviser | `closedThrough` on the Tenant item (closed-tax-year R3) | LF2 for the PDFs; the mark itself needs none |
| PA12 | **A closed day on "Value on a day".** A sentence that a closed day keeps the prices and the rates it was closed with, so a line can show an older price than the prices list has. The same on the Period close page, before a close | TenantAdmin, Adviser | `closedThrough` on the Tenant item; the valuation read (closed-day-market-data R5, R14) | LF3; the sentence itself needs no field |
| PA13 | **"Try again" on a held broken trade.** In the fills table of `/orders/:id` (D77), an action beside "Mark resolved" for a break held with `PeriodClosed`: what to do first (move the close date back), and how the try ended. The sentence of CL14 changes | TenantAdmin | `POST /orders/{id}/fills/{fillId}/retry-break` (broken-trade-retry R5, R9) | LF5 |

PA1 to PA3 are written as a portal spec: [adviser-portal-period-close](../adviser-portal/adviser-portal-period-close.md) (accepted and landed 2026-11-30; acceptance ids `CL`). It refines PA2 in one place: a close date is a UTC date and `bookedAt` is typed in local time, so the hint and the lower bound of the input name the first open instant in local time (13:00 on 1 April in New Zealand for a close through 31 March), not "the day after". It adds a check of `bookedAt` in the form, an action that removes the close date, and a second read of the Tenant item when a page that uses the date opens.

PA4 is written as a portal spec: [adviser-portal-valuation-of-a-day](../adviser-portal/adviser-portal-valuation-of-a-day.md) (accepted and landed 2026-11-30; acceptance ids `VD`). It refines PA4 in one place: the valuation of a day is a page of its own, `/accounts/:id/valuation?date=`, and not a part of `/accounts/:id`, so that a day can be linked and the account page asks no more reads; the account page gets the link. A stored day of a Custodial account shows the stored valuation and every other day the valuation read, and the page never mixes the two. It adds a link from a stored day to the valuation read of the same day, because a line stored before cost-on-a-past-day has no cost; the end of the day in local time beside the UTC date; a step to the day before and the day after; and a link from each date of the figures table of the account chart.

PA5 and PA6 are written as a portal spec: [adviser-portal-outside-date](../adviser-portal/adviser-portal-outside-date.md) (accepted and landed 2026-11-30; acceptance ids `OD`). It refines PA5 in three places. The time a portal prints is not 23:59: the portals show local time, so the row reads 12:59 of the next day in New Zealand; the cell shows the outside date with "UTC" and the end of that day in local time. It does not say "Received 8 Dec": the Transaction item carries no such time, the four records of the flows hold it under four names, an Adviser cannot read a statement line, and a fill that waited was received on time and booked late; the page says that the record was booked after that day had ended, and keeps its link to the record. And `/transactions/:id` shows no booked time today, so it gets a "Booked at" line for every Transaction. The restated line and the sentence of D114 and D115 already appear on a Custodial account, since the page does not read the custody mode; the spec gives the sentence its subject: "This trade", "This transfer", "This reversal" or "This entry". It refines PA6 in one place: no page has a daily table of accruals that are not paid yet, so the notes sit at the accrued interest of an account, on the Interest rates page and on the Interest runs page.

PA7 is written as a portal spec: [adviser-portal-ledger-check](../adviser-portal/adviser-portal-ledger-check.md) (accepted 2026-11-30, landed 2026-12-01; acceptance ids `LC`). It was built after the Feature Spec of LF4 had landed. Its thirteen points were confirmed on 2026-11-30, every one as recommended. It refines PA7 in two places. The page is called "Ledger check", the glossary term and the name of the Back Office page, and not "Ledger health". And "before a close" is on the page itself: a fault or a cash step that is booked in the closed period says so, and one in the open period names the first close date that would reach it. It adds a page for the check with every step, a list of the records and a page for one record, with links to the Transactions and the Accounts; no Repair action; a link from the Period close page in place of the sentence that names the platform team; and a link from a restated leg on the transaction page to the records of its holding.

PA10 is written as a portal spec: [adviser-portal-closed-day-valuations](../adviser-portal/adviser-portal-closed-day-valuations.md) (accepted and landed 2026-12-01; acceptance ids `SD`). Its sixteen points were accepted as recommended. What it builds: an External account that has a stored day gets the chart of D109, over the 90 days up to its `valuedThrough`, with a title that names that day; "Value on a day" shows the stored valuation for a stored day of an account of either custody mode, so the choice of the read no longer reads the custody mode; and the Period close page names the stored-through date, bounds the date of a reopening by it, does not offer to remove the close date while there is one, and says when the next valuation run starts. It refines PA10 in two places. The chart is shown only for an External account that has a stored day, so a firm that never closes a period sees no change. And no read gives the stored-through date, so the Period close page works it out from the list of the firm's External accounts, which it reads until an account is stored through the close date; a field on the Tenant item would be a server change, and is named as the alternative (its point 8).

PA11 is written as a portal spec: [adviser-portal-closed-tax-year](../adviser-portal/adviser-portal-closed-tax-year.md) (`accepted` 2026-12-01; build contract; acceptance ids `TY`). Its twelve points were accepted as recommended. What it builds: in the tax year form of the Customer page each closed tax year ends with ", closed", and a line under the select says whether the selected tax year is closed, with the close date, and what that means for a report made later. The mark is worked out from `closedThrough` of the Tenant item, which is read again when the form is shown. A report is made either way, with no confirm step. It adds a link to the Period close page for a TenantAdmin. The rows D114 and D115 that PA11 names are those of [adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md); [adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md) uses the same two ids for other rows.

**Back Office**

| # | Page work | Who | Reads and writes | Server change |
| --- | --- | --- | --- | --- |
| PB1 | **A ledger check section** on `/tenants/{id}/config`: the holdings that differ or have a fault, each with its steps, and the Accounts with a cash step below 0 | SystemAdmin | `GET /tenants/{tenantId}/ledger-check` (ledger-check R17–R22) | None |
| PB2 | **Ledger repair.** A "Repair" action for the Tenant, one Account or one holding, and the list of ledger replay records with the cause, the person or "the platform", the cost before and after and the restated legs | SystemAdmin | `POST /ledger-replays`, `GET /ledger-replays`, `GET /ledger-replays/{id}` (ledger-replay R27–R38) | None |
| PB3 | **The close date on the Tenant page**, read only, with the note that a fault in the closed period waits for a reopening by a TenantAdmin (period-close R27) | SystemAdmin | `closedThrough` on the Tenant item | None |

PB1 to PB3 are written as a portal spec: [back-office-ledger](../backoffice/back-office-ledger.md) (accepted and landed 2026-11-30; acceptance ids `BO-L`). It refines PB1 in one place: the check is a page of its own under the Tenant, `/tenants/{id}/ledger-check`, and not a section of `/tenants/{id}/config`, because the check reads every leg of the Tenant on each call and the configuration page loads every section when it opens and after each write. It refines PB3 in one place: the Tenant page shows the date, and the note sits on the Ledger check page, at the fault or the cash step that is booked in the closed period. It adds a check of one Account by a link, a confirm step before a repair, the result of a repair with the holdings that were not rebuilt, and a page for one record with its restated legs.

**Customer Portal**

| # | Page work | Who | Reads and writes | Server change |
| --- | --- | --- | --- | --- |
| PC1 | **The cost and the unrealised gain of a holding on a day**, if the firm wants its Customers to see them. The fields are already readable by a Customer (cost-on-a-past-day R18, account-valuation R21); the decision is one of the page contract | Customer | `GET /accounts/{id}/valuation?date=`, `GET /accounts/{id}/valuations/{date}` | None |
| PC2 | **An activity row booked on its outside date** sorts under its value date or trade date. C21, C25 and C34 already print those dates; check that no row prints the time of `bookedAt` | Customer | The Transaction item | None |
| PC3 | **The stored days of an account held elsewhere.** The chart of C47 and the stored day on the page of C53 for an External account | Customer | `GET /accounts/{id}/valuations`, `GET /accounts/{id}/valuations/{date}` (closed-day-valuations R19) | LF1 |
| PC4 | **A closed tax year in the report form** of the Reports page (C50 to C52). A Customer has no read of the Tenant item, so the mark reads the tax year read | Customer | `closedThrough` on `GET /users/customers/{customerId}/tax-years/{taxYear}`, read once for the latest tax year of the form (closed-tax-year R4; refined by [adviser-portal-closed-tax-year](../adviser-portal/adviser-portal-closed-tax-year.md) point 9) | LF2 |

PC1 is written in the same portal spec, as the rows C53 to C56 that [customer-portal.md](../customer-portal/customer-portal.md) got when the spec was accepted (2026-11-30; landed the same day). It answers the question of PC1 with yes, for every firm: a Customer sees the cost, the average cost and the gain or loss of each holding on a day, on the same page in the Customer's words, with no link to the other read.

PC2 is written in the portal spec of PA5, as the rows C57 and C58 that [customer-portal.md](../customer-portal/customer-portal.md) got when the spec was accepted (2026-11-30; landed the same day). The check of PC2 fails as it is written: every activity row of the Customer Portal prints the time of `bookedAt`. C57 shows the outside date alone on a row that was booked on it. C58 is one row more than PC2 names: a line at the interest earned so far, which is now two days behind.

PC3 is written in the portal spec of PA10, as the row C59 of [customer-portal.md](../customer-portal/customer-portal.md), with C47 and C54 changed in place (accepted and landed 2026-12-01). A Customer sees the chart of an account held elsewhere that has a stored day, with a sentence in the Customer's words, and the stored day on "Value on a day" by the same choice of the read as an Adviser.

PC4 is written in the portal spec of PA11, as the row C60 of [customer-portal.md](../customer-portal/customer-portal.md) (accepted 2026-12-01). It refines PC4 in one place: the page reads the tax year read once, for the latest tax year of the form, and works the mark of every tax year out from its `closedThrough`, where PC4 names `closed`, which speaks for one tax year. It is the first call of the tax year read from a portal.

The Customer Portal gets nothing for period close, the ledger check or a ledger repair: a Customer has no write that a close bounds and no read of either. PC3 and PC4 show what a close leaves behind, not the close.

PA10, PA11, PC3 and PC4 were added on 2026-11-30 with the two specs of step 5, which name them as page work they do not build. They were opened on 2026-12-01 as step 8 of §10.3.

PA12 and PA13 were added on 2026-12-01 with the two specs of step 7, which name them as page work they do not build. They wait for those specs.

### 10.3 Suggested order

A recommendation, as §8 is. Every step can be skipped.

1. **PA1, PA2, PA3.** Period close is usable by a person and its refusals are explained before a click. No server change.
2. **PB1, PB2, PB3.** The ledger check and the repair leave Scalar. No server change.
3. **PA4, then PC1.** The cost of a day is seen, which is all that LR5 was for.
4. **PA5, PA6, PC2.** With or right after the landing of LR7.
5. **LF1 and LF2.** The two follow-ups that period close was opened for. Each is a spec. LF1 and LF2 are accepted and landed (2026-11-30). They do not depend on each other.
6. **LF4 with PA7**, when a TenantAdmin is to close without a SystemAdmin. Opened on 2026-11-30: both specs are accepted (2026-11-30) and landed (2026-12-01).
7. **LF3 and LF5.** The two follow-ups of period close that were left. Each is a spec. Opened by choice on 2026-12-01: both specs are accepted and landed (2026-12-01). They do not depend on each other.
8. **PA10 with PC3, and PA11 with PC4.** The page work that the two specs of step 5 left: the stored days of an External account, and a closed tax year in the report forms. No server change. Opened on 2026-12-01. Both portal specs are accepted (2026-12-01); the spec of PA10 and PC3 has landed (2026-12-01). They do not depend on each other.
9. The rest of §10.1, each when something needs it. LF7 and LF6 are not planned.

**Which document each step needs** (answered 2026-11-30). A Feature Spec is the contract of a server change: a route, a field, a rule, a table, a permission or a job. Steps 1 to 4 change none of these, so they need no Feature Spec ([features/README.md](../features/README.md): the Adviser Portal is not a backend slice). They still need a written contract before a page is built: a portal spec, or rows in the page contract of the portal. Steps 5, 6 and 7 change the server, so each needs a Feature Spec. Step 8 changes none of these, like steps 1 to 4, and has a portal spec for each half. A change to an accepted spec is made in place when the spec that causes it is accepted ([README.md](../README.md), "Current design, not history"), so a small follow-up still gets a short Feature Spec of its own to carry it through `review`.

| Step | Rows | Document it needs | Status |
| --- | --- | --- | --- |
| 1 | PA1, PA2, PA3 | A portal spec of the Adviser Portal. No Feature Spec | [adviser-portal-period-close](../adviser-portal/adviser-portal-period-close.md) landed (2026-11-30) |
| 2 | PB1, PB2, PB3 | A portal spec of the Back Office, or rows in [back-office.md](../backoffice/back-office.md). No Feature Spec | [back-office-ledger](../backoffice/back-office-ledger.md) landed (2026-11-30) |
| 3 | PA4, PC1 | A portal spec of the Adviser Portal for PA4; rows in [customer-portal.md](../customer-portal/customer-portal.md) for PC1. No Feature Spec | [adviser-portal-valuation-of-a-day](../adviser-portal/adviser-portal-valuation-of-a-day.md) landed (2026-11-30); the rows of PC1 are C53 to C56 of [customer-portal.md](../customer-portal/customer-portal.md) |
| 4 | PA5, PA6, PC2 | Rows in the two page contracts. No Feature Spec, unless PA5 is to name the rule: then LF11, which changes the Transaction item | [adviser-portal-outside-date](../adviser-portal/adviser-portal-outside-date.md) landed (2026-11-30); the rows of PC2 are C57 and C58 of [customer-portal.md](../customer-portal/customer-portal.md). LF11 is not opened |
| 5 | LF1, LF2 | A Feature Spec each | Opened 2026-11-30. [closed-day-valuations](../features/closed-day-valuations.md) for LF1, accepted and landed (2026-11-30), and [closed-tax-year](../features/closed-tax-year.md) for LF2, accepted and landed (2026-11-30) |
| 6 | LF4, PA7 | A Feature Spec for LF4; a portal spec for PA7 | Opened 2026-11-30. [tenant-admin-ledger-reads](../features/tenant-admin-ledger-reads.md) for LF4, accepted and landed (2026-12-01), and [adviser-portal-ledger-check](../adviser-portal/adviser-portal-ledger-check.md) for PA7, accepted (2026-11-30) and landed (2026-12-01) |
| 7 | LF3, LF5 | A Feature Spec each | Opened 2026-12-01. [closed-day-market-data](../features/closed-day-market-data.md) for LF3 and [broken-trade-retry](../features/broken-trade-retry.md) for LF5, both accepted and landed (2026-12-01) |
| 8 | PA10, PA11, PC3, PC4 | A portal spec of the Adviser Portal, or rows in its page contract, for PA10 and PA11; rows in [customer-portal.md](../customer-portal/customer-portal.md) for PC3 and PC4. No Feature Spec | Opened 2026-12-01. [adviser-portal-closed-day-valuations](../adviser-portal/adviser-portal-closed-day-valuations.md) for PA10 and PC3, accepted and landed (2026-12-01), with C59 in the Customer Portal contract; [adviser-portal-closed-tax-year](../adviser-portal/adviser-portal-closed-tax-year.md) for PA11 and PC4, accepted (2026-12-01), with C60 in the Customer Portal contract |
| on need | LF8–LF15, PA8, PA9 | A Feature Spec for each LF row that is opened; a portal spec for PA8 and PA9 | not opened |
| after step 7 | PA12, PA13 | A portal spec of the Adviser Portal, or rows in its page contract. No Feature Spec | not opened; they wait for the specs of step 7 |
| — | LF6, LF7 | — | not planned |
