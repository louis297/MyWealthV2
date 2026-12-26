---
title: Advisory fee collection
status: accepted
language: en
owner: ""
created: 2026-12-02
last_updated: 2026-12-26
related:
  - ../roadmaps/advisory-fee-roadmap.md
  - ../future-plans.md
  - advisory-fee-accrual.md
  - advisory-fee-at-closure.md
  - fee-income-report.md
  - trade-fees.md
  - interest-run.md
  - posting.md
  - transaction-source.md
  - custody-modes.md
  - withdrawals.md
  - orders.md
  - internal-transfers.md
  - fx-conversions.md
  - adjustments.md
  - adjustment-review.md
  - deposit-matching.md
  - bank-returns.md
  - portfolios.md
  - rebalances.md
  - account-closure.md
  - accounts.md
  - bank-reconciliation.md
  - trade-settlement.md
  - client-money-accounts.md
  - reports.md
  - outside-date-booking.md
  - period-close.md
  - tax-year-events.md
  - income-summary.md
  - valuation-run.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adr/0020-account-custody-mode.md
  - ../adr/0021-outside-parties-behind-ports.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../architecture.md
  - ../glossary.md
  - transaction-create-routes.md
  - managed-funds.md
  - fund-charges.md
---

# Advisory fee collection

Step 2 of [advisory-fee-roadmap.md](../roadmaps/advisory-fee-roadmap.md) §8. It covers roadmap item **AF2** and writes the decisions **D5** to **D9** as rules. It answers the open questions **Q1** (the billing period), **Q3** (GST), **Q4** (a minimum fee), **Q5** (waiving), **Q9** (an unpaid fee on an assigned account) and **Q10** (unsettled cash). It builds on [advisory-fee-accrual.md](advisory-fee-accrual.md) (AF1), which stores what each day earned and posts nothing. The fee at an account closure is roadmap item AF3, and every page is AF4.

After each **billing period** (a calendar month, UTC) the advisory fee run turns the accruals of an Account into one **advisory fee charge**: the amount the Account owes for those days. Every run then collects what is owed from the Account's cash, as far as the cash that is not reserved allows, as a Transaction of the new type `Fee`. What it cannot take is the Account's **unpaid advisory fee**. The unpaid fee is not in the ledger. It is taken off available cash, so a person cannot spend or withdraw cash that is owed to the firm. A TenantAdmin may waive it with a note.

New: tables `AdvisoryFeeCharges`, and columns on `AdvisoryFeeAccruals`, `AdvisoryFeeRuns` and `TransactionFeeDetails`, in script `0071_advisory_fee_collection.sql`; `TransactionType` `Fee` (18); fee kind `Advisory` (1); source kind `AdvisoryFeeRun` (12); reconciliation item kind `AdvisoryFees` (22); permission `advisory-fee-charges.waive`; routes `GET /accounts/{accountId}/advisory-fee-charges`, `GET /accounts/{accountId}/advisory-fee-charges/{id}` and `POST /accounts/{accountId}/advisory-fee-charges/{id}/waive`; `unpaidAdvisoryFee` on the account item and on the cash balance; the filter `hasUnpaidAdvisoryFee` on `GET /accounts`. It changes the definition of available cash for every Custodial account. No new job, queue, port, setting, problem code, domain event or simulator change. No portal page.

**Status is `accepted` (2026-12-02), landed 2026-12-02.** It is a build contract. The twenty points of §11 were confirmed as recommended on 2026-12-02.

Notes from landing:

- §5: `AdvisoryFeeCharge` is in `src/Domain/Entities` and `BillingPeriod` in `src/Domain/AdvisoryFees`. `AdvisoryFeeAccrual.MarkBilled` takes the charge, after the charge is saved. `Transaction.PostAdvisoryFee` builds the detail with `TransactionFeeDetail.CreateAdvisory`, and a fee detail's copy keeps its charge. `AvailableCash.Of`, `Allows`, `Withdrawable` and `AllowsLeaving` take the unpaid fee as a required parameter, and `AvailableCash.Collectable` is R8. `AdvisoryFeeRun.Complete` takes the two counts after the time.
- §7: the bill and collect steps are private steps of `AccountAdvisoryFee`, which runs them after the accrual also when no day is accrued. `AccruedDays` gains `ChargesCreated` and `CollectionsPosted`, and `RunAdvisoryFees` sums them for every account. `WaiveAdvisoryFeeCharge`, `GetAdvisoryFeeCharges` and `GetAdvisoryFeeChargeById` are in `src/Application/AdvisoryFees/Charges`; the reads find the Account with `ValuationAccounts.FindAsync`. `AccountCash.UnpaidAdvisoryFeeAsync` reads the unpaid fee of one Account and of a page.
- R17, R18: `AvailableCashGuard.EnsureAsync` takes the change the write made to the cash of the Account and refuses nothing when it did not lower it. The FX quote now runs the available cash guard as well as the withdrawable one. `PostOrderFills` and `BankRecalls` pass an unpaid fee of 0.
- R14: `POST /transactions` answers a `Fee` from its validator with the message of the matrix.
- R20: `PlaceRebalanceWave` needed no change: a plan with no buy places no buy wave, so its check is not reached with available cash at or below 0.
- R26, R27, R28: the filters `unpaid`, `billed` and `hasUnpaidAdvisoryFee` are read as text and checked to be `true` or `false`, so another value is a 400 at that field. `accruedAdvisoryFee` leaves out the rows up to the latest completed closure (R6).
- §10: the domain cases are in `Domain.UnitTests/AdvisoryFees` (`AdvisoryFeeChargeTests`, `BillingPeriodTests`, `AdvisoryFeeRunTests`), `Ledger/PostAdvisoryFeeTests` and `Custody/AvailableCashTests`. The functional cases are in `Application.FunctionalTests/AdvisoryFees` (`AdvisoryFeeBillingTests`, `AdvisoryFeeCollectionTests`, `UnpaidAdvisoryFeeCashTests`, `WaiveAdvisoryFeeChargeTests`, `GetAdvisoryFeeChargesTests`, `AdvisoryFeeTransactionTests`), `Rebalances/UnpaidAdvisoryFeeRebalanceTests`, `AccountClosures/UnpaidAdvisoryFeeClosureTests`, `BankReconciliations/AdvisoryFeeReconciliationTests` and `Reports/CustomerTransactions/GenerateCustomerTransactionsTests`. The world `CollectionWorld` moves the days of §1.1 back six years to 2021 (313 weeks), so each keeps its weekday and every month its length; accounts in USD use the same figures. The schema cases are `AppliedSchema/AdvisoryFeeChargesSchemaTests` and the tenant composite keys; the schema tests that pinned the old upper bounds of the type, source kind and item kind checks now pin the next value. Two AF1 tests follow this spec: the worked example of advisory-fee-accrual bills January, and the accrual reads count only the rows not billed and list `chargeId`.
- Not tested as their own case: the recall of a receipt against reserved cash alone (R18b; `BankRecalls` passes an unpaid fee of 0), a dividend and an interest posting on an Account that owes a fee (they never call the guard), and the `Fee` leg in the interest day balance (R32; it is read like any cash leg).

---

## 1. Summary

```mermaid
sequenceDiagram
  participant Job as worker: advisory-fee-run (13:30 UTC)
  participant DB as MyWealthDbV2
  participant P as A person (Adviser, Customer)
  participant API as webapi
  loop every Open Custodial account that is not closing, under the Account lock
    Job->>DB: accrue through the last final day (AF1)
    opt a calendar month is accrued in full
      Job->>DB: AdvisoryFeeCharges: the sum of the month's accruals, rounded
    end
    opt a charge is unpaid and cash is not reserved
      Job->>DB: Transaction Fee (one Fee cash leg, kind Advisory), the charge's collected amount
    end
  end
  P->>API: POST /withdrawals, POST /orders (buy), a transfer, a conversion
  API->>DB: available cash = cash − reserved cash − unpaid advisory fee
  API-->>P: 400 when the write would leave available cash below 0
```

| | After AF1 | After this slice |
| --- | --- | --- |
| The accruals of a month | Stored; nothing collects them | Billed as one charge per Account once the month is accrued in full |
| The fee in the ledger | Not there | A `Fee` Transaction with one `Fee` cash leg of fee kind `Advisory`, from source `AdvisoryFeeRun` |
| Cash is short | — | The run takes what is not reserved. The rest is the unpaid advisory fee, and every later run tries again |
| What an unpaid fee does | — | It is taken off available cash, which may then be below 0. No person can lower the cash; cash coming in is never refused |
| An assigned account with an unpaid fee | — | The next rebalance an Adviser starts sells enough to pay it. Nothing sells by itself |
| Giving a fee up | — | A TenantAdmin waives the unpaid part of a charge, with a note. No Transaction |
| The firm's money in the trust account | `TradeFees` | Also `AdvisoryFees`, a known difference of the bank reconciliation |
| GST | Rates and accruals are amounts before GST | Unchanged: no GST is worked out or added in this slice (R7) |

The rule that distinguishes this slice: what an Account owes is written once, as a charge, before any cash is looked at. Collecting is a separate step that can run many times. So a short balance changes when the fee is paid, never how much it is.

### 1.1 Worked example

One Tenant. Its schedule for NZD is 1.00 % from 0 and 0.75 % from 500,000, in effect from Thursday 1 April 2027. All accounts are Custodial and in NZD unless said. All days are UTC days. The daily job runs at 13:30 UTC through the last final day. The figures of this section are the tests of §10.

**Account A: cash is short, then a deposit.** A holds 799,600.00 of securities at a price that does not move, and 400.00 of cash.

| Days | Count | Stored total | Accrual of each day | Sum |
| --- | --- | --- | --- | --- |
| Thu 1 – Fri 30 Apr | 30 | 800,000.00 | 19.86301370 | 595.89041100 |
| Sat 1 May | 1 | 800,000.00 | 19.86301370 | 19.86301370 |
| Sun 2 – Tue 4 May | 3 | 799,600.00 | 19.85479452 | 59.56438356 |
| Wed 5 May | 1 | 800,600.00 | 19.87534247 | 19.87534247 |
| Thu 6 – Mon 31 May | 26 | 800,404.11 | 19.87131733 | 516.65425058 |

| When | What happens | Cash | Unpaid | Available cash |
| --- | --- | --- | --- | --- |
| Sun 2 May 13:30, run through Fri 30 Apr | April is accrued in full. Charge A1: 30 days, accrued 595.89041100, amount **595.89**. Not reserved: 400.00. A `Fee` Transaction of −400.00 | 0.00 | 195.89 | −195.89 |
| Mon 3 May | A withdrawal of 50.00 is requested → 400 `errors.Amount`. A buy order → 400 `errors.Quantity`. A sell order is accepted | 0.00 | 195.89 | −195.89 |
| Mon 3 and Tue 4 May, 13:30 | The runs find 195.89 unpaid and no cash. Nothing is posted | 0.00 | 195.89 | −195.89 |
| Wed 5 May 15:00 | A deposit of 1,000.00 is matched, after the run of that day. It is not refused | 1,000.00 | 195.89 | 804.11 |
| Thu 6 May 13:30, run through Tue 4 May | Nothing to bill. A second `Fee` Transaction of −195.89 for charge A1 | 804.11 | 0.00 | 804.11 |
| Wed 2 Jun 13:30, run through Mon 31 May | May is accrued in full. Charge A2: 31 days, accrued 615.95699031, amount **615.96**, average value 800,319.5761. A `Fee` Transaction of −615.96 | 188.15 | 0.00 | 188.15 |

**Account B: a withdrawal is reserved, and a waiver.** B is worth 200,000.00 every day of April, of which 1,000.00 is cash. Each day accrues 5.47945205; April is 164.38356150. On Friday 30 April a withdrawal of 900.00 was requested.

| When | What happens | Cash | Reserved | Unpaid | Available cash |
| --- | --- | --- | --- | --- | --- |
| Sun 2 May 13:30 | Charge B1: **164.38**. Not reserved: 1,000.00 − 900.00 = 100.00. A `Fee` Transaction of −100.00 | 900.00 | 900.00 | 64.38 | −64.38 |
| Mon 3 May | The payout of the withdrawal is posted. It is not refused: the 900.00 was reserved | 0.00 | 0.00 | 64.38 | −64.38 |
| Tue 4 May | A TenantAdmin waives the unpaid part of B1 with the note `Hardship, agreed with the client`. No Transaction | 0.00 | 0.00 | 0.00 | 0.00 |

**Account C: two months in one charge.** C is worth 100,000.00 every day, of which 5,000.00 is cash. Each day accrues 2.73972603. The valuation run fails for C on the day of Friday 30 April and does not get past it until Wednesday 9 June, so C is `valuedThrough` Thursday 29 April all that time.

| When | What happens |
| --- | --- |
| Sun 2 May to Tue 8 Jun, 13:30 | C is accrued through 29 April and no further. April is not accrued in full, so nothing is billed and nothing is collected |
| Wed 9 Jun 13:30, run through Mon 7 Jun | The valuation run of 13:00 has stored 30 April to 7 June. The run accrues those days. April and May are now accrued in full: one charge C1 for 1 April to 31 May, 61 days, accrued 167.12328783, amount **167.12**, and one `Fee` Transaction of −167.12. The seven rows of June stay accrued: `accruedAdvisoryFee` is 19.17808221 |

**Account D: an amount that rounds to nothing.** D holds 1.00 of cash and nothing else. Each day accrues 0.00002740. April is 0.00082200, which rounds to 0.00: no charge, and the rows stay. On 2 June the 61 rows of April and May are 0.00167140: still no charge. The rows are billed in the month their sum first rounds to 0.01.

**Account E: no schedule.** E is in USD and the Tenant has no USD schedule. Nothing is accrued, billed or collected.

**Account F: an assigned account.** F holds 100,000.00 of securities and no cash, and follows a portfolio with a cash residual of 2 %. April is 30 × 2.73972603 = 82.19178090.

| When | What happens |
| --- | --- |
| Sun 2 May 13:30 | Charge F1: **82.19**. No cash: nothing is posted. Unpaid 82.19, available cash −82.19 |
| Mon 3 May | The Adviser starts a rebalance. The plan values the account at −82.19 + 100,000.00 = 99,917.81, wants 97,919.45 in securities, and so sells about 2,080.55 |
| Tue 4 May 21:00 | The sell fills are posted, after the run of that day. Their cash settles two business days later |
| Wed 5 May 13:30 | The run takes 82.19 from the proceeds, settled or not. About 1,998.36 of cash is left: 2 % of 99,917.81 |

The run of Sunday 2 May, for this Tenant: it accrues Friday 30 April for A, B, D and F (4 rows, 28.08221918), creates 3 charges (A1, B1, F1: 842.46) and posts 2 Transactions (500.00).

What the example shows:

- **The amount is fixed before the cash is looked at** (R4, R9). A1 is 595.89 whether A has 400.00 or 4,000.00.
- **A collection does not change available cash** (R16). It lowers the cash and the unpaid fee by the same amount. The charge did: on 2 May the available cash of A fell from 400.00 to −195.89.
- **Reserved cash is not taken** (R8). B's withdrawal was asked for first, and it is paid in full.
- **Cash coming in is never refused** (R18). The deposit of 5 May is booked although available cash is below 0.
- **The next run collects, not the next month** (R9). A pays the rest of April on 6 May, a day after the deposit.
- **A fee that was collected lowers the base of the days after it** (advisory-fee-accrual R13). From 2 May the stored total of A is 400.00 lower.
- **A month waits until it is accrued in full** (R3). C is billed for April only when 30 April is accrued, and then for both months at once.
- **Rounding is per charge** (R4). A1 leaves 0.00041100 behind and A2 takes 0.00300969 more than was accrued. Nothing is carried forward.
- **A rebalance pays the fee of an assigned account** (R20), because the plan starts from available cash.

---

## 2. Scope

**In**

- Domain: `AdvisoryFeeCharge`; `TransactionType.Fee`; `FeeKind.Advisory`; `TransactionSourceKind.AdvisoryFeeRun`; `Transaction.PostAdvisoryFee`; `AdvisoryFeeAccrual.MarkBilled`; `AdvisoryFeeRun` gains two counts; `AvailableCash` takes the unpaid fee; `CustodyRules` refuses a hand `Fee`; `ReconciliationItemKind.AdvisoryFees`
- Application: `AccountAdvisoryFee` gains the bill step and the collect step; `AccountCash` reads the unpaid fee; `AvailableCashGuard` and the checks of R17; the closure refusal (R21); `WaiveAdvisoryFeeCharge`; the charge queries; the account, accrual, run and Transaction reads; the rebalance planner's cash; the bank reconciliation's sums; the Customer Transactions Report
- Infrastructure: EF mappings
- Script: `database/schema/0071_advisory_fee_collection.sql`
- Security: one permission (R1)
- HTTP (`webapi`): the routes of §8
- Tests listed in §10

**Out**

- The fee at an account closure: collecting the accrued and the unpaid fee before the payout, and waiving what cannot be collected (roadmap AF3). It is [advisory-fee-at-closure.md](advisory-fee-at-closure.md), which replaces the refusal of R21
- Every page (roadmap AF4). The Adviser Portal pages are [adviser-portal-advisory-fees.md](../adviser-portal/adviser-portal-advisory-fees.md)
- GST on the fee: a rate, a Tenant setting, a GST amount on a charge or a Transaction, taxable supply information for the Customer (R7; roadmap Q3). It becomes an item of its own
- A minimum fee per period or per year (roadmap Q4)
- The fee sweep: paying the firm's money out of the trust account (roadmap §6). The fees stay there as `AdvisoryFees` (R31)
- Selling holdings to pay an unpaid fee, a rebalance that starts by itself, a minimum cash rule (roadmap §6)
- Telling a Customer or an Adviser that a fee is unpaid (an email, a notification)
- Interest on an unpaid fee
- Waiving part of the unpaid amount of a charge, waiving an accrual before it is billed, and undoing a waiver
- Reversing a `Fee` Transaction, by hand or by a flow. A wrong fee is given back with an adjustment (R12)
- A fee refund as a Transaction type of its own
- Billing in advance, a billing period other than a calendar month, a billing day per Tenant
- Changing an accrual, a schedule or the accrual rules of AF1
- External accounts: they have no charge and no unpaid fee (roadmap P2)

---

## 3. Stories

1. As the platform I bill every Custodial account for each calendar month once all its days are accrued, and after a missed month I bill the months together.
2. As the platform I take the fee from the cash of the account that is not reserved, and I never take cash that a withdrawal or a buy order was promised.
3. As the platform I try again on every run until a charge is paid or waived.
4. As a Customer I cannot withdraw or spend cash while I owe a fee, and I see how much I owe and for which month.
5. As a Customer I can always pay in, and a sale of mine is always booked.
6. As an Adviser I see the unpaid fee of an account and sell something, or start a rebalance on an assigned account, so that the next run can collect it.
7. As a TenantAdmin I waive the unpaid part of a charge with a note, and the waiver is on record with my name.
8. As a TenantAdmin I list the accounts that have an unpaid fee.
9. As a TenantAdmin I see, in the bank reconciliation, how much advisory fee the firm has collected and not yet taken out of the trust account.
10. As an Adviser or a Customer I explain a `Fee` Transaction from its charge: the days, the average value and the accrued amount.
11. As a SystemAdmin or a TenantAdmin I see what each run billed and collected.
12. As an Adviser I cannot read the charges of another Adviser's Customer, and a firm cannot read or waive another firm's charges (404).

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Access.** `GET /accounts/{accountId}/advisory-fee-charges` and `…/{id}` take `accounts.read` with the Account's scope, as the accrual rows (advisory-fee-accrual R1): TenantAdmin any Account of the tenant, Adviser the Accounts of assigned Customers, Customer own Accounts, SystemAdmin any. New permission `advisory-fee-charges.waive` (TenantAdmin only), for the waive route; an Adviser, a Customer and a SystemAdmin → 403. Missing / dead Bearer → 401, never 302. A disabled current tenant → 403. No caller names a tenant on these routes: a `tenantId` in a query or body → 400. An Account of another Tenant, of an unassigned Customer or of another Customer, a missing id, or a charge id that is not a charge of the Account in the path → 404. Path `{id}` and JSON `id` are PublicIds. The run routes keep `advisory-fee-runs.read` and `advisory-fee-runs.start` as they are. |

### 4.2 Billing

| ID | Rule |
| --- | --- |
| R2 | **Billing period** (roadmap Q1, D5). A billing period is a calendar month of UTC days. The fee is billed in arrears: a month is billed after it has ended. There is no other period and no setting. |
| R3 | **When an Account is billed.** The bill step runs for an Account directly after the run has accrued it (advisory-fee-accrual R17), under the same Account lock and in the same database transaction. The **billing date** `B` of the Account is the last day of the latest calendar month that ended on or before its `advisoryFeeAccruedThrough` (`B` is that date itself when it is the last day of a month); with no such date there is no billing date. The step takes every accrual row of the Account that has no charge yet, has a day on or before `B`, and may be billed (R6). So a month is billed only when every day of it is accrued, and the daily run of the 2nd of a month bills the month before. After missed runs, or after days that could not be accrued, the rows of all the months that are now complete are taken together. |
| R4 | **The charge.** `accrued` = the sum of the amounts of those rows. `amount = Round(accrued, dp, AwayFromZero)`, `dp` the currency's `DecimalPlaces`. When there is no row, or `amount` is `0`, no charge is written and the rows stay as they are, so they count the next time. Otherwise the platform writes one advisory fee charge for the Account and stamps every one of those rows with it. The part of `accrued` that rounding takes or adds is not carried forward (as interest-run R22). A charge is the fee before any GST (R7). |
| R5 | **Charge row.** A charge holds: the Account, the run that billed it, `periodFrom` and `periodTo` (the earliest and the latest day of its rows), `days` (the number of rows), `averageValue` (the sum of the rows' `value` divided by `days`, 4 decimals), `accruedAmount` (8 decimals), `amount`, the currency, and the time. These never change. It also holds `collectedAmount` (R9) and `waivedAmount` with the waiver (R22), which only rise. `unpaidAmount = amount − collectedAmount − waivedAmount` is never below 0. A charge is never deleted. An accrual row belongs to at most one charge, and that never changes. `chargedAt`, the `bookedAt` of each collection and the time of the waiver give the unpaid part of a charge at the end of a past day, which fee income reads; no balance of a past day is stored ([fee-income-report.md](fee-income-report.md) R8, R9; accepted 2026-12-10, landed 2026-12-10). |
| R6 | **A completed closure ends the days before it.** An accrual row of a day on or before the UTC date on which the Account's latest account closure completed is never billed. Such rows are of two kinds: the rows of an Account that was closed after AF1 landed and before AF3 did, when a closure collected nothing, and the rows whose sum rounded to `0` when their closure was requested ([advisory-fee-at-closure.md](advisory-fee-at-closure.md) R13). They stay as accrued and not billed, and they do not count in `accruedAdvisoryFee` (R25). A later closure does not bill them either (advisory-fee-at-closure R4, R13); the accrual row item marks them `billable` `false` (advisory-fee-at-closure R16). |
| R7 | **No minimum, and no GST amount** (roadmap Q4, Q3). A charge is the rounded sum of its accruals and nothing else: no minimum per period or year, and no cap. No GST is worked out, stored or added. Whether an advisory fee is a taxable supply depends on what the firm does for it, so it is a fact about each Tenant and not a rule of the platform (§11 point 13). A rate, an accrual, a charge and a `Fee` Transaction of this slice are amounts before any GST; a later slice that adds GST adds an amount of its own to a charge and changes none of these figures. |

### 4.3 Collection

| ID | Rule |
| --- | --- |
| R8 | **Collectable cash** (roadmap D6, Q10). The collectable cash of an Account is its cash `SUM` (posting R9) minus its reserved cash (withdrawals R35, orders R39), rounded down to the currency's `DecimalPlaces`, and `0` when that is below 0. The proceeds of a sale that has not settled count: the fee stays in the trust account (R31), so nothing leaves before the sale settles. Reserved cash is never taken: an open withdrawal and a live buy order were promised that cash first. |
| R9 | **The collect step.** It runs for an Account in every run, directly after the bill step, under the same lock and in the same database transaction, whether or not the run billed or accrued anything for it. It reads the collectable cash once. For each charge of the Account with `unpaidAmount > 0`, the oldest first (by `periodTo`, then by id): `c` = the lower of the charge's `unpaidAmount` and the collectable cash that is left. When `c > 0` the platform posts one `Fee` Transaction of `c` for that charge (R10), adds `c` to the charge's `collectedAmount`, and takes `c` off the collectable cash that is left. The step ends when no collectable cash is left. So an unpaid fee is collected by the first run after the cash arrives, and the oldest charge is paid first (roadmap D6). |
| R10 | **The Transaction** (roadmap D8). Type `Fee` (18): a fee that is not part of another Transaction. It has one cash leg on the Account with role `Fee` and amount `−c`, and no `Principal` leg and no security leg. The leg has a fee detail of kind `Advisory` (R11). Source `AdvisoryFeeRun` (12) with the run's PublicId as source id (roadmap P7). `bookedAt` = the platform time when it is posted (ADR 0021 rule 10); it is a flow with no outside date of the movement ([outside-date-booking](outside-date-booking.md) R38), and the platform time is always in the open period ([period-close](period-close.md) R16). Memo `Advisory fee`; `reference` `null`. Built by `Transaction.PostAdvisoryFee` without the manual entry matrix (custody-modes R7). `CreatedBy` is the worker's system name for the daily job and the person for a manual run. It raises `TransactionPosted` as every posting does. The type `Fee` is used by a fund charge too, on a fund account ([fund-charges.md](fund-charges.md) R30; accepted 2026-12-26, landed 2026-12-26). |
| R11 | **Fee kind `Advisory` and its fee detail.** `FeeKind` gains `Advisory = 1`. The fee detail of an `Advisory` fee names the charge it was collected for, and no schedule: the days of a charge may have used more than one schedule, and each accrual row names its own (advisory-fee-accrual R16). Its basis amount is the charge's `averageValue`, its fee is `c`, and its currency is the Account's. Trade-fees R18 holds as it is: exactly one fee detail per `Fee` leg, and at most one fee of a kind per Transaction, so a `Fee` Transaction collects for one charge. A run that pays the rest of an older charge and a new one posts two Transactions for the Account. An `Advisory` fee appears only on a `Fee` Transaction, and a `Fee` Transaction of this slice has only that one leg; the Domain refuses anything else. A later standalone fee (roadmap §6: a wrap fee; trade-fees §2 Out: a withdrawal fee) reuses the type with its own kind. `FeeKind` gains `Management` and `FundExpense`, which appear only on a `Fee` Transaction of a fund account, and `Advisory` only on an Account of a Customer ([fund-charges.md](fund-charges.md) R30; accepted 2026-12-26, landed 2026-12-26). |
| R12 | **No reversal.** `AdvisoryFeeRun` is not a hand-reversible source (transaction-source R12): `POST /transactions/{id}/reverse` of a `Fee` Transaction → 400 by transaction-source R13. No flow of this slice reverses one, so a charge's `collectedAmount` never falls. A fee that was wrong is given back with an adjustment ([adjustment-review](adjustment-review.md)); the charge and its Transactions stay as the record of what was taken. `Transaction.Reverse` copies the `Fee` leg with its fee detail as for any fee (trade-fees R19). |
| R13 | **What a collection touches.** It lowers the cash by `c`, which is never more than the cash that is not reserved, so no withdrawal, order or other reservation is affected and the cash `SUM` stays `≥ 0`. It is not a trade: the portfolio trade lock (portfolios R18) does not apply, an Active assignment stays, and no rebalance is enqueued. It changes no holding and no cost, so no ledger replay follows. |
| R14 | **Not by hand.** The manual entry matrix (custody-modes R5) gains the row `Fee`: **refused** on both custody modes, for every caller, with the message `A fee is posted by the platform.` No create route takes `Fee`. **Removed** ([transaction-create-routes.md](transaction-create-routes.md) R24): `POST /transactions` with `type` `Fee` → 400 `errors.Type`; that route is gone. On a Custodial account its "written by" is the advisory fee run: `Transaction.PostAdvisoryFee`. On an External account a fee the Customer paid elsewhere is entered as before (a `TransferOut`, or the fee of a trade). On a fund account `Fee` is written by a fund charge payment: `Transaction.PostFundCharge` ([fund-charges.md](fund-charges.md) R30; accepted 2026-12-26, landed 2026-12-26). |

### 4.4 The unpaid fee and available cash

| ID | Rule |
| --- | --- |
| R15 | **Unpaid advisory fee.** The unpaid advisory fee of an Account is the sum of `unpaidAmount` of its charges. It is `0` on an External account and on an Account with no charge. It is money the Customer owes the firm and it is not in the ledger: no cash leg, no balance, no valuation, no net worth figure and no report counts it, and the customer ledger never goes below 0 for a fee (roadmap P6). The base of an accrual does not take it off (advisory-fee-accrual R13). It rises when a charge is written and falls when a run collects or a TenantAdmin waives. |
| R16 | **Available cash** (roadmap D7). On a Custodial account, **available cash = cash balance − reserved cash − unpaid advisory fee**. It may be below 0: a charge is written whatever the cash is. A collection lowers the cash balance and the unpaid fee by the same amount, so it leaves available cash as it is. **Withdrawable cash** follows: available cash minus unsettled cash, never below 0 (orders R44). On an External account nothing changes. This replaces the definition of withdrawals R35. |
| R17 | **Every write a person starts counts the unpaid fee.** Withdrawals R36 holds with the new definition: on a Custodial account, a write that lowers the cash balance or reserves cash must leave available cash `≥ 0`, computed under the Account lock. That is: a withdrawal request (withdrawals R21, also for withdrawable cash); placing a buy order, and its preview (orders R12); the from side of an `InternalTransfer` and of an `FxConversion`, and the FX quote (internal-transfers R10, fx-conversions); an adjustment with a negative amount, when it is requested and when it is approved (adjustment-review R4, R9); a hand reverse that lowers cash; and an undo match (deposit-matching R30). A later write of this kind follows the rule too. |
| R18 | **What the unpaid fee never stops.** (a) A write that does not lower the cash balance of the Account and reserves nothing is never refused for available cash, whatever it is: a deposit, a sell fill, a dividend, an interest posting, an adjustment with a positive amount, the to side of a transfer or a conversion, a returned payout. Without this an Account that owes a fee could not be paid into. (b) A flow that books what an outside party has already done keeps the check it has today, against reserved cash alone, and does not count the unpaid fee: the fill of a buy order (orders R36: its cash was reserved when the order was placed), a sell fill whose fee is larger than its proceeds, the Reversal of a broken sell (trade-settlement R30), and the recall of a receipt (bank-returns R3). The books follow the broker and the bank. (c) The payout of a withdrawal stays exempt (withdrawals R36), and so is a collection (R13). |
| R19 | **Refusal.** A write of R17 that would leave available cash below 0 answers 400 under the `errors` key it uses today, with these messages. When the cash `SUM` after the write would be `≥ 0`: `Available cash cannot become negative: 300.00 USD is reserved for withdrawals and orders and 195.89 USD is an unpaid advisory fee.`; with no reserved cash, `Available cash cannot become negative: 195.89 USD is an unpaid advisory fee.`; with no unpaid fee, the message of withdrawals R37 as it is. When the `SUM` itself would be negative, the existing message stays. A withdrawal request and a buy order keep their own messages (withdrawals R21, orders R12); each shows available cash, `0.00` when it is below 0, and ends with the sentence `An advisory fee of 195.89 USD is unpaid.` when one is. |
| R20 | **A rebalance** (roadmap Q9). The plan of a rebalance starts from available cash (portfolios R8 `V`, R11; rebalances R16), so with the new definition an unpaid fee is taken off the value the plan invests: the plan sells that much more, or buys that much less, and the cash the sells bring in stays on the Account for the next run to collect. A buy wave reserves no more than the available cash, so with available cash at or below 0 it places no buy. No rule of the planner changes. A rebalance is started by a person or by a weight change, as today (rebalances R5): an unpaid fee starts none, and the platform sells nothing by itself. On an Account without an assignment the Adviser places a sell order. |
| R21 | **An account closure takes the fee first** (replaced by [advisory-fee-at-closure.md](advisory-fee-at-closure.md)). The refusal this rule first added to account-closure R5 (an Account with an unpaid advisory fee) was removed by advisory-fee-at-closure R9: the request of a closure now accrues, bills every row not billed yet and collects every unpaid charge before it works out the payout, and refuses only when the cash does not cover the fee, unless a TenantAdmin sends `waiveAdvisoryFee` (advisory-fee-at-closure R2–R8). A closing account is skipped by the run (advisory-fee-accrual R18): it is not billed and nothing is collected from it; when its closure is cancelled, the next run takes it up. A Closed account is skipped. A closing account owes no advisory fee (advisory-fee-at-closure R10). |
| R22 | **Waive** (roadmap Q5). `POST /accounts/{accountId}/advisory-fee-charges/{id}/waive` with `{ note, rowVersion }` → 204 (`advisory-fee-charges.waive`). `note`: trimmed, 1–500 characters, required (400 `errors.Note`). It locks the Account as a posting does and, in one database transaction, adds the charge's whole `unpaidAmount` to its `waivedAmount` and stores the note, the person and the time. The unpaid fee of the Account falls by that amount and its available cash rises by it. No Transaction is written: the amount was never in the ledger. A charge with nothing unpaid → 400 with the message `This charge has nothing unpaid.` under the empty `errors` key. A stale `rowVersion` → 409 `stale_row_version`; a run that collected in between makes it stale, so a TenantAdmin never waives an amount other than the one read. A charge is waived at most once, for all that is unpaid, and a waiver is never undone. A closure that a TenantAdmin requests with `waiveAdvisoryFee` waives each charge the same way, with the note `Not collected when the account was closed.` (advisory-fee-at-closure R7). The Account may be Open, closing or Closed, and its Customer Disabled. One TenantAdmin is enough: the money given up is the firm's, not a Customer's. No `Idempotency-Key`: a repeat is stale or finds nothing unpaid. |

### 4.5 The run

| ID | Rule |
| --- | --- |
| R23 | **A run does three steps per Account.** Advisory-fee-accrual R21 gains two steps. For each Account of advisory-fee-accrual R18, which are Custodial accounts of Customers only, so a fund account is never accrued, billed or collected ([managed-funds.md](managed-funds.md) R35; accepted and landed 2026-12-25), in `Id` order, each in its own database transaction under the Account lock: accrue through `D` (advisory-fee-accrual R17), then bill (R3–R6), then collect (R8–R11). A failure in any step rolls the whole Account back, is logged with the account PublicId and counts in `accountsFailed`; the next run starts the Account where its `advisoryFeeAccruedThrough` stands (advisory-fee-accrual R20). The stored run gains two counts: `chargesCreated` and `collectionsPosted` (the `Fee` Transactions). `accountsProcessed` keeps its meaning. A run still reads local tables only and calls no outside party. The same three steps run for one Account in the request of an account closure, without the billing date, as a run with the trigger `AccountClosure` (advisory-fee-at-closure R2–R6). |
| R24 | **The job and the manual run: unchanged.** The daily job runs at 13:30 UTC through the last final day for every Tenant with at least one advisory fee schedule (advisory-fee-accrual R22); a schedule in effect is never deleted, so a Tenant with a charge always has one. `POST /fees/advisory-runs` is as advisory-fee-accrual R23: a repeat finds every Account accrued, every complete month billed and no collectable cash that is owed, and stores a run with zero counts. Two runs that meet on a Tenant are kept apart by the Account lock: a row is billed once (R5) and cash is taken once. Neither the job nor the manual run uses the third trigger `AccountClosure` (advisory-fee-at-closure R6). |
| R25 | **The first run after this slice lands.** It bills every row accrued since AF1 landed whose month is complete, in one charge per Account, and collects it (roadmap AF1, "Between AF1 and AF2"). No back-fill and no cut-over date: a firm that set a schedule after AF1 landed has been charging from its first day. |

### 4.6 Reads

| ID | Rule |
| --- | --- |
| R26 | **Account item and cash balance.** The account item gains `unpaidAdvisoryFee` (R15; `0` on an External account). `availableCash` and `withdrawableCash` follow R16; `availableCash` may be negative. `accruedAdvisoryFee` is now the sum of the Account's accrual rows that have no charge and may still be billed (R6): what the next charges will be made of. `GET /accounts/{id}/cash-balance` gains `unpaidAdvisoryFee` too. `GET /accounts` gains the optional filter `hasUnpaidAdvisoryFee` (`true` / `false`; any other value → 400), within the caller's scope as every account filter. Every caller who can read the Account sees these fields, the Customer included. |
| R27 | **Charges.** `GET /accounts/{accountId}/advisory-fee-charges` → list envelope, the latest `periodTo` first. Optional filters: `unpaid` (`true` / `false`), and `from` and `to` on `periodTo` (days, inclusive; not a date → 400 `errors.From` / `errors.To`; `from` after `to` → 400 `errors.From`). `GET …/{id}` → the item: `{ id, accountId, currency, periodFrom, periodTo, days, averageValue, accruedAmount, amount, collectedAmount, waivedAmount, unpaidAmount, chargedAt, runId, collections, waiver, rowVersion }`. `collections` is the charge's `Fee` Transactions, oldest first: `{ transactionId, amount, bookedAt }`. `waiver` is `{ amount, note, waivedBy, waivedAt }` or `null`; `waivedBy` is `{ id, name }`. A Customer sees every field except `note` and `waivedBy` (`null` for a Customer), as the memo of a closure (account-closure R25). A list item is the same without `collections`. An External account, and an Account never billed → an empty page. |
| R28 | **Accrual rows.** The item of `GET /accounts/{accountId}/advisory-fee-accruals` (advisory-fee-accrual R26) gains `chargeId`: the charge that billed the row, `null` until then. New optional filters: `billed` (`true` / `false`) and `chargeId` (the rows of one charge; a charge that is not of this Account → an empty page). The item also has `billable` (advisory-fee-at-closure R16). |
| R29 | **Transaction item.** `type` may be `Fee`. The `fee` object of a `Fee` cash leg (trade-fees §8) may have `kind` `Advisory`, with `scheduleId` `null`, and gains `chargeId` (`null` on a `Brokerage` fee). The item gains `advisoryFee`: `{ chargeId, periodFrom, periodTo, days, chargeAmount }` on a `Fee` Transaction of kind `Advisory`, `null` on every other Transaction. `source` is `{ "kind": "AdvisoryFeeRun", "id": "<run PublicId>" }`. Every caller who can read the Transaction sees all of it, the Customer included. `GET /transactions` takes `Fee` in its `type` filter like any type. |
| R30 | **Runs.** The run item (advisory-fee-accrual R28) gains `billingDate` (the last day of the latest calendar month that ended on or before `throughDate`: the month an Account that is accrued through `throughDate` is billed up to), `chargesCreated` and `collectionsPosted`. Each entry of `totals` gains `chargedAmount` (the sum of `amount` of the charges the run created) and `collectedAmount` (the sum of the `Fee` Transactions whose source is the run), summed on read. The item also has `accountId`, and the `billingDate` of a run with trigger `AccountClosure` is its `throughDate` (advisory-fee-at-closure R15). A Tenant has at most one active client money account per currency (client-money-accounts R4), so the totals of a currency are the totals of its trust account (roadmap P7). |
| R31 | **Bank reconciliation** (roadmap D9). A new item kind `AdvisoryFees = 22` (Known): for the `Fee` Transactions with a fee of kind `Advisory` on the Custodial accounts of the Customers' pool in the currency, minus the sum of their `Fee` legs (positive: Custodial cash fell and the money is still in the trust account), `count` = the Transactions. The item is about the Customers' pool: it does not arise in a bank reconciliation of a fund bank account, because nothing writes such a leg on a fund account ([managed-funds.md](managed-funds.md) R32; accepted and landed 2026-12-25). These legs do not count in `OtherLedgerCash` (bank-reconciliation R10). It is the advisory fees the firm has collected and not taken out of the trust account, as `TradeFees` is for trade fees (trade-settlement R25). When the firm moves them out by hand, the bank's debit line goes to suspense and a TenantAdmin ignores it with a note, which offsets the item. A fee may have been collected from the proceeds of a sale that has not settled (R8); the firm must not move out more than has settled, and the platform does not check a hand transfer. The unpaid fee is no item: it is not in the ledger. The Fee Income Report prints, per currency, the advisory fees collected from the first day through the last day of its period, the legs of this item at that day. It does not say how much of them the firm has moved out ([fee-income-report.md](fee-income-report.md) R17, R39; accepted 2026-12-10, landed 2026-12-10). |
| R32 | **Other readers.** Cash balance, a valuation, net worth, funds under management and the Adviser Balances Report sum every cash leg and are unchanged (trade-fees R23); the cash they show is after the fee and never after the unpaid fee. The Customer Transactions Report shows a `Fee` Transaction like any type: its cash amount column is the sum of the Account's cash legs and its Fee column the `Fee` leg (trade-fees R22). The tax year read gives no event and no income item for a `Fee` Transaction: it is not a trade, a dividend or interest (tax-year-events R10; income-summary R3), and whether the fee can be deducted stays out (roadmap §6). The day balance of the interest run counts the leg like any cash leg (interest-run R16). The cash walk of the ledger check reads it as booked. The performance of an account finds the advisory fees as the `Fee` cash legs of fee kind `Advisory`: its net return is after them, and its gross return counts each as money out on the day it was collected ([account-performance.md](account-performance.md) R7, R10). |
| R33 | **Reads only.** R26–R30 write nothing, take no lock and take no `Idempotency-Key`. |

Policies: `advisory-fee-charges.waive` (new); `accounts.read`, `advisory-fee-runs.read` and `advisory-fee-runs.start` (existing). Grants: as R1.

---

## 5. Domain

| Type | Kind | Change |
| --- | --- | --- |
| `AdvisoryFeeCharge` | Aggregate (new) | `TenantId`, `PublicId`, `AccountId`, `AdvisoryFeeRunId`, `Currency`, `PeriodFrom`, `PeriodTo`, `Days`, `AverageValue`, `AccruedAmount`, `Amount`, `CollectedAmount`, `WaivedAmount`, `WaivedByUserId?`, `WaivedAt?`, `WaiveNote?`, `ChargedAt`, `RowVersion`. `Bill(account, rows, run, decimalPlaces, at)` is the only way to build one and returns none when the amount rounds to 0 (R4). `Collect(amount)`: above 0 and at most `Unpaid` (R9). `Waive(by, note, at)`: once, only with something unpaid (R22). `Unpaid` (R5) |
| `AdvisoryFeeAccrual` | Entity (existing) | `AdvisoryFeeChargeId?`; `MarkBilled(charge)`, once (R4). No figure of a row changes (advisory-fee-accrual R16, R32) |
| `AdvisoryFeeRun` | Aggregate (existing) | `ChargesCreated`, `CollectionsPosted`; `Complete` takes them (R23) |
| `BillingPeriod` | Static (new) | `LastEndOnOrBefore(date)`: the billing date of R3 and R30, the month arithmetic of interest-run R21 |
| `TransactionType` | Enum (existing) | Add `Fee = 18` |
| `FeeKind` | Enum (existing) | Add `Advisory = 1` |
| `TransactionSourceKind`, `TransactionSource` | Existing | Add `AdvisoryFeeRun = 12`; `TransactionSource.AdvisoryFeeRun(runId)` refuses an empty id |
| `TransactionFeeDetail` | Entity (existing) | `AdvisoryFeeChargeId?`: set if and only if the kind is `Advisory`, which has no schedule (R11) |
| `Transaction` | Aggregate (existing) | `PostAdvisoryFee(tenantId, accountId, currency, decimalPlaces, charge, amount, bookedAt, source)`: R10, R11. The type `Fee` has exactly one cash leg, of role `Fee`, and no security leg. `Reverse` copies the leg and its detail as it does today (R12) |
| `AvailableCash` | Static (existing) | `Of(cashSum, reserved, unpaidFee)`, `Allows`, `Withdrawable` and `AllowsLeaving` take the unpaid fee (R16). `Collectable(cashSum, reserved, decimalPlaces)` (R8) |
| `CustodyRules` | Static (existing) | The matrix row `Fee`: refused on both custody modes (R14). `AllowsHandReverse` is `false` for `AdvisoryFeeRun` (R12) |
| `ReconciliationItemKind`, `ReconciliationInputs` | Existing | Add `AdvisoryFees = 22` (Known) and the sum it needs (R31) |
| `RebalancePlanner`, `Account`, `AdvisoryFeeSchedule` | Existing | No change. The planner is given the new available cash (R20) |

```text
one account in a run, one database transaction under the Account lock          (R23)
  accrue through D                                                              (advisory-fee-accrual R17)

  bill                                                                          (R3-R6)
    B    = the last day of the latest calendar month that ended on or before AdvisoryFeeAccruedThrough
    rows = the accrual rows with no charge, a day <= B, and a day after the latest completed closure
    amount = Round(sum(rows.Amount), dp)
    amount > 0 -> charge: rows' first and last day, count, average value, sum, amount, run; stamp the rows

  collect                                                                       (R8-R11)
    left = max(0, floor to dp (cash SUM - reserved cash))
    for each charge with Unpaid > 0, oldest first, while left > 0:
        c = min(charge.Unpaid, left)
        post Fee Transaction: one Fee leg of -c, fee detail Advisory naming the charge, source AdvisoryFeeRun(run)
        charge.Collected += c;  left -= c

available cash = cash SUM - reserved cash - sum of Unpaid of the Account's charges     (R15, R16)
```

Invariants:

- An accrual row has at most one charge, and the rows of a charge are of the charge's Account. A row's day lies between its charge's `PeriodFrom` and `PeriodTo`. Held by `Bill` and `MarkBilled`.
- A charge's `Amount` is above 0 and equals its `AccruedAmount` rounded to the currency's decimals; `AccruedAmount` is the sum of its rows. Neither changes.
- `0 ≤ CollectedAmount + WaivedAmount ≤ Amount`. Held by `Collect`, `Waive` and a CHECK.
- A charge's `CollectedAmount` equals the sum of the fees of the fee details that name it. Held by R9 writing both in one database transaction, and by R12: nothing reverses a collection.
- A fee detail names a charge if and only if its kind is `Advisory`. A Transaction of type `Fee` has one cash leg, of role `Fee`. Held by `PostAdvisoryFee` and CHECKs.
- A `Fee` Transaction never takes reserved cash: its amount is at most the cash `SUM` minus the reserved cash, read under the Account lock (R8).
- An External account has no charge. Held by advisory-fee-accrual R18: it has no accrual row.

Domain events: the existing `TransactionPosted`. None for a charge or a waiver.

[domain-model.md](../domain-model.md) §8.29 was updated when this spec was accepted.

---

## 6. Database

Forward only. Do not add EF migrations.

### 6.1 Script `0071_advisory_fee_collection.sql`

| Table | Change | Index / FK |
| --- | --- | --- |
| `AdvisoryFeeCharges` | Add (columns below) | PK `Id`. UQ `PublicId`. UQ `(TenantId, Id)`. FK `(TenantId, AccountId)` → `Accounts`, `(TenantId, AdvisoryFeeRunId)` → `AdvisoryFeeRuns (TenantId, Id)`, `Currency` → `Currencies`, `WaivedByUserId` → `Users (Id)`, all RESTRICT. Index `(TenantId, AccountId, PeriodTo)` |
| `AdvisoryFeeAccruals` | Add `AdvisoryFeeChargeId int NULL` | FK `(TenantId, AdvisoryFeeChargeId)` → `AdvisoryFeeCharges (TenantId, Id)`, RESTRICT. Index `(AdvisoryFeeChargeId)`. Filtered index `(AccountId, AccrualDate) WHERE AdvisoryFeeChargeId IS NULL` for the bill step and `accruedAdvisoryFee` |
| `AdvisoryFeeRuns` | Add `ChargesCreated int NOT NULL DEFAULT 0`, `CollectionsPosted int NOT NULL DEFAULT 0`; CHECK each `≥ 0` | none |
| `Transactions` | Widen `CK_Transactions_Type` to 0–18 and `CK_Transactions_SourceKind` to 0–12 | none |
| `TransactionFeeDetails` | Widen the `Kind` check to 0–1. Add `AdvisoryFeeChargeId int NULL`. CHECK `(Kind = 1 AND AdvisoryFeeChargeId IS NOT NULL AND TradeFeeScheduleId IS NULL) OR (Kind <> 1 AND AdvisoryFeeChargeId IS NULL)` | FK `(TenantId, AdvisoryFeeChargeId)` → `AdvisoryFeeCharges (TenantId, Id)`, RESTRICT. Index `(AdvisoryFeeChargeId)` for `collections` (R27) |
| `BankReconciliationItems` | Widen `CK_BankReconciliationItems_Kind` to 0–22 | none |

`AdvisoryFeeCharges`:

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | int identity | no | |
| PublicId | uniqueidentifier | no | |
| TenantId | int | no | Tenant query filter |
| AccountId | int | no | A Custodial account (checked in Domain and Application) |
| AdvisoryFeeRunId | int | no | The run that billed it |
| Currency | char(3) | no | The Account's |
| PeriodFrom, PeriodTo | date | no | CHECK `PeriodFrom ≤ PeriodTo` |
| Days | int | no | The number of accrual rows; CHECK `≥ 1` |
| AverageValue | decimal(18,4) | no | CHECK `> 0` |
| AccruedAmount | decimal(18,8) | no | CHECK `> 0` |
| Amount | decimal(18,4) | no | CHECK `> 0` |
| CollectedAmount | decimal(18,4) | no | Default `0`; CHECK `≥ 0` |
| WaivedAmount | decimal(18,4) | no | Default `0`; CHECK `≥ 0`; CHECK `CollectedAmount + WaivedAmount ≤ Amount` |
| WaivedByUserId | int | yes | With `WaivedAt` and `WaiveNote`: all null, or all set with `WaivedAmount > 0` (CHECK) |
| WaivedAt | datetimeoffset | yes | Platform time |
| WaiveNote | nvarchar(500) | yes | |
| ChargedAt | datetimeoffset | no | Platform time |
| Created, CreatedBy, LastModified, LastModifiedBy | audit | | |
| RowVersion | rowversion | no | The waive route reads it (R22) |

No back-fill. Every existing accrual row gets `AdvisoryFeeChargeId` `NULL`, every existing run the two counts `0`, and every existing fee detail keeps kind `0` with no charge. No charge exists before the first run after the deploy (R25).

The unpaid fee of an Account is a sum over its charges, read through the index on `(TenantId, AccountId, PeriodTo)`: an Account has about twelve charges a year. The account list reads it for a page of Accounts in one grouped query, as it reads reserved cash.

[database-design.md](../database-design.md) was updated when this spec was accepted.

---

## 7. Application use cases

| Kind | Name | Change |
| --- | --- | --- |
| Service | `AccountAdvisoryFee` (existing) | After the accrual, under the same lock: the bill step (R3–R6) and the collect step (R8–R11). Its result gains the charge it created and the Transactions it posted |
| Service | `RunAdvisoryFees` (existing) | Sums the two new counts (R23) |
| Static | `AccountCash` (existing) | `UnpaidAdvisoryFeeAsync` for one Account and for a set; `AvailableAsync` takes it off (R16) |
| Static | `AvailableCashGuard`, `WithdrawableCashGuard` (existing) | Count the unpaid fee, take the cash `SUM` before the write and refuse nothing when the write did not lower it (R17, R18a); the messages of R19 |
| Command | `RequestWithdrawal`, `PlaceOrder`, `PreviewOrder`, `CreateInternalTransfer`, `CreateFxConversion`, `GetFxConversionQuote`, `AdjustmentPosting`, `ReverseTransaction`, `UnmatchStatementLine` (existing) | Follow R17 through `AccountCash` and the two guards |
| Service | `PostOrderFills`, `BankRecalls` (existing) | No change of rule: they keep the check against reserved cash alone (R18b). They must not pick up the unpaid fee through `AccountCash.AvailableAsync` |
| Service | `RebalancePlanning`, `PlaceRebalanceWave` (existing) | No change of code beyond `AccountCash.AvailableAsync` (R20) |
| Command | `RequestAccountClosure` (existing) | The refusal of R21, with the other checks of account-closure R5 |
| Command | `WaiveAdvisoryFeeCharge` (new) | `advisory-fee-charges.waive`; R22 |
| Query | `GetAdvisoryFeeCharges`, `GetAdvisoryFeeChargeById` (new) | R1, R27: find the Account as `GetAdvisoryFeeAccruals` does |
| Query | `GetAccounts`, `GetAccountById`, `GetAccountCashBalance` (existing) | `unpaidAdvisoryFee`; the new available and withdrawable cash; the new meaning of `accruedAdvisoryFee`; the filter (R26) |
| Query | `GetAdvisoryFeeAccruals` (existing) | `chargeId` and the two filters (R28) |
| Query | `GetAdvisoryFeeRuns`, `GetAdvisoryFeeRunById` (existing) | R30 |
| Query | Transaction reads (existing) | `advisoryFee` and `fee.chargeId` (R29) |
| Service | `ReconcileClientMoneyAccount` (existing) | The item `AdvisoryFees` (R31) |
| Report | Customer Transactions Report (existing) | Prints the type `Fee` (R32) |

Where each rule lives:

| Rule | Where |
| --- | --- |
| The billing date (R3, R30) | `BillingPeriod` |
| What a charge holds, its rounding (R4, R5) | `AdvisoryFeeCharge.Bill` |
| Which rows may be billed (R6) | `AccountAdvisoryFee`, from `AccountClosures.CompletedAt`, as advisory-fee-accrual R19 |
| Collectable cash (R8) | `AvailableCash.Collectable`, with the cash `SUM` and the reserved cash read under the lock |
| The Transaction and its detail (R10, R11) | `Transaction.PostAdvisoryFee` |
| Available cash (R16) | `AvailableCash`, `AccountCash` |
| A write that does not lower cash is not refused (R18a) | The two guards |
| A flow keeps its own check (R18b) | `PostOrderFills`, `BankRecalls` |
| The matrix and the hand reverse (R12, R14) | `CustodyRules` |
| Waive once, all that is unpaid (R22) | `AdvisoryFeeCharge.Waive`, under the Account lock |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/accounts/{accountId}/advisory-fee-charges` | `accounts.read` | 200 envelope | 400 / 401 / 403 / 404 |
| GET | `/accounts/{accountId}/advisory-fee-charges/{id}` | `accounts.read` | 200 item | 401 / 403 / 404 |
| POST | `/accounts/{accountId}/advisory-fee-charges/{id}/waive` | `advisory-fee-charges.waive` | 204 | 400 / 401 / 403 / 404 / 409 |
| GET | `/accounts`, `/accounts/{id}` | unchanged | item has `unpaidAdvisoryFee`; filter `hasUnpaidAdvisoryFee` | 400 |
| GET | `/accounts/{id}/cash-balance` | unchanged | has `unpaidAdvisoryFee` | — |
| GET | `/accounts/{accountId}/advisory-fee-accruals` | unchanged | item has `chargeId`; filters `billed`, `chargeId` | 400 |
| GET | `/fees/advisory-runs`, `/fees/advisory-runs/{id}` | unchanged | item has `billingDate`, `chargesCreated`, `collectionsPosted`, wider `totals` | — |
| GET | `/transactions`, `/transactions/{id}` | unchanged | `type` `Fee`; `advisoryFee`; `fee.chargeId` | — |
| POST | `/accounts/{accountId}/closures` | unchanged | — | 400 `errors.AccountId` with an unpaid fee |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20, max 100.

### 8.1 Bodies

Charge item (A1 of §1.1, read on 5 May):

```json
{
  "id": "<charge publicId>",
  "accountId": "<account publicId>",
  "currency": "NZD",
  "periodFrom": "2027-04-01",
  "periodTo": "2027-04-30",
  "days": 30,
  "averageValue": 800000.0000,
  "accruedAmount": 595.89041100,
  "amount": 595.89,
  "collectedAmount": 400.00,
  "waivedAmount": 0,
  "unpaidAmount": 195.89,
  "chargedAt": "2027-05-02T13:30:01Z",
  "runId": "<run publicId>",
  "collections": [
    { "transactionId": "<transaction publicId>", "amount": 400.00, "bookedAt": "2027-05-02T13:30:01Z" }
  ],
  "waiver": null,
  "rowVersion": "<base64>"
}
```

Waive (B1 of §1.1): `{ "note": "Hardship, agreed with the client", "rowVersion": "<base64>" }`. Afterwards the item has `"waivedAmount": 64.38, "unpaidAmount": 0` and

```json
"waiver": {
  "amount": 64.38,
  "note": "Hardship, agreed with the client",
  "waivedBy": { "id": "<user publicId>", "name": "Tina Admin" },
  "waivedAt": "2027-05-04T02:10:00Z"
}
```

Transaction item (the first collection of A1; other fields as today):

```json
{
  "id": "<transaction publicId>",
  "type": "Fee",
  "bookedAt": "2027-05-02T13:30:01Z",
  "memo": "Advisory fee",
  "reference": null,
  "source": { "kind": "AdvisoryFeeRun", "id": "<run publicId>" },
  "cash": [
    {
      "accountId": "<account publicId>",
      "customerId": "<customer publicId>",
      "role": "Fee",
      "amount": -400.00,
      "currency": "NZD",
      "fee": { "kind": "Advisory", "scheduleId": null, "chargeId": "<charge publicId>", "basisAmount": 800000.0000, "amount": 400.00, "currency": "NZD" },
      "tax": null
    }
  ],
  "security": [],
  "advisoryFee": { "chargeId": "<charge publicId>", "periodFrom": "2027-04-01", "periodTo": "2027-04-30", "days": 30, "chargeAmount": 595.89 },
  "interest": null
}
```

Account item of A (other fields unchanged), after the run of Sunday 2 May: `"cashBalance": 0.00, "reservedCash": 0, "unpaidAdvisoryFee": 195.89, "availableCash": -195.89, "withdrawableCash": 0, "accruedAdvisoryFee": 0, "advisoryFeeAccruedThrough": "2027-04-30"`. Every row of April is billed, and the row of 1 May is stored by the run of 3 May.

Run item (the run of Sunday 2 May in §1.1):

```json
{
  "id": "<run publicId>",
  "throughDate": "2027-04-30",
  "billingDate": "2027-04-30",
  "trigger": "Scheduled",
  "ranBy": null,
  "startedAt": "2027-05-02T13:30:01Z",
  "completedAt": "2027-05-02T13:30:03Z",
  "accountsProcessed": 4,
  "accountsFailed": 0,
  "daysAccrued": 4,
  "daysIncomplete": 0,
  "chargesCreated": 3,
  "collectionsPosted": 2,
  "totals": [
    { "currency": "NZD", "daysAccrued": 4, "amount": 28.08221918, "chargedAmount": 842.46, "collectedAmount": 500.00 }
  ]
}
```

`periodFrom`, `periodTo` and `billingDate` are dates with no zone ([api-design.md](../api-design.md) §2).

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`, no problem `code`) except where named. No new problem code.

| Case | Response |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| Caller without the permission of the route; an Adviser, a Customer or a SystemAdmin on the waive route | 403 |
| An Account of another Tenant, of an unassigned Customer or of another Customer; a missing id; a charge that is not of the Account in the path | 404 |
| `tenantId` in a query or body of a charge route | 400 |
| `note` missing, empty or longer than 500 | 400 `errors.Note` |
| Waive of a charge with nothing unpaid | 400, empty `errors` key |
| Stale `rowVersion` on a waive | 409 `stale_row_version` |
| `from` or `to` not a date; `from` after `to` | 400 `errors.From` / `errors.To` |
| `unpaid`, `billed` or `hasUnpaidAdvisoryFee` not `true` or `false` | 400 at that field |
| A write of R17 that would leave available cash below 0 | 400 under the key the write uses today, with a message of R19 |
| `POST /transactions/{id}/reverse` of a `Fee` Transaction | 400 (transaction-source R13) |
| An account closure requested with an unpaid fee | 400 `errors.AccountId` (R21) |

Cross-tenant or wrong-collection id → **404**, not 403. Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

None in this slice. The pages are roadmap AF4, one page contract per portal. Adviser Portal: [adviser-portal-advisory-fees.md](../adviser-portal/adviser-portal-advisory-fees.md) (accepted 2026-12-02): the unpaid fee among the cash figures of an account with "Available" below 0 explained, the charges of an account and a page for one charge with the waive action for a TenantAdmin, the words of a `Fee` Transaction and its source, the unpaid fee on the forms that show available cash, a filter for the accounts that owe, and the label "Advisory fees held in the trust account" of `AdvisoryFees` on the bank reconciliation page. A refused withdrawal or order shows the server's message of R19, which names the unpaid fee. Customer Portal: [customer-portal-advisory-fees.md](../customer-portal/customer-portal-advisory-fees.md) (accepted 2026-12-02): the fee owed among the cash figures with a line under "Available to withdraw", the charges of an account without the note and the person of a waiver, and the activity row of a fee. Back Office: [back-office-advisory-fees.md](../backoffice/back-office-advisory-fees.md) (accepted 2026-12-02): the run section, with the charges and collections of each run.

`bff-adviser-portal` already proxies the prefixes `/accounts` and `/fees`, and `bff-customer-portal` the prefix `/accounts`, so every route of §8 can be reached by a signed-in user who holds its permission. No BFF change.

### 9.1 Seeds and hosting

- `TestSeed`: no new row. The schedules of advisory-fee-accrual §9.1 are from 2026-01-01, so the first run in Development bills every complete month since then in one charge and collects it from the demo Custodial account's cash.
- `DevelopmentSmokeSeeder` and `webapi --seed-demo`: no change.
- AppHost, TestAppHost and VPS: no new setting, secret, key, queue or container. After the deploy the first daily run bills every Tenant that has accrued since AF1 landed (R25). A firm that does not want that must have no schedule in effect, which it cannot undo after the first day; this is the warning AF1 gave (advisory-fee-accrual point 17).
- Simulator: no change. The fee never passes through the bank.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4.

| Project | Where | Assert |
| --- | --- | --- |
| Domain.UnitTests | Folder `AdvisoryFees/`: `AdvisoryFeeChargeTests`, `BillingPeriodTests`, `AvailableCashTests` | `Bill` on the rows of A1, A2, C1 (amount, average value, period, days) and D (none); `Collect` above the unpaid part and at 0 refused; `Waive` once, with nothing unpaid refused; the billing date for the last day of a month, the day before it, a leap February; `Of`, `Allows`, `Withdrawable` and `Collectable` with an unpaid fee, with cash at 4 decimals, with reserved cash above the cash |
| Domain.UnitTests | `Ledger/`: `PostAdvisoryFeeTests`, `CustodyRulesTests` | R10, R11: one `Fee` leg, the detail names the charge and no schedule, the source; an amount of 0 or above the charge's unpaid part refused; a `Principal` leg or a security leg on a `Fee` refused; `Reverse` copies the detail; the matrix refuses `Fee` on both custody modes; `AdvisoryFeeRun` is not hand-reversible |
| Application.FunctionalTests | Folder `AdvisoryFees/`: `AdvisoryFeeBillingTests` | §1.1 on `IAccountAdvisoryFee` with a moved clock and stored valuations: A1 and A2; nothing billed before the month is accrued in full; C1 over two months; D with no charge and its rows left; E; a row before a completed closure is never billed (R6); a repeat bills nothing (R3–R6, R25) |
| Application.FunctionalTests | `AdvisoryFees/AdvisoryFeeCollectionTests` | A (400.00, then 195.89 after the deposit, then May in full); B (reserved cash not taken; the payout still posts); the oldest charge first across two unpaid charges, with two Transactions in one run; unsettled proceeds are taken; a closing account is skipped and taken up after a cancel; a failure in the collect step rolls back the accrual and the charge of that Account only (R8–R13, R23) |
| Application.FunctionalTests | `AdvisoryFees/UnpaidAdvisoryFeeCashTests` | R16–R19 on account A at −195.89: each write of R17 → 400 with its message; each write of R18a is booked (a deposit, a sell fill, a dividend, an interest posting, a positive adjustment, the to side of a transfer); a buy fill inside its reservation is posted and not held (R18b); a recall is reversed against reserved cash alone; the messages with and without reserved cash |
| Application.FunctionalTests | `AdvisoryFees/WaiveAdvisoryFeeChargeTests`, `GetAdvisoryFeeChargesTests` | R1, R22, R27: B1 waived, the item of §8.1, available cash back at 0, no Transaction; nothing unpaid → 400; stale `rowVersion` → 409; an Adviser, a Customer and a SystemAdmin → 403; the list, its filters and paging; a Customer reads own and sees no `note`; an Adviser and an unassigned Customer's Account → 404; another Tenant's Account or charge → 404 |
| Application.FunctionalTests | `AdvisoryFees/` (existing files), `Accounts/`, `Transactions/` | R26, R28–R30: the account fields and the filter; `chargeId` and the filters on the accrual rows; the run item of §8.1; the Transaction item of §8.1; a hand `Fee` → 400; a hand reverse of a `Fee` → 400 |
| Application.FunctionalTests | `Rebalances/`, `AccountClosures/`, `BankReconciliations/`, `Reports/` | R20: the plan of F starts from −82.19 and a buy wave places no buy at or below 0; R21: the closure refusal and its message; R31: the item `AdvisoryFees` after the collections of §1.1 and nothing in `OtherLedgerCash`; R32: the Customer Transactions Report row of a `Fee` |
| Application.UnitTests | `RolePermissionsTests` | The permission |
| Infrastructure.IntegrationTests | `AppliedSchema/AdvisoryFeeChargesSchemaTests.cs`, `TenantCompositeKeysSchemaTests` | The script: the CHECKs of §6.1 (amounts, the waiver columns together, a charge on a fee detail if and only if the kind is 1), the widened type, source kind and item kind checks, the tenant composite keys |

No Simulator.Tests: the simulator does not change. The tests of the cash rule run for both the daily job's worker name and a manual run's person only where `CreatedBy` is asserted.

---

## 11. Locked in this spec

No new ADR. The run calls no outside party ([ADR 0021](../adr/0021-outside-parties-behind-ports.md) rule 10 gives the `bookedAt` of R10). [ADR 0020](../adr/0020-account-custody-mode.md) gives roadmap P2: only a Custodial account is charged.

| Item | Lock |
| --- | --- |
| Billing period | A calendar month (UTC), in arrears; billed once every day of it is accrued |
| Charge | Per Account: the rounded sum of the accrual rows of the complete months, written once; `collectedAmount` and `waivedAmount` only rise |
| Collection | Every run; the cash that is not reserved, unsettled proceeds included; the oldest charge first |
| Transaction | Type `Fee` (18), one `Fee` cash leg, fee kind `Advisory` (1) with the charge on the fee detail, source `AdvisoryFeeRun` (12), booked at the platform time; one per charge and run |
| Unpaid fee | Outside the ledger; the sum of the unpaid parts of the Account's charges |
| Available cash | Cash − reserved cash − unpaid advisory fee, may be below 0; counted by every write a person starts that lowers or reserves cash; never by a write that does not lower cash, and not by a flow that books an outside fact |
| Rebalance | Plans from the new available cash; nothing starts by itself |
| Closure | Refused while a fee is unpaid, until AF3; replaced by the fee step of [advisory-fee-at-closure.md](advisory-fee-at-closure.md) |
| Waive | TenantAdmin, the whole unpaid part of one charge, with a note; no Transaction |
| GST, minimum fee | None in this slice |
| Reconciliation | `AdvisoryFees` (22), Known |
| Script | `0071_advisory_fee_collection.sql` |
| Permission | `advisory-fee-charges.waive` |
| Jobs, queues, ports, settings, problem codes, events | None added |

### Points confirmed

Each point was confirmed as recommended on 2026-12-02. The alternatives are kept for the record.

1. **A calendar month** (R2; roadmap Q1). Recommended: it is the period of the interest run (interest-run R21), smaller amounts leave less unpaid, and a Customer meets the fee twelve times a year. Alternative: a calendar quarter, which many firms bill by; it needs a setting per Tenant once one firm wants the other.
2. **A charge stands between the accruals and the Transaction** (R4, R5). The roadmap stamps an accrual row with the Transaction that posted it, as interest-run R22 does. That cannot say what happens when the cash is short: there is then no Transaction, or one for part of the amount. Recommended: the row is stamped with a charge, which holds what is owed, collected and waived. Alternative: one running unpaid balance per Account, with each run's owed, collected and left (roadmap AF2); it cannot say which month an unpaid amount is from, and a waiver has nothing to attach to.
3. **One `Fee` Transaction per charge and run** (R9, R11). Roadmap P5 says one Transaction per Account and run. Recommended: one per charge, so that trade-fees R18 holds unchanged (one fee of a kind per Transaction), every `Fee` Transaction names one period, and a Customer reads "the rest of April" and "May" as two lines. A run after missed months still posts one Transaction, because it writes one charge. Alternative: one Transaction per Account and run, with a table that splits it over charges.
4. **Every run collects, not only the run that bills** (R9). The roadmap's example (§4.1) takes the unpaid fee "next month". Recommended: every daily run, because the run exists daily, the rule has no special case ("accrue, bill, collect"), and a Customer who pays in to clear the fee sees it cleared the next day instead of a negative figure for up to a month. Available cash is the same either way. The cost: an Account that receives small amounts while it owes gets a small `Fee` Transaction each time. Alternative: collect only in the first run of each month.
5. **The run takes available cash, unsettled proceeds included** (R8; roadmap Q10). Recommended: the fee does not leave the trust account, so nothing is paid out before the sale settles; and on an assigned account the proceeds of a rebalance are the only cash there is. The firm must not move out more than has settled (R31); a fee sweep has to respect that. Alternative: withdrawable cash only, which delays the fee by the settlement cycle.
6. **Type `Fee`, with one `Fee` leg and no `Principal` leg; the basis amount is the average value** (R10, R11). Recommended: the generic type trade-fees §2 Out names, so a later standalone fee adds a kind and not a type; the leg role says what the cash is, and no reader needs a principal. The roadmap gives "the sum of the period's daily values" as the basis; the average value is that sum divided by the days, a figure a person can check against the account. Alternatives: a type `AdvisoryFee`; a `Principal` leg of a new type; the charge amount as the basis.
7. **Booked at the platform time, never reversed, corrected with an adjustment** (R10, R12). Recommended: the rule of the interest posting (interest-run R23, R27). A reversal would have to lower `collectedAmount` and bring the unpaid fee back, for a case an adjustment already covers. Alternative: a refund flow that reverses a collection and reopens its charge.
8. **Which writes count the unpaid fee** (R17, R18; roadmap D7). D7 says every write that lowers cash. Recommended: every write a person starts, and not a flow that books what the broker or the bank has already done. A buy fill inside its reservation must be posted, or the fill waits for ever on an Account that owes a fee; a recall takes cash the bank has already taken. And no write that does not lower the cash is refused, or the Account could not be paid into. Alternative: D7 word for word, which holds fills and recalls on such Accounts until a person steps in.
9. **A rebalance needs no rule of its own** (R20; roadmap Q9). Recommended: the planner already starts from available cash, so the roadmap's answer follows from R16. No rebalance starts by itself (future-plans §2). Alternative: a `FollowUp` rebalance when a charge is left unpaid on an assigned account.
10. **A closure is refused while a fee is unpaid** (R21). Recommended: without it the payout takes cash that is owed, and AF3 is the next step and replaces the refusal. A TenantAdmin who wants the account closed waives the fee. Alternative: let the closure through and leave the unpaid fee on a Closed account.
11. **One TenantAdmin waives all that is unpaid of one charge, with a note, under a permission of its own** (R22; roadmap Q5). Recommended: the firm gives up its own money, so no second person is needed as for an adjustment of client money; the whole unpaid part keeps "waived" a simple fact about a charge. `fees.manage` would let a SystemAdmin waive a firm's revenue. Alternatives: a partial amount; two TenantAdmins; an Adviser may waive.
12. **No minimum fee** (R7; roadmap Q4). Recommended as the roadmap does: it is a second price rule with its own questions (per period or per year, pro rata for a part month, per Account or per Customer). The schedule has no place for it today.
13. **No GST amount in this slice** (R7; roadmap Q3). What was read on 2026-12-02: Inland Revenue's interpretation statement IS0052, "Financial planning fees — GST treatment" (June 2001), and section 3(1)(l) of the Goods and Services Tax Act 1985 as it quotes it. Arranging a financial service is exempt "other than advising thereon". The statement treats initial planning, monitoring, evaluation and re-planning fees as subject to GST, and implementation, administration and switching fees as exempt; a global fee that covers more than one of these must be apportioned between them, and how is "a question of fact". Reports of two later documents, not read at the source: interpretation statement IS 25/05 (March 2025) on fund manager fees, and a 2026 Inland Revenue decision that a single fee for discretionary investment management can be exempt when the client cannot direct the investment decisions. So the answer differs by firm: an advice-only firm charges 15 % on all of its fee, a discretionary manager perhaps on none, and most firms on a share. Recommended: this slice adds no GST. GST becomes an item of its own with a Tenant setting (the taxable share of the fee, effective-dated), the GST amount on a charge and its Transaction, and the taxable supply information a Customer is owed. Every amount of this slice is before GST (roadmap P10), so that item changes no stored row. Until it lands the platform collects exactly the charge, and a firm whose fee is taxable cannot add GST through the platform. Alternative: a taxable share per Tenant and a GST amount on the charge in this slice, which makes it the largest of the four and ties the cash rule to a tax question.
14. **Rows before a completed closure are never billed, and `accruedAdvisoryFee` leaves them out** (R6, R26). Recommended: the roadmap's answer for AF3 ("they stay as accrued and never posted"), brought forward so that a reopened account is not billed for a time before its payout. Alternative: bill them when the account is reopened.
15. **Rounding per charge, nothing carried forward, and no charge of 0** (R4). Recommended: interest-run R22. The difference is below half a minor unit per charge.
16. **Run totals per currency** (R30). The roadmap asks for totals per client money account. Recommended: per currency. A Tenant has at most one active client money account per currency, and a Custodial account's cash is not tied to one; a fee sweep picks the account it pays from.
17. **The charges are read under the Account; the firm finds unpaid fees with a filter on the account list** (R26, R27). Recommended: `accounts.read` already scopes an Adviser and a Customer, so no permission is added for reads. Alternative: a firm-wide list `/fees/advisory-charges`, which needs the Account scope on a `/fees` route.
18. **No page and no notice** (§9). Recommended: roadmap AF4 holds every page of step 4. The API fields the pages read today stay valid. Alternative: the account page rows here.
19. **The first run bills everything accrued since AF1** (R25). Recommended: it is what AF1 said would happen (advisory-fee-accrual point 17). Alternative: a cut-over date per Tenant before which rows are never billed.
20. **Accrue, bill and collect in one database transaction per Account** (R23). Recommended: the pattern of interest-run R19 and R22, and advisory-fee-accrual point 13 chose one transaction per Account for this reason. A failure of the collect step also undoes the day's accrual, and the next run repeats all three. Alternative: three transactions, with a run that can stop between them.

### Found while writing, not changed here

- **`AvailableCashGuard` runs after every hand write, also one that raises cash.** Today that is harmless: a write that raises cash cannot break a check that held before it. With an unpaid fee available cash can be below 0 before the write, so the guard must know the cash before it (R18a). The code is not changed by this docs change.
- **A holding of an inactive Instrument** still makes every stored day of an account incomplete (valuation-run §11; advisory-fee-accrual "Found while writing"). Such an account is charged on the rest of its value. AF1 said the fix should land before AF2 collects. It has not landed.
- **An account that reinvests dividends keeps reinvesting while a fee is unpaid.** The cash part of the dividend pays the fee; the reinvested part buys shares (dividends R41). Not changed here.
- **An interest posting and a dividend arrive on an Account that owes a fee and are collected by the next run.** That is intended (R9), and it means a Customer with no other cash pays the fee out of income.
- **Roadmap §4.1 and AF2 differ from this spec in three places:** the unpaid fee is taken by the next run, not next month (point 4); a run may post two Transactions for an Account (point 3); the run totals are per currency (point 16). The roadmap was corrected when this spec was accepted.
- **GST on trade fees** is still open in trade-fees §11. The item of point 13 should answer both.

Still open, not this slice:

- A firm-wide list of charges (point 17). The sums of the charges across a Tenant, per currency, per Adviser and per Customer, are fee income ([fee-income-report.md](fee-income-report.md); accepted 2026-12-10, landed 2026-12-10); a list with one row per charge stays open
- GST on the advisory fee, as an item of its own (point 13)
- A minimum fee (Q4); a billing period per Tenant
- The fee sweep (roadmap §6)
- Telling a Customer that a fee is unpaid; selling to pay it
- A refund flow; a partial waiver
- Fee plans per Customer, householding (roadmap §6)

---

## 12. Changes to other docs

Made when this spec was accepted (2026-12-02):

[advisory-fee-accrual.md](advisory-fee-accrual.md) (R16, R32: a row gains its charge, not a Transaction; R21: the run's two further steps and counts; R25: the meaning of `accruedAdvisoryFee`; R26, R28: the new fields and filters; R31: the fee is posted by this spec; "Still open"), [trade-fees.md](trade-fees.md) (§2 Out: the standalone `Fee` type and fee kind `Advisory` exist; R18: a fee detail of kind `Advisory` names a charge and no schedule; R20: the type `Fee` has a `Fee` leg and no `Principal` leg; §5, §6), [posting.md](posting.md) (the type `Fee`; R9: available cash less the unpaid fee), [transaction-source.md](transaction-source.md) (kind `AdvisoryFeeRun` (12) in §4.1; R10: thirteen names), [custody-modes.md](custody-modes.md) (the matrix row `Fee`), [withdrawals.md](withdrawals.md) (R21: the message; R35: the definition; R36: the writes that count the unpaid fee and those that do not; R37: the messages), [orders.md](orders.md) (R12: available cash and the message; R36: a fill is checked against reserved cash alone; R39; R44: withdrawable cash), [internal-transfers.md](internal-transfers.md) (R10), [fx-conversions.md](fx-conversions.md) (the from side and the quote), [adjustments.md](adjustments.md) and [adjustment-review.md](adjustment-review.md) (R9; R4, R9: a negative amount counts the unpaid fee; a wrong fee is given back with an adjustment), [deposit-matching.md](deposit-matching.md) (R30: an undo match counts it; a deposit is never refused for it), [bank-returns.md](bank-returns.md) (R3: a recall does not count it), [portfolios.md](portfolios.md) (R8, R11: `V` and the plan's cash start from available cash less the unpaid fee; R18: a `Fee` Transaction is outside the trade lock), [rebalances.md](rebalances.md) (R16: a buy wave at or below 0; no rebalance starts for an unpaid fee), [account-closure.md](account-closure.md) (R5: the refusal; R11: a closing account is not billed or collected; §2 Out: the fee step stays roadmap AF3), [accounts.md](accounts.md) (R23: `unpaidAdvisoryFee`, the new `availableCash`, `withdrawableCash` and `accruedAdvisoryFee`; R17: the filter), [bank-reconciliation.md](bank-reconciliation.md) (R10 and the kinds list: `AdvisoryFees` (22)) and [trade-settlement.md](trade-settlement.md) (R25: a second fee item beside `TradeFees`), [reports.md](reports.md) (§9.1: a `Fee` Transaction in the Customer Transactions Report), [outside-date-booking.md](outside-date-booking.md) (R38: a `Fee` Transaction keeps the platform time), [interest-run.md](interest-run.md) (R16: a `Fee` leg counts in the day balance, note), [tax-year-events.md](tax-year-events.md) and [income-summary.md](income-summary.md) (a `Fee` Transaction gives no event and no item, note), [valuation-run.md](valuation-run.md) (§11: the inactive Instrument gap now costs fee, note), [bff-adviser-portal.md](bff-adviser-portal.md) (§8.3: the `/accounts` and `/fees` rows name this spec; no prefix added), [api-design.md](../api-design.md) (§3.1 the permission row; §6 the charges row; §7.6 the three routes, the account fields and the filter, the cash invariant "Cash that may leave"; §7.9 the run fields; the Transaction type; change log), [domain-model.md](../domain-model.md) (§8.29 the charge; `TransactionType`, `FeeKind`, the source kind, `AvailableCash`, the reconciliation kind), [database-design.md](../database-design.md) (§11.25 and the change log), [glossary.md](../glossary.md) (the review terms become accepted; "Available cash", "Withdrawable cash", "Fee kind", "Fee detail", "Advisory fee", "Advisory fee accrual" and "Advisory fee run" gain their notes), [function-plan.md](../function-plan.md) §5 (the fees line), [features/README.md](README.md) row status, [README.md](../README.md) (the roadmap row), [future-plans.md](../future-plans.md) (§1 step 4: its second item; "GST on advisory fees"), and [advisory-fee-roadmap.md](../roadmaps/advisory-fee-roadmap.md) (Q1, Q4, Q5, Q9 and Q10 move to decided; Q3 answered with a new item for GST in §6; §4.1, P5 and AF2 corrected as "Found while writing" says; AF3 no longer decides the rows of R6 alone; §8 row).

---

## 13. Suggested commits

Removed when the slice landed (2026-12-02). The commits are in git.

---

## 14. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/advisory-fee-collection.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-02 | [advisory-fee-at-closure.md](advisory-fee-at-closure.md) | §2 Out and "Still open": the fee at a closure is that spec. R6: the two kinds of rows that are never billed. R21: the refusal is removed and replaced by the fee step. R22: a waiver by a closure (note). R23, R24: a third trigger, which the job and the manual run do not use. R28: `billable`. R30: `accountId` and the `billingDate` of a closure run |
| 2026-12-02 | [adviser-portal-advisory-fees.md](../adviser-portal/adviser-portal-advisory-fees.md) | §2 Out, §9, "Still open": the Adviser Portal pages; the label of `AdvisoryFees` |
| 2026-12-02 | [customer-portal-advisory-fees.md](../customer-portal/customer-portal-advisory-fees.md) | §9, "Still open": the Customer Portal rows |
| 2026-12-02 | [back-office-advisory-fees.md](../backoffice/back-office-advisory-fees.md) | §9, "Still open": the Back Office run section |
| 2026-12-05 | [account-performance.md](account-performance.md) | R32: how the performance of an account reads a `Fee` leg of kind `Advisory` |
| 2026-12-06 | [transaction-create-routes.md](transaction-create-routes.md) | R14: the refusal on `POST /transactions` is removed with that route; §7, §8 and §8.2 follow |
| 2026-12-10 | [fee-income-report.md](fee-income-report.md) | R5: the times of a charge give its unpaid part at a past day. R31: the fees taken to date of the Fee Income Report. "Still open": the sums across a Tenant. Accepted, not landed |
| 2026-12-25 | [managed-funds.md](managed-funds.md) | R23: a fund account is never billed or collected. R31: the item `AdvisoryFees` is about the Customers' pool. Accepted and landed |
| 2026-12-26 | [fund-charges.md](fund-charges.md) | R10, R11, R14: the type `Fee` on a fund account, with the fee kinds `Management` and `FundExpense`; `Advisory` stays on an Account of a Customer. Accepted, landed 2026-12-26 |
