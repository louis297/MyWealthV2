---
title: "Custodian reconciliation report"
status: accepted
language: en
owner: ""
created: 2026-12-11
last_updated: 2026-12-25
related:
  - managed-funds.md
  - ../roadmaps/reports-roadmap.md
  - ../roadmaps/custodial-roadmap.md
  - reports.md
  - in-kind-transfers.md
  - bank-reconciliation.md
  - report-schedule-period.md
  - report-batches.md
  - funds-under-management-report.md
  - fee-income-report.md
  - performance-report.md
  - customer-statement.md
  - demo-tenant-seed.md
  - rich-demo-seed.md
  - bff-adviser-portal.md
  - ../adviser-portal/adviser-portal-reports.md
  - ../adviser-portal/adviser-portal-dashboard.md
  - ../adr/0017-background-worker.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
---

# Custodian reconciliation report

Item **RP7** of [reports-roadmap.md](../roadmaps/reports-roadmap.md), step 7 of its §9, the last item of its order. It answers the two points of RP7 "Also decide": whether one report prints both reconciliations of a day, and whether a schedule after the daily run is the way to file a run every day. It closes the open line "A PDF report" of [in-kind-transfers.md](in-kind-transfers.md) (§2 Out, §11 point 20).

It is one thing: an eleventh entry in the reports catalog ([reports.md](reports.md)), the **Custodian Reconciliation Report**, scope `Tenant`: a PDF of one stored custodian reconciliation of one safekeeping account, the run a TenantAdmin names or the newest one. It is the twin of the Bank Reconciliation Report ([bank-reconciliation.md](bank-reconciliation.md) R22–R25), so that a firm can file both reconciliations of a day.

New: catalog report `custodian-reconciliation` (one row, one script); the request side, the content, the PDF and the generator of the report; a form and a schedule form on `/reports` of the Adviser Portal; the eleventh grant of the demo tenant. No table, column, route, permission, problem code, domain event, `TransactionType`, port, job, setting or queue. No change to a custodian reconciliation, to its job or to its pages. No BFF change and no simulator change.

**Status is `accepted` (2026-12-11), landed 2026-12-11.** It is a build contract. Where the code and its tests are: §13. The twelve points of §11 were confirmed as recommended on 2026-12-11. The docs listed in §12 were changed with the acceptance, and those that change with the code when it landed.

The report was looked at on a page with the rich seed and with a run of 200 lines before the slice landed (roadmap P9; §10), and the widths of its columns were changed by what was seen (§11 "Found while building"). The sections, the columns and the words of §4.4 are rules. **Regulation 229T was not read again for this spec.** The roadmap's §2 has the regulator's guide on it, and the legislation site refuses an automated fetch (roadmap §11). So the report claims to meet no regulation, and says so on the page (R15).

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| A custodian reconciliation on paper | The pages `/custodian-reconciliations` and `/custodian-reconciliations/:id` only | A PDF of one stored run: the header, the counts, every line with what explains its difference (R11–R15) |
| Both reconciliations of a day | The bank side has a report, the securities side has none | Two reports, one per reconciliation, each for one account (R1; §11 point 1) |
| A run filed every day | A person opens the page | A schedule after the daily run prints the newest run of its safekeeping account (R5, R6, R18) |
| The paper of a past run | None | A request that names the run (R3, R16) |
| A filed report that is not of its day | — | The page says that no run was made on the day it was generated (R12) |

The rule that distinguishes this slice: the report prints one stored run and nothing else. Every quantity, count and time on the page is a field of the run as `GET /custodian-reconciliations/{id}` gives it. The report starts no run, compares nothing and adds nothing up. A run never changes (in-kind-transfers R56), so two reports of the same run hold the same figures, whenever they are made.

### 1.1 Worked example

The run of [in-kind-transfers.md](in-kind-transfers.md) §8.1: the USD safekeeping account of the demo firm, run by Avery Admin on 24 November 2026 at 02:00 UTC, with three lines. The report is asked for on the same day with `reconciliationId`.

Header (R11):

```text
Custodian Reconciliation Report
Tenant: Demo Advisory
Safekeeping account: Simulator Custody, Demo Advisory Nominees, SIM-DEMO-CUSTODY-USD, USD
Run: 2026-11-24 02:00 UTC, by Avery Admin
Run id: <run publicId>
Status: 1 break
Positions as at: 2026-11-24 01:59 UTC
Generated: 2026-11-24 02:05 UTC
A quantity is a number of units of an instrument. Nothing on this report is an amount of money. Times are UTC.
```

Section 1, "Summary" (R13):

| Line | Value | From |
| --- | --- | --- |
| Instruments with a break | 1 | `breakCount` |
| Instruments with a timing difference | 1 | `timingCount` |
| Instruments that agree | 1 | `agreedCount` |
| In-kind transfers sent to the custodian and not completed | 0 | `transfersInFlight` |
| Trades booked and not delivered by the custodian | 1 | `fillsNotDelivered` |
| Custodian feed | Read 2026-11-24 01:59 UTC | `feed` |

Section 2, "Breaks" (R14):

| Symbol | Instrument | At the custodian | On the platform | Difference | Arrived, not processed | Trades not settled | In suspense | Delivered, not booked | Not explained |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| VTI | Vanguard Total Stock Market ETF | 0 | 1200 | -1200 | | | | | -1200 |

Section 3, "Timing differences" (R14):

| Symbol | Instrument | At the custodian | On the platform | Difference | Arrived, not processed | Trades not settled |
| --- | --- | --- | --- | --- | --- | --- |
| BETA.SIM | Beta Simulated | 50 | 60 | -10 | | -10 |

Section 4, "Agreed" (R14):

| Symbol | Instrument | At the custodian | On the platform |
| --- | --- | --- | --- |
| ACME.SIM | Acme Simulated | 100 | 100 |

Section 5 prints the sentences of R15. The execution is `Succeeded`: a report of a run with a break is the record of the break.

---

## 2. Scope

**In**

- Application: the binder, the request and schedule side, the content, the PDF and the generator of the report
- Database: one script for the row in `Reports`
- Infrastructure: the demo seed and `TestSeed` grant the report
- Adviser Portal: the form and the schedule form of the report on `/reports`, and the words of its rows in Schedules and History
- Tests listed in §10

**Out**

- One report that prints the bank reconciliation and the custodian reconciliation of a day together (§11 point 1)
- A report over every safekeeping account of the firm in one PDF. A report is of one account, as a run is
- Any change to a run: what it compares, its lines, its classes, its job, its routes and its pages (in-kind-transfers §4.11)
- A reconciliation as of a past date, and a custodian statement as of a day (in-kind-transfers "Still open")
- A value in money for a difference. A run has no price and no fold (in-kind-transfers §11 point 17)
- The custody movements, the fills and the transfers behind a line. The report prints the line; the pages list what is behind it (adviser-portal-dashboard D90, D92)
- A notification of a break, and delivery of the report to anyone (roadmap Q7)
- A PDF button on the run page (R19), and a file of rows beside the PDF (roadmap Q13)
- A schedule period. The report is of a run, not of a period (report-schedule-period R16 names it among the reports that take none)
- A change to the Bank Reconciliation Report. Where this spec decides something the twin does differently, the twin stays as it is (§11 "Found while writing")
- A claim to meet regulation 229T or any other (roadmap P5)

---

## 3. Stories

1. As a TenantAdmin I ask for the report of a safekeeping account and get the newest reconciliation of it as a PDF I can file.
2. As a TenantAdmin I ask for the report of an earlier run, the one of the day a break appeared, and hand it to an auditor.
3. As a TenantAdmin I schedule the report after the daily run, and I find the run of each day on the Reports page without asking.
4. As a reader of a filed report I see when the run was made and by whom, when the custodian's positions were read, and whether the run was of the day the report was made.
5. As a reader I see every instrument of the account: the breaks first, then the timing differences, then what agrees, each with the custodian's quantity and the platform's.
6. As an auditor I make the report of a stored run again a month later and get the same quantities.
7. As an Adviser or a Customer I cannot ask for the report or read it, and a firm cannot print another firm's run.

---

## 4. Rules

### 4.1 The report in the catalog

| ID | Rule |
| --- | --- |
| R1 | **Catalog row.** Report `custodian-reconciliation` (PublicId `8b2e6d47-4f9a-4c13-a8e5-7d0c2f6a1ebb`), name "Custodian Reconciliation Report", function "One stored custodian reconciliation of a safekeeping account: the custodian's position and the platform's quantity in each instrument, and what explains each difference.", scope `Tenant`, allowed triggers `["manual","scheduled"]`, active. The script of §6 inserts it when no row has the code. A SystemAdmin grants it per Tenant like any report (reports R3); a new Tenant is not granted it. It is one report of one reconciliation: the bank reconciliation keeps its own report, `bank-reconciliation`. The run it prints is of a safekeeping account of the Tenant or of a fund safekeeping account of one of its managed funds; the catalog row is the same for both ([managed-funds.md](managed-funds.md) R33; accepted 2026-12-25, not landed). |
| R2 | **Access.** No new permission. As every report of scope `Tenant` (bank-reconciliation R22; reports R6): `reports.tenant.create` to request and to schedule, `reports.tenant.read` to list and download, which only a TenantAdmin holds; an Adviser and a Customer → 403 on a request, a schedule and an execution of it; a SystemAdmin → 403; a report that is not granted or not active → 404; missing / dead Bearer → 401, never 302. An execution is seen by every TenantAdmin of the Tenant. The report does not ask for `custodian-reconciliations.manage`: a TenantAdmin holds both, and no other role holds either (in-kind-transfers R1). |

### 4.2 Parameters

| ID | Rule |
| --- | --- |
| R3 | **Parameters of a request.** `{ "safekeepingAccountId": "uuid", "reconciliationId": "uuid" }`, the second optional. No `safekeepingAccountId`, or the empty GUID → 400 `errors.safekeepingAccountId`, `safekeepingAccountId is required.` A value that is not a GUID, a value of another type and any other field, a `tenantId` and a `period` too → 400 `errors.parameters`, `parameters are not valid.`, as the Bank Reconciliation Report answers (reports §6.2). For a fund safekeeping account the request takes `fundSafekeepingAccountId` in the place of `safekeepingAccountId`, with the same checks: exactly one of the two is given, and both → 400 at `errors.fundSafekeepingAccountId`; the stored snapshot then holds `fundSafekeepingAccountId` in the place of `safekeepingAccountId` ([managed-funds.md](managed-funds.md) R33; accepted 2026-12-25, not landed). An empty GUID as `reconciliationId` is as none. The stored snapshot is `{ safekeepingAccountId }`, or `{ safekeepingAccountId, reconciliationId }` when a run was named. No `asOf`. |
| R4 | **Scope.** The safekeeping account is one of the caller's Tenant, active or not, else 404. A fund safekeeping account is one of a managed fund of the caller's Tenant, active or not, else 404 ([managed-funds.md](managed-funds.md) R33; accepted 2026-12-25, not landed). `reconciliationId`, when given, is a run of that account, else 404: a run of another account of the Tenant, a run of another Tenant and an id that is no run are told apart by nothing. An inactive account is taken, because its stored runs are still the record of its days; it only gets no new run (in-kind-transfers R57, R58). |
| R5 | **The schedule.** A schedule takes `{ "safekeepingAccountId": "uuid" }`, or `{ "fundSafekeepingAccountId": "uuid" }` for a fund safekeeping account, with the checks of R3 and R4. `reconciliationId` on a schedule → 400 `errors.reconciliationId`, `A schedule prints the newest run and takes no reconciliationId.` Its `cron` is any expression the schedule routes take (reports §8.1); the report has no schedule period. When the recurring job fires, the schedule side gives the job the snapshot of the schedule as it is. The policy of the scope is the whole scope check of an edit and of a disable, and a schedule is visible to every TenantAdmin of the Tenant. A schedule is not stopped when its safekeeping account is disabled: it goes on printing the last run, with the sentence of R12, until a TenantAdmin disables it. |

### 4.3 Generation

| ID | Rule |
| --- | --- |
| R6 | **Which run.** The run named by `reconciliationId`. Without it, the newest run of the account at the moment the PDF is made: the greatest `ranAt`, then the greatest internal id, the order of in-kind-transfers R59, whatever its trigger and its status. The report never starts a run and waits for none. So a schedule after the daily job of 17:10 UTC (in-kind-transfers R57) prints the run of that day, and a "Run now" made after the daily job is the newest from then on. |
| R7 | **An account with no run.** A request without `reconciliationId` for an account that has no stored run is refused: 400 `errors.safekeepingAccountId`, `No custodian reconciliation has been run for this account.` A schedule is not checked when it is stored: it may be made before the first run. At the job, when the account has no run, the execution is `Failed` with the failure kind `Refused` and that message, and no file is written (report-schedule-period R24; report-batches R15). |
| R8 | **What is read** (roadmap P1). The generator binds the stored snapshot and checks the scope of R4 again with the Tenant of the execution. It reads the run of R6 as the item of `GET /custodian-reconciliations/{id}` gives it (in-kind-transfers R59, §8.1), through the same reader, and the Tenant's name. It reads no position, movement, fill, transfer, holding or leg. Every quantity, count and time the PDF prints is a field of that item. The generator adds nothing up and compares nothing but the two days of R12. It makes no check that a line adds up: the database holds that for every stored line (script `0056`). |
| R9 | **A read, and one stored copy** (roadmap P7). Generation writes the result file and the status of its execution and nothing else; the PDF is the only stored copy; the execution has no `asOf`. An execution is `Succeeded` whatever the status of the run: a report of a run with breaks is the record of the breaks, and a report of a run with no positions says so (R13). A later report of the same run is a new execution with the same quantities, counts and times of the run. Read when the report is made, and so able to differ: the Tenant's name, the name of each Instrument (a line stores its symbol), whether the safekeeping account is active, and the name of the person who ran it. |
| R10 | **Times and figures.** An instant is printed in UTC as `yyyy-MM-dd HH:mm UTC`, and a day as `yyyy-MM-dd`. A quantity is printed as the read gives it, with up to 8 decimal places and no trailing zeros, and a minus sign below 0 (performance-report R17). The custodian's quantity, the platform's quantity and the difference of a line are always printed, a 0 as "0". A component of a line that is 0 is an empty cell. Nothing on the report is an amount of money, so no currency's decimal places are read. |

### 4.4 What the PDF prints

The PDF is built in code with QuestPDF, A4 landscape with margins of 30 points, with the layout and the fonts of the Funds Under Management Report (reports §9.3). It has a header, five numbered sections in the order below, and a footer on every page with the Tenant's name, "Custodian Reconciliation Report, {accountNumber}, run of {ranAt}" and "Page {n} of {m}". It has no chart. The words of each sentence and label are those of this section.

| ID | Rule |
| --- | --- |
| R11 | **Header.** The report name; "Tenant: {name}"; for a run of a fund safekeeping account, "Managed fund: {name}", the name of its managed fund ([managed-funds.md](managed-funds.md) R33; accepted 2026-12-25, not landed); "Safekeeping account: {custodianName}, {accountName}, {accountNumber}, {currency}", with " (inactive)" after it when the account is not active when the report is made; "Run: {ranAt}, by the daily run" for the trigger `Scheduled`, or "Run: {ranAt}, by {name of ranBy}" for `Manual`; "Run id: {id}", the PublicId of the run, which is the id of its page and of its route; "Status: Agreed", "Status: {breakCount} break" or "breaks", or "Status: No positions yet"; "Positions as at: {positionsAt}", left out for a run with no positions; "Generated: {time}"; and "A quantity is a number of units of an instrument. Nothing on this report is an amount of money. Times are UTC." It prints "Tenant: {name}" and not the firm details: the report is the firm's own paper (customer-statement R32). |
| R12 | **A run that is not of the day.** When the snapshot names no run and the UTC day of `ranAt` is before the UTC day the report is generated on, a line under the header reads "No reconciliation of this account was run on {day of generation}. This is the newest run." A report with `reconciliationId` never prints it: the run was chosen. It is the one thing the generator works out, and it is what a schedule prints when the daily job did not get to the account, and what a schedule of a disabled account prints every day. |
| R13 | **Section 1, "Summary".** Six lines, each a field of the run: "Instruments with a break" `breakCount`; "Instruments with a timing difference" `timingCount`; "Instruments that agree" `agreedCount`; "In-kind transfers sent to the custodian and not completed" `transfersInFlight`; "Trades booked and not delivered by the custodian" `fillsNotDelivered`; "Custodian feed", which is "Never read" when `feed` has neither time, "Failing since {lastFailedAt}: {failure}" when `lastFailedAt` is set and is after `lastSucceededAt` or there is none, and otherwise "Read {lastSucceededAt}". The failure is in words: `Unreachable` "Custodian not reachable"; `Timeout` "Custodian did not answer in time"; `Unauthorized` "Custodian refused the key"; `Unavailable` "Custodian unavailable"; `UnknownAccount` "The custodian does not know this account"; `BadResponse` "Custodian answer not understood"; `InvalidItem` "The custodian sent an item the platform could not store". A run with the status `NoPositions` prints, before the lines, "The custodian's positions of this account have never been read, so nothing was compared.", and sections 2 to 4 are not printed. |
| R14 | **Sections 2, 3 and 4: "Breaks", "Timing differences", "Agreed".** Each is a table of the lines of the run with that class, in their stored order, which is by symbol (in-kind-transfers R54). Every line of the run is printed, with no limit. **Breaks** has ten columns: "Symbol" `symbol`; "Instrument", the name of `instrument`, or "Not in your catalog" when the line has none; "At the custodian" `custodianQuantity`; "On the platform" `platformQuantity`; "Difference" `difference`; "Arrived, not processed" `notProcessed`; "Trades not settled" `unsettledTrades`; "In suspense" `suspense`; "Delivered, not booked" `unbookedFills`; "Not explained" `unexplained`. **Timing differences** has the first seven: the other three are 0 on every timing line by the rule of the class. **Agreed** has the first four, under the sentence "The custodian and the platform hold the same quantity of each of these instruments." A section with no line prints "None." in place of its table, and "Agreed" with no line in place of its sentence too. |
| R15 | **Section 5, "What to know about this report".** Always, in this order. (a) "At the custodian is the position the custodian reported for this account, for the movements the platform had stored at {positionsAt}. On the platform is the quantity of each instrument quoted in {currency} on every account held on the platform, at {ranAt}. Accounts held elsewhere are not counted." For a run with no positions the first sentence of (a) is left out. (b) "Difference is the custodian's quantity less the platform's. Each column after it is the part of the difference that has that cause, and the parts add up to the difference." (c) "Arrived, not processed: movements the custodian reported that the platform had not processed yet. Trades not settled: trades booked on the platform that the custodian had not delivered yet. In suspense: movements the platform could not match, which wait for a decision. Delivered, not booked: deliveries of trades the platform could not book. Not explained: what is left." (d) "An instrument is a break when a quantity is in suspense, delivered and not booked, or not explained. With only the first two causes it is a timing difference, which clears by itself." (e) "A stored reconciliation is never changed. A break is put right by its cause, and the next reconciliation shows the result." (f) "This report is the platform's own record of one reconciliation. It is not a report under a regulation and it is not an assurance report. It does not say that the custodian's own records are right." |

Sources for the sentences: in-kind-transfers R51 for (a), R52 and R53 for (b) and (c), R54 for (d), R56 for (e); roadmap P5 for (f). No sentence is a quotation.

### 4.5 Entry points and seeds

| ID | Rule |
| --- | --- |
| R16 | **Adviser Portal, the form.** On `/reports`, the Reports tab of a TenantAdmin lists the report with "The firm" in the column **For** (adviser-portal-reports D52). "Run" shows two selects. "Safekeeping account" has the entries of `GET /custodian-reconciliations/overview`, each "{currency} · {custodianName} · {accountNumber}", with " (inactive)" after an inactive one. "Run" has "The newest run", which is selected, and the 20 newest runs of the chosen account from `GET /custodian-reconciliations?safekeepingAccountId=&pageSize=20`, each "{ranAt} · {status}" with the status words of adviser-portal-dashboard D91. Generate sends `{ reportId, parameters: { safekeepingAccountId } }`, and `reconciliationId` only when a run was chosen. For an account whose `latest` is `null` the form shows "No reconciliation has been run for this account yet." and Generate is disabled. For a firm with no entry it shows the sentence of D91, "Your firm has no safekeeping account. Holdings are not checked against a custodian.", and no select. A 400 is shown at the form with the server's message. The page contract is [adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md), a new row D131 (§12). |
| R17 | **Adviser Portal, the schedule form.** "New schedule" offers the report by the rule of today. Its form has the select "Safekeeping account" with the active entries of the overview only (an edit keeps the account it was stored with, also an inactive one), and the frequency, the time and Active of every schedule with no schedule period (adviser-portal-reports "Cron presets"), with "Daily" selected. For a new schedule of this report the time input opens at 17:30, and under it stands "The daily reconciliation runs at 17:10 UTC. A later time prints the run of the same day." It sends `parameters: { safekeepingAccountId }` and never a `reconciliationId`. |
| R18 | **Adviser Portal, the rows.** In the tables of Schedules and History a row of this report shows, as its parameters, "{currency} · {accountNumber}" of the account its snapshot names, from the overview, and ", a chosen run" after it when the snapshot has `reconciliationId`. An account the overview does not have shows nothing. The column **For** is "The firm". |
| R19 | **No other entry point.** The run page of adviser-portal-dashboard D92 gets no PDF button, as the run page of the bank reconciliation has none (D52). An Adviser sees no Tenant-scoped report. The Customer Portal does not change. The Back Office lists the catalog row and its grant as it does for every report, with no change. |
| R20 | **Grants.** `webapi --seed-demo` and `TestSeed` grant `custodian-reconciliation` to the demo tenant with the ten reports they grant today (demo-tenant-seed R8): eleven grants, by the same rule, so a run on a demo tenant that has ten adds the eleventh. Other tenants are not auto-granted. The rich seed does not change and gets no schedule of this report (§9.1). |

Policies: none added. `reports.tenant.create` and `reports.tenant.read` make and read the report.

---

## 5. Domain

| Type | Kind | Change |
| --- | --- | --- |
| `CustodianReconciliation`, `CustodianReconciliationLine`, `SafekeepingAccount` | Existing | No change. The report reads a stored run |
| `Report`, `TenantReport`, `ReportSchedule`, `ReportExecution` | Existing | No change. The catalog gains a row, not a type |

Invariants: none added. The report relies on two that exist: the five components of a line add up to its difference, and a run and its lines never change after they are stored (in-kind-transfers §5).

Domain events: none.

Update [domain-model.md](../domain-model.md) in the same change: the eleventh catalog row is data, not a type.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `Reports` | One row, `custodian-reconciliation` (R1), inserted when no row has the code | None |
| `ReportSchedules`, `ReportExecutions` | none. `ParametersJson` holds `{ safekeepingAccountId }`, and on an execution of a named run also `reconciliationId` | — |
| `CustodianReconciliations`, `CustodianReconciliationLines` | none | The newest run of an account is read through the index `(TenantId, SafekeepingAccountId, RanAt DESC)` of script `0056` |

Script: `database/schema/0081_custodian_reconciliation_report.sql`, or the next free number when it is built.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Change |
| --- | --- | --- |
| Static | `CustodianReconciliationBinder` (new, `src/Application/Reports/CustodianReconciliation`) | `Code` `custodian-reconciliation`. A request, a schedule or a stored snapshot → the binding and the snapshot, with the checks of R3 and R5; `EnsureScopeAsync(db, tenantId, binding)`: R4 |
| Service | `CustodianReconciliationReportRequests` (new) | `IScheduledReportRequests` for the code: binds a request and a schedule, makes the check of R7 on a request without `reconciliationId`, and prepares the run of a schedule with the snapshot as it is. No scope check beyond the policy |
| Static | `CustodianReconciliationReader` (existing, `src/Application/CustodianReconciliations`) | No change. `ToDtoAsync` gives the run item of in-kind-transfers R59; the generator is its second caller, so the PDF and the route print the same fields (R8) |
| Static | `CustodianReconciliationReport` (new) | `Build(run, tenantName, snapshot, generatedAt)` → the content of the PDF as plain records: the header, the line of R12, the five sections, and every sentence and label of §4.4. No I/O. The one place the words of the report are chosen |
| Static | `CustodianReconciliationPdf` (new) | `Render(content)` → the PDF bytes, with QuestPDF. Layout only |
| Service | `CustodianReconciliationReportGenerator` (new) | `IReportGenerator` for the code: R6–R8, then `Build` and `Render`; no run ends as a refusal with the message of R7. Registered in `AddReports` |
| Command | `RequestReport`, `CreateReportSchedule`, `UpdateReportSchedule`, `DisableReportSchedule`; job `ReportJob` | No change. Each resolves the report's request side or generator by its code (reports §7.1) |
| Service, job | `ReconcileSafekeepingAccount`, `CustodianReconciliationJob`; the queries and the command of `/custodian-reconciliations` | No change |
| Seed | `DemoCatalog.ReportCodes` | Gains `custodian-reconciliation` (R20) |

Where each rule lives:

| Rule | Where |
| --- | --- |
| The form of the parameters, and a schedule without a run (R3, R5) | `CustodianReconciliationBinder` |
| The account and the run of the Tenant (R4) | `CustodianReconciliationBinder.EnsureScopeAsync` |
| An account with no run at the request (R7) | `CustodianReconciliationReportRequests` |
| The run that is printed, and no run at the job (R6, R7) | `CustodianReconciliationReportGenerator` |
| The fields of the run (R8) | `CustodianReconciliationReader.ToDtoAsync` |
| Every sentence and label, the line of R12, which columns a section has (R10–R15) | `CustodianReconciliationReport.Build` |
| Pages, tables, the footer | `CustodianReconciliationPdf` |

---

## 8. API

No new route. The report uses the routes of every report:

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| POST | `/reports/request` | `reports.tenant.create` | 202 `{ "id" }` | 400 / 401 / 403 / 404 |
| POST | `/reports/schedules` | `reports.tenant.create` | 201 `{ "id" }` with `{ safekeepingAccountId }` | 400 / 403 / 404 |
| PUT | `/reports/schedules/{id}` | `reports.tenant.create` | 204 | 400 / 403 / 404 / 409 |
| POST | `/reports/schedules/{id}/disable` | `reports.tenant.create` | 204 | 403 / 404 |
| GET | `/reports/executions`, `/reports/executions/{id}` | `reports.tenant.read` | 200, `parameters` as the snapshot of R3, no `asOf` | as reports §8 |
| GET | `/reports/executions/{id}/download` | `reports.tenant.read` | 200 `application/pdf` | 403 / 404 / 409 |
| GET | `/custodian-reconciliations/overview`, `/custodian-reconciliations` | `custodian-reconciliations.manage` (unchanged) | The pickers of the form (R16, R17) | as in-kind-transfers §8 |

### 8.1 Bodies

A request for the newest run, a request for a named run, and a schedule:

```json
{ "reportId": "8b2e6d47-4f9a-4c13-a8e5-7d0c2f6a1ebb", "parameters": { "safekeepingAccountId": "<safekeeping account publicId>" } }
```

```json
{
  "reportId": "8b2e6d47-4f9a-4c13-a8e5-7d0c2f6a1ebb",
  "parameters": { "safekeepingAccountId": "<safekeeping account publicId>", "reconciliationId": "<run publicId>" }
}
```

```json
{
  "reportId": "8b2e6d47-4f9a-4c13-a8e5-7d0c2f6a1ebb",
  "parameters": { "safekeepingAccountId": "<safekeeping account publicId>" },
  "cron": "30 17 * * *",
  "isActive": true
}
```

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`, no problem `code`).

| Case | Response |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| An Adviser, a Customer or a SystemAdmin on a request, a schedule or an execution | 403 |
| The report not granted or not active | 404 |
| No `safekeepingAccountId` | 400 `errors.safekeepingAccountId`, `safekeepingAccountId is required.` |
| A value that is not a GUID; an unknown field, `tenantId` and `period` too | 400 `errors.parameters`, `parameters are not valid.` |
| A safekeeping account of another Tenant, or a missing one | 404 |
| A `reconciliationId` that is not a run of that account | 404 |
| A request without `reconciliationId` for an account with no run | 400 `errors.safekeepingAccountId`, `No custodian reconciliation has been run for this account.` |
| `reconciliationId` on a schedule | 400 `errors.reconciliationId`, `A schedule prints the newest run and takes no reconciliationId.` |

An account with no run at the job is a `Failed` execution with the failure kind `Refused` and the message of R7; no route of an execution returns the message (reports §8.1). A run with breaks, a run with no positions and a run that is not of the day are not errors: the report is made and says so.

Cross-tenant or wrong-collection id → **404**, not 403. Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

| Portal | Page | Change |
| --- | --- | --- |
| Adviser Portal | `/reports`, the tabs Reports, Schedules and History, for a TenantAdmin | The form (R16), the schedule form (R17) and the rows (R18). Contract: adviser-portal-reports D131 |

No BFF changes: `bff-adviser-portal` proxies `/reports` and `/custodian-reconciliations` today. The Customer Portal and the Back Office do not change.

### 9.1 Seeds and hosting

- The script runs with the schema applicator on the next start of `webapi` or `worker`. The report is active and granted to nobody.
- The demo tenant on the VPS gets the grant when an operator runs `webapi --seed-demo` again ([deployment.md](../deployment.md) §12). The demo seed adds no safekeeping account (in-kind-transfers §9.1), so the form says that the firm has none until a SystemAdmin adds one in the Back Office.
- `TestSeed` grants the report in Development on the next start. It seeds an active safekeeping account per client money account, and the AppHost gives the simulator custodian the positions of the seeded holdings, so the first run agrees and its report has every line under "Agreed".
- The rich seed does not change. It leaves two unmatched custody movements on each demo safekeeping account (rich-demo-seed R27). A run made after the `worker` has read them has their quantities in suspense, so its report has lines under "Breaks". The seed gets no schedule of this report: the worker makes a run each day, and a TenantAdmin of a demo adds the schedule to show it.
- No change to AppHost, `compose.yml` or any setting.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4.

| Project | Where | Assert |
| --- | --- | --- |
| Application.UnitTests | `Reports/CustodianReconciliation/CustodianReconciliationBinderTests` | R3, R5: each field and each 400 with its message; the empty GUID as `safekeepingAccountId` and as `reconciliationId`; the snapshot with and without a run; `reconciliationId` refused on a schedule; a stored snapshot binds again |
| Application.UnitTests | `Reports/CustodianReconciliation/CustodianReconciliationReportTests` | R10–R15, on the content, with §1.1 as the fixture: the header for a daily run and for a run by a person, for an inactive account, for each status; the line of R12 present without `reconciliationId` on a later day, absent on the same day and absent with `reconciliationId`; the six lines of section 1 and each form of the feed line with each failure label; the columns of each section and an empty cell for a component of 0; a line with no instrument; a section with no line; a run with no positions; the sentences of section 5; a quantity with 8 decimals and one with trailing zeros |
| Application.UnitTests | `Reports/CustodianReconciliation/CustodianReconciliationPdfTests` | The PDF of §1.1 read with PdfPig: the section titles in order, the rows of sections 2 to 4, the footer of each page; a run of 120 lines has every line and a footer on each page; an instrument name in Chinese characters is printed |
| Application.FunctionalTests | `Reports/CustodianReconciliation/RequestCustodianReconciliationReportTests` | R2–R4, R7: 202 and the snapshot for a TenantAdmin, with and without `reconciliationId`; an Adviser, a Customer and a SystemAdmin → 403; no Bearer → 401 not 302; each 400 of §8.2 with its message; an account with no run; an inactive account with a run is taken; a run of another account of the Tenant → 404; the report not granted → 404; the two-tenant fixture: the safekeeping account and the run of the other Tenant → 404, and a TenantAdmin of the other Tenant does not see the execution (404) |
| Application.FunctionalTests | `Reports/CustodianReconciliation/ScheduleCustodianReconciliationReportTests` | R5–R7: 201 and the item of the list; `reconciliationId` → 400; a schedule for an account with no run is stored; its run is `Failed`, `Refused`, with the message and no file; after a run its next run succeeds; the two-tenant fixture: the other Tenant's account → 404 |
| Application.FunctionalTests | `Reports/CustodianReconciliation/GenerateCustodianReconciliationReportTests` | R6, R8, R9, with a world of in-kind-transfers that gives a break, a timing line and an agreed line: the execution succeeds and the PDF holds the lines of the run item of `GET /custodian-reconciliations/{id}`; without `reconciliationId` it prints the newest of two runs, with it the older one; a second report of the same run has the same lines; a run with breaks and a run with no positions each make a `Succeeded` execution; the generation writes nothing but its file and its status and stores no new run |
| Infrastructure.IntegrationTests | All of it (the change touches `database/schema/`); `AppliedSchema/ReportsSchemaTests`, `TestSeedReportsTests` | The catalog row of R1; eleven grants of the demo tenant and a second run adds none (R20) |
| Adviser Portal | `ReportsPage.test.tsx` | R16–R18: the report is listed for a TenantAdmin and not for an Adviser; the two selects and what Generate sends with "The newest run" and with a chosen run; an account with no run; a firm with no safekeeping account; a 400 at the form; the schedule form offers active accounts only, opens at 17:30 and sends no `reconciliationId`; the words of a row in Schedules and in History |

No Domain.UnitTests: no Domain type changes. No Simulator.Tests: the simulator does not change. The new functional fixtures are `[Parallelizable]`; the ones that need a custodian configure it on their host as the tests of in-kind-transfers do. The feature's partition is `Reports`. The report reads the types of `CustodianReconciliations`, whose tests sit under `InKindTransfers/`, and changes none of them, so that partition runs only if a shared type changes.

Not asserted by a test: how the report looks on a page. Before the slice landed, a throwaway test seeded the rich seed at scale 0.125, gave the fake custodian feed of the test host the seeded holdings of each demo safekeeping account as its positions, with one quantity 5 short, made "Run now" on each and the report of each; a second throwaway made the PDF of a run of 200 lines with long instrument names, 8 decimal places and every component. The PDFs were looked at on a screen:

| | Rich seed, USD account | 200 lines |
| --- | --- | --- |
| Lines | 3: one break, two agreed | 50 breaks, 100 timing, 50 agreed |
| Pages | 1 | 7 |

What was seen is in §11 "Found while building". A section with a long table repeats its column titles on each page, and the footer stands on every page.

---

## 11. Locked in this spec

No new ADR. The report follows [ADR 0017](../adr/0017-background-worker.md) as every report does.

| Item | Lock |
| --- | --- |
| The report | Catalog code `custodian-reconciliation`, scope `Tenant`, manual and scheduled: a PDF of one stored custodian reconciliation of one safekeeping account |
| Parameters | `safekeepingAccountId`, and on a request an optional `reconciliationId`; a schedule names no run and no period |
| Which run | The named one, or the newest of the account when the PDF is made. The report starts no run |
| What it prints | The fields of the run item of `GET /custodian-reconciliations/{id}`: every line, under "Breaks", "Timing differences" and "Agreed". The generator forms no figure |
| Execution | `Succeeded` whatever the status of the run. No run: refused at the request, `Failed` and `Refused` at the job |
| A filed run | A daily schedule after 17:10 UTC; a report whose run is not of its day says so |
| Page | A4 landscape, five sections, no chart, "Tenant: {name}" in the header |
| Tables, routes, permissions, problem codes, events, ports, jobs, settings | None |

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twelve were confirmed as recommended on 2026-12-11.

1. **One report per reconciliation; no report of both together** (R1; roadmap RP7 "Also decide"). Recommended: a bank reconciliation is of a client money account and its currency, a custodian reconciliation of a safekeeping account and the quote currency of its instruments. A firm may have one without the other, two of one and one of the other, and the two runs of a day are made ten minutes apart. One report is one catalog row (roadmap P6). A firm files a day with two schedules. Alternative: a third report that names one account of each kind and prints both runs, which needs a rule for which runs belong together.
2. **A schedule after the daily run files a run every day** (R5, R6, R17; roadmap RP7 "Also decide"). Recommended: as the bank side (bank-reconciliation R24). The report starts no run, the schedule prints the newest, and the form says when the daily run is. Alternative: the daily job makes the execution itself when it has stored a run, which is a report made by an event and needs the choice of who gets it.
3. **A report whose run is not of the day says so** (R12). Recommended: a failed daily job is reported to Hangfire only (in-kind-transfers R57), so without the line a schedule files yesterday's run under today's date and nobody is told. It is one comparison of two days, the only thing the generator works out. Alternative: no line, since the header has both times; or a `Failed` execution, which leaves the day with no paper at all.
4. **A schedule names no run** (R5). Recommended: a schedule with a `reconciliationId` would print the same run for ever. Alternative: take it, as the Bank Reconciliation Report does today.
5. **An account with no run is refused at the request, and is a refusal at the job** (R7). Recommended: as the later reports refuse what cannot be made (fee-income-report R25), so a TenantAdmin reads the reason at the form, and the reason of a failed scheduled run is a stored refusal. A schedule can still be made before the first run. Alternative: accept the request and fail the execution, as the Bank Reconciliation Report does today.
6. **An inactive safekeeping account can be printed** (R4). Recommended: its runs are the record of the days before it was replaced, and an auditor asks for those. Alternative: active accounts only, as "Run now" (in-kind-transfers R58), which hides stored runs from the report.
7. **The generator prints the run item and checks nothing** (R8). Recommended: the item is the read the page shows, so the PDF and the page cannot disagree, and the database already refuses a line that does not add up. Alternative: a check in the generator as in the Fee Income Report, which would test a constraint and not a calculation.
8. **Every line is printed, the agreed ones too** (R14). Recommended: the report is the record of what the firm held at the custodian at that moment (roadmap §2, "what is held now"), and an agreed line is most of that record. A firm with 200 instruments gets about six pages. Alternative: the breaks and the timing lines, and a count of the rest, as the page shows the agreed lines collapsed.
9. **A4 landscape with tables, and "Tenant: {name}" in the header** (R11, R14). Recommended: a break line has ten columns, and the report is the firm's own paper, as the two reports of the firm. Alternative: A4 portrait with one sentence per line, as the Bank Reconciliation Report.
10. **The form offers the newest run or one of the last 20** (R16). Recommended: the roadmap's "the given run" has no other door in the portal, and the paper a TenantAdmin wants later is the one of the day a break appeared. It reads a route the pages already use. Alternative: the account only, as the form of the Bank Reconciliation Report, with `reconciliationId` for API callers.
11. **No PDF button on the run page** (R19). Recommended: as the bank side (adviser-portal-reports D52). A report is asked for where reports are, and the page would have to know whether the report is granted. Alternative: a button on `/custodian-reconciliations/:id` that asks for the report of that run.
12. **The schedule form opens at 17:30 and the rows name the account** (R17, R18). Recommended: a schedule at the 09:00 of the other forms files the run of the day before, and a firm with a safekeeping account per currency cannot tell its rows apart without the account. Alternative: the form and the rows of the Bank Reconciliation Report, which have neither.

One glossary term is new: **Custodian reconciliation report**. It is in [glossary.md](../glossary.md).

### Found while writing

- **Regulation 229T was not read again.** The roadmap's §2 summarises it from the regulator's guide: a custodian reconciles its records of client property and puts right every difference. This report prints a reconciliation the platform made; whether that reconciliation is the one the regulation asks for is not decided here (R15 (f)).
- **The Bank Reconciliation Report differs from this spec in four places**, all in the code and its spec as they are today. Its schedule takes a `reconciliationId`. A request for an account with no run is accepted and its execution fails with the failure kind `Faulted`, so the reason is not a stored refusal. Its rows in Schedules and History have no words for their parameters, so two client money accounts cannot be told apart. Its catalog name is "Bank reconciliation", without "Report". None is changed here.
- **The PDF of the Bank Reconciliation Report has no label for six item kinds**: `UnsettledTrades`, `TradesNeedingAction`, `UnbookedFills`, `TradeFees`, `MigrationNotPosted` and `AdvisoryFees` print as their enum names (`BankReconciliationPdf.KindLabels`), while the page has a label for each (`bankReconciliationLabels.ts`). bank-reconciliation R25 says the PDF prints "the item labels of D51". It was a disagreement between the code and an accepted doc, reported here and not fixed; the PDF has printed the six labels since 2026-12-11.
- **report-schedule-period R16 names a message the Bank Reconciliation Report does not give.** It says that `period` on that report is refused with `unknown field.`; the binder of the report answers `parameters are not valid.` for every field it does not know. R3 of this spec gives its report the message of the binder. report-schedule-period R16 and §8.2 now name the binder's message (2026-12-11).
- **The Adviser Portal has no label for the feed failure `InvalidItem`**: `custodianFailureLabel` prints the enum name. R13 gives the PDF its own words for it.
- **A line stores its symbol and not the name of its Instrument.** The name on the page and on the PDF is the name of now, so it is the one field of a line that can differ between two reports of one run (R9).
- **reports.md says "scope: `Customer` or `Book`" in three places of its §8 and §8.1** (the field table of the grant list, the scope filter of the schedules and of the executions). R4 of the same file has three scopes. It was put right with the acceptance (§12).
- **The page was not drawn** (roadmap P9). This spec fixes sections, columns and words, and takes the layout from the Funds Under Management Report.

### Found while building

- **A column as wide as its longest cell left no room in the ten columns of Breaks.** The layout of the reports of the firm sizes a column by its longest cell; beside a long instrument name a symbol such as `SYM001` and a quantity broke over two lines. The PDF now gives each column its longest cell and the room between columns, and an instrument name wraps past 30 characters. A table of the shared layout may carry its own widths; the other reports do not.
- **The title in the footer broke over two lines** in a third of the page. The middle of the footer of the shared layout is now twice as wide as each side, for every report that uses it.
- **The line of R12 is a line in bold under the header** of the shared layout, which the other reports do not use.
- **Section 1 is a table of two columns**, the line and its value, as section 1 of the Fee Income Report.
- **"Agreed" with no line prints "None." and not its sentence**, since the sentence speaks of instruments listed under it.
- **The generator reads the safekeeping account and the runs with no tenant filter and the Tenant of the execution**, as "Run now" reads the account: on the `worker` no caller sets the filter.
- **In the functional test host the rich seed's runs have no positions.** The fake custodian feed of the host returns none, so each run of the seed is `NoPositions` and its report says so; on the `worker` the feed of the simulator is read first (§9.1). The look above gave the feed positions.
- **The form shows the time of a run in the browser's time** (`formatInstant`, as the run pages), and the PDF in UTC (R10).

Still open, not this slice:

- Regulation 229T read from the primary source, and what a firm's daily record of a reconciliation must hold
- The four differences of the Bank Reconciliation Report above
- A notification when a run has a break, or when the daily job did not run
- A report of both reconciliations of a day, and a report over every safekeeping account
- The movements, the fills and the transfers behind a line on paper
- A file of rows beside a PDF (roadmap Q13)
- A reconciliation as of a past date (in-kind-transfers "Still open")

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-11), except the rows marked "with the code", which changed when it landed (2026-12-11). Each changed rule says that it is accepted and landed.

| Doc | Change |
| --- | --- |
| [reports-roadmap.md](../roadmaps/reports-roadmap.md) | §9 row 7: accepted. RP7: "Amends" and what the spec decided beyond its lines. §1.1: the reconciliation of securities has a report. §10: the docs RP7 touches. No question of §8 is RP7's |
| [reports.md](reports.md) | Intro: an eleventh report. §6 and §6.1: the script, the seeded code and PublicId, triggers `manual` and `scheduled`, an eleventh demo grant. §7.1: the parameters `{ safekeepingAccountId, reconciliationId? }`. §8, §8.1: the scope is `Customer`, `Book` or `Tenant` in the three places that named two. A new §9.2i "Custodian Reconciliation Report" that points here. §10: the form on `/reports`. §12 "First reports" and "Triggers in phase". History row |
| [in-kind-transfers.md](in-kind-transfers.md) | §2 Out, §11 point 20 and "Still open": the PDF report is this spec; a notification of a break stays open. R59: the run item is also what the report prints. §9, D92: no PDF button on the run page. History row |
| [bank-reconciliation.md](bank-reconciliation.md) | R22: a fourth report of scope `Tenant`. §2 Out and "Still open": the position reconciliation has its own report. History row |
| [report-schedule-period.md](report-schedule-period.md) | R16: the Custodian Reconciliation Report takes no `period`. History row |
| [adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md) | Backend prerequisites: an eleventh seeded report and its PublicId. "Tenant-scoped reports": the two calls to `/custodian-reconciliations`, and a new row D131 with the form of R16, the schedule form of R17 and the rows of R18. Tests and "Still open". History row |
| [adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md) | D92: the run page has no PDF button; the report is asked for on `/reports` (D131). History row |
| [bff-adviser-portal.md](bff-adviser-portal.md) | §8.3: the form reads the existing prefix `/custodian-reconciliations`. The allow-list does not change. History row |
| [demo-tenant-seed.md](demo-tenant-seed.md) | R8: an eleventh grant. History row. With the code: the counts of §1, R12 and §10 |
| [rich-demo-seed.md](rich-demo-seed.md) | §9, the row "Custody movements, Custodian reconciliation": what the report of a demo safekeeping account shows; no schedule. History row |
| [deployment.md](../deployment.md) | With the code. §12: the demo seed writes eleven report grants |
| [api-design.md](../api-design.md) | §7.8: the report `custodian-reconciliation`, its parameters and its 400 cases. Change log |
| [domain-model.md](../domain-model.md) | §11: an eleventh catalog row is data, not a type. Change log |
| [database-design.md](../database-design.md) | §13: the script. §14: the catalog row and an eleventh demo grant |
| [architecture.md](../architecture.md) | None. Checked on accept: the report is a folder under `src/Application/Reports` as every report is, and it adds no port, job, queue or setting |
| [function-plan.md](../function-plan.md) | With the code. §3 and §6: eleven catalog reports; the Custodian Reconciliation Report |
| [future-plans.md](../future-plans.md) | §10: every item of the order of the reports roadmap has a spec; its candidates and its follow-ups stay |
| [custodial-roadmap.md](../roadmaps/custodial-roadmap.md) | T3: the reconciliation has a report |
| [glossary.md](../glossary.md) | "Custodian reconciliation report": accepted. "Custodian reconciliation" and "Bank reconciliation": point to it. "Demo seed": eleven report grants |
| [features/README.md](README.md), [../README.md](../README.md) | The status; "Current work" names this spec as the open one |

---

## 13. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| Catalog row and grants (R1, R20) | `database/schema/0081_custodian_reconciliation_report.sql`; `src/Infrastructure/Data/DemoCatalog.cs` | integration `AppliedSchema/ReportsSchemaTests.cs`, `TestSeedReportsTests.cs`, `DemoTenantSeedTests.cs`; functional `Reports/GetReportCatalogTests.cs`, `GetTenantReportsTests.cs`, `RevokeTenantReportTests.cs` |
| Binder, request and schedule (R2–R5, R7) | `src/Application/Reports/CustodianReconciliation/CustodianReconciliationBinder.cs`, `CustodianReconciliationReportRequests.cs` | unit `tests/Application.UnitTests/Reports/CustodianReconciliation/CustodianReconciliationBinderTests.cs`; functional `Reports/CustodianReconciliation/RequestCustodianReconciliationReportTests.cs`, `ScheduleCustodianReconciliationReportTests.cs` (with `CustodianReportHttp.cs`) |
| Content (R10–R15) | `CustodianReconciliationReport.cs`, `CustodianReconciliationContent.cs` | unit `CustodianReconciliationReportTests.cs` (with `CustodianReportFixture.cs`) |
| PDF and generation (R6–R9) | `CustodianReconciliationPdf.cs`, `CustodianReconciliationReportGenerator.cs`; `src/Application/CustodianReconciliations/CustodianReconciliationReads.cs` (the read, unchanged); `src/Application/Reports/CustomerPerformance/CustomerPerformancePdf.cs` (the shared layout) | unit `CustodianReconciliationPdfTests.cs`; functional `Reports/CustodianReconciliation/GenerateCustodianReconciliationReportTests.cs` |
| Adviser Portal (R16–R18) | `src/AdviserPortal/src/features/reports/CustodianReconciliationGenerate.tsx`, `ReportsPage.tsx`, `ReportSchedules.tsx`, `ReportHistory.tsx` | `src/features/reports/ReportsPage.test.tsx` (D131) |

---

## 14. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/custodian-reconciliation-report.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-25 | [managed-funds.md](managed-funds.md) | R1: the report prints a run of a fund safekeeping account too. R3, R4, R5: the parameter `fundSafekeepingAccountId` in the place of `safekeepingAccountId`, and its scope. R11: the name of the managed fund in the header. Accepted, not landed |
