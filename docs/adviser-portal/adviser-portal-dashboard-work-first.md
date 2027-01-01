---
title: Adviser Portal — Dashboard, work first and comparable currencies
status: accepted
language: en
created: 2026-12-03
updated: 2027-01-01
related:
  - adviser-portal-due-diligence.md
  - README.md
  - adviser-portal-dashboard.md
  - adviser-portal-visual-language.md
  - adviser-portal-nav-groups.md
  - ../roadmaps/adviser-portal-interface-roadmap.md
  - ../features/net-worth.md
  - ../features/valuation-history.md
  - ../features/custody-mode-grouping.md
  - ../features/in-kind-transfers.md
  - ../features/adjustment-review.md
  - ../glossary.md
---

# Adviser Portal — Dashboard, work first and comparable currencies

Portal cut for the first part of the new Dashboard. It is item **UI3** of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md), step 3 of its §8. It owns the rows `WF` below. The page stays a page of [adviser-portal-dashboard.md](adviser-portal-dashboard.md), the Dashboard contract: its rows D2, D24, D107 and D108 are changed in place and point here.

Before this cut the Dashboard showed a table of totals per currency, one line with the total in the reporting currency, two lists of totals per custody mode, a chart and three breakdowns, one under the other. It showed nothing that waits for a person, and its amounts were printed as the server sent them, side by side in different currencies. The design review of 2026-12-03 asked for the work first (roadmap K2) and for amounts that can be compared (K4).

This cut is the part that needs **no server change**: no route, field, permission, problem code or BFF prefix. The value of each currency in the reporting currency is already in `folded.currencies[].value` of `GET /net-worth` ([valuation-history](../features/valuation-history.md) R14). So it is a portal spec and not a Feature Spec (roadmap §1). The part that needs the fold of the breakdowns is UI5, after UI4.

**Status is `accepted`** (2026-12-03), landed 2026-12-03. It is the build contract of UI3. "Points confirmed" lists what this file decides beyond the roadmap.

Decided by the roadmap, and written as rules here: the panel has the three counts of the nav, and an Adviser sees no panel (Q7); By account type stays, and recent activity leaves the contract (Q8); a headline amount has the portal's format (Q9); the page shows a value in the reporting currency only when the server sent it (U11), and a currency that is not folded has no value and no share (U8).

---

## Current slice

**In**

- A first row with three parts: the "Waiting for someone" panel, the net worth card with the total in the reporting currency, and the chart of funds under management.
- The table of totals per currency, "By currency", with the value of each currency in the reporting currency and its share of the total, the largest value first, and a total row.
- A currency that is not folded, in the card and in the table.
- The place of every other part of the page.
- The amounts of the page in the format of the [visual language](adviser-portal-visual-language.md), in numeric cells.
- Two shared components: the key figure and the share bar.
- Recent activity leaves the Dashboard contract. It was never built.

**Out**

- The net worth card in two parts, funds under management and External assets, with their shares: UI5. The two figures of D24 keep their form until then.
- By customer with one value per customer, and Top holdings with a value and a share: UI5, which reads the fold of UI4 ([net-worth-breakdown-fold](../features/net-worth-breakdown-fold.md)). Their form does not change here.
- Any change to the chart itself, its range choice, its sentence or its figures table (D107). Only its place changes.
- More queues in the panel than the three counts of the nav (roadmap Q7, §6).
- A count for an Adviser.
- The Dashboard of the Customer Portal.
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

No call is added to the portal. The page reads:

| Call | For | New here |
| --- | --- | --- |
| `GET /net-worth` | The card, By currency, the figures of D24, the breakdowns | No. The page now reads `folded.currencies[]` line by line |
| `GET /net-worth/funds-under-management?from=` | The chart (D107) | No |
| `GET /currencies` | The decimal places of each currency | No |
| `GET /in-kind-transfers` with `status=Requested` and `pageSize=1` | The count of transfers that wait | The shell sends it (D88). The panel reads the same answer |
| `GET /custody-movements` with `status=Unmatched` and `pageSize=1` | The count of movements in suspense | The shell sends it (D90). The panel reads the same answer |
| `GET /adjustment-requests` with `status=Requested` and `pageSize=1` | The count of adjustments that wait | The shell sends it (D103). The panel reads the same answer |

The panel asks for each count with the arguments the shell uses, so the store answers both from one request. Opening the Dashboard inside the shell sends each of the three calls once.

Both net-worth reads always send `folded` (valuation-history R14), and the type of the portal requires it.

The three counts are read by one hook, `useNavCounts` in `src/layouts/navCounts.ts`, which the shell and the panel both call.

---

## Layout

The page, top to bottom:

| Row | Content | Rows |
| --- | --- | --- |
| Heading | "Dashboard" | WF1 |
| 1 | "Waiting for someone", the net worth card, the chart "Funds under management over time" | WF2–WF8 |
| 2 | "By currency" | WF9–WF13 |
| 3 and after | By customer and Top holdings, then By account type, by [adviser-portal-dashboard-net-worth-parts.md](adviser-portal-dashboard-net-worth-parts.md) "Layout" (UI5). The two figures of D24 are the two lines of the net worth card there | WF14, NP1 |

Row 1 at a wide window (from the `xl` breakpoint) is three columns: the card at the left, the chart in the middle and the widest, the panel at the right. For an Adviser, who has no panel, it is two columns. Below that width the parts stack, in the order of the document: the panel, the card, the chart. So what waits is the first thing on a narrow window and the first thing a screen reader reaches (roadmap U2).

Each part of row 1 is a `Card`. The tables under it are in cards, as today.

---

## The net worth card

- A key figure: the label "Total net worth", and the value `folded.total` in `folded.currency`, written by `formatMoney` with the decimal places of that currency ("8,645.60 NZD").
- Under it a line in `muted-foreground`: "In NZD at today's exchange rates · 4 currencies". The number counts the entries of the top-level `currencies`; "1 currency" for one.
- When the only currency is the reporting currency, no rate was used. The line reads "NZD only".
- When `folded.complete` is `false`, a second line in the `attention` text colour: "Not counted: GBP (no exchange rate), USD (exchange rate too old)", one part for each line whose `status` is not `Folded`, by currency code. The words are those D108 has today.
- With no Open account in scope, `currencies` is empty and `folded.total` is 0: the value is "0.00 NZD" and the line reads "No balances."
- The card shows the figures of now. It names no date: net worth now uses the latest price of each holding, of any age (net-worth R7).
- Under these, the parts bar and the two lines of funds under management and External assets are [adviser-portal-dashboard-net-worth-parts.md](adviser-portal-dashboard-net-worth-parts.md) "The net worth card in two parts" (NP2–NP6).

### The key figure

A shared component, `KeyFigure` in `components/portal.tsx`, with `KeyFigureNote` for each note, so that UI5 and UI7 draw their figures the same way:

| Part | Measure |
| --- | --- |
| Label | 12 px, weight 600, `muted-foreground` |
| Value | 24 px, weight 600, tabular figures, never wrapped |
| Note | 12 px, `muted-foreground`; a warning in the `attention` text colour |

The visual language had no size for a headline figure. This file sets one, and the visual language holds the row ("Type and measures").

---

## The chart

The chart "Funds under management over time" of D107 moves into row 1. Its title, its range choice of 30 days, 90 days and 1 year, its sentence, its points, its "Show figures" table and its call are unchanged. It is no longer under the two figures of D24.

The card shows the net worth of now at today's rates, and the chart shows funds under management up to the last final day at each day's rate. They are different figures, side by side. The sentence of the chart already says what it shows; no figure of the chart is repeated in the card.

---

## Waiting for someone

A panel of the counts of work that waits for a person of the firm. They are the seven counts of the nav (three until [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) DD24 added the first line, accepted 2026-12-14, landed 2026-12-14; four until the screening pages added the second, [adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md), accepted 2026-12-17; five until the review pages added the third, [adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md), accepted 2026-12-17; six until the pages of account monitoring added the fourth, [adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md), accepted 2026-12-18), in the order of the nav ([nav groups](adviser-portal-nav-groups.md), "Groups").

| Line | Words | Count | Link | Who |
| --- | --- | --- | --- | --- |
| Due diligence | waiting for a decision | Customers whose current submission is `Submitted`: the count of the nav item Customers (DD24) | `/customers?dueDiligence=Submitted` | TenantAdmin |
| Screening hits | to decide | Hits with status `Open` or `NotAMatchProposed`: the count of the nav item Screening hits | `/screening-hits` | A holder of the compliance permissions |
| Review reasons | open | Open review reasons the caller may read: the count of the nav item Review reasons | `/review-reasons` | TenantAdmin, Adviser |
| Alerts | open | Open alerts of account monitoring: the count of the nav item Alerts | `/monitoring-alerts` | A holder of the compliance permissions |
| Custody movements | in suspense | Movements with status `Unmatched` | `/custody-movements` | TenantAdmin |
| Transfers | waiting for approval | Transfers of securities with status `Requested` | `/transfers` | TenantAdmin |
| Unit prices held | to settle | Open funds whose unit price is held: the count of the nav item Funds ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) FU2; accepted and landed 2026-12-27) | `/managed-funds` | TenantAdmin |
| Pricing errors | open | The sum of `unit.openPricingErrors` over the funds of the call of the line above: the count of no nav item, and a line only while it is above 0 ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) PE27; accepted and landed 2026-12-29) | `/managed-funds` | TenantAdmin |
| Fund tax quarters | open | The sum of `openFundTaxQuarters` over the funds of the same call: the count of the nav item Fund tax, and a line only while it is above 0 ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) FT25; accepted and landed 2027-01-01) | `/fund-tax` | TenantAdmin |
| Limit breaches | to assess | The sum of `unassessedLimitBreaches` over the funds of the same call: the count of the nav item Fund limits, and a line only while it is above 0 ([adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) FL2; accepted and landed 2027-01-01) | `/fund-limits` | TenantAdmin |
| Adjustments | waiting for approval | Adjustment requests with status `Requested` | `/adjustments` | TenantAdmin |

Rules:

- The title is "Waiting for someone". Beside it is the sum of the counts, on the fill `count`, when it is above 0.
- Every line the user may see is listed, also one with a count of 0. A line is one link: its name, its words in `muted-foreground`, and its count at the right. A count above 0 is on the fill `count`; a count of 0 is plain text in `muted-foreground`. The name a screen reader hears is "Transfers, 2 waiting for approval"; before the call has answered it is "Transfers, waiting for approval", and when the call failed "Transfers, not loaded".
- When every count is 0, the panel says "Nothing is waiting." above the lines.
- **A line is shown to a user who sees its count in the nav.** All seven are a TenantAdmin's; Screening hits and Alerts are not shown to a TenantAdmin of a Tenant that reserves compliance, and the page sends their calls for no such user. No line, count or word of a suspicion record is on the Dashboard ([adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md); accepted 2026-12-18). An Adviser has one line, Review reasons, and the page sends that one count call for an Adviser ([adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md); accepted 2026-12-17). A ComplianceOfficer has no Dashboard. A user with no line sees no panel.
- Until a call has answered, its line shows no count and the title shows no sum. When a call fails, its line shows "Not loaded" in place of the count and the title shows no sum.
- A link opens the page with its own default filter. `/custody-movements` and `/adjustments` then list what the count counted. `/transfers` opens on "Open", which also lists the transfers that are approved and sent; the status column says which wait.
- "Someone" is the right word: a TenantAdmin cannot approve a transfer or an adjustment of their own, so a count may wait for a colleague.

---

## By currency

The table of totals per currency (D2), from the top-level `currencies` and from `folded`. Its section title is "By currency".

| Column | From | Cell |
| --- | --- | --- |
| Currency | `currency` | The code |
| Cash | `assets.cash` | Numeric, with the decimal places of the row's currency |
| Holdings | `assets.holdings` | The same |
| Liabilities | `liabilities.total` | The same. The column is shown only when a row has a value that is not 0 |
| Net | `net` | The same |
| In NZD | `value` of the line of `folded.currencies` with the row's currency | Numeric, with the decimal places of the reporting currency. The header names `folded.currency` |
| Share of net worth | `value` over `folded.total` | Numeric: the share bar, then the percentage |

Rules:

- **The Assets column is gone.** It was Cash plus Holdings. **The Liabilities column is shown only when a row has one**, which no account type has today (net-worth: liabilities are empty until Credit). Net stays, so the table is right when a liability arrives.
- An amount has no currency code in its cell: the first column names the currency of Cash, Holdings, Liabilities and Net, and the header names the currency of "In NZD".
- **Order.** The rows whose line is `Folded`, by `value`, the largest first, then by currency code. After them the rows whose line is not `Folded`, by currency code. The server sends the currencies by code; the page sorts them.
- **Share.** `value` over `folded.total`, as a percentage with one decimal, rounded half away from 0 ("69.4%", "16.0%"). A share above 0 that rounds to 0.0 is shown as "<0.1%". The shares of a table may add up to 99.9 or 100.1. No share is shown when `folded.total` is 0 or below.
- **A row that is not folded** has, across the last two columns, "Not converted (no exchange rate)" or "Not converted (exchange rate too old)", in the `attention` text colour. It has no value and no share (roadmap U8).
- **The total row** is the last row, the footer of the table. Its label is "Total at today's rates"; when `folded.complete` is `false` it is "Total at today's rates, not counting GBP, USD". It has `folded.total` under "In NZD" and nothing in the other columns: amounts of different currencies are not added, and the shares above are already shares of this total.
- **One currency, the reporting currency.** Nothing is folded, so the table has no "In NZD" column, no share and no total row, as the line of D108 was not shown before this cut. The card still shows the total.
- With no currency the section shows "No balances.", as today.

### The share bar

A shared component, `ShareBar` in `shared/components`, so that UI5 draws the share of a holding and of a custody mode the same way. The percentage beside it is written by `formatShare` in `shared/format/share.ts`.

- A track 64 px wide and 6 px high, on `muted`, with a fill in `primary` whose width is the share of the track.
- A share above 0 has a fill at least 2 px wide, so that 0.5% can be seen.
- It is hidden from a screen reader. The percentage beside it is the text, and the value in the reporting currency is beside that: a bar is never the only sign of size (roadmap §10.3).

### Worked example

The reporting currency is NZD. The figures are this file's own; none is taken from the mockups (roadmap K8).

`GET /net-worth` sends four currencies, with these lines in `folded`:

| Currency | Net | Status | Rate | Value |
| --- | --- | --- | --- | --- |
| GBP | 50.00 | `NoRate` | — | — |
| JPY | 120,000 | `Folded` | 0.0105 | 1,260.00 |
| NZD | 6,000.00 | `Folded` | — | 6,000.00 |
| USD | 800.00 | `Folded` | 1.732 | 1,385.60 |

`folded.total` is 8,645.60 and `folded.complete` is `false`.

The card shows "8,645.60 NZD", "In NZD at today's exchange rates · 4 currencies" and "Not counted: GBP (no exchange rate)".

The table shows:

| Currency | Net | In NZD | Share of net worth |
| --- | --- | --- | --- |
| NZD | 6,000.00 | 6,000.00 | 69.4% |
| USD | 800.00 | 1,385.60 | 16.0% |
| JPY | 120,000 | 1,260.00 | 14.6% |
| GBP | 50.00 | Not converted (no exchange rate) | |
| Total at today's rates, not counting GBP | | 8,645.60 | |

JPY has the longest number and is third. Sorted by the amount in its own currency, as a list of amounts in several currencies is today, it would be first.

---

## The other tables

Replaced by [adviser-portal-dashboard-net-worth-parts.md](adviser-portal-dashboard-net-worth-parts.md) (UI5, accepted 2026-12-03): the two figures of D24 are the two lines of the net worth card, and By customer, By account type and Top holdings show one value in the reporting currency (NP1–NP16). WF14 keeps its id and holds for the format of every amount; its place and its columns are those of that file. What this section said for UI3:

The two figures of D24 and the three breakdowns of D3 keep their form, their order and their empty states ("None."). Two things change, because a page that a spec changes follows every rule of the visual language from then on:

- Each amount is written with the decimal places of its currency, grouped ("5,000.00", not "5000"). A quantity is written as sent, grouped.
- A column of amounts or quantities is numeric: Assets in the two figures of D24; Quantity and Market value in Top holdings.
- The Net cell of By customer and of By account type is a list of amounts in several currencies, not one number. It stays a list, aligned left, and each amount is written by `formatMoney` ("6,000.00 NZD"), where before this cut the code came first ("NZD 6000"). UI5 replaces the list.

The place of the two figures of D24 is row 3: under By currency and above By customer. D24 says "below the per-currency totals and above By customer" today; the chart is no longer between them.

---

## Acceptance (WF)

| ID | Behaviour |
| --- | --- |
| WF1 | `/dashboard` shows the heading "Dashboard" and its parts in the order of "Layout": row 1, By currency, then the parts of NP1 ([adviser-portal-dashboard-net-worth-parts](adviser-portal-dashboard-net-worth-parts.md)). The page has no recent activity. |
| WF2 | The net worth card shows "Total net worth" and `folded.total` written by `formatMoney` in `folded.currency`, and the line "In <currency> at today's exchange rates · <n> currencies" ("1 currency" for one). When the only currency is the reporting currency the line is "<currency> only". |
| WF3 | When `folded.complete` is `false` the card adds "Not counted: <currency> (no exchange rate)" or "(exchange rate too old)" for each line that is not `Folded`, by currency code, in the `attention` text colour. When it is `true` the card has no such line. |
| WF4 | With no currency in the read the card shows 0 in the reporting currency and "No balances.", and By currency shows "No balances." |
| WF5 | The chart of D107 is in row 1, after the card in the document and before By currency. Its title, range choice, sentence, points, figures table and call are as before. |
| WF6 | A TenantAdmin sees the panel "Waiting for someone", first in row 1 in the document, with the lines Due diligence (DD24 of [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md); accepted 2026-12-14, landed 2026-12-14), Screening hits ([adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md); accepted 2026-12-17), Review reasons ([adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md); accepted 2026-12-17), Alerts ([adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md); accepted 2026-12-18), Custody movements, Transfers and Adjustments in that order. Each line is a link to its page with its words and its count; a count above 0 is on the fill `count`. The title has the sum of the seven counts on the fill `count` when it is above 0. With [advice-review.md](../features/advice-review.md) (R43; accepted and landed 2026-12-24) the panel has an eighth line, Advice reviews, fifth, after Alerts, and the title sums eight counts. With [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) (FU2; accepted and landed 2026-12-27) a TenantAdmin has a ninth line, Unit prices held, after Transfers, and nine counts. With [adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) (PE27; accepted and landed 2026-12-29) the line Pricing errors stands after Unit prices held, only while its count is above 0, and the sum of the title includes it. With [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) (FT25; accepted and landed 2027-01-01) the line Fund tax quarters stands after Pricing errors, only while its count is above 0, and the sum of the title includes it. With [adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) (FL2; accepted and landed 2027-01-01) the line Limit breaches stands after Fund tax quarters, only while its count is above 0, and the sum of the title includes it. |
| WF7 | The counts of the panel are those of the nav: with the shell and the Dashboard both drawn, each of the seven list calls is sent once. With every count 0 the panel says "Nothing is waiting.", lists the seven lines with 0, and the title has no sum. A line whose call failed shows "Not loaded", and the title has no sum. With [advice-review.md](../features/advice-review.md) (accepted and landed 2026-12-24) there are eight lines and eight list calls. With [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) (FU2; accepted and landed 2026-12-27) a TenantAdmin has a ninth line, Unit prices held, after Transfers, and nine counts. The count of the line Pricing errors ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) PE27; accepted and landed 2026-12-29) is not one of the nav, and is read from the call of Unit prices held. The count of the line Fund tax quarters ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) FT25; accepted and landed 2027-01-01) is the tenth of the nav, and is read from that same call. So is the count of the line Limit breaches ([adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) FL2; accepted and landed 2027-01-01), the eleventh of the nav. |
| WF8 | An Adviser sees the panel with one line, Review reasons, and the Dashboard sends that one list call for an Adviser and none of the other six ([adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md); accepted 2026-12-17). With [advice-review.md](../features/advice-review.md) (R43; accepted and landed 2026-12-24) an Adviser sees two lines, Review reasons and Advice reviews, and the Dashboard sends those two list calls for an Adviser. |
| WF9 | By currency has the columns Currency, Cash, Holdings, Net, "In <reporting currency>" and "Share of net worth". Every column but Currency is numeric, in its header and its cells. An amount is written with the decimal places of its currency: the row's currency for Cash, Holdings and Net, the reporting currency for the value. There is no Assets column. |
| WF10 | The rows whose line is `Folded` are in the order of their `value`, the largest first, then by currency code. Each has its `value` and its share, `value` over `folded.total`, as a percentage with one decimal; a share above 0 that rounds to 0.0 reads "<0.1%". With the worked example the rows are NZD, USD, JPY with 69.4%, 16.0% and 14.6%. |
| WF11 | A row whose line is not `Folded` comes after the folded rows, by currency code, and shows "Not converted (no exchange rate)" or "Not converted (exchange rate too old)" in the `attention` text colour, with no value and no share. |
| WF12 | The last row is "Total at today's rates" with `folded.total` under the value column and no other figure. When `folded.complete` is `false` its label is "Total at today's rates, not counting <currencies>", the currencies by code. |
| WF13 | When the only currency is the reporting currency, By currency has no value column, no share column and no total row. A Liabilities column, before Net, is shown only when a row has liabilities that are not 0. |
| WF14 | Replaced by NP1–NP15 of [adviser-portal-dashboard-net-worth-parts](adviser-portal-dashboard-net-worth-parts.md) for the place, the columns and the order of the two figures of D24 and the three breakdowns. What stays: every amount of those parts is written with the decimal places of its currency, and Quantity and Market value are numeric. |
| WF15 | The page reads `GET /net-worth`, the funds under management series, `GET /currencies` and, for a TenantAdmin, the seven counts, and for an Adviser the one count of Review reasons. It sends no other call, and it works out no value in the reporting currency itself: a value it shows is one the server sent, and a share is one sent value over another. With [advice-review.md](../features/advice-review.md) (accepted and landed 2026-12-24) the counts are eight for a TenantAdmin and two for an Adviser. With [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) (FU2; accepted and landed 2026-12-27) a TenantAdmin has a ninth line, Unit prices held, after Transfers, and nine counts. The line Pricing errors ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) PE27; accepted and landed 2026-12-29) adds no call. Nor does the line Fund tax quarters ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) FT25; accepted and landed 2027-01-01), nor the line Limit breaches ([adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) FL2; accepted and landed 2027-01-01). |

---

## Tests

The portal tests of `src/AdviserPortal` are the executable form of these rules. The blocks are in `src/features/dashboard/DashboardPage.test.tsx`, with the worked example as the fixture:

| Rows | Where |
| --- | --- |
| WF1, WF5, WF15 | "DashboardPage layout": the order of the parts in the document, the three parts of row 1 in one row, each a card, and the calls the page sent, for a TenantAdmin and for an Adviser |
| WF2–WF4 | "DashboardPage net worth card": the texts for a complete fold, an incomplete one, one currency and no currency, and the measures of the key figure |
| WF6–WF8 | "DashboardPage Waiting for someone", with the shell and the page drawn together: the lines, their links and counts, the sum, the texts for 0, for a failed call and for a call with no answer, and the number of each list call; for an Adviser, the one line Review reasons and its one call |
| WF9, WF13 | "DashboardPage By currency": the headers, the numeric cells, the format of each amount, and the Liabilities column with and without a liability |
| WF10 | "DashboardPage By currency order and share"; `src/shared/format/share.test.ts` for the rounding of a share; `src/shared/components/ShareBar.test.tsx` |
| WF11–WF13 | "DashboardPage By currency, not converted and total": the row that is not converted, the labels of the total row, and the table of one currency |
| WF14 | "DashboardPage": the formats and the numeric columns of the three breakdowns, with the tests of NP7–NP15 |
| D107 | "DashboardPage valuation history", unchanged |

Not asserted by a test: the width of a column of row 1, the breakpoint, the width of a share bar in pixels and a colour value. The test environment has no layout. The page was looked at in a browser at a wide, a middle and a narrow window, in both themes, as a TenantAdmin and as an Adviser, with every count 0 and with a failed count, before the cut landed (2026-12-03), with the calls answered from fixtures.

---

## Where this differs from the mockups

Found while writing, by reading the portal's code and the Feature Specs.

| Mockup | The portal | This file |
| --- | --- | --- |
| Beside the title, "Prices final to <date> · NZD at today's rates" | Net worth now uses the latest price of any age (net-worth R7). The chart says its own last day (D107) | No date beside the title. The card says "at today's exchange rates" |
| A line "<n> customers · <n> advisers · <n> currencies" | The read sends no count of customers or advisers, and an Adviser cannot read advisers | The currencies only (point 3) |
| The notes say the server sends the folded total only | It also sends the value of each currency | "In NZD" and the share need no server change |
| The card in two parts, with a bar of two shares | The two parts are not folded yet | UI5. The two figures of D24 stay as lists |
| By account type not drawn | A third breakdown | It stays (roadmap Q8) |
| No Assets and no Liabilities column | Both are columns today; liabilities are always 0 | Assets goes. Liabilities is shown when there is one (point 5) |
| The panel at the right of row 1 | — | At the right at a wide window, and first when the row stacks (point 1) |
| One currency never drawn | The line of D108 is hidden then | No value column and no total row then (point 6) |
| "NZD 55,795,158.76" | "55,795,158.76 NZD" everywhere | The portal's format (roadmap Q9) |
| Every amount with two decimals and grouped | The Dashboard prints each amount as sent: "5000" | Every amount of the page is formatted (point 9) |

---

## Points confirmed

Accepted 2026-12-03 as recommended. Each point states the choice, written into the sections above, and the alternative that was not taken.

1. **The panel is first in the document and at the right of row 1 at a wide window.** Recommended: roadmap U2 says work is shown before any figure, which holds on a narrow window and for a screen reader; the wide layout is as drawn. Alternative: the card first everywhere, as the reading order of the drawing.
2. **Every line of the panel is listed, also with 0.** Recommended: the user sees which queues the panel watches, and "0" is an answer. Alternative: only the lines above 0, and no panel when nothing waits, which looks the same as a panel that failed.
3. **The card counts currencies, not customers or advisers.** Recommended: the read sends neither count; the number of entries of `byCustomer` counts the customers with an Open account only, and it breaks when a limit on the breakdowns arrives (UI4). Alternative: a count from `byCustomer`.
4. **No date beside the title.** Recommended: "Prices final to" is true of the chart and not of the card, and the chart says it. Alternative: the line as drawn.
5. **Assets goes; Liabilities is shown only when there is one.** Recommended: Assets is Cash plus Holdings, and a column of 0 in every row is noise; the rule keeps the table right when Credit arrives. Alternative: all five columns of D2, and a table too wide for row 2 with the two new ones.
6. **With one currency, the reporting currency, there is no value column and no total row.** Recommended: it is the rule D108 has today; the columns would repeat Net and say 100.0%. Alternative: one layout always.
7. **The share has one decimal, and the shares need not add up to 100.** Recommended: as drawn (roadmap §10.3); a share is a reading aid, and the value beside it is exact. Alternative: a largest-remainder rule so that they add up, which makes one share differ from its own division.
8. **The total row has no share and no amount but the total.** Recommended: "100%" would be wrong when a currency is not counted, and amounts of different currencies are not added. Alternative: "100.0%" in the total row.
9. **Every amount of the Dashboard is formatted, also in the tables UI5 replaces.** Recommended: a page with "6,000.00" in one table and "5000" in the next looks broken, and the rule is the visual language's. Alternative: only the parts this cut draws anew.
10. **A warning about a currency that is not converted has the `attention` text colour.** Recommended: an incomplete total is the one thing on the card a reader must not miss, and the visual language gives a warning sentence this colour. Alternative: `muted-foreground`, as the line of D108 has today.
11. **Two shared components, the key figure and the share bar, and a size for a headline figure in the visual language.** Recommended: UI5 and UI7 draw the same things, and a size written in the page is what the visual language forbids. Alternative: classes in the Dashboard, moved to a component when the second use comes.
12. **The panel reads the store of the shell.** Recommended: one request per count, and the nav and the panel can never show two numbers. Alternative: calls of its own.
13. **The links of the panel open the lists with their default filter.** Recommended: no page contract changes. The transfers list also shows approved and sent transfers; a filter for those that wait alone is in "Still open". Alternative: add the filter to D88 in this cut.
14. **The acceptance ids are `WF`, in this file; the rows of the Dashboard contract point here.** Recommended: it is how the period close, ledger check and advisory fee pages are written, and the contract is long already. Alternative: new `D` rows in the contract.

---

## Still open

- More queues in the panel: orders that need attention, bank receipts in suspense, broken trades, withdrawals that wait for approval. One at a time, and a read of their own on the server when the calls become many (roadmap Q7, §6).
- A panel for an Adviser, who has no count today.
- A status filter for the transfers that wait for approval alone, so that the list a link opens is what the count counted (D88).
- The rate and its date beside a value in the reporting currency. The read sends them (`fx`); the table does not show them.
- When a count is read again while the Dashboard stays open. It is read as the nav reads it today.

---

## Changes to other docs

Made when this file was accepted (2026-12-03). Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | "Current slice": the recent activity widget goes. Routes, `/dashboard`: the widgets are those of this file. D2: the By currency table of WF9–WF13. D24: the place of WF14. D107: the chart is in row 1 (WF5). D108: the total is the card and the total row (WF2, WF3, WF12, WF13); the line under the table is gone. A section "Work first and comparable currencies" that points here. "Still open": "Exact widget layout and empty states" goes. History row |
| [adviser-portal-visual-language.md](adviser-portal-visual-language.md) | "Type and measures": the key figure (label 12 px, value 24 px, note 12 px) and the share bar. A History section with its first row |
| [README.md](README.md) | The row of this file: accepted. The row of the roadmap says so |
| [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) | UI3 and §8 step 3: accepted. §10.3: the rows of UI3 become a pointer to this file; the rows of UI5 stay |
| [docs/README.md](../README.md) | The roadmap row: UI3 accepted |
| [glossary.md](../glossary.md) | Share of net worth; Waiting for someone |

No Feature Spec changes: the page reads fields that [net-worth](../features/net-worth.md) and [valuation-history](../features/valuation-history.md) already state.
---
## History
What changed in this file after it landed. The text of each change is in git.
| Date | With | Change here |
| --- | --- | --- |
| 2026-12-14 | [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) | "Waiting for someone": a line Due diligence, first, and four counts. WF6, WF7, WF8, WF15. Accepted, not landed |
| 2026-12-14 | [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) | Landed: the line Due diligence of "Waiting for someone" and the four counts, WF6, WF7, WF8, WF15, as built. No rule changed |
| 2026-12-17 | [adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md) | "Waiting for someone": a line Screening hits, second, and five counts; a line is shown to a user who sees its count. WF6, WF7, WF8, WF15. Accepted, not landed |
| 2026-12-17 | [adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md) | The line Screening hits and the five counts landed as written. No rule changed |
| 2026-12-17 | [adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md) | "Waiting for someone": a line Review reasons, third, and six counts; an Adviser has the panel with that one line. WF6, WF7, WF8, WF15. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md) | The line Review reasons, the six counts and the panel of an Adviser landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md) | "Waiting for someone": a line Alerts, fourth, and seven counts; nothing of a suspicion record. WF6, WF7, WF8, WF15. Accepted, not landed |
| 2026-12-18 | [adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md) | The line Alerts and the seven counts landed as written. No rule changed |
| 2026-12-24 | [advice-review.md](../features/advice-review.md) | "Waiting for someone": a line Advice reviews, fifth, and eight counts; an Adviser has two lines. WF6, WF7, WF8, WF15. Accepted, not landed |
| 2026-12-24 | [advice-review.md](../features/advice-review.md) | The line Advice reviews, the eight counts and the second line of an Adviser landed as written. No rule changed |
| 2026-12-27 | [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) | "Waiting for someone": a line Unit prices held, after Transfers, and nine counts for a TenantAdmin. WF6, WF7, WF15. Accepted, landed 2026-12-27 |
| 2026-12-29 | [adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) | "Waiting for someone": a line Pricing errors, after Unit prices held, which is the count of no nav item and is read from the call of that line. WF6, WF7, WF15. Accepted, landed 2026-12-29 |
| 2027-01-01 | [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) | "Waiting for someone": a line Fund tax quarters, after Pricing errors, read from the call of Unit prices held. WF6, WF7, WF15. Accepted, landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) | "Waiting for someone": a line Limit breaches, after Fund tax quarters, read from the call of Unit prices held. WF6, WF7, WF15. Accepted, landed 2027-01-01 |
