---
title: "Adviser Portal — Managed funds: the tax settings and the income of a fund"
status: accepted
language: en
created: 2026-12-29
updated: 2027-01-02
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal.md
  - adviser-portal-managed-funds.md
  - adviser-portal-fund-charges.md
  - adviser-portal-fund-tax.md
  - adviser-portal-fund-tax-statements.md
  - adviser-portal-fund-update.md
  - adviser-portal-fund-limits.md
  - adviser-portal-page-structure.md
  - adviser-portal-nav-groups.md
  - adviser-portal-page-pass.md
  - adviser-portal-compliance-officer-accounts.md
  - ../roadmaps/managed-fund-roadmap.md
  - ../features/fund-income.md
  - ../features/fund-tax.md
  - ../features/fund-tax-statements.md
  - ../features/fund-limits.md
  - ../features/managed-funds.md
  - ../features/fund-valuation.md
  - ../features/fund-charges.md
  - ../features/instrument-tax-attributes.md
  - ../features/compliance-role.md
  - ../features/bff-adviser-portal.md
  - ../features/rich-seed-fund-tax.md
  - ../backoffice/back-office-instruments.md
  - ../backoffice/back-office-fund-tax.md
  - ../glossary.md
---

# Adviser Portal — Managed funds: the tax settings and the income of a fund

Portal cut for the tax settings and the income of a managed fund. It is the second of the nine specs of §9.1 of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md), the pages that the order still owes, and it draws the item **MF8**. It consumes [features/fund-income.md](../features/fund-income.md), accepted on 2026-12-27 and landed on 2026-12-28. Backend contracts live in that Feature Spec. This file owns the page scope, the field bindings, the words and the acceptance rows `FI` in the Adviser Portal.

It **opens the tax pages** of a fund, which three later cuts add to: a nav item **Fund tax** with a page that lists the funds of the firm, and a page **the tax of a fund** with page tabs of its own. Of that page it draws the tab **Overview**, with the fund tax settings, the form that states them and the notice of a fund whose income waits, and the tab **Income**, with the income of the fund by the day and the page of one day with its lines. It also adds the section "Tax, fund update and limits" to the tab Overview of the page of a fund, with the row for tax.

It needs **no server change**. Its calls are under `/managed-funds`, which [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) S1 put on the allow-list of the BFF. The seed is [features/rich-seed-fund-tax.md](../features/rich-seed-fund-tax.md). The pages are proved with fixtures.

**Status is `accepted`** (2027-01-01), landed 2027-01-01. Its fourteen points were confirmed as recommended ("Points confirmed"). What building it found is in "Found while building". It is built after [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md), which has landed, and before [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md), [adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) and [adviser-portal-fund-limits.md](adviser-portal-fund-limits.md), which add to the pages it opens.

Nothing on a page of this cut says that a fund is a portfolio investment entity, that a figure is the taxable income the law gives the fund, that a holding is treated as the law treats it, or that the firm meets the law (fund-income R3; roadmap P9). A page says what the firm stated, what the platform worked out from it, and which figure each line read.

Backend prerequisites (landed): the routes of fund-income §8 under `/managed-funds`; `multiRatePieFrom` and `incomeThrough` on the fund item and on its list item (fund-income R28).

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- The nav item **Fund tax** (`/fund-tax`), third in the nav group Managed funds, and its page: the funds of the firm with the state of their tax.
- The page **the tax of a fund** (`/managed-funds/:id/tax`): its header, its notice, its page tabs, and the rules a later cut keeps when it adds a tab.
- The tab **Overview** of that page: the fund tax settings, the form that states them, the change and the removal of pending ones.
- The notice of a fund whose income waits, with the Instruments that nobody classified.
- The tab **Income**: the fund incomes by the day, and the page of one day with its lines of every kind.
- On the tab Overview of the page of a fund: the section "Tax, fund update and limits" with the row for tax.
- On the page of a fund valuation: the link to the income of that day.
- A ComplianceOfficer reads all of it and sees no action.

**Out**

- `attributedThrough` on the tax settings and on the fund, the fund attributions, the fund tax quarters, the tax of a unit holder, and the count of the nav item: [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) (MF9). It adds the tabs Attribution, Quarters and Unit holders.
- `irdNumber` on the tax settings and its write (`PUT …/tax-settings/ird-number`), and the tab Tax years: [adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) (MF10).
- `multiRatePieTo`, `lastDayStatedBy`, `lastDayStatedAt` and `ended` on the tax settings, the write of the last PIE day (`PUT …/tax-settings/last-day`), and what the pages of this cut show once the settings have ended: [adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) (MF12).
- A page that classifies an Instrument. The Adviser Portal has no page of an Instrument; the notice says who classifies one (point 6).
- A count on the nav item and a line on the Dashboard for an income that waits (point 11).
- A report. No report of the catalog is about the income of a fund.
- The three counts of a valuation run that are about the income: [back-office-fund-tax.md](../backoffice/back-office-fund-tax.md).
- Working a stored day out again, and a correction of one (fund-income R24). No page offers it.
- An Adviser and a Customer on any page of this cut (fund-income R1).

---

## Routes

Routes in **bold** are new.

| Path | Who | Notes |
| --- | --- | --- |
| **`/fund-tax`** | TenantAdmin, ComplianceOfficer | The funds of the firm and the state of their tax |
| **`/managed-funds/:id/tax`** | TenantAdmin, ComplianceOfficer | The tax of a fund, tab Overview |
| **`/managed-funds/:id/tax/settings/new`**, **`…/tax/settings/edit`** | TenantAdmin | The form of the tax settings, under the tab Overview |
| **`/managed-funds/:id/tax/income`** | TenantAdmin, ComplianceOfficer | Tab Income |
| **`/managed-funds/:id/tax/income/:date`** | TenantAdmin, ComplianceOfficer | The fund income of one day, under the tab Income |
| `/managed-funds/:id`, `/managed-funds/:id/valuations/:date` | as they are | The row for tax on Overview; the link to the income of the day |

- The tax of a fund is a page of its own by page structure PS1 to PS8. Its routes are under `/managed-funds/:id`, and they are **not** drawn under the header and the seven tabs of the page of a fund (PS37).
- On `/fund-tax`, and on `/managed-funds/:id/tax` and every path under it, the current nav item is **Fund tax**, and Funds is not current ("The nav item").
- An Adviser who opens a route of this cut sees `/forbidden`. `/fund-tax` is added to the paths a sign-in may return to; the paths under `/managed-funds` are among them already.
- "May write" in this file means a TenantAdmin. "May change" means a TenantAdmin on an Open fund.

---

## Calls

`F` stands for `/managed-funds/{id}`.

| Call | When | Notes |
| --- | --- | --- |
| `GET /managed-funds?page=&pageSize=20`, with `enabledOnly=true` unless "Show closed funds" is ticked | The page `/fund-tax` | The one call of the page |
| `GET F` | The header of the tax page, on every tab | `name`, `baseCurrency`, `status`, `startDate`, `valuedThrough`, `multiRatePieFrom`, `incomeThrough` |
| `GET F/tax-settings` | The header of the tax page, on every tab, when `multiRatePieFrom` of the fund is not `null` | A 404 is read as "no tax settings" |
| `POST F/tax-settings` | "Save" of the form, for a fund with no tax settings | `{ multiRatePieFrom }` |
| `PUT F/tax-settings` | "Save" of the form, for pending settings | `{ multiRatePieFrom, rowVersion }` |
| `DELETE F/tax-settings` | "Remove" | No body |
| `GET F/income?from=&to=&taxYear=&complete=&page=&pageSize=20` | Tab Income | Not sent while `incomeThrough` of the fund is `null` |
| `GET F/income/{date}` | The page of a day | |

No call of this cut is sent for an Adviser. The tab Overview of the page of a fund and the page of a fund valuation send no new call: the two fields are on the fund that the header has read.

---

## Dates, amounts and words

- Every date is a UTC date, shown as the server sent it. The page `/fund-tax` and the header of the tax page each say once: "Every date on this page is a UTC date." A time (`statedAt`, `bookedAt`, `workedOutAt`) is shown as the portal shows any instant.
- Every amount of a fund income is in NZD. A total of a day (`assessableIncome`, `deductions`, `taxableAmount`, `notIncomeAmount`) and the `amount` of a line are shown with the 8 decimals the server keeps. The two credits of a day, and `openingValue`, `imputationCredit` and `foreignTax` of a line, are shown with 2 decimals.
- `sourceAmount` and `grossAmount` are shown in the `currency` of the line, with the decimal places of that currency; on a line of a fund charge `sourceAmount` has 8 decimals. `quantity` is shown with the decimals it has. `fx.rate` and `fairDividendRate` are shown as the server sent them.
- An amount below 0 has a minus sign. A field that is `null`, or that the read left out, shows "—" or leaves its sentence out; it is never shown as 0 (fund-income R20).
- The portal adds, rounds, converts and compares no amount: each figure is a field. A date is compared with another date only where this file says so: for an income that is behind, for "Day before" and "Day after", and for the link from a fund valuation.
- The words are those of the glossary: **fund tax settings**, **fund income**, **fund income line**, **taxable amount**, **fair dividend rate periodic method**, **FIF treatment**, **not classified**. "Multi-rate PIE" stands in one sentence, as what the firm states.

| Value | Shown as |
| --- | --- |
| `state` of the settings: `InEffect`, `Pending` | "In effect", "Not yet in effect" |
| `attributionPeriod` `Day`; `calculationOption` `Quarterly` | "A day"; "Each quarter" |
| A fund with `multiRatePieFrom` `null` | "No tax settings" |
| `incomeThrough` `null` on a fund with tax settings | "Not worked out yet" |
| Kind of a line: `Holding`, `Dividend`, `Interest`, `Disposal`, `ManagementFee`, `Expense` | "Holding", "Dividend", "Interest", "Sale", "Management fee", "Expense: <fundExpenseName>" |
| Status of a line: `Income`, `Deduction`, `NotIncome`, `NotWorkedOut` | "Income", "Deduction", "Not income", "Not worked out" |
| Reason `FairDividendRateMethod` | "Not counted as income: the holding is under the fair dividend rate periodic method." |
| Reason `ExcludedShareProceeds` | "Not counted as income: the proceeds of a sale of a share classified as not foreign or as an exempt ASX-listed share." |
| Reason `Treatment` | "The platform has no rule for a holding with this FIF treatment." |
| Reason `NotValued` | "The stored valuation of the account has no value for this holding." |
| Reason `NoRate` | "No exchange rate." |
| `treatment`: `NotForeign`, `ExemptAsxListed`, `ExemptOther`, `Attributing`, `AttributingNoFdr` | "Not foreign (New Zealand issuer)", "Exempt: ASX-listed Australian share", "Exempt: other", "Attributing interest", "Attributing interest, FDR not allowed", each after "Classified as" |
| A day with `complete` `false` | "Not complete (<incompleteLines>)" |
| `taxableAmount` below 0 | The figure, and under it "Tax loss of the day" |

The words of a treatment are those of the Back Office ([back-office-instruments.md](../backoffice/back-office-instruments.md)). A kind, a status, a reason or a treatment that this table does not name is shown as the server sent it (fund-income R32).

Three things have the tone of something that waits for a person ([adviser-portal-page-pass.md](adviser-portal-page-pass.md), "Tones"): an income that waits or is behind, a day that is not complete, and a line that is not worked out. Everything else is plain text.

**The income of a fund is behind** when `multiRatePieFrom` is not `null` and on or before `valuedThrough`, and `incomeThrough` is `null` or before `valuedThrough`. All three are fields of the fund item and of its list item. A fund that is not valued yet is not behind. The valuation run works the income out through `valuedThrough` in the same run (fund-income R26), so a fund is behind only when its income waits for a classification or a run failed for it (fund-income R21, R25). The income also stops at a last PIE day: for a fund with a `multiRatePieTo` the bound is the earlier of `valuedThrough` and `multiRatePieTo`, in the place of `valuedThrough` ([adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) FL31; accepted and landed 2027-01-01).

---

## The nav item

The nav group **Managed funds** gains the item **Fund tax** (`/fund-tax`), third after Funds and Unit dealing, for a TenantAdmin and a ComplianceOfficer, with an icon that no other item has. An Adviser does not see it.

- With it a TenantAdmin sees nine groups and 35 items, and 32 in a Tenant that reserves compliance. A ComplianceOfficer sees five groups and 13 items. An Adviser sees eight groups and 19 items, as today. The cut of Fund updates adds one item more for all three roles, since an Adviser reads the released fund updates ([adviser-portal-fund-update.md](adviser-portal-fund-update.md) UP1; accepted and landed 2027-01-01), and the cut of Fund limits one more for a TenantAdmin and a ComplianceOfficer; [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) holds the numbers of the cuts that have landed.
- **No count in this cut.** [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) defines the count of the item.
- **The current item.** Fund tax is current on `/fund-tax`, and on `/managed-funds/:id/tax` and every path under it. Funds is not current on those paths, although they start with its route. The same rule serves the two later subjects: a path `/managed-funds/:id/<subject>` and under it marks the item of that subject and not Funds.

---

## The page Fund tax

`/fund-tax`. The title "Fund tax", and the sentence of the UTC date. A table from the list call, in the order of the read:

| Column | Shows |
| --- | --- |
| Fund | `name`, a link to `/managed-funds/:id/tax` |
| Base currency | `baseCurrency` |
| Status | The status of the fund |
| Tax settings from | `multiRatePieFrom`, or "No tax settings" |
| Income worked out through | `incomeThrough`; "Not worked out yet" for a fund with tax settings and none; empty for a fund with no tax settings |
| Valued through | `valuedThrough`, or "Not valued yet" |

- A fund whose income is behind has under its name, in the tone of something that waits: "The income of this fund is behind its valuation."
- A fund with a last PIE day has under its name: "Last PIE day <multiRatePieTo>." ([adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) FL31; accepted and landed 2027-01-01).
- A checkbox "Show closed funds", off to start, and a pager, as on the list of the funds. With no fund: "Your firm has no managed fund."
- The page has no action and no form. It lists every fund, also one with no tax settings, and it does not redirect when the firm has one fund.
- Two columns after these, Attributed through and Open quarters, are of [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) (FT23; accepted and landed 2027-01-01).
- A later cut adds its columns after these, and may add a sentence under the name. It adds no second call: what it shows is on the list item.

---

## The tax of a fund

`/managed-funds/:id/tax` and the routes under it.

### The header

On every tab: the title "Tax of <name>"; a line with the base currency and the status of the fund, and the link "The fund" to `/managed-funds/:id`; and "Every date on this page is a UTC date." The header has no action: "Edit", "Close" and "Reopen" are on the page of the fund. A fund that is not found shows "Not found".

The header reads the fund and, when the fund has `multiRatePieFrom`, the tax settings. Both are given to the tab under it, so no tab reads them again (PS5). After every write of the tax settings the page reads both again: a create and a change move the `rowVersion` of the fund too (fund-income R5).

### The notice

Under the header, on every tab, for both roles, in the tone of something that waits.

**An income that waits**, when `waitingFor` of the tax settings is not `null`:

- "The income of this fund waits at <waitingFor.date>. Nobody has classified these Instruments for the tax year of that day:", then each of `waitingFor.instruments` as "<symbol> <name>".
- "Until each has a FIF treatment, no income is worked out for that day or for a later one. The fund is valued, priced and dealt in as usual."
- "The platform team classifies an Instrument, on its page in the Back Office. Ask them to record the FIF treatment of each. This portal has no page of an Instrument. The next valuation run then works out the days that waited; it runs every day at 13:00 UTC."
- In muted text: "An exemption of an Instrument stands for one tax year. From 1 April the income waits until a person has confirmed it for the new tax year."

**An income that is behind for another cause**, when the income of the fund is behind and `waitingFor` is `null`: "The income of this fund is worked out through <incomeThrough>, and the fund is valued through <valuedThrough>. It waits for no classification. The next valuation run takes it up; it runs every day at 13:00 UTC. If it stays behind, tell the platform team." With `incomeThrough` `null` it starts "No income of this fund is worked out yet, and …".

**Dividends that no income counted**, when `uncountedDividends` of the tax settings is not empty (a fund whose last PIE day has passed; [fund-income.md](../features/fund-income.md) R28). It is the only notice then: the income of such a fund is not behind.

- "These dividends went ex on or before the last day of income, <multiRatePieTo>, and became known after the income of that day was worked out. No income and no tax of this fund counts them:", then each as "<symbol> <name>, ex <exDay>: <grossAmount> <currency>", with "imputation credit <amount>" and "foreign tax <amount>" when they are not 0. For a TenantAdmin the symbol is a link to the corporate action.
- In muted text: "The platform changes no stored day and no tax quarter. Take them to the tax adviser of the fund."

The notice of a held price is not shown here. It is on the page of the fund.

### The tabs

Page tabs, each a route, the first at the address of the page (PS1, PS4): **Overview** (`/managed-funds/:id/tax`) and **Income** (`…/tax/income`). [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) adds Attribution, Quarters and Unit holders (FT1; accepted and landed 2027-01-01). [adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) adds the sixth, Tax years (TS1; accepted and landed 2027-01-01).

Rules for this cut and for the cuts that add a tab:

- A later cut adds its tab in this order: Overview, Income, **Attribution** (`…/tax/attributions`), **Quarters** (`…/tax/quarters`), **Unit holders** (`…/tax/unit-holders`), **Tax years** (`…/tax/years`). Six tabs, under the seven of PS7. A tab is shown from the cut that adds it.
- Every tab is shown for every fund and for both roles. A tab is never hidden by what the fund has: a fund with no tax settings, or with no unit, shows a sentence on the tab in the place of its content (PS6).
- **A fund with no tax settings.** A tab other than Overview shows "This fund has no tax settings." with the link "Overview", and sends no read of its own.
- **A fund with no unit** may have tax settings and an income (fund-income R5): Overview and Income are as for any fund. A tab about unit holders says in a sentence of its own cut that the fund has no unit.
- A page of one record and a form stand under their tab and keep the header, the notice and the tabs (PS8).

---

## The tab Overview

`/managed-funds/:id/tax`. One section in this cut, **Tax settings**. [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) adds "Attributed through" to its grid, and under it the section Open quarters while the fund has any (FT22; accepted and landed 2027-01-01). [adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) adds the section IRD number of the fund, under the tax settings (TS22, TS23; accepted and landed 2027-01-01). [adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) adds the section Last PIE day, last on the tab, for a fund that has tax settings (FL25 to FL27; accepted and landed 2027-01-01); under the header, on every tab, the day through which the fund is stated as a multi-rate PIE; and in the dialog of "Remove" that the last PIE day goes with the settings (FL31).

### A fund with no tax settings

"This fund has no tax settings. The platform works out no income for it." For a person who may change, on a fund in NZD: the button "State the tax settings". On a fund whose `baseCurrency` is not `NZD`, in the place of the button: "The income of a fund is worked out for a fund in NZD only."

### A fund with tax settings

A grid:

| Label | Value |
| --- | --- |
| Your firm states that the fund is a multi-rate PIE from | `multiRatePieFrom` |
| State | The words of `state` |
| Attribution period | The words of `attributionPeriod` |
| Tax is worked out | The words of `calculationOption` |
| Income worked out through | `incomeThrough`, or "Not worked out yet" |
| Valued through | `valuedThrough` of the fund, or "Not valued yet" |
| Stated by | "<statedBy.name>, <statedAt>" |

Under the grid:

- "This is your firm's statement. The platform works out the income of the fund from that day and checks the statement against nothing."
- "The attribution period and the way the tax is worked out are the same for every fund and cannot be set."
- "The income of a day is worked out two days after it, when the fund valuation of that day is stored."

Actions, for a person who may change:

| Action | Shown when | What it does |
| --- | --- | --- |
| "Change the day" | `state` is `Pending` | Opens the form |
| "Remove" | `state` is `Pending` | A dialog: "Remove the tax settings? The fund then has no tax settings, and no income is worked out for it. They can be stated again." Sends `DELETE F/tax-settings` |

With `state` `InEffect`, for a TenantAdmin: "Settings in effect cannot be changed or removed." A 409 or a 404 on "Remove" is shown in the dialog with its `detail`, and the page reads the fund and the settings again.

### The form of the tax settings

`/managed-funds/:id/tax/settings/new` and `…/tax/settings/edit`, as the form of a row of pricing settings.

- One field, **From**, a date. Under it: "A day after today (UTC), and not before the start day of the fund, <startDate>." The edit form starts with the day the settings have.
- Over the button: "From this day the platform works out the income of the fund for every day. The settings cannot be changed or removed once the day has come. Whether the fund is a multi-rate PIE is your firm's to settle with its tax adviser: the platform takes the statement and checks nothing."
- "Save" sends `POST F/tax-settings`, or `PUT F/tax-settings` with the `rowVersion` of the settings, and opens the tab Overview. "Cancel" opens the tab.

What a refusal does:

| Answer | The form |
| --- | --- |
| 400 `errors.MultiRatePieFrom` (today or earlier; before the start day; after the last PIE day) | The message at the field |
| 400 under the empty key (a fund not in NZD; a fund that has tax settings; a Closed fund) | The message over the button |
| 409 `fund_tax_settings_in_effect` | Its `detail` over the settings, read again; the form is gone, since they are in effect |
| 409 `stale_row_version` | "Another person changed these settings. They are below as they are now.", over the form with the settings read again |
| 409 `fund_tax_settings_ended` (fund-limits R24) | Its `detail`, as for settings in effect |
| 404 on a change (another person removed them) | The tab Overview, read again |

A form that has nothing to write opens the tab Overview: the new form on a fund that has tax settings, is Closed or is not in NZD; the edit form on a fund with no tax settings, with settings in effect, or on a Closed fund.

---

## The tab Income

`/managed-funds/:id/tax/income`. Over the table: "What the fund earned on each day, as the platform works it out for tax. A day is worked out two days after it, stored once and never changed. Every amount is in NZD."

A table from the list call, newest day first:

| Column | Shows |
| --- | --- |
| Day | `date`, a link to the page of the day |
| Tax year | `taxYear` |
| Assessable income | `assessableIncome` |
| Deductions | `deductions` |
| Taxable amount | `taxableAmount`, with "Tax loss of the day" under a figure below 0 |
| Not income | `notIncomeAmount` |
| Imputation credits | `imputationCredits` |
| Foreign tax credits | `foreignTaxCredits` |
| | "Not complete (<incompleteLines>)" where `complete` is `false` |

- Filters, kept in the address: From and To (dates), Tax year (a whole number), and "Days that are not complete only", which sends `complete=false`. A pager. A 400 of a filter is shown at that filter.
- With `incomeThrough` `null` the list call is not sent, and the tab shows "No income is worked out yet." and, for settings that are `Pending`, "The tax settings take effect on <multiRatePieFrom>."
- With a filter that finds nothing: "No day matches these filters."

---

## The fund income of a day

`/managed-funds/:id/tax/income/:date`, under the tab Income.

**The head.** A heading "Fund income of <date>". "Day before" and "Day after" open the neighbouring days: the first is not shown on the day of `multiRatePieFrom`, the second not on the day of `incomeThrough`.

- Three figures: Assessable income, Deductions, and Taxable amount with "Tax loss of the day" under a figure below 0. Three smaller figures: Not income (`notIncomeAmount`), Imputation credits, Foreign tax credits.
- "Tax year <taxYear>, of <daysInTaxYear> days." "Worked out <workedOutAt>."
- The links "Fund valuation of this day" (`/managed-funds/:id/valuations/:date`) and "All days" (the tab).
- When `complete` is `false`, in the tone of something that waits: "This day is not complete: <incompleteLines> line(s) could not be worked out. The totals leave out those lines and their credits, so they are not the income of the fund. The day is not worked out again."

A day with no fund income (404), or an address that is not a date (400), shows "No income is worked out for this day." and the link to the tab.

**The lines**, in four tables by `status`, each in the order of the read. The two last are shown only when they have a line.

| Table | Lines | With none |
| --- | --- | --- |
| Income | `Income` | "Nothing was income on this day." |
| Deductions | `Deduction` | "No fund charge accrued on this day." |
| Not income | `NotIncome` | Not shown |
| Not worked out | `NotWorkedOut` | Not shown |

Columns: What (it begins with the word of the kind, and has the detail of the line under it); Currency; Amount read (`sourceAmount`); Exchange rate (`fx.rate`, with "<fx.date>, <fx.source>" under it; empty when `fx` is `null`); Amount in NZD (`amount`). The table Not income has a last column Why, with the sentence of the reason. The table Not worked out has no column Amount in NZD, and its last column Why has the sentence of the reason in the tone of something that waits.

The detail of each kind:

| Kind | What | Under it |
| --- | --- | --- |
| `Holding` | "Holding: <symbol> <name>" | "Held at the start of the day: <quantity>, in <accountName>", where the name of the account is a link to `/accounts/:accountId/valuation?date=<valuationDate>`, the valuation of that account on the day before, which has the row of the Instrument. "Value at the end of <valuationDate>: <openingValue> NZD." "Fair dividend rate <fairDividendRate>." "Classified as <treatment>." |
| `Dividend` | "Dividend: <symbol> <name>, ex day <exDay>" | "In <accountName>" (a link to `/accounts/:accountId`). "Gross <grossAmount> <currency>." "Imputation credit <imputationCredit> NZD, foreign tax <foreignTax> NZD." "Classified as <treatment>." The link "Corporate action" (`/corporate-actions/:corporateActionId`), for a TenantAdmin |
| `Interest` | "Interest the bank paid" | "In <accountName>" (a link). "Booked <bookedAt>." The link "Transaction" (`/transactions/:transactionId`) |
| `Disposal` | "Sale of <symbol> <name>" | "In <accountName>" (a link). "Booked <bookedAt>." "Classified as <treatment>." The link "Transaction" |
| `ManagementFee` | "Management fee of the day" | The link "Its accrual" (`/managed-funds/:id/charges/accruals?kind=ManagementFee&from=<date>&to=<date>`). No account |
| `Expense` | "Expense: <fundExpenseName>", a link to `/managed-funds/:id/charges/expenses/:fundExpenseId` | No account |

A sentence whose field the read left out is not shown: a holding that was not valued has no value at the end of the day before.

Over the table Income, when it has a `Holding` line: "A holding under the fair dividend rate periodic method gives an amount for each day it is held at the start of: the rate, times its value in NZD at the end of the day before, divided by the days in the tax year."

Under the tables: "A change in the value of a holding, a buy, a conversion between the fund's accounts and interest that the bank has not paid have no line. Tax that was withheld before money reached the fund is not seen by the platform."

---

## Pages that exist

- **Overview of a fund** ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md)). A new section **Tax, fund update and limits**, after "What comes next" and before Accounts, for both roles. Each row is one subject: its state in one line, and a link to the page of that subject. This cut adds the first row, **Tax**: "Tax settings from <multiRatePieFrom>. Income worked out through <incomeThrough>." (or "No income is worked out yet."), or "No tax settings.", with the link "Tax of the fund" to `/managed-funds/:id/tax`. When the income of the fund is behind, the row adds in the tone of something that waits: "The income is behind the valuation of the fund." While the fund has open fund tax quarters it also says how many ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md); accepted and landed 2027-01-01). [adviser-portal-fund-update.md](adviser-portal-fund-update.md) and [adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) add their rows to the same section, in the order Tax, Fund updates, Limits. The section is shown from the first of the three cuts that lands. No row of it holds the word "PIE": FU31 of the page of a fund stays as it is.
- **A fund valuation of a day.** Beside "All fund valuations": the link "Fund income of this day" to `/managed-funds/:id/tax/income/:date`, shown when the day is from `multiRatePieFrom` through `incomeThrough` of the fund.
- **The form of the details of a fund.** No change. A start day after `multiRatePieFrom` is refused with 400 `errors.StartDate`, which the form shows at Start day as any 400 (fund-income R5).
- **The nav.** The item Fund tax ("The nav item").

---

## Acceptance (FI)

| ID | Behaviour |
| --- | --- |
| FI1 | The nav shows the item "Fund tax" third in the group "Managed funds", for a TenantAdmin and a ComplianceOfficer, and not for an Adviser. It has no count. |
| FI2 | On `/fund-tax`, on `/managed-funds/:id/tax` and on every path under it, the item Fund tax is current and Funds is not. On every other path under `/managed-funds` Funds is current as before. |
| FI3 | An Adviser who opens a route of this cut sees `/forbidden`, and no call of this cut is sent for an Adviser. `/fund-tax` is a path a sign-in may return to. |
| FI4 | The page `/fund-tax` shows the columns as written from the one list call, "No tax settings" for a fund with `multiRatePieFrom` `null`, "Show closed funds" off to start, and "Your firm has no managed fund." with none. A row opens `/managed-funds/:id/tax`. The page has no action. |
| FI5 | A fund whose income is behind has its sentence under its name on `/fund-tax`. A fund with no tax settings, a fund whose `multiRatePieFrom` is after `valuedThrough`, and a fund whose `incomeThrough` is `valuedThrough` have none. |
| FI6 | The header of the tax page shows "Tax of <name>", the base currency, the status, the link "The fund" and the sentence of the UTC date on every tab, and no action. It is not drawn under the header and the tabs of the page of a fund. |
| FI7 | The header sends `GET F/tax-settings` only for a fund with `multiRatePieFrom`. No tab sends it again. After a write of the settings the fund and the settings are read again. |
| FI8 | The page tabs are Overview and Income, each a route, with Overview at the address of the page. Both are shown for a fund with no tax settings and for a fund with no unit. |
| FI9 | With `waitingFor` not `null`, every tab shows the notice of an income that waits, for both roles: the day, each Instrument with its symbol and name, and its sentences. It names the platform team and links to no page of an Instrument. |
| FI10 | With the income behind and `waitingFor` `null`, every tab shows the notice of the other cause, with the two dates. With the income not behind, no notice is shown. |
| FI11 | Overview of a fund with no tax settings shows its sentence. "State the tax settings" is shown to a TenantAdmin of an Open fund in NZD only; for a fund in another currency its sentence stands in the place of the button. |
| FI12 | Overview of a fund with tax settings shows the grid as written, the words of `state`, `attributionPeriod` and `calculationOption`, who stated the settings and when, and the three sentences under the grid. |
| FI13 | "Change the day" and "Remove" are shown only for `Pending` settings, to a TenantAdmin of an Open fund. With `InEffect` settings a TenantAdmin sees the sentence in their place. |
| FI14 | "Remove" asks once with its sentences and sends `DELETE F/tax-settings`. A 409 or a 404 is shown in the dialog, and the fund and the settings are read again. |
| FI15 | The new form sends `{ multiRatePieFrom }` by `POST`; the edit form starts with the day of the settings and sends it with their `rowVersion` by `PUT`. Each opens the tab Overview after its answer. |
| FI16 | The form shows a 400 `errors.MultiRatePieFrom` at the field, a 400 under the empty key over the button, the `detail` of a 409 `fund_tax_settings_in_effect` and of a 409 `fund_tax_settings_ended`, and the sentence of a stale `rowVersion` with the settings read again. |
| FI17 | A form that has nothing to write opens the tab Overview: the six cases of "The form of the tax settings". |
| FI18 | The tab Income shows the columns as written, newest day first, each total with 8 decimals and each credit with 2, "Tax loss of the day" under a taxable amount below 0, and the mark of a day that is not complete with the number of its lines. |
| FI19 | The filters From, To, Tax year and "Days that are not complete only" are sent as `from`, `to`, `taxYear` and `complete=false`, are kept in the address, and go back to the first page. A 400 of a filter is shown at it. |
| FI20 | For a fund with no tax settings the tab Income shows "This fund has no tax settings." with the link to Overview, and sends no list call. With `incomeThrough` `null` it shows "No income is worked out yet.", with the sentence of `Pending` settings when they are, and sends no list call. |
| FI21 | The page of a day shows the six figures, the tax year with its days, when it was worked out, and the links to the fund valuation of the day and to the tab. "Day before" is not shown on the day of `multiRatePieFrom`, "Day after" not on the day of `incomeThrough`. |
| FI22 | A day with `complete` `false` shows its sentence with the number of lines. A 404 and a 400 of the day show "No income is worked out for this day." with the link to the tab. |
| FI23 | The lines are in the four tables by status, in the order of the read. Income and Deductions show their sentence with no line; Not income and Not worked out are not shown with none. |
| FI24 | A `Holding` line shows the Instrument, the quantity, the account as a link to its valuation on `valuationDate`, the value at the end of that day, the rate as sent and the words of the treatment. The sentence of the method stands over the table Income when it has such a line. |
| FI25 | A `Dividend` line shows the Instrument, the ex day, the gross amount in its currency, the two tax figures in NZD and the words of the treatment. The link "Corporate action" is shown to a TenantAdmin and not to a ComplianceOfficer. |
| FI26 | An `Interest` and a `Disposal` line show the account, the time booked and the link "Transaction"; a `Disposal` line also the Instrument and the words of the treatment. |
| FI27 | A `ManagementFee` line links to its accrual of that day, and an `Expense` line names its expense as a link. Neither names an account, and each shows its amount with 8 decimals. |
| FI28 | A `NotIncome` line shows the sentence of its reason, for both reasons. A `NotWorkedOut` line shows no amount in NZD, "—" for a `sourceAmount` of `null`, an empty exchange rate for an `fx` of `null`, and the sentence of each of its three reasons. A sentence whose field the read left out is not shown. |
| FI29 | A kind, a status, a reason or a treatment the page has no words for is shown as the server sent it, and the line is still drawn. |
| FI30 | Overview of a fund has the section "Tax, fund update and limits" with the row Tax: the two dates, or "No tax settings.", the link "Tax of the fund", and the sentence of an income that is behind. The page of a fund valuation links to the income of its day only for a day from `multiRatePieFrom` through `incomeThrough`. |
| FI31 | A ComplianceOfficer opens `/fund-tax`, both tabs and the page of a day, reads the notice, and sees no button, no form and no dialog of this cut. The two form routes show `/forbidden`. |
| FI32 | No page of this cut works out an amount: every figure shown is a field of a read. The words "multi-rate PIE" stand only in the label of the grid, in the sentence of the form and, for a fund with a last PIE day, in the line under the header; the words "last PIE day" stand on `/fund-tax` and in the dialog of "Remove" ([adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) FL31; accepted and landed 2027-01-01). No page of this cut holds the words "registered", "licensed" or "compliant", and no source of the page of a fund holds "PIE". The names of Inland Revenue's layout hold "PIE" too: in the column Element of the return figures and of a tax year, in the dialog of a certificate, and in the sentence of the dialog of a file that names Inland Revenue's specification ([adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md), point 5; accepted and landed 2027-01-01). |
| FI33 | With `uncountedDividends` not empty, every tab shows the notice of the dividends that no income counted, for both roles: the last day, each dividend with its ex day, its gross amount and the credits that are not 0, and its sentence. The symbol links to the corporate action for a TenantAdmin only. With the list empty no such notice is shown. |

---

## Tests

The pages are a feature of their own, `features/fundTax`, which the later cuts add to.

| Rows | Where |
| --- | --- |
| FI1, FI2 | `layouts/ShellLayout.test.tsx`: the one test of the whole order, and the current item at each path |
| FI3, FI31 | `app/router.test.tsx`, `app/complianceOfficer.test.tsx`, `features/session/session.test.ts` |
| FI4, FI5 | `features/fundTax/FundTaxListPage.test.tsx` |
| FI6–FI10, FI33 | `features/fundTax/FundTaxPage.test.tsx` |
| FI11–FI14 | `features/fundTax/FundTaxOverviewTab.test.tsx` |
| FI15–FI17 | `features/fundTax/FundTaxSettingsFormPage.test.tsx` |
| FI18–FI20 | `features/fundTax/FundIncomeTab.test.tsx` |
| FI21–FI29 | `features/fundTax/FundIncomePage.test.tsx`, with the days 2027-10-01 and 2027-10-06 of fund-income §8.1 as fixtures, and one day that is not complete |
| FI30 | `features/managedFunds/ManagedFundOverview.test.tsx`, `FundValuationPage.test.tsx` |
| FI32 | `features/fundTax/fundTaxWords.test.ts`, which reads the sources of the feature; `features/managedFunds/managedFundWords.test.ts`, unchanged |

The cut touches code that features share (`src/app`, `src/layouts`), so `npm test` runs before each commit of those parts. What the server decides is not proved here: a line, a total, whether a day waits, whether settings are in effect.

The pages are looked at in a browser before the cut lands, at 1280, 800 and 390 pixels, in both themes, with the calls answered from fixtures: the page `/fund-tax` with three funds, the tab Overview in each of its states with the notice, the tab Income, and the page of a day with a line of every kind and status.

---

## Points confirmed

All fourteen were confirmed as recommended on 2027-01-01, with the acceptance. Each point states the recommendation, which the sections above are written by, and the alternative.

1. **A nav item and a page of its own for the tax of a fund.** Recommended: the page of a fund has its seven tabs (PS7, PS37), and the tax of a fund will have six views. The page is under `/managed-funds/:id/tax`, so an address still names its fund. Alternative: raise the limit of PS7 and add a tab Tax, which then needs tabs inside a tab.
2. **The current nav item on the tax page is Fund tax, not Funds.** Recommended: the reader came from that item, and its group is the same. It is an exception to the rule that a path marks the item whose route it starts with. Alternative: Funds stays current, and Fund tax is current on `/fund-tax` only.
3. **The header of the tax page reads the tax settings, and the notice of an income that waits is on every tab.** Recommended: the later tabs wait with the income, and they need the settings too, so one read serves all. Alternative: the settings and the notice on Overview only.
4. **The form of the tax settings is a page of one field**, as the form of a row of pricing settings. Recommended: it writes something that cannot be undone once its day comes, and the page has room for the sentence that says so (PS8). Alternative: a dialog on the tab.
5. **"State the tax settings" is not offered for a fund that is not in NZD.** Recommended: the server refuses it for ever, and the base currency cannot be changed, so the page says why in the place of the button. The 400 is still shown if it comes.
6. **The notice names the platform team as the people who classify an Instrument.** Recommended: a TenantAdmin holds `instruments.manage`, and the only page that writes a FIF treatment is the page of an Instrument in the Back Office, which is a SystemAdmin's ([instrument-tax-attributes.md](../features/instrument-tax-attributes.md) point 13). Alternative: a page of an Instrument in this portal with its tax attributes, which is a cut of its own.
7. **A fund whose income is behind is marked from the fields of the fund**, on `/fund-tax`, on Overview of the fund and in the notice. Recommended: the list item has no `waitingFor`, and the two dates tell a person that something waits with no call per fund. The cause is on the tax page. Alternative A: no mark outside the tax page. Alternative B: a field on the list item, which is a server change.
8. **The notice says what to do when the income is behind and waits for no classification.** Recommended: a failed run leaves the same two dates (fund-income R25), and a TenantAdmin cannot start a run. Alternative: no sentence for this case.
9. **The lines of a day are in four tables by status.** Recommended: each total of the head is the sum of the amounts of one table, so a person checks a total against the lines above it (fund-income story 2). Alternative: one table in the order of the read, with a column Status.
10. **Totals and amounts with 8 decimals, and the rate of the method as sent.** Recommended: as an accrual of a fund charge; a figure cut to the cent could not be checked against the formula. Alternative: 2 decimals on the list and 8 on the page of a day.
11. **No count and no Dashboard line in this cut.** Recommended: the count of the item is defined once, by the cut that has the fund tax quarters. Whether an income that waits is in it is that cut's question. Alternative: a count of the funds whose income is behind, now.
12. **`netAmount` and `runId` are not shown.** Recommended: the net amount equals the taxable amount in this version (fund-income R18), and a valuation run has no page in this portal. Alternative: a figure Net amount beside Taxable amount.
13. **"Multi-rate PIE" stands on the tax page only, as the firm's statement.** Recommended: the row on Overview of a fund says "Tax settings from", so FU31 and its test keep refusing the word on the page of a fund. Alternative: change FU31 to allow the one phrase.
14. **A fund valuation of a day links to the income of that day, and back.** Recommended: the income rests on the rows of that valuation, and a person who checks one opens the other. It adds no call.

### Found at acceptance

- **"Exempt: other" is shorter than the words of the Back Office.** The Back Office offers "Exempt: other (name it in the note)". The words in brackets tell the person who classifies what to do, so a line of an income leaves them out.
- **A fund with a last PIE day reads as behind until the cut of the limits lands.** The server takes a last PIE day since 2026-12-29 and no page states one, so only a call of the API sets it. From the day after it the income stops and `valuedThrough` goes on, and the rule of this file calls that behind. [adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) (FL31) moves the bound to the earlier of the two days. This file does not change.

### Found while building

- **What a line is begins with the word of its kind**: "Holding: <symbol> <name>" and "Dividend: <symbol> <name>, ex day <exDay>", as "Expense: <fundExpenseName>" does. The first text gave a holding and a dividend of one Instrument the same words, and the table of the words named both kinds. The table of the lines is corrected.
- **A line with a status that has no words** has a table of its own under the word of the server, after the four, with the column Why (FI29).
- **"The income of a fund is worked out for a fund in NZD only."** is shown to both roles and for a Closed fund too: it is the reason and no action.
- **An empty day of the form is sent as `null`**, and the server refuses it at the field.
- **The filter Tax year is typed**, so it is sent once the typing stops. The other filters are sent at once.
- **After "Remove" the settings are read once more** and answer 404, which the page reads as no tax settings. The dialog stands outside the section, so a refusal stays readable when the fund, read again, has none.
- **The words of a grid value break anywhere**, as an id must. The row Tax on Overview of a fund has sentences, and keeps its words whole.

### Found while writing

- **The routes of MF8 are proxied today.** fund-income §8 says "Neither BFF proxies the routes of this slice; the portal spec of this item adds the prefixes." The allow-list of the Adviser Portal BFF matches by prefix, and `/managed-funds` has been on it since [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) S1 (`src/BffAdviserPortal/ApiProxy.cs`). No prefix is added. The sentence of §8 is corrected with the acceptance.
- **The nav marks Funds on every path under `/managed-funds/`.** `isCurrentNavItem` of `src/layouts/navGroups.ts` reads the start of the path only. FI2 needs a rule that a path can be taken from one item by another (point 2).
- **The word "PIE" is refused in every source of `features/managedFunds`** (FU31, `managedFundWords.test.ts`). So the pages of this cut are a feature of their own, and the row on Overview of a fund avoids the word (point 13).
- **The page of a fund valuation shows the link "Corporate action" to a ComplianceOfficer**, who has no route `/corporate-actions/:id` and no permission to read one, and sees `/forbidden` behind it. Read from `FundValuationPage.tsx` and `app/router.tsx`. This cut does not show the link to the role (FI25) and does not change the page of today.
- **The list item of a fund has no `state` of the tax settings and no `waitingFor`.** `/fund-tax` shows the day and does not say whether it has come; the tax page says it from `state`.
- **A TenantAdmin may classify an Instrument and has no page to do it** (point 6). Through the API a TenantAdmin can end the wait without the platform team.
- **`fund_tax_settings_ended` can reach the form of this cut**, although the form is offered for pending settings only, and pending settings cannot have ended (fund-limits R24). The form shows its `detail`.
- **A write of the tax settings makes an open form of the fund's details stale**, because it moves the `rowVersion` of the fund (fund-income R5). The form of the details already reads the fund again after a 409.
- **Nobody is told on 1 April.** The exemption rows lapse, and the income of a fund with an exempt Australian share waits (fund-income §11). In this cut a person learns it from `/fund-tax` or from the page of the fund, not from a count.

---

## Still open

- A count and a Dashboard line for an income that waits (point 11).
- A page of an Instrument in the Adviser Portal, with its tax attributes (point 6).
- A way for a firm to start its own valuation run after an Instrument is classified ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md), point 11).
- A day that is not complete: what a person does about it is the question of the tax of its quarter ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md)).

---

## Changes to other docs

Made when this file was accepted (2027-01-01). When it landed, the notes of those docs that said "not landed" were changed.

| Doc | Change |
| --- | --- |
| [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) | "Groups": the item Fund tax, third in Managed funds, with no count; a rule line for it; the numbers of items of a TenantAdmin (35, and 32) and of a ComplianceOfficer (13). "The current item": the row for `/managed-funds/:id/tax`. NG1, NG2, NG6. History row |
| [adviser-portal-page-structure.md](adviser-portal-page-structure.md) | Routes: the routes of this file. A new rule after PS37: the tax of a fund is a page of its own with the tabs Overview and Income, and the order of the tabs to come. History row |
| [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) | Overview: the section "Tax, fund update and limits" and its row Tax. The page of a fund valuation: the link to the income of the day. "On every route under `/managed-funds` the nav item Funds is current": but for the tax of a fund. "Still open": the income of the fund is this file. History row |
| [adviser-portal.md](adviser-portal.md) | Routes: the routes of this file |
| [README.md](README.md) | The row of this file |
| [features/fund-income.md](../features/fund-income.md) | §8: the prefix was on the allow-list already. §8.2 and §9: the pages are this file. §9.1: the seed is rich-seed-fund-tax. History row |
| [features/instrument-tax-attributes.md](../features/instrument-tax-attributes.md) | "Still open": the notice of this file names who classifies. History row |
| [features/compliance-role.md](../features/compliance-role.md) | R23: `/fund-tax`, the routes of the tax of a fund and the nav item for the role. History row |
| [features/bff-adviser-portal.md](../features/bff-adviser-portal.md) | None. The prefix `/managed-funds` covers the calls |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | §9.1: the row of this file, accepted |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

| Date | Change |
| --- | --- |
| 2026-12-29 | Written, for review. Fourteen points wait for confirmation |
| 2027-01-01 | Accepted. The fourteen points confirmed as recommended; "Changes to other docs" made. "Found at acceptance" added: the words of one treatment, and a fund with a last PIE day. Landed 2027-01-01 |
| 2027-01-01 | Landed. "Found while building" added; the words of a line of a holding and of a dividend. No row changed |
| 2027-01-01 | [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) accepted: three tabs more on the tax of a fund; "Attributed through" and the open quarters on its Overview, on the page Fund tax and on Overview of a fund; the count of the nav item. No row of this file changed. Landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) accepted: the sixth tab; the section IRD number of the fund on Overview; FI32, where the names of Inland Revenue's layout stand. Landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-update.md](adviser-portal-fund-update.md) accepted: "The nav item", the item Fund updates is also an Adviser's; the second row of the section "Tax, fund update and limits". No row of this file changed. Landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) accepted: the section Last PIE day on Overview, the line under the header, the bound of an income that is behind, the sentence on `/fund-tax` and the one of "Remove"; FI32, where the words of a last PIE day stand. Landed 2027-01-01 |
| 2027-01-02 | "The notice" and FI33: the dividends that no income of a fund with a last PIE day counted ([features/fund-income.md](../features/fund-income.md) R28) |
