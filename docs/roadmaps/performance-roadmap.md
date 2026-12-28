---
title: Performance report roadmap
status: note
language: en
created: 2026-12-05
updated: 2026-12-29
related:
  - ../future-plans.md
  - ../function-plan.md
  - valuation-roadmap.md
  - advisory-fee-roadmap.md
  - fif-roadmap.md
  - ledger-replay-roadmap.md
  - adviser-portal-interface-roadmap.md
  - ../features/account-performance.md
  - ../features/customer-performance.md
  - ../features/performance-report.md
  - ../features/account-valuation.md
  - ../features/valuation-run.md
  - ../features/valuation-history.md
  - ../features/closed-day-valuations.md
  - ../features/closed-day-market-data.md
  - ../features/outside-date-booking.md
  - ../features/posting.md
  - ../features/custody-modes.md
  - ../features/trade-fees.md
  - ../features/advisory-fee-accrual.md
  - ../features/advisory-fee-collection.md
  - ../features/advisory-fee-at-closure.md
  - ../features/interest-run.md
  - ../features/dividends.md
  - ../features/internal-transfers.md
  - ../features/fx-conversions.md
  - ../features/in-kind-transfers.md
  - ../features/migration-batches.md
  - ../features/adjustments.md
  - ../features/account-closure.md
  - ../features/bank-returns.md
  - ../features/corporate-actions.md
  - ../features/reports.md
  - ../features/fif-report.md
  - ../features/rich-demo-seed.md
  - ../adviser-portal/adviser-portal-chart-look.md
  - ../adviser-portal/adviser-portal-performance.md
  - ../customer-portal/customer-portal-performance.md
  - ../adviser-portal/adviser-portal-reports.md
  - ../customer-portal/customer-portal.md
  - ../known-issues/eodhd-nz-jp-coverage.md
---

# Performance report roadmap

This document plans step 5 of the business roadmap in [future-plans.md](../future-plans.md) §1: the performance report. That row asks for "time-weighted return (TWR) and money-weighted return (MWR), gross and net of fees".

A return answers a question that the value of an account cannot answer. The value moves with deposits and withdrawals as well as with the market, so a value that rose by a third may hide a return of 3 %. The time-weighted return takes the deposits and withdrawals out: it is the return of the investments, whatever the Customer paid in or took out, and it is the figure by which an Adviser's work is judged. The money-weighted return leaves them in: it is the return the Customer's own money earned, with its timing. Each is given twice, before and after the advisory fee.

It was written to answer two questions first: is the project ready for this step, and is the step one feature or several? The answers are yes, and several (§1). The rest of the document plans them.

How to use this document:

- It is a `note`, not a build contract. Each item in §6 needs its own discussion and Feature Spec before any work starts. Do not create tables, routes or handlers from this file.
- Names in this file are working names. They become glossary terms only when a spec adopts them.
- The rules in §2 are a summary for planning, read on 2026-12-05 from the summaries in §11, not from the full text of the standards. Each spec reads its rules again from the primary source and cites it. This file settles no method as a rule.
- The answers in §8 were **confirmed** in discussion on 2026-12-05, every one as recommended. They are what the items in §6 assume. The first spec that needs one writes it as a rule and may refine it.
- The order in §9 is a recommendation. When an item gets a spec, or lands, update its row in §9.

---

## 1. Assessment

Three questions decide the shape of the step.

### 1.1 Is the project ready

**Yes.** The roadmap row depends on steps 3 and 4, and both are complete, on the server and in the portals. Nothing has to be built before the first spec of this step. What was checked on 2026-12-05, in the docs and in the code:

| Need | State | Where |
| --- | --- | --- |
| The value of an account on every day, never changed afterwards | Exists. A stored valuation per Custodial account and day, from the day the account was created, an empty and an incomplete day too | valuation-run R3, R8–R11; scripts `0059`, `0066` |
| The same cut of the day for a value and for what moved | Exists. A Transaction belongs to the UTC day of its `bookedAt`; a stored day of a Custodial account receives no later entry | account-valuation R2–R5, outside-date-booking R27 |
| A fee that can be told from other cash | Exists. The advisory fee is a Transaction of type `Fee` with one `Fee` cash leg of fee kind `Advisory`; a trade fee is a `Fee` leg of kind `Brokerage` on its trade. This is what advisory-fee-roadmap §3 and P7 promised this step | advisory-fee-collection R10, R11; trade-fees R18; script `0071` |
| Tax taken from income, told by kind | Exists. A `Tax` cash leg with a tax detail: `Rwt`, `Nrwt` or `ForeignWithholding` | interest-run R25, dividends R38 |
| A rate for every past day, for a figure in one currency | Exists. The fold of a day at the stored rate of that day, with the age limit | valuation-history R9–R11 |
| A place for a new report | Exists. The catalog, the grant, the request pipeline, the worker job and five generators that write a PDF with QuestPDF | reports; `src/Application/Reports/` |
| How a chart in a report looks | Exists as rules. The chart look names this report as the first that draws a chart and leaves the measures to its spec. The package in use (QuestPDF 2026.9.1) can place an SVG | adviser-portal-chart-look "Charts in a report PDF" |
| Something to look at in Development | Exists. The rich seed stores a year of valuations and runs the interest and the advisory fee over it | rich-demo-seed R21, R30 |

No code for a return exists today, and no document defines one.

What the step has to work around. None of these stops it, and each has a question in §8:

| Gap | Effect on a return | Question |
| --- | --- | --- |
| No Transaction says whether it is money from outside. The type, the leg role and the source say it together | The first item must write that table | Q4 |
| A movement of securities with no cash (an in-kind transfer, the holdings of a migration batch) stores a cost, not a market value | A return needs the market value of what came in or went out | Q5 |
| A valuation is the ledger's cash and holdings. Interest accrued and not posted, a dividend after its ex-date, an advisory fee accrued and not collected, and the unpaid advisory fee are not in it (account-valuation R6; valuation-roadmap Q8 left this to step 5) | A return is a little low before an income payment and a little high before a fee collection | Q7, Q8 |
| An incomplete day has a total that leaves a holding out | The day before and the day after cannot be compared | Q11 |
| An NZX or Tokyo instrument has no price ([known issue](../known-issues/eodhd-nz-jp-coverage.md)) | An account that holds one is incomplete on every day and has no return | Q11; the known issue stays open |
| An External account is stored only for the closed days of its Tenant | No return for it in the first version | Q1 |
| The platform keeps no history of the reporting currency | A folded return of the past changes when the currency changes | Q15 |
| A stored day is two days old | A return ends at the last final day, never today | — |
| A report schedule has no relative date | The report is asked for by hand | Q17 |
| The tick rules of a chart exist in the portal only (`src/AdviserPortal/src/shared/chart/ticks.ts`) | The report needs them again on the server, with the same worked cases as tests | PF3 |

### 1.2 One feature or several

**Several.** Step 5 is four items. Reasons:

1. **The formulas are the small part.** A day's return is one division and a period is a product. The work is in the inputs: which Transactions are money from outside, what a share that arrives without cash is worth, what a fee and a tax do to each figure, and what a day with a missing price means. That is one rule set, and it should be accepted and checked against a worksheet before anything reads it.
2. **One account and one Customer are different problems.** An account has one currency. A Customer has accounts in several, so their return needs the fold of every day and of every flow, and a transfer between two of their own accounts must stop being a flow.
3. **The report brings infrastructure of its own.** It is the first report that draws a chart. The builder of a chart on the server does not exist, and its measures are left to this step (chart look, point 13).
4. **An accepted spec is a build contract.** One spec would fix the pages of a PDF before the return of one account has been worked by hand.
5. **The pages are readers of the rest**, as in steps 3 and 4.

### 1.3 Does it need a table or a run

**No.** A return is a read. This differs from the advisory fee, which stores each accrual because money is taken on it.

- The stored valuation of a day never changes (valuation-run R10).
- On a Custodial account the server sets `bookedAt`, a Reversal is booked at the server's time, and a flow books a late record only on an open day, which is after the last final day. So the Transactions of a stored day never change either. A ledger replay restates the cost of a leg, and a return reads no cost.
- A return worked out from those two is the same on every read. What can still differ is small and named: a price or rate row inserted late for a day that is not closed (Q5, Q15), a change of the reporting currency (Q15), and a change of the rules.
- The record of what was reported is the report execution with its PDF, as for the FIF report ([fif-roadmap.md](fif-roadmap.md) §1.2).

Not storing also keeps the rules open to change while they are new: a stored day's return would be wrong for ever after the first correction of Q3, Q9 or Q11. A table of stored returns is a later item if a firm's figures must be frozen (§7).

---

## 2. The methods in short

A planning summary. The last column names the source a spec reads the rule from; §11 says which of them this plan has read.

| Topic | Method | Where to read it |
| --- | --- | --- |
| External flow | Capital that comes into or goes out of what is measured, by the owner's decision and not as a result of the investments: a deposit, a withdrawal, securities transferred in or out. Income and fees are not flows | S1, S2 |
| Time-weighted return | The period is cut into sub-periods at each flow. Each sub-period has a return on the value at its start. The returns are linked: `(1 + r1) × (1 + r2) × … − 1`. The size and the time of a flow do not change the result | S1, S3 |
| Daily valuation | With a value for every day, each day is a sub-period and no flow is ever inside one. No approximation is needed | S2 |
| Modified Dietz | For a sub-period that has a flow inside it and no value on the day of the flow: `(end − start − flows) / (start + each flow × the share of the sub-period it was there)`. An approximation of the time-weighted return | S2 |
| Money-weighted return | The one rate at which the start value and every flow, each grown from its own day, add up to the end value: the internal rate of return. A large deposit before a good month raises it, before a bad month lowers it | S1, S3 |
| After transaction costs | A return is always after the costs of trading | S3 |
| Gross of fees | The return after transaction costs and before the investment management fee | S1 |
| Net of fees | The gross return less the investment management fee | S1 |
| Annualising | A return for less than one year is not annualised. For more than one year: `(1 + R) ^ (365 / days) − 1` | S3 |
| Tax | A return is before the investor's own tax. Withholding tax that cannot be reclaimed lowers it | S2 |
| New Zealand | This plan found no rule that prescribes a method for an adviser's report to a client. A licensed provider of a discretionary investment management service reports the return of a portfolio for each year before tax and after fees | S4 |

The GIPS standards are written for a firm that presents the return of a group of portfolios (a composite) to a prospective client. This step reports one account or one Customer to that Customer. It takes the methods and not the presentation rules (§7).

---

## 3. Where we start (2026-12-05)

| Area | Today | Where |
| --- | --- | --- |
| Value of a day | `StoredValuations`: `total`, `cash`, `holdingsValue`, `complete`, in the Account's currency, one row per Custodial account and day through `valuedThrough` | valuation-run R5, R8 |
| First and last day | From the UTC date the Account was created. For a Closed account through the day its closure completed | valuation-run R3 |
| The line of a holding on a day | The quantity, the price row and the rate row used, the value | valuation-run R8 |
| Money in | A deposit is a `TransferIn` from the bank feed. A migration batch posts an `Opening` | deposit-matching, migration-batches R22 |
| Money out | A withdrawal and the payout of a closure are a `TransferOut` when the bank has paid; the remainder of a closure is a `CloseOut` | withdrawals, account-closure |
| Between accounts | `InternalTransfer`: two cash legs on two Accounts of one custody mode; between two Custodial accounts only when both are of one Customer. `FxConversion`: two Accounts of one Customer in two currencies, at a stored rate | internal-transfers, fx-conversions, custody-modes R5 |
| Securities with no cash | `StockIn` / `StockOut` from an in-kind transfer, `OpeningHoldings` from a migration batch. A security leg with a quantity and a cost, and no price | in-kind-transfers R25, R37 |
| Income | `Interest` and `Dividend`, each with `Tax` legs; a dividend may have a `Reinvestment` leg and a security leg | interest-run, dividends R38, R40 |
| Fees | `Fee` leg on a `Buy` or `Sell` (a buy fee is in the cost). `Fee` Transaction of the advisory fee, one per charge and run, at the earliest two days after the month ends | trade-fees, advisory-fee-collection R9–R11 |
| Fee not in the ledger | The accrual of each day, the charge not collected yet, the unpaid advisory fee, a waived fee | advisory-fee-accrual, advisory-fee-collection R22 |
| Corrections | `Adjustment` with a reason, on a Custodial account, booked at the approval. `Reversal`, booked at the server's time | adjustments R7, R14 |
| A figure in one currency | The fold of valuation-history: per currency and day, at the stored rate of the day, into the reporting currency as it is at the read | valuation-history R9–R11 |
| The change shown on a chart | An amount, never a percentage, because a percentage of a value that holds deposits would read as a return | chart look, point 4 |
| Flows on the account chart | Not shown. `GET /accounts/{id}/valuations` does not send them | chart look, "Still open" |
| Reports | Five catalog reports. `customer-fif` and `customer-income-summary` are manual only, with a form on the Customer page and on the Customer Portal's Reports page | reports, fif-report R4, R27, R28 |
| Charts in a report | None. `ReportChart` is named and not written | chart look |

---

## 4. Target

Step 5 is done when:

- An Adviser, a TenantAdmin and the Customer can read, for one Custodial account and for one Customer, the time-weighted and the money-weighted return of a period, each gross and net of the advisory fee.
- Each figure can be worked out again by hand from the stored valuations and the Transactions the read names.
- A figure that rests on an incomplete day says so, and no figure is made from a number that was not there.
- A Customer can get a PDF of the returns of a period, with the charts of the chart look and every charted figure in a table.
- The account pages show a return beside the value, so that the change of a chart is no longer the only figure a person has.

---

## 5. Principles

Working rules the plan assumes. Each is open to change in the spec that first needs it.

| # | Principle | Why |
| --- | --- | --- |
| M1 | **A return is a read over stored valuations and the ledger.** It values nothing again and reads no price for a value. | One source for what an account was worth (valuation-roadmap H1, H6). A return and the fee of the same day rest on the same figure. |
| M2 | **A flow belongs to the UTC day of its `bookedAt`**, the day whose stored valuation already holds it. | The cut of account-valuation R2. A value and a flow cut differently give a false return on that day. |
| M3 | **As booked.** A Reversal is what its original was, with the opposite sign, on its own day. | valuation-roadmap H3. The ledger is not rewritten, so a return of a past day is not either. |
| M4 | **No invented number.** An incomplete day is never used as a value, and a flow with no value is never counted at 0. | valuation-roadmap H5. A return from a total that leaves a holding out is a wrong return, not an approximate one. |
| M5 | **Custodial accounts first.** | Their past does not change (§1.3). An External account is stored only for closed days. |
| M6 | **Net is what the ledger shows; gross is worked out from it.** The net return needs no rule for the fee. The gross return treats the fee as money taken out. | The value of a day is already after every fee collected. |
| M7 | **The Account's currency first.** The return of an account is in its own currency. A figure across currencies is a fold on read. | valuation-roadmap Q7. |
| M8 | **The calculation is a Domain function with no I/O.** It takes the values and the flows of the days and returns the figures. | It is tested from the worksheet, as the valuation and the FIF income are. |
| M9 | **The report prints the read.** A generator works out no figure of its own. | A PDF and a page that disagree cannot both be explained. |
| M10 | **Worked example first.** Each item is worked by hand in a spreadsheet before its spec is written, and the numbers become the tests. | The working method of future-plans §1. |

### 5.1 Worked example (illustration, not a contract)

The worked example of PF1, with a bridge and every kind of flow, is [account-performance.md](../features/account-performance.md) §1.1. This one is the smallest case: one Custodial account in NZD. The day factor is `(value + money out) / (value of the day before + money in)` (Q3). For the gross factor an advisory fee is money out (Q6).

| Day | What happened | Stored total | Net factor | Gross factor |
| --- | --- | --- | --- | --- |
| 0 | | 100,000.00 | | |
| 1 | The market rose 1 % | 101,000.00 | 101,000.00 / 100,000.00 = 1.010000 | 1.010000 |
| 2 | A deposit of 50,000.00; the market rose 1 % | 152,510.00 | 152,510.00 / 151,000.00 = 1.010000 | 1.010000 |
| 3 | The market fell 1 %; an advisory fee of 120.00 was collected | 150,864.90 | 150,864.90 / 152,510.00 = 0.989213 | 150,984.90 / 152,510.00 = 0.990000 |
| 4 | The market rose 2 %; a withdrawal of 20,000.00 was paid | 133,882.20 | 153,882.20 / 150,864.90 = 1.020000 | 1.020000 |

- Time-weighted return, net: 1.01 × 1.01 × 0.989213 × 1.02 − 1 = **2.93 %**.
- Time-weighted return, gross: 1.01 × 1.01 × 0.99 × 1.02 − 1 = **3.01 %**. The two differ by the fee over the value it was taken from.
- The value rose from 100,000.00 to 133,882.20, by 33.88 %. Of the 33,882.20, the Customer paid in 30,000.00 net, and 3,882.20 is the gain. This is why the chart shows the change as an amount.
- Money-weighted return, net: the rate at which 100,000.00 for four days and 50,000.00 for three days grow to 153,882.20, about **2.83 %** for the period. The deposit counts from the start of day 2 (Q3). It is below the time-weighted return: the deposit was not there on day 1, and the three days it was there earned less per day than day 1 did.
- Nothing is annualised: the period is under one year.

### 5.2 What each Transaction is to a return (working table)

For one account. PF1 writes this as a rule; the questions in the last column decide the rows marked with them.

| Transaction | To the account | Question |
| --- | --- | --- |
| `TransferIn`, `TransferOut`, `Opening`, `CloseOut` | A flow, at the amount of the cash leg | |
| `InternalTransfer`, `FxConversion` | A flow on each of the two accounts, at the amount of its own leg | Q16 for a Customer |
| `StockIn`, `StockOut`, `OpeningHoldings` | A flow, at the market value of the quantity on that day | Q5 |
| `Buy`, `Sell` | Not a flow. The trade fee stays in the return, gross and net | Q6 |
| `Split`, `Bonus`, `Scrip` | Not a flow | |
| `Interest`, `Dividend`: the `Principal` and the `Reinvestment` legs | Not a flow: income | |
| `Interest`, `Dividend`: a `Tax` leg of kind `Rwt` or `Nrwt` | A flow out | Q9 |
| `Dividend`: a `Tax` leg of kind `ForeignWithholding` | Not a flow: a cost | Q9 |
| `Fee` of kind `Advisory` | Net: not a flow. Gross: a flow out | Q6, Q7 |
| `Adjustment` | A flow, cash at its amount and a quantity at its market value. With the reason `CorporateAction`: not a flow | Q10 |
| `Reversal` | As its original, with the opposite sign, on its own day | M3 |

---

## 6. Items

### PF1. The return of an account

- **What:** a read that gives, for one Custodial account and a period of days, the time-weighted and the money-weighted return, gross and net, with the figures they come from: the value at the start and at the end, the flows in and out, the advisory fees and the trade fees paid, the income received and the tax taken, and the return of each day. No table and no job.
- **Why first:** it holds every rule about what a return is. Every later item reads it.
- **Changes:** the table of §5.2 as a rule; a read of the flows of the days of a period, from the cash and security legs; a calculation in Domain with no I/O (M8), tested from the worksheet; the handling of an incomplete day (Q11); a route under the Account (working shape `GET /accounts/{id}/performance?from=&to=`) with `accounts.read` in the Account's scope, so a Customer reads their own; the usual 404 for another Tenant's or an unassigned Customer's account; isolation tests.
- **Depends on:** steps 3 and 4 of the business roadmap (landed).
- **Also decide:** the first day of an account whose period starts before it was created (recommended: the period starts at the first stored day, and the answer names the day it used); a period that ends after `valuedThrough` (recommended: refused, as the funds under management series refuses a day after the last final day); the longest period and whether the days are always returned; a day with no capital (the value of the day before and the money in are both 0: the day has no return and is not linked); a flow that cannot be valued (Q5); the rounding of a factor and of a percentage; how the money-weighted rate is solved and what is answered when it has no solution (Q13); whether an External account answers 400 or an empty result.
- **Amends:** account-valuation (R6 and "Still open": income earned but not posted is answered by Q8), valuation-run (R25: a third reader of the stored rows), advisory-fee-collection (R32: a reader that does tell the fee from other cash), accounts (the read under the Account), api-design (the catalog).
- **Worked example:** one account over about 40 days across a month end, with a deposit, a withdrawal, a buy with a trade fee, a dividend with RWT, an advisory fee collection, an in-kind transfer in, a reversed deposit, a run of incomplete days and a day with no capital.
- **Spec:** [account-performance.md](../features/account-performance.md) (`accepted`, 2026-12-05; landed 2026-12-05). What it decides: one read, `GET /accounts/{id}/performance?from=&to=`, with `accounts.read`; the value of a day only from a complete stored valuation; one table of what each leg is to a return; a security flow at its share of the stored line's value; a net return as the ledger shows it and a gross return with each advisory fee collected as money out, both after trade fees; one factor formula for a day and for a bridge, the Modified Dietz method with money in from the start of its day and money out from the end; an index rounded to 10 decimals at each step; the money-weighted return as the internal rate of return with daily flows, solved by halving between fixed bounds; annualised only above 365 days; no figure for a period that starts or ends on an incomplete day. It refined two answers of §8, reworded there: a period that holds a flow with no value has no return (Q5), and the money-weighted return uses the timing of Q3 (Q13). It also starts a period at the first day with money in when nothing was there before. It adds no script, table, permission or page. Its worked example is its §1.1. Its eighteen points were confirmed as recommended on 2026-12-05.

### PF2. The return of a Customer

- **What:** the same figures for all Custodial accounts of one Customer together, in the Tenant's reporting currency, with the return of each account beside it.
- **Why its own item:** it adds the fold of every day and every flow, and it changes what a flow is: money moved between two of the Customer's own accounts no longer comes from outside.
- **Changes:** the value of a day as the fold of the stored totals of the day (valuation-history R10); each flow folded at the rate of its own day; a transfer or a conversion whose two legs are both on accounts of the Customer left out (Q16); a day incomplete when an expected account has no stored valuation, an incomplete one, or a currency with no fresh rate (valuation-history R6, R7); the calculation of PF1 on the folded series; a route under the Customer, for staff and for the Customer.
- **Depends on:** PF1.
- **Also decide:** Q15 (the reporting currency of a past figure); whether the route sits under a prefix both BFFs already proxy, as valuation-history chose; whether an account that was Closed in the period is in the total (recommended: yes, through the day its closure completed).
- **Worked example:** one Customer with an NZD and a USD account over the same days, a conversion between the two, a deposit into one, and a day on which the rate is too old.
- **Spec:** [customer-performance.md](../features/customer-performance.md) (`accepted`, 2026-12-05; landed 2026-12-05). What it decides: one read, `GET /users/customers/{id}/performance?from=&to=`, with `accounts.read`, under a prefix both BFFs already proxy; the Custodial accounts of the Customer of any status, each on the days it is expected, so a Closed account is in the total through the day its closure completed; the value of a day as the fold of valuation-history, complete by the rule of the funds under management series; the Customer valued through the last day no expected account lacks a stored valuation; each flow folded on its own with the row the fold of its day used (Q15); a transfer or a conversion with both cash legs on Custodial accounts of the Customer as an internal movement, listed and in no figure (Q16); the calculation of PF1 unchanged; the return of each account beside the total, in its own currency; the reporting currency named in the answer and nothing stored. It refines no answer of §8. One consequence it names: an external flow in a currency with no fresh rate on its day leaves the period without a return, as a flow with no value does in PF1. It adds no script, table, permission or page. Its worked example is its §1.1. Its fifteen points were confirmed as recommended on 2026-12-05.

### PF3. The performance report

- **What:** a sixth catalog report (working code `customer-performance`, scope `Customer`): a PDF of the returns of one Customer for a period, the total and each account, with charts. It is the first report that draws a chart, so it also adds `ReportChart`, the one builder of a chart on the server, and sets the measures the chart look left open.
- **Changes:** the catalog row and its script; the generator, which prints the reads of PF1 and PF2 (M9); `ReportChart` with the tick rules of the chart look and their worked cases as unit tests; the parameters (`customerId`, `from`, `to`); the forms on the Customer page of the Adviser Portal and on the Reports page of the Customer Portal, as the FIF report has them; the statements the report makes about itself: the method, the days it could not use, what is not counted (Q7, Q8), which accounts are left out (Q1), the currency it folded into, and that a past return is no promise of a later one.
- **Depends on:** PF2.
- **Also decide:** Q17 (triggers), Q18 (which charts), Q19 (one spec or two); the periods a form offers (the month, the quarter and the year to date, the last 12 months, since the first day, a free range) and whether the server knows them or only two dates; the tables (the summary, the months, the accounts, the flows, the fees); whether the report lists the trade fees and the tax of the period as information; paper size and the page of each chart.
- **Amends:** reports (the catalog, a sixth report), adviser-portal-chart-look ("Charts in a report PDF": the measures and the builder's place; "Still open"), adviser-portal-reports and customer-portal (the forms), function-plan §6.
- **Worked example:** the PDF of the PF2 example, looked at on a page before its measures are written as rules.
- **Spec:** [performance-report.md](../features/performance-report.md) (`accepted`, 2026-12-06; landed 2026-12-06). What it decides: a sixth catalog report, `customer-performance`, scope `Customer`, asked for by hand with `customerId` and two optional days that have the meaning of the read (Q17), refused at the request when the period cannot be read, and still made, with the reason, when a return has no figure; the two performance reads gain the return of each month and, on each day, the contributed value, so that the PDF prints one read and forms no figure but the return to date of a day (M9); the return of a month runs to its last day that has an index, and the next month takes the rest, so the months always link to the return of the period; a PDF in A4 landscape with a header, nine sections and the three charts of Q18 on its first page, of the total and after advisory fees: the value with the start value plus net money in as a reference line, the return to date, and the return of each month as bars; every day, every flow and every rate used in a table; the statements the report makes about itself; one spec for the report and the builder (Q19): `ReportChart` and `ReportChartTicks` in `src/Application/Reports/Charts`, with the measures of a chart in points and the worked cases of the chart look as the test of the ticks; a period form in each portal, with the named periods as choices of the form and not of the server. It refines no answer of §8. It changed two things in the chart look: an end label of money writes the amount in full, and the value of a bar stands on a box of the ground colour so that no grid line runs through it. Its measures were looked at on a page drawn with QuestPDF before they were written. Regulations 210 and 211 (S4) could not be read on 2026-12-05, and the report claims to be no report under them. Its worked example is its §1.1. Its twenty-four points were confirmed as recommended on 2026-12-06.

### PF4. Pages

- **What:** the returns where a person looks at an account. Adviser Portal: on the page of a Custodial account, the return of a period beside the value chart, gross and net, and the flows of the period marked on the chart; on the Customer page, the return of the Customer. Customer Portal: the same on the account page and on the Dashboard, in its own words.
- **Why last:** no other item waits for it, and it needs no server change if PF1 and PF2 return the days.
- **Changes:** one portal spec per portal, under `docs/adviser-portal/` and `docs/customer-portal/`. The chart look's open item "the deposits, withdrawals and transfers of the period on the account chart" is closed here: PF1 sends the flows that `GET /accounts/{id}/valuations` does not.
- **Depends on:** PF1 for the account pages, PF2 for the Customer pages. It can run beside PF3.
- **Also decide:** whether a cumulative return is a chart of its own or a second axis (the chart look allows two series and a reference line); how a net and a gross figure are named to a Customer; what a page shows for an account with no return (Q11).
- **Specs:** [adviser-portal-performance.md](../adviser-portal/adviser-portal-performance.md) and [customer-portal-performance.md](../customer-portal/customer-portal-performance.md) (both `accepted`, 2026-12-06; landed 2026-12-06). What they decide: one section, "Value and return", drawn from one performance read, in four places: the tab Overview of a Custodial account and a new tab Performance of the customer page in the Adviser Portal, the page of an account held on the platform and the card "Held on platform over time" of the Dashboard in the Customer Portal; a choice of four periods (90 days, This year, 1 year, Since the first day), counted back from the last valued day, an account opened on 90 days and a Customer on "Since the first day"; the four returns after and before advisory fees, in the words of the report, with the amounts they come from; in the Adviser Portal the contributed value as a reference line, a flow mark on each day with a deposit, a withdrawal or a transfer, and the return to date as a second view of the same plot, not a second axis; in the Customer Portal the chart in the form it has, with the money in and out of a day in its text and in the figures table; a period with no return still shows its chart and says why (Q11); an External account says in one sentence that it has no return. Neither needs a server change. The eighteen points of the first and the twelve of the second were confirmed as recommended on 2026-12-06. They answer the three questions of "Also decide": the return to date is a second view of the plot; a net and a gross figure are named "After advisory fees" and "Before advisory fees" to a Customer and to an Adviser, as in the report; and a page with no return shows its chart, "Not available" and the reason.

---

## 7. What this plan leaves out

| Item | Where it goes |
| --- | --- |
| The return of an External account | Later. Its stored days are the closed days of its Tenant only (closed-day-valuations), and its flows are numbers a caller typed. A later item can report its closed days (Q1) |
| The return of an Adviser's book or of the firm, a composite, the GIPS presentation rules and a claim of compliance | Not planned. The platform keeps no history of assignments (valuation-history R4), and a composite needs rules for which accounts belong to it |
| The return of a model portfolio, and of the accounts that follow one | Later, with a history of portfolio assignments. Item AD5 of [advice-roadmap.md](advice-roadmap.md) added that history: an assignment keeps when and how it was removed, and a read gives the assignments an account had ([advice-assignments.md](../features/advice-assignments.md) R16, R19; accepted and landed 2026-12-23). An assignment removed before it landed has no end day. The return itself is future-plans §16 |
| A benchmark beside a return | Later. The instrument catalog has no index, and an index needs a price history of its own. A fund update of a managed fund prints the rows of its market index as not available until then ([fund-update.md](../features/fund-update.md) R28; accepted 2026-12-29, landed 2026-12-29) |
| The return of one holding, and what each holding or currency added to the total (contribution, attribution) | Later. The stored lines hold the value of each holding per day, so the data is there |
| A return after the Customer's own tax | Not planned. It needs the Customer's tax position; the FIF report and the income summary are what the platform says about tax |
| Risk figures: volatility, drawdown, a ratio | Later, for an account and a Customer. A managed fund has one: a risk indicator from the annualised standard deviation of its weekly returns ([fund-update.md](../features/fund-update.md) R26; accepted 2026-12-29, landed 2026-12-29) |
| Stored returns, and a return frozen at a period close | Later, if a firm's figures must not move (§1.3). Period close already keeps a closed day's prices and rates (closed-day-market-data) |
| Income earned and a fee accrued as part of a value | Not in the first version (Q7, Q8). It would change the stored valuation, not this step |
| A return up to today | Not planned. A return ends at the last final day (valuation-run R4) |
| A scheduled performance report | Built: a schedule names a period ([report-schedule-period.md](../features/report-schedule-period.md), landed 2026-12-08), and a report batch makes one for every Customer it is turned on for ([report-batches.md](../features/report-batches.md), landed 2026-12-09) |
| GST on the advisory fee | An item of its own (advisory-fee-roadmap §6). When it lands, the fee a gross return adds back includes it |
| NZX and Tokyo prices | Unchanged. The known issue stays open |

---

## 8. Questions and recommendations

Every answer is **decided** (2026-12-05), as recommended. The alternatives are kept for the record. The first spec that needs an answer writes it as a rule and may refine it.

| # | Question | Answer | Alternative | First needed by |
| --- | --- | --- | --- | --- |
| Q1 | Which accounts have a return? | Custodial accounts only (M5). An External account answers that it has none | Also the closed days of an External account. This needs a rule for a period that is partly closed | PF1 |
| Q2 | Is a return stored? | No. A read, each time (§1.3) | A daily run that stores a row per account and day, as the advisory fee accrual. It adds a table, a run, a marker and a rule for every later correction | PF1 |
| Q3 | Where in a day is a flow? | Money in at the start of its day, money out at the end: `(value + money out) / (value of the day before + money in) − 1`. It gives a return on the day an account is first funded and on the day it is emptied | Every flow at the end of the day: simpler, and no return on the first day. Every flow at the start: no return on the last day | PF1 |
| Q4 | What is a flow? | The table of §5.2 | — | PF1 |
| Q5 | What is a security flow worth? | The quantity at the price the stored valuation of that day used for the holding. When the account no longer holds the Instrument at the end of the day, the stored price as of that day by the rules of a valuation (account-valuation R9, R11). Never the cost on the leg. No fresh price: the flow has no value, and a period that holds it has no return (refined 2026-12-05, account-performance R9, R18: a bridge across the day would still need the amount of the flow) | The cost on the leg. It is the caller's number and may be years old | PF1 |
| Q6 | What do gross and net mean? | Net: the return as the ledger shows it, after the advisory fee collected. Gross: the same with each advisory fee collected added back as money out. Both are after trade fees, which are a cost of trading and not a fee for advice (§2) | A third figure before trade fees too. It needs the fee of a buy taken back out of the cost of a holding | PF1 |
| Q7 | When does the fee lower the net return? | On the day it is collected. The fee accrued and not collected, and the unpaid advisory fee, are not counted; a waived fee never lowers a return. The report says so | Each day's accrual taken off that day's value. It follows the fee more closely and makes the value of a day in a return differ from the stored valuation | PF1 |
| Q8 | Does income earned and not posted count (valuation-roadmap Q8)? | No. A return follows the stored valuation. The same answer as Q7, so that income and fee are treated alike. A known understatement between an ex-date and its payment, which a period that holds both does not have | Change the valuation itself. Not this step | PF1 |
| Q9 | What does withholding tax do? | RWT and NRWT are the Customer's own tax, paid for them: a flow out, so that two Customers with the same holdings and different tax rates have the same return. Foreign withholding tax is a cost and lowers the return (§2). A working answer until PF1 has read the standard | Every tax leg a cost: simpler, and the return then depends on the Customer's tax rate | PF1 |
| Q10 | Is an adjustment a flow? | Yes, except with the reason `CorporateAction`, which changes a quantity as a split does. A correction should not show as a gain or a loss of the investments | Never a flow: a correction then shows as a return on its day | PF1 |
| Q11 | What does an incomplete day do? | The return runs from the last complete day before it to the next complete day after it as one sub-period by the Modified Dietz method (§2), and the figure is marked as approximate with the days it bridged. A period whose first or last value is incomplete has no return, and says why | No return for any period that holds an incomplete day. One stale price would then cost an account its whole year | PF1 |
| Q12 | When is a return annualised? | Only for a period of more than 365 days, and then both figures are given. The same for the money-weighted return | Always. A month's return turned into a year's is misleading (§2) | PF1 |
| Q13 | How is the money-weighted return worked out? | The internal rate of return with daily flows and a year of 365 days, money in from the start of its day and money out from the end, as Q3 (refined 2026-12-05, account-performance R19). A fixed method, so that the same input gives the same digits: halving between fixed bounds (account-performance R20). When no rate solves it, there is no figure and the answer says so | Modified Dietz over the whole period: one formula, and an approximation | PF1 |
| Q14 | Who sees which figure? | Whoever may read the Account sees every figure, gross and net, the Customer included, as for a valuation (valuation-run R19) | Gross for staff only | PF1 |
| Q15 | In which currency is a Customer's return? | The Tenant's reporting currency as it is at the read, each day and each flow at the stored rate of its own day. The answer and the PDF name the currency. A change of the reporting currency changes a past figure on the next read (valuation-history R9) | A currency the caller names. It needs every pair of rates | PF2 |
| Q16 | Is money moved between a Customer's own accounts a flow? | For the account, yes. For the Customer, no: a transfer or a conversion with both legs on the Customer's Custodial accounts is left out, and what a conversion gained or lost against the rate of the day is part of the return | — | PF2 |
| Q17 | How is the report asked for? | By hand only, as the FIF report, with two dates (performance-report R8–R11: both dates are optional, and a period that cannot be read is refused at the request) | A schedule, once a schedule can say "last month" | PF3 |
| Q18 | Which charts does the report draw? | The three of the mockup of 2026-12-05: the value with the opening value plus net contributions as a reference line, the cumulative time-weighted return, and the return of each month as bars (performance-report R32–R34: of the total, after advisory fees) | Fewer on the first page | PF3 |
| Q19 | One spec for the report and `ReportChart`, or two? | One (performance-report §4.6). The measures of a chart can only be judged on a page of a report, and the builder has no other reader | Two, the builder first. It would be accepted without a page to look at | PF3 |

---

## 9. Recommended order and tracking

Each step depends only on earlier steps.

| Step | Item | Closes | Spec | Status |
| --- | --- | --- | --- | --- |
| 1 | PF1 the return of an account | "Which movements are external flows, and gross or net of fees" (valuation-roadmap §6); "Gross and net of fees in a return" (advisory-fee-roadmap §6); "Income earned but not posted" (account-valuation "Still open") | [account-performance](../features/account-performance.md) | landed 2026-12-05 |
| 2 | PF2 the return of a Customer | "A later fee or performance report that folds should store the currency it used" (valuation-history "Found while writing") | [customer-performance](../features/customer-performance.md) | landed 2026-12-05 |
| 3 | PF3 the performance report | "Which charts the performance report draws, where its tables of figures go, and the measures of its charts" (chart look "Still open"); "The report, the return of each month" (account-performance and customer-performance "Still open") | [performance-report](../features/performance-report.md) | landed 2026-12-06 |
| 4 | PF4 pages | "The deposits, withdrawals and transfers of the period on the account chart" (chart look "Still open"); "A chart of one Customer on the Adviser Portal customer page" (valuation-history "Still open"); "The pages, and the words for net and gross there" (performance-report "Still open"); "The pages" (account-performance and customer-performance "Still open") | [adviser-portal-performance](../adviser-portal/adviser-portal-performance.md), [customer-portal-performance](../customer-portal/customer-portal-performance.md) | landed 2026-12-06 |

Steps 1 to 3 are step 5 of the business roadmap. Step 4 can run beside step 3. Every item of this roadmap has landed.

When step 3 here has landed, step 5 of [future-plans.md](../future-plans.md) §1 is complete on the server, and every step of that roadmap has landed.

---

## 10. Existing documents each item touches

| Document | Change | Item |
| --- | --- | --- |
| [features/account-valuation.md](../features/account-valuation.md), [features/valuation-run.md](../features/valuation-run.md) | A new reader of the stored rows; "income earned but not posted" answered | PF1 |
| [features/advisory-fee-collection.md](../features/advisory-fee-collection.md), [features/trade-fees.md](../features/trade-fees.md) | A reader that tells a fee from other cash | PF1 |
| [features/posting.md](../features/posting.md), [features/accounts.md](../features/accounts.md) | What each type is to a return points to PF1; the read under the Account | PF1 |
| [features/valuation-history.md](../features/valuation-history.md), [features/customers.md](../features/customers.md) | A second reader of the fold; the read under the Customer; "a performance report that folds should store the currency it used" answered | PF2 |
| [features/reports.md](../features/reports.md), [function-plan.md](../function-plan.md) §6 | A sixth catalog report | PF3 |
| [adviser-portal/adviser-portal-chart-look.md](../adviser-portal/adviser-portal-chart-look.md) | The measures of a chart in a PDF, the builder, two rows of "Still open" | PF3, PF4 |
| [adviser-portal/adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md), [adviser-portal/adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md), [customer-portal/customer-portal.md](../customer-portal/customer-portal.md) | The report forms; the returns on the account and Customer pages | PF3, PF4 |
| [valuation-roadmap.md](valuation-roadmap.md) §6, Q8; [advisory-fee-roadmap.md](advisory-fee-roadmap.md) §6 | What they left to step 5: answered | PF1 |
| [domain-model.md](../domain-model.md), [database-design.md](../database-design.md), [api-design.md](../api-design.md), [architecture.md](../architecture.md), [glossary.md](../glossary.md) | With each spec | all |
| [future-plans.md](../future-plans.md) §1 | Points here for step 5 | now |

---

## 11. Sources

Found on 2026-12-05. S1 and S2 are the primary sources and were not read in full for this plan; the summary in §2 comes from S3, from S4 and from the common description of the methods. PF1 read S1 and S2 for Q3, Q6, Q9, Q11 and Q12 on 2026-12-05 and cites the provisions in its rules. PF3 was to read the regulations S4 names. It could not on 2026-12-05: the legislation site refused the fetch, and only the summary of S4 was read ([performance-report.md](../features/performance-report.md) §14). That stays open there.

| Code | Source |
| --- | --- |
| S1 | CFA Institute, *Global Investment Performance Standards (GIPS) for Firms*, 2020: <https://www.gipsstandards.org/wp-content/uploads/2021/03/2020_gips_standards_firms.pdf> |
| S2 | CFA Institute, *GIPS Standards Handbook for Firms*: <https://www.gipsstandards.org/wp-content/uploads/2021/04/gips-standards-handbook-firms.pdf> |
| S3 | CFA Institute, "Overview of the Global Investment Performance Standards" (a summary of S1): <https://www.cfainstitute.org/insights/professional-learning/refresher-readings/2026/overview-of-the-global-investment-performance-standards> |
| S4 | Financial Markets Authority, "Discretionary investment management services", which names regulations 210 and 211 of the Financial Markets Conduct Regulations 2014 for what a provider reports to a retail investor: <https://www.fma.govt.nz/business/services/dims/> |
