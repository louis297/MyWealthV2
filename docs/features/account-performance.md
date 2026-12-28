---
title: Account performance
status: accepted
language: en
owner: ""
created: 2026-12-05
last_updated: 2026-12-29
related:
  - ../roadmaps/performance-roadmap.md
  - ../future-plans.md
  - customer-performance.md
  - account-valuation.md
  - valuation-run.md
  - valuation-history.md
  - closed-day-valuations.md
  - closed-day-market-data.md
  - outside-date-booking.md
  - posting.md
  - leg-accounts.md
  - accounts.md
  - custody-modes.md
  - trade-fees.md
  - advisory-fee-accrual.md
  - advisory-fee-collection.md
  - interest-run.md
  - dividends.md
  - internal-transfers.md
  - fx-conversions.md
  - in-kind-transfers.md
  - migration-batches.md
  - adjustments.md
  - account-closure.md
  - bank-returns.md
  - corporate-actions.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adviser-portal/adviser-portal-chart-look.md
  - ../known-issues/eodhd-nz-jp-coverage.md
  - ../adr/0020-account-custody-mode.md
  - ../domain-model.md
  - ../api-design.md
  - ../architecture.md
  - ../glossary.md
  - managed-funds.md
  - fund-units.md
  - fund-dealing.md
  - fund-charges.md
  - fund-pricing-errors.md
  - fund-tax.md
  - fund-update.md
---

# Account performance

Step 1 of [performance-roadmap.md](../roadmaps/performance-roadmap.md) §9. It covers roadmap item **PF1** and writes the decisions **Q1** to **Q14** as rules. It refines **Q5** and **Q13** (points 4 and 9 of §11). It reads the stored valuations of [valuation-run.md](valuation-run.md) and the legs of the ledger, and it adds no source of numbers. Where a rule cites "GIPS" with a provision number, the text is that of the 2020 standard for firms and of its handbook (roadmap §11, S1 and S2), read on 2026-12-05. The platform takes its methods and claims no compliance with it.

The **performance** of an account is a read that gives, for one Custodial account and a period of days, two returns, each net and gross of the advisory fee: the **time-weighted return**, which is the return of the investments whatever was paid in or taken out, and the **money-weighted return**, which is the return the money in the account earned, with its timing. It also gives the figures they come from: the value at the start and the end, every **external flow**, the fees, the income and the return of each day. A day whose stored valuation is incomplete is never used as a value: the days around it are joined into one **bridged sub-period**, and the figure says that it is approximate. Nothing is stored and no job runs.

New: route `GET /accounts/{id}/performance`; Domain functions `LegEffects`, `AccountReturn.Compute` and `MoneyWeightedRate.Solve` with their values, in `src/Domain/Performance`; Application services `AccountFlows` and `AccountPerformance` and the query `GetAccountPerformance`. No script, table, permission, problem code, domain event, `TransactionType`, port, job or setting. No portal page and no simulator change.

**Status is `accepted` (2026-12-05), landed 2026-12-05.** It is a build contract. The eighteen points of §11 were confirmed as recommended on 2026-12-05. Where the code and its tests are: §13.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| How an account did over a period | Not available. A chart shows the change of the value as an amount, which holds deposits and withdrawals | `GET /accounts/{id}/performance?from=&to=` answers with four returns |
| Which Transactions are money from outside | Nowhere said | One table: what each leg is to a return (R7) |
| A share that arrives or leaves without cash | Stored with a cost | A flow at its market value of that day (R9) |
| The advisory fee in a return | — | The net return is after the fee collected; the gross return adds it back (R10) |
| A day with a missing price | The stored valuation is marked incomplete | It is not used. The return runs across it as one sub-period and is marked approximate (R17) |
| A return up to today | — | Not available: a return ends at the last day the account is valued for |

The rule that distinguishes this slice: a return is worked out only from stored valuations that are complete and from flows that have a value. What is missing is said, and no figure is made from it.

### 1.1 Worked example

One Custodial account in NZD, created on Wednesday 1 April 2026 and valued through Tuesday 5 May 2026. The figures are made up for the example; the tests use them as written. All days are UTC dates.

Two instruments: `AAA` quoted in NZD and `BBB` quoted in USD.

The ledger:

| # | Day | Transaction | Legs on the account | To a return |
| --- | --- | --- | --- | --- |
| T1 | Fri 3 Apr | `TransferIn` (a deposit from the bank feed) | +100,000.00 | Money in 100,000.00 |
| T2 | Mon 6 Apr | `Buy` (order fill): 20,000 `AAA` at 2.50 | −50,000.00, a `Fee` leg of −150.00 (`Brokerage`); `AAA` +20,000 | No flow. Trade fee 150.00 |
| T3 | Wed 8 Apr | `TransferIn`, matched to the wrong account | +5,000.00 | Money in 5,000.00 |
| T4 | Thu 9 Apr | `Reversal` of T3 | −5,000.00 | Money out 5,000.00 |
| T5 | Fri 10 Apr | `StockIn` (in-kind transfer): 100 `BBB`, cost 9,000.00 USD | `BBB` +100 | Money in 25,500.00 |
| T6 | Mon 20 Apr | `TransferOut` (a withdrawal paid) | −10,000.00 | Money out 10,000.00 |
| T7 | Thu 23 Apr | `Dividend` on `AAA` | +400.00 `Principal`, −132.00 `Tax` (`Rwt`) | Income 400.00. Money out 132.00 |
| T8 | Sat 2 May | `Fee` (the advisory fee charge of April) | −66.20 `Fee` (`Advisory`) | Net: no flow. Gross: money out 66.20 |

T5 is valued from the stored valuation of 10 April: its `BBB` line holds a ledger quantity of 100 and a value of 25,500.00 (100 × 150.00 USD at a rate of 1.70), so the flow is 25,500.00 × 100 / 100 (R9). The cost on the leg is not used.

`BBB` has no price bar from Tuesday 14 April to Monday 20 April. Its price of Monday 13 April is 4 days old on Friday 17 April and 5 days old on Saturday 18 April, so the stored valuations of 18, 19 and 20 April are incomplete (account-valuation R11).

The stored valuations, and what the read makes of each day. The net index starts at 1 and is multiplied by each net factor (R16).

| Day | Stored total | Complete | In | Out | Net factor | Net index |
| --- | --- | --- | --- | --- | --- | --- |
| Wed 1, Thu 2 Apr | 0.00 | yes | | | not in the period (R3) | |
| Fri 3 Apr | 100,000.00 | yes | 100,000.00 | | 100,000.00 / 100,000.00 = 1.0000000000 | 1.0000000000 |
| Sat 4, Sun 5 Apr | 100,000.00 | yes | | | 1.0000000000 | 1.0000000000 |
| Mon 6 Apr | 100,250.00 | yes | | | 100,250.00 / 100,000.00 = 1.0025000000 | 1.0025000000 |
| Tue 7 Apr | 100,850.00 | yes | | | 1.0059850374 | 1.0085000000 |
| Wed 8 Apr | 105,450.00 | yes | 5,000.00 | | 105,450.00 / 105,850.00 = 0.9962210675 | 1.0046889466 |
| Thu 9 Apr | 101,050.00 | yes | | 5,000.00 | 106,050.00 / 105,450.00 = 1.0056899004 | 1.0104055266 |
| Fri 10 Apr | 126,550.00 | yes | 25,500.00 | | 126,550.00 / 126,550.00 = 1.0000000000 | 1.0104055266 |
| Sat 11, Sun 12 Apr | 126,550.00 | yes | | | 1.0000000000 | 1.0104055266 |
| Mon 13 Apr | 127,290.00 | yes | | | 1.0058474911 | 1.0163138639 |
| Tue 14 Apr | 127,242.00 | yes | | | 0.9996229083 | 1.0159306204 |
| Wed 15 Apr | 127,642.00 | yes | | | 1.0031436161 | 1.0191243163 |
| Thu 16 Apr | 127,842.00 | yes | | | 1.0015668824 | 1.0207211643 |
| Fri 17 Apr | 128,042.00 | yes | | | 1.0015644311 | 1.0223180122 |
| Sat 18, Sun 19 Apr | 102,050.00 | **no** | | | none | none |
| Mon 20 Apr | 92,250.00 | **no** | | 10,000.00 | none | none |
| Tue 21 Apr | 117,478.00 | yes | | | bridged: 0.9955074796 | 1.0177252277 |
| Wed 22 Apr | 117,850.00 | yes | | | 1.0031665503 | 1.0209479058 |
| Thu 23 Apr | 117,890.00 | yes | | 132.00 | 118,022.00 / 117,850.00 = 1.0014594824 | 1.0224379613 |
| Fri 24 Apr | 118,414.00 | yes | | | 1.0044448214 | 1.0269825154 |
| Sat 25, Sun 26 Apr | 118,414.00 | yes | | | 1.0000000000 | 1.0269825154 |
| Mon 27 Apr | 118,987.00 | yes | | | 1.0048389549 | 1.0319520375 |
| Tue 28 Apr | 118,787.00 | yes | | | 0.9983191441 | 1.0302174748 |
| Wed 29 Apr | 119,360.00 | yes | | | 1.0048237602 | 1.0351869969 |
| Thu 30 Apr | 119,560.00 | yes | | | 1.0016756032 | 1.0369215595 |
| Fri 1 May | 119,933.00 | yes | | | 1.0031197725 | 1.0401565189 |
| Sat 2 May | 119,866.80 | yes | | | 119,866.80 / 119,933.00 = 0.9994480251 | 1.0395823786 |
| Sun 3 May | 119,866.80 | yes | | | 1.0000000000 | 1.0395823786 |
| Mon 4 May | 120,395.80 | yes | | | 1.0044132320 | 1.0441702968 |
| Tue 5 May | 120,369.80 | yes | | | 0.9997840456 | 1.0439448036 |

The gross factor of a day equals the net factor, except on Saturday 2 May, when the fee is money out: (119,866.80 + 66.20) / 119,933.00 = 1.0000000000. The gross index ends at 1.0445213532.

The bridged sub-period runs from Friday 17 April to Tuesday 21 April, 4 days. The withdrawal left at the end of the third day, so it was gone for one day of the four (R14):

```text
gain    = 117,478.00 − 128,042.00 + 10,000.00 = −564.00
capital = 128,042.00 − 10,000.00 × 1/4        = 125,542.00
factor  = 1 + (−564.00 / 125,542.00)          = 0.9955074796
```

The answers:

| Period asked for | Time-weighted, net | Time-weighted, gross | Money-weighted, net | Money-weighted, gross |
| --- | --- | --- | --- | --- |
| 1 April to 5 May. The period used starts on 3 April, the first day with money in (R3): 33 days | 4.3945 %, approximate, 3 days bridged | 4.4521 % | 4.3206 % | 4.3780 % |
| 6 April to 30 April, 25 days. The opening value is the 100,000.00 of 5 April | 3.6922 %, approximate | 3.6922 % | 3.5595 % | 3.5595 % |
| 1 May to 5 May, 5 days | 0.6773 % | 0.7329 % | 0.6773 % | 0.7329 % |
| 1 April to 19 April | none: `ClosingIncomplete` | none | none | none |
| 21 April to 5 May | none: `OpeningIncomplete` (20 April) | none | none | none |

For the first period: money in 130,500.00; money out 15,132.00, of which withholding tax 132.00; advisory fees 66.20; trade fees 150.00; income 400.00; gain 120,369.80 − 0.00 − 130,500.00 + 15,132.00 = 5,001.80; gain before advisory fees 5,068.00. The gain can be checked from its parts: −150.00 (the trade fee) + 3,000.00 (`AAA`, from 2.50 to 2.65) + 1,818.00 (`BBB`, from 25,500.00 to 27,318.00) + 400.00 (the dividend) − 66.20 (the advisory fee).

The money-weighted rate of the first period is the daily factor `g` = 1.00128259 that solves (R19):

```text
100,000.00 × g^33 + 5,000.00 × g^28 − 5,000.00 × g^26 + 25,500.00 × g^26 − 10,000.00 × g^15 − 132.00 × g^12 = 120,369.80
```

and the return is `g^33 − 1` = 4.3206 %.

What the example shows:

- **The value is not the return.** The value went from 0.00 to 120,369.80. The investments earned 4.39 %.
- **A reversed deposit counts as booked** (R8). It is money in on Wednesday and money out on Thursday, and the two days' factors do not show a gain or a loss of 5,000.00.
- **An in-kind transfer is neutral on its day** (R9). Friday 10 April has a factor of 1: the shares are money in at the value the stored valuation gives them.
- **Tax taken for the Customer is money out** (R11). The dividend adds 400.00 to the return of Thursday 23 April, not 268.00.
- **The fee is the difference between net and gross** (R10): 66.20 over 119,933.00 on the day it was collected.
- **Three incomplete days cost no period its return** (R17), unless the period starts or ends on one.
- **With no flow, the two returns are equal** (1 May to 5 May).
- **The money-weighted return is the lower one here**: the account held the most money during the weak middle of the period, and the withdrawal left before the better last two weeks.

---

## 2. Scope

**In**

- Domain: `LegEffect`, `LegEffects.Of` (what a leg is to a return); `ReturnDay`, `ReturnFlow`; `AccountReturn.Compute` and `MoneyWeightedRate.Solve`, functions with no I/O; `ReturnStatus`, `ReturnDayStatus`
- Application: `AccountFlows` (the legs of a period with their effect and value), `AccountPerformance` (the stored valuations, the flows and the functions), query `GetAccountPerformance`
- HTTP: `GET /accounts/{id}/performance`
- Tests listed in §10

**Out**

- The return of a Customer across accounts and currencies, and money moved between a Customer's own accounts: [customer-performance.md](customer-performance.md) (roadmap PF2)
- The performance report, its charts and `ReportChart`: [performance-report.md](performance-report.md) (roadmap PF3), which also adds the return of each month and the contributed value of a day to this read (R25, R26)
- Any portal page, and the flows marked on the account chart: roadmap PF4, [adviser-portal-performance.md](../adviser-portal/adviser-portal-performance.md) for the Adviser Portal and [customer-portal-performance.md](../customer-portal/customer-portal-performance.md) for the Customer Portal
- External accounts, also their stored closed days (R2)
- Stored returns, a run, a marker on the Account (roadmap §1.3)
- Income earned and not posted, and a fee accrued or unpaid, as part of a value (R12)
- A return before trade fees, a return after the Customer's own tax, a benchmark, the return of one holding, risk figures (roadmap §7)
- A return up to today or yesterday (R3)
- A change to any stored valuation, to any Transaction or to `TestSeed`

---

## 3. Stories

1. As an Adviser I read how one of my Customer's accounts did over a period, apart from what the Customer paid in and took out, so that I can speak about the investments and not about the deposits.
2. As a Customer I read the same for my own account, before and after the fee I pay for advice.
3. As a Customer I read what my own money earned, with the timing of my deposits and withdrawals.
4. As a reader of a return I can see when it is approximate and which days it could not use, and I get no figure for a period that starts or ends on a day with no value.
5. As a developer I work a return out by hand from `GET /accounts/{id}/valuations` and the flows the answer lists, and get the figures the route returns.
6. As the platform I get the same answer for the same account and period every time I ask, so that roadmap PF3 can print it.
7. As an Adviser I cannot read the performance of another Adviser's Customer, and a firm cannot read another firm's (404).

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Access.** `GET /accounts/{id}/performance` takes `accounts.read` with the Account's scope, as `GET /accounts/{id}/valuation` does (account-valuation R1). A TenantAdmin reads any Account of the Tenant, an Adviser those of assigned Customers, a Customer their own, a SystemAdmin any Tenant's. Missing / dead Bearer → 401, never 302. Policy fail → 403. An Account of another Tenant, of an unassigned Customer or of another Customer, or a missing id → 404. `{id}` is the Account `PublicId`. Whoever may read the Account sees every field, the Customer included (roadmap Q14). A fund account is read within its own scope: by a caller who holds `managed-funds.read` and whose Tenant is the fund's, and by a SystemAdmin; for every other caller, an Adviser too, it is an Account that is not theirs → 404 ([managed-funds.md](managed-funds.md) R13, R14; accepted and landed 2026-12-25). |

### 4.2 The account, the period and the values

| ID | Rule |
| --- | --- |
| R2 | **Custodial accounts** (roadmap Q1). An External account answers 200 with `status` `NotCustodial` and no figure, also when it has stored valuations of closed days. A Custodial account with no stored valuation answers 200 with `status` `NotValued` and no figure, whatever the dates. Any other answer has `status` `Ok`. The read does not look at the Account's status: a Closed account answers for the days it was valued. A fund account answers as any Custodial account. The figure is the return of that one account in its currency, read from its stored valuations. It is not the return of the managed fund ([managed-funds.md](managed-funds.md) R14, R34; accepted and landed 2026-12-25). The return of the managed fund is `GET /managed-funds/{id}/returns` ([fund-update.md](fund-update.md) R10, R44; accepted 2026-12-29, landed 2026-12-29). |
| R3 | **The period.** `from` and `to` are days (`yyyy-MM-dd`), inclusive. The **first day** of the account is the day of its earliest stored valuation; `valuedThrough` is the last (valuation-run R5). `to` defaults to `valuedThrough`. `to` after `valuedThrough` → 400 `errors.To` (`A return can be read only up to the last day the account is valued for.`). `to` before the first day → 400 `errors.To`. `from` defaults to the first day, and a `from` before the first day is read as the first day. `from` after `to` → 400 `errors.From`. Not a date → 400 `errors.From` / `errors.To`. More than 3,660 days → 400 `errors.From` (`A period covers at most 3,660 days.`). Then, when the opening value is 0 (R4) and the day `from` has no money in, the period starts at the first day in it that has money in: a return is not measured over days on which nothing was invested. The answer's `from` is the day the period starts; `dayCount` is the number of days from it to `to`. With no such day, `from` stays and both returns are `NoCapital` (R18, R21). `valuedThrough` of an Account that holds units of a managed fund stays behind while a unit price of the fund is held, and a return is read up to it ([fund-units.md](fund-units.md) R36; accepted 2026-12-25, landed 2026-12-26). |
| R4 | **Opening and closing value.** The **opening day** is the day before `from`. The opening value is the `total` of its stored valuation; when `from` is the first day there is none, and the opening value is 0 and counts as complete. The closing value is the `total` of the stored valuation of `to`. |
| R5 | **Only stored valuations** (roadmap M1). The value of a day is the `total` of its stored valuation, in the Account's currency, and is used only when that valuation is `complete`. The total of an incomplete day leaves a holding out (account-valuation R16) and is never used as a value. The read values no day again. |
| R6 | **The day of a leg** (roadmap M2). A leg belongs to the UTC date of the `bookedAt` of its Transaction (`LedgerDay.Of`), the day whose stored valuation first holds it (account-valuation R2). When the period starts at the first day, a leg booked before that day counts on it: no flow of the platform books one, a seed can. |

### 4.3 What a leg is to a return

| ID | Rule |
| --- | --- |
| R7 | **Effect of a leg** (roadmap Q4). Every cash leg and every security leg on the Account has one effect, the first row of the table below that applies. Only `Flow` and `WithholdingTax` are **external flows**: money or securities that came in or went out by a decision from outside the investments. A flow in is positive, a flow out negative. To the return of a Customer, a `Flow` leg of a transfer or a conversion between two of the Customer's Custodial accounts is an internal movement and no flow ([customer-performance.md](customer-performance.md) R11); to the account it stays a flow. To a scope of many Customers, the firm or the Customers of an Adviser, a leg has the effect it has to its Customer: the movement of funds under management reads this table for every account of the scope ([funds-under-management-report.md](funds-under-management-report.md) R6–R8; accepted 2026-12-10, landed 2026-12-10). The legs of a `UnitIssue` and of a `UnitCancellation` are no flow, as those of a `Buy` and of a `Sell` ([fund-dealing.md](fund-dealing.md) R21; accepted 2026-12-26, landed 2026-12-26). Nor is the leg of a `UnitCompensation`, which has the effect of the cash leg of a `Sell`: a compensation shows as return in the period it is booked in. A past return that read a wrong unit price stays ([fund-pricing-errors.md](fund-pricing-errors.md) R30, R47; accepted 2026-12-27, landed 2026-12-27). The security leg of a `UnitIssue` or a `UnitCancellation` with the source `FundTax` is not such a deal: its effect is `WithholdingTax`, an external flow at the value of a security flow (R9) ([fund-tax.md](fund-tax.md) R31; accepted 2026-12-28, landed 2026-12-28). |
| R8 | **A Reversal** (roadmap M3). The type of a Reversal is the type of its original (`OriginalTransactionId`). Its legs have the roles, the details and the opposite signs of the original's, so each has the same effect with the opposite sign, on the Reversal's own day. `ReversedByTransactionId` is not read: a flow and its Reversal both count, each on its day (account-valuation R5). |
| R9 | **The value of a security flow** (roadmap Q5). In the Account's currency, with the sign of the leg's quantity `q`. When the stored valuation of the leg's day has a line for the Instrument: `Round(line value × |q| / line ledger quantity, dp, AwayFromZero)`, `dp` the decimal places of the Account's currency. This is the quantity at the price and the rate the stored valuation used, on the basis it used (account-valuation R18). When it has no line, because the account held none of the Instrument at the end of that day: the value of a holding of `|q|` of the Instrument on that day by the rules of a valuation (account-valuation R9–R16, `ValueAccount`), read when the performance is read. A line that is not `Valued`, or a holding the valuation rules cannot value: the flow has **no value**. The cost on the leg is never used. |
| R10 | **Net and gross** (roadmap Q6, Q7). The **net** figures treat an `AdvisoryFee` leg as no flow: the stored valuation is after every fee collected, so the net return is too. The **gross** figures treat it as an external flow at its signed amount, on the day it was collected. Both are after trade fees: a trade fee is a cost of buying or selling and is in neither as a flow (GIPS 2.A.13; the glossary of the standard defines gross-of-fees as "the return on investments reduced by any transaction costs" and net-of-fees as that "reduced by investment management fees"). A waived fee and a fee not collected yet are in no figure. |
| R11 | **Tax** (roadmap Q9). A `Tax` leg of kind `Rwt` or `Nrwt` is tax of the Customer that the platform pays for them: an external flow out, so that a return is before the Customer's own tax and two Customers with the same holdings and different tax rates have the same return. A `Tax` leg of kind `ForeignWithholding` is tax another country kept and is not a flow: it lowers the return (GIPS 2.B.5 recommends returns "net of non-reclaimable withholding taxes"). The standard says nothing about an investor's own tax. Units cancelled for the tax of a managed fund are the same: tax of the Customer that the fund pays for them, a flow out; units issued for a tax credit are a flow in ([fund-tax.md](fund-tax.md) R31; accepted 2026-12-28, landed 2026-12-28). |
| R12 | **What is not counted** (roadmap Q7, Q8). A return follows the stored valuation, so it holds only posted legs (account-valuation R6). Not counted: interest accrued and not posted, a dividend between its ex-date and its payment, an advisory fee accrued and not collected, the unpaid advisory fee. So a return is a little low before an income payment and a little high before a fee collection; a period that holds the payment or the collection is not affected. The standard recommends the accruals (GIPS 2.B.3, 2.B.4); the platform's valuation does not make them. |

Effects of R7, in the order they are tested. "Type" is the type of the Transaction, for a Reversal that of its original (R8).

| Leg | Effect | Counts as |
| --- | --- | --- |
| Cash leg with role `Tax` and tax kind `Rwt` or `Nrwt` | `WithholdingTax` | External flow, at the signed amount (R11) |
| Cash leg with role `Tax` and tax kind `ForeignWithholding` | `ForeignTax` | No flow |
| Cash leg with role `Fee` and fee kind `Advisory` | `AdvisoryFee` | No flow, net. External flow at the signed amount, gross (R10) |
| Cash leg with role `Fee` and fee kind `Brokerage` | `TradeFee` | No flow |
| Cash leg with role `Fee` and fee kind `Management` or `FundExpense`, on a fund account ([fund-charges.md](fund-charges.md) R30; accepted 2026-12-26, landed 2026-12-26) | `None` | No flow: a cost of the account |
| Cash leg with role `Principal` of type `Interest` or `Dividend` | `Income` | No flow |
| Cash leg with role `Principal` of type `TransferIn`, `TransferOut`, `Opening`, `CloseOut`, `InternalTransfer` or `FxConversion` | `Flow` | External flow, at the signed amount |
| Cash leg with role `Principal` of type `Adjustment` whose reason is not `CorporateAction` | `Flow` | External flow, at the signed amount (roadmap Q10) |
| Security leg of type `StockIn`, `StockOut` or `OpeningHoldings`, with a quantity other than 0 | `Flow` | External flow, at the value of R9 |
| Security leg of type `Adjustment` whose reason is not `CorporateAction`, with a quantity other than 0 | `Flow` | External flow, at the value of R9. A change of cost alone is no flow: a return reads no cost |
| Every other leg: the `Principal` leg and the security leg of a `Buy` or `Sell`; a `Reinvestment` leg and the security leg of a `Dividend`; a `Split`, `Bonus` or `Scrip`; an `Adjustment` with reason `CorporateAction` | `None` | No flow |

A later fee kind or `TransactionType` says in its own spec which row it is. Until then it is `None`.

### 4.4 The time-weighted return

| ID | Rule |
| --- | --- |
| R13 | **Sub-periods.** The days from `from` to `to` are walked in order. A **usable** day is a day whose stored valuation is complete. Each usable day `b` closes a **sub-period** that starts at the usable day `a` before it, or at the opening day: `n = b − a` days. With daily complete valuations every sub-period is one day (GIPS 2.B.1: "value portfolios on the date of all external cash flows"). |
| R14 | **Factor of a sub-period** (roadmap Q3). Money in counts from the start of its day and money out from the end of its day. For each day `t` of the sub-period (`a < t ≤ b`), `In(t)` is the sum of the external flows in and `Out(t)` the sum of the external flows out, as positive amounts. `gain = V(b) − V(a) − ΣIn + ΣOut`. `capital = V(a) + Σ In(t) × (b − t + 1) / n − Σ Out(t) × (b − t) / n`. `factor = Round(1 + gain / capital, 10, AwayFromZero)`. For a sub-period of one day this is `(V(b) + Out) / (V(a) + In)`. For a longer one it is the Modified Dietz method, each flow weighted by the share of the sub-period it was there (GIPS Handbook, discussion of 2.A.24: a firm may use "a beginning-of-day or end-of-day external cash flow assumption or some combination of the two"; the numerator of the weight is the days left, plus one for a flow at the beginning of the day). The gross factor is the same with each `AdvisoryFee` leg of the day among the flows (R10). |
| R15 | **No capital.** A sub-period whose `capital` is 0 or below has no factor and is not linked: nothing was invested, so a gain has nothing to be a return on. Its `gain` is added to `unlinkedGain`, which is 0 for almost every period: it is not 0 when income is paid into an account that holds nothing. |
| R16 | **Linking** (GIPS 2.A.24 f: "geometrically link periodic and sub-period returns"). The **index** is 1 on the opening day. At each usable day it is `Round(index before × factor, 10, AwayFromZero)`; after a sub-period with no factor it stays. The time-weighted return is `Round((index at to − 1) × 100, 4, AwayFromZero)` percent. The return between two usable days of a period is the index of the later over the index of the earlier, less 1. Net and gross each have an index. |
| R17 | **An incomplete day** (roadmap Q11). An incomplete day closes no sub-period, has no factor and no index, and its total is not read. The sub-period that runs across it is **bridged** (`n > 1`), and the return is then `approximate`, with `bridgedDays` the number of incomplete days inside the period. An approximate return meets less than the standard asks: a bridged sub-period is not valued on the day of a large flow inside it (GIPS 2.A.23 c). |
| R18 | **Status of the time-weighted return**, the first that applies: `OpeningIncomplete` (the stored valuation of the opening day is incomplete); `ClosingIncomplete` (that of `to` is); `FlowNotValued` (a security flow of the period has no value, R9: a flow is never counted at 0, and a bridge needs its amount); `NoCapital` (no sub-period has a factor); `Ok`. Only `Ok` has a figure. Net and gross share the status. |

### 4.5 The money-weighted return

| ID | Rule |
| --- | --- |
| R19 | **The equation** (roadmap Q13; GIPS 2.A.29 b: "using daily external cash flows"). Days are numbered 1 to `T` = `dayCount`. The money-weighted rate is the daily factor `g` at which the opening value and every flow, each grown from its own day to the end of `to`, add up to the closing value: `V(open) × g^T + Σ In(t) × g^(T − t + 1) − Σ Out(t) × g^(T − t) = V(close)`. The timing is that of R14: money in from the start of its day, money out from the end. The money-weighted return is `Round((g^T − 1) × 100, 4, AwayFromZero)` percent. It needs no value between the opening and the closing day, so an incomplete day inside the period does not change it and it is never approximate. The gross figure counts each `AdvisoryFee` leg among the flows. |
| R20 | **Solving it.** `f(g)` is the left side less the right. `g` is searched between `(10^−6)^(1/T)` and `(10^6)^(1/T)`, that is a return of the period between −99.9999 % and +99,999,900 %, by halving the interval 200 times or until it no longer shrinks, in double arithmetic. When `f` has the same sign at both ends there is no rate. When more than one rate solves the equation, the one the halving reaches is given. The same input gives the same four decimals. |
| R21 | **Status of a money-weighted return**, the first that applies: `OpeningIncomplete`, `ClosingIncomplete`, `FlowNotValued` (as R18); `NoCapital` (the opening value is 0 and the period has no money in); `NoSolution` (R20); `Ok`. Net and gross each have a status. |

### 4.6 Annualising

| ID | Rule |
| --- | --- |
| R22 | **Only above one year** (roadmap Q12; GIPS 2.A.12: "Returns for periods of less than one year must not be annualized"). When `dayCount` is above 365, each of the four figures also has `annualisedPercent`: `Round(((1 + R) ^ (365 / dayCount) − 1) × 100, 4, AwayFromZero)` with `R` the return of the period as a fraction; for a money-weighted return that is `g^365 − 1`. A return of 10.0000 % over 730 days is 4.8809 % a year. Otherwise `annualisedPercent` is `null`. |

### 4.7 The amounts

| ID | Rule |
| --- | --- |
| R23 | **Amounts of the period**, in the Account's currency, each a sum over the legs of the days `from` to `to`, as positive amounts: `moneyIn` (external flows in); `moneyOut` (external flows out, withholding tax included); `withholdingTax` (the `WithholdingTax` legs, a part of `moneyOut`); `advisoryFees` (the `AdvisoryFee` legs); `tradeFees` (the `TradeFee` legs); `income` (the `Income` legs, before tax, a reinvested dividend included); `foreignTax` (the `ForeignTax` legs). `fees` is `advisoryFees + tradeFees`, the total of the fees, `null` when either is `null` ([customer-statement.md](customer-statement.md) R28, landed 2026-12-08). A reversed leg lowers the sum it was in, except a flow: a flow and its Reversal are money in and money out (R8). `gain = endValue − startValue − moneyIn + moneyOut`; `gainBeforeAdvisoryFees = gain + advisoryFees`. When the opening or the closing value is incomplete, or a flow has no value, the amounts that need it are `null`. Fee income takes `advisoryFees` and `tradeFees` by this rule from the legs of the accounts of a scope ([fee-income-report.md](fee-income-report.md) R7; accepted 2026-12-10, landed 2026-12-10). |

### 4.8 The read

| ID | Rule |
| --- | --- |
| R24 | **Route.** `GET /accounts/{id}/performance?from=&to=` → 200 with the item of R25. Both parameters are optional (R3) and are the only ones. With neither, the answer covers the account from its first funded day to `valuedThrough`. |
| R25 | **Item.** `{ accountId, currency, status, from, to, dayCount, firstDay, valuedThrough, startValue, endValue, amounts, timeWeighted, moneyWeighted, months, flows, days }`. `timeWeighted` is `{ status, approximate, bridgedDays, noCapitalDays, unlinkedGain, net, gross }`; `moneyWeighted` is `{ net, gross }`. A figure is `{ returnPercent, annualisedPercent }`, and a money-weighted figure also has its own `status`. `months` has one item per calendar month of the period, with the time-weighted return of the month: `{ month, from, to, dayCount, through, endValue, moneyIn, moneyOut, advisoryFees, approximate, net, gross }`, `net` and `gross` each `{ returnPercent, toDatePercent }` ([performance-report.md](performance-report.md) R1–R3). With a `status` other than `Ok` (R2) every field after `status` is `null`, and `months`, `flows` and `days` are empty. |
| R26 | **Flows and days.** `flows` lists every leg whose effect is `Flow`, `WithholdingTax` or `AdvisoryFee`, in the order of their Transactions' `bookedAt`: `{ date, transactionId, type, effect, amount, instrumentId, quantity, valuedFrom }`. `type` is the Transaction's own type (`Reversal` for a Reversal); `amount` is signed, `null` for a flow with no value; `instrumentId` and `quantity` are set on a security flow; `valuedFrom` is `StoredValuation`, `PriceOfTheDay` or `null` (R9). `days` has one item per day from `from` to `to`, oldest first: `{ date, value, complete, moneyIn, moneyOut, advisoryFee, contributed, status, factor, grossFactor, index, grossIndex }`. `contributed` is the contributed value: `startValue` plus the money in less the money out of every day from `from` through the day ([performance-report.md](performance-report.md) R4). `status` is `Daily` (a sub-period of one day), `Bridged` (the usable day that closes a longer one), `Incomplete` or `NoCapital`. `value` is the stored total, also on an incomplete day, where `complete` says what it is. There is no paging. |
| R27 | **A read only.** It writes nothing, takes no lock, raises no domain event and takes no `Idempotency-Key`. It reads `StoredValuations`, `StoredValuationLines`, `Transactions` with their legs and details, and, for a security flow with no stored line, the stored prices and rates. It calls no outside party. |
| R28 | **When an answer can change.** A stored valuation never changes (valuation-run R10), and no Transaction is booked on a stored day of a Custodial account (outside-date-booking R27), so the answer for a period is the same on every read. One input is read when the performance is read: the price and the rate of a security flow with no stored line (R9). A row inserted later for that day can change that flow's value; for a closed day it cannot ([closed-day-market-data](closed-day-market-data.md) R5). |

Policies: none added. `accounts.read` reads the route.

---

## 5. Domain

| Type | Kind | Change |
| --- | --- | --- |
| `LegEffect` | Enum (new, `src/Domain/Performance`) | `None = 0`, `Flow = 1`, `WithholdingTax = 2`, `AdvisoryFee = 3`, `TradeFee = 4`, `Income = 5`, `ForeignTax = 6`, `Internal = 7`. `Internal` is only in the read of a Customer ([customer-performance.md](customer-performance.md) R11); the read of an account never has it |
| `LegEffects` | Static rule (new) | `OfCash(type, role, taxKind, feeKind, adjustmentReason)` and `OfSecurity(type, adjustmentReason, quantity)`: the table of R7. `type` is the original's for a Reversal (R8). The one place that says what a leg is to a return. `ForCustomer(effect, type, otherLegOnCustomer)` says what it is to a Customer ([customer-performance.md](customer-performance.md) R11) |
| `ReturnDay` | Value (new) | A day, the stored total and `Complete` (R5) |
| `ReturnFlow` | Value (new) | A day, the effect, the signed amount or none (R9), and what the answer lists of its leg (R26). For the read of a Customer also the Account, its currency and the amount in it ([customer-performance.md](customer-performance.md) R21) |
| `ReturnStatus`, `ReturnDayStatus` | Enums (new) | `Ok = 0`, `OpeningIncomplete = 1`, `ClosingIncomplete = 2`, `FlowNotValued = 3`, `NoCapital = 4`, `NoSolution = 5`; `Daily = 0`, `Bridged = 1`, `Incomplete = 2`, `NoCapital = 3` |
| `AccountReturn` | Value (new) | The result: the period, the amounts, the two returns net and gross, the days. `Compute(openingValue, openingComplete, days, flows)` holds R13–R18, R22 and R23 and calls `MoneyWeightedRate`. It reads no clock and no store. The same function works out the return of a Customer on folded inputs ([customer-performance.md](customer-performance.md) R14); there a sum of the amounts that holds a leg with no value is none, which for an account only a security flow can cause |
| `MoneyWeightedRate` | Static (new) | `Solve(openingValue, flows, closingValue, dayCount)` → the daily factor or none (R19, R20) |
| `ReturnMonth`, `ReturnMonths` | Value and static (`src/Domain/Performance`) | The months of a period, from the days of a result: `ReturnMonths.Of(days)`. `AccountReturn` has them as `Months`, and each day of a result has `Contributed` ([performance-report.md](performance-report.md) R1–R4, §5) |
| `LedgerDay`, `StoredValuation`, `Transaction`, `Account` | Existing | No change |

```text
sub-period (a, b], n = b − a days                                              (R13)
  gain    = V(b) − V(a) − sum In + sum Out
  capital = V(a) + sum In(t) × (b − t + 1)/n − sum Out(t) × (b − t)/n          (R14)
  factor  = Round(1 + gain / capital, 10)      capital <= 0 -> no factor       (R15)
index     = Round(index × factor, 10), 1 on the opening day                    (R16)
time-weighted return  = index at to − 1
money-weighted return = g^T − 1, where
  V(open) × g^T + sum In(t) × g^(T − t + 1) − sum Out(t) × g^(T − t) = V(close) (R19)
gross: an AdvisoryFee leg is among the flows                                   (R10)
```

Invariants:

- A day has a factor if and only if it is usable and closes a sub-period with capital above 0.
- The index of the last day equals the product of the factors, rounded at each step.
- A period with no external flow and no incomplete day has equal time-weighted and money-weighted returns, net with net and gross with gross.
- The gross return is not below the net return when no fee was reversed.
- A figure exists only with status `Ok`; no figure is made from an incomplete total or from a flow with no value.

Domain events: none. A return is not an entity and is not stored.

[domain-model.md](../domain-model.md) §8.30, "Performance of an account", lists these types.

---

## 6. Database

None. No script.

The read for one Account is: the stored valuations from the opening day to `to` (`Date`, `Total`, `Complete`); the cash legs and the security legs on the Account whose Transaction is booked in the period, with the Transaction's type, its original's type, the fee detail, the tax detail and the adjustment detail; and the stored lines of the days that have a security flow. Whether the read of the legs of a period needs an index on `Transactions.BookedAt` beyond those the valuation run uses is checked when the slice is built, on the rich seed.

---

## 7. Application use cases

| Kind | Name | Change |
| --- | --- | --- |
| Service | `AccountFlows` (new) | `ReadAsync(account, from, to, fromFirstDay)` → the `ReturnFlow`s and the information legs of the period: one read of the legs (§6), `LegEffects` for each, and the value of each security flow by R9, from the stored line or from `ValueAccount.ForPositionAsync` for a position of that one quantity. It names the Account and its Tenant itself and does not depend on the tenant query filter, so that a `worker` job can call it: the generator of the performance report does, through `CustomerPerformance` It gains `ReadForAccountsAsync(accounts, from, to)`, the same legs for a set of Custodial accounts of one Tenant in a number of queries that does not grow with the accounts; `ReadAsync` for one account answers as before ([funds-under-management-report.md](funds-under-management-report.md) R20, §7; accepted 2026-12-10, landed 2026-12-10) |
| Service | `AccountPerformance` (new) | `ForPeriodAsync(account, from, to)`: R2–R4 (the status, the first day, the period, the opening value), the stored valuations, `AccountFlows`, then `AccountReturn.Compute`. The one place the performance of an account is worked out. `CustomerPerformance` calls it for each account of a Customer ([customer-performance.md](customer-performance.md) R18), and the performance report reads it through that service ([performance-report.md](performance-report.md) R13) |
| Query | `GetAccountPerformance` (new) | R1, R24–R26: finds the Account as `GetAccountValuation` does, checks `from` and `to`, calls `AccountPerformance`, maps the item |

Where each rule lives:

| Rule | Where |
| --- | --- |
| What a leg is to a return (R7, R8, R10, R11) | `LegEffects` |
| The value of a security flow (R9) | `AccountFlows` |
| The account, the period and the opening value (R2–R4) | `AccountPerformance` |
| Sub-periods, factors, linking, statuses, annualising, amounts (R13–R18, R22, R23) | `AccountReturn.Compute` |
| The money-weighted rate (R19–R21) | `MoneyWeightedRate.Solve` |
| Scope and the 404 (R1) | The Account lookup `GetAccountValuation` already uses |
| The dates (R3) | The validator of `GetAccountPerformance` for their form; `AccountPerformance` for the days of the account |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/accounts/{id}/performance` | `accounts.read` | 200 item | 400 / 401 / 403 / 404 |

### 8.1 Bodies

`GET /accounts/{id}/performance` with no parameter (§1.1), `months` and `flows` in full and three of the 33 `days`:

```json
{
  "accountId": "<account publicId>",
  "currency": "NZD",
  "status": "Ok",
  "from": "2026-04-03",
  "to": "2026-05-05",
  "dayCount": 33,
  "firstDay": "2026-04-01",
  "valuedThrough": "2026-05-05",
  "startValue": 0.00,
  "endValue": 120369.80,
  "amounts": {
    "moneyIn": 130500.00,
    "moneyOut": 15132.00,
    "withholdingTax": 132.00,
    "advisoryFees": 66.20,
    "tradeFees": 150.00,
    "income": 400.00,
    "foreignTax": 0.00,
    "gain": 5001.80,
    "gainBeforeAdvisoryFees": 5068.00,
    "fees": 216.20
  },
  "timeWeighted": {
    "status": "Ok",
    "approximate": true,
    "bridgedDays": 3,
    "noCapitalDays": 0,
    "unlinkedGain": 0.00,
    "net": { "returnPercent": 4.3945, "annualisedPercent": null },
    "gross": { "returnPercent": 4.4521, "annualisedPercent": null }
  },
  "moneyWeighted": {
    "net": { "status": "Ok", "returnPercent": 4.3206, "annualisedPercent": null },
    "gross": { "status": "Ok", "returnPercent": 4.3780, "annualisedPercent": null }
  },
  "months": [
    {
      "month": "2026-04", "from": "2026-04-03", "to": "2026-04-30", "dayCount": 28, "through": "2026-04-30",
      "endValue": 119560.00, "moneyIn": 130500.00, "moneyOut": 15132.00, "advisoryFees": 0.00, "approximate": true,
      "net": { "returnPercent": 3.6922, "toDatePercent": 3.6922 },
      "gross": { "returnPercent": 3.6922, "toDatePercent": 3.6922 }
    },
    {
      "month": "2026-05", "from": "2026-05-01", "to": "2026-05-05", "dayCount": 5, "through": "2026-05-05",
      "endValue": 120369.80, "moneyIn": 0.00, "moneyOut": 0.00, "advisoryFees": 66.20, "approximate": false,
      "net": { "returnPercent": 0.6773, "toDatePercent": 4.3945 },
      "gross": { "returnPercent": 0.7329, "toDatePercent": 4.4521 }
    }
  ],
  "flows": [
    { "date": "2026-04-03", "transactionId": "<T1>", "type": "TransferIn", "effect": "Flow", "amount": 100000.00, "instrumentId": null, "quantity": null, "valuedFrom": null },
    { "date": "2026-04-08", "transactionId": "<T3>", "type": "TransferIn", "effect": "Flow", "amount": 5000.00, "instrumentId": null, "quantity": null, "valuedFrom": null },
    { "date": "2026-04-09", "transactionId": "<T4>", "type": "Reversal", "effect": "Flow", "amount": -5000.00, "instrumentId": null, "quantity": null, "valuedFrom": null },
    { "date": "2026-04-10", "transactionId": "<T5>", "type": "StockIn", "effect": "Flow", "amount": 25500.00, "instrumentId": "<BBB>", "quantity": 100, "valuedFrom": "StoredValuation" },
    { "date": "2026-04-20", "transactionId": "<T6>", "type": "TransferOut", "effect": "Flow", "amount": -10000.00, "instrumentId": null, "quantity": null, "valuedFrom": null },
    { "date": "2026-04-23", "transactionId": "<T7>", "type": "Dividend", "effect": "WithholdingTax", "amount": -132.00, "instrumentId": null, "quantity": null, "valuedFrom": null },
    { "date": "2026-05-02", "transactionId": "<T8>", "type": "Fee", "effect": "AdvisoryFee", "amount": -66.20, "instrumentId": null, "quantity": null, "valuedFrom": null }
  ],
  "days": [
    { "date": "2026-04-20", "value": 92250.00, "complete": false, "moneyIn": 0.00, "moneyOut": 10000.00, "advisoryFee": 0.00, "contributed": 115500.00, "status": "Incomplete", "factor": null, "grossFactor": null, "index": null, "grossIndex": null },
    { "date": "2026-04-21", "value": 117478.00, "complete": true, "moneyIn": 0.00, "moneyOut": 0.00, "advisoryFee": 0.00, "contributed": 115500.00, "status": "Bridged", "factor": 0.9955074796, "grossFactor": 0.9955074796, "index": 1.0177252277, "grossIndex": 1.0177252277 },
    { "date": "2026-05-02", "value": 119866.80, "complete": true, "moneyIn": 0.00, "moneyOut": 0.00, "advisoryFee": 66.20, "contributed": 115368.00, "status": "Daily", "factor": 0.9994480251, "grossFactor": 1.0000000000, "index": 1.0395823786, "grossIndex": 1.0401565189 }
  ]
}
```

`?from=2026-04-21` (the opening day, 20 April, is incomplete), the figures:

```json
{
  "status": "Ok",
  "from": "2026-04-21",
  "to": "2026-05-05",
  "dayCount": 15,
  "startValue": null,
  "endValue": 120369.80,
  "timeWeighted": { "status": "OpeningIncomplete", "approximate": false, "bridgedDays": 0, "noCapitalDays": 0, "unlinkedGain": null,
    "net": { "returnPercent": null, "annualisedPercent": null },
    "gross": { "returnPercent": null, "annualisedPercent": null }
  },
  "moneyWeighted": {
    "net": { "status": "OpeningIncomplete", "returnPercent": null, "annualisedPercent": null },
    "gross": { "status": "OpeningIncomplete", "returnPercent": null, "annualisedPercent": null }
  }
}
```

An External account:

```json
{ "accountId": "<account publicId>", "currency": "NZD", "status": "NotCustodial", "from": null, "to": null, "months": [], "flows": [], "days": [] }
```

A date is a date with no zone ([api-design.md](../api-design.md) §2). A return is a percentage with 4 decimal places, as every rate of the API is a `…Percent`. A factor and an index have 10 decimal places. An amount has the decimals of its legs, up to 4; a stored total is rounded by account-valuation R15.

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`, no problem `code`).

| Case | Response |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| An Account of another Tenant, of an unassigned Customer or of another Customer; a missing id | 404 |
| `from` or `to` not a date | 400 `errors.From` / `errors.To` |
| `to` after `valuedThrough`, or before the first day | 400 `errors.To` |
| `from` after `to`; a period of more than 3,660 days | 400 `errors.From` |

An External account, an account not valued yet, a period that starts or ends on an incomplete day, a flow with no value and a rate with no solution are not errors: the answer is 200 with a status.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

None in this slice. The pages are roadmap PF4. In the Adviser Portal the route is read by the section "Value and return" of the tab Overview of a Custodial account, which draws its chart, its flow marks and its Return card from this one answer ([adviser-portal-performance.md](../adviser-portal/adviser-portal-performance.md) RT1–RT13, accepted 2026-12-06). In the Customer Portal it is read by the same section on the page of an account held on the platform, with the card "Your return" ([customer-portal-performance.md](../customer-portal/customer-portal-performance.md) C89–C91, accepted 2026-12-06).

`bff-adviser-portal` and `bff-customer-portal` already proxy the prefix `/accounts`, so the route can be reached through both by a signed-in user who may read the Account. No BFF change.

### 9.1 Seeds and hosting

No change to `TestSeed`, `DevelopmentSmokeSeeder`, `webapi --seed-demo`, AppHost or the VPS. The rich seed already stores a year of valuations with deposits, trades, dividends and advisory fees (rich-demo-seed R30), so the route answers in Development without a new seed. The functional tests write their own stored valuations and Transactions.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4.

| Project | Where | Assert |
| --- | --- | --- |
| Domain.UnitTests | `Performance/LegEffectsTests` | R7, R8: every row of the table for a cash leg and a security leg, for each `TransactionType`; a Reversal by its original's type; an `Adjustment` with each reason, with a cost change alone and with a quantity of 0; an unknown fee kind is `None` |
| Domain.UnitTests | `Performance/AccountReturnTests` | §1.1: every factor and index of the table, net and gross; the four figures of each of the five periods; the amounts; `approximate`, `bridgedDays`; the three days of §8.1. The roadmap example of its §5.1 (2.93 % and 3.01 %) |
| Domain.UnitTests | `Performance/AccountReturnSubPeriodTests` | R14–R17: a day with money in and money out; the first funded day; an account emptied on its last day; the bridge of §1.1 by hand, and a bridge with money in on its first day (weight 1) and money out on its last (weight 0); a sub-period with capital 0 and a gain (`unlinkedGain`, the index stays); an account emptied and funded again (`NoCapital` days between); two bridges in one period; rounding at each step |
| Domain.UnitTests | `Performance/AccountReturnStatusTests` | R18, R21: each status and its order; `FlowNotValued` on both returns; `NoCapital` for a period with nothing in it; an incomplete day inside the period leaves the money-weighted return as it is |
| Domain.UnitTests | `Performance/MoneyWeightedRateTests` | R19, R20: no flow equals the time-weighted return; the equation of §1.1 holds at the answer; a deposit before a good month and before a bad one; a loss of 50 %; a period of one day; no sign change → none; the same input twice gives the same digits |
| Domain.UnitTests | `Performance/AnnualisedReturnTests` | R22: 365 days → `null`; 366 days; 10 % over 730 days → 4.8809 |
| Application.FunctionalTests | `Performance/GetAccountPerformanceTests` | §1.1 on the route, with stored valuations written as rows and Transactions moved to their `bookedAt` in the database: the body of §8.1; the five periods; the defaults of `from` and `to`; `from` before the first day; a `from` on a day with nothing invested moves to the first money in; each 400 of §8.2; an External account, also one with stored closed days; a Custodial account with no stored valuation; a Closed account answers through the day it was closed (R2–R4, R24–R26) |
| Application.FunctionalTests | `Performance/AccountFlowsTests` | R6–R11 through the flows that write them: a deposit and its recall; a withdrawal; an internal transfer and an FX conversion, each a flow on both accounts at its own leg; a migration batch (`Opening` and `OpeningHoldings`); an in-kind transfer in valued from the stored line, and a transfer out of the whole holding valued from the price of the day; a stale price on the day of a transfer → `FlowNotValued`; a dividend with RWT and with foreign tax; a reinvested dividend; interest with RWT; an advisory fee collection; an order fill with a trade fee; a split; an approved adjustment of each reason; the remainder of a closure |
| Application.FunctionalTests | `Performance/GetAccountPerformanceAccessTests` | R1: no Bearer → 401 not 302; a TenantAdmin, the assigned Adviser, the Customer and a SystemAdmin → 200 with every field; an unassigned Adviser, another Customer and an unknown id → 404; the two-tenant fixture: another Tenant's account → 404 |

No 403 case: every role that reaches `webapi` holds `accounts.read`. No Infrastructure.IntegrationTests: there is no script and no mapping. No Simulator.Tests: the simulator does not change. The new fixtures are `[Parallelizable]`.

---

## 11. Locked in this spec

No new ADR. [ADR 0020](../adr/0020-account-custody-mode.md) gives R2: only on a Custodial account is the ledger the platform's own record, with a past that does not change.

| Item | Lock |
| --- | --- |
| Accounts | Custodial only; an External account and an account with no stored valuation answer 200 with a status |
| Values | The `total` of a complete stored valuation, and nothing else |
| Period | `from` and `to` inclusive, up to `valuedThrough`, at most 3,660 days; starts at the first day with money in when nothing was there before |
| External flow | The table of R7; a Reversal as its original on its own day; RWT and NRWT a flow out; foreign tax, trade fees and income no flow |
| Security flow | Its share of the stored line's value; with no line, the price of the day by the valuation rules; never the cost |
| Net and gross | Net as the ledger shows it; gross with each advisory fee collected as money out; both after trade fees |
| Timing | Money in from the start of its day, money out from the end, in both returns |
| Time-weighted return | Sub-periods between complete days, Modified Dietz inside a sub-period, linked; approximate when a sub-period is longer than one day |
| Money-weighted return | The internal rate of return with daily flows, solved by halving between fixed bounds |
| No figure | A period that starts or ends on an incomplete day; a flow with no value; no capital; no solution |
| Annualising | Only above 365 days, with 365 days to a year |
| Rounding | A factor and an index to 10 decimals at each step; a return to 4 decimals of a percent |
| Route | `GET /accounts/{id}/performance?from=&to=` (`accounts.read`); every field for every caller; the days and the flows always returned |
| Scripts, tables, permissions, problem codes, events, ports, jobs | None |

### Points confirmed

Each point was confirmed as recommended on 2026-12-05. The alternatives are kept for the record.

1. **One formula for a day and for a bridge** (R14; roadmap Q3, Q11). Recommended: the factor of a sub-period is the Modified Dietz formula with money in weighted from the start of its day and money out from the end, and a sub-period of one day is its simplest case, `(value + out) / (value before + in)`. The handbook of the standard allows a combination of the two timings and gives these weights. One rule and one function for both roadmap answers. Alternative: two rules, a daily one and a bridge.
2. **`Opening` and `CloseOut` are flows, and `InternalTransfer` and `FxConversion` are flows on each account** (R7; roadmap Q4). Recommended: the opening balance of a migration is money that arrived, and the remainder of a closure is money that left; without them the first and the last day of such an account show a return of its whole value. A transfer is money from outside this account, whoever owns the other one; roadmap PF2 leaves it out for a Customer. Alternative: none that gives a return on those days.
3. **A security flow is its share of the stored line's value** (R9; roadmap Q5). Recommended: `line value × quantity / line ledger quantity`. It is the quantity at the price and rate the stored valuation used, it follows the basis of a split the valuation restated, and a person checks it from one stored line. The day's factor is then exactly neutral for the shares. Alternative: `quantity × price × rate` from the line's price and rate, which differs by rounding and needs the split factor a second time.
4. **A flow with no value leaves the period without a return** (R9, R18). This refines roadmap Q5, which said such a day "is treated as incomplete". Recommended: a bridge across the day still needs the amount of the flow, and there is none; counting it at 0 would show the whole transfer as a gain or a loss (roadmap M4). The answer names the flow, and a period before or after that day has its return. Alternatives: value the flow at the first later fresh price, which is a price of another day; value it at the cost on the leg.
5. **The gross return adds the fee back on the day it was collected, and is after trade fees** (R10; roadmap Q6, Q7). Recommended: the standard's own definitions, and the cash basis of the valuation. The standard recommends accruing the fee (2.B.4); R12 says that the platform does not. Alternatives: each day's accrual off that day's value; a third figure before trade fees.
6. **RWT and NRWT are money out; foreign withholding tax lowers the return** (R11; roadmap Q9). Recommended. The standard was read (2.B.5 and its discussion): it speaks only of withholding tax a country keeps or gives back, and leaves the treatment to the firm; it says nothing of an investor's own tax. The roadmap's working answer stands, as this spec's choice and not as a rule of the standard. Alternative: every tax leg lowers the return.
7. **An adjustment is a flow unless its reason is `CorporateAction`; a change of cost alone is no flow** (R7; roadmap Q10). Recommended: a correction of cash or of a quantity is not a result of the investments. A cost is not in a valuation, so changing it moves no return. Alternative: an adjustment never a flow.
8. **A sub-period with no capital is not linked, and its gain is reported apart** (R15). Recommended: income paid into an empty account has no capital to be a return on; `unlinkedGain` keeps the amounts adding up. Alternative: no time-weighted return for such a period.
9. **The money-weighted return uses the timing of the time-weighted return and is solved by halving between fixed bounds** (R19, R20; refines roadmap Q13, which said "each flow on its own day"). Recommended: with money in from the start of its day, a period with no other flow has the same two returns, and the day an account is funded has a solution. Halving is slow and cannot diverge; the bounds keep every power inside a double for the longest period. Alternatives: flows at the end of the day, as a spreadsheet's XIRR, which has no rate for a first day; Newton's method, which is fast and may not converge.
10. **A period starts at the first day with money in when nothing was there before** (R3). Recommended: the empty days before an account is funded are not part of what is measured, and counting them would lower the money-weighted return and every annualised figure. The answer names the day. Alternative: keep `from` and mark the empty days `NoCapital`.
11. **Annualised only above 365 days, by 365** (R22; roadmap Q12). Recommended: the standard's rule, and the day count the advisory fee already uses. Alternative: 365.25.
12. **Defaults, limits and what is always returned** (R3, R24–R26). Recommended: no parameter gives the account since it was funded; `to` after `valuedThrough` is refused, as the funds under management series refuses a day after the last final day; ten years at most; the flows and the days always in the answer, because a chart and a check by hand both need them and ten years of days is a small answer. Alternatives: required dates; the days only on request.
13. **An External account and an account not valued yet answer 200 with a status** (R2; roadmap Q1). Recommended: a page can ask for any account and show the reason, as an account not valued yet answers an empty page of valuations. Alternative: 400 for an External account.
14. **Rounding: a factor and an index to 10 decimals, a return to 4 decimals of a percent** (R14, R16). Recommended: a person can follow the index from day to day with the figures the answer shows, as account-valuation R15 does for an amount. The rounding error of ten years of days is below the fourth decimal of the percentage. Alternative: full precision to the end, with an index that cannot be checked step by step.
15. **A return is a percentage in the API** (R25, §8.1). Recommended: every rate of the API is a `…Percent`. Alternative: a fraction.
16. **A period that starts or ends on an incomplete day has neither return** (R18, R21; roadmap Q11). Recommended: both need the value of both ends. Alternative: move the period to the nearest complete day, which answers a question that was not asked.
17. **Nothing is stored, and one input is read late** (R27, R28; roadmap Q2). Recommended: the roadmap's answer. The price of a security flow that left no stored line is the one figure a later row can change, on a day that is not closed. Alternative: store the value of each security flow when it is booked, which is a column, a script and a rule for the past.
18. **Accrued income and fees stay out, against two recommendations of the standard** (R12; roadmap Q7, Q8). Recommended: the roadmap's answer; a return and a stored valuation must not disagree about what a day was worth. It is said in R12, and roadmap PF3 prints it. Alternative: change the valuation, which is not this step.

### Found while writing, not changed here

- **Roadmap Q5 and Q13 are refined** (points 4 and 9). Their rows in the roadmap were reworded when this spec was accepted.
- **The unpaid advisory fee makes a net return too high for as long as it is unpaid**, and a waived fee never lowers it. R12 says so. An account that cannot pay its fee shows a net return equal to its gross return.
- **An account that holds an NZX or Tokyo instrument has no return at all.** Every stored valuation of it is incomplete ([known issue](../known-issues/eodhd-nz-jp-coverage.md)), so every period is `OpeningIncomplete`. The known issue is the fix.
- **A holding of an inactive Instrument goes stale** (account-valuation, "Found while writing"). Such an account loses its return from the fifth day on, for the same reason.
- **A dividend can reach an account that holds nothing**: the shares were sold after the ex-date and the cash withdrawn. R15 keeps it out of the time-weighted return. The money-weighted return of such a period is `NoCapital` when nothing else is in it.
- **A security flow out of a whole holding on the ex-date of a hand-entered split** is valued with the ledger quantity of the leg and the price of the day. When the price is already on the new basis and the entitlement is not booked yet, the flow is valued on the wrong basis by the factor. R9 does not cover it: there is no stored line to take the basis from.
- **The remainder of a closure** is below the minor unit of the currency, so `moneyOut` can have more decimals than the currency. The amounts are not rounded to it.
- **The trade fee of a buy is in the cost of the holding** (trade-fees) and in `tradeFees` here. The two do not add up to a figure; `tradeFees` is information.
- **`GET /accounts/{id}/valuations` is paged at 100 days**, so a person who checks a long period by hand reads several pages. `days` of this route gives the same totals in one answer.

### Found while building, not changed here

- **A period with a status other than `Ok` still lists its days** (R25 asks for the figures to be `null`; it says nothing of `days`). Each day keeps its `value`, `complete`, `moneyIn`, `moneyOut`, `advisoryFee` and its `status` by the length of its sub-period (`Daily`, `Bridged`, `Incomplete`), with `factor`, `grossFactor`, `index` and `grossIndex` `null`. A day on which a flow has no value has `moneyIn` and `moneyOut` `null`.
- **`valuedFrom` is `null` on a security flow with no value**, as on a cash flow: it names where an amount came from, and there is none (R26).
- **A day with no stored valuation inside the period** cannot happen on a Custodial account (valuation-run R3 stores every day); the read takes such a day as incomplete, and an opening day with none as an incomplete opening day.
- **The roadmap example of its §5.1 shows the factor of day 4 to six decimals** (1.020000). To ten it is 1.0200000133; the returns 2.93 % and 3.01 % stand.
- **The functional tests write the advisory fee of §1.1 as the run writes it**: a charge row and the `Fee` Transaction of `Transaction.PostAdvisoryFee`. A hand `Fee` is refused on both custody modes (advisory-fee-collection R14), and a fee of exactly 66.20 from a real accrual would need a schedule made for it.
- **The index of §6 is not needed.** The legs are read by `IX_TransactionCashLegs_AccountId` and `IX_TransactionSecurityLegs_AccountId_InstrumentId`, their Transactions by `IX_Transactions_TenantId_BookedAt`, and the stored days by `UQ_StoredValuations_AccountId_ValuationDate`. This was read from `database/schema/`; the read was not timed on the rich seed.

Still open, not this slice:

- The return of a Customer, the fold, and transfers between a Customer's own accounts: closed by [customer-performance.md](customer-performance.md) (accepted 2026-12-05)
- The report, the return of each month, and what the report says about R12: closed by [performance-report.md](performance-report.md) (accepted 2026-12-06), R1–R3 and statement 7 of its R20
- The pages, and the flows on the account chart (roadmap PF4): closed by [adviser-portal-performance.md](../adviser-portal/adviser-portal-performance.md) and [customer-portal-performance.md](../customer-portal/customer-portal-performance.md) (accepted 2026-12-06). The Customer Portal draws no mark on its chart: it names the money in and out of a day in the text of the day
- External accounts for their closed days (roadmap §7)
- A security flow valued when it is booked (point 17)
- A return before trade fees, a benchmark, the return of one holding (roadmap §7)

---

## 12. Changes to other docs

Made when this spec was accepted (2026-12-05):

[account-valuation.md](account-valuation.md) (R6 and "Still open": income earned but not posted stays out of a value, answered by R12 here; History), [valuation-run.md](valuation-run.md) (R25: a third reader of the stored rows, which uses a complete day only; History), [advisory-fee-collection.md](advisory-fee-collection.md) (R32: the performance read is a reader that tells the fee from other cash; History), [trade-fees.md](trade-fees.md) (a note: a trade fee is in the gross and the net return; History), [posting.md](posting.md) (a note that what each type is to a return is R7 here), [adjustments.md](adjustments.md) (R7: what a reason means for a return, note), [in-kind-transfers.md](in-kind-transfers.md) and [migration-batches.md](migration-batches.md) (a note: the Transaction is a flow at its market value, and the cost is not used), [accounts.md](accounts.md) (the read under the Account), [api-design.md](../api-design.md) (the resource catalog and the route table), [domain-model.md](../domain-model.md) (§8.30, "Performance of an account"), [architecture.md](../architecture.md) (the two services), [glossary.md](../glossary.md) (new terms: Performance (of an Account), External flow, Time-weighted return, Money-weighted return, Net return and gross return, Sub-period, Bridged sub-period, Return index, Opening day), [performance-roadmap.md](../roadmaps/performance-roadmap.md) (PF1 and §9 step 1: accepted; Q5 and Q13 reworded; §5.1 points here), [valuation-roadmap.md](../roadmaps/valuation-roadmap.md) (§6: external flows and gross or net of fees are this spec; Q8: answered), [advisory-fee-roadmap.md](../roadmaps/advisory-fee-roadmap.md) (§6: gross and net of fees in a return is this spec), [adviser-portal-chart-look.md](../adviser-portal/adviser-portal-chart-look.md) ("Still open": the flows of a period are sent by this route; History), the [known issue](../known-issues/eodhd-nz-jp-coverage.md) of NZX and Tokyo prices (such an account has no return), [features/README.md](README.md), [../README.md](../README.md) and [future-plans.md](../future-plans.md) (the status).

---

## 13. Where it lives

The slice landed in eight behaviours, each a failing-tests commit and then its code, in the order of the suggested commits it replaces.

| Part | Code | Tests |
| --- | --- | --- |
| What a leg is to a return (R7, R8, R10, R11) | `src/Domain/Performance/LegEffect.cs`, `LegEffects.cs` | `tests/Domain.UnitTests/Performance/LegEffectsTests.cs` |
| The time-weighted return, the bridge and its statuses, annualising and the amounts (R3, R13–R18, R22, R23) | `src/Domain/Performance/AccountReturn.cs`, `ReturnInputs.cs`, `ReturnStatus.cs` | `AccountReturnTests`, `AccountReturnSubPeriodTests`, `AccountReturnStatusTests`, `AnnualisedReturnTests`, with the data of §1.1 in `PerformanceExample` |
| The money-weighted rate (R19–R21) | `src/Domain/Performance/MoneyWeightedRate.cs` | `MoneyWeightedRateTests` |
| The legs of a period and the value of a security flow (R6–R9) | `src/Application/Performance/AccountFlows.cs` | `tests/Application.FunctionalTests/Performance/AccountFlowsTests.cs` |
| The account, the period and the read (R2–R5, R24–R28) | `src/Application/Performance/AccountPerformance.cs`, `AccountPerformanceDto.cs`, `Queries/GetAccountPerformance/`; the route in `src/Web/Endpoints/Accounts.cs` | `GetAccountPerformanceTests`, with §1.1 written by `PerformanceWorld` and `PerformanceDb` |
| Access (R1) | `ValuationAccounts.FindAsync`, unchanged | `GetAccountPerformanceAccessTests` |

The access tests passed on their first run, because the read already found the Account by `ValuationAccounts.FindAsync`; with an unscoped lookup in its place, the three 404 tests failed.

---

## 14. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/account-performance.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-05 | [customer-performance.md](customer-performance.md) | R7: a transfer or a conversion between two Custodial accounts of a Customer is an internal movement to the Customer (note). §5: `LegEffect.Internal`, `LegEffects.ForCustomer`, `ReturnFlow`, and `AccountReturn.Compute` on folded inputs. §7: `CustomerPerformance` calls `AccountPerformance`. §2 Out and "Still open": the return of a Customer points there |
| 2026-12-06 | [performance-report.md](performance-report.md) | R25, R26, §8.1: `months`, and `contributed` on each day. §5: `ReturnMonth`, `ReturnMonths`, `AccountReturn.Months`, `ReturnDayResult.Contributed`. §2 Out and "Still open": the report and the return of each month are that spec |
| 2026-12-06 | [adviser-portal-performance.md](../adviser-portal/adviser-portal-performance.md), [customer-portal-performance.md](../customer-portal/customer-portal-performance.md) | §2 Out, §9 and "Still open": the pages of the two portals that read the route |
| 2026-12-08 | [customer-statement.md](customer-statement.md) | R23, §8.1: `amounts.fees`, the total of the advisory fees and the trade fees. Accepted, not landed |
| 2026-12-10 | [funds-under-management-report.md](funds-under-management-report.md) | R7: to a scope of many Customers a leg has the effect it has to its Customer. §7: `AccountFlows` reads the legs of a set of accounts. Accepted, not landed |
| 2026-12-10 | [fee-income-report.md](fee-income-report.md) | R23: fee income takes the advisory fees and the trade fees of a scope from the legs. Accepted, not landed |
| 2026-12-25 | [managed-funds.md](managed-funds.md) | R1: the scope of a fund account. R2: a fund account answers as a Custodial account; the figure is not the return of the managed fund. Accepted and landed |
| 2026-12-25 | [fund-units.md](fund-units.md) | R3: a note that `valuedThrough` stays behind while a unit price is held for an Account that holds units. No rule changed. Accepted, landed 2026-12-26 |
| 2026-12-26 | [fund-dealing.md](fund-dealing.md) | R7: a deal of units is no flow. Accepted, landed 2026-12-26 |
| 2026-12-26 | [fund-charges.md](fund-charges.md) | R7: a `Fee` leg of kind `Management` or `FundExpense` has the effect `None`. Accepted, landed 2026-12-26 |
| 2026-12-27 | [fund-pricing-errors.md](fund-pricing-errors.md) | R7: the leg of a `UnitCompensation` has the effect `None`. Accepted, landed 2026-12-27 |
| 2026-12-28 | [fund-tax.md](fund-tax.md) | R7, R11: units cancelled or issued for the tax of a managed fund have the effect `WithholdingTax`. Accepted 2026-12-28, landed 2026-12-28 |
| 2026-12-29 | [fund-update.md](fund-update.md) | R2: a pointer to the return of a managed fund. No rule changed. Accepted 2026-12-29, landed 2026-12-29 |
