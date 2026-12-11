---
title: "Known issue — a dead-lettered outbox event is silent"
status: open
language: en
created: 2026-12-11
updated: 2026-12-11
related:
  - ../features/outbox.md
  - ../features/trade-confirmation.md
  - refresh-grant-skips-status-check.md
  - ../roadmaps/reports-roadmap.md
---

# Known issue: a dead-lettered outbox event is silent

**Status: open.** Found by [trade-confirmation.md](../features/trade-confirmation.md) ("Found while writing") on 2026-12-09. A manual replay is "Still open" in [outbox.md](../features/outbox.md). No fix is decided.

## Problem

`OutboxProcessor` (`src/Infrastructure/Data/OutboxProcessor.cs`) tries a message five times. After the fifth failure the row of `OutboxMessages` becomes `DeadLettered` with the message of the exception, and nothing else happens: no log line, no execution, no page, no route. Nothing tries it again.

Since the trade confirmation, two kinds of work ride on the outbox:

- A trade confirmation or a trade cancellation notice. When the handler of `OrderFillPosted` or `OrderFillBroken` fails five times, no execution is stored, so the document is never made and no list shows a failure. A person can only have a document made again from a `Failed` execution (trade-confirmation R27), and there is none.
- The revocation of tokens after a disable or a password change. That case is [refresh-grant-skips-status-check.md](refresh-grant-skips-status-check.md).

The outbox also delivers 20 messages every 10 seconds, one queue for everything, so a burst of postings delays a confirmation; that is a delay, not a loss.

## Symptoms

| Symptom | Cause |
| --- | --- |
| A fill is posted for a Customer the report is turned on for, and the fill has no document, not even a failed one | The event was dead-lettered |
| `SELECT * FROM OutboxMessages WHERE Status = 'DeadLettered'` returns rows | Each is a message that will never be delivered |

## Workaround

Find the rows in SQL. To deliver one again, set its `Status` to `Failed` and its `RetryCount` to 0; the next run of the outbox job picks it up. Fix the cause first, or it dead-letters again.

## Fix (not decided)

A replay of a dead-lettered message by a person, and a notice that one exists (outbox "Still open"; reports roadmap F1 for the notice of a document that failed).
