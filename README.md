# MyWealthV2

A multi-tenant SaaS wealth management platform for advice firms: a ledger of cash and securities, custody operations, valuations, reports, and portals for advisers and their customers.

Built with **.NET 10 + Aspire** and Clean Architecture. Two React portals sit behind their own BFFs, next to a Blazor Back Office, one shared SQL Server database, and a simulator host that plays the outside parties (bank, broker, custodian, market data vendor).

This is a learning and showcase project. The design lives in [`docs/`](docs/): every behaviour is specified there first and built test-first.

## What it does

- **Firms and people.** A SystemAdmin runs the platform and its tenants (advice firms). Each tenant has TenantAdmins, Advisers and Customers.
- **Ledger.** Accounts with a journal of cash and security legs: transfers, interest, dividends, buys and sells, corporate actions, reversals, internal transfers and FX conversions.
- **Custody modes.** An account is `External` (held elsewhere, recorded by the adviser, who enters the outside party's numbers: prices, fees, FX rates, and dividends and interest with the tax withheld) or `Custodial` (held by the firm, which runs the money and the trades).
- **Custodial operations.** Client money accounts, deposit matching, withdrawals approved by a second person, bank and custodian reconciliation, orders and settlement through a broker, in-kind transfers, interest runs, corporate actions and dividends.
- **Holdings, net worth and valuation.** Average-cost holdings, net worth per currency, a daily valuation of every Custodial account, and funds under management over time in the firm's reporting currency.
- **Performance.** The time-weighted and the money-weighted return of a Custodial account and of a Customer, net and gross of the advisory fee.
- **Ledger controls.** A ledger check and repair, backdated entries on External accounts, a reverse in any order, and a period close per firm.
- **Model portfolios and fees.** Target weights rebalanced through orders, trade fee schedules per tenant, and an advisory fee accrued each day and collected each month.
- **Reports.** Customer, Book and Tenant reports as PDF, on request or on a schedule, among them the New Zealand FIF report, the tax year income summary and the performance report.
- **Market data.** End-of-day prices (EODHD) and FX rates (Frankfurter), with history.
- **Simulator.** A separate host that plays the bank, broker, custodian and market behind the platform's ports, with its own clock and outages.

The full feature map is in [`docs/function-plan.md`](docs/function-plan.md), and every feature has a spec under [`docs/features/`](docs/features/README.md).

## Status

Every accepted spec has landed and nothing is open ([`docs/README.md`](docs/README.md), "Current work"). Built so far: the platform foundation, the ledger, reports, the Customer Portal, custody modes, the whole Custodial roadmap (its end-to-end run across all outside parties was accepted on 2026-12-07), trade fees, historical valuation, income events, the FIF tax report, the ledger controls, the advisory fee and performance. The showcase is deployed on one VPS with Docker Compose behind Caddy, by GitHub Actions.

The directions that may come next are in [`docs/future-plans.md`](docs/future-plans.md).

| For | See |
|-----|-----|
| Feature Specs and their status | [`docs/features/README.md`](docs/features/README.md) |
| What is built, and by whom it is used | [`docs/function-plan.md`](docs/function-plan.md) |
| The plan each large function followed | [`docs/roadmaps/`](docs/roadmaps/) |
| What comes later | [`docs/future-plans.md`](docs/future-plans.md) |
| Accepted gaps | [`docs/known-issues/`](docs/known-issues/README.md) |

## Tech stack

| Layer | Technology |
|-------|------------|
| Backend | .NET 10, ASP.NET Core Minimal APIs, MediatR (CQRS), EF Core, Hangfire |
| Identity | OpenIddict (authorization code + PKCE), hosted login |
| Database | SQL Server, with versioned SQL scripts in `database/schema/` as schema truth |
| Portals | React, Redux Toolkit, TypeScript, Vite, Tailwind CSS, shadcn/ui |
| Back Office | Blazor + MudBlazor |
| Tests | NUnit, Shouldly, Respawn, Aspire testing, Vitest, Playwright |
| Delivery | .NET Aspire (Development), GitHub Actions, GHCR, Docker Compose, Caddy |

## Architecture

- Clean Architecture layers: Domain → Application → Infrastructure → Web.
- One shared database for all tenants. Isolation is checked twice (EF global filter and explicit checks) and proven by cross-tenant tests.
- BFF pattern for both portals: the SPA never holds tokens.
- Public ids are UUIDs. Internal integer keys never appear on the wire.
- No EF migrations: versioned SQL scripts are applied on start.
- Domain events go through a transactional outbox, delivered by the worker.
- Outside parties sit behind ports, with simulator adapters.

More in [`docs/architecture.md`](docs/architecture.md) and the decision records in [`docs/adr/`](docs/adr/README.md).

## Quick start

You need the .NET 10 SDK, Node.js with npm, and Docker.

```bash
git clone https://github.com/louis297/MyWealthV2.git
cd MyWealthV2
dotnet run --project src/AppHost
```

On first run the AppHost asks for its secret parameters: the OIDC client secrets, the simulator API key and the EODHD API key. The Aspire dashboard then lists the URL of every resource. Development seeds a test tenant, a SystemAdmin and a SimulatorOperator.

`dotnet test` runs the .NET suites. The database-backed suites start their own SQL Server container.

## Documentation

Start at [`docs/README.md`](docs/README.md). Other entry points:

- [`docs/glossary.md`](docs/glossary.md): shared terms
- [`docs/domain-model.md`](docs/domain-model.md), [`docs/database-design.md`](docs/database-design.md), [`docs/api-design.md`](docs/api-design.md): domain, schema and HTTP conventions
- [`docs/adviser-portal/`](docs/adviser-portal/README.md), [`docs/customer-portal/`](docs/customer-portal/README.md), [`docs/backoffice/`](docs/backoffice/README.md): the three user interfaces
- [`docs/deployment.md`](docs/deployment.md) and [`docs/smoke-test.md`](docs/smoke-test.md): hosting, the delivery pipeline and the post-deploy smoke test

Coding and commit rules for agents are in [`CLAUDE.md`](CLAUDE.md).

## License

Not yet decided.
