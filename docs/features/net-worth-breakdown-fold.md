---
title: Fold of the net-worth breakdowns
status: accepted
language: en
owner: ""
created: 2026-12-03
last_updated: 2026-12-25
related:
  - ../roadmaps/adviser-portal-interface-roadmap.md
  - net-worth.md
  - valuation-history.md
  - custody-mode-grouping.md
  - fx-rates.md
  - currencies.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adviser-portal/adviser-portal-dashboard.md
  - ../adviser-portal/adviser-portal-dashboard-work-first.md
  - ../customer-portal/customer-portal.md
  - ../domain-model.md
  - ../api-design.md
  - ../glossary.md
  - managed-funds.md
---

# Fold of the net-worth breakdowns

Item **UI4** of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md), step 4 of its §8. It is the one server change of that roadmap. It writes decision **Q10** as rules, and it closes "An FX fold of the breakdowns" ([net-worth](net-worth.md), Out) and "Top-N limits for breakdowns" (net-worth, "Still open").

Since [valuation-history](valuation-history.md) the two net-worth reads fold their top-level totals into the Tenant's reporting currency (`folded`). Before this slice the breakdowns were not folded. So a page could show the firm's net worth as one figure, but not its funds under management, not the net worth of one Customer, and not the value of one holding. And `topHoldings` was ranked by market value, each in its own currency: a holding of 1,200,000 JPY was listed above one of 800.00 USD because the number is longer.

This slice folds the breakdowns of net worth now with the rule the top-level `folded` has. Each entry of `byCustomer`, `byAccountType` and `byCustodyMode` gains a `folded` of its own. Each item of `topHoldings` gains its value in the reporting currency, and the list is ranked by that value and cut to 10 items.

New: field `folded` on each entry of the three breakdowns and on each item of `topHoldings`, on `GET /net-worth` and on `GET /users/customers/{id}/net-worth`. Changed: the order of `topHoldings`, and its length. No script, table, route, parameter, permission, problem code, domain event, port, job, setting or Domain type. Nothing is stored. No portal page changes; the pages that show the new fields are item UI5 of the roadmap.

**Status is `accepted` (2026-12-03), landed 2026-12-03.** It is the build contract of UI4. The twelve points of §11 are confirmed as recommended. The docs listed in §12 were changed when it was accepted.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| An entry of `byCustomer`, `byAccountType`, `byCustodyMode` | `currencies`: the totals per currency | The same, and `folded`: those totals in the reporting currency at today's rates, with the total, `complete` and one line per currency (R4) |
| Funds under management and External assets of now | Per currency only | Also one figure each: `folded` of the `Custodial` and of the `External` entry (R6) |
| An item of `topHoldings` | Its market value in its quote currency | The same, and `folded`: the value in the reporting currency, with the rate used (R8) |
| The order of `topHoldings` | `marketValue` descending, whatever the currency | The value in the reporting currency descending; a holding that is not folded comes after the folded ones (R10) |
| The length of `topHoldings` | Every instrument held in the scope | At most 10 (R11) |
| A currency with no fresh rate | Left out of the top-level `folded`, which is incomplete | The same in every entry that has the currency, and on every holding quoted in it. No rate of 1 and no value of 0 (R5, R8) |
| A share | Not sent | Not sent. A page divides two values the server sent (R13) |
| The amounts per currency, and the other sorts | — | Unchanged (R2) |

The rule that distinguishes this slice: one read has one rate for each currency. The top-level `folded`, every entry and every holding are folded with the same row, so a currency is converted everywhere in the response or nowhere.

### 1.1 Worked examples

The figures are this file's own. The reporting currency of the Tenant is NZD. All times are UTC.

**Example 1: three currencies, one with no fresh rate.** A TenantAdmin reads `GET /net-worth` on Friday 13 March 2026. The Open accounts of the firm:

| Account | Customer | Type | Custody mode | Currency | Cash | Holdings |
| --- | --- | --- | --- | --- | --- | --- |
| A1 | Customer A | Brokerage | Custodial | NZD | 1,000.00 | 100 `AAA` at 12.00 NZD = 1,200.00 NZD |
| A2 | Customer A | Brokerage | External | USD | 200.00 | 20 `UUU` at 40.00 USD = 800.00 USD; 10 `NNN`, quoted in USD, with no price = 0 |
| B1 | Customer B | Bank | External | NZD | 2,500.00 | — |
| B2 | Customer B | Brokerage | External | JPY | 0 | 1,000 `JJJ` at 1,200 JPY = 1,200,000 JPY |

The stored rates on that day:

| Pair | Latest row on or before 13 March | Result |
| --- | --- | --- |
| USD → NZD | 1.7320, dated 2026-03-13 | Fresh |
| JPY → NZD | 0.0105, dated 2026-03-08 | Five days old: too old (valuation-history R10) |

The top level, as today (net-worth §8.1, valuation-history R14):

| Currency | Cash | Holdings | Net | Status | Value (NZD) |
| --- | --- | --- | --- | --- | --- |
| JPY | 0 | 1,200,000 | 1,200,000 | `StaleRate` | — |
| NZD | 3,500.00 | 1,200.00 | 4,700.00 | `Folded` | 4,700.00 |
| USD | 200.00 | 800.00 | 1,000.00 | `Folded` | 1,732.00 |

`folded.total` is 6,432.00 NZD and `folded.complete` is `false`.

New, the `folded` of each entry:

| Breakdown | Entry | Its currencies (net) | Lines | `total` (NZD) | `complete` |
| --- | --- | --- | --- | --- | --- |
| `byCustodyMode` | `Custodial` (A1) | NZD 2,200.00 | NZD 2,200.00 | 2,200.00 | `true` |
| `byCustodyMode` | `External` (A2, B1, B2) | JPY 1,200,000; NZD 2,500.00; USD 1,000.00 | JPY `StaleRate`; NZD 2,500.00; USD 1,732.00 | 4,232.00 | `false` |
| `byCustomer` | Customer A (A1, A2) | NZD 2,200.00; USD 1,000.00 | NZD 2,200.00; USD 1,732.00 | 3,932.00 | `true` |
| `byCustomer` | Customer B (B1, B2) | JPY 1,200,000; NZD 2,500.00 | JPY `StaleRate`; NZD 2,500.00 | 2,500.00 | `false` |
| `byAccountType` | `Bank` (B1) | NZD 2,500.00 | NZD 2,500.00 | 2,500.00 | `true` |
| `byAccountType` | `Brokerage` (A1, A2, B2) | JPY 1,200,000; NZD 2,200.00; USD 1,000.00 | JPY `StaleRate`; NZD 2,200.00; USD 1,732.00 | 3,932.00 | `false` |

Funds under management of now is 2,200.00 NZD, and External assets 4,232.00 NZD, not counting the JPY. In each breakdown the totals of the entries add up to 6,432.00.

New, `topHoldings`:

| Order today | Order after this slice | Symbol | Quantity | Market value | `folded.status` | `folded.value` (NZD) |
| --- | --- | --- | --- | --- | --- | --- |
| 3 | 1 | `UUU` | 20 | 800.00 USD | `Folded` | 1,385.60 |
| 2 | 2 | `AAA` | 100 | 1,200.00 NZD | `Folded` | 1,200.00 |
| 4 | 3 | `NNN` | 10 | 0 USD | `Folded` | 0.00 |
| 1 | 4 | `JJJ` | 1,000 | 1,200,000 JPY | `StaleRate` | — |

What example 1 shows:

- **An entry that is partly folded** (R5). The `External` entry has a total, which leaves the JPY out, `complete` `false`, and a JPY line that says why.
- **The same rate everywhere** (R3). USD is 1.7320 in the top level, in three entries and on two holdings. JPY is `StaleRate` in the top level, in three entries and on `JJJ`.
- **The rank follows the value** (R10). `UUU` is worth less than `AAA` as a number (800.00 against 1,200.00) and more in NZD (1,385.60 against 1,200.00).
- **A holding with no price** (R9). `NNN` is listed with market value 0 and value 0, as net-worth R7 counts it.
- **A holding that is not folded** (R10). `JJJ` has no value. It is listed last, after `NNN`, and not first.
- **`complete` is of the entry.** Customer A is complete although the firm is not: Customer A has no JPY.

**Example 2: the entries add up only to within rounding.** One Customer has a Custodial account with 100.25 USD of cash and an External account with 50.10 USD of cash, and nothing else. The USD → NZD row of the day is 1.7310.

| | USD | × 1.7310 | Value (NZD) |
| --- | --- | --- | --- |
| `Custodial` entry | 100.25 | 173.53275 | 173.53 |
| `External` entry | 50.10 | 86.7231 | 86.72 |
| The two entries added up | | | 260.25 |
| Top-level `folded` | 150.35 | 260.25585 | 260.26 |

Each figure is right by the rule of the fold: its own amount times the rate, rounded once (valuation-history R10). The two entries add up to 0.01 NZD less than the total. The server does not move a cent to hide it (R7).

---

## 2. Scope

**In**

- Application: the net-worth reader finds the rates of the read once, folds each entry of the three breakdowns and each holding, ranks the holdings and cuts the list
- HTTP: `folded` on each entry of `breakdowns.byCustomer`, `breakdowns.byAccountType` and `breakdowns.byCustodyMode`, and on each item of `breakdowns.topHoldings`, on both net-worth reads; the order and the length of `topHoldings`
- Tests listed in §10

**Out**

- Any change to an amount per currency: `currencies`, the `currencies` of an entry, `quantity`, `marketValue` (R2)
- Any change to the rule of the fold: the pair, the day, the age limit, the rounding, the statuses (valuation-history R10, R11)
- A share, in any form (R13)
- A limit, a new sort or paging on `byCustomer`, `byAccountType` or `byCustodyMode` (R2)
- A parameter that sets the limit of `topHoldings`, and a count or a total of the holdings that are left out (§11 point 8)
- A custody split inside `byCustomer`, `byAccountType` or `topHoldings` (custody-mode-grouping, Out)
- A fold of the funds under management series: it is folded already (valuation-history R9 to R11). A fold in a report
- Net worth of a past day, and "vs yesterday" (net-worth, Out)
- A live price or a live rate; a rate entered by a caller; the inverse pair; a cross rate
- A reporting currency per Customer, or chosen by the reader (valuation-history, Out)
- Portal pages. The Adviser Portal Dashboard that shows these fields is roadmap UI5; the Customer Portal Dashboard is roadmap UI9 (§9)
- Seed changes (§9.1)

---

## 3. Stories

1. As a TenantAdmin I read the firm's funds under management of now and its External assets, each as one figure in the firm's reporting currency.
2. As an Adviser I read one net worth figure for each of my Customers, so that I can compare a Customer who holds USD with one who holds NZD.
3. As a TenantAdmin or an Adviser I see the largest holdings first, whatever currency each is quoted in.
4. As a Customer I read the same figures for my own accounts.
5. As a reader of any of these figures I see which entry and which holding could not be converted, and why. No figure is made up for it.
6. As a reader I can work out each figure by hand: the amount per currency is beside it, and the line names the rate and its date.
7. As an Adviser I see no Customer of another Adviser in any entry, and a firm sees no Customer of another firm (404 for a named Customer, as today).

---

## 4. Rules

### 4.1 Access, and what stays

| ID | Rule |
| --- | --- |
| R1 | **Access.** No permission, route or parameter is added. The new fields follow the access of the two net-worth reads (net-worth R1, R4, R9; valuation-history R2): `accounts.read`, the scope of the caller, 401 never 302, 403 on the policy, 404 for a Customer outside the scope. Whoever may read a net-worth read sees every new field, a Customer too. |
| R2 | **What stays.** Every amount in its own currency is as it is today: the top-level `currencies`, the `currencies` of every entry, and `quantity`, `marketValue` and `currency` of a holding. So are the rules behind them: Open accounts only (net-worth R5), a holding with no price counted as 0 (net-worth R7), no liabilities (net-worth R8). The top-level `folded` is unchanged. The entries of `byCustomer`, `byAccountType` and `byCustodyMode` are the same entries in the same order (net-worth, "Breakdown sort"; custody-mode-grouping R5), with no limit. Two things of the response of today change: the order of `topHoldings` (R10) and its length (R11). |

### 4.2 The rates of a read

| ID | Rule |
| --- | --- |
| R3 | **One day, one row per currency.** The day of every fold of a read is the platform's UTC date at the read, as for the top-level `folded` (valuation-history R14). For each currency of the top-level `currencies` other than the reporting currency, the read finds the rate row once, by valuation-history R10: the stored row of the directed pair into the reporting currency with the latest date on or before the day. Every fold of the response uses that row: the top-level `folded`, each entry and each holding. So a currency has one `status` and one `fx` in the whole response. Every currency of an entry or of a holding is a currency of the top-level `currencies`, so no other row is needed. |

### 4.3 The fold of an entry

| ID | Rule |
| --- | --- |
| R4 | **`folded` on an entry.** Each entry of `byCustomer`, `byAccountType` and `byCustodyMode` gains `folded`: `{ currency, total, complete, currencies }`, the shape of the top-level `folded` (valuation-history R14, R12). Its input is the `net` of each entry of the entry's own `currencies`. The lines and the total follow valuation-history R10 and R11, with the rows of R3. `complete` is `true` when every line is `Folded`. `currency` is the reporting currency. The lines are sorted by currency code. |
| R5 | **An entry that is partly folded** (roadmap Q10). `total` is the sum of the `value` of the `Folded` lines. A line that is not `Folded` is listed with its `total` in its own currency, its `status` (`NoRate` or `StaleRate`), the row in `fx` for `StaleRate`, and no `value`; the entry has `complete` `false`. It is never counted at a rate of 1 or a value of 0. An entry with no `Folded` line has `total` 0 and `complete` `false`. A currency in which the entry's amount is 0 is still a line, as at the top level: an Open account with no money makes one (custody-mode-grouping R5). |
| R6 | **Funds under management and External assets, folded.** `folded` of the `Custodial` entry of `byCustodyMode` is the scope's funds under management of now in the reporting currency. `folded` of the `External` entry is its External assets. Both fold `net`, which is `assets.total` while no account has a liability (net-worth R8). They are figures of now at today's rates; the series of a past day is a different figure (valuation-history R5, and its "Found while writing"). |
| R7 | **Adding up.** In its own currency, each amount of the entries of one breakdown adds up to the top-level amount: every Open account of the scope is in exactly one entry of each breakdown (custody-mode-grouping R6, and the same for `byCustomer` and `byAccountType`). The accounts of the scope are Accounts of Customers (net-worth R3, R9): a fund account is in no entry of any breakdown, in no top-level amount and in no item of `topHoldings` ([managed-funds.md](managed-funds.md) R35; accepted 2026-12-25, not landed). In the reporting currency, each entry is rounded on its own (valuation-history R10), so the `folded.total` of the entries of one breakdown add up to the top-level `folded.total` only to within rounding: the difference is less than one minor unit of the reporting currency for each entry and each folded currency (example 2). The server changes no figure to make them equal. The currencies that are not folded are the same: the top-level `folded` is complete exactly when every entry of a breakdown is. |

### 4.4 Top holdings

| ID | Rule |
| --- | --- |
| R8 | **`folded` on a holding.** Each item of `topHoldings` gains `folded`: `{ status, fx, value }`. It is the fold line of the item's `marketValue` in the item's `currency` (valuation-history R10, R12), without the `currency` and the `total` of a line, which the item already has. `status` is `Folded`, `NoRate` or `StaleRate`; `fx` is `{ rate, date, source }` or `null`; `value` is in the reporting currency, which the top-level `folded.currency` names, or `null`. A holding quoted in the reporting currency is `Folded` with `fx` `null` and `value` equal to its market value, rounded. |
| R9 | **A holding with no price** (roadmap Q10). Its market value is 0 and it is still listed (net-worth R7). It is folded as any amount: `value` 0 when its currency is folded. When its currency is not folded it has no `value`, like every amount in that currency (R3, R5). |
| R10 | **Rank.** First the items whose `folded.status` is `Folded`: by `folded.value` descending, then `symbol`, then `instrumentId`. After them the items that are not folded: by `currency` code, then `marketValue` descending, then `symbol`, then `instrumentId`. This replaces the sort by `marketValue` alone (net-worth, "Breakdown sort"). Amounts in different currencies are never ranked against each other. |
| R11 | **At most 10.** `topHoldings` holds the first 10 items of the order of R10. Every instrument held in the scope is folded and ranked first, and then the list is cut. There is no parameter. A scope with 10 holdings or fewer gets them all. The other three breakdowns have no limit. |

### 4.5 Both routes, and existing clients

| ID | Rule |
| --- | --- |
| R12 | **Both routes, every scope.** `GET /net-worth` (the firm, an Adviser's Customers, a Customer's own accounts, a SystemAdmin's chosen Tenant, with the optional `customerId`) and `GET /users/customers/{id}/net-worth` answer with the same fields: they share one reader. A Customer's figures are folded into the Tenant's reporting currency, as the top-level `folded` is (valuation-history R9). |
| R13 | **No share is sent.** A share is one value over another, and both are in the response: the `folded.total` of an entry, or the `folded.value` of a holding, over the top-level `folded.total`. A page divides them (roadmap U11); the server sends no percentage. |
| R14 | **Existing clients.** A client that ignores `folded` reads every field it read before. It gets `topHoldings` in the order of R10 and with at most 10 items. Both portals show that list in the order sent: the Adviser Portal Dashboard and the Customer Portal Dashboard show the new order, and at most 10 rows, as soon as this slice lands, with no page change. Their columns stay as they are until a portal spec changes them (§9). |
| R15 | **No Open account.** Every breakdown is an empty array, as today, and nothing is folded. |
| R16 | **A read only.** It writes nothing, stores nothing and takes no lock. It reads no more rate rows than the top-level `folded` reads today: one per currency of the scope. |

Policies: none added.

---

## 5. Domain

None. `FxFold.Compute`, `FoldLine`, `FoldedTotal` and `FoldLineStatus` ([domain-model.md](../domain-model.md) §8.22) are used as they are. The fold of an entry is `FxFold.Compute` over the entry's totals; the fold of a holding is `FxFold.Compute` over one total, and its one line.

```text
one read, scope S, reporting currency R, day d = today (UTC)
  rates    = for each currency C of the top-level currencies, C <> R:
                 the row of C -> R as of d, or none                          (R3)
  top      = FxFold.Compute(net per currency of S, R, dp(R), rates, d)        (as today)
  entry e  = FxFold.Compute(net per currency of e, R, dp(R), rates, d)        (R4, R5)
  holding h = the one line of
              FxFold.Compute({ h.currency: h.marketValue }, R, dp(R), rates, d)   (R8)
  topHoldings = folded items by value desc, symbol, instrumentId;
                then the others by currency, marketValue desc, symbol, instrumentId;
                the first 10                                                  (R10, R11)
```

Invariants:

- A currency has the same `status` and the same `fx` in every fold of one response.
- An entry's `folded.total` is the sum of the `value` of its `Folded` lines, to the last decimal.
- A holding has a `folded.value` if and only if its `folded.status` is `Folded`.
- No folded holding is listed after a holding that is not folded.
- `topHoldings` never has more than 10 items.
- The top-level `folded.complete` is `true` exactly when `folded.complete` is `true` on every entry of each breakdown.

Domain events: none.

---

## 6. Database

None. No script. The read uses the queries it uses today: the Open accounts of the scope, their cash legs, their holdings, the Tenant's reporting currency, and one rate row per currency.

---

## 7. Application use cases

The names are those of the code, in `src/Application/NetWorth`.

| Kind | Name | Change |
| --- | --- | --- |
| Query | `GetNetWorth`, `GetCustomerNetWorth` (existing) | No change of their own: both call the reader |
| Internal | `NetWorthReader` (existing, `src/Application/NetWorth`) | Finds the rates once (R3); adds `folded` to each entry (R4) and to each holding (R8); ranks and cuts `topHoldings` (R10, R11) |
| Internal | `NetWorthFold` (existing) | Now an object made once per read. `ReadRatesAsync` reads the rate row of each currency of the top-level totals; `Fold` folds a list of per-currency nets with those rows, for the top-level `folded` (with the same result as before) and for each entry; `FoldHolding` folds the market value of one holding |
| Internal | `TopHoldingsRank` (new, public static, no I/O) | `Rank` gives the order of R10 and cuts it to `Limit`, 10 (R11), over the folded items. It is public so that Application.UnitTests can reach it |
| DTO | `NetWorthCustomerBreakdownDto`, `NetWorthAccountTypeBreakdownDto`, `NetWorthCustodyModeBreakdownDto` (existing) | Gain `Folded`, a `FoldedTotalDto` |
| DTO | `NetWorthTopHoldingDto` (existing) | Gains `Folded`, a new `HoldingFoldDto` `{ Status, Fx, Value }` in `FoldDto.cs` |

Where each rule lives:

| Rule | Where |
| --- | --- |
| The fold of an entry and of a holding (R4, R5, R8, R9) | `FxFold.Compute`, unchanged |
| One row per currency for the whole read (R3) | `NetWorthFold.ReadRatesAsync`, called once by `NetWorthReader` |
| The rank and the limit (R10, R11) | `TopHoldingsRank` |
| The decimal places of `total` and `value` in the response | `FoldLineDto.From`, also for a holding, as valuation-history §8.1 |

---

## 8. API

No new route. No new parameter. No new policy.

| Method | Route | Change |
| --- | --- | --- |
| GET | `/net-worth` | `folded` on each entry of `byCustomer`, `byAccountType`, `byCustodyMode` and on each item of `topHoldings`; the order and the length of `topHoldings` |
| GET | `/users/customers/{id}/net-worth` | The same |

### 8.1 Body (success)

Example 1 of §1.1. Fields that do not change are shortened; the top-level `currencies` and `folded` are as net-worth §8.1 and valuation-history §8.1.

```json
{
  "asOf": "2026-03-13T01:00:00Z",
  "currencies": [ /* unchanged: JPY, NZD, USD */ ],
  "folded": {
    "currency": "NZD",
    "total": 6432.00,
    "complete": false,
    "currencies": [
      { "currency": "JPY", "total": 1200000, "status": "StaleRate", "fx": { "rate": 0.0105, "date": "2026-03-08", "source": "Frankfurter" }, "value": null },
      { "currency": "NZD", "total": 4700.00, "status": "Folded", "fx": null, "value": 4700.00 },
      { "currency": "USD", "total": 1000.00, "status": "Folded", "fx": { "rate": 1.732, "date": "2026-03-13", "source": "Frankfurter" }, "value": 1732.00 }
    ]
  },
  "breakdowns": {
    "byCustomer": [
      {
        "customerId": "<publicId>",
        "name": "Customer A",
        "currencies": [ /* unchanged: NZD, USD */ ],
        "folded": {
          "currency": "NZD",
          "total": 3932.00,
          "complete": true,
          "currencies": [
            { "currency": "NZD", "total": 2200.00, "status": "Folded", "fx": null, "value": 2200.00 },
            { "currency": "USD", "total": 1000.00, "status": "Folded", "fx": { "rate": 1.732, "date": "2026-03-13", "source": "Frankfurter" }, "value": 1732.00 }
          ]
        }
      },
      {
        "customerId": "<publicId>",
        "name": "Customer B",
        "currencies": [ /* unchanged: JPY, NZD */ ],
        "folded": {
          "currency": "NZD",
          "total": 2500.00,
          "complete": false,
          "currencies": [
            { "currency": "JPY", "total": 1200000, "status": "StaleRate", "fx": { "rate": 0.0105, "date": "2026-03-08", "source": "Frankfurter" }, "value": null },
            { "currency": "NZD", "total": 2500.00, "status": "Folded", "fx": null, "value": 2500.00 }
          ]
        }
      }
    ],
    "byAccountType": [
      { "type": "Bank", "currencies": [ /* unchanged */ ], "folded": { "currency": "NZD", "total": 2500.00, "complete": true, "currencies": [ /* NZD */ ] } },
      { "type": "Brokerage", "currencies": [ /* unchanged */ ], "folded": { "currency": "NZD", "total": 3932.00, "complete": false, "currencies": [ /* JPY, NZD, USD */ ] } }
    ],
    "byCustodyMode": [
      { "custodyMode": "Custodial", "currencies": [ /* unchanged */ ], "folded": { "currency": "NZD", "total": 2200.00, "complete": true, "currencies": [ /* NZD */ ] } },
      { "custodyMode": "External", "currencies": [ /* unchanged */ ], "folded": { "currency": "NZD", "total": 4232.00, "complete": false, "currencies": [ /* JPY, NZD, USD */ ] } }
    ],
    "topHoldings": [
      { "instrumentId": "<publicId>", "symbol": "UUU", "quantity": 20, "marketValue": 800.00, "currency": "USD",
        "folded": { "status": "Folded", "fx": { "rate": 1.732, "date": "2026-03-13", "source": "Frankfurter" }, "value": 1385.60 } },
      { "instrumentId": "<publicId>", "symbol": "AAA", "quantity": 100, "marketValue": 1200.00, "currency": "NZD",
        "folded": { "status": "Folded", "fx": null, "value": 1200.00 } },
      { "instrumentId": "<publicId>", "symbol": "NNN", "quantity": 10, "marketValue": 0, "currency": "USD",
        "folded": { "status": "Folded", "fx": { "rate": 1.732, "date": "2026-03-13", "source": "Frankfurter" }, "value": 0.00 } },
      { "instrumentId": "<publicId>", "symbol": "JJJ", "quantity": 1000, "marketValue": 1200000, "currency": "JPY",
        "folded": { "status": "StaleRate", "fx": { "rate": 0.0105, "date": "2026-03-08", "source": "Frankfurter" }, "value": null } }
    ]
  }
}
```

In a fold, `total` and `value` have the decimal places of their currency, and `fx.rate` has no trailing zeros (valuation-history §8.1). `marketValue` is sent as today.

### 8.2 Errors

None added. A currency that cannot be folded is not an error: the answer is 200, with `complete` `false` on the entry or a `status` other than `Folded` on the holding.

Cross-tenant or unassigned Customer → **404**, not 403, as today.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for the new fields.

---

## 9. UI

None in this slice. Neither BFF changes: `/net-worth` and `/users` are on both allow-lists.

- **Adviser Portal.** The Dashboard shows `topHoldings` in the order sent, so its "Top holdings" table changes its order and has at most 10 rows when this slice lands (R14). D3 of [adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md) is reworded for it (§12). The net worth card in two parts, one value per Customer and the value and share of a holding are roadmap item UI5, the portal spec [adviser-portal-dashboard-net-worth-parts](../adviser-portal/adviser-portal-dashboard-net-worth-parts.md), which reads these fields. The customer page (`/customers/:id`) shows no breakdown (D5) and does not change.
- **Customer Portal.** Its Dashboard shows `topHoldings` in the order sent too, with the same change. The portal spec [customer-portal-look](../customer-portal/customer-portal-look.md) (roadmap UI9, accepted 2026-12-05) reads these fields: the net worth card in two parts from `byCustodyMode`, a value per account type, and the value of a top holding in a column "In NZD", so the page shows the value that ranks the list (C80).

### 9.1 Seeds and hosting

- `TestSeed`: no change. Its demo Tenant reports in USD and its two demo holdings are quoted in USD, so each is `Folded` with no rate and their order does not change. Its one NZD account gives the entries that hold it an NZD line, which is folded when a fresh NZD → USD row is stored, as the top-level `folded` of the demo Tenant is today.
- `DevelopmentSmokeSeeder` and `webapi --seed-demo`: no change.
- AppHost, TestAppHost and the VPS: no new setting, secret or container.

---

## 10. Tests

The tests are the executable form of §4. Where they live:

| Project | Where | Asserts |
| --- | --- | --- |
| Application.UnitTests | `NetWorth/TopHoldingsRankTests` | R10: the four holdings of example 1 come out as `UUU`, `AAA`, `NNN`, `JJJ`; two folded items with the same value by `symbol`, then by `instrumentId`; a holding that is not folded after a folded holding of value 0; the items that are not folded by `currency`, then `marketValue` descending, then `symbol`. R11: 12 items give the first 10 of the order; 10 items give the 10 in order; none gives none; 10 folded items and 2 that are not hold only the folded ones |
| Application.FunctionalTests | `NetWorth/NetWorthBreakdownFoldTests` | Example 1 through the API as the TenantAdmin: the top-level `folded` as before, the `folded` of the six entries with their lines, the entries in the order of before with their amounts per currency (R2), one `status` and `fx` per currency in the top level, every entry and every holding (R3), the entries of each breakdown adding up to the top-level total, which is complete exactly when every entry is (R7); the four holdings in the order of R10 with their `folded`. An entry whose only currency has no row: `NoRate`, `total` 0, `complete` `false` (R5). Example 2: 173.53, 86.72 and 260.26 (R7). A holding with no price: value 0 when quoted in the reporting currency, `NoRate` with no value in a currency with no row (R9). Twelve priced holdings give the ten of largest value (R11). R1, R12: the Customer route of Customer A, Customer A's own `GET /net-worth` and an Adviser of Customer A alone; a second Tenant that reports in USD folds into USD, is not in the first Tenant's read, and its Customer is 404 there |
| Application.FunctionalTests | `NetWorth/GetNetWorthTests`, `NetWorth/NetWorthByCustodyModeTests`, `NetWorth/NetWorthFoldTests` | The property lists of an entry and of a holding gain `folded`. `Breakdowns_GroupCustomersAndAccountTypes_AndRankHoldings` keeps its order (`AAA`, `MMM`, `BOND`, `ZED`): its holdings are all in USD with no rate, so they are ranked by market value inside one currency. `TheAmountsPerCurrency_AreUnchanged_BesideEachFold` (named `TheBreakdownsAndThePerCurrencyTotals_StayPerCurrency` before). The assert of a fold line is shared, `NetWorth/FoldAssert` |

R15 is the behaviour of before (`NetWorthDto.Empty`): `NetWorthByCustodyModeTests.NoAccounts_IsAnEmptyArray` and `NetWorthFoldTests.NoOpenAccount_FoldsToZero_AndIsComplete` hold it; no test was added for it, since it could not fail first.

No Domain.UnitTests: `FxFold.Compute` does not change, and `Valuations/FxFoldTests` already holds its rules. No Infrastructure.IntegrationTests: there is no script and no mapping. No portal test: no page changes. The partitions of this slice are `NetWorth` on Application.FunctionalTests, with Application.UnitTests.

---

## 11. Locked in this spec

No new ADR.

| Item | Lock |
| --- | --- |
| The fold of an entry | `folded` on each entry of `byCustomer`, `byAccountType` and `byCustodyMode`, in the shape and by the rules of the top-level `folded`, over the entry's `net` per currency |
| The fold of a holding | `folded` `{ status, fx, value }` on each item of `topHoldings`, the fold line of its market value |
| Rates | One row per currency for the whole read, at the platform's UTC date |
| Not folded | No value, never 0 and never a rate of 1; the entry is incomplete; the holding is listed after the folded ones |
| Adding up | Exact in each currency; to within rounding in the reporting currency; no figure is adjusted |
| Breakdown sort | `topHoldings`: folded items by `folded.value` descending, then `symbol`, then `instrumentId`; then the others by `currency`, `marketValue` descending, `symbol`, `instrumentId`. The other sorts as net-worth has them |
| Limit | `topHoldings` at most 10, fixed. No limit on the other breakdowns |
| Share | Not sent |
| Routes, policies, parameters, scripts, problem codes, events, Domain types | None added |

### Points confirmed

Accepted 2026-12-03 as recommended. Each point states the choice, written into the rules above, and the alternative that was not taken. Points 9 and 10 are the two the roadmap recommended under "Also decide" of UI4; points 6 and 7 refine decision Q10.

1. **An entry's `folded` has the shape of the top-level `folded`** (R4). Recommended: Q10 says the entry has a total, `complete` and its lines; one shape means one type in each client and one rule in each spec, and a reader can check a figure by hand from the line. Alternative: `{ value, complete }` only, with the reason left to the top-level lines.
2. **Every breakdown folds `net`, `byCustodyMode` too** (R4, R6). Recommended: the top-level `folded` folds `net` (valuation-history R14), so the entries of a breakdown add up to it, which is what the net worth card of UI5 shows (roadmap Q11). Today `net` is `assets.total`. The Dashboard figures show `assets.total` (custody-mode-grouping point 6); they would differ only once an account has a liability. Alternative: fold `assets.total` in `byCustodyMode`, so that funds under management never counts a liability; the two parts of net worth would then not add up to it once Credit exists.
3. **One rate row per currency for the whole read** (R3). Recommended: a currency converted in the total and not in an entry, or at two rates, cannot be explained to a reader. It also costs no more rate reads than today. Alternative: none that keeps the figures consistent.
4. **Each entry is rounded on its own, and nothing is adjusted** (R7). Recommended: every figure is then its own amount times the rate, which a reader can check; the difference is a minor unit at most per entry and currency, and a page that shows shares already allows 99.9% or 100.1% (work first, "By currency"). Alternatives: give the remainder to the largest entry, so that the parts add up and one figure cannot be checked by hand; or fold without rounding and round only what is printed, which moves the rounding rule into each page.
5. **A holding's `folded` is `{ status, fx, value }`, nested** (R8). Recommended: `currency` and `marketValue` of the item are already the currency and the total of the line. Nested, `status` cannot be taken for a status of the holding itself, such as "no price", which a later slice may add. Alternatives: three flat fields on the item; or the full shape of an entry's `folded` with one line, where a holding that is not folded would have a `total` of 0.
6. **A holding with no price has a value only when its currency is folded** (R9). Refines Q10, which says "market value 0 and value 0". Recommended: the fold has no special case for an amount of 0 at the top level either, so one rule covers every line. Alternative: value 0 whatever the rate, because 0 is 0 in every currency; the holding would then be `Folded` in a currency that is `NoRate` beside it.
7. **Holdings that are not folded are ranked by currency code, then by market value** (R10). Refines Q10, which says "after the folded ones, by market value". Recommended: market values of two currencies cannot be compared (roadmap T4), and inside one currency they can. Alternative: Q10 as written, by market value alone.
8. **`topHoldings` holds at most 10 items, on both routes, with no parameter and no count of the rest** (R11). Recommended: a firm can hold hundreds of instruments, and a Dashboard shows one card of them beside By customer (roadmap §10.3); a fixed number needs no validation. The Customer Portal Dashboard is cut to 10 too, and a Customer still sees every holding on the account pages. Alternatives: 20; a parameter `top` with a maximum; no limit on the Customer route; a field with the number of instruments held, so that a page can say "10 of 37".
9. **The Customer route and the Customer's own read get the same fields** (R12). Recommended by the roadmap: it is one reader, and two shapes of one item would need a rule of their own. Alternative: staff only.
10. **No share is sent** (R13). Recommended by the roadmap: the page divides two values the server sent, as it does for a currency since UI3, and the rounding of a percentage is a rule of the page. Alternative: a `share` on each entry and each holding.
11. **No limit and no new sort on `byCustomer`, `byAccountType` and `byCustodyMode`** (R2). Recommended: `byAccountType` and `byCustodyMode` have a handful of entries; `byCustomer` lists every Customer in scope today, and the page of UI5 chooses its order and how many rows it shows, with a link to the customers list (roadmap §10.3). A firm with very many Customers needs a paged read, which is a slice of its own. Alternative: `byCustomer` ranked by `folded.total` and cut to 10 here, which removes Customers from a list that clients read whole today.
12. **No Domain type and no glossary term** (§5, §12). Recommended: the fold is `FxFold.Compute` as it is, and "FX fold" already names it; the glossary entries that say "no FX fold" are reworded. Alternative: a term "Top holdings" for the ranked list of 10.

### Found while writing

- **Both portals show `topHoldings` in the order sent.** The order and the cut reach the Adviser Portal Dashboard and the Customer Portal Dashboard when this slice lands, before any page shows the value that ranks them. For the Adviser Portal that gap ends with UI5. For the Customer Portal it ends with UI9 ([customer-portal-look](../customer-portal/customer-portal-look.md), C80): until then its table has Symbol and Market value only, so 800.00 USD above 1,200.00 NZD has no explanation on the page.
- **The limit can hide every holding that is not folded.** They come after the folded ones (Q10), so a scope with 10 folded holdings lists none of them, and nothing in `topHoldings` then says that a currency is not converted. The top-level `folded` says it, and the Dashboard shows it in the net worth card and in "By currency" (work first).
- **A holding with no price and a value of 0 is listed above a holding that is not folded**, whatever that one is worth. It follows from Q10.
- **An amount of 0 in a currency with no rate makes an entry incomplete.** An Open account with no money in a currency that has no row gives a `NoRate` line with a total of 0. The top-level `folded` does this today; with this slice it also marks the entries that have the account.
- **Funds under management now has two folded figures on one page**: `folded` of the `Custodial` entry, at today's rates and prices, and the last point of the series, of the last final day at that day's rate. They differ by design (roadmap Q11; valuation-history, "Found while writing").
- **net-worth §11 said "Customer 403" in its "Caller" row.** Its §1 and its history give a Customer the read of their own net worth since the Customer Portal. The row was reworded when this spec was accepted (§12); no rule changed.
- **Two existing functional tests list the properties of an entry or of a holding exactly** (`GetNetWorthTests`, `NetWorthByCustodyModeTests`), so they fail when a field is added. They change with this spec (§10); that is the spec changing, not a test being weakened.
- **`marketValue` is not rounded in the response**, and the amounts of `currencies` are not either; the lines of a fold are. A quantity with decimals times a price can give more places than the currency has. This slice does not change it.

Still open, not this slice:

- The pages: the net worth card in two parts, By customer and Top holdings on the Adviser Portal Dashboard (roadmap UI5): accepted as [adviser-portal-dashboard-net-worth-parts](../adviser-portal/adviser-portal-dashboard-net-worth-parts.md) (2026-12-03)
- The value of a holding on the Customer Portal Dashboard (roadmap UI9): accepted as [customer-portal-look](../customer-portal/customer-portal-look.md) (2026-12-05)
- A paged read of net worth per Customer for a firm with very many Customers
- A count or a total of the holdings left out of `topHoldings`, and a parameter for the limit
- Funds under management that leaves a liability out, once an account type has one (point 2)
- A custody split inside `byCustomer`, and funds under management per Customer (custody-mode-grouping, "Still open")
- Net worth of a past day with External accounts (net-worth, "Still open")

---

## 12. Changes to other docs

Made when this spec was accepted (2026-12-03). Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [net-worth.md](net-worth.md) | §1: the breakdowns are folded, and the top holdings are ranked by value. §2 Out: "An FX fold of the breakdowns" is closed by this spec. R6: the amounts stay per currency; each entry and each holding also has `folded`. §3 story 5. §8.1: `folded` on the entries and on a holding. §11: "Scope", "Breakdown sort" (`topHoldings`), "Caller" (a Customer reads their own); "Still open": the limit is 10 for `topHoldings`. §10. History row |
| [valuation-history.md](valuation-history.md) | R14: the same fold on each entry and each holding, with the rows of one read. R15: "The breakdowns are not folded" becomes a pointer here. §2 Out and "Still open": the fold of the breakdowns is closed; the Dashboard figures are UI5. Point 6: the alternative was taken later. History row |
| [custody-mode-grouping.md](custody-mode-grouping.md) | R3, R4, R8 and R9: the entries also carry `folded`; funds under management and External assets of now are folded. §2 Out and "Still open": "An FX fold of funds under management" is closed. §8.1. §11 "Values". History row |
| [adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md) | D3: the top holdings in the order sent, the largest value in the reporting currency first, at most 10. "Still open": the limit is decided. History row |
| [adviser-portal-dashboard-work-first.md](../adviser-portal/adviser-portal-dashboard-work-first.md) | "Current slice", Out: UI4 is this spec |
| [customer-portal.md](../customer-portal/customer-portal.md) | The `/dashboard` row and C4: the top holdings in the order sent, at most 10. "Still open": the value of a holding in the reporting currency is not shown. History row |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | None: no route and no prefix |
| [api-design.md](../api-design.md) | §6 the net-worth resource row; §7.18: `folded` on the entries and the holdings, the order and the limit of `topHoldings`. Change log |
| [domain-model.md](../domain-model.md) | None expected: no Domain type changes. Checked on accept |
| [function-plan.md](../function-plan.md) | §5.4: the breakdowns of net worth are folded |
| [glossary.md](../glossary.md) | "FX fold": also each breakdown entry and each top holding of net worth now. "Funds under management" and "External assets": of now, also one figure in the reporting currency. "Net worth": the top holdings are ranked by their value in the reporting currency, at most 10. "Share of net worth": the values a later page divides are sent here |
| [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) | UI4 and its row of §8: accepted. §2 "The fold" and "Dashboard, breakdowns" |
| [features/README.md](README.md), [adviser-portal/README.md](../adviser-portal/README.md), [README.md](../README.md) | Status: UI4 accepted |

---

## 13. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/net-worth-breakdown-fold.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-25 | [managed-funds.md](managed-funds.md) | R7: the accounts of the scope are Accounts of Customers; a fund account is in no entry of a breakdown. Accepted, not landed |
