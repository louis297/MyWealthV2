---
title: "Known issue — a fill in another currency stores no FX detail"
status: open
language: en
created: 2026-12-11
updated: 2026-12-11
related:
  - ../features/orders.md
  - ../features/trade-confirmation.md
  - ../features/cross-currency-trades.md
  - ../roadmaps/reports-roadmap.md
---

# Known issue: a fill in another currency stores no FX detail

**Status: open.** Found by [trade-confirmation.md](../features/trade-confirmation.md) ("Found while building") on 2026-12-09. The ledger amounts are right; only the rate they were made with is not kept. No fix is decided.

## Problem

A sell order of an Instrument quoted in another currency than its Account is converted at the reference rate of the day the fill is booked (orders R34). `PostOrderFills.PostAsync` (`src/Application/Broker/PostOrderFills.cs`) works out the rate and the amounts with it, then calls `Transaction.PostSell` (and `PostBuy`) with `appliedRate: null`. So the Transaction of the fill has no `TransactionFxDetail`, and the rate is in no row.

Only a sell can be in another currency today: a buy order needs an Instrument quoted in the Account's currency (orders R9).

What it changes:

- The trade confirmation prints the rate of a fill when the fill has an FX detail (trade-confirmation R21). No fill has one, so a confirmation of such a sale shows the price in the Instrument's currency and the amounts in the Account's currency, with no rate between them.
- A person who reads the Transaction later cannot see the rate it was booked at, only work it back from the amounts.

## Symptoms

| Symptom | Cause |
| --- | --- |
| A confirmation of a sale of a USD Instrument on an NZD account has no line with a rate | The fill's Transaction has no FX detail |
| `TransactionFxDetails` has no row for the Transaction of such a fill | `appliedRate` is `null` |

## Workaround

None. The rate is the stored reference rate of the quote currency to the Account's currency for the day the fill was booked.

## Fix (not decided)

Pass the applied rate of the fill to `PostSell` and `PostBuy`, so that the Transaction stores its FX detail as a sale entered by hand does. A functional test of a converted fill comes first (red). Fills already posted keep no rate.
