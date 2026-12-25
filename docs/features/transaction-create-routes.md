---
title: Transaction create routes
status: accepted
language: en
owner: ""
created: 2026-12-06
last_updated: 2026-12-26
related:
  - ../roadmaps/transaction-create-routes-roadmap.md
  - ../future-plans.md
  - posting.md
  - leg-accounts.md
  - custody-modes.md
  - buy-sell.md
  - holdings.md
  - split.md
  - external-caller-numbers.md
  - external-income.md
  - cross-currency-trades.md
  - trade-fees.md
  - portfolios.md
  - backdated-entries.md
  - period-close.md
  - account-closure.md
  - transaction-source.md
  - internal-transfers.md
  - fx-conversions.md
  - adjustments.md
  - adjustment-review.md
  - advisory-fee-collection.md
  - rich-demo-seed.md
  - bff-adviser-portal.md
  - ../fixes/ledger-write-guards.md
  - ../fixes/utc-instants.md
  - ../adr/0015-idempotency-keys.md
  - ../adviser-portal/adviser-portal-dashboard.md
  - ../api-design.md
  - ../glossary.md
  - fund-units.md
---

# Transaction create routes

Item 4 of [future-plans.md](../future-plans.md), planned in [transaction-create-routes-roadmap.md](../roadmaps/transaction-create-routes-roadmap.md). `POST /transactions` takes one body for 13 types, and most of its field rules are "refused unless the type is …". After this slice every type a person can enter has its own `POST /transactions/{action}` route with a body of only the fields that type takes, and `POST /transactions` is gone.

The slice changes the request, not the ledger. A Transaction posted through a new route is the one `POST /transactions` posts today for the same input: the same factory, the same checks in the same order, the same legs and details.

New: 13 routes under `/transactions`. Removed: `POST /transactions`. No new permission, `TransactionType`, table, script, Domain member, source kind, job, port, problem code or domain event. The BFFs and the simulator do not change. The Adviser Portal keeps its one create page.

**Status is `accepted` (2026-12-06), landed 2026-12-06.** It is a build contract. Every point of §11 was confirmed on 2026-12-06, each as recommended. The changes to other docs in §13 were made when the spec was accepted. Where the code and its tests are: §14. What the build found: §15.

---

## 1. Summary

An Adviser, a TenantAdmin or a SystemAdmin enters a Transaction on an External account at the route of its type: `POST /transactions/buy`, `/transfer-out`, `/split` and ten more. The body has no `type`, names one Instrument at the top level, and takes a positive `amount` where the route gives the direction. A member the body does not have is refused.

The one rule that distinguishes this slice: **the route is the type, and nothing else changes.** The work lands in seven cuts, one per family of types and one that removes `POST /transactions`. A type has exactly one create route on `master` at all times.

---

## 2. Scope

**In**

- HTTP (`webapi`): the 13 routes of R2; `POST /transactions` refuses each type from the cut that moves it, and is removed in the last cut
- Application: one command per family (§7); the steps every create route shares, written once; `CreateTransaction` deleted in the last cut
- The rich seed: the entries it makes on External accounts go through the new commands
- Adviser Portal: `/accounts/:id/transactions/new` sends the request of the type's route (§9)
- Tests listed in §10: the tests of each type move to its route

**Out**

- Any rule of the ledger: what a type posts, the cash and holding checks, the entry check, the reverse check, period close. A rule found wrong on the way is reported and gets its own fix
- The manual entry matrix. Every cell stays; only the key of a refusal moves (R5)
- `POST /transactions/transfer`, `/fx`, `/fx/quote` and `/dividend`: their names, bodies and handlers. They may adopt the common steps later as a refactor of their own
- Read and reverse: `GET /transactions`, `GET /transactions/{id}`, `POST /transactions/{id}/reverse`, and the Transaction item
- A create route for `Adjustment` or `Fee`, and a hand entry on a Custodial account
- A permission per route
- A page per type in the Adviser Portal, and any change to the Customer Portal or the Back Office, which write no Transaction
- Domain, `database/schema/`, the BFFs, the simulator, the smoke tests
- A rewrite of idempotency records made on `POST /transactions`

---

## 3. Stories

1. As an Adviser I record a buy my Customer made at another broker by sending the instrument, the quantity, the price, the fee and the broker's rate, and nothing that belongs to another kind of entry.
2. As an Adviser I record money that left an outside account as the amount that left, without a minus sign.
3. As a developer who calls the API I read the body of a route in the OpenAPI document and it lists only the fields that route takes.
4. As a developer who sends a field the route does not know I get a 400, not a 201 that ignored it.
5. As the platform I keep every rule of a hand entry in one place per family, and the steps all families share in one place.

---

## 4. Rules

### 4.1 Common rules

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission. Every route of R2 takes `transactions.create`, with the rules of posting R1–R4a and leg-accounts R6: missing / dead Bearer → 401, never 302; Customer → 403; a disabled current tenant → 403; TenantAdmin / Adviser omit `tenantId` (400 if present); SystemAdmin must send it (missing → 400, unknown → 404, disabled → 400 `disabled` / `target=tenant`). An Account of another tenant, of an unassigned Customer (Adviser), or missing → 404, before any rule that needs the Account. |
| R2 | **Routes.** One create route per type, named by the kebab-case of the `TransactionType`: the table below. The type comes from the route and never from the body. `Path {id}` and JSON ids are `PublicId` (posting R2). |
| R3 | **Body.** Every body has `accountId` (required), `bookedAt` (R6), optional `memo` and `reference` (posting R23), `tenantId` by R1, and the fields its family names in §4.2–§4.7. It has no `type`. A member the body of the route does not have → 400 from the JSON reader: a problem with the title `Bad request` and no `errors` key. This holds for `type`, `currency`, `cash` and `ratio`, for `security` on a route that names one Instrument, for a field of another family (`fee` on `stock-in`), and inside a leg of `opening-holdings`. Nothing is validated and nothing is written. The body is read after the policy, so a caller without the permission still gets 401 or 403. |
| R4 | **Order of checks.** The order `POST /transactions` has today, which custody-modes R6, external-caller-numbers R3 and period-close R15 name. (1) The policy. (2) The JSON reader (R3). (3) Request-shape validation: a field that is present has the shape its rule gives it, whatever the Account; `Idempotency-Key`; `tenantId` by role; `bookedAt` not later than the server clock plus 5 minutes. (4) The tenant. (5) The idempotency record of the key: replay or 409 (R8). (6) A disabled tenant. (7) The Account in the caller's scope, else 404; its row is locked. (8) Closed, closing, Disabled Customer (posting R6, R7; account-closure R12). (9) The custody mode (R5). (10) `bookedAt` required, and not in the closed period (R6). (11) The rules of the family that need the Account or the Instrument. (12) The Transaction and the idempotency record are written. (13) For a Transaction with a security leg, the ledger replay of each of its holdings (backdated-entries R18–R21). (14) The entry check of the cash (backdated-entries R6–R9), then cash `SUM ≥ 0` (posting R9). Steps 5 to 14 run in one database transaction; a refusal writes nothing. |
| R5 | **External accounts only.** Every route of R2 is a hand entry on an External account. On a Custodial account → 400 `errors.AccountId` with the message the manual entry matrix has for the type (custody-modes §4.2.1), where `POST /transactions` answers under `errors.Type`. `POST /transactions/dividend` already answers this way (external-income R2). The matrix and `CustodyRules` do not change. The check is step 9 of R4, so a Custodial account is refused whatever the rest of the body holds, `bookedAt` included. |
| R6 | **Booking time.** `bookedAt` is the caller's and required, with `Z` or an offset, and not later than the server clock plus 5 minutes (custody-modes R11, posting R24). Missing → 400 `errors.BookedAt`, in the handler after R5. One in the closed period of the Tenant → 400 `errors.BookedAt` (period-close R14). Every entry gets the entry check at its own place (backdated-entries R2). |
| R7 | **The same Transaction.** A request on a route of R2 writes what `POST /transactions` writes today for the same type and the same values: the same `Transaction` factory, source `Manual` with no source id (transaction-source R4), the same legs, details and holding rows, and the same refusals with the same messages, except where a rule of this spec names another key or message. A reader of the item cannot tell which route posted a Transaction. |
| R8 | **Idempotency.** Every route requires `Idempotency-Key`, a UUID (posting R21, ADR 0015). The request hash holds the method, the path and every field of the body. Replay with the same hash → the original `201 { id }`; the same key with another hash → 409. A key used on one route and sent to another → 409, because the path differs. |
| R9 | **Answer.** `201 { "id" }` with `Location: /transactions/{id}`, as the three type-specific routes that exist. |
| R10 | **Not carried over.** Three branches of `CreateTransaction` can only run for a Custodial account, which R5 refuses first: the read of the `Holdings` row "of now" for a sell or a stock movement, the projection sync in place of the ledger replay, and the available cash check of withdrawals R36. The new handlers do not have them. The trade lock of portfolios R18 stays on every route that changes a holding. |

| Type | Route | Family | Rules |
| --- | --- | --- | --- |
| `TransferIn` | `POST /transactions/transfer-in` | Cash in and out | R11 |
| `TransferOut` | `POST /transactions/transfer-out` | Cash in and out | R12 |
| `Interest` | `POST /transactions/interest` | Interest | R13 |
| `Buy` | `POST /transactions/buy` | Trades | R14, R15 |
| `Sell` | `POST /transactions/sell` | Trades | R14, R15 |
| `StockIn` | `POST /transactions/stock-in` | Securities in or out | R16 |
| `StockOut` | `POST /transactions/stock-out` | Securities in or out | R17 |
| `Split` | `POST /transactions/split` | Share changes | R18 |
| `Bonus` | `POST /transactions/bonus` | Share changes | R18 |
| `Scrip` | `POST /transactions/scrip` | Share changes | R18 |
| `Opening` | `POST /transactions/opening` | Opening and close-out | R19 |
| `OpeningHoldings` | `POST /transactions/opening-holdings` | Opening and close-out | R20 |
| `CloseOut` | `POST /transactions/close-out` | Opening and close-out | R21 |

### 4.2 Cash in and out

Amends [posting.md](posting.md) R5, R8, R16, R20 and §5.

| ID | Rule |
| --- | --- |
| R11 | **`transfer-in`.** `amount` is required and above 0, else 400 `errors.Amount` with `Amount must be greater than 0.` It has no more decimal places than the Account currency's `DecimalPlaces`, else 400 `errors.Amount` (posting R8). The Transaction is a `TransferIn` with one `Principal` cash leg of plus the amount. |
| R12 | **`transfer-out`.** `amount` is required and **above 0**, with the same two refusals as R11. The server books a `TransferOut` with one `Principal` cash leg of **minus** the amount. A body that sends a negative amount, as `POST /transactions` asks today, → 400 `errors.Amount`. The cash rules stay: `SUM ≥ 0` after the entry and at every later step of the cash walk (posting R9, backdated-entries R6–R9). The item shows the signed leg, as today. |

### 4.3 Interest

Amends [posting.md](posting.md) R16, R20 and §5, and [external-income.md](external-income.md) R9, R22 and R24.

| ID | Rule |
| --- | --- |
| R13 | **`interest`.** `amount` is required, signed, and not 0 (posting R20: a hand `Interest` is either sign), else 400 `errors.Amount` with `Amount cannot be 0.`; decimal places as R11. `taxes` is optional, with every rule of external-income R5–R8 and R22: with at least one tax, `amount` is the gross and above 0, and the taxes add up to at most the gross. `taxes` is a field of this route and of `POST /transactions/dividend` only; on every other route it is a member the body does not have (R3), so the refusal `Taxes can be set on Interest only.` goes. |

### 4.4 Trades

Amends [buy-sell.md](buy-sell.md) R3 and R8, [external-caller-numbers.md](external-caller-numbers.md) R3 and R5–R7, and [cross-currency-trades.md](cross-currency-trades.md) R2.

| ID | Rule |
| --- | --- |
| R14 | **`buy` and `sell`: the body.** Both take the same fields at the top level. `instrumentId`: required; an Instrument of the Account's tenant, else 404; a disabled one → 400 `errors.InstrumentId` with `Instrument is disabled.` `quantity`: required, above 0, else 400 `errors.Quantity`. `price`: **required**, the price per unit at which the trade was filled, in the Instrument's quote currency, above 0, at most 8 decimal places; missing → 400 `errors.Price` with `Price is required on an External account. Enter the executed price.` (external-caller-numbers R5). `fee`: optional, `≥ 0`, with no more decimal places than the quote currency has, else 400 `errors.Fee` (R6 there). `fxRate`: required when the quote currency differs from the Account currency and refused when it does not, at `errors.FxRate`, with the shape and the messages of R7 there. There is no `security` list, no `cost` and no `amount`. The unit Instrument of a managed fund is refused by every create route that takes an `instrumentId` (`buy`, `sell`, `stock-in`, `stock-out`, `split`, `bonus`, `scrip`, `dividend`, `opening-holdings`): 400 `errors.InstrumentId`, or `errors["Security[i].InstrumentId"]` on `opening-holdings`, `A unit of a managed fund is issued and cancelled by its fund.` The check is one guard that every route calls ([fund-units.md](fund-units.md) R6; accepted 2026-12-25, landed 2026-12-26). |
| R15 | **`buy` and `sell`: the rules that stay.** Everything buy-sell, external-caller-numbers, trade-fees and backdated-entries say about a hand trade on an External account: the account types that may hold a security, the cash leg and the `Fee` leg, the FX detail with source `Caller`, the holding as it stood at the entry's place for a `Sell` (backdated-entries R12–R17), the trade lock (portfolios R18), and the ledger replay after the write. No stored price, rate or trade fee schedule is read. |

### 4.5 Securities in or out

Amends [buy-sell.md](buy-sell.md) R3 and R8.

| ID | Rule |
| --- | --- |
| R16 | **`stock-in`.** `instrumentId` and `quantity` as R14. `cost`: required, the total cost of the quantity in the Instrument's quote currency, `≥ 0`, else 400 `errors.Cost`. The rules of a hand `StockIn` stay. |
| R17 | **`stock-out`.** `instrumentId` and `quantity` as R14, and no `cost`: the cost that leaves is derived from the holding at the entry's place (backdated-entries R12–R17). A body that sends `cost` is refused by R3; the refusal `Cost cannot be set on a stock out.` goes. |

### 4.6 Share changes

Amends [split.md](split.md) R3 and R8.

| ID | Rule |
| --- | --- |
| R18 | **`split`, `bonus` and `scrip`.** The three routes take the same body: `instrumentId` as R14, and `quantity`, the **new total quantity** of the holding from `bookedAt` (split; backdated-entries R14), required and above 0, else 400 `errors.Quantity`. No cash, no cost, no ratio. The rules of [split.md](split.md) stay: total cost unchanged, the refusal when a later `Split`, `Bonus` or `Scrip` states a quantity, the ledger replay. |

### 4.7 Opening and close-out

Amends [posting.md](posting.md) R16, R17, R19, R20 and §5, [holdings.md](holdings.md) R3 and R8, and [ledger-write-guards](../fixes/ledger-write-guards.md) Decisions 4 and 5.

| ID | Rule |
| --- | --- |
| R19 | **`opening`.** `amount`: required and above 0, with the two refusals of R11. A cash `Opening` is allowed at most once and only while no leg of another Transaction books into the Account (posting R19). |
| R20 | **`opening-holdings`.** The one route with a list. `security`: required, at least one leg, else 400 `errors.Security`. Each leg has `instrumentId` (required), `quantity` (above 0) and `cost` (required, `≥ 0`), with the error keys of today, `errors["Security[i].Quantity"]` and the like; a leg has no `price` and no `ratio` (R3). A disabled Instrument, and an Instrument that already has a security leg on the Account, → 400 `errors.Security` with the messages of today (holdings R11). No `amount`. |
| R21 | **`close-out`.** `amount`: required and **above 0**, else 400 `errors.Amount`. It is the caller's statement of the cash that is written off, and must equal the cash `SUM` of the Account, else 400 with `CloseOut must bring the cash balance to zero.` (posting R17). The server books a `CloseOut` with one cash leg of minus the amount, so `SUM = 0` after it. It is exempt from the decimal places of R11, because a `SUM` can hold a part smaller than the currency's minor unit (ledger-write-guards Decision 5). An Account whose `SUM` is already 0 cannot be closed out; it is simply closed. |

### 4.8 The shared route

Amends [posting.md](posting.md) R16 and R21, [api-design.md](../api-design.md) §7.7, and the rules of other specs that say a type is refused on `POST /transactions` (§13).

| ID | Rule |
| --- | --- |
| R22 | **One create route per type.** The cut that opens the route of a type removes the type from `POST /transactions`: 400 `errors.Type` from the validator, on both custody modes, with the message of posting R16, which names the types the route still takes. `Dividend` is refused this way today (external-income R10). On `master` no type is accepted by two routes at any time. Inside the branch of a cut both may accept a type between two commits. |
| R23 | **A retry across a cut.** A request that `POST /transactions` answered before a cut, sent again with the same key after it, gets the refusal of R22 and not the stored answer: the validator runs before the idempotency record is read. No first-party client retries across a deployment. The stored records are not rewritten. |
| R24 | **Removal.** When all 13 types have moved, `POST /transactions` is unmapped and `CreateTransaction` is deleted. A `POST` to `/transactions` → 405; there is no endpoint left to authorize. The rules that say `InternalTransfer`, `FxConversion`, `Adjustment`, `Dividend`, `Fee` and `Reversal` are refused on `POST /transactions` keep their ids and are marked removed: none of those types has ever been accepted there, and each keeps the one way in that its own spec gives it. |

### 4.9 Callers

| ID | Rule |
| --- | --- |
| R25 | **The rich seed.** The entries the rich seed makes on External accounts (`TransferIn`, `TransferOut`, `OpeningHoldings`, `StockIn`, `Buy`, `Sell`, and the `Split` or `Bonus` of rich-demo-seed R16) are sent with the command of the family, in the cut that moves the family. The seeded rows do not change: the same types, amounts, dates and order. |
| R26 | **No other caller.** Both BFFs allow `/transactions` by prefix and need no change ([bff-adviser-portal.md](bff-adviser-portal.md) §8.3). The Customer Portal, the Back Office, the simulator and the smoke tests do not call a create route. |

---

## 5. Domain

No change. Each family already has its factory on `Transaction`, and the manual entry matrix stays in `CustodyRules`.

| Route | Factory |
| --- | --- |
| `transfer-in`, `transfer-out`, `opening`, `close-out` | `Transaction.Post`, with the signed amount |
| `interest` | `Transaction.Post`, or `Transaction.PostEnteredInterest` with a tax |
| `buy`, `sell` | `Transaction.PostBuy`, `Transaction.PostSell` |
| `stock-in`, `stock-out` | `Transaction.PostStockIn`, `Transaction.PostStockOut` |
| `split`, `bonus`, `scrip` | `Transaction.PostSplit` |
| `opening-holdings` | `Transaction.PostOpeningHoldings` |

The factories keep their signed `amount`. The handler of `transfer-out` and `close-out` passes minus the body's amount (R12, R21). `Transaction.Post` still refuses a wrong sign; no route can now send one.

---

## 6. Database

No table, column, index or script. `IdempotencyRecords` gains rows with the new paths (R8).

---

## 7. Application use cases

One command and one handler per family. A route sets the type; a body type exists per distinct body, so that R3 holds without a rule in a validator.

| Kind | Name (working) | Routes | Cut |
| --- | --- | --- | --- |
| Shared steps | `HandEntry` | Steps 4 to 10 and 12 to 14 of R4, for an entry on one Account. Drawn out of `CreateTransaction` as a refactor, before any route is added | 1 |
| Command | `CreateCashEntry` | `transfer-in`, `transfer-out` (cut 1); `opening`, `close-out` (cut 6) | 1, 6 |
| Command | `CreateTrade` | `buy`, `sell` | 2 |
| Command | `CreateStockMovement` | `stock-in`, `stock-out`; two body types, since only one has `cost` | 3 |
| Command | `CreateShareChange` | `split`, `bonus`, `scrip` | 4 |
| Command | `CreateInterest` | `interest` | 5 |
| Command | `CreateOpeningHoldings` | `opening-holdings` | 6 |
| Command | `CreateTransaction` (existing) | Loses the types of each cut (R22); deleted in cut 7 (R24) | 1–7 |
| Command | `CreateInternalTransfer`, `CreateFxConversion`, `CreateDividend`, `ReverseTransaction` (existing) | No change | — |
| Query | `GetTransactions`, `GetTransactionById` (existing) | No change | — |

Where each rule lives:

| Rule | Where |
| --- | --- |
| A member the body does not have (R3) | The body types, with `JsonUnmappedMemberHandling.Disallow`. The idempotency key and the request path are set by the endpoint and are not members of a body |
| Shapes that need no Account (R11–R14, R16–R21: required, above 0, the shape of `price`, `fee`, `fxRate` and `taxes`) | The validators |
| The order of R4, the custody mode, `bookedAt`, the closed period, idempotency, the ledger replay, the entry check (R4–R6, R8) | `HandEntry` |
| Decimal places, the Instrument, `fxRate` required or refused, the holding at the entry's place (R11, R14–R18, R20) | The handlers, after the Account is loaded |
| Legs, details, the sign, the `CloseOut` amount, the first `Opening` (R7) | The `Transaction` factories, unchanged |
| The matrix and its messages (R5) | `CustodyRules`, unchanged |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| POST | `/transactions/transfer-in` | `transactions.create` | 201 `{ "id" }` | 400 / 401 / 403 / 404 / 409 |
| POST | `/transactions/transfer-out` | `transactions.create` | 201 `{ "id" }` | the same |
| POST | `/transactions/interest` | `transactions.create` | 201 `{ "id" }` | the same |
| POST | `/transactions/buy`, `/transactions/sell` | `transactions.create` | 201 `{ "id" }` | the same |
| POST | `/transactions/stock-in`, `/transactions/stock-out` | `transactions.create` | 201 `{ "id" }` | the same |
| POST | `/transactions/split`, `/transactions/bonus`, `/transactions/scrip` | `transactions.create` | 201 `{ "id" }` | the same |
| POST | `/transactions/opening`, `/transactions/opening-holdings`, `/transactions/close-out` | `transactions.create` | 201 `{ "id" }` | the same |
| POST | `/transactions` | — | — | 400 `errors.Type` for a moved type (R22); 405 after the last cut (R24) |

Every create route requires `Idempotency-Key` and answers with `Location` (R8, R9). `{id}` routes take a GUID only, so no action name collides with one.

### 8.1 Bodies

SystemAdmin adds `tenantId` to each. `memo` and `reference` are optional on each.

`POST /transactions/transfer-in`, `/transfer-out`, `/opening`, `/close-out`:

```json
{
  "accountId": "<account publicId>",
  "amount": 250.00,
  "bookedAt": "2026-09-24T09:00:00+12:00",
  "memo": "Rent",
  "reference": null
}
```

`POST /transactions/interest`:

```json
{
  "accountId": "<account publicId>",
  "amount": 100.00,
  "taxes": [ { "kind": "Rwt", "ratePercent": 33, "amount": 33.00 } ],
  "bookedAt": "2026-09-30T00:00:00Z"
}
```

`POST /transactions/buy`, `/sell`:

```json
{
  "accountId": "<account publicId>",
  "instrumentId": "<instrument publicId>",
  "quantity": 10,
  "price": 187.42,
  "fee": 4.95,
  "fxRate": 1.6912,
  "bookedAt": "2026-10-02T14:30:00Z"
}
```

`POST /transactions/stock-in` (`stock-out` has no `cost`):

```json
{
  "accountId": "<account publicId>",
  "instrumentId": "<instrument publicId>",
  "quantity": 100,
  "cost": 2500.00,
  "bookedAt": "2026-10-02T00:00:00Z"
}
```

`POST /transactions/split`, `/bonus`, `/scrip`, with `quantity` the new total:

```json
{
  "accountId": "<account publicId>",
  "instrumentId": "<instrument publicId>",
  "quantity": 400,
  "bookedAt": "2026-10-15T00:00:00Z"
}
```

`POST /transactions/opening-holdings`:

```json
{
  "accountId": "<account publicId>",
  "security": [
    { "instrumentId": "<instrument publicId>", "quantity": 100, "cost": 2500.00 }
  ],
  "bookedAt": "2026-01-01T00:00:00Z"
}
```

The item is posting §8.1, unchanged.

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`, no problem `code`) except where named. What moves from `POST /transactions`:

| Case | On `POST /transactions` today | On the route of the type |
| --- | --- | --- |
| A Custodial account | 400 `errors.Type` | 400 `errors.AccountId`, the same message (R5) |
| A field of another type, `type`, `currency`, `cash`, `ratio`, an unknown member | 400 at the field for some, ignored for others | 400 `Bad request`, no `errors` (R3) |
| `amount` of the wrong sign, or 0 | 400 under the empty key, `Amount sign is not valid for this transaction type.` | 400 `errors.Amount`: `Amount must be greater than 0.`, or on `interest` `Amount cannot be 0.` (R11–R13, R19, R21) |
| `price` missing or of a wrong shape | 400 `errors["Security[0].Price"]` | 400 `errors.Price` |
| `quantity`, `cost` of one Instrument | 400 `errors["Security[0].Quantity"]`, `["Security[0].Cost"]` | 400 `errors.Quantity`, `errors.Cost` |
| A disabled Instrument | 400 `errors.Security` | 400 `errors.InstrumentId`; on `opening-holdings` still `errors.Security` |
| More or fewer than one leg | 400 `errors.Security` | Cannot be sent |
| `taxes` on a type other than `Interest` | 400 `errors.Taxes` | 400 `Bad request` (R3) |

What does not move: `errors.Fee`, `errors.FxRate`, `errors.Taxes` and its rows, `errors.BookedAt`, `errors.Memo`, `errors.Reference`, `errors.TenantId`; the refusals under the empty key for a Closed or closing account, the trade lock, cash below 0, the entry check and a `CloseOut` that does not equal the `SUM`; `disabled` / `target=user` and `target=tenant`; 404 for an unknown or another tenant's Account or Instrument; 400 for a missing `Idempotency-Key` and 409 for the same key with another body.

Cross-tenant or wrong-collection id → **404**, not 403. Keep the resource catalog in [api-design.md](../api-design.md) pointing here for the routes, and to the spec of each type for its field rules.

---

## 9. UI

Page contract: [adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md). The page, its type selector with five groups, its fields and its labels stay. The BFF does not change (R26).

| ID | Behaviour |
| --- | --- |
| D116 | `/accounts/:id/transactions/new` sends each type to its own create route: `transfer-in`, `transfer-out`, `interest`, `buy`, `sell`, `stock-in`, `stock-out`, `split`, `bonus`, `scrip`, and `dividend` as today. The body has no `type`. A type with one instrument sends `instrumentId`, `quantity` and, where the type takes them, `price` and `cost` at the top level; there is no `security` list. Each route's request is added to the page in the cut that moves its family. |
| D117 | "Transfer out" takes the amount as a number above 0, with the label "Amount (<Account currency>)", as "Transfer in". The form refuses 0 or less at the input with "Amount must be greater than 0." before it sends. The sentence "Amount sign is not valid for this transaction type." goes. The ledger pages still show a transfer out as a negative amount. |
| D118 | A 400 at `errors.Price`, `errors.Fee` or `errors.FxRate` is shown at its input, as D22 shows `errors["Security[0].Price"]` today. Every other key, `errors.AccountId` among them, is shown in the form's message list, as today. |

Changed with them: D10–D12 and D14 (what each form sends), D22 (the POST carries `price`), D112 (a hand `Interest` is `POST /transactions/interest`), the list of calls and the row of the page in the route table.

The Customer Portal and the Back Office: none.

### 9.1 Seeds and hosting

- The rich seed: R25. `TestSeed` and the demo tenant seed build Transactions through the factories and do not change.
- No new configuration, secret, container, job or queue.

---

## 10. Tests

**Tests move with their type.** A test of a rule that does not change is pointed at the new route: its path and its body change, its assertion does not. The only assertions that change are the keys and messages of §8.2. New tests cover what is new.

| Project | Assert |
| --- | --- |
| Domain.UnitTests | None. No Domain change |
| Application.FunctionalTests (`Transactions/`), per route | No Bearer → 401 not 302; Customer → 403; the happy path through the item, equal to what `POST /transactions` gave for the same input (R7); `Location`; a body with `type`, with a field of another family and with an unknown member → 400 `Bad request` and nothing written (R3); a Custodial account → 400 `errors.AccountId` with the matrix message and no idempotency record (R5); the new keys of §8.2; replay and 409 of the key, and the same key on another route → 409 (R8); SystemAdmin with and without `tenantId` |
| Application.FunctionalTests (`Transactions/`), by family | `transfer-out` and `close-out`: a positive amount books a negative leg; a negative amount → 400 (R12, R21). `interest`: either sign without tax; 0 refused; the tax cases of `ExternalInterestTaxTests`, moved (R13). `buy` / `sell`: `price` required; the cases of `BuySellTests` and `ExternalTradeTests`, moved (R14, R15). `stock-out` with `cost` → 400 (R17). `opening-holdings`: a leg with `price` → 400 (R20) |
| Application.FunctionalTests (`Transactions/`), isolation | A two-tenant fixture over all 13 routes: another tenant's Account → 404; another tenant's Instrument → 404 on the routes that name one; an Adviser's unassigned Customer → 404 |
| Application.FunctionalTests, `POST /transactions` | Each moved type → 400 `errors.Type` on an External and on a Custodial account (R22). After the last cut: 405 (R24), and the tests of a 400 for `InternalTransfer`, `FxConversion`, `Adjustment`, `Dividend` and `Fee` there are removed |
| Application.FunctionalTests, moved | The classes of the shared route under `Transactions/` (`CreateTransactionTests`, `TransactionRulesTests`, `BuySellTests`, `SplitTests`, `OpeningHoldingsTests`, `OpeningHoldingsProjectionTests`, `CashAmountDecimalPlacesTests`, `BookedAtOffsetTests`, `FutureBookedAtTests`, `CloseAccountCashTests`), the backdated, closed-period and custody tests, and every helper that posts a hand entry (`CustodialHttp.PostAsync`, `Cash`, `Trade`; `FeeHttp`; the `Post…Async` helpers of single files). `Custody/CustodialManualEntryTests` asserts the matrix on the new routes at `errors.AccountId` |
| Application.FunctionalTests (`RichSeed/`, `ShowcaseSeed/`) | No change in what they assert (R25). `ShowcaseSeed/` runs in the full run of each cut |
| Infrastructure.IntegrationTests | None. No schema change |
| Adviser Portal (`CreateTransactionPage.test.tsx`) | D116: the URL and the body of each type; D117; D118 |

The partition of a cut is `Transactions`, with `Custody` and every feature whose tests post a hand entry of the family (a search for the changed helpers under `tests/` finds them). Each cut ends with every test project in full.

---

## 11. Locked in this spec

No new ADR. ADR 0015 applies to the new routes, and gets a dated amendment for the routes that take the header. ADR 0020 and custody-modes §1 apply as written: on an External account the caller decides the numbers.

| Item | Lock |
| --- | --- |
| Routes | 13, one per type, named by the kebab-case of the type (R2). `POST /transactions` removed (R24) |
| Body | No `type`; flat for one Instrument; a list only on `opening-holdings`; a member the body does not have → 400 (R3) |
| Sign | `amount` above 0 on `transfer-in`, `transfer-out`, `opening` and `close-out`; signed on `interest` (R11–R13, R19, R21) |
| Custody mode | External only; Custodial → 400 `errors.AccountId` with the matrix message (R5) |
| Ledger | No rule changes (R7) |
| Transition | None. One create route per type on `master` (R22) |
| Scripts, permissions, types, source kinds, jobs, problem codes, events | None added |

### Points confirmed

Confirmed on 2026-12-06, each as the roadmap recommended.

1. **Flat bodies** (R3, R14, R16–R18; roadmap Q7). `instrumentId`, `quantity`, `price` and `cost` at the top level; the price error key is `errors.Price`. Only `opening-holdings` keeps a list. Alternative: keep `security: [ one leg ]`.
2. **A positive `amount` on `transfer-out` and `close-out`** (R12, R21; roadmap Q8). The route gives the direction and the server books cash out. Alternative: keep the negative amount of posting R8 and R20.
3. **The Custodial refusal at `errors.AccountId`** (R5; roadmap P5), as `POST /transactions/dividend`. With no `type` in the body there is no `errors.Type` to answer under.
4. **A member the body does not have is refused** by the JSON reader (R3; roadmap Q10). Alternative: declare each foreign field on the command and refuse it by name, as `transfer` and `dividend` do.
5. **One Feature Spec, built in seven cuts** (this file; roadmap Q11). The field rules of a type stay in the spec that owns the type. Alternative: a spec per family.

### Points confirmed at acceptance

Confirmed on 2026-12-06, each as recommended. The first eight are the roadmap's other recommendations; the rest came up while writing.

1. **All 13 types move** (roadmap Q1), in the six families and the order of §12 (Q2).
2. **A route per type, a handler per family** (R2, §7; roadmap Q3). Alternative: a route per family with a field that says which.
3. **Route names are the kebab-case of the type** (R2; roadmap Q4). `transfer-in` sits beside the existing `transfer`.
4. **No time in which both routes accept a type** (R22; roadmap Q5).
5. **`POST /transactions` answers 405 at the end** (R24; roadmap Q6). Alternative: keep it, refusing every type with a 400.
6. **`close-out` keeps `amount`** as the caller's statement of the balance (R21; roadmap Q9). Alternative: no `amount`; the server writes off what is there.
7. **The portal keeps one page** (§9; roadmap Q12).
8. **`transfer`, `fx` and `dividend` stay off the common steps** in this slice (§2 Out; roadmap Q13).
9. **A wrong sign or a 0 moves from the empty key to `errors.Amount`**, with a message from the validator (R11–R13, R19, R21). It follows from point 2 of the confirmed list: the Domain's sign check can no longer be reached.
10. **A disabled Instrument answers at `errors.InstrumentId`** on a flat route (R14), where the shared route answers at `errors.Security`.
11. **`Location` on the 201** (R9), which `POST /transactions` does not send.
12. **The unreachable Custodial branches are not copied** (R10).
13. **A retry across a cut gets the refusal** (R23).
14. **`quantity` keeps its name on a share change** (R18), where it means the new total. Alternative: `newQuantity`.
15. **The message of `price`** keeps the words "on an External account" (R14), although the route is External only.

Still open, not this slice:

- `transfer`, `fx` and `dividend` on the common steps, and whether their declared-and-refused fields become R3
- A permission narrower than `transactions.create` for a family of routes
- A hand entry form per type in the Adviser Portal ([adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md))
- An import of many hand entries in one request
- The future of the `Scrip` name on an External account (external-income "Still open")

---

## 12. Suggested commits

The repository builds after each commit. Agents split each behaviour line into red then green. A line marked *(no red)* is exempt from test-first (a refactor or a move under green tests, or wiring) and is one commit. Each cut ends with the full suite and is a slice of its own: it can be merged and the work can stop after it.

**Cut 1. Cash in and out** (roadmap CR1)

1. *(no red)* Draw the common steps out of `CreateTransaction` into `HandEntry`; `CreateTransaction` calls it. No behaviour changes.
2. `POST /transactions/transfer-in` posts a `TransferIn` (R1, R2, R7–R9, R11): access, the item, `Location`, the key.
3. The common refusals on `transfer-in`: a member the body does not have (R3); a Custodial account (R5); `bookedAt` (R6); `amount` not above 0 at `errors.Amount`.
4. `POST /transactions/transfer-out` with a positive amount (R12).
5. Isolation: another tenant's Account → 404 on both routes.
6. *(no red)* Move the tests and the helpers of `TransferIn` and `TransferOut` to the two routes.
7. `POST /transactions` refuses `TransferIn` and `TransferOut` (R22).
8. *(no red)* The rich seed's cash entries use `CreateCashEntry` (R25).
9. The portal page sends the two cash types to their routes, with a positive amount for Transfer out (D116, D117).

**Cut 2. Trades** (CR3)

10. `POST /transactions/buy` and `/sell` post a trade from flat fields (R14, R15).
11. The refusals of a trade at their new keys: `errors.Price`, `errors.Quantity`, `errors.InstrumentId`; R3 and R5 on both routes; isolation with the Instrument.
12. *(no red)* Move the tests and the helpers of `Buy` and `Sell`; the rich seed's trades.
13. `POST /transactions` refuses `Buy` and `Sell`.
14. The portal page sends Buy and Sell to their routes and shows `errors.Price` at its input (D116, D118).

**Cut 3. Securities in or out** (CR4)

15. `POST /transactions/stock-in` and `/stock-out` (R16, R17), with R3 (`cost` on `stock-out`), R5 and isolation.
16. *(no red)* Move the tests; the rich seed's `StockIn`.
17. `POST /transactions` refuses `StockIn` and `StockOut`.
18. The portal page sends the two types to their routes.

**Cut 4. Share changes** (CR5)

19. `POST /transactions/split`, `/bonus` and `/scrip` (R18), with R3, R5 and isolation.
20. *(no red)* Move the tests; the rich seed's `Split` and `Bonus`.
21. `POST /transactions` refuses the three types.
22. The portal page sends the three types to their routes.

**Cut 5. Interest** (CR2)

23. `POST /transactions/interest`, with and without `taxes` (R13), with R3, R5 and isolation.
24. *(no red)* Move the tests.
25. `POST /transactions` refuses `Interest`; `taxes` leaves its body.
26. The portal page sends Interest to its route.

**Cut 6. Opening and close-out** (CR6)

27. `POST /transactions/opening` (R19).
28. `POST /transactions/close-out` with a positive amount (R21).
29. `POST /transactions/opening-holdings` (R20), with a leg member it does not have refused.
30. R5 and isolation on the three routes.
31. *(no red)* Move the tests; the rich seed's opening holdings.
32. `POST /transactions` refuses the three types. It now accepts none.

**Cut 7. The end of `POST /transactions`** (CR7)

33. `POST /transactions` → 405 (R24); `CreateTransaction` and the tests of its refusals are deleted.
34. *(no red)* Docs: this spec to "landed"; a search of `docs/` for `POST /transactions` followed by a backtick finds only history rows.

---

## 13. Changes to other docs

Made in place when this spec was accepted (2026-12-06). Each doc names the route of each type as the target; until the cut that moves a type lands, `POST /transactions` still takes it (R22).

| Doc | Change |
| --- | --- |
| [posting.md](posting.md) | R5: the body's `accountId` on each route of this spec. R8, R20: `amount` above 0 on `transfer-out` and `close-out`; the leg is still signed. R16: removed; the routes are here. R17, R19: on `close-out` and `opening`. R21: the routes that take the key. §5 type table: the route of each type. §8: the catalog rows and the create body |
| [custody-modes.md](custody-modes.md) | R6: the refusal is `errors.AccountId` on the route of the type. §4.2.1: the key and the route of each row. "What follows from the matrix": a person writes on a Custodial account only through `transfer`, `fx`, reverse and an adjustment request |
| [buy-sell.md](buy-sell.md) | The summary, R3, R8: the four routes; the flat body and its keys |
| [external-caller-numbers.md](external-caller-numbers.md) | R3: the order is R4 here. R5–R7: `price`, `fee`, `fxRate` on `buy` and `sell`; `price` required by the validator, at `errors.Price`. R13: a Custodial account is refused at `errors.AccountId` before any number is read. R14, R22: the routes |
| [cross-currency-trades.md](cross-currency-trades.md) (`draft`) | R2: the routes it names |
| [split.md](split.md) | R3, R8: the three routes and the body |
| [holdings.md](holdings.md) | The summary, R3, R8: `opening-holdings` |
| [external-income.md](external-income.md) | R9: `taxes` is a field of `interest` and `dividend`. R10: removed with the shared route. R22, R24 and every line that names `POST /transactions` for `Interest`: `POST /transactions/interest`. "Still open": answered here |
| [trade-fees.md](trade-fees.md) | The line that says the routes and bodies stay |
| [backdated-entries.md](backdated-entries.md), [period-close.md](period-close.md), [transaction-source.md](transaction-source.md) | R2; R14; R4: "the four create routes" becomes the create routes under `/transactions` |
| [deposit-matching.md](deposit-matching.md) R35, [withdrawals.md](withdrawals.md) R45, [orders.md](orders.md) R48, [in-kind-transfers.md](in-kind-transfers.md) R48, [migration-batches.md](migration-batches.md) R26, [account-closure.md](account-closure.md) R23, [interest-run.md](interest-run.md), [corporate-actions.md](corporate-actions.md), [dividends.md](dividends.md) | The hand entry of the type on a Custodial account is refused at `errors.AccountId` on its route; their API and error tables |
| [internal-transfers.md](internal-transfers.md) R2, [fx-conversions.md](fx-conversions.md) R2, [adjustments.md](adjustments.md) R19, [adjustment-review.md](adjustment-review.md) R14, [advisory-fee-collection.md](advisory-fee-collection.md) R14 | "Refused on `POST /transactions`" is removed with the route (R24); the id stays |
| [ledger-write-guards](../fixes/ledger-write-guards.md), [utc-instants](../fixes/utc-instants.md) | Decisions 4 to 6 and the test lists: the routes they cover |
| [rich-demo-seed.md](rich-demo-seed.md) | The commands of its External accounts, where it names them |
| [api-design.md](../api-design.md) | §7.7: the catalog; the paragraph on type-specific create routes (every type has its own; none is shared); "By custody mode"; the change log |
| [adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md) | D116–D118; D10–D12, D14, D22 and D112 point to them; the calls and the route table |
| [adr/0015-idempotency-keys.md](../adr/0015-idempotency-keys.md) | A dated amendment: the routes that take the header |
| [features/README.md](README.md), [future-plans.md](../future-plans.md) §4, [transaction-create-routes-roadmap.md](../roadmaps/transaction-create-routes-roadmap.md) §9 | Status |
| [domain-model.md](../domain-model.md), [database-design.md](../database-design.md), [glossary.md](../glossary.md) | None. No Domain change, no table, no new term |

---

## 14. Where it lives

The slice landed in the seven cuts of §12, in their order, each ending with every test project in full. A route and its refusals were written as one behaviour, one failing-tests commit and then its code, where §12 lists them as two lines (steps 10 and 11, 15, 19, 23, 27 to 30): the command of the family holds both, and the refusals would have passed with no red of their own. The isolation tests of cut 1 passed on their first run, through `HandEntry`, and are a commit of their own.

| Part | Code | Tests |
| --- | --- | --- |
| The steps every route shares (R4–R8, R10) | `src/Application/Transactions/HandEntry.cs` (`HandEntry`, `HandEntryScope`, `HandEntryRequest`) | Every route fixture below |
| The members of every body, the route and the request shape (R2, R3, R8) | `src/Application/Transactions/HandEntryCommand.cs` (`HandEntryCommand`, `HandEntryRoute`, `HandEntryRules`) | `CashEntryRouteTests` (R3, R6, R8) |
| Cash in and out, opening and close-out (R11, R12, R19, R21) | `Commands/CreateCashEntry/CreateCashEntry.cs` | `CashEntryRouteTests`, `OpeningRouteTests` |
| Interest (R13) | `Commands/CreateInterest/CreateInterest.cs` | `InterestRouteTests`, `ExternalInterestTaxTests` |
| Trades (R14, R15) | `Commands/CreateTrade/CreateTrade.cs` | `TradeRouteTests`, `ExternalTradeTests`, `BuySellTests` |
| Securities in or out (R16, R17) | `Commands/CreateStockMovement/CreateStockMovement.cs` (two commands, one handler) | `StockMovementRouteTests` |
| Share changes (R18) | `Commands/CreateShareChange/CreateShareChange.cs` | `ShareChangeRouteTests`, `SplitTests`, `BackdatedSplitTests` |
| Opening holdings (R20) | `Commands/CreateOpeningHoldings/CreateOpeningHoldings.cs` | `OpeningRouteTests`, `OpeningHoldingsTests` |
| The routes and `Location` (R2, R9) | `src/Web/Endpoints/Transactions.cs` (`SendHandEntryAsync`) | Each route fixture |
| Isolation (R1) | The Account in scope in `HandEntry`; the Instrument in `HandEntryScope.ActiveInstrumentAsync` | `HandEntryIsolationTests` (all 13 routes) |
| The end of the shared route (R22–R24) | `CreateTransaction` deleted; the route unmapped | `SharedRouteTests` (405) |
| The rich seed (R25) | `src/Infrastructure/Data/RichSeeding/RichSeedExternalStep.cs` (`Routed`) | `RichSeed/`, `ShowcaseSeed/` |
| The Adviser Portal (D116–D118) | `src/AdviserPortal/src/features/transactions/CreateTransactionPage.tsx`, `transactionsApi.ts` (`createHandEntry`) | `CreateTransactionPage.test.tsx`, `AccountDetailPage.test.tsx`, `BookedAtBound.test.tsx` |
| The test helpers | `tests/Application.FunctionalTests/Transactions/HandEntryHttp.cs`: a `HandEntryBody` carries its route; `CustodialHttp`, `ValuationHttp`, `TaxYearHttp` and `LedgerCheckHttp` build through it | — |

---

## 15. Found while building

1. **A member the JSON reader ignores is still a member.** The first cut kept the type, the key, the method and the path on the command as `[JsonIgnore]` properties, and a body that sent `type`, `idempotencyKey` or `requestPath` was accepted. `HandEntryCommand` keeps them in a field the endpoint sets through `SetRoute`, so no public property but the body's own remains (R3).
2. **A missing price is read before the Account.** `price` is required by the validator (R14), step 3 of R4, so a buy without a price on another tenant's Account answers 400 `errors.Price`, not 404; with a price it is 404 (R1). The same holds on a Custodial account: a request reaches `errors.AccountId` only with a price. The tests that sent no price to reach the custody refusal now send one.
3. **A close-out of 0 is refused by its shape.** On a Custodial account a close-out of 0 answers 400 `errors.Amount`, before the custody refusal at `errors.AccountId` (R4, R21).
4. **Interest of 0 with a tax.** The route's validator first answered only "Amount cannot be 0."; it now also gives the sentence that a gross is needed, as the shared route did (R13).
5. **The rich seed enters a `Split` or a `Bonus`.** R25 named only six types; it names the share changes too since 2026-12-06, and they moved in cut 4.
6. **A `source` in the body is refused.** Transaction-source R8 said a `source` member is ignored; on a create route it is refused with 400, as any member the body does not have (R3). R8 says so.
7. **The order of a cut.** The commit that refused `TransferIn` and `TransferOut` on the shared route came before the one that moved the rich seed (steps 7 and 8), and the RichSeed tests failed for one commit. In the later cuts the seed moved with the tests, before the refusal.
8. **A `POST` to `/transactions` is 405 with or without a Bearer.** The method is not allowed on the path, so no policy runs (R24).
9. **The amount input of every cash type is labelled with the Account currency** in the Adviser Portal, and 0 or less on a transfer is refused at the input with `aria-describedby` (D117).

---

## 16. History

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-25 | [fund-units.md](fund-units.md) | R14: every create route that takes an `instrumentId` refuses the unit Instrument of a managed fund. Accepted, landed 2026-12-26 |
