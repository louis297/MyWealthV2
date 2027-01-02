---
title: Rich seed outside Development
status: accepted
language: en
owner: ""
created: 2026-12-04
last_updated: 2027-01-02
related:
  - compliance-role.md
  - due-diligence-file-and-register.md
  - account-monitoring.md
  - ../glossary.md
  - ../future-plans.md
  - ../deployment.md
  - rich-demo-seed.md
  - demo-tenant-seed.md
  - tenants.md
  - identity-auth.md
  - simulator.md
  - instrument-prices.md
  - fx-rates.md
  - ../known-issues/hosted-login-lockout.md
  - ../known-issues/eodhd-nz-jp-coverage.md
  - market-data-on-demand.md
  - demo-catalog-tax-years.md
  - portfolio-purpose.md
  - rich-seed-fund-tax.md
---

# Rich seed outside Development

The operator runs the rich seed on the VPS: `simulator --seed-rich`, then `webapi --seed-rich`. The demo tenant of the showcase then holds the same year of data a developer sees locally. Every person the seed creates signs in with one password that only the operator knows, so the data is for the owner to look at and to show, not for visitors.

**Status is `accepted` (2026-12-04), landed 2026-12-04.** It changes rules of [rich-demo-seed.md](rich-demo-seed.md), which stays the owner of what the rich seed writes; this spec owns what is needed for the seed to run where `TestSeed` and `DevelopmentIdentitySeeder` do not. The rules that [market-data-on-demand.md](market-data-on-demand.md) changed on 2026-12-07 (§14), the top-up run, the row of the run day and the market data sync command of §8.1, landed the same day.

---

## 1. Summary

The rich seed is Development only today (rich-demo-seed R2), and it stands on rows that only the Development seeders write: the demo firm's two TenantAdmins, its Adviser and its Customer, its client money and safekeeping accounts, its fee schedules, a fake price for every instrument on 2026-01-01 and a known SystemAdmin. A production database has none of these. It has the demo tenant with its catalog and report grants, when the operator has run the demo seed, and real prices and rates from the worker's jobs.

This slice makes four changes:

1. **Any environment.** Both commands run where they are started. Outside Development the platform side needs a password from configuration, and gives it to every person it creates.
2. **Seed base.** The platform side first ensures what it stands on: it runs the demo seed, then adds the five people and the firm settings where they are missing. In Development they exist already, so this step writes nothing there.
3. **Real prices stay real.** A price or rate series that the worker's jobs keep up to date gets no invented row among its real ones. The seed only continues it backwards to the start of the seed window. A series nobody feeds (the NZD and JPY instruments, and every series in a Development database without the jobs) is written from its opening value through the run day, and a later run of the platform side continues it (the top-up run, [market-data-on-demand.md](market-data-on-demand.md) §4.1).
4. **Checked before it writes.** The platform side checks what it needs before its first write, because a run that fails half-way cannot be undone on the VPS except by restoring a backup.

It adds no script, no route, no policy and no reset. The visitors' demo ([future-plans.md](../future-plans.md) §6) stays open.

---

## 2. Scope

**In**

- `webapi --seed-rich` and `simulator --seed-rich` in any environment (§4.1)
- `RichSeed:Password`, the password of every person the platform side creates (R2)
- The checks before the first write, on both sides (R3, R19)
- The seed base: the demo seed, five people and the firm settings (§4.2)
- The SystemAdmin who starts the three runs (R10)
- Prices and rates: the opening price of the demo catalog, live series, the source `Seed`, and the price of a planned trade (§4.4)
- `deploy/compose.yml` and `deploy/.env.example`: the key `RICH_SEED_PASSWORD` for `webapi`
- Docs: the runbook step in [deployment.md](../deployment.md) §12, and the other changes of §11
- Tests: Application.UnitTests, Application.FunctionalTests, Simulator.Tests, and one whole run on a database shaped like production that only a full run of the suite includes (§10.1)

**Out**

- Logins for visitors, and anything that makes a shared login safe: a rule that refuses a change of password or email, a fix for the login lockout, a page that shows the credentials ([future-plans.md](../future-plans.md) §6)
- A reset or a delete of the seeded data, nightly or by hand. The only way back is the backup of R20
- Running the seed from `deploy.sh`, the deploy workflow or host start-up
- Any tenant other than `demo`. Tenant `demo2` and the smoke tenant are not read or written
- The Accounts and Transactions `TestSeed` gives the demo Customer in Development, and its other fixtures (R9)
- Prices for NZX and Tokyo from a real source ([known-issues/eodhd-nz-jp-coverage.md](../known-issues/eodhd-nz-jp-coverage.md))
- What the rich seed writes in the seed window: people, Accounts, history and work in progress stay as rich-demo-seed §4.3–§4.7 say, apart from the rules §11 lists
- A schema script, an HTTP route, a Back Office page or a new permission

---

## 3. Stories

1. As the operator, after a deploy, I back up the two databases, set one password in `.env`, run two commands, and the demo tenant of the showcase has a year of data.
2. As the owner, I sign in to the showcase as the demo TenantAdmin, the Demo Adviser or `rich-customer-01@localhost` with that password, and every list page has rows.
3. As the owner, the value chart of an account that holds Apple follows Apple's real prices, and has no step on a market holiday or on the day the seed ran.
4. As the operator, when something the seed needs is missing, the command says what, writes nothing and exits with code 1, so I fix it and run it again.
5. As a developer, the two AppHost resources work as before, with the Development password.

---

## 4. Rules

### 4.1 Running

| ID | Rule |
| --- | --- |
| R1 | **Any environment.** `webapi --seed-rich` and `simulator --seed-rich` run in every environment. The argument is the only switch. Nothing runs either command automatically: not host start-up, not the AppHost on start, not `deploy.sh`, not the deploy workflow (rich-demo-seed R3 stays). The order stays: the simulator side first, then the platform side (rich-demo-seed R5). |
| R2 | **Password.** Every person the platform side creates, in the seed base (R6) and in the rich seed (rich-demo-seed R9, R10), gets the password in `RichSeed:Password`. In Development an unset key means the Development password of `DevelopmentIdentitySeeder`. Outside Development the key must be set and must pass the Identity password rules, as a bootstrap password does ([identity-auth.md](identity-auth.md) §4.6). The value never reaches a log or an exception; a failed rule is named by its code. The password of a person who already exists is not changed. |
| R3 | **Checked before the first write.** The marker check of rich-demo-seed R4 comes first. A run that finds the marker is a top-up run: it makes none of the checks below, reads no password and writes prices and rates ([market-data-on-demand.md](market-data-on-demand.md) R1), and only the due diligence that rich-demo-seed R4 names for a database seeded before it: the records, the approval at the enhanced level, the own searches of the screening ([due-diligence-screening.md](due-diligence-screening.md) §9.1; landed 2026-12-15), the review reasons ([due-diligence-review.md](due-diligence-review.md) §9.1; landed 2026-12-15) the company and the trusts, whose Customers it creates with a password nobody knows when they are missing ([due-diligence-entities.md](due-diligence-entities.md) §9.1; landed 2026-12-15), the identity checks with the verifications that rest on them ([due-diligence-identity-checks.md](due-diligence-identity-checks.md) §9.1; landed 2026-12-16), the alerts and the suspicion record ([account-monitoring.md](account-monitoring.md) §9.1; landed 2026-12-16), and the two ends of a business relationship ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) §9.1; landed 2026-12-17). A run that does not find it, the full run, checks the list below. When a check fails it logs `Rich seed:` and what is missing, writes nothing and exits with code 1. It reports every failed check of one run, not only the first. |
| R4 | **Order on the platform side.** The checks of R3, then the demo seed (R5), the people and firm settings of the seed base (R6, R7), then the steps of the rich seed in their order. |

The checks of R3:

| # | Check | Why |
| --- | --- | --- |
| 1 | Outside Development, `RichSeed:Password` is set and passes the Identity password rules (R2) | Otherwise the people would get a password that is in the repository |
| 2 | An Active SystemAdmin exists (R10) | The valuation, interest and advisory fee runs are started as one |
| 3 | When tenant `demo` exists: it is enabled, it has a broker connection, and its close date is not set | A disabled tenant refuses every command; an order needs the connection; a closed period refuses the backdated entries |
| 4 | When tenant `demo` does not exist: `webapi` has a broker connection named `simulator` | The demo seed then gives it to the tenant it creates (demo-tenant-seed R4) |
| 5 | For each of NZD, AUD, EUR, GBP and JPY, a rate to USD and a rate from USD is stored, dated before the run day | The conversions of rich-demo-seed R16 and every valuation need them. On a new VPS they arrive with the first run of the FX jobs |
| 6 | When tenant `demo` exists: each of `AIA`, `FPH`, `MEL`, `VTI`, `AAPL` and `MSFT` that exists has the FIF treatment `NotForeign`, `ExemptAsxListed` or `Attributing` for the tax year of `D − 120` and for that of `D` ([rich-seed-fund-tax.md](rich-seed-fund-tax.md) R2; accepted and landed 2027-01-02) | The fund of the seed may hold them. With another treatment its income is not complete or waits, so no fund tax quarter is applied and the steps after the runs fail |

### 4.2 Seed base

The **seed base** is what the rich seed stands on. The platform side ensures it on every run that passes R3. Every row is written only where it is missing, and an existing row is never changed.

| ID | Rule |
| --- | --- |
| R5 | **The demo seed first.** The platform side runs the demo seed as `webapi --seed-demo` does, with its own rules and in its own transaction ([demo-tenant-seed.md](demo-tenant-seed.md)). On a database without tenant `demo` this creates it with reporting currency `USD`. The operator does not have to run `--seed-demo` first. |
| R6 | **People.** In tenant `demo`: TenantAdmin `tenant-admin@localhost` (`Tenant Admin`), TenantAdmin `tenant-admin-b@localhost` (`Tenant Admin B`), Adviser `adviser@localhost` (`Demo Adviser`), Customer `customer@localhost` (`Demo Customer`) of that Adviser, and ComplianceOfficer `compliance-officer@localhost` (`Compliance Officer`) ([compliance-role.md](compliance-role.md) R28; accepted 2026-12-17, landed 2026-12-17). Each is Active with a confirmed email and the password of R2, written with its identity row in one transaction, as `DevelopmentIdentitySeeder` writes a person. A person is missing when tenant `demo` has no person of that role and email. No seeded Tenant reserves compliance. |
| R7 | **Firm settings.** In tenant `demo`, as `TestSeed` writes them: an active client money account in USD and in NZD (`SIM-DEMO-USD`, `SIM-DEMO-NZD`, bank connection `simulator`) where the tenant has no active one of that currency; an active safekeeping account in USD and in NZD (`SIM-DEMO-CUSTODY-USD`, `SIM-DEMO-CUSTODY-NZD`, custodian connection `simulator`) by the same test; the advisory fee schedules in NZD and USD from 2026-01-01; the USD trade fee schedule from the day after its cut-off date; and the instruments `ACME.SIM` and `KIWI.SIM` with their tax attributes, those of [demo-catalog-tax-years.md](demo-catalog-tax-years.md) §5.1 (tax years 2026 and 2027), and their asset category, international equities for `ACME.SIM` and Australasian equities for `KIWI.SIM` ([portfolio-purpose.md](portfolio-purpose.md) R31; accepted and landed 2026-12-23), when `webapi` has a market data connection named `simulator`. The seed base runs only on a rich seed run that passes the marker check (R3), so on a database where the rich seed has already run the two instruments keep what they had, and a person adds the row of tax year 2026 in the Back Office when it is needed ([demo-catalog-tax-years.md](demo-catalog-tax-years.md) R10). The same holds for their asset category: on such a database a person states it in the Back Office. |
| R8 | **One definition.** The rows of R6 and R7 have one definition in Infrastructure, as the demo catalog has. On a Development start `DevelopmentIdentitySeeder` and `TestSeed` write them from it, with the Development password, so a Development database is the same as before this slice. |
| R9 | **Nothing else.** The seed base writes no Account, Transaction, Holding, portfolio, price or rate. `TestSeed`'s other rows stay Development only: tenant `demo2`, the demo Customer's five Accounts and their Transactions, the portfolio, the nominated bank account, the tax profile, the interest rate schedules, `NZD-CASH`, and the prices and rates of 2026-01-01 to 2026-03-31. Outside Development the demo Customer therefore has no Account. |

### 4.3 The SystemAdmin of the runs

| ID | Rule |
| --- | --- |
| R10 | The valuation run, the interest run and the advisory fee run of rich-demo-seed R30 are started as the Active SystemAdmin who was created first. In Development that is `system-admin@localhost`, as today. On the VPS it is the bootstrap SystemAdmin, and the three runs name that person as the one who started them. The seed creates no SystemAdmin. |

### 4.4 Prices and rates

These rules replace rich-demo-seed R22. A **series** is the stored prices of one instrument, or the stored rates of one directed currency pair.

| ID | Rule |
| --- | --- |
| R11 | **Opening price.** Each instrument of the demo catalog has an opening price, the value `TestSeed` writes for it on 2026-01-01 today (§5.1). The demo catalog is the one definition of it. The demo seed still writes no price (demo-tenant-seed R9). |
| R12 | **Live series.** A series is **live** when, before the seed writes, it has a stored row dated in the last seven days of the seed window (`D − 7` to `D − 1`). A job is feeding it. |
| R13 | **A live series is continued backwards only.** Let `first` be its earliest stored row in the seed window. The seed writes the days of the window before `first`, each as `first value × factor(day) ÷ factor(first day)`, with the factor of the generator's walk (rich-demo-seed R6). The series therefore meets its first real row without a step. The seed writes nothing after `first`: a day without a row, such as a market holiday, stays without one, and every read takes the latest earlier row as on any tenant (instrument-prices R6). |
| R14 | **Any other series is written in full.** Every day from the start of the seed window through the run day `D` without a row gets `opening value × factor(day)`: weekdays for a price, every day for a rate. The run day is included so that the latest row is the last weekday on or before `D` ([market-data-on-demand.md](market-data-on-demand.md) R8); every other date of the seed stays inside the seed window. The opening value is the stored row of 2026-01-01; for a demo catalog instrument without one it is the opening price of R11. A series with neither gets no row. The walk stays within 40 % of the opening value. |
| R15 | **Which series.** Prices: every active instrument of tenant `demo`. Rates: every directed pair that has a stored row. |
| R16 | **Source.** Every price and rate the rich seed writes carries the source `Seed`, in every environment. A page or a report that shows the source of a price then shows that the seed made it. A later run of a job that stores the same day replaces the row and its source, as it does for any row. |
| R17 | **The price of a planned trade.** A trade the seed plans on an External account (rich-demo-seed R16) is priced at the instrument's stored price on or before the day of the trade, read after the prices of R13 and R14 are written. A trade on a live series is then priced at the real price of its day. The instruments the plan chooses from are the active instruments of the demo catalog. |
| R18 | **Log.** The platform side logs how many series were live and how many it wrote in full, for prices and for rates. An operator who sees no live price series has run the seed before the price job stored its history. A top-up run logs its own line instead: the series it continued and the rows it wrote ([market-data-on-demand.md](market-data-on-demand.md) R7). |

### 4.5 The simulator side

| ID | Rule |
| --- | --- |
| R19 | Before its first write, after its marker check (rich-demo-seed R28), the simulator side checks that the simulator has the trust accounts `SIM-DEMO-USD` and `SIM-DEMO-NZD`, the safekeeping accounts `SIM-DEMO-CUSTODY-USD` and `SIM-DEMO-CUSTODY-NZD`, and the instruments `ACME.SIM` and `KIWI.SIM`. When one is missing it logs `Rich seed:` and its name, writes nothing and exits with code 1. A VPS whose `.env` gives the standing accounts other numbers cannot run the rich seed. With the fund of rich-demo-seed R43 it checks four more: the bank accounts `SIM-DEMO-FUND-NZD` and `SIM-DEMO-FUND-USD`, and the custodian accounts `SIM-DEMO-FUND-CUSTODY-NZD` and `SIM-DEMO-FUND-CUSTODY-USD` ([adviser-portal-managed-funds.md](../adviser-portal/adviser-portal-managed-funds.md) S2; accepted and landed 2026-12-27). |

### 4.6 Failure

| ID | Rule |
| --- | --- |
| R20 | **No way back but a backup.** The platform side still writes through many commands, each in its own transaction, so a run that fails after R3 can leave part of its data (rich-demo-seed R4), and nothing deletes it. Outside Development the operator backs up `MyWealthDbV2` and `MyWealthSimulatorDb` before the run and restores both when it fails ([deployment.md](../deployment.md) §12). The failure log says `restore the backup taken before the run, or recreate a local database`. The same restore is the only way to remove the rich seed later, and it also removes everything written since the backup. A top-up run writes its rows in one transaction, so it needs no backup ([market-data-on-demand.md](market-data-on-demand.md) R6). |

---

## 5. Domain

No new types.

### 5.1 Opening prices of the demo catalog

The values `TestSeed` writes on 2026-01-01 today. They are not market prices of any day. Outside Development they are used only for a series that is not live (R14), which on the VPS means the NZD and JPY rows.

| Symbol | Opening price | Symbol | Opening price | Symbol | Opening price |
| --- | --- | --- | --- | --- | --- |
| VTI | 250.00 USD | BHP | 45.00 AUD | SHEL | 28.00 GBP |
| AAPL | 180.00 USD | CBA | 130.00 AUD | HSBA | 7.00 GBP |
| MSFT | 400.00 USD | WOW | 35.00 AUD | ULVR | 45.00 GBP |
| AIA | 8.50 NZD | SAP | 180.00 EUR | 7203 | 3,000 JPY |
| FPH | 30.00 NZD | AIR | 150.00 EUR | 6758 | 13,000 JPY |
| MEL | 5.50 NZD | OR | 400.00 EUR | 9984 | 8,000 JPY |

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| — | none | `InstrumentPrices.Source` and `FxRates.Source` are free text of 50 characters, so `Seed` needs no change |

Script: **none**.

---

## 7. Application use cases

None new. The seed base is Infrastructure code, like the demo seed. The checks of R3 are part of the platform side of the rich seed.

---

## 8. API

None. No route, no policy.

### 8.1 Running it on the VPS

From `/opt/mywealth`, after a deploy that went green, with `COMPOSE_PROFILES=simulator` in `.env`:

1. Store the real prices and the rate history first. After the demo seed, run `docker compose run --rm worker --sync-market-data` and read its last line: `prices current for 12 of 18 symbols` is the whole of what EODHD covers ([market-data-on-demand.md](market-data-on-demand.md) R9–R11, R15). Without the command, wait for one scheduled run of the price job (12:00 UTC) and of the rate history job (11:30 UTC).
2. Back up `MyWealthDbV2` and `MyWealthSimulatorDb` (R20).
3. Set `RICH_SEED_PASSWORD` in `.env`. Keep it in the password manager.
4. Run the two commands:

```bash
docker compose run --rm simulator --seed-rich
docker compose run --rm webapi --seed-rich
```

5. Read the last log line of each: `Rich seed: simulator done for world …` and `Rich seed: done`.
6. Remove `RICH_SEED_PASSWORD` from `.env`.

`docker compose run` uses the service's image, environment and network, and does not touch the running container. `compose.yml` gives `webapi` the key as `RichSeed__Password: ${RICH_SEED_PASSWORD:-}`, so `.env` needs no value while the seed is not being run.

The orders, payments and pulls the seed starts reach their later statuses when `worker` next runs (rich-demo-seed R5). With the simulator profile off they wait.

On a later day, `docker compose run --rm webapi --seed-rich` is a top-up run: it continues the NZD and JPY prices through that day and touches no real series. It needs no `RICH_SEED_PASSWORD` and no backup ([market-data-on-demand.md](market-data-on-demand.md) §4.1).

Locally the two AppHost resources of rich-demo-seed §8.1 stay; starting `seed-rich` again is the top-up run.

---

## 9. Known limits

- **The emails are in this repository.** Only the password is secret. Anyone can lock a seeded person out for five minutes at a time with five wrong passwords ([known-issues/hosted-login-lockout.md](../known-issues/hosted-login-lockout.md)).
- **One password for every seeded person.** A person who signs in can change their own password; nothing changes it back.
- **The data ages.** The history ends on `D − 1`. The worker's daily runs carry the Custodial accounts on; the External accounts get no new entries.
- **NZD and JPY prices end on the last run.** No job feeds them. The full run writes them through `D`, and each top-up run continues them through its own run day ([market-data-on-demand.md](market-data-on-demand.md) R3). Between two runs those six instruments keep their last invented price and their value stays flat; four days after the last row an order for one is refused.
- **A year in production is not one seed number.** The plans are deterministic for a database in a given state (rich-demo-seed R6), and the stored real prices are part of that state. Two runs on two days, or on two servers, differ.
- **The seeded people's evidence of identity has no copy on the showcase.** Since the due diligence decision landed (2026-12-14), the rich seed gives its Customers due diligence records, each with an invented passport as fields and a verification ([due-diligence-decision.md](due-diligence-decision.md) §9.1). The showcase runs with the upload of copies off ([due-diligence-evidence.md](due-diligence-evidence.md) R18, §9.1), so it takes no copy; a host with the upload on gets one sample picture per document.
- **How long a run takes on the VPS is not measured.** A whole run takes minutes on a development machine; the VPS has 2 vCPUs and SQL Server Express. The twenty Customers and the runs of [rich-seed-fund-tax.md](rich-seed-fund-tax.md) (R4, R12) make it longer, by how much is not measured there.

---

## 10. Tests

| Where | What |
| --- | --- |
| `tests/Application.UnitTests/RichSeeding/` | R2: the password of each environment, and a value that fails a rule. R12–R14: which series are live, the backward walk of a live series ending on its first row, the full walk of the others, the opening value of a catalog instrument with no stored row. R17: the plan prices a trade from the prices it is given |
| `tests/Application.FunctionalTests/RichSeed/` | R3: each check, one at a time, on a database that fails it: code 1, the log names it, no row written. R5–R9: the seed base on an empty database, on a Development database (nothing written) and on a database where the operator added a client money account by hand (kept, none added) |
| `tests/Application.FunctionalTests/ShowcaseSeed/ShowcaseSeedWholeRunTests.cs` | The whole run of §10.1 |
| `tests/Simulator.Tests/Seeding/SimulatorRichSeedTests.cs` | R1: a run outside Development writes what a Development run writes. R19: a missing standing account or instrument, nothing written |
| [market-data-on-demand.md](market-data-on-demand.md) §10 | The top-up run, and the last row of a series written in full on the run day (R14) |
| Existing rich seed tests | Still pass. The whole run in Development is unchanged apart from the source `Seed` and the prices of the planned trades from 2026-01-01 to 2026-03-31 |

### 10.1 The whole run on a production-shaped database

One run at a small scale with `isDevelopment: false`, on a database shaped like production: a bootstrap SystemAdmin, the demo seed with no people and no firm settings (as [deployment.md](../deployment.md) §12 step 14 leaves it; the prices below need its instruments), real-shaped prices for the USD, AUD, EUR and GBP instruments with holiday gaps, and rates for the thirty pairs, both from the first weekday on or after the 15th day of the seed window, so that R13 has days to write on every run day. A database without tenant `demo` is the partition test of the seed base (R5). Then the checks of the `*Checks` classes of `RichSeed/`, and: every seeded person signs in with the password of R2 and none with the Development password; the runs name the bootstrap SystemAdmin (R10); no `Seed` price lies after a live series' first row (R13); every row the seed wrote has the source `Seed` (R16). The checks of the tax, the pricing error, the fund update and the limits of the seeded fund are among them ([rich-seed-fund-tax.md](rich-seed-fund-tax.md) §10; accepted and landed 2027-01-02). A second run writes nothing.

It is the only test of the path the VPS takes, and it takes minutes. It therefore runs **only when Application.FunctionalTests runs in full**: before the landing commit of a slice, before a push, and in CI. No partition includes it:

- It lives in its own folder and namespace, `ShowcaseSeed`, and its namespace, its class name and its test names do not contain `RichSeed`, so the partition filter `FullyQualifiedName~RichSeed` does not match it.
- `ShowcaseSeed` is no feature's partition. A change to the rich seed, to the seed base or to shared code does not add it to the partition tests, whatever a search of `tests/` for the changed types finds. `CLAUDE.md` says so.
- It is run by name only in the commit that adds it or changes the fixture itself.

What a partition run still proves, in seconds: the checks of R3 one at a time, the seed base on an empty database, and the unit tests of the password, the series and the plan. The whole run in Development stays in the `RichSeed` partition as today.

---

## 11. Changes to other docs

Made when this spec was accepted (2026-12-04), except [deployment.md](../deployment.md), which describes the VPS as it runs and changed with the code (landed 2026-12-04).

| Doc | Change |
| --- | --- |
| [rich-demo-seed.md](rich-demo-seed.md) | Intro, §1, §2: the seed runs in any environment; a pointer here for what differs outside Development. R1: the commands also run the checks. R2: removed. R4: the restore of R20. R10: the password of R2. R16: the price of a planned trade. R21: the advisory fee schedules of the seed base. R22: removed, replaced by R11–R18 here. R30: the SystemAdmin of R10. §10, §11: the tests and the lock "Development only". A History section |
| [demo-tenant-seed.md](demo-tenant-seed.md) | §2 Out, R5: the rich seed adds the people and the client money accounts, outside Development too. R13, §5.1: the catalog holds the opening price of each instrument, and the two simulated instruments come from the seed base |
| [tenants.md](tenants.md) | R17: the rich seed runs the demo seed, and is the only thing that writes people and ledger data to tenant `demo` outside Development |
| [deployment.md](../deployment.md) | Made with the code. §1 and §2 Out: no scheduled backup, the one before the rich seed; demo data for the owner exists, for visitors it stays deferred. §5: the `RichSeed__Password` key of `webapi`, and the standing accounts the simulator side checks. §6: the secret `RICH_SEED_PASSWORD` and where it lives. §7: a backup is taken before the rich seed. §12: an optional step 15 after the demo seed step, with the order of §8.1; the last step becomes 16. §13 item 7 |
| [future-plans.md](../future-plans.md) | §6: the rich seed runs on the showcase with a secret password; the shared logins, the guards and the reset stay open |
| [instrument-prices.md](instrument-prices.md), [fx-rates.md](fx-rates.md) | The `Source` column also holds `Seed`, for a row the rich seed wrote |
| [glossary.md](../glossary.md) | *Rich seed*: no longer Development only. *Demo tenant*: what it holds outside Development after the rich seed. *Demo catalog*: the opening prices. *Seed base* and *Live series*: new rows |
| [features/README.md](README.md) | The index row of this spec and of rich-demo-seed |
| `CLAUDE.md` (repository root) | The partition rules: `ShowcaseSeed/` runs only in a full run (§10.1) |

---

## 12. Suggested commits

Each is one behaviour: a red commit, then a green commit.

1. The opening prices in the demo catalog; `TestSeed` reads them from it (R11)
2. The seed base: people and firm settings from one definition, used by the Development seeders (R6–R9)
3. The password of the people the seed creates (R2)
4. The checks before the first write (R3), with the environment check gone (R1)
5. The demo seed and the seed base at the start of the platform side (R4, R5)
6. The SystemAdmin of the runs (R10)
7. Live series, the backward walk and the source `Seed` (R12–R16, R18)
8. The price of a planned trade from the stored prices (R17)
9. The simulator side in any environment, with its check (R1, R19)
10. The failure text (R20); `compose.yml` and `.env.example` (config, no test)
11. The whole run on a production-shaped database (§10.1), run by name for its red and its green; [deployment.md](../deployment.md); full suite

---

## 13. Locked in this spec

No new ADR.

| Item | Lock |
| --- | --- |
| Callers | The operator on the VPS and a developer locally, through `simulator --seed-rich` and `webapi --seed-rich` |
| Switch | The argument `--seed-rich` only. No environment check and no separate "enabled" key |
| Who can sign in | Whoever knows `RichSeed:Password`. One password for every seeded person, the TenantAdmins included |
| What it stands on | The seed base, ensured by the platform side itself; the operator runs no other seed first |
| Real prices | Kept. A series with a row in the last seven days of the seed window is live, and gets rows only before its first real row. A top-up run never writes after a row a job stored |
| Invented rows | Marked with the source `Seed`, in every environment |
| Simulator accounts | The account numbers and symbols named in R19. A simulator whose standing accounts have other numbers fails the check; the seed does not read them from the simulator's settings |
| Undo | A backup taken before the full run. A top-up run needs none |
| The production-shaped run | Only in a full run of Application.FunctionalTests (§10.1) |
| Scripts / policy | None |

Still open, not this slice ([future-plans.md](../future-plans.md) §6):

- Logins for visitors: a password that may be published, and what a shared login must not do. A second password for the TenantAdmins belongs there
- A reset of the demo tenant, nightly or by hand
- Where the demo credentials are shown

### Found while reading

- No price is stored for 2026-01-01 on the VPS for any real instrument: it is a market holiday, and the history floor is that day. The rich seed reads its opening price from that day (rich-demo-seed R22), so today it would find no instrument at all outside Development. R14 is the fix.
- The plan of the External accounts prices a trade from the opening price and the walk, not from the stored rows. In Development, from 2026-01-01 to 2026-03-31, a planned trade therefore differs from `TestSeed`'s stored price of that day by a few per cent. R17 removes the difference.
- The simulator side names its accounts in code (`SIM-DEMO-…`), while `compose.yml` lets `.env` rename the standing accounts. R19 turns a refused control write into a check before the first write.

### Found while building

- **The demo Customer moved.** `customer@localhost` was written by `TestSeed`, outside a transaction. It is now one of the people of the seed base, which `DevelopmentIdentitySeeder` writes for the demo firm, with its identity row in one transaction (R6, R8). A Development database has the same people; the demo Customer's `CreatedBy` is empty now, as for the other seeded people.
- **The two simulated instruments.** In Development `TestSeed` still writes `ACME.SIM` and `KIWI.SIM` for both firms with a price on 2026-01-01. The seed base writes them only when `webapi` has the market data connection `simulator` (R7) and writes no price for them (R9). Outside Development they then have a price only when the simulator market feeds them, and the rich seed continues that live series backwards; no plan of the rich seed trades them.
- **Reporting currency.** A Development start creates tenant `demo` with reporting currency `NZD`, the demo seed with `USD` (R5). The rich seed does not change an existing tenant, so the two stay as they were.
- **Real prices need the demo tenant first.** The price job prices the active instruments that exist, so on a database without tenant `demo` it stores none, and the seed, which runs the demo seed itself (R5), then finds no live price series and invents every price (R14, R18). For real prices the operator runs `webapi --seed-demo` and then stores the prices, with the market data sync command or by letting the price job run once, before step 2 of §8.1 ([market-data-on-demand.md](market-data-on-demand.md) R15). [deployment.md](../deployment.md) §12 step 15 says so.
- **The environment of the simulator side.** `simulator --seed-rich` still receives whether it runs in Development, as the platform side does, and no longer reads it (R1).

---

## 14. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/rich-seed-outside-development.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-07 | [demo-catalog-tax-years.md](demo-catalog-tax-years.md) | R7: the tax attributes of the two simulated instruments for tax years 2026 and 2027, and a database where the rich seed has already run |
| 2026-12-07 | [market-data-on-demand.md](market-data-on-demand.md) | §1, R3, R14, R18, R20, §8.1, §9, §10, §13, "Found while building": a run on a seeded database is a top-up run; a series written in full ends on the run day; the market data sync command before the full run |
| 2026-12-14 | [due-diligence-evidence.md](due-diligence-evidence.md) | §9: no seeded person has evidence of identity, and the showcase takes no copy. No rule changed |
| 2026-12-14 | [due-diligence-decision.md](due-diligence-decision.md) | §9: the rich seed's Customers have records with a passport and a verification, and copies only where the upload is on, with the code. No rule changed |
| 2026-12-15 | [due-diligence-screening.md](due-diligence-screening.md) | R3: a top-up run also writes the due diligence top-ups of rich-demo-seed R4, the own searches of the screening among them. Landed with the code |
| 2026-12-15 | [due-diligence-review.md](due-diligence-review.md) | R3: a top-up run also writes the review reasons of rich-demo-seed R34. Landed with the code |
| 2026-12-15 | [due-diligence-entities.md](due-diligence-entities.md) | R3: a top-up run also writes the company and the trusts of rich-demo-seed R35. Landed with the code |
| 2026-12-16 | [due-diligence-identity-checks.md](due-diligence-identity-checks.md) | R3: a top-up run also writes the identity checks of rich-demo-seed R4. Landed with the code |
| 2026-12-16 | [account-monitoring.md](account-monitoring.md) | R3: a top-up run also writes the alerts and the suspicion record of rich-demo-seed R4. Landed with the code |
| 2026-12-17 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | R3: a top-up run also states the two ends of a business relationship of rich-demo-seed R4. Landed with the code |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | R6: the fifth person, ComplianceOfficer `compliance-officer@localhost` (`Compliance Officer`), Active, with the password of R2; a run adds it where it is missing. Landed with the code |
| 2026-12-23 | [portfolio-purpose.md](portfolio-purpose.md) | R7: the asset category of the two simulated instruments, on a full run. Accepted, not landed |
| 2026-12-23 | [portfolio-purpose.md](portfolio-purpose.md) | The row above landed as written. No rule changed |
| 2026-12-24 | [advice-review.md](advice-review.md) | None of its rules: the review state of rich-demo-seed R41 is written on a full run only, and a top-up run writes none of it. Landed with the code |
| 2026-12-27 | [adviser-portal-managed-funds.md](../adviser-portal/adviser-portal-managed-funds.md) | R19: the four standing accounts of the fund of the seed. Accepted, landed 2026-12-27 |
| 2027-01-02 | [rich-seed-fund-tax.md](rich-seed-fund-tax.md) | R3: check 6, the FIF treatments of the six instruments that the fund of the seed may hold. §9: a run is longer. §10.1: the checks of the tax and the limits of the fund. Accepted and landed 2027-01-02 |
| 2027-01-02 | — | §10.1: the real prices and rates of the whole run start at a day that moves with the seed window, not at 2026-01-02, before which the window has no day any more. No rule changed |
