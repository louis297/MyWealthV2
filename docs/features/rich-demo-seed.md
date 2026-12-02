---
title: Rich demo seed
status: accepted
phase: 3
language: en
owner: ""
created: 2026-12-02
last_updated: 2026-12-02
related:
  - ../glossary.md
  - ../future-plans.md
  - demo-tenant-seed.md
  - simulator.md
  - backdated-entries.md
  - outside-date-booking.md
  - valuation-run.md
  - closed-day-valuations.md
  - period-close.md
  - tenants.md
  - ../adr/0021-outside-parties-behind-ports.md
---

# Rich demo seed

A developer runs two one-shot commands against the local Development databases to fill the demo tenant with a year of realistic data: `simulator --seed-rich` writes the outside parties' side, `webapi --seed-rich` writes the platform side. Both are explicit, Development-only and idempotent. They add no script, no route and no policy.

**Status is `accepted` (2026-12-02).** It is the build contract for §12. The test databases are never touched: functional and integration tests keep building their own data (tenants R17).

---

## 1. Summary

The demo tenant today holds one Customer, five Accounts and twelve Transactions (`TestSeed`). That is enough for the functional tests' needs, but not for designing the portals: most list pages are empty, no list has a second page, every status shows one value, and the funds under management chart is flat because the seeded prices and rates stop on 2026-03-31.

The **rich seed** adds about 24 Customers, 3 Advisers, 60 Accounts and a year of history to tenant `demo`, and leaves every workflow page with rows in more than one status. It goes through the application commands wherever a command accepts the data, so the entry check, the ledger replay and every validation run as they do for a person. Where no command can write the past (the history of a Custodial account, a fee schedule with a past first day, prices and rates), it writes rows as `TestSeed` does, and the run ends with a ledger check that must report nothing.

The rule that distinguishes this slice: the rich seed produces data only through paths the platform already has. It adds no shortcut that a person could not take, apart from the rows `TestSeed` already writes by the same method.

---

## 2. Scope

**In**

- `webapi --seed-rich`: the platform side (§4.2–§4.6)
- `simulator --seed-rich`: the outside parties' side in the simulator's own database (§4.7)
- Two AppHost resources with explicit start, `seed-rich` and `simulator-seed-rich`, so a developer starts each from the Aspire dashboard or with `aspire resource <name> start` (§8.1)
- A deterministic generator: the same seed number and the same run day give the same rows (R6)
- The coverage list of §9: the pages each part of the data is for
- Tests: Application.UnitTests for the argument checks, Application.FunctionalTests for the platform side, Simulator.Tests for the simulator side

**Out**

- Any environment other than Development. Reuse for visitors is [future-plans.md](../future-plans.md) §6 and stays open (§11)
- The test databases and TestAppHost. The functional tests do not rely on the rich seed
- Changing `TestSeed`, `DevelopmentIdentitySeeder` or the demo seed. The rich seed adds to what they wrote and changes none of it
- Tenant `demo2`. It stays sparse, so the empty states can still be seen
- Customers in `PendingActivation`: no command creates one, because invitation is not built
- A reset or a delete of seeded data. To seed again, a developer recreates the local database (R4)
- Hand-matching a statement line, and any step that waits for the worker
- An HTTP route, a Back Office page, a schema script or a new permission

---

## 3. Stories

1. As a developer designing the portals, I start one resource and then another, and every list page of the Adviser Portal and the Customer Portal has rows, more than one page where a list pages, and each status of its workflow.
2. As a developer, the funds under management chart and each account's value chart show a year of movement in both the Adviser Portal and the Customer Portal.
3. As a developer, I see what the pages do with long names, names with diacritics or CJK characters, amounts in the billions, a balance of 0 and an amount in JPY.
4. As a developer, two screenshots taken on two fresh databases on the same day show the same data, so a before-and-after comparison shows only the design change.
5. As a developer, I start the seed twice by mistake and nothing changes the second time.

---

## 4. Rules

### 4.1 Running

| ID | Rule |
| --- | --- |
| R1 | **Commands.** `webapi` runs the platform side only when its first argument is exactly `--seed-rich`; `simulator` runs the outside parties' side only when its first argument is exactly `--seed-rich`. Each builds its host services, runs its schema applicator as start-up does, runs the seed, then exits with code 0 on success and 1 on failure. Neither listens on a port. |
| R2 | **Development only.** In any environment other than Development, each command logs that the rich seed is Development-only, writes nothing and exits with code 1. |
| R3 | **Nothing runs it automatically.** Not host start-up, not the AppHost on start, not a script or workflow. The two AppHost resources start only when a person starts them. |
| R4 | **Once per database.** Each command first looks for its marker: on the platform the Adviser `rich-adviser-1@localhost` in tenant `demo`, in the simulator the marker of §4.7. When the marker exists it logs `Rich seed: already seeded` and exits with code 0, writing nothing. The platform side writes through many commands, each in its own transaction, so a failed run can leave part of its data; the log then says so and names the step, and a developer recreates the local database before running it again. |
| R5 | **Order.** The simulator side runs first, then the platform side. Neither reads the other's database (ADR 0021 rules 2, 21, 22). The platform side does not wait for the worker: orders, payments and pulls reach their later statuses when the worker next runs, usually within minutes (§9). The valuation, interest and advisory fee runs do not wait for the worker either: the seed starts them itself (R30). |

### 4.2 Determinism and time

| ID | Rule |
| --- | --- |
| R6 | **Generator.** Every choice the seed makes (names, amounts, dates, which status) comes from a generator built from a fixed seed number (`RichSeed:Seed`, default `2026`), a purpose name and a sequence number, as the simulator's generators are (simulator R26). No `Random.Shared`. Two runs with the same seed number on the same run day, against databases in the same state, write the same rows except for generated ids and the instants the server stamps. |
| R7 | **Window.** The **run day** `D` is today in UTC when the platform side starts. The history covers the **seed window**, `D − 365` to `D − 1`. Every date the seed chooses is placed relative to `D`, so a run on another day shifts every date by the same number of days. |
| R8 | **Scale.** `RichSeed:Scale` (default `1`) multiplies the number of Customers, Accounts and Transactions; the integration tests use a small value. Every workflow status of §9 is written at any scale. |

### 4.3 People

| ID | Rule |
| --- | --- |
| R9 | **Advisers.** Three Advisers, `rich-adviser-1@localhost` to `rich-adviser-3@localhost`, created with `CreateAdviser` by the demo TenantAdmin. With the seeded `Demo Adviser`, the firm has four. |
| R10 | **Customers.** 24 Customers at scale 1, `rich-customer-01@localhost` onward, created with `CreateCustomer` by the demo TenantAdmin and spread over the four Advisers unevenly (one Adviser has more than 20 Customers with the seeded one, so the Adviser filter and the Customers list both page). Every password is the Development password of `DevelopmentIdentitySeeder`. |
| R11 | **Names.** Names come from a fixed list in the seed that includes: one name longer than 60 characters, names with macrons and apostrophes (for example `Tāne Ngāwhika`, `Siobhán O'Connor`), a CJK name, and a hyphenated surname. |
| R12 | **Statuses.** Two Customers and one rich-seed Adviser are disabled with the disable commands right after the people are created: the two Customers belong to that Adviser, because an Adviser with a Customer who is not disabled cannot be disabled, and they get no Accounts, because a Customer with an active Account cannot be disabled. The second rich-seed Adviser gets no Customers. Every other seeded person is Active. |
| R13 | **Tax details.** Two thirds of the Customers get a tax profile, with each RWT rate the profile allows; the rest stay not provided. |

### 4.4 External accounts and their history

| ID | Rule |
| --- | --- |
| R14 | **Accounts.** Each Customer gets one to four Accounts with `CreateAccount`, created by their Adviser: every account type a person can open (`Bank`, `Cash`, `Brokerage`, `Other`; accounts R8 still refuses `Property` and `Credit`), every currency of the demo catalog (NZD, AUD, USD, EUR, GBP, JPY), and one closed Account per five Customers, closed with `CloseAccount` after its cash is moved out. Every active Customer has an NZD bank account. Most are External. |
| R15 | **History through the commands.** Every Transaction of an External account is created with `CreateTransaction`, `CreateDividend`, `CreateInternalTransfer` or `CreateFxConversion` by the Account's Adviser, with a `bookedAt` in the seed window. They pass the entry check and end with the ledger replay as any hand entry does ([backdated-entries.md](backdated-entries.md)). |
| R16 | **Shape of the history.** A brokerage account starts with a `TransferIn` and `OpeningHoldings` near the start of the window, then buys and sells monthly, receives dividends, and has one `Split` or `Bonus` in the year. A bank account has monthly income and spending, and moves money into the Customer's NZD brokerage and converts some into the Customer's USD account (the seeded rates are to and from USD). No balance goes below 0: the entry check refuses it, and no account type that may be negative can be opened yet. About 1,500 Transactions at scale 1, so the Transactions list pages and an Account's activity is long. |
| R17 | **Edge amounts.** At least one Account above 1,000,000,000 in its currency (a JPY brokerage), one above 10,000,000 in USD, one with a balance of exactly 0, and amounts with cents that do not round to whole units. |
| R18 | **Out of order.** Up to three `StockIn`s are created after every other entry, each dated two days before the first `Sell` of a holding with no split or bonus, so each causes a ledger replay with the cause `Entry`; and three transfers out of bank accounts are reversed with `ReverseTransaction`. The Ledger replay records page and reversed rows then have content. |

### 4.5 Custodial accounts and their history

| ID | Rule |
| --- | --- |
| R19 | **Accounts.** About twelve Custodial brokerage accounts in USD and NZD, the currencies with a client money account in the demo tenant, spread over the active Customers, and at least three at any scale (R8): the first holds the requests of R24 and the orders placed by hand, and no portfolio, because an open transfer of securities or an open order keeps a portfolio off an account; the others are given a portfolio, and an account holds one open rebalance at a time. Each is opened with `CreateAccount` by the Customer's Adviser, so it gets its deposit reference as any new one does; then its opening day (`Created`) is moved back to a day in the first half of the window, as TestSeed does for its Custodial demo account. |
| R20 | **History as rows.** The past of a Custodial account cannot be written through a flow: a flow books on an open day only, and no open day is before the day the Account was created ([outside-date-booking.md](outside-date-booking.md)). The seed therefore writes its initial funding, quarterly top-ups, monthly buys and a sale every four months as Transactions with source `Seed`, at the stored price of each day, and then its `Holdings` rows, by the method TestSeed uses for its Custodial demo account. A dividend on a Custodial account comes from a corporate action, so none is written here. |
| R21 | **Schedules in the past.** One interest rate schedule per currency from the first day of the window, and the advisory fee schedules `TestSeed` already writes, so the interest and advisory fee runs of R30 accrue the past days of these accounts. A schedule with a past first day is written as a row, as `TestSeed` writes its advisory fee schedule, because the commands refuse it. |
| R22 | **Prices and rates.** For every active instrument of the demo tenant and every currency pair `TestSeed` writes, one price per weekday and one rate per day over the seed window, only where no row of that instrument or pair and date exists. Each series is a random walk from the generator that stays within 40 % of its `TestSeed` opening value. A real bar the price job already stored is kept. |
| R23 | **Ledger check.** After the rows of R19–R20 are written, the platform side runs the ledger check of the demo tenant. Any holding that differs or any cash balance below 0 makes the run fail with code 1. |

### 4.6 Work in progress

| ID | Rule |
| --- | --- |
| R24 | **Through the commands.** Every item of this section is created and moved with the command a person uses, by the person the flow names: the Adviser to request, the TenantAdmin to approve, and the second demo TenantAdmin (`tenant-admin-b@localhost`) where a rule asks for a second person. |
| R25 | **Coverage.** Each workflow of §9 gets at least one item in each status a person can reach without waiting for the worker. The statuses that only the worker or an outside party sets (a filled order, a paid withdrawal, a completed settlement, a stored run) come from the flows of the items the seed starts. |
| R26 | **Period close.** After the items of R24–R25, the platform side closes the period through the last 31 March that is at least two days before `D`, with the note `Rich seed`. A closed tax year is then marked on the tax reports. The close does not hold back the runs of R30: the valuation run checks the close date only for External accounts, where a closed day is what it stores ([closed-day-valuations.md](closed-day-valuations.md)); the interest run and the advisory fee run do not read it, and both book what they pay or collect at the time of the run, outside the closed period. |
| R30 | **Runs.** The last steps of the platform side start, as the Development SystemAdmin and with the commands a SystemAdmin uses, a valuation run of tenant `demo` through the last final day, then an interest run as of `D − 1`, then an advisory fee run through the last final day. Each runs at once, in that order, after the close of R26, so the past days of every Custodial account and the closed days of every External account are stored before the command exits. The worker's daily runs carry on from there. |

### 4.7 The simulator side

| ID | Rule |
| --- | --- |
| R27 | **What it writes.** In the simulator's own database only, through the control routes' own handlers as the actor `Rich seed`: on each demo trust account (`SIM-DEMO-USD`, `SIM-DEMO-NZD`) four receipts with references that match no Account (they become unmatched statement lines), one of them delivered twice, a fifth that is recalled, a bank charge and the bank's interest; on each demo safekeeping account two movements in from a counterparty that no transfer names (they stay unmatched custody movements); and on the simulated instruments two corporate actions announced and one cancelled. Value dates fall in the last 30 days of the simulator clock. An ex-date must be after the simulator day, so the first announcement has tomorrow's ex-date and becomes effective on the next simulator day. |
| R28 | **Marker.** The simulator side records its run in the control log, action `RichSeed`, with the world id as its detail. A run in a world whose log already has that entry writes nothing (R4). A reset starts a new world, and the control log is kept, so the seed can run again after one. |
| R29 | **No platform data.** The simulator side knows only the simulator's own standing accounts and instruments. It never uses an Account's deposit reference or any other platform value. |

---

## 5. Domain

No new types. The seed uses the existing commands and factories.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| — | none | Relies on the existing unique indexes the commands and `TestSeed` already rely on |

Script: **none**. The seed is not a schema script.

---

## 7. Application use cases

None new. The platform side is Infrastructure code called from the `webapi` entry point, like the demo seed. It sends existing commands through the application pipeline with a current user set to the person each step names (R24). The simulator side is code in the simulator host that writes through the same code paths as its control routes.

---

## 8. API

None. No route, no policy.

### 8.1 Running it

From the Aspire dashboard: start `simulator-seed-rich`, wait for it to finish, then start `seed-rich`. Or from a shell, with the AppHost running:

```bash
aspire resource simulator-seed-rich start
aspire resource seed-rich start
```

Each resource is the host's own project with the argument `--seed-rich`, the same references and connection strings as the running host, and explicit start. Because each starts after the running hosts have applied their schema scripts, it does not race them.

---

## 9. Coverage

What the data is for: the page each part fills. Pages not listed are forms, which need only the people and Accounts.

| Page (Adviser Portal unless named) | Data |
| --- | --- |
| Dashboard; Customer Portal Dashboard | A year of stored valuations for Custodial accounts and the closed days of External accounts (R19–R22, R26, R30); External totals in six currencies |
| Customers, Advisers | 25 Customers, 4 Advisers, two pages of Customers, disabled people (R9–R12) |
| Accounts, Account, Value on a day | Every account type and currency, a closed Account, edge amounts (R14, R17) |
| Transactions, Transaction | About 1,500 rows, reversals (R16, R18) |
| Portfolios, Rebalances, Orders, Trade settlements | Two portfolios that hold every Custodial account but the first; rebalances left `Proposed`, one cancelled, one confirmed (its orders go to the simulated broker); on the first account an order placed by hand and one cancelled |
| Transfers (in-kind) | Requested, approved (sent by the worker), rejected, cancelled |
| Withdrawals | Requested, approved (paid or returned by the simulated bank), rejected, cancelled |
| Adjustments | Requested, approved by the second TenantAdmin, rejected, cancelled |
| Bank account checks | Pending, verified, rejected, removed |
| Migration batches | Draft, submitted, cancelled. The submitted batch fills a new, empty Custodial account with holdings only: a batch fills empty accounts only, and its cash would need matching bank receipts first |
| Corporate actions | Manual: announced, cancelled. From the simulator: announced, effective, cancelled (R27) |
| Bank receipts, Bank reconciliation | Unmatched lines, a duplicate, a recall, charges and interest (R27); one reconciliation run per client money account |
| Custody movements, Custodian reconciliation | Unmatched movements (R27); one reconciliation run per safekeeping account |
| Interest rates, Interest runs; Fees, Advisory fee runs | Past schedules (R21); one manual run of each kind that stores the past days (R30), then the worker's daily runs |
| Account closure | A new, empty Custodial account closed with `RequestAccountClosure`, so a closure run exists; the other Custodial accounts hold open requests and rebalances |
| Period close, Ledger check, Ledger replay records | A closed period (R26), a clean ledger check (R23), replay records (R18) |
| Reports | Three reports requested, one schedule |
| Customer Portal Accounts, Account, Reports, Profile | The same data, seen as `rich-customer-01@localhost` |

Tenant `demo2` keeps its sparse data for the empty states.

---

## 10. Tests

| Project | Assert |
| --- | --- |
| Application.UnitTests (`Hosting/`) | `--seed-rich` as first argument is detected on `webapi` and on `simulator`; any other first argument, or `--seed-rich` later in the list, is not |
| Application.FunctionalTests (`RichSeed/`) | On a database after `TestSeed`, at a small scale: one run creates the people, Accounts and Transactions of §4.3–§4.5, each status of §9 that the seed sets, and a ledger check with nothing listed |
| Application.FunctionalTests (`RichSeed/`) | After the run, every Custodial account has a stored valuation for each day from its opening day through the last final day, its interest and advisory fee accrued through the same days, and every External account a stored valuation for each closed day; the three runs are manual runs by the Development SystemAdmin |
| Application.FunctionalTests (`RichSeed/`) | A second run writes nothing and logs `already seeded` |
| Application.FunctionalTests (`RichSeed/`) | Two runs on two fresh databases with the same seed number and the same run day give the same rows, compared without ids and server instants |
| Application.FunctionalTests (`RichSeed/`) | Outside Development the command writes nothing and exits with code 1 |
| Application.FunctionalTests (`RichSeed/`) | `demo2` and every row `TestSeed` wrote are unchanged |
| Simulator.Tests | One run writes the receipts, charges, interest, movements and corporate actions of R27 with ids that contain the world id; a second run in the same world writes nothing; a run after a reset writes them again |

The platform side is tested in Application.FunctionalTests, not in Infrastructure.IntegrationTests: it sends the application commands through the full pipeline (validation, authorization, the current user, Identity), which only the functional host builds. Each test seeds the demo firm and `TestSeed` itself before the run, as webapi does on a Development start; no other functional test relies on that data (tenants R17).

---

## 11. Locked in this spec

No new ADR.

| Item | Lock |
| --- | --- |
| Callers | A developer, through `webapi --seed-rich` and `simulator --seed-rich`, from two explicit-start AppHost resources |
| Environment | Development only |
| Tenant | `demo`; `demo2` untouched |
| Method | Commands wherever a command accepts the data; rows as `TestSeed` writes them for the past of Custodial accounts, past schedules, prices and rates |
| Determinism | Seed number and run day decide every choice |
| Scripts / policy | None |

Still open, not this slice:

- Using the rich seed for the visitors' demo ([future-plans.md](../future-plans.md) §6): whether it runs outside Development, and how it fits a nightly reset
- Hand-matched statement lines, which need the worker to have pulled the lines first
### Changes to other docs (made when this spec was accepted, 2026-12-02)

- [glossary.md](../glossary.md): the *Rich seed* and *Seed window* rows
- [features/README.md](README.md): the index row
- [future-plans.md](../future-plans.md) §6: the rich seed as a candidate data set for visitors
- [demo-tenant-seed.md](demo-tenant-seed.md) §2 Out: a pointer to this spec for people and ledger data in Development

---

## 12. Suggested commits

<!-- Removed when the slice lands. See "Current design, not history" in ../README.md. -->

The repository should build after each commit. Agents split each line into red then green.

1. Argument checks for `--seed-rich` on both hosts, the Development-only exit and the marker check (R1–R4)
2. The generator, the seed window and the scale setting (R6–R8)
3. People (R9–R13)
4. External accounts and their history through the commands (R14–R18)
5. Custodial accounts, past schedules, prices and rates, and the ledger check (R19–R23)
6. Work in progress, period close and the three runs (R24–R26, R30)
7. The simulator side (R27–R29)
8. The two AppHost resources (wiring, no logic)
