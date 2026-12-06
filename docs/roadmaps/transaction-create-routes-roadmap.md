---
title: Transaction create routes roadmap
status: note
language: en
created: 2026-12-06
updated: 2026-12-06
related:
  - ../future-plans.md
  - ../api-design.md
  - ../features/transaction-create-routes.md
  - ../features/posting.md
  - ../features/custody-modes.md
  - ../features/buy-sell.md
  - ../features/holdings.md
  - ../features/split.md
  - ../features/external-caller-numbers.md
  - ../features/external-income.md
  - ../features/internal-transfers.md
  - ../features/fx-conversions.md
  - ../features/adjustments.md
  - ../features/adjustment-review.md
  - ../features/advisory-fee-collection.md
  - ../features/backdated-entries.md
  - ../features/period-close.md
  - ../features/account-closure.md
  - ../features/rich-demo-seed.md
  - ../features/bff-adviser-portal.md
  - ../adviser-portal/adviser-portal-dashboard.md
  - ../adr/0015-idempotency-keys.md
---

# Transaction create routes roadmap

This document plans item 4 of [future-plans.md](../future-plans.md): move the 13 types that `POST /transactions` still accepts to their own `POST /transactions/{action}` routes, so that each create body is small and has no field rule that depends on a type.

The rule for new types was decided on 2026-11-10 ([api-design.md](../api-design.md) §7.7) and has held since. The move of the existing types was left for later, with four questions. This document answers them, splits the work into items and estimates its size.

How to use this document:

- It is a `note`, not a build contract. Do not create routes or handlers from this file. The work starts from an accepted Feature Spec (Q11).
- Names in this file are working names: the routes of §3, the item codes of §5 and "hand entry pipeline". They become contract only when a spec adopts them.
- Every answer in §7 was **confirmed** on 2026-12-06, as recommended: P5, Q7, Q8, Q10 and Q11 first, the rest when the spec was accepted.
- The Feature Spec is [features/transaction-create-routes.md](../features/transaction-create-routes.md) (`accepted`, 2026-12-06), landed 2026-12-06 in the seven items of §5. Where it and this file differ, the spec is the later word.
- The counts in §2 and §8 were read from the code on 2026-12-06. They size the work and are not rules.
- When an item gets a spec, or lands, update its row in §9.

---

## 1. Assessment

### 1.1 What the shared route costs today

`POST /transactions` takes one body for 13 types. The rules of the ledger are sound; the cost is in the shape of the request.

| Cost | Where it shows |
| --- | --- |
| One body holds every field of every type | The command has 14 body fields and 5 fields on a security leg. A `TransferIn` uses 6 of them. Three fields are read by no type: `currency` is only compared with the Account currency, and `cash` and `ratio` are refused on some types and ignored on the rest |
| The field rules depend on `type` | The validator has nine blocks that apply to some types only. For most fields the rule is "refused unless the type is …" |
| A type with one Instrument sends a list | `Buy`, `Sell`, `StockIn`, `StockOut`, `Split`, `Bonus` and `Scrip` send `security` with exactly one leg. The error key of the price is `errors["Security[0].Price"]` |
| The sign is the caller's job | `TransferOut` and `CloseOut` send a negative `amount`. In the Adviser Portal a person types a minus sign to move cash out |
| One handler for five families | `CreateTransaction.cs` is 942 lines with one branch per family, and the checks that follow the write branch on the type again |
| The route says nothing | The OpenAPI document shows one body with every field optional |

What the move does **not** give: no new behaviour for a person, no new figure, no change to what the ledger stores. It is a change of contract and of code structure.

### 1.2 Is the project ready

**Yes.** Nothing has to be built first.

| Need | State |
| --- | --- |
| A pattern for an own route | Three exist: `POST /transactions/transfer`, `/fx` and `/dividend`. Each has its own command, validator and handler, takes `Idempotency-Key` and answers `201 { id }` with a `Location` header |
| The BFF lets the new routes through | Both BFFs allow by prefix (`/transactions`), so a new route under it needs no change |
| No outside caller | The only callers are the Adviser Portal (one page), the functional tests and the rich seed. The Customer Portal and the Back Office write no Transaction. The simulator and the smoke tests do not call the route. There is no public API client |
| The Domain is already split | Each family has its own factory on `Transaction` (`Post`, `PostEnteredInterest`, `PostOpeningHoldings`, `PostBuy`, `PostSell`, `PostStockIn`, `PostStockOut`, `PostSplit`). No Domain change is needed |
| The schema | No change. No script |

One thing makes the move simpler than it looked on 2026-11-10: since custody modes, `POST /transactions` refuses every type on a Custodial account. Every route of this plan is a route for **hand entries on External accounts** only, as `POST /transactions/dividend` already is.

### 1.3 One change or several

**Several.** The types fall into six families that share a body and a factory. Each family can move on its own, and the shared route can only go when the last has moved. That gives seven items (§5). They are small and alike, so one Feature Spec holds them all (Q11).

---

## 2. Where we start (2026-12-06)

| Fact | Value |
| --- | --- |
| Types on `POST /transactions` | 13: `TransferIn`, `TransferOut`, `Interest`, `CloseOut`, `Opening`, `OpeningHoldings`, `Buy`, `Sell`, `StockIn`, `StockOut`, `Split`, `Bonus`, `Scrip` |
| Types refused there (400 `errors.Type`) | `InternalTransfer`, `FxConversion`, `Adjustment`, `Dividend`, `Reversal`, `Fee` and an unknown name |
| On a Custodial account | Every type is refused by the manual entry matrix (custody-modes R5, R6), under `errors.Type` |
| Production code | `src/Application/Transactions/Commands/CreateTransaction/CreateTransaction.cs` (942 lines: the command, the validator, the handler); one endpoint in `src/Web/Endpoints/Transactions.cs` |
| Plumbing repeated per route | Each of the four create handlers has its own copy of the idempotency lookup and replay, the tenant lookup, the account load in the Adviser's scope and the unique-constraint retry |
| The rich seed | `RichSeedExternalStep.cs` sends `CreateTransactionCommand` for `TransferIn`, `TransferOut`, `OpeningHoldings`, `StockIn`, `Buy` and `Sell` |
| Adviser Portal | One page, `/accounts/:id/transactions/new` (`CreateTransactionPage.tsx`, 804 lines; its test, 1,182 lines, 36 tests). It offers 11 types in five groups: Trade, Securities in or out, Corporate action, Income, Cash. `Dividend` already goes to its own route from the same page. `Opening`, `OpeningHoldings` and `CloseOut` are not offered |
| Functional tests that post to the shared route | 40 call sites in 23 files that name `"/transactions"`, and the helper `CustodialHttp.PostAsync`, whose default path is the shared route: 92 calls in 23 files, about 73 of them on the default path. Together 44 test files |
| Functional tests of the route's own rules | 10 classes under `tests/Application.FunctionalTests/Transactions/` with about 80 tests (`CreateTransactionTests`, `TransactionRulesTests`, `BuySellTests`, `SplitTests`, `OpeningHoldingsTests` and others) |
| Docs that cite the shared route | 28 files, about 100 lines. Most are in posting, external-income, external-caller-numbers, custody-modes, buy-sell and api-design |

---

## 3. Target

Every type a person can enter has exactly one create route. The route is the type. `POST /transactions` no longer exists.

Working routes and bodies. Every body also takes `bookedAt` (required), `memo` and `reference`, and `tenantId` for a SystemAdmin, as today.

| Family | Type | Route | Body, beside the common fields | Item |
| --- | --- | --- | --- | --- |
| Cash in and out | `TransferIn` | `POST /transactions/transfer-in` | `accountId`, `amount` | CR1 |
| | `TransferOut` | `POST /transactions/transfer-out` | `accountId`, `amount` | CR1 |
| Interest | `Interest` | `POST /transactions/interest` | `accountId`, `amount`, `taxes` (optional) | CR2 |
| Trades | `Buy` | `POST /transactions/buy` | `accountId`, `instrumentId`, `quantity`, `price`, `fee` (optional), `fxRate` (across currencies) | CR3 |
| | `Sell` | `POST /transactions/sell` | The same | CR3 |
| Securities in or out | `StockIn` | `POST /transactions/stock-in` | `accountId`, `instrumentId`, `quantity`, `cost` | CR4 |
| | `StockOut` | `POST /transactions/stock-out` | `accountId`, `instrumentId`, `quantity` | CR4 |
| Share changes | `Split` | `POST /transactions/split` | `accountId`, `instrumentId`, `quantity` (the new total) | CR5 |
| | `Bonus` | `POST /transactions/bonus` | The same | CR5 |
| | `Scrip` | `POST /transactions/scrip` | The same | CR5 |
| Opening and close-out | `Opening` | `POST /transactions/opening` | `accountId`, `amount` | CR6 |
| | `OpeningHoldings` | `POST /transactions/opening-holdings` | `accountId`, `security[]` of `instrumentId`, `quantity`, `cost` | CR6 |
| | `CloseOut` | `POST /transactions/close-out` | `accountId`, `amount` | CR6 |

Unchanged: `POST /transactions/transfer`, `/fx`, `/fx/quote` and `/dividend`; `GET /transactions`, `GET /transactions/{id}` and `POST /transactions/{id}/reverse`; the Transaction item; the permission `transactions.create`; the role grants.

After CR7 the catalog has 16 create routes under `/transactions` and no shared one.

---

## 4. Principles

Working principles. The spec writes them as rules.

| # | Principle |
| --- | --- |
| P1 | **A move changes the route and the body, not the ledger.** The same factory, the same checks in the same order, the same messages. A Transaction posted through a new route is equal, row for row, to the one the shared route posted for the same input |
| P2 | **One create route per type, on `master`, at all times.** The change that opens a route closes its types on `POST /transactions` (400 `errors.Type`, as `Dividend` today). There is no time in which both accept a type (Q5) |
| P3 | **The route is the type.** No `type` in the body. A body holds only the fields its type takes. A member the body does not have is refused (Q10) |
| P4 | **Flat bodies.** A type with one Instrument names it at the top level: `instrumentId`, `quantity`, `price`, `cost`. Only `OpeningHoldings` keeps a list. Error keys follow the body: `errors.Price`, not `errors["Security[0].Price"]` |
| P5 | **External accounts only.** A moved route on a Custodial account → 400 `errors.AccountId` with the message the matrix has for the type (custody-modes §4.2.1), as `POST /transactions/dividend` does. The matrix itself does not change |
| P6 | **Positive amounts where the route gives the direction** (Q8). `amount` on `transfer-out` and `close-out` is above 0 and the server books it as cash out. `interest` keeps a signed `amount`, because a hand `Interest` may be either sign (posting R20) |
| P7 | **One route per type, one handler per family.** `buy` and `sell` are two routes on one command; the endpoint sets the type. A family is the unit of code, of tests and of an item |
| P8 | **One hand entry pipeline.** The steps every create route shares are written once and called in one fixed order: idempotency lookup, tenant, account load and lock, Closed, closing and Disabled checks, the matrix, `bookedAt`, the closed period, the write, the ledger replay of each holding, the entry check, the cash checks, the idempotency record. Today each handler has its own copy, and the order is a rule of several specs |
| P9 | **Tests move with their type.** A test of a rule that does not change is pointed at the new route, not written again. New tests cover only what is new: the route and its policy, the body without `type`, the refused member, the Custodial refusal key, the new error keys, the sign, and the refusal on the shared route |
| P10 | **Read, reverse and the item do not change.** A reader cannot tell which route posted a Transaction. `source` stays `Manual` |

---

## 5. Items

Each item is one family. Each lands as its own cut of the one spec (Q11): the routes, the tests moved, the rich seed and the portal page where they use the family, and the type closed on the shared route.

### CR1. Cash in and out

- **What:** `POST /transactions/transfer-in` and `POST /transactions/transfer-out`.
- **Why first:** the smallest body, and it sets everything the later items copy: the hand entry pipeline (P8), the refused member (Q10), the Custodial refusal key (P5), the sign (P6), how the portal page picks a route, and how the test helpers pick one.
- **Changes:** the pipeline, drawn out of `CreateTransaction` as a refactor under the existing tests, before any route is added; one command for the two routes; `amount > 0` on both; `currency` leaves the body; the helpers `CustodialHttp.PostAsync` and `Cash(...)` and the per-file `PostCashAsync` helpers post to the route of the type; the rich seed's two cash entries; the portal page sends a positive amount for Transfer out and drops its sign check; `POST /transactions` refuses the two types.
- **Depends on:** nothing.
- **Also decide:** the exact answer to a refused member (which status and key the binder gives, Q10); whether the pipeline is a class the handlers call or a base they extend; whether `transfer`, `fx` and `dividend` move onto the pipeline now, later or never (Q12).
- **Amends:** posting (R5, R8, R16, R20, R21, §5, §8), custody-modes (R6, §4.2.1), backdated-entries (R2), period-close (R14), deposit-matching and withdrawals (the refusal they cite), api-design §7.7, the page contract in adviser-portal-dashboard.

### CR2. Interest

- **What:** `POST /transactions/interest`, with the optional `taxes` of external-income R22.
- **Changes:** one command; `taxes` is no longer a field that twelve other types must refuse; the portal page's interest branch; `ExternalInterestTaxTests` and the interest cases of `TransactionRulesTests` move.
- **Depends on:** CR1 (the pipeline).
- **Amends:** posting (R16, R20, §5), external-income (R9, R22, R24 and the 14 lines that cite the shared route), interest-run (the refusal it cites), custody-modes §4.2.1.

### CR3. Trades

- **What:** `POST /transactions/buy` and `POST /transactions/sell`.
- **Why it is the largest:** it carries the caller's numbers (external-caller-numbers R5–R10), the holding at the entry's place (backdated-entries R12–R17), the portfolio trade lock (portfolios R18) and the ledger replay after the write. It is also the family the tests use most to build a holding.
- **Changes:** one command for the two routes with `instrumentId`, `quantity`, `price`, `fee`, `fxRate` at the top level; `price` required by the validator, since the route is External only; error keys `errors.Price`, `errors.Fee`, `errors.FxRate`; `BuySellTests`, `ExternalTradeTests`, `BackdatedSecurityEntryTests` and the helpers `CustodialHttp.Trade(...)` and `FeeHttp.TradeAsync` move; the rich seed's trades; the portal page's Buy and Sell branch and the key of its price error.
- **Depends on:** CR1.
- **Also decide:** whether the dead branch for a Custodial `Buy` / `Sell` in the handler (`HeldAsync` reads the `Holdings` row "of now" when the Account is not External) is dropped here; the matrix has refused that case since orders R48.
- **Amends:** buy-sell, external-caller-numbers (R3, R5–R7, R13), cross-currency-trades, trade-fees (R14), orders (R48), portfolios (R18), posting §5, custody-modes §4.2.1.

### CR4. Securities in or out

- **What:** `POST /transactions/stock-in` and `POST /transactions/stock-out`.
- **Changes:** one command for the two routes; `cost` is a field of `stock-in` only, so the rule "cost is required on one and refused on the other" goes; tests and the rich seed's `StockIn`; the portal page's branch.
- **Depends on:** CR1. It shares the holding steps with CR3, so it is cheaper after CR3.
- **Amends:** buy-sell (the stock movement rules), in-kind-transfers (R48, the refusal it cites), posting §5, custody-modes §4.2.1.

### CR5. Share changes

- **What:** `POST /transactions/split`, `/bonus` and `/scrip`.
- **Changes:** one command for the three routes with `instrumentId` and `quantity`, the new total; `SplitTests` and `BackdatedSplitTests` move; the portal page's branch.
- **Depends on:** CR1.
- **Also decide:** whether the field is named `quantity` or says what it is (`newQuantity`). Recommended: keep `quantity`; a rename is a second change in the same body for no rule.
- **Amends:** split, corporate-actions (the refusal it cites), posting §5, custody-modes §4.2.1.

### CR6. Opening and close-out

- **What:** `POST /transactions/opening`, `/opening-holdings` and `/close-out`. The three types the Adviser Portal does not offer: the API, the tests and the rich seed are their only callers.
- **Changes:** the two cash routes on the command of CR1 (the draft spec, §7) and a command for `opening-holdings`, which keeps its `security[]` list; `amount > 0` on `close-out` (Q9); `OpeningHoldingsTests`, `OpeningHoldingsProjectionTests`, `CloseAccountCashTests` and the `PostOpeningAsync` helpers of six test files move; the rich seed's opening holdings.
- **Depends on:** CR1.
- **Amends:** posting (R16, R17, R19, R20, §5), holdings, account-closure (R23), migration-batches (the refusal it cites), ledger-write-guards (Decision 5), custody-modes §4.2.1.

### CR7. The end of the shared route

- **What:** `POST /transactions` is unmapped. `CreateTransactionCommand`, its validator and its handler are deleted.
- **Changes:** a `POST` to `/transactions` → 405, the framework's answer for a path that has only a `GET`; the tests that assert a 400 `errors.Type` on the shared route (for `InternalTransfer`, `FxConversion`, `Adjustment`, `Dividend`, `Fee` and an unknown type) are replaced by one test of the 405; the rules that say "refused on `POST /transactions`" keep their id and are marked removed; `Web.http` and the endpoint summaries.
- **Depends on:** CR1 to CR6.
- **Amends:** posting (R16, R21, §8), api-design §7.7 (the catalog, the paragraph on type-specific routes, "By custody mode"), adjustments (R19), internal-transfers, fx-conversions, external-income (R10), advisory-fee-collection (R14), custody-modes ("What follows from the matrix"), ADR 0015 by a dated amendment, future-plans §4 (done).

---

## 6. What this plan leaves out

| Item | Why |
| --- | --- |
| A change to any rule of the ledger, the entry check, the reverse check or period close | P1. A rule found wrong on the way is reported and gets its own fix |
| The manual entry matrix | It keeps every cell. Only the key of a refusal moves (P5) |
| New names for `transfer`, `fx` and `dividend` | They are accepted and in use. A rename is a breaking change for no rule |
| A create route for `Adjustment` or `Fee` | An `Adjustment` is posted by an approved adjustment request; a `Fee` by the advisory fee run |
| A permission per route | Every create route keeps `transactions.create`. A narrower grant is a product decision of its own |
| One portal page per type | The page keeps its type picker and its five groups. Only the request it sends changes. A redesign of the page belongs to the Adviser Portal interface roadmap |
| A hand entry on a Custodial account | The flows own those writes (custodial roadmap) |
| An import of many entries in one request | Not asked for. The migration batch is the platform's bulk entry |
| A rewrite of old idempotency records | A record keeps the path it was made on. A key is never replayed across routes: the hash holds the path (ADR 0015) |
| A version prefix or a deprecation header on the API | There is no outside caller to warn (§1.2) |

---

## 7. Questions and recommendations

Confirmed on 2026-12-06, as recommended: Q7 (flat bodies), Q8 (a positive `amount` on `transfer-out`, and on `close-out` in Q9), Q10 (a member the body does not have is refused), Q11 (one Feature Spec), and P5 of §4 (the Custodial refusal at `errors.AccountId`). Every other answer was confirmed the same day, as recommended, when the spec was accepted. Q1, Q2, Q5, Q6 and Q12 answer the four questions of [future-plans.md](../future-plans.md) §4.

| # | Question | Recommendation | Alternative |
| --- | --- | --- | --- |
| Q1 | Which types move? | All 13. A shared route with a few types left is the worst of both shapes | Only the families the portal offers (CR1–CR5), leaving `Opening`, `OpeningHoldings` and `CloseOut` on the shared route. It saves CR6 and keeps the 942-line handler alive for three types |
| Q2 | In what groups? | The six families of §3, in the order of §9. They match the groups of the portal page and the factories of the Domain | One change for all 13. One large diff, and no early check of the pattern |
| Q3 | A route per type, or a route per family with a field that says which? | A route per type (13 routes), with one handler per family (P7). It is the rule decided on 2026-11-10, and the only shape in which no body field depends on another | A route per family (`/transactions/trade` with `side`): 6 routes. Fewer routes, and `type` comes back under another name; `stock-in` and `stock-out` would still differ in `cost` |
| Q4 | How is a route named? | The kebab-case of the `TransactionType` name: `transfer-in`, `close-out`, `opening-holdings`. One rule, no new word for the glossary. `transfer-in` beside the existing `transfer` is close, and is still the name of the type | Words of the business (`deposit`, `withdrawal`). Both already mean the Custodial flows in the glossary |
| Q5 | How long do both routes accept a moved type? | Not at all (P2). The portal, the tests and the seed change in the same change as the route. Inside the branch of an item both may accept the type between two commits; on `master` never | A period with both. It breaks "one create route per type" and needs a second change to close it, for callers that do not exist |
| Q6 | Does `POST /transactions` disappear? | Yes, in CR7: 405. The command and its tests go with it | Keep it and refuse every type with a 400 that names the new route. Kinder to an outside caller; there is none |
| Q7 | Are the bodies flat? | Yes (P4). `security[]` stays only on `opening-holdings` | Keep `security: [ one leg ]` everywhere. Fewer changes in the tests and the portal, and the main cost of §1.1 stays |
| Q8 | The sign of `amount` on `transfer-out`? | Above 0; the server books cash out (P6). It is what `transfer`, `fx`, `dividend` and a withdrawal already do, and the portal stops asking for a minus sign. The item still shows the signed leg | Keep the negative amount (posting R8, R20 as they are). No change for a caller, and the one field whose rule is the type's direction stays |
| Q9 | Does `close-out` take an `amount`? | Yes, above 0, and it must equal the cash `SUM` (posting R17). It is the caller's statement of what is written off, and it stops a write-off of a balance that changed in between | No `amount`: the server writes off whatever is there |
| Q10 | A member the body does not have, `type` among them? | Refused with a 400 by `JsonUnmappedMemberHandling.Disallow`, as period close, the corporate action commands and the interest run already do | The way of `transfer` and `dividend`: declare each foreign field on the command and refuse it by name. It gives a message per field and has to list every field of every other route |
| Q11 | One spec or one per item? | One Feature Spec, working name `features/transaction-create-routes.md`: the common rules (P1–P10), the route table and the bodies, built in seven cuts. The field rules of a type stay in the spec that owns the type, edited in place when the spec is accepted | A spec per item. Seven specs that repeat the same ten rules |
| Q12 | The portal and the BFF allow-list? | The BFF: no change (§1.2). The portal: no new page; the one page sends the request of its type, and loses the sign check and the `Security[0].Price` error mapping. Its rules are edited in the page contract of adviser-portal-dashboard, in the cut of each family | A portal spec of its own. There is no new decision about the page to put in it |
| Q13 | Do `transfer`, `fx` and `dividend` move onto the hand entry pipeline? | Not in this work. They may adopt it later as a refactor under their own tests. `transfer` and `fx` have two leg accounts, which the pipeline of a one-account entry does not need to know | In CR1, so that P8 holds for every create route at once. A larger first item with more to break |

---

## 8. Complexity estimate

**Overall: medium in volume, low in risk.** About the size of two ordinary slices, spread over seven small cuts. Most of the volume is tests and docs pointed at new routes, not new logic.

What keeps the risk low:

- No schema script, no Domain change, no new permission, no BFF change, no new page.
- No new rule. Each route runs code that exists and is covered: the functional suite has about 3,500 tests, and the ones that reach the shared route keep asserting the same outcomes on the new routes (P9).
- No outside caller and no transition period (Q5).

Where the work is:

| Item | Routes | New logic | Tests | Portal | Docs | Size |
| --- | --- | --- | --- | --- | --- | --- |
| CR1 cash in and out | 2 | The pipeline (a refactor of code that exists); the sign | The widest reach: `TransferIn` is how most test worlds fund an External account, nearly always through a shared helper. About 6 new behaviours | Cash branch, sign check removed | posting, custody-modes, api-design and 4 others | **M** |
| CR2 interest | 1 | None | 1 class and a few cases move. About 4 new behaviours | Interest branch | external-income mostly | **S** |
| CR3 trades | 2 | None; `price` becomes required in the validator | `BuySellTests` (14), `ExternalTradeTests`, the backdated security tests, 2 shared helpers. About 6 new behaviours | Buy / Sell branch, the price error key | buy-sell, external-caller-numbers and 5 others | **M–L** |
| CR4 securities in or out | 2 | None | A few classes and the seed. About 4 new behaviours | Stock branch | buy-sell, in-kind-transfers | **S** |
| CR5 share changes | 3 | None | `SplitTests` (13), `BackdatedSplitTests`. About 4 new behaviours | Corporate action branch | split | **S** |
| CR6 opening and close-out | 3 | The sign on `close-out` | `OpeningHoldingsTests` (15) and 2 more classes, 6 helpers. About 6 new behaviours | None | posting, holdings, account-closure | **M** |
| CR7 the end of the shared route | −1 | None; 942 lines deleted | The refusal tests of the shared route become one | None | api-design, posting and 6 specs with a "refused on `POST /transactions`" rule | **S** |

Sizes compare with landed work: **S** is a cut of a few red and green pairs; **M** is about half of the slice that added `POST /transactions/dividend` (external-income: 26 commits, 85 files, with new behaviour); **L** is that whole slice.

Totals, as an estimate:

- 13 routes; 6 commands in place of one; about the same amount of production code as today, in seven files where it was in one.
- About 35 new behaviours, each a red and a green commit, plus the commits that only move tests: about 80 to 100 commits.
- About 110 call sites in 44 test files change their path or body. Where a helper builds the body, the helper changes and its callers do not.
- One portal page, its test and one API slice file.
- 28 docs, about 100 lines, edited in place.

Risks, and what answers each:

| Risk | Answer |
| --- | --- |
| The order of the checks moves when the handler is split, and a request that was refused for one reason is now refused for another | P8: the pipeline is drawn out first, under the tests of the shared route, before any route is added. The specs name the order (custody-modes R6, external-caller-numbers R3, backdated-entries, period-close R15) |
| A moved test is weakened on the way | P9: a moved test changes its path and its body, never its assertion. The exceptions are the error keys of P4 and P5, which each cut lists |
| Many test files change in one cut, and a parallel fixture hides a miss | The landing commit of each cut runs the full suite, as every slice does |
| The showcase seed breaks | The rich seed's commands change in CR1, CR3, CR4 and CR6; the showcase fixture runs only in a full run, which each cut ends with |
| A doc keeps citing a route that is gone | CR7 ends with a search for `POST /transactions` followed by a backtick across `docs/`: only history rows may remain |

---

## 9. Recommended order and tracking

| Step | Item | Closes | Spec | Status |
| --- | --- | --- | --- | --- |
| 0 | Confirm the answers of §7; write the Feature Spec | The four questions of future-plans §4 | [transaction-create-routes](../features/transaction-create-routes.md) | `accepted` 2026-12-06; every point confirmed as recommended |
| 1 | CR1 cash in and out | — | [transaction-create-routes](../features/transaction-create-routes.md) | landed 2026-12-06 |
| 2 | CR3 trades | — | [transaction-create-routes](../features/transaction-create-routes.md) | landed 2026-12-06 |
| 3 | CR4 securities in or out | — | [transaction-create-routes](../features/transaction-create-routes.md) | landed 2026-12-06 |
| 4 | CR5 share changes | — | [transaction-create-routes](../features/transaction-create-routes.md) | landed 2026-12-06 |
| 5 | CR2 interest | — | [transaction-create-routes](../features/transaction-create-routes.md) | landed 2026-12-06 |
| 6 | CR6 opening and close-out | — | [transaction-create-routes](../features/transaction-create-routes.md) | landed 2026-12-06 |
| 7 | CR7 the end of the shared route | future-plans §4 | [transaction-create-routes](../features/transaction-create-routes.md) | landed 2026-12-06 |

CR1 is first because it sets the pattern, and CR7 is last. CR2 to CR6 depend only on CR1 and may land in any order. The order above takes the largest next, while the pattern is fresh, and puts CR4 behind CR3 because it shares the holding steps.

The work can stop after any step: the shared route then keeps the types that have not moved, as it has kept all 13 since 2026-11-10.

---

## 10. Existing documents each item touches

| Document | Change | Item |
| --- | --- | --- |
| [api-design.md](../api-design.md) §7.7 | The catalog rows; the paragraph on type-specific routes; "By custody mode"; the change log | each, and CR7 |
| [features/posting.md](../features/posting.md) | R5, R8, R16, R17, R19–R21; the type table of §5; §8 | each, and CR7 |
| [features/custody-modes.md](../features/custody-modes.md) | R6 and §4.2.1: the key and the route of each refusal; "What follows from the matrix" | each, and CR7 |
| [features/backdated-entries.md](../features/backdated-entries.md), [features/period-close.md](../features/period-close.md) | "The four create routes" becomes the list of the day | each |
| [features/external-income.md](../features/external-income.md) | `taxes` on its own route; R10 | CR2, CR7 |
| [features/buy-sell.md](../features/buy-sell.md), [features/external-caller-numbers.md](../features/external-caller-numbers.md), [features/cross-currency-trades.md](../features/cross-currency-trades.md), [features/trade-fees.md](../features/trade-fees.md) | The bodies and error keys of a trade and of a stock movement | CR3, CR4 |
| [features/split.md](../features/split.md) | The body of a share change | CR5 |
| [features/holdings.md](../features/holdings.md), [features/account-closure.md](../features/account-closure.md), [fixes/ledger-write-guards.md](../fixes/ledger-write-guards.md) | The bodies of the opening entries and of `CloseOut` | CR6 |
| [features/deposit-matching.md](../features/deposit-matching.md), [features/withdrawals.md](../features/withdrawals.md), [features/interest-run.md](../features/interest-run.md), [features/orders.md](../features/orders.md), [features/in-kind-transfers.md](../features/in-kind-transfers.md), [features/corporate-actions.md](../features/corporate-actions.md), [features/migration-batches.md](../features/migration-batches.md) | The refusal each cites for a hand entry on a Custodial account | with its family |
| [features/internal-transfers.md](../features/internal-transfers.md), [features/fx-conversions.md](../features/fx-conversions.md), [features/adjustments.md](../features/adjustments.md), [features/advisory-fee-collection.md](../features/advisory-fee-collection.md) | "Refused on `POST /transactions`" is removed, the rule id kept | CR7 |
| [features/rich-demo-seed.md](../features/rich-demo-seed.md) | The commands that fill its External accounts, where the spec names them | CR1, CR3, CR4, CR6 |
| [adviser-portal/adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md) | The page contract of `/accounts/:id/transactions/new`: the request of each type, the sign, the error keys | CR1–CR5 |
| [adr/0015-idempotency-keys.md](../adr/0015-idempotency-keys.md) | A dated amendment: the routes that take the header | CR7 |
| [features/README.md](../features/README.md), [README.md](../README.md), [glossary.md](../glossary.md) | The spec's row; a term only if the spec adopts one | step 0 |
| [future-plans.md](../future-plans.md) §4 | Points here | now |
