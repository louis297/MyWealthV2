---
title: "Back Office — Managed funds: pricing errors, tax and limits"
status: accepted
language: en
created: 2026-12-29
updated: 2027-01-02
related:
  - README.md
  - back-office.md
  - back-office-managed-funds.md
  - back-office-instruments.md
  - back-office-ledger.md
  - ../roadmaps/managed-fund-roadmap.md
  - ../features/fund-pricing-errors.md
  - ../features/fund-income.md
  - ../features/fund-tax.md
  - ../features/fund-tax-statements.md
  - ../features/fund-update.md
  - ../features/fund-limits.md
  - ../features/valuation-run.md
  - ../features/reports.md
  - ../features/instrument-tax-attributes.md
  - ../features/portfolio-purpose.md
  - ../features/rich-seed-fund-tax.md
  - ../glossary.md
---

# Back Office — Managed funds: pricing errors, tax and limits

Back Office cut for what a SystemAdmin sets and reads of the items **MF7 to MF12** of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md). It is the eighth of the nine specs of §9.1 of that roadmap, the pages that the order still owes. It consumes the counts that the six Feature Specs added to a valuation run ([fund-pricing-errors.md](../features/fund-pricing-errors.md) R31, [fund-income.md](../features/fund-income.md) R26, [fund-tax.md](../features/fund-tax.md) R26, [fund-limits.md](../features/fund-limits.md) R13), the fields they added to the item of a managed fund, the read of the fund tax settings ([fund-income.md](../features/fund-income.md) R28) and the seven catalog reports they added. Backend contracts live in those Feature Specs. This file owns the page scope, the field bindings and the acceptance rows `BO-T`.

It is a small cut. A SystemAdmin writes nothing of MF7 to MF12 under `/managed-funds`: the firm's TenantAdmin does all of it in the Adviser Portal. What is left for the Back Office is four things. The table of the valuation runs names the eleven new counts. The page of a fund gets a section **State**, read only. That page names the Instruments that the income of the fund waits for, because the page that classifies an Instrument is in this host. And the report grants say which reports of a managed fund the firm is not granted.

It needs **no server change**. The Back Office calls `webapi` itself with the SystemAdmin's token, so no allow-list changes. It adds no route of its own.

**Status is `accepted`** (2027-01-02), landed 2027-01-02. Its seven points were confirmed as recommended ("Points confirmed"). What building it found is in "Found while building". Every route it calls had landed, and it needed none of the other eight specs.

No page of this cut claims anything about the law (roadmap P9). None says that a fund is a PIE, that it meets a requirement or its investment policy, that a price is right or that a limit breach matters. A page says what the platform worked out and what the firm stated.

Backend prerequisites (landed):

- `GET /valuation-runs?tenantId=` (`valuation-runs.read`): the item carries `pricingErrorsApplied`, `fundIncomeDays`, `fundIncomeDaysIncomplete`, `fundsIncomeWaiting`, `fundAttributionDays`, `fundTaxQuartersWorkedOut`, `fundTaxQuartersHeld`, `fundTaxLinesApplied`, `fundLimitChecks`, `fundLimitBreachesOpened` and `fundLimitBreachesEnded`, each 0 on a run stored before it ([valuation-run.md](../features/valuation-run.md) R22).
- `GET /managed-funds/{id}` (`managed-funds.read`): the item carries `multiRatePieFrom`, `multiRatePieTo`, `incomeThrough`, `attributedThrough`, `openFundTaxQuarters`, `latestFundUpdate`, `limitsCheckedThrough`, `openLimitBreaches`, `unassessedLimitBreaches` and, on `unit`, `openPricingErrors`.
- `GET /managed-funds/{id}/tax-settings` (`managed-funds.read`; a SystemAdmin reads the fund of any Tenant by its id): `state`, `ended` and `waitingFor`; no settings → 404.
- `GET /tenants/{tenantId}/reports` (`tenants.manage`), as today.
- `PUT /instruments/{id}/tax-attributes` (`instruments.manage`), on the page of an Instrument, as today ([back-office-instruments.md](back-office-instruments.md) BO-I9 to BO-I11).

Session is the Back Office cookie. Calls go to `webapi` with Bearer. No BFF. No new policy.

The seed is [features/rich-seed-fund-tax.md](../features/rich-seed-fund-tax.md) (accepted 2027-01-02, not landed). The pages are proved with a stub in the place of the platform API.

---

## Current slice

**In**

- In the section "Valuation runs" of `/tenants/{id}/config`: the eleven counts of a run that MF7 to MF12 added, and a sentence when the income of a fund waited in the newest run.
- On `/tenants/{id}/managed-funds/{fundId}`: a section "State", read only, and the Instruments that the income of the fund waits for, each with a link to the page of the Instrument.
- Under the report grants of `/tenants/{id}/config`: a sentence that names the reports of a managed fund that the firm is not granted.

**Out**

- Every write of MF7 to MF12: a price check, a pricing error and its steps, the fund tax settings, the IRD number of a fund, the last PIE day, the release of a held quarter, the record of a payment to Inland Revenue, an Inland Revenue file, the fund update settings, a target investment mix, a release of a fund update, a recorded limit breach and an assessment. Each is a TenantAdmin's, in the Adviser Portal. A SystemAdmin holds `managed-funds.read` and no `managed-funds.manage`.
- The pricing errors, the fund incomes, the fund attributions, the fund tax quarters, the fund tax years, the fund update figures, the fund limit checks and the limit breaches of a fund as pages. A SystemAdmin may read them through the API; the Back Office shows what its work needs.
- A released fund update. A SystemAdmin does not hold `dealing-instructions.read` (fund-update R1), so the page shows the quarter end and has no download.
- Asking for a report. A SystemAdmin has no `reports.*.*` policy (BO9).
- An IRD number, of a fund or of a Customer. The Back Office reads no profile and no unit holder, and it does not show the number of a fund ("Points confirmed" 5).
- The bank's line of a payment to Inland Revenue, or of a firm compensation payment. A test or an operator adds it on the control surface of the simulator (fund-tax R45, fund-pricing-errors R47); that is not the Back Office.
- A page of one valuation run ("Still open").

---

## Routes

No route is new.

| Path | Who | Notes |
| --- | --- | --- |
| `/tenants/{id}/config` | SystemAdmin | The section Valuation runs gains counts and a sentence; the report grants gain a sentence |
| `/tenants/{id}/managed-funds/{fundId}` | SystemAdmin | Gains the section State and the Instruments that the income waits for |

All routes require an authenticated SystemAdmin, as today.

---

## Calls

All with the SystemAdmin's token. Only the third is a call that the Back Office does not make today.

| Call | Policy | When | Notes |
| --- | --- | --- | --- |
| `GET /valuation-runs?tenantId=&pageSize=10` | `valuation-runs.read` | The section Valuation runs, as today | The model of a run gains the eleven counts. It names each count, so a count that no model names is not shown |
| `GET /managed-funds/{fundId}` | `managed-funds.read` | The page of a fund, as today | The model of a fund gains the ten fields of "Backend prerequisites" |
| `GET /managed-funds/{fundId}/tax-settings` | `managed-funds.read` | The page of a fund, after the fund is read, only when its `multiRatePieFrom` is not `null` | The page binds `state`, `ended` and `waitingFor` and nothing else of the answer |
| `GET /managed-funds?tenantId=&pageSize=100` | `managed-funds.read` | The configuration page, as today | Whether the Tenant has a fund. No new field is bound |
| `GET /tenants/{tenantId}/reports` | `tenants.manage` | The report grants, as today | `code`, `name` and `granted` |

---

## Dates, amounts and words

- A day is shown as `yyyy-MM-dd`, as on every page of this host. A count is a whole number. No page of this cut shows an amount of money, a price, a percentage or a number of units.
- A page works out nothing. It adds no two counts, compares no two days and works out no tax year from a day.
- A count of a run that is shown "only when above 0" leaves its line out at 0, as the lines of BO-F8.

| Value | Shown as |
| --- | --- |
| Tax settings, `multiRatePieFrom` `null` | "None" |
| Tax settings, `multiRatePieTo` `null` | "The firm states a multi-rate PIE from <multiRatePieFrom>" |
| Tax settings, `multiRatePieTo` set | "The firm states a multi-rate PIE from <multiRatePieFrom> through <multiRatePieTo>" |
| `ended` `true` | "Ended: the last PIE day has passed" |
| `ended` `false`, `state` `Pending` | "Pending: the first day has not come" |
| `ended` `false`, `state` `InEffect` | "In effect" |
| `incomeThrough` `null` | "No income worked out yet" |
| `attributedThrough` `null` | "Not attributed yet" |
| `limitsCheckedThrough` `null` | "Not checked yet" |
| `latestFundUpdate` set | "Quarter end <latestFundUpdate>" |
| `latestFundUpdate` `null` | "None released" |

`ended` is read first: the settings of a fund whose last PIE day has passed still answer `state` `InEffect`.

---

## Valuation runs

The section "Valuation runs" of `/tenants/{id}/config` (BO34, BO-F8). The changes are shown **only for a Tenant that has a managed fund**, as the six columns of BO-F8 are. The columns follow the steps of a run: the dealing step, the income step, the attribution step and the limit step.

The column "Dealt" of BO-F8 gains two lines, each only when above 0:

| Line | From | What the run did |
| --- | --- | --- |
| "Pricing errors applied: <n>" | `pricingErrorsApplied` | Approved pricing errors that the dealing step applied (fund-pricing-errors R25, R31) |
| "Tax lines applied: <n>" | `fundTaxLinesApplied` | Unit holder tax lines of a fund tax quarter that the dealing step applied (fund-tax R26) |

Three columns are new, after "Fee payments":

| Column | From | Lines under the figure, each only when above 0 |
| --- | --- | --- |
| Income days | `fundIncomeDays` | "<fundIncomeDaysIncomplete> incomplete"; "Funds waiting: <fundsIncomeWaiting>" in the warning colour |
| Days attributed | `fundAttributionDays` | "Quarters worked out: <fundTaxQuartersWorkedOut>"; "Quarters held: <fundTaxQuartersHeld>" |
| Limit checks | `fundLimitChecks` | "Breaches opened: <fundLimitBreachesOpened>"; "Breaches ended: <fundLimitBreachesEnded>" |

The warning colour is on one count only, `fundsIncomeWaiting`: it is the one a SystemAdmin can do something about. A held quarter and an opened limit breach are the firm's, and the Back Office gives them no colour.

Under the table, after the sentences of BO-F9, when `fundsIncomeWaiting` of the newest run of the table is above 0:

"Funds whose income waited in the newest run for an Instrument that has no FIF treatment for the tax year of the day: <fundsIncomeWaiting>. The page of a fund, under Managed funds, names the Instruments."

The form "Run through a date" does not change. A run does every step, and a run by hand is the way to take the income of a fund up at once after an Instrument is classified.

---

## The page of a fund

`/tenants/{id}/managed-funds/{fundId}` (BO-F2). The two additions come after the table of the fund's accounts and before "Fund bank accounts". Both are read only. Nothing of them is asked for, or shown, for a fund of another Tenant: the page stops at its sentence, as today.

### The section State

Over the table: "What the platform has worked out for this fund, and what waits for the firm. A TenantAdmin does this work in the Adviser Portal. Nothing can be changed here."

| Row | From | Shown |
| --- | --- | --- |
| Open pricing errors | `unit.openPricingErrors` | For a fund with a unit |
| Tax settings | `multiRatePieFrom`, `multiRatePieTo` | Always; the words of "Dates, amounts and words" |
| State of the tax settings | `ended`, `state` of the tax settings | Only when the tax settings were read |
| Income through | `incomeThrough` | Only when `multiRatePieFrom` is not `null` |
| Attributed through | `attributedThrough` | Only when `multiRatePieFrom` is not `null` |
| Open fund tax quarters | `openFundTaxQuarters` | Only when `multiRatePieFrom` is not `null` |
| Limits checked through | `limitsCheckedThrough` | For a fund with a unit |
| Open limit breaches | `openLimitBreaches` | Always |
| Limit breaches not assessed | `unassessedLimitBreaches` | Always |
| Latest fund update released | `latestFundUpdate` | Always |

The section shows no IRD number, no target investment mix, no PIE requirement and no figure of a fund update. It has no link: the Back Office has no page for any of these records.

### The income waits for an Instrument

Shown only when `waitingFor` of the tax settings is not `null`, under the section State, in the warning colour:

"The income of this fund waits at <waitingFor.date>. These Instruments have no FIF treatment for the tax year of that day. The platform works out no income of that day or of a later day until each has one. The fund is valued, priced and dealt in as before."

Then a table of `waitingFor.instruments`, in the order of the read: Symbol, a link to `/instruments/{instrumentId}`, and Name. Under it:

"Open an Instrument and add a line under "FIF treatment" for that tax year. The firm says which treatment applies; this page suggests none. The next valuation run takes the income up from that day."

The page of an Instrument does not change: it writes the line with `PUT /instruments/{id}/tax-attributes` as today, and it fills in no treatment (BO-I10).

### When the read of the tax settings fails

- A 404: the fund has no tax settings any more. The row "Tax settings" reads "None", and the rows that need the settings are not shown.
- Any other failure: the server's sentence is shown in the place of the row "State of the tax settings". The fund, its accounts, its fund bank accounts and its fund safekeeping accounts are shown as today: they are what makes a fund usable.

---

## Report grants

On `/tenants/{id}/config`, under the table of the report grants (BO8), **only for a Tenant that has a managed fund**. The reports of a managed fund are the rows of the grants with one of these codes: `customer-unit-confirmation`, `customer-pricing-error-notice`, `pricing-error-report`, `customer-fund-tax-statement`, `customer-fund-exit-notice`, `fund-tax-return-report`, `fund-update` and `limit-breach-report`.

When one or more of them is in the list with `granted` `false`:

"This firm has a managed fund and is not granted: <the names of those rows, in the order of the table>. The platform makes a Unit Confirmation, a Pricing Error Notice and a Fund Exit Notice only while that report is granted. The firm can ask for the others only while they are granted."

When all are granted, and for a Tenant with no fund: no sentence. A report that the platform has disabled is in no grant list (BO8) and so in no sentence. Enable and Disable stay as they are; the sentence has no button.

---

## Pages that need no change

- **The report catalog** (`/reports`, BO11) lists whatever `GET /reports/catalog` has, so the seven rows of MF7 to MF12 are there, two of them with the trigger `event`. A tick of "scheduled" on one of them gives it no schedule: that is the server's (fund-tax-statements R15, fund-update R31).
- **The report grants** (BO8) list every active catalog row, so the seven are there with Enable and Disable. A script grants no report, so a firm has them only when a SystemAdmin enables them.
- **The page of an Instrument** writes the FIF treatment (BO-I9 to BO-I11) and the asset categories (BO-I13 to BO-I15). The income of a fund reads the first; the actual investment mix of a fund update and the fund limit check of a day read the second. The list of Instruments shows "Not classified" and "Not categorised" as today.
- **The ledger pages** show a Transaction type by its name, so a `UnitCompensation`, and a `UnitCancellation` or a `UnitIssue` of the tax of a quarter, need no label. No Feature Spec of MF7 to MF12 changes the ledger check.
- **The fund bank accounts** of a fund: the Statement column shows the state of the feed as today. A firm compensation payment and a payment to Inland Revenue are lines of that statement, and the Back Office shows no line.
- **The section Managed funds** of the configuration page, the Tenant pages, Market data, Broker and Custodian.

---

## Acceptance (BO-T)

| ID | Behaviour |
| --- | --- |
| BO-T1 | For a Tenant that has a managed fund, the table of valuation runs has the columns "Income days", "Days attributed" and "Limit checks" after "Fee payments", each with its figure and its lines as written, a line shown only when its count is above 0. "Funds waiting" is in the warning colour, and no other new count has a colour. |
| BO-T2 | The column "Dealt" shows "Pricing errors applied: <n>" and "Tax lines applied: <n>", each only when above 0. For a Tenant with no managed fund the table has the six columns of BO34 and nothing of this file. |
| BO-T3 | When `fundsIncomeWaiting` of the newest run is above 0, the sentence under the table gives that count and points to the page of a fund. With 0, and for a Tenant with no fund, there is no sentence. |
| BO-T4 | The page of a fund shows the section "State" with its sentence and its rows as written: the rows of a unit only for a fund with one, and the three rows of income, attribution and quarters only for a fund whose `multiRatePieFrom` is not `null`. Each `null` reads as the table of words gives it. |
| BO-T5 | The page reads `GET /managed-funds/{fundId}/tax-settings` only for a fund whose `multiRatePieFrom` is not `null`, and not for a fund of another Tenant. The row "State of the tax settings" reads "Ended: the last PIE day has passed" when `ended` is `true`, and else the words of `state`. |
| BO-T6 | With `waitingFor` not `null` the page shows the sentence with the day, a row for each Instrument with its symbol as a link to `/instruments/{instrumentId}` and its name, and the sentence under the table. With `waitingFor` `null`, and for a fund with no tax settings, it shows none of the three. |
| BO-T7 | A 404 of the tax settings reads "None" in the row "Tax settings". Any other failure of that read shows the server's sentence in the place of the row "State of the tax settings", and the fund, its accounts and its two kinds of account are shown as today. |
| BO-T8 | For a Tenant that has a managed fund, the sentence under the report grants names each of the eight reports that is in the list with `granted` `false`, in the order of the table. With all eight granted, and for a Tenant with no fund, there is no sentence. After Enable or Disable the sentence follows the reloaded list. |
| BO-T9 | No page of this cut shows an IRD number, also when the read of the tax settings returns one. |
| BO-T10 | No page of this cut has a write under `/managed-funds`, a request of a report or a download, and none calls a route under `/dealing-funds`. The page of an Instrument, the report catalog and the form "Run through a date" are as they were. |
| BO-T11 | No sentence of this cut says that a fund is a PIE, that it meets a requirement or a limit, or that a pricing error or a limit breach matters. The tax settings are given as what the firm states. |

---

## Tests

The Back Office tests of `tests/Application.FunctionalTests/BackOffice` are the executable form of the rows, as for the pages that exist: a page is drawn first over a stub of the platform API, and the words are built by code that a test calls by itself. The names follow those of [back-office-managed-funds.md](back-office-managed-funds.md).

| Rows | Where |
| --- | --- |
| BO-T1 to BO-T8, as the pages are drawn first, and the grants after Enable and Disable | `BackOfficeFundTaxTests.cs`, a part of `BackOfficePageTests`: a Tenant whose newest run has every new count above 0 and whose fund waits for two Instruments; one whose newest run has none and which is granted every report; a fund with no unit and no tax settings; a Tenant with no fund |
| BO-T5, BO-T7, BO-T9: the call, when it is made, a 404 and a failure, and an answer that carries an IRD number | `BackOfficeFundTaxApiTests.cs` |
| The words of "Dates, amounts and words", the lines of a run, the sentence of the grants | `FundTaxTextTests.cs` |
| BO-T9 to BO-T11 | `BackOfficeFundTaxWordsTests.cs`, which reads the sources of the two pages, of their words and of the client of the platform API, as `BackOfficeAdviceWordsTests.cs` does |

The pages were looked at in a browser before the cut landed, at 1280, 800 and 390 pixels, as they are drawn first, with a stub in the place of the platform API and not a server. The Back Office has one theme. The look checked one thing above all: the table of valuation runs with its fifteen columns at each width.

What the server decides is not proved here: the counts of a run, which Instruments a fund waits for, the two counts of limit breaches, which reports are granted.

---

## Points confirmed

All seven were confirmed as recommended on 2027-01-02, with the acceptance. Each point states the recommendation, which the sections above are written by, and the alternative.

1. **The counts of a run follow its steps: three columns more, and two lines in "Dealt".** Recommended: eleven counts as eleven columns would make a table of twenty-three, and a pricing error and a tax line are applied in the dealing step, where "Dealt" already is. Alternative: a page of one run, `/tenants/{id}/valuation-runs/{runId}` over `GET /valuation-runs/{id}`, with every count under its step, and the table as it is today.
2. **Only "Funds waiting" has the warning colour.** Recommended: the colour is for what the reader can act on. A held quarter is the firm's to release, and a limit breach the firm's to assess. Alternative: the warning colour on "Quarters held" too, as on a held unit price (BO-F8).
3. **The page of a fund names the Instruments that its income waits for; the configuration page gives the count and points there.** Recommended: one more read, on one page, only for a fund with tax settings. Alternative: the configuration page reads the tax settings of each fund of the Tenant and names the fund, the day and the Instruments under the runs, as BO-F9 names a held price; that is one read per fund on a page that already makes many.
4. **A section "State" on the page of a fund, read only, and no page for any record of MF7 to MF12.** Recommended: a SystemAdmin who is asked "why has nothing happened for this fund" sees how far each step has come, and the records are the firm's work in the Adviser Portal. Alternative: no section; or read-only copies of the quarters and the limit breaches, for support (point 7 of back-office-managed-funds.md, still open).
5. **The Back Office does not show the IRD number of a fund.** Recommended: the read of the tax settings returns it in full (fund-tax-statements R7), and nothing a SystemAdmin does needs it. Alternative: a row "IRD number" in the section State.
6. **The Back Office stays the one page that writes a FIF treatment, and it says that the firm says which.** Recommended: no page of the Adviser Portal writes one today, so a fund whose income waits is, in practice, waiting for the platform team; the page tells that person where to go and suggests no treatment. Alternative: a form in the Adviser Portal for a TenantAdmin, who holds `instruments.manage`; then the block here stays, as a second way in.
7. **A sentence names the reports of a managed fund that the firm is not granted, the Unit Confirmation of MF4 among them.** Recommended: a script grants no report, and the platform makes a notice only while its report is granted, so a firm that runs a fund with no grant gets no notice and no page says so. The sentence is of this file because seven of the eight reports are of MF7 to MF12. Alternative: no sentence; the table of the grants already shows each row as "Not granted".

### Found while writing

- **The Back Office reads the counts of a run by name.** Its model of a run names eighteen fields, so the eleven counts of MF7 to MF12 are read by no page today. That is what the Feature Specs say ("the Back Office page of a valuation run ignores the new counts"); it is not a fault.
- **There is still no page of one valuation run.** "The Back Office page of a valuation run" of the Feature Specs is the table of the newest ten on the configuration page.
- **Only this host has a page that classifies an Instrument.** A SystemAdmin and a TenantAdmin both hold `instruments.manage`, and the Adviser Portal BFF proxies `/instruments`, but no page of the Adviser Portal writes a FIF treatment or an asset category. A TenantAdmin can do it through Scalar only.
- **The list of Instruments can read as classified for an Instrument that a fund waits for.** Its column shows the row with the latest tax year (BO-I12). An exemption stands for its own tax year only, so on 1 April an `ExemptAsxListed` share of the year before is not classified for the new tax year (fund-income R21) while the list still shows the exemption. The block on the page of a fund is what names it.
- **No read names the Instruments of a fund that are not categorised.** They are `Unknown` in the actual investment mix of a fund update and in a fund limit check. A SystemAdmin finds them in the list of Instruments of the Tenant, by "Not categorised"; the Back Office cannot say which of them a fund holds.
- **The Unit Confirmation of MF4 has the matter of point 7 too**, and back-office-managed-funds.md did not draw it.
- **The Back Office has one theme**, so the look in a browser is at three widths and not in two themes.
- No place was found where the code and an accepted doc disagree.

### Found while building

No point and no row changed.

- **The fifteen columns of the valuation runs did not fit in a window of 1,280 pixels.** The table was cut exactly after "Fee payments", so nothing showed that there were three columns more. For a Tenant that has a managed fund its cells have less space at their sides, and the day stays on one line; every column is in view from 1,280 pixels on. In a narrower window the table scrolls in its box, as every table of this host does.
- **The sentence of BO-T3 is in the warning colour**, as the sentences of BO-F9 above it. It is about the one count that has that colour.
- **A failed read of the tax settings also leaves out the Instruments that the income waits for**: the page does not know them then. Only the sentence of the server is shown, in red.
- **A state that this host has no words for is shown as the server writes it.**
- **BO-T9 to BO-T11 have no failing run**: they say what the pages do not do. They, and the tests of the other rows, were proved by breaking the code in twenty-seven ways, each of which a test caught.

---

## Still open

- A page of one valuation run (point 1). A run has twenty-six counts now.
- Read-only pages of the records of a fund for support (point 4).
- Which fund waits, named on the configuration page (point 3).
- A form for the FIF treatment and the asset categories of an Instrument in the Adviser Portal (point 6).
- The Instruments that a fund holds and that are not categorised: it needs a read that does not exist.

---

## Changes to other docs

Made when this file was accepted (2027-01-02). When it landed, the notes of those docs that said "not landed" were changed.

| Doc | Change |
| --- | --- |
| [back-office.md](back-office.md) | "Valuation runs": BO34 names the columns and the lines of this file. "Managed funds": the section State and the Instruments that the income waits for. "Tenant configuration", report grants: the sentence of BO-T8. The row of the page of a fund in Routes. History rows |
| [back-office-managed-funds.md](back-office-managed-funds.md) | "The page of a fund" and "Valuation runs" point here for what this file adds; "Still open" keeps the page of one run. History row |
| [back-office-instruments.md](back-office-instruments.md) | A line that the page of a fund links to the page of an Instrument that the income of the fund waits for; the page itself does not change. History row |
| [README.md](README.md) | The row of this file |
| [features/fund-pricing-errors.md](../features/fund-pricing-errors.md), [features/fund-income.md](../features/fund-income.md), [features/fund-tax.md](../features/fund-tax.md), [features/fund-tax-statements.md](../features/fund-tax-statements.md), [features/fund-update.md](../features/fund-update.md), [features/fund-limits.md](../features/fund-limits.md) | §9: the Back Office pages are this file; in fund-income and fund-tax, the sentence that the Back Office ignores the new counts. History rows |
| [features/valuation-run.md](../features/valuation-run.md) | §9: BO34 as back-office.md has it. History row |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | §9.1: the status of this file |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

| Date | Change |
| --- | --- |
| 2026-12-29 | Written, for review. Seven points wait for confirmation |
| 2027-01-02 | Accepted. The seven points confirmed as recommended; "Changes to other docs" made. Every route, field and report code was checked against the code of the server, and no row changed. Not landed |
| 2027-01-02 | Landed. "Found while building" added, and "Tests" names where they are. No row changed |
