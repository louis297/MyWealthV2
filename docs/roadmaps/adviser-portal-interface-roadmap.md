---
title: Adviser Portal interface roadmap
status: note
language: en
created: 2026-12-03
updated: 2026-12-05
related:
  - ../README.md
  - ../adviser-portal/README.md
  - ../adviser-portal/adviser-portal.md
  - ../adviser-portal/adviser-portal-dashboard.md
  - ../adviser-portal/adviser-portal-visual-language.md
  - ../adviser-portal/adviser-portal-nav-groups.md
  - ../adviser-portal/adviser-portal-dashboard-work-first.md
  - ../adviser-portal/adviser-portal-dashboard-net-worth-parts.md
  - ../adviser-portal/adviser-portal-accounts-list.md
  - ../adviser-portal/adviser-portal-place-order.md
  - ../adviser-portal/adviser-portal-page-pass.md
  - ../adviser-portal/adviser-portal-control-widths.md
  - ../adviser-portal/adviser-portal-page-structure.md
  - ../adviser-portal/adviser-portal-advisory-fees.md
  - ../adviser-portal/frontend-conventions.md
  - ../customer-portal/customer-portal.md
  - ../customer-portal/customer-portal-look.md
  - ../features/net-worth-breakdown-fold.md
  - ../features/accounts-list-filters.md
  - ../features/net-worth.md
  - ../features/valuation-history.md
  - ../features/custody-mode-grouping.md
  - ../features/accounts.md
  - ../features/orders.md
  - ../adr/0003-react-redux-typescript-vite-tailwind-frontend.md
---

# Adviser Portal interface roadmap

This document plans a redesign of the Adviser Portal interface: one visual language, a nav in groups, a Dashboard that puts work first and shows figures that can be compared, and two page layouts (the accounts list and Place order).

It starts from a design review on 2026-12-03. Two directions were drawn for three pages (Dashboard, Accounts, Place order): **A**, dense, in the manner of a ledger, and **B**, spacious, with a serif display face. A was chosen and revised into **A′**. The mockups are on a design canvas, private to the owner: <https://claude.ai/artifact/QCGkRuLtJcnbs5uyWBHLuF>. This document stands without the canvas: §10 writes down what the mockups show.

It was written to answer one question first: is this one spec or several? The answer is several (§1). The rest of the document plans them.

How to use this document:

- It is a `note`, not a build contract. Each item in §5 needs its own discussion and spec before any work starts. Do not create routes, handlers, components or theme tokens from this file.
- Names in this file are working names. They become glossary terms only when a spec adopts them.
- Ids in this file: `U` for a principle, `UI` for an item, `K` for a decision of the review, `Q` for a question of §7.2. `D` is not used here, because `D` is the id of an acceptance row of the Dashboard contract.
- The decisions in §7.1 were made in the review. The questions in §7.2 were decided on 2026-12-03, every one as recommended. The spec that first needs a decision writes it as a rule and may refine it.
- §10 holds material for the specs: values and layouts taken from the mockups. They are working values, to be checked together and then moved into the spec that owns them. Every figure in the mockups is illustrative; no spec takes a number from them.
- The order in §8 is a recommendation. When an item gets a spec, or lands, update its row in §8.

---

## 1. Assessment: one spec or several

**Several: two Feature Specs and ten portal specs** (UI1, UI2, UI3, UI5, the page of UI6, UI7, UI8, UI10, UI11 and UI12, UI10 and UI11 added on 2026-12-04 and UI12 on 2026-12-05), and one more for UI9, in `customer-portal/`, accepted and landed on 2026-12-05. UI11 has a server part and no Feature Spec: one optional parameter, a rule added to [reports](../features/reports.md) in place. The plan first counted one Feature Spec; the server part of UI6 became a second, small one when its spec was written (2026-12-03). It planned no spec for the page pass; UI8 got one when the pass was looked at (2026-12-03), because the tone of each status is a decision that the visual language leaves open. Reasons:

1. **Two kinds of doc own the work.** A portal spec does not invent a route or a field ([README](../README.md), "What each kind of doc owns"). The fold of the breakdowns (UI4) changes a response of `webapi`, so it is a Feature Spec with isolation tests. So is the server part of the accounts list (UI6): a field, a filter and what the search matches. Everything else is page work.
2. **The dependency is uneven.** Most of the redesign needs no server change (§2 shows that the value of each currency in the reporting currency is already sent). Three figures of the Dashboard do. One spec would hold the page work back until the server part is accepted.
3. **An accepted spec is a build contract.** One spec would fix the nav, the theme, three page layouts and a response shape together. Each of these can be discussed, accepted and landed alone, and a mistake in one does not reopen the others.
4. **Different docs own the rules today.** The Dashboard and Place order are rows of [adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md) (`D2`, `D3`, `D24`, `D70`, `D107`, `D108`). The nav order is spread over the specs that each added an item. The style has one line in [frontend-conventions.md](../adviser-portal/frontend-conventions.md). Each spec here changes its owner in place.
5. **Different tests.** A layout or a nav group is asserted by a portal test (text, order, role). A colour is not. The fold is asserted on the server from a worked example.

---

## 2. Where we start (2026-12-03)

| Area | Today | Where |
| --- | --- | --- |
| Shell | The shadcn `Sidebar` (inset, folds to an icon rail) and a header with the firm name, the tenant code, the user's name, a role badge, the theme toggle and Sign out | `src/AdviserPortal/src/layouts/ShellLayout.tsx` |
| Nav | One group, "Navigate", with 25 items in one flat list, each with an icon. An item is shown by role. The order was set item by item by the spec that added each one ("after Transactions", "under Fees") | `ShellLayout.tsx`, `features/session/roles.ts` |
| Current item | An item is current when the path is its route or starts with it. Two pages mark none: Interest runs (`/interest/runs`) and the ledger replay records (`/ledger-replays`), each reached from the page of another item | `ShellLayout.tsx` |
| Page title | Each page draws its own title with `PageHeading`, which also holds a description and the action buttons of the page. 78 pages use it. The header bar holds no title | `components/portal.tsx` |
| Counts in the nav | Three items show a count for a TenantAdmin: Transfers (status `Requested`), Custody movements (`Unmatched`), Adjustments (`Requested`). The shell sends three list calls with `pageSize=1` | Dashboard contract D88, D90, D103 |
| Theme | The shadcn neutral tokens (greys in `oklch`, `--radius: 0.45rem`), Inter, a light and a dark set with a toggle. The Customer Portal has the same setup in its own tree | `src/AdviserPortal/src/index.css` |
| Style rule | "Tailwind utilities only. No second CSS-in-JS stack." No rule about colour, density or type | frontend-conventions, "Style" |
| Tables and statuses | Already compact: table text 12 px, controls 28 px high. No table aligns a number right. A status is a `StatusBadge` (35 uses), grey or outlined by its word. A warning is an amber text class written in the page, in nine places | `components/ui/table.tsx`, `components/portal.tsx` |
| Amounts | "1,250.00 NZD": the amount, then the code, with the decimal places of the currency | `shared/format/money.ts` |
| Dashboard, totals | A table per currency: Cash, Holdings, Assets, Liabilities, Net (D2). Under it one line, "Total in NZD: … at today's exchange rates" (D108) | `features/dashboard/NetWorthView.tsx` |
| Dashboard, amounts | Printed as the server sent them, with no grouping and no fixed decimals ("5000"). By customer and By account type write the code before the amount ("NZD 6000") | `NetWorthView.tsx` |
| Dashboard, custody | "Funds under management" and "External assets", each as a list of totals per currency (D24), then the chart of funds under management (D107) | Dashboard contract |
| Dashboard, breakdowns | By customer (name, net per currency), By account type, Top holdings (symbol, quantity, market value, currency). Top holdings is sorted by market value, each in its own currency, so 645,150,132 JPY is listed above 6,799,085.27 USD. UI4 ranks it by the value in the reporting currency and cuts it to 10 ([net-worth-breakdown-fold](../features/net-worth-breakdown-fold.md) R10, R11) | net-worth, "Breakdown sort" |
| Dashboard, recent activity | The contract lists a recent activity widget ("Current slice" In, and the route table). The page shows none | Dashboard contract; `DashboardPage.tsx` |
| The fold | `folded` on the two net-worth reads: the total in the reporting currency, and for each currency a line with its `value` in the reporting currency, its `status` and the rate used. The breakdowns are not folded; UI4 folds them ([net-worth-breakdown-fold](../features/net-worth-breakdown-fold.md)) | net-worth R6 and Out; valuation-history R10, R11, R14, R15 |
| Accounts list | Name, Type, Custody, Currency, Cash balance, Status. One filter, the checkbox "Unpaid advisory fee". A list item has `customerId` and no customer name. The route already takes `enabledOnly`, `customerId`, `type`, `custodyMode` and a search by the account's name; it cannot ask for the Closed accounts alone. The cash balance is printed as sent. UI6 adds the name, the search by it and a `status` filter ([accounts-list-filters](../features/accounts-list-filters.md)) | `features/accounts/AccountsListPage.tsx`; accounts R17 |
| Place order | One column, at most 512 px wide: Side, a search field and an Instrument select, Quantity, Memo, the preview sentence of D70, then Review and Confirm. The page does not name the account. The instrument item has no price, and the list of a buy is the first 100 enabled instruments, filtered in the page. UI7 draws the two columns ([adviser-portal-place-order](../adviser-portal/adviser-portal-place-order.md)) | `features/orders/PlaceOrderPage.tsx`; `features/instruments/instrumentsApi.ts` |

Two things in this table disagree with what the review assumed, and the plan follows the table:

- The mockup notes say the server sends only the folded total. It also sends the value of each currency (`folded.currencies[].value`), so the "In NZD" column and the share of each currency need no server change.
- The mockups leave out By account type and the theme toggle. Both stay (Q1, Q8).

---

## 3. Target

The redesign is done when these hold in the Adviser Portal:

| # | Target | Items |
| --- | --- | --- |
| T1 | Every page uses one set of colours, type sizes, table and form measures, in a light and a dark theme, through the shared components. A status has the tone of what it asks of the reader, a column of figures is aligned right, and an amount has one format. A control has the width of what it holds, and a button the width of its words | UI1, UI8, UI10 |
| T2 | The nav shows its items in named groups that fold, and a user finds a page by the kind of work | UI2 |
| T3 | The Dashboard answers three questions in its first row: what waits for someone, what the firm's customers are worth in one currency, and how funds under management have moved | UI3, UI5 |
| T4 | No list on the Dashboard ranks or lines up amounts of different currencies as if they could be compared | UI3, UI4, UI5 |
| T5 | A user who places an order sees, before Review, what the order does to the cash and the holding, and reads the order in words beside the button | UI7 |
| T6 | The accounts list says whose account each row is, and can be narrowed by type, custody mode and status | UI6 |
| T7 | A page holds one job. A subject with several jobs (an account, a Customer, the reports) has a secondary navigation, page tabs with an address each, and it is the one way to reach a page beside another | UI11 |

---

## 4. Principles

Working rules the plan assumes. Each is open to change in the spec that first needs it.

| # | Principle | Why |
| --- | --- | --- |
| U1 | **Density is a feature.** The Adviser Portal is a tool used every day to scan and compare rows. Rows are compact, and a page shows as many as fit. | The review counted them: direction A shows 15 account rows in 1,080 px, direction B 12 rows in 1,160 px. |
| U2 | **Work first.** What waits for someone is shown before any figure, and once. | In direction A the same count was in the nav, in a key figure and in a list. |
| U3 | **Amounts side by side can be compared.** A list of amounts in several currencies also gives each one in the reporting currency, and a ranking uses that value. | A sort by market value "in its own currency" puts a holding in JPY first because the number is long. |
| U4 | **A total shows its parts.** Net worth is shown with funds under management and External assets, and each part has its share. | 55.8M beside 3.6M with no word on how they relate makes the reader ask which is wrong. |
| U5 | **Say the action in words where it is committed.** | The transfer and conversion forms already do this at Review (Dashboard contract, routes `/accounts/:id/transfer`, `/accounts/:id/convert`). |
| U6 | **Show what the action leaves.** Before Review a form shows the figure after the action beside the figure now. | A user checks "what is left", not the arithmetic. |
| U7 | **One visual language, in tokens.** Colour, radius and type are theme tokens and shared components. A page does not carry its own colours. | The portal has about 30 feature folders. A rule that lives in each page is not kept. |
| U8 | **No invented number.** A currency that is not folded has no value in the reporting currency and no share; the page says it is not converted. | valuation-history R11; valuation roadmap H5. |
| U9 | **Colour never alone.** A status has a word. Two colours that must be told apart also differ in lightness. | Colour blindness; the dark theme; print. |
| U10 | **Pages change in place.** A spec here edits the rows of the contract that owns the page; ids stay. | [README](../README.md), "Current design, not history". |
| U11 | **The server folds, the page does not.** A page shows a value in the reporting currency only when the server sent it. | One rounding rule (valuation-history R10); the Customer Portal reads the same routes. |

---

## 5. Items

### UI1. Visual language

- **What:** the colours, type sizes, radius, table and form measures and status colours of direction A, as theme tokens and as the defaults of the shared components (`components/ui`), in a light and a dark set.
- **Why first:** every other item draws new layouts. Drawing them in the old look and restyling them later is the same work twice.
- **Changes:** the token values in `index.css`; the defaults of the table, card, badge, button and field components; a numeric cell style (right-aligned, tabular figures); the status badge colours with their meanings. No route, no page contract row.
- **Server change:** none.
- **Depends on:** nothing.
- **Decided:** the dark theme stays, with a set of its own (Q1); the rules live in a doc of their own under `adviser-portal/` (Q2); a headline amount has the portal's format (Q9).
- **Also decide:** the values of the dark set; what a test asserts for a visual rule (recommended: structure, text and the class that names a status, never a colour value); whether `--radius` moves from 0.45rem to the 8 px and 6 px of §10.1.
- **Material:** §10.1.
- **Spec:** [adviser-portal-visual-language.md](../adviser-portal/adviser-portal-visual-language.md), accepted and landed 2026-12-03, with every point as recommended. It sets: the token values of both sets as hex, with five status tones, a count and a tint of the primary colour; table text of 13 px and a `numeric` cell; controls unchanged, because the portal is already more compact than the mockups assumed; the tone on the existing `StatusBadge`; the orders table, the nav count and the amber texts as first uses; a test that feature code names no colour and a test of the contrast of every text colour. Its "Where this differs from the mockups" lists the working values of §10.1 it changes.

### UI2. Nav groups

- **What:** the nav items in seven named groups in place of one flat list. A group folds. A folded group shows the sum of the counts of its items.
- **Changes:** `ShellLayout`; the order of every item, stated once in one place; the group of the current page stays open. Roles do not change: an item is shown as today, and a group with no visible item is not shown.
- **Server change:** none.
- **Depends on:** UI1 for its look only.
- **Decided:** the groups and their names (Q6); the icons and the icon rail stay (Q3); Profile moves to a menu on the user's name (Q4); every group starts open and the state is kept in the browser (Q5).
- **Also decide:** whether the page title moves into the header bar, as the mockups draw it (today each page shows its own title).
- **Amends:** the rows that place a nav item by its neighbour, in the Dashboard contract (D59, D64, D71 and the like) and in adviser-portal-period-close (CL1), adviser-portal-ledger-check (LC1), adviser-portal-portfolios, adviser-portal-reports, adviser-portal-fees, adviser-portal-advisory-fees: each keeps its item and its role, and points to the new spec for the place.
- **Material:** §10.2.
- **Spec:** [adviser-portal-nav-groups.md](../adviser-portal/adviser-portal-nav-groups.md), accepted and landed 2026-12-03, with every point as recommended. It sets: the 24 items in seven groups with one order, stated in one table; a group that folds from its label, with the folded groups kept in `localStorage`; the group of the current page open whatever is kept, and not to be folded; the sum of its counts on a folded group; every item on the icon rail whatever is folded; Interest runs and the ledger replay records marking the item they are reached from; a menu on the user's name with Profile and Sign out; and a rule that a later spec places its nav item in that file. It answers "Also decide": each page keeps its title. It refines Q6 in one name: the second group is "Customers and accounts", because the glossary keeps "Client" for the firm. Of the docs under "Amends", only the Dashboard contract (D59), period close, ledger check and fees name a place; portfolios, reports and advisory fees name none and do not change.

### UI3. Dashboard: work first and comparable currencies

- **What:** the part of the new Dashboard that needs no server change. A first row with the net worth total, the chart of funds under management and a "Waiting for someone" panel. The per-currency table with two more columns, the value in the reporting currency and the share of the total, sorted by that value.
- **Changes:** D2 (the table: columns, order, the total row), D108 (the line under the table becomes the total row and the headline figure), D107 (the place of the chart), D24 (the place of the two figures, until UI5 replaces their form), a new row for the panel. The counts come from the three calls the shell already makes.
- **Server change:** none. The value of a currency is `folded.currencies[].value`; its share is that value over `folded.total`.
- **Depends on:** UI1.
- **Decided:** the panel has the three counts of the nav, and an Adviser sees no panel (Q7); By account type stays and recent activity leaves the contract (Q8).
- **Also decide:** a currency whose `status` is not `Folded` (recommended: no value, no share, listed last, with the words of D108).
- **Material:** §10.3.
- **Spec:** [adviser-portal-dashboard-work-first.md](../adviser-portal/adviser-portal-dashboard-work-first.md), accepted and landed 2026-12-03, with every point as recommended. It sets: a first row with the panel, a net worth card with the folded total, and the chart; the panel first in the document and at the right at a wide window, with every queue listed also at 0, read from the store of the shell; the table By currency with Cash, Holdings, Net, the value in the reporting currency and the share to one decimal, the largest value first, and a total row; no Assets column, and a Liabilities column only when there is one; a currency that is not folded listed last as "Not converted", and named in the card and in the label of the total row; no value column and no total row when the only currency is the reporting currency, as D108 today; every amount of the page formatted and in numeric cells; a key figure and a share bar as shared components. It answers "Also decide" as recommended. Its "Where this differs from the mockups" says what it does not take from §10.3: the date beside the title, and the counts of customers and advisers.

### UI4. Fold of the breakdowns

- **What:** the two net-worth reads give, for each entry of `byCustodyMode`, `byCustomer` and `byAccountType` and for each item of `topHoldings`, its value in the Tenant's reporting currency at today's rates, with the same rules as the top-level `folded`. `topHoldings` is ranked by that value.
- **Why its own item:** it is the one server change. It closes "An FX fold of the breakdowns" (net-worth, Out) and changes a locked sort (net-worth, "Breakdown sort").
- **Changes:** the net-worth reader; `FxFold.Compute` reused per entry; isolation tests unchanged in kind; a worked example with three currencies, one of them with no fresh rate.
- **Depends on:** nothing. It can run beside UI1 to UI3.
- **Decided:** an entry that is partly folded, an unpriced holding and the rank of a holding that is not folded (Q10).
- **Also decide:** the limit on `topHoldings` (Q10 leaves the number to the spec); whether the Customer route gets the same fields (recommended: yes, it is the same reader); whether a share is sent or worked out by the page (recommended: the page divides two values the server sent).
- **Amends:** net-worth (R6, Out, §8.1, "Breakdown sort"), custody-mode-grouping, valuation-history (R14, R15), api-design.
- **Spec:** [net-worth-breakdown-fold.md](../features/net-worth-breakdown-fold.md), accepted and landed 2026-12-03, with every point as recommended. It sets: a `folded` on each entry of `byCustomer`, `byAccountType` and `byCustodyMode`, in the shape and by the rules of the top-level `folded`, over the entry's net per currency; a `folded` `{ status, fx, value }` on each item of `topHoldings`; one rate row per currency for the whole read, so that a currency is converted everywhere in the response or nowhere; `topHoldings` ranked by the value in the reporting currency, the holdings that are not folded after the folded ones, and cut to 10; no limit and no new sort on the other breakdowns; no route, parameter, permission, script or Domain type. It answers "Also decide" as recommended: the limit is 10, the Customer route gets the same fields, and no share is sent. It refines Q10 in two places: a holding with no price has a value only when its currency is folded, and the holdings that are not folded are ranked by currency code and then by market value, so that amounts of two currencies are never ranked against each other. Its "Found while writing" says what a reader of the plan should know: each entry is rounded on its own, so the entries of a breakdown add up to the total only to within a minor unit; and both portals show `topHoldings` in the order sent, so the new order and the cut reach the Adviser Portal Dashboard and the Customer Portal Dashboard when UI4 lands, before UI5.

### UI5. Dashboard: net worth in two parts, customers and holdings

- **What:** the part of the new Dashboard that reads UI4. The net worth card shows the total with its two parts, funds under management and External assets, each with its value and its share, and a bar of the two shares. By customer shows one value per customer in the reporting currency, with the amounts per currency under the name. Top holdings gains the value and the share, in the server's new order.
- **Changes:** D3, D4, D24, D25 in place.
- **Depends on:** UI3 and UI4.
- **Decided:** the card shows the figures of now, and the chart keeps its own (Q11).
- **Also decide:** the Customer Portal Dashboard (recommended: not in this item; its rows C… change only if its owner asks).
- **Material:** §10.3.
- **Spec:** [adviser-portal-dashboard-net-worth-parts.md](../adviser-portal/adviser-portal-dashboard-net-worth-parts.md), accepted and landed 2026-12-03, with every point as recommended. It sets: under the total of the net worth card, a bar of two parts and two lines, funds under management and External assets, each with the `folded.total` of its entry of `byCustodyMode`, its share and the amounts per currency under its label, so that the two figures of D24 leave the page; one rule for every entry (a line of the card, a customer, an account type): the value, the amounts under the name, "Not counting JPY" under a value that leaves a currency out, and "Not converted" for an entry with nothing folded; By customer ranked by value with the first 10 rows and "Show all" in place; By account type as the last row, in the same form, with the share; Top holdings with the value and the share in the order sent, its code in the Market value cell, and a row that is not converted; no value column in Top holdings and no amounts when the only currency is the reporting currency; a parts bar as a shared component, with `chart-2` as the colour of its second part. No call and no field is added. It answers "Also decide" as recommended: the Customer Portal Dashboard does not change. Its "Where this differs from the mockups" says what it does not take from §10.3: the order of the customers by name, the link "All <n> customers", and the two lines with no amount per currency.

### UI6. Accounts list

- **What:** a Customer column, and filters for type, custody mode and status beside the existing "Unpaid advisory fee", with a search.
- **Changes:** D6 in place; the list item or the page gains the customer's name (Q12).
- **Server change:** one field, the customer's name on a list item (Q12); a custody mode filter, if the route has none (to check in the spec; the route takes `type`, `enabledOnly`, `customerId` and a search today).
- **Depends on:** UI1.
- **Also decide:** the default of the status filter (recommended: Open, where today the list shows every row); whether the search also matches the customer's name; the filters kept in the address, as `unpaidFee=1` is today.
- **Material:** §10.4.
- **Specs:** two, because a portal spec adds no field and no parameter (§1).
  - [accounts-list-filters.md](../features/accounts-list-filters.md), the Feature Spec of the server part, accepted and landed 2026-12-03, with every point as recommended. It sets: `customerName` on the account item, on the list and on the get, read from the Customer and never stored (Q12); `search` that also matches the Customer's name, inside the scope of the caller; a `status` parameter, `Open` or `Closed`, beside `enabledOnly`; and a complete order of the list, by the account's name, the Customer's name, the type and the order of opening. No route, permission, script or Domain type. It answers "to check in the spec": the route already takes `custodyMode`, so no custody filter is added. Its "Found while writing" says what a reader of the plan should know: the order of today has no last key, so two accounts of the same name and type can change places between two pages.
  - [adviser-portal-accounts-list.md](../adviser-portal/adviser-portal-accounts-list.md), the portal spec of the page, accepted 2026-12-03 after the first and landed after it, with every point as recommended. It sets: a Customer column with a link to the customer; a row of filters, a search by account or customer name, Type, Custody, Status and the checkbox "Unpaid advisory fee", each kept in the address and left out of it at its default; the list opening on the Open accounts; "Clear filters", and three sentences for a list with no row; the cash balance as a numeric cell in the format of its currency, Custodial as a tag and the status as a badge with its tone. It answers "Also decide" as recommended. Its "Where this differs from the mockups" says what it does not take from §10.4: the path "Clients /" before the title, and the footer of the table, where the shared pager stays.

### UI7. Place order page

- **What:** two columns. On the left the form of D70. On the right the account: its name and customer, the cash figures (Cash, Reserved, Available, and Available after this order), and the holdings, with the quantity after this order beside the quantity now for the instrument chosen. In the footer, beside Review, the order in words.
- **Changes:** D70 in place. The preview sentence of D70 and the Review and Confirm steps stay.
- **Server change:** none expected. `POST /orders/preview` sends the available cash and the amount reserved; the account and holding reads send the rest.
- **Depends on:** UI1.
- **Decided:** "after this order" subtracts the most the order reserves (Q13).
- **Also decide:** the Sell side (the quantity after, and no cash figure that the platform cannot know before the fill); an account that follows a portfolio (unchanged: the "Place order" button is disabled, D69).
- **Material:** §10.5.
- **Spec:** [adviser-portal-place-order.md](../adviser-portal/adviser-portal-place-order.md), accepted and landed 2026-12-03, with every point as recommended. It sets: two columns from the `lg` breakpoint, the form at the left and the account at the right; Side as two segments, a shared component; the instrument as one field with the matching rows under it, at most 8, in place of a search field and a select; under Quantity what the account holds of the instrument; in the footer of the form the order in words, "Cancel" and "Review order"; a review card that opens with the order and the account in words; an Account card with links to the account and the customer; a Cash card with Cash, Reserved, the unpaid advisory fee, Available and Not settled, and for a buy "Available after this order is placed", the preview's available cash less the most the order reserves (Q13); a Holdings card where the line of the instrument shows the quantity now and when the order is filled. No call and no field is added, so "Server change: none" holds. It answers "Also decide" as recommended: a sell shows the quantity when it is filled, no cash figure after, and a note that the proceeds are added at the fill; an account that follows a portfolio is unchanged. Its "Where this differs from the mockups" says what it does not take from §10.5: the last price in a row of the instrument list, which the instrument item does not carry; the "Estimated value" block; the "≈" before the figure after the order; and the path before the title. Its "Found while writing" says what a reader of the plan should know: a firm with more than 100 enabled instruments cannot find the others on this page, today and after the cut.

### UI8. Page pass

- **What:** the other pages take the visual language: their tables, forms and status words use the shared components of UI1, and a local colour or size is removed. No contract row changes.
- **How:** one pass per nav group of UI2. The plan said "each a refactor under green tests. No spec of its own; UI1 is its contract." That did not hold when the pass was looked at: see "Spec".
- **Depends on:** UI1, UI2.
- **Spec:** [adviser-portal-page-pass.md](../adviser-portal/adviser-portal-page-pass.md), accepted and landed 2026-12-03, with every point as recommended, in seven passes, one per nav group. It exists because the visual language left the tone of every status outside the orders table open, about 90 status words in 21 lists, and because a tone and the form of an amount are behaviour that needs a failing test first. It sets: a table that gives every status its tone, with how the rule is read for a rejected request (`failed`), a draft (`neutral`), a thing that failed and can be tried again (`attention`) and a thing that waits for its date (`progress`); a tone passed by every `StatusBadge`, with a test that reads the sources for one that passes none; four statuses that were plain text or a plain badge as a `StatusBadge` (a corporate action, a portfolio, an advisory fee charge, a report execution), and a status written as a sentence left as text; `numeric` on every column of amounts, quantities, prices, rates, percentages and counts; every amount of money in the format of the portal, where several pages printed it as sent; the custody tag on the account page and in the accounts table of the customer page, which the accounts list left to the pass; and seven passes, one per nav group, each landed alone. No word of a page changes but the form of an amount. Its "Found while writing" says what a reader of the plan should know: the forms need no pass, because they are on the shared controls already, and no table sets a size of its own; before the pass 4 of the 53 files that draw a table had a numeric cell and 34 of the 36 status badges passed no tone. It keeps the shared pager as it is, which closes the question the accounts list left.

### UI9. Customer Portal look (later)

- **What:** direction B, or a part of it, as the look of the Customer Portal: a Customer signs in now and then to read a few figures, which is what B was drawn for.
- **Status:** decided in direction (Q14): direction B for its Dashboard, after the Adviser Portal items. Nothing in UI1 to UI8 waits for it, and its spec decides how much of B is taken.
- **Server change:** none. The net-worth read sends a Customer the value of each custody mode, account type and top holding in the reporting currency since UI4 ([net-worth-breakdown-fold](../features/net-worth-breakdown-fold.md) R12).
- **Depends on:** UI4, which has landed. It copies rules from UI1, UI3, UI5 and UI8, and no code (§6).
- **Spec:** [customer-portal-look.md](../customer-portal/customer-portal-look.md), accepted and landed 2026-12-05 with every point as recommended. One spec in three cuts: the language, the Dashboard, and a pass over the other pages. It sets: direction B for the whole portal through its theme tokens, in a light set as drawn and a dark set chosen there, with a light nav; Newsreader, a serif, as the face of a page title, a section title, a card title and a key figure, with Inter for everything else; room, with table text of 14 px, a row of about 47 px, cards with a radius of 14 px and controls 36 px high; the five status tones of UI1 by name, read for a Customer, so that a thing that waits for the firm is `progress`, with the values of UI1 for the four tones that have a hue; an amount in the format of UI1, with the minor unit from the browser, since the portal cannot read the currencies; a Dashboard that opens on a net worth card, the total in the reporting currency with its two parts, held on platform and held elsewhere, each with its value and its share, in place of the section "Held on platform and elsewhere" and the line "Total in NZD"; By currency and Top holdings with a value in the reporting currency, and By account type with one value per type; the accounts list with a Cash balance column in place of Custody; a status badge with its tone for every status, numeric cells and one `formatMoney` on the other pages; a test that feature code names no colour and a test of the contrast. Its rows are C68 to C87 of the Customer Portal contract. Its "How much of direction B is taken" says what it does not take: "Waiting for you", the Customers list, the status dot, the filter pills and the chart as drawn. Its sixteen points were confirmed by the owner on 2026-12-05, each as recommended.

### UI10. Control widths

Added 2026-12-04, after UI8 landed and the portal was used.

- **What:** how wide an input, a select and a button are. T1 names "form measures"; UI1 set the measures of a table, a card and a badge and left a control as it was, and UI8 left the forms out because they are on the shared controls. So a control fills whatever holds it: a filter of a list is as wide as the page, and the button of a form as wide as its card.
- **Changes:** the shared fields, the filter bar, the button and the page of `components`; then each form and each list. No contract row changes.
- **Server change:** none.
- **Depends on:** UI1. The passes follow the nav groups of UI2.
- **Spec:** [adviser-portal-control-widths.md](../adviser-portal/adviser-portal-control-widths.md), accepted and landed 2026-12-04, with every point as recommended, in one landing of the shared components and seven passes, one per nav group. It sets: four widths of a control by what the field holds, `short` (160 px), `standard` (224 px, the default), `long` (320 px) and `full` (at most 480 px); a row of fields at their own widths in place of halves and thirds of a card; every filter of a list `standard` and in one row; a button as wide as its words, with the actions of a form in a row at its end, at the left; a page with a cap that starts at the left, where every page starts; Transfer and Convert with the cap of the other forms under an account; a test that reads the sources for a fixed width. One landing for the shared components, then seven passes, one per nav group. Its "What was measured" holds the widths read from forty pages, and its "Found while writing" says that thirteen filter bars ask for a width that is not applied, which is a defect and not a missing rule.

### UI11. Page structure

Added 2026-12-04, after UI10 landed, from a review of every page for pages that hold several jobs in one scroll.

- **What:** how a page is divided. The first cut gave a Customer and an account one page each, and every later spec added its section under the last. The account page stacks up to 13 blocks under a row of up to 11 action links; the customer page holds four unrelated jobs; the Reports page has tabs with no address and repeats its three panels under them for the firm reports; and a page beside another is reached in five different ways.
- **Changes:** the term "secondary navigation" for the second level of navigation, under the nav, with page tabs as its one form and a shared component for them; the account page, the customer page and the Reports page; the tab sets of Fees, Interest, the ledger check and the two reconciliations; the portfolio page and New transaction. The rows of the contracts that own each block keep their words and name the tab.
- **Server change:** one: an optional `customerId` on the list of report runs and on the list of schedules. The History panel of the customer page lists the runs of every Customer the caller can see. It is rule R18 of [reports](../features/reports.md), added there in place when the spec was accepted, and not a Feature Spec of its own: it adds no route, table, permission or type. The spec lists its tests.
- **Depends on:** UI1 for the look of a tab, UI2 for the current nav item, UI10 for the widths of the forms that move.
- **Spec:** [adviser-portal-page-structure.md](../adviser-portal/adviser-portal-page-structure.md), accepted and landed 2026-12-04, with every point as recommended, in five cuts, the server part of reports R18 in the third. It holds ten findings (PF1 to PF10), read from the source of 81 page components and not drawn in a browser. It sets: page tabs, each a route, drawn by one shared component, with the header of the subject above them, at most six and one level; the account page as Overview, Holdings, Activity, Valuation, Advisory fee and Settings, with each action on the tab of what it changes; the customer page as Accounts, Tax details, Bank accounts and Reports; Reports as three views in one form in both places, a list of reports with "Run" in place of a select, Schedules and History as tables, "New schedule" as a button, the run just queued shown under the form, and the firm reports in the tabs with a column "For"; Advisory fee runs, Interest runs, the ledger replay records and the history of each reconciliation as tabs; a portfolio page that is read, with its form at `/edit`; and a title and grouped types on New transaction. Five cuts. Its eleven points were confirmed by the owner on 2026-12-04, each as recommended, with two asked by the owner: the server part as a change of reports in place, and "secondary navigation" as a term. Its "Pages left as they are" lists the pages it does not change.

### UI12. Chart look

Added 2026-12-05, from a look at the account chart in a browser.

- **What:** how a chart looks and is read. The one chart component of the portal draws its axis from 0, so an account that moves by 10% shows a flat line at the top of the chart; a filled marker on each of 90 days; two ticks on each axis and no grid; text that grows and shrinks with the width; and a figure that is read by landing the pointer on a marker 6 px wide, or by 90 tab stops. The owner also asked that the performance report draw its charts in the same look.
- **Changes:** the chart component, its ticks and one token; D107 and D109 of the Dashboard contract, in place; the rules for a chart in a report PDF, for the first report that draws one.
- **Server change:** none. A report's chart is built when that report is.
- **Depends on:** UI1 for the tokens and the key figure, UI3 for the place of the Dashboard chart, UI11 for the tab Overview of the account page.
- **Spec:** [adviser-portal-chart-look.md](../adviser-portal/adviser-portal-chart-look.md), accepted 2026-12-05 and not landed, with every point as recommended but point 9, which is its alternative. Agreed with the owner from a mockup: the value axis fitted to the data, short dates on the time axis, the Dashboard chart in the same cut, the Customer Portal left as it is, and a file of its own. A review of the file the same day added what the mockup did not show, and the owner confirmed every point: an incomplete day drawn as a dashed line that sets neither the axis nor the change, a least span of the value axis, a time axis that never has fewer than two ticks, the plot as a slider to a screen reader, one token in place of three, and a report section of rules without measures. A second mockup, drawn from the reviewed file, agreed with it and added a tooltip that stays inside the plot, at most 260 px wide, and the triangle of the change in the tooltip.

---

## 6. What this plan leaves out

| Item | Where it goes |
| --- | --- |
| One read for everything that waits for someone (orders that need attention, bank receipts not matched, broken trades, withdrawals) | Q7. A Feature Spec of its own when the panel grows past the three counts |
| The look of the Back Office | Unchanged. It is a host of its own with its own contract |
| A package of components shared by the two portals | Not planned. Each portal keeps its own tree today; UI9 would copy tokens, not code |
| A chart library | Unchanged: plain SVG (Dashboard contract, "Valuation history") |
| Net worth of a past day with External accounts, "vs yesterday" | Unchanged (net-worth, Out) |
| An instrument typeahead with a search route of its own | Unchanged (Dashboard contract, "Still open"). The mockup of Place order draws the search that D70 already has |
| A layout made for a phone | Not planned. The shell already folds; a page must not break at a narrow width, and that is all |
| The words of a page (labels, sentences of the accepted rows) | Unchanged unless an item names the row |

---

## 7. Decisions and questions

### 7.1 Decided (2026-12-03)

Made in the review, from the mockups. The spec that first needs one writes it as a rule and may refine it.

| # | Question | Answer |
| --- | --- | --- |
| K1 | Which direction is the base of the Adviser Portal? | A: dense, a dark nav, one sans face, borders and no shadows (U1). B is not used for this portal |
| K2 | What comes first on the Dashboard? | What waits for someone, in the first row, once (U2). No key figure that only repeats a count |
| K3 | How is net worth shown beside funds under management? | As a total with its two parts, funds under management and External assets, each with its share (U4) |
| K4 | How are amounts in several currencies listed? | Each also in the reporting currency. Currencies and holdings are ranked by that value. A customer has one value, with the amounts per currency under the name (U3) |
| K5 | How is the nav laid out? | In named groups that fold; a folded group shows the sum of its counts |
| K6 | What does Place order take from each direction? | From A, the account beside the form with the figures after the order (U6). From B, the order in words beside Review (U5) |
| K7 | What is not taken from B? | Numbered steps for a form of three fields. A row of filter pills that mixes custody mode, status and the unpaid fee in one group |
| K8 | Are the figures of the mockups to be used? | No. They are illustrative: the values in NZD were worked out from the seed's rates for the drawing |

### 7.2 Decided as recommended (2026-12-03)

Each was an open question with a recommendation. All were confirmed as recommended on 2026-12-03.

| # | Question | Answer | First needed by |
| --- | --- | --- | --- |
| Q1 | The portal has a dark theme and a toggle; the mockups are light only. Keep the dark theme? | Keep it. UI1 names both sets of tokens. The nav is dark in both | UI1 |
| Q2 | Where do the rules of the visual language live? | A doc of its own under `adviser-portal/`, accepted; frontend-conventions, which is in `review`, points to it | UI1 |
| Q3 | The mockups draw the nav without icons; the nav has icons and folds to an icon rail today. Keep them? | Keep both. The rail needs the icons, and both are built | UI2 |
| Q4 | The seven groups have no place for Profile | A menu on the user's name in the header, with Profile and Sign out | UI2 |
| Q5 | Which groups start folded, and is the state kept? | All open on the first visit. The state is kept in the browser (it is not a token, so `localStorage` is allowed). The group of the current page is always open | UI2 |
| Q6 | Are the groups of the mockup right? Its "Period end" holds Interest rates and Fees, which are settings, and its "Admin" holds Adjustments, which is a work queue | Group by kind of work: Overview, Clients, Trading, Cash and bank, Custody as drawn; "Ledger" (Adjustments, Period close, Ledger check); "Firm setup" (Fees, Interest rates, Advisers, Migration batches). §10.2 has both | UI2 |
| Q7 | What counts as "waiting for someone" on the Dashboard? | First the three counts the nav has, from the same calls. An Adviser, who has none, sees no panel. More queues come one at a time, and a read of their own on the server when the calls become many (§6) | UI3 |
| Q8 | The mockups leave out By account type, and the contract lists a recent activity widget that was never built | Keep By account type, as a third table, folded by UI4. Remove recent activity from the contract: the Transactions page is that list | UI3 |
| Q9 | A headline amount: "NZD 55,795,158.76" as drawn, or "55,795,158.76 NZD" as everywhere else in the portal? | One format, the portal's: the amount, then the code | UI1 |
| Q10 | The fold of a breakdown: an entry with a currency that is not folded; a holding with no price; the rank of a holding that is not folded; a limit on `topHoldings` | As the top-level `folded`: the entry has a total, `complete` `false` and its lines. An unpriced holding has market value 0 and value 0 (net-worth R7). A holding that is not folded is listed after the folded ones, by market value. The limit is decided here, since "Top-N limits" is still open in the Dashboard contract | UI4 |
| Q11 | Funds under management on the net worth card is of now, at today's rates. On the chart it is of the last final day, at that day's rate. The two differ | The card uses the figures of now, so that its two parts add up to the total beside them. The chart keeps its own figure and its sentence (D107) | UI5 |
| Q12 | The customer's name on the accounts list: a field on the list item, or a second call joined in the page, as the customers list joins adviser names (cut C, C8)? | A field on the list item. Both lists are paged, so a join in the page needs a call per page of customers; and a search by the customer's name belongs to the server | UI6 |
| Q13 | "Available after this order" subtracts which amount: the estimate, or the most the order reserves? | The most it reserves (`maximumCost` of the preview): then the figure is what "Available" shows once the order is placed. The label says "after this order is placed" | UI7 |
| Q14 | Does the Customer Portal take direction B? | Yes for its Dashboard, as an item of its own after the Adviser Portal items, with the tokens of UI1 for amounts and status | UI9 |

---

## 8. Recommended order and tracking

Each step depends only on earlier steps. UI4 can be written and landed at any time before step 5.

| Step | Item | Kind of spec | Closes | Spec | Status |
| --- | --- | --- | --- | --- | --- |
| 1 | UI1 visual language | Portal | — | [adviser-portal-visual-language](../adviser-portal/adviser-portal-visual-language.md) | accepted and landed 2026-12-03 |
| 2 | UI2 nav groups | Portal | — | [adviser-portal-nav-groups](../adviser-portal/adviser-portal-nav-groups.md) | accepted and landed 2026-12-03 |
| 3 | UI3 Dashboard: work first and comparable currencies | Portal | "Exact widget layout and empty states" (Dashboard contract, "Still open") | [adviser-portal-dashboard-work-first](../adviser-portal/adviser-portal-dashboard-work-first.md) | accepted and landed 2026-12-03 |
| 4 | UI4 fold of the breakdowns | Feature Spec | "An FX fold of the breakdowns" (net-worth, Out); "Top-N limits on breakdowns" (Dashboard contract, "Still open") | [net-worth-breakdown-fold](../features/net-worth-breakdown-fold.md) | accepted and landed 2026-12-03 |
| 5 | UI5 Dashboard: net worth in two parts, customers and holdings | Portal | — | [adviser-portal-dashboard-net-worth-parts](../adviser-portal/adviser-portal-dashboard-net-worth-parts.md) | accepted and landed 2026-12-03 |
| 6 | UI7 Place order page | Portal | — | [adviser-portal-place-order](../adviser-portal/adviser-portal-place-order.md) | accepted and landed 2026-12-03 |
| 7 | UI6 accounts list | Feature Spec for the server part, then Portal | — | [accounts-list-filters](../features/accounts-list-filters.md), [adviser-portal-accounts-list](../adviser-portal/adviser-portal-accounts-list.md) | both accepted and landed 2026-12-03 |
| 8 | UI8 page pass | Portal; first planned with none | The tone of every status (visual language, "Still open"); the custody tag of two pages and the pager (accounts list, "Still open") | [adviser-portal-page-pass](../adviser-portal/adviser-portal-page-pass.md) | accepted and landed 2026-12-03 |
| 9 | UI9 Customer Portal look | Portal, in `customer-portal/` | The value of a top holding on the Customer Portal Dashboard (Customer Portal contract, "Still open"; net-worth-breakdown-fold, "Found while writing") | [customer-portal-look](../customer-portal/customer-portal-look.md) | accepted and landed 2026-12-05 |
| 10 | UI10 control widths | Portal | The form measures of T1 | [adviser-portal-control-widths](../adviser-portal/adviser-portal-control-widths.md) | accepted and landed 2026-12-04 |
| 11 | UI11 page structure | Portal, with one rule added to reports in place (R18) | — | [adviser-portal-page-structure](../adviser-portal/adviser-portal-page-structure.md) | accepted and landed 2026-12-04 |
| 12 | UI12 chart look | Portal; it also sets the look of a chart in a report PDF | — | [adviser-portal-chart-look](../adviser-portal/adviser-portal-chart-look.md) | accepted 2026-12-05, not landed |

UI7 was placed before UI6 because it needs no server change. UI6 was written and landed first (2026-12-03), and UI7 follows it; neither depends on the other.

UI10 was added on 2026-12-04. It does not wait for UI9: step 10 is its number, not its place in the order.

UI11 was added on 2026-12-04, from a review of the pages. It does not wait for UI9 either. Its one server change is a rule of reports, written in the spec.

UI12 was added on 2026-12-05, from a look at the account chart in a browser. It needs no server change.

---

## 9. Existing documents each item touches

| Document | Change | Item |
| --- | --- | --- |
| [adviser-portal/frontend-conventions.md](../adviser-portal/frontend-conventions.md) | "Style" points to the visual language | UI1 |
| [adviser-portal/adviser-portal.md](../adviser-portal/adviser-portal.md) | The shell: the nav in groups; Profile (Q4) | UI2 |
| [adviser-portal/adviser-portal-nav-groups.md](../adviser-portal/adviser-portal-nav-groups.md) | "Still open": the path before the title, decided for the accounts list (none) and for Place order (none); the line goes | UI6, UI7 |
| [adviser-portal/adviser-portal-visual-language.md](../adviser-portal/adviser-portal-visual-language.md) | "Type and measures": the key figure and the share bar (UI3); the parts bar, and the values of `--chart-2` in "Tokens" (UI5); the segmented field, and the chosen row of the instrument list under `--primary-subtle` (UI7); "Where the rules apply", "Status tones" and "Still open": the page pass has a file, which holds the tone of every status (UI8) | UI3, UI5, UI7, UI8 |
| [adviser-portal/adviser-portal-accounts-list.md](../adviser-portal/adviser-portal-accounts-list.md) | "Still open": the custody tag of the account page and the customer page, and the pager, are decided by the page pass | UI8 |
| [adviser-portal/adviser-portal-dashboard-work-first.md](../adviser-portal/adviser-portal-dashboard-work-first.md) | "Layout", "The other tables" and WF14: the rows under By currency are those of UI5 | UI5 |
| [adviser-portal/adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md) | The rows that place a nav item (UI2); D2, D24, D107, D108, "Current slice" and "Still open" (UI3); D3 for the order and the limit of the top holdings, and "Still open" (UI4); D3, D4, D24, D25 (UI5); D6, the `/accounts` route row and "Account custody mode" (UI6); D70, the `/accounts/:id/order` route row and "Still open" (UI7); D16 and "Account custody mode" for the custody tag on the account page and the customer page (UI8) | UI2, UI3, UI4, UI5, UI6, UI7, UI8 |
| [adviser-portal-period-close.md](../adviser-portal/adviser-portal-period-close.md), [adviser-portal-ledger-check.md](../adviser-portal/adviser-portal-ledger-check.md), [adviser-portal-portfolios.md](../adviser-portal/adviser-portal-portfolios.md), [adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md), [adviser-portal-fees.md](../adviser-portal/adviser-portal-fees.md), [adviser-portal-advisory-fees.md](../adviser-portal/adviser-portal-advisory-fees.md) | The place of their nav item; in adviser-portal-advisory-fees, "Accounts list": the checkbox of FA29 is one of the filters of the page (UI6), and "Forms that show available cash": on Place order the unpaid fee is also a row of the Cash card (UI7). In adviser-portal-portfolios, adviser-portal-reports and adviser-portal-advisory-fees: the status of a portfolio, of a report execution and of a charge is a status badge with its tone (UI8) | UI2, UI6, UI7, UI8 |
| [features/net-worth.md](../features/net-worth.md), [features/valuation-history.md](../features/valuation-history.md), [features/custody-mode-grouping.md](../features/custody-mode-grouping.md) | The fold of the breakdowns; the sort and the limit of `topHoldings` | UI4 |
| [features/orders.md](../features/orders.md) | §9: the copy of D70 follows the Dashboard contract and names [adviser-portal-place-order](../adviser-portal/adviser-portal-place-order.md). No rule of an order changes | UI7 |
| [features/accounts.md](../features/accounts.md) | R17, §7 and §8.1: the customer's name on the item (Q12), the search by it, the `status` filter and the order of the list, by [accounts-list-filters](../features/accounts-list-filters.md). No custody mode filter is added: the route has one | UI6 |
| [customer-portal/customer-portal.md](../customer-portal/customer-portal.md) | The order and the limit of the top holdings on its Dashboard, which shows the list as sent (UI4). Its pages only if the Customer route's new fields are shown (UI5), or with UI9 | UI4, UI5, UI9 |
| [adviser-portal/adviser-portal-visual-language.md](../adviser-portal/adviser-portal-visual-language.md), [adviser-portal/adviser-portal-page-pass.md](../adviser-portal/adviser-portal-page-pass.md), [adviser-portal/adviser-portal-accounts-list.md](../adviser-portal/adviser-portal-accounts-list.md), [adviser-portal/adviser-portal-place-order.md](../adviser-portal/adviser-portal-place-order.md), [adviser-portal/frontend-conventions.md](../adviser-portal/frontend-conventions.md) | The width of a control, the width of a button and a page with a cap in "Type and measures"; "The forms need no pass" holds for colour and height only; the filters of the accounts list and the fields of Place order have the widths of UI10; feature code names no fixed width | UI10 |
| [adviser-portal/adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md), [adviser-portal/adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md), [adviser-portal/adviser-portal-fees.md](../adviser-portal/adviser-portal-fees.md), [adviser-portal/adviser-portal-advisory-fees.md](../adviser-portal/adviser-portal-advisory-fees.md), [adviser-portal/adviser-portal-portfolios.md](../adviser-portal/adviser-portal-portfolios.md), [adviser-portal/adviser-portal-ledger-check.md](../adviser-portal/adviser-portal-ledger-check.md), [adviser-portal/adviser-portal-valuation-of-a-day.md](../adviser-portal/adviser-portal-valuation-of-a-day.md), [adviser-portal/adviser-portal-nav-groups.md](../adviser-portal/adviser-portal-nav-groups.md), [adviser-portal/adviser-portal-visual-language.md](../adviser-portal/adviser-portal-visual-language.md), [adviser-portal/frontend-conventions.md](../adviser-portal/frontend-conventions.md), [features/reports.md](../features/reports.md) | The rows that add a block to the account page or the customer page name its tab; the Reports page and the reports of a Customer in three views; the tab sets; the portfolio page that is read; the filter by Customer on the list of runs and of schedules, as reports R18; the visual language, the conventions and the glossary name the page tabs. Made on 2026-12-04; the record is "Changes to other docs" of the spec | UI11 |
| [customer-portal/customer-portal.md](../customer-portal/customer-portal.md), [customer-portal/README.md](../customer-portal/README.md), [adviser-portal/adviser-portal-visual-language.md](../adviser-portal/adviser-portal-visual-language.md), [adviser-portal/frontend-conventions.md](../adviser-portal/frontend-conventions.md), [features/net-worth-breakdown-fold.md](../features/net-worth-breakdown-fold.md), [features/custody-mode-grouping.md](../features/custody-mode-grouping.md), [features/valuation-history.md](../features/valuation-history.md) | Made when [customer-portal-look](../customer-portal/customer-portal-look.md) was accepted (2026-12-05): the Dashboard rows C4, C14, C15, C45 and C46, the accounts list rows C13 and C16, the status and amount rows, and a section that points to C68–C87; the visual language and the conventions say where the Customer Portal's rules are; the copies of the Customer Portal rows in the three Feature Specs. The record is "Changes to other docs" of the spec | UI9 |
| [api-design.md](../api-design.md), [glossary.md](../glossary.md) | With each spec | all |
| [README.md](../README.md), [adviser-portal/README.md](../adviser-portal/README.md) | Point here, and name each spec when it is accepted | now, each item |

---

## 10. Material for the specs

Taken from the mockups A and A′. Working values: check them together, then move each block into the spec named. Until then nothing here is a rule.

### 10.1 Visual language (UI1)

Moved into [adviser-portal-visual-language.md](../adviser-portal/adviser-portal-visual-language.md), accepted 2026-12-03. Its "Tokens", "Type and measures" and "Status tones" hold the values of both sets; its "Where this differs from the mockups" says what it changed from the working values that were here.

### 10.2 Nav groups (UI2)

Moved into [adviser-portal-nav-groups.md](../adviser-portal/adviser-portal-nav-groups.md), accepted 2026-12-03. Its "Groups" holds the seven groups and the order of every item; "Folding", "Counts" and "The user menu" hold the behaviour; its "Where this differs from the mockups" says what it changed from the groups as drawn, which were here.

### 10.3 Dashboard (UI3, UI5)

The rows of UI3 moved into [adviser-portal-dashboard-work-first.md](../adviser-portal/adviser-portal-dashboard-work-first.md), accepted 2026-12-03. Its "Layout" holds the rows of the page, with the place of By account type, of the "Show figures" table and of the Dashboard of an Adviser; its "By currency" holds the rules of a share and of a currency that is not folded; its "Where this differs from the mockups" says what it did not take from the drawing.

The rows of UI5 moved into [adviser-portal-dashboard-net-worth-parts.md](../adviser-portal/adviser-portal-dashboard-net-worth-parts.md), accepted 2026-12-03. Its "The net worth card in two parts", "By customer", "By account type" and "Top holdings" hold the rows as drawn, with the place of By account type; its "One value for several currencies" holds the rules of a value, a share and what is not folded; its "Where this differs from the mockups" says what it did not take from the drawing.

### 10.4 Accounts list (UI6)

Moved into [adviser-portal-accounts-list.md](../adviser-portal/adviser-portal-accounts-list.md), accepted 2026-12-03. Its "Filters", "The address" and "The table" hold the row of filters and the columns as drawn in A; its "Where this differs from the mockups" says what it did not take from the drawing: the path "Clients /" before the title, and the footer of the table, where the shared pager stays.

### 10.5 Place order (UI7)

Moved into [adviser-portal-place-order.md](../adviser-portal/adviser-portal-place-order.md), accepted 2026-12-03. Its "The form", "Review" and "The account column" hold the two columns, the footer with the order in words and the three cards as drawn in A′, with what was not drawn: the Sell side, "Advisory fee unpaid" and "Not settled" in the Cash card, and the line of an instrument that is not held yet. Its "Where this differs from the mockups" says what it did not take from the drawing: the last price in a row of the instrument list, the "Estimated value" block, the "≈" before the figure after the order, and the path before the title.
