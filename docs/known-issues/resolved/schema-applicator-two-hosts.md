---
title: "Known issue — two hosts run the schema applicator without a lock"
status: resolved
language: en
created: 2026-11-19
updated: 2026-12-07
related:
  - ../../adr/0008-schema-sql-as-source-of-truth.md
  - ../../architecture.md
  - ../../deployment.md
---

# Known issue: two hosts run the schema applicator without a lock

**Status: resolved.** Fixed on 2026-12-07: the applicator takes a SQL Server application lock ([ADR 0008](../../adr/0008-schema-sql-as-source-of-truth.md) amendment 2026-12-07). Seen only on a first Development start against an empty database; the VPS start order already avoided it.

## Problem

`webapi` and `worker` both run `SchemaApplicator.ApplyAsync` at start-up ([ADR 0008](../../adr/0008-schema-sql-as-source-of-truth.md) amendment 2026-11-19). The applicator reads `SchemaVersions`, then runs each pending script and records it. Until the fix it took no database lock.

Under the Development AppHost both hosts wait only for the database server. On an empty database both could see the same script as pending and run it at the same time. The second `CREATE` failed, and that host exited at start-up.

On the VPS, compose starts `worker` only after `webapi` is healthy ([deployment.md](../../deployment.md) §8), so the `worker` found nothing pending.

## Symptoms (before the fix)

| Symptom | Cause |
| --- | --- |
| On a first `dotnet run --project src/AppHost`, `webapi` or `worker` stops with `There is already an object named '…' in the database` or a duplicate key on `SchemaVersions` | Both hosts ran the same pending script |
| Starting the stopped host again works | The other host finished every script |

## Fix

`ApplyAsync` first takes the application lock `MyWealthV2.SchemaApplicator` (`sp_getapplock`, exclusive, session owner) on its own connection, and holds it while it reads `SchemaVersions` and runs the pending scripts. A second host waits for the lock, then finds nothing pending. It waits at most 10 minutes, then fails at start-up. The lock ends with the session, so a host that dies while it holds the lock does not block the next start.

`SchemaApplicatorLockTests.TwoApplicatorsStartingTogetherOnAnEmptyDatabaseBothSucceed` starts two applicators on an empty database so that both read `SchemaVersions` before either runs a script, and checks that both succeed and each script is recorded once.

Of the two fixes this note listed, the lock was chosen: it covers every host that runs the applicator, under the AppHost and under compose, with no start order to keep in step. The `worker` keeps its own applicator call.
