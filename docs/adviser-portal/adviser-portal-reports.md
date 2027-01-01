---
title: Adviser Portal — Reports
status: accepted
language: en
created: 2026-10-14
updated: 2027-01-01
related:
  - ../features/trade-confirmation.md
  - adviser-portal.md
  - adviser-portal-dashboard.md
  - adviser-portal-closed-tax-year.md
  - adviser-portal-page-structure.md
  - frontend-conventions.md
  - ../function-plan.md
  - ../features/reports.md
  - ../features/bff-adviser-portal.md
  - ../adr/0017-background-worker.md
  - ../features/bank-reconciliation.md
  - ../features/valuation-history.md
  - ../features/fif-report.md
  - ../features/income-summary.md
  - ../features/performance-report.md
  - ../features/report-schedule-period.md
  - ../features/report-batches.md
  - ../features/compliance-role.md
---

# Adviser Portal — Reports

Phase 3 page slice. Backend contract lives in [features/reports.md](../features/reports.md) (accepted, landed `a7145dc`). This file owns the Adviser Portal routes, page structure, field bindings, states, and acceptance for the two first-phase report entry points. It is not a Feature Spec.

Both entry points talk to `webapi` through the existing BFF. The BFF allow-list already includes the `/reports` prefix. Session remains the BFF cookie. All API calls go through `/api`. Do not re-introduce SPA token storage or `/callback`.

**Status is `accepted`.** Implementation follows this file and the Feature Spec. Construction detail may live in [frontend-implementation-notes.md](frontend-implementation-notes.md).

Backend prerequisites (landed):

- Report catalog, TenantReports grants, ReportSchedule, ReportExecution (`0019_reports.sql`).
- Shared pipeline + generators for Customer Transactions and Adviser Balances.
- Hangfire worker (ADR 0017). PDF via QuestPDF. Shared volume for result files.
- Policies: `reports.customer.read` / `reports.customer.create` and `reports.book.read` / `reports.book.create`. Customer has the customer read and create policies (create is a request for self only; reports R5). TenantAdmin and Adviser have all four; TenantAdmin also has `reports.tenant.read` / `reports.tenant.create`. SystemAdmin has none of them.
- TestSeed and `webapi --seed-demo` grant the seven seeded reports to the demo tenant, the seventh the Customer Statement ([customer-statement](../features/customer-statement.md) R37, landed 2026-12-08). An eighth, the Trade Confirmation, is granted by the same rule ([trade-confirmation](../features/trade-confirmation.md) R34; accepted 2026-12-09, landed 2026-12-09). A ninth, the Funds Under Management Report (`1f4c7a92-8d3e-4b65-9c07-6a2e5d8b3c99`, scope `Tenant`), likewise ([funds-under-management-report](../features/funds-under-management-report.md) R22, R45; accepted 2026-12-10, landed 2026-12-10). A tenth, the Fee Income Report (`5d8a2f60-3c1e-4a97-b2d4-9e6f1c7a3baa`, scope `Tenant`), likewise ([fee-income-report](../features/fee-income-report.md) R22, R44; accepted 2026-12-10, landed 2026-12-10). An eleventh, the Custodian Reconciliation Report (`8b2e6d47-4f9a-4c13-a8e5-7d0c2f6a1ebb`, scope `Tenant`), likewise ([custodian-reconciliation-report](../features/custodian-reconciliation-report.md) R1, R20; accepted 2026-12-11, landed 2026-12-11). A twelfth, the Due Diligence Register (`4c9e7b15-2a6d-4f83-b1c7-8e3f0d5a2acc`, scope `Tenant`), likewise ([due-diligence-file-and-register](../features/due-diligence-file-and-register.md) R32, R52; accepted 2026-12-16, landed 2026-12-17).
- Seeded PublicIds (stable):
  - Customer Transactions: `8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f11` (code `customer-transactions`, scope `Customer`).
  - Adviser Balances: `5a9d3c70-2e84-4b1f-8c36-7f1e0a9d5b22` (code `adviser-balances`, scope `Book`).
  - Bank reconciliation: `3e7b9d14-6c2a-4f58-b0e1-9a4d2c7f8e33` (code `bank-reconciliation`, scope `Tenant`).
  - FIF Report: `7d2f6b48-1a9c-4e35-a7d0-5c8e3b1f9a44` (code `customer-fif`, scope `Customer`, manual only).
  - Tax Year Income Summary: `4b6e2d91-3f7a-4c18-9d52-8a1e7c0b6f55` (code `customer-income-summary`, scope `Customer`, manual only).
  - Performance Report: `2c8f5a36-9e1d-4b74-8a63-1f5d9c2e7b66` (code `customer-performance`, scope `Customer`; manual and scheduled since [report-schedule-period](../features/report-schedule-period.md) landed).
  - Customer Statement: `9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77` (code `customer-statement`, scope `Customer`, manual and scheduled; [customer-statement](../features/customer-statement.md), landed 2026-12-08).
- The Fund Update (`fund-update`, scope `Tenant`, manual only; [fund-update](../features/fund-update.md) R31, landed 2026-12-29), for [Fund Update](#fund-update).
- The Limit Breach Report (`limit-breach-report`, scope `Tenant`, manual only; [fund-limits](../features/fund-limits.md) R26, landed 2026-12-29), for [Limit Breach Report](#limit-breach-report).
- `parameters.period` on a schedule of `customer-transactions`, `customer-performance` and `adviser-balances` ([report-schedule-period](../features/report-schedule-period.md), landed 2026-12-08), for [A period in a schedule](#a-period-in-a-schedule).

---

## Current slice

**In**

- Customer page: a Reports tab (`/customers/:id/reports`) that lists only Customer-scoped reports granted to the tenant and active in the catalog. Implicit `customerId` = the page’s Customer.
- Shell: a Reports page (`/reports`, with the tabs Reports, Schedules and History) that lists only Book-scoped reports granted to the tenant and active in the catalog, and for a TenantAdmin the Tenant-scoped ones.
- For each listed report: Generate now, create / edit / disable schedule, list executions (paged), download PDF when status is `Succeeded`.
- Poll execution status until terminal (`Succeeded` or `Failed`). No SignalR.
- Role difference on Book-scoped reports: Adviser omits `adviserId` (server defaults to self). TenantAdmin must pick a subordinate Adviser.
- Cron presets only (daily / weekly / monthly + time). No raw cron editor.
- Empty, loading, error, and success states for every list and form.

**Out**

- Catalog or tenant-grant management (Back Office tenant configuration and Scalar, `tenants.manage`).
- The Customer's own Reports page. A Customer has the Customer Portal ([customer-portal.md](../customer-portal/customer-portal.md)), where they request and download their own Customer-scoped reports (reports R5).
- Raw cron string editor.
- Email delivery of the PDF.
- FX fold, live vendor prices. A schedule names a period by [A period in a schedule](#a-period-in-a-schedule). The Adviser Balances Report for a past date is [Adviser Balances for a past date](#adviser-balances-for-a-past-date).
- A list of the executions made by an event. The documents of a trade are shown on the trade ([Trade documents](#trade-documents); accepted 2026-12-09, landed 2026-12-09); the History of this file does not list them.
- SystemAdmin reports screens.
- Parameter schema driven dynamic forms (first phase hard-codes the two known parameter shapes; the list of reports still switches on the code of the report chosen / PublicId).

---

## Routes

| Path | Who | Behaviour |
| --- | --- | --- |
| `/customers/:id/reports` | TenantAdmin, Adviser | The Reports tab of the customer page ([adviser-portal-page-structure.md](adviser-portal-page-structure.md) PS16). Customer-scoped reports only. The three views as sections. |
| `/reports` | TenantAdmin, Adviser | Shell nav item. The Reports tab: the list of Book-scoped reports, and of Tenant-scoped ones for a TenantAdmin, and the form of the one chosen. |
| `/reports/schedules` | TenantAdmin, Adviser | The Schedules tab. |
| `/reports/history` | TenantAdmin, Adviser | The History tab. |
| `/reports/batches` | TenantAdmin | The Batches tab (D123). Accepted 2026-12-08, landed 2026-12-09. |
| `/reports/batches/:id` | TenantAdmin | The page of a report batch (D124). Accepted 2026-12-08, landed 2026-12-09. |
| `/` | TenantAdmin, Adviser | Unchanged (Dashboard). Reports is a peer nav item, not the default home. |

SystemAdmin still has no workspace and receives none of the report policies. A Customer does not use this portal; their reports are on the Reports page of the Customer Portal ([customer-portal.md](../customer-portal/customer-portal.md)). Unassigned or other-tenant customer id on `/customers/:id` remains 404 (existing rule).

---

## Session

Unchanged from the BFF cut. Probe is still `GET /api/users/me`. 401 does not refresh in the browser. Sign-out remains `POST /bff/logout`. All report calls use the shared API client (`credentials: 'include'`, `X-MyWealth-Request: 1` on mutating calls).

---

## API calls used by the portal

All routes are under `/api`. Policy is enforced by the backend; the portal only hides create controls when the caller lacks the create policy (Adviser and TenantAdmin always have both create policies).

| Call | When | Notes |
| --- | --- | --- |
| `GET /reports?scope=Customer` | Customer page, Reports tab | Granted + active only. |
| `GET /reports?scope=Book` | Reports tab | Granted + active only. |
| `POST /reports/request` | Generate now | Body: `{ reportId, parameters }`. 202 `{ id }`. |
| `POST /reports/schedules` | Create schedule | Body: `{ reportId, parameters, cron, isActive }`. 201 `{ id }`. |
| `GET /reports/schedules?scope=…&customerId=` | Schedules list | Array. Includes disabled. `customerId` on the customer page only (reports R18). |
| `PUT /reports/schedules/{id}` | Edit schedule | Body includes `rowVersion`. 204. Stale → 409. |
| `POST /reports/schedules/{id}/disable` | Disable | No body. 204. |
| `GET /reports/executions?scope=…&reportId=&customerId=&page=&pageSize=` | History | Paged `{ items, page, pageSize, totalCount }`. Optional `reportId` filters to one report. `customerId` on the customer page only (reports R18). Sort created desc. |
| `GET /reports/executions/{id}` | Poll / detail | Single execution. |
| `GET /reports/executions/{id}/download` | Download | 200 `application/pdf` only when `Succeeded`. |
| `GET /tenants/by-code/{code}` | Customer page, the tax year form | Read again when the form is shown, for `closedThrough`: the mark of a closed tax year ([adviser-portal-closed-tax-year](adviser-portal-closed-tax-year.md) TY1). |
| `GET /reports?scope=Customer` | Reports tab of `/reports`, TenantAdmin | The reports whose `everyCustomer` is `true` (D121). |
| `POST /reports/batches` | Generate now of a batch | Body: `{ reportId, parameters: { from, to } }`. 202 `{ id }` of the batch (D121). For the Fund Tax Statement `{ reportId, parameters: { taxYear } }` ([adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) TS35; accepted and landed 2027-01-01). |
| `GET /reports/schedules?scope=Customer&everyCustomer=true` | Schedules tab, TenantAdmin | The schedules for every Customer (D122). |
| `GET /reports/batches?reportId=&page=&pageSize=` | Batches tab | Paged (D123). |
| `GET /reports/batches/{id}`, `GET /reports/batches/{id}/items?status=&page=&pageSize=` | The page of a batch, and the batch under the form | Polled every 5 seconds while `Queued` or `Running` (D121, D124). |
| `POST /reports/batches/{id}/retry` | "Retry failed", "Start again" | 202 (D124). |
| `GET /users/customers/{id}/automatic-reports`, `PUT /users/customers/{id}/automatic-reports/{reportId}` | Customer page, Reports tab | The section "Automatic reports" (D125). |
| `POST /reports/executions/{id}/retry` | "Make again" on a trade document that failed, TenantAdmin | 202 `{ id }` of the new execution (D126, D127; accepted 2026-12-09, landed 2026-12-09). |

Error mapping the portal must surface:

- 400 — bad parameters (missing from/to, non-Adviser omitted adviserId, unknown fields, oversized parameters, bad cron, missing rowVersion).
- 403 — policy fail (should not occur for TenantAdmin / Adviser on these routes).
- 404 — unknown report, not granted, trigger not allowed, out-of-scope Customer or Adviser.
- 409 — stale rowVersion on schedule update, or download of a non-Succeeded execution.

Do not treat a cross-tenant or out-of-scope 404 as 403.

---

## Page structure

Three views, the same in both places: **Reports** (what can be run, and the form of the one chosen), **Schedules** and **History**. On `/reports` they are three page tabs, each a route. On the customer page they are three sections of the Reports tab, in this order, because a tab holds no tabs ([adviser-portal-page-structure.md](adviser-portal-page-structure.md) PS7, PS19). The components are shared. Scope and implicit parameters differ by place: `customerId` on the customer page, and the adviserId rules on `/reports`.

### Customer page — Reports tab

The tab **Reports** of the customer page, `/customers/:id/reports` (page structure PS16). Visible only to TenantAdmin and Adviser.

**Header.** The header of the Customer, on every tab of the customer page. The tab shows a short note that these run for this customer.

**Reports.**

- A list of the reports from `GET /reports?scope=Customer`, one row each: the name, what it shows (`function`), and "Run" (page structure PS20). Empty: “No reports available for this customer.”
- "Run" shows the parameter form of that report under the list, with the report named above it, and a Generate button. The form is hard-coded per known report (switch on code / PublicId). Unknown reports in the list show a short “parameters not available in this version” note and disable Generate.
- customerId is always hidden and set to the page’s Customer PublicId.

**Generate form (Customer Transactions).**

| Field | Binding | Required | Notes |
| --- | --- | --- | --- |
| From | date input → `parameters.from` | yes | ISO date `YYYY-MM-DD` |
| To | date input → `parameters.to` | yes | ISO date. Client may reject `to < from` before submit |
| Include closed accounts | checkbox → `parameters.includeClosedAccounts` | no | Default false |
| customerId | hidden | yes | Always the page’s Customer PublicId |

Submit calls `POST /reports/request` with:

```json
{
  "reportId": "<selected report PublicId>",
  "parameters": {
    "customerId": "<page customer PublicId>",
    "from": "2026-01-01",
    "to": "2026-03-31",
    "includeClosedAccounts": false
  }
}
```

On 202: under the form, which keeps its button, the run that was queued: the name of the report, its status as a status badge, read as "Polling" says, Download when it has succeeded, and a link to History (page structure PS23). The History section also shows the new row. On 400: show the server message next to the form. On 404: “Report is not available.”

**Schedules.**

- A table from `GET /reports/schedules?scope=Customer&customerId=<page customer>` (reports R18; page structure PS24): Report (the row's `reportName`, which a report the firm no longer has keeps; [names-not-ids](../fixes/names-not-ids.md) S3), Frequency (the cron, humanised from the preset), Parameters, Status ("Active" or "Inactive", a status badge), and Edit and "Disable schedule" (page structure PS21). The page does not filter the list by Customer itself.
- A select "Report" filters the table (the same Customer-scoped reports, plus All). It does nothing else.
- **"New schedule"** opens the form under the table: the report, from those whose `allowedTriggers` includes `"scheduled"`, then the same parameter fields as Generate now, plus frequency / time / active (see Cron presets). A report that takes a schedule period has the period form in place of its date fields and of the frequency (D119). When no report of the list can be scheduled, the button is not shown.
- Edit opens the same form for the row, headed by the row's `reportName`, and sends `PUT` with the same shape plus `rowVersion` from the list item. Disable calls the disable endpoint. No hard delete.
- A schedule of a report that no longer allows scheduled is shown with "Disable schedule" only.

**History.**

- `GET /reports/executions?scope=Customer&customerId=<page customer>&page=1&pageSize=20`: the executions of this Customer, and of no other (reports R18; page structure PS24).
- A select "Report" filters it (All + the Customer-scoped reports). Selecting one report calls the same endpoint with `&reportId=<PublicId>`. Pagination uses the returned `totalCount` after the filter.
- A table (page structure PS22) with the columns Report (the row's `reportName`; the catalog is read for the filter and the forms only), Status, Trigger (`triggerKind`), Created, Parameters (the summary: the date range, the tax year), As of when present, and Download only when status is `Succeeded`. Failed rows show status only (no error text in the list payload). The status is a status badge with the tone of [adviser-portal-page-pass.md](adviser-portal-page-pass.md), "Tones" (PP3), here and in the History tab of `/reports`.

### Reports page (`/reports`)

Shell nav item labelled “Reports”. Visible to TenantAdmin and Adviser. SystemAdmin does not see it.

**Header.** “Reports”, on the shared page components (page structure PS26). The header stays above the tabs.

**Tabs.** Page tabs, each a route: Reports (`/reports`), Schedules (`/reports/schedules`) and History (`/reports/history`). A reload stays on the tab. Nothing is cleared by leaving a tab: each tab keeps its own state. A TenantAdmin has a fourth, Batches (`/reports/batches`), landed 2026-12-09 (D123).

**Reports tab.**

- A list of the reports from `GET /reports?scope=Book` and, for a TenantAdmin, from `GET /reports?scope=Tenant`: the name, what it shows, a column **For** ("An adviser's book" or "The firm"), and "Run" (page structure PS20, PS25). The column is shown only when the list has a report of scope `Tenant`. Empty: “No reports available.”
- "Run" shows the parameter form of that report under the list and a Generate button (hard-coded per known report). On 202 the run is shown under the form, as on the customer page.

**Generate form (Adviser Balances).**

| Field | Binding | Required | Notes |
| --- | --- | --- | --- |
| Adviser | select → `parameters.adviserId` | TenantAdmin: yes. Adviser: hidden | Adviser omits the field. TenantAdmin must choose one of the tenant’s Advisers (reuse existing advisers list). |
| Include closed accounts | checkbox → `parameters.includeClosedAccounts` | no | Default false |
| asOf | — | never | Not a field. Server sets it. |

Adviser submit body:

```json
{
  "reportId": "<selected report PublicId>",
  "parameters": {
    "includeClosedAccounts": false
  }
}
```

TenantAdmin submit body includes `"adviserId": "<selected PublicId>"` inside `parameters`. Omitting it as TenantAdmin is a 400; the form must prevent submit until an Adviser is selected.

**Schedules tab.** The Schedules view of the customer page, over the schedules of `GET /reports/schedules?scope=Book` and, for a TenantAdmin, of `scope=Tenant`, in one table with the column **For**. "New schedule" offers the reports of both scopes that can be scheduled, and the form requires the Adviser picker for a TenantAdmin on a Book-scoped report.

**History tab.** The History view of the customer page, scoped to Book: `GET /reports/executions?scope=Book` (optional `reportId`). An Adviser sees only executions whose snapshot `adviserId` is self. A TenantAdmin sees the tenant. For a TenantAdmin of a firm with a report of scope `Tenant`, a filter **For** chooses "An adviser's book" (first, `scope=Book`) or "The firm" (`scope=Tenant`): the runs are read by scope and are paged, so the table shows one scope at a time (page structure PS25).

---

## Cron presets

The portal never shows a free-text cron field. Map presets to a 5-field expression (minute hour day-of-month month day-of-week). Time is local to the browser for display; the first cut sends the chosen hour/minute as-is (backend treats cron as UTC for the first phase — document this limitation in the form help text).

| Preset | Example (09:00) | Cron |
| --- | --- | --- |
| Daily | every day at 09:00 | `0 9 * * *` |
| Weekly | every Monday at 09:00 | `0 9 * * 1` |
| Monthly | 1st of the month at 09:00 | `0 9 1 * *` |
| Yearly, on 1 July | 1 July at 02:00 | `0 2 1 7 *` |

Weekly day-of-week is fixed to Monday in this phase (no day picker). Monthly is fixed to the 1st. "Yearly, on 1 July" is offered for the Due Diligence Register only, whose counts are for the year that ends on the day before a run (D132; accepted 2026-12-16, landed 2026-12-17). Help text: “Times are sent as chosen. The server interprets the schedule in UTC.”

A schedule with a schedule period does not use these presets (D119). Its cron follows the period, with the day chosen in "Run on day" (3 to 28) and the time:

| Period | Example (day 3, 09:00) | Cron | Frequency cell |
| --- | --- | --- | --- |
| Last month | the 3rd of every month | `0 9 3 * *` | day 3 of each month at 09:00 |
| Last quarter | the 3rd of January, April, July and October | `0 9 3 1,4,7,10 *` | day 3 of each quarter at 09:00 |
| Last half year | the 3rd of January and July | `0 9 3 1,7 *` | day 3 of each half year at 09:00 |
| Last year | the 3rd of January | `0 9 3 1 *` | day 3 of each year at 09:00 |

The day starts at 3 because the last day of a period is stored two days after it, at 13:00 UTC; a run before that fails ([report-schedule-period](../features/report-schedule-period.md) R21, R22).

---

## Polling

After a successful Generate now (202 with an execution id):

1. Show the run under the form with status `Queued` (page structure PS23), and refresh the history list when it is on the page.
2. Poll `GET /reports/executions/{id}` every 2 seconds while status is `Queued` or `Running`.
3. Stop on `Succeeded` (enable Download) or `Failed` (show Failed, no download).
4. Cap at 60 seconds (30 polls). After the cap, stop and leave the row as-is; the user can refresh the history list.
5. Do not poll in the background when the form is unmounted. Cancel the timer on unmount.

No SignalR. No optimistic “Succeeded”.

---

## States

| Surface | Loading | Empty | Error | Success |
| --- | --- | --- | --- | --- |
| Report list | “Loading reports…” | “No reports available.” | Inline message + Retry | A row per report, with "Run" |
| Generate form | Disable submit while in flight | — | Field or form-level message from 400 / 404 | The run under the form, with its status and Download |
| Schedules list | “Loading schedules…” | “No schedules.” | Inline + Retry | A table with Edit / Disable |
| History list | “Loading history…” | “No runs yet.” | Inline + Retry | A table; Download only on Succeeded |
| Download | Button shows spinner | — | 409 or network → “Download not available.” | Browser receives PDF |

Use the existing portal empty / error patterns. Do not invent a second toast library.

---

## Role matrix

| Action | Adviser | TenantAdmin | SystemAdmin | Customer |
| --- | --- | --- | --- | --- |
| See the Reports tab of the customer page | yes (assigned customers) | yes | no | no; the Reports page of the Customer Portal |
| See the Reports page | yes | yes | no | no; the Reports page of the Customer Portal |
| Generate / schedule Customer-scoped | yes (assigned) | yes | no | generate for self in the Customer Portal; no schedule |
| Generate / schedule Book-scoped | yes (self only; no adviser picker) | yes (must pick Adviser) | no | no |
| Download Succeeded PDF | yes (in scope) | yes | no | their own, in the Customer Portal |
| Make, read and retry a report batch; a schedule for every Customer (D121–D124) | no | yes | no | no |
| Turn an automatic report on or off for a Customer (D125) | reads it (assigned customers) | yes | no | no |
| Open a trade document of a fill (D126, D127) | yes (assigned customers) | yes | no | in the Customer Portal |
| Have a failed trade document made again (D126, D127) | no | yes | no | no |
| Manage catalog / grants | no | no | Back Office and Scalar | no |

---

## Acceptance (R)

| ID | Behaviour |
| --- | --- |
| R1 | `/customers/:id/reports` shows the Reports tab of the customer page, whose list of reports holds only Customer-scoped granted active reports, each with "Run". Book-scoped reports do not appear. |
| R2 | `/reports` shows a list of only Book-scoped granted active reports, and for a TenantAdmin the Tenant-scoped ones (D52), each with "Run". Customer-scoped reports do not appear. Empty list when the tenant has none. The tabs Reports, Schedules and History are routes (page structure PS19). |
| R3 | Generate now on a selected Customer Transactions report sends `POST /reports/request` with `reportId` + `parameters.customerId` (page customer) + `from` + `to` + optional `includeClosedAccounts`. 202 queues the run, which is shown under the form with its status (page structure PS23), and the History section refreshes. |
| R4 | Generate now on a selected Adviser Balances report: Adviser omits `adviserId`. TenantAdmin must select an Adviser or the form blocks submit. `asOf` is never sent. |
| R5 | Schedule create / edit / disable use the schedule endpoints. Schedules is a table, and "New schedule" opens the form (page structure PS21); the filter "Report" opens no form. The form offers only the reports whose `allowedTriggers` includes `"scheduled"`. Edit sends `rowVersion`. Stale rowVersion shows the 409. Disable leaves the row visible with `isActive` false. |
| R6 | History is a section of the Reports tab on the customer page and the History tab on `/reports`. It is a table, paged, and defaults to all reports in the scope. On the customer page it sends `customerId` and lists the executions of that Customer only (reports R18; page structure PS24). A report filter adds `reportId` to the executions query. Download appears only for `Succeeded`. |
| R7 | After Generate now the UI polls the execution until Succeeded / Failed or 60 s. Polling stops on unmount. |
| R8 | TenantAdmin sees the Adviser picker in the forms of a Book-scoped report. Adviser does not. |
| R9 | All calls go through the BFF `/api` prefix. No SPA token storage. SystemAdmin does not see the Reports page or the Reports tab of the customer page. |
| R10 | 400 (bad parameters) and 404 (not granted / out of scope) are shown as form or inline messages. Cross-tenant or unassigned customer remains 404 on the page itself. |
| R11 | Cron is chosen from presets only. No free-text cron field is rendered. |
| R12 | Forms omit `tenantId`. Parameters contain only the known fields for that report. |

---

### Tenant-scoped reports

Field rules: [bank-reconciliation](../features/bank-reconciliation.md). Report scope `Tenant` (policies `reports.tenant.*`, TenantAdmin only) and report `bank-reconciliation` (`3e7b9d14-6c2a-4f58-b0e1-9a4d2c7f8e33`). The BFF prefix `/reports` already covers it. Calls: `GET /reports?scope=Tenant`, `GET /reports/schedules?scope=Tenant`, `GET /reports/executions?scope=Tenant`, the existing request, schedule and download routes, and `GET /bank-reconciliations/overview` for the account picker. Tests: the Reports page calls `scope=Tenant` only for a TenantAdmin. The Custodian Reconciliation Report (D131) reads `GET /custodian-reconciliations/overview` for its account picker and `GET /custodian-reconciliations?safekeepingAccountId=` for its runs, both under a BFF prefix that exists.

| ID | Behaviour |
| --- | --- |
| D52 | The Reports page (`/reports`) also lists Tenant-scoped reports for a TenantAdmin (`GET /reports?scope=Tenant`), in the same list, table of schedules and History as the Book-scoped ones, told apart by "The firm" in the column and the filter **For** (page structure PS25). There is no heading "Firm reports". For `bank-reconciliation` the generate and schedule forms ask for the client money account (from the overview of D51) and send no `reconciliationId`. An Adviser sees no Tenant-scoped report and no column or filter **For**. The run page of D51 has no PDF button. |
| D129 | **The Funds Under Management Report.** Accepted 2026-12-10, landed 2026-12-10 ([funds-under-management-report](../features/funds-under-management-report.md) R42–R44). For a TenantAdmin the Reports tab of `/reports` lists `funds-under-management` with "The firm" in the column **For** (D52). "Run" shows a select "Period" and, under it, a line with the dates the choice sends, as the statement form does (D120): with `D` the last final day (today less two days, UTC), "Last month", which is selected, "Last quarter", "Last half year" and "Last year", each the first and the last day of the latest whole calendar period whose last day is on or before `D`; and "Choose dates", which shows two date inputs, "From" and "To", both required, with no date after `D` offered. The line reads "<from> to <to>". The form has no Adviser and no Customer: the report is of the whole firm. Generate sends `{ reportId, parameters: { from, to } }`, always with both dates. A 400 is shown at the form with the server's message (for example a period of more than 366 days, or "The accounts of the firm are not valued through <to> yet."). History shows "<from> to <to>" as the parameters summary. "New schedule" offers the report by the rule of today; its form is the period form of D119 with no Customer and no Adviser: the select "Period" with "Last month" selected, "Run on day" from 3 to 28, the time, and Active, sent as `parameters: { period }` with the cron of D119. The table of schedules shows "The firm" in the column **For** and the period in Parameters. An Adviser sees none of it. No page shows the figures of the report: the document is the PDF. |
| D130 | **The Fee Income Report.** Accepted 2026-12-10, landed 2026-12-10 ([fee-income-report](../features/fee-income-report.md) R41–R43). For a TenantAdmin the Reports tab of `/reports` lists `fee-income` with "The firm" in the column **For** (D52). "Run" shows the form of D129: the select "Period" with "Last month", which is selected, "Last quarter", "Last half year" and "Last year", each the first and the last day of the latest whole calendar period whose last day is on or before the last final day, and "Choose dates", two date inputs, both required, with no later date offered; under it the line "<from> to <to>". The form has no Adviser and no Customer. Generate sends `{ reportId, parameters: { from, to } }`, always with both dates. A 400 is shown at the form with the server's message (for example a period of more than 366 days, or "The advisory fee of the firm is not accrued through <to> yet."). History shows "<from> to <to>" as the parameters summary. "New schedule" offers the report by the rule of today; its form is the period form of D119 with no Customer and no Adviser, "Last month" selected, "Run on day" from 3 to 28, the time, and Active, sent as `parameters: { period }` with the cron of D119. The table of schedules shows "The firm" in the column **For** and the period in Parameters. An Adviser sees none of it. No page shows the figures of the report: the document is the PDF. |
| D131 | **The Custodian Reconciliation Report.** Accepted 2026-12-11, landed 2026-12-11 ([custodian-reconciliation-report](../features/custodian-reconciliation-report.md) R16–R19). For a TenantAdmin the Reports tab of `/reports` lists `custodian-reconciliation` with "The firm" in the column **For** (D52). "Run" shows two selects. "Safekeeping account" has the entries of `GET /custodian-reconciliations/overview`, each "<currency> · <custodian name> · <account number>", with " (inactive)" after an inactive one. "Run" has "The newest run", which is selected, and the 20 newest runs of the chosen account (`GET /custodian-reconciliations?safekeepingAccountId=&pageSize=20`), each "<ran at> · <status>" with the status words of adviser-portal-dashboard D91. Generate sends `{ reportId, parameters: { safekeepingAccountId } }`, and `reconciliationId` only when a run was chosen. For an account with no run the form shows "No reconciliation has been run for this account yet." and Generate is disabled; for a firm with no safekeeping account it shows "Your firm has no safekeeping account. Holdings are not checked against a custodian." and no select. A 400 is shown at the form with the server's message. "New schedule" offers the report by the rule of today; its form has the select "Safekeeping account" with the active accounts only (an edit keeps the account it was stored with), and the frequency, the time and Active of Cron presets, with "Daily" selected. For a new schedule the time opens at 17:30, and under it stands "The daily reconciliation runs at 17:10 UTC. A later time prints the run of the same day." It sends `parameters: { safekeepingAccountId }` and never a `reconciliationId`. In the tables of Schedules and History a row of the report shows "<currency> · <account number>" of its account as its parameters, with ", a chosen run" after it when the snapshot has `reconciliationId`, and "The firm" in the column **For**. An Adviser sees none of it. The run page of adviser-portal-dashboard D92 has no PDF button. |
| D132 | **The Due Diligence Register.** Accepted 2026-12-16, landed 2026-12-17 ([due-diligence-file-and-register](../features/due-diligence-file-and-register.md) R49–R51). For a TenantAdmin the Reports tab of `/reports` lists `due-diligence-register` with "The firm" in the column **For** (D52). "Run" shows one control, "Count the year that ends on", a date input that offers no day after today and opens with the latest 30 June that is on or before today, and under it the line "<from> to <to>", where <from> is the day after the same day a year before <to>. The form has no Adviser and no Customer. Generate sends `{ reportId, parameters: { to } }`. A 400 is shown at the form with the server's message. "New schedule" offers the report by the rule of today; its form has no parameter field: the frequency, the time and Active, with a fourth frequency that only this report has, "Yearly, on 1 July", selected for a new schedule, and the time input open at 02:00; under it stands "Each run counts the year that ends on the day before it." It sends `parameters: {}`, and for the yearly frequency the cron `<minute> <hour> 1 7 *`. In the tables of Schedules and History a row of this report shows "Year to <to>" when its snapshot has `to` and "Year to the day before the run" when it has none, with "The firm" in the column **For**. The Customers list and the customer page get no link to the register, and an Adviser sees none of it. The report is offered to whom `GET /reports` lists it: a holder of `due-diligence.register`. A ComplianceOfficer sees this one report and the tabs Reports, Schedules and History, with no tab Batches; a TenantAdmin of a Tenant that reserves compliance does not see it ([compliance-role.md](../features/compliance-role.md) R13, R23, R24; accepted 2026-12-17, landed 2026-12-17). |
| PE37 | **The Pricing Error Report.** Accepted 2026-12-29 ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md)). For a TenantAdmin the Reports tab of `/reports` lists `pricing-error-report` with "The firm" in the column **For** (D52). "Run" shows two selects, "Fund" and "Pricing error"; the second offers no draft. Generate sends `{ reportId, parameters: { pricingErrorId } }`. A 400 is shown at the form with the server's message. The report takes no schedule. In History a row of it shows "A pricing error" as its parameters |

### Fund Tax Return Report

Field rules: [fund-tax-statements](../features/fund-tax-statements.md) R40, R41 (report `fund-tax-return-report`, `51870a5a-dcb7-4361-aa6b-96f56bca8c9b`, scope `Tenant`, manual only). Its form on `/reports`, its row in History and their acceptance: [adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) TS37, TS38 (accepted and landed 2027-01-01). The rows here are not repeated there.

### Fund Update

Field rules: [fund-update](../features/fund-update.md) R30 to R33 (report `fund-update`, `88c655a2-9dd1-4655-9a86-0b0bd8e8470c`, scope `Tenant`, manual only). Its form on `/reports`, its row in History and their acceptance: [adviser-portal-fund-update.md](adviser-portal-fund-update.md) UP34 (accepted and landed 2027-01-01). The same file makes the report on the page of a quarter end, lists its executions there and releases one (UP17 to UP21). The rows here are not repeated there.

### Limit Breach Report

Field rules: [fund-limits](../features/fund-limits.md) R26 to R30 (report `limit-breach-report`, `8b8fc6ad-83fc-4dd0-a8b5-09843d9045db`, scope `Tenant`, manual only). Its form on `/reports`, its row in History and their acceptance: [adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) FL28, FL29 (accepted and landed 2027-01-01). The rows here are not repeated there.

### FIF Report

Field rules: [fif-report](../features/fif-report.md) R6, R7, R27 (report `customer-fif`, `7d2f6b48-1a9c-4e35-a7d0-5c8e3b1f9a44`, scope `Customer`, manual only). Calls: the existing `POST /reports/request`; no new route or BFF prefix. Tests: the form appears for the report's code; the tax years offered on 1 April and on 2 April of a year; the body; no schedule form; "Tax year <taxYear>" in the History summary; a 400 message at the form.

| ID | Behaviour |
| --- | --- |
| D114 | Customer page, Reports tab: when "Run" of `customer-fif` is chosen, the generate form has one field, "Tax year", a select of every tax year that can be reported today, the latest first and selected, each as "<Y> (1 April <Y − 1> to 31 March <Y>)". Tax year `Y` is offered from 2 April `Y` (UTC), down to 2009. Generate sends `{ reportId, parameters: { customerId: <page customer>, taxYear: <Y> } }`, `taxYear` a number. No schedule form, because the report does not allow `scheduled`. A 400 is shown at the form with the server's message (for example the `Overseas` refusal on `customerId`). History shows "Tax year <taxYear>" in the parameters summary when the snapshot has `taxYear`. The select marks a closed tax year and has a line under it ([adviser-portal-closed-tax-year](adviser-portal-closed-tax-year.md) TY1–TY6). |

### Tax Year Income Summary

Field rules: [income-summary](../features/income-summary.md) R18, R34 (report `customer-income-summary`, `4b6e2d91-3f7a-4c18-9d52-8a1e7c0b6f55`, scope `Customer`, manual only). Calls: the existing `POST /reports/request`; no new route or BFF prefix. Tests: the tax year form appears for the report's code; the body; no schedule form; "Tax year <taxYear>" in the History summary; a 400 message at the form; the FIF Report's form is unchanged.

| ID | Behaviour |
| --- | --- |
| D115 | Customer page, Reports tab: when "Run" of `customer-income-summary` is chosen, the generate form is the tax year form of D114: one field, "Tax year", the same select, latest first and selected. Generate sends `{ reportId, parameters: { customerId: <page customer>, taxYear: <Y> } }`. No schedule form, because the report does not allow `scheduled`. A 400 is shown at the form with the server's message (for example a tax year that cannot be reported yet). There is no `Overseas` refusal for this report. History shows "Tax year <taxYear>" as for D114. The mark and the line of D114 apply. |

### Fund Tax Statement

Field rules: [fund-tax-statements](../features/fund-tax-statements.md) R15 to R22 (report `customer-fund-tax-statement`, `431c6a98-275f-4e9a-960e-dafd251fc316`, scope `Customer`, manual only, with a batch of a tax year). Its form on the Customer page, its batch on `/reports` and their acceptance: [adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) TS33 to TS36 (accepted and landed 2027-01-01). The rows here are not repeated there.

### Performance Report

Field rules: [performance-report](../features/performance-report.md) R9–R11, R37 (report `customer-performance`, `2c8f5a36-9e1d-4b74-8a63-1f5d9c2e7b66`, scope `Customer`; its schedule is D119). Calls: the existing `POST /reports/request`; no new route or BFF prefix, and the form reads nothing. Tests: the period form appears for the report's code; with a fixed clock, the dates each choice sends and the line under the select; "Choose dates" offers no date after the last final day; no schedule form; the History summary of each form of the snapshot; a 400 message at the form.

| ID | Behaviour |
| --- | --- |
| D116 | Customer page, Reports tab: when "Run" of `customer-performance` is chosen, the generate form is the period form: a select "Period" and, under it, a line with the dates the choice sends. With `D` the last final day (today less two days, UTC), the choices are "Last 12 months", which is selected (`from` the day after `D` less 12 months, no `to`); "This year so far" (`from` 1 January of the year of `D`, no `to`); "Last month" (the first and the last day of the latest calendar month whose last day is on or before `D`); "Last quarter" (the same for a calendar quarter); "Since the first day" (no date); and "Choose dates", which shows two date inputs, "From" and "To", both required, with no date after `D` offered. The line reads "<from> to <to>", "<from> to the last valued day" or "The first valued day to the last valued day". Generate sends `{ reportId, parameters: { customerId: <page customer> } }` with `from` and `to` each only when the choice has it. No schedule form while the report does not allow `scheduled`; when it does, its schedule form is the period form of D119. A 400 is shown at the form with the server's message (for example a Customer with no account held on the platform, or a `to` after the last day the Customer is valued for). History shows the period in the parameters summary: "<from> to <to>", "From <from>", or "Since the first day" for a snapshot with no date. |

### Closed tax year

Field rules: [closed-tax-year](../features/closed-tax-year.md) R3. Page scope, bindings and acceptance: [adviser-portal-closed-tax-year.md](adviser-portal-closed-tax-year.md) (TY1–TY6). The tax year form of D114 and D115 reads the Tenant item again when it is shown, ends each closed tax year with ", closed", says under the select whether the selected tax year is closed, and links a TenantAdmin to `/period-close`. Generate does not change. No route or BFF prefix is added. The rows here are not repeated there.

### Adviser Balances for a past date

Field rules: [valuation-history](../features/valuation-history.md) R16–R20 (the optional `date` of `adviser-balances`). Calls: the existing `POST /reports/request`; no new route or BFF prefix. Tests: the date input, `parameters.date` sent only when set, the disabled checkbox, a 400 on `date` shown at the input, and the History summary.

| ID | Behaviour |
| --- | --- |
| D110 | Reports tab, Adviser Balances generate form: an optional "Balances at the end of" date input, empty by default (empty = now), with no date after today minus two days (UTC) offered. While a date is set, "Include closed accounts" is unchecked and disabled, with "A report for a past date includes every account that held cash or holdings that day." `parameters.date` is sent only when set. The schedule form has no date input; it has the select "Balances" of D119. A 400 on `date` is shown at the input. History shows "At the end of <date>" in the parameters summary when the snapshot has `date`. |

### A period in a schedule

Field rules: [report-schedule-period](../features/report-schedule-period.md) R3, R4, R8–R15, R25–R30 (landed 2026-12-08). Calls: the existing `POST /reports/schedules`, `PUT /reports/schedules/{id}` and `GET /reports/schedules`; no new route or BFF prefix, and the form reads nothing. Tests: for the two Customer-scoped reports, the body with `period` and no dates, the cron of each period and day, and the two lines; "New schedule" offers the Performance Report; edit of a schedule with two dates shows its line; the select "Balances" and the disabled checkbox; the Frequency and Parameters cells.

| ID | Behaviour |
| --- | --- |
| D119 | The schedule form of a report that takes a schedule period. **Customer page**, `customer-transactions` and `customer-performance`: the form has no From and no To. It has a select "Period" with "Last month" (selected), "Last quarter", "Last half year" and "Last year", sent as `parameters.period` (`LastMonth`, `LastQuarter`, `LastHalfYear`, `LastYear`), and under it "Each run covers the calendar {month, quarter, half year, year} before the day it runs. Days are UTC days." The other fields of the report stay (Include closed accounts for `customer-transactions`). The select "Frequency" is replaced by a select "Run on day", 3 to 28, with 3 selected, and under it "The day of the month after the period ends. A period can be reported from the 3rd day, when its prices are final." The time input and the help text on UTC stay. The cron follows the period (see Cron presets). "New schedule" offers the Performance Report by the rule of R5, because its `allowedTriggers` has `"scheduled"`. Edit of a schedule with `period` opens the form with its values; a day outside 3 to 28 is shown as 3. Edit of a Customer Transactions schedule that has two dates opens the same form with "Last month" selected and the line "This schedule reports {from} to {to} on every run. Saving replaces the dates with the period."; the form sends no `from` and no `to`. **`/reports`**, `adviser-balances`: the schedule form gains a select "Balances" with "At the time it runs" (selected), "At the end of last month", "At the end of last quarter", "At the end of last half year" and "At the end of last year". The first sends no `period`, and the form is the one of today. Any other sends `period`, replaces "Frequency" by "Run on day" as above, and unchecks and disables "Include closed accounts" with the sentence of D110. **The table of schedules**: Frequency reads "day {day} of each month at {time}", "day {day} of each quarter at {time}", "day {day} of each half year at {time}" or "day {day} of each year at {time}" for the four crons of a period; Parameters reads "Last month", "Last quarter", "Last half year" or "Last year" for a Customer-scoped schedule with `period`, and "At the end of last month" and so on for `adviser-balances`. A 400 is shown at the form with the server's message (R10). History does not change: a scheduled run has two dates, or a `date`, like a run asked for by hand. For `customer-statement` the select "Period" opens with "Last quarter" selected (D120, landed 2026-12-08). A Tenant-scoped report that takes a schedule period has the same form on `/reports`, with no Customer and no Adviser: the first is `funds-under-management` (D129; accepted 2026-12-10, landed 2026-12-10). |

### Customer Statement

Accepted and landed 2026-12-08. Field rules: [customer-statement](../features/customer-statement.md) R4–R8, R33, R34 (report `customer-statement`, `9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77`, scope `Customer`, manual and scheduled). Calls: the existing `POST /reports/request` and `POST /reports/schedules`; no new route or BFF prefix, and the form reads nothing. Tests: the statement form appears for the report's code; with a fixed clock, the two dates each choice sends and the line under the select; "Choose dates" offers no date after the last final day; the body always has `from` and `to`; a 400 message at the form; the schedule form opens with "Last quarter".

| ID | Behaviour |
| --- | --- |
| D120 | Customer page, Reports tab: when "Run" of `customer-statement` is chosen, the generate form is the statement form: a select "Period" and, under it, a line with the dates the choice sends. With `D` the last final day (today less two days, UTC), the choices are "Last quarter", which is selected, "Last half year", "Last month" and "Last year", each the first and the last day of the latest whole calendar period whose last day is on or before `D`; and "Choose dates", which shows two date inputs, "From" and "To", both required, with no date after `D` offered. The line reads "<from> to <to>". Generate sends `{ reportId, parameters: { customerId: <page customer>, from, to } }`, always with both dates. A 400 is shown at the form with the server's message (for example a Customer with no account held on the platform, or a `to` after the last day the Customer is valued for). History shows "<from> to <to>" in the parameters summary. "New schedule" offers the report, and its schedule form is the period form of D119 with "Last quarter" selected when it opens; "Run on day", the cron and the cells of the table of schedules are those of D119. |

---

### Report batches

Accepted 2026-12-08, landed 2026-12-09. Field rules: [report-batches](../features/report-batches.md) R1–R36. Calls: the rows added to "API calls used by the portal"; no new BFF prefix (`/reports` and `/users` are proxied). Everything but D125 is for a TenantAdmin; an Adviser's `/reports` does not change. Tests: a TenantAdmin sees the two reports with "Customers who have it on" and an Adviser does not; the batch form sends `from` and `to` to `/reports/batches`; the batch under the form and its polling; the schedule form sends `everyCustomer` and `period`; the tab Batches for a TenantAdmin only; the page of a batch with its counts, the filter, the reason, "Retry failed" and "Start again", and a 400 at the button; the section "Automatic reports", its switch for a TenantAdmin and for an Adviser.

| ID | Behaviour |
| --- | --- |
| D121 | **The reports that take a batch, and the batch form.** On `/reports`, the Reports tab of a TenantAdmin also reads `GET /reports?scope=Customer` and lists the reports whose `everyCustomer` is `true`, after the Book-scoped and the Tenant-scoped ones, with "Customers who have it on" in the column **For**, which is then always shown. "Run" of such a report shows the select "Period" of the statement form with the line of dates under it (D120): "Last quarter" (selected), "Last half year", "Last month", "Last year" and "Choose dates", always sent as `from` and `to`. Above the button: "One {report name} is made for each customer who has it turned on under Automatic reports and had an account held on the platform in this period. Each customer finds theirs on their Reports page." Generate sends `POST /reports/batches` with `{ reportId, parameters: { from, to } }`. On 202 the batch is shown under the form: the name of the report, its status as a status badge, "{succeeded} of {customers} made" with ", {failed} failed" when above 0, and a link "Open batch". It is read again every 5 seconds while its status is `Queued` or `Running`, and not after the form is left. A 400 is shown at the form with the server's message (report-batches R26, R27). After them stands the Fund Tax Statement, by its code, with "Every unit holder of the tax year" in the column **For** and a form of its own ([adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) TS35; accepted and landed 2027-01-01). |
| D122 | **The schedules for every Customer.** For a TenantAdmin the Schedules tab also reads `GET /reports/schedules?scope=Customer&everyCustomer=true` and shows those schedules in the same table, with "Customers who have it on" in the column **For**. "New schedule" offers each report that has `everyCustomer` and allows `scheduled` as "{report name}, for the customers who have it on". Its form is the period form of D119 with no Customer: the select "Period" ("Last quarter" selected for `customer-statement`, "Last month" for `customer-performance`), "Run on day" from 3 to 28, the time, and Active. It sends `everyCustomer: true` and `parameters: { period }`. Edit and "Disable schedule" as for any schedule; edit sends no `everyCustomer`. The Schedules of a Customer page do not show these schedules (report-batches R28). |
| D123 | **The tab "Batches".** `/reports` has a fourth page tab, "Batches", at `/reports/batches`, shown to a TenantAdmin only. A table from `GET /reports/batches`, paged, with a select "Report" that adds `reportId`: Report (`reportName`), Period ("{from} to {to}"), Trigger, Created, Customers, Made (`succeeded`), Failed, and Status as a status badge: "Waiting" (`Queued`), "Running", "Completed", "Completed with failures", "Could not start" (`Failed`). A row opens the page of its batch. Empty: "No batches yet." (report-batches R29). The select also lists the Fund Tax Statement, and a batch of it shows "Tax year <taxYear>" in the column Period ([adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) TS36; accepted and landed 2027-01-01). |
| D124 | **The page of a batch**, `/reports/batches/:id`. A header with the name of the report, the period, the trigger, who asked for it or "By a schedule", when, the status and the five counts. A button "Retry failed ({failed})" when the status is `CompletedWithFailures`, and "Start again" when it is `Failed`; each calls `POST /reports/batches/{id}/retry`, and a 400 is shown at the button with the server's message. Under it a table of the items from `GET /reports/batches/{id}/items`, paged, with a select "Status" (All, Failed, Waiting, Running, Made) that adds `status`: Customer (the name, a link to `/customers/:id/reports`), Status as a status badge, Reason (`failureReason`; "The report could not be made." for a `Failed` item with none), and Download for a `Succeeded` item. The page reads the batch and the items again every 5 seconds while the status is `Queued` or `Running`, and stops when the page is left. A batch of another Tenant or an unknown id shows the portal's not-found page (report-batches R30). A batch of a tax year shows "Tax year <taxYear>" in the place of the period ([adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) TS36; accepted and landed 2027-01-01). |
| D125 | **The section "Automatic reports" of a Customer.** Customer page, Reports tab, after Reports and before Schedules, from `GET /users/customers/{id}/automatic-reports`, shown when it has at least one item: one row per report with its name, "Made for this customer when the firm makes it for its customers.", or for a report made by an event its own sentence (D128; accepted 2026-12-09, landed 2026-12-09), and a switch with the label "On" or "Off". A TenantAdmin changes the switch, which sends `PUT /users/customers/{id}/automatic-reports/{reportId}` with `{ enabled }`; a failure is shown at the row and the switch goes back. For an Adviser the switch is shown and cannot be changed, with "Set by an administrator of the firm." Every report is off until a TenantAdmin turns it on (report-batches R31, R34). |

---

### Trade documents

Accepted 2026-12-09, landed 2026-12-09. Field rules: [trade-confirmation](../features/trade-confirmation.md) R25–R33 (report `customer-trade-confirmation`, `6e1b4c83-7a2f-4d96-a5c8-0b3e9f7d1a88`, scope `Customer`, made by an event only). Calls: `documents` on the fill items of the existing `GET /orders/{id}` and on `execution` of the existing transaction reads; the download of an execution; the row added to "API calls used by the portal". No new BFF prefix (`/reports`, `/orders` and `/transactions` are proxied). D126 and D127 change pages whose contract is [adviser-portal-dashboard](adviser-portal-dashboard.md) (D72, D74). Tests: the column at each status of each of the two documents; "Make again" for a TenantAdmin only, the order read again after a 202, and a 400 at the button; the line on the transaction page of a fill and of its Reversal; the report is in none of the three lists; its sentence in "Automatic reports".

| ID | Behaviour |
| --- | --- |
| D126 | **The documents of a fill on the order page.** The fills table of `/orders/:id` (D72) has a column "Documents", from `documents` of each fill. For each of `confirmation` and `cancellation` that is not `null`, with the name "Confirmation" or "Cancellation notice": a link that downloads the file with `GET /reports/executions/{executionId}/download` when its status is `Succeeded`; the name with "Being made" when it is `Queued` or `Running`; the name with "Could not be made" when it is `Failed`, and for a TenantAdmin a button "Make again", which calls `POST /reports/executions/{executionId}/retry` and reads the order again. A 400 is shown at the button with the server's message. A fill with neither shows nothing in the column. |
| D127 | **The documents on the transaction page.** The "Trade" section of `/transactions/:id` (D74), on a fill and on its Reversal, has a line "Documents" from `execution.documents`, with the content of D126. |
| D128 | **A report made by an event in the lists of a Customer.** On the Customer page, Reports tab, the Reports list, the list of "New schedule" and the report select of History leave off a report whose `allowedTriggers` has neither `manual` nor `scheduled`. The section "Automatic reports" (D125) shows the row of `customer-trade-confirmation` with "Made for this customer for each trade the firm makes for them." in place of the sentence of a batch. `/reports` does not change: it lists a Customer-scoped report only when it takes a batch (D121). History does not list an execution made by an event, because the page sends no `triggerKind`. The Fund Exit Notice is such a report too, and it is in no list of "Automatic reports": it is found on its tax line ([adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) TS19, TS34; accepted and landed 2027-01-01). |

---

## Tests

Portal tests assert routes, role visibility, that the Reports tab of a Customer calls `scope=Customer` with `customerId` on the schedules and the executions, that the Reports page calls `scope=Book`, that "Run" of a report shows its hard-coded parameter form and the run under it after a 202, that Generate and Schedule send the documented body shapes, that "New schedule" opens the form and offers no report whose `allowedTriggers` omits `"scheduled"`, that Schedules and History are tables, that History defaults to all reports and the report filter adds `reportId`, that the Adviser picker is present only for TenantAdmin, and that Download is offered only for `Succeeded`. On `/reports`, tests also assert that Reports, Schedules and History are page tabs with a route each, and the column and the filter **For** of a TenantAdmin. The Reports tab of a Customer keeps the three views as sections. The form of the Fund Update is tested in `features/reports/FundUpdateReport.test.tsx` ([adviser-portal-fund-update.md](adviser-portal-fund-update.md); accepted and landed 2027-01-01). Do not re-prove backend isolation, PDF content, or Hangfire behaviour here. For D129 (accepted 2026-12-10, landed 2026-12-10): the report is listed for a TenantAdmin and not for an Adviser, each choice of "Period" sends its two dates with a fixed clock, a 400 is shown at the form, and the schedule form sends `period` with the cron of its day. For D130 (accepted 2026-12-10, landed 2026-12-10): the same four cases for the Fee Income Report. For D131 (accepted 2026-12-11, landed 2026-12-11): the report is listed for a TenantAdmin and not for an Adviser; what Generate sends with "The newest run" and with a chosen run; an account with no run and a firm with no safekeeping account; a 400 at the form; the schedule form offers active accounts only, opens at 17:30 and sends no `reconciliationId`; the words of a row in Schedules and in History. For D132 (accepted 2026-12-16, landed 2026-12-17): the report is listed for a TenantAdmin and not for an Adviser; the date opens at the latest 30 June with a fixed clock and Generate sends `to`; a 400 is shown at the form; the schedule form offers "Yearly, on 1 July" for this report and for no other and sends `parameters: {}` with the cron `0 2 1 7 *`; the words of a row in Schedules and in History.

---

## Still open

- Whether weekly allows a day-of-week picker (locked to Monday for now).
- Timezone display vs UTC cron (help text documents the first-cut limitation).
- Result retention / purge (no UI for it). The PDF of the Due Diligence Register names every Customer of the firm; its removal is KY16 ([due-diligence-file-and-register](../features/due-diligence-file-and-register.md) R43, R56).
- A list of the executions made by an event, and a notice that a trade document failed. The documents are on the trade (D126, D127; accepted 2026-12-09, landed 2026-12-09).
- Parameter schema for dynamic forms (hard-coded switch on the selected report; the Customer page has three shapes, Customer Transactions, the tax year form of the FIF Report and the Tax Year Income Summary, and the period form of the Performance Report, and a fourth with the statement form of the Customer Statement (D120, landed 2026-12-08), the Reports tab one per Book or Tenant report; the Funds Under Management Report adds a period form there, D129, accepted 2026-12-10, landed 2026-12-10, and the Fee Income Report uses the same form, D130, accepted 2026-12-10, landed 2026-12-10; the Custodian Reconciliation Report adds a form with an account and a run, D131, accepted 2026-12-11, landed 2026-12-11). The Due Diligence Register adds a form with one date, D132, accepted 2026-12-16, landed 2026-12-17. The Pricing Error Report adds a form with a fund and one of its pricing errors ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) PE37; accepted and landed 2026-12-29). The Fund Tax Statement adds the tax year form with no mark of a closed tax year, and the Fund Tax Return Report a form with a fund and one of its tax years ([adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) TS33, TS37; accepted and landed 2027-01-01). The Fund Update adds a form with a fund and one of its quarter ends ([adviser-portal-fund-update.md](adviser-portal-fund-update.md) UP34; accepted and landed 2027-01-01). The Limit Breach Report adds a form with a fund and a quarter end that its limits are checked through ([adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) FL28; accepted and landed 2027-01-01).

---

## History

What changed in this file after it was accepted. Each row is a section above. The text of each change is in git (`git log -p -- docs/adviser-portal/adviser-portal-reports.md`).

| Date | With | Section |
| --- | --- | --- |
| 2026-11-21 | [bank-reconciliation](../features/bank-reconciliation.md) | Tenant-scoped reports |
| 2026-11-26 | [valuation-history](../features/valuation-history.md) | Adviser Balances for a past date |
| 2026-11-26 | — | The amendments became the sections above. No behaviour changed |
| 2026-11-27 | — | Backend prerequisites: the Customer's `reports.customer.create` and the Tenant policies; the demo tenant's three grants. No behaviour changed |
| 2026-11-28 | [fif-report](../features/fif-report.md) | Backend prerequisites: four seeded reports and the FIF Report PublicId. FIF Report (D114). Still open |
| 2026-11-28 | [income-summary](../features/income-summary.md) | Backend prerequisites: five seeded reports and the Tax Year Income Summary PublicId. Tax Year Income Summary (D115). Still open |
| 2026-11-30 | [closed-tax-year](../features/closed-tax-year.md) | Still open: the PDFs say whether the tax year is closed; the form does not mark it |
| 2026-12-01 | [adviser-portal-closed-tax-year](adviser-portal-closed-tax-year.md) | API calls used by the portal: the Tenant item. D114, D115: the mark and the line. Closed tax year. Still open: the bullet of the mark goes |
| 2026-12-03 | [adviser-portal-page-pass](adviser-portal-page-pass.md) | Page structure, History panel: the status of an execution is a status badge with its tone |
| 2026-12-04 | [adviser-portal-page-structure](adviser-portal-page-structure.md) | Current slice, Routes, API calls, Page structure, Polling, States, Role matrix, R1–R3, R5, R6, R8, R9, D52, D114, D115, Tests, Still open: three views in both places (PS19); the reports as a list with "Run" (PS20); Schedules and History as tables, and "New schedule" (PS21, PS22); the run under the form (PS23); the runs and schedules of one Customer by `customerId` (PS24, reports R18); the firm reports in the tabs (PS25); the tabs as routes on the shared page components (PS26) |
| 2026-12-04 | [names-not-ids](../fixes/names-not-ids.md) | Customer page, Schedules and History: the Report cell, and the heading of the schedule form in edit, are the row's `reportName` |
| 2026-12-06 | [performance-report](../features/performance-report.md) | Backend prerequisites: six seeded reports and the Performance Report PublicId. Performance Report (D116). Still open: three shapes of form on the Customer page |
| 2026-12-08 | [report-schedule-period](../features/report-schedule-period.md) | A period in a schedule (D119). Backend prerequisites, Current slice Out, Schedules, Cron presets, D110, D116: the period form of a schedule, its crons and the select "Balances". Accepted, not landed |
| 2026-12-08 | [customer-statement](../features/customer-statement.md) | Customer Statement (D120). Backend prerequisites: seven seeded reports and the Customer Statement PublicId. D119: "Last quarter" selected for the report. Still open: a fourth shape of form. Accepted, not landed |
| 2026-12-08 | [report-batches](../features/report-batches.md) | Report batches (D121–D125). Routes, API calls, the tabs of `/reports`, Role matrix: the batch form, the schedules for every Customer, the tab Batches, the page of a batch and the section "Automatic reports" of a Customer. Accepted, not landed |
| 2026-12-09 | [trade-confirmation](../features/trade-confirmation.md) | Trade documents (D126–D128). Backend prerequisites: an eighth seeded report. Current slice Out, API calls, Role matrix, D125, Still open: the documents of a fill on the order page and the transaction page, "Make again", and a report made by an event in the lists of a Customer. Accepted, not landed |
| 2026-12-10 | [funds-under-management-report](../features/funds-under-management-report.md) | Tenant-scoped reports: the Funds Under Management Report (D129), its form and its schedule form on `/reports`. Backend prerequisites: a ninth seeded report and its PublicId. D119: a schedule period for a Tenant-scoped report. Tests, Still open. Accepted, not landed |
| 2026-12-10 | [fee-income-report](../features/fee-income-report.md) | Tenant-scoped reports: the Fee Income Report (D130), with the form and the schedule form of D129. Backend prerequisites: a tenth seeded report and its PublicId. Tests and "Still open". Accepted, not landed |
| 2026-12-11 | [custodian-reconciliation-report](../features/custodian-reconciliation-report.md) | Tenant-scoped reports: the Custodian Reconciliation Report (D131), its form, its schedule form and its rows on `/reports`, and its two calls to `/custodian-reconciliations`. Backend prerequisites: an eleventh seeded report and its PublicId. Tests and "Still open". Accepted, not landed |
| 2026-12-11 | — | Current slice Out, the note under Routes and the Role matrix: a Customer has the Customer Portal, which replaced "no portal client" (found by report-batches). No behaviour changed |
| 2026-12-16 | [due-diligence-file-and-register](../features/due-diligence-file-and-register.md) | Tenant-scoped reports: the Due Diligence Register (D132), its form with one date, its schedule form with no parameter and its rows on `/reports`. "Cron presets": a fourth preset, "Yearly, on 1 July", for this report only. Backend prerequisites: a twelfth seeded report and its PublicId. Tests and "Still open". Accepted, not landed |
| 2026-12-17 | [due-diligence-file-and-register](../features/due-diligence-file-and-register.md) | D132 landed as written: the form, the schedule form with "Yearly, on 1 July" and the words of the rows. No rule changed |
| 2026-12-17 | [compliance-role.md](../features/compliance-role.md) | D132: the register is offered by what the server lists; a ComplianceOfficer on `/reports`. Accepted, not landed |
| 2026-12-17 | [compliance-role.md](../features/compliance-role.md) | D132 landed as written. For a ComplianceOfficer `/reports` reads the Tenant scope (`GET /reports?scope=Tenant`, and the schedules and the history of that scope) and not the Book scope, whose call would answer 403, as the role holds no `reports.book.*`; the heading's description reads "These run for the firm." No rule changed |
| 2026-12-27 | [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) | The forms of the Bank Reconciliation Report and the Custodian Reconciliation Report, on the Reports page and in a schedule, list a fund's account and send `fundBankAccountId` or `fundSafekeepingAccountId`; History and a schedule name it (its FU40). Accepted, landed 2026-12-27 |
| 2026-12-29 | [adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) | Tenant-scoped reports: PE37, the form of the Pricing Error Report and its row in History. "Still open": one more shape of form. Accepted, landed 2026-12-29 |
| 2027-01-01 | [adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) | Two sections, Fund Tax Statement and Fund Tax Return Report, that point to TS33 to TS38. API calls: a batch with `taxYear`. D121, D123, D124: a batch of a tax year. D128: the Fund Exit Notice. "Still open": two more shapes of form. Accepted, landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-update.md](adviser-portal-fund-update.md) | A section, Fund Update, that points to UP34. Backend prerequisites, Tests. "Still open": one more shape of form. Accepted, landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) | A section, Limit Breach Report, that points to FL28 and FL29. Backend prerequisites. "Still open": one more shape of form. Accepted, landed 2027-01-01 |
