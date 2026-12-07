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

Every accepted spec has landed and nothing is open ([`docs/README.md`](docs/README.md), "Current work"). Every step of the Custodial roadmap is done: its end-to-end run across all outside parties was a manual test, accepted on 2026-12-07. The directions that may come next are in [`docs/future-plans.md`](docs/future-plans.md).

What has landed:

- **Foundation.** The platform foundation, the ledger, reports, the Customer Portal, custody modes, every flow of the Custodial roadmap, trade fees, historical valuation, and income events (dividends and interest with their tax, on both custody modes). Every hand-entered transaction type has its own create route, `POST /transactions/{action}`.
- **FIF tax report.** All five parts. Each Instrument states its issuer country and its FIF treatment per tax year. A read turns one Customer's ledger into the tax events of a tax year in NZD, and gives the cost in NZD of each holding, the NZ$50,000 threshold test of the year, and the FIF income under the fair dividend rate method (with its quick sale adjustment) and under the comparative value method. The FIF Report prints that read as a PDF for one Customer and one tax year, from the Customer page of the Adviser Portal and the Reports page of the Customer Portal.
- **Tax Year Income Summary.** From the same two places, it lists the dividends and interest of one Customer and one tax year in NZD, with the tax taken and the imputation credits.
- **Ledger check and repair.** A SystemAdmin can run a ledger check of a Tenant. It walks the cost of every holding in date order and lists the holdings whose stored cost differs from it and the Accounts whose cash went below 0 on the way; it stores and repairs nothing. A ledger repair restates the cost of each sale whose stored cost differs from that walk, and the holding row with it, under the Account lock and with a record of every changed figure.
  - The Back Office has pages for both: the check of a Tenant or of one Account with every step of each walk, the Repair action with a confirm step, and the records. Its Tenant page shows the close date.
  - A TenantAdmin reads the ledger check and the ledger replay records of the own firm on the Ledger check pages of the Adviser Portal, with what to do about each fault and whether it sits in the closed period, so the person who closes a period can see a fault first. A repair stays the platform's.
- **Backdated entries and reverses.** On an External account every hand entry is checked at its own place in date order, and an entry or a reverse with a security leg restates the later sales of its holding in the same database transaction. A Transaction with a security leg can be reversed whatever was posted after it, on both custody modes and by the break of a fill, unless the history it leaves would be invalid.
- **Value on a day.** A valuation of a past day shows what each holding had cost by the end of that day, its average cost and its unrealised gain, and the daily valuation run stores them. Both portals show that valuation line by line on a "Value on a day" page of each account: the stored figures for a stored day of a Custodial account, and the ledger for every other day.
- **Period close.** A TenantAdmin can close the books through a date. No hand entry is dated on or before it, nothing booked there is reversed by hand, and every move of the date, forward or back, is recorded. The Adviser Portal has a page for it, bounds "Booked at" by the date, and offers no Reverse for a Transaction booked on or before it.
  - The daily valuation run also stores the closed days of accounts held elsewhere, and the close date can no longer move back before a stored day. An External account with a closed day stored shows a chart of its stored days in both portals, and "Value on a day" shows the stored value of such a day. The Period close page says how far the External accounts are stored, and so how far back the close date can still move.
  - A closed day keeps the prices and exchange rates it was closed with. A row the price or rate jobs store later still counts for an open day and for every other firm, but not for that closed day, so its valuation, its stored value and a closed tax year no longer change.
  - The tax year read, the FIF Report and the Tax Year Income Summary say whether a tax year is closed, and the report of a closed tax year names what can still change its figures: a holding classified differently, or a reopening. The tax year form of both portals marks a closed tax year and says, before a report is made, whether it can still change.
  - A broken trade held because its fill was booked in a closed period can be tried again by a TenantAdmin after moving the close date back: the platform then reverses it, or says what else stops the reverse.
- **Late reads on Custodial accounts.** A deposit, a payout, a trade or a transfer that the platform reads after its day is booked on the date the bank, the broker or the custodian gave, while that day is still open, and no stored valuation or interest accrual is ever restated. Both portals show such a row on that date, and the interest pages say that interest is counted two days later.
- **Advisory fee.** A firm sets its advisory fee per currency as marginal bands of annual rates from a later date. Every day the platform works out and stores the fee each Custodial account earned on its stored value of the day; the Customer reads the rates and what has accrued.
  - Once a calendar month is accrued in full, it is billed as one charge and collected from the account's cash that is not reserved. What cannot be collected is an unpaid advisory fee, taken off the cash the account can spend or withdraw until a later run collects it or a TenantAdmin waives it.
  - An account closure takes the advisory fee before it works out the payout: it bills what has accrued through the last stored day and collects every unpaid charge from the cash. When the cash does not cover the fee, only a TenantAdmin can close the account, by waiving the rest.
  - The Adviser Portal has an Advisory fees tab on the Fees page (the schedules and their preview, the firm's advisory fee runs) and, on each Custodial account, the rates, the fee accrued, the unpaid fee, the charges with their days and the waiver of a charge; the transaction, Close account, accounts list and reconciliation pages name the fee. The Customer Portal shows the fee owed, the rates now and later, the fee so far and the charges on the account page. The Back Office shows the advisory fee runs of a Tenant, with a form to run one through a date.
- **Performance.**
  - `GET /accounts/{id}/performance` gives the time-weighted and the money-weighted return of a Custodial account over a period of days, each net and gross of the advisory fee, from the stored valuations and the ledger, with the flows from outside and the factor of each day. A day with a missing price is bridged and the return marked approximate; no figure is made from a value that is not there.
  - `GET /users/customers/{id}/performance` gives the same returns for all Custodial accounts of one Customer together, in the Tenant's reporting currency: each day and each flow folded at the rate of its own day, a transfer or a conversion between the Customer's own accounts no flow, and the return of each account beside the total.
  - The Performance Report, the sixth report of the catalog, prints those returns for one Customer and a period as a PDF, with the return of each month, every flow, rate and day, and three charts drawn on the server. An Adviser or the Customer asks for it with a period form. Both portals show those returns on the page of an account and of a Customer.
- **Market data on demand.** A second run of `webapi --seed-rich` tops up the price and rate series the rich seed invented, and `worker --sync-market-data` runs the market data sync jobs once and exits.
- **Deployment.** The showcase is deployed on one VPS with Docker Compose behind Caddy, by GitHub Actions.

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
