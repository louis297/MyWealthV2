---
title: Transaction source
status: accepted
language: en
owner: ""
created: 2026-11-19
last_updated: 2027-01-02
related:
  - ../roadmaps/custodial-roadmap.md
  - posting.md
  - portfolios.md
  - custody-modes.md
  - leg-accounts.md
  - ../adviser-portal/adviser-portal-dashboard.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - ../known-issues/custodial-account-gaps.md
  - deposit-matching.md
  - withdrawals.md
  - account-closure.md
  - interest-run.md
  - trade-settlement.md
  - rebalances.md
  - migration-batches.md
  - in-kind-transfers.md
  - dividends.md
  - adjustment-review.md
  - transaction-create-routes.md
  - fund-dealing.md
  - fund-charges.md
  - fund-pricing-errors.md
  - fund-tax.md
---

# Transaction source

Amendment to the ledger on `webapi`: [posting.md](posting.md), [portfolios.md](portfolios.md) and [custody-modes.md](custody-modes.md). It is step 1 of [custodial-roadmap.md](../roadmaps/custodial-roadmap.md) §13 and covers two roadmap items: **F1** (every Transaction records which process wrote it) and **F4** (on a Custodial account a person reverses only what a person entered, principle P6).

No new route, no new policy, no new `TransactionType`, no problem code. Script `0035_transaction_source.sql` adds two columns to `Transactions` and back-fills them.

**Status is `accepted` (2026-11-19), landed 2026-11-19.** The eight points of §11 were confirmed as recommended.

---

## 1. Summary

Every Transaction gets a **transaction source**: a source kind and an optional source id. This slice has three kinds:

| Kind | Written by | Source id |
| --- | --- | --- |
| `Manual` | A person, through a create route or reverse | none |
| `Seed` | The Development seeds (`TestSeed`, the Development smoke seed) | none |
| `Rebalance` | A portfolio rebalance (assign, single-account rebalance, the rebalance job) | the rebalance handle |

Later platform-side flows add their own kinds (bank feed, payment, order fill, …) in their own specs.

Three things change for callers:

1. The transaction item shows `source`.
2. Rebalance stops putting an internal `InstrumentId` into `reference`. Existing rebalance rows are cleaned by the script. This closes the internal-id leak on the wire (api-design §1: internal ints never appear).
3. On a Custodial account a hand reverse needs a **hand-reversible source** (`Manual` or `Rebalance`). A `Seed` Transaction there → 400. External accounts do not change.

The rule that distinguishes this slice: the source is set once, when the Transaction is built, by the code that builds it. A caller never sends it.

---

## 2. Scope

**In**

- Domain: `TransactionSourceKind` enum and `TransactionSource` value object (kind plus optional id). Every `Transaction` factory and `Reverse` take a source as a required parameter. `CustodyRules.AllowsHandReverse(custodyMode, sourceKind)`
- Application: the create handlers under `/transactions` and `ReverseTransaction` pass `Manual`; `AccountRebalancer` passes `Rebalance` with the handle and writes no `reference`; `ReverseTransaction` applies the reverse-by-source rule; the transaction reads map the source
- Infrastructure: EF mapping of the two columns; `TestSeed` and `DevelopmentSmokeSeeder` pass `Seed`
- Script `database/schema/0035_transaction_source.sql` (columns, back-fill, checks; forward only)
- HTTP: `source` on the transaction item (list and get). No new route, field in a body, filter or policy
- Adviser Portal: the source on the transaction detail page; Reverse hidden on Transactions whose source is not hand-reversible
- Tests listed in §10

**Out**

- Source kinds of later flows (`BankFeed`, `Payment`, `OrderFill`, `CorporateAction`, `InterestRun`, `InKindTransfer`, `Migration`, `Adjustment`). Each lands with its flow's spec and widens the check
- A source table, a rebalance run record, or an FK from the source id to anything. Source tables do not exist yet
- A `source` filter on `GET /transactions`. It comes with its first reader (for example bank reconciliation, roadmap B7)
- The source in the Customer Transactions Report and in the Customer Portal
- Any change to what a caller may enter (the manual entry matrix of custody-modes R5 is unchanged; only its reverse row changes)
- Any change to External accounts beyond the new item field
- A controlled adjustment (roadmap F3). Until it exists, a Transaction that cannot be reversed by hand cannot be corrected by hand
- Who may reverse rebalance trades once rebalance goes through orders (roadmap O3, D15)

---

## 3. Stories

1. As an Adviser I see on a transaction whether a person entered it or the platform wrote it, and for a rebalance trade, which rebalance run wrote it.
2. As a Customer or an Adviser I no longer see an internal integer in a rebalance trade's `reference`.
3. As an Adviser I reverse a Transaction I entered by hand on a Custodial account, as today.
4. As an Adviser I reverse a rebalance trade on a Custodial account, as today, when the trade lock allows it.
5. As an Adviser I cannot reverse a Transaction the platform wrote on a Custodial account (400). The Adviser Portal does not offer Reverse on it.
6. As a later flow I set my own source kind and source id on the Transactions I write, and the reverse rule keeps people from undoing them.

---

## 4. Rules

### 4.1 The source on every Transaction

| ID | Rule |
| --- | --- |
| R1 | Unchanged access rules: posting R1–R4a, R15, leg-accounts R6–R8. 401 / 403 / 404, PublicId only, `tenantId` rules, Customer read scope. |
| R2 | **Every Transaction has a source.** A source kind and an optional source id. Both are set when the Transaction is built and never change (posting R10). The kinds are in the table below. A spec that adds a kind adds the next value and widens the check in its own script. |
| R3 | **Source id.** `Manual` and `Seed` have no source id. Every other kind has one: the PublicId of the instruction, event or run that wrote the Transaction (the table below). The id has no foreign key. |
| R4 | **Hand-written Transactions are `Manual`.** The 13 create routes of [transaction-create-routes.md](transaction-create-routes.md) (`POST /transactions/transfer-in` and the others, R7 there), `POST /transactions/transfer`, `POST /transactions/fx`, `POST /transactions/dividend` ([external-income.md](external-income.md)) and `POST /transactions/{id}/reverse` write `Manual` for every caller, SystemAdmin included. The person is in the audit columns (`CreatedBy`), not in the source. An adjustment is not a hand write: it is posted by the approval of an adjustment request, with kind `AdjustmentRequest`. Adjustments posted before 2026-11-25 keep `Manual`. |
| R5 | **Rebalance.** No Transaction gets source `Rebalance` any more: a rebalance trade is the fill of a rebalance order, with source `OrderFill` and the order's PublicId (rebalances R26). The kind stays for the rows that have it — the `Buy` / `Sell` that `AccountRebalancer` posted before 2026-11-23, with the rebalance handle as source id, all trades of one run sharing it — and `TransactionSource.Rebalance(handle)` is kept for reading them. |
| R6 | **Seeded Transactions are `Seed`.** Every Transaction that `TestSeed` and `DevelopmentSmokeSeeder` build has kind `Seed`. Both run in Development and in the TestAppHost only. The demo tenant seed writes no Transaction ([demo-tenant-seed.md](demo-tenant-seed.md) R9). |
| R7 | **A Reversal has its own source.** The source of a Reversal is the process that reversed, not a copy of the original's source. A hand reverse writes `Manual` with no id, whatever the original's source. A later flow that undoes its own write passes its own source. So an undo match writes `BankFeed`, a returned payout `Payment`, and the Reversal of a broken trade `OrderFill`, each with its flow's id. The Reversal of a broken trade that a TenantAdmin had tried again also has the source `OrderFill` with the order's id, and the person as its creator ([broken-trade-retry](broken-trade-retry.md) R8). |
| R8 | **Not a request field.** No create or reverse body has a source. A `source` field in a body is treated like any other member the body does not have: refused with 400 on the create routes of [transaction-create-routes](transaction-create-routes.md) R3, ignored on a route that ignores unknown members. Factories have no default source, so every writer states one. |
| R9 | **Rebalance writes no `reference`.** A rebalance trade has `reference: null` and memo `Rebalance` (unchanged). The string `rb:{handle}:{B|S}:{InstrumentId}` is no longer stored. Rebalance idempotency (the key derived from account, handle, instrument and side, and its request hash) is unchanged; the hash input may keep that string, because it is never stored as a reference or returned. The idempotency records a rebalance wrote per trade are no longer written (rebalances R26). |

The source kinds. Each has a factory on `TransactionSource`; a factory that takes an id refuses an empty one (`DomainException`). The id has no foreign key.

| Kind | Source id | Marks | Undone by |
| --- | --- | --- | --- |
| `Manual` (0) | none | What a person wrote through a create or reverse route, a hand-entered `Dividend` on an External account included | A hand reverse |
| `Seed` (1) | none | Seed data (R6) | — |
| `Rebalance` (2) | The rebalance handle | A rebalance trade posted before 2026-11-23 (R5). Nothing writes it now | An adjustment |
| `BankFeed` (3) | The bank statement line. A deposit and the Reversal of its undo share it; a line matched again after an undo gives a second deposit with the same id | A deposit | An undo match (deposit-matching R30, R33) |
| `Payment` (4) | The withdrawal. A payout and the Reversal of a returned payout share it | A payout | The bank returning the payout ([withdrawals.md](withdrawals.md)) |
| `AccountClosure` (5) | The account closure | The remainder write-off, a `CloseOut` (account-closure R18) | — |
| `InterestRun` (6) | The interest run | An interest posting (interest-run R23, R27) | — |
| `CorporateAction` (7) | The corporate action | An entitlement posting (corporate-actions R26, R27, R32); a `Dividend` (dividends R37, R42) | — |
| `OrderFill` (8) | The **order**. Every fill of one order has the same id; the fill itself is named in the item's `execution` (orders R38) | The `Buy` or `Sell` of a fill, a rebalance order's fills included | The flow of a broken trade; its Reversal keeps `OrderFill` and the order's id (trade-settlement R29) |
| `Migration` (9) | The migration batch. Every Transaction of one batch has the same id | A migrated `Opening` or `OpeningHoldings` (migration-batches R25, R27) | An adjustment |
| `InKindTransfer` (10) | The in-kind transfer | Its `StockIn` or `StockOut` (in-kind-transfers R37, R41, R49) | A new transfer or an adjustment |
| `AdjustmentRequest` (11) | The adjustment request | An `Adjustment` posted by the approval of a request (adjustment-review R13) | A request for the opposite change |
| `AdvisoryFeeRun` (12) | The advisory fee run | A `Fee` Transaction that collects an advisory fee charge ([advisory-fee-collection.md](advisory-fee-collection.md) R10) | — (a wrong fee is given back with an adjustment, advisory-fee-collection R12) |
| `DealingInstruction` (13) | The dealing instruction | A `UnitIssue` or a `UnitCancellation` ([fund-dealing.md](fund-dealing.md) R21; accepted 2026-12-26, landed 2026-12-26) | — (item MF7 of the managed fund roadmap) |
| `DealingSettlement` (14) | The dealing settlement. The `TransferOut` and the Reversal of a returned payment share it | The `TransferIn` or the `TransferOut` of a fund account ([fund-dealing.md](fund-dealing.md) R27, R28; accepted 2026-12-26, landed 2026-12-26) | The bank returning the payment (R29 there) |
| `FundChargePayment` (15) | The fund charge payment. The `Fee` and the Reversal of a returned payment share it | The `Fee` of a fund account ([fund-charges.md](fund-charges.md) R30; accepted 2026-12-26, landed 2026-12-26) | The bank returning the payment (R29 there) |
| `PricingErrorCompensation` (16) | The compensation line of a pricing error | A `UnitIssue` with no cash leg, or a `UnitCompensation` ([fund-pricing-errors.md](fund-pricing-errors.md) R27, R28, R30; accepted 2026-12-27, landed 2026-12-27) | — |
| `PricingErrorPayment` (17) | The pricing error | The `TransferIn` of a fund account that the firm's payment posts ([fund-pricing-errors.md](fund-pricing-errors.md) R33; accepted 2026-12-27, landed 2026-12-27) | — |
| `FundTax` (18) | The unit holder tax line | A `UnitCancellation` or a `UnitIssue` with no cash leg ([fund-tax.md](fund-tax.md) R23; accepted 2026-12-28, landed 2026-12-28) | — |
| `FundTaxPayment` (19) | The fund tax payment | The `TransferOut` or the `TransferIn` of a fund account that records a payment to Inland Revenue, or a refund by it ([fund-tax.md](fund-tax.md) R29; accepted 2026-12-28, landed 2026-12-28) | — |

### 4.2 Reads

| ID | Rule |
| --- | --- |
| R10 | **Item.** The transaction item on `GET /transactions` and `GET /transactions/{id}` has `source: { "kind": "<enum name>", "id": <PublicId or null> }`. `kind` is the enum name (`Manual`, `Seed`, `Rebalance`). Every caller who can read the Transaction sees it, the Customer included. Nothing else on the item changes. `kind` may be any of the thirteen names of §4.1. |
| R11 | **No filter.** `GET /transactions` has no `source` query parameter in this slice. An unknown query parameter is ignored, as today. |

### 4.3 Reverse by source

| ID | Rule |
| --- | --- |
| R12 | **Hand-reversible sources.** Only `Manual` is hand-reversible. `Seed` is not, and no kind written by a platform flow is: each flow undoes its own write (the table in §4.1). `Rebalance` was hand-reversible until rebalances went through orders (roadmap D15, rebalances R28); such a trade is now corrected with an adjustment. `AdvisoryFeeRun` is not hand-reversible either (advisory-fee-collection R12). |
| R13 | **Custodial: only a hand-reversible source.** `POST /transactions/{id}/reverse` of a Transaction whose leg accounts are Custodial and whose source is not hand-reversible → 400, ordinary `errors` like the other reverse refusals (posting R11), with the message `This transaction was written by the platform and cannot be reversed by hand.` No Reversal and no idempotency record is written. Every leg account of a Transaction has the same custody mode (custody-modes R9), so the first leg account decides. A hand reverse of a Transaction of type `Adjustment` is refused by its type, before this rule and with its own message, also when its source is `Manual` (adjustment-review R15). A `UnitIssue` and a `UnitCancellation` are refused by their type, with a message of their own: `An issue or a cancellation of units is corrected by its fund.` ([fund-dealing.md](fund-dealing.md) R21; accepted 2026-12-26, landed 2026-12-26). A `UnitIssue` and a `UnitCompensation` for a pricing error have a message of their own: `A compensation for a pricing error is corrected by its fund.` ([fund-pricing-errors.md](fund-pricing-errors.md) R30; accepted 2026-12-27, landed 2026-12-27) A `UnitCancellation` and a `UnitIssue` for tax have theirs: `A cancellation or an issue of units for tax is corrected by its fund.` ([fund-tax.md](fund-tax.md) R23; accepted 2026-12-28, landed 2026-12-28) |
| R14 | **Order.** R13 runs in the reverse handler after the idempotency replay check, the Closed-account and Disabled-Customer checks (posting R6, R7) and the Account locks. It runs before the portfolio trade lock (portfolios R18) and before the already-reversed check, the same place as the manual entry matrix on create (custody-modes R6). A Transaction the caller cannot see is still 404. An idempotent replay still returns the original response. |
| R15 | **External: unchanged.** On an External account every source can be reversed by hand, as today. The manual entry matrix (custody-modes R5) row "Reversal" becomes: External allowed; Custodial allowed for a hand-reversible source only. |
| R16 | **Where the rule lives.** `CustodyRules.AllowsHandReverse(custodyMode, sourceKind)` in Domain holds R12, R13 and R15. Application calls it once, in `ReverseTransaction`. `Transaction.Reverse` does not call it, so a later flow can reverse its own write. |

### 4.4 Existing data

| ID | Rule |
| --- | --- |
| R17 | **Back-fill.** Script `0035` gives every existing Transaction a source: a rebalance trade (§6) → `Rebalance` with the handle parsed from its reference, and its `reference` set to null; a Transaction whose reference is one of the seed references in §6 → `Seed`; every other row, Reversals included → `Manual`. This is the second one-time data write on posted rows after `0029`; posting R10 is otherwise unchanged. |
| R18 | **No other change.** No leg, amount, date, memo or audit column changes. `RowVersion` changes on every row the script updates. |

Policies: none added.

---

## 5. Domain

| Type | Kind | Change |
| --- | --- | --- |
| `TransactionSourceKind` | Enum | The thirteen kinds of §4.1, `Manual = 0` to `AdvisoryFeeRun = 12`. |
| `TransactionSource` | Value object (new) | `Kind` and `PublicId` (`Guid?`). Built by `TransactionSource.Manual`, `TransactionSource.Seed` and `TransactionSource.Rebalance(Guid handle)`. `Manual` and `Seed` have no id; `Rebalance` needs a non-empty id (`DomainException` otherwise). |
| `Transaction` | Aggregate (existing) | New `Source` (stored as two columns). Every factory (`Post`, `PostInternalTransfer`, `PostFxConversion`, `PostFxConversionWithAmounts`, `PostOpeningHoldings`, `PostBuy`, `PostSell`, `PostStockIn`, `PostStockOut`, `PostSplit`) and `Reverse` take a `TransactionSource` as a required parameter with no default. No factory reads the custody mode for it. |
| `CustodyRules` | Static rules (existing) | `AllowsHandReverse(CustodyMode, TransactionSourceKind)`: `true` on External; on Custodial `true` for `Manual` only. |

Invariants:

- Every Transaction has a source. It is set by the factory or by `Reverse` and never changes.
- A source of kind `Manual` or `Seed` has no id. A source of every other kind has one.
- A Reversal's source is the one passed to `Reverse`, not the original's.
- On a Custodial account a person reverses only a Transaction with a hand-reversible source. Held in Application through `CustodyRules.AllowsHandReverse`, like the manual entry matrix.

```text
TransactionSource.Manual            -> (Manual, null)
TransactionSource.Seed              -> (Seed, null)
TransactionSource.Rebalance(handle) -> (Rebalance, handle); handle not empty

CustodyRules.AllowsHandReverse(custodyMode, sourceKind) -> bool
  External:  true
  Custodial: sourceKind = Manual
```

Update [domain-model.md](../domain-model.md) §8.6 when this spec is accepted.

---

## 6. Database

`CK_Transactions_SourceKind` is 0–11 today, and a `SourcePublicId` is required for kinds 2–11: the script of each later kind widened both ([database-design.md](../database-design.md) §11.4). The rest of this section is script `0035`.

Script: `database/schema/0035_transaction_source.sql`. Forward only. Do not add EF migrations.

| Table | Change | Index / FK |
| --- | --- | --- |
| `Transactions` | Add `SourceKind int NOT NULL` (temporary default 0, dropped at the end, as in `0031`) and `SourcePublicId uniqueidentifier NULL`. Back-fill (below). `CK_Transactions_SourceKind`: `SourceKind BETWEEN 0 AND 2`. `CK_Transactions_SourcePublicId`: `(SourceKind IN (0, 1) AND SourcePublicId IS NULL) OR (SourceKind = 2 AND SourcePublicId IS NOT NULL)` | No index, no FK |
| Every other table | none | none |

Back-fill, in this order:

1. **Pre-check** (read only, before any change, as in `0028`). A rebalance trade is a row whose `Reference` matches `rb:` + 32 hexadecimal digits + `:` + `B` or `S` + `:` + digits. If such a row has a `Type` other than `Buy` (7) or `Sell` (8), the script stops with an error and changes nothing.
2. **Rebalance.** Each rebalance trade gets `SourceKind = 2`, `SourcePublicId` = the 32 digits written as a hyphenated GUID (8-4-4-4-12), and `Reference = NULL`.
3. **Seed.** A row whose `Reference` is exactly one of these gets `SourceKind = 1`: `TestSeed-DemoCustodial-Funding`, `TestSeed-DemoCustodial-BuyVti`, `TestSeed-DemoCustodial-BuyAapl`, `TestSeed-DemoBrokerage-OpeningHoldings`, `TestSeed-DemoBrokerage-Funding`, `TestSeed-DemoBrokerage-Buy`, `TestSeed-DemoBrokerage-StockIn`, `TestSeed-DemoBrokerage-Split`, `TestSeed-DemoEverydayBank-OpeningTransfer`, `Smoke-Cash-TransferIn`. The seeds keep their references, which they use to stay idempotent.
4. **Manual.** Every other row keeps `SourceKind = 0` from the temporary default.
5. Drop the default, add the two checks. An insert that does not name `SourceKind` then fails.

The applicator runs the script without a surrounding transaction. Each `UPDATE` is atomic. A second run fails at the `ADD COLUMN`, as every other forward script does; the applicator runs each script once.

Existing data:

- Development databases: the seeded rows become `Seed`, rebalance trades become `Rebalance`, the rest `Manual`.
- Production: the seeds do not run there, so no row becomes `Seed`. A row becomes `Rebalance` only if a rebalance ran on production. Before the deploy, count the rows whose reference starts with `rb:`.
- Functional tests create their own rows and are not affected.

Update [database-design.md](../database-design.md) §9 and §11.4 when this spec is accepted.

---

## 7. Application use cases

| Kind | Name | Change |
| --- | --- | --- |
| Command | The create commands of [transaction-create-routes.md](transaction-create-routes.md) §7, `CreateInternalTransfer`, `CreateFxConversion` | Pass `TransactionSource.Manual` to the factory (R4). No new check. |
| Command | `ReverseTransaction` | Passes `TransactionSource.Manual` to `Reverse` (R7). Applies R13 in the order of R14. |
| Command | `AssignPortfolio`, `RebalanceAccount`, the rebalance job (`AccountRebalancer`) | Pass `TransactionSource.Rebalance(handle)` and `reference: null` (R5, R9). Idempotency unchanged. |
| Query | `GetTransactions`, `GetTransactionById` | Map `source` onto the item (R10). |
| Query | Reports, net worth, holdings, accounts | Unchanged. |
| Seed | `TestSeed`, `DevelopmentSmokeSeeder` | Pass `TransactionSource.Seed` (R6). References unchanged. |

A refused reverse stores no idempotency record: the new check throws inside the command's database transaction, before any insert.

---

## 8. API

No new routes. No new policies. No new body or query field.

| Method | Route | Change |
| --- | --- | --- |
| GET | `/transactions`, `/transactions/{id}` | The item has `source` |
| POST | `/transactions/{id}/reverse` | 400 for a Custodial Transaction whose source is not hand-reversible |
| POST | `/accounts/{id}/portfolio`, `/accounts/{id}/rebalance`, `/portfolios/{id}/rebalance`, `PUT /portfolios/{id}` | The trades they post have source `Rebalance` and `reference: null` |

### 8.1 Bodies

Item of a rebalance trade (other fields as in [leg-accounts.md](leg-accounts.md) §8.1 and [trade-fees.md](trade-fees.md) §8.1):

```json
{
  "id": "<transaction publicId>",
  "tenantId": "<tenant publicId>",
  "type": "Buy",
  "source": { "kind": "Rebalance", "id": "<rebalance handle>" },
  "cash": [ "..." ],
  "security": [ "..." ],
  "bookedAt": "2026-11-19T02:00:00Z",
  "memo": "Rebalance",
  "reference": null,
  "originalTransactionId": null,
  "reversedByTransactionId": null,
  "rowVersion": "<base64>",
  "fx": null
}
```

A hand-entered Transaction and every hand Reversal: `"source": { "kind": "Manual", "id": null }`.

### 8.2 Errors

| Case | Response |
| --- | --- |
| Reverse of a Custodial Transaction whose source is not hand-reversible | 400, ordinary `errors` (R13) |

Cross-tenant or wrong-collection id → **404**, not 403, before R13 is evaluated.

This is a change for callers that read `reference` on rebalance trades: it is now `null`, on old rows too. No caller in the repo reads it.

Keep the resource catalog in [api-design.md](../api-design.md) §7.7 pointing here for these rules.

---

## 9. UI

Page contract: [adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md), amended in the same change that accepts this spec (D26, D27). Neither BFF changes.

**Adviser Portal**

- `/transactions/:id`: a "Source" line under the type: `Entered by hand` for `Manual`, `Rebalance` for `Rebalance`, `Test seed` for `Seed`. No source id is shown.
- `/transactions`, `/transactions/:id` and the recent activity on `/accounts/:id`: Reverse is offered only when, in addition to today's conditions (not a Reversal, not reversed), `source.kind` is `Manual` or `Rebalance`. The portal does not read the custody mode for this. The only difference from the server rule: a `Seed` Transaction on an External account (Development only) shows no Reverse although the server would accept it.

**Customer Portal**

None. The item gains a field the pages do not read.

### 9.1 Seeds

`TestSeed` and `DevelopmentSmokeSeeder` keep their data and references and set `Seed` on every Transaction they build. The three seeded Transactions on "Demo custodial brokerage" (custody-modes §9.1) can no longer be reversed by hand. They were already blocked by the trade lock while `Demo Growth` is assigned there.

---

## 10. Tests

The tests are the executable form of §4. Where they live:

| Project | Where |
| --- | --- |
| Domain.UnitTests | `Entities/TransactionSourceTests.cs` |
| Application.FunctionalTests | `Transactions/TransactionSourceTests.cs`, `Transactions/ReverseBySourceTests.cs`, `Transactions/ReverseOrderTests.cs` |
| Infrastructure.IntegrationTests | `AppliedSchema/TransactionSourceSchemaTests.cs` |

---

## 11. Locked in this spec

No new ADR. The roadmap principles P5 and P6 and decision D15 gave the direction; this spec makes them rules.

| Item | Lock |
| --- | --- |
| Shape | Source kind (`int`) plus optional source PublicId on `Transactions`. No FK, no source table |
| Kinds in this slice | `Manual`, `Seed`, `Rebalance`. Later kinds come with their flows |
| Rebalance source id | The rebalance handle |
| Rebalance `reference` | Not written; existing values cleared by script `0035` |
| Reversal source | The reversing process; a hand reverse is `Manual` |
| Reverse by source | Custodial only. Hand-reversible: `Manual`, `Rebalance` |
| Item | `source: { kind, id }` on list and get |
| Script | `0035_transaction_source.sql`, forward only |
| Routes, policies, problem codes, filters | None added |

### Confirmed when this spec was accepted (2026-11-19)

Each point was confirmed as recommended and is written into the rules above as stated here. The alternatives are kept for the record.

1. **Scope of the reverse rule** (R13, R15). Decided: Custodial accounts only, as the roadmap F4 says, so External accounts do not change (roadmap target 5). Alternative: the rule applies on every account. In production this changes nothing for External accounts (no `Seed` rows there, and no flow writes to them), and the portal could follow the server exactly without the custody mode. The cost is that the rule no longer reads "External accounts are unchanged".
2. **`Seed` is not hand-reversible** (R12). Decided: not hand-reversible, because a seeded row on a Custodial account stands in for a platform write, and it gives F4 a case that can be tested now. Alternative: treat `Seed` like `Manual`. Then F4 has no observable effect until the first flow lands, and the demo Custodial rows stay reversible.
3. **Clear `reference` on existing rebalance trades** (R17). Decided: clear it, which closes the leak for old rows too; `0029` already changed posted rows once. Alternatives: keep old references (the leak stays on old rows), or rewrite the integer as the instrument's PublicId (keeps the B/S and instrument text, which the legs already hold).
4. **The rebalance handle as the source id** (R5). Decided: yes. It groups the trades of one run, and the async 202 body already shows it. It is not a resource: no route returns a rebalance run, and a synchronous call never shows its handle. Alternative: no id for `Rebalance` until a rebalance run record exists.
5. **Wire shape** (R10). Decided: one nested object `source: { kind, id }`, like `fx`. Alternative: two flat fields `source` and `sourceId`, which a later list filter (`?source=`) would match more directly.
6. **Seed back-fill by exact reference** (§6 step 3). Decided: the exact list, because a person may type any reference and a prefix match would mark a hand row as `Seed` (and make it unreversible on a Custodial account). The roadmap said "`TestSeed-` references". The exact list also covers `Smoke-Cash-TransferIn`, which has no `TestSeed-` prefix.
7. **Where the source is shown** (§2 Out, §9). Decided: only the item and the Adviser Portal detail page. Not in the Customer Transactions Report (roadmap F1 said "may"), not in the Customer Portal, no list filter. Each can be added by the spec that first needs it.
8. **Kind values reserved now** (R2). Decided: only the three kinds this slice writes; each later flow adds its kind. Alternative: reserve the whole roadmap list now. That locks names before their specs are discussed.

Still open, not this slice:

- A correction for a Transaction that cannot be reversed by hand: the controlled adjustment (roadmap F3, step 3)
- Rebalance through orders and what happens then to the hand reverse of `Rebalance` trades (roadmap O3, D15)
- A `source` list filter and an index on `(TenantId, SourceKind, SourcePublicId)`, when a flow or a reconciliation reads by source

---

## 12. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/transaction-source.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-11-20 | [deposit-matching.md](deposit-matching.md), [withdrawals.md](withdrawals.md) | Kinds `BankFeed` (3) and `Payment` (4) |
| 2026-11-22 | [account-closure.md](account-closure.md), [interest-run.md](interest-run.md), [corporate-actions.md](corporate-actions.md) | Kinds `AccountClosure` (5), `InterestRun` (6) and `CorporateAction` (7) |
| 2026-11-23 | [orders.md](orders.md), [trade-settlement.md](trade-settlement.md) | Kind `OrderFill` (8). R7: the Reversal of a broken trade |
| 2026-11-23 | [rebalances.md](rebalances.md) | R5, R9, R12: nothing writes `Rebalance`; it is no longer hand-reversible |
| 2026-11-24 | [migration-batches.md](migration-batches.md), [in-kind-transfers.md](in-kind-transfers.md), [dividends.md](dividends.md) | Kinds `Migration` (9) and `InKindTransfer` (10); `CorporateAction` also marks a `Dividend` |
| 2026-11-25 | [adjustment-review.md](adjustment-review.md) | Kind `AdjustmentRequest` (11). R4, R13: an adjustment |
| 2026-11-26 | — | The changes above were folded into the body. No rule changed |
| 2026-11-27 | [external-income.md](external-income.md) | R4, §4.1: kind `Manual` also marks a hand-entered `Dividend` |
| 2026-12-01 | [broken-trade-retry.md](broken-trade-retry.md) | R7: the Reversal of a try has the source `OrderFill` and a person as its creator |
| 2026-12-02 | [advisory-fee-collection.md](advisory-fee-collection.md) | Kind `AdvisoryFeeRun` (12) in §4.1. R10: thirteen names. R12: not hand-reversible |
| 2026-12-06 | [transaction-create-routes.md](transaction-create-routes.md) | R4, §2, §7: the create routes under `/transactions` in place of `POST /transactions` |
| 2026-12-26 | [fund-dealing.md](fund-dealing.md) | §4.1: the kinds `DealingInstruction` (13) and `DealingSettlement` (14). R13: the refusal of a reverse by type. Accepted, landed 2026-12-26 |
| 2026-12-26 | [fund-charges.md](fund-charges.md) | §4.1: the kind `FundChargePayment` (15), not reversed by hand. Accepted, landed 2026-12-26 |
| 2026-12-27 | [fund-pricing-errors.md](fund-pricing-errors.md) | §4.1: the kinds `PricingErrorCompensation` (16) and `PricingErrorPayment` (17), not reversed by hand. R13: the message of a compensation. Accepted, landed 2026-12-27 |
| 2026-12-28 | [fund-tax.md](fund-tax.md) | §4.1: the kinds `FundTax` (18) and `FundTaxPayment` (19), not reversed by hand. R13: the message of a cancellation or an issue for tax. Accepted 2026-12-28, landed 2026-12-28 |
| 2027-01-02 | [fund-tax.md](fund-tax.md) R29 | §4.1: the source of `FundTaxPayment` (19) is the fund tax payment. One that was recorded before has the PublicId of its quarter |
