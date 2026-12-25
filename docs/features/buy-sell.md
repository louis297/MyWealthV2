---
title: Buy / Sell / Stock in-out
status: accepted
language: en
owner: ""
created: 2026-10-11
last_updated: 2026-12-26
related:
  - ../function-plan.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../architecture.md
  - ../glossary.md
  - ../adr/0004-money-as-decimal-with-currency.md
  - ../adr/0010-instrument-catalog.md
  - ../adr/0011-ledger-cash-holdings-reversal.md
  - ../adr/0015-idempotency-keys.md
  - instruments.md
  - accounts.md
  - posting.md
  - holdings.md
  - custody-modes.md
  - external-caller-numbers.md
  - in-kind-transfers.md
  - transaction-create-routes.md
  - fund-units.md
---

# Buy / Sell / Stock in-out

Cash + security legs on the existing Transaction aggregate: the types `Buy`, `Sell`, `StockIn` and `StockOut`, their legs, and the average-cost rule. Each type has its own create route, `POST /transactions/buy`, `/sell`, `/stock-in` and `/stock-out`, with a flat body ([transaction-create-routes.md](transaction-create-routes.md) R14–R17). No new table (tables from `0014_holdings.sql`). `0016_transaction_type_stock_in_out.sql` widens the type check so StockIn and StockOut can be stored. Stock in/out has no cash leg.

Where the numbers of a `Buy` / `Sell` come from depends on the custody mode of the Account. On an External account a person enters the trade with the executed price ([external-caller-numbers.md](external-caller-numbers.md)). On a Custodial account no person enters these types: a `Buy` / `Sell` is the fill of an order ([orders.md](orders.md)), and a `StockIn` / `StockOut` is written by an in-kind transfer ([in-kind-transfers.md](in-kind-transfers.md)). The legs, the cost and the release are the same in every case.

This file states the rules as they are today. §13 lists what changed here, by date.

Split / Bonus / Scrip are accepted in [split.md](split.md). No portal page. No price on the holdings read.

**Status is `accepted` and landed** on repo master `821c715` (2026-10-12). Script `0016_transaction_type_stock_in_out.sql` (`CK_Transactions_Type` widened to 0–11). TestSeed has one `Buy` and one `StockIn` on the demo brokerage. Split / Bonus / Scrip are the next accepted slice on these same tables ([split.md](split.md)).

---

## 1. Summary

A TenantAdmin or Adviser records a `Buy`, `Sell`, `StockIn`, or `StockOut` on an **Open** Brokerage or Other account of an assigned / same-tenant Customer. SystemAdmin does the same on Scalar for a chosen tenant. Customer receives 403. Bank and Cash refuse every security leg.

The header is the existing Transaction. Each of these types has exactly one security leg. `Buy` / `Sell` also have one `Principal` cash leg and, when a fee applies, one `Fee` cash leg. `StockIn` / `StockOut` have no cash leg. The `Holdings` projection is upserted in the same Account-locked command. Cost stays average cost in the instrument quote currency.

---

## 2. Scope

**In**

- Domain: types `Buy`, `Sell`, `StockIn`, `StockOut` on the existing `Transaction` aggregate. Exactly one security leg. `Buy` / `Sell` also have exactly one cash leg. Average-cost update on the existing `Holding` projection.
- Application: `CreateTrade` and `CreateStockMovement` ([transaction-create-routes.md](transaction-create-routes.md) §7) and `ReverseTransaction` for the four types. The price and the rate come from the caller on an External account, and from the broker and `IFxRate` on a fill (R10, R12).
- No new table or column. Tables and columns from [holdings.md](holdings.md) (`0014_holdings.sql`). Script `0016_transaction_type_stock_in_out.sql` only widens `CK_Transactions_Type` to 0–11.
- No new policy. Writes reuse `transactions.create`. Holdings read stays `accounts.read`.
- Isolation tests + Development / TestAppHost `TestSeed` (one `Buy` and one `StockIn` on an existing demo brokerage).
- Amend the type tables in [posting.md](posting.md) and [holdings.md](holdings.md) in the same accept change.

**Out**

- Split / Bonus / Scrip ([split.md](split.md)). Security-only, total cost unchanged, client sends the new total quantity.
- Dividend (ordinary cash type; no instrument).
- Adviser Portal pages.
- Price or market value on `GET /accounts/{id}/holdings`. Net worth, snapshots, Dashboard.
- Live vendor calls on the request path. `IMarketData` and `IFxRate` read local tables.
- Lots, wash sales, realized-gain reports, short positions. Fees are [trade-fees.md](trade-fees.md).
- Multi-instrument Buy/Sell (one security leg per header this increment).
- Cross-account transfer.
- Property / Credit selectable.
- Hand-edited holding quantity or cost.
- A second POST collection. `UPDATE` / `DELETE` of a posted transaction.
- Customer ledger-write.

---

## 3. Stories

1. As an Adviser I record a `Buy` of an instrument on an External Brokerage account, with the price it was executed at, so quantity and cash both move.
2. As an Adviser I record a `Sell` and the cash increases while the holding quantity falls at average cost.
3. As an Adviser I cannot Buy or Sell on Bank or Cash (400).
4. As an Adviser I cannot pick a disabled instrument (400). A trade across currencies without `fxRate` → 400.
5. As an Adviser I cannot Sell more than the current holding quantity (400). After the command, cash `SUM ≥ 0` and holding quantity `≥ 0`.
6. As an Adviser I reverse a Buy or Sell. The original row stays. The reverse restores cash and quantity.
7. As an Adviser I record a `StockIn` (quantity + cost, no cash) so shares arrive from outside without a buy.
8. As an Adviser I record a `StockOut` so shares leave at average cost without a sell.
9. As a Customer I receive 403 on every write.

---

## 4. Rules

| ID | Rule |
| --- | --- |
| R1 | Missing / dead Bearer → 401, never 302. Policy fail → 403. TenantAdmin / Adviser: other-tenant, unassigned Customer, missing id → 404. SystemAdmin: missing id → 404; another tenant’s id is allowed. |
| R2 | Path and JSON `id` are `PublicId`. Internal ints never appear. Create / reverse return `201 { "id" }` of the Transaction. |
| R3 | Writes are `POST /transactions/buy`, `/sell`, `/stock-in`, `/stock-out` ([transaction-create-routes.md](transaction-create-routes.md) R2) and `POST /transactions/{id}/reverse`. Not under `/users`. |
| R4 | TenantAdmin / Adviser omit `tenantId` (400 if present). SystemAdmin create requires `tenantId`, same as posting and holdings. |
| R5 | Account must be Open, same tenant, and visible to the caller. Closed → 400. Disabled Customer on create / reverse → 400 `disabled` / `target=user`. |
| R6 | Account type must be Brokerage or Other. Bank / Cash → 400. |
| R7 | Instrument must exist, same tenant, and `IsActive`. Missing or of another tenant → 404. Disabled → 400 `errors.InstrumentId` with `Instrument is disabled.` (transaction-create-routes R14). The unit Instrument of a managed fund is refused on `buy` and on `sell`: 400 `errors.InstrumentId`, `A unit of a managed fund is issued and cancelled by its fund.` ([fund-units.md](fund-units.md) R6; accepted 2026-12-25, landed 2026-12-26). |
| R8 | The types of this spec are `Buy`, `Sell`, `StockIn` and `StockOut`. On an External account a person enters each on its own route (R3). On a Custodial account the hand entry of each is refused for every caller (400 `errors.AccountId` on its route, custody-modes §4.2.1, transaction-create-routes R5): a `Buy` / `Sell` is written by the platform from the fill of an order (source `OrderFill`; orders R48), and a `StockIn` / `StockOut` by an in-kind transfer when the custodian's movement confirms it (source `InKindTransfer`, memo `Transfer in` / `Transfer out`, an in-kind transfer detail; in-kind-transfers R36–R38). `Split` / `Bonus` / `Scrip` are [split.md](split.md). |
| R9 | The body is flat: `instrumentId` (required) and `quantity` `> 0` (else 400 `errors.Quantity`) at the top level, with no `type` and no `security` list. `Buy` / `Sell` also take `price`, the executed price (`> 0`, at most 8 decimals; required, else 400 `errors.Price`). The body may carry `fee` and, when the instrument's quote currency differs from the Account currency, must carry `fxRate`; `fxRate` is refused when they match (external-caller-numbers §4.2). `StockIn` also requires `cost` `≥ 0` (client-supplied, quote currency; else 400 `errors.Cost`). `StockOut` is `instrumentId` + `quantity` only. A member the route's body does not have (`cost` or `amount` on a trade, `cost` on `stock-out`, `cash`, `currency`) → 400 `Bad request` (transaction-create-routes R3, R14, R16, R17). |
| R10 | **Price.** `Buy` / `Sell` only. On an External account the price is the caller's; `IMarketData` is not called, and a missing stored price does not matter. On a fill the price is the broker's fill price, and `IMarketData` is not read either (orders R32). The price is not stored on the leg; a fill keeps it in its execution detail (orders R35). |
| R11 | `Buy` / `Sell` cost on the security leg is `quantity × price` in the instrument quote currency; a `Buy` with a fee has cost `gross + fee` (trade-fees R16). Body must not send a currency. `StockIn` cost is the client amount, or the transfer's cost, in the same quote currency. `StockOut` releases average cost (R15). |
| R12 | `Buy` / `Sell` cash-leg currency is `Account.Currency`. If the quote currency differs, the rate is the caller's `fxRate` on an External account, with an FX detail of source `Caller`; on a fill the server calls `IFxRate` for the UTC date of the posting, and a missing pair is never treated as 1 (a buy order must be in the Account's currency; a sell fill in another currency is converted: orders R9, R34). Same-currency FX is 1. Cash amount is server-computed: `Buy` decreases cash (`amount < 0`); `Sell` increases cash (`amount > 0`). A fee is a second cash leg with role `Fee` on the same Account, with the principal's rate and rounding and a fee detail of kind `Brokerage` (trade-fees R7, R14, R18). `StockIn` / `StockOut` have no cash leg; a cash / amount field on those bodies → 400 `Bad request` (R9). |
| R13 | Security-leg quantity is stored signed: `Buy` / `StockIn` `+quantity`; `Sell` / `StockOut` `−quantity`. After insert, quantity `SUM` per `(Account, Instrument)` `≥ 0`. Cash `SUM ≥ 0` on non-Credit accounts. The cash check counts the fee leg. On a Custodial account the cash of a buy and the quantity of a sell are reserved when the order is placed (orders R12, R13). On an External account a hand entry is also checked at its own place: no quantity of the holding is below 0 at any step of its walk, and an entry that takes cash leaves no balance below 0 from its own step on ([backdated-entries](backdated-entries.md) R8, R19). |
| R14 | `Sell` / `StockOut` quantity must not exceed the current holding quantity for that instrument (400). No holding → 400. `Buy` / `StockIn` may be the first security activity for that instrument (creates the holding). On an External account the quantity is the quantity of the holding at the entry's place in the order of `bookedAt`, then the id; for an entry that is not backdated it is the current quantity ([backdated-entries](backdated-entries.md) R12, R13). |
| R15 | Projection upsert in the same Account-locked command. Callers never PUT a holding. `Buy` / `StockIn` add cost. `Sell` / `StockOut` release cost: `released = Round(oldCost × sellQty / oldQty, 4, MidpointRounding.AwayFromZero)`; remaining = oldCost − released. Selling the full quantity leaves remaining 0. Quantity 0 deletes the projection row. Tests assert projection quantity = `SUM` of security-leg quantities and projection cost matches this rule. "Account-locked" means every leg account locked in ascending `Accounts.Id` order (leg-accounts R11). The tax cost of the threshold test releases cost the same way, per Customer in NZD and at NZD's places ([tax-cost-threshold.md](tax-cost-threshold.md) R7); the projection is not changed by it. The formula is one function, `AverageCost.Release`, called with 4 decimal places here ([ledger-check.md](ledger-check.md) R10). The holding walk of the ledger check says what a releasing leg would carry in the order of the dates, and changes no leg (its R9, R23). The released cost on a `Sell` / `StockOut` leg is derived: a ledger replay may restate it to the cost the walk gives, with a record ([ledger-replay.md](ledger-replay.md) R3–R5, [ADR 0022](../adr/0022-derived-cost-restated-in-place.md)). On an External account a hand `Sell` or `StockOut` releases from the position of the holding walk at its own place, not from the `Holdings` row, and the entry ends with a ledger replay of the holding in the same database transaction, which takes the place of the projection upsert ([backdated-entries](backdated-entries.md) R13, R18). |
| R16 | Posted rows are not updated or deleted, except the released cost of a `Sell` / `StockOut` leg that is not reversed, which a ledger replay restates (R15). Reverse copies the opposite cash amount (if any) and the opposite security quantity and cost. One reversal per original. No client `rowVersion`. Account Open. If the reverse would make cash or quantity `< 0` → 400; original stays. A trade can be reversed whatever was posted after it, when the reverse check holds; else 400 ([reverse-in-any-order](reverse-in-any-order.md) R8–R16). Reverse copies the fee leg and its fee detail. A fill and the `StockIn` / `StockOut` of an in-kind transfer are not reversed by hand (orders R37); a later one does not refuse the reverse of an earlier trade by being later. A reverse of a Transaction with a security leg is followed by a ledger replay of its holding, on either custody mode (reverse-in-any-order R18). |
| R17 | `Idempotency-Key` required on create and reverse, same as posting and holdings. |
| R18 | `bookedAt` required instant, as [posting](posting.md) R24. Memo optional 1–200. Reference optional, stored, no uniqueness. On a Custodial account the platform books a fill or a transfer at its own time when it posts. |
| R19 | Customer has no ledger-write policy → 403. |
| R20 | Close still requires cash `SUM = 0` and no `Holdings` row (already locked in holdings R16). Buy / Sell do not change that guard. |

Policies: no new names. `transactions.create` for the four types and reverse.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `Transaction` | Aggregate (existing) | `Buy` / `Sell`: one cash leg + one security leg. `StockIn` / `StockOut`: one security leg, no cash. Still one write. |
| `TransactionCashLeg` | Entity (existing) | One per `Buy` / `Sell` header. Amount server-computed. Currency = account currency. Absent on stock in/out. |
| `TransactionSecurityLeg` | Entity (existing) | Exactly one instrument. Quantity signed. Cost in quote currency. |
| `Holding` | Projection (existing) | Per `(Account, Instrument)`. Average cost. Quantity 0 deletes the row. |
| `TransactionType` | Enum | Accept `Buy`, `Sell`, `StockIn`, `StockOut`. |
| `IMarketData` / `IFxRate` | Ports (existing) | Read local tables. `IFxRate` converts a fill across currencies. `IMarketData` is not read when a `Buy` / `Sell` is posted. |

Invariants:

- `Buy` / `Sell`: the client never supplies the cost or the cash amount. The server computes both from the price (R10–R12).
- `StockIn`: client supplies cost `≥ 0` in the quote currency. No price call. No cash.
- `StockOut`: no client cost. Release at average. No cash.
- Price is not persisted on the leg.
- Average cost is the only cost rule. Release uses the rounding in R15.
- Insert lands Posted. No draft.

Domain events: existing `TransactionPosted` / `TransactionReversed`. Do not add a pricing event.

Update [domain-model.md](../domain-model.md) in the same accept change.

---

## 6. Database

No new table and no new column. Tables stay those in [holdings.md](holdings.md) (`0014_holdings.sql`). Do not add EF migrations. Price is not stored. Cash amount and security cost are written by the application from the server price.

`Buy` (7) and `Sell` (8) already fit `CK_Transactions_Type`. `StockIn` (10) and `StockOut` (11) do not. Script `database/schema/0016_transaction_type_stock_in_out.sql` drops and re-adds that check so `Type` is 0–11.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `CreateTrade`, `CreateStockMovement` ([transaction-create-routes.md](transaction-create-routes.md) §7) | Transaction `PublicId` | The route's type; account Open + Brokerage/Other; instrument active; `Buy`/`Sell` price + FX present; quantity `> 0`; `Sell`/`StockOut` ≤ holding; `StockIn` cost `≥ 0`; cash `SUM ≥ 0` when a cash leg exists; projection upsert |
| Command | `ReverseTransaction` (extend) | new Transaction `PublicId` | Opposite legs; result `≥ 0`; one reverse |
| Query | `GetAccountHoldings` (existing) | items | Unchanged. Still no market value. |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| POST | `/transactions/buy`, `/transactions/sell` | `transactions.create` | 201 `{ "id" }` | 400 / 401 / 403 / 404 / 409 |
| POST | `/transactions/stock-in`, `/transactions/stock-out` | `transactions.create` | 201 `{ "id" }` | 400 / 401 / 403 / 404 / 409 |
| POST | `/transactions/{id}/reverse` | `transactions.create` | 201 `{ "id" }` | 400 / 401 / 403 / 404 / 409 |

Create and reverse require `Idempotency-Key`. The create routes are [transaction-create-routes.md](transaction-create-routes.md) §8.

### 8.1 Bodies

`POST /transactions/buy` or `/sell` on an External account. The body below shows the fields this spec owns; it also carries `price`, the optional `fee` and, across currencies, `fxRate` ([external-caller-numbers.md](external-caller-numbers.md) §8.1). No cost and no cash:

```json
{
  "accountId": "<account publicId>",
  "instrumentId": "<instrument publicId>",
  "quantity": 50,
  "bookedAt": "2026-10-11T10:00:00+13:00",
  "memo": null,
  "reference": null
}
```

`POST /transactions/stock-in` (client cost, no cash, no price):

```json
{
  "accountId": "<account publicId>",
  "instrumentId": "<instrument publicId>",
  "quantity": 20,
  "cost": 300.00,
  "bookedAt": "2026-10-11T10:00:00+13:00",
  "memo": null,
  "reference": null
}
```

`POST /transactions/stock-out` is `instrumentId` + `quantity` only (no cost, no cash). SystemAdmin create adds `tenantId`. TenantAdmin / Adviser omit it.

Transaction **item** always uses objects (Q2 = B). Pure-cash items move off flat `amount` / `currency` onto `cash`. Amend [posting.md](posting.md) in the same accept change. Portal does not consume this shape yet.

`Buy` item:

```json
{
  "id": "<transaction publicId>",
  "type": "Buy",
  "bookedAt": "2026-10-10T21:00:00Z",
  "cash": [
    {
      "accountId": "<account publicId>",
      "customerId": "<customer publicId>",
      "amount": -1250.00,
      "currency": "NZD"
    }
  ],
  "security": [
    {
      "accountId": "<account publicId>",
      "customerId": "<customer publicId>",
      "instrumentId": "<instrument publicId>",
      "quantity": 50,
      "cost": 750.00,
      "costCurrency": "USD"
    }
  ]
}
```

Pure-cash item: `security: []`. `OpeningHoldings` / `StockIn` / `StockOut`: `cash: []`. Both arrays hold only legs on accounts the caller can see ([leg-accounts.md](leg-accounts.md) R7). Do not keep a parallel flat `amount` on the item.

### 8.2 Errors

Ordinary validation stays in `errors`: Bank/Cash, disabled instrument (`errors.InstrumentId`), missing price (`errors.Price`), missing FX pair, quantity not `> 0` (`errors.Quantity`), Sell/StockOut over quantity, cash would go negative, StockIn cost `< 0` (`errors.Cost`). A member the route's body does not have (cost or cash on a Buy/Sell, cash on StockIn/StockOut, cost on StockOut) → 400 `Bad request` with no `errors` (transaction-create-routes R3, §8.2). Disabled Customer uses `code=disabled` / `target=user`. Cross-tenant or wrong-collection id → 404. Idempotency mismatch → 409.

---

## 9. UI

None. Pages live in [docs/adviser-portal/](../adviser-portal/). Scalar is enough.

---

## 10. Tests

The tests are the executable form of §4. Where they live:

| Project | Where |
| --- | --- |
| Domain.UnitTests | `Entities/BuySellTests.cs`, `Entities/EnteredTradeNumbersTests.cs` |
| Application.FunctionalTests | `Transactions/BuySellTests.cs`, `Transactions/ExternalTradeTests.cs`; fills in `Orders/` and `Broker/`; in-kind transfers in `InKindTransfers/` |
| Infrastructure.IntegrationTests | Two-tenant fixture: other tenant's account or instrument → 404 |

TestSeed (Development / TestAppHost only): one `Buy` and one `StockIn` on the existing demo brokerage for an existing TestSeed instrument that has a seeded price. Not an Opening. Functional tests create their own rows.

---

## 11. Locked in this spec

No new ADR. Decisions 2026-10-11.

| Item | Lock |
| --- | --- |
| Scripts / policy | No new table or policy. Reuse `transactions.create`. Tables from holdings (`0014_holdings.sql`). `0016_transaction_type_stock_in_out.sql` widens `CK_Transactions_Type` to 0–11 so `StockIn` (10) and `StockOut` (11) can be stored. |
| Caller | TenantAdmin; Adviser (assigned); SystemAdmin (Scalar, `tenantId` on create). Customer 403. |
| Types | `Buy`, `Sell`, `StockIn`, `StockOut`. `Split` / `Bonus` / `Scrip` are accepted in [split.md](split.md), not as `StockIn` / `StockOut`. |
| Legs | Exactly one security leg. `Buy` / `Sell`: exactly one cash leg. `StockIn` / `StockOut`: no cash leg. |
| Price | `Buy` / `Sell` only. External account: the caller's executed price. Custodial account: the broker's fill price. Not stored on the leg. |
| FX | `Buy` / `Sell` only, when quote ≠ account currency. External account: the caller's `fxRate`. A fill: `IFxRate`; a missing pair is never 1. |
| StockIn cost | Client-supplied, `≥ 0`, quote currency. No price call. |
| StockOut / Sell release | `released = Round(oldCost × qty / oldQty, 4, MidpointRounding.AwayFromZero)`. Remaining = old − released. Full quantity → remaining 0. |
| First activity | `Buy` / `StockIn` may create the holding. `Sell` / `StockOut` require an existing holding. |
| Item shape | Always optional `cash: { amount, currency }` + optional `security: [...]`. No flat `amount` on the item. Amend posting.md. |
| Reverse | Opposite legs. If result cash or quantity would be `< 0` → 400. Original stays. |
| Close | Unchanged from holdings R16. |
| Portal | None this slice. |

Open questions: none that block review.

---

## 12. Out / later

- **Split / Bonus / Scrip.** Accepted in [split.md](split.md). Not this slice. Same tables, their own create routes (`/transactions/split`, `/bonus`, `/scrip`), security-only, **total cost unchanged**. Client sends the new total quantity, not a ratio. Do not model them as `StockIn` / `StockOut`.
- Price or market value on `GET /accounts/{id}/holdings`. Net worth. Dashboard. Daily snapshots.
- Lots, wash sales, realized-gain reports, short positions.
- Live vendor calls on the request path. `IMarketData` and `IFxRate` read local tables.
- Multi-instrument Buy/Sell.
- Cross-account transfer. Property / Credit. Customer ledger-write.

---

## 13. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/buy-sell.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-11-10 | [leg-accounts.md](leg-accounts.md) | R15, §8.1: the Account is on each leg |
| 2026-11-14 | [utc-instants](../fixes/utc-instants.md) | R10, R12: the UTC date of `bookedAt` |
| 2026-11-15 | [trade-fees.md](trade-fees.md) | R11–R13, R16: the fee leg |
| 2026-11-16 | [ledger-write-guards](../fixes/ledger-write-guards.md) | R16: only the latest security activity is reversed |
| 2026-11-17 | [custody-modes.md](custody-modes.md) | R8: hand `StockIn` / `StockOut` refused on a Custodial account |
| 2026-11-18 | [external-caller-numbers.md](external-caller-numbers.md) | R9–R12: the caller's price, fee and rate on an External account |
| 2026-11-23 | [orders.md](orders.md) | R8–R14, R16: on a Custodial account a trade is an order fill |
| 2026-11-24 | [in-kind-transfers.md](in-kind-transfers.md) | R8: `StockIn` / `StockOut` on a Custodial account |
| 2026-11-26 | — | The changes above were folded into the body. No rule changed |
| 2026-11-28 | [tax-cost-threshold.md](tax-cost-threshold.md) | R15: the tax cost in NZD uses the same release rule; the projection does not change |
| 2026-12-06 | [transaction-create-routes.md](transaction-create-routes.md) | Summary, R3, §7, §8: a create route per type. R7–R9, §8.1, §8.2: the flat body, its keys, the Custodial refusal at `errors.AccountId`, a member the body does not have → 400 |
| 2026-11-29 | [ledger-check.md](ledger-check.md) | R15: the release is `AverageCost.Release`; the holding walk says what a leg would carry in the order of the dates |
| 2026-11-29 | [ledger-replay.md](ledger-replay.md) | R15: the released cost on a leg is derived and may be restated by a ledger replay. R16: the same exception |
| 2026-11-29 | [backdated-entries.md](backdated-entries.md) | R13, R14: the quantity at the entry's place on an External account. R15: the release of a hand `Sell` or `StockOut` comes from the position at its place, and the entry ends with a ledger replay. R16: a hand reverse on an External account is followed by one |
| 2026-11-29 | [reverse-in-any-order.md](reverse-in-any-order.md) | R16: the order rule is replaced by the reverse check; a ledger replay follows a reverse on either custody mode |
| 2026-12-25 | [fund-units.md](fund-units.md) | R7: a hand `Buy` or `Sell` refuses the unit Instrument of a managed fund. Accepted, landed 2026-12-26 |
