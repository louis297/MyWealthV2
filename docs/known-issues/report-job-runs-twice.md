---
title: "Known issue — two jobs for one report execution can leave it Succeeded with no file"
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

# Known issue: two jobs for one report execution can leave it Succeeded with no file

**Status: open.** Found by [report-batches.md](../features/report-batches.md) ("Found while writing") on 2026-12-08 and again by [trade-confirmation.md](../features/trade-confirmation.md) on 2026-12-09. Read in the code, not reproduced. No fix is decided.

## Problem

`ReportJob.Execute` (`src/Application/Reports/ReportJob.cs`) returns early only when the execution is `Succeeded` or `Failed`. A second job for an execution that is `Queued` or `Running` goes on and makes the PDF again, under the same storage key `{tenantPublicId}/{executionPublicId}.pdf`.

When the second job saves after the first has saved `Succeeded`, its save fails on the row version of `ReportExecutions`. Its catch block then deletes the file at the key, which is the file both jobs wrote, and tries to save `Failed`, which fails on the row version too. The row stays `Succeeded` and the file is gone.

What can queue a second job:

- Hangfire running a job again while the first is still alive (a worker restart, a lost heartbeat).
- The event path of the trade confirmation. When a handler of `OrderFillPosted` or `OrderFillBroken` finds an execution with its event key that is still `Queued`, it queues the job again, in case the first delivery stopped between storing and queuing ([trade-confirmation.md](../features/trade-confirmation.md) R7). An event that is delivered twice while the first job has not started yet queues two jobs.

A report batch does not do this: one job per batch, held by a lock (report-batches R10).

## Symptoms

| Symptom | Cause |
| --- | --- |
| An execution is `Succeeded` and its download is 409 `report_not_ready` | A second job deleted the file after the first had saved |
| A Hangfire job of the queue `reports` failed with a concurrency exception | The second job's save of `Failed` lost to the first job's `Succeeded` |

## Workaround

None by a route for a manual or a scheduled report: ask for the report again. A trade document cannot be made again while its execution is not `Failed` (trade-confirmation R27); set its status to `Failed` in SQL, then retry it.

## Fix (not decided)

A guard in `ReportJob.Execute`: take the execution with a status change from `Queued` to `Running` that only one job can win, and stop when it does not win, before anything is written. A test with two jobs for one execution comes first (red).
