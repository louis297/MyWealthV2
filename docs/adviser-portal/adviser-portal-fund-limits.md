---
title: "Adviser Portal — Managed funds: the limits of a fund"
status: accepted
language: en
created: 2026-12-29
updated: 2027-01-01
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal.md
  - adviser-portal-managed-funds.md
  - adviser-portal-fund-income.md
  - adviser-portal-fund-tax.md
  - adviser-portal-fund-tax-statements.md
  - adviser-portal-fund-update.md
  - adviser-portal-page-structure.md
  - adviser-portal-nav-groups.md
  - adviser-portal-dashboard-work-first.md
  - adviser-portal-reports.md
  - adviser-portal-page-pass.md
  - ../roadmaps/managed-fund-roadmap.md
  - ../features/fund-limits.md
  - ../features/fund-income.md
  - ../features/fund-update.md
  - ../features/managed-funds.md
  - ../features/reports.md
  - ../features/compliance-role.md
  - ../features/rich-seed-fund-tax.md
  - ../backoffice/back-office-fund-tax.md
  - ../glossary.md
---

# Adviser Portal — Managed funds: the limits of a fund

Portal cut for the limits of a managed fund. It is the sixth of the nine specs of §9.1 of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md), the pages that the order still owes, and it draws the item **MF12**. It consumes [features/fund-limits.md](../features/fund-limits.md), accepted and landed on 2026-12-29. Backend contracts live in that Feature Spec. This file owns the page scope, the field bindings, the words and the acceptance rows `FL` in the Adviser Portal.

It adds the nav item **Fund limits** with a count, and its landing page; the page **the limits of a fund**, with the tabs Breaches, Checks and PIE requirements; the page of one limit breach with its assessments, and the forms to record, end, withdraw and assess a breach; the page of the check of one day; the section **Last PIE day** on the tax page of a fund; the form of the Limit Breach Report; one row on the tab Overview of the page of a fund; and one line on the Dashboard.

It needs **no server change**. Its routes are under `/managed-funds` and `/reports`, which the BFF of this portal proxies today ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) S1). The seed is [features/rich-seed-fund-tax.md](../features/rich-seed-fund-tax.md). The pages are proved with fixtures.

**Status is `accepted`** (2027-01-01), landed 2027-01-01. Its sixteen points were confirmed as recommended ("Points confirmed"). What building it found is in "Found while building". It was built after [adviser-portal-fund-income.md](adviser-portal-fund-income.md), which opened the tax page of a fund and the section "Tax, fund update and limits", and after [adviser-portal-fund-update.md](adviser-portal-fund-update.md), which has the form of a target investment mix with its ranges. Both have landed.

Nothing on a page of this cut says that a fund is a PIE or has stopped being one, that a fund which reads inside its limits meets its investment policy or the Income Tax Act, that a breach is or is not material in law, or that a document is the report an Act asks for (fund-limits R7, R23; roadmap P9). A page says what the platform measured, and what a person of the firm recorded, assessed or stated.

Backend prerequisites (landed): the routes of fund-limits §8 under `/managed-funds`; `limitsCheckedThrough`, `openLimitBreaches`, `unassessedLimitBreaches` and `multiRatePieTo` on the fund item and the list item, and `pieRequirements` on the fund item (fund-limits R34); `multiRatePieTo`, `lastDayStatedBy`, `lastDayStatedAt` and `ended` on the item of the tax settings ([fund-income.md](../features/fund-income.md) R28); `min` and `max` on a row of `targetInvestmentMix` ([fund-update.md](../features/fund-update.md) R46); the catalog report `limit-breach-report` (fund-limits R26).

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- The nav item **Fund limits** (`/fund-limits`), fifth in the group Managed funds, with a count for a TenantAdmin, and the landing page of the funds.
- The page **the limits of a fund** (`/managed-funds/:id/limits`): its header and the tabs Breaches, Checks and PIE requirements.
- The list of the breaches with its filters; the page of one breach with its assessments.
- The forms **Record a breach** and **Assess**; the dialogs **End** and **Withdraw**.
- The list of the checks; the page of the check of one day with its lines and the investors at 5% or more.
- The ranges of today, read only, with a link to the form that owns them.
- The quarter ends of a PIE.
- The section **Last PIE day** on the tab Overview of the tax page of a fund, with its two dialogs, and what the tax pages show once a last PIE day is stated.
- The form of the Limit Breach Report on the Reports page.
- The row "Limits" on the tab Overview of the page of a fund, and the line "Limit breaches" in the Dashboard panel "Waiting for someone".
- A ComplianceOfficer reads every page of this cut and sees no action.

**Out**

- The form of a target investment mix, with `min` and `max`: [adviser-portal-fund-update.md](adviser-portal-fund-update.md), tab Target mix. This cut shows the ranges and links to it.
- The tax settings themselves, and the rest of the tax page: [adviser-portal-fund-income.md](adviser-portal-fund-income.md) and the two specs after it.
- A warning on an order, an application or a redemption of a fund that is outside a range. A breach stops nothing (fund-limits R14).
- An email or any message outside the portal when a breach opens (fund-limits §2).
- A count of working days, and a day by which a report is due (fund-limits R19).
- A report of one breach, and sending a report to anyone (fund-limits §2).
- What a SystemAdmin reads: [back-office-fund-tax.md](../backoffice/back-office-fund-tax.md).
- An Adviser and a Customer on any page of this cut (fund-limits R1).

---

## Routes

Routes in **bold** are new.

| Path | Who | Notes |
| --- | --- | --- |
| **`/fund-limits`** | TenantAdmin, ComplianceOfficer | The funds of the firm, with the state of their limits |
| **`/managed-funds/:id/limits`** | TenantAdmin, ComplianceOfficer | The limits of a fund, tab Breaches |
| **`/managed-funds/:id/limits/breaches/new`** | TenantAdmin | The form "Record a breach" |
| **`/managed-funds/:id/limits/breaches/:breachId`** | TenantAdmin, ComplianceOfficer | The page of a breach, under the tab Breaches |
| **`/managed-funds/:id/limits/breaches/:breachId/assess`** | TenantAdmin | The form of an assessment |
| **`/managed-funds/:id/limits/checks`** | TenantAdmin, ComplianceOfficer | Tab Checks |
| **`/managed-funds/:id/limits/checks/:date`** | TenantAdmin, ComplianceOfficer | The check of one day, under the tab Checks |
| **`/managed-funds/:id/limits/pie-requirements`** | TenantAdmin, ComplianceOfficer | Tab PIE requirements |
| `/managed-funds/:id/tax` | as it is | The section Last PIE day |
| `/managed-funds/:id`, `/reports`, `/dashboard` | as they are | The row "Limits"; the form of the report; the line "Limit breaches" |

- The limits of a fund are a page of their own by page structure PS1 to PS8: one header, page tabs, each tab a route, the first tab at the address of the page. It is not a tab of the page of a fund, which keeps its seven (PS37).
- On `/fund-limits` and on every route under `/managed-funds/:id/limits` the nav item **Fund limits** is current, and the item Funds is not.
- An Adviser who opens a route of this cut sees `/forbidden`, and no call of this cut is sent for an Adviser. `/fund-limits` is added to the paths a sign-in may return to; the others are under `/managed-funds`, which is one already.
- "May write" in this file means a TenantAdmin. A ComplianceOfficer reads.

---

## Calls

`F` stands for `/managed-funds/{id}`.

| Call | When | Notes |
| --- | --- | --- |
| `GET /managed-funds?enabledOnly=true&pageSize=100` | The shell and the Dashboard, for a TenantAdmin | The call of the count of Funds, sent once. The count of this cut is read from it |
| `GET /managed-funds?page=&pageSize=20`, with `enabledOnly=true` unless "Show closed funds" is ticked | The landing page | |
| `GET F` | The header of the limits page, on every tab; the row "Limits" | |
| `GET F/limit-breaches?status=&group=&source=&assessed=&from=&to=&page=&pageSize=20` | Tab Breaches | |
| `GET F/limit-breaches/{breachId}` | The page of a breach; the form of an assessment | |
| `POST F/limit-breaches` | "Record a breach" | `{ group, title, description, firstDay }` |
| `POST F/limit-breaches/{breachId}/end`, `/withdraw` | The two dialogs | `{ lastDay, rowVersion }`; `{ reason, rowVersion }`, with the `rowVersion` of the breach |
| `POST F/limit-breaches/{breachId}/assessments` | "Save the assessment" | The eight fields. No `rowVersion` |
| `GET F/limit-checks?from=&to=&outsideOnly=&page=&pageSize=20` | Tab Checks | |
| `GET F/limit-checks/{date}` | The check of a day | |
| `GET F/pie-requirements?page=&pageSize=20` | Tab PIE requirements | |
| `GET F/tax-settings` | The section Last PIE day | The read of the header of the tax page, which gives it to the tab; this cut sends no second one |
| `PUT F/tax-settings/last-day` | The two dialogs of the last PIE day | `{ multiRatePieTo, rowVersion }`, with the `rowVersion` of the tax settings; `null` takes the day away |
| `GET /managed-funds?pageSize=100` | The form of the report; a row of the report in History | Open and Closed funds |
| `POST /reports/request` | "Generate now" | `{ reportId, parameters: { managedFundId, quarterEnd } }` |

A tab reads what it shows (PS5): the tab Breaches sends no read of a check, and the tab Checks no read of a breach.

---

## Dates, amounts and words

- Every date of a fund is a UTC date, and a page says so once, under the header: "Every date on this page is a UTC date." A time (`foundAt`, the `at` of an assessment or of a withdrawal, `lastDayStatedAt`) is shown as the portal shows any instant.
- `measured`, `firstMeasured`, `lastMeasured` and `peakMeasured` are shown as the server sent them, by the kind of the limit: a share of the assets with 2 decimals and "%", a number of investors with none, a share of the units with 4 decimals and "%".
- `min` and `max` are whole numbers. A range reads "<min>% to <max>%" with both ends, "At least <min>" with `min` only, and "At most <max>%" with `max` only. The numbers of the two investor limits are those of the read: no page holds a 20 of its own.
- `largestInvestorPercent` and the `percent` of an investor are shown with 4 decimals and "%"; `unknownPercent` with 2. A number of units is shown with the decimals it has, at least 4. `mixTotal` and `netAssetValueOnFirstDay` are shown in the base currency with its decimal places.
- `days` is the server's figure, in calendar days: "<days> day(s)". The portal counts no day and no working day.
- The portal works out nothing: no distance from a range, no share, no number of days, no state of a quarter end. The one sum of this cut is the count of the nav, which adds whole numbers that the server counted ("The count and the Dashboard").
- The words are those of the glossary: **fund limit**, **fund limit check** or **check**, **limit breach** or **breach**, **assessment**, **PIE requirement**, **last PIE day**. A page never says "break" for a breach. An **investor**, on these pages, is a Customer with the units of every Account of that Customer added (fund-limits R3).

| Value | Shown as |
| --- | --- |
| Group: `InvestmentPolicy`, `PieRequirement` | "Investment policy limit", "PIE requirement" |
| Source: `Measured`, `Recorded` | "Measured by the platform", "Recorded by a person" |
| Kind `MixRange` | "<category>, share of the assets", with the words of the asset category that the portal has (`assetCategoryLabel`): "Cash and cash equivalents", "New Zealand fixed interest", "International fixed interest", "Australasian equities", "International equities", "Listed property", "Unlisted property", "Commodities", "Other" |
| Kind `MinimumInvestors`, `MaximumInvestorInterest` | "Number of investors", "Largest investor, share of the units" |
| A recorded breach, which has no kind | Its `title` |
| Status of a breach: `Open`, `Ended`, `Withdrawn` | "Open", "Ended", "Withdrawn" |
| End reason `BackInside` | "A check read the limit inside its range again." |
| End reason `LimitRemoved` | For `MixRange`: "The target investment mix has no range for this category any more." For the two investor kinds: "The fund is not checked against this requirement any more: its last PIE day has passed." |
| End reason `ByPerson` | "Ended by a person." |
| Status of a line: `Inside`, `Outside`, `NotChecked` | "Inside", "Outside", "Not checked" |
| Reason `ValuationIncomplete` | "The fund valuation of this day leaves something out, so a share would be of the wrong whole." |
| Reason `NoAssets` | "The assets of the fund came to 0 or less on this day." |
| Reason `NoUnits` | "No unit was on issue at the end of this day." |
| A check with `complete` `false` | "A limit could not be checked" |
| Outcome: `Material`, `NotMaterial` | "Assessed as material", "Assessed as not material" |
| Outcome: `RequirementNotMet`, `ExceptionApplies` | "Assessed: the requirement was not met", "Assessed: an exception applies" |
| A breach with `assessed` `false` that is not `Withdrawn` | "Not assessed" |
| State of a requirement or of a quarter end: `Met` | "Inside" |
| `NotChecked` | "Not checked" |
| `Excepted` | "Failed; assessed: an exception applies" |
| `Disregarded` | "Failed, in a disregarded quarter" |
| `FirstQuarter` | "Failed on this quarter end. The next quarter end is <remedyBy>." (on a quarter end as a whole, without the second sentence) |
| `NotRemedied` | "Failed on this quarter end and on the one before" |
| A quarter end with `disregarded` `true` | "Disregarded quarter" |
| Tax settings with `ended` `true` | "Ended: the last PIE day has passed." |
| `kind` of a large investor: `Individual`, `Company`, `Trust`; `null` | The words the due diligence pages have (`holderKindLabel`); "No due diligence record" |

"Failed" is the word of fund-limits R21: the check of the quarter end read the requirement `Outside`, or a person recorded a breach that was open on that day. The tab that uses the word says so.

Tones, by the rule of [adviser-portal-page-pass.md](adviser-portal-page-pass.md), "Tones":

| Status | Tone |
| --- | --- |
| A breach `Open`; a line `Outside`; "Not assessed"; a state `FirstQuarter` or `NotRemedied` | `attention` |
| A breach `Ended` or `Withdrawn`; a line `Inside` or `NotChecked`; every outcome; the states `Met`, `NotChecked`, `Excepted` and `Disregarded` | `neutral` |

No status of this cut has the tone `done`: "Inside" is what a check measured, and no good state of the fund (point 10).

---

## The nav item and the landing page

`/fund-limits`. Title "Fund limits". Under it: "Every date on this page is a UTC date." and "The platform checks the limits of a fund for each day, two days after it at the earliest. A breach stops nothing."

A table from the list call, in the order of the read:

| Column | Shows |
| --- | --- |
| Fund | `name`, a link to `/managed-funds/:id/limits` |
| Status | The status of the fund |
| Checked through | `limitsCheckedThrough`; "No unit" when `unit` is `null`; else "Not checked yet" |
| Open breaches | `openLimitBreaches` |
| Not assessed | `unassessedLimitBreaches`; above 0, in the tone of something that waits, a link to `/managed-funds/:id/limits?assessed=false`, which lists those breaches: the list opens without the withdrawn ones |
| Stated as a multi-rate PIE | "From <multiRatePieFrom>", with "through <multiRatePieTo>" when it is not `null`; "No tax settings" when `multiRatePieFrom` is `null` |

A checkbox "Show closed funds", off to start, and a pager, as the list of the funds has them. With no fund: "Your firm has no managed fund." The page has no action for any role, and no redirect when the firm has one fund. The list item has no `pieRequirements`, so the page shows no state of a quarter end (point 4).

---

## The limits of a fund

### The header

On every tab, from `GET F`:

- The title "Limits of <name>", and the link "The fund" to `/managed-funds/:id`.
- A line with the base currency and the status of the fund.
- "Checked through <limitsCheckedThrough>"; "Not checked yet" for a fund with a unit and `null`; "Not checked: this fund has no unit." for a fund with no unit.
- "<openLimitBreaches> breach(es) open, <unassessedLimitBreaches> not assessed." The second part is in the tone of something that waits when its number is above 0, and is then a link to the tab Breaches with `assessed=false`.
- For a fund whose `pieRequirements` is not `null`: "PIE requirements on <pieRequirements.quarterEnd>: <the words of its state>", a link to the tab PIE requirements.
- For a fund whose `multiRatePieTo` is not `null`: "Last PIE day <multiRatePieTo>", a link to `/managed-funds/:id/tax`.
- "Every date on this page is a UTC date."

The header has no action. The tabs, in this order: **Breaches** (`/managed-funds/:id/limits`), **Checks** (`…/limits/checks`), **PIE requirements** (`…/limits/pie-requirements`). Every tab is shown for every fund and for both roles, as the tabs of the tax page are: a fund with nothing for a tab shows a sentence in the place of its content (point 5). The page of a breach, the two forms and the page of a day stand under their tab and keep the header and the tabs. A fund that is not found shows "Not found".

### Breaches

Over the list, two sentences:

- "A breach is the stretch of days on which the platform measured a limit outside its range, or a breach that a person of your firm recorded. A breach stops nothing: no order, application, redemption or price is refused or held because of one."
- "The platform measures the ranges of the target investment mix, the number of investors and the largest investor's share of the units. Every other limit is your firm's to watch."

A table from the list call, in the order of the read (`Open` first, then the latest first day first):

| Column | Shows |
| --- | --- |
| Limit | The words of the kind, or the `title`, as a link to the page of the breach; under it the words of the source |
| Group | The words of the group |
| Status | The words of the status |
| First day, Last day | `firstDay`; `lastDay`, or "Not ended" when it is `null` on an `Open` breach |
| Days | `days`; empty when it is `null` |
| Measured | For a measured breach: "First <firstMeasured>, furthest <peakMeasured>, last <lastMeasured>", and under it "Range <range>" |
| Assessment | The words of `outcome`, with "aware on <awareOn>" under them; "Not assessed" for a breach with `assessed` `false` that is not `Withdrawn`; empty for a `Withdrawn` breach with none |

Filters, kept in the address with the page: **Status** ("Open and ended", which is selected and sends `status=Open,Ended`; "Open"; "Ended"; "Withdrawn"; "All", which sends none); **Group**; **Source**; **Assessment** ("All", "Not assessed" → `assessed=false`, "Assessed" → `assessed=true`); **From** and **To**, under which stands "Breaches that were outside on a day of this period." A pager. With no row and no filter changed: "This fund has no breach." With a filter that finds nothing: "No breach is in this filter."

For a TenantAdmin, on an Open or a Closed fund: "Record a breach"; and the link "Limit Breach Report", which opens `/reports`. A ComplianceOfficer sees neither.

### The page of a breach

`/managed-funds/:id/limits/breaches/:breachId`. A heading with the words of the limit and the status. Then a grid:

| Label | Value |
| --- | --- |
| Group, Source | Their words |
| Status | The words of the status, and for an `Ended` breach the sentence of `endReason` |
| First day | `firstDay`; for a measured breach a link to the check of that day |
| Last day | `lastDay`, for a measured breach a link to the check of that day. On an `Open` measured breach: "<lastDay>, the last day a check read it outside". On an `Open` recorded breach: "Not ended" |
| Days | `days`, with "Calendar days. A day that could not be checked is not counted." under it |
| Found | For a measured breach: "The check that found it was stored <foundAt>." For a recorded one: "Recorded by <recordedBy.name>, <foundAt>" |
| Net asset value on the first day | `netAssetValueOnFirstDay` with `currency`, or "Not available" |
| Range on the first day | The range of `min` and `max` (measured only) |
| Measured | "First <firstMeasured>", "Furthest from the range <peakMeasured>", "Last <lastMeasured>" (measured only) |
| Title, Description | `title`, `description` (recorded only) |

- An `Open` measured breach carries: "The platform ends this breach when a check reads the limit inside its range. No person ends it."
- A `Withdrawn` breach carries: "Withdrawn by <withdrawn.by.name>, <withdrawn.at>: <withdrawn.reason>" and "A withdrawn breach is in no count, on no quarter end and in no report."

**Assessments.** Over them: "An assessment is your firm's statement about this breach. Each one is kept beside every later one and is never changed. The platform reports nothing to anyone: what your firm reports to a supervisor or to a regulator, it sends itself."

The assessments of `assessments`, the newest first, the one with `current` `true` marked "Current". Each shows: the words of the outcome; "Aware on <awareOn>"; Cause; Reason; Steps to correct, Steps against a recurrence and Time frame for steps not yet taken, each "Not stated" when `null`; "Reported outside the platform on <reportedOn>" when it is not `null`; and "<by.name>, <at>". With none, on a breach that is not `Withdrawn`: "Not assessed.", in the tone of something that waits.

**Actions**, for a TenantAdmin, on an Open or a Closed fund:

| Action | Shown when | What it does |
| --- | --- | --- |
| "Assess", or "Assess again" on a breach with an assessment | `status` is not `Withdrawn` | Opens the form of an assessment |
| "End" | `source` is `Recorded` and `status` is `Open` | A dialog: Last day (a date from `firstDay` to today). "The breach is ended with this last day. It can still be assessed, and withdrawn." Sends `end` with `lastDay` and `rowVersion` |
| "Withdraw" | `source` is `Recorded` and `status` is `Open` or `Ended` | A dialog: a reason (required, at most 500 characters). "Withdraw a breach that was recorded by mistake. It is kept with your reason, and from then on it is in no count, on no quarter end and in no report. This cannot be undone." Sends `withdraw` with `reason` and `rowVersion` |

On a measured breach, in the place of "End" and "Withdraw": "The platform measured this breach. A check ends it, and it cannot be withdrawn." A 400 at `LastDay` or `Reason` is shown at its field, and one under the empty key (`The breach is not open.`, `The breach is withdrawn.`) over the buttons of the dialog. After a 409 `stale_row_version` the dialog closes, the page reads the breach again and says "Another person changed this breach. Check it and try again." After a 204 the page reads the breach and the fund again. A breach that is not found shows "Not found" and the link to the tab.

### Record a breach

`/managed-funds/:id/limits/breaches/new`. Over the fields: "Record a breach of a limit that the platform does not measure. The platform measures the ranges of the target investment mix, the number of investors and the largest investor's share of the units, and nothing else."

| Field | Sends | Notes |
| --- | --- | --- |
| Group | `group` | Two choices: "A limit of the investment policy" (`InvestmentPolicy`), "A requirement of a PIE" (`PieRequirement`). None is chosen to start |
| Title | `title` | 1 to 200 characters |
| Description | `description` | 1 to 2,000 characters |
| First day | `firstDay` | A date from the start day of the fund to today |

Under Group: "A breach of an investment policy limit is printed in the Limit Breach Report of each quarter it was open in. A breach of a PIE requirement is listed on each quarter end it was open on." Over the button: "The breach is open until a person ends it. It can be withdrawn, and never deleted." "Save" sends the four fields and opens the page of the new breach. A 400 is shown at its field. The form is offered for a fund with no unit and for a Closed fund, as the server takes it (fund-limits R17).

### Assess a breach

`/managed-funds/:id/limits/breaches/:breachId/assess`. Over the fields, read only, what the platform gives for the judgement: the words of the limit, the first day, the last day, the days, the three measures against the range, and the net asset value on the first day. Under it: "The platform gives these figures and no threshold. What the breach is, your firm says."

| Field | Sends | The server needs it | Notes |
| --- | --- | --- | --- |
| Outcome | `outcome` | Always | The two of the group of the breach. `InvestmentPolicy`: "Material" (`Material`), "Not material" (`NotMaterial`). `PieRequirement`: "The requirement was not met" (`RequirementNotMet`), "An exception applies" (`ExceptionApplies`) |
| The day your firm became aware | `awareOn` | Always | A date from `firstDay` to today. Under it: "It may be before the day the platform found the breach." |
| What caused the breach | `cause` | Always | 1 to 2,000 characters |
| Why the outcome is what it is | `reason` | Always | 1 to 2,000 characters. The label follows the outcome: "Why the breach is material", "Why the breach is not material", "Why the requirement was not met", "Which exception applies, and why" |
| Steps to correct | `correctionSteps` | Never | At most 2,000 characters |
| Steps against a recurrence | `preventionSteps` | Never | At most 2,000 characters |
| Time frame for steps not yet taken | `timeframe` | Never | At most 500 characters |
| Reported outside the platform on | `reportedOn` | Never | A date from `awareOn` to today. Under it: "The day your firm reported the breach to someone outside. The platform reports nothing." |

- A field that is left empty and that the server does not need is sent as `null`.
- With the outcome `Material`, under the three fields of steps: "The Limit Breach Report prints these three for a breach assessed as material, and "Not stated" for one left empty." With `NotMaterial`, under the reason: "The Limit Breach Report prints this reason in its table of the other breaches."
- With the outcome `ExceptionApplies`, under the outcome: "With this your firm states that the Income Tax Act does not count this failure, for a reason that the platform does not apply. A quarter end then reads the requirement as "Failed; assessed: an exception applies", and it starts no count of two quarter ends."
- "Assess again" starts with the values of the current assessment (point 7).
- Over the button: "This adds an assessment. The earlier ones stay as they are, and this one becomes the current one. An assessment changes no check and no breach, ends nothing and sends nothing."

"Save the assessment" sends the eight fields and opens the page of the breach. A 400 is shown at its field (`Outcome`, `AwareOn`, `ReportedOn`, `Cause`, `Reason`, `CorrectionSteps`, `PreventionSteps`, `Timeframe`), and one under the empty key (`The breach is withdrawn.`) over the button. The call takes no `rowVersion`, so it has no 409: two people who assess at the same time are both kept, and the later is the current one. The form opened on a `Withdrawn` breach goes to the page of the breach.

### Checks

`/managed-funds/:id/limits/checks`. For a fund with no unit: "This fund has no unit, so its limits are not checked. A breach can still be recorded."

**The ranges of today**, from `targetInvestmentMix` of the fund: a table of its rows, Category, Target (`percent`%) and Range (the range of `min` and `max`, or "No range"), and the link "Target mix" to `/managed-funds/:id/fund-updates/target-mix`. Under it: "A range is stated on a row of the target investment mix, for a day to come. Only a row with a range is checked." With `null`: "This fund has no target investment mix, so no range is checked." This cut has no form of a range.

**The checks**, a table from the list call, newest day first:

| Column | Shows |
| --- | --- |
| Day | `date`, a link to the page of the day |
| Limits | `lineCount`, or "No limit" for 0 |
| Outside | `outsideCount`, in the tone `attention` when above 0 |
| Not checked | `notCheckedCount` |
| Units on issue | `unitsOnIssue` |
| Investors | `investorCount` |
| Largest investor | `largestInvestorPercent`%, or empty for `null` |
| In no category | `unknownPercent`%, or empty for `null` |

Filters, in the address: From, To, and "Only days with a limit outside" (`outsideOnly=true`). A pager. With no row: "No day is checked yet. A day is checked when it is dealt, two days after it at the earliest." With a filter that finds nothing: "No day is in this filter." Under the table: "A check is stored once and is never worked out again. A late booking, a new asset category of an Instrument and a change of the target mix or of the tax settings do not reach a stored check."

### The check of a day

`/managed-funds/:id/limits/checks/:date`. A heading with the day. The links "Day before" and "Day after" open the neighbouring days; the first is not shown on the start day of the fund, the second not on the day of `limitsCheckedThrough`. Then a grid:

| Label | Value |
| --- | --- |
| Units on issue | `unitsOnIssue` |
| Investors | `investorCount` |
| Largest investor | `largestInvestorPercent`%, or "No unit on issue" |
| Investors with 5% or more | `investorsAtFivePercent` |
| Assets measured | `mixTotal`, a link to the fund valuation of the day; "No mix was worked out" for `null` |
| In no category | `unknownPercent`%; empty for `null` |
| Target mix read | "From <targetMix.effectiveFrom>", or "The first target mix" when `effectiveFrom` is `null`, a link to the tab Target mix; "None" when `targetMix` is `null` |

When `complete` is `false`: "A limit of this day could not be checked. A breach that was open stays as it was."

**Lines**, a table of `lines` in the order of the read:

| Column | Shows |
| --- | --- |
| Limit | The words of the kind |
| Group | The words of the group |
| Measured | `measured`; empty on a line that is `NotChecked` |
| Range | The range of `min` and `max` |
| Status | The words of the status; on `NotChecked`, the sentence of `reason` under them |
| Breach | The link "Breach" to `…/limits/breaches/:breachId`, when `breachId` is not `null` |

- With no line: "No limit was checked on this day: the target investment mix had no range, and the fund was not stated as a multi-rate PIE on it." This is what every check of a fund with no target mix and no tax settings shows.
- When `unknownPercent` is above 0: "<unknownPercent>% of the assets is in no asset category. A line can read Inside while the fund holds something that nobody categorised."
- Under the lines: "A check that reads Inside on every line is no statement that the fund meets its investment policy or the Income Tax Act. The platform measures these lines and nothing else."

**Investors with 5% or more**, a table of `largeInvestors` in the order of the read: Customer (`customerName`, a link to `/customers/:customerId`), Kind, Units, Share (`percent`%). Over it: "Worked out now from the unit register at the end of this day, with each name as it is today. The units of a Customer are added over every Account. The platform does not combine investors who are associated: that is your firm's to check." With none: "No investor held 5% or more."

A day with no check (404) shows "This day is not checked." and the link to the tab.

### PIE requirements

`/managed-funds/:id/limits/pie-requirements`. Over the list:

- "For each quarter end since the day from which your firm states this fund as a multi-rate PIE, the platform shows what the check of that day read for two requirements: the number of investors, and the largest investor's share of the units. It measures no other requirement, applies no exception and combines no associated investors. A breach of a PIE requirement that a person recorded is listed on each quarter end it was open on."
- ""Failed" means that the check of the quarter end read the requirement outside its range, or that a recorded breach was open on that day."
- "This page changes nothing. A quarter end that reads "Failed on this quarter end and on the one before" changes no tax settings, stops no income and no tax, and tells nobody. Whether the fund is still a PIE, and from which day, your firm decides. When it has decided, a TenantAdmin states the last PIE day.", with the link "Tax settings" to `/managed-funds/:id/tax`.
- "A later assessment can change what a past quarter end reads. The page shows what your firm says now."

From the read, the latest quarter end first, one block for each: "Quarter end <quarterEnd>", "Quarter from <quarterStart>", the words of its `state`, and "Disregarded quarter" when `disregarded` is `true`, with "It starts within six months and a day of the day from which the fund is stated as a multi-rate PIE. A failure on its last day starts no count." under it. In the block, the link "Check of <quarterEnd>" and a table of `requirements`:

| Column | Shows |
| --- | --- |
| Requirement | The words of `kind`; for a row with `kind` `null`, its `title` with "Recorded by a person" under it |
| Measured | `measured` and the range of `min` and `max`; empty for a recorded breach |
| Check | The words of `status`; empty for a recorded breach |
| Assessment | The words of `outcome`; "Not assessed" for a row with a `breachId` and no `outcome`; else empty |
| State | The words of `state`, with `remedyBy` for `FirstQuarter` |
| Breach | The link "Breach", when `breachId` is not `null` |

A pager. With no quarter end: "No quarter end of this fund is checked yet.", and for a fund whose `multiRatePieFrom` is after today, "Your firm states it as a multi-rate PIE from <multiRatePieFrom>." The tab has no action for any role.

For a fund with no tax settings (`multiRatePieFrom` of the fund is `null`) the tab sends no read and shows, in the place of all of the above: "This fund has no tax settings, so the platform checks no requirement of a PIE for it. Every check still counts its investors and its largest investor.", with the link "Checks".

---

## The last PIE day

A section **Last PIE day** on the tab Overview of the tax page of a fund (`/managed-funds/:id/tax`, [adviser-portal-fund-income.md](adviser-portal-fund-income.md)), last on the tab, under the section Tax settings and the section of the IRD number of [adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) where that cut has landed, from the tax settings that the header of that page reads. It is shown for a fund that has tax settings, pending or in effect.

- With `multiRatePieTo` `null`: "No last PIE day is stated: the income and the tax of the fund have no last day."
- With a day: "Last PIE day: <multiRatePieTo>", and "Stated by <lastDayStatedBy.name>, <lastDayStatedAt>". While `ended` is `false`: "Until that day has passed it can be changed or taken away."
- With `ended` `true`: "Ended: the last PIE day has passed. The tax settings of this fund cannot be written again, and the platform has no way to state this fund as a multi-rate PIE again. The IRD number can still be changed."
- Under it, always: "The platform never writes this day. No check, breach or quarter end ends the tax of a fund."

**Actions**, for a TenantAdmin of an Open fund, while `ended` is `false`:

| Action | Shown when | Dialog |
| --- | --- | --- |
| "State the last PIE day" | `multiRatePieTo` is `null` | The field Last PIE day and the sentences below. Sends `{ multiRatePieTo, rowVersion }` |
| "Change the last PIE day" | `multiRatePieTo` is not `null` | The same dialog. Sends the new day |
| "Take the last PIE day away" | `multiRatePieTo` is not `null` | No field. "The fund is stated as a multi-rate PIE with no last day again. Its income and its tax go on as before." Sends `{ multiRatePieTo: null, rowVersion }` |

The field **Last PIE day** is a date that offers no day before today and none before `multiRatePieFrom`. The dialog of the first two actions says, as a list:

- "With this day your firm states that <fund name> is a multi-rate PIE through that day, and not after it."
- "The income of the fund and its attribution to the unit holders are worked out through that day, and for no day after it."
- "The last tax quarter of the fund ends on that day. It is worked out, released and applied as any quarter, and no quarter follows it."
- "The tax year that holds that day is final when that last quarter is applied. Its statements and its files wait for it."
- "From the day after, the platform checks no investor requirement, and the open breaches of the two requirements are ended."
- "A fund update of a later quarter counts no tax after that day, and says so in a note."
- "The fund is valued, priced, dealt in and charged as before. The platform tells no unit holder and nobody outside, and works out nothing else that the Act may ask of a fund that stops being a PIE."
- "**What cannot be undone:** until that day has passed you can change it or take it away. Once it has passed it stays, the tax settings cannot be written again, and the fund cannot be stated as a multi-rate PIE again on the platform."

Each refusal of fund-limits R24:

| Answer | What the page does |
| --- | --- |
| 400 `errors.MultiRatePieTo` (`MultiRatePieTo cannot be before today (UTC).`, `MultiRatePieTo cannot be before MultiRatePieFrom.`, or no day in the body) | Shown at the field. The dialog sends no body without `multiRatePieTo` |
| 400 under the empty key (`The fund is closed.`) | Shown over the buttons. The actions are not offered on a Closed fund |
| 404, no tax settings | The dialog closes and the page reads the fund and its settings again; the section is then not shown |
| 409 `fund_tax_settings_ended` | Its `detail` is shown in the dialog, and the page reads the settings again; the actions are then gone |
| 409 `stale_row_version` | The dialog closes, the page reads the settings again and says "Another person changed the tax settings. Check them and try again." |

After a 204 the page reads the tax settings and the fund again, as after every write of the tax settings. A ComplianceOfficer reads the section and sees no action.

### What the tax pages show with a last PIE day

[adviser-portal-fund-income.md](adviser-portal-fund-income.md) leaves to this cut what its pages show once a last PIE day is stated. Each is read from `multiRatePieTo` of the fund item or of its list item.

- **Under the header of the tax page**, on every tab, for both roles, as plain text: "Your firm states this fund as a multi-rate PIE through <multiRatePieTo>. No income is worked out for a later day."
- **An income that is behind.** That file reads the income of a fund as behind when `incomeThrough` is `null` or before `valuedThrough`. For a fund with a last PIE day the bound is the earlier of `valuedThrough` and `multiRatePieTo`: a fund whose `incomeThrough` is its `multiRatePieTo` is not behind, however far it is valued. This holds for the sentence on `/fund-tax`, the notice of the tax page and the row Tax on Overview of the fund. Without it each would say for ever that the income is behind.
- **The page `/fund-tax`** gains, under the name of a fund whose `multiRatePieTo` is not `null`: "Last PIE day <multiRatePieTo>."
- **"Remove" of pending tax settings** that have a last PIE day says one sentence more in its dialog: "The last PIE day goes with them." (fund-limits R24).
- The form of the tax settings shows a 400 `errors.MultiRatePieFrom` (`MultiRatePieFrom cannot be after MultiRatePieTo.`) at its field, and the `detail` of a 409 `fund_tax_settings_ended`, as that file has them.

---

## The Limit Breach Report

On the tab Reports of `/reports`, for a TenantAdmin whose firm is granted `limit-breach-report`, the list shows the report with "The firm" in the column **For**, as it does today. "Run" shows its form in the place of "parameters not available in this version":

- **Fund**: a select of the funds of `GET /managed-funds?pageSize=100`, by name, with " (closed)" after a Closed fund. With no fund: "Your firm has no managed fund.", and no select.
- **Quarter ended**: a select of the quarter ends from the first on or after the `startDate` of the chosen fund to the latest on or before its `limitsCheckedThrough`, the newest first and selected. With none: "The limits of <fund name> are not checked through a quarter end yet.", and "Generate now" is disabled.
- Under them: "The report prints the breaches of the investment policy limits of the quarter, and each assessment as it is when the report is made. A breach with no assessment is printed as not assessed. It prints no PIE requirement. Your firm sends what it downloads: the platform sends nothing."

"Generate now" sends `{ reportId, parameters: { managedFundId, quarterEnd } }`. A 400 is shown at the form with the server's message (for example "The limits of <fund> are not checked through <quarter end> yet."). After a 202 the run is shown under the form, as for every report. History shows "<fund name>, quarter ended <quarterEnd>" as the parameters of a row, and the quarter alone when the fund is not in the list. "New schedule" does not offer the report: its only trigger is `manual`. An Adviser and a ComplianceOfficer see none of it: the server lists the report to a TenantAdmin only. No page shows the figures of the report: the document is the PDF.

---

## The count and the Dashboard

- The nav item **Fund limits** has a count for a TenantAdmin: the sum of `unassessedLimitBreaches` over the funds of `GET /managed-funds?enabledOnly=true&pageSize=100`, the call that the count of Funds reads. No call is added. The count follows the rules of a nav count ([adviser-portal-nav-groups.md](adviser-portal-nav-groups.md), "Counts"): beside the label, on the fill `count`, only when above 0, and in the sum of the folded group. A ComplianceOfficer has no count, and the call is sent for no other role.
- It counts `unassessedLimitBreaches` and not `openLimitBreaches` because a count says that something waits for a person of the firm. What a person does to a breach in this portal is assess it. An open measured breach is ended by a check and by no person, and one that is assessed waits for nobody here; an ended breach that nobody assessed still waits, and the report prints it as not assessed (point 1).
- The Dashboard panel "Waiting for someone" ([adviser-portal-dashboard-work-first.md](adviser-portal-dashboard-work-first.md)) gains a line for the same count: "Limit breaches", with the words "to assess", which opens `/fund-limits`. It stands in the order of the nav: after "Unit prices held" and, where their cuts have landed, "Pricing errors" and "Fund tax quarters", and before Adjustments. As the line "Unit prices held", it is left out while its count is 0 and reads "Not loaded" when the call failed.

---

## Pages that exist

- **The nav** ([adviser-portal-nav-groups.md](adviser-portal-nav-groups.md)). The group Managed funds gains Fund limits, fifth, after Fund updates, for a TenantAdmin and a ComplianceOfficer. With the items Fund tax and Fund updates of the two cuts before this one, a TenantAdmin then sees nine groups and 37 items, one of a Tenant that reserves compliance 34, an Adviser eight groups and 20 items, as after the cut of Fund updates, which gives the role that one item ([adviser-portal-fund-update.md](adviser-portal-fund-update.md), point 1), and a ComplianceOfficer five groups and 15 items. By the rule that [adviser-portal-fund-income.md](adviser-portal-fund-income.md) gives the current item, a path under `/managed-funds/:id/limits` marks Fund limits and not Funds.
- **Overview of a fund** ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md)). The section "Tax, fund update and limits", which [adviser-portal-fund-income.md](adviser-portal-fund-income.md) opens, gains the row **Limits**: "Not checked: this fund has no unit.", "Not checked yet.", or "Checked through <limitsCheckedThrough>. <openLimitBreaches> breach(es) open, <unassessedLimitBreaches> not assessed.", with the second part in the tone of something that waits when its number is above 0; and the link "Limits" to `/managed-funds/:id/limits`. It is the third row, after Tax and Fund updates. The row does not show `pieRequirements`: no row of the section holds the word "PIE", so that FU31 of that file stays as it is. The state of the latest quarter end is in the header of the limits page.
- **The tax pages of a fund** ([adviser-portal-fund-income.md](adviser-portal-fund-income.md)). The tab Overview gains the section Last PIE day, and the pages change as "What the tax pages show with a last PIE day" says: the line under the header, the bound of an income that is behind, the sentence on `/fund-tax` and the sentence of "Remove".
- **The Reports page** ([adviser-portal-reports.md](adviser-portal-reports.md)). The form of the Limit Breach Report, and its words in History.
- **The Dashboard.** The line "Limit breaches".
- **The page of a fund, its seven tabs, and every page of an order, an application or a redemption** are as they are. No page gains a warning about a limit.

---

## Acceptance (FL)

| ID | Behaviour |
| --- | --- |
| FL1 | The nav shows "Fund limits", fifth in the group Managed funds, for a TenantAdmin and a ComplianceOfficer, and not for an Adviser. It is current on `/fund-limits` and on every route under `/managed-funds/:id/limits`, where Funds is not. An Adviser who opens one sees `/forbidden`, and no call of this cut is sent for an Adviser. |
| FL2 | The item has a count for a TenantAdmin: the sum of `unassessedLimitBreaches` over the funds of the list call of the count of Funds, which is sent once. A ComplianceOfficer has none. The Dashboard panel has the line "Limit breaches", "to assess", with the same count, which opens `/fund-limits`. With a count of 0 neither is shown. |
| FL3 | The landing page shows the columns as written, "No unit" and "Not checked yet" in their cases, the link of a number not assessed with `assessed=false`, "Show closed funds" off to start, and no action. With one fund it does not redirect. |
| FL4 | The header of the limits page shows the title, the link "The fund", the line of what is checked, the two numbers, the line of `pieRequirements` and the line of the last PIE day only when each field is set, on every tab, with no action. |
| FL5 | The tabs are Breaches, Checks and PIE requirements, each a route, the first at the address of the page, for every fund and both roles. For a fund with no tax settings the tab PIE requirements shows its sentence and sends no read. |
| FL6 | The tab Breaches shows its two sentences and the columns as written, a measured breach with its three measures and its range, a recorded one with its title, and "Not assessed" in the tone of something that waits. |
| FL7 | The filters send `status`, `group`, `source`, `assessed`, `from` and `to` as written and are kept in the address. The list opens on `status=Open,Ended`. |
| FL8 | "Record a breach" and the link to the report are shown to a TenantAdmin, also on a Closed fund, and not to a ComplianceOfficer. |
| FL9 | The page of a breach shows every field of the grid by its source, the sentence of its end reason, the links to the checks of its first and last day for a measured breach, and "Not available" for a `null` net asset value. |
| FL10 | The assessments are listed newest first with the current one marked, every field of each, "Not stated" for a `null` text, and the sentence that an assessment is the firm's statement and that the platform reports nothing. |
| FL11 | "End" is shown only on a recorded breach that is `Open`, and sends `lastDay` and `rowVersion`. "Withdraw" is shown only on a recorded breach that is `Open` or `Ended`, needs a reason, says that it cannot be undone, and sends `reason` and `rowVersion`. A measured breach shows the sentence in their place. |
| FL12 | A 400 of "End" or "Withdraw" is shown in the dialog, at its field or over the buttons. After a 409 `stale_row_version` the page reads the breach again and says so. |
| FL13 | The form "Record a breach" sends `group`, `title`, `description` and `firstDay`, shows a 400 at its field, and opens the page of the new breach after a 201. |
| FL14 | The form of an assessment offers the two outcomes of the group of the breach and no other, shows what the platform gives over the fields, and labels the reason by the outcome. |
| FL15 | The form sends the eight fields, with `null` for an empty field that the server does not need, shows a 400 at its field and one under the empty key over the button, and opens the page of the breach after a 201. It sends no `rowVersion`. |
| FL16 | The form shows the sentence of the report under the steps for `Material`, the sentence of the exception for `ExceptionApplies`, and the sentence that an assessment changes nothing over the button. "Assess again" starts with the values of the current assessment. "Assess" is not shown on a `Withdrawn` breach. |
| FL17 | The tab Checks shows the ranges of today from `targetInvestmentMix` with the link to the tab Target mix, "No range" on a row without one, and its sentence for a fund with no target mix. It has no form. |
| FL18 | The table of the checks shows the columns as written, "No limit" for a check with no line, the filters From, To and `outsideOnly`, the pager, and the sentence of a fund with no unit. |
| FL19 | The page of a day shows the grid, "The first target mix" for a `targetMix` with no `effectiveFrom`, the sentence of an incomplete check, and "Day before" and "Day after" within the days that are checked. |
| FL20 | A line shows the words of its kind, its measure with the decimals of its kind, its range by the ends it has, its status, the sentence of its reason when it is `NotChecked`, and the link to its breach when it has one. |
| FL21 | A check with no line shows its sentence. A check with `unknownPercent` above 0 shows the sentence of the assets in no category. The sentence that a check is no statement about the policy or the Act is under the lines. |
| FL22 | The investors with 5% or more are listed in the order of the read with the Customer as a link, the words of the kind or "No due diligence record", the units and the share, under their sentence. |
| FL23 | The tab PIE requirements shows its four sentences, and each quarter end with its start, the words of its state, "Disregarded quarter" when `disregarded` is `true`, and its requirements with the measure, the status, the assessment, the state, `remedyBy` and the link to the breach. |
| FL24 | A requirement with `kind` `null` shows its title and "Recorded by a person", and no measure and no status. The tab has no action. |
| FL25 | The section Last PIE day shows each of its three states by `multiRatePieTo` and `ended`, who stated the day and when, and the sentence that the platform never writes the day. |
| FL26 | The three actions are shown only to a TenantAdmin of an Open fund while `ended` is `false`, each when written. The dialog of a day shows the eight sentences, the last of which says what cannot be undone. |
| FL27 | The dialog sends `multiRatePieTo` and the `rowVersion` of the tax settings; "Take the last PIE day away" sends `null`. Each refusal of the table is handled as written. After a 204 the page reads the settings and the fund again. |
| FL28 | On `/reports` "Run" on the Limit Breach Report shows the selects Fund and Quarter ended, offers only the quarter ends from the start day through `limitsCheckedThrough`, disables "Generate now" with none, and sends `{ managedFundId, quarterEnd }`. A 400 is shown at the form. |
| FL29 | History names the fund and the quarter of a row of the report. "New schedule" does not offer it. An Adviser and a ComplianceOfficer see no row and no form of it. |
| FL30 | Overview of a fund shows the row "Limits", third in its section, with the sentence of its case and the link, and no state of a quarter end. |
| FL31 | For a fund with `multiRatePieTo`: the tax page shows its line under the header on every tab; `/fund-tax` shows the last PIE day under the name; the income is read as behind only when `incomeThrough` is before the earlier of `valuedThrough` and `multiRatePieTo`; and "Remove" of pending settings says that the last PIE day goes with them. |
| FL32 | A ComplianceOfficer opens the landing page, every tab, the page of a breach and the page of a day, reads the section Last PIE day, and sees no button, no form and no dialog of this cut. |
| FL33 | No page of this cut works out a figure: every measure, range, number of days and state shown is a field of a read. No page shows how far a measure is from its range. |
| FL34 | No page of this cut holds the words "break", "is a PIE", "is not a PIE", "complies", "compliant", "registered" or "licensed", and none says that a breach stops or holds anything. |
| FL35 | Every date of a page of this cut is shown as the UTC date the server sent, and a page says so once. |

---

## Tests

The portal tests of `src/AdviserPortal` are the executable form of the rows. The feature folder is `features/fundLimits`.

| Rows | Where |
| --- | --- |
| FL1, FL2 | `layouts/ShellLayout.test.tsx`, `features/dashboard/DashboardPage.test.tsx`, `app/router.test.tsx`, `features/session/session.test.ts` |
| FL3 | `features/fundLimits/FundLimitsPage.test.tsx` |
| FL4, FL5 | `features/fundLimits/FundLimitsOfFundPage.test.tsx` |
| FL6–FL8 | `features/fundLimits/LimitBreachesTab.test.tsx` |
| FL9–FL12 | `features/fundLimits/LimitBreachPage.test.tsx` |
| FL13 | `features/fundLimits/LimitBreachFormPage.test.tsx` |
| FL14–FL16 | `features/fundLimits/LimitBreachAssessmentFormPage.test.tsx` |
| FL17, FL18 | `features/fundLimits/LimitChecksTab.test.tsx` |
| FL19–FL22 | `features/fundLimits/LimitCheckPage.test.tsx` |
| FL23, FL24 | `features/fundLimits/PieRequirementsTab.test.tsx` |
| FL25–FL27 | `features/fundLimits/LastPieDaySection.test.tsx` |
| FL28, FL29 | `features/reports/LimitBreachReport.test.tsx`, `quarterEnds.test.ts`; the two reports with the same parameters in `FundUpdateReport.test.tsx` |
| FL30 | `features/managedFunds/ManagedFundOverview.test.tsx` |
| FL31 | `features/fundTax/FundTaxListPage.test.tsx`, `FundTaxPage.test.tsx`, `FundTaxOverviewTab.test.tsx`, `fundTaxWords.test.ts`, the tests of [adviser-portal-fund-income.md](adviser-portal-fund-income.md) |
| FL32 | `app/complianceOfficer.test.tsx` |
| FL33–FL35 | `features/fundLimits/fundLimitWords.test.ts`, which reads the sources of the feature |

The cut touches code that features share (`src/app`, `src/layouts`), so `npm test` runs before each commit of those parts. What the server decides is not proved here: a line, a breach, a state of a quarter end, which outcome a group takes, whether a last PIE day is taken.

The pages are looked at in a browser before the cut lands, at 1280, 800 and 390 pixels, in both themes, with the calls answered from fixtures: a fund with no check, one with open and ended breaches of both groups, a recorded and a withdrawn breach, a check with eight lines and one with none, five quarter ends with every state, and the tax settings in each of their three states.

---

## Points confirmed

All sixteen were confirmed as recommended on 2027-01-01, with the acceptance. Each point states the recommendation, which the sections above are written by, and the alternative.

1. **The count is the breaches that nobody assessed, not the open ones.** Recommended: a count says that something waits for a person, and the assessment is the one thing a person does to a breach here. A young fund that is stated as a PIE has both investor breaches open for months (fund-limits §1.1), and with `openLimitBreaches` nobody could clear its count. Alternative: `openLimitBreaches`, which names what is wrong with the fund now and keeps a number in the nav that no person of the portal can take away.
2. **The count is a sum over the Open funds of the call that the shell sends already.** Recommended: no new call, as FU2 of the fund pages; the number is of breaches, as every other count is of the things that wait. It is the one figure the portal adds, from whole numbers that the server counted, as a folded group adds the counts of its items. A Closed fund is in no count, though its breaches can be assessed. Alternative: the number of funds that have a breach to assess, which needs no sum and says less.
3. **The Dashboard line is "Limit breaches", "to assess", and is left out while its count is 0.** Recommended: as "Unit prices held": most firms have no fund. Alternative: listed with 0, as the lines that every firm has.
4. **The landing page shows no state of the quarter ends of a PIE.** Recommended: `pieRequirements` is on the fund item only (fund-limits R34), and the landing reads one list. The state is in the header of the limits page and on Overview of the fund. Alternative: the field on the list item, a server change that works out the quarter ends of every fund on each list read; or one read of each fund from the landing.
5. **The tab PIE requirements is shown for every fund.** Recommended: as [adviser-portal-fund-income.md](adviser-portal-fund-income.md) has it for the tabs of the tax page: a tab is never hidden by what the fund has, and a fund with no tax settings reads one sentence that says where its numbers are. Alternative: PS6 read strictly, the tab only for a fund with tax settings, and its route opens the first tab without them.
6. **"Record a breach" and "Assess" are pages; "End" and "Withdraw" are dialogs.** Recommended: PS8, a form that writes is a page; an assessment has eight fields, and four of them may be left empty, which the dialog of the fund pages does not take. An end and a withdrawal have one field each. Alternative: all four as dialogs.
7. **"Assess again" starts from the current assessment.** Recommended: a later assessment mostly adds a step or a day to what was said, and the earlier row stays as it was. Alternative: an empty form each time.
8. **The form of an assessment asks for no more than the server.** Recommended: the three fields of steps and the time frame may be empty for every outcome (fund-limits R18); the form says what the report prints for a material breach. Alternative: the portal requires the steps for `Material`, a rule that the server does not have.
9. **The words of an outcome say who said it, and a quarter end reads "Failed".** Recommended: "Assessed as material" is the firm's statement and no finding of the platform (roadmap P9); "Failed" is the word of fund-limits R21 and is explained on the tab. Alternative: the names of the server as words: "Material", "Requirement not met", "Not remedied".
10. **"Inside" has no tone of a good state.** Recommended: a check that reads inside is no statement that the fund meets its policy or the Act (fund-limits R7), and a green mark would read as one. `Outside`, an open breach, "Not assessed" and a failure that counts have the tone of something that waits. Alternative: `done` for `Inside` and `Met`.
11. **No page says how far outside a measure is, or on which side.** Recommended: no read gives the distance (fund-limits R16), and the page shows the measure beside the range. Alternative: the portal subtracts, which is a figure of its own.
12. **The list of breaches opens without the withdrawn ones.** Recommended: a withdrawn breach counts nowhere; it is one choice of the filter away. Alternative: every breach, as the read gives them with no filter.
13. **The ranges of today are a section of the tab Checks, read only.** Recommended: they come with the fund item, a person who reads a check wants the range of today beside it, and the form is one link away. Alternative: no section, and the range only on each line.
14. **The last PIE day is a section with dialogs, on the tab Overview of the tax page.** Recommended: one field, and a dialog is where the portal says what cannot be undone, as for the three ways out of a held price. It is offered on an Open fund, as the server takes it. Alternative: a form page of its own.
15. **The form of the report offers only the quarter ends that are checked.** Recommended: the list comes from two fields of the fund, and a quarter that the server would refuse is not offered; the server still decides. Alternative: every quarter that has ended, with the refusal of the server.
16. **With a last PIE day, the income of a fund is behind only up to that day.** Recommended: `incomeThrough` stops at the last PIE day (fund-limits R25), so the comparison of [adviser-portal-fund-income.md](adviser-portal-fund-income.md) with `valuedThrough` alone would show a notice that nobody can clear. The bound is the earlier of two dates of the fund item, and no figure. Alternative: no sentence about the income at all once `multiRatePieTo` has passed.

### Found while writing

- **The list item of a fund has no `pieRequirements`.** fund-limits R34 gives it to the item only, and so does the code. Point 4.
- **`fund_tax_settings_ended` is met only when the day passes while the page is open.** Settings that have ended are in effect, so no change and no delete of them is offered anyway, and this cut does not offer the last-day dialogs once `ended` is `true`.
- **`targetMix.effectiveFrom` of a check is `null` for the first target mix of a fund.** The sample of fund-limits §8.1 shows a date; the first row has none (fund-update R7). The page of a day says "The first target mix".
- **The last day of an open measured breach is the last day that was checked and read outside.** A check comes two days after its day, and a day that could not be checked does not move it. The page says so beside the field.
- **After the last PIE day the income of a fund would read as behind for ever.** `incomeThrough` stops at that day and `valuedThrough` goes on, and [adviser-portal-fund-income.md](adviser-portal-fund-income.md) compares the two. This cut bounds the comparison by `multiRatePieTo`.
- **A Closed fund takes a recorded breach and an assessment, and no last PIE day.** The actions follow the server: the first on any fund, the second on an Open fund.
- **A fund with no unit has no check and may have a recorded breach.** Its tab Checks shows one sentence.
- **A ComplianceOfficer cannot ask for the Limit Breach Report.** `reports.tenant.create` is a TenantAdmin's. The role reads the breaches and the assessments on the pages.
- **The read of the breaches takes several values for `group` and `source` too**, as for `status`. The filters of this cut send one.
- **Two people can assess a breach at the same time.** The call takes no `rowVersion`; both rows are kept.
- **The fund of a database that was seeded before 2027-01-02 has no target mix and no tax settings.** Every check of it has no line, and it has no breach. [rich-seed-fund-tax.md](../features/rich-seed-fund-tax.md) gives them to the fund of a new database only (R25).
- **FU31 of the fund pages keeps the word "PIE" off the page of a fund.** So the row "Limits" on Overview does not show `pieRequirements`; the header of the limits page does.

### Found at acceptance

Checked against the code of the server and of the portal on 2027-01-01. No point and no row changed.

- **The last PIE day stands last on the tab Overview of the tax page, under the open quarters too.** The cut of the tax of the unit holders added the section Open quarters after this file was written.
- **The tab Target mix is under the fund updates of the fund**, `/managed-funds/:id/fund-updates/target-mix`, as this file has it. Its words for a range know both ends or none: a limit of the investors has one end, so this cut has words of its own for it.
- **The dialogs of the pages of a fund take a date with no first and no last day.** The dialogs "End" and of the last PIE day offer no day outside their bounds, so the shared dialog gains the two. The server still decides.
- **`GET F/limit-breaches?assessed=false` gives the withdrawn breaches that nobody assessed too.** The links of a number not assessed open the list without `status` in the address, and the list then asks for `Open,Ended`: what it lists is what `unassessedLimitBreaches` counts.
- **A run of the Limit Breach Report is known in History by the code of its report**, as a run of the Fund Update is. The two have the same parameters.
- **FI32 of the tax pages says where "PIE" may stand.** Its test reads the sources of the feature, so the sentences of the last PIE day that the tax pages show themselves are added to it. The section and its dialogs are of this feature.

### Found while building

No point and no row changed.

- **The state of the latest quarter end is in the header of the limits page only.** Point 4 names Overview of the fund too. The row "Limits" does not show it (FL30), since no page of the fund itself holds the word "PIE" (FU31).
- **A breach that was withdrawn before a person ended it has no days.** `days` is `null`, so its page leaves the field out. Its last day reads "Not ended" on the page and is empty in the list. With no assessment its page says "No assessment was made.", with no tone of something that waits.
- **The page of a breach does not say "Another person changed this breach" for ever.** The sentence is about one try, and goes when "End" or "Withdraw" is opened again.
- **After `fund_tax_settings_ended` the dialog stays open** with the `detail` of the server, and the page behind it reads the settings again. When it is closed, the section says that the tax has ended and offers no action. After a 404 the dialog closes, since the fund has no tax settings any more.
- **The quarter ends that the form of the report offers are the one list of days that the portal makes**, from `startDate` and `limitsCheckedThrough`. They are days and no figure (point 15).
- **Found by looking at the pages in a browser:** at 1280 px the column Assessment of the list of breaches began out of view, and a day broke at its hyphen on `/fund-limits` and in that column. Both were put right.

---

## Still open

- The state of the quarter ends of a PIE on the landing page (point 4).
- A count for a breach of a Closed fund (point 2).
- A notice outside the portal when a breach opens (fund-limits point 28).
- Working days: the day by which a report of a breach is due (fund-limits R19; roadmap Q23).
- A report of one breach (fund-limits point 26).
- A warning on an order of a fund account that would take a category outside its range (fund-limits point 1).

---

## Changes to other docs

Made when this file was accepted (2027-01-01). When it landed, the notes of those docs that said "not landed" were changed.

| Doc | Change |
| --- | --- |
| [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) | "Groups": the item Fund limits, fifth in Managed funds, with its count; the numbers of items of each role. "Counts", NG7: the count, from the call of the count of Funds. "The current item", NG6: the paths under `/managed-funds/:id/limits`. NG1, NG2. History row |
| [adviser-portal-page-structure.md](adviser-portal-page-structure.md) | Routes: the routes of this file. A rule for the limits page of a fund and its three tabs, beside PS37. History row |
| [adviser-portal-dashboard-work-first.md](adviser-portal-dashboard-work-first.md) | "Waiting for someone": the line "Limit breaches". WF6, WF7, WF15. History row |
| [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) | Overview: the row "Limits". FU1: Funds is not current under `/managed-funds/:id/limits`. "Still open": the limits are this file. History row |
| [adviser-portal-fund-income.md](adviser-portal-fund-income.md) | The tab Overview of the tax page: the section Last PIE day. The line under the header, the bound of an income that is behind, the sentence on `/fund-tax` and the sentence of "Remove". FI32: the words "last PIE day" and the line of the header are among the places where "PIE" stands. History row |
| [adviser-portal-fund-update.md](adviser-portal-fund-update.md) | A pointer: the ranges of its form are shown, and checked, on the pages of this file |
| [adviser-portal-reports.md](adviser-portal-reports.md) | "Tenant-scoped reports": a row for the Limit Breach Report, with the next free number. "Still open": one more hard-coded form. History row |
| [adviser-portal-page-pass.md](adviser-portal-page-pass.md) | "Tones": the statuses of this file |
| [adviser-portal.md](adviser-portal.md) | Routes: the routes of this file |
| [README.md](README.md) | The row of this file |
| [features/fund-limits.md](../features/fund-limits.md) | §8 and §9: the pages are this file. R36: what this file adds. History row |
| [features/fund-income.md](../features/fund-income.md) | A pointer at R5: the page of the last PIE day is this file |
| [features/compliance-role.md](../features/compliance-role.md) | R23: `/fund-limits` and the routes of this file for the role. History row |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | §9.1: the row of this file, accepted |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

| Date | Change |
| --- | --- |
| 2026-12-29 | Written, for review. Sixteen points wait for confirmation |
| 2027-01-01 | Accepted. The sixteen points confirmed as recommended; "Changes to other docs" made. "Found at acceptance" added: the place of the last PIE day, the bounds of a date in a dialog, the words of a range with one end, the withdrawn breaches of `assessed=false`, a run in History, FI32. Not landed |
| 2027-01-01 | Landed. "Found while building" added, and "Tests" names the files as they are. No row changed |
