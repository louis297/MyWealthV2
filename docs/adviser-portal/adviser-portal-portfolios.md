---
title: Adviser Portal — Portfolios
status: accepted
language: en
created: 2026-11-02
updated: 2026-12-25
related:
  - README.md
  - frontend-conventions.md
  - frontend-implementation-notes.md
  - adviser-portal.md
  - adviser-portal-dashboard.md
  - ../features/portfolios.md
  - ../features/accounts.md
  - ../features/holdings.md
  - ../features/bff-adviser-portal.md
  - ../features/custody-modes.md
  - ../features/rebalances.md
  - adviser-portal-page-structure.md
  - ../features/portfolio-purpose.md
  - ../features/risk-profiles.md
---

# Adviser Portal — Portfolios

Phase 2 portal cut for model portfolios. Consumes the landed portfolios feature (`docs/features/portfolios.md`, master @ 4e6f4dc). Backend contracts live in the Feature Spec. This file owns routes, page scope, and behavioural acceptance for the Adviser Portal.

**Status is `accepted`.**

This file states the page contract as it is today. "History" at the end lists what changed here, by date.

Backend prerequisites (landed):

- Portfolios: `GET /portfolios`, `GET /portfolios/{id}`, `POST /portfolios`, `PUT /portfolios/{id}`, `POST /portfolios/{id}/disable`, `POST /portfolios/{id}/rebalance`.
- Assignment: `POST /accounts/{id}/portfolio`, `DELETE /accounts/{id}/portfolio` (unassign), `GET /accounts/{id}/portfolio`.
- Manual rebalance: `POST /accounts/{id}/rebalance`.
- Policies: `portfolios.read` / `portfolios.manage`; assignment and rebalance reuse `transactions.create` + account visibility.
- Script `0023_portfolios.sql`. Full Rebalance semantics. Assigned-account trade lock (R18).

Backend change that no page of this spec uses yet ([advice-assignments.md](../features/advice-assignments.md); accepted and landed 2026-12-23): `POST /accounts/{id}/portfolio` takes two optional fields, `recommendationId` and `adviceNote`, which the Assign control does not send, so an assignment made here has no advice link. In a Tenant whose setting `advice.assignmentNeedsAdvice` is `true` the assign answers 400 `advice_required`, and the control shows the server's detail, as P13 says of every 400. The choice of a recommendation in the control, the advice link and the history on the account page come with the portal spec of the advice pages (advice roadmap AD6).

Backend prerequisites of what a portfolio is for ([portfolio-purpose.md](../features/portfolio-purpose.md); accepted and landed 2026-12-23): `PUT /portfolios/{id}/purpose`; the purpose on `POST /portfolios`; `description`, `objective`, `suitedProfiles`, `purposeStatedAt` and `assetMix` on the portfolio item, and `assetCategories` on each line. The form of a purpose also reads `GET /tenants/{tenantId}/risk-questionnaire` ([risk-profiles.md](../features/risk-profiles.md) R14), which is landed.

Session remains the BFF cookie. All API calls go through `/api`. The BFF proxies `/portfolios` and `/rebalances` ([bff-adviser-portal.md](../features/bff-adviser-portal.md) §8.3).

---

## Current slice

**In**

- Portfolios list (`/portfolios`) for TenantAdmin and Adviser.
- Create portfolio (name, base currency, target lines, optional settings).
- Edit portfolio (weights, name, settings). Weight change on an Active portfolio enqueues async rebalance for every currently Active assignment (202).
- Disable portfolio (`POST /portfolios/{id}/disable`). Unassigns every Active assignment; no automatic trades.
- Assign portfolio to an Open Brokerage or Other account from the account detail. Synchronous Full Rebalance.
- Unassign from the account detail. No automatic trades.
- Manual rebalance for a single account (`POST /accounts/{id}/rebalance`) and bulk rebalance from the portfolio detail (`POST /portfolios/{id}/rebalance`).
- Display of last rebalance status and message on assigned accounts.
- Assigned-account trade lock surfaced in the UI: manual security trade buttons disabled or blocked while an Active assignment exists.
- What a portfolio is for and its asset mix on the page of a portfolio, a form for the purpose, the purpose on the create form, and a list column ("What a portfolio is for" below; accepted and landed 2026-12-23).

**Out**

- Customer Portal pages.
- SystemAdmin portfolios screens (Scalar only).
- Rebalance preview / what-if trade list (no backend query).
- Scheduled or drift-triggered automatic rebalance.
- Partial / overlay rebalance.
- Multiple Active portfolios per account.
- Fees, tax lots, performance attribution.
- Instrument typeahead (existing list search is enough).
- Detailed empty/error state matrices (later).

---

## Routes

| Route | Who | Purpose |
| --- | --- | --- |
| `/portfolios` | TenantAdmin, Adviser | List of portfolios. Create button. |
| `/portfolios/new` | TenantAdmin, Adviser | Create form. |
| `/portfolios/:id` | TenantAdmin, Adviser | The page of a portfolio, which is read ([adviser-portal-page-structure.md](adviser-portal-page-structure.md) PS31): the base currency, the status, the target lines as a table (Instrument, Weight), the Instrument cell being the `symbol` of the line ([names-not-ids](../fixes/names-not-ids.md) S2; the page does not read `GET /instruments` for it). Assigned accounts with last rebalance status. Bulk rebalance. Edit and Disable in the heading. |
| `/portfolios/:id/edit` | TenantAdmin, Adviser | The form of the name and the target lines. It returns to `/portfolios/:id`. |
| `/portfolios/:id/purpose` | TenantAdmin, Adviser | The form of what the portfolio is for (P23; accepted and landed 2026-12-23). It returns to `/portfolios/:id`. |
| Account detail (existing) | TenantAdmin, Adviser | Assign / Unassign / Manual rebalance. Current assignment summary. Trade lock indicator. |

No new top-level routes beyond the portfolios list and detail. Assignment and single-account rebalance live on the existing account detail.

---

## Session

Unchanged. BFF cookie. Missing / dead session → authorize flow. Wrong role → `/forbidden`.

---

## Acceptance (P)

| ID | Behaviour |
| --- | --- |
| P1 | TenantAdmin / Adviser open `/portfolios` and see the list from `GET /portfolios`. Adviser sees only portfolios in the current tenant. |
| P2 | Create form posts `POST /portfolios`. Base currency is required and immutable after create. Lines must sum to 100.00. Optional settings (drift, minimum trade, cash residual) accept the Feature Spec defaults when omitted. |
| P3 | "Edit" on `/portfolios/:id` opens the edit form at `/portfolios/:id/edit` (page structure PS31), which loads `GET /portfolios/{id}` and posts `PUT /portfolios/{id}`. `/portfolios/:id` itself shows the name and the target lines and has no field. The editor can add a line and remove a line while more than one line remains. Changing weights or lines on a portfolio that has Active assignments returns 202 and enqueues rebalance for every assignment. Unchanged weights or no assignments return 204. |
| P4 | Disable button calls `POST /portfolios/{id}/disable`. All Active assignments are removed. Existing holdings are left untouched. The portfolio no longer appears as assignable. |
| P5 | On an Open Custodial account with no Active assignment, the Assign control is present (P13), in the section Portfolio of the tab Settings of the account page (page structure PS15). Selecting a portfolio calls `POST /accounts/{id}/portfolio`; the outcome is shown as P14 says. While an Active assignment exists, the portfolio dropdown and Assign button are hidden. An External account of any type and a Closed account do not offer the control. |
| P6 | Unassign calls the unassign endpoint. The assignment is marked Removed. No trades are written. The portfolio dropdown and Assign button return. Manual security trade buttons become available again. |
| P7 | An assigned account shows, in the section Portfolio of the tab Settings (page structure PS15), its `rebalance` status line with a link (P17, P20), or "No rebalance yet." The tab Holdings names the portfolio the account follows, with a link to that tab (PS12). It offers Rebalance, which calls `POST /accounts/{id}/rebalance` (P14), including after cash arrives or leaves. |
| P8 | Bulk rebalance on the portfolio detail calls `POST /portfolios/{id}/rebalance` and returns 202; the page says "Proposals queued." The 202 lists only accounts in the Adviser's Book. The assigned accounts table shows each account's `rebalance` status with a link (P20). |
| P9 | While an account has an Active assignment, only its rebalance trades it: Place order and Transfer securities are disabled with "This account follows a portfolio." ([adviser-portal-dashboard](adviser-portal-dashboard.md) D69, D86). Transfer, Convert, Withdraw and Adjust stay available. |
| P10 | Cross-tenant or unknown id returns 404. Customer never receives a session on this portal. |
| P11 | All calls go through the BFF `/api` prefix. No SPA token storage. |

---

### Shared portfolio message

Field rules: [portfolios.md](../features/portfolios.md). Backend rules: PB1–PB8 in its §4.1. `problemCode` lives in `src/AdviserPortal/src/shared/api/problem.ts` and is used by `PortfolioDetailPage`; `updatePortfolio` and `disablePortfolio` invalidate the portfolio cache only on success, so a refused call does not reload.

| ID | Behaviour |
| --- | --- |
| P12 | The portfolio page (for Disable) and its edit form (for the `PUT`) branch on the problem `code` of a 409 from `PUT /portfolios/{id}` and `POST /portfolios/{id}/disable` ([../api-design.md](../api-design.md) §4.2 C2, C8), not on the status alone. `stale_row_version`: today's behaviour ("This row changed. Reload and try again." notice and refetch). `portfolio_shared`, or any other code: show the server `detail` as a message, do not refetch, and keep the Adviser's edits (§4.2 C7). |

The edit page lists only the accounts the Adviser can see, so the weight-change confirmation copy holds. The Disable button and the edit form stay visible to an Adviser; the portal does not try to predict PB3 / PB4, because it cannot see accounts outside the Book.

**Implementation note.** Read the code with one shared helper in `src/AdviserPortal/src/shared/api` (for example `problemCode(error): string | undefined`), so the next page that must branch on `code` reuses it. Do not compare `data.code` inline in each page. Other pages keep branching on `status === 409` until their routes gain a second 409 code (§4.2 C8).

**Tests.** `PortfolioDetailPage.test.tsx`: a `portfolio_shared` 409 on save and on disable shows the server detail and no conflict notice, and the form keeps its edits; a `stale_row_version` 409 still shows the conflict notice and refetches; a 409 with an unknown code shows the server detail. A unit test for the shared helper.

---

### Custody modes

Field rules: [custody-modes](../features/custody-modes.md). Backend rules: custody-modes R14–R17 and portfolios R4.

| ID | Behaviour |
| --- | --- |
| P13 | The Assign control is offered on an Open **Custodial** account with no Active assignment. An External account of any type, and a Closed account, do not offer it. If the call still returns 400 `account_not_eligible`, the page shows the server message. |

- An External account that had an Active assignment before script `0032` shows no assignment afterwards. `GET /accounts/{id}/portfolio` answers as for any account without one. Its holdings stay, and its manual trade buttons are available again.

**Tests.** The account page offers the Assign control on a Custodial account and not on an External Brokerage or Other account. The other portfolio tests use a Custodial account.

---

### Rebalance through orders

Field rules: [rebalances](../features/rebalances.md). The BFF proxies `/rebalances` ([bff-adviser-portal.md](../features/bff-adviser-portal.md) §8.3). Calls: `POST /accounts/{id}/rebalance`, `POST /accounts/{id}/portfolio`, `GET /accounts/{id}/portfolio` (`rebalance`), `GET /rebalances`, `GET /rebalances/{id}`, `POST /rebalances/{id}/confirm`, `POST /rebalances/{id}/cancel`, and the existing order reads.

| ID | Behaviour |
| --- | --- |
| P14 | On an assigned account, "Rebalance" (P7) calls `POST /accounts/{id}/rebalance`. `Proposed` opens `/rebalances/:id`; `NoChange` shows "Nothing to trade. The account is in line with its portfolio."; a 400 shows the server message. Assign (P5, P13) does the same after `POST /accounts/{id}/portfolio`. |
| P15 | `/rebalances/:id` of a `Proposed` rebalance: the account, the portfolio, "Proposed <time> by <name>" ("by the platform" for `null`) and the lines as a table: Instrument, Holding, Now %, Target %, Trade ("Sell 40", "Buy 59.4", "—"), About (the estimated gross), Fee. Under it: "Sales are placed first. Purchases are placed when the sales are filled and are worked out again from the cash then, so the quantities bought may differ. The broker fills at the market price." Buttons Confirm and Cancel. An expired proposal shows "This proposal has expired." and offers "Propose again" (P14) in place of Confirm. |
| P16 | Confirm posts `POST /rebalances/{id}/confirm`. A 400 shows its message; a 409 reloads with "This rebalance has changed." After 204 the page shows the status and the orders by wave: Wave, Side, Instrument, Quantity, Filled, Status (labels of D71), each linked to `/orders/:id`. Manual refresh only. |
| P17 | Status labels: Proposed "Waiting for confirmation", Selling "Selling", Buying "Buying", Completed "Completed", Incomplete "Ended early", Cancelled "Cancelled" (with "replaced by a newer proposal" for `Superseded` and "the portfolio was unassigned" for `Unassigned`), NoChange "Nothing to trade", Failed "Could not be planned". `Incomplete` and `Failed` show `failure.message`. A rebalance with a cancel request shows "Cancelling"; one with `followUp` shows "A new proposal follows when this one ends." |
| P18 | Cancel on an open rebalance: a dialog with an optional note and, for one in progress, "Orders the broker has already filled stay." Posts `POST /rebalances/{id}/cancel`. |
| P19 | Nav item "Rebalances" (`/rebalances`) for TenantAdmin and Adviser: Proposed, Customer, Account, Portfolio, Status, Started by (the trigger: Assign "Assignment", Account "Request", Portfolio "Portfolio change", FollowUp "Follow-up"). Status filter, default "Open"; options Open, Waiting for confirmation, Ended early, All. |
| P20 | `/portfolios/:id`: the assigned accounts table (P7, P8) shows each account's `rebalance` status with a link, in place of the last rebalance status. The weight-change confirmation reads "This will propose a rebalance for every account assigned to this portfolio. Nothing is traded until each proposal is confirmed. Continue?" A "Confirm proposals" button lists the `Proposed` rebalances of the portfolio from `GET /rebalances?portfolioId=&status=Proposed`, and after a dialog ("Confirm <n> proposals?") calls confirm for each in turn and shows how many were confirmed and each refusal. The account page (P7) shows the same status line and links. |

**Tests.** As rebalances §10, Adviser Portal row: P14 the three outcomes; P15 the table, the sentence, the expired state; P16 confirm and the orders by wave; P17 labels; P18 cancel; P19 list and filter; P20 the portfolio page, the new confirmation copy and "Confirm proposals".

---

### Page structure

By [adviser-portal-page-structure.md](adviser-portal-page-structure.md) (PS12, PS15, PS31): the page of a portfolio is read, and its form is at `/portfolios/:id/edit`, as a Customer, an Adviser and a fee schedule have a page and a form; on the account page the Portfolio block (Assign, Unassign, Rebalance and the status line) is a section of the tab Settings, and the Target column stays in the holdings table of the tab Holdings. No call and no sentence changes.

### Page pass

The status of a portfolio, "Active" or "Inactive", is a status badge on the portfolios list and the portfolio page, with the tone of [adviser-portal-page-pass.md](adviser-portal-page-pass.md), "Tones" (PP3). The status of a rebalance and of an order of its waves has the tone of that file too. The words do not change.

---

### What a portfolio is for

Accepted and landed 2026-12-23. Field rules: [portfolio-purpose.md](../features/portfolio-purpose.md) §4.3 to §4.5, §8. Calls: `GET /portfolios/{id}`, `PUT /portfolios/{id}/purpose`, `POST /portfolios`, and `GET /tenants/{tenantId}/risk-questionnaire` for the Tenant of the signed-in person. The BFF proxies all of them ([bff-adviser-portal.md](../features/bff-adviser-portal.md) §8.3). No page says that a portfolio is suitable for a Customer (portfolio-purpose R34).

| ID | Behaviour |
| --- | --- |
| P21 | `/portfolios/:id` shows a block "What it is for" above the target lines: "Description", "Investment objective" and "Suits risk profiles", each with its value or "Not stated". The suited profiles are the names in the order of the item. A name with `onList` `false` is followed by "(no longer on the firm's list)". Under the block: "Stated <time> by <name>", "Stated <time>" when `purposeStatedBy` is `null`, or nothing while `purposeStatedAt` is `null` (accepted and landed 2026-12-25). |
| P22 | `/portfolios/:id` shows a block "Asset mix": a table Category, Share, with one line for each category of `assetMix` under the labels of [back-office-instruments.md](../backoffice/back-office-instruments.md) BO-I14 ("Other" for the last), and a line "Not categorised" when that share is above 0. Under it "Growth assets: <share>%", or, while `growthShare` is `null`, "Growth assets: not known. Some instruments have no asset category." and under that "Growth assets are equities and property. The shares are of the target weights, not of what an account holds." The target lines table gains the column "Asset category", as BO-I16 words it. A share is shown with up to 2 decimals. |
| P23 | "Edit what it is for" in the block of P21 opens the form `/portfolios/:id/purpose`: "Description" and "Investment objective" as text areas, and "Suits risk profiles" as one checkbox for each risk profile of the firm, in the order of the firm's list, with the description of the profile under its name. A name the portfolio holds that is off the list is shown as text with "(no longer on the firm's list; it is removed when you save)" and is not sent. "Save" sends `PUT /portfolios/{id}/purpose` with the `rowVersion` of the loaded item and returns to `/portfolios/:id`. There is no confirmation dialog: nothing is traded. Under the checkboxes: "This is your firm's statement about the portfolio. It changes no account and proposes no rebalance." Under the description: "A customer reads the description and the objective when this portfolio is recommended to them." ([customer-portal-advice.md](../customer-portal/customer-portal-advice.md); accepted and landed 2026-12-23) |
| P24 | A 409 of the save is handled as P12 says: `stale_row_version` shows the conflict notice and refetches; `portfolio_shared`, or any other code, shows the server `detail` and keeps what was typed. A 400 is shown at its field. |
| P25 | The create form `/portfolios/new` gains the three fields of P23, all optional, and sends them with `POST /portfolios`. The form `/portfolios/:id/edit` does not change and sends none of them. |
| P26 | The list `/portfolios` gains the column "Suits": the names that are on the list, joined by commas, or "Not stated". The Assign control of the account page does not change. |

**Tests.** The two blocks with their "Not stated" and "not known" states; a name off the list; the form sends `PUT …/purpose` and no name that is off the list; the two 409s; the create form sends the three fields and the edit form none; the list column.

### The advice of an assignment

By [adviser-portal-advice-records.md](adviser-portal-advice-records.md) ("The advice of an assignment", AR17 to AR20; accepted and landed 2026-12-23). Field rules: [advice-assignments.md](../features/advice-assignments.md).

| ID | Behaviour |
| --- | --- |
| P27 | The Assign control (P5, P13) has, under the portfolio select, the field "Advice it follows": the recommendations of the Customer's given advice records in force that are for this account or for a new account, and "No advice" with an optional reason. A record that has a recommendation for this account offers that one alone ([adviser-portal-advice-records.md](adviser-portal-advice-records.md) AR17). With nothing chosen the assign sends `portfolioId` alone, as before. |
| P28 | While the Tenant's `advice.assignmentNeedsAdvice` is `true`, the control says what the firm asks for, does not offer "No advice", and disables Assign until a recommendation is chosen. A 400 `advice_required` shows the server's detail. |
| P29 | An assigned account shows the advice link of its assignment in words, with the advice record as a link, the Customer's decision, the note and who named it. "Link advice" names a recommendation or a note for the Active assignment and trades nothing. |
| P30 | "Earlier assignments", folded shut, lists every assignment the account had: the portfolio, who assigned it and when, how it ended, and its advice link. |

## Tests

Portal tests assert routes, role visibility, that create/edit/assign/unassign/rebalance call the correct endpoints, and that the trade lock is enforced in the UI. Do not re-prove Full Rebalance math or isolation rules here.

---

## Still open

None. Decisions recorded below.

---

## Locked decisions (2026-11-03)

- **Weights table / pie chart**: first version is a simple editable table (instrument + weight %). The edit form has Add line and Remove line. Remove line is hidden when only one line remains. A basic pie chart is optional and can be adjusted later. No advanced layout required in this cut.
- **Assign controls**: while an Active assignment exists, hide the portfolio dropdown and Assign button. They return after Unassign.
- **Account rebalance**: an assigned account shows Rebalance. It calls `POST /accounts/{id}/rebalance` so a later cash transfer can be invested. A `Failed` rebalance is retried with the same button.
- **Confirmation before weight change**: a simple confirmation dialog. Copy: "This will propose a rebalance for every account assigned to this portfolio. Nothing is traded until each proposal is confirmed. Continue?" After a 202 the page says "Proposals queued." Confirm proceeds; Cancel aborts.
- **202 job progress**: manual page refresh only. Same pattern as report generation. No polling or progress bar in this cut.
- **Current vs target on account detail**: show both. Prefer a side-by-side table (Current | Target) on the account holdings section when an Active assignment exists. Stack vertically on narrow screens. A target line the account does not hold reads its symbol and name from the line (`symbol`, `name`), so a disabled instrument is named ([names-not-ids](../fixes/names-not-ids.md)).
- **BFF allow-list**: `/portfolios` and `/rebalances` ([bff-adviser-portal.md](../features/bff-adviser-portal.md) §8.3).
- **Empty states and validation wording**: see the short list below. Use these exact strings for the first version.

### Empty states and validation messages

| Situation | Message |
| --- | --- |
| Portfolios list empty | No portfolios yet. Create one to get started. |
| Portfolio has no assigned accounts | No accounts are assigned to this portfolio. |
| Weights do not sum to 100.00 | Weights must total 100.00. |
| A weight is ≤ 0 or > 100 | Each weight must be greater than 0 and no more than 100. |
| Instrument missing or inactive | Choose an active instrument. |
| Assign on ineligible account | Only open Custodial accounts can be assigned a portfolio. |
| Rebalance failed (generic) | Rebalance failed. Check the message and try again. |
| No rebalance yet | No rebalance yet. |

Backend error codes (missing price, missing FX, insufficient cash) are shown as the server message. Do not rewrite them.

---

## History

What changed in this file after it was accepted. Each row is a section above. The text of each change is in git (`git log -p -- docs/adviser-portal/adviser-portal-portfolios.md`).

| Date | With | Section |
| --- | --- | --- |
| 2026-11-13 | [portfolios.md](../features/portfolios.md) | Shared portfolio message |
| 2026-11-17 | [custody-modes](../features/custody-modes.md) | Custody modes |
| 2026-11-23 | [rebalances](../features/rebalances.md) | Rebalance through orders |
| 2026-11-26 | — | The amendments became the sections above. No behaviour changed |
| 2026-12-03 | [adviser-portal-page-pass](adviser-portal-page-pass.md) | Page pass: the status of a portfolio is a status badge with its tone |
| 2026-12-04 | [adviser-portal-page-structure](adviser-portal-page-structure.md) | Routes, P3, P5, P7, P12, Page structure: the portfolio page is read, with its form at `/portfolios/:id/edit`; the Portfolio block of the account page is on the tab Settings |
| 2026-12-04 | [names-not-ids](../fixes/names-not-ids.md) | Routes: the Instrument cell of `/portfolios/:id` is the line's symbol. Layout, current vs target: a target line not held is named from the line |
| 2026-12-23 | [portfolio-purpose.md](../features/portfolio-purpose.md) | Backend prerequisites, Current slice, Routes, What a portfolio is for (P21 to P26). Accepted, not landed |
| 2026-12-23 | [portfolio-purpose.md](../features/portfolio-purpose.md) | The row above landed as written. No rule changed |
| 2026-12-23 | [advice-assignments.md](../features/advice-assignments.md) | Backend prerequisites: the assign takes two optional fields and may answer `advice_required`. No page rule changed. Accepted, not landed |
| 2026-12-23 | [adviser-portal-advice-records.md](adviser-portal-advice-records.md), [customer-portal-advice.md](../customer-portal/customer-portal-advice.md) | The advice of an assignment (P27 to P30): the choice of advice in the Assign control, the Tenant's setting, the advice link, "Link advice" and the earlier assignments. P23: a sentence that a Customer reads the description. Accepted, not landed |
| 2026-12-23 | [advice-assignments.md](../features/advice-assignments.md) | The backend of the row above landed. No page rule changed |
| 2026-12-23 | [adviser-portal-advice-records.md](adviser-portal-advice-records.md) | P27 to P30 landed. The sentence of P23 waits for the cut of the Customer Portal |
| 2026-12-23 | [customer-portal-advice.md](../customer-portal/customer-portal-advice.md) | P23: the sentence under the description landed, on the create form too (P25) |
| 2026-12-24 | [advice-assignments.md](../features/advice-assignments.md) R6 | P27: a record that has a recommendation for the account offers that one alone. Accepted and landed |
| 2026-12-25 | [portfolio-purpose.md](../features/portfolio-purpose.md) R20 | P21: who stated what the portfolio is for. Accepted and landed |
