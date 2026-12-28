---
title: "Funds under management report"
status: accepted
language: en
owner: ""
created: 2026-12-09
last_updated: 2026-12-28
related:
  - ../roadmaps/reports-roadmap.md
  - ../roadmaps/valuation-roadmap.md
  - ../roadmaps/performance-roadmap.md
  - ../future-plans.md
  - reports.md
  - report-schedule-period.md
  - report-batches.md
  - valuation-history.md
  - valuation-run.md
  - account-performance.md
  - customer-performance.md
  - performance-report.md
  - customer-statement.md
  - bank-reconciliation.md
  - net-worth.md
  - custody-mode-grouping.md
  - closed-day-market-data.md
  - internal-transfers.md
  - fx-conversions.md
  - customers.md
  - advisory-fee-collection.md
  - fee-income-report.md
  - demo-tenant-seed.md
  - rich-demo-seed.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adviser-portal/adviser-portal-reports.md
  - ../adviser-portal/adviser-portal-chart-look.md
  - ../adr/0017-background-worker.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - managed-funds.md
  - fund-dealing.md
  - fund-pricing-errors.md
  - fund-tax.md
---

# Funds under management report

Item **RP5** of [reports-roadmap.md](../roadmaps/reports-roadmap.md), step 5 of its §9. It writes the roadmap's **Q10** and **Q11** as rules and answers **Q13** for this report. It is the first report of the firm about itself: of the eight reports before it, seven are about one Customer or one Adviser's book, and one is the print of a bank reconciliation.

It has two parts, in this order (roadmap P1: a report prints reads).

- **The movement of funds under management**, a read. For a scope and a period of days it gives the funds under management at the start and at the end, what Customers paid in and took out, the advisory fees taken and the investment result, in the Tenant's reporting currency and per currency; the same for each Adviser; the number of Customers and accounts at each end; the largest payments in and out; and every day of the period. It is the firm's side of what the performance of a Customer is for one person ([customer-performance.md](customer-performance.md)): the same days, the same legs and the same fold, added up over many Customers, with no return. `GET /net-worth/funds-under-management/movement?from=&to=`.
- **The Funds Under Management Report**, a ninth entry in the reports catalog ([reports.md](reports.md)), scope `Tenant`: a PDF of that read for the firm and a period, with a chart, asked for by a TenantAdmin or made by a schedule with a schedule period.

New: route `GET /net-worth/funds-under-management/movement`; the Application service and query of §7, and a read of the legs of a set of accounts in place of one account at a time; catalog report `funds-under-management` (one row, one script); a form and a schedule form on `/reports` of the Adviser Portal; the ninth grant of the demo tenant. No table, column, permission, problem code, domain event, `TransactionType`, port, job, setting or queue. No write to the ledger. No BFF change and no simulator change.

**Status is `accepted` (2026-12-10), landed 2026-12-10.** It is a build contract. Where the code and its tests are: §13. The eighteen points of §11 were confirmed as recommended on 2026-12-10. The docs listed in §12 were changed with the acceptance, except those that change with the code.

The report was looked at on a page with the rich seed before the slice landed (roadmap P9; §10), and the cost of the read was measured; §4.11 has the measures of the page and §11 what was found. The sections, the lines and the words of §4.11 are rules. The question of a file of rows beside the PDF (Q13) was not decided by the look: this slice makes the PDF only (§11 point 15), and Q13 stays open in the roadmap.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| How the firm's funds under management moved over a period | A chart of the daily total on the Dashboard. Why it moved is on no read | One read: the total at the start and at the end, and between them what was paid in, what was paid out, the advisory fees and the investment result, in lines that add up (R10–R12) |
| The same per currency | The per-currency totals of each day of the series | Per currency: the totals at each end, the payments, what was exchanged from or into another currency, the fees and the result, each row adding up in its own currency (R14) |
| The same per Adviser | The series of an Adviser's Customers, read by that Adviser | One entry per Adviser in the firm's answer, by the Adviser each Customer is assigned to now (R15, R16) |
| Money in and money out of many Customers | The flows of one account or of one Customer | The sums of the scope, and the ten largest payments in and the ten largest out, each with its Customer and its Transaction (R17) |
| A report about the firm | None. The Tenant-scoped report is the print of a bank reconciliation | The Funds Under Management Report, a PDF for a TenantAdmin, by hand or after each month, quarter, half year or year (R22–R45) |
| The legs of many accounts | Read one account at a time, a handful of queries for each | Read for a set of accounts in a number of queries that does not grow with the accounts (R20) |

The rule that distinguishes this slice: the firm's movement is the calculation of a Customer's amounts on a wider set of accounts. Nothing is new but the set, the two breakdowns and the list of the largest payments. A leg has the effect, the day and the value it has in the performance of its Customer, so the firm's figures are the sums of what each Customer's own read shows.

### 1.1 Worked example

A Tenant with reporting currency NZD, two Advisers and two Customers. The figures are made up for the example; the tests use them as written. All days are UTC dates.

- **Customer A**, assigned to Adviser Ana: the Customer of [customer-performance.md](customer-performance.md) §1.1, unchanged. Account **N1** in NZD, created on Monday 15 June 2026, and **U1** in USD, created on Wednesday 17 June, with the ledger T1 to T8, the stored valuations and the rates USD → NZD of that example. The rate rows of 25 to 30 June are missing, so the USD total of 29 and 30 June is not folded.
- **Customer B**, assigned to Adviser Ben: one Custodial account **M1** in NZD, created on Monday 1 June 2026. Its stored valuation of Sunday 14 June is 25,000.00, of Monday 29 June 23,180.00 and of Sunday 5 July 23,410.00, and every stored valuation of it is complete. In the period it has two Transactions: **W1**, a `TransferOut` (a withdrawal paid) of 2,000.00 on Wednesday 24 June, and **F1**, a `Fee` Transaction of the advisory fee run of 10.40 on Thursday 2 July.

Customer A also has an External account. It is in no figure below.

On 8 July 2026 the TenantAdmin reads `GET /net-worth/funds-under-management/movement?from=2026-06-15&to=2026-07-05`. The opening day is Sunday 14 June. On that day only M1 is expected: N1 and U1 did not exist yet.

**The movement, in NZD:**

| Line | Amount | Field | From |
| --- | --- | --- | --- |
| Funds under management at the start (2026-06-14) | 25,000.00 | `start.total` | M1 |
| Paid in | + 63,460.00 | `amounts.moneyIn` | T1 60,000.00; T5 2,000.00 USD × 1.7300 = 3,460.00 |
| Paid out | − 7,000.00 | `amounts.moneyOut` | T6 5,000.00; W1 2,000.00 |
| Investment result before advisory fees | + 1,947.09 | `amounts.gainBeforeAdvisoryFees` | 1,911.58 + 35.51 |
| Advisory fees | − 35.51 | `amounts.advisoryFees` | T7 17.75; T8 4.24 USD × 1.7350 = 7.36; F1 10.40 |
| Funds under management at the end (2026-07-05) | 83,371.58 | `end.total` | NZD 62,262.25; USD 12,145.76 × 1.7380 = 21,109.33 |

The lines add up: 25,000.00 + 63,460.00 − 7,000.00 + 1,947.09 − 35.51 = 83,371.58. The result is `amounts.gain` = 83,371.58 − 25,000.00 − 63,460.00 + 7,000.00 = 1,911.58, which is the 1,501.58 of Customer A (customer-performance §1.1) plus the 410.00 of Customer B (23,410.00 − 25,000.00 + 2,000.00). `amounts.netFlow` is 56,460.00, `amounts.tradeFees` 47.25. One Customer and one account at the start; two Customers and three accounts at the end.

T3, the conversion of 17,000.00 NZD into 9,860.00 USD between N1 and U1, is in no line: it is an internal movement, to Customer A and to the firm alike (R8).

**Per currency**, each row in its own currency:

| Currency | Start | Paid in | Paid out | Exchanged | Result before advisory fees | Advisory fees | End |
| --- | --- | --- | --- | --- | --- | --- | --- |
| NZD | 25,000.00 | 60,000.00 | 7,000.00 | −17,000.00 | 1,290.40 | 28.15 | 62,262.25 |
| USD | 0.00 | 2,000.00 | 0.00 | 9,860.00 | 290.00 | 4.24 | 12,145.76 |

NZD: 25,000.00 + 60,000.00 − 7,000.00 − 17,000.00 + 1,290.40 − 28.15 = 62,262.25. USD: 0.00 + 2,000.00 + 9,860.00 + 290.00 − 4.24 = 12,145.76. The conversion is in "Exchanged" on both rows: to a currency it is money that left or arrived, to the firm it is neither.

**Per Adviser**, in NZD:

| Adviser | Customers (start → end) | Accounts (start → end) | Start | Paid in | Paid out | Result before advisory fees | Advisory fees | End |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Ana | 0 → 1 | 0 → 2 | 0.00 | 63,460.00 | 5,000.00 | 1,526.69 | 25.11 | 59,961.58 |
| Ben | 1 → 1 | 1 → 1 | 25,000.00 | 0.00 | 2,000.00 | 420.40 | 10.40 | 23,410.00 |

Ana's row is the performance of Customer A, figure for figure.

**The largest payments.** In: T1 (15 June, Customer A, N1, 60,000.00) and T5 (22 June, Customer A, U1, 2,000.00 USD, 3,460.00). Out: T6 (29 June, Customer A, N1, 5,000.00) and W1 (24 June, Customer B, M1, 2,000.00).

**The days.** 21 items. Monday 29 June: NZD 38,470.00 + 23,180.00 = 61,650.00, USD 12,050.00 not folded (`StaleRate`), total 61,650.00, `complete` `false`, three accounts; `contributed` is 25,000.00 + 63,460.00 − 2,000.00 − 5,000.00 = 81,460.00. Sunday 5 July: total 83,371.58, complete; `contributed` 81,460.00, and the total less it is the gain, 1,911.58.

What the example shows:

- **The firm's figures are sums of the Customers' own.** Every leg has the value it has in the performance of its Customer, so paid in, paid out and the fees add up exactly, and here the result does too.
- **An internal movement of a Customer is an internal movement of the firm** (R8). The conversion is no payment in any line in NZD; per currency it is what explains why the NZD fell and the USD rose.
- **A start before an account existed.** Ana's Customers had nothing on 14 June: her row starts at 0.00 with no account, and it is complete.
- **Two incomplete days inside the period change no line.** 29 and 30 June have no rate for USD. The start and the end are complete and every payment has a value, so every amount is given. The report lists the two days, and its chart marks them.
- **By the Adviser of now** (R16). Had Customer B been assigned to Ana on 7 July, the whole period of M1 would be in Ana's row.

---

## 2. Scope

**In**

- Domain: no new type. The rule of an internal movement is read for a set of accounts (§5)
- Application: the service `FundsUnderManagementMovement` and the query `GetFundsUnderManagementMovement`; a read of the legs of a set of accounts in `AccountFlows`; the binder, the request and schedule side, the content, the PDF and the generator of the report
- Database: one script for the row in `Reports`
- HTTP: `GET /net-worth/funds-under-management/movement`
- Infrastructure: the demo seed and `TestSeed` grant the report
- Adviser Portal: the form and the schedule form of the report on `/reports`
- Tests listed in §10

**Out**

- A return of the firm or of an Adviser's Customers together, time-weighted or money-weighted ([performance-roadmap.md](../roadmaps/performance-roadmap.md) §7). The read gives amounts and no percentage
- A Book-scoped form of the report for an Adviser (roadmap Q11). An Adviser reads the route for their own Customers; the report is the firm's
- A history of which Adviser a Customer was assigned to (roadmap Q10; R16)
- External accounts, also their stored closed days (R2)
- A file of rows beside the PDF (roadmap Q13; §11 point 15)
- A breakdown by Customer, by account type, by Instrument or by portfolio, and the payments by kind (deposits, securities in, tax withheld)
- Fee income: what was accrued, billed, waived and is unpaid, and the brokerage as income of the firm (roadmap RP6). This read has the advisory fees collected, as a line of the movement. Fee income is [fee-income-report.md](fee-income-report.md) (accepted 2026-12-10, landed 2026-12-10)
- A page of either portal that shows the movement. The Dashboard keeps its chart (adviser-portal-dashboard D107)
- A period of more than 366 days, and a period cut in New Zealand time (roadmap P8)
- A change to `GET /net-worth/funds-under-management`, to either performance read or to any stored valuation
- Delivery of the report to anyone (roadmap Q7)

---

## 3. Stories

1. As a TenantAdmin I read how the firm's funds under management moved over a quarter: what they were at the start and at the end, how much Customers paid in and took out, what the firm took in advisory fees and what the investments did.
2. As a TenantAdmin I read the same for each Adviser, and I see which Advisers gained Customers and funds.
3. As a TenantAdmin I see the largest payments in and out of the period, each with its Customer, so that I can ask about them.
4. As a TenantAdmin I find the report of each month on the Reports page without asking, and I hand it to a board or an auditor.
5. As an Adviser I read the movement of my own Customers on the route.
6. As a reader I see which figure is missing and why, and I get no result for a period that starts or ends on a day that is not fully valued.
7. As a developer I add up the performance of each Customer of the firm for the period and get the figures the route returns.
8. As an auditor I make the report of a past period again and get the same figures, as long as no Customer was reassigned and no rate of an open day was stored later.
9. As an Adviser I cannot see another Adviser's Customers in the movement, and a firm cannot see another firm's.

---

## 4. Rules

### 4.1 Access to the read

| ID | Rule |
| --- | --- |
| R1 | **Access.** `GET /net-worth/funds-under-management/movement` takes `accounts.read` and the scope of the funds under management series (valuation-history R1): a TenantAdmin the firm, an Adviser the Customers assigned now, a Customer their own accounts, a SystemAdmin the Tenant named by `tenantId` (required; missing → 400 `errors.TenantId`, unknown → 404). A TenantAdmin, Adviser or Customer who sends `tenantId` → 400. Missing / dead Bearer → 401, never 302. Policy fail → 403. A disabled current tenant → 403. The route names no Customer and no Adviser, so no id of another Tenant can be sent to it: another firm's figures are in no answer. |

### 4.2 The accounts and the period

| ID | Rule |
| --- | --- |
| R2 | **The accounts.** The Custodial accounts of the Customers in the scope now, whatever the status of the Account or of the Customer: the accounts of valuation-history R4. An External account is never counted, also not for its stored closed days. A fund account is a Custodial account of no Customer: it is never counted, in the series, the movement or the report, whoever asks ([managed-funds.md](managed-funds.md) R35; accepted and landed 2026-12-25). An account is **expected** on a day by valuation-history R6. |
| R3 | **The period.** `from` and `to` are days (`yyyy-MM-dd`), inclusive, both required: 400 `errors.From`, `From is required.`; 400 `errors.To`, `To is required.` Not a date → 400 `errors.From` / `errors.To`. `to` after the last final day (valuation-run R4) → 400 `errors.To`, `The movement of funds under management can be read only up to the day before yesterday.` `from` after `to` → 400 `errors.From`. More than 366 days → 400 `errors.From`, `A period covers at most 366 days.` There is no earliest date. The period is kept as it was asked for: it is not moved to the first day that has money, as the period of a return is (customer-performance R5). `dayCount` is the number of days from `from` to `to`. |
| R4 | **The start and the end.** The **opening day** is the day before `from`; the closing day is `to`. `start` is the opening day and `end` the closing day, each as one day of the funds under management series for the scope (valuation-history R5–R11): `{ date, currencies, total, complete, accounts, incompleteAccounts, missingAccounts }`, and `customers`, the number of Customers with at least one account expected on that day. A day with no expected account has a `total` of 0, no currency, and is complete. |
| R5 | **An incomplete end is shown and not used.** The `total` of a day that is not complete leaves the missing parts out (valuation-history R7). The read gives it as the series does, with `complete` `false` and the reason in the three counts and the status of each currency line. It is never used in a result: R11. |

### 4.3 The flows

| ID | Rule |
| --- | --- |
| R6 | **The legs.** Every cash leg and every security leg on an account of R2 whose day is from `from` to `to`, with the effect of account-performance R7–R11, the day of account-performance R6 and an amount in the Account's currency: the signed amount of a cash leg, and for a security flow the value of account-performance R9. A leg is read whether or not its account is expected on its day. |
| R7 | **What a leg is to a scope.** The effect of a leg to the scope is its effect to its account, except R8. So money in and money out are the external flows of account-performance R7: a deposit, a withdrawal, a migrated balance, a transfer in kind, an adjustment that is not for a corporate action, and RWT or NRWT paid for a Customer. An advisory fee is no flow: it is a line of its own (R10). A deal of units is no money in and no money out ([fund-dealing.md](fund-dealing.md) R21; accepted 2026-12-26, landed 2026-12-26). Nor is a compensation for a pricing error ([fund-pricing-errors.md](fund-pricing-errors.md) R30; accepted 2026-12-27, landed 2026-12-27). Units cancelled for the tax of a managed fund are money out, as tax withheld is, and units issued for a tax credit money in ([fund-tax.md](fund-tax.md) R31; accepted 2026-12-28, landed 2026-12-28). |
| R8 | **An internal movement.** The rule of customer-performance R11, read with the accounts of the scope in place of the accounts of one Customer: a cash leg with the effect `Flow`, of a Transaction of type `InternalTransfer` or `FxConversion` (for a Reversal, the type of its original), whose other cash leg is on another account of the scope, has the effect `Internal`. It is in no amount of R10. On the platform's own rules every transfer and every conversion on a Custodial account is between two Custodial accounts of one Customer (internal-transfers R8; fx-conversions R7, R8), and a Customer has one Adviser, so a leg that is internal to its Customer is internal to the Adviser's Customers and to the firm, and the reverse. The rule is written by the legs, so that a row with its other leg outside the scope stays a `Flow`. Every other `Flow` leg is an external flow, whoever is on the other side: money between a Custodial and an External account of one Customer is a withdrawal or a deposit (internal-transfers R8), and securities that leave one account and arrive in another are a flow out and a flow in. |
| R9 | **The value of a leg.** As customer-performance R12 and R13: the amount in the reporting currency, at the rate of the row the fold of the leg's day uses for the Account's currency, rounded to the decimal places of the reporting currency; the amount itself when the Account's currency is the reporting currency. A leg has no value when its currency is not `Folded` on its day or its amount is none. The row of a currency on a day does not depend on the scope, so a leg has the same value in the firm's figures, in its Adviser's and in the performance of its Customer. The reporting currency is the Tenant's as it is when the read is made (valuation-history R9); the answer names it. |

### 4.4 The amounts

| ID | Rule |
| --- | --- |
| R10 | **Amounts of the period.** In the reporting currency, each a sum over the legs of R6 at their values, as positive amounts, by the rules of account-performance R23 and customer-performance R17: `moneyIn`, `moneyOut` (withholding tax included), `withholdingTax`, `advisoryFees`, `tradeFees`, `income`, `foreignTax` and `fees`, and `netFlow` = `moneyIn − moneyOut`. An `Internal` leg is in none. A reversed leg lowers the sum it was in, except a flow: a flow and its Reversal are money in and money out (account-performance R8). A sum that holds a leg with no value is `null`, and so is `netFlow` or `fees` when a part of it is `null`. For the same scope and period, `advisoryFees`, `tradeFees` and `fees` are `collected`, `tradeFees` and `taken` of fee income: the same legs at the same values ([fee-income-report.md](fee-income-report.md) R7, R11; accepted 2026-12-10, landed 2026-12-10). |
| R11 | **The result.** `gain = end.total − start.total − moneyIn + moneyOut`, and `gainBeforeAdvisoryFees = gain + advisoryFees`. Both are `null` unless `start` and `end` are complete and `moneyIn` and `moneyOut` are given; `gainBeforeAdvisoryFees` also needs `advisoryFees`. So when each is given, `start.total + moneyIn − moneyOut + gainBeforeAdvisoryFees − advisoryFees = end.total`. No result is made from an incomplete day, from a flow counted at 0 or from an older rate (roadmap P3). |
| R12 | **What the result holds.** Everything that changed the value and is not a payment in, a payment out or an advisory fee: the change of prices, income received, trade fees, foreign withholding tax, the change of a rate on the value held in another currency, what a conversion gained or lost against the rate of its day, and the rounding of the fold. `income`, `tradeFees` and `foreignTax` are given beside it as information; they are parts of it and are not taken off it again. What is not counted is account-performance R12: income earned and not posted, and an advisory fee accrued and not collected. An advisory fee is counted on the day its `Fee` leg was booked, wherever the cash is at the bank. |
| R13 | **Not a return.** The read gives no percentage. An amount of the firm over a period is not divided by a value: the return of many Customers together is left out by the performance roadmap, and a sum of money needs no method. |

### 4.5 Per currency

| ID | Rule |
| --- | --- |
| R14 | **`currencies`.** One entry per currency that has a stored total on the opening or the closing day or a leg of R6 in the period, sorted by currency code: `{ currency, startTotal, endTotal, moneyIn, moneyOut, internal, advisoryFees, gain, gainBeforeAdvisoryFees }`, every figure in that currency and none folded. `startTotal` and `endTotal` are the sums of the stored totals of the day (valuation-history R5), 0 with none. `moneyIn`, `moneyOut` and `advisoryFees` are sums of the amounts of the legs on accounts in that currency (R6, R10), `null` when a security flow among them has no value. `internal` is the signed sum of the `Internal` legs on accounts in that currency: the two legs of a transfer cancel, so it is what was exchanged from (below 0) or into (above 0) the currency. `gain = endTotal − startTotal − moneyIn + moneyOut − internal` and `gainBeforeAdvisoryFees = gain + advisoryFees`, both `null` when an account of the scope is incomplete or missing on the opening or the closing day (`incompleteAccounts` or `missingAccounts` above 0), or a sum they need is `null`. A currency needs no rate, so a day that is incomplete only because a currency is not folded leaves these figures as they are. |

### 4.6 Per Adviser

| ID | Rule |
| --- | --- |
| R15 | **`byAdviser`.** For a TenantAdmin and a SystemAdmin: one entry per Adviser of the Tenant who, when the read is made, has a Customer with an account of R2 that is expected on a day from the opening day to `to`, sorted by the Adviser's name, then id. An entry is the movement of R2–R11 for the accounts of that Adviser's Customers: `{ adviserId, name, start, end, amounts }`, `start` and `end` each `{ total, complete, customers, accounts }`. An Adviser is listed whatever their status. For an Adviser and for a Customer `byAdviser` is empty: their scope is one book or one person, and the total is that entry. |
| R16 | **The Adviser of now** (roadmap Q10). A Customer counts under the Adviser they are assigned to when the read is made, for every day of the period, as in the series (valuation-history R4). The platform keeps no history of assignments: a Customer who was reassigned takes their whole past to the new Adviser, and the report says so (R33). The payments and the fees of the entries add up to the firm's exactly (R9). The totals at each end, and so the results, can differ from the firm's by a rounding: each entry folds the sums of its own accounts. |

### 4.7 The largest payments

| ID | Rule |
| --- | --- |
| R17 | **`largestFlows`.** `{ in, out, notValued }`. `in` is the ten legs of R6 with the effect `Flow` and a value above 0 that have the greatest value; `out` the ten with a value below 0 that have the greatest value without its sign. Among equal values the earlier `bookedAt` comes first, then the Transaction id. An item is `{ date, transactionId, type, customerId, customerName, accountId, accountName, adviserId, currency, amount, value, instrumentId, quantity }`: `type` the Transaction's own type (`Reversal` for a Reversal), `amount` in the Account's currency, `value` in the reporting currency, `instrumentId` and `quantity` set on a security flow. A leg with no value is in neither list; `notValued` is how many such legs the period has. Tax withheld, an advisory fee and an internal movement are in neither. A flow and its Reversal can both be listed. |

### 4.8 The days and the item

| ID | Rule |
| --- | --- |
| R18 | **`days`.** One item per day from `from` to `to`, oldest first: the item of the series for the scope (valuation-history R12), `{ date, currencies, total, complete, accounts, incompleteAccounts, missingAccounts }`, and four fields: `moneyIn`, `moneyOut` and `advisoryFees`, the sums of the day at their values, `null` when a leg they hold has none; and `contributed`, `start.total` plus the `moneyIn` less the `moneyOut` of every day from `from` through the day, `null` when `start` is not complete and from the first day whose `moneyIn` or `moneyOut` is `null` (the contributed value of performance-report R4). For the same scope and days the first seven fields are what `GET /net-worth/funds-under-management` answers. There is no paging. |
| R19 | **Item.** `{ reportingCurrency, from, to, dayCount, start, end, amounts, currencies, byAdviser, largestFlows, days }`. `amounts` is `{ moneyIn, moneyOut, netFlow, withholdingTax, advisoryFees, tradeFees, fees, income, foreignTax, gain, gainBeforeAdvisoryFees }`. Every caller who may read the route sees every field. A scope with no account answers 200 with totals of 0, amounts of 0 and empty lists. |
| R20 | **A read only, and its cost.** It writes nothing, takes no lock, raises no domain event and takes no `Idempotency-Key`. It reads `Accounts`, `Users`, `AccountClosures`, `StoredValuations`, `StoredValuationLines`, `Transactions` with their legs and details, `FxRates` and the Tenant's reporting currency, and, for a security flow with no stored line, the stored prices and rates (account-performance R27). It calls no outside party. The number of queries does not grow with the number of accounts or of Customers: the legs of the period are read for the set of accounts at once, and so are the stored lines that value the security flows. It may grow with the number of Advisers and of currencies. Only a security flow with no stored line is valued one at a time. |
| R21 | **When an answer can change.** The stored valuations and the Transactions of a stored day do not change (account-performance R28). Read when the movement is read: the reporting currency (R9); the rate rows of the fold, which for a day that is not closed can be stored later (customer-performance R23); the price of a security flow with no stored line; the Adviser each Customer is assigned to (R16); and which accounts are Custodial now (R2). |

### 4.9 The report in the catalog

| ID | Rule |
| --- | --- |
| R22 | **Catalog row.** Report `funds-under-management` (PublicId `1f4c7a92-8d3e-4b65-9c07-6a2e5d8b3c99`), name "Funds Under Management Report", function "How the funds under management of the firm moved over a period: the value at the start and the end, what customers paid in and took out, the advisory fees and the investment result, per currency and per adviser, with the largest payments and a chart.", scope `Tenant`, allowed triggers `["manual","scheduled"]`, active. The script of §6 inserts it when no row has the code. A SystemAdmin grants it per Tenant like any report (reports R3); a new Tenant is not granted it. |
| R23 | **Access.** No new permission. As the Bank Reconciliation Report (bank-reconciliation R22): `reports.tenant.create` to request and to schedule, `reports.tenant.read` to list and download, which only a TenantAdmin holds; an Adviser and a Customer → 403 on a request, a schedule and an execution of it; a SystemAdmin → 403; a report that is not granted or not active → 404; missing / dead Bearer → 401, never 302. An execution is seen by every TenantAdmin of the Tenant. The report is always of the whole Tenant: it names no Adviser (roadmap Q11). A third report of scope `Tenant`, the Fee Income Report, follows this rule ([fee-income-report.md](fee-income-report.md) R23; accepted 2026-12-10, landed 2026-12-10). |
| R24 | **Parameters of a request.** `{ "from": "2026-04-01", "to": "2026-06-30" }`, both required: 400 `errors.from`, `from is required.`; 400 `errors.to`, `to is required.` A value that is not a date, or of another type → 400 `errors.parameters`, `parameters are not valid.` Any other field → 400 `errors.parameters`, `unknown field.` (reports §6.2). `period` on a request → 400 `errors.period`, `period is for a schedule.` (report-schedule-period R8). Checked with the platform's clock, with the messages of performance-report R10: `to` or `from` after the last final day; `from` after `to`; and more than 366 days → 400 `errors.from`, `A period covers at most 366 days.` The stored snapshot is `{ from, to }`. No `asOf`. |
| R25 | **The last day must be stored.** After the checks of R24, a request is refused when no valuation run of the Tenant that has ended has a through date on or after `to`: 400 `errors.to`, `The accounts of the firm are not valued through {to} yet.` It is the check of a report batch by hand (report-batches R6); it reads the runs and no account. An account that a run failed on is not found here: it is a missing account in the report. |
| R26 | **The schedule.** A schedule takes `{ "period": "LastMonth" }`, required, with the rules of report-schedule-period R3–R10: no `period` → 400 `errors.period`, `period is required.`; `from` or `to` on a schedule → 400 `errors.period`, `A schedule of this report takes period, not from and to.` When the recurring job fires, the schedule side gives the job the snapshot `{ from, to }` with the first and the last day of the period (report-schedule-period R4, R17). `LastYear` of a leap year is 366 days and is taken. The job checks nothing about the period. A schedule is visible to every TenantAdmin of the Tenant, and the policy of the scope is its whole scope check, as for the Bank Reconciliation Report. |

### 4.10 Generation

| ID | Rule |
| --- | --- |
| R27 | **A period that cannot be read at the job.** The generator binds the snapshot with the clock of its moment (R24) and makes the check of R25. When either refuses, the execution is `Failed`, no file is written, and `ErrorMessage` holds the message of the refusal (report-schedule-period R24). It is what a scheduled run that comes before its period is stored ends in. A failed run is not tried again; a TenantAdmin asks for the period by hand (report-schedule-period R19). |
| R28 | **What is read.** The generator takes the platform time as `readAt` and reads the movement of the Tenant for `from` and `to` once, with the scope of a TenantAdmin (R2–R19). It also reads the Tenant's name, the decimal places of the currencies and the symbol of the Instrument of each security flow among the largest payments. It reads no stored valuation, no rate and no Transaction of its own. |
| R29 | **The report prints the read** (roadmap P1). Every amount, count, rate and date the PDF prints, and every point its chart draws, is a field of that one read. The generator adds nothing up, converts nothing and counts nothing. It makes two checks before it writes a file, each only when every figure it needs is given: the six lines of R34 add up to the funds under management at the end; and the row of each currency adds up to its `endTotal` (R36). When a check fails, the execution is `Failed` with `The figures of this report do not add up: {which}.` and no file is written. |
| R30 | **A read, and one stored copy.** As performance-report R15: generation writes the result file and the status of its execution and nothing else; the PDF is the only stored copy; the execution has no `asOf`. A later request for the same period is a new execution. It differs from the first only as R21 says (roadmap P7), and the PDF prints what it used: the currency, the rates at each end and the day the Advisers were read. |
| R31 | **Status of the report.** `Incomplete` when `start` or `end` is not complete, or an amount of the firm is `null`. Otherwise `Complete`. The report is made in each case and its execution is `Succeeded` (roadmap P3). The header and the footer of every page say which, and section 6 says why. An incomplete day inside the period, an Adviser's entry with a missing figure and a largest payment with no value do not change the status; each is said where it is printed. Times and figures are printed as performance-report R17 says: an instant in UTC as `yyyy-MM-dd HH:mm UTC`, a day as `yyyy-MM-dd`, an amount with its currency's decimal places and a comma between thousands, an amount in the reporting currency without a code and any other with its code, a minus sign below 0, a quantity and a rate with up to 8 decimal places and no trailing zeros, and a figure the read gives as `null` as "not available". |

### 4.11 What the PDF prints

The PDF is built in code with QuestPDF, A4 landscape with margins of 30 points, as the Performance Report, with its layout (`CustomerPerformancePdf`): body text 8.5 points; the title 16 points, bold; the header in two columns; each section title 12 points, bold; a heading inside a section 10 points, bold; a table column as wide as its longest cell; the chart in a box of its size, kept whole with its title. Section 1 sets the six lines and the lines under them at the left and the table "Customers and accounts" at the right, with the chart under both, so that the header, section 1 and section 2 fit on the first page. Drawn with the rich seed, the report of a quarter took 5 pages and of a year 11, most of them section 7. The text is Lato, with Noto Sans SC behind it for a name in Chinese or Japanese characters (reports §9.3). It has a header, seven numbered sections in the order below, and a footer on every page with the Tenant's name, "Funds Under Management Report, {from} to {to}", "Page {n} of {m}" and, when the status is `Incomplete`, "Incomplete". The words of each sentence and label are those of this section.

| ID | Rule |
| --- | --- |
| R32 | **Header.** The report name; "Tenant: {name}"; "Period: {from} to {to} ({dayCount} days)"; "Generated: {time}. Figures read at: {time}"; "All amounts are in {currency}, the reporting currency of {tenant}, unless a currency code is written beside them. A day is a UTC date."; "Funds under management are the accounts held on the platform. Accounts held elsewhere are in no figure."; and "Status: Complete" or "Status: Incomplete. See section 6." It prints "Tenant: {name}" and not the firm details: the report is the firm's own paper, not a document for a Customer (customer-statement R32). |
| R33 | **The fixed sentences.** (a) Under section 1: "The investment result is what changed the value and was not paid in, paid out or taken as an advisory fee: prices, income, brokerage, foreign tax and exchange rates." (b) Under section 3: "A customer counts under the adviser they are assigned to on {date of readAt}, for the whole period. The platform keeps no history of assignments." and "A row can differ from the line of the firm by a rounding of an exchange rate." (c) In section 6, always: "Income earned and not yet paid, and advisory fees accrued and not yet collected, are in no figure."; "Money a customer moved between two of their own accounts, or exchanged into another currency, is not paid in or paid out."; "This report is the platform's own record. It is not a report under a regulation, and it is not advice." |
| R34 | **Section 1, "Movement".** Six lines, each a field of the read: "Funds under management at the start ({start.date})" `start.total`; "Paid in" `amounts.moneyIn`; "Paid out" `amounts.moneyOut`, with a minus sign; "Investment result before advisory fees" `amounts.gainBeforeAdvisoryFees`; "Advisory fees" `amounts.advisoryFees`, with a minus sign; "Funds under management at the end ({end.date})" `end.total`. A total of a day that is not complete is printed with "incomplete" after it. Under them: "Net paid in: {netFlow}"; when `withholdingTax` is not 0, "Paid out holds {withholdingTax} of tax withheld and paid for customers."; "In the investment result: income {income}, brokerage {tradeFees}, foreign tax {foreignTax}."; sentence (a). Then a table "Customers and accounts" with the rows "Customers" and "Accounts" and the columns "At the start" and "At the end", from `customers` and `accounts` of `start` and `end`. Then the chart of R35. |
| R35 | **The chart, "Funds under management".** One line chart, drawn by `ReportChart` with the measures of performance-report R31 and the rules of its chart 1 (performance-report R32, R36): 782 points wide and 150 points high. The series is the `total` of each day of `days`, an incomplete day drawn as chart look "Incomplete days" says. The reference line is `contributed` of each day, drawn as steps, and not drawn when it is `null` on a day. End labels: the total of the last day with "Funds under management" under it, and the last contributed value with "Start value plus net money in" under it. Legend, when a day is incomplete: the hollow marker on a short dashed line and "Incomplete day". When no day of the period has an account, the chart is not drawn, and one line says "No funds under management in this period." |
| R36 | **Section 2, "By currency".** One row per entry of `currencies`: "Currency"; "At the start" `startTotal`; "Paid in"; "Paid out"; "Exchanged" `internal`, with its sign; "Result before advisory fees"; "Advisory fees"; "At the end" `endTotal`; then, from the line of that currency in `end.currencies`, "Rate at the end" with the date of its row, and "At the end in {reporting currency}" `value`, or "not converted (no exchange rate)" or "not converted (exchange rate too old)". Every amount of a row is in its own currency, with no code. Under the table: "Each row is in its own currency and adds up on its own. Exchanged is money customers exchanged from or into the currency inside the firm." With one currency, which is the reporting currency: the row, and no sentence about rates. |
| R37 | **Section 3, "By adviser".** One row per entry of `byAdviser`: "Adviser" `name`; "Customers" and "Accounts", each as "{start} → {end}"; "At the start"; "Paid in"; "Paid out"; "Result before advisory fees"; "Advisory fees"; "At the end". A total of a day that is not complete for that Adviser is printed with "incomplete" after it. A last row "The firm" prints the fields of the total, not a sum made by the generator. Under the table the two sentences (b). With no entry: "No adviser has a customer with an account held on the platform in this period." |
| R38 | **Section 4, "Largest payments in and out".** Two tables, "Paid in" from `largestFlows.in` and "Paid out" from `largestFlows.out`, each with: "Date"; "Customer" `customerName`; "Adviser", the `name` of the entry of `byAdviser` with that `adviserId`; "Account" `accountName`; "What", the label of the table below, and for a security flow the quantity and the symbol after it; "Amount", in the Account's currency, with its code when it is not the reporting currency; "Value". An empty table prints "None in this period." When `notValued` is above 0: "{notValued} payment(s) of this period have no value and are not listed." Under the tables: "The ten largest of each. Tax withheld and advisory fees are not listed." |
| R39 | **Section 5, "Exchange rates at the start and at the end".** For each of `start` and `end`, one row per line of its `currencies` other than the reporting currency: the day, the currency, the total in it, the rate, the date and the source of its row, and the value, or the words of R36 for a line that is not folded. Under it: "A payment is converted at the rate of its own day." With no other currency at either end: "None. Every value was in {currency}." Then "Figures read at {time}". |
| R40 | **Section 6, "What to know about these figures".** First, when `start` or `end` is not complete, "Why a figure is missing": for each of the two, "{date}: {reasons}.", with the reasons "{n} account(s) not fully valued", "{n} account(s) not valued yet" and "{currency} not converted (no exchange rate)" or "(exchange rate too old)"; then "No investment result is given for a period that starts or ends on such a day." When an amount is `null` for a leg with no value: "A payment of this period could not be valued, so {the labels of the lines} could not be added up." Then "Days that could not be used", when the period has an incomplete day: one line per run of incomplete days next to each other that have the same reasons, as performance-report R26, and "They change no figure of section 1; the chart marks them." Then the sentences (c). |
| R41 | **Section 7, "Each day".** One row per item of `days`, oldest first: the date; the total; "Accounts"; a note, "Incomplete" for a day that is not complete; "Paid in"; "Paid out"; "Advisory fees"; "Start value plus net money in" (`contributed`). These are the figures of the chart (chart look, "Figures"). The section is always printed: a period of a year is about eight pages of it. |

Labels of "What" in section 4, by `type`:

| `type` | Label |
| --- | --- |
| `TransferIn` | Deposit |
| `TransferOut` | Payment |
| `StockIn` | Securities in |
| `StockOut` | Securities out |
| `Opening` | Opening balance |
| `OpeningHoldings` | Opening holdings |
| `CloseOut` | Close-out |
| `Adjustment` | Adjustment |
| `InternalTransfer` | Transfer |
| `FxConversion` | Currency exchange |
| `Reversal` | Reversal |

### 4.12 Entry points and seeds

| ID | Rule |
| --- | --- |
| R42 | **Adviser Portal, the form.** On `/reports`, the Reports tab of a TenantAdmin lists the report with "The firm" in the column **For** (adviser-portal-reports D52). "Run" shows a select "Period" and, under it, a line with the dates the choice sends, as the statement form does (adviser-portal-reports D120): with `D` the last final day, "Last month" (selected), "Last quarter", "Last half year" and "Last year", each the latest whole calendar period whose last day is on or before `D`, and "Choose dates", two date inputs, both required, with no date after `D` offered. Generate sends `{ reportId, parameters: { from, to } }`, always with both dates. A 400 is shown at the form with the server's message. History shows "{from} to {to}" as the parameters summary. The page contract is [adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md), a new row D129 (§12). |
| R43 | **Adviser Portal, the schedule form.** "New schedule" offers the report by the rule of today. Its form is the period form of adviser-portal-reports D119 with no Customer and no Adviser: the select "Period" with "Last month" selected, "Run on day" from 3 to 28, the time, and Active. It sends `parameters: { period }`. The cron and the cells of the table of schedules are those of D119, with "The firm" in the column **For**. |
| R44 | **No other entry point.** An Adviser sees no Tenant-scoped report (adviser-portal-reports D52). The Customer Portal and the Back Office do not change. No page shows the movement: the read has a route and the report a PDF. |
| R45 | **Grants.** `webapi --seed-demo` and `TestSeed` grant `funds-under-management` to the demo tenant with the eight reports they grant today (demo-tenant-seed R8): nine grants, by the same rule, so a run on a demo tenant that has eight adds the ninth. Other tenants are not auto-granted. The rich seed does not change: its four Advisers, its Custodial accounts in USD and NZD and its year of stored days are what the report shows (rich-demo-seed R9, R10, R19, R30), and it gets no schedule of this report. |

Policies: none added. `accounts.read` reads the route; `reports.tenant.create` and `reports.tenant.read` make and read the report.

---

## 5. Domain

| Type | Kind | Change |
| --- | --- | --- |
| `LegEffects` | Static rule (existing, `src/Domain/Performance`) | No new rule. `ForCustomer` is called with "the other cash leg is on another account of the set that is measured", which for a Customer is what it is today (R8). The name may follow |
| `LegEffect`, `ReturnFlow`, `ReturnAmounts`, `AccountReturn` | Existing | No change to a formula. The sums of R10 and the days of R18 are those `AccountReturn.Compute` works out for a Customer; the movement takes them and no return |
| `FxFold`, `FoldLine`, `FoldedTotal`, `ValuationRules` | Existing | No change |
| `SchedulePeriods` | Existing | No change. `Resolve` gives the days of R26 |
| `Report`, `TenantReport`, `ReportSchedule`, `ReportExecution` | Existing | No change. The catalog gains a row, not a type |

```text
one scope S (the firm, or the Customers of one Adviser), reporting currency R, period from..to
  accounts    = Custodial accounts of the Customers of S now                              (R2)
  start, end  = the folded day of from − 1 and of to, for accounts                        (R4)
  one leg on account A (currency C) on day d, from <= d <= to
    effect = account-performance R7; Internal when a transfer or a conversion
             has its other leg on an account of S                                         (R8)
    value  = customer-performance R12, with the row of C on d                             (R9)
  moneyIn, moneyOut, advisoryFees, ... = sums of values by effect                         (R10)
  gain   = end.total − start.total − moneyIn + moneyOut, when both ends are complete      (R11)
  per currency C: gain_C = endTotal_C − startTotal_C − moneyIn_C + moneyOut_C − internal_C (R14)
```

Invariants:

- With every figure given: `start.total + moneyIn − moneyOut + gainBeforeAdvisoryFees − advisoryFees = end.total`.
- For each currency, with every figure given: `startTotal + moneyIn − moneyOut + internal + gainBeforeAdvisoryFees − advisoryFees = endTotal`.
- A scope of one Customer has the amounts of the performance of that Customer for the same period, when that read does not move its `from` (customer-performance R5).
- The `moneyIn`, `moneyOut` and `advisoryFees` of the entries of `byAdviser` add up to those of the firm, when each is given.
- An `Internal` leg is in no amount in the reporting currency.
- No result is given for a period whose opening or closing day is not complete.

Domain events: none. A movement is not an entity and is not stored.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `Reports` | One row, `funds-under-management` (R22), inserted when no row has the code | None |
| `ReportSchedules`, `ReportExecutions` | none. `ParametersJson` holds `{ period }` on a schedule and `{ from, to }` on an execution | — |

Script: `database/schema/0079_funds_under_management_report.sql`, or the next free number when it is built.

The read for a scope is: its Custodial accounts with `Created`, `Status`, `Currency`, their Customer and the Customer's Adviser, and the `CompletedAt` of the latest completed closure of each Closed one; per day and currency the sum of `Total` of the stored valuations of those accounts, with the number stored and the number incomplete, from the opening day to `to`, by `(TenantId, ValuationDate)` (the index of valuation-run §6.1), and the same for the opening and the closing day per Adviser; the rate rows of each other currency into the reporting currency, once per pair; the cash legs and the security legs of the Transactions booked in the period on those accounts, with their fee, tax and adjustment details and the type of the original of a Reversal; and the stored lines of the days and Instruments of the security flows. No new index was added: on the rich seed at scale 1 the whole read of a year took 22 commands and under half a second (§10).

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Change |
| --- | --- | --- |
| Service | `AccountFlows` (existing, `src/Application/Performance`) | Gains `ReadForAccountsAsync(accounts, from, to)`: the legs of account-performance R6–R11 for a set of Custodial accounts of one Tenant, each with its account, in the number of queries R20 allows. A leg booked before the first stored day of its account counts on that day, as today. `ReadAsync` for one account answers as before |
| Service | `FoldedDays` (existing, `src/Application/Valuations`) | No change to what it answers. The movement is a third caller, for the scope and for the accounts of each Adviser |
| Service | `FundsUnderManagementMovement` (new, `src/Application/NetWorth`) | `ForPeriodAsync(tenant, scope, from, to, byAdviser)`: R2–R19. The accounts with their Customer and Adviser; `FoldedDays` from the opening day; the legs of the set, `LegEffects` for a set and `FxFold.ValueOf` for each leg; the amounts and the days; the entries per currency and per Adviser; the largest payments. The one place the movement is worked out. It names the Tenant itself and reads no current user, so that a `worker` job can call it |
| Query | `GetFundsUnderManagementMovement` (new) | R1, R3, R19: finds the Tenant and the scope as `GetFundsUnderManagement` does, checks `from` and `to`, calls the service with `byAdviser` for a TenantAdmin and a SystemAdmin, maps the item |
| Static | `FundsUnderManagementBinder` (new, `src/Application/Reports/FundsUnderManagement`) | `Code` `funds-under-management`. A request, a schedule or a stored snapshot → the binding and the snapshot, with the checks of R24 and R26 |
| Service | `FundsUnderManagementReportRequests` (new) | `IScheduledReportRequests` for the code: binds a request and a schedule, makes the check of R25 on a request, and prepares the run of R26 with `SchedulePeriods.Resolve`. No scope check beyond the policy |
| Static | `FundsUnderManagementReport` (new) | `Build(movement, names, snapshot, generatedAt, readAt)` → the content of the PDF as plain records: the header, the seven sections, what the chart draws, and every sentence and label of §4.11. It makes the two checks of R29 and returns the failure as data. No I/O. The one place the words of the report are chosen |
| Static | `FundsUnderManagementPdf` (new) | `Render(content)` → the PDF bytes, with QuestPDF and `ReportChart`. Layout only |
| Service | `FundsUnderManagementReportGenerator` (new) | `IReportGenerator` for the code: R27, R28, then `Build` and `Render`; a failed check of R29 ends as a refusal with its message. Registered in `AddReports` |
| Command | `RequestReport`, `CreateReportSchedule`, `UpdateReportSchedule`, `DisableReportSchedule`; job `ReportJob` | No change. Each resolves the report's request side or generator by its code (reports §7.1) |
| Seed | `DemoCatalog.ReportCodes` | Gains `funds-under-management` (R45) |

Where each rule lives:

| Rule | Where |
| --- | --- |
| The effect of a leg to its account, its day and its amount (R6) | `AccountFlows`, with `LegEffects` |
| An internal movement of a set (R8) | `LegEffects.ForCustomer`; `FundsUnderManagementMovement` finds the other leg among the legs it read |
| The start, the end and the days (R4, R5, R18) | `FoldedDays`, with `FxFold.Compute` and `ValuationDays` |
| The value of a leg (R9) | `FxFold.ValueOf`, with the fold line of the leg's day |
| The sums and the contributed value (R10, R18) | `AccountReturn.Compute`, as for a Customer |
| The result, the entries per currency and per Adviser, the largest payments (R11, R14–R17) | `FundsUnderManagementMovement` |
| Scope (R1, R2) | The scope of `GetFundsUnderManagement` |
| The form of the parameters and the checks by the clock (R24, R26) | `FundsUnderManagementBinder` |
| The status, every sentence and label, the two checks (R29, R31–R41) | `FundsUnderManagementReport.Build` |
| Pages, tables, the chart, the footer | `FundsUnderManagementPdf` |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/net-worth/funds-under-management/movement` | `accounts.read` | 200 item | 400 / 401 / 403 / 404 |
| POST | `/reports/request` | `reports.tenant.create` | 202 `{ "id" }` | 400 / 401 / 403 / 404 |
| POST | `/reports/schedules` | `reports.tenant.create` | 201 `{ "id" }` with `{ period }` | 400 / 403 / 404 |
| PUT | `/reports/schedules/{id}` | `reports.tenant.create` | 204 | 400 / 403 / 404 / 409 |
| GET | `/reports/executions`, `/reports/executions/{id}` | `reports.tenant.read` | 200, `parameters` `{ from, to }`, no `asOf` | as reports §8 |
| GET | `/reports/executions/{id}/download` | `reports.tenant.read` | 200 `application/pdf` | 403 / 404 / 409 |

### 8.1 Bodies

`GET /net-worth/funds-under-management/movement?from=2026-06-15&to=2026-07-05`, the TenantAdmin of §1.1, with two of the 21 `days`:

```json
{
  "reportingCurrency": "NZD",
  "from": "2026-06-15",
  "to": "2026-07-05",
  "dayCount": 21,
  "start": {
    "date": "2026-06-14",
    "currencies": [
      { "currency": "NZD", "total": 25000.00, "status": "Folded", "fx": null, "value": 25000.00 }
    ],
    "total": 25000.00, "complete": true, "customers": 1, "accounts": 1, "incompleteAccounts": 0, "missingAccounts": 0
  },
  "end": {
    "date": "2026-07-05",
    "currencies": [
      { "currency": "NZD", "total": 62262.25, "status": "Folded", "fx": null, "value": 62262.25 },
      { "currency": "USD", "total": 12145.76, "status": "Folded", "fx": { "rate": 1.738, "date": "2026-07-03", "source": "Frankfurter" }, "value": 21109.33 }
    ],
    "total": 83371.58, "complete": true, "customers": 2, "accounts": 3, "incompleteAccounts": 0, "missingAccounts": 0
  },
  "amounts": {
    "moneyIn": 63460.00,
    "moneyOut": 7000.00,
    "netFlow": 56460.00,
    "withholdingTax": 0.00,
    "advisoryFees": 35.51,
    "tradeFees": 47.25,
    "fees": 82.76,
    "income": 0.00,
    "foreignTax": 0.00,
    "gain": 1911.58,
    "gainBeforeAdvisoryFees": 1947.09
  },
  "currencies": [
    { "currency": "NZD", "startTotal": 25000.00, "endTotal": 62262.25, "moneyIn": 60000.00, "moneyOut": 7000.00, "internal": -17000.00, "advisoryFees": 28.15, "gain": 1262.25, "gainBeforeAdvisoryFees": 1290.40 },
    { "currency": "USD", "startTotal": 0.00, "endTotal": 12145.76, "moneyIn": 2000.00, "moneyOut": 0.00, "internal": 9860.00, "advisoryFees": 4.24, "gain": 285.76, "gainBeforeAdvisoryFees": 290.00 }
  ],
  "byAdviser": [
    {
      "adviserId": "<Ana>", "name": "Ana",
      "start": { "total": 0.00, "complete": true, "customers": 0, "accounts": 0 },
      "end": { "total": 59961.58, "complete": true, "customers": 1, "accounts": 2 },
      "amounts": { "moneyIn": 63460.00, "moneyOut": 5000.00, "netFlow": 58460.00, "withholdingTax": 0.00, "advisoryFees": 25.11, "tradeFees": 47.25, "fees": 72.36, "income": 0.00, "foreignTax": 0.00, "gain": 1501.58, "gainBeforeAdvisoryFees": 1526.69 }
    },
    {
      "adviserId": "<Ben>", "name": "Ben",
      "start": { "total": 25000.00, "complete": true, "customers": 1, "accounts": 1 },
      "end": { "total": 23410.00, "complete": true, "customers": 1, "accounts": 1 },
      "amounts": { "moneyIn": 0.00, "moneyOut": 2000.00, "netFlow": -2000.00, "withholdingTax": 0.00, "advisoryFees": 10.40, "tradeFees": 0.00, "fees": 10.40, "income": 0.00, "foreignTax": 0.00, "gain": 410.00, "gainBeforeAdvisoryFees": 420.40 }
    }
  ],
  "largestFlows": {
    "in": [
      { "date": "2026-06-15", "transactionId": "<T1>", "type": "TransferIn", "customerId": "<A>", "customerName": "Customer A", "accountId": "<N1>", "accountName": "Everyday", "adviserId": "<Ana>", "currency": "NZD", "amount": 60000.00, "value": 60000.00, "instrumentId": null, "quantity": null },
      { "date": "2026-06-22", "transactionId": "<T5>", "type": "TransferIn", "customerId": "<A>", "customerName": "Customer A", "accountId": "<U1>", "accountName": "US shares", "adviserId": "<Ana>", "currency": "USD", "amount": 2000.00, "value": 3460.00, "instrumentId": null, "quantity": null }
    ],
    "out": [
      { "date": "2026-06-29", "transactionId": "<T6>", "type": "TransferOut", "customerId": "<A>", "customerName": "Customer A", "accountId": "<N1>", "accountName": "Everyday", "adviserId": "<Ana>", "currency": "NZD", "amount": -5000.00, "value": -5000.00, "instrumentId": null, "quantity": null },
      { "date": "2026-06-24", "transactionId": "<W1>", "type": "TransferOut", "customerId": "<B>", "customerName": "Customer B", "accountId": "<M1>", "accountName": "Savings", "adviserId": "<Ben>", "currency": "NZD", "amount": -2000.00, "value": -2000.00, "instrumentId": null, "quantity": null }
    ],
    "notValued": 0
  },
  "days": [
    {
      "date": "2026-06-29",
      "currencies": [
        { "currency": "NZD", "total": 61650.00, "status": "Folded", "fx": null, "value": 61650.00 },
        { "currency": "USD", "total": 12050.00, "status": "StaleRate", "fx": { "rate": 1.732, "date": "2026-06-24", "source": "Frankfurter" }, "value": null }
      ],
      "total": 61650.00, "complete": false, "accounts": 3, "incompleteAccounts": 0, "missingAccounts": 0,
      "moneyIn": 0.00, "moneyOut": 5000.00, "advisoryFees": 0.00, "contributed": 81460.00
    },
    {
      "date": "2026-07-05",
      "currencies": [
        { "currency": "NZD", "total": 62262.25, "status": "Folded", "fx": null, "value": 62262.25 },
        { "currency": "USD", "total": 12145.76, "status": "Folded", "fx": { "rate": 1.738, "date": "2026-07-03", "source": "Frankfurter" }, "value": 21109.33 }
      ],
      "total": 83371.58, "complete": true, "accounts": 3, "incompleteAccounts": 0, "missingAccounts": 0,
      "moneyIn": 0.00, "moneyOut": 0.00, "advisoryFees": 0.00, "contributed": 81460.00
    }
  ]
}
```

A request of the report, and a schedule:

```json
{ "reportId": "1f4c7a92-8d3e-4b65-9c07-6a2e5d8b3c99", "parameters": { "from": "2026-04-01", "to": "2026-06-30" } }
```

```json
{ "reportId": "1f4c7a92-8d3e-4b65-9c07-6a2e5d8b3c99", "parameters": { "period": "LastMonth" }, "cron": "0 9 3 * *", "isActive": true }
```

`date`, `from` and `to` are dates with no zone ([api-design.md](../api-design.md) §2). An amount has the decimal places of its currency; `fx.rate` up to 8.

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`, no problem `code`).

| Case | Response |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| The read: `tenantId` from a TenantAdmin, Adviser or Customer; missing from a SystemAdmin | 400 `errors.TenantId` |
| The read: an unknown `tenantId` from a SystemAdmin | 404 |
| The read: `from` or `to` missing or not a date; `to` after the last final day; `from` after `to`; more than 366 days | 400 `errors.From` / `errors.To` (R3) |
| The report: an Adviser, a Customer or a SystemAdmin on a request, a schedule or an execution | 403 |
| The report not granted or not active | 404 |
| The report: no `from` or `to` on a request; either after the last final day; `from` after `to`; more than 366 days | 400 `errors.from` / `errors.to` (R24) |
| The report: `from` or `to` not a date; an unknown field | 400 `errors.parameters` |
| The report: `period` on a request | 400 `errors.period`, `period is for a schedule.` |
| The report: the Tenant not valued through `to`, on a request | 400 `errors.to`, `The accounts of the firm are not valued through {to} yet.` |
| The report: a schedule with no `period`; with `from` or `to`; with a wrong name | 400 `errors.period` (R26, report-schedule-period R9) |

An incomplete start or end, a currency that is not folded and a payment with no value are not errors: the read answers 200 and the report is made and says so (R31). A check of R29 that fails, and a period that cannot be read at the job, are `Failed` executions with a stored message; no route returns the message (reports §8.1).

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

| Portal | Page | Change |
| --- | --- | --- |
| Adviser Portal | `/reports`, the tabs Reports and Schedules, for a TenantAdmin | The form (R42) and the schedule form (R43). Contract: adviser-portal-reports D129 |

Neither BFF changes: both proxy `/net-worth` and `/reports`. The Customer Portal BFF therefore passes the new route, and a Customer who calls it reads their own accounts (R1); no page of that portal calls it.

### 9.1 Seeds and hosting

- The script runs with the schema applicator on the next start of `webapi` or `worker`. The report is active and granted to nobody.
- The demo tenant on the VPS gets the grant when an operator runs `webapi --seed-demo` again ([deployment.md](../deployment.md) §12). `TestSeed` grants it in Development on the next start.
- The rich seed does not change. Its demo tenant reports in USD and holds Custodial accounts in USD and NZD spread over its Advisers, so the report of a quarter shows a fold, a row for each Adviser whose Customers have an account held on the platform, and the days of the quarter. An Adviser with no such Customer has no row (rich-demo-seed R12).
- An account that holds an NZX or Tokyo instrument is incomplete on every day in Development ([known issue](../known-issues/eodhd-nz-jp-coverage.md)). The firm of the rich seed can therefore start or end a period on an incomplete day: its report is `Incomplete`, with totals marked and no investment result, until the prices are stored. An Adviser whose Customers hold no such Instrument has a full row.
- No change to AppHost, `compose.yml` or any setting.

---

## 10. Tests

The tests are the executable form of §4; where they are is §13. The new functional fixtures are `[Parallelizable]`. No Simulator.Tests: the simulator does not change.

Not asserted by a test: how the report looks on a page, and what the read costs. Before the slice landed, a throwaway test seeded the rich seed at scale 1 (15 Custodial accounts, 25 Customers, 1,907 Transactions, 10,853 stored valuations, reporting currency NZD) and read the movement of the firm and made the report for a quarter (2026-07-01 to 2026-09-30) and for a year (366 days). The two PDFs were looked at on a screen. Measured:

| | Quarter | Year |
| --- | --- | --- |
| SQL commands of the read | 20 | 22 |
| Time of the read, first and second | 981 ms, 123 ms | 434 ms, 210 ms |
| Time of the generation (the job) | 917 ms | 487 ms |
| Pages | 5 | 11 |

The number of commands does not grow with the days, and only with the Advisers and the currencies (R20); a functional test asserts that the legs of six accounts take the commands of two. On the Development AppHost with the rich seed, the report of a quarter made by hand from the Adviser Portal was `Succeeded` 2,275 ms after it was queued, the wait for the `worker` included (2026-12-10).

The figures of section 1 and of section 3 were not checked by hand against the performance read of each rich-seed Customer. The functional tests assert it on §1.1: a scope of one Customer has the amounts of that Customer's performance, and the payments and fees of the entries per Adviser add up to the firm's.

---

## 11. Locked in this spec

No new ADR. The report follows [ADR 0017](../adr/0017-background-worker.md) as every report does.

| Item | Lock |
| --- | --- |
| The read | The movement of funds under management of a scope over a period of at most 366 days: the folded start and end, the amounts of the legs at their values, per currency, per Adviser, the ten largest payments each way, and every day. No return |
| Accounts | The Custodial accounts of the Customers in scope now, any status. An External account is in no figure |
| Flows | The effects of account-performance for each leg; a transfer or a conversion between two accounts of the scope is internal; a leg has the value it has in the performance of its Customer |
| The result | `end − start − paid in + paid out`, only when both ends are complete. An incomplete total is shown with its mark |
| By Adviser | The Adviser a Customer is assigned to when the read is made |
| Route | `GET /net-worth/funds-under-management/movement` (`accounts.read`), with the scope of the series |
| The report | Catalog code `funds-under-management`, scope `Tenant`, manual with two required dates and scheduled by a schedule period; the whole Tenant; A4 landscape, seven sections, one chart |
| Tables, permissions, problem codes, events, ports, jobs, settings | None |

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All eighteen were confirmed as recommended on 2026-12-10.

1. **One spec for the read and the report** (roadmap Q15, P1). Recommended: the read has no reader but the report yet, and is judged by the lines the report prints. The read is built and tested first (§13). Alternative: the read in a spec of its own, accepted first.
2. **A route of its own under the series** (R1; roadmap RP5 "Changes"). Recommended: `GET /net-worth/funds-under-management/movement`. The series answers days and stays a small item that two Dashboards read; the movement needs the legs of the ledger and costs more. Both BFFs proxy the prefix. Alternative: fields on the series.
3. **The scope of the series, also for an Adviser and a Customer** (R1; roadmap Q11). Recommended: the route answers whoever may read the series, for the same accounts, so the two always speak of one set. The report stays the firm's: scope `Tenant`, a TenantAdmin only. Alternative: a route for a TenantAdmin and a SystemAdmin only; or a second catalog row of scope `Book` now.
4. **Internal means between two accounts of the scope, which today is between two accounts of one Customer** (R8; roadmap RP5 "Also decide"). Recommended: as the roadmap, only money that came from or went outside is paid in or paid out. The platform has no transfer of cash between two Customers, so the rule of the Customer's read serves the firm unchanged and every figure adds up from the Customers' own. Alternative: count a conversion as paid out of one currency and paid in to another in the firm's lines, which would show payments that no Customer made.
5. **The flows are those of the performance read, an adjustment and a migrated balance among them** (R7). Recommended: one table of effects for every figure of the platform. A balance loaded by a migration batch and an adjustment by hand did not cross the trust account, and they are still value that came from outside the investments. Alternative: a line "Other" for them, which needs the payments by kind (§2 Out).
6. **Tax withheld is in "Paid out"** (R10, R34). Recommended: as the Customer Statement: the lines only add up with it, and the page names the part. Alternative: a line of its own between "Paid out" and the result.
7. **An incomplete total is printed with its mark, and no result is made from it** (R5, R11, R31; roadmap RP5 "Also decide", P3). Recommended: a firm with 500 accounts has an account that is not fully valued on many days. The total without it is what the Dashboard chart shows for that day, and a TenantAdmin wants to see it; the investment result would be wrong by the missing holding, so it is not given. Each Adviser's row is judged on its own accounts and can be complete when the firm's is not. Alternative: print "not available" for the total too, as the performance of a Customer does; or move the start or the end to the nearest complete day, which is a period nobody asked for.
8. **At most 366 days** (R3, R24; roadmap RP5 "Also decide"). Recommended: the limit of the series, and the longest schedule period. A year of a firm is one grouped query of days and two queries of legs. Alternative: 3,660 days, as the performance read, which makes the section "Each day" eighty pages.
9. **Both dates required, and the period kept as asked** (R3, R24). Recommended: a movement names its period, so the same request gives the same report (roadmap P7), as the Customer Statement. Alternative: defaults of the series (the last 90 days).
10. **By the Adviser of now, said on the page** (R16, R33; roadmap Q10). Recommended: as the roadmap and as the series. The report prints the day the assignments were read. Alternative: wait for a history of assignments. `CustomerAdviserReassigned` is raised today and nothing keeps it.
11. **Per currency: one row that adds up, with "Exchanged"** (R14, R36). Recommended: the roadmap asks for the movement per currency. Without the conversions a row does not add up, and "Exchanged" is the one figure that explains a currency that grew with no payment. Alternative: per currency only the totals at each end, which the series already gives.
12. **The largest payments are single legs, ten each way** (R17; roadmap RP5 "the largest movements"). Recommended: each row is one Transaction a TenantAdmin can open, and it needs no new definition. Alternative: the net payments per Customer, the ten Customers who paid in most and the ten who took out most, which reads better when a Customer pays in five parts and is a breakdown by Customer cut short.
13. **No return of the firm** (R13). Recommended: the performance roadmap left it out, and a board reads amounts. Alternative: the time-weighted return of the scope, which `AccountReturn.Compute` would give from the same inputs.
14. **The request and the job refuse a period the Tenant is not valued through** (R25, R27). Recommended: without it a report asked for on the morning of the third day, before the valuation run, is made with every account "not valued yet". At the job the same refusal is a `Failed` execution with its reason, which is easier to see than a report that is incomplete on every line. Alternative: make the report in each case, as the Customer Statement is made on an incomplete day.
15. **PDF only in this slice** (§2 Out; roadmap Q13). Recommended: the rows of the report are the answer of the route, as JSON. Whether an execution also carries a file of rows is decided when the report has been looked at on a page, and it changes the execution and the download, not this report alone. Alternative: a CSV of `days` and of `byAdviser` now.
16. **"Last month" first, on the form and on the schedule** (R42, R43). Recommended: the firm reads its own figures monthly; the statement of a Customer is quarterly because of a regulation that does not speak of this report. Alternative: "Last quarter" first, as the statement form.
17. **"Tenant: {name}" in the header, no firm details** (R32). Recommended: the firm details are the lines of a document for a Customer (customer-statement R29–R32). Alternative: the firm block, so that a report handed to a board carries the address.
18. **The rich seed gets no schedule of this report** (R45; roadmap P10). Recommended: it holds everything the report shows, and one more schedule adds a file each month to a database that nobody reads. Alternative: one schedule with `LastMonth`.

Two glossary terms are new: **Movement of funds under management** and **Funds under management report**. They are in [glossary.md](../glossary.md).

### Found while writing

- **The legs are read one account at a time today.** `AccountFlows.ReadAsync` makes about five queries for an account. The performance of a Customer calls it for two or three accounts. For a firm that would be thousands of queries, so R20 asks for a read by set, which both performance reads can then use.
- **The glossary says "Open Custodial accounts" under "Funds under management".** That is net worth now. The series, and this read, count Custodial accounts of any status on the days they are expected (valuation-history R4, R6). The entry gained a sentence with the acceptance (§12).
- **An account that changed its custody mode takes its past with it.** The accounts are those that are Custodial now (R2), as in the series. An account made External has stored valuations of its Custodial days that no day of the series counts any more.
- **The limit of a period differs between the reads**: 366 days for the series and this read, 3,660 for the two performance reads. So the Customer of §1.1 can be read for ten years and the firm for one.
- **A Customer's performance can start later than the period asked for** (customer-performance R5), and this read does not move its start. The two agree on every amount when nothing was booked on the days the Customer's read skips, which is the usual case; their `from` can differ.
- **The results of the Advisers can differ from the firm's by a cent** when a currency other than the reporting currency is split over two Advisers: each fold rounds once. The report says so (R33).
- **The advisory fee leaves the funds under management on the day it is collected**, while the cash stays in the client money account until the firm sweeps it ([advisory-fee-roadmap.md](../roadmaps/advisory-fee-roadmap.md) D9). The movement follows the ledger of the accounts, not the bank. What is collected and still at the bank is fee income, roadmap RP6. Its spec prints the fees taken to date, and says that the platform does not know what the firm moved out ([fee-income-report.md](fee-income-report.md) R17; accepted 2026-12-10, landed 2026-12-10).
- **A deposit that was reversed is paid in and paid out** (account-performance R8), and both legs can be among the largest payments. The label of the second is "Reversal".
- **The chart of the report and the chart of the Dashboard draw one series.** For the same days they show the same totals; the report adds the line of the contributed value.
- **The page was not drawn** (roadmap P9). This spec fixes sections, lines and words, and takes the measures of the chart from the Performance Report.
- **The glossary entry "Demo seed" says seven report grants**, and there are eight since the Trade Confirmation. With this spec there are nine; the entry was put right with the acceptance (§12).

### Found while building

- **A name in Chinese characters stopped every PDF report.** QuestPDF 2026.9 refuses text with a glyph no registered font has, and only Lato was registered. The rich seed has a Customer with a CJK name (rich-demo-seed R11), among the ten largest payments of the firm, so the report of the firm failed on every period that listed her, and any report that printed her name would have. Every report PDF now has Noto Sans SC Regular and Bold behind Lato, embedded in the Application assembly (reports §9.3). Korean Hangul is in neither font.
- **The legs of a set of accounts are read in two queries**, the cash legs and the security legs, each with its Transaction and the type of its original; the stored lines of the security flows in one more. A set of more than 500 accounts reads the legs of the Tenant in the period and keeps those of its accounts, so that no query names thousands of accounts. The performance of a Customer reads its accounts by the same read. The rule of an internal movement is `InternalMovements.Mark`, shared by both reads.
- **A leg of the movement is read on its account's days from `from` to `to`**, with the day of the performance of a Customer: a leg booked before an account's first stored day counts on that day when it falls in the period. Unlike the performance of a Customer, the movement does not stop at the last stored day of an account (R6), so the two agree on every amount unless an account has legs after its last stored day in the period.
- **A check of R29 that fails ends the execution as `Refused`**, as §7 says, with its message; the Customer Statement's ends as `Faulted`.
- **The reference line of the chart is drawn up to the first day with no contributed value.** `contributed` is none from that day on (R18), so the line stops there; with no value on the first day it is not drawn.
- **Section 2 has no rate columns and no sentence under the table when every currency is the reporting currency** (R36, "no sentence about rates").
- **The rich seed has one Adviser with Custodial accounts and no payment out of them**, so its report shows one row by Adviser and an empty table "Paid out". The §1.1 world of the tests shows the rest.

Still open, not this slice:

- A file of rows beside a PDF (roadmap Q13)
- A history of Adviser assignments, of the reporting currency and of the custody mode of an account
- The payments by kind, and a breakdown by Customer
- A return of the firm and of an Adviser's Customers
- A Book-scoped report of the movement for an Adviser, and a page that shows it
- Fee income (roadmap RP6), which reads the same accounts and Advisers: [fee-income-report.md](fee-income-report.md) (accepted 2026-12-10, landed 2026-12-10)

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-10), except the rows marked "with the code", which changed at the landing (2026-12-10). Each changed rule now says that it landed. The landing also added the fonts of a report PDF to [reports.md](reports.md) §9.3 (Found while building).

| Doc | Change |
| --- | --- |
| [reports-roadmap.md](../roadmaps/reports-roadmap.md) | §9 row 5: accepted. §8: Q10 and Q11 confirmed, with the rule ids; Q13 stays open, with what this spec decided. RP5: what the spec decided beyond its lines. §1.2: the row of the reads that RP5, RP6 and RP10 start with |
| [reports.md](reports.md) | Intro: a ninth report. §6 and §6.1: the script, the seeded code and PublicId, triggers `manual` and `scheduled`, nine demo grants. §7.1: the parameters `{ from, to }` and, on a schedule, `{ period }`. A new §9.2g "Funds Under Management Report" that points here. §10: the form on `/reports`. §12 "First reports" and "Triggers in phase". History row |
| [report-schedule-period.md](report-schedule-period.md) | R16: the Funds Under Management Report takes `period` by this spec. History row |
| [valuation-history.md](valuation-history.md) | R4: the movement reads the same accounts and the same assignment. R12: the item of a day is also a day of the movement. §7: `FoldedDays` has a third caller. "Found while writing" and "Still open": the movement of the series is this spec; the history of assignments stays open. History row |
| [account-performance.md](account-performance.md) | R7: to a scope of many Customers a leg has the effect it has to its Customer. §7: `AccountFlows` reads the legs of a set of accounts. History row |
| [customer-performance.md](customer-performance.md) | R11: the rule is read for a set of accounts by this spec. §7: `FoldedDays` and `AccountFlows` as shared. §2 Out and "Still open": the amounts of the firm are this spec; a return of the firm stays out. History row |
| [performance-report.md](performance-report.md) | R31: a second report draws a chart with these measures. History row |
| [net-worth.md](net-worth.md) | §2 Out and §8: the route under `/net-worth/funds-under-management`. History row |
| [bank-reconciliation.md](bank-reconciliation.md) | R22: a second report of scope `Tenant`. History row |
| [customer-statement.md](customer-statement.md) | R32: the Funds Under Management Report prints "Tenant: {name}". History row |
| [adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md) | Backend prerequisites: a ninth seeded report and the new PublicId. "Tenant-scoped reports": a new row D129, the form of R42 and the schedule form of R43. D119: a schedule period for a Tenant-scoped report. Tests and "Still open". History row |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | No change to the allow-list; a note that the movement is under the existing prefix |
| [demo-tenant-seed.md](demo-tenant-seed.md) | R8: a ninth grant. History row. With the code: the counts of §1, R12 and §10 |
| [rich-demo-seed.md](rich-demo-seed.md) | §9, the row "Reports": what the report of the rich-seed firm shows; no schedule. History row |
| [deployment.md](../deployment.md) | With the code. §12: the demo seed writes nine report grants |
| [api-design.md](../api-design.md) | §6 the net-worth resource row; the movement beside the series; the reports catalog: `funds-under-management`, its parameters and its 400 cases. Change log |
| [domain-model.md](../domain-model.md) | §8.30: the rule of an internal movement for a set of accounts; a ninth catalog row is data, not a type. Change log |
| [database-design.md](../database-design.md) | The script; the catalog row and nine demo grants. Change log |
| [architecture.md](../architecture.md) | None. Checked on accept: the report is a folder under `src/Application/Reports` as every report is (§9), and it adds no port, job, queue or setting |
| [function-plan.md](../function-plan.md) | With the code. §3 and §6: nine catalog reports; the Funds Under Management Report, the first report of the firm about itself, and the read it prints |
| [future-plans.md](../future-plans.md) | §10: the first report of the firm has a spec |
| [glossary.md](../glossary.md) | "Movement of funds under management" and "Funds under management report": accepted. "Funds under management": the accounts of the series and of the movement. "Funds under management series", "Internal movement", "External flow": point to the movement. "Demo seed": nine report grants |
| [features/README.md](README.md), [../README.md](../README.md) | The status; "Current work" names this spec as the open one |

---

## 13. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| The legs of a set of accounts (R6, R20) | `src/Application/Performance/AccountFlows.cs` (`ReadForAccountsAsync`), `InternalMovements.cs`, `CustomerPerformance.cs`; `src/Domain/Performance/AccountReturn.cs` (`AmountsOf`) | functional `Performance/AccountFlowsSetTests.cs` (with `SqlCommandCounter.cs`), and the existing `Performance/` fixtures |
| The movement (R2–R19) | `src/Application/NetWorth/FundsUnderManagementMovement.cs` | functional `NetWorth/FundsUnderManagementMovementTests.cs` (with `MovementWorld.cs`), `FundsUnderManagementMovementIncompleteTests.cs` |
| The route (R1, R3, R19) | `src/Application/NetWorth/Queries/GetFundsUnderManagementMovement/`, `FundsUnderManagementScope.cs`, `FundsUnderManagementMovementDto.cs`, `FundsUnderManagementMovementMapping.cs`; `src/Web/Endpoints/NetWorth.cs` | functional `NetWorth/FundsUnderManagementMovementAccessTests.cs` (with the two-tenant test), `FundsUnderManagementMovementTests.cs` |
| Catalog row and grants (R22, R45) | `database/schema/0079_funds_under_management_report.sql`; `src/Infrastructure/Data/DemoCatalog.cs` | integration `AppliedSchema/ReportsSchemaTests.cs`, `TestSeedReportsTests.cs`, `DemoTenantSeedTests.cs`; functional `Reports/GetReportCatalogTests.cs` |
| Binder, request and schedule (R23–R26) | `src/Application/Reports/FundsUnderManagement/FundsUnderManagementBinder.cs`, `FundsUnderManagementReportRequests.cs`; `src/Application/Reports/TenantValuation.cs` | `tests/Application.UnitTests/Reports/FundsUnderManagement/FundsUnderManagementBinderTests.cs`; functional `Reports/FundsUnderManagement/RequestFundsUnderManagementReportTests.cs`, `ScheduleFundsUnderManagementReportTests.cs` |
| Content (R29, R31–R41) | `FundsUnderManagementReport.cs`, `FundsUnderManagementContent.cs` | unit `FundsUnderManagementReportTests.cs`, `FundsUnderManagementReportSectionsTests.cs` (with `FundsReportFixture.cs`) |
| PDF and generation (R27, R28, R30) | `FundsUnderManagementPdf.cs`, `FundsUnderManagementReportGenerator.cs`; `src/Application/Reports/CustomerPerformance/CustomerPerformancePdf.cs` (the shared layout); `src/Application/Reports/ReportFonts.cs`, `Reports/Fonts/` | unit `FundsUnderManagementPdfTests.cs`, `Reports/ReportFontsTests.cs`; functional `Reports/FundsUnderManagement/GenerateFundsUnderManagementReportTests.cs` |
| Adviser Portal (R42, R43) | `src/AdviserPortal/src/features/reports/FundsUnderManagementGenerate.tsx`, `statementPeriod.ts` (`firmChoices`), `ReportsPage.tsx`, `ReportSchedules.tsx` | `src/features/reports/ReportsPage.test.tsx` (D129) |

---

## 14. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/funds-under-management-report.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-10 | [fee-income-report.md](fee-income-report.md) | R10: the fees of the movement are `collected`, `tradeFees` and `taken` of fee income. R23: a third report of scope `Tenant`. §2 Out, "Found while writing" and "Still open": fee income has its spec. Accepted, not landed |
| 2026-12-25 | [managed-funds.md](managed-funds.md) | R2: a fund account is never counted in the series, the movement or the report. Accepted and landed |
| 2026-12-26 | [fund-dealing.md](fund-dealing.md) | R7: a deal of units is no money in and no money out. Accepted, landed 2026-12-26 |
| 2026-12-27 | [fund-pricing-errors.md](fund-pricing-errors.md) | R7: a compensation is no money in and no money out. Accepted, landed 2026-12-27 |
| 2026-12-28 | [fund-tax.md](fund-tax.md) | R7: units cancelled or issued for the tax of a managed fund are money out or money in. Accepted 2026-12-28, landed 2026-12-28 |
