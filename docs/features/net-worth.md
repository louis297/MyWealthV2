---
title: Net worth
status: accepted
language: en
owner: ""
created: 2026-10-12
last_updated: 2026-12-25
related:
  - ../function-plan.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../architecture.md
  - ../glossary.md
  - ../adr/0011-ledger-cash-holdings-reversal.md
  - instruments.md
  - accounts.md
  - posting.md
  - holdings.md
  - buy-sell.md
  - split.md
  - custody-mode-grouping.md
  - net-worth-breakdown-fold.md
  - fact-finds.md
  - advice-records.md
  - managed-funds.md
---

# Net worth

Read model of current net worth on `webapi`. No new table. No write path. Aggregates existing cash balances and holding market values (`IMarketData` from `InstrumentPrices`) into per-currency arrays. Two reads: firm / adviser scope and one Customer. Adviser Portal Dashboard consumes these reads; other ledger pages stay out of this slice.

**Status is `accepted` and landed (2026-10-12, `af422c2`).** Implementation follows this file. No script. Reads reuse `accounts.read`. Current point-in-time only. BFF allow-list adds `/net-worth`.

---

## 1. Summary

A TenantAdmin or Adviser reads current net worth for the customers they can already see. SystemAdmin does the same on Scalar for a chosen tenant. A Customer reads their own: `GET /users/customers/{ownPublicId}/net-worth`, and `GET /net-worth`, which for a Customer returns the same self scope; another Customer's id → 404. All reuse `accounts.read`.

Cash per Account is the `SUM` of the cash legs whose `AccountId` is that Account (leg-accounts R19); holdings come from the projection. Both reads carry `breakdowns.byCustodyMode`: one entry `{ custodyMode, currencies }` per custody mode that has an Open account in scope, `Custodial` then `External`, with the currency shape of §8.1. Per currency, the entries add up to the top-level values, and the `Custodial` entry is the scope's funds under management ([custody-mode-grouping.md](custody-mode-grouping.md) R4–R9).

Cash is the existing computed `SUM` of posted cash legs. Holding market value is current quantity × the `IMarketData` price in the instrument quote currency. Results are grouped by currency. Both reads also carry `folded`: the per-currency net of now folded into the Tenant's reporting currency at today's stored rates ([valuation-history.md](valuation-history.md) R14, R15). Each entry of `byCustomer`, `byAccountType` and `byCustodyMode` carries a `folded` of its own, and each item of `topHoldings` its value in the reporting currency; `topHoldings` is ranked by that value and holds at most 10 items ([net-worth-breakdown-fold.md](net-worth-breakdown-fold.md)). Closed accounts are excluded. Phase 2 has no Credit, so liabilities are empty.

Two endpoints: a firm / adviser list and a single-Customer read. Both return the same shape. The Customer read reuses the existing assignment and isolation rules.

---

## 2. Scope

**In**

- Application: `GetNetWorth` (firm / adviser scope) and `GetCustomerNetWorth`
- No Domain change. No new aggregate
- No script. No new column or table
- Policy: `accounts.read` (and `instruments.read` only if the price call requires it; prefer reusing `accounts.read` when the caller already holds it)
- `GET /net-worth` and `GET /users/customers/{id}/net-worth`
- Isolation tests + Development / TestAppHost `TestSeed` (existing demo accounts and holdings are enough)
- Current point-in-time only

**Out**

- Daily snapshots, historical series, “vs yesterday”. The daily stored valuations of Custodial accounts are [valuation-run.md](valuation-run.md); the series of funds under management is [valuation-history.md](valuation-history.md), and its movement over a period, `GET /net-worth/funds-under-management/movement`, is [funds-under-management-report.md](funds-under-management-report.md) (accepted 2026-12-10, landed 2026-12-10). Net worth of a past day with External accounts stays open
- An FX fold of the breakdowns. Closed by [net-worth-breakdown-fold.md](net-worth-breakdown-fold.md); the fold of the top-level totals is `folded` ([valuation-history.md](valuation-history.md))
- Live vendor prices or live FX
- Credit / Property as selectable types
- A hand-edited account-level `CurrentValue`
- Portal pages other than the Dashboard consumption contract
- New write policies
- Lots, realized gain, performance attribution
- Customer ledger-write

---

## 3. Stories

1. As an Adviser I open the Dashboard and see current net worth, per currency, for my assigned customers.
2. As a TenantAdmin I see the same for the whole firm.
3. As an Adviser I open one customer and see that customer’s current net worth and the same breakdowns.
4. As an Adviser I see cash, holding market value, and net by currency; Closed accounts do not appear.
5. As an Adviser I see breakdowns by customer, by account type, and the top holdings, the largest value in the reporting currency first ([net-worth-breakdown-fold.md](net-worth-breakdown-fold.md)).
6. As a Customer I read my own net worth.
7. As an Adviser I cannot see another adviser’s customer (404).

---

## 4. Rules

| ID | Rule |
| --- | --- |
| R1 | Missing / dead Bearer → 401, never 302. Policy fail → 403. TenantAdmin / Adviser: other-tenant, unassigned Customer, missing id → 404. SystemAdmin: missing id → 404; another tenant’s id is allowed. |
| R2 | Path and JSON `id` are `PublicId`. Internal ints never appear. |
| R3 | Reads are `GET /net-worth` (firm / adviser scope) and `GET /users/customers/{id}/net-worth` (one Customer). The Customer route sits under the existing people namespace. A second read sits there with the same scope: `GET /users/customers/{customerId}/tax-years/{taxYear}` ([tax-year-events.md](tax-year-events.md) R1). A third: `GET /users/customers/{id}/performance` ([customer-performance.md](customer-performance.md) R1). The fields `asOf`, `currencies`, `folded` and `byCustodyMode` of the Customer read are also returned inside the two reads of a fact find, as `netWorth`, worked out by the same code for the Customer of that read ([fact-finds.md](fact-finds.md) R22; accepted and landed 2026-12-22). A given advice record keeps the same four fields as they were at the moment it was given, written once, and its reads return that copy as `netWorth` ([advice-records.md](advice-records.md) R27; accepted and landed 2026-12-23). Every one of these reads counts the Accounts of the Customers in its scope and no other Account: a fund account is in none of them ([managed-funds.md](managed-funds.md) R35; accepted 2026-12-25, not landed). |
| R4 | TenantAdmin / Adviser omit `tenantId` (400 if present). SystemAdmin may pass `tenantId` on the firm read, same as other ledger lists. The Customer read uses the customer PublicId only. |
| R5 | Closed accounts are excluded. Open accounts only. |
| R6 | Results are arrays per currency: the amounts of `currencies` and of every breakdown stay in their own currency. Same-currency FX is not applied. Beside them, the top-level `folded` is the `net` of each entry of `currencies` folded into the Tenant's reporting currency at today's rates ([valuation-history.md](valuation-history.md) R14, R15); each entry of `byCustomer`, `byAccountType` and `byCustodyMode` also has `folded`, and each item of `topHoldings` has `folded` `{ status, fx, value }`, with the same rate row for a currency everywhere in the read ([net-worth-breakdown-fold.md](net-worth-breakdown-fold.md) R3–R9). |
| R7 | Cash = existing computed cash balance (SUM of posted cash legs). Holding market value = quantity × `IMarketData` price in quote currency. No price → market value 0, and the holding is still listed. Quantity ≤ 0 is omitted. |
| R8 | Phase 2 has no Credit. Liabilities array is empty. Do not invent a negative-cash rule. |
| R9 | Adviser sees only assigned Customers. TenantAdmin sees the firm: the Accounts of every Customer of the Tenant. SystemAdmin sees the same of the chosen tenant. A fund account belongs to no Customer and is in no net worth, in no breakdown and in no top holding, whoever asks ([managed-funds.md](managed-funds.md) R35; accepted 2026-12-25, not landed). |
| R10 | Current point-in-time only. No `asOf` parameter. No stored snapshot. |

---

## 5. Domain

No new types. Reads existing `Account`, cash-leg projection, `Holding`, and `Instrument` (via `IMarketData`).

---

## 6. Database

None. No script.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Query | `GetNetWorth` | Per-currency totals + breakdowns for the caller’s scope | `accounts.read`; isolation; Open accounts only |
| Query | `GetCustomerNetWorth` | Same shape for one Customer | `accounts.read`; Customer exists and is in scope; else 404 |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/net-worth` | `accounts.read` | 200 item | 401 / 403 / 404 |
| GET | `/users/customers/{id}/net-worth` | `accounts.read` | 200 item | 401 / 403 / 404 |

Two more reads sit under this prefix and take the scope of `GET /net-worth`: the funds under management series, `GET /net-worth/funds-under-management` ([valuation-history.md](valuation-history.md) R1, R3), and the movement of funds under management, `GET /net-worth/funds-under-management/movement` ([funds-under-management-report.md](funds-under-management-report.md) R1, R3; accepted 2026-12-10, landed 2026-12-10). Their field rules are in those specs.

Optional query on the firm read: `customerId` (PublicId) to narrow to one Customer without changing route. Prefer the dedicated Customer route for the detail page.

### 8.1 Body (success)

```json
{
  "asOf": "2026-10-12T16:00:00Z",
  "currencies": [
    {
      "currency": "NZD",
      "assets": { "cash": 1000.00, "holdings": 5000.00, "total": 6000.00 },
      "liabilities": { "total": 0 },
      "net": 6000.00
    }
  ],
  "folded": {
    "currency": "NZD",
    "total": 6000.00,
    "complete": true,
    "currencies": [
      { "currency": "NZD", "total": 6000.00, "status": "Folded", "fx": null, "value": 6000.00 }
    ]
  },
  "breakdowns": {
    "byCustomer": [
      { "customerId": "<publicId>", "name": "Demo Customer", "currencies": [ /* same currency shape */ ], "folded": { /* shape of the top-level folded */ } }
    ],
    "byAccountType": [
      { "type": "Brokerage", "currencies": [ /* same currency shape */ ], "folded": { /* shape of the top-level folded */ } }
    ],
    "topHoldings": [
      { "instrumentId": "<publicId>", "symbol": "DEMO", "quantity": 100, "marketValue": 5000.00, "currency": "NZD",
        "folded": { "status": "Folded", "fx": null, "value": 5000.00 } }
    ]
  }
}
```

Field rules stay in this file; the rules of the top-level `folded` are [valuation-history.md](valuation-history.md) R14, R15 and §8.1, and those of `folded` on a breakdown entry and on a holding, and of the order and the length of `topHoldings`, are [net-worth-breakdown-fold.md](net-worth-breakdown-fold.md). `byCustodyMode` is shaped as `byAccountType`, with `custodyMode` ([custody-mode-grouping.md](custody-mode-grouping.md)). The resource catalog is in [api-design.md](../api-design.md).

### 8.2 Errors

Ordinary validation stays in `errors`. Cross-tenant or unassigned Customer → 404. No new `code` unless api-design already names it.

---

## 9. UI

Adviser Portal Dashboard (later portal cut) consumes `GET /net-worth` for the home view and `GET /users/customers/{id}/net-worth` on the customer detail. Existing Customers, Accounts, and holdings reads stay available for the rest of the page.

Recommended first Dashboard widgets (from discussion):

- Per-currency totals (assets / liabilities / net)
- Breakdown by customer, by account type, top holdings
- Customer list with net worth (click through to customer detail)
- Recent activity (reuse existing transactions list)

Defer: Credit/Property. The charts, the series and the folded total are [valuation-history.md](valuation-history.md) §9.

No portal page in this slice. Pages live in [adviser-portal/](../adviser-portal/README.md).

---

## 10. Tests

The tests are the executable form of §4. Where they live:

| Project | Where |
| --- | --- |
| Application.FunctionalTests | Folder `NetWorth/` |
| Application.UnitTests | `NetWorth/TopHoldingsRankTests` ([net-worth-breakdown-fold.md](net-worth-breakdown-fold.md) R10, R11) |
| Infrastructure.IntegrationTests | Two-tenant fixture: other tenant's customer id → 404 |

---

## 11. Locked in this spec

No new ADR.

| Item | Lock |
| --- | --- |
| Scripts / policy | None. Reuse `accounts.read`. Add `instruments.read` only if the price path requires a second policy. |
| Caller | TenantAdmin, Adviser, SystemAdmin (Scalar). A Customer reads their own (§1). |
| Scope | Current point-in-time. Per-currency arrays, the top-level `folded` ([valuation-history.md](valuation-history.md)) and a `folded` on each breakdown entry and each top holding ([net-worth-breakdown-fold.md](net-worth-breakdown-fold.md)). Open accounts only. Two routes. Breakdowns as sketched. |
| No-price / zero-qty | No price → market value 0 (holding still listed in topHoldings). Quantity ≤ 0 omitted. |
| Breakdown sort | Currencies: ascending by code. `byCustomer`: by `name` then `customerId`. `byAccountType`: by enum name. `byCustodyMode`: by enum name. `topHoldings`: the folded items by `folded.value` descending, then `symbol`, then `instrumentId`; then the items that are not folded by `currency`, then `marketValue` descending, then `symbol`, then `instrumentId` ([net-worth-breakdown-fold.md](net-worth-breakdown-fold.md) R10). |
| Limit | `topHoldings`: at most 10 items, fixed. No limit on the other breakdowns ([net-worth-breakdown-fold.md](net-worth-breakdown-fold.md) R11). |

Still open, not this slice:

- Net worth of a past day with External accounts (stored valuations: [valuation-run.md](valuation-run.md); the funds under management series: [valuation-history.md](valuation-history.md))
- Live market data
- Portal page implementation (Dashboard and ledger pages)
- A paged read of net worth per Customer for a firm with very many Customers. The limit of `topHoldings` is 10 ([net-worth-breakdown-fold.md](net-worth-breakdown-fold.md))

---

## 12. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/net-worth.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-11-02 | [customer-portal.md](../customer-portal/customer-portal.md) | A Customer reads their own net worth |
| 2026-11-10 | [leg-accounts.md](leg-accounts.md) | Cash per Account from the legs on that Account |
| 2026-11-18 | [custody-mode-grouping.md](custody-mode-grouping.md) | `breakdowns.byCustodyMode` |
| 2026-11-26 | — | The changes above were folded into the body. No rule changed |
| 2026-11-26 | [valuation-run.md](valuation-run.md) | Out: daily snapshots point at the stored valuations |
| 2026-11-26 | [valuation-history.md](valuation-history.md) | R6 and §8.1: the top-level `folded`; Out, §9 and "Still open": the series and the charts point there |
| 2026-11-28 | [tax-year-events.md](tax-year-events.md) | R3: a second read under the Customer with the same scope |
| 2026-12-03 | [net-worth-breakdown-fold.md](net-worth-breakdown-fold.md) | §1, Out, story 5, R6, §8.1, §10: `folded` on each breakdown entry and each top holding; §11: the Caller row names a Customer's own read, the sort and the limit of `topHoldings`; "Still open": the limit is decided |
| 2026-12-05 | [customer-performance.md](customer-performance.md) | R3: a third read under the Customer with the same scope |
| 2026-12-10 | [funds-under-management-report.md](funds-under-management-report.md) | §2 Out, §8: the movement of funds under management, a third read under `/net-worth` with the scope of this one. Accepted, not landed |
| 2026-12-22 | [fact-finds.md](fact-finds.md) | R3: four fields of the Customer read are also returned inside the reads of a fact find. No rule changed. Accepted, not landed |
| 2026-12-22 | [fact-finds.md](fact-finds.md) | Landed as written. No rule changed |
| 2026-12-23 | [advice-records.md](advice-records.md) | R3: the four fields of the Customer read are also kept by a given advice record. No rule changed. Accepted, not landed |
| 2026-12-23 | [advice-records.md](advice-records.md): landed as written. No rule changed |
| 2026-12-25 | [managed-funds.md](managed-funds.md) | R3, R9: the reads count the Accounts of Customers; a TenantAdmin sees the Accounts of every Customer of the Tenant; a fund account is in no net worth. Accepted, not landed |
