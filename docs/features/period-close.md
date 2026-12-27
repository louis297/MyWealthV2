---
title: Period close
status: accepted
language: en
owner: ""
created: 2026-11-30
last_updated: 2026-12-27
related:
  - closed-day-valuations.md
  - ../roadmaps/ledger-replay-roadmap.md
  - ../roadmaps/valuation-roadmap.md
  - ../roadmaps/fif-roadmap.md
  - ../roadmaps/custodial-roadmap.md
  - ../adr/0022-derived-cost-restated-in-place.md
  - ../future-plans.md
  - backdated-entries.md
  - reverse-in-any-order.md
  - ledger-check.md
  - ledger-replay.md
  - cost-on-a-past-day.md
  - posting.md
  - custody-modes.md
  - transaction-source.md
  - tenants.md
  - internal-transfers.md
  - fx-conversions.md
  - external-income.md
  - adjustments.md
  - trade-settlement.md
  - orders.md
  - bank-returns.md
  - deposit-matching.md
  - withdrawals.md
  - account-valuation.md
  - valuation-run.md
  - tax-year-events.md
  - fif-report.md
  - bff-adviser-portal.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - outside-date-booking.md
  - transaction-create-routes.md
  - managed-funds.md
  - fund-units.md
  - fund-dealing.md
  - fund-charges.md
  - fund-pricing-errors.md
---

# Period close

Item **LR6** of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §8 ("any time"). It writes the decisions **Q9** (a TenantAdmin sets the close date, and it can move back with a record) and **Q10** (a Transaction of a closed period is not reversed) as rules, and answers the point LR6 left open: the unit is a UTC date. It refines Q10 in one place: a flow that takes back a deposit or a payout is not refused (R23).

Today nothing bounds how far back a write reaches. On an External account a hand entry can be dated any time in the past ([backdated-entries](backdated-entries.md) R5), and it changes the cash and the quantity of every day from its date on. On both custody modes a Transaction of any age can be reversed ([reverse-in-any-order](reverse-in-any-order.md) R4), and the tax year read leaves a reversed pair out, so a reverse changes the tax year the original was booked in. A report that was made for a tax year is the only record of what was reported ([fif-report](fif-report.md) R11).

This slice adds one date per Tenant, the **close date**. Every instant up to the end of that day is the **closed period**. No Transaction is written with a `bookedAt` in the closed period, and a Transaction booked in it is not reversed. A TenantAdmin moves the date forward, and can move it back; each change leaves a record.

New: `Tenants.ClosedThrough`; the table `CloseDateChanges`; routes under `/period-close`; the permission `period-close.manage` (TenantAdmin); `closedThrough` on the Tenant item; the hold reason `PeriodClosed` of a broken trade; script `0067_period_close.sql`. Changed: the create routes under `/transactions` on which the caller sets `bookedAt`, the FX quote, `POST /transactions/{id}/reverse`, and the break of a fill. No problem code, domain event, `TransactionType`, port, job or setting. No posted row is changed.

**Status is `accepted` (2026-11-30).** The eighteen points of §11 were confirmed on 2026-11-30, every one as recommended. They are written into the rules. The changes to the docs listed in §12 were made when it was accepted. It is a build contract. Landed 2026-11-30.

Notes from landing:

- §5: `Tenant.ClosedThrough` and `Tenant.ChangeCloseDate(closedThrough, note, lastFinalDay, changedByUserId, changedAt)` are in `src/Domain/Entities/Tenant.cs`; a refusal throws `CloseDateChangeException` (`src/Domain/Exceptions`), whose `Field` is `ClosedThrough` or `Note`. A note that is sent but blank on a close, or longer than 200 characters after the trim on either kind, gets `note must be 1 to 200 characters.` (`Tenant.NoteLengthMessage`) under `Note`; a blank note on a reopening gets the message of R34. `CloseDateChange` is in `src/Domain/Entities`, `CloseDateChangeKind` in `src/Domain/Enums` and `ClosedPeriod` in `src/Domain/Ledger`. `FillBreakHoldReason.PeriodClosed` is 3.
- §6.1: the script creates the table in one batch, as `0064` does. The constraints are `PK_CloseDateChanges`, `UQ_CloseDateChanges_PublicId`, `UQ_CloseDateChanges_TenantId_Id`, `FK_CloseDateChanges_Tenants_TenantId`, `FK_CloseDateChanges_Users_TenantId_ChangedByUserId`, `CK_CloseDateChanges_Kind`, `CK_CloseDateChanges_Close` and `CK_CloseDateChanges_Reopen`, with the index `IX_CloseDateChanges_TenantId_ChangedAt`. `CK_OrderFills_BreakHoldReason` is dropped and added again with `BETWEEN 0 AND 3`.
- §7: the command and the two reads are in `src/Application/PeriodClose`. The command takes `closedThrough` as the raw JSON value, so that a missing field and a value that is not a date, such as `2026-02-30` or an instant, both get the 400 of R8, and `null` is a value. It locks the Tenant row with `IApplicationDbContext.LockTenantAsync` (`UPDLOCK`), reads the clock once and saves the Tenant and the record in one database transaction. `ClosedPeriodGuard` is in `src/Application/Transactions`. `ReadAsync` calls `IApplicationDbContext.ReadClosedThroughAsync`, a `SELECT` with `HOLDLOCK, ROWLOCK` on the current database transaction. `EnsureOpenAsync` and `EnsureOpen` give the 400 of R14, and `EnsureNotClosed` the 400 of R20. The quote checks the Tenant row it has already read, with no lock. In `ReverseTransaction` the guard runs after the refusal of an `Adjustment` and after the source check of transaction-source R13, so those keep their messages. In `PostOrderFills.BreakHoldReasonAsync` it runs after `AccountClosed`. `LockAccountAsync` shares one private helper with the two new reads.
- §8: the endpoint group is `src/Web/Endpoints/PeriodClose.cs`. `PUT /tenants/{id}` does not read a `closedThrough` field: it answers as before and the date does not change.
- §10: the domain cases are `Ledger/ClosedPeriodTests` and `Entities/TenantCloseDateTests`, and Application.UnitTests has `PeriodCloseManage_IsTenantAdminOnly`. The functional cases are:
  - `PeriodClose/ChangeCloseDateTests`, which covers the change, the two reads and the Tenant item in one class;
  - `Transactions/ClosedPeriodEntryTests` and `Transactions/ClosedPeriodReverseTests`;
  - `Custody/ClosedPeriodFlowTests`;
  - four cases in `TradeSettlements/BrokenTradeDecisionTests`;
  - `LedgerReplays/ClosedPeriodRepairTests`;
  - `Bff/BffApiTests.Session_ProxiesPeriodClose_AndPassesTheForbiddenOfWebApiThrough`.

  The schema cases are `AppliedSchema/PeriodCloseSchemaTests`, one case of `TradeSettlementSchemaTests` and one row of `TenantCompositeKeysSchemaTests`. There is no separate EF round trip: the functional tests write and read the records through EF.
- The functional tests use the platform clock. The close dates of the examples, in 2026, are before its last final day. The first row of example 3 is the day after the last final day of the clock of the run. In example 4 the server books the rows now, so the tests move the deposits, the payout and the fill into March with a direct update of `bookedAt`. The fill is a buy of 4 on the Custodial account of the order world, in USD, not 100 shares of `UUU.SIM`. The deposits are on the account of the deposit matching world, in USD.
- Example 5 writes its rows with the helper that posts as before the entry check. On `WWW` a new entry in the open period gets the fault refusal of backdated-entries R17, and the ledger repair lists the holding as not rebuilt. A tests-only commit: the cases were green as written, and the `WWW` case fails when `ClosedPeriod.Contains` is made to answer `false`.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| How far back a hand entry on an External account can be dated | Any time (backdated-entries R5) | Not into the closed period: 400 (R14) |
| A reverse by hand of an old Transaction | Allowed when the reverse check holds, whatever its age | Refused when the original is booked in the closed period (R20) |
| A broken trade whose fill is booked in the closed period | Reversed by the flow when the reverse check holds | `NotApplied` with the hold reason `PeriodClosed` (R22) |
| A recalled deposit, a returned payout, an undone match | The flow reverses its own write | Unchanged, whatever period the original is in (R23) |
| A write of a flow, an adjustment, a Reversal | Booked at the platform time | Unchanged. The platform time is always in the open period (R7, R16) |
| The position and the cost of a past day of an External account | Change with the next backdated entry | No longer change for a closed day (R25) |
| The Transactions of a tax year | Change with a backdated entry or a reverse | No longer change for a closed tax year (R6, R25) |
| The stored cost of a releasing leg booked long ago | Restated by any later ledger replay that finds it differs | In the closed period it is restated only when it already differed from the walk, once (R26) |
| A wrong close | — | The TenantAdmin moves the date back, with a note; the change is recorded (R8, R9) |

The rule that distinguishes this slice: it is a guard on `bookedAt` and on reverse, not a use of the walks. It stores no result, restates nothing and marks nothing as final. It makes a part of the ledger stop changing, so that a later slice can store or report something for that part.

### 1.1 Worked examples

Roadmap W10 asks for worked examples before the spec. The figures are made up; the tests use them as written. All times are UTC, and every hand entry is booked at 01:00 of its day unless a time is shown. There is no fee. Cost has 4 decimal places; trailing zeros are left off. Accounts E1 and E2 are External accounts in USD with Instruments quoted in USD; K1 is a Custodial account in NZD with an Instrument quoted in NZD. All Accounts are in one Tenant. "Today" is the behaviour before this slice.

**Example 1: an entry and a reverse at the close date.** Account E1 with `TTT`. On Friday 10 April 2026 a TenantAdmin closes through 31 March 2026. H4 is entered after that.

| # | `bookedAt` | Transaction | Cash after | Leg quantity | Leg cost | `Holdings` after |
| --- | --- | --- | --- | --- | --- | --- |
| H1 | Mon 2 Mar 2026 | `TransferIn` 5,000 | 5,000 | | | |
| H2 | Tue 3 Mar | `Buy` 100 at 10.00 | 4,000 | +100 | +1,000 | 100 / 1,000 |
| H3 | Fri 20 Mar | `Sell` 40 at 15.00 | 4,600 | −40 | −400 | 60 / 600 |
| H4 | Tue 14 Apr | `Sell` 20 at 16.00 | 4,920 | −20 | −200 | 40 / 400 |

Each request below is made on Monday 20 April and starts from the rows of the table.

| Request | Today | After this slice |
| --- | --- | --- |
| `Buy` 100 at 16.00, `bookedAt` `2026-03-06T01:00:00Z` | 201. H3 is restated from −400 to −520 and H4 from −200 to −260. Every day from 6 March on shows 100 more shares, and tax year 2026 gains an acquisition | 400 `errors.BookedAt` (R14) |
| The same `Buy`, `bookedAt` `2026-03-31T23:59:59Z` | 201 | 400 `errors.BookedAt`: the last second of the closed period |
| The same `Buy`, `bookedAt` `2026-04-01T00:00:00Z` | 201 | 201: the first instant of the open period. The entry check runs as before: the cash is 3,000 after it and 3,320 after H4. The holding is 160 / 2,200 when H4 is reached, so H4 is restated from −200 to −275 and the row reads 140 / 1,925. H3 keeps −400 |
| Reverse of H3 | 201. Tax year 2026 loses its disposal | 400 (R20) |
| Reverse of H4 | 201 | 201: H4 is booked in the open period |

**Example 2: a UTC date and the tax year.** Tax year 2026 ends at 00:00 on 1 April 2026 in New Zealand, which is 11:00 UTC on 31 March ([tax-year-events](tax-year-events.md) R3). The closed period ends at 00:00 UTC of the day after the close date.

| `bookedAt` (UTC) | In New Zealand | Tax year | Close date 30 March | Close date 31 March |
| --- | --- | --- | --- | --- |
| 30 Mar 2026 22:00 | 31 Mar 11:00 | 2026 | closed | closed |
| 31 Mar 2026 10:59 | 31 Mar 23:59 | 2026 | open | closed |
| 31 Mar 2026 11:00 | 1 Apr 00:00 | 2027 | open | closed |
| 31 Mar 2026 23:59 | 1 Apr 12:59 | 2027 | open | closed |
| 1 Apr 2026 00:00 | 1 Apr 13:00 | 2027 | open | open |

With the close date 30 March the last 11 hours of tax year 2026 are open. With 31 March all of tax year 2026 is closed, and so are the first 13 hours of tax year 2027. A tax year `Y` is closed when the close date is 31 March `Y` or later (R6).

**Example 3: a wrong close, and the way out.** The Tenant of example 1. The sale H3 should have been 30 shares, not 40.

| # | Made on | Request | Close date before | Close date after | Kind | Result |
| --- | --- | --- | --- | --- | --- | --- |
| | Fri 10 Apr 2026 | `closedThrough` `2026-04-09` | none | none | | 400: the last final day is 8 April (R7) |
| C1 | Fri 10 Apr | `closedThrough` `2026-03-31` | none | 31 Mar | `Close` | 201 |
| | Mon 20 Apr | `closedThrough` `2026-03-31` | 31 Mar | 31 Mar | | 400: already closed through that date |
| | Mon 20 Apr | `closedThrough` `2026-02-28`, no note | 31 Mar | 31 Mar | | 400 `errors.Note` |
| C2 | Mon 20 Apr | `closedThrough` `2026-02-28`, note "Sale of 20 March has the wrong quantity" | 31 Mar | 28 Feb | `Reopen` | 201 |
| C3 | Mon 20 Apr | `closedThrough` `2026-03-31` | 28 Feb | 31 Mar | `Close` | 201 |

Between C2 and C3 the reverse of H3 is accepted, and a `Sell` of 30 at 15.00 booked 20 March is accepted. An entry booked 27 February is still refused. Neither write restates H4: a sale at the average leaves the average as it was. After C3 the three records say who moved the date, when, and why. `closedThrough` `null` in place of `2026-02-28` would have opened everything.

**Example 4: a Custodial account.** Account K1 with `UUU.SIM`. The server books every row.

| # | `bookedAt` | Transaction | Cash after | `Holdings` after |
| --- | --- | --- | --- | --- |
| D1 | Mon 23 Mar 2026 | Matched deposit, `TransferIn` 10,000 | 10,000 | |
| D2 | Tue 24 Mar | Matched deposit, `TransferIn` 500 | 10,500 | |
| F1 | Mon 30 Mar | Buy fill, 100 at 10.00 | 9,500 | 100 / 1,000 |

On Thursday 2 April a TenantAdmin closes through 31 March, the last final day of that Thursday. Later the same day:

- *The broker breaks the fill of F1*, which has not settled. F1 is booked in the closed period. Nothing is posted; the fill is `Broken` with outcome `NotApplied` and the hold reason `PeriodClosed` (R22). A TenantAdmin corrects the account with an adjustment, which is booked on 2 April, and resolves the break. Today the flow reverses F1.
- *The bank recalls the deposit D2.* The flow posts the Reversal, booked on 2 April, as today (R23). The cash of every day from 24 March to 1 April still reads with the 500 in it, and the stored valuations of those days are not touched. The cash of 2 April reads 9,000.
- *A new deposit is matched.* Its `TransferIn` is booked on 2 April. No guard is run for it: the platform time is always after the closed period (R16).

On Friday 3 April the close date can move to 1 April and not to 2 April.

**Example 5: derived cost in a closed period.** Account E2. Both holdings were written before backdated-entries; today each second row is refused. The Tenant is closed through 31 March 2026.

| # | `bookedAt` | Written | Transaction | Leg quantity | Leg cost, as stored |
| --- | --- | --- | --- | --- | --- |
| J1 | 2 Feb 2026 | first | `Buy` 100 `VVV` at 10.00 | +100 | +1,000 |
| J2 | 10 Feb | second | `Sell` 40 `VVV` at 15.00 | −40 | −400 |
| J3 | 5 Feb | third | `Buy` 100 `VVV` at 16.00 | +100 | +1,600 |
| N1 | 10 Mar | first | `StockIn` 50 `WWW`, cost 500 | +50 | +500 |
| N2 | 1 Mar | second | `StockOut` 20 `WWW` | −20 | −200 |

- *`VVV`.* The ledger check lists it as `CostDiffers`: by the walk J2 releases 2,600 × 40 ÷ 200 = 520. A ledger repair restates J2 from −400 to −520, with a record, although J2 is booked in the closed period (R26). No cash, quantity or `bookedAt` changes. Afterwards the holding agrees, and no write that this spec allows can make a leg of the closed period differ again.
- *`WWW`.* The walk has a fault at N2: a release from nothing. Before the close a person could enter the missing earlier `StockIn`, or reverse N2. Now both are refused (R14, R20), and so is every new entry on the holding (backdated-entries R17). The cost of its line stays not known. The way out is to move the close date back, repair the holding, and close again (R27).

What the examples show:

- **A guard on two things.** The `bookedAt` of a new Transaction, and the reverse of an old one (example 1).
- **Whole UTC days.** The close date is a valuation day. A tax year ends inside a UTC day, so closing it also closes the first hours of the next one (example 2).
- **The date can move back.** A reopening needs a note and leaves a record; nothing else is undone (example 3).
- **A Custodial account needs no guard on its writes,** only on the reverse of a fill. A Reversal of a deposit is an event of its own day (example 4).
- **Facts are guarded, derived cost is not.** A closed leg whose cost was already wrong can still be put right, once. A fault in the closed period cannot be repaired while it is closed (example 5).

---

## 2. Scope

**In**

- Domain: `Tenant.ClosedThrough` and `Tenant.ChangeCloseDate`; `CloseDateChange` with `CloseDateChangeKind`; `ClosedPeriod`; `FillBreakHoldReason.PeriodClosed`
- Application: `ChangeCloseDate`, `GetCloseDateChanges`, `GetCloseDateChangeById`; the guard of R14 in the steps the create commands of [transaction-create-routes.md](transaction-create-routes.md) share (`HandEntry`), `CreateInternalTransfer`, `CreateFxConversion`, `CreateDividend` and `GetFxConversionQuote`; the guard of R20 in `ReverseTransaction`; the guard of R22 in the break of a fill (`PostOrderFills`); `closedThrough` on the Tenant item; the permission `period-close.manage`
- Infrastructure: the EF mapping; the shared lock on the Tenant row (R15)
- Script: `database/schema/0067_period_close.sql`
- HTTP: `POST /period-close/changes`, `GET /period-close/changes`, `GET /period-close/changes/{id}`; one more 400 on the create routes under `/transactions`, on the FX quote and on reverse
- Adviser Portal BFF: the prefix `/period-close` on the allow-list
- Tests listed in §10

**Out**

- Stored valuations of External accounts for closed days ([valuation-roadmap.md](../roadmaps/valuation-roadmap.md) Q6). A follow-up to [valuation-run](valuation-run.md), with its own floor on a reopening (R11): [closed-day-valuations](closed-day-valuations.md), accepted 2026-11-30
- A tax year that is marked closed or final on the tax year read or on a report ([fif-roadmap.md](../roadmaps/fif-roadmap.md) Q15). A follow-up to [tax-year-events](tax-year-events.md) and [fif-report](fif-report.md). R6 says when a tax year is closed: [closed-tax-year](closed-tax-year.md), accepted 2026-11-30, marks it closed, not final
- A guard on a price or an FX rate row inserted later for a closed day: [closed-day-market-data](closed-day-market-data.md) (accepted 2026-12-01). The row is stored, and a read as of the closed day leaves it out
- A close date per Account, per Customer or per custody mode (R5)
- A month end or a tax year as the unit (R6)
- A close made by a job or on a schedule. A person closes
- A check of the ledger before a close (R10), and a re-check of anything after a reopening (R11)
- Refusing the flows that take back a deposit or a payout (R23)
- Trying again a broken trade that ended `NotApplied` with `PeriodClosed`, after a reopening (R22): [broken-trade-retry](broken-trade-retry.md) (accepted 2026-12-01). A TenantAdmin asks for it; the reopening does not
- Review of a close or of a reopening by a second person
- A `closed` field on the Transaction item, and a problem code for a refusal (§11, points 14 and 15)
- A hand entry on a Custodial account dated in the past, and a flow that books at an outside date: roadmap LR7, not planned
- An Adviser Portal page to set the date, and the Reverse button of a closed Transaction (§9). Customer Portal pages. The Back Office close date, read only: [back-office-ledger](../backoffice/back-office-ledger.md) (accepted 2026-11-30)

---

## 3. Stories

1. As a TenantAdmin I close my firm's books through a date, so that nobody enters or reverses anything on or before it.
2. As a TenantAdmin I move the date forward when a later period is done.
3. As a TenantAdmin I move the date back when a closed period has a mistake that only a change in that period can correct, and I say why. I close again afterwards.
4. As a TenantAdmin I read who moved the date, when, from what to what, and with what note.
5. As an Adviser I cannot enter a Transaction dated in the closed period, or reverse one booked in it (400). The message names the close date. I enter the correction with a date in the open period.
6. As an Adviser I read the close date of my firm, so that I know which dates I can use.
7. As a TenantAdmin I see a broken trade that could not be reversed because its fill is in the closed period, and I correct the account with an adjustment.
8. As the platform I keep posting deposits, payouts, fills, interest and entitlements at the time I process them. A close never stops them.
9. As a developer I can tell from one date whether a Transaction can still appear or disappear on a given day.
10. As an Adviser, a Customer or a SystemAdmin I cannot change the close date (403).

---

## 4. Rules

### 4.1 Access, and what stays

| ID | Rule |
| --- | --- |
| R1 | **Access.** One permission is added: `period-close.manage`, granted to TenantAdmin only. It covers the three routes under `/period-close` (R8, R30). Missing / dead Bearer → 401, never 302. Any other role → 403; a SystemAdmin too. The Tenant is the caller's, from the token; a body or a query that names a `tenantId` → 400. Current tenant disabled → 403 on every verb. A record of another Tenant → 404. |
| R2 | **Ids.** Path `{id}` and JSON `id` are `PublicId`. Internal ints never appear. `POST /period-close/changes` returns `201 { "id" }` only. |
| R3 | **What stays.** Every rule of the create routes and of reverse holds as it is: posting R1–R24, leg-accounts R6–R12, custody-modes R5–R12, the entry check ([backdated-entries](backdated-entries.md) R2–R24) and the reverse check ([reverse-in-any-order](reverse-in-any-order.md) R4–R22). This spec adds refusals and removes none. An Account or a Transaction the caller cannot see is still 404. |

### 4.2 The close date

| ID | Rule |
| --- | --- |
| R4 | **Close date.** Each Tenant has a **close date**, `closedThrough`: a date, or none. With none, nothing is closed. A new Tenant has none, and so does every Tenant that exists when this slice is deployed. |
| R5 | **Closed period.** The closed period is every instant before the end of the close date: before `LedgerDay.End(closedThrough)`, 00:00 UTC of the day after it. The **open period** is every instant from there on. A Transaction is **booked in the closed period** when its `bookedAt` is before that instant. A valuation day `d` ([account-valuation](account-valuation.md) R2) is **closed** when `d ≤ closedThrough`. The date holds for the whole Tenant: every Account of both custody modes, of every Customer and of every managed fund, and of any status. There is no close per Account, per Customer, per managed fund or per custody mode: the close date of a Tenant holds for its fund accounts ([managed-funds.md](managed-funds.md) R36; accepted and landed 2026-12-25). |
| R6 | **The unit is a UTC date.** Any date can be a close date; it need not be a month end or the end of a tax year. A tax year `Y` is **closed** when all of it is in the closed period: `TaxYear.End(Y)`, 11:00 UTC on 31 March `Y` (tax-year-events R3), is not after the end of the closed period. That is so when `closedThrough` is 31 March `Y` or later. Closing through 31 March `Y` also closes the first 13 hours of tax year `Y + 1` (example 2). This rule is a definition. The tax year read uses it: `ClosedPeriod.CoversTaxYear` ([closed-tax-year.md](closed-tax-year.md) R3). |
| R7 | **Not later than the last final day.** A close date is at most the last final day, the platform's UTC date minus 2 days ([valuation-run](valuation-run.md) R4, `ValuationRules.LastFinalDay`). A later date → 400 (R8). So a closed day is a day whose price and rate rows are final, and the closed period ends at least one full day before the platform time. There is no lower bound: a close date may be earlier than the first Transaction of the Tenant. A second upper bound holds for a Tenant with a managed fund that has a unit: a close date is before the next day to price of every such fund, the day after its `pricedThrough`, or its start day when `pricedThrough` is `null`. So a period is never closed past a day whose unit price is not settled, and the price row of a closed pricing day is always stored before the close. A reopening is never refused by this bound ([fund-units.md](fund-units.md) R39; accepted 2026-12-25, landed 2026-12-26). Dealing adds no bound: a `UnitIssue` and a `UnitCancellation` are booked at the platform time ([fund-dealing.md](fund-dealing.md) R47; accepted 2026-12-26, landed 2026-12-26). Fund charges add no bound: their `Fee` takes the booking time of a payout, which is in an open period ([fund-charges.md](fund-charges.md) R42; accepted 2026-12-26, landed 2026-12-26). A pricing error adds no bound: every booking of it is at the platform time, or takes the booking time of a deposit or a payout ([fund-pricing-errors.md](fund-pricing-errors.md) R47; accepted 2026-12-27, landed 2026-12-27). |

### 4.3 Changing the close date

| ID | Rule |
| --- | --- |
| R8 | **One command.** `POST /period-close/changes` with `{ closedThrough, note }`. `closedThrough` is a date `yyyy-MM-dd`, or `null` for none; a missing field or a value that is not a date → 400 `errors.ClosedThrough`. A date later than the current close date, or any date when there is none, is a **close**. A date earlier than the current one, or `null` when there is one, is a **reopening** (roadmap Q9). The same value as the current one, `null` with none too, → 400 `errors.ClosedThrough`. A date later than the last final day → 400 `errors.ClosedThrough` (R7). A close on or after the next day to price of a managed fund of the Tenant that has a unit → 400 `errors.ClosedThrough` (R7; [fund-units.md](fund-units.md) R39; accepted 2026-12-25, landed 2026-12-26). A reopening to before the stored-through date, or to `null` while there is one, → 400 `errors.ClosedThrough` (R11). `note` is trimmed, 1 to 200 characters when present; it is optional on a close and required on a reopening, else 400 `errors.Note`. The messages are in the table of R34. |
| R9 | **Every change leaves a record.** An accepted change sets `Tenants.ClosedThrough` and adds one **close date change** in the same database transaction: its kind (`Close` or `Reopen`), the close date before and after, the note, the person and the platform time. A close date change is never updated or deleted. The close date of a Tenant always equals `closedThroughAfter` of its latest change, or none when it has no change. |
| R10 | **A close reads no ledger.** It runs no ledger check, values nothing, and does not ask whether a report was made. It is accepted whatever the ledger holds, and it counts for every request that has not yet read the date (R15). Running the ledger check and a ledger repair before a close is advice, not a rule (R26, R27). A TenantAdmin of the Tenant can read the ledger check and the ledger replay records ([tenant-admin-ledger-reads](tenant-admin-ledger-reads.md) R13), so the person who closes can follow that advice; a ledger repair stays a SystemAdmin's. |
| R11 | **A reopening has a floor.** Replaced by [closed-day-valuations](closed-day-valuations.md) R15 (accepted 2026-11-30). The valuation run stores the closed days of External accounts, which rely on the day staying closed (roadmap W8). So a reopening to a date earlier than the **stored-through date** of the Tenant, the latest `valuedThrough` of its External accounts, or to `null` while there is one, → 400 `errors.ClosedThrough` (R34). Nothing is written. A reopening to the stored-through date itself or later, and a reopening of a Tenant whose External accounts have no stored day, are accepted. A close has no floor. The change command reads the stored-through date while it holds the Tenant row exclusively (closed-day-valuations R16). A reopening changes nothing but the date: no Transaction is checked again, and a broken trade that was held is not tried again by it (R22). A TenantAdmin can ask for that try afterwards ([broken-trade-retry](broken-trade-retry.md) R15). |
| R12 | **No `Idempotency-Key`, no `rowVersion`.** A repeat of an accepted change finds the date already set and gets the 400 of R8, as a repeat of a ledger repair changes nothing ([ledger-replay](ledger-replay.md) R31). The command updates the Tenant row, so two changes at once run one after the other; each is judged against the date it finds and leaves its own record. |

### 4.4 A new Transaction

| ID | Rule |
| --- | --- |
| R13 | **No Transaction is booked in the closed period.** No Transaction is written with a `bookedAt` before the end of the close date, by any path. R14 holds it for the writes on which a caller sets `bookedAt`; R16 says why every other write holds it without a check. A flow that books on its outside date books on an open day, which is after the last final day and so after the close date ([outside-date-booking](outside-date-booking.md) R30, accepted 2026-11-30). |
| R14 | **A hand entry on an External account.** On the 13 create routes of [transaction-create-routes.md](transaction-create-routes.md) (step 10 of R4 there), `POST /transactions/transfer`, `POST /transactions/fx` and `POST /transactions/dividend`, a `bookedAt` in the closed period → 400 `errors.BookedAt`. Nothing is written and no idempotency record is stored. It holds for every caller, a SystemAdmin too, and for every type. The check runs in the handler, inside the database transaction, after every leg account is locked and `bookedAt` is known (custody-modes R11), and before the entry check. A transfer and a conversion have one `bookedAt` and two Accounts of one Tenant, so one check decides. `POST /transactions/fx/quote` gives the same 400, so that a quote that is given can be booked; it takes no lock. |
| R15 | **Read under a lock.** A handler that runs the check of R14, R20 or R22 reads the close date with a shared lock on the Tenant row and keeps it until its database transaction ends. The change command of R8 updates that row. So an entry and a close never pass each other: the entry is committed before the close is, or it sees the new date. The Account rows are locked first, in ascending id (leg-accounts R11), then the Tenant row; the change command locks the Tenant row only, so the two cannot block each other in a circle. |
| R16 | **A write at the platform time.** A flow, the approval of an adjustment request, a hand entry on a Custodial account, an account closure and every Reversal book at the platform time, read inside their own database transaction (custody-modes R10, R12; reverse-in-any-order R6). The closed period ends at least one full day earlier (R7), so such a Transaction is always in the open period. These writes run no check and take no lock on the Tenant row. A close never holds up a job. Since [outside-date-booking](outside-date-booking.md) (accepted 2026-11-30) a deposit, a payout, a fill and an in-kind transfer can book at the last instant of an open day before today instead; an open day is after the last final day, so it is in the open period too. On that dated path the flow reads the close date with the shared lock of R15, after the Account lock, and an instant in the closed period does not fit (its R30); at the platform time it takes no lock, as above. |
| R17 | **An entry in the open period is not changed.** It gets the entry check and the ledger replay of backdated-entries as before. Its place is after every Transaction of the closed period, so it restates no leg booked there, unless the leg already differed (R26). An entry can still be backdated inside the open period. |
| R18 | **A replay of an `Idempotency-Key`** returns the original id and runs no check, also when the close date has moved past the entry since (backdated-entries R32). |
| R19 | **The factories.** The `Transaction` factories do not run the check. The seeds build Transactions directly, with dates of their own (custody-modes R7). |

### 4.5 A reverse

| ID | Rule |
| --- | --- |
| R20 | **A reverse by hand (roadmap Q10).** `POST /transactions/{id}/reverse` of a Transaction booked in the closed period → 400. Nothing is written and no idempotency record is stored. It holds on both custody modes, for every type and source, and for every caller. The check runs in the handler after every leg account is locked, with the lock of R15, before the reverse check. The correction is a new entry in the open period: a hand entry with a `bookedAt` there on an External account, or an adjustment request on either custody mode ([adjustments](adjustments.md)). |
| R21 | **Why a reverse is a write in the past.** A Reversal is booked at the platform time, in the open period. But three reads leave a reversed Transaction and its Reversal out, wherever the two fall: the tax year read (tax-year-events R7), the holding walk (ledger-check R5) and the cash walk of an External account (backdated-entries R6). For those reads a reverse takes the original out of the day it was booked on. It would change a closed tax year, and the ledger replay that follows would restate the releasing legs booked after the original, in the closed period too. |
| R22 | **A broken trade.** The flow of trade-settlement R29 does not reverse a fill whose Transaction is booked in the closed period. Nothing is posted and the fill is `Broken` with outcome `NotApplied` and the new hold reason `PeriodClosed`. The reasons are tested in the order `AccountClosed`, `PeriodClosed`, `LaterActivity`, `InsufficientCash`. The flow reads the close date with the lock of R15, in the report's database transaction. It is decided once, when the report is processed (trade-settlement R30): a later reopening does not try it again. A TenantAdmin corrects the account with an adjustment and resolves the break (trade-settlement R31), or, after a reopening that takes the fill out of the closed period, has the break tried again with `POST /orders/{id}/fills/{fillId}/retry-break` ([broken-trade-retry](broken-trade-retry.md) R5–R9). |
| R23 | **A deposit or a payout taken back is not refused.** Three flows reverse a `TransferIn` or a `TransferOut` on a Custodial account: the recall of a deposit ([bank-returns](bank-returns.md) R3), a returned payout ([withdrawals](withdrawals.md) R42) and the undo of a match ([deposit-matching](deposit-matching.md) R30). They keep their rules, whatever period the original is booked in. This refines roadmap Q10. The Reversal is booked at the platform time, and on a Custodial account every read of cash is as booked, each Transaction counted from its own `bookedAt` (ledger-check R15, account-valuation R5, reverse-in-any-order R17). The two types give no tax event and no income item (tax-year-events R17). So no figure of a closed day changes (example 4). Refusing would leave the cash of the platform out of step with the bank until a person posted an adjustment for the same amount on the same day. |
| R24 | **The one write to a closed Transaction.** The original of R23 gets its single write of `ReversedByTransactionId` (posting R10). No other posted row of the closed period gets a write that this spec allows, but the derived cost of R26. |

### 4.6 What a close guarantees

| ID | Rule |
| --- | --- |
| R25 | **Guaranteed while a period stays closed.** (1) The set of Transactions booked in it gets no new member (R13). (2) None of them is reversed, but a deposit or a payout of a Custodial account by its own flow (R20–R23). (3) So the position of a closed day, cash and quantity as booked (account-valuation R3–R5), and the cost of a closed day ([cost-on-a-past-day](cost-on-a-past-day.md) R3–R9) no longer change, on either custody mode. (4) The tax year read of a closed tax year takes only Transactions booked before the year ended (tax-year-events R6), and all of those are in the closed period. So its tax events and its opening and closing quantity no longer change (tax-year-events R7–R17, R22). A closed day also keeps the price and the rate rows it was closed with: a row stored later is a late row for it, and a read as of that day leaves it out ([closed-day-market-data](closed-day-market-data.md) R5, R10). Not guaranteed: a stored cost that already differed can be restated (R26). On a Custodial account the position of a day that is not closed can still change while it is an open day of the Account ([outside-date-booking](outside-date-booking.md) R32). Because (3) holds, the valuation run stores a closed day of an External account, and the floor of R11 keeps it closed ([closed-day-valuations](closed-day-valuations.md) R3, R9). |
| R26 | **Derived cost is not guarded.** The cost of a releasing leg is derived ([ADR 0022](../adr/0022-derived-cost-restated-in-place.md)), and a ledger replay restates it wherever the leg is booked (ledger-replay R3). By R13 and R20–R22 the holding walk up to the end of the closed period no longer changes. So a releasing leg booked in the closed period is restated only when its stored cost already differed from the walk: on a holding that the ledger check lists as `CostDiffers` (ledger-check R19). A ledger repair, or the next entry or reverse on that holding, restates it once, with a record, and it does not differ again while the period stays closed. `POST /ledger-replays` is not refused by a close. This is the bound that ADR 0022 names for the gain of a sale. |
| R27 | **A fault in the closed period stays.** A holding whose walk has a fault at a leg booked in the closed period (ledger-check R11) cannot be repaired while the period is closed: the missing earlier Transaction cannot be entered (R14) and the Transaction at the fault cannot be reversed (R20). Its cost stays not known, and every new entry and reverse on it is refused as before (backdated-entries R17, R19; reverse-in-any-order R10). An Account whose cash was below 0 at a step of the closed period stays listed by the ledger check. The person who closes can see such a fault first: a TenantAdmin reads the ledger check of the Tenant ([tenant-admin-ledger-reads](tenant-admin-ledger-reads.md)). The way out is a reopening (R8), the repair, and a new close (example 5). Once a day of the period is stored for an External account, the reopening to before it is refused (R11), and the fault stays for good; the correction is a new entry in the open period ([closed-day-valuations](closed-day-valuations.md) R18). |
| R28 | **Nothing is stored or restated by a close.** A close writes the date and its record. It posts no Transaction, restates no leg, stores no valuation and changes no report execution. The valuation run stores the closed days of External accounts later ([closed-day-valuations](closed-day-valuations.md) R23). The ledger check and the ledger replay reads do not change, and say nothing about the close date. |

### 4.7 Reads, existing data and refusals

| ID | Rule |
| --- | --- |
| R29 | **The Tenant item** gains `closedThrough`: the close date as `yyyy-MM-dd`, or `null`. It is on `GET /tenants/by-code/{code}`, `GET /tenants/{id}` and each item of `GET /tenants`, with their access as it is ([tenants](tenants.md) R1, R1a): a TenantAdmin and an Adviser read it for their own Tenant, a SystemAdmin for any. `POST /tenants` and `PUT /tenants/{id}` do not take it: only R8 changes the date. A Customer has no read of it and no write that it bounds. |
| R30 | **The records.** `GET /period-close/changes` → the list envelope of `{ id, kind, closedThroughBefore, closedThroughAfter, note, changedBy, changedAt }`, newest `changedAt` first, then the newest record. `kind` is `Close` or `Reopen`; the two dates are `yyyy-MM-dd` or `null`; `changedBy` is `{ id, name }` of the TenantAdmin. `GET /period-close/changes/{id}` → the same item; a missing record or one of another Tenant → 404. Both reads write nothing. |
| R31 | **The Transaction item does not change.** It has no field that says it is booked in the closed period. A client compares its `bookedAt` with the `closedThrough` of the Tenant item. |
| R32 | **Other reads do not change.** The valuation read, the threshold test, FIF income, the reports and the ledger check answer as before and mark nothing as final. The tax year read and the two tax reports mark a closed tax year since [closed-tax-year](closed-tax-year.md) (its R4, R9, R10); nothing marks one as final. What the other reads do with a closed day is for a follow-up to each (§2 Out). The valuation of a day, the tax year read and the fold of funds under management read a closed day with the price and rate rows stored before it was closed since [closed-day-market-data](closed-day-market-data.md) (its R5, R7). The stored valuations answer the closed days of External accounts since [closed-day-valuations](closed-day-valuations.md) (R19). |
| R33 | **Existing data.** No posted row is changed by this slice. The script adds a nullable column, a table and one more value to a CHECK. Every Tenant starts with no close date, so nothing is refused until a TenantAdmin closes. A fill that ended `NotApplied` keeps its reason. |
| R34 | **Refusals.** Every refusal of this spec is a 400 with the message of the table below, under the key shown. No problem code. Nothing is written. A date in a message is a UTC date. When this spec and another rule both refuse one request, which message the response carries is not fixed. |

Messages of R34:

| Rule | Case | Key | Message |
| --- | --- | --- | --- |
| R8 | Not a date | `ClosedThrough` | `closedThrough must be a date (yyyy-MM-dd) or null.` |
| R8 | Later than the last final day | `ClosedThrough` | `closedThrough cannot be later than 2026-04-08 (UTC), the last final day.` |
| R7 | A close on or after the next day to price of a managed fund that has a unit; with several such funds, the one with the earliest day ([fund-units.md](fund-units.md) R39; accepted 2026-12-25, landed 2026-12-26) | `ClosedThrough` | `The unit price of North Balanced Fund is not settled for 2027-02-11 yet. The period can be closed through 2027-02-10.` |
| R8 | The same date as the current one | `ClosedThrough` | `The period is already closed through 2026-03-31.` |
| R8 | `null` when there is no close date | `ClosedThrough` | `No period is closed.` |
| R8 | A reopening without a note | `Note` | `A note is required to move the close date back.` |
| R11 | A reopening to before the stored-through date, or to `null` while there is one ([closed-day-valuations](closed-day-valuations.md) R25) | `ClosedThrough` | `The close date cannot move back before 2026-03-31 (UTC): valuations of External accounts are stored through that day.` |
| R14 | A hand entry dated in the closed period | `BookedAt` | `The period is closed through 2026-03-31 (UTC). bookedAt must be 2026-04-01T00:00:00Z or later.` |
| R20 | A hand reverse of a Transaction booked in the closed period | empty key | `This transaction was booked in a period that is closed through 2026-03-31 (UTC) and cannot be reversed. Enter the correction as a new transaction.` |

Policies: `period-close.manage` (new, TenantAdmin). `transactions.create` and `tenants.read` cover the other routes, as today.

---

## 5. Domain

The names of new types and members are working names; the landing notes fix them.

| Type | Kind | Change |
| --- | --- | --- |
| `Tenant` | Aggregate (existing) | Gains `ClosedThrough`, a date or none. New `ChangeCloseDate(closedThrough, note, lastFinalDay, storedThrough, changedBy, changedAt)` → `CloseDateChange`: R7, R8 and R11. It throws for the same value, for a date after the last final day, for a reopening to before `storedThrough` or to none while it is set, and for a reopening without a note |
| `CloseDateChange` | Entity (new, `src/Domain/Entities`) | `PublicId`, the Tenant, `Kind`, `ClosedThroughBefore`, `ClosedThroughAfter`, `Note`, the person, `ChangedAt`. Built only by `Tenant.ChangeCloseDate`. No method changes it |
| `CloseDateChangeKind` | Enum (new) | `Close = 0`, `Reopen = 1` |
| `ClosedPeriod` | Static (new, `src/Domain/Ledger`) | `Contains(closedThrough, instant)`: whether the instant is before `LedgerDay.End(closedThrough)`; `false` with no close date (R5). `OpensAt(closedThrough)`: the first instant of the open period, for the message of R14. It reads no clock and no store |
| `FillBreakHoldReason` | Enum (existing) | Gains `PeriodClosed = 3` (R22). The other values keep their numbers |
| `Transaction` | Aggregate (existing) | No change. The factories and `Reverse` do not know the close date (R19) |
| `LedgerDay`, `ValuationRules`, `TaxYear` | Existing | No change. `ClosedPeriod` calls `LedgerDay.End`; the command passes `ValuationRules.LastFinalDay` |
| `HoldingWalk`, `CashWalk`, `HoldingRebuild`, `HoldingReverse` | Existing | No change |

```text
change of the close date                                                        (R8)
  same value as now                         refused
  a date after the last final day           refused                             (R7)
  later than now, or now is none            Close
  earlier than now, or none                 Reopen; a note is required
  accepted                                  Tenant.ClosedThrough = the value;
                                            one CloseDateChange                 (R9)

a write, with the close date read under the lock of R15
  hand entry, External account              bookedAt in the closed period       (R14)
                                            -> 400
  hand reverse                              original booked in the closed       (R20)
                                            period -> 400
  break of a fill                           fill booked in the closed period    (R22)
                                            -> NotApplied, PeriodClosed
  every write at the platform time          no check                            (R16)
  recall, returned payout, undo of a match  no check                            (R23)
```

Invariants:

- `Tenants.ClosedThrough` equals `ClosedThroughAfter` of the Tenant's latest close date change, or is none when there is no change.
- A `Close` has a date after, and a date before that is earlier or none. A `Reopen` has a date before, a date after that is earlier or none, and a note.
- At the moment a change is accepted, its `ClosedThroughAfter` is not later than the last final day.
- No Transaction is written with a `bookedAt` in the closed period of its Tenant (R13).
- `ClosedPeriod.Contains(none, instant)` is `false` for every instant.

Domain events: none.

[domain-model.md](../domain-model.md) has the Tenant member, `CloseDateChange` and `ClosedPeriod` (§12).

---

## 6. Database

Forward only. Do not add EF migrations.

### 6.1 Script `0067_period_close.sql`

| Table | Change | Index / FK |
| --- | --- | --- |
| `Tenants` | Add `ClosedThrough date NULL`. No default; the rows that exist get `NULL` (R33) | None |
| `CloseDateChanges` | New, the columns below | PK `Id`. Unique `PublicId`. Unique `(TenantId, Id)`. FK `TenantId` → `Tenants` RESTRICT. FK `(TenantId, ChangedByUserId)` → `Users (TenantId, Id)`. Index `(TenantId, ChangedAt DESC)` |
| `OrderFills` | `CK_OrderFills_BreakHoldReason` becomes `BETWEEN 0 AND 3` (R22) | None |

`CloseDateChanges`:

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | int identity | no | |
| PublicId | uniqueidentifier | no | |
| TenantId | int | no | |
| Kind | int | no | `CloseDateChangeKind`, CHECK 0–1 |
| ClosedThroughBefore | date | yes | |
| ClosedThroughAfter | date | yes | |
| Note | nvarchar(200) | yes | |
| ChangedByUserId | int | no | A TenantAdmin of the Tenant |
| ChangedAt | datetimeoffset | no | The platform time |
| Created, CreatedBy, LastModified, LastModifiedBy | | | The audit columns. `LastModified*` stay null |

CHECKs: a `Close` (`Kind = 0`) has `ClosedThroughAfter` set, and `ClosedThroughBefore` null or earlier than it. A `Reopen` (`Kind = 1`) has `ClosedThroughBefore` set, `ClosedThroughAfter` null or earlier than it, and `Note` set. The two CHECKs together refuse a row whose two dates are equal.

No change to `Transactions` or its legs. The guard is not a constraint: a CHECK cannot read another table, and the seeds write dated rows directly (R19).

The guard reads one column of one `Tenants` row by its key. No index is added.

[database-design.md](../database-design.md) has the column and the table (§12).

---

## 7. Application use cases

The names of new helpers are working names; the landing notes fix them.

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `ChangeCloseDate` | new PublicId | R1, R7–R12. Reads the clock once, holds the Tenant row exclusively, reads the stored-through date (R11), updates the Tenant row and adds the record in one database transaction |
| Query | `GetCloseDateChanges` | list envelope | R1, R30 |
| Query | `GetCloseDateChangeById` | item | R1, R30 |
| Helper | `ClosedPeriodGuard` (new, `Application/Transactions`) | — | `ReadAsync(db, tenantId)`: the close date under the shared lock of R15. `EnsureOpen(closedThrough, bookedAt)`: the 400 of R14. `EnsureNotClosed(closedThrough, original)`: the 400 of R20 |
| Command | The create commands of [transaction-create-routes.md](transaction-create-routes.md) §7 (through `HandEntry`), `CreateInternalTransfer`, `CreateFxConversion`, `CreateDividend` (existing) | unchanged | On an External account, after `BookedAtByCustody.Resolve`: the guard of R14, then the entry check as today. On a Custodial account nothing is added (R16) |
| Query | `GetFxConversionQuote` (existing) | unchanged | The 400 of R14 for an External pair, from a plain read of the close date |
| Command | `ReverseTransaction` (existing) | unchanged | After the leg accounts are locked: the guard of R20, on both custody modes |
| Service | `PostOrderFills.BreakAsync` (existing) | unchanged | After `AccountClosed` and before the reverse check: the guard of R22 |
| Service | `BankRecalls`, `BankPayouts`, `UnmatchStatementLine` (existing) | unchanged | No change (R23) |
| Query | `GetTenantByCode`, `GetTenantById`, `GetTenants` (existing) | the item with `closedThrough` | R29 |
| Port | `IApplicationDbContext` (existing) | — | Gains a read of the Tenant row with a shared lock held to the end of the database transaction, beside `LockAccountAsync` |
| Security | `RolePermissions` | — | `period-close.manage` for TenantAdmin |

Where each rule lives:

| Rule | Where |
| --- | --- |
| Close or reopening, the last final day, the note (R7, R8) | `Tenant.ChangeCloseDate` |
| The record (R9) | `CloseDateChange`, added by `ChangeCloseDate` |
| Whether an instant is in the closed period (R5) | `ClosedPeriod.Contains` |
| The lock (R15) | `ClosedPeriodGuard.ReadAsync` and the Infrastructure read |
| The 400 of an entry and of a reverse (R14, R20) | `ClosedPeriodGuard`, called by the five handlers |
| The hold reason (R22) | `PostOrderFills.BreakAsync` |
| Scope and the 404 (R1) | The current tenant of the caller, as the other TenantAdmin resources do |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| POST | `/period-close/changes` | `period-close.manage` | 201 `{ "id" }` | 400 / 401 / 403 |
| GET | `/period-close/changes` | `period-close.manage` | 200 envelope | 401 / 403 |
| GET | `/period-close/changes/{id}` | `period-close.manage` | 200 item | 401 / 403 / 404 |

Rules of this spec on existing routes:

| Method | Route | Rule from this spec |
| --- | --- | --- |
| POST | `/transactions`, `/transactions/transfer`, `/transactions/fx`, `/transactions/dividend` | On an External account a `bookedAt` in the closed period → 400 `errors.BookedAt` (R14) |
| POST | `/transactions/fx/quote` | The same 400 (R14) |
| POST | `/transactions/{id}/reverse` | An original booked in the closed period → 400 (R20) |
| GET | `/tenants/by-code/{code}`, `/tenants/{id}`, `/tenants` | The item gains `closedThrough` (R29) |
| GET | `/orders/{id}` and every read with a fill item | `break.holdReason` can be `PeriodClosed` (R22; trade-settlement R34) |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20 max 100.

### 8.1 Bodies

A close, `POST /period-close/changes` (C1 of example 3):

```json
{
  "closedThrough": "2026-03-31",
  "note": null
}
```

A reopening (C2):

```json
{
  "closedThrough": "2026-02-28",
  "note": "Sale of 20 March has the wrong quantity"
}
```

`"closedThrough": null` with a note opens everything.

The item of C2, on `GET /period-close/changes` and `GET /period-close/changes/{id}`:

```json
{
  "id": "<close date change publicId>",
  "kind": "Reopen",
  "closedThroughBefore": "2026-03-31",
  "closedThroughAfter": "2026-02-28",
  "note": "Sale of 20 March has the wrong quantity",
  "changedBy": { "id": "<user publicId>", "name": "Tina Admin" },
  "changedAt": "2026-04-20T02:14:09Z"
}
```

The Tenant item, the new field only (the others as tenants §8.1):

```json
{
  "closedThrough": "2026-03-31"
}
```

It is `null` for a Tenant with no close date.

### 8.2 Errors

No problem code. Every refusal of this spec is an ordinary validation 400 with the key and the message of R34.

The refused entry of example 1:

```json
{
  "status": 400,
  "errors": {
    "BookedAt": ["The period is closed through 2026-03-31 (UTC). bookedAt must be 2026-04-01T00:00:00Z or later."]
  }
}
```

Cross-tenant or wrong-collection id → **404**, not 403.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for field rules.

---

## 9. UI

None in this slice. No Adviser Portal page sets the close date; a TenantAdmin calls the routes through the Adviser Portal BFF, which gets the prefix `/period-close` on its allow-list ([bff-adviser-portal](bff-adviser-portal.md) R20). The entry forms and the Reverse button do not change: a refused request shows the message of R34, as every other 400 of these routes does. `closedThrough` is on the Tenant item the portal shell already reads.

A settings page for the close date, a hint under the `bookedAt` field, and a Reverse button that is hidden for a closed Transaction are page contract work, not part of this slice. They are [adviser-portal-period-close](../adviser-portal/adviser-portal-period-close.md) (accepted 2026-11-30). The Period close page names the stored-through date of the External accounts and the earliest date a reopening can choose since [adviser-portal-closed-day-valuations](../adviser-portal/adviser-portal-closed-day-valuations.md) (accepted 2026-12-01), which also gives the stored days of an External account a page in both portals. The Customer Portal does not change. The Back Office shows the close date on the Tenant page, read only, and marks a fault or a cash step below 0 that is booked in the closed period on its Ledger check page: [back-office-ledger](../backoffice/back-office-ledger.md) (accepted 2026-11-30).

### 9.1 Seeds and hosting

No change to `TestSeed`, the demo seed, AppHost or the VPS. No Tenant is given a close date by a seed. Nothing runs at start-up. `TestSeed` writes its Development rows through the factories, with dates of its own (R19); a Development Tenant that a person closes keeps those rows.

---

## 10. Tests

| Project | Assert |
| --- | --- |
| Domain.UnitTests (`Ledger/ClosedPeriodTests`) | R5: with the close date 31 March, `2026-03-31T23:59:59Z` is in the closed period and `2026-04-01T00:00:00Z` is not; no close date contains nothing; the five instants of example 2 for the close dates 30 and 31 March; `OpensAt` is 00:00 UTC of the day after |
| Domain.UnitTests (`Entities/TenantCloseDateTests`) | R7, R8: the six rows of example 3 with their kinds, dates and refusals; a close from none; a reopening to none; a reopening without a note, and with a note of spaces only; a note of 201 characters; a date on the last final day is accepted and the day after it is refused; a new Tenant has no close date; the record carries the person and the time it was given |
| Application.FunctionalTests (`PeriodClose/ChangeCloseDateTests`, `GetCloseDateChangesTests`) | No Bearer → 401 not 302; Adviser, Customer and SystemAdmin → 403; a disabled tenant → 403; a body with `tenantId` → 400. Example 3 through the API: each row, the message of each 400, the three records newest first with the item of §8.1, and `closedThrough` on `GET /tenants/by-code/{code}` after each change. A second identical request → 400 and no second record. Two-tenant fixture: a close of one Tenant leaves the other's date and entries as they are; the other Tenant's record id → 404 |
| Application.FunctionalTests (`Transactions/ClosedPeriodEntryTests`) | Example 1 on an External account: the three `Buy` requests, with the body of §8.2 for the first, no Transaction and no idempotency record for a refused one, and H4 restated to −275 by the accepted one. The same 400 on `/transactions/transfer`, `/transactions/fx`, `/transactions/fx/quote` and `/transactions/dividend`, and for a SystemAdmin. An entry accepted before a close replays its `Idempotency-Key` after it. Between C2 and C3 of example 3 the entry of 20 March is accepted and one of 27 February is refused. A Tenant with no close date refuses nothing |
| Application.FunctionalTests (`Transactions/ClosedPeriodReverseTests`) | Example 1: the reverse of H3 → 400 with the message of R34 and nothing written; the reverse of H4 → 201. After the reopening of example 3 the reverse of H3 → 201. A cash-only `TransferIn` booked in the closed period on an External account → 400. A `Manual` Transaction booked in the closed period on a Custodial account → 400 |
| Application.FunctionalTests (`Custody/ClosedPeriodFlowTests`, `TradeSettlements/BrokenTradeDecisionTests`; the flows are those of `BankFeed/` and `StatementLines/`) | Example 4, with the clock moved: after the close a matched deposit is posted; the recall of D2 posts its Reversal, and the valuation of 31 March still counts the 500; a returned payout and an undone match of a closed original post their Reversals; the break of F1 ends `NotApplied` with `PeriodClosed` and posts nothing; with the Account Closed as well the reason is `AccountClosed`; a break of a fill booked in the open period is reversed as before; a reopening leaves the held break as it is |
| Application.FunctionalTests (`LedgerReplays/`) | Example 5 with rows inserted directly: after a close through 31 March a ledger repair restates J2 to −520 and writes its record; an entry on `WWW` is refused as before the close, and after a reopening the earlier `StockIn` is accepted |
| Infrastructure.IntegrationTests (`AppliedSchema/PeriodCloseSchemaTests`) | `Tenants.ClosedThrough` is nullable with no default. `CloseDateChanges`: the keys, the FKs and each CHECK of §6.1: a `Close` with no date after, a `Close` whose date after is not later, a `Reopen` with no date before, a `Reopen` without a note, two equal dates, a kind of 2. `OrderFills` takes a break hold reason of 3 and refuses 4. The tenant composite key tests cover the new table |
| Application.FunctionalTests (`Bff/`) | `/api/period-close/changes` is proxied to `webapi` for a signed-in TenantAdmin; an Adviser gets the 403 of `webapi` |

The partitions of this slice are `PeriodClose`, `Transactions`, `Tenants`, `Custody`, `TradeSettlements`, `Broker`, `BankFeed`, `StatementLines`, `LedgerReplays` and `Bff` on Application.FunctionalTests, and all of Infrastructure.IntegrationTests, because it adds a script.

---

## 11. Locked in this spec

No new ADR. [ADR 0022](../adr/0022-derived-cost-restated-in-place.md) names period close as what bounds the restatement of an old leg; R26 says how far that bound goes. Its consequences section points here (§12).

| Item | Lock |
| --- | --- |
| The close date | One UTC date per Tenant, or none; not later than the last final day; for every Account of both custody modes |
| The closed period | Every instant before 00:00 UTC of the day after the close date |
| Who | A TenantAdmin, `period-close.manage` |
| A change | One command for a close and a reopening; a note on a reopening; one record per change, never changed |
| A new Transaction | Not booked in the closed period: a 400 on the create routes with a caller's `bookedAt`; every other write is at the platform time and needs no check |
| A reverse | Refused by hand for a Transaction booked in the closed period; a broken trade is held with `PeriodClosed`; the flows that take back a deposit or a payout are not refused |
| Derived cost | Not guarded. A closed leg is restated only when it already differed |
| Reads | `closedThrough` on the Tenant item; the records under `/period-close/changes`; nothing else |
| Script | `0067_period_close.sql` |
| Problem codes, events, ports, jobs, settings | None |

### Points confirmed

Confirmed on 2026-11-30, every one as recommended. Each point states the recommendation, written into the rules above, and the alternative that was not taken.

1. **The unit is a UTC date** (R5, R6). This answers the point roadmap LR6 left open. Recommended: a valuation day, a position of a day, a cost of a day and a stored valuation are all UTC days, so a closed day is one whose every figure is covered; a month end and a tax year are dates a person can pick. Alternative: a tax year as the unit, which ends at 11:00 UTC and so cuts a valuation day in two; or month ends only, which forbids nothing useful.
2. **Not later than the last final day** (R7). Recommended: a closed day then has final prices and rates, as a stored day has, and the platform time is always more than a day past the closed period, so no flow needs a check or a lock (R16). Alternative: any day before today, with every flow reading the close date under the lock.
3. **One date for the whole Tenant, both custody modes** (R5). Recommended: the tax year read and a report cover every Account of a Customer, so a date per Account would leave a closed year open through another Account. On a Custodial account the date changes nothing but the reverse of a fill. Alternative: External accounts only, or a date per Account.
4. **A TenantAdmin only, with a new permission; a SystemAdmin reads the date and cannot change it** (R1). This is roadmap Q9. Recommended: the books are the firm's, as interest rates and withdrawals approvals are. Alternative: a SystemAdmin too, with `tenantId` in the body, for support.
5. **One command for a close and a reopening, and a record for each** (R8, R9). Recommended: both are a change of one date, and the kind follows from the direction; an append-only record is how the ledger replay keeps its trace. A note is required to move back and optional to move forward. Alternative: `PUT /tenants/{id}`, which is a SystemAdmin route and keeps no history; or two commands.
6. **A close reads no ledger** (R10). Recommended: a close is a statement by the firm, and a check of every holding of the Tenant inside the command is slow and can fail for one old row. The ledger check is there to be read first. Alternative: refuse a close while the ledger check lists a holding or an Account with a step in the period to be closed, so that "closed" also means "can be walked" (R27).
7. **A reopening needs no check yet** (R11; replaced by [closed-day-valuations](closed-day-valuations.md) R15, accepted 2026-11-30). This is roadmap Q9: a learning project needs a way out of a wrong close. Recommended: nothing stored relies on a closed day in this slice. The follow-up that stores valuations of External accounts must add its floor. Alternative: a floor now, such as never before a tax year that has a report execution, which guards something this slice does not make final.
8. **The check is on the create routes with a caller's `bookedAt`; nothing is added to the factories** (R14, R16, R19). Recommended: it is where custody-modes R11 and the entry check already are, and the seeds and the flows keep building Transactions directly. Alternative: a check in the Domain factory or in the save, for every write, which needs the close date in every flow and in every seed.
9. **The close date is read under a shared lock on the Tenant row** (R15). Recommended: without it an entry that read "open" can be committed after a close, and the follow-ups rely on the rule having no gap. The lock is one row, shared between entries, and held by the change command for one update. Alternative: a plain read, and accept the gap of one request.
10. **A hand reverse is refused for every type, on both custody modes** (R20). This is roadmap Q10. Recommended: one rule a person can remember; the correction with a date in the open period is always possible. Alternative: refuse only the types that a read with the pair left out uses, which lets a cash-only Transaction of an External account be reversed and changes what the entry check walks in the closed period.
11. **A broken trade in the closed period is held, not reversed** (R22). Recommended: a fill is an acquisition or a disposal of its tax year, and its reverse restates the legs after it; that is what the close is for. It can happen only for a fill that is closed before it settled, so it is rare. Alternative: let the flow reverse, because the broker's word is a fact, and accept that a closed tax year changes.
12. **The flows that take back a deposit or a payout are not refused** (R23). This refines roadmap Q10, which says "no" without this case. Recommended: on a Custodial account such a Reversal is an event of its own day in every read, so it is already "a new entry in the open period", and it changes no figure of a closed day; refusing turns three working flows into hand work with no gain. Alternative: one rule for every reverse, with a new unmatched reason for a recall and a returned payout, and a 400 on the undo of a match.
13. **Derived cost is not guarded** (R26). Recommended: a stored cost that differs from the walk is wrong against the facts, and the facts of a closed period are what the close fixes; a repair makes the two agree, once. Stopping a ledger replay at the close date would leave the `Holdings` row and the sum of the legs apart (roadmap W7). Alternative: refuse `POST /ledger-replays` for a holding with a leg to restate in the closed period.
14. **`closedThrough` on the Tenant item, and no field on a Transaction** (R29, R31). Recommended: it is an attribute of the Tenant, and both roles that enter Transactions already read that item. One date and a comparison tell a client everything. Alternative: `GET /period-close` as its own read; a `closed` flag on every Transaction item, as the `reversible` flag that reverse-in-any-order left out.
15. **A 400 with a message, no problem code** (R34). Recommended: as every refusal of the entry check and the reverse check; the message names the date and the first instant that is accepted. Alternative: the code `period-closed`, for a client that wants to react to it.
16. **The tax year read, the valuations and the reports do not change** (R32). Roadmap LR6 says each is a follow-up to its own spec. Recommended: this slice makes the past stop changing; what to store or print because of it is a decision of each reader. Alternative: `closed: true` on the tax year read in this slice.
17. **Three glossary terms: "Period close", "Close date" and "Closed period"** (§12). Recommended: the first is the name of the feature that other docs already use; the second is the date and the field; the third is what the rules test, with "open period" defined in its entry. "Close date change" and "reopening" are explained inside the first. Alternative: "Close date change" as a fourth term.
18. **No portal page; the BFF prefix is added** (§9). Recommended: the routes are usable by a TenantAdmin from the first day through the BFF, and a page is a page contract of its own. Alternative: leave the prefix out until the page exists, so that only a script can call the routes.

### Found while writing

- **A fault in a closed period is locked in.** Before a close, a holding that the ledger check lists with a fault can be repaired by entering the missing Transaction or by reversing the one at the fault. After it, neither is possible until the date moves back (R27). The same holds for an Account whose cash was below 0 at a closed step. Closed by [tenant-admin-ledger-reads](tenant-admin-ledger-reads.md) (accepted 2026-11-30): a TenantAdmin reads the ledger check of the Tenant, so the person who closes can see this first.
- **A new External account cannot bring history older than the close date.** The date is the Tenant's, so a firm that starts to record an outside account after a close enters its balances with `Opening` and `OpeningHoldings` dated in the open period, or moves the date back first. backdated-entries R5 allowed any date.
- **A tax year can only be closed with the first 13 hours of the next one** (R6, example 2). A Transaction booked between 11:00 and 24:00 UTC on 31 March belongs to the new tax year and is closed with the old one.
- **A close does not stop a tax year from changing by itself.** tax-year-events R32 names three causes: a backdated entry, a reverse, and a price or rate row inserted later. This slice removes the first two for a closed year; [closed-day-market-data](closed-day-market-data.md) removes the third.
- **Stored valuations of Custodial accounts were already right.** A stored day of a Custodial account is read as booked, and R23 keeps it so: a recalled deposit does not contradict the stored days before the recall.
- **The broken trade case is narrow.** A fill settles within days and a break after settlement is out of scope (trade-settlement R27), while a close date is at least two days old. `PeriodClosed` needs a close made between a fill and its break.
- **The entry check reads less.** An entry in the open period is placed after every step of the closed period, so the steps it walks are all in the open period. A checkpoint at the close date could shorten the walks (roadmap §6); it is not part of this slice.
- **`RecallNotCovered` and the other hold paths are not used here.** R23 leaves the three cash flows as they are, so no unmatched reason is added.
- **An adjustment is the correction on a Custodial account.** It is booked at the platform time and is never reversed (adjustment-review R15), so it is always in the open period and never meets R20.

Still open, not this slice:

- A closed tax year on the tax year read and on the FIF report and the income summary ([tax-year-events](tax-year-events.md), [fif-report](fif-report.md); fif-roadmap Q15): [closed-tax-year](closed-tax-year.md) (accepted 2026-11-30)
- A guard on price and rate rows of a closed day: [closed-day-market-data](closed-day-market-data.md) (accepted 2026-12-01)
- An Adviser Portal page for the close date, the hint at `bookedAt`, and the Reverse button of a closed Transaction: [adviser-portal-period-close](../adviser-portal/adviser-portal-period-close.md) (accepted 2026-11-30)
- A read of the ledger check for a TenantAdmin before a close: [tenant-admin-ledger-reads](tenant-admin-ledger-reads.md) (accepted 2026-11-30)
- A checkpoint at the close date for the walks
- Review of a close or a reopening by a second person

---

## 12. Changes to other docs

Made when this spec was accepted (2026-11-30). Each doc was changed in place.

| Doc | Change |
| --- | --- |
| [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) | §5 LR6: the spec line. §7: Q9 and Q10 are written as rules here, with the refinement of R23; the unit is answered. §2: "Period close", "`bookedAt` on an External account" and "Reversal". §3 target 5. §8 row LR6: accepted. §9: the docs this spec changed |
| [valuation-roadmap.md](../roadmaps/valuation-roadmap.md) | §6 "Period close" and Q6: the close date exists; stored valuations of External accounts are a follow-up |
| [fif-roadmap.md](../roadmaps/fif-roadmap.md) | §1.2 and Q15: a backdated entry and a reverse no longer reach a closed tax year; marking a year is a follow-up |
| [custodial-roadmap.md](../roadmaps/custodial-roadmap.md) | X3 and its two tracking rows: accepted as period-close |
| [posting.md](posting.md) | R11: a Transaction booked in the closed period is not reversed by hand. R24: a `bookedAt` in the closed period is refused on an External account. §8.2. History row |
| [custody-modes.md](custody-modes.md) | R11: the close date bounds the caller's `bookedAt`. R12: the platform time is always in the open period. History row |
| [backdated-entries.md](backdated-entries.md) | R5: how far back an entry is dated is bounded by the close date. §2 Out, point 13 and "Still open": closed by this spec |
| [reverse-in-any-order.md](reverse-in-any-order.md) | R4 and R24: the close date bounds a reverse, and `PeriodClosed` comes before `LaterActivity`. §2 Out, "Found while writing" and "Still open": closed by this spec |
| [trade-settlement.md](trade-settlement.md), [orders.md](orders.md) | trade-settlement R30: the hold reason `PeriodClosed` and its place in the order. The fill item of orders: the new value. History rows |
| [internal-transfers.md](internal-transfers.md), [fx-conversions.md](fx-conversions.md), [external-income.md](external-income.md) | The rule of `bookedAt` on each create route, and on the FX quote: the 400 of R14 here |
| [tenants.md](tenants.md) | The item and §8.1: `closedThrough`, read only on these routes. History row |
| [bank-returns.md](bank-returns.md), [deposit-matching.md](deposit-matching.md), [withdrawals.md](withdrawals.md) | A note at bank-returns R3, deposit-matching R30 and withdrawals R42: not bounded by the close date (R23 here). No rule changes |
| [tax-year-events.md](tax-year-events.md) | R32: on an External account an entry is no longer dated into a closed tax year, and no Transaction of one is reversed. §2 Out and "Still open" |
| [fif-report.md](fif-report.md), [fif-income.md](fif-income.md), [tax-cost-threshold.md](tax-cost-threshold.md), [income-summary.md](income-summary.md) | "Still open": period close exists; the printed statement about a later run is unchanged until its follow-up |
| [account-valuation.md](account-valuation.md), [cost-on-a-past-day.md](cost-on-a-past-day.md) | account-valuation R8 and cost-on-a-past-day R12: the position and the cost of a closed day of an External account no longer change. "Still open" |
| [valuation-run.md](valuation-run.md) | §2 Out and "Still open": the close date exists; External accounts stay a follow-up |
| [ledger-check.md](ledger-check.md), [ledger-replay.md](ledger-replay.md) | §2 Out and "Still open": point here. ledger-replay R32 and R35: a repair is not refused by a close, and restates a closed leg only when it already differed. ledger-check R23: a fault in the closed period needs a reopening |
| [adr/0022](../adr/0022-derived-cost-restated-in-place.md) | Consequences: the bound is period-close R26 |
| [bff-adviser-portal.md](bff-adviser-portal.md) | §8.3: the prefix `/period-close`. History row |
| [api-design.md](../api-design.md) | §3.1: `period-close.manage`. §6: the catalog row. §7: the routes, the Tenant item, and the 400 on the create routes and reverse. Change log |
| [domain-model.md](../domain-model.md) | The Tenant section: `ClosedThrough` and `ChangeCloseDate`. `CloseDateChange`, `ClosedPeriod`, `FillBreakHoldReason.PeriodClosed`. Change log |
| [database-design.md](../database-design.md) | `Tenants.ClosedThrough`; `CloseDateChanges`; the CHECK of `OrderFills`. Change log |
| [glossary.md](../glossary.md) | "Period close", "Close date" and "Closed period" become accepted. "Backdated entry", "Reverse check", "Valuation day", "Last final day", "Tax year" and "History floor date": the close date. "Ledger replay": period close is built |
| [features/README.md](README.md), [future-plans.md](../future-plans.md) §9, [README.md](../README.md) | Status: LR6 accepted |

---

## 13. Suggested commits

Removed when the slice landed (2026-11-30). The commits are in git.

---

## 14. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/period-close.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-11-30 | [closed-day-valuations.md](closed-day-valuations.md) | R11: replaced by the floor of the stored-through date. R8 and R34: the new 400. R25: a closed day of an External account is stored. R27: a fault in a closed and stored period stays. R28, R32: a close stores nothing, the run does. §2 Out, point 7 and "Still open": closed. §5, §7: `ChangeCloseDate` |
| 2026-11-30 | [closed-tax-year.md](closed-tax-year.md) | R6: the tax year read uses the definition. R32: the tax year read and the two reports mark a closed tax year. §2 Out and "Still open": closed by that spec |
| 2026-11-30 | [tenant-admin-ledger-reads.md](tenant-admin-ledger-reads.md) | R10: a TenantAdmin can read the ledger check before a close; it is still advice. R27: the person who closes can see the fault first. "Found while writing" and "Still open": closed by that spec |
| 2026-12-01 | [closed-day-market-data.md](closed-day-market-data.md) | R25: a price or a rate row inserted later is no longer in "Not guaranteed". R32: the reads of a closed day. §2 Out, "Found while writing" and "Still open": closed by that spec |
| 2026-12-01 | [broken-trade-retry.md](broken-trade-retry.md) | R11: a reopening still tries nothing by itself. R22: a TenantAdmin can have the break tried again after a reopening. §2 Out: closed by that spec |
| 2026-12-06 | [transaction-create-routes.md](transaction-create-routes.md) | R14, §2, §7, §11: the create routes under `/transactions` in place of `POST /transactions` and "the four create routes" |
| 2026-12-25 | [managed-funds.md](managed-funds.md) | R5: the close date holds for the Accounts of every Customer and of every managed fund. Accepted and landed |
| 2026-12-25 | [fund-units.md](fund-units.md) | R7, R8, R34: a close date is before the next day to price of every managed fund that has a unit; the message. Accepted, landed 2026-12-26 |
| 2026-12-26 | [fund-dealing.md](fund-dealing.md) | R7: a note, dealing adds no bound. No rule changed. Accepted, landed 2026-12-26 |
| 2026-12-26 | [fund-charges.md](fund-charges.md) | R7: a note, a fund charge adds no bound. No rule changed. Accepted, landed 2026-12-26 |
| 2026-12-27 | [fund-pricing-errors.md](fund-pricing-errors.md) | R7: a note, a pricing error adds no bound. No rule changed. Accepted, landed 2026-12-27 |
