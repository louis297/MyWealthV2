---
title: "Fund update: the return of a managed fund, and the document of a quarter"
status: accepted
language: en
owner: ""
created: 2026-12-29
last_updated: 2027-01-02
related:
  - ../roadmaps/managed-fund-roadmap.md
  - ../roadmaps/performance-roadmap.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../adr/0022-derived-cost-restated-in-place.md
  - ../function-plan.md
  - ../future-plans.md
  - managed-funds.md
  - fund-valuation.md
  - fund-units.md
  - fund-dealing.md
  - fund-charges.md
  - fund-pricing-errors.md
  - fund-income.md
  - fund-tax.md
  - fund-tax-statements.md
  - fund-limits.md
  - valuation-run.md
  - account-valuation.md
  - account-performance.md
  - performance-report.md
  - portfolio-purpose.md
  - instrument-tax-attributes.md
  - reports.md
  - customer-statement.md
  - compliance-role.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adviser-portal/adviser-portal-chart-look.md
  - ../adviser-portal/adviser-portal-fund-update.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
---

# Fund update: the return of a managed fund, and the document of a quarter

Item **MF11** of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md), step 11 of its §9: "the fund update". It writes the roadmap's **Q21**, **Q22** and **Q23** as rules, **Q4** and **Q19** as far as this item needs them, and the points of the item's "Also decide", and it answers what five specs before it left to it: [fund-units.md](fund-units.md) (MF3) R48, [fund-charges.md](fund-charges.md) (MF5) R41, [fund-pricing-errors.md](fund-pricing-errors.md) (MF7) R46, [fund-income.md](fund-income.md) (MF8) R32 and [fund-tax.md](fund-tax.md) (MF9) R44. MF1 to MF10 are accepted and landed.

After MF10 the platform stores, for a fund, a unit price for each pricing day, a fund valuation for each day, a row for each fund charge of each day, and the income of each day attributed to the unit holders. Nothing says how the fund did. No figure is a return of a fund, before tax or after it. Nothing sets the fund charges of a year beside the value of the fund, nothing says what the fund is invested in by kind of asset, and no document is about the fund as a product.

This slice adds four things. The **fund return**: the return of a fund between two days, before tax from its published unit prices and after tax for a **model unit holder** at the top rate. The **fund update figures** of a quarter: the value of the fund, its returns, its fund charges as a percentage of its average net asset value, an example for 10,000 of the fund's currency, the mix of its assets, its largest assets and its **risk indicator**. Two settings that the figures need and the platform cannot know: the **fund update settings**, the texts of the document, and the **target investment mix**. And the **Fund Update**, a catalog report that prints the figures of one fund and one quarter, with the **release** by which a TenantAdmin makes one such document readable by the Advisers and the Customers of the firm.

Every figure is worked out on the read from rows that earlier items stored. Nothing is posted, no price changes, and no run is added.

New: the tables `FundUpdateSettings`, `FundKeyPersonnel`, `FundTargetInvestmentMixes` with `FundTargetInvestmentMixRows`, and `FundUpdateReleases`, and one catalog row (one script); the routes of §8; one problem code; a pie and a risk scale in the chart builder of reports; eight glossary terms. No permission, Transaction type, posting, line of a fund valuation, domain event, port, job, queue, AppHost resource or setting of a host. No change to a portal, a BFF allow-list, a seed or the simulator.

**Status is `accepted`** (2026-12-29), landed 2026-12-29. It is a build contract. Where the code and its tests are: §13. The thirty-three points of §11 were confirmed as recommended, the roadmap's answers Q21, Q22 and Q23 among them (points 1 to 3), and Q4 and Q19 for this item (points 4 and 5). The docs listed in §12 were changed in the same commit. What the check against the code corrected is in §11, "Found at acceptance".

Nothing in this spec says that a fund is a registered scheme, that a document the platform makes is the fund update that the Financial Markets Conduct Regulations 2014 ask of a manager, that a figure is worked out as an applicable framework or methodology asks, or that the firm made anything publicly available (roadmap P9). The platform works the figures out from what it stored and lays them out in the order of the Regulations. §11 names what was read and what was not, and what a document of the platform lacks.

---

## 1. Summary

| | After MF10 | After this slice |
| --- | --- | --- |
| The return of a fund before tax | The prices, one by one. The performance of a fund account is the return of that account ([managed-funds.md](managed-funds.md) R14) | The change of the published unit price between two days (R10, R11) |
| The return of a fund after tax | — | The same for a model unit holder at 28%, with the units that the tax of each quarter would have cancelled and the tax accrued since (R12, R13) |
| A wrong price in the series | A pricing error beside the published price | The return reads the published price and names the error (R14) |
| The fund charges of a year | An accrual row per charge and day | A percentage of the average net asset value of the year to 31 March, split into the management fee and the expenses (R21) |
| What the fund invests in | The stored valuations of its accounts | The mix by asset category with "unknown", and the 10 largest assets as a share of the net asset value (R23, R25) |
| The target mix | — | Dated rows of a fund, a percentage per asset category (R7, R8) |
| The risk of the fund | — | The risk indicator: the annualised standard deviation of the weekly returns, as a category from 1 to 7, or the category the firm states (R26, R27) |
| A market index | — | Still none. The rows are printed as not available, and the document says why (R28) |
| The texts of a document | The names of the supervisor and the custodian on the fund | The fund update settings: the scheme, the description, two addresses, the key personnel, notes and two statements of the firm (R4 to R6) |
| A document about the fund | — | The Fund Update of a fund and a quarter, in the order of the Regulations, with three drawings (R31 to R39) |
| What an Adviser and a Customer read of it | — | The fund update that a TenantAdmin released, through the door of `GET /dealing-funds` (R40 to R43) |

The rule that distinguishes this slice: **the return of a fund reads the published prices and nothing else, and the tax is the tax of nobody in particular.** No Account is at 28% for a whole period by rule, so the return after tax is not read from a tax line. It is worked out for one unit that a model unit holder holds from the start of the period, from the income that MF9 attributed to each unit of each day.

### 1.1 Worked example

The fund is the `North Balanced Fund` of [fund-tax-statements.md](fund-tax-statements.md) §1.1: base currency NZD, unit `NBF`, start day 2027-02-01, launch price 1.0000, prices and units to 4 decimals, priced Monday to Friday, a management fee of 1.00% a year from 2027-03-01, and tax settings that state `multiRatePieFrom` 2027-12-29. The firm is `Demo Wealth Limited`. All figures are invented and are worked out here once; they are the numbers of the tests (roadmap P11). The example is the fund update of the quarter that ended on Friday 2028-03-31.

The published prices that the figures read, and what the fund valuation of the quarter end stored:

| Day | What | Figure |
| --- | --- | --- |
| Mon 2027-02-01 | The first published price, on the basis `Launch`: the first price day | 1.0000 |
| Wed 2027-03-31 | The price of the day before the past year starts | 1.0150 |
| Mon 2028-01-03 | The price at which the tax of quarter 3 of tax year 2028 was applied ([fund-tax.md](fund-tax.md) §1.1) | 1.0420 |
| Fri 2028-03-31 | The price of the quarter end | 1.0485 |
| Fri 2028-03-31 | The fund valuation: `assets` 840,102.36, `liabilities` 1,415.32, `netAssetValue` | 838,687.04 |

**The return before tax** (R10). The past year is 2027-04-01 to 2028-03-31, 366 days, and its opening day is 2027-03-31: 1.0485 ÷ 1.0150 = 1.0330049261, so **3.30%**. Since the fund started, from the first price day: 1.0485 ÷ 1.0000 = 1.0485, which is 4.8500% over 424 days and **4.16%** a year (1.0485 to the power 365 ÷ 424).

**The return after tax** (R12). The model unit holder has 1 unit at the end of the opening day and is taxed at 28%. No day before 2027-12-29 has a fund attribution, so no tax is counted before it. What MF9 stored, summed over the days of each stretch and divided by the units on issue of each day ([fund-tax.md](fund-tax.md) R11):

| Stretch | Taxable amount per unit | Imputation credit per unit | Foreign tax credit per unit |
| --- | --- | --- | --- |
| Quarter 3: 2027-12-29 to 12-31 | 0.00457500 | 0.00035000 | 0.00050000 |
| Quarter 4, to the day quarter 3 was applied: 2028-01-01 to 01-03 | 0.00010000 | — | — |
| Quarter 4, after it: 2028-01-04 to 03-31 | 0.00990000 | 0.00075000 | 0.00125000 |

The first row is the three days of fund-tax §1.1: 5,000.00 ÷ 1,000,000 − 800.00 ÷ 1,000,000 + 300.00 ÷ 800,000. The two rows of quarter 4 are taken as given.

| Step | Working | Result |
| --- | --- | --- |
| Quarter 3: tax | 0.28 × 0.004575 | 0.001281 |
| Quarter 3: credits | Foreign tax 0.0005, below the tax, used in full; then the imputation credit 0.00035 | Net tax 0.000431 |
| Applied on 2028-01-03, inside the period | 0.000431 ÷ 1.0420 = 0.000413627639 of a unit cancelled | 0.999586372361 units from the end of 01-03 |
| Quarter 4: attributed | 1 × 0.0001 + 0.999586372361 × 0.0099 | 0.009995905086 |
| Quarter 4: tax | 0.28 × 0.009995905086 | 0.002798853424 |
| Quarter 4: credits | Foreign tax 0.999586372361 × 0.00125 = 0.001249482965, used in full; imputation 0.999586372361 × 0.00075 = 0.000749689779 | Net tax 0.000799680680 |
| Quarter 4 is applied at the price of 2028-04-03, after the quarter end | The net tax is accrued: it is taken off the value in money | Accrued 0.000799680680 |
| Value at the end of 2028-03-31 | 0.999586372361 × 1.0485 − 0.000799680680 | 1.047266630741 |
| Past year | 1.047266630741 ÷ 1.0150 = 1.0317897840 | **3.18%** |
| Since the fund started | 1.047266630741 ÷ 1.0000 = 1.0472666307: 4.7267% over 424 days | **4.06%** a year |

**The fund charges** (R21). The year to 31 March 2028 has 366 days, and the fund existed for all of it. The net asset values of its 366 fund valuations add up to 358,680,000.00, so the average net asset value is 980,000.00. Its accrual rows: 9,842.17260274 of management fee, and 7,351.00 of expenses (335 days of 20.00 of the supervisor fee of the year to February 2028, and 31 days of 21.00 of the next one).

| Row | Working | Printed |
| --- | --- | --- |
| Manager's basic fee | 9,842.17260274 ÷ 980,000.00 = 1.0043% | 1.00% |
| Other management and administration charges | 7,351.00 ÷ 980,000.00 = 0.7501% | 0.75% |
| Total management and administration charges | 17,193.17260274 ÷ 980,000.00 = 1.7544% | 1.75% |
| Total performance-based fees | The platform has none | 0.00% |
| Total fund charges | The same sum | 1.75% |

**The example of 10,000.00** (R22), for the past year: a return after fund charges of 10,000.00 × 0.0330049261 = **330.05**, which is 3.30%; other charges of 0.00; a return after tax of 10,000.00 × 0.0317897840 = **317.90**.

**The actual investment mix** (R23), from the stored valuations of the two fund accounts on 2028-03-31. The fund valuation folded the account in USD at the rate row 1.6600. `WORLD.SIM` has two asset category rows, 60 of `InternationalEquities` and 40 of `InternationalFixedInterest`; `NEWCO.SIM` has none.

| Asset | Value, NZD | Category |
| --- | --- | --- |
| `KORU`, 30,000 shares, issuer country NZ | 396,000.00 | `AustralasianEquities` |
| `HAVEN`, issuer country NZ | 84,000.00 | `ListedProperty` |
| `ACME.SIM`, 96,000.00 USD, issuer country US | 159,360.00 | `InternationalEquities` |
| `WORLD.SIM`, 40,000.00 USD, issuer country US | 66,400.00 | 39,840.00 `InternationalEquities`, 26,560.00 `InternationalFixedInterest` |
| `NEWCO.SIM`, 10,000.00 USD, no issuer country | 16,600.00 | Not categorised: `Unknown` |
| Cash, NZD | 109,800.00 | `CashAndCashEquivalents` |
| Cash, 4,000.00 USD | 6,640.00 | `CashAndCashEquivalents` |
| A dividend of `KORU` that has gone ex and is not paid | 1,302.36 | `Other` |

| Category | Value | Share |
| --- | --- | --- |
| Cash and cash equivalents | 116,440.00 | 13.86% |
| International fixed interest | 26,560.00 | 3.16% |
| Australasian equities | 396,000.00 | 47.14% |
| International equities | 199,200.00 | 23.71% |
| Listed property | 84,000.00 | 10.00% |
| Other | 1,302.36 | 0.16% |
| Unknown | 16,600.00 | 1.98% |
| Total | 840,102.36 | |

The shares add up to 100.01: each is rounded by itself, and nothing is forced to agree.

**The largest assets** (R25), each as a share of the net asset value of 838,687.04:

| Asset | Country | Type | Share |
| --- | --- | --- | --- |
| `KORU` | NZ | Australasian equities | 47.22% |
| `ACME.SIM` | US | International equities | 19.00% |
| Cash (NZD) | — | Cash and cash equivalents | 13.09% |
| `HAVEN` | NZ | Listed property | 10.02% |
| `WORLD.SIM` | US | Interest in a diversified fund | 7.92% |
| `NEWCO.SIM` | Not stated | Unknown | 1.98% |
| Cash (USD) | — | Cash and cash equivalents | 0.79% |

The fund has seven assets, so seven are listed. They add up to 838,800.00, which is **100.01%** of the net asset value: the fund owes 1,415.32, so its assets are more than its net asset value.

**The risk indicator** (R26). The weekly points run back from 2028-03-31 in steps of 7 days to Friday 2027-02-05, the last one on or after the first price day: 60 weekly returns. The example takes their standard deviation as given: 6.84% a year, which is risk category **4**, on the basis `FundReturnsShort`, since 60 is fewer than 260. A short case that is worked out in full, and is a test of the Domain as it stands: nine prices a week apart, 1.0000, 1.0100, 1.0050, 1.0200, 1.0180, 1.0300, 1.0250, 1.0400 and 1.0420, give eight returns, 1.0000%, −0.4950%, 1.4925%, −0.1961%, 1.1788%, −0.4854%, 1.4634% and 0.1923%, with a mean of 0.0051880959 and squared differences from it that add up to 0.000516162167. The square root of 52 ÷ 7 × 0.000516162167 is 6.19% a year: category 4.

What is set, and what happens:

| Day | Who | What | Result |
| --- | --- | --- | --- |
| 2028-03-20 | TenantAdmin A | `PUT /managed-funds/{id}/fund-update-settings` with the scheme `Demo Wealth Investment Funds`, a description, two addresses and two key personnel | 204 |
| 2028-03-20 | TenantAdmin A | `POST /managed-funds/{id}/target-investment-mixes` with no `effectiveFrom`: 10 cash, 5 international fixed interest, 45 Australasian equities, 30 international equities, 10 listed property | 201: the first row, which holds from the fund's first day |
| 2028-04-01 | TenantAdmin A | `POST /reports/request` with the Fund Update and `{ "managedFundId": "…", "quarterEnd": "2028-03-31" }` | 400 `errors.quarterEnd`, `The dealing of North Balanced Fund is not done through 2028-03-31 yet.` |
| 2028-04-02 | `worker` | The valuation run stores the fund valuation, the price, the income and the attribution of 03-31, and deals the day | The quarter end is ready |
| 2028-04-03 | TenantAdmin A | The same request | 202; a PDF of the figures above |
| 2028-04-03 | TenantAdmin A | `POST /managed-funds/{id}/fund-updates/2028-03-31/release` with the execution | 204 |
| 2028-04-04 | An Adviser, and a Customer of the firm | `GET /dealing-funds/{managedFundId}/fund-updates`, then `…/2028-03-31/download` | The one released update; the PDF |
| 2028-04-20 | TenantAdmin A | Changes the description, asks for the report again and releases the new execution | The first release is kept as replaced; the download gives the new PDF |

Who reads what:

| Who asks | Route | Answer |
| --- | --- | --- |
| TenantAdmin, ComplianceOfficer, SystemAdmin | `GET /managed-funds/{id}/returns?from=2027-04-01&to=2028-03-31` | 200: 3.3005% before tax, 3.1790% after tax, `taxFrom` 2027-12-29 |
| The same | `GET /managed-funds/{id}/fund-updates/2028-03-31` | 200: the figures above |
| The same | `GET /managed-funds/{id}/fund-updates/2028-06-30`, on 2028-04-03 | 404: the quarter has not ended |
| ComplianceOfficer, SystemAdmin | `PUT /managed-funds/{id}/fund-update-settings`, the release | 403 |
| Adviser, Customer | A route under `/managed-funds` | 403 |
| Adviser, Customer | `GET /dealing-funds/{managedFundId}/fund-updates` before the release | 200, an empty list |
| TenantAdmin of another Tenant | Any of them | 404 |

What the example shows:

- **The price is the return.** Nothing but two published prices is read for the 3.30%.
- **The tax is small and it is a model.** 0.12 of a percentage point in the past year, for a unit holder at 28% who never dealt. No Customer of the fund has that line.
- **A quarter that is not applied yet still counts.** The tax of the quarter that ends on the quarter end is taken off as money.
- **No tax before the day the firm states.** The fund was priced from February 2027 and is taxed from 2027-12-29. The document says so.
- **A young fund has a short risk indicator.** 60 weeks, and the document says that the rest of five years is missing.
- **The largest assets can be more than the whole.** They are shares of the net asset value, and a fund owes something on most days.

---

## 2. Scope

**In**

- Domain: `FundReturn` with the model unit holder; `FundChargesOfYear`; `FundAssetMix` and `FundTopAssets`; `RiskIndicator`; `FundUpdateFigures`; `FundUpdateSettings` with its key personnel; `FundTargetInvestmentMix`; `FundUpdateRelease`.
- Application: the commands and queries of §7 under `src/Application/ManagedFunds/Updates/`; one report under `src/Application/Reports/FundUpdate/`; `ReportChart.Pie` and `ReportChart.RiskScale`.
- Database: one script (§6).
- HTTP: the routes of §8.
- Tests: §10, with the cross-tenant 404, and the worked example of §1.1 as fixed numbers.

**Out**

- Making a fund update publicly available, lodging it or its figures with the Registrar, and counting the 20 working days. The firm does all three; the platform stores a PDF and, when a TenantAdmin releases it, shows it to people who are signed in (roadmap P1, Q23).
- A market index, the return of one, a bar of one, and a risk indicator that fills the years a fund did not exist with one: [future-plans.md](../future-plans.md) §16. The rows are printed as not available (R28).
- A template of a fund update. None was found (§11); the document follows the order and the forms of Schedule 4 of the Regulations.
- A fund update of a year for a restricted or a closed scheme, of a multi-fund investment option and of a life cycle stage; the number of investors, which the Regulations ask of a KiwiSaver, a superannuation and a workplace savings scheme only. A KiwiSaver scheme is not planned (roadmap §7).
- The section "Market update", which the Regulations allow and do not ask for.
- A performance-based fee, a fee charged to one unit holder, and the fund charges of a fund that the fund invests in. The first two do not exist on the platform; the third the platform does not know (R21).
- A credit rating: a fund holds listed shares and cash (roadmap Q17).
- The assets of a related underlying fund. A fund of the firm cannot hold units of a fund of the firm ([fund-units.md](fund-units.md) R16); that is candidate MF15.
- A return of a fund that pays income out. No fund does; that is candidate MF14.
- The return after tax of a fund that the firm does not state to be a multi-rate PIE. The platform works out no tax of such a fund, and the row is printed as not worked out (R13).
- A stored return, a stored figure and a stored fund update beside the PDF. Each figure is worked out on the read.
- A schedule, a batch and an event for the report. A person asks for it (R31).
- A check of the texts, of the target mix against what the fund holds, and of a stated risk category: MF12 checks the limits of a fund; the texts are the firm's.
- Which key personnel are new since the last update. The firm writes it in its notes.
- Pages in the Adviser Portal, the Customer Portal and the Back Office, and settings, a target mix or a released update in a seed: a portal spec of this item (roadmap §9).

---

## 3. Stories

1. As a TenantAdmin I read the return of a fund between two days, before tax and after tax at the top rate.
2. As a TenantAdmin I write the texts of the fund update of a fund once: the scheme, the description, the key personnel.
3. As a TenantAdmin I state the target investment mix of a fund, from a day.
4. As a TenantAdmin I read the figures of a quarter before I ask for the document, and I see what is missing.
5. As a TenantAdmin I ask for the Fund Update of a fund and a quarter and get one PDF, in the order the Regulations give.
6. As a TenantAdmin I see why a quarter is not ready: its dealing is not done, or its income waits.
7. As a TenantAdmin I state the risk category of a young fund myself, with what it rests on, when the fund's own returns are too few.
8. As a TenantAdmin I release one document as the fund update of the quarter, replace it by a later one, or withdraw it.
9. As an Adviser I read the released fund updates of a fund that my Customers may invest in.
10. As a Customer I read the released fund updates of the funds of my firm.
11. As a ComplianceOfficer I read the returns, the figures, the settings and the releases, and write none.
12. As a TenantAdmin I see in a document that a price it reads was wrong, and what the correct price was.

---

## 4. Rules

### 4.1 Access and words

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission. The reads under `/managed-funds` (R44 to R46) take `managed-funds.read` (SystemAdmin, TenantAdmin, ComplianceOfficer; [managed-funds.md](managed-funds.md) R1). The writes of the fund update settings (R5), of a target investment mix (R8) and of a release (R40, R41) take `managed-funds.manage` (TenantAdmin). An Adviser and a Customer hold neither → 403. The two routes under `/dealing-funds` (R42, R43) take `dealing-instructions.read` (TenantAdmin, Adviser, ComplianceOfficer, Customer; [fund-dealing.md](fund-dealing.md) R1) and are scoped to the caller's Tenant, as `GET /dealing-funds` is; a SystemAdmin does not hold it → 403. The Fund Update is requested with `reports.tenant.create` and listed and downloaded with `reports.tenant.read`, which only a TenantAdmin holds ([reports.md](reports.md) R6). Missing or dead Bearer → 401, never 302. A disabled current Tenant → 403. A fund of another Tenant, or an unknown id → 404, not 403. A TenantAdmin, an Adviser, a ComplianceOfficer and a Customer name no Tenant: a `tenantId` in a query or a body → 400. A SystemAdmin reads the fund of any Tenant by its id. Path ids and JSON ids are PublicId; `{quarterEnd}` is a day as `yyyy-MM-dd`. |
| R2 | **Who does what** (roadmap Q20, Q19). A TenantAdmin writes the settings and the target mix, asks for the Fund Update, and releases, replaces and withdraws a fund update, each by one person: no write of this slice moves money or changes a figure. A ComplianceOfficer and a SystemAdmin read the returns, the figures, the settings and the releases, and write none. An Adviser, a ComplianceOfficer and a Customer read the released fund updates of every fund of their Tenant that has a unit, also of a fund they hold nothing of: it is a document about a product, and it names no person (R42). The `worker` generates the document. No role is added. |
| R3 | **Words** (roadmap Q24). A **quarter end** is 31 March, 30 June, 30 September or 31 December, a UTC date read as written, as every day of a fund is ([fund-income.md](fund-income.md) R7). The **price of a day** `d` of a fund, `P(d)`, is the `price` of its latest `Published` unit price dated on or before `d` ([fund-units.md](fund-units.md) R20, R24); a fund has none before its **first price day**, the day of its earliest `Published` unit price. A **fund return** is the return of a managed fund over a period of days, before tax and after tax (R10, R12). The **model unit holder** is the unit holder for whom the return after tax is worked out: nobody on the register (R12). The **fund update figures** of a fund and a quarter end are what R16 to R29 work out. The **fund update settings** are the texts of R4. A **target investment mix** is a dated row of R7. The **risk indicator** is the risk category of R26, a whole number from 1 to 7. The **Fund Update** is the catalog report of R31, and a **released fund update** one execution of it that a TenantAdmin released for a quarter (R40). "Fund update", "risk indicator", "fund charges", "market index", "relevant date" and "publicly available" are also words of the Financial Markets Conduct Regulations 2014. The platform's words claim no more than what this spec says (roadmap P9). The **top rate** is 28%, the highest of the four rates of [fund-tax.md](fund-tax.md) R7. A **year to 31 March** `Y` is 1 April `Y − 1` to 31 March `Y`: the tax year of a fund, and the disclosure year of the Regulations for a managed fund (§11). |

### 4.2 The settings of a fund update

| ID | Rule |
| --- | --- |
| R4 | **Fund update settings** (roadmap P7). A fund has at most one record of fund update settings, with the fields of the table below. Every field is the firm's own text or statement. The platform holds it, prints it and checks only its shape (roadmap P1). The record is not dated: a document prints the settings as they are when it is made, and the stored PDF is the record of what was printed. It keeps who wrote it last and when. A fund with no record reads as a record with every field `null`, `false` or empty. |
| R5 | **Write.** `PUT /managed-funds/{id}/fund-update-settings` (`managed-funds.manage`) with every field of R4 and `rowVersion` → 204. The body is the whole record: a text left out is read as `null`, `keyPersonnel` left out as an empty list, and a boolean left out as `false`. The first write of a fund takes no `rowVersion` (one that is sent → 400); once a record exists a missing `rowVersion` → 400 and a stale one → 409 `stale_row_version`. A field outside its shape → 400 `errors` at the field. A body with `tenantId`, `managedFundId` or `id` → 400. A fund needs no unit and no account to have settings. A Closed fund → 400 under the empty `errors` key, `The fund is closed.` No `Idempotency-Key` and no domain event. |
| R6 | **Key personnel.** `keyPersonnel` is a list of 0 to 5 people, kept in the order sent: `name` and `position` (each trimmed, 1 to 200 characters), `positionSince` (a day, not after the platform's UTC date), and `otherPosition`, `null` or `{ title, organisation, months, current }`: a title and an organisation (each 1 to 200 characters), a whole number of months from 0 to 1,200, and `current`, a boolean. With `current` `false` it is the person's previous position and how long they held it; with `true` it is another position that the person holds now, which the firm judges to say more. More than 5 → 400 `errors.KeyPersonnel`, `KeyPersonnel lists at most 5 people.` The time in the position is worked out for a quarter end `E`: the whole months from `positionSince` to `E`, plus one when 15 days or more are left over, printed as "{y} years and {m} months". A person whose `positionSince` is after `E` is left out of the figures of `E`. The platform does not know who has the most impact on the investment decisions of a fund, and does not say which person is new since the last document. |
| R7 | **Target investment mix** (roadmap P7, and the item's "one setting"). A dated row of one fund: `effectiveFrom`, a day, and `rows`, a list of 1 to 9 `{ category, percent }` with the nine asset categories of [portfolio-purpose.md](portfolio-purpose.md) R4 and the shape of its R5: each category at most once, `percent` a whole number from 1 to 100, the percentages adding up to exactly 100 (else 400 `errors.Rows`, `Rows must list each asset category at most once, each with a whole percentage from 1 to 100, and the percentages must add up to 100.`). `Unknown` is no category of a target. The **first row** of a fund has no `effectiveFrom` and holds from the fund's first day. The target mix of day `d` is the row with the latest `effectiveFrom` on or before `d`, or the first row when there is none; a fund with no row has no target mix. It is what the firm states that the fund aims at. A row may also carry a range, `min` and `max`, two whole numbers from 0 to 100 around its `percent`; only a row with a range may have a `percent` of 0. The platform checks what the fund holds against the ranges each day, and against nothing else of a target mix ([fund-limits.md](fund-limits.md) R5, R10; accepted 2026-12-29, landed 2026-12-29). |
| R8 | **Write a target mix.** `POST /managed-funds/{id}/target-investment-mixes` (`managed-funds.manage`) with `rows` and, for every row but the first, `effectiveFrom` → 201 `{ "id" }` with `Location`. A fund with no row takes a body without `effectiveFrom` only (else 400 `errors.EffectiveFrom`, `The first target mix of a fund holds from its first day and takes no EffectiveFrom.`). A fund with a row needs `effectiveFrom`: after the platform's UTC date (else 400 `errors.EffectiveFrom`, `EffectiveFrom must be after today (UTC).`) and not the date of another row of the fund (else 400 `errors.EffectiveFrom`). A row is **in effect** when it is the first row or its `effectiveFrom` is on or before today; otherwise it is **pending**. Only a pending row may be changed (`PUT …/{mixId}` with the whole row and `rowVersion` → 204) or deleted (`DELETE …/{mixId}` → 204). A row in effect → 409 `target_investment_mix_in_effect`. Missing `rowVersion` → 400; stale → 409 `stale_row_version`. A Closed fund → 400 under the empty `errors` key, `The fund is closed.` So the target mix of a day that has come never changes, and a document of a past quarter prints the target of that quarter whenever it is made. The rule is that of the pricing settings ([fund-units.md](fund-units.md) R10, R11). A range is written with its row and is dated with it: a range that has come never changes, and a fund with a target mix gets ranges by a new row for a day to come ([fund-limits.md](fund-limits.md) R5; accepted 2026-12-29, landed 2026-12-29). |

The fields of the fund update settings (R4):

| Field | Shape | What it is |
| --- | --- | --- |
| `schemeName` | `null`, or trimmed, 1 to 200 characters | The name of the scheme that the fund belongs to, as the firm's governing document names it |
| `description` | `null`, or trimmed, 1 to 1,000 characters | A brief description of the fund and its investment objective |
| `riskProfileUrl` | `null`, or an absolute `https` address of at most 300 characters | Where a person can work out their attitude to risk |
| `offerRegisterUrl` | `null`, or an absolute `https` address of at most 300 characters | Where the offer of the fund is registered |
| `currencyHedging` | `null`, or trimmed, 1 to 500 characters | The extent of currency hedging, when the firm judges that it matters |
| `notes` | `null`, or trimmed, 1 to 2,000 characters | Explanatory notes of the firm's own |
| `keyPersonnel` | R6 | The people who have the most impact on the investment decisions of the fund |
| `statedRiskCategory` | `null`, or `{ category, basis }`: a whole number from 1 to 7, and a text of 1 to 1,000 characters | The risk category that the firm worked out itself, and what it rests on (R27) |
| `preparedUnderActStated` | A boolean, `false` at the start | The firm's statement that it prepares the fund updates of this fund in accordance with the Financial Markets Conduct Act 2013 (R35) |

An address that is not absolute, not `https` or longer than 300 characters → 400 at its field, `… must be an https address of at most 300 characters.`

### 4.3 The return of a fund

| ID | Rule |
| --- | --- |
| R9 | **The period.** A fund return is for the days `from` to `to`, inclusive, of a fund that has a first price day `p0`. The **opening day** is `o = from − 1`: the return runs from the end of `o` to the end of `to`. `to` is at most the fund's `dealtThrough` ([fund-dealing.md](fund-dealing.md) R13), the last day whose price is settled and whose dealing is done, and defaults to it. `from` defaults to `p0 + 1`, and a `from` on or before `p0` is read as `p0 + 1`: nobody held a unit before the first price day, and a unit bought on it was bought at its price. `dayCount = to − o`. The price of a day is `P(d)` of R3, so a period may open or close on a day that is not a pricing day or whose price was passed over: it then reads the last price published before it, and the read says which day each price is of. No price is worked out, carried or estimated for the return ([fund-units.md](fund-units.md) R27). |
| R10 | **Before tax** (roadmap Q21, P6). `factor = Round(P(to) ÷ P(o), 10, AwayFromZero)` and `returnPercent = Round((factor − 1) × 100, 4, AwayFromZero)`. It is the percentage change in the value of one unit: a fund pays nothing out, so nothing is reinvested, and no flow is in it. The price is after every fund charge that accrued ([fund-charges.md](fund-charges.md) R19) and after the costs of the fund's trades, which are in the prices it traded at. It is before the tax of every unit holder: that tax is paid by cancelling units and is in no price ([fund-tax.md](fund-tax.md) R27). It is the return of a unit holder at a rate of 0%. The performance of a fund account is not read: it is the return of one account in its currency ([managed-funds.md](managed-funds.md) R14). |
| R11 | **A year.** When `dayCount` is above 366, a return also has `annualisedPercent = Round(((1 + R) ^ (365 ÷ dayCount) − 1) × 100, 4, AwayFromZero)`, with `R` the return of the period as a fraction, in double arithmetic, as [account-performance.md](account-performance.md) R22 does; otherwise it is `null`. The limit is 366 and not 365 so that a year with a 29 February is not annualised. The figures of a quarter have a rule of their own for a period of 5 or of 10 whole years (R19, R20). |
| R12 | **After tax: the model unit holder** (roadmap Q21). The return after tax is the return of one unit that a model unit holder holds from the end of `o`, taxed at the top rate as [fund-tax.md](fund-tax.md) taxes a unit holder, with no rounding to the cent and no test of an exit. `h` is the number of units of the holder, 1 at the end of `o`. The days from `o + 1` to `to` are taken in stretches: a **stretch** is the days of the period inside one quarter of [fund-tax.md](fund-tax.md) R13. A day counts when it has a fund attribution with units on issue `U` above 0 ([fund-tax.md](fund-tax.md) R11), and each day is taken with the `h` of the end of the day before. For a stretch: `A = Round(Σ h × taxableAmount ÷ U, 12)`, `IC = Round(Σ h × imputationCredits ÷ U, 12)` and `FTC = Round(Σ h × foreignTaxCredits ÷ U, 12)`, each sum over its days in decimal arithmetic and rounded once, half away from zero. Then `tax = Round(0.28 × A, 12)`; the foreign tax credits are used first and only up to `Max(tax, 0)`, what is left is carried to the next stretch of the same tax year and lost at its end; then the imputation credits in full ([fund-tax.md](fund-tax.md) R16); `net = tax − foreign tax used − IC`. When the stretch ends with its quarter and the fund tax quarter of that quarter is `Applied` with an `appliedDay` `x` on or before `to`: at the end of `x`, `h` becomes `h − Round(net ÷ price, 12)`, with the `price` that the quarter stores; a `net` below 0 adds units. Otherwise the `net` is **accrued**: it is added to `accrued`, in money. `value = Round(h × P(to) − accrued, 12)`, `factor = Round(value ÷ P(o), 10, AwayFromZero)`, and the percentages are as in R10 and R11. For a fund with a last PIE day, the last stretch with tax ends on that day: it is the `to` of the last quarter, and no day after it has a fund attribution ([fund-limits.md](fund-limits.md) R25; accepted 2026-12-29, landed 2026-12-29). |
| R13 | **What the return after tax reads, and when it has none.** It reads the fund attributions and the applied fund tax quarters of MF9, and no tax line: a tax line is of one Account at that Account's rate with that Account's credits, and no Account need be at 28% for a period ([fund-tax.md](fund-tax.md) R44, refined). It reads no fund income. `afterTax` has a `status`, the first that applies: `NoTaxSettings`, when the fund has no tax settings or a `multiRatePieFrom` after `to`: no figure, since the platform works out no tax of a fund that the firm does not state to be a multi-rate PIE; `NotAttributed`, when the fund's `attributedThrough` is before `to`: no figure, since a day of the period waits for its income; `Ok`. With `Ok` the read gives `taxFrom`, the later of `o + 1` and `multiRatePieFrom`: the first day whose income is taxed. The days before it carry no tax, and a document says so (R29). It also gives `incompleteDays`, the number of fund attributions of the period with `complete` `false` ([fund-tax.md](fund-tax.md) R12): their income leaves something out, the tax on it is too low, and a document says so. A quarter that is `Held`, `Ready`, or not worked out yet is accrued as any quarter that is not applied by `to`: the return does not wait for a person. Inside the figures of a quarter the test of `NoTaxSettings` looks at the quarter end, not at the end of each return: when the fund is a multi-rate PIE on `E`, a year that ended before `multiRatePieFrom` counts no tax, so its return after tax is its return before tax, as the days before that day count none in the past year and since the fund started (R20). With a last PIE day `L`, `NotAttributed` reads the earlier of `to` and `L`, and the days after `L` count no tax ([fund-limits.md](fund-limits.md) R25; accepted 2026-12-29, landed 2026-12-29). |
| R14 | **A wrong price stays in the series** ([fund-pricing-errors.md](fund-pricing-errors.md) R46). A return reads published prices, and a published price never changes ([fund-units.md](fund-units.md) R26). When a price that a return read, an opening price, a closing price or the price of an applied quarter, is of a day of a pricing error of the fund whose status is `Approved`, `Applied` or `NotMaterial`, the read lists it in `pricingErrors`: `{ date, publishedPrice, correctPrice, errorPercent, status }`. No return is worked out again at a correct price: people were issued and paid at the published one (roadmap P2). A `Draft` and a `Proposed` error are not listed: the firm has not said yet what they are. |
| R15 | **One place, and nothing stored.** `FundReturn.Of(prices, attributions, quarters, from, to)` in Domain is the one place that works a fund return out. The returns read, every return of the figures of a quarter and the document call it, and none forms a return of its own. No table holds a return. Every input is a row that no longer changes for a day on or before `dealtThrough`: a published price, a fund attribution, an applied quarter. A quarter that is applied after a read is applied on a day after `dealtThrough`, so after `to`: the read accrued it, and it stays accrued. So the figures of a return are the same on every read. Only `pricingErrors` can grow, when the firm decides a pricing error later. This slice adds no stored result to what [ADR 0022](../adr/0022-derived-cost-restated-in-place.md) rule 14 keeps as written. |

### 4.4 The figures of a quarter

| ID | Rule |
| --- | --- |
| R16 | **The quarter ends of a fund, and ready.** A fund with a unit has fund update figures for each quarter end `E` from the first one on or after its first price day to the latest one on or before the platform's UTC date. While the fund has no first price day its start day stands in its place, so that the list can say what a quarter end waits for. The figures of `E` are **ready** when none of these holds, read in this order: `NoPrice`, the fund has no first price day yet; `NotDealt`, the fund's `dealtThrough` is `null` or before `E`; `NotAttributed`, the fund has tax settings with a `multiRatePieFrom` on or before `E` and its `attributedThrough` is `null` or before `E`. A quarter end is ready on the second day after it at the earliest ([fund-valuation.md](fund-valuation.md) R3), and later while a price is held or the income of the fund waits for a classification ([fund-units.md](fund-units.md) R35; [fund-income.md](fund-income.md) R21). The platform makes nothing ready by an estimate and tells nobody that a quarter end waits; the list of R45 shows it. A fund with no unit has no quarter end. With a last PIE day `L`, `NotAttributed` reads the earlier of `E` and `L` ([fund-limits.md](fund-limits.md) R25; accepted 2026-12-29, landed 2026-12-29). |
| R17 | **Worked out on the read.** The figures of a ready quarter end are worked out when they are read, by `FundUpdateFigures.Of` in Domain, from: the unit prices, the fund valuation of `E` with its lines, the stored valuations of the fund accounts of `E` with their lines, the Instruments of those lines with their asset categories and their issuer country as they are at the read, the fund valuations and the fund charge accruals of the year of R21, the fund attributions and the fund tax quarters, the pricing errors, the target mix of `E`, and the fund update settings as they are at the read. Nothing is stored. The returns, the fund charges, the value of the fund and the risk indicator rest on rows that no longer change, and are the same on every read. Three parts can differ between two reads: the mix and the types of the largest assets, when a person states the asset categories of an Instrument anew ([portfolio-purpose.md](portfolio-purpose.md) R8); the texts, when the settings are written; and the stated risk category. A stored PDF keeps what it printed. |
| R18 | **The value of the fund.** `netAssetValue` is that of the fund valuation of `E`, in the base currency with its decimal places; `totalValue` is it rounded to a whole unit of the currency, half away from zero, and is what a document prints as "Total value of the fund". `valuationComplete` is the `complete` of that fund valuation: when it is `false` the value leaves something out and a document says so (R29). `startDate` is the fund's start day ([managed-funds.md](managed-funds.md) R4), printed as "The date the fund started"; `firstPriceDay` is given beside it, and every return since the fund started runs from it. |
| R19 | **The returns of the table.** `pastYear` is the fund return (R9 to R13) of the 12 months that end on `E`: `from` is the day after the same date one year before `E`, and `E` is a last day of a month, so the opening day is the last day of the same month one year before. It is not annualised. It is `null`, and printed as "Not applicable", when the opening day is before the first price day: the fund did not exist for the whole year. `fiveYears` is the return of the 60 months that end on `E`, as an average annual compound return: `Round(((factor) ^ (1 ÷ 5) − 1) × 100, 2, AwayFromZero)`. It is `null`, and its column is left out, when its opening day is before the first price day. Each has `beforeTaxPercent` and `afterTaxPercent`, rounded to 2 decimals half away from zero from the factor; `afterTaxPercent` is `null` with the `afterTaxStatus` of R13 when the return after tax has no figure. `returns.afterTaxStatus` is that of a return that ends on `E`, and `returns.taxFrom` that of `pastYear`, or of `sinceStart` (R20) when `pastYear` is `null`. |
| R20 | **The return of each year, and since the fund started.** `yearlyReturns` has one entry per year to 31 March `Y` that is **complete** for the fund, oldest first: its opening day, 31 March `Y − 1`, is on or after the first price day, and 31 March `Y` is on or before `E`. At most the last 10 are given. An entry is `{ yearEnd, afterTaxPercent, beforeTaxPercent }`, the plain return of that year. For a fund that is a multi-rate PIE on `E`, a year that ended before `multiRatePieFrom` has the same figure after tax as before tax (R13); the note `TaxFrom` says that no tax is counted before that day. `sinceStart` is the return from the first price day to `E`, the period of R9 with no `from`: `{ firstPriceDay, dayCount, annualised, afterTaxPercent, beforeTaxPercent }`, as a return a year by R11 when the period is longer than 366 days, with `annualised` `true`, and as the plain return otherwise. With 10 complete years `sinceStart` is replaced by `lastTenYears`, the average annual compound return of the 120 months that end on `E`, by the rule of R19 with the power 1 ÷ 10. A fund with no complete year has an empty list, and a document draws no graph. Every figure has 2 decimals. |
| R21 | **Fund charges** ([fund-charges.md](fund-charges.md) R41). `Y` is the latest 31 March on or before `E`, and `A` the 1 April before it: the first day of the year to `Y`. When the fund's start day is on or before `A`, the **year of the charges** is `A` to `Y`. Otherwise the fund did not exist for a whole such year: the period is then the days from the fund's start day to `E`, and the figures are an `estimate`, each charge multiplied by 365 and divided by the number of days of the period. `averageNetAssetValue` is the sum of the `netAssetValue` of the fund valuations of every day of the period, divided by the number of those days, and rounded to the decimal places of the base currency: a fund is valued every day, so a day is its valuation period (§11). `managementFee` is the sum of the `amount` of the `ManagementFee` accrual rows of the days of the period, and `expenses` the sum of the `Expense` rows ([fund-charges.md](fund-charges.md) R16), each with 8 decimals. The percentages, each `Round(x ÷ averageNetAssetValue × 100, 2, AwayFromZero)`: `managersBasicFeePercent` from `managementFee`; `otherManagementAndAdministrationPercent` from `expenses`; `managementAndAdministrationPercent` and `totalPercent` from the two together; `performanceBasedFeesPercent` is 0.00. Each is rounded by itself, so the two parts can differ from the total by 0.01. `complete` is `false` when a fund valuation of the period is not complete or an accrual row has `complete` `false` ([fund-charges.md](fund-charges.md) R17). With an average of 0 or below every percentage is `null`. The charges are what accrued, paid or not. They leave out what the platform does not hold: the charges inside a fund that the fund invests in, and they are not net of a rebate. A document says the first (R29). |
| R22 | **The example.** `example` is for `amount` 10,000.00 of the base currency over the period of `pastYear`, or, when that is `null`, over that of `sinceStart`, whose `from` is the day after the first price day (R9): `{ amount, from, to, returnAfterCharges, returnPercent, otherCharges, returnAfterTax }`. `returnAfterCharges = Round(amount × (factor before tax − 1), 2, AwayFromZero)`, with `returnPercent` the return before tax to 2 decimals; `otherCharges` is 0.00, since no fund charges a unit holder anything by the head; `returnAfterTax = Round(amount × (factor after tax − 1), 2, AwayFromZero)`, `null` when the return after tax has no figure. The figure before tax is the one the regulator's page prefers for the first amount (§11). |
| R23 | **The actual investment mix.** From the fund valuation of `E` ([fund-valuation.md](fund-valuation.md) R19). For each `Account` line that is `Counted`, with `rate` the rate that the line stores, or 1 for the base currency: the `cash` of its stored valuation, folded as `Round(cash × rate, dp, AwayFromZero)`, is `CashAndCashEquivalents`; and each line of that stored valuation with the status `Valued` is folded the same way from its `value` and spread over the asset categories of its Instrument: a row of `percent` takes `Round(folded × percent ÷ 100, dp, AwayFromZero)`, and the last row takes what is left, so that the parts of a holding add up to it. A holding of an Instrument that is not categorised is `Unknown`. Every other asset line of the fund valuation that is `Counted`, an amount that the fund is owed, is `Other` at its `value`. `actualMix` is `{ total, categories, complete }`: `total` is the sum of the parts; `categories` lists each category with a value that is not 0 as `{ category, value, percent }`, in the order of [portfolio-purpose.md](portfolio-purpose.md) R4 with `Unknown` last, with `percent = Round(value ÷ total × 100, 2, AwayFromZero)`, `null` with a `total` of 0 or below. Nothing is forced to add up to 100.00, and `total` can differ from the `assets` of the fund valuation by a cent or two, since each part is folded by itself. `complete` is that of the fund valuation: a holding that had no value and a line with no rate are in no part. Negative cash of an account counts as it is, below 0, in its category. |
| R24 | **The target investment mix.** `targetMix` is the row of R7 for day `E`: `{ id, effectiveFrom, rows }`, or `null` for a fund that had none then. Each row gives its `min` and `max` too. A document prints the rows with a `percent` above 0 and no range ([fund-limits.md](fund-limits.md) R5; accepted 2026-12-29, landed 2026-12-29). |
| R25 | **The largest assets.** An **asset** of the fund on `E` is the cash of one currency over its `Account` lines, named "Cash ({currency})", or the holdings of one Instrument over its fund accounts, each folded as in R23. An amount that the fund is owed is no asset of this list. `topAssets` lists the 10 assets of the highest value, or all when the fund has fewer, the highest first and then by name: `{ name, symbol, instrumentId, country, type, value, percentOfNetAssetValue }`. `name` is the Instrument's name; `country` is its issuer country ([instrument-tax-attributes.md](instrument-tax-attributes.md) R4) or `null`, and `null` for cash; `type` is the one asset category of an Instrument with one row, `DiversifiedFund` for an Instrument with more than one row ([portfolio-purpose.md](portfolio-purpose.md) R30), `Unknown` for one with none, and `CashAndCashEquivalents` for cash. `percentOfNetAssetValue = Round(value ÷ netAssetValue × 100, 2, AwayFromZero)`, and `totalPercent` is the sum of the values over the net asset value, rounded once. The base is the net asset value and not the assets, so the list can come to more than 100. An asset with a value of 0 or below is not listed. With a net asset value of 0 or below every percentage is `null`. |
| R26 | **The risk indicator.** The **weekly points** are `E`, `E − 7`, `E − 14` and so on, back to the last one that is on or after the first price day, and at most 261 of them: five years of weeks. A point reads the price of its day (R3). The weekly return `k` is `Round(P(point k − 1) ÷ P(point k) − 1, 10, AwayFromZero)`, so there are `T` returns for `T + 1` points, at most 260. `mean` is their sum over `T`. The annualised standard deviation is `σ = √(52 ÷ (T − 1) × Σ(return − mean)²)`: the sum in decimal arithmetic, the root in double arithmetic. `annualisedStandardDeviationPercent = Round(σ × 100, 2, AwayFromZero)`. The risk category is the row of the table below that `σ`, not rounded, falls in. `riskIndicator` is `{ category, annualisedStandardDeviationPercent, weeks, from, to, basis, stated }`, with `weeks` = `T` and `from` the last point. `basis`: `FundReturns` with 260 returns; `FundReturnsShort` with 52 to 259; `NotAvailable` with fewer than 52, when `category` and the percentage are `null`: a standard deviation of a few months says little. The returns are before tax and after every fund charge and trade cost, since they are changes of the unit price (R10). The platform fills no week with the return of a market index (R28), so the indicator of a fund younger than five years rests on fewer weeks than the Regulations name, and a document says so (R29). |
| R27 | **A stated risk category** (roadmap P1). When the fund update settings have a `statedRiskCategory`, `riskIndicator.stated` is `{ category, basis }` and a document prints that category in the place of the one worked out, with the firm's `basis` as its note. The read still gives what the platform worked out beside it. It is how a firm that fills the missing years with a market index, or that judges that the standard deviation of the fund would mislead, prints its own figure: the Regulations put both on the manager (§11). The platform checks the number from 1 to 7 and nothing else. A stated category holds for every quarter end until the settings are written again. |
| R28 | **No market index** (roadmap Q22). `marketIndex` is `null` in the figures of every fund: the platform has no index and no price history of one ([future-plans.md](../future-plans.md) §16). A document prints the row of the market index with "Not available", draws no bar of an index, and says why (R29). The platform does not say that a fund may leave the index out. The conditions of the Regulations that allow it are for a fund that holds assets for which no appropriate market index exists, and a fund of listed shares and cash is no such fund (§11). So a firm whose fund needs the index adds it outside the platform until the platform has one, and that is among what `preparedUnderActStated` is the firm's own statement about. |
| R29 | **Notes and what is missing.** `notes` is a list of the codes of the table below that apply, in its order; a document prints the sentence of each in its section "Notes", and then the firm's own `notes`. `missing` lists what a document would print as "Not stated", in this order: `SchemeName`, `Description`, `RiskProfileUrl`, `OfferRegisterUrl`, `KeyPersonnel` (no person in the position on `E`), `TargetMix`. The `{n}` of `TaxIncomplete` is the number of different days over every return of the figures. Nothing is refused for a missing text: the figures are read and the document is made, and a person sees what it lacks before it is released (roadmap P1). |

The risk categories (R26), from Schedule 4 clause 6(1)(b) of the Regulations (§11). They are constants in Domain (`RiskIndicator.Bands`) and change only with an amendment to this spec.

| Risk category | Annualised standard deviation |
| --- | --- |
| 1 | 0% to less than 0.5% |
| 2 | 0.5% or more, but less than 2% |
| 3 | 2% or more, but less than 5% |
| 4 | 5% or more, but less than 10% |
| 5 | 10% or more, but less than 15% |
| 6 | 15% or more, but less than 25% |
| 7 | 25% or more |

The notes (R29). `{firm}` is the first line of the firm block ([customer-statement.md](customer-statement.md) R29), and `{fund}` the fund's name.

| Code | When | Sentence |
| --- | --- | --- |
| `ReturnsFromUnitPrices` | Always | "Returns are worked out from the unit prices that {fund} published. When a period starts or ends on a day with no price, the last price before that day is used." |
| `NoMarketIndex` | Always | "No market index return is shown. The system that made this document holds no market index for {fund}." |
| `TaxFrom` | A return after tax has a `taxFrom` after its first day | "{firm} states that {fund} is a multi-rate portfolio investment entity (PIE) from {multiRatePieFrom}. Returns after tax count no tax before that day." |
| `TaxTo` | The fund has a last PIE day before `E` ([fund-limits.md](fund-limits.md) R25; accepted 2026-12-29, landed 2026-12-29) | "{firm} states that {fund} is not a portfolio investment entity after {multiRatePieTo}. Returns after tax count no tax after that day." |
| `NoTax` | `afterTaxStatus` is `NoTaxSettings` | "{firm} has not stated that {fund} is a portfolio investment entity. No return after tax is worked out." |
| `TaxIncomplete` | A return after tax has `incompleteDays` above 0 | "The income of {n} days could not be worked out in full. The tax in the returns after tax leaves out what was missing." |
| `PricingError` | Once per entry of `pricingErrors`, over every return of the figures and every weekly point | "The unit price of {date} was {publishedPrice}. {firm} recorded a pricing error for that day: the correct price was {correctPrice}. Returns in this document use the published price." |
| `ValueIncomplete` | `valuationComplete` or `actualMix.complete` is `false` | "Some assets of the fund could not be valued on {E}. The total value, the investment mix and the largest investments leave them out." |
| `ChargesEstimated` | `fundCharges.estimate` is `true` | "The fund has not existed for a whole year to 31 March. The fund charges are an estimate: the charges from {from} to {E}, as a rate for a year." |
| `ChargesIncomplete` | `fundCharges.complete` is `false` | "On some days of the year the value of the fund left an asset out. The fund charges and the average value are as the fund recorded them on those days." |
| `ChargesOfUnderlyingFunds` | Always | "The fund charges are the management fee and the expenses that {fund} recorded. The charges inside a fund that {fund} invests in are not included." |
| `RiskShortHistory` | `riskIndicator.basis` is `FundReturnsShort` and no category is stated | "The risk indicator is based on the returns of {fund} for the {weeks} weeks to {E}. The fund has fewer than five years of returns, and no market index return was used for the rest. The indicator may be a less reliable guide to how much the value of the fund may go up and down." |
| `RiskNotAvailable` | `riskIndicator.basis` is `NotAvailable` and no category is stated | "{fund} has less than one year of weekly returns. No risk indicator is worked out." |
| `RiskStated` | A category is stated | "{firm} worked out the risk indicator itself: {basis}" |
| `MixUnknown` | `actualMix` has `Unknown` | "\"Unknown\" is an asset that {firm} has not put into a category: {names of the Instruments, by symbol}." |
| `MixOther` | `actualMix` has `Other` | "\"Other\" is: {the asset category note of each Instrument with an `Other` row, by symbol}; and money that the fund is owed and has not been paid." Each part is printed only when it is there |
| `Country` | `topAssets` has an Instrument | "The country of an investment is where its issuer is resident for tax, as {firm} recorded it." |

### 4.5 The Fund Update

| ID | Rule |
| --- | --- |
| R30 | **For a fund that needs one** (roadmap Q4). The rules of a fund update are those of a fund that is a registered scheme offered to the public. The platform stores no status of registration ([managed-funds.md](managed-funds.md) R3), so nothing makes a Fund Update by itself: a person asks for it, for the funds and the quarters that the firm needs one for. A firm whose fund is offered only inside its own discretionary service asks for none, and nothing else of this slice depends on the document: the returns and the figures are read without it. |
| R31 | **Catalog row.** Code `fund-update`, PublicId `88c655a2-9dd1-4655-9a86-0b0bd8e8470c`, name "Fund Update", function "One managed fund of the firm at the end of a quarter: its value, its returns before and after tax, its fund charges, what it invests in and its risk indicator.", scope `Tenant`, allowed triggers `["manual"]`, active. A Tenant uses it only when it is granted ([reports.md](reports.md) §5). Access as the Pricing Error Report ([fund-pricing-errors.md](fund-pricing-errors.md) R39). No schedule, no batch and no event side: `POST /reports/schedules` that names it → 404, also when a SystemAdmin has added `"scheduled"` to the catalog row. A quarter end is ready on a day that no schedule knows (R16), and a person reads the document before it is released. |
| R32 | **Parameters.** `{ "managedFundId": "<publicId>", "quarterEnd": "2028-03-31" }`, both required: 400 `errors.managedFundId`, `managedFundId is required.`; 400 `errors.quarterEnd`, `quarterEnd is required.` A fund that is not of the Tenant → 400 `errors.managedFundId`, `The managed fund was not found.` `quarterEnd` not a day → 400 `errors.quarterEnd`, `quarterEnd must be a date (yyyy-MM-dd).`; not a quarter end → `quarterEnd must be 31 March, 30 June, 30 September or 31 December.`; after the platform's UTC date → `The quarter to {E} has not ended.` Then R16, each as 400 `errors.quarterEnd`: a fund with no unit, or a quarter end before the first one of the fund → `{fund} has no unit price on or before {E}.`; `NoPrice` → the same; `NotDealt` → `The dealing of {fund} is not done through {E} yet.`; `NotAttributed` → `The income of {fund} is not attributed through {E} yet.` Any other field → 400 `errors.parameters`, `unknown field.` The stored snapshot is `{ managedFundId, quarterEnd }`. A Closed fund is served. It may be asked for any number of times: each execution prints the figures and the settings as they are then. |
| R33 | **Generation.** The generator reads the figures of R17 once, in one database transaction at SNAPSHOT, with the firm details of the Tenant ([customer-statement.md](customer-statement.md) R29). It makes the checks of R16 again: a quarter end that is not ready → the execution is `Failed` with the kind `Refused` and the message of R32, and no file is written. Every number of the PDF is a field of the figures; the generator forms none. The place of a mark in a drawing is drawing, not a figure ([performance-report.md](performance-report.md) R14). Generation writes the result file and the status of its execution and nothing else. |
| R34 | **Header.** The firm block; the words "Fund Update", as the title; "{fund name} ({symbol})"; "Scheme: {schemeName}", or "Scheme: Not stated"; "For the quarter ended {E}"; "Made on {date} (UTC)". The platform prints the day the document was made and counts no working day (roadmap Q23): on which day the firm made a fund update publicly available, and whether that was inside the time the Regulations give, the platform does not know. The dates of the document are UTC dates, and "{E}" and every other day are printed as "31 March 2028". The document is A4 portrait. A heading, a sentence that introduces a table, and the first two sentences under the annual return graph stand on one page with what they are about, and a drawing or a table of figures is never split across two pages. |
| R35 | **Sections 1 and 2.** The ten sections have the headings and the order of Schedule 4 clause 55 of the Regulations, each printed as written. **"What is the purpose of this update?"**: "This document tells you how {fund} has performed and what fees were charged. The document will help you to compare the fund with other funds." Then, only when the settings have `preparedUnderActStated` `true`: "{firm} prepared this update in accordance with the Financial Markets Conduct Act 2013." Then always: "This information is not audited and may be updated." The middle sentence is the manager's own statement: the platform prints it for a firm that makes it and for no other (roadmap P9). **"Description of this fund"**: the `description`, or "Not stated"; then a table of two rows, "Total value of the fund" with `totalValue` and the currency code, and "The date the fund started" with `startDate`. |
| R36 | **Section 3, "What are the risks of investing?"** "Risk indicator for {fund}", then the risk scale of R39 with the category filled in: the stated one when there is one, else the one worked out, else no box filled and "Not available" under the scale. Then, each printed as written: "The risk indicator is rated from 1 (low) to 7 (high). The rating reflects how much the value of the fund's assets goes up and down. A higher risk generally means higher potential returns over time, but more ups and downs along the way."; "To help you clarify your own attitude to risk, you can seek financial advice or work out your risk profile at {riskProfileUrl}.", with "Not stated" for a missing address; "Note that even the lowest category does not mean a risk-free investment, and there are other risks that are not captured by this rating."; "This risk indicator is not a guarantee of a fund's future performance. The risk indicator is based on the returns data for {period}. While risk indicators are usually relatively stable, they do shift from time to time. The risk indicator will continue to be updated in future fund updates."; "See the product disclosure statement (PDS) for more information about the risks associated with investing in this fund." `{period}` is "the 5 years to {E}" on the basis `FundReturns`, and "the {weeks} weeks to {E}" on `FundReturnsShort`. With a stated category, or with none, the sentence that names the returns data is left out and the note of R29 stands for it. |
| R37 | **Section 4, "How has the fund performed?"** A table with the columns "Average over past 5 years", left out when `fiveYears` is `null`, and "Past year", and three rows: "Annual return (after deductions for charges and tax)", the returns after tax; "Annual return (after deductions for charges but before tax)", the returns before tax; "Market index annual return (reflects no deduction for charges and tax)", with "Not available". A fund return is printed with two decimals and a percent sign, "3.18%", and a return below 0 with a minus. A `pastYear` of `null` prints "Not applicable" in both rows of the fund. A return after tax with no figure prints "Not worked out". Under the table: "No market index is shown. See the notes." Then, when `yearlyReturns` is not empty, the subheading "Annual return graph" and the bar graph of R39, and under it: "This shows the return after fund charges and tax for each year ending 31 March since the fund started. The last bar shows the average annual return since the fund started, up to {E}.", or with 10 complete years, "… for each of the last 10 years ending 31 March. The last bar shows the average annual return for the last 10 years, up to {E}."; "Important: This does not tell you how the fund will perform in the future."; and, when the returns are after tax, "Returns in this update are after tax at the highest prescribed investor rate (PIR) of tax for an individual New Zealand resident. Your tax may be lower." When `sinceStart` is not annualised the words "average annual return" are "return". When the return after tax has no figure, the bars are of the returns before tax and the first sentence says "after fund charges and before tax". With no complete year: "{fund} has not existed for a whole year to 31 March. No annual return graph is shown." |
| R38 | **Sections 5 to 10.** **"What fees are investors charged?"**: "Investors in {fund} are charged fund charges. In the year to {Y} these were:", or for an estimate "From {from} to {E} these were, as a rate for a year:"; a table "% of net asset value" with the rows "Total fund charges", "Which are made up of:", "Total management and administration charges", "Including:", "Manager's basic fee", "Other management and administration charges", "Total performance-based fees", and then "Other charges" with "None"; a percentage that is `null` prints "Not available". Under it: "Investors are not charged individual action fees for specific actions or decisions, such as applying for or redeeming units."; "{fund} charges no performance-based fees." **"Example of how this applies to an investor"**: "Small differences in fees and charges can have a big impact on your investment over the long term."; then "An investor had {amount} in the fund at the start of the year and did not make any further contributions. At the end of the year, the investor received a return after fund charges were deducted of {returnAfterCharges} (that is {returnPercent} of the initial {amount}). The investor also paid {otherCharges} in other charges. This gives the investor a total return after tax of {returnAfterTax} for the year." A figure below 0 turns "received a return" into "incurred a loss" and "total return" into "total loss", each with the figure above 0. For a period that is not the past year, "at the start of the year", "At the end of the year" and "for the year" are "on {from − 1}", "On {E}" and "for that period". With no return after tax the last sentence is "No return after tax is worked out. See the notes." **"What does the fund invest in?"**: "This shows the types of assets that the fund invests in."; "Actual investment mix", with the pie of R39 and a table of each category with its percentage; "Target investment mix", a table of each row of `targetMix` that has a percentage above 0, with that percentage and no range (R24), or "Not stated"; "Top 10 investments", a table of `topAssets` with the columns "Name", "Type", "Country" and "Percentage of net asset value", a `null` country as "Not stated" and cash with a dash, and under it "The top {n} investments make up {totalPercent} of the net asset value of the fund."; then the `currencyHedging` text, when there is one. The words of a category are those of [portfolio-purpose.md](portfolio-purpose.md) R4, with "Unknown" and, for a type, "Interest in a diversified fund". **"Key personnel"**: a table of the people of R6 who are in their position on `E`, with "Name", "Current position", "Time in current position" and "Previous or other position" with its time, marked "(current)" for another position held now; or "Not stated". **"Further information"**: "You can also obtain this information, the PDS for {schemeName}, and some additional information from the offer register at {offerRegisterUrl}.", with "Not stated" for a missing text. **"Notes"**: the sentences of R29, then the firm's `notes`. The document prints no unit holder, no Account, no unit price of a day and no statement that it is the fund update an Act asks for, other than the one sentence of R35 that the firm turns on. |
| R39 | **Three drawings.** Each is drawn by the one chart builder of reports, `ReportChart`, with the measures and the colours of [performance-report.md](performance-report.md) R29 to R31, and each has its figures in a table or a sentence of the same section. **The risk scale** (`ReportChart.RiskScale`): seven boxes in a row, numbered 1 to 7 from left to right. The box of the fund's category is filled with the text colour and its number is in the ground colour; the others have a border and no fill. No colour tells one category from another. Above the row, at the left "Potentially lower returns" and at the right "Potentially higher returns", each with an arrow; under it, "Lower risk" and "Higher risk" in the same way. **The annual return graph** (`ReportChart.Bars`, as it is): one slot per entry of `yearlyReturns`, oldest at the left, labelled with the year, "2028", and a last slot for `sinceStart` or `lastTenYears`, labelled "Average annual return", or "Average" when more than four slots leave no room for the long label, or "Return since start" when it is not annualised. The value of a bar is written at its end with a sign and two decimals, by the rule of performance-report R34. One series: no bar of an index. **The pie** (`ReportChart.Pie`, new): one slice per entry of `actualMix.categories` with a `percent` above 0, in their order, clockwise from the top, drawn from the values, with a gap of 1 point in the ground colour between two slices. The slices are filled in turn with the light values of `chart-1` and `chart-ref`, and the last of an odd number with `chart-3`, so that no two neighbours share a fill; a slice is told from another by its label and not by its colour. Each slice has a label outside it on a short line: the words of the category and its percentage with two decimals. A category with a value below 0 has no slice and is in the table only. With one category the pie is a full circle in `chart-1`; `chart-3` is for an odd number of three or more. |

### 4.6 A released fund update

| ID | Rule |
| --- | --- |
| R40 | **Release** (roadmap Q19). `POST /managed-funds/{id}/fund-updates/{quarterEnd}/release` (`managed-funds.manage`) with `executionId` → 204. The execution must be one of the Fund Update, of the caller's Tenant, with the status `Succeeded` and the snapshot of this fund and this quarter end: else 400 `errors.ExecutionId`, `The execution is not a finished Fund Update of this fund and quarter.` `{quarterEnd}` that is no quarter end of the fund (R16) → 404. The platform stores a **release**: the fund, the quarter end, the execution, the person with the name as it is then, and the time. A fund and a quarter end have at most one **current** release. A release of another execution for a quarter that has a current one replaces it: the earlier release is kept, with the time it was replaced, and the new one is current. A release of the execution that is current → 204 and nothing written. A Closed fund is served. No `rowVersion` and no `Idempotency-Key`. It is how the firm says "this document is the fund update of the quarter": the platform makes as many executions as a person asks for, and shows one of them to others. The release sends nothing and tells nobody. |
| R41 | **Withdraw.** `POST /managed-funds/{id}/fund-updates/{quarterEnd}/withdraw` (`managed-funds.manage`) with `reason` (trimmed, 1 to 500 characters) → 204: the current release is kept, with the reason, the person and the time, and the quarter has no current release until the next one. No current release → 400 under the empty `errors` key, `No fund update of this quarter is released.` A release is never changed otherwise and never deleted. The PDF of a released execution is kept as every result file is: the platform purges none ([reports.md](reports.md) §6.3). |
| R42 | **What others read.** `GET /dealing-funds/{managedFundId}/fund-updates` (`dealing-instructions.read`) → list envelope of the current releases of the fund, the latest quarter end first: `{ quarterEnd, releasedAt }`. The fund must be of the caller's Tenant and have a unit, Open or Closed: else 404. A fund with none released → an empty page. It is read by a TenantAdmin, an Adviser, a ComplianceOfficer and a Customer of the Tenant alike, with no scope of Accounts: the document is about a product of the firm. It gives no figure, no execution id and no person. The list item of `GET /dealing-funds` ([fund-dealing.md](fund-dealing.md) R43) gains `latestFundUpdate`, the `quarterEnd` of the latest current release or `null`. |
| R43 | **The download.** `GET /dealing-funds/{managedFundId}/fund-updates/{quarterEnd}/download` (`dealing-instructions.read`) → 200 `application/pdf`, the result file of the execution of the current release, with `Content-Disposition: attachment` and the file name `fund-update-{symbol}-{quarterEnd}.pdf`, the symbol cleaned of every character that is no letter and no digit. No current release for that quarter end, or a quarter end that is none → 404. It is the one way a result file of a Tenant-scoped report reaches a caller who does not hold `reports.tenant.read`, and it reaches the file of a released execution only. `GET /reports/executions/{id}/download` is as it was. |

### 4.7 Reads

| ID | Rule |
| --- | --- |
| R44 | **The returns of a fund.** `GET /managed-funds/{id}/returns?from=&to=` (`managed-funds.read`) → the item of §8.1: `{ managedFundId, currency, status, from, to, dayCount, firstPriceDay, dealtThrough, opening, closing, beforeTax, afterTax, pricingErrors }`. Both parameters are optional (R9). `status` is `NoPrice`, with no figure, for a fund with no unit or no first price day yet, and for a read with no `to` of a fund that is not dealt through a day after its first price day yet; it is `Ok` otherwise. `opening` and `closing` are `{ date, price }`: the day and the price that `P(o)` and `P(to)` read. `beforeTax` is `{ returnPercent, annualisedPercent }`; `afterTax` is `{ status, returnPercent, annualisedPercent, taxFrom, incompleteDays, unitsAtEnd, accruedTax }`, with `unitsAtEnd` the `h` of R12 and `accruedTax` its `accrued`, each with 12 decimals. Not a date → 400 `errors.From` / `errors.To`; `from` after `to` → 400 `errors.From`; `to` after `dealtThrough` → 400 `errors.To`, `A return can be read only up to the last day the fund is dealt for.`; `to` on or before the first price day → 400 `errors.To`; more than 3,660 days → 400 `errors.From`, as an account's performance ([account-performance.md](account-performance.md) R3). |
| R45 | **The quarter ends, and the figures of one.** `GET /managed-funds/{id}/fund-updates` (`managed-funds.read`) → list envelope of the quarter ends of R16, by the start day of the fund while it has no first price day, the latest first: `{ quarterEnd, ready, notReady, release }`, with `notReady` `null` or one of `NoPrice`, `NotDealt`, `NotAttributed`, and `release` `null` or the current release as `{ id, executionId, releasedBy, releasedAt }`. `GET …/{quarterEnd}` → the item of §8.1: `managedFundId`, `name`, `symbol`, `currency`, `quarterEnd`, `ready`, `notReady`, the parts of R18 to R29 (`fund`, `returns`, `yearlyReturns`, `sinceStart` or `lastTenYears`, `fundCharges`, `example`, `actualMix`, `targetMix`, `topAssets`, `riskIndicator`, `marketIndex`, `pricingErrors`, `notes`, `missing`), `settings` as R46 gives them, and `releases`, every release of the quarter end, the newest first: `{ id, executionId, current, releasedBy, releasedAt, replacedAt, withdrawn }`, with `withdrawn` `null` or `{ reason, by, at }` and a person as `{ id, name }`. Not a date → 400 `errors.QuarterEnd`; a day that is no quarter end of the fund, or one after today → 404; a quarter end that is not ready → 200 with `ready` `false`, its `notReady` reason, `settings`, `releases`, and every part of R18 to R29 `null`. A fund with no unit → an empty page, and 404 for every item. |
| R46 | **The settings and the target mixes.** `GET /managed-funds/{id}/fund-update-settings` → `{ schemeName, description, riskProfileUrl, offerRegisterUrl, currencyHedging, notes, keyPersonnel, statedRiskCategory, preparedUnderActStated, updatedBy, updatedAt, rowVersion }`; a fund with no record → 200 with the empty record of R4 and `rowVersion` `null`. `GET /managed-funds/{id}/target-investment-mixes` → list envelope of every row, the first row first, then by `effectiveFrom`: `{ id, effectiveFrom, rows, state, rowVersion }`, with `state` `InEffect` or `Pending`; `GET …/{mixId}` → the item. The item of a managed fund ([managed-funds.md](managed-funds.md) R8) gains `targetInvestmentMix`, the rows of today or `null`, and `latestFundUpdate`, as in R42. Each row gives `min` and `max`, both `null` for a row with no range ([fund-limits.md](fund-limits.md) R5; accepted 2026-12-29, landed 2026-12-29). |
| R47 | **A read only.** R42 to R46 write nothing, take no lock and take no `Idempotency-Key`. Whoever may read a record sees every field of it. |

### 4.8 For later items, and what stays

| ID | Rule |
| --- | --- |
| R48 | **What later items rely on, and add.** MF12 checks a fund against the limits of its investment policy: it adds a range to each row of a target investment mix, reads the actual mix of R23 for each day, and decides what a break is. A portal spec of this item adds the pages: the returns of a fund, the settings and the target mix, the quarter ends with their figures, the form of the report, the release, what an Adviser and a Customer read, and settings, a target mix and a released update on the seeded fund. A benchmark of a fund ([future-plans.md](../future-plans.md) §16) fills `marketIndex`, the third row of the table, the bars of an index and the missing weeks of a young fund's risk indicator. Candidate MF14, a fund that pays income out, changes R10: a return then reinvests what was paid. A later code of a note, basis of a risk indicator or reason of a quarter end that is not ready changes no record that is stored. MF12 is answered: the range is on the row, the mix of each day is that of R23 by the same function, and a breach stops nothing ([fund-limits.md](fund-limits.md) R5, R10, R14; accepted 2026-12-29, landed 2026-12-29). The pages are answered for the Adviser Portal by [adviser-portal-fund-update.md](../adviser-portal/adviser-portal-fund-update.md) (accepted and landed 2027-01-01). The seeded fund is answered, and gives less than this rule names: settings, a target mix with ranges and one Fund Update asked for, which a person releases; the seed releases none ([rich-seed-fund-tax.md](rich-seed-fund-tax.md) R11, R17, R21; accepted and landed 2027-01-02). |
| R49 | **Nothing else changes.** A unit price, a fund valuation, a fund charge accrual, a fund attribution, a fund tax quarter and a tax line are as they were, and so is every figure that MF1 to MF10 give. No tax is worked out for an Account, no unit is cancelled or issued, nothing is posted to the ledger and no line of a fund valuation is added. The performance of an account and of a Customer is as it was: a holding of units is in it at the price row of the unit ([fund-units.md](fund-units.md) R49), and the return of the fund is no part of it. The asset categories of an Instrument are written and read as before, and the unit Instrument of a fund is still categorised by hand ([portfolio-purpose.md](portfolio-purpose.md) R5). `GET /dealing-funds` answers as before, with one field more. A fund with no unit, a Tenant with no fund and a Customer who holds no unit see no route answer differently, except the new fields that are `null`. Period close gets no new bound. The simulator does not change. |

Policies: none new. The reads under `/managed-funds` take `managed-funds.read`; the writes of the settings, of a target mix and of a release `managed-funds.manage`; the two routes under `/dealing-funds` `dealing-instructions.read`; the report the policies of its scope.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `FundPriceSeries` | value (new, `src/Domain/ManagedFunds`) | The `Published` unit prices of a fund by day. `PriceOf(day)` gives `P(d)` with the day it is of; `FirstPriceDay` (R3, R9) |
| `FundReturn` | value (new) | `Of(...)` gives the figures of R9 to R14 from the prices, the attributions, the applied quarters, the pricing errors, the tax settings and `attributedThrough`, each as the few figures of a row that it reads and not as an entity. `ModelUnitHolder` holds the walk of R12: the units, the stretches, the credits carried and the tax accrued. No I/O, no store |
| `PrescribedInvestorRates` | static (MF9; changed) | `Top`, 28, new beside `Default`, which has the same value for another reason: the rate of the model unit holder (R3) |
| `FundChargesOfYear` | value (new) | `Of(startDate, quarterEnd, valuations, accruals)` gives the period, the average net asset value, the sums and the percentages of R21 |
| `FundAssetMix` | value (new) | `Of(assets)` gives the parts of R23 from `FundAssetsOfDay`, the cash and the holdings of the fund accounts on a day with their Instruments; `FundAssetCategory` is the nine asset categories and `Unknown` |
| `FundTopAssets` | value (new) | `Of(assets, netAssetValue)` gives the list of R25; `FundAssetType` adds `DiversifiedFund` |
| `RiskIndicator` | value (new) | `Of(prices, quarterEnd)` gives the weekly points, the standard deviation, the category and the basis of R26; `Bands` is the table of the seven categories; `CategoryOf(σ)` |
| `FundUpdateQuarter` | static (new) | `IsQuarterEnd(day)`, `QuarterEndsOf(firstDay, today)`, and `Readiness(fund, quarterEnd)` with `NoPrice`, `NotDealt`, `NotAttributed` (R16) |
| `FundUpdateFigures` | value (new) | `Of(...)` puts R18 to R29 together: the returns of the table, of each year and since the start, the example, the notes and what is missing. It calls `FundReturn.Of` for every return |
| `FundUpdateSettings` | aggregate (new) | The fields of R4 with `KeyPersonnel`, at most 5. `Write(...)` replaces every field and keeps the person and the time. `FundKeyPerson.MonthsInPosition(quarterEnd)` (R6) |
| `FundTargetInvestmentMix` | aggregate (new) | `EffectiveFrom?`, `Rows`. `First(rows)`, `From(effectiveFrom, rows, today)`; `Change` and `EnsurePending` refuse a row in effect (R7, R8). `On(rows, day)` is the mix of a day |
| `FundUpdateRelease` | entity (new) | `ManagedFundId`, `QuarterEnd`, `ReportExecutionId`, `ReleasedByUserId`, `ReleasedByName`, `ReleasedAt`, `ReplacedAt?`, `WithdrawnReason?`, `WithdrawnByUserId?`, `WithdrawnByName?`, `WithdrawnAt?`. `Of(...)`, `Replace(now)`, `Withdraw(reason, by, now)`; `IsCurrent` (R40, R41) |

Invariants:

- A fund return before tax is the ratio of two published prices, and reads no other figure (R10).
- The units of the model unit holder change only at the end of the applied day of a quarter that is applied on or before `to` (R12).
- The percentages of a target investment mix add up to 100, and a row in effect is never changed (R7, R8).
- The parts of the actual mix of one holding add up to its folded value (R23).
- A fund and a quarter end have at most one release that is neither replaced nor withdrawn (R40).
- A release is never deleted, and its execution never changes (R41).

Domain events: none.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `FundUpdateSettings` | add: `Id`, `TenantId`, `ManagedFundId`, `SchemeName nvarchar(200) NULL`, `Description nvarchar(1000) NULL`, `RiskProfileUrl nvarchar(300) NULL`, `OfferRegisterUrl nvarchar(300) NULL`, `CurrencyHedging nvarchar(500) NULL`, `Notes nvarchar(2000) NULL`, `StatedRiskCategory tinyint NULL`, `StatedRiskBasis nvarchar(1000) NULL`, `PreparedUnderActStated bit`, `UpdatedByUserId`, `UpdatedByName nvarchar(200)`, `UpdatedAt`, `RowVersion` | PK `Id`. UQ `(TenantId, Id)`. UQ `(ManagedFundId)`. FK `(TenantId, ManagedFundId)` → `ManagedFunds`, `(TenantId, UpdatedByUserId)` → `Users`. CHECK `StatedRiskCategory` from 1 to 7; the category and its basis are set together |
| `FundKeyPersonnel` | add: `Id`, `TenantId`, `FundUpdateSettingsId`, `Position int`, `Name nvarchar(200)`, `Title nvarchar(200)`, `PositionSince date`, `OtherTitle nvarchar(200) NULL`, `OtherOrganisation nvarchar(200) NULL`, `OtherMonths int NULL`, `OtherIsCurrent bit NULL` | PK `Id`. FK `(TenantId, FundUpdateSettingsId)` → `FundUpdateSettings`. UQ `(FundUpdateSettingsId, Position)`. CHECK `Position` from 1 to 5; the four columns of the other position are set together; `OtherMonths` from 0 to 1,200 |
| `FundTargetInvestmentMixes` | add: `Id`, `PublicId`, `TenantId`, `ManagedFundId`, `EffectiveFrom date NULL`, `CreatedByUserId`, `CreatedAt`, `RowVersion` | PK `Id`. UQ `PublicId`. UQ `(TenantId, Id)`. FK `(TenantId, ManagedFundId)` → `ManagedFunds`. UQ `(ManagedFundId, EffectiveFrom)`; a filtered unique index on `(ManagedFundId)` where `EffectiveFrom IS NULL`: one first row |
| `FundTargetInvestmentMixRows` | add: `Id`, `TenantId`, `FundTargetInvestmentMixId`, `Category tinyint`, `PercentValue tinyint` | PK `Id`. FK `(TenantId, FundTargetInvestmentMixId)` → `FundTargetInvestmentMixes`. UQ `(FundTargetInvestmentMixId, Category)`. CHECK `Category` is one of the nine; `PercentValue` from 1 to 100. `MinPercent` and `MaxPercent` are added, and a `PercentValue` of 0 is allowed with a range ([fund-limits.md](fund-limits.md) §6; accepted 2026-12-29, landed 2026-12-29) |
| `FundUpdateReleases` | add: `Id`, `PublicId`, `TenantId`, `ManagedFundId`, `QuarterEnd date`, `ReportExecutionId`, `ReleasedByUserId`, `ReleasedByName nvarchar(200)`, `ReleasedAt`, `ReplacedAt NULL`, `WithdrawnReason nvarchar(500) NULL`, `WithdrawnByUserId NULL`, `WithdrawnByName nvarchar(200) NULL`, `WithdrawnAt NULL` | PK `Id`. UQ `PublicId`. UQ `(TenantId, Id)`. FK `(TenantId, ManagedFundId)` → `ManagedFunds`, `(TenantId, ReportExecutionId)` → `ReportExecutions`, `(TenantId, ReleasedByUserId)` and `(TenantId, WithdrawnByUserId)` → `Users`. A filtered unique index on `(ManagedFundId, QuarterEnd)` where `ReplacedAt IS NULL AND WithdrawnAt IS NULL`: one current release. CHECK `QuarterEnd` is a quarter end; the four columns of a withdrawal are set together; not both replaced and withdrawn |
| `Reports` | insert one row | The catalog row of R31, with its PublicId |

Script: `database/schema/0113_fund_update.sql`, or the next free number when it is built. It grants no report: the demo firm is granted the reports of `DemoCatalog.ReportCodes`, and `fund-update` joins that list (§9.1). Every FK is RESTRICT, as every tenant key is; the rows of a mix are deleted with it by the write that deletes it. No table holds a return, a figure or a risk indicator. The sum of the percentages of a target mix is held by the Domain and by a test, not by a CHECK, as the asset categories of an Instrument are.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `WriteFundUpdateSettings` (new) | none | R1, R4 to R6 |
| Query | `GetFundUpdateSettings` (new) | item | R46 |
| Command | `AddFundTargetInvestmentMix`, `ChangeFundTargetInvestmentMix`, `DeleteFundTargetInvestmentMix` (new) | `{ id }`, none | R1, R7, R8 |
| Query | `GetFundTargetInvestmentMixes`, `GetFundTargetInvestmentMixById` (new) | list envelope, item | R46 |
| Service | `FundReturnReader` (new): the prices, the attributions, the applied quarters and the pricing errors of a period, read once | the inputs of `FundReturn.Of` | R9 to R15 |
| Query | `GetFundReturn` (new) | item | R1, R44 |
| Service | `FundUpdateFiguresReader` (new): everything R17 names, read in one database transaction | `FundUpdateFigures` | R16 to R29 |
| Query | `GetFundUpdateQuarters`, `GetFundUpdateFigures` (new) | list envelope, item | R1, R45 |
| Service | `FundUpdateReportRequests` (new): the request side of the report | — | R31, R32 |
| Service | `FundUpdateReport`, `FundUpdatePdf`, `FundUpdateReportGenerator` (new) | the PDF | R33 to R39 |
| Service | `ReportChart.Pie`, `ReportChart.RiskScale` (new members of an existing class) | an SVG document | R39 |
| Command | `ReleaseFundUpdate`, `WithdrawFundUpdate` (new) | none | R1, R40, R41 |
| Query | `GetReleasedFundUpdates`, `DownloadReleasedFundUpdate` (new) | list envelope, the file | R1, R42, R43 |
| Query | `GetDealingFunds`, `GetManagedFunds`, `GetManagedFundById` (existing) | the new fields | R42, R46 |

Folders: `src/Application/ManagedFunds/Updates/`, `src/Application/Reports/FundUpdate/` and `src/Application/Reports/Charts/`.

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/managed-funds/{id}/fund-update-settings` | `managed-funds.read` | 200 item | 401 / 403 / 404 |
| PUT | `/managed-funds/{id}/fund-update-settings` | `managed-funds.manage` | 204 | 400 / 401 / 403 / 404 / 409 |
| GET | `/managed-funds/{id}/target-investment-mixes`, `…/{mixId}` | `managed-funds.read` | 200 envelope, item | 400 / 401 / 403 / 404 |
| POST | `/managed-funds/{id}/target-investment-mixes` | `managed-funds.manage` | 201 `{ id }` | 400 / 401 / 403 / 404 |
| PUT, DELETE | `/managed-funds/{id}/target-investment-mixes/{mixId}` | `managed-funds.manage` | 204 | 400 / 401 / 403 / 404 / 409 |
| GET | `/managed-funds/{id}/returns` | `managed-funds.read` | 200 item | 400 / 401 / 403 / 404 |
| GET | `/managed-funds/{id}/fund-updates`, `…/{quarterEnd}` | `managed-funds.read` | 200 envelope, item | 400 / 401 / 403 / 404 |
| POST | `/managed-funds/{id}/fund-updates/{quarterEnd}/release` | `managed-funds.manage` | 204 | 400 / 401 / 403 / 404 |
| POST | `/managed-funds/{id}/fund-updates/{quarterEnd}/withdraw` | `managed-funds.manage` | 204 | 400 / 401 / 403 / 404 |
| GET | `/dealing-funds/{managedFundId}/fund-updates` | `dealing-instructions.read` | 200 envelope | 400 / 401 / 403 / 404 |
| GET | `/dealing-funds/{managedFundId}/fund-updates/{quarterEnd}/download` | `dealing-instructions.read` | 200 `application/pdf` | 400 / 401 / 403 / 404 |
| POST | `/reports/request` (existing) | `reports.tenant.create` | 202 `{ id }` | 400 / 401 / 403 / 404 |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20 max 100.

No BFF allow-list changes: the new routes are under prefixes that are proxied today, `/managed-funds` and `/reports` on the Adviser Portal BFF, and `/dealing-funds`, for `GET` only, on both ([adviser-portal-fund-dealing.md](../adviser-portal/adviser-portal-fund-dealing.md); [customer-portal-fund-units.md](../customer-portal/customer-portal-fund-units.md) S1). The pages that call them in the Adviser Portal are those of [adviser-portal-fund-update.md](../adviser-portal/adviser-portal-fund-update.md) (accepted and landed 2027-01-01).

### 8.1 Bodies

Write the settings:

```json
{
  "schemeName": "Demo Wealth Investment Funds",
  "description": "The North Balanced Fund invests in a mix of shares, listed property and cash. It aims for growth over five years or more, with a medium to high level of volatility.",
  "riskProfileUrl": "https://demowealth.example.test/risk-profile",
  "offerRegisterUrl": "https://disclose-register.example.test/offers/NBF",
  "currencyHedging": null,
  "notes": null,
  "keyPersonnel": [
    {
      "name": "Rua Example",
      "position": "Chief investment officer",
      "positionSince": "2026-10-01",
      "otherPosition": { "title": "Portfolio manager", "organisation": "Sample Asset Management Limited", "months": 52, "current": false }
    },
    { "name": "Kit Example", "position": "Senior investment analyst", "positionSince": "2027-02-01", "otherPosition": null }
  ],
  "statedRiskCategory": null,
  "preparedUnderActStated": false,
  "rowVersion": "<base64>"
}
```

Add a target investment mix, the first row of a fund:

```json
{
  "rows": [
    { "category": "CashAndCashEquivalents", "percent": 10 },
    { "category": "InternationalFixedInterest", "percent": 5 },
    { "category": "AustralasianEquities", "percent": 45 },
    { "category": "InternationalEquities", "percent": 30 },
    { "category": "ListedProperty", "percent": 10 }
  ]
}
```

A later row adds `"effectiveFrom": "2028-07-01"`.

The return of a fund, `GET /managed-funds/{id}/returns?from=2027-04-01&to=2028-03-31` (§1.1):

```json
{
  "managedFundId": "8d2f6a10-3b4c-4d5e-9f60-718293a4b5c6",
  "currency": "NZD",
  "status": "Ok",
  "from": "2027-04-01",
  "to": "2028-03-31",
  "dayCount": 366,
  "firstPriceDay": "2027-02-01",
  "dealtThrough": "2028-03-31",
  "opening": { "date": "2027-03-31", "price": 1.0150 },
  "closing": { "date": "2028-03-31", "price": 1.0485 },
  "beforeTax": { "returnPercent": 3.3005, "annualisedPercent": null },
  "afterTax": {
    "status": "Ok",
    "returnPercent": 3.1790,
    "annualisedPercent": null,
    "taxFrom": "2027-12-29",
    "incompleteDays": 0,
    "unitsAtEnd": 0.999586372361,
    "accruedTax": 0.000799680680
  },
  "pricingErrors": []
}
```

The figures of a quarter, `GET /managed-funds/{id}/fund-updates/2028-03-31` (§1.1), without its `settings`:

```json
{
  "managedFundId": "8d2f6a10-3b4c-4d5e-9f60-718293a4b5c6",
  "name": "North Balanced Fund",
  "symbol": "NBF",
  "currency": "NZD",
  "quarterEnd": "2028-03-31",
  "ready": true,
  "notReady": null,
  "fund": {
    "netAssetValue": 838687.04,
    "totalValue": 838687,
    "valuationComplete": true,
    "startDate": "2027-02-01",
    "firstPriceDay": "2027-02-01"
  },
  "returns": {
    "afterTaxStatus": "Ok",
    "taxFrom": "2027-12-29",
    "pastYear": { "from": "2027-04-01", "to": "2028-03-31", "afterTaxPercent": 3.18, "beforeTaxPercent": 3.30 },
    "fiveYears": null
  },
  "yearlyReturns": [ { "yearEnd": "2028-03-31", "afterTaxPercent": 3.18, "beforeTaxPercent": 3.30 } ],
  "sinceStart": { "firstPriceDay": "2027-02-01", "dayCount": 424, "annualised": true, "afterTaxPercent": 4.06, "beforeTaxPercent": 4.16 },
  "lastTenYears": null,
  "fundCharges": {
    "from": "2027-04-01",
    "to": "2028-03-31",
    "days": 366,
    "estimate": false,
    "complete": true,
    "averageNetAssetValue": 980000.00,
    "managementFee": 9842.17260274,
    "expenses": 7351.00000000,
    "totalPercent": 1.75,
    "managementAndAdministrationPercent": 1.75,
    "managersBasicFeePercent": 1.00,
    "otherManagementAndAdministrationPercent": 0.75,
    "performanceBasedFeesPercent": 0.00
  },
  "example": {
    "amount": 10000.00,
    "from": "2027-04-01",
    "to": "2028-03-31",
    "returnAfterCharges": 330.05,
    "returnPercent": 3.30,
    "otherCharges": 0.00,
    "returnAfterTax": 317.90
  },
  "actualMix": {
    "total": 840102.36,
    "complete": true,
    "categories": [
      { "category": "CashAndCashEquivalents", "value": 116440.00, "percent": 13.86 },
      { "category": "InternationalFixedInterest", "value": 26560.00, "percent": 3.16 },
      { "category": "AustralasianEquities", "value": 396000.00, "percent": 47.14 },
      { "category": "InternationalEquities", "value": 199200.00, "percent": 23.71 },
      { "category": "ListedProperty", "value": 84000.00, "percent": 10.00 },
      { "category": "Other", "value": 1302.36, "percent": 0.16 },
      { "category": "Unknown", "value": 16600.00, "percent": 1.98 }
    ]
  },
  "targetMix": {
    "id": "5a1c9e3b-7d24-4f60-8b1a-2c3d4e5f6a7b",
    "effectiveFrom": null,
    "rows": [
      { "category": "CashAndCashEquivalents", "percent": 10 },
      { "category": "InternationalFixedInterest", "percent": 5 },
      { "category": "AustralasianEquities", "percent": 45 },
      { "category": "InternationalEquities", "percent": 30 },
      { "category": "ListedProperty", "percent": 10 }
    ]
  },
  "topAssets": {
    "totalPercent": 100.01,
    "items": [
      { "name": "Koru Holdings", "symbol": "KORU", "instrumentId": "…", "country": "NZ", "type": "AustralasianEquities", "value": 396000.00, "percentOfNetAssetValue": 47.22 },
      { "name": "Acme Corporation", "symbol": "ACME.SIM", "instrumentId": "…", "country": "US", "type": "InternationalEquities", "value": 159360.00, "percentOfNetAssetValue": 19.00 },
      { "name": "Cash (NZD)", "symbol": null, "instrumentId": null, "country": null, "type": "CashAndCashEquivalents", "value": 109800.00, "percentOfNetAssetValue": 13.09 }
    ]
  },
  "riskIndicator": {
    "category": 4,
    "annualisedStandardDeviationPercent": 6.84,
    "weeks": 60,
    "from": "2027-02-05",
    "to": "2028-03-31",
    "basis": "FundReturnsShort",
    "stated": null
  },
  "marketIndex": null,
  "pricingErrors": [],
  "notes": [ "ReturnsFromUnitPrices", "NoMarketIndex", "TaxFrom", "ChargesOfUnderlyingFunds", "RiskShortHistory", "MixUnknown", "MixOther", "Country" ],
  "missing": [],
  "releases": [
    { "id": "…", "executionId": "…", "current": true, "releasedBy": { "id": "…", "name": "Alex Admin" }, "releasedAt": "2028-04-03T02:40:00Z", "replacedAt": null, "withdrawn": null }
  ]
}
```

`topAssets.items` has seven entries; three are shown.

Release: `{ "executionId": "…" }`. Withdraw: `{ "reason": "The description named the wrong objective." }`.

A released fund update as others read it: `{ "quarterEnd": "2028-03-31", "releasedAt": "2028-04-03T02:40:00Z" }`.

### 8.2 Errors

One problem code is added: `target_investment_mix_in_effect` (409). `stale_row_version` and `disabled` are used as they are. Every other refusal is ordinary validation (400 with `errors`).

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| An Adviser or a Customer on a route under `/managed-funds`; a ComplianceOfficer or a SystemAdmin on a write there; a SystemAdmin under `/dealing-funds`; anyone but a TenantAdmin on a request of the report | 403 |
| A fund of another Tenant or unknown; a target mix of another fund; a day that is no quarter end of the fund, or one that has not come; a download with no current release; under `/dealing-funds`, a fund with no unit | 404 |
| A field of the settings outside its shape; more than 5 key personnel | 400 `errors` at the field |
| Rows of a target mix that do not add up to 100; an `effectiveFrom` that is missing, not after today, a repeat, or given for a first row | 400 `errors.Rows`, `errors.EffectiveFrom` |
| A change or a delete of a target mix in effect | 409 `target_investment_mix_in_effect` |
| A stale `rowVersion` on the settings or on a target mix | 409 `stale_row_version` |
| A return with `to` after `dealtThrough` or on or before the first price day, or of more than 3,660 days | 400 `errors.To`, `errors.From` |
| A request of the report for a day that is no quarter end, for a quarter that has not ended, or for one that is not ready | 400 `errors.quarterEnd` |
| A release of an execution that is not a finished Fund Update of the fund and the quarter | 400 `errors.ExecutionId` |
| A withdrawal with no current release; a write for a Closed fund | 400 under the empty `errors` key |

Cross-tenant or wrong-collection id → **404**, not 403.

---

## 9. UI

The pages of the Adviser Portal are [adviser-portal-fund-update.md](../adviser-portal/adviser-portal-fund-update.md) (accepted and landed 2027-01-01). The returns of a fund are a tab of its fund updates page there, and not a part of its own page. What a Customer reads is [customer-portal-fund-tax.md](../customer-portal/customer-portal-fund-tax.md) (accepted and landed 2027-01-02). What a SystemAdmin reads, the quarter end of the latest release and no download, is [back-office-fund-tax.md](../backoffice/back-office-fund-tax.md) (accepted and landed 2027-01-02). What follows is what this slice did.

None in this slice. The pages are a portal spec of this item (roadmap §9): the returns of a fund on its page, the settings and the target mix, the quarter ends with their figures and what is missing, the form of the report with its fund and its quarter, the release with its history, and the released fund updates as an Adviser and a Customer read them beside a holding of units. The routes of this slice are called from Scalar and from tests.

Pages that exist show what they already show. The Reports page of the Adviser Portal lists the Fund Update when it is granted, with "parameters not available in this version" and no form ([adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md)). The page of a fund ignores `targetInvestmentMix` and `latestFundUpdate`, and the pages that read `GET /dealing-funds` ignore `latestFundUpdate`.

### 9.1 Seeds and hosting

- No change to `webapi --seed-demo`, `TestSeed`, the Development smoke seed or the rich seed, except the catalog row, which the script inserts, and its grant to the demo firm, by `DemoCatalog.ReportCodes`. The seeded fund has prices and no tax settings, so its figures can be read and its return after tax is `NoTaxSettings`; it has no settings, no target mix and no release. [rich-seed-fund-tax.md](rich-seed-fund-tax.md) gives it the first two and a return after tax, and no release (accepted and landed 2027-01-02).
- The script of §6 runs with the schema applicator on the next start of `webapi` or `worker`.
- No setting of a host, no AppHost resource, no secret, no job and no queue. The queue `reports` generates the document.
- The simulator does not change.

---

## 10. Tests

What is tested, and where, is in §13. The feature partition is `ManagedFunds`. The change touches the report pipeline and the chart builder, so the partition `Reports` runs with it. The simulator and the portals do not change.

The example of §1.1 is in the future. The Domain tests hold its figures as they stand, and so do the unit tests of the PDF. The functional tests replay it on `FundUpdateWorld`, 28 years early, from 1999-02-01 to 2000-03-31: days with the same weekdays and the same 29 February. The unit prices, the fund valuations, the accrual rows, the fund attributions and an applied quarter are stored with the figures of §1.1: no route writes them for a past day, and they are given, not worked out again.

---

## 11. Locked in this spec

No new ADR. A fund return and the figures of a quarter are worked out from results that [ADR 0022](../adr/0022-derived-cost-restated-in-place.md) rule 14 keeps as written, and are stored nowhere themselves. [ADR 0013](../adr/0013-roles-authorization-single-user-table.md) is not touched: no role and no permission is added.

| Item | Lock |
| --- | --- |
| The return before tax | The ratio of two published unit prices; the last price before a day that has none |
| The return after tax | One unit of a model unit holder at 28%, from the fund attributions and the applied quarters of MF9; units cancelled at the price of the applied day, and the tax of a quarter that is not applied by the end of the period taken off as money |
| No tax | Before `multiRatePieFrom`, and for a fund with no tax settings |
| A wrong price | Stays in the series; named beside the return |
| A quarter end | 31 March, 30 June, 30 September, 31 December; ready when the fund is dealt through it and, for a fund that is taxed, attributed through it |
| The figures | Worked out on the read, in one place; percentages with 2 decimals, each rounded by itself |
| Fund charges | The accrual rows of the year to 31 March over the average of the daily net asset values; the management fee as the manager's basic fee, the expenses as the rest; an estimate for a fund younger than such a year |
| The mix | The cash and the valued holdings of the fund accounts on the quarter end, by the asset categories of each Instrument as they are at the read, with `Unknown`; money the fund is owed as `Other` |
| The largest assets | 10 at most, cash of a currency among them, as shares of the net asset value |
| The risk indicator | Weekly returns from the quarter end back, at most 260, annualised with 52; the seven bands of the Regulations; not worked out below 52 weeks; a category the firm states stands in its place |
| The market index | None |
| The settings | One record of texts per fund, written in place; the target investment mix as dated rows that never change once in effect |
| The report | `fund-update`, scope `Tenant`, by request only, for a fund and a quarter end; the ten headings of the Regulations; the manager's sentence only when the firm states it |
| Working days | Not counted |
| A release | One current execution per fund and quarter end; replaced and withdrawn, never deleted; read under `/dealing-funds` by every signed-in person of the Tenant who may read a fund there |
| Script | One: five tables and one catalog row |
| Permissions, Transaction types, postings, events, ports, jobs, pages, seeds | None |

### What was read for this spec

Read on 2026-12-29, from the local copies in `laws/` (roadmap §11): the Financial Markets Conduct Regulations 2014 as at 1 July 2026 (S4), the regulator's guidance note on risk indicators of November 2015 (S7), in full, and the part on fund updates of its page for managers as saved on 2026-12-25 (S9); and two sources fetched on that day and added to `laws/`: the guidelines of the Committee of European Securities Regulators on the synthetic risk and reward indicator, CESR/10-673 of 1 July 2010 (S17), to its box 4, and the regulator's guidance note "Fee disclosure by managed funds" of May 2016 as amended in July 2017 (S18), its paragraphs 1 to 23 and 37 to 48. The platform administers and the firm manages (roadmap P1): what a fund update must hold and when it must be public is the manager's duty, and nothing below makes a document of the platform that fund update.

| What this spec does | What was read |
| --- | --- |
| A document for each quarter, and its start (R16, R31, R34) | Regulation 56(1): the manager "must make publicly available, within 20 working days after the last day of each quarter of each disclosure year,— (a) a fund update for each specified fund". Regulation 5: for regulations 56 and 57 and Schedule 4 a quarter is "each of the 4 quarters of a year ending on 30 June, 30 September, 31 December, and 31 March", and a disclosure year of a managed investment product is "a period starting on 1 April in a year and ending on 31 March in the following year". Regulation 57: the words "Fund Update" "in a prominent position", the fund, "the registered scheme to which that fund ... relates", "the last day of the quarter as at which the fund update is prepared", and "the date on which the fund update is first made publicly available" |
| No working day is counted (R34) | Regulation 56(5): a working day is not a Saturday, a Sunday, eight named holidays, Matariki among them, "a day in the period commencing on 25 December in one year and ending on 15 January in the next year", or the Monday after a Waitangi Day or an Anzac Day that falls on a weekend |
| Two decimals, and nothing but what is asked (R17, R38) | Regulation 59(2): a fund update must "round figures to 2 decimal places, or more if additional decimal places are necessary", "present the required or permitted information in the same order as in the relevant template" and "contain no information other than the required or permitted information"; (3) allows what is necessary "to clarify" or "to put the required or permitted information in context" |
| The ten headings and their order (R35 to R38) | Schedule 4 clause 55(1), in full. Clause 55(3): a section "Market update" "may" follow the description |
| The purpose, and the sentence that is the manager's (R35) | Clause 56: "This document tells you how [name of specified fund] has performed and what fees were charged. The document will help you to compare the fund with other funds. [Name of manager] prepared this update in accordance with the Financial Markets Conduct Act 2013. This information is not audited and may be updated." |
| The description and the value (R18, R35) | Clause 57(1): "a brief description of the specified fund and its investment objective"; a table with "the net asset value of the specified fund (rounded to a dollar value) as at the relevant date (with this value labelled 'Total value of the fund')" and "the date on which the specified fund started accepting contributions (with this date labelled 'The date the fund started')". Clause 57(2): the number of investors "applies only to a specified fund of a KiwiSaver scheme, superannuation scheme, or workplace savings scheme" |
| The risk indicator (R26, R36, R39) | Clause 5: a scale "denoted by whole numbers in ascending order from 1 to 7 running left to right", which "must make clear that lower risk involves potentially lower returns and that higher risk involves potentially higher returns", "must not use colours to distinguish between categories on the scale", and "if filled in, must use shading". Clause 6(1): "a standard deviation calculated from weekly returns of the fund ... over the 5 years ending on the most recently completed quarter and annualised", with the table of seven categories. Clause 6(3): a return is "the percentage change in the value of an investment in the fund over the period", and "all returns disclosed or used must be pre-tax, net of trading expenses, net of all fund charges". Clause 58(1): the label and the statement, word for word |
| The formula (R26) | S7 paragraph 11: the CESR guidelines "provide additional details for managers, including setting a standard deviation formula ... We expect you to use the CESR Guidelines to meet your requirements." S17 box 1: volatility is the square root of `m ÷ (T − 1)` times the sum of the squared differences of the returns from their mean, "This means m=52 and T= 260 for weekly returns"; the mean is "the arithmetic mean of the returns of the fund over the T periods" |
| A young fund, and a stated category (R26, R27) | Clause 6(2): when "the fund has not been in existence for the whole or a part of the 5 years", the indicator "must be calculated and filled in using— (a) the returns on the market index ... for that part of the 5-year period ... and (b) the available returns data for the fund for the rest". Clause 7(1): a note then states "that market index returns rather than (or as well as) the fund's actual returns have been used", why, and that the indicator "may provide a less reliable indicator of the potential future volatility of the fund". Clause 8(2): when clause 6 would mislead "because of the nature of the fund", the manager uses "a method that the manager reasonably considers will allow the risk indicator to reflect the potential future volatility of the fund". S7 paragraph 14: "you have an obligation to assess whether the clause 6 methodology will work for your fund" |
| The two returns of a fund, and the periods (R10, R12, R19) | Clause 59(1): the return "(i) in the case of a fund that is a PIE, net of fund charges, trading expenses, and accrued tax for a New Zealand resident individual paying tax at the highest prescribed investor rate that applied throughout the period", and again "applying a 0% prescribed investor rate". Clause 59(2): "the 12-month period up to the relevant date" and, "if the fund has been in existence for 5 or more disclosure years, the 5-year period ending on the relevant date". Clause 59(4): a fund that "has not been in existence for the whole of the 12-month period" states "Not applicable". Clause 59(5): otherwise "the column 'Average over past 5 years' must be deleted". Clause 60: return "means the percentage change in the value of an investment in the fund over the period", "on the basis of the assumptions that a single investment is made at the beginning of the period and that all distributions are reinvested (a time-weighted return)", and "if the period is more than 1 year, must be calculated as the average annual compound return" |
| The market index, and what allows a fund to leave it out (R28) | Clause 59(1)(c) and (6): "the return on the market index for each of the relevant periods", with a description of it. Clause 61(3): an appropriate market index is "a broad-based securities index or indices" that are widely recognised or administered by a person who is not the manager or an associate, and "appropriate in terms of assessing movements in the market in relation to the returns from the assets in which the specified fund ... invests". Clause 59(7): the index rows "do not apply to a relevant fund if the conditions set out in Part 7 are met". Clause 1(1): "relevant assets means assets for which there is no appropriate market index", and a relevant fund is one that invests in them. Part 7, clauses 94 to 99, inserted on 12 June 2025: the conditions are for such a fund only, and ask for a peer group index, an index of the other assets, or a document on the register that says why there is none |
| The graph of each year (R20, R37, R39) | Clause 62(1): a bar "for each complete disclosure year since the date on which the fund started accepting contributions", or the last 10, and "as the last bar on the graph, the return for the period beginning on the date on which the fund started ... and ending on the relevant date". Clause 62(2): after tax at the highest rate for a PIE. Clause 62(4): the statement under it, word for word. Clause 62(6): "This clause does not apply if the fund has been in existence for less than 1 complete disclosure year". S9: "We prefer the graph to show the disclosure years in ascending order"; the last bar may be labelled "Average annual return" |
| The fund charges (R21, R38) | Clause 63(1), (2): "the actual total fund charges for the specified fund, as a percentage of average net asset value, for the most recent scheme year", made up of the total management and administration charges, "the manager's basic fee", the balance, and "the total performance-based fees". Clause 1(2), (3): the average net asset value is "the sum of the net asset value as at the end of every valuation period" over "the number of valuation periods"; "If the assets are valued on a daily basis, each day is a valuation period." Clause 2(1): fund charges are "management and administration charges" and "performance-based fees"; a trading expense is no fund charge; clause 2(2): fees "must be calculated net of rebates that are paid or payable to the fund". Clause 63(8): the most recent scheme year ends on the scheme's most recent balance date, or on the one before it while the relevant date is within 60 working days of that date, "(or the 12-month period ending on the scheme's most recent balance date)". Clause 63(4): a fund that has not existed for the whole year discloses "in the same way as is required for the PDS under clause 32", which takes a best estimate. S18 paragraphs 9 and 10: the manager's basic fee is "the total fees payable by investors in respect of the management services"; "fees paid to the supervisor", "legal and auditor expenses" and "fees and expenses charged by underlying funds in which the fund invests" are other management and administration charges |
| Other charges, and no individual action fee (R38) | Clause 64, and the table of clause 65(1), word for word. Clause 65(2): "Investors may also be charged individual action fees for specific actions or decisions ...". S9: "If individual action fees are not charged by the fund, we prefer the statement ... to be modified so it clearly states scheme participants are not charged individual action fees" |
| The example (R22, R38) | Clause 66(1) to (3): an investor who "has $10,000 invested in the specified fund at the beginning of the period to which the fund update relates", and the form of the example, word for word but the name. S9: "We prefer you to use the annual return after deductions for charges but before tax for the value at the end of the second sentence" |
| The mix, the target and the largest assets (R7, R23 to R25, R38) | Clause 1(4): the nine categories. Clause 68: a pie graph of "the composition of the specified fund's assets according to the asset categories specified in clause 1(4) but including the category 'unknown' for assets for which the manager does not know, and cannot reliably assess, the appropriate category". Clause 69: "a pie graph or table showing ... the specified fund's target asset mix". Clause 70(1): "the 10 highest-value individual assets", each with its name, "the country of the individual asset", its type, "(however, if subclause (5) applies, the type of the individual asset is an interest in a diversified fund)", and "the value of the individual asset as a percentage of the net asset value of the specified fund", with their total. Clause 1(1): an individual asset is "the total holdings of a unique asset". Clause 1(5): the country of a listed asset is "the country of the financial product market that has primary jurisdiction for the listing requirements". Clause 71(1): a note explains each asset in "unknown" or "other"; clause 71(3): "a statement of the extent of currency hedging if that information is material" |
| Key personnel (R6, R38) | Clause 72: "each of the 5 persons ... who have the most impact on investment decisions", with the name, the position, "how long the person has been in that position", the previous position or another current one, and periods "expressed using a 'YY years and XX months' format and rounded to the nearest whole month" |
| Further information (R38) | Clause 73, word for word |
| A later document for the same quarter (R40) | Regulation 61(1): it applies when a fund update holds a statement that is false or misleading, or leaves out what the Regulations ask for, and the matter "is materially adverse from the point of view of an investor". Regulation 60: a fund update is "publicly available for a period of not less than 2 years" |
| A template | Regulation 59(1): "in the same format as in the templates for that fund update that are set out in an applicable framework or methodology (if any)". S7 paragraph 5, of 2015: "We expect to develop a fund update template". Two web searches on 2026-12-29 found the regulator's consultation of December 2014 on a template and no template that was issued |

Not read for this spec: sections 96 and 97 of the Financial Markets Conduct Act 2013, which the Regulations on a fund update serve; regulation 5(3), "publicly available"; regulation 61 after its subclause (1), and regulation 61A; Schedule 4 clauses 9 to 54, clause 32 after its subclause (3) and clause 33 on performance-based fees; clauses 53 and 54 on the register entry that goes with a fund update; the regulator's consultation paper of December 2014 and its general stocktake of fund updates; the pages of the offer register on filing a fund update and the full portfolio holdings; S17 after its box 4, and its rule on when a category moves (box 3) beyond its text; S18 paragraphs 24 to 36; the Financial Markets Conduct Amendment Regulations 2025 themselves. Amendments made after the versions of the local copies were not checked.

Nothing read says how the accrued tax of the model investor is to be worked out, on which day of the week a weekly return is measured, how a return is measured when the last day of a period has no price, or what the country and the category of cash at a bank are. The model unit holder, the weekly points back from the quarter end, the last price before a day, and cash as an asset with no country are the platform's readings.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. Every one was confirmed as recommended on 2026-12-29. Points 1 to 3 are the roadmap's answers Q21, Q22 and Q23; points 4 and 5 are Q4 and Q19 for this item.

1. **The return before tax is the change of the published unit price, and after tax the same for a model unit holder at 28%, with no second method** (R10, R12; roadmap Q21). Recommended. Alternative: a return of the fund's accounts from their stored valuations, which is the return of the assets and not of a unit.
2. **No market index: the rows say "Not available"** (R28; roadmap Q22). Recommended, as the roadmap has it, until the platform has a benchmark. Part 7 of Schedule 4 was read for this spec and does not excuse a fund of listed shares, so a document of the platform lacks something the Regulations ask for. Alternative: the firm types the returns of its index for the periods of each update, with a description, and the document prints them as the firm's figures.
3. **No working day is counted; the document prints the quarter end and the day it was made** (R34; roadmap Q23). Recommended. Alternative: a parameter of the request for the day the firm makes the update publicly available, which regulation 57(e) asks the update to state; or the 20 working days as a due day on the list.
4. **Nothing makes a Fund Update by itself** (R30, R31; roadmap Q4). Recommended: the platform stores no status of registration, and a fund inside a discretionary service needs none. Alternative: the platform makes one for every fund when a quarter end becomes ready.
5. **A TenantAdmin releases one execution, and every Adviser and Customer of the firm reads it under `/dealing-funds`** (R40 to R43; roadmap Q19). Recommended: the Customer reads the fund update where they read the fund and its price, and reads the one that the firm chose. Alternative: the report stays a document of the firm that only a TenantAdmin downloads, and the firm gives the PDF to people outside the platform.
6. **The return after tax reads the fund attributions and the applied quarters, not the tax lines** (R13). Recommended: a tax line is of one Account at its own rate, and no Account need be at 28% for a period. It refines the roadmap, which says "the tax lines". Alternative: the tax lines of the Accounts that were at 28%, scaled to one unit, which has no answer in a quarter with no such Account.
7. **The tax of a quarter that is not applied by the end of a period is taken off as money** (R12). Recommended: the Regulations say "accrued tax", and the quarter that ends on a quarter end is applied some days after it. Alternative: count a tax only when its units are cancelled, which moves the tax of every quarter into the next.
8. **The model unit holder is not rounded: no cent, no unit decimals, no exit test** (R12). Recommended: the holder is one unit, and a cent of a unit's tax is most of it. Alternative: a holder with 10,000.00, rounded as an Account is.
9. **No tax before the day from which the firm states that the fund is a PIE, and no return after tax for a fund with no tax settings** (R13). Recommended: the platform worked out no tax for those days. Alternative: an estimate at 28% of a fund's gain, which is not how a PIE is taxed.
10. **A period that opens or closes on a day with no price reads the last price before it** (R9). Recommended: a quarter end falls on a weekend about two times in seven. Alternative: the net asset value of the day over the units on issue, a price that nobody dealt at.
11. **A wrong price stays in the series, and every decided pricing error on a price that was read is named** (R14). Recommended, with `NotMaterial` among them. Alternative: only an error that was approved as material.
12. **The figures are worked out on the read and never stored** (R15, R17). Recommended: the PDF is the record of a quarter. Alternative: a stored row per fund and quarter end, written when it becomes ready.
13. **The mix reads the asset categories as they are at the read** (R17, R23). Recommended: the categories have no history ([portfolio-purpose.md](portfolio-purpose.md) R25). Alternative: a copy of the categories with each quarter end.
14. **The year of the fund charges is the year to 31 March** (R21). Recommended: the tax year of a fund and the disclosure year of the Regulations. The Regulations name the scheme's balance date. Alternative: a balance date in the settings of a fund.
15. **A fund younger than a year to 31 March gets an estimate: its charges so far, as a rate for a year** (R21). Recommended. Alternative: the rate of the management fee and the daily amounts of its expenses as they are on the quarter end.
16. **The fund charges are the accrual rows, paid or not, and leave out the charges inside a fund that the fund holds** (R21). Recommended: the platform holds nothing else, and the document says so. Alternative: a field on an Instrument for its yearly charge, typed by a person.
17. **Money that the fund is owed is `Other` in the mix and no asset of the list of ten** (R23, R25). Recommended. Alternative: cash and cash equivalents in both.
18. **Cash of a currency is one asset, with no country** (R25). Recommended. Alternative: leave cash out of the list, which the Regulations do not say.
19. **The country of an asset is the issuer country, and a note says so** (R25, R29). Recommended: the platform holds no country of listing ([portfolio-purpose.md](portfolio-purpose.md) R7). Alternative: a country of listing on an Instrument.
20. **The weekly points run back from the quarter end in steps of 7 days** (R26). Recommended: the last point is then the quarter end itself. Alternative: every Friday.
21. **No risk indicator below 52 weekly returns, and a short one with a note from 52 to 259** (R26). Recommended: the Regulations ask for index returns in the missing weeks, which the platform does not have. Alternative: none at all below 260, or one from the first week.
22. **A person may state the risk category, and it then stands in the document** (R27). Recommended: clauses 6(2) and 8 put the missing years and a misleading figure on the manager. Alternative: the platform's figure only.
23. **The rule that holds a risk category for four months is not applied** (R26). Recommended: the Regulations do not have it; it is in the CESR guidelines for a document that is revised once a year. Alternative: apply it, which needs the category of every week.
24. **The manager's sentence is printed only when the firm states it** (R4, R35). Recommended: the platform makes no claim (roadmap P9), and the sentence is the manager's. Alternative: always, as the form has it, or never.
25. **The texts are one record that is written in place, and the target mix is dated** (R4, R7). Recommended: a text is printed as it is when a document is made and the PDF keeps it; the target of a past quarter must not move, and MF12 checks against it by the day. Alternative: both dated, or both in place.
26. **The first target mix holds from the fund's first day** (R7). Recommended: a fund that exists has a past, and a quarter of it is printed. Alternative: every row from a day to come only.
27. **The example names no person: "An investor"** (R38). Recommended. Alternative: a name in the settings.
28. **A missing text does not stop a document, and a release checks nothing** (R29, R40). Recommended: the firm reads the PDF before it releases it (roadmap P1). Alternative: no release while something is missing, or while the firm's statement is off.
29. **One execution is current for a quarter; a later release replaces it, and both are kept** (R40, R41). Recommended. Alternative: one release per quarter, for good.
30. **A pie whose slices are told apart by their labels, in two fills** (R39). Recommended: the chart look has no ten colours that can be told apart, and a table has every figure. Alternative: ten fills, chosen with the palette validator in the chart look.
31. **No new permission** (R1). Recommended. Alternative: a permission for the release.
32. **The words** (R3; roadmap Q24). Recommended: fund return, model unit holder, fund update figures, fund update settings, target investment mix, risk indicator, released fund update; the report is the Fund Update. Alternative: "fund report" for the document, so that the word of the Regulations is not used.
33. **One spec for MF11, with no page and no seed** (§9). Recommended: the figures serve the report, the read and the release. Alternative: the return of a fund in a spec of its own.

Eight glossary terms are new, in [glossary.md](../glossary.md): **Fund return**, **Model unit holder**, **Fund update figures**, **Fund update settings**, **Target investment mix**, **Risk indicator**, **Fund Update** and **Released fund update**.

### Found while writing

- **Part 7 of Schedule 4 does not help a fund of listed shares.** The roadmap left open on which conditions a fund may leave the market index out. They were read: they are for a fund that holds assets with no appropriate market index, such as a cryptocurrency or a commodity. So a Fund Update of the platform has no index where the Regulations ask for one (point 2).
- **A young fund's risk indicator is not the one of the Regulations.** Clause 6(2) fills the missing years with a market index. The platform prints what the fund's own weeks give and says so, or what the firm states (points 21, 22).
- **Regulation 57(e) asks for the day the update is first made publicly available.** The document prints the day it was made. A firm that publishes it on another day has a document with one date too few (point 3).
- **The form of the purpose names the Act.** With the firm's statement off, the document is not in the form of clause 56 (point 24).
- **The roadmap says that the return after tax reads the tax lines.** It reads the fund attributions and the applied quarters (point 6).
- **A return after tax reads fund-tax's rules a second time.** The order of the credits and the carry of foreign tax are in `FundTaxQuarter` for an Account and in `ModelUnitHolder` for one unit. The second is not rounded and has no exit, so the two cannot share one function as they stand.
- **The 28% is a constant.** "The highest prescribed investor rate that applied throughout the period" would need the rate of each past year. `PrescribedInvestorRates` has one set of rates ([fund-tax.md](fund-tax.md) R7).
- **The fund charges are not net of a rebate, and include no charge of an underlying fund.** The platform knows of neither. An Instrument with more than one asset category row is read as a fund, and an exchange-traded fund with one row is a fund too.
- **The accruals of a day rest on the `assets`, and the percentage on the net asset value.** A fund whose liabilities are large for a time has a percentage above its rate. In §1.1 the rate is 1.00% and the percentage 1.0043%.
- **An expense that was accrued too much is in the charges.** MF7 does not put it right ([fund-charges.md](fund-charges.md) R41), and neither does this slice.
- **The scheme's balance date is not held.** The year to 31 March is used, which clause 63(8) allows only for a scheme whose balance date it is (point 14).
- **"The date the fund started" is the start day of the fund, and the returns run from the first price day.** For a fund whose units were set up after its start day the two differ, and the read gives both.
- **The largest assets can come to more than 100% of the net asset value**, since a fund owes fees, tax and redemptions.
- **Two reads of one quarter can give two mixes.** A person who states the asset categories of an Instrument anew changes the mix of every past quarter end that held it (point 13).
- **The key personnel are those of today's settings.** A document of a past quarter that is made now prints the people of now, less those who took their position after that quarter end. Who is new since the last document is not worked out.
- **A Customer of the firm reads the released update of every fund of the firm**, also of one they hold nothing of, as they read its price today ([customer-portal-fund-units.md](../customer-portal/customer-portal-fund-units.md)).
- **A SystemAdmin reads the figures and no released document.** `dealing-instructions.read` is not theirs, and neither are the report policies.
- **A released PDF is kept with every other result file.** The Regulations ask for two years; the platform has no purge at all ([reports.md](reports.md) §6.3).
- **The seeded fund has prices and no tax settings.** Its figures can be read as soon as this slice lands, with no return after tax.
- **The Reports page of the Adviser Portal will list the Fund Update with no form**, as it lists the two fund reports before it.

### Found at acceptance

Checked against the code on 2026-12-29 and written into the rules. The figures of §1.1 were worked out again and hold.

- **A year that ended before the fund was a PIE had no bar** (R13, R20, R37). R13 gives a return that ends before `multiRatePieFrom` no figure after tax. In the graph of a fund that became a PIE later, the first years would have been empty beside a last bar that counts them with no tax. Decided on 2026-12-29: inside the figures of a quarter such a year counts no tax. `GET /managed-funds/{id}/returns` keeps the rule as it was.
- **`NoPrice` could not be said** (R16, R45). A fund with a unit and no price yet had no quarter end, since its quarter ends run from its first price day. Its start day stands in for it.
- **A category below 0 was in no list** (R23). R39 puts it in the table; R23 left it out. A total of 0 or below has no percentages.
- **Two returns have a `taxFrom`** (R19). The read names one of them.
- **A read with no dates could be refused** (R44). The default `to` of a fund that is dealt through its first price day only is a day that the same rule refuses. It is `NoPrice`.
- **The script grants no report** (§6, §9.1). The demo firm is granted the reports of a list in the code, as with the fund reports before it.
- **One slice needs no third colour** (R39). "The last of an odd number" would have drawn a fund of one category in `chart-3`.
- **The example is replayed 28 years early** (§10). The dates of §1.1 are to come, and six years early, as the tests of MF9 do it, the year has 365 days and other weekdays.

### Found while building

- **No key deletes by itself** (§6). The spec said that the rows of a mix and the key personnel are deleted with their parent by the database. Every tenant key of the schema is RESTRICT, and a test holds that for all of them. The write deletes the rows first.
- **The long label of the last bar did not fit** (R39). With more than four bars, "Average annual return" is wider than its slot, and the rule of the chart look then draws no label at all. The label is "Average" there, and the sentence under the graph says what it is.
- **A page could end between a table and the sentence that introduces it** (R34), and the graph could stand on one page and "Important: This does not tell you how the fund will perform in the future." on the next. What belongs together is now kept on one page.
- **A release with no `executionId` is refused with the same words as one of another execution** (R40), and a `{quarterEnd}` of a write that is not a date is 400 at `QuarterEnd`, as on the read (R45). On the download it is 404 (R43).
- **A released execution whose file cannot be read** answers as the download of that execution by its id does ([reports.md](reports.md)): the report is not ready. The platform deletes no result file, so this is a fault of the store.

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-29). The parts marked "Now" were done with the spec in review, and the part marked "With the code" changes when it lands.

| Doc | Change |
| --- | --- |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | Now: §9 row 11 and MF11 name this spec in review; §11 gains S17 and S18 and what was read of S4, S7 and S9; §11.1, the rows of the framework notices and of Part 7. At acceptance: what it decided; §8, Q21 to Q23, and Q4 and Q19 for this item; MF12, what R48 leaves to it |
| [fund-units.md](fund-units.md) | R48: answered here, the return of a fund from its published prices. History row |
| [fund-charges.md](fund-charges.md) | R3, R41: the accrual rows as the fund charges of a fund update. History row |
| [fund-pricing-errors.md](fund-pricing-errors.md) | R46: answered here, a wrong price in the series. History row |
| [fund-income.md](fund-income.md) | R32: answered here; the return after tax reads no fund income. History row |
| [fund-tax.md](fund-tax.md) | R44: answered here, with the refinement that the return after tax reads the attributions and the applied quarters. History row |
| [fund-tax-statements.md](fund-tax-statements.md) | R51: answered here; nothing of MF10 is read. History row |
| [fund-dealing.md](fund-dealing.md) | R1, R43: the two routes under `/dealing-funds`, and `latestFundUpdate`. History row |
| [managed-funds.md](managed-funds.md) | R2: what a TenantAdmin writes for a fund update. R8: `targetInvestmentMix` and `latestFundUpdate`. R14: the return of a fund is the fund return. History row |
| [fund-valuation.md](fund-valuation.md) | R31: a pointer, the return of a fund |
| [account-performance.md](account-performance.md) | R2: a pointer, the return of a fund |
| [portfolio-purpose.md](portfolio-purpose.md) | R3, R30: the first document that reads the asset categories of what is held; `Unknown` and `DiversifiedFund` are words of this spec. History row |
| [reports.md](reports.md) | The Fund Update in the overview. R6: a result file of a Tenant-scoped report that others read through a release. History row |
| [performance-report.md](performance-report.md), [adviser-portal-chart-look.md](../adviser-portal/adviser-portal-chart-look.md) | R29, and "Charts in a report PDF": two more drawings of the builder, the pie and the risk scale, with their rules |
| [compliance-role.md](compliance-role.md) | The reads of this slice among what a ComplianceOfficer reads; the released fund updates |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | A note: the new routes are under prefixes that are proxied |
| [performance-roadmap.md](../roadmaps/performance-roadmap.md) | §7: "Risk figures" and "A benchmark beside a return" name what a fund has |
| [future-plans.md](../future-plans.md) | §16: what a benchmark fills in a fund update |
| [api-design.md](../api-design.md) | The routes of §8 in the catalog; the problem code |
| [domain-model.md](../domain-model.md), [database-design.md](../database-design.md) | The types of §5 and the tables of §6 |
| [glossary.md](../glossary.md) | Now: the eight terms, "In review". At acceptance: they lose it |
| [function-plan.md](../function-plan.md) | Now: §7, the row "A managed fund of the firm" names this spec in review. With the code: §3, what is built |
| [features/README.md](README.md), [README.md](../README.md) | Now: this spec in review. At acceptance: "Current work" names it |
| `laws/INDEX.md` | Now: the two files added, and what was read of the Regulations, of the risk indicator note and of the regulator's page |

[customer-statement.md](customer-statement.md) is not changed: a statement of a Customer prints no return of a fund.

---

## 13. Where the code and its tests are

Functional tests are in `tests/Application.FunctionalTests/ManagedFunds/` unless a path is given, on `FundUpdateWorld` with `FundUpdateHttp`. The Application code is in `src/Application/ManagedFunds/Updates/` and the Domain code in `src/Domain/ManagedFunds/` unless a path is given. The Domain tests are in `tests/Domain.UnitTests/ManagedFunds/`, on `FundUpdateFixtures` and `FundAssetFixtures`.

| Part | Code | Tests |
| --- | --- | --- |
| The script and the mapping (§6) | `database/schema/0113_fund_update.sql`; `src/Infrastructure/Data/Configurations/FundUpdateConfiguration.cs`; `src/Infrastructure/Data/DemoCatalog.cs` | integration `AppliedSchema/FundUpdateSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs` |
| The price of a day and the return (R3, R9 to R11) | `FundPriceSeries.cs`, `FundReturn.cs` | unit `FundPriceSeriesTests.cs`, `FundReturnTests.cs` |
| The model unit holder (R12, R13) | `ModelUnitHolder.cs`; `src/Domain/Tax/PrescribedInvestorRates.cs` | unit `ModelUnitHolderTests.cs` |
| The read of a return, and its pricing errors (R14, R15, R44) | `FundReturnReader.cs`, `GetFundReturn.cs` | unit `FundReturnTests.cs`; functional `FundReturnRouteTests.cs` |
| The settings (R4 to R6, R46) | `FundUpdateSettings.cs`; `FundUpdateSettingsCommands.cs`, `GetFundUpdateSettings.cs` | unit `FundUpdateSettingsTests.cs`; functional `FundUpdateSettingsRouteTests.cs` |
| The target investment mix (R7, R8, R46) | `FundTargetInvestmentMix.cs`; `FundTargetInvestmentMixCommands.cs`, `FundTargetInvestmentMixQueries.cs` | unit `FundTargetInvestmentMixTests.cs`; functional `FundTargetInvestmentMixRouteTests.cs` |
| The quarter ends (R3, R16) | `FundUpdateQuarter.cs` | unit `FundUpdateQuarterTests.cs`; functional `FundUpdateFiguresRouteTests.cs` |
| The fund charges (R21) | `FundChargesOfYear.cs` | unit `FundChargesOfYearTests.cs` |
| The mix and the largest assets (R23 to R25) | `FundAssets.cs` | unit `FundAssetMixTests.cs`, `FundTopAssetsTests.cs` |
| The risk indicator (R26, R27) | `RiskIndicator.cs` | unit `RiskIndicatorTests.cs` |
| The figures and their reads (R17 to R20, R22, R28, R29, R45) | `FundUpdateFigures.cs`; `FundUpdateFiguresReader.cs`, `FundUpdateQueries.cs`, `FundUpdateDtos.cs` | unit `FundUpdateFiguresTests.cs`; functional `FundUpdateFiguresRouteTests.cs` |
| The pie and the risk scale (R39) | `src/Application/Reports/Charts/ReportChart.Drawings.cs`, `ReportChartInputs.cs` | unit `tests/Application.UnitTests/Reports/Charts/ReportChartPieTests.cs`, `ReportChartRiskScaleTests.cs` |
| The Fund Update (R30 to R38) | `src/Application/Reports/FundUpdate/` | unit `tests/Application.UnitTests/Reports/FundUpdate/`; functional `Reports/FundUpdateReportTests.cs` |
| The release and its withdrawal (R40, R41) | `FundUpdateRelease.cs`; `FundUpdateReleaseCommands.cs`, `FundUpdateReleaseReader.cs` | unit `FundUpdateReleaseTests.cs`; functional `FundUpdateReleaseTests.cs` |
| What others read (R42, R43) | `ReleasedFundUpdateQueries.cs`, `src/Application/ManagedFunds/Dealing/DealingFundQueries.cs`; `src/Web/Endpoints/DealingFunds.cs` | functional `FundUpdateReleaseTests.cs`, `DealingInstructionReadTests.cs`, `Bff/BffApiTests.cs`, `BffCustomer/CustomerBffTests.cs` |
| What stays as it was (R49) | — | functional `CountedOnceTests.cs` |

---

## 14. History

| Date | Change |
| --- | --- |
| 2026-12-29 | Written for review (managed fund roadmap MF11) |
| 2026-12-29 | Accepted. The thirty-three points of §11 confirmed as recommended, Q21, Q22 and Q23 of the roadmap among them, and Q4 and Q19 for this item; the docs of §12 changed. "Found at acceptance" added to §11: R5, R13, R16, R19, R20, R22, R23, R29, R39, R44, R45, §5, §6, §9.1 and §10 |
| 2026-12-29 | Landed. "Found while building" added to §11; R34 and R39 say what is kept on one page and how the last bar is labelled. §10 and §13 say what is tested and where; the test plan and the suggested commits they held are gone |
| 2026-12-29 | [fund-limits.md](fund-limits.md) accepted: R7, R8, R24, R38, R46 and §6, the range on a row of a target mix. R12, R13, R16, R29, the last PIE day and the note `TaxTo`. R48, answered. Accepted 2026-12-29, landed 2026-12-29 |
| 2027-01-01 | [adviser-portal-fund-update.md](../adviser-portal/adviser-portal-fund-update.md) accepted: R48, §8 and §9, the pages of the Adviser Portal. No rule changed. Landed 2027-01-01 |
| 2027-01-02 | [customer-portal-fund-tax.md](../customer-portal/customer-portal-fund-tax.md) accepted: §9, what a Customer reads is that file. No rule changed. Landed 2027-01-02 |
| 2027-01-02 | [back-office-fund-tax.md](../backoffice/back-office-fund-tax.md) accepted: §9, what a SystemAdmin reads is that file. No rule changed. Landed 2027-01-02 |
| 2027-01-02 | [rich-seed-fund-tax.md](rich-seed-fund-tax.md) accepted: R48 and §9.1, what the rich seed shows is that file; no update of it is released. No rule changed. Landed 2027-01-02 |
