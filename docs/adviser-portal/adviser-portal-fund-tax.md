---
title: "Adviser Portal — Managed funds: the tax of each unit holder"
status: accepted
language: en
created: 2026-12-29
updated: 2027-01-02
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal.md
  - adviser-portal-dashboard.md
  - adviser-portal-managed-funds.md
  - adviser-portal-fund-dealing.md
  - adviser-portal-fund-charges.md
  - adviser-portal-fund-pricing-errors.md
  - adviser-portal-fund-income.md
  - adviser-portal-fund-tax-statements.md
  - adviser-portal-fund-limits.md
  - adviser-portal-page-structure.md
  - adviser-portal-nav-groups.md
  - adviser-portal-dashboard-work-first.md
  - adviser-portal-compliance-officer-accounts.md
  - adviser-portal-page-pass.md
  - ../customer-portal/customer-portal-fund-tax.md
  - ../backoffice/back-office-fund-tax.md
  - ../roadmaps/managed-fund-roadmap.md
  - ../features/fund-tax.md
  - ../features/fund-income.md
  - ../features/fund-tax-statements.md
  - ../features/fund-units.md
  - ../features/fund-valuation.md
  - ../features/managed-funds.md
  - ../features/interest-run.md
  - ../features/deposit-matching.md
  - ../features/bank-returns.md
  - ../features/transaction-source.md
  - ../features/compliance-role.md
  - ../features/rich-seed-fund-tax.md
  - ../glossary.md
---

# Adviser Portal — Managed funds: the tax of each unit holder

Portal cut for the tax that a managed fund works out for each unit holder. It is the third of the nine specs of §9.1 of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md), the pages that the order still owes, and it draws the item **MF9**. It consumes [features/fund-tax.md](../features/fund-tax.md), accepted and landed on 2026-12-28. Backend contracts live in that Feature Spec. This file owns the page scope, the field bindings, the words and the acceptance rows `FT` in the Adviser Portal.

It adds three tabs to the page of the tax of a fund: **Attribution**, with the attribution of each day and its lines; **Quarters**, with the page of one fund tax quarter, its lines, the release of a held quarter and the record of its payment; and **Unit holders**, the list of who is taxed at which rate. It adds the investor rate notice to the tab Tax details of a Customer, the tax lines of an Account to the account page, the count of the nav item Fund tax with its line on the Dashboard, and the words of the tax on the pages that exist: a Transaction, a fund valuation, the unit register and a bank receipt.

It needs **no server change**. Its calls are under `/managed-funds`, `/users`, `/accounts` and `/statement-lines`, which the BFF of this portal proxies today.

**Status is `accepted`** (2027-01-01), landed 2027-01-01. Its fifteen points were confirmed as recommended ("Points confirmed"). What building it found is in "Found while building". It is built after [adviser-portal-fund-income.md](adviser-portal-fund-income.md), which has landed and opens the nav item Fund tax, the page Fund tax that lists the funds, and the page of the tax of a fund with the tabs Overview and Income. [adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) is built after this file and adds to its pages.

Nothing on a page of this cut says that a fund is a portfolio investment entity, that a rate is the rate the law gives a person, that a figure is the tax the law asks of the fund, or that a payment is due or late (fund-tax §1, R30; roadmap P9). A page says what the platform worked out, from which figures, and what a person recorded.

Backend prerequisites (landed): the routes of fund-tax §8; `investorRate`, `investorRates` and `fundTaxRate` on the tax profile; `attributedThrough` and `openFundTaxQuarters` on the fund item and its list item; `fundTax` and `fundTaxPayment` on the transaction item; `fundTaxQuarterId`, `taxYear` and `quarter` on a line of a fund valuation; `fundTaxLineId` on a register line; `fundTaxQuarterId` on the statement line item (fund-tax R37, R42).

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- The tab **Attribution** of the page of the tax of a fund, third of its tabs: the attributions by the day, and the page of one day with its lines.
- The tab **Quarters**, fourth: the fund tax quarters, and the page of one quarter with its status, its totals, its payment and its lines.
- "Release" of a held quarter, and the form "Record the payment" of an applied one.
- The tab **Unit holders**, fifth: each Account that holds units, with the rate a quarter would use now and the mark of an IRD number that is not held after six weeks.
- On the tab Overview of the tax page: the day the fund is attributed through, and the quarters that are open. On the page Fund tax (`/fund-tax`): two columns.
- The count of the nav item **Fund tax**, and the line "Fund tax quarters" in the Dashboard panel "Waiting for someone".
- On the tab Tax details of a Customer: the investor rate, the form that records an investor rate notice, and the list of the notices.
- On the tab Holdings of an account: the section "Tax of managed funds", and under the tab a page of the tax lines of the Account.
- On the pages that exist: the tax on the page of a Transaction, the two lines of a fund valuation, the two reasons of a register line, and the bank receipt of a tax payment.
- A ComplianceOfficer reads the three tabs and their pages and sees no action.

**Out**

- The nav item Fund tax, the page Fund tax, the header and the notice of the tax page, the tabs Overview and Income, the tax settings and their form: [adviser-portal-fund-income.md](adviser-portal-fund-income.md).
- The IRD number of a Customer and of a fund, the return figures of a quarter, "Make exit notices" and the `documents` of a tax line, the tab Tax years, the Inland Revenue files, the reports of MF10, the tax summaries of an Account, and the fields `rateNotifiedInTaxYear`, `rateLastNotifiedOn` and `irdNumberStored` of the unit holders list with their three filters: [adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md).
- The last PIE day: [adviser-portal-fund-limits.md](adviser-portal-fund-limits.md). A deal of a pricing error of the kind `TaxCancellation` or `TaxIssue`: [adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md).
- What a Customer reads of their own rate and their own tax lines: [customer-portal-fund-tax.md](../customer-portal/customer-portal-fund-tax.md). The four counts of a valuation run: [back-office-fund-tax.md](../backoffice/back-office-fund-tax.md).
- The seed. The seed is [features/rich-seed-fund-tax.md](../features/rich-seed-fund-tax.md). The pages are proved with fixtures.
- A report. MF9 adds none to the catalog.
- A payment to Inland Revenue sent by the platform, and a correction of a stored tax line (fund-tax §2).
- A start of a valuation run from this portal, as on every page of a fund.
- An Adviser on any page under `/managed-funds` (fund-tax R1).

---

## Routes

Routes in **bold** are new. `/fund-tax` and `/managed-funds/:id/tax` are those of [adviser-portal-fund-income.md](adviser-portal-fund-income.md).

| Path | Who | Notes |
| --- | --- | --- |
| **`/managed-funds/:id/tax/attributions`** | TenantAdmin, ComplianceOfficer | Tab Attribution of the tax page |
| **`/managed-funds/:id/tax/attributions/:date`** | TenantAdmin, ComplianceOfficer | The attribution of one day, under the tab Attribution |
| **`/managed-funds/:id/tax/quarters`** | TenantAdmin, ComplianceOfficer | Tab Quarters |
| **`/managed-funds/:id/tax/quarters/:quarterId`** | TenantAdmin, ComplianceOfficer | One fund tax quarter, under the tab Quarters |
| **`/managed-funds/:id/tax/quarters/:quarterId/record-payment`** | TenantAdmin | The form "Record the payment" |
| **`/managed-funds/:id/tax/unit-holders`** | TenantAdmin, ComplianceOfficer | Tab Unit holders |
| **`/accounts/:id/fund-tax`** | as `/accounts/:id` | The tax lines of the Account, under the tab Holdings |
| `/fund-tax`, `/managed-funds/:id/tax` | as they are | Two columns; the day attributed through and the open quarters |
| `/customers/:id/tax` | as today: TenantAdmin, Adviser | The investor rate and its notices |
| `/accounts/:id/holdings` | as today | The section "Tax of managed funds" |
| `/transactions/:id`, `/managed-funds/:id/valuations/:date`, `/managed-funds/:id/register`, `/statement-lines`, `/statement-lines/:id`, `/dashboard` | as they are | "Pages that exist" |

- The three tabs and the pages under them show the header, the notice and the page tabs of the tax page, and the nav item Fund tax is current on them. The page of a day, the page of a quarter and the form stand under their tab (page structure PS8).
- `/accounts/:id/fund-tax` shows the header and the tabs of the account, with Holdings current. It is no tab (point 10).
- An Adviser who opens a route under `/managed-funds` sees `/forbidden`. Every new path is added to the paths a sign-in may return to.
- "May write" in this file means a TenantAdmin on the pages of a fund, and a TenantAdmin or the Adviser of the Customer on the tab Tax details.

---

## Calls

`F` stands for `/managed-funds/{id}`, `Q` for `F/tax-quarters/{quarterId}` and `C` for `/users/customers/{customerId}`.

| Call | When | Notes |
| --- | --- | --- |
| `GET F/attributions?from=&to=&taxYear=&complete=&page=&pageSize=20` | Tab Attribution | `complete=false` when "Incomplete days only" is ticked |
| `GET F/attributions/{date}` | The page of a day | |
| `GET F/attributions/{date}/lines?accountId=&page=&pageSize=20` | The page of a day | `accountId` from the address |
| `GET F/tax-quarters?status=&taxYear=&open=&page=&pageSize=20` | Tab Quarters | `open=true` when "Open quarters only" is ticked |
| `GET F/tax-quarters?open=true&pageSize=20` | Tab Overview, only when `openFundTaxQuarters` is above 0 | |
| `GET Q` | The page of a quarter; the form | |
| `GET Q/lines?accountId=&outcome=&basis=&page=&pageSize=20` | The page of a quarter | `accountId` from the address |
| `POST Q/release` | "Release" | `reason` and `rowVersion` |
| `GET F/tax-quarters?open=true&pageSize=100` | The form | The other quarters whose payment is `Due`, with `outstanding` and `rowVersion` |
| `POST F/tax-payments` | "Record the payment" | `statementLineId`, `quarters` with the `rowVersion` of each, and `differenceReason` when there is a difference |
| `GET /statement-lines?status=Unmatched&fundBankAccountId=&direction=&pageSize=100` | The form, once for each bank account of the fund in the currency of the quarter, active or not | `direction=Debit` for a payment to Inland Revenue, `Credit` for a refund. The bank accounts are those of `GET F` |
| `GET F/unit-holder-tax-details?basis=&irdNumberOverdue=&page=&pageSize=20` | Tab Unit holders | |
| `GET /managed-funds?enabledOnly=true&pageSize=100` | The shell and the Dashboard, for a TenantAdmin | The call of the count of Funds. No call is added |
| `GET C/tax-profile` | Tab Tax details | The call of today |
| `GET C/tax-profile/investor-rate-notices?page=&pageSize=20` | Tab Tax details | |
| `POST C/tax-profile/investor-rate-notices` | "Record a notice" | `ratePercent` and `notifiedOn` |
| `GET /accounts/{id}/fund-tax-lines?pageSize=1` | Tab Holdings of a Custodial account of a Customer | Its `totalCount` and its first line |
| `GET /accounts/{id}/fund-tax-lines?page=&pageSize=20` | The page of the tax lines of an Account | |

No call under `/managed-funds` and none to `/statement-lines` is sent for an Adviser. No call to `/statement-lines` and none under `C/tax-profile` is sent for a ComplianceOfficer: the role holds neither read ([compliance-role.md](../features/compliance-role.md) R9, R10).

---

## Dates, amounts and words

- Every date of the tax of a fund is a UTC date, as on every page of a fund. A time is shown as the portal shows any instant.
- Every amount of this cut is in NZD: the tax of a fund is worked out for a fund in NZD only (fund-income R5). A page of a fund prints the `currency` of the quarter where the read has it, and the `baseCurrency` of the fund elsewhere. The page of an Account prints the currency of the Account.
- An amount that is attributed is shown with the 8 decimals the server keeps: `taxableAmount`, `attributedAmount`, `unattributedAmount`, and the `amount`, the `imputationCredit` and the `foreignTaxCredit` of an attribution line. Every other amount is shown with 2 decimals: a tax, a credit of a tax line, a net tax, an amount for Inland Revenue, the two sums of credits of a day. An amount below 0 keeps its sign. A unit price and a number of units are shown as on the page of a fund ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md), "Dates, amounts and words").
- A rate is shown as the server sent it, with " %" after it, as the tab Tax details shows a rate today: "10.5 %".
- A quarter is named "Quarter <quarter> of tax year <taxYear>", with "<from> to <to>" beside or under it.
- The portal adds, rounds and works out nothing: each figure is a field of a read. The form of a payment is the one exception: it nets the amounts a person typed and shows the difference from the line, which the server works out again (fund-tax R46).
- The words are those of the glossary: **investor rate notice**, **fund attribution**, **attribution line**, **fund tax quarter**, **unit holder tax line** (a "tax line" for short), **exiting**, **tax payable**. A page says "investor rate", never "prescribed investor rate" and never "PIR": those are words for the rate the law gives, and the platform stores what a Customer notified (fund-tax R3).

| Value | Shown as |
| --- | --- |
| Status of a quarter: `Held`, `Ready`, `Applied` | "Held", "Ready to apply", "Applied" |
| A quarter or a day with `complete` `false` | "A day is not complete"; "Not complete" |
| Payment status `None` on an `Applied` quarter; on any other | "Nothing to pay"; empty |
| Payment status `Due` with a `taxPayable` above 0; below 0 | "To pay, not recorded"; "A refund, not recorded" |
| Payment status `Recorded` | "Recorded" |
| `direction`: `ToInlandRevenue`, `FromInlandRevenue` | "From the fund to Inland Revenue", "From Inland Revenue to the fund" |
| Basis of a rate: `Notified`, `NotNotified`, `NoIrdNumber`, `NonResident` | "the rate the customer notified", "no rate notified", "no IRD number held", "overseas resident" |
| Outcome `UnitsCancelled` | "Units cancelled for the tax" |
| Outcome `UnitsIssued` | "Units issued for a tax credit" |
| Outcome `NothingToAdjust` | "Nothing to cancel or to issue" |
| Outcome `ZeroRated` | "Rate of 0 %: no tax worked out" |
| Outcome `Exited` | "Left the fund: no tax for the quarter" |
| A line with `outcome` `null` | "Not applied yet" |
| Kind of holder: `Individual`, `Company`, `Trust`, `null` | "Individual", "Company", "Trust", "No due diligence record" |
| Tax residency: `NewZealand`, `Overseas` | "New Zealand", "Overseas", as today |
| Kind of a line of a fund valuation: `TaxPayable`, `TaxReceivable` | "Tax not yet paid to Inland Revenue", "Tax refund not yet received from Inland Revenue" |
| Reason of a register line: `Tax`, `TaxCredit` | "Tax of a quarter", "Tax credit of a quarter" |
| A `UnitCancellation` and a `UnitIssue` with `fundTax` | "Units cancelled for tax", "Units issued for a tax credit" |
| Source kind: `FundTax`, `FundTaxPayment` | "Tax of a managed fund", "Tax payment of a managed fund" |
| Statement line method `FundTaxPayment` | "Tax payment of a fund" |

A held quarter, a payment that is not recorded and an IRD number that is not held after six weeks have the tone of something that waits for a person ([adviser-portal-page-pass.md](adviser-portal-page-pass.md), "Tones"). A day that is not complete has the mark of an incomplete valuation. Everything else is plain text.

### The working of a tax line

One block, drawn wherever a tax line is opened: on the page of a quarter and on the page of the tax lines of an Account. It is drawn from the item of the list. No call is sent for it.

| Label | Value |
| --- | --- |
| Income attributed in the quarter | `attributedAmount`; under it "A loss" when it is below 0 |
| Rate | `ratePercent` %, with the words of `rateBasis` in brackets |
| Tax before credits | `tax` |
| Foreign tax credits | "Attributed <foreignTaxCredits>, brought forward <foreignTaxCreditsBroughtForward>, used <foreignTaxCreditsUsed>, carried forward <foreignTaxCreditsCarriedForward>, lost <foreignTaxCreditsForfeited>" |
| Imputation credits | "Attributed <imputationCredits>, used <imputationCreditsUsed>" |
| Net tax | `netTax`; under it "To take from the unit holder" above 0, "To give to the unit holder" below 0 |
| Outcome | The words of `outcome` |
| Rate applied | `appliedRatePercent` % |
| Unit price | `price`, with "Units held before: <heldBefore>" under it |
| Units | `units`, when above 0: "<units> cancelled" or "<units> issued" by the outcome |
| For Inland Revenue | `amount` |
| Applied | `appliedAt`, and the link "Transaction" when `transactionId` is not `null` |

- The six rows from Outcome on are shown once `outcome` is not `null`. Before that the block ends: "Not applied yet. The units and the outcome are decided when the quarter is applied, on what the account then holds."
- Under the rows: "Foreign tax credits are used up to the tax. What is left is carried to the later quarters of the tax year and is lost at its end. Imputation credits are used in full."
- `ZeroRated`: "At 0 % the fund works out no tax. The income and the credits of this line are not taxed by the fund."
- `Exited` with `units` above 0: "When the tax was applied the holding was worth no more than the tax before credits. All <units> units were cancelled, and their value, <amount>, is what the fund owes Inland Revenue for this line. No credit was used."
- `Exited` with `units` 0: "The account held no unit when the tax was applied. Nothing was cancelled, and the fund worked out no tax for the quarter. The income and the credits of this line are not taxed by the fund."
- With the basis `Notified`, for a TenantAdmin and an Adviser: the link "Notices of the customer", to `/customers/:customerId/tax`.

---

## The tab Attribution

`/managed-funds/:id/tax/attributions`. For a fund with no tax settings each of the three tabs of this cut shows "This fund has no tax settings." with the link "Overview", and sends no read of its own, by the rule of [adviser-portal-fund-income.md](adviser-portal-fund-income.md), "The tabs".

- A line: "Attributed through <attributedThrough>", or "No day is attributed yet."
- Under it: "The income of a day is shared among the accounts on the unit register by the units each held at the end of the day before. An attribution is stored once and is never changed."
- A table from the list call, newest day first: Day (a link to the page of the day), Tax year, Units on issue (`unitsOnIssue`), Taxable amount, Attributed (`attributedAmount`), Not attributed (`unattributedAmount`), Imputation credits, Foreign tax credits, Lines (`lineCount`), and "Not complete" where `complete` is `false`. Filters: From, To, Tax year, and "Incomplete days only". A pager. The filters and the page are in the address. With no row: "No day of this fund is attributed yet."; with a filter that finds nothing: "No day matches these filters."
- A 400 of a filter is shown at its field.
- With `accountId` in the address, the link of each day keeps it, and the tab says over the table: "Each day opens on the line of one account." with the link "All accounts", which drops it. The list itself is not filtered by it.

### The attribution of a day

`/managed-funds/:id/tax/attributions/:date`. A heading with the day and "Tax year <taxYear>". A grid: Units on issue at the end of the day before (`unitsOnIssue`); Taxable amount; Attributed; Not attributed; Imputation credits; Foreign tax credits; Lines; Stored (`attributedAt`). The link "The fund income of this day" opens the income of `fundIncomeDate` on the tab Income. The links "Day before" and "Day after" open the neighbouring days; the first is not shown on the day of `multiRatePieFrom`, and the second not on the day of `attributedThrough`.

- When `complete` is `false`: "This day is not complete: the fund income of the day leaves out what the platform could not work out. The attribution shares the figures as they are stored. A quarter with such a day is held until a person releases it."
- When `unitsOnIssue` is 0: "No unit was on issue at the end of the day before, so the day has no line and the whole amount is not attributed."
- When `unattributedAmount` is not 0: "Not attributed: <unattributedAmount>. It is what the rounding of the shares left, or the amount of a day with no unit on issue. The platform works out no tax on it."
- **Lines.** A table from the lines call, in the order of the read: Customer (a link), Account (a link), Units, Amount, Imputation credit, Foreign tax credit. A pager. Under it: "A share is the figure of the day, times the units of the account, divided by the units on issue, to 8 decimals."
- With `accountId` in the address the table shows the line of that Account, and over it "Only one account" with the link "All lines". With no line for it: "This account has no line on this day: it held no unit at the end of the day before."
- A day with no attribution (404), and a `:date` that is not a date (400), show "This day is not attributed." and the link to the tab.

---

## The tab Quarters

`/managed-funds/:id/tax/quarters`. Over the table: "The tax of a quarter is worked out when every day of it is attributed. The valuation run applies it when it next deals a pricing day of the fund, at the unit price of that day."

- A table from the list call, the latest quarter first: Quarter (a link to the page of the quarter, with its days under it), Status (with "A day is not complete" where `complete` is `false`), Lines (`lineCount`), Attributed (`attributedAmount`), For Inland Revenue (`taxPayable`, with its sign; empty while `null`), Applied on (`appliedDay`), Payment (the words of the payment status), One month after (`paymentDueOn`), Two months after (`adjustmentDueOn`).
- Filters: Status (one of the three), Tax year, and "Open quarters only", off to start. A pager. The filters and the page are in the address. A 400 of a filter is shown at its field.
- With no row: "No quarter of this fund is worked out yet." For a fund with no unit, in its place: "A fund with no unit has no tax quarter." With a filter that finds nothing: "No quarter matches these filters."
- Under the table: "The platform works out the two days from the last day of the quarter: the last day of the month after it, and of the second month after it. It sends no reminder and stops nothing on either day."

### The page of a quarter

`/managed-funds/:id/tax/quarters/:quarterId`. A heading with the name of the quarter, its days and its status. Then, by the status:

- **`Held`**, in the tone of something that waits: "This quarter is held. <n> day(s) of it are not complete, so its lines are worked out from figures that leave something out. Nothing is applied until a person releases it." with each day of `incompleteDays` as a link to the attribution of that day.
- **`Ready`**: "This quarter is ready. The valuation run applies it when it next deals a pricing day of the fund; it runs every day at 13:00 UTC."
- **`Applied`**: "Applied on the pricing day <appliedDay>, at the unit price <price>. <appliedAt>."
- When `release` is not `null`, on every status: "Released by <release.by.name>, <release.at>: <release.reason>". A quarter that was released still names its `incompleteDays`.

**Worked out.** A grid: Lines (`lineCount`); Income attributed (`attributedAmount`); Tax before credits (`totals.tax`); Foreign tax credits used (`totals.foreignTaxCreditsUsed`); Imputation credits used (`totals.imputationCreditsUsed`); Worked out (`workedOutAt`). Under it: "These three sums are over every line as it was worked out, also a line of a unit holder who then left. What the fund owes is the sum of the amounts of the lines, below."

**Applied**, for an `Applied` quarter. A grid of the lines by outcome, each with the words of its outcome: `totals.unitsCancelledLines`, `totals.unitsIssuedLines`, `totals.nothingToAdjust`, `totals.zeroRated`, `totals.exited`; then Units cancelled (`totals.unitsCancelled`), Units issued (`totals.unitsIssued`) and For Inland Revenue (`taxPayable`). A count is a link that sets the filter Outcome of the lines.

**Payment.**

| State | Shown |
| --- | --- |
| Not `Applied` | "What the fund owes is known when the quarter is applied." |
| `payment.status` `None` | "Nothing to pay: the amounts of the lines add up to 0." |
| `Due`, `ToInlandRevenue` | In the tone of something that waits: "The fund owes Inland Revenue <payment.outstanding> <currency>. Your firm pays it from the fund's bank account, outside the platform. When the bank's line has arrived, record it here." Under it: "Until then the amount is a liability in the fund's net asset value, and that much of the fund's cash is reserved." |
| `Due`, `FromInlandRevenue` | In the same tone: "Inland Revenue owes the fund <payment.outstanding> <currency>. When the refund has arrived on the fund's bank account, record the bank's line here." Under it: "Until then the amount is an asset in the fund's net asset value." |
| `Recorded` | "<payment.amount> <currency>, <the words of the direction>. Nothing is left to record since <payment.recordedAt>." |

Under the state, for `Due` and for `Recorded`, each of `payment.records`, the oldest first: "<amount> <currency> recorded by <recordedBy.name>, <recordedAt>." with the links "Bank receipt" (`/statement-lines/:statementLineId`, for a TenantAdmin) and "Transaction" (`/transactions/:transactionId`). With a `difference` that is not 0: "The bank's line was <lineAmount> <currency>, a difference of <size of difference> <currency>: <differenceReason>". With a `quarterCount` above 1: "The same payment settled <quarterCount> quarters." With `Due` and a record: "<payment.amount> <currency> was the tax of the quarter." stands over them.

Under the state, for an `Applied` quarter with a payment that is not `None`: "One month after the quarter: <paymentDueOn>. Two months after the quarter: <adjustmentDueOn>." with the sentence of the tab about the two days. A day that has passed has no tone and no mark (point 5).

**Lines.** A table from the lines call, in the order of the read: Customer (a link), Account (a link), Attributed, Rate (with the words of the basis under it), Tax, Net tax, Outcome (with the units under it), For Inland Revenue (`amount`), and "Working", which opens the working of the line under its row. Filters: Outcome (the five) and Basis (the four). A pager. With `accountId` in the address the table shows the line of that Account with its working open, and over it "Only one account" with the link "All lines"; this is the address of one tax line. Each working has, for the roles of this page, the link "Days of this quarter", to the tab Attribution with `from`, `to` and `accountId` set. With no line: "No account was attributed income in this quarter."

**The actions**, for a TenantAdmin, each shown only when `allowed` names it:

| Action | Shown when | What it does |
| --- | --- | --- |
| "Release" | `Release` | A dialog: a reason (required, at most 500 characters). It names the days of `incompleteDays` once more and says: "The quarter is applied as it was worked out, when the valuation run next deals a pricing day of the fund. Units are cancelled and issued on figures that leave something out. The platform states no amount for what is missing. A release cannot be taken back." Sends `POST Q/release` |
| "Record the payment" | `RecordPayment` | Opens the form |

`allowed` may also name `MakeExitNotices`; this cut draws nothing for it. After a 204 of the release the page reads the quarter and the fund again and shows the sentence of a `Ready` quarter. A 400 is shown in the dialog (`This quarter is not held.`). After a 409 the page reads the quarter again and says that another person changed it. A quarter that is unknown (404) shows "This quarter was not found." and the link to the tab.

An applied quarter also has its return figures with the periodic return file, and a line of a unit holder who left its exit notice ([adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) TS15 to TS21; accepted and landed 2027-01-01).

### Record the payment

`/managed-funds/:id/tax/quarters/:quarterId/record-payment`. A quarter whose `allowed` does not name `RecordPayment` goes back to its page.

- Over the form: "Quarter <…>: <payment.outstanding> <currency> to record, <the words of the direction>."
- **What is settled.** A table of the quarters whose payment is `Due`, this one first and ticked: a tick, the quarter, Outstanding with the words of its direction, and Settle, an amount that starts as what is outstanding. Another quarter is ticked when one payment of the firm was for both, or when Inland Revenue took a refund off a tax. With only this quarter due, the table has its one row and no tick; with others, the sentence under it reads "Tick another quarter when the same payment was for it too, or when Inland Revenue took a refund off a tax."
- **The lines.** One table from the calls of "Calls": Value date, Amount, Reference, Other party (`payerName`), Bank account (the account number of the fund bank account), and a radio. When the amounts net to a payment to Inland Revenue the table lists the `Unmatched` debit lines with the reason `UnknownPayment`; when they net to a refund, the `Unmatched` credit lines of the kind `Transfer` whose `relatedLineId` is `null`. Each has the radio. A line whose `amount` is the net comes first and reads "The same amount". When a line is chosen that is more than 1.00 below what is outstanding, and no other quarter is ticked, Settle becomes the amount of the line, unless a person typed an amount there: the rest of the quarter waits for another line.
- With no line to list: "No unmatched line that can be this payment is on a bank account of this fund. A line arrives with the statement of the bank." (for a refund "that can be this refund") with the link "Bank receipts".
- **The difference.** With a line chosen and amounts that do not net to it: "The line is <amount> <currency> and these amounts net to <net> <currency>, a difference of <difference> <currency>. It changes the fund's net asset value on the day it is booked." and the field "Reason for the difference" (required, at most 200 characters), with "For example interest, a penalty, or the rounding of a return. A payment settles at most 1.00 <currency> more than its line." under it. With none, neither is shown.
- When a call gave 100 lines: "Only the first 100 unmatched lines of each bank account are shown."
- Over the button, with a line chosen: "A transfer of <amount of the line> <currency> is posted on the fund's account and the line is matched to the quarters it settles. What is settled is no longer owed in the fund's net asset value from the day it is booked. This is not undone here: a wrong record is corrected by an adjustment, which takes two people."
- "Record" sends `POST F/tax-payments` with the `id` of the line, each ticked quarter with its amount and its `rowVersion`, and the reason when there is a difference, and opens the page of the quarter. An amount that is no number above 0 is shown at its field and nothing is sent. A 400 at `StatementLineId` is shown at the table of the lines, one at `Quarters` at the table of the quarters, one at `DifferenceReason` at its field, and one under the empty key over the button (`This quarter has no payment to record.`, `The fund has no open account in NZD.`). A 404 says "The line was not found." and reads the lines again. After a 409 the form reads the quarters again and says that another person changed one.

---

## The tab Unit holders

`/managed-funds/:id/tax/unit-holders`. Over the table: "The rate shown is what a quarter that ended today would use. A quarter that is worked out keeps the rate it was worked out with."

- A table from the list call, in the order of the read: Customer (a link), Account (a link), Kind of holder, Units, Tax residency, IRD number, Unit holder since (`becameUnitHolderOn`), Rate notified (`investorRate`: "<ratePercent> % on <notifiedOn>", or "None"), Rate of a quarter (`fundTaxRate.ratePercent` %, with the words of its basis under it). A pager.
- The cell IRD number: "Held" when `irdNumberHeld` is `true`. Else, when `irdNumberOverdue` is `true`, in the tone of something that waits: "Not held. Six weeks ended on <irdNumberDueBy>." Else, for the tax residency `NewZealand`: "Not held. Six weeks end on <irdNumberDueBy>." Else: "Not held".
- Filters: Basis of the rate (one of the four) and "Only where six weeks have ended" (`irdNumberOverdue=true`). The filters and the page are in the address. A 400 of a filter is shown at its field.
- For a TenantAdmin, each row has the link "Tax details", to `/customers/:customerId/tax`, where a notice is recorded. A ComplianceOfficer has no such link: the role has no tab Tax details.
- With no row: "Nobody holds a unit of this fund."; for a fund with no unit, in its place: "This fund has no unit, so nobody holds one."; with a filter that finds nothing: "No unit holder matches these filters."
- Under the table: "An account is a unit holder by itself: a customer with two accounts in the fund has two rows. The platform marks a unit holder in New Zealand whose IRD number is not held 42 days after the day they last became one. It closes no holding and refuses no application."

[adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) adds two columns, Rate notified this tax year and IRD number stored, and three filters (TS24; accepted and landed 2027-01-01).

---

## The tax page, the page Fund tax and the count

- **Overview of the tax page** ([adviser-portal-fund-income.md](adviser-portal-fund-income.md)). The grid gains "Attributed through": `attributedThrough`, or "Not yet". A section **Open quarters**, only when `openFundTaxQuarters` is above 0, from the one call of "Calls", each quarter as one sentence that links to its page: for `Held`, in the tone of something that waits, "<quarter> is held: a person releases it."; for `Ready`, "<quarter> is ready: the next valuation run applies it."; for `Applied` with a `taxPayable` above 0, in that tone, "<quarter>: <outstanding> <currency> to pay to Inland Revenue is not recorded as paid."; and below 0, "<quarter>: a refund from Inland Revenue is not recorded as received."
- **The page Fund tax** (`/fund-tax`). Two columns, after those it has: Attributed through (`attributedThrough`, or "Not yet"), and Open quarters (`openFundTaxQuarters`, a link to the tab Quarters with "Open quarters only" set; in the tone of something that waits when above 0). Both are empty for a fund with no tax settings, as "Income worked out through" is.
- **Overview of the page of a fund.** The row of the tax in the section "Tax, fund update and limits" gains, only when `openFundTaxQuarters` is above 0: "<openFundTaxQuarters> quarter(s) open".
- **The count of the nav item Fund tax**, for a TenantAdmin: the sum of `openFundTaxQuarters` over the funds of `GET /managed-funds?enabledOnly=true&pageSize=100`, the call the shell sends for the count of Funds. It follows the rules of a nav count ([adviser-portal-nav-groups.md](adviser-portal-nav-groups.md), "Counts"): beside the label, only when above 0, and in the sum of the folded group Managed funds. A ComplianceOfficer has no count: the role releases nothing and records nothing. `openFundTaxQuarters` counts the quarters that are not `Applied`, and those whose payment is `Due` (fund-tax R30).
- **The Dashboard panel "Waiting for someone"** ([adviser-portal-dashboard-work-first.md](adviser-portal-dashboard-work-first.md)) gains a line for the same count, after "Unit prices held" and, where its cut has landed, "Pricing errors" ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md)): "Fund tax quarters", with the words "open", which opens `/fund-tax`. As the line of a held price, it is left out while its count is 0, and reads "Not loaded" when the call failed.

---

## The investor rate of a Customer

The tab Tax details of the customer page (`/customers/:id/tax`; [adviser-portal-dashboard.md](adviser-portal-dashboard.md) D58), for a TenantAdmin and for an Adviser on a Customer of their own. Under the section of today, a section **Investor rate for managed funds**. The three fields of today, their form and their `rowVersion` do not change: a notice moves no `rowVersion` (fund-tax R4).

- A line: "Rate for the income of a managed fund: <fundTaxRate.ratePercent> % (<the words of fundTaxRate.basis>)".
- A line: "Last notified: <investorRate.ratePercent> % on <investorRate.notifiedOn>", or "No rate has been notified."
- Under them: "This is the rate a managed fund of your firm uses for the tax of a quarter. It is not the RWT rate above, which is for interest and dividends paid to the customer. The platform checks no rate against the customer's income."
- **"Record a notice"** opens a form in the section, as "Edit" opens the form of the tax details. Fields: Rate, a select of `investorRates`, lowest first, each as "<rate> %"; Notified on, a date, today (UTC) to start, with "The day the customer told your firm." under it. Over the button: "A notice is kept as it is recorded. It cannot be changed or removed: to correct one, record another. The rate holds for the whole quarter in which the customer notified it. A quarter that is already worked out does not change." "Save" sends the POST. After a 201 the section reads the profile and the notices again. A 400 at `RatePercent` or `NotifiedOn` is shown at its field.
- In the place of the button, from the profile on the page: for the tax residency `Overseas`, "A rate is notified by a customer in New Zealand. A quarter uses 28 % for an overseas customer."; else, with `irdNumberHeld` `false`, "A rate can be notified only when the IRD number is held." The server still decides.
- **Notices.** A table from the list call, in the order of the read: Notified on, Rate, Recorded by (`recordedBy.name`), Recorded (`recordedAt`). A pager. Over it: "The first row is the one that counts today." With none: "No rate has been notified."
- A ComplianceOfficer has no tab Tax details and reads no notice here: the routes of the tax profile answer 403 to the role. The role reads the rate of each unit holder on the tab Unit holders.

[adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) changes the item "IRD number" of the same tab and adds the section "Managed funds in a tax year" under this one (TS25 to TS30; accepted and landed 2027-01-01).

---

## The tax lines of an Account

What an Adviser reads of the tax of a fund, and a TenantAdmin and a ComplianceOfficer of one Account: the lines of quarters that are `Applied`, and nothing of another unit holder (fund-tax R41).

- **Tab Holdings** of a Custodial account of a Customer. A section **Tax of managed funds**, under the table of holdings, only when the `totalCount` of its one call is above 0: "Latest: <the name of the quarter> of <managedFundName>: <the words of the outcome>." with the link "Tax of managed funds (<totalCount>)" to the page below. An External account and a fund account send no such call and show no section.
- **`/accounts/:id/fund-tax`**, under the tab Holdings. A heading "Tax of managed funds", and under it: "For each quarter in which this account was attributed income of a managed fund, the fund worked out tax at the investor rate of the customer. It took the tax by cancelling units, or gave a credit by issuing units. A quarter is listed once it is applied."
- A table from the list call, the latest quarter first: Quarter (with its days under it), Fund (`managedFundName` and `symbol`), Attributed, Rate (with the words of the basis under it), Tax, Net tax, Outcome (with the units under it), and "Working", which opens the working of the line. A pager. With none: "No managed fund has worked out tax for this account."
- For a TenantAdmin and a ComplianceOfficer the name of the fund is a link to the tab Quarters of that fund with the tax year of the line set. For an Adviser it is text.
- Under the table: "The rate is the one the fund used when the quarter was worked out. A notice recorded later does not change it."
- An account that is no Custodial account of a Customer, opened by address, shows "This page is for the account of a customer." and sends no read.

[adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) adds the tax summaries of the account above this table, and the exit notice of a line (TS31, TS32; accepted and landed 2027-01-01).

---

## Pages that exist

- **The page of a Transaction** ([adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md) UD24). For a Transaction with `fundTax`: a section **Fund tax**: Fund (a link for a TenantAdmin and a ComplianceOfficer; text for an Adviser), Quarter ("<from> to <to>, tax year <taxYear>"), Outcome (its words), and the links "Tax of this account" (`/accounts/:accountId/fund-tax`) and, for a TenantAdmin and a ComplianceOfficer, "Tax quarter" (the page of the quarter with the `accountId` of the leg). Its section Unit dealing shows the fund, the pricing day, the price and the units; it has no link "Instruction" and no Unit confirmation, because `dealingInstructionId` is `null`, and its sentence reads "Booked when the tax was applied, not on its pricing day." "Reverse" is not shown, as on every issue and cancellation of units.
- For a Transaction with `fundTaxPayment`: a section **Fund tax payment**: each of its `quarters` as the link "Quarter <quarter> of tax year <taxYear>" with its amount when there are several, the sentence of the difference with its reason when there is one, and "The tax of a quarter that the fund paid to Inland Revenue, recorded from a line of the fund's bank account." (for a `TransferIn`: "A refund of the tax of a quarter from Inland Revenue, recorded from a line of the fund's bank account."). The bank's details show as on a payout or a deposit today. "Reverse" is not shown: "A recorded tax payment is corrected by an adjustment."
- **Every list and page that shows a type or a source** shows the words of "Words" for the two Transactions of the tax and for the two source kinds. A memo is shown as the server sent it.
- **A fund valuation of a day** ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) FU13). A line `TaxPayable` or `TaxReceivable` shows its words, and under them the name of its quarter as a link to the page of the quarter. Neither names an account.
- **The unit register, Lines.** A line with the reason `Tax` or `TaxCredit` shows its words. It has the link "Transaction" and no link "Instruction". The page of the Transaction leads to the quarter.
- **A bank receipt** with `fundTaxQuarterIds` shows the method "Tax payment of a fund", the link "Tax quarter" to each quarter under the `managedFundId` of the line (with several, "Tax quarter (1 of 2)"), and accepts no action: no "Undo match" on the credit line of a refund. An `Unmatched` debit line of a fund bank account with the reason `UnknownPayment` shows: "If this is the fund's payment to Inland Revenue, record it on the tax quarter it pays." with the link "Tax quarters of <managedFundName>", to the tab Quarters with "Open quarters only" set.
- **A fund account.** The figure Reserved of its Overview is `reservedCash`, which counts the tax of an applied quarter until its payment is recorded (fund-tax R28). The figure is shown as today. The page of the quarter says why.
- **"Value and return" of an account.** Units cancelled for tax are a flow with the effect `WithholdingTax`, which gives no flow mark, as tax withheld from interest gives none. Nothing changes.
- **A bank reconciliation.** Nothing changes: the entry of a tax payment makes no item, and no item kind is added (fund-tax R35).

---

## Acceptance (FT)

| ID | Behaviour |
| --- | --- |
| FT1 | The tax page has the tabs Attribution, Quarters and Unit holders, third to fifth, for a TenantAdmin and a ComplianceOfficer. On their routes and on the pages under them the header of the tax page is shown and the nav item Fund tax is current. An Adviser sees `/forbidden`, and no call under `/managed-funds` is sent for an Adviser. |
| FT2 | The tab Attribution shows the day attributed through, its sentence, and the table with the columns as written, an attributed amount with 8 decimals, the mark of a day that is not complete, the four filters in the address and the pager. For a fund with no tax settings each of the three tabs shows the sentence of such a fund and sends no read. |
| FT3 | The page of a day shows the grid, the link to the fund income of the day, "Day before" and "Day after", and each of the three sentences only when its condition holds. |
| FT4 | The lines of a day show the columns as written with 8 decimals. With `accountId` in the address the call carries it, the table shows that line, and "All lines" drops it. A day with no attribution shows its sentence. |
| FT5 | With `accountId` in the address of the tab Attribution, the link of each day keeps it, and "All accounts" drops it. |
| FT6 | The tab Quarters shows the table with the columns as written, the status and the payment in words, `taxPayable` with its sign, the three filters in the address and the pager. A fund with no unit and a fund with no quarter each show their sentence. |
| FT7 | The page of a quarter shows the heading and the sentence of its status: for `Held` the days of `incompleteDays` as links, for `Ready` the sentence of the run, for `Applied` the day, the price and the time. A release is shown with its person, its time and its reason on every status. |
| FT8 | The grid "Worked out" shows the three sums of `totals` with its sentence. The grid "Applied" is shown only for an `Applied` quarter, with the five counts, the two numbers of units and `taxPayable`. A count sets the filter Outcome. |
| FT9 | The section Payment shows the state of the table of "The page of a quarter" for each of: not applied, `None`, `Due` to Inland Revenue, `Due` from Inland Revenue, `Recorded`. Each record names its amount and the person and links to the Transaction, and for a TenantAdmin to the bank receipt; one with a difference says it with its reason, and one that settled several quarters says how many. A quarter that is settled in part shows what is outstanding, its tax and its records. |
| FT10 | The two days are shown as "One month after the quarter" and "Two months after the quarter" with their sentence. A day that has passed has no tone and no mark. |
| FT11 | The lines of a quarter show the columns as written, the filters Outcome and Basis, and the pager. "Working" opens the working of a line and sends no call. |
| FT12 | The working of a line shows every row of "The working of a tax line" from the item, the six applied rows only when `outcome` is not `null`, and the sentence of `ZeroRated` and of each of the two cases of `Exited`. |
| FT13 | With `accountId` in the address of a quarter the lines call carries it, the one line is shown with its working open, and "All lines" drops it. "Days of this quarter" opens the tab Attribution with `from`, `to` and `accountId`. |
| FT14 | "Release" is shown to a TenantAdmin only when `allowed` names `Release`. Its dialog needs a reason, names the incomplete days, shows its sentences, and sends `reason` and `rowVersion`. A 400 is shown in the dialog; after a 409 the page reads the quarter again. |
| FT15 | After a release the page shows the quarter as `Ready` with the release and the sentence of the run. |
| FT16 | "Record the payment" is shown to a TenantAdmin only when `allowed` names `RecordPayment`. The form of a quarter whose `allowed` does not name it goes back to the page of the quarter. |
| FT17 | The form sends one statement line call for each bank account of the fund in the currency of the quarter, active or not, with `direction=Debit` when the amounts net to a payment and `Credit` when they net to a refund. It lists the debit lines with the reason `UnknownPayment`, or the credit lines of the kind `Transfer` with no `relatedLineId`, and no other. |
| FT18 | Every line can be chosen, and one of the net amount comes first and says so. Choosing a line that is more than 1.00 below what is outstanding of the one ticked quarter sets Settle to the amount of the line. With none to list the form shows its sentence and no "Record". Other quarters whose payment is `Due` can be ticked, each with its amount. |
| FT19 | "Record" sends `statementLineId`, the ticked `quarters` with `amount` and `rowVersion`, and `differenceReason` only with a difference, and opens the page of the quarter. The field of the reason is shown only when the line is not the net of the amounts, and is required then. A 400 at `StatementLineId`, `Quarters` or `DifferenceReason` is shown at its place, one under the empty key over the button, and a 409 reads the quarters again. |
| FT20 | The tab Unit holders shows the columns as written, the four forms of the cell IRD number, the two filters in the address, the pager and its sentences. The fields `rateNotifiedInTaxYear`, `rateLastNotifiedOn` and `irdNumberStored` are not drawn by this cut. |
| FT21 | A row of the tab Unit holders has the link "Tax details" for a TenantAdmin and not for a ComplianceOfficer. |
| FT22 | Overview of the tax page shows "Attributed through", and the section "Open quarters" only when `openFundTaxQuarters` is above 0, with the sentence of each of the four cases. With a count of 0 the call of the section is not sent. |
| FT23 | The page Fund tax shows the columns Attributed through and Open quarters, from its one call; the second links to the tab Quarters with "Open quarters only" set. |
| FT24 | The nav item Fund tax has a count for a TenantAdmin: the sum of `openFundTaxQuarters` of the funds of the one list call. The shell sends that call once, whatever the number of counts that are read from it. A ComplianceOfficer has no count. A folded group Managed funds adds it to its sum. |
| FT25 | The Dashboard panel "Waiting for someone" has the line "Fund tax quarters" with the same count, after "Unit prices held" and after "Pricing errors" where that line is shown, which opens `/fund-tax`. With a count of 0 the line is not shown. |
| FT26 | The tab Tax details shows the section "Investor rate for managed funds" to a TenantAdmin and an Adviser, with the rate of a quarter and its basis in words, the last notice or "No rate has been notified.", and its sentence. The section of today and its form are as they were. |
| FT27 | "Record a notice" offers the rates of `investorRates`, lowest first, and no other, starts with today (UTC), shows its sentences, and sends `ratePercent` and `notifiedOn` and no `rowVersion`. A 400 is shown at its field. After a 201 the profile and the notices are read again. |
| FT28 | For a profile with the tax residency `Overseas`, and for one with `irdNumberHeld` `false`, the sentence stands in the place of "Record a notice". |
| FT29 | The table of the notices shows the four columns in the order of the read, with a pager, and no action on a row. |
| FT30 | The tab Holdings of a Custodial account of a Customer sends the one call and shows the section "Tax of managed funds" only when `totalCount` is above 0. An External account and a fund account send no such call. |
| FT31 | `/accounts/:id/fund-tax` shows the header and the tabs of the account with Holdings current, its sentence, the table with the columns as written and the working of a line. The name of the fund is a link for a TenantAdmin and a ComplianceOfficer and text for an Adviser. |
| FT32 | A ComplianceOfficer opens the three tabs, the page of a day and of a quarter, and the tax lines of an Account, and sees no "Release", no "Record the payment", no link "Bank receipt" and no link "Tax details". The form of the payment shows `/forbidden` to the role. No call to `/statement-lines` and none under a tax profile is sent for the role. |
| FT33 | The page of a Transaction with `fundTax` shows the section Fund tax, the section Unit dealing with no link "Instruction", no Unit confirmation and the sentence of the tax, and no "Reverse". No link to `/dealing-instructions/null` exists. |
| FT34 | The page of a Transaction with `fundTaxPayment` shows the section Fund tax payment with the sentence of its type, a link to each quarter it settled, the difference with its reason when there is one, and no "Reverse". |
| FT35 | The words of the two Transactions of the tax and of the two source kinds are those of "Words" on every list and page that shows a type or a source. |
| FT36 | On the page of a fund valuation a line `TaxPayable` and a line `TaxReceivable` show their words, the name of the quarter as a link, and no account. |
| FT37 | A register line with the reason `Tax` or `TaxCredit` shows its words, the link "Transaction" and no link "Instruction". |
| FT38 | A bank receipt with `fundTaxQuarterIds` shows the method in its words, links to each quarter, and has no "Undo match". An unmatched debit line of a fund bank account with the reason `UnknownPayment` shows its sentence and its link. |
| FT39 | No page of this cut works out a figure: every figure shown is a field of a read. The one exception is the form "Record the payment", which nets the amounts that a person chose and sets them against the line; its sums stand in one source, and the server works out both again. No page holds the words "prescribed", "PIR", "payment due" or "overdue", or "late" as a word of its own, and none says that a rate or a tax is right. The names of Inland Revenue's layout are the one exception for "PIR": in the column Element of the return figures and of a tax year ([adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md), point 5; accepted and landed 2027-01-01). |

---

## Tests

The portal tests of `src/AdviserPortal` are the executable form of the rows. The folder of the feature is `features/fundTax`, which [adviser-portal-fund-income.md](adviser-portal-fund-income.md) opens.

| Rows | Where |
| --- | --- |
| FT1 | `features/fundTax/FundTaxPage.test.tsx`, `app/router.test.tsx`, `features/session/session.test.ts` |
| FT2–FT5 | `features/fundTax/FundAttributionsTab.test.tsx`, `FundAttributionPage.test.tsx` |
| FT6–FT13 | `features/fundTax/FundTaxQuartersTab.test.tsx`, `FundTaxQuarterPage.test.tsx`, `FundTaxLineWorking.test.tsx` |
| FT14, FT15 | `features/fundTax/FundTaxQuarterRelease.test.tsx` |
| FT16–FT19 | `features/fundTax/RecordFundTaxPaymentPage.test.tsx` |
| FT20, FT21 | `features/fundTax/UnitHolderTaxTab.test.tsx` |
| FT22, FT23 | `features/fundTax/FundTaxOverviewTab.test.tsx`, `FundTaxListPage.test.tsx` |
| FT24, FT25 | `layouts/ShellLayout.test.tsx`, `features/dashboard/DashboardPage.test.tsx` |
| FT26–FT29 | `features/interest/InvestorRateSection.test.tsx`; the tab in `features/customers/CustomerDetailPage.test.tsx` |
| FT30, FT31 | `features/accounts/AccountFundTax.test.tsx`, `HoldingsTab.test.tsx` |
| FT32 | `app/complianceOfficer.test.tsx`, and the tests of the pages named |
| FT33–FT35 | `features/transactions/TransactionDetailPage.test.tsx`, `TransactionsListPage.test.tsx`, `transactionLabels.test.ts` |
| FT36, FT37 | `features/managedFunds/FundValuationPage.test.tsx`, `UnitRegisterTab.test.tsx` |
| FT38 | `features/statementLines/StatementLines.test.tsx`, `statementLineLabels.test.ts` |
| FT39 | `features/fundTax/fundTaxWords.test.ts`, which reads the sources of the feature |

The cut touches code that features share (`src/layouts`, `src/app`), so `npm test` runs before each commit of those parts. What the server decides is not proved here: a share, a rate, a tax, an outcome, what `allowed` names, which line can pay a quarter.

The pages are looked at in a browser before the cut lands, at 1280, 800 and 390 pixels, in both themes, with the calls answered from fixtures: a quarter of each status, a payment of each state, a line of each outcome and of each basis, and a day that is not complete.

---

## Points confirmed

All fifteen were confirmed as recommended on 2027-01-01, with the acceptance. Each point states the recommendation, which the sections above are written by, and the alternative.

1. **A page per day and a page per quarter, each under its tab.** Recommended: a held quarter is linked from Overview and from the Dashboard, a day from a held quarter, and each is what a person checks by hand. Alternative: a row that opens in place, which has no address.
2. **A tax line has no page. Its working opens under its row, and its address is the page of the quarter with `accountId`.** Recommended: the server has no read of one line, and the item of the list carries every figure. Alternative: a page of a line, which needs a read that does not exist.
3. **The days of one account are reached through the address.** Recommended: "Days of this quarter" on a tax line opens the tab Attribution with `from`, `to` and `accountId`, and each day then opens on that account's line, so that an attributed amount can be added up by hand. Alternative: no such link, and a person looks the account up on each day.
4. **"Release" is a dialog with a reason, by one TenantAdmin**, as the server has it (fund-tax R18). Recommended: the dialog names the incomplete days and says that units are cancelled on figures that leave something out. Alternative: a second person, which is a server change.
5. **The two days are named by what they are, and a day that has passed gets no mark.** Recommended: "One month after the quarter" and "Two months after the quarter". The platform claims nothing of them (fund-tax R30), and a red mark would say that the firm is late. Alternative: "Payment due" with a mark once the day has passed.
6. **"Record the payment" is a page that lists the bank's lines to choose from.** Recommended: a person picks a line by its date, amount and reference, never by an id ([names-not-ids](../fixes/names-not-ids.md)). The form lists only lines of the kind that can pay, and since 2027-01-02 any of them can be chosen, with what it settles and the reason of a difference; the server still decides. Alternative A: every unmatched line can be chosen, and the server refuses. Alternative B: the record starts on the page of the bank receipt, with a select of the open quarters; that is a second way, in "Still open".
7. **The count of Fund tax is the sum of `openFundTaxQuarters`, from the call the shell already sends.** Recommended: no new call and no server change. It counts a `Ready` quarter too, which waits for the run and not for a person, for the days until it is applied. Alternative: count only a held quarter and a payment that is not recorded, which needs a field on the fund item or one call per fund.
8. **A Dashboard line "Fund tax quarters", with the word "open"**, after "Unit prices held" and "Pricing errors", left out at 0. Recommended: a held quarter and a payment to record are work of a TenantAdmin. Alternative: no line, and the count in the nav only.
9. **The investor rate is a section of the tab Tax details, always shown, and its form opens in the section.** Recommended: the tab edits the tax details in place today, the form has two fields, and the customer page has seven tabs. A firm with no managed fund sees the section too: a notice is recorded before the first application. Alternative A: a form page `/customers/:id/tax/investor-rate/new`, by PS8. Alternative B: the section only for a firm that has a fund, which an Adviser cannot read.
10. **The tax lines of an Account are a section on the tab Holdings and a page under it, not a tab.** Recommended: the tax is taken from the units the tab shows, and the page takes what [adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) adds for an Account. It costs one small read on the tab Holdings of every Custodial account of a Customer. Alternative A: a seventh tab "Fund tax" on the account page, which has six. Alternative B: a section on the tab Activity.
11. **"Record a notice" gives way to a sentence when the profile cannot take one.** Recommended: the two conditions are on the same page, as the RWT rate select is disabled today. Alternative: always the button, and the 400 of the server.
12. **The words of the outcomes and of the bases**, as the table has them. Recommended: `Exited` reads "Left the fund: no tax for the quarter", and a page says "investor rate" and never "PIR". Alternative: the names of the server.
13. **A Transaction of the tax reads "Units cancelled for tax" or "Units issued for a tax credit" wherever a type is shown**, the words of the Customer Statement (fund-tax R32). Recommended: "Units cancelled" alone reads as a redemption.
14. **A bank receipt of a tax payment takes no action, and an unknown payment out of a fund points to the quarters.** Recommended: the server refuses the undo, and a person who starts from the bank's line finds the way. Alternative: no sentence on an unmatched line.
15. **The unit holders list filters by one basis at a time.** Recommended: a select, as every filter of the portal; the server takes several. Alternative: four checkboxes.

### Found at acceptance

- **No page links to `/dealing-instructions/null` any more.** The cut of the pricing errors landed first ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) PE29) and made the link "Instruction" and the Unit confirmation depend on `dealingInstructionId`. What FT33 still adds is the section Fund tax and the sentence of the tax in the section Unit dealing.
- **The Ledger check names a type and not what it is for.** A step of it has a type and no `fundTax`, so it keeps "Units cancelled" and "Units issued". The two words of the tax stand wherever the read has `fundTax`: the list of Transactions, the tab Activity of an account and the page of a Transaction (FT35).

### Found while building

- **The two directions of a payment are in lower case inside a sentence**: "120.53 NZD, from the fund to Inland Revenue." The table of the words has them as they start one.
- **"Every amount is in NZD."** stands on the tabs Attribution and Quarters, on the page of a day and of a quarter, and on the tax lines of an account, whose cells name no currency.
- **"Days that are not complete: …"** is listed on a quarter of every status that has such a day, also after a release and once the quarter is applied. A person who reads the quarter later sees what the figures left out.
- **A filter that is not set reads "All"**, and the filter of the basis is labelled "Basis of the rate". A quarter that is opened for one account which has no line in it says "This account has no line in this quarter."
- **The Transaction of a matched bank receipt is linked as "Tax payment"**, in the place of "Deposit", and its quarter as "Tax quarter".
- **A table with many words wraps them.** The lines of a quarter and the list of the unit holders were wider than a page of 1280 px, so that the last columns, with "Working" and "Tax details", began out of view. Found by looking at the pages in a browser.
- **The working of a tax line stays in the part of its table that is in view.** On a narrow page the button stands at the far end of a table that scrolls, and the block opened to the left of what the person saw.

### Found while writing

- **The page of a Transaction links to `/dealing-instructions/null` today** for a Transaction of the tax, and for the `UnitIssue` of a compensation. `UnitDealingBlock` draws the link "Instruction" from `dealingInstructionId` without a check, and its type says the field is never `null`; the server sends `null` (fund-tax R42). fund-tax §9 says the page shows such a Transaction "with their unit dealing detail and no instruction". Read from the code. FT33 is the fix; nothing is changed here. PE29 of [adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) asks the same of a compensation: the cut that lands first makes the link depend on the field, and the other adds its sentence.
- **"Undo match" is offered today on the credit line of a refund** that was recorded as a tax payment: the page knows no method `FundTaxPayment`, and the server refuses the undo (fund-tax R29). FT38.
- **The unit register prints a reason as the server names it**, so a line of a tax credit reads "TaxCredit" today. FT37.
- **A tax line of an Account does not name its quarter by id**, and a register line names its tax line and no quarter (fund-tax R41, R42). So the page of an Account links to the quarters of the tax year, and a register line to its Transaction, which names the quarter.
- **`fundTax` on a Transaction has no number of the quarter**, and `fundTaxPayment` no name of the fund. The first shows the days of the quarter; the second relies on the leg, which names the fund.
- **The list item of a quarter has no `currency` and no `direction`.** The list prints the base currency of the fund and reads the sign of `taxPayable` for its words.
- **`allowed` is the same for every role.** A ComplianceOfficer's read of a held quarter names `Release`. The page shows an action to a TenantAdmin only.
- **`openFundTaxQuarters` counts a `Ready` quarter**, which no person can move. Point 7.
- **The server's memo of the entries says `PIE tax`.** A page shows a memo as it was sent and adds no such word of its own.
- **An Adviser cannot see when a quarter is about to be worked out.** A notice whose day is inside a quarter holds for that quarter only when it is recorded before the quarter is worked out (fund-tax R6, R14, §11). An Adviser reads no quarter of a fund, so nothing on the tab says how long there is. The form says that a quarter that is worked out does not change, and no more.
- **The form of the payment reads at most 100 unmatched lines of each bank account.** `GET /statement-lines` has no filter by reason or by amount.

---

## Still open

- The id of the quarter on a tax line of an Account and on a register line, for a direct link.
- A count of only what waits for a person (point 7).
- The record of a payment started from the page of the bank receipt (point 6).
- A message outside the portal when a quarter is held, or when a payment is not recorded.
- The correction of a stored tax line: it does not exist on the server (fund-tax §2, §11).
- A filter of the unit holders list by the name of a Customer.

---

## Changes to other docs

Made when this file was accepted (2027-01-01). When it landed, the notes of those docs that said "not landed" were changed.

| Doc | Change |
| --- | --- |
| [adviser-portal-page-structure.md](adviser-portal-page-structure.md) | Routes: the routes of this file. The rule of the tax page: the tabs Attribution, Quarters and Unit holders. PS12: the section "Tax of managed funds" on Holdings and the page under it. PS16: the section of the investor rate on Tax details. History row |
| [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) | "Groups": the count of the item Fund tax. "Counts" and NG7: the count, from the call of the count of Funds. History row |
| [adviser-portal-dashboard-work-first.md](adviser-portal-dashboard-work-first.md) | The line "Fund tax quarters". WF6, WF7, WF15. History row |
| [adviser-portal-fund-income.md](adviser-portal-fund-income.md) | The three tabs; "Attributed through" and "Open quarters" on Overview; the two columns of the page Fund tax; the open quarters in the row of the tax on Overview of a fund. History row |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | D58: the section "Investor rate for managed funds" of the tab Tax details |
| [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) | The lines of the two tax kinds (FU13); the two reasons of a register line (FU27). History row |
| [adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md) | UD24, UD25: the section Unit dealing with no instruction, and the words of the two Transactions of the tax. History row |
| [adviser-portal-fund-charges.md](adviser-portal-fund-charges.md) | FC19: a bank receipt of a tax payment beside that of a fund charge. History row |
| [adviser-portal.md](adviser-portal.md) | Routes: the routes of this file. The page of a Transaction: the sections Fund tax and Fund tax payment. The bank receipts: the method and the link |
| [adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) | The tax lines of an Account for the role. History row |
| [adviser-portal-page-pass.md](adviser-portal-page-pass.md) | "Tones": a held quarter, a payment not recorded, an IRD number not held after six weeks |
| [README.md](README.md) | The row of this file |
| [features/fund-tax.md](../features/fund-tax.md) | §8 and §9: the pages of the Adviser Portal are this file. R44: answered for this portal. History row |
| [features/interest-run.md](../features/interest-run.md) | §9: the tab Tax details also shows the investor rate. History row |
| [features/compliance-role.md](../features/compliance-role.md) | R23: the routes of this file for the role. History row |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | §9.1: this file accepted |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

| Date | Change |
| --- | --- |
| 2026-12-29 | Written, for review. Fifteen points wait for confirmation |
| 2027-01-01 | Accepted. The fifteen points confirmed as recommended; "Changes to other docs" made. "Found at acceptance" added: the link "Instruction" that an earlier cut corrected, and the types of the Ledger check. Landed 2027-01-01 |
| 2027-01-01 | Landed. "Found while building" added. No row changed |
| 2027-01-01 | [adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) accepted: the page of a quarter, the tab Unit holders, the tab Tax details and the tax lines of an Account, what that file adds to each; FT39, where the names of Inland Revenue's layout stand. Landed 2027-01-01 |
| 2027-01-02 | "Record the payment", the section Payment of a quarter, the Transaction and the bank receipt; FT9, FT17 to FT19, FT34, FT38: a payment of a part of a quarter, of several, or with a difference ([features/fund-tax.md](../features/fund-tax.md) R29, R46) |
