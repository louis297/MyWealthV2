---
title: Adviser Portal — Advisory fees
status: accepted
language: en
created: 2026-12-02
updated: 2026-12-27
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal.md
  - adviser-portal-fees.md
  - adviser-portal-dashboard.md
  - adviser-portal-portfolios.md
  - adviser-portal-valuation-of-a-day.md
  - ../customer-portal/customer-portal-advisory-fees.md
  - ../backoffice/back-office-advisory-fees.md
  - ../roadmaps/advisory-fee-roadmap.md
  - ../features/advisory-fee-accrual.md
  - ../features/advisory-fee-collection.md
  - ../features/advisory-fee-at-closure.md
  - ../features/trade-fees.md
  - ../features/interest-run.md
  - ../features/account-closure.md
  - ../features/accounts.md
  - ../features/withdrawals.md
  - ../features/orders.md
  - ../features/rebalances.md
  - ../features/bank-reconciliation.md
  - ../features/transaction-source.md
  - ../features/bff-adviser-portal.md
  - ../api-design.md
  - ../glossary.md
  - adviser-portal-page-structure.md
---

# Adviser Portal — Advisory fees

Portal cut for the advisory fee. It is the Adviser Portal part of step 4 of [advisory-fee-roadmap.md](../roadmaps/advisory-fee-roadmap.md) §8, roadmap item **AF4**. It consumes [features/advisory-fee-accrual.md](../features/advisory-fee-accrual.md) (AF1), [features/advisory-fee-collection.md](../features/advisory-fee-collection.md) (AF2) and [features/advisory-fee-at-closure.md](../features/advisory-fee-at-closure.md) (AF3), all accepted and landed. Backend contracts live in those Feature Specs. This file owns the routes, the page scope, the field bindings, the words and the acceptance in the Adviser Portal. The Customer Portal part is [customer-portal-advisory-fees.md](../customer-portal/customer-portal-advisory-fees.md), and the Back Office part is [back-office-advisory-fees.md](../backoffice/back-office-advisory-fees.md).

Since AF1 to AF3 the server accrues the advisory fee every day, bills it every month, collects it from the cash of the account and takes what is unpaid off available cash. No page shows any of it. A TenantAdmin sets a schedule through Scalar. An account page shows an "Available" figure below 0 with no reason. A `Fee` Transaction reads "Fee", its source "AdvisoryFeeRun" and its reconciliation item "AdvisoryFees". The Close account page shows a payout that is before the fee, and has no control for the waiver that only a TenantAdmin may ask for.

This cut needs **no server change**: no route, field, permission, problem code or BFF prefix. So it is a portal spec and not a Feature Spec (point 1).

**Status is `accepted`** (2026-12-02). It is the build contract of this cut. The seventeen points of "Points confirmed" were accepted as recommended, and the changes of "Changes to other docs" are made. Landed 2026-12-02.

Notes from landing:

- The pages and helpers are in `src/AdviserPortal/src/features/advisoryFees/`:
  - `advisoryFeesApi.ts`: every read and write of this cut, with the tags `AdvisoryFeeSchedule`, `AdvisoryFeeRun` and `AdvisoryFeeCharge`.
  - `FeesAdvisoryPage.tsx`, `AdvisoryScheduleDetailPage.tsx`, `CreateAdvisorySchedulePage.tsx`, `EditAdvisorySchedulePage.tsx`, `AdvisoryScheduleForm.tsx` and `advisoryScheduleDraft.ts` (FA1–FA12). The form checks its bands with `draftErrors` of the Trade fees tab, without a minimum or a cap. `advisoryScheduleState.ts` holds the three states.
  - `AdvisoryFeePreview.tsx` (FA13): the debounce and the late-response rule of the trade fee preview.
  - `AdvisoryFeeRunsPage.tsx` and `AdvisoryFeeRunPage.tsx` (FA15–FA17). The filter is a row of three buttons.
  - `AdvisoryFeeSection.tsx` (FA19, FA20), with `AdvisoryFeeSummaryCard`, the summary at the head of the tab Advisory fee of the account page (page structure PS14), and `AdvisoryFeeSummary` inside it; `AccountAdvisoryFeePage.tsx`, `AdvisoryFeeDays.tsx`, `AdvisoryFeeChargePage.tsx`, `chargeStatus.ts` and `WaiveChargeDialog.tsx` (FA21–FA25); `AdvisoryFeeCollectionBlock.tsx` (FA27); `advisoryFeeText.ts` for the sentences.
- `features/fees/FeesTabs.tsx` is the tab row of FA1, a row of links on both tabs, until the page structure cut replaces it with the shared page tabs ([adviser-portal-page-structure.md](adviser-portal-page-structure.md) PS2, PS27). `bandsText` says "on any value" for one band of an advisory fee schedule.
- `advisoryFeeEstimate` in `features/accounts/custodyRules.ts` is the estimate of FA30, worked out in units of 0.00000001.
- The other pages changed in place: `AccountDetailPage.tsx` (FA18, FA26, FA33), `WithdrawableCash.tsx` and `PlaceOrderPage.tsx` (FA28), `AccountsListPage.tsx` (FA29), `CloseAccountPage.tsx` (FA30–FA32), `TransactionDetailPage.tsx`, `TransactionsListPage.tsx` and `ReverseTransactionButton.tsx` (FA26, FA27), `bankReconciliationLabels.ts` (FA34).
- The transactions list writes each leg of the Cash column in the format of the portal ([adviser-portal-page-pass.md](adviser-portal-page-pass.md) PP6), so an advisory fee collection reads "fee -400.00 NZD" there.
- Tests: the files `*.test.tsx` in `features/advisoryFees/`, one per group of FA rows, and two rows of `app/router.test.tsx` (FA4).

Backend prerequisites (landed):

- `GET /fees/advisory-schedules`, `GET /fees/advisory-schedules/{id}`, `POST /fees/advisory-schedules`, `PUT /fees/advisory-schedules/{id}`, `DELETE /fees/advisory-schedules/{id}` and `POST /fees/advisory-schedules/preview` (advisory-fee-accrual R2–R12, §8). Policies `fees.read` (TenantAdmin, Adviser) and `fees.manage` (TenantAdmin). Problem codes `advisory_fee_schedule_in_effect` and `stale_row_version`.
- `GET /fees/advisory-runs` and `GET /fees/advisory-runs/{id}` (advisory-fee-accrual R28; advisory-fee-collection R30; advisory-fee-at-closure R15). Policy `advisory-fee-runs.read`: a TenantAdmin, not an Adviser.
- `GET /accounts/{accountId}/advisory-fee-schedule` and `GET /accounts/{accountId}/advisory-fee-accruals` (advisory-fee-accrual R26, R27), with `chargeId` and `billable` on a row and the filters `billed` and `chargeId` (advisory-fee-collection R28; advisory-fee-at-closure R16).
- `GET /accounts/{accountId}/advisory-fee-charges`, `GET …/{id}` and `POST …/{id}/waive` (advisory-fee-collection R22, R27). Policy `advisory-fee-charges.waive`: a TenantAdmin only.
- The account item: `accruedAdvisoryFee`, `advisoryFeeAccruedThrough`, `unpaidAdvisoryFee`, and `availableCash` and `withdrawableCash` after the unpaid fee; the filter `hasUnpaidAdvisoryFee` on `GET /accounts` (advisory-fee-collection R26).
- The Transaction item: `type` `Fee`, `fee.kind` `Advisory` with `fee.chargeId`, `advisoryFee`, and `source.kind` `AdvisoryFeeRun` (advisory-fee-collection R29).
- `waiveAdvisoryFee` on `POST /accounts/{accountId}/closures`, and `advisoryFeeCollected` and `advisoryFeeWaived` on the closure item of `GET /accounts/{accountId}/closures/{id}` (advisory-fee-at-closure R1, R7, R14).
- The reconciliation item kind `AdvisoryFees` (advisory-fee-collection R31).

Session stays the BFF cookie. All calls go through `/api`. The BFF already proxies `/fees` and `/accounts` ([bff-adviser-portal.md](../features/bff-adviser-portal.md) §8.3).

---

## Current slice

**In**

- An Advisory fees tab on the Fees page: the schedules grouped by currency, with the state of each row. Create, and edit or delete of a pending row, for a TenantAdmin. A read-only detail page. A fee preview on the form and on the detail page, computed by `webapi`. TenantAdmin and Adviser.
- The advisory fee runs of the firm and a page for one run. TenantAdmin.
- On the page of a Custodial account: the unpaid fee in the cash figures with "Available" below 0 explained, and an "Advisory fee" section with the rates that apply, the amount accrued and not billed yet, and what to do about an unpaid fee.
- A page for the advisory fee of one account: its rates, its charges and its daily amounts. A page for one charge, with what collected it and its days.
- The Waive action on a charge with an unpaid part. TenantAdmin.
- A `Fee` Transaction of the advisory fee on the transaction page, in the two activity lists, and its source.
- The unpaid fee on the forms that show available cash, and a filter for accounts with an unpaid fee on the accounts list.
- The Close account page: the fee that is taken before the payout, and the waive option for a TenantAdmin. The fee of a closure on the account page.
- The label of the reconciliation item `AdvisoryFees`.

**Out**

- Any server change. A preview of what a closure would collect (advisory-fee-at-closure point 13), and a firm-wide list of charges (advisory-fee-collection point 17).
- A fee calculation in TypeScript. The portal never works out a fee from rates. It shows what the server returns; the one estimate it makes is a sum of two figures of the account item (point 11).
- Starting an advisory fee run. A run is started by the platform team ([back-office-advisory-fees.md](../backoffice/back-office-advisory-fees.md)).
- Waiving part of an unpaid amount, waiving an accrual before it is billed, and undoing a waiver (advisory-fee-collection §2 Out).
- Reversing or refunding a `Fee` Transaction. A wrong fee is given back with an adjustment (advisory-fee-collection R12).
- Telling a Customer or an Adviser that a fee is unpaid: an email, a notification or a count beside a nav item.
- GST, a minimum fee, fee plans per Customer and the fee sweep (roadmap §6).
- The fee in the plan of a rebalance on the Rebalances pages ([adviser-portal-portfolios.md](adviser-portal-portfolios.md)). The plan already starts from available cash.
- The accounts table of the customer page (`/customers/:id`) and the Dashboard. Neither shows a fee.
- Copying a schedule to another currency.
- The Customer Portal and the Back Office. Each has its own file.

---

## Routes

| Route | Who | Purpose |
| --- | --- | --- |
| `/fees/advisory` | TenantAdmin, Adviser | Advisory fees tab: schedules grouped by currency. New schedule button for a TenantAdmin. |
| `/fees/advisory/new` | TenantAdmin | Create form. Adviser → `/forbidden`. |
| `/fees/advisory/:id` | TenantAdmin, Adviser | Read-only detail. Edit and Delete for a TenantAdmin when the row is pending. |
| `/fees/advisory/:id/edit` | TenantAdmin | Edit form for a pending row. Adviser → `/forbidden`. A row in effect shows the FA9 message instead of the form. |
| `/fees/advisory-runs` | TenantAdmin | The advisory fee runs of the firm, the third tab of the Fees page (page structure PS27). An Adviser sees no such tab and gets the sentence of FA17. |
| `/fees/advisory-runs/:id` | TenantAdmin | One run. |
| `/accounts/:id/advisory-fee` | TenantAdmin, Adviser (assigned) | The advisory fee of one Custodial account: rates, charges, daily amounts. |
| `/accounts/:id/advisory-fee/charges/:chargeId` | TenantAdmin, Adviser (assigned) | One charge. Waive for a TenantAdmin. |

`/fees` still redirects to `/fees/trade`. The nav keeps one **Fees** item; there is no nav item for the runs. Portal routes say `advisory`; the API paths are `/fees/advisory-schedules` and `/fees/advisory-runs`.

The cut changes `/fees/trade` (the tab row), `/accounts`, `/accounts/:id`, `/accounts/:id/close`, `/accounts/:id/withdraw`, `/accounts/:id/transfer`, `/accounts/:id/convert`, `/accounts/:id/order`, `/transactions`, `/transactions/:id` and the bank reconciliation run page.

---

## Session

Unchanged. BFF cookie. Missing / dead session → authorize flow. Wrong role → `/forbidden`.

---

## Dates and amounts

| Value | Shown as | Example |
| --- | --- | --- |
| `effectiveFrom` | The date as it is, with "UTC". Not converted to local time | `2027-02-08 UTC` |
| `throughDate`, `billingDate`, `advisoryFeeAccruedThrough`, `periodFrom`, `periodTo`, the `date` of a daily amount | The date as it is | `2027-04-30` |
| `chargedAt`, `waivedAt`, `startedAt`, `completedAt`, `bookedAt` of a collection | Browser local time, `yyyy-MM-dd HH:mm` (`formatInstant`) | `2027-05-03 01:30` in New Zealand |
| A charge, a collected, a waived and an unpaid amount | The currency's decimal places, with the code | `595.89 NZD` |
| `accruedAdvisoryFee` | 4 decimals, with the code, as the accrued interest of D62 | `98.5536 NZD` |
| The `amount` of a daily amount, `accruedAmount` of a charge, `dailyAccrual` of a preview | 8 decimals, as sent | `19.86301370` |
| `value`, `averageValue` | The currency's decimal places, grouped | `800,000.00` |
| `ratePercent`, `effectiveRatePercent` | As sent, with "%" | `0.9583%` |

The examples are the accounts of advisory-fee-collection §1.1 (A, B, F) and of advisory-fee-at-closure §1.1 (G, H), with a browser in New Zealand as the portal tests have (`TZ=Pacific/Auckland`).

**Rates as text.** A schedule's bands are written as the Trade fees tab writes them (F2): "1% to 500,000.00 · 0.75% above", and "1% on any value" for one band. The column or the line that holds them says "a year".

---

## Field bindings

### The Fees page tabs

`/fees/trade`, `/fees/advisory` and `/fees/advisory-runs` show the same tab row, the page tabs of [adviser-portal-page-structure.md](adviser-portal-page-structure.md) (PS1, PS27): **Trade fees**, **Advisory fees** and, for a TenantAdmin, **Advisory fee runs**. A tab is a link to its route. The line under the page title and the New schedule button follow the tab: on the Advisory fees tab the line is "Rates are per year, on the value of each Custodial account, cash included. Each day is charged at the schedule in effect on that day. External accounts are not charged.", and the button opens `/fees/advisory/new`.

### Schedule list (`GET /fees/advisory-schedules?pageSize=100`)

One table per currency, currencies in code order, rows by `effectiveFrom` descending. More than 100 rows: page through the envelope until every row is loaded, as F2.

| Column | Source |
| --- | --- |
| Effective from | `effectiveFrom` with "UTC", a link to `/fees/advisory/:id` |
| Rates a year | The bands as text |
| State | FA3 |

A TenantAdmin reaches the runs by the tab "Advisory fee runs" (`/fees/advisory-runs`). The tab Advisory fees has no button for them.

### State (computed in the page)

`today` is today's UTC date. An advisory fee schedule is in effect from its first day whatever has been accrued (advisory-fee-accrual R5), so there is no "Scheduled, locked" state.

| State | When | Editable |
| --- | --- | --- |
| Applies today | The row with the latest `effectiveFrom` on or before `today` in its currency | No |
| Earlier | Any other row with `effectiveFrom` on or before `today` | No |
| Scheduled | `effectiveFrom` after `today` | Yes |

Edit and Delete are offered only when `inEffect` is false. The server decides; the state labels only explain it.

### Create / edit form

| Field | Binding | Rules shown in the form |
| --- | --- | --- |
| Currency | `currency`, select from `GET /currencies?enabledOnly=true` | Create only. Read-only on edit. |
| Effective from | `effectiveFrom`, date picker | Earliest selectable date is tomorrow (UTC). Help text: FA11. |
| Bands | `bands[]` of `{ from, ratePercent }` | The band editor of F6: the first "From" is fixed at 0 and read-only; 1 to 10 rows; "From" ascending, with the decimal places of the currency. Rate 0–100 % a year, up to 4 decimals. |
| — | `rowVersion` | Edit only, from the loaded item. |

There is no minimum and no cap. The page checks these rules before sending, and still shows any server `errors` against the same fields.

### Fee preview (`POST /fees/advisory-schedules/preview`)

A panel below the bands on the create and edit forms, and on the detail page.

| Item | Binding |
| --- | --- |
| Account values | Up to 5 inputs. Prefilled with 100,000, 500,000 and 1,000,000 in the form's currency; the user may change, add or remove them. Sent as `values`. |
| Schedule | Form: the current `currency` and `bands`. Detail: the loaded row's. No `effectiveFrom`, no `rowVersion`. |
| Result | One row per value: the value, "Fee of a year" (`annualFee`), "Rate" (`effectiveRatePercent`) and "One day" (`dailyAccrual`). Expanding a row shows `bands`: from, rate, slice and band fee. |

Under the result: "A real day is charged on the stored value of the account on that day. This is not a quote." The requests follow the rules of the trade fee preview (F16, F19): they start 300 ms after the last change, a late response of an older request is dropped, no request is sent while the form fails its own checks, and a 400 puts its `errors` under the form fields.

### Advisory fee runs (`GET /fees/advisory-runs`, `GET /fees/advisory-runs/{id}`)

The list, newest first, 20 to a page.

| Column | Source |
| --- | --- |
| Through | `throughDate`, a link to `/fees/advisory-runs/:id` |
| Trigger | `Scheduled` "Daily run", `Manual` "Run by the platform team", `AccountClosure` "Account closure" with a link "View the account" to `/accounts/:accountId` |
| Accounts | `accountsProcessed` |
| Failed | `accountsFailed`, in red when above 0 |
| Days accrued | `daysAccrued`, with "<n> incomplete" under it when `daysIncomplete` is above 0 |
| Charged | `chargesCreated`, and per currency `chargedAmount` of `totals` |
| Collected | `collectionsPosted`, and per currency `collectedAmount` of `totals` |

A filter above the table: "Daily runs" (the default; sends `trigger=Scheduled,Manual`), "Account closures" (`trigger=AccountClosure`) and "All" (no `trigger`).

The run page shows the same figures and: Started and Completed ("Not finished" while `completedAt` is `null`), Run by (`ranBy.name`, or "The platform" for `null`), "Billed up to" (`billingDate`), and per currency of `totals` the days accrued, the amount accrued, the amount charged and the amount collected.

Above the table and on the run page: "The daily run works out each day two days later, when the value of that day is stored. The run of the 2nd bills the month before. Every run collects what is unpaid from cash that is not reserved." There is no start button.

### The cash figures of an account (`/accounts/:id`)

The header of a Custodial account (D44, D69) gains one row and one line.

| Row | When | Source |
| --- | --- | --- |
| Advisory fee unpaid | `unpaidAdvisoryFee` above 0, after "Reserved" and before "Available" | `unpaidAdvisoryFee` |
| Available | As today | `availableCash` as sent; a figure below 0 keeps its minus sign |

When `availableCash` is below 0, under "Available": "Below 0: the unpaid advisory fee is more than the cash that is not reserved. Nothing can be withdrawn or spent until the fee is paid or waived. Cash coming in is still booked."

For A on Monday 3 May: Cash `0.00`, Advisory fee unpaid `195.89 NZD`, Available `-195.89 NZD` with the line, Available to withdraw `0.00 NZD`. After the deposit of Wednesday 5 May: Cash `1000.00`, Advisory fee unpaid `195.89 NZD`, Available `804.11 NZD`, and no line.

### The "Advisory fee" section of an account (`/accounts/:id/advisory-fee`)

The summary at the head of the tab **Advisory fee** of the account page ([adviser-portal-page-structure.md](adviser-portal-page-structure.md) PS14). It was a section of `/accounts/:id`, above "Holdings", with a link to the page of the charges; the account page has no such section now, and the tab holds the summary and the tables together. A Custodial account has the tab. It reads the account item and, for an Open account that is not closing, `GET /accounts/{id}/advisory-fee-schedule`.

| Account | The section shows |
| --- | --- |
| External | No tab, and no request |
| Custodial, Open, not closing | The rates, the accrued amount and the unpaid fee |
| Custodial, closing | "Not charged while the account is being closed." |
| Custodial, Closed | "A closed account is not charged." |

The summary is not shown when there is nothing to say; the tab and its tables are shown all the same. Nothing to say is: on an Open account, when `current` is `null`, `upcoming` is empty, `accruedAdvisoryFee` and `unpaidAdvisoryFee` are 0 and `advisoryFeeAccruedThrough` is `null`; on a closing or Closed account, when `advisoryFeeAccruedThrough` is `null`.

| Item | Binding |
| --- | --- |
| Rate | `current`: "1% to 500,000.00 · 0.75% above, a year, since 2027-01-18", a link to `/fees/advisory/:current.id`. `current` `null`: "No advisory fee schedule in NZD. This account is not charged." |
| Later rates | One line per row of `upcoming`: "From 2027-02-08: 0.9% to 500,000.00 · 0.7% to 1,000,000.00 · 0.5% above", a link to its schedule |
| Accrued, not billed yet | `accruedAdvisoryFee` with "up to <advisoryFeeAccruedThrough>", shown when above 0. Under it: "The daily run adds each day two days later, when the value of that day is stored. A month is billed by the run of the 2nd of the next month (UTC)." |
| Unpaid | `unpaidAdvisoryFee`, shown when above 0, with the sentence below |

The sentence at an unpaid fee follows the portfolio assignment the page already reads (P13):

| Account | Sentence |
| --- | --- |
| No Active assignment | "The next daily run takes it from cash that is not reserved. Sell a holding, or ask the customer to pay in." |
| Active assignment | "The next daily run takes it from cash that is not reserved. This account follows a portfolio: start a rebalance, and its plan sells enough to pay the fee." |

### The advisory fee of an account (`/accounts/:id/advisory-fee`)

The tab **Advisory fee** of the account page, under the header of the account, which names it (page structure PS10, PS14); the page has no title of its own. The route of an External account, which has no such tab, shows "An External account pays no advisory fee." and sends no request but the account read. The tab has the rates, the accrued amount and the unpaid fee as the summary above, then two tables.

**Charges** (`GET /accounts/{id}/advisory-fee-charges`, 20 to a page, the latest period first):

| Column | Source |
| --- | --- |
| Period | "<periodFrom> to <periodTo>", a link to the charge page |
| Days | `days` |
| Average value | `averageValue` |
| Charge | `amount` |
| Collected | `collectedAmount` |
| Waived | `waivedAmount`, or "—" when 0 |
| Unpaid | `unpaidAmount`, in red when above 0 |
| Status | Worked out in the page, below |

| Status | When |
| --- | --- |
| Paid | `unpaidAmount` 0 and `waivedAmount` 0 |
| Waived | `unpaidAmount` 0, `waivedAmount` above 0 and `collectedAmount` 0 |
| Part paid, rest waived | `unpaidAmount` 0, and both others above 0 |
| Part paid | `unpaidAmount` above 0 and `collectedAmount` above 0 |
| Unpaid | `unpaidAmount` above 0 and `collectedAmount` 0 |

The status is a status badge with its word and the tone of [adviser-portal-page-pass.md](adviser-portal-page-pass.md), "Tones" (PP3), on this table and on the charge page.

A checkbox "Unpaid only" sends `unpaid=true`. With no charge: "No advisory fee has been billed on this account yet."

**Daily amounts** (`GET /accounts/{id}/advisory-fee-accruals`, 20 to a page, the newest day first):

| Column | Source |
| --- | --- |
| Day | `date`, a link to `/accounts/:id/valuation?date=<date>`, the stored valuation the amount was worked out on ([adviser-portal-valuation-of-a-day.md](adviser-portal-valuation-of-a-day.md)) |
| Value | `value`. With `complete` `false`, under it: "Incomplete valuation: a holding had no price on this day, so the fee was worked out on the rest." |
| Rate a year | `ratePercent` with "%", a link to `/fees/advisory/:scheduleId` |
| Amount | `amount`, 8 decimals |
| Billing | `chargeId` set: "Billed", a link to the charge page. `chargeId` `null` and `billable` `true`: "Not billed yet". `chargeId` `null` and `billable` `false`: "Never billed", with "Accrued before the account was closed. It is not charged." |

A filter "Billing": All, Billed (`billed=true`), Not billed (`billed=false`). Two date inputs, From and To, send `from` and `to`. With no row: "No day has been accrued on this account yet."

### One charge (`/accounts/:id/advisory-fee/charges/:chargeId`)

`GET /accounts/{id}/advisory-fee-charges/{chargeId}`.

| Item | Binding |
| --- | --- |
| Period | "<periodFrom> to <periodTo> (<days> days)" |
| Average value | `averageValue` |
| Accrued | `accruedAmount`, 8 decimals |
| Charge | `amount` |
| Collected, Waived, Unpaid | `collectedAmount`, `waivedAmount`, `unpaidAmount`; the status of the table above |
| Charged at | `chargedAt` |
| Run | For a TenantAdmin, a link "Advisory fee run" to `/fees/advisory-runs/:runId`. An Adviser sees no run line |
| Collections | A table from `collections`, oldest first: Booked at, Amount, and a link to `/transactions/:transactionId`. With none: "Nothing collected yet." |
| Waiver | With `waiver`: "Waived 64.38 NZD on 2027-05-04 14:10 by Tina Admin: Hardship, agreed with the client" |
| Days of this charge | The Daily amounts table with `chargeId=<chargeId>`, without the Billing column and its filter |

For A1 on Wednesday 5 May: "2027-04-01 to 2027-04-30 (30 days)", average value `800,000.00`, accrued `595.89041100`, charge `595.89 NZD`, collected `400.00 NZD`, unpaid `195.89 NZD`, "Part paid", one collection of `400.00 NZD`.

### Waive (`POST /accounts/{id}/advisory-fee-charges/{chargeId}/waive`)

A TenantAdmin sees a "Waive" button on the charge page while `unpaidAmount` is above 0, whatever the status of the Account. An Adviser never sees it.

| Step | Behaviour |
| --- | --- |
| Dialog | "Waive 64.38 NZD? The firm gives this amount up. No transaction is written, and a waiver cannot be undone." A required note, 1 to 500 characters, labelled "Why is it waived?" |
| Confirm | Sends `{ note, rowVersion }` with the `rowVersion` of the item the page holds. No `Idempotency-Key` |
| 204 | The page reads the charge and the account again |
| 409 `stale_row_version` | "This charge changed. Check it and try again.", and the page reads the charge again. The dialog closes; the amount in a new dialog is the new unpaid amount |
| 400 | `errors.Note` at the note. The sentence of any other 400 (nothing unpaid) is shown, and the page reads the charge again |

### A `Fee` Transaction of the advisory fee

A Transaction is **an advisory fee collection** when its `advisoryFee` is not `null`. It has one cash leg, of role `Fee`.

| Page | Change |
| --- | --- |
| `/transactions/:id` | The type reads "Advisory fee". The Source line (D26) reads "Advisory fee run" for `AdvisoryFeeRun`; a TenantAdmin also sees a link "Advisory fee run" to `/fees/advisory-runs/:source.id`. A section "Advisory fee": the sentence below, and a link "View the charge" to `/accounts/:accountId/advisory-fee/charges/:chargeId`, with the `accountId` of the `Fee` leg. The line under the amount of the `Fee` leg reads "Advisory fee 400.00 NZD. Average value of the period 800,000.00 NZD." in place of the line of F13, with no schedule link. Reverse is not offered (D27 already hides it for this source). |
| `/transactions` | The Type cell reads "Advisory fee". The Cash column is as today: "fee -400.00 NZD". |
| `/accounts/:id` activity | The Type cell reads "Advisory fee". The Amount is the leg, `-400.00 NZD`, with no "incl. fee" line: the row is the fee. |

| Collection | Sentence |
| --- | --- |
| The `Fee` leg is less than `advisoryFee.chargeAmount` | "This transaction collected 400.00 NZD of the charge of 595.89 NZD for 2027-04-01 to 2027-04-30 (30 days)." |
| The `Fee` leg equals `advisoryFee.chargeAmount` | "This transaction collected the charge of 615.96 NZD for 2027-05-01 to 2027-05-31 (31 days)." |

### Forms that show available cash

| Form | Change |
| --- | --- |
| Withdraw (D45, D75), transfer and convert from a Custodial account (D19, D75) | When the from account's `unpaidAdvisoryFee` is above 0, a line under "Available to withdraw": "An advisory fee of 195.89 NZD is unpaid and is taken off first." |
| Place order (D70) | The same line above the form when the account's `unpaidAdvisoryFee` is above 0. The preview sentence is as today. Since [adviser-portal-place-order.md](adviser-portal-place-order.md) (UI7) the unpaid fee is also a row of the Cash card beside the form, "Advisory fee unpaid" (PO12); the line above the form stays |

A refused request shows the server's sentence as today; it names the unpaid fee (advisory-fee-collection R19).

### Accounts list (`/accounts`)

A checkbox "Unpaid advisory fee" above the table sends `hasUnpaidAdvisoryFee=true`, and is kept in the address as `?unpaidFee=1`. A row whose `unpaidAdvisoryFee` is above 0 shows "Fee unpaid 195.89 NZD" under its cash balance, with or without the filter. With the filter and no row: "No account has an unpaid advisory fee."

Since [adviser-portal-accounts-list.md](adviser-portal-accounts-list.md) (UI6) the checkbox is one of the filters of the page, the list holds the Open accounts by default, and the sentence with no row is the first case of its "No row". A Closed account owes no fee, so the filter finds the same rows. FA29 keeps its text.

### Close account (`/accounts/:id/close`)

The page works out one estimate from the account item, with `dp` the decimal places of the currency:

```text
fee       = unpaidAdvisoryFee + round(accruedAdvisoryFee, dp, half away from zero)
payout    = round down(max(0, cashBalance − fee), dp)
shortfall = max(0, fee − round down(cashBalance, dp))
```

It is an estimate: the request accrues the days that are stored and not accrued yet, and posts the final interest first (advisory-fee-at-closure R2, R3). The remainder that is written off is as today, the part of the cash below the minor unit.

| Item | Binding |
| --- | --- |
| Cash balance | As today |
| Advisory fee, taken first | Shown when `fee` is above 0: "about 98.55 NZD", and under it "unpaid 0.00 NZD, accrued and not billed yet 98.55 NZD" |
| To pay out | `payout`; with `fee` above 0 it reads "about 199,737.07 NZD" |
| Written off | As today |
| Sentence, `fee` above 0 | "The advisory fee is worked out when you confirm, up to the last valued day, so it can be a little higher. The withdrawal shows the amount that is paid." The sentence about accrued interest (D62) stays |
| Sentence, `shortfall` above 0 | "The cash may not cover the advisory fee: about 40.84 NZD would be left unpaid. A firm administrator can close the account and waive it." |
| Waive (TenantAdmin only) | A checkbox "Waive the advisory fee that the cash does not cover", not ticked. It is shown when `shortfall` is above 0, and after a Confirm on this page was answered 400 with a message at `AccountId` while `fee` is above 0. Changing it ends the review step |
| To | The select of D54, shown when `payout` is above 0, and after a Confirm was answered 400 with a message at `NominatedBankAccountId` |

Confirm sends `waiveAdvisoryFee: true` only when the box is ticked; otherwise the field is left out. A 400 is shown as today: the sentence at `AccountId` above the checklist. A 403 shows "Only a firm administrator can waive an advisory fee."

Review sentences:

| Case | Sentence |
| --- | --- |
| `payout` above 0, `fee` 0 | As today (D54) |
| `payout` above 0, `fee` above 0 | "Pay about 199,737.07 NZD to ANZ J Smith ****8900, after an advisory fee of about 98.55 NZD, and close the account when the bank has paid. A firm administrator must approve the payment. Until then the account accepts no new activity." |
| `payout` 0, `fee` above 0, `shortfall` 0 | "Close the account now. The advisory fee takes the cash." |
| `shortfall` above 0, the box ticked | "Close the account now. The advisory fee takes the cash, and about 40.84 NZD of it is waived: the firm gives it up. A waiver cannot be undone." |
| `shortfall` above 0, the box not ticked | "Close the account now. The cash may not cover the advisory fee; the request is then refused and nothing is written." |

For G on Thursday 20 May at 13:10: cash `199,835.62`, `accruedAdvisoryFee` `93.07862789` (17 rows; the day of 18 May is stored and not accrued yet), so the page shows "about 93.08 NZD" and "about 199,742.54 NZD". The request collects 98.55 and the withdrawal is 199,737.07. For H on Friday 21 May: cash `3.00`, `accruedAdvisoryFee` `43.83709590`, so `fee` 43.84, `payout` 0 and `shortfall` 40.84.

### The fee of a closure on the account page

When the account item has a `closure`, the page reads `GET /accounts/{id}/closures/{closure.id}` for the two amounts.

| Account | Change |
| --- | --- |
| Closing (D55) | With `advisoryFeeCollected` above 0 the banner gains, after the payout sentence: "An advisory fee of 98.55 NZD was taken first." |
| Closed by a `Completed` closure (D55) | Under "Closed by account closure on <date>": "Advisory fee taken at the closure: 3.00 NZD." when `advisoryFeeCollected` is above 0, and "Advisory fee waived at the closure: 40.84 NZD." when `advisoryFeeWaived` is above 0 |

While the read has not answered, and when it fails, the banner and the line are as today.

### Bank reconciliation

The run page (D51) labels the item kind `AdvisoryFees` "Advisory fees held in the trust account", among the known differences.

---

## Acceptance (FA)

| ID | Behaviour |
| --- | --- |
| FA1 | `/fees/trade` and `/fees/advisory` show the tabs Trade fees and Advisory fees, each a link to its route, with the tab of the route selected. `/fees` still redirects to `/fees/trade`. The line under the title and the New schedule button follow the tab. |
| FA2 | `/fees/advisory` lists `GET /fees/advisory-schedules` grouped by currency with the columns above. An empty list shows the empty message. |
| FA3 | Each row shows the state from the State table. There is no "Scheduled, locked". |
| FA4 | A TenantAdmin sees New schedule. An Adviser does not, and `/fees/advisory/new` and `/fees/advisory/:id/edit` render `/forbidden` for an Adviser. |
| FA5 | Create posts `POST /fees/advisory-schedules` with `currency`, `effectiveFrom` and `bands`, without `tenantId`, a minimum or a cap. 201 → `/fees/advisory/{id}`. |
| FA6 | The band editor keeps the first `from` at 0, allows 1 to 10 bands, and blocks submit while "From" is not ascending. |
| FA7 | The detail of a pending row offers Edit and Delete to a TenantAdmin. The detail of a row in effect offers neither and says why. An Adviser never sees Edit or Delete. |
| FA8 | Edit sends `PUT /fees/advisory-schedules/{id}` with `rowVersion` and without `currency`. 204 → detail. 409 `stale_row_version` → the reload message; the form does not resend the old version. |
| FA9 | 409 `advisory_fee_schedule_in_effect` on edit or delete → the in-effect message, the item is fetched again, and Edit and Delete disappear. The page branches on `code`, not on 409 alone. |
| FA10 | Delete asks for confirmation, then sends `DELETE /fees/advisory-schedules/{id}`. 204 → back to `/fees/advisory`. |
| FA11 | The effective-from field explains the first day: "Dates are UTC days. A schedule from 1 Dec is used for the value of each account at the end of 1 Dec (UTC) and of every day after it. From that day on it cannot be changed." Under the form: "Accounts are charged from this date. The fee of a month is taken from the account's cash early in the next month. To stop charging, add a schedule with one band at 0%." |
| FA12 | A 400 with `errors.EffectiveFrom` (not after today, or a duplicate date) shows under the effective-from field. |
| FA13 | The create and edit forms and the detail page show the preview with the bindings above. A change sends one request after 300 ms; a late response does not overwrite a newer one; no request is sent while the form fails its own checks; a preview 400 puts its `errors` under the form fields. The page does no fee arithmetic. |
| FA14 | An unknown or other-tenant schedule id, run id, account id or charge id → "Not found" on that URL, not 403. |
| FA15 | A TenantAdmin sees "Advisory fee runs" as the third tab of the Fees page (page structure PS27). `/fees/advisory-runs` lists the runs with the columns above, and the filter sends the `trigger` of its option, "Daily runs" first. A run of an account closure links to its account. |
| FA16 | `/fees/advisory-runs/:id` shows the figures of the run, who ran it, "Billed up to" and the totals per currency. The note is above the table and on the run page. There is no start button. |
| FA17 | An Adviser does not see the button. On either run route a 403 shows "Only a firm administrator can see advisory fee runs." |
| FA18 | The header of a Custodial account shows "Advisory fee unpaid" when `unpaidAdvisoryFee` is above 0. "Available" shows `availableCash` as sent, and the line under it when it is below 0. A is `-195.89 NZD` with the line; after its deposit it is `804.11 NZD` without it. An External account shows neither. |
| FA19 | The summary at the head of the tab Advisory fee of the account page (page structure PS14) is shown by the table of its section: the four kinds of account, and not at all when there is nothing to say. An Open account shows the rate that applies today, or the sentence when none does, and one line per later rate. The schedule read is sent only for an Open Custodial account that is not closing. |
| FA20 | The section shows the accrued amount with its date and its note when it is above 0, and the unpaid fee with the sentence of the account's assignment when it is above 0. F reads "This account follows a portfolio: start a rebalance, and its plan sells enough to pay the fee." |
| FA21 | `/accounts/:id/advisory-fee`, the tab Advisory fee of the account page, shows the rates, the accrued amount and the unpaid fee, the Charges table with its status and "Unpaid only", and the empty message. An External account shows its sentence and no table. |
| FA22 | The Daily amounts table shows each row with the columns above: the day links to the valuation of that day, an incomplete day has its line, and Billing reads "Billed" with a link, "Not billed yet" or "Never billed" from `chargeId` and `billable`. The Billing filter and the two dates send `billed`, `from` and `to`. |
| FA23 | The charge page shows the figures, the collections with their Transactions, the waiver and the days of the charge (`chargeId` filter). A TenantAdmin sees the link to the run; an Adviser does not. |
| FA24 | A TenantAdmin sees Waive while `unpaidAmount` is above 0, also on a Closed account. The dialog names the amount and asks for a note. Confirm sends `{ note, rowVersion }`. 204 reloads the charge and the account. An Adviser sees no button. |
| FA25 | A 409 `stale_row_version` on a waive shows the reload message and reads the charge again. A 400 at `Note` is shown at the note; any other 400 shows its sentence. |
| FA26 | An advisory fee collection reads "Advisory fee" as its type on `/transactions/:id`, on `/transactions` and in the activity of `/accounts/:id`. Its activity row shows the leg with no "incl. fee" line. A trade with a `Fee` leg is as before (F13). |
| FA27 | `/transactions/:id` of an advisory fee collection shows the Source "Advisory fee run", the section with its sentence for a part and for the whole of a charge, the link to the charge, and the line of the `Fee` leg. A TenantAdmin sees the link to the run. Reverse is not offered. |
| FA28 | The Withdraw, transfer, convert and Place order forms show the line about the unpaid fee when the account owes one, and not otherwise. |
| FA29 | `/accounts` has the checkbox, which sends `hasUnpaidAdvisoryFee=true` and is kept in the address. A row that owes shows "Fee unpaid" under its cash balance. An Adviser's list holds only the accounts of assigned Customers, as before. |
| FA30 | The Close account page shows "Advisory fee, taken first" and "about" at the payout when the estimate is above 0, with the sentence. With `accruedAdvisoryFee` and `unpaidAdvisoryFee` both 0 the page is as before. The examples of G and H show their figures. |
| FA31 | With a shortfall the page shows the sentence. A TenantAdmin then sees the waive box, not ticked, and also after a 400 at `AccountId` while the estimate is above 0. An Adviser never sees it. Confirm sends `waiveAdvisoryFee: true` only when it is ticked. A 403 shows its sentence. |
| FA32 | The "To" select is shown when the estimated payout is above 0, and after a 400 at `NominatedBankAccountId`. The review step shows the sentence of its case. |
| FA33 | The page of a closing account, and of an account closed by a closure, shows the fee the closure took and the fee it waived, from the closure item. With both 0, or without an answer, the page is as before. |
| FA34 | The bank reconciliation run page labels `AdvisoryFees` "Advisory fees held in the trust account". |
| FA35 | Every call goes through the BFF `/api` prefix. No token storage in the SPA. The pages add no request to a page that shows no advisory fee: an External account sends none of the new reads. |

---

## Tests

Portal tests assert the tab row on both tab routes and the role gates of the new routes; the state labels from fixed `effectiveFrom` and today; the bodies sent by create, edit, delete and preview, and both 409 codes; the preview debounce and the late-response rule; the run list with its filter and the run page, and the sentence of a 403; the cash rows of A before and after its deposit; the section for the four kinds of account, when it is hidden, and that an External account sends no new request; the two sentences at an unpaid fee; the two tables of the advisory fee page with their filters; the status of a charge for the five cases; the charge page for both roles; the waive dialog, its body, a 204, a 409 and a 400; the type label, the section and the two sentences of an advisory fee collection, and an activity row without "incl. fee"; the line on the four forms; the checkbox of the accounts list; the estimate of the Close account page for G, for H and for an account that owes nothing, the waive box by role and after a refusal, the body with and without `waiveAdvisoryFee`, and the five review sentences; the fee of a closure on the account page; and the reconciliation label. The time zone of the tests is `Pacific/Auckland`.

Do not re-prove here what the server decides: an accrual, a charge, what a run collects, available cash, which write is refused, who may waive, what a closure takes, or tenant isolation.

---

## Messages

| Situation | Message |
| --- | --- |
| The line of the Advisory fees tab | Rates are per year, on the value of each Custodial account, cash included. Each day is charged at the schedule in effect on that day. External accounts are not charged. |
| No schedules | No advisory fee schedules yet. No account is charged until a schedule starts. |
| Row in effect (FA7, FA9) | This schedule has reached its first day, so it can't be changed. Add a new schedule with a later date instead. |
| Stale `rowVersion` on a schedule | Someone else changed this schedule. Reload to see the latest version. |
| Delete confirmation | Delete this schedule? Days from {effectiveFrom} will be charged at the schedule before it, or not at all if there is none. |
| Preview while the form is incomplete | Complete the bands to see a preview. |
| Too many preview values | You can preview up to 5 values. |
| Under the preview | A real day is charged on the stored value of the account on that day. This is not a quote. |
| The runs, an Adviser | Only a firm administrator can see advisory fee runs. |
| The runs note | The daily run works out each day two days later, when the value of that day is stored. The run of the 2nd bills the month before. Every run collects what is unpaid from cash that is not reserved. |
| Available below 0 | Below 0: the unpaid advisory fee is more than the cash that is not reserved. Nothing can be withdrawn or spent until the fee is paid or waived. Cash coming in is still booked. |
| Accrued, not billed yet | The daily run adds each day two days later, when the value of that day is stored. A month is billed by the run of the 2nd of the next month (UTC). |
| Never billed | Accrued before the account was closed. It is not charged. |
| Waive, the dialog | Waive 64.38 NZD? The firm gives this amount up. No transaction is written, and a waiver cannot be undone. |
| A charge that changed | This charge changed. Check it and try again. |
| The line on a form | An advisory fee of 195.89 NZD is unpaid and is taken off first. |
| Waive at a closure, an Adviser's token | Only a firm administrator can waive an advisory fee. |

The other words are in the sections that bind them.

---

## Points confirmed

Accepted 2026-12-02 as recommended. Each point states the choice, written into the sections above, and the alternative that was not taken.

1. **Three portal specs, one per portal, and no Feature Spec.** Recommended: roadmap AF4 asks for one page contract per portal, and every route and field the pages need has landed with AF1 to AF3. Each portal is built and tested apart, so each file can be accepted apart. Alternatives: one file in this folder that carries the rows of the other two portals, as the steps of the ledger replay roadmap did; or rows straight into the accepted page contracts, with no `review`.
2. **A second tab on the Fees page, with a route of its own.** Recommended: adviser-portal-fees left "other fee kinds and their tabs" to this step, the roadmap says "as the Trade fees tab", and a tab that is a route can be linked to from an account. Alternative: a nav item "Advisory fees", as "Interest rates" has.
3. **The form is the trade fee form without a minimum and a cap, and the preview is the server's.** Recommended: the same band editor, one calculation for a preview and an accrual (advisory-fee-accrual R12), and C# `decimal` instead of JS floating point. Alternative: a preview in TypeScript.
4. **Three states, no "Scheduled, locked".** Recommended: an advisory fee schedule is in effect from its first day and never before it (advisory-fee-accrual R5), so the fourth state of the Trade fees tab cannot occur. Alternative: keep the four labels for likeness.
5. **A TenantAdmin reads the firm's runs in this portal.** Roadmap AF4 names the run section for the Back Office only. Recommended: a TenantAdmin holds `advisory-fee-runs.read`, the BFF proxies `/fees`, and the run is where a firm sees what a day billed and collected; the Interest runs page is the pattern (D60). It also gives the charge and the `Fee` Transaction something to link to. Alternative: the Back Office only, and no link from a charge.
6. **The runs list starts on the daily runs.** Recommended: every account closure that takes a fee stores a run of its own (advisory-fee-at-closure R6), and they would push the daily runs off the first page. Alternative: one list of all triggers.
7. **The unpaid fee is a row of the cash figures, and "Available" keeps its minus sign.** Recommended: the roadmap asks that the available cash below 0 is explained, and the three figures then add up on the page: cash, less reserved, less the unpaid fee. The server's refusals print 0.00 for a figure below 0 (advisory-fee-collection R19); the page shows the account item as it is. Alternative: show 0 with a note, as the refusals do.
8. **One section on the account page, and a page of its own for the charges and the days.** Recommended: the account page is long already, and most accounts need only the rate, the accrued amount and whether something is unpaid. The second page explains a fee: each charge, and each day with a link to the stored valuation it was worked out on (roadmap §3). Alternative: the two tables on the account page.
9. **A charge has a page, and Waive is there.** Recommended: a waiver is final and is for one charge, so the TenantAdmin reads the charge, what was collected and its days before giving the rest up. The dialog names the amount, and the `rowVersion` makes sure it is the amount that is waived (advisory-fee-collection R22). Alternative: a Waive action on each row of the Charges table.
10. **The sentence at an unpaid fee says what to do, by assignment.** Recommended: on an assigned account an Adviser cannot sell by hand, and nothing sells by itself (roadmap Q9; advisory-fee-collection R20), so the page names the rebalance. Alternative: one sentence for every account.
11. **The Close account page shows an estimate, worked out from two fields of the account item.** Recommended: the fee a closure takes is the unpaid fee plus the rows not billed yet, rounded (advisory-fee-at-closure R4, R5), and the account item holds both. The estimate is exact unless a day is stored and not accrued yet, or interest is posted first; the page says "about", and the withdrawal shows the amount. It is a sum, not a fee worked out from rates. Alternative: a preview route on the server, which is a Feature Spec (advisory-fee-at-closure point 13).
12. **The waive box is offered to a TenantAdmin when a shortfall is expected, or after a refusal.** Recommended: advisory-fee-at-closure point 4 wants no waiver to be a surprise: the TenantAdmin reads the amount and then says so. The page shows the expected amount first, and the box is never ticked by itself. The second condition covers an estimate that was too low; it does not read the text of the server's message. Alternatives: the box for a TenantAdmin on every closure; or only after a refusal, which makes the first Confirm fail on purpose.
13. **The page does not stop an Adviser whose closure will be refused.** Recommended: the estimate can be wrong in the Customer's favour when interest is posted first, and the server decides. The page says who can close the account. Alternative: disable Confirm for an Adviser while a shortfall is expected.
14. **The "To" select follows the estimate, and comes back after the server asks for a bank account.** Recommended: with a fee the page can expect no payout where the server finds one, and the reverse. The same rule closes a gap the page has today (found while writing). Alternative: always show the select on an account with cash or accrued interest.
15. **An advisory fee collection is told by `advisoryFee`, and reads "Advisory fee".** Recommended: the type `Fee` is generic, and a later standalone fee reuses it with another kind (advisory-fee-collection R11). Alternative: label every `Fee` Transaction "Advisory fee".
16. **The accounts list gets the filter, and no other page does.** Recommended: it is how a firm finds the accounts that owe (advisory-fee-collection point 17), within the caller's scope. Alternatives: a count beside the Accounts nav item; a card on the Dashboard; a mark on the accounts table of the customer page.
17. **The acceptance ids are `FA`, and no glossary term is added.** Recommended: "Advisory fee", "Advisory fee schedule", "Advisory fee accrual", "Advisory fee run", "Advisory fee charge", "Unpaid advisory fee", "Billing period" and "Available cash" are glossary terms already. "Advisory fee collection" and "daily amount" are words of the pages, explained here. Alternative: `AF`, which the roadmap uses for its items.

### Found while writing

- **The pages already show the fee, without words.** Since AF2 a `Fee` Transaction shows the type "Fee" and the source "AdvisoryFeeRun" as sent, the fee line reads "Advisory 400.00 NZD on 800,000.00 NZD", and the reconciliation item reads "AdvisoryFees" (advisory-fee-collection §9). Nothing breaks.
- **An activity row of a `Fee` Transaction counts the fee twice in words.** The account activity shows `-400.00 NZD` and under it "incl. fee 400.00 NZD", the line of F13 for a trade. FA26 drops the line for an advisory fee collection.
- **"Available" is shown below 0 today, with no row that explains it.** The header prints `availableCash` as sent, and "Available to withdraw" is `0.00`.
- **The Close account page hides the "To" select when its own payout is 0.** An account with less than one minor unit of cash and accrued interest gets a 400 that asks for a bank account, at a select that is not on the page. The page has had this since interest-run R33. FA32 shows the select after that 400.
- **The Close account page cannot send `waiveAdvisoryFee`.** Since AF3 a TenantAdmin closes an account whose cash does not cover the fee through the API, or waives each charge first (advisory-fee-at-closure §9). FA31 ends that.
- **The estimate of a closure is short by one day for half an hour a day.** Between the valuation run at 13:00 UTC and the advisory fee run at 13:30 UTC the newest stored day is not accrued yet, and a closure accrues it (G of advisory-fee-at-closure §1.1). The page says "about".
- **An Adviser cannot read a run.** `advisory-fee-runs.read` is a TenantAdmin's, so the charge page and the transaction page link to the run for a TenantAdmin only, and an Adviser sees "Advisory fee run" as text.
- **A schedule can be deleted only before its first day, and a firm cannot stop charging but with a zero band** (advisory-fee-accrual R6). The form says so (FA11).
- **A firm that sets its first schedule charges every Custodial account in that currency from that date.** There is no notice period and no fee plan per Customer (roadmap §6). The form says the first half (FA11); the second is not a page question.
- **The order preview carries `availableCash`.** The page prints it in the preview sentence as sent. FA28 adds a line and changes no figure.

---

## Still open

- A preview of a closure from the server, in place of the estimate (advisory-fee-at-closure point 13).
- A firm-wide list of charges, and the total a firm is owed (advisory-fee-collection point 17).
- A count of accounts with an unpaid fee beside the nav, and a notice to the Adviser or the Customer.
- The unpaid fee on the accounts table of the customer page and on the Dashboard.
- The fee a rebalance sets aside, on the page of a rebalance.
- Starting a run from this portal.
- An in-kind transfer out on an account that owes a fee ([in-kind-transfers](../features/in-kind-transfers.md), "Still open"). The transfer form shows nothing about the fee.
- GST on the advisory fee, a minimum fee, fee plans and the fee sweep (roadmap §6). Each changes these pages when it is opened.

---

## Changes to other docs

Made when this file was accepted (2026-12-02). Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [adviser-portal-fees.md](adviser-portal-fees.md) | "Current slice": the Advisory fees tab is this file, and "Other fee kinds and their tabs" goes from Out. Routes: the tab row is on `/fees/trade` too. F1, F2: two tabs. F13: an advisory fee collection has no "incl. fee" line. A section "Advisory fees" that points here. History row |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | Routes: the two account routes, and `/fees/advisory-runs`. D26: the label of `AdvisoryFeeRun`. D44, D69: the row "Advisory fee unpaid" and the line under "Available". D45, D70, D75: the line on the forms. D51: the label of `AdvisoryFees`. D54, D55: the fee and the waive option of a closure. D6: the filter of the accounts list. A section "Advisory fees" that points here. History row |
| [adviser-portal.md](adviser-portal.md) | The page slices name this file, where the Fees pages are listed |
| [README.md](README.md) | The row of this file: accepted |
| [features/advisory-fee-accrual.md](../features/advisory-fee-accrual.md) | §2 Out, §9 and "Still open": the pages are the three files of AF4 |
| [features/advisory-fee-collection.md](../features/advisory-fee-collection.md) | §2 Out, §9 and "Still open": the same; the label of `AdvisoryFees` |
| [features/advisory-fee-at-closure.md](../features/advisory-fee-at-closure.md) | §2 Out, §9 and "Still open": the Close account page shows the fee and has the waive option; a preview stays open |
| [features/account-closure.md](../features/account-closure.md) | §9: the rows D54 and D55 as changed |
| [features/trade-fees.md](../features/trade-fees.md) | §9: the Fees page has a second tab |
| [features/bank-reconciliation.md](../features/bank-reconciliation.md) | §9: the label of `AdvisoryFees` |
| [features/bff-adviser-portal.md](../features/bff-adviser-portal.md) | §8.3: the `/fees` and `/accounts` rows name this file; no prefix added |
| [advisory-fee-roadmap.md](../roadmaps/advisory-fee-roadmap.md) | AF4 and §8 step 4: accepted, for this portal. §3: the target rows a page closes |
| [function-plan.md](../function-plan.md) | §5, the fees line: the Adviser Portal pages |
| [docs/README.md](../README.md), [future-plans.md](../future-plans.md) | The roadmap row and step 4: this file accepted |

---

## History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/adviser-portal/adviser-portal-advisory-fees.md`).

| Date | With | Section |
| --- | --- | --- |
| 2026-12-03 | [adviser-portal-accounts-list](adviser-portal-accounts-list.md) | Accounts list: the checkbox is one of the filters of the page, the list opens on the Open accounts, and the sentence with no row is the first case of "No row" |
| 2026-12-03 | [adviser-portal-place-order](adviser-portal-place-order.md) | Forms that show available cash, Place order: the unpaid fee is also a row of the Cash card; FA28 keeps its text |
| 2026-12-03 | [adviser-portal-page-pass](adviser-portal-page-pass.md) | The advisory fee of an account: the status of a charge is a status badge with its tone |
| 2026-12-03 | [adviser-portal-page-pass](adviser-portal-page-pass.md) | The implementation note on the transactions list: an advisory fee collection reads "fee -400.00 NZD" in the Cash column |
| 2026-12-04 | [adviser-portal-page-structure](adviser-portal-page-structure.md) | The Fees page tabs, FA15: Advisory fee runs is a third tab, and the button goes. The "Advisory fee" section and the advisory fee of an account, FA19–FA21: the section is the summary of the tab Advisory fee of the account page, and the link "Charges and daily amounts" goes |
| 2026-12-27 | [adviser-portal-fund-charges.md](adviser-portal-fund-charges.md) | The fee leg of a Transaction reads "Advisory fee" for `Advisory` (its FC18). Accepted, landed 2026-12-27 |
