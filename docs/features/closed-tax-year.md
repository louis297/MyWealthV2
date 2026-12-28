---
title: Closed tax year
status: accepted
language: en
owner: ""
created: 2026-11-30
last_updated: 2026-12-28
related:
  - ../roadmaps/ledger-replay-roadmap.md
  - ../roadmaps/fif-roadmap.md
  - ../future-plans.md
  - period-close.md
  - tax-year-events.md
  - tax-cost-threshold.md
  - fif-income.md
  - fif-report.md
  - income-summary.md
  - instrument-tax-attributes.md
  - market-data-history.md
  - reports.md
  - ledger-check.md
  - closed-day-valuations.md
  - fund-tax-statements.md
  - ../adviser-portal/adviser-portal-reports.md
  - ../customer-portal/customer-portal.md
  - ../domain-model.md
  - ../api-design.md
  - ../glossary.md
---

# Closed tax year

Follow-up **LF2** of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.1, the second half of step 5 of its §10.3. It is the follow-up that [period-close](period-close.md) R6 and R32 name, and it answers [fif-roadmap.md](../roadmaps/fif-roadmap.md) **Q15** again: a report says whether its tax year is closed, and what can still change it.

Since period close a tax year `Y` is **closed** when the close date of the Tenant is 31 March `Y` or later (period-close R6). No Transaction is then entered into it and none of it is reversed by hand, so its tax events no longer change (period-close R25). But nothing says so. The tax year read marks nothing, and the FIF report and the income summary print the same sentence for every tax year: a report made later "can differ, when a transaction is entered, changed in date or reversed". For a closed tax year that sentence warns of something that cannot happen.

This slice marks a closed tax year in three places. The tax year read gains `closed` and `closedThrough`. The two PDFs gain a header line. And the statement about a later run has a second form for a closed tax year, which names what can still change the figures: a price or a rate added later, a holding classified differently, and a reopening.

New: two fields on the item of `GET /users/customers/{customerId}/tax-years/{taxYear}`; `ClosedPeriod.CoversTaxYear`; one header line and one statement variant on each of the two PDFs. Changed: the tax year read takes the close date and the ledger at one instant. No script, route, permission, problem code, domain event, port, job, setting or portal page. Nothing is stored.

**Status is `accepted` (2026-11-30).** The twelve points of §11 were confirmed on 2026-11-30, every one as recommended. They are written into the rules. The changes to the docs listed in §12 were made when it was accepted. It is a build contract. Landed 2026-11-30.

Notes from landing:

- §5: `ClosedPeriod.CoversTaxYear(closedThrough, taxYear)` is in `src/Domain/Ledger/ClosedPeriod.cs`. `CustomerTaxYear` carries the close date as an init property `ClosedThrough`, set by a trailing optional parameter `closedThrough` of `Compute`, so every earlier caller of `Compute` is unchanged; `Closed` is computed from it and is not stored on the value.
- §7: `CustomerTaxLedger.ReadAsync` runs the whole read through `IApplicationDbContext.ExecuteInTransactionAsync(IsolationLevel.Snapshot, …)`. The close date is a plain query of `Tenants.ClosedThrough` by key in that transaction, not `ReadClosedThroughAsync`, which takes `HOLDLOCK`. The services the read calls (`AccountPositions`, `ValueAccount`, the stored prices and rates) use the same scoped database context, so their queries are in the same snapshot. Neither caller holds a transaction of its own.
- R9, R10: the header line is `TaxReportFormat.ClosedLine(year)`, shared by the two reports. Each statement chooses its form from `Closed` and `ClosedThrough` of the one read.
- §8.1: the two fields are between `ledgerReadAt` and `holdings`. The item shape test of tax-year-events (`TaxYears/GetCustomerTaxYearTests`) names them.
- §10: the domain cases are `Ledger/ClosedPeriodTests` and `Tax/CustomerTaxYearClosedTests`. The functional cases of the read are `TaxYears/ClosedTaxYearTests`, with a world of its own: one External NZD account holding `TTT`. The report cases are in `Reports/Tax/CustomerFif/CustomerFifReportTests` and `Reports/Tax/CustomerIncomeSummary/CustomerIncomeSummaryReportTests` (Application.UnitTests), and in `Reports/Tax/CustomerFif/GenerateCustomerFifTests` and `Reports/Tax/CustomerIncomeSummary/GenerateCustomerIncomeSummaryTests` (functional), which close the ledger of the worked examples through `POST /period-close/changes`.
- Not tested: a change of the close date between two queries of one read. The snapshot is the guarantee; the functional tests cannot interleave a write inside one read.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| The tax year read of a closed tax year | Answers as for any tax year; says nothing about the close (period-close R32) | `closed` `true`, with the close date (R4) |
| The tax year read of a tax year that is not closed | — | `closed` `false`, with the close date or `null` (R4) |
| The header of the FIF report and of the income summary | No line about the close | One line: the close date, and whether the tax year is closed (R9, R10) |
| The statement about a later run | One sentence for every tax year | The same sentence for a tax year that is not closed. A second sentence for a closed one (R9, R10) |
| When the close date and the ledger are read | — | At one instant, so the mark belongs to the figures beside it (R5) |
| A report of a tax year that is not closed | Made | Made, as before (R11) |
| A report made before a reopening | — | Unchanged. It says what was true when it was made (R7) |

The rule that distinguishes this slice: it says "closed", not "final". A closed tax year gets no new Transaction and loses none. Its figures can still change in three ways, and each report names them.

### 1.1 Worked examples

Roadmap W10 asks for worked examples before the spec. All times are UTC.

**Example 1: which tax years are closed.** Tax year `Y` ends at 11:00 UTC on 31 March `Y` (tax-year-events R3). The closed period ends at 00:00 UTC of the day after the close date (period-close R5).

| Close date of the Tenant | Tax year 2025 | Tax year 2026 | Tax year 2027 |
| --- | --- | --- | --- |
| none | not closed | not closed | not closed |
| 2025-03-31 | closed | not closed | not closed |
| 2026-03-30 | closed | not closed: its last 11 hours are open | not closed |
| 2026-03-31 | closed | closed | not closed |
| 2026-12-31 | closed | closed | not closed |

Every tax year before a closed one is closed too.

**Example 2: one tax year, read five times.** A Customer of the Tenant holds `TTT`, classified `Attributing` for tax year 2026, on an External account. The read is `GET /users/customers/{customerId}/tax-years/2026`.

| # | When | What happened before it | `closed` | `closedThrough` | A report made then prints |
| --- | --- | --- | --- | --- | --- |
| 1 | Thu 2 Apr 2026 | The first day tax year 2026 can be read (tax-year-events R4). The Tenant has no close date | `false` | `null` | "Ledger not closed: this tax year is not closed." and the statement as it is today |
| 2 | Fri 10 Apr | A TenantAdmin closed through 31 March | `true` | `2026-03-31` | "Ledger closed through 2026-03-31 (UTC): this tax year is closed." and the statement of a closed tax year |
| 3 | Mon 13 Apr | The price job inserted a bar of 31 March for `TTT` that the source had not had | `true` | `2026-03-31` | The same two lines. The closing value is that of the report of 10 April: the bar is a late row for 31 March ([closed-day-market-data](closed-day-market-data.md) R12) |
| 4 | Mon 20 Apr | The TenantAdmin moved the close date back to 28 February, with a note | `false` | `2026-02-28` | "Ledger closed through 2026-02-28 (UTC): this tax year is not closed." and the statement as it is today |
| 5 | Tue 21 Apr | The TenantAdmin closed through 31 March again | `true` | `2026-03-31` | As row 2 |

The PDF of row 2 is not changed by the reopening of row 4. It still says that the tax year is closed, which was true when the ledger was read, and its statement names a reopening as one thing that can make a later report differ. A sale entered between rows 4 and 5 with a date in March is in the report of row 5 and not in that of row 2.

What the examples show:

- **A tax year is closed only as a whole** (example 1).
- **The mark is of the moment of the read.** Nothing remembers it; a reopening takes it away for the next read (example 2).
- **Closed is not final.** A price added later still changes a value (example 2, row 3).

---

## 2. Scope

**In**

- Domain: `ClosedPeriod.CoversTaxYear`; `CustomerTaxYear` carries the close date it was read with
- Application: `CustomerTaxLedger.ReadAsync` reads the close date and the ledger at one instant; `GetCustomerTaxYear` maps the two fields; the two report generators print the header line and choose the statement
- HTTP: two fields on the item of `GET /users/customers/{customerId}/tax-years/{taxYear}`
- Tests listed in §10

**Out**

- A tax year marked as final or as reported. Nothing is stored: not on the Tenant, not on a report execution, not in a table of tax years (R7)
- Refusing or warning about a report of a tax year that is not closed (R11)
- A floor on a reopening because a report was made (period-close point 7). A reopening is bounded only by stored valuations ([closed-day-valuations](closed-day-valuations.md) R15, landed)
- A guard on a change of an Instrument's classification. A guard on a price or a rate row inserted later (roadmap LF3) is [closed-day-market-data](closed-day-market-data.md) (accepted 2026-12-01)
- A close date per Customer, or a close by tax year (period-close R5, R6)
- A change to the statement of a tax year that is not closed (§11 point 8)
- A closed mark on a day of a valuation, on a Transaction, or on the ledger check (roadmap LF11)
- Portal pages: a mark beside a tax year in the two report forms, and on a page that shows the tax year read (§9). The mark in the two report forms is [adviser-portal-closed-tax-year](../adviser-portal/adviser-portal-closed-tax-year.md) (accepted 2026-12-01)

---

## 3. Stories

1. As a Customer I read on my FIF report whether the tax year is closed, so that I know whether a transaction could still be added to it.
2. As an Adviser I read the same on the income summary before I send it to a Customer.
3. As a Customer I am told what can still change the figures of a closed tax year, so that a later report that differs does not surprise me.
4. As a developer I read `closed` on the tax year read, and I can rely on it: when it is `true`, the events I see are all the events the year can have while it stays closed.
5. As a TenantAdmin I move the close date back, and the next read of the tax year no longer says closed. A report made before stays as it was printed.
6. As an Adviser I still make a report of a tax year that is not closed. It says so.
7. As a Customer of another firm I learn nothing of this firm's close date (404).

---

## 4. Rules

### 4.1 Access, and what stays

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission. The tax year read keeps `accounts.read` with the Customer's scope, its 401, 403 and 404, and its refusals (tax-year-events R1, R4, R30). The two reports keep theirs (fif-report R2, R3; income-summary R16). Whoever may read the tax year of a Customer sees both new fields, the Customer too. |
| R2 | **What stays.** Every figure of the tax year read, of the threshold test, of FIF income and of the income summary is worked out as it is. `complete` and every reason and notice stay as they are. This spec adds two fields and changes two printed lines; it changes no figure. Every rule of [period-close](period-close.md) holds: this spec reads the close date and changes nothing about it. |

### 4.2 A closed tax year

| ID | Rule |
| --- | --- |
| R3 | **Closed tax year.** A tax year `Y` of a Tenant is **closed** when all of it is in the closed period: the close date is 31 March `Y` or later (period-close R6). With no close date no tax year is closed. A close date of 30 March `Y` leaves the last 11 hours of the tax year open, so `Y` is not closed (example 1). When `Y` is closed, every earlier tax year is closed too. The rule is the same for every Customer of the Tenant and reads no Account. `ClosedPeriod.CoversTaxYear(closedThrough, Y)` is the one place that says it. |
| R4 | **The two fields.** The item of the tax year read gains `closed`, a boolean by R3, and `closedThrough`, the close date of the Tenant as `yyyy-MM-dd`, or `null` when there is none. Both say what was true at the instant the ledger was read (R5). `closedThrough` is given whether or not the tax year is closed. They do not speak for `managedFundTax` of the same item, which has a `final` of its own: the tax lines it sums never change once their quarter is applied ([fund-tax-statements.md](fund-tax-statements.md) R9, R42; accepted 2026-12-28, landed 2026-12-28). |
| R5 | **One instant.** `CustomerTaxLedger.ReadAsync` reads the close date and the whole ledger of the read in one database transaction at SNAPSHOT, as the ledger check does (ledger-check R26). So the answer is the ledger of one instant, and the mark belongs to it: when `closed` is `true`, every Transaction that is booked in the tax year, or before it, is in the answer. An entry dated into the closed period is committed before the close is (period-close R15), so the snapshot of a closed tax year has it. The read still takes no lock and writes nothing (tax-year-events R2). `ledgerReadAt` stays the platform time taken just before the read. |
| R6 | **What `closed` means.** While the tax year stays closed, the read of `Y` gets no new Transaction and loses none: no entry is dated into the closed period, no Transaction booked there is reversed by hand, and a broken trade there is held (period-close R13, R20, R22). So the tax events of `Y`, their quantities, the opening and the closing quantity, the peak, the dividends and the interest items no longer change, on either custody mode (period-close R25). The tax cost at the start of `Y` rests on the tax events of earlier tax years, which are closed too (R3), so the steps of the threshold test no longer change either. A deposit or a payout that a flow takes back gives no tax event and no income item (period-close R23, tax-year-events R17). A ledger repair restates the stored cost of a leg, which no tax figure reads (tax-year-events R19). A held broken trade is tried again only after a reopening that takes its fill out of the closed period ([broken-trade-retry](broken-trade-retry.md) R6), so a closed tax year still loses no Transaction. |
| R7 | **What `closed` does not mean.** It is not "final", and nothing is stored. Two things still change the answer for a closed tax year. (a) A price or a rate row inserted later no longer does: it is a late row for its closed day, and the read leaves it out, so a figure that was `null` stays so and no value changes ([closed-day-market-data](closed-day-market-data.md) R12, R14). (b) A change of the classification of an Instrument for `Y` or for an earlier tax year: the treatment of the tax holding, what is valued, the tax cost and the groups of the income summary follow it (instrument-tax-attributes R18). (c) A reopening: the TenantAdmin moves the close date back, and from then on the tax year is not closed (period-close R8). The mark is worked out on each read. No row remembers that a tax year was closed or that a report was made for it. |

### 4.3 The two reports

| ID | Rule |
| --- | --- |
| R8 | **From the one read.** Each generator takes `closed` and `closedThrough` from its one call of `CustomerTaxLedger.ReadAsync` (fif-report R9, income-summary R20). It reads the Tenant's close date in no other way, so the lines it prints belong to the figures it prints. |
| R9 | **FIF report.** The header (fif-report R15) gains one line after "Ledger read at:", by the table below. Statement 7 of section 2 (fif-report R16) has two forms: for a tax year that is not closed, the sentence as it is today, word for word; for a closed tax year, the sentence of the table below. Nothing else of the PDF changes. |
| R10 | **Income summary.** The header (income-summary R24) gains the same line after "Ledger read at:". Statement 8 of section 2 (income-summary R25) has two forms in the same way. Nothing else of the PDF changes. |
| R11 | **A report is made either way.** A request for a tax year that is not closed is accepted as today, and its execution is `Succeeded`. A closed tax year changes no parameter, no check and no status of an execution. The execution list and the parameter snapshot do not say whether the tax year was closed: the PDF does (fif-report R11). |
| R12 | **A stored PDF is not changed.** A PDF made before this slice keeps its text, and so does one made before a reopening or before a close. Each says what was true at its `ledgerReadAt`. |

The header line of R9 and R10:

| Case | Line |
| --- | --- |
| The tax year is closed | "Ledger closed through {closedThrough} (UTC): this tax year is closed." |
| There is a close date and the tax year is not closed | "Ledger closed through {closedThrough} (UTC): this tax year is not closed." |
| There is no close date | "Ledger not closed: this tax year is not closed." |

The statement of a closed tax year:

| Report | Statement |
| --- | --- |
| FIF report, statement 7 | "This report shows the ledger as it was read at the time above. The ledger is closed through {closedThrough} (UTC), which covers this tax year. While it stays closed, no transaction of this tax year or of an earlier one can be entered, changed in date or reversed, and a price or a rate that is added later is not used. A report made later for the same tax year can still differ when a holding is classified differently, or when the period is opened again." |
| Income summary, statement 8 | "This report shows the ledger as it was read at the time above. The ledger is closed through {closedThrough} (UTC), which covers this tax year. While it stays closed, no payment of this tax year can be entered, changed in date or reversed, and a rate that is added later is not used. A report made later for the same tax year can still differ when a holding is classified differently, or when the period is opened again." |

`{closedThrough}` is printed as `yyyy-MM-dd`, a date with no zone (fif-report R13); "(UTC)" is part of the sentence.

### 4.4 Other reads, and existing data

| ID | Rule |
| --- | --- |
| R13 | **One mark for the whole read.** `threshold`, `fifIncome`, `interest` and `income` of the item gain no field of their own. They are parts of one read of one tax year, and `closed` at the top speaks for all of them. |
| R14 | **Other reads do not change.** The valuation read, the stored valuations, the Transaction item, the ledger check and the Tenant item answer as before. A TenantAdmin and an Adviser still read the close date on the Tenant item (period-close R29). A Customer reads it only here, on the tax year read of themselves, and on their reports. |
| R15 | **Existing data.** Nothing is stored and no script runs. A Tenant with no close date answers `closed` `false` and `closedThrough` `null` for every tax year. `closed` is additive: a client that ignores it keeps working. |

Policies: none new.

---

## 5. Domain

The names of new members are working names; the landing notes fix them.

| Type | Kind | Change |
| --- | --- | --- |
| `ClosedPeriod` | Static (existing, `src/Domain/Ledger`) | Gains `CoversTaxYear(closedThrough, taxYear)`: `true` when `TaxYear.End(taxYear)` is not after `LedgerDay.End(closedThrough)`; `false` with no close date (R3). It reads no clock and no store |
| `CustomerTaxYear` | Value (existing, `src/Domain/Tax`) | Gains `ClosedThrough`, a date or none, passed to `Compute`, and `Closed`, which is `ClosedPeriod.CoversTaxYear` of it. No figure reads either |
| `TaxYear`, `LedgerDay` | Existing | No change |
| `Tenant`, `CloseDateChange` | Existing | No change. Nothing is written |
| `TaxLedger`, `TaxCostLedger`, `ThresholdTest`, the FIF income types | Existing | No change |

```text
closed tax year                                                          (R3)
  no close date                                   not closed
  TaxYear.End(Y) <= LedgerDay.End(closedThrough)  closed
      = closedThrough is 31 March Y or later
  otherwise                                       not closed

the tax year read                                                        (R5)
  one SNAPSHOT database transaction:
      closedThrough = the close date of the Tenant
      the ledger, the prices, the rates and the treatments, as today
  item.closedThrough = closedThrough
  item.closed        = ClosedPeriod.CoversTaxYear(closedThrough, Y)
```

Invariants:

- `closed` is `true` only when `closedThrough` is set and is 31 March of the tax year or later.
- When `closed` is `true`, the answer holds every Transaction that R6 and R7 of tax-year-events read for the tax year, and no later request can add one while the close date stays.
- `ClosedPeriod.CoversTaxYear(none, Y)` is `false` for every `Y`.

Domain events: none.

[domain-model.md](../domain-model.md) has the two members (§12).

---

## 6. Database

No script. No table, column, index or constraint is added or changed.

The read of the close date is one column of one `Tenants` row by its key. SNAPSHOT isolation is on since script `0045` (bank-reconciliation R6).

---

## 7. Application use cases

| Kind | Name | Change |
| --- | --- | --- |
| Service | `CustomerTaxLedger` (existing) | `ReadAsync` runs in one database transaction at SNAPSHOT (`IApplicationDbContext.ExecuteInTransactionAsync`), reads `Tenants.ClosedThrough` of the Tenant in it, and passes it to `CustomerTaxYear.Compute` (R5) |
| Query | `GetCustomerTaxYear` (existing) | Maps `closed` and `closedThrough` onto the item (R4) |
| Service | `CustomerFifReportGenerator`, `CustomerFifReport` (existing) | The header line, and the form of statement 7 by `closed` (R9) |
| Service | `CustomerIncomeSummaryReportGenerator`, `CustomerIncomeSummaryReport` (existing) | The header line, and the form of statement 8 by `closed` (R10) |
| Command | `ChangeCloseDate`, the report request commands (existing) | No change (R11) |

Where each rule lives:

| Rule | Where |
| --- | --- |
| When a tax year is closed (R3) | `ClosedPeriod.CoversTaxYear` |
| One instant (R5) | `CustomerTaxLedger.ReadAsync` |
| The two fields (R4) | `CustomerTaxYear`, mapped by `GetCustomerTaxYear` |
| The header line and the statements (R9, R10) | The two report builders |

---

## 8. API

No new route.

| Method | Route | Rule from this spec |
| --- | --- | --- |
| GET | `/users/customers/{customerId}/tax-years/{taxYear}` | The item gains `closed` and `closedThrough` (R4) |
| POST | `/reports/request` for `customer-fif` and `customer-income-summary` | Unchanged. The PDF gains a header line, and its statement about a later run has a second form (R9, R10) |

### 8.1 Bodies

The item of the tax year read, the new fields only, between `ledgerReadAt` and `holdings` (the others as tax-year-events §8.1). Row 2 of example 2:

```json
{
  "taxYear": 2026,
  "ledgerReadAt": "2026-04-10T02:14:09Z",
  "closed": true,
  "closedThrough": "2026-03-31"
}
```

Row 4:

```json
{
  "taxYear": 2026,
  "ledgerReadAt": "2026-04-20T03:30:00Z",
  "closed": false,
  "closedThrough": "2026-02-28"
}
```

Row 1 has `"closed": false` and `"closedThrough": null`.

### 8.2 Errors

No new refusal and no problem code. The refusals of the read and of the two reports stay as they are.

Cross-tenant or wrong-collection id → **404**, not 403.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for the two fields.

---

## 9. UI

None in this slice. The two PDFs change (R9, R10); no page does.

- **Adviser Portal.** The tax year form of the Customer page (D114, D115 of [adviser-portal-reports](../adviser-portal/adviser-portal-reports.md)) marks a closed tax year and says under the select whether the selected one is closed, worked out from `closedThrough` of the Tenant item by the rule of R3 ([adviser-portal-closed-tax-year](../adviser-portal/adviser-portal-closed-tax-year.md) TY1–TY6).
- **Customer Portal.** The same form (C50 to C52 of [customer-portal](../customer-portal/customer-portal.md)) marks a closed tax year too (C60). A Customer has no read of the Tenant item, so the page reads `closedThrough` of the tax year read (R4) once, for the latest tax year of the form.

The page work is rows PA11 and PC4 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.2, written in [adviser-portal-closed-tax-year](../adviser-portal/adviser-portal-closed-tax-year.md) (accepted 2026-12-01).

### 9.1 Seeds and hosting

No change to `TestSeed`, the demo seed, AppHost or the VPS. No seed gives a Tenant a close date, so every seeded tax year reads as not closed.

---

## 10. Tests

| Project | Assert |
| --- | --- |
| Domain.UnitTests (`Ledger/ClosedPeriodTests`) | R3: the fifteen cells of example 1; no close date covers no tax year; a close date of 31 March `Y` covers `Y` and every earlier tax year and not `Y + 1` |
| Domain.UnitTests (`Tax/CustomerTaxYearTests`) | R4: `Compute` carries the close date it is given, and `Closed` follows it. No figure of the result differs between a close date and none |
| Application.FunctionalTests (`TaxYears/ClosedTaxYearTests`) | Example 2 through the API, rows 1, 2, 4 and 5: `closed` and `closedThrough` after each change of the close date, with the bodies of §8.1. A Customer reads both fields for themselves. A close date of 30 March 2026 answers `closed` `false` for 2026 and `true` for 2025. Every other field of the item is equal before and after a close. Two-tenant fixture: a close of one Tenant leaves the other's read at `closed` `false` and `closedThrough` `null`; the other Tenant's Customer id → 404 |
| Application.FunctionalTests (`TaxYears/ClosedTaxYearTests`) | R5, R6: after a close through 31 March 2026, an entry dated in March on the Customer's External account is refused, and the read of 2026 answers the same events before and after the attempt. An entry committed just before the close is in the read that says `closed` `true` |
| Application.UnitTests (`Reports/Tax/CustomerFif/CustomerFifReportTests`) | R9: the header has the line of each of the three cases, after "Ledger read at:". Statement 7 is the sentence of today, word for word, for a tax year that is not closed, and the sentence of a closed tax year, with the close date, for a closed one. The line and the statement follow `closed` and `closedThrough` of the read, and nothing else |
| Application.UnitTests (`Reports/Tax/CustomerIncomeSummary/CustomerIncomeSummaryReportTests`) | R10: the same for the header line and statement 8 |
| Application.FunctionalTests (`Reports/Tax/CustomerFif/GenerateCustomerFifTests`, `GenerateCustomerIncomeSummaryTests`) | R8, R11: a report of a closed tax year is generated and its PDF has the closed header line with the close date of the Tenant; a request for a tax year that is not closed is accepted and its execution is `Succeeded`, with the line of a tax year that is not closed |

No Infrastructure.IntegrationTests: no script and no mapping changes. The partitions of this slice are `TaxYears` and `Reports` on Application.FunctionalTests, with Application.UnitTests for the two report builders.

---

## 11. Locked in this spec

No new ADR.

| Item | Lock |
| --- | --- |
| A closed tax year | The close date of the Tenant is 31 March of the tax year or later (period-close R6) |
| The mark on the read | `closed` and `closedThrough` at the top of the tax year read; worked out on each read; nothing stored |
| One instant | The close date and the ledger are read in one SNAPSHOT database transaction |
| The reports | One header line, and a second form of the statement about a later run, on the FIF report and on the income summary |
| What closed means | No Transaction of the tax year is added or reversed while the close date stays. Not final: a price or a rate, a classification and a reopening still change the figures |
| A report of a tax year that is not closed | Made, as before |
| Script, routes, permissions, problem codes, events, ports, jobs, settings | None |

### Points confirmed

Confirmed on 2026-11-30, every one as recommended. Each point states the recommendation, written into the rules above, and the alternative that was not taken.

1. **Two fields at the top of the tax year read: `closed` and `closedThrough`** (R4). Recommended: `closed` is the answer a client wants, and the date is what a report prints and what explains a `false`. period-close point 16 named `closed: true` as the field. Alternative: `closed` only; or a block `ledger: { closedThrough, closed }` beside `ledgerReadAt`.
2. **A Customer sees the close date of the firm** (R1, R14). Recommended: it is printed on the Customer's own reports, and it says nothing about another Customer. Alternative: `closed` for a Customer and the date for staff only, which gives two shapes of one item.
3. **The close date and the ledger are read at one instant, at SNAPSHOT** (R5). Recommended: without it a read could say `closed` `true` beside a ledger that a reopening and an entry changed between two of its queries. The read is several queries today. SNAPSHOT blocks nobody, and the ledger check reads the same way. Alternative: read the close date with the shared lock on the Tenant row and keep it for the read, which makes a change of the close date wait for a report; or a plain read, and accept the gap of one request.
4. **"Closed", not "final"** (R6, R7). Recommended: the platform can promise that no Transaction is added while the date stays; it cannot promise the figures, because a price, a rate and a classification can still change. Alternative: call the tax year final when it is closed and complete, which would be wrong after the next late price row.
5. **Nothing is stored** (R7, R11, R12). Recommended: the close date is the one fact, and a second record of "this tax year was closed" or "this tax year was reported" would need its own rules for a reopening. The PDF keeps what was true when it was made. Alternative: a `closed` field on the report execution, so that the list shows it without opening the file.
6. **A report of a tax year that is not closed is still made** (R11). Recommended: a firm may never close, and a report before the close is how a person checks the figures. The PDF says which it is. Alternative: refuse the request, or mark the execution, until the tax year is closed.
7. **A header line and a second form of the statement, on both reports** (R9, R10). Recommended: the header is where a reader looks for the state of a report, and the statement is where the warning is today. Alternative: the statement only; or a watermark "Not closed" on every page.
8. **The sentence for a tax year that is not closed stays word for word** (R9, R10). Recommended: this slice changes what a close changes. The sentence says "can differ when", not "only when", so it is not wrong without the classification. Alternative: name the classification there too, so that the two forms list the same causes.
9. **The closed form names a change of classification** (R7, R9, R10). Recommended: it says what can "still" differ, so it has to name every cause the platform knows. A TenantAdmin can change the treatment of an Instrument for a past tax year at any time (instrument-tax-attributes R18). Alternative: name only the price and the rate, as the sentence of today does.
10. **One mark for the whole read** (R13). Recommended: the threshold test, FIF income and the income summary are fields of the same read of the same tax year. Alternative: a `closed` field in each block.
11. **One glossary term: "Closed tax year"** (§12). Recommended: the phrase is used by period-close, the roadmap and the reports, and is defined today only inside "Closed period" and "Tax year". Alternative: keep it inside those two entries.
12. **No portal page** (§9). Recommended: the reports are where a Customer reads it, and the forms work as they are. A mark beside a tax year in the form is a page contract row. Alternative: the two forms mark a closed tax year in this slice.

### Found while writing

- **The tax year read is several queries today.** `CustomerTaxLedger.ReadAsync` reads the Accounts, the legs, the Instruments, the rates and the values one after the other, with no database transaction around them. An entry between two of them can already give an answer that is the ledger of no single instant. R5 removes that for every tax year, closed or not.
- **The sentence of today never named the classification.** A change of an Instrument's FIF treatment for a past tax year changes the next report (instrument-tax-attributes R18), and statement 7 lists only transactions, prices and rates. Point 8 leaves it; point 9 names it for a closed tax year.
- **The threshold and the fair dividend rate of a tax year are constants in Domain.** They change only with an amendment to their spec (tax-cost-threshold R15, fif-income R7). A report made after such an amendment can differ. No statement names it, and this slice does not add it: it is a change of the platform, not of the ledger.
- **A tax year can be closed on the first day it can be read.** The read answers from 2 April `Y` (tax-year-events R4), and on that day the last final day is 31 March `Y`, the earliest close date that closes `Y` (period-close R7).
- **Closing a tax year closes the first 13 hours of the next one** (period-close R6). A Transaction booked between 11:00 and 24:00 UTC on 31 March belongs to tax year `Y + 1`, which is not closed, and it can no longer be entered or reversed.
- **With stored valuations of External accounts, a closed tax year can no longer be opened again.** [closed-day-valuations](closed-day-valuations.md) (landed) refuses a reopening to before a stored day. For a Tenant with External accounts, "or when the period is opened again" then describes something that is possible only until the next valuation run. The sentence stays true and is not changed for it.
- **The interest of March is in the next tax year** on a Custodial account (income-summary R4), so a closed tax year `Y` says nothing about it.

Still open, not this slice:

- A guard on price and rate rows of a closed day (roadmap LF3), which removes the first cause of R7: [closed-day-market-data](closed-day-market-data.md) (accepted 2026-12-01)
- A record of a classification as it was when a tax year was closed
- A `closed` field on a report execution
- A mark beside a closed tax year in the report forms of both portals (roadmap PA11, PC4): [adviser-portal-closed-tax-year](../adviser-portal/adviser-portal-closed-tax-year.md) (accepted 2026-12-01)
- A closed mark on a valuation day and on a Transaction (roadmap LF11)

---

## 12. Changes to other docs

Made when this spec was accepted (2026-11-30). Each doc was changed in place.

| Doc | Change |
| --- | --- |
| [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) | §10.1 row LF2 and §10.3 step 5: accepted. §2 "Period close": a read marks a closed tax year |
| [fif-roadmap.md](../roadmaps/fif-roadmap.md) | §1.2 and Q15: a closed tax year is marked on the read and on the two reports |
| [tax-year-events.md](tax-year-events.md) | R2: the read is one SNAPSHOT database transaction. R31 and §8.1: `closed` and `closedThrough`. R32: the read marks a closed tax year, and what still changes it. §2 Out and "Still open": closed by this spec. §5, §7: `CustomerTaxYear`, `CustomerTaxLedger`. History row |
| [fif-report.md](fif-report.md) | R9: the two fields come from the one read. R15: the header line. R16: the two forms of statement 7 and their source. §2 Out and "Still open". History row |
| [income-summary.md](income-summary.md) | R21: a later request can differ, by R7 here for a closed tax year. R24: the header line. R25: the two forms of statement 8 and their source. "Still open". History row |
| [tax-cost-threshold.md](tax-cost-threshold.md), [fif-income.md](fif-income.md) | tax-cost-threshold R26 and fif-income R27: for a closed tax year only a price or a rate, a classification and a reopening change the answer. "Still open". History rows |
| [period-close.md](period-close.md) | R6: the tax year read uses the definition. R32: the tax year read and the two reports mark a closed tax year. §2 Out and "Still open": closed by this spec. History row |
| [instrument-tax-attributes.md](instrument-tax-attributes.md) | A note at R18: a change of a treatment still changes a report of a closed tax year, and the report says so. No rule changes |
| [adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md), [customer-portal.md](../customer-portal/customer-portal.md) | "Still open": the PDFs say whether the tax year is closed; the forms do not mark it |
| [api-design.md](../api-design.md) | §7: the two fields on the tax year item. Change log |
| [domain-model.md](../domain-model.md) | `ClosedPeriod.CoversTaxYear`; `CustomerTaxYear.ClosedThrough` and `Closed`. Change log |
| [glossary.md](../glossary.md) | New: "Closed tax year". "Closed period", "Tax year" and "Period close": point to it; the read and the reports mark it |
| [features/README.md](README.md), [future-plans.md](../future-plans.md) §9, [README.md](../README.md) | Status: LF2 accepted |

---

## 13. Suggested commits

Removed when the slice landed (2026-11-30). The commits are in git.

---

## 14. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/closed-tax-year.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-01 | [closed-day-market-data.md](closed-day-market-data.md) | R7: cause (a) is removed. R9, R10 and the statement table: the closed form no longer names a price or a rate. Example 2 row 3. §2 Out and "Still open" |
| 2026-12-01 | [broken-trade-retry.md](broken-trade-retry.md) | R6: a held broken trade is tried again only after a reopening, so a closed tax year still loses no Transaction |
| 2026-12-28 | [fund-tax-statements.md](fund-tax-statements.md) | R4: a note that `closed` does not speak for the part of the managed funds. No rule changed. Accepted 2026-12-28, landed 2026-12-28 |
