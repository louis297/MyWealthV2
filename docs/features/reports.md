---
title: "Reports"
status: accepted
language: en
owner: ""
created: 2026-10-12
last_updated: 2027-01-01
related:
  - ../function-plan.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../architecture.md
  - ../glossary.md
  - ../adr/0017-background-worker.md
  - net-worth.md
  - accounts.md
  - holdings.md
  - custody-mode-grouping.md
  - bank-reconciliation.md
  - interest-run.md
  - dividends.md
  - fif-report.md
  - income-summary.md
  - performance-report.md
  - report-schedule-period.md
  - customer-statement.md
  - report-batches.md
  - trade-confirmation.md
  - funds-under-management-report.md
  - fee-income-report.md
  - custodian-reconciliation-report.md
  - due-diligence-file-and-register.md
  - compliance-role.md
  - fund-dealing.md
  - fund-pricing-errors.md
  - fund-tax-statements.md
  - fund-update.md
  - fund-limits.md
---

# Reports

Phase 3 domain. A catalog of reports plus execution infrastructure on `webapi` and the background `worker` (ADR 0017). Reports are not a single artefact. Each report declares its scope (`Customer`, `Book` or `Tenant`), allowed triggers, and the parameters it requires. A shared pipeline handles grant checks, trigger checks, and enqueue; each report supplies its own parameter validation and scope rules.

First phase ships two reports and both UI entry points:

- **Customer Transactions Report** (`Customer` scope) — transactions in a required date range for one Customer. Surfaced on the Customer page.
- **Adviser Balances Report** (`Book` scope) — point-in-time cash and holding lines for every account under an Adviser’s customers. Surfaced on the Adviser Portal Reports tab.

Both support manual trigger and editable recurring schedules. The first report made by an event is the Trade Confirmation (below).

Later slices add a third and a fourth report: the **Bank Reconciliation Report** (`Tenant` scope, [bank-reconciliation.md](bank-reconciliation.md)) and the **FIF Report** (`Customer` scope, manual only, [fif-report.md](fif-report.md)), the FIF figures of one Customer for one New Zealand tax year, surfaced on the Customer page and on the Customer Portal's Reports page. A fifth, the **Tax Year Income Summary** (`Customer` scope, manual only, [income-summary.md](income-summary.md)), lists the dividends and interest of one Customer for one tax year, in NZD, with the tax taken, through the same two entry points. A sixth, the **Performance Report** (`Customer` scope, [performance-report.md](performance-report.md)), prints the returns of one Customer over a period of days, with charts, through the same two entry points. It is the first report that draws a chart.

A schedule may name a **schedule period** in place of dates, the last month, quarter, half year or year, which becomes two dates on each execution ([report-schedule-period.md](report-schedule-period.md); landed 2026-12-08). With it the Performance Report can be scheduled.

A seventh report, the **Customer Statement** (`Customer` scope, manual and scheduled, [customer-statement.md](customer-statement.md), landed 2026-12-08), prints what the firm held for one Customer on the platform at the end of a period and everything that happened in it, through the same two entry points. Its header prints the firm details of the Tenant.

A **report batch** makes one Customer-scoped report for each Customer it is turned on for, by hand or by a schedule for every Customer, with one execution per Customer ([report-batches.md](report-batches.md); accepted 2026-12-08, landed 2026-12-09). It is the firm's instruction: a TenantAdmin makes and reads it.

An eighth report, the **Trade Confirmation** (`Customer` scope, made by an event only, [trade-confirmation.md](trade-confirmation.md); accepted 2026-12-09, landed 2026-12-09), is a PDF of one page that the platform makes when a fill of an order is posted, for a Customer the report is turned on for, with a second document when the broker cancels the trade. Nobody asks for it. It is the first report made by a domain event (R21).

A ninth report, the **Funds Under Management Report** (`Tenant` scope, manual and scheduled, [funds-under-management-report.md](funds-under-management-report.md); accepted 2026-12-10, landed 2026-12-10), prints how the funds under management of the firm moved over a period: the value at the start and at the end, what Customers paid in and took out, the advisory fees and the investment result, per currency and per Adviser, with the largest payments and a chart. It is the first report of the firm about itself, and it prints one read, the movement of funds under management.

A tenth report, the **Fee Income Report** (`Tenant` scope, manual and scheduled, [fee-income-report.md](fee-income-report.md); accepted 2026-12-10, landed 2026-12-10), prints the fees of the firm over a period: the advisory fee accrued, billed, collected, waived and unpaid, and the trade fees charged, per currency, per Adviser and per Customer, with the advisory fee charges by the month they are for and the fees taken to date. It prints one read, fee income.

An eleventh report, the **Custodian Reconciliation Report** (`Tenant` scope, manual and scheduled, [custodian-reconciliation-report.md](custodian-reconciliation-report.md); accepted 2026-12-11, landed 2026-12-11), prints one stored custodian reconciliation of one safekeeping account, the run that is named or the newest one: the counts and every line with the custodian's quantity, the platform's and what explains the difference. It is the twin of the Bank Reconciliation Report, and it starts no run.

A twelfth report, the **Due Diligence Register** (`Tenant` scope, manual and scheduled, [due-diligence-file-and-register.md](due-diligence-file-and-register.md); accepted 2026-12-16, landed 2026-12-17), prints one line for every Customer of the firm as the platform holds them when it is made: the state of the due diligence record, the level, the risk rating, the days of the approvals and of the reviews, whether the record is due or overdue for review, three marks and the keep-until day of a Customer who has left; and counts of Customers for a year, each beside the question of the firm's annual report that it helps with. It is the first report that names every Customer with a rating, and it is read by a TenantAdmin only.

**Status is `accepted`.** Implementation follows this file.

---

## 1. Summary

The platform owns a report catalog. Each report has an id, name, function description, scope (`Customer`, `Book` or `Tenant`; `Tenant` from [bank-reconciliation.md](bank-reconciliation.md) R22), and allowed trigger methods (manual / scheduled / event). Tenants are granted access via `TenantReports`. Schedules and executions must name a `ReportId`.

Policies are split by scope:

- `reports.customer.read` / `reports.customer.create`
- `reports.book.read` / `reports.book.create`

Customer receives `reports.customer.read` and `reports.customer.create`, the create for requesting their own report only (R5). TenantAdmin and Adviser receive all four; TenantAdmin also holds `reports.tenant.read` / `reports.tenant.create` (R6). SystemAdmin receives none of them. Grant and revoke use `tenants.manage`.

A shared request pipeline checks the coarse policy, the tenant grant, and allowed triggers, then delegates parameter and scope validation to the specific report. The frontend sends `reportId` plus a free-form `parameters` object; it never sends a class or method name. A registry maps `ReportId` to an `IReportGenerator`. Generation runs on the worker via Hangfire. Results are stored and downloadable. A report may also be made by a domain event: a handler on the worker stores the execution, and the same job generates it (R21).

---

## 2. Scope

**In**

- Report catalog (`Reports`): platform table. PublicId (external), Code (stable internal key), Name, Function, Scope, AllowedTriggers, IsActive. No tenant column.
- Tenant–report grant (`TenantReports`): a row must exist before the tenant can use the report. Generator checks Report.IsActive **and** the TenantReport row.
- Tenant grant list returns active catalog rows only. Granting a platform-inactive report is 404 and inserts no row.
- Catalog IsActive write: SystemAdmin may set `Reports.IsActive`. Setting it to false cascades a revoke of every `TenantReports` row for that report (Hangfire recurring jobs removed; schedule and execution rows stay). Setting it back to true does not restore any grants. The report then reappears on each tenant grant list as not granted.
- Platform catalog read: `GET /reports/catalog` (`tenants.manage`) returns every catalog row, including inactive. It is not `GET /reports`.
- Catalog AllowedTriggers write: SystemAdmin may set `Reports.AllowedTriggers`. Removing `"scheduled"` disables every existing schedule for that report (sets `ReportSchedule.IsActive` false and removes the Hangfire job) but leaves the rows and does not revoke grants. Adding `"scheduled"` does not re-enable those schedules.
- `ReportSchedule`: must name `ReportId`; carries the parameters the report requires, which may name a schedule period in place of dates ([report-schedule-period.md](report-schedule-period.md) R3, R10); editable (cron, active flag).
- `ReportExecution`: one run (manual, scheduled, or event).
- Shared pipeline: policy → grant → allowed trigger → report-specific parameter + scope checks → persist → enqueue.
- Manual trigger and editable recurring schedules for both reports.
- Event enqueue hook: a handler of a domain event stores an execution with the trigger kind `Event` (R21). It is built by [trade-confirmation.md](trade-confirmation.md) (accepted 2026-12-09, landed 2026-12-09).
- Worker (Hangfire). Generation re-validates scope.
- Two first-phase reports:
  - Customer Transactions Report
  - Adviser Balances Report
- Output: PDF only, built with QuestPDF inside the generator. No Markdown-to-PDF. No external template files.
- Result files on a shared volume. Execution stores a relative key, not an absolute path.
- `parameters` JSON max 8 KB. Generator accepts only its known fields.
- Policies as above.
- Adviser Portal:
  - Customer page: list + generate + schedules + history for Customer-scoped reports.
  - Reports tab: list + generate + schedules + history for Book-scoped reports.
- Isolation tests.

**Out**

- Per-report policies finer than the scope pairs (customer / book / tenant).
- Historical as-of snapshots. The Adviser Balances Report for the end of a past day (`date`) is [valuation-history.md](valuation-history.md) R16–R20; a relative date in a schedule is the schedule period of [report-schedule-period.md](report-schedule-period.md).
- FX fold.
- Live vendor prices.
- Email delivery of results.
- The Customer Portal pages. They are [customer-portal.md](../customer-portal/customer-portal.md); this spec owns only the routes and the Customer's policies (R5).
- Event bindings beyond the two of the Trade Confirmation (R21).
- Fees, invitation, or other domains.

Note: the Customer's client is the Customer Portal (client `customer-portal`). There a Customer lists and downloads the Customer-scoped executions that target them and requests one for themself (R5).

---

## 3. Stories

1. As an Adviser I open a Customer and see the Customer-scoped reports I can run for them; I can generate now or create a schedule.
2. As an Adviser I open the Reports tab and see Book-scoped reports; I can generate now or create a schedule for my own book.
3. As a TenantAdmin I can do the same, and on Book-scoped reports I can select a subordinate Adviser.
4. As a Customer I can list and download Customer-scoped executions that target me, and request one for myself; I cannot schedule (R5).
5. As a SystemAdmin I see every active catalog report for a tenant and enable or disable each one. A platform-inactive report is not on that list. Platform catalog configuration is the Back Office `/reports` page (`GET /reports/catalog`, `PUT /reports/{id}`). Scalar calls the same verbs.
6. As any allowed caller I can change or disable a schedule; the next Hangfire run uses the new definition.
7. As the system, when a registered event occurs, I can enqueue an execution for a report that allows it and that the tenant has been granted. The first event is a posted fill of an order, for the Trade Confirmation (R21).

---

## 4. Rules

| ID | Rule |
| --- | --- |
| R1 | Missing / dead Bearer → 401, never 302. Policy fail → 403. |
| R2 | Path `{id}` and JSON `id` are PublicId. Internal ints never appear. |
| R3 | A schedule or manual request must name a ReportId. The report must exist, be granted to the tenant, and allow the requested trigger. Otherwise 404. A report batch names a ReportId by the same rule, and the report must take a batch ([report-batches.md](report-batches.md) R4; accepted 2026-12-08, landed 2026-12-09). A report made by an event is named by its handler; when it is not active, not granted or does not allow `event`, nothing is stored (R21). |
| R4 | Coarse policy is required before report-specific checks: Customer-scoped mutations need `reports.customer.create`; Book-scoped mutations need `reports.book.create`. Reads follow the same split. Tenant-scoped mutations need `reports.tenant.create`. The `scope` filter of `GET /reports`, `GET /reports/schedules` and `GET /reports/executions` takes `Customer`, `Book` and `Tenant`. |
| R5 | Customer role has `reports.customer.read` and `reports.customer.create`. A Customer may read executions targeted at self, and `POST /reports/request` succeeds only when `parameters.customerId` is the caller (else 404). `POST /reports/schedules` and the other schedule verbs stay 403 for a Customer, and so do Book-scoped and Tenant-scoped routes ([../customer-portal/customer-portal.md](../customer-portal/customer-portal.md)). |
| R6 | TenantAdmin and Adviser have the four Customer and Book policies. Only TenantAdmin holds `reports.tenant.read` and `reports.tenant.create`: Adviser and Customer → 403 on a Tenant-scoped request, schedule or execution, and a Tenant-scoped execution is visible to every TenantAdmin of the Tenant (bank-reconciliation R22–R25). SystemAdmin has none of the `reports.*` policies and cannot call `GET /reports`, request, schedule, or download. Listing the catalog for a tenant, granting, and revoking use `tenants.manage`. A report may name a permission of its own in code, which then stands in the place of the two policies of its scope for a request, a schedule, a list, a read and a download, and for who sees an execution and a schedule of it. One report does: `due-diligence-register` takes `due-diligence.register`, one of the compliance permissions, which a ComplianceOfficer holds and a TenantAdmin holds unless the Tenant reserves compliance. A ComplianceOfficer holds no other `reports.*` policy, so `GET /reports` lists that one report to the role ([compliance-role.md](compliance-role.md) R13; accepted 2026-12-17, landed 2026-12-17). A second report does: `customer-advice-document` takes `advice.read` in the place of `reports.customer.read`, and an execution of it is listed, read and downloaded by a holder of `advice.read` in the scope of the Customer routes, so a ComplianceOfficer reads it and a Customer does not; the Customer downloads the document on a route of the advice record ([advice-document.md](advice-document.md) R2, R32; accepted and landed 2026-12-23). A result file of one Tenant-scoped report reaches others by a route that is not a report route: the execution of the Fund Update that a TenantAdmin released is downloaded under `/dealing-funds` by a holder of `dealing-instructions.read`; the report routes stay as they are ([fund-update.md](fund-update.md) R40, R43; accepted 2026-12-29, landed 2026-12-29). |
| R7 | Adviser on a Book-scoped report may only target self. TenantAdmin may target any Adviser in the same tenant. Cross-tenant or unknown → 404. |
| R8 | Adviser on a Customer-scoped report may only target an assigned Customer. TenantAdmin may target any Customer in the tenant. Customer (read) only self. A TenantAdmin may also target the Customers a report is turned on for, with one instruction, by a report batch (R19). |
| R9 | Each report declares its required parameters and performs its own scope validation after the shared pipeline. |
| R10 | All trigger paths for a given report call the same generation service. An execution made for an event is generated by the same job as the execution of a request (R21). |
| R11 | A schedule change updates the Hangfire recurring job before the next fire. |
| R12 | Only succeeded executions expose a download. |
| R13 | Customer Transactions Report: `customerId` + `from` + `to` required; `includeClosedAccounts` defaults false; reversals marked and placed next to the original. `to` is the last day of the report. A schedule may send `period` in place of `from` and `to`, and a request may not ([report-schedule-period.md](report-schedule-period.md) R8, R11, R12; landed 2026-12-08). |
| R14 | Adviser Balances Report: server sets `asOf` at job creation; zero-balance accounts omitted; holdings with quantity ≤ 0 omitted; `includeClosedAccounts` defaults false; subtotals required; Adviser may omit `adviserId`, other roles may not. An optional `date` (manual requests only) makes it the report of the end of that past day ([valuation-history.md](valuation-history.md) R16–R20). A schedule may send `period`: each run is then the report of the end of the last day of that period ([report-schedule-period.md](report-schedule-period.md) R15; landed 2026-12-08). |
| R15 | Catalog `IsActive` may be written by SystemAdmin (`tenants.manage`). Transition to false revokes every `TenantReports` row for that report (Hangfire jobs removed; `ReportSchedule` and `ReportExecution` rows stay; schedule `IsActive` is unchanged). Transition to true restores no grants. |
| R16 | Catalog `AllowedTriggers` may be written by SystemAdmin (`tenants.manage`). Removing `"scheduled"` disables every existing schedule for that report (IsActive false + Hangfire RemoveIfExists) but leaves the rows and does not revoke grants. Adding `"scheduled"` does not re-enable those schedules. |
| R17 | `GET /tenants/{tenantId}/reports` returns active catalog rows only. Granting a platform-inactive report is 404 and inserts no row. `GET /reports/catalog` returns every catalog row, including inactive, and has no `granted` field. |
| R18 | `GET /reports/executions` and `GET /reports/schedules` take an optional `customerId`, the PublicId of a Customer. With it the list keeps the rows whose stored `parameters.customerId` is that id, and no other: a row of a Book-scoped or Tenant-scoped report has none and is left off. It is a filter inside what the caller can see (R5, R6, R8), applied before paging, and `totalCount` counts the filtered set. It joins `scope` and `reportId`. An id the caller cannot see (another Tenant's Customer, for an Adviser a Customer that is not assigned, for a Customer another Customer), and an id that is no Customer, give an empty list with 200: the id is a filter of a list, not a resource, so there is no 404 and no 403. A value that is not a GUID is 400. A caller that sends no `customerId` gets the list as before ([../adviser-portal/adviser-portal-page-structure.md](../adviser-portal/adviser-portal-page-structure.md), "Server part"). |
| R19 | **Report batch.** Accepted 2026-12-08, landed 2026-12-09: [report-batches.md](report-batches.md). One instruction of a TenantAdmin (`reports.tenant.create`, `reports.tenant.read`) makes one Customer-scoped report for every Customer it applies to: `POST /reports/batches` with `{ reportId, parameters: { from, to } }`, or each run of a schedule stored with `everyCustomer` `true` and `parameters` `{ period }`. It stores one execution per Customer, each the record of a request (R10), and one item per Customer that names it; one `worker` job per batch generates them one after another. `GET /reports/batches`, `/{id}` and `/{id}/items` give the status, the counts and, for a refusal, the reason; `POST /reports/batches/{id}/retry` makes a new execution for each one that failed. A `Failed` execution stores a failure kind, `Refused` or `Faulted`. `customer-statement` and `customer-performance` take a batch. Rules: [report-batches.md](report-batches.md) R1–R30. `customer-fund-tax-statement` takes a batch too, with `{ taxYear }` and with no schedule for every Customer: its batch is made for every Customer whom a fund taxed in the year ([fund-tax-statements.md](fund-tax-statements.md) R18; accepted 2026-12-28, landed 2026-12-28). |
| R20 | **Automatic reports of a Customer.** Accepted 2026-12-08, landed 2026-12-09: [report-batches.md](report-batches.md) R31–R36. Per Customer and report that takes a batch, a choice of on or off, written by a TenantAdmin (`PUT /users/customers/{id}/automatic-reports/{reportId}`) and read in the Customer's scope (`GET /users/customers/{id}/automatic-reports`); with no choice the report is off. A batch makes a report only for a Customer it is on for when the batch starts. A request and a schedule that name the Customer do not read it. A report made by an event has a choice only when its event side reads one: the trade confirmation does, and the advice document does not, so it is not in the list and the `PUT` with its id → 404 ([advice-document.md](advice-document.md) R8; accepted and landed 2026-12-23). A report that takes a batch has a choice only when its batch side reads one: the Fund Tax Statement does not, so it is not in the list and the `PUT` with its id → 404 ([fund-tax-statements.md](fund-tax-statements.md) R18; accepted 2026-12-28, landed 2026-12-28). |
| R21 | **A report made by an event.** Accepted 2026-12-09, landed 2026-12-09: [trade-confirmation.md](trade-confirmation.md). A report with an **event side** is made by the platform when a domain event is delivered by the outbox to its handler on the `worker`. The handler stores one execution with the trigger kind `Event`, no person, the snapshot of the document and an **event key**, when the report is active, granted to the Tenant and allows `event`, and, where its spec says so, turned on for the Customer as an automatic report (R20); otherwise it stores nothing. An event key is unique among the executions of a Tenant and a report that are not `Failed`, so an event delivered twice makes one document. `GET /reports/executions` takes an optional `triggerKind` and, without it, leaves an execution made by an event off; `GET /reports/executions/{id}` and the download do not look at the trigger kind. `POST /reports/executions/{id}/retry` (`reports.tenant.create`) makes a `Failed` execution of an event again, as a new execution with the same key. The first report is `customer-trade-confirmation`, whose events are a posted and a broken fill of an order; it has no request, no schedule and no batch. Rules: [trade-confirmation.md](trade-confirmation.md) R1–R29. The second is `customer-advice-document`, whose event is the give of an advice record: it is made for every Customer of a Tenant that has the grant and reads no choice, and a holder of `advice.manage` has the document made for a given record that has none ([advice-document.md](advice-document.md) R5 to R9; accepted and landed 2026-12-23). The third is `customer-unit-confirmation`, whose event is the deal of an application or a redemption of units: made for every dealt instruction of a Tenant that has the grant, whatever the Customer chose ([fund-dealing.md](fund-dealing.md) R37 to R40; accepted 2026-12-26, landed 2026-12-26). A fourth report is made by an event, `customer-pricing-error-notice` ([fund-pricing-errors.md](fund-pricing-errors.md) R37; accepted 2026-12-27, landed 2026-12-27). A fifth is `customer-fund-exit-notice`, made for each unit holder who left a managed fund when the tax of the quarter is applied ([fund-tax-statements.md](fund-tax-statements.md) R23; accepted 2026-12-28, landed 2026-12-28). |

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| Report | entity (catalog) | Platform-owned. PublicId, Code (stable), Name, Function, Scope, AllowedTriggers, IsActive. |
| TenantReport | entity | Grant: TenantId + ReportId. Presence of the row is the tenant configuration. |
| ReportSchedule | entity | Recurring definition. References ReportId. Stores the parameter set the report requires (e.g. customerId or adviserId). |
| ReportExecution | entity | One run. References ReportId (and optionally ScheduleId). TriggerKind, Status, result reference. One made for an event has the trigger kind `Event` and an event key ([trade-confirmation.md](trade-confirmation.md) R7, R8; accepted 2026-12-09, landed 2026-12-09). |
| ReportBatch, ReportBatchItem | entity | One instruction for many Customers, and the execution made for each ([report-batches.md](report-batches.md) §5; accepted 2026-12-08, landed 2026-12-09). |
| CustomerAutomaticReport | entity | Whether a report is on or off for a Customer ([report-batches.md](report-batches.md) R31; accepted 2026-12-08, landed 2026-12-09). |

Invariants:

- A schedule references exactly one Report.
- An execution references exactly one Report.
- A tenant can use a report only when Report.IsActive is true **and** a TenantReport row exists.
- A platform-inactive report is not offered for tenant grant. The tenant grant list omits it. Granting it is rejected.
- Disabling a catalog report (`IsActive` false) revokes every tenant grant for that report. Re-enabling the catalog does not recreate any `TenantReports` rows. The report then reappears on tenant grant lists as not granted.
- Scope on the Report selects which policy pair applies.
- AllowedTriggers gates manual / scheduled / event.

Domain events:

- None raised by this slice. The first events a report reads are `OrderFillPosted` and `OrderFillBroken`, raised by the order aggregate ([trade-confirmation.md](trade-confirmation.md) R4; accepted 2026-12-09, landed 2026-12-09).

Update [domain-model.md](../domain-model.md) when accepted.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| Reports | add | Platform table. PublicId unique; Code unique; Scope; AllowedTriggers; IsActive. No TenantId |
| TenantReports | add | TenantId + ReportId unique. Presence = configured for that tenant |
| ReportSchedules | add | ReportId, TenantId, ParametersJson (max 8 KB), IsActive, Cron. RowVersion + audit |
| ReportExecutions | add | ReportId, ScheduleId (nullable), TenantId, TriggerKind, Status, ParametersJson, AsOf (nullable), TriggeredByUserId, ResultStorageKey, ErrorMessage. RowVersion + audit |
| ReportBatches, ReportBatchItems, CustomerAutomaticReports | add | [report-batches.md](report-batches.md) §6, one script (accepted 2026-12-08, landed 2026-12-09). It also adds `ReportSchedules.EveryCustomer` and `ReportExecutions.FailureKind` |
| ReportExecutions | alter | `EventKey nvarchar(100) NULL`: set if and only if `TriggerKind` is `Event`; unique per Tenant and report among rows that are not `Failed` ([trade-confirmation.md](trade-confirmation.md) §6, one script; accepted 2026-12-09, landed 2026-12-09) |

Script: `database/schema/0019_reports.sql`.

Hangfire tables in schema `Hangfire`.

Seed the two first-phase reports (by Code) in `0019_reports.sql`; `0045` adds `bank-reconciliation`, `0062` adds `customer-fif`, `0063` adds `customer-income-summary` and `0073` adds `customer-performance`. A script of [customer-statement.md](customer-statement.md) adds `customer-statement` (landed 2026-12-08). A script of [trade-confirmation.md](trade-confirmation.md) adds `customer-trade-confirmation` (accepted 2026-12-09, landed 2026-12-09). A script of [funds-under-management-report.md](funds-under-management-report.md) adds `funds-under-management` (accepted 2026-12-10, landed 2026-12-10). A script of [fee-income-report.md](fee-income-report.md) adds `fee-income` (accepted 2026-12-10, landed 2026-12-10). A script of [custodian-reconciliation-report.md](custodian-reconciliation-report.md) adds `custodian-reconciliation` (accepted 2026-12-11, landed 2026-12-11). A script of [due-diligence-file-and-register.md](due-diligence-file-and-register.md) adds `due-diligence-register` (accepted 2026-12-16, landed 2026-12-17). The demo tenant's grants are in §6.1. New tenants are **not** auto-granted.

### 6.1 Scope and AllowedTriggers columns

These are ordinary `nvarchar` columns on `Reports`, not extra tables and not integer enums. Strings keep later value changes free of a schema rewrite.

- `Scope`: `"Customer"`, `"Book"` or `"Tenant"` (`CK_Reports_Scope`; `Tenant` from script `0045`). Selects which policy pair applies (`reports.customer.*`, `reports.book.*` or `reports.tenant.*`) and which parameter set the generator expects. A `Tenant` report runs across the whole Tenant.
- `AllowedTriggers`: which of manual / scheduled / event this report accepts. Stored as a JSON array, for example `["manual","scheduled"]`. The pipeline rejects a trigger the report does not allow.
- Seeded codes: `customer-transactions` (PublicId `8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f11`, scope `Customer`), `adviser-balances` (PublicId `5a9d3c70-2e84-4b1f-8c36-7f1e0a9d5b22`, scope `Book`) `bank-reconciliation` (PublicId `3e7b9d14-6c2a-4f58-b0e1-9a4d2c7f8e33`, scope `Tenant`), `customer-fif` (PublicId `7d2f6b48-1a9c-4e35-a7d0-5c8e3b1f9a44`, scope `Customer`, script `0062`), `customer-income-summary` (PublicId `4b6e2d91-3f7a-4c18-9d52-8a1e7c0b6f55`, scope `Customer`, script `0063`) and `customer-performance` (PublicId `2c8f5a36-9e1d-4b74-8a63-1f5d9c2e7b66`, scope `Customer`, script `0073`). The first three allow `manual` and `scheduled`; `customer-fif` and `customer-income-summary` allow `manual` only ([fif-report.md](fif-report.md) R4, [income-summary.md](income-summary.md) R17). `customer-performance` was seeded with `manual` only; a script adds `scheduled` to a row that still reads `["manual"]` ([report-schedule-period.md](report-schedule-period.md) R13, §6; landed 2026-12-08). `customer-statement` (PublicId `9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77`, scope `Customer`) allows `manual` and `scheduled` ([customer-statement.md](customer-statement.md) R1, landed 2026-12-08). `customer-trade-confirmation` (PublicId `6e1b4c83-7a2f-4d96-a5c8-0b3e9f7d1a88`, scope `Customer`) allows `event` only ([trade-confirmation.md](trade-confirmation.md) R1; accepted 2026-12-09, landed 2026-12-09). `funds-under-management` (PublicId `1f4c7a92-8d3e-4b65-9c07-6a2e5d8b3c99`, scope `Tenant`) allows `manual` and `scheduled` ([funds-under-management-report.md](funds-under-management-report.md) R22; accepted 2026-12-10, landed 2026-12-10). `fee-income` (PublicId `5d8a2f60-3c1e-4a97-b2d4-9e6f1c7a3baa`, scope `Tenant`) allows `manual` and `scheduled` ([fee-income-report.md](fee-income-report.md) R22; accepted 2026-12-10, landed 2026-12-10). `custodian-reconciliation` (PublicId `8b2e6d47-4f9a-4c13-a8e5-7d0c2f6a1ebb`, scope `Tenant`) allows `manual` and `scheduled` ([custodian-reconciliation-report.md](custodian-reconciliation-report.md) R1; accepted 2026-12-11, landed 2026-12-11). `due-diligence-register` (PublicId `4c9e7b15-2a6d-4f83-b1c7-8e3f0d5a2acc`, scope `Tenant`) allows `manual` and `scheduled` ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R32; accepted 2026-12-16, landed 2026-12-17).
- Grants: `webapi --seed-demo` and `TestSeed` grant the eleven reports to the demo tenant; `--seed-demo` does it in any environment, does not grant a platform-inactive report, and is idempotent on `(TenantId, ReportId)` ([demo-tenant-seed.md](demo-tenant-seed.md)). The seventh is `customer-statement` ([customer-statement.md](customer-statement.md) R37, landed 2026-12-08). An eighth, `customer-trade-confirmation`, is granted by the same rule ([trade-confirmation.md](trade-confirmation.md) R34; accepted 2026-12-09, landed 2026-12-09). A ninth, `funds-under-management`, likewise ([funds-under-management-report.md](funds-under-management-report.md) R45; accepted 2026-12-10, landed 2026-12-10). A tenth, `fee-income`, likewise ([fee-income-report.md](fee-income-report.md) R44; accepted 2026-12-10, landed 2026-12-10). An eleventh, `custodian-reconciliation`, likewise ([custodian-reconciliation-report.md](custodian-reconciliation-report.md) R20; accepted 2026-12-11, landed 2026-12-11). A twelfth, `due-diligence-register`, likewise ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R52; accepted 2026-12-16, landed 2026-12-17). Other tenants are not auto-granted.
- `customer-unit-confirmation` (PublicId `9c4e2a17-5b3d-4f68-8e1a-2d7c6b0f3a59`, scope `Customer`) allows `event` only, and is granted to the demo tenant by the same rule ([fund-dealing.md](fund-dealing.md) R37, §9.1; accepted 2026-12-26, landed 2026-12-26).
- `customer-pricing-error-notice` (PublicId `70938645-6afd-4381-b5cb-5844f6a2d5b5`, scope `Customer`) allows `event` only, and `pricing-error-report` (PublicId `259619e7-bf90-40ae-be83-931f0a9a27fb`, scope `Tenant`) allows `manual` only, with the parameter `pricingErrorId`. Both are granted to the demo tenant by the same rule ([fund-pricing-errors.md](fund-pricing-errors.md) R37, R39, §9.1; accepted 2026-12-27, landed 2026-12-27).
- `customer-fund-tax-statement` (PublicId `431c6a98-275f-4e9a-960e-dafd251fc316`, scope `Customer`) allows `manual` only, with the parameters `customerId` and `taxYear`; it takes a batch with `taxYear`, and no schedule. `customer-fund-exit-notice` (PublicId `31083fa9-e73d-4366-bdb1-1bf4709e8575`, scope `Customer`) allows `event` only. `fund-tax-return-report` (PublicId `51870a5a-dcb7-4361-aa6b-96f56bca8c9b`, scope `Tenant`) allows `manual` only, with `managedFundId` and `taxYear`. The three are granted to the demo tenant by the same rule ([fund-tax-statements.md](fund-tax-statements.md) R15, R23, R40, §9.1; accepted 2026-12-28, landed 2026-12-28). The Adviser Portal has a form for the first and the third, and lists the first for a batch by its code ([adviser-portal-fund-tax-statements.md](../adviser-portal/adviser-portal-fund-tax-statements.md) TS33 to TS38; accepted and landed 2027-01-01).
- `fund-update` (PublicId `88c655a2-9dd1-4655-9a86-0b0bd8e8470c`, scope `Tenant`) allows `manual` only, with `managedFundId` and `quarterEnd`: one managed fund at the end of a quarter. Granted to the demo tenant by the same rule ([fund-update.md](fund-update.md) R31, R32, §9.1; accepted 2026-12-29, landed 2026-12-29).
- `limit-breach-report` (PublicId `8b8fc6ad-83fc-4dd0-a8b5-09843d9045db`, scope `Tenant`) allows `manual` only, with `managedFundId` and `quarterEnd`: the limit breaches of one managed fund in a quarter. Granted to the demo tenant by the same rule ([fund-limits.md](fund-limits.md) R26, R27, §9.1; accepted 2026-12-29, landed 2026-12-29).

No separate lookup table in this phase.

### 6.2 Parameters JSON limit

`parameters` is JSON, but not unbounded.

- API rejects a body whose `parameters` object exceeds 8 KB (400).
- Generator binds only its known fields. Unknown fields are rejected (400).
- String fields inside parameters have their own max lengths (dates, ids). A hacked oversized payload never reaches storage or the generator’s happy path.
- Stored `ParametersJson` is the bound snapshot, not the raw request body.

### 6.3 Result file storage

PDF bytes are not stored in SQL. The file name is stored in the database as part of the relative key.

- Aspire mounts one volume into both `worker` and `webapi`. Not a separate storage container.
- Development: Aspire bind-mounts a host folder into both processes at the same container path (for example `/data/reports`).
- The worker writes the PDF; `webapi` reads it for download. Both see the same files.
- File name / relative key: `{tenantPublicId}/{executionPublicId}.pdf`
- `ReportExecutions.ResultStorageKey` stores that relative key (directory + file name). Absolute paths stay out of the database.
- Download resolves configured root + `ResultStorageKey`.
- Failed runs leave no file and no key. Only Succeeded executions are downloadable.
- No automatic purge in this phase.
- A later environment may use a named Docker volume or object storage; the relative key does not change.
- The report store holds reports only. Copies of identity documents are in a store of their own, behind another port and under another root ([due-diligence-evidence.md](due-diligence-evidence.md) §7.1; accepted 2026-12-13, landed 2026-12-14).

Hangfire tables: created by Hangfire in schema `Hangfire` (documented exception to script-only schema).

Update [database-design.md](../database-design.md) when accepted.

---

## 7. Application use cases

Shared pipeline then report-specific strategy.

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Query | GetReports | granted active reports (filterable by scope) | Policy by scope or both; tenant grant. SystemAdmin cannot call this |
| Query | GetReportCatalog | every catalog row, including inactive | `tenants.manage`. Ordered by code. No `granted`. Other roles → 403 |
| Query | GetTenantReports | active catalog rows for that tenant, each item `granted` | `tenants.manage`. Ordered by code. Omits inactive catalog rows. Includes active rows with no grant. Unknown tenant → 404 |
| Command | GrantTenantReport / Revoke | — | SystemAdmin. `tenants.manage`. Does not change the catalog. Inactive catalog report → 404 and no row |
| Command | UpdateReportCatalog | — | SystemAdmin. `tenants.manage`. One `PUT /reports/{id}`. Applies the fields that are present. `isActive` false: cascade revoke of all TenantReports for that report + Hangfire cleanup; schedule `IsActive` unchanged. `isActive` true: no grant restore. Removing `"scheduled"` from `allowedTriggers`: disable every ReportSchedule for that report (IsActive false + Hangfire RemoveIfExists). Rows stay. No grant revoke from the trigger change. Adding `"scheduled"` does not re-enable schedules. Neither field → 400. Unknown trigger → 400. Unknown report → 404. Idempotent when the stored value already matches |
| Command | CreateReportSchedule | schedule id | Policy by report scope; grant; allows scheduled; report-specific params + scope |
| Command | UpdateReportSchedule | — | Same + ownership |
| Command | DisableReportSchedule | — | Same |
| Command | RequestReport | execution id | Policy by report scope; grant; allows manual; report-specific params + scope; enqueue |
| Query | GetReportExecutions | paged | Policy + caller scope |
| Query | DownloadReportResult | file | Succeeded + same scope rules |
| Internal | `ReportEventExecutions.QueueAsync` (named `EnqueueFromEvent` here before it was built) | the execution, or none | Called by the handler of a domain event. Grant; allows `event`; the automatic report of the Customer when the handler asks for it; the event key, once ([trade-confirmation.md](trade-confirmation.md) R6, R7; accepted 2026-12-09, landed 2026-12-09) |
| Command | RetryReportExecution | execution id | `reports.tenant.create`; a `Failed` execution with an event key ([trade-confirmation.md](trade-confirmation.md) R27; accepted 2026-12-09, landed 2026-12-09) |
| Command | RequestReportBatch / RetryReportBatch | batch id / — | `reports.tenant.create`; [report-batches.md](report-batches.md) R1, R4–R6, R13 (accepted 2026-12-08, landed 2026-12-09) |
| Query | GetReportBatches / GetReportBatch / GetReportBatchItems | paged / item / paged | `reports.tenant.read`; [report-batches.md](report-batches.md) R23–R25 |
| Query / Command | GetCustomerAutomaticReports / SetCustomerAutomaticReport | list / — | [report-batches.md](report-batches.md) R32 |

Generation is resolved by ReportId. Worker calls the same Application service.

### 7.1 Request shape, parameters, and generator registry

The frontend never names a class or method.

Manual request and schedule create both use:

```json
{
  "reportId": "uuid",
  "parameters": { }
}
```

`parameters` is a free-form JSON object. Its contents are defined by the report:

- Customer Transactions Report: `{ "customerId": "uuid", "from": "2026-01-01", "to": "2026-03-31", "includeClosedAccounts": false }`. A schedule may send `"period": "LastMonth"` in place of `from` and `to` ([report-schedule-period.md](report-schedule-period.md) R11)
- Adviser Balances Report: `{ "adviserId": "uuid", "includeClosedAccounts": false }` (Adviser may omit `adviserId`), or with `"date": "2026-03-11"` for the end of a past day on a manual request ([valuation-history.md](valuation-history.md) R16). The snapshot keeps `date` only when it was sent. A schedule may send `"period"` for the end of the last day of a schedule period ([report-schedule-period.md](report-schedule-period.md) R15)
- Bank Reconciliation Report: `{ "clientMoneyAccountId": "uuid", "reconciliationId": "uuid" }` (`reconciliationId` optional; [bank-reconciliation.md](bank-reconciliation.md) R22–R25)
- FIF Report: `{ "customerId": "uuid", "taxYear": 2026 }`, both required; `taxYear` a JSON whole number of a tax year that can be reported ([fif-report.md](fif-report.md) R6, R7). No `asOf`
- Tax Year Income Summary: `{ "customerId": "uuid", "taxYear": 2026 }`, with the checks of the FIF Report ([income-summary.md](income-summary.md) R18). No `asOf`
- Performance Report: `{ "customerId": "uuid", "from": "2026-01-01", "to": "2026-03-31" }`, `from` and `to` optional days; a period that cannot be read is refused at the request ([performance-report.md](performance-report.md) R9–R11). The snapshot keeps a date only when it was sent. No `asOf`. A schedule takes `{ "customerId": "uuid", "period": "LastQuarter" }` and no date ([report-schedule-period.md](report-schedule-period.md) R14)
- Customer Statement: `{ "customerId": "uuid", "from": "2026-04-01", "to": "2026-06-30" }`, all three required; a period that cannot be read is refused at the request. No `asOf`. A schedule takes `{ "customerId": "uuid", "period": "LastQuarter" }` and no date ([customer-statement.md](customer-statement.md) R4–R8, landed 2026-12-08)
- Trade Confirmation: no request and no schedule; both are a 404. Its handlers store `{ "customerId": "uuid", "orderId": "uuid", "fillId": "uuid", "document": "Confirmation" }`, or `"Cancellation"`. No `asOf` ([trade-confirmation.md](trade-confirmation.md) R1, R13; accepted 2026-12-09, landed 2026-12-09)
- Funds Under Management Report: `{ "from": "2026-04-01", "to": "2026-06-30" }`, both required, at most 366 days, up to the last final day; a request is refused while the Tenant is not valued through `to`. No `asOf`. A schedule takes `{ "period": "LastMonth" }` and no date ([funds-under-management-report.md](funds-under-management-report.md) R24–R26; accepted 2026-12-10, landed 2026-12-10)
- Fee Income Report: `{ "from": "2026-07-01", "to": "2026-09-30" }`, both required, at most 366 days, up to the last final day; a request is refused while the advisory fee of the Tenant is not accrued through `to`. No `asOf`. A schedule takes `{ "period": "LastMonth" }` and no date ([fee-income-report.md](fee-income-report.md) R24–R26; accepted 2026-12-10, landed 2026-12-10)
- Custodian Reconciliation Report: `{ "safekeepingAccountId": "uuid", "reconciliationId": "uuid" }` (`reconciliationId` optional, and on a request only: a schedule that sends it is a 400). A request for an account with no stored run is refused. No `asOf` ([custodian-reconciliation-report.md](custodian-reconciliation-report.md) R3–R7; accepted 2026-12-11, landed 2026-12-11)
- Due Diligence Register: `{ "to": "2027-06-30" }`, optional: the last day of the year its counts are for; without it, the day before the PDF is made. A day after the current UTC day is refused. No `asOf`. A schedule takes `{}` and no `to`, and has no schedule period ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R34, R35; accepted 2026-12-16, landed 2026-12-17)

Schedule create adds `cron` and `isActive` beside `parameters`, not inside it, and may add `everyCustomer`, a boolean: `true` makes it a schedule for every Customer, whose `parameters` are `{ "period": "LastQuarter" }` with no `customerId`, for a TenantAdmin only. An item of `GET /reports/schedules` and of `GET /reports` carries `everyCustomer` ([report-batches.md](report-batches.md) R4, R18–R20; accepted 2026-12-08, landed 2026-12-09).

`period` is a schedule period: `LastMonth`, `LastQuarter`, `LastHalfYear` or `LastYear`, the latest whole calendar period of UTC days that ended before the day the schedule runs. It is a parameter of a schedule only, for the reports above that take it; on a request it is a 400. When the recurring job fires, the report's schedule side turns it into the dates of the execution, whose snapshot has the shape of a request and no `period` ([report-schedule-period.md](report-schedule-period.md) R3–R10, R17; landed 2026-12-08).

**Registry.** At startup each concrete report registers two parts against the stable code of its catalog row. The request side runs on `webapi` and the generator runs on `worker`:

```text
Code → IReportRequests   (webapi)
  BindManualAsync(parameters, caller)       → parameter snapshot (+ asOf), a 400 on a parameter, a 404 out of scope
  IScheduledReportRequests, a report that can be scheduled:
    BindScheduleAsync(parameters, existing, caller) → parameter snapshot of a schedule on create or update
    EnsureScheduleInScopeAsync(schedule, caller)    → a 404 out of scope, before disable
    IsScheduleVisible(parameters, caller, …)        → whether the schedule list shows it
    PrepareScheduledRunAsync(parameters, tenantId)  → the run: the parameter snapshot of its execution (+ asOf), or none when the subject is gone (worker)
Code → IReportGenerator  (worker)
  GenerateAsync(execution)                  → the result
```

A report's code lives in its own folder under `src/Application/Reports` ([../architecture.md](../architecture.md) §9), and `AddReports` registers both parts. A report without `IScheduledReportRequests` cannot be scheduled, whatever its catalog row allows: a schedule request for it is a 404 and the recurring job queues nothing. A report that takes a batch has a third part, `IBatchReportRequests`, the batch side; a batch or a schedule for every Customer of a report without it is a 404 ([report-batches.md](report-batches.md) R4, §7; accepted 2026-12-08, landed 2026-12-09). A report made by an event has an **event side**, `IEventReportRequests`, and its handlers of domain events in the same folder; they run on `worker`, in the outbox job ([trade-confirmation.md](trade-confirmation.md) R5, §7; accepted 2026-12-09, landed 2026-12-09).

Shared pipeline:

1. Load catalog row by `reportId` (scope, allowed triggers).
2. Coarse policy, TenantReport grant, allowed-trigger checks.
3. Resolve the report's `IReportRequests` (a schedule: `IScheduledReportRequests`) from the registry. No entry is a 404.
4. Bind the parameters and check the caller's scope.
5. Persist `ReportSchedule` or `ReportExecution` with the parameter snapshot (JSON).
6. A manual request enqueues Hangfire `ReportJob.Execute(executionId)`. Schedule create and update call `AddOrUpdate` with recurring job id = the schedule PublicId, including when `isActive` is false. Disable sets `IsActive` false and calls `RemoveIfExists`. Revoking a tenant grant calls `RemoveIfExists` for that tenant’s schedules of that report and leaves the rows. When the recurring job fires, it inserts a `ReportExecution` with `TriggerKind` Scheduled and enqueues the same `ReportJob.Execute(executionId)` path. The execution stores the parameter snapshot that the report's schedule side gives the job: the schedule's parameters as they are, or, for a schedule with a schedule period, the dates of that run ([report-schedule-period.md](report-schedule-period.md) R2, R17; landed 2026-12-08). For a schedule for every Customer it inserts a report batch with the dates of that run and queues the batch job, which inserts the executions ([report-batches.md](report-batches.md) R21; accepted 2026-12-08, landed 2026-12-09).

The Hangfire job loads the execution, resolves the report's generator by its code, and calls it with the stored parameters. When the generator ends with a refusal, a validation failure, the execution's `ErrorMessage` is the messages of that refusal ([report-schedule-period.md](report-schedule-period.md) R24; landed 2026-12-08). Adding a report means a folder with its request side and its generator, their registration in `AddReports`, and a catalog row. The shared endpoint and the Hangfire entry point do not change.

First phase may hard-code the two parameter forms in the Adviser Portal. A parameter schema on the catalog (for dynamic forms) is out of this slice.

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/reports/catalog` | `tenants.manage` | 200 every catalog row, including inactive, ordered by code. No `granted` | 401 / 403 |
| GET | `/tenants/{tenantId}/reports` | `tenants.manage` | 200 active catalog rows for that tenant, each item includes `granted`. Inactive catalog rows are omitted | 401 / 403 / 404 |
| POST | `/tenants/{tenantId}/reports` | `tenants.manage` | 201 `{ "id" }` the first time, 204 when the grant already exists. Inactive catalog report → 404 and no row | 401 / 403 / 404 |
| DELETE | `/tenants/{tenantId}/reports/{reportId}` | `tenants.manage` | 204 when removed or already absent. Schedule and execution rows stay | 401 / 403 / 404 |
| GET | `/reports` | `reports.customer.read` or `reports.book.read` (filter by scope) | 200 list (granted + active only) | 401 / 403 |
| PUT | `/reports/{id}` | `tenants.manage` | 204. Body may include `isActive` and/or `allowedTriggers`. Neither field → 400. Unknown trigger value → 400. `isActive` false cascades revoke of every TenantReports row for that report (Hangfire cleaned; schedule and execution rows stay; schedule `IsActive` unchanged). `isActive` true restores no grants. `allowedTriggers` removing `"scheduled"` disables every schedule for that report (IsActive false + Hangfire RemoveIfExists; rows stay; no grant revoke). Adding `"scheduled"` does not re-enable schedules. Unknown report → 404 | 400 / 401 / 403 / 404 |
| POST | `/reports/schedules` | by report scope (`*.create`) | 201 `{ "id" }` | 400 / 403 / 404 |
| GET | `/reports/schedules` | by scope (`*.read`) | 200 list. Optional `customerId`: R18 | 400 / 401 / 403 |
| PUT | `/reports/schedules/{id}` | by report scope | 204 | 400 / 403 / 404 / 409 |
| POST | `/reports/schedules/{id}/disable` | by report scope | 204 | 403 / 404 |
| POST | `/reports/request` | by report scope (`*.create`) | 202 `{ "id" }` | 400 / 403 / 404 |
| GET | `/reports/executions` | by scope of the listed reports | 200 paged list. Optional `customerId`: R18. Optional `triggerKind`; without it no execution made by an event (R21) | 400 / 401 / 403 |
| GET | `/reports/executions/{id}` | by that execution’s report scope | 200 | 403 / 404 |
| GET | `/reports/executions/{id}/download` | by that execution’s report scope | 200 file | 403 / 404 / 409 |
| POST | `/reports/batches` | `reports.tenant.create` | 202 `{ "id" }` of the batch ([report-batches.md](report-batches.md) R5, R6; accepted 2026-12-08, landed 2026-12-09) | 400 / 401 / 403 / 404 |
| GET | `/reports/batches`, `/reports/batches/{id}`, `/reports/batches/{id}/items` | `reports.tenant.read` | 200 ([report-batches.md](report-batches.md) R23–R25) | 400 / 401 / 403 / 404 |
| POST | `/reports/batches/{id}/retry` | `reports.tenant.create` | 202 ([report-batches.md](report-batches.md) R13) | 400 / 401 / 403 / 404 |
| POST | `/reports/executions/{id}/retry` | `reports.tenant.create` | 202 `{ "id" }` of a new execution, for a `Failed` execution made by an event ([trade-confirmation.md](trade-confirmation.md) R27; accepted 2026-12-09, landed 2026-12-09) | 400 / 401 / 403 / 404 |

Customer calling a Book-scoped route or a create route → 403.  
SystemAdmin has none of the four `reports.*` policies and cannot call `GET /reports`, request, schedule, or download.

`GET /reports/catalog` (`tenants.manage`) returns every platform catalog row, ordered by `code`, including inactive rows. Items have no `granted` field. Other roles → 403. This is the Back Office `/reports` list. It is not `GET /reports`.

`GET /tenants/{tenantId}/reports` (`tenants.manage`) returns every **active** platform catalog row for that tenant, ordered by `code`. A platform-inactive row is omitted. An active row is included when no `TenantReports` grant exists. Unknown tenant PublicId → 404. Other roles → 403. The list does not include another tenant’s grants. Creating a tenant does not insert `TenantReports` rows, so a new tenant returns the active catalog with every `granted` false. Granting a platform-inactive report is 404 and inserts no row.

| Field | Notes |
| --- | --- |
| `id` | Report PublicId |
| `code` | Stable catalog code |
| `name` | |
| `function` | |
| `scope` | `Customer`, `Book` or `Tenant` |
| `allowedTriggers` | Same JSON array shape as the catalog |
| `isActive` | Catalog `Reports.IsActive`. Not the grant. On this list it is true, because inactive rows are omitted |
| `granted` | `true` when a `TenantReports` row exists for this tenant and report; otherwise `false`. Absent on `GET /reports/catalog` |

Back Office tenant configuration calls the tenant list and hides any row with `isActive` false. Grant and revoke stay `POST` and `DELETE`. Catalog `IsActive` and `AllowedTriggers` are written with `PUT /reports/{id}` (`tenants.manage`). The platform page lists `GET /reports/catalog`. Disabling the catalog cascades a revoke of every tenant grant for that report. Scalar can call the same verbs.

### 8.1 Bodies

Shared shape. Report-specific fields live under `parameters`.

Customer Transactions (schedule or request):

```json
{
  "reportId": "uuid-of-customer-transactions",
  "parameters": {
    "customerId": "uuid",
    "from": "2026-01-01",
    "to": "2026-03-31",
    "includeClosedAccounts": false
  },
  "cron": "0 9 1 * *",
  "isActive": true
}
```

Adviser Balances (manual request):

```json
{
  "reportId": "uuid-of-adviser-balances",
  "parameters": {
    "adviserId": "uuid",
    "includeClosedAccounts": false
  }
}
```

A schedule of the same report with a schedule period sends `"period": "LastMonth"` in place of `from` and `to`, with a cron that fits it, for example `0 9 3 * *` ([report-schedule-period.md](report-schedule-period.md) §8.1).

Manual request omits `cron` / `isActive`. A schedule create or update requires both, beside `parameters`. `cron` is a 5-field expression, at most 100 characters. `isActive` is a boolean. PUT also sends `rowVersion` from the list item; a missing token is 400 and a stale token is 409. Disable sends no body.

`GET /reports/schedules` returns an array. Optional `scope` is `Customer`, `Book` or `Tenant`, same rule as `GET /reports` (R4). Each item is:

```json
{
  "id": "uuid",
  "reportId": "uuid",
  "reportName": "Customer Transactions Report",
  "parameters": { },
  "cron": "0 9 1 * *",
  "isActive": true,
  "rowVersion": "base64"
}
```

`parameters` is the stored snapshot object; it has `period` when the schedule names a schedule period ([report-schedule-period.md](report-schedule-period.md) R10). `reportName` is the `Name` of the report as stored at the read, whether or not the report is still active or granted to the tenant ([names-not-ids](../fixes/names-not-ids.md) S3); the same holds for `reportName` on an execution. Active and disabled schedules are both listed. There is no DELETE. Optional `customerId` keeps the schedules whose `parameters.customerId` is that Customer, inside what the caller can see; an id the caller cannot see gives an empty list, and a value that is not a GUID is 400 (R18).

`GET /reports/executions` returns `{ items, page, pageSize, totalCount }`. `page` defaults to 1. `pageSize` defaults to 20 and the maximum is 100. A `page` or `pageSize` outside 1..100 is 400. Optional `scope` is `Customer`, `Book` or `Tenant`, the same rule as `GET /reports` (R4). Optional `reportId` filters to one report after the caller scope filter; `totalCount` counts the filtered set. Optional `customerId` keeps the executions whose snapshot `customerId` is that Customer, after the caller scope filter and before paging; an id the caller cannot see gives an empty list, and a value that is not a GUID is 400 (R18). Optional `triggerKind` is one or more of `Manual`, `Scheduled` and `Event`, comma-separated; any other value is 400 `errors.TriggerKind`. Without it the list is the executions whose trigger kind is `Manual` or `Scheduled`, so one made by an event is left off ([trade-confirmation.md](trade-confirmation.md) R26; accepted 2026-12-09, landed 2026-12-09). Sort is `created` descending, then id descending. A page past the end returns an empty `items` array and the same `totalCount`. Revoking a grant leaves the execution rows on this list.

Each item is:

```json
{
  "id": "uuid",
  "reportId": "uuid",
  "reportName": "Customer Transactions Report",
  "status": "Queued",
  "triggerKind": "Manual",
  "created": "2026-10-16T08:30:00Z",
  "parameters": { },
  "asOf": "2026-10-16T08:30:00Z"
}
```

`parameters` is the stored snapshot. `asOf` is included only when the execution has one. The list carries no file bytes, storage key, or error text. TenantAdmin sees the tenant. An Adviser sees Customer-scoped executions for assigned customers, and Book-scoped executions whose snapshot `adviserId` is that Adviser. A Customer sees Customer-scoped executions whose snapshot `customerId` is that Customer. A snapshot that is not a JSON object is left off the list. Another tenant's rows are left off the list.

`GET /reports/executions/{id}` returns one item of the same shape, with the same visibility. The portals poll it after a request. A caller whose role lacks the read policy of the execution's report scope gets 403. An unknown id, another tenant's execution, a snapshot that is not a JSON object, or an execution outside the caller's visibility gets 404.

Adviser may omit `adviserId` (defaults to self). TenantAdmin and SystemAdmin must supply `adviserId` or the generator returns 400. `asOf` is never accepted from the client; the server writes it when the job is created. Unknown or missing required parameters → 400 from that report’s `ValidateAndBind`.

### 8.2 Errors

Unknown report, not granted, or trigger not allowed → 404.  
Out-of-scope Customer or Adviser → 404.  
Wrong role for the policy → 403.

---

## 9. First-phase report contracts

### 9.1 Customer Transactions Report

Scope: `Customer`.

Parameters:

| Field | Required | Notes |
| --- | --- | --- |
| `customerId` | yes | PublicId |
| `from` | yes | Date. No “all history” option. No max span in this phase |
| `to` | yes | Date |
| `period` | a schedule only | In place of `from` and `to`: a schedule period ([report-schedule-period.md](report-schedule-period.md) R11). On a request → 400 `period` |
| `includeClosedAccounts` | no | Default `false`. When false, transactions on Closed accounts are omitted |

Rules:

- Filter on `bookedAt`: a Transaction is listed when the UTC date of its `bookedAt` is on or after `from` and on or before `to`, so `to` is the last day of the report and `from` equal to `to` is one day (`from` and `to` are UTC days, [utc-instants](../fixes/utc-instants.md); [report-schedule-period.md](report-schedule-period.md) R12, landed 2026-12-08).
- Include all transaction types in range. A `Fee` Transaction of the advisory fee run prints like any type: its Fee column is the `Fee` leg ([advisory-fee-collection.md](advisory-fee-collection.md) R32).
- Reversals are marked (type or flag) and listed immediately after their original transaction.
- One row per leg account of the Customer: a transaction appears in each of the Customer's accounts it books into, with that account's cash and security legs. The closed-account filter and the reversal-after-original ordering apply per account row (leg-accounts R20).
- Columns: bookedAt, account, custody, type, cash amount, fee, tax, instrument, quantity, memo.
- Cash amount is the sum of that account's cash legs, so an interest row and a `Dividend` row show the net, on both custody modes: a hand-entered dividend and a hand `Interest` with tax on an External account read the same ([external-income.md](external-income.md) R27). Fee is the sum of the row's `Fee` legs and Tax the sum of its `Tax` legs, each empty when there is none (trade-fees R22, interest-run R38). A reinvested dividend also shows its quantity (dividends R53).
- Custody shows "Held on platform" or "Held elsewhere". When any row is on an External account, the note "Held elsewhere: recorded by your adviser from outside statements. The platform has not checked these figures." stands under the table (custody-mode-grouping R10–R16).
- An `Adjustment` row shows the type cell `Adjustment (<reason label>)` (labels: Entry error, Corporate action, Reconciliation, Other) and its memo; a Reversal shows `Reversal` (adjustments R23).
- Empty range still produces a PDF that states there are no rows.
- Closed-account filter uses the account’s status at generation time.

### 9.2 Adviser Balances Report

Scope: `Book`.

Parameters:

| Field | Required | Notes |
| --- | --- | --- |
| `adviserId` | Adviser: no (defaults to self). TenantAdmin / SystemAdmin: yes | Omit → 400 for non-Adviser |
| `includeClosedAccounts` | no | Default `false`. `true` with `date` → 400 `includeClosedAccounts` |
| `date` | no | `yyyy-MM-dd`, up to the last final day (today minus two days, UTC). Manual requests only: refused on a schedule (400 `date`). Not set: the report of now ([valuation-history.md](valuation-history.md) R16–R20) |
| `period` | no | A schedule only: a schedule period, reported as the end of its last day. With `includeClosedAccounts` `true` → 400 `includeClosedAccounts`. On a request → 400 `period` ([report-schedule-period.md](report-schedule-period.md) R15) |

Rules:

- Point-in-time. Server sets `asOf` (UTC datetime) when the execution/job is created. Client cannot send it.
- One line per cash balance and one line per holding. Not a single blended “balance”.
- Cash line: customer, account, account type, currency, cash balance (sum of posted cash legs). Omit the account if cash balance is 0.
- Holding line: customer, account, instrument, quantity, cost, market value. Market value uses the current `IMarketData` price; missing price → 0. Omit holdings with quantity ≤ 0.
- Closed accounts excluded unless `includeClosedAccounts` is true.
- No FX fold.
- Sort: customer, then account, then cash line (if any) then holding lines.
- Every cash and holding line has a "Custody" column (enum name) after "Type"; the line order does not depend on it. The PDF ends with subtotals: one block per custody mode present (`Custodial`, then `External`), then an "All accounts" block with the per-currency totals (cash total and market-value total) (custody-mode-grouping R10–R16).
- Header includes report name, tenant, Adviser, `asOf`, and `includeClosedAccounts`.
- With `date`, the rules above give way to [valuation-history.md](valuation-history.md) R17–R19: every account of the Adviser's Customers, Custodial accounts from the stored valuation of that day and External accounts from the valuation read; the price and its date and a status on each holding line, no cost column; a holding that could not be valued is listed and left out of the subtotals; the header says "Balances at the end of <date> (UTC)" and whether the report is incomplete.

### 9.2a Bank Reconciliation Report

Scope: `Tenant`. Parameters `{ clientMoneyAccountId, reconciliationId? }`. It renders a stored bank reconciliation. Field rules: [bank-reconciliation.md](bank-reconciliation.md) R22–R25.

### 9.2b FIF Report

Scope: `Customer`, manual only. Parameters `{ customerId, taxYear }`. It prints the tax year read of one Customer for one tax year that has ended, in New Zealand time, A4 landscape, with a footer on every page. An `Overseas` Customer is refused (400). Field rules, sections and words: [fif-report.md](fif-report.md) §4.

### 9.2c Tax Year Income Summary

Scope: `Customer`, manual only. Parameters `{ customerId, taxYear }`. It prints the `interest` and `income` fields of the tax year read of one Customer for one tax year that has ended: the dividends in four groups by the FIF treatment of the Instrument, the interest per Account, the tax taken and the imputation credits, every payment and every rate used, in New Zealand time, A4 landscape, with a footer on every page. An `Overseas` Customer is not refused. Field rules, sections and words: [income-summary.md](income-summary.md) §4.

### 9.2d Performance Report

Scope: `Customer`, manual and scheduled. Parameters `{ customerId, from?, to? }`; a schedule sends `{ customerId, period }` ([report-schedule-period.md](report-schedule-period.md) R13, R14; landed 2026-12-08). It prints the performance of one Customer over a period of days as read once ([customer-performance.md](customer-performance.md)): the time-weighted and the money-weighted return of the Custodial accounts together, after and before the advisory fee, the amounts, the return of each month, the return of each account, every external flow, the fees, every exchange rate used and every day, with three charts on its first page, A4 landscape, with a footer on every page. A return that has no figure is printed as not available with its reason, and the execution still succeeds. Field rules, sections, words and the measures of the charts: [performance-report.md](performance-report.md) §4.

### 9.2e Customer Statement

Accepted and landed 2026-12-08. Scope: `Customer`, manual and scheduled. Parameters `{ customerId, from, to }`, all required; a schedule sends `{ customerId, period }`. It prints what the firm held for one Customer on the platform at the end of a period and everything that happened in it: the performance of the Customer as read once, in six lines that add up, with the return in one line; the stored valuation of each Custodial account on the last day, with price, value, cost and unrealised gain; one line per cash leg between an opening and a closing balance and one per security leg, each with where it came from or went; the income with the tax taken; and each fee with what it was worked out on and a total. The generator forms no figure, and an execution whose figures do not add up is `Failed`. An External account is named and is in no figure. A4 landscape, with the firm details of the Tenant in the header and a footer on every page. A statement whose last day is incomplete is made and says so. Field rules, sections and words: [customer-statement.md](customer-statement.md) §4.

### 9.2f Trade Confirmation

Accepted 2026-12-09, landed 2026-12-09. Scope: `Customer`, made by an event only: no request, no schedule, no batch. One execution per fill of an order, made when the fill is posted, for a Customer the report is turned on for as an automatic report; its snapshot is `{ customerId, orderId, fillId, document }`. `document` `Confirmation` prints the trade as the broker reported it and the ledger booked it: the Instrument, the quantity, the price, the trade date and the settlement date, the broker reference, the gross amount, the brokerage and the net amount, each a leg of the fill's Transaction or a field of the fill; the generator forms no figure and checks that the three amounts add up. `document` `Cancellation` is the notice made when a fill that has a confirmation is broken: the trade as it was confirmed, the day the broker cancelled it and what happened to its entries. A4 portrait, one page, with the firm details of the Tenant in the header and a footer. The documents are found from the fill and its Transaction (`documents`), not in the lists of executions. Field rules, sections and words: [trade-confirmation.md](trade-confirmation.md) §4.

### 9.2g Funds Under Management Report

Accepted 2026-12-10, landed 2026-12-10. Scope: `Tenant`, manual and scheduled, a TenantAdmin only. Parameters `{ from, to }`, both required, at most 366 days; a schedule sends `{ period }`. It prints the movement of funds under management of the whole Tenant as read once (`GET /net-worth/funds-under-management/movement`): six lines that add up, from the funds under management at the start to those at the end, with what was paid in and paid out, the investment result and the advisory fees; the same per currency, with what was exchanged from or into each, and per Adviser, by the Adviser each Customer is assigned to when it is made; the number of Customers and accounts at each end; the ten largest payments in and out; the exchange rates at each end; and every day, with one chart on its first page. The generator forms no figure, and an execution whose figures do not add up is `Failed`. A total of a start or an end that is not complete is printed with its mark and no investment result is given; the report is then `Incomplete` and its execution still succeeds. An External account is in no figure. A4 landscape, with "Tenant: {name}" in the header and a footer on every page. Field rules, sections and words: [funds-under-management-report.md](funds-under-management-report.md) §4.

### 9.2h Fee Income Report

Accepted 2026-12-10, landed 2026-12-10. Scope: `Tenant`, manual and scheduled, a TenantAdmin only. Parameters `{ from, to }`, both required, at most 366 days; a schedule sends `{ period }`. It prints the fee income of the whole Tenant as read once (`GET /fees/income`): what was taken from Customers' cash in the period, the advisory fees collected and the brokerage charged; the advisory fee the days of the period accrued, what was billed, collected and waived on a day of the period, and the unpaid fee at the start and at the end; the same per currency, where the unpaid fee at the start, plus what was billed, less what was collected and waived, is the unpaid fee at the end; the advisory fee charges by the month they are for, as they are when the report is made; a row per Adviser, by the Adviser each Customer is assigned to when it is made, and a row per Customer; and the fees taken from the first day through the last day of the period. It does not say how much of them is still in the trust account. The generator forms no figure, and an execution whose figures do not add up is `Failed`. An account that is not accrued through the last day makes the report `Incomplete`, and its execution still succeeds. An External account is in no figure, and every amount is before GST. A4 landscape, with "Tenant: {name}" in the header and a footer on every page; no chart. Field rules, sections and words: [fee-income-report.md](fee-income-report.md) §4.

### 9.2i Custodian Reconciliation Report

Accepted 2026-12-11, landed 2026-12-11. Scope: `Tenant`, manual and scheduled, a TenantAdmin only. Parameters `{ safekeepingAccountId, reconciliationId? }`; a schedule sends `{ safekeepingAccountId }` and no run. It renders one stored custodian reconciliation ([in-kind-transfers.md](in-kind-transfers.md) §4.11): the named run, or the newest run of the account when the PDF is made. It never starts a run, so a schedule after the daily job of 17:10 UTC prints the run of that day, and a report whose run is not of the day it is generated on says so. It prints the run item of `GET /custodian-reconciliations/{id}`: the header, the counts, the information of the run and every line under "Breaks", "Timing differences" and "Agreed". The generator forms no figure, and an execution succeeds whatever the status of the run. An account with no run is refused at the request and is a `Refused` failure at the job. A4 landscape, with "Tenant: {name}" in the header and a footer on every page; no chart. Field rules, sections and words: [custodian-reconciliation-report.md](custodian-reconciliation-report.md) §4.

### 9.2j Due Diligence Register

Accepted 2026-12-16, landed 2026-12-17. Scope: `Tenant`, manual and scheduled, a TenantAdmin only. Since the compliance role it is asked for and read with `due-diligence.register`, by a holder of the compliance permissions, in the place of `reports.tenant.*` ([compliance-role.md](compliance-role.md) R13; accepted 2026-12-17, landed 2026-12-17). Parameters `{ to? }`; a schedule sends `{}`. It prints the register of the firm as one reader gives it when the PDF is made: counts of the Customers of now by the state of the due diligence record, by level and band, due and overdue for review, restricted, with a hit to decide, with an open alert, and with a business relationship that has ended; counts of the Customers of a year that ends on `to`, each beside the question of the annual report that it helps with, under the sentence that the answers are the firm's; and one line for every Customer of the Tenant, a Disabled one and one who has left too. The generator forms no figure, and an execution succeeds whatever the register holds. It prints no particular but a name and a country, no note, no reason and nothing of a suspicion record. A4 landscape, with "Tenant: {name}" in the header and a footer on every page; no chart. Its PDF names every Customer with a rating and is kept as every execution is. Field rules, sections and words: [due-diligence-file-and-register.md](due-diligence-file-and-register.md) §4.6, §4.7.

### 9.2k Advice Document

Accepted and landed 2026-12-23. Scope: `Customer`, made by an event only: no request, no schedule, no batch, and no choice per Customer. One execution per advice record, made when the give of the record is delivered to the `worker`, in a Tenant that has the grant; its snapshot is `{ customerId, adviceRecordId }` and its event key `{adviceRecordId}:Document`. It prints the record as it was given, in seven parts: what the advice covers, each recommendation with the portfolio as it was and its texts, the other advice, what the advice rests on (the fact find version, the risk profile, the net worth), the advisory and the trade fee schedules of the given day, every section of the firm's disclosure statement that has a text with the adviser statement, as of the given day, and four statements about the document. The generator forms no figure. The file is made once and never changed; a record that is withdrawn keeps its file, and a withdrawn record gets no new one. On the report routes it takes `advice.read` (R6); a Customer downloads it on `GET /users/me/advice-records/{adviceRecordId}/document`. `POST /users/customers/{customerId}/advice-records/{adviceRecordId}/document` makes the document of a given record that has none. Rules: [advice-document.md](advice-document.md) R1 to R42.

### 9.3 PDF

- Format: PDF only.
- Built in code inside the report’s `IReportGenerator` (QuestPDF or equivalent).
- No Markdown-to-PDF path. No external template files in this phase.
- Header on both reports: report name, tenant, generation time, and the parameters that define the run (customer or adviser, date range or `asOf`, include-closed flag).
- Amounts formatted with the currency’s `DecimalPlaces`.
- Fonts: the text of every report PDF is Lato, the face QuestPDF carries, and behind it Noto Sans SC Regular and Bold (the subset fonts of Noto CJK, SIL Open Font License 1.1), embedded in the Application assembly from `src/Application/Reports/Fonts` and registered once by `ReportFonts`. So a name or a memo in Chinese or Japanese characters prints, as rich-demo-seed R11 seeds one. A character that neither font has — Korean Hangul, an emoji, the bullet a list from Word brings along — prints as a small box with a question mark, and the text around it is whole (decided 2026-12-24). QuestPDF would refuse such a text by default; `ReportFonts` turns that off, because one character in a name or a pasted reason must not stop a report. No read or write refuses a text for its characters, and nobody is told of a box. The text of a chart stays Lato (performance-report R31).
- Charts: a report that draws a chart draws it with one builder, `ReportChart` (`src/Application/Reports/Charts`), as SVG placed by the generator, by the rules of [../adviser-portal/adviser-portal-chart-look.md](../adviser-portal/adviser-portal-chart-look.md) ("Charts in a report PDF"). The Performance Report is the first that does; the builder, the tick rules and the measures of a chart on a page are [performance-report.md](performance-report.md) R29–R36. A later report that draws a chart uses those measures. The second is the Funds Under Management Report ([funds-under-management-report.md](funds-under-management-report.md) R35; accepted 2026-12-10, landed 2026-12-10).

---

## 10. UI

Adviser Portal only in this phase.

The page contract is [../adviser-portal/adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md), with the three views of [../adviser-portal/adviser-portal-page-structure.md](../adviser-portal/adviser-portal-page-structure.md) (PS19–PS26). The same three views are shown in both places: **Reports**, **Schedules** and **History**.

**Customer page**

- The three views are three sections of the Reports tab of the customer page (`/customers/:id/reports`).
- Reports: a list of the Customer-scoped granted active reports, each with "Run". "Run" shows the hard-coded parameter form of that report.
- Schedules and History each read with `customerId`, the page's Customer (R18): the schedules and the executions of that Customer. A report filter adds `reportId` on History.
- Implicit customerId = the page’s Customer.
- Three hard-coded forms: Customer Transactions (from, to, include closed); the tax year form (a tax year; [fif-report.md](fif-report.md) R27), which serves the FIF Report and the Tax Year Income Summary ([income-summary.md](income-summary.md) R34); and the period form of the Performance Report (a named period or two dates; [performance-report.md](performance-report.md) R37). A fourth, the statement form of the Customer Statement: a named calendar period, "Last quarter" selected, or two dates, always sent as `from` and `to` ([customer-statement.md](customer-statement.md) R33, landed 2026-12-08).
- "New schedule" offers only the reports whose `allowedTriggers` includes `"scheduled"`.
- A report whose `allowedTriggers` has neither `"manual"` nor `"scheduled"` is in none of these lists: it is made by an event and found where its subject is shown ([trade-confirmation.md](trade-confirmation.md) R32; accepted 2026-12-09, landed 2026-12-09). The advice document is found on its advice record ([advice-document.md](advice-document.md) R35 to R37; accepted and landed 2026-12-23).

**Reports page (`/reports`)**

- The three views are three page tabs, each a route: `/reports`, `/reports/schedules`, `/reports/history`.
- Reports tab: a list of the Book-scoped granted active reports and, for a TenantAdmin, the Tenant-scoped ones, each with what it is for and "Run". "Run" shows the hard-coded parameter form of that report. For the Funds Under Management Report it is a named calendar period, "Last month" selected, or two dates, always sent as `from` and `to`, and its schedule form is the period form with no Customer and no Adviser ([funds-under-management-report.md](funds-under-management-report.md) R42, R43; accepted 2026-12-10, landed 2026-12-10). The Fee Income Report has the same form and the same schedule form ([fee-income-report.md](fee-income-report.md) R41, R42; accepted 2026-12-10, landed 2026-12-10). The Custodian Reconciliation Report asks for the safekeeping account and, as a choice, one of its last runs; its schedule form asks for the account only ([custodian-reconciliation-report.md](custodian-reconciliation-report.md) R16, R17; accepted 2026-12-11, landed 2026-12-11). The Due Diligence Register asks for the last day of the year to count, with the latest 30 June offered; its schedule form has no parameter and a yearly frequency of its own ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R49, R50; accepted 2026-12-16, landed 2026-12-17).
- Schedules: one table over both scopes. History: one scope at a time, by a filter, with an optional `reportId`.
- Adviser: adviserId defaults to self (hidden).
- TenantAdmin: Adviser picker.
- "New schedule" offers only the reports whose `allowedTriggers` includes `"scheduled"`.

Catalog `IsActive` and `AllowedTriggers` are managed by SystemAdmin on the Back Office `/reports` page via `GET /reports/catalog` and `PUT /reports/{id}` (`tenants.manage`). Setting `IsActive` to false cascades a revoke of every `TenantReports` row for that report (Hangfire recurring jobs removed; `ReportSchedule` and `ReportExecution` rows stay; schedule `IsActive` is unchanged). Setting it back to true does not restore any grants. The report then reappears on each tenant configuration page as not granted. Tenant grants remain `/tenants/{id}/config`, which lists active catalog rows only and calls the existing grant and revoke verbs. A platform-inactive report is not shown there. Scalar can call the same verbs.

---

## 11. Tests

The tests are the executable form of §4. Where they live:

| Project | Where |
| --- | --- |
| Domain.UnitTests | `Entities/ReportExecutionTests.cs`, `Entities/ReportScheduleTests.cs` |
| Application.UnitTests | Folder `Reports/` |
| Application.FunctionalTests | Folder `Reports/` |
| Infrastructure.IntegrationTests | Folder `Reports/`; `AppliedSchema/ReportsSchemaTests.cs`, `TestSeedReportsTests.cs`; `Data/ReportJobTenantScopeTests.cs` |

---

## 12. Locked in this spec

No new ADR beyond [0017](../adr/0017-background-worker.md).

| Item | Lock |
| --- | --- |
| Catalog | Platform table. PublicId + stable Code. IsActive and AllowedTriggers writable by SystemAdmin (`PUT /reports/{id}`, `tenants.manage`). IsActive false cascades revoke of all TenantReports (Hangfire cleaned; schedule/execution rows stay). Re-enable restores no grants. Removing `"scheduled"` from AllowedTriggers disables every schedule for that report (rows stay; no grant revoke). Adding it does not re-enable. Scope and AllowedTriggers are nvarchar columns |
| Grant | TenantReports row required **and** Report.IsActive to run. Tenant list is the active catalog with `granted`. Inactive rows are omitted. Granting an inactive catalog report is 404. No auto-grant for new tenants |
| Catalog list | `GET /reports/catalog` (`tenants.manage`) returns every catalog row, including inactive. No `granted`. Not `GET /reports` |
| Schedule / request | Must name ReportId; parameters are a free-form JSON object per report |
| Generator | Registry by catalog code: `IReportRequests` (bind and scope, webapi) and `IReportGenerator` (worker) per report (§7.1). Hangfire entry point is fixed (`Execute(executionId)`) |
| Policies | `reports.customer.read/create`, `reports.book.read/create`, `reports.tenant.read/create` |
| Roles | Customer: `reports.customer.read` and `reports.customer.create` (request for self only, R5). TenantAdmin: all six. Adviser: the Customer and Book four. SystemAdmin: none; catalog list, grant, and revoke use `tenants.manage` |
| First reports | Customer Transactions Report + Adviser Balances Report. Later: Bank Reconciliation Report ([bank-reconciliation.md](bank-reconciliation.md)), FIF Report ([fif-report.md](fif-report.md)), Tax Year Income Summary ([income-summary.md](income-summary.md)), Performance Report ([performance-report.md](performance-report.md)), Customer Statement ([customer-statement.md](customer-statement.md), landed 2026-12-08), Trade Confirmation ([trade-confirmation.md](trade-confirmation.md), accepted 2026-12-09, landed 2026-12-09), Funds Under Management Report ([funds-under-management-report.md](funds-under-management-report.md), accepted 2026-12-10, landed 2026-12-10), Fee Income Report ([fee-income-report.md](fee-income-report.md), accepted 2026-12-10, landed 2026-12-10), Custodian Reconciliation Report ([custodian-reconciliation-report.md](custodian-reconciliation-report.md), accepted 2026-12-11, landed 2026-12-11), Due Diligence Register ([due-diligence-file-and-register.md](due-diligence-file-and-register.md), accepted 2026-12-16, landed 2026-12-17) |
| PDF | QuestPDF. No MD→PDF. No template files. A chart is SVG from the one builder `ReportChart` |
| Result storage | Aspire-mounted volume shared by worker and webapi. `ResultStorageKey` stores relative key including file name: `{tenantPublicId}/{executionPublicId}.pdf` |
| Parameters | JSON, max 8 KB, known fields only |
| asOf | Server-set on Adviser Balances when the execution is created. Not a client parameter |
| Schedules | Multiple active schedules allowed. Disable only (no hard delete). Recurring job id = Schedule.PublicId A schedule is for one Customer, or, with `everyCustomer`, for every Customer the report is turned on for ([report-batches.md](report-batches.md)) |
| Errors | Bad parameters 400. Unknown report / not granted / out of scope 404. Policy fail 403 |
| Triggers in phase | Manual + scheduled for the first three and, by [report-schedule-period.md](report-schedule-period.md), for the Performance Report; manual only for the FIF Report and the Tax Year Income Summary; manual and scheduled, by a schedule period, for the Customer Statement ([customer-statement.md](customer-statement.md), landed 2026-12-08); by an event only for the Trade Confirmation ([trade-confirmation.md](trade-confirmation.md), accepted 2026-12-09, landed 2026-12-09); manual and scheduled, by a schedule period, for the Funds Under Management Report ([funds-under-management-report.md](funds-under-management-report.md), accepted 2026-12-10, landed 2026-12-10); manual and scheduled, by a schedule period, for the Fee Income Report ([fee-income-report.md](fee-income-report.md), accepted 2026-12-10, landed 2026-12-10); manual and scheduled, with no schedule period, for the Custodian Reconciliation Report ([custodian-reconciliation-report.md](custodian-reconciliation-report.md), accepted 2026-12-11, landed 2026-12-11); manual and scheduled, with no schedule period, for the Due Diligence Register ([due-diligence-file-and-register.md](due-diligence-file-and-register.md), accepted 2026-12-16, landed 2026-12-17) |
| Schedule period | A schedule may name `LastMonth`, `LastQuarter`, `LastHalfYear` or `LastYear` in `parameters.period`; the execution holds dates only ([report-schedule-period.md](report-schedule-period.md)) |
| Report batch | One execution per Customer the report is turned on for, from one instruction of a TenantAdmin; off for every Customer until turned on ([report-batches.md](report-batches.md); accepted 2026-12-08, landed 2026-12-09) |
| Report made by an event | A handler of a domain event on `worker` stores the execution: trigger kind `Event`, an event key that is unique among executions that are not `Failed`, left off the lists unless `triggerKind` asks for it, made again by a TenantAdmin when it failed ([trade-confirmation.md](trade-confirmation.md); accepted 2026-12-09, landed 2026-12-09) |
| UI | Customer page section + Reports tab |

Still open:

- Events beyond the posted and the broken fill of the Trade Confirmation
- Exact reversal mark in the PDF (type label vs also flag the original)
- Hangfire Dashboard auth beyond Development
- Overlapping runs of the same schedule (allowed for now)
- Result retention / purge. The Due Diligence Register is the first report whose PDF names every Customer of a firm; the removal after the keep-until day is KY16 ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R43, R56)

---

## 13. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/reports.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-11-02 | [customer-portal.md](../customer-portal/customer-portal.md) | R5: a Customer requests their own Customer-scoped report |
| 2026-11-10 | [leg-accounts.md](leg-accounts.md) | §9.1: one row per leg account |
| 2026-11-14 | [demo-tenant-seed.md](demo-tenant-seed.md), [utc-instants](../fixes/utc-instants.md) | §6.1: demo tenant grants in any environment. §9.1: report days are UTC days |
| 2026-11-15 | [trade-fees.md](trade-fees.md) | §9.1: the Fee column |
| 2026-11-18 | [custody-mode-grouping.md](custody-mode-grouping.md) | §9.1, §9.2: the Custody column and the subtotal blocks |
| 2026-11-19 | [adjustments.md](adjustments.md) | §9.1: the type cell of an `Adjustment` |
| 2026-11-21 | [bank-reconciliation.md](bank-reconciliation.md) | R4, R6, §6.1, §9.2a: scope `Tenant` and the report `bank-reconciliation` |
| 2026-11-22 | [interest-run.md](interest-run.md) | §9.1: the Tax column |
| 2026-11-24 | [dividends.md](dividends.md) | §9.1: a `Dividend` row |
| 2026-11-26 | — | The changes above were folded into the body. No rule changed |
| 2026-11-26 | [valuation-history.md](valuation-history.md) | R14, §7.1, §9.2: the optional `date` of the Adviser Balances Report; Out: historical as-of snapshots point there |
| 2026-11-27 | — | Intro, §1, §2: the `Tenant` scope, and the Customer Portal as the Customer's client. §6: the seed paragraph points at §6.1, which already names the three demo grants. §1, story 4, §12: the Customer's `reports.customer.create` (R5) and the Tenant policies (R6) stated where the old "read only" text remained; the open question on Customer create is closed. No rule changed |
| 2026-11-27 | — | §8: the status codes and shape of `GET /reports/executions/{id}` written out next to the list. The route was in the §8 table but not built; it is now. No rule changed |
| 2026-11-27 | [external-income.md](external-income.md) | §9.1: a hand-entered dividend and a hand `Interest` with tax show the net and the Tax column |
| 2026-11-28 | [fif-report.md](fif-report.md) | Intro, §6, §6.1, §7.1, §9.2b, §10, §12: a fourth report `customer-fif`, scope `Customer`, manual only, script `0062`, four demo grants |
| 2026-11-28 | [income-summary.md](income-summary.md) | Intro, §6, §6.1, §7.1, §9.2c, §10, §12: a fifth report `customer-income-summary`, scope `Customer`, manual only, script `0063`, five demo grants; the tax year form serves two reports |
| 2026-12-02 | [advisory-fee-collection.md](advisory-fee-collection.md) | §9.1: a `Fee` Transaction in the Customer Transactions Report |
| 2026-12-04 | [../adviser-portal/adviser-portal-page-structure.md](../adviser-portal/adviser-portal-page-structure.md) | R18, §8, §8.1, §10: an optional `customerId` on `GET /reports/executions` and `GET /reports/schedules`. §10: the Reports page and the reports of a Customer in three views, by that file |
| 2026-12-04 | [names-not-ids](../fixes/names-not-ids.md) | §8.1: `reportName` on a schedule and on an execution |
| 2026-12-05 | [../adviser-portal/adviser-portal-chart-look.md](../adviser-portal/adviser-portal-chart-look.md) | §9.3: a report that draws a chart uses one builder, `ReportChart`, and the rules of the chart look; its own spec sets the measures |
| 2026-12-06 | [performance-report.md](performance-report.md) | Intro, §6, §6.1, §7.1, §9.2d, §9.3, §10, §12: a sixth report `customer-performance`, scope `Customer`, manual only, script `0073`, six demo grants; the first report that draws a chart, with `ReportChart` and its measures; the period form |
| 2026-12-08 | [../architecture.md](../architecture.md) | §7.1, §12: the registry as built. Each report has a request side, `IReportRequests`, on `webapi` and a generator on `worker`, by catalog code; a report that can be scheduled also has `IScheduledReportRequests`. The pipeline, the schedule commands, the schedule list and the recurring job resolve them and do not branch on a report code |
| 2026-12-08 | [report-schedule-period.md](report-schedule-period.md) | Intro, §2, R13, R14, §6.1, §7.1, §8.1, §9.1, §9.2, §9.2d, §12: a schedule period in `parameters.period` of a schedule; the run stores the snapshot of its report; `to` of the Customer Transactions Report is its last day; the Performance Report can be scheduled; a refusal at the job stores its messages. Accepted, not landed |
| 2026-12-08 | [customer-statement.md](customer-statement.md) | Intro, §6, §6.1, §7.1, §9.2e, §10, §12: a seventh report `customer-statement`, scope `Customer`, manual with two required dates and scheduled by a schedule period; seven demo grants; the statement form. Accepted, not landed |
| 2026-12-08 | [report-batches.md](report-batches.md) | Intro, R3, R8, new R19 and R20, §5, §6, §7, §7.1, §8, §12: the report batch, a schedule for every Customer, the failure kind of an execution and the automatic reports of a Customer. Accepted, not landed |
| 2026-12-09 | [trade-confirmation.md](trade-confirmation.md) | Intro, §1, §2, story 7, R3, R10, new R21, §5, §6, §6.1, §7, §7.1, §8, §8.1, new §9.2f, §10, §12: an eighth report `customer-trade-confirmation`, the first made by an event; the event side of a report, the trigger kind `Event` and the event key of an execution; `triggerKind` on the list of executions; the retry of a failed execution of an event; eight demo grants. "Still open": concrete events. Accepted, not landed |
| 2026-12-10 | [funds-under-management-report.md](funds-under-management-report.md) | Intro, §6, §6.1, §7.1, new §9.2g, §9.3, §10, §12: a ninth report `funds-under-management`, scope `Tenant`, manual with two required dates and scheduled by a schedule period; the second report that draws a chart; nine demo grants; its form on `/reports`. Accepted, not landed |
| 2026-12-10 | [funds-under-management-report.md](funds-under-management-report.md) | Report output: the fonts of a report PDF, Lato and Noto Sans SC for Chinese and Japanese characters; found when the report was made on the rich seed |
| 2026-12-10 | [fee-income-report.md](fee-income-report.md) | Intro, §6, §6.1, §7.1, new §9.2h, §10, §12: a tenth report `fee-income`, scope `Tenant`, manual with two required dates and scheduled by a schedule period; a tenth demo grant; its form on `/reports`. Accepted, not landed |
| 2026-12-11 | [custodian-reconciliation-report.md](custodian-reconciliation-report.md) | Intro, §6, §6.1, §7.1, new §9.2i, §10, §12: an eleventh report `custodian-reconciliation`, scope `Tenant`, manual and scheduled; an eleventh demo grant; its form on `/reports`. §8, §8.1: the scope is `Customer`, `Book` or `Tenant` in the three places that named two. Accepted, not landed |
| 2026-12-11 | — | §2: the event enqueue hook has landed, so the sentence about the time before it goes. §6.1: the demo grants are eleven, not seven. No rule changed |
| 2026-12-13 | [due-diligence-evidence.md](due-diligence-evidence.md) | §6.3: the report store holds reports only; the copies of identity documents have a store of their own. No rule changed. Accepted, not landed |
| 2026-12-14 | [due-diligence-evidence.md](due-diligence-evidence.md) | That spec landed; §6.3 says so. No rule changed |
| 2026-12-16 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | Intro, §6, §6.1, §7.1, new §9.2j, §10, §12: a twelfth report `due-diligence-register`, scope `Tenant`, manual and scheduled, with an optional `to` and no schedule period; a twelfth demo grant; its form on `/reports`. "Still open": result retention names KY16. Accepted, not landed |
| 2026-12-17 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | The twelfth report landed as written: a request and a schedule, the reader, the PDF and the generator, with its form on `/reports`. No rule changed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | R6, §9.2j: a report may name a permission of its own in the place of the two of its scope, and the Due Diligence Register takes `due-diligence.register`. Accepted, not landed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | R6, §9.2j: landed as written. `ReportPermissions` names the permission of a report; a row of the register answers 404 to a caller without `due-diligence.register` on a read, a download, a change and a disable of a schedule, and a caller without the permission of any other report still gets 403. The download's Customer check runs for Customer-scoped reports only. No rule changed |
| 2026-12-23 | [advice-document.md](advice-document.md) | R6: a second report with a permission of its own, `advice.read`, with the scope of the Customer routes. R20, R21: an event side says whether it reads the choice of a Customer; the second report made by an event. A new §9.2k. §10: found on its advice record. Accepted, not landed |
| 2026-12-23 | [advice-document.md](advice-document.md) | Landed as written. No rule changed |
| 2026-12-24 | [advice-document.md](advice-document.md) | §9.3: a character that no font of the reports has prints as a small box with a question mark, and no longer fails the report. Found by the review of the advice items |
| 2026-12-26 | [fund-dealing.md](fund-dealing.md) | R21, §6.1: a third report made by an event, `customer-unit-confirmation`. Accepted, landed 2026-12-26 |
| 2026-12-27 | [fund-pricing-errors.md](fund-pricing-errors.md) | R21, §6.1: a fourth report made by an event, `customer-pricing-error-notice`, and the Tenant report `pricing-error-report`, whose parameter is an id. Accepted, landed 2026-12-27 |
| 2026-12-28 | [fund-tax-statements.md](fund-tax-statements.md) | R19, R20: a batch with a tax year, whose batch side reads no choice. R21: a fifth report made by an event, `customer-fund-exit-notice`. §6.1: `customer-fund-tax-statement` and the Tenant report `fund-tax-return-report`. Accepted 2026-12-28, landed 2026-12-28 |
| 2026-12-29 | [fund-update.md](fund-update.md) | R6: the released execution of a Tenant-scoped report that others download on another route. §6.1: the Tenant report `fund-update`. Accepted 2026-12-29, landed 2026-12-29 |
| 2026-12-29 | [fund-limits.md](fund-limits.md) | §6.1: the Tenant report `limit-breach-report`. Accepted 2026-12-29, landed 2026-12-29 |
| 2027-01-01 | [adviser-portal-fund-tax-statements.md](../adviser-portal/adviser-portal-fund-tax-statements.md) | §6.1: the forms of the Adviser Portal for the Fund Tax Statement, its batch and the Fund Tax Return Report. No rule changed. Accepted, landed 2027-01-01 |
