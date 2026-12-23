---
title: Architecture
status: draft
language: en
created: 2026-09-11
updated: 2026-12-24
related:
  - README.md
  - glossary.md
  - function-plan.md
  - domain-model.md
  - database-design.md
  - api-design.md
  - adr/0014-openiddict-authorization-code-pkce.md
  - features/dividends.md
  - features/compliance-role.md
  - features/due-diligence-reliance.md
---

# Architecture

This document owns **hosts, layers, ports, and cross-cutting behaviour**. Scope and phasing live in [function-plan.md](function-plan.md). Aggregates and invariants live in [domain-model.md](domain-model.md). Tables live in [database-design.md](database-design.md). HTTP conventions and the resource catalog live in [api-design.md](api-design.md). Session protocol detail lives in [ADR 0014](adr/0014-openiddict-authorization-code-pkce.md); this file only places the host.

**Product:** MyWealthV2.

Same rule as the function plan: if a later phase will use it and today’s design would have to change, ship the final infrastructure now. If later use or shape is not decided, wait.

Phase 1 closes the platform base: tenants, session, four roles, people, currency catalog, Adviser Portal shell. The ledger is a Phase-2 domain. Accepted ledger slices: Instruments (`0010`, landed `9ea2f2a`), Accounts (`0012`, landed `3e8b8f3`), posting / `/transactions` (`0013_transactions.sql`, landed `79129eb`). Holdings wait for their spec.

---

## 1. Style

Clean Architecture + CQRS (MediatR), hosted by .NET Aspire.

```mermaid
flowchart LR
  Browser[Browser] --> Bff[bff-adviser-portal]
  Browser --> Scalar[Scalar]
  Bff -->|HTML /api cookie| Portal[adviser-portal]
  Bff -->|OIDC code + refresh| Id[src/IdentityHost identity]
  Bff -->|Bearer resource API| Web[src/Web webapi]
  Scalar --> Web
  Web --> App[src/Application]
  App --> Domain[src/Domain]
  App --> Infra[src/Infrastructure]
  Id --> Infra
  Infra --> Domain
  Infra --> Sql[(SQL Server MyWealthDbV2)]
  AppHost[src/AppHost] -.-> Id
  AppHost -.-> Web
  AppHost -.-> Sql
  Browser --> Bo[back-office]
  Bo -->|OIDC code + refresh| Id
  Bo -->|Bearer resource API| Web
  Browser --> Sim[simulator]
  Sim -->|OIDC code, no API token| Id
  Sim --> SimSql[(SQL Server MyWealthSimulatorDb)]
  AppHost -.-> Bff
  AppHost -.-> Portal
  AppHost -.-> Bo
  AppHost -.-> Sim
```

Rules that stay true:

- `Domain` has no project references. Entities are hand-written, not scaffolded from the database.
- `Application` depends only on `Domain` and abstractions it owns.
- `Infrastructure` implements those abstractions and maps to existing tables with Fluent API.
- `Web` (`webapi`) is the resource-API composition root. Endpoints dispatch MediatR only.
- `IdentityHost` (`identity`) is the authorization-server composition root: OpenIddict + hosted login.
- New write / read use cases are scaffolded with `dotnet new ca-usecase`.

The frontend is an independent React application (React + Redux Toolkit + TypeScript + Vite + Tailwind). Portals **do not issue tokens**. The browser talks to `bff-adviser-portal`. That host redirects to `identity`, holds access and refresh tokens, and calls `webapi` with Bearer (ADR 0016).

Portals:

- **Adviser Portal** — only frontend in Phase 1. OIDC client id `adviser-portal` is held by `bff-adviser-portal`, not by the browser.
- Customer Portal — second BFF + client on the same authorization server; accepted ([customer-portal/customer-portal.md](customer-portal/customer-portal.md), [features/bff-customer-portal.md](features/bff-customer-portal.md))
- Back Office — landed ([backoffice/back-office.md](backoffice/back-office.md)). Blazor host `back-office` with MudBlazor (no BFF). Scalar remains. Back Office is the only client that issues SystemAdmin a code; `adviser-portal` refuses SystemAdmin (identity-auth §4.2).

- Simulator — landed 2026-11-19 ([features/simulator.md](features/simulator.md), [ADR 0021](adr/0021-outside-parties-behind-ports.md)). Plays the outside parties. Own database `MyWealthSimulatorDb`; references no platform `Domain`, `Application`, `Infrastructure` or `Web`. Confidential client `simulator`, signed in only by `SimulatorOperator`; keeps no token and never calls `webapi`.

Aspire resource names must not be generic (`Frontend`, `Web`). Hosts: `identity`, `webapi`, `adviser-portal`, `bff-adviser-portal`, `customer-portal`, `bff-customer-portal`, `back-office`, `worker`, `simulator`. Phase 1 does **not** split a separate identity **database**.

One AppHost orchestrates every resource. Separate projects are separate processes. Each ASP.NET project has its own Kestrel and port. Aspire does not merge two projects onto one Kestrel.

---

## 2. Solution map

| Project | Path | Responsibility |
| --- | --- | --- |
| AppHost | `src/AppHost` | Aspire graph: `dbserver`, `MyWealthDbV2`, `identity`, `webapi`, `adviser-portal`, `bff-adviser-portal`, `customer-portal`, `bff-customer-portal`, `back-office`, `worker` |
| IdentityHost | `src/IdentityHost` | Authorization-server composition root; OpenIddict; hosted login |
| Web | `src/Web` | Resource-API composition root; Minimal API; OpenAPI / Scalar; Bearer validation. Portal CORS removed (`5e85e9c`); browser does not call `webapi` |
| Application | `src/Application` | Commands / queries, validation, pipeline, DTOs, named-policy map, port interfaces |
| Domain | `src/Domain` | Entities, value objects (including `Money`), events, enumerations. No session-protocol types |
| Infrastructure | `src/Infrastructure` | EF mapping, Identity user store, OpenIddict EF stores, interceptors, schema applicator, port adapters |
| Shared | `src/Shared` | Aspire resource-name constants |
| ServiceDefaults | `src/ServiceDefaults` | Health, OpenTelemetry, service discovery |
| BffAdviserPortal | `src/BffAdviserPortal` | Adviser Portal session edge. Confidential client holder. Cookie + OIDC + YARP |
| BffCustomerPortal | `src/BffCustomerPortal` | Customer Portal session edge (accepted). Confidential client holder. Cookie + OIDC + HttpClient proxy |
| BackOffice | `src/BackOffice` | SystemAdmin UI. Blazor + MudBlazor. Confidential client `back-office`. Cookie + OIDC. Calls `webapi` with Bearer. No BFF |
| Worker | `src/Worker` | Background worker. Hangfire Server for async and recurring work (ADR 0017). First consumer: Reports. Also runs the schema applicator at start-up (ADR 0008 amendment 2026-11-19) |
| Schema | `src/Schema` | Schema applicator library (moved out of `Infrastructure` by [features/simulator.md](features/simulator.md)). Used by `webapi`, `worker` and `simulator`, each for its own database |
| Simulator | `src/Simulator` | Outside parties for manual tests and demos. Control port behind sign-in, party port on the internal network, own database |
| AdviserPortal | Independent frontend | Vite SPA. No tokens. OIDC client id `adviser-portal` is not held here |
| CustomerPortal | Independent frontend | Vite SPA (accepted). No tokens. OIDC client id `customer-portal` is not held here |
| Tests | `tests/*` | Domain unit, application unit, infrastructure integration, functional |

`ApplicationDbContext` includes the Identity **user** store and the OpenIddict EF stores. **Both hosts share the same mappings and the same database.** Do not use `IdentityRole` / `AspNetRoles`.

---

## 3. Request paths

Three processes for a portal session, plus the resource API. Do not add a custom `POST /auth/login` that issues tokens.

### 3.1 Authorization server (OpenIddict, process `identity`)

Hosted in `src/IdentityHost` (ADR 0014). Aspire resource name: `identity`.

| Surface | Choice |
| --- | --- |
| Protocol | OpenIddict **defaults, do not remap**: `/.well-known/openid-configuration`, `/.well-known/jwks`, `/connect/authorize`, `/connect/token`, `/connect/revocation`, `/connect/logout` (plus default `/connect/userinfo`). Callers follow discovery; do not hard-code |
| Hosted login | Password page on `identity`: email + password + tenantCode (SystemAdmin omits tenantCode) |
| Client | Four confidential clients. `adviser-portal` is held by `bff-adviser-portal`. `back-office` is held by `src/BackOffice`. `customer-portal` is held by `bff-customer-portal` (accepted). Authorization code + PKCE + refresh. No password grant. The fourth, `simulator`, is held by `src/Simulator`: code + PKCE, scopes `openid profile email` only, no refresh, no `api` (identity-auth §4.2). |
| Access | Short-lived JWT. **Asymmetric** signing. Public keys on JWKS |
| Refresh | OpenIddict token store. Revoked on logout (at once), and on password change and disable (when the outbox delivers the event). Rotated when presented. No custom `RefreshTokens` table |
| Scopes | `openid`, `profile`, `offline_access`, `api`. Role and tenant are JWT claims, not scopes. Permissions are not expanded into the token |

The login gate on the authorization server reads domain invariants: tenant enabled, `UserStatus = Active`, valid Identity link, then the client × role allow-list. `adviser-portal` issues a code only to TenantAdmin and Adviser. `back-office` issues a code only to SystemAdmin. `customer-portal` issues a code only to Customer. SystemAdmin may complete login with no tenantCode. Adviser-management resource policies stay 403.

IdentityHost isolates the two first-party clients with a per-client cookie scheme (identity-auth §4.3). `/connect/authorize` and hosted `/login` authenticate and sign in only against the scheme for the current `client_id`. `/connect/logout` signs out only that scheme. A login on one client does not silently authenticate the other. This is server-side; clients do not send a special parameter.

The BFF redeems the adviser-portal code and stores tokens. The SPA does not. It does not own a password form that issues tokens. Contract: [features/bff-adviser-portal.md](features/bff-adviser-portal.md). The Back Office host redeems its own code the same way and calls `webapi` with Bearer. Contract: [backoffice/back-office.md](backoffice/back-office.md).

### 3.2 Resource API (`webapi`)

Minimal API → MediatR. Pipeline order:

Logging → UnhandledException → Authorization → Validation → Performance → Handler

Save interceptors and domain-event delivery:

- `AuditableEntityInterceptor` is the only registered save interceptor.
- Domain events are written to `OutboxMessages` in the same database transaction as the business changes (ADR 0018, accepted). Immediate post-`SaveChanges` MediatR dispatch is removed. Implementation follows [features/outbox.md](features/outbox.md).
- `Payload` is the serialised domain event. `TenantId` is also a column so the worker can set tenant context without parsing JSON.
- Delivery is at-least-once from the `worker` (ADR 0017). The worker claims by `Status`, publishes via MediatR in a new scope, then sets `Processed`, `Failed`, or `DeadLettered`. Handlers must be idempotent.
- A handler failure does not roll back the original command. Token revocation remains eventually consistent, but the event is no longer lost. See [adr/0018-transactional-outbox.md](adr/0018-transactional-outbox.md) and [fixes/domain-event-dispatch.md](fixes/domain-event-dispatch.md).

Writes to Tenant / User check `RowVersion`. Conflict maps to HTTP 409.

Bearer tokens are accepted only from `identity` (discovery / JWKS). `/users/me` lives on `webapi`; it is not a token endpoint. Login-page cookies stay on the `identity` origin. `webapi` returns 401 on auth failure and never redirects to the login page.

Application authorization (ADR 0013): named policies on endpoints; `RolePermissions` mapped in code; assignment scope (this tenant / own customers) enforced in the handler. Do not register empty ledger policy names in Phase 1. A sixth role, `ComplianceOfficer`, is a person of one Tenant who signs in on `adviser-portal`. `RolePermissions` takes one more input, whether the caller's Tenant reserves compliance, and a request asks through its caller, `ICurrentUser.Holds(policy)`: the map is still code, and a TenantAdmin of a Tenant that reserves compliance holds none of the eight compliance permissions ([features/compliance-role.md](features/compliance-role.md) R2, R15, R18; accepted 2026-12-17, landed 2026-12-17).

### 3.3 How OpenIddict is hosted

**Phase 1 hosts OpenIddict as its own Aspire resource `identity`.** Two Kestrel processes, one SQL database (`MyWealthDbV2`), one Infrastructure mapping set. Not a second identity database.

```text
AppHost
  dbserver (SQL container)
    └── MyWealthDbV2          connection string → identity and webapi
  identity                    src/IdentityHost
    ├── OpenIddict            default /connect/* + discovery + JWKS
    └── hosted login          email + password + tenantCode
  webapi                      src/Web
    └── resource API          MediatR + Bearer
  bff-adviser-portal          src/BffAdviserPortal
    └── cookie + OIDC + /api proxy
  adviser-portal              Vite SPA (no tokens)
  bff-customer-portal         src/BffCustomerPortal (accepted)
    └── cookie + OIDC + /api proxy
  customer-portal             Vite SPA (accepted, no tokens)
```

Aspire does three things for the session stack:

1. Injects the `MyWealthDbV2` connection string into `identity` and `webapi`. The BFF does not run the applicator.
2. Publishes service-discovery URLs for `identity` (issuer), `webapi`, `bff-adviser-portal`, and `adviser-portal`, so redirect URIs and the OIDC authority match.
3. In Development, adds the BFF callback origin and the Scalar origin to client redirects. The browser does not call `webapi` for the product path.

The schema applicator runs at `webapi` start-up and at `worker` start-up (ADR 0008 amendment 2026-11-19). `identity` does not run it. The applicator holds a SQL Server application lock while it applies, so when both hosts start together the second waits and then finds nothing pending (ADR 0008 amendment 2026-12-07).

### 3.4 Phase 1 configuration (locked here; package versions and lifetimes are not)

| Item | Choice |
| --- | --- |
| Packages | OpenIddict ASP.NET Core + official EF store (follow the package tables; do not invent `RefreshTokens`) |
| Issuer | Base URL of `identity` (Aspire service discovery in Development; a stable HTTPS name in production) |
| Keys | Asymmetric signing. Development certificate is allowed. Production certificate; private key is not committed. APIs validate via JWKS. `UseLocalServer()` is not the default validation path |
| Client | One `OpenIddictApplications` row: `ClientId = adviser-portal`, confidential + PKCE, password grant off. Secret in Aspire config, not in git |
| Redirect | `{bffOrigin}/signin-oidc`. Post-logout `{bffOrigin}/`. `{bffOrigin}` is the BFF https browser entry. A `*.dev.localhost` alias is upserted only when that host is a browser entry. Do not lock the Development launchSettings port |
| Scopes | `openid`, `profile`, `offline_access`, `api` |
| Tokens | Short-lived JWT access. Refresh in `OpenIddictTokens`. Absolute / sliding lifetimes belong in the identity-auth Feature Spec |
| Login page | Razor Pages at `/login` on `identity`. Validates with `UserManager`, then returns to the authorization-code flow |
| Claims | `sub` = user PublicId, `email`, `role`, `tenant_id`, `tenant_code` (tenant claims empty for SystemAdmin) |
| Resource API | `webapi` uses JwtBearer / OpenIddict validation against the `identity` issuer and JWKS. No second symmetric key that mints tokens |
| Seed | Client row: SQL or startup seed. People and passwords still go through `UserManager` |
| Revocation | `webapi` handles domain events and writes the shared OpenIddict store through a port. Logout revokes on `identity`. A later identity-database split replaces that port only |

Access lifetime is 15 minutes. Refresh lifetime is 14 days absolute. Hosted login is Razor Pages at `/login`. See identity-auth.

---

## 4. Local runtime

```bash
dotnet run --project src/AppHost
```

| Resource | Name | Notes |
| --- | --- | --- |
| SQL Server container | `dbserver` | `RunAsContainer` |
| Database | `MyWealthDbV2` | Aspire `AddDatabase` name = SQL name = connection-string name injected into `identity` and `webapi` |
| Authorization server | `identity` | OpenIddict + hosted login |
| Web API | `webapi` | Scalar at `/scalar`; Bearer only |
| Adviser Portal | `adviser-portal` | Vite frontend. No OIDC client in the browser |
| Adviser Portal BFF | `bff-adviser-portal` | `src/BffAdviserPortal`. Cookie session, code exchange, `/api` proxy |
| Customer Portal | `customer-portal` | Vite frontend (accepted). No OIDC client in the browser |
| Customer Portal BFF | `bff-customer-portal` | `src/BffCustomerPortal` (accepted). Cookie session, code exchange, `/api` proxy |
| Simulator | `simulator` | `src/Simulator`. Control endpoint with Scalar; `party` endpoint; database `MyWealthSimulatorDb` on `dbserver` |

**Database lifecycle (ADR 0008)**

- Source of truth: versioned SQL under `database/schema/` plus `SchemaVersions`.
- Startup runs the schema applicator for scripts not yet recorded. The default path does **not** `EnsureDeleted`.
- Local reset is an explicit command: drop → scripts → seed.
- Reference data (currencies, sample tenant rows, optional OpenIddict client) may be SQL or startup seed.
- Identity users and passwords go through `UserManager` (hashes are not hand-written into SQL).

EF does **not** generate migrations. `IEntityTypeConfiguration` maps only.

identity-auth scripts: SchemaVersions, Identity user tables, OpenIddict tables, Tenants (no ReportingCurrency), Users, UserTokens. Currencies slice adds `0008_currencies.sql` and `0009_tenants_reporting_currency.sql`. Instruments slice adds `0010_instruments.sql`. Accounts slice adds `0012_accounts.sql`. Phase 1 scripts do not include Holdings, Transactions, a custom RefreshTokens table, or AspNetRoles.

---

## 5. Cross-cutting

| Concern | Choice | Where |
| --- | --- | --- |
| Authentication | OpenIddict authorization code + PKCE; hosted login; short JWT + revocable refresh | `identity` issues; `webapi` validates; Infrastructure is shared |
| Login key | Non-SystemAdmin must send tenantCode. Email unique inside a tenant. SystemAdmin email unique globally | Hosted login + Domain lookup |
| Authorization | Named policies + code Role → permission; scope in the handler | `webapi` endpoints + Application (ADR 0013) |
| Tenancy | Shared database + row `TenantId` + **database FK** + application dual check + EF global query filter (safety net) + isolation tests | Everywhere. No SQL RLS, database-per-tenant, schema-per-tenant, or subdomain in Phase 1. See [fixes/tenant-query-filter.md](fixes/tenant-query-filter.md) |
| Currency | `Currencies` catalog + in-memory `ICurrencyCatalog` | Domain rules + Infrastructure |
| Instruments / market / FX | Tenant instrument catalog. `IMarketData` reads `InstrumentPrices`. `IFxRate` reads `FxRates` | [features/instruments.md](features/instruments.md), [features/instrument-prices.md](features/instrument-prices.md), [features/fx-rates.md](features/fx-rates.md) |
| Keys | Internal `int` identity; HTTP uses `PublicId` UUID | Domain / database / API |
| Money | `Money` value object in Domain; no balance column in Phase 1 | Domain |
| Validation | FluentValidation + database constraints + entity invariants | Use case + SQL + Domain |
| Mapping | AutoMapper (may keep) | Application |
| Errors | Rule / validation 400; unauthenticated or cannot complete login 401; policy 403; invisible / cross-tenant 404; concurrency 409 | `webapi` |
| Observability | Aspire / OpenTelemetry defaults | ServiceDefaults |
| CORS | No portal CORS on `webapi` (`5e85e9c`). BFF does not add credentialed CORS. Scalar stays on the `webapi` origin | `webapi` |
| Files | Two file stores, each behind a port and under a root of its own: reports (`IReportFileStore`; `worker` writes, `webapi` reads) and copies of identity documents (`IIdentityDocumentStore`; `webapi` only; accepted 2026-12-13, landed 2026-12-14). A key is made of ids and names no person. No byte of a file, no file name and no document number goes to a log | [features/reports.md](features/reports.md) §6.3, [features/due-diligence-evidence.md](features/due-diligence-evidence.md) §7.1 |
| Ports | See §6 | Defined in Application, implemented in Infrastructure |

Tenant resolution: login requires tenantCode except for SystemAdmin. The JWT carries tenant PublicId and `tenantCode` (empty for SystemAdmin). An EF global query filter on tenant-scoped entities acts as a safety net. The filter is engaged only after a tenant id is known (`ITenantIdAccessor` on the `DbContext`). Until then it matches every row, so login lookup, the current-user load, schema tests, and seeders keep working. A tenant-code login and a MediatR request engage it before the user or handler query. The report job and the disabled-tenant token revoke engage it from the row they just loaded. SystemAdmin has no tenant, so the filter stays disengaged and the handler predicate remains the control. `IgnoreQueryFilters()` is the escape hatch for a query that must cross tenants while the filter is engaged. Request handling must **not** trust only the filter. Repositories / handlers tighten to the current tenant again (dual check). Isolation tests are a CI gate.

API paths and JSON use PublicId only. Internal code still uses `int`.

Password change, disable, and logout revoke that subject’s OpenIddict tokens. The User aggregate does not hold tokens. Logout revokes at once. Password change, person disable and tenant disable revoke when the outbox delivers the domain event ([features/outbox.md](features/outbox.md)); until then an existing refresh token still works, because the token endpoint does not re-check status on a refresh grant. `webapi` does re-check: the current-user load applies `LoginEligibility` to the person and tenant rows on every request, so an access token for a disabled person or tenant is refused at once, even when the outbox event is late or dead-lettered ([features/identity-auth.md](features/identity-auth.md) §4.5). After a tenant is disabled, that Code must not complete login, and existing refresh fails once the event is delivered. Disabling a tenant does **not** bulk-update `User.Status`. Person status is independent; login checks both.

---

## 6. Ports

| Port | Ships | Notes |
| --- | --- | --- |
| `IApplicationDbContext` | Phase 1 | EF entry |
| `ICurrencyCatalog` | Phase 1 | In-memory catalog. Hot path does not JOIN `Currencies` |
| `IEmailSender` | Phase 1, no-op | Invite / reset seam. No send use case this phase |
| `IIdentityService` (or equivalent) | Phase 1 | Create / verify / change-password for Identity users. OpenIddict protocol stays out of Domain |
| Token-revocation port | Phase 1 | `webapi` writes the shared OpenIddict store today. Replace the adapter if the identity database splits later |
| `IMarketData` | Phase 3 instrument-prices | `TryGetPrice(instrumentId, asOf?) → Money?`. Missing → empty, not 0. `TryGetPriceDetail` returns the same row with its date and source; `ListPricesAsync` lists the stored rows of one instrument, newest first ([features/market-data-history.md](features/market-data-history.md)). Implemented against local `InstrumentPrices` table (EODHD daily job at 12:00 UTC). See [features/instrument-prices.md](features/instrument-prices.md). |
| `IBankFeed` | Custodial roadmap B3 (deposit-matching) | The first outside party port ([ADR 0021](adr/0021-outside-parties-behind-ports.md)). `GetStatementLinesAsync(connection, accountNumber, cursor, limit)` → a page of statement lines and a new cursor, or a failure kind. Infrastructure picks the adapter by the bank connection's configured `Adapter` (`Simulator` → `SimulatorBankFeed`, HTTP with `X-Api-Key`). Called only by the `worker`. See [features/deposit-matching.md](features/deposit-matching.md). |
| `IBankPayments` | Custodial roadmap B6 (withdrawals) | The first outgoing port behind [ADR 0021](adr/0021-outside-parties-behind-ports.md) (rules 12–14). `SendAsync(request)` asks the bank of a connection to make one payment from a trust account, with the instruction's PublicId as the idempotency key on every retry; the answer is `Accepted(paymentId)`, `Rejected(reason)` or a failure kind. Infrastructure picks the adapter by the connection's `Adapter` (`Simulator` → `SimulatorBankPayments`, HTTP with `X-Api-Key`). Called only by the `worker`'s bank statement sync job, before its pull ([features/withdrawals.md](features/withdrawals.md)). |
| `IMarketPrices` | Custodial roadmap step 10a (simulated-instruments) | The market data party port ([ADR 0021](adr/0021-outside-parties-behind-ports.md) rules 1–4). `GetPricesAsync(connection)` → the current price of every instrument the party prices, in one call, or a failure kind. Infrastructure picks the adapter by the market data connection's configured `Adapter` (`Simulator` → `SimulatorMarketPrices`, HTTP with `X-Api-Key`). The `worker` stores each price in `InstrumentPrices` under the platform's UTC date; `IMarketData` reads it as any other price. An instrument whose symbol ends with a connection's suffix is priced only through this port, never by EODHD. See [features/simulated-instruments.md](features/simulated-instruments.md). |
| `ICorporateActionFeed` | Custodial roadmap step 10b (corporate-actions) | The issuer's port ([ADR 0021](adr/0021-outside-parties-behind-ports.md) rules 1, 5–8). `GetAnnouncementsAsync(connection, cursor, limit)` → a page of corporate action announcements after the feed's cursor, or a failure kind. Infrastructure picks the adapter by the market data connection's configured `Adapter` (`Simulator` → `SimulatorCorporateActionFeed`, HTTP with `X-Api-Key`). Announcements are stored once per (connection, outside id), then processed into Tenant corporate actions in their own step. |
| `IBrokerOrders` | Custodial roadmap step 11 (orders) | The broker's outgoing port ([ADR 0021](adr/0021-outside-parties-behind-ports.md) rules 12–14). `PlaceAsync(connection, order)` → `Accepted(brokerOrderId)`, `Rejected(reason)` or a failure kind; `CancelAsync(connection, clientOrderId)` → `Accepted`, `TooLate`, `UnknownOrder` or a failure kind. The order's PublicId is the client order id on every retry. Called only by the `worker`. Infrastructure picks the adapter by the broker connection's configured `Adapter` (`Simulator` → `SimulatorBrokerOrders`, HTTP with `X-Api-Key`). See [features/orders.md](features/orders.md) |
| `IBrokerFeed` | Custodial roadmap step 11 (orders) | The broker's inbound port ([ADR 0021](adr/0021-outside-parties-behind-ports.md) rules 1, 5–8). `GetReportsAsync(connection, cursor, limit)` → a page of execution reports (fills, cancellations, expiries, settlements) after the connection's cursor, or a failure kind. Adapter `SimulatorBrokerFeed`. Reports are stored once per (connection, outside id), then processed in their own step. See [features/orders.md](features/orders.md) |
| `ICustodianFeed` | Custodial roadmap step 14 (in-kind-transfers) | The custodian's inbound port ([ADR 0021](adr/0021-outside-parties-behind-ports.md) rules 1, 5–8). `GetMovementsAsync(connection, accountNumber, cursor, limit)` → a page of custody movements after the safekeeping account's cursor with the custodian's positions at that cursor, or a failure kind. Adapter `SimulatorCustodianFeed`. Movements are stored once per (connection, outside id) and processed afterwards. See [features/in-kind-transfers.md](features/in-kind-transfers.md). |
| `ICustodianTransfers` | Custodial roadmap step 14 (in-kind-transfers) | The custodian's outgoing port ([ADR 0021](adr/0021-outside-parties-behind-ports.md) rules 12–14). `SendAsync(request)` sends one in-kind transfer instruction with the transfer's PublicId as the instruction id → `Accepted(custodianTransferId)`, `Rejected(reason)` or a failure kind. Adapter `SimulatorCustodianTransfers`. |
| `ICustodianElections` | Custodial roadmap step 15 (dividends) | The custodian's port for reinvestment elections ([ADR 0021](adr/0021-outside-parties-behind-ports.md) rules 12–14). `SubmitAsync` sends how many shares of a safekeeping account take part in a dividend's reinvestment plan, keyed by the corporate action's PublicId; the answer is `Accepted`, `Rejected` with a reason, or a failure. One adapter, `SimulatorCustodianElections`, on `worker` only ([features/dividends.md](features/dividends.md)) |
| `IFxRate` | Phase 3 fx-rates | `GetRate(from, to, asOf?)`. Same currency = 1. Missing pair → `FxRateNotFoundException`. `ListRatesAsync` lists the stored rows of one directed pair, newest first ([features/market-data-history.md](features/market-data-history.md)). Implemented against local `FxRates` table (Frankfurter hourly job, and the daily `fx-rate-history-sync`). See [features/fx-rates.md](features/fx-rates.md). |
| `IIdentityDocumentStore` | KYC roadmap KY2 (due-diligence-evidence), accepted 2026-12-13, landed 2026-12-14 | The store of the copies of identity documents: `SaveAsync`, `OpenReadAsync` and `DeleteIfExistsAsync` by a key `{tenantPublicId}/{filePublicId}`. A port to the platform's own disk, not to an outside party, so ADR 0021 does not apply. One adapter, `IdentityDocumentFileStore`, on the folder `DueDiligence:Documents:StorageRoot`, registered on `webapi` only. It shares nothing with `IReportFileStore`, the port of the report files ([features/reports.md](features/reports.md) §6.3), which this table did not list. See [features/due-diligence-evidence.md](features/due-diligence-evidence.md) §7.1 |
| `IScreeningChecks` | KYC roadmap KY6 (due-diligence-screening), accepted 2026-12-14, landed 2026-12-15 | The screening provider's port ([ADR 0021](adr/0021-outside-parties-behind-ports.md) rules 1, 12, 13). `ScreenAsync(connection, check)` sends one check, the screening's PublicId with a name and a date of birth, and returns `Answered(reference, hits, more)` or a failure kind (`Unreachable`, `Timeout`, `Unauthorized`, `Unavailable`, `BadResponse`). The response is the answer, stored before it is used; there is no feed and no cursor. Called from the `worker` only. Adapter `SimulatorScreeningChecks` ([features/due-diligence-screening.md](features/due-diligence-screening.md) R18 to R21) |
| `IScreeningConnections` | KYC roadmap KY6 (due-diligence-screening), accepted 2026-12-14, landed 2026-12-15 | The configured screening connections: name, adapter and country (`ScreeningConnections:{name}`), read on `webapi` and `worker`; the address and the key are on `worker` only ([features/due-diligence-screening.md](features/due-diligence-screening.md) R5 to R7) |
| `IIdentityChecks` | KYC roadmap KY9 (due-diligence-identity-checks), accepted 2026-12-16, landed 2026-12-16 | The identity check provider's port ([ADR 0021](adr/0021-outside-parties-behind-ports.md) rules 1, 12, 13). `CheckAsync(connection, check)` sends one check, the identity check's PublicId with a name, a date of birth and, when the check names one, the type, the issuing country, the number and the expiry date of one identity document, and returns `Answered(reference, results)` or a failure kind (`Unreachable`, `Timeout`, `Unauthorized`, `Unavailable`, `BadResponse`). The response is the answer, stored before it is used; there is no feed and no cursor. Called from the `worker` only. Adapter `SimulatorIdentityChecks` ([features/due-diligence-identity-checks.md](features/due-diligence-identity-checks.md) R18 to R21) |
| `IIdentityCheckConnections` | KYC roadmap KY9 (due-diligence-identity-checks), accepted 2026-12-16, landed 2026-12-16 | The configured identity check connections: name, adapter and country (`IdentityCheckConnections:{name}`), read on `webapi` and `worker`; the address and the key are on `worker` only ([features/due-diligence-identity-checks.md](features/due-diligence-identity-checks.md) R5 to R7) |

Do not add a port whose surface is still open. Do add a port (or value object) when later use is certain and omitting it would force a Phase-1 redesign (`Money`, `ICurrencyCatalog`, no-op `IEmailSender`).

Outside parties ([ADR 0021](adr/0021-outside-parties-behind-ports.md), accepted): a bank, broker, custodian or issuer gets one port per party role, added by the flow spec that needs it (the first with roadmap B3). The `worker` pulls each feed on a schedule, stores the inbound records and the feed cursor first, and a flow processes stored records afterwards. `webapi` handlers never call an outside party. The simulator host (`simulator`, [features/simulator.md](features/simulator.md)) is one adapter behind those ports, with its own database. A firm that a Tenant relies on for its customer due diligence, or that relies on the Tenant's firm, is not an outside party and has no port: a reliance arrangement is a record that a person of the firm writes, and the platform exchanges nothing with the other firm ([features/due-diligence-reliance.md](features/due-diligence-reliance.md) R12; accepted and landed 2026-12-17).

---

## 7. Tests

| Project | Purpose |
| --- | --- |
| `Domain.UnitTests` | Phase 1: User / Tenant invariants, currency Code, `Money`. Phase 2: `Instrument` (landed). `Account` (landed). `Transaction` (spec accepted) |
| `Application.UnitTests` | Pure application helpers, policy map |
| `Infrastructure.IntegrationTests` | Real database: scripts + EF mapping + FK + applicator |
| `Application.FunctionalTests` | HTTP + TestAppHost (**starts `identity` and `webapi`**). Cross-tenant read / write must fail. Login gate is on `identity` (disabled / Pending / wrong tenant → no session) |

Each new Feature Spec says which test project gains coverage and which isolation assertions it adds. From Tenants onward, every business slice has isolation tests.

A Customer completing the authorization-server flow must have a test. Adviser-management routes must return 403 for a Customer token.

---

## 8. Frontend constraints (detail lives in portal docs)

- Client id and Aspire resource name: `adviser-portal`.
- Login: redirect to hosted login on `identity`. The portal does not own a token-issuing password form.
- Session: access + refresh. Refresh hits the token endpoint on `identity`. Logout is end session (`/connect/logout` action on IdentityHost, identity-auth R21) plus `POST /connect/revocation`. The portal redeems an authorization code once.
- Menu filtered by role. A Customer must not enter this client.
- Phase 1 pages: shell, Profile, Customers, Advisers. Default home is Customers. No Accounts, Instruments, Transactions, or Dashboard.
- People resource APIs use the `/users` namespace (`/users/me`, `/users/advisers`, `/users/customers`, `/users/tenant-admins`). Tenants and currencies stay at the root.

---

## 9. Where Phase 2 attaches

The session stack, four roles, User / Tenant invariants, and `identity` as the authorization server **do not change**. Phase 2 adds ledger policy names, ledger aggregates, and `IMarketData` / `IFxRate`.

SystemAdmin receives Phase-2 ledger policies and calls `webapi` from Scalar (later Back Office). List / create take a tenant PublicId. Adviser Portal does not grow SystemAdmin ledger screens. Phase 1 people routes stay as they are.

Each Phase-2 slice adds Development / TestAppHost `TestSeed` rows. Not schema scripts. Not Production.

The ledger is one domain with internal slices. Instruments, Accounts, and Transaction + cash-leg storage are locked in their Feature Specs. Holdings / security legs wait. There is no separate Journal / CashLedger table. Tendencies: [domain-model.md](domain-model.md) §8 and [function-plan.md](function-plan.md) §5.

A valuation of a past day is a read of the ledger and the stored prices and rates, worked out each time ([features/account-valuation.md](features/account-valuation.md)). Two Application services hold it: `AccountPositions` (the cash and the quantities of an Account at the end of a UTC day) and `ValueAccount` (the position, the prices, the rates and the Domain function `AccountValuation.Compute`). Both name the Account and its Tenant themselves and do not depend on the tenant query filter, so that a later `worker` run can call them. No port, job or queue is added. The valuation run stores the result for Custodial accounts ([features/valuation-run.md](features/valuation-run.md)); the past-date Adviser Balances Report calls `ValueAccount` from the `worker` for External accounts, and the funds under management series and `folded` on net worth fold on read with the Domain function `FxFold.Compute` ([features/valuation-history.md](features/valuation-history.md)). Neither adds a port, job or queue.

The tax year of a Customer is also a read, worked out each time ([features/tax-year-events.md](features/tax-year-events.md)). The Application service `CustomerTaxLedger` sits beside the two valuation services: it loads the Customer's Transactions as facts, has the Domain functions `TaxLedger.Build` and `CustomerTaxYear.Compute` turn them into tax events and NZD figures, and values the opening, the closing and each arrival or departure through `ValueAccount.ForPositionAsync`. For the threshold test it also reads the rate rows of the cost walk, from the Customer's first event on, and the treatments of the earlier tax years; `TaxCostLedger.Walk` and `ThresholdTest.Compute` work out the cost and the test ([features/tax-cost-threshold.md](features/tax-cost-threshold.md)). It names the Customer and the Tenant itself and does not depend on the tenant query filter. No port, job or queue is added.

The performance of an account is a read too, worked out each time ([features/account-performance.md](features/account-performance.md)). Two more Application services hold it: `AccountFlows` (the legs of a period with what each is to a return, and the value of each security flow) and `AccountPerformance` (the stored valuations, the flows and the Domain functions `AccountReturn.Compute` and `MoneyWeightedRate.Solve`). Both name the Account and its Tenant themselves, so that a later `worker` job can call them. No port, job or queue is added.

The performance of a Customer is the same calculation on one folded series ([features/customer-performance.md](features/customer-performance.md)). Two more Application services hold it: `FoldedDays` (`src/Application/Valuations`: for a set of Custodial accounts, the FX fold of the stored valuations of each day with the expected accounts and whether the day is complete; the funds under management series reads it too) and `CustomerPerformance` (the accounts of the Customer, the folded days, the legs of each account with what each is to the Customer and its value in the reporting currency, then `AccountReturn.Compute`, and `AccountPerformance` for each account). Both name the Tenant themselves and read no current user. No port, job or queue is added.

The performance report prints that read ([features/performance-report.md](features/performance-report.md)). Its generator runs on `worker` like every report generator and calls `CustomerPerformance` once; the request on `webapi` calls only the period check, `CustomerPerformance.PeriodAsync`. A report draws a chart with one builder in `Application`, `ReportChart` with `ReportChartTicks` (`src/Application/Reports/Charts`): it returns SVG, which QuestPDF places in the PDF, and reads no clock, no store and no font file. There is no chart service and no picture ([adviser-portal/adviser-portal-chart-look.md](adviser-portal/adviser-portal-chart-look.md), point 10). No port, job, queue or package is added.

Each report of the catalog has a folder of its own under `src/Application/Reports`, named after the report (`CustomerTransactions`, `AdviserBalances`, …), and its namespace follows the folder. The folder holds the report's binder, rows or content, PDF and generator. Reports that share code sit in a group folder that holds the shared code (`Tax/` for the FIF Report and the Tax Year Income Summary). A report made by a domain event also holds its event side and the handlers of its events there; they run on `worker`, in the outbox job, and store the execution through one Application service, `ReportEventExecutions` ([features/trade-confirmation.md](features/trade-confirmation.md) R5, §7; accepted 2026-12-09, landed 2026-12-09). A group folder is made for shared code only, never to sort reports by audience. The report platform stays at the root: the catalog, the grant, the request and schedule commands, the reads, `ReportJob`, the scopes and the helpers of more than one report (`CashAmountText`, `Charts`). The tests of a report sit in the same folder under `tests/Application.UnitTests/Reports` and `tests/Application.FunctionalTests/Reports`. A report that takes a report batch also has a batch side in its folder (`IBatchReportRequests`), and `worker` runs one job per batch on the queue `reports`, which generates the batch's executions one after another under a lock per batch ([features/report-batches.md](features/report-batches.md) R10, §7; accepted 2026-12-08, landed 2026-12-09). The Due Diligence Register has the folder `DueDiligenceRegister`, with a reader that the generator alone calls ([features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md) §7; accepted 2026-12-16, landed 2026-12-17). The due diligence file of a Customer is no report: it is made in its request on `webapi`, under `src/Application/DueDiligence/File`, because the copies of identity documents are in a store that only `webapi` reads; it uses QuestPDF and the fonts of the reports, and nothing of the report pipeline.

The ledger check is a read as well ([features/ledger-check.md](features/ledger-check.md)). The Application service `LedgerChecks` reads the security legs, the `Holdings` rows and the cash legs of one Tenant in one `SNAPSHOT` transaction and has the Domain functions `HoldingCheck.Compute` and `CashWalk.Walk` walk them. It names the Tenant in every query and does not depend on the tenant query filter, because a SystemAdmin has no Tenant. It stores nothing. No port, job or queue is added.

The ledger replay is the write that follows it ([features/ledger-replay.md](features/ledger-replay.md), [ADR 0022](adr/0022-derived-cost-restated-in-place.md)). The Application service `LedgerReplays` replays one holding inside a database transaction that already holds the Account lock: it reads the legs and the `Holdings` row, has the Domain function `HoldingRebuild.Plan` decide, and on `Rebuilt` restates each releasing leg through `Transaction.RestateReleasedCost`, writes the row through `HoldingProjection` and adds a `LedgerReplay` record. The command `RepairLedger` takes its candidates from `LedgerChecks` and runs one database transaction per Account, inside the request on `webapi`. Like the check, it names the Tenant in every query. No port, job or queue is added.

If the identity **database** splits later, replace the revocation / login-principal port implementation. Do not change the protocol or the Aspire resource name `identity`.

---

## 10. Background worker

Phase 3 introduces a general-purpose background worker (ADR 0017).

- Project: `src/Worker`. Aspire resource: `worker`.
- Hosts Hangfire Server. Storage is SQL Server on `MyWealthDbV2` in the `Hangfire` schema.
- Business logic stays in `Application`. The worker resolves and runs Application services; it does not own domain rules.
- Manual work is enqueued from `webapi` after the normal policy and handler scope checks.
- Recurring work is driven by Hangfire recurring jobs whose scope is owned by a schedule record. Generation re-validates that scope.
- Queues (`reports`, `email`, default) provide light isolation. Custodial roadmap step 14 adds the queue `custodian` with the recurring jobs `custodian-sync:{connection}` (send in-kind transfers and reinvestment elections, pull custody movements, process them) and `custodian-reconciliation` (daily at 17:10 UTC) ([features/in-kind-transfers.md](features/in-kind-transfers.md)). One worker project is enough until a concrete resource or failure-domain need appears. The KYC roadmap's item KY6 adds the queue `screening` with the recurring jobs `screening-sync:{connection}` (send the screenings that wait to the provider of a screening connection and store each answer, every `PollMinutes`, with no automatic retries) and `screening-repeat` (daily at 15:00 UTC: write the screenings that are due for approved due diligence records, from local tables only) ([features/due-diligence-screening.md](features/due-diligence-screening.md); accepted 2026-12-14, landed 2026-12-15). The KYC roadmap's item KY7 adds the queue `due-diligence` with the recurring job `due-diligence-review` (daily at 16:00 UTC: it checks every approved due diligence record for review reasons, from local tables only) ([features/due-diligence-review.md](features/due-diligence-review.md); accepted 2026-12-15, landed 2026-12-15). The KYC roadmap's item KY9 adds the queue `identity-checks` with the recurring job `identity-check-sync:{connection}` (send the identity checks that wait to the provider of an identity check connection and store each answer, every `PollMinutes`, with no automatic retries). A check is written only when a person asks for one, so no job writes them ([features/due-diligence-identity-checks.md](features/due-diligence-identity-checks.md); accepted 2026-12-16, landed 2026-12-16). The KYC roadmap's item KY10 adds the recurring job `account-monitoring` on the queue `due-diligence` (every 15 minutes, `*/15 * * * *` UTC, with no automatic retries: for each Tenant that is not disabled, it reads the deposits, withdrawals and in-kind transfers recorded since the last run and writes alerts of account monitoring, from local tables only; a run that starts while another goes on ends at once) ([features/account-monitoring.md](features/account-monitoring.md); accepted 2026-12-16, landed 2026-12-16). The advice roadmap's item AD10 adds the queue `advice` with the recurring job `advice-review` (daily at 16:30 UTC, with no automatic retries: for each Tenant that is not disabled, it checks every Customer who is not Disabled and has a given advice record or an Active assignment for advice review reasons, from local tables only) ([features/advice-review.md](features/advice-review.md); accepted and landed 2026-12-24).
- First consumer: [features/reports.md](features/reports.md). The same worker delivers domain events from `OutboxMessages` (ADR 0018 and [features/outbox.md](features/outbox.md), both accepted): a handler of the trade confirmation then stores a report execution and queues its job on `reports` ([features/trade-confirmation.md](features/trade-confirmation.md); accepted 2026-12-09, landed 2026-12-09). It also runs the hourly FX rate sync ([features/fx-rates.md](features/fx-rates.md), ADR 0019, both accepted) and the daily FX rate history sync: job `fx-rate-history-sync`, queue `fx`, 11:30 UTC, with no automatic retries ([features/market-data-history.md](features/market-data-history.md), accepted), and runs the daily instrument price sync at 12:00 UTC, which stores every bar from the history floor date ([features/instrument-prices.md](features/instrument-prices.md), [features/market-data-history.md](features/market-data-history.md), accepted). From the custodial roadmap it also reads the bank statements: one recurring job `bank-statement-sync:{connection}` per configured bank connection, on queue `bank`, every `PollMinutes` of that connection, with no automatic retries ([features/deposit-matching.md](features/deposit-matching.md), accepted), and reconciles every active client money account once a day: job `bank-reconciliation`, queue `bank`, 17:00 UTC, reading local tables only ([features/bank-reconciliation.md](features/bank-reconciliation.md), accepted), and runs the interest run once a day: job `interest-run`, queue `interest`, 00:30 UTC, for yesterday, for every Tenant with an interest rate schedule, reading local tables only and calling no outside party ([features/interest-run.md](features/interest-run.md), accepted), and runs the valuation run once a day: job `valuation-run`, queue `valuation`, 13:00 UTC (after `instrument-price-sync`), through the day before yesterday, for every Tenant with a Custodial account, with no automatic retries, reading local tables only ([features/valuation-run.md](features/valuation-run.md), accepted), and runs the advisory fee run once a day: job `advisory-fee-run`, queue `advisory-fee`, 13:30 UTC (after `valuation-run`), through the day before yesterday, for every Tenant with an advisory fee schedule, with no automatic retries, reading local tables only ([features/advisory-fee-accrual.md](features/advisory-fee-accrual.md), accepted), and reads the prices of each market data connection: one recurring job `market-data-sync:{connection}` per configured connection, on queue `market`, every `PollMinutes` of that connection (default one minute), with no automatic retries ([features/simulated-instruments.md](features/simulated-instruments.md), accepted); that job first pulls, processes and applies the connection's corporate action announcements and skips its price read when the pull failed, and the recurring job `corporate-action-apply` on queue `market` applies due corporate actions of every Tenant every minute ([features/corporate-actions.md](features/corporate-actions.md), accepted), and talks to each broker connection: one recurring job `broker-sync:{connection}` per configured connection, on queue `broker`, every `PollMinutes` of that connection (default one minute), with no automatic retries, which sends the placed orders and the cancel requests, pulls and processes the execution reports and posts the fills that wait ([features/orders.md](features/orders.md), accepted), and then advances every rebalance in progress on that connection with no live order: it ends it or places its next wave of orders ([features/rebalances.md](features/rebalances.md), accepted). Email and other async tasks land here later unless a later ADR splits them.

---

## 11. ADR index (architecture view)


Locked conclusions follow function-plan §0 and these ADRs. The `docs/adr/` folder holds English ADRs 0001–0021 (as of 2026-11-19). All are accepted unless a later ADR explicitly supersedes one.

| ADR | Constraint on this document |
| --- | --- |
| 0001 | Aspire + Clean Architecture |
| 0002 | SQL Server hosted by Aspire |
| 0003 | React / Redux / TypeScript / Vite / Tailwind; portal is its own resource |
| 0004 / 0009 | Money = amount + currency; platform `Currencies` + `ICurrencyCatalog` |
| 0005 | Shared database + TenantId; dual check + isolation tests |
| 0006 | **Superseded as issuer and host by 0014.** No custom `/auth/login`. OpenIddict is not inside `webapi`. ASP.NET Identity still stores password hashes |
| 0007 | Internal int PK; external PublicId |
| 0008 | Versioned SQL is schema truth; applicator; `EnsureDeleted` is not the default boot path |
| 0010 | Instrument catalog — Phase 2 |
| 0011 | Ledger tendencies — Phase 2; cash booking locked in posting spec |
| 0012 | `UserStatus` + `UserTokens` / email-port seams; invitation not built |
| 0013 | Four roles, one table per layer, named policies + code map |
| 0014 | OpenIddict in Aspire `identity`; authorization code + PKCE; hosted login; one client; same `MyWealthDbV2` |
| 0015 | `Idempotency-Key` on mutating creates; first consumer `/transactions` |
| 0016 | First-party portals use a BFF (`bff-adviser-portal`). Browser talks to BFF; BFF holds tokens and calls `webapi` with Bearer. |
| 0017 | General-purpose background worker (`src/Worker`) with Hangfire. First consumer: Reports. |
| 0018 | Transactional outbox for domain events (accepted). Same-transaction write to `OutboxMessages`; worker delivers via MediatR. Contract: features/outbox.md (accepted). |
| 0019 | FX rate source and refresh (accepted). Frankfurter daily rates, hourly Hangfire job (UTC), directed pairs for active catalog currencies. Contract: features/fx-rates.md (accepted). |
| — | Instrument prices (accepted, no new ADR). EODHD EOD, daily Hangfire job at 12:00 UTC, local `InstrumentPrices` table. Contract: features/instrument-prices.md (accepted). Follows ADR 0019 pattern. |
| — | Portfolios (accepted). Model portfolios, Full Rebalance, assignment lock. Contract: features/portfolios.md (accepted). No new ADR. |
| 0020 | Custody mode on the Account (`External` / `Custodial`) |
| 0021 | Outside parties behind ports: one port per party role, pulled by the `worker`, stored before use, booked at processing time. The simulator is one adapter in its own host with its own database; fifth role `SimulatorOperator` |

---

## 12. Changelog

| Date | Change |
| --- | --- |
| 2026-09-11 | First English draft. Aligns with locked Phase-1 host: `identity` + `webapi` + `adviser-portal`, shared `MyWealthDbV2`, OpenIddict authorization code + PKCE, dual-check tenancy, Phase-1 ports only. |
| 2026-09-11 | Protocol paths locked to OpenIddict defaults (including `/connect/revocation` and `/connect/logout`); do not remap. |
| 2026-09-14 | End-session passthrough requires an IdentityHost SignOut action (identity-auth R21). Portal revokes refresh then redirects; authorization codes redeem once. |
| 2026-09-11 | Point HTTP conventions at api-design.md. People APIs use the `/users` namespace. |
| 2026-09-12 | identity-auth: Razor `/login`; JWT claim names; 15 min / 14 day absolute tokens. Currencies not in the identity-auth script set. |
| 2026-09-20 | Instruments ports + `/instruments`. SystemAdmin ledger policies on Scalar. |
| 2026-09-21 | Instruments landed `9ea2f2a`. Accounts Feature Spec opened as `draft`. |
| 2026-09-21 | Accounts landed (`0012_accounts.sql`, `/accounts`, Disable-Customer guard, TestSeed). |
| 2026-10-12 | ADR 0017 proposed: general-purpose `worker` host for Hangfire. First consumer Reports. |
| 2026-10-14 | ADR 0017 accepted. Reports Feature Spec accepted. QuestPDF. Aspire shared volume for PDF. |
| 2026-11-01 | ADR index updated: `docs/adr/` holds 0001–0017. Added 0016 (BFF) and 0017 (worker) to the constraint table. CI (GitHub Actions) now runs build + test on push/PR. |
| 2026-11-01 | ADR 0018 proposed: transactional outbox for domain events. Dispatch section and worker note point at the outbox path. |
| 2026-11-01 | ADR 0018 accepted. Feature spec [features/outbox.md](features/outbox.md) opened as draft (open items with reference approaches). |
| 2026-11-01 | [features/outbox.md](features/outbox.md) accepted. Former open items locked to the reference approaches. |
| 2026-11-02 | ADR 0019 and [features/fx-rates.md](features/fx-rates.md) accepted. Hourly Frankfurter sync into `FxRates`. `IFxRate` reads the local table. |
| 2026-11-02 | [features/instrument-prices.md](features/instrument-prices.md) accepted. Hourly Twelve Data sync into `InstrumentPrices`. `IMarketData` reads the local table. |
| 2026-11-08 | Source switched to EODHD (global EOD free tier). See features/instrument-prices.md change summary. |
| 2026-11-08 | Instrument price sync runs daily at 12:00 UTC. |
| 2026-11-02 | [features/portfolios.md](features/portfolios.md) drafted. Full Rebalance model portfolios. Async job + per-account handle. Assigned accounts reject manual security trades. |
| 2026-11-02 | [features/portfolios.md](features/portfolios.md) accepted. Assign and single-account rebalance are synchronous. Weight change and bulk rebalance return 202. Disable unassigns every Active assignment. |
| 2026-11-19 | §3.3: the `worker` also runs the schema applicator at start-up (ADR 0008 amendment, matches the code since `26fb489`). |
| 2026-11-19 | ADR 0021 proposed: outside parties behind ports, pulled by the `worker`, stored before use. Simulator host spec [features/simulator.md](features/simulator.md) drafted. Pointer in §6; hosts, solution map and ADR table change when they are accepted. |
| 2026-11-19 | ADR 0021 and [features/simulator.md](features/simulator.md) accepted. `simulator` and `src/Schema` added to §1, §2, §3.1 and §4; ADR table gains 0020 and 0021. |
| 2026-11-20 | [features/deposit-matching.md](features/deposit-matching.md) accepted. §6 gains `IBankFeed`, the first outside party port; §10 gains the bank statement sync job and queue `bank`. |
| 2026-11-20 | [features/withdrawals.md](features/withdrawals.md) accepted. §6 gains `IBankPayments`, the first outgoing port; the bank statement sync job sends pending outgoing payments before its pull. |
| 2026-11-22 | [features/interest-run.md](features/interest-run.md) accepted. §10 gains the daily `interest-run` job and queue `interest`. A manual run (`POST /interest/runs`) runs on `webapi` in the request. |
| 2026-11-22 | [features/simulated-instruments.md](features/simulated-instruments.md) accepted. §6 gains `IMarketPrices`, the market data party port; §10 gains the `market-data-sync:{connection}` job and queue `market`. |
| 2026-11-22 | [features/corporate-actions.md](features/corporate-actions.md) accepted. §6 gains `ICorporateActionFeed`, the issuer's port; §10 gains the corporate action steps of `market-data-sync:{connection}` and the job `corporate-action-apply`. |
| 2026-11-23 | [features/orders.md](features/orders.md) accepted. §6 gains `IBrokerOrders` and `IBrokerFeed`, the broker's ports; §10 gains the `broker-sync:{connection}` job and queue `broker`. |
| 2026-11-23 | [features/trade-settlement.md](features/trade-settlement.md) accepted. A broker connection gains the broker's own bank accounts per currency in configuration (`BrokerConnections:{name}:BankAccounts:{currency}`), read on `webapi` and `worker`. No new port, job or queue: `IBrokerFeed` carries the `Settlement` and `Broken` reports and `IBankPayments` sends the settlement payment. |
| 2026-11-23 | [features/rebalances.md](features/rebalances.md) accepted. §10: `broker-sync:{connection}` gains a sixth step, advance, after the fills are posted. Proposals from a weight change still run on the queue `rebalance`. No new port, job or queue. |
| 2026-11-24 | In-kind transfers accepted: ports `ICustodianFeed` and `ICustodianTransfers` (§6); queue `custodian` with jobs `custodian-sync:{connection}` and `custodian-reconciliation` (§10). |
| 2026-11-24 | Dividends accepted: port `ICustodianElections` (§6); `custodian-sync:{connection}` also sends reinvestment elections (§10). |
| 2026-11-25 | [features/market-data-history.md](features/market-data-history.md) accepted. §6: `IMarketData` gains `TryGetPriceDetail` and `ListPricesAsync`, `IFxRate` gains `ListRatesAsync`; §10 gains the job `fx-rate-history-sync` on queue `fx`. `worker` reads `MarketDataHistory:FloorDate` and `Eodhd:HistoryDays` at start-up. |
| 2026-11-26 | [features/account-valuation.md](features/account-valuation.md) accepted. §9: the Application services `AccountPositions` and `ValueAccount`. No port, job or queue. |
| 2026-11-26 | [features/valuation-run.md](features/valuation-run.md) accepted. §10 gains the job `valuation-run` on queue `valuation` (13:00 UTC). No port or setting. |
| 2026-11-28 | [features/tax-year-events.md](features/tax-year-events.md) accepted. §9: the Application service `CustomerTaxLedger` beside `AccountPositions` and `ValueAccount`. No port, job or queue. |
| 2026-11-28 | [features/tax-cost-threshold.md](features/tax-cost-threshold.md) accepted. §9: `CustomerTaxLedger` also reads the rates of the cost walk and the earlier treatments. No port, job or queue. |
| 2026-11-29 | [features/ledger-check.md](features/ledger-check.md) accepted. §9: the Application service `LedgerChecks`. No port, job or queue. |
| 2026-11-29 | [features/ledger-replay.md](features/ledger-replay.md) and [ADR 0022](adr/0022-derived-cost-restated-in-place.md) accepted. §9: the Application service `LedgerReplays` and the command `RepairLedger`. No port, job or queue. |
| 2026-12-01 | [features/advisory-fee-accrual.md](features/advisory-fee-accrual.md) accepted. §10 gains the job `advisory-fee-run` on queue `advisory-fee` (13:30 UTC). A manual run (`POST /fees/advisory-runs`) runs on `webapi` in the request. No port or setting. |
| 2026-12-05 | [features/account-performance.md](features/account-performance.md) accepted. §9: the Application services `AccountFlows` and `AccountPerformance`. No port, job or queue. |
| 2026-12-05 | [features/customer-performance.md](features/customer-performance.md) accepted. §9: the Application services `FoldedDays` and `CustomerPerformance`. No port, job or queue. |
| 2026-12-06 | [features/performance-report.md](features/performance-report.md) accepted. §9: the report generator on `worker`, `CustomerPerformance.PeriodAsync` for the request, and the chart builder `ReportChart` in `Application`. No port, job or queue. |
| 2026-12-08 | §9: one folder per report under `src/Application/Reports`, with group folders only for shared code. No port, job or queue. |
| 2026-12-08 | [features/report-batches.md](features/report-batches.md) accepted. §9: the batch side of a report, and one `worker` job per report batch on the queue `reports`. No port to an outside party, no queue, no setting. Not landed. |
| 2026-12-09 | [features/trade-confirmation.md](features/trade-confirmation.md) accepted. §9: the event side of a report and the handlers of its domain events in the report's folder. §10: the outbox job makes report executions from the events of an order fill. No port, job, queue or setting. Not landed. |
| 2026-12-13 | [features/due-diligence-evidence.md](features/due-diligence-evidence.md) accepted, not landed. §5: a row on the two file stores. §6: `IIdentityDocumentStore`, the store of the copies of identity documents, not an outside party port; the row also names `IReportFileStore`. No job, queue or host. |
| 2026-12-14 | [features/due-diligence-evidence.md](features/due-diligence-evidence.md) landed. §5, §6: the document store says so. `AddIdentityDocumentStore` registers it on `webapi` only, and `webapi` checks its three settings before it listens. No rule changed |
| 2026-12-14 | [features/due-diligence-screening.md](features/due-diligence-screening.md) accepted, not landed. §6: `IScreeningChecks`, the port of a new outside party role, the screening provider, and `IScreeningConnections`. §10: the queue `screening` with the jobs `screening-sync:{connection}` and `screening-repeat` (15:00 UTC). Settings: `ScreeningConnections:{name}` on `webapi` and `worker` |
| 2026-12-15 | [features/due-diligence-screening.md](features/due-diligence-screening.md) landed. §6: `IScreeningChecks` behind `ScreeningChecksDispatcher` and the adapter `SimulatorScreeningChecks`, and `IScreeningConnections`, in `src/Infrastructure/Screening/`. §10: the queue `screening` with `screening-sync:{connection}` and `screening-repeat`, as described. No rule changed |
| 2026-12-15 | [features/due-diligence-review.md](features/due-diligence-review.md) accepted, not landed. §10: the queue `due-diligence` with the job `due-diligence-review` (16:00 UTC). No port and no setting of a host |
| 2026-12-15 | [features/due-diligence-review.md](features/due-diligence-review.md) landed. §10: the queue `due-diligence` with `due-diligence-review` (`DueDiligenceReviewJob` in `src/Infrastructure/DueDiligence/`), as described; the `worker` listens on the queue. No rule changed |
| 2026-12-16 | [features/due-diligence-identity-checks.md](features/due-diligence-identity-checks.md) accepted, not landed. §6: `IIdentityChecks`, the port of a new outside party role, the identity check provider, and `IIdentityCheckConnections`. §10: the queue `identity-checks` with the job `identity-check-sync:{connection}`. Settings: `IdentityCheckConnections:{name}` on `webapi` and `worker` |
| 2026-12-16 | [features/due-diligence-identity-checks.md](features/due-diligence-identity-checks.md) landed. §6: `IIdentityChecks` behind `IdentityChecksDispatcher` and the adapter `SimulatorIdentityChecks`, and `IIdentityCheckConnections`, in `src/Infrastructure/IdentityChecks/`; §10: the queue `identity-checks` with `identity-check-sync:{connection}` (`IdentityCheckSyncJob`), as described |
| 2026-12-16 | [features/account-monitoring.md](features/account-monitoring.md) accepted, not landed. §10: the job `account-monitoring` on the queue `due-diligence`, every 15 minutes. No port and no setting of a host |
| 2026-12-16 | [features/account-monitoring.md](features/account-monitoring.md) landed. §10: the job `account-monitoring` (`AccountMonitoringJob` in `src/Infrastructure/AccountMonitoring/`) on the queue `due-diligence`, every 15 minutes, as described; one run at a time by `SqlRunLock`. No rule changed |
| 2026-12-16 | [features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md) accepted, not landed. §9: the folder of the Due Diligence Register, and the due diligence file as a download made on `webapi`. No port, job or queue; one setting of `webapi`, `DueDiligence:Documents:MaxArchiveBytes` |
| 2026-12-17 | [features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md) landed. §9: the Due Diligence Register in `src/Application/Reports/DueDiligenceRegister/`, generated by the report job on the `worker`; the due diligence file in `src/Application/DueDiligence/File/`, made in its request on `webapi`, where the copies are. No job, queue or port |
| 2026-12-17 | [features/compliance-role.md](features/compliance-role.md) accepted, not landed. §5: a sixth role `ComplianceOfficer` on the client `adviser-portal`; `RolePermissions` takes the Tenant's `ComplianceReserved`, asked through `ICurrentUser.Holds`. No port, job or queue; pages in the Adviser Portal and in the Back Office |
| 2026-12-17 | [features/compliance-role.md](features/compliance-role.md) landed. §5: the role `ComplianceOfficer` on the client `adviser-portal`; `RolePermissions.Has(role, policy, complianceReserved)` in `src/Application/Common/Security/`, asked through `ICurrentUser.Holds` (`src/Web/Services/CurrentUser.cs`) by `PermissionHandler`, `AnyPermissionHandler` and the handlers. No port, job or queue |
| 2026-12-17 | [features/due-diligence-reliance.md](features/due-diligence-reliance.md) accepted, not landed. §6: a firm of a reliance arrangement is not an outside party and has no port. No port, job or queue; the review check gains a kind on the queue it has; `webapi` makes the reliance file |
| 2026-12-17 | [features/due-diligence-reliance.md](features/due-diligence-reliance.md) landed. §6 as written: the firm of an arrangement is no outside party and has no port. The review check raises `RelianceEnded` in `ReviewChecks` on the queue it has; `webapi` makes the reliance file in the request, with the document store it already reads |
| 2026-12-24 | [features/advice-review.md](features/advice-review.md) accepted, not landed. §10: the queue `advice` with the daily job `advice-review`. No port, no setting of a host and no AppHost resource |
| 2026-12-24 | [features/advice-review.md](features/advice-review.md) landed. §10 as written: the queue `advice` and its daily job `advice-review`, which is not retried |
