---
title: "Adviser Portal — Managed funds: pricing errors"
status: accepted
language: en
created: 2026-12-29
updated: 2027-01-03
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal.md
  - adviser-portal-managed-funds.md
  - adviser-portal-fund-dealing.md
  - adviser-portal-fund-charges.md
  - adviser-portal-fund-tax.md
  - adviser-portal-fund-update.md
  - adviser-portal-page-structure.md
  - adviser-portal-page-pass.md
  - adviser-portal-nav-groups.md
  - adviser-portal-dashboard-work-first.md
  - adviser-portal-reports.md
  - ../roadmaps/managed-fund-roadmap.md
  - ../features/fund-pricing-errors.md
  - ../features/fund-units.md
  - ../features/fund-dealing.md
  - ../features/fund-valuation.md
  - ../features/fund-tax.md
  - ../features/trade-confirmation.md
  - ../features/reports.md
  - ../features/compliance-role.md
  - ../features/rich-seed-fund-tax.md
  - ../customer-portal/customer-portal-fund-tax.md
  - ../backoffice/back-office-fund-tax.md
  - ../glossary.md
---

# Adviser Portal — Managed funds: pricing errors

Portal cut for the pricing errors of a managed fund. It is the first of the nine specs of §9.1 of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md), the pages that the order still owes, and it draws the item **MF7**. It consumes [features/fund-pricing-errors.md](../features/fund-pricing-errors.md), accepted and landed on 2026-12-27. Backend contracts live in that Feature Spec. This file owns the page scope, the field bindings, the words and the acceptance rows `PE` in the Adviser Portal.

It adds, under the tab **Unit prices** of the page of a fund: the **price check** of a range of days and of one day; the **pricing errors** of a fund; the form that records one; and the page of one pricing error, with its days, its totals, the firm's payment, the outcome that one person proposes and another approves, the follow-up, the deals and the compensation lines. It also draws a pricing error on the pages that exist: a unit price, the fund, the Dashboard, the pricing settings, a Transaction, a dealing settlement, a fund valuation, the unit register, a bank receipt, and the form of the Pricing Error Report on the Reports page.

It needs **no server change**. Its routes are under `/managed-funds`, which [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) S1 put on the allow-list of the BFF; `/reports`, `/transactions` and `/statement-lines` are proxied today. It needs one small change to a shared component of the portal, the page tabs (point 1).

**Status is `accepted`** (2026-12-29), landed 2026-12-29. Its fourteen points were confirmed as recommended ("Points confirmed"). What building it found is in "Found while building". It is built after the three Adviser Portal cuts of MF6, which have landed, and before or after the other eight specs of §9.1.

Nothing on a page of this cut says that an error the platform records is a pricing error under the Act, that a difference is or is not material, that a person was restored, or that a notice or a report is the one a regulation asks for (fund-pricing-errors §11; roadmap P9). A page says what the platform measured, what the firm stated, and what two people of the firm decided.

Backend prerequisites (landed): the routes of fund-pricing-errors §8 under `/managed-funds`; `pricingError` on the unit price item and `openPricingErrors` on the fund item's `unit`; `pricingErrorThresholdPercent` and `minimumCompensationAmount` on a row of pricing settings; `pricingErrorCompensation` and `pricingErrorPayment` on the transaction item; `compensationLines` on a dealing settlement; `pricingErrorId` on a line of a fund valuation, on a register line and on the statement line item (fund-pricing-errors R44); the catalog reports `pricing-error-report` and `customer-pricing-error-notice` (R37, R39).

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- Two links on the tab Unit prices: "Pricing errors" and "Check past prices".
- The price check of a range of days, and the page of the check of one day with its lines.
- The list of the pricing errors of a fund; the form that records one and changes a draft; "Delete".
- The page of one pricing error: the days, the totals, the firm's payment, the outcome, the follow-up, the deals, the compensation lines, and "Record a payment made outside the platform".
- The steps "Propose the outcome", "Withdraw the proposal" and "Approve".
- A pricing error on the list of unit prices and on the page of a unit price.
- On the fund: the open pricing errors on Overview and on the list of the funds; a line in the Dashboard panel "Waiting for someone".
- The two new fields of a row of pricing settings, on the table, in the form of a row and in "Set up the units".
- On the page of a Transaction: the sections Pricing error compensation and Pricing error payment; the unit dealing detail of a compensation.
- A dealing settlement of the direction `Compensation`; the two new kinds of line of a fund valuation; a register line of a compensation; a bank receipt that is the firm's payment.
- The form of the Pricing Error Report on the Reports page, and where the Pricing Error Notice of an Account is found.
- A ComplianceOfficer reads all of it and sees no action.

**Out**

- What a Customer sees of a compensation and its notice: [customer-portal-fund-tax.md](../customer-portal/customer-portal-fund-tax.md). The count `pricingErrorsApplied` of a valuation run and the pages of a SystemAdmin: [back-office-fund-tax.md](../backoffice/back-office-fund-tax.md).
- A pricing error in the rich seed. The seed is [features/rich-seed-fund-tax.md](../features/rich-seed-fund-tax.md). The pages are proved with fixtures.
- A preview of the correct price, the deals or the lines before a draft is saved. The server works them out on the save (point 4).
- A payment of the firm that the platform sends, a reminder of it, and a write-off of one that never arrives (fund-pricing-errors §2, "Still open").
- A read of the errors for the supervisor: candidate MF20.
- A page of one unit holder tax line, which a tax deal names by `fundTaxLineId`. No page takes that id; a tax deal links to the tax lines of its Account, a page of [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) (point 13).
- An Adviser on any page under `/managed-funds` (fund-pricing-errors R2).

---

## Routes

Routes in **bold** are new.

| Path | Who | Notes |
| --- | --- | --- |
| **`/managed-funds/:id/pricing-errors`** | TenantAdmin, ComplianceOfficer | The pricing errors of the fund, under the tab Unit prices |
| **`/managed-funds/:id/pricing-errors/new`**, **`…/pricing-errors/:errorId/edit`** | TenantAdmin | The form of a pricing error. `?days=<date>,<date>` names the days of a new one |
| **`/managed-funds/:id/pricing-errors/:errorId`** | TenantAdmin, ComplianceOfficer | The page of a pricing error |
| **`/managed-funds/:id/price-checks`** | TenantAdmin, ComplianceOfficer | The price check of a range of days. `?from=&to=` name the range |
| **`/managed-funds/:id/price-checks/:date`** | TenantAdmin, ComplianceOfficer | The price check of one day, with its lines |
| `/managed-funds`, `/managed-funds/:id`, `…/unit-prices`, `…/unit-prices/:date`, `…/unit/new`, `…/settings`, `…/settings/pricing/new`, `…/settings/pricing/:settingsId/edit`, `…/valuations/:date`, `…/register`, `…/dealing`, `…/dealing/settlements/:settlementId` | as they are | "Pages that exist" |
| `/transactions/:id`, `/statement-lines/:id`, `/reports`, `/dashboard` | as they are | "Pages that exist" |

- The five new pages keep the header and the tabs of the page of a fund, with the tab **Unit prices** current (PS37). No tab and no nav item is added, and the nav item Funds is current on them.
- The page tabs of the portal make a tab current on its own route and on the routes under it, and these routes are beside `/unit-prices`, not under it. So a tab of the shared component may name other paths that it is current on, and the tab Unit prices names `/pricing-errors` and `/price-checks` of the fund (point 1).
- Every new path is added to the paths a sign-in may return to. An Adviser who opens one sees `/forbidden`.
- "May write" in this file means a TenantAdmin. "May change" means a TenantAdmin on an Open fund: the server refuses the record, the change, the delete and the three steps on a Closed fund, and takes the follow-up and a payment recorded outside the platform on any fund.

---

## Calls

`F` stands for `/managed-funds/{id}` and `E` for `F/pricing-errors/{errorId}`.

| Call | When | Notes |
| --- | --- | --- |
| `GET F/unit-price-checks?from=&to=` | The price check, when the address has both days; the form of a new pricing error opened with `?days=` | At most 31 days. Not paged: `{ items }` |
| `GET F/unit-price-checks/{date}` | The page of the check of a day | |
| `GET F/pricing-errors?status=&open=&page=&pageSize=20` | The list | `open=true` only when "Open only" is ticked |
| `GET E` | The page of a pricing error; the edit form | |
| `POST F/pricing-errors`, `PUT E`, `DELETE E` | "Save" of the form; "Delete" | The whole body; `rowVersion` on a change |
| `POST E/propose`, `POST E/withdraw`, `POST E/approve` | The three steps | `outcome`, `reason` and `rowVersion`; `rowVersion`; `rowVersion` |
| `PUT E/follow-up` | "Write the follow-up" | `correctedOn`, `preventionSteps`, `rowVersion` |
| `GET E/compensation-lines?position=&remedy=&belowMinimum=&page=&pageSize=20` | The section Compensation lines | |
| `GET E/deals?page=&pageSize=20` | The section Deals, when it is opened | |
| `POST E/compensation-lines/{lineId}/record-payment` | "Record a payment made outside the platform" | `paidOn`, `note` and the `rowVersion` of the line |
| `GET /reports/executions/{executionId}/download`, `POST /reports/executions/{executionId}/retry` | The notice of a line or of a Transaction; "Make again" | As a trade document ([adviser-portal-reports.md](adviser-portal-reports.md) D126) |
| `GET /managed-funds?pageSize=100`, `GET F/pricing-errors?status=Proposed,Approved,Applied,NotMaterial&pageSize=100` | The form of the Pricing Error Report | The funds, closed ones too; the errors of the chosen fund that are no draft |
| `POST /reports/request` | "Generate now" of that form | `{ reportId, parameters: { pricingErrorId } }` |
| `GET /managed-funds?enabledOnly=true&pageSize=100` | The Dashboard line | The call the shell sends today for the count of Funds; no call is added |
| `GET F`, `GET F/unit-prices`, `GET F/unit-prices/{date}`, `GET F/unit-pricing-settings`, `GET F/valuations/{date}`, `GET F/unit-register/lines`, `GET F/dealing-settlements`, `GET /transactions/{id}`, `GET /statement-lines/{id}` | As today | Each reads the fields of R44 that this cut draws |

No call of this cut is sent for an Adviser, but those of a Transaction and of the download of a notice.

---

## Dates, amounts and words

- Every day is a UTC date, as on every page of a fund. `foundOn`, `correctedOn`, `paidOn` and `appliedDay` are days; `enteredAt`, `proposedAt`, `approvedAt`, `appliedAt`, `receivedAt` and `checkedAt` are instants, shown as the portal shows any instant.
- A price is shown with the `priceDecimals` of its day where the read gives them (a day of an error, the check of one day, a unit price), and else with the decimals it has, at least 4. A number of units is shown with the decimals it has, at least 4. An amount is shown in the currency of the error or the check, with the decimal places of that currency. `managementFeeExcess` is shown with the 8 decimals the server keeps. A percentage is shown as sent, with its sign and "%".
- The portal works out no figure. The correct price, the size of a day, the deals, the lines and every total are fields of a read. Two fields are compared in one place: a day of a check **differs** when its `checkedPrice` is not `null` and is not its `publishedPrice` (point 5).
- The words are those of the glossary: **pricing error**, **correct price**, **price check**, **compensation line**, **firm compensation payment** ("the firm's payment" on a page), **materiality threshold**, **least compensation**. A page says "at or above the threshold". It never says of its own that a day or an error is material: "material" and "not material" are what a person proposed and what two people decided.

| Value | Shown as |
| --- | --- |
| Status of a pricing error: `Draft`, `Proposed`, `Approved`, `Applied`, `NotMaterial` | "Draft", "Proposed, waits for a second person", "Approved, waits for the valuation run", "Applied", "Not material" |
| An `Applied` error with `settled` `true`, `false` | "Applied, settled", "Applied, not settled" |
| `outcome`: `Material`, `NotMaterial` | "Material", "Not material" |
| `reachesThreshold` `true`, `false`; `null` on a check that is not complete | "At or above the threshold", "Below the threshold"; empty |
| `basis` of a day: `NetAssetValue`, `StatedValue` | The words of [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md): "From the net asset value", "From a value stated by a person". A day on the basis `Launch` has no check and is in no error |
| `position`: `Disadvantaged`, `Advantaged`, `Unaffected` | "Got too little", "Got too much", "No difference" |
| `remedy`: `Units`, `Payment`, `OutsidePlatform` | "Units issued", "Money paid into the account", "Paid by the firm, outside the platform" |
| `expectedRemedy`, the same three | "Expected: units", "Expected: money into the account", "Expected: the firm pays outside the platform" |
| A line with `belowMinimum` | "Below the least compensation: nothing is issued or paid" |
| A `Payment` line with `settled` `true`, `false` | "The money has arrived", "The fund has not paid it yet" |
| `firmPayment.status`: `None`, `AwaitingReceipt`, `Received` | The sentences of "The firm's payment"; "Waiting for the firm's payment"; "Received" |
| `allowed`: `Change`, `Delete`, `Propose`, `Withdraw`, `Approve` | The actions "Edit", "Delete", "Propose the outcome", "Withdraw the proposal", "Approve" |
| `kind` of a deal: `Application`, `Redemption`, `TaxCancellation`, `TaxIssue` | "Application", "Redemption", "Units cancelled for tax", "Units issued for a tax credit" |
| `form` of a deal: `Units`, `Amount`, `All`; `null` | The words of [adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md); nothing |
| `side` of a check line: `Asset`, `Liability` | "Asset", "Liability" |
| `kind` of a check line | The words of the kind on the page of a fund valuation; a kind with no words there shows its name |
| Status of a notice: `Queued`, `Running`; `Succeeded`; `Failed` | "Notice: Being made"; the link "Notice", which downloads it; "Notice: Could not be made" |
| Kind of a fund valuation line: `CompensationReceivable`, `CompensationPayable` | "Compensation not yet paid by the firm", "Compensation not yet paid to former unit holders" |
| `direction` `Compensation` | "Compensation: the fund pays the client money account" |
| Reason of a register line `PricingErrorCompensation` | "Pricing error compensation" |
| Transaction type `UnitCompensation` | "Compensation for a pricing error" |
| Source kinds `PricingErrorCompensation`, `PricingErrorPayment` | "Pricing error compensation", "Firm's payment for a pricing error" |
| Statement line method `PricingErrorPayment` | "Firm's payment for a pricing error" |
| Reason `SettlementMismatch` on a line whose reference starts with `PE-` | "Names a pricing error and is not its payment" |

Four things have the tone of something that waits for a person ([adviser-portal-page-pass.md](adviser-portal-page-pass.md), "Tones"): a `Proposed` error; an `Applied` error that is not settled; a line with the remedy `OutsidePlatform` and no recorded payment; and a day of a check that differs, is at or above the threshold and is in no pricing error. An `Approved` error has the tone of work in progress: it waits for a run, not for a person. Everything else is plain text.

---

## The price check

`/managed-funds/:id/price-checks`. For a fund with no unit: the sentence of the tab Unit prices.

Over the form: "A price check works a past pricing day out again as the books stand now, and shows the result beside the published price. It writes nothing and changes no price."

- **The form.** From and To, two dates, and "Check". A new page starts with To on `unit.pricedThrough` and From 30 days before it, both empty for a fund that is not priced yet, and sends nothing. "Check" puts both days in the address, and a page whose address has both sends the call. So a reload asks again, and a link can name a range. The form refuses, before it sends, a From after To and a range of more than 31 days, with the server's words (`A check covers at most 31 days.`). A 400 is shown at its field.
- **The table**, oldest day first: Pricing day (a link to the check of the day); Basis; Published price; Checked price (`checkedPrice`); Difference (`differencePercent`); Threshold (`thresholdPercent`, with the words of `reachesThreshold` under it); Net asset value used (`pricedNetAssetValue`); Checked net asset value (`checkedNetAssetValue`); and a last cell that says one of: "Same price"; "Differs"; "Could not be checked in full", when `complete` is `false`; and the link "Pricing error" when `pricingErrorId` is not `null`.
- Under a day on the basis `StatedValue`: "Priced from a value stated by a person. The check values the books and does not know that figure."
- With no item: "No day of this range has a price that was worked out from a value: a day with no published price, or with the launch price, has no check."
- Under the table: "A check sees what changed the value of a past day after it was stored: a split, a consolidation or a bonus entered late, a price or an exchange rate that was missing, a dividend entered late. It does not see a mistake that the books still hold: a booking made late, a close of the data vendor that was wrong, a fund charge accrued on a wrong value. A check with no difference does not show that a price was right, and a pricing error can be recorded whatever a check says." (fund-pricing-errors R8)
- **From a day that differs to a pricing error.** For a person who may change, a day that differs, is complete, has no pricing error and is on or before `unit.dealtThrough` has a checkbox. "Record a pricing error for the ticked days" opens the form with `?days=`. A day after `unit.dealtThrough` has no checkbox and shows the server's words: "The dealing of <date> is not done yet."

### The check of a day

`/managed-funds/:id/price-checks/:date`. A heading with the day. A grid: Published price; Checked price; Difference; Threshold, with the words of `reachesThreshold`; Basis; Units on issue at the end of the day before (`unitsOnIssue`); Net asset value used (`pricedNetAssetValue`); Net asset value as stored (`storedNetAssetValue`); Checked net asset value; Checked (`checkedAt`); and "Pricing error", a link, when `pricingErrorId` is not `null`.

A table **Lines**, in the order of the read: What (the words of the kind, and the name of the account of an `Account` line as a link to it); Side; Currency; Stored amount; Checked amount; Stored value; Checked value; Difference (`difference`). A value that is `null` reads "Not counted". A checkbox "Only lines that differ", off to start, hides the lines whose `difference` is 0. Under the table: "A line that was entered after the day was stored has 0 as its stored amount."

Links: "The unit price of this day", "The fund valuation of this day", "All checks" and, for a person who may change, on a day that could be ticked on the page before, "Record a pricing error for this day". When `complete` is `false`: "The valuation of this day as it stands now leaves something out, so no price was worked out again." A day with no check (404) shows "This day has no check: it has no published price, or its price was the launch price."

---

## The pricing errors of a fund

`/managed-funds/:id/pricing-errors`. For a fund with no unit: the sentence of the tab Unit prices.

Over the table: "A pricing error is your firm's record that the published price of one or more days was wrong, with the net asset value each day should have had. A published price is never changed. The platform measures the difference and lists who dealt at the price; two people of your firm say whether the error is material."

- A table from the list call, in the order of the read: Days ("<firstDay>", or "<firstDay> to <lastDay>", a link to the page of the error, with "<dayCount> days" under it when there are more than one); Status; Largest difference (`largestErrorPercent`, with the words of `reachesThreshold` under it); Deals (`dealCount`); The firm pays (`firmPaymentAmount` with `currency`); Found on; Entered (`enteredAt`).
- Filters, both in the address: Status (All, or one of the five) and "Open only" (`open=true`), off to start. A pager. With none: "This fund has no pricing error." With a filter that finds nothing: "No pricing error matches these filters."
- For a person who may change, on a fund with a unit: "Record a pricing error". For every reader: the link "Check past prices".

### The form of a pricing error

`/managed-funds/:id/pricing-errors/new` and `…/:errorId/edit`. The edit form is for an error whose `allowed` names `Change`; opened on any other it goes to the page of the error. Opened on a Closed fund or a fund with no unit it goes to the list.

- **Cause** (1 to 2,000 characters). Under it: "The nature and the cause of the error, in your firm's words. It is printed on the Pricing Error Report as written."
- **Found on**, a date, not after today. Under it: "The day your firm became aware of the error."
- **What the notice tells a unit holder** (at most 1,000 characters, optional). Under it: "Printed on the notice of each account that got too little, as written. It is needed before the error is proposed as material."
- **Days**, 1 to 366 rows, each a Day and "Net asset value the day should have had, in <currency>", with "Add a day" and "Remove". Under the rows: "Each day is a pricing day whose price is published and whose dealing is done. The figure is one net asset value, after the fund charges of the day."
- **Opened with `?days=`**, the form has a row for each day named. It sends the one check call from the first to the last of them and fills the figure of each named day with its `checkedNetAssetValue`, where the check of the day is complete. Over the rows it then says: "Filled in from a price check made now: the net asset value of each day as the books stand now. Change a figure where your firm states another." A day the read leaves out, or a range of more than 31 days, leaves the figure empty.
- Over the button: "Saving works the error out: the correct price of each day, its size beside the threshold of the fund, every instruction dealt at those prices, and what each account got too little or too much. A draft posts nothing and tells nobody. The published prices are not changed."
- **"Save"** sends `cause`, `foundOn`, `noticeText` (or `null`) and `days`, with `rowVersion` on a change, and opens the page of the error. A 400 is shown at its field: `Cause`, `FoundOn`, `NoticeText`; `Days` over the rows; `Days[i].Date` and `Days[i].CorrectNetAssetValue` at row `i`; one under the empty key over the button. After a 409 the form says that another person changed the error and starts again from the error as it is now.

---

## The page of a pricing error

`/managed-funds/:id/pricing-errors/:errorId`. A heading "Pricing error of <firstDay>" or "Pricing error of <firstDay> to <lastDay>", with the status. An unknown id (404) shows "Not found" and the link "All pricing errors".

**What it waits for**, one sentence under the heading:

| Status | Sentence |
| --- | --- |
| `Draft` | "A draft. It posts nothing and tells nobody. Propose its outcome when the figures are right." |
| `Proposed` | "Proposed as <outcome> by <proposal.proposedBy.name>. It waits for a second TenantAdmin." |
| `Approved` | "Approved. The next valuation run applies it, in the dealing of the next pricing day whose price is published. The run is every day at 13:00 UTC. Nothing is posted until then." While `unit.heldDate` of the fund is not `null`, it adds: "The held price of <heldDate> holds this too." |
| `Applied`, not settled | "Applied on <appliedDay>, not settled: the firm's payment, a payment of the fund to a former unit holder, or a payment outside the platform is still open." |
| `Applied`, settled | "Applied on <appliedDay> and settled." |
| `NotMaterial` | "Two people of your firm decided that this error is not material. Nothing was issued or paid and no notice was made. The figures stay as they were worked out. Its days can be named in a later pricing error." |

**The record.** A grid: Found on; Entered ("<enteredBy.name>, <enteredAt>"); Deals (`dealCount`); Largest difference (`largestErrorPercent`, with the words of `reachesThreshold`). Then Cause and "What the notice tells a unit holder" as written, the second with "Not written yet." for `null`. Under the grid: "The threshold is a setting of the fund. Whether the error is material is decided by two people of your firm, not by this figure."

**Days.** A table from `days`, oldest first: Pricing day (a link to the unit price of the day); Basis; Published price; Correct price; Difference (`errorPercent`); Threshold (`thresholdPercent`, with the words of `reachesThreshold`); Net asset value used (`pricedNetAssetValue`); Correct net asset value; Too high by (`overstatement`, as sent: below 0 for a day that was too low); Units on issue (`unitsOnIssue`); Management fee on value that was not there (`managementFeeExcess`); Deals (`dealCount`). Under it: "The correct price is the correct net asset value divided by the units the published price was worked out with. The difference is a percentage of the correct price."

**Totals**, from `totals`. A grid: Accounts that got too little (`disadvantagedCount`); that got too much (`advantagedCount`); with no difference (`unaffectedCount`); Owed to those who got too little (`compensation`); Below the least compensation ("<belowMinimumCount> account(s), <belowMinimumAmount>", with "Least compensation <minimumCompensationAmount>" under it, or "No least compensation" for 0); Units issued (`unitsIssued`); Paid into accounts (`amountPaid`); To pay outside the platform (`amountOutsidePlatform`); What the fund lost (`fundLoss`); Management fee on value that was not there (`managementFeeExcess`). The three that are `null` until the error is applied read "Not applied yet". Under the grid: "An account that got too much keeps it. Your firm pays that amount into the fund."

**The firm's payment**, from `firmPayment`: Amount, Reference, the status, Received (`receivedAt`), and the link "Transaction" when `transactionId` is not `null`. One sentence, by the fields:

- `AwaitingReceipt`: "Your firm pays <amount> <currency> from its own bank account into a bank account of the fund in <currency>, with the reference <reference>. The platform sends nothing. It finds the payment by the reference and the amount, which must both be exact."
- `None`, on an error that is not `Applied` and not `NotMaterial`, with an amount above 0: "Due once the error is applied."
- `None`, with an amount of 0: "Nothing to pay."
- `None`, on a `NotMaterial` error: "Not due: the error is not material."

**The outcome.** When `proposal` is not `null`: "Proposed as <outcome> by <proposedBy.name>, <proposedAt>" and the reason as written. When `approvedBy` is not `null`: "Approved by <approvedBy.name>, <approvedAt>". When `appliedDay` is not `null`: "Applied on <appliedDay>, <appliedAt>".

**The follow-up.** "Cause put right on <correctedOn>" and "What was done so that it does not happen again", as written; each "Not stated yet." for `null`. Under it: "Both are your firm's words for the Pricing Error Report. They change no figure."

**The report.** For a TenantAdmin, on an error that is not `Draft`: "The Pricing Error Report of this error is asked for on the Reports page.", with a link to `/reports`.

### The actions

For a person who may change, each shown only when `allowed` names it:

| Action | Shown when | What it does |
| --- | --- | --- |
| "Edit" | `Change` | Opens the form |
| "Delete" | `Delete` | Asks once: "Delete this draft? Its days, deals and lines go with it." Sends `DELETE E` and opens the list |
| "Propose the outcome" | `Propose` | A dialog: Outcome, one of "Material: the accounts that got too little are compensated, and each is given a notice" and "Not material: nobody is compensated and no notice is made"; and a reason (required, at most 500 characters). Under them: "Another TenantAdmin must approve the outcome. The platform shows the size of each day beside the threshold of the fund; what that means is for your firm to say." While `noticeText` is `null`, "Material" cannot be chosen, with the server's words: "Write what the notice tells a unit holder before the error is proposed as material." Sends `propose` |
| "Withdraw the proposal" | `Withdraw` | Asks once: "The error becomes a draft again and the proposal is dropped." Sends `withdraw`. Every TenantAdmin has it, the one who proposed too |
| "Approve" | `Approve`, and `proposal.proposedBy.id` is not the signed-in person | A dialog with no field. It shows the outcome and the reason once more, with the largest difference, the amount owed to those who got too little and the firm's payment. For `Material`: "The next valuation run applies it: units are issued, money is credited, and a notice is made for each account that got too little. It cannot be undone." For `NotMaterial`: "Nobody is compensated and no notice is made. The record stays, and its figures never change." Sends `approve` |

For the person who proposed, in the place of "Approve": "A second person approves an outcome you proposed."

For a TenantAdmin, in every status and on a Closed fund too: **"Write the follow-up"**, a dialog with "Cause put right on" (a date, optional, not after today) and "What was done so that it does not happen again" (optional, at most 2,000 characters). It sends both, `null` for an empty one, with `rowVersion`.

A 400 is shown in the dialog, at its field (`Outcome`, `Reason`, `CorrectedOn`, `PreventionSteps`) or over its button. After a 204 the page reads the error and the fund again. After a 409 it reads the error again and says: "Another person changed this pricing error. It is shown as it is now."

### Compensation lines

A section of the page. Over the table: "One line for each account that dealt at a price of this error, netted over its deals. An account that holds units when the error is applied is issued the units it is short of. One that holds none is paid the money into its account. One that takes no posting is paid by your firm outside the platform."

A table from the lines call, in the order of the read: Customer (a link); Account (a link); the words of `position`; Difference (`loss`, as sent: below 0 for an account that got too much); Units short (`units`); Amount (`amount`); What was done; and Notice. `units` and `amount` are empty on a line that is not `Disadvantaged`.

"What was done" reads, by the fields:

- A line with `belowMinimum`: its words.
- `remedy` `null` and `expectedRemedy` not `null`: the words of the expected remedy, with "Decided when the error is applied." under them.
- `Units`: "Units issued", `appliedAt`, and the link "Transaction".
- `Payment`: "Money paid into the account", `appliedAt`, the words of `settled`, and the links "Transaction" and "Dealing settlement" (`/managed-funds/:id/dealing/settlements/:dealingSettlementId`).
- `OutsidePlatform` with `paidOutside` `null`: "Your firm pays this person directly. No payment is recorded yet."; for a TenantAdmin, "Record a payment made outside the platform".
- `OutsidePlatform` with `paidOutside`: "Paid outside the platform on <paidOn>: <note>", and "<by.name>, <at>".
- Any other line: nothing.

**Notice**, from `documents.notice`, is drawn as a trade document of a fill ([adviser-portal-reports.md](adviser-portal-reports.md) D126): a link "Notice" that downloads the file when its status is `Succeeded`; "Notice: Being made"; "Notice: Could not be made", with "Make again" for a TenantAdmin. `null` shows nothing. A ComplianceOfficer reads the name and the state and has no link: the download of a Customer's document answers 403 for the role (point 10). Under the table: "The platform stores a notice and sends it to nobody. Giving it to the person is your firm's to do."

Filters: Position; Remedy; "Below the least compensation only" (`belowMinimum=true`). A pager. With no line: "Nobody dealt at a price of this error." With a filter that finds nothing: "No line matches these filters."

**"Record a payment made outside the platform"** is a dialog: "Paid on" (a date, on or after `appliedDay`, not after today) and a note (required, at most 500 characters). It says: "<amount> <currency> is owed to <customerName>. The platform moves no money for this line and checks nothing about the payment. A recorded payment cannot be changed." It sends `paidOn`, `note` and the `rowVersion` of the line. A 400 is shown in the dialog, at `PaidOn` or `Note` or over the button. After a 409 the lines are read again.

### Deals

A section, folded shut, read when it is opened. A table from the deals call, in the order of the read: Pricing day; Kind, with the words of `form` under it; Customer (a link); Account (a link); Published price; Correct price; As dealt ("<units> units, <amount>"); At the correct price ("<correctUnits> units, <correctAmount>"); Units short (`unitsShort`); Money short (`cashShort`); Difference (`loss`); and the link "Instruction" when `dealingInstructionId` is not `null`. A deal of the kind `TaxCancellation` or `TaxIssue` has the link "Tax lines of the account" (`/accounts/:accountId/fund-tax`) in its place, once [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) has landed that page. A pager of its own. Under it: "A figure below 0 is what the account got more than at the correct price. The difference of a deal is in money, at the correct price of its day. No interest is added."

---

## Pages that exist

- **The tab Unit prices.** For a fund with a unit, over the chart: the links "Pricing errors", with "<unit.openPricingErrors> open" beside it when the number is above 0, and "Check past prices". The table gains a column "Pricing error": on a row whose `pricingError` is not `null`, "Correct price <correctPrice> (<errorPercent>)" and the status, as a link to the error. Under the chart, when one of its prices has a `pricingError`: "Some of these prices are named in a pricing error. A published price is never changed; the correct price is on the pricing error."
- **The unit price of a day.** When `pricingError` is not `null`, a section **Pricing error**: "A pricing error names this day: <status>. The price your firm states the day should have had is <correctPrice> <currency>; the published price differs from it by <errorPercent>. The published price stays as it is.", and the link "Open the pricing error". On a `Published` record whose basis is not `Launch`: the link "Check this day"; and, when its `pricingError` is `null` and its day is on or before `unit.dealtThrough`, for a person who may change, "Record a pricing error for this day", which opens the form with `?days=<date>`.
- **Overview of a fund.** Under the grid, only when `unit.openPricingErrors` is above 0, in the tone of something that waits: "<n> pricing error(s) are open.", a link to the list with "Open only" ticked.
- **The list of the funds.** A fund whose `unit.openPricingErrors` is above 0 has under its name "<n> pricing error(s) are open.", a link to the same.
- **The Dashboard.** The panel "Waiting for someone" gains, for a TenantAdmin, a line "Pricing errors" with the words "open", after "Unit prices held". The lines of the funds stand in one order, each from the cut that adds it: "Unit prices held", "Pricing errors", "Fund tax quarters" ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md)), "Limit breaches" ([adviser-portal-fund-limits.md](adviser-portal-fund-limits.md)). Its count is the sum of `unit.openPricingErrors` over the funds of the list call that the shell sends today. It opens `/managed-funds`. It is left out while the count is 0, as "Unit prices held" is, and it is in the sum of the title. No nav item has this count (point 8).
- **The pricing settings.** The table of the tab Settings gains "Materiality threshold" (`pricingErrorThresholdPercent` with "%") and "Least compensation" (`minimumCompensationAmount`; "None" for 0). The form of a row, and "Set up the units", gain two fields: "Materiality threshold (%)", above 0 and at most 100 with at most 2 decimals, starting at 0.30, with under it "A day of a pricing error is shown as at or above the threshold when its published price differs from the correct price by this much or more. Your firm still says whether an error is material."; and "Least compensation (<currency>)", 0 or more, starting at 0, with under it "An account whose difference is below this amount is issued and paid nothing, and is told so. 0 is no minimum." A row has nine fields; the form sends all nine, and a new row starts with the nine of the row in effect today. A 400 is shown at `PricingErrorThresholdPercent` or `MinimumCompensationAmount`.
- **The page of a Transaction.** For a Transaction with `pricingErrorCompensation`, a section **Pricing error compensation**: Fund, a link for a person who may open a fund and text for an Adviser; "Pricing error", a link that an Adviser is not shown; the notice of `documents.notice`, drawn as on a compensation line; and one sentence. On a `UnitIssue`: "These units were issued at no cost, for a pricing error of the fund: the units the account was short of." On a `UnitCompensation`: "This money was paid for a pricing error of the fund. Until the fund has paid it into the client money account it can buy and cannot be withdrawn." Under it: "A compensation for a pricing error is corrected by its fund." The section Unit dealing of such a `UnitIssue`, whose `unitDealing.dealingInstructionId` is `null`, shows no link "Instruction" and no unit confirmation, and reads "Booked when the pricing error was applied. The pricing day is the day it was applied on, and the price is the published price of that day." in the place of the sentence of a dealt instruction. For a Transaction with `pricingErrorPayment`, a section **Pricing error payment**: "The firm's payment into the fund for a pricing error.", with the links "Fund" and "Pricing error". Neither Transaction has "Reverse": its source is not a hand entry.
- **What an Adviser meets.** An Adviser opens no route under `/managed-funds` and reads no pricing error. On the page of a Transaction of a Customer's account an Adviser reads the section Pricing error compensation with the name of the fund as text, no link to the pricing error, the sentence, and the notice as a link that downloads. The Transactions list and the tab Activity show the type in the words of "Dates, amounts and words". The figure "Not settled" of the account counts the money of a compensation until the fund has paid it.
- **A dealing settlement.** A settlement of the direction `Compensation` has its words in the list and on its page. The list shows no number in "Instructions" for it. Its page has, in the place of the table Instructions, a table **Compensation lines** from `compensationLines`: Customer, Account, Amount, and the link "Pricing error". Under the heading: "The pricing day of a compensation is the day the pricing errors were applied on." When it is `AwaitingCash`: "The fund's account cannot pay this yet. The compensation is credited and the customers have it as unsettled cash. Sell holdings of the fund, then have it paid." "Pay" and "Pay again" as for a settlement of redemptions.
- **A fund valuation of a day.** A line `CompensationReceivable` reads "Compensation not yet paid by the firm", with the link "Pricing error" (`pricingErrorId`). A line `CompensationPayable` reads "Compensation not yet paid to former unit holders", with "Applied on <pricingDay>" and the link to its dealing settlement.
- **The unit register.** A line with the reason `PricingErrorCompensation` shows its words and, in the place of "Instruction", the link "Pricing error" (`pricingErrorId`). The link "Transaction" stays.
- **A bank receipt.** A line with `pricingErrorId` links to the pricing error, under the fund of its bank account (`managedFundId`), shows the method in its words, and accepts no action: "Undo match" is not shown. An unmatched line with the reason `SettlementMismatch` whose reference starts with `PE-`, the platform's reference of a firm compensation payment, has the words of the table above and the sentence "Return it to the payer, or ignore it with a note."
- **A bank reconciliation.** The item `UnitDealingUnsettled` reads "Units dealt or compensation credited, money not yet moved": it is also the item of the cash leg of a compensation (fund-pricing-errors R35).
- **The Reports page.** For a TenantAdmin, "Run" of `pricing-error-report` shows two selects in the place of "parameters not available in this version". "Fund" has the funds of `GET /managed-funds?pageSize=100` by name, with " (closed)" after a Closed one, and the only fund chosen when there is one. "Pricing error" has the errors of the chosen fund that are no draft, each "<firstDay> to <lastDay> · <status>". Generate sends `{ reportId, parameters: { pricingErrorId } }`. With no fund: "Your firm has no managed fund." With no such error: "This fund has no pricing error to report. A draft has no report." A 400 is shown at the form with the server's message. Above the button: "Each run prints the error as it is at that time. Ask again when more is known." The report takes no schedule, so "New schedule" does not offer it. The list of the reports has "The firm" in the column **For**. In History, under the filter **For** "The firm", a row of the report shows "A pricing error" as its parameters. The server lists the report to a TenantAdmin only, so an Adviser and a ComplianceOfficer see none of it.
- **Close account and the closure of an account.** The refusals of fund-pricing-errors R45 are shown as the server words them, where the page shows a refusal today.

---

## Acceptance (PE)

| ID | Behaviour |
| --- | --- |
| PE1 | The five new routes show the header and the tabs of the fund with the tab Unit prices current, for a TenantAdmin and a ComplianceOfficer. The two form routes are a TenantAdmin's. An Adviser sees `/forbidden`, and no call under `/managed-funds` is sent for an Adviser. The page of a fund still has seven tabs and the nav no new item. |
| PE2 | The tab Unit prices of a fund with a unit shows the links "Pricing errors", with the number of open ones when above 0, and "Check past prices". A fund with no unit shows neither. |
| PE3 | The price check sends no call until its address has `from` and `to`, starts with To on `unit.pricedThrough` and From 30 days before, and refuses a From after To and a range of more than 31 days before it sends. A 400 is shown at its field. |
| PE4 | The table of the check shows the columns as written, the three figures empty and "Could not be checked in full" for a day with `complete` `false`, "Same price" or "Differs" by the two prices, the sentence of a day on the basis `StatedValue`, and the link of a day with `pricingErrorId`. The two sentences of what a check is and of what it sees are shown. |
| PE5 | A checkbox is shown only to a TenantAdmin of an Open fund, on a day that differs, is complete, has no pricing error and is on or before `unit.dealtThrough`. "Record a pricing error for the ticked days" opens the form with those days in `?days=`. |
| PE6 | The check of a day shows the grid, the lines in the order of the read with "Not counted" for a `null` value, "Only lines that differ", and its sentence for a day that is not complete and for a 404. |
| PE7 | The list shows the columns as written, the words of each status with "settled" or "not settled" on an `Applied` error, the two filters in the address, the pager, and "Record a pricing error" only for a TenantAdmin of an Open fund with a unit. |
| PE8 | The form sends `cause`, `foundOn`, `noticeText` and `days` whole, with `rowVersion` on a change, and opens the page of the error. A 400 is shown at its field, at the row of `Days[i]`, or over the button. A 409 starts the form again from the error as it is. |
| PE9 | Opened with `?days=`, the form has a row per day, sends one check call for their range, fills each figure from `checkedNetAssetValue` where the check is complete, and says where the figures came from. It shows no correct price and no deal before the save. |
| PE10 | The edit form opened on an error whose `allowed` does not name `Change` goes to the page of the error; either form opened on a Closed fund or a fund with no unit goes to the list. |
| PE11 | The page of an error shows the sentence of its status, with the sentence of a held price on an `Approved` error while `unit.heldDate` is not `null`. |
| PE12 | The record, the table of days and the totals show the fields as written: a price with the `priceDecimals` of its day, `managementFeeExcess` with 8 decimals, `overstatement` and `errorPercent` with their sign, and "Not applied yet" for the three totals that are `null`. |
| PE13 | The firm's payment shows the amount, the reference and one of its four sentences by `firmPayment.status`, the status of the error and the amount; `Received` shows `receivedAt` and the link to its Transaction. |
| PE14 | "Edit", "Delete", "Propose the outcome", "Withdraw the proposal" and "Approve" are shown only to a TenantAdmin of an Open fund, and each only when `allowed` names it. |
| PE15 | The dialog of "Propose the outcome" sends `outcome`, `reason` and `rowVersion`, shows its sentences, and does not let "Material" be chosen while `noticeText` is `null`. |
| PE16 | "Approve" is not shown to the person whose id is `proposal.proposedBy.id`, who sees the sentence in its place. Its dialog shows the outcome, the reason and the three figures, and the sentence of its outcome. A refusal of the server is shown in the dialog. |
| PE17 | "Withdraw the proposal" is shown to every TenantAdmin while `allowed` names it, asks once and sends `rowVersion`. "Delete" asks once, sends `DELETE` and opens the list. |
| PE18 | "Write the follow-up" is shown to a TenantAdmin in every status and on a Closed fund, and sends `correctedOn`, `preventionSteps` and `rowVersion`, with `null` for an empty one. The page shows "Not stated yet." for each that is `null`. |
| PE19 | After a 204 of a step the page reads the error and the fund again. After a 409 it reads the error again and shows its sentence. |
| PE20 | The compensation lines show the columns as written, `units` and `amount` empty on a line that is not `Disadvantaged`, the words of a line with `belowMinimum`, the expected remedy with its sentence while `remedy` is `null`, and the three filters with the pager. |
| PE21 | A line with the remedy `Units` links to its Transaction; one with `Payment` links to its Transaction and its dealing settlement and shows the words of `settled`. |
| PE22 | "Record a payment made outside the platform" is shown to a TenantAdmin on a line whose remedy is `OutsidePlatform` and whose `paidOutside` is `null`, and sends `paidOn`, `note` and the `rowVersion` of the line. A recorded payment shows the day, the note, the person and the time, and no action. |
| PE23 | The notice of a line is a link that downloads only when its status is `Succeeded`; the other states show their words; "Make again" is a TenantAdmin's on a `Failed` one. A ComplianceOfficer sees the state and no link. |
| PE24 | The section Deals is read only when it is opened, and shows each deal with the words of its kind, `TaxCancellation` and `TaxIssue` among them, and "Instruction" only when `dealingInstructionId` is not `null`. A tax deal links to the tax lines of its Account once that page exists. |
| PE25 | The list of unit prices shows the correct price, the difference and the status of a row with `pricingError`, as a link. The page of a unit price shows the section Pricing error with its sentence and its link, and "Check this day" and "Record a pricing error for this day" by the rule written. |
| PE26 | Overview of a fund and the list of the funds show the sentence of the open pricing errors only when `unit.openPricingErrors` is above 0, as a link to the list with "Open only" ticked. |
| PE27 | The Dashboard panel shows the line "Pricing errors" to a TenantAdmin with the sum of `unit.openPricingErrors`, from the call the shell sends today, and leaves it out with a sum of 0. It is in the sum of the title. No nav item and no folded nav group shows this count. |
| PE28 | The table of pricing settings shows the two new columns. The form of a row and "Set up the units" show the two fields with their starting values, send nine fields, start a new row from the nine of the row in effect, and show a 400 at either field. An empty field and a value that is not a number are refused on the page (FU16 of [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md)). |
| PE29 | The page of a Transaction with `pricingErrorCompensation` shows the section with the sentence of its type, the notice, and no "Reverse". A `UnitIssue` of a compensation shows no link "Instruction" and the sentence of a compensation in the section Unit dealing. |
| PE30 | The page of a Transaction with `pricingErrorPayment` shows its section with the two links. |
| PE31 | For an Adviser the section Pricing error compensation shows the fund as text and no link to the pricing error, and the notice downloads. No link to a route under `/managed-funds` is drawn for an Adviser. |
| PE32 | `UnitCompensation`, `PricingErrorCompensation` and `PricingErrorPayment` are shown in the words of this file on every list and page that shows a type or a source. |
| PE33 | A dealing settlement of the direction `Compensation` shows its words, its compensation lines with the link to their pricing error in the place of the instructions, its sentence under the heading, and its own sentence when `AwaitingCash`. |
| PE34 | On the page of a fund valuation, a `CompensationReceivable` line links to its pricing error and a `CompensationPayable` line shows the day it was applied on and links to its settlement. |
| PE35 | A register line with the reason `PricingErrorCompensation` shows its words and the link "Pricing error", and no link "Instruction". |
| PE36 | A bank receipt with `pricingErrorId` links to the pricing error, shows the method in its words and no "Undo match". A `SettlementMismatch` line whose reference starts with `PE-` has its own words and the sentence of a payer. The reconciliation item `UnitDealingUnsettled` has its new words. |
| PE37 | On the Reports page a TenantAdmin runs the Pricing Error Report with the two selects; the select of errors offers no draft; Generate sends `pricingErrorId` and no other field; a 400 is shown at the form. History shows "A pricing error". An Adviser and a ComplianceOfficer do not see the report. |
| PE38 | A ComplianceOfficer opens the price check, the check of a day, the list and the page of a pricing error with its lines and its deals, and sees no checkbox, no form, no button, no dialog and no line about the report. |
| PE39 | No page of this cut works out an amount, a price or a percentage: every figure shown is a field of a read. The words "material" and "not material" stand only for the outcome a person proposed or two people decided, and in the name of the threshold. No page holds "compliant", "complies" or "by law". |

---

## Tests

| Rows | Where |
| --- | --- |
| PE1 | `components/PageTabs.test.tsx`, `app/router.test.tsx`, `features/session/session.test.ts`, `features/managedFunds/ManagedFundPage.test.tsx` |
| PE2, PE25 | `features/managedFunds/UnitPricesTab.test.tsx`, `UnitPricePage.test.tsx` |
| PE3–PE6 | `features/pricingErrors/PriceChecksPage.test.tsx`, `PriceCheckDayPage.test.tsx` |
| PE7 | `features/pricingErrors/PricingErrorsPage.test.tsx` |
| PE8–PE10 | `features/pricingErrors/PricingErrorFormPage.test.tsx` |
| PE11–PE19 | `features/pricingErrors/PricingErrorPage.test.tsx` |
| PE20–PE24 | `features/pricingErrors/CompensationLines.test.tsx`, `PricingErrorDeals.test.tsx` |
| PE26, PE27 | `features/managedFunds/ManagedFundOverview.test.tsx`, `ManagedFundsPage.test.tsx`; `features/dashboard/DashboardPage.test.tsx`; `layouts/ShellLayout.test.tsx` |
| PE28 | `features/managedFunds/FundSettingsTab.test.tsx`, `PricingSettingsFormPage.test.tsx`, `UnitSetupPage.test.tsx` |
| PE29–PE32 | `features/transactions/TransactionDetailPage.test.tsx`, `TransactionsListPage.test.tsx`, `transactionLabels.test.ts` |
| PE33–PE35 | `features/managedFunds/DealingSettlementPage.test.tsx`, `FundDealingTab.test.tsx`, `FundValuationPage.test.tsx`, `UnitRegisterTab.test.tsx` |
| PE36 | `features/statementLines/StatementLines.test.tsx`, `statementLineLabels.test.ts`; `features/bankReconciliations/bankReconciliationLabels.test.ts`, `BankReconciliations.test.tsx` |
| PE37 | `features/reports/ReportsPage.test.tsx`, `reportLabels.test.ts` |
| PE38 | `app/complianceOfficer.test.tsx`, and the tests of the pages named |
| PE39 | `features/pricingErrors/pricingErrorWords.test.ts`, which reads the sources of the feature |

The cut touches code that features share (`src/components`, `src/layouts`, `src/app`), so `npm test` runs before each commit of those parts. What the server decides is not proved here: a correct price, a difference, a deal, a line, a remedy, what `allowed` names, who may approve, whether a line of the bank is the firm's payment.

The pages are looked at in a browser before the cut lands, at 1280, 800 and 390 pixels, in both themes, with the calls answered from fixtures: a check with a day that differs, a draft, a proposed error as its proposer and as a second person, an approved one, an applied one that is not settled with a line of each remedy, and one that is not material.

---

## Points confirmed

All fourteen were confirmed as recommended on 2026-12-29, with the acceptance. Each point states the recommendation, which the sections above are written by, and the alternative.

1. **The new pages are beside `/unit-prices`, and the tab Unit prices is made current on them.** Recommended: the routes that the nine specs of §9.1 share, `/managed-funds/:id/pricing-errors` and `/managed-funds/:id/price-checks`. The shared page tabs make a tab current on its own route and under it only, so a tab gains an optional list of other paths it is current on. It is the first tab of the portal that needs it. Alternative: the routes under the tab, `/managed-funds/:id/unit-prices/errors` and `…/unit-prices/checks`, as the pages of Charges and Dealing are under their tabs. That needs no change to the component, and puts two fixed words beside the route `/unit-prices/:date`.
2. **Two links over the chart, and two lists of their own.** Recommended: a pricing error and a price check are rare, and the tab stays the prices. Alternative: sections on the tab itself, which makes the tab three lists long.
3. **One page for a pricing error: the lines are a section, the deals are folded shut.** Recommended: the lines are where a person works (a remedy, a payment outside the platform, a notice). The deals are opened to check a line, as the lines of the unit register are. Alternative: a page each for the deals and for the lines.
4. **The form shows no correct price, deal or line before it is saved.** Recommended: the server works a draft out on every save (fund-pricing-errors R13), and a draft posts nothing. A figure in the form would be a second copy of the rounding rules. Alternative: a preview, which needs a route that writes nothing.
5. **A day of a check "differs" when the checked price is not the published price.** Recommended: it is a comparison of two fields, and `differencePercent` rounds a small difference to 0.00. Alternative: a day differs when `differencePercent` is not 0.
6. **The form of a new error is filled in from a price check, and says so.** Recommended: fund-pricing-errors §11 point 4 leaves this to the page. The person can change each figure, and a check cannot see every cause (R8). Alternative: empty figures always.
7. **A price check is asked for with a button, and its range is in the address.** Recommended: a check values each day again, and fund-pricing-errors R5 calls it a question a person asks. Alternative: the page checks the last 31 days when it opens.
8. **The open pricing errors are a line of the Dashboard and a sentence on the fund, from `unit.openPricingErrors`, and no nav count.** Recommended: the nine specs of §9.1 keep the one count of Funds for a held price. The line is the first of the panel that is not the count of a nav item. Its count is of every open error, an approved one that waits for the run and an applied one that waits for money among them. Alternative A: only the errors that wait for a person, `Draft` and `Proposed`, which needs a list call for each fund. Alternative B: the count is added to the count of Funds.
9. **"Approve" is hidden from the person who proposed**, with a sentence in its place, as every four-eyes page of the portal. "Withdraw the proposal" is every TenantAdmin's. The server still decides.
10. **The notice is drawn as a trade document, with "Make again", and a ComplianceOfficer reads its state only.** Recommended: a failed notice then has a way out for a TenantAdmin (the retry of trade-confirmation R27, which a Unit Confirmation also takes). The role holds no `reports.customer.read` ([compliance-role.md](../features/compliance-role.md) R9), so a link would answer 403. Alternative: as the Unit Confirmation of [adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md) UD17, with no "Make again".
11. **The Pricing Error Report is asked for on the Reports page only.** Recommended: as every report of the firm; the pages of the two reconciliations have no button for their report either. The page of an error says where to ask. Alternative: a button on the page of the error, which is a second way to ask for a report.
12. **The two new settings are in the one form of a row.** Recommended: a body carries the whole row (fund-pricing-errors R4), so the form sends nine fields. A new row starts from the row in effect, so a threshold that a firm set stays until it changes it.
13. **A tax deal has its words, and links to the tax lines of its Account.** Recommended: no page takes the id of one tax line, and the deal names its Account. The page `/accounts/:id/fund-tax` is of [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md), so the link is drawn from the cut that lands second. Alternative: no link, and `fundTaxLineId` is read by nothing.
14. **The follow-up is a dialog on the page of the error, in every status.** Recommended: it is two fields that the firm writes when they are known, and the server takes it in every status (R24). Alternative: fields of the form, which is for a draft only.

### Found at acceptance

- **The words of a notice are those of a trade document.** The first text wrote "Notice, being made". The document of a fill, which this one is drawn as, reads "<name>: Being made" and "<name>: Could not be made", so a notice does too.
- **History has no column For.** The list of the reports and the table of the schedules have one; History has a filter of that name. The text of the Reports page is corrected; PE37 is not changed.
- **The tax lines of an Account have no page yet** (point 13), so a tax deal has its words and no link in this cut. The link is drawn by [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md).

### Found while writing

- **The form of the pricing settings of today sets both new fields back.** It sends seven fields, and a missing one takes its starting value, also in a `PUT` (fund-pricing-errors R4, §9). So a threshold that was written through the API is lost when a pending row is changed on the page of today, and a new row does not take it over. PE28 is the fix.
- **The page of a Transaction of today has a dead link.** The section Unit dealing always draws "Instruction", and a compensation has none (fund-pricing-errors §11, "Found while building"). It also takes the currency of the price from the first cash leg, and a `UnitIssue` of a compensation has no cash leg. PE29. A Transaction of the tax of a fund has the same dead link, and FT33 of [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) asks the same: the cut that lands first makes the link depend on the field.
- **A bank receipt of the firm's payment offers "Undo match" today**, which the server refuses with a 400 at `Status`. A line with a `PE-` reference that does not fit reads "Does not match the trade settlement" and "Return it to the broker". PE36.
- **The page of a dealing settlement of today speaks of redemptions** for a `Compensation` settlement that waits for cash, and shows an empty table of instructions. PE33.
- **A ComplianceOfficer cannot download a document of a Customer.** The download takes `reports.customer.read`, which the role does not hold (compliance-role R9), and the code answers 403. [adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md) says of the Unit Confirmation that the role "sees and downloads it", and the page of an instruction draws the link for the role. This file changes neither; point 10.
- **A unit price names no pricing error that is not material.** `pricingError` is of the error that has the day (R10), and a `NotMaterial` error frees its days. The page of such a day shows nothing; the list of the pricing errors keeps the record. [adviser-portal-fund-update.md](adviser-portal-fund-update.md) links the day of an error beside a return to its unit price, so for an error that is not material that link shows no error.
- **`unit.openPricingErrors` counts an error that waits for nobody**: one that is approved and waits for the run. Point 8.
- **A day priced from a stated value nearly always differs in a check.** The check values the books, and a person stated another figure because the books were wrong or incomplete on that day. The row says so.
- **History cannot say which pricing error a run of the report is of.** The snapshot holds an id, and no read gives a pricing error by its id without its fund. A row reads "A pricing error"; the PDF names the fund and the days.
- **The follow-up and a payment recorded outside the platform are taken on a Closed fund**, and the other writes are not. Read from the code; no fund is closed while an error is open (R45), so only the follow-up of a settled or not material error meets it.
- **The sentence under the withdrawable cash of an account says "from sales settles later"** for all unsettled cash. The money of a redemption already made that loose, and a compensation counts in the same figure. This file does not change it.

### Found while building

- **A price check is never read from the cache.** It carries no cache tag, and each page that shows one asks again when it opens, since the form says "a price check made now". A write on a pricing error reads the pages of the fund again and sends no second check.
- **A ComplianceOfficer reads "Notice: Made"** for a notice that is made. A TenantAdmin and an Adviser have the download there, and the role has no download (point 10), so without a word a made notice would look like none.
- **Two lines of the Dashboard open `/managed-funds`**: Unit prices held, and Pricing errors. When the call of the funds fails, both say "Not loaded".
- **After a 409 on a payment made outside the platform** the page says "Another person changed this line. The lines are shown as they are now." and reads the lines again.
- **The firm's payment is a `TransferIn`.** On its bank receipt the link to the Transaction reads "Firm's payment", as that of a fund charge reads "Fund charge".
- **The dead link "Instruction" is gone for every deal with no instruction**, also for one of the tax of a fund (FT33 of [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md)). Such a deal shows no sentence in its place until that cut writes one.
- **The sentence over the dealing settlements of a fund names the applications and the redemptions only.** A compensation is moved by a payment of its own too. The sentence is of [adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md), and this file does not change it.

---

## Still open

- A count that tells apart the pricing errors that wait for a person (point 8).
- A read of a pricing error by its id alone, or the fund and the days in the snapshot of the report, so that History can name the error.
- Whether a ComplianceOfficer reads the documents of a Customer: the notice here, and the Unit Confirmation (point 10).
- A link from the page of an error to the form of its report with the fund and the error chosen (point 11).
- A preview of a draft before it is saved (point 4).
- A reminder of a firm's payment that has not arrived, and a write-off of one that never does (fund-pricing-errors §11, "Still open").

---

## Changes to other docs

Made when this file was accepted (2026-12-29). When it landed, the notes of those docs that said "not landed" were changed.

| Doc | Change |
| --- | --- |
| [adviser-portal-page-structure.md](adviser-portal-page-structure.md) | Routes: the five routes of this file. PS1, PS37: a tab may name other paths it is current on; the pages of pricing errors and of the price check stand under the tab Unit prices. History row |
| [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) | The links and the column of the tab Unit prices; the section Pricing error of a unit price; the sentence on Overview and on the list; the nine fields of a row of pricing settings; the two kinds of line; the register line of a compensation; the Dashboard line. History row |
| [adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md) | "Words": the direction `Compensation`, the type `UnitCompensation`, the two source kinds, the words of the reconciliation item. The page of a dealing settlement: the compensation lines. The section Unit dealing of a Transaction with no instruction. History row |
| [adviser-portal-dashboard-work-first.md](adviser-portal-dashboard-work-first.md) | "Waiting for someone": the line Pricing errors, which is of no nav item; WF6, WF7, WF15. History row |
| [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) | "Counts": the open pricing errors are read from the call of the count of Funds and shown on no nav item. History row |
| [adviser-portal-reports.md](adviser-portal-reports.md) | Tenant-scoped reports: the form of the Pricing Error Report and its row in History (PE37). "Still open": one more shape of form. History row |
| [adviser-portal.md](adviser-portal.md) | Routes: the routes of this file. The page of a Transaction: the two sections. The bank receipts: the firm's payment for a pricing error |
| [README.md](README.md) | The row of this file |
| [features/fund-pricing-errors.md](../features/fund-pricing-errors.md) | §8, §9 and "Still open": the pages of the Adviser Portal are this file. History row |
| [features/fund-units.md](../features/fund-units.md), [features/fund-dealing.md](../features/fund-dealing.md), [features/fund-valuation.md](../features/fund-valuation.md) | §9: the fields of a pricing error on their pages are drawn by this file. History rows |
| [features/compliance-role.md](../features/compliance-role.md) | R23: the five routes of this file for the role. History row |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | §9.1: this file accepted |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

| Date | Change |
| --- | --- |
| 2026-12-29 | Written, for review. Fourteen points wait for confirmation |
| 2026-12-29 | Accepted. The fourteen points confirmed as recommended; "Changes to other docs" made. "Found at acceptance" added: the words of a notice, the filter For of History, and a tax deal with no link. Not landed |
| 2026-12-29 | Landed. "Found while building" added. No row changed |
| 2027-01-03 | PE28: an empty field and a value that is not a number are refused on the page |
