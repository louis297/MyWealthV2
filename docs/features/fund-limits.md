---
title: "Fund limits: the daily check of a managed fund, and its breaches"
status: accepted
language: en
owner: ""
created: 2026-12-29
last_updated: 2027-01-02
related:
  - ../roadmaps/managed-fund-roadmap.md
  - ../roadmaps/advice-roadmap.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../adr/0022-derived-cost-restated-in-place.md
  - ../function-plan.md
  - ../future-plans.md
  - managed-funds.md
  - fund-valuation.md
  - fund-units.md
  - fund-dealing.md
  - fund-income.md
  - fund-tax.md
  - fund-tax-statements.md
  - fund-update.md
  - fund-pricing-errors.md
  - valuation-run.md
  - portfolio-purpose.md
  - instrument-tax-attributes.md
  - due-diligence-entities.md
  - reports.md
  - customer-statement.md
  - compliance-role.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - ../adviser-portal/adviser-portal-fund-limits.md
---

# Fund limits: the daily check of a managed fund, and its breaches

Item **MF12** of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md), step 12 of its §9 and the last item of its order: "the limits of a fund". It writes the points of the item's "Also decide" as rules, and it answers what four specs before it left to it: [fund-income.md](fund-income.md) (MF8) R32, [fund-tax.md](fund-tax.md) (MF9) R44, [fund-tax-statements.md](fund-tax-statements.md) (MF10) R51 and [fund-update.md](fund-update.md) (MF11) R48. No answer of the roadmap's §8 is left for this item. MF1 to MF11 are accepted and landed.

After MF11 a firm states two things about a fund that nothing checks. Its tax settings state that the fund is a multi-rate PIE from a day; the Income Tax Act asks such a fund to keep at least 20 investors and to let none hold more than 20% of it, and nothing counts either. Its target investment mix states what the fund aims to hold; a fund's investment policy also says how far the fund may be from that, and the platform holds no such range. And a fund that stops being a PIE has no way to say so: the income, the attribution and the tax of a quarter go on for ever.

This slice adds four things. A **range** on each row of a target investment mix, which makes the row a limit. The **fund limit check**: one stored record per fund and day that measures the mix of the fund against those ranges, and the unit register against the two investor requirements of a PIE. The **limit breach**: the stretch of days on which one limit was outside its range, or a breach that a person recorded because the platform cannot measure it, with the **assessment** by which a TenantAdmin says whether it is material and what was done. And the **last PIE day** of the tax settings, which ends the income, the attribution and the tax of a fund. A read shows what the quarter ends of a PIE looked like, and the **Limit Breach Report** prints the breaches of a quarter in the order of regulation 96 of the Financial Markets Conduct Regulations 2014.

A check stops nothing. No order, application or redemption is refused, no price is held and nothing is posted because a limit is outside its range (advice-roadmap P5). The platform measures; a person of the firm says what a breach is (roadmap P1).

New: the tables `FundLimitChecks`, `FundLimitCheckLines`, `FundLimitBreaches` and `FundLimitBreachAssessments`, columns on four tables and one catalog row (one script); a step of the valuation run; the routes of §8; one problem code; seven glossary terms. No permission, Transaction type, posting, line of a fund valuation, domain event, port, job, queue, AppHost resource or setting of a host. No change to a portal, a BFF allow-list, a seed or the simulator.

**Status is `accepted`** (2026-12-29), landed 2026-12-29. It is a build contract. Where the code and its tests are: §13. The thirty-one points of §11 were confirmed as recommended. "Found at acceptance" in §11 lists what the check against the code corrected, and "Found while building" what the build did.

Nothing in this spec says that a fund is a registered scheme or a PIE, that a range of the platform is a limit of the fund's statement of investment policy and objectives, that a breach the platform lists is a limit break of section 167 of the Financial Markets Conduct Act 2013, that a fund which the platform shows inside its limits meets the Income Tax Act 2007, or that a document the platform makes is the report that the Regulations ask of a manager (roadmap P9). §11 names what was read and what was not, and which tests of the law the platform does not measure.

---

## 1. Summary

| | After MF11 | After this slice |
| --- | --- | --- |
| How far a fund may be from its target | — | A range on a row of the target investment mix: `min` and `max`, whole percentages (R5) |
| Whether the fund is inside its ranges | The actual mix of a quarter end, worked out on a read | A line of the fund limit check of every day, stored (R8, R10) |
| The investor requirements of a PIE | — | Two lines of the check of every day the fund is taxed: at least 20 unit holders, and none above 20% of the units (R6, R11) |
| A limit outside its range | — | A limit breach with its first day and its last day, opened and ended by the valuation run (R15, R16) |
| A test the platform cannot measure | — | A breach that a TenantAdmin records, ends and may withdraw (R7, R17) |
| Whether a breach is material | — | An assessment of a TenantAdmin, with the cause and what was done; each is kept (R18) |
| The quarter ends that section HM 25 looks at | — | A read: each requirement on each quarter end, and whether a failure of the quarter before was put right (R21, R22) |
| A fund that stops being a PIE | No way to say so | The last PIE day of the tax settings ends the income, the attribution and the last quarter (R24, R25) |
| A document | — | The Limit Breach Report of a fund and a quarter, by request (R26 to R30) |
| What a breach stops | — | Nothing (R14) |

The rule that distinguishes this slice: **a check is a stored fact of a day, and a breach is what a person makes of it.** The platform says "outside" or "inside" and counts the days. Whether that is material, whether an exception of the Act applies, and whether the fund is still a PIE, a person says.

### 1.1 Worked example

The fund is the `North Balanced Fund` of [fund-update.md](fund-update.md) §1.1 and [fund-tax.md](fund-tax.md) §1.1: base currency NZD, unit `NBF`, tax settings that state `multiRatePieFrom` 2027-12-29. The firm is `Demo Wealth Limited`. All figures are invented and are worked out here once; they are the numbers of the tests (roadmap P11).

**The investor requirements** (R11). The unit holders are those of fund-tax §1.1: A with 400,000 units, B with 200,000, C with 120,000, D with 80,000 and E with 200,000, each one Customer with one Account. E redeems everything with the pricing day 2027-12-30.

| Day | Units on issue at the end of the day | Unit holders | Largest | `MinimumInvestors` | `MaximumInvestorInterest` |
| --- | --- | --- | --- | --- | --- |
| Tue 2027-12-28 | 1,000,000.0000 | 5 | A, 40.0000% | No line: the fund is not taxed yet | No line |
| Wed 2027-12-29 | 1,000,000.0000 | 5 | A, 40.0000% | `Outside`: 5, below 20. A breach opens | `Outside`: 40.0000, above 20. A breach opens |
| Thu 2027-12-30 | 800,000.0000 | 4 | A, 50.0000% | `Outside`: 4 | `Outside`: 50.0000 |

The firm then brings in unit holders. On Monday 2028-08-14 the application of a twentieth Customer is dealt: the check of that day reads 20 and `Inside`, and the first breach ends with the last day 2028-08-13, after 229 days. At the end of Saturday 2028-09-30, 22 Customers hold 1,850,000.0000 units and A holds 396,000.0000: 21.4054%, `Outside`. On Monday 2028-11-06 a redemption of 46,000 units of A is dealt: A holds 350,000.0000 of 1,804,000.0000, 19.4013%, `Inside`. The second breach ends with the last day 2028-11-05, after 313 days.

**The quarter ends** (R21, R22). Six months after 2027-12-29 is 2028-06-29, and one day more is 2028-06-30. A quarter that starts on or before that day is disregarded.

| Quarter end | The quarter starts | `MinimumInvestors` | `MaximumInvestorInterest` | State of the quarter end |
| --- | --- | --- | --- | --- |
| 2027-12-31 | 2027-10-01 | `Disregarded` | `Disregarded` | `Disregarded` |
| 2028-03-31 | 2028-01-01 | `Disregarded` | `Disregarded` | `Disregarded` |
| 2028-06-30 | 2028-04-01 | `Disregarded` | `Disregarded` | `Disregarded` |
| 2028-09-30 | 2028-07-01 | `Met`: 22 | `FirstQuarter`: 21.4054, `remedyBy` 2028-12-31 | `FirstQuarter` |
| 2028-12-31 | 2028-10-01 | `Met` | `Met` | `Met` |

Had A still held more than 20% at the end of 2028-12-31, that row would read `NotRemedied`. The platform would then do nothing by itself: a TenantAdmin writes the last PIE day (R24).

**The ranges** (R5). On 2028-04-10 TenantAdmin A posts a target investment mix with `effectiveFrom` 2028-04-17:

| Category | `percent` | `min` | `max` |
| --- | --- | --- | --- |
| `CashAndCashEquivalents` | 10 | 5 | 20 |
| `InternationalFixedInterest` | 5 | 0 | 10 |
| `AustralasianEquities` | 45 | 35 | 50 |
| `InternationalEquities` | 30 | 20 | 40 |
| `ListedProperty` | 10 | 5 | 15 |
| `Other` | 0 | 0 | 2 |

**The mix of a day** (R10), from the stored valuations of the two fund accounts on Monday 2028-05-08. The rate row of the day is 1.6500. `WORLD.SIM` has two asset category rows, 60 of `InternationalEquities` and 40 of `InternationalFixedInterest`; the firm has by then put `NEWCO.SIM` into `InternationalEquities`.

| Asset | Value, NZD | Category |
| --- | --- | --- |
| `KORU`, 30,000 shares at 14.60 | 438,000.00 | `AustralasianEquities` |
| `HAVEN` | 84,500.00 | `ListedProperty` |
| `ACME.SIM`, 97,000.00 USD | 160,050.00 | `InternationalEquities` |
| `WORLD.SIM`, 40,400.00 USD | 66,660.00 | 39,996.00 `InternationalEquities`, 26,664.00 `InternationalFixedInterest` |
| `NEWCO.SIM`, 10,200.00 USD | 16,830.00 | `InternationalEquities` |
| Cash, NZD | 100,000.00 | `CashAndCashEquivalents` |
| Cash, 4,000.00 USD | 6,600.00 | `CashAndCashEquivalents` |
| Total | 872,640.00 | |

| Line of the check of 2028-05-08 | Value | `measured` | Range | Status |
| --- | --- | --- | --- | --- |
| `CashAndCashEquivalents` | 106,600.00 | 12.22 | 5 to 20 | `Inside` |
| `InternationalFixedInterest` | 26,664.00 | 3.06 | 0 to 10 | `Inside` |
| `AustralasianEquities` | 438,000.00 | 50.19 | 35 to 50 | `Outside` |
| `InternationalEquities` | 216,876.00 | 24.85 | 20 to 40 | `Inside` |
| `ListedProperty` | 84,500.00 | 9.68 | 5 to 15 | `Inside` |
| `Other` | 0.00 | 0.00 | 0 to 2 | `Inside` |

The fund valuation of that day has `assets` 872,640.00, `liabilities` 1,480.25 and a `netAssetValue` of 871,159.75.

**The breach** (R15). Only `KORU` moves in the week, and on Friday the fund sells 2,000 shares at 14.80, which adds 29,600.00 to its cash.

| Day | `KORU` | Total | `AustralasianEquities` | Line | The breach |
| --- | --- | --- | --- | --- | --- |
| Fri 2028-05-05 to Sun 05-07 | 30,000 at 14.40: 432,000.00 | 866,640.00 | 49.85 | `Inside` | — |
| Mon 05-08 | 30,000 at 14.60: 438,000.00 | 872,640.00 | 50.19 | `Outside` | Opens: `firstDay` 05-08, `firstMeasured` 50.19 |
| Tue 05-09 | 30,000 at 14.75: 442,500.00 | 877,140.00 | 50.45 | `Outside` | `lastDay` 05-09 |
| Wed 05-10 | 30,000 at 14.90: 447,000.00 | 881,640.00 | 50.70 | `Outside` | `peakMeasured` 50.70 |
| Thu 05-11 | 30,000 at 14.80: 444,000.00 | 878,640.00 | 50.53 | `Outside` | `lastDay` 05-11 |
| Fri 05-12 | 28,000 at 14.80: 414,400.00 | 878,640.00 | 47.16 | `Inside` | `Ended`, `BackInside`: 4 days, 05-08 to 05-11 |

What is set, and what happens:

| Day | Who | What | Result |
| --- | --- | --- | --- |
| 2028-04-10 | TenantAdmin A | `POST /managed-funds/{id}/target-investment-mixes` with the rows above and `effectiveFrom` 2028-04-17 | 201. The checks of the days from 04-17 have six mix lines |
| 2028-05-10 | `worker` | The valuation run stores the fund valuation of 05-08 and deals the day; its limit step stores the check of 05-08 | The breach of `AustralasianEquities` is `Open`; the fund reads `openLimitBreaches` 3, with the two of the investor requirements |
| 2028-05-10 | TenantAdmin A | Reads `GET /managed-funds/{id}/limit-breaches?status=Open`, and places the sell order of 05-12 | Nothing is refused: the order is an order like any other (R14) |
| 2028-05-14 | `worker` | The run stores the check of 05-12 | The breach is `Ended` |
| 2028-05-15 | TenantAdmin A | `POST …/limit-breaches/{breachId}/assessments`: `Material`, `awareOn` 2028-05-10, the cause "KORU rose by 3.5% in four days", the reason, the steps taken | 201. The breach is assessed |
| 2028-05-16 | TenantAdmin A | `POST …/limit-breaches` with the group `PieRequirement`, the title "Shareholding in KORU Limited above 20%" and `firstDay` 2028-05-02 | 201: a recorded breach, `Open` until a person ends it |
| 2028-05-20 | TenantAdmin A | `POST …/limit-breaches/{id}/withdraw`: the share register of the company showed 12% | 204: `Withdrawn`, kept, in no count |
| 2028-07-03 | TenantAdmin A | `POST /reports/request` with the Limit Breach Report and `{ "managedFundId": "…", "quarterEnd": "2028-06-30" }` | 202: a PDF with one material breach under the nine headings of regulation 96 |

Who reads what:

| Who asks | Route | Answer |
| --- | --- | --- |
| TenantAdmin, ComplianceOfficer, SystemAdmin | `GET /managed-funds/{id}/limit-checks/2028-05-08` | 200: the six mix lines and the two investor lines of the day, and the Customers at 5% or more |
| The same | `GET /managed-funds/{id}/pie-requirements` | 200: the table of quarter ends above |
| ComplianceOfficer, SystemAdmin | A write of a breach, of an assessment, of the last PIE day | 403 |
| Adviser, Customer | A route under `/managed-funds` | 403 |
| TenantAdmin of another Tenant | Any of them | 404 |

What the example shows:

- **A young fund fails the investor requirements, and the Act gives it time.** Five unit holders and one at 40% are outside from the first day. The first three quarter ends are disregarded, and the fourth starts the count.
- **The range is the firm's, and so is the judgement.** 0.19 of a percentage point above a range, for four days, put right by one sale: the platform says `Outside` and "4 days". Whether that is material is one field that a person fills.
- **The check comes two days after the day.** The firm learns on 05-10 that the fund was outside on 05-08: the check reads the stored valuation, as the price does (roadmap Q6).
- **A weekend counts.** A fund valuation exists for every day, so a breach that is open on a Friday is open on the Sunday too.
- **A person can be wrong.** A recorded breach is withdrawn with a reason, and nothing is deleted.

---

## 2. Scope

**In**

- Domain: `FundLimit`, `MixLimitRange` on a row of `FundTargetInvestmentMix`, `PieRequirements`, `FundInvestorCount`, `FundLimitCheck` with its lines, `FundLimitBreach` with its assessments, `PieQuarterEnds`, the last PIE day on `FundTaxSettings`.
- Application: the limit step of the valuation run; the commands and queries of §7 under `src/Application/ManagedFunds/Limits/`; one report under `src/Application/Reports/LimitBreach/`.
- Database: one script (§6).
- HTTP: the routes of §8.
- Tests: §10, with the cross-tenant 404, and the worked example of §1.1 as fixed numbers.

**Out**

- Refusing, holding or warning on an order, an application, a redemption, a conversion or a price because of a limit. A break stops nothing (R14).
- The requirements of a PIE that the platform does not measure: the types of investment and of income (sections HM 11 and HM 12), a shareholding above 20% of a company (HM 13), associated investors counted as one (HM 16), the same rights to all proceeds (HM 17), residence (HM 8) and the exceptions of sections HM 21 to HM 23. A person records a breach of one (R7).
- The number of shares that a company has on issue. The platform does not hold it, so it works out no share of a company (roadmap MF12).
- Who is associated with whom. The beneficial owners of a company or a trust are in its due diligence record ([due-diligence-entities.md](due-diligence-entities.md)); the platform does not read them for this.
- A limit of an investment policy that is not a range of an asset category: a limit on one asset or one issuer, on a currency, on a credit rating, on a type of investment that is prohibited. A person records a breach of one.
- Ending the PIE status of a fund, or the tax settings, by the platform. A person writes the last PIE day (R23).
- A fund that becomes a PIE again after its last PIE day (section HM 20), and a last PIE day in the past. The firm puts right with Inland Revenue what a loss of status from a past day asks for.
- What the Act asks of a fund on the day it stops being a PIE beyond the end of the attribution: not read (§11).
- Counting working days: the 5 working days of regulation 94 and the 10 of regulation 95. The platform counts calendar days and shows dates (roadmap Q23).
- Sending a report to a supervisor or to the regulator, and a report of one breach for regulation 94. The firm sends what it downloads.
- The net asset value of a scheme as a whole. The platform does not know which funds make up a scheme.
- A limit check of a fund with no unit, and a check that is worked out again. A stored check stays as written.
- An email or a notice to a person when a breach opens. Two counts on the fund say it (R34).
- Pages in the Adviser Portal and the Back Office, the Dashboard line, and ranges, breaches or more unit holders in a seed: a portal spec of this item (roadmap §9, P12).

---

## 3. Stories

1. As a TenantAdmin I state, for each asset category of a fund's target mix, the range that the fund's investment policy allows.
2. As a TenantAdmin I see each day whether the fund is inside its ranges, and by how much it is outside.
3. As a TenantAdmin I see how many unit holders a fund that is a PIE has, and who holds the most, against the two numbers of the Act.
4. As a TenantAdmin I read the breaches that are open, with the day each started and how long it has lasted.
5. As a TenantAdmin I say whether a breach is material, what caused it, when I became aware of it and what was done, and I can say more later.
6. As a TenantAdmin I record a breach that the platform cannot measure, end it, or withdraw it when I was wrong.
7. As a TenantAdmin I see, for each quarter end, which requirement of a PIE the fund failed, and whether it put right the failure of the quarter before.
8. As a TenantAdmin I state the last day on which the fund is a PIE, so that its tax ends with a last quarter.
9. As a TenantAdmin I ask for the Limit Breach Report of a fund and a quarter and get one PDF, in the order the Regulations give.
10. As a ComplianceOfficer I read the checks, the breaches and their assessments, and write none.
11. As a TenantAdmin I place an order for a fund that is outside a range, and nothing stops me.

---

## 4. Rules

### 4.1 Access and words

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission. Every read of this slice takes `managed-funds.read` (SystemAdmin, TenantAdmin, ComplianceOfficer; [managed-funds.md](managed-funds.md) R1). Every write takes `managed-funds.manage` (TenantAdmin): a range (R5), a recorded breach with its end and its withdrawal (R17), an assessment (R18) and the last PIE day (R24). An Adviser and a Customer hold neither → 403. The Limit Breach Report is requested with `reports.tenant.create` and listed and downloaded with `reports.tenant.read`, which only a TenantAdmin holds ([reports.md](reports.md) R6). Missing or dead Bearer → 401, never 302. A disabled current Tenant → 403. A fund of another Tenant, a breach of another fund, or an unknown id → 404, not 403. A TenantAdmin and a ComplianceOfficer name no Tenant: a `tenantId` in a query or a body → 400. A SystemAdmin reads the fund of any Tenant by its id. Path ids and JSON ids are PublicId; `{date}` is a day as `yyyy-MM-dd`. |
| R2 | **Who does what** (roadmap Q20, P1). The `worker` stores the check of each day and opens and ends the breaches that it measures. A TenantAdmin writes the ranges, records a breach that the platform cannot measure, assesses a breach, writes the last PIE day and asks for the report, each by one person: no write of this slice moves money or units, and an assessment is a statement of the firm that is kept beside every later one. A ComplianceOfficer and a SystemAdmin read and write none. No role is added. |
| R3 | **Words** (roadmap Q24). A **fund limit** is one thing about a managed fund that has a range: the platform measures it for a day, or a person watches it. The limits are in two **groups**. `InvestmentPolicy`: a limit that the firm states for the fund, as the ranges of its target investment mix. `PieRequirement`: a requirement that the Income Tax Act 2007 sets for a fund that is a multi-rate PIE. A **mix limit** is a row of a target investment mix that has a range (R5). A **fund limit check** is the stored record of the limits of one fund on one day (R8); short: check. A limit is `Inside` or `Outside` its range on a day. A **limit breach** is the stretch of days on which one limit was `Outside`, or a breach that a person recorded (R15, R17); short: breach. An **assessment** is what a TenantAdmin says of a breach (R18). A fund is **taxed** on day `d` when it has tax settings with `multiRatePieFrom` on or before `d` and no `multiRatePieTo` before `d`. The **last PIE day** is `multiRatePieTo` (R24). An **investor**, for the two investor requirements, is a Customer who holds units of the fund at the end of the day, with the units of every Account of that Customer added. It is the person of the Act; the tax of a fund stays per Account ([fund-tax.md](fund-tax.md) R10). A **quarter end** is that of [fund-update.md](fund-update.md) R3. "Limit break", "statement of investment policy and objectives", "investor" and "investor class" are words of the two Acts. The glossary has **break** for a reconciliation item, so this spec says "breach" and never "break" for its own record. The platform's words claim no more than what this spec says (roadmap P9). |

### 4.2 The limits of a fund

| ID | Rule |
| --- | --- |
| R4 | **What the platform measures.** Three kinds of limit, and no other. `MixRange`, group `InvestmentPolicy`, one per mix limit of the day: the share of one asset category in the actual investment mix (R10). `MinimumInvestors` and `MaximumInvestorInterest`, group `PieRequirement`, for a fund that is taxed on the day (R11). Every other limit is a person's to watch (R7). |
| R5 | **A range on a row of the target investment mix** ([fund-update.md](fund-update.md) R7, R48; roadmap P7). A row `{ category, percent }` of a target investment mix may carry `min` and `max`: two whole numbers from 0 to 100, given together or both `null`, with `min` not above `percent` and `percent` not above `max`. A row with a range may have a `percent` of 0, and its `min` is then 0: it is a category that the fund does not aim at and may hold up to `max`. A row with no range keeps a `percent` from 1 to 100. Anything else → 400 `errors.Rows`, `A range needs both Min and Max, each a whole percentage from 0 to 100, with Min not above Percent and Percent not above Max. Only a row with a range may have a Percent of 0.` The percentages still add up to exactly 100, each category appears at most once, and `Unknown` is no category of a target. The routes, the dating and the refusals are those of fund-update R8: a range is written with its row, a row in effect is never changed, and a fund gets ranges by a new row for a day to come, or with its first row. So the range of a day that has come never moves. A target mix with no range is no limit, and the platform checks nothing against it. The reads of fund-update R46 give `min` and `max` on each row. A Fund Update prints the rows with a `percent` above 0 and no range (fund-update R24, R38). |
| R6 | **The investor requirements.** For each day a fund is taxed: `MinimumInvestors`, the number of investors, with a `min` of 20; and `MaximumInvestorInterest`, the share of the units on issue that the largest investor holds, with a `max` of 20. The two numbers, and the 5 of R12, are constants in Domain (`PieRequirements`) and change only with an amendment to this spec: they are the Act's and no setting of a fund (§11). A fund has one investor class ([managed-funds.md](managed-funds.md) R9), so the class is the fund. |
| R7 | **What the platform does not measure.** For a PIE: whether the fund's assets and income are of the types the Act names, whether a shareholding is above 20% of a company, whether two investors who are associated and hold 5% or more each must be counted as one, and whether an exception applies to an investor or to the fund (§11). For an investment policy: every limit that is not a range of an asset category. The platform says nothing about them: a check that reads `Inside` on every line is no statement that the fund meets the Act or its policy. A TenantAdmin who finds such a breach records it (R17), and the check of a day gives what a person needs for two of them: the investors at 5% or more (R31), and the holdings of the fund accounts, which every holdings read gives. |

### 4.3 The check of a day

| ID | Rule |
| --- | --- |
| R8 | **One record per fund and day.** A fund with a unit has one fund limit check for every UTC calendar day from its start day ([managed-funds.md](managed-funds.md) R4) through its `dealtThrough` ([fund-dealing.md](fund-dealing.md) R13), in order, without a gap. The fund has `limitsCheckedThrough`: the last day a check is stored for, `null` before the first. It only moves forward. A check is stored once and is never changed, worked out again or deleted: a late booking, a ledger replay, a new asset category of an Instrument, a new first row of a target mix and a change of the tax settings do not reach a stored check. It is one more stored result that [ADR 0022](../adr/0022-derived-cost-restated-in-place.md) rule 14 keeps as written. A fund with no unit has no check: it has no register and no `dealtThrough`. A day with no limit has a check with no line. |
| R9 | **One source** (roadmap P6). The check of day `d` reads rows that are stored when it is worked out: the fund valuation of `d` with its lines, the stored valuations of the fund accounts that it names with their lines, the register lines dated on or before `d`, and three things as they are at that moment: the asset categories of each Instrument ([portfolio-purpose.md](portfolio-purpose.md) R4), the target investment mix of `d` (fund-update R7), and the tax settings. It values nothing again and reads no price row. It is worked out only when the day is dealt, so no register line dated on or before `d` is written after it ([fund-units.md](fund-units.md) R15), and on `d + 2` at the earliest ([fund-valuation.md](fund-valuation.md) R3). |
| R10 | **The mix lines.** When the target mix of `d` has at least one mix limit, the actual investment mix of `d` is worked out as fund-update R23 works it out for a quarter end, by the same function (`FundAssetMix.Of`), from the fund valuation of `d`. The check then has one line for each mix limit: `kind` `MixRange`, the `category`, `min` and `max` of the row, and `measured`, the `percent` of that category in the mix, as R23 rounds it to 2 decimals, or 0.00 for a category that the mix does not have. The line is `Inside` when `min ≤ measured ≤ max` and `Outside` otherwise. Every mix line of the day is `NotChecked`, with no `measured`, when the fund valuation of `d` has `complete` `false` (reason `ValuationIncomplete`: a holding with no value or a line with no rate is in no part, so a share would be of the wrong whole) or when the total of the mix is 0 or below (reason `NoAssets`). A row with no range has no line. |
| R11 | **The investor lines.** When the fund is taxed on `d`: `U` is the units on issue at the end of `d`, the sum of the register lines dated on or before `d` ([fund-units.md](fund-units.md) R13), and `u` the units of one investor then. `MinimumInvestors`: `measured` is the number of investors with `u` above 0; `Outside` when it is below 20. `MaximumInvestorInterest`: `measured = Round(largest u ÷ U × 100, 4, AwayFromZero)`; `Outside` when `largest u × 100 > 20 × U`, compared without rounding, so a share of 20.00004% is `Outside` and reads 20.0000; with `U` = 0 the line is `NotChecked` (reason `NoUnits`) and the first line reads 0 and `Outside`. A fund that is not taxed on `d` has neither line. The platform applies no exception and combines no associates (R7). |
| R12 | **The figures of a check.** Beside its lines a check stores: `unitsOnIssue`, `investorCount`, `largestInvestorPercent` (`null` with no unit on issue) and `investorsAtFivePercent`, the number of investors with `u × 100 ≥ 5 × U`, for every fund with a unit, taxed or not; `mixTotal` and `unknownPercent`, the total of the mix and the share of `Unknown` in it, each `null` when no mix was worked out; the target mix it read, or none; `complete`, which is `false` when a line is `NotChecked`; and the valuation run and the time. An asset in `Unknown` is in no category, so a mix line can read `Inside` while the fund holds something that nobody categorised: the check gives `unknownPercent`, and no breach is opened for it. |
| R13 | **The limit step.** Last in step 2 of a valuation run ([fund-units.md](fund-units.md) R34), for each managed fund in turn, after the attribution step ([fund-tax.md](fund-tax.md) R36). For each day from the day after `limitsCheckedThrough`, or the fund's start day when it is `null`, up to the fund's `dealtThrough`, in order, in one database transaction per day under the lock on the fund's row: the platform reads `limitsCheckedThrough` again under the lock and, when the day is the next one, stores the check with its lines, opens, continues and ends the breaches of R15, and sets `limitsCheckedThrough`. A fund with no unit is skipped. The step reads local tables only and calls no outside party. There is no job, queue or run record of its own, and `POST /valuation-runs` runs it with the rest. The stored run gains three counts: `fundLimitChecks` (checks stored), `fundLimitBreachesOpened` and `fundLimitBreachesEnded`. A job in which the limit step of any fund failed is reported to Hangfire as failed after every Tenant was tried ([fund-valuation.md](fund-valuation.md) R23); the failure of one fund holds no other fund and no other step. The first run after the deploy checks every past day of every fund with a unit: a past day has investor lines where the fund was taxed, and no mix line, since no row has a range yet. |
| R14 | **A check stops nothing** (advice-roadmap P5; roadmap MF12). No route and no step reads a check or a breach to refuse, hold or change anything. An order of a fund account that takes a category outside its range is placed and filled. An application that takes an investor above 20% and a redemption that leaves fewer than 20 investors are dealt. A price is published and the tax of a quarter is applied whatever a check reads. A fund whose income, attribution or tax waits is checked all the same, and a fund whose price is held is checked through the day it is dealt for. |

### 4.4 Breaches

| ID | Rule |
| --- | --- |
| R15 | **A measured breach.** The **key** of a measured limit is the fund, the kind and, for `MixRange`, the category. A fund has at most one `Open` measured breach per key. In the database transaction that stores the check of `d` (R13), for each key: a line that is `Outside` with no open breach **opens** one, with `firstDay` and `lastDay` `d`; a line that is `Outside` with an open breach **continues** it: `lastDay` becomes `d`; a line that is `Inside` **ends** the open breach, with the `endReason` `BackInside`; a key with an open breach and no line on `d`, because the row has no range any more or the fund is no longer taxed, ends it with `LimitRemoved`; a line that is `NotChecked` leaves the breach as it is. An ended breach keeps its `lastDay`, the last day the limit was `Outside`. A limit that is `Outside` again on a later day opens a new breach. Nothing else opens or ends a measured breach: no person can, and no assessment does. |
| R16 | **What a breach stores.** `source` (`Measured` or `Recorded`), `group`, `status` (`Open`, `Ended`, `Withdrawn`), `firstDay`, `lastDay`, and `endReason` (`BackInside`, `LimitRemoved` or `ByPerson`). A measured breach also stores its `kind`, its `category`, the `min` and `max` of its first day, `firstMeasured`, `lastMeasured`, and `peakMeasured`: the `measured` of the day on which it was furthest from the range of that day, the earliest such day on a tie. How far that was is stored with it (`PeakDistance`), since the range of a later day may be another one; no read gives it. Every breach stores `netAssetValueOnFirstDay`, the `netAssetValue` of the fund valuation of `firstDay`, or `null` when that day has none, and `foundAt`: the platform time at which the check that opened it was stored, or at which a person recorded it. `days` is not stored: it is `lastDay − firstDay + 1`, in calendar days, and for an `Open` recorded breach it runs to the platform's UTC date. Each line of a check that is `Outside` names its breach. |
| R17 | **A recorded breach** (roadmap P1). `POST /managed-funds/{id}/limit-breaches` (`managed-funds.manage`) with `group` (`InvestmentPolicy` or `PieRequirement`), `title` (trimmed, 1 to 200 characters), `description` (trimmed, 1 to 2,000 characters) and `firstDay` → 201 `{ "id" }` with `Location`. `firstDay` is a day from the fund's start day to the platform's UTC date: else 400 `errors.FirstDay`. The breach is `Open` with the source `Recorded`, no kind and no measure, and keeps the person with the name as it is then. It is how a firm puts on the list a breach that the platform does not measure (R7). `POST …/{breachId}/end` with `lastDay` and `rowVersion` → 204: `Ended`, `ByPerson`; `lastDay` is from `firstDay` to the platform's UTC date (else 400 `errors.LastDay`). `POST …/{breachId}/withdraw` with `reason` (trimmed, 1 to 500 characters) and `rowVersion` → 204: `Withdrawn`, kept with the reason, the person and the time, and from then on in no count, in no quarter end and in no report. A breach that a person had ended may be withdrawn too: it keeps its `lastDay` and loses its `endReason`. A measured breach → 400 under the empty `errors` key on both routes, `A breach that the platform measured is ended by a check and cannot be withdrawn.` A breach that is not `Open` on `end`, or that is `Withdrawn` on `withdraw` → 400 under the empty `errors` key. Missing `rowVersion` → 400; stale → 409 `stale_row_version`. A fund needs no unit to have a recorded breach, and a Closed fund is served: the record is about the past. No `Idempotency-Key` and no domain event. |
| R18 | **An assessment** (roadmap P1). `POST /managed-funds/{id}/limit-breaches/{breachId}/assessments` (`managed-funds.manage`) → 201 `{ "id" }`, with: `outcome`; `awareOn`, the day the firm became aware of the breach, from `firstDay` to the platform's UTC date; `cause` and `reason` (each trimmed, 1 to 2,000 characters): what caused the breach, and why the outcome is what it is; `correctionSteps` and `preventionSteps` (each `null`, or 1 to 2,000 characters): what was or will be done to end the breach, and so that it does not happen again; `timeframe` (`null`, or 1 to 500 characters): by when the steps that are not taken yet will be; and `reportedOn` (`null`, or a day from `awareOn` to the platform's UTC date): the day the firm reported the breach outside the platform. A field outside its shape → 400 `errors` at the field. The `outcome` is one of the two of the breach's group: `Material` or `NotMaterial` for `InvestmentPolicy`; `RequirementNotMet` or `ExceptionApplies` for `PieRequirement`; another → 400 `errors.Outcome`. A `Withdrawn` breach → 400 under the empty `errors` key. An assessment is a row that never changes: it keeps the person with the name as it is then, and the time. A breach may be assessed any number of times, `Open` or `Ended`; the latest is its **current** assessment, and a breach with none is **not assessed**. A Closed fund is served. No `rowVersion`, no `Idempotency-Key` and no second person. |
| R19 | **What an outcome is, and does.** `Material` and `NotMaterial` are the firm's answer to the question that the Financial Markets Conduct Act leaves to the manager (§11); the platform gives the size, the days and the net asset value, and no threshold. `RequirementNotMet` and `ExceptionApplies` are the firm's answer for a requirement of a PIE: with the second the firm states that the Act does not count the failure, for a reason that the platform does not apply. An outcome changes no check and no breach, ends nothing and sends nothing. It is read in two places: the report prints a `Material` breach in full (R29), and a quarter end reads a requirement with `ExceptionApplies` as `Excepted` (R22). The platform counts no working day: it gives `foundAt`, `awareOn` and `days`, and whether a report was due, and to whom, is the firm's (roadmap Q23). |

### 4.5 The quarter ends of a PIE

| ID | Rule |
| --- | --- |
| R20 | **Which quarter ends.** A fund with tax settings in effect has one entry for each quarter end `E` with `multiRatePieFrom ≤ E`, `E` on or before `limitsCheckedThrough`, and `E` on or before `multiRatePieTo` when there is one. They are worked out on the read from the stored checks, the breaches and their current assessments, and are stored nowhere. |
| R21 | **A requirement on a quarter end, and a disregarded quarter.** The **requirements** of `E` are the two investor lines of the check of `E`, and each recorded breach of the group `PieRequirement` that is not `Withdrawn`, has `firstDay` on or before `E`, and is `Open` or has `lastDay` on or after `E`. A requirement **fails** on `E` when its line is `Outside`, or it is such a recorded breach, and the current assessment of its breach is not `ExceptionApplies`. The quarter of `E` is **disregarded** when its first day is on or before `multiRatePieFrom` plus 6 months plus 1 day (`AddMonths(6).AddDays(1)`). |
| R22 | **The state.** Each requirement of `E` has a `state`, the first that applies: `NotChecked`, its line is `NotChecked`; `Met`, its line is `Inside`; `Excepted`, its breach has the current assessment `ExceptionApplies`; `Disregarded`, it fails and the quarter is disregarded; `NotRemedied`, it fails and the same requirement had the state `FirstQuarter` or `NotRemedied` on the quarter end before `E`; `FirstQuarter`, it fails otherwise, with `remedyBy`, the quarter end after `E`. The same requirement is the same kind, or the same recorded breach. The `state` of the quarter end is the worst of its requirements, in this order: `NotRemedied`, `FirstQuarter`, `Disregarded`, `NotChecked`, `Excepted`, `Met`. A later assessment can change the state of a past quarter end: the read gives what the firm says now. |
| R23 | **Nothing ends by itself** (roadmap P1, P9). A quarter end that reads `NotRemedied` changes no tax settings, stops no income and no tax, and tells nobody. Whether the fund has lost its status, and from which of the two days that the Act names, the firm decides (§11); when it has, a TenantAdmin writes the last PIE day (R24). The platform does not say that a fund whose quarter ends all read `Met` is a PIE. |

### 4.6 The last PIE day

| ID | Rule |
| --- | --- |
| R24 | **Write** ([fund-income.md](fund-income.md) R4, R32). The tax settings of a fund gain `multiRatePieTo`, a day or `null`: with it the firm states that the fund is a multi-rate PIE through that day and not after it. `PUT /managed-funds/{id}/tax-settings/last-day` (`managed-funds.manage`) with `multiRatePieTo` and `rowVersion` → 204; `null` takes the day away, and a body with no `multiRatePieTo` → 400 `errors.MultiRatePieTo`. No tax settings → 404. The day must not be before the platform's UTC date (else 400 `errors.MultiRatePieTo`, `MultiRatePieTo cannot be before today (UTC).`) and not before `multiRatePieFrom` (else 400 `errors.MultiRatePieTo`, `MultiRatePieTo cannot be before MultiRatePieFrom.`). The tax settings have **ended** when their stored `multiRatePieTo` is before the platform's UTC date: every write of what they state, a create, a change and a delete and this one, is then refused, 409 `fund_tax_settings_ended`, and the fund has no way back to being taxed in this slice. The IRD number of the fund is no part of the statement ([fund-tax-statements.md](fund-tax-statements.md) R7) and may still be written: the files of the last quarter and of the last tax year need it. Until then the day may be changed and taken away. The record keeps who stated the last day and when. Missing `rowVersion` → 400; stale → 409 `stale_row_version`; a Closed fund → 400 under the empty `errors` key, `The fund is closed.` The write moves the `rowVersion` of the fund, as every write of the tax settings does ([fund-income.md](fund-income.md) R5). A change of pending settings keeps `multiRatePieFrom` on or before `multiRatePieTo` (else 400 `errors.MultiRatePieFrom`, `MultiRatePieFrom cannot be after MultiRatePieTo.`), and a delete of pending settings takes the last day with them. The day may be today: the income of a day is worked out two days after it, so no stored fund income is ever for a day after the last PIE day, and [fund-income.md](fund-income.md) R6 holds. |
| R25 | **What the last PIE day ends** ([fund-tax.md](fund-tax.md) R44; [fund-tax-statements.md](fund-tax-statements.md) R51). With `L` the last PIE day: a fund income, and so a fund attribution, is stored for each day from `multiRatePieFrom` through `L` and for no day after it: `incomeThrough` and `attributedThrough` stop at `L`, and the income step and the attribution step then skip the fund. The income of `L` counts every dividend with an ex day on or before `L` that no day has counted, and one that is learned after that income is stored is listed on the read of the tax settings ([fund-income.md](fund-income.md) R12, R28). The fund has a fund tax quarter for each quarter that has a day from `multiRatePieFrom` through `L`; the `to` of the last one is `L` when `L` is before the last day of its quarter. That quarter is worked out when the fund is attributed through `L`, held and released as any quarter, and applied in the dealing step of the first published pricing day after it is `Ready` ([fund-tax.md](fund-tax.md) R14, R19), also when that day is after `L`. No quarter follows it. A fund tax year is **final** when the last quarter that the fund has in that tax year is `Applied`; a statement, the files and the figures of a tax year wait for that quarter, where they waited for quarter 4, and a refusal names the last PIE day in the place of 31 March ([fund-tax-statements.md](fund-tax-statements.md) R16, R30). The check of a day after `L` has no investor line (R11), and their open breaches end with `LimitRemoved` (R15). A return after tax counts no tax after `L`, and a quarter end and a return wait for the attribution only through the earlier of their last day and `L` (fund-update R13, R16); a document of a quarter end after `L` says so with the note `TaxTo`: "{firm} states that {fund} is not a portfolio investment entity after {multiRatePieTo}. Returns after tax count no tax after that day." The fund is valued, priced, dealt in and charged as before, and the rate of a Customer, the notices and the IRD number are as they were. The platform does nothing else on that day: it tells no unit holder and no one outside, and works out nothing that the Act may ask of a fund that stops being a PIE (§11). |

### 4.7 The Limit Breach Report

| ID | Rule |
| --- | --- |
| R26 | **Catalog row.** Code `limit-breach-report`, PublicId `8b8fc6ad-83fc-4dd0-a8b5-09843d9045db`, name "Limit Breach Report", function "One managed fund of the firm for a quarter: the breaches of a limit of its investment policy, and what the firm said of each.", scope `Tenant`, allowed triggers `["manual"]`, active. A Tenant uses it only when it is granted ([reports.md](reports.md) §5). Access, and no schedule, no batch and no event side, as the Fund Update (fund-update R31). Nothing makes one by itself: the rules of such a report are those of a registered scheme, and the platform stores no status of registration ([managed-funds.md](managed-funds.md) R3). |
| R27 | **Parameters.** `{ "managedFundId": "<publicId>", "quarterEnd": "2028-06-30" }`, both required, with the refusals of fund-update R32 for a missing field, a fund that is not of the Tenant, a value that is no day, a day that is no quarter end and a quarter that has not ended. Then, each as 400 `errors.quarterEnd`: a quarter end before the fund's start day → `{fund} did not exist on {E}.`; a fund with no unit, or with `limitsCheckedThrough` `null` or before `E` → `The limits of {fund} are not checked through {E} yet.` Any other field → 400 `errors.parameters`, `unknown field.` The stored snapshot is `{ managedFundId, quarterEnd }`. A Closed fund is served. It may be asked for any number of times: each execution prints the breaches and the assessments as they are then. |
| R28 | **Which breaches, and generation.** The quarter of `E` runs from its first day `Q` to `E`. A breach is **of the quarter** when its group is `InvestmentPolicy`, it is not `Withdrawn`, its `firstDay` is on or before `E`, and it is `Open` or its `lastDay` is on or after `Q`. A breach of the group `PieRequirement` is in no report. The generator reads the fund, its fund update settings for the name of the scheme (fund-update R4), the breaches of the quarter with their current assessments, the checks of the quarter and the firm details of the Tenant ([customer-statement.md](customer-statement.md) R29), once, in one database transaction at SNAPSHOT. It makes the check of R27 again: a quarter end that is not checked → the execution is `Failed` with the kind `Refused` and the message of R27, and no file is written. It forms no figure of its own. Generation writes the result file and the status of its execution and nothing else. |
| R29 | **The document.** **Header**: the firm block; the words "Limit Breach Report", as the title; "{fund name} ({symbol})"; "Scheme: {schemeName}", or "Scheme: Not stated"; "For the quarter ended {E}"; "Made on {date} (UTC)". **"Breaches assessed as material"**: one sentence, "{firm} assessed {n} breaches of a limit of the investment policy of {fund}, on days of the quarter ended {E}, as material.", with "1 breach" for one and "no breach" for none; then, for each breach of the quarter whose current assessment is `Material`, by `firstDay` and then by its id, a block with nine rows in the order of regulation 96(2) (§11): "Date the manager became aware", `awareOn`; "Scheme and fund", the two names; "Nature and cause", the words of the limit and then the `cause`; "Net asset value on {firstDay}", `netAssetValueOnFirstDay` with the currency code, or "Not available", and under it "Scheme as a whole: not held"; "Why the breach is material", the `reason`; "First occurred and how long", "{firstDay}; continued for {days} days, to {lastDay}", or for an `Open` breach "{firstDay}; not corrected when this report was made"; "Steps to correct", `correctionSteps`; "Steps against a recurrence", `preventionSteps`; "Time frame for steps not yet taken", `timeframe`; each of the last three "Not stated" when `null`. A block with a `reportedOn` ends with "Reported on {reportedOn}." **"Other breaches of a limit in the quarter"**: a table of every other breach of the quarter, with the words of the limit, the first day, the last day or "Open", the days, and "Not material: {reason}" or "Not assessed"; or "None". **"Notes"**: the sentences of R30. The **words of a limit**: for a measured breach, "{category}: {firstMeasured}% of the assets on {firstDay}, {above \| below} the range of {min}% to {max}%; furthest from the range at {peakMeasured}%", with the words of a category of [portfolio-purpose.md](portfolio-purpose.md) R4; for a recorded breach, "{title} (recorded): {description}". Every day is printed as "8 May 2028". The document prints no Customer, no Account and no unit holder, and no statement that it is a report an Act asks for. |
| R30 | **Notes.** The codes of the table below that apply, in its order. |

The notes (R30). `{firm}` is the first line of the firm block, and `{fund}` the fund's name.

| Code | When | Sentence |
| --- | --- | --- |
| `DailyCheck` | Always | "The ranges of {fund} are checked for each day against the value of its assets that was stored for that day. A day is checked two days after it at the earliest." |
| `CalendarDays` | Always | "Periods are counted in calendar days." |
| `SchemeValue` | A breach is printed in full | "The system that made this document does not hold the net asset value of the scheme as a whole." |
| `Recorded` | A recorded breach is printed | "A breach marked \"recorded\" was entered by {firm}. The system did not measure it." |
| `NotAssessed` | A breach of the quarter is not assessed | "{n} breaches of the quarter have no assessment yet."; for one, "1 breach of the quarter has no assessment yet." |
| `ChecksIncomplete` | A mix line of a day of the quarter is `NotChecked` for `ValuationIncomplete`; `{n}` counts those days | "On {n} days of the quarter a range could not be checked, because the value of the fund left an asset out."; for one, "On 1 day of the quarter …" |
| `NoRanges` | No day of the quarter had a mix limit | "{firm} stated no range for {fund} in the quarter. Nothing was measured." |
| `PieRequirements` | The fund has tax settings | "This report is about the limits of the investment policy of {fund}. What a portfolio investment entity (PIE) must meet is not part of it." |

### 4.8 Reads

| ID | Rule |
| --- | --- |
| R31 | **The checks.** `GET /managed-funds/{id}/limit-checks` → list envelope of the checks of the fund, the latest day first: `{ date, complete, lineCount, outsideCount, notCheckedCount, unitsOnIssue, investorCount, largestInvestorPercent, unknownPercent }`. Optional `from` and `to` (days; not a date → 400 `errors.From` / `errors.To`; `from` after `to` → 400 `errors.From`) and `outsideOnly` (`true` / `false`; else 400 `errors.OutsideOnly`). `GET …/limit-checks/{date}` → the item of §8.1: the figures of R12, the target mix it read as `{ id, effectiveFrom }` or `null`, and `lines`, in the order `MixRange` by category as [portfolio-purpose.md](portfolio-purpose.md) R4 orders them, then `MinimumInvestors`, then `MaximumInvestorInterest`: `{ kind, group, category, measured, min, max, status, reason, breachId }`. The item also has `largeInvestors`, worked out on the read from the register at the end of that day: each Customer with `u × 100 ≥ 5 × U`, the largest first, as `{ customerId, customerName, kind, units, percent }`, with the Customer's name as it is now, `kind` the kind of holder of their due diligence record or `null` without one, and `percent` with 4 decimals. A day with no check, or not a date → 404 / 400 `errors.Date`. A fund with no unit → an empty page, and 404 for every item. |
| R32 | **The breaches.** `GET /managed-funds/{id}/limit-breaches` → list envelope, `Open` first, then by `firstDay`, the latest first, then by id: `{ id, source, group, kind, category, title, status, endReason, firstDay, lastDay, days, firstMeasured, lastMeasured, peakMeasured, min, max, foundAt, assessed, outcome, awareOn }`, with `outcome` and `awareOn` those of the current assessment or `null`. Optional filters: `status` (one or more of the three, comma-separated), `group`, `source`, `assessed` (`true` / `false`), and `from` and `to`, which keep the breaches that were outside on a day of that period; an unknown value → 400 `errors` at the parameter. `GET …/limit-breaches/{breachId}` → the item of §8.1: the fields of the list item, `description`, `netAssetValueOnFirstDay`, `currency`, `recordedBy`, `withdrawn` (`null` or `{ reason, by, at }`), `rowVersion`, and `assessments`, the newest first: `{ id, outcome, awareOn, cause, reason, correctionSteps, preventionSteps, timeframe, reportedOn, by, at, current }`, with a person as `{ id, name }`. |
| R33 | **The quarter ends of a PIE.** `GET /managed-funds/{id}/pie-requirements` → list envelope of the quarter ends of R20, the latest first: `{ quarterEnd, quarterStart, disregarded, state, requirements }`, with each requirement as `{ kind, breachId, title, status, measured, min, max, outcome, state, remedyBy }`: `kind` is `null` and `title` set for a recorded breach, and `status` and the measures are `null` for it. A fund with no tax settings, or with pending ones → an empty page. |
| R34 | **On the fund.** The item and the list item of a managed fund ([managed-funds.md](managed-funds.md) R8) gain `limitsCheckedThrough`, a date or `null`; `openLimitBreaches`, the number of `Open` breaches; `unassessedLimitBreaches`, the number of breaches that are not `Withdrawn` and not assessed; and `multiRatePieTo`, a date or `null`. The item also gains `pieRequirements`: `null`, or `{ quarterEnd, state }` of the latest quarter end of R20. The item of the tax settings ([fund-income.md](fund-income.md) R28) gains `multiRatePieTo`, `lastDayStatedBy`, `lastDayStatedAt` and `ended`. The two counts are how a page tells a person that something waits: the platform sends nothing. |
| R35 | **A read only.** R31 to R34 write nothing, take no lock and take no `Idempotency-Key`. Whoever may read a record sees every field of it. |

### 4.9 For later items, and what stays

| ID | Rule |
| --- | --- |
| R36 | **What later items rely on, and add.** A portal spec of this item adds the pages: the ranges on the form of a target mix, the checks of a fund with the lines of a day, the breaches with their assessments and the forms to record, end, withdraw and assess, the quarter ends of a PIE, the last PIE day on the tax settings, the form of the report, a count in the nav and a line on the Dashboard, and a seeded fund with ranges, a breach and enough unit holders for the investor requirements (roadmap P12). For the Adviser Portal it is [adviser-portal-fund-limits.md](../adviser-portal/adviser-portal-fund-limits.md) (accepted and landed 2027-01-01), with the form of a target mix in [adviser-portal-fund-update.md](../adviser-portal/adviser-portal-fund-update.md); the seed is [rich-seed-fund-tax.md](rich-seed-fund-tax.md) (accepted and landed 2027-01-02): twenty-five unit holders, three ranges, three measured breaches and a recorded one. Candidate MF15, classes, makes the investor requirements a matter of each class. Candidate MF20, the supervisor's login, reads the breaches and their assessments. A list of working days (roadmap Q23) would let the platform say when 5 working days have passed. A later kind of limit, reason of a line, end reason or outcome changes no record that is stored. |
| R37 | **Nothing else changes.** A unit price, a fund valuation, a fund charge accrual and a pricing error are as they were. A fund with no `multiRatePieTo` has the income, the attribution, the quarters and the tax years it had. A target mix with no range is read, printed and dated as before, and the figures of a fund update are as they were for every fund with no last PIE day. Nothing is posted to the ledger, no unit is issued or cancelled, and no line of a fund valuation is added. An order, an application and a redemption are entered, dealt and settled as before. The performance of an account and of a Customer is as it was. Period close gets no new bound. A fund with no unit, a Tenant with no fund and a Customer see no route answer differently, except the new fields that are `null` or 0. The simulator does not change. |

Policies: none new. The reads take `managed-funds.read`, the writes `managed-funds.manage`, the report the policies of its scope.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `MixLimitRange` | value (new, `src/Domain/ManagedFunds`) | `Min`, `Max`. On a row of `FundTargetInvestmentMix`, which gains the shape of R5: a range with both ends, `Min ≤ Percent ≤ Max`, and a `Percent` of 0 only with a range. `MixLimitsOf(mix)` gives the rows with a range |
| `PieRequirements` | static (new) | `MinimumInvestors` 20, `MaximumInvestorInterestPercent` 20, `AssociateInterestPercent` 5 (R6, R12). `IsDisregarded(quarterStart, multiRatePieFrom)` (R21) |
| `FundInvestorCount` | value (new) | `Of(registerLines, accountCustomers, day)` adds the units of each Customer and gives `UnitsOnIssue`, `InvestorCount`, the largest holding, the comparisons of R11 without rounding, and the investors at 5% or more (R11, R12, R31) |
| `FundLimitKind`, `FundLimitGroup`, `FundLimitStatus` | enums (new) | `MixRange`, `MinimumInvestors`, `MaximumInvestorInterest`; `InvestmentPolicy`, `PieRequirement`; `Inside`, `Outside`, `NotChecked` with the reasons `ValuationIncomplete`, `NoAssets`, `NoUnits` |
| `FundLimitCheck` | aggregate (new) | One per fund and day, with `FundLimitCheckLine`s and the figures of R12. `Of(day, fundValuation, mix, targetMix, investors, taxed)` forms the lines of R10 and R11. Never changed |
| `FundAssetMix` | value (MF11) | Called for the day of a check as it is for a quarter end (R10) |
| `FundLimitBreach` | aggregate (new) | The fields of R16 with `FundLimitBreachAssessment`s. `Open(line, check, netAssetValue, now)`, `Continue(line)`, `End(reason)`; `Record(...)`, `EndByPerson(lastDay, today)`, `Withdraw(reason, by, now)`; `Assess(...)` checks the outcome against the group (R15 to R18). `Days(today)`, `IsOfQuarter(quarterEnd)` (R28) |
| `PieQuarterEnds` | static (new) | `Of(checks, breaches, multiRatePieFrom, multiRatePieTo, limitsCheckedThrough)` gives the entries and the states of R20 to R22 |
| `FundTaxSettings` | aggregate (MF8) | Gains `MultiRatePieTo`, `StateLastDay(day, by, today)`, `HasEnded(today)` and `IsTaxedOn(day)` (R3, R24) |
| `ManagedFund` | aggregate (MF1) | Gains `LimitsCheckedThrough` (R8) |

Invariants:

- A fund has at most one check per day, the checks have no gap, and a stored check never changes (R8).
- A fund has at most one `Open` measured breach per kind and category (R15).
- A measured breach is opened and ended by a check only; a recorded breach by a person only (R15, R17).
- An assessment never changes, and its outcome is one of its breach's group (R18).
- `multiRatePieFrom ≤ multiRatePieTo`, and a last PIE day that has passed never changes (R24).
- No fund income, fund attribution or investor line is for a day after the last PIE day (R25).
- A row of a target mix has both ends of a range or neither (R5).

Domain events: none.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `FundLimitChecks` | add: `Id bigint`, `TenantId`, `ManagedFundId`, `CheckDate date`, `UnitsOnIssue decimal(28,8)`, `InvestorCount int`, `LargestInvestorPercent decimal(9,4) NULL`, `InvestorsAtFivePercent int`, `MixTotal decimal(18,4) NULL`, `UnknownPercent decimal(9,2) NULL`, `FundTargetInvestmentMixId NULL`, `Complete bit`, `ValuationRunId`, `CreatedAt` | PK `Id`. UQ `(TenantId, Id)`. UQ `(ManagedFundId, CheckDate)`. FK `(TenantId, ManagedFundId)` → `ManagedFunds`, `(TenantId, FundTargetInvestmentMixId)` → `FundTargetInvestmentMixes`, `(TenantId, ValuationRunId)` → `ValuationRuns` |
| `FundLimitCheckLines` | add: `Id bigint`, `TenantId`, `FundLimitCheckId`, `Kind tinyint`, `Category tinyint NULL`, `Measured decimal(9,4) NULL`, `MinValue int NULL`, `MaxValue int NULL`, `Status tinyint`, `Reason tinyint NULL`, `FundLimitBreachId NULL` | PK `Id`. FK `(TenantId, FundLimitCheckId)` → `FundLimitChecks`, `(TenantId, FundLimitBreachId)` → `FundLimitBreaches`. UQ `(FundLimitCheckId, Kind, Category)`. CHECK: a category only and always on `MixRange`; `Measured` is `NULL` only and always on `NotChecked`, which has a reason; a breach only on `Outside` |
| `FundLimitBreaches` | add: `Id`, `PublicId`, `TenantId`, `ManagedFundId`, `Source tinyint`, `LimitGroup tinyint`, `Kind tinyint NULL`, `Category tinyint NULL`, `Title nvarchar(200) NULL`, `Description nvarchar(2000) NULL`, `Status tinyint`, `EndReason tinyint NULL`, `FirstDay date`, `LastDay date NULL`, `MinValue int NULL`, `MaxValue int NULL`, `FirstMeasured`, `LastMeasured`, `PeakMeasured`, `PeakDistance` (each `decimal(9,4) NULL`), `NetAssetValueOnFirstDay decimal(18,4) NULL`, `FoundAt`, `RecordedByUserId NULL`, `RecordedByName nvarchar(200) NULL`, `WithdrawnReason nvarchar(500) NULL`, `WithdrawnByUserId NULL`, `WithdrawnByName nvarchar(200) NULL`, `WithdrawnAt NULL`, `RowVersion` | PK `Id`. UQ `PublicId`. UQ `(TenantId, Id)`. FK `(TenantId, ManagedFundId)` → `ManagedFunds`, the two person columns → `Users`. A filtered unique index on `(ManagedFundId, Kind, Category)` where `Source` is `Measured` and `Status` is `Open`: one open breach per key. Index `(ManagedFundId, Status, FirstDay)`. CHECK: a measured breach has a kind, its measures and no title; a recorded one has a title, a description, a person and no kind; `LastDay >= FirstDay`; an end reason only and always on `Ended`; the four columns of a withdrawal are set together and only on `Withdrawn` |
| `FundLimitBreachAssessments` | add: `Id`, `PublicId`, `TenantId`, `FundLimitBreachId`, `Outcome tinyint`, `AwareOn date`, `Cause nvarchar(2000)`, `Reason nvarchar(2000)`, `CorrectionSteps nvarchar(2000) NULL`, `PreventionSteps nvarchar(2000) NULL`, `Timeframe nvarchar(500) NULL`, `ReportedOn date NULL`, `AssessedByUserId`, `AssessedByName nvarchar(200)`, `AssessedAt` | PK `Id`. UQ `PublicId`. FK `(TenantId, FundLimitBreachId)` → `FundLimitBreaches`, `(TenantId, AssessedByUserId)` → `Users`. Index `(FundLimitBreachId, Id)`. CHECK `ReportedOn >= AwareOn` |
| `FundTargetInvestmentMixRows` | alter: add `MinPercent tinyint NULL`, `MaxPercent tinyint NULL` | CHECK replaced: `PercentValue` from 0 to 100; the two ends are set together, each at most 100, with `MinPercent <= PercentValue <= MaxPercent`; a `PercentValue` of 0 only with a range |
| `FundTaxSettings` | alter: add `MultiRatePieTo date NULL`, `LastDayStatedByUserId NULL`, `LastDayStatedByName nvarchar(200) NULL`, `LastDayStatedAt NULL` | FK `(TenantId, LastDayStatedByUserId)` → `Users`. CHECK `MultiRatePieTo >= MultiRatePieFrom`; the three columns of the person are set with the day |
| `ManagedFunds` | alter: add `LimitsCheckedThrough date NULL` | — |
| `ValuationRuns` | alter: add `FundLimitChecks`, `FundLimitBreachesOpened`, `FundLimitBreachesEnded`, each `int NOT NULL DEFAULT 0` | CHECK each `>= 0` |
| `Reports` | insert one row | The catalog row of R26, with its PublicId |

Script: `database/schema/0114_fund_limits.sql`, or the next free number when it is built. It grants no report: the demo firm is granted the reports of `DemoCatalog.ReportCodes`, and `limit-breach-report` joins that list (§9.1). No table holds a quarter end of a PIE or a count of days. That an assessment's outcome is one of its breach's group is held by the Domain and by a test, not by a CHECK.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `AddFundTargetInvestmentMix`, `ChangeFundTargetInvestmentMix` (existing) | as before | R5 |
| Query | `GetFundTargetInvestmentMixes`, `GetFundTargetInvestmentMixById` (existing) | `min` and `max` on a row | R5 |
| Service | `FundLimitStep` (new): the step of the valuation run, with `FundLimitCheckReader`, which reads what R9 names for a day | the three counts | R8 to R13, R15, R16 |
| Query | `GetFundLimitChecks`, `GetFundLimitCheckByDate` (new) | list envelope, item | R1, R31 |
| Command | `RecordFundLimitBreach`, `EndFundLimitBreach`, `WithdrawFundLimitBreach` (new) | `{ id }`, none | R1, R17 |
| Command | `AssessFundLimitBreach` (new) | `{ id }` | R1, R18 |
| Query | `GetFundLimitBreaches`, `GetFundLimitBreachById` (new) | list envelope, item | R1, R32 |
| Query | `GetFundPieRequirements` (new) | list envelope | R1, R20 to R22, R33 |
| Command | `StateFundLastPieDay` (new) | none | R1, R24 |
| Service | `WorkOutFundIncome`, `AttributeFundIncome`, `WorkOutFundTaxQuarter`, `FundTaxYear` (existing) | stop at the last PIE day | R25 |
| Service | `FundReturn`, `FundUpdateQuarter`, `FundUpdateFigures` (existing) | the earlier of a last day and the last PIE day; the note `TaxTo` | R25 |
| Service | `LimitBreachReportRequests`, `LimitBreachReport`, `LimitBreachPdf`, `LimitBreachReportGenerator` (new) | the PDF | R26 to R30 |
| Query | `GetManagedFunds`, `GetManagedFundById`, `GetFundTaxSettings` (existing) | the new fields | R34 |

Folders: `src/Application/ManagedFunds/Limits/` and `src/Application/Reports/LimitBreach/`. The feature partition is `ManagedFunds`.

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| POST, PUT | `/managed-funds/{id}/target-investment-mixes`, `…/{mixId}` (existing) | `managed-funds.manage` | as before, with `min` and `max` | 400 / 401 / 403 / 404 / 409 |
| GET | `/managed-funds/{id}/limit-checks`, `…/{date}` | `managed-funds.read` | 200 envelope, item | 400 / 401 / 403 / 404 |
| GET | `/managed-funds/{id}/limit-breaches`, `…/{breachId}` | `managed-funds.read` | 200 envelope, item | 400 / 401 / 403 / 404 |
| POST | `/managed-funds/{id}/limit-breaches` | `managed-funds.manage` | 201 `{ id }` | 400 / 401 / 403 / 404 |
| POST | `/managed-funds/{id}/limit-breaches/{breachId}/end` | `managed-funds.manage` | 204 | 400 / 401 / 403 / 404 / 409 |
| POST | `/managed-funds/{id}/limit-breaches/{breachId}/withdraw` | `managed-funds.manage` | 204 | 400 / 401 / 403 / 404 / 409 |
| POST | `/managed-funds/{id}/limit-breaches/{breachId}/assessments` | `managed-funds.manage` | 201 `{ id }` | 400 / 401 / 403 / 404 |
| GET | `/managed-funds/{id}/pie-requirements` | `managed-funds.read` | 200 envelope | 400 / 401 / 403 / 404 |
| PUT | `/managed-funds/{id}/tax-settings/last-day` | `managed-funds.manage` | 204 | 400 / 401 / 403 / 404 / 409 |
| POST | `/reports/request` (existing) | `reports.tenant.create` | 202 `{ id }` | 400 / 401 / 403 / 404 |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20 max 100.

No BFF allow-list changes: the new routes are under `/managed-funds` and `/reports`, which the Adviser Portal BFF proxies today. The pages that call them are those of [adviser-portal-fund-limits.md](../adviser-portal/adviser-portal-fund-limits.md) (accepted and landed 2027-01-01).

### 8.1 Bodies

A target investment mix with ranges (`POST /managed-funds/{id}/target-investment-mixes`):

```json
{
  "effectiveFrom": "2028-04-17",
  "rows": [
    { "category": "CashAndCashEquivalents", "percent": 10, "min": 5, "max": 20 },
    { "category": "InternationalFixedInterest", "percent": 5, "min": 0, "max": 10 },
    { "category": "AustralasianEquities", "percent": 45, "min": 35, "max": 50 },
    { "category": "InternationalEquities", "percent": 30, "min": 20, "max": 40 },
    { "category": "ListedProperty", "percent": 10, "min": 5, "max": 15 },
    { "category": "Other", "percent": 0, "min": 0, "max": 2 }
  ]
}
```

The check of a day (`GET /managed-funds/{id}/limit-checks/2028-05-08`), with four of its eight lines:

```json
{
  "managedFundId": "…",
  "date": "2028-05-08",
  "complete": true,
  "unitsOnIssue": 812400.0000,
  "investorCount": 9,
  "largestInvestorPercent": 49.2206,
  "investorsAtFivePercent": 4,
  "mixTotal": 872640.00,
  "unknownPercent": 0.00,
  "targetMix": { "id": "…", "effectiveFrom": "2028-04-17" },
  "lines": [
    { "kind": "MixRange", "group": "InvestmentPolicy", "category": "CashAndCashEquivalents", "measured": 12.22, "min": 5, "max": 20, "status": "Inside", "reason": null, "breachId": null },
    { "kind": "MixRange", "group": "InvestmentPolicy", "category": "AustralasianEquities", "measured": 50.19, "min": 35, "max": 50, "status": "Outside", "reason": null, "breachId": "…" },
    { "kind": "MinimumInvestors", "group": "PieRequirement", "category": null, "measured": 9, "min": 20, "max": null, "status": "Outside", "reason": null, "breachId": "…" },
    { "kind": "MaximumInvestorInterest", "group": "PieRequirement", "category": null, "measured": 49.2206, "min": null, "max": 20, "status": "Outside", "reason": null, "breachId": "…" }
  ],
  "largeInvestors": [
    { "customerId": "…", "customerName": "A", "kind": "Individual", "units": 399868.2100, "percent": 49.2206 }
  ]
}
```

The figures of the investors in this body are an illustration: §1.1 gives the units of the fund on four days only.

A breach (`GET /managed-funds/{id}/limit-breaches/{breachId}`):

```json
{
  "id": "…",
  "source": "Measured",
  "group": "InvestmentPolicy",
  "kind": "MixRange",
  "category": "AustralasianEquities",
  "title": null,
  "description": null,
  "status": "Ended",
  "endReason": "BackInside",
  "firstDay": "2028-05-08",
  "lastDay": "2028-05-11",
  "days": 4,
  "firstMeasured": 50.19,
  "lastMeasured": 50.53,
  "peakMeasured": 50.70,
  "min": 35,
  "max": 50,
  "netAssetValueOnFirstDay": 871159.75,
  "currency": "NZD",
  "foundAt": "2028-05-10T02:31:07Z",
  "recordedBy": null,
  "withdrawn": null,
  "assessed": true,
  "outcome": "Material",
  "awareOn": "2028-05-10",
  "assessments": [
    {
      "id": "…",
      "outcome": "Material",
      "awareOn": "2028-05-10",
      "cause": "KORU rose by 3.5% in four days.",
      "reason": "The fund was above its range for Australasian equities for four days.",
      "correctionSteps": "2,000 KORU shares were sold on 12 May 2028.",
      "preventionSteps": "The holding is reviewed when it is within one percentage point of the range.",
      "timeframe": null,
      "reportedOn": null,
      "by": { "id": "…", "name": "Alex Admin" },
      "at": "2028-05-15T01:12:40Z",
      "current": true
    }
  ],
  "rowVersion": "…"
}
```

A recorded breach (`POST /managed-funds/{id}/limit-breaches`): `{ "group": "PieRequirement", "title": "Shareholding in KORU Limited above 20%", "description": "…", "firstDay": "2028-05-02" }`. Its end: `{ "lastDay": "2028-05-19", "rowVersion": "…" }`. Its withdrawal: `{ "reason": "…", "rowVersion": "…" }`.

A quarter end of a PIE (an item of `GET /managed-funds/{id}/pie-requirements`):

```json
{
  "quarterEnd": "2028-09-30",
  "quarterStart": "2028-07-01",
  "disregarded": false,
  "state": "FirstQuarter",
  "requirements": [
    { "kind": "MinimumInvestors", "breachId": null, "title": null, "status": "Inside", "measured": 22, "min": 20, "max": null, "outcome": null, "state": "Met", "remedyBy": null },
    { "kind": "MaximumInvestorInterest", "breachId": "…", "title": null, "status": "Outside", "measured": 21.4054, "min": null, "max": 20, "outcome": null, "state": "FirstQuarter", "remedyBy": "2028-12-31" }
  ]
}
```

The last PIE day (`PUT /managed-funds/{id}/tax-settings/last-day`): `{ "multiRatePieTo": "2029-03-31", "rowVersion": "…" }`.

### 8.2 Errors

One problem code is added: `fund_tax_settings_ended` (409). `stale_row_version`, `target_investment_mix_in_effect` and `disabled` are used as they are. Every other refusal is ordinary validation (400 with `errors`).

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| An Adviser or a Customer on a route under `/managed-funds`; a ComplianceOfficer or a SystemAdmin on a write; anyone but a TenantAdmin on a request of the report | 403 |
| A fund of another Tenant or unknown; a breach of another fund; a day with no check; the last PIE day of a fund with no tax settings | 404 |
| A range with one end, outside 0 to 100, or not around its `percent`; a `percent` of 0 with no range | 400 `errors.Rows` |
| A recorded breach with a `firstDay` before the fund's start day or after today; an end with a `lastDay` before `firstDay` or after today | 400 `errors.FirstDay`, `errors.LastDay` |
| An end or a withdrawal of a measured breach; an end of a breach that is not `Open`; an assessment of a `Withdrawn` breach | 400 under the empty `errors` key |
| An assessment with an outcome of the other group, an `awareOn` outside `firstDay` to today, a `reportedOn` before `awareOn`, or a text outside its shape | 400 `errors` at the field |
| A last PIE day that is missing from the body, before today or before `multiRatePieFrom` | 400 `errors.MultiRatePieTo` |
| A create, a change or a delete of tax settings that have ended, or a write of their last day | 409 `fund_tax_settings_ended` |
| A stale `rowVersion` on a breach or on the tax settings | 409 `stale_row_version` |
| A request of the report for a quarter that is not checked | 400 `errors.quarterEnd` |
| A write of the last PIE day for a Closed fund | 400 under the empty `errors` key |

Cross-tenant or wrong-collection id → **404**, not 403.

---

## 9. UI

None in this slice. The pages are [adviser-portal-fund-limits.md](../adviser-portal/adviser-portal-fund-limits.md) (accepted and landed 2027-01-01), a portal spec of this item (roadmap §9.1): what R36 lists. With that file the Reports page has the form of the Limit Breach Report and the page of a fund reads the new fields. What a SystemAdmin reads, the three counts of a valuation run and the open and the unassessed limit breaches of a fund, is [back-office-fund-tax.md](../backoffice/back-office-fund-tax.md) (accepted and landed 2027-01-02).

Pages that exist show what they already show. The form of a target investment mix, with the range of each row, is in [adviser-portal-fund-update.md](../adviser-portal/adviser-portal-fund-update.md) (UP30 to UP32; accepted and landed 2027-01-01). The Reports page of the Adviser Portal lists the Limit Breach Report when it is granted, with "parameters not available in this version" and no form. The page of a fund ignores the new fields.

### 9.1 Seeds and hosting

- No change to `webapi --seed-demo`, `TestSeed`, the Development smoke seed or the rich seed, except the catalog row, which the script inserts, and its code in `DemoCatalog.ReportCodes`, by which the seeds grant it. The seeded fund has a unit, five accounts that hold units, no tax settings and no target mix: the first run after the deploy stores a check with no line for each of its days, and it has no breach. [rich-seed-fund-tax.md](rich-seed-fund-tax.md) gives it tax settings, ranges, breaches and the larger register of roadmap P12 (accepted and landed 2027-01-02).
- The script of §6 runs with the schema applicator on the next start of `webapi` or `worker`.
- No setting of a host, no AppHost resource, no secret, no job and no queue. The daily job `valuation-run` runs the limit step; the queue `reports` generates the document.
- The simulator does not change.

---

## 10. Tests

What is tested, and where, is in §13. The feature partition is `ManagedFunds`. The change touches the valuation run and the report pipeline, so the partitions `Valuations` and `Reports` run with it. The simulator and the portals do not change.

The example of §1.1 is in the future. The Domain tests hold its figures as they stand, and so do the unit tests of the report. The functional tests replay the week of 8 May 2028 on `FundLimitWorld`, five years early, with real runs of 2023-05-05 to 2023-05-12: days with the same weekdays. Two Customers hold its units there, so a holding of the example has other shares. The quarter ends of a PIE are replayed six years early on checks that are stored through the Domain, because a run of every day of a year takes too long, and the last PIE day on `FundTaxWorld` of MF9.

---

## 11. Locked in this spec

No new ADR. A fund limit check is one more stored result that [ADR 0022](../adr/0022-derived-cost-restated-in-place.md) rule 14 keeps as written; the ADR gets a pointer. [ADR 0013](../adr/0013-roles-authorization-single-user-table.md) is not touched: no role and no permission is added.

| Item | Lock |
| --- | --- |
| A range | `min` and `max` on a row of a target investment mix, whole percentages around the row's `percent`; dated with its row, never changed once in effect |
| What is measured | The share of each asset category that has a range, against the mix of fund-update R23; the number of investors against 20; the largest investor's share of the units against 20%. Nothing else |
| An investor | A Customer, over every Account |
| The check | One stored record per fund and day from the start day through `dealtThrough`, with a line per limit; never changed |
| The step | Last in step 2 of the valuation run, after the attribution |
| A breach stops | Nothing |
| A measured breach | One per fund, kind and category while it is open; opened, continued and ended by a check; a day that could not be checked leaves it |
| A recorded breach | By a TenantAdmin, for what the platform does not measure; ended by a person; withdrawn, never deleted |
| An assessment | By one TenantAdmin, any number of times, each kept; `Material` or `NotMaterial` for an investment policy limit, `RequirementNotMet` or `ExceptionApplies` for a PIE requirement |
| Days | Calendar days; no working day is counted |
| The quarter ends of a PIE | Worked out on the read; a quarter that starts within 6 months and a day of `multiRatePieFrom` is disregarded; a failure on two quarter ends in a row reads `NotRemedied` and changes nothing |
| The last PIE day | One day on the tax settings, today or later, changed until it has passed; it ends the income, the attribution, the quarters and the investor lines |
| The report | `limit-breach-report`, scope `Tenant`, by request only, for a fund and a quarter end; the investment policy limits only; a material breach under the nine headings of regulation 96 |
| Script | One: four tables, columns on four more and one catalog row |
| Permissions, Transaction types, postings, events, ports, jobs, pages, seeds | None |

### What was read for this spec

Read on 2026-12-29, from the local copies in `laws/` (roadmap §11): the Income Tax Act 2007 as at 4 September 2026 (S1), the Financial Markets Conduct Act 2013 as at 2 November 2026 (S3), the Financial Markets Conduct Regulations 2014 as at 1 July 2026 (S4), the regulator's information sheet on limit breaks of February 2015 (S10), in full, and one explanatory note of its standard conditions of April 2024 (S8); and two sources fetched on that day and added to `laws/`: the regulator's guidance note "Statements of Investment Policy and Objectives under the FMC Act" of November 2014 (S19), its section 3 on the investment strategy and its section 4, and its guidance note "Governance under Part 4 of the FMC Act" of September 2014 (S20), which was not read beyond its contents. The platform administers and the firm manages (roadmap P1): what a limit of a fund is, whether a breach is material and whether a fund is a PIE are the manager's to say.

| What this spec does | What was read |
| --- | --- |
| A range per asset category is the limit that is measured (R4, R5) | Section 164(1) of the Act: a statement of investment policy and objectives provides for "(a) the nature or type of investments that may be made, and any limits on those; and (b) any limits on the proportion of each type of asset invested in". S19: "Benchmark asset allocation ranges specify the minimum and maximum limits for each asset class", and the benchmark asset allocation "should be consistent with the 'target asset allocation' in the PDS and fund update". S10: "your stated benchmark asset allocation ranges, and other investment limits, effectively act as the limits of your investment approach. Investments outside of these ranges would constitute a limit break that you may need to report" |
| A target mix with no range is no limit (R5) | Section 164(2): "if there are no limits on a matter referred to in subsection (1)(a) or (b), the statement ... must clearly disclose that fact" |
| Other limits are a person's (R7, R17) | S19: a statement lists permitted investments for each asset class and "any investments or classes of investment that are expressly prohibited"; it has a rebalancing policy with "the process and timing for monitoring the actual asset allocation in relation to the benchmark asset allocation ranges" |
| A breach, and the firm's word on whether it is material (R15, R18, R19) | Section 167(1): the section applies "if, under the scheme's statement of investment policy and objectives, there is a material breach of any limits on either of the following (a limit break): (a) the nature or type of investments that may be made; or (b) the proportion of each type of assets that may be invested in". Section 167(3): material "in accordance with the frameworks and methodologies specified in notices issued by the FMA ... (if any)". S10: "There is no definitive test of materiality, and we do not consider it necessary at this stage to issue frameworks or methodologies about materiality", with seven factors, the size of the breach, how long it went on and how quickly it was put right among them, and "The obligation to determine materiality and report a material limit break remains with the manager" |
| The day the firm became aware, and no working day counted (R18, R19) | Regulation 94(1): a report when "the limit break is not corrected within 5 working days after the date that the manager becomes aware of the limit break", "as soon as practicable after the expiry of the 5-working-day period". Regulation 95(1): a report "within 10 working days after the expiry of each quarter of each year", which "(a) state[s] whether there have been any limit breaks in the previous quarter to which section 167 of the Act applies; and (b) if so, contain[s] the information specified in regulation 96" |
| The nine rows of a material breach (R29) | Regulation 96(2)(a) to (i), in full: the date the manager became aware; "the name of the registered scheme affected and the name of any fund within that scheme"; "the nature and cause of the limit break (the type of limit break)"; "the net asset value of the scheme property in the registered scheme as a whole and in respect of any fund ... (as at the date the limit break first occurred)"; "the reasons why the limit break is material"; "the date on which the limit break first occurred and the period for which the limit break continued before it was corrected (or whether the limit break remains uncorrected at the time of the report)"; the steps to correct it; the steps "to minimise risk of a recurrence ... or to ensure early notification and correction"; and the time frame for steps not yet taken |
| `reportedOn`, and breaches that were put right in time (R18, R29) | Regulation 96(4): a quarterly report need not repeat what an earlier report gave if it "states the date of the report in which the information was previously provided". S10: breaks "rectified within the five-working-day period ... should still be set out in the quarterly report" |
| A check does not replace the firm's own monitoring (R7, R14) | S8, the explanatory note on monitoring: "your SIPO monitoring procedures and controls continue to enable you to identify limit breaks and effectively minimise, and manage, the risks of limit breaks occurring" |
| At least 20 investors (R6, R11) | Section HM 14(1) of the Income Tax Act: "If the entity is not a listed PIE, each investor class must include 20 or more persons" |
| None above 20% (R6, R11) | Section HM 15(1): "An investor in an investor class must not hold more than 20% of the total investor interests in the class" |
| Associates, and the 5% of the list (R7, R12, R31) | Section HM 16: "if a person is associated with an investor, the person and the investor are treated as 1 person, but only if both the person and the investor hold an investor interest of 5% or more" |
| Exceptions are a person's: `ExceptionApplies` (R18, R22) | Sections HM 21 to HM 23: the two requirements do not apply to an investor or a class listed in schedule 29, to a charity, to a foreign PIE equivalent, or to a class that "treating the class as a unit trust ... would meet the requirements of 1 or more of paragraphs (a) and (c) to (e) of the definition of public unit trust"; section YA 1, that definition, in full: among its tests, 100 or more unit holders, or fewer when the trust "could reasonably be regarded as a widely-held investment vehicle for direct investment by members of the public" |
| No check of the types of investment and of income (R7) | Section HM 11(1): 90% or more of the assets by value must be "(a) an interest in land: (b) a financial arrangement: (c) an excepted financial arrangement: (d) a right or option" in them. Section EW 5(13): "A share, or an option to acquire or to dispose of shares, is an excepted financial arrangement". Section HM 12(1): 90% or more of the income is from such property and is a dividend, income under the financial arrangements rules, "an amount derived from the disposal of property referred to in section HM 11", FIF income and the like. A fund of the platform holds listed shares and cash at a bank only (roadmap Q17) |
| No check of a shareholding (R7) | Section HM 13(2): an investment in a company "must not carry voting interests or market value interests of more than 20%"; (5): the cap "can be exceeded if the total market value of all investments where the cap is exceeded is not more than 10% of the market value of the total investments of the entity" |
| The quarter ends, `FirstQuarter` and `NotRemedied` (R20 to R22) | Section HM 25(1): "An entity loses PIE status if,— (a) on the last day of a quarter (the first quarter),— (i) the entity no longer meets a requirement of sections HM 11 to HM 13; or (ii) an investor class of the entity no longer meets a requirement of sections HM 13 to HM 15; and (b) the failure to meet the requirements— (i) is significant and is within the control of the entity: (ii) is not remedied by the last day of the next quarter (the second quarter)". Section YA 1: a quarter is "a period of 3 consecutive calendar months that ends with the last day of March, June, September, or December" |
| A disregarded quarter (R21) | Section HM 25(3)(a): subsection (1) does not apply if "the start of the first quarter would be within 6 months plus 1 day of the date on which the entity becomes a PIE, or the investor class is formed" |
| The firm decides the day, and the platform takes no day in the past (R23, R24) | Section HM 25(2): "The date of loss of PIE status is— (a) when subsection (1)(b)(i) applies, the first day of the second quarter: (b) when subsection (1)(b)(i) does not apply, the first day of the third quarter". Section HM 24: a status is lost immediately for residence, the nature of the entity and the rights to proceeds. Section HM 29 with section HM 72(3): a fund may cancel its status by a notice to the Commissioner, from the latest of three dates. Section HM 7: to be a PIE an entity must "maintain the requirements" and "not lose PIE status under the exit rules" |

Not read for this spec: subpart YB of the Income Tax Act, which says who is associated with whom; schedule 29; sections HM 9, HM 10, HM 10B and HM 18 to HM 20, the last of which keeps a fund that lost its status from being a PIE again for 5 years, beyond their headings; what the Act asks of a fund, and gives its investors, on the day it stops being a PIE; whether Inland Revenue's guide (S5) says more of these tests than the Act, since its Parts 1 and 2 are still not read; section 147 of the Financial Markets Conduct Act, which regulation 95 serves, and where the Act defines a working day; regulation 95A, on a restricted scheme, beyond its text; S19 outside its sections 3 and 4, and the consultation paper "SIPOs and Limit Breaks" of August 2014 that it names; S20; the regulator's guide on liquidity risk management. Amendments made after the versions of the local copies were not checked.

Two web searches on 2026-12-29 looked for a framework or methodology notice of the regulator on limit breaks (section 167(3)). They found none. S8 says that the regulator "consulted on a proposed framework and methodology concerning when limit breaks must be considered to be material" and "published guidance on this issue in early 2015": that guidance is S10, which says that no framework was needed.

Nothing read says how a holder with several accounts, or several holders of one account, are counted; on what base a range of an investment policy is measured, the assets or the net asset value; on which day a breach "first occurred" when it is found from values of the end of a day; or how "within 6 months plus 1 day" treats a quarter that started before the fund became a PIE. One Customer as one investor, the assets of the mix as the base, the first day whose check reads `Outside`, and every quarter that starts on or before that day as disregarded are the platform's readings.

### Points confirmed

Confirmed on 2026-12-29, every one as recommended. Each point states the recommendation, written into the rules above, and the alternative. Points 1 to 3 are the item's "Also decide".

1. **A breach stops nothing** (R14; roadmap MF12). Recommended, as the roadmap has it and as advice-roadmap P5: a mark, and the order is still placed. Alternative: a warning on an order of a fund account that would take a category outside its range, which needs the mix before every order.
2. **A shareholding above 20% of a company is left to a person, who records a breach** (R7, R17). Recommended, as the roadmap has it: the platform holds no number of shares on issue. Alternative: a field on an Instrument for the shares on issue, typed by a person, and a fourth kind of line.
3. **The quarter ends of a PIE are a read, with the first six months and a day disregarded, and a second failure in a row reads `NotRemedied` and changes nothing** (R20 to R23). Recommended. Alternative: the platform writes the last PIE day itself on a `NotRemedied` quarter end, which decides for the firm what section HM 25(1)(b) leaves to judgement.
4. **The types of investment and of income are not checked** (R7). Recommended: every asset a fund of the platform may hold is of a type that sections HM 11 and HM 12 name, so the line would read 100% on every day. It refines the roadmap, which lists "90% of the assets in the allowed types" among the checks. Alternative: a line that reads the share of cash and valued holdings in the assets.
5. **The range is on the row of the target investment mix, and a row may have a percentage of 0 with a range** (R5). Recommended: one setting, as the roadmap asks, and a category the fund may hold a little of has a limit. It changes the shape of fund-update R7. Alternative: a table of limits of its own, dated beside the target mix.
6. **Only a row with a range is checked, and `Unknown` opens no breach** (R5, R10, R12). Recommended: a firm that wants a cap on a category adds a row for it. Alternative: every category with no row has the range 0 to 0, which the money a fund is owed (`Other`) would break on most days.
7. **The mix of a day is the mix of fund-update R23, with its two decimals and its base, the assets** (R10). Recommended: one function, as MF11 left it. Alternative: shares of the net asset value, which is what a statement of investment policy may mean.
8. **A mix line is not checked on a day whose fund valuation is not complete** (R10). Recommended: a share of a wrong whole would open or end a breach by mistake. Alternative: measure what there is, and mark the line.
9. **The two numbers of the investor requirements are constants** (R6). Recommended: they are the Act's, as the rates of fund-tax R7 are. Alternative: settings of a fund, as roadmap P7 has the rules of the governing document.
10. **An investor is a Customer, over every Account** (R3, R11). Recommended: the Act counts persons. The tax of a fund stays per Account. Alternative: an Account, as the register has it.
11. **The largest share is compared without rounding** (R11). Recommended: "more than 20%" has no tolerance. Alternative: the share with 2 decimals, as the mix.
12. **The investor lines are stored only for a day the fund is taxed, and the counts for every day** (R11, R12). Recommended: a firm that plans to state a fund as a PIE sees its numbers first. Alternative: no count before the fund is taxed.
13. **A check is stored for every day from the fund's start day, once, and never worked out again** (R8). Recommended: a breach has a first day that does not move, and the asset categories have no history. Alternative: worked out on the read, as the figures of a fund update are, with no stored breach.
14. **The limit step is last in step 2 of the valuation run, through `dealtThrough`** (R13). Recommended: the register of a day is final when the day is dealt. Alternative: a job of its own.
15. **One open breach per limit; a day that could not be checked leaves it open; a limit that goes away ends it** (R15). Recommended. Alternative: a day that could not be checked ends it.
16. **A person may record a breach, end it and withdraw it** (R17). Recommended: the report of a quarter would otherwise lack every breach that the platform cannot measure. Alternative: only what the platform measures.
17. **One TenantAdmin assesses a breach, any number of times, and each assessment is kept** (R18). Recommended: nothing moves by it, and what a firm said first is a record. Alternative: a second TenantAdmin approves the outcome, as for a pricing error; or one assessment that is written in place.
18. **Two outcomes per group** (R18, R19). Recommended: "material" is the question of the Financial Markets Conduct Act, and "does an exception apply" the one of the Income Tax Act. Alternative: `Material` and `NotMaterial` for both.
19. **No threshold of materiality** (R19). Recommended: the regulator gives factors and no number, and none was found. Alternative: a setting of the fund, a number of percentage points or of days, as the 0.30% of a pricing error.
20. **Calendar days, and no working day** (R16, R19; roadmap Q23). Recommended, as MF11 confirmed it. Alternative: the list of working days of regulation 56(5), and a due day for the 5 and the 10.
21. **The last PIE day is today or a day to come, and may be changed until it has passed** (R24). Recommended: no stored income is then for a day after it. A loss of status from a past day, which section HM 25(2)(a) can give, is the firm's to put right. Alternative: any day after the last attributed day.
22. **After the last PIE day the fund has no way back** (R24). Recommended: section HM 20 has a rule of 5 years that was not read. Alternative: a second `multiRatePieFrom`.
23. **The last quarter ends on the last PIE day and is applied as any quarter** (R25). Recommended. Alternative: the tax of the last quarter is left to the firm.
24. **The report is of a fund and a quarter, and prints the investment policy limits only** (R26 to R29). Recommended: regulation 96 is about those. Alternative: a section for the requirements of a PIE on the quarter end.
25. **A breach that is not material, or not assessed, is in the report as a row of a table** (R29). Recommended: the firm sees what it has not decided before it sends anything. Alternative: only the material ones.
26. **No report of one breach** (R26). Recommended: the document of regulation 94 has the same nine rows, and the firm can ask for the report of the quarter once it has ended. Alternative: a second set of parameters, a fund and a breach.
27. **The net asset value of the scheme is printed as not held** (R29). Recommended. Alternative: the sum over the funds of the Tenant that state the same `schemeName`.
28. **Two counts on the fund, and no notice to a person** (R34). Recommended, as MF6 decided for a held price. Alternative: an email to the TenantAdmins when a breach opens.
29. **No new permission** (R1). Recommended. Alternative: a permission for the assessment.
30. **The words** (R3; roadmap Q24). Recommended: fund limit, fund limit check, limit breach, assessment, PIE requirement, last PIE day; the report is the Limit Breach Report. "Breach" and not "break", since the glossary has **break** for a reconciliation item and the Act uses "limit break" for a breach that is material. Alternative: "excursion" for the stretch of days, and "limit break" for one assessed as material.
31. **One spec for MF12, with no page and no seed** (§9). Recommended. Alternative: the last PIE day in a spec of its own.

Seven glossary terms are new, in [glossary.md](../glossary.md): **Fund limit**, **Fund limit check**, **Limit breach**, **Limit breach assessment**, **PIE requirement**, **Last PIE day** and **Limit Breach Report**.

### Found while writing

- **The fund of the worked examples fails both investor requirements.** The `North Balanced Fund` of MF9 has five unit holders, and one holds 40%. Its first three quarter ends are disregarded.
- **Section HM 25 has two dates of loss.** The roadmap's summary gives one. When a failure "is significant and is within the control of the entity" the status ends on the first day of the second quarter, which is a day in the past when the second quarter end is reached. The platform takes no last PIE day in the past (point 21).
- **The roadmap lists an investment test that would always pass** (point 4). It also leaves out section HM 12, the types of income, which is in the same position.
- **A range cannot be added to a row in effect.** A firm with a target mix writes a new row for a day to come, with the same percentages and the ranges.
- **A first row with ranges does not reach the days that are already checked.** It holds from the fund's first day for a document (fund-update R7), and a stored check stays as written.
- **`Unknown` can hide a breach.** An Instrument that nobody categorised is in no category, so every measured share is of a whole that includes it. The check gives its share.
- **Money that the fund is owed is `Other`.** A fund with a range for `Other` is measured with its dividends that have gone ex in it.
- **The firm learns of a breach two days after its first day**, as it learns the price. `awareOn` may be earlier than `foundAt`: a firm may know from its own records.
- **A breach that passes from below its range to above it stays one breach.** `peakMeasured` is the furthest point, on either side.
- **A day that could not be checked is not counted as outside**, and `lastDay` does not move on it. A breach can so read fewer days than it lasted.
- **A Customer with two Accounts is one investor and two unit holders for tax.**
- **A later assessment changes what a past quarter end reads**, and what a report of a past quarter prints. The PDF keeps what it printed.
- **Regulation 95 asks for a report of a scheme, and for a statement when there was no limit break.** The platform makes a document per fund, and its first sentence is that statement.
- **Regulation 96(2)(d) asks for the net asset value of the scheme.** The platform does not hold it (point 27).
- **The rate that an Account reads for a fund is still shown after the last PIE day** ([fund-tax.md](fund-tax.md) R37), though no tax follows.
- **A unit holder gets no notice that the fund stopped being a PIE.** The Fund Tax Statement of the year is made once the last quarter is applied, which is then before 31 March.
- **The seeded fund has five accounts that hold units.** It has no tax settings, so no investor line. Roadmap P12 gives the larger register to this item; with no page in this slice it goes to the portal spec.
- **The first run after the deploy stores a check for every past day of every fund with a unit.** Most have no line.
- **A ComplianceOfficer and a SystemAdmin read the names of the largest investors**, as they read the register today.
- **The Reports page of the Adviser Portal will list the Limit Breach Report with no form**, as it lists the fund reports before it.

### Found at acceptance

The check against the code corrected these places. No point of the list above changed.

- **The IRD number can still be written after the last PIE day** (R24). "Every write of them" would have closed the number to a firm that still has a last quarter and a last tax year to file. The number is no part of what the settings state.
- **A day with no unit on issue was counted as a day on which a range could not be checked** (R30). `complete` is `false` on such a day too, and the sentence of `ChecksIncomplete` would not have been true of it.
- **The script grants no report** (§6, §9.1). The demo firm is granted the reports of a list in the code, as with the fund reports before it.
- **An ended breach that is withdrawn has no end reason** (R17). The CHECK of §6 allows one on `Ended` only.
- **"Not applied through 31 March" is not true of a year that ends on the last PIE day** (R25). The refusal names that day.
- **A Customer has a kind only on their due diligence record** (R31). Without one the read says `null`.
- **A body with no `multiRatePieTo` could have been read as `null`** (R24), which takes the day away. It is refused, as a body with no `irdNumber` is.

### Found while building

- **The peak of a breach needs its distance stored** (R16). The peak is the day furthest from the range of that day, and a firm can change the range while a breach is open. The measure alone does not say how far it was, so `PeakDistance` stands beside it. No read gives it.
- **The figures of a body are numbers** (§8.1), as on every other route. The samples had them as text.
- **A day on which a range cannot be checked for its valuation has no `mixTotal` and no `unknownPercent`** (R12). Both are `null` there: a total that leaves an asset out would read as one that does not.
- **A breach that is withdrawn before anyone ended it has no `days`** (R16). It has no last day, and it counts nowhere.
- **A row with a `percent` of 0 and no range is refused with the words on the range** (R5). It is the range that is missing.
- **The days by which the Act asks for the payment and the adjustment were counted from the last day of a month** (R25; [fund-tax.md](fund-tax.md) R30). The last quarter can end inside one. They are the last day of the month after its `to` and of the second month after it, as that rule words it.
- **"1 breach" and "1 day"** (R30). The two notes with a count have a form for one.
- **The heading "Notes" could be the last line of a page** (R29). The layout that this report shares with others does not keep a heading with what follows it. The Limit Breach Report now asks it to; the reports before it are as they were.

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-29); the rows marked "With the code" and "At the landing" followed when it landed.

| Doc | Change |
| --- | --- |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | Now: its opening, §9 row 12 and MF12 name this spec in review; §11 gains S19 and S20 and what was read of S1, S3, S4, S8 and S10; §11.1, the rows of the framework notices and of the guidance notes. At acceptance: what it decided; §2, the two dates of section HM 25; P12 |
| [fund-update.md](fund-update.md) | R7, R8: the range, and a `percent` of 0. R24, R38: a document prints the rows above 0 and no range. R12, R13, R16, R29: the last PIE day, and the note `TaxTo`. R46: `min` and `max`. R48: answered here. §6. History row |
| [fund-income.md](fund-income.md) | R4, R5: `multiRatePieTo` and its route. R7, R9, R26: no income after it. R28: the new fields. R32: answered here. History row |
| [fund-tax.md](fund-tax.md) | R9, R13, R36: the attribution and the quarters stop at the last PIE day; the `to` of the last quarter. R44: answered here. History row |
| [fund-tax-statements.md](fund-tax-statements.md) | R3, R16, R30: the last quarter that the fund has in a tax year. R51: answered here. History row |
| [managed-funds.md](managed-funds.md) | R2: what a TenantAdmin writes for the limits of a fund. R8: the new fields. History row |
| [fund-units.md](fund-units.md) | R34: the limit step, last in step 2. R44: a pointer, the investors of a day. History row |
| [fund-dealing.md](fund-dealing.md) | R13: a pointer, the check follows `dealtThrough`. R8: an application is dealt whatever the investor requirements read |
| [fund-valuation.md](fund-valuation.md) | R23: the limit step in the daily job |
| [valuation-run.md](valuation-run.md) | The three counts of a stored run, and the step. History row |
| [portfolio-purpose.md](portfolio-purpose.md) | R3, R25: a check reads the asset categories as they are when it is stored. History row |
| [orders.md](orders.md), [rebalances.md](rebalances.md) | A pointer: an order of a fund account is not checked against a range |
| [reports.md](reports.md) | The Limit Breach Report in the overview. History row |
| [compliance-role.md](compliance-role.md) | The reads of this slice among what a ComplianceOfficer reads |
| [due-diligence-entities.md](due-diligence-entities.md) | A pointer: the beneficial owners of a record are not read for associated investors |
| [ADR 0022](../adr/0022-derived-cost-restated-in-place.md) | A dated pointer at its end: a fund limit check stays as written (rule 14) |
| [api-design.md](../api-design.md) | The routes of §8 in the catalog; the problem code |
| [domain-model.md](../domain-model.md), [database-design.md](../database-design.md) | The types of §5 and the tables of §6 |
| [glossary.md](../glossary.md) | Now: the seven terms, "In review". At acceptance: they lose it; "Target investment mix", "Fund tax settings" and "Fund tax year" gain the range and the last PIE day |
| [function-plan.md](../function-plan.md) | Now: §7, the row "A managed fund of the firm" names this spec in review. With the code: §3, what is built |
| [future-plans.md](../future-plans.md) | At the landing: §15 loses what this item closes |
| [features/README.md](README.md), [README.md](../README.md) | Now: this spec in review. At acceptance: "Current work" names it |
| `laws/INDEX.md` | Now: the two files added, and what was read of the two Acts, of the Regulations, of the standard conditions and of the sheet on limit breaks |

[adviser-portal-dashboard-work-first.md](../adviser-portal/adviser-portal-dashboard-work-first.md), which the roadmap's §10 names for this item, is not changed: the line on the Dashboard is the portal spec's.

---

## 13. Where the code and its tests are

Functional tests are in `tests/Application.FunctionalTests/ManagedFunds/` unless a path is given, on `FundLimitWorld` with `FundLimitHttp`. The Application code is in `src/Application/ManagedFunds/Limits/` and the Domain code in `src/Domain/ManagedFunds/` unless a path is given. The Domain tests are in `tests/Domain.UnitTests/ManagedFunds/`, on `FundLimitFixtures`.

| Part | Code | Tests |
| --- | --- | --- |
| The script and the mapping (§6) | `database/schema/0114_fund_limits.sql`; `src/Infrastructure/Data/Configurations/FundLimitConfiguration.cs`; `src/Infrastructure/Data/DemoCatalog.cs` | integration `AppliedSchema/FundLimitsSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs` |
| A range on a row of the target mix (R5) | `FundTargetInvestmentMix.cs`, `MixLimitRange.cs`; `../Updates/FundTargetInvestmentMixCommands.cs` | unit `FundTargetInvestmentMixTests.cs`; functional `FundTargetInvestmentMixRouteTests.cs` |
| The numbers of the Act, and the investors of a day (R6, R11, R12) | `PieRequirements.cs`, `FundInvestorCount.cs` | unit `FundInvestorCountTests.cs` |
| The check of a day (R10 to R12) | `FundLimitCheck.cs`, `FundLimitKind.cs`; `FundLimitCheckReader.cs` | unit `FundLimitCheckTests.cs` |
| Breaches and assessments (R15 to R18) | `FundLimitBreach.cs`, `FundLimitBreachAssessment.cs`, `FundLimitText.cs` | unit `FundLimitBreachTests.cs` |
| The limit step (R8, R9, R13, R14) | `FundLimitStep.cs`; `src/Application/Valuations/Runs/RunValuations.cs` | unit `ManagedFundLimitsCheckedThroughTests.cs`; functional `FundLimitStepTests.cs` |
| The reads of the checks (R31) | `FundLimitCheckQueries.cs`, `FundLimitDtos.cs` | functional `FundLimitCheckRouteTests.cs` |
| Recorded breaches, assessments, and their reads (R17 to R19, R32, R34) | `FundLimitBreachCommands.cs`, `AssessFundLimitBreach.cs`, `FundLimitBreachQueries.cs`, `FundLimitReader.cs` | functional `FundLimitBreachRouteTests.cs`, `FundLimitAssessmentRouteTests.cs` |
| The quarter ends of a PIE (R20 to R23, R33) | `PieQuarterEnds.cs`; `GetFundPieRequirements.cs` | unit `PieQuarterEndsTests.cs`; functional `FundPieRequirementsRouteTests.cs` |
| The last PIE day (R24) | `FundTaxSettings.cs`; `../Income/StateFundLastPieDay.cs`; `src/Application/Common/Exceptions/FundTaxSettingsEndedProblem.cs` | unit `FundTaxSettingsTests.cs`; functional `FundLastPieDayRouteTests.cs` |
| What it ends (R25) | `FundTaxRules.cs`, `FundTaxYear.cs`, `FundReturn.cs`, `ModelUnitHolder.cs`, `FundUpdateQuarter.cs`, `FundUpdateFigures.cs`; `../Income/WorkOutFundIncome.cs`, `../Tax/AttributeFundIncome.cs`, `../Tax/WorkOutFundTaxQuarter.cs`, `../Tax/UnitHolderTaxSummaries.cs`, `../Tax/FundTaxYearText.cs` | unit `FundTaxRulesTests.cs`, `FundTaxYearTests.cs`, `ModelUnitHolderTests.cs`, `FundUpdateFiguresTests.cs`, `FundUpdateQuarterTests.cs`; functional `FundLastPieDayTests.cs` |
| The Limit Breach Report (R26 to R30) | `src/Application/Reports/LimitBreach/`, `src/Application/Reports/FundQuarterParameters.cs` | unit `tests/Application.UnitTests/Reports/LimitBreach/`; functional `Reports/LimitBreachReportTests.cs` |
| What stays as it was (R37) | — | functional `CountedOnceTests.cs` |

---

## 14. History

| Date | Change |
| --- | --- |
| 2026-12-29 | Written for review (managed fund roadmap MF12) |
| 2026-12-29 | Accepted. The thirty-one points of §11 confirmed as recommended; the docs of §12 changed. "Found at acceptance" added to §11: R17, R24, R25, R30, R31, §6, §8.2 and §9.1 |
| 2026-12-29 | Landed. "Found while building" added to §11. §10 and §13 say what is tested and where; the test plan and the suggested commits they held are gone |
| 2027-01-01 | [adviser-portal-fund-update.md](../adviser-portal/adviser-portal-fund-update.md) accepted: §9, the form that writes `min` and `max`. No rule changed. Landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-limits.md](../adviser-portal/adviser-portal-fund-limits.md) accepted: R36, §8 and §9, the pages are that file. No rule changed. Landed 2027-01-01 |
| 2027-01-02 | [back-office-fund-tax.md](../backoffice/back-office-fund-tax.md) accepted: §9, what a SystemAdmin reads is that file. No rule changed. Landed 2027-01-02 |
| 2027-01-02 | [rich-seed-fund-tax.md](rich-seed-fund-tax.md) accepted: R36 and §9.1, what the rich seed shows is that file. No rule changed. Landed 2027-01-02 |
| 2027-01-02 | [fund-income.md](fund-income.md) R12 and R28 changed: R25, a dividend that is entered late is counted on the last PIE day, or listed |
