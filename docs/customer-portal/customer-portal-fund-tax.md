---
title: "Customer Portal — Units of a managed fund: the tax, a compensation and the fund update"
status: accepted
language: en
created: 2026-12-29
updated: 2027-01-02
related:
  - README.md
  - customer-portal.md
  - customer-portal-look.md
  - customer-portal-fund-units.md
  - ../roadmaps/managed-fund-roadmap.md
  - ../features/fund-pricing-errors.md
  - ../features/fund-tax.md
  - ../features/fund-tax-statements.md
  - ../features/fund-update.md
  - ../features/fund-dealing.md
  - ../features/interest-run.md
  - ../features/reports.md
  - ../features/trade-confirmation.md
  - ../features/customer-statement.md
  - ../features/bff-customer-portal.md
  - ../features/rich-seed-fund-tax.md
  - ../adviser-portal/adviser-portal-fund-pricing-errors.md
  - ../adviser-portal/adviser-portal-fund-tax.md
  - ../adviser-portal/adviser-portal-fund-tax-statements.md
  - ../adviser-portal/adviser-portal-fund-update.md
  - ../glossary.md
---

# Customer Portal — Units of a managed fund: the tax, a compensation and the fund update

Portal cut for what a Customer reads of the later items of a managed fund of the firm. It is the seventh of the nine specs of §9.1 of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md), the pages that the order still owes, and it draws what a Customer reads of the items **MF7**, **MF9**, **MF10** and **MF11**. It answers the rest of the roadmap's **Q19**. It consumes [features/fund-pricing-errors.md](../features/fund-pricing-errors.md), [features/fund-tax.md](../features/fund-tax.md), [features/fund-tax-statements.md](../features/fund-tax-statements.md) and [features/fund-update.md](../features/fund-update.md), all accepted and landed. Backend contracts live in those Feature Specs. This file owns the page scope, the field bindings, the words and the acceptance rows C153 to C176 in the Customer Portal.

It adds, on pages that exist: on "Tax details" of the Profile page, the stored IRD number in its masked form and the rate a managed fund uses for the Customer; on the page of an account held on the platform, a section **Fund updates**, a section **Fund tax** with each tax year and each quarter, and the activity rows of a compensation for a pricing error and of units cancelled or issued for tax; on the Reports page, the form of the Fund Tax Statement and a panel **Notices** with the Pricing Error Notices and the Fund Exit Notices of the Customer.

It needs **no server change**. Every call is under a prefix that the BFF of this portal proxies today: `/users`, `/accounts`, `/transactions` and `/reports` (without `/reports/schedules`), and `/dealing-funds` for `GET` only ([customer-portal-fund-units.md](customer-portal-fund-units.md) S1; `src/BffCustomerPortal/ApiProxy.cs`). No route, field, permission or problem code.

**Status is `accepted`** (2027-01-02), landed 2027-01-02. Its twelve points were confirmed as recommended ("Points confirmed"). What building it found is in "Found while building". It was built after [customer-portal-fund-units.md](customer-portal-fund-units.md), which had landed, and it needed no page of the Adviser Portal.

The portal stays read only, apart from the request of a report (roadmap P10; custodial-roadmap D6). A Customer tells no rate and stores no IRD number here. Nothing on a page of this cut says that a fund is a portfolio investment entity, that a rate is the one the law gives a person, that a figure is the tax an Act asks for, or that a document is the one a regulation asks for (roadmap P9). No page gives tax advice or says what a person puts in a tax return. A page says what the fund attributed, which rate was on file, what the fund did, and which document the firm made.

Backend prerequisites (landed): `irdNumber`, `investorRate`, `investorRates` and `fundTaxRate` on `GET /users/me/tax-profile` (fund-tax R37; fund-tax-statements R48); `GET /accounts/{accountId}/fund-tax-summaries` with its lines and their `documents` (fund-tax-statements R25, R49); `pricingErrorCompensation` and `fundTax` on the transaction item (fund-pricing-errors R44; fund-tax R42); the Fund Tax Statement on `POST /reports/request` (fund-tax-statements R15, R16); `triggerKind` on `GET /reports/executions` ([trade-confirmation.md](../features/trade-confirmation.md) R26); `latestFundUpdate` on `GET /dealing-funds` and the two reads under `/dealing-funds/{managedFundId}/fund-updates` (fund-update R42, R43).

The seed is [features/rich-seed-fund-tax.md](../features/rich-seed-fund-tax.md) (accepted 2027-01-02, not landed). The pages are proved with fixtures.

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- On the Profile page (`/profile`), in "Tax details": the IRD number as "On file" with its last four digits when one is stored; a part **Managed funds** with the rate a fund uses for the Customer, why it is that rate, the rate the Customer told the firm, and how to tell a rate.
- On the page of an account held on the platform (`/accounts/:id`): a section **Fund updates**, shown when the account holds units of a fund that has a released fund update.
- On the same page: a section **Fund tax**, shown when the account has a unit holder tax summary: a choice of tax year, and for each fund the totals of the year, what the fund did not tax, and each quarter with its outcome and the Fund Exit Notice.
- In the activity: the rows of units issued for a pricing error, of a compensation for a pricing error, of units cancelled for tax and of units issued for a tax credit, with the link "Pricing error notice".
- On the Reports page (`/reports`): the form of the Fund Tax Statement, in place of "parameters not available in this version"; a panel **Notices**.

**Out**

- A rate or an IRD number that a Customer enters (roadmap P10; fund-tax R2; fund-tax-statements R2). The page says whom to contact.
- The income of a fund and its tax settings (MF8): "An Adviser and a Customer read nothing of this slice" (fund-income R2). The limits of a fund, their breaches and the last PIE day (MF12): every read takes `managed-funds.read`, which a Customer does not hold (fund-limits R1). Both answer a Customer with 403.
- The pricing error itself: its days, its cause, the correct price and the other unit holders are under `/managed-funds`, which answers a Customer with 403 (fund-pricing-errors R2). A Customer reads the entry on the account and the notice.
- The attribution of a day, a quarter that is not applied yet, the total of a fund and any other unit holder (fund-tax R41).
- The list of the investor rate notices of a Customer: "A Customer has no route for the list" (fund-tax R37). The page shows the latest.
- A page of a tax year. The portal has none, so no page reads `managedFundTax` of `GET /users/customers/{id}/tax-years/{taxYear}` (fund-tax-statements R42). The Tax Year Income Summary prints it in its section 8.
- A fund update of a fund the Customer holds no unit of, and the returns, the mix and the figures of a fund update outside its PDF (point 11).
- The Dashboard, the accounts list, "Value on a day" and the page Advice: they do not change.

---

## Routes

No route is added. `/profile`, `/accounts/:id` and `/reports` gain the things of "Current slice". The nav does not change.

---

## Calls

| Call | When | Notes |
| --- | --- | --- |
| `GET /users/me/tax-profile` | The Profile page, as today | Now also read: `irdNumber`, `investorRate`, `investorRates`, `fundTaxRate` |
| `GET /dealing-funds?pageSize=100` | The Profile page, only when `investorRate` is `null`. The page of an account, as today | On the Profile page only its `totalCount` is read. On the page of an account, `latestFundUpdate` of an entry is now read |
| `GET /dealing-funds/{managedFundId}/fund-updates?pageSize=8` | The page of an account held on the platform, once for each fund the account holds units of whose `latestFundUpdate` is not `null` | The current releases, the latest quarter end first: `{ quarterEnd, releasedAt }` |
| `GET /dealing-funds/{managedFundId}/fund-updates/{quarterEnd}/download` | "Download" of a fund update | The PDF. 404 when the release was withdrawn after the list was read |
| `GET /accounts/{id}/fund-tax-summaries?pageSize=20` | The page of an account held on the platform, also one that holds no unit now | Own account or 404. The latest tax year first, then the fund's name; each summary carries its `lines`, oldest first |
| `GET /transactions?accountId=` | As today | `pricingErrorCompensation` and `fundTax` on an item |
| `GET /reports?scope=Customer` | The Reports page, as today | The three reports are found by their `code`: `customer-fund-tax-statement`, `customer-pricing-error-notice`, `customer-fund-exit-notice` |
| `POST /reports/request` | "Generate" of the Fund Tax Statement | `{ reportId, parameters: { customerId: <self>, taxYear: <Y> } }`. 202 `{ id }` |
| `GET /reports/executions?scope=Customer&triggerKind=Event&reportId=&page=1&pageSize=20` | The Reports page, once for each of the two notices that is in the list of reports | Own executions only. The History call is as today and sends no `triggerKind` |
| `GET /reports/executions/{id}`, `GET /reports/executions/{id}/download` | As today | A notice and a statement are downloaded as every report |

`GET /accounts/{id}/fund-tax-lines` is not called: every applied line of the account is in one summary (point 2).

A failed read of the fund updates, of the tax summaries or of the notices leaves the page as it is today, without the section or the panel, and shows no error. A page of an account held elsewhere sends none of these calls.

---

## Dates, amounts and words

- A quarter end, the days of a quarter, `through` and `notifiedOn` are UTC dates, shown as the day the server sent. An instant (`releasedAt`, `created`) is shown as the portal shows any instant ([customer-portal-look.md](customer-portal-look.md)).
- **A tax year** is shown as the Reports page shows it: "2028 (1 April 2027 to 31 March 2028)".
- **A figure of the tax of a fund is in NZD.** The tax reads carry no currency: every figure of a summary is in NZD (fund-tax-statements R10), and a fund with tax settings has the base currency NZD (fund-income R5). Each is written by `formatMoney` with the code "NZD".
- **The amount attributed of a quarter** (`attributedAmount` of a line) has 8 decimals. It is shown to the cent, rounded half away from zero, as the Fund Tax Statement prints it (fund-tax-statements R10, R20). `formatMoney` alone would keep four decimals.
- A figure whose label names its sign ("Tax loss", "Net tax credited to you") is shown without the sign. Any other figure below 0 keeps its minus sign. No amount is coloured by its sign.
- A rate is shown as sent, then " %": "10.5 %", "28 %".
- A number of units and a unit price are shown as [customer-portal-fund-units.md](customer-portal-fund-units.md) shows them: the decimals they have, at least 4.
- A page works out no figure. Every figure is a field of a read.

The words follow the Fund Tax Statement and the Customer Statement, so that a page and a PDF name a thing alike (fund-tax-statements R20; fund-tax R32; point 3).

| Value | Shown as |
| --- | --- |
| `irdNumber` set | "On file, ****1981", with `irdNumber.masked` as sent |
| `irdNumberHeld` `true`, `irdNumber` `null` | "On file" |
| `irdNumberHeld` `false` | "Not on file" |
| `fundTaxRate.basis` and `rateBasis` of a line: `Notified`, `NotNotified`, `NoIrdNumber`, `NonResident` | In the table of a quarter: "you told us", "no rate on file", "no IRD number held", "overseas". On "Tax details": the sentences of "Tax details" |
| `investorRate` `null` | "None" |
| `final` `true`, `false` | The status badge "Final", tone `done`; "Year so far", tone `progress` |
| `outcome` of a line: `UnitsCancelled` | "Units cancelled" |
| `UnitsIssued` | "Units issued" |
| `NothingToAdjust` | "Nothing to adjust" |
| `ZeroRated` | "Not taxed: your rate is 0%" |
| `Exited` | "Not taxed: you had left the fund" |
| A `UnitIssue` with `pricingErrorCompensation` | "Units issued for a pricing error" |
| A `UnitCompensation` with `pricingErrorCompensation` | "Compensation for a pricing error" |
| A `UnitCancellation` with `fundTax` (`outcome` `UnitsCancelled` or `Exited`) | "Units cancelled for tax" |
| A `UnitIssue` with `fundTax` (`outcome` `UnitsIssued`) | "Units issued for a tax credit" |
| A document (`notice`, `exitNotice`) with the status `Succeeded` | Its link. Any other status, and `null`: nothing, as a trade confirmation that is not there (C100) |
| The status of a run of the Fund Tax Statement | As every report run (C84): "Queued", "Running", "Succeeded", "Failed" |

A value a page does not know is shown as sent. The words "PIE", "PIR" and "prescribed" are on no page (point 5). The memo of a Transaction for tax, `PIE tax` or `PIE tax credit`, is not shown: the activity shows a memo only on an adjustment (C18).

---

## Tax details on the Profile page

The section "Tax details" of C28 keeps its three rows, its sentence about interest and its last line. Two things change.

**The row "IRD number"** shows the words of "Dates, amounts and words". The number is never shown in full: no read returns it (fund-tax-statements R6).

**A part "Managed funds"** follows the sentence about interest, under a small heading. It is shown when `investorRate` is not `null`, or when the read of `GET /dealing-funds` has a `totalCount` above 0: the firm has a fund a Customer can hold units of (point 6). With `investorRate` `null` and that read failed or empty, the part is not shown.

| Shows | From | Notes |
| --- | --- | --- |
| "Rate for fund income" | `fundTaxRate.ratePercent` | What a quarter that ended today would use (fund-tax R37) |
| One sentence, by `fundTaxRate.basis` | The table below | |
| "Rate you told us" | `investorRate`: "<ratePercent> %, on <notifiedOn>" | "None" when `null`. Shown also when the basis is `NoIrdNumber` or `NonResident`: the sentence says why it is not used |
| How to tell a rate, by `fundTaxRate.basis` | The table below, with `investorRates` | |

| `basis` | Sentence | How to tell a rate |
| --- | --- | --- |
| `Notified` | "A managed fund of your adviser's firm uses this rate for the tax on your share of its income. It is the rate you told the firm." | "To tell the firm a new rate, contact your adviser. The rates that can be recorded for you: 10.5 %, 17.5 %, 28 %. A rate is used from the first day of the quarter in which you tell it." |
| `NotNotified` | "No rate is on file for you, so a managed fund of your adviser's firm uses this rate." | "To tell the firm your rate, contact your adviser.", then the same two sentences |
| `NoIrdNumber` | "Your adviser's firm does not hold your IRD number, so a managed fund of the firm uses this rate." | "A rate can be recorded once the firm holds your IRD number. Contact your adviser." |
| `NonResident` | "Your tax residency on file is Overseas, so a managed fund of your adviser's firm uses this rate." | None: no rate is recorded for an overseas Customer (fund-tax R5) |

- The rates of the sentence are `investorRates` as sent, lowest first, each with " %". For a company the list is "0 %".
- Under the part, except for `NonResident`: "This page does not work out which rate applies to you."
- No form and no button. The section sends `GET` only.

---

## The page of an account

### Fund updates

A section under "Applications and redemptions" (C144), or under the holdings when the account has no instruction. It is shown when the account holds units of at least one fund whose entry of `GET /dealing-funds` has a `latestFundUpdate`, and the read of its fund updates has at least one item. A table, the funds in the order of the holdings, the latest quarter end first within a fund:

| Column | From |
| --- | --- |
| Fund | "<name> (<symbol>)" of the entry of `GET /dealing-funds` |
| Quarter to | `quarterEnd` |
| Released | The day of `releasedAt` |
| | The link "Download" |

- Over the table: "Your adviser's firm releases a fund update for a quarter of a fund. It is a document about the fund, not about this account."
- "Download" fetches `GET /dealing-funds/{managedFundId}/fund-updates/{quarterEnd}/download` and saves the file as `fund-update-<symbol>-<quarterEnd>.pdf`, the symbol without any character that is not one of the letters A to Z, in either case, or a digit, as the server names it (fund-update R43). When the server does not send it: "Download not available.", beside the link, as a trade document (C100).
- The section shows the latest 8 of a fund and no pager. When `totalCount` of a fund is above 8: "The latest 8 are shown."
- Nothing says that the document is the fund update that a regulation asks for, and no figure of it is on the page.

### Fund tax

A section under "Fund updates", shown when the read of the tax summaries has at least one item. The account may hold no unit now: a Customer who left a fund still reads the tax of the years they held units.

Over everything: "This shows the income that a managed fund attributed to this account, the tax the fund paid for you and the credits it used. It is not tax advice. The rate a fund uses for you is under "Tax details" on your Profile.", with "Profile" a link to `/profile`.

**The choice of tax year.** A select "Tax year" with the tax years of the read, the latest first and selected. With one tax year the select is not shown and the tax year is a line of text. The section shows the summaries of the chosen tax year, one block per fund, in the order of the read. When `totalCount` is above 20: "The latest 20 are read. Ask your adviser about an older tax year."

**A block** has the heading "<managedFundName> (<symbol>)" and the status badge of `final`.

- `final` `false`: under the heading, "Through <through>. These figures can still change until the fund has applied the tax of the last quarter of the tax year."
- `final` `true`: under the block, "The Fund Tax Statement of this tax year can be made on the Reports page. It covers all your accounts.", with "Reports" a link to `/reports`.

"Total for the year", or "Total so far" while `final` is `false`:

| Shows | From | Notes |
| --- | --- | --- |
| "Taxable income", or "Tax loss" | `attributedIncome` | "Tax loss" when it is below 0 |
| "Tax before credits" | `grossTax` | |
| "Foreign tax credits used" | `foreignTaxCreditsUsed` | |
| "Imputation credits used" | `imputationCreditsUsed` | |
| "Net tax paid for you", or "Net tax credited to you" | `netTax` | "credited" when it is below 0 |
| "How the tax was taken" | `unitsCancelled`, `unitsIssued` | "By cancelling <u> units.", "By issuing <u> units.", "By cancelling <u> units and issuing <v> units.", or "No unit was cancelled or issued." |
| "Rate at the end of the year", or "Rate of the latest quarter" while `final` is `false` | `rateAtYearEnd` | With `rateChanged`: "Your rate changed in the year." |
| "Reference" | `certificateReference` | Under it: "The same reference is on your Fund Tax Statement." |

Then, each only when its condition holds:

- **"At each rate"**, when `byRate` has two entries or more. A table, lowest rate first: Rate (`ratePercent`), Taxable income (`attributedIncome`), Tax before credits (`grossTax`), Credits used (`creditsUsed`), Net tax (`netTax`).
- When `final` is `true` and `foreignTaxCreditsNotUsed` is above 0: "Foreign tax credits the fund did not use: <amount>. The fund pays none of them out and carries none past the end of the tax year."
- **"Not taxed by the fund"**, when a line of the summary has the outcome `ZeroRated` or `Exited`: "Taxable income", or "Tax loss" (`zeroRatedIncome`); "Foreign tax credits" (`zeroRatedForeignTaxCredits`); "Imputation credits" (`zeroRatedImputationCredits`); and, when a line is `Exited`, "Paid to Inland Revenue as tax when you left" (`exitPayment`). Under it: "The fund paid no tax on this income and used none of these credits. The Fund Tax Statement of the tax year shows them for your own tax return." (point 3)

**"Each quarter"**, a table of `lines`, oldest first:

| Column | From | Notes |
| --- | --- | --- |
| Quarter | "<from> to <to>" | |
| Income | `attributedAmount`, to the cent | Below 0 it keeps its sign, with "loss" under it |
| Rate | `ratePercent`, with the words of `rateBasis` under it | |
| Tax | `tax` | Empty on a line that is `ZeroRated` or `Exited`: such a line reads as a tax of 0, whatever it stores (fund-tax-statements R3) |
| Credits used | "Foreign tax: <foreignTaxCreditsUsed>" and "Imputation: <imputationCreditsUsed>", each on a line of its own, each only when it is not 0; "None" when both are 0 | Empty on a line that is `ZeroRated` or `Exited` |
| Net tax | `netTax` | Empty on a line that is `ZeroRated` or `Exited`. Below 0 it keeps its sign, with "credit" under it |
| What was done | The words of `outcome` | `UnitsCancelled` and `UnitsIssued`: under them, "<units> units at <price>". `Exited` with `units` above 0: under it, "Your <units> units were cancelled. Their value, <amount>, is paid to Inland Revenue as tax for you." `Exited` with `units` 0: under it, "This account held no units when the fund applied the tax." |

- A line that is `Exited` has the link "Fund exit notice" in its last cell when `documents.exitNotice.status` is `Succeeded`. It downloads the file.
- Income, Tax and Net tax are `numeric`. Rate, Credits used and "What was done" mix a figure with words and are not (C85).
- Under the table: "A quarter is listed once the fund has applied its tax, which is after the quarter ends. Units cancelled for tax count as money out in "Value and return" on this page, and units issued for a tax credit as money in." (fund-tax R31)
- Not shown: `lowerRates`; `foreignTaxCredits`, `imputationCredits` and the foreign tax credits brought forward, carried forward and forfeited of a line; `heldBefore`; `appliedRatePercent`; the names and the ids of the Customer and the Account (point 4).
- No row has an action.

### The activity

A row with `pricingErrorCompensation` or with `fundTax` is drawn by this file. One that moves units also carries `unitDealing`, with `dealingInstructionId` `null`, and it is not a row of C148 or C149: it has no instruction and no Unit Confirmation (fund-pricing-errors R30; fund-tax R23). A `UnitCompensation` moves no units and carries no `unitDealing`.

| Row | Label | Under the label |
| --- | --- | --- |
| A `UnitIssue` with `pricingErrorCompensation` | "Units issued for a pricing error: <units> <symbol>" | "<managedFundName>. Issued at no cost to you." |
| A `UnitCompensation` with `pricingErrorCompensation` | "Compensation for a pricing error" | "<managedFundName>. This money can be withdrawn once the fund has paid it." |
| A `UnitCancellation` with `fundTax` | "Units cancelled for tax: <units> <symbol> at <unitPrice>" | "<managedFundName>, quarter <from> to <to>", then "Pricing day <pricingDay>". With `fundTax.outcome` `Exited`, also: "The fund treated you as having left. All the units of this account were cancelled." |
| A `UnitIssue` with `fundTax` | "Units issued for a tax credit: <units> <symbol> at <unitPrice>" | "<managedFundName>, quarter <from> to <to>", then "Pricing day <pricingDay>" |

- The units, the price and the pricing day are those of `unitDealing`; the symbol is that of the security leg. The name of the fund and the quarter are those of `pricingErrorCompensation` or of `fundTax`.
- The two rows of a pricing error have the link "Pricing error notice" when `pricingErrorCompensation.documents.notice.status` is `Succeeded`. It downloads the file.
- The amount of a `UnitCompensation` is its cash leg, by `formatMoney`. The three other rows have no cash leg and show no amount.
- Units issued for a pricing error show no price: they are issued at no cost, and the price of their day is not what the Customer paid (fund-pricing-errors R27).
- The label of the unsettled cash (C33, C146) does not change (point 9).
- None of these rows has a Reversal: a hand reverse is refused (fund-pricing-errors R30; fund-tax R23).

---

## The Reports page

### The Fund Tax Statement

When the report with the code `customer-fund-tax-statement` is selected, the page shows the tax year form in place of "parameters not available in this version" (fund-tax-statements R16):

| Field | Required | Notes |
| --- | --- | --- |
| `customerId` | yes | Hidden; value from `/users/me` |
| `taxYear` | yes | The select "Tax year" of C50: every tax year that can be reported today, the latest first and selected. Sent as a number |

- Under the select: "The statement can be made once each fund has applied its tax through the end of the tax year. It covers all your accounts."
- The select has no ", closed" mark and no line of C60, and the page does not read the tax year read for this report: the close of a tax year is about the transactions of the ledger, and an applied quarter never changes (fund-tax R24).
- "Generate" sends `{ reportId, parameters: { customerId: <self>, taxYear: <Y> } }`. No schedule controls.
- A 400 is shown at the form with the server's message, as for the two other tax year reports (C52). The one a Customer meets: "The tax of <fund name> for tax year <Y> is not applied through 31 March <Y> yet." A 404 shows "Not found"; any other failure "Report is not available."
- The run is polled and downloaded as every report. A run that failed shows the badge "Failed"; no read gives a Customer its reason.
- In History, a run of this report shows "Tax year <Y>" beside its status, from `parameters.taxYear`, as a run of a period report shows its period (C88, C99).
- A statement that the firm made for every unit holder is in History too: a batch makes it with the trigger kind `Manual` (fund-tax-statements R18).

### Notices

A panel under History, shown when at least one of its two reads has an execution with the status `Succeeded`.

- The page finds the reports with the codes `customer-pricing-error-notice` and `customer-fund-exit-notice` in the list of `GET /reports?scope=Customer`. For each that is there it reads the executions made by an event. A report that is not granted is not in the list, and no call is sent for it.
- Over the list: "Documents that your adviser's firm made for you about a managed fund. A notice that belongs to an entry is also linked on the page of its account."
- One row per execution with the status `Succeeded`, the newest first over both reads: `reportName`, "Made <the day of created>" and the button "Download". An execution with any other status is not shown.
- When `totalCount` of a read is above 20: "The newest 20 of each kind are shown."
- The dropdown and History are as they are (C7): neither lists a report made by an event, and the History call sends no `triggerKind`. A Unit Confirmation and a trade confirmation are in no list of this page.

It is the one place where a Customer finds a Pricing Error Notice that has no entry on an account: one for a difference below the least compensation of the fund, and one that the firm pays outside the platform (fund-pricing-errors R37, R38; point 10).

---

## Pages that exist

| Page | What changes |
| --- | --- |
| `/profile`, "Tax details" (C28) | The value of "IRD number"; the part "Managed funds". Its three rows, its sentence and its last line stay |
| `/accounts/:id` | The two sections and the four rows of the activity. The holdings, the sentence under them, "Applications and redemptions" and the rows of C148 and C149 stay. C148 and C149 now hold for a row with neither `pricingErrorCompensation` nor `fundTax` |
| `/accounts/:id`, the cash figures (C33, C146) | Nothing. `unsettledCash` holds the money of a compensation that the fund has not paid (fund-pricing-errors R28) |
| `/accounts/:id`, "Value and return" | Nothing. Units cancelled for tax are in "Money out" and units issued for a tax credit in "Money in" (fund-tax R31); the sentence under "Each quarter" says so |
| `/reports` (C7, C50, C52, C60) | The form of the Fund Tax Statement; "Tax year <Y>" on its runs in History; the panel "Notices". A report the page has no form for keeps "parameters not available in this version" |
| `/dashboard`, `/accounts`, `/accounts/:id/valuation`, `/advice` | Nothing |

---

## Acceptance

| ID | Role / state | Action | Expected |
| --- | --- | --- | --- |
| C153 | A Customer whose IRD number is stored | Profile, "Tax details" | "IRD number" reads "On file, ****1981". With `irdNumberHeld` `true` and no number stored it reads "On file"; with `false`, "Not on file". No page shows the number in full. |
| C154 | A Customer of a firm that has a fund in `GET /dealing-funds`, or with a rate on file | Profile, "Tax details" | The part "Managed funds" with "Rate for fund income" from `fundTaxRate.ratePercent` and the sentence of its basis, for each of the four bases. With no rate on file and no fund of the firm, or a failed read of the funds, the part is not shown. |
| C155 | The same | Profile, "Tax details" | "Rate you told us" shows the rate and its day, or "None". The sentences of how to tell a rate follow the basis and list `investorRates`. An overseas Customer has none. No form, no button, and no call but `GET`. |
| C156 | A Customer who holds units of a fund with a released fund update | The page of the account | The section "Fund updates" with a row per release: the fund, the quarter end and the day it was released, the latest first. With no release, or a failed read, there is no section. |
| C157 | The same | "Download" on a row | The PDF of that quarter is downloaded from `/dealing-funds/{managedFundId}/fund-updates/{quarterEnd}/download`. A 404 shows "Download not available." beside the link. |
| C158 | A Customer with units issued for a pricing error | The activity | The row reads "Units issued for a pricing error: <units> <symbol>", with the name of the fund and "Issued at no cost to you." under it. It shows no price, no pricing day and no amount. |
| C159 | A Customer who was paid a compensation | The activity | The row reads "Compensation for a pricing error" with its amount, the name of the fund and "This money can be withdrawn once the fund has paid it." |
| C160 | A Customer whose Pricing Error Notice was made | The rows of C158 and C159 | Each has the link "Pricing error notice", which downloads the file. With any other status there is no link and no word. |
| C161 | A Customer whose units were cancelled for tax | The activity | The row reads "Units cancelled for tax: <units> <symbol> at <unitPrice>", with the fund, the quarter and the pricing day under it, and no amount. With the outcome `Exited` it also has the sentence that the fund treated the Customer as having left. It does not read "Units redeemed". |
| C162 | A Customer who got units for a tax credit | The activity | The row reads "Units issued for a tax credit: …" with the fund, the quarter and the pricing day. |
| C163 | A Customer with a dealt application and a row of C158, C161 or C162 | The activity | The row of the application is as C148, with its Unit Confirmation. The other rows have no link "Unit confirmation". |
| C164 | A Customer whose account has tax summaries of two tax years | The page of the account | The section "Fund tax" with its first sentence and the select "Tax year", the latest selected. It shows the blocks of the chosen tax year, one per fund. With one tax year there is no select. An account with no summary has no section. |
| C165 | The same, a final tax year | A block | The badge "Final"; "Total for the year" with the rows as written, each figure in NZD; the reference; the sentence that points to the Reports page. A `netTax` below 0 reads "Net tax credited to you" without a sign; an `attributedIncome` below 0 reads "Tax loss". |
| C166 | The same, a tax year that is not final | A block | The badge "Year so far", "Through <through>" with its sentence, "Total so far" and "Rate of the latest quarter". No sentence about the Reports page and none about foreign tax credits that were not used. |
| C167 | A Customer whose rate changed in the year | A block | "Your rate changed in the year." and the table "At each rate" with one row per entry of `byRate`. With one rate there is no table. |
| C168 | A Customer with a line that was not taxed | A block | "Not taxed by the fund" with the income and the two credits, and its sentence. With an `Exited` line it also shows "Paid to Inland Revenue as tax when you left". A summary with no such line has no such part. |
| C169 | A Customer with lines of each outcome | "Each quarter" | One row per line, oldest first, with the columns as written, the words of each basis and of each outcome, and the units and the price of a cancellation and of an issue. The income is to the cent. Tax, Credits used and Net tax are empty on a `ZeroRated` and on an `Exited` line. |
| C170 | A Customer with an `Exited` line whose notice was made | "Each quarter" | The line has the link "Fund exit notice", which downloads the file. With any other status there is no link. |
| C171 | Customer | The page of an account | No form, no button that writes, and no call but `GET`. No call under `/managed-funds` and none to `/accounts/{id}/fund-tax-lines` is sent. A failed read of the fund updates or of the tax summaries leaves the page of today. An account held elsewhere sends neither. |
| C172 | A Customer, the Fund Tax Statement granted | Reports, the report selected | The form has one field, "Tax year", the select of C50, with its sentence and no mark of C60. Generate sends `{ reportId, parameters: { customerId: <self>, taxYear: <Y> } }`. The tax year read is not sent for this report. |
| C173 | The same, a fund that is not final for the tax year | Generate | The 400 is shown at the form with the server's message. A run that failed shows the badge "Failed". |
| C174 | A Customer with runs of the Fund Tax Statement | Reports, History | Each run shows "Tax year <Y>" beside its status, and "Download" when it succeeded. |
| C175 | A Customer with a Pricing Error Notice and a Fund Exit Notice | Reports | The panel "Notices" lists both, the newest first, each with its name, its day and "Download". The reads send `triggerKind=Event` and the id of the report. With no notice, or with neither report granted, there is no panel and, for a report that is not granted, no call. The dropdown and History do not list them. |
| C176 | Customer | Every page of this cut | None of the words "PIE", "PIR", "prescribed", "advice" (but in "It is not tax advice."), "must" and "should" is in a sentence of this cut. No sentence says that a rate is the right one or what goes in a tax return. |

---

## Tests

| Rows | Where |
| --- | --- |
| C153–C155 | `features/profile/TaxDetailsSection.test.tsx` |
| C156, C157 | `features/accounts/FundUpdatesSection.test.tsx` |
| C158–C163 | `features/accounts/AccountDetailPage.test.tsx` |
| C164–C170 | `features/accounts/FundTaxSection.test.tsx` |
| C171 | `features/accounts/AccountDetailPage.test.tsx`, with the two reads failing |
| C172–C174 | `features/reports/FundTaxStatementForm.test.tsx`, which also asserts the one sentence of the form for C176 |
| C175 | `features/reports/NoticesPanel.test.tsx` |
| C176 | `features/accounts/fundTaxWords.test.ts`, which reads the sources of this cut |

The fixtures of `src/test/units.tsx` have a tax profile, a tax summary with its lines, a released fund update and the four rows of the activity, with the figures of fund-tax §1.1 and §8.1 and of fund-tax-statements §1.1 and §8.1. Those of the Reports page are in `src/test/reports.tsx`.

What the server decides is not proved here: a rate, an outcome, whether a tax year is final, who may read a notice.

The pages were looked at in a browser before the cut landed, at 1280, 800 and 390 pixels, in both themes, with the calls answered from fixtures and not by a server: "Tax details" with each basis; an account with two funds and two tax years, one final and one not, with a line of each outcome; and the Reports page with the form and the panel.

---

## Points confirmed

All twelve were confirmed as recommended on 2027-01-02, with the acceptance. Each point states the recommendation, which the sections above are written by, and the alternative.

1. **Everything is on pages of today.** Recommended: the tax reads are per Account, so the tax is on the page of the account, beside the units and the rows it explains; the rate is with the other tax details; the statement and the notices are with the reports. No nav item and no route. Alternative: a nav item "Funds" with a page of the tax over every account.
2. **One read for the tax of an account, and a choice of tax year.** Recommended: `GET /accounts/{id}/fund-tax-summaries` carries every applied line of the account inside its summaries, so the page needs no second read and shows a tax year at a time. `GET /accounts/{id}/fund-tax-lines` is not called. Alternative: a flat list of quarters from the lines read, and the tax years only in the PDF.
3. **The words of the Fund Tax Statement, without its sentences on a tax return.** Recommended: the labels and the words of a basis and of an outcome are those the PDF prints (fund-tax-statements R20), so that a figure has one name. The PDF also prints "It is yours to include in your tax return" and "you may claim it as a credit" (its statements 5 and 6). The page says what the fund did and points to the statement, which carries those sentences beside "This statement is not tax advice". Alternative: the page prints the same sentences.
4. **What a block leaves out.** Recommended: `lowerRates` is a figure of the firm's file for Inland Revenue, and `byRate` shows the same income by rate; the foreign tax credits brought forward, carried forward and forfeited of a quarter are shown as one figure for the year, as the PDF does. Alternative: every field of the read, in a table that a Customer cannot use.
5. **No "PIE" and no "PIR".** Recommended: the pages say "managed fund" and "rate", as the Fund Tax Statement does; fund-tax says of itself that no rate is called the prescribed investor rate of the Act (roadmap P9). Alternative: "(PIR)" after "Rate for fund income", because a person may know the abbreviation.
6. **The part "Managed funds" of "Tax details" is shown only when it can matter.** Recommended: `fundTaxRate` is on the profile of every Customer, also of a firm with no fund, where "28 %, no rate on file" would read as a fault. The part is shown when a rate is on file or the firm has a fund in `GET /dealing-funds`. No read tells a Customer whether a fund has tax settings, so a firm whose fund is not taxed this way shows the part too. Alternative: always shown.
7. **A Customer who wants to tell a rate reads whom to contact and which rates can be recorded.** Recommended: no form (roadmap P10); the list is `investorRates`; one sentence says from when a rate is used (fund-tax R6), and one that the page does not work out which rate applies. Alternative: no list, only "contact your adviser".
8. **Units issued for a pricing error show no price.** Recommended: the notice says "at no cost to you", and a price beside the units reads as what was paid. The rows of the tax show the price: it is what the tax was turned into units at. Alternative: every row of units shows "at <unitPrice>".
9. **The money of a compensation that has not arrived: one sentence on the row, and the label of the cash stays.** Recommended: the row always says "This money can be withdrawn once the fund has paid it.", as the notice prints it for good. No read tells a Customer whether it has arrived, so the label of the unsettled cash can read "From sales, not settled yet" while the money is that of a compensation. Alternative: a field `settled` on `pricingErrorCompensation`, a server change, and the label of C146 for it.
10. **A panel "Notices" on the Reports page.** Recommended: a Pricing Error Notice is made also for a difference below the least compensation and for a payment outside the platform (fund-pricing-errors R37), and such a line has no Transaction, so no entry carries its link; and the activity shows only its newest 20 rows. The panel reads the executions of the two notices with `triggerKind=Event`, a filter that exists. It changes what C7 and C100 decided for a report made by an event, for these two reports only: a notice is rare, a trade confirmation is not. Alternative: no panel; the firm gives such a notice to the person itself, which fund-pricing-errors R37 leaves to the firm anyway.
11. **The fund update is shown only beside a holding of units, the latest 8 of a fund.** Recommended: a Customer may read the fund update of every fund of the firm (fund-update R42), but the portal has no page of the firm's products, and a list of funds a person does not hold reads as an offer. Alternative: a list of every fund of `GET /dealing-funds` with its fund updates; or one line with the latest on the row of the holding and no section.
12. **The form of the Fund Tax Statement asks nothing before it sends.** Recommended: the tax year form of C50 without the mark of C60, and the server's message when a fund is not final. The page cannot know it beforehand: a fund with income attributed and no applied quarter refuses the statement and is in no summary (fund-tax-statements R16). Alternative: read the tax year read of the chosen year and its `managedFundTax.notices` first.

### Found while writing

- **Today the activity names these rows wrongly.** A cancellation of units for tax reads "Units redeemed: … at …", units issued for a pricing error or for a tax credit read "Units issued: … at …" with a pricing day, and a `UnitCompensation` shows the name of the server. The portal draws every row with `unitDealing` as a deal (C148, C149). C158 to C162.
- **A Pricing Error Notice can have no entry.** A line that is below the least compensation, or paid outside the platform, has a notice and no Transaction (fund-pricing-errors R29, R37). Point 10.
- **No read tells a Customer whether the money of a compensation has arrived.** `settled` is on the compensation line, under `/managed-funds`. Point 9.
- **A tax line carries no currency and no pricing day.** The figures are in NZD by fund-tax-statements R10. The pricing day of a cancellation or an issue is on its row of the activity, from `unitDealing`.
- **`fundTaxRate` is on the profile of every Customer**, also of one who holds no unit and of a firm with no fund. Point 6.
- **A Customer cannot read whether a fund has tax settings.** So the page of an account says nothing of tax before the first quarter of the account is applied.
- **A run that failed gives a Customer no reason.** An execution item carries no error text ([reports.md](../features/reports.md) §8.1). A statement that is refused when it is generated shows "Failed" and nothing more.
- **History shows no name of a report and no tax year today.** A run of the FIF Report and of the Tax Year Income Summary shows its status and "Download" only. This cut adds the tax year for the Fund Tax Statement and leaves the two others.
- **`GET /dealing-funds` lists Open funds.** The fund updates of a Closed fund can be read by its id (fund-update R42), but an account holds no unit of a Closed fund, so the section never asks for them.
- **A statement made by the firm's batch is in the Customer's History**, though the Customer did not ask for it (fund-tax-statements R18).
- **`formatMoney` keeps up to four decimals**, so the amount attributed of a quarter needs its own rounding to the cent.
- No place was found where the code and an accepted doc disagree.

### Found at acceptance

Checked against the code of the server and of the portal on 2027-01-02. No point and no row changed.

- **A `UnitCompensation` has no `unitDealing`.** It posts one cash leg and no units (fund-pricing-errors R28). "The activity" said that every row of this file carries one. Its row shows none of those fields.
- **The server keeps only the letters A to Z and the digits of a symbol in the name of the file**, so the portal does the same. The BFF passes no `Content-Disposition` on.
- **A final tax year points to the Reports page also when the firm was not granted the Fund Tax Statement.** The page of an account does not read the list of reports, so it cannot know. Built as written; "Still open" names it.

### Found while building

No point and no row changed.

- **The seven columns of "Each quarter" did not fit in a window of 1,280 pixels**: "What was done" began out of view. The two days of a quarter are on two lines, the columns of the two tables in a block are closer than in a card of their own, and the last column wraps. In a narrower window the table scrolls in its card, as every table does.
- **A loss of less than half a cent read "-0.00 NZD".** An amount that rounds to 0 has no sign now, and no "loss" under it. The advisory fee uses the same rounding and has no amount below 0.
- **The fund updates are one read of the page with one call for each fund.** A call that fails leaves out its fund and takes nothing from the others.
- **On "Tax details" the two rates stand side by side**, and the sentence of the basis is under both.
- **A download that does not arrive at all says "Download not available." too.** Before, only an answer that refused it did. It holds for every document of the portal.
- **In History, a download that is refused says so only while a form is open**, because the page shows its messages in the form. That was so before this cut and is not changed. The panel "Notices" says it beside the notice.
- **C171 and C176 have no failing run**: they say what the pages do not do. They, and the tests of the other rows, were proved by breaking the code in twenty ways, each of which a test caught.

---

## Still open

- A Customer who tells a rate or gives an IRD number in the portal (roadmap P10).
- A field that says whether the money of a compensation has arrived (point 9).
- A page of a tax year with `managedFundTax` beside the dividends and the interest.
- The tax of every account of a Customer in one view. The Fund Tax Statement has it.
- The fund update of a fund the Customer does not hold, and the figures of a fund update on a page (point 11).
- The sentence that points to the Reports page under a final tax year, for a firm that was not granted the Fund Tax Statement: it names a form that the page does not offer.
- A refused download in History, which says nothing while no form is open.
- The reason of a failed run, the name of the report in History, and the tax year on a run of the two other tax year reports.
- A notice that is sent to the Customer. The platform stores a document and sends nothing (fund-pricing-errors R37; fund-tax-statements R23).
- The firm's name in the sentences, in place of "your adviser's firm" ([customer-portal.md](customer-portal.md), "Still open").

---

## Changes to other docs

Made when this file was accepted (2027-01-02). When it landed, the notes of those docs that said "not landed" were changed.

| Doc | Change |
| --- | --- |
| [customer-portal.md](customer-portal.md) | "Current slice": the things of this cut. "Routes": `/profile`, `/accounts/:id`, `/reports`. "API calls": the new reads and the fields. "Reports page (field bindings)": the form of the Fund Tax Statement. C7, C28, C100: the panel "Notices", the IRD number and the part "Managed funds". "Acceptance": a section that points to C153–C176 here. History row |
| [README.md](README.md) | The row of this file |
| [customer-portal-fund-units.md](customer-portal-fund-units.md) | C148, C149: a row with `pricingErrorCompensation` or `fundTax` is of this file. "Still open": the bullet of the tax and the fund update goes. History row |
| [customer-portal-look.md](customer-portal-look.md) | "The tone of each status": "Final" and "Year so far". "The account page": the `numeric` columns of "Each quarter" and of "At each rate". History row |
| [features/fund-pricing-errors.md](../features/fund-pricing-errors.md), [features/fund-tax.md](../features/fund-tax.md), [features/fund-tax-statements.md](../features/fund-tax-statements.md), [features/fund-update.md](../features/fund-update.md) | §9: the Customer's view is this file; the pages of the Customer Portal no longer ignore the new fields. History rows |
| [features/bff-customer-portal.md](../features/bff-customer-portal.md) | §8.3: the reads of this cut, under prefixes that are proxied. No prefix is added. History row |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | Q19: confirmed for MF7 to MF11 as this file writes it. §9.1: this spec accepted |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

No term is added to [glossary.md](../glossary.md): the pages use the terms it has.

---

## History

| Date | Change |
| --- | --- |
| 2026-12-29 | Written, for review. Twelve points wait for confirmation |
| 2027-01-02 | Accepted. The twelve points confirmed as recommended, and with them the rest of Q19 of the roadmap; "Changes to other docs" made. "Found at acceptance" added: a `UnitCompensation` with no `unitDealing`, the name of a file, and a firm without the Fund Tax Statement. Not landed |
| 2027-01-02 | Landed. "Found while building" added, and "Tests" names the fixtures as they are. "Still open": a refused download in History. No row changed |
