---
title: "Known issue — the lists of report executions and schedules page in memory"
status: open
language: en
created: 2026-12-11
updated: 2026-12-11
related:
  - ../features/reports.md
  - ../features/report-batches.md
  - ../features/trade-confirmation.md
  - ../roadmaps/reports-roadmap.md
---

# Known issue: the lists of report executions and schedules page in memory

**Status: open.** Found by [report-batches.md](../features/report-batches.md) ("Found while writing") on 2026-12-08, and again by [trade-confirmation.md](../features/trade-confirmation.md) on 2026-12-09. Not a fault today; a cost that grows with every execution. No fix is decided.

## Problem

`GET /reports/executions` (`src/Application/Reports/Queries/GetReportExecutions/GetReportExecutions.cs`) reads every execution of the Tenant in the scopes and trigger kinds asked for, with its parameters, and the Adviser of every Customer of the Tenant. It then checks what the caller may see, filters by `customerId`, and pages the list in memory. `GET /reports/schedules` (`GetReportSchedules`) does the same for schedules.

Two items of the reports roadmap add rows faster than any report before them:

- A report batch adds one execution per Customer it is turned on for, per period ([report-batches.md](../features/report-batches.md)).
- The trade confirmation adds one execution per fill, and one more per broken trade ([trade-confirmation.md](../features/trade-confirmation.md)). They are left off the default list by `triggerKind` in SQL (R26), so they cost only when a caller asks for them.

The Reports tab of a Customer page reads the list with `customerId`, so it also loads every execution of the Tenant before it keeps that Customer's.

## Symptoms

| Symptom | Cause |
| --- | --- |
| The History of `/reports` or of a Customer page gets slower as a Tenant makes more reports | Every row is read for every page |
| Page 1 and page 50 take the same time | Paging happens after the read |

## Workaround

None needed at the size of the demo tenant.

## Fix (not decided)

Page both lists in SQL. The visibility of a row depends on the `customerId` or `adviserId` in its stored parameters, so the query needs them as columns or a join it can filter on; that is a change of its own, with its own spec.
