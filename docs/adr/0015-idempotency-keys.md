---
title: "ADR 0015: Idempotency-Key on mutating creates"
status: accepted
phase: 2
language: en
date: 2026-09-25
updated: 2026-12-06
related:
  - ../architecture.md
  - ../api-design.md
  - 0005-shared-database-tenantid-isolation.md
  - 0008-schema-sql-as-source-of-truth.md
  - ../features/posting.md
  - ../features/transaction-create-routes.md
---

# ADR 0015: Idempotency-Key on mutating creates

Status: accepted (first consumer: posting / `/transactions`)

Cross-cutting HTTP + storage. First consumer is posting create / reverse. Do not invent a second mechanism per Feature Spec.

## Context

A retried `POST` that inserts a cash journal would change `SUM`. Close / reopen / disable / enable are already state-idempotent (already in the target state → 204). Create-style posts are not.

The key must not live only on `Postings`. People creates and later imports will want the same header.

## Decision

1. Clients send `Idempotency-Key` (UUID) on endpoints this ADR lists. The key is a header, not a body field, and is not the resource `PublicId`.
2. Storage is a dedicated table (script when the first consumer is accepted), not a column on each business table.
3. Scope: unique per tenant (`TenantId`). SystemAdmin uses the target tenant of the command. Two callers in the same tenant who reuse a key collide.
4. Same tenant + same key + same request hash → return the **original** status and body. Do not insert a second business row.
5. Same tenant + same key + different hash → **409**.
6. Missing key on a listed endpoint → **400**.
7. Keys persist. Do not expire a ledger key after 24 hours and allow a second insert.
8. First listed endpoints: `POST /transactions`, `POST /transactions/{id}/reverse`.
9. Not listed: GET; `POST …/close` / `reopen` / `disable` / `enable` (state-idempotent). Phase 1 people creates stay unlisted until a later spec opts in.

Request hash covers the business body (and the path / method). Header order and Bearer token are not part of the hash.

## Alternatives considered

| Option | Why not |
| --- | --- |
| Only a unique `reference` on `Transactions` | Import id and retry key are different; reverse has no natural reference |
| Use `PublicId` supplied by the client as the key | Mixes identity with retries; conflicts with server-issued PublicId |
| Per-slice middleware copies | Two tables, two header names |
| Short TTL | A delayed retry after expiry double-posts cash |
| Optional key | Callers that omit it still double-post; the dangerous endpoints must require it |

## Consequences

Posting (and later opted-in creates) need the table in the same schema train as their first script, or an immediately following script. Functional tests must cover replay and hash mismatch.

Portal and Scalar callers must send the header. Construction notes should show a generated UUID per user submit, reused only on retry of that submit.

## Amendment (2026-12-06): the routes that take the header

[features/transaction-create-routes.md](../features/transaction-create-routes.md) replaced `POST /transactions`, the first endpoint of item 8, with one create route per type, and removed it (405). The decision does not change: items 1–7 and 9 hold for every route below. The request hash covers the method, the path and every field of the body, so a key used on one route and sent to another → 409 (transaction-create-routes R8). Records stored for `POST /transactions` are not rewritten.

The ledger routes that require `Idempotency-Key`:

| Routes | Spec |
| --- | --- |
| `POST /transactions/transfer-in`, `/transfer-out`, `/interest`, `/buy`, `/sell`, `/stock-in`, `/stock-out`, `/split`, `/bonus`, `/scrip`, `/opening`, `/opening-holdings`, `/close-out` | [transaction-create-routes](../features/transaction-create-routes.md) R8 |
| `POST /transactions/transfer` | [internal-transfers](../features/internal-transfers.md) R13 |
| `POST /transactions/fx` | [fx-conversions](../features/fx-conversions.md) R19 |
| `POST /transactions/dividend` | [external-income](../features/external-income.md) R20 |
| `POST /transactions/{id}/reverse` | [posting](../features/posting.md) R21 |

Other specs opt in with the same mechanism for their own creates: `POST /orders`, `POST /withdrawals`, `POST /in-kind-transfers`, `POST /adjustment-requests` and `POST /accounts/{accountId}/closures` ([api-design.md](../api-design.md) §6, §7).

## Links

- Feature specs: [features/posting.md](../features/posting.md)
- Related ADRs: 0005 (tenant scope), 0008 (SQL script)
---
