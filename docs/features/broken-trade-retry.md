---
title: A held broken trade tried again
status: accepted
language: en
owner: ""
created: 2026-12-01
last_updated: 2026-12-09
related:
  - trade-confirmation.md
  - ../roadmaps/ledger-replay-roadmap.md
  - ../future-plans.md
  - period-close.md
  - trade-settlement.md
  - orders.md
  - reverse-in-any-order.md
  - ledger-replay.md
  - closed-day-valuations.md
  - closed-tax-year.md
  - transaction-source.md
  - adjustments.md
  - account-closure.md
  - bank-reconciliation.md
  - withdrawals.md
  - bff-adviser-portal.md
  - ../adviser-portal/adviser-portal-period-close.md
  - ../adviser-portal/adviser-portal-dashboard.md
  - ../domain-model.md
  - ../api-design.md
  - ../glossary.md
---

# A held broken trade tried again

Follow-up **LF5** of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.1: "a broken trade held with `PeriodClosed` is tried again after a reopening". It is the follow-up that [period-close](period-close.md) R22 and §2 Out name, and it changes one sentence of [trade-settlement](trade-settlement.md) R30: a break is decided once.

A broken trade is a fill the broker takes back. The flow reverses the fill's Transaction, unless something stops it (trade-settlement R29, R30). Since period close one of those things is the firm's own close date: a fill booked in the closed period is not reversed, and the break ends `NotApplied` with the hold reason `PeriodClosed` (period-close R22). The break is decided when its report is processed and never again. So a TenantAdmin who moves the close date back still has to correct the account with an adjustment, which is booked today and leaves the fill in the tax year it was booked in.

This slice gives a held break a second ending. After a reopening that takes the fill out of the closed period, a TenantAdmin asks the platform to try the break again. The platform makes the decision of trade-settlement R30 again, and when nothing stops it now, it posts the Reversal that the flow would have posted.

New: `POST /orders/{id}/fills/{fillId}/retry-break`; `OrderFill.RetryBreak` and `Order.RetryBrokenFill`. Changed: `PostOrderFills` shares the decision and the Reversal of a break between the flow and the new command. No script, permission, problem code, domain event, `TransactionType`, source kind, port, job, setting or portal page. No field is added to an item.

**Status is `accepted` (2026-12-01).** The eleven points of §11 were confirmed on 2026-12-01, every one as recommended. They are written into the rules. The changes to the docs listed in §12 were made when it was accepted. It is a build contract. Landed 2026-12-01.

Notes from landing:

- §5: `OrderFill.RetryBreak(outcome, reversalTransactionId?, holdReason?)` and `Order.RetryBrokenFill(fill, outcome, fees, fee, reversalTransactionId?, holdReason?)` are in `src/Domain/Entities`. The two refusals of R4 are `OrderFill.EnsureBreakCanBeRetried()`, which `RetryBreak` calls and the command calls before it reads the close date; they throw `OrderStatusException` with `OrderFill.NoBreakWaitsMessage` and `OrderFill.OnlyPeriodClosedMessage`. An outcome that does not fit throws `DomainException`.
- §7: the command is `RetryBrokenFillCommand` in `src/Application/Orders/Commands/RetryBrokenFill.cs`. It finds the order through `OrderReader.Scope`, then in one database transaction locks the Account, reads the order and its fills again, compares the `rowVersion`, and calls `PostOrderFills.RetryBreakAsync(order, fill, fees, personId, …)`. An `OrderStatusException` becomes the 400 under `Status`. The order is marked modified, so its `rowVersion` and its audit columns move with every try that is not refused (R10, §6).
- §7: `PostOrderFills.BreakAsync` and `RetryBreakAsync` share `OriginalAsync` (the fill's Transaction with its details and legs, and the cash of the Account), `BreakHoldReasonAsync` (the decision of trade-settlement R30) and `ReverseFillAsync` (the Reversal and the ledger replay). The flow passes no person: the Reversal and the record are created by `system` as before. A try passes the person: the Reversal's `CreatedBy` is left to the audit of the request, and the ledger replay record carries the person in `ranByUserId`.
- R6: the close date is read with `ClosedPeriodGuard.ReadAsync` after the Account lock. `BreakHoldReasonAsync` reads it once more and finds it open, so a try never ends `PeriodClosed`.
- §10: the domain cases are `Orders/OrderRetryBreakTests` (Domain.UnitTests). The functional cases are `TradeSettlements/RetryBrokenTradeTests`. Example 1 uses the buy of 10 filled by 4 of the broken trade tests, moved to 30 March; example 2 and the restated sale use the fills of reverse-in-any-order example 6, moved into March. The broken sell for R12 is a buy of 20 and a sell of 10 in the closed period. The cases of R12 and example 3 were green as written: closure, unsettled cash and the reconciliation go by the outcome of the break, and the refusal of R6 is the one of the earlier commit; each case shows the state before the try.
- Not tested: two tries at once (R10). The functional tests cannot interleave two requests inside one database transaction; the `rowVersion` and the Account lock are the guarantee.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| A break held with `PeriodClosed` | Decided once. It waits for an adjustment and "resolve by hand" (trade-settlement R30, R31) | The same, and a second way: try again after a reopening (R5) |
| Who starts the second try | — | A TenantAdmin, with one request. No job, and not the reopening (R5, R15) |
| A try while the fill is still booked in the closed period | — | 400. Nothing changes (R6) |
| A try after a reopening, when nothing else stops the reverse | — | The Reversal of the fill's Transaction, a ledger replay of the holding, outcome `Reversed` (R8) |
| A try after a reopening, when something else stops it | — | Nothing is posted. The hold reason becomes that reason (R9) |
| A break held for another reason | Waits for a person | Unchanged. It cannot be tried again (R4) |
| A reopening | Changes the date and nothing else (period-close R11) | Unchanged (R15) |
| The tax year of the fill | Keeps the fill; the adjustment is booked today | Loses the fill once it is reversed (R13) |

The rule that distinguishes this slice: a person decides, once more, and the platform does the work. The flow is still the only thing that reverses a fill, and it still does so only when the reverse check and the cash allow it.

### 1.1 Worked examples

Roadmap W10 asks for worked examples before the spec. The figures are made up; the tests use them as written. All times are UTC. There is no fee. K1 is a Custodial account in NZD, and `UUU.SIM` is quoted in NZD. The Tenant has no External account.

**Example 1: reopen, try again, close again.** Account K1:

| # | `bookedAt` | Transaction | Cash after | `Holdings` after |
| --- | --- | --- | --- | --- |
| D1 | Mon 23 Mar 2026 | Matched deposit, `TransferIn` 10,000 | 10,000 | |
| F1 | Mon 30 Mar | Buy fill of order O1, 100 at 10.00 | 9,000 | 100 / 1,000 |

On Thursday 2 April a TenantAdmin closes through 31 March. Later that day the broker breaks the fill of F1, which has not settled. F1 is booked in the closed period, so nothing is posted: the fill is `Broken` with outcome `NotApplied` and the hold reason `PeriodClosed`, and O1, which was `Filled`, is `Cancelled` with the close reason `Trade broken` (period-close R22, trade-settlement R32). Then:

| # | Request | Result |
| --- | --- | --- |
| 1 | Try again | 400 `errors.Status`: the period is still closed through 31 March (R6). Nothing changes |
| 2 | `POST /period-close/changes` with `closedThrough` `2026-03-29` and the note "Broken trade of 30 March" | 201, a `Reopen` |
| 3 | Try again | 204. The Reversal V1 of F1 is booked on 2 April: cash 10,000, `Holdings` 0 / 0. The fill has outcome `Reversed` with V1 and no hold reason. A ledger replay of the holding runs; no leg is restated, so no record is written (R8) |
| 4 | Try again | 400 `errors.Status`: no break waits (R4) |
| 5 | `POST /period-close/changes` with `closedThrough` `2026-03-31` | 201, a `Close` |

After row 5:

- The tax year read of 2026 has no acquisition on 30 March: it leaves F1 and V1 out (tax-year-events R7). With an adjustment it would have kept the acquisition.
- The position of 30 and 31 March as booked still shows 100 shares and cash of 9,000, and the stored valuations of those days are not touched. The cash of 2 April reads 10,000 (reverse-in-any-order R6).
- The close date changes say who moved the date back, when and why (period-close R9).

**Example 2: something else stops the reverse.** As example 1, with one more row before the close: on Wednesday 1 April a sell fill F2 of 60 at 12.00 is posted. Cash is 9,720, `Holdings` is 40 / 400, and the leg of F2 has the cost −600. The close and the break follow as in example 1. The break is held with `PeriodClosed`, the first reason that applies; the later sale is not looked at (period-close R22).

After the reopening of row 2, the try of row 3 makes the whole decision again. F1 is in the open period now. The walk of the holding without F1 has a fault at F2, a release from nothing, so the reverse check fails (reverse-in-any-order R24). The answer is 204, nothing is posted, and the hold reason of the fill becomes `LaterActivity`. A second try answers 400: the break is no longer held for a closed period (R4). The TenantAdmin corrects the account with an adjustment, resolves the break (trade-settlement R31) and closes again.

**Example 3: a Tenant with a stored day of an External account.** As example 1, but the Tenant also has an External account, and the valuation run of 2 April has stored its closed days through 31 March. The reopening of row 2 is refused: the close date cannot move back before 31 March ([closed-day-valuations](closed-day-valuations.md) R15). Every try answers the 400 of row 1. The adjustment and "resolve by hand" stay the way to end this break.

What the examples show:

- **Three steps, each by a person:** a reopening, the try, a new close (example 1).
- **The decision is made again in full.** A reopening removes one reason; another may remain (example 2).
- **It needs a reopening that is possible.** The floor of the stored days comes first (example 3).

---

## 2. Scope

**In**

- Domain: `OrderFill.RetryBreak`; `Order.RetryBrokenFill`
- Application: the command `RetryBrokenFill`; `PostOrderFills` gains the second try and shares the decision of trade-settlement R30 and the Reversal of R29 with `BreakAsync`
- HTTP: `POST /orders/{id}/fills/{fillId}/retry-break`
- Tests listed in §10

**Out**

- Trying again by a job, or inside the change of the close date (§11 point 1). A reopening still changes nothing but the date (period-close R11)
- Trying again a break held with `AccountClosed`, `LaterActivity` or `InsufficientCash` (§11 point 2; roadmap LF14)
- A break that ended `NotPosted`, `Reversed` or `ResolvedByHand`
- A trade broken after it settled (trade-settlement R27)
- A check whether the account was already corrected with an adjustment (R14)
- Closing again after the try. The TenantAdmin does that (R15)
- A way under the floor of the stored days (closed-day-valuations R18)
- A hand reverse of a fill. `OrderFill` stays a source that is not hand-reversible (transaction-source R12, R13)
- Fields on the fill item for who asked for the try and when (§11 point 7)
- The "Try again" action in the fills table of `/orders/:id`, and the sentence of CL14 (§9)

---

## 3. Stories

1. As a TenantAdmin I see a broken trade that was not reversed because my firm had closed the period. I move the close date back, have the trade reversed, and close again.
2. As a TenantAdmin I am told when a try cannot work yet: the period is still closed, and through which date.
3. As a TenantAdmin I see why a trade is still not reversed after a reopening: a later sale needed its shares, the proceeds are spent, or the account is closed.
4. As a TenantAdmin I can still end the break by hand with an adjustment, as before, when I cannot or do not want to reopen.
5. As a Customer I get the cash or the shares of a broken trade back, and the trade is no longer an acquisition or a disposal of its tax year.
6. As the platform I never reverse a held trade by myself. A person who knows whether the account was corrected asks for it.
7. As an Adviser, a Customer or a SystemAdmin I cannot ask for it (403). A TenantAdmin of another firm gets 404.

---

## 4. Rules

### 4.1 Access, and what stays

| ID | Rule |
| --- | --- |
| R1 | **Access.** `POST /orders/{id}/fills/{fillId}/retry-break` requires `transactions.adjust`, which only TenantAdmin holds ([adjustments](adjustments.md)), and the order in the caller's scope (orders R1). It is the permission of "resolve by hand" (trade-settlement R1): the person who may end a held break one way may end it the other way. Missing / dead Bearer → 401, never 302. Adviser, Customer and SystemAdmin → 403. Current tenant disabled → 403. An order or a fill of another Tenant, a fill of another order, or a missing one → 404. A `tenantId` in the body → 400. No permission is added. |
| R2 | **Ids.** Path `{id}` and `{fillId}` are `PublicId`. Internal ints never appear. |
| R3 | **What stays.** Every rule of a broken trade holds as it is: the report and its processing (trade-settlement R26–R28), the Reversal by the flow (R29), the reasons and their order (R30), "resolve by hand" (R31), the order after a break (R32), fees, cash and closure (R33). The flow still decides when the report is processed, and a fill booked in the closed period is still held (period-close R22). The reverse check ([reverse-in-any-order](reverse-in-any-order.md) R8–R10, R24) and every rule of [period-close](period-close.md) hold. This spec adds one command and removes no refusal. |

### 4.2 Trying again

| ID | Rule |
| --- | --- |
| R4 | **Which break.** Only a fill that is `Broken` with outcome `NotApplied` and the hold reason `PeriodClosed`. A fill with no break that waits (not broken, or with outcome `NotPosted`, `Reversed` or `ResolvedByHand`) → 400 `errors.Status`. A break that waits with another hold reason → 400 `errors.Status`. The messages are in the table of R18. Nothing is written. |
| R5 | **The command.** `POST /orders/{id}/fills/{fillId}/retry-break` with the order's `rowVersion` → 204. It has no other field: no note, no date, no amount. It runs in one database transaction with the Account row locked, as the flow of a break does (trade-settlement R29). The close date is read with the shared lock on the Tenant row, after the Account lock, and kept until the database transaction ends (period-close R15). A missing `rowVersion` → 400; a stale one → 409 `stale_row_version`. It takes no `Idempotency-Key`. |
| R6 | **Still closed.** When the fill's Transaction is still booked in the closed period of the Tenant → 400 `errors.Status`, with the message of R18. Nothing is written, and the hold reason stays `PeriodClosed`. The command does not ask how the fill came into the open period: it tests the close date as it is now. Only a reopening takes a Transaction out of the closed period (period-close R8). |
| R7 | **The decision, again.** Otherwise the platform makes the decision of trade-settlement R30 again, from the ledger as it stands now, under the locks of R5, in the order of that rule: `AccountClosed`; `PeriodClosed`, which R6 has answered; `LaterActivity`, the reverse check of the holding; `InsufficientCash`, for a broken sell. It is the code the flow runs. |
| R8 | **Reversed.** When no reason applies, the platform posts the Reversal of the fill's Transaction as trade-settlement R29 says: source `OrderFill` with the order's PublicId (transaction-source R7), `bookedAt` the platform time, every leg negated, the execution, fee and FX details copied, so the fee of the fill is given back. The ledger replay of the holding follows in the same database transaction, with the cause `Reversal` (reverse-in-any-order R18–R20). The fill gets the outcome `Reversed` with the Reversal, and its hold reason is cleared. One thing differs from the flow: a person asked. The Reversal and its legs have that person as `CreatedBy`, and a ledger replay record carries the person. The portfolio trade lock and the reserved quantity rule are not checked, as in R29. |
| R9 | **Still held.** When a reason applies, nothing is posted. The fill stays `NotApplied`, and its hold reason becomes that reason: `AccountClosed`, `LaterActivity` or `InsufficientCash`. The answer is 204: the try was made and the fill says how it ended. Such a break can no longer be tried again (R4). A TenantAdmin corrects the account with an adjustment and resolves it by hand (trade-settlement R31). |
| R10 | **At most one Reversal.** A fill is reversed at most once: by the flow when the report is processed, or by one try. A try that reversed leaves no break that waits, so a second request gets the 400 of R4. Two requests at once meet at the order's `rowVersion`: one gets 409. A request that failed can be sent again. |

### 4.3 What follows a try

| ID | Rule |
| --- | --- |
| R11 | **The order.** The break already took the fill out of `filledQuantity` and `averagePrice`, and gave the order its status (trade-settlement R32). When a try reverses, the order's posted gross and charged fee lose the fill, as for every fill with outcome `Reversed`, and the reservation of an order that is still live is worked out again (orders R39, R40). The status of the order does not change. A try that leaves the fill held changes nothing on the order. |
| R12 | **Cash, closure and reconciliation.** A fill reversed by a try is treated as any fill with outcome `Reversed`. A broken sell no longer counts as unsettled cash (trade-settlement R33). The break no longer stops an account closure (account-closure R5). In the next bank reconciliation run the fill's Transaction and its Reversal cancel, and the fill is no longer in `TradesNeedingAction` (trade-settlement R23, R24). A fill that is still held stays where it was in all three. |
| R13 | **What the Reversal changes.** It is booked at the platform time, in the open period (period-close R16). Three reads leave a reversed Transaction and its Reversal out wherever they fall: the tax year read, the holding walk and the cash walk of an External account (period-close R21). So the fill is no longer an acquisition or a disposal of its tax year, and the ledger replay restates the releasing legs that were posted after it. That is what a reopening is for. A read as booked still shows the fill from its own `bookedAt` to that of the Reversal (reverse-in-any-order R6). No stored result is restated: a stored valuation, an interest accrual and a report execution stay as written (roadmap W8). |
| R14 | **"Resolve by hand" stays, and the two are not combined by the platform.** A break held with `PeriodClosed` can still be resolved by hand at any time (trade-settlement R31), and then it cannot be tried again (R4). A try does not look for an adjustment on the Account. A TenantAdmin who has already corrected the account with an adjustment resolves the break by hand; a try after such an adjustment would correct the account twice. This is the reason a person, not a job, starts the try (trade-settlement §11 point 11). |
| R15 | **A reopening and a close do nothing by themselves.** `POST /period-close/changes` still changes the date and adds its record, and nothing else (period-close R10, R11). No job looks for held breaks. After a try the TenantAdmin closes again when the work is done. A close made before the try is asked for leaves the break held, as before. |

### 4.4 Reads, existing data and refusals

| ID | Rule |
| --- | --- |
| R16 | **No item changes.** The `break` of a fill item keeps its fields (trade-settlement R34). After a try that reversed it reads `outcome` `Reversed`, `holdReason` `null` and `reversalTransactionId`; `at` and `reason` stay those of the broker's report. After a try that left it held it reads the new `holdReason`. Who asked and when is on the Reversal, and on the ledger replay record when one is written. A try that left the fill held is seen only in the hold reason. `GET /orders?pendingFill=true` still returns an order with a `NotApplied` break. A try raises no domain event and makes no document: the cancellation notice of a fill is made when it is broken, and says what was known then ([trade-confirmation.md](trade-confirmation.md) R4, R23; accepted 2026-12-09, landed 2026-12-09). |
| R17 | **Existing data.** No script runs. A break that was held with `PeriodClosed` before this slice can be tried like any other. No fill is tried by the deploy. |
| R18 | **Refusals.** Every refusal of this spec is a 400 with the message of the table below under `errors.Status`, but the 409 of R5. No problem code is added. Nothing is written. A date in a message is a UTC date. |

Messages of R18:

| Rule | Case | Message |
| --- | --- | --- |
| R4 | No break that waits | `This trade has no break that waits for a decision.` (the message of trade-settlement R31) |
| R4 | A break that waits with another hold reason | `Only a trade that was held because its period was closed can be tried again.` |
| R6 | The fill is still booked in the closed period | `This trade is booked in a period that is closed through 2026-03-31 (UTC). Move the close date back to 2026-03-29 or earlier, then try again.` |

The second date of the last message is the day before the UTC date of the fill's `bookedAt`: the latest close date that leaves the fill in the open period.

Policies: none new. `transactions.adjust` (TenantAdmin) covers the route.

---

## 5. Domain

The names of new members are working names; the landing notes fix them.

| Type | Kind | Change |
| --- | --- | --- |
| `OrderFill` | Entity (existing) | Gains `RetryBreak(outcome, reversalTransactionId?, holdReason?)`: only from `NotApplied` with `PeriodClosed` (R4). To `Reversed` with a Reversal and no hold reason (R8), or to `NotApplied` with a hold reason other than `PeriodClosed` (R9). `BrokenAt`, `BreakReportId` and `BreakReason` do not change |
| `Order` | Aggregate (existing) | Gains `RetryBrokenFill(fill, outcome, fees, fee, reversalTransactionId?, holdReason?)`: calls `OrderFill.RetryBreak`; for `Reversed` it takes the fill out of the posted gross and the charged fee and works out the reservation again (R11). `BreakFill` does not change |
| `FillBreakOutcome`, `FillBreakHoldReason` | Enums (existing) | No change |
| `Transaction` | Aggregate (existing) | No change. `Reverse` is called as the flow calls it |
| `ClosedPeriod`, `HoldingReverse`, `AvailableCash` | Existing | No change. They answer the decision of R7 |

```text
a try of a held break                                                    (R4–R9)
  the fill is not NotApplied with PeriodClosed      400, nothing written
  the fill is still booked in the closed period     400, nothing written
  otherwise, the decision of trade-settlement R30, as it stands now:
      Account Closed                                NotApplied, AccountClosed
      the reverse check of the holding fails        NotApplied, LaterActivity
      a broken sell, and the cash does not allow    NotApplied, InsufficientCash
      none                                          the Reversal and the ledger
                                                    replay; Reversed
```

Invariants:

- A fill is broken at most once, and its break posts at most one Reversal (trade-settlement §5). A try does not break a fill; it ends a break that waits.
- A Reversal of a fill is posted only when the reverse check of its holding holds, the cash allows it, the Account is not Closed and the fill is booked in the open period: by the flow and by a try alike.
- A try never leaves a fill with the hold reason `PeriodClosed` unless it was refused.
- A fill with outcome `Reversed`, `NotPosted` or `ResolvedByHand` is never changed by a try.

Domain events: none new. The Reversal raises `TransactionPosted` as every Transaction does.

[domain-model.md](../domain-model.md) has the two members (§12).

---

## 6. Database

No script. No table, column, index or constraint is added or changed.

The CHECKs of `OrderFills` allow both outcomes of a try (trade-settlement §6.1, period-close §6.1): `CK_OrderFills_BreakHeld` asks a hold reason for `NotApplied` and none for `Reversed`, `CK_OrderFills_Reversal` asks the Reversal for `Reversed` only, and `CK_OrderFills_BreakHoldReason` takes every reason.

The audit columns `LastModified` and `LastModifiedBy` of the order take the person and the time of the try; `OrderFill` has no audit columns of its own, so the order row carries them, also for a try that leaves the fill held. The order's `RowVersion` moves with every try (R10).

---

## 7. Application use cases

The names of new members are working names; the landing notes fix them.

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `RetryBrokenFill` (new, `Application/Orders/Commands`) | — | R1, R4–R10. Finds the order in the caller's scope and the fill, compares the `rowVersion`, and calls `PostOrderFills.RetryBreakAsync` in one database transaction |
| Service | `PostOrderFills` (existing) | — | Gains `RetryBreakAsync(order, fill, fees, person)`: the Account lock, the close date under the shared lock (R5), the 400 of R6, the decision of R7, then R8 or R9. `BreakAsync` and it share the decision (`BreakHoldReasonAsync`) and the Reversal with its ledger replay. `BreakAsync` behaves as before |
| Command | `ResolveBrokenFill`, `ChangeCloseDate` (existing) | unchanged | No change (R14, R15) |
| Service | `ProcessExecutionReports` (existing) | unchanged | No change. No step of a run tries a held break |
| Query | `GetOrders`, `GetOrderById` and every read with a fill item (existing) | unchanged | No change. They map the fields a try writes (R16) |

Where each rule lives:

| Rule | Where |
| --- | --- |
| Which break can be tried, and what a try may write (R4, R8, R9) | `OrderFill.RetryBreak` |
| The order after a try (R11) | `Order.RetryBrokenFill` |
| Still closed (R6) | `PostOrderFills.RetryBreakAsync`, with `ClosedPeriodGuard.ReadAsync` and `ClosedPeriod.Contains` |
| The decision and the Reversal (R7, R8) | `PostOrderFills`, the code of `BreakAsync` |
| Scope and the 404 (R1) | `OrderReader.Scope`, as `ResolveBrokenFill` |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| POST | `/orders/{id}/fills/{fillId}/retry-break` | `transactions.adjust` | 204 | 400 / 401 / 403 / 404 / 409 |

Rules of this spec on existing routes:

| Method | Route | Rule from this spec |
| --- | --- | --- |
| GET | `/orders`, `/orders/{id}` and every read with a fill item | `break.outcome` can go from `NotApplied` to `Reversed`, and `break.holdReason` from `PeriodClosed` to another reason or to `null` (R16) |
| POST | `/orders/{id}/fills/{fillId}/resolve-break` | Unchanged. It still ends a `PeriodClosed` break (R14) |
| POST | `/period-close/changes` | Unchanged. A reopening tries nothing (R15) |

### 8.1 Bodies

The request:

```json
{ "rowVersion": "<order rowVersion>" }
```

The `break` of the fill of example 1, before the try and after row 3:

```json
{ "at": "2026-04-02T04:10:02Z", "reason": "Broken by the exchange", "outcome": "NotApplied", "holdReason": "PeriodClosed", "reversalTransactionId": null, "resolvedBy": null, "resolvedAt": null, "note": null }
```

```json
{ "at": "2026-04-02T04:10:02Z", "reason": "Broken by the exchange", "outcome": "Reversed", "holdReason": null, "reversalTransactionId": "<transaction publicId>", "resolvedBy": null, "resolvedAt": null, "note": null }
```

After the try of example 2 it reads `"outcome": "NotApplied"` and `"holdReason": "LaterActivity"`.

### 8.2 Errors

No problem code is added. The refusals of this spec are ordinary validation 400s with the messages of R18.

Row 1 of example 1:

```json
{
  "status": 400,
  "errors": {
    "Status": ["This trade is booked in a period that is closed through 2026-03-31 (UTC). Move the close date back to 2026-03-29 or earlier, then try again."]
  }
}
```

| Case | Response |
| --- | --- |
| Caller without `transactions.adjust` | 403 |
| An order or a fill outside scope or of another Tenant, or a missing one | 404 |
| `tenantId` in the body | 400 |
| Missing `rowVersion`; stale | 400; 409 `stale_row_version` |
| No break that waits; a break held for another reason; still closed | 400 `errors.Status` |

Cross-tenant or wrong-collection id → **404**, not 403.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for the route.

---

## 9. UI

None in this slice. The route is under `/orders`, a prefix the Adviser Portal BFF already proxies ([bff-adviser-portal](bff-adviser-portal.md) R20), so a TenantAdmin can call it from the first day.

- **Adviser Portal.** The fills table of `/orders/:id` shows a `PeriodClosed` break as "Could not be reversed: The trade is in a closed period", and a TenantAdmin also reads "Moving the close date back does not reverse this trade." (D77; CL14 of [adviser-portal-period-close](../adviser-portal/adviser-portal-period-close.md)). That sentence stays true: a reopening reverses nothing by itself (R15). A "Try again" action beside "Mark resolved", and a sentence that says what to do first, are page contract work: row PA13 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.2.
- **Customer Portal.** No change. The Reversal of a try is labelled as every Reversal of a fill (C36).
- **Back Office.** No change.

### 9.1 Seeds and hosting

No change to `TestSeed`, the demo seed, AppHost, the simulator or the VPS. No seed holds a break.

---

## 10. Tests

| Project | Assert |
| --- | --- |
| Domain.UnitTests (`Orders/`) | R4, R8, R9: `OrderFill.RetryBreak` from `NotApplied` with `PeriodClosed` to `Reversed` with a Reversal, and to `NotApplied` with each of the three other reasons. It throws from every other outcome, from `NotApplied` with another reason, for `Reversed` without a Reversal or with a hold reason, and for `NotApplied` with `PeriodClosed`. `BrokenAt`, the report and the reason of the break do not change |
| Domain.UnitTests (`Orders/`) | R11: `Order.RetryBrokenFill` to `Reversed` takes the gross and the fee of the fill out of the order and works out the reservation of a live order again; the status and `filledQuantity` do not change. To a held reason it changes nothing on the order |
| Application.FunctionalTests (`TradeSettlements/RetryBrokenTradeTests`) | No Bearer → 401 not 302. Adviser, Customer and SystemAdmin → 403. A disabled tenant → 403. A body with `tenantId` → 400. A missing `rowVersion` → 400; a stale one → 409. Two-tenant fixture: the other Tenant's order id, and a fill of another order → 404 |
| Application.FunctionalTests (`TradeSettlements/RetryBrokenTradeTests`) | Example 1, with the clock and `bookedAt` moved as in the tests of period-close: row 1 → 400 with the body of §8.2 and nothing written; after the reopening row 3 → 204, the Reversal with source `OrderFill` and the order's id, booked now, created by the TenantAdmin, cash 10,000 and `Holdings` 0 / 0, the `break` of §8.1; row 4 → 400 with the message of R4; the close of row 5 is accepted. The tax year read of 2026 has no acquisition of 30 March afterwards. The order keeps its status, and its posted gross and charged fee lose the fill |
| Application.FunctionalTests (`TradeSettlements/RetryBrokenTradeTests`) | Example 2: after the reopening the try → 204, nothing posted, `holdReason` `LaterActivity`; a second try → 400 with the second message of R4; "resolve by hand" then ends it. A broken sell whose proceeds are spent ends `InsufficientCash`; a Closed Account ends `AccountClosed` |
| Application.FunctionalTests (`TradeSettlements/RetryBrokenTradeTests`) | R8: a try on a holding with a later sale that the walk can pass restates the later leg and writes one ledger replay record with the cause `Reversal`, the Reversal and the TenantAdmin. A fill with a fee gets the fee back. R4: a try of a fill that is not broken, of one with outcome `Reversed`, `NotPosted` or `ResolvedByHand`, and of one held with `LaterActivity` → 400. R14: a `PeriodClosed` break resolved by hand → a try answers 400. R15: a reopening alone leaves the break held (the case of period-close stays) |
| Application.FunctionalTests (`TradeSettlements/RetryBrokenTradeTests`) | R12: after a try that reversed, an account closure is no longer refused for the break, a broken sell is no longer unsettled cash, and the next bank reconciliation run has no `TradesNeedingAction` item for the fill. Example 3: with a stored day of an External account the reopening is refused and the try answers the 400 of R6 |

No Infrastructure.IntegrationTests: no script and no mapping changes. The partitions of this slice are `TradeSettlements`, `Broker`, `Orders` and `PeriodClose` on Application.FunctionalTests, with `Orders/` of Domain.UnitTests.

---

## 11. Locked in this spec

No new ADR. [ADR 0021](../adr/0021-outside-parties-behind-ports.md) rule 9 holds: the Reversal has the flow's source.

| Item | Lock |
| --- | --- |
| Which break | `NotApplied` with `PeriodClosed` only |
| Who, and how | A TenantAdmin (`transactions.adjust`), one request with the order's `rowVersion`. No job, and not the reopening |
| When it can work | The fill is no longer booked in the closed period; else 400 |
| What a try does | The decision of trade-settlement R30 again, in full. `Reversed` with the Reversal and a ledger replay, or `NotApplied` with the reason that applies now |
| The Reversal | The flow's: source `OrderFill`, the platform time. The person who asked is on it |
| "Resolve by hand" | Stays. The platform does not look for an adjustment |
| Script, fields, permissions, problem codes, events, ports, jobs, settings | None |

### Points confirmed

Confirmed on 2026-12-01, every one as recommended. Each point states the recommendation, written into the rules above, and the alternative that was not taken.

1. **A person asks for the try; no job does it, and not the reopening** (R5, R14, R15). The roadmap row says "is tried again after a reopening" and does not say by whom. Recommended: a held break waits for a TenantAdmin, who may already have corrected the account with an adjustment. A Reversal that then came by itself would correct it twice; trade-settlement §11 point 11 chose "decided once" for this reason. A command also answers at once, so the person can close again in the same sitting. Alternative A: the `broker-sync` run tries every `PeriodClosed` break whose fill is in the open period, as it tries a fill that waits (orders R36). Alternative B: the change of the close date tries the breaks it uncovers, which makes a reopening post Transactions and take Account locks after the Tenant row, against the order of period-close R15.
2. **Only a break held with `PeriodClosed`** (R4). Recommended: it is the one reason the firm itself caused and can take away, and it is what LF5 names. The other three are states of the ledger, and "decided once" stays for them. Alternative: any break that waits can be tried again, for example after a deposit covered `InsufficientCash` (roadmap LF14).
3. **The whole decision is made again, and a new reason takes the place of `PeriodClosed`** (R7, R9). Recommended: `PeriodClosed` was only the first reason that applied; the reverse check and the cash were never tested for this fill. The fill then says what really stops it. Alternative: leave `PeriodClosed` on a fill that is still held, so that it can be tried any number of times.
4. **The permission is `transactions.adjust`** (R1). Recommended: it is the permission of "resolve by hand", the other ending of the same break, and of the adjustment that the try replaces. A TenantAdmin holds it and `period-close.manage` both. Alternative: `period-close.manage`; or a new permission.
5. **204, and the fill item says how the try ended** (R5, R9). Recommended: as "resolve by hand" and the trade settlement commands; a page reads the order again in any case. A try that leaves the fill held still writes the new reason, so it is not a 400. Alternative: 200 with `{ outcome, holdReason, reversalTransactionId }`.
6. **The Reversal is the flow's, with the person who asked on it** (R8). Recommended: the source stays `OrderFill`, so the bank reconciliation, the Customer Portal label and the rule that a fill is not reversed by hand all hold as they are; `CreatedBy` and the ledger replay record say that a person started it. Alternative: the worker's system name, as when the flow decides.
7. **No field and no script** (R16, §6). Recommended: the Reversal and the ledger replay record carry the person and the time, and the fill carries the result. Alternative: `retriedBy` and `retriedAt` on the `break`, with two columns, so that a try that left the fill held leaves a trace of its own.
8. **The platform does not look for an adjustment** (R14). Recommended: it cannot tell what an adjustment was for. The person who asks holds `transactions.adjust` and sees the account. Alternative: refuse a try when an `Adjustment` was posted on the Account after the break.
9. **No note on the request** (R5). Recommended: the reopening that comes before it has a required note, and its record says why (period-close R8). Alternative: a required note, as "resolve by hand" has.
10. **No glossary term** (§12). Recommended: the entry "Broken trade" says that a held break can be tried again; "try again" needs no entry of its own. Alternative: a term "Break retry".
11. **No portal page** (§9). Recommended: the route can be called through the BFF from the first day, and the action is a page contract row. Alternative: the "Try again" action in this slice.

### Found while writing

- **For a Tenant with an External account the window is short.** The valuation run stores the closed days of External accounts at 13:00 UTC, and from then on the close date cannot move back before them (closed-day-valuations R15). A fill is held with `PeriodClosed` only when a close falls between the fill and its break, and the reopening this spec needs is then possible only until the next run. After that the adjustment is the only way (example 3). A Tenant with Custodial accounts only has no such limit.
- **`PeriodClosed` hides the other reasons.** The reasons are tested in order and the first one is kept (trade-settlement R30). A fill held for a closed period was never tested for later activity or for cash, so a reopening does not promise a Reversal (example 2).
- **The adjustment and the Reversal are not the same correction.** An adjustment is booked today and is never reversed (adjustment-review R15). It puts the cash and the quantity right from today on, and leaves the fill as an acquisition or a disposal of its tax year. The Reversal takes the fill out of that tax year and restates the legs after it. Before this slice a firm that reopened could not get the second one.
- **The break already changed the order.** `Order.BreakFill` takes the fill out of `filledQuantity` for every outcome and out of the posted gross and the charged fee only for `Reversed`. So a try that reverses has to do the second half later (R11).
- **A try can meet an order that is still live.** The break gave the quantity back to an order that was open, and such an order can still be `Working`. The try works out its reservation again, with the cash the Reversal returned (trade-settlement R32).
- **The sentence of CL14 stays true.** "Moving the close date back does not reverse this trade." is still what a reopening does. It no longer says everything a TenantAdmin can do; PA13 is where the page says the rest.
- **The Reversal of a try on a holding with no later leg writes no ledger replay record** (example 1): the plan is `Unchanged` (reverse-in-any-order R19). The person is then on the Reversal only.

Still open, not this slice:

- Trying again a break held with `InsufficientCash`, `LaterActivity` or `AccountClosed` (roadmap LF14)
- A trade broken after it settled (trade-settlement "Still open")
- `retriedBy` and `retriedAt` on the `break` of a fill (point 7)
- The "Try again" action and its sentences in the Adviser Portal (roadmap PA13)
- A way to correct a fill of a closed and stored period other than an adjustment

---

## 12. Changes to other docs

Made when this spec was accepted (2026-12-01). Each doc was changed in place.

| Doc | Change |
| --- | --- |
| [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) | §10.1 row LF5 and §10.3 step 7: accepted. §2 "Reversal": a held broken trade can be tried again after a reopening |
| [trade-settlement.md](trade-settlement.md) | R30: decided once by the flow; a `PeriodClosed` break can be tried again by a TenantAdmin (R4–R9 here). R31: the other ending. R34: the values a `break` can take after a try. §5: `OrderFill.RetryBreak`, `Order.RetryBrokenFill`, and the invariant of one Reversal. §7, §8: the command and the route. §11 point 11 and the lock of a broken trade. History row |
| [period-close.md](period-close.md) | R11: a reopening still tries nothing by itself. R22: a TenantAdmin can have the break tried again after a reopening. §2 Out: closed by this spec. History row |
| [reverse-in-any-order.md](reverse-in-any-order.md) | R24: a fill that leaves `PeriodClosed` by a try gets the reverse check then. R25: decided once, but a `PeriodClosed` break. History row |
| [orders.md](orders.md) | R37: the fill's Transaction is reversed once, by the flow or by a try that a TenantAdmin asked for; a hand reverse stays refused. The fill item: the values after a try. History row |
| [transaction-source.md](transaction-source.md) | A note at R7: the Reversal of a try has the source `OrderFill` and a person as its creator |
| [closed-day-valuations.md](closed-day-valuations.md) | A note at R18: a held broken trade of a closed and stored period is corrected with an adjustment, since the reopening a try needs is refused |
| [closed-tax-year.md](closed-tax-year.md) | A note at R6: a held broken trade is tried again only after a reopening, so a closed tax year still loses no Transaction |
| [account-closure.md](account-closure.md), [bank-reconciliation.md](bank-reconciliation.md) | Notes: a break ended by a try no longer stops a closure, and its fill leaves `TradesNeedingAction` |
| [bff-adviser-portal.md](bff-adviser-portal.md) | No change. The prefix `/orders` covers the route |
| [adviser-portal-period-close.md](../adviser-portal/adviser-portal-period-close.md), [adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md) | "Still open" of the portal spec and D77: the action is PA13; the sentence of CL14 stays until then |
| [api-design.md](../api-design.md) | §6 and §7: the route. Change log |
| [domain-model.md](../domain-model.md) | `OrderFill.RetryBreak`, `Order.RetryBrokenFill`. Change log |
| [glossary.md](../glossary.md) | "Broken trade": a break held for a closed period can be tried again after a reopening. "Period close": a reopening tries nothing by itself |
| [features/README.md](README.md), [future-plans.md](../future-plans.md) §9, [README.md](../README.md) | Status: LF5 accepted |

---

## 13. Suggested commits

Removed when the slice landed (2026-12-01). The commits are in git.

---

## 14. History

What changed in this file after it was accepted. The text of each change is in git.

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-09 | [trade-confirmation.md](trade-confirmation.md) | R16: a try raises no domain event and makes no document. Accepted, not landed |
