---
title: Advisory fee roadmap
status: note
language: en
created: 2026-12-01
updated: 2026-12-26
related:
  - ../future-plans.md
  - valuation-roadmap.md
  - custodial-roadmap.md
  - ../features/advisory-fee-accrual.md
  - ../features/advisory-fee-collection.md
  - ../features/advisory-fee-at-closure.md
  - ../features/trade-fees.md
  - ../features/interest-run.md
  - ../features/valuation-run.md
  - ../features/valuation-history.md
  - ../features/custody-mode-grouping.md
  - ../features/withdrawals.md
  - ../features/orders.md
  - ../features/internal-transfers.md
  - ../features/fx-conversions.md
  - ../features/portfolios.md
  - ../features/account-closure.md
  - ../features/bank-reconciliation.md
  - ../features/trade-settlement.md
  - ../features/transaction-source.md
  - ../features/outside-date-booking.md
  - ../features/period-close.md
  - ../features/accounts.md
  - ../features/rebalances.md
  - ../adr/0020-account-custody-mode.md
  - ../adviser-portal/adviser-portal-fees.md
  - ../adviser-portal/adviser-portal-advisory-fees.md
  - ../customer-portal/customer-portal-advisory-fees.md
  - ../backoffice/back-office-advisory-fees.md
  - ../features/account-performance.md
  - ../features/fee-income-report.md
---

# Advisory fee roadmap

This document plans step 4 of the business roadmap in [future-plans.md](../future-plans.md) §1: the advisory fee. That row asks for "tiered or blended rates, daily accrual, pro rata for part periods, billing in advance or in arrears, and what happens when cash is short".

The advisory fee is the fee a firm (the Tenant) charges its own Customers for advice. Every day the platform works out the fee that the stored value of each Custodial account earned that day, and stores it. After each billing period it collects the fee from the account's cash as a Transaction of its own. When the cash is short, the part it cannot take is owed and stops the Customer spending that cash.

How to use this document:

- It is a `note`, not a build contract. Each item in §5 needs its own discussion and Feature Spec before any work starts. Do not create tables, routes or handlers from this file.
- Names in this file are working names. They become glossary terms only when a spec adopts them.
- The decisions in §7.1 were confirmed in discussion on 2026-12-01. The questions in §7.2 are open; each has a recommendation, and the spec that first needs one settles it.
- The order in §8 is a recommendation. Change it here when a decision changes it. When an item gets a spec, or lands, update its row in §8.
- §10 lists what a review of this plan changed before the first spec was written.

---

## 1. Assessment: one feature or several

**Several, and fewer than step 3.** The base already exists, and the rules split cleanly:

1. **The base exists.** Step 3 stores the value of every Custodial account for every day, once, and never changes it ([valuation-run.md](../features/valuation-run.md); [valuation-roadmap.md](valuation-roadmap.md) §3 names this step as its first reader). The fee needs no new source of numbers.
2. **The pattern exists.** The interest run already accrues per account and day, keeps an "accrued through" marker, posts after each calendar month and stores its run ([interest-run.md](../features/interest-run.md) R16–R33). The trade fee already has marginal fee bands, a fee leg and a fee detail ([trade-fees.md](../features/trade-fees.md); `FeeBands` was written to be reused here).
3. **What is new is one rule set with a wide reach.** The unpaid fee changes available cash, and available cash is checked by every write that lowers cash on a Custodial account: withdrawals, orders, transfers, conversions, rebalances and closures. That change should not ride in the same spec as the accrual arithmetic.
4. **An accepted spec is a build contract.** The accrual can be checked against a worked example and land before the posting shape is fixed, as V2 landed before V3.

---

## 2. Where we start (2026-12-01)

| Area | Today | Where |
| --- | --- | --- |
| Value of an account on a day | Stored for every Custodial account, any status, for every day it was open, once the day is final (the day before yesterday, UTC). Never changed. An incomplete day is stored with its mark. `Accounts.ValuedThrough` is the marker | valuation-run R2–R4, R26 |
| Funds under management | Per currency, the sum of the stored valuations of a scope. Named in the glossary as "the later base of the advisory fee" | glossary, valuation-history |
| Marginal bands | `FeeBands.Apply(amount)`, used by trade fees and interest rate schedules | trade-fees R5–R8, interest-run R17 |
| A fee on a Transaction | Cash leg role `Fee` with a fee detail (fee kind, schedule, basis amount). Fee kind `Brokerage` only. A standalone fee Transaction was left to this step | trade-fees R18, Out |
| Daily accrual and monthly posting | Interest: one row per account and day, `InterestAccruedThrough`, posted for whole calendar months, rounding not carried forward | interest-run R16–R23 |
| Which accounts may be charged | Custodial accounts only; a fee is deducted from Custodial cash only | ADR 0020 |
| Cash a write may lower | Available cash = cash minus reserved cash (open withdrawals, live buy orders). Every write that lowers cash is refused when it would leave available cash below 0 | withdrawals R35–R36, api-design |
| Firm's money in the trust account | Trade fees stay in the trust account as the known difference `TradeFees`. When the firm moves them out by hand, the bank's debit line goes to suspense and a TenantAdmin ignores it with a note | trade-settlement R25 |
| Closure | A final advisory fee step before the payout was left for this step | account-closure §2 Out, §11 point 1 |
| Who reads a fee schedule | `fees.read`: SystemAdmin, TenantAdmin, Adviser. `fees.manage`: SystemAdmin, TenantAdmin. A Customer has neither, and no route shows a Customer a rate | trade-fees R3, api-design §3.1 |
| An assigned account | On an Account with an Active portfolio assignment only its rebalance places orders; an Adviser cannot sell by hand. A rebalance is started by a person | rebalances R5, R24 |
| Fees page | Adviser Portal `/fees` with one tab, Trade fees | adviser-portal-fees |

---

## 3. Target

Step 4 is done when:

- A TenantAdmin sets the advisory fee rates of the firm, and an Adviser and a Customer can see them.
- Every Custodial account accrues its fee every day from its stored value, and the accrual of a day can be explained later from the same figures.
- After each billing period the fee is collected from the account's cash, as far as the available cash allows. What is left is owed, shown and collected first next time.
- An account with an unpaid fee cannot spend or withdraw that cash.
- A closure collects the fee before the payout.
- The bank reconciliation explains the fees held in the trust account.
- Step 5 (the performance report) can tell a fee from other cash flows, to report gross and net of fees.

---

## 4. Principles

Working rules the plan assumes. Each is open to change in the spec that first needs it.

| # | Principle | Why |
| --- | --- | --- |
| P1 | **The base is the stored valuation.** The fee of a day is worked out from the total of that day's stored valuation of the account, in the account's currency, cash included. It is never worked out from a live read. | The stored valuation never changes (valuation-roadmap H6), so a fee is always explained by the same figures. This also answers valuation-roadmap §6: a fee's base does not change after the fact. |
| P2 | **Custodial accounts only.** | ADR 0020: the fee is deducted from cash the platform controls. An External account's assets are not under the firm's control on the platform. |
| P3 | **One schedule per Tenant and currency.** No per-Customer or per-Account price in the first version. | Decided 2026-12-01 (§7.1 D2): a firm has one standard price list; fee plans assigned per Customer come later. |
| P4 | **A day is a UTC date**, as for the valuation and the interest run. | One rule for every date-driven job. |
| P5 | **Accrue once, post once.** At most one accrual per account and day, written once. Each accrual is posted at most once; a run after missed periods bills them in one advisory fee charge per account. AF2 posts one Transaction per charge and run, so a run may post two for an Account (advisory-fee-collection R9, R11, point 3). | The interest run pattern (interest-run R18–R19, R21). |
| P6 | **The customer ledger never goes below 0 for a fee.** A fee that cannot be taken is owed, outside the ledger. | Available cash may not go below 0 through a write (withdrawals R36). |
| P7 | **Every fee can be traced to its run.** The fee leg names its fee kind and its run. | A later fee sweep (§6) must name the runs it pays out, and step 5 must find fees. |
| P8 | **Worked example first.** Each item is worked by hand in a spreadsheet before its spec is written, and the numbers become the tests. | The working method of future-plans §1. |
| P9 | **A rate is known before its first day.** A schedule row starts on a day after the day it is written, and never changes from its first day on. No day is charged at a rate set afterwards. | The accrual of a day is written two days later (P1). Without this rule a row written today could reprice yesterday. |
| P10 | **A rate is the fee before any tax on it.** The schedule, the accrual and the unpaid fee are amounts before GST. Whether GST is added is decided when the fee is posted (Q3). | An accrual is stored once (P5), so it must not depend on a tax answer that AF2 gives. |

### 4.1 Worked example (illustration, not a contract)

Schedule in NZD, marginal bands: 1.00 % up to 500,000; 0.75 % from 500,000 to 1,000,000; 0.50 % above.

- An account worth 800,000.00 NZD every day: the annual fee is 500,000 × 1.00 % + 300,000 × 0.75 % = 7,250.00. The daily accrual is 7,250 / 365 = 19.86301370.
- A month of 30 days: 30 × 19.86301370 = 595.890411, posted as 595.89.
- The account opened on the 11th of that month: its first stored day is the 11th, so 20 days are accrued, 397.260274, posted as 397.26. Pro rata needs no rule of its own.
- Cash short: the account's available cash is 400.00 when the fee of 595.89 is posted. The platform takes 400.00 and records 195.89 as unpaid. Available cash is now −195.89, so no write that lowers cash is allowed. A deposit of 1,000.00 brings it to 804.11. The next daily run takes the 195.89 owed; the new month's fee is billed and taken once that month is accrued in full (advisory-fee-collection §1.1, point 4).

---

## 5. Items

### AF1. Advisory fee schedule and daily accrual

- **What:** the Tenant's advisory fee schedule per currency (marginal fee bands, effective from a date, never changed once in effect, pending before that), its preview, and the daily accrual of every Custodial account from its stored valuations. The run that accrues, stored. Reads: an account's accruals, the amount accrued so far on the account item, and the rates that apply to an account, which a Customer may read too. No posting.
- **Changes:**
  - A schedule resource beside the trade fee schedules, with `fees.read` and `fees.manage` as they are granted today (§2: a SystemAdmin has both, as for trade fee schedules). A row is in effect from its first day (P9): the cut-off date is today (UTC), because an accrual is never written for a day after the last final day.
  - The rates of an account: a read under the Account, with `accounts.read` in the Account's scope, of the schedule row that applies today and the rows that start later. This is how a Customer sees the rates (§3); a Customer gets no `fees.read`. It stays correct when fee plans per Customer come (§6).
  - An accrual row per account and day (the day, the stored valuation it read, its total, the schedule used, the effective annual rate, the amount, whether the day was complete, the run that stored it); an `AdvisoryFeeAccruedThrough` marker per account, never later than `ValuedThrough`; the amount accrued and not posted, and the marker, on the account item.
  - A stored run per Tenant and through date, as the valuation run: trigger, person, counts. AF2 adds the posting to the same run and makes it the source of the fee Transactions (P7).
  - A daily `worker` job after the valuation run, catch-up after a missed day, and a SystemAdmin run through a date, as the valuation run (no date after the last final day, in any environment).
  - Isolation tests; outside-date-booking R6 gains the new through date (its R8).
- **Depends on:** step 3 of the business roadmap (landed).
- **Also decide:** Q2 (an incomplete day), Q6 (the days of a closing, Closed or reopened account), Q8 (how a Customer reads the rates), the rounding of an accrual (recommended: 8 decimals, as interest-run R17).
- **Amends:** trade-fees (`FeeBands` reuse, the second resource under `/fees`), outside-date-booking R6, valuation-run (a new reader of its rows), accounts (the account item and the two reads under the Account).
- **Between AF1 and AF2:** accruals are stored and nothing collects them. The first run of AF2 posts every accrual not yet posted, whatever its month. A firm that sets a schedule after AF1 lands is charging from that day.
- **Worked example:** one account over 40 days across a month end, with a deposit, a buy, a day with an unpriced holding, and a schedule that takes effect mid-way.
- **Spec:** [advisory-fee-accrual](../features/advisory-fee-accrual.md) (`accepted`, 2026-12-01; landed 2026-12-01). What it decides: the schedule under `/fees/advisory-schedules` with a preview, a row in effect from its first day; the accrual of each Open Custodial account that is not closing, on the total of each stored valuation, Actual/365 to 8 decimals, stored once and never changed; an incomplete day accrued as stored, with a mark (Q2); nothing accrued up to a completed closure afterwards (Q6); the accruals and the rates of an account read with `accounts.read`, the Customer included (Q8); a stored run under `/fees/advisory-runs`, daily at 13:30 UTC through the last final day, and a SystemAdmin trigger. It posts nothing and adds no page. Its worked example is its §1.1. Its eighteen points were confirmed as recommended on 2026-12-01.

### AF2. Fee run, posting and the unpaid fee

- **What:** after each billing period, the platform posts the accruals of each account as one advisory fee Transaction, as far as the available cash allows, and records what it could not take as the account's **unpaid advisory fee**. The next run collects the unpaid fee first. The unpaid fee counts in available cash for every write that lowers cash.
- **Changes:**
  - A standalone Transaction type for a fee (working name `Fee`; trade-fees §2 Out), with one `Fee` cash leg of fee kind `Advisory`, a fee detail with the basis (the sum of the period's daily values), the period and the run; a new transaction source kind (working name `AdvisoryFeeRun`) with the run's PublicId.
  - The run of AF1 gains the posting: the billing period it posted, and the totals charged and collected per currency, which are the totals of its client money account (P7, §6 fee sweep; advisory-fee-collection R30, point 16).
  - The unpaid fee per account: what was owed, collected and left by each run. A TenantAdmin may waive an unpaid fee with a note (Q5).
  - **Available cash = cash − reserved cash − unpaid advisory fee**, on every Custodial write that lowers cash (decided 2026-12-01, §7.1 D7). Available cash may then be below 0; writes that raise cash are not affected. Withdrawable cash follows (withdrawals R21).
  - The bank reconciliation: a new known difference `AdvisoryFees`, minus the sum of the advisory fee legs, like `TradeFees` (trade-settlement R25). A debit line by which the firm moves them out goes to suspense and is ignored with a note.
  - Reads on the account: unpaid, and the fee Transactions. The amount accrued and not posted is on the account item since AF1; an accrual row gains the advisory fee charge that billed it (advisory-fee-collection R4, point 2).
- **Depends on:** AF1.
- **Also decide:** Q1 (billing period), Q3 (GST), Q4 (a minimum fee), Q5 (waiving), Q9 (an unpaid fee on an assigned account), Q10 (whether a run may take unsettled cash), the order in which a run takes the unpaid fee and the new fee when cash covers only part (recommended: the oldest first).
- **Amends:** withdrawals (R21, R35–R36), orders (the reservation of a buy order), internal-transfers, fx-conversions, portfolios and rebalances (a plan with available cash below 0 buys nothing), posting (the new type), transaction-source, trade-fees (the standalone fee and fee kind), bank-reconciliation (the new kind), reports (the Customer Transactions report shows the type), api-design (the available cash invariant).
- **Worked example:** §4.1, and a run after two missed months, a run with an open withdrawal reserved, a run with nothing accrued.
- **Spec:** [advisory-fee-collection](../features/advisory-fee-collection.md) (`accepted`, 2026-12-02; landed 2026-12-02). What it decides: a calendar month as the billing period (Q1); an **advisory fee charge** per Account, written once a month is accrued in full, as the rounded sum of its accruals; a collection by every daily run from the cash that is not reserved, unsettled proceeds included (Q10), the oldest charge first, as a Transaction of type `Fee` with one `Fee` cash leg of fee kind `Advisory` and source `AdvisoryFeeRun`; the unpaid advisory fee outside the ledger and taken off available cash for every write a person starts, never for cash coming in and not for a fill or a recall the platform books; a rebalance that pays the fee of an assigned account because its plan starts from available cash (Q9); a TenantAdmin waiving the unpaid part of a charge with a note (Q5); no minimum fee (Q4); the known difference `AdvisoryFees`. It adds no GST amount and makes GST an item of its own (Q3, §6), refuses an account closure while a fee is unpaid until AF3, and adds no page. It differs from the first text of this plan in three places, corrected here on 2026-12-02: the unpaid fee is taken by the next run, not next month (§4.1); a run posts one Transaction per charge, so it may post two for an Account (P5); the run totals are per currency. Its worked example is its §1.1. Its twenty points were confirmed as recommended on 2026-12-02.

### AF3. The fee at account closure

- **What:** a closure collects the accrued fee and the unpaid fee before it works out the payout. What it cannot collect is waived only when a TenantAdmin asks for it with the request; otherwise the closure is refused (corrected 2026-12-02, advisory-fee-at-closure R7, point 4).
- **Changes:** account-closure R7 (the payout is worked out after the fee), R8–R9 (the fee Transaction in the same database transaction), R10 (the record keeps the fee and the waived amount); the closure's run, as interest-run R33 does for interest.
- **Depends on:** AF2.
- **Also decide:** Q6 (the days between the last stored valuation and the closure), and the accruals of an account that was closed after AF1 landed and before AF3 did: nothing collected them (recommended: they stay as accrued and never posted, and the account read says so). AF2 already never bills them (advisory-fee-collection R6, point 14); AF3 decides whether a closure bills them from then on.
- **Spec:** [advisory-fee-at-closure](../features/advisory-fee-at-closure.md) (`accepted`, 2026-12-02; landed 2026-12-02). What it decides: a fee step in the request of an account closure, after its checks and the interest step and before the payout, under the same lock; the Account accrued through its `valuedThrough` from stored valuations only, so the days after it and the days the payout is on its way are not charged (Q6); every accrual row not billed yet billed as one advisory fee charge, whatever its month; every unpaid charge collected from the cash, the oldest first, as `Fee` Transactions whose source is an advisory fee run with the new trigger `AccountClosure`, as interest-run R33 does for interest; the payout worked out from the cash that is left; the two amounts, collected and waived, on the closure; nothing reversed when a closure is cancelled; no fee step at completion; rows before a completed closure never billed, also on an account closed before AF3, with `billable` on the accrual row. The refusal of advisory-fee-collection R21 goes. It adds no page. It differs from the first text of this plan in one place, corrected here on 2026-12-02: a closure does not waive by itself what it cannot collect (D6, AF3). It is refused, and a TenantAdmin closes the account with `waiveAdvisoryFee`, because AF2 gave waiving to the TenantAdmin alone (advisory-fee-collection point 11). Its worked example is its §1.1. Its thirteen points were confirmed as recommended on 2026-12-02.

### AF4. Pages

- **What:** the Adviser Portal Fees page gains an Advisory fees tab (the schedules, create, edit, preview, as the Trade fees tab) and, for a TenantAdmin, the firm's advisory fee runs; the account page shows the rates that apply to the account, accrued, unpaid and the fee Transactions, with the available cash below 0 explained; a TenantAdmin can waive an unpaid fee; the Close account page shows the fee before the payout and has the waive option of AF3; the bank reconciliation page labels the new kind. The Customer Portal shows the firm's advisory fee rates, the fee Transactions and the unpaid fee on the account page, and explains a fee by its charge, without the daily amounts. Back Office: the run section, as the interest run (corrected 2026-12-02 from the three portal specs).
- **Depends on:** AF2 for the posting pages; the schedule tab, the rates and the accrued amount on the account page, and the Back Office run section can follow AF1.
- **Specs:** one page contract per portal, under `docs/adviser-portal/`, `docs/customer-portal/` and `docs/backoffice/`. None needs a server change:
  - [adviser-portal-advisory-fees](../adviser-portal/adviser-portal-advisory-fees.md) (`accepted`, 2026-12-02; landed 2026-12-02). What it builds: an Advisory fees tab on the Fees page with the schedules, their form and the server's preview; on the page of a Custodial account the unpaid fee among the cash figures, with "Available" below 0 explained, and a section with the rates, the amount accrued and what to do about an unpaid fee; a page for the advisory fee of an account with its charges and its daily amounts, and a page for one charge with the Waive action for a TenantAdmin; the words of a `Fee` Transaction and its source; the unpaid fee on the forms that show available cash; a filter for accounts with an unpaid fee; the label of `AdvisoryFees` on the bank reconciliation page. Its seventeen points were confirmed as recommended on 2026-12-02.
  - [customer-portal-advisory-fees](../customer-portal/customer-portal-advisory-fees.md) (`accepted`, 2026-12-02; landed 2026-12-02). What it builds: on the account page the fee a Customer owes among the cash figures, a section with the rates now and later, the fee so far and the charges, the activity row of a fee, and the fee an account closure took (rows C61 to C67). Its nine points were confirmed as recommended on 2026-12-02.
  - [back-office-advisory-fees](../backoffice/back-office-advisory-fees.md) (`accepted`, 2026-12-02; landed 2026-12-02). What it builds: an "Advisory fee runs" section on the tenant configuration page, with the newest runs and a "Run through a date" form, as the interest run and the valuation run have. Its six points were confirmed as recommended on 2026-12-02.
- **Where the specs differ from the first text of this item**, corrected in **What** above on 2026-12-02: the Adviser Portal also gets the firm's advisory fee runs for a TenantAdmin, who holds `advisory-fee-runs.read`, as it has the interest runs; the Close account page shows the fee before the payout and has the waive option of AF3, which advisory-fee-at-closure §9 left to this item; and the Customer Portal explains a fee by its charge, without the daily amounts.

---

## 6. What this plan leaves out

| Item | Where it goes |
| --- | --- |
| **Fee sweep**: the platform pays the firm's money out of the trust account to the firm's own bank account through `IBankPayments`, one payment per run and currency, matched on the bank feed | A later item of its own, covering trade fees and advisory fees together (trade-settlement §2 Out). It adds the firm's own bank account, a sweep record and a payment kind, and changes the `TradeFees` and `AdvisoryFees` items to "not yet swept". The customer ledger does not change. The fees moved by hand before it cannot be told apart, so the sweep starts from a cut-over per Tenant and takes only the runs after it. P7 and the run totals of AF2 are what keep this cheap. Until it is built the platform does not know how much of the fees is still in the trust account: the Fee Income Report prints what was taken to date ([features/fee-income-report.md](../features/fee-income-report.md) R17; accepted 2026-12-10, landed 2026-12-10) The record of the firm's own bank account exists with [fund-charges.md](../features/fund-charges.md) R22 (accepted 2026-12-26, landed 2026-12-26); the sweep itself is still not planned |
| Fee plans assigned per Customer or per Account (Standard, Legacy, Staff), a fee waived for one Customer | Later. AF1 records which schedule each accrual used, so a second schedule per currency needs no change to stored rows |
| Householding: the bands applied to the total of all of a Customer's accounts, then shared out | Later |
| Whole-amount tiers (the rate of the band the whole value falls in) | Not planned. Marginal bands only (§7.1 D3) |
| Changing a stored accrual when a price arrives late or is corrected | Not planned. A stored valuation never changes (P1), so neither does an accrual. This answers valuation-roadmap §6. A wrong fee is corrected after posting, by an adjustment |
| A notice period before a new rate starts, and telling Customers about it | Later. P9 gives one day; a firm's client agreement may ask for more |
| Billing in advance, with a refund at closure | Not planned (§7.1 D5) |
| Selling holdings to pay an unpaid fee by itself, a minimum cash rule | Later. The Adviser sees the unpaid fee and sells, or the Customer deposits. On an assigned account the Adviser cannot sell by hand (§2), so AF2 says what a rebalance does (Q9) |
| The platform's own fee to a Tenant | [future-plans.md](../future-plans.md) §8 |
| A wrap-style platform administration fee deducted from Customer cash | future-plans §8; would reuse AF1–AF3 with another fee kind |
| Advisory fees on External accounts, an invoice to the Customer | Not planned (P2) |
| Whether an individual can deduct the advisory fee | A tax report question. Not part of FIF income ([fif-roadmap.md](fif-roadmap.md) §7). Revisit with an income tax summary |
| Gross and net of fees in a return | Step 5: [account-performance.md](../features/account-performance.md) R10 (accepted 2026-12-05). The net return is after each fee collected; the gross return counts it as money out on that day |
| GST on the advisory fee: a Tenant setting for the taxable share of the fee (effective-dated), a GST amount on a charge and its Transaction, the taxable supply information a Customer is owed | An item of its own after AF2 (Q3; advisory-fee-collection R7, point 13). It should answer GST on trade fees (trade-fees §11) too |

---

## 7. Decisions and questions

### 7.1 Decided (2026-12-01)

| # | Question | Answer |
| --- | --- | --- |
| D1 | What is the fee charged on? | The total of the stored valuation of a Custodial account for each day, in the account's currency, cash included (P1, P2) |
| D2 | Who sets the price? | The Tenant: one schedule per currency, effective from a date. No per-Customer price in the first version (P3) |
| D3 | Tiered or blended? | Marginal bands, each rate on the part of the value inside its band (`FeeBands`). The effective rate is shown as a blended rate |
| D4 | How is a part period charged? | By the daily accrual: a day with no stored valuation earns no fee |
| D5 | In advance or in arrears? | In arrears only |
| D6 | What happens when cash is short? | The run takes what the available cash allows and records the rest as unpaid; the next run takes the unpaid fee first; a closure takes it before the payout; what it cannot take is waived only when a TenantAdmin asks for it with the request, otherwise the closure is refused (corrected 2026-12-02, advisory-fee-at-closure R7, point 4) |
| D7 | Does an unpaid fee limit the Customer? | Yes, through available cash: cash − reserved cash − unpaid advisory fee, on every write that lowers cash, not only withdrawals |
| D8 | How is the fee posted? | A standalone fee Transaction with a `Fee` cash leg of fee kind `Advisory` and a fee detail, from a new transaction source kind naming the run |
| D9 | How does the firm's money leave the trust account? | By hand for now: the known difference `AdvisoryFees`, as `TradeFees`. A platform fee sweep is a later item (§6), and AF2 keeps the run totals it will need |
| D10 | Closure | A final fee step before the payout (AF3) |

### 7.2 Open

| # | Question | Recommendation | First needed by |
| --- | --- | --- | --- |
| Q1 | Billing period: calendar month or calendar quarter? | Calendar month (UTC), as the interest run (interest-run R21). Smaller amounts leave less unpaid. A month is posted once its last day is stored, early in the next month | AF2: decided as recommended, 2026-12-02 (advisory-fee-collection R2, R3, point 1) |
| Q2 | A day whose stored valuation is incomplete (an unpriced holding) | Accrue on the stored total as it is, and mark the accrual. The unpriced holding adds nothing, so the fee is never too high; the stored day never changes, so it is never recomputed | AF1: decided as recommended, 2026-12-01 (advisory-fee-accrual R15, point 2) |
| Q3 | GST on the advisory fee | Read the GST Act and Inland Revenue's guidance when AF2 is written (whether advice is part of an exempt financial service). If GST applies, the spec decides whether it is a second leg or part of the fee detail. No rate is settled here. Until then a rate and an accrual are amounts before GST (P10), so the answer changes no stored row | AF2: read on 2026-12-02 (Inland Revenue IS0052 and section 3(1)(l) of the GST Act). Advice is outside the exemption and arranging is inside it, and a fee that covers both is apportioned, so the answer differs by firm. Decided 2026-12-02: no GST amount in AF2, and GST as an item of its own with a Tenant setting (§6; advisory-fee-collection R7, point 13) |
| Q4 | A minimum fee per period or per year | Not in the first version | AF2: decided as recommended, 2026-12-02 (advisory-fee-collection R7, point 12) |
| Q5 | Can an unpaid fee be waived by hand? | Yes, by a TenantAdmin, with a note, recorded on the unpaid fee. No Transaction, because the unpaid fee was never in the ledger | AF2: decided as recommended, 2026-12-02, for the whole unpaid part of one charge (advisory-fee-collection R22, point 11) |
| Q6 | The days after the last stored valuation at a closure (at most two), the days an account is closing, and the days a reopened account was Closed | Not charged. A closing account is not accrued, as it earns no interest (account-closure R11); when its closure is cancelled the next run accrues the days in between. A closure charges through `ValuedThrough`, and no day up to the day it completed is accrued afterwards, so a reopened account starts again the day after. The alternative, a live valuation read for the last days, breaks P1 | AF1: decided as recommended for the accrual, 2026-12-01 (advisory-fee-accrual R18, R19, point 3). AF3: decided as recommended for what a closure collects, 2026-12-02 (advisory-fee-at-closure R3, R12, point 2) |
| Q7 | One spec for AF1 and AF2, as interest-run did? | Two. AF2 changes available cash across six accepted specs; AF1 adds no change to them | AF1: decided as recommended, 2026-12-01 (advisory-fee-accrual point 1) |
| Q8 | How does a Customer read the rates (§3)? | Through the Account: a read of the rates that apply to one account, with `accounts.read`. No `fees.read` for a Customer, so the trade fee schedules stay as they are | AF1: decided as recommended, 2026-12-01 (advisory-fee-accrual R27, point 4) |
| Q9 | An unpaid fee on an account with an Active portfolio assignment, where only a rebalance trades | The plan of a rebalance takes the unpaid fee off the value it invests, so the next rebalance an Adviser starts sells enough to pay it. No rebalance starts by itself (future-plans §2) | AF2: decided as recommended, 2026-12-02; it follows from available cash and needs no planner rule (advisory-fee-collection R20, point 9) |
| Q10 | May a run take cash that a sale has not settled yet (available cash), or only withdrawable cash? | Available cash: the fee stays in the trust account until the firm moves it out (D9). The firm must then not move out more than has settled, which the fee sweep (§6) has to respect | AF2: decided as recommended, 2026-12-02 (advisory-fee-collection R8, point 5) |

---

## 8. Recommended order and tracking

Each step depends only on earlier steps.

| Step | Item | Closes | Spec | Status |
| --- | --- | --- | --- | --- |
| 1 | AF1 advisory fee schedule and daily accrual | "Which schedule applies to which Account" (trade-fees §2 Out) | [advisory-fee-accrual](../features/advisory-fee-accrual.md) | accepted and landed 2026-12-01 |
| 2 | AF2 fee run, posting and the unpaid fee | "A standalone `Fee` transaction type" and "fee kinds other than `Brokerage`" (trade-fees §2 Out) | [advisory-fee-collection](../features/advisory-fee-collection.md) | accepted and landed 2026-12-02 |
| 3 | AF3 the fee at account closure | "A final advisory fee" (account-closure §2 Out) | [advisory-fee-at-closure](../features/advisory-fee-at-closure.md) | accepted and landed 2026-12-02 |
| 4 | AF4 pages | "Other fee kinds and their tabs" (adviser-portal-fees, Out) | [adviser-portal-advisory-fees](../adviser-portal/adviser-portal-advisory-fees.md), [customer-portal-advisory-fees](../customer-portal/customer-portal-advisory-fees.md), [back-office-advisory-fees](../backoffice/back-office-advisory-fees.md) | opened 2026-12-02; all three specs accepted and landed 2026-12-02 |

When step 3 here has landed, step 4 of [future-plans.md](../future-plans.md) §1 is complete on the server, and step 5 (the performance report) can open. Step 4 here landed its pages on 2026-12-02, so the whole step is complete.

---

## 9. Existing documents each item touches

| Document | Change | Item |
| --- | --- | --- |
| [features/trade-fees.md](../features/trade-fees.md) | A second schedule kind reusing `FeeBands`, under `/fees` (AF1); the standalone fee Transaction and fee kind `Advisory` (AF2) | AF1, AF2 |
| [features/outside-date-booking.md](../features/outside-date-booking.md) | R6 gains the advisory fee through date (its R8) | AF1 |
| [features/valuation-run.md](../features/valuation-run.md) | A reader of its rows | AF1 |
| [features/accounts.md](../features/accounts.md) | The account item (accrued, accrued through); the accruals and the rates of an account | AF1 |
| [features/account-closure.md](../features/account-closure.md) | A closing account is not accrued (note) | AF1 |
| [valuation-roadmap.md](valuation-roadmap.md) §6 | What a fee does when its base would change: answered (§6 here) | AF1 |
| [features/withdrawals.md](../features/withdrawals.md), [api-design.md](../api-design.md) | Available cash and withdrawable cash less the unpaid fee | AF2 |
| [features/orders.md](../features/orders.md), [features/internal-transfers.md](../features/internal-transfers.md), [features/fx-conversions.md](../features/fx-conversions.md), [features/portfolios.md](../features/portfolios.md), [features/rebalances.md](../features/rebalances.md) | The available cash they check; what a rebalance plans with an unpaid fee (Q9) | AF2 |
| [features/posting.md](../features/posting.md), [features/transaction-source.md](../features/transaction-source.md) | The new type and source kind | AF2 |
| [features/bank-reconciliation.md](../features/bank-reconciliation.md), [features/trade-settlement.md](../features/trade-settlement.md) | The known difference `AdvisoryFees` | AF2 |
| [features/reports.md](../features/reports.md) | The fee Transaction in the Customer Transactions report | AF2 |
| [features/account-closure.md](../features/account-closure.md) | The fee step before the payout | AF3 |
| [adviser-portal/adviser-portal-fees.md](../adviser-portal/adviser-portal-fees.md), [adviser-portal/adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md) (the account, transaction, Close account and reconciliation pages), [customer-portal/customer-portal.md](../customer-portal/customer-portal.md), [backoffice/back-office.md](../backoffice/back-office.md) | Pages; each of the three portal specs of AF4 lists its changes | AF4 |
| [domain-model.md](../domain-model.md), [database-design.md](../database-design.md), [architecture.md](../architecture.md), [glossary.md](../glossary.md) | With each spec | all |
| [future-plans.md](../future-plans.md) §1 | Points here for step 4 | now |

---

## 10. Review before the first spec (2026-12-01)

The plan was read again before the spec of AF1 was written. No decision of §7.1 changed. What the review added:

| Finding | Change here |
| --- | --- |
| §3 says a Customer can see the rates, and no item gave a Customer a route: `fees.read` is not a Customer's, and AF4 is pages only | AF1 gains the rates of an account, read with `accounts.read` (Q8) |
| AF1 had a daily job and a SystemAdmin run, and the stored run was listed under AF2 | The run is stored from AF1; AF2 adds the posting to it |
| The amount accrued and not posted was a read of AF2, and AF1 already has the rows | It is on the account item from AF1 |
| "The same cut-off date rule" as interest (the later of today and the latest accrued-through date) is always today here, since an accrual lags two days | Said as it is, with the reason it matters (P9) |
| Q3 leaves GST to AF2, and AF1 stores amounts | P10: a rate and an accrual are amounts before GST |
| Q6 did not say what a closing account does | Q6: not accrued while closing; no day up to a completed closure is accrued afterwards |
| On an assigned account an Adviser cannot sell by hand, so "the Adviser sees the unpaid fee and sells" does not work there | Q9, for AF2 |
| A sale's proceeds are available before they settle, and a fee the firm moves out leaves the bank | Q10, for AF2 |
| AF1 lands before AF2 and before AF3 | AF1 says what happens between them; AF3 decides the accruals of an account closed in between |
| valuation-roadmap §6 left "what happens to a fee when its base changes" to this step | §6: nothing; an accrual never changes |
| `fees.read` and `fees.manage` were written as TenantAdmin and Adviser only | §2 and AF1: a SystemAdmin has both today, as for trade fee schedules |
| "Fee kinds" was listed as an amendment of AF1, which posts nothing | Moved to AF2 (§9) |

