---
title: Adviser Portal — Place order page
status: accepted
language: en
created: 2026-12-03
updated: 2026-12-27
related:
  - README.md
  - adviser-portal-dashboard.md
  - adviser-portal-visual-language.md
  - adviser-portal-nav-groups.md
  - adviser-portal-advisory-fees.md
  - adviser-portal-accounts-list.md
  - adviser-portal-control-widths.md
  - ../roadmaps/adviser-portal-interface-roadmap.md
  - ../features/orders.md
  - ../features/accounts-list-filters.md
  - ../features/advisory-fee-collection.md
  - ../features/in-kind-transfers.md
  - ../glossary.md
---

# Adviser Portal — Place order page

Portal cut for the Place order page, `/accounts/:id/order`. It is item **UI7** of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md), step 6 of its §8. It owns the rows `PO` below. The page stays a page of [adviser-portal-dashboard.md](adviser-portal-dashboard.md), the Dashboard contract: its row D70 is changed in place and points here.

Before this cut the page was one narrow column: Side, a search field, an Instrument select, Quantity, Memo, the preview sentence, then Review and Confirm. It did not say which account the order was for. The cash of the account was one figure at the end of the preview sentence, and the holdings were not shown. A user who placed an order went back to the account page to see what was left. The design review of 2026-12-03 asked for a page that shows what the order does to the cash and the holding before Review, and that says the order in words beside the button (roadmap T5).

This cut needs **no server change**: no route, field, permission, problem code or BFF prefix. Every figure is on the account item, the holding item or the order preview today. So it is a portal spec and not a Feature Spec (roadmap §1).

**Status is `accepted`** (2026-12-03), landed 2026-12-03. It is the build contract of UI7. "Points confirmed" lists what this file decides beyond the roadmap.

Decided by the roadmap, and written as rules here: the account is beside the form, with the figures after the order (K6, U6); the order is said in words beside the button (K6, U5); a form of three fields has no numbered steps (K7); "after this order" subtracts the most the order reserves (Q13); the page follows the visual language (U7).

---

## Current slice

**In**

- Two columns: the form on the left, the account on the right.
- Side as two segments. The instrument as one field with the matching rows under it.
- The account column: a card for the account, one for its cash and one for its holdings.
- For a buy, the available cash after the order is placed. For a buy and a sell, the quantity of the holding when the order is filled.
- The order in words in the footer of the form, beside "Review order", and at Review.
- A "Cancel" link back to the account.

**Out**

- The preview sentence, the limit sentence, the preview call and the order call. They stay as D70 has them.
- The rules of an order. The server holds them ([orders](../features/orders.md) R6–R13), and the page shows the sentence of a 400 as today.
- The last price in a row of the instrument list. The instrument item carries no price ("Where this differs from the mockups").
- A search of instruments on the server, and a typeahead. The list is filtered in the page, as today (Dashboard contract, "Still open").
- The "Estimated value" block beside Quantity (point 4).
- A path before the title ("Accounts / <account> /"; point 9).
- A limit order, a price input, a booked-at input. An order is a market order (orders R5).
- The instrument pickers of the other forms (the transaction form, Adjust, Transfer securities, a migration batch). They keep their select.
- The account page, the Orders pages and the order page.
- The Customer Portal. A Customer places no order.
- Any server change.

---

## Routes

None is added or changed. `/accounts/:id/order` keeps its roles, TenantAdmin and Adviser. The "Place order" button of the account page opens it, as before (D69).

---

## Session

Unchanged. BFF cookie. Missing / dead session → authorize flow. Wrong role → `/forbidden`.

---

## Calls

No call is added. The page sends the six calls it sends today.

| Call | For | New use here |
| --- | --- | --- |
| `GET /accounts/{id}` | The account | The Account card and the Cash card |
| `GET /accounts/{id}/holdings` | The holdings | The Holdings card, and the line under Quantity. The list of a sell, as today |
| `GET /instruments?enabledOnly=true&page=1&pageSize=100` | The list of a buy | No |
| `GET /currencies` | The decimal places of each currency | No |
| `POST /orders/preview` | The preview sentence | The order in words, and the figures after the order |
| `POST /orders` | Confirm | No |

The page reads `customerName` of the account item ([accounts-list-filters](../features/accounts-list-filters.md) R2). It sends no call for the Customer.

---

## Layout

Under the heading "Place order", in this order in the document:

1. The line about an unpaid advisory fee, when the account owes one (FA28), and the messages of the page. Both as today.
2. **The form card**, with its footer.
3. **The review card**, only at Review.
4. **The account column**: the Account card, the Cash card, the Holdings card.

From the `lg` breakpoint, 2 and 3 are the left column and 4 is the right column, with the left about twice as wide as the right. Below it the page is one column in the order above. The page has the width of `Page`; before this cut it was at most 512 px wide.

---

## The form

Four fields, in this order: Side, Instrument, Quantity, Memo. There is no price input and no booked-at input, as before.

The fields have the widths of [adviser-portal-control-widths.md](adviser-portal-control-widths.md) (CW2): Instrument and Memo are `full`, at most 480 px, Quantity is `standard`, and Side is as wide as its two segments. The footer of the form is as this file sets it (CW5).

### Side

A `SegmentedField` labelled "Side" with two segments, "Buy" and "Sell". "Buy" is chosen when the page opens.

- `SegmentedField` is a shared component, in `components/portal.tsx`: a `radiogroup` with its label, and each option a radio drawn as a segment. The chosen segment has the fill `primary-subtle`, its text colour and weight 600. A segment is as high as a control.
- A change of the side clears the instrument and the search text, removes the preview and leaves Review, as a change of the Side select does today.

### Instrument

One field with a list under it. It replaces the "Search instruments" field and the "Instrument" select.

- A text field labelled "Instrument", with the placeholder "Symbol or name".
- Under it a `listbox`. Each row is an `option`.
- The list holds the rows that match the text: the symbol and the name together contain it, whatever the case. With no text every row matches. The page filters; it sends no call for a key.
- **At most 8 rows are shown**, in the order sent. When more match, a line under the list says "<n> more. Type more of the symbol or the name."
- A press on a row chooses it. The chosen row has `aria-selected` and the fill `primary-subtle`. It stays in the list whatever the text, and it is shown also when it is not among the first 8.
- A 400 with `errors.InstrumentId` is shown under the list.

| Side | Rows | A row shows |
| --- | --- | --- |
| Buy | The instruments of `GET /instruments` | The symbol, the name and the quote currency. An instrument quoted in another currency than the account's is disabled, with "Quoted in NZD" in place of the code, as before (orders R9) |
| Sell | The holdings of the account | The symbol, the name and "<n> available", from `availableQuantity`, as before |

With Sell on an account that has no holding, the list is replaced by "This account has no holdings to sell."

### Quantity and Memo

- Quantity is the field of today. Under it, when an instrument is chosen: "You hold 100 ACME.SIM in this account.", from `quantity` of the holding, or "You hold no ACME.SIM in this account." when the account has no holding of it.
- Memo is the field of today, at most 200 characters.
- Under the memo, an optional select "Advice it comes from": the given advice records of the Customer, and "None", which is the start. It is read when it is opened, sent as `adviceRecordId` only when a record is chosen, and never sent by the preview ([adviser-portal-advice-records.md](adviser-portal-advice-records.md) AR21; accepted and landed 2026-12-23).
- A 400 at `errors.Quantity` or `errors.Memo` is shown under its field, as before.

### The preview

Unchanged from D70. With an instrument and a quantity above 0, the page calls `POST /orders/preview` 300 ms after the last change, and shows the preview sentence under the fields: for a buy "About 1,000.00 USD at the last price 100.00 (23 Nov), plus about 5.00 USD in fees. At most 1,055.25 USD is reserved until the order is filled. Available 5,000.00 USD.", for a sell "About 1,000.00 USD before fees. 60 available to sell." A 400 is shown at its field and blocks Review.

**The page holds a preview** from the answer of that call until the side, the instrument or the quantity changes. The order in words and every figure "after" of this file are shown only while the page holds a preview.

### The footer of the form

A footer at the bottom of the form card, divided from the fields by a line.

- **At the left, the order in words**, while the page holds a preview: "Buy **10 ACME.SIM**, about **1,000.00 USD**" or "Sell **10 ACME.SIM**, about **1,000.00 USD**". The quantity is the one typed, written as a number ("10", "0.5"). The amount is `estimatedGross` in the currency of the preview, the figure the preview sentence opens with. With no preview the left is empty.
- **At the right**, "Cancel", a link to `/accounts/:id`, and the button "Review order". The button is disabled until the page holds a preview, as "Review" is today.

---

## Review

"Review order" shows the review card under the form card. It holds, in this order:

1. The order in words, with the account: "Buy 10 ACME.SIM in US shares (Mia Robinson)".
2. The preview sentence, again.
3. The limit sentence: "The broker fills at the market price, not above 105.00." (for a sell, "not below 95.00").
4. The button "Confirm order".

A change of any field removes the card, as today. Confirm posts `POST /orders` with the `Idempotency-Key` of the form and opens `/orders/:id`. A 400 of the order is shown at its field and the form is kept. All as D70 has it.

---

## The account column

Three cards. Each has its title as a section title. The Account card and the Cash card do not change when the form changes, but for the one row of "Available after this order is placed".

### Account

- The name of the account, a link to `/accounts/:id`.
- The name of the Customer, `customerName`, a link to `/customers/:customerId`. A long name wraps.
- The custody tag (`CustodyTag`), then the type and the currency as text: "Brokerage · USD".

### Cash

A list of labels and figures. Each figure is written by `formatMoney` with the decimal places of the account's currency, aligned right, with tabular figures.

| Row | Figure | Shown |
| --- | --- | --- |
| Cash | `cashBalance` | Always |
| Reserved | `reservedCash`, with a minus sign | Only when not 0, as on the account page (D69) |
| Advisory fee unpaid | `unpaidAdvisoryFee`, with a minus sign | Only when above 0 (FA18) |
| Available | `availableCash`, as sent, also below 0. Weight 600 | Always. Below 0 the line of FA18 is under it, as on the account page |
| Not settled | `unsettledCash` | Only when not 0 (D69) |
| Available after this order is placed | The preview's `availableCash` minus its `maximumCost`. Weight 600, in the `primary` text colour | Only while the page holds the preview of a buy |

Rules:

- **The figure after the order is what "Available" shows once the order is placed** (roadmap Q13): the order reserves `maximumCost`, the most it can cost with fees (orders R12). The page subtracts two amounts that one answer of the server carries, and rounds the result to 4 decimal places before it is written.
- It has no "≈": it is not an estimate. The estimate is in the preview sentence and in the order in words.
- A buy that costs more than the available cash has no preview: the server answers 400 and the sentence is at Quantity. So the figure is never below 0.
- "Available to withdraw" is not in the card. It is on the account page, and it does not decide an order.
- The colour is not the only sign of the last row: it has its label.

### Holdings

One line per holding of the account, in the order sent: the symbol, the name, and the quantity, aligned right with tabular figures. Under the quantity "<n> reserved" and "<n> not settled", as in the holdings table of the account page (D69, D86). An account with no holding shows "No holdings."

- **The line of the chosen instrument** has weight 600.
- While the page holds a preview, that line shows the quantity now and the quantity when the order is filled, "100 → 110", and under it "when this order is filled". The cell has the accessible name "100 now, 110 when this order is filled".
- The quantity after is `quantity` of the holding plus the quantity of a buy, or minus the quantity of a sell, rounded to 8 decimal places, the most a quantity has (orders R6).
- **A buy of an instrument the account does not hold** adds a line for it at the end of the list while it is chosen, with the quantity 0, and "0 → 10" while the page holds a preview.
- The figure is of the whole order. The broker may fill a part; the line says "when this order is filled" and no more.

---

## The Sell side

A sell reserves a quantity and no cash (orders R13), and what it brings is known when the broker fills it. For a sell in another quote currency than the account's, it is converted then (orders R9, R34).

- The Cash card shows the figures of now and **no row "after"**.
- While the page holds the preview of a sell, a note under the rows of the Cash card says "A sale reserves no cash. The proceeds are added when the order is filled." When the currency of the preview is not the account's, it ends with a second sentence: "They are converted to USD then.", with the account's currency.
- The Holdings card shows "100 → 90" on the line of the instrument, by the rule above. The line keeps "40 reserved" under it: the quantity that can be sold is in the list of the form and in the preview sentence.
- The order in words, the preview sentence and the limit sentence write their amounts in the currency of the preview, as today.

---

## Worked example

Mia Robinson has the Custodial account "US shares", a Brokerage account in USD. Its item: `cashBalance` 5,400.00, `reservedCash` 400.00 (a withdrawal that waits), `availableCash` 5,000.00, `unsettledCash` 0, no unpaid advisory fee. It holds 100 ACME.SIM, 40 of them reserved by a sell order, and 25 GLOBEX.SIM. The firm's trade fee is 0.5 %, at least 5.00 USD. The last price of ACME.SIM is 100.00, of 23 Nov.

| # | The user | The form | The account column |
| --- | --- | --- | --- |
| 1 | Opens the page | Side Buy. The list shows the firm's instruments; KIWI.SIM is disabled with "Quoted in NZD". "Review order" is disabled, and the footer has no words | Account: "US shares", "Mia Robinson", "Custodial", "Brokerage · USD". Cash: Cash 5,400.00 USD, Reserved -400.00 USD, Available 5,000.00 USD. Holdings: ACME.SIM 100 with "40 reserved", GLOBEX.SIM 25 |
| 2 | Types "acme" and presses the row ACME.SIM | The row is chosen. Under Quantity: "You hold 100 ACME.SIM in this account." | The line ACME.SIM has weight 600 |
| 3 | Types 10 in Quantity | After 300 ms the preview sentence of D70. Footer: "Buy 10 ACME.SIM, about 1,000.00 USD". "Review order" is enabled | Cash gains "Available after this order is placed 3,944.75 USD" (5,000.00 − 1,055.25). ACME.SIM: "100 → 110", "when this order is filled" |
| 4 | Changes Quantity to 100 | The preview answers 400: "This order can cost up to 10552.50 USD with fees. The account's available cash is 5000.00 USD.", the server's sentence as sent, at Quantity. No words in the footer, and "Review order" is disabled | No row "after". ACME.SIM shows 100, with weight 600 |
| 5 | Changes Quantity to 10, chooses Sell, presses the row ACME.SIM ("60 available") | The preview sentence "About 1,000.00 USD before fees. 60 available to sell." Footer: "Sell 10 ACME.SIM, about 1,000.00 USD" | Cash: the three rows of 1, and the note "A sale reserves no cash. The proceeds are added when the order is filled." ACME.SIM: "100 → 90", with "40 reserved" |
| 6 | Presses "Review order" | The review card: "Sell 10 ACME.SIM in US shares (Mia Robinson)", the preview sentence, "The broker fills at the market price, not below 95.00.", "Confirm order" | As 5 |

In step 3 the user reads what is left, 3,944.75 USD, without going back to the account page. It is the figure "Available" has on the account page once the order is placed.

---

## Acceptance (PO)

| ID | Behaviour |
| --- | --- |
| PO1 | `/accounts/:id/order` shows the heading "Place order", then the form card, then the cards "Account", "Cash" and "Holdings", in that order in the document. TenantAdmin and Adviser open it, as before. The form has Side, Instrument, Quantity and Memo, and no price and no booked-at input. |
| PO2 | Side is a `radiogroup` labelled "Side" with the radios "Buy" and "Sell"; "Buy" is checked when the page opens. A change of the side clears the instrument and the search text, removes the preview and the review card. |
| PO3 | With Buy, the field "Instrument" has a `listbox` under it with one `option` per instrument of `GET /instruments` that matches the text of the field, by symbol and name, whatever the case. A row shows the symbol, the name and the quote currency. A row quoted in another currency than the account's is disabled and shows "Quoted in <currency>". A press on a row chooses it: it has `aria-selected`. |
| PO4 | With Sell, the rows are the holdings of the account, each with its symbol, its name and "<n> available". An account with no holding shows "This account has no holdings to sell." in place of the list. |
| PO5 | The list shows at most 8 rows, in the order sent; with more, a line reads "<n> more. Type more of the symbol or the name." The chosen row is shown whatever the text and whatever its place. |
| PO6 | With an instrument chosen, the line under Quantity reads "You hold <n> <symbol> in this account.", or "You hold no <symbol> in this account." when the account has no holding of it. With none chosen there is no line. |
| PO7 | The preview is as D70 has it: with an instrument and a quantity above 0 the page calls `POST /orders/preview` 300 ms after the last change, with `accountId`, `instrumentId`, `side` and `quantity`, and shows the preview sentence of a buy or of a sell. A 400 is shown at its field, the instrument's under the list, and blocks Review. |
| PO8 | While the page holds a preview, the footer of the form shows the order in words: "Buy 10 ACME.SIM, about 1,000.00 USD" or "Sell 10 ACME.SIM, about 1,000.00 USD", with `estimatedGross` in the currency of the preview. With no preview it shows none. |
| PO9 | The footer has "Cancel", a link to `/accounts/:id`, and the button "Review order", disabled until the page holds a preview. |
| PO10 | "Review order" shows the review card: "Buy 10 ACME.SIM in <account> (<customer>)" or the same with "Sell", the preview sentence, the limit sentence and "Confirm order". A change of a field removes it. Confirm posts `POST /orders` with one `Idempotency-Key` per form open and the body of today, and opens `/orders/:id`. A 400 of the order is shown at its field and the form is kept. |
| PO11 | The Account card shows the account's name as a link to `/accounts/:id`, `customerName` as a link to `/customers/:customerId`, the custody tag, and the type and the currency as "Brokerage · USD". |
| PO12 | The Cash card shows "Cash" and "Available" always, "Reserved" only when `reservedCash` is not 0, "Advisory fee unpaid" only when `unpaidAdvisoryFee` is above 0, and "Not settled" only when `unsettledCash` is not 0. Reserved and the unpaid fee are written with a minus sign. Every figure is written by `formatMoney` in the account's currency. "Available" is `availableCash` as sent; below 0 it has the line of FA18 under it. |
| PO13 | While the page holds the preview of a buy, the Cash card shows "Available after this order is placed" with the preview's `availableCash` minus its `maximumCost` (5,000.00 − 1,055.25 → "3,944.75 USD"). With no preview, with a 400 and with a sell there is no such row. |
| PO14 | While the page holds the preview of a sell, the Cash card shows the note "A sale reserves no cash. The proceeds are added when the order is filled.", and with a preview in another currency than the account's also "They are converted to <account currency> then." |
| PO15 | The Holdings card shows one line per holding, in the order sent, with its symbol, its name and its quantity, and "<n> reserved" and "<n> not settled" under a quantity that has such a part. An account with no holding shows "No holdings." The line of the chosen instrument has weight 600. |
| PO16 | While the page holds a preview, the line of the chosen instrument shows "<now> → <after>" and "when this order is filled": the quantity plus the quantity of a buy ("100 → 110") or minus that of a sell ("100 → 90"), with the accessible name "100 now, 110 when this order is filled". A buy of an instrument the account does not hold has a line of its own at the end, "0 → 10". With no preview the line shows the quantity alone. |
| PO17 | The line about an unpaid advisory fee is above the form when the account owes one, and not otherwise (FA28). The messages of the page are shown as before. |
| PO18 | The page sends the six calls of "Calls" and no other. No call is sent for a key typed in the Instrument field. |

---

## Tests

The portal tests of `src/AdviserPortal` are the executable form of these rules. The blocks are in `src/features/orders/PlaceOrderPage.test.tsx`, with the account of the worked example as the fixture:

| Rows | Where |
| --- | --- |
| PO1, PO11 | "PlaceOrderPage parts": the heading, the fields in order and the three card titles for a TenantAdmin and an Adviser, the review card between the form and the account, and the Account card with its two links, the custody tag and "Brokerage · USD" |
| PO2 | "PlaceOrderPage side": the radiogroup with Buy checked, and a change of the side that clears the instrument, the text, the preview and the review card |
| PO3–PO5, PO18 | "PlaceOrderPage instrument list": the rows of a buy with a disabled row, the filter by symbol and name, the chosen row kept whatever the text, the rows of a sell and an account with none, 8 rows with "<n> more" and the chosen row whatever its place, a 400 at the instrument under the list, and the six calls of the page with none for a key |
| PO6 | "PlaceOrderPage what the account holds": the two sentences, for a buy and a sell |
| PO8, PO9 | "PlaceOrderPage footer": Cancel and Review order, the order in words of a buy and a sell with its bold parts, and none with no preview or after a 400 |
| PO10 | "PlaceOrderPage review card": the order and the account in words before the two sentences and Confirm order, for a buy and a sell, and the card gone after a change |
| PO7, PO10 | "PlaceOrderPage preview and order": the four tests of D70 that were in `Orders.test.tsx`, which choose the side by its radio and the instrument by its row and press "Review order" |
| PO12, PO17 | "PlaceOrderPage Cash card, the figures of now": the worked example, an account that owes a fee with Available below 0 and Not settled, the places of JPY, and the line of FA28 |
| PO13, PO14 | "PlaceOrderPage Cash card after the order": the figure after a buy, none after a change, a 400 or a sell, and the note of a sell in the account's currency and in another |
| PO15, PO16 | "PlaceOrderPage Holdings card": the lines with their parts, No holdings., the chosen line, the quantities after a buy and a sell with the accessible name, a 400, an instrument that is not held, and the rounding to 8 places |

`SegmentedField` is in `components/portal.tsx` and has its own test, `src/components/SegmentedField.test.tsx`. The instrument field and its list are `src/features/orders/InstrumentField.tsx`; the three cards of the account column are `src/features/orders/OrderAccountColumn.tsx`. The tests of FA28 in `src/features/advisoryFees/UnpaidFeeOnForms.test.tsx` pass unchanged.

Not asserted by a test: the width of a column, the breakpoint, and a colour value. The test environment has no layout. The page was looked at in a browser at a wide and a narrow window, in both themes, as a TenantAdmin and as an Adviser, with a buy and a sell, before the cut landed (2026-12-03), with the calls answered from fixtures. Below the `lg` breakpoint the page is one column in the order of "Layout".

---

## Where this differs from the mockups

Found while writing, by reading the portal's code, the mockup A′ and the Feature Specs.

| Mockup | The portal | This file |
| --- | --- | --- |
| A row of the instrument list with the last price and its code | The instrument item has `symbol`, `name` and `quoteCurrency`, and no price. The reference price comes with the preview, which needs a quantity | The quote currency in the row. The price is in the preview sentence (point 3) |
| "Estimated value" beside Quantity, with "20 × 478.91. The fee is added at review." | The preview sentence gives the estimate, the price, its date and the fee, before Review | No such block (point 4). The fee is not "added at review": it is shown with the estimate |
| "Available after this order" with "≈" | — | No "≈", and the label of roadmap Q13: the figure is the most the order reserves, not an estimate (point 6) |
| The path "Accounts / <account> /" before the title | Each page shows its title; the nav marks Accounts, with its group open | No path. The account's name is a link in the Account card, and "Cancel" returns to the account (point 9) |
| Badges for the custody mode and for "Brokerage · USD" | `CustodyTag` marks a Custodial account; the type and the currency are text on the accounts list | The custody tag, then "Brokerage · USD" as text |
| "Review order" | "Review", and "Confirm order" | "Review order", as the transfer form has "Review transfer" (point 10) |
| The Sell side not drawn | A select of the holdings with "(60 available)" | "The Sell side" |
| "Advisory fee unpaid" and "Not settled" not drawn | Among the cash figures of the account page (D69, FA18) | In the Cash card (roadmap §10.5) |
| A holding that is not held yet not drawn | — | A line at the end, "0 → 10" |
| The notes say the preview sends the amount reserved | `maximumCost`, `null` for a sell | The figure after is for a buy only |

---

## Found while writing

What a reader of the plan should know. None of these is changed here.

- **The list of a buy holds the first 100 enabled instruments.** The page calls `GET /instruments?enabledOnly=true&page=1&pageSize=100` and filters the answer. A firm with more than 100 enabled instruments cannot find the others on this page, today and after this cut. The route takes `search`; a search on the server is the typeahead that the Dashboard contract leaves open.
- **The page did not say which account it was for before this cut.** The heading was "Place order" and nothing named the account. The Account card closes this.
- **Two reads carry the available cash.** The account item and the preview each have `availableCash`. They are equal unless the account changed after the page was opened. The Cash card shows the figure of the account item on its row "Available"; the row "after" uses the two figures of the preview, which are newer. When the two reads differ, "Available" minus the most the order reserves is not the row under it. The order call invalidates the account read, so the account page is right after Confirm.
- **The page can be opened for an account that takes no order**: an External account, a Closed one, or one that follows a portfolio (the button of the account page is disabled for the last, D69). The form is shown and the preview answers 400 with the server's sentence, as today.
- **The pages under an account name the account in four ways.** "Advisory fee" and "Value on a day" have a link to the account under the title; Transfer has "From <account> (<customer>)" there; Close has the name in the title; Place order had nothing before this cut. This file gives Place order the Account card and does not change the others.

---

## Points confirmed

Accepted 2026-12-03 as recommended. Each point states the choice, written into the sections above, and the alternative that was not taken. Points 7 and 8 are the roadmap's "Also decide" for the Sell side; an account that follows a portfolio is unchanged, as the roadmap says.

1. **Side is two segments, a shared component.** Recommended: as drawn; two options are both seen, and one press changes the side where a select takes two. The convert form and the New account form have a choice of two that could take it later. Alternative: the select of today.
2. **The instrument is one field with a list under it, in place of a search field and a select.** Recommended: as drawn, and it removes a step: today a user types in one field and then opens another control to pick. The search is the one D70 has, in the page. Alternative: the two controls of today.
3. **A row shows the quote currency, not the last price.** Recommended: the instrument item has no price, and a price in the list needs a field on the item or a call per row, which is a Feature Spec. The currency is the fact that decides whether the row can be bought. Alternative: a Feature Spec for a last price on the instrument item, before this cut.
4. **No "Estimated value" block.** Recommended: the preview sentence already gives the estimate with the price, its date and the fee, and the order in words gives it a second time. A third copy says nothing new, and its note "The fee is added at review" is not true of this page. Alternative: the block as drawn, with the sentence shortened to the fee and the reservation, which changes the words of D70.
5. **The list shows 8 rows at most.** Recommended: the column stays about as high as the account column, and a user who types two letters has fewer than 8. Alternative: every match in a list that scrolls.
6. **"Available after this order is placed" has no "≈" and uses `maximumCost`.** Recommended: roadmap Q13 chose the most the order reserves, so the figure is exact for the preview it comes from; "≈" would say it is the estimate. Alternative: "≈", because the order reads the price again when it is placed (orders R17).
7. **A sell has no cash figure after, and a note that says why.** Recommended: the proceeds depend on the fill, on the fee and, in another currency, on a rate of that day; a figure would be an invented number (U8). Alternative: "about" `availableCash` plus `estimatedGross`, for a sell in the account's currency only.
8. **The holding line shows the quantity when the order is filled, for a buy and for a sell.** Recommended: as drawn for a buy ("69 → 89"); the holding changes at the fill, not when the order is placed, and the words under the figures say so. The quantity a sell reserves is already in "<n> reserved" on the account page once the order is placed. Alternative: for a sell, "available to sell" now and after the order is placed, which is a second pair of figures on the same line.
9. **No path before the title.** Recommended: this closes "Still open" of nav groups. The nav marks Accounts with its group open, the Account card names the account as a link, and "Cancel" goes back. A path on one of the pages under an account, and on no other, would be a pattern used once. Alternative: the path as drawn, here first, and on the other pages under an account with the page pass.
10. **The button reads "Review order", and the page gains "Cancel".** Recommended: the transfer and convert forms have "Review transfer" and "Review conversion"; a form with a footer needs a way out beside its button. Alternative: "Review", and the Back of the browser.
11. **Reserved and the unpaid fee have a minus sign in the Cash card.** Recommended: as drawn; the card reads as a sum from Cash down to Available. The account page shows the same figures without a sign, in a grid that is not a sum. Alternative: no sign, as on the account page.
12. **The Review card opens with the order and the account in words.** Recommended: U5 asks for the action in words where it is committed, which is Confirm, and the transfer form names both accounts there. Alternative: the two sentences of today only.
13. **The order in words gives the estimate before fees, for a buy and a sell.** Recommended: it is the figure the preview sentence opens with, so the two agree at a glance. Alternative: for a buy the estimate with the fee, "about 1,005.00 USD with fees", which is a third figure on the page.
14. **"Available to withdraw" is not in the Cash card.** Recommended: it does not decide an order, since an order may spend cash that is not settled. Alternative: the row, as on the account page.
15. **The acceptance ids are `PO`, in this file; D70 points here.** Recommended: as the other cuts of the roadmap. Alternative: the rules in D70.

---

## Still open

- The last price in a row of the instrument list (a field on the instrument item, by a Feature Spec).
- A firm with more than 100 enabled instruments: a search on the server, with the instrument typeahead (Dashboard contract, "Still open").
- The one field with a list for the other instrument pickers: the transaction form, Adjust, Transfer securities, a migration batch.
- `SegmentedField` for the "I sell" / "I buy" choice of the convert form and the Custody choice of the New account form.
- One way to name the account on every page under an account ("Found while writing").
- A cash figure after a sell.
- A limit order.

---

## Changes to other docs

Made when this file was accepted (2026-12-03). Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | Routes, `/accounts/:id/order`: D69, D70 and PO1–PO18. D70: Side is two segments, the instrument one field with a list, the button "Review order"; the layout, the account column and the order in words are this file; the preview sentence, the limit sentence and the two calls stay as written. "Still open": the instrument typeahead also covers a firm with more than 100 instruments. A section "Place order page" that points here. History row |
| [adviser-portal-visual-language.md](adviser-portal-visual-language.md) | "Type and measures": `SegmentedField`. "Tokens", `--primary-subtle`: a chosen row is the row of the instrument list, and the chosen segment. History row |
| [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) | "Still open": the path before the title is decided for Place order too (none); the line goes |
| [adviser-portal-advisory-fees.md](adviser-portal-advisory-fees.md) | "Forms that show available cash", Place order: the unpaid fee is also a row of the Cash card (PO12), and the line above the form stays. FA28 keeps its text. History row |
| [features/orders.md](../features/orders.md) | §9, D70: the copy of the row follows the Dashboard contract, and names this file. History row |
| [README.md](README.md) | The row of this file: accepted. The row of the roadmap says so |
| [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) | UI7 and §8 step 6: accepted. §10.5 becomes a pointer to this file |
| [docs/README.md](../README.md) | The roadmap row: UI7 accepted |
| [glossary.md](../glossary.md) | None: no new term |

---

## History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/adviser-portal/adviser-portal-place-order.md`).

| Date | With | Section |
| --- | --- | --- |
| 2026-12-04 | [adviser-portal-control-widths](adviser-portal-control-widths.md) | The form: the widths of its fields |
| 2026-12-23 | [adviser-portal-advice-records](adviser-portal-advice-records.md) | "Quantity and Memo": the optional select "Advice it comes from". Accepted, not landed |
| 2026-12-23 | [adviser-portal-advice-records](adviser-portal-advice-records.md) | The select "Advice it comes from" landed. No rule changed |
| 2026-12-27 | [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) | Opened from a fund account the page names the fund, and has no trade fee line and no advice select (its FU37). Accepted, landed 2026-12-27 |
