---
title: "Fund tax: the income attributed to each unit holder, and the tax of a quarter"
status: accepted
language: en
owner: ""
created: 2026-12-28
last_updated: 2027-01-02
related:
  - ../roadmaps/managed-fund-roadmap.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../adr/0022-derived-cost-restated-in-place.md
  - ../adr/0023-accounts-of-a-managed-fund.md
  - ../function-plan.md
  - managed-funds.md
  - fund-valuation.md
  - fund-units.md
  - fund-dealing.md
  - fund-charges.md
  - fund-pricing-errors.md
  - fund-income.md
  - valuation-run.md
  - interest-run.md
  - customers.md
  - due-diligence-entities.md
  - account-performance.md
  - customer-statement.md
  - performance-report.md
  - funds-under-management-report.md
  - custody-modes.md
  - tax-year-events.md
  - deposit-matching.md
  - bank-returns.md
  - bank-reconciliation.md
  - withdrawals.md
  - account-closure.md
  - outside-date-booking.md
  - period-close.md
  - compliance-role.md
  - fund-tax-statements.md
  - fund-update.md
  - fund-limits.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
---

# Fund tax: the income attributed to each unit holder, and the tax of a quarter

Item **MF9** of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md), step 9 of its §9: "the tax of each unit holder". It writes the roadmap's **Q16** and **Q18** as rules and the points of the item's "Also decide", and it answers what four specs before it left to it: [fund-valuation.md](fund-valuation.md) (MF2) R30, [fund-dealing.md](fund-dealing.md) (MF4) R46, [fund-pricing-errors.md](fund-pricing-errors.md) (MF7) R46 and [fund-income.md](fund-income.md) (MF8) R32. MF1 to MF8 are accepted and landed.

After MF8 the platform stores, for each day of a fund that the firm states is a multi-rate PIE, what the fund earned: one taxable amount and two sums of credits. Nothing says whose income that is, no tax is worked out, and no Customer has a rate for it.

This slice adds the three things the tax of a fund needs. The **investor rate notice**: the rate a Customer told the firm, on the Customer's tax profile, with the day it was told. The **fund attribution** of each day: the taxable amount and the credits of the day, shared among the Accounts on the unit register by the units each held at the end of the day before. And the **fund tax quarter**: for each quarter, one **unit holder tax line** per Account with the tax at the rate of its Customer, the credits used against it, and what is left. What is left is taken by cancelling units at the price of a pricing day, or given by issuing units when it is below 0. A unit holder who holds no unit by then is taxed at 0% and returns the income themselves. What the fund then owes Inland Revenue is a line of its net asset value until a TenantAdmin records the bank's line that paid it.

It is the first tax that the platform works out for a person by the day, and the first that writes to the Accounts of Customers for a fund.

New: the tables `CustomerInvestorRateNotices`, `FundAttributions`, `FundAttributionLines`, `FundTaxQuarters` and `FundTaxLines`, and changes to seven tables (one script); two reasons of a register line; two kinds of a Transaction source; two kinds of line of a fund valuation; one match method of a statement line; two kinds of deal of a pricing error; an attribution step and a tax step in the valuation run; the routes of §8; seven glossary terms. No permission, Transaction type, domain event, catalog report, port, job, queue, AppHost resource or setting of a host. No change to a portal, a BFF allow-list, a seed or the simulator.

**Status is `accepted`** (2026-12-28), landed 2026-12-28. It is a build contract. Where the code and its tests are: §13. The thirty-three points of §11 were confirmed as recommended, and with them the answers Q16, as far as the rate, and Q18 of the roadmap. The docs listed in §12 were changed with the acceptance; the row marked "with the code" when it landed. What building it found is in §11, "Found while building".

Nothing in this spec says that a fund is a portfolio investment entity, that a rate is the prescribed investor rate the Income Tax Act 2007 gives a person, that the platform's figure is the tax the Act asks of the fund, or that a firm which uses it meets the law (roadmap P9). The platform works out a figure from what the firm stated, from what a Customer told the firm and from its own books. It files nothing and pays nothing. §11 names what was read and what was not.

---

## 1. Summary

| | After MF8 | After this slice |
| --- | --- | --- |
| The rate of a Customer for the income of a fund | None. The tax profile has a rate for withholding only ([interest-run.md](interest-run.md) R2) | Investor rate notices on the tax profile: a rate and the day it was notified, kept as rows (R4, R5) |
| A Customer who notified none, whose IRD number is not held, or who is overseas | — | 28% (R6) |
| Whose income the income of a day is | Nobody's | One fund attribution per fund and day, with a line per Account: its share by the units it held at the end of the day before (R9 to R11) |
| The tax of a unit holder | — | One unit holder tax line per Account and quarter: `rate × attributed amount`, to the cent (R14, R15) |
| The foreign tax of the fund | Summed for the day, not used | Used against the tax of the same unit holder, up to that tax; what is left is carried to the later quarters of the tax year and lost at its end (R16) |
| The imputation credits of the fund | Summed for the day, not used | Used in full. More credits than tax gives units (R16) |
| A loss | The loss of its day | Attributed as income is. A net loss of a quarter gives units (R15, R20) |
| How the tax reaches the unit holder | — | Units are cancelled at the unit price of a pricing day after the quarter; a credit issues units (R19 to R23) |
| A unit holder who left | — | Holds no unit when the tax is applied: 0%, nothing is cancelled, and the line says so (R21) |
| A company | — | Notifies 0%: no tax, and the income and the credits are its own to return (R17) |
| A quarter with a day of income that is not complete | — | Held until a TenantAdmin releases it (R18) |
| What the fund owes Inland Revenue | — | A liability line of the fund valuation, and reserved cash of the fund, until the payment is recorded (R27 to R29) |
| Paying it | — | The firm pays from the fund's bank account, outside the platform. A TenantAdmin names the bank's line (R29) |
| The return of an account | — | Units cancelled for tax are a flow out, as tax withheld is (R31) |
| A unit holder with no IRD number after six weeks | — | Marked on a list. The platform closes nothing (R8) |

The rule that distinguishes this slice: **the tax is taken from each unit holder's own units and never from the price.** The fund owes Inland Revenue exactly what the cancelled units were worth, so the price of the day after is the price it would have been, and nobody pays the tax of another (roadmap Q15).

### 1.1 Worked example

The fund is the `North Balanced Fund` of [fund-income.md](fund-income.md) §1.1: base currency NZD, prices and units to 4 decimals, pricing days Monday to Friday. Here its tax settings state `multiRatePieFrom` 2027-12-29, so its first quarter has three days: Wednesday 2027-12-29 to Friday 2027-12-31, in tax year 2028. All figures are invented and are worked out here once; they are the numbers of the tests (roadmap P11).

The unit holders, each with one Custodial account in NZD, and what the tax profile of each says when the quarter is worked out:

| Unit holder | Kind of holder | Units at the end of 12-28 | IRD number held | Latest notice on or before 12-31 | Rate of the quarter (R6) |
| --- | --- | --- | --- | --- | --- |
| A | Individual | 400,000.0000 | Yes | 28%, notified 2027-11-10 | 28%, `Notified` |
| B | Individual | 200,000.0000 | Yes | 17.5%, notified 2027-11-10 | 17.5%, `Notified` |
| C | Individual | 120,000.0000 | Yes | 10.5%, notified 2027-12-30 | 10.5%, `Notified` |
| D | Company | 80,000.0000 | Yes | 0%, notified 2027-11-12 | 0%, `Notified` |
| E | Individual | 200,000.0000 | Yes | None | 28%, `NotNotified` |

C's notice was recorded on the second day of the quarter and holds for the whole quarter (R6). On Wednesday 12-29, before the cut-off of Thursday, an Adviser enters a redemption of all the units of E. Its pricing day is 12-30; it is dealt in the run of Saturday 2028-01-01, and its register line is dated 12-30 ([fund-dealing.md](fund-dealing.md) R19). So 1,000,000.0000 units are on issue at the end of 12-28 and of 12-29, and 800,000.0000 at the end of 12-30.

What [fund-income.md](fund-income.md) stored for the three days, and the attribution of each:

| Day | Taxable amount | Imputation credits | Foreign tax credits | Units on issue at the end of the day before | A | B | C | D | E |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Wed 12-29 | 5,000.00 | 350.00 | — | 1,000,000 | 2,000.00, imputation 140.00 | 1,000.00, 70.00 | 600.00, 42.00 | 400.00, 28.00 | 1,000.00, 70.00 |
| Thu 12-30 | −800.00 | — | — | 1,000,000 | −320.00 | −160.00 | −96.00 | −64.00 | −160.00 |
| Fri 12-31 | 300.00 | — | 400.00 | 800,000 | 150.00, foreign tax 200.00 | 75.00, 100.00 | 45.00, 60.00 | 30.00, 40.00 | No line |

The run of Sunday 2028-01-02 stores the fund valuation, the income and the attribution of 12-31. Every day of the quarter is then attributed, and the same run works out the fund tax quarter:

| | A | B | C | D | E |
| --- | --- | --- | --- | --- | --- |
| Attributed amount | 1,830.00 | 915.00 | 549.00 | 366.00 | 840.00 |
| Rate | 28% | 17.5% | 10.5% | 0% | 28% |
| Tax | 512.40 | 160.13 | 57.65 | 0.00 | 235.20 |
| Foreign tax credits attributed | 200.00 | 100.00 | 60.00 | 40.00 | — |
| Foreign tax credits used | 200.00 | 100.00 | 57.65 | — | — |
| Foreign tax credits carried forward | — | — | 2.35 | — | — |
| Imputation credits used | 140.00 | 70.00 | 42.00 | — | 70.00 |
| Net tax | **172.40** | **−9.87** | **−42.00** | 0.00 | 165.20 |

How the lines are worked out:

- **A.** 1,830.00 × 0.28 = 512.40. The foreign tax of 200.00 is below the tax and is used in full; then the imputation credits: 512.40 − 200.00 − 140.00 = 172.40 to take.
- **B.** 915.00 × 0.175 = 160.125, which is 160.13. 160.13 − 100.00 − 70.00 = −9.87: the credits are more than the tax, and the difference is B's.
- **C.** 549.00 × 0.105 = 57.645, which is 57.65. Foreign tax is used only up to the tax: 57.65 of the 60.00, and 2.35 is carried to the last quarter of tax year 2028. The imputation credits have no such limit: 57.65 − 57.65 − 42.00 = −42.00.
- **D.** A company notifies 0%. No tax is worked out. Its income of 366.00, its foreign tax of 40.00 and its imputation credits of 28.00 are its own to return.
- **E.** With no notice the rate is 28%: 840.00 × 0.28 = 235.20, less 70.00 of imputation credits.

The quarter is `Ready`. The first pricing day after it is Monday 2028-01-03. The run of Wednesday 01-05 publishes its price, 1.0420, deals its instructions and then applies the tax, with register lines dated 01-03:

| | Held | Value at 1.0420 | Outcome | Units | Amount for Inland Revenue |
| --- | --- | --- | --- | --- | --- |
| A | 400,000.0000 | 416,800.00 | `UnitsCancelled` | 172.40 ÷ 1.0420 = 165.45105…, rounded up: 165.4511 | 172.40 |
| B | 200,000.0000 | 208,400.00 | `UnitsIssued` | 9.87 ÷ 1.0420 = 9.47216…, rounded down: 9.4721 | −9.87 |
| C | 120,000.0000 | 125,040.00 | `UnitsIssued` | 42.00 ÷ 1.0420 = 40.30710…, rounded down: 40.3071 | −42.00 |
| D | 80,000.0000 | 83,360.00 | `ZeroRated` | — | 0.00 |
| E | 0 | 0.00 | `Exited` | — | 0.00 |

E holds no unit, so the tax of 235.20 is not below the value of what E holds: E is exiting, the rate applied is 0%, and nothing is cancelled. The line keeps what was attributed, 840.00 with 70.00 of imputation credits, for E's own return.

The fund tax quarter is `Applied` with `appliedDay` 2028-01-03 and `taxPayable` 172.40 − 9.87 − 42.00 = **120.53**. The units on issue at the end of 01-03 are 800,000 − 165.4511 + 9.4721 + 40.3071 = 799,884.3281. The fund valuation of 01-04 has a `TaxPayable` line of 120.53, and 120.53 of the fund's cash is reserved. The quarter shows `paymentDueOn` 2028-01-31.

On 2028-01-20 the firm pays 120.53 to Inland Revenue from the fund's bank account, in its bank's own channel. The debit line reaches the platform as `Unmatched` with `UnknownPayment`. TenantAdmin A sends `POST /managed-funds/{id}/tax-payments` with the line and 120.53 of the quarter: a `TransferOut` of 120.53 is posted on the fund's account in NZD, the line is `Matched`, and from that day's fund valuation the `TaxPayable` line is gone.

Who reads what:

| Who asks | Route | Answer |
| --- | --- | --- |
| Adviser of C | `POST /users/customers/{id}/tax-profile/investor-rate-notices` `{ "ratePercent": 10.5, "notifiedOn": "2027-12-30" }` | 201 |
| Adviser of D, a company | The same with `ratePercent` 28 | 400 `errors.RatePercent`, `RatePercent must be 0 for a company.` |
| TenantAdmin | `GET /managed-funds/{id}/attributions/2027-12-31` | 200: 800,000 units, 300.00 attributed, four lines |
| TenantAdmin | `GET /managed-funds/{id}/tax-quarters/{quarterId}/lines` | Five lines, each with the figures above |
| TenantAdmin | `GET /managed-funds/{id}/unit-holder-tax-details` | Each Account with the rate a quarter would use now, and whether an IRD number is overdue |
| Adviser of A, and A | `GET /accounts/{accountId}/fund-tax-lines` | The line of A, once the quarter is applied |
| ComplianceOfficer, SystemAdmin | The reads under `/managed-funds` | 200 |
| Adviser, Customer | A route under `/managed-funds` | 403 |
| TenantAdmin of another Tenant | Any of them | 404 |

What the example shows:

- **Every figure can be checked from the reads.** A day shows the units it divided by; a line shows its share of each day's sum, its rate, each credit and what was done.
- **Three people with the same income pay three taxes, and the price does not move.** 120.53 of value leaves with the units that were cancelled and issued, and the fund owes exactly that.
- **Foreign tax is limited and imputation credits are not.** C loses nothing yet: 2.35 waits for the next quarter. At the end of March what is still unused is lost.
- **A rate notified inside the quarter holds for the whole quarter**, and one notified after its last day for the next.
- **Leaving is not taxed by the fund.** E gets no entry. The income is E's to return, and the line is what the firm tells E.

---

## 2. Scope

**In**

- Domain: `InvestorRateNotice` and `PrescribedInvestorRates`; `FundAttribution` and `FundAttributionLine`; `FundTaxQuarter` and `FundTaxLine` with their statuses, bases and outcomes; `FundTaxRules`: the quarter of a day, the share of a day, the rate of a quarter, the tax and the credits of a line, the exit test and the units of a line; `attributedThrough` on a managed fund; two reasons of a register line; two kinds of a Transaction source; two kinds of line of a fund valuation.
- Application: the commands and queries of §7 under `src/Application/ManagedFunds/Tax/` and, for the notices, `src/Application/Interest/TaxProfiles/`; the attribution step and the tax step of the valuation run.
- Database: one script (§6).
- HTTP: the routes of §8.
- Tests: §10, with the cross-tenant 404, and the worked example of §1.1 as fixed numbers.

**Out**

- The statement of a tax year for a unit holder, the notice to a unit holder who left, the return of a quarter and the investment income information for Inland Revenue: MF10. The IRD number itself is still not stored (roadmap Q16; [interest-run.md](interest-run.md) R2).
- Filing and paying. The firm files its returns and pays Inland Revenue itself (roadmap §7). The platform sends no payment to Inland Revenue and has no connection to it.
- Pages in the Adviser Portal, the Customer Portal and the Back Office, tax settings and notices in a seed: a portal spec of this item (roadmap §9). The routes of this slice are called from Scalar and from tests.
- The return of a fund after tax: MF11. The investor tests of a PIE, which look at who holds how much: MF12.
- Any other option of the Act: the exit calculation option, provisional tax, a voluntary payment of tax when a unit holder leaves (section HM 45), a distribution adjusted for tax, a payment required from the unit holder (roadmap P8, §7).
- A check of a notified rate against the income of the person. The platform does not know it, and Inland Revenue checks the rate in the person's own assessment (section HM 36B).
- A rate that the Commissioner gives the fund for a person (section HM 60B) as a kind of its own. The firm records it as a notice.
- A proxy, a notified foreign investor, a transitional resident, a new resident's choice under section HM 57B, and the kinds of trustee that Schedule 6 tells apart. The platform offers a trust every rate and checks none.
- Tax on income that no unit holder has an interest in: the income of a day with no unit on issue, and the last decimals that the shares of a day leave over (section HM 37 treats the fund as the sole investor, at 28%). The platform shows the amount and works out no tax on it.
- A fee charged to one unit holder's own account as a member of the fund, which section HM 36 takes off that person's amount. The fund charges no such fee: its charges are inside the price ([fund-charges.md](fund-charges.md) §2). The advisory fee is the firm's fee for another service and is not taken off.
- Closing the holding of a unit holder who gave no IRD number within six weeks (section HM 62(3)). The platform marks it; a person enters the redemption.
- Working days. The grace period of five working days after a quarter is not counted (roadmap Q23); R21 says what the platform tests in its place.
- Putting right an error in the tax of a past quarter (section HM 48(5) to (8)). A stored tax line is never changed, and no flow of this slice adds to it.
- The tax of a compensation for a pricing error, and of the firm's payment into a fund. Neither is a line of fund income ([fund-income.md](fund-income.md) R16), so nothing of them is attributed (R33).
- One figure per Customer who holds units of one fund in two Accounts. Each Account on the register is worked out by itself (R3).
- Working a stored day or a stored quarter out again.

---

## 3. Stories

1. As an Adviser I record the rate a Customer told me and the day they told me, so that the fund taxes them at it.
2. As a TenantAdmin I read, for each day, how the income of a fund was shared among its unit holders, so that I can check a share by hand.
3. As a TenantAdmin I read the tax of a quarter line by line, with the rate, each credit and the units that were cancelled or issued.
4. As a TenantAdmin I release a quarter that rests on a day of income that is not complete, with my reason, after the firm's tax adviser has looked at it.
5. As a TenantAdmin I see what the fund owes Inland Revenue and by when, and I record the bank's line once the firm has paid.
6. As a TenantAdmin I see which unit holders are taxed at 28% because they notified no rate, and which have given no IRD number after six weeks.
7. As an Adviser I read the tax lines of a Customer's Account, so that I can explain a cancellation of units.
8. As a Customer I read the same lines of my own Account.
9. As a ComplianceOfficer I read the attributions, the quarters and their lines, and write nothing.
10. As the author of MF10 I find one stored line per Account and quarter, and one attribution line per Account and day, to sum for a tax year.

---

## 4. Rules

### 4.1 Access and words

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission. The reads of R38 to R40 take `managed-funds.read` (SystemAdmin, TenantAdmin, ComplianceOfficer; [managed-funds.md](managed-funds.md) R1). The writes of R18 and R29 take `managed-funds.manage` (TenantAdmin). An Adviser and a Customer hold neither → 403. The routes of the tax profile (R5, R37) take `customers.manage` or `customers.manage-own` with the scope of every route under `/users/customers`, and `GET /users/me/tax-profile` takes `users.me` ([interest-run.md](interest-run.md) R1, R5). `GET /accounts/{accountId}/fund-tax-lines` (R41) takes `accounts.read` with the Account's scope: a TenantAdmin and a ComplianceOfficer any Account of the Tenant, an Adviser the Accounts of assigned Customers, a Customer their own. Missing or dead Bearer → 401, never 302. A disabled current Tenant → 403. A fund, a quarter, a Customer or an Account of another Tenant, outside the scope, or unknown → 404, not 403. A TenantAdmin, an Adviser, a ComplianceOfficer and a Customer name no Tenant: a `tenantId` in a query or a body → 400. A SystemAdmin reads the fund of any Tenant by its id. Path ids and JSON ids are PublicId; `{date}` is a day as `yyyy-MM-dd`. |
| R2 | **Who does what** (roadmap Q20). An Adviser records an investor rate notice for their own Customers, and a TenantAdmin for any Customer of the firm: whoever may write the tax profile. One person is enough, as for the rest of the profile ([interest-run.md](interest-run.md) §11 point 4). The `worker` attributes each day, works out each quarter and applies its tax. A TenantAdmin releases a held quarter and records the payment of a quarter, each by one person. A ComplianceOfficer and a SystemAdmin read. A Customer reads their own profile and their own tax lines and writes nothing (roadmap P10). No role is added. |
| R3 | **Words** (roadmap Q24). An **investor rate notice** is the record that a Customer told the firm a rate for the income of a multi-rate PIE, with the day they told it. The **fund attribution** of a day is the stored record of how the *taxable amount* and the credits of one *fund income* were shared among the unit holders; an **attribution line** is the share of one Account. A **fund tax quarter** is the stored record of the tax of one managed fund for one quarter; a **unit holder tax line**, or tax line for short, is the part of one Account in it. A unit holder is **exiting** for a quarter when the test of R21 says that the fund does not tax them for it. **Tax payable** is what a fund owes Inland Revenue for an applied quarter, and a tax receivable what Inland Revenue owes the fund. For this slice **the unit holder is the Account**: the unit register names an Account ([fund-units.md](fund-units.md) R16), and each Account is attributed, taxed and tested by itself, at the rate of its Customer. "Prescribed investor rate", "notified investor rate", "zero-rated investor" and "exit period" are words of the Income Tax Act 2007. The platform stores what a Customer notified and claims with it no more than that (roadmap P9). An investor rate is not the *RWT rate* of the same profile, which is for interest and dividends paid to the Customer. |

### 4.2 The rate of a unit holder

| ID | Rule |
| --- | --- |
| R4 | **Investor rate notice** (roadmap Q16). The tax profile of a Customer ([interest-run.md](interest-run.md) R2) gains a list of investor rate notices. A notice has `ratePercent`, `notifiedOn` (the day the Customer told the firm), and the person and the time of the record. A notice is never changed or deleted: a new one is recorded. The **latest notice on a day** `t` is the one with the latest `notifiedOn` on or before `t`, and among several of one day the one recorded last. The profile is not otherwise changed: its three attributes, its one write and its `rowVersion` are as they were, and a notice moves no `rowVersion`. This refines the roadmap, which named two fields on the profile: two fields keep only the last rate, and R6 needs the rate as it was at the end of a quarter. |
| R5 | **Record a notice.** `POST /users/customers/{customerId}/tax-profile/investor-rate-notices` with `ratePercent` and `notifiedOn` → 201 `{ "id" }` with `Location`. `ratePercent` is one of `0`, `10.5`, `17.5` and `28` (else 400 `errors.RatePercent`), and one that the kind of holder of the Customer's due diligence record may notify, by the table below (else 400 `errors.RatePercent`, for a company `RatePercent must be 0 for a company.`, for an individual `RatePercent must be 10.5, 17.5 or 28 for an individual.`). `notifiedOn` is a day on or before the platform's UTC date (else 400 `errors.NotifiedOn`, `NotifiedOn cannot be after today (UTC).`). The profile must have `taxResidency` `NewZealand` (else 400 `errors.RatePercent`, `An overseas customer is taxed at 28%.`) and `irdNumberHeld` `true` (else 400 `errors.RatePercent`, `A rate can be notified only when the IRD number is held.`); a profile that was never saved reads as `NewZealand` and `false`. A body with `tenantId`, `customerId` or `id` → 400. A Disabled Customer may have a notice recorded. No `Idempotency-Key` and no `rowVersion`: a repeat stores a second notice of the same rate, which changes nothing. A day in the past is allowed: the firm records the day it was told, and a quarter that is already worked out does not change (R14). |
| R6 | **The rate of a quarter.** For a quarter with the last day `to`, the rate of a Customer is the first row of the table below that applies, with the profile as it is when the quarter is worked out (R14) and the notices as they are then. It is one rate for every day of the quarter: the Act lets a fund apply a notified rate from "the first day of the calculation period in which the multi-rate PIE receives the notice", and asks for one way for all investors (§11). So a notice with a `notifiedOn` inside the quarter holds from its first day, and one with a later `notifiedOn` holds from the next quarter, also when it is recorded before the tax is worked out. The line stores the rate, its basis and the notice it read. |
| R7 | **Constants, and no check** (roadmap P1). The four rates and the default of 28% are constants in Domain (`PrescribedInvestorRates`), as the withholding rates are ([interest-run.md](interest-run.md) R4), and change only with an amendment to this spec. Source: Schedule 6 table 1 and section HM 60(6) of the Income Tax Act 2007, as at 4 September 2026 (§11). The platform does not know a person's taxable income and does not check a notified rate against anything: the rate is the Customer's to state, the Act makes a rate that is too low the person's own matter, and Inland Revenue checks it (§11). The table of R5 is the one check: it follows who may have which rate at all. A later change of the kind of holder changes no notice. |
| R8 | **The IRD number, and six weeks.** The platform still stores no IRD number; it reads `irdNumberHeld`. The Act asks a unit holder to give the fund their number "within 6 weeks of the date on which they become an investor", and treats the holding of one who does not as closed. The platform marks it and closes nothing (roadmap P1): the list of R38 gives, for each Account that holds units, `becameUnitHolderOn` (the day of the `Issue` line that last took the units of the Account from 0 to above 0), `irdNumberDueBy` (42 calendar days after it) and `irdNumberOverdue`, which is `true` when the profile is `NewZealand`, `irdNumberHeld` is `false` and the platform's UTC date is after `irdNumberDueBy`. An application is not refused for a missing number: the Act gives the six weeks. What the firm does with an overdue unit holder, a redemption of all the units among it, is the firm's. |

Who may notify which rate (R5), and the rate of a quarter (R6):

| Kind of holder of the due diligence record | Rates a notice may have |
| --- | --- |
| `Individual`, and a Customer with no record | 10.5, 17.5, 28 |
| `Company` | 0 |
| `Trust` | 0, 10.5, 17.5, 28 |

| The profile when the quarter is worked out | Rate | Basis |
| --- | --- | --- |
| `taxResidency` is `Overseas` | 28 | `NonResident` |
| `irdNumberHeld` is `false` | 28 | `NoIrdNumber` |
| A latest notice on `to` exists | Its `ratePercent` | `Notified` |
| Otherwise | 28 | `NotNotified` |

### 4.3 The attribution of a day

| ID | Rule |
| --- | --- |
| R9 | **One record per fund income.** A fund attribution is stored for every day that has a fund income ([fund-income.md](fund-income.md) R7), in order, without a gap. A fund with tax settings has `attributedThrough`: the last day a fund attribution is stored for, `null` before the first. The next day is the day after it, or `multiRatePieFrom` when it is `null`. It only moves forward, one day with each attribution, and it is never after `incomeThrough`. It stops at the last PIE day of the fund ([fund-limits.md](fund-limits.md) R25; accepted 2026-12-29, landed 2026-12-29). |
| R10 | **Whose income** (roadmap P6). The income of day `d` is attributed to the Accounts on the unit register by the units each held **at the end of `d − 1`** ([fund-units.md](fund-units.md) R14), out of the units on issue at the end of `d − 1`. They are the units that the price of `d` divides the net asset value by ([fund-units.md](fund-units.md) R21): a unit holder who redeems with the pricing day `d` is paid a price that has the income of `d` in it and is attributed it, and one who applies with the pricing day `d` buys in after it and is not. The register at the end of `d − 1` is complete when the day is attributed: the fund income of `d` is stored after the fund valuation of `d`, which is stored only when the dealing of `d − 1` is done ([fund-units.md](fund-units.md) R35), and no register line is dated before the latest pricing day that has a unit price record ([fund-units.md](fund-units.md) R15). An Account with no unit at the end of `d − 1` has no line. |
| R11 | **The amounts.** With `U` the units on issue at the end of `d − 1` and `u` the units of an Account then, each of the three figures of the fund income of `d` is shared: `amount = Round(taxableAmount × u ÷ U, 8, AwayFromZero)`, `imputationCredit = Round(imputationCredits × u ÷ U, 8, AwayFromZero)` and `foreignTaxCredit = Round(foreignTaxCredits × u ÷ U, 8, AwayFromZero)`. An `amount` below 0 is the Account's share of the tax loss of the day. The record stores `U`, the three figures it shared, the sums of its lines, and `unattributedAmount = taxableAmount − the sum of the amounts`: the last decimals that the rounding leaves, or the whole taxable amount when `U` is 0 and the day has no line. The platform works out no tax on an unattributed amount (§2). No fee is taken off a share: the fund charges none to one unit holder (§2). |
| R12 | **Stored once, never changed.** Each `(fund, day)` has at most one fund attribution, and each `(attribution, Account)` at most one line, held by unique indexes. A fund attribution and its lines are never updated or deleted: not when a register line is written, not when a notice is recorded, not when a pricing error is recorded, and not when the fund is closed. The record carries the `complete` mark of its fund income ([fund-income.md](fund-income.md) R20) and attributes the figures of that income as stored, also when they leave lines out. |

### 4.4 The tax of a quarter

| ID | Rule |
| --- | --- |
| R13 | **The quarter.** A quarter is three calendar months that end on the last day of March, June, September or December, of the fund's days, which are UTC dates read as written ([fund-income.md](fund-income.md) R7). Quarter 1 of tax year `Y` is April to June of `Y − 1`, and quarter 4 is January to March of `Y`. A fund has one fund tax quarter for each quarter that has a day on or after its `multiRatePieFrom`: its `from` is the first day of the quarter, or `multiRatePieFrom` when that is later, and its `to` is the last day of the quarter. The quarters of a fund are worked out in order, and one is worked out only when the one before it is `Applied`. A fund has no fund tax quarter before it has a unit ([fund-units.md](fund-units.md) R3): its days are attributed, each to nobody (R11), and the quarters follow, in order, once the unit is set up. Without a unit there is no pricing day to apply a quarter on, so a stored one would stay `Ready` for ever. A fund with a last PIE day has no quarter after the one that day is in, and the `to` of that one is the last PIE day when it comes before the last day of the quarter ([fund-limits.md](fund-limits.md) R25; accepted 2026-12-29, landed 2026-12-29). |
| R14 | **Working it out.** A quarter is worked out when the fund's `attributedThrough` is on or after its `to`: every day of it is attributed. Until then there is no record, and the tax waits: for the fund's valuation, or for an Instrument that somebody must classify ([fund-income.md](fund-income.md) R21). In one database transaction under the lock on the fund's row, the platform stores the fund tax quarter with one tax line for each Account that has at least one attribution line dated from `from` to `to`. A line reads the Customer of the Account, the profile and the notices as they are then (R6), and the attribution lines of the Account. It stores `attributedAmount`, the sum of their `amount`, with 8 decimals; `imputationCredits` and `foreignTaxCredits`, the sums of the two credits, each rounded once to 2 decimals, half away from zero; and the figures of R15 and R16. The quarter is `Held` when a fund attribution of its days has `complete` `false` (R18), and `Ready` otherwise. A quarter with no line is stored too. From then on nothing of the lines is worked out again but the outcome of R20: a notice that is recorded later, a change of the profile and a change of the kind of holder do not reach a stored quarter. |
| R15 | **The tax.** `tax = Round(ratePercent ÷ 100 × attributedAmount, 2, AwayFromZero)`. The Act sums `rate × amount` over the days; with one rate for the quarter that is the rate times the sum, and it is rounded once. A `tax` above 0 is what the fund owes for the unit holder before credits. A `tax` below 0 comes from a net loss of the quarter and is a credit of the unit holder. |
| R16 | **The credits.** For a line with a rate above 0, in this order. **Foreign tax first, up to the tax:** `available` is `foreignTaxCreditsBroughtForward + foreignTaxCredits`, where the first is the `foreignTaxCreditsCarriedForward` of the Account's line in the quarter before, when that quarter is of the same tax year and that line did not end as `Exited` (R21), and 0 otherwise. `foreignTaxCreditsUsed = Min(available, Max(tax, 0))`. What is not used, `available − foreignTaxCreditsUsed`, is `foreignTaxCreditsCarriedForward` in quarters 1 to 3 and `foreignTaxCreditsForfeited` in quarter 4: foreign tax is never paid out, is never used against an earlier quarter, and does not pass the end of the tax year. **Then the imputation credits, in full:** `imputationCreditsUsed = imputationCredits`. `netTax = tax − foreignTaxCreditsUsed − imputationCreditsUsed`. A `netTax` above 0 is taken from the unit holder; one below 0 is given to them (R20). |
| R17 | **A rate of 0.** A line with `ratePercent` 0 has `tax` 0, uses no credit and has `netTax` 0. Its attributed amount and its two credits are the unit holder's own to return; the line shows them and nothing is carried forward. A foreign tax credit that such a line brought forward is `foreignTaxCreditsForfeited`. The platform does not tell a company that notified 0% from one that the Act zero-rates for another reason: it applies what was notified. |
| R18 | **Held, and released.** A `Held` quarter is not applied. Its lines show what was worked out from the incomplete days, which leave out the lines of income that the platform could not work out ([fund-income.md](fund-income.md) R20). `POST /managed-funds/{id}/tax-quarters/{quarterId}/release` (`managed-funds.manage`) with `reason` (trimmed, 1 to 500 characters) and `rowVersion` → 204: the quarter becomes `Ready`, with the reason, the person and the time, and the next run applies it as worked out. A quarter that is not `Held` → 400 under the empty `errors` key, `This quarter is not held.` Missing `rowVersion` → 400; stale → 409 `stale_row_version`. The platform releases nothing by itself, however long a quarter is held, and it states no amount for what is missing: what the fund earned from a holding that the platform does not work out is the firm's to settle with its tax adviser, outside the platform (§2). One person is enough: the release changes no figure. |

### 4.5 Applying the tax

| ID | Rule |
| --- | --- |
| R19 | **The tax step.** A `Ready` quarter is applied by the valuation run, in the dealing step of a pricing day `d` of the fund whose unit price is `Published` ([fund-dealing.md](fund-dealing.md) R13), after the instructions of the day are dealt and after the compensation step ([fund-pricing-errors.md](fund-pricing-errors.md) R25). The step takes every quarter of the fund that is `Ready` when it starts, in the order of their `to`, and each line of it that has no outcome, in `Id` order, each in its own database transaction with the Account row locked (R20 to R23). Then the database transaction that ends the dealing of `d`, under the lock on the fund's row, makes each of those quarters `Applied` (R24). On a day with no price the quarters wait for the next pricing day that is published. So the tax of a quarter is applied at the price of the first pricing day whose dealing runs after the quarter became `Ready`: with a run every day, the first pricing day after the quarter's last day. It is done here because the dealing step is the one place where the register of a fund moves, between the price of a day and the next day ([fund-units.md](fund-units.md) R15, R21). A release on `webapi` applies nothing; `POST /valuation-runs` is the way to apply at once. |
| R20 | **The outcome of a line.** With the Account row locked, `p` is the published price of `d`, `held` the quantity of the unit Instrument on the Account, and `value = RoundDown(held × p, dp)`, with `dp` the decimal places of the base currency. The outcome is the first row of the table below that applies. It is stored on the line with `p`, `held`, the units, the `amount` and the time, and never changes. |
| R21 | **Exiting** (roadmap Q18). A unit holder is exiting for the quarter when `Max(tax, 0)` is not below `value`: the tax the fund would owe for them is as much as what they hold is worth, or more. An Account that holds no unit when the tax is applied is always exiting, also with a net loss. The fund taxes an exiting unit holder at 0% for the quarter: `appliedRatePercent` is 0, no credit is used and nothing is carried forward, and the attributed amount and the credits of the line are the person's own to return. When the Account still holds units, all of them are cancelled and their `value` is what the fund owes Inland Revenue for the line: the Act has the fund pay "an amount equal to the value of the interest", for which the person then has a credit. The test is made once, on what the Account holds when the tax is applied, after the instructions of `d` are dealt. So a unit holder who redeemed everything in the quarter, or with a pricing day up to `d`, is exiting; one who redeems later has paid the tax of the quarter in units first. The platform counts no working day and has no grace period of its own (§2). This refines the roadmap, which named a unit holder "who redeems everything in a quarter": no redemption is read, only the holding. |
| R22 | **The units.** A `netTax` above 0 cancels `RoundUp(netTax ÷ p, unitDecimals)` units, and one below 0 issues `RoundDown(−netTax ÷ p, unitDecimals)`, with the `unitDecimals` of the settings of `d` ([fund-units.md](fund-units.md) R10). The fund owes, or is owed, the `netTax` to the cent, so a cancellation takes a little more than its worth and an issue gives a little less: no rounding costs those who stay (roadmap Q8). A cancellation is never more than `held`: the test of R21 comes first, and a line that passes it holds units worth more than its tax; when the rounding alone goes above `held`, `held` is cancelled. A cancellation of every unit that the Account holds, for the tax here or as the residual of R21, takes them as they are, also when they have more decimals than the `unitDecimals` of `d` because the firm lowered that setting ([fund-units.md](fund-units.md) R13). An issue that rounds to 0 units issues nothing, and the fund keeps the credit. |
| R23 | **In the register and the ledger.** A cancellation is a Transaction of type `UnitCancellation` on the Account with one security leg of minus the units and no cash leg, and a register line `Cancellation` with the new reason `Tax`. An issue is a `UnitIssue` with one security leg of plus the units and no cash leg, and a register line `Issue` with the new reason `TaxCredit` ([fund-dealing.md](fund-dealing.md) R21; [fund-units.md](fund-units.md) R13). Each register line has `date` = `d` and names the tax line and the Transaction, and is written in the same database transaction as the Transaction. The units count in the units on issue from the end of `d`, so in the price of the next pricing day. Each Transaction has the new source kind `FundTax` with the PublicId of the tax line, the memo `PIE tax` or `PIE tax credit`, and a unit dealing detail with the fund, the pricing day `d`, the price and the units. It is booked at the platform time, read after the lock ([fund-dealing.md](fund-dealing.md) R20), built by `Transaction.PostUnitCancellation` and `Transaction.PostUnitIssue` without the manual entry matrix; `CreatedBy` is the worker's system name. A cancellation releases cost as a `UnitCancellation` of a redemption does; an issue adds no cost, so the average cost of the holding falls. It is posted whatever the status of the Customer. No route creates either, and a hand reverse is refused: 400 under the empty `errors` key, `A cancellation or an issue of units for tax is corrected by its fund.` Neither raises `DealingInstructionDealt`, so no Unit Confirmation is made (§11, "Found while writing"). The notice of a unit holder who left is made when the quarter is applied, not when the units are cancelled ([fund-tax-statements.md](fund-tax-statements.md) R23; accepted 2026-12-28, landed 2026-12-28). |
| R24 | **Applied.** The fund tax quarter becomes `Applied` with `appliedDay` = `d`, the price, the time and the run, and its totals: the number of lines of each outcome, `unitsCancelled`, `unitsIssued`, and `taxPayable`, the sum of the `amount` of its lines. `taxPayable` above 0 is what the fund owes Inland Revenue for the quarter; below 0 it is what Inland Revenue owes the fund. Its payment (R29) is `Due` when `taxPayable` is not 0, and `None` otherwise. A quarter with no line is `Applied` with every total 0. An `Applied` quarter and its lines never change. It then raises `FundTaxQuarterApplied`, whose handler makes a Fund Exit Notice for each `Exited` line ([fund-tax-statements.md](fund-tax-statements.md) R23; accepted 2026-12-28, landed 2026-12-28). |
| R25 | **Before a waiting redemption, and below the least holding.** A cancellation for tax is not limited by the reserved units of the Account ([fund-dealing.md](fund-dealing.md) R10): the tax comes first. A `Waiting` redemption of the form `Units` is then dealt by the rule that exists: it never cancels more than the Account holds ([fund-dealing.md](fund-dealing.md) R16). A cancellation for tax does not read `minimumHoldingUnits`: what stays may be below it, and the next redemption takes it. This answers what [fund-dealing.md](fund-dealing.md) R46 left here. |
| R26 | **A failure, and the counts.** A failure while one line is applied (any exception) rolls that line back and is logged with its PublicId. The fund stops there, as at a failed instruction ([fund-dealing.md](fund-dealing.md) R22): `dealtThrough` stays, the fund is counted as failed, and the next run goes on at that line. The lines applied before it stay applied. A failure of the attribution step or of the working out of a quarter rolls back that day or that quarter, is logged with the fund's PublicId, and counts the fund as processed and failed, as a failure of its income does ([fund-income.md](fund-income.md) R25). The stored run gains four counts: `fundAttributionDays`, `fundTaxQuartersWorkedOut`, `fundTaxQuartersHeld` (of those, the ones stored as `Held`) and `fundTaxLinesApplied`. |

The outcome of a line (R20):

| When | Outcome | Entry | `amount` |
| --- | --- | --- | --- |
| `ratePercent` is 0 | `ZeroRated` | None | 0 |
| `Max(tax, 0) ≥ value` (R21) | `Exited` | With `held` above 0: every unit is cancelled. Otherwise none | `value` |
| `netTax` is above 0 | `UnitsCancelled` | Units are cancelled (R22) | `netTax` |
| `netTax` is below 0 and the units of R22 are above 0 | `UnitsIssued` | Units are issued (R22) | `netTax` |
| Otherwise | `NothingToAdjust` | None | `netTax` |

### 4.6 What the fund owes Inland Revenue

| ID | Rule |
| --- | --- |
| R27 | **Two kinds of line of a fund valuation** ([fund-valuation.md](fund-valuation.md) R30). `TaxPayable`, a liability, and `TaxReceivable`, an asset. A fund tax quarter has a line on day `e` when its `appliedDay` is before `e` and something of its `taxPayable` is outstanding at the end of `e`: its size less what was settled by the fund tax payments (R29) whose Transaction has a `bookedAt` before 00:00 UTC of `e + 1`. The kind is `TaxPayable` for a `taxPayable` above 0 and `TaxReceivable` below 0; the `amount` is what is outstanding, in NZD, so the line is `Counted` with no rate. It names the quarter and the fund's account in the base currency. So from the day after `appliedDay` the units that were cancelled and issued are out of and in the units on issue, and the net asset value counts what the fund owes for them: the price of the next pricing day is not moved by the tax. The debt counts until the payments that settle it are booked, also when the firm is late. No stored fund valuation changes. |
| R28 | **Reserved cash.** From the moment a quarter is `Applied` with a `taxPayable` above 0 until it is settled, what is outstanding of it (R29) is **reserved cash** of the fund's account in the base currency, as the amount of a fund charge payment is ([fund-charges.md](fund-charges.md) R26). So a buy order of the fund is refused while its available cash is below 0, and a fund charge is paid only from what is left. A fill and the Reversal of a broken sell do not count it ([orders.md](orders.md) R36). The check of a redemption settlement and of a compensation settlement does not take it off ([fund-dealing.md](fund-dealing.md) R25): unit holders who are owed money come first, then the tax, then the firm. |
| R29 | **Recording a payment.** The firm pays Inland Revenue from the fund's bank account, and is paid by it there, outside the platform. A **fund tax payment** is the record of one line of the fund's bank account that paid tax or brought a refund, with what it settles of each quarter. `POST /managed-funds/{id}/tax-payments` (`managed-funds.manage`) with `statementLineId`, `quarters` (1 to 20 entries `{ quarterId, amount, rowVersion }`, each quarter once) and `differenceReason` → 204. **The quarters.** Each must be `Applied` with a payment that is `Due` (else 400 under the empty `errors` key, `This quarter has no payment to record.`). `amount` is the size of what is settled, above 0, with at most 2 decimals and at most what is **outstanding** of the quarter: the size of its `taxPayable` less what earlier payments settled (else 400 `errors.Quarters`). A quarter that is settled in part stays `Due` and waits for another line; one with nothing outstanding becomes `Recorded`. Quarters that the fund owes and quarters that it is owed may be in one payment: their amounts are netted, as Inland Revenue nets them, and the net may not be 0. **The line** must be a bank statement line of an active or inactive fund bank account of this fund, in NZD, with the status `Unmatched`: for a net that the fund owes a debit line with the reason `UnknownPayment` ([bank-returns.md](bank-returns.md) R4), and for a net that it is owed a credit line of the kind `Transfer` with no `returnOf` (else 400 `errors.StatementLineId`, `This line cannot pay the tax of a fund.`). Its amount may differ from the net: the **difference** is R46. A line or a quarter of another Tenant or unknown → 404. A stale `rowVersion` of a quarter → 409 `stale_row_version`. The fund must have an Open account in NZD (else 400 under the empty `errors` key, `The fund has no open account in NZD.`). In one database transaction, with the fund account row locked: a `TransferOut` is posted on the fund's account, or a `TransferIn` for a credit line, with one `Principal` cash leg of the amount of the line, the source kind `FundTaxPayment` with the PublicId of the fund tax payment, the payment detail and the booking time of a payout ([withdrawals.md](withdrawals.md) R41), or the bank receipt detail and the booking time of a deposit ([deposit-matching.md](deposit-matching.md) R32), and the memo `PIE tax` or `PIE tax refund`; the line becomes `Matched` with the method `FundTaxPayment` and the payment; and the record is stored with the person, the time, the line, the Transaction and the amounts. The posting releases the reservation of R28 and is exempt from the available cash rule, as a payout is ([withdrawals.md](withdrawals.md) R36). The matched line carries the account and the Transaction, as the line of a fund charge payment does, and its last action is `Matched` by that person. The matched line takes no undo, and the Transaction no hand reverse: a wrong record is corrected by an adjustment, which takes two people ([managed-funds.md](managed-funds.md) R30). Nor does the bank undo it: a later recall of the credit line of a refund is `Unmatched` with `RecallNotCovered`, and a credit line that returns the debit line `Unmatched` with `UnknownReturn` ([bank-returns.md](bank-returns.md) R3, R8). Nothing is reversed, the payment stays recorded, and a person corrects the account. One person records: the line is the bank's, and what is settled is bounded by the platform's own amounts. This is one more way by which money comes into a fund that has a unit ([fund-dealing.md](fund-dealing.md) R34). |
| R46 | **The difference.** A payment to Inland Revenue seldom has the amount of the tax to the cent: interest and a penalty are paid with a late one, a return is rounded, and interest comes with a refund. The **difference** of a fund tax payment is what the line moved less the net of what it settles, both counted as money to Inland Revenue: 1.27 when 121.80 pays a tax of 120.53. Above 0 the fund paid more, or received less, than the tax; below 0 it paid less, or received more. It is stored with the payment. A difference that is not 0 needs `differenceReason` (trimmed, 1 to 200 characters; else 400 `errors.DifferenceReason`, `Give a reason for the difference of 1.27 NZD.`), and a payment with no difference takes none (400 `errors.DifferenceReason`, `This payment has no difference to explain.`). **A bound.** A debit line may settle at most 1.00 NZD more than its own amount (else 400 `errors.Quarters`, `The line is 119.00 NZD, and a payment settles at most 1.00 NZD more than its line. These amounts are 120.53 NZD.`): what is settled without money raises the unit price, and nothing of the bank shows it. What is above the bound stays outstanding. No other difference is bounded: it lowers the net asset value, or the money of the bank stands behind it. The difference reaches the net asset value of the fund on the day the payment is booked, and no earlier day. It is a line of no fund income ([fund-income.md](fund-income.md) R16), no tax of a unit holder and no fund charge; whether the fund may deduct it is a question for the fund's tax adviser. |
| R30 | **The days the Act names.** A quarter shows `paymentDueOn`, the last day of the month after its `to`, and `adjustmentDueOn`, the last day of the second month after its `to`: the Act asks for the payment "within 1 month of the end of the quarter" and for the adjustment of the unit holders' interests "within 2 months" (§11). Both are worked out on the read. The platform sends no reminder, stops nothing on either day and claims nothing of them (roadmap P9). The list of R40 has `open=true` for the quarters that are not `Applied` or whose payment is `Due`. |

### 4.7 In the other figures

| ID | Rule |
| --- | --- |
| R31 | **The return of an account** ([account-performance.md](account-performance.md) R7, R11). The security leg of a `UnitCancellation` and of a `UnitIssue` with the source `FundTax` has the effect `WithholdingTax`: an external flow, out for a cancellation and in for an issue, at the value of a security flow ([account-performance.md](account-performance.md) R9). It is tax of the Customer that the fund pays for them, as tax withheld from interest is. So the return of an account is before the unit holder's own tax, and two Customers with the same units and different rates have the same return. The movement of funds under management reads the same table and counts it as money out. `withholdingTax` sums flows out only ([account-performance.md](account-performance.md) R23), so units issued for a tax credit are in `moneyIn` and do not lower it. The words that the Customer Statement and the performance report print beside the figure name the tax of a managed fund too (R32). |
| R32 | **The statement and the tax year of a Customer.** [customer-statement.md](customer-statement.md) R22 gains two entries for a security leg with `fundTax`: "Units cancelled for tax" and "Units issued for a tax credit", each with "{units} units of {managedFundName} ({symbol}) at {unitPrice}, quarter to {to}". To the tax-year ledger the two Transactions give the events their types give today: a `UnitCancellation` is a disposal and a `UnitIssue` an acquisition, each with a `principal` of 0 ([tax-year-events.md](tax-year-events.md) R9, R10). The attributed income of a Customer is in no report of a tax year before MF10. The sum of the tax withheld is labelled "Tax withheld for you (RWT, NRWT and the tax of a managed fund)" on the Customer Statement and on the performance report, and the sentence of each about that tax names the units cancelled for the tax of a managed fund ([customer-statement.md](customer-statement.md) R20 and its statement 8; [performance-report.md](performance-report.md) R24 and its statement 8). The words change and no figure does. |
| R33 | **A pricing error** ([fund-pricing-errors.md](fund-pricing-errors.md) R46). A tax line with the outcome `UnitsCancelled` or `UnitsIssued` whose `appliedDay` is a day of a pricing error is a **deal** of that error, beside the dealing instructions of the day ([fund-pricing-errors.md](fund-pricing-errors.md) R14). It is worked out again by R22 at the correct price `q`: `correctUnits` is `RoundUp(netTax ÷ q, unitDecimals)` for a cancellation and `RoundDown(−netTax ÷ q, unitDecimals)` for an issue. `unitsShort` is `units − correctUnits` for a cancellation and `correctUnits − units` for an issue, `cashShort` is 0, and the loss follows [fund-pricing-errors.md](fund-pricing-errors.md) R16. The deal is netted into the compensation line of its Account with the others. A `correctUnits` of a cancellation is at most `held`, as in R22. `amount` and `correctAmount` of such a deal are both the size of `netTax`. A line with any other outcome is no deal, and no outcome is decided again at the correct price. The Pricing Error Notice lists such a deal with the words "Units cancelled for tax of {netTax} {currency}" or "Units issued for a tax credit of {netTax} {currency}" as its instruction, and the units on both sides; the Pricing Error Report counts the instructions and the entries for tax apart ([fund-pricing-errors.md](fund-pricing-errors.md) R38, R40). The platform works out no tax on a compensation: units issued for a pricing error are attributed income from the day after they are on the register, as any unit is, and a payment of a compensation and the firm's payment into the fund are in no fund income (§2). |
| R34 | **What an open quarter stops.** The plain close of the fund's account in its base currency ([managed-funds.md](managed-funds.md) R14) is refused, 400 under the empty `errors` key, after the refusals of [fund-pricing-errors.md](fund-pricing-errors.md) R45: `Cannot close an account while tax of the fund is not applied or not paid.` (a fund tax quarter that is not `Applied`, or whose payment is `Due`). Closing the fund needs its accounts closed, so it needs this too. Nothing else waits for the tax: the fund is valued, priced and dealt in while a quarter is held or its income waits. No rule stops the close of a Customer's account: a cancellation for tax leaves no money to arrive. |
| R35 | **Bank reconciliation.** In a run of a fund bank account ([bank-reconciliation.md](bank-reconciliation.md) R10), a cash leg with the source `FundTaxPayment` is in the ledger through a line of that account, for the whole amount of the line with its difference (R46), and makes no item, as a leg with the source `FundChargePayment` does not. The `reservedCash` of the run counts R28. Until the payment is recorded, the bank's line is an unmatched line of the account, as it is today. No item kind is added, and a run of a client money account never sees the tax of a fund: no cash of a Customer moves. |

### 4.8 In the valuation run

| ID | Rule |
| --- | --- |
| R36 | **Two steps more.** The tax step is R19, inside the dealing step. The **attribution step** comes last in step 2 of a valuation run, for each managed fund in turn, after the income of the fund ([fund-income.md](fund-income.md) R26; [fund-units.md](fund-units.md) R34). For each day from the day after `attributedThrough` (or `multiRatePieFrom`) up to the fund's `incomeThrough`, in order, in one database transaction per day under the lock on the fund's row: the platform reads `attributedThrough` again under the lock and, when the day is the next one, stores the fund attribution with its lines (R10 to R12) and sets `attributedThrough`. Then, for each quarter of the fund that can be worked out (R13, R14), in order, one database transaction stores it. A fund with no tax settings, or with settings that are pending, is skipped. The step reads local tables only and calls no outside party. There is no job, queue or run record of its own, and `POST /valuation-runs` runs both steps with the rest. The first run after the deploy attributes every day from `multiRatePieFrom` and works out the first quarter that has ended; each later quarter follows when the one before it is `Applied`, one with each pricing day. The register at the end of a past day is still what it was (R10). A fund whose `attributedThrough` has reached its last PIE day has no day to attribute; a quarter of it that can be worked out still is ([fund-limits.md](fund-limits.md) R25; accepted 2026-12-29, landed 2026-12-29). |

### 4.9 Reads

| ID | Rule |
| --- | --- |
| R37 | **The tax profile.** The item of `GET /users/customers/{customerId}/tax-profile` and of `GET /users/me/tax-profile` ([interest-run.md](interest-run.md) R5, R8) gains three fields. `investorRate`: `{ ratePercent, notifiedOn }` of the latest notice on the platform's UTC date, or `null`. `investorRates`: the rates a notice of this Customer may have (R5), lowest first. `fundTaxRate`: `{ ratePercent, basis }`, what a quarter that ended today would use (R6). `GET /users/customers/{customerId}/tax-profile/investor-rate-notices` → list envelope of every notice, the latest `notifiedOn` first, then the one recorded last: `{ id, ratePercent, notifiedOn, recordedBy, recordedAt }`; a person is `{ id, name }`. A Customer has no route for the list. |
| R38 | **The unit holders of a fund, for tax.** `GET /managed-funds/{id}/unit-holder-tax-details` → list envelope of one entry per Account whose units are not 0, sorted as the register ([fund-units.md](fund-units.md) R44): `{ accountId, accountName, customerId, customerName, kindOfHolder, units, taxResidency, irdNumberHeld, becameUnitHolderOn, irdNumberDueBy, irdNumberOverdue, investorRate, fundTaxRate }`, with the last two as in R37. Optional filters: `basis` (one or more names of R6, comma-separated; unknown → 400 `errors.Basis`) and `irdNumberOverdue` (`true` / `false`; else 400 `errors.IrdNumberOverdue`). It is the list of the firm that the roadmap asks for: who is taxed at the default, and who is overdue (R8). A fund with no unit → an empty page. An entry also carries `rateNotifiedInTaxYear`, `rateLastNotifiedOn` and `irdNumberStored`, with the filters `rateNotifiedInTaxYear`, `irdNumberHeld` and `irdNumberStored` ([fund-tax-statements.md](fund-tax-statements.md) R45; accepted 2026-12-28, landed 2026-12-28). |
| R39 | **Attributions.** `GET /managed-funds/{id}/attributions` → list envelope of `{ date, taxYear, unitsOnIssue, taxableAmount, attributedAmount, unattributedAmount, imputationCredits, foreignTaxCredits, lineCount, complete }`, newest day first. Optional filters: `from` and `to` (days, inclusive; not a date → 400 `errors.From` / `errors.To`; `from` after `to` → 400 `errors.From`), `taxYear` (an integer; else 400 `errors.TaxYear`) and `complete`. `GET …/{date}` → the item with `managedFundId`, `fundIncomeDate` (the same day), `runId` and `attributedAt`; `{date}` not a date → 400 `errors.Date`; no attribution of that day → 404. `GET …/{date}/lines` → list envelope of `{ accountId, accountName, customerId, customerName, units, amount, imputationCredit, foreignTaxCredit }`, sorted by the Customer's name, then the Account's name, then its id; optional filter `accountId`. `page` default 1, `pageSize` default 20, at most 100. |
| R40 | **Tax quarters.** `GET /managed-funds/{id}/tax-quarters` → list envelope, the latest `to` first: `{ id, taxYear, quarter, from, to, status, complete, lineCount, attributedAmount, taxPayable, appliedDay, paymentStatus, outstanding, paymentDueOn, adjustmentDueOn, rowVersion }`, with `outstanding` the size of what is left of `taxPayable` (R29), `null` until it is applied. Optional filters: `status` (one or more names, comma-separated; unknown → 400 `errors.Status`), `taxYear` and `open=true` (R30). `GET …/{quarterId}` → the item of §8.1: the fields of the list but `outstanding`, which its `payment` has, `managedFundId`, `currency` (`NZD`), `incompleteDays` (the days of the quarter whose attribution is not complete), `release` (`{ reason, by, at }` or `null`), `totals` (`{ zeroRated, exited, unitsCancelledLines, unitsIssuedLines, nothingToAdjust, unitsCancelled, unitsIssued, tax, foreignTaxCreditsUsed, imputationCreditsUsed }`, with the counts and the units `null` until it is applied), `price`, `appliedAt`, `payment` (`{ status, amount, direction, outstanding, recordedAt, records }`, with `direction` `ToInlandRevenue` or `FromInlandRevenue`, `recordedAt` the time at which nothing was outstanding any more, and `records` the fund tax payments that settled some of the quarter, the oldest first: `{ id, amount, statementLineId, transactionId, lineAmount, difference, differenceReason, quarterCount, recordedBy, recordedAt }`, with `amount` what was settled of this quarter and `quarterCount` how many quarters the payment settled), `workedOutAt`, `allowed` (`Release`, `RecordPayment`) and `rowVersion`. `complete` is `false` when a day of the quarter is not complete. `GET …/{quarterId}/lines` → list envelope sorted as R39: the line of §8.1. Optional filters: `accountId`, `outcome`, `basis`. `allowed` has `MakeExitNotices` on an `Applied` quarter, and a line carries `documents`: `{ "exitNotice": { "executionId", "status" } or null }` ([fund-tax-statements.md](fund-tax-statements.md) R25, R26, R46; accepted 2026-12-28, landed 2026-12-28). |
| R41 | **The lines of an Account.** `GET /accounts/{accountId}/fund-tax-lines` (`accounts.read`, the Account in scope) → list envelope of the tax lines of the Account in quarters that are `Applied`, the latest `to` first: the line of §8.1 with `managedFundId`, `managedFundName`, `symbol`, `taxYear`, `quarter`, `from` and `to`. It is what an Adviser and a Customer read of the tax of a fund: no other unit holder, no total of the fund and no attribution of a day. A line of a quarter that is `Held` or `Ready` is not in it: nothing was done yet. An Account that never held a unit → an empty page. The line also carries `documents` ([fund-tax-statements.md](fund-tax-statements.md) R25; accepted 2026-12-28, landed 2026-12-28). |
| R42 | **Fields on items that exist.** The fund item and its list item ([managed-funds.md](managed-funds.md) R8) gain `attributedThrough`, a date or `null`, and `openFundTaxQuarters`, a count (R30). The item of the fund tax settings ([fund-income.md](fund-income.md) R28) gains `attributedThrough`. A register line ([fund-units.md](fund-units.md) R45) may have the reason `Tax` or `TaxCredit`; it then has `dealingInstructionId` `null` and gains `fundTaxLineId`. The transaction item carries `fundTax`: `{ managedFundId, managedFundName, fundTaxQuarterId, fundTaxLineId, taxYear, from, to, outcome }` on the two Transactions of R23, and `fundTaxPayment`: `{ managedFundId, difference, differenceReason, quarters }` on those of R29, with each quarter as `{ fundTaxQuarterId, taxYear, quarter, amount }` and its `amount` above 0 for a tax and below 0 for a refund, each `null` on every other Transaction; a Transaction of R23 has its `unitDealing` with `dealingInstructionId` `null`. A line of a fund valuation of the two new kinds ([fund-valuation.md](fund-valuation.md) R26) adds `fundTaxQuarterId`, `taxYear` and `quarter`; `TaxReceivable` is sorted after `CompensationReceivable`, and `TaxPayable` last of the liabilities. On the fund's account item, `reservedCash` follows R28. The statement line item gains `fundTaxQuarterIds`, the quarters that the line settled some of, an empty list on every other line. A deal of a pricing error ([fund-pricing-errors.md](fund-pricing-errors.md) R43) may have the kind `TaxCancellation` or `TaxIssue`; it then has `dealingInstructionId` and `form` `null` and gains `fundTaxLineId`. The run item gains the four counts of R26. Whoever reads the item sees the field. |
| R43 | **A read only.** R37 to R42 write nothing, take no lock and take no `Idempotency-Key`. Whoever may read a record sees every field of it. |

### 4.10 For later items, and what stays

| ID | Rule |
| --- | --- |
| R44 | **What later items rely on, and add.** MF10 sums the attribution lines and the tax lines of a tax year for the statement of each unit holder and for the figures of the firm, makes the notice of a unit holder who left, and decides whether the IRD number is stored. MF11 reads the tax lines for the return of a fund after tax. MF12 reads the register for the investor tests, and adds a last day to the tax settings. A portal spec of this item adds the pages: the notice on the tax details of a Customer, the attribution of a day, the quarters with their lines, the release and the record of a payment, the list of R38, what a Customer reads of their own lines, and notices and an applied quarter in the rich seed. A later outcome, basis or reason of a line changes no record that is already stored. MF10 is answered: it sums the tax lines, makes the notice, shows the unattributed amount in the figures of its quarter with no tax on it, and stores the IRD number ([fund-tax-statements.md](fund-tax-statements.md) R4, R9, R23, R29; accepted 2026-12-28, landed 2026-12-28). MF11 is answered, and it refines this rule: the return of a fund after tax reads the fund attributions and the applied quarters, and no tax line, since a tax line is of one Account at that Account's rate ([fund-update.md](fund-update.md) R12, R13; accepted 2026-12-29, landed 2026-12-29). MF12 is answered: the investors of a day are read from the register, a Customer over every Account, and the last PIE day ends the attribution and the last quarter ([fund-limits.md](fund-limits.md) R11, R25; accepted 2026-12-29, landed 2026-12-29). The portal spec is answered for the Adviser Portal by [adviser-portal-fund-tax.md](../adviser-portal/adviser-portal-fund-tax.md) (accepted and landed 2027-01-01). The rich seed is answered: notices at 10.5%, 17.5% and 28%, and at least one applied quarter whose payment is left due ([rich-seed-fund-tax.md](rich-seed-fund-tax.md) R9 to R15; accepted and landed 2027-01-02). |
| R45 | **Nothing else changes.** A fund income, a fund valuation that is stored, a unit price and a fund charge are as they were. The tax profile keeps its three attributes and its withholding: an investor rate changes no tax on interest or on a dividend, and the RWT rate changes no tax of a fund. No New Zealand tax is withheld on a fund account ([managed-funds.md](managed-funds.md) R29). A fund with no tax settings, and a Tenant with no fund, see no route answer differently, except the new fields that are `null`, empty or 0. A Customer who holds no unit has no line and no entry. Period close gets no new bound: a Transaction of R23 is booked at the platform time, and one of R29 takes the booking time of a payout or of a deposit, each in an open period. No monitoring rule reads a cancellation for tax: nothing comes into or leaves the platform by it. No domain event is raised and no document is made in this slice; the event of an applied quarter and the notice it makes came with [fund-tax-statements.md](fund-tax-statements.md) (R23; accepted 2026-12-28, landed 2026-12-28). The simulator does not change: the payment to Inland Revenue is a debit line that a test or an operator adds on the control surface of the bank, as a charge of the bank is, and a refund a credit line, as a receipt is. |

Policies: none new. The reads under `/managed-funds` take `managed-funds.read`, the two writes there `managed-funds.manage`, the notices the policies of the tax profile, and the lines of an Account `accounts.read`.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `InvestorRateNotice` | entity (new, `src/Domain/Entities`, beside `CustomerTaxProfile`) | `TenantId`, `UserId`, `RatePercent`, `NotifiedOn`, `RecordedByUserId`, `RecordedAt`. `Record(profile, kindOfHolder, ratePercent, notifiedOn, by, today, now)` holds R5. No method changes one |
| `PrescribedInvestorRates` | static (new, `src/Domain/Tax`) | The four rates, `Default` (28), `For(kindOfHolder)` (the table of R5), and `OfQuarter(profile, notices, to)`, which returns the rate and its basis (R6). No I/O |
| `InvestorRateBasis` | enum (new) | `Notified = 0`, `NotNotified = 1`, `NoIrdNumber = 2`, `NonResident = 3` |
| `CustomerTaxProfile` | entity (existing) | Read, not changed. `RefusalOfInvestorRate()` gives the two refusals of R5 |
| `ManagedFund` | aggregate (MF1) | `AttributedThrough?`. `MarkAttributed(day)`: the next day only, never past `IncomeThrough` (R9) |
| `FundAttribution` | entity (new, `src/Domain/ManagedFunds`) | `TenantId`, `ManagedFundId`, `Date`, `TaxYear`, `FundIncomeId`, `UnitsOnIssue`, `TaxableAmount`, `ImputationCredits`, `ForeignTaxCredits`, `AttributedAmount`, `UnattributedAmount`, `Complete`, `LineCount`, `ValuationRunId`, `AttributedAt`, `Lines`. `From(income, unitsByAccount, …)` works out the lines and the sums (R10, R11). `long` id, no audit columns |
| `FundAttributionLine` | entity (new) | `AccountId`, `Units`, `Amount`, `ImputationCredit`, `ForeignTaxCredit` |
| `FundTaxQuarter` | aggregate (new) | `TenantId`, `ManagedFundId`, `TaxYear`, `Quarter`, `From`, `To`, `Status`, `Complete`, the release, `AppliedDay?`, `Price?`, `AppliedAt?`, the totals, `TaxPayable?`, `PaidAmount` with the sign of `TaxPayable`, `Outstanding`, `PaymentStatus`, `PaymentRecordedAt?`, `WorkedOutAt`, `RowVersion`, `Lines`. `WorkOut(fund, quarter, linesInput, …)` (R14), `Release(reason, by, now)` (R18), `MarkApplied(day, price, run, now)` (R24), `Settle(amount, now)` (R29) |
| `FundTaxPayment` | aggregate (script `0116`) | `TenantId`, `ManagedFundId`, `StatementLineId`, `TransactionId`, `Amount` (of the line, above 0 to Inland Revenue), `Difference`, `DifferenceReason?`, `RecordedByUserId`, `RecordedAt`, `Parts`. `Record(line, settlements, reason, by, now)` holds R29 and R46 and settles each quarter; `LargestShortfall` is the 1.00 of R46 |
| `FundTaxPaymentPart` | entity (script `0116`) | `FundTaxQuarterId`, `Amount` with the sign of the `TaxPayable` of the quarter |
| `FundTaxLine` | entity (new) | `AccountId`, `CustomerUserId`, `AttributedAmount`, `RatePercent`, `RateBasis`, `InvestorRateNoticeId?`, `Tax`, the six credit figures, `NetTax`, and once applied `Outcome`, `AppliedRatePercent`, `Price`, `HeldBefore`, `Units`, `Amount`, `TransactionId?`, `AppliedAt`. `Apply(held, price, unitDecimals, dp, now)` decides the outcome (R20 to R22) and changes nothing after it |
| `FundTaxQuarterStatus`, `FundTaxLineOutcome`, `FundTaxPaymentStatus` | enums (new) | `Held = 0`, `Ready = 1`, `Applied = 2`. `UnitsCancelled = 0`, `UnitsIssued = 1`, `NothingToAdjust = 2`, `ZeroRated = 3`, `Exited = 4`. `None = 0`, `Due = 1`, `Recorded = 2` |
| `FundTaxRules` | static (new) | `QuarterOf(day)` and its first and last day (R13); `Share(figure, units, unitsOnIssue)` (R11); `Tax(ratePercent, attributedAmount)` (R15); `Credits(tax, broughtForward, foreignTaxCredits, imputationCredits, quarter)` (R16); `IsExiting(tax, value)` (R21); `UnitsToCancel(netTax, price, unitDecimals)` and `UnitsToIssue(…)` (R22). No I/O |
| `UnitRegisterLineReason` | enum (MF4) | `Tax = 3`, `TaxCredit = 4`. A line with either names a tax line and no dealing instruction |
| `FundValuationLineKind` | enum (MF2) | `TaxPayable` (a liability) and `TaxReceivable` (an asset), each with the next free value |
| `TransactionSourceKind` | enum (existing) | `FundTax`, `FundTaxPayment`, each with the next free value; neither is hand-reversible |
| `StatementLineMatchMethod` | enum (existing) | `FundTaxPayment`, with the next free value |
| `PricingErrorDealKind` | enum (new, MF7's deal) | `Instruction = 0`, `TaxCancellation = 1`, `TaxIssue = 2`. A deal names a dealing instruction or a tax line |
| `TaxYear` | static (existing, `src/Domain/Tax`) | Read: `OfDay(day)` ([fund-income.md](fund-income.md) R7) |

Invariants:

- A notice is never changed, and every notice has a rate that its Customer's kind of holder could notify when it was recorded (R4, R5).
- The fund attributions of a fund are one per day, in order, without a gap, from `MultiRatePieFrom` to `AttributedThrough`, and `AttributedThrough` is never after `IncomeThrough` (R9).
- The amounts of the lines of an attribution and its `UnattributedAmount` add up to its `TaxableAmount` (R11).
- A fund has at most one fund tax quarter per quarter, and a quarter at most one line per Account (R13, R14).
- `ForeignTaxCreditsUsed` is never above `Max(Tax, 0)`. On a line with a rate above 0, what it brought forward and was attributed equals what it used, carried forward and forfeited (R16); on a line with a rate of 0, what it brought forward equals what it forfeited (R17).
- A line has an outcome if and only if its quarter was applied to it, and neither changes afterwards (R20, R24).
- A register line with the reason `Tax` or `TaxCredit` names one tax line, and a tax line is named by at most one register line (R23).
- `TaxPayable` of a quarter is the sum of the `Amount` of its lines (R24).
- `PaidAmount` of a quarter is the sum of the parts of its payments, has the sign of `TaxPayable` and is never of a larger size. The payment is `Recorded` if and only if the two are equal and not 0 (R29).
- The parts and the `Difference` of a fund tax payment add up to its `Amount`, and it has a reason if and only if its `Difference` is not 0 (R46).

Domain events: none.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `CustomerInvestorRateNotices` | add: `Id`, `PublicId`, `TenantId`, `UserId`, `RatePercent decimal(4,1)`, `NotifiedOn date`, `RecordedByUserId`, `RecordedAt` | PK `Id`. UQ `PublicId`. UQ `(TenantId, Id)`. FK `(TenantId, UserId)` and `(TenantId, RecordedByUserId)` → `Users`. CHECK `RatePercent` in (0, 10.5, 17.5, 28). Index `(UserId, NotifiedOn, Id)` |
| `ManagedFunds` | alter. Add `AttributedThrough date NULL` | CHECK `AttributedThrough` is `NULL` or on or before `IncomeThrough` |
| `FundAttributions` | add: `Id bigint`, `TenantId`, `ManagedFundId`, `AttributionDate date`, `TaxYear int`, `FundIncomeId`, `UnitsOnIssue decimal(18,8)`, `TaxableAmount`, `AttributedAmount` and `UnattributedAmount` as `decimal(28,8)`, `ImputationCredits` and `ForeignTaxCredits` as `decimal(19,2)`, `Complete bit`, `LineCount int`, `ValuationRunId`, `AttributedAt` | PK `Id`. UQ `(TenantId, Id)`. UQ `(ManagedFundId, AttributionDate)`. UQ `(FundIncomeId)`. FK `(TenantId, ManagedFundId)` → `ManagedFunds`, `(TenantId, FundIncomeId)` → `FundIncomes`, `(TenantId, ValuationRunId)` → `ValuationRuns`. CHECK `UnitsOnIssue ≥ 0`; `TaxableAmount = AttributedAmount + UnattributedAmount`. Index `(ManagedFundId, TaxYear, AttributionDate)` |
| `FundAttributionLines` | add: `Id bigint`, `TenantId`, `FundAttributionId`, `AccountId`, `Units decimal(18,8)`, `Amount`, `ImputationCredit` and `ForeignTaxCredit` as `decimal(28,8)` | PK `Id`. UQ `(FundAttributionId, AccountId)`. FK `(TenantId, FundAttributionId)` → `FundAttributions`, `(TenantId, AccountId)` → `Accounts`. CHECK `Units > 0`. Index `(AccountId, FundAttributionId)` |
| `FundTaxQuarters` | add: `Id`, `PublicId`, `TenantId`, `ManagedFundId`, `TaxYear int`, `Quarter tinyint`, `FromDate`, `ToDate`, `Status`, `Complete bit`, `ReleaseReason NULL`, `ReleasedByUserId NULL`, `ReleasedAt NULL`, `AppliedDay date NULL`, `Price NULL`, `AppliedAt NULL`, `AppliedRunId NULL`, `AttributedAmount decimal(28,8)`, `TaxPayable decimal(19,2) NULL`, `UnitsCancelled NULL`, `UnitsIssued NULL`, `PaymentStatus`, `PaymentStatementLineId NULL`, `PaymentTransactionId NULL`, `PaymentRecordedByUserId NULL`, `PaymentRecordedAt NULL`, `WorkedOutRunId`, `WorkedOutAt`, `RowVersion`, audit | PK `Id`. UQ `PublicId`. UQ `(TenantId, Id)`. UQ `(ManagedFundId, TaxYear, Quarter)`. FK to `ManagedFunds`, `ValuationRuns`, `Users`, `BankStatementLines` and `Transactions`, each with `TenantId`. CHECK `Quarter` from 1 to 4; `FromDate ≤ ToDate`; `Status` and `PaymentStatus`; the applied columns are all `NULL` or all set, with `Status` `Applied`; the payment columns agree with `PaymentStatus` |
| `FundTaxLines` | add: `Id`, `PublicId`, `TenantId`, `FundTaxQuarterId`, `AccountId`, `CustomerUserId`, `AttributedAmount decimal(28,8)`, `RatePercent decimal(4,1)`, `RateBasis`, `InvestorRateNoticeId NULL`, `Tax`, `ImputationCredits`, `ImputationCreditsUsed`, `ForeignTaxCredits`, `ForeignTaxCreditsBroughtForward`, `ForeignTaxCreditsUsed`, `ForeignTaxCreditsCarriedForward`, `ForeignTaxCreditsForfeited` and `NetTax` as `decimal(19,2)`, `Outcome NULL`, `AppliedRatePercent NULL`, `Price NULL`, `HeldBefore decimal(18,8) NULL`, `Units decimal(18,8) NULL`, `Amount decimal(19,2) NULL`, `TransactionId NULL`, `AppliedAt NULL` | PK `Id`. UQ `PublicId`. UQ `(TenantId, Id)`. UQ `(FundTaxQuarterId, AccountId)`. FK to `FundTaxQuarters`, `Accounts`, `Users`, `CustomerInvestorRateNotices` and `Transactions`, each with `TenantId`. CHECK `RateBasis`, `Outcome`; the applied columns are all `NULL` or all set, except `TransactionId`, which is set if and only if the units are above 0. Index `(AccountId, FundTaxQuarterId)` |
| `UnitRegisterLines` | alter. Add `FundTaxLineId NULL` | Tenant composite FK → `FundTaxLines`. CHECK `Reason` takes `Tax` and `TaxCredit`; CHECK of what each reason names, with the tax line for the two new ones. Unique filtered on `FundTaxLineId` where it is not `NULL` |
| `FundValuationLines` | alter. Add `FundTaxQuarterId NULL` | Tenant composite FK → `FundTaxQuarters`. CHECK `Kind` takes the two new kinds, and each names a quarter |
| `BankStatementLines` | alter. Add `FundTaxQuarterId NULL` | Tenant composite FK → `FundTaxQuarters`. CHECK `MatchMethod` takes `FundTaxPayment`, with the quarter and the Transaction |
| `Transactions` | alter. No column | CHECK of the source kind takes `FundTax` and `FundTaxPayment` |
| `PricingErrorDeals` | alter. Add `Kind`, `FundTaxLineId NULL`; `DealingInstructionId` becomes `NULL`-able | Tenant composite FK → `FundTaxLines`. CHECK: exactly one of the two is set, by `Kind`. UQ `(PricingErrorId, FundTaxLineId)` filtered. The UNIQUE constraint on `(PricingErrorId, DealingInstructionId)` becomes a unique index filtered on `DealingInstructionId` where it is not `NULL`: SQL Server takes two `NULL`s as equal, so an error could otherwise hold one tax deal only. Rows that exist get `Kind` = `Instruction` |
| `ValuationRuns` | alter. Add `FundAttributionDays`, `FundTaxQuartersWorkedOut`, `FundTaxQuartersHeld`, `FundTaxLinesApplied`, each `int NOT NULL DEFAULT 0` | CHECK `≥ 0` |

Script: `database/schema/0111_fund_tax.sql`. No table of this slice takes an update after its row is written, except `FundTaxQuarters` (the release, the application and the payments), `FundTaxLines` (the outcome, once) and `ManagedFunds.AttributedThrough`.

The payments (R29, R46) have a script of their own, `database/schema/0116_fund_tax_payments.sql` (2027-01-02):

| Table | Change | Index / FK |
| --- | --- | --- |
| `FundTaxPayments` | add: `Id`, `PublicId`, `TenantId`, `ManagedFundId`, `StatementLineId`, `TransactionId`, `Amount` and `Difference` as `decimal(19,2)`, `DifferenceReason nvarchar(200) NULL`, `RecordedByUserId`, `RecordedAt` | PK `Id`. UQ `PublicId`, `(TenantId, Id)`, `StatementLineId`, `TransactionId`. FK to `ManagedFunds`, `BankStatementLines`, `Transactions` and `Users`, each with `TenantId`. CHECK `Amount ≠ 0`; a reason if and only if `Difference ≠ 0`; `Amount < 0` or `Difference ≥ −1.00`. Index `(ManagedFundId, Id)` |
| `FundTaxPaymentParts` | add: `Id`, `TenantId`, `FundTaxPaymentId`, `FundTaxQuarterId`, `Amount decimal(19,2)` | PK `Id`. UQ `(FundTaxPaymentId, FundTaxQuarterId)`. FK to `FundTaxPayments` and `FundTaxQuarters`, each with `TenantId`. CHECK `Amount ≠ 0`. Index `(FundTaxQuarterId)` |
| `FundTaxQuarters` | alter. Add `PaidAmount decimal(19,2) NOT NULL DEFAULT 0`. Drop `PaymentStatementLineId`, `PaymentTransactionId` and `PaymentRecordedByUserId` | CHECK: with the status `None` nothing is paid; with `Due` less than `TaxPayable`, with its sign; with `Recorded` `PaidAmount = TaxPayable` and `PaymentRecordedAt` is set |
| `BankStatementLines` | alter. `FundTaxPaymentId NULL` in the place of `FundTaxQuarterId` | Tenant composite FK → `FundTaxPayments`. The CHECK of the match names the payment |

Back-fill: a quarter whose payment was recorded before the script gets a fund tax payment with one part, no difference and the PublicId of the quarter, because its Transaction names that id as its source. Every later payment has a PublicId of its own.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `RecordInvestorRateNotice` (new) | PublicId | R1, R4, R5 |
| Query | `GetInvestorRateNotices` (new); `GetCustomerTaxProfile`, `GetMyTaxProfile` (existing) | list envelope; the new fields | R1, R37 |
| Service | `AttributeFundIncome` (new): the days of one fund through its `incomeThrough`, then the quarters that can be worked out, called by `RunValuations` | the counts of the fund | R9 to R17, R36 |
| Service | `ApplyFundTax` (new): the `Ready` quarters of one fund in the dealing step of a pricing day | the count of the fund | R19 to R26 |
| Service | `RunValuations`, the dealing step, the lines of a fund valuation, the deals of a pricing error (existing, MF2 to MF8) | | R19, R27, R33, R36 |
| Command | `ReleaseFundTaxQuarter`, `RecordFundTaxPayment` (new) | none | R1, R18, R29, R46 |
| Query | `GetFundAttributions`, `GetFundAttributionByDate`, `GetFundAttributionLines`, `GetFundTaxQuarters`, `GetFundTaxQuarterById`, `GetFundTaxLines`, `GetUnitHolderTaxDetails`, `GetAccountFundTaxLines` (new) | list envelope, item | R1, R38 to R41 |
| Query | The queries of a managed fund, its tax settings, its register lines, a fund valuation, a Transaction, a statement line, a valuation run and the deals of a pricing error (existing) | the new fields | R42 |
| Service | The performance read, the Customer statement, the bank reconciliation, the close of a fund account, the available cash of a fund account (existing) | | R28, R31, R32, R34, R35 |

Folders: `src/Application/ManagedFunds/Tax/` and, for the notices, the folder of the tax profile, `src/Application/Interest/TaxProfiles/`.

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| POST | `/users/customers/{customerId}/tax-profile/investor-rate-notices` | `customers.manage` or `customers.manage-own` | 201 `{ "id" }` | 400 / 401 / 403 / 404 |
| GET | `/users/customers/{customerId}/tax-profile/investor-rate-notices` | the same | 200 envelope | 401 / 403 / 404 |
| GET | `/managed-funds/{id}/unit-holder-tax-details` | `managed-funds.read` | 200 envelope | 400 / 401 / 403 / 404 |
| GET | `/managed-funds/{id}/attributions`, `…/{date}`, `…/{date}/lines` | `managed-funds.read` | 200 envelope, item | 400 / 401 / 403 / 404 |
| GET | `/managed-funds/{id}/tax-quarters`, `…/{quarterId}`, `…/{quarterId}/lines` | `managed-funds.read` | 200 envelope, item | 400 / 401 / 403 / 404 |
| POST | `/managed-funds/{id}/tax-quarters/{quarterId}/release` | `managed-funds.manage` | 204 | 400 / 401 / 403 / 404 / 409 |
| POST | `/managed-funds/{id}/tax-payments` | `managed-funds.manage` | 204 | 400 / 401 / 403 / 404 / 409 |
| GET | `/accounts/{accountId}/fund-tax-lines` | `accounts.read` | 200 envelope | 401 / 403 / 404 |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20 max 100.

No route writes an attribution, a tax line or an outcome. No BFF allow-list changes: the new routes are under prefixes that are proxied today (`/users`, `/accounts` and, on the Adviser Portal BFF, `/managed-funds`), and the pages that call them in the Adviser Portal are those of [adviser-portal-fund-tax.md](../adviser-portal/adviser-portal-fund-tax.md) (accepted and landed 2027-01-01).

### 8.1 Bodies

Record a notice, `POST /users/customers/{customerId}/tax-profile/investor-rate-notices`: `{ "ratePercent": 10.5, "notifiedOn": "2027-12-30" }`.

The new fields of the tax profile of C, on 2028-01-02 (§1.1):

```json
{
  "investorRate": { "ratePercent": 10.5, "notifiedOn": "2027-12-30" },
  "investorRates": [10.5, 17.5, 28],
  "fundTaxRate": { "ratePercent": 10.5, "basis": "Notified" }
}
```

The attribution of a day, `GET /managed-funds/{id}/attributions/2027-12-31` (§1.1):

```json
{
  "managedFundId": "8d2f6a10-3b4c-4d5e-9f60-718293a4b5c6",
  "date": "2027-12-31",
  "fundIncomeDate": "2027-12-31",
  "taxYear": 2028,
  "unitsOnIssue": 800000.0000,
  "taxableAmount": 300.00000000,
  "attributedAmount": 300.00000000,
  "unattributedAmount": 0.00000000,
  "imputationCredits": 0.00,
  "foreignTaxCredits": 400.00,
  "lineCount": 4,
  "complete": true,
  "runId": "…",
  "attributedAt": "2028-01-02T13:00:52Z"
}
```

One of its lines, that of C: `{ "accountId": "…", "accountName": "C NZD", "customerId": "…", "customerName": "C", "units": 120000.0000, "amount": 45.00000000, "imputationCredit": 0.00000000, "foreignTaxCredit": 60.00000000 }`.

The fund tax quarter, `GET /managed-funds/{id}/tax-quarters/{quarterId}`, after the payment is recorded (§1.1):

```json
{
  "id": "3e1b7c52-9a40-4d18-b6f3-0c5d2e8a7f41",
  "managedFundId": "8d2f6a10-3b4c-4d5e-9f60-718293a4b5c6",
  "taxYear": 2028,
  "quarter": 3,
  "from": "2027-12-29",
  "to": "2027-12-31",
  "status": "Applied",
  "complete": true,
  "incompleteDays": [],
  "release": null,
  "currency": "NZD",
  "lineCount": 5,
  "attributedAmount": 4500.00000000,
  "totals": {
    "zeroRated": 1, "exited": 1, "unitsCancelledLines": 1, "unitsIssuedLines": 2, "nothingToAdjust": 0,
    "unitsCancelled": 165.4511, "unitsIssued": 49.7792,
    "tax": 965.38, "foreignTaxCreditsUsed": 357.65, "imputationCreditsUsed": 322.00
  },
  "taxPayable": 120.53,
  "appliedDay": "2028-01-03",
  "price": 1.0420,
  "appliedAt": "2028-01-05T13:01:17Z",
  "paymentStatus": "Recorded",
  "paymentDueOn": "2028-01-31",
  "adjustmentDueOn": "2028-02-29",
  "payment": {
    "status": "Recorded", "amount": 120.53, "direction": "ToInlandRevenue", "outstanding": 0.00,
    "recordedAt": "2028-01-21T02:40:00Z",
    "records": [
      {
        "id": "…", "amount": 120.53, "statementLineId": "…", "transactionId": "…",
        "lineAmount": 120.53, "difference": 0.00, "differenceReason": null, "quarterCount": 1,
        "recordedBy": { "id": "0d9c8b7a-6f5e-4d3c-2b1a-0f9e8d7c6b5a", "name": "Alex Admin" },
        "recordedAt": "2028-01-21T02:40:00Z"
      }
    ]
  },
  "workedOutAt": "2028-01-02T13:00:53Z",
  "allowed": [],
  "rowVersion": "AAAAAAAACB4="
}
```

`totals.tax`, `foreignTaxCreditsUsed` and `imputationCreditsUsed` are the sums over the lines as worked out, the line of E with its 235.20 and its 70.00 among them; `taxPayable` is the sum of the `amount` of the lines, which leaves E out.

A tax line, that of C, in `GET …/{quarterId}/lines`:

```json
{
  "id": "…",
  "accountId": "…", "accountName": "C NZD",
  "customerId": "…", "customerName": "C",
  "attributedAmount": 549.00000000,
  "ratePercent": 10.5, "rateBasis": "Notified", "investorRateNoticeId": "…",
  "tax": 57.65,
  "foreignTaxCredits": 60.00,
  "foreignTaxCreditsBroughtForward": 0.00,
  "foreignTaxCreditsUsed": 57.65,
  "foreignTaxCreditsCarriedForward": 2.35,
  "foreignTaxCreditsForfeited": 0.00,
  "imputationCredits": 42.00,
  "imputationCreditsUsed": 42.00,
  "netTax": -42.00,
  "outcome": "UnitsIssued",
  "appliedRatePercent": 10.5,
  "price": 1.0420,
  "heldBefore": 120000.0000,
  "units": 40.3071,
  "amount": -42.00,
  "transactionId": "…",
  "appliedAt": "2028-01-05T13:01:16Z"
}
```

The line of E has `ratePercent` 28, `rateBasis` `NotNotified`, `tax` 235.20, `imputationCredits` 70.00, `netTax` 165.20, and once applied `outcome` `Exited`, `appliedRatePercent` 0, `heldBefore` 0, `units` 0, `amount` 0.00 and `transactionId` `null`. Before a quarter is applied, the seven fields from `outcome` on are `null` on every line.

Release a held quarter: `{ "reason": "The tax adviser has the income of the ExemptOther holding. Released as worked out.", "rowVersion": "<base64>" }`. Record a payment, `POST /managed-funds/{id}/tax-payments`, here of 121.80 with interest in it: `{ "statementLineId": "<publicId>", "quarters": [{ "quarterId": "<publicId>", "amount": 120.53, "rowVersion": "<base64>" }], "differenceReason": "Interest for paying on 20 February." }`.

### 8.2 Errors

No problem code is added. `stale_row_version` and `disabled` are used as they are. Every other refusal is ordinary validation (400 with `errors`).

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| An Adviser or a Customer on a route under `/managed-funds`; a ComplianceOfficer or a SystemAdmin on a write there; a Customer on `/users/customers/…` | 403 |
| A fund, a quarter, a Customer, an Account or a statement line of another Tenant, outside the scope, or unknown | 404 |
| A rate outside the four, or one that the kind of holder cannot notify; an overseas Customer; an IRD number that is not held | 400 `errors.RatePercent` |
| `notifiedOn` after today | 400 `errors.NotifiedOn` |
| A release of a quarter that is not `Held`; a payment of a quarter that has none to record; a fund with no Open account in NZD | 400 under the empty `errors` key |
| A statement line that cannot pay the tax | 400 `errors.StatementLineId` |
| No quarter, one that is named twice, an amount that is not above 0 or is more than what is outstanding, amounts that net to 0, or more than 1.00 NZD above the line | 400 `errors.Quarters` |
| A difference with no reason, or a reason with no difference | 400 `errors.DifferenceReason` |
| A hand reverse of a Transaction of R23 or R29 | 400 under the empty `errors` key ([transaction-source.md](transaction-source.md) R13) |
| A stale `rowVersion` | 409 `stale_row_version` |
| A day with no attribution | 404 |

Cross-tenant or wrong-collection id → **404**, not 403.

---

## 9. UI

The pages of the Adviser Portal are [adviser-portal-fund-tax.md](../adviser-portal/adviser-portal-fund-tax.md) (accepted and landed 2027-01-01): the investor rate on the tax details of a Customer, the attribution of a day, the quarters of a fund with their lines, the release and the record of a payment, the list of R38, and the tax lines of an Account. What a Customer reads is [customer-portal-fund-tax.md](../customer-portal/customer-portal-fund-tax.md) (accepted and landed 2027-01-02). What a SystemAdmin reads, the four counts of a valuation run and how far the attribution and the quarters of a fund have come, is [back-office-fund-tax.md](../backoffice/back-office-fund-tax.md) (accepted and landed 2027-01-02). What follows is what this slice did.

Pages that exist show what they already show. The "Tax details" of a Customer ignore the three new fields. The transaction page shows a `UnitCancellation` and a `UnitIssue` of R23 with their unit dealing detail and no instruction, as it shows the `UnitIssue` of a compensation. The Bank receipts page shows the line of a payment as `Matched` with a method it has no label for until the portal spec adds one. With this slice alone the page of a managed fund ignores the new fields, and the table of the valuation runs in the Back Office the four new counts.

### 9.1 Seeds and hosting

- No change to `webapi --seed-demo`, `TestSeed`, the Development smoke seed or the rich seed. The seeded fund has no tax settings, so nothing is attributed and no quarter is stored for it. [rich-seed-fund-tax.md](rich-seed-fund-tax.md) gives it both (accepted and landed 2027-01-02).
- The script of §6 runs with the schema applicator on the next start of `webapi` or `worker`.
- No setting of a host, no AppHost resource, no secret, no job and no queue. The daily job `valuation-run` attributes and applies.
- The simulator does not change.

---

## 10. Tests

What is tested, and where, is in §13. The feature partition is `ManagedFunds`. The change touches the valuation run, the tax profile, the performance read, the Customer Statement, the bank statement lines and the bank reconciliation, so the partitions `Valuations`, `Interest`, `Performance`, `Reports`, `StatementLines` and `BankReconciliations` run with it. The simulator and the portals do not change.

The example of §1.1 is in the future, and no run works out a day that is not final. The Domain tests hold its figures as they stand. The functional tests replay it on Wednesday 2021-12-29 to Friday 2021-12-31, which have the same weekdays and are in quarter 3 of tax year 2022, with the tax applied at the price of Monday 2022-01-03. They store the tax settings, the fund incomes of the three days and the notices through the Domain: no route writes them for a past day, and the figures of a fund income are given, not worked out again.

---

## 11. Locked in this spec

No new ADR. [ADR 0022](../adr/0022-derived-cost-restated-in-place.md) rule 14 keeps a stored result of the past as written, and an attribution and a tax line are such results. [ADR 0023](../adr/0023-accounts-of-a-managed-fund.md) is not touched: the payment of the tax is an entry on a fund account from a line of its own bank account, inside its pool, and a cancellation of units is an entry on the Account of a Customer.

| Item | Lock |
| --- | --- |
| The rate of a Customer | Investor rate notices on the tax profile: a rate and the day it was notified, never changed. 0, 10.5, 17.5 or 28, by the kind of holder. No check against a person's income |
| The rate of a quarter | The latest notice on its last day, for every day of it; 28% with no notice, with no IRD number held, and for an overseas Customer |
| The unit holder | The Account on the register |
| The attribution | One record per fund income, with a line per Account that held units at the end of the day before; shares to 8 decimals; stored once |
| The quarter | A calendar quarter of UTC dates, worked out when every day of it is attributed, in order |
| The tax of a line | `Round(rate × attributed amount, 2)`; foreign tax first, up to the tax, carried inside the tax year; imputation credits in full; a net tax below 0 is a credit |
| A held quarter | One with an incomplete day; released by one TenantAdmin as worked out |
| Applying | In the dealing step of the first published pricing day after the quarter is `Ready`, at that price; a cancellation rounded up and an issue rounded down |
| Exiting | `Max(tax, 0)` not below the value of the holding when the tax is applied: 0%, a residual cancelled whole |
| The entries | `UnitCancellation` and `UnitIssue` with no cash leg, source `FundTax`; register reasons `Tax` and `TaxCredit` |
| What the fund owes | `TaxPayable` or `TaxReceivable` in the fund valuation and reserved cash, until a TenantAdmin records the lines of the bank that settle it. A line may settle a part of a quarter, or several; what it moved beyond that is its difference, with a reason |
| Elsewhere | A `WithholdingTax` flow of the account; two entries of the statement; a deal of a pricing error |
| Script | One: five tables, and changes to seven |
| Permissions, Transaction types, events, reports, ports, jobs, pages, seeds | None |

### What was read for this spec

Read on 2026-12-28, from the local copies in `laws/` (roadmap §11, S1, S2 and S5): the Income Tax Act 2007 as at 4 September 2026, the Tax Administration Act 1994 as at 1 October 2026, and Inland Revenue's guide IR860 of April 2025. The platform administers and the firm manages (roadmap P1): what a fund owes, and at which rate a person is taxed, is the firm's and the person's to settle with Inland Revenue, and nothing below makes a figure of the platform that tax.

| What this spec does | What was read |
| --- | --- |
| The income of a day is shared by each unit holder's part of the fund (R10, R11) | Section HM 36(2): "percentage × (income − loss) ÷ days in period − (expenses − credits for fees)", for each attribution period, each day and each investor class. HM 36(3)(a): percentage is "the percentage of the investor's entitlement for the day to a distribution by the PIE to the investor class for the period". The Act does not say at which moment of a day; the end of the day before is the platform's choice, so that the tax rests on the units the price rests on (section HM 35(8)(a), [fund-income.md](fund-income.md) §11) |
| No fee is taken off a share (R11, §2) | Section HM 36(3)(e): expenses are "fees for management or administration services paid from or charged to the account of the investor as a member of the investor class when the services are ongoing for the investor class" |
| The tax is the rate times the amount, summed, and a negative result is a credit (R15) | Section HM 47(2), (3): the sum of "rate × amount" for each investor class, investor, attribution period and day. HM 47(5): "If the result of the formula in subsection (3) is positive, the amount is the PIE's tax liability for the calculation period. If the result is negative, the amount is a tax credit of the PIE under section LS 1". Section HM 55. IR860 page 31: five investors, three at 17.5% and two at 28%, with class net income of $17,000 on day one and a class net loss of $7,000 on day two: "Tax to pay = $2,170" |
| A rate is what the person notified, and 28% with none (R4, R6) | Section HM 60(1): an investor "who has provided their tax file number to a multi-rate PIE may notify the PIE of the investor rate to be applied for a period". HM 60(6): "If an investor does not advise a multi-rate PIE of their notified investor rate, and the Commissioner has not provided a rate for the investor under section HM 60B, the rate applying for a period is 28%" |
| The four rates, and who may have which (R5, R7) | Schedule 6 table 1: 0.280 for a natural person resident in New Zealand, 0.175 and 0.105 by the taxable income of "either of the 2 income years before the relevant tax year" ($53,500 and $78,100; $15,600 and $53,500), 0.280 for a non-resident, and the rates a trustee may notify (rows 3, 5 and 7). Section HM 57: a zero-rated investor is one resident in New Zealand who is a company, a charity, a proxy, a PIE or superannuation fund, or a trustee who chooses no rate |
| A notice holds from the first day of the quarter it is received in (R6) | Section HM 60(3): a fund must apply the most recent notified rate to every day in the calculation period beginning with "(a) the later of— (i) the day after the day on which the multi-rate PIE receives the notice: (ii) the first day of the calculation period for which the notified investor rate is supplied; or (b) the first day of the calculation period in which the multi-rate PIE receives the notice". HM 60(3D): the fund "must use the same approach ... for all investors for an income year". IR860 page 43: a corrected rate given "before the end of their calculation period" may take effect from that period; "Otherwise, the change may apply from the next calculation period" |
| The platform checks no rate (R7) | Section HM 60(4): with a notified rate "lower than their prescribed investor rate", the income "is not excluded income of the investor". Section HM 60B: the Commissioner may give the fund a rate for a person, and a later notice of the investor replaces it. IR860 page 27: a wrong rate of a resident individual "will be corrected as part of the processing of the investor's annual income tax return" |
| The quarter, and when its tax is due (R13, R30) | Section YA 1: "quarter means a period of 3 consecutive calendar months that ends with the last day of March, June, September, or December". Section HM 43(1), (2): the fund "must calculate its tax liability for each quarter of the tax year", and "must pay to the Commissioner the amount of its income tax liability for the quarter within 1 month of the end of the quarter". Section 57B(3) of the Tax Administration Act: "by the end of the month that follows the month in which the calculation period ends" |
| The tax reaches the unit holder by units, within two months (R19, R22, R30) | Section HM 48(1): when a fund pays a tax liability or receives a tax credit in relation to an investor, "it must make an adjustment to the investor interest of the investor", and "may choose to adjust— (a) the investor interest of the investor in an investor class". HM 48(3)(a): "for the quarterly calculation option, within 2 months of the end of the quarter". IR860 page 40: a tax of $140 on a holder of 10,000 $1 units cancels 140 units; a credit of $105 issues 105 units |
| Foreign tax is used up to the tax, carried forward inside the tax year, and never back (R16) | Section HM 51(3): the credits able to be used are the lesser of "the total amount of credits attributed to the investor ... for the calculation period together with any amount attributed to the investor in an earlier calculation period that remains unused" and "the amount of the PIE's tax liability in relation to the investor". HM 51(5): under the quarterly option the amount "may be used only for the relevant calculation period and later periods in the tax year". Section HM 50(3): "credit × class's percentage × investor's percentage ÷ days in period". IR860 pages 34 and 35, examples 1 and 2: at 17.5%, income of $100 with a foreign tax credit of $30 uses $17.50 and leaves $12.50 "available for use in a later calculation period in the tax year"; what is unused "is forfeited at the end of the tax year" |
| Imputation credits are used after foreign tax, in full, and an excess gives units (R16) | Section HM 53(2), (3): "A tax credit under this section is used only after the use of any credit under section HM 51", and "The amount of the tax credit is the amount attributed". Section LS 1(1). IR860 page 36: income of $1,000 with an imputation credit of $280 at 17.5%: "There is an excess credit of $105 ... which we credit to the MRP. The MRP then adjusts Investor B's investor interest to 15,105 units" |
| A unit holder at 0% returns the income and the credits themselves (R17, R21) | Sections HM 52 and HM 54: the credits attributable to a zero-rated investor, and to an exiting investor treated as zero-rated, are used by the investor. Sections LS 1(2)(a), LS 3 and DB 53. Section CX 56(2)(a): the attributed income of an investor "who is treated under section HM 61 ... as zero-rated" is not excluded income |
| Exiting: 0% for the quarter, and a residual paid over (R21) | Section HM 61(1): "the tax rate applying to an investor for a quarter is 0% if— (a) the investor interest of the investor in a multi-rate PIE reaches the exit level". Section HM 62(1): an investor reaches the exit level "when the PIE's tax liability for the investor is equal to, or more than, the value of the investor interest of the investor in the PIE at the end of the exit period". Section HM 63(3): the exit period "is the quarter in which the exit level is reached plus a grace period of 5 working days after the end of the quarter". Section HM 43(4): "If the investor interest of an investor at the end of an exit period is more than zero, the PIE must pay an amount equal to the value of the interest to the Commissioner". Section LS 4(2). IR860 page 32: the grace period is "to accommodate investors who leave a quarterly MRP just after the end of a calculation period but before the tax is calculated" |
| Six weeks for the IRD number, as a mark (R8) | Section 28B(1) of the Tax Administration Act: "An investor in a multi-rate PIE must notify the PIE of their tax file number within 6 weeks of the date on which they become an investor in the PIE"; 28B(2)(a) excepts a non-resident with no number. Section HM 62(2), (3) of the Income Tax Act: such an investor "is treated as reaching the exit level", and the account "is treated as closed" |
| Nothing is worked out for income that no unit holder has an interest in (R11, §2) | Section HM 37(1), (2): when a fund "has income or property in which no investor has an interest", it "is treated ... as the sole investor in an investor class". Section HM 47(4)(a)(ii): the rate is then 28% |
| No correction of a past quarter (§2) | Section HM 48(5), (6): after an error, the fund "may make an adjustment under subsection (1)(c) within 1 month of the discovery of the error", without limit in the tax year of the error and in the next up to the greater of $2,000 and 5% of the fund's tax of the year of the error. Subsection (1)(c) is a payment required from the investor, which this slice does not have |

Not read for this spec: section HM 36B, on the adjustment that Inland Revenue makes in a person's own assessment, beyond its heading; sections HM 42, HM 42B, HM 44 and HM 44B on the options the platform does not offer; sections HM 55C to HM 55H on foreign investment PIEs; sections HM 64 to HM 76; subpart LJ on the limit of a foreign tax credit outside subpart HM, which section HM 49(3) overrides; the definitions of "investor interest", "calculation period" and "working day" in section YA 1; sections 25J and 31B of the Tax Administration Act, and section 31C beyond subsections (2), (5) and (6); section 100 of the Financial Markets Conduct Act 2013 and regulations 65 to 68 again, on whether a cancellation of units for tax asks for confirmation information; IR860 Part 6 after page 43, and Parts 7 to 9. No amendment made after the versions of the local copies was checked.

Nothing read says on which units of a day the income is shared, at the price of which day the units are cancelled, or how a holding is valued for the exit test. The end of the day before, the first pricing day after the quarter is worked out, and the holding at that moment are the platform's choices.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All thirty-three were confirmed as recommended on 2026-12-28. Points 1 and 2 are answers of the roadmap's §8, Q16 and Q18.

1. **The rate is on the tax profile, no rate means 28%, the six-week rule reads `irdNumberHeld`, and the IRD number is still not stored** (R4, R6, R8; roadmap Q16). Recommended: as the roadmap. Whether the number is stored stays with MF10. Alternative: store the number now, which reverses [interest-run.md](interest-run.md) R2 one item early.
2. **A unit holder who has left is taxed at 0% by the fund and returns the income themselves** (R21; roadmap Q18). Recommended: as the roadmap, which is the Act's quarterly option. Alternative: a voluntary payment of the tax at each redemption (section HM 45), which needs the tax of a part of a quarter.
3. **A notice is a dated row, not two fields** (R4). Recommended: rows that are never changed, so that the rate of a quarter can be read as it was on its last day whenever the tax is worked out. This refines the roadmap. Alternative: two fields on the profile, read as they are when the tax is worked out; a rate changed in the days between the end of a quarter and its tax would then reach back into that quarter.
4. **A notice holds from the first day of the quarter it is received in** (R6). Recommended: the second way of section HM 60(3), so one rate per line and quarter. Alternative: the first way, from the day after the notice, which needs a tax per day and two rates in one quarter.
5. **Four constant rates, by the kind of holder, and no check against a person's income** (R5, R7). Recommended: a company notifies 0%, an individual 10.5%, 17.5% or 28%, a trust any of the four. Alternative: let every kind notify every rate.
6. **A rate needs a New Zealand tax residency and an IRD number that is held, and the profile is read when the quarter is worked out** (R5, R6). Recommended: as the withholding of interest reads the profile when it is posted. Alternative: keep a history of the two attributes too.
7. **Six weeks without an IRD number is a mark on a list** (R8). Recommended: the platform redeems nothing by itself (roadmap P1). Alternative: refuse an application until the number is held, which is stricter than the Act.
8. **The unit holder is the Account** (R3). Recommended: the register names an Account, and each is attributed, taxed and tested by itself. A Customer with two Accounts in one fund has two lines, each with its own limit of foreign tax and its own exit test. Alternative: one line per Customer and fund, with the units to cancel shared between the Accounts.
9. **A day is shared by the units at the end of the day before** (R10). Recommended: the units the price of the day divides by. Alternative: the units at the end of the day itself, which gives a redeemer none of the income that is in the price they were paid.
10. **Shares to 8 decimals; what the rounding leaves, and a day with no unit on issue, are attributed to nobody and not taxed** (R11). Recommended: the amount is shown. Alternative: tax it at 28% as section HM 37 reads, which needs a tax that no unit holder bears.
11. **No fee is taken off a unit holder's share** (R11, §2). Recommended: the fund's charges are in the price, and the advisory fee is no fee of the fund. Alternative: take the advisory fee on the value of the units off the attributed amount.
12. **The attribution is a record of its own, stored once** (R9, R12). Recommended: a step after the income of the fund. Alternative: work the shares out when the quarter is, from the register, and store only the sums.
13. **A quarter is worked out when every day of it is attributed, and waits until then** (R14). Recommended: no tax rests on a missing day, whatever the days of the Act. Alternative: work it out on what is there one month after the quarter.
14. **One rate for the quarter, and the tax rounded once, to the cent** (R15). Recommended. Alternative: round each day.
15. **Foreign tax first, up to the tax, carried to the later quarters of the tax year and then lost** (R16). Recommended: as the Act reads (§11). Alternative: none seen.
16. **Imputation credits in full, and an excess gives units** (R16). Recommended: as the Act and the guide read. Alternative: none seen.
17. **A net loss of a quarter gives units** (R15, R20). Recommended: as sections HM 47(5) and HM 55 read. Alternative: none seen.
18. **A quarter with an incomplete day is held, and one TenantAdmin releases it as worked out** (R18). Recommended: a person looks before units are cancelled on figures that leave something out. Alternative A: apply it with a mark and no person. Alternative B: a stated amount for what is missing, by two people, shared by the days.
19. **The tax is applied in the dealing step of the first published pricing day after the quarter is ready, at that price** (R19). Recommended: the one place where the register moves. Alternative: at the price of the quarter's last day, whose register is already closed.
20. **The exit test is made once, on the holding when the tax is applied, on the tax before credits; no working day is counted** (R21). Recommended: section HM 62(1) at the moment of the adjustment. Alternative: read the redemptions of the quarter and of five days after it, which needs a list of working days (roadmap Q23).
21. **A residual holding worth no more than the tax is cancelled whole, and its value is owed to Inland Revenue** (R21). Recommended: section HM 43(4). Alternative: leave the residual and take nothing.
22. **A cancellation is rounded up in units and an issue down** (R22; roadmap Q8). Recommended: no rounding costs those who stay. Alternative: half away from zero, as the roadmap's example of §5.1 does.
23. **The tax comes before a waiting redemption and ignores the least holding** (R25). Recommended. Alternative: leave the reserved units and ask the unit holder for a payment.
24. **Two Transactions with no cash leg, and no document in this slice** (R23). Recommended: `UnitCancellation` and `UnitIssue` with the source `FundTax`; the statement of MF10 tells the unit holder. Alternative: a notice per line, made by an event, as for a pricing error.
25. **Units cancelled for tax are an external flow of the account** (R31; roadmap MF9 "Also decide"). Recommended: the effect `WithholdingTax`, so a return is before the unit holder's own tax. Alternative: no flow, which makes the return of two Customers with different rates differ.
26. **The fund's debt is a line of its valuation and reserved cash until the payment is recorded** (R27, R28). Recommended: redemptions first, then the tax, then the firm's charges. Alternative: a line and no reservation.
27. **The firm pays Inland Revenue itself, and a TenantAdmin records it by naming the bank's line** (R29; since 2027-01-02 with the quarters it settles). Recommended: Inland Revenue is no port (roadmap §7), and the bank's line is the fact. Alternative A: an outgoing payment of the platform to a bank account of Inland Revenue. Alternative B: a date typed by a person, with no line.
28. **One person records the payment** (R29). Recommended: the amount is the platform's and the line is the bank's. Alternative: a second TenantAdmin. Confirmed again on 2027-01-02 for a payment with a difference: one person gives a reason, and a debit line settles at most 1.00 NZD more than its amount (R46). Alternatives: no bound, which lets one person write off a debt with a small line; a second TenantAdmin for every difference.
29. **A cancellation or an issue for tax is a deal of a pricing error on its day; no tax is worked out on a compensation** (R33). Recommended. Alternative: leave the tax lines out of an error, and the unit holder bears a wrong price.
30. **An error in the tax of a past quarter is not put right by the platform** (§2). Recommended: a stored line never changes, and the Act's remedy is a payment required from the investor. Alternative: a correction record by two people that cancels or issues units in a later dealing step.
31. **No new permission; an Adviser and a Customer read the tax lines of an Account** (R1, R41). Recommended: `accounts.read` with the Account's scope. Alternative: a permission of its own.
32. **The words** (R3; roadmap Q24). Recommended: investor rate notice, fund attribution, attribution line, fund tax quarter, unit holder tax line, exiting, tax payable. Alternative: "PIR" in field names, which is the Act's word for the rate the law gives, not for what was notified.
33. **One spec for MF9, with no page and no seed** (§9). Recommended: the notice, the attribution and the tax are of no use apart. Alternative: the notice in a spec of its own.

Seven glossary terms are new, in [glossary.md](../glossary.md): **Investor rate notice**, **Fund attribution**, **Attribution line**, **Fund tax quarter**, **Unit holder tax line**, **Exiting unit holder** and **Tax payable**.

### Found while writing

- **The roadmap's example rounds a cancellation the other way.** Its §5.1 cancels 40.2512 units for a tax of 41.66 at 1.0350; rounded up it is 40.2513 (R22).
- **A company that notified nothing is taxed at 28%, and keeps the credit of a loss.** The guide says that such a company is still a zero-rated investor and "does not have an entitlement to be credited for excess tax credits or losses" at the fund. The platform applies 28% as to anyone and gives the credit. A firm records a notice of 0% for a company.
- **A Customer with two Accounts in one fund is two unit holders here.** A person who empties one Account and keeps the other is exiting on the first. The Act tests the person (point 8).
- **The grace period is shorter than the Act's.** The test is made on the first pricing day after the quarter is ready. A unit holder who redeems everything on the fourth working day after the quarter has paid the tax of the quarter in units first, which the Act would have let the fund leave to them.
- **The exit test reads the tax before credits.** A small residual holding of a person whose credits cover the tax is cancelled whole, as section HM 43(4) reads.
- **The rate is read when the quarter is worked out, not on its last day.** A Customer whose IRD number was recorded as held two days after the quarter ended is taxed at the notified rate for it.
- **A notice may be recorded with a day in the past.** It reaches every quarter that is not yet worked out. Nothing tells a person that a quarter is about to be.
- **No document tells a unit holder that units were cancelled.** Section 31C(2) of the Tax Administration Act asks for a notice to an exiting investor by the end of the month after the quarter, and the Financial Markets Conduct Act asks for confirmation information when a unit is redeemed; whether a cancellation for tax is one was not read. Until MF10, the tax lines of an Account are what the firm has.
- **The tax of a late quarter is applied late.** A fund whose income waits for a classification passes the two months of section HM 48(3), and the platform shows the day and does nothing else.
- **A fund can owe tax it has no cash for.** The reserved cash stops new purchases and the firm's charges; it sells nothing. A TenantAdmin sells holdings, as for a redemption.
- **One payment of the firm for two quarters could not be recorded**, and neither could one with interest in it, one in two parts, or one that Inland Revenue had set a refund against: the line had to have the amount of one quarter. The debt then stayed in the net asset value and in the reserved cash for ever, and the account could not be closed. Since 2027-01-02 a fund tax payment takes them (R29, R46).
- **Three payments still have no record of their own** (R29). Interest or a penalty that is paid alone, after the tax was settled, is an adjustment, as every other debit that nothing explains. A tax and a refund of the same size that Inland Revenue set against each other have no line, and wait for the next payment. And a debt that Inland Revenue settled from money it held, by more than the bound of R46, stays outstanding.
- **The first quarter of the example is three days long** because the tax settings start two days before a quarter ends. A real first quarter is as long as the settings leave it.
- **[fund-income.md](fund-income.md) §8 says that neither BFF proxies its routes.** The Adviser Portal BFF proxies the prefix `/managed-funds` since MF6, so the routes of MF8, and those of this slice, are reachable through it by a TenantAdmin and a ComplianceOfficer. No page calls them. The sentence of MF8 is not changed here.

### Found at acceptance

Checked against the code on 2026-12-28 and written into the rules:

- **A fund with no unit has no quarter** (R13). The tax step is a part of the dealing step, which a fund with no unit does not have. Its quarter would have stayed `Ready` for ever, and the fund's account could never have been closed (R34).
- **Nothing is brought forward from an exited line** (R16). R21 says that nothing is carried forward; the figure on the line is worked out before the outcome is known and stays as it was written.
- **A holding may have more decimals than the setting** (R22). A firm can lower `unitDecimals`. A register line then refused to cancel a whole holding with more decimals, so the fund would have stopped at that day in every run. A redemption of all the units has that fault today; it is corrected with this slice ([fund-units.md](fund-units.md) R13).
- **What the line of a tax payment carries, and what a recall or a return of it does** (R29).
- **Units issued for a credit do not lower `withholdingTax`** (R31).
- **The words beside the tax withheld** (R32). Both reports said "RWT and NRWT" and "from interest and dividends", which units cancelled for tax are not.
- **A tax deal on the notice and on the report of a pricing error** (R33). Both read the dealing instruction of a deal, and a tax deal has none.
- **The unique constraint of the deals of a pricing error** (§6), and the sum of the foreign tax credits on a line at 0% (§5).

### Found while building

- **A redemption of every unit stopped a fund whose `unitDecimals` was lowered.** Confirmed with a test: with a holding of 400,959.6928 units and a setting of 2 decimals the redemption failed at the register line in every run, so the fund was not dealt, priced or valued again. A cancellation of a whole holding now keeps its decimals (R22; [fund-units.md](fund-units.md) R13), for a redemption and for tax. A redemption of a part, by units, had the same fault until 2027-01-02 ([fund-dealing.md](fund-dealing.md) R16).
- **The payment detail has 18 characters for a reference, and the bank's text may have more.** The platform sent no payment, so the reference of a recorded one is the text of the bank's line, and it is left out when it is longer. The line keeps the whole text.
- **A matched debit line had a refusal of its own.** Undoing the match of a payment of tax answers "This line is a payment out and cannot be unmatched.", as for every other payment out; the message that names the tax is that of a refund.
- **A unit holder whose tax before credits is more than the holding is exiting, also when the credits cover it.** The test of R21 reads `tax` and not `netTax`, as the Act does. So the limit of R22, a cancellation of at most `held`, is met only by rounding.
- **`kindOfHolder` is `null` for a Customer with no due diligence record** (R38). The rates such a Customer may notify are those of an individual (R5).
- **A Customer whose tax profile was never saved is overdue after the six weeks** (R8): the profile reads as `NewZealand` and `irdNumberHeld` `false` ([interest-run.md](interest-run.md) R2).

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-28). The part marked "With the code" changed when it landed.

| Doc | Change |
| --- | --- |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | §9 row 9: accepted. MF9: its spec and what it decided. §8: Q16 as far as the rate, and Q18, are written as rules. MF10 to MF12: what R44 leaves to them. §5.1: the rounding of the units cancelled for tax. §11: what was read |
| [interest-run.md](interest-run.md) | R2: the tax profile also carries investor rate notices, which are no attribute of it and move no `rowVersion`. R5, R8: the three fields of the item. History row |
| [customers.md](customers.md) | The notices as a sub-resource of the tax profile |
| [fund-income.md](fund-income.md) | R19, R20, R32: answered here. R28: `attributedThrough` on the item of the settings. History row |
| [fund-units.md](fund-units.md) | R13, R15, R17: the reasons `Tax` and `TaxCredit`, and the third writer of a register line; a cancellation of a whole holding takes any decimals. R34, R37: the tax step in the dealing step, the attribution step last in step 2, and four counts. R45, R48: the fields and what MF9 answered. History row |
| [fund-dealing.md](fund-dealing.md) | R13: the tax step after the compensation step. R21: the two types with the source `FundTax` and no cash leg. R34: one more way for money to come into a fund with a unit. R46: answered here. History row |
| [fund-valuation.md](fund-valuation.md) | R13, R26, R30: the kinds `TaxPayable` and `TaxReceivable`. History row |
| [fund-charges.md](fund-charges.md) | R26: the reserved cash of a fund account counts the tax of an applied quarter. R35: one more refusal of the close. R41: answered here. History row |
| [fund-pricing-errors.md](fund-pricing-errors.md) | R14 to R16, R43: a tax line as a deal, with its kind. R45: the refusal that follows. R46: answered here. §6: `PricingErrorDeals`. History row |
| [managed-funds.md](managed-funds.md) | R8: `attributedThrough` and `openFundTaxQuarters`. R14: the refusal of R34. R21: a fund account takes the `TransferOut` and the `TransferIn` of a tax payment. History row |
| [valuation-run.md](valuation-run.md) | R13: the two steps. The run item: four counts. History row |
| [account-performance.md](account-performance.md) | R7, R11: the security leg of a Transaction with the source `FundTax` is `WithholdingTax`. History row |
| [customer-statement.md](customer-statement.md) | R18, R19, R22: the two entries. R20 and statement 8: the words beside the tax withheld. History row |
| [performance-report.md](performance-report.md) | R24 and statement 8: the same words. History row |
| [funds-under-management-report.md](funds-under-management-report.md) | R7: units cancelled or issued for tax are money out and money in. Its words hold as they are. History row |
| [custody-modes.md](custody-modes.md) | R7: the entry of a tax payment is built without the matrix. History row |
| [tax-year-events.md](tax-year-events.md) | R10: a note that a cancellation and an issue for tax give the events of their types, with a `principal` of 0 |
| [deposit-matching.md](deposit-matching.md), [bank-returns.md](bank-returns.md) | The match method `FundTaxPayment`; a debit line with `UnknownPayment`, and an unmatched credit line, of a fund bank account may be recorded as the tax payment of a quarter. History rows |
| [bank-reconciliation.md](bank-reconciliation.md) | R10: a leg with the source `FundTaxPayment` makes no item; the reserved cash. History row |
| [transaction-source.md](transaction-source.md) | The kinds `FundTax` and `FundTaxPayment`, neither hand-reversible |
| [compliance-role.md](compliance-role.md) | The reads of this slice among what a ComplianceOfficer reads |
| [api-design.md](../api-design.md) | The routes of §8 in the catalog |
| [domain-model.md](../domain-model.md), [database-design.md](../database-design.md) | The types of §5 and the tables of §6 |
| [glossary.md](../glossary.md) | The seven terms lose "In review"; "Tax profile", "Unit register" and "Unit holder" gain what this slice adds |
| [function-plan.md](../function-plan.md) | §7: the row "A managed fund of the firm". With the code: §3, what is built |
| [features/README.md](README.md), [README.md](../README.md) | Status: MF9 accepted. "Current work" of the README names this spec |
| `laws/INDEX.md` | Done with this spec: what was read of the Income Tax Act 2007, of the Tax Administration Act 1994 and of IR860 |

[income-summary.md](income-summary.md) is not changed by this item, though the roadmap lists it: the part of a tax year is MF10's.

---

## 13. Where the code and its tests are

Functional tests are in `tests/Application.FunctionalTests/ManagedFunds/`, on the shared `FundTaxWorld` (the example of §1.1 in December 2021) with `FundTaxDb` and `FundTaxHttp`. The Application code is in `src/Application/ManagedFunds/Tax/` and the Domain code in `src/Domain/ManagedFunds/` unless a path is given.

| Part | Code | Tests |
| --- | --- | --- |
| The script and the mapping (§6) | `database/schema/0111_fund_tax.sql`; `src/Infrastructure/Data/Configurations/FundTaxConfiguration.cs` | integration `AppliedSchema/FundTaxSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs` |
| The rates, who may notify which, and the rate of a quarter (R4 to R7) | `src/Domain/Tax/PrescribedInvestorRates.cs`; `src/Domain/Entities/InvestorRateNotice.cs` | unit `Tax/PrescribedInvestorRatesTests.cs`, `Tax/InvestorRateNoticeTests.cs` |
| The routes of the notices and the fields of the tax profile (R1, R5, R37) | `src/Application/Interest/TaxProfiles/RecordInvestorRateNotice.cs`, `GetInvestorRateNotices.cs`, `TaxProfileDto.cs` | functional `Interest/InvestorRateNoticeRouteTests.cs` |
| The quarter of a day, the share of a day, the tax and the credits of a line, the exit test, the units and the six weeks (R8, R11, R13, R15 to R17, R20 to R22, R30) | `FundTaxRules.cs` | unit `ManagedFunds/FundTaxRulesTests.cs` |
| The attribution of a day (R9 to R12, R26, R36, R39) | `FundAttribution.cs`; `src/Domain/Entities/ManagedFund.cs`; `AttributeFundIncome.cs`, `FundAttributionQueries.cs` | unit `ManagedFunds/FundAttributionTests.cs`, `ManagedFundAttributedThroughTests.cs`; functional `FundAttributionTests.cs`, `FundTaxRouteTests.cs` |
| The quarter, held and released (R13 to R18, R40) | `FundTaxQuarter.cs`, `FundTaxLine.cs`; `WorkOutFundTaxQuarter.cs`, `ReleaseFundTaxQuarter.cs`, `FundTaxQuarterQueries.cs`, `FundTaxQuarterReader.cs` | unit `ManagedFunds/FundTaxQuarterTests.cs`; functional `FundTaxQuarterTests.cs`, `FundTaxRouteTests.cs` |
| The tax step: outcomes, Transactions, register lines, a failure (R19 to R26) | `ApplyFundTax.cs`; `src/Application/ManagedFunds/Dealing/DealFundDay.cs`; `UnitRegisterLine.cs`; `src/Domain/Entities/Transaction.cs` | unit `ManagedFunds/FundTaxPostingsTests.cs`; functional `FundTaxStepTests.cs` |
| The counts of the run (R26) | `src/Application/Valuations/Runs/RunValuations.cs`; `src/Domain/Entities/ValuationRun.cs` | unit `Valuations/ValuationRunTests.cs`; functional `Valuations/GetValuationRunsTests.cs` |
| What the fund owes: the valuation lines and the reserved cash (R27, R28) | `FundValuation.cs`; `src/Application/ManagedFunds/Valuations/FundDayLines.cs`, `Dealing/DealingReservations.cs` | unit `ManagedFunds/FundTaxValuationLineTests.cs`; functional `FundTaxPaymentTests.cs` |
| The record of a payment and its difference, the bank reconciliation, the close of the account (R29, R34, R35, R46) | `database/schema/0116_fund_tax_payments.sql`; `FundTaxPayment.cs`; `RecordFundTaxPayment.cs`; `src/Domain/Entities/BankStatementLine.cs`; `src/Application/BankReconciliations/ReconcileClientMoneyAccount.cs`, `BankFeed/BankRecalls.cs`, `Accounts/Commands/CloseAccount/CloseAccount.cs` | unit `ManagedFunds/FundTaxRecordedPaymentTests.cs`, `FundTaxPaymentRecordTests.cs`; integration `AppliedSchema/FundTaxPaymentsSchemaTests.cs`; functional `FundTaxPaymentTests.cs`, `FundTaxPaymentPartTests.cs` |
| The return, the statement and the words of the two reports (R31, R32) | `src/Domain/Performance/LegEffects.cs`; `src/Application/Performance/AccountFlows.cs`, `Reports/CustomerStatement/CustomerStatementReport.cs`, `Reports/CustomerPerformance/CustomerPerformanceReport.cs` | unit `Performance/LegEffectsTests.cs`, `Reports/CustomerStatement/`, `Reports/CustomerPerformance/`; functional `FundTaxReturnTests.cs` |
| Tax as a deal of a pricing error (R33) | `PricingErrorWorking.cs`, `PricingErrorDeal.cs`; `src/Application/ManagedFunds/PricingErrors/WorkOutPricingError.cs`, `Reports/CustomerPricingErrorNotice/`, `Reports/FundPricingError/` | unit `ManagedFunds/PricingErrorTaxDealTests.cs`, `Reports/CustomerPricingErrorNotice/`, `Reports/FundPricingError/`; functional `FundTaxPricingErrorTests.cs` |
| The unit holders for tax, the lines of an Account and the fields (R8, R38, R41, R42) | `UnitHolderTaxDetails.cs`, `AccountFundTaxLines.cs`; `UnitRegister.cs`; `src/Application/ManagedFunds/ManagedFundReader.cs`, `Transactions/TransactionLegReader.cs` | unit `ManagedFunds/UnitRegisterTests.cs`; functional `FundTaxRouteTests.cs` |
| What stays as it was (R45) | — | functional `CountedOnceTests.cs` |

---

## 14. History

| Date | Change |
| --- | --- |
| 2026-12-28 | Written for review (managed fund roadmap MF9) |
| 2026-12-28 | Accepted. The thirty-three points of §11 confirmed as recommended, Q16 as far as the rate and Q18 of the roadmap among them; the docs of §12 changed. "Found at acceptance" added to §11: R13, R16, R22, R29, R31 to R33, §5 and §6 |
| 2026-12-28 | Landed. "Found while building" added to §11. §10 and §13 say what is tested and where; the test plan and the suggested commits they held are gone |
| 2026-12-28 | [fund-tax-statements.md](fund-tax-statements.md) accepted: R23, R24, R45, the event of an applied quarter and its notice. R38, three fields and three filters. R40, R41, `documents` and `MakeExitNotices`. R44, answered. No tax changes. Accepted 2026-12-28, landed 2026-12-28 |
| 2026-12-29 | [fund-update.md](fund-update.md) accepted: R44, answered and refined: the attributions and the applied quarters, not the tax lines. No tax changes. Accepted 2026-12-29, landed 2026-12-29 |
| 2026-12-29 | [fund-limits.md](fund-limits.md) accepted: R9, R13, R36, the attribution and the quarters stop at the last PIE day. R44, answered. Accepted 2026-12-29, landed 2026-12-29 |
| 2027-01-01 | [adviser-portal-fund-tax.md](../adviser-portal/adviser-portal-fund-tax.md) accepted: §8 and §9, the pages of the Adviser Portal are that file. R44, answered for that portal. No rule changed. Landed 2027-01-01 |
| 2027-01-02 | [customer-portal-fund-tax.md](../customer-portal/customer-portal-fund-tax.md) accepted: §9, what a Customer reads is that file. No rule changed. Landed 2027-01-02 |
| 2027-01-02 | [back-office-fund-tax.md](../backoffice/back-office-fund-tax.md) accepted: §9, what a SystemAdmin reads is that file. No rule changed. Landed 2027-01-02 |
| 2027-01-02 | [rich-seed-fund-tax.md](rich-seed-fund-tax.md) accepted: R44 and §9.1, what the rich seed shows is that file. No rule changed. Landed 2027-01-02 |
| 2027-01-02 | [orders.md](orders.md) R36 changed: R28, a fill and a broken sell do not count the tax |
| 2027-01-02 | R29 changed and R46 new: a fund tax payment settles a part of a quarter, a whole one or several, and its line may have another amount, with a reason. R27, R28, R35, R40, R42, §5 to §8: what is outstanding, and the payments of a quarter. Script `0116`. `POST …/tax-payments` takes the place of `…/record-payment` |
