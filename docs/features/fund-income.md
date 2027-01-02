---
title: "Fund income: the taxable income of a managed fund by the day"
status: accepted
language: en
owner: ""
created: 2026-12-27
last_updated: 2027-01-02
related:
  - ../roadmaps/managed-fund-roadmap.md
  - ../roadmaps/fif-roadmap.md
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
  - fund-tax.md
  - fund-tax-statements.md
  - fund-update.md
  - fund-limits.md
  - valuation-run.md
  - account-valuation.md
  - instrument-tax-attributes.md
  - fif-income.md
  - tax-year-events.md
  - dividends.md
  - corporate-actions.md
  - interest-run.md
  - bank-returns.md
  - orders.md
  - outside-date-booking.md
  - market-data-history.md
  - closed-day-market-data.md
  - period-close.md
  - compliance-role.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
---

# Fund income: the taxable income of a managed fund by the day

Item **MF8** of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md), step 8 of its §9: "the income of the fund". It writes the roadmap's **Q15** and **Q17** as rules and the points of the item's "Also decide", and it answers what two specs before it left to it: [managed-funds.md](managed-funds.md) (MF1) R29 and [fund-charges.md](fund-charges.md) (MF5) R41. MF1 to MF7 are accepted and landed.

After MF7 a managed fund has a net asset value for every day, a unit price for every pricing day, unit holders who come in and go out at that price, charges inside the price, and a way to put a wrong price right. The platform knows nothing of the tax of a fund: a dividend and interest reach a fund account with no New Zealand tax taken off, and nothing says what the fund earned.

This slice adds the **fund tax settings**, in which the firm states the day from which a fund is taxed as a multi-rate PIE, and the **fund income** of each day from that day on: the income of the fund by kind, in lines, and its deductions, with the total that the tax of the unit holders will rest on. A holding that the foreign investment fund rules cover gives an amount for every day it is held, by the fair dividend rate periodic method. A dividend of a New Zealand share, or of an Australian share that those rules exempt, is income on its ex day, with its credits. Interest is income on the day the bank pays it. Each fund charge of the day is a deduction. Beside them the record lists what is not income, with the reason: a dividend that the periodic method already covers, and the proceeds of a sale.

It is the second algorithm of the roadmap, after the unit price. It is about the fund alone: no unit holder is read, and no tax is worked out.

New: the tables `FundTaxSettings`, `FundIncomes` and `FundIncomeLines`, one column on `ManagedFunds` and three on `ValuationRuns` (one script); an income step in the valuation run; the routes of §8; one problem code; five glossary terms. No permission, Transaction type, posting, line of a fund valuation, domain event, port, job, queue, AppHost resource or setting of a host. No change to a portal, a BFF allow-list, a seed or the simulator.

**Status is `accepted` (2026-12-27), landed 2026-12-28.** It is a build contract. Where the code and its tests are: §13. The twenty-six points of §11 were confirmed as recommended on 2026-12-27, and with them the answers Q15 and Q17 of the roadmap. The docs listed in §12 were changed with the acceptance; the row marked "with the code" when it landed. What building it found is in §11, "Found while building".

Nothing in this spec says that a fund is a portfolio investment entity, that the platform's figure is the taxable income that the Income Tax Act 2007 gives the fund, that a holding is treated as the law treats it, or that a firm which uses it meets the law (roadmap P9). The platform works out a figure from what the firm stated and from its own books. §11 names what was read and what was not.

---

## 1. Summary

| | After MF7 | After this slice |
| --- | --- | --- |
| What the platform knows of a fund's tax | Nothing. No New Zealand tax is withheld on a fund account ([managed-funds.md](managed-funds.md) R29) | The fund tax settings: the day from which the firm states the fund is a multi-rate PIE (R4, R5) |
| The choices of the Act | — | The Act's defaults, and none can be set: an attribution period of a day, the quarterly option, one investor class (R4) |
| The income of a fund | — | One fund income per fund and calendar day from that day on, with its lines (R7) |
| A holding under the foreign investment fund rules | — | For each day it is held at the start of: 5% × its value at the end of the day before ÷ the days in the tax year (R11) |
| A dividend of a New Zealand share or an exempt Australian share | Cash, and before that a line of the fund valuation | Income on its ex day: the gross amount with the imputation credit (R12) |
| A dividend of a holding under the periodic method | The same | Not income, and listed with the reason. Its foreign tax is a credit (R12) |
| Interest | Cash on the day the bank pays it | Income on that day (R13) |
| The proceeds of a sale | Cash | Not income, and listed with the reason (R14) |
| A fund charge of the day | An accrual row, inside the price | A deduction, in full (R15) |
| The total | — | `taxableAmount`: the income less the deductions. Below 0 it is the tax loss of the day (R18) |
| The credits | The imputation credit and the foreign tax stay on the entitlement | Summed for the day. Nothing uses them yet (R19) |
| A holding nobody classified | — | The income of the fund waits, and the price does not (R21) |
| A holding the platform does not work out | — | Its line says so, and the day is stored as not complete (R10, R20) |
| When it is worked out | — | In the valuation run, after the fund's day is stored, as a step of its own (R22, R26) |
| The record | — | Stored once and never changed (R24) |

The rule that distinguishes this slice: **the income of a day is what the valuation of that day first counted.** A dividend is income on the day it became a line of the fund valuation, interest on the day it became cash, a charge on the day it became a liability, and the amount of the periodic method rests on the stored value of the day before. No figure is valued a second time (roadmap P6).

### 1.1 Worked example

The fund is the `North Balanced Fund` of [fund-charges.md](fund-charges.md) §1.1: base currency NZD, one fund account in NZD and one in USD, a management fee of 1.00% a year, and the expense `Supervisor fee, year to February 2028`, 20.00000000 a day. All figures are invented and are worked out here once; they are the numbers of the tests (roadmap P11).

On Monday 2027-09-20 TenantAdmin A sends `POST /managed-funds/{id}/tax-settings` with `multiRatePieFrom` 2027-10-01. The first day of income is Friday 2027-10-01. It is in tax year 2028, 1 April 2027 to 31 March 2028, which has 366 days.

What the fund holds, and how each Instrument is classified for tax year 2028 ([instrument-tax-attributes.md](instrument-tax-attributes.md) R7):

| Instrument | Account | Issuer country | FIF treatment | Held |
| --- | --- | --- | --- | --- |
| `KORU` | NZD | NZ | `NotForeign` | 30,000 shares |
| `ACME.SIM` | USD | US | `Attributing` | 2,000 shares |
| `GLOBEX.SIM` | USD | US | `Attributing` | 1,000 shares, sold on Monday 10-04 |

What happens in the first week:

- `KORU` pays a dividend of 0.10 NZD a share with an imputation credit of 0.035 a share. It goes ex on Friday 10-01. The fund's entitlement: gross 3,000.00, imputation credit 1,050.00.
- The fund's bank pays interest of 120.55 NZD. The `Interest` Transaction is booked on 10-01 at 02:10 UTC.
- The fund sells its 1,000 `GLOBEX.SIM` for 50,900.00 USD. The fill is booked on Monday 10-04 at 15:00 UTC.
- `ACME.SIM` pays a dividend of 0.72 USD a share with 15% foreign tax. It goes ex on Wednesday 10-06: gross 1,440.00 USD, foreign tax 216.00 USD.

The stored rows that the lines read. The value of a holding is the `value` of its line in the stored valuation of the USD fund account, and the rate is the rate row that the fund valuation of the same day used:

| Day | `ACME.SIM`, USD | `GLOBEX.SIM`, USD | Rate row USD → NZD | Assets of the fund valuation, NZD | Management fee accrued |
| --- | --- | --- | --- | --- | --- |
| Thu 09-30 | 150,000.00 | 50,000.00 | 1.6500 | | |
| Fri 10-01 | 150,600.00 | 50,400.00 | 1.6520 | 1,098,572.00 | 30.09786301 |
| Sat 10-02 | 150,600.00 | 50,400.00 | 1.6520, Friday's | 1,098,410.00 | 30.09342466 |
| Sun 10-03 | 150,600.00 | 50,400.00 | 1.6520, Friday's | | |
| Mon 10-04 | 151,000.00 | — | 1.6480 | 1,099,105.00 | 30.11246575 |
| Tue 10-05 | 151,200.00 | — | 1.6450 | | |
| Wed 10-06 | 149,800.00 | — | 1.6400 | 1,097,300.00 | 30.06301370 |

The fund income of four of the days:

| Day | Holdings (periodic method) | Dividends | Interest | Assessable income | Deductions | Taxable amount | Not income | Credits |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Fri 10-01 | 33.81147541 + 11.27049180 | 4,050.00 | 120.55 | 4,215.63196721 | 50.09786301 | **4,165.53410420** | — | Imputation 1,050.00 |
| Sat 10-02 | 33.98786885 + 11.37442623 | — | — | 45.36229508 | 50.09342466 | **−4.73112958** | — | — |
| Mon 10-04 | 33.98786885 + 11.37442623 | — | — | 45.36229508 | 50.11246575 | **−4.75017067** | Proceeds 83,883.20 | — |
| Wed 10-06 | 33.97868852 | — | — | 33.97868852 | 50.06301370 | **−16.08432518** | Dividend 2,361.60 | Foreign tax 354.24 |

How the rows are worked out:

- **10-01.** `ACME.SIM` was worth 150,000.00 USD at the end of 09-30: 150,000.00 × 1.6500 = 247,500.00 NZD. The periodic method: 0.05 × 247,500.00 ÷ 366 = 33.811475409…, kept as 33.81147541. `GLOBEX.SIM`: 50,000.00 × 1.6500 = 82,500.00, and 0.05 × 82,500.00 ÷ 366 = 11.27049180. `KORU` is `NotForeign` and gives nothing for being held. Its dividend is income on its ex day: 3,000.00 + 1,050.00 = 4,050.00. Interest: 120.55. Assessable income: 33.81147541 + 11.27049180 + 4,050.00 + 120.55 = 4,215.63196721. The management fee of the day is 1.00 ÷ 100 × 1,098,572.00 ÷ 365 = 30.09786301 ([fund-charges.md](fund-charges.md) R14), and the expense 20.00000000: deductions 50.09786301. Taxable amount: 4,165.53410420.
- **10-02.** A Saturday is a day like any other. The values are those of the stored valuations of 10-01, at the rate row of the fund valuation of 10-01: 150,600.00 × 1.6520 = 248,791.20, and 0.05 × 248,791.20 ÷ 366 = 33.98786885. 50,400.00 × 1.6520 = 83,260.80, which gives 11.37442623. Deductions: 30.09342466 + 20.00000000. The day has a **tax loss** of 4.73112958.
- **10-04.** The stored valuations of Sunday carry Friday's closes and Friday's rate row, so the two holding lines are those of 10-02. `GLOBEX.SIM` was held at the start of the day, so it has its line for the whole day although it was sold at 15:00. The proceeds, 50,900.00 × 1.6480 = 83,883.20 NZD, are a line that is not income, with the reason `FairDividendRateMethod`. From 10-05 `GLOBEX.SIM` has no line.
- **10-06.** 151,200.00 × 1.6450 = 248,724.00, and 0.05 × 248,724.00 ÷ 366 = 33.97868852. The dividend of `ACME.SIM`, 1,440.00 × 1.6400 = 2,361.60 NZD, is not income: the periodic method already covers what the holding earns. Its foreign tax, 216.00 × 1.6400 = 354.24 NZD, is a credit of the day.

A holding that nobody classified. On Thursday 10-07 the fund buys 100 `NEWCO.SIM`, an Instrument with no FIF treatment row. It is not held at the start of 10-07, so the income of 10-07 is stored. It is held at the start of Friday 10-08: the run of 10-10 stores the fund valuation and the price of 10-08 as usual, and stores no income for 10-08. `incomeThrough` stays 10-07. On Tuesday 10-12 a person with `instruments.manage` classifies `NEWCO.SIM` as `Attributing` from tax year 2028. The next run stores the income of 10-08 and of every day after it up to the fund's `valuedThrough`.

Who reads what:

| Who asks | Route | Answer |
| --- | --- | --- |
| TenantAdmin | `GET /managed-funds/{id}/income/2027-10-01` | 200: the item of §8.1 with six lines |
| TenantAdmin | `GET /managed-funds/{id}/income?from=2027-10-01&to=2027-10-06` | Six items, newest first, each with its totals |
| TenantAdmin, on 10-11 | `GET /managed-funds/{id}/tax-settings` | `incomeThrough` 2027-10-07, and `waitingFor`: 2027-10-08, `NEWCO.SIM` |
| TenantAdmin | `PUT /managed-funds/{id}/tax-settings` on 2027-10-02 | 409 `fund_tax_settings_in_effect` |
| ComplianceOfficer, SystemAdmin | The three reads | 200 |
| Adviser, Customer | Any route of this slice | 403 |
| TenantAdmin of another Tenant | Any of them | 404 |

What the example shows:

- **Every figure can be checked from the read.** A line shows the stored value or amount it read, the rate row and its own amount; the totals are sums of the lines.
- **Two divisors.** The management fee divides by 365 in every year. The periodic method divides by the days in the tax year, 366 in tax year 2028 (R11).
- **A loss is an ordinary day.** A fund that holds mostly New Zealand shares earns little that is taxed between two dividends, and its charges are deductions every day. MF9 turns the loss of a day into a credit of each unit holder.
- **A dividend is counted once, and not always as income.** `KORU`'s is income with its credit. `ACME.SIM`'s is not, and its foreign tax is still a credit.
- **A missing classification holds the income and nothing else.** The fund is valued, priced and dealt in while its income waits.

---

## 2. Scope

**In**

- Domain: `FundTaxSettings`; `FundIncome` and `FundIncomeLine` with their kinds, statuses and reasons; `FundIncomeRules`: the tax year of a day, the amount of the periodic method, what a treatment makes of a holding, a dividend and a sale, the totals; `incomeThrough` on a managed fund.
- Application: the commands and queries of §7 under `src/Application/ManagedFunds/Income/`; the income step of the valuation run.
- Database: one script (§6).
- HTTP: the routes of §8.
- Tests: §10, with the cross-tenant 404, and the worked example of §1.1 as fixed numbers.

**Out**

- The tax of a unit holder: the prescribed investor rate, the income attributed to each unit holder, the tax of a quarter, the units cancelled for it, the use and the limit of a credit, and the fund's debt to Inland Revenue. All MF9.
- The statement of a tax year, the returns and the figures for Inland Revenue: MF10. The return of a fund after tax: MF11. The investor and investment tests of a PIE: MF12.
- Pages in the Adviser Portal and the Back Office, the BFF allow-lists and tax settings on the seeded fund: a portal spec of this item (roadmap §9). The routes of this slice are called from Scalar and from tests.
- Any other kind of PIE and any other choice: a listed PIE, a foreign investment PIE, an attribution period of a month or a quarter, the exit option, provisional tax, more than one investor class (roadmap P8, §7).
- A fund that stops being a multi-rate PIE. The settings have no last day.
- What a fund held before its first day as a PIE: the deemed sale and purchase at market value on that day, a formation loss and its use. A land loss. The taxable amount of a day is its net amount (R18).
- A holding the platform does not work out: one classified `ExemptOther` or `AttributingNoFdr` (R10). The comparative value method, the deemed rate of return, the cost method and the attributable FIF income method for a fund.
- A direct income interest of 10% or more in a foreign company, which section EX 53(5) takes out of the opening value: the platform does not hold the shares a company has on issue (roadmap MF12).
- A share that is not an ordinary share. A fixed-rate share and a non-participating redeemable share are outside section CX 55 (its subsection (4)); the treatment rows do not say what kind of share an Instrument is.
- A fund that holds a unit of a fund, a share of a listed PIE, a bond, a derivative, property or an unlisted share (roadmap §7, Q17). An Instrument of such a kind that is classified `NotForeign` is treated as a New Zealand share, which it is not.
- A gain or a loss on cash in another currency, and on a conversion (roadmap §7).
- Interest that the bank has not paid ([fund-valuation.md](fund-valuation.md) R9).
- Tax that somebody outside withheld before the money reached the fund's bank account: resident withholding tax, and foreign tax beyond the rate that the dividend states. The platform does not see it ([managed-funds.md](managed-funds.md) R29). Whether a fund has RWT-exempt status is the firm's to know.
- The tax of a firm compensation payment and of the rest of a pricing error: MF9 ([fund-pricing-errors.md](fund-pricing-errors.md) R46).
- An expense that is not a deduction. Every fund charge is one in full (R15).
- GST (roadmap §7).
- Working a stored day out again, and a correction of a stored day (R24).

---

## 3. Stories

1. As a TenantAdmin I state the day from which a fund is a multi-rate PIE, so that the platform works out its income from that day.
2. As a TenantAdmin I read the income of a fund for a day in lines, each with the figure it came from, so that I can check it by hand.
3. As a TenantAdmin I read beside the income what is not income and why, so that nothing the fund received is missing from the page.
4. As a TenantAdmin I see which holding keeps the income of a fund waiting, so that somebody classifies it.
5. As a TenantAdmin I see which day is not complete and which line is the cause, so that the firm's tax adviser deals with it.
6. As a ComplianceOfficer I read the tax settings and the income of each day, and write nothing.
7. As the author of MF9 I find one stored record per fund and day with the taxable amount and the credits, to attribute to the unit holders of that day.

---

## 4. Rules

### 4.1 Access and words

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission. The reads of R28 to R30 take `managed-funds.read` (SystemAdmin, TenantAdmin, ComplianceOfficer; [managed-funds.md](managed-funds.md) R1). The writes of R5 take `managed-funds.manage` (TenantAdmin). An Adviser and a Customer hold neither → 403. Missing or dead Bearer → 401, never 302. A disabled current Tenant → 403. A fund of another Tenant, or an unknown id → 404, not 403. A TenantAdmin and a ComplianceOfficer name no Tenant: a `tenantId` in a query or a body → 400. A SystemAdmin reads the fund of any Tenant by its id. Path ids and JSON ids are PublicId. The FIF treatment of an Instrument is still written with `instruments.manage` ([instrument-tax-attributes.md](instrument-tax-attributes.md) R1). |
| R2 | **Who does what** (roadmap Q20). A TenantAdmin writes the tax settings of a fund; one person is enough, as for the pricing settings and the management fee rate. A person with `instruments.manage` classifies an Instrument, as today. The `worker` works out the income of each day. A SystemAdmin and a ComplianceOfficer read. An Adviser and a Customer read nothing of this slice. No role is added. |
| R3 | **Words** (roadmap Q24). The **fund tax settings** are the firm's statement of how a managed fund is taxed. The **fund income** of a day is the stored record of what a managed fund earned on one UTC day, as the platform works it out for tax: its lines and its totals. A **fund income line** is one source of that day: a holding, a dividend, interest, a sale or a fund charge. The **taxable amount** of a day is the income of its lines less their deductions; above 0 it is the taxable income of the day and below 0 its tax loss. The **fair dividend rate periodic method** is the method of R11. "Multi-rate PIE", "attribution period" and "investor class" are words of the Income Tax Act 2007; the platform uses the first in one field name and claims with it no more than that the firm said so (roadmap P9). Fund income is not *fee income*, which is the firm's, and not the *FIF income* of a Customer for a tax year. |

### 4.2 The fund tax settings

| ID | Rule |
| --- | --- |
| R4 | **What they state** (roadmap Q15, P8). A fund has at most one record of tax settings, with one field: `multiRatePieFrom`, a day. With it the firm states that the fund is a multi-rate PIE from that day. Everything else is fixed in this version and is not stored: the attribution period is a day, the fund uses the quarterly option, it has one investor class ([managed-funds.md](managed-funds.md) R9), and an amount in another currency is converted at the rate of its day (R17). They are what the Act gives a fund that chooses nothing. A fund with no tax settings has no fund income, and nothing else about it changes. The record may also hold the IRD number of the fund, which is no part of what the settings state ([fund-tax-statements.md](fund-tax-statements.md) R7; accepted 2026-12-28, landed 2026-12-28). The record gains a second day, `multiRatePieTo`, or `null`: the last PIE day, through which the firm states that the fund is a multi-rate PIE and not after it ([fund-limits.md](fund-limits.md) R24; accepted 2026-12-29, landed 2026-12-29). |
| R5 | **Write.** `POST /managed-funds/{id}/tax-settings` (`managed-funds.manage`) with `multiRatePieFrom` → 201 `{ "id" }` with `Location`. The fund's base currency must be `NZD`: else 400 under the empty `errors` key, `The income of a fund is worked out for a fund in NZD only.` `multiRatePieFrom` must be after the platform's UTC date (else 400 `errors.MultiRatePieFrom`, `MultiRatePieFrom must be after today (UTC).`) and not before the fund's `startDate` (else 400 `errors.MultiRatePieFrom`, `MultiRatePieFrom cannot be before the start day of the fund.`). A fund that has tax settings → 400 under the empty `errors` key, `The fund already has tax settings.` A Closed fund → 400, `The fund is closed.` The record keeps the caller and the platform time as stated by and at. The settings are **in effect** when `multiRatePieFrom` is on or before today; otherwise they are **pending**. Only pending settings may be changed (`PUT /managed-funds/{id}/tax-settings` with `multiRatePieFrom` and `rowVersion` → 204, with the same checks, and the caller becomes the person who stated them) or deleted (`DELETE /managed-funds/{id}/tax-settings` → 204). Settings in effect → 409 `fund_tax_settings_in_effect`. No settings → 404. Missing `rowVersion` → 400; stale → 409 `stale_row_version`. No `Idempotency-Key`: a repeat of a create is refused. A fund needs no unit and no account to have tax settings. A delete on a Closed fund is refused as a change is: 400, `The fund is closed.` The start day of a fund with no account and no valued day may still move ([managed-funds.md](managed-funds.md) R6), and never past `multiRatePieFrom`: `PUT /managed-funds/{id}` with such a `startDate` → 400 `errors.StartDate`, `The start day cannot be after the day from which the fund is a multi-rate PIE.` A create and a change of the settings also move the `rowVersion` of the fund, so a change of the fund that was read before them is stale: 409 `stale_row_version`. `PUT /managed-funds/{id}/tax-settings/ird-number` writes the IRD number of the fund at any time, also in effect and on a Closed fund: `fund_tax_settings_in_effect` does not reach it, and it does not move the `rowVersion` of the fund ([fund-tax-statements.md](fund-tax-statements.md) R7; accepted 2026-12-28, landed 2026-12-28). `PUT /managed-funds/{id}/tax-settings/last-day` writes the last PIE day, today or a day to come, and takes it away while it has not passed. A change of pending settings keeps `multiRatePieFrom` on or before it, and a delete takes it with them. Once the day has passed the settings have ended: a create, a change, a delete and a write of the last day → 409 `fund_tax_settings_ended` ([fund-limits.md](fund-limits.md) R24; accepted 2026-12-29, landed 2026-12-29). The last PIE day of fund-limits R24 is stated on the page of [adviser-portal-fund-limits.md](../adviser-portal/adviser-portal-fund-limits.md) (FL25 to FL27; accepted and landed 2027-01-01). |
| R6 | **Invariant.** No write changes whether a day on or before today is a day of income. A day is worked out two days after it at the earliest (R8). So the first day of income of a fund never moves once it has come, and no stored fund income is for a day before it. R5 exists to hold this, its refusal of a later start day too: every day of income has a fund valuation. |

### 4.3 The income of a day

| ID | Rule |
| --- | --- |
| R7 | **One record per fund and day.** A fund income is stored for every UTC calendar day from the fund's `multiRatePieFrom` on, whatever the weekday and whatever the status of the fund: the attribution period is a day, and a fund valuation exists for every day ([fund-valuation.md](fund-valuation.md) R4). The **tax year of day `d`** is named by the calendar year it ends in ([instrument-tax-attributes.md](instrument-tax-attributes.md) R8) and is read from the date as written: a day from 1 April of year `Y − 1` to 31 March of year `Y` is in tax year `Y`. `daysInTaxYear` is 366 when that tax year contains a 29 February and 365 otherwise. The fund's day is the UTC day of its valuation, and it is the fund's day for tax too; the tax year of a Customer's Transaction stays in New Zealand time ([tax-year-events.md](tax-year-events.md)). No fund income is stored for a day after the last PIE day ([fund-limits.md](fund-limits.md) R25; accepted 2026-12-29, landed 2026-12-29). |
| R8 | **One source** (roadmap P6). The income of day `d` reads rows that are stored when it is worked out and that do not change afterwards: the fund valuation of `d − 1` and the stored valuations of the fund's accounts that it names (R11), the dividend entitlements of the fund's accounts (R12), the `Interest` and `Sell` Transactions booked on `d` on the fund's accounts (R13, R14), the fund charge accrual rows of `d` (R15), the stored rate rows of R17, and the FIF treatment of each Instrument as it is at that moment (R10). It values nothing again and reads no price row and no cost. It is worked out only when the fund valuation of `d` is stored (R21), so on `d + 2` at the earliest ([fund-valuation.md](fund-valuation.md) R3). From then on no Transaction is booked on `d` on a fund account: a stored day is not an open day ([outside-date-booking.md](outside-date-booking.md) R6, R27). |
| R9 | **Income through.** A fund with tax settings has `incomeThrough`: the last day a fund income is stored for, `null` before the first. The days are stored in order, without a gap: the next day is the day after `incomeThrough`, or `multiRatePieFrom` when it is `null`. It only moves forward, one day with each fund income, and it is never after the fund's `valuedThrough`. So a missing record always means "not worked out yet". It stops at the last PIE day ([fund-limits.md](fund-limits.md) R25; accepted 2026-12-29, landed 2026-12-29). |

### 4.4 The lines

| ID | Rule |
| --- | --- |
| R10 | **By the treatment of the Instrument** (roadmap Q17). A line about an Instrument reads `Instrument.FifTreatmentFor(Y)`, with `Y` the tax year of the day ([instrument-tax-attributes.md](instrument-tax-attributes.md) R11), and stores the value it read. The table below says what each treatment makes of a holding, a dividend and a sale. The platform works a fund out under three treatments: `NotForeign`, `ExemptAsxListed` and `Attributing`. `ExemptOther` and `AttributingNoFdr` give a line with the status `NotWorkedOut` and the reason `Treatment`: a person has said what the holding is, and it is of a kind this slice has no rule for (§2). `NotClassified` gives no line: the fund waits (R21). What each stored value states does not change ([instrument-tax-attributes.md](instrument-tax-attributes.md) R13); §11 says how far that statement is the test that the Act sets for a fund. |
| R11 | **Holding line: the fair dividend rate periodic method.** For day `d`, `V` is the fund valuation of `d − 1`. Each `Account` line of `V` names the stored valuation of one fund account for `d − 1`, and each line of that stored valuation with a quantity above 0 is a holding **held at the start of `d`**. A holding whose treatment is `Attributing` has a line with the status `Income`. Its `openingValue` is the `value` of the stored valuation line, folded into NZD at the rate row that the `Account` line of `V` stored (R17). Its `amount` is `Round(rate × openingValue ÷ daysInTaxYear, 8, AwayFromZero)`, with `rate` the value of `FairDividendRate.For(Y)`, 0.05 ([fif-income.md](fif-income.md) R7). The line stores the quantity, the opening value, the rate and the rows it read. A stored valuation line with no `value` → `NotWorkedOut` with the reason `NotValued`; an `Account` line of `V` that is not `Counted`, or that stored no rate row because the total of its account was 0 → `NotWorkedOut` with the reason `NoRate`, unless the value of the holding is 0, which needs no rate. A holding bought during `d` is not in the opening value of `d` and has its first line on `d + 1`; a holding sold during `d` has its line for `d` in full. There is no quick sale adjustment: it is zero for a period of one day. When the fund has no fund valuation of `d − 1`, because `d` is its start day, the day has no holding line. |
| R12 | **Dividend line.** An entitlement of a corporate action of kind `Dividend` on a fund account of the fund, not `NotApplied`, is counted **once**: on the earliest day `d` that is on or after its ex day ([fund-valuation.md](fund-valuation.md) R10) and whose fund valuation was stored after the dividend became effective. That is the first fund valuation that could count the dividend. A dividend that is effective on its ex day is so counted on its ex day; one that a person entered late is counted on the first day stored after it, with its `exDay` on the line. An entitlement whose ex day is before `multiRatePieFrom` is never counted. **On the last PIE day** ([fund-limits.md](fund-limits.md) R25) the second condition does not apply: no later day could count the dividend, so that day counts every entitlement that no day has counted and whose ex day is on or before it, also when the dividend became effective after the fund valuation of the day was stored. One that becomes effective after the income of the last PIE day is stored is counted on no day, and the read of R28 lists it. The figures are those of the entitlement ([dividends.md](dividends.md) R14), in the dividend's quote currency, folded at the rate of `d` (R17). `NotForeign` and `ExemptAsxListed`: status `Income`, `amount` = `grossAmount + imputationCredit`. `Attributing`: status `NotIncome` with the reason `FairDividendRateMethod`, `amount` = `grossAmount`. Every dividend line stores `imputationCredit` and `foreignTax`. The dividend's `taxSource` is not read. The `Dividend` Transaction, the fund's receipt and the day the money arrives are not read: the income is the entitlement's, as the line of the fund valuation was. |
| R13 | **Interest line.** Each Transaction of type `Interest` on a fund account of the fund whose `bookedAt` is on `d` (from 00:00 UTC of `d`, before 00:00 UTC of `d + 1`), and that is not reversed when the day is worked out, has a line with the status `Income`. A recall by the bank reverses one ([bank-returns.md](bank-returns.md) R3); after the day is stored it changes nothing (R24). Its `amount` is the `Principal` leg, in the Account's currency, folded at the rate of `d`. It is the bank's interest of [managed-funds.md](managed-funds.md) R23; the interest run never accrues a fund account. |
| R14 | **Disposal line.** Each Transaction of type `Sell` on a fund account of the fund whose `bookedAt` is on `d`, and that is not reversed when the day is worked out, has a line with the status `NotIncome`. Its `amount` is the proceeds, the `Principal` cash leg, folded at the rate of `d`. The reason is `ExcludedShareProceeds` for `NotForeign` and `ExemptAsxListed`, and `FairDividendRateMethod` for `Attributing`. The line shows that the money was seen and why it is not taxed; no gain is worked out and no cost is read. |
| R15 | **Deduction lines** ([fund-charges.md](fund-charges.md) R41). Each fund charge accrual row of `d` has a line with the status `Deduction`: kind `ManagementFee` for the row of the management fee, kind `Expense` for the row of an expense, which the line names. Its `amount` is the amount of the row, with its 8 decimals, in the fund's base currency. **A charge is a deduction in full, on the day it accrues**, also when part of what the fund earns is not income. A row that was accrued on an incomplete fund valuation is read as stored. The `Fee` Transaction that later pays the charge is not read: paying a charge changes no income. |
| R16 | **What has no line.** The change in the value of a holding: it is nobody's income while the fund holds it, and when it is sold the proceeds are a line of R14. A `Buy`. A conversion between two accounts of the fund. A deposit by reference. The entries of a dealing settlement. The `Fee` Transaction of a fund charge payment. A split, a consolidation and a bonus. An adjustment and a Reversal. The receivable, the payable and the `TransferIn` of a pricing error. Interest that the bank has not paid. A line of a fund valuation as such. |
| R17 | **The fold.** A figure in the currency `C` of a fund account is folded into NZD as a line of a fund valuation is ([fund-valuation.md](fund-valuation.md) R12). With `C` = NZD the line has no `fx`. A holding line takes the rate row that the `Account` line of `V` stored: the value of the end of `d − 1` at the rate of `d − 1`. A dividend, an interest and a disposal line take `IFxRate.GetRateDetailAsync(C, NZD, d)`, with the age limit and the closed-day rule of fund-valuation R12; no row or a stale row → the line is `NotWorkedOut` with the reason `NoRate`. A figure of 0 is folded to 0 and needs no rate. A folded figure is `Round(figure × rate, 2, AwayFromZero)`. The line stores the rate, its date and its source. This is the conversion "on the day for which the market value is determined or on which the amount is derived" of the Act; the average of the rates of the 15th of each month is not offered. |

What a treatment makes of each source (R10):

| Treatment for the tax year of the day | Held at the start of the day (R11) | A dividend (R12) | A sale (R14) |
| --- | --- | --- | --- |
| `NotForeign` | No line | `Income`: gross + imputation credit | `NotIncome`, `ExcludedShareProceeds` |
| `ExemptAsxListed` | No line | `Income`: gross + imputation credit | `NotIncome`, `ExcludedShareProceeds` |
| `Attributing` | `Income`: the amount of the periodic method | `NotIncome`, `FairDividendRateMethod`; its foreign tax is a credit | `NotIncome`, `FairDividendRateMethod` |
| `ExemptOther`, `AttributingNoFdr` | `NotWorkedOut`, `Treatment` | `NotWorkedOut`, `Treatment` | `NotWorkedOut`, `Treatment` |
| `NotClassified` | The fund waits (R21) | The fund waits | The fund waits |

### 4.5 The totals

| ID | Rule |
| --- | --- |
| R18 | **Totals.** All in NZD with 8 decimals. `assessableIncome` is the sum of the `amount` of the lines with the status `Income`. `deductions` is the sum of the `amount` of the lines with the status `Deduction`. `netAmount = assessableIncome − deductions`. `taxableAmount = netAmount`: no formation loss and no land loss is taken off (§2). A `taxableAmount` above 0 is the taxable income of the day; below 0 it is the tax loss of the day. No loss is carried to another day: each day stands by itself, and MF9 attributes the loss of a day as it attributes the income of a day. `notIncomeAmount` is the sum of the `amount` of the `NotIncome` lines; it is shown and enters no other figure. Nothing is rounded to the cent here: the tax is. |
| R19 | **Credits.** `imputationCredits` is the sum of the `imputationCredit` of the dividend lines with the status `Income`. `foreignTaxCredits` is the sum of the `foreignTax` of the dividend lines with the status `Income` or `NotIncome`: the foreign tax on a dividend that the periodic method covers is still a credit. Both are in NZD with 2 decimals. The platform records them for the day. It uses none, limits none and attributes none: the Act limits a foreign tax credit by the New Zealand tax on the income it belongs to, per unit holder, and that is MF9's. MF9 is answered: each credit is shared among the unit holders of the day, foreign tax is used up to the tax of the same unit holder and imputation credits in full ([fund-tax.md](fund-tax.md) R11, R16; accepted 2026-12-28, landed 2026-12-28). |
| R20 | **Complete.** A fund income is **complete** when no line is `NotWorkedOut`. `incompleteLines` is the number of lines that are. When it is not complete, the totals leave out those lines, and their credits. They are then not the income of the fund, and the record says so. A line is `NotWorkedOut` for a reason that no later run can remove: a stored valuation that left a holding out never changes, and a person has said what an `ExemptOther` holding is. So an incomplete day is stored with its mark and is not worked out again, as an incomplete fund valuation is ([fund-valuation.md](fund-valuation.md) R15). What the tax of a quarter does with an incomplete day is MF9's. A line that is `NotWorkedOut` has no `amount`: it is `null`, not 0. It keeps the figure it read as `sourceAmount`, `null` only when the stored valuation has no value. With the reason `NoRate` its folded figures and its `fx` are `null` too. When more than one reason applies, the line has the first of `Treatment`, `NotValued` and `NoRate`. MF9 is answered: a quarter with such a day is held until a TenantAdmin releases it as worked out ([fund-tax.md](fund-tax.md) R18; accepted 2026-12-28, landed 2026-12-28). |

### 4.6 Storing a day

| ID | Rule |
| --- | --- |
| R21 | **The fund waits.** Day `d` is worked out only when the fund valuation of `d` is stored. And it is not worked out while an Instrument of the day is `NotClassified` for the tax year of `d`: an Instrument held at the start of `d` (R11), of a dividend that would be counted on `d` (R12), or of a sale booked on `d` (R14). Nothing is then stored for `d` or for a later day, and `incomeThrough` stays. The next run takes the fund up at `d`. This is the one thing a person can still say, so the platform waits for it; every other gap is stored with its mark (R20). An exemption row stands for its own tax year only ([instrument-tax-attributes.md](instrument-tax-attributes.md) R10), so on 1 April the income of a fund that holds an `ExemptAsxListed` share waits until a person has confirmed the exemption for the new tax year. A fund whose income waits is valued, priced and dealt in as any fund: the wait holds no fund valuation, no price, no deal and no payment. It is not a failure. |
| R22 | **Work out through a day.** For each day `d` from the day after `incomeThrough` (or `multiRatePieFrom`) up to the fund's `valuedThrough`, in order, in one database transaction: the platform locks the `ManagedFunds` row for update, reads `incomeThrough` again under the lock, and when `d` is the next day, checks R21, builds the lines (R10 to R17) and the totals (R18 to R20), stores the fund income with its lines (R23) and sets `incomeThrough` to `d`. When `incomeThrough` is already `d` or later, it stores nothing for `d`. It is a database transaction of its own, after the one that stored the fund valuation and the price of the day: the tax of a fund is paid by cancelling units and not out of the price (roadmap §1.3), so the price of a day does not wait for the income of that day. |
| R23 | **Exactly once, and what is stored.** Each `(fund, day)` has at most one fund income, held by R22 and a unique index. A dividend entitlement, a Transaction and an accrual row are each named by at most one line, held by unique indexes. Stored: the day, the tax year, `daysInTaxYear`, the fund valuation of the day, the totals and the credits, `complete`, `incompleteLines`, the run and the time (`workedOutAt`). Per line: the kind, the status, the reason, the Instrument and the treatment read, the fund account, the row it read (a stored valuation line, an entitlement, a Transaction or an accrual row), `currency`, `sourceAmount`, the rate row, `amount`, and for its kind the quantity, the opening value, the rate of the method, the ex day, `imputationCredit` and `foreignTax`. The amounts are stored, not read back from their source: the treatment row and the fold are part of them. |
| R24 | **Never changed** (roadmap P2). A fund income and its lines are never updated or deleted: not when an Instrument is classified again, not when a missing rate row is inserted later, not when a dividend is entered late, corrected or ended by two people, not when an adjustment or a Reversal is booked on a fund account, not when a ledger replay restates a leg ([ADR 0022](../adr/0022-derived-cost-restated-in-place.md) rule 14), not when a pricing error is recorded for the day, and not when the fund is closed. A dividend that is learned later is counted on a later day (R12); one that is learned after the income of the last PIE day is stored is counted on none, and is listed (R28). What was counted from a dividend that is ended afterwards stays, and the dividend shows it ([dividends.md](dividends.md) R49, R70): the firm takes it to the tax adviser of the fund. One that no day counted before its end is never counted. Nothing else that is learned later reaches a stored day; an error in the tax of a fund has its own rule in the Act, which MF9 reads. |
| R25 | **A failure.** A failure while a day is worked out or stored (any exception) rolls that day back and is logged with the fund's PublicId and the day. The income of that fund stops there, the fund is counted in `fundsFailed` of the run, once, and in `fundsProcessed` also when it had no day to value, as for a failed payment of the management fee ([fund-charges.md](fund-charges.md) R24), and the run goes on with the next fund. The fund valuations, the prices and the deals that the run stored for the fund stay. The next run starts the income of the fund at the failed day again. |

### 4.7 In the valuation run

| ID | Rule |
| --- | --- |
| R26 | **The income step.** Inside step 2 of a valuation run ([fund-units.md](fund-units.md) R34), for each managed fund in turn, after its days, its dealing and the payment of its management fee ([fund-charges.md](fund-charges.md) R24), comes the income of the fund: R22, through the fund's `valuedThrough`. A fund with no tax settings, or with settings that are pending, is skipped. There is no job, queue or run record of its own, and `POST /valuation-runs` works the income out with the rest. The stored run gains three counts: `fundIncomeDays` (fund incomes stored), `fundIncomeDaysIncomplete` (of those, the ones with `complete` `false`) and `fundsIncomeWaiting` (the funds that stopped at an Instrument that is not classified). A fund for which the run stored an income and no fund valuation is not counted in `fundsProcessed`. The step reads local tables only and calls no outside party. A job in which the income of any fund failed is reported to Hangfire as failed after every Tenant was tried ([fund-valuation.md](fund-valuation.md) R23). The step skips a fund whose `incomeThrough` has reached its last PIE day ([fund-limits.md](fund-limits.md) R25; accepted 2026-12-29, landed 2026-12-29). |
| R27 | **The first run for a fund** works out every day from `multiRatePieFrom` through the fund's `valuedThrough`. After the deploy every fund has no tax settings and `incomeThrough` `null`, and no run stores a fund income until a TenantAdmin has stated the settings and their day has come. |

### 4.8 Reads

| ID | Rule |
| --- | --- |
| R28 | **Tax settings.** `GET /managed-funds/{id}/tax-settings` → `{ id, multiRatePieFrom, state, attributionPeriod, calculationOption, incomeThrough, waitingFor, statedBy, statedAt, rowVersion }`; no settings → 404. `state` is `Pending` or `InEffect`. `attributionPeriod` is always `Day` and `calculationOption` always `Quarterly`: they are not stored (R4) and are given so that a page states them without a text of its own. `waitingFor` is worked out on the read: when the next day of income is on or before the fund's `valuedThrough` and an Instrument of that day is `NotClassified` (R21), `{ date, instruments }` with each Instrument as `{ instrumentId, symbol, name }`; else `null`. A person is `{ id, name }`. The fund item and the list item of a managed fund ([managed-funds.md](managed-funds.md) R8) gain `multiRatePieFrom` and `incomeThrough`, each a date or `null`. The item also carries `attributedThrough`, a date or `null`: the last day whose income is attributed to the unit holders ([fund-tax.md](fund-tax.md) R9, R42; accepted 2026-12-28, landed 2026-12-28). And `irdNumber`, in full or `null` ([fund-tax-statements.md](fund-tax-statements.md) R7, R48; accepted 2026-12-28, landed 2026-12-28). And `multiRatePieTo`, `lastDayStatedBy`, `lastDayStatedAt` and `ended`; `waitingFor` is `null` once the income has reached the last PIE day. The fund item and the list item gain `multiRatePieTo` ([fund-limits.md](fund-limits.md) R34; accepted 2026-12-29, landed 2026-12-29). And `uncountedDividends`: once `incomeThrough` has reached the last PIE day, one entry for each entitlement of the fund's accounts to a dividend that no day has counted, that is not `NotApplied` and whose ex day is from `multiRatePieFrom` through that day; an empty list before, and for a fund with no last PIE day. An entry is `{ corporateActionId, instrumentId, symbol, name, accountId, accountName, exDay, currency, grossAmount, imputationCredit, foreignTax }`, with the three figures as the entitlement has them, in `currency`; sorted by `exDay`, then `symbol`. The platform works out no income and no tax of them: no stored day and no quarter changes, and the firm takes them to the tax adviser of the fund. |
| R29 | **Series.** `GET /managed-funds/{id}/income` → list envelope of `{ date, taxYear, assessableIncome, deductions, taxableAmount, notIncomeAmount, imputationCredits, foreignTaxCredits, complete, incompleteLines }`, newest day first. Optional filters: `from` and `to` (days, inclusive, as `yyyy-MM-dd`; not a date → 400 `errors.From` / `errors.To`; `from` after `to` → 400 `errors.From`), `taxYear` (an integer; else 400 `errors.TaxYear`) and `complete` (`true` / `false`; any other value → 400 `errors.Complete`). `page` default 1, `pageSize` default 20, at most 100. A fund with no fund income → an empty page. |
| R30 | **One day.** `GET /managed-funds/{id}/income/{date}` → the item of §8.1: the fields of R29, `managedFundId`, `daysInTaxYear`, `currency` (`NZD`), `netAmount`, `lines`, `runId` and `workedOutAt`. A line is `{ kind, status, reason, accountId, accountName, currency, sourceAmount, fx, amount }` with the fields of its kind. A `Holding` line adds `instrumentId`, `symbol`, `name`, `treatment`, `quantity`, `openingValue`, `fairDividendRate` and `valuationDate`. A `Dividend` line adds the Instrument fields, `treatment`, `corporateActionId`, `exDay`, `grossAmount`, `imputationCredit` and `foreignTax`; the first is in the source currency and the last two are folded. An `Interest` and a `Disposal` line add `transactionId` and `bookedAt`, and a `Disposal` line the Instrument fields and `treatment`. A `ManagementFee` and an `Expense` line have `accountId` and `accountName` `null`, and an `Expense` line adds `fundExpenseId` and `fundExpenseName`. `fx` is `{ rate, date, source }` or `null`. `reason`, `sourceAmount`, `fx` and `amount` are always given, and are `null` as R20 says. Any other field of the kind that has no figure, as `openingValue` of a holding that was not valued, is left out, as on a line of a fund valuation. `lines` is sorted: `Holding` by `symbol`, then `Dividend` by `symbol` and `corporateActionId`, then `Interest` and `Disposal` by `bookedAt`, then `ManagementFee`, then `Expense` by name. `{date}` not a date → 400 `errors.Date`; no fund income of that day → 404. |
| R31 | **A read only.** R28 to R30 write nothing, take no lock and take no `Idempotency-Key`. Whoever may read the fund sees every field. |

### 4.9 For later items, and what stays

| ID | Rule |
| --- | --- |
| R32 | **What later items rely on, and add.** MF9 reads one fund income per day: it attributes `taxableAmount` and the two credits to the unit holders of that day, taxes each at their rate for a quarter, and says what it does while `incomeThrough` is behind the end of a quarter and with a day that is not complete. It also says what the tax of a compensation of a pricing error is, and how an error in the tax is put right. MF10 sums the days of a tax year for the statement of each unit holder and for the figures of the firm. MF11 reads the tax for the return of a fund after tax. MF12 checks the tests that a multi-rate PIE must keep meeting. A portal spec of this item adds the pages: the settings, the income of a day with its lines, a fund whose income waits, and tax settings on the seeded fund. A later kind of line, of status or of reason changes no record that is already stored. MF9 is answered: one fund attribution per fund income, shared by the units each Account held at the end of the day before, and the tax of a quarter from it ([fund-tax.md](fund-tax.md) R9 to R16; accepted 2026-12-28, landed 2026-12-28). MF10 is answered: it sums the tax lines of a tax year for each unit holder, and the fund incomes of a quarter for the figures of the firm ([fund-tax-statements.md](fund-tax-statements.md) R9, R27; accepted 2026-12-28, landed 2026-12-28). MF11 is answered: the return after tax reads the fund attributions and no fund income ([fund-update.md](fund-update.md) R13; accepted 2026-12-29, landed 2026-12-29). MF12 is answered: the number of investors and the largest one are checked each day, the other tests are left to a person, and a last PIE day ends the income ([fund-limits.md](fund-limits.md) R6, R7, R25; accepted 2026-12-29, landed 2026-12-29). The seeded fund is answered: tax settings in effect from its start day, written as a row ([rich-seed-fund-tax.md](rich-seed-fund-tax.md) R7; accepted and landed 2027-01-02). |
| R33 | **Nothing else changes.** A fund valuation, a unit price, a deal and a fund charge are as they were: the tax of a fund is in no price (roadmap Q15). No New Zealand tax is withheld on a fund account, and a `Dividend` and an `Interest` there are posted as before ([managed-funds.md](managed-funds.md) R23, R29). The FIF treatment of an Instrument is written and read as before, and the FIF income of a Customer does not change. Nothing is posted to the ledger, no Account of a Customer is touched, and no figure about Customers reads a fund income ([managed-funds.md](managed-funds.md) R35). Period close gets no new bound: the income of a day is stored after the fund valuation of that day, and reads no open day. No domain event is raised. A fund with no tax settings, and a Tenant with no fund, see no route answer differently, except the new fields that are `null` or 0. The simulator does not change. |

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `FundTaxSettings` | aggregate (new, `src/Domain/ManagedFunds`) | `TenantId`, `ManagedFundId`, `MultiRatePieFrom`, `StatedByUserId`, `StatedAt`, `RowVersion`. `State(fund, multiRatePieFrom, by, today, now)` holds R5; `Change(...)`; `IsInEffect(today)` (R4 to R6) |
| `ManagedFund` | aggregate (MF1) | `IncomeThrough?`. `MarkIncomeWorkedOut(settings, day)`: the next day only, the day of the settings first, never past `ValuedThrough` (R9). `Change(…)` takes `multiRatePieFrom` and refuses a later start day (R5) |
| `FundIncome` | entity (new) | `TenantId`, `ManagedFundId`, `Date`, `TaxYear`, `DaysInTaxYear`, `FundValuationId`, `AssessableIncome`, `Deductions`, `NetAmount`, `TaxableAmount`, `NotIncomeAmount`, `ImputationCredits`, `ForeignTaxCredits`, `Complete`, `IncompleteLines`, `ValuationRunId`, `WorkedOutAt`, `Lines`. `From(fund, day, lines, …)` works out the totals (R18 to R20). No method changes one. `long` id, no audit columns |
| `FundIncomeLine` | entity (new) | The fields of R23. `ForHolding(...)`, `ForDividend(...)`, `ForInterest(...)`, `ForDisposal(...)`, `ForCharge(accrual)` |
| `FundIncomeLineKind` | enum (new) | `Holding = 0`, `Dividend = 1`, `Interest = 2`, `Disposal = 3`, `ManagementFee = 4`, `Expense = 5` |
| `FundIncomeLineStatus` | enum (new) | `Income = 0`, `Deduction = 1`, `NotIncome = 2`, `NotWorkedOut = 3` |
| `FundIncomeLineReason` | enum (new) | `FairDividendRateMethod = 0`, `ExcludedShareProceeds = 1`, `Treatment = 2`, `NotValued = 3`, `NoRate = 4`. `null` on an `Income` and a `Deduction` line |
| `FundIncomeRules` | static (new) | `PeriodicAmount(openingValue, rate, daysInTaxYear)` (R11); `ForHolding(treatment)`, `ForDividend(treatment)`, `ForDisposal(treatment)`, the table of R10, each with the answer "wait" for `NotClassified`; `Totals(lines)` (R18, R19). No I/O |
| `TaxYear` | static (existing, `src/Domain/Tax`) | `OfDay(day)`, the tax year of a date as written, and `DaysIn(taxYear)` (R7). `Start` and `End` are as they were |
| `FairDividendRate` | static (existing) | Read, not changed (R11) |

Invariants:

- A fund has at most one record of tax settings, and its day is never changed once it has come (R6).
- The fund incomes of a fund are one per day, in order, without a gap, from `MultiRatePieFrom` to `IncomeThrough` (R9).
- A fund income and its lines are never changed (R24).
- A dividend entitlement, a Transaction and an accrual row are each in at most one line (R23).
- `IncomeThrough` is never after `ValuedThrough` (R9).

Domain events: none.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `FundTaxSettings` | add: `Id`, `PublicId`, `TenantId`, `ManagedFundId`, `MultiRatePieFrom date`, `StatedByUserId`, `StatedAt`, `RowVersion`, audit | PK `Id`. UQ `PublicId`. UQ `(TenantId, Id)`. UQ `(ManagedFundId)`. FK `(TenantId, ManagedFundId)` → `ManagedFunds`, `(TenantId, StatedByUserId)` → `Users` |
| `ManagedFunds` | alter. Add `IncomeThrough date NULL` | CHECK `IncomeThrough` is `NULL` or on or before `ValuedThrough` |
| `FundIncomes` | add: `Id bigint`, `TenantId`, `ManagedFundId`, `IncomeDate date`, `TaxYear int`, `DaysInTaxYear int`, `FundValuationId`, the five amounts of R18 as `decimal(28,8)`, the two credits of R19 as `decimal(19,2)`, `Complete bit`, `IncompleteLines int`, `ValuationRunId`, `WorkedOutAt` | PK `Id`. UQ `(TenantId, Id)`. UQ `(ManagedFundId, IncomeDate)`. FK `(TenantId, ManagedFundId)` → `ManagedFunds`, `(TenantId, FundValuationId)` → `FundValuations`, `(TenantId, ValuationRunId)` → `ValuationRuns`. CHECK `DaysInTaxYear` is 365 or 366; `NetAmount = AssessableIncome − Deductions`; `IncompleteLines ≥ 0` and `Complete` agrees with it. Index `(ManagedFundId, TaxYear, IncomeDate)` |
| `FundIncomeLines` | add: `Id bigint`, `TenantId`, `FundIncomeId`, `Kind`, `Status`, `Reason NULL`, `InstrumentId NULL`, `Treatment NULL`, `AccountId NULL`, the row it read (one of: the stored valuation line, the dividend entitlement, `TransactionId`, `FundChargeAccrualId`), `Currency char(3)`, `SourceAmount NULL`, `FxRate NULL`, `FxDate NULL`, `FxSource NULL`, `Amount decimal(28,8) NULL`, `Quantity NULL`, `OpeningValue NULL`, `FairDividendRate NULL`, `ExDay NULL`, `ImputationCredit NULL`, `ForeignTax NULL` | PK `Id`. UQ `(TenantId, Id)`. FK `(TenantId, FundIncomeId)` → `FundIncomes`, and a tenant composite FK for each row it names. CHECK `Kind`, `Status`, `Reason`. CHECK of what each kind names: exactly the row of its kind, and the status that its kind allows. CHECK `Amount` is `NULL` if and only if the status is `NotWorkedOut`. Unique filtered on the dividend entitlement, on `TransactionId` and on `FundChargeAccrualId`, each where it is not `NULL`. Index `(FundIncomeId, Kind)` |
| `StoredValuationLines` | alter. No column | UQ `(TenantId, Id)`, for the tenant composite FK of a holding line |
| `ValuationRuns` | alter. Add `FundIncomeDays`, `FundIncomeDaysIncomplete`, `FundsIncomeWaiting`, each `int NOT NULL DEFAULT 0` | CHECK `≥ 0` |

Script: `database/schema/0110_fund_income.sql`. No table of this slice takes an update after its row is written, except `FundTaxSettings` while it is pending and `ManagedFunds.IncomeThrough`.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `StateFundTaxSettings`, `ChangeFundTaxSettings`, `DeleteFundTaxSettings` (new) | PublicId; none | R1, R4 to R6 |
| Query | `GetFundTaxSettings` (new) | item | R1, R28 |
| Service | `WorkOutFundIncome` (new): the days of one fund through its `valuedThrough`, called by `RunValuations` | the counts of the fund | R7 to R25 |
| Service | `RunValuations` (existing, MF2 to MF7) | | R26, R27 |
| Query | `GetFundIncomes`, `GetFundIncomeByDate` (new) | list envelope, item | R1, R29 to R31 |
| Query | `GetManagedFunds`, `GetManagedFundById`, the queries of a valuation run (existing) | the new fields | R26, R28 |

Folder: `src/Application/ManagedFunds/Income/`.

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/managed-funds/{id}/tax-settings` | `managed-funds.read` | 200 item | 401 / 403 / 404 |
| POST | `/managed-funds/{id}/tax-settings` | `managed-funds.manage` | 201 `{ "id" }` | 400 / 401 / 403 / 404 |
| PUT, DELETE | `/managed-funds/{id}/tax-settings` | `managed-funds.manage` | 204 | 400 / 401 / 403 / 404 / 409 |
| GET | `/managed-funds/{id}/income` | `managed-funds.read` | 200 envelope | 400 / 401 / 403 / 404 |
| GET | `/managed-funds/{id}/income/{date}` | `managed-funds.read` | 200 item | 400 / 401 / 403 / 404 |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20 max 100.

No route writes a fund income or a line. Neither BFF gained a prefix for the routes of this slice: the BFF of the Adviser Portal proxies `/managed-funds` since MF6, so the pages of [adviser-portal-fund-income.md](../adviser-portal/adviser-portal-fund-income.md) (accepted and landed 2027-01-01) need no change of it.

### 8.1 Bodies

State the settings, `POST /managed-funds/{id}/tax-settings`: `{ "multiRatePieFrom": "2027-10-01" }`. Change them: `{ "multiRatePieFrom": "2027-11-01", "rowVersion": "<base64>" }`.

The settings, `GET /managed-funds/{id}/tax-settings`, on 2027-10-11 (§1.1):

```json
{
  "id": "5f0c1d7e-2a4b-4c39-9d18-6b7a3e21c0f4",
  "multiRatePieFrom": "2027-10-01",
  "state": "InEffect",
  "attributionPeriod": "Day",
  "calculationOption": "Quarterly",
  "incomeThrough": "2027-10-07",
  "waitingFor": {
    "date": "2027-10-08",
    "instruments": [
      { "instrumentId": "a3b1c2d4-0e5f-4a6b-8c7d-9e0f1a2b3c4d", "symbol": "NEWCO.SIM", "name": "Newco Inc" }
    ]
  },
  "uncountedDividends": [],
  "statedBy": { "id": "0d9c8b7a-6f5e-4d3c-2b1a-0f9e8d7c6b5a", "name": "Alex Admin" },
  "statedAt": "2027-09-20T03:14:00Z",
  "rowVersion": "AAAAAAAAB9E="
}
```

The fund income of a day, `GET /managed-funds/{id}/income/2027-10-01` (§1.1):

```json
{
  "managedFundId": "8d2f6a10-3b4c-4d5e-9f60-718293a4b5c6",
  "date": "2027-10-01",
  "taxYear": 2028,
  "daysInTaxYear": 366,
  "currency": "NZD",
  "assessableIncome": 4215.63196721,
  "deductions": 50.09786301,
  "netAmount": 4165.53410420,
  "taxableAmount": 4165.53410420,
  "notIncomeAmount": 0,
  "imputationCredits": 1050.00,
  "foreignTaxCredits": 0.00,
  "complete": true,
  "incompleteLines": 0,
  "lines": [
    {
      "kind": "Holding", "status": "Income", "reason": null,
      "accountId": "…", "accountName": "North Balanced Fund USD",
      "instrumentId": "…", "symbol": "ACME.SIM", "name": "Acme Corporation", "treatment": "Attributing",
      "quantity": 2000, "valuationDate": "2027-09-30",
      "currency": "USD", "sourceAmount": 150000.00,
      "fx": { "rate": 1.6500, "date": "2027-09-30", "source": "…" },
      "openingValue": 247500.00, "fairDividendRate": 0.05,
      "amount": 33.81147541
    },
    {
      "kind": "Holding", "status": "Income", "reason": null,
      "accountId": "…", "accountName": "North Balanced Fund USD",
      "instrumentId": "…", "symbol": "GLOBEX.SIM", "name": "Globex Corporation", "treatment": "Attributing",
      "quantity": 1000, "valuationDate": "2027-09-30",
      "currency": "USD", "sourceAmount": 50000.00,
      "fx": { "rate": 1.6500, "date": "2027-09-30", "source": "…" },
      "openingValue": 82500.00, "fairDividendRate": 0.05,
      "amount": 11.27049180
    },
    {
      "kind": "Dividend", "status": "Income", "reason": null,
      "accountId": "…", "accountName": "North Balanced Fund NZD",
      "instrumentId": "…", "symbol": "KORU", "name": "Koru Limited", "treatment": "NotForeign",
      "corporateActionId": "…", "exDay": "2027-10-01",
      "currency": "NZD", "sourceAmount": 4050.00, "fx": null,
      "grossAmount": 3000.00, "imputationCredit": 1050.00, "foreignTax": 0.00,
      "amount": 4050.00
    },
    {
      "kind": "Interest", "status": "Income", "reason": null,
      "accountId": "…", "accountName": "North Balanced Fund NZD",
      "transactionId": "…", "bookedAt": "2027-10-01T02:10:00Z",
      "currency": "NZD", "sourceAmount": 120.55, "fx": null,
      "amount": 120.55
    },
    {
      "kind": "ManagementFee", "status": "Deduction", "reason": null,
      "accountId": null, "accountName": null,
      "currency": "NZD", "sourceAmount": 30.09786301, "fx": null,
      "amount": 30.09786301
    },
    {
      "kind": "Expense", "status": "Deduction", "reason": null,
      "accountId": null, "accountName": null,
      "fundExpenseId": "…", "fundExpenseName": "Supervisor fee, year to February 2028",
      "currency": "NZD", "sourceAmount": 20.00000000, "fx": null,
      "amount": 20.00000000
    }
  ],
  "runId": "…",
  "workedOutAt": "2027-10-03T13:00:41Z"
}
```

The lines of 2027-10-06 that are not income of a New Zealand share: the holding line of `ACME.SIM` (`openingValue` 248,724.00, `amount` 33.97868852), and

```json
{
  "kind": "Dividend", "status": "NotIncome", "reason": "FairDividendRateMethod",
  "accountId": "…", "accountName": "North Balanced Fund USD",
  "instrumentId": "…", "symbol": "ACME.SIM", "name": "Acme Corporation", "treatment": "Attributing",
  "corporateActionId": "…", "exDay": "2027-10-06",
  "currency": "USD", "sourceAmount": 1440.00,
  "fx": { "rate": 1.6400, "date": "2027-10-06", "source": "…" },
  "grossAmount": 1440.00, "imputationCredit": 0.00, "foreignTax": 354.24,
  "amount": 2361.60
}
```

On a line, `sourceAmount` is the figure the line read in its own currency: the stored value of a holding, the gross amount of a dividend with its imputation credit when that is income, the interest, the proceeds, or the amount of the accrual row.

### 8.2 Errors

One problem code is added to [api-design.md](../api-design.md) §4.2: `fund_tax_settings_in_effect` (409), returned by `PUT` and `DELETE /managed-funds/{id}/tax-settings`. The pages that call the routes are those of [adviser-portal-fund-income.md](../adviser-portal/adviser-portal-fund-income.md) (accepted and landed 2027-01-01). `stale_row_version` and `disabled` are used as they are. Every other refusal is ordinary validation (400 with `errors`).

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| An Adviser or a Customer on a route of this slice; a ComplianceOfficer or a SystemAdmin on a write | 403 |
| A fund of another Tenant, or an unknown id | 404 |
| `GET`, `PUT` or `DELETE` of the tax settings of a fund that has none | 404 |
| A fund whose base currency is not NZD; a fund that has tax settings; a Closed fund | 400 under the empty `errors` key |
| `multiRatePieFrom` today or earlier, or before the fund's start day | 400 `errors.MultiRatePieFrom` |
| A start day of the fund after `multiRatePieFrom`, on `PUT /managed-funds/{id}` | 400 `errors.StartDate` |
| A change or a delete of settings in effect | 409 `fund_tax_settings_in_effect` |
| A stale `rowVersion` | 409 `stale_row_version` |
| A day with no fund income | 404 |

Cross-tenant or wrong-collection id → **404**, not 403.

---

## 9. UI

The pages for the tax settings, the income of a day and a fund whose income waits are [adviser-portal-fund-income.md](../adviser-portal/adviser-portal-fund-income.md) (accepted and landed 2027-01-01). What a SystemAdmin reads, the three counts of a valuation run and the Instruments that the income of a fund waits for, is [back-office-fund-tax.md](../backoffice/back-office-fund-tax.md) (accepted and landed 2027-01-02). What follows is what this slice did.

Pages that exist show what they already show. With this slice alone the page of a managed fund ignores the two new fields, and the table of the valuation runs in the Back Office the three new counts.

### 9.1 Seeds and hosting

- No change to `webapi --seed-demo`, `TestSeed`, the Development smoke seed or the rich seed. The seeded fund of the rich seed gets no tax settings, so no run stores a fund income for it. [rich-seed-fund-tax.md](rich-seed-fund-tax.md) gives it tax settings from its start day, and so a fund income for each day of its past (accepted and landed 2027-01-02).
- The script of §6 runs with the schema applicator on the next start of `webapi` or `worker`.
- No setting of a host, no AppHost resource, no secret, no job and no queue. The daily job `valuation-run` works the income out.
- The simulator does not change.

---

## 10. Tests

What is tested, and where, is in §13. The feature partition is `ManagedFunds`. The change touches the valuation run, so the partition `Valuations` runs with it. The simulator and the portals do not change.

The example of §1.1 is in the future, and no run works out a day that is not final. The Domain tests hold its figures as they stand. The functional tests replay it on Thursday 2021-03-04 to Wednesday 2021-03-10, which have the same weekdays and are in a tax year of 365 days, so their holding amounts are the same values divided by 365. Every other figure is that of the example. They store the tax settings through the Domain, since no route writes them for a past day.

---

## 11. Locked in this spec

No new ADR. [ADR 0022](../adr/0022-derived-cost-restated-in-place.md) rule 14 keeps a stored result of the past as written, and a fund income is one. [ADR 0023](../adr/0023-accounts-of-a-managed-fund.md) is not touched: nothing is posted.

| Item | Lock |
| --- | --- |
| The fund tax settings | One record per fund with one day, `multiRatePieFrom`, after the day it is written; never changed once in effect; a fund in NZD only |
| The choices of the Act | A multi-rate PIE, an attribution period of a day, the quarterly option, one investor class, conversion at the rate of the day. None is a setting |
| The record | One fund income per fund and UTC calendar day from `multiRatePieFrom`, with its lines, stored once, never changed |
| The tax year of a day | By the date as written; 365 or 366 days |
| A holding | `Attributing`: `Round(0.05 × opening value ÷ days in the tax year, 8)`, on the stored value of the day before at that day's rate row. `NotForeign` and `ExemptAsxListed`: nothing |
| A dividend | Counted once, on the first day whose fund valuation could count it. Income with its imputation credit for `NotForeign` and `ExemptAsxListed`; not income for `Attributing`, with its foreign tax still a credit |
| Interest | Income on the day the bank's line is booked |
| A sale | A line that is not income, with its reason; no gain is worked out |
| A fund charge | A deduction in full, on the day it accrues |
| The totals | `taxableAmount = assessableIncome − deductions`, 8 decimals; a loss is the loss of its day |
| The credits | Imputation credits and foreign tax, summed for the day; none used or limited |
| What is not worked out | `ExemptOther`, `AttributingNoFdr`, a holding with no stored value, a missing rate: a line `NotWorkedOut`, a day that is not complete |
| What waits | A day with an Instrument that is `NotClassified`; nothing but the income waits |
| In the run | A step of its own per fund, after the fund's days, its dealing and its fee payment; three counts |
| Script | One: three tables, one column on `ManagedFunds`, three on `ValuationRuns`, one key on `StoredValuationLines` |
| Problem code | `fund_tax_settings_in_effect` |
| Permissions, Transaction types, postings, events, ports, jobs, pages, seeds | None |

### What was read for this spec

Read on 2026-12-27, from the local copies in `laws/` (roadmap §11, S1 and S5): the Income Tax Act 2007 as at 4 September 2026 and Inland Revenue's guide IR860 of April 2025. The platform administers and the firm manages (roadmap P1): whether a fund is a portfolio investment entity, and what its taxable income is, is the firm's to settle with its tax adviser, and nothing below makes a figure of the platform that income.

| What this spec does | What was read |
| --- | --- |
| The attribution period is a day, and nothing else can be set (R4) | Section HM 34: a multi-rate PIE uses, "for an entity that does not make a choice under paragraphs (a) and (b), a day". Section HM 43(1): a PIE that chooses neither other option "must calculate its tax liability for each quarter of the tax year" |
| The total of a day is the income less the deductions, and a negative total is a loss of that day (R18) | Section HM 35(2): the net amount of an investor class for an attribution period is "assessable income − deductions". HM 35(4) and (7): a negative result is a net loss, and "a tax loss of the class for the period". HM 35(5): the taxable amount is "net income − net loss − other loss used", where other loss used is a formation loss or a land loss; the platform has neither. IR860 page 30: "For any investor class on a day, there cannot be both a class net income and a class net loss" |
| The income of a day is what the valuation of that day first counted (R8, R12, R13, R15) | Section HM 35(8)(a): income and deductions "are allocated to investors and investor classes for attribution periods as" they are "reflected in the PIE's valuation of investor interests, if the PIE makes these valuations". Roadmap P6 |
| A holding under the FIF rules gives an amount for each day, and a fund must use this method (R11) | Section EX 52A(2)(a): a person must use the fair dividend rate periodic method if the person "is a unit trust or other entity that" makes investments for investors, assigns each "an interest in a proportion of the net returns" and "determines the value of each investor's interests for each of a number of periods making up the income year". Section EX 53(3): "(0.05 × opening value × period ÷ year) + quick sale adjustment" for each unit valuation period. EX 53(5): opening value is "the total of the market values of the FDR interests held by the person at the start of the unit valuation period" |
| The divisor is 365 or 366 (R7, R11) | Section EX 53(6) and (7): "Period is the number of days in the unit valuation period"; "Year is the number of days in the income year" |
| No quick sale adjustment (R11) | Section EX 53(8): it "is required, and is not zero, only if the interest holder has a unit valuation period of more than 1 day" |
| A value in another currency is converted at the rate of its day (R17) | Section EX 57(2): the person chooses that each amount "is converted into New Zealand dollars using the exchange rate on the day for which the market value is determined or on which the amount is derived or incurred", or the average of the rates of the 15th day of each month; the choice holds for every interest and every later year (EX 57(3)) |
| A dividend of a holding under the periodic method is not income, and neither are the proceeds of its sale (R12, R14) | Section EX 59(2): "An amount, other than FIF income, that is derived in the period from the interest is excluded income under section CX 57B". Section CD 36(1): an amount paid by a company "is not a dividend" when the interest is an attributing interest and the person uses the fair dividend rate method for the period. Section CX 57B(2) |
| Its foreign tax is still a credit (R12, R19) | Section LJ 2(6) and (7): a person who derives an amount that is not income under section EX 59(2) "has a tax credit under this subpart for foreign income tax paid on or withheld in relation to the amount", with the maximum worked out on the FIF income from the interest. LJ 2(5): for a multi-rate PIE "the amount of a tax credit is limited to the extent allowed under subpart HM" |
| The proceeds of a sale of a New Zealand share or an exempt Australian share are not income (R14) | Section CX 55(1)(a), (2) and (3): for a portfolio investment entity, an "amount that the entity derives from the disposal in the income year of a share" issued by a company resident in New Zealand, or by a company resident in Australia that is on the official list of ASX Limited and must maintain a franking account, is excluded income. CX 55(4): not for a fixed-rate share or certain redeemable shares |
| `NotForeign`, `ExemptAsxListed` and `Attributing` say for a fund what they say for a person (R10; roadmap Q17) | Section EX 31 beside CX 55(3)(b): both test residence in Australia, the official list of ASX Limited and the franking account. EX 31 also asks that the share is not stapled and the company not one of schedule 25 part B, and it looks at the list at the start of the income year or when the person first holds; CX 55 at the start of the income year or when the shares are first acquired. `NotForeign` states the residence that CX 55(3)(a) asks for. Section EX 46(8)(a) and (10): the fair dividend rate method is not allowed for a non-ordinary share, which is what `AttributingNoFdr` states |
| A dividend of an exempt Australian share is income of a fund (R12) | Section CW 9(1) exempts a dividend from a foreign company derived by a company resident in New Zealand; CW 9(3)(a): the section "does not apply to a dividend" that is "derived by a portfolio investment entity" |
| The income of a dividend includes its imputation credit (R12) | Section CD 15(1)(a): the amount of a dividend includes "an imputation credit attached to the dividend". Section HM 35(3)(a): assessable income is "including any tax credits received for the income but not including the amount of any supplementary dividends". IR860 page 38, the example of G Gold Ltd: a day with interest of $100, a dividend of $150 with imputation credits of $42 and FIF income of $400 has a total net income of $650 |
| The credits are recorded and not used here (R19) | Sections HM 49 to HM 55 and LS 1 to LS 4, in full. HM 49(2): a multi-rate PIE must not use a credit other than under those sections. HM 50(3): a credit is attributed by "credit × class's percentage × investor's percentage ÷ days in period". HM 51(3): a foreign tax credit is used up to "the amount of the PIE's tax liability in relation to the investor". HM 53(2): another credit "is used only after the use of any credit under section HM 51". IR860 Part 5 |
| A fund charge is a deduction in full (R15) | Section DA 1(1)(a): a deduction is allowed for expenditure "incurred by them in deriving" their assessable income, "their excluded income", or "a combination of their assessable income and excluded income". Section DA 2(3) denies a deduction for what is incurred "in deriving exempt income", and names no excluded income. Section HM 35(3)(b): the deductions of a class are expenditure "for which the PIE is allowed a deduction", "incurred by the PIE in deriving the assessable income referred to in paragraph (a)". The platform reads the general permission, and says so in point 14 |
| A charge is a deduction on the day it accrues (R15) | Section HM 35(8)(a), above. Section HM 35B(2)(b): a PIE may take account of a provision for an expense "likely to be incurred by the PIE in the tax year in which the attribution period falls, or within 93 days after the end of the tax year". The platform does not check the days of a fund expense against that limit |
| No New Zealand tax is withheld on a fund account, and the platform stores no tax status for it (§2) | Section RE 27(1), (4): a person listed in section 32E(2) of the Tax Administration Act 1994 may apply for RWT-exempt status and "must notify their investment provider of their status". Section RE 5(2): a payment is treated as not resident passive income when the payer "has established that person B has RWT-exempt status" |

Not read for this spec: sections HM 71 to HM 76 on choosing to become a PIE and the deemed sale on entry; sections HM 64 to HM 70 on losses, beyond their headings and IR860's pages on a formation loss; section LJ 5 on the New Zealand tax that limits a foreign tax credit; sections EX 54 and EX 67; the definition of "foreign PIE equivalent"; subpart EW on a gain on cash in another currency; section 32E of the Tax Administration Act 1994 again; any double tax agreement; IR860 Parts 1, 2 and 6 to 9. No amendment made after the versions of the local copies was checked, and the bill on the FIF rules that is before Parliament was not read for a fund.

Nothing read says how a fund's day is cut. The UTC day, the stored value of the day before as the opening value, and the ex day of a dividend are the platform's choices, made so that the tax rests on the same rows as the price.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty-six were confirmed as recommended on 2026-12-27, with the acceptance. Points 1 and 2 are answers of the roadmap's §8, Q15 and Q17, confirmed with them.

1. **The tax of a fund is its own items, and the fund is a multi-rate PIE with the Act's defaults** (R4; roadmap Q15, P8). Recommended: as the roadmap: an attribution period of a day, the quarterly option, one investor class, and no setting for any of them. Alternative: store the three as fields with one allowed value each, to be opened later.
2. **A fund may hold listed shares and cash, and the FIF treatment rows of an Instrument say which rule applies** (R10; roadmap Q17). Recommended: as the roadmap. The rows were checked against the Act for a fund (§11): the three treatments the platform works out mean for a fund what they mean for a person, apart from the kind of share, which no row states. Alternative: a second set of rows for a fund, which would ask a person the same question twice.
3. **The settings are one day, written by one TenantAdmin, after today, never changed once in effect, with no last day** (R4 to R6). Recommended: the rule of every dated setting of a fund. Alternative A: a second TenantAdmin approves, as for a fund expense. Alternative B: a last day, for a fund that stops being a PIE, which needs the rules on losing the status (MF12).
4. **A fund in NZD only** (R5). Recommended: the tax is worked out in New Zealand dollars, and a fund in another currency would need every line folded a second time. Alternative: fold the base currency into NZD at the rate of the day.
5. **A fund income for every calendar day, on the fund's UTC day, with the tax year read from the date as written** (R7). Recommended: the day of the fund valuation is the day of its income, so the two rest on the same rows. Alternative: a New Zealand day, which no stored valuation is cut by.
6. **The periodic method divides by the days in the tax year, 366 in a leap year; the management fee keeps 365** (R11; roadmap MF8 "Also decide"). Recommended: section EX 53(7) says so, and the fee is the fund's own rule. Alternative: none seen for the tax.
7. **The opening value is the stored value of the day before, at the rate row the fund valuation of that day used** (R11, R17). Recommended: one figure, one source (roadmap P6), and the first way of section EX 57(2). Alternative: the average of the rates of the 15th of each month, the second way, which needs rates the platform does not keep as such.
8. **The amount of a holding is kept to 8 decimals, at the rate of the constant the platform already has** (R11). Recommended: as a fund charge accrual row; the cent is cut when the tax is worked out. Alternative: 2 decimals per line.
9. **A dividend is income on its ex day** (R12). Recommended: the day the fund valuation first counts it, as section HM 35(8)(a) reads. Those who hold units on that day have it in their price. Alternative: the day the money arrives, when other people may hold the units.
10. **A dividend that is entered late is counted on the first day stored after it** (R12). Recommended: no stored day changes, and the dividend is counted once. It can fall in the tax year after its ex day. Alternative: work the ex day out again, which changes a record that a tax may already rest on.
11. **A dividend of a `NotForeign` or `ExemptAsxListed` share is income with its imputation credit; a dividend of an `Attributing` share is not income, and its foreign tax is still a credit** (R12, R19). Recommended: as the Act reads (§11). Alternative: none seen.
12. **Interest is income on the day the bank's line is booked** (R13). Recommended: the platform has no other source for interest ([fund-valuation.md](fund-valuation.md) R9). Alternative: interest by the day, which needs a rate the platform does not have.
13. **The proceeds of a sale are a line that is not income; the change in the value of a holding has no line** (R14, R16). Recommended: the roadmap asks for what is not income beside what is, with the reason, and the proceeds are what section CX 55 names. Alternative: no disposal line, and a sentence on the page.
14. **A fund charge is a deduction in full, on the day it accrues** (R15; roadmap MF8 "Also decide"; [fund-charges.md](fund-charges.md) R41). Recommended: the general permission allows expenditure incurred in deriving excluded income, and no limitation denies it. Section HM 35(3)(b) words the deductions of a class as those incurred "in deriving the assessable income", which a firm's tax adviser may read more narrowly. Alternative A: a dated percentage on the tax settings, 100 at the start. Alternative B: a mark on a fund expense that it is not a deduction, which changes an accepted record of MF5.
15. **`ExemptOther` and `AttributingNoFdr` are not worked out, and the day is stored as not complete** (R10, R20). Recommended: a person has said what the holding is, and waiting would never end. Alternative: refuse an order of a fund for such an Instrument, which does not cover a holding that changes its treatment.
16. **An Instrument that is not classified makes the income of the fund wait** (R21). Recommended: it is the one gap a person can close, and every exemption row lapses on 1 April. Alternative: store the day as not complete, which would leave days that nobody can repair at the start of every tax year.
17. **A holding with no stored value, or a figure with no rate, is a line that is not worked out, and the day is not worked out again** (R11, R17, R20). Recommended: as an incomplete fund valuation. Alternative: wait, which would wait for ever, since a stored valuation never changes.
18. **The income is a step of its own, after the fund's day, and holds no price** (R22, R26). Recommended: the tax is not in the price (roadmap Q15), so a price must not wait for a classification. Alternative: inside the database transaction of the fund's day, as the charges are.
19. **A fund income is stored once and never changed** (R24; roadmap P2). Recommended: the tax of a quarter will rest on it. Alternative: work a day out again until the tax of its quarter is stored, which makes the record depend on MF9.
20. **The credits are recorded for the day and not used or limited** (R19). Recommended: the limit of a foreign tax credit is per unit holder. Alternative: none in this item.
21. **The taxable amount of a day is its net amount, and no loss is carried** (R18). Recommended: the platform has no formation loss and no land loss, and the Act attributes the loss of a day to the unit holders of that day. Alternative: none seen.
22. **What has no line** (R16, §2). Recommended: a conversion and cash in another currency, an adjustment, the money of a pricing error and tax withheld outside are left out, each named. The compensation of a pricing error is MF9's. Alternative: a line `NotWorkedOut` for each, which would make most days of a fund with a USD account not complete.
23. **No new permission** (R1). Recommended: the reads take `managed-funds.read` and the settings `managed-funds.manage`. Alternative: a permission for the tax of a fund, for a person of the firm who does only that.
24. **The words** (R3; roadmap Q24). Recommended: fund tax settings, fund income, fund income line, taxable amount, fair dividend rate periodic method. "Multi-rate PIE" is in one field name, as the firm's statement. Alternative: `taxedFrom`, which says less about what the firm stated.
25. **No page and no seed** (§9). Recommended: as MF1 to MF5 and MF7. A portal spec of this item adds them.
26. **One spec for MF8.** Recommended: one. The settings exist only to say from which day the income is worked out. Alternative: the settings in a spec of their own, with MF9's fields of a unit holder.

Five glossary terms are new, in [glossary.md](../glossary.md): **Fund tax settings**, **Fund income**, **Fund income line**, **Taxable amount** and **Fair dividend rate periodic method**.

### Found at acceptance

- **The start day of a fund could pass the first day of income.** A fund with no account and no valued day may still change its start day. Past `multiRatePieFrom`, the first day of income would never have a fund valuation, and the income of the fund would stop there for ever. The change of the start day is refused (R5).
- **Interest can be reversed.** The bank's interest on a fund account takes no undo by a person, but a recall by the bank reverses it, as any matched receipt. R14 said so of a sale and R13 did not of interest (R13).
- **A line that is not worked out has no amount.** §6 gave every line an amount and a source amount. An amount of 0 would read as worked out (R20, §6).
- **An account with a total of 0 stores no rate row.** Its line of the fund valuation is counted at 0 with no rate, and the account may still hold something against cash below 0. The holding is `NoRate`; a figure of 0 needs no rate (R11, R17).
- **A failure of the income alone.** On a run with no new day of the fund, the fund is counted as processed and as failed, as it is when the payment of its fee fails (R25, R26).
- **The first day is on the settings.** The managed fund cannot check it alone, so `MarkIncomeWorkedOut` takes them (§5). A line of a stored valuation had no key with its Tenant for the foreign key of a holding line (§6).

### Found while building

- **A start day and the settings, written at the same moment.** Each of the two writes checks the other (R5), and a check reads what is committed. The write of the settings locks the row of the fund and did not change it, so a change of the start day that had checked before it was still saved after it, and the first day of income could lose its fund valuation for ever. A create and a change of the settings now move the `rowVersion` of the fund, and the other write is refused as stale. R5 says so.
- **A field with no figure is left out of a line.** R30 lists the fields of each kind, and R20 lets some of them have no figure: the opening value, the two tax figures of a dividend, and the rate of the method on a holding of a kind with no rule. The read leaves them out, as the read of a fund valuation does. R30 now says so.
- **One rate reader for a fund day.** The fold of R17 is that of a fund valuation, so the read of a rate row with its age limit and its closed-day cut moved out of the lines of the fund valuation into a class of its own, `FundDayRates`, which both use. No figure of a fund valuation changed.

### Found while writing

- **Two divisors in one fund.** The management fee of a day divides by 365 in every year ([fund-charges.md](fund-charges.md) R14). The periodic method divides by 366 in tax year 2028. The roadmap's example of §5.1 divides 400,000 × 5% by 365 and gets 54.79; in a tax year of 366 days it is 54.64.
- **The roadmap's example counts interest by the day.** Its day 1 has $13.70 of interest on the cash. The platform has no interest before the bank pays it ([fund-valuation.md](fund-valuation.md) R9), so here interest is income on one day of a month, and the unit holders of that day are attributed all of it.
- **A fund of New Zealand shares has a tax loss on most days.** Its sales are not income, its dividends come a few times a year, and its charges are deductions every day. MF9 turns each loss into units for the unit holders.
- **On 1 April the income of a fund with an Australian share waits.** An `ExemptAsxListed` row stands for its own tax year ([instrument-tax-attributes.md](instrument-tax-attributes.md) R10). Nobody is told of it before the portal spec of this item.
- **The treatment rows do not say what kind of share an Instrument is.** A fixed-rate share of a New Zealand company is `NotForeign`, and the proceeds of its sale are outside section CX 55. §2 leaves such a holding out by a sentence; nothing checks it.
- **The dividend's `taxSource` and the Instrument's treatment are two statements** ([dividends.md](dividends.md) R3). The income reads the treatment. A dividend with the tax source `Foreign` on a `NotForeign` Instrument is income with its foreign tax as a credit, as stored.
- **The day of a fund and the tax year of a Customer are cut differently.** A fund's day is a UTC date, and 31 March is the last day of its tax year. A Customer's Transaction is in a tax year by New Zealand time. MF10 meets both on one statement.
- **Tax withheld outside is not seen.** When a payer takes resident withholding tax off a dividend of the fund, the entitlement still states the gross, the fund's receipt is short, and the bank reconciliation shows it. The income of the day has no credit for it.
- **An accrual of an expense can run past the 93 days of section HM 35B.** A fund expense has a period of up to 366 days and is paid when a TenantAdmin asks. The platform does not compare the two.
- **A fund that existed before it became a PIE.** The opening value of its first day of income is the stored value of the day before, as on any day. The Act's deemed sale on entry was not read.
- **A day of income can be stored long after its fund valuation.** While a fund waits, its dividends are still found by the time each became effective (R12), so the days that are then stored are the same as if the fund had not waited, but for the last PIE day. The treatment is read when the day is worked out.
- **A dividend entered after the last PIE day was in no income, and nothing said so.** R12 left it to the next stored day, and after the last PIE day there is none. Since 2027-01-02 the last PIE day takes what it still can, and R28 lists the rest.

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-27). The row marked "with the code" changed when it landed.

| Doc | Change |
| --- | --- |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | §9 row 8: accepted. MF8: its spec and what it decided. §8: Q15 and Q17 are written as rules. MF9 to MF12: what R32 leaves to them. §1.1: the rows of the tax profile, of the withholding on a dividend and of the FIF income. §5.1: the divisor of the periodic method and the interest of day 1. §11: what was read |
| [managed-funds.md](managed-funds.md) | R6: a start day after `multiRatePieFrom` is refused. R8: the fund item gains `multiRatePieFrom` and `incomeThrough`. R29: the income of the fund reads the imputation credit, and the tax status of a fund is the firm's statement of a day. History row |
| [fund-valuation.md](fund-valuation.md) | R10, R11: the entitlement is also the income of its ex day. R22, R23: the income step and its three counts. R30: no line is added by this item. History row |
| [fund-units.md](fund-units.md) | R34: the income of a fund after its days, its dealing and its fee payment. R37: three counts more. History row |
| [fund-charges.md](fund-charges.md) | R41: answered here: an accrual row is a deduction in full on its day. History row |
| [fund-pricing-errors.md](fund-pricing-errors.md) | R46: MF8 works out income from the stored days and reads no price; the tax of a compensation stays MF9's. History row |
| [valuation-run.md](valuation-run.md) | R13: the income step inside step 2. The run item: three counts. History row |
| [instrument-tax-attributes.md](instrument-tax-attributes.md) | R10: a row that lapses makes the income of a fund wait. R13 and the table of values: a column for what each value makes of a holding of a managed fund. History row |
| [fif-income.md](fif-income.md) | §2 Out: "the periodic FDR method of unit valuers" is built for a managed fund, and stays out for a Customer. History row |
| [dividends.md](dividends.md) | R14: the entitlement of a fund account is read as income on its ex day. §2: RWT-exempt status and listed PIE dividends stay out. History row |
| [tax-year-events.md](tax-year-events.md) | A note where the tax year of a Transaction is defined: the tax year of a fund's day is read from the date as written |
| [compliance-role.md](compliance-role.md) | The reads of this slice among what a ComplianceOfficer reads |
| [fif-roadmap.md](../roadmaps/fif-roadmap.md) | §7: the row of the periodic method points here |
| [api-design.md](../api-design.md) | The routes of §8 in the catalog; `fund_tax_settings_in_effect` in §4.2 |
| [domain-model.md](../domain-model.md), [database-design.md](../database-design.md) | The types of §5 and the tables of §6 |
| [glossary.md](../glossary.md) | The five terms lose "In review" |
| [function-plan.md](../function-plan.md) | §7: the row "A managed fund of the firm". With the code: §3, what is built |
| [features/README.md](README.md), [README.md](../README.md) | Status: MF8 accepted. "Current work" of the README names this spec |
| `laws/INDEX.md` | Done with this spec: what was read of the Income Tax Act 2007 and of IR860 |

---

## 13. Where the code and its tests are

Functional tests are in `tests/Application.FunctionalTests/ManagedFunds/`, on the shared `FundIncomeWorld` (the example of §1.1 in March 2021) with `FundIncomeDb` and `FundIncomeHttp`. The Application code is in `src/Application/ManagedFunds/Income/` and the Domain code in `src/Domain/ManagedFunds/` unless a path is given.

| Part | Code | Tests |
| --- | --- | --- |
| The script and the mapping (§6) | `database/schema/0110_fund_income.sql`; `src/Infrastructure/Data/Configurations/FundIncomeConfiguration.cs` | integration `AppliedSchema/FundIncomeSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs` |
| The tax year of a day, the amount of the periodic method, what a treatment makes of a source, the totals and the credits (R7, R10, R11, R18 to R20) | `FundIncomeRules.cs`; `src/Domain/Tax/TaxYear.cs` | unit `ManagedFunds/FundIncomeRulesTests.cs` |
| The tax settings, the day the income is worked out through, and the start day (R4 to R6, R9) | `FundTaxSettings.cs`; `src/Domain/Entities/ManagedFund.cs` | unit `ManagedFunds/FundTaxSettingsTests.cs`, `ManagedFundIncomeThroughTests.cs` |
| The record of a day and its lines, with the fold (R11 to R15, R17, R20, R23) | `FundIncome.cs`, `FundIncomeLine.cs`, `FundIncomeRate.cs` | unit `ManagedFunds/FundIncomeLineTests.cs` |
| The routes of the settings and the fields of the fund item (R1, R5, R28) | `FundTaxSettingsCommands.cs`, `FundTaxSettingsQueries.cs`; `src/Application/ManagedFunds/ManagedFundReader.cs`, `Commands/ChangeManagedFund/ChangeManagedFund.cs` | functional `FundTaxSettingsRouteTests.cs` |
| The income of a day, the wait, a day that is not complete, a failure (R7 to R17, R20 to R25, R27) | `FundIncomeSources.cs`, `WorkOutFundIncome.cs`; `src/Application/ManagedFunds/Valuations/FundDayRates.cs` | functional `FundIncomeTests.cs` |
| The step and the counts of the run (R25, R26) | `src/Application/Valuations/Runs/RunValuations.cs`; `src/Domain/Entities/ValuationRun.cs` | unit `Valuations/ValuationRunTests.cs`; functional `FundIncomeTests.cs`, `Valuations/GetValuationRunsTests.cs` |
| The reads of the income (R1, R29 to R31) | `FundIncomeQueries.cs`, `FundIncomeReader.cs`, `FundIncomeDtos.cs` | functional `FundIncomeRouteTests.cs` |
| What stays as it was (R33) | — | functional `CountedOnceTests.cs` |

---

## 14. History

| Date | Change |
| --- | --- |
| 2026-12-27 | Written for review (managed fund roadmap MF8) |
| 2026-12-27 | Accepted. The twenty-six points of §11 confirmed as recommended, Q15 and Q17 of the roadmap among them; the docs of §12 changed. "Found at acceptance" added to §11: R5, R6, R11, R13, R17, R20, R25, R26, §5, §6 and §8.2 |
| 2026-12-28 | Landed. "Found while building" added to §11; R5 and R30 completed. §10 and §13 say what is tested and where; the test plan and the suggested commits they held are gone |
| 2026-12-28 | [fund-tax.md](fund-tax.md) accepted: R19, R20, R32, what the credits and a day that is not complete are to the tax. R28, one field more on the tax settings. No income changes. Accepted 2026-12-28, landed 2026-12-28 |
| 2026-12-28 | [fund-tax-statements.md](fund-tax-statements.md) accepted: R4, R5, R28, the IRD number of a fund and its write. R32, answered. No income changes. Accepted 2026-12-28, landed 2026-12-28 |
| 2026-12-29 | [fund-update.md](fund-update.md) accepted: R32, answered. No income changes. Accepted 2026-12-29, landed 2026-12-29 |
| 2026-12-29 | [fund-limits.md](fund-limits.md) accepted: R4, R5, `multiRatePieTo` and its route. R7, R9, R26, no income after it. R28, the new fields. R32, answered. Accepted 2026-12-29, landed 2026-12-29 |
| 2027-01-01 | [adviser-portal-fund-income.md](../adviser-portal/adviser-portal-fund-income.md) accepted: §8, §8.2, §9 and §9.1, the pages of the Adviser Portal are that file and the seed is rich-seed-fund-tax. No rule changed. Landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-limits.md](../adviser-portal/adviser-portal-fund-limits.md) accepted: R5, a pointer to the page of the last PIE day. No rule changed. Landed 2027-01-01 |
| 2027-01-02 | [back-office-fund-tax.md](../backoffice/back-office-fund-tax.md) accepted: §9, what a SystemAdmin reads is that file. No rule changed. Landed 2027-01-02 |
| 2027-01-02 | [rich-seed-fund-tax.md](rich-seed-fund-tax.md) accepted: R32 and §9.1, the tax settings of the seeded fund are that file. No rule changed. Landed 2027-01-02 |
| 2027-01-02 | [dividends.md](dividends.md) §4.14: R24 names a dividend that two people ended. What was counted stays. No rule changed |
| 2027-01-02 | R12, R24, R28: the last PIE day counts every dividend that no day has counted; one that is learned after its income is stored is listed in `uncountedDividends` |
