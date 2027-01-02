---
title: Adviser Portal — Dashboard and ledger pages
status: accepted
language: en
created: 2026-10-12
updated: 2027-01-02
related:
  - adviser-portal-due-diligence.md
  - ../features/trade-confirmation.md
  - ../features/client-money-accounts.md
  - adviser-portal-advisory-fees.md
  - adviser-portal-visual-language.md
  - adviser-portal-nav-groups.md
  - adviser-portal-dashboard-work-first.md
  - adviser-portal-dashboard-net-worth-parts.md
  - adviser-portal-accounts-list.md
  - adviser-portal-place-order.md
  - adviser-portal-page-pass.md
  - adviser-portal-page-structure.md
  - adviser-portal-performance.md
  - README.md
  - frontend-conventions.md
  - frontend-implementation-notes.md
  - adviser-portal.md
  - ../function-plan.md
  - ../features/net-worth.md
  - ../features/accounts.md
  - ../features/account-custody-mode.md
  - ../features/holdings.md
  - ../features/posting.md
  - ../features/instruments.md
  - ../features/buy-sell.md
  - ../features/split.md
  - ../features/bff-adviser-portal.md
  - ../adr/0003-react-redux-typescript-vite-tailwind-frontend.md
  - ../features/custody-modes.md
  - ../features/tenant-custody-modes.md
  - ../features/external-caller-numbers.md
  - ../features/custody-mode-grouping.md
  - ../features/transaction-source.md
  - ../features/deposit-matching.md
  - ../features/valuation-history.md
  - ../features/withdrawals.md
  - ../features/bank-returns.md
  - ../features/bank-reconciliation.md
  - ../features/account-closure.md
  - ../features/interest-run.md
  - ../features/trade-settlement.md
  - ../features/rebalances.md
  - ../features/migration-batches.md
  - ../features/in-kind-transfers.md
  - ../features/dividends.md
  - ../features/adjustment-review.md
  - ../features/transaction-create-routes.md
---

# Adviser Portal — Dashboard and ledger pages

Adviser Portal page contract for the Dashboard, the ledger pages and every page of the Custodial flows. Backend contracts live in Feature Specs. This file owns routes, page scope, and acceptance.

This file states the page contract as it is today. "History" at the end lists what changed here, by date.

**Status is `accepted`.** Implementation follows this file. Construction detail lives in [frontend-implementation-notes.md](frontend-implementation-notes.md).

Backend prerequisites (landed):

- Net-worth: `GET /net-worth`, `GET /users/customers/{id}/net-worth` (`af422c2`). BFF prefix `/net-worth` is allowed.
- Accounts, holdings, instruments (Phase 2 slices already landed).
- Transactions: one create route per type under `/transactions` (`transfer-in`, `transfer-out`, `interest`, `buy`, `sell`, `stock-in`, `stock-out`, `split`, `bonus`, `scrip`, `opening`, `opening-holdings`, `close-out`; [transaction-create-routes](../features/transaction-create-routes.md), D116), `POST /transactions/{id}/reverse`, list / get. Policies `transactions.create` / `transactions.read`. Idempotency-Key required on create and reverse.

Session remains the BFF cookie. All API calls go through `/api`. Do not re-introduce SPA token storage or `/callback`.

---

## Current slice

**In**

- Dashboard as the new default home (replaces `/customers` as the landing page for TenantAdmin / Adviser).
- Per-currency net-worth totals and the three breakdowns from `GET /net-worth`.
- Customer list with net-worth summary (click-through to the customer detail). The detail shows the person and that customer's accounts. Firm breakdowns stay on the dashboard.
- Accounts list / detail (read-only first; open / close deferred or minimal).
- Holdings list on an account (`GET /accounts/{id}/holdings`).
- Activity / transactions list (filter by account or customer; reuse existing posting reads).
- Instrument picker on write forms (calls existing `GET /instruments?enabledOnly=true`, optionally with the existing `search` query). Simple select or basic list. No typeahead, no min-character trigger, no dedicated search endpoint.
- Write forms that follow the account's custody mode (D18). On an External account: Buy / Sell with the caller's price (D22), StockIn / StockOut, Split / Bonus / Scrip, the cash types, transfer and conversion. On a Custodial account: transfer, conversion, and the request pages of each flow (withdrawal, order, transfer of securities, adjustment, account closure).
- Reverse on a posted transaction (`POST /transactions/{id}/reverse`). Original stays (economic legs); opposite legs posted. The original receives `reversedByTransactionId`. One reverse per original. Idempotency-Key required. Hide the Reverse button when `reversedByTransactionId` is not null or `type` is `Reversal`.
- Account open / close (reuse existing account endpoints; close still requires cash zero and no holdings).

**Out**

- Historical comparison, “vs yesterday”. The charts and the folded total are [Valuation history](#valuation-history).
- Credit / Property as selectable account types.
- Instruments catalog pages (list / create / rename / disable). Firm-wide master data stays on Scalar (SystemAdmin / TenantAdmin) or a later Back Office client. Adviser Portal only consumes the catalog as a picker.
- Typeahead instrument search (input 2–3 characters then backend search + candidates). Reuses the existing list `search` query if needed later; may add a small dedicated endpoint or ranking rules. Defer as an independent small feature.
- SystemAdmin ledger screens (Scalar remains the back-office surface).
- Customer Portal.
- Daily snapshots (stored by the valuation run; shown in [Valuation history](#valuation-history)).
- Lots, realized-gain reports, multi-instrument tickets.
- Hand-edited holding quantity or cost outside the accepted write types.

---

## Routes

| Path | Who | Behaviour |
| --- | --- | --- |
| `/` | TenantAdmin, Adviser | Redirect to `/dashboard`. SystemAdmin still does not land on a workspace (C4 from Phase 1). |
| `/dashboard` | TenantAdmin, Adviser | Firm / adviser net-worth. Its parts, in the order of [adviser-portal-dashboard-work-first.md](adviser-portal-dashboard-work-first.md) "Layout": "Waiting for someone" for a TenantAdmin, the net worth card, the chart of funds under management, By currency, then By customer and Top holdings, and By account type ([adviser-portal-dashboard-net-worth-parts.md](adviser-portal-dashboard-net-worth-parts.md) "Layout"). The net worth card holds the two figures per custody mode. |
| `/customers/:id` | Same as Phase 1 | The customer page, in page tabs under the header of the Customer ([adviser-portal-page-structure.md](adviser-portal-page-structure.md) PS16–PS18). This route is the tab Accounts: that customer's accounts, with New account. No firm net-worth breakdowns. |
| `/customers/:id/performance`, `/customers/:id/tax`, `/customers/:id/bank-accounts`, `/customers/:id/reports` | as `/customers/:id` | The tabs Performance ([adviser-portal-performance.md](adviser-portal-performance.md) RT14–RT17), Tax details (D58), Bank accounts (D40) and Reports ([adviser-portal-reports.md](adviser-portal-reports.md)) |
| `/customers/:id/due-diligence`, and under it `/edit`, `/documents/new`, `/documents/:documentId`, `/verifications/new` and `/submissions/:number` | as `/customers/:id` | The tab Due diligence, its forms and its pages ([adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) DD1–DD22; accepted 2026-12-14, landed 2026-12-14) |
| `/customers/:id/accounts/new` | TenantAdmin, Adviser | New account for that customer. `POST /accounts` with `customerId`, name, type, and currency. Omit `tenantId`. |
| `/accounts` | TenantAdmin, Adviser (assigned) | List of accounts the caller can see, with the Customer of each row, a search and the filters Type, Custody, Status and "Unpaid advisory fee" kept in the address; it opens on the Open accounts ([adviser-portal-accounts-list.md](adviser-portal-accounts-list.md) AL1–AL12). |
| `/accounts/:id` | Same | The account page, in page tabs under the header of the account ([adviser-portal-page-structure.md](adviser-portal-page-structure.md) PS9–PS15): Overview (this route), Holdings (`/accounts/:id/holdings`), Activity (`/accounts/:id/activity`), Valuation (`/accounts/:id/valuation`), and for a Custodial account Advisory fee (`/accounts/:id/advisory-fee`) and Settings (`/accounts/:id/settings`). Overview has the cash figures and, for a Custodial account, the section "Value and return" ([adviser-portal-performance.md](adviser-portal-performance.md) RT1–RT13), Holdings the holdings list, Activity every Transaction of the account with a pager, an Amount column with the cash leg on this account (negative on the source of a transfer, positive on the destination; when the account has a `Principal` and a `Fee` leg, the sum of both, [features/trade-fees.md](../features/trade-fees.md) R22), a rate line "1 NZD = 0.5912 USD (as of 2026-11-09)" under the amount when the item has `fx`, and Reverse. The actions are on the tab of what they change (page structure, "Actions"): Transfer and Convert on Overview, with "Cash in or out" on an External account; "New transaction" on Holdings and Activity of an External account; Close in the header. The "Booked at" cell of a Transaction booked on its outside date: [adviser-portal-outside-date.md](adviser-portal-outside-date.md) OD1–OD3. For a ComplianceOfficer the four tabs Overview, Holdings, Activity and Valuation, read only: no action, no notice of a closure, no open orders or adjustments in "In progress", no Target column ([adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) CO3, CO4; accepted 2026-12-18). |
| `/accounts/:id/holdings` | Same | Holdings projection for the account. |
| `/accounts/:id/transactions/new` | Same | Create form. The type selector picks the create route of the type and its body (D116–D118). Requires `Idempotency-Key`. |
| `/accounts/:id/transfer` | Same | Internal transfer form ([internal-transfers](../features/internal-transfers.md) §9). Step 1 Customer: defaults to the source Account's Customer; search box debounced 300 ms (`GET /users/customers?enabledOnly=true&search=`). Step 2 Account: `GET /accounts?customerId=&pageSize=100`; Closed, different-currency and source Accounts stay listed, greyed out with the reason. Positive amount, booked at, memo, reference. Review shows "Transfer 500.00 NZD from <account> (<customer>) to <account> (<customer>)" and a warning line when the Customers differ. Confirm posts `POST /transactions/transfer` with one `Idempotency-Key` per form open, then returns to the source account. |
| `/accounts/:id/convert` | Same | FX conversion form ([fx-conversions](../features/fx-conversions.md) §9). One step, no Customer picker: `GET /accounts?customerId=<source Customer>&pageSize=100`; Closed, same-currency and source Accounts stay listed, greyed out with the reason; when no Open Account of another currency exists the form says so. "I sell" / "I buy" toggle chooses which amount is typed; the field shows that currency. Live quote `POST /transactions/fx/quote` debounced 300 ms shows "1 NZD = 0.5912 USD (as of 2026-11-09)" and the computed amount; a quote error is shown and blocks Review. Review shows "Convert 845.74 NZD from <account> to 500.00 USD in <account> at 1 NZD = 0.5912 USD (as of 2026-11-09)". Confirm posts `POST /transactions/fx` with the quoted `expectedRate` and one `Idempotency-Key` per form open. On 409 for `expectedRate` the form shows the message, fetches a new quote and asks for Review again. |
| `/transactions` | Same | Activity list. Optional `accountId` / `customerId` filters, each chosen by name in a field with a list under it ([names-not-ids](../fixes/names-not-ids.md), "The filters of the Transactions list"). Account and Customer columns list every visible leg account and its Customer, each a link whose text is the leg's `accountName` or `customerName`; Cash lists each visible cash leg; Security reads `<symbol> <quantity> <cost>` per security leg ([leg-accounts](../features/leg-accounts.md) §8.1). Reverse action on a row, hidden when `reversedByTransactionId` is not null or `type` is `Reversal`. The "Booked at" cell of a Transaction booked on its outside date: [adviser-portal-outside-date.md](adviser-portal-outside-date.md) OD1–OD3. |
| `/transactions/:id` | Same | Read-only detail. The tables "Cash legs" and "Security legs" link the Account and the Customer of each leg by name; "Security legs" adds the Instrument, its symbol with its name under it. The Transaction's own id is the last item of the card, "Id" ([names-not-ids](../fixes/names-not-ids.md)). Reverse button is hidden when `reversedByTransactionId` is not null or `type` is `Reversal`. A "Booked at" line for every Transaction: [adviser-portal-outside-date.md](adviser-portal-outside-date.md) OD4, OD5. A ComplianceOfficer opens it read only: no Reverse, no trade documents, and a link to an order, a corporate action, a fee schedule or an advisory fee charge is text ([adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) CO5). |
| `/profile` | Unchanged | |
| `/customers`, `/advisers` | Unchanged | Still available; no longer the default home. |

Routes added by the Custodial flows. Each is described by its acceptance rows:

| Path | Who | Acceptance |
| --- | --- | --- |
| `/accounts/:id/adjust` | TenantAdmin | D28, D29, D102 |
| `/adjustments`, `/adjustments/:id` | TenantAdmin | D103, D104 |
| `/statement-lines`, `/statement-lines/:id` | TenantAdmin | D34–D37, D49, D50, D63, D78, D83, D98 |
| `/nominated-bank-accounts` | TenantAdmin | D42 |
| `/accounts/:id/withdraw` | TenantAdmin, Adviser | D45, D75 |
| `/withdrawals`, `/withdrawals/:id` | TenantAdmin, Adviser | D46, D47, D56 A ComplianceOfficer opens `/withdrawals/:id` only, with no action ([adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) CO5). |
| `/bank-reconciliations`, run page | TenantAdmin | D51, D63, D78, D84, D101 The tabs Accounts and History (`/bank-reconciliations/history`): page structure PS30. |
| `/accounts/:id/close` | TenantAdmin, Adviser | D53, D54, D62, D75, D93, D105 |
| `/interest/rates`, `/interest/runs` | TenantAdmin, Adviser; runs TenantAdmin | D59, D60. Two tabs, Rates and Runs, under the title "Interest" (page structure PS28) |
| `/corporate-actions`, `/corporate-actions/:id`, `/corporate-actions/new` | TenantAdmin, Adviser; writes TenantAdmin | D64–D67, D94–D97 |
| `/accounts/:id/order` | TenantAdmin, Adviser | D69, D70; the layout, the account column and the order in words are [adviser-portal-place-order.md](adviser-portal-place-order.md) PO1–PO18 |
| `/orders`, `/orders/:id` | TenantAdmin, Adviser | D71–D73, D77, D79 |
| `/trade-settlements`, `/trade-settlements/:id` | TenantAdmin | D76 |
| `/migration-batches`, `/migration-batches/new`, `/migration-batches/:id`, `/migration-batches/:id/edit` | TenantAdmin | D80–D83 |
| `/accounts/:id/transfer-securities` | TenantAdmin, Adviser | D86, D87 |
| `/transfers`, `/transfers/:id` | TenantAdmin, Adviser | D88, D89 A ComplianceOfficer opens `/transfers/:id` only, with no action ([adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) CO5). |
| `/custody-movements` | TenantAdmin | D90 |
| `/custodian-reconciliations`, `/custodian-reconciliations/:id` | TenantAdmin | D91, D92 The tabs Accounts and History (`/custodian-reconciliations/history`): page structure PS30. |
| `/rebalances`, `/rebalances/:id` | TenantAdmin, Adviser | [adviser-portal-portfolios.md](adviser-portal-portfolios.md) P14–P20 |
| `/period-close` | TenantAdmin | [adviser-portal-period-close.md](adviser-portal-period-close.md) CL1–CL9 |
| `/accounts/:id/valuation` | TenantAdmin, Adviser | [adviser-portal-valuation-of-a-day.md](adviser-portal-valuation-of-a-day.md) VD1–VD15. The tab Valuation of the account page (page structure PS14) |
| `/ledger-check` | TenantAdmin | [adviser-portal-ledger-check.md](adviser-portal-ledger-check.md) LC1–LC12 The tab Check; `/ledger-replays` is the tab Replay records (page structure PS29). |
| `/ledger-replays`, `/ledger-replays/:id` | TenantAdmin | [adviser-portal-ledger-check.md](adviser-portal-ledger-check.md) LC1, LC13–LC15 |
| `/accounts/:id/advisory-fee`, `/accounts/:id/advisory-fee/charges/:chargeId` | TenantAdmin, Adviser | [adviser-portal-advisory-fees.md](adviser-portal-advisory-fees.md) FA21–FA25. The first is the tab Advisory fee of the account page (page structure PS14) |
| `/fees/advisory-runs`, `/fees/advisory-runs/:id` | TenantAdmin | [adviser-portal-advisory-fees.md](adviser-portal-advisory-fees.md) FA15–FA17 A third tab of Fees (page structure PS27). |

TransferIn and TransferOut reuse `/accounts/:id/transactions/new`, which posts them to `/transactions/transfer-in` and `/transactions/transfer-out` (D116, D117). The route set does not change for external cash in and cash out. An internal transfer has its own page because its body names two Accounts.

---

## Session

Unchanged from the BFF cut. Probe is still `GET /api/users/me`. 401 does not refresh in the browser. Sign-out remains `POST /bff/logout`.

---

## Acceptance (D)

| ID | Behaviour |
| --- | --- |
| D1 | TenantAdmin / Adviser open `/` → land on `/dashboard`. SystemAdmin still has no Customers workspace. |
| D2 | Dashboard loads `GET /net-worth` and renders the table "By currency": for each currency Cash, Holdings and Net, its value in the reporting currency and its share of the total, the largest value first, and a total row ([adviser-portal-dashboard-work-first.md](adviser-portal-dashboard-work-first.md) WF9–WF13). There is no Assets column, and a Liabilities column only when a row has one. Closed accounts do not appear. |
| D3 | Breakdowns render: by customer, by account type and top holdings, each with its value in the reporting currency ([adviser-portal-dashboard-net-worth-parts.md](adviser-portal-dashboard-net-worth-parts.md) NP7–NP15). The top holdings are in the order sent: the largest value in the reporting currency first, the holdings that are not converted last, at most 10 ([net-worth-breakdown-fold](../features/net-worth-breakdown-fold.md) R10, R11). |
| D4 | By customer on the Dashboard shows a net-worth summary per customer: one value in the reporting currency with the amounts per currency under the name, the largest value first, the first 10 rows and "Show all" ([adviser-portal-dashboard-net-worth-parts.md](adviser-portal-dashboard-net-worth-parts.md) NP7–NP11); a click on the name navigates to `/customers/:id`. |
| D5 | `/customers/:id` shows the header of the Customer and, on its first tab, Accounts, that customer's accounts; the other tabs are those of [adviser-portal-page-structure.md](adviser-portal-page-structure.md) PS16: Due diligence, Performance, Tax details, Bank accounts and Reports. It does not render by customer, by account type, or top holdings. Unassigned / other-tenant customer id remains 404. |
| D6 | `/accounts` and `/accounts/:id` list and show cash balance + holdings: on the account page the cash figures are on the tab Overview and the holdings on the tab Holdings ([adviser-portal-page-structure.md](adviser-portal-page-structure.md) PS11, PS12), and its header names the Customer of the account, with a link (PS10). Adviser sees only assigned customers’ accounts. The columns, the filters, the address and the sentences with no row of `/accounts` are [adviser-portal-accounts-list.md](adviser-portal-accounts-list.md) AL1–AL12; its checkbox "Unpaid advisory fee" and the "Fee unpaid" line under the cash balance of a row that owes one are [adviser-portal-advisory-fees](adviser-portal-advisory-fees.md) FA29. |
| D7 | `/transactions` shows activity; filters by account or customer work with existing endpoints. Each filter is chosen by name: a search of Customers (`GET /users/customers?search=&pageSize=10`, the disabled ones too) or of Accounts (`GET /accounts?search=&pageSize=10`, with `customerId=` when a Customer is chosen), 300 ms after the last key; a row chosen puts its PublicId in the address, and the field shows the name. No id is written on the page ([names-not-ids](../fixes/names-not-ids.md)). |
| D8 | No React password page. All calls go through the BFF `/api` prefix. Customer still receives no session. |
| D9 | Missing / dead session → authorize flow. Wrong-role leftover → `/forbidden`. |
| D10 | Adviser posts a Buy on an Open External Brokerage account with the price it was executed at (D22), to `/transactions/buy` (D116); cash and quantity update. A 400 is shown on the form (D118). On a Custodial account a trade is an order (D69). |
| D11 | Adviser posts a Sell (`/transactions/sell`, D116) that would take quantity or cash negative → 400; original stays. Successful Sell reduces quantity at average cost and increases cash. |
| D12 | Adviser posts StockIn / StockOut (no cash) and Split / Bonus / Scrip (new total quantity, cost unchanged). The Split / Bonus / Scrip quantity is labelled "New total quantity from the booked date", with the help text "The quantity the holding had after this event, on the date you book it."; the form does not compare it with the quantity held now ([backdated-entries](../features/backdated-entries.md) R14). Each type posts to its own route with `instrumentId` and `quantity` at the top level, and `cost` on StockIn (D116); a body field the route does not have → 400. |
| D13 | Adviser reverses a posted Buy / Sell / Split. Original remains; new reverse transaction appears. The Reverse button is hidden when `reversedByTransactionId` is not null or `type` is `Reversal`. Already reversed → 400. A transaction can be reversed whatever was posted after it. A reverse that the reverse check refuses → 400 (a later transaction needs its shares or its cash, or a later split counted it); the page shows the sentence the same way ([reverse-in-any-order](../features/reverse-in-any-order.md) R30). Reverse is not offered for a Transaction booked in the closed period (period close, CL12, CL13). Idempotency-Key required; replay returns the same id. |
| D14 | Forms omit `tenantId` for TenantAdmin / Adviser, and send no `type`: the route names it (D116). Closed account or Disabled Customer on create / reverse → 400. Bank / Cash refuse security types. |

---

### Account custody mode

Field rules: [account-custody-mode](../features/account-custody-mode.md).

Every account has a custody mode, `External` or `Custodial`. Only `External` can be opened in that slice, and no page behaviour depends on the value.

- `/customers/:id/accounts/new`: `POST /accounts` also sends `custodyMode: "External"`. The form has no custody control; the selector arrives when Custodial accounts can be opened.
- `/accounts`, the accounts table on `/customers/:id`, and `/accounts/:id`: show "Custody" next to "Type". The text is the enum name from the item's `custodyMode`, as for Type.
- The accounts list filters by custody mode ([adviser-portal-accounts-list.md](adviser-portal-accounts-list.md) AL3). The accounts list, the accounts table on `/customers/:id` and the Custody line of `/accounts/:id` show Custodial as the custody tag and External as plain text (AL7; [adviser-portal-page-pass.md](adviser-portal-page-pass.md) PP7). Action buttons and write forms do not read it.

| ID | Behaviour |
| --- | --- |
| D15 | Removed 2026-11-17: the New account form sent `External` with no custody control. Replaced by D17. |
| D16 | The accounts list, the accounts table on the customer page and the account page show each account's custody mode next to its type. On all three a Custodial account has the custody tag, and an External one is the text "External" (AL7, PP7). |

---

### Custody modes

Field rules: [custody-modes](../features/custody-modes.md).

A Custodial account can be opened, and the write forms follow the account's custody mode. Backend rules: custody-modes §4. D17 replaces D15. D18–D20 extend D10–D14 and the transfer and convert rows of the route table. D16 is unchanged.

| ID | Behaviour |
| --- | --- |
| D17 | The New account form (`/customers/:id/accounts/new`) has a required "Custody" choice with two options: "External — held elsewhere" and "Custodial — held on the platform". Nothing is preselected, and the form cannot be submitted until one is chosen. Choosing Custodial sets Type to Brokerage and disables the Type control; choosing External enables it again. `POST /accounts` carries the chosen `custodyMode`. For a Customer who is restricted, or whose due diligence record is not approved, the Custodial option is shown and cannot be chosen, with the sentence of its case ([adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) DD25; accepted 2026-12-14, landed 2026-12-14). For a Customer with an end of the business relationship in force the form cannot be sent in either mode, and says why ([adviser-portal-due-diligence-file.md](adviser-portal-due-diligence-file.md) DF5; accepted 2026-12-18). |
| D18 | The action buttons on `/accounts/:id` and the type selector on `/accounts/:id/transactions/new` offer only what the manual entry matrix allows for the account's custody mode (custody-modes §4.2). An External account offers every hand type. A Custodial account offers none of them: its actions are Transfer and Convert (D19, D20), Withdraw (D44), Place order (D69), Transfer securities (D86), Adjust for a TenantAdmin (D28) and Close (D53). The portal keeps its own copy of the matrix with the refusal messages of custody-modes §4.2.1; when the server still refuses a type, the form shows the sentence of the 400. On the account page the actions are on the tab of what they change, and an External account has "Cash in or out" and "New transaction" in place of a link per type; the form groups its types and names the type in its title (page structure "Actions", PS32). |
| D19 | On a Custodial account the transaction form, the transfer form and the convert form have no "Booked at" input and send no `bookedAt`. The quote request of the convert form sends none either. The forms show "Booked when posted." where the input was. On an External account the input stays and is required; when the Tenant has a close date it has a hint and a lower bound, the first open instant (period close, CL10, CL11). |
| D20 | On `/accounts/:id/transfer` and `/accounts/:id/convert`, an Account whose custody mode differs from the source Account's stays listed, greyed out, with the reason "Different custody mode", like the existing Closed and currency reasons. |

Portfolio controls on the account page: [adviser-portal-portfolios](adviser-portal-portfolios.md) P13.

---

### Tenant custody modes

Field rules: [tenant-custody-modes](../features/tenant-custody-modes.md). D21 narrows D17 to the custody modes the firm allows. The BFF does not change.

| ID | Behaviour |
| --- | --- |
| D21 | The New account form offers only the custody modes in the firm's `allowedCustodyModes`, from the tenant item the shell loads with `GET /tenants/by-code/{code}`. Two allowed: D17 as written, nothing preselected. One allowed: that option alone, already selected; if it is Custodial, Type is Brokerage and the Type control is disabled. Until the tenant item has loaded, no custody option is shown and the form cannot be submitted. A 400 with `errors.CustodyMode` (the setting changed after the page loaded) is shown at the Custody choice. When Custodial is the one option and the Customer is restricted or not approved, the form shows the option with its sentence and cannot be submitted (DD25). An end of the business relationship in force disables the form for every mode ([adviser-portal-due-diligence-file.md](adviser-portal-due-diligence-file.md) DF5; accepted 2026-12-18). |

---

### External caller numbers

Field rules: [external-caller-numbers](../features/external-caller-numbers.md). D22 replaces "Server prices the security leg" in D10 on External accounts; D23 replaces the convert row for External accounts. On a Custodial account both stay as written. The BFF does not change.

| ID | Behaviour |
| --- | --- |
| D22 | On an External account, the Buy and Sell forms on `/accounts/:id/transactions/new` show, once an instrument is picked, a required "Price per unit (<quote currency>)" input, an optional "Fee (<quote currency>)" input and, only when the instrument's quote currency differs from the Account currency, a required "FX rate" input labelled "1 <quote currency> = ? <Account currency>". The POST to `/transactions/buy` or `/transactions/sell` carries `price`, `fee` (left out when blank) and `fxRate` at the top level (D116). The form does no cash or cost arithmetic. A 400 on `Price`, `Fee` or `FxRate` is shown at its input (D118). On a Custodial account the forms have none of these inputs and send none of these fields. |
| D23 | On an External source account, `/accounts/:id/convert` has no "I sell" / "I buy" toggle and sends no quote request. It has two required inputs, "Sell (<from currency>)" and "Buy (<to currency>)". Once both are valid it shows the implied rate as display text, "1 NZD = 0.5912 USD", rounded to 4 decimals. Review shows "Convert 845.74 NZD from <account> to 500.00 USD in <account> at 1 NZD = 0.5912 USD". Confirm posts `POST /transactions/fx` with `sellAmount`, `buyAmount`, `bookedAt` and no `expectedRate`, with one `Idempotency-Key` per form open; there is no 409 re-quote step. On a Custodial source account the form is unchanged. |

The rate line under the amount on `/accounts/:id` already appears for any item with `fx`; an External `Buy` / `Sell` with a rate shows it without a change.

---

### Grouping by custody mode

Field rules: [custody-mode-grouping](../features/custody-mode-grouping.md). D24 and D25 extend D2 and D3; the other sections of the Dashboard do not change. The BFF does not change.

| ID | Behaviour |
| --- | --- |
| D24 | `/dashboard` shows two figures as the two lines of the net worth card, under its total: "Funds under management" and "External assets". Each has the `folded.total` of the `Custodial` or the `External` entry of `breakdowns.byCustodyMode` from `GET /net-worth`, its share of the total, and its amounts per currency under the label, with a parts bar above the two lines ([adviser-portal-dashboard-net-worth-parts.md](adviser-portal-dashboard-net-worth-parts.md) NP2–NP6). |
| D25 | A custody mode with no entry in `byCustodyMode` keeps its line, with "None" in place of the value and no share (NP4). The figures show no note; the "not checked" note is for the Customer only. |

The Reports page does not change. The Adviser Balances and Customer Transactions PDFs gain a Custody column (custody-mode-grouping R10, R14); that is server output.

---

### Transaction source

Field rules: [transaction-source](../features/transaction-source.md). D27 narrows the Reverse conditions of the `/transactions` and `/transactions/:id` rows, D13 and D18. The BFF does not change.

| ID | Behaviour |
| --- | --- |
| D26 | `/transactions/:id` shows a "Source" line under the type, from the item's `source.kind`: "Entered by hand" for `Manual`, "Rebalance" for `Rebalance`, "Test seed" for `Seed`. The source id is not shown. No other page shows the source. Labels of the kinds added later: `BankFeed` "Bank feed" (D38), `Payment` "Withdrawal" (D48), `AccountClosure` "Account closure" (D57), `InterestRun` "Interest run" (D61), `CorporateAction` "Corporate action" (D68, D100), `OrderFill` "Order" (D74), `Migration` "Migration batch" (D85), `InKindTransfer` "In-kind transfer" (D93), `AdjustmentRequest` "Adjustment request" (D106), `AdvisoryFeeRun` "Advisory fee run" ([adviser-portal-advisory-fees](adviser-portal-advisory-fees.md) FA27). |
| D27 | Reverse is offered on `/transactions`, `/transactions/:id` and the recent activity of `/accounts/:id` only when the item is not a `Reversal`, has no `reversedByTransactionId`, its `source.kind` is `Manual`, its type is not `Adjustment`, and it is not booked in the closed period (period close, CL12, CL13). The portal does not read the custody mode for this rule, so it also hides Reverse on a `Seed` or `Rebalance` Transaction of an External account, which the server would accept. A 400 from reverse shows its sentence. |

---

### Adjustments

Field rules: [adjustments](../features/adjustments.md). It adds the route `/accounts/:id/adjust`, and D31 narrows the Reverse conditions of D27 for an `Adjustment`. The BFF does not change: the write is under `/transactions`.

Reason labels: `EntryError` "Entry error", `CorporateAction` "Corporate action", `ReconciliationBreak` "Reconciliation", `Other` "Other".

| ID | Behaviour |
| --- | --- |
| D28 | `/accounts/:id` shows an "Adjust" action only to a TenantAdmin, only on an Open Custodial account. It opens `/accounts/:id/adjust`. An Adviser never sees it. |
| D29 | `/accounts/:id/adjust`: Reason (select, required), Memo (required, with the hint "The customer sees this memo"), an optional cash change (signed, in the Account currency), and an optional holding change (instrument picker from the Account's holdings plus `GET /instruments?enabledOnly=true`, signed quantity change, signed cost change in the quote currency). No booked-at input. Review lists the changes as entered ("Cash −0.60 USD; AAPL quantity 0, cost +0.60 USD"); the form does no balance arithmetic. Confirm posts `POST /transactions/adjustment` with one `Idempotency-Key` per form open. A 400 is shown at its field, or as the sentence when it has none. The form posts an adjustment request (D102). |
| D30 | `/transactions/:id` of an `Adjustment` or its Reversal shows a "Reason" line with the label, under the Source line (D26). `/transactions` shows the type as "Adjustment" like any other type name. |
| D31 | Removed 2026-11-25: nobody reverses an adjustment (D27, D106). |

---

### Client money accounts and deposit references

Field rules: [client-money-accounts](../features/client-money-accounts.md). D32 adds deposit instructions to `/accounts/:id`; D33 narrows the currency picker of D17 and D21 for a Custodial account. The BFF does not change: `GET /accounts/{id}/deposit-instructions` is under `/accounts`, and `clientMoneyCurrencies` comes on the tenant item from `GET /tenants/by-code/{code}`.

| ID | Behaviour |
| --- | --- |
| D32 | `/accounts/:id` of a Custodial account shows "Deposit reference" with the item's `depositReference`, Open or Closed. On an Open Custodial account it also shows a "Deposit instructions" panel from `GET /accounts/{id}/deposit-instructions`: Bank, Account name, Account number, Reference, Currency. A 404 shows "No client money account in <currency>. Ask the platform operator to add one." External accounts show neither. "Deposit reference" is among the cash figures of the tab Overview, and the "Deposit instructions" panel is a section of the tab Settings (page structure PS11, PS15). |
| D33 | The New account form (`/customers/:id/accounts/new`, D17 and D21): while Custodial is chosen, the currency picker offers only the enabled currencies in the firm's `clientMoneyCurrencies` from the tenant item. When that list is empty, the form shows "Your firm has no client money account, so a Custodial account cannot be opened." and cannot be submitted with Custodial. A 400 with `errors.Currency` (the setting changed after the page loaded) is shown at the currency picker. External keeps every enabled currency. The sentence of an end of the business relationship comes before those of this row ([adviser-portal-due-diligence-file.md](adviser-portal-due-diligence-file.md) DF5; accepted 2026-12-18). |

---

### Bank receipts and deposits

Field rules: [deposit-matching](../features/deposit-matching.md). D34–D37 add the Bank receipts pages for a TenantAdmin; D38 adds the bank receipt to the transaction page; D39 changes D18 and D32. The BFF gains the prefix `/statement-lines` ([bff-adviser-portal.md](../features/bff-adviser-portal.md) §8.3). Calls: `GET /statement-lines`, `GET /statement-lines/{id}`, `POST /statement-lines/{id}/match|ignore|request-return|reopen|unmatch`, `GET /accounts?depositReference=`.

| ID | Behaviour |
| --- | --- |
| D34 | A TenantAdmin sees a nav item "Bank receipts" (`/statement-lines`). An Adviser does not; a 403 on the route shows "Only a firm administrator can see bank receipts." The page lists `GET /statement-lines` with a status filter (default Unmatched; options Unmatched, Matched, Ignored, To be returned, and All, which sends those four statuses): Value date, Received, Amount, Currency, Payer, Reference, Status, Reason. Reason labels: NoReference "No valid reference", UnknownReference "Reference not found", SeveralReferences "More than one reference", CurrencyMismatch "Account in another currency", AccountClosed "Account closed", CustomerDisabled "Customer disabled", CustomerRestricted "Customer restricted" ([adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) DD26; accepted 2026-12-14, landed 2026-12-14), AmountPrecision "Amount has too many decimals". `Received` lines (debit lines waiting for B6, and credit lines not yet processed) are not shown. |
| D35 | `/statement-lines/:id` shows every field of the item, the reason, the last action (action, note, person, time) and, on a Matched line, the account (link to `/accounts/:id`), the Customer and the deposit (link to `/transactions/:id`) with "Matched by reference" or "Matched by hand". Actions follow R23: Unmatched → Match, Ignore, Return to payer; Ignored or To be returned → Reopen; Matched → Undo match. |
| D36 | Match opens a form with two ways to pick the account: "Deposit reference" (calls `GET /accounts?depositReference=`) or a Customer picker followed by the Customer's Open Custodial accounts in the line's currency (`GET /accounts?customerId=&custodyMode=Custodial`). An optional note. Review: "Credit 500.00 USD to <account name> of <customer name>." A 400 is shown at its field; a 409 reloads the line with "This receipt changed. Check it and try again." |
| D37 | Ignore, Return to payer and Undo match ask for a required note in a dialog. Undo match warns "This posts a reversal of the deposit on <account name>." Reopen asks for confirmation only. The R30 400 message is shown as returned. |
| D38 | `/transactions/:id` of a deposit or its Reversal shows a "Bank receipt" section: Value date, Reference, Payer, Payer account. The Source line (D26) shows "Bank feed" for `BankFeed`; a TenantAdmin also sees a link "Statement line" to `/statement-lines/:source.id`. Reverse is not offered (D27 already hides it for every source other than `Manual` and `Rebalance`). |
| D39 | On a Custodial account TransferIn is not offered (D18). The deposit instructions panel (D32) has the line "Deposits are credited from the bank statement when the customer pays in with this reference." External accounts unchanged. |
---

### Bank accounts and withdrawals

Field rules: [withdrawals](../features/withdrawals.md). D40–D43 add nominated bank accounts on the Customer page and the TenantAdmin's checks; D44–D47 add withdrawals and change D18, D19 and D39 on a Custodial account; D48 adds the payment to the transaction page; D49 changes the Bank receipts pages (D34, D35). The BFF gains the prefixes `/nominated-bank-accounts` and `/withdrawals` ([bff-adviser-portal.md](../features/bff-adviser-portal.md) §8.3). Calls: `GET /nominated-bank-accounts`, `POST /nominated-bank-accounts`, `POST /nominated-bank-accounts/{id}/verify` / `reject` / `remove`, `GET /withdrawals`, `GET /withdrawals/{id}`, `POST /withdrawals`, `POST /withdrawals/{id}/approve` / `reject` / `cancel`, and the existing account, transaction and statement line reads.

| ID | Behaviour |
| --- | --- |
| D40 | The customer page has a tab "Bank accounts" (`/customers/:id/bank-accounts`, page structure PS16) from `GET /nominated-bank-accounts?customerId=`: Bank, Account name, Account number, Currency, Status (Pending "Waiting for check", Verified "Verified", Rejected "Rejected", Removed "Removed"), Added by. Removed and Rejected rows are behind "Show removed". An "Add bank account" button opens D41. Each Pending or Verified row has Remove (D43). |
| D41 | Add form: Bank, Account name, Account number, Currency (enabled currencies). A sentence above it: "Add only an account in the customer's own name. A firm administrator checks it before money can be paid to it." A 400 is shown at its field. Success returns to the Customer page. |
| D42 | A TenantAdmin sees a nav item "Bank account checks" (`/nominated-bank-accounts`), listing Pending rows of the firm: Customer, Bank, Account name, Account number, Currency, Added by, Added. A row opens a dialog with every field and Verify and Reject, each with a required note ("What did you check?" / "Why is it rejected?"). On a row the TenantAdmin added, both buttons are disabled with "Added by you. Another administrator must check it." An Adviser does not see the nav item; a 403 on the route shows "Only a firm administrator can check bank accounts." A 409 reloads with "This bank account changed. Check it and try again." |
| D43 | Remove asks for a required note in a dialog: "Remove this bank account? Withdrawals already approved to it are still paid." |
| D44 | On a Custodial account TransferOut and CloseOut are not offered (D18, D53). A "Withdraw" button opens `/accounts/:id/withdraw` on an Open Custodial account. The account header shows "Cash", "Reserved for withdrawals" (only when not 0), "Advisory fee unpaid" (only when above 0) and "Available", with a line under "Available" when it is below 0 ([adviser-portal-advisory-fees](adviser-portal-advisory-fees.md) FA18). Open withdrawals of the account are listed under the holdings (D46 columns). On the transfer form (D19), a Custodial account of another Customer stays listed, greyed out, with the reason "Another customer". External accounts unchanged. "Withdraw" is on the tab Overview, and the account's open withdrawals are in its section "In progress" (page structure PS11). |
| D45 | `/accounts/:id/withdraw`: To (the Customer's Verified bank accounts in the account's currency; none → "No verified bank account in USD. Add one on the customer page." with a link), Amount (shows "Available 700.00 USD"), Reference (placeholder: the deposit reference), Memo. When the account owes an advisory fee, a line under the available figure: "An advisory fee of 195.89 NZD is unpaid and is taken off first." (FA28). Review: "Withdraw 300.00 USD from <account> to <bank> <accountName> ****8900. A firm administrator must approve it." Confirm posts `POST /withdrawals` with one `Idempotency-Key` per form open and opens `/withdrawals/:id`. A 400 is shown at its field. |
| D46 | Nav item "Withdrawals" (`/withdrawals`) for TenantAdmin and Adviser: Requested, Customer, Account, Amount, Currency, To, Status, Requested by. Status filter, default "Waiting for approval" (Requested); options Requested, Approved, Sent, Paid, Rejected, Cancelled, Failed, Returned, All. Status labels: Requested "Waiting for approval", Approved "Approved, sending", Sent "Sent to bank", Paid "Paid", Rejected "Rejected", Cancelled "Cancelled", Failed "Bank refused", Returned "Returned by bank". |
| D47 | `/withdrawals/:id` shows every field, the decision, the payment (attempts, last failure label as BO18), the failure or return reason, and links to the payout and the return Reversal (`/transactions/:id`). Actions: a TenantAdmin who did not request it sees Approve (optional note) and Reject (required note) on a Requested one; the requester sees "Waiting for another administrator to approve." in their place; an Adviser sees neither. Cancel (optional note) is offered on Requested, and on Approved while `payment.attempts` is 0. A 400 shows its sentence; a 409 reloads with "This withdrawal changed. Check it and try again." |
| D48 | `/transactions/:id` of a payout or its Reversal shows a "Payment" section: Value date, Reference, Payee, Payee account. The Source line (D26) shows "Withdrawal" for `Payment`, with a link to `/withdrawals/:source.id`. Reverse is not offered (D27). |
| D49 | The Bank receipts pages (D34, D35) gain a Direction filter (Receipts, the default; Payments out; All). New reason label: PaymentMismatch "Amount differs from the payment". New method labels: Payment "Paid by the platform", PaymentReturn "Payment returned". A line with a withdrawal links to `/withdrawals/:id`; a line with a related line links to it. A debit line offers no action. |

---

### Receipt returns, recalls and other debit lines

Field rules: [bank-returns](../features/bank-returns.md). D50 changes the Bank receipts pages (D34, D35, D49). The BFF does not change. Calls: the existing statement line reads and actions (`POST /statement-lines/{id}/ignore`, `/reopen` on a debit line too).

| ID | Behaviour |
| --- | --- |
| D50 | The Bank receipts pages (D34, D35, D49) gain status labels ReturnSent "Return sent" and Returned "Returned"; the status filter gains both, and "All" includes them. Reason labels: UnknownPayment "Payment out not recognised", UnknownReturn "Return not recognised", RecallNotCovered "Recalled, but the cash is gone", ReturnRejected "Bank refused the return". Method label: Recall "Recalled by the payer's bank". A debit line offers Ignore (Unmatched) and Reopen (Ignored); a line matched by the platform (Payment, PaymentReturn, Recall) offers no action. On a To be returned line the return payment's status shows under the status ("Waiting to send" with no failure, "Sending failed: <failure label>" with one, labels as BO18), and Reopen is offered only while `returnPayment.attempts` is 0. On a RecallNotCovered line the page says "Correct the account with an adjustment, then ignore this line." with a link to the account of the recalled receipt's deposit when there is one. A match with no Transaction shows no account or transaction link; the related line link (D49) stays. |

---

### Bank reconciliation

Field rules: [bank-reconciliation](../features/bank-reconciliation.md). D51 adds the Bank reconciliation pages for a TenantAdmin. The BFF gains the prefix `/bank-reconciliations` ([bff-adviser-portal.md](../features/bff-adviser-portal.md) §8.3). Calls: `GET /bank-reconciliations/overview`, `GET /bank-reconciliations`, `GET /bank-reconciliations/{id}`, `POST /bank-reconciliations`, and the existing statement line reads. The PDF is on the Reports tab ([adviser-portal-reports.md](adviser-portal-reports.md) D52).

| ID | Behaviour |
| --- | --- |
| D51 | A TenantAdmin sees a nav item "Bank reconciliation" (`/bank-reconciliations`); an Adviser does not, and a 403 shows "Only a firm administrator can see bank reconciliations." The page lists the overview: Currency, Bank account (bank name and account number; "Inactive" on an inactive one), Last run, Status (Agreed "Agreed", Breaks "<n> breaks", NoBankBalance "No bank balance yet", no run "Not run yet"), Bank balance, Custodial cash, Difference, Statement read (`balanceAt`; with "Bank feed failing since <time>" when `bankFeed.lastFailedAt` is after `lastSucceededAt`), and "Run now", which posts and opens the new run. A row opens its latest run. `/bank-reconciliations/:id` shows the header (account, ran at, by "Daily run" or the person, status), the two sides and the difference, then the items under "Breaks", "Timing" and "Known differences" with their totals. Kind labels: Unexplained "Not explained", StatementDifference "Bank balance differs from the statement lines", Suspense "In suspense", NotProcessed "Not processed yet", ReturnInProgress "Being returned to the payer", OpeningBalance "Balance before the first statement line", Ignored "Ignored", Trades "Trades not settled through the trust account", TradeFees "Trade fees held in the trust account", AdvisoryFees "Advisory fees held in the trust account" (FA34), FxConversions "FX conversions not settled through the trust account", Adjustments "Adjustments", OtherLedgerCash "Other cash entered on the platform", OtherClientMoneyAccount "Cash from another client money account". A line item shows direction, value date, the status and reason labels of D34, D49 and D50, the note, and links to `/statement-lines/:id` (also a `Received` line, which the Bank receipts list does not show). Under the items: reserved cash and payments in flight, with the sentence "Payments sent to the bank appear on both sides when the statement shows them." An Unexplained item adds "This should not happen. Report it to the platform team." A "History" link lists `GET /bank-reconciliations?clientMoneyAccountId=` with the status filter. |

---

### Account closure

Field rules: [account-closure](../features/account-closure.md). D53–D57 replace the plain Close action on a Custodial account with the Close account page and show a closing account. Calls: `POST /accounts/{id}/closures`, the existing account, holdings, portfolio and withdrawal reads. The routes sit under `/accounts`, so the BFF does not change. D18 and D39: the type selector no longer offers CloseOut on a Custodial account.

| ID | Behaviour |
| --- | --- |
| D53 | On an Open Custodial account the Close action opens `/accounts/:id/close` instead of calling `POST /accounts/{id}/close`. External accounts unchanged. The type selector does not offer CloseOut on a Custodial account (D18). |
| D54 | `/accounts/:id/close`: a checklist from the account, its holdings, its assignment and `GET /withdrawals?accountId=&status=Requested,Approved,Sent`: "No holdings", "No portfolio", "No open withdrawals", each ticked or with its account-closure R5 / R6 sentence and a link (holdings, the portfolio, the withdrawal). Then "Cash balance", "Advisory fee, taken first" with an estimate when the account owes or has accrued an advisory fee, "To pay out" ("about" with a fee) and, when not 0, "Written off" (the remainder); with a shortfall a TenantAdmin can tick "Waive the advisory fee that the cash does not cover" ([adviser-portal-advisory-fees](adviser-portal-advisory-fees.md) FA30–FA32). With a payout (by the estimate, or after a 400 at `NominatedBankAccountId`): To (the Customer's Verified bank accounts in the currency; none → "No verified bank account in USD. Add one on the customer page." with a link). Memo (required). Review: with a payout, "Pay 300.00 USD to ANZ J Smith ****8900 and close the account when the bank has paid. A firm administrator must approve the payment. Until then the account accepts no new activity."; without, "Close the account now." with "0.004 USD is written off." when there is a remainder. Confirm posts `POST /accounts/{id}/closures` with one `Idempotency-Key` per form open and returns to the account page. Confirm is disabled while a check fails. A 400 is shown at its field. |
| D55 | The account page of a closing account (`closure.status` `InProgress`) shows a banner: "Being closed. 300.00 USD is being paid out (<withdrawal status label, D46>). The account accepts no new activity." with a link to `/withdrawals/:closure.withdrawalId`, and "An advisory fee of 98.55 NZD was taken first." when the closure took one (FA33). Every action button is hidden, Withdraw included. A Closed account whose latest closure is `Completed` shows "Closed by account closure on <date>", with the advisory fee the closure took and waived under it (FA33). A `Cancelled` closure shows nothing on the account. The banner is under the header of the account, on every tab (page structure PS10). |
| D56 | On the withdrawals list (D46) a closure's withdrawal (`accountClosureId` set) shows "Account closure" under To. `/withdrawals/:id` of one (D47) shows "This withdrawal pays out an account closure." Reject and Cancel on it ask in their dialog: "This also stops the account closure. The account stays open." |
| D57 | `/transactions/:id` of a write-off (`source.kind` `AccountClosure`): the Source line (D26) shows "Account closure" with a link to the account page. The type is shown as "Close out (rounding)". Reverse is not offered (D27). |

---

### Interest run

Field rules: [interest-run](../features/interest-run.md). D58 adds the tax details to the customer page; D59 and D60 add the Interest rates and Interest runs pages under the new BFF prefix `/interest` ([bff-adviser-portal.md](../features/bff-adviser-portal.md) §8.3); D61–D63 show interest postings, accrued interest, the bank's interest line and the new reconciliation kinds. Calls: `GET` / `PUT /users/customers/{id}/tax-profile`, `/interest/rate-schedules` (list, get, create, update, delete), `GET /interest/runs[/{id}]`, `GET /accounts/{id}/interest-accruals`, and the existing account, transaction and statement line reads.

| ID | Behaviour |
| --- | --- |
| D58 | The customer page has a tab "Tax details" (`/customers/:id/tax`, page structure PS16) from `GET /users/customers/{id}/tax-profile`: Tax residency ("New Zealand" / "Overseas"), IRD number ("Held" / "Not held"), RWT rate (the rate, or "Not chosen"), and the line "Tax withheld from interest: <kind label> <rate> %" with the basis in words (Elected "chosen rate", Default "no rate chosen", NonDeclaration "no IRD number held", NonResident "overseas resident"). Kind labels: Rwt "RWT", Nrwt "NRWT". Never saved → "Not provided" above the same line. Edit opens a form with the three fields; the rate select is disabled unless the residency is New Zealand and the IRD number is held. The rate select lists `rwtRates` of the read, lowest first, and "No rate chosen"; for a company, 28, 33 and 39 with "With no rate chosen and the IRD number held, 28 % applies to a company." under it ([adviser-portal-due-diligence-entities.md](adviser-portal-due-diligence-entities.md) EN19; accepted 2026-12-18). Save sends the PUT with the `rowVersion` read. A 400 is shown at its field; a 409 reloads with "Someone else changed these details." The form says: "The IRD number itself is stored and removed with the actions beside it, not with this form." The item IRD number reads "Not held", "Held by the firm, not stored here", or the masked number with who stored it and when, and has the actions "Store the number", "Change" and "Remove" ([adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) TS25 to TS29; accepted and landed 2027-01-01). Under it the tab has the section "Investor rate for managed funds", with a form of its own; the three fields, their form and their `rowVersion` do not change ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) FT26 to FT29; accepted and landed 2027-01-01). |
| D59 | TenantAdmin and Adviser see "Interest" in the nav (`/interest/rates`); its place is that of [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md). The page has the title "Interest" and the tabs Rates and Runs (page structure PS28). The tab Rates lists `GET /interest/rate-schedules` grouped by currency: Effective from, Rates (each band as "3 % up to 100,000.00, then 2 %"), State ("In effect" / "Starts <date>"). A TenantAdmin sees New, and Edit and Delete on a pending row; an Adviser sees none, and the form routes render `/forbidden`. The form is the band editor of the fees page (adviser-portal-fees F6) without minimum and cap. 409 `interest_schedule_in_effect` shows "This rate has already been used and cannot be changed. Add a new one from a later date." and reloads. The effective-from field carries the UTC day note of F11, and: "Rates are per year. Interest is worked out on each day's closing balance, two days later, when the day is final. A month is paid by the daily run of the 2nd of the next month (UTC)." |
| D60 | A TenantAdmin sees the tab "Runs" (`/interest/runs`) of the Interest page (page structure PS28); an Adviser sees no such tab, and a 403 shows "Only a firm administrator can see interest runs." The page lists `GET /interest/runs`: As of, Trigger (Scheduled "Daily run", Manual "Run by the platform team", AccountClosure "Account closure"), Accounts, Failed (in red when above 0), Interest paid and Tax withheld per currency. A run page shows the same with the posting date. Above the table and on the run page: "The daily run works out interest up to the last final day, two days before the day it runs. The run of the 2nd pays the month before." There is no start button: a run is started by the platform team (R32). |
| D61 | `/transactions/:id` of an interest posting shows "Interest <periodFrom> to <periodTo> (<days> days)", Gross, Tax withheld with kind and rate, and Net; the Source line (D26) shows "Interest run". An expandable "Daily interest" table reads `GET /accounts/{id}/interest-accruals?transactionId=`: Day, Balance, Rate, Interest. Reverse is not offered (D27). The transactions list and account activity show the net amount with "incl. tax <amount>" under it, as they show a fee (adviser-portal-fees F13). |
| D62 | The page of a Custodial account shows "Interest accrued, not yet paid: <accruedInterest>" (4 decimals) with "up to <interestAccruedThrough>" when `accruedInterest` is above 0, and under it: "The daily run adds each day two days later, when the day is final. Days are UTC days." The Close account page (D54) adds, when it is above 0: "Interest accrued so far is added before the payout. The amount to pay out may be higher than shown." The figure is among the cash figures of the tab Overview (page structure PS11). |
| D63 | The Bank receipts list (D34) shows a "Bank interest" tag on a line of kind `Interest` and offers a Kind filter. The bank reconciliation run page (D51) labels the new kinds: BankInterest "Interest paid by the bank", InterestCredited "Interest credited to customers", TaxWithheld "Tax withheld from customers' interest and dividends" (the words "and dividends" by D101, since the item also counts the tax of a dividend). |

---

### Corporate actions

Field rules: [corporate-actions](../features/corporate-actions.md). D64–D67 add the Corporate actions pages under the new BFF prefix `/corporate-actions` ([bff-adviser-portal.md](../features/bff-adviser-portal.md) §8.3); D68 shows an entitlement posting on the transaction pages. Calls: `GET /corporate-actions[/{id}]`, `GET /corporate-actions/{id}/entitlements`, `POST /corporate-actions`, `PUT /corporate-actions/{id}`, `POST /corporate-actions/{id}/cancel`, `POST /corporate-actions/{id}/apply`, `GET /instruments`, and the existing transaction reads.

| ID | Behaviour |
| --- | --- |
| D64 | TenantAdmin and Adviser see a nav item "Corporate actions" (`/corporate-actions`). The page lists `GET /corporate-actions` with a status filter (default All): Instrument (symbol and name), Kind (Split "Share split", Consolidation "Share consolidation", Bonus "Bonus issue"), Ratio ("2 for 1"), Ex-date, Source (Feed "Market data", Manual "Entered by hand"), Status (Announced "Announced", Effective "Being applied", Applied "Applied", Cancelled "Cancelled") and Accounts (`posted` of `total`, with "<n> not applied" in amber when above 0). |
| D65 | `/corporate-actions/:id` shows the item, a sentence for the ratio (Split and Consolidation "Every <held> shares become <new>."; Bonus "<new> new shares for every <held> held."), the dates, who entered, applied or cancelled it ("The platform" for `null`), and the entitlements table from `GET /corporate-actions/{id}/entitlements`: Customer, Account, Before, After, Status (Pending "Waiting", Posted "Done", NotApplied with the reason: NoHolding "No longer held", TooSmall "Holding too small to change") and a link to the Transaction. An Adviser sees: "Only your customers' accounts are listed." |
| D66 | A TenantAdmin sees "New corporate action" (`/corporate-actions/new`): Instrument (a search over `GET /instruments`; an instrument with a `marketDataConnection` is listed as disabled with "From market data"), Kind, the two ratio numbers with the D65 sentence as a live preview, Ex-date, Record date, Payment date, Memo. Under the ex-date: "The change is applied when the first price from this date arrives." When the ex-date is before today (UTC): "This date has passed. The change is applied to today's holdings. Check trades booked since then." A 400 is shown at its field. An Adviser sees no button, and the form route renders `/forbidden`. |
| D67 | On a `Manual` corporate action that is `Announced`, a TenantAdmin sees Edit (the D66 form with `rowVersion`), Cancel (a dialog with a required note) and, once the ex-date has come (UTC), "Apply now" with the confirmation "Apply this to every holding now? Use this only when no price arrives for the instrument." A 400 shows its sentence; a 409 reloads with "Someone else changed this corporate action." A `Feed` corporate action offers none of the three. |
| D68 | `/transactions/:id` of an entitlement posting shows "<Kind label> <ratio>", "Ex-date <exDate>", "<quantityBefore> → <quantityAfter> shares" and a link to the corporate action; the Source line (D26) shows "Corporate action". Reverse is not offered (D27). The transactions list and account activity show the kind label and ratio in place of the plain type. The new transaction form of a Custodial account still does not offer `Split`, `Bonus` or `Scrip`. |

---

### Orders and settlement

Field rules: [orders](../features/orders.md). D69 and D70 replace the Buy and Sell entry of a Custodial account (D18, D39) with Place order; D71–D73 add the Orders pages under the new BFF prefix `/orders` ([bff-adviser-portal.md](../features/bff-adviser-portal.md) §8.3); D74 shows a fill on the transaction pages; D75 changes the Withdraw, transfer, conversion, Close account and Assign controls (D19, D45). Calls: `GET /orders[/{id}]`, `POST /orders`, `POST /orders/preview`, `POST /orders/{id}/cancel`, `GET /instruments`, and the existing account, holding and transaction reads with their new fields.

| ID | Behaviour |
| --- | --- |
| D69 | `/accounts/:id` of an Open Custodial account: the Buy and Sell actions and the `Buy` / `Sell` types of the new transaction form are not offered (D18), and a "Place order" button opens `/accounts/:id/order`. On an assigned account the button is disabled with "This account follows a portfolio." The header shows "Cash", "Reserved" (withdrawals and orders; only when not 0), "Advisory fee unpaid" (only when above 0; FA18), "Available" (as sent, also below 0), "Not settled" (only when not 0) and "Available to withdraw". The holdings table shows "<n> reserved" under a quantity with a reserved part. The account's open orders are listed under the holdings (D71 columns). An External account is unchanged. "Place order" is on the tab Holdings, and the open orders are in the section "In progress" of the tab Overview (page structure "Actions", PS11). |
| D70 | `/accounts/:id/order`: Side as two segments (Buy, Sell), Instrument as one field with the matching rows under it (Buy: the instruments of `GET /instruments?enabledOnly=true`, filtered in the page, an instrument quoted in another currency shown as disabled with "Quoted in NZD"; Sell: the account's holdings with their available quantity), Quantity, Memo. The layout, the account column beside the form, the order in words beside "Review order" and the figures after the order are [adviser-portal-place-order.md](adviser-portal-place-order.md) PO1–PO18. With a valid instrument and quantity the form calls `POST /orders/preview` (debounced ~300 ms) and shows, for a buy, "About 1,000.00 USD at the last price 100.00 (23 Nov), plus about 5.00 USD in fees. At most 1,055.25 USD is reserved until the order is filled. Available 5,000.00 USD." and for a sell "About 1,000.00 USD before fees. 60 available to sell." A preview 400 is shown at its field and blocks Review. "Review order" shows the order and the account in words, repeats the sentence and adds "The broker fills at the market price, not above 105.00." Confirm posts `POST /orders` with one `Idempotency-Key` per form open and opens `/orders/:id`. No price and no booked-at input. When the account owes an advisory fee the line of FA28 is above the form. |
| D71 | Nav item "Orders" (`/orders`) for TenantAdmin and Adviser: Placed, Customer, Account, Side, Instrument, Quantity, Filled, Status, Placed by. Status filter, default "Open" (Placed, Working, PartlyFilled); options Open, Filled, Cancelled, Rejected, Expired, All. Labels: Placed "Sending to the broker", Working "At the broker", PartlyFilled "Partly filled", Filled "Filled", Cancelled "Cancelled", Rejected "Refused by the broker", Expired "Expired". An order with a cancel request shows "Cancelling" beside its status. An order with a fill not posted shows a second status "Needs attention" of tone `attention` ([visual language](adviser-portal-visual-language.md) VL6); a "Needs attention" filter reads `pendingFill=true`. |
| D72 | `/orders/:id` shows every field: the price limit as "The broker may buy up to 105.00" or "may sell down to 95.00"; what the order reserves now; the send attempts with the last failure (labels as BO18) for a TenantAdmin and Adviser; the reject reason (UnknownInstrument "The broker does not trade this instrument", InvalidOrder "The broker could not read the order", MarketClosed "The market is closed", Refused "Refused"); the cancel request ("by <name>", or "by the platform" for `null`); and the fills table: Trade date, Quantity, Price, Settlement ("Settles 25 Nov", "Settled 25 Nov"), Contract note, Status (Posted "Booked" with a link to the Transaction; Pending "Waiting" with the reason: InsufficientCash "Not enough cash", InsufficientHolding "Not enough shares", AccountClosed "The account is closed", NoFxRate "No exchange rate"). A pending fill shows to a TenantAdmin: "Correct the account with an adjustment. The platform books the fill on its next run." The table also has a column "Documents", the trade confirmation and the cancellation notice of each fill: [adviser-portal-reports](adviser-portal-reports.md) D126 (accepted 2026-12-09, landed 2026-12-09). |
| D73 | Cancel on `/orders/:id` and in the list, on an open order with no cancel request: a dialog with an optional note and "If the broker has already filled part of this order, that part stays." A 400 shows its sentence; a 409 reloads with "This order has changed." |
| D74 | `/transactions/:id` of a fill or its Reversal shows a "Trade" section: Price, Trade date, Settlement date with "Settled <date>" or "Not settled yet", Contract note, and a link to the order; the Source line (D26) shows "Order". Reverse is not offered (D27). The transactions list and the account activity show a fill like any `Buy` or `Sell`, with "Settles <date>" under the amount while it is not settled. The "Trade" section also has a line "Documents": [adviser-portal-reports](adviser-portal-reports.md) D127 (accepted 2026-12-09, landed 2026-12-09). |
| D75 | The Withdraw form (D45) shows "Available to withdraw 3,144.75 USD" from `withdrawableCash`, with "2,000.00 USD from sales settles later." when `unsettledCash` is above 0. The transfer and conversion forms (D19) show the same figure for a Custodial from account. Each of the three shows the line of FA28 when the account owes an advisory fee. The Close account page shows the two new refusals as its other blockers. The Assign control shows the 400 of R49 as its sentence. |

---

### Trade settlement and broken trades

Field rules: [trade-settlement](../features/trade-settlement.md).

| ID | Behaviour |
| --- | --- |
| D76 | A TenantAdmin sees a nav item "Trade settlements" (`/trade-settlements`); an Adviser does not. The list: Settled date, Broker reference, Currency, Trades, Net ("Pay broker 1,001.50" or "Receive 2,340.00"), Status, with a status filter, default "Open". Labels: AwaitingPayment "Paying the broker", AwaitingReceipt "Waiting for the broker's payment", Completed "Completed", PaymentFailed "Payment failed", Disputed "Figures differ", SetAside "Set aside". `/trade-settlements/:id` shows the platform's and the broker's figures side by side (a difference in red), the fills with links to their orders, the payments with the labels of D46, the failure ("The bank refused the payment: <reason>", "The bank returned the payment: <reason>", "The broker connection has no bank account in <currency>"), the matched statement line as a link, and the set-aside note. "Pay again" on `PaymentFailed`; "Set aside" with a required note and the sentence "The platform stops waiting for this settlement. Its trades are then shown in the bank reconciliation as not settled through the trust account." |
| D77 | The fills table of `/orders/:id` (D72) shows a broken fill struck through with "Cancelled by the broker <date>: <reason>" and, by outcome: Reversed "Reversed" with a link to the Reversal; NotPosted "Was not booked"; NotApplied "Could not be reversed" with the reason (AccountClosed "The account is closed", LaterActivity "Later activity on this holding", InsufficientCash "The proceeds have been spent", PeriodClosed "The trade is in a closed period") and, for a TenantAdmin, "Correct the account with an adjustment, then mark this resolved." with a "Mark resolved" action that takes a note, and for PeriodClosed also "Moving the close date back does not reverse this trade." (period close, CL14); ResolvedByHand "Resolved by <name>". "Needs attention" (D71) also marks an order with a NotApplied break. `/transactions/:id` of a broken fill shows "Cancelled by the broker" in the Trade section (D74). The Close account page shows the new refusal. |
| D78 | Bank receipts pages (D34, D50): method label Settlement "Trade settlement" with a link to it for a TenantAdmin; reason label SettlementMismatch "Does not match the trade settlement", with the sentence "Return it to the broker, or ignore it with a note." Bank reconciliation (D51): kind labels UnsettledTrades "Trades waiting for settlement", TradesNeedingAction "Trades that need action" (linking to `/trade-settlements?open=true`), UnbookedFills "Settled trades not booked yet", TradeFees "Trade fees held in the trust account"; Trades becomes "Trades not settled through the trust account"; under the items, "Open trade settlements: <n>, net <amount>". |

---

### Rebalance through orders

Field rules: [rebalances](../features/rebalances.md). The Rebalances pages are in [adviser-portal-portfolios.md](adviser-portal-portfolios.md) (P14–P20). Calls: the existing order and transaction reads, with `rebalanceId` on the order item.

| ID | Behaviour |
| --- | --- |
| D79 | Orders pages (D71–D73): an order with `rebalanceId` shows "Rebalance" with a link to `/rebalances/:id`, and Cancel is not offered on it; the detail page says "This order belongs to a rebalance. Cancel the rebalance to cancel it." The Source line of D26 keeps "Rebalance" for existing Transactions. |

---

### Migration batches

Field rules: [migration-batches](../features/migration-batches.md). Calls: `/migration-batches` (BFF prefix, bff-adviser-portal R20), `POST /statement-lines/{id}/match` with `migrationBatchId`, and the existing reads of statement lines, bank reconciliations and transactions.

| ID | Behaviour |
| --- | --- |
| D80 | A TenantAdmin sees a nav item "Migration batches" (`/migration-batches`). An Adviser does not; a 403 on the route shows "Only a firm administrator can see migration batches." The page lists `GET /migration-batches` with a status filter (default Draft and Submitted): Name, Previous provider, As at, Status, Accounts, Holdings, Created, Submitted by, Posted. "New batch" opens `/migration-batches/new`. |
| D81 | `/migration-batches/new` and `/migration-batches/:id/edit` (`Draft` only): Name, Previous provider, As at; the control totals (Number of accounts; a row per currency for Cash and for Cost; a row per instrument for Quantity), typed by hand and never filled in from the entries; and "Import CSV". The file has the header `account,externalReference,cash,symbol,quantity,cost`. `account` is the Account's deposit reference. A row has `cash`, or `symbol` with `quantity` and `cost`. The rows of one account become one entry. The portal reads the file in the browser, finds each account through the Tenant's Custodial accounts and each symbol through `GET /instruments`, and shows the rows it cannot read or place with their line number; such rows are not sent. Save posts or puts the whole body. A 400 of R7 is shown at its entry. |
| D82 | `/migration-batches/:id`: the header and status; a totals table with, per row, Control, From the entries, and for cash From the bank, and a mark where they differ; the issues with their messages, each linking to its account or instrument; the entries (Account, Customer, Deposit reference, Previous reference, Cash, Holdings), with links to the Transactions once posted. Actions by status: `Draft`: Edit, Submit (disabled while `validation.isValid` is false, with "Fix <n> issues first."), Cancel. `Submitted`: Post, Return, Cancel. For the person who submitted, Post is disabled with "Someone else must post this batch." Post asks: "Post <n> accounts: <cash totals> and <m> holdings. This cannot be undone." Return and Cancel ask for a note. A `migration_batch_not_valid` answer reloads the batch and shows the issues. |
| D83 | The batch page has a section "Bank receipts for this batch": the funding lines (Value date, Payer, Reference, Amount) with Remove, which calls undo match with a note, and, on a `Draft`, "Add receipt", which lists `GET /statement-lines?status=Unmatched` credit lines and matches the chosen one to the batch. On the Bank receipts pages (D34, D35) the Match dialog offers "To an account" (as today) or "To a migration batch", with the Tenant's `Draft` batches. Method label: Migration "Migration batch", with a link to the batch. Undo on such a line shows the sentence of R14 when the batch is not `Draft`. |
| D84 | Bank reconciliation (D51): kind label MigrationNotPosted "Received for a migration batch not posted yet", linking to the batch through the line. |
| D85 | `/transactions/:id` of a Transaction a batch wrote: the Source line (D26) shows "Migration batch", with a link to the batch for a TenantAdmin; a line "From <previousProvider>, balances as at <asOfDate>"; Reverse is not offered (D27). The refusal text for `Opening` and `OpeningHoldings` on a Custodial account in the portal's copy of the matrix becomes the message of R26. |

---

### In-kind transfers

Field rules: [in-kind-transfers](../features/in-kind-transfers.md). Calls: `/in-kind-transfers`, `/custody-movements` and `/custodian-reconciliations` (BFF prefixes, bff-adviser-portal R20), and the existing reads of accounts, holdings, instruments, orders, corporate actions and transactions.

| ID | Behaviour |
| --- | --- |
| D86 | `/accounts/:id` of an Open Custodial account gains a "Transfer securities" button that opens `/accounts/:id/transfer-securities` (`/accounts/:id/transfer` is the internal transfer form). On an assigned account it is disabled with "This account follows a portfolio." The holdings table shows "<n> reserved" (sell orders and transfers out), "<n> not settled" when the unsettled quantity is above 0, and the account's open transfers are listed under the holdings (D88 columns). The refusal text for `StockIn` and `StockOut` in the portal's copy of the matrix (D18) becomes the message of R48. An External account is unchanged. "Transfer securities" is on the tab Holdings, and the open transfers are in the section "In progress" of the tab Overview (page structure "Actions", PS11). |
| D87 | `/accounts/:id/transfer-securities`: Direction (In, Out); Instrument (In: a search over `GET /instruments?enabledOnly=true`, an instrument quoted in another currency listed as disabled with "Quoted in NZD"; Out: the account's holdings with "<n> available to transfer"); Quantity; for In, Cost ("What the customer paid for these shares in total, in USD") and Acquired on (optional); "Does the owner change?" with No ("The customer owns these shares before and after") and Yes, and no default; the counterparty: Broker or registry, Account or holder number, Name on the account; Memo. Review repeats the details with "A firm administrator must approve this transfer before it is sent to the custodian." Confirm posts `POST /in-kind-transfers` with one `Idempotency-Key` per form open and opens `/transfers/:id`. A 400 is shown at its field. |
| D88 | Nav item "Transfers" (`/transfers`) for TenantAdmin and Adviser: Requested, Customer, Account, Direction, Instrument, Quantity, Counterparty, Status, Requested by. Status filter, default "Open" (Requested, Approved, Sent); options Open, Completed, Rejected, Cancelled, Failed, Set aside, All. Labels: Requested "Waiting for approval", Approved "Sending to the custodian", Sent "With the custodian", Completed "Completed", Rejected "Rejected", Cancelled "Cancelled", Failed "Refused by the custodian", SetAside "Set aside". A TenantAdmin sees a count of transfers waiting for approval beside the nav item. |
| D89 | `/transfers/:id` shows every field, the cost and "Owner changes" in words, the decision, the send attempts with the last failure for a TenantAdmin and Adviser, the custodian's reason on a failed transfer (UnknownInstrument "The custodian does not hold this instrument", InsufficientPosition "The custodian does not hold enough", CounterpartyRefused "The other broker or registry refused", Refused "Refused"), and a link to the Transaction once completed. Actions: Approve and Reject for a TenantAdmin on a `Requested` transfer, disabled for the requester with "Someone else must approve this transfer."; Cancel while the API allows it; "Set aside" for a TenantAdmin on a transfer the custodian was asked to make, with a required note and "Setting a transfer aside books nothing. Correct the account with an adjustment if the custodian has moved the shares." A 400 shows its sentence; a 409 reloads with "This transfer has changed." |
| D90 | A TenantAdmin sees a nav item "Custody movements" (`/custody-movements`), with the number in suspense. The page lists `GET /custody-movements`: Received, Direction, Kind ("Unknown" for `null`), Instrument (or the symbol and currency when there is none), Quantity, Counterparty, Status, Reason. Status filter, default "In suspense" (Unmatched). Reason labels: NoInstruction "No transfer was requested", UnknownInstruction "Names a transfer we do not hold", TransferNotOpen "The transfer is not open", TransferMismatch "Differs from the transfer", AccountClosed "The account is closed", InsufficientHolding "Not enough shares on the account", UnknownTrade "No such trade", TradeMismatch "Differs from the trade", UnknownCorporateAction "No such corporate action", UnsupportedKind "Kind not supported". A matched movement links to its transfer, order or corporate action. Ignore asks for a note, with the sentence of the reason's row in §4.4 as a hint; Reopen is offered on an ignored movement. An Adviser gets "Only a firm administrator can see custody movements." |
| D91 | A TenantAdmin sees a nav item "Custodian reconciliation" (`/custodian-reconciliations`): the overview with, per safekeeping account, the currency, the custodian, the account number, the last run's status ("Agreed", "<n> breaks", "No positions yet"), its time and "Positions as at <positionsAt>", the feed state, and "Run now". A firm with no safekeeping account sees "Your firm has no safekeeping account. Holdings are not checked against a custodian." |
| D92 | `/custodian-reconciliations/:id`: the run header, the information of R55, and the lines grouped under "Breaks", "Timing" and "Agreed" (the last collapsed): Instrument, At the custodian, On the platform, Difference, and the components that are not 0 as sentences: notProcessed "<n> arrived and not processed yet", unsettledTrades "<n> from trades not settled yet", suspense "<n> in movements waiting for a decision" (linking to the movements of that instrument), unbookedFills "<n> delivered for trades not booked" (linking to the orders with a pending fill), unexplained "<n> not explained". A line with no instrument shows "Not in your catalog". History is `/custodian-reconciliations/history?safekeepingAccountId=`. The page has no PDF button: the PDF of a run is the Custodian Reconciliation Report, asked for on `/reports` ([adviser-portal-reports](adviser-portal-reports.md) D131; accepted 2026-12-11, landed 2026-12-11). |
| D93 | `/transactions/:id` of a Transaction a transfer wrote: the Source line (D26) shows "In-kind transfer" with a link to the transfer; a "Transfer" section shows the counterparty, the masked account, "Owner changes: yes / no", Acquired on, the settlement date and the custodian's reference; Reverse is not offered (D27). The Close account page shows the new refusal of R45 as its other blockers, and the Assign control the 400 of R24 as its sentence. The adjustment form shows the reserved quantity message of R43. |

---

### Dividends

Field rules: [dividends](../features/dividends.md). Calls: the existing `/corporate-actions`, `/accounts`, `/statement-lines`, `/transactions` and `/bank-reconciliations` prefixes; no new BFF prefix.

| ID | Behaviour |
| --- | --- |
| D94 | The Corporate actions list (D64) shows a dividend with Kind "Dividend" and, in the Ratio column, "<amountPerShare> <currency> per share". A kind filter is added (default All). The status of a dividend reads: Announced "Announced"; Effective and not paid "Waiting for payment"; Effective and paid "Being paid"; Applied "Paid"; Cancelled "Cancelled". |
| D95 | The page of a dividend (D65) shows the terms, the dates, a Payment block ("Customers are owed <expectedAmount>", "The custodian paid <receivedAmount>" or "Not received yet", the difference in the `attention` text colour when it is not 0), the election with its status and the shares received, and the entitlements with Shares, Gross, Foreign tax, Net and "<reinvestedQuantity> new shares". With `fundPayments`, a section "Managed funds" with a link to each fund, "Owed <expectedAmount>", and "The custodian paid <receivedAmount>" or "Not received yet"; a fund that is not paid reads "Not paid". What the income of the fund counted from the dividend: "Counted in the income of <date>: <amount>, imputation credit <amount>, foreign tax credit <amount>", in NZD. |
| D96 | The new corporate action form (D66) offers Kind "Dividend" with Amount per share, Company ("New Zealand" / "Foreign"), Imputation credit per share, Foreign tax rate, the dates and Memo, and no ratio. |
| D97 | "Apply now" on a Manual dividend reads "Fix the entitlements now". A dividend that waits for shares offers "Pay in cash" to a TenantAdmin, with a required note. |
| D98 | The Suspense page offers "Match to a dividend" on a credit line; for a receipt of a managed fund the list has the dividends which that fund waits for, as FU39 of [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) says; for another receipt, the dividends that an account of a customer still waits for (dividends R67); a `DividendMismatch` line is labelled "Names a dividend but does not fit it"; a line matched to a dividend links to it and offers no action. |
| D99 | The page of a Custodial account shows "Reinvest dividends" with a switch for a caller with `accounts.manage`, "Not used while the account follows a portfolio." on an assigned account, and "<n> dividend(s) to be paid". It is the section Dividends of the tab Settings (page structure PS15). |
| D100 | `/transactions/:id` of a `Dividend` shows the dividend, each tax leg, the imputation credit, the reinvestment and the net, with a link to the corporate action; the Source line shows "Corporate action"; Reverse is not offered. A hand-entered dividend on an External account: D113. |
| D101 | The bank reconciliation page labels `DividendsNotPosted` and `DividendDifference`, and the label of `TaxWithheld` names dividends too. |
| D133 | **The end of a dividend** ([dividends.md](../features/dividends.md) §4.14), on the page of a dividend. A TenantAdmin sees "End this dividend" while it is Effective, has no proposal, and an account of a customer or of a fund waits for its payment. It asks "Why" (required, at most 200 characters) and says: "For a dividend that the company cancelled after it went ex, or that was entered wrongly. Nothing changes until a second TenantAdmin approves it." While the proposal is open, every reader sees the section "End of this dividend": "<name> proposed to end this dividend, <time>: <reason>" and "A second TenantAdmin must approve it." A TenantAdmin has "Withdraw the proposal"; one who did not propose it also has "Approve the end", with a last question: "Every account that waits for its payment, of customers and of funds, is never paid this dividend. An account whose payment was received is still paid. It cannot be undone." Afterwards the section reads "<name> ended this dividend, <time>. <name> proposed it: <reason>", the Payment block reads "No payment is expected any more." when nothing was received, the cancel note is not shown a second time, and an entitlement with the reason `Ended` reads "Ended, not paid". For a fund whose income counted the dividend and that is not paid: "This stays in the income of the fund and in its tax. Take it to the fund's tax adviser." A 409 reads the dividend again. |

The full wording is [dividends.md](../features/dividends.md) §9.

---

### Adjustment review

Field rules: [adjustment-review](../features/adjustment-review.md). Calls: `/adjustment-requests` (a new BFF prefix, bff-adviser-portal R20) and the existing `/transactions` and `/accounts` prefixes.

| ID | Behaviour |
| --- | --- |
| D102 | The Adjust form (D29) posts `POST /adjustment-requests` in place of `POST /transactions/adjustment`, with one `Idempotency-Key` per form open. Review adds "Another firm administrator must approve this adjustment before it is posted." Confirm opens `/adjustments/:id`. Field 400s are shown as today. |
| D103 | A TenantAdmin sees a nav item "Adjustments" (`/adjustments`), with the number of requests waiting for approval beside it. The page lists `GET /adjustment-requests`: Requested, Customer, Account, Reason, Cash, Holding ("AAPL quantity +10, cost +250.00 USD"), Status, Requested by. Status filter, default "Waiting for approval" (Requested); options Waiting for approval, Approved, Rejected, Cancelled, All. An Adviser gets "Only a firm administrator can see adjustments." |
| D104 | `/adjustments/:id` shows every field, the memo with "The customer sees this memo", the decision with its note, and a link to the Transaction once approved. Actions on a `Requested` request: Approve and Reject, disabled for the requester with "Someone else must approve this adjustment."; Cancel. Reject asks for a note. A 400 from approve shows its sentence and leaves the request as it is; a 409 reloads with "This adjustment has changed." |
| D105 | `/accounts/:id` of a Custodial account shows a TenantAdmin the account's open requests in the section "In progress" of the tab Overview (page structure PS11), each linking to `/adjustments/:id`. The Close account page (D54) shows the refusal of adjustment-review R17 with its other blockers. |
| D106 | `/transactions/:id` of an `Adjustment` posted from a request: the Source line (D26) shows "Adjustment request", for a TenantAdmin with a link to the request. Reverse is never offered on an `Adjustment`. |

### Valuation history

Field rules: [valuation-history](../features/valuation-history.md). Calls: `GET /net-worth/funds-under-management` and `GET /accounts/{id}/valuations`, under the existing `/net-worth` and `/accounts` prefixes; the BFF does not change. The chart of a Custodial account is drawn from `GET /accounts/{id}/performance` and no longer from the valuations call ([adviser-portal-performance.md](adviser-portal-performance.md), D109). The charts are plain SVG with no chart library, drawn as [adviser-portal-chart-look.md](adviser-portal-chart-look.md) sets (CH1–CH15): each in a card, a line of the daily total on a value axis fitted to the data, short dates on the time axis, and a grid. An incomplete day has a hollow marker on a dashed stretch of the line, and sets neither the axis nor the change. A day is read by the pointer, a tap or the arrow keys anywhere on the plot, which shows the date, the total and, for an incomplete day, the reason. A "Show figures" button under each chart shows a table of the same figures.

| ID | Behaviour |
| --- | --- |
| D107 | `/dashboard`: in the first row of the page, after the net worth card and before "By currency" (work first WF5), a chart "Funds under management over time" from `GET /net-worth/funds-under-management` with a range choice of 30 days, 90 days (the default) and 1 year, sent as `from` with no `to`. Above it: "In <reportingCurrency>, at each day's exchange rate. Up to <to>; a day is added once its prices are final." The line starts at the first day with `accounts` above 0; with none in the range the chart shows "No funds under management in this period." The point of an incomplete day says "Incomplete:" with the parts that apply: "<n> accounts not fully valued", "<n> accounts not valued yet", "<currency> not converted (no exchange rate)" or "(exchange rate too old)". Above the plot the change line since the first day the line starts on, and no key figure (chart look CH9, CH14). |
| D108 | `/dashboard`: the total in the reporting currency is shown twice, and by no line under the table. The net worth card of the first row shows "Total net worth" with `folded.total` in `folded.currency` and the line "In <currency> at today's exchange rates · <n> currencies"; the last row of "By currency" (D2) is "Total at today's rates" (work first WF2, WF12). When `folded.complete` is `false` the card adds "Not counted: <currency> (no exchange rate)" or "(exchange rate too old)" for each such line, in the `attention` text colour, and the total row names the currencies it does not count (WF3, WF12). With one currency only, which is the reporting currency, the card reads "<currency> only", and the table has no value column, no share and no total row (WF13). |
| D109 | `/accounts/:id`, the tab Overview (page structure PS11). **A Custodial account** whose `valuedThrough` is set shows the section "Value and return" of [adviser-portal-performance.md](adviser-portal-performance.md) (RT1–RT13), from `GET /accounts/{id}/performance?from=` and not from the valuations call: a choice of four periods, opened on "90 days"; the chart of the value of each day of the answer, in the account's currency, oldest day first, with the hollow marker for `complete` `false` ("Some holdings were not valued on this day."), the contributed value as a reference line, a flow mark on each day with a deposit, a withdrawal or a transfer, and a second view with the return to date; and beside it the Return card. Above the plot the key figure "Value on <last date>" and no change line (RT3). With `valuedThrough` `null`: "Not valued yet. The first value appears two days after the account was opened.", and no read. **An External account** with a `valuedThrough` shows a chart "Value over the 90 days to <valuedThrough>" from `GET /accounts/{id}/valuations?from=&to=&pageSize=100` (`to` the account's `valuedThrough`, `from` 89 days before it), with a sentence under the title ([adviser-portal-closed-day-valuations.md](adviser-portal-closed-day-valuations.md) SD1–SD3), then "No return is shown: a return is worked out for Custodial accounts only." (RT18), and above the plot the key figure "Value on <last date>" and the change line since the first day (chart look CH8, CH9); one with `valuedThrough` `null` shows no chart and sends no request. On both, each date of the "Show figures" table links to `/accounts/:id/valuation?date=<date>` ([adviser-portal-valuation-of-a-day.md](adviser-portal-valuation-of-a-day.md) VD14). |

---

### Income on External accounts

Field rules: [external-income](../features/external-income.md). Calls: `POST /transactions/dividend` and `POST /transactions/interest` with `taxes` (D116), under the existing `/transactions` prefix, and the existing instrument and transaction reads; the BFF does not change.

| ID | Behaviour |
| --- | --- |
| D111 | On an External account the type selector of `/accounts/:id/transactions/new` (D18) offers "Dividend". The form has: an instrument picker; "Shares"; "Gross amount (<quote currency>)"; an optional "Amount per share (<quote currency>)"; "Company" ("New Zealand" / "Foreign", nothing preselected); "Imputation credit (<quote currency>)", shown only with New Zealand; a "Tax withheld" list where "Add tax" adds a row of Kind, Rate % and Amount (<quote currency>), up to three rows; only when the quote currency differs from the Account currency, a required "FX rate" labelled "1 <quote currency> = ? <Account currency>" (as D22); "Booked at"; optional Ex-date, Record date and Payment date; Memo and Reference. The Kind options follow the Company: New Zealand offers "RWT" and "NRWT", Foreign offers "Foreign tax" and "RWT". Under the list the form shows "Net <amount> <quote currency>" as display text; it does no other arithmetic and fills in no rate or amount. Submit posts `POST /transactions/dividend` with one `Idempotency-Key` per form open. A 400 is shown at its input; `errors.Taxes` under the list. The portal's copy of the matrix (D18) allows `Dividend` on an External account. A Custodial account never offers it. |
| D112 | On an External account the type selector of D18 offers "Interest", whose form has an "Amount (<Account currency>)" input (posting R20: either sign without tax), "Booked at", Memo, Reference and the "Tax withheld" list of D111, with amounts in the Account currency and Kind "RWT", "NRWT" or "Foreign tax". With at least one row the amount input is labelled "Gross interest" and must be above 0, and "Net <amount>" is shown under the list. The POST goes to `/transactions/interest` (D116) and carries `taxes` only when the list has a row. |
| D113 | `/transactions/:id` of a hand-entered dividend shows what D100 shows for a Custodial one, with these differences: the Source line (D26) reads "Entered by hand"; there is no link to a corporate action; the shares line reads "<quantity> shares × <amountPerShare>" or, with no amount per share, "<quantity> shares"; a date that was not entered is not shown; Reverse is offered by D27. A hand-entered `Interest` with tax shows Gross, each tax as "<kind label> <rate> %" with its amount, and Net. The transactions list and account activity show "Dividend <symbol>" or "Interest" with the net and "incl. tax <amount>" under it, as D61. |

### Backdated entries on External accounts

Field rules: [backdated-entries](../features/backdated-entries.md). Calls: `GET /transactions/{id}`, whose item has `security[].restated` and `ledgerReplay` (R31). The forms already show the sentence of a 400 under the empty `errors` key, so the new refusals need no change. D114 and D115 apply on both custody modes: on a Custodial account a fill or an in-kind transfer booked on its outside date can restate a later sale ([outside-date-booking](../features/outside-date-booking.md) R22, R23).

| ID | Behaviour |
| --- | --- |
| D114 | `/transactions/:id` lists the security legs of the item, each with its quantity and its cost in the cost currency. A leg with `restated` shows "Cost restated. Posted as <postedCost>." under its cost, the posted cost without its sign and with 2 decimal places ("Posted as 400.00."). For a TenantAdmin a leg with `restated` has a link "Ledger replay records" to the records of its holding (ledger check, LC17). |
| D115 | `/transactions/:id` of a Transaction with `ledgerReplay` shows "<subject> changed the cost of <restatedLegs> later sales." ("1 later sale" for one). The subject is "This reversal" on a `Reversal`, "This trade" on a Transaction with `execution`, "This transfer" on one with `inKindTransfer`, and "This entry" on every other. The transactions list shows no mark. For a TenantAdmin each security leg of such a Transaction has the link "Ledger replay records" of D114 (ledger check, LC17). |

### Period close

Field rules: [period-close](../features/period-close.md). Page scope, bindings and acceptance: [adviser-portal-period-close.md](adviser-portal-period-close.md) (CL1–CL15). It adds the route `/period-close` (TenantAdmin), the hint and the lower bound of "Booked at" on an External account (D19), the closed period in the Reverse conditions (D13, D27) and the label of the hold reason `PeriodClosed` (D77). The rows here are not repeated there.

### Valuation of a day

Field rules: [account-valuation](../features/account-valuation.md), [valuation-run](../features/valuation-run.md) and [cost-on-a-past-day](../features/cost-on-a-past-day.md). Page scope, bindings and acceptance: [adviser-portal-valuation-of-a-day.md](adviser-portal-valuation-of-a-day.md) (VD1–VD15). It adds the route `/accounts/:id/valuation` (TenantAdmin, Adviser), the link "Value on a day" at the head of the Holdings section of `/accounts/:id`, and a link from each date of the figures table of the account chart (D109). The Holdings table of `/accounts/:id` does not change. The rows here are not repeated there.

### Outside date booking

Field rules: [outside-date-booking](../features/outside-date-booking.md). Page scope, bindings and acceptance: [adviser-portal-outside-date.md](adviser-portal-outside-date.md) (OD1–OD10). It changes the "Booked at" cell of `/accounts/:id` and `/transactions` for a Transaction booked on its outside date, adds a "Booked at" line to `/transactions/:id`, gives D115 its subject, and adds the sentence of D59 and the notes of D60 and D62. It adds no route. The rows here are not repeated there.

### Ledger check

Field rules: [ledger-check](../features/ledger-check.md), [ledger-replay](../features/ledger-replay.md) and [tenant-admin-ledger-reads](../features/tenant-admin-ledger-reads.md). Page scope, bindings and acceptance: [adviser-portal-ledger-check.md](adviser-portal-ledger-check.md) (LC1–LC18). It adds the routes `/ledger-check`, `/ledger-replays` and `/ledger-replays/:id` (TenantAdmin), the nav item "Ledger check", whose place is that of [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md), a link from the Period close page, and the link of D114 and D115 to the records of a holding. It has no Repair action. The rows here are not repeated there.

### Stored days of an External account

Field rules: [closed-day-valuations](../features/closed-day-valuations.md). Page scope, bindings and acceptance: [adviser-portal-closed-day-valuations.md](adviser-portal-closed-day-valuations.md) (SD1–SD16). It adds no route. It gives an External account that has a stored day the chart of D109, shows the stored valuation of a stored day of either custody mode on `/accounts/:id/valuation`, and names the stored-through date on the Period close page. The rows here are not repeated there.

### Advisory fees

Field rules: [advisory-fee-accrual](../features/advisory-fee-accrual.md), [advisory-fee-collection](../features/advisory-fee-collection.md) and [advisory-fee-at-closure](../features/advisory-fee-at-closure.md). Page scope, bindings and acceptance: [adviser-portal-advisory-fees.md](adviser-portal-advisory-fees.md) (FA1–FA35). It adds the routes `/accounts/:id/advisory-fee` and `/accounts/:id/advisory-fee/charges/:chargeId` (TenantAdmin, Adviser) and `/fees/advisory-runs` and `/fees/advisory-runs/:id` (TenantAdmin), the "Advisory fee" section of `/accounts/:id`, the row "Advisory fee unpaid" of D44 and D69, the line of D45, D70 and D75, the filter of D6, the label of D26 and D51, and the fee of a closure on D54 and D55. The rows here are not repeated there.

### Work first and comparable currencies

Field rules: [net-worth](../features/net-worth.md) and [valuation-history](../features/valuation-history.md). Page scope, bindings and acceptance: [adviser-portal-dashboard-work-first.md](adviser-portal-dashboard-work-first.md) (WF1–WF15). It adds no route and no call. It gives `/dashboard` a first row with the "Waiting for someone" panel of a TenantAdmin, the net worth card and the chart of D107; the table "By currency" of D2, with the value of each currency in the reporting currency and its share of the total; and the format of every amount of the page. D2, D24, D107 and D108 point there. The rows here are not repeated there.

### Net worth in two parts, customers and holdings

Field rules: [net-worth](../features/net-worth.md) and [net-worth-breakdown-fold](../features/net-worth-breakdown-fold.md). Page scope, bindings and acceptance: [adviser-portal-dashboard-net-worth-parts.md](adviser-portal-dashboard-net-worth-parts.md) (NP1–NP16). It adds no route and no call. It gives the net worth card of `/dashboard` a parts bar and two lines, funds under management and External assets, each with its value in the reporting currency and its share; By customer one value per customer, the largest first, with the first 10 rows; By account type the value and the share; and Top holdings the value and the share in the order sent. D3, D4, D24 and D25 point there. The rows here are not repeated there.

### Accounts list

Field rules: [accounts](../features/accounts.md) and [accounts-list-filters](../features/accounts-list-filters.md). Page scope, bindings and acceptance: [adviser-portal-accounts-list.md](adviser-portal-accounts-list.md) (AL1–AL12). It adds no route. It gives `/accounts` a Customer column with a link to the customer; a search by account or customer name and the filters Type, Custody and Status beside "Unpaid advisory fee", each kept in the address; the Open accounts by default; "Clear filters" and three sentences for a list with no row; and the cash balance, the custody mode and the status in the visual language. D6 and D16 point there. The rows here are not repeated there.

### Place order page

Field rules: [orders](../features/orders.md). Page scope, bindings and acceptance: [adviser-portal-place-order.md](adviser-portal-place-order.md) (PO1–PO18). It adds no route and no call. It gives `/accounts/:id/order` two columns, the form at the left and the account at the right; Side as two segments; the instrument as one field with at most 8 matching rows under it; the order in words in the footer of the form beside "Cancel" and "Review order", and at Review; an Account card, a Cash card with "Available after this order is placed" for a buy, and a Holdings card with the quantity when the order is filled. The preview sentence, the limit sentence and the two calls of D70 stay. D70 points there. The rows here are not repeated there.

### Page pass

Page scope and acceptance: [adviser-portal-page-pass.md](adviser-portal-page-pass.md) (PP1–PP9). It adds no route and changes no word of a page but the form of an amount. It gives every status badge of the pages above the tone of its status, by the table of its "Tones"; the status of a corporate action, a portfolio, an advisory fee charge and a report execution as a status badge; `numeric` on every column of figures; every amount of money in the format of the portal; and the custody tag on the account page and the customer page (D16). It is landed one nav group at a time ("Passes landed" there). The rows here are not repeated there.

### Page structure

Page scope and acceptance: [adviser-portal-page-structure.md](adviser-portal-page-structure.md) (PS1–PS36). It names the secondary navigation of the portal, page tabs, and divides the pages above by it. The account page has the tabs Overview, Holdings, Activity, Valuation, Advisory fee and Settings under a header that names the Customer, with each action on the tab of what it changes and every Transaction of the account on Activity, with a pager. The customer page has the tabs Accounts, Performance, Tax details, Bank accounts and Reports. Interest, the ledger check and the two reconciliations each have two tabs, and Fees a third. The page of a portfolio is read, with its form at `/portfolios/:id/edit`. The form of a new Transaction names its type in the title and groups the types. Each row above that places a block names its tab; no field, column or sentence of a block changes. Its one server change is [reports](../features/reports.md) R18.

### Performance pages

Field rules: [account-performance](../features/account-performance.md), [customer-performance](../features/customer-performance.md) and [performance-report](../features/performance-report.md) R1–R4. Page scope, bindings and acceptance: [adviser-portal-performance.md](adviser-portal-performance.md) (RT1–RT20). It adds the route `/customers/:id/performance`, the tab Performance of the customer page, and two calls under the existing `/accounts` and `/users` prefixes: `GET /accounts/{id}/performance` and `GET /users/customers/{id}/performance`. On the tab Overview of a Custodial account it puts the section "Value and return" where the chart of D109 was: four periods, the value chart with the contributed value and the flow marks, the return to date as a second view, and a card with the time-weighted and the money-weighted return, after and before advisory fees. The tab Performance has the same section for the Custodial accounts of the Customer together, in the reporting currency, with the return of each month and of each account. The rows here are not repeated there.

### Due diligence pages

Field rules: [due-diligence-records](../features/due-diligence-records.md), [due-diligence-evidence](../features/due-diligence-evidence.md) and [due-diligence-decision](../features/due-diligence-decision.md). Page scope, bindings, words and acceptance: [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) (DD1–DD29), accepted 2026-12-14 and landed 2026-12-14. It adds the tab Due diligence of the customer page with five routes under it; a column, the mark Restricted and three filters on the Customers list; for a TenantAdmin a count on the nav item Customers and a line in "Waiting for someone"; the reason beside a Custodial account that cannot be opened or reopened (D17, D21, and the action Reopen of the account page); and the label of `CustomerRestricted` on the Bank receipts pages (D34, D35). Calls: the routes under `/users/customers/{customerId}/due-diligence` and `/restrictions`, `GET /users/customers` with its filters, and `GET /countries`, for which the BFF gains a prefix ([bff-adviser-portal.md](../features/bff-adviser-portal.md) R20, with R25 and R26 for a copy).

### Transaction create routes

Field rules: [transaction-create-routes](../features/transaction-create-routes.md) (§4, §8, §9). Calls: the create route of each type under the existing `/transactions` prefix; the BFF does not change (R26 there). The page `/accounts/:id/transactions/new`, its type selector with five groups, its fields and its labels stay. D116–D118 change what D10–D12, D14, D22 and D112 send and show.

| ID | Behaviour |
| --- | --- |
| D116 | `/accounts/:id/transactions/new` sends each type to its own create route: `transfer-in`, `transfer-out`, `interest`, `buy`, `sell`, `stock-in`, `stock-out`, `split`, `bonus`, `scrip`, and `dividend` as today. The body has no `type`. A type with one instrument sends `instrumentId`, `quantity` and, where the type takes them, `price` and `cost` at the top level; there is no `security` list. Each route's request is added to the page in the cut that moves its family. |
| D117 | "Transfer out" takes the amount as a number above 0, with the label "Amount (<Account currency>)", as "Transfer in". The form refuses 0 or less at the input with "Amount must be greater than 0." before it sends. The sentence "Amount sign is not valid for this transaction type." goes. The ledger pages still show a transfer out as a negative amount. |
| D118 | A 400 at `errors.Price`, `errors.Fee` or `errors.FxRate` is shown at its input, as D22 showed `errors["Security[0].Price"]` before. Every other key, `errors.AccountId` among them, is shown in the form's message list, as today. |

## Tests

Portal tests assert routes, role visibility, and that the Dashboard consumes the net-worth shape. Do not re-prove backend isolation or net-worth aggregation rules here.

---

## Still open

- Multi-instrument tickets, lots, realized-gain views.
- Instruments management UI (Back Office / Scalar only; not this portal).
- Instrument typeahead search (later independent small feature; existing list `search` is enough for a simple picker now). It also covers a firm with more than 100 enabled instruments, which Place order cannot find today ([adviser-portal-place-order.md](adviser-portal-place-order.md), "Found while writing").
- A "Try again" action beside "Mark resolved" in the fills table of D77 for a break held with `PeriodClosed`, with what to do first and how the try ended (roadmap PA13; `POST /orders/{id}/fills/{fillId}/retry-break`, [broken-trade-retry](../features/broken-trade-retry.md) R5, R9). The sentence of CL14 stays until then: a reopening still reverses nothing by itself.

---

## History

What changed in this file after it was accepted. Each row is a subsection of "Acceptance (D)" above. The text of each change is in git (`git log -p -- docs/adviser-portal/adviser-portal-dashboard.md`).

| Date | With | Section |
| --- | --- | --- |
| 2026-11-17 | [account-custody-mode](../features/account-custody-mode.md) | Account custody mode |
| 2026-11-17 | [custody-modes](../features/custody-modes.md) | Custody modes |
| 2026-11-18 | [tenant-custody-modes](../features/tenant-custody-modes.md) | Tenant custody modes |
| 2026-11-18 | [external-caller-numbers](../features/external-caller-numbers.md) | External caller numbers |
| 2026-11-18 | [custody-mode-grouping](../features/custody-mode-grouping.md) | Grouping by custody mode |
| 2026-11-19 | [transaction-source](../features/transaction-source.md) | Transaction source |
| 2026-11-19 | [adjustments](../features/adjustments.md) | Adjustments |
| 2026-11-20 | [client-money-accounts](../features/client-money-accounts.md) | Client money accounts and deposit references |
| 2026-11-20 | [deposit-matching](../features/deposit-matching.md) | Bank receipts and deposits |
| 2026-11-20 | [withdrawals](../features/withdrawals.md) | Bank accounts and withdrawals |
| 2026-11-21 | [bank-returns](../features/bank-returns.md) | Receipt returns, recalls and other debit lines |
| 2026-11-21 | [bank-reconciliation](../features/bank-reconciliation.md) | Bank reconciliation |
| 2026-11-22 | [account-closure](../features/account-closure.md) | Account closure |
| 2026-11-22 | [interest-run](../features/interest-run.md) | Interest run |
| 2026-11-22 | [corporate-actions](../features/corporate-actions.md) | Corporate actions |
| 2026-11-23 | [orders](../features/orders.md) | Orders and settlement |
| 2026-11-23 | [trade-settlement](../features/trade-settlement.md) | Trade settlement and broken trades |
| 2026-11-23 | [rebalances](../features/rebalances.md) | Rebalance through orders |
| 2026-11-24 | [migration-batches](../features/migration-batches.md) | Migration batches |
| 2026-11-24 | [in-kind-transfers](../features/in-kind-transfers.md) | In-kind transfers |
| 2026-11-24 | [dividends](../features/dividends.md) | Dividends |
| 2026-11-25 | [adjustment-review](../features/adjustment-review.md) | Adjustment review |
| 2026-11-26 | [valuation-history](../features/valuation-history.md) | Valuation history |
| 2026-11-26 | — | The amendments became the subsections above, and the rows they changed (D10, D15, D18, D26, D27, D29, D31, D39, D44, D53, D69) now state the current behaviour. No behaviour changed |
| 2026-11-27 | [external-income](../features/external-income.md) | Income on External accounts |
| 2026-11-29 | [backdated-entries](../features/backdated-entries.md) | D12: the label of the split form. Backdated entries on External accounts (D114, D115) |
| 2026-11-29 | [reverse-in-any-order](../features/reverse-in-any-order.md) | D13: the refusals of a reverse |
| 2026-11-30 | [adviser-portal-period-close](adviser-portal-period-close.md) | Routes: `/period-close`. D13, D27: not offered in the closed period. D19: the hint and the lower bound of "Booked at". D77: `PeriodClosed`. Period close |
| 2026-11-30 | [adviser-portal-valuation-of-a-day](adviser-portal-valuation-of-a-day.md) | Routes: `/accounts/:id/valuation`. D109: the dates of the figures table link to the day. Valuation of a day |
| 2026-11-30 | [adviser-portal-outside-date](adviser-portal-outside-date.md) | Routes: "Booked at" on `/accounts/:id`, `/transactions` and `/transactions/:id`. D59: the sentence. D60, D62: the notes. D114, D115: both custody modes; D115 names the flow. Outside date booking |
| 2026-11-30 | [adviser-portal-ledger-check](adviser-portal-ledger-check.md) | Routes: `/ledger-check`, `/ledger-replays`, `/ledger-replays/:id`. D114, D115: the link to the records for a TenantAdmin. Ledger check |
| 2026-12-01 | [adviser-portal-closed-day-valuations](adviser-portal-closed-day-valuations.md) | D109: the chart of an External account that has a stored day. Stored days of an External account |
| 2026-12-02 | [adviser-portal-advisory-fees](adviser-portal-advisory-fees.md) | Routes: the two account routes and the advisory fee runs. D6: the filter. D26: `AdvisoryFeeRun`. D44, D69: the unpaid fee and "Available" below 0. D45, D70, D75: the line on the forms. D51: `TradeFees`, `AdvisoryFees`. D54, D55: the fee and the waive option of a closure. Advisory fees |
| 2026-12-03 | [adviser-portal-visual-language](adviser-portal-visual-language.md) | Orders and settlement, D71: "Needs attention" is a status of tone `attention`. Dividends, D95: the difference has the `attention` text colour |
| 2026-12-03 | [adviser-portal-nav-groups](adviser-portal-nav-groups.md) | Interest run, D59: the place of the nav item is that file's. Ledger check: the same |
| 2026-12-03 | [adviser-portal-dashboard-work-first](adviser-portal-dashboard-work-first.md) | Current slice: no recent activity. Routes: `/dashboard`. D2, D24, D107, D108. Work first and comparable currencies. Still open: the widget layout is decided |
| 2026-12-03 | [net-worth-breakdown-fold](../features/net-worth-breakdown-fold.md) | D3: the top holdings in the order sent, the largest value in the reporting currency first, at most 10. Still open: the limit is decided |
| 2026-12-03 | [adviser-portal-dashboard-net-worth-parts](adviser-portal-dashboard-net-worth-parts.md) | Routes: `/dashboard`. D3, D4: the value in the reporting currency. D24, D25: the two lines of the net worth card. Net worth in two parts, customers and holdings. Still open: UI5 is decided |
| 2026-12-03 | [adviser-portal-accounts-list](adviser-portal-accounts-list.md) | Routes: `/accounts`. D6: the list is that file's. Account custody mode, D16: the filter and the tag. Accounts list |
| 2026-12-03 | [adviser-portal-place-order](adviser-portal-place-order.md) | Routes: `/accounts/:id/order`. Orders and settlement, D70: Side as two segments, the instrument as one field with a list, "Review order"; the layout, the account column and the order in words are that file's. Place order page. Still open: the instrument typeahead also covers a firm with more than 100 instruments |
| 2026-12-03 | [adviser-portal-page-pass](adviser-portal-page-pass.md) | Account custody mode, D16: the custody tag on the customer page and the account page. Page pass |
| 2026-12-04 | [adviser-portal-page-structure](adviser-portal-page-structure.md) | Routes: the customer page and the account page in page tabs, with their new routes; the tabs of Interest, the ledger check, the two reconciliations and Fees. D5, D6, D18, D32, D40, D44, D55, D58, D59, D60, D62, D69, D86, D99, D105, D109: the tab of each block; the nav label "Interest". Page structure |
| 2026-12-04 | [names-not-ids](../fixes/names-not-ids.md) | Routes: `/transactions` and `/transactions/:id` name the legs. D7: the filters chosen by name |
| 2026-12-05 | [adviser-portal-chart-look](adviser-portal-chart-look.md) | Valuation history: the charts in the chart look, a day read through the whole plot, an incomplete day dashed. D107: the change line and no key figure. D109: the key figure and the change line. Chart look |
| 2026-12-06 | [adviser-portal-performance](adviser-portal-performance.md) | Routes: `/customers/:id/performance`; the section on the tab Overview. D5: five tabs. D109: the section "Value and return" of a Custodial account, from the performance read, with no change line; the sentence of an External account. Valuation history: the calls. Performance pages. Still open: the chart on the customer page goes |
| 2026-12-06 | [transaction-create-routes](../features/transaction-create-routes.md) | Backend prerequisites and Routes: the create route of each type. D10–D12, D14: each form posts to its route with no `type`. D22: `price` at the top level, the 400 at `Price`. D112: `POST /transactions/interest`. Transaction create routes (D116–D118) |
| 2026-12-09 | [trade-confirmation](../features/trade-confirmation.md) | Orders and settlement, D72 and D74: the documents of a fill, by adviser-portal-reports D126 and D127. Accepted, not landed |
| 2026-12-11 | [custodian-reconciliation-report](../features/custodian-reconciliation-report.md) | D92: no PDF button on the run page; the report of a run is asked for on `/reports`, by adviser-portal-reports D131. Accepted, not landed |
| 2026-12-11 | — | D63, D101: the label of `TaxWithheld` is "Tax withheld from customers' interest and dividends", as the PDF of the Bank Reconciliation Report prints it; the item counts the tax of dividends since dividends R45. No other change |
| 2026-12-14 | [adviser-portal-due-diligence](adviser-portal-due-diligence.md) | Routes: the tab Due diligence and the routes under it. D5: six tabs. D17, D21: the Custodial option for a Customer who is restricted or not approved. D34: the label of `CustomerRestricted`. Due diligence pages. Accepted, not landed |
| 2026-12-14 | [adviser-portal-due-diligence](adviser-portal-due-diligence.md) | Landed: the routes of the tab Due diligence, D5 (six tabs), D17, D21 and D34 as built. No rule changed |
| 2026-12-18 | [adviser-portal-due-diligence-entities](adviser-portal-due-diligence-entities.md) | D58: the rate select lists the rates of the read, and the sentence of a company. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-entities](adviser-portal-due-diligence-entities.md) | Landed: D58 as built. No rule changed |
| 2027-01-01 | [adviser-portal-fund-tax](adviser-portal-fund-tax.md) | D58: the section "Investor rate for managed funds" under the tax details. Accepted, landed 2027-01-01 |
| 2026-12-18 | [adviser-portal-due-diligence-file.md](adviser-portal-due-diligence-file.md) | D17, D21, D33: the New account form and "Reopen" for a Customer with an end of the business relationship in force. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-file.md](adviser-portal-due-diligence-file.md) | Landed: the clauses of D17, D21 and D33 as written. No rule changed |
| 2026-12-18 | [adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) | The routes `/accounts/:id`, `/transactions/:id`, `/withdrawals/:id` and `/transfers/:id`: what a ComplianceOfficer sees. Accepted, not landed |
| 2026-12-18 | [adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) | Landed: what a ComplianceOfficer sees on `/accounts/:id`, `/transactions/:id`, `/withdrawals/:id` and `/transfers/:id`, as written. No rule changed |
| 2027-01-01 | [adviser-portal-fund-tax-statements](adviser-portal-fund-tax-statements.md) | D58: the words of the item IRD number, its actions, and the two sentences of the form. Accepted, landed 2027-01-01 |
| 2027-01-02 | [dividends.md](../features/dividends.md) R49 changed: D98, a pointer to the match of a receipt of a managed fund |
| 2027-01-02 | [dividends.md](../features/dividends.md) §4.14: D133, the end of a dividend; D95, the section "Managed funds"; D98, a dividend that no account of a customer waits for is not listed |
