---
title: Adviser Portal — Dashboard, net worth in two parts, customers and holdings
status: accepted
phase: 2
language: en
created: 2026-12-03
updated: 2026-12-03
related:
  - README.md
  - adviser-portal-dashboard.md
  - adviser-portal-dashboard-work-first.md
  - adviser-portal-visual-language.md
  - ../roadmaps/adviser-portal-interface-roadmap.md
  - ../features/net-worth-breakdown-fold.md
  - ../features/net-worth.md
  - ../features/valuation-history.md
  - ../features/custody-mode-grouping.md
  - ../customer-portal/customer-portal.md
  - ../glossary.md
---

# Adviser Portal — Dashboard, net worth in two parts, customers and holdings

Portal cut for the second part of the new Dashboard. It is item **UI5** of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md), step 5 of its §8. It owns the rows `NP` below. The page stays a page of [adviser-portal-dashboard.md](adviser-portal-dashboard.md), the Dashboard contract: its rows D3, D4, D24 and D25 are changed in place and point here.

Since [work first](adviser-portal-dashboard-work-first.md) (UI3) the Dashboard shows the net worth of now as one figure, and each currency with its value in the reporting currency. Its other parts are as they were: funds under management and External assets are two lists of amounts per currency, a customer has a list of amounts in several currencies, and a top holding has its market value in its own currency only. Since [net-worth-breakdown-fold](../features/net-worth-breakdown-fold.md) (UI4) the read sends the value of each of these in the reporting currency, and the top holdings come ranked by it. The page shows the new order and no value that explains it.

This cut shows those values. It needs **no server change**: no route, field, permission, problem code or BFF prefix. Every value it shows is a `folded` of `GET /net-worth` that UI4 added. So it is a portal spec and not a Feature Spec (roadmap §1).

**Status is `accepted`** (2026-12-03). It is the build contract of UI5. "Points confirmed" lists what this file decides beyond the roadmap.

Decided by the roadmap, and written as rules here: net worth is shown as a total with its two parts, funds under management and External assets, each with its share (K3, U4); a customer has one value, with the amounts per currency under the name (K4); the card shows the figures of now, and the chart keeps its own (Q11); By account type stays (Q8); a headline amount has the portal's format (Q9); the page shows a value in the reporting currency only when the server sent it (U11), and what is not folded has no value and no share (U8).

---

## Current slice

**In**

- The net worth card in two parts: a bar and two lines, funds under management and External assets, each with its value in the reporting currency and its share of the total.
- By customer with one value per customer, the amounts per currency under the name, the largest value first, and the first 10 rows shown.
- By account type in the same form, with the share.
- Top holdings with the value in the reporting currency and the share, in the order the server sends.
- What each of these shows when a currency is not folded.
- The place of each part. The two figures of D24 leave the page: the card holds them.
- One shared component, the parts bar, and one colour for its second part.

**Out**

- The Dashboard of the Customer Portal. Its rows change only if its owner asks (roadmap UI5, "Also decide"; UI9). It keeps showing the top holdings in the order sent, with no value ([customer-portal](../customer-portal/customer-portal.md), "Still open").
- The first row but for the card: the "Waiting for someone" panel and the chart are as work first left them. So is the table By currency.
- A custody split of a customer, of an account type or of a holding (custody-mode-grouping, Out).
- A share of a customer.
- A page of every holding of the firm. Top holdings holds at most 10 ([net-worth-breakdown-fold](../features/net-worth-breakdown-fold.md) R11).
- A paged read of net worth per customer (net-worth-breakdown-fold, "Still open").
- The rate and its date beside a value. The read sends them (`fx`); the page does not show them (work first, "Still open").
- A mark on a holding that has no price.
- A comparison with an earlier day (net-worth, Out).
- Any server change.

---

## Routes

None is added or changed. `/dashboard` keeps its roles.

---

## Session

Unchanged. BFF cookie. Missing / dead session → authorize flow. Wrong role → `/forbidden`.

---

## Calls

No call is added to the portal, and none is changed. The page reads what work first reads ("Calls"): `GET /net-worth`, the funds under management series, `GET /currencies` and, for a TenantAdmin, the three counts.

New here is which fields of `GET /net-worth` the page reads:

| Field | For |
| --- | --- |
| `folded` of the `Custodial` and of the `External` entry of `breakdowns.byCustodyMode` | The two lines and the bar of the card |
| `folded` of each entry of `breakdowns.byCustomer` | By customer |
| `folded` of each entry of `breakdowns.byAccountType` | By account type |
| `folded` of each item of `breakdowns.topHoldings` | Top holdings |
| The top-level `folded.total` and `folded.currency` | The share of each of these, and the currency every value is in |

Both net-worth reads always send these fields since UI4 (net-worth-breakdown-fold R4, R8, R12), and the type of the portal requires them.

---

## Layout

The page, top to bottom:

| Row | Content | Rows |
| --- | --- | --- |
| Heading | "Dashboard" | NP1 |
| 1 | "Waiting for someone", the net worth card in two parts, the chart "Funds under management over time" | NP2–NP6 |
| 2 | "By currency" (work first WF9–WF13, unchanged) | NP1 |
| 3 | "By customer" and "Top holdings", side by side | NP7–NP11, NP13–NP15 |
| 4 | "By account type" | NP12 |

- Row 1 is as work first has it: its columns, its order in the document and its breakpoint do not change.
- **The two figures of D24 are gone.** "Funds under management" and "External assets" were two tables of amounts per currency under By currency. They are the two lines of the card now.
- Row 3 is two columns of equal width from the `xl` breakpoint, By customer at the left. Below that width the two stack, By customer first.
- By account type is the last part: the third table, not drawn in the mockups (roadmap Q8).

Each table is in a card, as today.

---

## One value for several currencies

Three parts of the page show an **entry**: a line of the card (one custody mode), a row of By customer and a row of By account type. Each entry has amounts in one or more currencies and, since UI4, a `folded` of its own: a total in the reporting currency, `complete`, and one line per currency with its `total` in that currency, its `status` and its `value`. The three parts show an entry by the same rules.

**The value.** `folded.total` of the entry, in the reporting currency.

**The amounts.** Under the name of the entry, one line in 12 px and `muted-foreground`: the `total` of each line of the entry's `folded.currencies`, written by `formatMoney` with the decimal places of its currency, in the order sent (by currency code), with " · " between them ("2,200.00 NZD · 1,000.00 USD"). An amount is not wrapped; the line wraps between amounts. **An entry whose only line is in the reporting currency shows no amounts**: the line would repeat the value.

**What is not folded.**

| The lines of the entry | The value shows | Under the value |
| --- | --- | --- |
| Every line is `Folded` | `folded.total` | Nothing |
| Some are `Folded`, some are not | `folded.total` | "Not counting JPY", the currencies whose line is not `Folded`, by code, with ", " between them, in 12 px and the `attention` text colour |
| None is `Folded` | "Not converted", in the `attention` text colour, in place of the value | Nothing. The entry has no share |

The reason a currency is not folded (no exchange rate, or one too old) is not repeated for each entry. The card and By currency say it once for each currency (work first WF3, WF11), and a currency has one status in the whole read (net-worth-breakdown-fold R3).

**The share**, where a part shows one: the entry's `folded.total` over the top-level `folded.total`, written by `formatShare` (work first, "By currency": one decimal, rounded half away from 0, "<0.1%" for a share above 0 that rounds to 0.0). No share is shown when the top-level `folded.total` is 0 or below, and none for an entry with no `Folded` line.

**The order**, where a part ranks its entries: first the entries with at least one `Folded` line, by `folded.total`, the largest first; after them the entries with none. Each part names its tie-break.

The page adds nothing up. The value of an entry is the one the server sent, and the total beside the two lines of the card is the top-level `folded.total`, not the sum of the two.

---

## The net worth card in two parts

The card keeps what work first gave it (WF2–WF4): the key figure "Total net worth", the line that says the basis, and the line "Not counted: …". Under them it gains a bar and two lines.

| Line | Label | Under the label | Entry |
| --- | --- | --- | --- |
| 1 | "Funds under management" | "Custodial accounts", then the amounts | The `Custodial` entry of `byCustodyMode` |
| 2 | "External assets" | "External accounts", then the amounts | The `External` entry |

Rules:

- A line has, at the left, a mark in the colour of its part of the bar, the label in 13 px and weight 500, and under it the words and the amounts in 12 px and `muted-foreground`. At the right it has the value, written by `formatMoney` in the reporting currency, in 13 px, weight 600 and tabular figures; under it the share in 12 px and `muted-foreground`; and under that "Not counting …" when it applies.
- The two lines are always in this order, funds under management first.
- **A custody mode with no entry** (no Open account of that mode in scope; custody-mode-grouping R5) keeps its line. The line shows "None" in `muted-foreground` in place of the value, and no share, as D25 has "None." today.
- **With no entry at all** (`byCustodyMode` is empty: no Open account in scope) the card has no bar and no line. It reads "0.00 NZD" and "No balances." as today (WF4).
- The two values are figures of now at today's rates, as the total above them is (roadmap Q11). The chart beside the card shows funds under management up to the last final day at each day's rate, and says so in its own sentence (D107). The two differ by design; the card repeats no figure of the chart.
- The card shows no note about External assets. The "not checked" note is for the Customer only (D25).

### The parts bar

A shared component, `PartsBar` in `shared/components`, beside `ShareBar`.

- A bar 8 px high and as wide as the card, of two parts with a gap of 2 px between them and a radius of 4 px at its two ends.
- The first part is funds under management, in `primary`. The second is External assets, in `chart-2`, which gets a value in this cut ("Changes to other docs"): `#B8C4CC` in the light set and `#56657A` in the dark set. The two differ in lightness in both sets (roadmap U9).
- The width of a part is its share of the bar. A part with a share above 0 is at least 2 px wide. A part whose entry has no share, or a share of 0 or below, is not drawn.
- The bar is not drawn when no part is.
- The bar and the two marks are hidden from a screen reader. The share of each part is text in its line, and the value is beside it: a bar is never the only sign of size (roadmap §10.3).

---

## By customer

From `breakdowns.byCustomer`. Its section title is "By customer".

| Column | From | Cell |
| --- | --- | --- |
| Customer | `name`, `customerId`, `folded.currencies` | The name, a link to `/customers/:id` as today; under it the amounts |
| Net in NZD | `folded.total` | Numeric, with the decimal places of the reporting currency and no code. The header names `folded.currency`. "Not counting …" under it, or "Not converted" in its place, by the rules above |

Rules:

- **Order.** The entries with at least one `Folded` line, by `folded.total`, the largest first, then by `name`, then by `customerId`. After them the entries with none, by `name`, then by `customerId`. The server sends the customers by name (net-worth, "Breakdown sort"); the page sorts them.
- **The first 10.** The table shows the first 10 rows of that order. When the read has more, a button under the table reads "Show all 24", with the number of entries, and shows every row; it then reads "Show the first 10". The choice is not kept: the page opens with 10 rows.
- The read holds every customer in scope who has an Open account (net-worth R5), so "Show all" sends no call.
- A customer has no share (point 5).
- With no entry the section shows "None.", as today.
- D4 holds: the Dashboard lists a net worth summary per customer, and a click on the name opens `/customers/:id`.

---

## By account type

From `breakdowns.byAccountType`. Its section title is "By account type".

| Column | From | Cell |
| --- | --- | --- |
| Type | `type`, `folded.currencies` | The type name as sent, as today; under it the amounts |
| Net in NZD | `folded.total` | As By customer |
| Share of net worth | `folded.total` over the top-level `folded.total` | Numeric: the share bar, then the percentage, as By currency |

Rules:

- **Order.** As By customer, with `type` as the tie-break.
- Every entry is shown. There are at most as many as there are account types.
- An entry with no `Folded` line shows "Not converted" across the last two columns.
- No share column is drawn when the top-level `folded.total` is 0 or below.
- With no entry the section shows "None.", as today.

---

## Top holdings

From `breakdowns.topHoldings`. Its section title is "Top holdings".

| Column | From | Cell |
| --- | --- | --- |
| Symbol | `symbol` | The symbol |
| Quantity | `quantity` | Numeric, as sent, grouped, as today |
| Market value | `marketValue`, `currency` | Numeric, written by `formatMoney` with the decimal places of its currency and the code ("800.00 USD") |
| In NZD | `folded.value` | Numeric, with the decimal places of the reporting currency and no code. The header names the top-level `folded.currency` |
| Share | `folded.value` over the top-level `folded.total` | Numeric: the percentage, written by `formatShare`. No share bar |

Rules:

- **Order.** As sent. The server ranks the holdings by their value in the reporting currency, puts the holdings that are not folded last and sends at most 10 (net-worth-breakdown-fold R10, R11). The page does not sort and does not cut.
- **The Currency column is gone.** The code is in the Market value cell.
- **A holding that is not folded** (`folded.status` `NoRate` or `StaleRate`) has, across the last two columns, "Not converted (no exchange rate)" or "Not converted (exchange rate too old)", in the `attention` text colour, as a row of By currency has (work first WF11). It has no value and no share.
- **A holding with no price** is listed as the server sends it: market value 0 and, when its currency is folded, a value of 0 and a share of "0.0%" (net-worth-breakdown-fold R9).
- The header of the last column is "Share": the table is half as wide as By currency. It is the share of net worth, as in the other tables.
- No share column is drawn when the top-level `folded.total` is 0 or below.
- **One currency, the reporting currency.** When the top-level `currencies` holds the reporting currency only, nothing is folded, and the table has no "In NZD" column: it would repeat Market value. The share stays. It is the rule By currency has (work first WF13).
- With no item the section shows "None.", as today.

---

## Worked example

It is example 1 of [net-worth-breakdown-fold](../features/net-worth-breakdown-fold.md) §1.1, as a TenantAdmin reads it on the Dashboard. The reporting currency is NZD. The JPY → NZD rate is too old, so JPY is not folded anywhere in the read. The top-level `folded.total` is 6,432.00 and `folded.complete` is `false`.

**The card.** "6,432.00 NZD", "In NZD at today's exchange rates · 3 currencies" and "Not counted: JPY (exchange rate too old)", as work first. Then the bar, with 34.2% in `primary` and 65.8% in `chart-2`, and:

| Label | Under the label | Value | Share | Under the value |
| --- | --- | --- | --- | --- |
| Funds under management | Custodial accounts | 2,200.00 NZD | 34.2% | |
| External assets | External accounts · 1,200,000 JPY · 2,500.00 NZD · 1,000.00 USD | 4,232.00 NZD | 65.8% | Not counting JPY |

Funds under management has NZD only, so it shows no amounts.

**By customer.**

| Customer | Net in NZD |
| --- | --- |
| Customer A<br>2,200.00 NZD · 1,000.00 USD | 3,932.00 |
| Customer B<br>1,200,000 JPY · 2,500.00 NZD | 2,500.00<br>Not counting JPY |

**By account type.**

| Type | Net in NZD | Share of net worth |
| --- | --- | --- |
| Brokerage<br>1,200,000 JPY · 2,200.00 NZD · 1,000.00 USD | 3,932.00<br>Not counting JPY | 61.1% |
| Bank | 2,500.00 | 38.9% |

**Top holdings.**

| Symbol | Quantity | Market value | In NZD | Share |
| --- | --- | --- | --- | --- |
| UUU | 20 | 800.00 USD | 1,385.60 | 21.5% |
| AAA | 100 | 1,200.00 NZD | 1,200.00 | 18.7% |
| NNN | 10 | 0.00 USD | 0.00 | 0.0% |
| JJJ | 1,000 | 1,200,000 JPY | Not converted (exchange rate too old) | |

What the example shows:

- The two lines of the card add up to the total here. They need not: each is rounded on its own, so the two may differ from the total by a minor unit (net-worth-breakdown-fold R7, example 2), and the two shares may add up to 99.9% or 100.1%. The page changes no figure to hide it.
- Customer B and Brokerage are ranked by a total that leaves their JPY out. "Not counting JPY" says so in the row.
- `UUU` is above `AAA`, which has the larger number in its own currency. The value beside it says why.
- `JJJ` has the largest number and is last. It is not ranked against amounts of another currency.

---

## Acceptance (NP)

| ID | Behaviour |
| --- | --- |
| NP1 | `/dashboard` shows its parts in the order of "Layout": row 1, By currency, By customer and Top holdings in one row, By account type. There is no section "Funds under management" and no section "External assets" under By currency. Row 1 but for the card, and By currency, are as work first has them. |
| NP2 | Under the total and its notes the net worth card shows two lines, "Funds under management" with "Custodial accounts" and "External assets" with "External accounts", in that order. Each has the `folded.total` of its entry of `byCustodyMode`, written by `formatMoney` in the reporting currency, and its share, that value over the top-level `folded.total`, written by `formatShare`. With the worked example they read 2,200.00 NZD with 34.2% and 4,232.00 NZD with 65.8%. |
| NP3 | A line of the card shows the amounts of its entry after the words under its label, and "Not counting <currencies>" under its share when the entry is partly folded. A line whose entry has no `Folded` line shows "Not converted" in the `attention` text colour and no share. |
| NP4 | A custody mode with no entry keeps its line, with "None" in place of the value and no share. With `byCustodyMode` empty the card has no bar and no line, and reads as WF4. No share is shown when the top-level `folded.total` is 0 or below. |
| NP5 | The card shows a parts bar above the two lines: the first part in `primary` with the share of funds under management as its width, the second in `chart-2` with the share of External assets. A part with a share above 0 is at least 2 px wide; a part with no share is not drawn; with no part there is no bar. The bar and the mark of each line are hidden from a screen reader. |
| NP6 | The card shows the figures of now, and it does not add them up: the total is the top-level `folded.total`. The chart of D107 beside it is unchanged. |
| NP7 | By customer has the columns Customer and "Net in <reporting currency>". The name is a link to `/customers/:id`. The value is the `folded.total` of the entry, numeric, with the decimal places of the reporting currency and no code. |
| NP8 | Under the name of an entry are its amounts: the `total` of each line of its `folded.currencies`, written by `formatMoney`, by currency code, with " · " between them. An entry whose only line is in the reporting currency shows none. The same holds for a line of the card and a row of By account type. |
| NP9 | An entry that is partly folded shows "Not counting <currencies>" under its value, the currencies by code, in the `attention` text colour. An entry with no `Folded` line shows "Not converted" in the `attention` text colour in place of its value. The same holds in By account type. |
| NP10 | The rows of By customer are in the order of their `folded.total`, the largest first, then by name, then by `customerId`; an entry with no `Folded` line comes after the others, by name. With the worked example the rows are Customer A, then Customer B. |
| NP11 | By customer shows the first 10 rows of its order. With more than 10 entries a button under the table reads "Show all <n>" and shows every row, and then reads "Show the first 10". With 10 entries or fewer there is no button. The button sends no call. |
| NP12 | By account type has the columns Type, "Net in <reporting currency>" and "Share of net worth", with the amounts under the type name, the order of NP10 with `type` as the tie-break, and in the last column the share bar and the percentage. An entry with no `Folded` line shows "Not converted" across the last two columns. With the worked example the rows are Brokerage with 61.1% and Bank with 38.9%. |
| NP13 | Top holdings has the columns Symbol, Quantity, Market value, "In <reporting currency>" and Share, every column but Symbol numeric. Market value is written by `formatMoney` with its code; there is no Currency column. The value is `folded.value` and the share is that value over the top-level `folded.total`. The rows are in the order sent. |
| NP14 | A holding whose `folded.status` is not `Folded` shows "Not converted (no exchange rate)" or "Not converted (exchange rate too old)" across the last two columns, in the `attention` text colour, with no value and no share. A holding with market value 0 in a folded currency shows a value of 0 and "0.0%". With the worked example the rows are UUU, AAA, NNN, JJJ. |
| NP15 | When the top-level `currencies` holds the reporting currency only, Top holdings has no "In <reporting currency>" column, and no entry shows amounts under its name. |
| NP16 | The page sends the calls of work first WF15 and no other. It works out no value in the reporting currency and adds none up: a value it shows is one the server sent, and a share is one sent value over another. |

---

## Tests

Portal tests assert, in `src/features/dashboard/DashboardPage.test.tsx`, with the worked example as the fixture:

- NP1 by the order of the parts in the document, and by the two sections that are gone.
- NP2 to NP4 and NP6 on the card: the two lines with their values and shares, the amounts, an entry that is partly folded, one with no `Folded` line, a custody mode with no entry, no entry at all, and a total of 0.
- NP7 to NP11 on By customer: the columns, the link, the amounts, the two notes, the order, and the button with 10 entries and with 11.
- NP12 on By account type.
- NP13 to NP15 on Top holdings: the columns, the format of each cell, the row that is not converted, the holding with no price, and the table of one currency.
- NP16 by the calls the page sent.

`src/shared/components/PartsBar.test.tsx` asserts NP5: the width of each part, the least width, a part that is not drawn, no bar with no part, and that the bar is hidden from a screen reader.

Tests that change with their rows:

- "DashboardPage layout" asserts the order of NP1 in place of the order of WF1.
- The test of the two figures of D24 and of the three breakdowns (WF14) asserts NP2 to NP15 in its place. The assert that the Net cell of By customer and of By account type is a list of amounts ("6,000.00 NZD") becomes the assert of NP8.
- The fixtures of the page gain `folded` on each entry and each holding, which the server always sends since UI4.
- `src/theme.test.ts` reads the two values of `--chart-2` (VL1). It asserts no contrast for it: it is not a text colour.

Not asserted by a test: the width of a column of row 3, the breakpoint, the height of the bar and a colour value. The test environment has no layout. The page is looked at in the browser at a wide, a middle and a narrow window, in both themes, as a TenantAdmin and as an Adviser, with the worked example and with one currency, before the cut lands.

---

## Where this differs from the mockups

Found while writing, by reading the portal's code, the mockup A′ and the Feature Specs.

| Mockup | The portal | This file |
| --- | --- | --- |
| The two lines of the card with "Custodial accounts" and "External accounts" under the label, and no amount per currency | The two figures of D24 list the amounts per currency | The amounts are under the label, after the words, so that nothing the page showed is lost (point 2) |
| "NZD 3,639,159", with no decimals | "3,639,159.00 NZD" everywhere | The portal's format, with the decimal places of the currency (roadmap Q9) |
| The second part of the bar in `#B8C4CC` | No token has this colour | `chart-2` gets it, with a value for the dark set (point 3) |
| The bar has a name for a screen reader | The share bar is hidden from one, and its percentage is text | Hidden, as the share bar: the two shares are text in the lines |
| By customer in the order of the names, 8 rows | The read sends every customer, by name | The largest value first, and the first 10 (point 4) |
| A link "All 24 customers" | The customers list shows no net worth, and the number would count the customers with an Open account only | A button "Show all 24" that shows the rest in place. The nav has Customers (point 4) |
| "NZD 29,475.48 · USD 190,050.04" under a name | "29,475.48 NZD" everywhere | The portal's format |
| The whole cell of a customer is a link | The name is the link | The name, as today |
| Market value with its code in a smaller grey text | — | `formatMoney`, one style |
| No row that is not converted, and no currency that is not folded, anywhere | The read marks them | "Not counting …", "Not converted" and the row of NP14 |
| "Largest in NZD first" beside the title of Top holdings | By currency has no such note | None. The value column shows the order |
| By account type not drawn | A third table | Row 4, with the share (roadmap Q8, point 6) |
| One currency never drawn | By currency drops its value column then | Top holdings drops "In NZD", and no entry shows amounts (point 9) |

---

## Points confirmed

Accepted 2026-12-03 as recommended. Each point states the choice, written into the sections above, and the alternative that was not taken.

1. **The two figures of D24 leave the page; the card holds them.** Recommended: it is what the roadmap decided (K3, UI3 "until UI5 replaces their form"), and a figure shown twice on one page, once per currency and once folded, asks which one is right. Alternative: keep the two tables under By currency beside the new card.
2. **The amounts per currency are under each line of the card.** Recommended: the page shows funds under management per currency today, and the glossary defines it per currency; under the label they cost two or three lines of 12 px, and a reader can check the value by hand (net-worth-breakdown-fold, story 6). It is also the rule By customer has, so the three parts share one form. Alternative: as drawn, with the two words only, and funds under management per currency on no page.
3. **The second part of the bar has the token `chart-2`, with new values.** Recommended: it is the second colour of a figure, which is what the token is named for; nothing uses it, and its values today are the greys of the first theme. Feature code may not name a colour (visual language). Alternatives: a new token `--part-rest`; or the track of a share bar (`muted`), where External assets would be the empty part of a bar and hard to see.
4. **By customer is ranked by value and shows the first 10, with "Show all" in place.** Recommended: every other table of the page lists the largest value first, a firm can have hundreds of customers, and a cut by name would show the start of the alphabet. The read already holds every row, so "Show all" costs no call. Alternatives: every customer by name, as today; or 10 rows and a link to the customers list, which shows no net worth.
5. **A customer has no share.** Recommended: as drawn; By customer sits in half the width, and the share of one customer in the firm is not what the table is read for. Alternative: a share column, as By account type has.
6. **By account type is the last row, in the form of By customer, with the share.** Recommended: account types divide net worth as currencies and custody modes do, there are four at most, and the table has the full width for a share bar. Alternative: beside By currency, which has no room at a middle window.
7. **Top holdings has the percentage and no share bar; its header is "Share".** Recommended: as drawn; five columns in half the width leave no room for a bar of 64 px. Alternative: the bar and "Share of net worth", and a table that scrolls sideways at a middle window.
8. **"Not counting JPY" under a value, and "Not converted" in place of one.** Recommended: an entry can hold several currencies that are not folded, each for its own reason, and the reason is said once for each currency in the card and in By currency. A holding has one currency, so its row says the reason, as a row of By currency does. Alternative: the reason in every row.
9. **With one currency, the reporting currency, Top holdings has no "In NZD" column and no entry shows amounts.** Recommended: it is the rule By currency has (WF13); the column and the line would repeat the figure beside them. Alternative: one layout always.
10. **Every line that is not `Folded` is named, also when its amount is 0.** Recommended: it is what the card does since UI3 (WF3) and what `complete` says; a rule of its own for 0 would make the entry and the total disagree. Alternative: leave out a currency whose amount is 0, since it changes no figure.
11. **The page does not add up the two parts.** Recommended: the total is the server's, and the parts may differ from it by a minor unit (net-worth-breakdown-fold R7); roadmap U11. Alternative: none that keeps one rounding rule.
12. **The values fold `net`; D24 showed `assets.total`.** Recommended: they are the same while no account type has a liability (net-worth R8), and the parts must add up to the total, which folds `net` (net-worth-breakdown-fold, point 2). Alternative: none on the page; the read sends no fold of `assets.total`.
13. **The Customer Portal Dashboard does not change.** Recommended by the roadmap. Alternative: the value and the share of a top holding there too, in this cut.
14. **The acceptance ids are `NP`, in this file; the rows of the Dashboard contract point here.** Recommended: as work first. Alternative: new `D` rows in the contract.

---

## Still open

- The value of a top holding on the Customer Portal Dashboard, or another order there (customer-portal, "Still open"; roadmap UI9).
- A paged read of net worth per customer, for a firm with very many (net-worth-breakdown-fold, "Still open"). Until then the read holds every customer and "Show all" shows them.
- A page of every holding of the firm, or a count of the holdings that Top holdings leaves out.
- A mark on a holding with no price. The read does not say that a market value of 0 is a missing price.
- Funds under management that leaves a liability out, once an account type has one (net-worth-breakdown-fold, point 2).
- The rate and its date beside a value in the reporting currency (work first, "Still open").

---

## Changes to other docs

Made when this file was accepted (2026-12-03). Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | Routes, `/dashboard`: the parts are those of this file; "the two figures per custody mode" goes. D3: the three breakdowns with their value in the reporting currency (NP7–NP15). D4: the net worth summary of a customer is the row of NP7–NP11. D24: the two figures are the two lines of the card (NP2–NP6). D25: "None" in the line (NP4). A section "Net worth in two parts, customers and holdings" that points here. "Still open": its first item goes. History row |
| [adviser-portal-dashboard-work-first.md](adviser-portal-dashboard-work-first.md) | "Layout": rows 3 to 6 are those of this file. "The other tables" and WF14: replaced by this file, the rows keep their ids. "The net worth card": the two lines are this file. "Still open": its last item goes |
| [adviser-portal-visual-language.md](adviser-portal-visual-language.md) | "Tokens": `--chart-2` has `#B8C4CC` and `#56657A`, the second part of a parts bar; VL1 names `--chart-3` to `--chart-5` as before. "Type and measures": the parts bar. History row |
| [README.md](README.md) | The row of this file: accepted. The row of the roadmap says so |
| [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) | UI5 and §8 step 5: accepted. §10.3: the rows of UI5 become a pointer to this file |
| [docs/README.md](../README.md) | The roadmap row: UI5 accepted |
| [glossary.md](../glossary.md) | "Share of net worth": also of a custody mode, an account type and a top holding, with this file as a contract. "Funds under management" and "External assets": shown as the two parts of the net worth card |
| [customer-portal.md](../customer-portal/customer-portal.md) | None |

No Feature Spec changes: the page reads fields that [net-worth-breakdown-fold](../features/net-worth-breakdown-fold.md) already states. Its §9 and "Still open" name UI5 as the page; they are reworded to name this file.

---

## Suggested commits

One behaviour per cycle: a failing test, then the change.

1. An entry in By customer: the columns, the value, the amounts under the name, "Not counting …" and "Not converted" (NP7–NP9).
2. By customer: the order, the first 10 and "Show all" (NP10, NP11).
3. By account type, with the share (NP12).
4. Top holdings: the columns, the value and the share, a holding that is not converted, one with no price (NP13, NP14).
5. One currency: no value column in Top holdings and no amounts (NP15).
6. The parts bar, with the values of `chart-2` (NP5).
7. The net worth card in two parts: the two lines, the amounts, a custody mode with no entry, no entry at all (NP2–NP4, NP6).
8. The layout: By customer and Top holdings in one row, By account type last, the two figures of D24 gone (NP1, NP16).
9. Landing: the changes of "Changes to other docs", and the page looked at in the browser at a wide, a middle and a narrow window, in both themes.
