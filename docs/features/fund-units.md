---
title: "Fund units: the unit, the unit register and the unit price"
status: accepted
language: en
owner: ""
created: 2026-12-25
last_updated: 2027-01-02
related:
  - ../roadmaps/managed-fund-roadmap.md
  - ../roadmaps/reports-roadmap.md
  - ../adr/0010-instrument-catalog.md
  - ../adr/0022-derived-cost-restated-in-place.md
  - ../adr/0023-accounts-of-a-managed-fund.md
  - ../function-plan.md
  - managed-funds.md
  - fund-valuation.md
  - instruments.md
  - instrument-prices.md
  - market-data-history.md
  - market-data-on-demand.md
  - simulated-instruments.md
  - instrument-tax-attributes.md
  - portfolio-purpose.md
  - valuation-run.md
  - account-valuation.md
  - closed-day-market-data.md
  - period-close.md
  - ledger-check.md
  - orders.md
  - buy-sell.md
  - holdings.md
  - transaction-create-routes.md
  - adjustments.md
  - adjustment-review.md
  - in-kind-transfers.md
  - migration-batches.md
  - corporate-actions.md
  - portfolios.md
  - due-diligence-records.md
  - advisory-fee-accrual.md
  - compliance-role.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - fund-dealing.md
  - fund-charges.md
  - fund-pricing-errors.md
  - fund-tax.md
  - fund-update.md
  - fund-limits.md
---

# Fund units: the unit, the unit register and the unit price

Item **MF3** of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md), step 3 of its §9: "the unit, the register and the unit price". It writes the roadmap's **Q1**, **Q8** and **Q10** as rules, the half of **Q12** that is about a price, the setting that **Q7** left to this item, and the points of the item's "Also decide". It builds on [managed-funds.md](managed-funds.md) (MF1) and [fund-valuation.md](fund-valuation.md) (MF2), both accepted on 2026-12-25 and landed.

After MF2 a managed fund has a net asset value for every day. Nothing divides it. A fund cannot be owned in parts, so nobody can come in or go out.

This slice gives a fund its **unit**. The unit is an Instrument of the Tenant's catalog that the platform creates and prices itself. The **unit register** is the list of lines that issue and cancel units, and the units on issue are their sum. For each **pricing day** of the fund the platform works out the **unit price**: the net asset value of the day divided by the units on issue, rounded by the fund's setting, and stores it as a price row of the unit Instrument. A price that a check holds back waits for a TenantAdmin. A published price is never changed.

It is the price and the register, and no dealing. No flow of this slice issues or cancels a unit: MF4 writes the first line of a register. Until then a fund has no unit on issue, and its price is its launch price on every pricing day. The division, the checks and the register are proved by tests that put lines on the register themselves (§10).

New: the tables `UnitPricingSettings`, `UnitRegisterLines` and `UnitPrices`, two columns on `ManagedFunds`, one on `Instruments` and three on `ValuationRuns` (one script); a third step in the order of the valuation run; the routes of §8 under `/managed-funds/{id}`; one problem code; one list on the ledger check; six glossary terms. No permission, domain event, outbox event, port, job, queue, AppHost resource or setting of a host. No change to a portal, a BFF allow-list, a report, a seed or the simulator.

**Status is `accepted` (2026-12-25), landed 2026-12-26.** It is a build contract. Where the code and its tests are: §13. The twenty-nine points of §11 were confirmed as recommended on 2026-12-25, and with them the answers Q1, Q8 and Q10 of the roadmap, Q12 for a price, and the setting of Q7. The docs listed in §12 were changed with the acceptance; the rows marked "with the code" when it landed. What building it found is in §11, "Found while building".

Nothing in this spec says that a price of the platform is the price at which a registered scheme issues and redeems, that the platform's arithmetic is the pricing methodology of a fund's governing document, that its list of lines is the register that the Act asks an issuer to keep, or that a firm which uses it meets the law (roadmap P9). §11 names what was read.

---

## 1. Summary

| | After MF2 | After this slice |
| --- | --- | --- |
| A share of a fund | Does not exist | A unit: an Instrument of the catalog that belongs to the fund (R3, R5) |
| Who creates it | — | The platform, when a TenantAdmin sets up the units of the fund with a symbol and a launch price (R4) |
| Where its price comes from | — | From the platform: no data vendor and no market data connection is asked, and no route writes a price (R7, R24) |
| Who holds how many units | — | The unit register: lines that issue and cancel units for an Account of a Customer. No flow writes one yet (R13 to R17) |
| The units on issue | — | The sum of the lines dated on or before a day (R14) |
| Which days get a price | — | The pricing days of the fund: a dated setting, Monday to Friday at the start (R9, R12) |
| The price of a pricing day | — | The net asset value of the day ÷ the units on issue at the end of the day before, rounded to the fund's decimals. With no unit on issue, the launch price (R21, R22) |
| When | — | With the fund valuation of the day, in the same database transaction: two days after the day at the earliest (R20) |
| A price that looks wrong or cannot be worked out | — | Held. No price row is written, and the fund waits at that day (R23, R25, R35) |
| The way out of a held price | — | A TenantAdmin releases it as worked out, or states a net asset value that a second TenantAdmin approves, or passes the day over (R28 to R31) |
| A published price | — | A final price row. Never changed, by a later row, a later booking, a ledger replay or a person (R26) |
| The stored valuation of an Account that holds units | Not affected | Stored after the fund's price of that day is settled, so it uses that day's price (R34, R36) |
| Period close | Not later than the last final day | Also not later than the day a fund's price is settled through (R39) |
| The register and the holdings | — | Compared on every pricing day and on every ledger check (R18, R19) |

The rule that distinguishes this slice: **a published price is a fact, and nothing is priced past a question.** The platform publishes a price only from a complete figure that passed its checks, or from a person's decision that is kept. When it cannot, it stops the fund at that day, and everything that depends on the price waits with it.

### 1.1 Worked example

The fund is the `North Balanced Fund` of [fund-valuation.md](fund-valuation.md) §1.1: base currency NZD, start day 2027-02-01. All figures are invented and are worked out here once; they are the numbers of the tests (roadmap P11).

On 2027-01-20 a TenantAdmin sets up the units: `POST /managed-funds/{id}/unit` with the symbol `NBF` and the launch price `1.0000`. The other settings take their starting values: pricing days Monday to Friday, a price to 4 decimals, units to 4 decimals, a move limit of 5.00%. The catalog of the Tenant now has the Instrument `NBF`, named `North Balanced Fund`, quoted in NZD.

How units come onto the register is MF4's. The example takes the register as given: 25 lines of kind `Issue`, each of 40,000.0000 units for a Custodial account of one Customer, each dated 2027-02-01. So no unit is on issue at the end of 01-31, and 1,000,000.0000 are from the end of 02-01.

The fund valuations are those of fund-valuation §1.1, with the days between them.

| Day | Net asset value, NZD | Complete | Units on issue, day before | Worked out | Move | Result |
| --- | --- | --- | --- | --- | --- | --- |
| Mon 02-01 | 1,000,000.00 | yes | 0 | — | — | `Published` at **1.0000**, basis `Launch` |
| Tue 02-02 | 1,004,180.00 | yes | 1,000,000.0000 | 1.0042 | +0.42% | `Published` at **1.0042** |
| Wed 02-03 | 1,020,291.54 | yes | 1,000,000.0000 | 1.0203 | +1.60% | `Published` at **1.0203** |
| Thu 02-04 | 1,019,870.25 | yes | 1,000,000.0000 | 1.0199 | −0.04% | `Published` at **1.0199** |
| Fri 02-05 | 1,021,402.10 | yes | 1,000,000.0000 | 1.0214 | +0.15% | `Published` at **1.0214** |
| Sat 02-06, Sun 02-07 | 1,021,616.26 | yes | — | — | — | Not a pricing day: no record, no price row |
| Mon 02-08 | 1,023,950.40 | yes | 1,000,000.0000 | 1.0240 | +0.25% | `Published` at **1.0240** |
| Tue 02-09 | 1,024,300.00 | yes | 1,000,000.0000 | 1.0243 | +0.03% | `Published` at **1.0243** |
| Wed 02-10 | 1,025,109.04 | yes | 1,000,000.0000 | 1.0251 | +0.08% | `Published` at **1.0251** |
| Thu 02-11 | 1,006,746.14 | **no** | 1,000,000.0000 | 1.0067 | −1.79% | **`Held`**: `IncompleteValuation` |
| Fri 02-12 | 1,079,300.00 | yes | 1,000,000.0000 | 1.0793 | +6.59% | **`Held`**: `PriceMove` |

How the rows are worked out:

- **02-01.** No unit is on issue at the end of the day before, so nothing can be divided. The price is the launch price (R22). No check is run.
- **02-03.** 1,020,291.54 ÷ 1,000,000.0000 = 1.02029154, rounded to 4 decimals: 1.0203. The move from the last published price: (1.0203 − 1.0042) ÷ 1.0042 = 1.6033%, shown as +1.60%, inside 5.00%.
- **02-08.** 1,023,950.40 ÷ 1,000,000.0000 = 1.02395040, which rounds half away from zero to 1.0240. The last published price is Friday's.
- **02-11.** The fund bought 100 `NEWCO.SIM`, which has no price row, so the fund valuation of the day is incomplete and leaves that holding out (fund-valuation §1.1). The platform works out 1.0067 and shows it, and holds it: the figure is not the value of the fund (R23). No price row is written.
- **02-12.** `ACME.SIM` rose 17% on a takeover offer. The fund valuation is complete, and 1.0793 is 6.59% above the last published price, which by then is the 1.0126 of 02-11 (below): (1.0793 − 1.0126) ÷ 1.0126 = 6.5870%. That is above the fund's limit, so the price is held.

What the people do, and when:

| When (UTC) | Who | What | After it |
| --- | --- | --- | --- |
| Sat 02-13 13:00 | `worker` | The valuation run through 02-11 stores the fund valuation of 02-11 and works out its price | The price of 02-11 is `Held`. `pricedThrough` stays 02-10. The 25 accounts that hold units are not stored for 02-11: they wait (R36) |
| Sun 02-14 13:00 | `worker` | The run through 02-12 | The fund waits at 02-12: no fund valuation of 02-12 is stored (R35). `fundsWaiting` 1, `accountsWaiting` 25 |
| Mon 02-15 09:10 | TenantAdmin A | `POST …/unit-prices/2027-02-11/release` | 400: `The net asset value of this day is incomplete. State a value or pass the day over.` |
| Mon 02-15 09:20 | TenantAdmin A | `POST …/unit-prices/2027-02-11/stated-value` with `1012560.34` and the reason `NEWCO.SIM: 100 shares at 35.00 USD, the price of the broker's contract note of 11 February` | The record is still `Held`, with a stated value: 1,012,560.34 ÷ 1,000,000.0000 = 1.01256034, a price of 1.0126, −1.22% |
| Mon 02-15 09:25 | TenantAdmin A | `POST …/stated-value/approve` | 400: `A stated value is approved by a second person.` |
| Mon 02-15 10:30 | TenantAdmin B | `POST …/stated-value/approve` | `Published` at **1.0126**, basis `StatedValue`. A price row of `NBF` dated 02-11. `pricedThrough` 02-11 |
| Mon 02-15 13:00 | `worker` | The run through 02-13 | The fund valuation of 02-12 is stored and its price is `Held` for `PriceMove`. The 25 accounts are stored for 02-11, each at 40,000 × 1.0126 = 40,504.00, and wait at 02-12 |
| Mon 02-15 14:05 | TenantAdmin A | `POST …/unit-prices/2027-02-12/release` with the reason `ACME.SIM closed 17% up on the takeover offer; checked against the vendor's close` | `Published` at **1.0793**. `pricedThrough` 02-12 |
| Tue 02-16 13:00 | `worker` | The run through 02-14 | The fund valuations of 02-13 and 02-14, a Saturday and a Sunday, with no price. The 25 accounts are stored for 02-12 at 43,172.00, and for 02-13 and 02-14 at the same, Friday's price |

The stated value of 02-11: the stored net asset value of the day, 1,006,746.14, plus the holding it left out, 3,500.00 USD × 1.6612 = 5,814.20 NZD, the rate row of that day's USD line.

Who reads what, on 02-15 at 12:00:

| Who asks | Route | Answer |
| --- | --- | --- |
| TenantAdmin | `GET /managed-funds/{id}/unit-prices?status=Held` | An empty page: 02-11 is published and 02-12 is not worked out yet |
| TenantAdmin | `GET /managed-funds/{id}/unit-prices/2027-02-11` | 200: the item of §8.1, `Published`, with the figure the platform worked out, the stated value and the two people |
| TenantAdmin | `GET /managed-funds/{id}/unit-register` | 25 holders of 40,000.0000 units, `unitsOnIssue` 1,000,000.0000 |
| Adviser | `GET /instruments/{unit instrument id}/prices` | The published prices of `NBF`, newest first, source `UnitPrice`. No row for 02-06 and 02-07 |
| Adviser, Customer | `GET /managed-funds/{id}/unit-prices` | 403 |
| ComplianceOfficer | The reads of this slice | 200. Every write → 403 |
| TenantAdmin of another Tenant | Any of them | 404 |
| TenantAdmin | `POST /orders` to buy `NBF` | 400 `errors.InstrumentId`: `A unit of a managed fund is issued and cancelled by its fund.` |

What the example shows:

- **Every figure can be checked from the read.** A unit price record shows the net asset value it read, the units it divided by, the price it worked out, the price before it and the move.
- **A weekend has no price and leaves no gap.** A holder's account is valued on Saturday at Friday's price, as a share is.
- **An incomplete figure never becomes a price by itself.** The platform shows what it worked out, and a person must either put a value on what was left out, with a second person, or pass the day over.
- **A held price stops the fund, not the firm.** The accounts that hold no unit are valued as on any day. The fund, and the accounts that hold its units, wait until the price is settled, and then catch up in one run.
- **A large move is a question, not an error.** One person who checked it releases it, and the reason is kept.

---

## 2. Scope

**In**

- Domain: the unit of a `ManagedFund`; `UnitPricingSettings`; `UnitRegisterLine` and the units on issue; `UnitPrice` with its checks and its decisions; `ManagedFund.PricedThrough`; the unit rules of an `Instrument`.
- Application: the commands and queries of §7 under `src/Application/ManagedFunds/`; the price step of the valuation run and the order of a run; the register check; the refusals of R6 in the flows that name an Instrument.
- Database: one script (§6).
- HTTP: the routes of §8.
- Tests: §10, with the cross-tenant 404, and the worked example of §1.1 as fixed numbers.

**Out**

- An application, a redemption, the cut-off and any flow that writes a register line: MF4. No Customer holds a unit in this slice.
- The reason and the source of a register line, a transfer of units between two holders, and the confirmation of an issue: MF4.
- The management fee and any other liability inside the price: MF5. The liabilities of a fund valuation are 0, so the price is the assets per unit.
- Pages in the Adviser Portal, the Customer Portal and the Back Office, and a notice to a person that a price is held: MF6. A held price is found by the read of R42 and on the fund item (R41).
- A price found wrong after it was published, the price it should have been, and compensation: MF7. This slice never changes a published price and works out no past day again (R26).
- The tax of a fund and of a unit holder, and units cancelled for tax: MF8, MF9.
- The return of a fund from its prices, the fund update and the audit of the register: MF11, and the firm's auditor.
- The limits on who holds how much: MF12.
- A spread between the price to come in and the price to go out, and a suspension of dealing: candidate MF16.
- A unit as a target of a model portfolio: candidate MF13. A unit holder who is not a Customer: candidate MF17. More than one class of unit: candidate MF15.
- A value that a person states for one holding of the fund. A person states the net asset value of the day as one figure (R30).
- A list of holidays. On a market holiday that is a pricing day, the stored valuations carry the last close inside the age limit, and the price follows them ([fund-valuation.md](fund-valuation.md) R4).
- An estimate of today's price (fund-valuation §11 point 15).
- The asset categories of a unit worked out from what the fund holds: MF11 works the mix out for the fund update. Until then a person states them, as for any Instrument (R5).
- A seed. No seeded Tenant has a fund (§9.1).

---

## 3. Stories

1. As a TenantAdmin I set up the units of a fund with a symbol and a launch price, so that the fund can be owned in parts.
2. As a TenantAdmin I say on which weekdays the fund is priced, to how many decimals, and how large a move I want to look at before it is published.
3. As a TenantAdmin I read the unit price of each pricing day with the figures it was worked out from, so that I can check it by hand.
4. As a TenantAdmin I see at once that a price is held, and why.
5. As a TenantAdmin I release a held price that I checked, or pass the day over, with a reason that is kept.
6. As a TenantAdmin I state the net asset value of a day the platform could not value in full, and a second TenantAdmin approves it before anybody deals at it.
7. As a TenantAdmin I read who holds how many units on a day, with the name and the address of each holder.
8. As a ComplianceOfficer I read the prices, the decisions and the register, and write nothing.
9. As an Adviser I find the unit in the catalog with its published prices, and cannot trade it as a share.
10. As a TenantAdmin I cannot close a period past a day whose price is not settled.
11. As the author of the next item I find, for each pricing day, one published price that will not change, and a register to write to.

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission. The reads of R41 to R46 take `managed-funds.read` (SystemAdmin, TenantAdmin, ComplianceOfficer; [managed-funds.md](managed-funds.md) R1). The writes of R4, R11 and R29 to R31 take `managed-funds.manage` (TenantAdmin). An Adviser and a Customer hold neither → 403. Missing or dead Bearer → 401, never 302. A disabled current Tenant → 403. A fund of another Tenant, or an unknown id → 404, not 403. A TenantAdmin and a ComplianceOfficer name no Tenant: a `tenantId` in a query or a body → 400. A SystemAdmin reads the fund of any Tenant by its id. Path ids and JSON ids are PublicId; `{date}` is a day as `yyyy-MM-dd`. The unit Instrument is read as any Instrument, with `instruments.read` ([instruments.md](instruments.md) R1, R17): a SystemAdmin, a TenantAdmin and an Adviser read it and its prices. The ledger check keeps `ledger-check.read`. |
| R2 | **Who does what** (roadmap Q20). A TenantAdmin sets up the units of a fund, writes its pricing settings and decides a held price. A stated value takes two TenantAdmins: one states it and another approves it (R30); every other write of this slice takes one. A ComplianceOfficer and a SystemAdmin read. An Adviser reads the unit as an Instrument and nothing under `/managed-funds`. A Customer reads nothing of this slice: the units a Customer holds and their price come with MF4 and MF6. No role is added. |

### 4.2 The unit

| ID | Rule |
| --- | --- |
| R3 | **What a unit is** (roadmap Q1, P4). A managed fund has at most one **unit**: an Instrument of the fund's Tenant that says which fund it is the unit of. A fund has one class, so one unit ([managed-funds.md](managed-funds.md) R9). A unit that somebody holds is a holding of that Instrument in an Account, valued, listed and reported as any holding is; there is no second kind of holding. The words are **unit**, **unit Instrument**, **unit price**, **unit register** and **unit holder** (roadmap Q24). A unit holder is a Customer who holds units; the Act says "holder" and "scheme participant". |
| R4 | **Set up the units.** `POST /managed-funds/{id}/unit` (`managed-funds.manage`) with `symbol`, `launchPrice`, the optional settings of R9 and the fund's `rowVersion` → 201 `{ "id" }`, the PublicId of the unit Instrument, with `Location` on `/instruments/{id}`. Checks, in this order: the fund is Open (else 400 under the empty `errors` key, `The fund is closed.`); the fund has no unit (else 400 under the empty `errors` key, `The fund already has a unit.`); `symbol` (R5); the settings (R9); `launchPrice` (R8). In one database transaction it creates the Instrument, stores the launch price, stores the first row of the pricing settings, and sets the fund's `pricedThrough` to its `valuedThrough` (R33). Missing `rowVersion` → 400; stale → 409 `stale_row_version`. No `Idempotency-Key`: a repeat is refused because the fund has a unit. The units of a fund are set up once: the symbol and the launch price never change, and a unit is never removed. A fund needs no account and no bank account to get its unit. |
| R5 | **The unit Instrument.** `symbol`: as [instruments.md](instruments.md) R6 (1 to 32 characters of letters, digits, `.` and `-`, stored upper case, unique in the Tenant with disabled rows counted), else 400 `errors.Symbol`. It must not end with the symbol suffix of a configured market data connection, compared without regard to case: else 400 `errors.Symbol`, `A symbol that ends in .SIM is priced by a market data connection.` `name` is the fund's name, and follows it: `PUT /managed-funds/{id}` that renames the fund renames the unit Instrument in the same database transaction. `quoteCurrency` is the fund's base currency. It is active. `issuerCountry` is `NZ`, with one FIF treatment row, `NotForeign`, for the tax year of the day the unit is set up; both are starting values that a person may change on `PUT /instruments/{id}/tax-attributes`, as for any Instrument ([instrument-tax-attributes.md](instrument-tax-attributes.md) R12, R16). It has no asset category; a person states them on `PUT /instruments/{id}/asset-categories` ([portfolio-purpose.md](portfolio-purpose.md) R5). The item of `GET /instruments` and `GET /instruments/{id}` gains `managedFundId` and `managedFundName`, `null` on every other Instrument; `marketDataConnection` is `null` on a unit Instrument. The fund is the issuer of its unit and "units of a managed fund" is its class: the two facts that reports-roadmap F3 misses on an Instrument are known for a unit. |
| R6 | **What a unit Instrument refuses.** A unit comes into an Account and leaves it only through a line of the unit register (R13). Each row of the table below is refused for every caller, with nothing written. A caller without the route's permission gets the 403 of that route first. |

| Route or flow | Answer for a unit Instrument |
| --- | --- |
| `POST /instruments` with `managedFundId` | 400 `errors.ManagedFundId`, `The unit of a managed fund is set up on its fund.` |
| `PUT /instruments/{id}`, `POST /instruments/{id}/disable`, `…/enable` | 400 under the empty `errors` key, `The unit of a managed fund is changed on its fund.` |
| `POST /orders`, `POST /orders/preview` | 400 `errors.InstrumentId`, `A unit of a managed fund is issued and cancelled by its fund.` |
| Every create route of a hand entry that takes an `instrumentId` (`buy`, `sell`, `stock-in`, `stock-out`, `split`, `bonus`, `scrip`, `dividend`, `opening-holdings` and any other) | 400 `errors.InstrumentId`, or `errors["Security[i].InstrumentId"]` on `opening-holdings`, with the same message |
| `POST /adjustment-requests` with a `security` part | 400 `errors.Security`, with the same message |
| `POST /in-kind-transfers` | 400 `errors.InstrumentId`, with the same message |
| A holding of a migration batch | A new issue of the batch, `InstrumentIsFundUnit`, about the holding: the batch is not valid and cannot be submitted or posted ([migration-batches.md](migration-batches.md) R9) |
| A target line of a portfolio (`POST` and `PUT /portfolios`) | 400 at the line's `InstrumentId`, `A unit of a managed fund cannot be a target of a portfolio.` Candidate MF13 opens it |
| `POST /corporate-actions` | 400 `errors.InstrumentId`, `A unit of a managed fund takes no corporate action.` |
| An announcement of a corporate action feed, and a custody movement, whose symbol equals the unit's | Never applied to a unit Instrument: the announcement is processed as for a symbol with no Instrument ([corporate-actions.md](corporate-actions.md) R12), and the movement has no Instrument ([in-kind-transfers.md](in-kind-transfers.md) R13) |

| ID | Rule |
| --- | --- |
| R7 | **Only the platform prices a unit.** `instrument-price-sync`, every `market-data-sync:{connection}`, the market data sync command and the top-up of the rich seed leave out every unit Instrument: from what they fetch, from what they write, and from the test whether every active Instrument has today's date ([instrument-prices.md](instrument-prices.md) R3, R14; [simulated-instruments.md](simulated-instruments.md) R9, R12). No call to a data vendor is spent on a unit. No route writes a price row. The one writer of a price row of a unit Instrument is R24. |
| R8 | **Launch price.** `launchPrice`: required, above 0, with at most the `priceDecimals` of the first settings row, at most 1,000,000 (else 400 `errors.LaunchPrice`). It is the price of every pricing day on which no unit is on issue (R22). It is in the fund's base currency and never changes. |

### 4.3 Pricing settings

| ID | Rule |
| --- | --- |
| R9 | **The settings** (roadmap P7, Q7, Q8). A row of pricing settings of a fund has four fields. `pricingWeekdays`: 1 to 7 different names of `Monday` to `Sunday`; starting value Monday to Friday. `priceDecimals`: a whole number from 0 to 8, the decimals of a unit price; starting value 4. `unitDecimals`: a whole number from 0 to 8, the decimals of a number of units on a register line; starting value 4. `priceMoveLimitPercent`: above 0 and at most 100, with at most 2 decimals, the move from the last published price beyond which a price is held (R23); starting value 5. A body always carries a whole row; `POST /managed-funds/{id}/unit` takes the four as optional fields and fills a missing one with its starting value. A value outside its shape → 400 `errors` at the field. The starting values are a start that a firm sets to its governing document. None is a rule of law, and 5% is no statement of what a material move is. The row has three fields more for dealing, so seven: `cutOffTime` (`HH:mm` in UTC, starting value `02:00`), `minimumApplicationAmount` and `minimumHoldingUnits` (0 or more, starting value 0) ([fund-dealing.md](fund-dealing.md) R4; accepted 2026-12-26, landed 2026-12-26). Two fields more, so nine: `pricingErrorThresholdPercent`, above 0 and at most 100 with at most 2 decimals, starting value 0.30, and `minimumCompensationAmount`, 0 or more, starting value 0. A body may leave either out; it then takes its starting value ([fund-pricing-errors.md](fund-pricing-errors.md) R4; accepted 2026-12-27, landed 2026-12-27). |
| R10 | **The row of a day.** The first row of a fund is stored when the units are set up and has no `effectiveFrom`: it holds from the fund's first day. Every other row has an `effectiveFrom`, a day. The settings of day `d` are the row with the latest `effectiveFrom` on or before `d`, or the first row when there is none. |
| R11 | **Write the settings.** `POST /managed-funds/{id}/unit-pricing-settings` (`managed-funds.manage`) with `effectiveFrom` and the four fields → 201 `{ "id" }`. `effectiveFrom` must be after the platform's UTC date (else 400 `errors.EffectiveFrom`, `EffectiveFrom must be after today (UTC).`) and not the date of another row of the fund (else 400 `errors.EffectiveFrom`). A row is **in effect** when it is the first row or its `effectiveFrom` is on or before today; otherwise it is **pending**. Only a pending row may be changed (`PUT …/{settingsId}` with the whole row and `rowVersion` → 204; the new `effectiveFrom` must also be after today) or deleted (`DELETE …/{settingsId}` → 204). A row in effect → 409 `unit_pricing_settings_in_effect`. A fund with no unit → 400 under the empty `errors` key, `The fund has no unit.` A Closed fund → 400, `The fund is closed.` People are told the pricing days before they deal, so no change takes effect on the day it is made or earlier. A row whose `priceDecimals` round the fund's launch price to 0 → 400 `errors.PriceDecimals`, `The launch price of the fund rounds to 0 at this number of decimal places.`: the price of a day with no unit on issue is the launch price at the decimals of that day (R22), and a price is above 0. The body also carries the three dealing fields ([fund-dealing.md](fund-dealing.md) R4; accepted 2026-12-26, landed 2026-12-26). The two fields of a pricing error are written with the row, and a missing one takes its starting value ([fund-pricing-errors.md](fund-pricing-errors.md) R4; accepted 2026-12-27, landed 2026-12-27). |
| R12 | **Pricing day.** A UTC day `d` is a **pricing day** of a fund when the fund has a unit, `d` is one of the days the fund is priced for (R33), and the weekday of `d` is in the `pricingWeekdays` of the settings of `d`. The platform has no list of holidays. The word is **pricing day**: a *valuation day* is already the UTC date a valuation is for ([account-valuation.md](account-valuation.md) R2), and a fund valuation exists for every one ([fund-valuation.md](fund-valuation.md) R4). |

### 4.4 The unit register

| ID | Rule |
| --- | --- |
| R13 | **Register and line.** The **unit register** of a fund is the list of its register lines. A **register line** is one issue or one cancellation of units: the fund, the Account, the day it takes effect (`date`), the kind (`Issue` or `Cancellation`) and the number of units, above 0, with at most the `unitDecimals` of the settings of its day. A line is written in the same database transaction as the Transaction that puts the units into the Account or takes them out, so the register and the holdings change together. A line carries no reason and no source in this slice: the flow that first writes one adds both (MF4). A line has a `reason`, `Application` or `Redemption`, and its source: the dealing instruction and the Transaction that moved the units ([fund-dealing.md](fund-dealing.md) R19; accepted 2026-12-26, landed 2026-12-26). A third reason, `PricingErrorCompensation`: a line of the kind `Issue` that names a compensation line and no dealing instruction, with at most the `unitDecimals` of the settings of the last day of its pricing error ([fund-pricing-errors.md](fund-pricing-errors.md) R27; accepted 2026-12-27, landed 2026-12-27). Two reasons more: `Tax` on a `Cancellation` and `TaxCredit` on an `Issue`, each naming a unit holder tax line and no dealing instruction ([fund-tax.md](fund-tax.md) R23; accepted 2026-12-28, landed 2026-12-28). A cancellation of every unit that the Account holds takes them as they are, also when they have more decimals than the `unitDecimals` of its day: a firm may lower that setting ([fund-tax.md](fund-tax.md) R22; accepted 2026-12-28, landed 2026-12-28). So does a cancellation of the units that a redemption by units asked for: their decimals were checked when it was entered ([fund-dealing.md](fund-dealing.md) R10, R16). |
| R14 | **Units on issue.** The units of an Account on day `d` are the units of its `Issue` lines less the units of its `Cancellation` lines, over the lines dated on or before `d`. The **units on issue** of a fund on `d` are the sum over its Accounts. Both are the figure at the end of `d`. Without a day they are the figure over every line. |
| R15 | **A line is never changed.** A register line is never updated or deleted. A wrong line is put right by a line of the other kind (MF7). After any line, the units of its Account are not below 0 at the end of any day. A line is never dated before the fund's first day to price, and never before the latest pricing day of the fund that has a unit price record (R20), whatever the status of that record: so the units that a stored price divided by never change afterwards. A deal at a wrong price is put right by a line of the kind `Issue`; no line cancels the units of a unit holder who got too many ([fund-pricing-errors.md](fund-pricing-errors.md) R17, R27; accepted 2026-12-27, landed 2026-12-27). A cancellation or an issue for tax keeps the same order: it is dated on the pricing day whose dealing it is a part of ([fund-tax.md](fund-tax.md) R19; accepted 2026-12-28, landed 2026-12-28). |
| R16 | **Who is on the register.** A line names a Custodial account of a Customer of the fund's Tenant. Never an External account, and never a fund account, of the same fund or of another: a fund that holds a fund is candidate MF15. Which Customers may invest, and in which currency, is MF4's (roadmap Q5). |
| R17 | **No flow writes a line in this slice.** The Domain has the line with its two factories and its rules, and the Application has the units on issue. No route, job or flow calls them, so the register of every fund is empty and no Account holds a unit until MF4. The rules of R13 to R16 are what MF4, MF7 and MF9 write against. The first writer is the dealing step of the valuation run: one line per dealt instruction ([fund-dealing.md](fund-dealing.md) R13, R19; accepted 2026-12-26, landed 2026-12-26). The second writer is the compensation step of the same run ([fund-pricing-errors.md](fund-pricing-errors.md) R25, R27; accepted 2026-12-27, landed 2026-12-27). The third writer is the tax step of the same run ([fund-tax.md](fund-tax.md) R19, R23; accepted 2026-12-28, landed 2026-12-28). |
| R18 | **The register check.** For a fund with a unit the platform compares, for every Account of the Tenant that has a register line of the fund or a security leg of the unit Instrument: `registerUnits`, the units of the Account over every line, with `holdingQuantity`, the sum of the quantity of every security leg of the unit Instrument on the Account. An Account where the two are not equal is a **difference**. The register **agrees** with the holdings when there is none. The check reads both sides as they stand, in one database transaction at `SNAPSHOT` isolation. It is run for every pricing day before its price is worked out (R23), and by the ledger check (R19). It writes nothing and repairs nothing. |
| R19 | **In the ledger check.** The item of `GET /tenants/{tenantId}/ledger-check` ([ledger-check.md](ledger-check.md) R25) gains `unitRegisters`: one entry per difference of R18, `{ managedFund: { id, name }, instrument: { id, symbol }, account, registerUnits, holdingQuantity, difference }`, with `difference` = `holdingQuantity − registerUnits`, sorted by the fund's name, then as `accounts`. `checked` gains `unitRegisters`, the number of funds compared. `agrees` is `true` only when this list is empty too. With `accountId`, only that Account is compared. A ledger repair does not take a difference of the register as a candidate. |

### 4.5 The price of a day

| ID | Rule |
| --- | --- |
| R20 | **One record per fund and pricing day.** A **unit price** is the stored record of the pricing of one fund for one pricing day. It is worked out in the valuation run, in the same database transaction as the fund valuation of that day and right after it (R34), so on the second day after the day at the earliest ([fund-valuation.md](fund-valuation.md) R3). A day that is not a pricing day has no record and no price row. A record has a status: `Published`, `Held` or `NotPriced`. The net asset value that a price divides is after the fund charges of the day ([fund-charges.md](fund-charges.md) R20; accepted 2026-12-26, landed 2026-12-26). |
| R21 | **What it reads** (roadmap P6). For pricing day `d`: the fund valuation of `d`, with its `netAssetValue` and its `complete` mark, as stored; the units on issue at the end of `d − 1` (R14); the settings of `d` (R10); and the fund's latest `Published` unit price before `d`. It reads no price row, no stored valuation of an Account and no ledger leg. The units are those of the day before because a line dated `d` was dealt at the price of `d`: its units, and the money they were issued for, are in the fund from the next day on. That is how MF4, MF7 and MF9 date their lines. Its `netAssetValue` is the assets less the redemptions payable and the fund charges payable ([fund-charges.md](fund-charges.md) R20; accepted 2026-12-26, landed 2026-12-26). |
| R22 | **Working it out.** `units` is the units on issue at the end of `d − 1`. With `units` = 0 the basis is `Launch`: the price is the launch price, rounded to the `priceDecimals` of the day, and no figure is divided. Otherwise the basis is `NetAssetValue`: `workedOutPrice = Round(netAssetValue ÷ units, priceDecimals, AwayFromZero)`. `movePercent = Round((price − previous) ÷ previous × 100, 2, AwayFromZero)`, where `previous` is the price of the latest `Published` record before `d`, of any basis; `null` when there is none. The record stores `units`, `netAssetValue`, the basis, `workedOutPrice`, `previous` with its day, and the settings row it used. The formula does not change with the fund charges ([fund-charges.md](fund-charges.md) R20; accepted 2026-12-26, landed 2026-12-26). |
| R23 | **What holds a price back** (roadmap Q10). The platform publishes the price it worked out unless a row of the table below applies. Every row that applies is stored on the record as a hold reason, and the record is `Held`. A fifth hold reason, `ValueWithoutUnits`: on the basis `Launch`, the net asset value is not 0 and at least one `Waiting` application has the day as its pricing day ([fund-dealing.md](fund-dealing.md) R33; accepted 2026-12-26, landed 2026-12-26). The checks do not change with the fund charges: `NoValue` holds a price when the liabilities are as large as the assets, and a price moved by a charge is checked as any move ([fund-charges.md](fund-charges.md) R20; accepted 2026-12-26, landed 2026-12-26). |

| Hold reason | When | Applies with basis |
| --- | --- | --- |
| `IncompleteValuation` | The fund valuation of `d` has `complete` `false`: its totals leave something out ([fund-valuation.md](fund-valuation.md) R14) | `NetAssetValue` |
| `NoValue` | `workedOutPrice` is not above 0: the net asset value is 0 or less, or the price rounds to 0 | `NetAssetValue` |
| `PriceMove` | There is a `previous`, and `Abs(workedOutPrice − previous) × 100` is above `priceMoveLimitPercent × previous` | `NetAssetValue` |
| `RegisterDiffers` | The register check of the fund has at least one difference (R18) | `NetAssetValue` and `Launch` |

| ID | Rule |
| --- | --- |
| R24 | **Published.** A record that nothing holds back is `Published` at once: its `price` is `workedOutPrice`, or the launch price on the basis `Launch`. A held record becomes `Published` by R29 or R30. In the same database transaction the platform inserts the price row of the unit Instrument: `AsOfDate` = `d`, `Price` = `price`, `Source` = `UnitPrice`, `FetchedAt` = the platform time of the publication. `d` is at most the last final day, so the row is final when it is written and is never updated ([market-data-history.md](market-data-history.md) R4). From there every reader finds the price where prices are: `IMarketData`, `GET /instruments/{id}/prices`, a valuation, net worth, a report. |
| R25 | **Held.** A `Held` record has no `price`, and no price row of its day is written. Nothing else is written: no notice and no domain event. The fund waits at that day (R35), and so does every Account that holds its units (R36). |
| R26 | **A published price is never changed** (roadmap P2, Q12). A `Published` record and its price row are never updated or deleted: not when a missing price or rate row is inserted later, not when an adjustment, a Reversal or a late booking is made on a fund account, not when a ledger replay restates a leg ([ADR 0022](../adr/0022-derived-cost-restated-in-place.md) rule 14), not when a register line is written, not when the settings change, and not by a person. What is learned later shows in the price of a later day. Whether a past day would now price differently is a question a person asks in MF7, which records a wrong price beside the published one; this slice works out no past day again. A `NotPriced` record is never changed either. A pricing error records the correct price beside the published one, and a price check answers the question ([fund-pricing-errors.md](fund-pricing-errors.md) R5 to R11; accepted 2026-12-27, landed 2026-12-27). |
| R27 | **Nothing is carried forward** (roadmap Q10). The platform never writes the price of one day as the price of another. A day with no record, a `Held` day and a `NotPriced` day have no price row. A reader that values a holding of units on such a day takes the latest price row on or before it, inside the age limit, as for any Instrument (R40); that is a valuation, and nobody deals at it. |

### 4.6 A held price

| ID | Rule |
| --- | --- |
| R28 | **Three ways out.** A TenantAdmin settles a `Held` record in one of three ways, by the table below. Each needs a `reason`: trimmed, 1 to 500 characters, kept on the record with the person and the time. Each takes the record's `rowVersion` (missing → 400; stale → 409 `stale_row_version`). A record that is not `Held` → 400 under the empty `errors` key, `This price is not held.` An unknown `{date}`, or a day with no record → 404. The platform settles nothing by itself, however long a record is held. A record held by `ValueWithoutUnits` is released at the launch price or passed over; no value is stated for it ([fund-dealing.md](fund-dealing.md) R33; accepted 2026-12-26, landed 2026-12-26). |

| Way out | Allowed when | Result |
| --- | --- | --- |
| Release as worked out (R29) | The record has neither `IncompleteValuation` nor `NoValue` | `Published` at `workedOutPrice`, or at the launch price on the basis `Launch` |
| State a value (R30) | The basis is `NetAssetValue` | `Published` at the price of the stated net asset value, basis `StatedValue`, once a second person approved it |
| Pass the day over (R31) | Always | `NotPriced`: the day has no price |

| ID | Rule |
| --- | --- |
| R29 | **Release as worked out.** `POST /managed-funds/{id}/unit-prices/{date}/release` (`managed-funds.manage`) with `reason` and `rowVersion` → 204. Refused for a record with `IncompleteValuation` or `NoValue`: 400 under the empty `errors` key, `The net asset value of this day is incomplete. State a value or pass the day over.`, or `No price above 0 was worked out for this day. State a value or pass the day over.` The record is `Published` (R24) with the decision `Released`. Nothing is worked out again: the price is the one the record already shows. A stated value that waits on the record is dropped. |
| R30 | **State a value.** `POST /managed-funds/{id}/unit-prices/{date}/stated-value` (`managed-funds.manage`) with `netAssetValue`, `reason` and `rowVersion` → 204. `netAssetValue` is the net asset value of the fund on that day as the person states it, in the base currency: above 0, with at most the decimal places of the base currency (else 400 `errors.NetAssetValue`). The platform works out `statedPrice = Round(netAssetValue ÷ units, priceDecimals, AwayFromZero)` with the `units` and the `priceDecimals` of the record; a price that is not above 0 → 400 `errors.NetAssetValue`. A record on the basis `Launch` takes no stated value: 400 under the empty `errors` key, `No unit is on issue, so no value can be stated.` The record stays `Held` and now carries the **stated value**: the figure, its price, its move, the reason, the person and the time. A second call replaces it. `POST …/stated-value/approve` with `rowVersion` → 204, by a TenantAdmin **other than the one who stated it**: the same person → 400 under the empty `errors` key, `A stated value is approved by a second person.`; no stated value → 400, `No stated value waits for approval.` The record is `Published` at `statedPrice` with the basis `StatedValue` and the decision `StatedValueApproved`, and it keeps both people. No check of R23 is run on a stated value: two people saw the figure and its move. `POST …/stated-value/withdraw` with `rowVersion` → 204, by any holder of `managed-funds.manage`: the stated value is removed and the record stays `Held`. The rule compares two person ids, as every four-eyes rule of the platform does. The fund valuation of the day is not changed: it keeps the figure the platform worked out and its mark ([fund-valuation.md](fund-valuation.md) R20). A stated value is a figure after the fund charges of the day: the platform takes nothing off it, and it changes no accrual row ([fund-charges.md](fund-charges.md) R20; accepted 2026-12-26, landed 2026-12-26). |
| R31 | **Pass the day over.** `POST /managed-funds/{id}/unit-prices/{date}/pass` (`managed-funds.manage`) with `reason` and `rowVersion` → 204. The record becomes `NotPriced` with the decision `PassedOver`: the day has no price and no price row, and it never gets one. It is how a person waits for an input that was missing: the fund valuation of that day is never worked out again ([fund-valuation.md](fund-valuation.md) R15), but the next day's is worked out from the rows of its own day. Whoever waits for the price of a passed day gets the price of a later one; MF4 says which. A stated value that waits on the record is dropped. |
| R32 | **After a decision.** A decision that makes a record `Published` or `NotPriced` is one database transaction under the lock on the fund's row: it writes the record, the price row if any, and moves the fund's `pricedThrough` to the day (R33). It runs on `webapi` and starts no run. The next valuation run takes the fund, and the Accounts that hold its units, up from there. |

### 4.7 In the valuation run

| ID | Rule |
| --- | --- |
| R33 | **Priced through.** A fund with a unit has `pricedThrough`: the last day whose price is **settled**, a date or `null`. The price of a day is settled when the day is not a pricing day, or its record is `Published` or `NotPriced`. When the units are set up, `pricedThrough` takes the fund's `valuedThrough`: a day whose fund valuation was stored before the fund had a unit is never priced. From there the days are settled in order, without a gap: the next day is the day after `pricedThrough`, or the fund's start day when it is `null`. It only moves forward. A fund with a unit always has `pricedThrough` equal to its `valuedThrough`, or one day behind it while a record is `Held`. A fund with no unit has no `pricedThrough` and is valued as [fund-valuation.md](fund-valuation.md) says. A fund with a unit also has `dealtThrough`, the last day whose dealing is done: `pricedThrough`, or the day before it ([fund-dealing.md](fund-dealing.md) R13; accepted 2026-12-26, landed 2026-12-26). |
| R34 | **The order of a run.** A valuation run of a Tenant for through date `D` takes three steps in this order. (1) Every fund account of the Tenant, in `Id` order, through `D` ([valuation-run.md](valuation-run.md) R6). (2) Every managed fund of the Tenant, in `Id` order, through `D`: for each day, in one database transaction under the lock on the fund's row, the fund valuation of the day ([fund-valuation.md](fund-valuation.md) R17) and then, for a fund with a unit, the price of the day: on a day that is not a pricing day `pricedThrough` moves to the day; on a pricing day the record is worked out (R20 to R24) and `pricedThrough` moves when it is `Published`. (3) Every other Account of the Tenant, in `Id` order, through `D`. So the stored valuation of an Account that holds units on a day reads the price row of that day, in the same run. This replaces "in `Id` order" of valuation-run R13 and the two steps of fund-valuation R22. Step 2 gains the dealing step: right after the database transaction that settled the price of the day, and first of all for a fund whose `dealtThrough` is behind ([fund-dealing.md](fund-dealing.md) R13; accepted 2026-12-26, landed 2026-12-26). Inside step 2, after the days and the dealing of a fund, comes the payment of its management fee ([fund-charges.md](fund-charges.md) R24; accepted 2026-12-26, landed 2026-12-26). Last in step 2, after the payment of the fee, comes the income of the fund, for a fund with tax settings in effect ([fund-income.md](fund-income.md) R26; accepted 2026-12-27, landed 2026-12-28). The tax of a quarter is applied inside the dealing step, after the compensations of the day, and the attribution of each day comes last in step 2, after the income of the fund ([fund-tax.md](fund-tax.md) R19, R36; accepted 2026-12-28, landed 2026-12-28). Last of all in step 2, after the attribution, comes the limit step: the fund limit check of each day through `dealtThrough` ([fund-limits.md](fund-limits.md) R13; accepted 2026-12-29, landed 2026-12-29). |
| R35 | **A fund waits for its price.** Day `d` of a fund with a unit is taken only when `pricedThrough` equals `valuedThrough`: when the price of the day before is settled. When it is one day behind, a record is `Held`: nothing is stored for `d` or for a later day, `valuedThrough` stays, and the fund is counted in `fundsWaiting`. The net asset value of a day counts what was dealt at the price of the day before (MF4 adds the lines), so it cannot be worked out before that price is known. A fund that waits is not a failure. This adds a second cause to the waiting of fund-valuation R16. A third date holds the fund: a day is taken only when `valuedThrough`, `pricedThrough` and `dealtThrough` are equal ([fund-dealing.md](fund-dealing.md) R13; accepted 2026-12-26, landed 2026-12-26). |
| R36 | **An Account that holds units waits too.** In step 3, day `d` of an Account is not stored when its valuation of `d` has a line for the unit of a fund whose `pricedThrough` is `null` or before `d`. The Account stops there, as a fund stops at a missing account day: nothing is stored for `d` or for a later day, `valuedThrough` stays, and the run goes on with the next Account. The Account is counted in `accountsWaiting`. The next run takes it up at `d`. An Account that holds no unit on `d` is never held up. The readers of a stored valuation already wait for a missing day ([valuation-run.md](valuation-run.md) R25): the advisory fee accrual, the performance of an account and of a Customer, funds under management and the Customer statement. |
| R37 | **Counts.** The stored run gains three counts: `accountsWaiting` (the Accounts that stopped at R36), `unitPricesPublished` (records that the run made `Published`) and `unitPricesHeld` (records that the run made `Held`). `fundsWaiting` also counts a fund that stopped at R35. A record names the run that worked it out. And two counts more, `instructionsDealt` and `instructionsRejected` ([fund-dealing.md](fund-dealing.md) R22; accepted 2026-12-26, landed 2026-12-26). And `fundChargePayments` ([fund-charges.md](fund-charges.md) R24; accepted 2026-12-26, landed 2026-12-26). And `fundIncomeDays`, `fundIncomeDaysIncomplete` and `fundsIncomeWaiting` ([fund-income.md](fund-income.md) R26; accepted 2026-12-27, landed 2026-12-28). And `fundAttributionDays`, `fundTaxQuartersWorkedOut`, `fundTaxQuartersHeld` and `fundTaxLinesApplied` ([fund-tax.md](fund-tax.md) R26; accepted 2026-12-28, landed 2026-12-28). |
| R38 | **Failure, job and manual run.** A failure while the price of a day is worked out rolls back the day, the fund valuation with it, and is the failure of [fund-valuation.md](fund-valuation.md) R21. A `Held` record and a waiting Account do not fail the daily job. `POST /valuation-runs` runs the three steps; its body and its answer do not change. No job, queue or run record is added. |
| R39 | **Period close.** A close date is at most the day through which the price of every fund is settled: `POST /period-close/changes` with a `closedThrough` on or after the next day to price of a managed fund of the Tenant that has a unit (the day after its `pricedThrough`, or its start day when `pricedThrough` is `null`) → 400 `errors.ClosedThrough`, `The unit price of North Balanced Fund is not settled for 2027-02-11 yet. The period can be closed through 2027-02-10.` With several such funds the message names the one with the earliest day. A reopening is never refused by this rule. A read as of a closed day leaves out a price row stored after the day was closed ([closed-day-market-data.md](closed-day-market-data.md) R4, R5); with this rule the price row of a closed pricing day is always stored before the close, so the value of a closed day does not change when a price is published. This adds a bound to [period-close.md](period-close.md) R7. |
| R40 | **The age limit of a unit price.** For a unit Instrument a price is fresh for day `d` when `d` minus its `AsOfDate` is at most 6 calendar days (`ValuationRules.UnitPriceMaxAgeDays`), in the place of the 4 days of [account-valuation.md](account-valuation.md) R11. A unit price of a day is published two days later, so on a read of today the newest row is older by those two days: with pricing days Monday to Friday, Friday's price is the newest row until Wednesday 13:00 UTC, when it is 5 days old. The rate of a line and the price of every other Instrument keep 4 days. |

### 4.8 Reads

| ID | Rule |
| --- | --- |
| R41 | **Fund item.** The item and the list item of a managed fund ([managed-funds.md](managed-funds.md) R8) gain `unit`: `null` for a fund with no unit, else `{ instrumentId, symbol, launchPrice, pricedThrough, heldDate, lastPrice, unitsOnIssue }`. `heldDate` is the day of the `Held` record, or `null`; a fund has at most one. `lastPrice` is `{ date, price }` of the latest `Published` record, or `null`. `unitsOnIssue` is the figure over every line (R14). `unit` also carries `dealtThrough` and `waitingInstructions`, a count ([fund-dealing.md](fund-dealing.md) R45; accepted 2026-12-26, landed 2026-12-26). And `openPricingErrors`, a count ([fund-pricing-errors.md](fund-pricing-errors.md) R44; accepted 2026-12-27, landed 2026-12-27). |
| R42 | **Unit prices.** `GET /managed-funds/{id}/unit-prices` → list envelope of `{ date, status, basis, currency, price, workedOutPrice, netAssetValue, unitsOnIssue, movePercent, holdReasons }`, newest day first. Optional filters: `status` (one or more names, comma-separated; unknown → 400 `errors.Status`), `from` and `to` (days, inclusive; not a date → 400 `errors.From` / `errors.To`; `from` after `to` → 400 `errors.From`). `page` default 1, `pageSize` default 20, at most 100. A fund with no unit or no record → an empty page. An item also carries `pricingError`: `{ id, status, correctPrice, errorPercent }` of the pricing error that has the day, or `null` ([fund-pricing-errors.md](fund-pricing-errors.md) R44; accepted 2026-12-27, landed 2026-12-27). |
| R43 | **The unit price of a day.** `GET /managed-funds/{id}/unit-prices/{date}` → the item of §8.1: the fields of R42, `managedFundId`, `priceDecimals`, `priceMoveLimitPercent`, `valuationComplete`, `previous` (`{ date, price }` or `null`), `allowed` (the ways out of R28 that the record takes now: `Release`, `StateValue`, `PassOver`; empty unless `Held`), `statedValue` (`{ netAssetValue, price, movePercent, reason, statedBy, statedAt }` or `null`; kept after approval), `decision` (`{ kind, reason, decidedBy, decidedAt }` or `null`), `publishedAt`, `runId`, `workedOutAt` and `rowVersion`. A person is `{ id, name }`. `{date}` not a date → 400 `errors.Date`; no record of that day → 404. The item carries `pricingError` too ([fund-pricing-errors.md](fund-pricing-errors.md) R44; accepted 2026-12-27, landed 2026-12-27). |
| R44 | **The register.** `GET /managed-funds/{id}/unit-register` → `{ managedFundId, date, unitsOnIssue, items, page, pageSize, totalCount }`. `items` has one entry per Account whose units are not 0: `{ accountId, accountName, customerId, customerName, address, units, firstIssuedOn, lastChangedOn }`, sorted by the Customer's name, then the Account's name, then its id. Optional `date` (a day; not a date → 400 `errors.Date`): the register at the end of that day, from the lines dated on or before it; without it, from every line, and `date` is `null`. `customerName` is the Customer's name now. `address` is the address of the Customer's due diligence record as it is now, `{ lines, country, countryName }`, or `null` when the record has none ([due-diligence-records.md](due-diligence-records.md) R11). `firstIssuedOn` is the day of the Account's earliest line and `lastChangedOn` the day of its latest. These are the particulars section 217(1) of the Act names: the name and the address of the holder, the date of issue, the nature of the product (the unit of this fund) and its amount. Every caller who may read the register sees every field. The number of investors of a day, a Customer over every Account, and those at 5% or more are on the fund limit check of the day ([fund-limits.md](fund-limits.md) R11, R31; accepted 2026-12-29, landed 2026-12-29). |
| R45 | **Register lines.** `GET /managed-funds/{id}/unit-register/lines` → list envelope of `{ id, accountId, accountName, customerId, customerName, date, kind, units, recordedAt }`, newest `date` first, then newest `recordedAt`. Optional filters: `accountId`, `from` and `to` on `date`. Empty until MF4. A line also carries `reason`, `dealingInstructionId` and `transactionId` ([fund-dealing.md](fund-dealing.md) R45; accepted 2026-12-26, landed 2026-12-26). A line may have the reason `PricingErrorCompensation`; it then has `dealingInstructionId` `null`. A line also carries `pricingErrorId` ([fund-pricing-errors.md](fund-pricing-errors.md) R44; accepted 2026-12-27, landed 2026-12-27). A line may have the reason `Tax` or `TaxCredit`; it then has `dealingInstructionId` `null`. A line also carries `fundTaxLineId` ([fund-tax.md](fund-tax.md) R42; accepted 2026-12-28, landed 2026-12-28). |
| R46 | **Settings.** `GET /managed-funds/{id}/unit-pricing-settings` → list envelope of every row of the fund, the first row first, then by `effectiveFrom`: `{ id, effectiveFrom, pricingWeekdays, priceDecimals, unitDecimals, priceMoveLimitPercent, state, rowVersion }`, with `effectiveFrom` `null` on the first row and `state` `InEffect` or `Pending`. `GET …/{settingsId}` → the item. A row also carries `cutOffTime`, `minimumApplicationAmount` and `minimumHoldingUnits` ([fund-dealing.md](fund-dealing.md) R4, R45; accepted 2026-12-26, landed 2026-12-26). And `pricingErrorThresholdPercent` and `minimumCompensationAmount` ([fund-pricing-errors.md](fund-pricing-errors.md) R4, R44; accepted 2026-12-27, landed 2026-12-27). |
| R47 | **A read only.** R41 to R46 write nothing, take no lock and take no `Idempotency-Key`. Whoever may read the fund sees every field. |

### 4.9 For later items, and what stays

| ID | Rule |
| --- | --- |
| R48 | **What later items rely on, and add.** MF4 is the first writer of a register line: it adds the reason and the source of a line, deals after a price is `Published`, at that price, with lines dated on the pricing day, and must have dealt before the next pricing day of the fund is priced, since R21 divides by the lines dated before it. MF4 also says what an application does when its day is passed over, what a deposit by reference to a fund account is once the fund has a unit ([managed-funds.md](managed-funds.md) R22), and how a line dated on a day that an Account is already stored for is booked. MF5 adds the fee as a liability of the fund valuation, before the price of the day is worked out. MF7 records a wrong price beside the published one and corrects a line by a line. MF9 cancels units for tax by a line. MF11 reads the return of a fund from its `Published` prices. A later kind of line, of hold reason or of decision changes no record that is already stored. What this rule leaves to MF4 is answered: the reason and the source of a line, the order "price, deal, next day", an instruction whose day is passed over, a deposit by reference, and the booking at the platform time ([fund-dealing.md](fund-dealing.md) R13, R18 to R20, R34; accepted 2026-12-26, landed 2026-12-26). MF5 is answered: the charges of a day are accrued between the assets and the totals, in the database transaction of the day ([fund-charges.md](fund-charges.md) R12, R19, R20; accepted 2026-12-26, landed 2026-12-26). MF7 is answered: a pricing error stores the correct price of a day beside the published one, and a wrong deal is put right by an `Issue` line dated on a later pricing day ([fund-pricing-errors.md](fund-pricing-errors.md) R9 to R11, R25, R27; accepted 2026-12-27, landed 2026-12-27). MF9 is answered: the tax of a quarter cancels and issues units on a later pricing day, and the income of a day is shared by the units on issue at the end of the day before ([fund-tax.md](fund-tax.md) R10, R19 to R23; accepted 2026-12-28, landed 2026-12-28). MF11 is answered: the return of a fund before tax is the change of its published price between two days, and a day with no price reads the last one before it ([fund-update.md](fund-update.md) R9, R10; accepted 2026-12-29, landed 2026-12-29). |
| R49 | **Nothing else changes.** A fund with no unit is valued as before, and a Tenant with no fund sees no route answer differently, except the three new counts on a run item. A unit holding is a holding: funds under management, net worth, the advisory fee, the performance and the reports of a Customer count it at the price row of the unit, as they count any Instrument, and a fund account stays in none of them ([managed-funds.md](managed-funds.md) R35). The custodian reconciliation is the one exception: units are not held at a custodian, so the platform side of a run and its lines leave out every unit Instrument ([in-kind-transfers.md](in-kind-transfers.md) R51, R52); the unit register is their record, and R18 is their check. No domain event is raised and nothing is posted to the ledger by this slice. |

Policies: none new. The reads take `managed-funds.read` and the writes `managed-funds.manage`.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `ManagedFund` | aggregate (existing, MF1) | `LaunchPrice` (`decimal?`) and `PricedThrough` (`DateOnly?`). `HasUnit`, `NextDayToPrice` and `WaitsForPrice` are derived. `SetUpUnit(launchPrice, priceDecimals)`: once, on an Open fund; sets `PricedThrough` to `ValuedThrough` (R4, R33). `MarkPriced(day)`: only to the day after `PricedThrough`, or to `StartDate` when it is `null`, and never past `ValuedThrough` (R33). `MarkValued(day)` (MF2) is refused for a fund with a unit unless `PricedThrough` equals `ValuedThrough` (R35) |
| `Instrument` | aggregate (existing) | `ManagedFundId` (`int?`), set by `CreateUnit(fund, symbol, taxYear)` and never changed: the Tenant, the name and the quote currency are those of the fund. `IsFundUnit`. `Rename`, `Disable` and `Enable` are refused for a unit; `RenameForFund(name)` is the fund's (R5, R6) |
| `UnitPricingSettings` | aggregate (new, `src/Domain/ManagedFunds`) | `TenantId`, `ManagedFundId`, `EffectiveFrom` (`DateOnly?`, `null` on the first row), `PricingWeekdays`, `PriceDecimals`, `UnitDecimals`, `PriceMoveLimitPercent`, `RowVersion`. The four fields a person writes are `UnitPricingTerms`. `First(fund, terms)`, `From(fund, effectiveFrom, terms, today)`, `Change(fund, effectiveFrom, terms, today)`; `IsInEffect(today)`; `On(rows, day)`, the row of a day; `IsPricingDay(day)` (R9 to R11) |
| `PricingWeekdays` | value object (new) | A set of 1 to 7 weekdays. `Contains(day)` |
| `UnitRegisterLine` | entity (new) | `TenantId`, `ManagedFundId`, `AccountId`, `Date`, `Kind`, `Units`, `RecordedAt`. `Issue(...)` and `Cancel(...)` hold R13 and R15; no method changes one. `long` id, no audit columns |
| `UnitRegisterLineKind` | enum (new) | `Issue = 0`, `Cancellation = 1` |
| `UnitRegister` | static (new) | `UnitsOn(lines, day?)` per Account and `OnIssue(lines, day?)` in all (R14); `Differences(registerUnits, holdingQuantities)` (R18). No I/O |
| `UnitPrice` | aggregate (new) | `TenantId`, `ManagedFundId`, `Date`, `Status`, `Basis`, `FundValuationId`, `UnitPricingSettingsId`, `PriceDecimals`, `UnitsOnIssue`, `NetAssetValue`, `WorkedOutPrice?`, `PreviousPrice?`, `PreviousPriceDate?`, `HoldReasons`, `Price?`, `PublishedAt?`, the stated value (figure, price, reason, person, time), the decision (kind, reason, person, time), `ValuationRunId`, `WorkedOutAt`, `RowVersion`. `WorkOut(...)` builds it `Published` or `Held` (R22 to R24); `Release(fund, ...)`, `StateValue(...)`, `ApproveStatedValue(by, at)`, `WithdrawStatedValue()`, `PassOver(...)` hold R28 to R31. Nothing changes a record that is `Published` or `NotPriced` |
| `UnitPriceStatus` | enum (new) | `Held = 0`, `Published = 1`, `NotPriced = 2` |
| `UnitPriceBasis` | enum (new) | `Launch = 0`, `NetAssetValue = 1`, `StatedValue = 2` |
| `UnitPriceHoldReasons` | flags enum (new) | `IncompleteValuation = 1`, `NoValue = 2`, `PriceMove = 4`, `RegisterDiffers = 8` |
| `UnitPriceDecisionKind` | enum (new) | `Released = 0`, `StatedValueApproved = 1`, `PassedOver = 2` |
| `UnitPriceWayOut` | enum (new) | `Release`, `StateValue`, `PassOver`: what `UnitPrice.Allowed` lists for a held record (R28). Not stored |
| `UnitPriceRules` | static (new) | `Price(netAssetValue, units, decimals)`; `MovePercent(price, previous)`; `ExceedsMoveLimit(price, previous, limitPercent)`, which multiplies and never divides; `HoldReasons(...)` (R22, R23). No I/O |
| `ValuationRules` | static (existing) | `UnitPriceMaxAgeDays = 6` (R40) |
| `ValuationRun` | aggregate (existing) | Three counts more (R37) |
| `Tenant` | aggregate (existing) | `ChangeCloseDate(...)` takes the earliest `UnsettledUnitPrice` (a fund's name and a day), or none (R39) |

```text
one fund with a unit, run through D  (D <= LastFinalDay(today))
  for d = (ValuedThrough + 1, or StartDate) .. D:
      PricedThrough == ValuedThrough ?            no -> stop: the fund waits for a held price   (R35)
      one database transaction under the lock on the fund row:                                 (R34)
          the fund valuation of d                                              (fund-valuation R16, R17)
          d is not a pricing day ?                 -> MarkPriced(d)                             (R12, R33)
          else: units = units on issue at the end of d - 1                                     (R21)
                UnitPrice.WorkOut(valuation, units, settings of d, previous, register check)   (R22, R23)
                Published -> insert the price row of the unit Instrument, MarkPriced(d)        (R24)
                Held      -> the record only; PricedThrough stays at d - 1                     (R25)
      failure -> roll back d, log, stop this fund                              (fund-valuation R21)
```

Invariants:

- A fund has at most one unit Instrument, and an Instrument is the unit of at most one fund, of its own Tenant. A unit Instrument is quoted in the base currency of its fund.
- A fund has a launch price if and only if it has a unit.
- A fund has exactly one settings row with no `EffectiveFrom` once it has a unit, and at most one row per `EffectiveFrom`.
- A `(fund, day)` has at most one unit price. A day that is not a pricing day has none.
- A fund has at most one `Held` unit price, and it is of the day after `PricedThrough`.
- `PricedThrough` is `ValuedThrough`, or the day before it.
- A unit price has a `Price` if and only if it is `Published`. A `Published` unit price has exactly one price row of the unit Instrument, of its day, with its price and the source `UnitPrice`; no other price row of a unit Instrument exists.
- A `Published` or `NotPriced` unit price is never changed. A price row of a unit Instrument is never changed.
- The person who approved a stated value is not the person who stated it.
- A register line is never changed. The units of an Account are never below 0 at the end of a day. A line is not dated before the latest pricing day of its fund that has a unit price.
- A register line names a Custodial account of a Customer of the fund's Tenant.

Domain events:

- None. A price is read where prices are, and MF4 says how dealing follows a publication.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `ManagedFunds` | alter. Add `LaunchPrice decimal(18,8) NULL`, `PricedThrough date NULL` | CHECK `LaunchPrice IS NULL OR LaunchPrice > 0`. CHECK `PricedThrough IS NULL OR LaunchPrice IS NOT NULL` |
| `Instruments` | alter. Add `ManagedFundId int NULL` | FK `(TenantId, ManagedFundId)` → `ManagedFunds (TenantId, Id)`. Unique filtered `(ManagedFundId) WHERE ManagedFundId IS NOT NULL` |
| `ValuationRuns` | alter. Add `AccountsWaiting`, `UnitPricesPublished`, `UnitPricesHeld`, each `int NOT NULL DEFAULT 0` | CHECK each `≥ 0` |
| `UnitPricingSettings` | add (columns below) | PK `Id`. UQ `PublicId`. UQ `(TenantId, Id)`. FK `(TenantId, ManagedFundId)` → `ManagedFunds`. Unique filtered `(ManagedFundId, EffectiveFrom) WHERE EffectiveFrom IS NOT NULL`; unique filtered `(ManagedFundId) WHERE EffectiveFrom IS NULL` Two columns more, `PricingErrorThresholdPercent` and `MinimumCompensationAmount`, each with a default ([fund-pricing-errors.md](fund-pricing-errors.md) §6; accepted 2026-12-27, landed 2026-12-27). |
| `UnitRegisterLines` | add (columns below) | PK `Id`. UQ `PublicId`. FK `(TenantId, ManagedFundId)` → `ManagedFunds`, `(TenantId, AccountId)` → `Accounts`. Index `(ManagedFundId, EffectiveDate)` INCLUDE `(AccountId, Kind, Units)`; index `(TenantId, AccountId)` |
| `UnitPrices` | add (columns below) | PK `Id`. UQ `PublicId`. UQ `(ManagedFundId, PriceDate)`. UQ `(TenantId, Id)`. FK `(TenantId, ManagedFundId)` → `ManagedFunds`, `(TenantId, FundValuationId)` → `FundValuations (TenantId, Id)`, `(TenantId, UnitPricingSettingsId)` → `UnitPricingSettings`, `(TenantId, ValuationRunId)` → `ValuationRuns`, `(TenantId, StatedByUserId)` and `(TenantId, DecidedByUserId)` → `Users (TenantId, Id)`. Unique filtered `(ManagedFundId) WHERE Status = 0`. Index `(TenantId, Status)` |

`UnitPricingSettings`:

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | int identity | no | |
| PublicId | uniqueidentifier | no | |
| TenantId | int | no | Tenant query filter |
| ManagedFundId | int | no | |
| EffectiveFrom | date | yes | `NULL` on the first row of a fund |
| PricingWeekdays | int | no | A bit per weekday, Monday = 1 to Sunday = 64. CHECK 1–127 |
| PriceDecimals | int | no | CHECK 0–8 |
| UnitDecimals | int | no | CHECK 0–8 |
| PriceMoveLimitPercent | decimal(5,2) | no | CHECK `> 0 AND ≤ 100` |
| RowVersion, audit | | | |

`UnitRegisterLines`:

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | bigint identity | no | |
| PublicId | uniqueidentifier | no | |
| TenantId | int | no | Tenant query filter |
| ManagedFundId | int | no | |
| AccountId | int | no | A Custodial account of a Customer (held in Domain and Application) |
| EffectiveDate | date | no | The day the line takes effect |
| Kind | int | no | `UnitRegisterLineKind`, CHECK 0–1 |
| Units | decimal(18,8) | no | CHECK `> 0` |
| RecordedAt | datetimeoffset | no | Platform time |

`UnitPrices`:

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | int identity | no | |
| PublicId | uniqueidentifier | no | |
| TenantId | int | no | Tenant query filter |
| ManagedFundId | int | no | |
| PriceDate | date | no | A pricing day |
| Status | int | no | `UnitPriceStatus`, CHECK 0–2 |
| Basis | int | no | `UnitPriceBasis`, CHECK 0–2 |
| FundValuationId | bigint | no | The fund valuation of the day |
| UnitPricingSettingsId | int | no | The settings row of the day |
| PriceDecimals | int | no | Copied from the settings row; CHECK 0–8 |
| UnitsOnIssue | decimal(18,8) | no | At the end of the day before. CHECK `≥ 0` |
| NetAssetValue | decimal(18,4) | no | As stored on the fund valuation |
| WorkedOutPrice | decimal(18,8) | yes | `NULL` on the basis `Launch` worked out by the run |
| PreviousPrice, PreviousPriceDate | decimal(18,8), date | yes | Both set or both null (CHECK) |
| HoldReasons | int | no | `UnitPriceHoldReasons`, CHECK 0–15. CHECK `Status <> 0 OR HoldReasons > 0` |
| Price | decimal(18,8) | yes | CHECK `(Status = 1 AND Price > 0) OR (Status <> 1 AND Price IS NULL)` |
| PublishedAt | datetimeoffset | yes | Set if and only if `Status = 1` (CHECK) |
| StatedNetAssetValue, StatedPrice | decimal(18,4), decimal(18,8) | yes | With `StatedByUserId`, `StatedAt` and `StatedReason nvarchar(500)`: all five set or all five null (CHECK) |
| DecisionKind | int | yes | `UnitPriceDecisionKind`, CHECK 0–2. With `DecidedByUserId`, `DecidedAt` and `DecisionReason nvarchar(500)`: all four set or all four null (CHECK) |
| ValuationRunId | int | no | The run that worked it out |
| WorkedOutAt | datetimeoffset | no | Platform time |
| RowVersion, audit | | | |

Two more CHECKs on `UnitPrices`: `Basis <> 2 OR (Status = 1 AND DecisionKind = 1)`; `DecisionKind <> 1 OR StatedByUserId <> DecidedByUserId`.

`InstrumentPrices` does not change. A row of a unit Instrument has `Source` = `UnitPrice`.

Every FK is RESTRICT. No back-fill: no fund has a unit before this script, `LaunchPrice` and `PricedThrough` start `null`, no Instrument has a fund, and the three new counts of an existing run are 0. These are held by the domain and the application, since they span rows or need a read: that a unit Instrument is quoted in the base currency of its fund; that a register line names a Custodial account of a Customer; that the units of an Account are never below 0; that a line is not dated before the latest priced day; that a `Published` unit price has its one price row.

Size: one `UnitPrices` row per fund and pricing day, about 260 a year; a handful of settings rows per fund; one register line per issue or cancellation.

Script: `database/schema/0106_fund_units.sql`.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `SetUpFundUnit` (new) | Instrument PublicId | R1, R4, R5, R8, R9 |
| Command | `AddUnitPricingSettings`, `ChangeUnitPricingSettings`, `DeleteUnitPricingSettings` (new) | PublicId, none | R1, R9 to R11 |
| Query | `GetUnitPricingSettings`, `GetUnitPricingSettingsById` (new) | list envelope, item | R1, R46 |
| Service | `PriceFundDay` (new): the price of one fund and day, inside the transaction of the fund valuation | the record | R20 to R25, R33 |
| Service | `StoreFundValuations` (existing, MF2) | | R34, R35 |
| Service | `StoreAccountValuations`, `RunValuations` and the daily job (existing) | | R34, R36 to R38 |
| Command | `ReleaseUnitPrice`, `StateUnitPriceValue`, `ApproveUnitPriceStatedValue`, `WithdrawUnitPriceStatedValue`, `PassOverUnitPrice` (new) | none | R1, R28 to R32 |
| Query | `GetUnitPrices`, `GetUnitPriceByDate` (new) | list envelope, item | R1, R42, R43 |
| Service | `CheckUnitRegister` (new): the differences of one fund, or of every fund of a Tenant, read in a database transaction of its own | the differences | R18 |
| Query | `GetUnitRegister`, `GetUnitRegisterLines` (new) | envelope | R1, R44, R45 |
| Query | `GetLedgerCheck` (existing) | | R19 |
| Query | `GetManagedFunds`, `GetManagedFundById` (existing, MF1) | | R41 |
| Command | `ChangeManagedFund` (existing, MF1) | | R5: the unit Instrument follows the name |
| Command | `ChangeCloseDate` (existing) | | R39 |
| Service | The flows of R6, the price jobs of R7, `ReconcileSafekeepingAccount` (existing) | | R6, R7, R49 |

The feature folder is `src/Application/ManagedFunds/`, with the price and the register under `Units/`.

Where each rule lives:

| Rule | Where |
| --- | --- |
| The price, the move and the hold reasons (R22, R23) | `UnitPriceRules` and `UnitPrice.WorkOut` in Domain. The Application reads the fund valuation, the lines, the settings and the previous record and passes them in |
| What may happen to a held record, and the second person (R28 to R31) | `UnitPrice` in Domain |
| In order, without a gap, at most one held (R33, R35) | `ManagedFund.MarkPriced` and `MarkValued`, the lock on the fund row, and the filtered unique index |
| A line, the units on issue and the difference (R13 to R15, R18) | `UnitRegisterLine` and `UnitRegister` in Domain; `CheckUnitRegister` reads both sides |
| A unit Instrument is refused (R6) | `Instrument.IsFundUnit`, asked in one Application guard that every flow of the table calls. No flow tests the symbol |
| The price jobs leave a unit out (R7) | The one query that lists the Instruments a price job serves |
| The order of a run (R34) | `RunValuations`. No other caller values a fund or prices a day |
| An Account waits for a price (R36) | `StoreAccountValuations`, after it worked out the valuation of the day and before it stores it |
| The bound on a close date (R39) | `Tenant.ChangeCloseDate`, beside the last final day; the handler of `ChangeCloseDate` reads the earliest unsettled price under the lock on the Tenant |
| The age limit of a unit price (R40) | `ValuationRules`, asked by `AccountValuation.Compute` with the line's Instrument |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| POST | `/managed-funds/{id}/unit` | `managed-funds.manage` | 201 `{ "id" }` | 400 / 401 / 403 / 404 / 409 |
| GET, POST | `/managed-funds/{id}/unit-pricing-settings` | `managed-funds.read`; `managed-funds.manage` | 200 envelope; 201 `{ "id" }` | 400 / 401 / 403 / 404 |
| GET, PUT, DELETE | `/managed-funds/{id}/unit-pricing-settings/{settingsId}` | `managed-funds.read`; `managed-funds.manage` | 200 item; 204; 204 | 400 / 401 / 403 / 404 / 409 |
| GET | `/managed-funds/{id}/unit-prices` | `managed-funds.read` | 200 envelope | 400 / 401 / 403 / 404 |
| GET | `/managed-funds/{id}/unit-prices/{date}` | `managed-funds.read` | 200 item | 400 / 401 / 403 / 404 |
| POST | `/managed-funds/{id}/unit-prices/{date}/release`, `…/pass` | `managed-funds.manage` | 204 | 400 / 401 / 403 / 404 / 409 |
| POST | `/managed-funds/{id}/unit-prices/{date}/stated-value`, `…/stated-value/approve`, `…/stated-value/withdraw` | `managed-funds.manage` | 204 | 400 / 401 / 403 / 404 / 409 |
| GET | `/managed-funds/{id}/unit-register` | `managed-funds.read` | 200 envelope | 400 / 401 / 403 / 404 |
| GET | `/managed-funds/{id}/unit-register/lines` | `managed-funds.read` | 200 envelope | 400 / 401 / 403 / 404 |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20 max 100.

No route writes a price row or a register line. `GET /instruments/{id}/prices` lists the published prices of a unit Instrument as it lists any ([market-data-history.md](market-data-history.md) R19). Neither BFF proxies `/managed-funds` (MF6).

### 8.1 Bodies

Set up the units, `POST /managed-funds/{id}/unit`:

```json
{
  "symbol": "NBF",
  "launchPrice": 1.0000,
  "pricingWeekdays": ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday"],
  "priceDecimals": 4,
  "unitDecimals": 4,
  "priceMoveLimitPercent": 5.00,
  "rowVersion": "<base64>"
}
```

A row of pricing settings, `POST /managed-funds/{id}/unit-pricing-settings`: `{ "effectiveFrom": "2027-07-01", "pricingWeekdays": [...], "priceDecimals": 4, "unitDecimals": 4, "priceMoveLimitPercent": 3.00 }`.

The fund item of [managed-funds.md](managed-funds.md) §8.1, the field that is new, on 2027-02-15 at 12:00 (§1.1):

```json
{
  "unit": {
    "instrumentId": "<instrument publicId>",
    "symbol": "NBF",
    "launchPrice": 1.0000,
    "pricedThrough": "2027-02-11",
    "heldDate": null,
    "lastPrice": { "date": "2027-02-11", "price": 1.0126 },
    "unitsOnIssue": 1000000.0000
  }
}
```

The unit price of a day, `GET /managed-funds/{id}/unit-prices/2027-02-11`, after the stated value and before its approval:

```json
{
  "managedFundId": "5d0c1b7e-3a52-4f0e-9c1d-7b2e4a6f8c10",
  "date": "2027-02-11",
  "status": "Held",
  "basis": "NetAssetValue",
  "currency": "NZD",
  "priceDecimals": 4,
  "unitsOnIssue": 1000000.0000,
  "netAssetValue": 1006746.14,
  "valuationComplete": false,
  "workedOutPrice": 1.0067,
  "previous": { "date": "2027-02-10", "price": 1.0251 },
  "movePercent": -1.79,
  "priceMoveLimitPercent": 5.00,
  "holdReasons": ["IncompleteValuation"],
  "allowed": ["StateValue", "PassOver"],
  "statedValue": {
    "netAssetValue": 1012560.34,
    "price": 1.0126,
    "movePercent": -1.22,
    "reason": "NEWCO.SIM: 100 shares at 35.00 USD, the price of the broker's contract note of 11 February",
    "statedBy": { "id": "<user publicId>", "name": "Alex Admin" },
    "statedAt": "2027-02-15T09:20:11Z"
  },
  "price": null,
  "publishedAt": null,
  "decision": null,
  "runId": "<valuation run publicId>",
  "workedOutAt": "2027-02-13T13:00:52Z",
  "rowVersion": "<base64>"
}
```

After the approval: `"status": "Published"`, `"basis": "StatedValue"`, `"price": 1.0126`, `"movePercent": -1.22`, `"allowed": []`, `"publishedAt": "2027-02-15T10:30:04Z"` and `"decision": { "kind": "StatedValueApproved", "reason": "NEWCO.SIM: …", "decidedBy": { "id": "<user publicId>", "name": "Blair Admin" }, "decidedAt": "2027-02-15T10:30:04Z" }`. `workedOutPrice`, `netAssetValue` and `holdReasons` stay as they were worked out. On a `Published` record `movePercent` is the move of `price`; on any other it is the move of `workedOutPrice`.

Release or pass, `POST …/unit-prices/{date}/release` and `…/pass`: `{ "reason": "…", "rowVersion": "<base64>" }`. State a value: `{ "netAssetValue": 1012560.34, "reason": "…", "rowVersion": "<base64>" }`. Approve and withdraw: `{ "rowVersion": "<base64>" }`.

The register, `GET /managed-funds/{id}/unit-register?date=2027-02-12`:

```json
{
  "managedFundId": "5d0c1b7e-3a52-4f0e-9c1d-7b2e4a6f8c10",
  "date": "2027-02-12",
  "unitsOnIssue": 1000000.0000,
  "items": [
    {
      "accountId": "<account publicId>",
      "accountName": "Jordan custodial NZD",
      "customerId": "<user publicId>",
      "customerName": "Jordan Lee",
      "address": { "lines": ["12 Example Street", "Wellington 6011"], "country": "NZ", "countryName": "New Zealand" },
      "units": 40000.0000,
      "firstIssuedOn": "2027-02-01",
      "lastChangedOn": "2027-02-01"
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 25
}
```

The run item of [valuation-run.md](valuation-run.md) R22, the fields that are new, for the run of 2027-02-13 (§1.1): `"accountsWaiting": 25, "unitPricesPublished": 0, "unitPricesHeld": 1`.

The ledger check item, the fields that are new: `"unitRegisters": []` and `"checked": { "holdings": 412, "accounts": 96, "unitRegisters": 1 }`.

### 8.2 Errors

One problem code is added to [api-design.md](../api-design.md) §4.2: `unit_pricing_settings_in_effect`, 409, `The pricing settings row has reached its first day, so it cannot be changed or deleted. Add a new row from a later date instead.` Every other refusal is ordinary validation (400 with `errors`).

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| An Adviser or a Customer on a route under `/managed-funds` | 403 |
| A ComplianceOfficer or a SystemAdmin on a write | 403 |
| A caller of a disabled Tenant | 403 |
| A fund of another Tenant; an unknown fund; an unknown settings row | 404, not 403 |
| `{date}` not a date | 400 `errors.Date` |
| No unit price of that day: not a pricing day, not worked out yet, or a fund with no unit | 404 |
| Set up the units of a Closed fund, or of a fund that has a unit | 400 under the empty `errors` key |
| A symbol that is taken, badly shaped, or ends with the suffix of a market data connection | 400 `errors.Symbol` |
| A launch price that is not above 0, or has too many decimals | 400 `errors.LaunchPrice` |
| A settings field outside its shape; an `effectiveFrom` that is not after today, or is taken; `priceDecimals` at which the launch price rounds to 0 | 400 `errors` at the field |
| A change or a delete of a settings row in effect | 409 `unit_pricing_settings_in_effect` |
| A decision on a record that is not `Held` | 400 under the empty `errors` key |
| A release of a record with `IncompleteValuation` or `NoValue` | 400 under the empty `errors` key |
| A stated value whose figure is badly shaped, or whose price is not above 0 | 400 `errors.NetAssetValue` |
| A stated value on a record of the basis `Launch` | 400 under the empty `errors` key |
| An approval by the person who stated the value; an approval or a withdrawal with no stated value | 400 under the empty `errors` key |
| A missing `rowVersion`; a stale one | 400; 409 `stale_row_version` |
| A flow of R6 that names a unit Instrument | 400 at the key of its row |
| A close date past a day whose unit price is not settled | 400 `errors.ClosedThrough` |

Cross-tenant or wrong-collection id → **404**, not 403.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

The unit prices, the register, the settings and a held price to settle are [adviser-portal-managed-funds.md](../adviser-portal/adviser-portal-managed-funds.md); a unit on the Instruments pages and the unit registers in the Back Office are [back-office-managed-funds.md](../backoffice/back-office-managed-funds.md); the price a Customer reads is [customer-portal-fund-units.md](../customer-portal/customer-portal-fund-units.md). All three accepted and landed 2026-12-27. `pricingError` on a unit price, `openPricingErrors` and the two fields more of a row of pricing settings are drawn by [adviser-portal-fund-pricing-errors.md](../adviser-portal/adviser-portal-fund-pricing-errors.md) (accepted and landed 2026-12-29). What follows is what this slice did.

None in this slice. The page of a fund with its price history, its register and a held price to release is MF6 (roadmap MF6). The routes of this slice are called from Scalar and from tests.

Pages that exist show a unit Instrument because it is an Instrument: the catalog of the Adviser Portal lists it, and its forms for an order, a hand entry or a target line get the refusals of R6 as they get any 400. The Back Office page of a valuation run and the ledger check pages of both portals ignore the new fields until MF6.

### 9.1 Seeds and hosting

- No change to `webapi --seed-demo`, `TestSeed`, the Development smoke seed or the rich seed. No seeded Tenant has a fund ([managed-funds.md](managed-funds.md) §9.1), so no seeded catalog has a unit and no seeded run prices one. MF6 seeds a fund with its pages.
- The script of §6 runs with the schema applicator on the next start of `webapi` or `worker`.
- No setting of a host, no AppHost resource, no secret, no job and no queue. The daily job `valuation-run` at 13:00 UTC does the new step. `webapi` reads the configured market data connections for the symbol check of R5, as it does for `marketDataConnection` ([simulated-instruments.md](simulated-instruments.md) R1). The simulator does not change.

---

## 10. Tests

The tests are the executable form of §4; §13 says where each part is tested. The feature partition is `ManagedFunds`. The slice changes the valuation run, the ledger check, period close, the Instrument and the flows of R6, so their partitions run with it. The new functional fixtures are `[Parallelizable]`. There is no test of the simulator or of a portal: neither changes.

No flow of this slice writes a register line or puts a unit into an Account (R17). The tests arrange both: a line through `UnitRegisterLine.Issue`, and the holding of a unit by a security leg that the fixture writes, as the tests of the valuation run arrange a Custodial ledger. The example of §1.1 is in the future and no run values a day that is not final, so its prices are proved to the fourth decimal in the domain tests, and the functional tests use past days.

---

## 11. Locked in this spec

No new ADR. [ADR 0010](../adr/0010-instrument-catalog.md) keeps the price off the Instrument row and behind `IMarketData`; it gets a dated amendment for an Instrument that the platform creates and prices. [ADR 0022](../adr/0022-derived-cost-restated-in-place.md) rule 14 keeps a stored result of the past as written.

| Item | Lock |
| --- | --- |
| The unit | One Instrument per fund, linked to it, quoted in the base currency, created by the platform when the units are set up |
| Its price | Worked out by the platform only; a price row with the source `UnitPrice`, final when written |
| Settings | Dated rows of four fields; a row in effect is never changed |
| Pricing day | A day of the fund whose weekday is in the settings; no list of holidays |
| Register | Lines of kind `Issue` and `Cancellation` per Account and day, never changed; no writer in this slice |
| The formula | The net asset value of the day ÷ the units on issue at the end of the day before, rounded half away from zero; the launch price with no unit on issue |
| Held | Four hold reasons; no price row; the fund and the Accounts that hold its units wait |
| Ways out | Release as worked out; a stated net asset value with a second person; pass the day over |
| Never changed | A `Published` or `NotPriced` record, a price row of a unit, a register line |
| The run | Fund accounts, then the funds with their prices, then the other Accounts; three counts more |
| Period close | Not past a day whose unit price is not settled |
| Age limit | 6 days for a price row of a unit Instrument |
| Who | The reads take `managed-funds.read`, the writes `managed-funds.manage` |
| Script | One: three tables, two columns on `ManagedFunds`, one on `Instruments`, three on `ValuationRuns` |
| Problem code | `unit_pricing_settings_in_effect` |
| Permissions, events, ports, jobs, pages, seeds | None |

### What was read for this spec

Read on 2026-12-25, from the local copies in `laws/` (roadmap §11, S3, S4, S6, S12, S13). The platform administers and the firm manages (roadmap P1): the pricing methodology of a fund is the firm's governing document, and nothing below makes the platform's arithmetic that methodology.

| What this spec does | What was read |
| --- | --- |
| A register of who holds how many units, with the name, the address, the date and the amount (R13, R44) | Financial Markets Conduct Act 2013, section 217(1), again and in full: a register contains, for every product entered in it, "the name and address of the holder", "the date on which the product was issued or transferred to the holder", "the nature of the product" and "the amount of the product (if any)". Section 216: a register "must be kept in New Zealand" and may "be an electronic register". Section 217(2): "No notice of any trust ... may be entered on a register". Sections 215, 218 and 219 again |
| No report for the auditor of a register (§2) | Financial Markets Conduct Regulations 2014, regulations 107 to 109: the register of managed investment products is audited "every year within 4 months after the balance date of the registered scheme", and the audit determines whether the register "in all material respects, correctly contains the information referred to in section 217 of the Act". The audit is the auditor's; R18 is a check of the platform's own two records |
| The price is worked out by a stated formula, from stated inputs, and shown with them (R21, R22, R43) | Section 135(1)(d) of the Act, as the roadmap quotes it: the governing document provides for "the methodology ... applying to valuations of assets of the scheme and pricing of interests". The Financial Markets Authority's "Licensing Application Guide, Part B3", version 5, March 2024, page 26, the minimum standards for pricing: "Your pricing methodology is transparent, consistently applied and regularly reviewed" (1); "There is clear ownership of each input/output to the pricing system" (3) |
| Checks before a price is published, and a held price (R23, R25) | The same page: "Pricing errors (and processes that could lead to errors) are promptly identified and amended" (4); "You have a process to ensure accuracy of data used for pricing including cross checking if necessary" (7). International Organization of Securities Commissions, "Principles for the Valuation of Collective Investment Schemes", May 2013, principle 5: "policies and procedures in place that seek to detect, prevent, and correct pricing errors". Neither names a tolerance for a move, and none was found |
| No old price is carried forward (R27) | The Financial Markets Authority's information sheet "MIS manager valuation and pricing practices", December 2018: "We were not satisfied that stale pricing has been fully addressed by all MIS managers", and policies should cover "escalating a pricing decision where prices seem to be stale" |
| A stated value has a reason, a method the reason names, and a second person (R30) | IOSCO principle 4, on a price override: the policies describe "Documenting the reason for the price override", "Ensuring an appropriate review of price overrides by an independent party" and "Describing the method for determining the appropriate price". Page 25 of the licensing guide (read for MF2): values are "authorised before being used in pricing" |
| A price is not known when the day ends (R20) | IOSCO principle 9: "The purchase and redemption of CIS interests generally should not be effected at historic NAV", with its text on forward pricing and cut-off times. MF4 writes the cut-off; this slice makes the price of a day exist only after the day |
| A fund is valued on every day it could deal (R12) | IOSCO principle 10: "A CIS's portfolio should be valued on any day that CIS units are purchased or redeemed". A fund valuation exists for every calendar day, so every pricing day has one |
| The Customer will read the price at no cost (R24; MF6) | IOSCO principle 11: "A CIS's NAV should be available to investors at no fee." Noted for MF6; no Customer reads a route of this slice |
| A published price is not changed (R26) | Section 168 of the Act and regulations 97 to 99, as the roadmap summarises them: an error in a price is corrected, reported and compensated. Not read again; MF7 reads them |

Not read for this spec: sections 220 to 227 of the Act (the notice of a register to the Registrar, its public inspection and the limits on the use of its information); regulation 110 (a collective audit by a registrar entity); the regulations made under section 217(1)(f) and (1A), if any, on other particulars of a register; the pages of the licensing guide other than 25 and 26; the feedback statement of the IOSCO report. No amendment made after the versions of the local copies was checked.

Nothing read gives a number for a move that should be looked at, the decimals of a price, or the days a fund is priced. R9 gives starting values, and each is the platform's choice.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty-nine were confirmed as recommended on 2026-12-25, with the acceptance. Points 1 to 4 are answers of the roadmap's §8, confirmed with them: Q1, Q8 and Q10 as the roadmap has them, and Q12 for a price. Point 6 is the setting that Q7 left to this item.

1. **A unit is a holding of an Instrument, and the register is a list of its own** (R3, R13, R18; roadmap Q1). Recommended: as the roadmap. Holdings, valuation, net worth, the statement and the return of an account need no second path. Alternative: a new kind of holding with a table of its own, read by every one of those again.
2. **A price to 4 decimals and units to 4 decimals, as settings, and a price rounded half away from zero** (R9, R22; roadmap Q8). Recommended: as the roadmap, which leaves the rounding of the price itself open; the nearest value favours nobody. The rounding of an application and of a redemption is MF4's. Alternative: a price rounded down, which favours those who stay when units are issued and those who leave when they are cancelled.
3. **A price that cannot be trusted is held, and the platform carries no old price forward** (R23, R25, R27; roadmap Q10). Recommended: as the roadmap. Alternative: the last price stands until a new one is published, the stale price the regulator found (§11, what was read).
4. **A late booking or a ledger replay changes no price** (R26; roadmap Q12, the half that is about a price). Recommended: as the roadmap. Whether a past day would now price differently is asked in MF7.
5. **The word is "pricing day", not "valuation day"** (R12; roadmap Q7, Q24). Recommended: pricing day. The glossary already has *valuation day* for the UTC date of any valuation, and period close and the valuation of an Account use it; [fund-valuation.md](fund-valuation.md) R4 and the roadmap used it for a fund's days by mistake. Both were corrected when this spec was accepted. Alternative: keep "valuation day" for a fund and rename the older term.
6. **The pricing days are weekdays in a dated setting, Monday to Friday at the start, with no list of holidays** (R9, R12; roadmap Q7). Recommended: as the roadmap, moved here by MF2. Alternative: every calendar day, which prices a weekend at Friday's closes and adds two dealing days a week that the fund's markets are shut on.
7. **The unit Instrument is marked by its fund, not by a symbol suffix** (R3, R5, R6). Recommended: a link from the Instrument to its fund. A market data connection serves by suffix because the party is configured; a unit belongs to one fund of one Tenant, and a rename must not change who prices it. Alternative: a reserved suffix such as `.UNIT`, with a check on every symbol of the catalog.
8. **The units are set up in a step of their own, once** (R4, R8). Recommended: `POST /managed-funds/{id}/unit`, after the fund is opened. A fund opened before this slice lands has no unit, so the step is needed anyway, and the symbol and the launch price are then never changed. Alternative A: two more required fields on `POST /managed-funds`. Alternative B: the symbol and the launch price may be changed until the first price is stored.
9. **A day whose fund valuation was stored before the fund had a unit is never priced** (R33). Recommended: prices start with the first day that is valued after the set-up. Alternative: a back-fill of prices from the start day, which would publish prices for days long past.
10. **The price of a day divides by the units on issue at the end of the day before** (R21). Recommended: a line dated `d` was dealt at the price of `d`, so its units and its money count from `d + 1` (roadmap MF4, "Also decide"). It fixes how MF4, MF7 and MF9 date a line. Alternative: the units at the end of the day, with the money of the day's dealing added to the net asset value of the same day.
11. **With no unit on issue the price is the launch price** (R22). Recommended: nothing can be divided, and nobody holds a unit that the price could wrong. It also holds after every unit was redeemed: the next person comes in at the launch price again. Alternative: the last published price, which is a price carried forward.
12. **The register has its table now and no writer** (R13, R17). Recommended: the price needs the units on issue, and the check needs the register, so both are built and tested here against arranged lines. A line has no reason and no source until MF4. Alternative: the register comes with MF4, and this slice prices at the launch price only, with the division untested.
13. **Four hold reasons, and a move limit of 5% at the start** (R9, R23). Recommended: an incomplete valuation, no value, a move beyond the limit, a register that differs. 5% is a start for a fund of listed shares; nothing read gives a number. Alternative: the two reasons the roadmap names, without `NoValue` and `RegisterDiffers`; or a limit with no starting value, which a TenantAdmin must set before the first price.
14. **One person releases a price as worked out, and not an incomplete one** (R28, R29). Recommended: the figure is the platform's and the person adds a reason; a figure the platform knows to be partial cannot be released as it is. Alternative: a second person for every release.
15. **A stated value is the net asset value of the day as one figure, and a second TenantAdmin approves it** (R30; fund-valuation §11 point 10). Recommended: one figure with a reason that says how it was reached, which is what the principle on a price override asks to be documented and reviewed. The fund valuation keeps the platform's figure. Alternative A: a value per holding that the platform could not value, written into the fund valuation, which MF2 stores once. Alternative B: one person.
16. **A day can be passed over** (R31). Recommended: it is the only way to wait for a missing input, since an incomplete fund valuation is never worked out again. Alternative: none; without it a fund with a missing price row can only be priced at a stated value.
17. **A fund waits at a held price** (R35). Recommended: from MF4 on the net asset value of a day counts what was dealt at the price of the day before, so the order is fixed now and not changed later. Alternative: the fund valuations run on and only the prices stop, which MF4 would have to undo.
18. **The run values the fund accounts, then the funds and their prices, then the other Accounts, and an Account that holds units waits for a held price** (R34, R36; roadmap MF3 "Also decide"). Recommended: as the roadmap, so that the stored valuation of a unit holder uses the price of its own day. The wait reaches the advisory fee, the performance and the statement of those Accounts until a person settles the price. Alternative: such an Account is stored at the latest price row inside the age limit; its stored day then has a price of another day for ever, and never says so.
19. **A period is not closed past an unsettled price** (R39). Recommended: otherwise the price row of a closed day would be stored after the close, be a late row, and be left out of every read of that day. Alternative: a price row of a unit is never late, which lets the value of a closed day change when a price is published.
20. **The age limit of a unit price is 6 days** (R40). Recommended: 4 days plus the 2 days a unit price is behind by rule; with 4, a holding of units would be not valued on a read of today every Wednesday morning. Alternative: every calendar day a pricing day, which keeps 4 days and changes point 6.
21. **A published price is a final price row with the source `UnitPrice`** (R24). Recommended: every reader finds it where prices are, and the rule that a final row never changes already holds it. Alternative: a price read from `UnitPrices` by a second path in `IMarketData`.
22. **What the unit Instrument says about itself** (R5; roadmap MF3 "Also decide"). Recommended: the issuer country `NZ` and the FIF treatment `NotForeign` as starting values that a person may change, and asset categories stated by hand as for any Instrument. Alternative: asset categories worked out from what the fund holds, which is the mix that MF11 works out for the fund update.
23. **What a unit Instrument refuses** (R6). Recommended: every flow that would put a unit into an Account or take it out without a register line, and a rename or a disable on the catalog routes. Alternative: none seen; each would break R18.
24. **The custodian reconciliation leaves units out** (R49). Recommended: units are not held at the firm's custodian, and a line with a platform quantity and no custodian position would be a break every day. Alternative: none seen.
25. **The register read gives the address of the due diligence record to everyone who may read the register** (R44). Recommended: the address is a particular of the register, and the platform holds one address of a Customer. A SystemAdmin reads it with the register. Alternative: no address for a SystemAdmin, or an address copied onto the register when a line is written.
26. **The register check is part of the ledger check and a hold reason** (R18, R19). Recommended: both. The roadmap asks for a check every day; the price step is the daily reader, and the ledger check is where a person looks.
27. **No permission is added, and an Adviser reads the unit as an Instrument** (R1, R2; roadmap Q20). Recommended: `managed-funds.read` and `managed-funds.manage` carry it. Releasing a price is a TenantAdmin's, as the roadmap says. Alternative: a permission of its own for a decision on a price.
28. **No page, no seed, no notice and no event** (§9). Recommended: as MF1 and MF2. A held price is found by a read until MF6.
29. **One spec for MF3.** Recommended: one. The unit, the register and the price cannot be tested apart: the price divides by the register, and the price row needs the Instrument.

Six glossary terms are new, in [glossary.md](../glossary.md): **Unit**, **Unit register**, **Unit price**, **Unit holder**, **Pricing day** and **Launch price**.

### Found while writing

- **"Valuation day" had two meanings.** The glossary term is the UTC date of a valuation. [fund-valuation.md](fund-valuation.md) R4 and the roadmap also used it for a day on which a fund is priced. This spec says pricing day (point 5).
- **A fund can hold money that no unit stands for.** In MF1 a deposit by reference to a fund account is the fund's own money and issues nothing ([managed-funds.md](managed-funds.md) R22). With no unit on issue the price is the launch price whatever the fund holds, and the first person to come in would own all of it. Nothing deals in this slice. MF4 decides what such a deposit is once a fund has a unit, and names this.
- **The stored valuation of an Account is the base of other figures.** While a price is held, the Accounts that hold the fund's units have no stored day, so their advisory fee accrual, their performance and their statement wait ([valuation-run.md](valuation-run.md) R25). That is the cost of point 18, and the reason a held price must be easy to see in MF6.
- **A price row of a unit could have been a late row.** A unit price of day `d` is stored two days later at the earliest, and a period may be closed through `d` before that. R39 prevents it. A fund whose unit is set up after its Tenant already closed days that are not priced yet still gets late rows for those days; nobody can hold a unit on them, since no price existed.
- **On a read of today a unit price is always at least two days old.** The 4 days of the age limit were set for a vendor's close. R40 gives a unit 6.
- **The custodian reconciliation sums every holding of the Customers' Custodial accounts.** A unit would be on the platform side only (point 24).
- **The corporate action feed and the custody feed find an Instrument by its symbol.** R5 keeps a unit's symbol off the suffix of every configured connection, and R6 keeps both feeds off a unit Instrument whatever its symbol.
- **An incomplete fund valuation is never worked out again**, so "wait for the missing input" of roadmap Q10 cannot mean the same day. R31 is what waiting is: the day is passed over, and the next day reads its own rows.
- **The roadmap's worked example prices day 1 with the fee of day 1 inside.** This slice has no fee: the liabilities of a fund valuation are 0. MF5 adds the fee before the price of the day is worked out (R48).
- **`fundsWaiting` now has two causes**, a missing account day and a held price. The run item does not say which; the fund item's `heldDate` does.
- **A Closed fund is still priced.** It is valued for every day ([fund-valuation.md](fund-valuation.md) R5), has no unit on issue once its accounts are empty, and so gets its launch price on every pricing day. Checked, not changed.
- **The Adviser sees the unit in the catalog, with the fund's name.** An Adviser reads every Instrument of the firm ([instruments.md](instruments.md) R5). The fund's own routes stay closed to an Adviser until MF4.
- **`movePercent` is for people.** The check of R23 multiplies and compares; it never reads the rounded percentage.

### Found while building

- **The register check runs just before the database transaction of the day, not inside it.** R18 asks for `SNAPSHOT` and the day runs at `READ COMMITTED`; one transaction has one isolation level. `StoreFundValuations` reads the check first and passes the result in. When the fund turns out, under its lock, to have gained its unit in between, the day is taken again with a check, so no day is stored without its price step. Nothing writes the register in this slice. MF4 has to keep a line and its Transaction in one database transaction, as R13 says, or the check may see one without the other. The ledger check reads the registers in the same way, after its own walk.
- **A later settings row could round the launch price to 0.** R4 checks the launch price against the first row only. A later row with fewer `priceDecimals` could turn a launch price of 0.004 into 0, and a price is above 0. R11 and §8.2 now refuse it: 400 `errors.PriceDecimals`.
- **"The fund's first day to price" of R15** is the latest day that is priced already, or the next day to price when the fund has no record yet.
- **The market step of the rich seed and its top-up write prices back in time for every Instrument, with the source `Seed`.** For a unit that is a price of a day with no record. Both leave a unit out (R7), although no seed creates one.
- **A `Launch` record stores no `workedOutPrice`.** Nothing is divided, so `Release` takes the fund and publishes its launch price at the decimals of the record.
- **An Account that waits is still counted in `accountsProcessed`**, as a fund that waits is in `fundsProcessed`: the run looked at it and stored the days before.
- **The ledger check page does not show a difference of a register.** The Adviser Portal reads `agrees`, `holdings` and `accounts`. With a difference of a register and nothing else, the page would say that the ledger does not agree and name no reason. No flow of this slice can cause one. The page has to show `unitRegisters` by the time MF4 writes a line, or with the pages of MF6.
- **`checked.unitRegisters` counts every fund with a unit, also when `accountId` is given.** Each register is compared, for that one Account.

### Found at acceptance

Found on 2026-12-25 while the docs of §12 were changed. Each is written into the doc it belongs to.

- **The new sections.** [domain-model.md](../domain-model.md) §8.51, [database-design.md](../database-design.md) §11.48 and a block "The unit of a managed fund" in [api-design.md](../api-design.md) §7.18. The script is `0106` if no other script is written first; it runs after `0104` of [managed-funds.md](managed-funds.md) and `0105` of [fund-valuation.md](fund-valuation.md).
- **The new rule of [instruments.md](instruments.md) is R30.** It also got the column `ManagedFundId` in its §6.1.
- **[fund-valuation.md](fund-valuation.md) R29 has no "valuation day".** The word was in its R4, its §2 and its §11; R29 named MF3 as the first reader and now names the unit price. Point 2 of its §11 keeps the old word, as the record of what was confirmed.
- **The roadmap keeps "valuation day" in two places**, its §4 and the "What" of MF2, where it means the date a valuation is for. Every place that meant a day a fund is priced on says "pricing day" now, Q7 and Q9 among them.
- **[period-close.md](period-close.md) R34 is a table of messages by rule.** The new message is a row of it under R7, and R8 names the refusal.
- **[valuation-run.md](valuation-run.md) has its columns in §6.1**, not §6. The three counts are there.
- **[market-data-on-demand.md](market-data-on-demand.md), [closed-day-market-data.md](closed-day-market-data.md) and [transaction-create-routes.md](transaction-create-routes.md) had no History section.** Each got one with its first row.
- **[transaction-create-routes.md](transaction-create-routes.md) R14 carries the refusal for every create route.** R16 to R18 and R20 take `instrumentId` "as R14", so one sentence covers them; `dividend` is named there too.
- **[adjustment-review.md](adjustment-review.md) R4 runs the checks of adjustments R10**, so the refusal of a `security` part is written in [adjustments.md](adjustments.md) R10 and pointed to from R4.
- **[in-kind-transfers.md](in-kind-transfers.md) R23 checks the Instrument of a transfer.** The refusal is written there, beside R13, R51 and R52 that §12 names.
- **[corporate-actions.md](corporate-actions.md) R12 and R15** are the two rules that find an Instrument: the announcement of a feed and the create by hand.
- **[api-design.md](../api-design.md) §4.2 asks a spec that adds a code to list the client pages on the routes that return it (C6).** No page calls a route of this slice, and the section says so.
- **The four readers of a stored valuation.** [advisory-fee-accrual.md](advisory-fee-accrual.md) R13, [account-performance.md](account-performance.md) R3, [customer-statement.md](customer-statement.md) R6 and [valuation-history.md](valuation-history.md) R7 each already wait for, or refuse past, a missing stored day. Each got a note that a held price is one cause. No rule changed.
- **[future-plans.md](../future-plans.md) §15 names the specs of the roadmap.** It is not in §12 and was changed with it.
- **[compliance-role.md](compliance-role.md) R9 counts nineteen permissions.** Still nineteen: the reads of this slice take `managed-funds.read`.
- **[database-design.md](../database-design.md) has two change logs.** The rows of the scripts since `0102` are in the one under §14.3, not in §13 where the earlier ones are. The row of this spec follows the rows of `0104` and `0105`. Not moved.
- **[managed-funds.md](managed-funds.md) §5 and [fund-valuation.md](fund-valuation.md) §5 list `ManagedFund` without `LaunchPrice` and `PricedThrough`.** Each §5 is the domain of its own slice; the fields are in §5 here and in [domain-model.md](../domain-model.md) §8.49 to §8.51.

Still open, not this slice:

- Applications, redemptions, the cut-off, the reason and the source of a register line, a transfer of units (MF4)
- What a deposit by reference to a fund account is once the fund has a unit (MF4)
- The fee and every other liability inside the price (MF5)
- The pages, a notice of a held price, the BFF allow-list and the seeds (MF6)
- A wrong published price and the correction of a deal have a spec: [fund-pricing-errors.md](fund-pricing-errors.md) (accepted 2026-12-27, landed 2026-12-27)
- The return of a fund from its prices, the asset mix of a unit, and a report of the register for its audit (MF11)
- A list of holidays
- The symbol and the launch price of a fund that were typed wrong

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-25). The rows marked "with the code" changed when it landed.

| Doc | Change |
| --- | --- |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | §9 row 3: accepted. MF3: its spec and what it decided. §8: Q1, Q8 and Q10 are written as rules, and Q12 for a price; Q7: the setting, and the word "pricing day" wherever the plan says "valuation day" for a fund. MF4, MF5 and MF7: what R48 leaves to them. §11: what was read again |
| [fund-valuation.md](fund-valuation.md) | R4, R29 and §2: "pricing day" in the place of "valuation day", and the unit price as the first reader. R16, R17: a fund with a unit also waits at a held price, and `MarkValued` holds it. R22: the order of a run is three steps, and `fundsWaiting` has two causes. History row |
| [managed-funds.md](managed-funds.md) | R6: a rename of the fund renames its unit Instrument. R8 and §8.1: `unit` on the fund item. R22: a note that MF4 decides what a deposit by reference is once a fund has a unit, with the reason this spec found. "Still open": the unit and the price have a spec. History row |
| [valuation-run.md](valuation-run.md) | R6: an Account that holds units waits for the price of the day. R13: the three steps in their order, and three counts more. R14: a held price and a waiting Account do not fail the job. R22: the run item. R25: the readers of a stored valuation wait with the Account. §6.1: the three columns. History row |
| [account-valuation.md](account-valuation.md) | R11: the age limit of a price row of a unit Instrument is 6 days. History row |
| [instruments.md](instruments.md) | R14, R15: a unit Instrument is renamed and never disabled on its fund. R23: `marketDataConnection` is `null` on a unit. A new rule, R30: the unit of a managed fund, `managedFundId` and `managedFundName` on the item, and the refusals. §6.1: the column. History row |
| [instrument-prices.md](instrument-prices.md) | R1, R3, R14, R15: the price jobs leave out every unit Instrument. R5: a price row of a unit is written by the platform when its day is final, with the source `UnitPrice`. History row |
| [market-data-history.md](market-data-history.md) | R4, R6: a note that a price row of a unit Instrument is inserted final and never updated. R19: the read lists it as any row. History row |
| [simulated-instruments.md](simulated-instruments.md), [market-data-on-demand.md](market-data-on-demand.md) | R9, R12 and R2, R10: a unit Instrument is served by no connection and fetched by no command; its symbol never ends with a connection's suffix. History rows |
| [instrument-tax-attributes.md](instrument-tax-attributes.md), [portfolio-purpose.md](portfolio-purpose.md) | A note each: the starting values of a unit Instrument, and that its asset categories are stated by hand. No rule changes. History rows |
| [ledger-check.md](ledger-check.md) | R17, R25: the list `unitRegisters` and its count; `agrees`. R23: a difference of the register is no candidate of a ledger repair. History row |
| [period-close.md](period-close.md) | R7, R8, R34: a close date is at most the day the unit price of every fund is settled through; the message. History row |
| [closed-day-market-data.md](closed-day-market-data.md) | R4: a note that the price row of a closed pricing day is stored before the close (fund-units R39). No rule changes. History row |
| [orders.md](orders.md), [buy-sell.md](buy-sell.md), [holdings.md](holdings.md), [transaction-create-routes.md](transaction-create-routes.md), [adjustments.md](adjustments.md), [adjustment-review.md](adjustment-review.md), [in-kind-transfers.md](in-kind-transfers.md), [migration-batches.md](migration-batches.md), [portfolios.md](portfolios.md), [corporate-actions.md](corporate-actions.md) | The refusal of a unit Instrument, each at the rule that checks the Instrument (R6). [in-kind-transfers.md](in-kind-transfers.md) R13, R51, R52: a custody movement never names a unit Instrument, and a custodian reconciliation leaves units out. History rows |
| [compliance-role.md](compliance-role.md) | R12: the reads of this slice are among what `managed-funds.read` opens. No permission is added. History row |
| [advisory-fee-accrual.md](advisory-fee-accrual.md), [account-performance.md](account-performance.md), [customer-statement.md](customer-statement.md), [valuation-history.md](valuation-history.md) | Checked at acceptance: each already waits for a missing stored day. A note where a rule names the cause of a missing day |
| [reports-roadmap.md](../roadmaps/reports-roadmap.md) | F3: for a unit the issuer and the class are known (R5). No report changes |
| [future-plans.md](../future-plans.md) | §15: the spec of MF3 is accepted |
| [adr/0010-instrument-catalog.md](../adr/0010-instrument-catalog.md) | A dated amendment: an Instrument may be the unit of a managed fund, created and priced by the platform |
| [bff-adviser-portal.md](bff-adviser-portal.md), the portal specs, [rich-demo-seed.md](rich-demo-seed.md), [simulator.md](simulator.md) | None. MF6 |
| [api-design.md](../api-design.md) | §4.2: the problem code. §6: the routes on the row "Managed funds"; the Instrument item; the run item; the ledger check item. §7.3, §7.5, §7.18, §7.20. Change log |
| [domain-model.md](../domain-model.md) | A new section, §8.51: the unit, the settings, the register line, the unit price and their enums. §8.49 and §8.50: `LaunchPrice`, `PricedThrough` and the two guards on `ManagedFund`. The Instrument section, §8.4: `ManagedFundId`. §8.22: `UnitPriceMaxAgeDays`. §8.23: the three counts. Change log |
| [database-design.md](../database-design.md) | The script. A new section, §11.48, for the three tables; the columns on `ManagedFunds`, `Instruments` and `ValuationRuns`; the source `UnitPrice` of a price row. Change log |
| [glossary.md](../glossary.md) | The six terms. "Valuation day", "Age limit", "Instrument" and "Last final day": a pointer each |
| [function-plan.md](../function-plan.md) | §7: the row "A managed fund of the firm". With the code: §3, what is built |
| [features/README.md](README.md), [README.md](../README.md) | Status: MF3 accepted. "Current work" of the README names this spec |
| `laws/INDEX.md` | Done with this spec: what was read again of the Act, the Regulations, the licensing guide, the principles and the information sheet |

---

## 13. Where the code and its tests are

Functional tests are in `tests/Application.FunctionalTests/ManagedFunds/`, on the shared `FundUnitWorld` with `FundUnitDb` and `FundUnitHttp`, unless a folder is named. The Application code of the unit, the price and the register is in `src/Application/ManagedFunds/Units/`.

| Part | Code | Tests |
| --- | --- | --- |
| The script and the mapping (§6) | `database/schema/0106_fund_units.sql`; `src/Infrastructure/Data/Configurations/UnitPricingSettingsConfiguration.cs`, `UnitRegisterLineConfiguration.cs`, `UnitPriceConfiguration.cs`, `ManagedFundConfiguration.cs`, `InstrumentConfiguration.cs` | integration `AppliedSchema/FundUnitsSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs`, `InstrumentsSchemaTests.cs` |
| The price, the move and the hold reasons (R22, R23) | `src/Domain/ManagedFunds/UnitPriceRules.cs` | unit `ManagedFunds/UnitPriceRulesTests.cs` |
| The pricing settings and a pricing day (R9 to R12) | `src/Domain/ManagedFunds/UnitPricingSettings.cs`, `UnitPricingTerms.cs`, `PricingWeekdays.cs` | unit `ManagedFunds/UnitPricingSettingsTests.cs` |
| The register line, the units on issue, the difference (R13 to R16, R18) | `src/Domain/ManagedFunds/UnitRegisterLine.cs`, `UnitRegister.cs` | unit `ManagedFunds/UnitRegisterTests.cs` |
| A unit price and the ways out of a held one (R24, R28 to R31) | `src/Domain/ManagedFunds/UnitPrice.cs` | unit `ManagedFunds/UnitPriceTests.cs` |
| The unit of a fund, the day it is priced through (R4, R5, R33, R35) | `src/Domain/Entities/ManagedFund.cs`, `Instrument.cs` | unit `ManagedFunds/ManagedFundUnitTests.cs` |
| Set-up and rename (R1, R4, R5, R8) | `SetUpFundUnit.cs`; `src/Application/ManagedFunds/Commands/ChangeManagedFund/` | functional `FundUnitSetupTests.cs` |
| The settings routes (R9 to R11, R46) | `UnitPricingSettingsCommands.cs`, `UnitPricingSettingsQueries.cs`, `UnitPricingSettingsRules.cs` | functional `UnitPricingSettingsRouteTests.cs` |
| The flows that refuse a unit (R6) | `src/Application/Instruments/FundUnitGuard.cs`, called by each flow; `src/Domain/Migrations/MigrationBatchValidation.cs` | functional `FundUnitRefusalTests.cs`; unit `Migrations/MigrationBatchValidationTests.cs` |
| The price jobs, the feeds, the seeds and the custodian reconciliation leave a unit out (R6, R7, R49) | `src/Infrastructure/MarketData/ActiveInstrumentCatalog.cs`; `src/Infrastructure/Data/RichSeeding/RichSeedMarket.cs`, `RichSeedTopUp.cs`; `ProcessCorporateActionAnnouncements.cs`, `PullCustodyMovements.cs`, `ReconcileSafekeepingAccount.cs` | functional `FundUnitExclusionTests.cs`, `RichSeed/RichSeedTopUpTests.cs` |
| The price of a day and its price row (R18, R20 to R27, R33, R35) | `PriceFundDay.cs`, `PublishUnitPrice.cs`, `CheckUnitRegister.cs`; `src/Application/ManagedFunds/Valuations/StoreFundValuations.cs` | functional `UnitPriceRunTests.cs` |
| The order of a run, an Account that waits, the counts (R34, R36 to R38) | `src/Application/Valuations/Runs/RunValuations.cs`, `StoreAccountValuations.cs`, `ValuationRunDto.cs`; `src/Domain/Entities/ValuationRun.cs` | unit `Valuations/ValuationRunTests.cs`; functional `UnitPriceRunTests.cs`; integration `AppliedSchema/ValuationRunJobTests.cs` |
| The age limit of a unit price (R40) | `src/Domain/Valuations/ValuationRules.cs`, `AccountValuation.cs`; `src/Application/Valuations/ValueAccount.cs` | unit `Valuations/AccountValuationStatusTests.cs`; functional `UnitPriceRunTests.cs` |
| The decisions on a held price (R28 to R32) | `UnitPriceDecisions.cs` | functional `UnitPriceDecisionTests.cs` |
| The reads of the prices and `unit` on the fund item (R41 to R43) | `UnitPriceQueries.cs`, `UnitPriceReader.cs`; `src/Application/ManagedFunds/ManagedFundReader.cs` | functional `UnitPriceReadTests.cs` |
| The reads of the register (R44, R45) | `UnitRegisterQueries.cs` | functional `UnitRegisterReadTests.cs` |
| The register in the ledger check (R19) | `src/Application/LedgerChecks/GetLedgerCheck.cs` | functional `LedgerChecks/UnitRegisterCheckTests.cs` |
| Period close (R39) | `src/Domain/Entities/Tenant.cs`; `src/Application/PeriodClose/ChangeCloseDate.cs` | unit `Entities/TenantCloseDateTests.cs`; functional `PeriodClose/UnitPriceCloseBoundTests.cs` |

---

## 14. History

| Date | Change |
| --- | --- |
| 2026-12-25 | Written, for review. Twenty-nine points wait for confirmation |
| 2026-12-25 | Accepted. The twenty-nine points of §11 confirmed as recommended, Q1, Q8, Q10 and Q12 of the roadmap among them; the docs of §12 changed. "Found at acceptance" added to §11 |
| 2026-12-26 | Landed. "Found while building" added to §11; R11 and §8.2 refuse a settings row that rounds the launch price to 0. §7 names the period close command as it is in the code. §10 says what is tested and §13 where; the test plan and the suggested commits they held are gone |
| 2026-12-26 | [fund-dealing.md](fund-dealing.md) accepted: R9, R11, R46, three dealing fields on a settings row. R13, R17, R45, the reason and the source of a line, and its first writer. R23, R28, the hold reason `ValueWithoutUnits`. R33 to R35, `dealtThrough` and the dealing step. R37, two counts more. R41, two fields more. R48, answered. Accepted, landed 2026-12-26 |
| 2026-12-26 | [fund-charges.md](fund-charges.md) accepted: R20 to R23, the net asset value is after the fund charges. R30, a stated value changes no accrual. R34, R37, the payment of the management fee in step 2 and one count more. R48, answered. Accepted, landed 2026-12-26 |
| 2026-12-27 | [adviser-portal-managed-funds.md](../adviser-portal/adviser-portal-managed-funds.md), [customer-portal-fund-units.md](../customer-portal/customer-portal-fund-units.md), [back-office-managed-funds.md](../backoffice/back-office-managed-funds.md) accepted: §9, the pages and the notice of a held price. No rule changed. Accepted, landed 2026-12-27 |
| 2026-12-27 | [fund-pricing-errors.md](fund-pricing-errors.md) accepted: R9, R11, R46, two fields more on a settings row. R13, R15, R17, R45, the reason `PricingErrorCompensation` and its writer. R26, R42, R43, the correct price beside the published one. R41, `openPricingErrors`. R48, answered. Accepted, landed 2026-12-27 |
| 2026-12-27 | [fund-income.md](fund-income.md) accepted: R34, R37, the income of a fund at the end of step 2 and three counts more. No price changes. Accepted 2026-12-27, landed 2026-12-28 |
| 2026-12-28 | [fund-tax.md](fund-tax.md) accepted: R13, R15, R17, R45, the reasons `Tax` and `TaxCredit` and their writer. R13, a cancellation of a whole holding takes any decimals. R34, R37, the tax step, the attribution step and four counts more. R48, answered. Accepted 2026-12-28, landed 2026-12-28 |
| 2026-12-29 | [fund-update.md](fund-update.md) accepted: R48, answered. No price changes. Accepted 2026-12-29, landed 2026-12-29 |
| 2026-12-29 | [fund-limits.md](fund-limits.md) accepted: R34, the limit step, last in step 2. R44, a pointer. No price and no line of the register changes. Accepted 2026-12-29, landed 2026-12-29 |
| 2026-12-29 | [adviser-portal-fund-pricing-errors.md](../adviser-portal/adviser-portal-fund-pricing-errors.md) accepted: §9, a pointer to the fields of a pricing error that the file draws. No rule changed. Landed 2026-12-29 |
| 2027-01-02 | [fund-dealing.md](fund-dealing.md) R16 changed: R13, the units that a redemption asked for are cancelled as they are |
