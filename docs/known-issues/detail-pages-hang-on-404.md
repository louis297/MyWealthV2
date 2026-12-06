---
title: "Known issue — some Adviser Portal pages show Loading… for ever on a 404"
status: open
language: en
created: 2026-12-06
updated: 2026-12-06
related:
  - ../adviser-portal/frontend-conventions.md
  - ../adviser-portal/adviser-portal-dashboard.md
---

# Known issue: some Adviser Portal pages show "Loading…" for ever on a 404

**Status: open.** Found in manual testing on 2026-12-06. The API is right (404 for another Tenant's id); only the page is wrong.

## Problem

Most detail pages of the Adviser Portal show "Not found" when their read returns 404. The pages below have no such branch: while there is no data they show "Loading…", and a 404 never brings data.

Confirmed, detail pages:

| Page | File |
| --- | --- |
| Order detail | `src/AdviserPortal/src/features/orders/OrderDetailPage.tsx` |
| Rebalance detail | `src/AdviserPortal/src/features/rebalances/RebalanceDetailPage.tsx` |
| Trade settlement detail | `src/AdviserPortal/src/features/tradeSettlements/TradeSettlementDetailPage.tsx` |

Not yet checked, pages that read an Account by the id in their route and also have no "Not found" branch: `PlaceOrderPage`, `WithdrawPage`, `CloseAccountPage`, `TransferSecuritiesPage`.

## Symptoms

| Symptom | Cause |
| --- | --- |
| Opening an order, rebalance or trade settlement of another Tenant by its URL shows "Loading…" and never changes | The page waits for data that a 404 does not bring |
| The browser's network panel shows 404 for the read | The API is correct |

## Workaround

Check the status code in the browser's network panel.

## Decided fix

Decided on 2026-12-06: each page above shows "Not found" on a 404, as the other detail pages do (for example `CustomerDetailPage`, `WithdrawalDetailPage`). A 404 is not shown as 403 (frontend-conventions). Each page gets a portal test for the 404, written red first. The four Account pages are checked when the fix is built and fixed the same way if they hang.
