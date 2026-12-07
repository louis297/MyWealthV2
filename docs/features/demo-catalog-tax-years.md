---
title: Tax years of the demo catalog
status: accepted
language: en
owner: ""
created: 2026-12-07
last_updated: 2026-12-07
related:
  - ../known-issues/development-seed-gaps.md
  - ../glossary.md
  - ../deployment.md
  - instrument-tax-attributes.md
  - demo-tenant-seed.md
  - rich-demo-seed.md
  - rich-seed-outside-development.md
  - instruments.md
  - tax-year-events.md
  - tax-cost-threshold.md
  - fif-income.md
  - fif-report.md
  - income-summary.md
  - closed-tax-year.md
---

# Tax years of the demo catalog

The seeds classify the demo catalog and the two simulated instruments for tax year 2026 as well as for tax year 2027. It is the fix of gap 2 of [known-issues/development-seed-gaps.md](../known-issues/development-seed-gaps.md). It changes what `DemoCatalog`, the demo seed, `TestSeed` and the seed base write, and nothing else: no rule of the tax attributes, no script, no route, no policy and no page.

**Status is `accepted` (2026-12-07).** The direction was decided on 2026-12-06 (the known issue, "Decided fix"). The seven points this spec adds to that decision were confirmed on 2026-12-07, every one as recommended, and are written into the rules (§11, "Points confirmed"). The changes to the docs listed in §12 were made when it was accepted, except those that change with the code. It is a build contract.

---

## 1. Summary

The seeds write one FIF treatment row per instrument, for tax year 2027 ([instrument-tax-attributes.md](instrument-tax-attributes.md) R24, R25). But every Transaction a seed writes today is in tax year 2026 or later, and tax year 2026 is the only one a report can be asked for until 2 April 2027 (tax-year-events R4). So today every FIF report and every income summary of seeded data lists its holdings and dividends as not classified, and is incomplete.

| | Today | After this slice |
| --- | --- | --- |
| Rows the seeds write on an instrument | One, for tax year 2027 | Two, for tax years 2026 and 2027, with the same treatment |
| The three ASX rows of tax year 2026 | None | `ExemptAsxListed`, with a note that says a person checked it. Tax year 2026 is the year Inland Revenue's tool confirmed |
| An existing instrument that has only the row a seed wrote before | Left unchanged | Gets the row of tax year 2026 |
| An existing instrument that a person classified or changed | Left unchanged | Left unchanged |
| A report of tax year 2026 on seeded data | Every holding and dividend "Not classified" | No holding or dividend of a seeded instrument is not classified |

The rule that distinguishes this slice: a seed completes its own earlier statement, and only that. It adds the row of tax year 2026 to an instrument whose tax attributes are exactly what a seed wrote before. It never adds to, changes or removes a statement a person made.

### 1.1 Worked example

One run of a seed, by the state of the instrument before the run (R4 to R6).

| Before the run | After the run | Rule |
| --- | --- | --- |
| `AAPL` does not exist, or exists with no issuer country and no row | `US`; `2026 Attributing`, `2027 Attributing` | R4 |
| `AAPL`: `US`; `2027 Attributing`, no note. A seed wrote this before | `US`; `2026 Attributing`, `2027 Attributing` | R5 |
| `BHP`: `AU`; `2027 ExemptAsxListed` with the note "Assumed from tax year 2026: …". A seed wrote this before | The row of 2027 as it was, and `2026 ExemptAsxListed` with the note of R2 | R5 |
| `BHP`: `AU`; `2027 ExemptAsxListed` with a note a person wrote in the Back Office | Unchanged. Tax year 2026 stays not classified | R6 |
| `AAPL`: `US`; `2026 Attributing`, `2027 Attributing`. A person added the row of 2026 by hand, as the workaround of the known issue says | Unchanged | R6 |
| `AAPL`: `US`, no row | Unchanged | R6 |
| `MEL`: a person changed the issuer country to `AU` and the row to `2027 Attributing` | Unchanged | R6 |
| `AAPL`: `US`; `2027 Attributing`, `2028 AttributingNoFdr` | Unchanged | R6 |
| Any instrument after an earlier run of this slice | Unchanged | R7 |

What the seeded rows answer for a tax year (instrument-tax-attributes R10, R11):

| Rows of the Instrument | 2025 | 2026 | 2027 | 2028 |
| --- | --- | --- | --- | --- |
| `AAPL`: `2026 Attributing`, `2027 Attributing` | not classified | `Attributing` | `Attributing` | `Attributing` |
| `MEL`: `2026 NotForeign`, `2027 NotForeign` | not classified | `NotForeign` | `NotForeign` | `NotForeign` |
| `BHP`: `2026 ExemptAsxListed`, `2027 ExemptAsxListed` | not classified | `ExemptAsxListed` | `ExemptAsxListed` | not classified |

In Development the demo Customer of `TestSeed` holds `VTI` and `AAPL`, bought in January and February 2026. Before this slice the FIF report of tax year 2026 lists both as not classified. After it both are `Attributing`.

---

## 2. Scope

**In**

- Infrastructure: `DemoCatalog` (the two tax years, the note of the ASX rows of 2026, the rule for an existing instrument), and its three callers: the demo seed, `TestSeed` and the seed base
- The log line of the demo seed (R11)
- Tests listed in §10
- Docs: the changes of §12, and the known issue marked fixed when the code lands

**Out**

- Any rule of the tax attributes themselves: the values, which years a row stands for, the agreement with the country, the write route and the Back Office page (instrument-tax-attributes §4.1 to §4.6)
- A row for a tax year before 2026 (R3)
- Tax years that follow the clock or the run day of the rich seed. The two years are constants (R3, "Still open")
- A row of tax year 2028 for the three ASX instruments. An exemption stands for its own year, and nobody has checked 2028 (instrument-tax-attributes §5.1)
- The threshold of tax year 2027 and later (tax-cost-threshold R15)
- Prices and rates. This slice does not make any report complete by itself (§9.1)
- A change to an instrument a person classified or changed (R6)
- The simulated instruments of a database outside Development on which the rich seed has already run (R10)
- Gap 3 of the known issue (no recent price for the real instruments without an EODHD key). It needs its own spec
- A schema script, a route, a policy, a Back Office page, a setting

---

## 3. Stories

1. As a developer I start the AppHost, ask for the FIF report of the demo Customer for tax year 2026, and its holdings are classified. I do not add rows in the Back Office first.
2. As the owner I open the showcase, ask for the FIF report or the income summary of a rich seed Customer for tax year 2026, and no holding or dividend is listed as not classified.
3. As the operator, after the deploy that carries this slice, I run `webapi --seed-demo` once, and the demo tenant that was classified before gets the rows of tax year 2026.
4. As a person who classified an instrument of the demo catalog by hand, I find my statement as I left it after any seed has run.

---

## 4. Rules

### 4.1 What the seeds write

| ID | Rule |
| --- | --- |
| R1 | **Two tax years.** A seed that classifies an instrument writes its issuer country and two FIF treatment rows, one for tax year 2026 and one for tax year 2027, both with the treatment of §5.1. This holds for the 18 instruments of the demo catalog and for `ACME.SIM` and `KIWI.SIM`. `NZD-CASH` gets nothing and stays not classified, as today. |
| R2 | **Notes.** A row has no note, except the six rows of `BHP`, `CBA` and `WOW`. Their row of tax year 2026 has the note `Checked on 2026-11-27 in Inland Revenue's FIF Australian listed share exemption tool: exempt for 1 April 2025 to 31 March 2026.` Their row of tax year 2027 keeps the note it has today, `Assumed from tax year 2026: on 2026-11-27 Inland Revenue's FIF Australian listed share exemption tool showed the exemption for 1 April 2025 to 31 March 2026 only.` (instrument-tax-attributes §11 point 9). |
| R3 | **Only these two years.** The two tax years are constants of `DemoCatalog`. They do not follow the clock, and they do not follow the run day of the rich seed. No seed writes a row for a tax year before 2026: tax year 2026 is the earliest one a seed writes a Transaction in (`TestSeed` from 2026-01-01; the rich seed from `D − 365`, and it landed on 2026-12-03, so no run day is earlier). |

### 4.2 An existing instrument

The three rules below replace "classified only when it has no tax attribute at all" of instrument-tax-attributes R24. Each seed applies them to each instrument of its own list, in its own tenants, and to no other instrument.

| ID | Rule |
| --- | --- |
| R4 | **No tax attribute.** An instrument the seed creates, and an existing one with no issuer country and no row, gets the issuer country and both rows (R1, R2). This is the rule of today with two rows in place of one. |
| R5 | **As a seed wrote it before.** An existing instrument gets the row of tax year 2026 added when its tax attributes are exactly what a seed wrote before this slice. That means all of: its issuer country is the one of §5.1; it has exactly one row; the row is for tax year 2027; the row has the treatment of §5.1; and the row has the note of R2 for tax year 2027, which is no note for every instrument but the three ASX ones. The row of tax year 2027 is not changed. |
| R6 | **Anything else is left unchanged.** An instrument that R4 and R5 do not describe keeps its tax attributes as they are: one with a row of tax year 2026 already, one with a country and no row, one with another country, treatment or note, one with two or more rows. A person made or changed that statement (instrument-tax-attributes R2), and the seed does not judge it. |
| R7 | **A second run writes nothing.** After R4 or R5 an instrument has two rows, so R6 holds for it on every later run. |
| R8 | **How it is written.** Through `Instrument.SetTaxAttributes` with the country and both rows, so the rules of the entity hold as for any write (instrument-tax-attributes R9, R12). A row the seed adds has `CreatedBy` = `system`. No domain event (instrument-tax-attributes R20). |
| R9 | **A closed tax year.** The seed adds the row of tax year 2026 whatever the close date of the tenant is. On a database with the rich seed, tax year 2026 is closed (rich-demo-seed R26). A classification is not a ledger write and period close does not guard it (instrument-tax-attributes R18). A report of tax year 2026 made after the run differs from one made before it, as closed-tax-year R7 (b) says; a stored report file does not change. |

### 4.3 Which seed reaches which database

| ID | Rule |
| --- | --- |
| R10 | **Reach.** The demo seed applies R4 to R6 to the 18 instruments of the demo catalog in tenant `demo`, on every run of `webapi --seed-demo` and when the rich seed runs it (rich-seed-outside-development R5). `TestSeed` applies them on every Development start, to the catalog and to `ACME.SIM` and `KIWI.SIM`, in `demo` and in `demo2`. The seed base applies them to `ACME.SIM` and `KIWI.SIM` in tenant `demo`, but it runs only on a rich seed run that passes the marker check (rich-seed-outside-development R3). So on a database outside Development where the rich seed has already run, the two simulated instruments keep the row of tax year 2027 only, and a person adds the row of tax year 2026 in the Back Office when it is needed. No plan of the rich seed trades the two instruments, so no seeded holding depends on it. |
| R11 | **Log.** The summary line of the demo seed (demo-tenant-seed R12) gains one count between the two it has: `instruments classified 0, tax year 2026 added 18, already classified 0`. "Classified" counts the instruments of R4. "Tax year 2026 added" counts those of R5. "Already classified" counts the existing ones of R6. The three counts add up to 18. `TestSeed` and the seed base log no count, as today. |

### 4.4 The Development data stays classified

| ID | Rule |
| --- | --- |
| R12 | **No seeded Transaction on a tax year the catalog does not cover.** Every instrument that a Transaction of `TestSeed` names is classified for the tax year the Transaction is booked in (`TaxYear.Of`). A test holds this, as a test holds the seeded custodian positions against the seeded Transactions (in-kind transfers §9.1). A later change that gives `TestSeed` a Transaction in another tax year, or on an instrument that is not classified, then fails a test and does not wait for a person to find an incomplete report. The rich seed has no such test: its dates follow the run day (R3, "Still open"). |

Policies: none.

---

## 5. Domain

No new types, and no change to `Instrument`, `InstrumentFifTreatment` or `FifTreatment`.

### 5.1 What the seeds write

The countries and the treatments are those of instrument-tax-attributes §5.1 today. This slice adds the column of tax year 2026 and the note of the ASX rows of that year.

| Symbol | `issuerCountry` | Treatment, tax years 2026 and 2027 | Note, 2026 | Note, 2027 |
| --- | --- | --- | --- | --- |
| VTI, AAPL, MSFT | `US` | `Attributing` | — | — |
| AIA, FPH, MEL | `NZ` | `NotForeign` | — | — |
| BHP, CBA, WOW | `AU` | `ExemptAsxListed` | "Checked on 2026-11-27 …" (R2) | "Assumed from tax year 2026: …" (R2) |
| SAP | `DE` | `Attributing` | — | — |
| AIR | `NL` | `Attributing` | — | — |
| OR | `FR` | `Attributing` | — | — |
| SHEL, HSBA, ULVR | `GB` | `Attributing` | — | — |
| 7203, 6758, 9984 | `JP` | `Attributing` | — | — |
| ACME.SIM (seed base, `TestSeed`) | `US` | `Attributing` | — | — |
| KIWI.SIM (seed base, `TestSeed`) | `NZ` | `NotForeign` | — | — |

For `Attributing` and `NotForeign` the row of tax year 2026 already stands for the later years (instrument-tax-attributes R10), so the row of tax year 2027 adds nothing to the answer of any year. It is still written, so that a new instrument and one that R5 completed end with the same rows (§11 point 2).

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| — | none | The unique `(InstrumentId, TaxYear)` of `InstrumentFifTreatments` already allows a second row |

Script: **none**. The rows are written by the seeds, not by a schema script (instrument-tax-attributes §6).

---

## 7. Application use cases

None. The seeds are Infrastructure code and call the Domain directly.

---

## 8. API

None. No route, no policy, no change to a body.

### 8.1 Running it

- **Development.** Nothing to run. `TestSeed` applies the rules on the next start of `webapi`, to an existing database too.
- **The VPS.** After the deploy that carries this slice, from `/opt/mywealth`: `docker compose run --rm webapi --seed-demo`, as [deployment.md](../deployment.md) §12 step 14 says for anything a later version of the demo seed adds. On a demo tenant that was classified before, the line reads `Demo seed: tenant demo existing; instruments 0 created, 18 existing; instruments classified 0, tax year 2026 added 18, already classified 0; reports 0 granted, 6 existing`.
- **A database with no demo tenant.** Nothing differs from today: the demo seed, or the rich seed through it, writes both rows.

---

## 9. UI

None. The Back Office instrument page shows the two rows as it shows any rows. Its list column "FIF treatment" shows the row with the latest tax year (BO-I12), so it reads as today: "Attributing interest from 2027", "Exempt: ASX-listed Australian share 2027".

### 9.1 What a report of tax year 2026 can be complete for

This slice takes away one reason for an incomplete result, the missing classification. The others stay as their specs state them, and this slice checks none of them:

- A holding held on 31 March 2025 has no opening price where the history floor date is 2026-01-01, as in Development (tax-year-events §9.1). No seed writes such a holding.
- A purchase from an Account in another currency needs the rate of its day (tax-cost-threshold §9.1).
- The threshold has a value for tax year 2026 and none from tax year 2027 (tax-cost-threshold R15).
- On the VPS the NZD and JPY instruments have only the prices the rich seed invents ([known-issues/eodhd-nz-jp-coverage.md](../known-issues/eodhd-nz-jp-coverage.md)).
- An instrument of a tenant that is not in §5.1, and one a person left without a row for tax year 2026 (R6), is still not classified.

Whether the FIF report of the demo Customer in Development then comes out Complete is not a rule of this spec. A person runs it once when the slice lands and writes the result, and any reason it gives, under "Found while building".

---

## 10. Tests

The choice between R4, R5 and R6 is a decision on one `Instrument` in memory, so it is tested without a database. That each seed applies it is tested on a database, where the seed tests are today.

| Project | Assert |
| --- | --- |
| Application.UnitTests | The choice of R4 to R6 on an `Instrument` built in memory, one case per line of the first table of §1.1: no tax attribute → the country and both rows; exactly the earlier seed's row → the row of 2026 added and the row of 2027 unchanged, with the note of R2 for an ASX instrument; a country and no row, another country, another treatment, another note, a row of another year, two rows → unchanged. A second call on the result changes nothing (R7). The added row has `CreatedBy` `system` (R8) |
| Infrastructure.IntegrationTests (`AppliedSchema/DemoTenantSeedTests`) | An empty database: 18 instruments, each with its issuer country and the two rows of §5.1, with the notes of R2. A demo tenant classified by the seed of before this slice (set up as that seed wrote it): every instrument gains the row of 2026, and the id and the note of its row of 2027 do not change. One instrument a person changed, one with a hand-written row of 2026: unchanged. The log line of R11 with its three counts, on an empty database, on a demo tenant classified before, and on a second run. A second run writes no row. Another tenant's instrument of the same symbol is untouched |
| Infrastructure.IntegrationTests (`AppliedSchema/TestSeedInstrumentsTests`) | `TestSeed` on a new database: the catalog, `ACME.SIM` and `KIWI.SIM` with both rows in `demo` and `demo2`; `NZD-CASH` not classified. On a database seeded before this slice: the rows of 2026 are added. A second run changes nothing |
| Infrastructure.IntegrationTests (`AppliedSchema/TestSeedAccountsTests`) | R12: for every Transaction `TestSeed` writes that names an instrument, `FifTreatmentFor(TaxYear.Of(bookedAt))` is not `NotClassified` |
| Application.FunctionalTests (`RichSeed/SeedBaseTests`) | The seed base on an empty database writes `ACME.SIM` and `KIWI.SIM` with both rows; on a database where they have the earlier seed's row, it adds the row of 2026 (R10) |
| Existing tests | `DemoTenantSeedTests.EmptyDatabase_ClassifiesTheCatalogForTaxYear2027`, `ExistingDemoInstruments_AreClassifiedOnlyWhenTheyHaveNoTaxAttribute`, `Run_LogsWhatWasCreatedAndWhatExisted` and `TestSeedInstrumentsTests.Seed_ClassifiesTheCatalogAndTheSimulatedInstruments` state the rule of today and change with it. The rich seed tests still pass |

Partition: `Domain.UnitTests`, `Application.UnitTests`, the seed classes above in `Infrastructure.IntegrationTests`, and `FullyQualifiedName~RichSeed` in `Application.FunctionalTests`, because the seed base changes. No script is added, so `Infrastructure.IntegrationTests` does not run in full before each commit. The whole run of `ShowcaseSeed/` runs with the full suite before the landing commit only.

No functional test of a report: the functional tests write their own instruments and never rely on a seeded tenant (tenants R17).

---

## 11. Locked in this spec

No new ADR.

| Item | Lock |
| --- | --- |
| Tax years | 2026 and 2027, constants of the demo catalog, the same treatment in both |
| ASX rows | 2026 checked, with a note that says so; 2027 assumed, with the note of today |
| A new instrument, or one with no tax attribute | The country and both rows |
| An instrument as a seed wrote it before | The row of 2026 is added; nothing else changes |
| Any other instrument | Left unchanged |
| Reach | The demo seed and `TestSeed` on every run; the seed base only before the rich seed's marker |
| Scripts / policy / routes | None |

### Points confirmed

Decided on 2026-12-06 and not open: the seeds also write a row for tax year 2026, with the same issuer country and treatment as the row of 2027 (R1). For `BHP`, `CBA` and `WOW` tax year 2026 is the year Inland Revenue's tool confirmed, so the row is not an assumption.

The seven points below are what this spec adds to that decision. Each states the recommendation, written into the rules above, and the alternative. All seven were confirmed as recommended on 2026-12-07.

1. **A seed adds the row of 2026 to an existing instrument that is exactly as a seed wrote it before** (R5). Recommended: without it the fix reaches only a new database. The VPS demo tenant and every Development database that exists are classified already, so under the rule of today (instrument-tax-attributes R24) a seed would leave them as they are; fif-report point 18 said so when it named this fix as its alternative. The test is exact on purpose: a seed completes a statement only when it can tell that a seed made it. Alternative A: no rule for an existing instrument; a developer recreates the local database and a person adds 18 rows on the VPS in the Back Office. Alternative B: add the row to every instrument that has the country of §5.1 and no row of tax year 2026, which also writes on an instrument a person classified from 2027 on purpose.
2. **Two rows on every instrument, also where the row of 2027 adds nothing** (R1, §5.1). Recommended: it is the decision as worded, R5 only ever adds a row, and a new instrument ends with the same rows as a completed one. Alternative: for `Attributing` and `NotForeign` one row, for tax year 2026, which stands for the later years; R5 would then have to remove or move the row of 2027 on an existing instrument.
3. **The ASX rows of 2026 carry a note that says who checked and when** (R2). Recommended: the FIF report prints the note of the row it used (fif-report R18), and "checked" beside "assumed" tells a reader of the two years apart. The known issue says only that the row "needs no assumed note". Alternative: no note on the three rows of 2026.
4. **The two simulated instruments get both rows too, and the seed base does not reach a database where the rich seed has run** (R1, R10). Recommended: `KIWI.SIM` and `ACME.SIM` are what a developer trades on a Custodial account in Development, where `TestSeed` reaches them on every start. On the VPS nothing seeded holds them, and two rows by hand is less than a new path past the rich seed's marker. Alternative: `webapi --seed-demo` also completes the two simulated instruments, against demo-tenant-seed R13 ("those extras never reach the command").
5. **A third count in the log line of the demo seed** (R11). Recommended: the operator on the VPS sees from one line that the run did what this slice is for. Alternative: count the instruments of R5 under "classified".
6. **Fixed tax years, and none before 2026** (R3). Recommended: the smallest change that fixes the gap, and what the decision says. Alternative: every tax year from 2026 to the latest tax year of the server's clock, which writes an exemption nobody checked for each new year.
7. **A test that holds `TestSeed`'s Transactions against the classified tax years** (R12). Recommended: the gap was found by hand a week after the report landed; gap 1 of the same known issue got such a test. Alternative: no test, and the row of 2026 only.

Still open, not this slice:

- Tax years of the seeds that follow the run day of the rich seed. A rich seed run after 1 April 2027 writes Transactions in tax year 2028, where the three ASX instruments are not classified; that year can be read from 2 April 2028
- The threshold of tax year 2027 and later (tax-cost-threshold R15), without which no report of tax year 2027 is complete
- Running Inland Revenue's tool again for tax year 2027 and replacing the assumed rows (instrument-tax-attributes §11, "Still open")
- A recent price for the real instruments without an EODHD key (gap 3 of the known issue)
- A way for a seed to complete the simulated instruments on a database where the rich seed has run (R10)

### Found while writing

- **The decided fix does not reach an existing database by itself.** The known issue says "the seeds also write a row for tax year 2026". Under instrument-tax-attributes R24 a seed writes only on an instrument with no tax attribute at all, and every existing demo instrument has its row of 2027. Point 1 is the answer proposed here.
- **"The latest tax year" in the known issue.** Its problem statement says the seeds write the row "for the latest tax year (2027 today)". The year is the constant `DemoCatalog.TaxYear = 2027`. The latest tax year of the clock is only the upper bound the seeds pass to `SetTaxAttributes` (instrument-tax-attributes, notes from landing). The known issue is corrected in the change that adds this spec.
- **Tax year 2026 is closed on a rich-seeded database** (rich-demo-seed R26). The fix changes the classification of a closed tax year. That is allowed and stated (R9), but it was not part of the decision.
- **Three counts of report grants.** demo-tenant-seed R8 and §1 say six grants. Its §11 lock row "Reports" names three, and its row in [features/README.md](README.md) says "the four report grants". Not changed here; §12 lists the correction.
- **instrument-tax-attributes has no History section**, though fif-report, income-summary, tax-year-events, tax-cost-threshold, fif-income and closed-tax-year have changed its text since it was accepted. It gains one with this spec's row; the earlier rows are in git.

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-07), except the known issue, [deployment.md](../deployment.md) and the "landed" marks, which change with the code.

| Doc | Change |
| --- | --- |
| [instrument-tax-attributes.md](instrument-tax-attributes.md) | R24: two rows, and the three cases of an existing instrument (R4 to R6 here) in place of "only when the instrument has no tax attribute at all"; the log line. R25: `TestSeed` by the same rules; `ACME.SIM` and `KIWI.SIM` with both rows. §1.1: the catalog is classified for tax years 2026 and 2027, and why 2026; the column heading; the second table says its lines are examples of R10 and R11 with one row each and gains the lines of the seeded rows. §5.1: the table of §5.1 here; the closing paragraph says which of the six ASX rows is checked and which assumed. §10: the seed tests. §11: the lock row "Seeds"; point 9 and point 10 gain a sentence that names this spec. A History section |
| [demo-tenant-seed.md](demo-tenant-seed.md) | §1, R6: both tax years, and the three cases of an existing instrument. R12: the log line with its third count. R13: `ACME.SIM` and `KIWI.SIM` with both rows. §5.1: the column heading and the paragraph on the ASX notes. §10: the tests. §11: the lock row "Catalog", and the lock row "Reports" corrected to the six grants of R8. History row |
| [instruments.md](instruments.md) | §9.1: the `TestSeed` attributes of `ACME.SIM` and `KIWI.SIM`. History row |
| [rich-seed-outside-development.md](rich-seed-outside-development.md) | R7: the tax attributes of the two simulated instruments are those of §5.1 here; a sentence on a database where the rich seed has already run (R10 here) |
| [fif-report.md](fif-report.md) | §9.1: the bullet on the demo tenant says the catalog is classified for tax years 2026 and 2027, and a report of tax year 2026 no longer lists a seeded instrument as not classified. Point 18 gains a sentence: its alternative was taken by this spec. "Still open" loses "The tax attributes of the demo catalog for tax year 2026". History row |
| [income-summary.md](income-summary.md) | §9.1: the same bullet for the dividends of tax year 2026. Point 20 gains the same sentence. History row |
| [fif-income.md](fif-income.md) | §9.1: the bullet "classified from tax year 2027" becomes "for tax years 2026 and 2027; an earlier tax year lists every tax holding as `NotClassified`" |
| [tax-cost-threshold.md](tax-cost-threshold.md) | §9.1: the last bullet. The catalog is classified for tax year 2026, the last year the threshold has a value for, so a test of tax year 2026 can be complete in the demo tenant |
| [glossary.md](../glossary.md) | *Demo catalog*: "FIF treatment for tax years 2026 and 2027". *Demo seed*: "…except that it classifies a demo catalog instrument that has no tax attribute, and adds the row of tax year 2026 to one that has only the row an earlier seed wrote". No new term |
| [features/README.md](README.md) | The row of this spec: accepted. The row of demo-tenant-seed: the exception for an existing instrument, and "six report grants" |
| [README.md](../README.md) | "Current work" names this spec while it is accepted and not landed |
| [known-issues/development-seed-gaps.md](../known-issues/development-seed-gaps.md), [known-issues/README.md](../known-issues/README.md) | With the code: gap 2 marked fixed with its date, as gap 1 was; the workaround kept for an instrument a person changed (R6) and for the simulated instruments of R10 |
| [deployment.md](../deployment.md) | With the code. §12 step 14: a later run of the demo seed also adds the rows of tax year 2026 to a demo tenant classified before |

No change to [domain-model.md](../domain-model.md), [database-design.md](../database-design.md), [api-design.md](../api-design.md), the roadmaps, the portal specs or `CLAUDE.md`.

---

## 13. Suggested commits

Each is one behaviour: a red commit, then a green commit. The tree compiles after every commit.

1. Both tax years on an instrument with no tax attribute: `DemoCatalog` holds the two years and the note of the ASX rows of 2026; the demo seed, `TestSeed` and the seed base write both rows. The red includes the test of R12, which fails today because tax year 2026 is not classified (R1 to R4, R12)
2. The row of 2026 added to an instrument that is as a seed wrote it before, any other left unchanged, and a second run that writes nothing; the third count of the log line (R5 to R8, R11)
3. The landing commit, after the full suite: this spec marked landed with "Found while building" (the report of §9.1 run once by hand in Development), the known issue, the indexes and [deployment.md](../deployment.md)
