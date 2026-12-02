---
title: Back Office
status: accepted
language: en
created: 2026-10-24
updated: 2026-12-02
related:
  - ../README.md
  - ../function-plan.md
  - ../architecture.md
  - ../glossary.md
  - back-office.md
  - back-office-instruments.md
  - back-office-ledger.md
  - back-office-advisory-fees.md
---

# Back Office

Platform-ops UI for SystemAdmin. Independent of the Adviser Portal.

The Adviser Portal (`docs/adviser-portal/`) is a first-party firm UI (React + BFF).  
This folder owns the Back Office host only.

| Doc | Owns |
| --- | --- |
| [back-office.md](back-office.md) | Aspire resource, auth model, routes, page slices (accepted 2026-10-25; instruments routes added 2026-11-09) |
| [back-office-instruments.md](back-office-instruments.md) | Instruments catalog management page contract (accepted 2026-11-09) |
| [back-office-ledger.md](back-office-ledger.md) | Ledger check and repair UI (accepted, landed 2026-11-30). The Ledger check page with the Repair action, the ledger replay records, and the close date on the Tenant page, read only. Consumes [ledger-check](../features/ledger-check.md), [ledger-replay](../features/ledger-replay.md) and [period-close](../features/period-close.md); no server change. Step 2 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.3. |
| [back-office-advisory-fees.md](back-office-advisory-fees.md) | Advisory fee runs UI (`review`, 2026-12-02; not a build contract). An "Advisory fee runs" section on the tenant configuration page: the currencies the firm has a schedule in, the newest ten runs and a "Run through a date" form. Consumes [advisory-fee-accrual](../features/advisory-fee-accrual.md), [advisory-fee-collection](../features/advisory-fee-collection.md) and [advisory-fee-at-closure](../features/advisory-fee-at-closure.md); no server change. Step 4 of [advisory-fee-roadmap.md](../roadmaps/advisory-fee-roadmap.md) §8 (AF4). |

Backend verbs stay in Feature Specs (`tenants`, `tenant-admins`, report grants, and later ledger slices).  
The Back Office is a client of the existing `webapi` resource API. It does not replace those endpoints.
