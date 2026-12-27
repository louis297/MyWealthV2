---
title: "Fee income report"
status: accepted
language: en
owner: ""
created: 2026-12-10
last_updated: 2026-12-27
related:
  - ../roadmaps/reports-roadmap.md
  - ../roadmaps/advisory-fee-roadmap.md
  - ../future-plans.md
  - reports.md
  - report-schedule-period.md
  - funds-under-management-report.md
  - advisory-fee-accrual.md
  - advisory-fee-collection.md
  - advisory-fee-at-closure.md
  - trade-fees.md
  - orders.md
  - trade-settlement.md
  - bank-reconciliation.md
  - valuation-history.md
  - valuation-run.md
  - account-performance.md
  - customer-performance.md
  - customer-statement.md
  - custody-mode-grouping.md
  - customers.md
  - demo-tenant-seed.md
  - rich-demo-seed.md
  - bff-adviser-portal.md
  - ../adviser-portal/adviser-portal-reports.md
  - ../adr/0017-background-worker.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - managed-funds.md
  - fund-charges.md
  - fund-pricing-errors.md
---

# Fee income report

Item **RP6** of [reports-roadmap.md](../roadmaps/reports-roadmap.md), step 6 of its §9. It answers the four points of RP6 "Also decide": how a period is cut, what brokerage is to the firm, what "by Adviser" means (roadmap **Q10**), and GST. It writes **Q11** as a rule for this report and leaves **Q13** open. It is the second report of the firm about itself, after the Funds Under Management Report, and the first read of fees across a Tenant: charges and accruals are read one Account at a time today.

It has two parts, in this order (roadmap P1: a report prints reads).

- **Fee income**, a read. For a scope and a period of days it gives the advisory fee that the days of the period accrued, what was billed, collected and waived on a day of the period, what was unpaid at the start and at the end, and the trade fees charged, in the Tenant's reporting currency and per currency; the same for each Adviser and for each Customer; the advisory fee charges of the period by the month they are for; and the fees taken from Customers' cash since the first day. `GET /fees/income?from=&to=`.
- **The Fee Income Report**, a tenth entry in the reports catalog ([reports.md](reports.md)), scope `Tenant`: a PDF of that read for the firm and a period, asked for by a TenantAdmin or made by a schedule with a schedule period.

New: route `GET /fees/income`; the Application service and query of §7; a static rule for the unpaid part of a charge at a past instant; catalog report `fee-income` (one row, one script); a form and a schedule form on `/reports` of the Adviser Portal; the tenth grant of the demo tenant. No table, column, permission, problem code, domain event, `TransactionType`, port, job, setting or queue. No write to the ledger. No BFF change and no simulator change.

**Status is `accepted` (2026-12-10), landed 2026-12-10.** It is a build contract. Where the code and its tests are: §13. The twenty points of §11 were confirmed as recommended on 2026-12-10. The docs listed in §12 were changed with the acceptance, and those that change with the code when it landed.

The report was looked at on a page with the rich seed before the slice landed (roadmap P9; §10), and the cost of the read was measured; §10 has the measures and §11 what was found. The sections, the lines and the words of §4.11 are rules. **No rule about a firm's own fee report was read**, because no regulation in the roadmap's §2 speaks of one; the report claims to be the platform's own record (R33). The question of a file of rows beside the PDF (Q13) was not decided by the look: this slice makes the PDF only (§11 point 15), and Q13 stays open in the roadmap.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| What the firm earned in advisory fees over a period | The accruals and the charges of one Account at a time; the totals of one advisory fee run | One read: the fee the days accrued, what was billed, collected and waived, and what was unpaid at each end (R5–R9) |
| What the firm took in cash | The advisory fees and the trade fees as two lines of the movement of funds under management | The same two figures, and their total, beside the rest of the fee (R7, R11) |
| Who owes a fee | A filter on the accounts list | The unpaid fee at the end of the period per currency, per Adviser and per Customer (R8, R12–R15) |
| What became of the fee of a month | The charges of one Account | The charges of the period by the month they are for: billed, collected, waived and unpaid (R16) |
| The fees held in the trust account | The known differences `AdvisoryFees` and `TradeFees` of a bank reconciliation, of the moment it ran | The fees taken from Customers' cash from the first day through the last day of the period, per currency (R17) |
| A report of the firm's fees | None | The Fee Income Report, a PDF for a TenantAdmin, by hand or after each month, quarter, half year or year (R22–R44) |

The rule that distinguishes this slice: every figure is the sum of records the platform already keeps, counted on the day the record says. An accrual counts on the day it is the fee of, a charge on the day it was written, a collection on the day it was booked, a waiver on the day it was made. Nothing is worked out again, and no figure is formed as a remainder. So the unpaid fee at the start, plus what was billed, less what was collected and waived, is the unpaid fee at the end, in every currency, and a report that does not add up is not made.

### 1.1 Worked example

A Tenant with reporting currency NZD, two Advisers and two Customers. Its advisory fee schedules are 1.00 % a year from 0, for NZD and for USD, in effect from 1 May 2026. The figures are made up for the example; the tests use them as written. All days are UTC dates. A stored total is the same every day, to keep the sums short.

| Account | Customer | Adviser | Currency | First day | Stored total of each day | Accrual of each day |
| --- | --- | --- | --- | --- | --- | --- |
| **M1** | Customer B | Ben | NZD | before 1 May 2026 | 182,500.00 | 5.00000000 |
| **N1** | Customer A | Ana | NZD | 11 June 2026 | 365,000.00 | 10.00000000 |
| **U1** | Customer A | Ana | USD | 11 June 2026 | 73,000.00 | 2.00000000 |

Customer A also has an External account. It is in no figure below.

The advisory fee charges, each written by the run of the 2nd of the next month, and what was collected of each:

| Charge | For | Amount | Billed on | Collected | Waived | Unpaid on 3 October |
| --- | --- | --- | --- | --- | --- | --- |
| M1 May | 1–31 May, 31 days | 155.00 | 2 June | 105.00 on 2 June | 50.00 on 15 July | 0.00 |
| M1 June | 1–30 June | 150.00 | 2 July | 150.00 on 2 July | | 0.00 |
| M1 July | 1–31 July | 155.00 | 2 August | 155.00 on 2 August | | 0.00 |
| M1 August | 1–31 August | 155.00 | 2 September | 55.00 on 2 September | | 100.00 |
| M1 September | 1–30 September | 150.00 | 2 October | | | 150.00 |
| N1 June | 11–30 June, 20 days | 200.00 | 2 July | 200.00 on 2 July | | 0.00 |
| N1 July | 1–31 July | 310.00 | 2 August | 310.00 on 2 August | | 0.00 |
| N1 August | 1–31 August | 310.00 | 2 September | 310.00 on 2 September | | 0.00 |
| N1 September | 1–30 September | 300.00 | 2 October | 300.00 on 2 October | | 0.00 |
| U1 June | 11–30 June, 20 days | 40.00 USD | 2 July | 25.00 on 2 July, 15.00 on 10 August | | 0.00 |
| U1 July | 1–31 July | 62.00 USD | 2 August | 62.00 on 10 August | | 0.00 |
| U1 August | 1–31 August | 62.00 USD | 2 September | 62.00 on 2 September | | 0.00 |
| U1 September | 1–30 September | 60.00 USD | 2 October | 60.00 on 2 October | | 0.00 |

The trade fees, each the `Fee` leg of a fill: M1 15.00 on 9 June; N1 25.00 on 14 July and 30.00 on 20 August; U1 12.50 USD on 11 August.

The fold of every day from 30 June to 31 July uses the rate USD → NZD 1.6500, of every day of August 1.7000 and of every day of September 1.6800.

On 3 October 2026 the TenantAdmin reads `GET /fees/income?from=2026-07-01&to=2026-09-30`: 92 days. The opening day is 30 June.

**Per currency**, each row in its own currency:

| Currency | Accrued | Unpaid at the start | Billed | Collected | Waived | Unpaid at the end | Trade fees | Fees taken |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| NZD | 1,380.00 | 50.00 | 1,280.00 | 1,180.00 | 50.00 | 100.00 | 55.00 | 1,235.00 |
| USD | 184.00 | 0.00 | 164.00 | 164.00 | 0.00 | 0.00 | 12.50 | 176.50 |

- NZD accrued: 92 days × (10.00 + 5.00). Billed: the charges written on 2 July, 2 August and 2 September, 200.00 + 310.00 + 310.00 for N1 and 150.00 + 155.00 + 155.00 for M1. Collected: 820.00 from N1 and 150.00 + 155.00 + 55.00 from M1.
- NZD adds up: 50.00 + 1,280.00 − 1,180.00 − 50.00 = 100.00. USD adds up: 0.00 + 164.00 − 164.00 − 0.00 = 0.00.
- Fees taken is collected plus trade fees: 1,180.00 + 55.00, and 164.00 + 12.50.

**The firm, in NZD** (`amounts`):

| Line | Amount | From |
| --- | --- | --- |
| Accrued for the days of the period | 1,688.50 | 1,380.00; USD 62.00 × 1.6500 + 62.00 × 1.7000 + 60.00 × 1.6800 = 308.50 |
| Unpaid at the start (2026-06-30) | 50.00 | M1 May |
| Billed in the period | 1,555.56 | 1,280.00; USD 40.00 × 1.6500 + 62.00 × 1.7000 + 62.00 × 1.6800 = 275.56 |
| Collected in the period | 1,456.31 | 1,180.00; USD 25.00 × 1.6500 + 77.00 × 1.7000 + 62.00 × 1.6800 = 276.31 |
| Waived in the period | 50.00 | M1 May |
| Unpaid at the end (2026-09-30) | 100.00 | M1 August |
| Trade fees charged in the period | 76.25 | 55.00; USD 12.50 × 1.7000 = 21.25 |
| Fees taken in the period | 1,532.56 | 1,456.31 + 76.25 |

In NZD the lines do not add up: 50.00 + 1,555.56 − 1,456.31 − 50.00 = 99.25, not 100.00. The 0.75 is the 15.00 USD of U1's June charge, billed at 1.6500 and collected at 1.7000. Each currency adds up; the report says which lines are sums at different rates (R33).

The movement of funds under management of the same firm and period has `amounts.advisoryFees` 1,456.31, `amounts.tradeFees` 76.25 and `amounts.fees` 1,532.56: the same legs at the same values (R7).

**Per Adviser**, in NZD:

| Adviser | Customers | Accrued | Unpaid at the start | Billed | Collected | Waived | Unpaid at the end | Trade fees | Fees taken |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Ana | 1 | 1,228.50 | 0.00 | 1,095.56 | 1,096.31 | 0.00 | 0.00 | 76.25 | 1,172.56 |
| Ben | 1 | 460.00 | 50.00 | 460.00 | 360.00 | 50.00 | 100.00 | 0.00 | 360.00 |

Each column adds up to the line of the firm. Per Customer the two rows are the same: Customer A is Ana's only Customer and Customer B is Ben's.

**The charges of the period, by the month they are for**, as they are on 3 October:

| Month | Currency | Charges | Billed | Collected | Waived | Unpaid |
| --- | --- | --- | --- | --- | --- | --- |
| 2026-07 | NZD | 2 | 465.00 | 465.00 | 0.00 | 0.00 |
| 2026-07 | USD | 1 | 62.00 | 62.00 | 0.00 | 0.00 |
| 2026-08 | NZD | 2 | 465.00 | 365.00 | 0.00 | 100.00 |
| 2026-08 | USD | 1 | 62.00 | 62.00 | 0.00 | 0.00 |
| 2026-09 | NZD | 2 | 450.00 | 300.00 | 0.00 | 150.00 |
| 2026-09 | USD | 1 | 60.00 | 60.00 | 0.00 | 0.00 |

**Taken from the first day through 30 September:** NZD advisory fees 1,285.00 (105.00 in June and 1,180.00 in the period) and trade fees 70.00; USD advisory fees 164.00 and trade fees 12.50.

What the example shows:

- **Two cuts of one period** (R4, R16). By the day things happened, the quarter was billed for June, July and August: 1,280.00 in NZD. By the month a charge is for, it was billed for July, August and September: 1,380.00 in NZD. Both are on the report, and it says which is which.
- **Accrued is not billed.** N1 accrued 920.00 in the quarter and was billed 820.00 in it, because the charge written in July was for 20 days of June. Over the life of an account the two differ only by the rounding of each charge and by the days a closure leaves unbilled.
- **The unpaid fee is a figure of a day.** The 100.00 at the end is what M1 owed on 30 September. The September charge of 150.00 was written on 2 October, so it is not unpaid at the end of the period; it is in the table of the charges, which is read as it is on 3 October.
- **A waiver counts on the day it was made.** The 50.00 of M1's May charge was unpaid at the start and waived in the period.
- **A collection counts on the day it was booked, whatever charge it was for.** The 15.00 USD of 10 August paid the rest of June's charge.
- **One figure in two reports.** What this read calls collected and trade fees is what the movement of funds under management calls advisory fees and trade fees.
- **The lines of the firm in the reporting currency are sums at different rates.** They are right one by one, and the rows per currency are what adds up.

---

## 2. Scope

**In**

- Domain: a static rule for the unpaid part of an advisory fee charge at a past instant (§5). No new entity
- Application: the service `FeeIncome` and the query `GetFeeIncome`; the binder, the request and schedule side, the content, the PDF and the generator of the report
- Database: one script for the row in `Reports`
- HTTP: `GET /fees/income`
- Infrastructure: the demo seed and `TestSeed` grant the report
- Adviser Portal: the form and the schedule form of the report on `/reports`
- Tests listed in §10

**Out**

- What the firm keeps of the trade fees after the broker's own charge, and any other cost of the firm. The platform does not know what a broker charges the firm (R7)
- How much of the fees is still in the trust account. The platform keeps no record of what the firm moved out (R17). The fee sweep is a later item ([advisory-fee-roadmap.md](../roadmaps/advisory-fee-roadmap.md) §6)
- GST on any fee (advisory-fee-collection R7; trade-fees §2 Out; future-plans §10). Every amount is before GST
- An interest margin as income of the firm (roadmap F4). The platform cannot work it out per Customer
- A fee given back with an adjustment. It is an adjustment in the ledger and is in no figure of this read (§11 "Found while writing")
- A Book-scoped form of the report for an Adviser (roadmap Q11). An Adviser reads the route for their own Customers; the report is the firm's
- A history of which Adviser a Customer was assigned to (roadmap Q10; R14)
- A firm-wide list of advisory fee charges, one row per charge (advisory-fee-collection "Still open"). This read gives sums
- A breakdown by account, by portfolio or by advisory fee schedule; the figures of each month of a long period; an ageing of the unpaid fee
- A file of rows beside the PDF (roadmap Q13; §11 point 15), and a chart
- A page of either portal that shows fee income
- A period of more than 366 days, and a period cut in New Zealand time (roadmap P8)
- A change to an accrual, a charge, a collection, a trade fee, the advisory fee run or the bank reconciliation
- External accounts: they pay no fee on the platform (advisory-fee-roadmap P2). A fee a Customer entered on one is not the firm's
- Delivery of the report to anyone (roadmap Q7)

---

## 3. Stories

1. As a TenantAdmin I read what the firm earned in advisory fees over a quarter, what it billed and collected in it, what it gave up, and what Customers still owed at the end.
2. As a TenantAdmin I read the trade fees the firm charged in the same period, and the total it took from Customers' cash.
3. As a TenantAdmin I read the same for each Adviser and for each Customer, and I see which Customers owe a fee.
4. As a TenantAdmin I see, for each month of the period, how much of that month's fee has been collected by now.
5. As a TenantAdmin I see how much the platform has taken in fees since the first day, so that I can set it against what the firm has moved out of the trust account.
6. As a TenantAdmin I find the report of each month on the Reports page without asking, and I hand it to a board or an accountant.
7. As an Adviser I read the fee income of my own Customers on the route.
8. As a reader I see which figure is missing and why, and I am told when an account is not accrued through the last day.
9. As a developer I add up the charges, the `Fee` Transactions and the accrual rows of each Account of the firm and get the figures the route returns.
10. As an auditor I make the report of a past period again and get the same billed, collected, waived and unpaid figures.
11. As an Adviser I cannot see another Adviser's Customers in the fee income, and a firm cannot see another firm's.

---

## 4. Rules

### 4.1 Access to the read

| ID | Rule |
| --- | --- |
| R1 | **Access.** `GET /fees/income` takes `fees.read`, as it is granted today (trade-fees R3): a TenantAdmin reads the firm, an Adviser the Customers assigned to them now, a SystemAdmin the Tenant named by `tenantId` (required; missing → 400 `errors.TenantId`, unknown → 404). A TenantAdmin or an Adviser who sends `tenantId` → 400. A Customer has no `fees.read` → 403; a Customer reads their own charges under their Account (advisory-fee-collection R27). Missing / dead Bearer → 401, never 302. Policy fail → 403. A disabled current tenant → 403. The route names no Customer and no Adviser, so no id of another Tenant can be sent to it: another firm's figures are in no answer. |

### 4.2 The accounts and the period

| ID | Rule |
| --- | --- |
| R2 | **The accounts.** The Custodial accounts of the Customers in the scope now, whatever the status of the Account or of the Customer: the accounts of the movement of funds under management (funds-under-management-report R2). An External account is never counted. A fund account is a Custodial account of no Customer and is never counted: fee income and the Fee Income Report have no line for a managed fund ([managed-funds.md](managed-funds.md) R35; accepted and landed 2026-12-25). A closed account stays: its charges, its collections and its trade fees are income of the period they fell in. The management fee of the firm's funds is a part of its own, beside the accounts: R45 (accepted 2026-12-26, landed 2026-12-26). |
| R3 | **The period.** `from` and `to` are days (`yyyy-MM-dd`), inclusive, both required: 400 `errors.From`, `From is required.`; 400 `errors.To`, `To is required.` Not a date → 400 `errors.From` / `errors.To`. `to` after the last final day (valuation-run R4) → 400 `errors.To`, `Fee income can be read only up to the day before yesterday.` `from` after `to` → 400 `errors.From`. More than 366 days → 400 `errors.From`, `A period covers at most 366 days.` There is no earliest date. The period is kept as it was asked for. `dayCount` is the number of days from `from` to `to`. The **opening day** is the day before `from`; the closing day is `to`. |

### 4.3 What is counted, and on which day

| ID | Rule |
| --- | --- |
| R4 | **The day of each record.** A period is cut by the day each record says, a UTC date (roadmap P8). An advisory fee accrual belongs to its `date`, the day it is the fee of, not to the day the run stored it (advisory-fee-accrual R16). An advisory fee charge is **billed** on the UTC date of its `chargedAt`. A collection belongs to the day of its `Fee` Transaction, and a trade fee to the day of its Transaction (account-performance R6). A waiver belongs to the UTC date of its `waivedAt`. Each of these times is written once and never changes. |
| R5 | **`accrued`.** The sum of the amounts of the accrual rows of the accounts of R2 whose day is from `from` to `to`, with 8 decimals. Every row counts: one whose day was incomplete (advisory-fee-accrual R15), one that is billed, one that is not billed yet, and one that will never be billed because a closure completed after it (advisory-fee-collection R6). It is what the days of the period earned by the schedules, before the rounding of any charge. A day with no row earned nothing: no schedule, a value of 0, a closing or a Closed account. |
| R6 | **`billed` and `waived`.** `billed` is the sum of `amount` of the charges of the accounts of R2 that were billed on a day from `from` to `to`, whatever days a charge is for. `waived` is the sum of `waivedAmount` of the charges that were waived on a day from `from` to `to`, whenever the charge was billed; a waiver a closure made (advisory-fee-at-closure R7) counts like one by hand. |
| R7 | **`collected`, `tradeFees` and `taken`.** They are sums over the legs of funds-under-management-report R6 for the accounts of R2 and the period: `collected` the legs with the effect `AdvisoryFee` (a `Fee` leg of fee kind `Advisory`), `tradeFees` the legs with the effect `TradeFee` (a `Fee` leg of fee kind `Brokerage`), each as a positive amount, by account-performance R23. A reversed trade fee lowers `tradeFees` on the day of its Reversal (trade-fees R19); a collection is never reversed (advisory-fee-collection R12). `taken = collected + tradeFees`: what was taken from Customers' cash as a fee in the period. A trade fee is counted as the firm charged it. What a broker charged the firm for the trade is not on the platform, so `tradeFees` is not what the firm kept. |
| R8 | **The unpaid fee at an end.** The unpaid part of a charge at the end of a day `T` is `0` when the charge was billed after `T`; otherwise its `amount`, less the amounts of its collections booked on or before `T`, less its `waivedAmount` when it was waived on or before `T`. `unpaidAtStart` is the sum of the unpaid parts of the charges of the accounts of R2 at the end of the opening day, `unpaidAtEnd` at the end of `to`. It is the unpaid advisory fee of the accounts (advisory-fee-collection R15) as it was on that day, worked out from the charges and their collections: no balance of a past day is stored. |
| R9 | **A currency adds up.** For the accounts of R2 in one currency: `unpaidAtStart + billed − collected − waived = unpaidAtEnd`, exactly. It holds because a charge only falls by a collection or a waiver (advisory-fee-collection R5), each with its time. The accrued fee is not part of it: an accrual is no money owed until a charge bills it (advisory-fee-accrual R31). |

### 4.4 The reporting currency

| ID | Rule |
| --- | --- |
| R10 | **The value of an amount.** As customer-performance R12 and R13: the amount in the reporting currency at the rate of the row that the fold of a day uses for the Account's currency, rounded away from zero; the amount itself when the Account's currency is the reporting currency. The day is the day of the record (R4): the day of an accrual row, the day a charge was billed, the day of a leg, the day of a waiver. The unpaid part of a charge at an end is valued at the row of that end, the opening day or `to`. A value has the decimal places of the reporting currency, and the value of an accrual row has 8. An amount has no value when its currency is not `Folded` on its day (`NoRate`, `StaleRate`); an amount of 0 has the value 0 in any currency, so a charge billed after the opening day, whose unpaid part there is 0, never makes `unpaidAtStart` `null`. The row of a currency on a day does not depend on the scope, so an amount has the same value in the firm's figures, in its Adviser's and in its Customer's, and a leg has the value it has in the movement of funds under management. The reporting currency is the Tenant's as it is when the read is made (valuation-history R9); the answer names it. |
| R11 | **`amounts`.** `{ accrued, unpaidAtStart, billed, collected, waived, unpaidAtEnd, tradeFees, taken }`, each the sum of the values (R10) of what R5–R8 count. A sum that holds an amount with no value is `null`, and so is `taken` when `collected` or `tradeFees` is `null`. For the same scope and period, `collected`, `tradeFees` and `taken` are `amounts.advisoryFees`, `amounts.tradeFees` and `amounts.fees` of the movement of funds under management (funds-under-management-report R10). The identity of R9 is not claimed for these sums: each amount is valued at the rate of its own day, so with a second currency they can differ by what the rates moved between a bill and its collection. The `amounts` of the firm gain `managementFeeAccrued` and `managementFeePaid`; `taken` does not change. An entry of an Adviser or a Customer has neither ([fund-charges.md](fund-charges.md) R32; accepted 2026-12-26, landed 2026-12-26). |

### 4.5 Per currency, per Adviser and per Customer

| ID | Rule |
| --- | --- |
| R12 | **`currencies`.** One entry per currency in which the accounts of R2 have a figure of R5–R8 or of R17 other than 0, sorted by currency code: `{ currency, accrued, unpaidAtStart, billed, collected, waived, unpaidAtEnd, tradeFees, taken, collectedToDate, tradeFeesToDate, takenToDate, startRate, endRate }`. Every amount is in that currency and none is folded, so none is `null`. `startRate` and `endRate` are the lines of the currency in the fold of the opening day and of `to`, without a total: `{ status, fx }`, `status` one of `Folded`, `NoRate`, `StaleRate` and `fx` `{ rate, date, source }` or `null` (valuation-history R10, R12); for the reporting currency `Folded` with no `fx`. |
| R13 | **`byAdviser`.** For a TenantAdmin and a SystemAdmin: one entry per Adviser of the Tenant who, when the read is made, has a Customer with an entry in `byCustomer`, sorted by the Adviser's name, then id: `{ adviserId, name, customers, amounts }`, `customers` the number of those Customers and `amounts` the amounts of R11 for the accounts of that Adviser's Customers. An Adviser is listed whatever their status. For an Adviser `byAdviser` is empty: their scope is one book, and `amounts` is that entry. A Customer with no Adviser is in `amounts` and in `byCustomer`, and in no entry here. |
| R14 | **The Adviser of now** (roadmap Q10). A Customer counts under the Adviser they are assigned to when the read is made, for every day of the period, as in the movement of funds under management (funds-under-management-report R16). The platform keeps no history of assignments: a Customer who was reassigned takes their whole past to the new Adviser, and the report says so (R33). Every amount is valued on its own (R10), so each figure of the entries adds up to the firm's exactly, when each is given and every Customer has an Adviser. |
| R15 | **`byCustomer`.** One entry per Customer of the scope whose accounts of R2 have a figure of R5–R8 other than 0, sorted by the Customer's name, then id: `{ customerId, name, adviserId, amounts }`. `adviserId` is the Adviser of now or `null`. There is no paging and no limit: a firm with 500 Customers answers 500 entries. A Customer with accounts in two currencies has one entry, in the reporting currency. |

### 4.6 The charges of the period

| ID | Rule |
| --- | --- |
| R16 | **`charges`.** The second cut of the period: by the days a charge is for. It takes the charges of the accounts of R2 whose `periodTo` is from `from` to `to`, whenever they were billed, and groups them by the calendar month of `periodTo` and the currency: `{ month, currency, count, billed, collected, waived, unpaid }`, sorted by month, then currency code. `month` is `yyyy-MM`. `billed`, `collected`, `waived` and `unpaid` are the sums of `amount`, `collectedAmount`, `waivedAmount` and `unpaidAmount` of those charges **as they are when the read is made**, so a charge of the period that was collected after `to` is collected here. Every figure is in its own currency and none is folded. A charge that covers more than one month, after missed runs, counts in the month of its `periodTo`; so does the charge of an account closure, which ends in the middle of a month (advisory-fee-at-closure R4). A month whose charge is not written yet has no entry. |

### 4.7 Fees taken to date

| ID | Rule |
| --- | --- |
| R17 | **`collectedToDate`, `tradeFeesToDate`, `takenToDate`.** On each entry of `currencies`: the sums of R7 over every leg on the accounts of R2 in that currency booked on or before `to`, from the first day there is one. They are what the platform has taken from Customers' cash as fees. That cash was not paid out: it is in the firm's client money account until the firm moves it to its own account, which the firm does by hand (advisory-fee-roadmap D9). The platform keeps no record of such a transfer: the bank's debit line is a statement line that a TenantAdmin ignores with a note (advisory-fee-collection R31; trade-settlement R25). So the read gives what was taken and does not say what is still there. For the firm, `collectedToDate` of a currency is what a bank reconciliation that ran at the end of `to` would list as the known difference `AdvisoryFees` of that currency's client money account. `tradeFeesToDate` is the same reconciliation's `TradeFees` plus the trade fees it lists under another kind, `Trades` or `OtherClientMoneyAccount` (trade-settlement R23). A fund bank account is no client money account: nothing writes a fee leg on a fund account, a bank reconciliation of a fund bank account has neither item, and the three figures have no part for a managed fund ([managed-funds.md](managed-funds.md) R24, R32, R35; accepted and landed 2026-12-25). These three are not folded and are in no entry of `byAdviser` or `byCustomer`. |

### 4.8 Completeness and the item

| ID | Rule |
| --- | --- |
| R18 | **What may still be missing.** `notAccruedAccounts` is the number of accounts of R2 that an advisory fee run would accrue (Open and not closing, advisory-fee-accrual R18), whose first day is on or before `to`, in a currency with an advisory fee schedule whose `effectiveFrom` is on or before `to`, and whose `advisoryFeeAccruedThrough` is `null` or before `to`. While it is above 0, `accrued` is short of the days those accounts are behind, and the rows arrive when a run gets past the cause (advisory-fee-accrual R20). `incompleteAccruals` is the number of accrual rows counted in `accrued` whose `complete` is `false`: days whose fee was worked out on a value with a holding left out, and never worked out again (advisory-fee-accrual R15). Both are counts of now. Neither makes an amount `null`. Two counts more are about the funds: `fundsNotAccrued` and `incompleteFundAccruals` ([fund-charges.md](fund-charges.md) R32; accepted 2026-12-26, landed 2026-12-26). |
| R19 | **Item.** `{ reportingCurrency, from, to, dayCount, amounts, currencies, byAdviser, byCustomer, charges, notAccruedAccounts, incompleteAccruals }`. Every caller who may read the route sees every field. A scope with no account, and a Tenant with no schedule and no trade, answers 200 with amounts of 0, empty lists and counts of 0. The item gains `managedFunds`, `fundsNotAccrued` and `incompleteFundAccruals` ([fund-charges.md](fund-charges.md) R32; accepted 2026-12-26, landed 2026-12-26). |
| R20 | **A read only, and its cost.** It writes nothing, takes no lock, raises no domain event and takes no `Idempotency-Key`. It reads `Accounts`, `Users`, `AccountClosures`, `AdvisoryFeeAccruals`, `AdvisoryFeeCharges`, `AdvisoryFeeSchedules`, `Transactions` with their cash legs and fee details, `FxRates`, and the Tenant's reporting currency. It calls no outside party. The number of queries does not grow with the number of accounts, of Customers, of Advisers or of days. The rows it reads may: one per account and day for the accrual rows of a currency other than the reporting currency, which are valued day by day (R10); the rows of the reporting currency are added up by the database. |
| R21 | **When an answer can change.** A charge, a collection and a waiver are written at the platform time, and a trade fee on an open day of its account, which is always after the last final day (outside-date-booking R6). So none is ever added to a day on or before the last final day (account-performance R28), and for a period, which ends on or before it (R3), `billed`, `collected`, `waived`, `tradeFees`, `taken`, the unpaid fee at each end and the three figures of R17 do not change, in any currency. Read when the fee income is read: the accrual rows, which for an account that is behind are stored later (R18); the reporting currency and the rate rows of the fold, which for a day that is not closed can be stored later (customer-performance R23); the Adviser each Customer is assigned to (R14); which accounts are Custodial now (R2); and `charges`, which is of now by its rule (R16). |

### 4.9 The report in the catalog

| ID | Rule |
| --- | --- |
| R22 | **Catalog row.** Report `fee-income` (PublicId `5d8a2f60-3c1e-4a97-b2d4-9e6f1c7a3baa`), name "Fee Income Report", function "The fees of the firm over a period: the advisory fee accrued, billed, collected, waived and unpaid, and the brokerage charged, per currency, per adviser and per customer.", scope `Tenant`, allowed triggers `["manual","scheduled"]`, active. The script of §6 inserts it when no row has the code. A SystemAdmin grants it per Tenant like any report (reports R3); a new Tenant is not granted it. The function text ends "…, and the management fee of the firm's managed funds." ([fund-charges.md](fund-charges.md) R33; accepted 2026-12-26, landed 2026-12-26). |
| R23 | **Access.** No new permission. As the Funds Under Management Report (funds-under-management-report R23): `reports.tenant.create` to request and to schedule, `reports.tenant.read` to list and download, which only a TenantAdmin holds; an Adviser and a Customer → 403 on a request, a schedule and an execution of it; a SystemAdmin → 403; a report that is not granted or not active → 404; missing / dead Bearer → 401, never 302. An execution is seen by every TenantAdmin of the Tenant. The report is always of the whole Tenant: it names no Adviser (roadmap Q11). The Pricing Error Report has the same access ([fund-pricing-errors.md](fund-pricing-errors.md) R39; accepted 2026-12-27, landed 2026-12-27). |
| R24 | **Parameters of a request.** `{ "from": "2026-07-01", "to": "2026-09-30" }`, both required: 400 `errors.from`, `from is required.`; 400 `errors.to`, `to is required.` A value that is not a date, or of another type → 400 `errors.parameters`, `parameters are not valid.` Any other field → 400 `errors.parameters`, `unknown field.` (reports §6.2). `period` on a request → 400 `errors.period`, `period is for a schedule.` (report-schedule-period R8). Checked with the platform's clock, with the messages of performance-report R10: `to` or `from` after the last final day; `from` after `to`; and more than 366 days → 400 `errors.from`, `A period covers at most 366 days.` The stored snapshot is `{ from, to }`. No `asOf`. |
| R25 | **The last day must be accrued.** After the checks of R24, when the Tenant has an advisory fee schedule whose `effectiveFrom` is on or before `to`, a request is refused unless an advisory fee run of the Tenant with the trigger `Scheduled` or `Manual` that has ended has a through date on or after `to`: 400 `errors.to`, `The advisory fee of the firm is not accrued through {to} yet.` It reads the schedules and the runs and no account. A Tenant with no such schedule is not checked: its report holds trade fees only. An account that a run did not get through is not found here: it is counted in the report (R18). |
| R26 | **The schedule.** A schedule takes `{ "period": "LastMonth" }`, required, with the rules of report-schedule-period R3–R10: no `period` → 400 `errors.period`, `period is required.`; `from` or `to` on a schedule → 400 `errors.period`, `A schedule of this report takes period, not from and to.` When the recurring job fires, the schedule side gives the job the snapshot `{ from, to }` with the first and the last day of the period (report-schedule-period R4, R17). `LastYear` of a leap year is 366 days and is taken. The job checks nothing about the period. A schedule is visible to every TenantAdmin of the Tenant, and the policy of the scope is its whole scope check. |

### 4.10 Generation

| ID | Rule |
| --- | --- |
| R27 | **A period that cannot be read at the job.** The generator binds the snapshot with the clock of its moment (R24) and makes the check of R25. When either refuses, the execution is `Failed`, no file is written, and `ErrorMessage` holds the message of the refusal (report-schedule-period R24). It is what a scheduled run that comes before its period is accrued ends in. A failed run is not tried again; a TenantAdmin asks for the period by hand (report-schedule-period R19). |
| R28 | **What is read.** The generator takes the platform time as `readAt` and reads the fee income of the Tenant for `from` and `to` once, with the scope of a TenantAdmin (R2–R19). It also reads the Tenant's name and the decimal places of the currencies. It reads no accrual, no charge, no Transaction and no rate of its own. |
| R29 | **The report prints the read** (roadmap P1). Every amount, count, rate and date the PDF prints is a field of that one read. The generator adds nothing up, converts nothing and counts nothing. It makes two checks before it writes a file: the row of each currency adds up, `unpaidAtStart + billed − collected − waived = unpaidAtEnd` (R9); and `taken = collected + tradeFees` for each currency and, when the three are given, for the firm. When a check fails, the execution is `Failed` with `The figures of this report do not add up: {which}.` and no file is written. A third check: each row of section 8 adds up, `payableAtStart + accrued − paid = payableAtEnd` ([fund-charges.md](fund-charges.md) R33; accepted 2026-12-26, landed 2026-12-26). |
| R30 | **A read, and one stored copy.** As funds-under-management-report R30: generation writes the result file and the status of its execution and nothing else; the PDF is the only stored copy; the execution has no `asOf`. A later request for the same period is a new execution. It differs from the first only as R21 says (roadmap P7), and the PDF prints what it used: the currency, the rates at each end, the time the figures were read and the day the Advisers were read. |
| R31 | **Status of the report.** `Incomplete` when a figure of `amounts` is `null` or `notAccruedAccounts` is above 0. Otherwise `Complete`. The report is made in each case and its execution is `Succeeded` (roadmap P3). The header and the footer of every page say which, and section 7 says why. An Adviser's or a Customer's row with a figure that is not available, and accrual rows of incomplete days, do not change the status; each is said where it is printed. Times and figures are printed as performance-report R17 says: an instant in UTC as `yyyy-MM-dd HH:mm UTC`, a day as `yyyy-MM-dd`, an amount with its currency's decimal places and a comma between thousands, an amount in the reporting currency without a code and any other with its code, a rate with up to 8 decimal places and no trailing zeros, and a figure the read gives as `null` as "not available". An accrued amount has 8 decimals in the read and is printed rounded to its currency's decimal places, away from zero. It is also `Incomplete` when `fundsNotAccrued` is above 0 ([fund-charges.md](fund-charges.md) R33; accepted 2026-12-26, landed 2026-12-26). |

### 4.11 What the PDF prints

The PDF is built in code with QuestPDF, A4 landscape with margins of 30 points, with the layout and the fonts of the Funds Under Management Report (funds-under-management-report §4.11; reports §9.3). It has a header, seven numbered sections in the order below, and a footer on every page with the Tenant's name, "Fee Income Report, {from} to {to}", "Page {n} of {m}" and, when the status is `Incomplete`, "Incomplete". It has no chart. The words of each sentence and label are those of this section.

| ID | Rule |
| --- | --- |
| R32 | **Header.** The report name; "Tenant: {name}"; "Period: {from} to {to} ({dayCount} days)"; "Generated: {time}. Figures read at: {time}"; "All amounts are in {currency}, the reporting currency of {tenant}, unless a currency code is written beside them. A day is a UTC date."; "Fees are those of the accounts held on the platform. Accounts held elsewhere are in no figure."; and "Status: Complete" or "Status: Incomplete. See section 7." It prints "Tenant: {name}" and not the firm details, as the Funds Under Management Report does (customer-statement R32). |
| R33 | **The fixed sentences.** (a) Under section 1: "Accrued is the advisory fee the days of the period earned. Billed, collected and waived are what was billed, taken from customers' cash and given up on a day of the period, whatever month the fee was for. The fee of a month is billed in the first days of the next month; section 3 shows the charges by the month they are for." and "Brokerage is what the firm charged customers on their trades. What a broker charged the firm for those trades is not on the platform." (b) Under section 1, when `currencies` has a currency other than the reporting currency: "An amount is converted at the exchange rate of its own day, and an unpaid amount at the rate of the day it is stated for, so the lines above need not add up. Each currency adds up in section 2." (c) Under section 3: "As the charges were at {readAt}: a charge that was collected or waived after {to} is shown as collected or waived. A charge counts in the month its days end in. Each row is in its own currency." (d) Under section 4: "A customer counts under the adviser they are assigned to on {date of readAt}, for the whole period. The platform keeps no history of assignments." (e) Under section 6: "The platform takes fees from customers' cash and leaves the money in the firm's trust account. It keeps no record of what the firm has moved out to its own account, so it does not say how much is still there. The bank reconciliation lists the fees taken among its known differences, and a transfer the firm made as an ignored statement line." (f) In section 7, always: "Every amount is before GST. The platform works out no GST."; "An advisory fee that is accrued and not billed, and a fee that is billed and not collected, are in no account balance."; "A fee given back to a customer with an adjustment is not taken off these figures."; "This report is the platform's own record. It is not a report under a regulation, it is not a set of accounts, and it is not advice." Section 8 has sentences of its own: R46 (accepted 2026-12-26, landed 2026-12-26). |
| R34 | **Section 1, "Fee income".** Under the heading "Taken from customers' cash", three lines, each a field of `amounts`: "Advisory fees collected" `collected`; "Brokerage charged" `tradeFees`; "Fees taken in the period" `taken`. Under the heading "The advisory fee", six lines: "Accrued for the days of the period" `accrued`; "Unpaid at the start ({opening day})" `unpaidAtStart`; "Billed in the period" `billed`; "Collected in the period" `collected`, with a minus sign; "Waived in the period" `waived`, with a minus sign; "Unpaid at the end ({to})" `unpaidAtEnd`. Then the sentences (a) and, when it applies, (b). When `managedFunds` has an entry, a third heading "From the firm's managed funds" with two lines: "Management fees accrued for the days of the period" `managementFeeAccrued`, and "Management fees paid in the period" `managementFeePaid` ([fund-charges.md](fund-charges.md) R33; accepted 2026-12-26, landed 2026-12-26). |
| R35 | **Section 2, "By currency".** One row per entry of `currencies`: "Currency"; "Accrued"; "Unpaid at the start"; "Billed"; "Collected"; "Waived"; "Unpaid at the end"; "Brokerage" `tradeFees`; "Fees taken" `taken`. Every amount of a row is in its own currency, with no code. Under the table: "Each row is in its own currency. Unpaid at the start, plus billed, less collected and waived, is unpaid at the end." When `currencies` has a currency other than the reporting currency, a second table "Exchange rates at the start and at the end": for each such currency and each of the opening day and `to`, the day, the currency, the rate, the date and the source of its row, or "not converted (no exchange rate)" or "not converted (exchange rate too old)". With no entry: "No fee in this period." |
| R36 | **Section 3, "Advisory fee charges by billing month".** One row per entry of `charges`: "Month" (`yyyy-MM`); "Currency"; "Charges" `count`; "Billed"; "Collected"; "Waived"; "Unpaid". Under the table the sentences (c). With no entry: "No advisory fee charge is for a month of this period." |
| R37 | **Section 4, "By adviser".** One row per entry of `byAdviser`: "Adviser" `name`; "Customers"; then the eight amounts with the labels of section 2. A last row "The firm" prints the fields of `amounts`, not a sum made by the generator, with no number under "Customers". Under the table the sentence (d) and, when an entry of `byCustomer` has no `adviserId`, "A customer with no adviser is in the line of the firm only." With no entry: "No adviser has a customer with a fee in this period." |
| R38 | **Section 5, "By customer".** One row per entry of `byCustomer`: "Customer" `name`; "Adviser", the `name` of the entry of `byAdviser` with that `adviserId`, or empty; then the eight amounts with the labels of section 2. The section is always printed, with every entry: about forty rows to a page. With no entry: "No customer has a fee in this period." |
| R39 | **Section 6, "Fees taken to {to}".** One row per entry of `currencies`: "Currency"; "Advisory fees collected" `collectedToDate`; "Brokerage charged" `tradeFeesToDate`; "Fees taken" `takenToDate`, each in its own currency. Above the table: "From the first day through {to}." Under it the sentences (e). |
| R40 | **Section 7, "What to know about these figures".** First, when `notAccruedAccounts` is above 0: "{n} account(s) are not accrued through {to}. The accrued fee of this report is short of their days." When a figure of `amounts` is `null`: "An amount of this period could not be converted, so {the labels of the lines} could not be added up. Section 2 has every currency." When one of them is an amount of the managed funds, it ends "Section 2 has every currency, and section 8 every fund." When `incompleteAccruals` is above 0: "{n} day(s) of an account were accrued on a value with a holding left out. Their fee is not worked out again." Then the sentences (f). Two sentences more, when `fundsNotAccrued` and when `incompleteFundAccruals` is above 0 ([fund-charges.md](fund-charges.md) R33; accepted 2026-12-26, landed 2026-12-26). |

### 4.12 Entry points and seeds

| ID | Rule |
| --- | --- |
| R41 | **Adviser Portal, the form.** On `/reports`, the Reports tab of a TenantAdmin lists the report with "The firm" in the column **For** (adviser-portal-reports D52). "Run" shows the form of the Funds Under Management Report (adviser-portal-reports D129): a select "Period" with, for `D` the last final day, "Last month" (selected), "Last quarter", "Last half year" and "Last year", each the latest whole calendar period whose last day is on or before `D`, and "Choose dates", two date inputs, both required, with no date after `D` offered; under it a line with the dates the choice sends. Generate sends `{ reportId, parameters: { from, to } }`, always with both dates. A 400 is shown at the form with the server's message. History shows "{from} to {to}" as the parameters summary. The page contract is [adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md), a new row D130 (§12). |
| R42 | **Adviser Portal, the schedule form.** "New schedule" offers the report by the rule of today. Its form is the period form of adviser-portal-reports D119 with no Customer and no Adviser: the select "Period" with "Last month" selected, "Run on day" from 3 to 28, the time, and Active. It sends `parameters: { period }`. The cron and the cells of the table of schedules are those of D119, with "The firm" in the column **For**. A run on the 3rd comes after the advisory fee run of the 2nd, which accrues the last day of the month and bills the month (advisory-fee-collection R3). |
| R43 | **No other entry point.** An Adviser sees no Tenant-scoped report (adviser-portal-reports D52). The Customer Portal and the Back Office do not change. No page shows the fee income: the read has a route and the report a PDF. |
| R44 | **Grants.** `webapi --seed-demo` and `TestSeed` grant `fee-income` to the demo tenant with the nine reports they grant today (demo-tenant-seed R8): ten grants, by the same rule, so a run on a demo tenant that has nine adds the tenth. Other tenants are not auto-granted. The rich seed does not change and gets no schedule of this report (§9.1). |

### 4.13 The management fee of the managed funds

Added by [fund-charges.md](fund-charges.md) R32 and R33 (accepted 2026-12-26, landed 2026-12-26).

| ID | Rule |
| --- | --- |
| R45 | **`managedFunds`.** One entry per managed fund of the Tenant that has a figure other than 0, whatever its status, sorted by name: `{ managedFundId, name, currency, payableAtStart, accrued, paid, payableAtEnd }`, in the fund's base currency, with 8 decimals and not rounded. `payableAtStart + accrued − paid = payableAtEnd`, exactly. `accrued` counts a day of the period, `paid` a day the fund's `Fee` Transaction or its Reversal is booked on. The two amounts of R11 are the values of those rows and legs, each valued on its own day by R10; the rates read are those of the funds' currencies too. For an Adviser the list is empty and the two amounts and the two counts are 0. The expenses of a fund are in no figure. |
| R46 | **Section 8, "Management fees of managed funds".** Printed only when `managedFunds` has an entry, as is the third heading of section 1, so the report of a firm with no such fee does not change. One row per entry: "Fund"; "Currency"; "Payable at the start"; "Accrued"; "Paid"; "Payable at the end", the accrued and the payable figures with 8 decimals. Its four sentences are in [fund-charges.md](fund-charges.md) R33. It is the last section, so section 7 keeps its number. |

Policies: none added. `fees.read` reads the route; `reports.tenant.create` and `reports.tenant.read` make and read the report.

---

## 5. Domain

| Type | Kind | Change |
| --- | --- | --- |
| `UnpaidAdvisoryFee` | Static rule (new, `src/Domain/AdvisoryFees`) | `At(amount, chargedAt, collections, waivedAmount, waivedAt, instant)`: R8. It reads no clock and no store. With an instant after every time of the charge it gives the charge's own `Unpaid` |
| `AdvisoryFeeCharge`, `AdvisoryFeeAccrual`, `AdvisoryFeeRun`, `TransactionFeeDetail` | Existing | No change. The read sums their fields |
| `LegEffects`, `LegEffect`, `ReturnFlow`, `AccountReturn` | Existing | No change. `AccountReturn.AmountsOf` gives `collected` and `tradeFees` from the legs, as for the movement (R7) |
| `FxFold`, `FoldLine` | Existing | No change. `FxFold.ValueOf` values an amount at the line of its day, with 8 decimals for an accrual row (R10) |
| `SchedulePeriods` | Existing | No change. `Resolve` gives the days of R26 |
| `Report`, `TenantReport`, `ReportSchedule`, `ReportExecution` | Existing | No change. The catalog gains a row, not a type |

```text
one scope S (the firm, or the Customers of one Adviser), reporting currency R, period from..to
  accounts = Custodial accounts of the Customers of S now                                  (R2)
  per currency C, over the accounts in C:
    accrued        = sum of accrual rows with from <= date <= to                            (R5)
    billed         = sum of amount of charges with from <= day(chargedAt) <= to             (R6)
    waived         = sum of waivedAmount of charges with from <= day(waivedAt) <= to        (R6)
    collected      = sum of the AdvisoryFee legs of from..to                                (R7)
    tradeFees      = sum of the TradeFee legs of from..to, a Reversal taken off             (R7)
    unpaidAt(T)    = sum over charges billed on or before T of
                     amount − collections booked on or before T − waived on or before T     (R8)
    unpaidAt(from − 1) + billed − collected − waived = unpaidAt(to)                         (R9)
  in R: each amount at the fold line of its own day; an unpaid part at the line of its end  (R10, R11)
```

Invariants:

- For each currency: `unpaidAtStart + billed − collected − waived = unpaidAtEnd`.
- For each currency, and for `amounts` when the three are given: `taken = collected + tradeFees`.
- For the same scope and period, `collected`, `tradeFees` and `taken` of `amounts` equal `advisoryFees`, `tradeFees` and `fees` of the movement of funds under management.
- The figures of the entries of `byCustomer` add up to those of `amounts`, when each is given; so do those of `byAdviser` when every Customer has an Adviser.
- When no charge was billed, collected or waived after `to`, `unpaidAtEnd` of a currency is the sum of `unpaidAmount` of the charges of its accounts, and `collectedToDate` the sum of their `collectedAmount`.

Domain events: none. Fee income is not an entity and is not stored.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `Reports` | One row, `fee-income` (R22), inserted when no row has the code | None |
| `ReportSchedules`, `ReportExecutions` | none. `ParametersJson` holds `{ period }` on a schedule and `{ from, to }` on an execution | — |

Script: `database/schema/0080_fee_income_report.sql`, or the next free number when it is built.

The read for a scope is: its Custodial accounts with their currency, status, first day and `AdvisoryFeeAccruedThrough`, their Customer and the Customer's Adviser; the open closures of those accounts (R18); the accrual rows of the period, added up per account for the reporting currency and read per account and day for another currency, with the count of incomplete ones; the charges of those accounts that are not fully settled before `from` or were billed, collected or waived since, each with its collections and their `bookedAt`; the `Fee` legs of the period by `AccountFlows` (R7) and, for R17, the sums of the `Fee` legs up to `to` by currency and fee kind; the advisory fee schedules of the Tenant by currency; and the rate rows of each other currency into the reporting currency, once per pair. The unpaid fee at an end needs every charge that had an unpaid part on the opening day or was billed later, which for a firm is the charges of the period and the few older ones still open. No new index is expected: the accrual rows are read through the unique key `(AccountId, AccrualDate)` and the charges through `(TenantId, AccountId, PeriodTo)`. The plans of the accrual query and of the charge query are looked at on the rich seed at scale before the slice lands, and an index is added by this spec's script only if it is needed.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Change |
| --- | --- | --- |
| Service | `FeeIncome` (new, `src/Application/Fees/Income`) | `ForPeriodAsync(tenant, accounts, from, to, byAdviser)`: R2–R19. The accounts with their Customer and Adviser; the accrual rows, the charges with their collections, and the legs of the period; the value of each at the line of its day; the amounts, the entries per currency, per Adviser and per Customer, the charges by billing month, the figures to date and the two counts. The one place fee income is worked out. It names the Tenant itself and reads no current user, so that a `worker` job can call it |
| Service | `AccountFlows` (existing, `src/Application/Performance`) | No change. `ReadForAccountsAsync` gives the legs of R7 with the slices of the movement, so the two reads count the same legs |
| Service | `FoldedDays` (existing, `src/Application/Valuations`) | No change. Fee income is a fourth caller, for `LineOn` of each day from the opening day to `to` |
| Static | `FundsUnderManagementScope` (existing, `src/Application/NetWorth`) | No change to what it answers: the Tenant a caller reads and the Custodial accounts of the scope. Fee income uses it for a TenantAdmin, an Adviser and a SystemAdmin; the name may follow |
| Query | `GetFeeIncome` (new) | R1, R3, R19: finds the Tenant and the scope, checks `from` and `to`, calls the service with `byAdviser` for a TenantAdmin and a SystemAdmin, maps the item |
| Static | `FeeIncomeBinder` (new, `src/Application/Reports/FeeIncome`) | `Code` `fee-income`. A request, a schedule or a stored snapshot → the binding and the snapshot, with the checks of R24 and R26 |
| Static | `TenantAdvisoryFee` (new, `src/Application/Reports`) | `EnsureAccruedThroughAsync(db, tenantId, to)`: R25, beside `TenantValuation` |
| Service | `FeeIncomeReportRequests` (new) | `IScheduledReportRequests` for the code: binds a request and a schedule, makes the check of R25 on a request, and prepares the run of R26 with `SchedulePeriods.Resolve`. No scope check beyond the policy |
| Static | `FeeIncomeReport` (new) | `Build(income, names, snapshot, generatedAt, readAt)` → the content of the PDF as plain records: the header, the seven sections, and every sentence and label of §4.11. It makes the two checks of R29 and returns the failure as data. No I/O. The one place the words of the report are chosen |
| Static | `FeeIncomePdf` (new) | `Render(content)` → the PDF bytes, with QuestPDF. Layout only |
| Service | `FeeIncomeReportGenerator` (new) | `IReportGenerator` for the code: R27, R28, then `Build` and `Render`; a failed check of R29 ends as a refusal with its message. Registered in `AddReports` |
| Command | `RequestReport`, `CreateReportSchedule`, `UpdateReportSchedule`, `DisableReportSchedule`; job `ReportJob` | No change. Each resolves the report's request side or generator by its code (reports §7.1) |
| Seed | `DemoCatalog.ReportCodes` | Gains `fee-income` (R44) |

Where each rule lives:

| Rule | Where |
| --- | --- |
| The day of each record (R4) | `FeeIncome`, with `LedgerDay.Of` for an instant |
| The legs, their effect and their day (R7) | `AccountFlows`, with `LegEffects`; the sums by `AccountReturn.AmountsOf` |
| The unpaid part of a charge at an end (R8) | `UnpaidAdvisoryFee.At` |
| The value of an amount (R10) | `FxFold.ValueOf`, with `FoldedDayRange.LineOn` |
| The sums, the entries and the charges by billing month (R5, R6, R11–R17) | `FeeIncome` |
| Scope (R1, R2) | `FundsUnderManagementScope` |
| The form of the parameters and the checks by the clock (R24, R26) | `FeeIncomeBinder` |
| The last day accrued (R25) | `TenantAdvisoryFee` |
| The status, every sentence and label, the two checks (R29, R31–R40) | `FeeIncomeReport.Build` |
| Pages, tables, the footer | `FeeIncomePdf` |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/fees/income` | `fees.read` | 200 item | 400 / 401 / 403 / 404 |
| POST | `/reports/request` | `reports.tenant.create` | 202 `{ "id" }` | 400 / 401 / 403 / 404 |
| POST | `/reports/schedules` | `reports.tenant.create` | 201 `{ "id" }` with `{ period }` | 400 / 403 / 404 |
| PUT | `/reports/schedules/{id}` | `reports.tenant.create` | 204 | 400 / 403 / 404 / 409 |
| GET | `/reports/executions`, `/reports/executions/{id}` | `reports.tenant.read` | 200, `parameters` `{ from, to }`, no `asOf` | as reports §8 |
| GET | `/reports/executions/{id}/download` | `reports.tenant.read` | 200 `application/pdf` | 403 / 404 / 409 |

`/fees/income` is a route of its own under the `/fees` namespace prefix, as `/fees/trade-schedules`, `/fees/advisory-schedules` and `/fees/advisory-runs` are. There is still no `GET /fees`.

### 8.1 Bodies

`GET /fees/income?from=2026-07-01&to=2026-09-30`, the TenantAdmin of §1.1, read on 3 October 2026:

```json
{
  "reportingCurrency": "NZD",
  "from": "2026-07-01",
  "to": "2026-09-30",
  "dayCount": 92,
  "amounts": {
    "accrued": 1688.50000000,
    "unpaidAtStart": 50.00,
    "billed": 1555.56,
    "collected": 1456.31,
    "waived": 50.00,
    "unpaidAtEnd": 100.00,
    "tradeFees": 76.25,
    "taken": 1532.56
  },
  "currencies": [
    {
      "currency": "NZD",
      "accrued": 1380.00000000, "unpaidAtStart": 50.00, "billed": 1280.00, "collected": 1180.00, "waived": 50.00, "unpaidAtEnd": 100.00,
      "tradeFees": 55.00, "taken": 1235.00,
      "collectedToDate": 1285.00, "tradeFeesToDate": 70.00, "takenToDate": 1355.00,
      "startRate": { "status": "Folded", "fx": null },
      "endRate": { "status": "Folded", "fx": null }
    },
    {
      "currency": "USD",
      "accrued": 184.00000000, "unpaidAtStart": 0.00, "billed": 164.00, "collected": 164.00, "waived": 0.00, "unpaidAtEnd": 0.00,
      "tradeFees": 12.50, "taken": 176.50,
      "collectedToDate": 164.00, "tradeFeesToDate": 12.50, "takenToDate": 176.50,
      "startRate": { "status": "Folded", "fx": { "rate": 1.65, "date": "2026-06-30", "source": "Frankfurter" } },
      "endRate": { "status": "Folded", "fx": { "rate": 1.68, "date": "2026-09-30", "source": "Frankfurter" } }
    }
  ],
  "byAdviser": [
    {
      "adviserId": "<Ana>", "name": "Ana", "customers": 1,
      "amounts": { "accrued": 1228.50000000, "unpaidAtStart": 0.00, "billed": 1095.56, "collected": 1096.31, "waived": 0.00, "unpaidAtEnd": 0.00, "tradeFees": 76.25, "taken": 1172.56 }
    },
    {
      "adviserId": "<Ben>", "name": "Ben", "customers": 1,
      "amounts": { "accrued": 460.00000000, "unpaidAtStart": 50.00, "billed": 460.00, "collected": 360.00, "waived": 50.00, "unpaidAtEnd": 100.00, "tradeFees": 0.00, "taken": 360.00 }
    }
  ],
  "byCustomer": [
    {
      "customerId": "<A>", "name": "Customer A", "adviserId": "<Ana>",
      "amounts": { "accrued": 1228.50000000, "unpaidAtStart": 0.00, "billed": 1095.56, "collected": 1096.31, "waived": 0.00, "unpaidAtEnd": 0.00, "tradeFees": 76.25, "taken": 1172.56 }
    },
    {
      "customerId": "<B>", "name": "Customer B", "adviserId": "<Ben>",
      "amounts": { "accrued": 460.00000000, "unpaidAtStart": 50.00, "billed": 460.00, "collected": 360.00, "waived": 50.00, "unpaidAtEnd": 100.00, "tradeFees": 0.00, "taken": 360.00 }
    }
  ],
  "charges": [
    { "month": "2026-07", "currency": "NZD", "count": 2, "billed": 465.00, "collected": 465.00, "waived": 0.00, "unpaid": 0.00 },
    { "month": "2026-07", "currency": "USD", "count": 1, "billed": 62.00, "collected": 62.00, "waived": 0.00, "unpaid": 0.00 },
    { "month": "2026-08", "currency": "NZD", "count": 2, "billed": 465.00, "collected": 365.00, "waived": 0.00, "unpaid": 100.00 },
    { "month": "2026-08", "currency": "USD", "count": 1, "billed": 62.00, "collected": 62.00, "waived": 0.00, "unpaid": 0.00 },
    { "month": "2026-09", "currency": "NZD", "count": 2, "billed": 450.00, "collected": 300.00, "waived": 0.00, "unpaid": 150.00 },
    { "month": "2026-09", "currency": "USD", "count": 1, "billed": 60.00, "collected": 60.00, "waived": 0.00, "unpaid": 0.00 }
  ],
  "notAccruedAccounts": 0,
  "incompleteAccruals": 0
}
```

A request of the report, and a schedule:

```json
{ "reportId": "5d8a2f60-3c1e-4a97-b2d4-9e6f1c7a3baa", "parameters": { "from": "2026-07-01", "to": "2026-09-30" } }
```

```json
{ "reportId": "5d8a2f60-3c1e-4a97-b2d4-9e6f1c7a3baa", "parameters": { "period": "LastMonth" }, "cron": "0 14 3 * *", "isActive": true }
```

`from` and `to` are dates with no zone ([api-design.md](../api-design.md) §2). An amount has the decimal places of its currency, and an accrued amount 8; `fx.rate` up to 8.

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`, no problem `code`).

| Case | Response |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| The read: a Customer | 403 |
| The read: `tenantId` from a TenantAdmin or an Adviser; missing from a SystemAdmin | 400 `errors.TenantId` |
| The read: an unknown `tenantId` from a SystemAdmin | 404 |
| The read: `from` or `to` missing or not a date; `to` after the last final day; `from` after `to`; more than 366 days | 400 `errors.From` / `errors.To` (R3) |
| The report: an Adviser, a Customer or a SystemAdmin on a request, a schedule or an execution | 403 |
| The report not granted or not active | 404 |
| The report: no `from` or `to` on a request; either after the last final day; `from` after `to`; more than 366 days | 400 `errors.from` / `errors.to` (R24) |
| The report: `from` or `to` not a date; an unknown field | 400 `errors.parameters` |
| The report: `period` on a request | 400 `errors.period`, `period is for a schedule.` |
| The report: the Tenant not accrued through `to`, on a request | 400 `errors.to`, `The advisory fee of the firm is not accrued through {to} yet.` |
| The report: a schedule with no `period`; with `from` or `to`; with a wrong name | 400 `errors.period` (R26, report-schedule-period R9) |

An account that is not accrued through `to`, a currency that is not folded and an accrual of an incomplete day are not errors: the read answers 200 and the report is made and says so (R31). A check of R29 that fails, and a period that cannot be read at the job, are `Failed` executions with a stored message; no route returns the message (reports §8.1).

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

| Portal | Page | Change |
| --- | --- | --- |
| Adviser Portal | `/reports`, the tabs Reports and Schedules, for a TenantAdmin | The form (R41) and the schedule form (R42). Contract: adviser-portal-reports D130 |

No BFF changes: `bff-adviser-portal` proxies `/fees` and `/reports`, so the new route can be reached by a signed-in TenantAdmin or Adviser; no page calls it. `bff-customer-portal` does not proxy `/fees`, and a Customer has no `fees.read`.

### 9.1 Seeds and hosting

- The script runs with the schema applicator on the next start of `webapi` or `worker`. The report is active and granted to nobody.
- The demo tenant on the VPS gets the grant when an operator runs `webapi --seed-demo` again ([deployment.md](../deployment.md) §12). `TestSeed` grants it in Development on the next start.
- The rich seed does not change. Its advisory fee schedules and its Custodial accounts in USD and NZD give the report accrued fees for every stored day, a fold and a row for each Adviser and Customer with an account held on the platform. It starts one advisory fee run on the day it is seeded (rich-demo-seed R30), which bills every complete month of each account in one charge and collects it that day. So a report of a period before the seeding shows the fee the days accrued and nothing billed or collected in the period, with one row in section 3 for the month the charges end in; a period that holds the day of the seeding shows the whole year billed on that day. The worker's daily runs give later months the shape of §1.1. What the report of the rich-seed firm shows is looked at before the slice lands (§10).
- An account that holds an NZX or Tokyo instrument is incomplete on every day in Development ([known issue](../known-issues/eodhd-nz-jp-coverage.md)), so its fee is accrued on the rest of its value. The report of such a firm counts those days in `incompleteAccruals` and says so in section 7; its status does not change.
- No change to AppHost, `compose.yml` or any setting.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4.

| Project | Where | Assert |
| --- | --- | --- |
| Domain.UnitTests | `AdvisoryFees/UnpaidAdvisoryFeeTests` | R8: a charge billed after the instant is 0; billed before it with no collection; with a collection before and one after the instant; waived before and after the instant; an instant after every time gives the charge's `Unpaid`; the charges M1 May and U1 June of §1.1 at 30 June, 31 July and 30 September |
| Application.UnitTests | `Reports/FeeIncome/FeeIncomeBinderTests` | R24, R26: each field and each 400 with its message; 366 days taken and 367 refused; the snapshot of a request, of a schedule and of a run; `period` refused on a request and dates refused on a schedule |
| Application.UnitTests | `Reports/FeeIncome/FeeIncomeReportTests` | R29, R31–R40, on the content, with §1.1 as the fixture: the header; the nine lines of section 1 and the sentences under them, with and without a second currency; a row per currency and the table of rates with each form of a rate; the rows by billing month; the rows by Adviser, the row of the firm and a Customer with no Adviser; the rows by Customer; section 6; each line of section 7; each status; a `null` amount; an accrued amount rounded for the page; each check of R29 failing |
| Application.UnitTests | `Reports/FeeIncome/FeeIncomePdfTests` | The PDF of §1.1 read with PdfPig: the section titles in order, the lines of section 1, the rows of sections 2 to 6, the footer of each page; a name in Chinese characters is printed |
| Application.FunctionalTests | `Fees/FeeIncomeTests` | §1.1 and §8.1 through the route, R2–R17, with the world of §1.1 built by advisory fee runs on a moved clock and stored valuations: every figure of the example; each currency adds up; `collected`, `tradeFees` and `taken` equal `advisoryFees`, `tradeFees` and `fees` of `GET /net-worth/funds-under-management/movement` for the same period; the entries by Adviser and by Customer add up to the firm's; with nothing billed, collected or waived after `to`, `unpaidAtEnd` equals the sum of `unpaidAdvisoryFee` of the accounts; the figures to date; a reversed trade fee lowers `tradeFees`; a reassigned Customer moves to the other Adviser's entry with their whole period (R14); the same read a day later gives the same billed, collected, waived and unpaid figures and other `charges` (R21) |
| Application.FunctionalTests | `Fees/FeeIncomeIncompleteTests` | R10, R11, R18: a collection on a day with no rate gives `collected` and `taken` `null` for the firm and for its Adviser and Customer, and an amount in its currency; an account whose valuation run failed is counted in `notAccruedAccounts`; a closing account and an account with no schedule in its currency are not; an accrual of an incomplete day is counted in `incompleteAccruals`; an account closed in the period keeps its figures, with the charge of its closure in the month it ends in (R16) |
| Application.FunctionalTests | `Fees/FeeIncomeAccessTests` | R1, R3: no Bearer → 401 not 302; a Customer → 403; each 400 of §8.2; a TenantAdmin the firm with `byAdviser`; an Adviser their own Customers and an empty `byAdviser`; a SystemAdmin with and without `tenantId`; the two-tenant fixture: no account, Customer, Adviser or charge of the other Tenant is in any field, and its `tenantId` from a TenantAdmin is a 400 |
| Application.FunctionalTests | `Reports/FeeIncome/RequestFeeIncomeReportTests` | R23–R25: 202 and the snapshot for a TenantAdmin; an Adviser, a Customer and a SystemAdmin → 403; each 400 of §8.2 with its message; a Tenant with a schedule and no run through `to`; a Tenant with no schedule is not checked; the report not granted → 404; the two-tenant fixture: a TenantAdmin of another Tenant does not see the execution (404) |
| Application.FunctionalTests | `Reports/FeeIncome/ScheduleFeeIncomeReportTests` | R26, R27: 201 with `period` and the item of the list; each 400; with a fixed clock, a run on the 3rd has the dates of the month, `Scheduled`, and succeeds; a run before the month is accrued is `Failed` with its message and no file |
| Application.FunctionalTests | `Reports/FeeIncome/GenerateFeeIncomeReportTests` | R28–R31, with the world of §1.1 and an External account with entries: the execution succeeds and the PDF holds the figures of §1.1; no figure of the External account is in it; an account that is behind makes the report `Succeeded` and `Incomplete`; a second run of the same period gives the same sections 1, 2 and 6; the generation writes nothing but its file and its status |
| Infrastructure.IntegrationTests | All of it (the change touches `database/schema/`); `AppliedSchema/ReportsSchemaTests`, `TestSeedReportsTests` | The catalog row of R22; ten grants of the demo tenant and a second run adds none (R44) |
| Adviser Portal | `ReportsPage.test.tsx` | R41, R42: the report is listed for a TenantAdmin and not for an Adviser; each choice of "Period" sends its two dates, with a fixed clock; a 400 at the form; the schedule form sends `period` and the cron of its day |

No Simulator.Tests: the simulator does not change. The new functional fixtures are `[Parallelizable]`. The feature's partition is `Fees` for the read and `Reports` for the report; the change reads the charges and the legs through shared code and changes none, so the partitions of `AdvisoryFees` and `NetWorth` run when their shared types change.

Not asserted by a test: how the report looks on a page, and what the read costs. Before the slice landed, a throwaway test seeded the rich seed at scale 1 (15 Custodial accounts, 25 Customers, 1,907 Transactions, 3,948 accrual rows, 13 advisory fee charges, reporting currency NZD) and read the fee income of the firm and made the report for a quarter (2026-07-01 to 2026-09-30) and for a year (2025-12-08 to 2026-12-08, 366 days). The two PDFs were looked at on a screen. Measured:

| | Quarter | Year |
| --- | --- | --- |
| SQL commands of the read | 19 | 20 |
| Time of the read, first and second | 1,408 ms, 120 ms | 379 ms, 152 ms |
| Time of the generation (the job) | 2,734 ms (the first of the run) | 381 ms |
| Pages | 2 | 3 |

The number of commands does not grow with the days, the accounts, the Customers or the Advisers (R20): the entries per Adviser and per Customer are summed from the same rows. The accrued fee of three rich-seed Customers was checked by hand against their accrual rows for the quarter: the NZD Customer's 675.87764794 is the sum of the rows; the two USD Customers' are the sums of the rows, each valued at the rate of its day. The rich seed has no `Fee` leg in that quarter, so billed, collected and the trade fees were checked on §1.1 by the functional tests, not on the seed.

---

## 11. Locked in this spec

No new ADR. The report follows [ADR 0017](../adr/0017-background-worker.md) as every report does.

| Item | Lock |
| --- | --- |
| The read | Fee income of a scope over a period of at most 366 days: accrued, billed, collected, waived, the unpaid fee at each end, the trade fees and the total taken, in the reporting currency, per currency, per Adviser and per Customer; the charges by billing month; the fees taken to date |
| Accounts | The Custodial accounts of the Customers in scope now, any status. An External account is in no figure |
| The cut | Each record on the day it says: an accrual on its day, a charge on the day it was written, a collection and a trade fee on the day of their Transaction, a waiver on the day it was made. The charges by billing month are a second cut, as they are when read |
| Adds up | Per currency: unpaid at the start + billed − collected − waived = unpaid at the end |
| Value | Each amount at the rate of its own day; an unpaid part at the rate of its end |
| Trade fees | Fee income of the firm as charged. The broker's cost is not on the platform |
| By Adviser | The Adviser a Customer is assigned to when the read is made |
| Route | `GET /fees/income` (`fees.read`): a TenantAdmin the firm, an Adviser their Customers, a SystemAdmin by `tenantId` |
| The report | Catalog code `fee-income`, scope `Tenant`, manual with two required dates and scheduled by a schedule period; the whole Tenant; A4 landscape, seven sections, no chart |
| Tables, permissions, problem codes, events, ports, jobs, settings | None |

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty were confirmed as recommended on 2026-12-10.

1. **One spec for the read and the report** (roadmap Q15, P1). Recommended: as the Funds Under Management Report. The read has no reader but the report yet, and is judged by the lines the report prints. Alternative: the read in a spec of its own, accepted first.
2. **A route under `/fees`, with `fees.read`** (R1). Recommended: `GET /fees/income`. `fees.read` is held by a TenantAdmin, an Adviser and a SystemAdmin and by no Customer, which is who should read a firm's fees, and both the Adviser Portal BFF and the namespace exist. Alternative: `advisory-fee-runs.read`, which leaves the Adviser out; or a route under `/net-worth` with `accounts.read`, which lets a Customer read a "fee income" of themselves.
3. **An Adviser reads the route for their own Customers; the report is the firm's** (R1, R23; roadmap Q11). Recommended: as the movement of funds under management. Every figure an Adviser gets is a sum of charges, accruals and Transactions they can already read one Account at a time. Alternative: a route for a TenantAdmin and a SystemAdmin only; or a second catalog row of scope `Book` now.
4. **A period is cut by the day each record says, and the charges are also shown by the month they are for** (R4, R16; roadmap RP6 "Also decide", which recommends both columns). Recommended: the lines of the report are cut by day, because then every figure of a past period is fixed and the unpaid fee adds up; a second table shows the charges of the period by billing month, as they are now, because "what became of the fee of July" is the question a TenantAdmin asks. Alternatives: by billing period only, which has no fixed answer for a past period and puts a collection in the month of its charge and not of its cash; by day only, which never shows the fee of the last month of the period as billed.
5. **Accrued is counted on the day it is the fee of** (R4, R5). Recommended: it is what the days of the period earned, the nearest figure the platform has to income on an accrual basis. A row is stored two days after its day or later, so by the day it was stored a month would hold the last days of the month before. Alternative: leave the accrued fee out of the report and print billed only.
6. **Every accrual row counts in accrued, also one that will never be billed** (R5). Recommended: the row is the record of what the day earned (advisory-fee-accrual R16), and the rows a closure leaves are at most a few days. The report says that accrued is not billed. Alternative: only the rows that are billed or may still be.
7. **The unpaid fee at an end is worked out from the times of the charges, the collections and the waivers** (R8, R9). Recommended: no balance of a past day is stored, and each of those times is written once, so the figure is fixed and the row of a currency adds up exactly. Alternative: the unpaid fee of now, which is not a figure of the period.
8. **Each amount is valued at the rate of its own day, and an unpaid part at the rate of its end** (R10, R11). Recommended: a collection and a trade fee then have the value they have in the movement of funds under management and in the performance of their Customer, so one figure is the same on every report (roadmap P1). The cost: with a second currency the lines of the firm in the reporting currency do not add up, and the report says so and sends the reader to the rows per currency. Alternative: every amount at the rate of the last day, which adds up to a rounding and makes "collected" differ from the same line of the Funds Under Management Report.
9. **Trade fees are fee income of the firm, as charged** (R7; roadmap RP6 "Also decide"). Recommended: the platform treats them so everywhere: the trade fee schedule is the firm's price list, a settlement pays the broker the principal only (trade-settlement R9), and the fee stays in the trust account as the firm's money (trade-settlement R25). The report prints them on their own line, says that the broker's own charge is not on the platform, and adds the two kinds only in "Fees taken". Alternative: leave the trade fees out, or print them with no total, until a slice records what a broker charges the firm.
10. **By the Adviser of now, said on the page** (R14, R33; roadmap Q10). Recommended: as the roadmap and as the Funds Under Management Report. Alternative: wait for a history of assignments.
11. **By Customer: every Customer with a figure, no limit and no paging** (R15, R38). Recommended: the roadmap asks for fee income by Customer, and the unpaid fee per Customer is what a TenantAdmin acts on. A firm of 500 Customers is about twelve pages, as "Each day" of a year is eight in the Funds Under Management Report. Alternative: the twenty Customers with the highest fees and the twenty who owe most; or rows per account.
12. **The charges by billing month are not folded and are in no row of an Adviser or a Customer** (R16). Recommended: they are figures of now, so they are kept apart from the lines of the period, in one small table. Alternative: the same block on every entry.
13. **Fees taken to date, in place of "still in the trust account"** (R17, R39; roadmap RP6 "the collected fees that are still in the trust account"). Recommended: the platform does not know what the firm moved out, so it prints what it does know, cut at the last day of the period, and says what the figure is and is not. It is the amount the bank reconciliation lists as a known difference. Alternatives: print the items `AdvisoryFees` and `TradeFees` of the newest stored bank reconciliation, which are of the moment that run was made and not of the period; list the debit lines a TenantAdmin ignored in the period, which is where a transfer of fees shows and where a bank charge shows too. The figure is exact only when the fee sweep is built (advisory-fee-roadmap §6).
14. **At most 366 days, both dates required** (R3, R24). Recommended: the limits of the movement of funds under management, and the longest schedule period. Alternative: no limit, since the read has no row per day.
15. **PDF only, and no chart** (§2 Out; roadmap Q13). Recommended: the rows of the report are the answer of the route, as JSON. A file of rows changes the execution and the download, not this report alone, and is decided when the report has been looked at on a page; the table by Customer is the first place a spreadsheet is the better reader. A chart needs the figures of each month, which this read does not give. Alternative: a CSV of `byCustomer` now.
16. **The request and the job refuse a period the advisory fee is not accrued through** (R25, R27). Recommended: without it a report asked for on the 2nd before 13:30 UTC is made with the last days of the month missing from every account. At the job the same refusal is a `Failed` execution with its reason. A Tenant with no schedule is not checked, so a firm that charges trade fees only still gets its report. Alternative: make the report in each case, with the count of R18.
17. **"Tenant: {name}" in the header, and "Last month" first** (R32, R41, R42). Recommended: as the Funds Under Management Report: the report is the firm's own paper, and a firm reads its fees monthly, which is also its billing period. Alternative: the firm details; "Last quarter" first.
18. **No GST, said in one sentence** (R33; roadmap RP6 "Also decide"). Recommended: no fee of the platform carries a GST amount (advisory-fee-collection R7), so the report has none to print. Alternative: wait for the GST item.
19. **The rich seed gets no schedule of this report, and no rows of its own** (R44, §9.1; roadmap P10). Recommended: it holds what the report shows after a few days of the worker. Its one run on the day of seeding makes the first report look unlike a real firm's, which §9.1 says. Alternative: the seed moves the times of its charges and collections back to the 2nd of each month, which is a change to the rich seed.
20. **A waiver a closure made counts as waived, and a closed account keeps its figures** (R2, R6). Recommended: the money given up is the firm's whoever gave it up, and the fee of an account that has left was income of the period it fell in. Alternative: Open accounts only, which makes a past period change when an account closes.

Two glossary terms are new: **Fee income** and **Fee income report**. They are in [glossary.md](../glossary.md).

### Found while writing

- **The platform cannot say how much fee money is still in the trust account.** A transfer the firm makes to its own account is a debit line that a TenantAdmin ignores with a note (advisory-fee-collection R31; trade-settlement R25). Nothing marks that line as a transfer of fees, and the same status holds a bank charge. The roadmap's line for RP6 asks for "the collected fees that are still in the trust account"; R17 gives the fees taken and says why it gives no more.
- **The known difference `TradeFees` is not every trade fee.** It holds the `Fee` legs of the fills of orders that settle through the run's client money account; the fee of a fill of an order with no settlement account, or in a `SetAside` trade settlement, stays in `Trades`, and the fee of an order that settles through another client money account is in `OtherClientMoneyAccount` (trade-settlement R23). `tradeFeesToDate` counts every trade fee, so it can be above the item.
- **A fee given back with an adjustment is in no fee figure.** A wrong fee is corrected with an adjustment (advisory-fee-collection R12), and an adjustment has no reason that names a fee (`EntryError`, `CorporateAction`, `ReconciliationBreak`, `Other`). The charge keeps its `collectedAmount`. The report says so (R33) and does not change it.
- **Accrued and billed differ for three reasons**: the charge of a month is written in the next month; each charge is rounded once (advisory-fee-collection R4); and the rows a completed closure leaves are never billed (advisory-fee-collection R6).
- **A collection can be on a day after the period for a charge of the period**, and before the period's end for a charge of an earlier one. This is why the roadmap asked for two columns.
- **A fill is booked on its outside date and a charge at the platform time.** Both fall after the last final day when they are written (outside-date-booking R6), so no figure of a period changes later except the accrued fee of an account that was behind (R21).
- **An account that changed its custody mode takes its past with it**, as in the movement of funds under management. An account made External leaves the figures with the fees it paid while it was Custodial; an account made Custodial brings in a trade fee that a Customer entered while it was External.
- **The totals of an advisory fee run are per run and per currency** (advisory-fee-collection R30). For the firm, the `collectedAmount` of the runs whose Transactions were booked in a period add up to `collected` of that currency. The report does not print the runs.
- **The glossary entry "Demo seed" names nine report grants.** With this spec there are ten; the entry was put right with the acceptance (§12).
- **The page was not drawn** (roadmap P9). This spec fixes sections, lines and words, and takes the layout from the Funds Under Management Report.

### Found while building

- **Every Customer has an Adviser.** The `Users` table refuses a Customer with no `AdviserId` (`CK_Users_RoleShape`), so a Customer with no Adviser cannot be stored and the sentence of R37 for one never prints today. The read and the report keep the case (R13, R15, R37) for the day the constraint changes. "Found while writing" said a Customer can have no Adviser; that was wrong and is removed.
- **The legs of the period are those of the movement of funds under management.** Fee income reads them with `AccountFlows.ReadForAccountsAsync` and the slices of the movement, which moved to a shared helper (`ScopeFlowSlices`), so a leg booked before an account's first stored day counts on that day in both reads and `collected` and `tradeFees` equal the movement's. The fees taken to date (R17) are one grouped query of the `Fee` legs by currency and fee kind, a Reversal included: `LegEffects.OfCash` reads a `Fee` leg by its fee kind alone.
- **An amount of 0 has the value 0** (R10, now said). Without it, an account in a currency with no rate on the opening day, with a charge billed in the period, made `unpaidAtStart` of the firm `null` by an unpaid part of 0. The rich seed's USD rates start after the opening day of a year to the last final day, and the year shows it: the table of rates prints "not converted (no exchange rate)" at the start and no amount is `null`.
- **The parameters of the two reports of the firm over a period are one binder.** `FirmPeriodBinder` holds the rules of R24 and R26; `FeeIncomeBinder` and `FundsUnderManagementBinder` name their code and call it.
- **A check of R29 that fails ends the execution as `Refused`**, as for the Funds Under Management Report, with its message.
- **The rich seed bills at the moment it is seeded**, which is after the last final day, so no period that can be asked for shows its charges as billed or collected. A year to the last final day shows them in section 3 only, in the month they end in (2026-11), as collected. §9.1 says a period that holds the day of the seeding shows the whole year billed on that day: true from two days after the seeding, once that day is final.
- **The rich seed has one Adviser with Custodial accounts and no trade fee on them**, so its report shows one row by Adviser and no brokerage. The §1.1 world of the tests shows the rest.
- **A section heading can stand alone at the foot of a page** (section 3 of the quarter), as in the Funds Under Management Report: the shared layout of the Performance Report keeps a heading with nothing after it. Not changed here.

Still open, not this slice:

- A file of rows beside a PDF (roadmap Q13)
- The fee sweep, with which the fees still in the trust account become a figure (advisory-fee-roadmap §6)
- What a broker charges the firm, and the margin on a trade
- GST on the advisory fee and on trade fees
- The figures of each month of a long period, with a chart; an ageing of the unpaid fee
- A firm-wide list of advisory fee charges
- A history of Adviser assignments
- A Book-scoped fee report for an Adviser, and a page that shows fee income

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-10), except the rows marked "with the code", which changed when it landed (2026-12-10). Each changed rule says that it is accepted and landed.

| Doc | Change |
| --- | --- |
| [reports-roadmap.md](../roadmaps/reports-roadmap.md) | §9 row 6: accepted. §8: Q10 and Q11 confirmed for RP6, with the rule ids; Q13 stays open, with what this spec decided. RP6: "Amends" and what the spec decided beyond its lines. §1.2: the rows of the reads and of the Adviser of now. §10: the docs RP6 touches |
| [reports.md](reports.md) | Intro: a tenth report. §6 and §6.1: the script, the seeded code and PublicId, triggers `manual` and `scheduled`, a tenth demo grant. §7.1: the parameters `{ from, to }` and, on a schedule, `{ period }`. A new §9.2h "Fee Income Report" that points here. §10: the form on `/reports`. §12 "First reports" and "Triggers in phase". History row |
| [report-schedule-period.md](report-schedule-period.md) | R16: the Fee Income Report takes `period` by this spec. History row |
| [funds-under-management-report.md](funds-under-management-report.md) | R10: `advisoryFees`, `tradeFees` and `fees` are `collected`, `tradeFees` and `taken` of fee income. R23: a third report of scope `Tenant` follows its access. §2 Out, "Found while writing" and "Still open": fee income is this spec. A new §14 "History" with its first row |
| [advisory-fee-accrual.md](advisory-fee-accrual.md) | R16: the rows are also read across a Tenant, by their day. History row |
| [advisory-fee-collection.md](advisory-fee-collection.md) | R5: the times of a charge, of its collections and of its waiver give the unpaid fee of a past day. R31: what the report prints beside the item `AdvisoryFees`. "Still open": the sums across a Tenant exist; a list of charges stays open. History row |
| [trade-fees.md](trade-fees.md) | R23: a trade fee is fee income of the firm, as charged. "Still open": what a broker charges the firm. History row |
| [trade-settlement.md](trade-settlement.md), [bank-reconciliation.md](bank-reconciliation.md) | trade-settlement R25 and bank-reconciliation R10: the fees taken to date of the Fee Income Report are the same legs. bank-reconciliation R22: a third report of scope `Tenant`. History rows |
| [valuation-history.md](valuation-history.md) | §7: `FoldedDays` has a fourth caller. History row |
| [account-performance.md](account-performance.md), [customer-performance.md](customer-performance.md) | account-performance R23 and customer-performance R12: fee income reads the fee legs and values its amounts by the rule of a leg. History rows |
| [customer-statement.md](customer-statement.md) | R32: the Fee Income Report prints "Tenant: {name}". History row |
| [adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md) | Backend prerequisites: a tenth seeded report and the new PublicId. "Tenant-scoped reports": a new row D130, the form of R41 and the schedule form of R42. Tests and "Still open". History row |
| [bff-adviser-portal.md](bff-adviser-portal.md) | §8.3: `GET /fees/income` is under the existing prefix `/fees`. The allow-list does not change. History row |
| [demo-tenant-seed.md](demo-tenant-seed.md) | R8: a tenth grant. History row. With the code: the counts of §1, R12 and §10 |
| [rich-demo-seed.md](rich-demo-seed.md) | §9, the row "Reports": what the report of the rich-seed firm shows; no schedule. History row |
| [deployment.md](../deployment.md) | With the code. §12: the demo seed writes ten report grants |
| [api-design.md](../api-design.md) | §3.1: `fees.read` also reads fee income. §6: a row for fee income under the `/fees` namespace. §7.8: the report `fee-income`, its parameters and its 400 cases. §7.9: the route. Change log |
| [domain-model.md](../domain-model.md) | §8.29: `UnpaidAdvisoryFee`, the unpaid part of a charge at a past instant. §11: a tenth catalog row is data, not a type. Change log |
| [database-design.md](../database-design.md) | §13: the script. §14: the catalog row and a tenth demo grant |
| [architecture.md](../architecture.md) | None. Checked on accept: the report is a folder under `src/Application/Reports` as every report is, the read a folder under `src/Application/Fees`, and neither adds a port, job, queue or setting |
| [function-plan.md](../function-plan.md) | With the code. §3 and §6: ten catalog reports; the Fee Income Report and the read it prints |
| [future-plans.md](../future-plans.md) | §10: the second report of the firm is accepted; GST and the fee sweep stay |
| [advisory-fee-roadmap.md](../roadmaps/advisory-fee-roadmap.md) | §6 "Fee sweep": until it is built, the Fee Income Report prints the fees taken to date |
| [glossary.md](../glossary.md) | "Fee income" and "Fee income report": accepted. "Advisory fee charge", "Unpaid advisory fee", "Trade fee", "Movement of funds under management": point to fee income. "Demo seed": ten report grants |
| [features/README.md](README.md), [../README.md](../README.md) | The status; "Current work" names this spec as the open one |

---

## 13. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| The unpaid part of a charge at a past instant (R8) | `src/Domain/AdvisoryFees/UnpaidAdvisoryFee.cs` | unit `tests/Domain.UnitTests/AdvisoryFees/UnpaidAdvisoryFeeTests.cs` |
| Fee income (R2–R19) | `src/Application/Fees/Income/FeeIncome.cs`; `src/Application/NetWorth/ScopeFlowSlices.cs` (the slices of the movement) | functional `Fees/FeeIncomeTests.cs`, `FeeIncomeIncompleteTests.cs` (with `FeeIncomeWorld.cs`, `FeeIncomeDb.cs`) |
| The route (R1, R3, R19) | `src/Application/Fees/Income/Queries/GetFeeIncome/`, `FeeIncomeDto.cs`, `FeeIncomeMapping.cs`; `src/Application/NetWorth/FundsUnderManagementScope.cs`; `src/Web/Endpoints/FeeIncome.cs` | functional `Fees/FeeIncomeAccessTests.cs` (with the two-tenant test) |
| Catalog row and grants (R22, R44) | `database/schema/0080_fee_income_report.sql`; `src/Infrastructure/Data/DemoCatalog.cs` | integration `AppliedSchema/ReportsSchemaTests.cs`, `TestSeedReportsTests.cs`, `DemoTenantSeedTests.cs`; functional `Reports/GetReportCatalogTests.cs`, `GetTenantReportsTests.cs` |
| Binder, request and schedule (R23–R27) | `src/Application/Reports/FirmPeriodBinder.cs`, `Reports/FeeIncome/FeeIncomeBinder.cs`, `FeeIncomeReportRequests.cs`; `src/Application/Reports/TenantAdvisoryFee.cs` | unit `tests/Application.UnitTests/Reports/FeeIncome/FeeIncomeBinderTests.cs`; functional `Reports/FeeIncome/RequestFeeIncomeReportTests.cs`, `ScheduleFeeIncomeReportTests.cs` |
| Content (R29, R31–R40) | `FeeIncomeReport.cs`, `FeeIncomeContent.cs` | unit `FeeIncomeReportTests.cs`, `FeeIncomeReportSectionsTests.cs` (with `FeeReportFixture.cs`) |
| PDF and generation (R27, R28, R30) | `FeeIncomePdf.cs`, `FeeIncomeReportGenerator.cs`; `src/Application/Reports/CustomerPerformance/CustomerPerformancePdf.cs` (the shared layout) | unit `FeeIncomePdfTests.cs`, `Reports/ReportFontsTests.cs`; functional `Reports/FeeIncome/GenerateFeeIncomeReportTests.cs` |
| Adviser Portal (R41, R42) | `src/AdviserPortal/src/features/reports/FundsUnderManagementGenerate.tsx` (the form of both reports of the firm), `ReportsPage.tsx`, `ReportSchedules.tsx` | `src/features/reports/ReportsPage.test.tsx` (D130) |

---

## 14. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/fee-income-report.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-25 | [managed-funds.md](managed-funds.md) | R2, R17: a fund account is never counted; fee income and the three figures to date have no line for a managed fund. Accepted and landed |
| 2026-12-26 | [fund-charges.md](fund-charges.md) | R2, R11, R18, R19: the management fee of the funds, two amounts and two counts. R22: the function text. R29, R31, R33, R34, R40: a third check, the status, a third heading of section 1 and two sentences of section 7. R45, R46: new, `managedFunds` and section 8. Accepted, landed 2026-12-26 |
| 2026-12-27 | [fund-pricing-errors.md](fund-pricing-errors.md) | R23: a note, the Pricing Error Report has the same access. No rule changed. Accepted, landed 2026-12-27 |
