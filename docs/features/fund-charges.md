---
title: "Fund charges: the management fee and the expenses of a fund"
status: accepted
language: en
owner: ""
created: 2026-12-26
last_updated: 2026-12-29
related:
  - ../roadmaps/managed-fund-roadmap.md
  - ../roadmaps/advisory-fee-roadmap.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../adr/0021-outside-parties-behind-ports.md
  - ../adr/0022-derived-cost-restated-in-place.md
  - ../adr/0023-accounts-of-a-managed-fund.md
  - ../function-plan.md
  - managed-funds.md
  - fund-valuation.md
  - fund-units.md
  - fund-dealing.md
  - valuation-run.md
  - advisory-fee-accrual.md
  - advisory-fee-collection.md
  - trade-fees.md
  - fee-income-report.md
  - client-money-accounts.md
  - withdrawals.md
  - bank-returns.md
  - deposit-matching.md
  - trade-settlement.md
  - bank-reconciliation.md
  - orders.md
  - posting.md
  - transaction-source.md
  - custody-modes.md
  - outside-date-booking.md
  - period-close.md
  - account-performance.md
  - compliance-role.md
  - simulator.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - fund-pricing-errors.md
  - fund-tax.md
  - fund-update.md
---

# Fund charges: the management fee and the expenses of a fund

Item **MF5** of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md), step 5 of its §9: "the management fee". It writes the roadmap's **Q13** and **Q14** as rules and the points of the item's "Also decide", and it answers what the three specs before it left to it: [fund-valuation.md](fund-valuation.md) (MF2) R30, [fund-units.md](fund-units.md) (MF3) R48 and [fund-dealing.md](fund-dealing.md) (MF4) R46. MF1 to MF4 are accepted and landed.

After MF4 a managed fund has a net asset value for every day, a unit price for every pricing day, and unit holders who come in and go out at that price. The firm that manages the fund is paid nothing for it, and the fund pays nobody: the liabilities of a fund valuation hold only the money of redemptions.

This slice adds the **fund charges**: what a fund is charged for its running. The **management fee** is a rate a year that a TenantAdmin sets for a fund. A **fund expense** is an amount for a period of days, such as the fee of the supervisor or of the auditor, that one TenantAdmin enters and a second approves. Each charge accrues by the calendar day. What has accrued and is not paid is a liability of the fund valuation from that day on, so it is inside the unit price of the same day. After each calendar month the platform pays the management fee from the fund bank account to the **firm bank account**, the firm's own account. An expense is paid to the same account when a TenantAdmin asks for it, up to what it has accrued: the firm pays the supplier itself and is paid back.

It is the first liability of a fund that is not owed to a unit holder, and the first payment from a fund to something outside the platform.

New: the tables `ManagementFeeRates`, `FundExpenses`, `FundChargeAccruals`, `FundChargePayments` and `FirmBankAccounts`, and columns on five tables (one script); two kinds of line of a fund valuation; two fee kinds and one kind of the source of a Transaction; one kind of outgoing payment and one match method of a statement line; a payment step in the valuation run; a part of the fee income read and a section of the Fee Income Report; the routes of §8; one problem code; seven glossary terms. No permission, Transaction type, domain event, port, job, queue, AppHost resource or setting of a host. No change to a portal, a BFF allow-list, a seed or the simulator.

**Status is `accepted` (2026-12-26), landed 2026-12-26.** It is a build contract. Where the code and its tests are: §13. The twenty-nine points of §11 were confirmed as recommended on 2026-12-26, and with them the answers Q13 and Q14 of the roadmap. The docs listed in §12 were changed with the acceptance; the rows marked "with the code" when it landed. What building it found is in §11, "Found while building".

Nothing in this spec says that a rate or an amount of the platform is a fee that a governing document allows, that a payment of the platform is one the Act lets a manager take out of scheme property, that the platform's figures are the fund charges of a fund update, or that a firm which uses it meets the law (roadmap P9). §11 names what was read.

---

## 1. Summary

| | After MF4 | After this slice |
| --- | --- | --- |
| What the firm is paid for managing a fund | Nothing | The management fee: a dated rate in percent a year, set by a TenantAdmin (R4, R5) |
| What else a fund is charged | Nothing | Fund expenses: an amount for a period of days, entered by one TenantAdmin and approved by a second (R7 to R10) |
| When a charge is worked out | — | For every calendar day of the fund, in the database transaction that stores the fund valuation of that day (R12) |
| The management fee of a day | — | The rate × the assets of the fund valuation of that day ÷ 365, kept to 8 decimals (R13, R14) |
| The expense of a day | — | Its amount ÷ the days of its period, kept to 8 decimals (R15) |
| The record | — | One accrual row per charge and day, never changed (R16) |
| In the net asset value | Liabilities: redemptions payable only | Also what each charge has accrued through the day and has not paid by its end (R18, R19) |
| In the unit price | Assets, less redemptions payable, per unit | The same formula. The net asset value it divides is now after the charges of the day (R20) |
| Where the firm is paid | — | Into the firm bank account: the firm's own bank account in a currency, set by a SystemAdmin (R22) |
| When the management fee is paid | — | After each calendar month, by the valuation run, as a payment through the bank port (R24) |
| When an expense is paid | — | When a TenantAdmin asks, up to what it has accrued (R25) |
| A payment the fund's cash cannot cover | — | Waits for a person. Redemptions that are owed come first (R26) |
| On the fund account | — | A Transaction of type `Fee` when the bank's debit line arrives (R28, R30) |
| The firm's fee income | Advisory fees and trade fees | Also the management fee of each fund: accrued, paid and payable (R32, R33) |
| The advisory fee on an account that holds units | Counts the units | Unchanged: it still counts them (R34) |

The rule that distinguishes this slice: **a charge is in the price of its own day, and paying it moves no price.** The fee of a day is taken off the value of that day before the price is worked out. When the money leaves, the cash and the liability fall by the same amount.

### 1.1 Worked example

The fund is the `North Balanced Fund` of [fund-dealing.md](fund-dealing.md) §1.1: base currency NZD, unit `NBF`, priced Monday to Friday, a price to 4 decimals. The example goes on after that one. From the end of 2027-02-17 the fund has 1,001,508.1781 units on issue, and nobody deals in March or April. All figures are invented and are worked out here once; they are the numbers of the tests (roadmap P11).

What is set up, on Monday 2027-02-22:

| Who | What | Result |
| --- | --- | --- |
| SystemAdmin | `POST /tenants/{tenantId}/firm-bank-accounts`: NZD, `Demo Wealth Limited`, an account number of the firm's own bank | The firm bank account in NZD |
| TenantAdmin A | `POST /managed-funds/{id}/management-fee-rates` with `effectiveFrom` 2027-03-01 and `ratePercent` 1.00 | A pending rate |
| TenantAdmin A | `POST /managed-funds/{id}/expenses`: `Supervisor fee, year to February 2028`, 7,320.00, from 2027-03-01 to 2028-02-29 | A `Proposed` expense of 366 days: 7,320.00 ÷ 366 = 20.00000000 a day |
| TenantAdmin A | `POST …/expenses/{expenseId}/approve` | 400: `A fund expense is approved by a second person.` |
| TenantAdmin B | `POST …/expenses/{expenseId}/approve` | `Approved` |

What the valuation runs store. A run of day `D + 2` works through day `D` ([valuation-run.md](valuation-run.md) R4). "Assets" is the `assets` of the fund valuation of the day.

| Day | Assets, NZD | Fee of the day | Fee accrued | Fee paid | Expense accrued | Liabilities | Net asset value | Price | Price with no charge |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Mon 03-01 | 1,095,000.00 | 30.00000000 | 30.00000000 | 0.00 | 20.00 | 50.00 | 1,094,950.00 | **1.0933** | 1.0934 |
| Tue 03-02 | 1,100,000.00 | 30.13698630 | 60.13698630 | 0.00 | 40.00 | 100.14 | 1,099,899.86 | **1.0982** | 1.0983 |
| Wed 03-03 | 1,098,650.00 | 30.10000000 | 90.23698630 | 0.00 | 60.00 | 150.24 | 1,098,499.76 | **1.0968** | 1.0970 |
| Sat 03-06 | 1,095,000.00 | 30.00000000 | 180.23698630 | 0.00 | 120.00 | 300.24 | 1,094,699.76 | no price | |
| Wed 03-31 | 1,095,000.00 | 30.00000000 | 930.23698630 | 0.00 | 620.00 | 1,550.24 | 1,093,449.76 | **1.0918** | 1.0934 |
| Thu 04-01 | 1,095,000.00 | 30.00000000 | 960.23698630 | 0.00 | 640.00 | 1,600.24 | 1,093,399.76 | **1.0918** | |
| Fri 04-02 | 1,094,069.76 | 29.97451397 | 990.21150027 | 930.24 | 660.00 | 719.97 | 1,093,349.79 | **1.0917** | |

To keep the sum short, the assets are 1,095,000.00 on every day from 03-04 to 04-01.

How the rows are worked out:

- **03-01.** The fee: 1.00 ÷ 100 × 1,095,000.00 ÷ 365 = 30.00000000. The fee payable is 30.00 and the expense payable 20.00. 1,095,000.00 − 50.00 = 1,094,950.00, and 1,094,950.00 ÷ 1,001,508.1781 = 1.09330111, a price of 1.0933.
- **03-02.** 11,000.00 ÷ 365 = 30.136986301…, kept as 30.13698630. The fee accrued is 60.13698630, so the fee payable is 60.14. Liabilities: 60.14 + 40.00 = 100.14.
- **03-06.** A Saturday is a day like any other for a charge. It has a fund valuation and no price.
- **03-31.** The 31 days of March accrued 30.00 × 29 + 30.13698630 + 30.10 = 930.23698630, and the expense 31 × 20.00 = 620.00. The price is 1.0918. The same assets with no charge would price at 1.0934: the charges of a month are in the price, day by day.
- **04-01.** The fee of March was paid on 04-02, so at the end of 04-01 nothing was paid: the fee payable is 960.24.
- **04-02.** The payment left the fund's cash on this day: the assets are lower by 930.24. The fee of the day is on the lower assets: 10,940.6976 ÷ 365 = 29.97451397. The fee accrued is 990.21150027, to the cent 990.21, less 930.24 paid: a fee payable of 59.97. Liabilities: 59.97 + 660.00 = 719.97. From 04-01 to 04-02 the net asset value falls by 49.97, the charges of one day. The payment itself changed nothing.

What the money does:

| When (UTC) | What | After it |
| --- | --- | --- |
| Fri 04-02 13:00 | The run stores 03-31. March has ended, so its payment step stores the fund charge payment P1: `ManagementFee`, 03-01 to 03-31, 31 days, accrued 930.23698630, amount **930.24** | The fund account has 100,000.00 NZD that can be paid out. P1 is `AwaitingPayment`, with an outgoing payment from the fund bank account to the firm bank account, reference `FC-2B7D90A4C1E6`. 930.24 is reserved on the fund account |
| Fri 04-02 13:05 | The bank job sends the payment; the bank pays | A debit line on the fund bank account, matched to P1. A `Fee` Transaction of −930.24 on `North Balanced Fund NZD`, booked at 13:05 on 04-02. P1 is `Paid` |
| Fri 04-09 10:00 | TenantAdmin A: `POST …/expenses/{expenseId}/pay`. The fund is valued through 04-06 | The expense has accrued 37 days: 740.00. P2: `Expense`, 03-01 to 04-06, amount **740.00**, paid as P1 was |

Who reads what, on Friday 04-09 at 14:00:

| Who asks | Route | Answer |
| --- | --- | --- |
| TenantAdmin | `GET /managed-funds/{id}/fund-charge-accruals?kind=ManagementFee&from=2027-03-01&to=2027-03-03` | Three rows: 30.10000000 on a base of 1,098,650.00, 30.13698630 on 1,100,000.00, 30.00000000 on 1,095,000.00, each at 1.0000% |
| TenantAdmin | `GET /managed-funds/{id}/valuations/2027-04-02` | The item of [fund-valuation.md](fund-valuation.md) §8.1 with two liability lines: `ManagementFeePayable` 59.97 and `ExpensePayable` 660.00 |
| TenantAdmin | `GET /managed-funds/{id}/fund-charge-payments` | P2 and P1, both `Paid` |
| TenantAdmin | `GET /fees/income?from=2027-03-01&to=2027-03-31` | In `managedFunds`, one entry: accrued 930.23698630, paid 0.00, payable at the end 930.23698630 |
| ComplianceOfficer | The reads of this slice under `/managed-funds` | 200. Every write → 403 |
| Adviser, Customer | Any route of this slice under `/managed-funds` | 403 |
| TenantAdmin of another Tenant | Any of them | 404 |

What the example shows:

- **Every figure can be checked from the read.** An accrual row shows its base, its rate and its amount. A liability line shows what was accrued and what was paid.
- **A charge is in the price of its own day.** The price of 03-01 is already lower by the fee and the expense of 03-01.
- **A payment moves no price.** On 04-02 the cash and the fee payable fall by the same 930.24.
- **The cents add up.** A day is kept to 8 decimals. The line is the running sum to the cent, and a payment is the running sum to the cent less what was paid before, so a fund never pays more or less than its days add up to.
- **A typed amount takes two people.** The rate is a setting that one TenantAdmin writes for the days to come. An expense is an amount that ends in the firm's own bank account, so a second TenantAdmin approves it.

---

## 2. Scope

**In**

- Domain: `ManagementFeeRate`; `FundExpense`; `FundChargeAccrual`; `FundChargePayment`; `FirmBankAccount`; the rules of a charge of a day and of what is payable; the two new kinds of a fund valuation line, of a fee and of the things that name them.
- Application: the commands and queries of §7 under `src/Application/ManagedFunds/Charges/`; the accrual inside the fund's day and the payment step of the valuation run; the handling of the bank's lines for a fund charge payment; the part of the fee income read and of the Fee Income Report.
- Database: one script (§6).
- HTTP: the routes of §8.
- Tests: §10, with the cross-tenant 404, and the worked example of §1.1 as fixed numbers.

**Out**

- Pages in the Adviser Portal, the Customer Portal and the Back Office, the BFF allow-lists and a seeded fund with a rate: MF6. The routes of this slice are called from Scalar and from tests.
- A performance-based fee: not planned (roadmap §7). An entry fee, an exit fee and a spread: candidate MF16. A fee charged to one unit holder: there is none, and the confirmation of a deal still prints "Fees deducted: None" ([fund-dealing.md](fund-dealing.md) R39).
- GST on the management fee or on an expense (roadmap §7; future-plans §10). A rate and an amount are entered as what the fund is charged, and no tax amount is worked out or stored.
- A fee in bands, a minimum fee, a cap on the charges of a fund, and a different fee per class of unit: none. A fund has one rate at a time and one class.
- A rebate of the fee and a waiver of a charge that has accrued. An accrual row never changes (R16). The firm stops charging with a rate of 0 from a later day (R5).
- A payment to a supplier. The platform pays fund charges to the firm bank account only (R22, R25).
- An expense in a currency other than the fund's base currency, an expense that is paid before it has accrued, and a correction of an expense that was approved with a wrong amount other than a stop (R10).
- The cost of a trade. A fund's order carries no trade fee ([managed-funds.md](managed-funds.md) R24), and what the broker charges is in the price of the fill.
- The fund charges of a fund update as a percentage of the average net asset value: MF11. It reads the accrual rows of this slice.
- The part of a charge that is a deduction from the income of the fund: MF8.
- A wrong accrual found after a price was published at it: MF7.
- Moving the firm's advisory fees and trade fees out of the client money account. The firm bank account is the record a later item needs for it (advisory-fee-roadmap, the fee sweep); this slice pays nothing out of a client money account.
- Leaving the units of the firm's own fund out of the base of the advisory fee: candidate MF21 (R34).
- Winding up a fund (roadmap §7).

---

## 3. Stories

1. As a TenantAdmin I set the management fee of a fund as a rate a year from a day to come, so that the fund is charged what its governing document says.
2. As a TenantAdmin I enter what the supervisor and the auditor cost for a period, and a second TenantAdmin approves it, so that the fund bears its own costs day by day and not on the day an invoice is paid.
3. As a TenantAdmin I read, for each day, what each charge accrued and on which figure, so that I can check it by hand.
4. As a TenantAdmin I see in the net asset value of a day what the fund owes for its charges.
5. As the firm I am paid the management fee after each month into my own bank account, without anybody typing an amount.
6. As a TenantAdmin I have the fund pay back an expense that the firm has paid, up to what it has accrued.
7. As a TenantAdmin I see a payment that waits for cash, and have it paid when the fund has it.
8. As a SystemAdmin I record the firm's own bank account, so that a fund never pays its charges into an account that somebody typed on the day.
9. As a TenantAdmin I read the management fee beside the advisory fee and the brokerage in the fee income of the firm.
10. As a ComplianceOfficer I read the rates, the expenses with the two people of each, the accruals and the payments, and write nothing.
11. As the author of the next items I find one accrual row per charge and day: the deduction of MF8 and the fund charges of MF11.

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission. The reads of R36 to R39 take `managed-funds.read` (SystemAdmin, TenantAdmin, ComplianceOfficer; [managed-funds.md](managed-funds.md) R1). The writes of R5, R8 to R10, R25 and R26 take `managed-funds.manage` (TenantAdmin). An Adviser and a Customer hold neither → 403. The routes of the firm bank account (R22) take `tenants.manage` (SystemAdmin only), as the routes of a client money account and of a fund bank account do. `GET /fees/income` keeps `fees.read` ([fee-income-report.md](fee-income-report.md) R1). Missing or dead Bearer → 401, never 302. A disabled current Tenant → 403. A fund, a rate, an expense or a payment of another Tenant, one that is not of the fund in the path, or an unknown id → 404, not 403. A TenantAdmin and a ComplianceOfficer name no Tenant: a `tenantId` in a query or a body → 400. A SystemAdmin reads the fund of any Tenant by its id. Path ids and JSON ids are PublicId. |
| R2 | **Who does what** (roadmap Q20). A TenantAdmin writes the management fee rate of a fund; one person is enough, as for the pricing settings and for an advisory fee schedule. A fund expense takes two TenantAdmins: one enters it and another approves it (R9). One TenantAdmin stops an expense, asks for its payment, and has a payment that waits paid. A SystemAdmin sets the firm bank account and reads. A ComplianceOfficer reads. The `worker` accrues every charge and pays the management fee. An Adviser and a Customer read nothing of this slice: a unit holder meets the charges in the unit price. No role is added. |

### 4.2 The management fee rate

| ID | Rule |
| --- | --- |
| R3 | **Words** (roadmap Q24). The **management fee** is the fee that the firm, as the manager of a managed fund, charges the fund: a rate a year on the assets of the fund, accrued by the day and paid to the firm. A **fund expense** is a cost of running one fund other than the management fee, entered as an amount for a period of days. A **fund charge** is one of the two: the management fee of a fund, or one fund expense. The management fee is not the *advisory fee*, which a Customer pays from a Custodial account for advice, and not a *trade fee*. A fund charge is not a *charge* of the advisory fee, which is a bill for a month. "Fund charges" is also a word of the Financial Markets Conduct Regulations 2014 for what a fund update states; the platform's word claims no more than what this spec says (§11). The fund charges of a fund update are the accrual rows of a year as a percentage of the average net asset value, which the platform works out on a read ([fund-update.md](fund-update.md) R21; accepted 2026-12-29, landed 2026-12-29). |
| R4 | **Management fee rate** (roadmap Q13, P7). A dated row of one fund: `effectiveFrom`, a day, and `ratePercent`, a rate per year: 0 or more, at most 100, with at most 4 decimals (`1` means 1% a year). At most one row per fund and `effectiveFrom`. The **rate of day `d`** is the row with the latest `effectiveFrom` on or before `d`; with no such row the day has no management fee. There is no starting value: a fund with no row is charged nothing. A fund needs no unit and no account to have a rate. A rate is what the fund is charged, before any GST (§2). |
| R5 | **Write the rate.** `POST /managed-funds/{id}/management-fee-rates` (`managed-funds.manage`) with `effectiveFrom` and `ratePercent` → 201 `{ "id" }` with `Location`. `effectiveFrom` must be after the platform's UTC date (else 400 `errors.EffectiveFrom`, `EffectiveFrom must be after today (UTC).`) and not the date of another row of the fund (else 400 `errors.EffectiveFrom`, `The fund already has a rate from that day.`). `ratePercent` outside its shape → 400 `errors.RatePercent`. A row is **in effect** when its `effectiveFrom` is on or before today; otherwise it is **pending**. Only a pending row may be changed (`PUT …/{rateId}` with both fields and `rowVersion` → 204; the new `effectiveFrom` must also be after today) or deleted (`DELETE …/{rateId}` → 204). A row in effect → 409 `management_fee_rate_in_effect`. A Closed fund → 400 under the empty `errors` key, `The fund is closed.` Missing `rowVersion` → 400; stale → 409 `stale_row_version`. No `Idempotency-Key`: a repeat of a create is refused by the day. To stop charging, a TenantAdmin adds a row with a rate of 0. |
| R6 | **Invariant.** No write of a rate changes which row is the rate of a day on or before today, or its value. A day is accrued two days after it at the earliest (R12). So no day is charged at a rate that was written on that day or later, and the rate of an accrual row never changes. R4 and R5 exist to hold this. |

### 4.3 Fund expenses

| ID | Rule |
| --- | --- |
| R7 | **Fund expense.** A record of one fund: `name` (trimmed, 1 to 200 characters, what the cost is for), `amount` (above 0, with at most the decimal places of the fund's base currency), `from` and `to` (days, `from` on or before `to`, at most 366 days from the first to the last), and an optional `memo` (trimmed, 1 to 500 characters). It is in the fund's base currency. Its `dailyAmount` is `Round(amount ÷ days, 8, AwayFromZero)`, with `days` the number of days from `from` to `to`. Its status is `Proposed` or `Approved`. Its `lastDay` is `to` until it is stopped (R10). With at most 366 days the daily amounts of the whole period add up to the amount to the cent. |
| R8 | **Enter, change, delete.** `POST /managed-funds/{id}/expenses` (`managed-funds.manage`) with the fields of R7 → 201 `{ "id" }` with `Location`. `from` must be after the platform's UTC date (else 400 `errors.From`, `From must be after today (UTC).`). The other fields outside their shape → 400 `errors` at the field. A Closed fund → 400 under the empty `errors` key, `The fund is closed.` The expense is `Proposed`, with the caller and the platform time as entered by and at. A `Proposed` expense accrues nothing. While it is `Proposed`, `PUT …/{expenseId}` with the whole body and `rowVersion` → 204, with the same checks, and the caller becomes the person who entered it; `DELETE …/{expenseId}` → 204. An `Approved` expense → 400 under the empty `errors` key, `This expense is approved and cannot be changed. Stop it and enter another.` Missing `rowVersion` → 400; stale → 409 `stale_row_version`. No `Idempotency-Key`. |
| R9 | **Approve** (four eyes). `POST …/{expenseId}/approve` (`managed-funds.manage`) with `rowVersion` → 204, by a TenantAdmin **other than the one who entered it**: the same person → 400 under the empty `errors` key, `A fund expense is approved by a second person.` Not `Proposed` → 400, `This expense is already approved.` Its `from` must still be after the platform's UTC date: else 400 `errors.From`, `The first day of this expense has come. Change its days first.` The expense becomes `Approved` with the person and the time. From then on no field of it changes, except `lastDay` by a stop. The rule compares two person ids, as every four-eyes rule of the platform does ([withdrawals.md](withdrawals.md) R28). |
| R10 | **Stop.** `POST …/{expenseId}/stop` (`managed-funds.manage`) with `lastDay`, `reason` (trimmed, 1 to 500 characters) and `rowVersion` → 204. Allowed on an `Approved` expense: `lastDay` must be on or after the platform's UTC date and before the expense's `lastDay` (else 400 `errors.LastDay`). The expense keeps its `dailyAmount` and accrues through the new `lastDay` only; a `lastDay` before `from` means that it never accrues. The reason, the person and the time are kept. One person is enough: a stop only lowers what the fund is charged. An expense may be stopped again, to an earlier day. A wrong amount is put right by a stop and a new expense. |
| R11 | **The days of an expense.** An expense **accrues on day `d`** when it is `Approved` and `d` is from its `from` to its `lastDay`. Its first day is after the day it was approved (R9) and its last day is never moved to a day before the day of the stop (R10). So, as for a rate (R6), no day on or before today gains or loses an expense by a write. |

### 4.4 The accrual of a day

| ID | Rule |
| --- | --- |
| R12 | **In the fund's day.** The fund charges of day `d` are worked out in the database transaction that stores the fund valuation of `d` ([fund-valuation.md](fund-valuation.md) R17), under the lock on the fund's row: after the asset lines of the day are built and folded, and before the liability lines and the totals. For a fund with a unit the price of `d` is worked out after them in the same transaction ([fund-units.md](fund-units.md) R34). So a charge is accrued for every calendar day the fund is valued for, whatever its weekday and whatever the status of the fund, two days after the day at the earliest; a day the fund waits at is not accrued until it is stored ([fund-valuation.md](fund-valuation.md) R16). There is no job, queue or run record for it, and `POST /valuation-runs` accrues with the rest. A failure rolls the whole day back ([fund-valuation.md](fund-valuation.md) R21). |
| R13 | **The base** (roadmap Q13). The base of the management fee of day `d` is the `assets` of the fund valuation of `d`: the sum of the `value` of its `Counted` asset lines, in the fund's base currency ([fund-valuation.md](fund-valuation.md) R13). It is the value of the day before the charges of the day. Nothing is taken off it: not the redemptions that are payable, and not the charges that have accrued and are not paid. It reads no price, no ledger leg and no figure that a person stated. This is the roadmap's "gross asset value"; the field stays `assets`. |
| R14 | **The management fee of a day.** With `r` the `ratePercent` of the rate of `d` (R4): `amount = Round(r ÷ 100 × base ÷ 365, 8, AwayFromZero)`. The divisor is 365 for every year, as for the advisory fee ([advisory-fee-accrual.md](advisory-fee-accrual.md) R14). When the amount is 0 (no rate, a rate of 0, assets of 0) no row is stored. |
| R15 | **The expense of a day.** Each expense that accrues on `d` (R11) accrues its `dailyAmount`. It does not depend on the assets of the fund: an approved expense accrues in a fund that holds nothing. |
| R16 | **Accrual row.** One **fund charge accrual** per fund charge and day: the fund, the day, the kind (`ManagementFee` or `Expense`), the fund valuation it was stored with, the amount (8 decimals) and the time; for a management fee also the base, the rate and the rate row; for an expense the expense. At most one `ManagementFee` row per fund and day, and one per expense and day. A row is written once. No figure of it is ever changed and it is never deleted: not when a missing price or rate row arrives, not when an adjustment or a Reversal is booked on a fund account, not when a ledger replay restates a leg ([ADR 0022](../adr/0022-derived-cost-restated-in-place.md) rule 14), not when a person states a value for the day (R20), not when an expense is stopped, and not when the fund is closed. A fee that accrued on value the fund did not have is given back in the payment of the firm for the pricing error ([fund-pricing-errors.md](fund-pricing-errors.md) R19, R20; accepted 2026-12-27, landed 2026-12-27). |
| R17 | **An incomplete day.** When the fund valuation of `d` is not complete, its `assets` leave out what could not be counted ([fund-valuation.md](fund-valuation.md) R14). The management fee is accrued on the `assets` as stored and the row is marked `complete` `false`. It is never above what the complete day would have accrued, and it is not worked out again: the fund valuation never changes, and neither does the row. A row of an expense is always `complete` `true`. |
| R18 | **Accrued, paid and payable.** For a fund charge `c` and a day `d`: `accrued(c, d)` is the sum of the amounts of the accrual rows of `c` dated on or before `d`, with 8 decimals. `paid(c, d)` is the sum of the amounts of the `Fee` Transactions of the payments of `c` (R28) that are booked before 00:00 UTC of `d + 1`, less the amounts of their Reversals (R29) booked before that instant. `payable(c, d) = Round(accrued(c, d), dp, AwayFromZero) − paid(c, d)`, with `dp` the decimal places of the base currency. It is what the fund owes for `c` at the end of `d`, and it is never below 0 (R23). A payment that is stored and not yet booked lowers nothing: the money is owed until it has left the fund account. |

### 4.5 In the net asset value and the price

| ID | Rule |
| --- | --- |
| R19 | **Two kinds of line of a fund valuation** ([fund-valuation.md](fund-valuation.md) R30). `ManagementFeePayable` and `ExpensePayable`, both liabilities, beside `RedemptionsPayable` ([fund-dealing.md](fund-dealing.md) R32). The fund valuation of day `d` has one `ManagementFeePayable` line when `payable` of the fund's management fee on `d` is above 0, and one `ExpensePayable` line for each expense whose `payable` on `d` is above 0. The `amount` of a line is that `payable`, in the base currency, so the line is `Counted` with no rate and its `value` is its `amount` ([fund-valuation.md](fund-valuation.md) R12). The rows of `d` itself are in it: they are stored first (R12). An `ExpensePayable` line names its expense. Neither kind names a fund account: the charge is owed by the fund, and a fund may have no account in its base currency. The payments are read as they are when the day is stored; a `Fee` Transaction is never booked on a day that is already stored ([outside-date-booking.md](outside-date-booking.md) R6, R7), so a later read of the day works out the same figures. No stored fund valuation changes. |
| R20 | **The price.** The formula of a unit price does not change: the net asset value of the day ÷ the units on issue at the end of the day before ([fund-units.md](fund-units.md) R22). The net asset value is now the assets less the redemptions payable and the fund charges payable, so the price of a day is after the charges of that day. The checks do not change either. `NoValue` holds a price when the liabilities are as large as the assets ([fund-units.md](fund-units.md) R23). A price moved by a charge is checked as any move is. A **stated value** is the net asset value of the day as a person states it, so it is a figure after the charges of the day: the platform takes nothing off it, and a stated value changes no accrual row ([fund-units.md](fund-units.md) R30). A day that is passed over has its fund valuation and its accrual rows like any day; it has no price ([fund-units.md](fund-units.md) R31). |
| R21 | **No stored day changes.** A rate and an expense start on a day after the day they are written (R5, R8), and a day is stored two days after it. So no fund valuation and no unit price that exists when this slice lands is touched, and nothing is accrued for a day before the first rate or expense of a fund. No back-fill. |

### 4.6 The firm bank account

| ID | Rule |
| --- | --- |
| R22 | **Firm bank account.** The bank account of the firm itself in one currency: the account into which a managed fund of the Tenant pays its fund charges. It has `currency`, `bankName`, `accountName`, `accountNumber` and `isActive`, with the shapes of a client money account ([client-money-accounts.md](client-money-accounts.md) R2, R3). It is never edited, only disabled and enabled. A Tenant has at most one active per currency: a second → 400 `errors.Currency`, `The firm already has an active bank account in NZD.` Its account number is unique among the active rows of the platform, client money accounts, fund bank accounts and firm bank accounts together ([client-money-accounts.md](client-money-accounts.md) R5), so the firm's own money, the trust account and a fund's cash are never one bank account. Routes, all `tenants.manage`: `POST` and `GET` (list, item) under `/tenants/{tenantId}/firm-bank-accounts`, and `POST …/{id}/disable` and `…/enable` with `rowVersion`. Create on a disabled Tenant → 400 `disabled` / `target=tenant`. It has no bank connection: the platform never reads its statement, sends no payment from it, and reconciles nothing against it. It is not a client money account and is in no custody pool ([managed-funds.md](managed-funds.md) R16): it holds no Customer's money and no fund's. Money that reaches it has left the platform. |

### 4.7 Paying a charge

| ID | Rule |
| --- | --- |
| R23 | **Fund charge payment.** The platform's record of one payment of one fund charge from the fund to the firm: the fund, the kind (`ManagementFee` or `Expense`), the expense when it is one, `periodFrom` and `periodTo`, `days`, `accruedAmount`, the `amount`, the bank account that pays and the one that is paid, a reference and a status. `periodTo` is the last day it pays through. Its `amount` is `Round(accrued(c, periodTo), dp, AwayFromZero)` less the sum of the `amount` of every earlier payment of the same charge, whatever its status; no payment is stored for an amount of 0 or less. So the payments of a charge always add up to what the charge has accrued through the last `periodTo`, to the cent, and `payable` (R18) is never below 0. The payment **covers** the accrual rows of the charge dated after the `periodTo` of the charge's payment before it and on or before its own: `periodFrom` is the day of the earliest, `days` their number and `accruedAmount` their sum, with 8 decimals. A `ManagementFee` payment also keeps `averageBase`: the sum of the `base` of its rows ÷ `days`, to 4 decimals. Its `reference` is `FC-` and the first 12 characters of its PublicId, upper case, which is a valid payment reference ([withdrawals.md](withdrawals.md) R23) and unique in the Tenant. A fund charge payment is not a Transaction. It is never deleted, and no route changes its amount. |
| R24 | **The management fee, by calendar month** (roadmap Q13). The billing period of the management fee is a calendar month of UTC days, paid after it has ended. The valuation run gets a **payment step** for each managed fund: after the days and the dealing of the fund in step 2 of the run ([fund-units.md](fund-units.md) R34), also for a fund that waits or that had no day to value. In one database transaction under the lock on the fund's row: `L` is the last day of the latest calendar month that ended on or before the fund's `valuedThrough`. When there is such a day, and the fund has no `ManagementFee` payment with a `periodTo` on or after `L`, the step stores the payment of the management fee with `periodTo` = `L` (R23), when its amount is above 0, and starts it (R26). So a month is paid only when every day of it is accrued; after missed runs, the months that are now complete are paid together in one payment. The stored run gains one count, `fundChargePayments`. A failure of the step rolls it back, is logged with the fund's PublicId and counts the fund as failed ([fund-valuation.md](fund-valuation.md) R21); the next run does it again. Nobody asks for this payment and nobody approves it: the amount is the sum of rows that the platform worked out. A fund whose step failed is counted as processed and failed, also when it had no day to value, and not as waiting too. |
| R25 | **An expense, when a person asks.** `POST /managed-funds/{id}/expenses/{expenseId}/pay` (`managed-funds.manage`) → 201 `{ "id" }`, the PublicId of the payment, with `Location`. In one database transaction under the lock on the fund's row it stores the payment of the expense with `periodTo` = the fund's `valuedThrough` (R23), with the caller as the person who asked, and starts it (R26). An expense that is not `Approved`, or whose amount to pay is 0 or less → 400 under the empty `errors` key, `Nothing of this expense is accrued and unpaid.` The body takes no amount: the fund pays what has accrued through the last stored day, never more. No `Idempotency-Key` and no `rowVersion`: a repeat finds nothing to pay. One person is enough: two people approved the amount, the payee is the firm bank account, and the request only says when. The platform does not pay an expense by itself, at any time. |
| R26 | **Starting a payment, and the fund's cash.** A payment is **started** with the row of the fund's account in the base currency locked. When the fund has no Open account or no active fund bank account in its base currency, or the Tenant has no active firm bank account in it, the payment is `PaymentFailed` with the failure `NoBankAccount`. Otherwise, when the account's cash balance, less its unsettled cash, less its reserved cash, is at least the amount: the payment is `AwaitingPayment`, and the same database transaction stores an outgoing payment ([withdrawals.md](withdrawals.md) R31) of the new kind `FundCharge`: `Pending`, from the fund bank account, the payment's amount, its own new PublicId as instruction id, the firm bank account as payee (its account number and its account name), and the payment's reference. From then until its `Fee` Transaction is posted the amount is **reserved cash** of the fund account. Otherwise the payment is `AwaitingCash`, with no outgoing payment and nothing reserved. The reserved cash of a fund account counts every redemption settlement that is not paid ([fund-dealing.md](fund-dealing.md) R25), so the unit holders who are owed money come before the firm. The check of a redemption settlement takes off the fund charge payments that have an open payment too. `POST /managed-funds/{id}/fund-charge-payments/{paymentId}/pay` (`managed-funds.manage`) with `rowVersion` → 204 starts a payment again: from `AwaitingCash` or `PaymentFailed` (else 400 `errors.Status`, `This payment is Paid and cannot be paid again.`); not enough cash → 400 `errors.Status`, `The fund account can pay 410.00 NZD and this payment is 930.24 NZD.`; a side that has no account → 400 `errors.Status`, `The fund has no open account in NZD.`, `The fund has no active bank account in NZD.` or `The firm has no active bank account in NZD.`, and the payment stays as it is. The platform does not try by itself. A payment has at most one open outgoing payment, `Pending` or `Accepted`. It counts every `Compensation` settlement that is not paid in the same way ([fund-pricing-errors.md](fund-pricing-errors.md) R32; accepted 2026-12-27, landed 2026-12-27). The tax that the fund owes for an applied quarter is reserved too, so a fund charge is paid only from what is left ([fund-tax.md](fund-tax.md) R28; accepted 2026-12-28, landed 2026-12-28). |
| R27 | **Sending.** The send step of the bank job ([withdrawals.md](withdrawals.md) R32) sends `FundCharge` payments too, with the same rules for order, attempts and an inactive bank account. `Accepted` → the outgoing payment is `Accepted`; the fund charge payment does not change. `Rejected` → the outgoing payment is `Rejected`, the fund charge payment is `PaymentFailed` with the failure `PaymentRejected` and the reason's name, and its reservation is released. A failure of the call leaves the outgoing payment `Pending` for the next run. |
| R28 | **Paid: the debit line.** A debit line of a fund bank account whose `endToEndId` is the instruction id of a `FundCharge` outgoing payment of the line's Tenant and bank account, `Pending` with an attempt or `Accepted`, with the same amount: in one database transaction, with the fund account row locked, the platform posts the `Fee` Transaction of R30, the line becomes `Matched` with the new method `FundCharge`, the fund account, the Transaction and the fund charge payment, the outgoing payment becomes `Paid`, and the fund charge payment becomes `Paid` with `paidAt` and the Transaction. The posting releases the payment's own reservation and is exempt from the available cash rule, as a payout is ([withdrawals.md](withdrawals.md) R36). A different amount, or an outgoing payment in any other state → `Unmatched` with `PaymentMismatch`. The check runs with that of a dealing settlement ([fund-dealing.md](fund-dealing.md) R27). No credit line is waited for: the firm bank account is not read (R22), so `Paid` is the end. |
| R29 | **A payment that comes back.** A credit line whose `returnOf` is the debit line of a `Paid` fund charge payment, with the same amount: in one database transaction the line becomes `Matched` with the method `PaymentReturn`, the outgoing payment `Returned`, the flow posts the Reversal of the `Fee` Transaction, booked at the platform time, and the fund charge payment becomes `PaymentFailed` with the failure `PaymentReturned`, without its `paidAt` and its Transaction. Nothing is reserved until a TenantAdmin has it paid again (R26). From the day of the Reversal the amount is payable again (R18). A different amount → `Unmatched` with `PaymentMismatch`. |
| R30 | **The Transaction.** A fund charge is paid by a Transaction of the type `Fee` ([advisory-fee-collection.md](advisory-fee-collection.md) R10, R11), on the fund's account in the base currency: one cash leg with the role `Fee` and the amount minus the payment's, and no other leg. `FeeKind` gains `Management` and `FundExpense`, each with the next free value. The fee detail of the leg has that kind, names the fund charge payment and no schedule and no advisory fee charge; its basis amount is the payment's `averageBase` for `Management` and the `amount` of the expense for `FundExpense`. Source `FundChargePayment` (a new source kind) with the payment's PublicId. It carries the payment detail and takes the booking time of a payout ([withdrawals.md](withdrawals.md) R41). Memo `Management fee` or `Fund expense`. Built by `Transaction.PostFundCharge`, without the manual entry matrix ([custody-modes.md](custody-modes.md) R7). `CreatedBy` is the worker's system name. The two kinds appear only on a `Fee` Transaction of a fund account, and `Advisory` only on an Account of a Customer; the Domain refuses anything else. `FundChargePayment` is not a hand-reversible source: `POST /transactions/{id}/reverse` → 400 ([transaction-source.md](transaction-source.md) R13); a fund charge that was wrongly paid is corrected by an adjustment, which takes two people ([managed-funds.md](managed-funds.md) R30). To the performance read of a fund account the leg has the effect `None`: it is a cost of the account and no flow ([account-performance.md](account-performance.md) R7). The tax year read gives it no event. |

### 4.8 In the figures of the firm, and what a charge stops

| ID | Rule |
| --- | --- |
| R31 | **Bank reconciliation.** In a run of a fund bank account ([bank-reconciliation.md](bank-reconciliation.md) R10), a cash leg with the source `FundChargePayment` is in the ledger through a line of that account and makes no item, as a leg with the source `DealingSettlement` does not ([fund-dealing.md](fund-dealing.md) R35). The `reservedCash` of the run counts R26. A payment that is sent and not yet on the statement changes neither side. No item kind is added, and a run of a client money account never sees a fund charge. |
| R32 | **Fee income** ([fee-income-report.md](fee-income-report.md) R2). `GET /fees/income` gains the management fee of the firm's funds, as a part of its own. `managedFunds`: one entry per managed fund of the Tenant, whatever its status, that has a figure other than 0, sorted by the fund's name: `{ managedFundId, name, currency, payableAtStart, accrued, paid, payableAtEnd }`. `accrued` is the sum of the `ManagementFee` accrual rows of the fund whose day is from `from` to `to`, with 8 decimals. `paid` is `paid(c, to) − paid(c, opening day)` of R18 for the fund's management fee: the `Fee` legs of kind `Management` booked on a day of the period, less their Reversals. `payableAtStart` and `payableAtEnd` are `accrued(c, T) − paid(c, T)` at the end of the opening day and of `to`, with 8 decimals and not rounded. So `payableAtStart + accrued − paid = payableAtEnd`, exactly. Every figure of an entry is in the fund's base currency. The `amounts` of the firm, and not those of an entry of `byAdviser` or `byCustomer`, gain `managementFeeAccrued` and `managementFeePaid`: the sums of the values of those rows and of those legs, each valued on its own day by fee-income-report R10, `null` when one has no value; the rates read are those of the base currencies of the funds too. `taken` does not change: a management fee is not taken from a Customer's cash. The read gains two counts: `fundsNotAccrued`, the funds that have a rate with an `effectiveFrom` on or before `to` and are valued through no day, or through a day before `to`; and `incompleteFundAccruals`, the rows counted in `accrued` with `complete` `false`. For an Adviser the list is empty and the two amounts and the two counts are 0: a fund is no Customer of theirs. An expense is in no figure of fee income: it is money the firm paid out and got back. |
| R33 | **Fee Income Report** ([fee-income-report.md](fee-income-report.md) R29 to R40). The report prints the new part only when `managedFunds` has an entry, so the report of a firm with no fund does not change. Section 1 gains a third heading, "From the firm's managed funds", with two lines: "Management fees accrued for the days of the period" `amounts.managementFeeAccrued`, and "Management fees paid in the period" `amounts.managementFeePaid`. A new last section, section 8, "Management fees of managed funds": one row per entry, "Fund"; "Currency"; "Payable at the start"; "Accrued"; "Paid"; "Payable at the end", the accrued and the payable figures with 8 decimals. Under the table, each printed as written: "Each row is in the base currency of its fund. Payable at the start, plus accrued, less paid, is payable at the end."; "The management fee of a fund is accrued inside its unit price every day and paid to the firm after each month."; "The expenses of a fund are not income of the firm and are in no figure of this report."; "A customer who holds units of a fund pays the advisory fee on their value too. Both fees are in this report." Section 7 gains two sentences: when `fundsNotAccrued` is above 0, "{n} managed fund(s) are not valued through {to}. The management fee of this report is short of their days.", and the report is then `Incomplete`; when `incompleteFundAccruals` is above 0, "{n} day(s) of a managed fund were accrued on a value with something left out. Their fee is not worked out again." An amount of the two that is `null` is named by its label in the sentence of an amount that could not be converted ([fee-income-report.md](fee-income-report.md) R40), which then ends "Section 2 has every currency, and section 8 every fund.", and the report is `Incomplete`. The generator checks that each row of section 8 adds up, with the checks it makes today; a row that does not → the execution is `Failed`. The function text of the catalog row ends "…, and the management fee of the firm's managed funds." Nothing else of the report changes: its access, its parameters, its schedule and its form are as they are. |
| R34 | **The advisory fee still counts a unit** (roadmap Q14). The base of the advisory fee of an Account is the total of its stored valuation ([advisory-fee-accrual.md](advisory-fee-accrual.md) R13), and a unit that the Account holds is in it at its price. That does not change. So a Customer who holds units of the firm's own fund pays the management fee inside the price and the advisory fee on the value of the units. The platform works out both and hides neither; the Fee Income Report says so (R33). How a firm tells its Customers is the firm's, in its disclosure ([advice-disclosure.md](advice-disclosure.md)). Leaving the units out of the base is candidate MF21. |
| R35 | **What a charge stops.** The plain close of the fund's account in its base currency ([managed-funds.md](managed-funds.md) R14) is refused, 400 under the empty `errors` key, after the refusals of [fund-dealing.md](fund-dealing.md) R36: `Cannot close an account while an expense of the fund still accrues.` (an `Approved` expense with a `lastDay` on or after today); `Cannot close an account while the fund owes fund charges.` (a fund charge payment that is not `Paid`, or a charge that has accrued more, to the cent, than its payments add up to). A firm that ends a fund sets a rate of 0, stops its expenses and pays what is owed first. Closing the fund needs its accounts closed ([managed-funds.md](managed-funds.md) R7), so it needs this too. A rate is never a reason to refuse: a fund that holds nothing accrues no fee. After these refusals comes one more: `Cannot close an account while a pricing error of the fund is open.` ([fund-pricing-errors.md](fund-pricing-errors.md) R45; accepted 2026-12-27, landed 2026-12-27) And one more: `Cannot close an account while tax of the fund is not applied or not paid.` ([fund-tax.md](fund-tax.md) R34; accepted 2026-12-28, landed 2026-12-28) |

### 4.9 Reads

| ID | Rule |
| --- | --- |
| R36 | **Rates.** `GET /managed-funds/{id}/management-fee-rates` → list envelope of every row of the fund, by `effectiveFrom`: `{ id, effectiveFrom, ratePercent, state, rowVersion }`, with `state` `InEffect` or `Pending`. `GET …/{rateId}` → the item. |
| R37 | **Expenses.** `GET /managed-funds/{id}/expenses` → list envelope, the latest `from` first. Optional filter `status` (one or more names, comma-separated; unknown → 400 `errors.Status`). An item is `{ id, name, currency, amount, from, to, lastDay, days, dailyAmount, status, accruedAmount, paidAmount, payableAmount, enteredBy, enteredAt, approvedBy, approvedAt, stopped, memo, rowVersion }`. `accruedAmount` is the sum of its accrual rows (8 decimals), `paidAmount` the sum of the amounts of its payments that are `Paid`, and `payableAmount` what a request to pay would store now (R25), 0 when nothing would be. `stopped` is `{ lastDay, reason, by, at }` or `null`. A person is `{ id, name }`. `GET …/{expenseId}` → the item. |
| R38 | **Accruals.** `GET /managed-funds/{id}/fund-charge-accruals` → list envelope, newest day first, then the `ManagementFee` row before the expenses by name. Optional filters: `kind`, `fundExpenseId`, `complete`, `from` and `to` (days, inclusive; not a date → 400 `errors.From` / `errors.To`; `from` after `to` → 400 `errors.From`). An item is `{ date, kind, fundExpenseId, fundExpenseName, base, ratePercent, managementFeeRateId, amount, complete }`; the three fields of a rate are `null` on an expense row and the two of an expense `null` on a management fee row. `page` default 1, `pageSize` default 20, at most 100. A fund never accrued → an empty page. |
| R39 | **Payments.** `GET /managed-funds/{id}/fund-charge-payments` → list envelope, the latest `periodTo` first, then newest first. Optional filters: `kind`, `fundExpenseId`, `status`, `open=true` (not `Paid`). An item is `{ id, kind, fundExpenseId, fundExpenseName, periodFrom, periodTo, days, accruedAmount, averageBase, currency, amount, reference, status, failure, paidAt, createdAt }`. `GET …/{paymentId}` → the item with `payingAccount` and `payee` (each `{ id, accountName, accountNumber }` with the number masked as on a statement line), `requestedBy` (a person, `null` on a management fee), `transactionId`, `payments` (the outgoing payments, as on a dealing settlement, [fund-dealing.md](fund-dealing.md) R44) and `rowVersion`. Status: `AwaitingCash`, `AwaitingPayment`, `PaymentFailed`, `Paid`. |
| R40 | **Fields on items that exist.** A line of a fund valuation of the two new kinds ([fund-valuation.md](fund-valuation.md) R26) has `accountId` and `accountName` `null` and adds `accrued` and `paid`, the two figures of R18 for its day, worked out on the read; an `ExpensePayable` line also adds `fundExpenseId` and `fundExpenseName`. Liabilities are sorted: `RedemptionsPayable` by pricing day, then `ManagementFeePayable`, then `ExpensePayable` by name. The fund item ([managed-funds.md](managed-funds.md) R8) gains `managementFee`, `{ ratePercent, effectiveFrom }` of the rate of today or `null`, and `openFundChargePayments`, a count of the payments that are not `Paid`. On the fund's account item, `reservedCash` follows R26. The transaction item carries `fundCharge`: `{ managedFundId, managedFundName, fundChargePaymentId, kind, fundExpenseName, periodFrom, periodTo }`, `null` on every other Transaction; the `fee` object of its leg has `kind` `Management` or `FundExpense`, with `scheduleId` and `chargeId` `null`. The statement line item gains `fundChargePaymentId`. The run item gains the count of R24. The read of fee income gains the fields of R32. |

### 4.10 For later items, and what stays

| ID | Rule |
| --- | --- |
| R41 | **What later items rely on, and add.** MF6 adds the pages: the rate, the expenses with their approval, the accruals, the payments, the firm bank account in the Back Office, the two liability lines on the page of a fund valuation, and a seeded fund with a rate. MF7 reads the accrual rows when a past day is worked out again, and adds the first payment of the firm into a fund. MF8 reads the accrual rows as the deductions of the fund, and says how much of a charge is one. MF9 adds the tax to pay as a liability line beside these. MF11 reads the accrual rows for the fund charges of a fund update: the management fee as the manager's basic fee, and the expenses as the rest. A later kind of charge, of line or of payment changes no record that is already stored. MF7 is answered: a pricing error reads the `ManagementFee` rows of its days, and the firm pays the excess into the fund with what the fund lost. An expense that accrued too much is not put right by it ([fund-pricing-errors.md](fund-pricing-errors.md) R19, R20, R33; accepted 2026-12-27, landed 2026-12-27). MF8 is answered: each accrual row is a deduction of the fund in full, on the day it accrues, also when part of what the fund earns is not income ([fund-income.md](fund-income.md) R15; accepted 2026-12-27, landed 2026-12-28). MF9 is answered: no fee is taken off the share of one unit holder ([fund-tax.md](fund-tax.md) R11; accepted 2026-12-28, landed 2026-12-28). MF11 is answered: it reads the rows of the year to 31 March, the management fee as the manager's basic fee and the expenses as the rest, paid or not ([fund-update.md](fund-update.md) R21; accepted 2026-12-29, landed 2026-12-29). |
| R42 | **Nothing else changes.** A fund with no rate and no expense is valued and priced as before, and a Tenant with no fund sees no route answer differently, except the new fields that are empty or 0. A fund account is still charged no advisory fee and no trade fee, and takes no withdrawal ([managed-funds.md](managed-funds.md) R24, R31, R35). No Account of a Customer is touched: a unit holder pays the charges in the price and has no entry for them. Interest that the fund's bank has not paid is still in no figure ([fund-valuation.md](fund-valuation.md) R9). Period close gets no new bound: a `Fee` Transaction takes the booking time of a payout, which is in an open period. No monitoring rule reads a fund charge. The simulator does not change: a payment to an account that is not one of its own adds the debit line only ([fund-dealing.md](fund-dealing.md) R31). No domain event is raised. |

Policies: none new. The reads take `managed-funds.read`, the writes `managed-funds.manage`, and the firm bank account `tenants.manage`.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `ManagementFeeRate` | aggregate (new, `src/Domain/ManagedFunds`) | `TenantId`, `ManagedFundId`, `EffectiveFrom`, `RatePercent`, `RowVersion`. `From(fund, effectiveFrom, ratePercent, today)`, `Change(...)`; `IsInEffect(today)`; `On(rows, day)`, the rate of a day (R4 to R6) |
| `FundExpense` | aggregate (new) | `TenantId`, `ManagedFundId`, `Name`, `Currency`, `Amount`, `From`, `To`, `LastDay`, `DailyAmount`, `Status`, `Memo?`, the people and the times of entry, approval and stop, `StopReason?`, `RowVersion`. `Enter(fund, terms, by, today, now)`, `Change(...)`; `Approve(by, today, now)` holds R9; `Stop(lastDay, reason, by, today, now)` holds R10; `AccruesOn(day)` (R11). Nothing changes an `Approved` expense but a stop |
| `FundExpenseStatus` | enum (new) | `Proposed = 0`, `Approved = 1` |
| `FundChargeKind` | enum (new) | `ManagementFee = 0`, `Expense = 1` |
| `FundChargeAccrual` | entity (new) | `TenantId`, `ManagedFundId`, `Date`, `Kind`, `FundExpenseId?`, `ManagementFeeRateId?`, `FundValuationId`, `Base?`, `RatePercent?`, `Amount`, `Complete`, `AccruedAt`. `ForManagementFee(fund, day, rate, base, complete, …)` returns nothing for an amount of 0; `ForExpense(expense, day, …)`. No method changes one. `long` id, no audit columns |
| `FundChargeRules` | static (new) | `ManagementFee(base, ratePercent)` (R14); `DailyAmount(amount, days)` (R7); `Payable(accrued, paid, dp)` (R18); `PaymentAmount(accruedThrough, earlierPayments, dp)` (R23); `BillingDate(valuedThrough)`, the last day of the latest calendar month that has ended (R24). No I/O |
| `FundChargePayment` | aggregate (new) | `TenantId`, `ManagedFundId`, `Kind`, `FundExpenseId?`, `PeriodFrom`, `PeriodTo`, `Days`, `AccruedAmount`, `AverageBase?`, `Currency`, `Amount`, the paying fund bank account and the firm bank account, `Reference`, `Status`, `Failure?`, `PaidAt?`, `FeeTransactionId?`, `RequestedByUserId?`, `ValuationRunId?`, `RowVersion`. `ForManagementFee(...)`, `ForExpense(...)`; `StartPayment(...)`, `WaitForCash()`, `FailNoBankAccount()`, `EnsureCanBePaid()`, `MarkPaid(at, transactionId)`, `RejectPayment()`, `ReturnPayment()` hold R26 to R29 |
| `FundChargePaymentStatus`, `FundChargePaymentFailure` | enums (new) | `AwaitingCash = 0`, `AwaitingPayment = 1`, `PaymentFailed = 2`, `Paid = 3`. `NoBankAccount = 0`, `PaymentRejected = 1`, `PaymentReturned = 2` |
| `FirmBankAccount` | aggregate (new, `src/Domain/Entities`) | `TenantId`, `Currency`, `BankName`, `AccountName`, `AccountNumber`, `IsActive`, `RowVersion`. `Disable()`, `Enable()`. No connection (R22) |
| `FundValuationLineKind` | enum (MF2) | `ManagementFeePayable`, `ExpensePayable`, both liabilities, each with the next free value (R19) |
| `FundValuationLine` | entity (MF2) | `AccountId` may be `null`; `FundExpenseId?`. `ForManagementFee(payable)`, `ForExpense(expense, payable)` |
| `FundValuation` | entity (MF2) | `AssetsOf(lines)`: the sum that R13 reads before the liability lines exist. `From(...)` is as it was |
| `FeeKind` | enum (existing) | `Management`, `FundExpense`, each with the next free value (R30) |
| `Transaction` | aggregate (existing) | `PostFundCharge(account, payment, …)`. The rules of which fee kind may be on which Account (R30) |
| `TransactionSourceKind` | enum (existing) | `FundChargePayment`, with the next free value |
| `OutgoingPaymentKind` | enum (existing) | `FundCharge`, with the next free value: `ForFundCharge(payment, payingAccount, payee)` |
| `StatementLineMatchMethod` | enum (existing) | `FundCharge`, with the next free value |
| `AvailableCash`, the reserved cash of an Account | existing | Count R26 |
| `ValuationRun` | aggregate (existing) | One count more (R24) |

```text
one fund, day d, in the database transaction of fund-valuation R17
  the asset lines of d, folded                                    (fund-valuation R7 to R12; fund-dealing R32)
  base = FundValuation.AssetsOf(lines)                            (R13)
  rate of d ?            -> FundChargeAccrual.ForManagementFee    (R14, R17); nothing for an amount of 0
  each expense that accrues on d -> FundChargeAccrual.ForExpense  (R15)
  the liability lines: RedemptionsPayable                         (fund-dealing R32)
                       ManagementFeePayable, when payable > 0     (R18, R19)
                       ExpensePayable per expense, when payable > 0
  FundValuation.From(lines); MarkValued(d); the price of d        (fund-units R34)

one fund, after its days and its dealing of the run               (R24)
  one database transaction under the lock on the fund row:
      L = BillingDate(ValuedThrough);  none, or a ManagementFee payment with PeriodTo >= L ?  -> nothing
      amount = PaymentAmount(accrued(fee, L), earlier payments)   (R23);  <= 0 ?  -> nothing
      FundChargePayment.ForManagementFee(...); start it           (R26)
```

Invariants:

- A fund has at most one rate per `EffectiveFrom`. A rate in effect is never changed.
- An `Approved` expense has two different people, the one who entered it and the one who approved it. Its `LastDay` is on or before its `To`.
- A `(fund, day)` has at most one `ManagementFee` accrual, and an `(expense, day)` at most one. A row of an expense is of a day from its `From` to its `LastDay`. An accrual row is never changed.
- An accrual row names the fund valuation of its fund and its day.
- The amounts of the payments of a charge add up to `Round(accrued(c, T), dp)` for `T` the latest `PeriodTo` of the charge. So `payable` is never below 0.
- A fund has at most one `ManagementFee` payment per `PeriodTo`, and its `PeriodTo` is the last day of a calendar month.
- A fund charge payment has at most one open outgoing payment, and at most one `Fee` Transaction that is not reversed. It is `Paid` if and only if it has `PaidAt` and that Transaction.
- A `Fee` Transaction of kind `Management` or `FundExpense` is on a fund account in the base currency of its fund.
- A Tenant has at most one active firm bank account per currency.

Domain events:

- None. `TransactionPosted` is raised for the `Fee` Transaction as for every posting.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `ManagementFeeRates` | add: `Id`, `PublicId`, `TenantId`, `ManagedFundId`, `EffectiveFrom date`, `RatePercent decimal(7,4)`, `RowVersion`, audit | PK `Id`. UQ `PublicId`. UQ `(TenantId, Id)`. UQ `(ManagedFundId, EffectiveFrom)`. FK `(TenantId, ManagedFundId)` → `ManagedFunds`. CHECK `RatePercent` 0–100 |
| `FundExpenses` | add (columns below) | PK `Id`. UQ `PublicId`. UQ `(TenantId, Id)`. FK `(TenantId, ManagedFundId)` → `ManagedFunds`, `Currency` → `Currencies`, the three people → `Users (TenantId, Id)`. Index `(ManagedFundId, Status, FromDate)` |
| `FundChargeAccruals` | add (columns below) | PK `Id`. UQ `(TenantId, Id)`. FK `(TenantId, ManagedFundId)` → `ManagedFunds`, `(TenantId, FundValuationId)` → `FundValuations`, `(TenantId, FundExpenseId)` → `FundExpenses`, `(TenantId, ManagementFeeRateId)` → `ManagementFeeRates`. Unique filtered `(ManagedFundId, AccrualDate) WHERE Kind = 0`. Unique filtered `(FundExpenseId, AccrualDate) WHERE Kind = 1`. Index `(ManagedFundId, Kind, AccrualDate)` |
| `FundChargePayments` | add (columns below) | PK `Id`. UQ `PublicId`. UQ `(TenantId, Id)`. UQ `(TenantId, Reference)`. Unique filtered `(ManagedFundId, PeriodTo) WHERE Kind = 0`. FK `(TenantId, ManagedFundId)` → `ManagedFunds`, `(TenantId, FundExpenseId)` → `FundExpenses`, `(TenantId, FundBankAccountId)` → the fund bank accounts, `(TenantId, FirmBankAccountId)` → `FirmBankAccounts`, `(TenantId, FeeTransactionId)` → `Transactions`, `(TenantId, ValuationRunId)` → `ValuationRuns`, the person → `Users`. Index `(TenantId, Status)`; index `(ManagedFundId, Kind, FundExpenseId, PeriodTo)` |
| `FirmBankAccounts` | add: `Id`, `PublicId`, `TenantId`, `Currency char(3)`, `BankName`, `AccountName`, `AccountNumber`, `IsActive bit`, `RowVersion`, audit; the text columns as on `ClientMoneyAccounts` | PK `Id`. UQ `PublicId`. UQ `(TenantId, Id)`. Unique filtered `(TenantId, Currency) WHERE IsActive = 1`. Unique filtered `(AccountNumber) WHERE IsActive = 1`. FK `TenantId` → `Tenants`, `Currency` → `Currencies` |
| `FundValuationLines` | alter. `AccountId` becomes `NULL`. Add `FundExpenseId int NULL` | FK `(TenantId, FundExpenseId)` → `FundExpenses`. CHECK `Kind` gains the two kinds. The CHECK of what each kind names: the two kinds have no `AccountId` and no other source, and `FundExpenseId` is set if and only if the kind is `ExpensePayable`; every other kind keeps its `AccountId`. Unique filtered `(FundValuationId) WHERE Kind = ManagementFeePayable`; unique filtered `(FundValuationId, FundExpenseId) WHERE FundExpenseId IS NOT NULL` |
| `TransactionFeeDetails` | alter. Add `FundChargePaymentId int NULL` | FK. CHECK `Kind` gains the two kinds. The CHECK of what a detail names gains its arm: the two kinds name a fund charge payment, no schedule and no advisory fee charge; the other kinds name no fund charge payment. Index `(FundChargePaymentId)` |
| `Transactions` | alter | CHECK `SourceKind` and the CHECK of the source id gain the new kind |
| `OutgoingPayments` | alter. Add `FundChargePaymentId int NULL` | FK. CHECK `Kind` gains the kind; the CHECK "exactly one of" gains its arm. Unique filtered: one open payment per fund charge payment |
| `BankStatementLines` | alter. Add `FundChargePaymentId int NULL` | FK. CHECK `MatchMethod` gains the method; `CK_BankStatementLines_Match` gains its arm |
| `ValuationRuns` | alter. Add `FundChargePayments int NOT NULL DEFAULT 0` | CHECK `≥ 0` |
| `Reports` | update the function text of the row `fee-income` (R33) | |

`FundExpenses`:

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | int identity | no | |
| PublicId | uniqueidentifier | no | |
| TenantId | int | no | Tenant query filter |
| ManagedFundId | int | no | |
| Name | nvarchar(200) | no | |
| Currency | char(3) | no | The fund's base currency |
| Amount | decimal(18,4) | no | CHECK `> 0` |
| FromDate, ToDate | date | no | CHECK `ToDate >= FromDate`. CHECK `DATEDIFF(day, FromDate, ToDate) <= 365` |
| LastDay | date | no | CHECK `LastDay <= ToDate` |
| DailyAmount | decimal(18,8) | no | CHECK `> 0` |
| Status | int | no | CHECK 0–1 |
| Memo | nvarchar(500) | yes | |
| EnteredByUserId, EnteredAt | int, datetimeoffset | no | |
| ApprovedByUserId, ApprovedAt | int, datetimeoffset | yes | Both set if and only if `Status = 1` (CHECK). CHECK `ApprovedByUserId <> EnteredByUserId` |
| StoppedByUserId, StoppedAt, StopReason | int, datetimeoffset, nvarchar(500) | yes | All three set or all three null (CHECK). CHECK `LastDay = ToDate` when they are null. Set only when `Status = 1` (CHECK) |
| RowVersion, audit | | | |

`FundChargeAccruals`:

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | bigint identity | no | |
| TenantId | int | no | Tenant query filter |
| ManagedFundId | int | no | |
| AccrualDate | date | no | A UTC day |
| Kind | int | no | `FundChargeKind`, CHECK 0–1 |
| FundExpenseId | int | yes | Set if and only if `Kind = 1` (CHECK) |
| ManagementFeeRateId | int | yes | With `Base` and `RatePercent`: all three set if and only if `Kind = 0` (CHECK) |
| FundValuationId | bigint | no | The fund valuation of the same fund and day |
| Base | decimal(18,4) | yes | CHECK `>= 0` |
| RatePercent | decimal(7,4) | yes | As on the rate row when the day was stored |
| Amount | decimal(18,8) | no | CHECK `> 0` |
| Complete | bit | no | CHECK `Complete = 1` when `Kind = 1` |
| AccruedAt | datetimeoffset | no | Platform time |

`FundChargePayments`:

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | int identity | no | |
| PublicId | uniqueidentifier | no | |
| TenantId | int | no | Tenant query filter |
| ManagedFundId | int | no | |
| Kind | int | no | CHECK 0–1 |
| FundExpenseId | int | yes | Set if and only if `Kind = 1` (CHECK) |
| PeriodFrom, PeriodTo | date | no | CHECK `PeriodTo >= PeriodFrom` |
| Days | int | no | CHECK `> 0` |
| AccruedAmount | decimal(18,8) | no | CHECK `> 0` |
| AverageBase | decimal(18,4) | yes | Set if and only if `Kind = 0` (CHECK) |
| Currency | char(3) | no | The fund's base currency |
| Amount | decimal(18,4) | no | CHECK `> 0` |
| FundBankAccountId, FirmBankAccountId | int | yes | One or both are null only with the failure `NoBankAccount` (CHECK) |
| Reference | varchar(18) | no | |
| Status | int | no | CHECK 0–3 |
| Failure | int | yes | CHECK 0–2. Set if and only if `Status = 2` (CHECK) |
| PaidAt, FeeTransactionId | datetimeoffset, int | yes | Both set if and only if `Status = 3` (CHECK) |
| RequestedByUserId | int | yes | Set if and only if `Kind = 1` (CHECK) |
| ValuationRunId | int | yes | Set if and only if `Kind = 0` (CHECK): the run that stored it |
| RowVersion, audit | | | |

Every FK is RESTRICT. No back-fill: no fund has a rate, an expense or an accrual before the script, the new count of an existing run is 0, and every line that exists keeps its `AccountId`. Held by the domain and the application, since they span rows or need a read: that an account number is not one of an active client money account or fund bank account (R22); that the payments of a charge add up to its accruals (R23); that a row of an expense is inside its days; that a fee kind is on an Account of the right owner (R30).

Size: one `ManagementFee` row per fund and day, one row per expense and day, and one payment per fund and month: about 365 rows per fund and per expense a year.

Script: `database/schema/0108_fund_charges.sql`. It runs after the script of [fund-dealing.md](fund-dealing.md) §6.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `AddManagementFeeRate`, `ChangeManagementFeeRate`, `DeleteManagementFeeRate` (new) | PublicId; none | R1, R4 to R6 |
| Query | `GetManagementFeeRates`, `GetManagementFeeRateById` (new) | list envelope, item | R1, R36 |
| Command | `EnterFundExpense`, `ChangeFundExpense`, `DeleteFundExpense`, `ApproveFundExpense`, `StopFundExpense` (new) | PublicId; none | R1, R7 to R11 |
| Query | `GetFundExpenses`, `GetFundExpenseById` (new) | list envelope, item | R1, R37 |
| Service | `AccrueFundCharges` (new): the rows and the two kinds of line of one fund and day, called by `StoreFundValuations` | rows, lines | R12 to R19 |
| Service | `StoreFundValuations`, `RunValuations` (existing, MF2 to MF4) | | R12, R24 |
| Service | `PayManagementFees` (new): the payment step of one fund | whether a payment was stored | R23, R24, R26 |
| Command | `PayFundExpense` (new) | PublicId | R1, R23, R25, R26 |
| Command | `PayFundChargePayment` (new) | none | R1, R26 |
| Query | `GetFundChargeAccruals` (new) | list envelope | R1, R38 |
| Query | `GetFundChargePayments`, `GetFundChargePaymentById` (new) | list envelope, item | R1, R39 |
| Service | The send step and the line processing of the bank job (existing) | | R27 to R30 |
| Service | `ReconcileClientMoneyAccount` (existing) | | R31 |
| Query | `GetFeeIncome`, and the generator of the Fee Income Report (existing) | | R32, R33 |
| Command | `CreateFirmBankAccount`, `DisableFirmBankAccount`, `EnableFirmBankAccount` (new, `src/Application/FirmBankAccounts/`) | PublicId; none | R1, R22 |
| Query | `GetFirmBankAccounts`, `GetFirmBankAccountById` (new) | list, item | R1, R22 |
| Command | The plain close of an Account, `ReverseTransaction` (existing) | | R35, R30 |
| Query | `GetFundValuationByDate`, `GetManagedFundById`, the transaction, statement line and run items (existing) | | R40 |

The feature folder is `src/Application/ManagedFunds/Charges/`.

Where each rule lives:

| Rule | Where |
| --- | --- |
| The fee and the expense of a day, what is payable, the amount of a payment (R14, R15, R18, R23) | `FundChargeRules` in Domain. The Application reads the rows and the Transactions and passes the sums in |
| The base (R13) | `FundValuation.AssetsOf`, on the lines that `StoreFundValuations` has built |
| A rate and an expense never reach back (R6, R11) | `ManagementFeeRate` and `FundExpense`, with the clock read once in the command |
| Four eyes (R9) | `FundExpense.Approve` |
| A month is paid once (R24) | The lock on the fund's row and the unique index on `(ManagedFundId, PeriodTo)` |
| The cash a payment needs, and its reservation (R26) | The sums that `AvailableCash` and the account item read, under the lock on the fund account |
| The line of a bank that belongs to a payment (R28, R29) | The classification of a statement line, beside the rules of a dealing settlement |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET, POST | `/managed-funds/{id}/management-fee-rates` | `managed-funds.read`; `managed-funds.manage` | 200 envelope; 201 `{ "id" }` | 400 / 401 / 403 / 404 |
| GET, PUT, DELETE | `/managed-funds/{id}/management-fee-rates/{rateId}` | `managed-funds.read`; `managed-funds.manage` | 200 item; 204 | 400 / 401 / 403 / 404 / 409 |
| GET, POST | `/managed-funds/{id}/expenses` | `managed-funds.read`; `managed-funds.manage` | 200 envelope; 201 `{ "id" }` | 400 / 401 / 403 / 404 |
| GET, PUT, DELETE | `/managed-funds/{id}/expenses/{expenseId}` | `managed-funds.read`; `managed-funds.manage` | 200 item; 204 | 400 / 401 / 403 / 404 / 409 |
| POST | `/managed-funds/{id}/expenses/{expenseId}/approve`, `…/stop` | `managed-funds.manage` | 204 | 400 / 401 / 403 / 404 / 409 |
| POST | `/managed-funds/{id}/expenses/{expenseId}/pay` | `managed-funds.manage` | 201 `{ "id" }` | 400 / 401 / 403 / 404 |
| GET | `/managed-funds/{id}/fund-charge-accruals` | `managed-funds.read` | 200 envelope | 400 / 401 / 403 / 404 |
| GET | `/managed-funds/{id}/fund-charge-payments` | `managed-funds.read` | 200 envelope | 400 / 401 / 403 / 404 |
| GET | `/managed-funds/{id}/fund-charge-payments/{paymentId}` | `managed-funds.read` | 200 item | 401 / 403 / 404 |
| POST | `/managed-funds/{id}/fund-charge-payments/{paymentId}/pay` | `managed-funds.manage` | 204 | 400 / 401 / 403 / 404 / 409 |
| GET, POST | `/tenants/{tenantId}/firm-bank-accounts` | `tenants.manage` | 200 list; 201 `{ "id" }` | 400 / 401 / 403 / 404 |
| GET | `/tenants/{tenantId}/firm-bank-accounts/{id}` | `tenants.manage` | 200 item | 401 / 403 / 404 |
| POST | `/tenants/{tenantId}/firm-bank-accounts/{id}/disable`, `…/enable` | `tenants.manage` | 204 | 400 / 401 / 403 / 404 / 409 |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20 max 100.

No route writes an accrual row, a `Fee` Transaction or a payment of the management fee. Neither BFF proxies the routes of this slice (MF6).

### 8.1 Bodies

A rate, `POST /managed-funds/{id}/management-fee-rates`: `{ "effectiveFrom": "2027-03-01", "ratePercent": 1.00 }`.

An expense, `POST /managed-funds/{id}/expenses`:

```json
{
  "name": "Supervisor fee, year to February 2028",
  "amount": 7320.00,
  "from": "2027-03-01",
  "to": "2028-02-29",
  "memo": "Supervisor's fee letter of 12 February 2027"
}
```

Approve: `{ "rowVersion": "<base64>" }`. Stop: `{ "lastDay": "2027-09-30", "reason": "The supervisor changes on 1 October.", "rowVersion": "<base64>" }`. Pay an expense: no body. Pay a payment again: `{ "rowVersion": "<base64>" }`.

The expense item, `GET /managed-funds/{id}/expenses/{expenseId}`, on 2027-04-09 at 14:00 (§1.1):

```json
{
  "id": "<expense publicId>",
  "name": "Supervisor fee, year to February 2028",
  "currency": "NZD",
  "amount": 7320.00,
  "from": "2027-03-01",
  "to": "2028-02-29",
  "lastDay": "2028-02-29",
  "days": 366,
  "dailyAmount": 20.00000000,
  "status": "Approved",
  "accruedAmount": 740.00000000,
  "paidAmount": 740.00,
  "payableAmount": 0.00,
  "enteredBy": { "id": "<user publicId>", "name": "Alex Admin" },
  "enteredAt": "2027-02-22T02:10:05Z",
  "approvedBy": { "id": "<user publicId>", "name": "Blair Admin" },
  "approvedAt": "2027-02-22T03:40:51Z",
  "stopped": null,
  "memo": "Supervisor's fee letter of 12 February 2027",
  "rowVersion": "<base64>"
}
```

An item of `GET /managed-funds/{id}/fund-charge-accruals`, the management fee of 2027-03-02:

```json
{
  "date": "2027-03-02",
  "kind": "ManagementFee",
  "fundExpenseId": null,
  "fundExpenseName": null,
  "base": 1100000.00,
  "ratePercent": 1.0000,
  "managementFeeRateId": "<rate publicId>",
  "amount": 30.13698630,
  "complete": true
}
```

A fund charge payment, `GET /managed-funds/{id}/fund-charge-payments/{paymentId}`, P1 of §1.1 on 2027-04-02 at 13:02:

```json
{
  "id": "<payment publicId>",
  "kind": "ManagementFee",
  "fundExpenseId": null,
  "fundExpenseName": null,
  "periodFrom": "2027-03-01",
  "periodTo": "2027-03-31",
  "days": 31,
  "accruedAmount": 930.23698630,
  "averageBase": 1095279.0323,
  "currency": "NZD",
  "amount": 930.24,
  "reference": "FC-2B7D90A4C1E6",
  "status": "AwaitingPayment",
  "failure": null,
  "paidAt": null,
  "createdAt": "2027-04-02T13:00:52Z",
  "payingAccount": { "id": "<publicId>", "accountName": "North Balanced Fund NZD", "accountNumber": "****4410" },
  "payee": { "id": "<publicId>", "accountName": "Demo Wealth Limited", "accountNumber": "****9031" },
  "requestedBy": null,
  "transactionId": null,
  "payments": [
    { "status": "Pending", "attempts": 0, "lastFailure": null, "createdAt": "2027-04-02T13:00:52Z" }
  ],
  "rowVersion": "<base64>"
}
```

The two new lines of the fund valuation of 2027-04-02 ([fund-valuation.md](fund-valuation.md) §8.1):

```json
[
  {
    "kind": "ManagementFeePayable",
    "side": "Liability",
    "accountId": null,
    "accountName": null,
    "currency": "NZD",
    "amount": 59.97,
    "status": "Counted",
    "fx": null,
    "value": 59.97,
    "accrued": 990.21150027,
    "paid": 930.24
  },
  {
    "kind": "ExpensePayable",
    "side": "Liability",
    "accountId": null,
    "accountName": null,
    "currency": "NZD",
    "amount": 660.00,
    "status": "Counted",
    "fx": null,
    "value": 660.00,
    "accrued": 660.00000000,
    "paid": 0.00,
    "fundExpenseId": "<expense publicId>",
    "fundExpenseName": "Supervisor fee, year to February 2028"
  }
]
```

An entry of `managedFunds` of `GET /fees/income?from=2027-03-01&to=2027-03-31`:

```json
{
  "managedFundId": "5d0c1b7e-3a52-4f0e-9c1d-7b2e4a6f8c10",
  "name": "North Balanced Fund",
  "currency": "NZD",
  "payableAtStart": 0.00000000,
  "accrued": 930.23698630,
  "paid": 0.00,
  "payableAtEnd": 930.23698630
}
```

A firm bank account, `POST /tenants/{tenantId}/firm-bank-accounts`: `{ "currency": "NZD", "bankName": "Simulated Bank", "accountName": "Demo Wealth Limited", "accountNumber": "02-0500-0769031-00" }`.

### 8.2 Errors

One problem code is added to [api-design.md](../api-design.md) §4.2: `management_fee_rate_in_effect` (409), returned by `PUT` and `DELETE /managed-funds/{id}/management-fee-rates/{rateId}`. No client page calls a route of this slice (C6); MF6 names the pages. `stale_row_version` and `disabled` are used as they are. Every other refusal is ordinary validation (400 with `errors`).

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| An Adviser or a Customer on a route under `/managed-funds`; a ComplianceOfficer or a SystemAdmin on a write there | 403 |
| Anyone but a SystemAdmin on a route of the firm bank account | 403 |
| A caller of a disabled Tenant | 403 |
| A fund of another Tenant; a rate, an expense or a payment that is not of the fund in the path; an unknown id | 404, not 403 |
| `effectiveFrom` or `from` not after today; a second rate of the same day | 400 `errors.EffectiveFrom` / `errors.From` |
| `ratePercent` below 0, above 100, or with more than 4 decimals | 400 `errors.RatePercent` |
| A change or a delete of a rate in effect | 409 `management_fee_rate_in_effect` |
| An expense with an amount of 0 or less or too many decimals, `to` before `from`, or more than 366 days | 400 `errors` at the field |
| A change or a delete of an `Approved` expense | 400 under the empty `errors` key |
| An approval by the person who entered the expense; of an expense that is already approved | 400 under the empty `errors` key |
| An approval of an expense whose first day has come | 400 `errors.From` |
| A stop with a `lastDay` before today, or not before the expense's last day; a stop of a `Proposed` expense | 400 `errors.LastDay`; 400 under the empty `errors` key |
| A request to pay an expense with nothing accrued and unpaid | 400 under the empty `errors` key |
| A pay of a payment that is `Paid` or `AwaitingPayment`, that the fund account cannot pay, or that has no bank account on a side | 400 `errors.Status` |
| A write on a Closed fund | 400 under the empty `errors` key |
| A missing `rowVersion`; a stale one | 400; 409 `stale_row_version` |
| A second active firm bank account in a currency; an account number of another active bank account of the platform | 400 `errors.Currency`; 400 `errors.AccountNumber` |
| A hand reverse of the `Fee` Transaction of a fund charge | 400 ([transaction-source.md](transaction-source.md) R13) |
| A plain close of the fund's base currency account while an expense accrues or a charge is owed | 400 under the empty `errors` key |
| `tenantId` in a query or a body, from a TenantAdmin or a ComplianceOfficer | 400 |

Cross-tenant or wrong-collection id → **404**, not 403.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

The rate, the expenses, the accruals and the payments are [adviser-portal-fund-charges.md](../adviser-portal/adviser-portal-fund-charges.md), and the firm bank account is [back-office-managed-funds.md](../backoffice/back-office-managed-funds.md), both accepted and landed 2026-12-27. What follows is what this slice did.

None in this slice. The pages for the rate, the expenses and their approval, the accruals, the payments and the firm bank account are MF6 (roadmap MF6). The routes of this slice are called from Scalar and from tests.

Pages that exist show what they already show. The Reports page of the Adviser Portal asks for the Fee Income Report with the form it has; the PDF has the new part when the firm has a fund with a fee (R33). The transaction page shows a `Fee` Transaction on a fund account with its leg and no section for `fundCharge` until MF6. The Back Office page of a valuation run ignores the new count.

### 9.1 Seeds and hosting

- No change to `webapi --seed-demo`, `TestSeed`, the Development smoke seed or the rich seed, except the function text of the catalog row `fee-income`, which the script updates. No seeded Tenant has a fund ([managed-funds.md](managed-funds.md) §9.1) or a firm bank account. MF6 seeds both.
- The script of §6 runs with the schema applicator on the next start of `webapi` or `worker`.
- No setting of a host, no AppHost resource, no secret, no job and no queue. The daily job `valuation-run` accrues and stores the payment of a month. The bank job sends and matches.
- The simulator does not change. A firm bank account is an account number that the simulator's bank does not hold, so a payment to it adds the debit line on the fund bank account and nothing else.

---

## 10. Tests

The tests are the executable form of §4; §13 says where each part is tested. The feature partition is `ManagedFunds`. The slice changes the valuation run, the bank job, the bank reconciliation, the fee income read and its report, and the `Fee` Transaction, so their partitions run with it: `Valuations`, `BankFeed`, `BankReconciliations`, `Fees`, `Reports`, `AdvisoryFees`, `Transactions` and `Performance`. The new functional fixtures are `[Parallelizable]`. Neither the simulator nor a portal changes, so there is no test of either.

The example of §1.1 is in the future, and no run values a day that is not final. The functional tests replay it on March and April 2021, whose days have the same weekdays, with the same amounts, and store the rate and the expense through the Domain, since no route writes one for a past day.

---

## 11. Locked in this spec

No new ADR. [ADR 0023](../adr/0023-accounts-of-a-managed-fund.md) decision 5 keeps the pools apart, and a fund charge leaves the pool of a fund for an account that is in no pool. [ADR 0022](../adr/0022-derived-cost-restated-in-place.md) rule 14 keeps a stored result of the past as written, and an accrual row is one.

| Item | Lock |
| --- | --- |
| The management fee | A dated rate in percent a year per fund, in effect from a day after it is written, then never changed |
| Its base | The `assets` of the fund valuation of the day |
| The formula | `Round(rate ÷ 100 × assets ÷ 365, 8)` for every calendar day |
| A fund expense | An amount for a period of at most 366 days in the base currency, spread evenly; entered by one TenantAdmin and approved by another; stopped, never changed |
| The record | One accrual row per charge and day, stored with the fund valuation of the day, never changed |
| In the net asset value | Two kinds of liability line: what each charge has accrued to the cent, less what was paid by the end of the day |
| The payee | The firm bank account, per Tenant and currency, set by a SystemAdmin, not read by the platform |
| Paying the fee | By calendar month, by the valuation run, with no person |
| Paying an expense | When one TenantAdmin asks, through the last stored day |
| The amount of a payment | The running sum to the cent less the payments before it |
| The fund's cash | A payment that cannot be covered waits for a person; unpaid redemptions come first |
| The ledger | A `Fee` Transaction on the fund account from the bank's debit line, with the fee kind `Management` or `FundExpense` |
| Fee income | The management fee per fund in the read and in a section of the report; an expense in neither |
| The advisory fee | Still counts a unit |
| Script | One: five tables, columns on five tables, a catalog text |
| Problem code | `management_fee_rate_in_effect` |
| Permissions, Transaction types, events, ports, jobs, pages, seeds | None |

### What was read for this spec

Read on 2026-12-26, from the local copies in `laws/` (roadmap §11, S3, S4, S12, S13), and one guidance document that was fetched on that day and is in `laws/` now. The platform administers and the firm manages (roadmap P1): which fees and expenses a fund may be charged is the firm's governing document, and nothing below makes a rate or an amount of the platform one of them.

| What this spec does | What was read |
| --- | --- |
| The rate and each expense are settings and entries of the firm, and the platform sets none (R4, R7) | Financial Markets Conduct Act 2013, section 135(1)(f), in full: the governing document must provide for "the fees and expenses that can be paid out of scheme property to any manager, investment manager, administration manager, supervisor, or custodian, or the basis on which those fees and expenses are to be determined". The Financial Markets Authority's guidance "Managed fund fees and value for money", April 2021, to its page 5: it "does not prohibit or prescribe any fee structure, size, or type", and it expects "at least one formal, annual review involving the supervisor" of a scheme's fees |
| A fund pays its charges to the firm: the fee, and an expense as money paid back (R22, R25) | Sections 172 to 175 of the Act, in full. Section 172(1): a related party benefit is one "given out of scheme property" to a related party of the scheme, "but does not include fees or expenses that are paid or reimbursed to the manager in accordance with this Act or the governing document of the scheme". Section 173(1): a manager "must not enter into a transaction that provides for a related party benefit to be given", but for a consent of the supervisor or a certificate. Whether a payment of the platform is "in accordance with" a governing document is the firm's to know |
| A charge is taken off the value of a day before the price is worked out (R12, R19, R20) | International Organization of Securities Commissions, "Principles for the Valuation of Collective Investment Schemes", May 2013, appendix A, the guiding principles of 1999: a scheme is "valued on a per unit/share basis based on the CIS's asset value, net of allowable fees and expenses previously disclosed to investors, divided by the number of outstanding units/shares". Under principle 5: "Pricing errors can occur for a number of reasons. For example, incorrect accrual of CIS fees" |
| The fee is worked out on the platform's stored figure, and a value that a person states changes no fee (R13, R17, R20) | The same report, under principle 3: the operator "has a conflict of interest with regard to the CIS's valuations, particularly as its fees are calculated based on the CIS's assets under management. As a result, the CIS operator has an incentive to overvalue CIS assets to increase its fees" |
| The rows show the figure and the rate each amount came from (R16, R38) | The Financial Markets Authority's "Licensing Application Guide, Part B3", version 5, March 2024, page 27, the minimum standards for scheme administration: "Fees and scheme related expenses are reasonable, accurate and consistent with the governing document and information given to investors". Whether they are reasonable and consistent is the firm's; the platform shows how each was worked out |
| The words, and what MF11 will read (R3, R41) | Financial Markets Conduct Regulations 2014, Schedule 4. Clause 1(1): "manager's basic fee, in relation to a fund, means the fee or fees charged by the manager in respect of the fund". Clause 2(1): "fund charges means (a) management and administration charges: (b) performance-based fees"; management and administration charges are "fees and costs charged by any person in respect of the fund or an underlying fund that affect investors in proportion to their interest in the fund", without "performance-based fees or trading expenses". Clause 63(1) and (2), again: a fund update states the total fund charges "as a percentage of average net asset value, for the most recent scheme year", with the part that is the manager's basic fee and the balance |
| A fund's trade carries no fee of the firm, and no line here (§2) | Schedule 4 clause 2(1): a trading expense is "the actual costs of buying and selling investments, such as brokerage fees and spreads", and is not a fund charge |

Not read for this spec: section 136 of the Act on indemnities, beyond its subsection (1); the regulations on a certificate of a related party benefit (section 175(1)(b)) and regulation 100; the four principles and the annex of the guidance on fees (its pages 5 to 21), which are about whether a fee is good value; the KiwiSaver rules on an unreasonable fee, which do not apply to this plan (roadmap §7); the Goods and Services Tax Act 1985 for a management fee; the Income Tax Act 2007 on what a fund may deduct (MF8); any accounting standard on when an expense is recognised. No amendment made after the versions of the local copies was checked.

Nothing read gives a rate, a base, a divisor or a day on which a fee is paid. R13, R14 and R24 are the platform's choices, and a fund whose governing document says otherwise, a fee on the net asset value for example, cannot state it here.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty-nine were confirmed as recommended on 2026-12-26, with the acceptance. Points 1 and 2 are answers of the roadmap's §8, Q13 and Q14, confirmed with them.

1. **The fee is a dated rate on the `assets` of the day, divided by 365, kept to 8 decimals** (R4, R13, R14; roadmap Q13). Recommended: as the roadmap. The base is a field that the fund valuation already shows, and the fee of a day needs no figure of another day. It charges a little on money that is no longer the unit holders': a redemption that waits for its payment, and the charges that are accrued and not paid, which the fund still holds. Alternative: the net asset value of the day before the charges of that day, which takes those off and needs the liabilities of the day before the fee.
2. **The advisory fee still counts a unit** (R34; roadmap Q14). Recommended: as the roadmap. Alternative: the units of the firm's own fund are left out of the base, which is candidate MF21 and changes an accepted rule of the advisory fee.
3. **A charge is accrued for every calendar day** (R12; roadmap MF5 "Also decide"). Recommended: as the roadmap. A fund valuation exists for every day, and the advisory fee is by the calendar day too. Alternative: pricing days only, with a Monday that carries three days.
4. **The rate is a dated row of its own, and a fund needs no unit to have one** (R4, R5). Recommended: a table of rates. The fee rests on the fund valuation alone (roadmap: "Depends on: MF2"), and the pricing settings row is written as a whole, so a change of the fee would send the cut-off and the decimals again. Alternative: an eighth field on the pricing settings row, as MF4 added its three.
5. **A rate takes effect after the day it is written, has no starting value, and one person writes it** (R4, R5). Recommended: the rule of every dated setting of a fund and of the advisory fee schedule. Alternative A: a second person for a rate, as for an expense. Alternative B: a first rate that holds from the fund's start day, which would charge days that are already stored or would need them empty.
6. **The accrual is a part of the fund's day in the valuation run, with no job of its own** (R12; [fund-valuation.md](fund-valuation.md) §11 "Found while writing"; [fund-units.md](fund-units.md) R48). Recommended: as MF2 and MF3 asked: between the assets and the totals, in the database transaction of the day. Alternative: none seen; a job beside the run cannot put the fee into the price of its own day.
7. **An incomplete day is accrued on what was counted, marked, and not worked out again** (R17). Recommended: as the advisory fee does (advisory-fee-accrual R15). The fee is then never too high. Alternative: no fee for an incomplete day, which loses the fee of a whole fund for one missing price row.
8. **A stated value changes no fee** (R20). Recommended: the person states the net asset value after the charges, and the fee stays on the platform's own figure. The firm cannot raise its fee by stating a value. Alternative: the fee is worked out again on the stated figure, which changes a stored row.
9. **Two kinds of liability line: one for the management fee, one per expense** (R19; [fund-valuation.md](fund-valuation.md) R30). Recommended: a reader sees each expense by its name. The lines name no fund account. Alternative: one line for all the charges.
10. **What is payable is the running sum to the cent, less what was paid; a payment is the running sum to the cent less the payments before it** (R18, R23). Recommended: the cents of a month are not dropped, so the liability of a fund ends at exactly what the days of the running month add up to. The advisory fee rounds each charge by itself and drops the rest (advisory-fee-collection R4); there no price rests on the remainder. Alternative: the same as the advisory fee, with a remainder of less than a cent a month that stays in no figure.
11. **A fund expense is an amount for a period of days, spread evenly** (R7, R15; roadmap MF5 "What"). Recommended: as the roadmap. At most 366 days, in the base currency. Alternative: a rate on the assets for an expense too, which fits a custodian's fee and not an auditor's.
12. **An expense takes two TenantAdmins** (R9). Recommended: four eyes. An expense is an amount that a person types and that ends in the firm's own bank account, at the cost of every unit holder. An adjustment and a stated value take two for less. Alternative: one person, as for the rate.
13. **An expense starts after today, and an approved one is stopped, never changed** (R8, R10, R11). Recommended: nothing that a person writes today changes a day whose cut-off has passed (roadmap P3, P7). A cost that is known late is entered for the days to come, one day if need be. Alternative: an expense may start on a day that is not stored yet, which lets a person move a price that people have already dealt at.
14. **A fund pays its charges to the firm only; an expense is paid back to the firm** (R22, R25). Recommended: the firm pays the supervisor and the auditor itself, and the fund pays the firm. The platform then never pays a third party out of a fund, and no payee is typed for a payment. Alternative: the fund pays the supplier, with a payee on the expense that a second person approves; it is the first payment of the platform to an account of a stranger, and an item of its own.
15. **The firm bank account is a record per Tenant and currency, set by a SystemAdmin** (R22). Recommended: one account of the firm, as the client money accounts are set, shared by every fund of the firm. It is also the record that a later item needs to move the firm's fees out of the client money account (advisory-fee-roadmap, the fee sweep). Alternative A: an account number on each fund. Alternative B: the fee is paid into the client money account, as the advisory fee stays there, which puts the firm's income into the Customers' trust account on purpose.
16. **The management fee is paid by calendar month, by the run, with no person** (R24; roadmap Q13). Recommended: as the roadmap and as the advisory fee is billed. Alternative: a TenantAdmin asks for the payment of a month.
17. **An expense is paid when a TenantAdmin asks, up to what it has accrued** (R25). Recommended: a firm is paid back after it has paid, and the platform does not know when that was. One person: the amount took two, and the payee is fixed. Alternative: every expense is paid with the fee each month, which pays the firm an auditor's fee eleven months before the audit.
18. **The fund's entry follows the bank's debit line** (R28). Recommended: as a redemption settlement ([fund-dealing.md](fund-dealing.md) point 21): the fund account's cash moves when its bank account does, so its reconciliation has no item. The liability stands until then. Alternative: the entry is made when the payment is stored, with a timing item in the reconciliation.
19. **A payment that the fund's cash cannot cover waits for a person, and unpaid redemptions come first** (R26). Recommended: as a redemption settlement waits ([fund-dealing.md](fund-dealing.md) R25). A payment of a charge reserves cash only once it has a payment at the bank, so an unpaid fee never stops the fund from buying; an unpaid redemption does. Alternative: the platform tries again on every run.
20. **The Transaction is a `Fee`, with two new fee kinds** (R30). Recommended: the type that advisory-fee-collection R11 left for "a later standalone fee". A payment names its fund charge payment on the fee detail. Alternative: a `TransferOut`, as a redemption settlement, which says nothing about why the money left.
21. **No route changes or waives what has accrued** (§2, R16). Recommended: a row is never changed. The firm lowers the fee from a later day, and gives money back only by what MF7 adds. Alternative: a waiver of the payable of a fund, which changes the price of the day it is made on.
22. **The management fee is a part of fee income, and an expense is not** (R32, R33; roadmap MF5 "Changes"). Recommended: a list per fund in its own currency, two amounts in the reporting currency, and a last section of the report that is printed only for a firm with such a fee. Alternative: a report of its own for the charges of a fund, which MF11 partly is.
23. **To the performance read of a fund account a paid charge is no flow** (R30). Recommended: a cost of the account, as a trade fee. The return of a fund is MF11's, from its prices. Alternative: a flow out, which makes the read of a fund account a return before charges.
24. **The base currency account of a fund is not closed while the fund owes a charge or an expense still accrues** (R35). Recommended: otherwise a liability stays in a fund that can no longer pay it.
25. **No permission is added** (R1, R2). Recommended: `managed-funds.read` and `managed-funds.manage` carry it, and `tenants.manage` the firm bank account. Alternative: a permission of its own for approving an expense.
26. **No GST** (§2; roadmap §7). Recommended: as the roadmap leaves it out, and as the advisory fee has none (advisory-fee-collection R7).
27. **The words** (R3; roadmap Q24). Recommended: management fee, fund expense, fund charge, fund charge accrual, fund charge payment, firm bank account. "Fund expense" is the Act's word (section 135(1)(f)); the roadmap said "other costs". Alternative: "fund cost", which is near the *cost* of a holding.
28. **No page and no seed** (§9). Recommended: as MF1 to MF4. MF6 adds them.
29. **One spec for MF5.** Recommended: one. The fee and the expenses share the accrual row, the liability and the payment. Alternative: the expenses in a spec of their own after this one.

Seven glossary terms are new, in [glossary.md](../glossary.md): **Management fee**, **Management fee rate**, **Fund expense**, **Fund charge**, **Fund charge accrual**, **Fund charge payment** and **Firm bank account**.

### Found while writing

- **The platform had no bank account of the firm.** The advisory fee and the trade fees stay in the client money account until the firm moves them by hand (advisory-fee-collection R31). A fund cannot pay its fee there: the trust account holds Customers' money. Point 15.
- **The roadmap's example of §5.1 holds from this slice on.** Its fee of day 1, 1,008,000 × 1% ÷ 365, is 27.61643836 here, and 27.62 in the line. Before this slice the price of that day had no fee inside ([fund-units.md](fund-units.md) §11).
- **A fee on the assets is also a fee on what the fund holds for others.** The money of a redemption that waits for cash, and a charge that is not paid yet, are in the `assets`. With a rate of 1% a year, a redemption of 100,000.00 that waits a week costs those who stay 19.18. Point 1 names it.
- **A paid charge is seen one day at a time.** The `Fee` Transaction is booked on the day the bank paid, and the fund valuation of that day is the first that counts it. On the days between the end of a month and the payment, the month is still payable. The net asset value does not see the difference (§1.1, 04-01 and 04-02).
- **A fund that waits accrues late and loses nothing.** While a price is held the fund has no stored day and no accrual. When a person settles the price the days are stored, each with its charges. A month is paid only when its last day is stored, so a price held over a month end holds the fee of that month too.
- **A large expense on one day can hold the price.** An expense of one day moves the price by its whole amount, and the move limit of the fund checks it as any move ([fund-units.md](fund-units.md) R23). A TenantAdmin releases it with a reason.
- **An approved expense accrues in a fund that holds nothing.** The net asset value then falls below 0 and the price is held for `NoValue`. R35 keeps the fund's account open until the expense is stopped and paid.
- **A rate that is written late in the UTC day has little notice.** A row written at 23:50 takes effect ten minutes later. The platform asks for "after today" and no more; how long before a change the unit holders are told is the firm's, in its documents.
- **[fund-dealing.md](fund-dealing.md) R25 checks the cash of a redemption settlement against the redemption settlements that have an open payment.** A fund charge payment with an open payment holds cash too, so the check takes it off (R26). Without it the fund could promise the same cash twice.
- **A fund valuation line had to name a fund account.** The fee is owed by the fund, in its base currency, and a fund may have accounts in other currencies only. Such a fund is charged and cannot pay: its payment is `PaymentFailed` with `NoBankAccount` until it has an account and a bank account in its base currency.
- **A payment to the firm bank account has no second line.** A dealing settlement ends when both bank accounts have their line. The firm's own account is not read, so a fund charge payment ends at the debit line, as a withdrawal does.
- **Two fees on the same money.** A Customer who holds units pays the management fee in the price and the advisory fee on the units. The roadmap chose it (Q14) and the Fee Income Report prints a sentence about it. The disclosure of a firm states its fees in words of its own.
- **The firm is paid a fee that it works out itself, on a value it works out itself.** The platform's answer is in three rules: the base is a stored figure that no person can write (R13), a stated value changes no fee (R20), and every row shows its base and its rate (R16). The supervisor of a real fund reads the same figures; a login for the supervisor is candidate MF20.
- **The compliance role counts its permissions.** [compliance-role.md](compliance-role.md) R9 says twenty. Still twenty: the reads of this slice take `managed-funds.read`.
- **The Fee Income Report gets its new part at the end.** Its section 7, "What to know about these figures", is named in its header, so the management fee is section 8 and section 7 keeps its number.

### Found while building

- **`pay` had no answer for a side with no account.** R26 names the refusals for the status and for the cash. A payment that failed with `NoBankAccount` and is paid again before the account exists is refused too, and stays as it is. R26 now has the three messages.
- **A fee amount with no value had no sentence.** R33 did not say what the report prints when a management fee could not be converted. Section 7 names it as it names the amounts of the advisory fee, and points to section 8 (R33, [fee-income-report.md](fee-income-report.md) R40).
- **A run can store a payment for a fund with no day to value.** Such a payment is in `fundChargePayments`, and the fund is not in `fundsProcessed` for it. It is there when the step failed, as R24 says.
- **What an expense can be paid is not what is payable on its line.** The line has the value of R18 on its own day, where a payment counts once it is `Paid`. `payableAmount` of an expense takes off every payment of it, also one that is waiting, because that is what a request to pay would store (R23, R25).
- **A write on a Closed fund is refused before anything else about it**, also a request to pay.
- **A day that is not valued yet at the close can still accrue a charge.** R35 reads the accruals that are stored. A fund that is closed before the run has valued its last days with assets, or the last day of an expense, accrues those days in the next run (R12), and nothing can pay them, because the fund is Closed. The amounts are those of the days between the last run and the close. A firm that waits until the run has valued those days, and pays what they accrued, leaves none. No rule was added for it.

### Found at acceptance

- **`averageBase` has 4 decimals.** §8.1 printed it with 2. R23 and §6 say 4, so the figure of March is 1,095,279.0323.
- **A fund whose payment step fails is not counted twice.** `ValuationRun` holds that the failed and the waiting funds together are not more than the processed ones. A fund that waits at a day and whose payment step then fails is counted as processed and failed only (R24).
- **Fee income read rates for the currencies of Customers' accounts only.** The amounts of a fund in another base currency would have had no value, always. The read takes the base currencies of the funds too, and the report their decimal places (R32).
- **The two new amounts belong to the firm.** The `amounts` of fee income and those of an entry of `byAdviser` and `byCustomer` had one shape. Only the first gets the two fields (R32).
- **`Transaction.PostAdvisoryFee` took the id of an Account.** To refuse a fund account (R30) it has to see whose Account it is, so it takes the Account.

Still open, not this slice:

- The pages, the BFF allow-lists and the seeds (MF6)
- A payment of the firm into a fund has a spec: [fund-pricing-errors.md](fund-pricing-errors.md) (accepted 2026-12-27, landed 2026-12-27). A correction of an expense that accrued too much has none
- How much of a charge is a deduction of the fund (MF8)
- The fund charges of a fund update as a percentage of the average net asset value (MF11)
- A payment from a fund to a supplier, and an expense in another currency
- GST on a fund charge
- Moving the firm's advisory fees and trade fees from the client money account to the firm bank account (advisory-fee-roadmap)
- A fee base other than the assets, for a fund whose governing document says so
- Interest accrued on a fund's cash ([fund-valuation.md](fund-valuation.md) R9)

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-26). The rows marked "with the code" changed when it landed.

| Doc | Change |
| --- | --- |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | §9 row 5: accepted. MF5: its spec and what it decided. §8: Q13 and Q14 are written as rules. MF6, MF7, MF8 and MF11: what R41 leaves to them. §1.1: the row of the advisory fee and the row of who owns an Account, as far as they name the fee. §11: what was read |
| [fund-valuation.md](fund-valuation.md) | R9: the row of the accruals, a management fee and an expense are lines now. R13, R19, R26, R30 and §8.1: the two kinds of liability line, and a line that names no fund account. R17: the charges of the day in the day's database transaction. R22: the payment step and one count more. §5, §6: the kinds, `AssetsOf`, the nullable `AccountId`. History row |
| [fund-units.md](fund-units.md) | R20 to R23: the net asset value that a price divides is after the fund charges. R30: a stated value is after the charges and changes no accrual. R34, R37: the payment step in step 2 and the count. R48: answered here. History row |
| [fund-dealing.md](fund-dealing.md) | R25: the check of a redemption settlement also takes off the fund charge payments that have an open payment. R32: the two kinds beside `RedemptionsPayable`. R36: the two refusals more of the close of the base currency account. R39: a note that "Fees deducted: None" stays true, since no fee is charged to one holder. R46: answered here. History row |
| [managed-funds.md](managed-funds.md) | R2: who writes a rate and who approves an expense. R8 and §8.1: `managementFee` and `openFundChargePayments` on the fund item. R14: the close of the base currency account. R21: the entry `Fee`, written by a fund charge payment. R24: a fee out of a fund has its spec. R31: money leaves a fund for the firm by a fund charge payment. R32: the reserved cash of a fund bank account's run. R35: the row of fee income. "Still open". History row |
| [valuation-run.md](valuation-run.md) | R13, R22: the charges inside the fund's day, the payment step, one count more. R14: a failed payment step fails the job. §6.1: the column. History row |
| [withdrawals.md](withdrawals.md) | R31, R32, R33: the outgoing payment kind `FundCharge`, sent by the same step. R35, R36: the reserved cash of a fund account counts a fund charge payment with an open payment; the `Fee` of a fund charge releases its own reservation. History row |
| [deposit-matching.md](deposit-matching.md), [trade-settlement.md](trade-settlement.md), [bank-returns.md](bank-returns.md) | The debit line of a fund charge payment in the order of the checks; the match method `FundCharge`; `PaymentMismatch` is also its reason; a return of it. History rows |
| [bank-reconciliation.md](bank-reconciliation.md) | R10: a leg with the source `FundChargePayment`. R14: the reserved cash of a fund. History row |
| [advisory-fee-accrual.md](advisory-fee-accrual.md) | R4: the management fee has a spec. R13: the base still counts a unit of the firm's own fund (roadmap Q14). No rule changes. History row |
| [advisory-fee-collection.md](advisory-fee-collection.md), [trade-fees.md](trade-fees.md) | R10, R11, R14 and R18: the type `Fee` is used by a fund charge too, with the fee kinds `Management` and `FundExpense` on a fund account; `Advisory` stays on an Account of a Customer; a fee detail may name a fund charge payment. History rows |
| [fee-income-report.md](fee-income-report.md) | R2: fee income has a part for the managed funds. R11, R18, R19: the two amounts, the two counts and `managedFunds`. R22: the function text. R29, R31, R33, R34, R40: the check of a row, the status, the sentences, the third heading of section 1 and the two sentences of section 7. Two new rules for the part and for section 8. History row |
| [client-money-accounts.md](client-money-accounts.md) | R5: an account number is unique among the active firm bank accounts too. A note: the firm bank account is not a client money account. History row |
| [transaction-source.md](transaction-source.md), [posting.md](posting.md), [custody-modes.md](custody-modes.md), [outside-date-booking.md](outside-date-booking.md) | The source kind `FundChargePayment`, not reversed by hand; `Transaction.PostFundCharge`, built without the manual entry matrix; the `Fee` of a fund charge takes the booking time of a payout. History rows |
| [account-performance.md](account-performance.md) | R7: a `Fee` leg of kind `Management` or `FundExpense` has the effect `None`. History row |
| [period-close.md](period-close.md), [account-monitoring.md](account-monitoring.md) | A note each: no new bound, and no rule reads a fund charge (R42). History rows |
| [compliance-role.md](compliance-role.md) | R12: the reads of this slice are among what `managed-funds.read` opens. No permission is added. History row |
| [advisory-fee-roadmap.md](../roadmaps/advisory-fee-roadmap.md) | The row of the fee sweep: the firm bank account exists (R22); the sweep itself is still not planned |
| [future-plans.md](../future-plans.md) | §15: the spec of MF5 |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md), the portal specs, [rich-demo-seed.md](rich-demo-seed.md), [simulator.md](simulator.md) | None. MF6 |
| [api-design.md](../api-design.md) | §4.2: the problem code. §6: the routes on the row "Managed funds"; a row "Firm bank accounts"; the items of R40; the read of fee income. Change log |
| [domain-model.md](../domain-model.md) | A new section: the rate, the expense, the accrual, the payment, the firm bank account and their enums. The sections of MF2: the line kinds and the line. §8.6, §8.9: the fee kinds, the source kind, the payment kind and the match method. The section of the valuation run: the count. Change log |
| [database-design.md](../database-design.md) | The script. A new section for the five tables; the columns on the five tables that exist. Change log |
| [glossary.md](../glossary.md) | The seven terms: accepted. "Fee kind", "Fee detail", "Fee income", "Fee income report", "Reserved cash", "Outgoing payment", "Net asset value", "Fund valuation", "Advisory fee" and "Client money account": a pointer each |
| [function-plan.md](../function-plan.md) | §7: the row "A managed fund of the firm". With the code: §3, what is built |
| [features/README.md](README.md), [README.md](../README.md) | Status: MF5 accepted. "Current work" of the README names this spec |
| `laws/INDEX.md` | Done with this spec: what was read of the Act, the Regulations, the principles and the licensing guide, and the guidance on fees that is now held |

---

## 13. Where the code and its tests are

Functional tests are in `tests/Application.FunctionalTests/ManagedFunds/`, on the shared `FundChargeWorld` with `FundChargeDb` (in `FundChargeWorld.cs`) and `FundChargeHttp`, unless a folder is named. The Application code is in `src/Application/ManagedFunds/Charges/` and the Domain code in `src/Domain/ManagedFunds/` unless a path is given.

| Part | Code | Tests |
| --- | --- | --- |
| The script and the mapping (§6) | `database/schema/0108_fund_charges.sql`; `src/Infrastructure/Data/Configurations/` | integration `AppliedSchema/FundChargesSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs` |
| The fee and the expense of a day, what is payable, the amount of a payment, the billing date (R7, R14, R18, R23, R24) | `FundChargeRules.cs` | unit `ManagedFunds/FundChargeRulesTests.cs` |
| The rate and the expense (R4 to R11) | `ManagementFeeRate.cs`, `FundExpense.cs` | unit `ManagedFunds/ManagementFeeRateTests.cs`, `FundExpenseTests.cs` |
| Their routes and reads (R1, R5, R8 to R10, R36, R37) | `ManagementFeeRateCommands.cs`, `FundExpenseCommands.cs` and their queries | functional `ManagementFeeRateRouteTests.cs`, `FundExpenseRouteTests.cs` |
| The firm bank account (R22) | `src/Domain/Entities/FirmBankAccount.cs`; `src/Application/FirmBankAccounts/`; `src/Application/ClientMoneyAccounts/ClientMoneyAccountRules.cs` | functional `FirmBankAccounts/FirmBankAccountsTests.cs`; unit `Entities/FirmBankAccountTests.cs` |
| The two kinds of line and `AssetsOf` (R13, R19) | `FundValuation.cs`, `FundValuationLineKind.cs` | unit `ManagedFunds/FundValuationTests.cs` |
| The accrual row (R12, R14 to R17) | `FundChargeAccrual.cs` | unit `ManagedFunds/FundChargeAccrualTests.cs` |
| The accrual inside the fund's day and its read (R12 to R21, R38, R40) | `AccrueFundCharges.cs`, `FundChargeAccrualQueries.cs`; `src/Application/ManagedFunds/Valuations/` | functional `FundChargeAccrualTests.cs` (the days of §1.1) |
| The payment, its status changes and its Transaction (R23, R26 to R30) | `FundChargePayment.cs`; `src/Domain/Entities/Transaction.cs`, `TransactionFeeDetail.cs`, `OutgoingPayment.cs`, `BankStatementLine.cs` | unit `ManagedFunds/FundChargePaymentTests.cs`, `FundChargeMoneyTests.cs`, `Entities/TransactionFundChargeTests.cs` |
| The payment step, the request to pay an expense, `pay`, the reserved cash and the reads (R23 to R26, R39) | `PayManagementFees.cs`, `FundChargePayments.cs`, `PayFundExpense.cs`, `PayFundChargePayment.cs`, `FundChargePaymentQueries.cs`; `src/Application/Valuations/Runs/RunValuations.cs`; `src/Application/ManagedFunds/Dealing/DealingReservations.cs`, `DealingSettlementPayments.cs` | functional `FundChargePaymentTests.cs`; unit `Valuations/ValuationRunTests.cs` |
| Sending, the lines of the bank and the items that name a payment (R27 to R30, R40) | `src/Application/BankFeed/BankFundCharges.cs`, `SendBankPayments.cs`, `ProcessStatementLines.cs`; `src/Application/StatementLines/`; `src/Application/Transactions/TransactionLegReader.cs` | functional `FundChargeBankLineTests.cs` |
| The reconciliation (R31), the advisory fee on a unit (R34) | `src/Application/BankReconciliations/ReconcileClientMoneyAccount.cs` | functional `FundChargeBankLineTests.cs`, `CountedOnceTests.cs` |
| What a charge stops (R35) | `src/Application/Accounts/Commands/CloseAccount/CloseAccount.cs` | functional `FundChargeRefusalTests.cs` |
| Fee income and its report (R32, R33) | `src/Application/Fees/Income/ManagementFeeIncome.cs`, `FeeIncome.cs`; `src/Application/Valuations/FoldedDays.cs`; `src/Application/Reports/FeeIncome/` | functional `Fees/FeeIncomeManagedFundsTests.cs`; unit `Reports/FeeIncome/FeeIncomeReportManagedFundsTests.cs` |

---

## 14. History

| Date | Change |
| --- | --- |
| 2026-12-26 | Written, for review. Twenty-nine points wait for confirmation |
| 2026-12-26 | Accepted. The twenty-nine points of §11 confirmed as recommended, Q13 and Q14 of the roadmap among them; the docs of §12 changed. "Found at acceptance" added to §11: the decimals of `averageBase` in §8.1, the counts of a run in R24, and what R32 says of the rates and the `amounts` |
| 2026-12-26 | Landed. "Found while building" added to §11. R26, R33 and §8.2 say what was built. §10 says what is tested and §13 where; the test plan and the suggested commits they held are gone |
| 2026-12-27 | [adviser-portal-fund-charges.md](../adviser-portal/adviser-portal-fund-charges.md), [back-office-managed-funds.md](../backoffice/back-office-managed-funds.md) accepted: §9, the pages. No rule changed. Accepted, landed 2026-12-27 |
| 2026-12-27 | [fund-pricing-errors.md](fund-pricing-errors.md) accepted: R16, R41, the excess of a management fee is given back by the firm. R26, the reserved cash counts a `Compensation` settlement. R35, one refusal more. Accepted, landed 2026-12-27 |
| 2026-12-27 | [fund-income.md](fund-income.md) accepted: R41, an accrual row is a deduction of the fund in full on its day. Accepted 2026-12-27, landed 2026-12-28 |
| 2026-12-28 | [fund-tax.md](fund-tax.md) accepted: R26, the reserved cash of the tax. R35, one refusal more. R41, answered. No accrual changes. Accepted 2026-12-28, landed 2026-12-28 |
| 2026-12-29 | [fund-update.md](fund-update.md) accepted: R3, R41, the accrual rows as the fund charges of a fund update. No accrual changes. Accepted 2026-12-29, landed 2026-12-29 |
