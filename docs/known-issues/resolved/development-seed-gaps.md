---
title: "Known issue — gaps in the Development seed"
status: resolved
language: en
created: 2026-12-06
updated: 2026-12-07
related:
  - ../../features/in-kind-transfers.md
  - ../../features/valuation-run.md
  - ../../features/instrument-tax-attributes.md
  - ../../features/demo-catalog-tax-years.md
  - ../../features/demo-tenant-seed.md
  - ../../features/rich-demo-seed.md
  - ../../features/rich-seed-outside-development.md
  - ../../features/market-data-on-demand.md
---

# Known issue: gaps in the Development seed

**Status: resolved.** Gaps 1 to 3 were found in manual testing on 2026-12-06; gap 4 was added on 2026-12-07. All four were fixed on 2026-12-07, gaps 3 and 4 by one spec, [market-data-on-demand](../../features/market-data-on-demand.md). Gaps 1 to 3 affected Development and demo data only. Gap 4 was also seen on the VPS, on a new database. No production rule was wrong.

## 1. The simulator custodian starts with 40 VTI, the books with 30

**Fixed on 2026-12-07.** The AppHost gives VTI 30 and AAPL 20. It reads them from `SeededCustodialHoldings` (`src/Shared/SeededCustodialHoldings.cs`), and `TestSeedAccountsTests.Seed_DemoCustodialNetQuantitiesEqualTheSeededCustodianPositions` checks that they equal the net quantities of the Transactions `TestSeed` writes on the demo Custodial account, so the two cannot drift again. In-kind transfers §9.1 (notes from landing) says VTI 30. A Development simulator database made before the fix keeps its VTI 40 position: the simulator books standing positions only when it opens the account, on a new world or after a reset (in-kind transfers R61). Use the workaround below on it once, or reset the simulator.

### Problem

In-kind transfers §9.1 says the AppHost gives each simulator safekeeping account the holdings that `TestSeed` gives the firm's Custodial accounts, so the first reconciliation in Development agrees.

Valuation run (landed 2026-11-26) added a `Sell` of 10 `VTI` to the demo Custodial account of both firms. The books now hold VTI 30 and AAPL 20. The AppHost still gives `SIM-DEMO-CUSTODY-USD` and `SIM-DEMO2-CUSTODY-USD` the positions VTI 40 and AAPL 20 (`src/AppHost/Program.cs`, `seededUsdPositions`).

### Symptoms

| Symptom | Cause |
| --- | --- |
| On a new Development database, the first USD custody reconciliation of `demo` and of `demo2` is not Agreed: VTI differs by 10 | The custodian reports 40, the books hold 30 |

### Workaround

Before the first reconciliation, post a movement on the simulator for each firm: `POST /control/custodian/movements` with `{ "accountNumber": "SIM-DEMO-CUSTODY-USD", "direction": "Out", "symbol": "VTI", "quantity": 10, "omitFromFeed": true }`, and the same for `SIM-DEMO2-CUSTODY-USD`.

### Fix (built 2026-12-07)

Change the code, not the spec: the AppHost gives VTI 30. The rule of in-kind transfers §9.1 stays, because a Development start that already shows a reconciliation difference hides real ones. Only the Development AppHost reads these values; the test hosts configure their own custodian accounts. Consider one definition of the seeded Custodial holdings that both `TestSeed` and the AppHost read, with a test that it equals the net quantities of the seeded Transactions, so the two cannot drift again.

## 2. The demo catalog is classified for tax year 2027 only

**Fixed on 2026-12-07** by [demo-catalog-tax-years](../../features/demo-catalog-tax-years.md). The seeds write a row for tax year 2026 beside the row of 2027, with the same issuer country and treatment; the three ASX rows of 2026 say a person checked them. A seed also adds the row of 2026 to an existing instrument that is exactly as a seed wrote it before, so `TestSeed` completes every Development database on its next start, and `webapi --seed-demo` completes the demo tenant on the VPS when an operator runs it ([deployment.md](../../deployment.md) §12 step 14). `TestSeedAccountsTests.Seed_ClassifiesEveryInstrumentItsTransactionsNameForTheirTaxYear` checks that every instrument a Transaction of `TestSeed` names is classified for the tax year it is booked in. The workaround below is still needed in two cases: an instrument a person classified or changed, which no seed touches (demo-catalog-tax-years R6), and `ACME.SIM` and `KIWI.SIM` on a database outside Development where the rich seed has already run (its R10).

### Problem

Instrument tax attributes R24 and R25 (and demo-tenant-seed R6) write one FIF treatment row per demo catalog instrument, for tax year 2027. The year is a constant of the demo catalog (`DemoCatalog.TaxYear`); it does not follow the clock. Every Transaction that `TestSeed` writes is dated 2026-01-01 to 2026-03-31, which is in tax year 2026.

### Symptoms

| Symptom | Cause |
| --- | --- |
| The FIF report of a demo Customer for tax year 2026 is Incomplete, with every instrument "Not classified" | No instrument has a row for tax year 2026 |

### Workaround

Add a tax year 2026 row for each instrument the report needs, in the Back Office.

### Fix (built 2026-12-07)

Decided on 2026-12-06: the seeds also write a row for tax year 2026, with the same issuer country and treatment as the 2027 row. For BHP, CBA and WOW the 2026 row is the year Inland Revenue's tool did confirm (instrument-tax-attributes §11 point 9), so it needs no "assumed" note. This amends instrument-tax-attributes R24 and R25 and demo-tenant-seed R6: the spec change comes first, as its own docs step, then the code.

The spec is [demo-catalog-tax-years](../../features/demo-catalog-tax-years.md), accepted and landed on 2026-12-07. It found that the decision alone reaches only a new database: under instrument-tax-attributes R24 a seed wrote on an instrument with no tax attribute at all, and every existing demo instrument had its row of 2027. So a seed also adds the row of 2026 to an instrument that is exactly as a seed wrote it before, and leaves any instrument a person changed as it is.

## 3. No fresh price for the real instruments without an EODHD key

**Fixed on 2026-12-07** by [market-data-on-demand](../../features/market-data-on-demand.md). A series the rich seed writes in full now ends on the run day, and a run of `webapi --seed-rich` on a seeded database is a top-up run: it continues every seed-fed price and rate series of tenant `demo` through the day of the run, in one transaction, and touches no series a job feeds. An order is accepted for four days after a top-up (its §1.2). `RichSeedTopUpTests.ARebalanceRefusedForAStalePriceBeforeTheTopUp_IsAcceptedAfterIt` holds the rebalance of the symptom below. A database seeded by `TestSeed` alone, without the rich seed, still has no recent price for the real instruments: the top-up does not run there (its §2 Out).

### Problem

An order and a rebalance need a price at most 4 days old (`OrderRules.ReferencePriceMaxAgeDays`). In Development the simulator feeds prices only for `.SIM` instruments. With a placeholder `eodhd-api-key`, `instrument-price-sync` fails, so `VTI`, `AAPL` and the other real instruments have only the prices `TestSeed` writes, up to 2026-03-31.

The rich seed fills each price series of tenant `demo` up to the day before its run (rich-seed-outside-development R12–R14), but it runs once: a second run ends with `Rich seed: already seeded`. It writes weekdays only, so the prices are stale again four days after the last weekday before the run: an order is accepted for three more days after a run from Tuesday to Friday, and for one more day after a run on a Monday. A database seeded by `TestSeed` alone never has a recent price.

### Symptoms

| Symptom | Cause |
| --- | --- |
| A rebalance of "Demo Growth" (100 % VTI) is refused: "The latest price of VTI is from 2026-03-31. An order needs a price from the last 4 days." | No VTI price after the seeded history |
| Placing an order for a real instrument is refused for the same reason | Same |
| Daily valuations after 2026-03-31 are incomplete for holdings of real instruments | Same |

### Workaround

Start `seed-rich` again (`aspire resource seed-rich start`): the top-up run brings the prices up to date for four more days. A real EODHD key still works too.

### Fix (built 2026-12-07)

Decided on 2026-12-06: the rich seed writes these prices relative to the run day, so that running it again brings the real instruments up to date. Points the spec must settle:

- A run after the marker of rich-demo-seed R4 writes prices only (or the price step gets its own command), and leaves every other part of the seed untouched.
- Rows the rich seed wrote itself must not make a series look live under rich-seed-outside-development R12, or a second run would write nothing after them.
- Whether the run day itself (D), and not only D − 1, gets a row.

This is a change to an accepted spec (rich-seed-outside-development) and needs its own docs step first. Relaxing the 4-day rule is not an option.

The spec is [market-data-on-demand](../../features/market-data-on-demand.md), accepted and landed on 2026-12-07. What it says on the three points:

- A run that finds the marker is a top-up run: it writes prices and rates only, in one transaction, and needs no password and no backup (its R1, R6).
- The top-up does not use the live rule. It continues a series whose latest stored row has the source `Seed`, and never writes after a row a job stored (its R2–R4). R12 stays as it is.
- The run day gets a row, in the full run and in the top-up (its R8).

## 4. Real prices and rate history arrive only with the next scheduled run

**Fixed on 2026-12-07** by [market-data-on-demand](../../features/market-data-on-demand.md). The operator command `worker --sync-market-data` (AppHost resource `sync-market-data`) runs the code of `fx-rate-sync`, `fx-rate-history-sync` and `instrument-price-sync` once, at once, by their own rules, logs which pairs and symbols are current and exits. The runbook runs it after the demo seed ([deployment.md](../../deployment.md) §12 step 14), so the rich seed no longer waits for 12:00 UTC.

Added on 2026-12-07. Not a gap of a seed: it is seen on any new database that jobs feed, the VPS after a rebuild and a Development database with a real EODHD key.

### Problem

`instrument-price-sync` runs once a day, at 12:00 UTC, and `fx-rate-history-sync` at 11:30 UTC. Nothing starts either one earlier. On a new database the demo catalog therefore has no price, and the pairs no rate history, until the next of those times, up to 24 hours later. `fx-rate-sync` runs every hour, so the latest rates are not part of the wait.

### Symptoms

| Symptom | Cause |
| --- | --- |
| After a rebuild of the VPS database and the demo seed, every instrument has no price until 12:00 UTC | The price job has not run since the instruments were created |
| The rich seed cannot be run with real prices on the day of the rebuild (rich-seed-outside-development §8.1 step 1) | Same, and the rate history arrives at 11:30 UTC |
| A rich seed that is run without the wait invents every price series, and the invented year stays | A row dated two or more days back is final (market-data-history R4), so the price job never replaces it |

### Workaround

Before the fix: wait for 12:00 UTC before the rich seed. Now: run `docker compose run --rm worker --sync-market-data` after the demo seed.

### Fix (built 2026-12-07)

[market-data-on-demand](../../features/market-data-on-demand.md), accepted and landed on 2026-12-07, adds a command, `worker --sync-market-data`, that runs the code of the three jobs at once. It also answers the question raised with this gap, whether a new database could be filled with invented prices instead: it could, and its §1.1 lists the cost. The largest is the third symptom above. Decided on 2026-12-07: invented data is left aside. On the free plan of EODHD the command spends 18 of the 20 calls of a day, so it fits once a day.
