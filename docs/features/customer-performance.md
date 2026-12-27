---
title: Customer performance
status: accepted
language: en
owner: ""
created: 2026-12-05
last_updated: 2026-12-27
related:
  - ../roadmaps/performance-roadmap.md
  - ../future-plans.md
  - account-performance.md
  - valuation-history.md
  - valuation-run.md
  - account-valuation.md
  - closed-day-market-data.md
  - fx-rates.md
  - net-worth.md
  - customers.md
  - tax-year-events.md
  - internal-transfers.md
  - fx-conversions.md
  - leg-accounts.md
  - custody-modes.md
  - account-closure.md
  - advisory-fee-collection.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adr/0020-account-custody-mode.md
  - ../domain-model.md
  - ../api-design.md
  - ../architecture.md
  - ../glossary.md
  - fund-dealing.md
  - fund-pricing-errors.md
---

# Customer performance

Step 2 of [performance-roadmap.md](../roadmaps/performance-roadmap.md) §9. It covers roadmap item **PF2** and writes the decisions **Q15** and **Q16** as rules. It builds on [account-performance.md](account-performance.md) (PF1) and on the FX fold of [valuation-history.md](valuation-history.md), and it adds no method of its own: what a leg is to a return, the factor of a sub-period, the index, the money-weighted rate, the statuses and the rounding are those of account-performance, unchanged. Where a rule says "account-performance R14", that rule holds here as written.

The **performance of a Customer** is a read that gives, for all Custodial accounts of one Customer together and a period of days, the time-weighted and the money-weighted return, each net and gross of the advisory fee, in the Tenant's reporting currency. The value of a day is the FX fold of the stored valuations of that day. Each external flow is folded at the rate of its own day. Money that moves between two of the Customer's own Custodial accounts, by an internal transfer or an FX conversion, is an **internal movement** and no flow: it did not come from outside. The answer also gives the return of each account beside the total, in the account's own currency. Nothing is stored and no job runs.

New: route `GET /users/customers/{id}/performance`; `LegEffect` value `Internal` with the Domain rule `LegEffects.ForCustomer`, and `FxFold.ValueOf`; Application services `FoldedDays` and `CustomerPerformance` and the query `GetCustomerPerformance`. No script, table, permission, problem code, domain event, `TransactionType`, port, job or setting. No portal page, no BFF change and no simulator change.

**Status is `accepted` (2026-12-05), landed 2026-12-05.** It is a build contract. The fifteen points of §11 were confirmed as recommended on 2026-12-05. Where the code and its tests are: §13.

---

## 1. Summary

| | After PF1 | After this slice |
| --- | --- | --- |
| How a Customer did over a period | One answer per account, each in its own currency. They cannot be added up | `GET /users/customers/{id}/performance?from=&to=` answers with four returns for the Custodial accounts together |
| Accounts in several currencies | — | One figure in the Tenant's reporting currency: each day and each flow at the stored rate of its own day (R6, R12) |
| Money moved between the Customer's own accounts | A flow out of one account and into the other | No flow to the Customer (R11). What an FX conversion gained or lost against the rate of the day is part of the return |
| A day whose rate is too old | Not a question for one account | The day is not used. The return runs across it as one sub-period and is marked approximate (R7, R14) |
| An account closed in the period | Its own answer ends on the day it was closed | In the total through the day it was closed (R3) |
| The currency of a past figure | — | The reporting currency as it is at the read. The answer names it (R9) |

The rule that distinguishes this slice: the Customer's return is the calculation of an account on one series, in one currency. The only new things are how that series is made: the fold of each day, the fold of each flow, and which flows are left out.

### 1.1 Worked example

A Tenant with reporting currency NZD. One Customer with two Custodial accounts. The figures are made up for the example; the tests use them as written. All days are UTC dates.

- **N1**, in NZD, created on Monday 15 June 2026. It holds `AAA`, quoted in NZD.
- **U1**, in USD, created on Wednesday 17 June 2026. It holds `BBB`, quoted in USD.

Both are valued through Sunday 5 July 2026, and every stored valuation of both is complete.

The ledger:

| # | Day | Transaction | Legs | To the account | To the Customer |
| --- | --- | --- | --- | --- | --- |
| T1 | Mon 15 Jun | `TransferIn` (a deposit from the bank feed) | N1 +60,000.00 NZD | Money in | Money in 60,000.00 |
| T2 | Tue 16 Jun | `Buy` (order fill): 10,000 `AAA` at 2.00 | N1 −20,000.00, a `Fee` leg of −30.00 (`Brokerage`) | No flow. Trade fee 30.00 | No flow. Trade fee 30.00 |
| T3 | Thu 18 Jun | `FxConversion` from N1 to U1 at 0.5800 USD per NZD | N1 −17,000.00 NZD; U1 +9,860.00 USD | Money out of N1, money in to U1 | **No flow**: an internal movement (R11) |
| T4 | Fri 19 Jun | `Buy`: 50 `BBB` at 150.00 | U1 −7,500.00, a `Fee` leg of −10.00 (`Brokerage`) | No flow. Trade fee 10.00 USD | No flow. Trade fee 17.25 |
| T5 | Mon 22 Jun | `TransferIn` | U1 +2,000.00 USD | Money in | Money in 3,460.00 (2,000.00 × 1.7300) |
| T6 | Mon 29 Jun | `TransferOut` (a withdrawal paid) | N1 −5,000.00 NZD | Money out | Money out 5,000.00 |
| T7 | Thu 2 Jul | `Fee` (the advisory fee charge of June) | N1 −17.75 NZD `Fee` (`Advisory`) | Net: no flow. Gross: money out | Net: no flow. Gross: money out 17.75 |
| T8 | Thu 2 Jul | `Fee` (the advisory fee charge of June) | U1 −4.24 USD `Fee` (`Advisory`) | Net: no flow. Gross: money out | Net: no flow. Gross: money out 7.36 (4.24 × 1.7350) |

The pair USD → NZD has a stored row for every day from 17 June to 5 July, except 25 to 30 June. The row of Wednesday 24 June (1.7320) is 4 days old on Sunday 28 June and still used. On Monday 29 and Tuesday 30 June it is 5 and 6 days old, so the USD total of those days is not folded (valuation-history R10). Both days are incomplete for the Customer, although both accounts have a complete stored valuation of them.

The days. "Value" is the fold of the day (R6): the NZD total, plus the USD total at the rate of the day, rounded to 2 places. The net index starts at 1 and is multiplied by each net factor (account-performance R16).

| Day | N1 stored (NZD) | U1 stored (USD) | USD → NZD (row of) | U1 in NZD | Value (NZD) | Complete | In | Out | Net factor | Net index |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Mon 15 Jun | 60,000.00 | — | — | — | 60,000.00 | yes | 60,000.00 | | 60,000.00 / 60,000.00 = 1.0000000000 | 1.0000000000 |
| Tue 16 Jun | 59,970.00 | — | — | — | 59,970.00 | yes | | | 0.9995000000 | 0.9995000000 |
| Wed 17 Jun | 60,170.00 | 0.00 | 1.7150 | 0.00 | 60,170.00 | yes | | | 1.0033350008 | 1.0028333333 |
| Thu 18 Jun | 43,070.00 | 9,860.00 | 1.7200 | 16,959.20 | 60,029.20 | yes | | | 60,029.20 / 60,170.00 = 0.9976599634 | 1.0004866666 |
| Fri 19 Jun | 43,270.00 | 9,850.00 | 1.7250 | 16,991.25 | 60,261.25 | yes | | | 1.0038656187 | 1.0043541666 |
| Sat 20, Sun 21 Jun | 43,270.00 | 9,850.00 | 1.7250 | 16,991.25 | 60,261.25 | yes | | | 1.0000000000 | 1.0043541666 |
| Mon 22 Jun | 43,370.00 | 11,900.00 | 1.7300 | 20,587.00 | 63,957.00 | yes | 3,460.00 | | 63,957.00 / 63,721.25 = 1.0036997077 | 1.0080699834 |
| Tue 23 Jun | 43,170.00 | 11,825.00 | 1.7280 | 20,433.60 | 63,603.60 | yes | | | 0.9944744125 | 1.0024998045 |
| Wed 24 Jun | 43,470.00 | 11,950.00 | 1.7320 | 20,697.40 | 64,167.40 | yes | | | 1.0088642781 | 1.0113862416 |
| Thu 25 Jun | 43,570.00 | 12,000.00 | 1.7320 (24 Jun) | 20,784.00 | 64,354.00 | yes | | | 1.0029080187 | 1.0143273717 |
| Fri 26 Jun | 43,370.00 | 11,975.00 | 1.7320 (24 Jun) | 20,740.70 | 64,110.70 | yes | | | 0.9962193492 | 1.0104925541 |
| Sat 27, Sun 28 Jun | 43,370.00 | 11,975.00 | 1.7320 (24 Jun) | 20,740.70 | 64,110.70 | yes | | | 1.0000000000 | 1.0104925541 |
| Mon 29 Jun | 38,470.00 | 12,050.00 | too old (24 Jun) | none | 38,470.00 | **no** | | 5,000.00 | none | none |
| Tue 30 Jun | 38,670.00 | 12,025.00 | too old (24 Jun) | none | 38,670.00 | **no** | | | none | none |
| Wed 1 Jul | 38,770.00 | 12,100.00 | 1.7400 | 21,054.00 | 59,824.00 | yes | | | bridged: 1.0117362768 | 1.0223519744 |
| Thu 2 Jul | 38,552.25 | 12,045.76 | 1.7350 | 20,899.39 | 59,451.64 | yes | | | 59,451.64 / 59,824.00 = 0.9937757422 | 1.0159885921 |
| Fri 3 Jul | 38,852.25 | 12,145.76 | 1.7380 | 21,109.33 | 59,961.58 | yes | | | 1.0085773916 | 1.0247031241 |
| Sat 4, Sun 5 Jul | 38,852.25 | 12,145.76 | 1.7380 | 21,109.33 | 59,961.58 | yes | | | 1.0000000000 | 1.0247031241 |

The gross factor of a day equals the net factor, except on Thursday 2 July, when the two fees are money out: (59,451.64 + 17.75 + 7.36) / 59,824.00 = 0.9941954734. The gross index ends at 1.0251359179.

Thursday 18 June, the day of the conversion. No money came from outside, so the factor is the value over the value of the day before. The value fell by 140.80: `AAA` fell from 2.02 to 2.01 on 10,000 shares (−100.00), and the conversion cost 40.80 against the rate of the day: 17,000.00 NZD left N1, and the 9,860.00 USD that arrived in U1 are worth 16,959.20 at 1.7200.

The bridged sub-period runs from Sunday 28 June to Wednesday 1 July, 3 days. The withdrawal left at the end of the first day, so it was gone for two days of the three (account-performance R14):

```text
gain    = 59,824.00 − 64,110.70 + 5,000.00 = 713.30
capital = 64,110.70 − 5,000.00 × 2/3      = 60,777.3667
factor  = 1 + (713.30 / 60,777.3667)      = 1.0117362768
```

The answers:

| Period asked for | Time-weighted, net | Time-weighted, gross | Money-weighted, net | Money-weighted, gross |
| --- | --- | --- | --- | --- |
| No dates: 15 June to 5 July, 21 days | 2.4703 %, approximate, 2 days bridged | 2.5136 % | 2.4664 % | 2.5078 % |
| 15 June to 28 June, 14 days | 1.0493 % | 1.0493 % | 1.0542 % | 1.0542 % |
| 2 July to 5 July, 4 days. The opening value is the 59,824.00 of 1 July | 0.2300 % | 0.2723 % | 0.2300 % | 0.2720 % |
| 15 June to 29 June | none: `ClosingIncomplete` | none | none | none |
| 1 July to 5 July | none: `OpeningIncomplete` (30 June) | none | none | none |

For the first period: money in 63,460.00; money out 5,000.00; advisory fees 25.11; trade fees 47.25 (30.00 + 10.00 × 1.7250); gain 59,961.58 − 0.00 − 63,460.00 + 5,000.00 = 1,501.58; gain before advisory fees 1,526.69. The gain can be checked from its parts: 852.25 (N1 in NZD: `AAA` +900.00, the trade fee −30.00, the advisory fee −17.75) + 690.13 (U1 in NZD: its end value of 21,109.33 less the 16,959.20 and the 3,460.00 that went in at the rates of their days) − 40.80 (the conversion).

The money-weighted rate of the first period is the daily factor `g` = 1.00116091 that solves (account-performance R19):

```text
60,000.00 × g^21 + 3,460.00 × g^14 − 5,000.00 × g^6 = 59,961.58
```

and the return is `g^21 − 1` = 2.4664 %.

The accounts beside the total, each in its own currency and over its own days (R18):

| Account | Period | Time-weighted, net | Time-weighted, gross | Money-weighted, net | Money-weighted, gross |
| --- | --- | --- | --- | --- | --- |
| N1 (NZD) | 15 June to 5 July, 21 days | 2.0505 % | 2.0975 % | 1.9005 % | 1.9401 % |
| U1 (USD) | 18 June to 5 July, 18 days: its first day with money in | 2.3919 % | 2.4280 % | 2.5042 % | 2.5415 % |

What the example shows:

- **A conversion is no flow to the Customer, and its cost is in the return** (R11). To N1 the 17,000.00 are money out; to the Customer nothing left. The 40.80 lower the factor of 18 June.
- **A flow is folded at the rate of its own day** (R12). The deposit of 2,000.00 USD is 3,460.00 NZD at the 1.7300 of 22 June, the rate that also folds the value of that day, so the day's factor is neutral for it.
- **The Customer's return holds the currency.** U1 earned 2.39 % in USD. In NZD it earned more, because the USD rose from 1.7200 to 1.7380. The Customer's 2.47 % is not an average of the two account figures and cannot be made from them.
- **A rate that is too old makes a day incomplete, not wrong** (R7). The 38,470.00 of 29 June leave the USD account out and are never used as a value. The return runs across the two days as one sub-period and is marked approximate.
- **A flow in the reporting currency needs no rate.** The withdrawal of 29 June is in NZD, so the bridge has its amount. Had it left U1, it would have no value in NZD, and no period that holds 29 June would have a return (R13).
- **The account's own return is not approximate.** N1 and U1 each have a complete stored valuation of 29 and 30 June. Only the total is missing a rate.
- **An account that starts later is not missing before it starts** (R3). 15 and 16 June count one account.
- **Fees in two currencies are one gross figure**: 17.75 + 7.36 = 25.11 over 59,824.00 on the day they were collected.

---

## 2. Scope

**In**

- Domain: `LegEffect.Internal`, `LegEffects.ForCustomer`; `FxFold.ValueOf`; `ReturnFlow` and `ReturnAmounts` widened (§5); `AccountReturn.Compute` with a leg that has no value (R17)
- Application: `FoldedDays` (the folded days of a set of Custodial accounts, which the funds under management series reads too), `CustomerPerformance`, query `GetCustomerPerformance`
- HTTP: `GET /users/customers/{id}/performance`
- Tests listed in §10

**Out**

- The performance report, its charts and `ReportChart`: [performance-report.md](performance-report.md) (roadmap PF3), which also adds the return of each month and the contributed value of a day to this read (R20, R21)
- Any portal page: roadmap PF4, [adviser-portal-performance.md](../adviser-portal/adviser-portal-performance.md) for the Adviser Portal and [customer-portal-performance.md](../customer-portal/customer-portal-performance.md) for the Customer Portal
- External accounts, also their stored closed days (R2)
- The return of an Adviser's book or of the firm (roadmap §7). Their amounts, with no return, are the movement of funds under management ([funds-under-management-report.md](funds-under-management-report.md); accepted 2026-12-10, landed 2026-12-10)
- A currency the caller names, a reporting currency per Customer, and a history of the reporting currency (R9)
- The return of an account in the reporting currency, and what each account or currency added to the total (roadmap §7: contribution)
- Stored returns, a run, a marker on the Customer (roadmap §1.3)
- A change to any rule of account-performance: the table of effects for an account, the factor, the index, the money-weighted rate, the statuses, the rounding
- A change to `GET /accounts/{id}/performance` or to `GET /net-worth/funds-under-management`: both answer as before
- A change to any stored valuation, to any Transaction or to `TestSeed`

---

## 3. Stories

1. As an Adviser I read how all the accounts the platform holds for one of my Customers did together over a period, in one currency, so that I can speak about the Customer and not about one account.
2. As a Customer I read the same for myself, before and after the fee I pay for advice.
3. As a Customer who moved money between my own accounts I see a return that the move did not change, apart from what a conversion cost me.
4. As a reader of the figure I can see which currency it is in, which days it could not use and why, and I get no figure for a period that starts or ends on a day with no value.
5. As a reader I see the return of each account beside the total, and I can open the account's own read for its days and flows.
6. As a developer I work the return out by hand from the stored valuations, the rate each day names and the flows the answer lists, and get the figures the route returns.
7. As the platform I get the same answer for the same Customer and period every time I ask, as long as the reporting currency and the rates of days that are not closed stay as they are, so that roadmap PF3 can print it.
8. As an Adviser I cannot read the performance of another Adviser's Customer, and a firm cannot read another firm's (404).

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Access.** `GET /users/customers/{id}/performance` takes `accounts.read` with the Customer's scope, as `GET /users/customers/{id}/net-worth` does (net-worth R1, R3, R9; tax-year-events R1). A TenantAdmin reads any Customer of the Tenant, an Adviser an assigned Customer, a Customer themselves, a SystemAdmin a Customer of any Tenant. Missing / dead Bearer → 401, never 302. Policy fail → 403. A disabled current tenant → 403. A Customer of another Tenant, an unassigned Customer, another Customer, or a missing id → 404. `{id}` is the Customer's `PublicId`. The route takes no `tenantId`. Whoever may read the Customer sees every field, the Customer included (roadmap Q14). |

### 4.2 The accounts and the period

| ID | Rule |
| --- | --- |
| R2 | **The accounts** (roadmap Q1). The Custodial accounts of the Customer, whatever the status of the Account or of the Customer (valuation-history R4). An External account is never counted, also not for its stored closed days. A Customer with no Custodial account answers 200 with `status` `NoCustodialAccount` and no figure. A Customer whose Custodial accounts have no day of R4 answers 200 with `status` `NotValued` and no figure, whatever the dates. Any other answer has `status` `Ok`. |
| R3 | **Expected accounts.** An account of R2 is **expected** on a day by valuation-history R6: from its first day and, for a Closed account, through the day its latest closure completed. So an account opened inside the period is in the total from its first day, and an account closed inside the period through the day it was closed. `accounts` on a day is the number of accounts expected on it. The Customers of a report batch are found by the same accounts on the same days ([report-batches.md](report-batches.md) R7; accepted 2026-12-08, landed 2026-12-09). |
| R4 | **First day and valued through.** The **first day** of the Customer is the earliest day one of its accounts has a stored valuation for. The Customer is **valued through** the latest day that at least one of its accounts has a stored valuation for and on which no expected account lacks one. That is the `valuedThrough` of its Open accounts when the run stored them all; the earlier day when the run failed on one of them; and, when every account is Closed, the day the last one was closed. |
| R5 | **The period.** As account-performance R3, with the first day and the `valuedThrough` of the Customer. `from` and `to` are days (`yyyy-MM-dd`), inclusive. `to` defaults to `valuedThrough`. `to` after `valuedThrough` → 400 `errors.To` (`A return can be read only up to the last day the Customer is valued for.`). `to` before the first day → 400 `errors.To`. `from` defaults to the first day, and a `from` before the first day is read as the first day. `from` after `to` → 400 `errors.From`. Not a date → 400 `errors.From` / `errors.To`. More than 3,660 days → 400 `errors.From` (`A period covers at most 3,660 days.`). Then, when the opening value is 0 (R8) and the day `from` has no money in, the period starts at the first day in it that has money in. The answer's `from` is the day the period starts; `dayCount` is the number of days from it to `to`. |

### 4.3 The value of a day

| ID | Rule |
| --- | --- |
| R6 | **The fold of the day** (roadmap M1, Q15). The value of a day is the folded total of valuation-history R10 and R11 over the stored valuations of that day of the accounts expected on it: per currency, the sum of their `total`, not rounded again; each currency other than the reporting currency converted once, with the stored row of the directed pair into the reporting currency with the latest date on or before the day, not more than 4 days older than the day, rounded to the decimal places of the reporting currency. For a closed day of the Tenant the row is the newest that is not late for that day (closed-day-market-data R5, R7 c). The read values no account again and reads no price for a value. |
| R7 | **Complete.** A day is **complete** by valuation-history R7: every account expected on it has a stored valuation of the day, each of them is complete, and every currency of the day is `Folded`. A day with no expected account has a value of 0 and is complete (valuation-history R8). The value of an incomplete day leaves the missing parts out and is never used as a value (account-performance R5); the answer shows it with `complete` `false` and the reason: `incompleteAccounts`, `missingAccounts` and the status of each currency line. |
| R8 | **Opening and closing value.** The opening day is the day before `from`. The opening value is the value of that day (R6), complete or not by R7; when `from` is the first day of the Customer there is none, and the opening value is 0 and counts as complete. The closing value is the value of `to`. |
| R9 | **The reporting currency** (roadmap Q15). Every figure of the Customer is in the Tenant's `ReportingCurrency` as it is when the read is made, for every day the read covers (valuation-history R9). The answer names it in `currency`. The platform keeps no history of the reporting currency: when it changes, every figure of every period changes on the next read, and the stored valuations do not. Nothing is stored here either; the record of what was reported is the PDF of the performance report, which prints the currency and every rate it used ([performance-report.md](performance-report.md) R15, R18, R25). |

### 4.4 The flows

| ID | Rule |
| --- | --- |
| R10 | **The legs.** Every cash leg and every security leg on an account of R2 has the effect of account-performance R7–R11, the day of account-performance R6 and an **amount** in the Account's currency: the signed amount of a cash leg, and for a security flow the value of account-performance R9. |
| R11 | **An internal movement** (roadmap Q16). A cash leg with the effect `Flow`, of a Transaction of type `InternalTransfer` or `FxConversion` (for a Reversal, the type of its original), whose other cash leg is on another account of R2, has the effect `Internal` to the Customer: the money moved inside what is measured. An `Internal` leg is an external flow in no figure, net or gross, and is in no amount of R17. Both legs of the Transaction have it, on the same day. The legs of a transfer in one currency cancel in the value of the day. The legs of a conversion do not: the value of the day changes by the difference between the two legs at the rate of the fold, and that difference is part of the return. On the platform's own rules every transfer and every conversion on a Custodial account is between two Custodial accounts of one Customer (internal-transfers R8; fx-conversions R7, R8), so each is internal; the rule is written by the legs, so that a row with its other leg elsewhere stays a `Flow`. Money that moves between a Custodial and an External account of the Customer is no transfer on the platform: it is a withdrawal or a deposit on the Custodial side (internal-transfers R8), and an external flow here, because the External account is outside what is measured. The movement of funds under management reads this rule with the accounts of its scope in place of the accounts of one Customer; since every transfer and conversion is inside one Customer, a leg that is internal here is internal to the firm and to the Customers of an Adviser ([funds-under-management-report.md](funds-under-management-report.md) R8; accepted 2026-12-10, landed 2026-12-10). A deal of units is no flow of the account and so none of the Customer ([fund-dealing.md](fund-dealing.md) R21; accepted 2026-12-26, landed 2026-12-26). Nor is a compensation for a pricing error ([fund-pricing-errors.md](fund-pricing-errors.md) R30; accepted 2026-12-27, landed 2026-12-27). |
| R12 | **The value of a leg** (roadmap Q15). The **value** of a leg is its amount in the reporting currency. When the Account's currency is the reporting currency it is the amount. Otherwise it is `Round(amount × rate, dp, AwayFromZero)`, with the rate of the row the fold of the leg's day used for that currency (R6) and `dp` the decimal places of the reporting currency. Each leg is folded on its own; the amounts of a day are sums of values. Fee income values each of its amounts by this rule, at the row of the amount's own day ([fee-income-report.md](fee-income-report.md) R10; accepted 2026-12-10, landed 2026-12-10). |
| R13 | **A leg with no value** (roadmap M4). A leg has no value when the currency of its Account is not `Folded` on its day (`NoRate`, `StaleRate`), or when its amount is none (account-performance R9). It is never folded with an older row, at a rate of 1 or at 0. An external flow with no value leaves the period without a return (R15). An `Internal` leg needs no value, and the lack of one changes nothing. |

### 4.5 The returns

| ID | Rule |
| --- | --- |
| R14 | **The calculation.** The four returns are those of account-performance R13–R22, worked out on the days of R6–R8 and on the external flows of R10–R12 at their values: the sub-periods between complete days; the factor of a sub-period with money in from the start of its day and money out from the end; a sub-period with no capital not linked; the index rounded to 10 decimals at each step; a bridged sub-period across incomplete days, with `approximate` and `bridgedDays`; the money-weighted rate as the internal rate of return with daily flows, solved by halving; a figure annualised only above 365 days. The gross figures count each `AdvisoryFee` leg at its value on the day it was collected (account-performance R10). Nothing differs from an account but the inputs. |
| R15 | **Statuses.** Those of account-performance R18 and R21, the first that applies: `OpeningIncomplete`; `ClosingIncomplete`; `FlowNotValued` (an external flow of the period, an advisory fee among them, has no value, R13); `NoCapital`; for a money-weighted return `NoSolution`; `Ok`. Only `Ok` has a figure. Net and gross share the status of the time-weighted return. |
| R16 | **What the figures hold.** A return of the Customer is in the reporting currency, so the change of a rate on an account in another currency is part of it, and so is what a conversion gained or lost against the rate of its day (R11). Both figures are after trade fees and before the Customer's own tax: RWT and NRWT are money out, foreign withholding tax lowers the return (account-performance R10, R11). What is not counted is account-performance R12: income earned and not posted, a fee accrued and not collected, the unpaid advisory fee. |

### 4.6 The amounts

| ID | Rule |
| --- | --- |
| R17 | **Amounts of the period.** As account-performance R23, in the reporting currency, each leg at its value (R12): `moneyIn`, `moneyOut`, `withholdingTax`, `advisoryFees`, `tradeFees`, `income`, `foreignTax`, `gain`, `gainBeforeAdvisoryFees` and `fees`, the total of the advisory fees and the trade fees ([customer-statement.md](customer-statement.md) R28, landed 2026-12-08). An `Internal` leg is in none of them. A sum that holds a leg with no value is `null`, and so is an amount that needs an opening or a closing value that is incomplete. `gain = endValue − startValue − moneyIn + moneyOut`. |

### 4.7 The accounts beside the total

| ID | Rule |
| --- | --- |
| R18 | **The return of each account.** `accounts` has one entry for each account of R2 that is expected on at least one day of the period, in the order the accounts were created. An entry is the performance of that account by account-performance, in the Account's own currency, for the Customer's period cut to the account's days: from the later of `from` and the account's first day, to the earlier of `to` and the account's `valuedThrough`. Every rule of account-performance holds for it as written: a transfer and a conversion are flows to the account (account-performance R7), and its period starts at its first day with money in when nothing was there before. The entry names the days it used. An entry is not converted, and the entries do not add up to the Customer's figures: they are in several currencies, and they count internal movements as flows. |

### 4.8 The read

| ID | Rule |
| --- | --- |
| R19 | **Route.** `GET /users/customers/{id}/performance?from=&to=` → 200 with the item of R20. Both parameters are optional (R5) and are the only ones. With neither, the answer covers the Customer from the first funded day to `valuedThrough`. |
| R20 | **Item.** `{ customerId, currency, status, from, to, dayCount, firstDay, valuedThrough, startValue, endValue, amounts, timeWeighted, moneyWeighted, months, accounts, flows, days }`. `currency` is the reporting currency (R9). `amounts`, `timeWeighted` and `moneyWeighted` have the shape of account-performance R25. An entry of `accounts` is `{ accountId, currency, from, to, dayCount, startValue, endValue, amounts, timeWeighted, moneyWeighted }` (R18). `months` is the return of each month of the period, as account-performance R25, in the reporting currency ([performance-report.md](performance-report.md) R1–R3); an entry of `accounts` has none. With a `status` other than `Ok` (R2) every field after `status` is `null`, and `months`, `accounts`, `flows` and `days` are empty. |
| R21 | **Flows and days.** `flows` lists every leg whose effect is `Flow`, `WithholdingTax`, `AdvisoryFee` or `Internal`, in the order of their Transactions' `bookedAt`: `{ date, transactionId, accountId, type, effect, currency, amount, value, instrumentId, quantity, valuedFrom }`. `currency` and `amount` are those of the Account (R10); `value` is in the reporting currency (R12), `null` for a leg with no value; the other fields are those of account-performance R26. `days` has one item per day from `from` to `to`, oldest first: `{ date, value, complete, accounts, incompleteAccounts, missingAccounts, currencies, moneyIn, moneyOut, advisoryFee, contributed, status, factor, grossFactor, index, grossIndex }`. `contributed` is the contributed value of account-performance R26, from the folded amounts ([performance-report.md](performance-report.md) R4). `currencies` is the fold of the day, one line per currency as valuation-history R12: `{ currency, total, status, fx, value }`, so that the rate of a day is read where the day is. `moneyIn`, `moneyOut` and `advisoryFee` are sums of values, `null` when a leg they hold has none. The other fields are those of account-performance R26. There is no paging. |
| R22 | **A read only.** It writes nothing, takes no lock, raises no domain event and takes no `Idempotency-Key`. It reads `Accounts`, `AccountClosures`, `StoredValuations`, `StoredValuationLines`, `Transactions` with their legs and details, `FxRates` and the Tenant's reporting currency, and, for a security flow with no stored line, the stored prices and rates (account-performance R27). It calls no outside party. |
| R23 | **When an answer can change.** The stored valuations and the Transactions of a stored day do not change (account-performance R28). Three inputs are read when the performance is read. The reporting currency: a change of it changes every figure (R9). The rate rows of the fold: a row stored later for a day that is not closed can change the value of that day and of its flows, or make an incomplete day complete; for a closed day it cannot (closed-day-market-data R5). And the price of a security flow with no stored line (account-performance R28). The Customer's `valuedThrough` moves forward with the daily run. |

Policies: none added. `accounts.read` reads the route.

---

## 5. Domain

| Type | Kind | Change |
| --- | --- | --- |
| `LegEffect` | Enum (existing, `src/Domain/Performance`) | New value `Internal = 7`: a `Flow` leg of a transfer or a conversion between two Custodial accounts of one Customer (R11). An account's own read never has it |
| `LegEffects` | Static rule (existing) | New `ForCustomer(effect, type, otherLegOnCustomer)`: `Internal` for a `Flow` leg of an `InternalTransfer` or `FxConversion` whose other cash leg is on a Custodial account of the Customer, else the effect unchanged. `type` is the original's for a Reversal. `IsExternal` is `false` for `Internal`, net and gross |
| `FxFold` | Static (existing, `src/Domain/Valuations`) | New `ValueOf(amount, line, decimalPlaces)`: an amount in the currency of a fold line, at the rate of that line (R12): the amount itself for the reporting currency, none for a line that is not `Folded`. `Compute` is unchanged |
| `ReturnFlow` | Value (existing) | Gains what the Customer's answer lists of a leg: the Account, its currency and the amount in it (R21). In the Customer's inputs `Amount` is the value of R12 |
| `ReturnAmounts` | Value (existing) | `WithholdingTax`, `AdvisoryFees`, `TradeFees`, `Income` and `ForeignTax` may be none (R17). For an account they never are: only a security flow can lack a value there |
| `AccountReturn` | Value (existing) | `Compute` is called with the folded days and the folded flows of a Customer. One change: a sum that holds a leg with no value is none, and so is the `AdvisoryFee` of such a day (R17, R21). No formula changes. The name is kept |
| `ReturnDay`, `ReturnStatus`, `ReturnDayStatus`, `MoneyWeightedRate`, `FoldLine`, `FoldedTotal`, `ValuationRules` | Existing | No change |

```text
one Customer, reporting currency R, day d
  expected(d) = Custodial accounts with firstDay <= d (<= closure day if Closed)      (R3)
  value(d)    = FxFold of sum(stored.total) per currency of expected(d)                (R6)
  complete(d) = none missing, none incomplete, every currency Folded                   (R7)
one leg on account A (currency C) on day d
  effect = account-performance R7; Internal when a transfer or a conversion
           has its other leg on a Custodial account of the Customer                    (R11)
  value  = amount            when C = R
           Round(amount × rate(C→R, d), dp(R))   the row value(d) used                 (R12)
           none              when C is not Folded on d                                 (R13)
returns  = AccountReturn.Compute(value(open), complete(open), days, external flows)    (R14)
```

Invariants:

- The two legs of an internal transfer in one currency leave the value of the day unchanged.
- A Customer with one account in the reporting currency, and no transfer or conversion, has the returns and the amounts of that account.
- A leg has a value if and only if its amount is known and its currency is folded on its day.
- An `Internal` leg is in no factor, no money-weighted equation and no amount.
- A figure exists only with status `Ok`; no figure is made from an incomplete day or from a flow with no value.

Domain events: none. A return is not an entity and is not stored.

[domain-model.md](../domain-model.md) §8.30 lists these types for an account and for a Customer, and §8.22 `FxFold.ValueOf`.

---

## 6. Database

None. No script.

The read for one Customer is: its Custodial accounts with `Created` and `Status`, and the `CompletedAt` of the latest completed closure of each Closed one; per day and currency the sum of `Total` of the stored valuations of those accounts, with the number stored and the number incomplete, from the opening day to `to`; the first and the last stored day of each account; the rate rows of each other currency into the reporting currency, once per pair, from 4 days before the opening day to `to`; and the legs of each account as account-performance §6. No new index: the stored days are read by `UQ_StoredValuations_AccountId_ValuationDate`, the legs by the indexes account-performance names.

---

## 7. Application use cases

| Kind | Name | Change |
| --- | --- | --- |
| Service | `FoldedDays` (new, `src/Application/Valuations`) | `ReadAsync(tenant, accounts, from, to)` → for each day the fold lines, the folded total, `accounts`, `incompleteAccounts`, `missingAccounts` and `complete`: valuation-history R5–R11 for a given set of Custodial accounts. It is the body of the handler of `GetFundsUnderManagement`, moved, with the rate rows read once per pair and the cut of a closed day. It names the Tenant itself and reads no current user, so that a `worker` job can call it. A third caller is the movement of funds under management ([funds-under-management-report.md](funds-under-management-report.md) §7; accepted 2026-12-10, landed 2026-12-10) |
| Query | `GetFundsUnderManagement` (existing) | Finds its scope as before and calls `FoldedDays`. Its answer does not change |
| Service | `CustomerPerformance` (new, `src/Application/Performance`) | `ForPeriodAsync(customer, from, to)`: R2–R18. The accounts and their days (`ValuationDays`); the first day, `valuedThrough` and the period; `FoldedDays` from the opening day; `AccountFlows` for each account, `LegEffects.ForCustomer` and `FxFold.ValueOf` for each leg; `AccountReturn.Compute`; and `AccountPerformance` for each account of R18. The one place the performance of a Customer is worked out; the generator of the performance report calls it on `worker`. Its first part is `PeriodAsync(customer, from, to)`: the status of R2, the first day, `valuedThrough` and the period of R5 or its refusal, from the accounts and the bounds of their stored valuations, which the request of that report calls alone ([performance-report.md](performance-report.md) R11, §7). The schedule side of that report calls it too, with no date, to refuse a schedule for a Customer with no Custodial account ([report-schedule-period.md](report-schedule-period.md) R14; landed 2026-12-08). It names the Customer and the Tenant itself and does not depend on the tenant query filter The Customer statement is a further caller of both: its request side of `PeriodAsync`, its generator of `ForPeriodAsync` ([customer-statement.md](customer-statement.md) R6, R10, landed 2026-12-08) |
| Service | `AccountFlows`, `AccountPerformance` (existing) | No change. `AccountPerformance.ForPeriodAsync` is called with days inside the account's own, so it refuses none. `AccountFlows` gains a read of the legs of a set of accounts, which this read may call for the accounts of the Customer; the legs and the answer do not change ([funds-under-management-report.md](funds-under-management-report.md) R20; accepted 2026-12-10, landed 2026-12-10) |
| Query | `GetCustomerPerformance` (new) | R1, R19–R21: finds the Customer as `GetCustomerNetWorth` does (`AccountScope.ReadableCustomerAsync`), checks the form of `from` and `to`, calls `CustomerPerformance`, maps the item |

Where each rule lives:

| Rule | Where |
| --- | --- |
| What a leg is to a Customer (R11) | `LegEffects.ForCustomer`; `CustomerPerformance` finds the other leg among the legs it read |
| The value of a day and whether it is complete (R3, R6, R7) | `FoldedDays`, with `FxFold.Compute` and `ValuationDays` |
| The value of a leg (R12, R13) | `FxFold.ValueOf`, with the fold line of the leg's day |
| The accounts, the first day, `valuedThrough`, the period, the opening value (R2, R4, R5, R8) | `CustomerPerformance` |
| The returns, the statuses and the amounts (R14, R15, R17) | `AccountReturn.Compute`, unchanged but for a leg with no value |
| The return of each account (R18) | `AccountPerformance` |
| Scope and the 404 (R1) | The Customer lookup `GetCustomerNetWorth` already uses |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/users/customers/{id}/performance` | `accounts.read` | 200 item | 400 / 401 / 403 / 404 |

### 8.1 Bodies

`GET /users/customers/{id}/performance` with no parameter (§1.1), `months` and `flows` in full and four of the 21 `days`:

```json
{
  "customerId": "<customer publicId>",
  "currency": "NZD",
  "status": "Ok",
  "from": "2026-06-15",
  "to": "2026-07-05",
  "dayCount": 21,
  "firstDay": "2026-06-15",
  "valuedThrough": "2026-07-05",
  "startValue": 0.00,
  "endValue": 59961.58,
  "amounts": {
    "moneyIn": 63460.00,
    "moneyOut": 5000.00,
    "withholdingTax": 0.00,
    "advisoryFees": 25.11,
    "tradeFees": 47.25,
    "income": 0.00,
    "foreignTax": 0.00,
    "gain": 1501.58,
    "gainBeforeAdvisoryFees": 1526.69,
    "fees": 72.36
  },
  "timeWeighted": {
    "status": "Ok",
    "approximate": true,
    "bridgedDays": 2,
    "noCapitalDays": 0,
    "unlinkedGain": 0.00,
    "net": { "returnPercent": 2.4703, "annualisedPercent": null },
    "gross": { "returnPercent": 2.5136, "annualisedPercent": null }
  },
  "moneyWeighted": {
    "net": { "status": "Ok", "returnPercent": 2.4664, "annualisedPercent": null },
    "gross": { "status": "Ok", "returnPercent": 2.5078, "annualisedPercent": null }
  },
  "months": [
    {
      "month": "2026-06", "from": "2026-06-15", "to": "2026-06-30", "dayCount": 16, "through": "2026-06-28",
      "endValue": null, "moneyIn": 63460.00, "moneyOut": 5000.00, "advisoryFees": 0.00, "approximate": true,
      "net": { "returnPercent": 1.0493, "toDatePercent": 1.0493 },
      "gross": { "returnPercent": 1.0493, "toDatePercent": 1.0493 }
    },
    {
      "month": "2026-07", "from": "2026-07-01", "to": "2026-07-05", "dayCount": 5, "through": "2026-07-05",
      "endValue": 59961.58, "moneyIn": 0.00, "moneyOut": 0.00, "advisoryFees": 25.11, "approximate": true,
      "net": { "returnPercent": 1.4063, "toDatePercent": 2.4703 },
      "gross": { "returnPercent": 1.4491, "toDatePercent": 2.5136 }
    }
  ],
  "accounts": [
    {
      "accountId": "<N1>",
      "currency": "NZD",
      "from": "2026-06-15",
      "to": "2026-07-05",
      "dayCount": 21,
      "startValue": 0.00,
      "endValue": 38852.25,
      "amounts": { "moneyIn": 60000.00, "moneyOut": 22000.00, "withholdingTax": 0.00, "advisoryFees": 17.75, "tradeFees": 30.00, "income": 0.00, "foreignTax": 0.00, "gain": 852.25, "gainBeforeAdvisoryFees": 870.00, "fees": 47.75 },
      "timeWeighted": { "status": "Ok", "approximate": false, "bridgedDays": 0, "noCapitalDays": 0, "unlinkedGain": 0.00,
        "net": { "returnPercent": 2.0505, "annualisedPercent": null },
        "gross": { "returnPercent": 2.0975, "annualisedPercent": null }
      },
      "moneyWeighted": {
        "net": { "status": "Ok", "returnPercent": 1.9005, "annualisedPercent": null },
        "gross": { "status": "Ok", "returnPercent": 1.9401, "annualisedPercent": null }
      }
    },
    {
      "accountId": "<U1>",
      "currency": "USD",
      "from": "2026-06-18",
      "to": "2026-07-05",
      "dayCount": 18,
      "startValue": 0.00,
      "endValue": 12145.76,
      "amounts": { "moneyIn": 11860.00, "moneyOut": 0.00, "withholdingTax": 0.00, "advisoryFees": 4.24, "tradeFees": 10.00, "income": 0.00, "foreignTax": 0.00, "gain": 285.76, "gainBeforeAdvisoryFees": 290.00, "fees": 14.24 },
      "timeWeighted": { "status": "Ok", "approximate": false, "bridgedDays": 0, "noCapitalDays": 0, "unlinkedGain": 0.00,
        "net": { "returnPercent": 2.3919, "annualisedPercent": null },
        "gross": { "returnPercent": 2.4280, "annualisedPercent": null }
      },
      "moneyWeighted": {
        "net": { "status": "Ok", "returnPercent": 2.5042, "annualisedPercent": null },
        "gross": { "status": "Ok", "returnPercent": 2.5415, "annualisedPercent": null }
      }
    }
  ],
  "flows": [
    { "date": "2026-06-15", "transactionId": "<T1>", "accountId": "<N1>", "type": "TransferIn", "effect": "Flow", "currency": "NZD", "amount": 60000.00, "value": 60000.00, "instrumentId": null, "quantity": null, "valuedFrom": null },
    { "date": "2026-06-18", "transactionId": "<T3>", "accountId": "<N1>", "type": "FxConversion", "effect": "Internal", "currency": "NZD", "amount": -17000.00, "value": -17000.00, "instrumentId": null, "quantity": null, "valuedFrom": null },
    { "date": "2026-06-18", "transactionId": "<T3>", "accountId": "<U1>", "type": "FxConversion", "effect": "Internal", "currency": "USD", "amount": 9860.00, "value": 16959.20, "instrumentId": null, "quantity": null, "valuedFrom": null },
    { "date": "2026-06-22", "transactionId": "<T5>", "accountId": "<U1>", "type": "TransferIn", "effect": "Flow", "currency": "USD", "amount": 2000.00, "value": 3460.00, "instrumentId": null, "quantity": null, "valuedFrom": null },
    { "date": "2026-06-29", "transactionId": "<T6>", "accountId": "<N1>", "type": "TransferOut", "effect": "Flow", "currency": "NZD", "amount": -5000.00, "value": -5000.00, "instrumentId": null, "quantity": null, "valuedFrom": null },
    { "date": "2026-07-02", "transactionId": "<T7>", "accountId": "<N1>", "type": "Fee", "effect": "AdvisoryFee", "currency": "NZD", "amount": -17.75, "value": -17.75, "instrumentId": null, "quantity": null, "valuedFrom": null },
    { "date": "2026-07-02", "transactionId": "<T8>", "accountId": "<U1>", "type": "Fee", "effect": "AdvisoryFee", "currency": "USD", "amount": -4.24, "value": -7.36, "instrumentId": null, "quantity": null, "valuedFrom": null }
  ],
  "days": [
    {
      "date": "2026-06-18", "value": 60029.20, "complete": true, "accounts": 2, "incompleteAccounts": 0, "missingAccounts": 0,
      "currencies": [
        { "currency": "NZD", "total": 43070.00, "status": "Folded", "fx": null, "value": 43070.00 },
        { "currency": "USD", "total": 9860.00, "status": "Folded", "fx": { "rate": 1.72, "date": "2026-06-18", "source": "Frankfurter" }, "value": 16959.20 }
      ],
      "moneyIn": 0.00, "moneyOut": 0.00, "advisoryFee": 0.00, "contributed": 60000.00, "status": "Daily",
      "factor": 0.9976599634, "grossFactor": 0.9976599634, "index": 1.0004866666, "grossIndex": 1.0004866666
    },
    {
      "date": "2026-06-29", "value": 38470.00, "complete": false, "accounts": 2, "incompleteAccounts": 0, "missingAccounts": 0,
      "currencies": [
        { "currency": "NZD", "total": 38470.00, "status": "Folded", "fx": null, "value": 38470.00 },
        { "currency": "USD", "total": 12050.00, "status": "StaleRate", "fx": { "rate": 1.732, "date": "2026-06-24", "source": "Frankfurter" }, "value": null }
      ],
      "moneyIn": 0.00, "moneyOut": 5000.00, "advisoryFee": 0.00, "contributed": 58460.00, "status": "Incomplete",
      "factor": null, "grossFactor": null, "index": null, "grossIndex": null
    },
    {
      "date": "2026-07-01", "value": 59824.00, "complete": true, "accounts": 2, "incompleteAccounts": 0, "missingAccounts": 0,
      "currencies": [
        { "currency": "NZD", "total": 38770.00, "status": "Folded", "fx": null, "value": 38770.00 },
        { "currency": "USD", "total": 12100.00, "status": "Folded", "fx": { "rate": 1.74, "date": "2026-07-01", "source": "Frankfurter" }, "value": 21054.00 }
      ],
      "moneyIn": 0.00, "moneyOut": 0.00, "advisoryFee": 0.00, "contributed": 58460.00, "status": "Bridged",
      "factor": 1.0117362768, "grossFactor": 1.0117362768, "index": 1.0223519744, "grossIndex": 1.0223519744
    },
    {
      "date": "2026-07-02", "value": 59451.64, "complete": true, "accounts": 2, "incompleteAccounts": 0, "missingAccounts": 0,
      "currencies": [
        { "currency": "NZD", "total": 38552.25, "status": "Folded", "fx": null, "value": 38552.25 },
        { "currency": "USD", "total": 12045.76, "status": "Folded", "fx": { "rate": 1.735, "date": "2026-07-02", "source": "Frankfurter" }, "value": 20899.39 }
      ],
      "moneyIn": 0.00, "moneyOut": 0.00, "advisoryFee": 25.11, "contributed": 58460.00, "status": "Daily",
      "factor": 0.9937757422, "grossFactor": 0.9941954734, "index": 1.0159885921, "grossIndex": 1.0164177052
    }
  ]
}
```

`?from=2026-07-01` (the opening day, 30 June, is incomplete), the figures:

```json
{
  "status": "Ok",
  "from": "2026-07-01",
  "to": "2026-07-05",
  "dayCount": 5,
  "startValue": null,
  "endValue": 59961.58,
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

The two entries of `accounts` of that answer have their figures: each account has a complete stored valuation of 30 June.

A Customer with External accounts only:

```json
{ "customerId": "<customer publicId>", "currency": "NZD", "status": "NoCustodialAccount", "from": null, "to": null, "months": [], "accounts": [], "flows": [], "days": [] }
```

A date is a date with no zone ([api-design.md](../api-design.md) §2). The decimals are those of account-performance §8.1: a return has 4 decimal places of a percent, a factor and an index 10. A `value`, a day's `value` and a folded amount have the decimal places of the reporting currency; `fx.rate` has up to 8 and no trailing zeros (valuation-history §8.1).

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`, no problem `code`).

| Case | Response |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| A Customer of another Tenant, an unassigned Customer or another Customer; a missing id | 404 |
| `from` or `to` not a date | 400 `errors.From` / `errors.To` |
| `to` after the Customer's `valuedThrough`, or before the first day | 400 `errors.To` |
| `from` after `to`; a period of more than 3,660 days | 400 `errors.From` |

A Customer with no Custodial account, a Customer not valued yet, a period that starts or ends on an incomplete day, a flow with no value and a rate with no solution are not errors: the answer is 200 with a status.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

None in this slice. The pages are roadmap PF4. In the Adviser Portal the route is read by the tab Performance of the customer page ([adviser-portal-performance.md](../adviser-portal/adviser-portal-performance.md) RT14–RT17, accepted 2026-12-06). In the Customer Portal it is read by the card "Held on platform over time" of the Dashboard, with "Your return", in place of the funds under management series ([customer-portal-performance.md](../customer-portal/customer-portal-performance.md) C92, C93, accepted 2026-12-06).

`bff-adviser-portal` and `bff-customer-portal` already proxy the prefix `/users`, under which `GET /users/customers/{id}/net-worth` is read by both portals. The route can be reached through both by a signed-in user who may read the Customer. No BFF change.

### 9.1 Seeds and hosting

No change to `TestSeed`, `DevelopmentSmokeSeeder`, `webapi --seed-demo`, AppHost or the VPS. The rich seed stores a year of valuations for its Custodial accounts (rich-demo-seed R21, R30), so the route answers in Development without a new seed. The functional tests write their own stored valuations, Transactions and rate rows.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4.

| Project | Where | Assert |
| --- | --- | --- |
| Domain.UnitTests | `Performance/LegEffectsForCustomerTests` | R11: a `Flow` leg of an `InternalTransfer` and of an `FxConversion` with its other leg on the Customer is `Internal`; with its other leg elsewhere it stays `Flow`; a Reversal by its original's type; every other effect and every other type unchanged; `IsExternal(Internal)` is `false`, net and gross |
| Domain.UnitTests | `Valuations/FxFoldValueOfTests` | R12, R13: the reporting currency gives the amount; another currency `Round(amount × rate)` with the row of the line, a negative amount away from zero; a `NoRate` and a `StaleRate` line give none |
| Domain.UnitTests | `Performance/CustomerReturnTests` | §1.1 on the folded inputs: every factor and index of the table, net and gross; the four figures of each of the five periods; the amounts; `approximate`, `bridgedDays`; the bridge by hand. An `Internal` leg changes no figure. A Customer with one account in the reporting currency has the figures of account-performance §1.1 |
| Domain.UnitTests | `Performance/AccountReturnNoValueTests` | R15, R17: an external flow with no value → `FlowNotValued` on both returns, also when it is an advisory fee; a trade fee, an income or a foreign tax leg with no value → that sum is none and the returns stand; the `advisoryFee` of such a day is none |
| Application.FunctionalTests | `NetWorth/` (existing fixtures) | `FoldedDays`: the funds under management series answers as before. No new test: the existing series tests are the check of the move |
| Application.FunctionalTests | `Performance/GetCustomerPerformanceTests` | §1.1 on the route, with stored valuations and rate rows written as rows and Transactions moved to their `bookedAt` in the database: the body of §8.1; the five periods; the defaults of `from` and `to`; `from` before the first day; each 400 of §8.2; a Customer with External accounts only, also one with stored closed days (`NoCustodialAccount`); a Customer whose Custodial account is not valued yet (`NotValued`); the reporting currency changed between two reads changes the figures and `currency` (R2, R4–R9, R19–R21, R23) |
| Application.FunctionalTests | `Performance/CustomerPerformanceAccountsTests` | R3, R4, R18: an account opened inside the period counts from its first day and is not missing before it; an account closed inside the period is in the total through its closure day, and its entry ends there; a Customer whose accounts are all Closed is valued through the last closure day; one account a day behind (a stored valuation missing) → `valuedThrough` is the earlier day; an account closed before `from` has no entry; an External account of the Customer is in no figure and has no entry |
| Application.FunctionalTests | `Performance/CustomerFlowsTests` | R10–R13 through the flows that write them: an internal transfer between two accounts of one currency (both legs `Internal`, the day's factor 1); an FX conversion and its Reversal; a deposit into an account in another currency folded at the row of its day; a flow on a day whose rate is too old → `FlowNotValued`, and the same for a day with no rate row; an FX conversion on such a day changes no status; a closed day folds with the row that is not late; an advisory fee in another currency in the gross figures; a dividend with RWT in another currency |
| Application.FunctionalTests | `Performance/GetCustomerPerformanceAccessTests` | R1: no Bearer → 401 not 302; a TenantAdmin, the assigned Adviser, the Customer and a SystemAdmin → 200 with every field; an unassigned Adviser, another Customer and an unknown id → 404; the two-tenant fixture: another Tenant's Customer → 404 |

No 403 case: every role that reaches `webapi` holds `accounts.read`. No Infrastructure.IntegrationTests: there is no script and no mapping. No Simulator.Tests: the simulator does not change. The new fixtures are `[Parallelizable]`.

---

## 11. Locked in this spec

No new ADR. [ADR 0020](../adr/0020-account-custody-mode.md) gives R2, as it gives account-performance R2.

| Item | Lock |
| --- | --- |
| Accounts | The Custodial accounts of the Customer, of any status, each on the days it is expected; External accounts never |
| Value of a day | The FX fold of the stored totals of the day; complete when no expected account is missing or incomplete and every currency is folded |
| Period | As for an account, with the Customer's first day and `valuedThrough`: the last day no expected account lacks a stored valuation |
| Currency | The Tenant's reporting currency at the read, named in the answer; nothing stored |
| Flow | The effects of account-performance; each leg folded on its own with the row the fold of its day used; a leg in a currency not folded has no value |
| Internal movement | A transfer or a conversion with both cash legs on Custodial accounts of the Customer: no flow, in no amount, listed with the effect `Internal` |
| Returns | The calculation of account-performance on the folded series, unchanged: the factor, the bridge, the index, the money-weighted rate, the statuses, annualising, the rounding |
| Accounts beside | The performance of each account, in its own currency, for the period cut to its days |
| Route | `GET /users/customers/{id}/performance?from=&to=` (`accounts.read`); every field for every caller; the accounts, the flows and the days always returned |
| Scripts, tables, permissions, problem codes, events, ports, jobs | None |

### Points confirmed

Each point was confirmed as recommended on 2026-12-05. The alternatives are kept for the record.

1. **The route sits under `/users/customers/{id}`** (R1, R19; roadmap PF2 "Also decide"). Recommended: both BFFs already proxy `/users`, the Customer's net worth and tax year are read there with the same scope, and the Customer is named in the path for every caller. Alternative: `GET /net-worth/performance?customerId=`, with the self scope for a Customer; a return is not net worth, and it leaves External accounts out.
2. **The accounts are the Custodial accounts of any status, each on the days it is expected** (R2, R3; roadmap PF2 "Also decide"). Recommended: the rule of the funds under management series (valuation-history R4, R6), so a Closed account is in the total through the day it was closed and the two reads agree on the value of a day. Alternative: Open accounts only, which drops the past of a closed account from the Customer's return.
3. **The value of a day is the fold of the series, and a day is complete by the rule of the series** (R6, R7). Recommended: one rule and one function for what a Customer's stored accounts were worth on a day. A rate that is too old makes the day incomplete, and account-performance already says what an incomplete day does. Alternative: fold a day with the last row of any age, which is a number that was not there (roadmap M4).
4. **A Customer is valued through the last day no expected account lacks a stored valuation** (R4). Recommended: the default period then ends on a day that has a value. When the run failed on one account, the Customer's return ends a day earlier until the next run. Alternative: the latest stored day of any account, which answers `ClosingIncomplete` for the default period whenever one account is behind.
5. **Each flow is folded on its own, with the row the fold of its day used** (R12; roadmap Q15). Recommended: a reader checks one flow against the rate its day shows, and the value of the day and the flow of the day use the same rate, so a deposit is neutral on its day. Alternative: fold the sum of a day's flows per currency, which rounds once and cannot be shown flow by flow.
6. **An external flow in a currency that is not folded on its day leaves the period without a return** (R13, R15). Recommended: the rule of account-performance R18 for a flow with no value. A bridge across the day still needs the amount, and folding it with an older row invents a number. The answer names the flow, and a period before or after that day has its return. Alternative: fold such a flow with the latest row of any age and mark the return approximate.
7. **An internal movement is told by its legs, and listed** (R11, R21; roadmap Q16). Recommended: a transfer or a conversion with both cash legs on Custodial accounts of the Customer is `Internal`. It stays in `flows` with that effect and both amounts, so a reader sees why it is in no figure and what a conversion cost. Alternatives: by the type alone, which would hide a row with its other leg elsewhere; leave internal legs out of the list.
8. **What a conversion gained or lost is in the return, with no figure of its own** (R11, R16; roadmap Q16). Recommended: the roadmap's answer. The two legs are in `flows` with their values, so the difference can be read. Alternative: an amount `conversionGain` in `amounts`.
9. **Money between a Custodial and an External account of the Customer is an external flow** (R11). Recommended: the External account is outside what is measured (roadmap Q1), and the platform books such a movement as a withdrawal or a deposit. Alternative: none while External accounts have no return.
10. **The calculation of an account, unchanged** (R14, R15). Recommended: the roadmap's "the calculation of PF1 on the folded series". No second set of formulas, statuses or rounding, and the Domain function is the same. Alternative: none.
11. **The return of each account is in its own currency, for the period cut to its days** (R18). Recommended: roadmap M7, and the entry then equals `GET /accounts/{id}/performance` for the same days. The entries are not converted and do not add up. Alternatives: each account's return also in the reporting currency, which is a second figure per account and the start of a contribution analysis (roadmap §7); no entries, and one call per account.
12. **The reporting currency at the read, named, and nothing stored** (R9, R23; roadmap Q15). Recommended: the roadmap's answer. It also answers valuation-history "a performance report that folds should store the currency it used": the answer and the PDF of PF3 name the currency, and the stored PDF is the record. Alternative: a column on the report execution, which is PF3's to add if the name on the PDF is not enough.
13. **A Customer with no Custodial account, and one not valued yet, answer 200 with a status** (R2). Recommended: as account-performance R2, so a page can ask for any Customer and show the reason. Alternative: 404 or 400.
14. **Each day carries its fold lines** (R21). Recommended: the rate of a day is then in the answer, where a person who checks a value or a flow needs it, and the `days` are the funds under management series of one Customer. A day with two currencies is about twice the size of a day of an account; ten years stay one answer. Alternative: the folded value only, and the rates read from `GET /fx-rates`, which does not show which row a closed day used.
15. **One service for the folded days, read by the series too** (§7). Recommended: `FoldedDays` is the handler of `GetFundsUnderManagement` moved, so the value of a day has one implementation and roadmap PF3 can call it from `worker`. The series tests are the check. Alternative: a second copy of the fold of a range in `CustomerPerformance`.

### Found while writing, not changed here

- **`AccountReturn` now works out a Customer's return too.** Its name is kept; a rename is a refactor of its own.
- **Net and gross share one status** (account-performance R18). An advisory fee collected in a currency that is not folded on its day leaves the net return without a figure too, although the net return does not count the fee.
- **A Customer with one USD account at an NZD firm** has a Customer return in NZD that mostly follows the rate, beside the account's return in USD. Both are right, and a page must say which is which (valuation-history point 10 found the same for the chart).
- **The Customer's return covers less than the Customer's net worth.** Net worth counts External accounts and the Customer's return does not, so a Customer who holds most of their money in External accounts sees a return of a part.
- **A gap in the rate history costs more than a gap in prices.** One missing week of a pair makes every day from the fifth on incomplete for every Customer with an account in that currency, and a flow in that currency on such a day leaves each period that holds it without a return (R13). A row stored later for those days repairs it, for a day that is not closed (R23).
- **The `days` of this read are a series of one Customer on a staff route**, which valuation-history lists as still open. A chart on the Adviser Portal customer page could read them; roadmap PF4 decides. It did: the tab Performance of the customer page draws them ([adviser-portal-performance.md](../adviser-portal/adviser-portal-performance.md)).
- **The first day of an account is its creation day for the fold and its first stored day for its own return** (valuation-history R6; account-performance R3). The run stores from the creation day (valuation-run R3), so the two are the same day.
- **A leg booked before the first day of its account** counts on that first day (account-performance R6). For the Customer it is in the period only when that day is. No flow of the platform books one.
- **The advisory fee is charged per account, in the account's currency**, so the fee of a Customer is folded leg by leg at the rate of the collection day, not at the rates of the days it accrued on.

### Found while building, not changed here

- **The figures of §1.1 were worked out again from the table of days and the flows, by a script apart from the code**, before the tests were written. Every factor, index, return and amount is as written, the accounts beside the total too.
- **`AccountFlows` now names the type it read each leg by** (`ReturnFlow.BasisType`: the original's for a Reversal, account-performance R8), so that `LegEffects.ForCustomer` can tell the Reversal of a conversion. §7 says `AccountFlows` does not change; this is the one field it adds, and the answer of an account does not change.
- **`FoldedDays` reads the rate rows of each currency of the accounts, not only of the currencies stored on a day**, so that a leg can be folded on a day that has no stored total in its currency (`FoldedDayRange.LineOn`). The funds under management series reads more rows and answers as before.
- **Money in and money out are both `null` when one external flow has no value**, also when the flow with no value is money in: account-performance R23 needs every flow valued for either sum, and R17 here keeps that rule. The other sums of R17 are `null` only when one of their own legs has no value.
- **A deposit with no value still starts a period** (R5): the first day with money in is read by the sign of the leg's amount in the Account's currency.
- **The legs of each account are read twice**: once for the Customer's figures and once by `AccountPerformance` for its entry (R18). Both are reads of one account by its indexes; nothing was timed on the rich seed.
- **The functional tests book the worked example on External accounts and then make them Custodial**, as the account tests do: T3 is a conversion between External accounts with both amounts as on a statement. T8 is booked five minutes after T7, so that the order of the two fees in `flows` does not rest on their Transaction ids.

Still open, not this slice:

- The report, the return of each month, and what the report says about the currency and about what is not counted: closed by [performance-report.md](performance-report.md) (accepted 2026-12-06)
- The pages, and how a Customer return in the reporting currency is named beside an account return in its own (roadmap PF4): closed by [adviser-portal-performance.md](../adviser-portal/adviser-portal-performance.md) (accepted 2026-12-06), with the sentence under the title of the tab and the Currency column of "Each account", and by [customer-portal-performance.md](../customer-portal/customer-portal-performance.md) (accepted 2026-12-06), with the sentence of the Dashboard card and the line that names the currency of an account
- External accounts for their closed days (roadmap §7)
- A history of the reporting currency, and a return in a currency the caller names
- The return of an account in the reporting currency, and what each account or currency added to the total (roadmap §7)
- The return of an Adviser's book or of the firm (roadmap §7). Their amounts, with no return, are the movement of funds under management ([funds-under-management-report.md](funds-under-management-report.md); accepted 2026-12-10, landed 2026-12-10)

---

## 12. Changes to other docs

Made when this spec was accepted (2026-12-05):

[account-performance.md](account-performance.md) (R7: a note that a transfer and a conversion are `Internal` to a Customer, R11 here; §2 Out and "Still open": the return of a Customer points here; §5: `LegEffect.Internal`, `LegEffects.ForCustomer`, what `ReturnFlow` gains, the sums of `ReturnAmounts` that may be none; §7: `AccountPerformance` is called for the accounts of a Customer; a History section), [valuation-history.md](valuation-history.md) (R6, R10: a second reader of the expected accounts and of the fold; §5: `FxFold.ValueOf`; §7: the series reads `FoldedDays`; "Found while writing": the currency a performance figure used is answered by R9 here; §2 Out and "Still open": the series of one Customer on a staff route is the `days` of this read; History), [valuation-run.md](valuation-run.md) (R25: a fourth reader of the stored rows; R26: a second reader of the sum of a day; History), [internal-transfers.md](internal-transfers.md) and [fx-conversions.md](fx-conversions.md) (a note: to the return of a Customer the Transaction is an internal movement and no flow; History), [net-worth.md](net-worth.md) (R3: a third read under the Customer with the same scope), [customers.md](customers.md) (the third read under `/users/customers/{id}` that takes `accounts.read`), [bff-adviser-portal.md](bff-adviser-portal.md) and [bff-customer-portal.md](bff-customer-portal.md) (the route tables: the read is under the existing `/users` prefix; the allow-lists do not change), [api-design.md](../api-design.md) (the resource catalog, the route table and the change log), [domain-model.md](../domain-model.md) (§8.30: the performance of a Customer; §8.22: `FxFold.ValueOf`), [architecture.md](../architecture.md) (the two services), [glossary.md](../glossary.md) (new terms: Performance (of a Customer), Internal movement, Valued through (of a Customer); "FX fold" gains the value of a leg; "External flow" says what it is to a Customer), [performance-roadmap.md](../roadmaps/performance-roadmap.md) (PF2 and §9 step 2: accepted), [features/README.md](README.md), [../README.md](../README.md) and [future-plans.md](../future-plans.md) (the status).

---

## 13. Where it lives

The slice landed in eight behaviours, each a failing-tests commit and then its code, in the order of the suggested commits it replaces; the fourth, the move of the fold, was a refactor in one commit.

| Part | Code | Tests |
| --- | --- | --- |
| What a leg is to a Customer (R11) | `src/Domain/Performance/LegEffect.cs`, `LegEffects.cs` (`ForCustomer`) | `tests/Domain.UnitTests/Performance/LegEffectsForCustomerTests.cs` |
| The value of a leg (R12, R13) | `src/Domain/Valuations/FxFold.cs` (`ValueOf`) | `tests/Domain.UnitTests/Valuations/FxFoldValueOfTests.cs` |
| The calculation on the folded inputs and a leg with no value (R14, R15, R17) | `src/Domain/Performance/AccountReturn.cs`, `ReturnInputs.cs` | `CustomerReturnTests`, `AccountReturnNoValueTests`, with the folded data of §1.1 in `CustomerExample` |
| The folded days of a set of Custodial accounts (R6, R7) | `src/Application/Valuations/FoldedDays.cs`; `GetFundsUnderManagement` calls it | The funds under management tests in `tests/Application.FunctionalTests/NetWorth/`, unchanged |
| The accounts, the days, the period and the legs of a Customer (R2–R13), the return of each account (R18) | `src/Application/Performance/CustomerPerformance.cs`; `AccountFlows` names the type of each leg | `CustomerPerformanceAccountsTests`, `CustomerFlowsTests`, with `CustomerPerformanceDb` |
| The read (R19–R23) | `src/Application/Performance/CustomerPerformanceDto.cs`, `PerformanceDtos.cs`, `Queries/GetCustomerPerformance/`; the route in `src/Web/Endpoints/Customers.cs` | `GetCustomerPerformanceTests`, with §1.1 written by `CustomerPerformanceWorld` |
| Access (R1) | `AccountScope.ReadableCustomerAsync`, unchanged | `GetCustomerPerformanceAccessTests` |

The access tests passed on their first run, because the read already finds the Customer by `AccountScope.ReadableCustomerAsync`; with an unscoped lookup in its place, the three 404 tests failed.

---

## 14. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/customer-performance.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-06 | [performance-report.md](performance-report.md) | R20, R21, §8.1: `months`, and `contributed` on each day. R9: the record of what was reported is the PDF of that spec. §7: `CustomerPerformance.PeriodAsync`, and the report generator as a caller. §2 Out and "Still open": the report and the return of each month are that spec |
| 2026-12-06 | [adviser-portal-performance.md](../adviser-portal/adviser-portal-performance.md), [customer-portal-performance.md](../customer-portal/customer-portal-performance.md) | §2 Out, §9, "Found while writing" and "Still open": the pages of the two portals that read the route |
| 2026-12-08 | [report-schedule-period.md](report-schedule-period.md) | §7: the schedule side of the performance report as a caller of `PeriodAsync`. Accepted, not landed |
| 2026-12-08 | [customer-statement.md](customer-statement.md) | R17, §8.1: `amounts.fees`. §7: the Customer statement as a caller of `PeriodAsync` and of `ForPeriodAsync`. Accepted, not landed |
| 2026-12-08 | [report-batches.md](report-batches.md) | R3: the Customers of a report batch count the same accounts (note). Accepted, not landed |
| 2026-12-10 | [funds-under-management-report.md](funds-under-management-report.md) | R11: the rule of an internal movement is read for a set of accounts. §7: `FoldedDays` has a third caller and `AccountFlows` a read by set. §2 Out and "Still open": the amounts of the firm. Accepted, not landed |
| 2026-12-10 | [fee-income-report.md](fee-income-report.md) | R12: fee income values its amounts by the rule of a leg. Accepted, not landed |
| 2026-12-26 | [fund-dealing.md](fund-dealing.md) | R11: a note, a deal of units is no flow. No rule changed. Accepted, landed 2026-12-26 |
| 2026-12-27 | [fund-pricing-errors.md](fund-pricing-errors.md) | R11: a note, a compensation is no flow. No rule changed. Accepted, landed 2026-12-27 |
