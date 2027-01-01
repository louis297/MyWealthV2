---
title: "Report batches"
status: accepted
language: en
owner: ""
created: 2026-12-08
last_updated: 2027-01-01
related:
  - ../roadmaps/reports-roadmap.md
  - ../future-plans.md
  - reports.md
  - report-schedule-period.md
  - customer-statement.md
  - performance-report.md
  - customer-performance.md
  - valuation-history.md
  - valuation-run.md
  - account-closure.md
  - fif-report.md
  - income-summary.md
  - trade-confirmation.md
  - fund-tax-statements.md
  - ../adviser-portal/adviser-portal-reports.md
  - ../adviser-portal/adviser-portal-page-structure.md
  - ../customer-portal/customer-portal.md
  - ../adr/0017-background-worker.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../architecture.md
  - ../glossary.md
---

# Report batches

Item **RP3** of [reports-roadmap.md](../roadmaps/reports-roadmap.md), step 3 of its §9: "a statement for every Customer". It writes the roadmap's **Q6** as rules.

A Customer-scoped report is asked for, and scheduled, for one Customer ([reports.md](reports.md) R8; [customer-statement.md](customer-statement.md) R3). A firm with 500 Customers that owes each of them a statement for every quarter would keep 500 schedules, and nobody at the firm could say whether the statements of a quarter were all made.

This slice adds the **report batch**: one instruction of a TenantAdmin that makes one Customer-scoped report for every Customer it applies to, asked for by hand or made by a schedule. It applies to a Customer only when the report is turned on for that Customer as an **automatic report**, and it is off for every Customer until a person turns it on (§4.7). A batch creates one execution per Customer. Each is the record a single request makes, so the Customer finds their report on their Reports page, their Adviser finds it on the Customer page, and nothing changes for either. The batch keeps which Customers it covered and which report was made for each, so a TenantAdmin sees how many were made, which failed and why, and has the failed ones made again.

Two reports take a batch in this slice: the Customer Statement and the Performance Report.

New: the tables `ReportBatches`, `ReportBatchItems` and `CustomerAutomaticReports`, the column `ReportSchedules.EveryCustomer` and the column `ReportExecutions.FailureKind` (one script); the routes `POST /reports/batches`, `GET /reports/batches`, `GET /reports/batches/{id}`, `GET /reports/batches/{id}/items` and `POST /reports/batches/{id}/retry`, and `GET /users/customers/{id}/automatic-reports` with `PUT /users/customers/{id}/automatic-reports/{reportId}`; `everyCustomer` on a schedule and on the report item of `GET /reports`; one `worker` job per batch; in the Adviser Portal the tab "Batches", the page of a batch, and the section "Automatic reports" of a Customer. The rich seed turns the Customer Statement on for one Customer and stores one schedule. No permission, problem code, domain event, catalog row, setting, queue or AppHost resource. No change to the Customer Portal, the Back Office or a PDF.

**Status is `accepted` (2026-12-08), landed 2026-12-09.** It is a build contract. Where the code and its tests are: §13. One thing was decided before the acceptance: a report is made for a Customer by a batch only when it is turned on for that Customer, and it is off by default (the user, 2026-12-08; §11 "Decided"). The twenty-three points of §11 were confirmed as recommended on 2026-12-08. The docs listed in §12 were changed with the acceptance, except those that change with the code.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| A report for every Customer of the firm | One request, or one schedule, per Customer | One **report batch**: one execution per Customer it applies to (R3, R7, R8) |
| Which Customers get one | — | Those the report is turned on for, one by one, and who had an account held on the platform in the period. Off for everyone until turned on (R7, R31–R35) |
| By a schedule | A schedule names one Customer | A schedule may be for every Customer: each run makes a batch (R18–R21) |
| Who may | An Adviser or a TenantAdmin, per Customer | A batch and a schedule for every Customer: a TenantAdmin only (R1) |
| What the Customer sees | Their execution in their History | The same. An execution of a batch is the execution of a request (R2) |
| Whether a period's reports were all made | Not answered: the executions of Customer-scoped reports are listed per Customer | The batch: its Customers, and how many reports are waiting, made and failed (R11, R23–R25) |
| Why an execution failed | Stored, returned by no route | For an execution of a batch, on the batch's items, when the platform worded the reason itself (R16, R17) |
| A failed report | Asked for again by hand, per Customer | "Retry failed" on the batch (R13) |
| Load on `worker` | One job per execution | One job per batch, which makes its reports one after another (R10) |

The rule that distinguishes this slice: a batch adds a record above the executions and changes nothing below it. The execution, its snapshot, its file, who sees it and how it is generated are those of a single request. The batch knows its executions; an execution does not know its batch.

### 1.1 Worked example

All days are UTC days. A Tenant has eight Customers. A TenantAdmin has turned the Customer Statement on as an automatic report for seven of them, A to G, on each one's Customer page; for H nobody has (R31, R32). On 2026-12-20 the TenantAdmin stores a schedule of the Customer Statement for every Customer:

```json
{
  "reportId": "9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77",
  "everyCustomer": true,
  "parameters": { "period": "LastQuarter" },
  "cron": "0 9 3 1,4,7,10 *",
  "isActive": true
}
```

On 2027-01-03 at 09:00 the recurring job fires. The run day is 2027-01-03, so the period is 2026-10-01 to 2026-12-31 ([report-schedule-period.md](report-schedule-period.md) R4). The job stores a batch with `{ "from": "2026-10-01", "to": "2026-12-31" }`, trigger `Scheduled`. The batch job then takes the Customers of the batch (R7):

| Customer | Their accounts | In the batch |
| --- | --- | --- |
| A | A Custodial account, open through the quarter | Yes |
| B | A Custodial account opened on 2026-11-20 | Yes: it was expected from 20 November |
| C | A Custodial account whose closure completed on 2026-10-15, and no other | Yes: it was expected through 15 October. This is C's last statement |
| D | A Custodial account, open; its valuation failed in the run of 2027-01-02 | Yes |
| E | External accounts only | No |
| F | A Custodial account whose closure completed on 2026-08-30 | No: nothing was held in the quarter |
| G | A Custodial account opened on 2027-01-02 | No: it was opened after the quarter |
| H | A Custodial account, open through the quarter. The Customer Statement is not turned on | No: the report is off for H |

The job stores four executions, each with `{ customerId, from: "2026-10-01", to: "2026-12-31" }`, trigger `Scheduled` and the schedule, and four items. It then makes the four reports one after another.

| Moment | The batch (`GET /reports/batches/{id}`) |
| --- | --- |
| 09:00:02 | `Queued`: no Customer yet |
| 09:00:03 | `Running`: 4 Customers, 4 queued |
| 09:00:09 | `CompletedWithFailures`: 4 Customers, 3 succeeded, 1 failed |

The item of D reads `Failed`, `Refused`, "A return can be read only up to the last day the Customer is valued for." (customer-statement R9). A, B and C each find a Customer Statement on their Reports page; D finds a failed one.

A SystemAdmin runs the valuation of the Tenant again (`POST /valuation-runs`). The TenantAdmin then presses "Retry failed" on the batch. `POST /reports/batches/{id}/retry` stores a new execution for D with the same snapshot, trigger `Manual` and the TenantAdmin as the person, and the batch job makes it. The batch is `Completed`: 4 Customers, 4 succeeded. D's History holds both executions, the failed one and the one that succeeded.

On 2027-04-03 the schedule makes the batch of the next quarter. C is not in it: C's account was expected on no day of that quarter.

What the example shows:

- **One instruction, one record.** The firm keeps one schedule. Each quarter has one batch, which says which Customers it covered.
- **The Customers are worked out, not listed.** B joined in the quarter and is in; C left in it and gets a last statement; E, F and G have nothing the firm held in the quarter.
- **Nothing is made for a Customer nobody turned it on for.** H holds assets on the platform and gets no statement from the batch. A person can still ask for H's statement by hand, or turn the report on before the next quarter.
- **A failure is a record, with its reason.** D's failed execution stays. The retry is a new execution, by a person.
- **Nothing is new for the Customer.** A, B, C and D each see what a single request would have shown them.

---

## 2. Scope

**In**

- Domain: `ReportBatch` and `ReportBatchItem`; `CustomerAutomaticReport` and the default of an automatic report; `EveryCustomer` on `ReportSchedule`; `FailureKind` on `ReportExecution`.
- Application: the batch side of a report's request side, for `customer-statement` and `customer-performance`; the Customers of a batch; the command of a batch by hand and of a retry; the three reads; the batch job; a schedule for every Customer on the schedule commands, the schedule list and the recurring job; `everyCustomer` on the report item; the read and the write of a Customer's automatic reports.
- Database: one script for the three tables and the two columns.
- HTTP: the seven routes of §8; `everyCustomer` on `POST /reports/schedules`, `PUT /reports/schedules/{id}`, `GET /reports/schedules` and `GET /reports`.
- Adviser Portal: for a TenantAdmin on `/reports`, the reports that take a batch with the batch form, the schedules for every Customer, the tab "Batches" and the page of a batch; on the Customer page, the section "Automatic reports".
- Infrastructure: the rich seed turns the Customer Statement on for one Customer and stores one schedule for every Customer (R36).
- Tests: §10, with the cross-tenant 404 of a batch and a two-tenant test that a batch makes no execution for another Tenant's Customer.

**Out**

- Sending a report, telling a Customer that one is ready, the record of how a Customer chose to receive reports, and a list of reports that are due with the date each is due: roadmap F1. A batch is the first part of that list: what was made and what failed for one period.
- The report of the shorter period that ends on the day a Customer stops being a client, made by the platform at that moment: roadmap F2. A Customer whose last Custodial account was closed in a period is in the batch of that period (R7), which is not the same thing: it is made when the period has ended.
- A batch of the FIF Report, the Tax Year Income Summary or the Customer Transactions Report (R4, point 4).
- A batch for the Customers of one Adviser, or for a set of Customers a person picks. A batch is for the Tenant.
- A batch asked for or read by an Adviser.
- One file of all the reports of a batch, and a download of several at once.
- A list of the Customers a batch left out, with the reason, and a list of the Customers a report is turned on for.
- A report turned on by default, for the platform or for one Tenant, and a way to turn a report on for many Customers at once (R31, point 23). Both wait until a firm uses the platform in production.
- The trade confirmation and any other report made by an event. Each follows the automatic reports of a Customer by its own spec (R35; roadmap RP4). The trade confirmation is [trade-confirmation.md](trade-confirmation.md) (accepted 2026-12-09, landed 2026-12-09).
- A Customer who turns a report on or off for themselves, and how a Customer chose to receive reports (roadmap F1).
- More than one report of a batch generated at a time (R10, point 9).
- The reason of a failed execution on `GET /reports/executions` and in the History of the portals (R17).
- A notice to anyone that a batch has failures. The tab "Batches" shows it to a TenantAdmin who looks.
- A line on the Customer page that says the firm makes a report for every Customer on a schedule (point 14).
- A second try made by the platform. A retry is asked for by a person (R13).
- A change to any rule of a report: its parameters on a request, its checks, its PDF.
- The Customer Portal and the Back Office.

---

## 3. Stories

1. As a TenantAdmin I store one schedule, and after each quarter every Customer the firm held something for finds a statement on their Reports page.
2. As a TenantAdmin I make the statements of a past period for every Customer at once, by hand.
3. As a TenantAdmin I open the batch of a quarter and see how many statements were made and which failed, with the reason.
4. As a TenantAdmin I have the failed ones made again with one action, after the cause was put right.
5. As a Customer I find my statement as before. I cannot tell whether it was made for me alone or with everyone's.
6. As an Adviser I find the statement of my Customer on the Customer page as before. I cannot make a batch.
7. As an auditor I read the batch of a period: the Customers it covered, the execution of each with its file, and every execution that failed before one succeeded.
8. As a TenantAdmin I turn the Customer Statement on for one Customer, so that the firm's schedule makes a statement for that Customer and for nobody I did not choose.
9. As an operator of a platform that is not in production I know that no schedule fills the disk with a file per Customer per quarter, because every report is off until someone turns it on.
10. As the platform I make the reports of a batch one after another, so that a report a person asks for by hand does not wait behind hundreds of others.

---

## 4. Rules

### 4.1 Access, and what stays

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission. A batch is the firm's instruction: `POST /reports/batches` and `POST /reports/batches/{id}/retry` take `reports.tenant.create`, and the three reads take `reports.tenant.read`. Only a TenantAdmin holds them (reports R6), so an Adviser, a Customer and a SystemAdmin get 403. Missing or dead Bearer → 401, never 302. Path `{id}` and every JSON id are PublicId. A batch of another Tenant, and an id that is no batch → 404, not 403. |
| R2 | **What stays.** A request for one Customer and a schedule for one Customer are unchanged (reports R3–R8, R18). An execution made by a batch is the record a request or a scheduled run makes: the same snapshot, the same generation (reports R10), the same file, the same visibility for the Customer, their Adviser and a TenantAdmin (reports §8.1), the same download. No field of an execution names a batch. The lists of executions do not change. |

### 4.2 The batch

| ID | Rule |
| --- | --- |
| R3 | **Report batch.** One instruction that makes one Customer-scoped report for every Customer it applies to. It is a stored record: the report, the parameters without a Customer (R5), the trigger (`Manual` or `Scheduled`), the person who asked or the schedule that made it, when it was created and when it started. It has one **batch item** per Customer of the batch (R7), and each item names the execution made for that Customer. |
| R4 | **Which reports.** A report takes a batch when its request side has a **batch side** (§7). In this slice: `customer-statement` and `customer-performance`. The report item of `GET /reports` gains `everyCustomer`, `true` for these two and `false` for every other. A batch, or a schedule for every Customer, of a report with no batch side → 404, as a schedule of a report with no schedule side is (reports §7.1). The report must also be active, granted to the Tenant and allow the trigger: `manual` for a batch by hand, `scheduled` for a schedule; otherwise 404 (reports R3). `customer-fund-tax-statement` takes a batch by hand and no schedule for every Customer, and its `everyCustomer` stays `false`: the flag says that a report takes both, with a period ([fund-tax-statements.md](fund-tax-statements.md) R18; accepted 2026-12-28, landed 2026-12-28). The Adviser Portal lists it for a batch by its code (R26). |
| R5 | **Parameters of a batch by hand.** `POST /reports/batches` takes `{ "reportId": "uuid", "parameters": { "from": "2026-10-01", "to": "2026-12-31" } }`. For both reports `from` and `to` are required days (`yyyy-MM-dd`), both in the period: 400 `errors.from`, `from is required.`; 400 `errors.to`, `to is required.` They are checked with the platform's clock as the report's own request checks them, with its messages: `to` or `from` after the last final day, `from` after `to`, more than 3,660 days (customer-statement R5, performance-report R10). `customerId` → 400 `errors.customerId`, `A batch names no customer.` `period` → 400 `errors.period`, `period is for a schedule.` (report-schedule-period R8). Any other field → 400 `errors.parameters`, `unknown field.`; a value of the wrong type → 400 `errors.parameters`, `parameters are not valid.` (reports §6.2). The stored snapshot of the batch is `{ from, to }`. The batch of the Fund Tax Statement takes `{ "taxYear": 2028 }` in their place, and its snapshot is `{ taxYear }` ([fund-tax-statements.md](fund-tax-statements.md) R18; accepted 2026-12-28, landed 2026-12-28). |
| R6 | **The last day must be stored.** After the checks of R5, a batch by hand is refused when no valuation run of the Tenant that has ended has a through date on or after `to` (valuation-run R13): 400 `errors.to`, `The accounts of the firm are not valued through {to} yet.` Without it a batch asked for in the hours before the daily valuation run would fail for every Customer. The check reads the runs and no account. A Customer whose own accounts are not valued through `to` is not found here: their execution fails with its reason (R8). The batch of the Fund Tax Statement is refused in its place while a managed fund is not final for the tax year: 400 `errors.taxYear` ([fund-tax-statements.md](fund-tax-statements.md) R16, R18; accepted 2026-12-28, landed 2026-12-28). |
| R7 | **The Customers of a batch.** Every Customer of the Tenant, whatever their status, for whom the report of the batch is turned on as an automatic report when the batch starts (R31), and who has at least one Custodial account that is **expected** on at least one day from `from` to `to` (valuation-history R6): its first day is on or before `to`, and, for a Closed account, the day its latest closure completed is on or after `from`. These are the accounts the performance of a Customer counts (customer-performance R2, R3), with the custody mode of each account as it is when the batch starts. A Customer the report is off for, a Customer with External accounts only, one whose Custodial accounts were all closed before `from`, and one whose first Custodial account was opened after `to` are not in the batch. It holds for a batch by hand and for a batch of a schedule alike. The Customers are worked out once, when the batch starts (R9), and do not change afterwards. A batch that no Customer is in is stored, with no item. The Customers of a batch of the Fund Tax Statement are every Customer with a unit holder tax line of the tax year, whatever their choice and their status ([fund-tax-statements.md](fund-tax-statements.md) R18; accepted 2026-12-28, landed 2026-12-28). |
| R8 | **One execution per Customer.** For each Customer of the batch the start stores one execution of the report with the snapshot a request for that Customer would store: `{ customerId, from, to }`. A batch by hand: `TriggerKind` `Manual` and the TenantAdmin as the person who triggered it. A batch of a schedule: `TriggerKind` `Scheduled`, its schedule, and no person. The start makes no check against a Customer: the checks a request makes at the form (customer-statement R6, performance-report R11) are made by the generator at the job, as for a scheduled run (customer-statement R9, report-schedule-period R21). An execution whose period cannot be read for its Customer is `Failed` with its message, and no file is written. |
| R9 | **Started once.** The start is one transaction: the executions of R8, one item per Customer, and the start time of the batch. Either all of it is stored or none. A start that runs again for a batch that has started stores nothing. `(batch, Customer)` is unique. |
| R10 | **One after another.** The `worker` runs one job per batch, on the queue `reports`. The job starts the batch when it has not started (R9), then generates the executions of its items one at a time, in the order the Customers were created, each as `ReportJob.Execute` generates the execution of a request. It ends when no item's execution is `Queued` or `Running`. A failure of one execution is stored on that execution and does not stop the job. Only one job runs for a batch at a time: a second one for the same batch ends at once. When the `worker` stops while the job runs, the job goes on, when it is run again, with the executions that are `Queued` or were left `Running`. A batch therefore takes one worker however many Customers it has, and a report asked for by hand does not wait behind it. |
| R11 | **Status and counts.** They are read from the batch and the executions of its items; none is stored. `customers` is the number of items; `queued`, `running`, `succeeded` and `failed` count the items by the status of their execution, and add up to `customers`. `status` is `Failed` when the batch has not started and its start failed (R12); `Queued` when it has not started otherwise; `Running` when it has started and an execution is `Queued` or `Running`; `CompletedWithFailures` when every execution has ended and at least one is `Failed`; `Completed` when every execution is `Succeeded`, and when the batch has no item. |
| R12 | **A start that fails.** When the start of R9 fails, nothing of it is stored, the batch keeps the message of the failure and the time, and its status is `Failed`. The message is returned by no route. A retry starts the batch again (R13). |
| R13 | **Retry.** `POST /reports/batches/{id}/retry` → 202, no body. For a batch whose status is `Failed`: the failure of the start is cleared and the batch job is queued again. For a batch whose status is `CompletedWithFailures`: for each item whose execution is `Failed`, a new execution with the same snapshot, `TriggerKind` `Manual` and the caller as the person; the item then names the new execution, and the batch job is queued. The failed execution is not changed and stays where it was seen, as a record that the report was not made at that time. A batch that is `Queued` or `Running` → 400 `errors.Status`, `The batch is still running.` A batch that is `Completed` → 400 `errors.Status`, `No report of this batch failed.` When the report is no longer active or granted to the Tenant → 400 `errors.Status`, `The report of this batch is no longer available.` A retry adds no Customer and removes none. There is no limit on the number of retries. |
| R14 | **Each batch by itself.** A second batch of the same report and the same period is allowed, by hand or by a schedule, as two requests by hand are (reports §12, "Overlapping runs"). It is a new batch with new executions, and a Customer then has two reports of the period. A batch does not look at a schedule for one Customer either: a Customer who has their own schedule of the report and is in a batch gets a report from each. |

### 4.3 Why an execution failed

| ID | Rule |
| --- | --- |
| R15 | **The kind of a failure.** A `Failed` execution stores why it failed in two parts: its message, as today (report-schedule-period R24), and a **failure kind**. `Refused`: the generator ended with a refusal, a validation failure of a binder or of a read, so the message is one the platform wrote for a caller. `Faulted`: anything else, for example an exception or a report with no generator. It holds for every report and every trigger. An execution that is not `Failed` has none, and neither has one that failed before this slice. |
| R16 | **The reason on a batch item.** An item of `GET /reports/batches/{id}/items` carries `failureKind`, and `failureReason`: the stored message when the kind is `Refused`, and `null` otherwise. A `Faulted` execution, and one that failed before this slice, show no text. |
| R17 | **Nowhere else.** `GET /reports/executions` and `GET /reports/executions/{id}` do not return the kind or the message, unchanged (reports §8.1). A Customer reads those routes; whether they see a reason is a later decision. |

### 4.4 A schedule for every Customer

| ID | Rule |
| --- | --- |
| R18 | **`everyCustomer` on a schedule.** `POST /reports/schedules` takes an optional boolean `everyCustomer` beside `parameters`, `cron` and `isActive`. Omitted or `false`: the schedule of today, for one Customer. `true`: a schedule for every Customer. It needs `reports.tenant.create` as well as the policy of the report's scope, so an Adviser → 403. The report must have a batch side and allow `scheduled`, or 404 (R4). Its `parameters` are `{ "period": "LastQuarter" }` and nothing else: `period` is required and is a schedule period (report-schedule-period R3, R9; no `period` → 400 `errors.period`, `period is required.`); `customerId` → 400 `errors.customerId`, `A schedule for every customer names no customer.`; `from` or `to` → 400 `errors.period`, `A schedule of this report takes period, not from and to.` The stored parameters are `{ period }`. `cron` and `isActive` are as for any schedule. The Fund Tax Statement has a batch side and no schedule side, so a schedule with its id → 404 ([fund-tax-statements.md](fund-tax-statements.md) R15, R18; accepted 2026-12-28, landed 2026-12-28). |
| R19 | **Changed and disabled.** `PUT /reports/schedules/{id}` and `POST /reports/schedules/{id}/disable` on a schedule for every Customer need `reports.tenant.create`; an Adviser → 403. A PUT may change `period`, `cron` and `isActive`. `everyCustomer` on a PUT may be left out, which keeps the stored value; a value that differs from the stored one → 400 `errors.everyCustomer`, `A schedule stays for one customer or for every customer.` It holds in both directions. `rowVersion` as today. |
| R20 | **Listed.** An item of `GET /reports/schedules` gains `everyCustomer`, always present. A schedule for every Customer is listed for a TenantAdmin only; the list of an Adviser is the one of today. The route takes an optional `everyCustomer`: `true` keeps the schedules for every Customer, `false` the others; a value that is neither → 400. With `customerId` (reports R18) a schedule for every Customer is left off, because its parameters name no Customer. |
| R21 | **The run.** When the recurring job fires for a schedule for every Customer, and the checks of today pass (the schedule is active; the report is active, granted, allows `scheduled` and has a batch side), the job works out the days of the schedule period from the run day (report-schedule-period R4, R5), stores a batch with the snapshot `{ from, to }`, `TriggerKind` `Scheduled` and its schedule, and queues the batch job (R10). The job makes no check of R6 and none against a Customer. A run that comes before its period can be read makes a batch whose executions fail, each with its reason, and a TenantAdmin retries it when the days are stored (report-schedule-period R19, point 11 there). The form keeps a schedule away from the first two days of a month (R28). |
| R22 | **What happens to a schedule happens to these.** Revoking the grant of the report, making the report inactive and removing `scheduled` from its allowed triggers act on a schedule for every Customer as on any schedule of the report (reports R15, R16, §7.1 step 6). |

### 4.5 The reads

| ID | Rule |
| --- | --- |
| R23 | **The batches.** `GET /reports/batches` → the list envelope, the batches of the caller's Tenant, newest first by `created`, then by id. Optional `reportId` keeps the batches of one report; a value that is not a GUID → 400. Each item: `id`, `reportId`, `reportName` (the name of the report as stored at the read, as on an execution), `parameters` (the snapshot of R5), `triggerKind`, `triggeredBy` (`{ id, name }` of the person, or `null` for a schedule), `scheduleId` (or `null`), `created`, `startedAt` (or `null`), `status`, and the five counts of R11. |
| R24 | **One batch.** `GET /reports/batches/{id}` → the same item. |
| R25 | **Its items.** `GET /reports/batches/{id}/items` → the list envelope, ordered by the Customer's name, then by id. Optional `status` keeps the items whose execution has that status: `Queued`, `Running`, `Succeeded` or `Failed`; any other value → 400 `errors.Status`. Each item: `customerId`, `customerName`, `executionId`, `status` (of the execution the item names now), `failureKind` and `failureReason` (R16). The file of a `Succeeded` item is downloaded with `GET /reports/executions/{executionId}/download`, as any execution. |

### 4.6 The Adviser Portal

The page contract is [adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md), new rows D121 to D125 (§12). Everything here is for a TenantAdmin. An Adviser sees none of it, and their `/reports` is the one of today. The section of a Customer page is R34.

| ID | Rule |
| --- | --- |
| R26 | **The reports that take a batch.** On `/reports`, the Reports tab also reads `GET /reports?scope=Customer` and lists the reports whose `everyCustomer` is `true`, after the Book-scoped and the Tenant-scoped ones, with "Customers who have it on" in the column **For**. The column is then always shown. After them stands `customer-fund-tax-statement`, by its code, with "Every unit holder of the tax year" in the column **For** and the select of a tax year as its form ([adviser-portal-fund-tax-statements.md](../adviser-portal/adviser-portal-fund-tax-statements.md) TS35; accepted and landed 2027-01-01). |
| R27 | **The batch form.** "Run" of such a report shows, for both reports, the select "Period" of the statement form with the line of dates under it (adviser-portal-reports D120): "Last quarter" (selected), "Last half year", "Last month", "Last year" and "Choose dates", always sent as `from` and `to`. Above the button: "One {report name} is made for each customer who has it turned on under Automatic reports and had an account held on the platform in this period. Each customer finds theirs on their Reports page." Generate sends `POST /reports/batches` with `{ reportId, parameters: { from, to } }`. On 202 the batch is shown under the form: the name of the report, its status as a status badge, "{succeeded} of {customers} made" with ", {failed} failed" when above 0, and a link "Open batch" to its page. It is read again every 5 seconds while its status is `Queued` or `Running`, and not after the form is left. A 400 is shown at the form with the server's message. |
| R28 | **The schedules.** For a TenantAdmin the Schedules tab also reads `GET /reports/schedules?scope=Customer&everyCustomer=true` and shows those schedules in the same table, with "Customers who have it on" in the column **For**. "New schedule" offers each report that has `everyCustomer` and allows `scheduled` as "{report name}, for the customers who have it on". Its form is the period form of D119, with no Customer: the select "Period" ("Last quarter" selected for `customer-statement`, "Last month" for `customer-performance`), "Run on day" from 3 to 28, the time, and Active. It sends `everyCustomer: true` and `parameters: { period }`. Edit and "Disable schedule" as for any schedule; edit sends no `everyCustomer`. The Schedules of a Customer page do not show these schedules (R20). |
| R29 | **The tab "Batches".** `/reports` gains a fourth page tab, "Batches", at `/reports/batches`, shown to a TenantAdmin only. It is a table from `GET /reports/batches`, paged, with a select "Report" that adds `reportId`: Report (`reportName`), Period ("{from} to {to}"), Trigger, Created, Customers, Made (`succeeded`), Failed, and Status as a status badge: "Waiting" (`Queued`), "Running", "Completed", "Completed with failures", "Could not start" (`Failed`). A row opens the page of its batch. Empty: "No batches yet." The select also lists the Fund Tax Statement, and a batch of a tax year shows "Tax year <taxYear>" in the column Period ([adviser-portal-fund-tax-statements.md](../adviser-portal/adviser-portal-fund-tax-statements.md) TS36; accepted and landed 2027-01-01). |
| R30 | **The page of a batch**, `/reports/batches/:id`. A header with the name of the report, the period, the trigger, who asked for it or "By a schedule", when, the status and the five counts. A button "Retry failed ({failed})" when the status is `CompletedWithFailures`, and "Start again" when it is `Failed`; each calls the retry route, and a 400 is shown at the button with the server's message. Under it a table of the items from `GET /reports/batches/{id}/items`, paged, with a select "Status" (All, Failed, Waiting, Running, Made) that adds `status`: Customer (the name, a link to `/customers/:id/reports`), Status as a status badge, Reason (`failureReason`; "The report could not be made." for a `Failed` item with none), and Download for a `Succeeded` item. The page reads the batch and the items again every 5 seconds while the status is `Queued` or `Running`, and stops when the page is left. A batch of another Tenant or an unknown id shows the portal's not-found page. A batch of a tax year shows "Tax year <taxYear>" in the place of the period ([adviser-portal-fund-tax-statements.md](../adviser-portal/adviser-portal-fund-tax-statements.md) TS36; accepted and landed 2027-01-01). |

### 4.7 The automatic reports of a Customer

| ID | Rule |
| --- | --- |
| R31 | **Automatic report.** For each Customer and each report that takes a batch (R4) or is made by an event ([trade-confirmation.md](trade-confirmation.md) R28; accepted 2026-12-09, landed 2026-12-09), the Tenant keeps whether the platform makes that report for that Customer without a person asking for that Customer by name. It is **on** or **off**. A stored **choice** says which; with no choice the **default** holds, and the default is off. So no batch makes a report for a Customer until a person has turned that report on for that Customer. The default is one value in Domain. A choice outlives a change of the default: when a later decision turns a report on by default, a Customer it was turned off for stays off. A report made by an event has a choice only when its event side reads one. The advice document does not: it is made for every Customer of a Tenant that has the grant ([advice-document.md](advice-document.md) R8; accepted and landed 2026-12-23). A report that takes a batch has a choice only when its batch side reads one: the Fund Tax Statement does not ([fund-tax-statements.md](fund-tax-statements.md) R18; accepted 2026-12-28, landed 2026-12-28). |
| R32 | **Read and written.** `GET /users/customers/{id}/automatic-reports` takes `reports.customer.read` with the scope of a Customer-scoped report (reports R8): a TenantAdmin for any Customer of the Tenant, an Adviser for an assigned Customer, a Customer for themselves; any other id → 404. It returns one item per report that is active, granted to the Tenant and takes a batch or is made by an event ([trade-confirmation.md](trade-confirmation.md) R28; accepted 2026-12-09, landed 2026-12-09), ordered by name: `reportId`, `reportName`, `enabled` (on or off, by R31) and `chosen` (`true` when a choice is stored). `PUT /users/customers/{id}/automatic-reports/{reportId}` with `{ "enabled": true }` or `false` takes `reports.tenant.create`, so only a TenantAdmin writes it; it stores the choice and answers 204, also when the stored choice already has that value. No `enabled`, or one that is no boolean → 400 `errors.enabled`. A Customer of another Tenant or a missing one, and a report that is unknown, not active, not granted, or neither takes a batch nor is made by an event → 404. A choice is stored whatever the status of the Customer. Nothing removes a choice. A report made by an event whose event side reads no choice is not in the list, and the `PUT` with its id → 404 ([advice-document.md](advice-document.md) R8; accepted and landed 2026-12-23). A report whose batch side reads no choice is not in the list, and the `PUT` with its id → 404 ([fund-tax-statements.md](fund-tax-statements.md) R18; accepted 2026-12-28, landed 2026-12-28). |
| R33 | **When it counts.** A choice is read when a batch starts (R7, R9). Turning a report on adds the Customer to no batch that has started, and turning it off removes them from none and stops no execution. It changes nothing that a person asks for by name: a request for one Customer and a schedule for one Customer do not read it (R2). Revoking the grant of the report leaves the choices as they are, as it leaves the schedules. |
| R34 | **Adviser Portal, the Customer page.** The Reports tab of a Customer gains a section "Automatic reports", after Reports and before Schedules, from the read of R32, shown when it has at least one item: one row per report with its name, "Made for this customer when the firm makes it for its customers.", and a switch with the label "On" or "Off". A TenantAdmin changes the switch, which sends the PUT; a failure is shown at the row and the switch goes back. For an Adviser the switch is shown and cannot be changed, with "Set by an administrator of the firm." The Customer Portal shows nothing of it. The row of a report made by an event has its own sentence in place of that one ([trade-confirmation.md](trade-confirmation.md) R32; accepted 2026-12-09, landed 2026-12-09). |
| R35 | **Later reports follow it.** A report that the platform makes for a Customer by an event, or by any other instruction that does not name the Customer, reads the same choices by its own spec, with the same default. The first is the trade confirmation (roadmap RP4): a confirmation is made for a fill when the report is on for its Customer at the moment the event of the fill is handled ([trade-confirmation.md](trade-confirmation.md) R10, R28, R29; accepted 2026-12-09, landed 2026-12-09). The rule is about volume: a report of this kind is made again and again without anyone asking, so it is made for the Customers a person chose. A report that is made once for something a person did for one Customer is not of this kind. The advice document is made once for each advice record that a person gave, and reads no choice ([advice-document.md](advice-document.md) R8; accepted and landed 2026-12-23). The Fund Tax Statement is made once a year for each person the fund taxed, and reads no choice ([fund-tax-statements.md](fund-tax-statements.md) R18; accepted 2026-12-28, landed 2026-12-28). |
| R36 | **The rich seed.** After its Custodial accounts exist, the rich seed turns `customer-statement` on for one Customer, the Customer of its first Custodial account (rich-demo-seed R19), and stores one schedule of the Customer Statement for every Customer with `LastQuarter`, on the 3rd at 09:00 UTC, active, both as the demo TenantAdmin through the commands. A database the rich seed has already run on gets neither: a person turns the report on in the portal. `TestSeed` and `webapi --seed-demo` do not change. |

Policies: none added.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `ReportBatch` | entity (new) | Tenant, report, parameters snapshot, trigger kind, the person or the schedule, `StartedAt`, the failure of its start. `Queue` creates it; `MarkStarted`, `FailStart`, `ClearStartFailure` |
| `ReportBatchItem` | entity (new) | Batch, Customer, the execution it names now. `Create`; `Replace(execution)` for a retry |
| `ReportBatchStatus` | enum (new) | `Queued`, `Running`, `Completed`, `CompletedWithFailures`, `Failed`, with the one function that reads it from the batch and the counts (R11). No clock, no store |
| `CustomerAutomaticReport` | entity (new) | Tenant, Customer, report, `Enabled`. One per Customer and report; `Set(enabled)` |
| `AutomaticReports.DefaultEnabled` | constant (new) | `false` (R31). `AutomaticReports.IsOn(choice)` gives the choice, or the default when there is none |
| `ReportSchedule` | entity (changed) | Gains `EveryCustomer`, set when it is created and never changed |
| `ReportExecution` | entity (changed) | Gains `FailureKind` (`Refused`, `Faulted`, or none). `Fail` takes the kind |
| `Report`, `TenantReport` | entity | Unchanged |

Invariants:

- A batch has at most one item per Customer, and an execution is named by at most one item.
- An item, its batch, its Customer and its execution are of one Tenant.
- The Customers of a batch are fixed when it starts.
- A Customer and a report have at most one choice. With no choice the report is off.
- No batch makes an execution for a Customer the report is off for when it starts.
- A batch has a schedule if and only if its trigger kind is `Scheduled`, and a person if and only if it is `Manual`.
- An execution has a failure kind only when it is `Failed`.
- The counts of a batch add up to its number of items.

Domain events:

- None.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `ReportBatches` | add. `Id`, `PublicId`, `TenantId`, `ReportId`, `ScheduleId NULL`, `TriggerKind nvarchar(20)`, `ParametersJson nvarchar(max)`, `TriggeredByUserId NULL`, `StartedAt NULL`, `StartFailedAt NULL`, `StartError nvarchar(2000) NULL`. RowVersion + audit | `PublicId` unique. Unique `(TenantId, Id)`. FK `ReportId` → `Reports`; `(TenantId, ScheduleId)` → `ReportSchedules`; `(TenantId, TriggeredByUserId)` → `Users`. CHECK `TriggerKind` in `Manual`, `Scheduled`; CHECK a schedule if and only if `Scheduled`, and a person if and only if `Manual`; CHECK a start failure only while `StartedAt` is null. Index `(TenantId, Created)` |
| `ReportBatchItems` | add. `Id bigint`, `TenantId`, `BatchId`, `CustomerId`, `ExecutionId` | Unique `(BatchId, CustomerId)`. Unique `(ExecutionId)`. FK `(TenantId, BatchId)` → `ReportBatches`; `(TenantId, CustomerId)` → `Users`; `(TenantId, ExecutionId)` → `ReportExecutions`. No FK cascades |
| `CustomerAutomaticReports` | add. `Id`, `TenantId`, `CustomerId`, `ReportId`, `Enabled bit NOT NULL`. RowVersion + audit. No row means the default | Unique `(TenantId, CustomerId, ReportId)`. FK `(TenantId, CustomerId)` → `Users`; `ReportId` → `Reports`. No FK cascades |
| `ReportSchedules` | alter. Add `EveryCustomer bit NOT NULL DEFAULT 0`. Existing rows are for one Customer | — |
| `ReportExecutions` | alter. Add `FailureKind nvarchar(20) NULL`. Existing rows get `NULL` | CHECK `FailureKind` in `Refused`, `Faulted`; CHECK a failure kind only when `Status` is `Failed`. Unique `(TenantId, Id)` when the table has none, for the composite key of the items |

Script: `database/schema/0077_report_batches.sql`, or the next free number when it is built.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Port | `IBatchReportRequests` (new, beside `IScheduledReportRequests`) | — | The batch side of a report's request side. `BindBatch(parameters, today)` → the snapshot of a batch (R5). `BindBatchSchedule(parameters)` → the stored parameters of a schedule for every Customer (R18). `BatchRunSnapshot(scheduleParameters, runDay)` → the snapshot of the batch of a run (R21). `ExecutionSnapshot(batchSnapshot, customerId)` → the snapshot of one execution (R8). It reads no store |
| Service | `CustomerStatementReportRequests`, `CustomerPerformanceReportRequests` (changed) | — | Each becomes `IBatchReportRequests`, with its binder. A request and a schedule for one Customer do not change |
| Service | `BatchCustomers` (new) | The Customers of a Tenant for a report and two days | R7. One query over the Customers, their choices for the report, their Custodial accounts and the account closures. It names the Tenant itself, so that a `worker` job can call it |
| Query | `GetCustomerAutomaticReports` (new) | list | R32: the scope of a Customer-scoped report; the reports that are active, granted and take a batch |
| Command | `SetCustomerAutomaticReport` (new) | — | R32: `reports.tenant.create`; stores or changes the choice |
| Seed | The rich seed (changed) | — | R36 |
| Command | `RequestReportBatch` (new) | batch id | R1, R4, R5, R6; stores the batch and queues its job |
| Command | `RetryReportBatch` (new) | — | R1, R13 |
| Query | `GetReportBatches`, `GetReportBatch`, `GetReportBatchItems` (new) | paged / item / paged | R1, R11, R16, R23–R25 |
| Internal | `ReportBatchRunner.RunAsync(batchId)` (new) | — | R9, R10, R12: the start, then each execution through the generation of `ReportJob.Execute` |
| Internal | The batch job (new, `worker`) | — | Holds the lock of its batch while `ReportBatchRunner` runs (R10: one job per batch), as the feed jobs hold their run lock. No automatic Hangfire retry |
| Internal | `ReportJob.RunScheduled` (changed) | — | R21: for a schedule for every Customer it stores a batch and queues the batch job; for any other schedule it is the job of today |
| Internal | `ReportJob.Execute` (changed) | — | R15: stores the failure kind with the message |
| Command | `CreateReportSchedule`, `UpdateReportSchedule`, `DisableReportSchedule` (changed) | — | R18, R19 |
| Query | `GetReportSchedules` (changed) | — | R20: `everyCustomer` on the item and as a filter; a schedule for every Customer for a TenantAdmin only |
| Query | `GetReports` (changed) | — | R4: `everyCustomer` on the item, from the registry |
| Port | `IReportScheduler` (changed) | — | Gains `EnqueueBatch(batchId)` |
| Command | `RequestReport`; Query `GetReportExecutions`, `GetReportExecution`, `DownloadReportResult` | — | No change |

Where each rule lives:

| Rule | Where |
| --- | --- |
| The parameters of a batch and of its schedule (R5, R18) | The binder of each report, through `IBatchReportRequests` |
| Which Customers (R7) | `BatchCustomers` |
| On or off, and the default (R31) | `AutomaticReports.IsOn` in Domain, called by `BatchCustomers` and by the read of R32 |
| The start, the order, the resume (R8–R10, R12) | `ReportBatchRunner` |
| The status and the counts (R11) | `ReportBatchStatus` in Domain, called by the three reads and by `RetryReportBatch` |
| Who may, and the 404s (R1, R4) | The commands and the queries |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| POST | `/reports/batches` | `reports.tenant.create` | 202 `{ "id" }`, the id of the batch | 400 / 401 / 403 / 404 |
| GET | `/reports/batches` | `reports.tenant.read` | 200 list envelope (R23) | 400 / 401 / 403 |
| GET | `/reports/batches/{id}` | `reports.tenant.read` | 200 item (R24) | 401 / 403 / 404 |
| GET | `/reports/batches/{id}/items` | `reports.tenant.read` | 200 list envelope (R25) | 400 / 401 / 403 / 404 |
| POST | `/reports/batches/{id}/retry` | `reports.tenant.create` | 202, no body (R13) | 400 / 401 / 403 / 404 |
| GET | `/users/customers/{id}/automatic-reports` | `reports.customer.read`, in the Customer's scope | 200 array (R32) | 401 / 403 / 404 |
| PUT | `/users/customers/{id}/automatic-reports/{reportId}` | `reports.tenant.create` | 204 (R32) | 400 / 401 / 403 / 404 |
| POST | `/reports/schedules` | by report scope; with `everyCustomer` `true` also `reports.tenant.create` | 201 `{ "id" }` (R18) | 400 / 403 / 404 |
| PUT | `/reports/schedules/{id}` | as the stored schedule | 204 (R19) | 400 / 403 / 404 / 409 |
| POST | `/reports/schedules/{id}/disable` | as the stored schedule | 204 (R19) | 403 / 404 |
| GET | `/reports/schedules` | unchanged | 200. Each item has `everyCustomer`; optional `everyCustomer` filter (R20) | 400 / 401 / 403 |
| GET | `/reports` | unchanged | 200. Each item has `everyCustomer` (R4) | unchanged |
| POST | `/reports/request`; GET `/reports/executions`, `/reports/executions/{id}`, `/reports/executions/{id}/download` | unchanged | unchanged | unchanged |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20 max 100.

Both BFFs proxy the prefixes `/reports` and `/users` already. The Customer Portal calls none of the new routes.

### 8.1 Bodies

`POST /reports/batches`, the statements of the fourth quarter of 2026:

```json
{
  "reportId": "9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77",
  "parameters": {
    "from": "2026-10-01",
    "to": "2026-12-31"
  }
}
```

The batch of §1.1 after its first run, as `GET /reports/batches/{id}` and as an item of `GET /reports/batches`:

```json
{
  "id": "uuid",
  "reportId": "9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77",
  "reportName": "Customer Statement",
  "parameters": { "from": "2026-10-01", "to": "2026-12-31" },
  "triggerKind": "Scheduled",
  "triggeredBy": null,
  "scheduleId": "uuid",
  "created": "2027-01-03T09:00:02Z",
  "startedAt": "2027-01-03T09:00:03Z",
  "status": "CompletedWithFailures",
  "customers": 4,
  "queued": 0,
  "running": 0,
  "succeeded": 3,
  "failed": 1
}
```

Two items of `GET /reports/batches/{id}/items`:

```json
{
  "items": [
    {
      "customerId": "uuid",
      "customerName": "A Customer",
      "executionId": "uuid",
      "status": "Succeeded",
      "failureKind": null,
      "failureReason": null
    },
    {
      "customerId": "uuid",
      "customerName": "D Customer",
      "executionId": "uuid",
      "status": "Failed",
      "failureKind": "Refused",
      "failureReason": "A return can be read only up to the last day the Customer is valued for."
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 4
}
```

A schedule for every Customer is the body of §1.1. As an item of `GET /reports/schedules`:

```json
{
  "id": "uuid",
  "reportId": "9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77",
  "reportName": "Customer Statement",
  "everyCustomer": true,
  "parameters": { "period": "LastQuarter" },
  "cron": "0 9 3 1,4,7,10 *",
  "isActive": true,
  "rowVersion": "base64"
}
```

The automatic reports of a Customer, `GET /users/customers/{id}/automatic-reports`, after the Customer Statement was turned on:

```json
[
  { "reportId": "9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77", "reportName": "Customer Statement", "enabled": true, "chosen": true },
  { "reportId": "2c8f5a36-9e1d-4b74-8a63-1f5d9c2e7b66", "reportName": "Performance Report", "enabled": false, "chosen": false }
]
```

`PUT /users/customers/{id}/automatic-reports/{reportId}` sends `{ "enabled": true }`.

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`). No `code` or `target` of [api-design.md](../api-design.md) §4.1 is added.

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| An Adviser, a Customer or a SystemAdmin on a batch route | 403 |
| An Adviser on a schedule verb with `everyCustomer` `true`, or on a stored schedule for every Customer | 403 |
| A batch of another Tenant; an unknown batch id | 404, not 403 |
| A report that is unknown, not active, not granted, without the trigger, or with no batch side | 404 |
| No `from` or `to` on a batch | 400 `errors.from` / `errors.to` |
| `to` or `from` after the last final day; `from` after `to`; more than 3,660 days | 400 `errors.to` / `errors.from`, with the messages of the report's own request |
| `customerId` on a batch | 400 `errors.customerId`, `A batch names no customer.` |
| `period` on a batch | 400 `errors.period`, `period is for a schedule.` |
| An unknown field; a value of the wrong type | 400 `errors.parameters` |
| No ended valuation run of the Tenant through `to` | 400 `errors.to`, `The accounts of the firm are not valued through {to} yet.` |
| Retry of a batch that is `Queued` or `Running` | 400 `errors.Status`, `The batch is still running.` |
| Retry of a batch that is `Completed` | 400 `errors.Status`, `No report of this batch failed.` |
| Retry when the report is not active or not granted | 400 `errors.Status`, `The report of this batch is no longer available.` |
| A schedule for every Customer with `customerId` | 400 `errors.customerId`, `A schedule for every customer names no customer.` |
| A schedule for every Customer with no `period`; with `from` or `to`; with a wrong name | 400 `errors.period` |
| A PUT that changes `everyCustomer` | 400 `errors.everyCustomer`, `A schedule stays for one customer or for every customer.` |
| `status` of the items that is no status; `everyCustomer` of the schedule list that is no boolean | 400 |
| An Adviser or a Customer on the PUT of an automatic report | 403 |
| The automatic reports of a Customer of another Tenant, of an unassigned Customer for an Adviser, of another Customer for a Customer; a missing id | 404 |
| The PUT for a report that is unknown, not active, not granted or takes no batch | 404 |
| The PUT with no `enabled`, or one that is no boolean | 400 `errors.enabled` |

A Customer whose report cannot be made is not an error of the batch: the batch is accepted, that execution is `Failed`, and the item says why (R8, R16). A batch that no Customer has the report turned on for is not an error either: it is stored with no item and is `Completed`.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

| Portal | Where | Change |
| --- | --- | --- |
| Adviser Portal | `/reports`, Reports tab, TenantAdmin | The reports that take a batch, and the batch form (R26, R27). Contract: adviser-portal-reports D121 |
| Adviser Portal | `/reports/schedules`, TenantAdmin | The schedules for every Customer and their form (R28). Contract: D122 |
| Adviser Portal | `/reports/batches`, TenantAdmin | The tab "Batches" (R29). Contract: D123 |
| Adviser Portal | `/reports/batches/:id`, TenantAdmin | The page of a batch (R30). Contract: D124 |
| Adviser Portal | Customer page, Reports tab | The section "Automatic reports" (R34). Contract: D125. The execution of a batch is in the Customer's History like any other |
| Customer Portal | — | None |
| Back Office | — | None |

### 9.1 Seeds and hosting

- No change to `webapi --seed-demo` or `TestSeed`: no report is added, so the grants are the seven of today.
- The rich seed turns the Customer Statement on for one Customer and stores one schedule for every Customer (R36). A new demo database then makes one statement after each quarter by itself, and no more. The rich seed runs once per database, so the demo on the VPS gets it only when a person turns the report on and stores the schedule in the portal.
- The script of §6 runs with the schema applicator on the next start of `webapi` or `worker`. Every stored schedule is for one Customer, no stored execution has a failure kind, and no Customer has a choice, so every report is off for everyone.
- No setting, no queue and no AppHost resource. The batch job runs on the queue `reports`, which `worker` serves today.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4. The feature partition is `Reports`.

| Project | Where | Assert |
| --- | --- | --- |
| Domain.UnitTests | `Entities/ReportBatchTests`, `Reports/ReportBatchStatusTests` | R11: each status from the start state and the counts, a batch with no item, the counts adding up; R12: a start failure and its clearing; `EveryCustomer` on a schedule is kept by `Revise`; `Fail` with each kind, and no kind on an execution that is not `Failed` (R15) |
| Application.UnitTests | `Reports/CustomerStatement/`, `Reports/CustomerPerformance/` (the binder tests) | R5, R18: the parameters of a batch and each 400 with its message; the snapshot of a batch, of its schedule, of a run and of one execution; `customerId` and `period` refused on a batch; a request and a schedule for one Customer unchanged |
| Domain.UnitTests | `Reports/AutomaticReportsTests` | R31: no choice is off; a choice of on and of off; the choice wins over the default |
| Application.FunctionalTests | `Reports/Batches/BatchCustomersTests` | R7: the eight Customers of §1.1; with no choice stored nobody is in; a Customer turned on and off again is not in; the choice of another report does not count; a disabled Customer is in; an account closed on `from` and one opened on `to` are in; an account made Custodial after the period |
| Application.FunctionalTests | `Reports/Batches/CustomerAutomaticReportsTests` | R32, R33: the read lists the reports that take a batch, all off at first; the PUT turns one on and the read shows `enabled` and `chosen`; a second PUT with the same value is 204; each 400 and 404; an Adviser reads an assigned Customer and gets 403 on the PUT and 404 on an unassigned one; a Customer reads their own; the two-tenant fixture: another Tenant's Customer → 404 on both routes; a request and a schedule for one Customer are made with the report off; turning it on after a batch has started adds no item |
| Application.FunctionalTests | `Reports/Batches/RequestReportBatchTests` | R1, R4–R6: 202 and the stored batch; each 400 of §8.2 with its message; the refusal of R6 with a fixed clock, and its acceptance after a run; a report with no batch side, not granted, not active → 404; no Bearer → 401 not 302; an Adviser, a Customer and a SystemAdmin → 403 |
| Application.FunctionalTests | `Reports/Batches/RunReportBatchTests` | R8–R12: one execution per Customer with the snapshot and the trigger of a request; a second run of the job stores nothing; the job resumes after an execution left `Running`; one failed execution does not stop the others; a start that fails leaves no execution and the status `Failed`; a batch with no Customer is `Completed`; each execution is seen by its Customer and by the assigned Adviser, and downloads; the generation writes nothing but files and statuses |
| Application.FunctionalTests | `Reports/Batches/GetReportBatchesTests` | R11, R16, R23–R25: the item and the counts at each moment of §1.1; the filters; the reason of a `Refused` item and none for a `Faulted` one; the two-tenant fixture: another Tenant's batch → 404 on the three `{id}` routes and on retry, it is not in the list, and a batch of one Tenant makes no execution for a Customer of the other |
| Application.FunctionalTests | `Reports/Batches/RetryReportBatchTests` | R13: a new execution for each failed item, `Manual`, the caller; the failed execution unchanged and still in the Customer's History; the item names the new one; each 400 with its message; a `Failed` batch starts again; no Customer is added |
| Application.FunctionalTests | `Reports/Batches/ScheduleEveryCustomerTests` | R18–R22: 201 and the item of the list; each 400; an Adviser → 403 on create, update and disable; the list of an Adviser has none; the filter; `customerId` leaves them off; a run with a fixed clock makes a batch with the dates of the quarter, `Scheduled`, and its executions; a run on the 1st makes a batch whose executions are `Failed` with their reason; a schedule for one Customer runs as before |
| Application.FunctionalTests | `Reports/` (the existing tests of `ReportJob`) | R15: `Refused` for a refusal and `Faulted` for an exception, for a request by hand too |
| Infrastructure.IntegrationTests | All of it (the change touches `database/schema/`); `AppliedSchema/ReportBatchesSchemaTests` | The two tables with their keys and CHECKs, the tenant composite keys, the two columns and their defaults on rows that exist; the batch job in the tenant scope, and a second job for one batch ending at once |
| Where the rich seed is tested (rich-demo-seed §10) | The rich seed tests | R36: one choice, on, for the Customer of the first Custodial account; one schedule for every Customer; a second run adds neither |
| Adviser Portal | Customer page tests | R34: the section and its rows; a TenantAdmin's switch sends the PUT; an Adviser's switch cannot be changed; no section when the read is empty |
| Adviser Portal | `features/reports/` | R26–R30: a TenantAdmin sees the two reports with "Every customer" and an Adviser does not; the batch form sends `from` and `to` to `/reports/batches`; the batch under the form and its polling; the schedule form sends `everyCustomer` and `period`; the tab "Batches" for a TenantAdmin only; the page of a batch with its counts, the filter, the reason, "Retry failed" and "Start again", and a 400 at the button |

No Simulator.Tests: the simulator does not change. The new functional fixtures are `[Parallelizable]`.

Not asserted by a test: how long a batch takes. Before the slice landed, a batch of the Customer Statement was run by hand on a rich-seed database, for the two Customers it was turned on for: the batch job took 3.1 seconds in the Hangfire dashboard (0.3 seconds in the queue before it), so about 1.5 seconds per statement, the start of the batch included. A batch of 500 Customers then takes about 13 minutes on one worker, which point 9 accepts.

---

## 11. Locked in this spec

No new ADR. The batch job follows [ADR 0017](../adr/0017-background-worker.md): one `worker`, one more job on the queue `reports`.

| Item | Lock |
| --- | --- |
| The record | `ReportBatch` with one `ReportBatchItem` per Customer; an execution does not name its batch |
| Who | A TenantAdmin, by the Tenant policies of reports. No new permission |
| Reports | `customer-statement` and `customer-performance` |
| Parameters | `{ from, to }`, both required, on a batch; `{ period }` on a schedule for every Customer |
| Customers | Those the report is turned on for and who have a Custodial account expected on a day of the period, fixed at the start |
| Automatic reports | A choice per Customer and report, on or off; with none, off. Written by a TenantAdmin |
| Executions | One per Customer, the record of a request; no check against a Customer at the start |
| The job | One per batch, one report after another |
| Status | Read from the executions, not stored |
| Retry | By a person; a new execution for each failed item |
| The reason | The message of a refusal, on the items of a batch only |
| A schedule for every Customer | `everyCustomer` on the schedule, set once |
| Script | One: three tables, two columns |
| Permissions, problem codes, events, catalog rows, settings, queues | None |

### Decided

- **A report is made for a Customer by a batch only when it is turned on for that Customer, and it is off by default** (R7, R31; the user, 2026-12-08). The reason is volume: a schedule for every Customer makes a file per Customer per period for as long as it runs, and the platform has no production use that needs that yet. The default becomes on when it has. Until then one Customer with a report turned on is enough to show the function. The same holds for every later report that the platform makes in numbers without anyone asking, the trade confirmation first (R35). Points 20 to 23 are how this spec wrote the decision down.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty-three were confirmed as recommended on 2026-12-08.

1. **A batch is a record of its own, with one execution per Customer** (R3, R8; roadmap Q6). Recommended: as the roadmap. One row to keep and one place to read whether a period's reports were made. Alternative: the platform makes one schedule per Customer, which leaves hundreds of rows to change and no record of a period.
2. **The name "report batch"** (R3). Recommended: the glossary has "Migration batch" for a set made by one instruction, and "run" already means a valuation run, an interest run, an execution in the portal and the run day of a schedule. Alternative: "report run".
3. **A TenantAdmin only, by the Tenant policies** (R1). Recommended: the roadmap calls it "one instruction of a TenantAdmin", and the two policies exist. An Adviser keeps a request and a schedule per Customer. Alternative: an Adviser may make a batch for their own Customers, which needs a second selection rule and a rule for who sees whose batch.
4. **Two reports now: the Customer Statement and the Performance Report. The two tax reports later** (R4; roadmap RP3 "Also decide"). Recommended: the instruction names the report, as the roadmap asks, and a report joins by getting a batch side. The two reports of a period share one rule for who is in a batch. Who should get a FIF Report or an income summary is a tax question: a FIF Report for every Customer puts one in front of a Customer who holds no foreign share, and choosing only those with something to report needs the tax year read of each Customer before the batch starts. The roadmap recommends all four at once; this narrows it. Alternative: the two tax reports in this slice, for every Customer with an account, or for those whose tax year read has a row.
5. **Both dates are required on a batch, for the Performance Report too** (R5). Recommended: a batch names its period, so every Customer's report covers the same days and the selection of R7 has two dates to work with. A request for one Customer keeps its optional dates. Alternative: optional dates, with "the first day" and "the last valued day" of each Customer.
6. **The Customers: the report turned on, and a Custodial account expected on a day of the period, whatever the status of the Customer, fixed at the start** (R7; roadmap RP3 "Also decide"). Recommended: of the Customers a person chose (Decided, above), it is the set the report has something to say for, and it is one query. A disabled Customer is in: the firm still held their assets, and staff can read the file. Alternative: only Customers who can sign in; or every Customer, with a failed execution for each one who has no Custodial account.
7. **No check against a Customer at the start; a report that cannot be made is a failed execution with its reason** (R8). Recommended: it is what a scheduled run does today, and it keeps the start to one query and one transaction. The reason is on the item (R16). Alternative: check each Customer at the start with `CustomerPerformance.PeriodAsync` and store a "skipped" item with the refusal, which is a third outcome and several queries per Customer.
8. **A batch by hand is refused when the Tenant is not valued through its last day** (R6). Recommended: the last final day moves at 00:00 UTC and the valuation run stores it at 13:00 UTC. In those hours, which are the afternoon in New Zealand, the form offers a quarter that no Customer can be read for yet. One check of the valuation runs turns hundreds of failed executions into one message at the form. Alternative: no check, as for a schedule.
9. **One job per batch, one report after another** (R10; roadmap RP3 "how the worker spreads the jobs"). Recommended: it does not spread them. A batch takes one worker, so everything else `worker` does goes on beside it, and no setting, queue or second Hangfire server is needed. A job that is run twice makes nothing twice, because there is no second job per execution to lose or repeat. The cost is time: a batch of 500 takes 500 times one report. Alternative: one Hangfire job per execution on a queue of its own, served by a second Hangfire server in `worker` with a small fixed number of workers; faster, with a setting, and with a gap between storing the executions and queueing their jobs that needs a rule.
10. **The status and the counts are read, not stored** (R11). Recommended: a stored count would be written by every execution that ends. A read counts at most one row per Customer of one batch. Alternative: counts on the batch row.
11. **A retry is asked for by a person, makes a new execution, and only when nothing of the batch is running** (R13). Recommended: an execution that has ended does not change (report-schedule-period R19), so the failed one stays as a record, and a second job never meets a first one. The Customers stay those of the start. Alternative: the platform tries a failed report again by itself; or a retry puts the failed execution back to `Queued`.
12. **The failure kind, and the reason on a batch item only** (R15–R17). Recommended: a TenantAdmin who sees "9 failed" needs to know whether to wait for a valuation, to look at a ledger, or to call the operator. A refusal is worded by the platform for a caller, so it can be shown; the message of an exception cannot. One column tells them apart. This answers, for one route, the open point "Showing why an execution failed" of report-schedule-period. Alternative: no reason, and a retry in the dark; or the stored message as it is, exceptions included, since only a TenantAdmin reads a batch.
13. **`everyCustomer` on the schedule, beside `parameters`** (R18). Recommended: the cron, the recurring job, the edit, the disable and what a revoked grant does are those of a schedule, and the roadmap lists "schedules" under what RP3 amends. The flag is beside the parameters because it says for whom, which the pipeline checks once for every report, not what, which each report binds. Alternative: a resource of its own, `/reports/batch-schedules`, with its own table and cron handling; or a value inside `parameters` that each binder has to know.
14. **A schedule for every Customer is listed for a TenantAdmin only, and does not look at schedules for one Customer** (R14, R20). Recommended: it is the firm's. A Customer with their own schedule who also has the report turned on gets two reports of a quarter, which harms nothing; an Adviser sees on the Customer page whether the report is on (R34). Alternative: show the schedule itself, read only, on every Customer page; or leave a Customer who has their own schedule out of a batch.
15. **A second batch of the same period is allowed** (R14). Recommended: as two requests by hand. The form disables its button while a request is in flight and then shows the batch. Alternative: refuse a batch while one of the same report and period has not ended.
16. **A scheduled batch that comes too early is made, and fails** (R21). Recommended: the rule of report-schedule-period for one Customer (point 11 there): a failed execution is a record that the run happened and why. One retry makes them all once the days are stored. Alternative: the job checks R6 and makes no batch, which leaves no trace of the run.
17. **The portal work is in this spec and in adviser-portal-reports, with no portal spec of its own** (§4.6; roadmap Q15). Recommended: a tab and one page, beside the three tabs that file owns. Alternative: `adviser-portal/adviser-portal-report-batches.md`.
18. **The rich seed turns the Customer Statement on for one Customer and stores one schedule** (R36; roadmap P10). Recommended: a new demo database then shows the function by itself, with one statement per quarter, which is the volume the decision above asks for. A database that exists is not touched. Alternative: no seed change, and a person turns the report on in the portal; or `TestSeed` does the same in Development.
19. **The last period of a Customer who leaves is not made here** (§2 Out; roadmap F2). Recommended: that Customer is in the batch of the period they left in, and their statement ends each account on the day it was closed (customer-statement R12). A statement made on the day of the closure needs a rule for when a Customer stops being a client, and belongs with F1. Alternative: a trigger on the last account closure, in this slice.

20. **A choice per Customer and per report, stored as on or off, with a default** (R31). Recommended: per report, because a quarterly statement and a confirmation for every trade differ a hundred times in volume, and a firm may want one and not the other. Stored as on or off, and not as a row that means on, so that turning the default on later is a change of one value and no stored choice changes its meaning. Alternative: one switch per Customer for every automatic report; or a row only for "on", which has to be turned round when the default changes.
21. **A batch by hand follows the choices too** (R7). Recommended: one rule for who is in a batch, however it was started. A batch by hand is then "make now what the schedule would make", and it cannot make hundreds of files on a platform where one Customer was chosen. A person who wants the report of a Customer it is off for asks for it by name. Alternative: only a schedule reads the choices, and a batch by hand is for every Customer with an account, since a person asked for it.
22. **A TenantAdmin writes a choice; an Adviser and the Customer read it** (R32, R34). Recommended: a batch is the firm's instruction, so who is in it is the firm's decision, and the policy exists. An Adviser sees the switch, so they know whether a schedule of their own would double the firm's. Alternative: an Adviser writes it for an assigned Customer; or the Customer turns it on for themselves, which belongs with how a Customer receives reports (roadmap F1).
23. **The default is one value in code, off, with no setting** (R31). Recommended: nobody needs to change it yet, and where it will be set, for the platform or per Tenant, is better decided when a firm needs it. The stored choices do not depend on that. Alternative: a setting per Tenant now, written by a SystemAdmin with the tenant configuration.

Two glossary terms are new: **Report batch** and **Automatic report**, in [glossary.md](../glossary.md).

### Found while writing

- **A schedule names one Customer in three places.** The binder of each Customer-scoped report requires `customerId`; a schedule is shown to an Adviser by the `customerId` in its parameters; and `PrepareScheduledRunAsync` gives the recurring job one run. A schedule for every Customer changes all three, so it gets its own members on the request side and is not a schedule with an empty `customerId`.
- **The reason of a failure cannot be told from a fault.** `ReportExecution.ErrorMessage` holds the messages of a refusal or the message of an exception, with nothing to tell which. R15 adds the kind.
- **A TenantAdmin has no list of the Customer-scoped executions of the firm.** The History of `/reports` reads the scopes `Book` and `Tenant`; the executions of a Customer-scoped report are on each Customer page. So the executions of a batch do not fill a page that exists, and without the page of a batch nobody could see them together.
- **`GET /reports/executions` and `GET /reports/schedules` read every row of the Tenant, then filter and page in memory.** Both handlers load the rows of the Tenant and the advisers of every Customer before they apply the caller's visibility. A batch each quarter adds one execution per Customer per quarter to that read. Not changed here: the new reads of §4.5 page in SQL. Paging the two existing lists in SQL is a change of its own.
- **Two jobs for one execution can leave a `Succeeded` execution with no file.** Read in `ReportJob.Execute`, not reproduced: when a second job for the same execution saves after the first, its save fails on the row version, the failure path deletes the file both wrote, and the row stays `Succeeded`. Nothing queues an execution twice today, short of Hangfire running a job again that is still alive. The batch job is built so that it does not: one job per batch, held by a lock (R10). Reported, not fixed.
- **Every report job shares the queue `reports` and the one Hangfire server of `worker`.** There is no limit on how many reports run at once other than the workers of that server. One job per batch keeps a batch to one of them (point 9).
- **The valuation of a day is stored thirteen hours after the day becomes the last final day.** The clock checks of a request pass from 00:00 UTC; the day is stored at 13:00 UTC (valuation-run R4, R14). A request for one Customer is caught by the check against the Customer (customer-statement R6). A batch has no such check per Customer, which is why R6 exists.
- **Regulation 229Q(2)(b) gives 20 working days** (roadmap §2). A schedule on the 3rd leaves the time for a retry. The platform does not say that a batch is late, or that a period has no batch: that is roadmap F1.
- **A Customer who leaves gets a last statement with the batch of that period**, and none after it (§1.1, Customer C). It is made after the period has ended, not on the day they left (roadmap F2).
- **adviser-portal-reports still says the Customer has no portal client** ("Current slice", Out, and the role matrix), which [customer-portal.md](../customer-portal/customer-portal.md) replaced. Not changed here.
- **"Every customer" is no longer every Customer.** The flag `everyCustomer` and the words "for every Customer" in this spec mean every Customer the batch applies to (R7). The pages say "Customers who have it on". The flag keeps its name: with the default turned on one day, it is close to what it says.
- **With the report off for everyone, a schedule for every Customer makes an empty batch each period.** It is stored, has no item and is `Completed`. That is the record that the schedule ran and found nobody.
- **The time of one statement was not known when the spec was written.** It was measured before the landing: about 1.5 seconds (§10).

### Found while building

- **The Reports tab of a TenantAdmin now reads `GET /reports?scope=Customer`** (R26). An older portal test said that `/reports` never reads the customer scope; it now says what D121 asks.
- **A start that fails is recorded in a scope of its own.** The executions and items of the start are not saved, so the batch's failure (R12) is written by a second unit of work, after the first is dropped.
- **A test host that resolves the Hangfire scheduler sets Hangfire's global storage** for the tests that run after it. The integration test of the batch job replaces the scheduler, which it does not need.
- **The demo database the rich seed had already filled got neither the automatic report nor the schedule** (R36). The run of §10 turned the statement on by hand, on the Customer page.

Still open, not this slice:

- Delivery, the notice to a Customer, the record of how a Customer receives reports, and a list of reports that are due (roadmap F1)
- The report of a Customer's last period, made on the day they stop being a client (roadmap F2)
- A batch of the two tax reports, and who is in it
- A report turned on by default, where that is set, and turning a report on for many Customers at once
- A list of the Customers a report is turned on for
- Reports made by an event other than the trade confirmation, behind the same choices. The trade confirmation is [trade-confirmation.md](trade-confirmation.md) (accepted 2026-12-09, landed 2026-12-09)
- A batch for one Adviser's Customers or for a chosen set
- More than one report of a batch at a time
- The reason of a failure on the lists of executions, and for a Customer
- A notice that a batch has failures, on the Dashboard or elsewhere
- One file of all the reports of a batch
- The lists of executions and of schedules paged in SQL
- The guard of `ReportJob.Execute` against a second job for the same execution

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-08), except the rows marked "with the code", which changed at the landing (2026-12-09). Each changed rule now says that it landed.

| Doc | Change |
| --- | --- |
| [reports-roadmap.md](../roadmaps/reports-roadmap.md) | §9 row 3: accepted. §8: Q6 confirmed, with the rule ids. RP3: its spec and what it decided beyond its lines, the two tax reports left out and the automatic reports among them. P11 and RP4: the rule ids of the automatic reports. §1.2: the row "A schedule names one Customer". F1 and F2: what a batch gives them |
| [reports.md](reports.md) | Intro and §1: the report batch. §2: In. R3 and R8: a TenantAdmin may also target the Customers a report is turned on for, by a batch. A new rule R19, the report batch, and a new rule R20, the automatic reports of a Customer, that point here. §5, §6: the two entities, the two tables and the two columns. §7 and §7.1: the batch side of the registry, the commands and the queries, the batch job; step 6: a schedule for every Customer makes a batch. §8, §8.1: the five routes; `everyCustomer` on a schedule item and on a report item. §12: "Schedules" and "Triggers in phase". "Still open": overlapping runs. History row |
| [report-schedule-period.md](report-schedule-period.md) | R24: the failure kind is stored with the message. §2 Out and "Still open": "One instruction for every Customer" is this spec; "Showing why an execution failed" is answered for a batch item. History row |
| [customer-statement.md](customer-statement.md) | R3 and §2 Out: a statement for every Customer is a report batch. "Still open": the line goes. History row |
| [performance-report.md](performance-report.md) | R8: the report takes a batch, with two required dates. History row |
| [customer-performance.md](customer-performance.md) | R3: the Customers of a batch count the same accounts on the same days. History row |
| [valuation-run.md](valuation-run.md) | R13: a batch by hand reads the through date of the runs that have ended (R6 here). History row |
| [adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md) | Routes: `/reports/batches` and `/reports/batches/:id`. API calls: the five batch routes, the two `everyCustomer` reads and the two routes of the automatic reports. Role matrix: a batch, and the switch of an automatic report. A new section "Report batches" with D121 to D125 and its tests; D125 is the section "Automatic reports" of the Customer page. Page structure: the fourth tab. "Still open". History row |
| [adviser-portal-page-structure.md](../adviser-portal/adviser-portal-page-structure.md) | PS19, PS25: a fourth tab on `/reports` for a TenantAdmin, and "Every customer" in the column **For** |
| [customer-portal.md](../customer-portal/customer-portal.md) | None. Checked at acceptance (2026-12-08): a Customer's History lists executions and knows no batch, and no page shows an automatic report |
| [customers.md](customers.md) | The two routes under `/users/customers/{id}/automatic-reports` point here. History row |
| [rich-demo-seed.md](rich-demo-seed.md) | A new rule R31: one automatic report and one schedule for every Customer (R36 here). History row. With the code: §9 and §10 |
| [api-design.md](../api-design.md) | §7.8: the five batch routes, `everyCustomer` on a schedule and on a report item, the 400 cases. §7.4: the two routes of the automatic reports. Change log |
| [domain-model.md](../domain-model.md) | `ReportBatch`, `ReportBatchItem`, `ReportBatchStatus`; `CustomerAutomaticReport` and the default; `EveryCustomer`; `FailureKind`. Change log |
| [database-design.md](../database-design.md) | The script; the three tables; the two columns. Change log |
| [architecture.md](../architecture.md) | §9: the batch side of a report's folder, and the batch job among the jobs of `worker` |
| [glossary.md](../glossary.md) | "Report batch" and "Automatic report": accepted. "ReportSchedule": for one Customer or for every Customer. "Migration batch": not a report batch |
| [features/README.md](README.md), [future-plans.md](../future-plans.md) §10, [README.md](../README.md), [index.md](../index.md) | Status: RP3 accepted. "Current work" of the README names this spec |
| [function-plan.md](../function-plan.md) §6 | With the code: a report for every Customer, by hand or on a schedule |

---

## 13. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| Script (§6) | `database/schema/0077_report_batches.sql`; EF `ReportBatchConfiguration.cs`, `ReportBatchItemConfiguration.cs`, `CustomerAutomaticReportConfiguration.cs` | `tests/Infrastructure.IntegrationTests/AppliedSchema/ReportBatchesSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs`, `ReportsSchemaTests.cs` |
| Failure kind (R15) | `src/Domain/Entities/ReportExecution.cs`, `src/Domain/Reports/ReportFailureKinds.cs`, `src/Application/Reports/ReportJob.cs` | `tests/Domain.UnitTests/Entities/ReportExecutionTests.cs`; functional `Reports/CustomerStatement/GenerateCustomerStatementTests.cs`, `Reports/CustomerPerformance/RunScheduledCustomerPerformanceTests.cs` |
| Batch, item, status (R3, R11, R12) | `src/Domain/Entities/ReportBatch.cs`, `ReportBatchItem.cs`, `src/Domain/Reports/ReportBatchStatus.cs` | `tests/Domain.UnitTests/Entities/ReportBatchTests.cs`, `Reports/ReportBatchStatusTests.cs` |
| Parameters and batch side (R4, R5, R8, R18, R21) | `src/Application/Reports/ReportBatchParameters.cs`, `IReportRequests.cs` (`IBatchReportRequests`), the two `*ReportRequests.cs` | `tests/Application.UnitTests/Reports/ReportBatchParametersTests.cs`; functional `Reports/Batches/PerformanceReportBatchTests.cs` |
| Automatic reports (R31–R33) | `src/Domain/Entities/CustomerAutomaticReport.cs`, `src/Domain/Reports/AutomaticReports.cs`; `Reports/Queries/GetCustomerAutomaticReports`, `Reports/Commands/SetCustomerAutomaticReport`; `src/Web/Endpoints/Customers.cs` | `tests/Domain.UnitTests/Reports/AutomaticReportsTests.cs`; functional `Reports/Batches/CustomerAutomaticReportsTests.cs` |
| Customers of a batch (R7) | `src/Application/Reports/BatchCustomers.cs` | functional `Reports/Batches/BatchCustomersTests.cs` |
| Request, job, reads, retry (R1, R6, R8–R14, R16, R23–R25) | `Reports/Commands/RequestReportBatch`, `RetryReportBatch`; `Reports/Queries/GetReportBatches`; `src/Application/Reports/ReportBatchRunner.cs`; `src/Infrastructure/Reports/ReportBatchJob.cs`, `HangfireReportScheduler.cs`; `src/Web/Endpoints/Reports.cs` | functional `Reports/Batches/RequestReportBatchTests.cs`, `RunReportBatchTests.cs`, `GetReportBatchesTests.cs`, `RetryReportBatchTests.cs` (world `BatchWorld.cs`, calls `BatchHttp.cs`); integration `AppliedSchema/ReportBatchJobTests.cs`, `Reports/HangfireReportSchedulerTests.cs` |
| Schedule for every Customer (R18–R22) | `CreateReportSchedule`, `UpdateReportSchedule`, `DisableReportSchedule`, `GetReportSchedules`, `ReportScheduleRules.cs`, `ReportJob.RunScheduled` | functional `Reports/Batches/ScheduleEveryCustomerTests.cs` |
| Rich seed (R36) | `src/Infrastructure/Data/RichSeeding/RichSeedFirmWork.cs` | `tests/Application.FunctionalTests/RichSeed/RichSeedFirmWorkChecks.cs` (whole run and ShowcaseSeed) |
| Adviser Portal (R26–R30, R34) | `src/AdviserPortal/src/features/reports/CustomerAutomaticReports.tsx`, `ReportBatchGenerate.tsx`, `ReportBatches.tsx`, `ReportSchedules.tsx`, `ReportsPage.tsx`, `reportCatalog.ts`, `reportLabels.ts`, `reportsApi.ts`; `src/components/ui/switch.tsx`; `src/app/router.tsx` | `src/features/reports/ReportsPage.test.tsx` (D121–D124), `src/features/customers/CustomerDetailPage.test.tsx` (D125), `src/app/router.test.tsx` |

---

## 14. History

What changed in this file after it was accepted. The text of each change is in git.

| Date | With | Change here |
| --- | --- | --- |
| 2027-01-01 | [adviser-portal-fund-tax-statements.md](../adviser-portal/adviser-portal-fund-tax-statements.md) | R4, R26, R29, R30: the pages of the Adviser Portal that ask for a batch of a tax year and show it. No other rule changed. Accepted, landed 2027-01-01 |
| 2026-12-28 | [fund-tax-statements.md](fund-tax-statements.md) | R4 to R7, R18, R31, R32, R35: a batch with a tax year, for its own Customers, that reads no choice and has no schedule. No rule of the two reports with a period changed. Accepted 2026-12-28, landed 2026-12-28 |
| 2026-12-23 | [advice-document.md](advice-document.md) | Landed as written. No rule changed |
| 2026-12-23 | [advice-document.md](advice-document.md) | R31, R32, R35: a report made by an event has a choice only when its event side reads one; the advice document reads none. No rule of a batch changed. Accepted, not landed |
| 2026-12-09 | [trade-confirmation.md](trade-confirmation.md) | §2 Out, R31, R32, R34, R35, "Still open": a report made by an event has a choice too; the trade confirmation is the first. Accepted, not landed |
