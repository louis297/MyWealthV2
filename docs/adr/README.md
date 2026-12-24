---
title: Architecture decision records
status: draft
language: en
created: 2026-09-11
updated: 2026-12-25
---

# Architecture decision records

Short, dated, not re-litigated in place. Copy the template to `NNNN-short-title.md`. Numbers are not reused.

Write an ADR when the choice would surprise a later reader: host, identity, schema lifecycle, keys, tenancy, money. Everyday slice contracts belong in a Feature Spec.

## Index

| ADR | Title | Status |
| --- | --- | --- |
| [0001](0001-use-dotnet-aspire-and-clean-architecture.md) | Aspire + Clean Architecture | accepted |
| [0002](0002-use-mssql-with-aspire.md) | SQL Server hosted by Aspire | accepted |
| [0003](0003-react-redux-typescript-vite-tailwind-frontend.md) | React / Redux / TypeScript / Vite / Tailwind | accepted |
| [0004](0004-money-as-decimal-with-currency.md) | Money = decimal + currency | accepted |
| [0005](0005-shared-database-tenantid-isolation.md) | Shared database + TenantId + dual check | accepted |
| [0006](0006-email-password-jwt-authentication.md) | Identity password store; issuer is 0014 | accepted |
| [0007](0007-baseentity-primary-key-int.md) | Internal int PK + external PublicId | accepted |
| [0008](0008-schema-sql-as-source-of-truth.md) | Versioned SQL is schema truth | accepted |
| [0009](0009-currencies-catalog.md) | Platform currency catalog | accepted |
| [0010](0010-instrument-catalog.md) | Instrument catalog (expanded with instruments spec) | accepted |
| [0011](0011-ledger-cash-holdings-reversal.md) | Ledger direction and reversals (Phase 2) | accepted |
| [0012](0012-user-activation-invite-deferred.md) | UserStatus machine; invitation deferred | accepted |
| [0013](0013-roles-authorization-single-user-table.md) | Four roles, named policies, one table per layer | accepted |
| [0014](0014-openiddict-authorization-code-pkce.md) | OpenIddict in Aspire `identity`; authorization code + PKCE | accepted |
| [0015](0015-idempotency-keys.md) | `Idempotency-Key` on mutating creates (first consumer: `/transactions`) | accepted |
| [0016](0016-bff-for-first-party-portals.md) | BFF holds first-party portal OIDC and tokens | accepted |
| [0017](0017-background-worker.md) | Background worker for async tasks (Hangfire) | accepted |
| [0018](0018-transactional-outbox.md) | Transactional outbox for domain events | accepted |
| [0019](0019-fx-rate-source-and-refresh.md) | FX rate source and refresh (Frankfurter, hourly, pairs) | accepted |
| [0020](0020-account-custody-mode.md) | Custody mode on the Account (`External` / `Custodial`), not on the Tenant | accepted |
| [0021](0021-outside-parties-behind-ports.md) | Outside parties behind ports (pull, store, then use); the simulator host and the `SimulatorOperator` role | accepted |
| [0022](0022-derived-cost-restated-in-place.md) | The cost of a releasing leg is derived and is restated in place by a ledger replay, with a record of every restatement | accepted |
| [0023](0023-accounts-of-a-managed-fund.md) | An Account may belong to a managed fund; Custodial accounts fall into custody pools, each with its own bank account and account at a custodian | proposed |

0010 is accepted and expanded with [features/instruments.md](../features/instruments.md) (landed `9ea2f2a`). Account container: [features/accounts.md](../features/accounts.md) (landed). Posting / cash book: [features/posting.md](../features/posting.md) (landed `79129eb`). Idempotency: ADR 0015 (`accepted`). 0011 remains direction for holdings / security legs. 0016 is **accepted and landed** (`78d7eb4`…`5e85e9c`) with [features/bff-adviser-portal.md](../features/bff-adviser-portal.md). 0018 is **accepted**; implementation follows [features/outbox.md](../features/outbox.md) (accepted). 0019 is **accepted**; implementation follows [features/fx-rates.md](../features/fx-rates.md) (accepted). 0020 is **accepted**; its first slice [features/account-custody-mode.md](../features/account-custody-mode.md) is accepted and landed (2026-11-17). 0021 is **accepted** (2026-11-19), roadmap item F2 of [custodial-roadmap.md](../roadmaps/custodial-roadmap.md); its first slice [features/simulator.md](../features/simulator.md) is accepted, not landed. It amends 0013 decision 1 (five roles) and 0013 carries the amendment. 0022 is **accepted** (2026-11-29), decision Q3 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md), together with its first slice [features/ledger-replay.md](../features/ledger-replay.md) (accepted). It amends 0011 decision 3 (a second exception to "a posted entry is not updated"), and 0011 carries the amendment. 0023 is **proposed** (2026-12-25), questions Q2 and Q3 of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md); it is accepted together with its first slice, [features/managed-funds.md](../features/managed-funds.md) (`review`).
