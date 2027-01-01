---
title: "Adviser Portal — Managed funds: the tax year, the statements and the figures for Inland Revenue"
status: accepted
language: en
created: 2026-12-29
updated: 2027-01-01
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal.md
  - adviser-portal-page-structure.md
  - adviser-portal-nav-groups.md
  - adviser-portal-managed-funds.md
  - adviser-portal-fund-dealing.md
  - adviser-portal-fund-income.md
  - adviser-portal-fund-tax.md
  - adviser-portal-fund-limits.md
  - adviser-portal-reports.md
  - adviser-portal-dashboard.md
  - adviser-portal-closed-tax-year.md
  - adviser-portal-due-diligence-file.md
  - ../customer-portal/customer-portal-fund-tax.md
  - ../backoffice/back-office-fund-tax.md
  - ../roadmaps/managed-fund-roadmap.md
  - ../features/fund-tax-statements.md
  - ../features/fund-tax.md
  - ../features/fund-income.md
  - ../features/fund-limits.md
  - ../features/interest-run.md
  - ../features/reports.md
  - ../features/report-batches.md
  - ../features/trade-confirmation.md
  - ../features/income-summary.md
  - ../features/tax-year-events.md
  - ../features/compliance-role.md
  - ../features/rich-seed-fund-tax.md
  - ../glossary.md
---

# Adviser Portal — Managed funds: the tax year, the statements and the figures for Inland Revenue

Portal cut for the tax year of a managed fund. It is the fourth of the nine specs of §9.1 of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md), the pages that the order still owes, and it draws the item **MF10**. It consumes [features/fund-tax-statements.md](../features/fund-tax-statements.md), accepted and landed on 2026-12-28. Backend contracts live in that Feature Spec. This file owns the page scope, the field bindings, the words and the acceptance rows `TS` in the Adviser Portal.

It adds the tab **Tax years** of the page "the tax of a fund", with the page of one tax year, its unit holders and the Inland Revenue files; the return figures of an applied quarter and "Make exit notices" on the page of a quarter; the Fund Exit Notice as a link on a tax line; the IRD number of a fund; the IRD number of a Customer on the tab Tax details; the tax summaries of an Account; the managed funds of a Customer in a tax year; and the forms of the Fund Tax Statement, of its batch and of the Fund Tax Return Report.

It needs **no server change**. Every route it calls is under a prefix that the BFF proxies today: `/managed-funds`, `/users`, `/accounts` and `/reports`.

**Status is `accepted`** (2027-01-01), landed 2027-01-01. Its eighteen points were confirmed as recommended ("Points confirmed"). What building it found is in "Found while building". It is built after [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) and [adviser-portal-fund-income.md](adviser-portal-fund-income.md), which have landed: the first opens the tabs Quarters and Unit holders and the tax lines of an Account, the second the page "the tax of a fund" with its tab Overview.

Nothing on a page of this cut says that a fund is a portfolio investment entity, that a figure is the one a return of Inland Revenue asks for, that a document is the notice an Act asks for, or that Inland Revenue takes a file the platform makes (fund-tax-statements, the paragraph before §1; roadmap P9). A page says what the platform summed from the rows it stored, under which name of Inland Revenue's layout, and what a person made and when. No page says that a file was filed.

Backend prerequisites (landed): the routes of fund-tax-statements §8; `irdNumber` on the fund tax settings and on the tax profile; `documents` on a tax line; `MakeExitNotices` in `allowed` of an applied quarter; `rateNotifiedInTaxYear`, `rateLastNotifiedOn` and `irdNumberStored` on the list of unit holders; `managedFundTax` on the tax year read (fund-tax-statements R48); the three catalog rows, granted to the demo firm.

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- The tab **Tax years** of the page "the tax of a fund", sixth of six: the tax years of the fund, and the Inland Revenue files that were made.
- The page of one tax year: the fund tax year under the names of Inland Revenue's annual reconciliation, its quarters, its unit holders as a certificate names them, the files of the year, and the two files a TenantAdmin makes of it.
- On the page of a quarter: the return figures of an applied quarter, the periodic return file, and "Make exit notices".
- The Fund Exit Notice of a tax line, as a link, on the lines of a quarter and on the tax lines of an Account.
- On the tab Overview of the tax page: the IRD number of the fund.
- On the tab Unit holders: two columns and three filters.
- On the tab Tax details of the customer page: the IRD number of the Customer, stored, changed and removed; and the managed funds of the Customer in a tax year.
- On the page of an Account: the tax summaries of the Account, with the tax lines.
- On the Reports tab of the customer page: the form of the Fund Tax Statement. On `/reports`: its batch and the form of the Fund Tax Return Report.
- A ComplianceOfficer reads the pages under `/managed-funds` and makes no file.

**Out**

- Filing and paying. The platform has no connection to Inland Revenue (fund-tax-statements §2). No page has a button that sends anything.
- A page that shows the content of a file, or keeps one. A file is saved through the browser and is made again from the same rows.
- A record that a file was uploaded to myIR, or that the firm asked a unit holder for a rate (fund-tax-statements R39, R45).
- A full read of the IRD number of a Customer. No read gives it (fund-tax-statements R6).
- A page of a tax year of a Customer with its events, its interest and its income. No page of this portal shows a tax year (tax-year-events §9); this cut shows one part of the read (point 11).
- A list of the executions made by an event (adviser-portal-reports, "Still open").
- The tab Overview and the form of the tax settings: [adviser-portal-fund-income.md](adviser-portal-fund-income.md). The quarters, their lines, the release, the payment, the investor rate notice and the list of unit holders: [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md). The last PIE day: [adviser-portal-fund-limits.md](adviser-portal-fund-limits.md).
- What a Customer reads: [customer-portal-fund-tax.md](../customer-portal/customer-portal-fund-tax.md). The Back Office: [back-office-fund-tax.md](../backoffice/back-office-fund-tax.md).
- The seed. The seed is [features/rich-seed-fund-tax.md](../features/rich-seed-fund-tax.md). The pages are proved with fixtures.

---

## Routes

Routes in **bold** are new. The others are opened by the spec named, or exist today.

| Path | Who | Notes |
| --- | --- | --- |
| **`/managed-funds/:id/tax/years`** | TenantAdmin, ComplianceOfficer | Tab Tax years of the tax page |
| **`/managed-funds/:id/tax/years/:taxYear`** | TenantAdmin, ComplianceOfficer | The page of a tax year, under the tab Tax years |
| `/managed-funds/:id/tax` | as it is | Tab Overview ([adviser-portal-fund-income.md](adviser-portal-fund-income.md)): the IRD number of the fund |
| `/managed-funds/:id/tax/quarters/:quarterId` | as it is | The page of a quarter ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md)): the return figures, the periodic return file, "Make exit notices", the notice of a line |
| `/managed-funds/:id/tax/unit-holders` | as it is | Tab Unit holders (the same spec): two columns, three filters |
| `/customers/:id/tax` | TenantAdmin, Adviser | Tab Tax details: the IRD number; the managed funds in a tax year |
| `/customers/:id/reports` | TenantAdmin, Adviser | The form of the Fund Tax Statement |
| The page of the tax lines of an Account | as it is | Where [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) lists the tax lines (as written today, `/accounts/:id/fund-tax`, under the tab Holdings): the tax summaries of the Account; the notice of a line |
| `/reports`, `/reports/batches`, `/reports/batches/:id` | TenantAdmin | The batch of the Fund Tax Statement; the form of the Fund Tax Return Report; the words of a batch of a tax year |

The two new routes keep the header and the tabs of the tax page, with Tax years current, and the nav item Fund tax is current on them. Each is added to the paths a sign-in may return to. `:taxYear` that the server refuses (400 `errors.TaxYear`) or does not find (404: the fund has no quarter in it) shows the portal's not-found page. An Adviser on a route under `/managed-funds` sees `/forbidden`, as today. "May write" in this file means a TenantAdmin under `/managed-funds` and on `/reports`, and a TenantAdmin or an Adviser on the customer page.

---

## Calls

`F` stands for `/managed-funds/{id}`, `C` for `/users/customers/{customerId}`.

| Call | When | Notes |
| --- | --- | --- |
| `GET F/tax-years?page=&pageSize=20` | The tab Tax years | The latest first |
| `GET F/tax-years/{taxYear}` | The page of a tax year | |
| `GET F/tax-years/{taxYear}/unit-holders?accountId=&missing=&page=&pageSize=20` | The page of a tax year, its unit holders | `missing` is one or more of `IrdNumber`, `Address`, `DateOfBirth`, comma-separated |
| `GET F/inland-revenue-files?kind=&taxYear=&page=&pageSize=20` | The tab Tax years; the page of a tax year, with its `taxYear` | The newest first |
| `POST F/inland-revenue-files` | "Make … file" | Answers `text/csv`. A call of its own, outside the portal's cache of reads; see "Inland Revenue files" |
| `GET F/tax-quarters/{quarterId}/return` | The page of a quarter whose `status` is `Applied` | Not sent for another status: it would answer 404 |
| `POST F/tax-quarters/{quarterId}/exit-notices` | "Make exit notices" | No body. 204 |
| `PUT F/tax-settings/ird-number` | The IRD number of the fund | `irdNumber` and the `rowVersion` of the settings read. The read `GET F/tax-settings` is that of the tab Overview |
| `GET F/unit-holder-tax-details?rateNotifiedInTaxYear=&irdNumberHeld=&irdNumberStored=` | The tab Unit holders | The three filters join those of [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) on its one call |
| `PUT C/tax-profile/ird-number`, `DELETE C/tax-profile/ird-number` | The IRD number of a Customer | `{ irdNumber }`; no body. 204. The read `GET C/tax-profile` is that of the tab today |
| `GET C/tax-years/{taxYear}` | "Show" in the section "Managed funds in a tax year" | Only when a person asks. The page binds `managedFundTax` and nothing else of the answer |
| `GET /accounts/{accountId}/fund-tax-summaries?page=&pageSize=20` | The page of an Account, with its tax lines | The latest tax year first |
| `GET /reports/executions/{executionId}/download` | The link "Exit notice" | As a trade document (adviser-portal-reports D126) |
| `POST /reports/executions/{executionId}/retry` | "Make again" at a notice that failed, TenantAdmin | 202 |
| `POST /reports/request` | The Fund Tax Statement; the Fund Tax Return Report | `{ reportId, parameters }` |
| `POST /reports/batches` | The batch of the Fund Tax Statement | `{ reportId, parameters: { taxYear } }` |
| `GET /managed-funds?pageSize=100`, `GET F/tax-years?pageSize=100` | The form of the Fund Tax Return Report | The History of `/reports` names a fund from the first |

---

## Dates, amounts and words

- An amount is in NZD and is shown with the 2 decimals the server sent, with a minus sign when it is below 0. `unattributedAmount` is shown with its 8 decimals. Units are shown as the register shows them. A rate is shown as the server sent it, with "%". The portal adds, rounds and compares nothing: each figure is a field. A page that shows two figures which the Feature Spec says are equal (position 33 and the tax payable of a quarter) shows both as they came.
- Every day is a UTC date, as on every page of a fund. The tax year `Y` of a fund is 1 April `Y − 1` to 31 March `Y` by UTC date, and is written "Tax year <Y>". An instant (`storedAt`, `madeAt`) is shown as the portal shows an instant.
- The IRD number of a fund is shown as the nine digits the server sent. The IRD number of a Customer is shown only as the server masks it, `****1981`.
- A figure of a return or of a tax year stands in a table with three columns: Position, Element, Figure. The position and the element are Inland Revenue's, as fund-tax-statements §4.6 gives them, and are written in the tables below.

| Value | Shown as |
| --- | --- |
| A tax year or a summary with `final` `true` | "Final" |
| `final` `false` with a `through` | "Not final: applied through <through>" |
| A tax year with `through` `null` | "No quarter applied yet" |
| A tax year or return figures with `complete` `false` | "A day of income was not complete" |
| Kind of a file: `PeriodicReturn`, `AnnualReconciliation`, `InvestorCertificates` | "Periodic return file (layout IR852)", "Annual reconciliation file (layout IR853)", "Certificates file (layout IR854)" |
| `holder.missing`: `IrdNumber`, `Address`, `DateOfBirth` | "IRD number", "Address", "Date of birth" |
| `holder.irdNumber` `null` | "None stored" |
| Status of a quarter in `quarters`: `Held`, `Ready`, `Applied` | The words that [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) gives the status of a quarter |
| `documents.exitNotice.status`: `Succeeded` | The link "Exit notice" |
| `Queued`, `Running` | "The exit notice is being made." |
| `Failed` | "The exit notice could not be made." |
| `Succeeded`, for a ComplianceOfficer | "Exit notice made", with no link |
| `rateChanged` `true` | "The rate changed in the year." |
| `rateNotifiedInTaxYear`: `true`, `false` | "Yes", "No" |
| `rateLastNotifiedOn` `null` | "Never" |
| `irdNumberStored`: `true`, `false` | "Stored", "Not stored" |
| Tax profile: `irdNumberHeld` `false` | "Not held" |
| `irdNumberHeld` `true`, `irdNumber` `null` | "Held by the firm, not stored here" |
| `irdNumber` not `null` | `irdNumber.masked` |
| `netTax` above 0; below 0 | The figure with "paid for the unit holder"; with "credited to the unit holder" |
| Notice `FundTaxYearNotFinal` | "<fund name>: the tax of this fund for tax year <Y> is not final. The row shows the quarters applied so far." |
| A batch whose `parameters` has `taxYear` | "Tax year <taxYear>" in the place of the period |

A tax year that is not final, a holder with something missing, a notice that failed and a fund with no IRD number have the tone of something that waits for a person. Everything else is plain text.

---

## The tab Tax years

`/managed-funds/:id/tax/years`. Two sections. Over them: "A tax year is the tax lines of this fund's applied quarters, summed for each unit holder and for the fund. The platform sums what it stored. It files nothing with Inland Revenue and pays nothing."

### Tax years

A table from the list call, the latest first: Tax year (a link to the page of the tax year), Days ("<from> to <to>"), State (the words of `final` and `through`, and under them the words of `complete` `false`), Certificates (`certificateCount`), Total income or loss (`totalIncome`), Tax paid or credited (`taxPaid`), Without an IRD number (`holdersWithoutIrdNumber`). A pager. With none: "This fund has no tax year yet. A tax year starts with the first quarter of the fund."

### Inland Revenue files

A table from the list of the files made, the newest first: Made (`madeAt`), Kind, Tax year, Quarter ("Quarter <quarter>", empty when `null`), Period end (`periodEnd`), Lines (`lines`), Without an IRD number (`investorNumbersMissing`, on a certificates file only), Hash (the first 12 hex digits of `sha256`, with "Copy", which copies all 64), Made by (`madeBy.name`). Filters Kind and Tax year, in the address. A pager. With none: "No file was made." With a filter that finds nothing: "No file is in this filter."

Over the table: "Each row says that a person made a file, and what it held. It does not say that the file was filed. The platform keeps no file: one is made again from the same rows, and its hash differs when a name, an address or an IRD number changed since."

The tab has no button that makes a file. A file is made where its figures are: on the page of a quarter and on the page of a tax year (point 2). Under the table: "A periodic return file is made on the page of its quarter. The two files of a tax year are made on the page of the tax year."

---

## The page of a tax year

`/managed-funds/:id/tax/years/:taxYear`, from `GET F/tax-years/{taxYear}`. A heading "Tax year <taxYear>" with "<from> to <to>" and the words of `final` and `through`.

- When `final` is `false`: "The year is not final. The figures are of the quarters applied so far, and no file of the year can be made."
- When `complete` is `false`: "A quarter of this year was held and released: a day of its income was not complete. The figures are what the platform did."
- A grid: "IRD number of the fund" (`fundIrdNumber`, or "Not set" with a link to the tab Overview); "Currency" (`currency`); "15 May after the tax year" (`informationDueOn`); "31 May after the tax year" (`statementsDueOn`). Under the two days: "The platform works these two days out from the tax year: the first for the yearly information for Inland Revenue, the second for the statements to unit holders. It sends no reminder and stops nothing on either day." A day that has passed has no tone and no mark.

### Quarters

A table from `quarters`, oldest first: Quarter ("Quarter <quarter>", a link to the page of the quarter), Days ("<from> to <to>"), Status.

### The year

Over the table: "The sums of the tax summaries of this fund's unit holders, under the names and the positions of Inland Revenue's annual reconciliation. The platform does not say that a figure is the one a return asks for."

| Position | Element | Figure |
| --- | --- | --- |
| 5 | Period end date | `periodEnd` |
| 6 | Total number of certificates | `certificateCount` |
| 7 | Total income/loss | `totalIncome` |
| 8 | Total tax credits used | `totalTaxCreditsUsed` |
| 9 | PIE tax paid / credited | `taxPaid` |
| 10 | Taxable income/loss taxed at low and/or mid rate(s) | `lowerRates.attributedIncome` |
| 11 | PIE tax paid / credited at low and/or mid rate(s) | `lowerRates.netTax` |
| 12 | Total tax credits on income at low and/or mid rate(s) | `lowerRates.creditsAttributed` |
| 13 | Zero-rated exited investor taxable income/loss | `zeroRatedIncome` |
| 14 | Total zero-rated attributed foreign tax credits | `zeroRatedForeignTaxCredits` |
| 16 | Total zero-rated attributed IC tax credits | `zeroRatedImputationCredits` |
| 18 | Zero-rated exited investor's tax payment for exit period | `exitedInvestorsTaxPayment` |

A last row, with no figure of a read: "Positions 15 and 17 are 0.00 in every file: the platform holds no other tax credit and no RWT credit of a fund." Under the table: "Position 13 holds every line that the fund did not tax: of a unit holder who left, and of one who notified 0%."

### Unit holders

A table from the unit holders call, in the order of the server: Customer (`customerName`, a link to the Customer), Account (`accountName`, a link to the Account), Name on the certificate (`holder.name`, which opens the dialog below), IRD number (`holder.irdNumber`, masked, or "None stored"), Reference (`certificateReference`), Rate at the end of the year (`rateAtYearEnd` with "%", and the words of `rateChanged`), Total income or loss (`attributedIncome`), Credits used (`creditsUsed`), Tax paid or credited (`netTax`), Not taxed by the fund (`zeroRatedIncome`), Missing (the words of `holder.missing`, joined by a comma; empty when the list is empty).

- A filter **Missing**, with three boxes: IRD number, Address, Date of birth. It sends `missing` with the names ticked and keeps the unit holders who lack one of them or more. The filter and the page are in the address, and so is `accountId`, which a link from another page may set and which the page shows as "One account only" with "Show all".
- For a person who may write the tax profile of a Customer, a row whose `missing` has `IrdNumber` has the link "Tax details", to `/customers/:customerId/tax`. For a ComplianceOfficer it is not shown.
- Over the table: "One row is one certificate: one Account in this fund. A name, an address and a date of birth are those of the approved due diligence record, read now. A file reads them again when it is made. A unit holder with something missing is still written to the file, with the value Inland Revenue's layout gives for it."
- With none: "No unit holder has a tax line in an applied quarter of this tax year."

**The dialog of a certificate**, opened by the name: "What a certificate line of <certificateReference> would hold, read now." Two lists. The holder: Name (`holder.name`), IRD number (masked, or "None stored: written as 000000000"), Date of birth (`holder.dateOfBirth`, or "None"), Address (the lines of `holder.address`, or "None: written as Not held"), Country (`holder.country`), Email (`holder.email`). The figures: Rate at the end of the year, "Rate changed in the year" ("Yes" or "No"), `attributedIncome`, `creditsUsed`, `netTax`, the three fields of `lowerRates` (or "None: taxed at one rate, or not at all" when it is `null`), `zeroRatedIncome`, `zeroRatedForeignTaxCredits`, `zeroRatedImputationCredits`, `exitPayment`, each under the name the table of fund-tax-statements R37 gives its position. The dialog has no action.

### Files of this tax year

The table of "Inland Revenue files" with `taxYear` set to this year and no filter Tax year. Over it, for a TenantAdmin, the two actions of the year:

| Action | Shown when | In its place otherwise |
| --- | --- | --- |
| "Make the certificates file" | `final` is `true`, `certificateCount` is above 0 and `fundIrdNumber` is not `null` | The first that applies: "Set the IRD number of the fund first." with a link to the tab Overview; "The files of a tax year can be made when the year is final."; "No unit holder has a certificate for this tax year." |
| "Make the annual reconciliation file" | the same | the same sentence, once for both |

Under the section, for a TenantAdmin: "The Fund Tax Statement of every unit holder of a tax year is made by one batch, and the Fund Tax Return Report prints these figures for the firm's records. Both are asked for on the Reports page.", with a link to `/reports`.

---

## Inland Revenue files

Each of the three actions ("Make the periodic return file" on the page of a quarter, and the two of a tax year) opens the same dialog. It takes no field: the kind and the quarter or the tax year are those of the page.

- The dialog shows: the kind in words; "Fund: <fund name>"; "IRD number of the fund: <fundIrdNumber>"; "Period end: <periodEnd>"; and for the certificates, "<certificateCount> certificates. <holdersWithoutIrdNumber> of them have no IRD number stored and are written with 000000000."
- Then, each as written: "The file is made from the figures of this page, in the layout of Inland Revenue's file upload specification for a PIE, version 1.4 of February 2026." "The platform files nothing with Inland Revenue. A person of the firm takes the file to myIR." "That you made this file is recorded, with its hash and the time. The record does not say that it was filed."
- For the certificates, also: "This file holds the IRD number of every unit holder in full. Keep it as the firm keeps tax records."
- "Make and save" sends `POST F/inland-revenue-files` with `{ "kind": "PeriodicReturn", "fundTaxQuarterId": "<quarterId>" }`, `{ "kind": "InvestorCertificates", "taxYear": <Y> }` or `{ "kind": "AnnualReconciliation", "taxYear": <Y> }`, `taxYear` a number.
- **On 200** the portal saves the bytes through the browser, as it saves a due diligence file ([adviser-portal-due-diligence-file.md](adviser-portal-due-diligence-file.md) DF8): an object URL and a link, revoked once the save has started. The bytes are in no store of the portal and are not shown in a page. The file name is the one fund-tax-statements R34 gives: `IR852-<symbol>-<yyyyMMdd>.csv`, `IR853-<symbol>-<yyyyMMdd>.csv` or `IR854-<symbol>-<yyyyMMdd>.csv`, with `<symbol>` the unit symbol of the fund item less every character that is no letter and no digit, and the day the `periodEnd` of the page. The portal sets it because the BFF's proxy passes no `Content-Disposition` (point 3). The dialog then reads "The file was made and saved. It is in the list of the files made.", and the list of the files is read again.
- **On 400** the dialog stays open and shows the server's message: `Set the IRD number of the fund first.`, `This quarter is not applied.`, `The tax of this fund for tax year {Y} is not applied through 31 March {Y} yet.` or `No unit holder has a certificate for tax year {Y}.`, and a message under `errors.Kind`, `errors.FundTaxQuarterId` or `errors.TaxYear` as it came. The page is read again. Nothing was made and nothing was recorded.
- **On 404** (the quarter is not of this fund, or the fund is gone): "The quarter was not found." **On 403**: "Only an administrator of the firm makes a file." Neither is reached from a button of this cut.
- Every press makes a file and a record: the dialog disables the button while the call runs and does not send it twice. A Closed fund is served.
- A ComplianceOfficer sees no action and no dialog, and reads the lists of the files made.

---

## The page of a quarter

The page is that of [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md). This cut adds to it.

### Return figures

A section shown when the quarter is `Applied`, from `GET F/tax-quarters/{quarterId}/return`. For another status the call is not sent and the section reads: "A quarter has return figures once its tax is applied."

Over the table: "What this quarter comes to under the names and the positions of Inland Revenue's periodic return. Each figure is a sum of the rows the platform stored. The platform does not say that a figure is the one a return asks for."

| Position | Element | Figure |
| --- | --- | --- |
| 5 | Period end date | `periodEnd` |
| 6 | Total investment asset value | `totalInvestmentAssetValue` |
| 7 | Gross income | `grossIncome` |
| 8 | Deductible expenses | `deductibleExpenses` |
| 9 | Net income/loss | `netIncome` |
| 11 | Combined income/loss | `combinedIncome` |
| 16, 17 | Taxable income; taxable loss | `taxableIncome`; `taxableLoss` |
| 18 | Income/loss not attributed taxed at top PIR | `incomeNotAttributed` |
| 19 | Income/loss of exited zero-rate investors | `incomeOfExitedInvestors` |
| 21, 22 | Total income to attribute; total loss to attribute | `totalIncomeToAttribute`; `totalLossToAttribute` |
| 23, 24 | Income, and loss, attributed to 0% PIR | `attributed.zero.income`; `attributed.zero.loss` |
| 25, 26 | Income, and loss, attributed to the low PIR | `attributed.low.income`; `attributed.low.loss` |
| 27, 28 | Income, and loss, attributed to the mid PIR | `attributed.mid.income`; `attributed.mid.loss` |
| 29, 30 | Income, and loss, attributed to the top PIR | `attributed.top.income`; `attributed.top.loss` |
| 31 | Tax liability/credit | `taxLiability` |
| 32 | Zero-rated exited investor's tax payment for exit period | `exitedInvestorsTaxPayment` |
| 33 | Net tax liability/credit | `netTaxLiability` |
| 34 | Foreign tax credit | `foreignTaxCredit` |
| 36 | Imputation credit | `imputationCredit` |

A last row, with no figure of a read: "Positions 10, 12 to 15, 20, 35 and 37 are 0.00 in every file: the platform holds none of them for a fund."

Under the table:

- "Tax payable of the quarter: <taxPayable>", "One month after the quarter: <returnDueOn>" and "IRD number of the fund: <fundIrdNumber>", or "Not set". The day is named as [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) names the day of the payment, which is the same day, with its sentence: the platform sends no reminder and stops nothing on it.
- "Attributed to nobody, with 8 decimals: <unattributedAmount>". When `incomeNotAttributed` is not 0.00, in the tone of something that waits: "Position 18 is not 0.00: <unattributedAmount> of the income of this quarter was attributed to nobody. The platform worked out no tax on it."
- When `complete` is `false`: "This quarter was held and released. These days were not complete: <incompleteDays>."
- Always: "A unit holder who left is counted at 0% here, with the income and the credits as their own. The totals of the quarter above sum the lines as they were worked out, so their tax and their credits can be larger." and "Position 11 is rounded from the income of the fund, and positions 16 to 18 from its unit holders line by line, so the two can differ by a few cents."
- For a TenantAdmin: "Make the periodic return file" when `fundIrdNumber` is not `null`; else "Set the IRD number of the fund first." with a link to the tab Overview. And the link "Files made", to the tab Tax years with the kind Periodic return file and the tax year of the quarter in the filter.

### Exit notices

- **On a line.** A line of the quarter whose `documents.exitNotice` is not `null` shows the notice under its outcome, with the words of its status. `Succeeded` is the link "Exit notice", which downloads the file as a trade document is downloaded (adviser-portal-reports D126). At a `Failed` one a TenantAdmin has "Make again", which sends the retry and reads the lines again; a 400 is shown at the button with the server's message. A line with `exitNotice` `null` shows nothing: every line that is not `Exited`, and an `Exited` one with no notice yet.
- **A ComplianceOfficer** sees the words of the status and no link: "Exit notice made" for `Succeeded` (point 16).
- **"Make exit notices"**, over the lines, for a TenantAdmin, when `allowed` has `MakeExitNotices` and `totals.exited` is above 0. It asks once: "A Fund Exit Notice is made for each line of a unit holder who left that has no notice, or whose notice failed. A line that has one gets no second one. The platform stores the notices and sends none." It sends the call with no body. On 204: "Asked for. A notice shows on its line when it is made. None is made while the Fund Exit Notice is not granted to the firm.", and the lines are read again. A 400 (`This quarter is not applied.`) is shown in the dialog.
- Over the lines of an applied quarter with `totals.exited` above 0: "A Fund Exit Notice is made for a unit holder who left when the quarter is applied. It is on the line, and in no list of reports. The platform stores it and sends it to nobody."

---

## The IRD number of a fund

A section "IRD number of the fund" on the tab Overview of the tax page, under the tax settings of [adviser-portal-fund-income.md](adviser-portal-fund-income.md), from the `irdNumber` of `GET F/tax-settings`. It is shown when the fund has tax settings, whatever their state: pending, in effect, or ended by a last PIE day, and for a Closed fund. A fund with no tax settings has no section.

- The number in full, to a TenantAdmin and to a ComplianceOfficer, or "Not set". Under it: "The number Inland Revenue gave this fund. It is printed on every document a unit holder gets, and no file for Inland Revenue is made without it. The platform checks its check digit and nothing else."
- For a TenantAdmin: "Set" when it is `null`; "Change" and "Remove" when it is not. "Set" and "Change" open a form in place with one field, "IRD number" (8 or 9 digits; spaces and hyphens may be typed), and send `PUT F/tax-settings/ird-number` with `{ irdNumber, rowVersion }`, the `rowVersion` of the settings read. "Remove" asks once ("No file for Inland Revenue can be made while the fund has no IRD number.") and sends `{ "irdNumber": null, rowVersion }`. On 204 the settings are read again.
- A 400 `errors.IrdNumber` (`IrdNumber is not a valid IRD number.`) is shown at the field. A 409 `stale_row_version` shows "Someone else changed the tax settings." and reads them again. A 404 (the settings were deleted since) reads the tab again. The form always sends both fields, so the two 400s of a missing `irdNumber` and of a missing `rowVersion` are not reached.
- The form is not part of the form of the tax settings: that one is refused once the settings are in effect, and this write is not (fund-tax-statements R7).

---

## The tab Unit holders

The tab is that of [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md), from `GET F/unit-holder-tax-details`. This cut adds:

- Two columns: **Rate notified this tax year** ("Yes" or "No" from `rateNotifiedInTaxYear`, with "last on <rateLastNotifiedOn>" or "Never" under it) and **IRD number stored** ("Stored" or "Not stored" from `irdNumberStored`).
- Three filters, each All, Yes or No, in the address: **Rate notified this tax year** (`rateNotifiedInTaxYear`), **IRD number held** (`irdNumberHeld`) and **IRD number stored** (`irdNumberStored`). A 400 that names a filter is shown over the table.
- Over the table: "With \"Rate notified this tax year: No\" the list is the unit holders the firm has no rate from in this tax year, and with \"IRD number held: No\" those it holds no number of. The platform records no ask and sends none: the Fund Tax Statement prints the ask for the rate and the IRD number."

---

## The customer page

### The IRD number, on the tab Tax details

The tab is `/customers/:id/tax` (adviser-portal-dashboard D58), for a TenantAdmin and for an Adviser of the Customer, as [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) leaves it. The read is `GET C/tax-profile`, as today.

- The item "IRD number" of the grid shows the words of the table above: "Not held", "Held by the firm, not stored here", or the masked number with "Stored by <irdNumber.storedBy.name>, <irdNumber.storedAt>" under it.
- Actions, beside the item, in view mode:

| Action | Shown when | What it does |
| --- | --- | --- |
| "Store the number" | `irdNumberHeld` is `true` and `irdNumber` is `null` | Opens a form in place with one field, "IRD number", empty |
| "Change" | `irdNumber` is not `null` | The same form, empty: the portal never has the number to show |
| "Remove" | `irdNumber` is not `null` | Asks once: "Remove the stored IRD number? The firm's files for Inland Revenue then write this customer with 000000000. \"The firm holds the IRD number\" stays as it is." Sends the `DELETE` |

- When `irdNumberHeld` is `false`, in the place of the actions: "To store the number, first record that the firm holds it."
- Over the field of the form: "8 or 9 digits. The number is checked by its check digit when it is saved. From then on every page shows its last four digits only, to everyone. It is printed in full on this customer's Fund Tax Statement and Fund Exit Notice, and in the certificates file the firm makes for Inland Revenue."
- "Save" sends `PUT C/tax-profile/ird-number` with `{ "irdNumber": "<as typed>" }`. On 204 the form closes and the profile is read again, so the form of the three attributes has the new `rowVersion`. A 400 `errors.IrdNumber` is shown at the field with the server's message: `IrdNumber is not a valid IRD number.` or `Record on the tax profile that the IRD number is held first.` A 404 shows the not-found page of the customer page.
- The number typed is sent once. The field is emptied when the form closes, and the portal's cache of calls keeps no copy of the body.
- **The form of the three attributes** (D58) changes in two places. The sentence "We do not store the IRD number here." becomes "The IRD number itself is stored and removed with the actions beside it, not with this form." While a number is stored, under the box "The firm holds the IRD number": "A number is stored. Remove it before you record that the firm does not hold it." The box stays as it is. A save with the box off while a number is stored is refused by the server with 400 `errors.IrdNumberHeld`, `Remove the stored IRD number first.`, shown at the box as every 400 of the form. A 409 shows "Someone else changed these details." as today: it is also what a form opened before a number was stored gets.
- A Disabled Customer and an `Overseas` Customer have the same actions (fund-tax-statements R5).

### Managed funds in a tax year, on the tab Tax details

A section under the tax details and the investor rate notices: "Managed funds in a tax year".

- A select "Tax year": every tax year that can be read today, the latest first and selected, as the tax year form of adviser-portal-reports D114 offers them, without its mark and its line of a closed tax year. And "Show". Nothing is read until a person presses it: the read works out the whole tax year of the Customer.
- "Show" sends `GET C/tax-years/{taxYear}` and binds `managedFundTax`. A table of `managedFundTax.summaries`, in the order of the server: Fund ("<managedFundName> (<symbol>)"), Account (`accountName`, a link to the Account), Reference (`certificateReference`), Taxable income or loss (`attributedIncome`), Of which not taxed by the fund (`zeroRatedIncome`), Tax paid by the fund (`netTax`, with its words), Tax credits the fund used (`creditsUsed`), Rate at the end of the year (`rateAtYearEnd` with "%"), State (the words of `final` and `through`). The columns are those of section 8 of the Tax Year Income Summary (fund-tax-statements R43).
- Under the table, one line for each of `managedFundTax.notices`, with the name of the fund from the summary that has its `managedFundId`.
- With no summary: "No income of a managed fund was attributed to this customer in tax year <Y>."
- Under the section: "The Tax Year Income Summary of the same tax year lists these rows in its section 8, in no total of its other sections. The Fund Tax Statement shows each quarter, the rate and the credits. Both are run on the tab Reports." and "The tax year of a managed fund is cut by UTC date. The rest of a customer's tax year is cut by New Zealand time."
- A 400 is shown at the section with the server's message. The section shows nothing else of the read.

### The Fund Tax Statement, on the tab Reports

The Reports list of the customer page lists `customer-fund-tax-statement` today, with no form. "Run" now shows the tax year form of D114, one field "Tax year", the latest first and selected, **without** the mark and the line of a closed tax year: the ledger's close date does not speak for the tax year of a fund (point 13).

- Under the select: "The statement lists the income that managed funds attributed to this customer in the tax year, with the rate, the tax and the credits. It is made once the tax of each of those funds is applied through the end of the tax year. Until then the request is refused, and the message names the fund."
- Generate sends `POST /reports/request` with `{ reportId, parameters: { customerId: <page customer>, taxYear: <Y> } }`, `taxYear` a number. On 202 the run is shown under the form (page structure PS23).
- A 400 is shown at the form with the server's message, for example `The tax of North Balanced Fund for tax year 2028 is not applied through 31 March 2028 yet.` The form does not decide whether a tax year is final. A 404: "Report is not available."
- No schedule form: the report does not allow `scheduled`. History shows "Tax year <taxYear>". A statement that a batch made for this Customer is in the History too, with the trigger `Manual`.
- The report is not in "Automatic reports": it reads no choice (fund-tax-statements R18). The Tax Year Income Summary keeps its form (D115); its PDF has a section 8 when the Customer has a tax summary.

### The Fund Exit Notice

`customer-fund-exit-notice` allows `event` only. By the rule of today (adviser-portal-reports D128) it is in no Reports list, in no "New schedule" and in no History, and the server leaves it off "Automatic reports". A person finds a notice on its tax line: on the lines of the quarter, for a TenantAdmin, and on the tax lines of the Account, for a TenantAdmin and the Adviser of the Customer. A TenantAdmin makes a failed one again with "Make again" on the line, and the notices of a quarter that has none with "Make exit notices".

---

## The page of an Account

A block **By tax year** stands with the tax lines of the Account, on the page where [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) lists them (as written today, `/accounts/:id/fund-tax`, under the tab Holdings), above the table of the lines: the year first, then its quarters (point 10). It is read and shown by the rule that spec gives the lines: the same page, the same roles, and no call for an account that is no Custodial account of a Customer. Its read is `GET /accounts/{accountId}/fund-tax-summaries`; with an empty page the block is not shown.

One card for each summary, the latest tax year first, with a pager:

- A heading "<managedFundName> (<symbol>), tax year <taxYear>", the words of `final` and `through`, and "Reference: <certificateReference>". The fund is a link to its tax page for a role that opens it, and text for an Adviser.
- A list: Taxable income or loss (`attributedIncome`); Tax before credits (`grossTax`); Foreign tax credits used (`foreignTaxCreditsUsed`); Imputation credits used (`imputationCreditsUsed`); Credits used (`creditsUsed`); Net tax (`netTax`, with its words); Rate at the end of the year (`rateAtYearEnd` with "%", and the words of `rateChanged`); Units cancelled (`unitsCancelled`); Units issued (`unitsIssued`).
- When `foreignTaxCreditsNotUsed` is above 0: "Foreign tax credits the fund could not use: <foreignTaxCreditsNotUsed>."
- When `byRate` has two entries or more, a table "At each rate": Rate, Income, Tax before credits, Credits used, Net tax, from the entry.
- When a line of `lines` has the outcome `ZeroRated` or `Exited`, a list "Not taxed by the fund": Income or loss (`zeroRatedIncome`), Foreign tax credits (`zeroRatedForeignTaxCredits`), Imputation credits (`zeroRatedImputationCredits`); and when a line is `Exited`, "Paid to Inland Revenue when the unit holder left: <exitPayment>".
- "Quarters: <from of the first line> to <to of the last>", from `lines`. The block does not list the lines again: they are the tax lines under it.
- For a TenantAdmin and an Adviser: "The Fund Tax Statement of a tax year prints these figures. It is run on the tab Reports of the customer.", with a link to `/customers/:customerId/reports`.

The labels are those of the Fund Tax Statement (fund-tax-statements R20), so that a person can explain a statement from the page.

**The notice of a tax line.** A tax line of the Account whose `documents.exitNotice` is not `null` shows the notice as a line of a quarter does: the link for a TenantAdmin and the Adviser, "Make again" for a TenantAdmin, the words of the status for a ComplianceOfficer.

---

## Pages that exist

- **`/reports`, the Reports tab, for a TenantAdmin.**
  - **The batch of the Fund Tax Statement.** The tab reads `GET /reports?scope=Customer` today and keeps the reports whose `everyCustomer` is `true`. It now also keeps `customer-fund-tax-statement`, by its code: its `everyCustomer` is `false`, because the flag says "takes a batch of a period and a schedule for every Customer" (fund-tax-statements R18). It is listed after the reports that take a batch, with "Every unit holder of the tax year" in the column **For**. "Run" shows the select "Tax year" of the statement form, and above the button: "One Fund Tax Statement is made for each customer who has a tax line of a managed fund in this tax year, whatever is set under Automatic reports. The batch is refused while a fund of the firm that attributed income in the tax year is not final for it. The platform stores the statements and sends none." Generate sends `POST /reports/batches` with `{ reportId, parameters: { taxYear: <Y> } }`. On 202 the batch is shown under the form, as D121 shows it. A 400 is shown at the form with the server's message. The report is not offered by "New schedule".
  - **The Fund Tax Return Report.** `fund-tax-return-report` is listed today with "The firm" in the column **For** and no form. "Run" now shows two selects. "Fund": the funds of `GET /managed-funds` whose `multiRatePieFrom` is not `null`, by name. "Tax year": the tax years of `GET F/tax-years` of the fund chosen whose `through` is not `null`, the latest first and selected, each "<Y> (1 April <Y − 1> to 31 March <Y>)" with ", not final" when `final` is `false`. Under them: "The report prints the figures of each applied quarter and, once the year is final, of the year, with the files that were made. It names no customer. The platform sends it to nobody." Generate is disabled until both are chosen, and sends `{ reportId, parameters: { managedFundId, taxYear } }`. With no fund in the list: "No fund of the firm has tax settings." With no tax year: "No quarter of this fund is applied yet." A 400 is shown at the form with the server's message (`The managed fund was not found.`, `No quarter of tax year {Y} is applied for this fund.`). No schedule form. An Adviser and a ComplianceOfficer see none of it.
- **`/reports/history`.** A run of the Fund Tax Return Report shows "Tax year <taxYear>, <fund name>", the name from `GET /managed-funds`, and "Tax year <taxYear>" when the fund is not in that list.
- **`/reports/batches` and `/reports/batches/:id`.** The select "Report" also lists the Fund Tax Statement. A batch whose `parameters` has `taxYear` shows "Tax year <taxYear>" in the column Period and in the header. Everything else of a batch is as D123 and D124 have it.
- **The customer page, tab Reports.** The form of the Fund Tax Statement, as above.
- **The customer page, tab Tax details.** The item "IRD number", its actions, the two changes of the form, and the section "Managed funds in a tax year".
- **The page of an Account.** The block of the tax summaries.
- **The tax page of a fund** ([adviser-portal-fund-income.md](adviser-portal-fund-income.md), [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md)). The sixth tab; the section of the IRD number on Overview; the sections Return figures and the exit notices on the page of a quarter; the columns and the filters of Unit holders.

---

## Acceptance (TS)

| ID | Behaviour |
| --- | --- |
| TS1 | The tab Tax years is the sixth tab of the tax page, at `/managed-funds/:id/tax/years`, for a TenantAdmin and a ComplianceOfficer, with its sentence and its two sections. The nav item Fund tax is current on it and on the page of a tax year. An Adviser sees `/forbidden`. |
| TS2 | The table of the tax years shows the columns as written, the words of `final`, `through` and `complete`, the figures as the server sent them, a pager, and its sentence with none. |
| TS3 | The table of the files made shows the columns as written, the words of each kind, the first 12 hex digits of the hash with "Copy" for all 64, the filters in the address and the sentence over it. The tab has no button that makes a file. |
| TS4 | The page of a tax year shows its heading, the sentences of `final` `false` and of `complete` `false`, the IRD number of the fund or "Not set", and the two days with the sentence under them. A tax year the server does not find shows the not-found page. |
| TS5 | The table "The year" shows the twelve positions with Inland Revenue's names and the field of each, the row of positions 15 and 17, and the sentence of position 13. No figure in it is worked out by the page. |
| TS6 | The quarters of the year link to the page of each quarter and show the words of their status. |
| TS7 | The table of the unit holders shows the columns as written, the IRD number masked or "None stored", and the words of `missing`. The filter Missing sends the names ticked, comma-separated. The filter, the page and `accountId` are in the address. |
| TS8 | A row whose `missing` has `IrdNumber` has the link "Tax details" for a TenantAdmin and not for a ComplianceOfficer. |
| TS9 | The dialog of a certificate shows the holder and the figures as written, "None" for a `lowerRates` that is `null`, and no action. |
| TS10 | "Make the certificates file" and "Make the annual reconciliation file" are shown to a TenantAdmin when `final` is `true`, `certificateCount` is above 0 and `fundIrdNumber` is not `null`; otherwise the first sentence that applies stands in their place. |
| TS11 | The dialog of a file shows the kind, the fund, its IRD number, the period end, the sentences as written, and for the certificates the two counts and the sentence of the IRD numbers. It has no field. |
| TS12 | "Make and save" sends the body of its kind, with `taxYear` as a number, once for a press. |
| TS13 | On 200 the bytes are saved through the browser under the name of R34, built from the kind, the unit symbol with letters and digits only, and the period end; the object URL is revoked; the bytes are in no store of the portal; the list of the files is read again. |
| TS14 | On 400 the dialog shows the server's message for each of the four refusals and for a message under `errors.Kind`, `errors.FundTaxQuarterId` or `errors.TaxYear`, saves nothing and reads the page again. |
| TS15 | The page of a quarter that is `Applied` reads the return figures and shows the positions with Inland Revenue's names and the field of each, and the row of the positions that are always 0.00. For another status the call is not sent and the sentence is shown. |
| TS16 | Under the return figures: `taxPayable`, `returnDueOn` with its sentence, `fundIrdNumber` or "Not set", `unattributedAmount` with 8 decimals, and the two sentences that are always there. |
| TS17 | The sentence of position 18 is shown only when `incomeNotAttributed` is not 0.00, and the days of `incompleteDays` only when `complete` is `false`. |
| TS18 | "Make the periodic return file" is shown to a TenantAdmin of an applied quarter when `fundIrdNumber` is not `null`; else the sentence with the link to Overview. "Files made" opens the tab Tax years with its two filters. |
| TS19 | A line with `documents.exitNotice` shows the link "Exit notice" when `Succeeded`, which downloads the file, and the words of the other statuses. A line with `exitNotice` `null` shows nothing. |
| TS20 | "Make again" is shown to a TenantAdmin at a `Failed` notice, sends the retry, reads the lines again and shows a 400 at the button. |
| TS21 | "Make exit notices" is shown to a TenantAdmin when `allowed` has `MakeExitNotices` and `totals.exited` is above 0. It asks once, sends no body, shows its sentence on 204 and a 400 in the dialog. |
| TS22 | The section "IRD number of the fund" is on the tab Overview of the tax page for a fund with tax settings, in every state of them and for a Closed fund, and shows the number in full or "Not set" with its sentence. |
| TS23 | "Set", "Change" and "Remove" are shown to a TenantAdmin as written. The form sends `irdNumber` and the `rowVersion` of the settings; "Remove" sends `irdNumber` `null`. A 400 is shown at the field; a 409 shows its sentence and reads the settings again. |
| TS24 | The tab Unit holders shows the two columns with their words and sends each of the three filters only when it is not All. |
| TS25 | On the tab Tax details the item "IRD number" shows "Not held", "Held by the firm, not stored here", or the masked number with who stored it and when. No page of the portal shows an IRD number of a Customer in full. |
| TS26 | "Store the number" is shown when `irdNumberHeld` is `true` and none is stored; "Change" and "Remove" when one is stored; the sentence when `irdNumberHeld` is `false`. To a TenantAdmin and to the Adviser of the Customer. |
| TS27 | The form of the number opens empty also on "Change", sends `PUT …/tax-profile/ird-number` with the text as typed, shows each of the two 400 messages at the field, and on 204 reads the profile again. The number is in no store of the portal after the call. |
| TS28 | "Remove" asks once with its sentence and sends the `DELETE`. |
| TS29 | The form of the three attributes shows its new sentence, and the sentence under the box while a number is stored. A 400 `errors.IrdNumberHeld` is shown at the box with the server's message. |
| TS30 | The section "Managed funds in a tax year" sends no call until "Show" is pressed. It then shows the summaries with the columns as written, a line for each notice with the name of its fund, its sentence with no summary, and the two sentences under it. |
| TS31 | The block of the tax summaries on the page of an Account is shown where the tax lines are, with the figures of each summary under the labels as written; the table "At each rate" only with two entries or more; "Not taxed by the fund" only when a line is `ZeroRated` or `Exited`; the exit payment only when a line is `Exited`. With an empty page it is not shown. |
| TS32 | The block lists no line. The fund is a link for a role that opens its tax page and text for an Adviser. A tax line of the Account shows its exit notice as a line of a quarter does. |
| TS33 | On the customer page, "Run" of `customer-fund-tax-statement` shows the tax year form with no mark and no line of a closed tax year, and its sentence. Generate sends `customerId` and `taxYear`; a 400 is shown at the form with the server's message. No schedule is offered. |
| TS34 | `customer-fund-exit-notice` is in no Reports list, no "New schedule", no History and no "Automatic reports". |
| TS35 | On `/reports`, a TenantAdmin sees the Fund Tax Statement after the reports that take a batch, with "Every unit holder of the tax year" in the column For, although its `everyCustomer` is `false`. "Run" shows the tax year select and its sentence, and Generate sends `POST /reports/batches` with `{ taxYear }` and no `from`, `to` or `customerId`. The batch is shown under the form; a 400 at the form. |
| TS36 | The tab Batches lists the Fund Tax Statement in its select, and a batch with `taxYear` shows "Tax year <Y>" in the column Period and in the header of its page. |
| TS37 | On `/reports`, "Run" of `fund-tax-return-report` shows the selects "Fund" and "Tax year" from the two reads, with ", not final" where it applies, and sends `managedFundId` and `taxYear`. The two empty states disable Generate. A 400 is shown at the form. History names the fund. |
| TS38 | An Adviser sees neither report on `/reports`. A ComplianceOfficer sees neither. |
| TS39 | A ComplianceOfficer opens the tab Tax years, the page of a tax year, the dialog of a certificate and the return figures of a quarter, reads the IRD number of the fund and the lists of the files made, and sees no "Make …", no "Set", "Change" or "Remove", no "Make again", and the state of an exit notice as words with no link. |
| TS40 | No page of this cut works out an amount: every figure shown is a field of a read. No page holds the words "filed", "lodged" or "submitted" about a file but in the sentences that say the platform does not know it, and none says "compliant", "is a PIE" or "investor statement". |

---

## Tests

The tax pages are in the feature folder that [adviser-portal-fund-income.md](adviser-portal-fund-income.md) opens, written here as `features/fundTax`.

| Rows | Where |
| --- | --- |
| TS1–TS3 | `features/fundTax/FundTaxYearsTab.test.tsx`, `InlandRevenueFilesList.test.tsx` |
| TS4–TS9 | `features/fundTax/FundTaxYearPage.test.tsx`, `CertificateDialog.test.tsx` |
| TS10–TS14 | `features/fundTax/MakeInlandRevenueFile.test.tsx`, `inlandRevenueFile.test.ts` (the name and the save) |
| TS15–TS18 | `features/fundTax/QuarterReturnFigures.test.tsx` |
| TS19–TS21 | `features/fundTax/ExitNotice.test.tsx`, and the test of the page of a quarter |
| TS22, TS23 | `features/fundTax/FundIrdNumber.test.tsx` |
| TS24 | The test of the tab Unit holders |
| TS25–TS29 | `features/interest/CustomerIrdNumber.test.tsx`, and D58 in `features/interest/InterestPortal.test.tsx` |
| TS30 | `features/fundTax/CustomerFundTaxYear.test.tsx` |
| TS31, TS32 | `features/fundTax/AccountFundTaxSummaries.test.tsx` |
| TS33, TS34 | `features/reports/FundTaxStatementForm.test.tsx` |
| TS35, TS36 | `features/reports/FundTaxStatementBatch.test.tsx` |
| TS37, TS38 | `features/reports/FundTaxReturnForm.test.tsx` |
| TS39 | `app/complianceOfficer.test.tsx`, `features/session/ComplianceOfficerReads.test.tsx`, `app/router.test.tsx`, `features/session/session.test.ts` |
| TS40 | `features/fundTax/fundTaxStatementWords.test.ts`, which reads the sources of the feature |

What the server decides is not proved here: a sum, whether a year is final, the check digit, the content of a file, who is in a batch.

The pages are looked at in a browser before the cut lands, at 1280, 800 and 390 pixels, in both themes, with the calls answered from fixtures: the two tables of figures, the table of the unit holders with something missing, the dialog of a certificate and of a file, and the tab Tax details with a number stored and with none.

---

## Points confirmed

All eighteen were confirmed as recommended on 2027-01-01, with the acceptance. Each point states the recommendation, why, and the alternative.

1. **A tab Tax years, and a page of one tax year under it.** Recommended: the list is short and the year is a subject with four blocks: the figures, the quarters, the unit holders and the files. The page keeps the header and the tabs of the tax page. Alternative: everything on the tab, with a select of the tax year.
2. **A file is made where its figures are, and the person chooses nothing.** Recommended: the periodic return file on the page of its quarter, the two files of a year on the page of the year. The person has the figures in front of them, and the three refusals of a wrong field cannot happen. Alternative: one form "Make a file" on the tab Tax years, with a select of the kind and of its quarter or tax year.
3. **The portal sets the file name.** Recommended: as for a due diligence file ([adviser-portal-due-diligence-file.md](adviser-portal-due-diligence-file.md), point 4): the BFF's proxy passes no `Content-Disposition`, and the name of fund-tax-statements R34 is built from three things the page has. Alternative: a rule of the proxy that passes the header, a server change for one header, which would also serve the due diligence file.
4. **A button that makes a file is shown only when the file can be made.** Recommended: with no IRD number of the fund, a year that is not final or no certificate, a sentence stands in its place and says what to do. The server still decides. Alternative: the button always, and the refusal in the dialog.
5. **The figures stand under Inland Revenue's names and positions.** Recommended: a person types them into myIR, or checks a file, by the position. The positions that are always 0.00 are one row of text. The names hold "PIR" and "PIE", which no other page of the portal says ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md), point 12): they stand as the names of a layout, in the column Element and nowhere else, and the two rows that keep those words off the tax pages, FT39 and FI32, name that column as the one exception when this file is accepted. Alternative: the platform's own words, which read less like a form and cannot be compared with one.
6. **A dialog shows a holder as a certificate names them.** Recommended: story 8 of the Feature Spec: a TenantAdmin sees, before the file is made, the name, the address and what is missing. Alternative: the columns of the table and `missing` only.
7. **The three days are named by what they are, and a day that has passed gets no mark.** Recommended: "One month after the quarter", "15 May after the tax year" and "31 May after the tax year", each with the sentence that the platform reminds nobody, as [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) names its two days (its point 5). The platform claims nothing of them (fund-tax-statements R32). Alternative: "Return due", "Information due" and "Statements due", with a mark once the day has passed.
8. **The hash is shown as 12 hex digits with "Copy".** Recommended: the Fund Tax Return Report prints the same 12, and a person who compares a file needs all 64. Alternative: all 64 in the table.
9. **The IRD number of a fund has a small form of its own, shown for a fund with tax settings in every state.** Recommended: its write is a route of its own that is allowed when the settings are in effect, ended or the fund is Closed (shared decision D4 gives the place). Alternative: a field of the form of the tax settings, which the server refuses once they are in effect.
10. **The tax summaries of an Account are a block above the tax lines, and list no line.** Recommended: the summary is the year and the lines are its quarters; one list of lines is enough. Where the lines are is [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md)'s to say, and the block follows it. Alternative: each summary with its lines under it, and the separate list of lines goes; or a tab of its own.
11. **No page of a tax year of a Customer. The part `managedFundTax` is a section of the tab Tax details, read when a person asks.** Recommended: no page of this portal shows a tax year, and a page for the whole read (the events, the holdings, the interest, the income) is a cut of its own. An Adviser who explains a statement needs the funds of the Customer over every Account, which only this read gives. It is heavy, so it is not sent when the tab opens. Alternative: nothing in this portal, and the Adviser reads Account by Account; or the page of a tax year.
12. **The batch of the Fund Tax Statement is asked for on the Reports tab of `/reports`, and the list names the report by its code.** Recommended: it is where every batch is asked for (D121), and `everyCustomer` stays `false` by fund-tax-statements R18, so the flag cannot place it. Alternative: a button on the page of a tax year of a fund, which reads as a batch of one fund when it is of the firm; or a new flag on the report item, a server change.
13. **The form of the Fund Tax Statement has no mark of a closed tax year.** Recommended: `closed` speaks for the ledger, cut by New Zealand time, and a statement reads applied quarters that never change. Alternative: the mark and the line of D114, which would say something that does not bear on the document.
14. **The form of the Fund Tax Return Report reads the funds and the tax years it offers.** Recommended: a fund with no tax settings and a tax year with no applied quarter are refused by the server, so they are not offered. Alternative: a select of every fund and a number field.
15. **"Make exit notices" is shown only when the quarter has a line of a unit holder who left.** Recommended: `allowed` has `MakeExitNotices` on every applied quarter, and on one with no such line the call stores nothing. Alternative: by `allowed` alone.
16. **A ComplianceOfficer sees the state of an exit notice and no link.** Recommended: the role does not hold `reports.customer.read`, so the download would answer 403. Alternative: the link for the role too, which needs a permission (a decision of [compliance-role.md](../features/compliance-role.md), and a server change).
17. **The IRD number of a Customer has actions of its own, and its form never shows a number.** Recommended: two routes, one value, no `rowVersion`; "Change" opens empty because no read gives the number. Alternative: a field in the form of the three attributes, which makes one "Save" two calls with two ways to fail.
18. **The box "The firm holds the IRD number" stays usable while a number is stored.** Recommended: a sentence says to remove the number first, and the server's refusal is shown at the box (fund-tax-statements §9 says so). Alternative: the box disabled while a number is stored.

### Found at acceptance

- **The names of Inland Revenue's layout stand in two places beside the column Element** (point 5). The dialog of a certificate names each figure as its position is named, "PIE tax paid / credited" among them, and the dialog of a file names the specification that the file follows, "Inland Revenue's file upload specification for a PIE". FI32 names the three places; "PIR" stands in the column Element only (FT39). No other text of a page holds "PIE" or "PIR" but what FI32 allowed before.
- **The three figures of the lower rates have one name in fund-tax-statements R37** (its positions 15 to 17). The dialog of a certificate names them as positions 10 to 12 of the year are named: the same figures, for one unit holder.

### Found while building

- **Each position of the return figures has a row of its own.** The table above puts some of them in pairs, 16 with 17 for one. The page has one row for each position, under the names that the Fund Tax Return Report prints ("Income attributed to low PIR"), so that a person compares the page, the report and a file line by line.
- **"Return figures" stands after Payment and before Lines**, and the link "Files made" is there for a ComplianceOfficer too, who opens the tab Tax years.
- **The dialog of a file stands beside its button and not in it.** After a 400 the page is read again and the button can go; the message of the server stays in view. "Cancel" and "Make and save" become "Done" once the file is saved. A call with no answer, or any other failure, reads "The file could not be made."
- **Two lists on one page share one address.** The address has the filters and the page of the list that has filters: the files on the tab Tax years, the unit holders on the page of a tax year, the tax lines on the page of an Account. The other list keeps its page while the page is open.
- **The IRD number of a Customer reaches no state of the portal**, also while the call runs and after a refusal: the store keeps the arguments of a read and not those of a write. After a write, what was read of a fund is read again, because a certificate names the number.
- **The time alone stands under a stored number whose `storedBy` is `null`**: "Stored <storedAt>".
- **In "Managed funds in a tax year", another tax year takes away what is shown**, until "Show" is pressed again. The portal keeps `managedFundTax` and nothing else of the read.
- **The column For is not on the page of a customer.** The list of reports there had it since a report can take a batch, with "Customers who have it on" for the Customer Statement, and would have said "Every unit holder of the tax year" of a report that is run for one customer. adviser-portal-page-structure PS25 gives the column to `/reports` only. Found by looking at the page in a browser; the code was changed.
- **Two tables of unit holders were wider than a page of 1280 px**, so that "Missing" and "Tax details" began out of view. Their cells are closer and wrap, and a date is never broken. The select of a tax year is as wide as its words. Found by looking at the pages in a browser.

### Found while writing

- **No page of a tax year of a Customer exists.** fund-tax-statements §9 says "The page of a tax year of a Customer ignores `managedFundTax`". Neither portal has such a page: tax-year-events §9 says so, and the one caller of the read is the Reports page of the Customer Portal, for `closedThrough`. Point 11.
- **fund-tax-statements §9 says both portals show "On file" and "Not on file".** The Adviser Portal shows "Held" and "Not held" (D58); the Customer Portal shows the other two. This cut replaces the words of the Adviser Portal.
- **A ComplianceOfficer cannot download a document of a Customer.** The download takes `reports.customer.read` for a Customer-scoped report, and the role does not hold it (`RolePermissions.cs`, `DownloadReportResult.cs`; read, not run). [adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md), "Unit confirmation", says the role "sees and downloads" the Unit Confirmation. Point 16 follows the code. Nothing was changed.
- **The form of the tax profile says "We do not store the IRD number here."** It is true of the form and reads as untrue of the platform since MF10.
- **`allowed` is by the state of the quarter, not by the role.** A ComplianceOfficer reads `MakeExitNotices` too; the page shows the button by the role.
- **`lowerRates` is never `null` on a fund tax year**, and is `null` on a summary taxed at one rate. The table of the year binds its three fields without a guard; the dialog of a certificate has one.
- **A tax year of the list has `through` `null` while no quarter of it is applied.** The Feature Spec does not say so; the code gives a date or `null`.
- **The filter `missing` keeps a holder who lacks any of the names sent**, not all of them.
- **The files of a tax year are named by 31 March also for a fund whose last PIE day is in the year.** The page uses `periodEnd`, which is that day.
- **A portal that keeps the body of a call in its cache would keep the IRD number.** TS27 asks that it does not.
- **`MakeExitNotices` makes nothing while the report is not granted, and answers 204.** The page cannot tell, so the sentence after the call says it.

---

## Still open

- A page of a tax year of a Customer (point 11).
- A rule of the BFF's proxy for `Content-Disposition` (point 3).
- A list of the documents made by an event, the Fund Exit Notice among them (adviser-portal-reports, "Still open").
- A download of a Customer's document for a ComplianceOfficer (point 16).
- A record that a file was uploaded, and that a unit holder was asked (fund-tax-statements R39, R45).
- A page that shows which funds stop a batch of statements before it is asked for. The server names the first.

---

## Changes to other docs

Made when this file was accepted (2027-01-01). When it landed, the notes of those docs that said "not landed" were changed.

| Doc | Change |
| --- | --- |
| [adviser-portal-page-structure.md](adviser-portal-page-structure.md) | Routes: the two routes of this file. The tabs of the tax page: Tax years, with the page of a tax year under it. The tab Tax details: the IRD number and the section of a tax year. History row |
| [adviser-portal-fund-income.md](adviser-portal-fund-income.md) | The tab Overview of the tax page: the section "IRD number of the fund". The sixth tab. FI32: the column Element is among the places where "PIE" stands (point 5). History row |
| [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) | The page of a quarter: Return figures, the periodic return file, the exit notices. The tab Unit holders: two columns, three filters. The tab Tax details and the tax lines of an Account: what this file adds beside them. FT39: the names of Inland Revenue's layout, in the column Element of the return figures and of a tax year, are the one place where "PIR" stands (point 5). History row |
| [adviser-portal-reports.md](adviser-portal-reports.md) | Two sections, "Fund Tax Statement" and "Fund Tax Return Report", that point to TS33 to TS38. API calls: `POST /reports/batches` with `{ taxYear }`. D121, D123, D124: a batch of a tax year. D128: the Fund Exit Notice. "Still open": two more shapes of form. History row |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | D58: the item "IRD number", its actions and the two sentences of the form. History row |
| [adviser-portal.md](adviser-portal.md) | Routes: the routes of this file. The customer page and the account page: what they gain |
| [adviser-portal-closed-tax-year.md](adviser-portal-closed-tax-year.md) | A note that the form of the Fund Tax Statement has no mark (point 13) |
| [README.md](README.md) | The row of this file |
| [features/fund-tax-statements.md](../features/fund-tax-statements.md) | §9: the pages of the Adviser Portal are this file; the sentences about pages that ignore a field go. R18, R51: the page that asks for the batch. History row |
| [features/interest-run.md](../features/interest-run.md), [features/income-summary.md](../features/income-summary.md), [features/tax-year-events.md](../features/tax-year-events.md) | §9 of each: the tab Tax details stores the IRD number, and a page reads `managedFundTax` of the tax year read |
| [features/reports.md](../features/reports.md), [features/report-batches.md](../features/report-batches.md) | The portal lists the Fund Tax Statement for a batch by its code (R4, R26, R29, R30 of report-batches). History rows |
| [features/compliance-role.md](../features/compliance-role.md) | R23: the two routes of this file for the role, read only, and the state of a notice with no link. History row |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | §9.1: this file accepted |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

| Date | Change |
| --- | --- |
| 2026-12-29 | Written, for review. Eighteen points wait for confirmation |
| 2027-01-01 | Accepted. The eighteen points confirmed as recommended; "Changes to other docs" made. "Found at acceptance" added: where the names of Inland Revenue's layout stand. Not landed |
| 2027-01-01 | Landed. "Found while building" added, and "Tests" names the files as they are. No row changed |
