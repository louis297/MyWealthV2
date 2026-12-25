---
title: Market data on demand
status: accepted
language: en
owner: ""
created: 2026-12-07
last_updated: 2026-12-26
related:
  - ../known-issues/resolved/development-seed-gaps.md
  - ../known-issues/eodhd-nz-jp-coverage.md
  - ../glossary.md
  - ../deployment.md
  - rich-demo-seed.md
  - rich-seed-outside-development.md
  - demo-tenant-seed.md
  - instrument-prices.md
  - fx-rates.md
  - market-data-history.md
  - closed-day-market-data.md
  - valuation-run.md
  - orders.md
  - fund-units.md
---

# Market data on demand

Two commands that a person starts bring the stored prices and rates up to date without a wait. A second run of `webapi --seed-rich` tops up the series the rich seed invented. A new command, `worker --sync-market-data`, runs the three sync jobs at once and exits. It is the fix of gaps 3 and 4 of [known-issues/resolved/development-seed-gaps.md](../known-issues/resolved/development-seed-gaps.md). It adds no script, no route, no policy and no page.

**Status is `accepted` (2026-12-07), landed 2026-12-07.** The direction of gap 3 was decided on 2026-12-06 (the known issue, "Planned fix"). Gap 4 was raised on 2026-12-07 with one question: can a new database be filled with invented prices and rates, and at what cost. §1.1 answers it; the decision of 2026-12-07 is to leave invented data aside and store the real data at once. The twelve points of §11 were confirmed on 2026-12-07, every one as recommended, and are written into the rules. The changes to the docs listed in §12 were made when it was accepted; those that change with the code were made when it landed.

---

## 1. Summary

Two things are stale or missing today, for two reasons.

**Invented series stop.** A series nobody feeds has only the rows a seed wrote. In Development with a placeholder `eodhd-api-key` that is every real instrument; on the VPS it is the NZD and JPY instruments. The rich seed writes these series up to the day before its run, once. An order needs a price at most 4 days old (orders R10), so a few days later every order and rebalance of such an instrument is refused.

**Real series arrive late.** After a new database, the price job runs at 12:00 UTC and the rate history job at 11:30 UTC, and not before. Until then the demo catalog has no price, and the rich seed cannot be run with real prices ([rich-seed-outside-development.md](rich-seed-outside-development.md) §8.1 step 1).

| | Today | After this slice |
| --- | --- | --- |
| `webapi --seed-rich` on a seeded database | Logs `Rich seed: already seeded`, writes nothing | The **top-up run**: continues every *seed-fed series* through the run day, and nothing else |
| Last row of an invented series | The last weekday before the run day | The last weekday on or before the run day |
| A series a job feeds | Not touched by a second run | Still not touched: the top-up never writes after a real row |
| Real prices and rate history on a new database | With the next scheduled run, up to 24 hours later | At once, with `worker --sync-market-data` |
| Invented rows for a series a job will feed | Written when the rich seed runs before the jobs | The same; the runbook puts the sync command first, so it does not happen |

### 1.1 Invented prices on a new database: what they cost

A new database could be given invented prices and rates at once. Nothing new is needed for it: a full run of the rich seed on a database where no job has stored a price already invents every series from the opening prices of the demo catalog ([rich-seed-outside-development.md](rich-seed-outside-development.md) R14, "Found while building"). This slice does not build more of it (decided on 2026-12-07), because of what it costs on a database that a job will feed later:

| Cost | Why |
| --- | --- |
| The invented history is permanent | A row dated two or more days back is final and is never updated (market-data-history R4). When the price job runs, it replaces the rows of today and yesterday and leaves the year of invented rows as it is. The real history of those days is never stored |
| A step where the two meet | The invented walk starts from the opening price (`VTI` 250.00 USD) and stays within 40 % of it. The first real row is whatever the market says. Every chart and every return has a jump on that day |
| Everything worked out from the invented rows stays | The rich seed prices its trades from the stored rows, stores a year of valuations and runs the advisory fee on them. A stored valuation is never changed (valuation-run R10) |
| The showcase loses its real prices | "The value chart of an account that holds Apple follows Apple's real prices" (rich-seed-outside-development story 3) is no longer true |
| The only way back is another new database | Nothing deletes a final row |

Making an invented row replaceable would need an exception to the final rule, and would still leave the stored valuations and the late rows of closed days ([closed-day-market-data.md](closed-day-market-data.md) R4). It is not built either.

The real data costs EODHD calls instead: one run of the price job asks once per symbol, 18 calls for the demo catalog, and the free plan gives 20 a day (§9.1).

### 1.2 How long a top-up lasts

A price row is written for weekdays only. An order is accepted while the latest price is at most 4 days old.

| Run day `D` | Last row today | Orders accepted through, today | Last row after this slice | Orders accepted through |
| --- | --- | --- | --- | --- |
| Monday | Friday (`D − 3`) | Tuesday | Monday (`D`) | Friday |
| Tuesday to Friday | `D − 1` | `D + 3` | `D` | `D + 4` |
| Saturday | Friday (`D − 1`) | Tuesday | Friday | Tuesday |
| Sunday | Friday (`D − 2`) | Tuesday | Friday | Tuesday |

---

## 2. Scope

**In**

- The top-up run of `webapi --seed-rich` on a database that has the marker (§4.1)
- A row for the run day in the full run and in the top-up run (R8)
- `worker --sync-market-data` in any environment (§4.2)
- An AppHost resource `sync-market-data` with explicit start (R14)
- Docs: the runbook order in [deployment.md](../deployment.md) §12, and the other changes of §12 here
- Tests: Application.UnitTests, Application.FunctionalTests, Infrastructure.IntegrationTests

**Out**

- Invented prices or rates for a series a job feeds, on a new database or later (§1.1)
- Any change to the final rule (market-data-history R4–R6), to the schedules or to the skip rules of the three jobs
- Relaxing the 4-day rule of an order (orders R10). Decided on 2026-12-06
- A job that tops up by itself, and a top-up at host start-up. A person starts both commands
- A route or a Back Office button that starts a sync
- Tenant `demo2` and every other tenant: the top-up reads and writes the series of tenant `demo` only (rich-seed-outside-development R15)
- A top-up on a database where the rich seed has not run. The first run there is the full run
- Prices for NZX and Tokyo from a real source ([known-issues/eodhd-nz-jp-coverage.md](../known-issues/eodhd-nz-jp-coverage.md)), and leaving those six symbols out of the EODHD calls
- `simulator --seed-rich`: unchanged
- A schema script, a permission or a problem code

---

## 3. Stories

1. As a developer without an EODHD key, I start `seed-rich` again a week after the first run, and a rebalance of "Demo Growth" is accepted again.
2. As a developer, I start it twice on the same day by mistake and the second run writes nothing.
3. As the operator, after a new database on the VPS, I run the demo seed and then one command, and the demo catalog has its real prices and the thirty pairs their rate history, so I can run the rich seed in the same sitting.
4. As the operator, I run `webapi --seed-rich` again on the showcase without a password and without a backup, and the NZD and JPY instruments have a recent price; no Apple price is touched.
5. As the operator, when EODHD refuses because the day's calls are spent, the command says which symbols have no current price and exits with code 1.

---

## 4. Rules

### 4.1 The top-up run

A **series** is the stored prices of one instrument, or the stored rates of one directed currency pair (rich-seed-outside-development §4.4). The **full run** is the run of `webapi --seed-rich` on a database without the marker: everything [rich-demo-seed.md](rich-demo-seed.md) describes.

| ID | Rule |
| --- | --- |
| R1 | **A run on a seeded database tops up.** When `webapi --seed-rich` finds its marker (rich-demo-seed R4), it runs the top-up of R2–R6, logs the line of R7 and exits with code 0. Nothing else of the seed runs: none of the checks of rich-seed-outside-development R3, no seed base, and no person, Account, Transaction, schedule, period close or run is written. It reads no `RichSeed:Password`, so the operator does not set it again. `simulator --seed-rich` is unchanged: on a seeded world it writes nothing. |
| R2 | **Seed-fed series.** The top-up looks at the series of rich-seed-outside-development R15: the prices of every active instrument of tenant `demo`, and the rates of every directed pair that has a stored row. A series is **seed-fed** when its latest stored row has the source `Seed`. The series of the unit Instrument of a managed fund is never looked at: the top-up writes no price of a unit ([fund-units.md](fund-units.md) R7; accepted 2026-12-25, landed 2026-12-26). |
| R3 | **What it writes.** For a seed-fed series, let `last` be the day of its latest stored row. Every day after `last` through the run day `D` (rich-demo-seed R7) gets `value(last) × factor(day) ÷ factor(last)`: weekdays for a price, every day for a rate, with the factor of the generator's walk and the rounding of the full run (2 decimals for a price, 8 for a rate). The factor of a day depends on the seed number, the series and the day only, not on the run day, so the top-up continues the walk of the full run without a step. |
| R4 | **A series a job feeds is never topped up.** A series whose latest row has any other source (`EODHD`, `Frankfurter`, `Simulator`) gets no row, however old that row is. A series with no row gets none. The way to bring such a series up to date is its job, or the command of §4.2. So no invented row is ever written after a real one. |
| R5 | **Rows.** Each row has the source `Seed` (rich-seed-outside-development R16) and `FetchedAt` = the time of the run. No stored row is updated or deleted. A row dated in a day the Tenant has closed is therefore a late row for that day, and the closed day reads what it was closed with ([closed-day-market-data.md](closed-day-market-data.md) R4, R5). |
| R6 | **All or nothing.** The rows of one top-up are written in one transaction. A failure writes nothing, logs `Rich seed: top-up failed` and exits with code 1. A top-up needs no backup: rich-seed-outside-development R20 stays the rule of the full run. |
| R7 | **Log.** `Rich seed: already seeded. Top-up: {a} price series, {b} rows; {c} rate series, {d} rows`, with the series that got at least one row. A second top-up on the same day logs four zeros. |
| R8 | **The run day gets a row, in the full run too.** A series the full run writes from its opening value (rich-seed-outside-development R14) gets every day from the start of the seed window through the run day `D`, not only through `D − 1`. The seed window (rich-demo-seed R7) and every other date of the full run stay as they are, and a live series is still continued backwards only (its R13). After either run, the latest row of a series the seed writes is the last weekday on or before `D` for a price, and `D` for a rate. |

### 4.2 The market data sync command

| ID | Rule |
| --- | --- |
| R9 | **Command.** `worker` runs the market data sync only when its first argument is exactly `--sync-market-data`. It builds its host services, runs its schema applicator as start-up does, runs the sync of R10, logs the result of R11 and exits. It does not listen on a port, starts no Hangfire server and registers or changes no recurring job. It runs in every environment. |
| R10 | **What it runs.** The code of three scheduled jobs, once each, in this order: `fx-rate-sync`, `fx-rate-history-sync`, `instrument-price-sync`. Each runs by its own rules and with the configuration of `worker`: its skip rule (fx-rates R16, instrument-prices R14), its range (market-data-history R3, R8, R13), the spacing between EODHD requests, and the instruments a market data connection serves left out (instrument-prices R14). The command is bound by the final rule as a job is (market-data-history R4–R6). A part that fails does not stop the next. It does not run `market-data-sync:{connection}`: the running `worker` feeds a served instrument every few minutes. The unit Instruments of managed funds are left out too: the command fetches no price of a unit ([fund-units.md](fund-units.md) R7; accepted 2026-12-25, landed 2026-12-26). |
| R11 | **Result.** After the three parts the command logs one line: `Market data sync: rates current for {n} of {m} directed pairs; prices current for {p} of {q} symbols; no current price: {symbols}`. A pair or a symbol is **current** when it has a stored row dated `D − 7` to `D` with a source other than `Seed`, where `D` is today in UTC. The pairs are the directed pairs of the active currencies; the symbols are the symbol groups the price job asks for (instrument-prices R15). The exit code is 1 when a rate part failed as its job would be reported failed, when `q` is above 0 and `p` is 0, or on any failure outside the three parts. Otherwise it is 0, also when some symbols have no current price: EODHD does not cover the NZD and JPY symbols of the demo catalog. |
| R12 | **Calls.** The price part asks EODHD once per symbol group, as a scheduled run does: 18 calls for the demo catalog. The command keeps no count of the day's calls. When EODHD refuses, the part stores nothing more, as a scheduled run does on a transport failure (instrument-prices §11), and the line of R11 shows it. |
| R13 | **Nothing runs it automatically.** Not host start-up, not the AppHost on start, not `deploy.sh`, not the deploy workflow, not a seed. |
| R14 | **AppHost.** A resource `sync-market-data`: the `worker` project with the argument `--sync-market-data`, the references, connection strings and parameters of the running `worker`, and explicit start, like the two rich seed resources (rich-demo-seed §8.1). |

### 4.3 The order on a new database

| ID | Rule |
| --- | --- |
| R15 | **Real prices first.** On a database that jobs will feed, the order is: the demo seed, so the instruments exist; the market data sync command; then, if wanted, the full run of the rich seed. The price job prices only the instruments that exist, so the command before the demo seed stores rates and no price. The rich seed does not check the order: it still logs how many series were live (rich-seed-outside-development R18), and a run that logs no live price series was started before the prices were stored. |

---

## 5. Domain

No new types.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| — | none | The top-up inserts rows of `InstrumentPrices` and `FxRates` under the existing unique keys |

Script: **none**.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Seed step | The top-up, in Infrastructure with the rich seed's price step | The four counts of R7 | R2–R6 |
| Use case | `SyncMarketDataNow`, in Application beside the three jobs it calls | The counts and the symbols of R11, and whether a rate part failed | R10–R12 |

The entry point of `worker` reads the argument and maps the result to the exit code, as `webapi` does for the seeds.

---

## 8. API

None. No route, no policy.

### 8.1 Running it

Development, from the Aspire dashboard or a shell with the AppHost running:

```bash
aspire resource seed-rich start          # again: the top-up run
aspire resource sync-market-data start   # real prices and rates now; needs a real eodhd-api-key for the prices
```

The VPS, from `/opt/mywealth`, after a new database and a deploy that went green:

```bash
docker compose run --rm webapi --seed-demo
docker compose run --rm worker --sync-market-data
```

Read the last log line: `prices current for 12 of 18 symbols` is the whole of what EODHD covers. Then the rich seed as [rich-seed-outside-development.md](rich-seed-outside-development.md) §8.1 says, without the wait of its step 1.

Later, on any day, the top-up of the showcase needs no password and no backup:

```bash
docker compose run --rm webapi --seed-rich
```

---

## 9. UI

None in this slice.

### 9.1 Known limits

- **A top-up lasts four days after its last row** (§1.2). A developer who tests orders over a longer time starts `seed-rich` again.
- **A stored day stays as it was stored.** The daily valuation run stores a day two days after it. A day whose latest price is more than four days old is stored incomplete, with the line `StalePrice`, and a later top-up does not change it (valuation-run R10); the advisory fee accrues on the day as stored. A top-up at least every four days keeps the stored days complete.
- **A series whose job has stopped is not topped up** (R4). A Development database that once had a real EODHD key keeps its real rows as the latest ones. Its prices come back with the key, or with a new database.
- **Tenant `demo2` is not topped up.** Its real instruments keep the prices `TestSeed` wrote.
- **One price run a day on the free plan of EODHD.** A run spends 18 of the 20 calls of a day. On a day the command has run, the scheduled run at 12:00 UTC is refused after two symbols, and the other way round: a command started after that day's scheduled run stores almost nothing until EODHD starts its next day. What is lost is small: the scheduled run of that day would only have added the bars of markets that closed since the command ran.
- **The command takes no lock against the scheduled jobs.** When both write the same day's row at the same moment, one fails on the unique key and stores nothing for that symbol group or base. Do not start the command at the full hour or between 11:30 and 12:15 UTC.
- **EODHD still serves at most the past 360 days** (market-data-history R3). The command changes nothing there.
- **A top-up with another seed number** (`RichSeed:Seed`) continues from the latest row without a step, but on another walk than the full run used.

---

## 10. Tests

| Project | Assert |
| --- | --- |
| `tests/Application.UnitTests/RichSeeding/` | R2–R4: a series whose latest row is `Seed` is continued through the run day, weekdays only for a price; the first new row follows the latest one by the walk's ratio; a series whose latest row has another source, and one with no row, get nothing; a run day equal to the latest row writes nothing. R8: a series written in full ends on the run day |
| `tests/Application.UnitTests/Hosting/` | R9: `worker` takes the command only from its first argument, exactly |
| `tests/Application.FunctionalTests/RichSeed/` | R1, R5–R7: after a full run and with the clock moved on by ten days, a second run writes price and rate rows through the new run day with the source `Seed` and the time of the run, changes no other table, and logs the counts; a third run on the same day writes nothing. An order for `VTI` that is refused before the top-up is accepted after it. A series with a later row of another source is untouched. A row the top-up dates in a closed day does not change the read of that day |
| `tests/Infrastructure.IntegrationTests/MarketData/` | R10–R12 with fake sources: the three parts in their order; a failed rate base does not stop the price part and gives exit code 1; no symbol current gives exit code 1; some symbols rejected gives exit code 0 and names them; a final row is left as it is |
| Existing rich seed tests | Still pass, with the last row of a series written in full on the run day (R8). `ShowcaseSeed/` is run by name only if its checks of the last row change |

No cross-tenant test: the slice adds no route and reads no id from a caller.

---

## 11. Locked in this spec

No new ADR.

| Item | Lock |
| --- | --- |
| Top-up | A run of `webapi --seed-rich` on a seeded database. Prices and rates only |
| Which series | Seed-fed: the latest stored row has the source `Seed`. Tenant `demo` |
| Real series | Never written by a top-up |
| Run day | Gets a row, in the full run and in the top-up |
| Real data on demand | `worker --sync-market-data`: the three jobs' code, once, in the order rates, rate history, prices |
| Invented data for a fed series | Not built (§1.1) |
| Started by | A person. Neither command runs by itself |
| Scripts / policy / routes | None |

### Points confirmed

Decided on 2026-12-06 and not open: running the rich seed again brings the invented prices up to date, and the 4-day rule of an order is not relaxed.

Each point states the recommendation, written into the rules above, and the alternative. All twelve were confirmed as recommended on 2026-12-07.

1. **Real data on a new database, not invented data** (§1.1, R9–R12). Recommended: the wait is removed by running the jobs' own code at once, and every stored row stays real. Alternative: invented rows at the reset. It costs what §1.1 lists, and the largest cost cannot be undone: the invented year is final, so the real history never arrives.
2. **The second run of `webapi --seed-rich` is the top-up** (R1). Recommended: it is the decision as worded, and the AppHost resource and the VPS command exist already. Alternative A: a command of its own, `webapi --seed-prices`, which could also serve a database where the rich seed has not run. Alternative B: a daily job that continues the seed-fed series, so that no stored day is ever incomplete; it puts a job that invents prices into `worker` in every environment.
3. **Seed-fed is read from the source of the latest row** (R2, R4). Recommended: it answers the second point of the known issue without touching the live rule of the full run, and it cannot write an invented row after a real one. Alternative: change the live rule to ignore `Seed` rows, and let a second run write every series that is not live. A real series whose job stopped for a week would then get invented rows, which become final.
4. **The run day gets a row, in both runs** (R8). Recommended: on a Monday the last row is otherwise Friday, and orders are refused from Wednesday (§1.2). Alternative: `D − 1` as today, and a top-up every two days at the start of a week.
5. **The top-up continues from the latest row by the walk's ratio** (R3). Recommended: it needs no opening value and cannot make a step. Alternative: `opening value × factor(day)` as the full run writes; the same value up to rounding.
6. **`FetchedAt` is the time of the run** (R5). Recommended: a closed day must read what it was closed with. Alternative: a time on the row's own day, as the full run writes; a row dated in a closed day would then be read by it.
7. **Rates as well as prices** (R2). Recommended: one rule for both, and a database whose rates were invented by the full run needs them as much. In Development the rate job needs no key, so its pairs are usually not seed-fed and get nothing. Alternative: prices only.
8. **Tenant `demo` only.** Recommended: the lock of rich-demo-seed stays. Alternative: in Development the top-up also continues the series of `demo2`, whose real instruments are otherwise stale for ever.
9. **A one-shot command of `worker` that runs the jobs' code itself** (R9, R10). Recommended: it gives the operator a result line and an exit code, like the seeds, and needs no running `worker`. Alternative A: the command only triggers the recurring jobs in Hangfire and the running `worker` executes them; the result is then in the `worker` log. Alternative B: `worker` starts the jobs by itself at start-up when the tables are empty; it spends the EODHD calls of the day without anyone asking, and before the demo seed there is no instrument to price. Alternative C: a "Run now" button in the Back Office, which needs a route, a permission and a page.
10. **The exit code** (R11). Recommended: 1 when a rate part failed or no symbol at all is current, because some symbols are never current. Alternative: 1 whenever a symbol has no current price, which is every run on the VPS.
11. **An AppHost resource for the command** (R14). Recommended: without it the command cannot be started locally with the key the AppHost holds. Alternative: the VPS only.
12. **Rates before prices** (R10). Recommended: the rate parts spend no limited call, and the rich seed's check 5 needs the rates. Alternative: prices first.

Still open, not this slice:

- Leaving the six NZD and JPY symbols out of the EODHD calls, which would bring a run from 18 calls to 12
- A top-up, or real prices, for tenant `demo2`
- A way to keep the stored days of an invented series complete without a person (point 2, alternative B)
- When EODHD starts its day. The limit of §9.1 assumes 00:00 UTC; to check with the real key

### Found while writing

- **Invented prices on a new database exist already.** A full run of the rich seed before the price job has run invents every series (rich-seed-outside-development, "Found while building"). The question of gap 4 is therefore not whether it can be done, but whether it should be made easier. §1.1.
- **"Four days after the run" is two days on a Monday.** The known issue says the prices are stale four days after the run. The seed writes weekdays through `D − 1`, so a run on a Monday ends on Friday, and orders are refused from Wednesday. R8.
- **The rows of the full run can hide a stale series from a second run.** The live rule of rich-seed-outside-development R12 counts any stored row of the last seven days, the seed's own included. The known issue names this as a point to settle. A top-up does not use the live rule at all (R2), so R12 stays as it is.
- **Six of the eighteen calls of a price run return nothing.** The price job asks EODHD for the NZD and JPY symbols on every run ([known-issues/eodhd-nz-jp-coverage.md](../known-issues/eodhd-nz-jp-coverage.md)). With 20 calls a day, that is why two runs do not fit in one day.
- **`TestSeed` writes its prices with the source `EODHD` and its rates with `Frankfurter`.** A source other than `Seed` is therefore not always real in Development. It does not change R2: those rows end on 2026-03-31, and the full run writes `Seed` rows after them.
- **The rate jobs are not the wait.** `fx-rate-sync` runs every hour and needs no key, so the latest rates arrive within the hour on any new database. Only the rate history (11:30 UTC) and the prices (12:00 UTC) wait.

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-07), except [deployment.md](../deployment.md), the "fixed" marks of the known issue and the "landed" marks, which changed with the code (landed 2026-12-07). With gaps 3 and 4 fixed, every gap of the known issue is fixed, so its status is `resolved`.

| Doc | Change |
| --- | --- |
| [rich-demo-seed.md](rich-demo-seed.md) | Intro, §2: "idempotent" becomes "the full run once; a later run tops up the prices and rates". Story 5. R4: a run that finds the marker runs the top-up (R1 here). §8.1: starting `seed-rich` again. §10, §11. History row |
| [rich-seed-outside-development.md](rich-seed-outside-development.md) | §1: a series nobody feeds is continued by a later run. R3: the marker check ends in the top-up, which makes no check. R14: through the run day (R8 here). R18: the log of the top-up. R20: a top-up needs no backup. §8.1 step 1: the market data sync command in place of the wait. §9: the NZD and JPY prices end on the last top-up. §13: the lock rows "Real prices" and "Undo". "Found while building": the order of R15 here. A History section |
| [instrument-prices.md](instrument-prices.md) | R2: the command also runs the job's code, by the same rules. §11: the calls of a day. History row |
| [fx-rates.md](fx-rates.md) | R2, R5a: the same for the two rate jobs. History row |
| [market-data-history.md](market-data-history.md) | R6: the command is bound by R4 and R5; a top-up of the rich seed inserts and never updates. History row |
| [demo-tenant-seed.md](demo-tenant-seed.md) | §9: prices and the rate history arrive with the next scheduled runs or with the command. History row |
| [glossary.md](../glossary.md) | *Top-up run*, *Seed-fed series*, *Market data sync command*: accepted. *Rich seed*: "Runs once per database" becomes "its full run once per database; a later run is a top-up run". *Live series*: contrast with *Seed-fed series* |
| [features/README.md](README.md) | The row of this spec: accepted |
| [README.md](../README.md) | "Current work" names this spec while it is accepted and not landed |
| [known-issues/resolved/development-seed-gaps.md](../known-issues/resolved/development-seed-gaps.md), [known-issues/README.md](../known-issues/README.md) | At acceptance: the spec is named as accepted and not built. With the code: gaps 3 and 4 marked fixed with the date; the workaround of gap 3 becomes "start `seed-rich` again" |
| [deployment.md](../deployment.md) | With the code. §5: the command. §12 step 14: the command after the demo seed. Step 15: no wait; the top-up later, without password or backup |

No change to [domain-model.md](../domain-model.md), [database-design.md](../database-design.md), [api-design.md](../api-design.md), [orders.md](orders.md), the roadmaps, the portal specs or `CLAUDE.md`.

---

## 13. Suggested commits

Each is one behaviour: a red commit, then a green commit. The tree compiles after every commit.

1. The run day gets a row in the full run (R8)
2. The plan of a top-up: seed-fed series and the forward walk (R2–R4)
3. The top-up run on a seeded database: rows, one transaction, the log (R1, R5–R7)
4. `SyncMarketDataNow`: the three parts, the result and the exit code (R10–R12)
5. The `worker` argument (R9, R13); the AppHost resource (R14; wiring, no test)
6. The landing commit, after the full suite: this spec marked landed with "Found while building", the known issue, the indexes and [deployment.md](../deployment.md)

### Found while building

- **The top-up test does not move the clock.** The services of the rich seed read the platform clock in their own scopes, so a whole full run under a clock ten days back is not possible in the functional tests. `RichSeedTopUpTests` builds what such a run leaves for the prices and rates instead: the market step of the rich seed with the seed window of ten days ago, and the marker. `RichSeedWholeRunTests` checks the run day of R8 on a real full run, and that a second run on the same day writes no price or rate.
- **Story 1 is tested as a rebalance.** The demo Custodial account of the Development seed is assigned to "Demo Growth", so an order placed by hand is refused there ("This account is assigned to a portfolio"). A rebalance takes the same price check (orders R10), and is refused with `stale_price` before the top-up and proposed after it.
- **The symbol groups are one list.** The command counts the symbol groups of R11 with the grouping of the price job (`InstrumentPriceSyncJob.SymbolGroups`), so the two cannot differ. A group is current when every instrument of it has a current row: the price job writes one group's rows together.
- **`fx-rate-sync` never fails as a job.** It logs its own failures and returns, so Hangfire never reports it failed. Of the rate parts, only a failed base of `fx-rate-history-sync` gives exit code 1. A part that throws for any other reason is logged and also counts as failed.
- **The empty list.** When every symbol is current, the line of R11 ends with `no current price: none`.
- **The log of the full run** names the run day as the end of the prices and rates it wrote (`prices and rates done, {From} to {D}`), since R8 writes that day.
- **One set of settings in the AppHost.** The resource `sync-market-data` and the running `worker` take their database, connections, `Eodhd__ApiKey` and history floor date from one place in `src/AppHost/Program.cs`, so the command always runs with the configuration of the running `worker` (R10, R14).

---

## 14. History

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-25 | [fund-units.md](fund-units.md) | R2, R10: the top-up of the rich seed and the market data sync command leave out every unit Instrument of a managed fund. Accepted, landed 2026-12-26 |
