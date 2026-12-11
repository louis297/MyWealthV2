---
title: "Known issue — a failed report is not explained or told to anyone"
status: open
language: en
created: 2026-12-11
updated: 2026-12-11
related:
  - ../features/reports.md
  - ../features/report-schedule-period.md
  - ../features/report-batches.md
  - ../features/trade-confirmation.md
  - ../roadmaps/reports-roadmap.md
---

# Known issue: a failed report is not explained or told to anyone

**Status: open.** Each part is "Still open" in the spec named beside it; they are gathered here because together they mean that a report nobody asked for by hand can fail with nobody knowing. Part of it is follow-up F1 of the [reports roadmap](../roadmaps/reports-roadmap.md). No fix is decided.

## Problem

A `Failed` execution stores its reason (`ErrorMessage`) and a failure kind, `Refused` or `Faulted` (report-schedule-period R24; report-batches R15). Where that reaches a person:

| Where | What a person sees |
| --- | --- |
| `GET /reports/executions` and `GET /reports/executions/{id}`, the History of `/reports`, of a Customer page and of the Customer Portal | The status `Failed`, and no reason. No route returns `ErrorMessage` (report-schedule-period R24) |
| An item of a report batch (`GET /reports/batches/{id}/items`) | The reason of a `Refused` execution; nothing for a `Faulted` one (report-batches R16) |
| A trade document that failed | `Failed` on the fill's documents; a TenantAdmin has it made again (trade-confirmation R27) |

And nobody is told:

- A scheduled run that fails is not tried again; the next run covers the next period (report-schedule-period R19). Nothing tells anyone that the period has no report.
- A report batch with failed items shows its counts on its own page and nowhere else: no notice on the Dashboard.
- A trade document that failed waits until someone opens the fill.
- A document whose event was dead-lettered has no execution at all: [outbox-dead-letter-silent.md](outbox-dead-letter-silent.md).

## Symptoms

| Symptom | Cause |
| --- | --- |
| A Customer has no statement for a quarter, and nobody noticed | The scheduled run or the batch item failed; nothing tells anyone |
| The History shows `Failed` and the person cannot tell why | The reason is stored and not returned |

## Workaround

Read `ErrorMessage` and `FailureKind` of the execution in SQL. Look at the Batches tab of `/reports` after each scheduled batch.

## Fix (not decided)

The reason of a failure on the lists of executions, and a notice of a failed run, batch item or document. The notice belongs with delivery (reports roadmap F1, Q7).
