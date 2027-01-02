---
title: "Fund tax statements: the statement of a tax year, and the figures for Inland Revenue"
status: accepted
language: en
owner: ""
created: 2026-12-28
last_updated: 2027-01-02
related:
  - ../roadmaps/managed-fund-roadmap.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../adr/0022-derived-cost-restated-in-place.md
  - ../function-plan.md
  - managed-funds.md
  - fund-valuation.md
  - fund-units.md
  - fund-dealing.md
  - fund-charges.md
  - fund-pricing-errors.md
  - fund-income.md
  - fund-tax.md
  - fund-update.md
  - fund-limits.md
  - interest-run.md
  - customers.md
  - due-diligence-records.md
  - due-diligence-decision.md
  - due-diligence-entities.md
  - due-diligence-evidence.md
  - due-diligence-file-and-register.md
  - deposit-matching.md
  - client-money-accounts.md
  - reports.md
  - report-batches.md
  - trade-confirmation.md
  - fif-report.md
  - income-summary.md
  - tax-year-events.md
  - closed-tax-year.md
  - customer-statement.md
  - outbox.md
  - compliance-role.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
---

# Fund tax statements: the statement of a tax year, and the figures for Inland Revenue

Item **MF10** of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md), step 10 of its §9: "the statement of a tax year and the figures for Inland Revenue". It writes the rest of the roadmap's **Q16** as rules, the IRD number, and the points of the item's "Also decide", and it answers what two specs before it left to it: [fund-income.md](fund-income.md) (MF8) R32 and [fund-tax.md](fund-tax.md) (MF9) R44. MF1 to MF9 are accepted and landed.

After MF9 the platform stores, for each quarter of a fund that the firm states is a multi-rate PIE, one unit holder tax line per Account: the income attributed, the rate, the tax, the credits and what was done. Nothing sums a tax year. No document tells a unit holder what the fund did for them, a unit holder who left is told nothing, and the firm has to read the lines one by one to fill in a return.

This slice adds four things, and each is a sum of rows that MF8 and MF9 stored: it works out no tax. The **unit holder tax summary**: the tax lines of one Account in one fund for one tax year, summed. The **Fund Tax Statement**, a document for a Customer for a tax year, made by hand or for every unit holder with one instruction, and the **Fund Exit Notice**, a document that the platform makes when a unit holder is taxed at 0% because they left. The **return figures** of a quarter and the **fund tax year**: the figures the firm puts into its return of a quarter and into its yearly information for Inland Revenue, as reads, as a report of the firm, and as **Inland Revenue files** in the layout that Inland Revenue publishes. And the **IRD number**: of a Customer, on the tax profile, and of a fund, on its tax settings. The platform has never stored one; the files are of little use without it.

The platform still files nothing and pays nothing. A person of the firm takes a file to myIR.

New: three columns on `CustomerTaxProfiles`, one on `FundTaxSettings`, the table `InlandRevenueFiles` and three catalog rows (one script); one domain event; the routes of §8; six glossary terms. No permission, Transaction type, posting, line of a fund valuation, port, job, queue, AppHost resource or setting of a host. No change to a portal, a BFF allow-list, a seed or the simulator.

**Status is `accepted`** (2026-12-28), landed 2026-12-28. It is a build contract. Where the code and its tests are: §13. The thirty-three points of §11 were confirmed as recommended, and with them the rest of the roadmap's answer Q16, the IRD number. The docs listed in §12 were changed in the same commit. What the check against the code corrected is in §11, "Found at acceptance", and what building it found in §11, "Found while building".

Nothing in this spec says that a fund is a portfolio investment entity, that a statement is the notice the Tax Administration Act 1994 asks of a fund, that a figure is the one a return of Inland Revenue asks for, or that Inland Revenue takes a file the platform makes (roadmap P9). The platform sums what it stored and lays the sums out as Inland Revenue's published layout names them. §11 names what was read and what was not.

---

## 1. Summary

| | After MF9 | After this slice |
| --- | --- | --- |
| The IRD number of a Customer | Not stored. The tax profile says whether the firm holds it ([interest-run.md](interest-run.md) R2) | Stored on the tax profile when a person enters it, checked by its check digit, masked on every read (R4 to R6) |
| The IRD number of a fund | Not stored | A field of the fund tax settings, changed at any time (R7) |
| The tax of a unit holder for a tax year | The tax lines of each quarter, one by one | A unit holder tax summary per fund, Account and tax year: the lines summed, worked out on the read (R9 to R14) |
| What a unit holder is told | Nothing | A Fund Tax Statement for a tax year, by request or by a batch for every unit holder (R15 to R22) |
| A unit holder who left | A line with the outcome `Exited` | A Fund Exit Notice, made when the quarter is applied (R23 to R25) |
| The yearly ask for the rate and the IRD number | A list of who is taxed at the default | The statement prints the rate on file and asks; the list says who notified no rate in this tax year (R21, R45) |
| The return of a quarter | — | The return figures of an applied quarter, under the names of Inland Revenue's periodic return (R27 to R29) |
| The yearly information | — | The fund tax year: the sums of its tax summaries, under the names of the annual reconciliation (R30, R31) |
| Income that is attributed to nobody | Shown on the attribution of a day, not taxed | Shown in the return figures of its quarter, still not taxed (R29) |
| A file for myIR | — | Three kinds of Inland Revenue file, each a CSV that a TenantAdmin makes; every making is recorded (R33 to R39) |
| A document of the firm | — | The Fund Tax Return Report of a fund and a tax year (R40, R41) |
| The Tax Year Income Summary | Dividends and interest | Also the income that managed funds attributed to the Customer, in a section of its own (R42 to R44) |

The rule that distinguishes this slice: **every figure is a sum of stored rows, rounded where the row is, and summed in one place.** The statement of a Customer, the certificate in the firm's file and the section of the income summary read the same unit holder tax summary, so they cannot disagree.

### 1.1 Worked example

The fund is the `North Balanced Fund` of [fund-tax.md](fund-tax.md) §1.1, with its five unit holders A to E. Its tax settings state `multiRatePieFrom` 2027-12-29, so tax year 2028 has two fund tax quarters: quarter 3, of three days, and quarter 4, 2028-01-01 to 2028-03-31. All figures are invented and are worked out here once; they are the numbers of the tests (roadmap P11). Quarter 3 is as fund-tax §1.1 gives it. This example adds what MF10 reads beside it.

What [fund-income.md](fund-income.md) stored for the two quarters, summed over their days, and the `assets` of the fund valuation of each last day:

| Quarter | Days | Assessable income | Deductions | Taxable amount | Imputation credits | Foreign tax credits | `assets` on the last day |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 3 | 2027-12-29 to 12-31 | 5,410.03 | 910.03 | 4,500.00 | 350.00 | 400.00 | 833,741.18 |
| 4 | 2028-01-01 to 03-31 | 10,513.42 | 2,513.42 | 8,000.00 | 600.00 | 1,000.00 | 840,102.36 |

The three days of quarter 3 have 5,027.62, 54.79 and 327.62 of assessable income and 27.62, 854.79 and 27.62 of deductions.

On 2028-02-10 B tells the firm a rate of 28%, and an Adviser records the notice. So quarter 4 taxes B at 28%, and quarter 3 stays at 17.5% ([fund-tax.md](fund-tax.md) R6, R14). E left in quarter 3 and has no line in quarter 4. The lines of quarter 4, as MF9 stored them:

| | A | B | C | D |
| --- | --- | --- | --- | --- |
| Attributed amount | 3,998.92369288 | 2,000.38395627 | 1,200.57666223 | 800.11568863 |
| Rate | 28% | 28% | 10.5% | 0% |
| Tax | 1,119.70 | 560.11 | 126.06 | 0.00 |
| Foreign tax credits attributed | 499.87 | 250.05 | 150.07 | 100.01 |
| Foreign tax credits brought forward | — | — | 2.35 | — |
| Foreign tax credits used | 499.87 | 250.05 | 126.06 | — |
| Foreign tax credits forfeited | — | — | 26.36 | — |
| Imputation credits used | 299.92 | 150.03 | 90.04 | — |
| Net tax | 319.91 | 160.03 | −90.04 | 0.00 |
| Outcome, at the price 1.0500 of 2028-04-03 | 304.6762 units cancelled | 152.4096 units cancelled | 85.7523 units issued | `ZeroRated` |

The attributed amounts add up to 8,000.00000001, so the `unattributedAmount` of the quarter's days sums to −0.00000001. Quarter 4 is `Applied` with `taxPayable` 319.91 + 160.03 − 90.04 = **389.90**. C had 2.35 + 150.07 = 152.42 of foreign tax to use against a tax of 126.06; the 26.36 that is left is lost with the tax year.

**The unit holder tax summaries of tax year 2028** (R10). An attributed amount is rounded to the cent line by line, then summed:

| | A | B | C | D | E |
| --- | --- | --- | --- | --- | --- |
| Lines | Q3 taxed, Q4 taxed | Q3 taxed, Q4 taxed | Q3 taxed, Q4 taxed | Q3 and Q4 `ZeroRated` | Q3 `Exited` |
| `attributedIncome` | 1,830.00 + 3,998.92 = 5,828.92 | 915.00 + 2,000.38 = 2,915.38 | 549.00 + 1,200.58 = 1,749.58 | 366.00 + 800.12 = 1,166.12 | 840.00 |
| `grossTax` | 1,632.10 | 720.24 | 183.71 | 0.00 | 0.00 |
| `foreignTaxCreditsUsed` | 699.87 | 350.05 | 183.71 | 0.00 | 0.00 |
| `imputationCreditsUsed` | 439.92 | 220.03 | 132.04 | 0.00 | 0.00 |
| `creditsUsed` | 1,139.79 | 570.08 | 315.75 | 0.00 | 0.00 |
| `netTax` | 492.31 | 150.16 | −132.04 | 0.00 | 0.00 |
| `foreignTaxCreditsNotUsed` | 0.00 | 0.00 | 26.36 | 0.00 | 0.00 |
| `rateAtYearEnd`, `rateChanged` | 28, No | 28, Yes | 10.5, No | 0, No | 0, No |
| Lower rates: income, net tax, credits attributed | — | 915.00, −9.87, 170.00 | — | — | — |
| `zeroRatedIncome` | 0.00 | 0.00 | 0.00 | 1,166.12 | 840.00 |
| Zero-rated foreign tax credits, imputation credits | — | — | — | 140.01, 88.01 | 0.00, 70.00 |
| `exitPayment` | 0.00 | 0.00 | 0.00 | 0.00 | 0.00 |
| Units cancelled, issued | 470.1273, 0 | 152.4096, 9.4721 | 0, 126.0594 | 0, 0 | 0, 0 |

- **B** was taxed at two rates. The line of the lower one, quarter 3, is shown apart: income of 915.00, a net tax of −9.87 and credits of 100.00 + 70.00 attributed.
- **E** is `Exited` in quarter 3. The stored line still has the tax of 235.20 and the 70.00 of imputation credits that were worked out before the outcome was known. This slice reads a zero-rated line as taxed at nothing: no tax, no credit used, and the income and the credits as E's own (R3).
- The five `attributedIncome` add up to 12,500.00, the taxable amount of the two quarters.

**The return figures** (R27), under the names of Inland Revenue's periodic return:

| Position | Element | Quarter 3 | Quarter 4 |
| --- | --- | --- | --- |
| 5 | Period end date | 2027-12-31 | 2028-03-31 |
| 6 | Total investment asset value | 833,741.18 | 840,102.36 |
| 7 | Gross income | 5,410.03 | 10,513.42 |
| 8 | Deductible expenses | 910.03 | 2,513.42 |
| 9, 11 | Net income or loss; combined income or loss | 4,500.00 | 8,000.00 |
| 16, 17 | Taxable income; taxable loss | 4,500.00; 0.00 | 8,000.00; 0.00 |
| 18 | Income or loss not attributed | 0.00 | 0.00 |
| 19 | Income or loss of exited zero-rate investors | 840.00 | 0.00 |
| 21, 22 | Total income to attribute; total loss to attribute | 4,500.00; 0.00 | 8,000.00; 0.00 |
| 23 | Income attributed to 0% | 366.00 + 840.00 = 1,206.00 | 800.12 |
| 25 | Income attributed to the low rate | 549.00 | 1,200.58 |
| 27 | Income attributed to the mid rate | 915.00 | 0.00 |
| 29 | Income attributed to the top rate | 1,830.00 | 3,998.92 + 2,000.38 = 5,999.30 |
| 31 | Tax liability or credit | 172.40 − 9.87 − 42.00 = 120.53 | 389.90 |
| 32 | Zero-rated exited investors' tax payment | 0.00 | 0.00 |
| 33 | Net tax liability or credit | 120.53 | 389.90 |
| 34 | Foreign tax credit | 200.00 + 100.00 + 57.65 = 357.65 | 875.98 |
| 36 | Imputation credit | 140.00 + 70.00 + 42.00 = 252.00 | 539.99 |

Every other position is 0.00. Position 33 is the `taxPayable` of the quarter, to the cent. Position 36 of quarter 3 leaves out the 70.00 of E: `totals.imputationCreditsUsed` of the quarter read of MF9 is 322.00, because it sums the lines as they were worked out.

**The fund tax year 2028** (R30), under the names of the annual reconciliation: 5 certificates; total income 12,500.00; total tax credits used 2,025.62; PIE tax paid 510.43, which is 120.53 + 389.90; at the lower rates 915.00 of income, −9.87 of tax and 170.00 of credits; zero-rated income 2,006.12 with 140.01 of foreign tax credits and 158.01 of imputation credits; exited investors' tax payment 0.00.

What happens, and when:

| Day | Who | What | Result |
| --- | --- | --- | --- |
| 2027-12-20 | Adviser of A | `PUT /users/customers/{id}/tax-profile/ird-number` `{ "irdNumber": "35901981" }` | 204. The profile reads `"irdNumber": "****1981"`. The same for B and C. D and E have `irdNumberHeld` `true` and no number stored |
| 2027-12-20 | TenantAdmin | `PUT /managed-funds/{id}/tax-settings/ird-number` `{ "irdNumber": "49091850" }` | 204 |
| 2028-01-05 | `worker` | Quarter 3 becomes `Applied` in the valuation run, and raises `FundTaxQuarterApplied` | One Fund Exit Notice, for E: 840.00 of income and 70.00 of imputation credits of the quarter to 2027-12-31, not taxed by the fund; no unit was left |
| 2028-01-20 | TenantAdmin | `POST /managed-funds/{id}/inland-revenue-files` `{ "kind": "PeriodicReturn", "fundTaxQuarterId": "…" }` | 200, one line of `IR852` for the period to 2027-12-31; one row of the files made |
| 2028-04-05 | `worker` | Quarter 4 becomes `Applied` | No notice: nobody left. Tax year 2028 of the fund is final |
| 2028-04-06 | TenantAdmin | `POST /reports/batches` with the Fund Tax Statement and `{ "taxYear": 2028 }` | A batch of five Customers, A to E; five PDFs |
| 2028-05-10 | TenantAdmin | `POST …/inland-revenue-files` `{ "kind": "InvestorCertificates", "taxYear": 2028 }`, then `AnnualReconciliation` | Five `PIEC` lines; one line of `IR853` |

The file of quarter 4, one line (R35):

```text
IR852,0003,North Balanced Fund,049091850,20280331,840102.36,10513.42,2513.42,8000.00,0.00,8000.00,0.00,0.00,0.00,0.00,8000.00,0.00,0.00,0.00,0.00,8000.00,0.00,800.12,0.00,1200.58,0.00,0.00,0.00,5999.30,0.00,389.90,0.00,389.90,875.98,0.00,539.99,0.00
```

The annual reconciliation (R36), and the certificates of B, D and E (R37), with invented names and addresses:

```text
IR853,0004,North Balanced Fund,049091850,20280331,5,12500.00,2025.62,510.43,915.00,-9.87,170.00,2006.12,140.01,0.00,158.01,0.00,0.00
PIEC,IR854,0005,North Balanced Fund,049091850,20280331,Bo Example,049098576,J8N3R5TWD-2028,28.00,Y,2915.38,570.08,150.16,915.00,-9.87,170.00,0.00,0.00,0.00,0.00,0.00,0.00,19870722,12 Sample Road Tauranga 3110,NZ,bo@example.test,,0,0.00
PIEC,IR854,0005,North Balanced Fund,049091850,20280331,Delta Example Limited,000000000,M2Q9XTB4K-2028,0.00,N,1166.12,0.00,0.00,0.00,0.00,0.00,1166.12,140.01,0.00,88.01,0.00,0.00,,4 Sample Quay Wellington 6011,NZ,accounts@delta.example.test,,0,0.00
PIEC,IR854,0005,North Balanced Fund,049091850,20280331,Eli Example,000000000,P5TWD8N3R-2028,0.00,N,840.00,0.00,0.00,0.00,0.00,0.00,840.00,0.00,0.00,70.00,0.00,0.00,19680121,15 Sample Street Nelson 7010,NZ,eli@example.test,,0,0.00
```

Who reads what:

| Who asks | Route | Answer |
| --- | --- | --- |
| Adviser of A, and A | `GET /accounts/{accountId}/fund-tax-summaries` | 200: the summary of tax year 2028, with its two lines |
| A | `POST /reports/request` with the Fund Tax Statement and `{ "customerId": "<A>", "taxYear": 2028 }`, on 2028-04-03 | 400 `errors.taxYear`, `The tax of North Balanced Fund for tax year 2028 is not applied through 31 March 2028 yet.` |
| The same, on 2028-04-06 | | 202; the PDF prints the summary and A's IRD number |
| TenantAdmin | `GET /managed-funds/{id}/tax-quarters/{quarterId}/return` | 200: the figures above |
| TenantAdmin | `GET /managed-funds/{id}/tax-years/2028/unit-holders` | Five summaries, each with the holder as the file will name them and `irdNumber` masked |
| ComplianceOfficer, SystemAdmin | The reads under `/managed-funds` | 200 |
| ComplianceOfficer, SystemAdmin | `POST …/inland-revenue-files` | 403 |
| Adviser, Customer | A route under `/managed-funds` | 403 |
| TenantAdmin of another Tenant | Any of them | 404 |

What the example shows:

- **One sum, three readers.** The 2,915.38 of B is on B's statement, in B's certificate and in section 8 of B's income summary.
- **A line that was not taxed counts as not taxed.** E's stored tax and credits are in no figure of this slice.
- **The quarters add up to the year.** 120.53 and 389.90 are what the fund owed for the two quarters; 510.43 is the tax paid of the year.
- **A missing IRD number does not stop a file.** D and E are written with `000000000`, as Inland Revenue's layout says, and the read shows who they are.
- **A change of rate is visible.** B's certificate says `Y` and gives the lower rate apart.

---

## 2. Scope

**In**

- Domain: `IrdNumber`; the IRD number of a `CustomerTaxProfile` and of `FundTaxSettings`; `UnitHolderTaxSummary` and `FundTaxYear` with their rules; `QuarterReturnFigures`; `InlandRevenueFile` and `InlandRevenueFileLayout`; the event `FundTaxQuarterApplied`.
- Application: the commands and queries of §7 under `src/Application/ManagedFunds/Tax/` and, for the IRD number of a Customer, `src/Application/Interest/TaxProfiles/`; three reports under `src/Application/Reports/`; the batch side of the Fund Tax Statement; the part of the tax year read and of the Tax Year Income Summary.
- Database: one script (§6).
- HTTP: the routes of §8.
- Tests: §10, with the cross-tenant 404, and the worked example of §1.1 as fixed numbers.

**Out**

- Filing and paying. The firm uploads a file to myIR, or types the figures there, and pays Inland Revenue itself (roadmap §7). The platform has no connection to Inland Revenue, and does not know whether a return was filed.
- Inland Revenue's gateway service, a compressed file of several files, and a file for several funds at once. Each file is for one fund.
- An amended return. A figure of an applied quarter does not change, so a file made again differs only by the particulars of its people. What the firm does when Inland Revenue asks for a change is the firm's (§11).
- Storing a statement, a summary or a file beside the rows they are made from. A stored PDF is the one stored copy of a document, as for every report.
- Sending a document. The platform stores a PDF and sends nothing: giving it to the Customer, by a portal the Customer agreed to or by post, is the firm's to arrange (roadmap P1).
- A record that the firm asked a unit holder for their rate. The statement carries the ask, and the list says who notified nothing in the tax year (R45).
- Tax on income that is attributed to nobody. The return figures show the amount (R29); the platform works out no tax on it, as before ([fund-tax.md](fund-tax.md) §2).
- A joint holder. An Account belongs to one Customer, so a certificate has no joint line. The people behind a company or a trust are not named in a file.
- A phone number of a Customer, which the platform does not hold ([customers.md](customers.md), "Still open"), and a tax number of another country.
- A check of an IRD number against Inland Revenue, or against the number of another Customer. The check digit is the one check.
- A statement of a tax year in progress, and of a tax year whose last quarter is held. There is no estimate.
- A notice for a unit holder whose units were cancelled or issued for tax and who did not leave. They read the tax lines of their Account, and the statement of the year (§11, "Found while writing").
- Pages in the Adviser Portal, the Customer Portal and the Back Office, and an IRD number, a statement or a file in a seed: a portal spec of this item (roadmap §9).
- The return of a fund after tax: MF11. The investor tests, and the last day of a fund that stops being a PIE: MF12.
- A foreign investment PIE, a notified foreign investor, a land class, a formation loss, a Māori authority credit and an RWT credit of a fund. Their positions in a file are 0.00.

---

## 3. Stories

1. As an Adviser I store the IRD number of a Customer once, so that the firm's file for Inland Revenue names them.
2. As a TenantAdmin I store the IRD number of a fund.
3. As a Customer I get one statement for the tax year, with the income each fund attributed to me, the rate, the tax paid for me, the credits and the units that were cancelled or issued.
4. As a Customer who left a fund I get a notice of the income the fund did not tax, with its credits, so that I can return it.
5. As a TenantAdmin I make the statement for every unit holder with one instruction, after the last quarter of the tax year is applied.
6. As a TenantAdmin I read the figures of a quarter under the names of Inland Revenue's return, and download them as a file.
7. As a TenantAdmin I read the tax year of a fund: one certificate per unit holder and the totals, and I download both as files.
8. As a TenantAdmin I see, before I make a file, which unit holders have no IRD number stored and whose address is missing.
9. As a TenantAdmin I see who notified no rate in this tax year.
10. As a TenantAdmin I ask for one PDF with the figures of every quarter of a tax year of a fund, for the firm's records.
11. As an Adviser I read the tax summary of a Customer's Account, so that I can explain a statement.
12. As a ComplianceOfficer I read the figures, the summaries and the list of the files that were made, and make none.
13. As a Customer I find the income of my managed funds in the Tax Year Income Summary beside my dividends and interest.

---

## 4. Rules

### 4.1 Access and words

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission. The two routes of a Customer's IRD number (R5) take `customers.manage` or `customers.manage-own` with the scope of every route under `/users/customers` ([interest-run.md](interest-run.md) R1). The reads under `/managed-funds` (R39, R46, R47) take `managed-funds.read` (SystemAdmin, TenantAdmin, ComplianceOfficer; [managed-funds.md](managed-funds.md) R1). The IRD number of a fund (R7) and the making of an Inland Revenue file (R33) take `managed-funds.manage` (TenantAdmin). An Adviser and a Customer hold neither → 403. `GET /accounts/{accountId}/fund-tax-summaries` (R49) takes `accounts.read` with the Account's scope, as the tax lines of an Account do ([fund-tax.md](fund-tax.md) R1). The Fund Tax Statement is requested with `reports.customer.create` and read with `reports.customer.read`: a TenantAdmin for any Customer of the Tenant, an Adviser for an assigned Customer, a Customer for themselves ([reports.md](reports.md) R5, R8); its batch takes `reports.tenant.create` and `reports.tenant.read` ([report-batches.md](report-batches.md) R1). An execution of the Fund Exit Notice is read and downloaded as any Customer-scoped execution, and made again by a TenantAdmin ([trade-confirmation.md](trade-confirmation.md) R2, R27). The Fund Tax Return Report takes `reports.tenant.create` and `reports.tenant.read`, which only a TenantAdmin holds. Missing or dead Bearer → 401, never 302. A disabled current Tenant → 403. A fund, a quarter, a Customer or an Account of another Tenant, outside the scope, or unknown → 404, not 403. A TenantAdmin, an Adviser, a ComplianceOfficer and a Customer name no Tenant: a `tenantId` in a query or a body → 400. Path ids and JSON ids are PublicId; `{taxYear}` is a whole number. |
| R2 | **Who does what** (roadmap Q20). Whoever may write the tax profile of a Customer stores and removes the Customer's IRD number: an Adviser for their own Customers, a TenantAdmin for any. A TenantAdmin stores the IRD number of a fund, asks for the batch of statements, asks for the Fund Tax Return Report and makes the Inland Revenue files, each by one person. The `worker` makes the Fund Exit Notices and generates every document. A ComplianceOfficer and a SystemAdmin read the figures and the summaries and make no file: a file holds the IRD numbers of the Customers of a firm. A Customer reads their own profile, their own summaries and their own documents, may ask for their own statement, and writes nothing else (roadmap P10). No role is added. |
| R3 | **Words** (roadmap Q24). A tax line of an `Applied` fund tax quarter is **taxed** when its outcome is `UnitsCancelled`, `UnitsIssued` or `NothingToAdjust`, and **zero-rated** when its outcome is `ZeroRated` or `Exited` ([fund-tax.md](fund-tax.md) R20). For a zero-rated line this slice reads a tax of 0 and no credit used, whatever the line stores: an `Exited` line keeps the tax and the credits that were worked out before its outcome was known ([fund-tax.md](fund-tax.md) R16, R21). A **unit holder tax summary**, or tax summary for short, is the tax lines of one Account in one managed fund for one tax year, summed (R9). The **fund tax year** is the tax summaries of one fund for one tax year, summed (R30). It is **final** when the fund tax quarter 4 of that tax year is `Applied`, or, for a fund whose last PIE day is in that tax year, the quarter that ends on that day ([fund-limits.md](fund-limits.md) R25; accepted 2026-12-29, landed 2026-12-29). The **return figures** of a quarter are what the stored rows of an applied quarter come to under the names of Inland Revenue's periodic return (R27). An **Inland Revenue file** is a text file that the platform makes from those figures in the layout Inland Revenue publishes (R33). The **low**, **mid** and **top** rate are 10.5, 17.5 and 28%: the names of that layout. The **certificate reference** names a tax summary to the Customer and to Inland Revenue (R11). "Investor statement", "investor certificate", "PIE periodic return" and "annual reconciliation" are words of Inland Revenue; the platform's documents have names of their own and claim to be none of them (roadmap P9). The tax year of a fund is read from its UTC dates as written ([fund-income.md](fund-income.md) R7): tax year `Y` is 1 April `Y − 1` to 31 March `Y`. |

### 4.2 The IRD number

| ID | Rule |
| --- | --- |
| R4 | **Stored** (roadmap Q16). The tax profile of a Customer ([interest-run.md](interest-run.md) R2) may hold the Customer's IRD number. It is one more thing on the profile and no fourth attribute: `irdNumberHeld` stays the firm's statement that it holds the number, and it alone decides the withholding, whether a rate may be notified and the six weeks ([interest-run.md](interest-run.md) R4; [fund-tax.md](fund-tax.md) R5, R6, R8). A number is stored only while `irdNumberHeld` is `true`. The number is 8 or 9 digits that pass the check of R8, stored as 9 digits with a leading zero for a number of 8. For a company and a trust it is the number of the company or of the trust. The profile keeps who stored it and when. The platform reads the number for the documents and the file of R6 and for nothing else: no rule, no rate and no check of another feature reads it. This reverses "The platform never stores the IRD number" of interest-run R2. |
| R5 | **Store and remove.** `PUT /users/customers/{customerId}/tax-profile/ird-number` with `irdNumber` → 204. `irdNumber` is a string: spaces and hyphens are taken out, and what is left must be 8 or 9 digits that pass R8 (else 400 `errors.IrdNumber`, `IrdNumber is not a valid IRD number.`). The saved profile must have `irdNumberHeld` `true` (else 400 `errors.IrdNumber`, `Record on the tax profile that the IRD number is held first.`); a profile that was never saved reads as `false`. A repeat with the stored number → 204 and nothing written. `DELETE …/tax-profile/ird-number` → 204, also when none is stored. A write of the profile with `irdNumberHeld` `false` while a number is stored → 400 `errors.IrdNumberHeld`, `Remove the stored IRD number first.` ([interest-run.md](interest-run.md) R6). A body with `tenantId`, `customerId` or `id` → 400. The routes take no `rowVersion` and no `Idempotency-Key`: the number is one value, and of two writes at the same time the last holds. Neither route changes one of the three attributes, `updatedBy` or `updatedAt` of the profile. A write that stores or removes a number moves the `rowVersion` of the profile, because the number is a column of its row: a write of the profile that was read before it is stale, 409 `stale_row_version` ([interest-run.md](interest-run.md) R6), so a form that still says "not held" cannot pass a number that was stored since. A Disabled Customer's number may be stored and removed. An `Overseas` Customer may have one: a person who is not resident can have an IRD number. No domain event. |
| R6 | **Masked on every read, and where it is in full.** A read returns the number as its last four digits behind four stars, `****1981`, the shape of every masked number of the platform ([deposit-matching.md](deposit-matching.md) R11; [due-diligence-evidence.md](due-diligence-evidence.md) R10). No read of a profile, of a holder or of a list returns it in full, to anyone: the check digit stands in for the eye of the person who typed it. The number leaves the platform in full in three places only: the Fund Tax Statement and the Fund Exit Notice of the Customer it belongs to (R19, R24), and the certificates file (R37). It is in no log line, no event, no other report, no export and no due diligence file: the text of a command that carries it, which the host logs, names the Customer or the fund only. A Customer reads the masked form on their own profile. |
| R7 | **The IRD number of a fund.** The fund tax settings ([fund-income.md](fund-income.md) R4) gain `irdNumber`: the number Inland Revenue gave the fund, `null` until a person stores it. `PUT /managed-funds/{id}/tax-settings/ird-number` (`managed-funds.manage`) with `irdNumber` and `rowVersion` → 204; `irdNumber` is a string checked as in R5, or `null`, which removes it. No settings → 404. Missing `rowVersion` → 400; stale → 409 `stale_row_version`. It may be written while the settings are pending and once they are in effect, and for a Closed fund: it is no part of what the settings state, and the refusal `fund_tax_settings_in_effect` does not reach it. The number of a fund is on every document a unit holder gets, so the read returns it in full. Without it no Inland Revenue file is made (R33). The platform checks the digit and nothing else: that a fund has the number, and has told the Commissioner that it is a PIE, is the firm's (roadmap §7). |
| R8 | **The check.** `IrdNumber.IsValid` holds the check that Inland Revenue publishes for a file (§11). The number is from 10,000,000 to 200,000,000. Its last digit is the check digit; the digits before it, padded to eight with a leading zero, are the base. With the weights 3, 2, 7, 6, 5, 4, 3, 2 on the eight digits, `r` is the sum of the products modulo 11, and the check digit is 0 when `r` is 0 and `11 − r` otherwise. When that is 10, the same is done with the weights 7, 4, 3, 2, 5, 2, 7, 6, and a result of 10 again makes the number not valid. The number is valid when the result equals its last digit. Inland Revenue's six examples are the tests: 49091850, 35901981, 49098576 and 136410132 are valid; 136410133 and 9125568 are not. The check is in Domain, with no I/O and no setting. |

### 4.3 The tax summary of a unit holder

| ID | Rule |
| --- | --- |
| R9 | **What it is.** For one managed fund, one Account and one tax year `Y`: the tax lines of the Account in the fund tax quarters of the fund that have `taxYear` `Y` and the status `Applied` ([fund-tax.md](fund-tax.md) R13, R24). A line of a quarter that is `Held` or `Ready` is not read: nothing was done yet. An Account has a summary when it has at least one such line. The summary is `final` when the fund tax year is (R3); until then it is the year so far, and `through` is the `to` of the latest quarter it reads. The unit holder is the Account, as in MF9 ([fund-tax.md](fund-tax.md) R3): a Customer with two Accounts in one fund has two summaries. |
| R10 | **The figures.** All in NZD with 2 decimals, each a sum over the lines of R9. `a` is the `attributedAmount` of a line rounded to the cent, half away from zero: it is rounded line by line, so that a year is the sum of its quarters as they are printed. `attributedIncome`: the sum of `a` over every line; below 0 it is a loss. `grossTax`: the sum of `tax` over the taxed lines. `foreignTaxCreditsUsed` and `imputationCreditsUsed`: the sums over the taxed lines; `creditsUsed` is the two together. `netTax`: the sum of `netTax` over the taxed lines, which is `grossTax − creditsUsed`; above 0 it was paid for the unit holder, below 0 it was credited to them. `foreignTaxCreditsNotUsed`: the sum of `foreignTaxCredits` over the taxed lines less `foreignTaxCreditsUsed`; in a final year it is what the fund could not use. `zeroRatedIncome`: the sum of `a` over the zero-rated lines. `zeroRatedForeignTaxCredits` and `zeroRatedImputationCredits`: the sums of `foreignTaxCredits` and of `imputationCredits` over the zero-rated lines, the credits that are the unit holder's own to use. `exitPayment`: the sum of `amount` over the `Exited` lines, the value of a holding that was cancelled whole and is owed to Inland Revenue ([fund-tax.md](fund-tax.md) R21). `unitsCancelled`: the sum of `units` over the lines with the outcome `UnitsCancelled` or `Exited`; `unitsIssued`: over the lines with `UnitsIssued`. |
| R11 | **The rate, and the lower rates.** `rateAtYearEnd` is the `ratePercent` of the taxed line of the latest quarter, and 0 when no line is taxed. `rateChanged` is `true` when the lines that are not `Exited` have more than one `ratePercent`. `byRate` has one entry per `ratePercent` of the taxed lines, lowest first: `{ ratePercent, attributedIncome, grossTax, creditsUsed, netTax }`. When the taxed lines have two rates or more, the **lower rates** are those below the highest of them, and `lowerRates` is `{ attributedIncome, netTax, creditsAttributed }` over the taxed lines at a lower rate, with `creditsAttributed` the sum of `foreignTaxCredits + imputationCredits`: what was attributed, used or not. Otherwise `lowerRates` is `null`. The **certificate reference** is `{depositReference}-{Y}`: the deposit reference of the Account ([client-money-accounts.md](client-money-accounts.md)), a hyphen and the tax year. It is at most 14 characters, it is the same whenever the summary is read, and the Customer knows the first part: it is the code they quote when they pay in. Among the summaries of one fund it is unique. |
| R12 | **The holder.** A read that names the holder (R47) and each document take the particulars of the Customer of the Account as they are when it is read. From the approved submission of the Customer's due diligence record ([due-diligence-decision.md](due-diligence-decision.md) R21), the Customer party: for a person, `name` is the first name, the middle names and the family name, each that is there, joined by a space, with `dateOfBirth`; for an entity, `name` is its `legalName` and `dateOfBirth` is `null` ([due-diligence-records.md](due-diligence-records.md) R9, R10; [due-diligence-entities.md](due-diligence-entities.md) R13). `address` is the lines of the address of that party, and `country` its country code. A Customer with no approved submission is named by the `Name` of the Customer, with no date of birth and no address. `email` is the email address of the Customer. `irdNumber` is the stored number, masked on a read. `missing` lists what a certificate would lack, in this order: `IrdNumber` (none stored), `Address`, and `DateOfBirth` (a person with none). A Customer who holds a Custodial account has an approved record ([due-diligence-decision.md](due-diligence-decision.md) R26), so `Address` is missing only for a record with a fault. |
| R13 | **Worked out on the read, never stored.** No table holds a summary. Every figure is a sum of rows that never change once their quarter is `Applied` ([fund-tax.md](fund-tax.md) R24), so a summary that is final gives the same figures on every read. The holder is read when it is asked for, and can differ between two reads. This slice adds no stored result to what [ADR 0022](../adr/0022-derived-cost-restated-in-place.md) rule 14 keeps as written. |
| R14 | **One place.** `UnitHolderTaxSummary.From(lines)` in Domain is the one place that sums. The read of an Account, the read of a fund, the statement, the notice, the certificate, the fund tax year and the part of the income summary all call it, and none forms a figure of its own. |

### 4.4 The Fund Tax Statement

| ID | Rule |
| --- | --- |
| R15 | **Catalog row.** Code `customer-fund-tax-statement`, PublicId `431c6a98-275f-4e9a-960e-dafd251fc316`, name "Fund Tax Statement", function "The income that the firm's managed funds attributed to one Customer in one tax year, with the rate, the tax paid for them and the credits.", scope `Customer`, allowed triggers `["manual"]`, active. A Tenant uses it only when it is granted ([reports.md](reports.md) §5). It has a request side and a batch side (R18), no schedule and no event side: `POST /reports/schedules` that names it → 404, also when a SystemAdmin has added `"scheduled"` to the catalog row, as for the FIF report ([fif-report.md](fif-report.md) R4). No new permission (R1). |
| R16 | **Parameters, and which tax years.** `{ "customerId": "uuid", "taxYear": 2028 }`, with the checks and the messages of [fif-report.md](fif-report.md) R6, word for word: both required; `taxYear` a JSON whole number; any other field → 400 `errors.parameters`, `unknown field.` The stored snapshot is `{ customerId, taxYear }`. The form and the clock come first, as for the FIF report: `taxYear` below 2009 → 400 `errors.taxYear`, `taxYear must be 2009 or later.`; a tax year whose 31 March is not final yet → 400 `errors.taxYear`, `Tax year {Y} can be reported from 2 April {Y}.` ([fif-report.md](fif-report.md) R7). Then the scope: a Customer the caller may not read → 404. Then, for each managed fund of the Tenant that has an attribution line of an Account of the Customer on a day of tax year `Y` ([fund-tax.md](fund-tax.md) R10): the fund tax year `Y` of that fund must be final, else 400 `errors.taxYear`, `The tax of {fund name} for tax year {Y} is not applied through 31 March {Y} yet.`, for the first such fund by name. A Customer with no such fund is reported (R22). The request reads no tax residency and no kind of holder: a company and an overseas Customer get a statement. For a fund whose last PIE day is in tax year `Y`, the message names that day in the place of 31 March ([fund-limits.md](fund-limits.md) R25; accepted 2026-12-29, landed 2026-12-29). |
| R17 | **Generation.** The generator reads, in one database transaction at SNAPSHOT: the tax summaries of every Account of the Customer for `Y`, in every fund of the Tenant, each with its lines; for each fund its name, its unit symbol, its `multiRatePieFrom` and its IRD number; the holder of R12 and the Customer's stored IRD number; the tax profile for the rate a quarter would use now ([fund-tax.md](fund-tax.md) R37); and the firm details of the Tenant. It makes the check of R16 again: a fund that is not final → the execution is `Failed` with the kind `Refused` and the message of R16, and no file is written. Every figure of the PDF is a figure of a summary or of a line; the generator forms none. It checks that `netTax` equals `grossTax − creditsUsed` on every summary and fails with the kind `Faulted` when it does not. Generation writes the result file and the status of its execution and nothing else. A request made later is a new execution; for a final year it prints the same figures, and it can print another name, address, IRD number or rate on file. |
| R18 | **For every unit holder: the batch.** The report takes a batch ([report-batches.md](report-batches.md) R4). `POST /reports/batches` with `{ "reportId", "parameters": { "taxYear": 2028 } }`: `taxYear` is required and checked as in R16; `customerId` → 400 `errors.customerId`, `A batch names no customer.`; `from`, `to`, `period` and any other field → 400 `errors.parameters`, `unknown field.` The stored snapshot of the batch is `{ taxYear }`. The batch is refused while a managed fund of the Tenant that has an attribution line on a day of tax year `Y` is not final for `Y`: 400 `errors.taxYear`, with the message of R16 for the first such fund by name. **The Customers of the batch** are every Customer of the Tenant, whatever their status, who has a tax line in a fund tax quarter of tax year `Y`, worked out once when the batch starts. A batch that no Customer is in is stored, with no item. Each execution has the snapshot `{ customerId, taxYear }` and the trigger kind `Manual`. **The batch does not read the choice of a Customer for automatic reports**, and the report is not in the list of a Customer's automatic reports: a statement is made once a year for each person the fund taxed, which is not the volume that the choice is for ([report-batches.md](report-batches.md) R35). There is no schedule for every Customer. The check that the accounts of the firm are valued through the last day ([report-batches.md](report-batches.md) R6) is not made: the batch has no last day of its own, and a fund that is final was valued through 31 March. **`everyCustomer` stays `false`** on the report item ([report-batches.md](report-batches.md) R4): it says that a report takes a batch of a period and a schedule for every Customer, and the Adviser Portal shows the form of a period for it, which this report refuses. The page that asks for this batch is the Reports page of a TenantAdmin, which lists the report by its code ([adviser-portal-fund-tax-statements.md](../adviser-portal/adviser-portal-fund-tax-statements.md) TS35; accepted and landed 2027-01-01). Everything else of a batch is as it is: one execution per Customer, one after another, the counts, the retry. |
| R19 | **Header.** The PDF is laid out as the documents of a fund are ([fund-dealing.md](fund-dealing.md) R39). The firm block; the title "Fund Tax Statement"; "Customer: {name}", the name of R12; the line of the IRD number, by the table below; "Tax year: {Y} (1 April {Y − 1} to 31 March {Y})"; "Generated: {time} (UTC)". Then section 1, "About this statement": the statements of the table below, each printed as written. |
| R20 | **Section 2, "Your funds".** One block per tax summary, sorted by the fund's name, then the Account's name. "Fund: {fund name} ({symbol})"; "IRD number of the fund: {number}", or "not set"; "Account: {account name}"; "Reference: {certificate reference}"; "Rate at the end of the year: {rate} %", and with `rateChanged`, "Your rate changed in the year." Then the table "Total for the year", in this order: "Taxable income" or "Tax loss" (`attributedIncome`); "Fees charged to you by the fund" (0.00); "Tax before credits" (`grossTax`); "Foreign tax credits used"; "Imputation credits used"; "Net tax paid for you", or "Net tax credited to you" for a `netTax` below 0, as a figure above 0; "How the tax was taken", by the units: "By cancelling {u} units.", "By issuing {u} units.", "By cancelling {u} units and issuing {v} units.", or "No unit was cancelled or issued." Then, when `byRate` has two entries or more, the table "At each rate": the rate, the income, the tax before credits, the credits used and the net tax. Then, when `foreignTaxCreditsNotUsed` is above 0: "Foreign tax credits the fund could not use: {amount}. A fund cannot pay them out or carry them past the end of the tax year." Then, when the summary has a zero-rated line, the table "Not taxed by the fund": "Taxable income" or "Tax loss" (`zeroRatedIncome`); "Foreign tax credits" and "Imputation credits" attributed; "Other tax credits" and "RWT credits", each 0.00; and with an `Exited` line, "Paid to Inland Revenue as tax when you left: {exitPayment}". Last the table "Each quarter", oldest first: the days of the quarter; the amount attributed, to the cent; the rate with the words of its basis; the tax; the foreign tax credits used; the imputation credits used; the net tax; the outcome in words, with the units, the price and the pricing day for a line that has an entry. For a zero-rated line the columns of the tax and the credits used are empty. |
| R21 | **Section 3, "Your rate", and the end.** From the tax profile as it is when the PDF is made: one sentence by the basis of `fundTaxRate` (the table below), and under it, always: "Tell {firm} your rate at least once a year, and at once when it changes. A rate that you tell {firm} applies from the first day of the quarter in which you tell it." The section is the firm's yearly ask for the rate and for the IRD number, on the one document every unit holder gets each year (§11). Then, each printed as written: "Check this against your own records. If it is not what you expect, tell {firm}."; "Every date is a UTC date. The tax year of a fund runs from 1 April to 31 March by UTC date." It prints no balance, no holding, no price of a day but that of an entry, no other person, and no statement that it is the investor statement or the notice that an Act asks for (roadmap P9). |
| R22 | **Nothing attributed.** When the Customer has no tax summary for `Y`, the PDF has its header, section 1 and one line: "No income of a managed fund was attributed to you in this tax year." Section 3 is printed when the Customer holds units of a fund of the Tenant when the PDF is made. |

The line of the IRD number (R19):

| The profile when the PDF is made | Line |
| --- | --- |
| A number is stored | "IRD number: {the number in full}" |
| `irdNumberHeld` is `true` and none is stored | "IRD number: held by {firm}, not shown here" |
| `irdNumberHeld` is `false` | "IRD number: not held by {firm}" |

Statements of section 1 (R19), in this order:

| # | Statement | When |
| --- | --- | --- |
| 1 | "This statement is not tax advice. It lists the income that a managed fund of {firm} attributed to you in the tax year, the tax the fund paid for you and the credits it used." | Always |
| 2 | "{firm} states that {fund name} is a multi-rate portfolio investment entity (PIE) from {multiRatePieFrom}. The tax year of the fund ends on 31 March." | Once per fund of section 2 |
| 3 | "The fund taxed you at the rate {firm} had for you: the rate you told {firm}, or 28% when it had no rate or no IRD number for you." | The Customer has a taxed line |
| 4 | "{firm} gives these figures to Inland Revenue. For a person who is a New Zealand tax resident, Inland Revenue works the tax on this income out again at the person's own rate when it assesses the income tax of the year, and charges or refunds the difference." | The Customer has a taxed line |
| 5 | "Income under \"Not taxed by the fund\" was attributed to you and no tax was paid on it. It is yours to include in your tax return, with the credits shown beside it." | The Customer has a zero-rated line |
| 6 | "An amount under \"Paid to Inland Revenue as tax when you left\" is the value of units that were left when you were treated as having left the fund. It was paid as tax for you, and you may claim it as a credit." | A summary has an `exitPayment` above 0 |
| 7 | "This statement is not a form of Inland Revenue." | Always |

The sentence of section 3 (R21):

| `fundTaxRate.basis` | Sentence |
| --- | --- |
| `Notified` | "The rate on file for you is {rate} %, which you told {firm} on {notifiedOn}. If it is no longer the right rate for you, tell {firm}." |
| `NotNotified` | "No rate is on file for you, so the fund uses 28%. Tell {firm} the rate that applies to you." |
| `NoIrdNumber` | "{firm} does not hold your IRD number, so the fund uses 28%. Give {firm} your IRD number and tell it the rate that applies to you." |
| `NonResident` | "Your tax residency on file is Overseas, so the fund uses 28%." |

The words of a basis and of an outcome (R20): `Notified` "you told us"; `NotNotified` "no rate on file"; `NoIrdNumber` "no IRD number held"; `NonResident` "overseas". `UnitsCancelled` "Units cancelled"; `UnitsIssued` "Units issued"; `NothingToAdjust` "Nothing to adjust"; `ZeroRated` "Not taxed: your rate is 0%"; `Exited` "Not taxed: you had left the fund".

### 4.5 The Fund Exit Notice

| ID | Rule |
| --- | --- |
| R23 | **Catalog row, and the event.** Code `customer-fund-exit-notice`, PublicId `31083fa9-e73d-4366-bdb1-1bf4709e8575`, name "Fund Exit Notice", function "A notice to a Customer who left a managed fund of the firm of the income of the quarter that the fund did not tax.", scope `Customer`, allowed triggers `["event"]`, active. It has no request by hand, no schedule and no batch, and no new permission, as the Unit Confirmation ([fund-dealing.md](fund-dealing.md) R37). The event `FundTaxQuarterApplied` is raised by a fund tax quarter when it becomes `Applied`, with `TenantId`, the PublicId of the quarter and `OccurredAt`, and is stored in the outbox in the database transaction that applies it ([fund-tax.md](fund-tax.md) R19, R24; [outbox.md](outbox.md) R1). It is the first event of the tax of a fund; fund-tax R45 said that none is raised. The handler stores one execution for each tax line of the quarter with the outcome `Exited`: trigger kind `Event`, event key `{lineId}:ExitNotice`, snapshot `{ "customerId", "fundTaxLineId", "document": "ExitNotice" }`, when the report is active and granted to the Tenant. It does not read the choice of the Customer for automatic reports. A line with any other outcome gets none: a unit holder who notified 0% did not leave, and one whose units were cancelled or issued reads the line and the statement of the year. The platform stores the document and sends nothing. |
| R24 | **What the notice prints.** The generator reads the line, its quarter, the fund, the Transaction of the line when it has one, the holder of R12, the stored IRD number and the firm details. Every number is a stored field of the line; it forms none but the rounding of the attributed amount to the cent. Header: the firm block; the title "Fund Exit Notice"; "Customer: {name}"; the line of the IRD number (R19); "Account: {account name}"; "Fund: {fund name} ({symbol})"; "IRD number of the fund: {number}", or "not set"; "Reference: {certificate reference}"; "Generated: {time} (UTC)". Then "What happened", one of two. With `heldBefore` 0: "When {fund name} applied the tax of the quarter from {from} to {to}, on {appliedDay}, this account held no units of the fund. The fund treated you as having left and paid no tax on the income of that quarter." With `heldBefore` above 0: "When {fund name} applied the tax of the quarter from {from} to {to}, on {appliedDay}, the {heldBefore} units of this account were worth {amount} {currency}, which is not more than the tax of {tax} {currency} that the fund would have paid for you. The fund treated you as having left. It cancelled the units and pays their value to Inland Revenue as tax for you." Then the table "The quarter from {from} to {to}": "Taxable income" or "Tax loss" (the attributed amount, to the cent); "Rate on file for the quarter" (`ratePercent` with the words of its basis); "Rate applied" (0 %); "Tax paid by the fund on this income" (0.00); "Foreign tax credits" and "Imputation credits" attributed; "Other tax credits" and "RWT credits", each 0.00; "Paid to Inland Revenue as tax when you left" (`amount`). Under it, each printed as written: "This income was attributed to you and no tax was paid on it. It is yours to include in your tax return, with the credits shown."; with an `amount` above 0, "You may claim the amount paid to Inland Revenue as a credit."; "The Fund Tax Statement of tax year {Y} will show this quarter with the rest of the year."; "This notice is not tax advice and not a form of Inland Revenue."; "Check this against your own records. If it is not what you expect, tell {firm}."; "Every date is a UTC date." It prints no other quarter, no balance and no other person, and makes no statement that it is the notice an Act asks for (roadmap P9). The same line always prints the same figures. A line that is not `Exited`, or not the Customer's → `Refused` with `The line of this notice was not found.` |
| R25 | **`documents` on a tax line.** The tax line item ([fund-tax.md](fund-tax.md) R40, R41) gains `documents`: `{ "exitNotice": { "executionId", "status" } or null }`, the newest execution with the event key, as on a dealing instruction ([fund-dealing.md](fund-dealing.md) R40). It is `null` on a line that is not `Exited`. Every caller who reads the line gets it. |
| R26 | **A quarter applied before this slice.** No event exists for a quarter that was applied before the deploy, so its `Exited` lines have no notice. `POST /managed-funds/{id}/tax-quarters/{quarterId}/exit-notices` (`managed-funds.manage`, no body) → 204: for an `Applied` quarter it stores the executions that the handler would store, and none for a line that has one that is not `Failed`. A quarter that is not `Applied` → 400 under the empty `errors` key, `This quarter is not applied.` The route is also the way to make the notices of a quarter that was applied while the report was not granted. |

### 4.6 The return figures of a quarter, and the fund tax year

| ID | Rule |
| --- | --- |
| R27 | **The return figures.** For an `Applied` fund tax quarter, worked out on the read from rows that no longer change: the fund incomes and the fund attributions of its days, its tax lines, and the fund valuation of its last day. Each figure is in NZD with 2 decimals, by the table below; a sum over days is summed with its 8 decimals and rounded once, half away from zero. The names and the positions are those of Inland Revenue's periodic return (§11). A quarter that is not `Applied` has no return figures: its outcomes are not known. |
| R28 | **What adds up, and what may not.** By construction: position 33 equals the `taxPayable` of the quarter; position 31 equals the sum of `tax` over the taxed lines less positions 34 and 36; positions 21 and 22 are the sums of the four rates. The reads and the two documents check the first, and fail when it does not hold (R41). Position 11 is rounded from the income of the fund, and positions 16 to 18 from its unit holders line by line, so `16 − 17 + 18` can differ from 11 by a few cents. Both are given as they are; nothing is forced to agree. |
| R29 | **Income that is attributed to nobody** ([fund-tax.md](fund-tax.md) R11, R44). Position 18 is the sum of the `unattributedAmount` of the days of the quarter, rounded once: the last decimals of the shares, which round to 0.00, or the whole income of a day on which the fund had no unit on issue. The item also gives the sum with its 8 decimals, `unattributedAmount`. **The platform works out no tax on it**, here as in MF9: positions 31 and 33 hold the tax of the unit holders and nothing else. When position 18 is not 0.00 the Fund Tax Return Report says so in words (R41). What the fund owes on such income, and how the firm returns it, is the firm's to settle with its tax adviser. |
| R30 | **The fund tax year.** For a fund and a tax year `Y` in which the fund has a fund tax quarter: the tax summaries of the fund for `Y` (R9), and their sums by the second table below, under the names of Inland Revenue's annual reconciliation. `certificateCount` is the number of summaries. `final` and `through` are as in R9. `holdersWithoutIrdNumber` counts the summaries whose holder has no IRD number stored. Worked out on the read, never stored (R13). The last quarter that the fund has in the year is quarter 4, or the one that ends on its last PIE day (R3). |
| R31 | **Not complete.** A quarter that was `Held` and released has `complete` `false` ([fund-tax.md](fund-tax.md) R18): its lines rest on a day of income that left something out. Its return figures carry `complete` `false` and `incompleteDays`, and a fund tax year with such a quarter carries `complete` `false`. Nothing is refused for it: the figures are what the platform did, and the documents say that a day was not complete (R41). |
| R32 | **The days the Act names.** The return figures show `returnDueOn`, the last day of the month after the quarter's `to`: the day of its payment too ([fund-tax.md](fund-tax.md) R30). A fund tax year shows `informationDueOn`, 15 May `Y`, and `statementsDueOn`, 31 May `Y`: the Act asks for the investment income information of the tax year by the first and for the notice to each investor by the second (§11). All three are worked out on the read. The platform sends no reminder, stops nothing on a day and claims nothing of it (roadmap P9). |

The return figures of a quarter (R27). `L` are the tax lines of the quarter; `a` is the attributed amount of a line to the cent (R10). A line is of the rate 0 when it is zero-rated, and otherwise of its `ratePercent`.

| Position | Element of Inland Revenue | Field | Figure |
| --- | --- | --- | --- |
| 5 | Period end date | `periodEnd` | The `to` of the quarter |
| 6 | Total investment asset value | `totalInvestmentAssetValue` | The `assets` of the fund valuation of `to` ([fund-valuation.md](fund-valuation.md) R13) |
| 7 | Gross income | `grossIncome` | The sum of `assessableIncome` of the fund incomes of the days ([fund-income.md](fund-income.md) R18) |
| 8 | Deductible expenses | `deductibleExpenses` | The sum of `deductions` of those fund incomes |
| 9 | Net income/loss | `netIncome` | Position 7 less position 8 |
| 10, 12 to 15 | Net land class income/loss; formation loss used; the three land class losses | — | 0.00 |
| 11 | Combined income/loss | `combinedIncome` | Position 9 |
| 16, 17 | Taxable income; taxable loss | `taxableIncome`, `taxableLoss` | Positions 21 and 22: the fund charges no fee to one unit holder |
| 18 | Income/loss not attributed taxed at top PIR | `incomeNotAttributed` | R29 |
| 19 | Income/loss of exited zero-rate investors | `incomeOfExitedInvestors` | The sum of `a` over the `Exited` lines. These lines are in the rate 0 too |
| 20 | Investor expenses less credits for fees | — | 0.00 |
| 21, 22 | Total income to attribute; total loss to attribute | `totalIncomeToAttribute`, `totalLossToAttribute` | The sums of the four pairs below |
| 23, 24 | Income, and loss, attributed to 0% PIR | `attributed.zero` | Over the lines of the rate 0: the sum of `a` where it is above 0, and the sum of `−a` where it is below 0 |
| 25, 26 | To the low PIR | `attributed.low` | The same over the lines of 10.5% |
| 27, 28 | To the mid PIR | `attributed.mid` | The same over the lines of 17.5% |
| 29, 30 | To the top PIR | `attributed.top` | The same over the lines of 28% |
| 31 | Tax liability/credit | `taxLiability` | The sum of `netTax` over the taxed lines; below 0 it is a credit |
| 32 | Zero-rated exited investor's tax payment for exit period | `exitedInvestorsTaxPayment` | The sum of `amount` over the `Exited` lines |
| 33 | Net tax liability/credit | `netTaxLiability` | Position 31 plus position 32 |
| 34 | Foreign tax credit | `foreignTaxCredit` | The sum of `foreignTaxCreditsUsed` over the taxed lines |
| 35, 37 | Other tax credits; resident withholding tax | — | 0.00: a fund has neither ([managed-funds.md](managed-funds.md) R29) |
| 36 | Imputation credit | `imputationCredit` | The sum of `imputationCreditsUsed` over the taxed lines |

The fund tax year (R30). `S` are its tax summaries.

| Position | Element of Inland Revenue | Field | Figure |
| --- | --- | --- | --- |
| 5 | Period end date | `periodEnd` | 31 March `Y` |
| 6 | Total number of certificates | `certificateCount` | The number of `S` |
| 7 | Total income/loss | `totalIncome` | The sum of `attributedIncome` |
| 8 | Total tax credits used | `totalTaxCreditsUsed` | The sum of `creditsUsed` |
| 9 | PIE tax paid / credited | `taxPaid` | The sum of `netTax` |
| 10 | Taxable income/loss taxed at low and/or mid rate(s) | `lowerRates.attributedIncome` | The sum over the summaries that have `lowerRates` |
| 11 | PIE tax paid / credited at low and/or mid rate(s) | `lowerRates.netTax` | The same |
| 12 | Total tax credits on income at low and/or mid rate(s) | `lowerRates.creditsAttributed` | The same |
| 13 | Zero-rated exited investor taxable income/loss | `zeroRatedIncome` | The sum of `zeroRatedIncome`: every zero-rated line, of a unit holder who left and of one who notified 0% |
| 14 | Total zero-rated attributed foreign tax credits | `zeroRatedForeignTaxCredits` | The sum |
| 15, 17 | Total zero-rated attributed other/MAC tax credits, and RWT tax credits | — | 0.00 |
| 16 | Total zero-rated attributed IC tax credits | `zeroRatedImputationCredits` | The sum |
| 18 | Zero-rated exited investor's tax payment for exit period | `exitedInvestorsTaxPayment` | The sum of `exitPayment` |

### 4.7 Inland Revenue files

| ID | Rule |
| --- | --- |
| R33 | **Make a file.** `POST /managed-funds/{id}/inland-revenue-files` (`managed-funds.manage`) → 200 with the file. The body names the kind: `{ "kind": "PeriodicReturn", "fundTaxQuarterId": "<publicId>" }`, or `{ "kind": "InvestorCertificates", "taxYear": 2028 }`, or `{ "kind": "AnnualReconciliation", "taxYear": 2028 }`. An unknown `kind` → 400 `errors.Kind`. A field that the kind does not take, or a missing one → 400 `errors.FundTaxQuarterId` or `errors.TaxYear`. A quarter of another fund or unknown → 404. Refused with 400 under the empty `errors` key: the fund tax settings have no IRD number, `Set the IRD number of the fund first.`; a quarter that is not `Applied`, `This quarter is not applied.`; a tax year that is not final, `The tax of this fund for tax year {Y} is not applied through 31 March {Y} yet.`; a tax year with no tax summary, for the two yearly kinds, `No unit holder has a certificate for tax year {Y}.` A Closed fund is served. No `Idempotency-Key`: every call makes a file and a record (R39). |
| R34 | **The form of a file.** The layout is that of Inland Revenue's file upload specification for a PIE, version 1.4 of February 2026 (§11). ASCII text, comma delimited, no header line, no quoting, each line ended by a line feed, no byte order mark. A number has 2 decimals, a point, a leading minus when it is below 0 and no thousands separator. A date is `yyyyMMdd`. A rate is `0.00`, `10.50`, `17.50` or `28.00`. An IRD number is 9 digits. A text is cleaned by R38. The response is `text/csv; charset=us-ascii` with `Content-Disposition: attachment`, `Cache-Control: no-store` and the file name `IR852-{symbol}-{yyyyMMdd of the period end}.csv`, `IR853-{symbol}-{Y}0331.csv` or `IR854-{symbol}-{Y}0331.csv`, with the unit symbol of the fund cleaned of every character that is no letter and no digit. |
| R35 | **`PeriodicReturn`.** One line of 37 fields: `IR852`, the version `0003`, the name of the fund, its IRD number, then positions 5 to 37 of the table of R27 in their order. It is the version for a fund that has no notified foreign investor. |
| R36 | **`AnnualReconciliation`.** One line of 18 fields: `IR853`, the version `0004`, the name of the fund, its IRD number, then positions 5 to 18 of the second table of §4.6. |
| R37 | **`InvestorCertificates`.** One line per tax summary of the fund tax year, sorted by the certificate reference, each of 30 fields by the table below. It is the one place where the IRD number of a Customer is written in full to a caller (R6). No joint line follows a certificate (§2). |
| R38 | **A text in a file.** `InlandRevenueFileLayout.Clean(text, size)`: a letter with a mark is written as its plain letter (`ā` as `a`); every character that is not a letter from A to Z, a digit, a space or one of `! # @ % $ & ^ ( ) * _ + - = { } \| ; : ' < > ? . /` becomes a space, the comma, the double quote, the square brackets, the backslash and the tilde among them; runs of spaces become one; the text is trimmed and cut to `size`. A name that is empty after it is written as `Not held`. The lines of an address are joined by a space before they are cleaned. |
| R39 | **The record of a file made.** Each call of R33 that answers 200 writes one row: the fund; the kind; the tax year; the quarter, for a periodic return; the period end; the number of lines; for the certificates, how many have `000000000` as the IRD number of the investor; the SHA-256 of the bytes; who made it, with the name as it is then; and when. The row is committed before the first byte of the response is sent; when it cannot be written, nothing is returned, as for a due diligence file ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R17). The row is never changed or deleted, and the bytes are not kept: a file is made again from the same rows. `GET /managed-funds/{id}/inland-revenue-files` (`managed-funds.read`) → list envelope, the newest first: `{ id, kind, taxYear, quarter, periodEnd, lines, investorNumbersMissing, sha256, madeBy, madeAt }`, with `sha256` as 64 hex digits and a person as `{ id, name }`. Optional filters `kind` and `taxYear`. The record says that a file was made. It does not say that it was filed. |

A certificate line (R37). `s` is the tax summary and `h` its holder (R12).

| Position | Element of Inland Revenue | Value |
| --- | --- | --- |
| 1 to 3 | Record indicator; return type; version | `PIEC`, `IR854`, `0005` |
| 4, 5 | PIE name; PIE IR number | The name of the fund, cleaned to 74 characters; its IRD number |
| 6 | Period end date | `{Y}0331` |
| 7 | Investor's name | `h.name`, cleaned to 74 characters |
| 8 | Investor's IR number | The stored number, or `000000000` when none is stored |
| 9 | Investor certificate identifier | The certificate reference (R11) |
| 10 | PIR as at year-end | `s.rateAtYearEnd` |
| 11 | Was PIR changed during the year? | `Y` when `s.rateChanged`, else `N` |
| 12 | Total income/loss | `s.attributedIncome` |
| 13 | Total tax credits used | `s.creditsUsed` |
| 14 | PIE tax paid / credited | `s.netTax` |
| 15 to 17 | Income, tax and credits at low and/or mid rate(s) | `s.lowerRates`, or 0.00 each when it is `null` |
| 18 | Zero-rated and exited investor taxable income/loss | `s.zeroRatedIncome` |
| 19 | Total zero-rated attributed foreign tax credits | `s.zeroRatedForeignTaxCredits` |
| 20, 22 | Total zero-rated attributed other/MAC tax credits, and RWT tax credits | 0.00 |
| 21 | Total zero-rated attributed IC tax credits | `s.zeroRatedImputationCredits` |
| 23 | Zero-rated exited investor's tax payment for exit period | `s.exitPayment` |
| 24 | Investor's date of birth | `h.dateOfBirth` as `yyyyMMdd`, or empty |
| 25 | Investor's contact address | `h.address`, cleaned to 255 characters, or `Not held` |
| 26 | Country code | `h.country`, or `NZ` when there is no address |
| 27 | Email address | `h.email` |
| 28 | Phone number | Empty: the platform holds none |
| 29 | Home country tax file number | `0` |
| 30 | Units held at year end | `0.00`: the layout asks for them of a foreign investment PIE only |

### 4.8 The Fund Tax Return Report

| ID | Rule |
| --- | --- |
| R40 | **Catalog row.** Code `fund-tax-return-report`, PublicId `51870a5a-dcb7-4361-aa6b-96f56bca8c9b`, name "Fund Tax Return Report", function "The tax of one managed fund of the firm for one tax year: the figures of each quarter and of the year, as the firm returns them to Inland Revenue.", scope `Tenant`, allowed triggers `["manual"]`, active. Access as the Pricing Error Report ([fund-pricing-errors.md](fund-pricing-errors.md) R39). Parameters of a request: `{ "managedFundId": "<publicId>", "taxYear": 2028 }`, both required: 400 `errors.managedFundId`, `managedFundId is required.`; 400 `errors.taxYear`, `taxYear is required.`; a fund that is not of the Tenant → 400 `errors.managedFundId`, `The managed fund was not found.`; a tax year in which the fund has no `Applied` fund tax quarter → 400 `errors.taxYear`, `No quarter of tax year {Y} is applied for this fund.` Any other field → 400 `errors.parameters`, `unknown field.` The stored snapshot is `{ managedFundId, taxYear }`. No schedule and no batch. It may be asked for while the year is not final, and again when it is: each execution prints the year as it is then. The platform sends it to nobody. |
| R41 | **What the report prints.** Header: the firm block; the title "Fund Tax Return Report"; "Fund: {name} ({symbol}), {base currency}"; "IRD number of the fund: {number}", or "not set"; "Stated to be a multi-rate PIE from: {multiRatePieFrom}"; "Tax year: {Y} (1 April {Y − 1} to 31 March {Y})"; "Status: Final", or "Status: Through {through}. The year is not final."; "Generated: {time} (UTC)". **Section 1, "Each quarter".** One block per `Applied` quarter, oldest first: its days, the pricing day it was applied on and its price; the return figures of R27, one row each with the position, Inland Revenue's name of the element and the figure, the positions that are always 0.00 in one row at the end; "Tax payable of the quarter: {taxPayable}", "Payment due on: {paymentDueOn}" and "Payment: recorded on {date}", "recorded in part, {outstanding} outstanding", "not recorded" or "none to make" ([fund-tax.md](fund-tax.md) R29, R30); the number of lines of each outcome; and, when it applies, "Position 18 is not 0.00: {unattributedAmount} of the income of this quarter was attributed to nobody. The platform worked out no tax on it." and "This quarter was held and released: {n} of its days were not complete. {reason of the release}". **Section 2, "The year"**, when the year is final: the figures of the second table of §4.6 in the same form; the number of certificates by `rateAtYearEnd`; the number of unit holders with no IRD number stored. When it is not final: "The year is not final. A quarter of tax year {Y} is not applied yet." **Section 3, "Files made"**: the rows of R39 for the fund and the tax year, oldest first: the kind, the period end, the lines, who made it and when, and the first 12 hex digits of the SHA-256. **Section 4, "What to know about these figures"**, each printed as written: "Every figure is a sum of the tax lines and of the income that the platform stored for this fund. The names and the positions are those of Inland Revenue's layout for a PIE return, version 1.4 of February 2026."; "A unit holder who left the fund in a quarter is counted at 0% for that quarter, with the income and the credits as their own."; "Amounts are rounded to the cent line by line. Position 11 of a quarter is rounded from the income of the fund, and positions 16 to 18 from its unit holders, so the two can differ by a few cents."; "Days are UTC dates."; "The platform files nothing and pays nothing. That a file was made does not say that it was filed." It names no Customer and no Account, and makes no statement that it is a return (roadmap P9). The generator checks that position 33 of each quarter equals its `taxPayable`, and that position 9 of the year equals the sum of position 31 of its quarters; when one does not hold, the execution is `Failed` with the kind `Faulted`. |

### 4.9 The Tax Year Income Summary

| ID | Rule |
| --- | --- |
| R42 | **One more part of the tax year read.** The item of `GET /users/customers/{customerId}/tax-years/{taxYear}` ([income-summary.md](income-summary.md) R1) gains `managedFundTax`: `{ summaries, notices }`. `summaries` is the tax summaries of every Account of the Customer for that tax year, in every fund of the Tenant, each as the item of R49 without its lines, sorted by the fund's name, then the Account's name. `notices` is a list of `{ notice, managedFundId }`: `FundTaxYearNotFinal` for each fund whose summary is not final. It is read in the database transaction of the one read of the ledger ([closed-tax-year.md](closed-tax-year.md) R5). A Customer with no summary gets two empty lists. The part changes no figure of `interest` and of `income`: `income.complete`, its reasons and its sums are as they were, and no fund figure is in one of its totals. **Two tax years in one answer:** a dividend and an interest item are in the tax year of the instant they were booked, in New Zealand time ([tax-year-events.md](tax-year-events.md) R3); a day of a managed fund is a UTC date, and its tax year is read from the date as written ([fund-income.md](fund-income.md) R7). The item gives both as they are, and the report says so (R44). |
| R43 | **Section 8 of the PDF.** The report gains a section after section 7, "Income attributed by managed funds", printed when the Customer has a tax summary. The sections 1 to 7 keep their numbers and their content. A table with one row per summary: the fund's name and symbol; the Account's name; the certificate reference; "Taxable income or loss" (`attributedIncome`); "Of which not taxed by the fund" (`zeroRatedIncome`); "Tax paid by the fund for you" (`netTax`, with "credited" for one below 0); "Tax credits the fund used" (`creditsUsed`); "Rate at the end of the year". Under it the two sentences of R44. A notice `FundTaxYearNotFinal` adds a line to "What these figures rest on" of section 7: "{fund name}: The tax of this fund is not applied through 31 March {Y} yet. Section 8 shows the quarters applied so far." It does not make the report incomplete ([income-summary.md](income-summary.md) R12, R22). When the tax year has no dividend and no interest item, the PDF has no section 3 to 7 ([income-summary.md](income-summary.md) R32): section 8 then follows section 2, and the line of the notice is printed under its table. With no summary the PDF is as it is today. |
| R44 | **The sentences.** Under the table of section 8, each printed as written: "This income is not a dividend and not interest. It is in no total of sections 1 to 5. The Fund Tax Statement of the same tax year shows each quarter, the rate and the credits."; "The tax year of a managed fund runs from 1 April {Y − 1} to 31 March {Y} by UTC date. The rest of this report cuts the tax year by New Zealand time, so the two differ by the first 13 hours of 1 April." Statement 1 of section 2 ([income-summary.md](income-summary.md) R25) gains a last sentence when section 8 is printed: "Section 8 lists income that managed funds of {tenant} attributed to you." [income-summary.md](income-summary.md) R33 changes with R4: the report still prints no IRD number, and the reason is no longer that the platform holds none. |

### 4.10 Who notified no rate in the tax year

| ID | Rule |
| --- | --- |
| R45 | **Three fields more on the list of MF9.** An entry of `GET /managed-funds/{id}/unit-holder-tax-details` ([fund-tax.md](fund-tax.md) R38) gains `rateNotifiedInTaxYear`: `true` when the Customer has an investor rate notice whose `notifiedOn` is in the tax year of the platform's UTC date, read from the dates as written; `rateLastNotifiedOn`, the `notifiedOn` of the latest notice, or `null`; and `irdNumberStored`, a boolean (R4). Three filters more: `rateNotifiedInTaxYear`, `irdNumberHeld` and `irdNumberStored`, each `true` or `false` (else 400 with the name of the filter). A notice of the same rate as the one before counts: it is how the firm records that a Customer confirmed a rate ([fund-tax.md](fund-tax.md) R5). With `rateNotifiedInTaxYear=false` the list is the unit holders the firm has no rate from in this tax year, and with `irdNumberHeld=false` those it must ask for a number: the Act asks a fund to ask each at least once in a tax year (§11). The platform records no ask and sends none: the statement of R21 prints one, and what else the firm does is the firm's (roadmap P1). |

### 4.11 Reads

| ID | Rule |
| --- | --- |
| R46 | **The return figures of a quarter.** `GET /managed-funds/{id}/tax-quarters/{quarterId}/return` (`managed-funds.read`) → the item of §8.1: `fundTaxQuarterId`, `managedFundId`, `taxYear`, `quarter`, `from`, `currency` (`NZD`), the fields of the table of R27, `unattributedAmount` with 8 decimals, `complete`, `incompleteDays`, `taxPayable`, `returnDueOn` and `fundIrdNumber`. A quarter that is not `Applied` → 404. The quarter item ([fund-tax.md](fund-tax.md) R40) gains `allowed` `MakeExitNotices` when it is `Applied`. |
| R47 | **The tax years of a fund.** `GET /managed-funds/{id}/tax-years` → list envelope of one entry per tax year in which the fund has a fund tax quarter, the latest first: `{ taxYear, from, to, through, final, complete, certificateCount, totalIncome, taxPaid, holdersWithoutIrdNumber }`, with `from` the `from` of its first quarter, `to` 31 March `Y`, and the figures of the `Applied` quarters. `GET …/{taxYear}` → the item: those fields, `managedFundId`, `currency`, `fundIrdNumber`, `informationDueOn`, `statementsDueOn`, `quarters` (`{ id, quarter, from, to, status }`, oldest first) and the fields of the second table of §4.6; a tax year with no quarter → 404; `{taxYear}` not a whole number → 400 `errors.TaxYear`. `GET …/{taxYear}/unit-holders` → list envelope of the tax summaries, sorted by the Customer's name, then the Account's name, then its id: the item of R49 without `lines`, with `holder`: `{ name, irdNumber, dateOfBirth, address, country, email, missing }` (R12), `irdNumber` masked. Optional filters: `accountId`, and `missing` (one or more names of R12, comma-separated; unknown → 400 `errors.Missing`). `page` default 1, `pageSize` default 20, at most 100. |
| R48 | **Fields on items that exist.** The item of the fund tax settings ([fund-income.md](fund-income.md) R28) gains `irdNumber`, in full or `null`. The item of the tax profile ([interest-run.md](interest-run.md) R8) gains `irdNumber`: `null`, or `{ masked, storedBy, storedAt }`, with `storedBy` `null` for a Customer. The tax line item gains `documents` (R25). The list of R45 gains its three fields. The item of the tax year read gains `managedFundTax` (R42). The report item of `GET /reports` gives `everyCustomer` `false` for the three reports (R18). Whoever reads the item sees the field. |
| R49 | **The tax summaries of an Account.** `GET /accounts/{accountId}/fund-tax-summaries` (`accounts.read`, the Account in scope) → list envelope, the latest tax year first, then the fund's name: `{ managedFundId, managedFundName, symbol, accountId, accountName, customerId, customerName, taxYear, certificateReference, through, final, attributedIncome, grossTax, foreignTaxCreditsUsed, imputationCreditsUsed, creditsUsed, netTax, foreignTaxCreditsNotUsed, zeroRatedIncome, zeroRatedForeignTaxCredits, zeroRatedImputationCredits, exitPayment, unitsCancelled, unitsIssued, rateAtYearEnd, rateChanged, byRate, lowerRates, lines }`. `lines` is the tax lines of the summary, oldest first, each as the line of [fund-tax.md](fund-tax.md) R41. Optional filter `taxYear`. It is what an Adviser and a Customer read of a tax year: no other unit holder and no total of the fund. An Account that never held a unit → an empty page. |
| R50 | **A read only.** R46 to R49 write nothing, take no lock and take no `Idempotency-Key`. Whoever may read a record sees every field of it; no read returns an IRD number of a Customer in full (R6). |

### 4.12 For later items, and what stays

| ID | Rule |
| --- | --- |
| R51 | **What later items rely on, and add.** MF11 reads the tax lines for the return of a fund after tax, and nothing of this slice. MF12 adds a last day to the tax settings; a fund tax year is then final when the last quarter the fund has in that tax year is `Applied`, which is quarter 4 until then. A portal spec of this item adds the pages: the IRD number on the tax details of a Customer and on the tax settings of a fund, the return figures of a quarter, the tax years of a fund with their unit holders and the files made, the form of the batch and of the two reports, what a Customer reads of a tax year, the link to an exit notice on a tax line, and a tax year in the rich seed. A later kind of file changes no record that is stored. MF11 is answered: it reads the fund attributions and the applied quarters of MF9 and no tax line, and nothing of this slice ([fund-update.md](fund-update.md) R13; accepted 2026-12-29, landed 2026-12-29). MF12 is answered so, and the IRD number of a fund may be written after its last PIE day ([fund-limits.md](fund-limits.md) R24, R25; accepted 2026-12-29, landed 2026-12-29). The pages are answered for the Adviser Portal by [adviser-portal-fund-tax-statements.md](../adviser-portal/adviser-portal-fund-tax-statements.md) (accepted and landed 2027-01-01). The rich seed is answered, and gives less than this rule names: the IRD numbers, the tax years of the seeded fund and one periodic return, and a tax year that is final only for a run day from about 4 April to 29 July ([rich-seed-fund-tax.md](rich-seed-fund-tax.md) R8, R16, R18; accepted and landed 2027-01-02). |
| R52 | **Nothing else changes.** A fund income, a fund attribution, a fund tax quarter and a tax line are as they were, and so is every figure MF9 gives: the `totals` of a quarter still sum the lines as they were worked out ([fund-tax.md](fund-tax.md) R40). No tax is worked out, no unit is cancelled or issued, nothing is posted to the ledger and no line of a fund valuation is added. `irdNumberHeld` decides what it decided, and a stored number changes no withholding and no rate. The three attributes of the tax profile and its write are as they were, except the one refusal of R5, and its `rowVersion` moves only with a stored number (R5). A report batch of the Customer Statement and of the Performance Report, and the choice of a Customer for automatic reports, are as they were. A fund with no tax settings, a Tenant with no fund and a Customer who holds no unit see no route answer differently, except the new fields that are `null`, empty or `false`. Period close gets no new bound. The simulator does not change. |

Policies: none new. The routes of a Customer's IRD number take the policies of the tax profile; the reads under `/managed-funds` `managed-funds.read`; the IRD number of a fund, the files and the exit notices of a quarter `managed-funds.manage`; the summaries of an Account `accounts.read`; the three reports the policies of their scope.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `IrdNumber` | value object (new, `src/Domain/Tax`) | Nine digits. `TryParse(text)` takes out spaces and hyphens and holds R5; `IsValid(digits)` holds R8; `Masked()` gives `****1981`; `ToString()` the nine digits. No I/O |
| `CustomerTaxProfile` | entity (existing) | `IrdNumber?`, `IrdNumberStoredByUserId?`, `IrdNumberStoredAt?`. `StoreIrdNumber(number, by, now)` refuses while `IrdNumberHeld` is `false`; `RemoveIrdNumber()`; `Set(...)` refuses `IrdNumberHeld` `false` while a number is stored (R4, R5) |
| `FundTaxSettings` | aggregate (MF8) | `IrdNumber?`. `SetIrdNumber(number?, by, now)`, allowed in every state (R7) |
| `UnitHolderTaxSummary` | value (new, `src/Domain/ManagedFunds`) | `From(fund, account, taxYear, lines, final)` gives every figure of R10 and R11. `TaxLineKind.Of(outcome)`: `Taxed` or `ZeroRated` (R3). No I/O, no store |
| `CertificateReference` | static (new) | `Of(depositReference, taxYear)` (R11) |
| `QuarterReturnFigures` | value (new) | `From(quarter, incomes, attributions, lines, assets)` gives the figures of R27 to R29 |
| `FundTaxYear` | value (new) | `From(taxYear, quarters, summaries)` gives `final`, `through`, `complete` and the sums of R30 |
| `UnitHolderParticulars` | value (new) | `Name`, `DateOfBirth?`, `AddressLines`, `Country?`, `Email`, `IrdNumber?`, and `Missing()` (R12). `From(customer, approvedSubmission, profile)` |
| `InlandRevenueFileKind` | enum (new) | `PeriodicReturn = 0`, `AnnualReconciliation = 1`, `InvestorCertificates = 2` |
| `InlandRevenueFileLayout` | static (new) | `PeriodicReturnLine(fund, figures)`, `ReconciliationLine(fund, year)`, `CertificateLine(fund, taxYear, summary, particulars)`, `Clean(text, size)`, and the forms of a number, a date and a rate (R34 to R38). No I/O |
| `InlandRevenueFile` | entity (new) | The record of a file made: `TenantId`, `ManagedFundId`, `Kind`, `TaxYear`, `FundTaxQuarterId?`, `PeriodEnd`, `Lines`, `InvestorNumbersMissing`, `Sha256`, `MadeByUserId`, `MadeByName`, `MadeAt`. `Record(...)`; no method changes one (R39) |
| `FundTaxQuarter` | aggregate (MF9) | `MarkApplied` raises `FundTaxQuarterApplied` (R23) |
| `FundTaxQuarterApplied` | domain event (new) | `TenantId`, `FundTaxQuarterId` (PublicId), `OccurredAt` |

Invariants:

- A stored IRD number has nine digits and passes the check, and its profile has `IrdNumberHeld` `true` (R4).
- `NetTax` of a summary equals `GrossTax − CreditsUsed`, and `AttributedIncome` is the sum of the rounded amounts of its lines (R10).
- A zero-rated line adds nothing to `GrossTax`, `CreditsUsed` and `NetTax` of a summary, and a taxed line nothing to its zero-rated figures (R3, R10).
- The sums of a fund tax year are the sums of its summaries, and its `TaxPaid` is the sum of `TaxLiability` of its quarters (R30).
- `NetTaxLiability` of the return figures of a quarter equals its `TaxPayable` (R28).
- The record of a file made is never changed (R39).

Domain events: `FundTaxQuarterApplied`, delivered by the outbox to the handler of the Fund Exit Notice.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `CustomerTaxProfiles` | alter. Add `IrdNumber char(9) NULL`, `IrdNumberStoredByUserId NULL`, `IrdNumberStoredAt NULL` | Tenant composite FK → `Users`. CHECK `IrdNumber` is nine digits; CHECK `IrdNumber IS NULL OR IrdNumberHeld = 1`; CHECK the two columns of who and when are set if and only if `IrdNumber` is |
| `FundTaxSettings` | alter. Add `IrdNumber char(9) NULL` | CHECK nine digits |
| `InlandRevenueFiles` | add: `Id`, `PublicId`, `TenantId`, `ManagedFundId`, `Kind`, `TaxYear int`, `FundTaxQuarterId NULL`, `PeriodEnd date`, `Lines int`, `InvestorNumbersMissing int`, `Sha256 binary(32)`, `MadeByUserId`, `MadeByName nvarchar(200)`, `MadeAt` | PK `Id`. UQ `PublicId`. UQ `(TenantId, Id)`. FK `(TenantId, ManagedFundId)` → `ManagedFunds`, `(TenantId, FundTaxQuarterId)` → `FundTaxQuarters`, `(TenantId, MadeByUserId)` → `Users`. CHECK `Kind` from 0 to 2; a quarter if and only if `Kind` is `PeriodicReturn`; `Lines ≥ 1`; `InvestorNumbersMissing` from 0 to `Lines`. Index `(ManagedFundId, TaxYear, MadeAt)` |
| `Reports` | insert three rows | The catalog rows of R15, R23 and R40, with their PublicIds |

Script: `database/schema/0112_fund_tax_statements.sql`, or the next free number when it is built. It grants nothing: the three reports join the list of the reports that `webapi --seed-demo` and the Development seeders grant to the demo firm, where the Unit Confirmation and the Pricing Error Notice are (§9.1). No table holds a summary, a figure of a return or the bytes of a file. `InlandRevenueFiles` takes no update after its row is written.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `StoreCustomerIrdNumber`, `RemoveCustomerIrdNumber` (new) | none | R1, R4, R5 |
| Command | `SetCustomerTaxProfile` (existing) | none | The refusal of R5 |
| Query | `GetCustomerTaxProfile`, `GetMyTaxProfile` (existing) | the new field | R6, R48 |
| Command | `SetFundIrdNumber` (new) | none | R1, R7 |
| Service | `UnitHolderTaxSummaries` (new): the summaries of an Account, of a Customer and of a fund for a tax year, from the tax lines | summaries | R9 to R14 |
| Service | `UnitHolderParticularsReader` (new) | the holder | R12 |
| Query | `GetAccountFundTaxSummaries`, `GetFundTaxYears`, `GetFundTaxYear`, `GetFundTaxYearUnitHolders`, `GetFundTaxQuarterReturn` (new) | list envelope, item | R1, R46, R47, R49 |
| Query | `GetUnitHolderTaxDetails`, `GetFundTaxSettings`, `GetFundTaxLines`, `GetAccountFundTaxLines`, `GetFundTaxQuarterById` (existing) | the new fields | R25, R45, R46, R48 |
| Command | `MakeInlandRevenueFile` (new) | the bytes, the file name | R33 to R39 |
| Query | `GetInlandRevenueFiles` (new) | list envelope | R39 |
| Service | `FundTaxStatementReportRequests` (new): the request side and the batch side (`IBatchReportRequests`), with its own Customers of a batch | — | R16, R18 |
| Service | `FundTaxStatementReport`, `FundExitNoticeReport`, `FundTaxReturnReport` (new): the three generators | the PDF | R17, R19 to R22, R24, R41 |
| Handler | `MakeFundExitNotices` (new): the outbox handler of `FundTaxQuarterApplied` | — | R23 |
| Command | `MakeFundExitNoticesOfQuarter` (new) | none | R26 |
| Service | `BatchCustomers`, `GetCustomerAutomaticReports`, `SetCustomerAutomaticReport` (existing) | — | R18: a report whose batch side reads no choice has its own Customers and no choice. A batch side no longer needs a schedule side |
| Service | `CustomerTaxLedger.ReadAsync`, the Tax Year Income Summary (existing) | the new part | R42 to R44 |

Folders: `src/Application/ManagedFunds/Tax/`, `src/Application/Interest/TaxProfiles/`, `src/Application/Reports/FundTaxStatement/`, `src/Application/Reports/FundExitNotice/` and `src/Application/Reports/FundTaxReturn/`.

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| PUT | `/users/customers/{customerId}/tax-profile/ird-number` | `customers.manage` or `customers.manage-own` | 204 | 400 / 401 / 403 / 404 |
| DELETE | `/users/customers/{customerId}/tax-profile/ird-number` | the same | 204 | 401 / 403 / 404 |
| PUT | `/managed-funds/{id}/tax-settings/ird-number` | `managed-funds.manage` | 204 | 400 / 401 / 403 / 404 / 409 |
| GET | `/managed-funds/{id}/tax-quarters/{quarterId}/return` | `managed-funds.read` | 200 item | 401 / 403 / 404 |
| POST | `/managed-funds/{id}/tax-quarters/{quarterId}/exit-notices` | `managed-funds.manage` | 204 | 400 / 401 / 403 / 404 |
| GET | `/managed-funds/{id}/tax-years`, `…/{taxYear}`, `…/{taxYear}/unit-holders` | `managed-funds.read` | 200 envelope, item | 400 / 401 / 403 / 404 |
| POST | `/managed-funds/{id}/inland-revenue-files` | `managed-funds.manage` | 200 `text/csv` | 400 / 401 / 403 / 404 |
| GET | `/managed-funds/{id}/inland-revenue-files` | `managed-funds.read` | 200 envelope | 400 / 401 / 403 / 404 |
| GET | `/accounts/{accountId}/fund-tax-summaries` | `accounts.read` | 200 envelope | 400 / 401 / 403 / 404 |
| POST | `/reports/request`, `/reports/batches` (existing) | by the report's scope | 202 `{ id }` | 400 / 401 / 403 / 404 |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20 max 100.

No route writes a summary or a figure. No BFF allow-list changes: the new routes are under prefixes that are proxied today (`/users`, `/accounts`, `/reports` and, on the Adviser Portal BFF, `/managed-funds`), and the pages that call them in the Adviser Portal are those of [adviser-portal-fund-tax-statements.md](../adviser-portal/adviser-portal-fund-tax-statements.md) (accepted and landed 2027-01-01).

### 8.1 Bodies

Store the IRD number of a Customer: `{ "irdNumber": "35901981" }`. The new field of the tax profile then: `"irdNumber": { "masked": "****1981", "storedBy": { "id": "…", "name": "Sam Adviser" }, "storedAt": "2027-12-20T02:10:00Z" }`.

Store the IRD number of a fund: `{ "irdNumber": "49091850", "rowVersion": "<base64>" }`. The tax settings then read `"irdNumber": "049091850"`.

The return figures, `GET /managed-funds/{id}/tax-quarters/{quarterId}/return`, quarter 3 (§1.1):

```json
{
  "fundTaxQuarterId": "3e1b7c52-9a40-4d18-b6f3-0c5d2e8a7f41",
  "managedFundId": "8d2f6a10-3b4c-4d5e-9f60-718293a4b5c6",
  "fundIrdNumber": "049091850",
  "taxYear": 2028,
  "quarter": 3,
  "from": "2027-12-29",
  "periodEnd": "2027-12-31",
  "currency": "NZD",
  "complete": true,
  "incompleteDays": [],
  "totalInvestmentAssetValue": 833741.18,
  "grossIncome": 5410.03,
  "deductibleExpenses": 910.03,
  "netIncome": 4500.00,
  "combinedIncome": 4500.00,
  "taxableIncome": 4500.00,
  "taxableLoss": 0.00,
  "incomeNotAttributed": 0.00,
  "unattributedAmount": 0.00000000,
  "incomeOfExitedInvestors": 840.00,
  "totalIncomeToAttribute": 4500.00,
  "totalLossToAttribute": 0.00,
  "attributed": {
    "zero": { "income": 1206.00, "loss": 0.00 },
    "low": { "income": 549.00, "loss": 0.00 },
    "mid": { "income": 915.00, "loss": 0.00 },
    "top": { "income": 1830.00, "loss": 0.00 }
  },
  "taxLiability": 120.53,
  "exitedInvestorsTaxPayment": 0.00,
  "netTaxLiability": 120.53,
  "foreignTaxCredit": 357.65,
  "imputationCredit": 252.00,
  "taxPayable": 120.53,
  "returnDueOn": "2028-01-31"
}
```

The fund tax year, `GET /managed-funds/{id}/tax-years/2028`, once quarter 4 is applied (§1.1):

```json
{
  "managedFundId": "8d2f6a10-3b4c-4d5e-9f60-718293a4b5c6",
  "fundIrdNumber": "049091850",
  "taxYear": 2028,
  "from": "2027-12-29",
  "to": "2028-03-31",
  "periodEnd": "2028-03-31",
  "through": "2028-03-31",
  "final": true,
  "complete": true,
  "currency": "NZD",
  "informationDueOn": "2028-05-15",
  "statementsDueOn": "2028-05-31",
  "quarters": [
    { "id": "3e1b7c52-9a40-4d18-b6f3-0c5d2e8a7f41", "quarter": 3, "from": "2027-12-29", "to": "2027-12-31", "status": "Applied" },
    { "id": "…", "quarter": 4, "from": "2028-01-01", "to": "2028-03-31", "status": "Applied" }
  ],
  "certificateCount": 5,
  "holdersWithoutIrdNumber": 2,
  "totalIncome": 12500.00,
  "totalTaxCreditsUsed": 2025.62,
  "taxPaid": 510.43,
  "lowerRates": { "attributedIncome": 915.00, "netTax": -9.87, "creditsAttributed": 170.00 },
  "zeroRatedIncome": 2006.12,
  "zeroRatedForeignTaxCredits": 140.01,
  "zeroRatedImputationCredits": 158.01,
  "exitedInvestorsTaxPayment": 0.00
}
```

A tax summary, that of B, in `GET /accounts/{accountId}/fund-tax-summaries` (§1.1), without its `lines`:

```json
{
  "managedFundId": "8d2f6a10-3b4c-4d5e-9f60-718293a4b5c6",
  "managedFundName": "North Balanced Fund",
  "symbol": "NBF",
  "accountId": "…", "accountName": "B NZD",
  "customerId": "…", "customerName": "B",
  "taxYear": 2028,
  "certificateReference": "J8N3R5TWD-2028",
  "through": "2028-03-31",
  "final": true,
  "attributedIncome": 2915.38,
  "grossTax": 720.24,
  "foreignTaxCreditsUsed": 350.05,
  "imputationCreditsUsed": 220.03,
  "creditsUsed": 570.08,
  "netTax": 150.16,
  "foreignTaxCreditsNotUsed": 0.00,
  "zeroRatedIncome": 0.00,
  "zeroRatedForeignTaxCredits": 0.00,
  "zeroRatedImputationCredits": 0.00,
  "exitPayment": 0.00,
  "unitsCancelled": 152.4096,
  "unitsIssued": 9.4721,
  "rateAtYearEnd": 28,
  "rateChanged": true,
  "byRate": [
    { "ratePercent": 17.5, "attributedIncome": 915.00, "grossTax": 160.13, "creditsUsed": 170.00, "netTax": -9.87 },
    { "ratePercent": 28, "attributedIncome": 2000.38, "grossTax": 560.11, "creditsUsed": 400.08, "netTax": 160.03 }
  ],
  "lowerRates": { "attributedIncome": 915.00, "netTax": -9.87, "creditsAttributed": 170.00 }
}
```

In `GET /managed-funds/{id}/tax-years/2028/unit-holders` the same summary carries `"holder": { "name": "Bo Example", "irdNumber": "****8576", "dateOfBirth": "1987-07-22", "address": ["12 Sample Road", "Tauranga 3110"], "country": "NZ", "email": "bo@example.test", "missing": [] }`. The holder of D has `"irdNumber": null`, `"dateOfBirth": null` and `"missing": ["IrdNumber"]`.

The part of the tax year read for B: `"managedFundTax": { "summaries": [ { …the summary above… } ], "notices": [] }`.

A record of a file made: `{ "id": "…", "kind": "InvestorCertificates", "taxYear": 2028, "quarter": null, "periodEnd": "2028-03-31", "lines": 5, "investorNumbersMissing": 2, "sha256": "9f2c…", "madeBy": { "id": "…", "name": "Alex Admin" }, "madeAt": "2028-05-10T01:15:00Z" }`.

### 8.2 Errors

No problem code is added. `stale_row_version` and `disabled` are used as they are. Every other refusal is ordinary validation (400 with `errors`).

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| An Adviser or a Customer on a route under `/managed-funds`; a ComplianceOfficer or a SystemAdmin on a write there, the making of a file among them; a Customer on `/users/customers/…` | 403 |
| A fund, a quarter, a Customer or an Account of another Tenant, outside the scope, or unknown; the return figures of a quarter that is not `Applied`; a tax year in which the fund has no quarter | 404 |
| An IRD number that is not 8 or 9 digits or fails the check; a number for a profile whose `irdNumberHeld` is `false` | 400 `errors.IrdNumber` |
| A write of the profile with `irdNumberHeld` `false` while a number is stored | 400 `errors.IrdNumberHeld` |
| A statement, or a batch of it, for a tax year that has not ended or that a fund is not final for | 400 `errors.taxYear` |
| A file for a fund with no IRD number, for a quarter that is not `Applied`, for a tax year that is not final or that has no certificate; the exit notices of a quarter that is not `Applied` | 400 under the empty `errors` key |
| An unknown kind of file, or a field the kind does not take | 400 `errors.Kind`, `errors.FundTaxQuarterId`, `errors.TaxYear` |
| A stale `rowVersion` on the IRD number of a fund | 409 `stale_row_version` |

Cross-tenant or wrong-collection id → **404**, not 403.

---

## 9. UI

The pages of the Adviser Portal are [adviser-portal-fund-tax-statements.md](../adviser-portal/adviser-portal-fund-tax-statements.md) (accepted and landed 2027-01-01): the IRD number on the tax details of a Customer and on the tax settings of a fund, the return figures of a quarter, the tax years of a fund with their unit holders, the making of a file and the list of the files made, the exit notice of a tax line, the tax summaries of an Account, the managed funds of a Customer in a tax year, and the forms of the two reports and of the batch. What a Customer reads is [customer-portal-fund-tax.md](../customer-portal/customer-portal-fund-tax.md) (accepted and landed 2027-01-02): the masked IRD number, the tax summaries of an Account with their lines and the exit notices, and the form of the Fund Tax Statement. What a SystemAdmin reads is [back-office-fund-tax.md](../backoffice/back-office-fund-tax.md) (accepted and landed 2027-01-02): which of the three reports a firm is not granted. It does not show the IRD number of a fund. What follows is what this slice did.

None in this slice. With this slice alone the Customer Portal still showed what it showed: its "Tax details" ignore `irdNumber` and keep "On file" and "Not on file" from `irdNumberHeld`, and its Reports page lists the Fund Tax Statement with "parameters not available in this version" and no form. In both portals an execution of the Fund Exit Notice is left off the lists of executions, as every document made by an event is ([reports.md](reports.md) R21).

### 9.1 Seeds and hosting

- No change to `webapi --seed-demo`, `TestSeed`, the Development smoke seed or the rich seed, except the three catalog rows, which the script inserts, and three more codes in the list of the reports that the demo firm is granted. The seeded fund has no tax settings, so it has no quarter, no summary and no figure. [rich-seed-fund-tax.md](rich-seed-fund-tax.md) gives it them (accepted and landed 2027-01-02).
- The script of §6 runs with the schema applicator on the next start of `webapi` or `worker`.
- No setting of a host, no AppHost resource, no secret, no job and no queue. The outbox delivers the event; the queue `reports` generates the documents.
- The simulator does not change.

---

## 10. Tests

What is tested, and where, is in §13. The feature partition is `ManagedFunds`. The change touches the tax profile, the report pipeline with its batches, the tax year read and the Tax Year Income Summary, so the partitions `Interest`, `Reports`, `TaxYears` and `Outbox` run with it. The simulator and the portals do not change.

The example of §1.1 is in the future, and no run works out a day that is not final. The Domain tests hold its figures as they stand, and so do the unit tests of the four PDFs. The functional tests replay it on the `FundTaxWorld` of [fund-tax.md](fund-tax.md) §10, in tax year 2022: quarter 3 ends on 2021-12-31 and its tax is applied at the price of 2022-01-03; quarter 4 runs from 2022-01-01 to 2022-03-31 and its tax is applied at the price of 2022-04-04. The fund incomes are given, those of quarter 4 on one day with the figures of the whole quarter, and the days with nothing in them are skipped. The attributions, the tax lines and what is applied come from the valuation run. The `assets` of the two last days differ from §1.1, because this fund still owes E the money of the redemption and has priced fewer days.

---

## 11. Locked in this spec

No new ADR. A summary, a figure of a return and a file are sums of results that [ADR 0022](../adr/0022-derived-cost-restated-in-place.md) rule 14 keeps as written, and are stored nowhere themselves. [ADR 0013](../adr/0013-roles-authorization-single-user-table.md) is not touched: no role and no permission is added.

| Item | Lock |
| --- | --- |
| The IRD number of a Customer | Stored on the tax profile, only while `irdNumberHeld` is `true`; checked by its check digit; masked on every read |
| Where it is in full | The Customer's own Fund Tax Statement and Fund Exit Notice, and the certificates file |
| The IRD number of a fund | A field of the fund tax settings, written at any time, read in full |
| The tax summary | Per fund, Account and tax year, from the lines of `Applied` quarters; rounded line by line; worked out on the read, in one place |
| A zero-rated line | `ZeroRated` or `Exited`: no tax and no credit used in any figure of this slice |
| Final | Quarter 4 of the tax year is `Applied` |
| The statement | `customer-fund-tax-statement`: by request and by a batch of `{ taxYear }` for every Customer with a tax line of the year, whatever their choice for automatic reports; only for a final year |
| The exit notice | `customer-fund-exit-notice`: made by `FundTaxQuarterApplied`, one per `Exited` line |
| The yearly ask | A section of the statement, and three fields on the list of MF9; no record of an ask |
| The return figures | Positions 5 to 37 of the periodic return, from the stored rows of an applied quarter; an exited line in the rate 0 and in position 19 |
| Income attributed to nobody | Position 18; no tax |
| The fund tax year | Positions 5 to 18 of the annual reconciliation, as the sums of the summaries |
| The files | `IR852` version `0003`, `IR853` version `0004`, `IR854` version `0005`; made by a TenantAdmin, each making recorded with a hash; the bytes not kept |
| The report of the firm | `fund-tax-return-report`, by fund and tax year |
| The income summary | A part `managedFundTax` of the tax year read and a section 8 of the PDF; in no total |
| Script | One: four columns, one table, three catalog rows |
| Permissions, Transaction types, postings, ports, jobs, pages, seeds | None |

### What was read for this spec

Read on 2026-12-28, from the local copies in `laws/` (roadmap §11): the Tax Administration Act 1994 as at 1 October 2026 (S2), Inland Revenue's guide IR860 of April 2025 (S5), and two sources fetched on that day and added to `laws/`: Inland Revenue's "File Upload Specification, Portfolio Investment Entities (PIE)", version 1.4 of February 2026 (S15), in full but its sections 2 and 3 on myIR, and Inland Revenue's page "Investor statements for multi-rate PIEs", last updated 14 March 2025 (S16), in full. The platform administers and the firm manages (roadmap P1): what a fund returns and tells its investors is the firm's to settle with Inland Revenue, and nothing below makes a document of the platform that return or that notice.

| What this spec does | What was read |
| --- | --- |
| A statement for a tax year, after 31 March, and its day (R15 to R18, R32) | Section 31C(1), (4) of the Tax Administration Act: the notices "must contain the information that the Commissioner considers relevant for a calculation period", and a PIE that uses the quarterly option and is no superannuation fund "must notify the investor— (a) by 31 May after the end of the tax year". S16: "Multi-rate PIEs must send investor statements to their investors"; "You do not need to send us copies of the statements – they are for investors only" |
| What the statement holds (R19 to R21) | IR860 pages 46 to 48, the table "The investor statement includes information we consider relevant": the investor's name and IRD number, the MRP's balance date, "PIR as at year-end", "Taxable income/loss", "Investor expenses less credits for fees", "Gross tax paid/credit", "Tax credits used", which "excludes any foreign tax credits that were not used", "Net tax paid/credited", "The net tax adjustment has been made by: issuing/cancellation of units", the details at the lower rates, the "Zero-rated exitor payment", and for income that had the zero-rate applied the income and each kind of attributed credit. Page 48: "You may also provide the details for each rate instead of using the above format", which R20 does |
| The IRD number is on the statement in full (R6, R19) | The same table: "Investor's IRD number: The IRD number of the investor including IRD numbers of all joint investors" |
| What a person does with the figures (R19, statements 4 to 6) | IR860 page 50: "For the 2021 and future tax years, the PIE income/loss of a resident individual investor, will be automatically included in the PIE calculation as part of their income tax assessment"; "Non-excluded income is income attributed by the MRP that must be included in an investor's tax return", of "a zero-rated investor of a quarterly MRP" among others. Page 52: "Tax is calculated on all PIE income/loss using their correct PIR with a credit given for the tax already paid by the MRP"; a residual value paid to Inland Revenue "will also be recorded on the investor statement. The investor will be entitled to a refundable tax credit of this amount" |
| A notice when a unit holder leaves, made when the quarter is applied (R23, R24) | Section 31C(2): "For an exiting investor and a PIE that calculates and pays tax using the quarterly calculation option ... the notice must be provided for each calculation period in which the exit period falls. The notice must be given by the end of the month following the quarter in which the exit period ends". IR860 page 46. The rate on file is printed because page 53 limits the foreign tax credits of such a person by "the investor's last notified investor rate for the attribution period that ends before the investor exit period" |
| A document is stored and not sent (§2) | Section 31C(9): a notice "may be given electronically to— (a) the investor, if the investor agrees to have the notice given in that way" |
| The yearly ask (R21, R45) | Section 31C(5), (6): "The PIE must, at least once in a tax year, ask an investor to provide their tax rate"; "The PIE must ask a person when they become an investor to provide their tax file number to the PIE. For each investor for whom no tax file number is held, the PIE must, at least once in a tax year, ask the investor to provide their tax file number". IR860 page 42: an investor "should review their PIR annually before the beginning of the MRP's income year" |
| The return of a quarter, and when (R27, R32) | Section 57B(2), (3): "to file a return in the prescribed form— (i) showing the amount of the tax liability of the entity for the period", "by the end of the month that follows the month in which the calculation period ends". IR860 page 57: for a quarter to 30 June, "31 July" |
| The elements of the periodic return (R27, R35) | IR860 pages 58 and 59, each element with its description: "Taxable income ... before adjusting for 'Investor expenses less credits for fees'"; "Income/loss not attributed taxed at top PIR: This is the income or loss the MRP attributes to itself"; "Income/loss of exited zero-rate investors: For quarterly MRPs, this is the income or loss attributed for an exit period to an investor(s)"; "Total income to attribute: Income to attribute across the four PIRs"; "Tax liability/credit ... Do not include details for investors who have had the zero-rate applied. This is net of credits used"; "Net tax liability/credit: 'Tax payable or credit due' plus 'Zero-rated exited investor's tax payment for exit period'"; the credits as "Totals used for non-zero-rated investor". S15 section 4.7.1: the 37 positions of version 0003, and version 0004 "Required for Variable-rate PIEs" |
| The yearly information, and when (R30, R32) | Section 25J: a multi-rate PIE "must deliver the investment income information for the relevant attributed PIE income as set out in schedule 6, table 1, rows 1 to 10, 12, 13, 14, 16, 21, and 22, as applicable, for a tax year ... by ... 15 May after the end of the tax year". Schedule 6 table 1: the name, "The tax file number of the investor, if held by the payer", the contact address, "The date of birth of the investor, if held by the payer", the amount and type of income, the tax, "The notified investor rate of the investor, if applicable", the imputation credits, and the joint owners "if held by the payer" |
| The elements of the annual reconciliation and of a certificate (R30, R36, R37) | IR860 pages 64 to 69: "Investor certificates for each investor are required to be sent to us along with the reconciliation"; Part B, "Total tax credits used ... Exclude excess FTCs that are forfeited"; Part C, "only completed where an investor has had tax calculated at two or all three of the rates greater than zero. It identifies the details where the lower rate or rates ... were applied", with tax credits "attributed ... include those not used"; Part D, "For some MRPs it may be easier to include all zero-rated details here"; "PIR as at year-end: The latest PIR used in a tax calculation requiring a tax payment or credit for the tax year"; "Investor Certificate ID: An ID assigned by the MRP to uniquely identify the certificate". S15 section 4.8: the 18 positions of `IR853` and the 30 of `IR854` version 0005, "For periods from 1 April 2020, version 0005 will always need to be used"; the identifier "will be displayed to the customer, so it should be something which the customer understands"; an investor's number "If invalid or not held, then revert to 000000000"; "Units held at Y/E ... Default is 0.00"; "Home country tax file number ... Enter 0 if not applicable" |
| The form of a file (R34, R38) | S15 section 4.2, "ASCII comma delimited format (csv file format)"; 4.3, "There is no standard file naming required"; 4.7.2, "Each line should be continuous and end with a carriage return (CR) or line feed (LF) character"; appendix 5.2, the characters allowed in a name; the fields of a name, "Invalid characters cannot be used: [ , ],\\,~" |
| The check of an IRD number (R8) | S15 appendix 5.1, in full, with its six examples |
| The number is masked on a read (R6) | The rule of the platform for a unique identifier ([due-diligence-evidence.md](due-diligence-evidence.md) R10 and its source, principle 13 of the Privacy Act 2020, read for that spec and not again) |

Not read for this spec: section 36AB of the Tax Administration Act, which S15 names as the power to prescribe the format; sections 25E to 25I and 25Q; sections 89DA and 113 on amending a filed return; section 139AA and the penalties; the Privacy Act 2020 again; sections 2 and 3 of S15 on myIR, beyond their headings; the sample files on Inland Revenue's GitHub that S15 points to; the specification of the gateway service; IR860 Parts 1, 2, 8 and 9; section 100 of the Financial Markets Conduct Act 2013 and regulations 65 to 68 again, on whether a cancellation of units for tax asks for confirmation information. No amendment made after the versions of the local copies was checked.

Nothing read says how the positions of a periodic return add up when a unit holder has left, whether an income and a loss are told apart per investor or per day, or what the certificate of a person who was only ever zero-rated gives as the rate at the end of the year. The rate 0 for an exited line, the split per unit holder and quarter, and a rate of 0.00 are the platform's readings.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All thirty-three were confirmed as recommended on 2026-12-28. Point 1 is the rest of the roadmap's answer Q16.

1. **The platform stores the IRD number of a Customer** (R4; roadmap Q16). Recommended: yes, on the tax profile. The yearly information asks for it "if held by the payer", Inland Revenue matches a certificate to a person by it, and a file with `000000000` in every line has to be typed over by hand. Alternative: keep it out, as interest-run R2 says, and leave the file with zeros.
2. **`irdNumberHeld` stays, and a number is stored only while it is `true`** (R4, R5). Recommended: the boolean keeps deciding the withholding and the rate, so a firm that stores no number loses nothing. Alternative: work `irdNumberHeld` out from the stored number, which changes the write of the profile and every Customer that has `true` and no number today.
3. **The number is masked on every read, and no read returns it in full** (R6). Recommended: the check digit catches a typing error, so nobody needs to read it back. Alternative: one full read that is recorded, as for the number of an identity document.
4. **The Customer's own documents print the number in full** (R19, R24). Recommended: Inland Revenue lists it among what a statement holds, and the Customer checks it there. Alternative: masked on the documents too.
5. **The IRD number of a fund is a field of the tax settings that can be written at any time** (R7). Recommended. Alternative: a field of the fund, in the body of `PUT /managed-funds/{id}`, which the form of today would clear on every save.
6. **A tax summary is worked out on the read and never stored** (R13). Recommended: its rows no longer change. Alternative: a stored row per Account, fund and tax year, written when quarter 4 is applied.
7. **An amount is rounded to the cent line by line** (R10). Recommended: a year is then the sum of its quarters as printed. Alternative: round the sum of the year once, which can differ from the quarters by a cent.
8. **An `Exited` line counts as not taxed, whatever it stores** (R3). Recommended: it is what the fund did. Alternative: change MF9 so that an exited line stores a tax of 0.
9. **The statement is made only for a final tax year** (R16). Recommended: no estimate, as for every tax report. Alternative: a statement of the year so far, on request.
10. **One statement per Customer and tax year, with a block per fund and Account** (R20). Recommended: one document for a person. Alternative: one document per certificate.
11. **The batch makes a statement for every Customer with a tax line of the year and does not read the choice for automatic reports** (R18). Recommended: the statement is owed to every unit holder once a year. Alternative: only for the Customers it is turned on for, as the Customer Statement.
12. **A person starts the batch** (R18). Recommended: a TenantAdmin, after the last quarter is applied (roadmap P1). Alternative: the platform starts it when quarter 4 of the last fund is applied.
13. **A notice of its own for a unit holder who left, made by an event** (R23). Recommended: section 31C(2) names the end of the month after the quarter, and nobody should have to remember it. This is a third catalog report; the roadmap named two. Alternative: the statement of the year only.
14. **No notice for units cancelled or issued for tax of a unit holder who stays** (§2). Recommended: four documents a year per Account for an entry the Customer can read, and the statement of the year sums it. Alternative: a notice per tax line.
15. **The yearly ask is a section of the statement, and no ask is recorded** (R21, R45). Recommended. Alternative: a record of each ask, with the day and the way, written by a person.
16. **"Notified in this tax year", not "more than a year ago"** (R45). Recommended: the Act counts by the tax year. This refines the roadmap. Alternative: a year back from today.
17. **The return figures are worked out on the read, for an applied quarter only** (R27). Recommended. Alternative: a stored return per quarter.
18. **An exited line is in the rate 0 and again in position 19** (R27). Recommended: "Total income to attribute" is "across the four PIRs", so every line is in one of them. Alternative: in position 19 only.
19. **An income and a loss are told apart per unit holder and quarter** (R27). Recommended: the tax line is what the platform taxes. Alternative: per day, from the attribution lines.
20. **No tax on income that is attributed to nobody** (R29; fund-tax §2). Recommended: shown in position 18 and in words. Alternative: 28% on it as a liability of the fund, which every unit holder would bear through the price.
21. **Three files in Inland Revenue's layout, each a CSV** (R33 to R37). Recommended: the versions that the specification of February 2026 names for a fund with no foreign investor. Alternative: the figures as JSON only.
22. **A file is the answer of a route, not a file of a report execution** (R33). Recommended: the report pipeline stores one PDF per execution, and a second file changes every report. Alternative: an execution with more than one file.
23. **Every making of a file is recorded, with a hash, and the bytes are not kept** (R39). Recommended: the file holds the IRD numbers of every unit holder. Alternative: no record, or the file kept.
24. **Only a TenantAdmin makes a file** (R1, R2). Recommended: `managed-funds.manage`. A ComplianceOfficer and a SystemAdmin read the figures and the masked numbers. Alternative: every reader of the fund.
25. **A missing IRD number, address or date of birth does not stop a file** (R33, R37). Recommended: Inland Revenue's layout has a value for each, and the read lists who lacks what. Alternative: refuse the file until every certificate is whole.
26. **The certificate reference is the deposit reference of the Account and the tax year** (R11). Recommended: it is stable, at most 14 characters, and the Customer knows it. Alternative: a number of its own, stored.
27. **The name and the address are those of the approved due diligence submission, read when the document is made** (R12). Recommended: the legal name. Alternative: the `Name` of the Customer, which is not the legal name.
28. **The Fund Tax Return Report is one PDF per fund and tax year, with every applied quarter** (R40). Recommended. Alternative: one report per quarter and one per year.
29. **The income summary gets a section of its own, after section 7, in no total** (R42, R43). Recommended: the numbers of its sections do not move. Alternative: a group among the dividends.
30. **Both tax years stand as they are in one answer** (R42). Recommended: the report says that they differ by 13 hours. Alternative: cut the days of a fund by New Zealand time, which MF8 decided against.
31. **No new permission** (R1). Recommended. Alternative: a permission for the IRD number, or for the files.
32. **The words** (R3; roadmap Q24). Recommended: unit holder tax summary, fund tax year, return figures, Inland Revenue file, certificate reference; the reports are the Fund Tax Statement, the Fund Exit Notice and the Fund Tax Return Report. Alternative: Inland Revenue's own words, "investor statement" and "investor certificate", which would read as a claim.
33. **One spec for MF10, with no page and no seed** (§9). Recommended: the summary serves all four parts. Alternative: the IRD number in a spec of its own.

Six glossary terms are new, in [glossary.md](../glossary.md): **Unit holder tax summary**, **Fund tax year**, **Inland Revenue file**, **Fund Tax Statement**, **Fund Exit Notice** and **Fund Tax Return Report**.

### Found while writing

- **The roadmap named two catalog reports; this spec has three.** The notice of a unit holder who left has its own trigger and its own content (point 13).
- **The Act and Inland Revenue's page differ on when an exited investor is told.** Section 31C(2) says the end of the month after the quarter, and allows 30 June only when the fund paid tax voluntarily. The page (S16) says the fund "can choose either" 30 June or the end of the month after the quarter. The platform makes the notice at once, which meets both.
- **Inland Revenue's examples of a periodic return in the guide have 36 fields, and the layout has 37.** The specification says that its examples "are illustrative only and not to be copied". The platform follows the table of positions. Nobody has put a file of the platform through myIR's test: a firm does that before it relies on one (roadmap P9).
- **The guide asks for the details at the lower rates of "a trustee investor who notified a 28% PIR" only.** The statement prints each rate for every unit holder, which the guide allows.
- **The quarter read of MF9 sums an exited line's tax and credits.** `totals.tax` and `totals.imputationCreditsUsed` of a quarter are larger than what the return figures give. The read is not changed; the two are different sums, and the names do not say so.
- **A company that notified nothing is certified as taxed at 28%.** Inland Revenue treats it as zero-rated all the same, with a credit for the tax in its own return ([fund-tax.md](fund-tax.md) §11). The certificate says what the fund did.
- **"Total investment asset value" is asked for once a year, and the platform gives it for every quarter**: the `assets` of the fund valuation of the last day, with the receivables in it.
- **The statement is due by 31 May and the yearly information by 15 May.** The platform shows both days and reminds nobody (R32). The batch of §1.1 is asked for on 6 April and the certificates are made on 10 May; nothing ties the two.
- **A quarter that waits makes no document.** A fund whose income waits for a classification, or whose quarter is held, has no return figures, and its unit holders get no statement, however late it is.
- **A firm may make a file, change a Customer's address, and make it again.** Both are recorded with their hashes. Only the firm knows which one it uploaded.
- **Two Customers may store the same IRD number.** Nothing compares them.
- **A unit holder whose units were cancelled for tax still gets no document at the time.** Whether the Financial Markets Conduct Act asks for confirmation information for such a cancellation was not read, as for MF9 (point 14).
- **A phone number is still not held.** Position 28 of a certificate is empty.
- **A certificate reference repeats across funds.** A Customer with one Account in two funds has the same reference in both; each fund is a payer of its own, and the statement prints the reference under each fund.
- **The Customer Portal's Reports page lists every granted Customer-scoped report that allows `manual`** ([customer-portal.md](../customer-portal/customer-portal.md) C7). For one it has no form for it shows "parameters not available in this version", checked in the code at acceptance.
- **[fund-tax.md](fund-tax.md) R45 says that no domain event is raised and no document is made.** This slice adds one of each to the moment a quarter is applied.

### Found at acceptance

Checked against the code on 2026-12-28 and written into the rules. The figures of §1.1 were worked out again and hold.

- **A stored number moves the `rowVersion` of the profile** (R5, R52). The spec in review said that it does not. The column is a `rowversion` of the row the number is on, so every write of the row moves it. It is also the safer rule: a form that was open before the number was stored cannot save "not held" over it.
- **`everyCustomer` stays `false`** (R18, R48). The Adviser Portal reads the flag as "takes a batch of a period" and would have offered a TenantAdmin a form that this report always refuses. This slice changes no page.
- **A batch side came with a schedule side, two days and a check of the valuation runs** (R18, §7). The Fund Tax Statement has none of the three, so the batch side stands alone, and says itself what it checks and who its Customers are.
- **The income summary has no section 7 when nothing was paid** (R43). The line of the notice then goes under the table of section 8.
- **The clock is checked before the scope** (R16), as the FIF report does whose parameters it takes.
- **The script grants no report** (§6). The demo firm is granted the reports of a list in the code, and so were the Unit Confirmation and the Pricing Error Notice.
- **A host logs each command with its text** (R6). A command with an IRD number must not print it.

### Found while building

- **The invented deposit references of §1.1 fail the check symbol of a deposit reference.** They are texts of the example only. The references of the tests are generated.
- **The route of a fund's IRD number refuses a body without the field** (R7): `IrdNumber is required; send null to remove it.` A missing field and a `null` would otherwise be the same, and a form that left it out would remove the number.
- **A Customer with no approved due diligence record counts as a person** (R12), so `missing` names `DateOfBirth` for them too.
- **An email address that the layout does not take is left out of a certificate, not cleaned** (R37): one with a space, with a character outside the layout's list, or longer than 255. A cleaned address would be another person's or nobody's.
- **An IRD number is plain text in the database** (R4, R7). No rule here asks for encryption of the column. What is masked is every read.
- **`documents` is always an object** (R25). Its `exitNotice` is `null` on a line with another outcome, and on an `Exited` line with no notice yet.
- **The exit notice does not read the Transaction of the line** (R24). Nothing that it prints needs it.
- **A notice asked for by the route of R26 names the person who asked**, as any execution with a requester does. One made by the event names nobody.
- **A heading could stand alone at the end of a page.** Found with the statement, which can run to a second page. A heading now moves to the next page with the start of what it heads, in the Trade Confirmation, the Trade Cancellation Notice, the Unit Confirmation, the Pricing Error Notice and the two documents of this slice, which share the layout.
- **A loss is printed as "Tax loss" with a figure above 0** (R20), and the three tax columns of a line that is not taxed are empty.

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-28). The part marked "With the code" changed when it landed.

| Doc | Change |
| --- | --- |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | §9 row 10: accepted. MF10: its spec and what it decided. §8: Q16 for the number. MF11 and MF12: what R51 leaves to them. §11: S15 and S16, and what was read of S2 and S5; §11.1, the row of the forms and the file layout |
| [interest-run.md](interest-run.md) | R2: the profile may hold the IRD number; "The platform never stores the IRD number" goes. R5, R8: the two routes and the field. R6: the refusal of R5, and what moves the `rowVersion`. History row |
| [customers.md](customers.md) | The IRD number as a sub-resource of the tax profile |
| [fund-income.md](fund-income.md) | R4, R5, R28: `irdNumber` on the tax settings and its write. R32: answered here. History row |
| [fund-tax.md](fund-tax.md) | R23, R24, R45: the event `FundTaxQuarterApplied`, and the notice it makes. R38: the three fields and the three filters. R40, R41: `documents` on a line, `MakeExitNotices`. R44: answered here. History row |
| [reports.md](reports.md) | The three reports in the overview. R19, R20: a report whose batch side reads no choice. R21: the Fund Exit Notice among the reports made by an event. History row |
| [report-batches.md](report-batches.md) | R4: the Fund Tax Statement takes a batch, with `everyCustomer` `false`. R5, R6: its parameters and its refusal. R7: its Customers. R18: no schedule for every Customer. R31, R32, R35: a report that takes a batch has a choice only when its batch side reads one. History row |
| [income-summary.md](income-summary.md) | R1, R13: `managedFundTax`. R25, R31, R32: the sentence, the notice and a year with nothing paid. A new R37 for section 8. R33: the reason for no IRD number. History row |
| [tax-year-events.md](tax-year-events.md), [closed-tax-year.md](closed-tax-year.md) | A note that the tax year read carries the part of the managed funds, cut by UTC date, and that `closed` does not speak for it |
| [fif-report.md](fif-report.md) | R26: the reason for no IRD number, found at acceptance. The report is as it was |
| [due-diligence-evidence.md](due-diligence-evidence.md), [due-diligence-records.md](due-diligence-records.md) | R10 and R12: the IRD number is stored on the tax profile, and still not on the record |
| [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | R19: an IRD number is never in a due diligence file |
| [fund-pricing-errors.md](fund-pricing-errors.md), [fund-dealing.md](fund-dealing.md) | Pointers: two more documents of a fund that follow the Unit Confirmation |
| [compliance-role.md](compliance-role.md) | The reads of this slice among what a ComplianceOfficer reads; the making of a file is not |
| [outbox.md](outbox.md) | The event and its handler |
| [api-design.md](../api-design.md) | The routes of §8 in the catalog |
| [domain-model.md](../domain-model.md), [database-design.md](../database-design.md) | The types of §5 and the tables of §6 |
| [glossary.md](../glossary.md) | The six terms. "Tax profile" no longer says that the IRD number is not stored |
| [function-plan.md](../function-plan.md) | §7, the row "A managed fund of the firm". With the code: §3, what is built |
| [features/README.md](README.md), [README.md](../README.md) | The row of this spec; "Current work" names it |
| `laws/INDEX.md` | The two files added, and what was read of the Tax Administration Act 1994 and of IR860 |

[customer-statement.md](customer-statement.md) is not changed: the Customer Statement of a period prints the entries for tax as MF9 gave them ([fund-tax.md](fund-tax.md) R32).

---

## 13. Where the code and its tests are

Functional tests are in `tests/Application.FunctionalTests/ManagedFunds/` unless a path is given, on the shared `FundTaxWorld` with `FundTaxDb` and `FundTaxHttp`. The Application code is in `src/Application/ManagedFunds/Tax/` and the Domain code in `src/Domain/ManagedFunds/` unless a path is given. The unit tests of a document are in `tests/Application.UnitTests/Reports/`.

| Part | Code | Tests |
| --- | --- | --- |
| The script and the mapping (§6) | `database/schema/0112_fund_tax_statements.sql`; `src/Infrastructure/Data/Configurations/InlandRevenueFileConfiguration.cs`, `CustomerTaxProfileConfiguration.cs`, `FundIncomeConfiguration.cs`; `src/Infrastructure/Data/DemoCatalog.cs` | integration `AppliedSchema/FundTaxStatementsSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs`, `ReportsSchemaTests.cs` |
| The IRD number and its mask (R4, R5, R8) | `src/Domain/Tax/IrdNumber.cs`; `src/Domain/Entities/CustomerTaxProfile.cs` | unit `Tax/IrdNumberTests.cs`, `Tax/CustomerTaxProfileIrdNumberTests.cs` |
| The routes of a Customer's number (R1, R5, R6) | `src/Application/Interest/TaxProfiles/StoreCustomerIrdNumber.cs`, `TaxProfileDto.cs` | unit `Interest/StoreCustomerIrdNumberCommandTests.cs`; functional `Interest/CustomerIrdNumberRouteTests.cs` |
| The number of a fund (R7) | `FundTaxSettings.cs`; `src/Application/ManagedFunds/Income/SetFundIrdNumber.cs` | unit `ManagedFunds/FundTaxSettingsTests.cs`; functional `FundIrdNumberTests.cs` |
| The tax summary (R3, R9 to R11, R14) | `UnitHolderTaxSummary.cs`; `UnitHolderTaxSummaries.cs` | unit `ManagedFunds/UnitHolderTaxSummaryTests.cs`; functional `FundTaxSummaryRouteTests.cs` |
| The holder, the fund tax year and their reads (R12, R13, R30 to R32, R47, R49) | `UnitHolderParticulars.cs`, `FundTaxYear.cs`; `UnitHolderParticularsReader.cs`, `FundTaxYearQueries.cs`, `AccountFundTaxSummaries.cs` | unit `ManagedFunds/UnitHolderParticularsTests.cs`, `FundTaxYearTests.cs`; functional `FundTaxSummaryRouteTests.cs` |
| The return figures of a quarter (R27 to R29, R46) | `QuarterReturnFigures.cs`; `GetFundTaxQuarterReturn.cs` | unit `ManagedFunds/QuarterReturnFiguresTests.cs`; functional `FundTaxReturnRouteTests.cs` |
| The Fund Tax Statement (R15 to R17, R19 to R22) | `src/Application/Reports/FundTaxStatement/`, `FundTaxText.cs`, `CustomerTradeConfirmation/TradeConfirmationPdf.cs` | unit `FundTaxStatement/`, `CustomerTradeConfirmation/TradeConfirmationPdfPagesTests.cs`; functional `Reports/FundTaxStatementTests.cs` |
| Its batch, and a batch side that stands alone (R18) | `src/Application/Reports/IReportRequests.cs`, `PeriodBatches.cs`, `ReportBatchRunner.cs`, `Commands/RequestReportBatch/RequestReportBatch.cs` | functional `Reports/FundTaxStatementBatchTests.cs`, `Reports/Batches/` |
| The event, the Fund Exit Notice and its route (R23 to R26) | `src/Domain/Events/FundTaxQuarterApplied.cs`; `src/Application/Reports/FundExitNotice/`; `MakeFundExitNoticesOfQuarter.cs`, `FundTaxQuarterReader.cs` | unit `FundExitNotice/`, `ManagedFunds/FundTaxQuarterTests.cs`; functional `FundExitNoticeTests.cs`; integration `Data/WorkerOutboxHandlersTests.cs` |
| The three files, their record and their list (R33 to R39) | `InlandRevenueFileLayout.cs`, `InlandRevenueFile.cs`; `MakeInlandRevenueFile.cs`, `GetInlandRevenueFiles.cs` | unit `ManagedFunds/InlandRevenueFileLayoutTests.cs`; functional `InlandRevenueFileTests.cs` |
| The Fund Tax Return Report (R40, R41) | `src/Application/Reports/FundTaxReturn/` | unit `FundTaxReturn/`; functional `Reports/FundTaxReturnReportTests.cs` |
| The tax year read and section 8 of the income summary (R42 to R44) | `src/Application/TaxYears/CustomerTaxLedger.cs`, `Queries/GetCustomerTaxYear/`; `src/Application/Reports/Tax/CustomerIncomeSummary/` | unit `Tax/CustomerIncomeSummary/ManagedFundIncomeSectionTests.cs`; functional `TaxYears/ManagedFundTaxTests.cs` |
| The list of unit holders (R45) | `UnitHolderTaxDetails.cs` | functional `UnitHolderTaxDetailsTests.cs`, `FundTaxRouteTests.cs` |
| What stays as it was (R52) | — | functional `CountedOnceTests.cs`, `FundTaxPaymentTests.cs` |

---

## 14. History

| Date | Change |
| --- | --- |
| 2026-12-28 | Written for review (managed fund roadmap MF10) |
| 2026-12-28 | Accepted. The thirty-three points of §11 confirmed as recommended, the rest of Q16 of the roadmap among them; the docs of §12 changed. "Found at acceptance" added to §11: R5, R6, R16, R18, R43, R48, R52, §6, §7 and §9 |
| 2026-12-28 | Landed. "Found while building" added to §11. §10 and §13 say what is tested and where; the test plan and the suggested commits they held are gone |
| 2026-12-29 | [fund-update.md](fund-update.md) accepted: R51, answered. No rule changed. Accepted 2026-12-29, landed 2026-12-29 |
| 2026-12-29 | [fund-limits.md](fund-limits.md) accepted: R3, R16, R30, the last quarter that a fund has in a tax year. R51, answered. Accepted 2026-12-29, landed 2026-12-29 |
| 2027-01-01 | [adviser-portal-fund-tax-statements.md](../adviser-portal/adviser-portal-fund-tax-statements.md) accepted: R18, R51, §8 and §9, the pages of the Adviser Portal. No rule changed. Landed 2027-01-01 |
| 2027-01-02 | [customer-portal-fund-tax.md](../customer-portal/customer-portal-fund-tax.md) accepted: §9, what a Customer reads is that file. No rule changed. Landed 2027-01-02 |
| 2027-01-02 | [back-office-fund-tax.md](../backoffice/back-office-fund-tax.md) accepted: §9, what a SystemAdmin reads is that file. No rule changed. Landed 2027-01-02 |
| 2027-01-02 | [rich-seed-fund-tax.md](rich-seed-fund-tax.md) accepted: R51 and §9.1, what the rich seed shows is that file; a tax year is final on some run days only. No rule changed. Landed 2027-01-02 |
| 2027-01-02 | [fund-tax.md](fund-tax.md) R29 changed: R41, the payment of a quarter that is settled in part |
