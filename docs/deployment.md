---
title: Deployment
status: accepted
language: en
created: 2026-11-11
updated: 2026-12-27
related:
  - README.md
  - smoke-test.md
  - future-plans.md
  - architecture.md
  - glossary.md
  - features/production-hosting.md
  - features/identity-auth.md
  - features/bff-adviser-portal.md
  - features/bff-customer-portal.md
  - features/tenants.md
  - features/rich-seed-outside-development.md
  - features/outbox.md
  - adr/0008-schema-sql-as-source-of-truth.md
  - adr/0016-bff-for-first-party-portals.md
  - adr/0017-background-worker.md
  - known-issues/README.md
---

# Deployment

How MyWealthV2 runs on one VPS as a public showcase, and how GitHub Actions delivers it. This doc is `accepted`. The code changes listed in §13 were built from their own spec or amendment, unless they were config or wiring with no logic. The first deploy followed §12 end to end.

The owner keeps a private operator runbook with the exact shell commands. It follows this doc. When the two disagree, this doc wins and the runbook is updated.

---

## 1. Summary

GitHub Actions builds one container image per .NET host and pushes it to GHCR. It then copies the `deploy/` folder to the VPS over SSH and runs `deploy.sh`, which pulls the images and starts them with `docker compose`. A reverse proxy (Caddy) is the only public entry. It terminates TLS, rate-limits hosted login, and forwards to the hosts on an internal Docker network. SQL Server runs in the same compose project. After each deploy, a post-deploy smoke test signs in to both portals as the smoke tenant's accounts. A failed smoke test rolls back the image tag and fails the deploy.

There is no scheduled database backup. Every piece of state can be rebuilt from an empty VPS (§12), except the copies of identity documents on a host that takes them (§7); the showcase takes none. The one backup the operator takes is the one before the rich seed (§7, §12 step 15).

Every .NET host sends traces, metrics and logs over OTLP to a standalone Aspire Dashboard in the same compose project. The owner opens it through an SSH tunnel (§5.1).

---

## 2. Scope

**In**

- Target topology on one VPS: containers, networks, volumes, public hostnames
- Image build and delivery from GitHub Actions
- Production configuration of each host
- Where each secret lives
- Post-deploy smoke test and the smoke tenant
- Security baseline for the public internet
- Rebuild runbook
- List of code changes required before the first deploy
- Telemetry viewer: the Aspire Dashboard, in memory, reached through an SSH tunnel (§5.1)

**Out**

- Scheduled database backup and restore. The only backup is the one taken by hand before the rich seed (§7)
- High availability, more than one instance of any host, zero-downtime deploy
- A staging environment
- Azure Container Apps (the AppHost still declares an ACA environment; this deployment does not use it)
- Email delivery (`NoOpEmailSender` stays; invite and activation do not work in production)
- Demo data for visitors (deferred, [future-plans.md](future-plans.md) §6). Demo data for the owner exists: the optional rich seed (§12 step 15) fills the demo tenant with a year of data whose people sign in with one password only the operator knows
- Alerting, uptime monitoring, and telemetry that outlives a restart of the dashboard container

---

## 3. Topology

| Container | Image | Public | Hostname | Notes |
| --- | --- | --- | --- | --- |
| `caddy` | Caddy with the `caddy-ratelimit` module, built on the VPS | Yes (80, 443) | all below | TLS, routing, rate limit. Only container with ports published on a public address |
| `identity` | `mywealth-identity` | Through Caddy | `id.<domain>` | OpenIddict + hosted login |
| `bff-adviser-portal` | `mywealth-bff-adviser-portal` | Through Caddy | `adviser.<domain>` | Serves the Adviser Portal SPA build and `/bff/*` |
| `bff-customer-portal` | `mywealth-bff-customer-portal` | Through Caddy | `customer.<domain>` | Serves the Customer Portal SPA build and `/bff/*` |
| `back-office` | `mywealth-back-office` | Through Caddy | `admin.<domain>` | SystemAdmin only |
| `simulator` | `mywealth-simulator` | Through Caddy, control port only | `sim.<domain>` | Plays the outside parties ([features/simulator.md](features/simulator.md)). SimulatorOperator only. Compose profile `simulator`, off unless `.env` turns it on (below) |
| `webapi` | `mywealth-webapi` | No | — | Called by the BFFs and Back Office. Runs the schema applicator on start |
| `worker` | `mywealth-worker` | No | — | Hangfire. Outbox, FX rates, instrument prices, reports. Dashboard stays Development-only. Also runs the schema applicator on start; finds nothing pending after `webapi` |
| `sql` | SQL Server 2022, Express edition | No | — | `MSSQL_PID=Express`, `MSSQL_MEMORY_LIMIT_MB=2048` |
| `aspire-dashboard` | `mcr.microsoft.com/dotnet/aspire-dashboard`, exact version tag | No | — | Telemetry viewer (§5.1). UI published on `127.0.0.1:18888` of the VPS only |

`<domain>` is the showcase domain. It is chosen, but this doc does not name it. It lives in `DOMAIN` in `.env` on the VPS and in the smoke URL variables of GitHub environment `production` (§6).

**Ports.** Every .NET host listens on `8080` for traffic and on the health port `8081` for `/health` and `/alive` ([features/production-hosting.md](features/production-hosting.md)). Caddy forwards only to `8080`. The simulator also listens on its party port `8082`, which only containers on the internal network reach; Caddy never forwards to it ([features/simulator.md](features/simulator.md) R11, R12).

**Simulator profile.** The `simulator` service has compose profile `simulator` and runs only when `.env` has `COMPOSE_PROFILES=simulator`. `docker compose stop simulator` stops it until the next deploy; remove the profile from `.env` to keep it off across deploys. No other service `depends_on` it, and every pull job survives its absence ([ADR 0021](adr/0021-outside-parties-behind-ports.md) rule 15). Without it, `sim.<domain>` answers 502.

**Network.** One Docker network `internal` with the fixed subnet `172.30.0.0/24`. The public hosts trust forwarded headers only from that subnet.

```mermaid
flowchart LR
    browser([Browser])
    gha([GitHub Actions])
    subgraph vps[VPS]
        caddy[caddy :443]
        subgraph internal[Docker network: internal 172.30.0.0/24]
            identity
            bffa[bff-adviser-portal]
            bffc[bff-customer-portal]
            bo[back-office]
            sim[simulator]
            webapi
            worker
            sql[(sql)]
            dash[aspire-dashboard]
        end
    end
    browser --> caddy
    gha -- SSH, scp deploy/ --> vps
    gha -- smoke test --> caddy
    caddy --> identity & bffa & bffc & bo
    caddy -- :8080 only --> sim
    sim -. OIDC .-> caddy
    bffa & bffc & bo --> webapi
    bffa & bffc & bo -. OIDC .-> caddy
    webapi -. JWKS .-> caddy
    webapi & identity & worker & sim --> sql
    identity & webapi & worker & bffa & bffc & bo -. OTLP .-> dash
```

**Issuer and authority.** Tokens carry the public issuer `https://id.<domain>/`, set explicitly on `identity`. Every host that validates tokens or runs OIDC (`webapi`, both BFFs, `back-office`, `simulator`) uses that public URL as `Authentication__Authority` / `Identity__Authority`, not the internal container name, so the issuer always matches. Inside the Docker network, `caddy` carries the network alias `id.<domain>`, so these calls stay on the VPS and still go through TLS.

**Sizing.** About 1–1.5 GB for the six .NET hosts, about 150–250 MB more for the simulator when its profile is on, 2 GB for SQL Server (capped), up to 512 MB for the dashboard (capped), 0.5 GB for the OS, Docker and Caddy. A 6 GB, 2 vCPU VPS fits with headroom. Add 2 GB of swap.

---

## 4. Images and build

- Each .NET host is built with the SDK container target (`dotnet publish -c Release /t:PublishContainer`). No Dockerfile. The tag is the commit SHA.
- Base image: the .NET 10 ASP.NET chiseled runtime (`ContainerFamily=noble-chiseled`). It has no shell, `curl` or `wget`, and runs as the non-root user `app`, UID 1654.
- The deploy workflow passes the registry and repository on the command line (`-p:ContainerRegistry=ghcr.io -p:ContainerRepository=<owner>/<image>`). The project files do not set `ContainerRepository`. Image names are in §3.
- Each portal is built with `npm ci && npm run build` in CI. The workflow copies the `dist/` output into the BFF project's `wwwroot/` before `dotnet publish`, so the files end up in the BFF image, and the BFF serves them ([bff-adviser-portal.md](features/bff-adviser-portal.md) §8.5). `wwwroot/` in the BFF projects is not committed. Caddy does not hold SPA files, so each portal origin has one upstream.
- Images go to GHCR under the repository owner. The VPS pulls with a read-only token.
- Nothing secret is passed as a build argument. Secrets enter only at run time (§6).

---

## 5. Configuration

Every host runs with `ASPNETCORE_ENVIRONMENT=Production` and `ASPNETCORE_HTTP_PORTS=8080;8081`. Development seeders, the Hangfire dashboard and the dev SPA proxy therefore stay off.

The table lists the keys the compose file sets. Keys marked † are introduced by [features/production-hosting.md](features/production-hosting.md) and ‡ by the [identity-auth.md](features/identity-auth.md) §4.6. production-hosting.md and that section are `accepted`, so the † and ‡ names are final.

| Host | Keys |
| --- | --- |
| `webapi` | `ConnectionStrings__MyWealthDbV2`, `Identity__Authority`, `Reports__StorageRoot`, `DueDiligence__Documents__UploadEnabled`, `DueDiligence__Documents__StorageRoot`, `Bootstrap__SystemAdmin__Email` ‡, `Bootstrap__SystemAdmin__Password` ‡, `RichSeed__Password`, `LUCKYPENNY_LICENSE_KEY` |
| `identity` | `ConnectionStrings__MyWealthDbV2`, `Identity__AdviserPortalClientSecret`, `Identity__CustomerPortalClientSecret`, `Identity__BackOfficeClientSecret`, `Identity__PortalOrigins__0`, `Identity__CustomerPortalOrigins__0`, `Identity__BackOfficeOrigin`, `Identity__Issuer` †, `Identity__SigningCertificatePath` †, `Identity__EncryptionCertificatePath` †, `Identity__CertificatePassword` †, `DataProtection__KeysPath` †, `ForwardedHeaders__KnownNetworks__0` † |
| `bff-adviser-portal` | `Authentication__Authority`, `Authentication__ClientSecret`, `Authentication__PublicOrigin`, `Api__BaseAddress`, `DataProtection__KeysPath` †, `ForwardedHeaders__KnownNetworks__0` † |
| `bff-customer-portal` | same keys as `bff-adviser-portal`, with its own secret and origin |
| `back-office` | same keys as `bff-adviser-portal`, with its own secret and origin |
| `worker` | `ConnectionStrings__MyWealthDbV2`, `Reports__StorageRoot`, `Eodhd__ApiKey`, `MarketDataHistory__FloorDate` |
| `simulator` | `ConnectionStrings__MyWealthSimulatorDb`, `Authentication__Authority`, `Authentication__ClientSecret`, `Authentication__PublicOrigin`, `Simulator__PartyApiKey`, `DataProtection__KeysPath` †, `ForwardedHeaders__KnownNetworks__0` †, and `ASPNETCORE_HTTP_PORTS=8080;8081;8082` |

`identity` also gets `Identity__SimulatorClientSecret` and `Identity__SimulatorOrigin`, and `webapi` gets `Bootstrap__SimulatorOperator__Email` and `Bootstrap__SimulatorOperator__Password` for the first start only ([features/simulator.md](features/simulator.md) R6, R9). `identity` needs the simulator client secret even while the simulator profile is off.

Bank connection `simulator` ([features/deposit-matching.md](features/deposit-matching.md) R1, landed 2026-11-20): `compose.yml` gives `webapi` and `worker` `BankConnections__simulator__Adapter=Simulator`; `worker` also gets `BankConnections__simulator__BaseUrl=http://simulator:8082`, `BankConnections__simulator__ApiKey` from `SIMULATOR_PARTY_API_KEY` (now required in `.env`, also while the simulator profile is off, because `worker` refuses to start without it) and `BankConnections__simulator__PollMinutes` from `BANK_SIMULATOR_POLL_MINUTES` (empty: 1). `simulator` gets two standing accounts (`Simulator__Bank__StandingAccounts__0` USD and `__1` NZD): the account numbers come from `SIM_BANK_USD_ACCOUNT_NUMBER` and `SIM_BANK_NZD_ACCOUNT_NUMBER` (empty: `SIM-DEMO-USD`, `SIM-DEMO-NZD`) and the name from `SIM_BANK_ACCOUNT_NAME`. Use the account numbers the SystemAdmin gives the demo tenant's client money accounts in the Back Office. `worker` does not depend on `simulator`: with the simulator profile off, each run of the bank statement job fails with `Unreachable`, stores nothing and keeps its cursor (ADR 0021 rule 15).

History floor date ([features/market-data-history.md](features/market-data-history.md) R1, R3, §9.1, accepted 2026-11-25): `compose.yml` gives `worker` `MarketDataHistory__FloorDate` from `MARKET_DATA_HISTORY_FLOOR_DATE` (empty: `2026-01-01`). `Eodhd__HistoryDays` is not set, so EODHD is asked for at most the past 360 days. A value that is not a `yyyy-MM-dd` date, or a date in the future, stops `worker` at start-up. The first run after the deploy stores the bars from the floor date for every instrument EODHD knows, and `fx-rate-history-sync` (11:30 UTC) stores every day from it for every directed pair.

Market data connection `simulator` ([features/simulated-instruments.md](features/simulated-instruments.md) R1, R20, §9.1, accepted 2026-11-22): `compose.yml` gives `webapi` and `worker` `MarketDataConnections__simulator__Adapter=Simulator` and `MarketDataConnections__simulator__SymbolSuffix=.SIM`; `worker` also gets `MarketDataConnections__simulator__BaseUrl=http://simulator:8082`, `MarketDataConnections__simulator__ApiKey` from `SIMULATOR_PARTY_API_KEY` (the same party key as the bank connection) and `MarketDataConnections__simulator__PollMinutes` from `MARKET_SIMULATOR_POLL_MINUTES` (empty: 1). `simulator` gets two standing instruments (`Simulator__Market__StandingInstruments__0` `ACME.SIM` USD 100.00 and `__1` `KIWI.SIM` NZD 5.00). The operator adds the same symbols to the demo tenant's catalog in the Back Office; an instrument whose symbol ends with `.SIM` is priced by the simulator and is never sent to EODHD. No new container, secret or hostname.

Broker connection `simulator` ([features/orders.md](features/orders.md) R2, R19, §9.1, landed 2026-11-23): `compose.yml` gives `webapi` and `worker` `BrokerConnections__simulator__Adapter=Simulator`; `worker` also gets `BrokerConnections__simulator__BaseUrl=http://simulator:8082`, `BrokerConnections__simulator__ApiKey` from `SIMULATOR_PARTY_API_KEY` (the same party key) and `BrokerConnections__simulator__PollMinutes` from `BROKER_SIMULATOR_POLL_MINUTES` (empty: 1). No new container, secret or hostname. `worker` runs `broker-sync:simulator` on the new queue `broker`. With the simulator profile off, each run fails with `Unreachable` and placed orders wait. `webapi --seed-demo` gives the demo tenant it creates the broker connection `simulator`; a SystemAdmin sets it on any other tenant in the Back Office.

Custodian connection `simulator` ([features/in-kind-transfers.md](features/in-kind-transfers.md) R2, §9.1, accepted 2026-11-24): `compose.yml` gives `webapi` and `worker` `CustodianConnections__simulator__Adapter=Simulator`; `worker` also gets `CustodianConnections__simulator__BaseUrl=http://simulator:8082`, `CustodianConnections__simulator__ApiKey` from `SIMULATOR_PARTY_API_KEY` (the same party key) and `CustodianConnections__simulator__PollMinutes` from `CUSTODIAN_SIMULATOR_POLL_MINUTES` (optional, default 1). The simulator gets `Simulator__Custodian__StandingAccounts__N__AccountNumber`, `__Currency` and `__Name` (from optional `.env` keys `SIM_CUSTODY_USD_ACCOUNT_NUMBER` and `SIM_CUSTODY_NZD_ACCOUNT_NUMBER`, defaults `SIM-DEMO-CUSTODY-USD` and `SIM-DEMO-CUSTODY-NZD`), matching the safekeeping accounts SystemAdmin adds for the demo tenant. No new container, secret or hostname. `worker` runs the two new jobs on the queue `custodian`.

Screening connection `simulator` ([features/due-diligence-screening.md](features/due-diligence-screening.md) R5, R17, §9.1, accepted 2026-12-14, landed 2026-12-15): `compose.yml` gives `webapi` and `worker` `ScreeningConnections__simulator__Adapter=Simulator` and `ScreeningConnections__simulator__Country` from `SCREENING_SIMULATOR_COUNTRY` (optional, default `NZ`: where the provider holds what it is sent); `worker` also gets `ScreeningConnections__simulator__BaseUrl=http://simulator:8082`, `ScreeningConnections__simulator__ApiKey` from `SIMULATOR_PARTY_API_KEY` (the same party key) and `ScreeningConnections__simulator__PollMinutes` from `SCREENING_SIMULATOR_POLL_MINUTES` (optional, default 1). With the simulator's compose profile off, each run of `screening-sync:simulator` fails with `Unreachable` and every screening waits; an approval of a Tenant whose approvals wait then needs an own search. No new container, secret or hostname. `worker` runs the two new jobs on the queue `screening`.

Identity check connection `simulator` ([features/due-diligence-identity-checks.md](features/due-diligence-identity-checks.md) R5, R17, §9.1, accepted 2026-12-16, landed 2026-12-16): `compose.yml` gives `webapi` and `worker` `IdentityCheckConnections__simulator__Adapter=Simulator` and `IdentityCheckConnections__simulator__Country` from `IDENTITY_CHECK_SIMULATOR_COUNTRY` (optional, default `NZ`: where the provider holds what it is sent); `worker` also gets `IdentityCheckConnections__simulator__BaseUrl=http://simulator:8082`, `IdentityCheckConnections__simulator__ApiKey` from `SIMULATOR_PARTY_API_KEY` (the same party key) and `IdentityCheckConnections__simulator__PollMinutes` from `IDENTITY_CHECK_SIMULATOR_POLL_MINUTES` (optional, default 1). With the simulator's compose profile off, each run of `identity-check-sync:simulator` fails with `Unreachable` and every check waits, which holds nothing. No new container, secret or hostname. `worker` runs the new job on the queue `identity-checks`.

Rich seed ([features/rich-seed-outside-development.md](features/rich-seed-outside-development.md) R2, §8.1, landed 2026-12-04): `compose.yml` gives `webapi` `RichSeed__Password` from `RICH_SEED_PASSWORD` (empty by default). Only `webapi --seed-rich` reads it: every person that command creates gets it as their password. A normal start of `webapi` ignores it. `simulator --seed-rich` needs no key; it checks that the simulator has the standing accounts `SIM-DEMO-USD`, `SIM-DEMO-NZD`, `SIM-DEMO-CUSTODY-USD`, `SIM-DEMO-CUSTODY-NZD` and the instruments `ACME.SIM`, `KIWI.SIM`, so a `.env` that renames a standing account cannot run the rich seed. A later run of `webapi --seed-rich` on the seeded database is a top-up run ([features/market-data-on-demand.md](features/market-data-on-demand.md) R1, landed 2026-12-07): it continues the prices and rates the seed invented through that day and reads no `RICH_SEED_PASSWORD`. Since [adviser-portal-managed-funds.md](adviser-portal/adviser-portal-managed-funds.md) S2 (accepted and landed 2026-12-27) it checks four standing accounts more, which `compose.yml` gives the simulator under the indexes 2 and 3 of its bank accounts and of its custodian accounts: `SIM-DEMO-FUND-NZD`, `SIM-DEMO-FUND-USD`, `SIM-DEMO-FUND-CUSTODY-NZD` and `SIM-DEMO-FUND-CUSTODY-USD`. A database that was seeded before that cut gets no fund.

Document store ([features/due-diligence-evidence.md](features/due-diligence-evidence.md) R18, §9.1, landed 2026-12-14): `compose.yml` gives `webapi` `DueDiligence__Documents__UploadEnabled` from `DUE_DILIGENCE_UPLOAD_ENABLED` (empty: `false`) and `DueDiligence__Documents__StorageRoot=/due-diligence-documents`, with `data/due-diligence-documents/` mounted there. `DueDiligence__Documents__MaxFileBytes` is not set, so a copy is at most 10 MiB. `DueDiligence__Documents__MaxArchiveBytes` is not set either, so the copies of one archive of a due diligence file add up to at most 200 MiB; a value outside 1 MiB to 1 GiB stops `webapi` at start-up and names the key ([features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md) R16; landed 2026-12-17). A file is made in its request on `webapi`, which needs no queue, job or volume of its own. `worker` and `simulator` get none of it. The showcase leaves `DUE_DILIGENCE_UPLOAD_ENABLED` empty: an upload answers 409 `document_upload_off`, and every other route of the evidence works. With the upload on and no folder, `webapi` stops at start-up and names the key.

Market data sync command ([features/market-data-on-demand.md](features/market-data-on-demand.md) R9–R14, §8.1, landed 2026-12-07): `docker compose run --rm worker --sync-market-data` runs the code of `fx-rate-sync`, `fx-rate-history-sync` and `instrument-price-sync` once, with the configuration of `worker`, and exits. It needs no new key or setting. It does not listen and starts no Hangfire server. Its last line is `Market data sync: rates current for {n} of {m} directed pairs; prices current for {p} of {q} symbols; no current price: {symbols}`; it exits 1 when a rate part failed or no symbol is current. On the free plan of EODHD it spends 18 of the 20 calls of a day, so the scheduled price run of that day is refused after two symbols. Do not start it at the full hour or between 11:30 and 12:15 UTC. Nothing runs it automatically.

- `Api__BaseAddress` is `http://webapi:8080`. Traffic between containers on the internal network is plain HTTP.
- Each origin key is the public `https://` origin of that host. `Identity__Issuer` is `https://id.<domain>/`.
- `ForwardedHeaders__KnownNetworks__0` is `172.30.0.0/24` (§3).
- `DataProtection__KeysPath` is `/keys`. Each host mounts its own folder there (§7).
- `webapi` and `worker` share the `reports` folder, mounted at the same `Reports__StorageRoot`.
- Only `webapi` mounts `due-diligence-documents`. It is not under the reports folder, and no other host can read it.
- `LUCKYPENNY_LICENSE_KEY` is read by MediatR and AutoMapper themselves, not by our configuration. Only `webapi` registers them. When it is empty they log a license warning on start and keep working.
- Every .NET host also gets `OTEL_EXPORTER_OTLP_ENDPOINT` = `http://aspire-dashboard:18889` and `OTEL_SERVICE_NAME` = its container name from §3 (§5.1).

**Repository folder `deploy/`.** Holds everything the VPS needs that is not secret:

| File | Purpose |
| --- | --- |
| `deploy/compose.yml` | The compose project. Values come from `.env` on the VPS |
| `deploy/.env.example` | Every `.env` key with an empty value and a comment. No values |
| `deploy/caddy/Dockerfile` | Caddy with the `caddy-ratelimit` module |
| `deploy/caddy/Caddyfile` | Routing, TLS, rate limits, HSTS (§11) |
| `deploy/deploy.sh` | Deploy one image tag and wait until healthy (§9) |
| `deploy/rollback.sh` | Deploy the previous image tag |

The deploy job copies this folder to `/opt/mywealth` on the VPS on every deploy, so the compose file always comes from the same commit as the images. `.env`, `certs/` and `data/` live only on the VPS and are never in `deploy/`. Because the job overwrites these files, nothing is edited by hand in them on the VPS; anything that differs per server comes from `.env`.

`deploy/.env.example` names every `.env` key, secrets included. Besides the secrets in §6, `.env` holds: `IMAGE_TAG` and `PREVIOUS_IMAGE_TAG` (written by `deploy.sh`), `GHCR_OWNER`, `DOMAIN`, `ACME_EMAIL`, and `ACME_CA`. `ACME_CA` is empty for the production ACME issuer and set to the Let's Encrypt staging directory for a first start (§12).

### 5.1 Telemetry

The hosts already collect traces, metrics and logs through ServiceDefaults. They export over OTLP only when `OTEL_EXPORTER_OTLP_ENDPOINT` is set. In Development the AppHost sets it; in production the compose file does.

- **Viewer.** One `aspire-dashboard` container. The image tag is an exact version, the same as the Aspire packages in `Directory.Packages.props`, never `latest`.
- **Ingest.** The hosts send OTLP over gRPC to `aspire-dashboard:18889` on the internal network. That endpoint has no authentication. Any container on the internal network can write telemetry to it, and every container there is ours. It is not published.
- **Service names.** `OTEL_SERVICE_NAME` is the container name (`webapi`, `identity`, `worker`, `bff-adviser-portal`, `bff-customer-portal`, `back-office`, `simulator`), so the dashboard shows the same names as §3 and the Aspire dashboard in Development.
- **Health checks.** Requests to `/health` and `/alive` produce no trace ([production-hosting.md](features/production-hosting.md) R17), so the compose health checks do not fill the trace limit.
- **Access.** The UI port `18888` is published on `127.0.0.1` of the VPS only. The owner opens an SSH tunnel from their own computer, `ssh -N -L 18888:127.0.0.1:18888 <deploy-user>@<vps>`, and browses `http://localhost:18888`. The dashboard keeps its default browser-token login. The token is printed in the container log on each start (`docker compose logs aspire-dashboard`). Caddy never forwards to the dashboard.
- **Retention.** In memory only, with the dashboard's default per-resource limits (10,000 log entries, 10,000 traces, 50,000 metric points). When a limit is reached, the oldest entries go first. A restart of the container (VPS reboot, Docker restart, a change to its own compose entry or image tag) empties it. A deploy that changes only `IMAGE_TAG` does not recreate it.
- **Resources.** `mem_limit: 512m`. No health check: the image has no shell, and the hosts do not wait for it. A missing dashboard costs only telemetry; the hosts drop what they cannot send.

---

## 6. Secrets

| Secret | Used by | Lives in |
| --- | --- | --- |
| Four OIDC client secrets | `identity` and the matching client host (the fourth: `identity` and `simulator`) | `.env` on the VPS |
| Simulator party API key, at least 32 characters | `simulator`, and `worker` as the `simulator` bank connection's key ([features/deposit-matching.md](features/deposit-matching.md)) | `.env` on the VPS. Needed only with the simulator profile on; the simulator refuses to start without it |
| SQL `sa` password | `sql`, and the connection string of `webapi`, `identity`, `worker` | `.env` on the VPS |
| EODHD API key | `worker` | `.env` on the VPS |
| Lucky Penny license key (MediatR, AutoMapper) | `webapi` | `.env` on the VPS. The token copied from the Lucky Penny account page; the downloadable license file is not used |
| OpenIddict signing and encryption certificates | `identity` | `certs/` on the VPS: `signing.pfx`, `encryption.pfx` |
| OpenIddict certificate password (one password for both PFX files) | `identity` | `.env` on the VPS |
| Bootstrap SystemAdmin email and password | `webapi`, first start only | `.env` on the VPS. Removed after the first sign-in (§12) |
| Bootstrap SimulatorOperator email and password | `webapi`, first start of the simulator only | `.env` on the VPS. Removed after the first simulator sign-in (§12) |
| Rich seed password (`RICH_SEED_PASSWORD`) | `webapi --seed-rich` only: the password of every person the rich seed creates | `.env` on the VPS for the run only, and the owner's password manager. Removed after the run (§12 step 15) |
| Data Protection keys | `identity`, both BFFs, `back-office`, `simulator` | `data/dataprotection/<host>/` on the VPS, written by the hosts |
| VPS SSH private key, host, user, host key | deploy job | GitHub environment `production` secrets `VPS_SSH_KEY`, `VPS_HOST`, `VPS_USER`, `VPS_KNOWN_HOSTS` |
| GHCR read token | VPS `docker login` | VPS, set once. Classic personal access token with `read:packages` only |
| Smoke account passwords | post-deploy smoke test | GitHub environment `production` secrets ([smoke-test.md](smoke-test.md) §5) |

GitHub environment `production` also holds two variables that are not secret: `SMOKE_ADVISER_PORTAL_URL` and `SMOKE_CUSTOMER_PORTAL_URL` ([smoke-test.md](smoke-test.md) §5).

- `.env` is created by hand on the VPS from `deploy/.env.example`, `chmod 600`, owned by the deploy user. GitHub does not hold the runtime secrets. To change one, edit `.env` and run `docker compose up -d`.
- Values in `.env` use letters, digits and `-` only. `$` triggers compose interpolation, and quotes or `;` break the SQL connection string. The exception is `LUCKYPENNY_LICENSE_KEY`: it is a JWT, pasted as issued. Its `.` and `_` are safe because compose interpolates only `$` and the value never enters the connection string.
- Passwords that become Identity passwords (`BOOTSTRAP_SYSTEMADMIN_PASSWORD`, `BOOTSTRAP_SIMULATOROPERATOR_PASSWORD`, `RICH_SEED_PASSWORD`, and the smoke passwords of [smoke-test.md](smoke-test.md) §3) must pass the Identity password options: 8+ characters with an upper-case letter, a lower-case letter, a digit and a non-alphanumeric character (only `RequiredLength` differs from the ASP.NET Core Identity defaults). A `-` satisfies the last rule and is safe in `.env`. Otherwise `webapi` refuses to start (identity-auth §4.6), `webapi --seed-rich` exits with code 1 and names the failed rule, or the create form rejects the password.
- SystemAdmin credentials never leave the owner. CI never signs in as SystemAdmin.
- Aspire user secrets are for local Development only. They are not a deployment source.
- The OpenIddict certificates are self-signed and generated on the VPS: RSA 3072, valid 730 days, key usage `digitalSignature` for signing and `keyEncipherment` for encryption. Only the PFX files are kept.

---

## 7. Persistent state

Everything lives under `/opt/mywealth` on the VPS, owned by the deploy user, except the named Docker volumes.

| Path or volume | Kind | Content | If lost |
| --- | --- | --- | --- |
| `sql-data` | Named volume | `MyWealthDbV2` and `MyWealthSimulatorDb` | Rebuild (§12). Smoke data is recreated. The simulator starts a new world |
| `data/reports/` | Bind mount | Generated report files | Reports re-run on schedule or on request |
| `data/due-diligence-documents/` | Bind mount, `webapi` only | Copies of identity documents, one folder per Tenant, files named by ids ([features/due-diligence-evidence.md](features/due-diligence-evidence.md) §7.1). Empty while `DUE_DILIGENCE_UPLOAD_ENABLED` is not `true` | Cannot be rebuilt: a copy has no source. The records of the documents and the verifications stay in the database, and each lost copy answers 409 `document_copy_unavailable` |
| `data/dataprotection/<host>/` | Bind mount, one folder per host | ASP.NET Core Data Protection key ring of that host | Everyone signs in again |
| `certs/` | Bind mount, read-only | OpenIddict PFX files | Generate new ones; tokens issued earlier stop validating; everyone signs in again |
| `caddy-data`, `caddy-config` | Named volumes | TLS certificates from the ACME issuer, Caddy state | Caddy requests new ones |

The `aspire-dashboard` container has no volume. Its telemetry is not state (§5.1).

- The `<host>` folders are `identity`, `bff-adviser-portal`, `bff-customer-portal`, `back-office` and `simulator`. Each host mounts only its own folder at `/keys`, so no host can read another host's keys.
- The .NET hosts run as UID 1654. `data/reports/`, `data/due-diligence-documents/`, every `data/dataprotection/<host>/` and `certs/` must belong to UID 1654, or the host fails on first read or write.
- SQL Server runs as UID 10001. Docker sets the ownership of a new named volume, so `sql-data` needs no `chown`.

No scheduled backup is taken. A weekly `BACKUP DATABASE` to the VPS disk is a cheap later option, not part of this doc. A host that takes copies of identity documents needs a backup of `data/due-diligence-documents/` with the database (§14); the showcase takes none.

The one backup the operator takes is before the rich seed (§12 step 15, [features/rich-seed-outside-development.md](features/rich-seed-outside-development.md) R20): a `BACKUP DATABASE` of both `MyWealthDbV2` and `MyWealthSimulatorDb`, copied off the `sql-data` volume. The rich seed writes through many commands, each in its own transaction, so a run that fails after its checks can leave part of its data. Restoring both backups is the only way back, and the only way to remove the rich seed later; it also removes everything written since the backup.

---

## 8. Database

- SQL Server 2022 Express in a container. Express is free for production use. Its limits (about 1.4 GB buffer pool, 10 GB per database) fit this project.
- The databases `MyWealthDbV2` and `MyWealthSimulatorDb` are created by hand once, with `CREATE DATABASE`, before the first start of `webapi` and of `simulator` (§12). The schema applicator creates tables, not the database.
- `webapi` applies pending `database/schema/` scripts on start (ADR 0008). The `worker` runs the same applicator on its own start (ADR 0008 amendment 2026-11-19); because it starts only after `webapi` is healthy, it finds nothing pending. `identity` does not apply scripts. The simulator applies `database/simulator/` scripts to `MyWealthSimulatorDb` on its own start; no other host does, and no platform host connects to that database ([features/simulator.md](features/simulator.md) R14, R15). Only one instance of each runs. Each starts listening only after the applicator has finished.
- Scripts `0038` and `0039` ([features/client-money-accounts.md](features/client-money-accounts.md) §6) give every existing Custodial account a deposit reference and add no client money account. Until SystemAdmin adds a tenant's client money account for a currency on the tenant's configuration page in Back Office, no new Custodial account opens in that tenant and currency. Existing Custodial accounts keep working (R13).
- Every .NET container has a compose health check that runs the host with `--healthcheck` ([features/production-hosting.md](features/production-hosting.md)). Start order: `sql` healthy → `webapi` healthy → `identity`, `worker` → the BFFs and `back-office` once `identity` and `webapi` are healthy → `caddy`. With its profile on, `simulator` starts once `sql` and `identity` are healthy; `caddy` does not wait for it.

---

## 9. CD pipeline

Trigger: push to `master` after the CI workflow passes, or manual dispatch.

1. Build and test (existing CI workflow).
2. Build the portals, copy each `dist/` into its BFF `wwwroot/`, publish the seven images (the seventh is `mywealth-simulator`), push them to GHCR with tag `<sha>`.
3. Deploy job, GitHub environment `production`, `concurrency: production` (no two deploys at once):
   1. Check out the same commit. Write `VPS_SSH_KEY` and `VPS_KNOWN_HOSTS` to the runner's SSH folder.
   2. `scp -r deploy/.` to `/opt/mywealth` on the VPS. This overwrites `compose.yml`, `caddy/`, `deploy.sh`, `rollback.sh` and `.env.example`, and nothing else.
   3. Run `deploy.sh <sha>` over SSH. The script:
      - writes the current `IMAGE_TAG` to `PREVIOUS_IMAGE_TAG` and the new SHA to `IMAGE_TAG` in `.env`;
      - runs `docker compose build caddy`, so a changed Caddy Dockerfile takes effect;
      - runs `docker compose pull` and `docker compose up -d --remove-orphans --wait`, which returns only when every container with a health check is healthy, and fails otherwise (with the simulator profile on, an unhealthy simulator fails the deploy like any other host);
      - reloads the Caddyfile (`caddy reload`), so a changed Caddyfile takes effect even when the Caddy container is not recreated;
      - removes dangling image layers, and `mywealth-*` app images whose tag is neither `IMAGE_TAG` nor `PREVIOUS_IMAGE_TAG`. The Caddy builder and base images stay, so the next `build caddy` is a cache hit, and the previous tag stays, so a rollback starts without a pull.
4. Post-deploy smoke test (§10): the deploy workflow calls `.github/workflows/smoke.yml` as a reusable workflow.
5. If the smoke test fails, a rollback job runs `rollback.sh` over SSH. It deploys `PREVIOUS_IMAGE_TAG` with the same script. The workflow still ends red, so the failure is visible.

A rollback does not undo schema scripts. A script must stay compatible with the previous image for one deploy, or the rollback is manual. A rollback also keeps the `deploy/` files of the newer commit. A change to `compose.yml` must therefore work with the previous image for one deploy as well.

---

## 10. Post-deploy smoke test

Playwright, run from the GitHub runner against the public hostnames. The cases, the smoke tenant, the test project and its secrets are owned by [smoke-test.md](smoke-test.md).

| # | Account | Proves |
| --- | --- | --- |
| S1 | Smoke Adviser sees the Dashboard with its net-worth section | TLS, Caddy routing, OIDC through `bff-adviser-portal`, `webapi`, SQL |
| S2 | Smoke Customer sees their Account | The second OIDC client and Customer scope |

- Both cases only read. They post nothing.
- In production the smoke tenant is created by hand after the first deploy (§12), with the TenantCode, emails and rows fixed in [smoke-test.md](smoke-test.md) §3. It stays enabled.
- Toggling the smoke tenant on and off around each run was considered and rejected: it needs SystemAdmin credentials in CI, and a cancelled job leaves the tenant enabled anyway.

---

## 11. Security baseline

- Caddy is the only container with ports published on a public address. `webapi`, `worker`, `sql` and `aspire-dashboard` are never reachable from outside. Scalar on `webapi` is therefore not public.
- Health endpoints answer only on the health port `8081`, which Caddy never forwards to. On port `8080` they return 404.
- `sim.<domain>` has the same `public` snippet as the other sites (global rate limit, HSTS) and forwards to `simulator:8080` only. The simulator's party routes answer only on `8082`, matched on the connection's local port, and need the party API key ([features/simulator.md](features/simulator.md) R12, R30). The simulator is a public host for forwarded headers.
- Caddy rate-limits `POST /login*` on `id.<domain>` per client IP (about 10 per minute). The wildcard also catches `/login/`, which ASP.NET routing serves to the same page. `/connect/token` is not limited there: every OIDC client is confidential and there is no password grant. A loose global limit per IP applies on every host (about 300 per minute). It skips the internal network `172.30.0.0/24`, because the hosts reach `id.<domain>` through Caddy (§3), but not the gateway `172.30.0.1`, the source address of traffic that Docker's userland proxy forwards (IPv6 clients). The stock Caddy image has no rate limiting, so `deploy/caddy/Dockerfile` builds Caddy with the `caddy-ratelimit` module. Rate limiting is not added inside the hosts in this deploy.
- Hosted login locks an identity user for five minutes after five wrong passwords in a row, every role included ([identity-auth.md](features/identity-auth.md) §4.4). There is no unlock UI; clear a lockout in SQL as in [known-issues/hosted-login-lockout.md](known-issues/hosted-login-lockout.md).
- HSTS on every public hostname, set by Caddy. The hosts do not redirect to HTTPS themselves; Caddy redirects HTTP to HTTPS.
- Docker writes its own firewall rules, so a published container port bypasses the host firewall. No service except `caddy` and `aspire-dashboard` has `ports:`. `aspire-dashboard` publishes only `127.0.0.1:18888`, so the host firewall needs no rule for it. Docker Engine 28 or later is required: earlier versions let other machines on the provider's network reach ports published on `127.0.0.1`.
- Firewall on the VPS: allow 22, 80, 443 only. `caddy` also publishes `443/udp` for HTTP/3. Allowing `443/udp` in the firewall is optional; without it, browsers fall back to HTTP/2 over TCP. SSH by key only; password login is off for every user, root included. The deploy user is in the `docker` group, which is root-equivalent, and has no `sudo`.

Known gaps, accepted for the showcase. Each is recorded in [known-issues/](known-issues/README.md):

- Anyone who knows a tenantCode and an email can keep that account locked, and the smoke accounts are listed in [smoke-test.md](smoke-test.md). A locked smoke account fails the post-deploy smoke test and rolls back the deploy ([known-issues/hosted-login-lockout.md](known-issues/hosted-login-lockout.md)).
- A refresh grant does not re-check user status or the tenant flag. Revocation after disable or password change waits for the outbox ([identity-auth.md](features/identity-auth.md) §4.5). A dead-lettered event leaves a refresh token valid for up to 14 days, but after a disable `webapi` refuses every access token it mints: the current-user load re-checks person and tenant status on each request ([known-issues/refresh-grant-skips-status-check.md](known-issues/refresh-grant-skips-status-check.md)).
- The copies of identity documents in `data/due-diligence-documents/` and the document numbers in the database are not encrypted by the application ([features/due-diligence-evidence.md](features/due-diligence-evidence.md) point 13). Anyone with root or `docker` access on the VPS, or a copy of the database, can read them. The showcase takes no copy, and nothing stops a signed-in person from typing a real number, as for any particular.
- Data Protection keys are stored unencrypted at rest in `data/dataprotection/`. Anyone with root or `docker` access on the VPS can read them, which already gives full control of the hosts ([known-issues/dataprotection-keys-unencrypted.md](known-issues/dataprotection-keys-unencrypted.md)).

---

## 12. Rebuild runbook (empty VPS)

The operator runbook holds the commands. This list is the order and the outcome of each step.

1. Install the OS updates, create the deploy user with key-only SSH, turn off password login, configure the firewall (§11) and 2 GB of swap.
2. Install Docker Engine 28 or later from Docker's own package repository, with the compose plugin (§11). Add the deploy user to the `docker` group. Cap container logs (`json-file`, 20 MB × 5).
3. Point the five hostnames at the VPS (`sim.<domain>` included). Wait until all five resolve before Caddy starts; failed ACME validations count against the issuer's rate limit.
4. Create `/opt/mywealth` with `certs/`, `data/reports/`, `data/due-diligence-documents/` and one `data/dataprotection/<host>/` per host, `simulator` included (§7). Give `certs/` and `data/` to UID 1654.
5. Create `.env` from `deploy/.env.example` (§6). Keep a copy in the owner's password manager.
6. Generate the OpenIddict certificates into `certs/` (§6).
7. `docker login ghcr.io` with the read token.
8. Run the deploy workflow once by hand with the smoke test skipped. It copies `deploy/` to the VPS. Its first health wait fails because the database does not exist yet; the images and files are in place.
9. Start `sql` alone and create the databases `MyWealthDbV2` and `MyWealthSimulatorDb` (§8).
10. Set `ACME_CA` in `.env` to the staging issuer. Run `deploy.sh` with the current `master` SHA on the VPS. Once all four hostnames serve a staging certificate, clear `ACME_CA`, remove the `caddy-data` volume and start Caddy again, so it requests production certificates.
11. Sign in to Back Office as the bootstrap SystemAdmin ([identity-auth.md](features/identity-auth.md) §4.6). Remove the `Bootstrap__SystemAdmin__*` values from `.env` and run `docker compose up -d webapi`.
12. Optional, the simulator: set `COMPOSE_PROFILES=simulator` and the `BOOTSTRAP_SIMULATOROPERATOR_*` values in `.env` (`SIMULATOR_PARTY_API_KEY` is already set: `worker` needs it from the first deploy, §5), and run `deploy.sh` again. Sign in to `sim.<domain>` as the bootstrap simulator operator ([features/simulator.md](features/simulator.md) R9). Remove the `BOOTSTRAP_SIMULATOROPERATOR_*` values and run `docker compose up -d webapi`.
13. Create the smoke tenant and the asserted data ([smoke-test.md](smoke-test.md) §3). Store the Adviser and Customer passwords as GitHub secrets `SMOKE_ADVISER_PASSWORD` and `SMOKE_CUSTOMER_PASSWORD`, and the two portal URLs as variables, in environment `production`.
14. Optional: create the demo tenant with `docker compose run --rm webapi --seed-demo` ([features/demo-tenant-seed.md](features/demo-tenant-seed.md)). It creates tenant `demo`, its 18 instruments, its eleven report grants and its firm details, and no people. It exits 0 and logs one summary line. Running it again later adds only what is missing, such as a report grant added since the last run, and the FIF treatment rows of tax year 2026 on a demo tenant that an earlier version classified for tax year 2027 only; the log line then reads `tax year 2026 added 18` ([features/demo-catalog-tax-years.md](features/demo-catalog-tax-years.md) §8.1). Then store the real prices and the rate history at once with `docker compose run --rm worker --sync-market-data` (§5): its last line `prices current for 12 of 18 symbols` is the whole of what EODHD covers, because it does not cover the six NZD and JPY symbols ([known-issues/eodhd-nz-jp-coverage.md](known-issues/eodhd-nz-jp-coverage.md)). Without it, prices arrive with the next daily instrument-price run (12:00 UTC). The demo seed adds no client money account: before a Custodial account can be opened in the demo tenant, add one per currency on its configuration page in Back Office ([features/client-money-accounts.md](features/client-money-accounts.md) §9.1).
15. Optional, the rich seed for the owner ([features/rich-seed-outside-development.md](features/rich-seed-outside-development.md) §8.1), after step 14, a deploy that went green, and with `COMPOSE_PROFILES=simulator`. Run it after the market data sync command of step 14, so the real history is stored: the price job prices only the instruments that exist, so without step 14 first every price series of the seed is invented (its log then counts no live price series). Without the command, wait until the price job (12:00 UTC) and the FX jobs (11:30 UTC) have each run once after step 14. Back up `MyWealthDbV2` and `MyWealthSimulatorDb` (§7). Set `RICH_SEED_PASSWORD` in `.env` and keep it in the password manager. Run `docker compose run --rm simulator --seed-rich`, then `docker compose run --rm webapi --seed-rich`. The last log lines are `Rich seed: simulator done for world …` and `Rich seed: done`. A check that fails logs `Rich seed:` and what is missing, writes nothing and exits 1: fix it and run again. A failure after the checks names its step: restore both backups. Then remove `RICH_SEED_PASSWORD` from `.env`. The orders, payments and pulls it starts reach their later statuses when `worker` next runs. On any later day, `docker compose run --rm webapi --seed-rich` is a top-up run: it brings the NZD and JPY prices up to date, needs no `RICH_SEED_PASSWORD` and no backup, and logs `Rich seed: already seeded. Top-up: …` ([features/market-data-on-demand.md](features/market-data-on-demand.md) §8.1). The managed fund of the showcase comes from the full run only: a database that was seeded before 2027-01-02 keeps what it has, with no fund or with a fund that has no tax, no limits and five unit holders, and gets the fund of [features/rich-seed-fund-tax.md](features/rich-seed-fund-tax.md) when it is rebuilt from empty (R25 there).
16. Run the deploy workflow by hand with the smoke test on. It must go green end to end.

The runbook is the restore plan. Run it once on a throwaway VPS before the real deploy.

---

## 13. Code changes required before the first deploy

Found while writing this doc (2026-11-11). Updated 2026-11-12 with the decisions made in discussion.

| # | Gap today | Needed | Owner |
| --- | --- | --- | --- |
| 1 | `src/IdentityHost/Program.cs` always calls `AddDevelopmentEncryptionCertificate()` / `AddDevelopmentSigningCertificate()` and `DisableTransportSecurityRequirement()`. `architecture.md` already requires a production certificate | Landed: outside Development, load `signing.pfx` and `encryption.pfx` from `certs/`, set the issuer from `Identity__Issuer`, keep the transport security requirement on ([production-hosting.md](features/production-hosting.md) R1–R5) | Done |
| 2 | No host persists Data Protection keys | Landed: `identity`, both BFFs and `back-office` persist keys to their own folder and set an explicit application name ([production-hosting.md](features/production-hosting.md) R9, R10) | Done |
| 3 | Forwarded headers are applied only in Development (both BFFs, `back-office`). `identity` has none. `identity` and `webapi` call `UseHttpsRedirection` outside Development, which loops behind a TLS-terminating proxy and redirects the BFFs' plain-HTTP calls to `webapi` | Landed: outside Development, the public hosts trust `X-Forwarded-Proto` and `X-Forwarded-For` from the internal subnet only. `X-Forwarded-Host` is not needed: Caddy keeps the original `Host`. `identity` and `webapi` stop redirecting to HTTPS; `webapi` stops sending HSTS ([production-hosting.md](features/production-hosting.md) R6–R8, R11) | Done |
| 4 | The BFFs serve the SPA only through `DevelopmentSpaProxy` | Landed: when `Spa:DevServerUrl` is not set, each BFF serves the built SPA from `wwwroot`, with fallback to `index.html` for client routes, `no-cache` on `index.html` and `immutable` on `/assets/` ([bff-adviser-portal.md](features/bff-adviser-portal.md) §8.5, P1–P10, and [bff-customer-portal.md](features/bff-customer-portal.md) §8.5) | Done |
| 5 | `MapDefaultEndpoints` maps `/health` and `/alive` only in Development. Chiseled images cannot run `curl` for a compose health check | Landed: outside Development they are mapped on the health port only, matched on the connection's local port. Each host accepts `--healthcheck`, calls its own `/health` and exits ([production-hosting.md](features/production-hosting.md) R12–R15) | Done |
| 6 | The SystemAdmin exists only through `DevelopmentIdentitySeeder`. Production has no SystemAdmin | Landed: on start, `webapi` creates one SystemAdmin from `Bootstrap__SystemAdmin__*` when none exists, and fails before it listens when that configuration is incomplete or invalid ([identity-auth.md](features/identity-auth.md) §4.6, A25–A31) | Done |
| 7 | `TestSeed` runs only in Development. [tenants.md](features/tenants.md) R17 allows seeding only in Development | Decided 2026-11-12: no demo data for the first deploy. Recorded in [future-plans.md](future-plans.md) §6. Landed 2026-11-14: [features/demo-tenant-seed.md](features/demo-tenant-seed.md), the operator command `webapi --seed-demo` creates the demo tenant and its catalog without people (§12 step 14). Landed 2026-12-04: [features/rich-seed-outside-development.md](features/rich-seed-outside-development.md), the rich seed runs on the VPS with a password only the operator knows (§12 step 15). Shared demo logins for visitors stay in future-plans §6 | Done |
| 8 | The AppHost is Azure-shaped (`AddAzureContainerAppEnvironment`, `AddAzureSqlServer`) | Landed: the `deploy/` folder (§5): `compose.yml`, `.env.example`, `caddy/Dockerfile`, `caddy/Caddyfile`, `deploy.sh`, `rollback.sh`. The AppHost stays the Development orchestrator | Done |
| 9 | No Playwright project | Landed: `tests/Smoke.Tests`, its Development seed and `.github/workflows/smoke.yml` ([smoke-test.md](smoke-test.md) §8) | Done |
| 10 | No image publish or deploy workflow | Landed: `.github/workflows/deploy.yml` (§9), SPA copy into `wwwroot/`, `wwwroot/` of both BFFs in `.gitignore`. Item 4 serves that build | Done |

Suggested build order: 1, 3, 2, 5 (all in host start-up, mostly ServiceDefaults), then 4, then 6, then 8 and 10, then a rehearsal of §12 on a throwaway VPS.

---

## 14. Open decisions

None for the showcase. The domain name was the last one. It is chosen and kept out of this doc (§3). The compose file and the Caddyfile take it from `DOMAIN` in `.env`.

Before a real firm uses the platform, and before `DUE_DILIGENCE_UPLOAD_ENABLED` is `true` on any host: how the copies of identity documents and the document numbers are encrypted at rest (by the volume or by the application), and a backup of `data/due-diligence-documents/` taken with the database ([features/due-diligence-evidence.md](features/due-diligence-evidence.md) point 13, [roadmaps/kyc-roadmap.md](roadmaps/kyc-roadmap.md) Q7).
