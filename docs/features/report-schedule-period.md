---
title: "A period in a report schedule"
status: accepted
language: en
owner: ""
created: 2026-12-08
last_updated: 2026-12-17
related:
  - ../roadmaps/reports-roadmap.md
  - ../roadmaps/performance-roadmap.md
  - ../future-plans.md
  - reports.md
  - performance-report.md
  - customer-performance.md
  - valuation-history.md
  - valuation-run.md
  - backdated-entries.md
  - outside-date-booking.md
  - rich-demo-seed.md
  - ../adviser-portal/adviser-portal-reports.md
  - ../customer-portal/customer-portal.md
  - ../fixes/utc-instants.md
  - ../adr/0017-background-worker.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
---

# A period in a report schedule

Item **RP1** of [reports-roadmap.md](../roadmaps/reports-roadmap.md), step 1 of its §9. It answers the roadmap's **Q1**, and it closes two open points: "A relative date in a report schedule" ([valuation-history.md](valuation-history.md), "Still open") and "A schedule, with a relative date" ([performance-report.md](performance-report.md), "Still open").

A report schedule stores fixed parameters, and each run of it stores the same parameters on its execution ([reports.md](reports.md) §7.1, step 6). So a schedule cannot say "the last quarter". A scheduled Customer Transactions Report makes the report of the same two dates on every run. The Performance Report has no schedule at all, for that reason (performance-report R8). The Adviser Balances Report on a schedule can only be the report of now (valuation-history R20).

This slice lets a schedule name a **schedule period** in place of dates: the last month, quarter, half year or year. When the recurring job fires, the period becomes two dates in the stored parameters of the execution, so an execution made by a schedule is the same record as one asked for by hand. Three reports that exist take it, so that the change is proved before the Customer statement (roadmap RP2) needs it.

New: the parameter `period` on a schedule of three reports; `SchedulePeriod` in Domain; a schedule side for the Performance Report; one script that lets its catalog row be scheduled; the period form of a schedule in the Adviser Portal. Changed: a run stores the snapshot its report gives it, not the schedule's parameters; `to` of the Customer Transactions Report becomes the last day of the report (R12); a refusal at the job stores its own message (R24). No route, table, column, permission, problem code, domain event, port, job or setting.

**Status is `accepted` (2026-12-08), landed 2026-12-08.** The seventeen points of §11 were confirmed as recommended on 2026-12-08. The docs listed in §12 were changed with the acceptance; those that change with the code were changed when it landed.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| What a schedule can report | Fixed parameters: two fixed dates, or now | Also a schedule period: the calendar month, quarter, half year or year before the day it runs (R3, R4) |
| What a run stores on its execution | The schedule's parameters, as they are | The snapshot of the run: two dates in place of `period` (R17) |
| A schedule of the Customer Transactions Report | `from` and `to`, the same on every run | `period`, or `from` and `to` as before (R11) |
| `to` of the Customer Transactions Report | The day after the last day reported | The last day reported (R12) |
| A schedule of the Performance Report | 404 | `period` (R13, R14) |
| A schedule of the Adviser Balances Report | The balances when it runs | Also the balances at the end of a schedule period (R15) |
| A run before its period can be read | — | The execution is `Failed` (R21, R22) |
| What a refusal at the job stores | The fixed text `One or more validation failures have occurred.` | The message of the refusal (R24) |
| A request by hand | Dates | Dates. `period` is refused (R8) |
| The schedule form of the Adviser Portal | From and To; daily, weekly or on the 1st of a month | "Period" and a day from the 3rd on (R25–R28) |

The rule that distinguishes this slice: the name lives on the schedule and the dates live on the execution. An execution never knows that its dates came from a name, so the generator, the list of executions, the download and the History of both portals need no second form, and the same parameters still give the same figures (roadmap P7).

### 1.1 Worked examples

All days are UTC days.

**Example 1: which days a schedule period covers** (R4).

| Run day | `LastMonth` | `LastQuarter` | `LastHalfYear` | `LastYear` |
| --- | --- | --- | --- | --- |
| 2027-01-03 | 2026-12-01 to 2026-12-31 | 2026-10-01 to 2026-12-31 | 2026-07-01 to 2026-12-31 | 2026-01-01 to 2026-12-31 |
| 2027-03-31 | 2027-02-01 to 2027-02-28 | 2026-10-01 to 2026-12-31 | 2026-07-01 to 2026-12-31 | 2026-01-01 to 2026-12-31 |
| 2027-04-01 | 2027-03-01 to 2027-03-31 | 2027-01-01 to 2027-03-31 | 2026-07-01 to 2026-12-31 | 2026-01-01 to 2026-12-31 |
| 2027-07-03 | 2027-06-01 to 2027-06-30 | 2027-04-01 to 2027-06-30 | 2027-01-01 to 2027-06-30 | 2026-01-01 to 2026-12-31 |
| 2028-03-01 | 2028-02-01 to 2028-02-29 | 2027-10-01 to 2027-12-31 | 2027-07-01 to 2027-12-31 | 2027-01-01 to 2027-12-31 |

The period that holds the run day is never reported: on 31 March the last month is February.

**Example 2: one schedule, one run.** A Performance Report schedule of one Customer, stored as `{ "customerId": "…", "period": "LastQuarter" }` with the cron `0 9 3 1,4,7,10 *` (09:00 UTC on the 3rd of January, April, July and October).

| Moment | What happens |
| --- | --- |
| 2027-01-02 13:00 | The valuation run stores 2026-12-31, the last final day of that moment (valuation-run R4, R14) |
| 2027-01-03 09:00 | The recurring job fires. The run day is 2027-01-03, so `LastQuarter` is 2026-10-01 to 2026-12-31. The job stores an execution with `{ "customerId": "…", "from": "2026-10-01", "to": "2026-12-31" }`, trigger `Scheduled`, and queues it |
| A moment later | The generator reads the performance of those two dates, as for a request by hand. `Succeeded` |
| 2027-04-03 09:00 | The same schedule makes the report of 2027-01-01 to 2027-03-31 |

The Customer finds each report on the Reports page of the Customer Portal, in the list of their own executions, with its two dates.

**Example 3: a run that comes too early** (R21). The same report with `LastMonth` and the cron `0 9 1 * *`, the "Monthly" choice of the form of today.

| Run | Period | What the generator finds | Result, with the stored reason (R24) |
| --- | --- | --- | --- |
| 2027-02-01 09:00 | 2027-01-01 to 2027-01-31 | The last final day is 2027-01-30 | `Failed`: `to must be on or before 2027-01-30, the last day whose prices are final.` |
| The same schedule on the 2nd, 09:00 | The same | The last final day is 2027-01-31, and the valuation run that stores it starts at 13:00 | `Failed`: `A return can be read only up to the last day the Customer is valued for.` |
| The same schedule on the 3rd, 09:00 | The same | 2027-01-31 is stored | `Succeeded` |

A Customer Transactions Report with the same period and the cron of the first row is made on the 1st: it reads the ledger and no valuation (R23).

**Example 4: `to` of the Customer Transactions Report** (R12). A Customer has one Transaction, booked at 2026-12-31T02:00:00Z.

| `from` | `to` | Today | After this slice |
| --- | --- | --- | --- |
| 2026-12-01 | 2026-12-31 | Not listed | Listed |
| 2026-12-31 | 2026-12-31 | Not listed; no Transaction can be | Listed |
| 2026-12-01 | 2027-01-01 | Listed | Listed, with the Transactions of 1 January |

---

## 2. Scope

**In**

- Domain: `SchedulePeriod` with its four values, and the one function that turns a period and a run day into a first and a last day.
- Application: `period` on a schedule of `customer-transactions`, `customer-performance` and `adviser-balances`; the refusal of `period` on a request by hand; the snapshot of a run; a schedule side for the Performance Report; `to` of the Customer Transactions Report as its last day; the check of `date` in the generator of the Adviser Balances Report; the stored reason of a refusal at the job.
- Database: one script that adds `"scheduled"` to the allowed triggers of `customer-performance`.
- HTTP: no route. `parameters.period` on `POST /reports/schedules` and `PUT /reports/schedules/{id}`, and in the items of `GET /reports/schedules`.
- Adviser Portal: the schedule forms of the three reports, the Frequency and the Parameters cells of the table of schedules.
- Tests: the unit, functional and integration tests of §10, with the cross-tenant 404 of a Performance Report schedule.

**Out**

- A request by hand that names a period. The forms keep their own choices (performance-report R37), which count from the last final day and not from the run day.
- A period that is not a calendar period before the run day: the last 12 months, this year so far, the last week, a number of days.
- A tax year as a schedule period. The FIF Report and the Tax Year Income Summary stay manual only (fif-report R4, income-summary R17).
- A period cut in New Zealand time (roadmap P8, Q2).
- One instruction for every Customer (roadmap RP3). It is the report batch of [report-batches.md](report-batches.md) (accepted 2026-12-08, landed 2026-12-09); a schedule of this spec names one Customer (reports R8).
- The Customer statement and the reports of the firm (roadmap RP2, RP5, RP6). Each takes the period by this spec when it is written. The Customer statement does: a schedule of it takes `customerId` and `period` ([customer-statement.md](customer-statement.md) R8, landed 2026-12-08).
- A second try of a run that failed, and a run made up for a day the `worker` was down.
- Showing why an execution failed. The reason is stored (R24) and no route of this spec returns it; the items of a report batch return the message of a refusal ([report-batches.md](report-batches.md) R16).
- A schedule in the Customer Portal. A Customer has none (reports R5).
- The Bank Reconciliation Report. It prints one stored run and has no period.
- A time zone for the cron. It stays UTC (adviser-portal-reports, "Cron presets").
- A schedule with a period in the rich seed (point 17).

---

## 3. Stories

1. As an Adviser I schedule the Performance Report of a Customer for each quarter, once, so that the Customer finds a new report on their Reports page after every quarter without anyone asking.
2. As an Adviser I schedule the Customer Transactions Report for each month, and each run lists the month before it, not the same two dates again.
3. As a TenantAdmin I schedule the Adviser Balances Report of an Adviser for the end of each quarter, so that the firm keeps the balances of every quarter end.
4. As a Customer I find a scheduled report in my list with its two dates, like one I asked for.
5. As the platform, when a schedule fires before its period can be read, I record a failed execution with the reason, and I make no report of other days in its place.
6. As an auditor I read an execution and its file, and the two dates on the execution say which days the file covers, whenever I read them.

---

## 4. Rules

### 4.1 Access, and what stays

| ID | Rule |
| --- | --- |
| R1 | Who may create, change, disable and list a schedule does not change (reports R3–R8, R18). Missing or dead Bearer → 401, never 302. A Customer → 403 on every schedule verb. An Adviser names an assigned Customer, or themself on a Book-scoped report; a Customer or an Adviser of another Tenant → 404, not 403. Ids are PublicId. This slice adds no route, no policy and no problem code. |
| R2 | A schedule whose stored parameters have no `period` runs as it does today: each run stores the schedule's parameters on its execution. No stored schedule and no stored execution is changed by this slice. |

### 4.2 The schedule period

| ID | Rule |
| --- | --- |
| R3 | **Schedule period.** A schedule may name, in `parameters.period`, one of four periods: `LastMonth`, `LastQuarter`, `LastHalfYear`, `LastYear`. The value is a JSON string with exactly that spelling. |
| R4 | **The days of a period.** A schedule period is the latest whole calendar period that ended before the **run day**. `LastMonth`: the calendar month before the month of the run day. `LastQuarter`: the calendar quarter before the quarter of the run day; the quarters start on 1 January, 1 April, 1 July and 1 October. `LastHalfYear`: the half year before the half year of the run day; the half years start on 1 January and 1 July. `LastYear`: the calendar year before the year of the run day. The result is a first day and a last day, both in the period (§1.1, example 1). |
| R5 | **The run day** is the platform's UTC date at the moment the recurring job creates the execution (R17), read from the platform's clock. It is not the day the cron named: a job that fires late, after the `worker` was down, takes the day it runs on. |
| R6 | **UTC days.** The days of a period are UTC days, as the days of the stored valuations (account-valuation R2) and of the two reports are (reports §9.1, customer-performance R5). The cron of a schedule is read in UTC, unchanged. |
| R7 | **One function.** The days of R4 are worked out in one place, in Domain, from the period and the run day. It reads no clock and no store. Every report that takes a schedule period calls it. |

### 4.3 The parameters

| ID | Rule |
| --- | --- |
| R8 | **A schedule only.** `period` is a parameter of `POST /reports/schedules` and `PUT /reports/schedules/{id}`. On `POST /reports/request`, for the three reports of §4.4, `period` → 400 `errors.period`, `period is for a schedule.` A request by hand names its dates. |
| R9 | **The value.** A `period` that is a string and none of the four names → 400 `errors.period`, `period must be LastMonth, LastQuarter, LastHalfYear or LastYear.` A `period` of another JSON type → 400 `errors.parameters`, `parameters are not valid.`, as for any field of the wrong type (reports §6.2). |
| R10 | **The snapshot of a schedule.** The stored parameters of a schedule keep `period` as it was sent, and no date beside it. `GET /reports/schedules` returns it in `parameters`. The snapshot writes `period` only when it was sent, so the snapshot of a schedule without one is unchanged. |

### 4.4 The three reports

| ID | Rule |
| --- | --- |
| R11 | **Customer Transactions Report, the schedule.** A schedule takes `customerId`, the optional `includeClosedAccounts`, and either `period` or both `from` and `to`. `period` with `from` or `to` → 400 `errors.period`, `Send period, or from and to, not both.` With neither, the answer is the one of today: 400 `errors.from`, `from is required.` A schedule with two dates is stored and runs as today (R2). |
| R12 | **Customer Transactions Report, `to`.** `to` is the last day of the report. A Transaction is listed when the UTC date of its `bookedAt` is on or after `from` and on or before `to`: `from` at 00:00 UTC ≤ `bookedAt` < 00:00 UTC of the day after `to`. It holds for a request by hand, for a schedule with two dates and for a run of a schedule period. A report with `from` equal to `to` lists the Transactions of that one day. This changes reports §9.1, which ends the report at 00:00 UTC of `to` (§1.1, example 4). The header of the PDF prints `From` and `To` as before. |
| R13 | **Performance Report, the catalog.** `customer-performance` allows `manual` and `scheduled`. The script of §6 adds `"scheduled"`. The report gets a schedule side, so `POST /reports/schedules` for it is no longer a 404 (this changes performance-report R8). It stays one Customer per schedule, and it has no event trigger. |
| R14 | **Performance Report, the schedule.** A schedule takes `customerId` and `period`, both required. No `period` → 400 `errors.period`, `period is required.` `from` or `to` on a schedule → 400 `errors.period`, `A schedule of this report takes period, not from and to.` After the scope check of reports R8, so that a caller who may not read the Customer gets 404 and learns nothing, a Customer with no Custodial account → 400 `errors.customerId`, with the message of performance-report R11 (`A performance report is made for a customer with an account held on the platform.`). A Customer whose accounts are not valued yet is accepted: the first run after the accounts are valued makes the first report. A request by hand is unchanged: `from` and `to`, optional (performance-report R9). |
| R15 | **Adviser Balances Report, the schedule.** A schedule may send `period` beside `adviserId` and `includeClosedAccounts`. Each run is then the report of the end of the last day of the period, the report with `date` of valuation-history R16–R19. `period` with `includeClosedAccounts` `true` → 400 `errors.includeClosedAccounts`, with the message of valuation-history R16. `date` on a schedule stays refused: 400 `errors.date`, `A schedule names no date. Send period for the balances at the end of a period.` (this changes the message of valuation-history R20). A schedule without `period` reports the balances at the time it runs, as today. |
| R16 | **The other reports.** `bank-reconciliation`, `customer-fif` and `customer-income-summary` do not know `period`, as today. On `customer-fif` and `customer-income-summary` it is an unknown field (400 `errors.parameters`, `unknown field.`). The binder of `bank-reconciliation` answers every field it does not know with 400 `errors.parameters`, `parameters are not valid.`, and `period` too. A later report that covers a period takes `period` by the rules of §4.2, §4.3 and §4.5, in its own spec. The first is the Customer statement ([customer-statement.md](customer-statement.md) R8, landed 2026-12-08). The second is the Funds Under Management Report, a Tenant-scoped report whose schedule takes `period` alone ([funds-under-management-report.md](funds-under-management-report.md) R26; accepted 2026-12-10, landed 2026-12-10). The third is the Fee Income Report, a Tenant-scoped report whose schedule takes `period` alone ([fee-income-report.md](fee-income-report.md) R26; accepted 2026-12-10, landed 2026-12-10). The Custodian Reconciliation Report is a report of a run and not of a period: `custodian-reconciliation` does not know `period` either, and answers as `bank-reconciliation` does: 400 `errors.parameters`, `parameters are not valid.` ([custodian-reconciliation-report.md](custodian-reconciliation-report.md) R3, R5; accepted 2026-12-11, landed 2026-12-11). The Due Diligence Register is of the moment it is made, with counts of a year that ends on `to`: `due-diligence-register` does not know `period` either, and answers 400 `errors.parameters`, `parameters are not valid.` ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R34, R35; accepted 2026-12-16, landed 2026-12-17). |

### 4.5 The run

| ID | Rule |
| --- | --- |
| R17 | **Two dates on the execution.** When the recurring job fires for a schedule whose stored parameters have `period`, and the checks of today pass (the schedule is active, the report is active, granted and allows `scheduled`, the Customer or the Adviser still exists: reports §7.1 step 6), the report's schedule side works out the days of the period from the run day (R4, R5) and gives the job the parameter snapshot of the execution. The snapshot has the shape of a request by hand, with no `period`: for `customer-transactions`, `{ customerId, from, to, includeClosedAccounts }` with `from` the first day and `to` the last day; for `customer-performance`, `{ customerId, from, to }` likewise; for `adviser-balances`, `{ adviserId, includeClosedAccounts: false, date }` with `date` the last day, and `asOf` set as today. The job stores the execution with that snapshot, `TriggerKind` `Scheduled` and its schedule, and queues it. |
| R18 | **The execution does not know the name.** The generator, `GET /reports/executions`, the download and the History of both portals read the execution's snapshot, which has dates. No field of an execution says that its dates came from a schedule period; its schedule is its `ScheduleId`, as today. |
| R19 | **Each run by itself.** Every run works out its days again. A change of the `period` or of the cron of a schedule changes later runs only; an execution keeps its dates. A failed run is not tried again, and the next run covers the next period; a person who wants the report of a failed period asks for it by hand with the two dates. The server does not compare the cron with the period: a daily cron with `LastMonth` makes the report of the same month every day (overlapping runs are allowed: reports §12). The form keeps the two together (R26). |
| R20 | **Repeatable.** An execution made by a schedule and a request by hand with the same two dates are bound, generated and stored alike. What a later run of the same dates can differ in is what the report's own spec says (performance-report R15, valuation-history R20), and for the Customer Transactions Report R23. |

### 4.6 A period that cannot be read

| ID | Rule |
| --- | --- |
| R21 | **Performance Report.** The job checks nothing about the period. The generator binds the execution with the clock of its moment and reads the period, as it does for a request by hand (performance-report R10, R12). When the last day of the period is after the last final day, or after the day the Customer is valued through, or the Customer has no performance to read, the execution is `Failed` and no file is written (§1.1, example 3). A period that starts before the Customer's first day is not refused: the read takes it from the first day (customer-performance R5). |
| R22 | **Adviser Balances Report.** The generator refuses a `date` after the last final day of the moment it runs: the execution is `Failed` with `A report for a past date can be made up to the day before yesterday (UTC).` A request by hand is never refused by this check, because its `date` was checked at the request and the last final day only moves forward. A day that is final and not stored yet is reported as today: "Not valued yet" (valuation-history R17). |
| R23 | **Customer Transactions Report.** A run does not wait for the last final day. The report reads the ledger as it stands when the job runs. A Transaction booked into the period after that ([backdated-entries.md](backdated-entries.md), [outside-date-booking.md](outside-date-booking.md)) is in no file already made. |
| R24 | **The reason is stored, and not shown.** When a generator ends with a refusal, a validation failure of a binder or of a read, the `ErrorMessage` of the execution is the messages of that refusal, joined by a space. Today it is the fixed text `One or more validation failures have occurred.`, whatever was refused. It holds for every report and every trigger. Any other failure stores its message as today. No route returns `ErrorMessage` (reports §8.1), unchanged: the History shows the status `Failed`. A `Failed` execution also stores a failure kind, `Refused` for a refusal and `Faulted` for anything else, and the item of a report batch returns the message of a refusal ([report-batches.md](report-batches.md) R15, R16; accepted 2026-12-08, landed 2026-12-09). |

### 4.7 The Adviser Portal

The page contract is [adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md), a new row D119 (§12). The Customer Portal does not change: a Customer has no schedule, and a scheduled execution is in their History with its two dates like any other.

| ID | Rule |
| --- | --- |
| R25 | **The period form of a schedule.** On the Customer page, the schedule form of `customer-transactions` and of `customer-performance` has no From and no To. It has a select "Period" with "Last month" (selected), "Last quarter", "Last half year" and "Last year", sent as `parameters.period`. Under it: "Each run covers the calendar {month, quarter, half year, year} before the day it runs. Days are UTC days." The other fields of the report stay (Include closed accounts for `customer-transactions`). |
| R26 | **When it runs.** In the period form the select "Frequency" is replaced by a select "Run on day", 3 to 28, with 3 selected, and the time input stays. The cron follows the period: `{minute} {hour} {day} * *` for a month, `{minute} {hour} {day} 1,4,7,10 *` for a quarter, `{minute} {hour} {day} 1,7 *` for a half year, `{minute} {hour} {day} 1 *` for a year. Under the select: "The day of the month after the period ends. A period can be reported from the 3rd day, when its prices are final." The help text on UTC stays. |
| R27 | **Offered and edited.** "New schedule" offers the Performance Report by the rule of today, because its `allowedTriggers` now has `"scheduled"`. Edit of a schedule with `period` opens the form with its values; a day outside 3 to 28 is shown as 3. Edit of a Customer Transactions schedule that has two dates opens the period form with "Last month" selected and the line "This schedule reports {from} to {to} on every run. Saving replaces the dates with the period." The form sends no `from` and no `to`. |
| R28 | **Adviser Balances.** On `/reports`, the schedule form of `adviser-balances` gains a select "Balances": "At the time it runs" (selected), "At the end of last month", "At the end of last quarter", "At the end of last half year", "At the end of last year". The first sends no `period`, and the form is the one of today. Any other sends `period`, replaces "Frequency" by "Run on day" as R26, and unchecks and disables "Include closed accounts" with the sentence of D110. |
| R29 | **The table of schedules.** Frequency reads "day {day} of each month at {time}", "day {day} of each quarter at {time}", "day {day} of each half year at {time}" or "day {day} of each year at {time}" for the four crons of R26; the texts of today stay for the others. Parameters reads "Last month", "Last quarter", "Last half year" or "Last year" for a Customer-scoped schedule with `period`, and "At the end of last month" and so on for `adviser-balances`. |
| R30 | **A 400** on a schedule is shown at the form with the server's message, as today (adviser-portal-reports R10). |

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `SchedulePeriod` | enum (new) | `LastMonth`, `LastQuarter`, `LastHalfYear`, `LastYear` |
| `SchedulePeriods.Resolve(period, runDay)` | function (new) | R4: the first and the last day. No clock, no store |
| `ReportSchedule`, `ReportExecution` | entity | Unchanged |

Invariants:

- A schedule period is a whole calendar period and ends before the run day.
- An execution holds dates and never a schedule period.

Domain events:

- None.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `Reports` | The row `customer-performance`: `AllowedTriggers` becomes `["manual","scheduled"]`, only when it still reads `["manual"]`. A row that a SystemAdmin has changed is left as it is | — |
| `ReportSchedules` | none. `ParametersJson` may hold `period` | — |
| `ReportExecutions` | none | — |

Script: `database/schema/0074_performance_report_scheduled.sql`, or the next free number when it is built.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Port | `IScheduledReportRequests.PrepareScheduledRunAsync` (changed) | The run with the parameter snapshot of its execution and its `asOf`, or none | R17. `ScheduledRun` gains the snapshot. A report with no `period` in the stored parameters returns them as they are (R2) |
| Internal | `ReportJob.RunScheduled` (changed) | — | Stores the snapshot of the run on the execution, not the schedule's parameters. It still names no report code |
| Internal | `ReportJob.Execute` (changed) | — | R24: a validation failure is stored as its messages |
| Internal | Customer Transactions binder (changed) | Binding and snapshot | A request, a schedule or a stored snapshot: R8, R9, R11. The rows: R12 |
| Service | `CustomerTransactionsReportRequests` (changed) | — | The run of R17, with the platform's clock |
| Service | `CustomerPerformanceReportRequests` (changed) | — | Becomes `IScheduledReportRequests`: binds a schedule (R14), keeps a schedule inside the caller's scope and visible by its `customerId` as the Customer Transactions Report does, and prepares the run (R17) |
| Internal | Performance Report binder (changed) | Binding and snapshot | The parameters of a schedule (R14); the refusal of `period` on a request (R8) |
| Internal | Adviser Balances binder (changed) | Binding and snapshot | Its schedule mode takes `period` (R15); its request mode refuses it (R8) |
| Service | `AdviserBalancesReportRequests` (changed) | — | The run of R17 |
| Service | `AdviserBalancesReportGenerator` (changed) | — | R22 |
| Command | `CreateReportSchedule`, `UpdateReportSchedule`, `DisableReportSchedule`, `RequestReport` | — | No change. Each resolves the report's request side (reports §7.1) |
| Query | `GetReportSchedules`, `GetReportExecutions` | — | No change |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| POST | `/reports/schedules` | unchanged | 201 `{ "id" }`. `parameters.period` for the three reports (R11, R14, R15). `customer-performance` is no longer a 404 | 400 of §8.2 added |
| PUT | `/reports/schedules/{id}` | unchanged | 204. The same parameters | 400 of §8.2 added |
| GET | `/reports/schedules` | unchanged | 200. An item's `parameters` has `period` when the schedule has one (R10) | unchanged |
| POST | `/reports/request` | unchanged | unchanged | 400 `errors.period` (R8) |
| GET | `/reports/executions`, `/reports/executions/{id}` | unchanged | unchanged. A scheduled execution of a schedule period has dates in `parameters` (R17) | unchanged |

### 8.1 Bodies

A schedule of the Performance Report (`POST /reports/schedules`):

```json
{
  "reportId": "2c8f5a36-9e1d-4b74-8a63-1f5d9c2e7b66",
  "parameters": {
    "customerId": "uuid",
    "period": "LastQuarter"
  },
  "cron": "0 9 3 1,4,7,10 *",
  "isActive": true
}
```

A schedule of the Customer Transactions Report with a period:

```json
{
  "reportId": "8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f11",
  "parameters": {
    "customerId": "uuid",
    "period": "LastMonth",
    "includeClosedAccounts": false
  },
  "cron": "0 9 3 * *",
  "isActive": true
}
```

A schedule of the Adviser Balances Report for the end of each quarter, by a TenantAdmin:

```json
{
  "reportId": "5a9d3c70-2e84-4b1f-8c36-7f1e0a9d5b22",
  "parameters": {
    "adviserId": "uuid",
    "includeClosedAccounts": false,
    "period": "LastQuarter"
  },
  "cron": "0 9 3 1,4,7,10 *",
  "isActive": true
}
```

The execution that the first schedule makes on 2027-01-03, as an item of `GET /reports/executions`:

```json
{
  "id": "uuid",
  "reportId": "2c8f5a36-9e1d-4b74-8a63-1f5d9c2e7b66",
  "reportName": "Performance Report",
  "status": "Queued",
  "triggerKind": "Scheduled",
  "created": "2027-01-03T09:00:04Z",
  "parameters": {
    "customerId": "uuid",
    "from": "2026-10-01",
    "to": "2026-12-31"
  }
}
```

### 8.2 Errors

| Case | Answer |
| --- | --- |
| `period` on `POST /reports/request`, for the three reports | 400 `errors.period`, `period is for a schedule.` |
| `period` a string that is none of the four names | 400 `errors.period`, `period must be LastMonth, LastQuarter, LastHalfYear or LastYear.` |
| `period` of another JSON type | 400 `errors.parameters`, `parameters are not valid.` |
| `customer-transactions` schedule: `period` with `from` or `to` | 400 `errors.period`, `Send period, or from and to, not both.` |
| `customer-transactions` schedule: no `period`, no `from` | 400 `errors.from`, `from is required.` (unchanged) |
| `customer-performance` schedule: no `period` | 400 `errors.period`, `period is required.` |
| `customer-performance` schedule: `from` or `to` | 400 `errors.period`, `A schedule of this report takes period, not from and to.` |
| `customer-performance` schedule: a Customer with no Custodial account | 400 `errors.customerId`, `A performance report is made for a customer with an account held on the platform.` |
| `adviser-balances` schedule: `period` with `includeClosedAccounts` `true` | 400 `errors.includeClosedAccounts`, `A report for a past date includes every account that held cash or holdings on that day.` |
| `adviser-balances` schedule: `date` | 400 `errors.date`, `A schedule names no date. Send period for the balances at the end of a period.` |
| `period` on a schedule of `customer-fif` or `customer-income-summary` | 400 `errors.parameters`, `unknown field.` (unchanged) |
| `period` on a schedule of `bank-reconciliation` or `custodian-reconciliation` | 400 `errors.parameters`, `parameters are not valid.` (unchanged for `bank-reconciliation`) |
| A Customer of another Tenant, or one the Adviser is not assigned to | 404 (unchanged) |
| A Customer on a schedule verb | 403 (unchanged) |

No `code` or `target` of [api-design.md](../api-design.md) §4.1 is added. Cross-tenant or wrong-collection id → **404**, not 403.

---

## 9. UI

| Portal | Where | Change |
| --- | --- | --- |
| Adviser Portal | Customer page, Reports tab, Schedules | The period form for `customer-transactions` and `customer-performance` (R25–R27); the cells of the table (R29). Contract: adviser-portal-reports D119 |
| Adviser Portal | `/reports`, Schedules | The select "Balances" of the `adviser-balances` schedule form (R28); the cells of the table (R29) |
| Customer Portal | — | None. A scheduled execution is in the Customer's History with its dates (customer-portal C7) |
| Back Office | — | None. The catalog page shows the new allowed triggers of `customer-performance` |

### 9.1 Seeds and hosting

No change to `webapi --seed-demo`, `TestSeed` or the rich seed: the grants are the six of today, and the one schedule of the rich seed stays a report of now (rich-demo-seed §9). No setting, queue, job or AppHost resource. The script of §6 runs with the schema applicator.

---

## 10. Tests

| Project | Assert |
| --- | --- |
| Domain.UnitTests | R4: every row of example 1; the first and the last day of a month, a quarter, a half year and a year as run day; February of a leap year |
| Application.UnitTests | The Customer Transactions binder: a schedule with `period`, with two dates, with both, with neither; `period` refused on a request; a wrong name; the snapshot with and without `period` (R8–R11). The rows: example 4 (R12). The Performance Report binder: the schedule parameters and their refusals (R14). The Adviser Balances binder: `period` on a schedule, with `includeClosedAccounts` `true`, `date` on a schedule, `period` on a request (R15) |
| Application.FunctionalTests | Folder `Reports/`. Schedules: 201 with `period` for each of the three reports and the item of the list; each 400 of §8.2 with its message; a Performance Report schedule for a Customer of another Tenant → 404, for an unassigned Customer as an Adviser → 404, as a Customer → 403; the same on update; a schedule of `bank-reconciliation` unchanged. Runs, with a fixed clock: the execution of each report has the dates of the run day and `Scheduled` (R17); a second run in the next period has the next dates; a schedule without `period` stores its parameters as before (R2); a Performance Report run on the 1st → `Failed` with no file and the message of example 3 in `ErrorMessage`, on the 3rd → `Succeeded` (R21, R24); an Adviser Balances run on the 1st → `Failed` with its message (R22, R24); a Customer Transactions run on the 1st → `Succeeded` (R23). A request by hand with the dates of a scheduled execution gives the same snapshot (R20) |
| Infrastructure.IntegrationTests | The applied schema: `customer-performance` allows `manual` and `scheduled`; a row changed before the script is left alone. `ReportJob` in the tenant scope with a schedule period |
| Adviser Portal | The period form for the two Customer-scoped reports: the body with `period` and no dates, the cron of each period and day, the two lines; "New schedule" offers the Performance Report; edit of a schedule with dates shows the line of R27; the select "Balances" and the disabled checkbox; the Frequency and Parameters cells of R29 |

---

## 11. Locked in this spec

No new ADR.

| Item | Lock |
| --- | --- |
| The names | `LastMonth`, `LastQuarter`, `LastHalfYear`, `LastYear`, in `parameters.period` |
| The days | The latest whole calendar period that ended before the run day, in UTC days |
| The run day | The platform's UTC date when the job creates the execution |
| Where the name lives | On the schedule. The execution has dates only |
| Who takes it | `customer-transactions`, `customer-performance` and `adviser-balances`, on a schedule. No request by hand |
| `to` of the Customer Transactions Report | The last day reported |
| A run that cannot be read | A `Failed` execution; no second try |
| The reason of a refusal at the job | Stored as the message of the refusal; returned by no route |
| Script | One, for the allowed triggers of `customer-performance` |
| Routes, tables, columns, permissions, problem codes, events, ports, jobs, settings | None |

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All seventeen were confirmed as recommended on 2026-12-08.

1. **A name in the parameters, four names** (R3; roadmap Q1). Recommended: `period` beside the other parameters, as the roadmap recommends. The four are what a firm reports by, and a quarter and a half year are what the guide for custodians names (roadmap §2). Alternative: an offset in days, which cannot say "a month"; or a second cron for the start of the period.
2. **The calendar period before the run day, not before the last final day** (R4). Recommended: a schedule on the 1st that silently reported the month before last would be read as the report of last month. The run day gives one answer that a person can predict, and a run that comes too early fails (point 11). Alternative: the latest calendar period whose last day is on or before the last final day, as the choices of the report form count (performance-report R37). A run on the 1st then makes the report of the period before.
3. **The run day is the day the job runs, by the platform's clock** (R5). Recommended: the clock is what every other rule of a report reads, and a test sets it. Alternative: the day the cron named. The job is given only the id of its schedule today, and a delay of a day changes the period only when the run crosses the end of one.
4. **`period` on a schedule only** (R8). Recommended: a request by hand is made by a person who sees two dates, and the forms already have their own named choices, counted from the last final day. Two meanings of "last quarter" on one route would differ on the first two days of a quarter. Alternative: `POST /reports/request` takes `period` too and turns it into dates at once.
5. **The execution keeps two dates and not the name** (R17, R18). Recommended: an execution is then one kind of record, and the file, the list and an auditor's reading of it need nothing new (roadmap P7). Alternative: keep `period` beside the dates on the execution, for a History cell that says "Last quarter"; every binder that reads a snapshot would then accept a field that a request refuses.
6. **`to` of the Customer Transactions Report becomes its last day** (R12). Recommended: the report ends today at 00:00 UTC of `to`, so a report "to 31 March" leaves out 31 March, and a report of one day is always empty. With a schedule period that would show on every scheduled report: either the last day missing, or "2026-10-01 to 2027-01-01" printed for a quarter. The Performance Report and the performance read count `to` as a day in the period, and the Customer statement will list the entries of the same days. It is a change to an existing report: a request by hand with the same two dates lists one more day after it. Alternative: leave reports §9.1 as it is and let a run write `to` as the day after the last day; or fix `to` in a change of its own before this slice.
7. **A Customer Transactions schedule may keep two dates** (R11, R27). Recommended: stored schedules have them, and the API keeps taking what it took. The form offers the period only, and tells a person what an old schedule does. Alternative: refuse two dates on a new schedule, with stored ones still running; or turn the stored ones into `LastMonth` by a script.
8. **The Performance Report is scheduled by a period only, and the script adds `"scheduled"` only to a row that still reads `["manual"]`** (R13, R14, §6). Recommended: two fixed dates on a schedule make the same report again, which is why the report had no schedule (performance-report R8). A row a SystemAdmin has changed says what that person wanted. Alternative: also take two dates; or set the allowed triggers whatever the row holds.
9. **A schedule for a Customer with no Custodial account is refused, and one for a Customer not valued yet is not** (R14). Recommended: the first can never make a report, and a message at the form is better than a failed run each quarter. The second makes its first report by itself. Alternative: check only the scope at the schedule and leave everything else to the run.
10. **The Adviser Balances Report takes a schedule period as the end of its last day** (R15, R22). Recommended: it is the "relative date" that valuation-history left open, the balances of each month end or quarter end are a natural thing to keep, and the cost is one parameter in a binder that already has a schedule mode. The roadmap leaves this to the spec. Alternative: leave the report out; valuation-history "Still open" then keeps its line, and row 1 of roadmap §9 closes one point fewer.
11. **A run that cannot be read fails; it does not wait, skip or report other days** (R19, R21, R22; roadmap RP1 "Also decide"). Recommended: a failed execution is a record that the run happened and why, and the form keeps a schedule away from the first two days (R26). Alternative: the job makes no execution until the period can be read, which leaves no trace; or it schedules a second try two days later.
12. **The reason of a refusal is stored in its own words, and still not shown** (R24). Recommended: the roadmap asks that a run that comes too early "fails with the reason", and today a refusal at the job stores one fixed text for every cause, so a person with the database cannot tell a run on the 1st from a Customer with no account. Storing the message is one change in the job. Showing it is left out: any other failure stores the message of its exception, which is not worded for a reader, and a Customer sees their own executions, so a route needs a rule for which messages are safe. Alternative: leave the stored text as it is; or add a field to the execution item for the refusals the platform words itself.
13. **The Customer Transactions Report does not wait for the last final day** (R23). Recommended: it reads the ledger and no valuation, and a schedule on the 1st at 09:00 is the example of reports §8.1. Alternative: the same wait as the Performance Report, so that both reports of a period are made on the same day.
14. **The server does not tie the cron to the period; the form does** (R19, R26). Recommended: a cron and a period that do not fit make a report twice and harm nothing, and the rule to refuse them would have to read a cron. The form offers one day and one time and writes the cron that fits. Alternative: the server derives the cron from the period and a day, and a period schedule sends no `cron`.
15. **Days 3 to 28 in the form, for every report** (R26). Recommended: on the 3rd the last day of the period is stored (§1.1, example 3), and every month has a 28th. One form for the reports that need final prices and the one that does not. Alternative: days 1 to 28 for the Customer Transactions Report.
16. **Calendar half years and calendar years; no tax year** (R4; roadmap RP1 "Also decide"). Recommended: the quarters of a calendar year are also the quarters of a New Zealand tax year, so `LastQuarter` serves both. The two tax reports stay manual: a tax year is cut in New Zealand time and is asked for once. Alternative: a fifth name `LastTaxYear`; or half years that start on 1 April and 1 October.
17. **The rich seed gets no schedule with a period** (§9.1). Recommended: the rich seed runs once per database, so a new schedule would reach only new databases, and a schedule makes its first report after the next period ends. Alternative: the rich seed adds one quarterly Performance Report schedule, with a change to rich-demo-seed §9.

One glossary term is new: **Schedule period**, in [glossary.md](../glossary.md).

### Found while writing

- **`to` of the Customer Transactions Report is not in the report.** reports §9.1 says `from` ≤ `bookedAt` < `to`, and the code and its tests agree. The example of reports §7.1 and §8.1, `"from": "2026-01-01", "to": "2026-03-31"`, reads as a quarter and leaves out 31 March. The binder accepts `from` equal to `to`, which can list nothing. Point 6 changes it.
- **A refusal at the job stores no reason.** `ReportJob.Execute` stores the message of the exception, and the message of the platform's validation exception is always `One or more validation failures have occurred.` The messages of the failure are in its `Errors` and are dropped. The test of a period refused at the job (performance-report R12) asserts `Failed` and no file, not the text. R24 stores the messages.
- **A run copies the schedule's parameters.** `ReportJob.RunScheduled` stores `schedule.ParametersJson` on the execution, and `ScheduledRun` carries only `asOf`. That is why a schedule could not name a period. R17 moves the snapshot to the report's schedule side.
- **The "Monthly" choice of the form runs on the 1st.** On the 1st and the 2nd at 09:00 the last day of the month before is not stored: the valuation run stores a day two days later, at 13:00 UTC (valuation-run R4, R14). A period can be read from 13:00 on the 2nd day; the form says the 3rd.
- **The roadmap says "the schedule forms of both portals' specs".** The Customer Portal has no schedule form and gets none (customer-portal, Out). Only the Adviser Portal changes.
- **Two things are called "Last quarter".** The choice of the Performance Report form is the latest quarter whose last day is on or before the last final day (performance-report R37). The schedule period is the quarter before the run day. They name different quarters on the first two days of a quarter. The glossary entry says so.
- **reports §8.1 names two scopes for the `scope` filter** of the schedule and execution lists (`Customer` or `Book`), and the field table of §8 does the same, while R4 names three. `Tenant` is the third. Not changed here.
- **A late or backdated Transaction is not in a report already made**, whatever the trigger. With a schedule nobody looks at the day it runs, so R23 says it.

Still open, not this slice:

- A request by hand that names a period
- A period that is not a whole calendar period: the last 12 months, this year so far
- Showing why an execution failed, on the lists of executions (the items of a report batch show a refusal: report-batches R16)
- A second try of a failed run, and a run for a day the `worker` missed
- A tax year as a schedule period
- A period cut in New Zealand time
- A time zone for the cron

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-08), except the rows marked "with the code", which changed when it landed (2026-12-08). Each changed rule now says that it landed.

| Doc | Change |
| --- | --- |
| [reports-roadmap.md](../roadmaps/reports-roadmap.md) | §9 row 1: accepted. Q1: confirmed, with the rule ids. §1.2: the first row of the gaps. RP1: its spec and what it decided |
| [reports.md](reports.md) | Intro. R13: `period` on a schedule, and `to` as the last day. R14: `period` on a schedule. §2: the schedule carries parameters or a schedule period; Out: "a relative date in a schedule" points here. §6.1: `customer-performance` allows `manual` and `scheduled`. §7.1: `period` in the parameters of the three reports; `PrepareScheduledRunAsync` returns the snapshot of the run; step 6: the job stores that snapshot, and a refusal at the job stores its messages (R24). §8.1: the schedule item with `period`; the example with a period. §9.1: the filter of R12 here. §9.2: `period` in the table. §9.2d and §12: the triggers of the Performance Report. History row |
| [performance-report.md](performance-report.md) | R8: manual and scheduled, a schedule by a period, one Customer per schedule; no event trigger. R9: `period` on a schedule, refused on a request. R12: a scheduled execution, and the stored reason of a refused period. §2 Out and "Still open": the schedule is this spec. §7, §8, §8.2: the schedule is no longer a 404. History row |
| [valuation-history.md](valuation-history.md) | R16: `period` refused on a request. R20: a schedule takes `period` and no `date`, with the new message; the generator's check of R22 here. §2 Out, point 8 and "Still open": the relative date is this spec. History row |
| [customer-performance.md](customer-performance.md) | §7: the schedule side of the report as a caller of `PeriodAsync`. History row |
| [adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md) | Backend prerequisites: the triggers of the Performance Report. Out: "A relative date in a schedule" goes. Schedules: the period form. Cron presets: the four crons of R26 and their texts. A new section "A period in a schedule" with D119, and its tests. D110, D116: the schedule form. History row |
| [customer-portal.md](../customer-portal/customer-portal.md) | Performance Report: "manual only" becomes "scheduled by staff"; C88 keeps "No schedule controls". History row |
| [api-design.md](../api-design.md) | §7: `parameters.period` on a schedule; the Performance Report can be scheduled; `to` of the Customer Transactions Report. Change log |
| [domain-model.md](../domain-model.md) | `SchedulePeriod` and `SchedulePeriods.Resolve`. Change log |
| [database-design.md](../database-design.md) | The script of §6 |
| [glossary.md](../glossary.md) | "Schedule period": accepted. "ReportSchedule": parameters or a schedule period |
| [architecture.md](../architecture.md) | None. Checked at acceptance: it names no rule of a schedule's run |
| [features/README.md](README.md), [future-plans.md](../future-plans.md) §10, [README.md](../README.md) | Status: RP1 accepted. "Current work" of the README names this spec |
| [function-plan.md](../function-plan.md) §6 | With the code: the Performance Report can be scheduled; a schedule can name a period |

---

## 13. Where it lives

Landed 2026-12-08 in eight behaviours, each a red and a green commit, and one change of the form's order after it was looked at in a browser.

| Part | Code | Tests |
| --- | --- | --- |
| The days of a period (R3, R4, R7) | `src/Domain/Reports/SchedulePeriod.cs`, `SchedulePeriods.cs` | `tests/Domain.UnitTests/Reports/SchedulePeriodsTests.cs` |
| `period` and its messages (R8, R9) | `src/Application/Reports/SchedulePeriodParameter.cs` | The binder tests below |
| The snapshot of a run (R2, R17) and the stored reason (R24) | `ScheduledRun` in `src/Application/Reports/IReportRequests.cs`; `ReportJob.RunScheduled` and `ReportJob.Execute` | `Reports/RunScheduledReportTests`, `Reports/CustomerTransactions/GenerateCustomerTransactionsTests`; `tests/Infrastructure.IntegrationTests/Data/ReportJobTenantScopeTests.cs` |
| Customer Transactions Report (R11, R12, R23) | `CustomerTransactionsBinder` (`Bind`, `BindSchedule`, `RunSnapshot`), `CustomerTransactionsRows`, `CustomerTransactionsReportRequests` | Unit `CustomerTransactionsBinderTests`, `CustomerTransactionsRowsTests`; functional `CustomerTransactionsSchedulePeriodTests`, `RunScheduledCustomerTransactionsPeriodTests` |
| Performance Report (R13, R14, R21) | `database/schema/0074_performance_report_scheduled.sql`; `CustomerPerformanceBinder` (`BindSchedule`, `RunSnapshot`, `EnsureSchedulable`), `CustomerPerformanceReportRequests` as `IScheduledReportRequests` | Unit `CustomerPerformanceBinderTests`; functional `ScheduleCustomerPerformanceTests`, `RunScheduledCustomerPerformanceTests`, `RequestCustomerPerformanceTests`, `GetReportCatalogTests`; integration `AppliedSchema/ReportsSchemaTests` |
| Adviser Balances Report (R15, R22) | `AdviserBalancesBinder` (`period` in each mode, `RunSnapshot`), `AdviserBalancesReportRequests`, `AdviserBalancesReportGenerator` | Unit `AdviserBalancesBinderTests`; functional `AdviserBalancesSchedulePeriodTests`, `AdviserBalancesDateTests` |
| The shared visibility of a Customer schedule (R1) | `CustomerReportScope.IsScheduleVisible` | `ScheduleCustomerPerformanceTests` |
| Adviser Portal (R25–R30, D119) | `src/AdviserPortal/src/features/reports/ReportSchedules.tsx`, `cron.ts`, `reportLabels.ts` | `cron.test.ts`, `reportLabels.test.ts`, `ReportsPage.test.tsx`, `customers/CustomerDetailPage.test.tsx` |
| A run at a chosen moment, in tests | `tests/Application.FunctionalTests/Reports/FixedClockReportJob.cs` | — |

The Adviser Portal forms were looked at in a browser at 1,440 px in both themes, with the calls answered from fixtures, not by the backend. Full suite green before the landing: 9,938 .NET tests (Smoke.Tests not run: they need a running AppHost) and 1,953 Adviser Portal tests.

### Found while building

- **The job reads no clock.** The run day comes from the `TimeProvider` of each report's schedule side, which already read it for `asOf`. A test that names the run day builds the job with `FixedClockReportJob`: the schedule sides and generators of the catalog with a fixed clock, and the rest of the job from the test host.
- **A schedule without a period is stored as it is.** Its schedule side returns the stored JSON text (`GetRawText`), so the execution's parameters are the schedule's, byte for byte (R2), for every report, the Bank Reconciliation Report too.
- **A schedule of a report with no schedule side was listed to every Adviser.** `GET /reports/schedules` shows such a row to any caller who is not a Customer. The Performance Report now has a schedule side, and its schedules are seen as those of the Customer Transactions Report are: the visibility moved to `CustomerReportScope.IsScheduleVisible`, which both call.
- **A stored Adviser Balances schedule is bound as a snapshot.** The scope check of a stored schedule (`AdviserReportScope.EnsureSnapshotAsync`) binds its parameters in snapshot mode, so that mode takes `period` as it was stored; the run binds the same way.
- **`period` on a request of the Performance Report** was an unknown field (`parameters`, `unknown field.`); it is now refused at `period` (R8), and the test of performance-report R9 says so.
- **The functional tests keep their own copy of the catalog rows.** `FunctionalTestSetup` writes the six catalog rows after each reset, so the triggers of the script of §6 are written there too.
- **The rule of performance-report R8 had its own test**, that a schedule of the report is a 404 even after `"scheduled"` is added to the row. It was replaced by the schedule tests of R13 and R14.
- **A 400 at the schedule form was shown as "Schedules could not be loaded."** The form showed the message of an `Error`, and the portal's API layer gives a problem object, not an `Error`. The form now shows the messages of the problem (R30).
- **The form of today runs "Monthly" on the 1st** (`m h 1 * *`). The period form reads that cron as day 1 and shows it as 3 (R27); the table keeps "1st of the month" for it (R29).
- **On `/reports` the select "Balances" follows the Adviser.** A TenantAdmin picks the Adviser first, then which balances; seen in the browser look.
- **Example 3 in the functional world.** The world of customer-performance is valued from 15 June to 5 July 2026, so the three rows of example 3 are runs of `LastMonth` on 1 July (`to must be on or before 2026-06-29, …`), on 3 August (`A return can be read only up to the last day the Customer is valued for.`) and on 3 July (`Succeeded`).

---

## 14. History

What changed in this file after it landed. The text of each change is in git (`git log -p -- docs/features/report-schedule-period.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-08 | [customer-statement.md](customer-statement.md) | R16, §2 Out: the Customer statement takes a schedule period. Accepted, not landed |
| 2026-12-08 | [report-batches.md](report-batches.md) | R24: the failure kind. §2 Out and "Still open": one instruction for every Customer is the report batch; a refusal is shown on a batch item. Accepted, not landed |
| 2026-12-10 | [funds-under-management-report.md](funds-under-management-report.md) | R16: the Funds Under Management Report takes a schedule period. Accepted, not landed |
| 2026-12-10 | [fee-income-report.md](fee-income-report.md) | R16: the Fee Income Report takes a schedule period. Accepted, not landed |
| 2026-12-11 | [custodian-reconciliation-report.md](custodian-reconciliation-report.md) | R16: the Custodian Reconciliation Report takes no schedule period. Accepted, not landed |
| 2026-12-11 | — | R16, §8.2: `period` on the Bank Reconciliation Report is refused with `parameters are not valid.`, the message its binder gives; the text said `unknown field.` (custodian-reconciliation-report §11 "Found while writing") |
| 2026-12-16 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | R16: the Due Diligence Register takes no schedule period. Accepted, not landed |
| 2026-12-17 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | The rows of 2026-12-16 above landed as written. No rule changed |
