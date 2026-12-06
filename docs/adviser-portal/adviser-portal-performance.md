---
title: Adviser Portal — Performance pages
status: accepted
phase: 3
language: en
created: 2026-12-06
updated: 2026-12-06
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal.md
  - adviser-portal-dashboard.md
  - adviser-portal-chart-look.md
  - adviser-portal-page-structure.md
  - adviser-portal-visual-language.md
  - adviser-portal-closed-day-valuations.md
  - adviser-portal-valuation-of-a-day.md
  - adviser-portal-reports.md
  - ../customer-portal/customer-portal-performance.md
  - ../roadmaps/performance-roadmap.md
  - ../features/account-performance.md
  - ../features/customer-performance.md
  - ../features/performance-report.md
  - ../features/valuation-history.md
  - ../features/valuation-run.md
  - ../features/accounts.md
  - ../features/bff-adviser-portal.md
  - ../glossary.md
---

# Adviser Portal — Performance pages

Portal cut for the returns on the pages of an account and of a Customer. It is the Adviser Portal part of step 4 of [performance-roadmap.md](../roadmaps/performance-roadmap.md) §9, roadmap item **PF4**. It consumes [features/account-performance.md](../features/account-performance.md) (PF1) and [features/customer-performance.md](../features/customer-performance.md) (PF2), with the two fields [features/performance-report.md](../features/performance-report.md) (PF3) added to both reads, the return of each month and the contributed value of each day. All three are accepted and landed. Backend contracts live in those Feature Specs. This file owns the page scope, the field bindings and the acceptance rows `RT` in the Adviser Portal. The Customer Portal part is [customer-portal-performance.md](../customer-portal/customer-portal-performance.md).

Since PF1 a return of an account can be read, and since PF3 a Customer can be given a PDF of one. No page shows a return. The chart of an account shows the change of its value as an amount, and that amount holds every deposit and withdrawal of the 90 days ([chart look](adviser-portal-chart-look.md), point 4). A deposit is the largest step of many account charts, and nothing on the chart says what it is. The page of a Customer shows no value over time at all: the series of one Customer is on no staff page ([valuation-history](../features/valuation-history.md), "Still open").

This cut needs **no server change**: no route, field, permission, problem code or BFF prefix. Both reads return the days and the flows of the period (account-performance R26, customer-performance R21). So it is a portal spec and not a Feature Spec (roadmap PF4, "Why last").

**Status is `accepted`** (2026-12-06). It is the build contract of this cut, and landed on 2026-12-06 ("Tests", "Landed"). The eighteen points of "Points confirmed" were accepted as recommended, and the changes of "Changes to other docs" are made. No mockup was drawn for it: the marks and the measures it adds to a chart were looked at in a browser before the cut landed ("Tests", "Found while building").

Backend prerequisites (landed):

- `GET /accounts/{id}/performance?from=&to=`, policy `accounts.read` with the Account's scope (account-performance R1, R24–R26): the four returns, the amounts, `months`, `flows` and `days` of a period of a Custodial account. Both dates are optional. An External account answers `NotCustodial`, an account with no stored valuation `NotValued`.
- `GET /users/customers/{id}/performance?from=&to=`, policy `accounts.read` with the Customer's scope (customer-performance R1, R19–R21): the same for the Custodial accounts of a Customer together, in the Tenant's reporting currency, with `accounts`, the performance of each account in its own currency.
- `contributed` on each day and `months` on both reads (performance-report R1–R4).
- `valuedThrough` on the account item (valuation-run R20).
- `GET /accounts?customerId=&page=&pageSize=`, at most 100 to a page; with no `status` it lists the accounts of every status ([accounts-list-filters](../features/accounts-list-filters.md) R6).
- The BFF prefixes `/accounts`, `/users` and `/currencies` ([bff-adviser-portal.md](../features/bff-adviser-portal.md) §8.3).

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- On the tab Overview of a Custodial account (`/accounts/:id`): the section **Value and return** in place of the chart section of D109. It has a choice of the period, the value chart with the contributed value as a reference line and a mark on each day with a deposit, a withdrawal or a transfer, a second view of the same plot with the return to date, and beside the chart a card with the four returns and the amounts they come from. TenantAdmin and Adviser.
- On the page of a Customer: a tab **Performance** (`/customers/:id/performance`) with the same section for the Custodial accounts of the Customer together, in the reporting currency, then the return of each month and the return of each account. TenantAdmin and Adviser.
- What the chart component gains for it: a reference line, flow marks, a chart of a return, and a header with a key figure and no change line. The token `--chart-ref` is added to `index.css` with the values the chart look chose for it.
- One sentence under the chart of an External account, which says why it has no return.

**Out**

- Any server change.
- A return of an External account. Its chart stays as [adviser-portal-closed-day-valuations](adviser-portal-closed-day-valuations.md) set it (roadmap Q1).
- A return on the Dashboard or on the accounts list. The return of an Adviser's book or of the firm is not planned (roadmap §7), and a column of the accounts list would be one read for each row.
- A period chosen by two dates. The Performance Report takes any two days (D116); a page offers four periods.
- The return of each month as bars, and the lists of every flow, of the fees, the income and the tax, and of every exchange rate used. The report prints them (performance-report R23–R25, R34).
- A benchmark, the return of one holding, a risk figure (roadmap §7).
- A return up to today. A return ends at the last day the subject is valued for (account-performance R3).
- The period in the address. A reload opens the page on the period it opens on (point 17).
- A print style for the portal.
- The Customer Portal: [customer-portal-performance.md](../customer-portal/customer-portal-performance.md).

---

## Routes

One route is added, in **bold**.

| Path | Who | Notes |
| --- | --- | --- |
| `/accounts/:id` | as today | The tab Overview: the section "Value and return" for a Custodial account |
| **`/customers/:id/performance`** | as `/customers/:id` | The tab Performance of the customer page |

The customer page has the tabs **Accounts**, **Performance**, **Tax details**, **Bank accounts** and **Reports**, in this order (page structure PS16, point 13). The nav item Customers is current on the new tab (PS34).

---

## Session

Unchanged. BFF cookie. Missing / dead session → authorize flow. Wrong role → `/forbidden`.

---

## Calls

| Call | When | Notes |
| --- | --- | --- |
| `GET /accounts/{id}/performance?from=` | The tab Overview of a Custodial account whose `valuedThrough` is set | It replaces the call `GET /accounts/{id}/valuations?from=&to=&pageSize=100` of D109 for a Custodial account (point 2). `from` is that of "The period", and is left out for "Since the first day". No `to` is sent |
| `GET /users/customers/{id}/performance?from=` | The tab Performance of a Customer | The same parameters |
| `GET /accounts?customerId=<id>&page=&pageSize=100` | The tab Performance of a Customer | Every page, with no `status`: the names of the accounts of `accounts`, and the External accounts of the Customer |
| `GET /currencies` | As today | The decimal places of the currency of the figures |

An External account sends the valuations call of D109 as today, and no performance call. A Custodial account whose `valuedThrough` is `null` sends neither.

No BFF prefix is added: `/accounts`, `/users` and `/currencies` are proxied already.

---

## The period

A period is chosen by four buttons at the right of the section title, each with `aria-pressed`, in the form of the range choice of D107. `D` is the `valuedThrough` of the subject.

| Choice | `from` sent | With `D` = 2026-12-03 |
| --- | --- | --- |
| "90 days" | `D` less 89 days | `2026-09-05` |
| "This year" | 1 January of the year of `D` | `2026-01-01` |
| "1 year" | The day after `D` less 12 months, as "Last 12 months" of D116 | `2025-12-04` |
| "Since the first day" | None | — |

- **No `to` is sent.** Every period ends on the last day the subject is valued for, which the answer names in `to`.
- **`D` of an account** is the `valuedThrough` of the account item. The section opens on **"90 days"**, the window of the chart of today.
- **`D` of a Customer** is the `valuedThrough` of the answer the tab has. No other read gives it. So the tab opens on **"Since the first day"**, whose read sends no date and which every Customer that is valued can answer (point 4). The three other buttons are disabled until that answer has come.
- **The answer names the period it used**: `from`, `to` and `dayCount`. `from` can be later than the day sent: a `from` before the first day is read as the first day, and a period that starts with nothing invested starts at its first day with money in (account-performance R3). The section shows the days of the answer and never the day it sent.
- The choice is page state. It is not in the address, and it is not kept between two visits.
- While the read of a newly chosen period has not answered, the section shows "Loading…" in place of its two cards, as D107 does.
- A 400 is shown under the buttons with the server's message. Only one can happen: a period of more than 3,660 days, for a subject older than ten years on "Since the first day".

---

## The section "Value and return"

One section, drawn by one component for an account and for a Customer. Top to bottom:

| Part | Content | Rows |
| --- | --- | --- |
| Title | "Value and return", with the period buttons at its right | RT1, RT2 |
| Sentence | On the Customer tab only ("The tab Performance") | RT14 |
| Chart card | The header, the view switch, the plot, the footer and the figures table | RT3–RT9 |
| Return card | The period, the four returns, the amounts and the notes | RT10–RT13 |

From the `lg` breakpoint the two cards are side by side, the chart card two thirds of the width and the Return card one third. Below it they stack, the chart card first.

What the section shows by the state of the subject:

| Subject | The section shows |
| --- | --- |
| A Custodial account whose `valuedThrough` is `null` | The title with no buttons, and "Not valued yet. The first value appears two days after the account was opened.", as D109. No read is sent |
| A Customer whose answer has `status` `NoCustodialAccount` | The title with no buttons, and "This customer has no Custodial account. A return is worked out for Custodial accounts only." |
| A Customer whose answer has `status` `NotValued` | The title with no buttons, and "Not valued yet. The first value appears two days after an account was opened." |
| An answer with `status` `Ok` | The two cards. A return that has no figure says why in the Return card ("No return") |
| The read failed | "The value and the return could not be read." |

---

## The chart card

The chart is drawn by `ValueChart` in the [chart look](adviser-portal-chart-look.md). Every rule of that file holds: the measures of the plot, the ticks, the line, the marker of an incomplete day and of the last day, the dashed stretches, reading a day through a slider, the tooltip's place, the legend and "Show figures". This section says what the chart of a performance read adds and where it differs.

### The header

- **A key figure and no change line** (point 8). The Return card beside the chart says what the change is made of: the money in, the money out and the gain.
- The header follows the view. On the view Value it is the key figure "Value on <date>" with the `value` of the last day of `days`, written by `formatMoney`. When that day is not `complete`, a note under it in `muted-foreground`: "The value of <date> is incomplete."
- On the view Return it is the key figure "Return since <from>, after advisory fees" with the net time-weighted return of the period ("Figures").
- **The view switch** is at the right of the header: two segments, "Value" and "Return", by `SegmentedField`. "Value" is selected when the section opens and after each change of the period. The switch is shown only when the time-weighted return has a figure (`timeWeighted.status` `Ok`); without one the card has the view Value alone.

### The view Value

| Item | Binding |
| --- | --- |
| Series | `value` of each item of `days`, oldest first, in the currency of the answer. A day with `complete` `false` is an incomplete day of the chart look: a hollow marker, the line dashed to it and from it, and it is not counted for the value axis |
| The reason of an incomplete day, account | "Some holdings were not valued on this day.", as D109 |
| The reason of an incomplete day, Customer | "Incomplete:" with the parts that apply, in the words of D107: "<n> accounts not fully valued" (`incompleteAccounts`), "<n> accounts not valued yet" (`missingAccounts`), "<currency> not converted (no exchange rate)" or "(exchange rate too old)" for each line of `currencies` whose `status` is `NoRate` or `StaleRate` |
| Reference line | `contributed` of each day, drawn as steps in `chart-ref`, with the name "Start value plus net money in" (glossary "Contributed value"; the name of the report, performance-report R32). It is drawn only when every day has a `contributed`. It counts for the lowest and the highest value of the axis with the complete days (chart look, "Charts in a report PDF") |
| Flow marks | "Flow marks" below |
| Value axis | Of money, fitted to the data, not from 0 (chart look "The value axis") |

A period of one day draws the marker of that day and no line, and no reference line.

### Flow marks

A **flow mark** says that money or securities came in or went out on a day by a decision from outside: a deposit, a withdrawal, a transfer, a migrated balance, an in-kind transfer or an adjustment.

- **Which days.** A day has a flow mark when `flows` has an item of that `date` whose `effect` is `Flow`. An item with the effect `WithholdingTax`, `AdvisoryFee` or `Internal` gives no mark (point 7): tax withheld from income and a fee collected are not what the owner of the account did, and money moved between two accounts of the Customer is no flow to the Customer. Their amounts are still in the tooltip and in the figures table of the day.
- **Which way.** An item is money in when its `amount` is above 0 and money out when it is below 0. An item with no `amount` (a flow that could not be valued) takes the sign of its `quantity`. On the Customer chart the sign is that of `amount` too, the amount in the Account's currency: it is there when the `value` is not.
- **The mark.** A triangle 8 px wide and 6 px high in `chart-ref`, with no outline: its point up for money in and down for money out. A day with both has the two side by side, 1 px apart, the one for money in first.
- **Where.** In a **flow row** under the plot, between the axis line and the labels of the time axis: 10 px high, starting 4 px under the axis line, under the tick marks. The mark is centred on its day, by the date, and in the height of the row. The time axis of a chart with a flow row is 34 px high and not 24 px. A chart whose period has no flow mark has no flow row. So a flow mark never covers the line, a marker or a label.
- A mark is not a target and has no focus. It is read through its day ("Reading a day").
- Marks on days next to each other may touch, on a chart of a year or more. They are left as they are, as the two markers of a short run of incomplete days are (chart look, "The mockups").

### The view Return

The return of the period as it grew, day by day. The roadmap asked whether this is a chart of its own or a second axis. It is a second view of the same plot (point 5).

| Item | Binding |
| --- | --- |
| Series | For each day of `days` that has an `index`: the **return to date**, `(index − 1) × 100`, rounded to 4 decimals, half away from 0. It is the one number the page works out (point 16), by the rule of the report (performance-report R14). The line is in `chart-1` |
| A day with no `index` | It has no point and no marker, and it is not a day of the slider. A stretch of the line that joins two days with such a day between them is dashed (performance-report R33): the return across them is that of a bridged sub-period |
| Value axis | Of a return: it includes 0, and its labels are percentages with a sign (chart look "The value axis") |
| Last day | The filled marker of the chart look, on the last day that has an index |
| Reference line, flow marks | None |

### Reading a day

As the chart look, "Reading a day", with these lines in the tooltip.

On the view Value, in this order:

1. The value of the day, written by `formatMoney`, 14 px and weight 600.
2. The date as ISO.
3. A short line in `chart-ref`, "Start value plus net money in" and the `contributed` of the day, when the reference line is drawn.
4. "Money in" and the `moneyIn` of the day, when it is not 0.
5. "Money out" and the `moneyOut` of the day, when it is not 0.
6. "Advisory fee" and the `advisoryFee` of the day, when it is not 0.
7. On an incomplete day, the hollow marker and the reason.

There is no line with the change since the first day: the chart has no change line (point 8). When `moneyIn` or `moneyOut` of a day is `null`, because a flow of the day could not be valued, its line reads "Money in or out: not available".

The `aria-valuetext` of the slider on the view Value is "<date>: <value>", then ". Money in <amount>", ". Money out <amount>" and ". Advisory fee <amount>" for each that is not 0, then ". <reason>" on an incomplete day.

On the view Return:

1. The return to date after advisory fees, with a sign and two decimals ("+3.96%"), 14 px and weight 600.
2. The date as ISO.
3. "Before advisory fees" and the return to date from `grossIndex` ("+4.02%").

The `aria-valuetext` is "<date>: <return> after advisory fees, <return> before advisory fees". The name of the slider is the title of the section with the view: "Value and return, value" or "Value and return, return".

### The footer and the figures table

- **Legend**, on the view Value: a short line in `chart-1` with "Value" and a short line in `chart-ref` with "Start value plus net money in", when the reference line is drawn; the two triangles with "Money in" and "Money out", each only when the chart has a mark of it; and the dashed line with the hollow marker and "Incomplete day" when a day is incomplete. On the view Return: a short dashed line and "Across days that could not be used", only when a stretch is dashed.
- **"Show figures"** shows one table for both views, oldest day first:

| Column | Source |
| --- | --- |
| Date | `date`. On the chart of an account it is a link to `/accounts/:id/valuation?date=<date>` (VD14). On the chart of a Customer it is text |
| Value | `value` |
| Start value plus net money in | `contributed` |
| Money in | `moneyIn`; empty when 0 |
| Money out | `moneyOut`; empty when 0 |
| Advisory fee | `advisoryFee`; empty when 0 |
| Return to date | The return to date after advisory fees, with a sign and two decimals; "—" on a day with no `index` |
| Note | The reason of an incomplete day. "Across <n> days" on a day with the `status` `Bridged`, `n` the days since the day before it that has an index. "Nothing invested" on a day with the `status` `NoCapital` |

Every column but Date and Note is `numeric`. The amounts have the decimal places of the currency and no code: the header of the card names the currency. A figure that is `null` is "Not available".

---

## The Return card

A card titled "Return", beside the chart card.

### Figures

- **A return** is written with a sign and two decimals, rounded half away from 0, then "%": "+4.39%", "-0.41%". A return that rounds to 0 is "0.00%". The API gives four decimals and the report prints four (performance-report R17); a page shows two (point 10).
- **An amount of money** is written by `formatMoney` with the decimal places of the currency.
- A figure the read gives as `null` is "Not available", never 0 and never an empty cell.
- The card names the two returns and the two columns by the words of the report (point 9): "Time-weighted return" and "Money-weighted return", "After advisory fees" and "Before advisory fees".

### Content

Top to bottom:

1. **The period**: "<from> to <to>, <dayCount> days", with the three fields of the answer.
2. **The returns**, a table of two rows and two columns:

   | | After advisory fees | Before advisory fees |
   | --- | --- | --- |
   | Time-weighted return | `timeWeighted.net.returnPercent` | `timeWeighted.gross.returnPercent` |
   | Money-weighted return | `moneyWeighted.net.returnPercent` | `moneyWeighted.gross.returnPercent` |

   When `dayCount` is above 365, a second row under each, "a year", with `annualisedPercent` (account-performance R22).
3. **Approximate.** When `timeWeighted.approximate` is `true`, under the table: "Approximate: <bridgedDays> days could not be used as a value. The time-weighted return across them is worked out in one step." ("1 day" for one).
4. **No return.** The sentence of each status that left a figure out, once for each status ("No return").
5. **The amounts**, a list of a label and an amount:

   | Label | Source |
   | --- | --- |
   | "Value at the start (<opening day>)", the day before `from`. "Value at the start" alone when `from` is `firstDay`: there is no day before it | `startValue` |
   | "Money in" | `amounts.moneyIn` |
   | "Money out" | `amounts.moneyOut` |
   | "Gain" | `amounts.gain` |
   | "Value at the end (<to>)" | `endValue` |
   | "Advisory fees" | `amounts.advisoryFees` |
   | "Gain before advisory fees" | `amounts.gainBeforeAdvisoryFees` |

   The first five are one group: the value at the start, plus the money in, less the money out, plus the gain, is the value at the end. The last two are a second group under a rule.
6. When `timeWeighted.unlinkedGain` is not 0: "<amount> was earned on days on which nothing was invested. It is in the gain and in no time-weighted return." (performance-report R19).
7. **Notes**, in the muted small text: "After the costs of buying and selling, and before the Customer's own tax. Income counts when it is paid and an advisory fee when it is collected." On the card of an account, before it: "In <currency>, the currency of the account."

The page adds nothing up. Every figure of the card is a field of the read.

### No return

A return that has no figure shows "Not available" in its cell, and the card says why under the table. The statuses and their order are those of the read (account-performance R18, R21; customer-performance R15). The sentences are those of the report (performance-report §4.8), without its section numbers:

| Status | Sentence |
| --- | --- |
| `OpeningIncomplete` | "No return is given: the value of <opening day>, the day before the period, is incomplete." |
| `ClosingIncomplete` | "No return is given: the value of <to>, the last day of the period, is incomplete." |
| `FlowNotValued` | "No return is given: a payment in or out could not be valued. The figures of the chart show its day as not available." |
| `NoCapital` | "No return is given: nothing was invested in this period." |
| `NoSolution` | "No money-weighted return is given: no rate fits the payments of this period." |

The chart is still drawn: a period with no return lists its days with their values (account-performance, "Found while building"). The view Value shows them, with no reference line when a day has no `contributed`, and the view switch is not shown. Another period may have a return: its opening day and its last day are other days.

This is the answer to roadmap Q11 on a page (point 12). An account that holds an instrument with no price has no return in any period ([known issue](../known-issues/eodhd-nz-jp-coverage.md)): its chart is a dashed line, as today, and its card says `OpeningIncomplete` or `ClosingIncomplete`.

---

## The account page

On the tab Overview (PS11), where the chart "Value over the last 90 days" is today, between the cash figures and "In progress".

| Account | The tab shows |
| --- | --- |
| Custodial, `valuedThrough` set | The section "Value and return", opened on "90 days" |
| Custodial, `valuedThrough` `null` | The title and "Not valued yet. …" |
| External, `valuedThrough` set | The chart section of SD1–SD3 as it is, with its title, its sentence, its key figure and its change line. Under its sentence, one more: "No return is shown: a return is worked out for Custodial accounts only." |
| External, `valuedThrough` `null` | No section, as today |

A Closed account has the section: its periods end on the day its closure completed, which is its `valuedThrough` (valuation-run R3).

---

## The tab Performance

`/customers/:id/performance`, the second tab of the customer page. Top to bottom:

1. **The section "Value and return"** for the Customer, from `GET /users/customers/{id}/performance`, opened on "Since the first day".
   - Under the title: "In <currency>, at each day's exchange rate. Custodial accounts only.", with the `currency` of the answer. When the accounts read lists an External account of the Customer, a second sentence: "Not counted: <name>, <name> (External).", with the names in the order of the list.
   - The Return card has no line about the currency of an account.
2. **"Each month"**, a table from `months`, in the order sent:

   | Column | Source |
   | --- | --- |
   | Month | "June 2026", from `month` |
   | Value at the end | `endValue` |
   | Money in | `moneyIn` |
   | Money out | `moneyOut` |
   | Advisory fees | `advisoryFees` |
   | After advisory fees | `net.returnPercent` |
   | Before advisory fees | `gross.returnPercent` |
   | To date, after advisory fees | `net.toDatePercent` |
   | Note | "Up to <through>." when `through` is before `to`; "Approximate." when `approximate`; "No day of this month could be used." when `through` is `null` |

   Under it: "A return of a month is time-weighted. The returns of the months, linked, give the return of the period." The words are those of the report (performance-report R21).
3. **"Each account"**, a table from `accounts`, in the order sent:

   | Column | Source |
   | --- | --- |
   | Account | The name of the account of `accountId`, from the accounts read, as a link to `/accounts/:id` |
   | Currency | `currency` |
   | Period | "<from> to <to>" |
   | Value at the end | `endValue`, with the decimal places of the account's currency and no code |
   | Time-weighted, after and before advisory fees | Two columns: `timeWeighted.net.returnPercent`, `timeWeighted.gross.returnPercent` |
   | Money-weighted, after and before advisory fees | Two columns: `moneyWeighted.net.returnPercent`, `moneyWeighted.gross.returnPercent` |

   A return with no figure reads "Not available (<label>)", with the label of its status as the report has it: "No value at the start", "No value at the end", "A payment has no value", "Nothing invested", "No rate fits". Under the table: "Each account is in its own currency and over its own days. Money moved between the Customer's accounts is money out of one and money in to the other. The figures of the accounts do not add up to the total."

The two tables follow the period of the section. While the accounts read has not answered, the Account column shows the currency of the entry in place of the name, and the sentence "Not counted: …" is not shown.

---

## Chart look

What this cut adds to the chart component. [adviser-portal-chart-look.md](adviser-portal-chart-look.md) has each addition in the part named, since this file was accepted ("Changes to other docs"). The bindings, which day has a mark and what a line of the tooltip reads, stay here.

| Part of the chart look | Addition |
| --- | --- |
| "The header" | A fourth header, **key figure only**: the chart of a performance read, whose change is explained by the card beside it |
| "Marks" | The **flow mark**, and the flow row under the plot |
| "The parts of a chart" | The time axis is 34 px high on a chart with a flow row |
| "Reading a day" | The lines of a chart with a reference line and flows; no change line in the tooltip of a chart whose header has none; the slider of a chart of a return has only the days that have a value |
| "The footer" | The legend entries of a flow mark |
| "Colours" | `--chart-ref` is added to `index.css`, in `:root` and in `.dark`, with the values that file chose (`#7B8594`, `#7C879A`), and is named in `@theme`. It is the colour of the reference line and of a flow mark |
| "The two charts of the portal" | The chart of a Custodial account is the chart of this file. A third chart: that of a Customer |
| "Still open" | "The deposits, withdrawals and transfers of the period on the account chart" is closed |

`--chart-3` is not added: no chart of this cut draws a second series. The Dashboard chart (D107) and the chart of an External account do not change.

---

## Worked examples

### An account

The account of account-performance §1.1: a Custodial account in NZD, created on 1 April 2026, valued through 5 May 2026. On "90 days" the page sends `from=2026-02-05`. The answer is the period from 3 April, the first day with money in, to 5 May: the same answer as "Since the first day".

| Part | Shows |
| --- | --- |
| Key figure, view Value | "Value on 2026-05-05", "120,369.80 NZD" |
| Value axis | 100K, 110K, 120K, 130K. The lowest value of a complete day is 100,000.00 and the highest 128,042.00; the reference line runs from 100,000.00 to 125,500.00 |
| Line | Dashed from 17 April to 21 April. Hollow markers on 18 April and on 20 April, the first and the last of the run of three; the one of 20 April, 92,250.00, is on the axis line |
| Reference line | 100,000.00 from 3 April; 105,000.00 on 8 April; 100,000.00 on 9 April; 125,500.00 on 10 April; 115,500.00 on 20 April; 115,368.00 from 23 April |
| Flow marks | Up on 3, 8 and 10 April; down on 9 April, the Reversal of a deposit, and on 20 April. None on 23 April (tax withheld) and none on 2 May (the advisory fee) |
| Pointer on 20 April | "92,250.00 NZD", "2026-04-20", "Start value plus net money in 115,500.00 NZD", "Money out 10,000.00 NZD", the hollow marker and "Some holdings were not valued on this day." |
| Pointer on 23 April | "117,890.00 NZD", "2026-04-23", "Start value plus net money in 115,368.00 NZD", "Money out 132.00 NZD" |
| Key figure, view Return | "Return since 2026-04-03, after advisory fees", "+4.39%" |
| Value axis, view Return | 0%, +2%, +4%, +6%: the returns to date run from 0.00% to +4.42% on 4 May |
| Pointer on 2 May, view Return | "+3.96%", "2026-05-02", "Before advisory fees +4.02%" |
| Return card, the period | "2026-04-03 to 2026-05-05, 33 days" |
| Return card, the returns | Time-weighted +4.39% and +4.45%; money-weighted +4.32% and +4.38%. No row "a year" |
| Return card, approximate | "Approximate: 3 days could not be used as a value. The time-weighted return across them is worked out in one step." |
| Return card, the amounts | Value at the start (2026-04-02) 0.00 NZD; Money in 130,500.00 NZD; Money out 15,132.00 NZD; Gain 5,001.80 NZD; Value at the end (2026-05-05) 120,369.80 NZD. Advisory fees 66.20 NZD; Gain before advisory fees 5,068.00 NZD |

The same account read with `from=2026-04-21`, which no button sends, shows what a period with no return looks like: the four cells read "Not available", the card says "No return is given: the value of 2026-04-20, the day before the period, is incomplete.", "Value at the start (2026-04-20)" is "Not available", and the chart has the view Value with no reference line and no view switch.

### A Customer

The Customer of customer-performance §1.1: a Tenant with the reporting currency NZD, the accounts N1 in NZD and U1 in USD, valued through 5 July 2026. The tab opens on "Since the first day".

| Part | Shows |
| --- | --- |
| Sentence | "In NZD, at each day's exchange rate. Custodial accounts only." |
| Key figure | "Value on 2026-07-05", "59,961.58 NZD" |
| Flow marks | Up on 15 June and 22 June; down on 29 June. None on 18 June: the conversion between the two accounts is an internal movement. None on 2 July |
| Pointer on 29 June | "38,470.00 NZD", "2026-06-29", "Start value plus net money in 58,460.00 NZD", "Money out 5,000.00 NZD", the hollow marker and "Incomplete: USD not converted (exchange rate too old)" |
| Return card | "2026-06-15 to 2026-07-05, 21 days". Time-weighted +2.47% and +2.51%; money-weighted +2.47% and +2.51%. "Approximate: 2 days could not be used as a value. …" Value at the start 0.00 NZD; Money in 63,460.00 NZD; Money out 5,000.00 NZD; Gain 1,501.58 NZD; Value at the end (2026-07-05) 59,961.58 NZD. Advisory fees 25.11 NZD; Gain before advisory fees 1,526.69 NZD |
| Each month | June 2026: value at the end "Not available", 63,460.00, 5,000.00, 0.00, +1.05%, +1.05%, +1.05%, "Up to 2026-06-28. Approximate." July 2026: 59,961.58, 0.00, 0.00, 25.11, +1.41%, +1.45%, +2.47%, "Approximate." |
| Each account | N1, NZD, "2026-06-15 to 2026-07-05", 38,852.25, +2.05%, +2.10%, +1.90%, +1.94%. U1, USD, "2026-06-18 to 2026-07-05", 12,145.76, +2.39%, +2.43%, +2.50%, +2.54% |

---

## Acceptance (RT)

| ID | Behaviour |
| --- | --- |
| RT1 | The tab Overview of a Custodial account whose `valuedThrough` is set shows the section "Value and return" where the chart of D109 was, with the buttons "90 days", "This year", "1 year" and "Since the first day", each with `aria-pressed`, and "90 days" pressed. It reads `GET /accounts/{id}/performance?from=<valuedThrough less 89 days>` and sends no valuations call. With `valuedThrough` `2026-12-03` the four buttons send `from=2026-09-05`, `from=2026-01-01`, `from=2025-12-04`, and no `from`. No call has a `to`. To a TenantAdmin and an Adviser. |
| RT2 | A Custodial account whose `valuedThrough` is `null` shows the title, no button and "Not valued yet. The first value appears two days after the account was opened.", and sends no performance call. While a newly chosen period loads the section shows "Loading…". A failed read shows its sentence. A 400 shows the server's message under the buttons. |
| RT3 | The chart card has the key figure "Value on <date>" with the value of the last day of `days` and no change line. An incomplete last day has the note under it. The tooltip has no change line. |
| RT4 | The view Value draws `value` of each day in the chart look, an incomplete day by `complete`, with the reason of its subject. The reference line is `contributed` of each day, as steps in `chart-ref`, named "Start value plus net money in", drawn only when every day has one, and it counts for the value axis: the account example has the ticks 100K, 110K, 120K and 130K. |
| RT5 | A day has a flow mark when `flows` has an item of its date with the effect `Flow`: a triangle in `chart-ref` in the flow row under the axis line, up for an amount above 0 and down for one below 0, both for a day with both, by the sign of `quantity` when the item has no amount. An item with the effect `WithholdingTax`, `AdvisoryFee` or `Internal` gives no mark. A chart with no mark has no flow row. No mark is focusable. The marks of the two worked examples are as written. |
| RT6 | The view switch "Value" and "Return" is shown only when the time-weighted return has a figure. "Value" is selected on open and after a change of the period. |
| RT7 | The view Return draws the return to date of each day that has an `index`, `(index − 1) × 100`, on a value axis that includes 0 with labels in percent. A stretch across a day with no index is dashed, and such a day has no marker and is not a day of the slider. Its key figure is "Return since <from>, after advisory fees" with the net time-weighted return. The account example has the ticks 0%, +2%, +4% and +6%. |
| RT8 | Reading a day on the view Value shows the value, the date, the reference line's name and value, and "Money in", "Money out" and "Advisory fee" each only when it is not 0; on an incomplete day the reason. On the view Return it shows the return to date after advisory fees, the date and "Before advisory fees" with the return from `grossIndex`. The `aria-valuetext` of each view is as "Reading a day" has it. |
| RT9 | The legend names the value, the reference line, each kind of flow mark the chart has and an incomplete day, and on the view Return a dashed stretch. "Show figures" shows the table of "The footer and the figures table": on the chart of an account each date links to "Value on a day" (VD14), on the chart of a Customer it is text. |
| RT10 | The Return card shows the period as "<from> to <to>, <dayCount> days" with the fields of the answer, and the four returns under "After advisory fees" and "Before advisory fees", each with a sign and two decimals. With `dayCount` above 365 each row has the row "a year" with `annualisedPercent`; with 365 or fewer it has none. |
| RT11 | The card lists Value at the start with the opening day, or with no day when `from` is `firstDay`, Money in, Money out, Gain and Value at the end with `to`; then Advisory fees and Gain before advisory fees. A `null` reads "Not available". The sentence of `unlinkedGain` is shown when it is not 0. The notes are as written; the line about the currency is on the card of an account only. |
| RT12 | With `approximate` `true` the card has the sentence with `bridgedDays`. A return with no figure reads "Not available", and the card has the sentence of its status, once for each status. The chart then has the view Value only, and no reference line when a day has no `contributed`. |
| RT13 | The page works out no figure but the return to date of a day. It adds no amounts up and compares no values. |
| RT14 | The customer page has the tabs Accounts, Performance, Tax details, Bank accounts and Reports. `/customers/:id/performance` shows the section for the Customer, opened on "Since the first day" from a read with no parameter; the three other buttons are disabled until it has answered, and then send `from` worked out from the `valuedThrough` of the answer. Under the title is the sentence that names the currency, and "Not counted: …" when the Customer has an External account. A Customer with no Custodial account, and one not valued yet, shows the sentence of its status and no button. |
| RT15 | On the chart of a Customer the reason of an incomplete day is "Incomplete:" with the parts of D107 that apply, from the fields of the day. |
| RT16 | "Each month" has one row for each item of `months` with the columns and the notes of "The tab Performance", and the sentence under it. |
| RT17 | "Each account" has one row for each item of `accounts`, in the order sent, with the name of the account as a link, its currency, its period, its value at the end and its four returns; a return with no figure reads "Not available (<label>)". The sentence under it is as written. The names come from `GET /accounts?customerId=`, read page by page with no `status`. |
| RT18 | An External account whose `valuedThrough` is set shows its chart as SD1–SD3, with the sentence "No return is shown: a return is worked out for Custodial accounts only." under the sentence of SD1, and sends no performance call. With `valuedThrough` `null` it shows no section. |
| RT19 | `index.css` gives `--chart-ref` the values of the chart look in `:root` and in `.dark` and names it in `@theme`. No file of "No colour in feature code" names a colour for a chart. `--chart-3` to `--chart-5` are unchanged. |
| RT20 | Every call goes through the BFF `/api` prefix. The Dashboard chart (D107) and its calls are unchanged. No route but `/customers/:id/performance` is added. |

---

## Tests

The portal tests of `src/AdviserPortal` are the executable form of these rows:

| Rows | Where |
| --- | --- |
| RT1 (the dates) | `src/features/performance/periods.test.ts`, with `D` = `2026-12-03` and `D` = `2024-02-29` |
| RT3, RT4, RT5, RT7–RT9 | `src/shared/components/ValueChart.test.tsx`: the key figure only, the reference line as steps and its part in the axis, the flow row and its marks, a chart of a return with a dashed stretch across the days with no index, the tooltip lines and the legend. `src/shared/format/percent.test.ts`: a return with two decimals and the return to date of an index |
| RT1–RT13, RT18 | "AccountDetailPage value and return" in `src/features/accounts/AccountDetailPage.test.tsx`, with account-performance §1.1 and §8.1 as the fixture (`src/test/performance.ts`, every one of the 33 days): the worked example, the period with `OpeningIncomplete`, the sentence of each status, an account not valued yet, an External account. `AccountPageTabs.test.tsx` reads the section on the tab Overview (PS5, PS11) |
| RT14–RT17, RT20 | "the tab Performance" in `src/features/customers/CustomerDetailPage.test.tsx`, with customer-performance §1.1 and §8.1 as the fixture (every one of the 21 days), and the route cases in `src/app/router.test.tsx` |
| RT19 | `src/theme.test.ts` and `src/noColour.test.ts` |

The time zone of the tests is `Pacific/Auckland`. Every date of this cut is a UTC date and is shown as it is.

Do not re-prove here what the server decides: a return, a factor or an index, which leg is a flow, the value of a flow, the period an answer uses, the fold, or tenant isolation.

Not asserted by a test: the place of a mark as it is seen, and a colour as it is seen. The section was looked at in a browser before the cut landed, at a wide, a middle and a narrow window, in both themes, with the calls answered from fixtures: the two worked examples; each of the four periods of an account with a year of days and a deposit in most months; a period with no flow; a period with no return; a day with money in and money out; a flow mark on the first and on the last day of the chart; and the view Return with a return below 0. The flow marks are looked at beside the tick marks and the labels of the time axis.

### Landed

Landed on 2026-12-06 in six cuts, each a failing-tests commit and then its code, as this file suggested: the token `--chart-ref` (RT19); the reference line, the key figure only and the tooltip lines (RT3, RT4, RT8); the flow row and the flow marks (RT5, RT9); the chart of a return (RT7, RT9); the period helper, the Return card and the section on the account page, with the view switch (RT1, RT2, RT6, RT10–RT13, RT18); the tab Performance (RT14–RT17, RT20). The view switch landed with the section and not with the chart of a return: it is a part of the section, and the chart takes only the kind of its values. One fault found in a browser was fixed after a failing test ("Found while building").

Where the code is: the reads in `src/features/performance/performanceApi.ts`, the four periods in `periods.ts`, the section, the chart card, the figures table and the Return card in `ValueAndReturn.tsx`, the account's section in `AccountPerformanceSection.tsx`, all under `src/features/performance/`; the tab in `src/features/customers/CustomerPerformanceTab.tsx`; the reference line, the flow marks and the chart of a return in `src/shared/chart/plot.ts` and `src/shared/components/ValueChart.tsx`; a return on a page in `src/shared/format/percent.ts`.

The section was looked at in a browser at 1,440, 900 and 390 px in both themes, with the calls answered from fixtures and not by the backend: the two worked examples, with the pointer on 20 April and on 29 June and the view Return on 2 May; the four periods of a made-up account with a year of days, a deposit in most months, a withdrawal every quarter and a day with both; the view Return of its last 90 days, below 0; a period with no return; and the flow marks on the first and on the last day, beside the tick marks and the labels of the time axis.

---

## Messages

| Situation | Message |
| --- | --- |
| A Custodial account not valued yet | Not valued yet. The first value appears two days after the account was opened. |
| A Customer with no Custodial account | This customer has no Custodial account. A return is worked out for Custodial accounts only. |
| A Customer not valued yet | Not valued yet. The first value appears two days after an account was opened. |
| The read failed | The value and the return could not be read. |
| An incomplete last day, under the key figure | The value of 2026-12-03 is incomplete. |
| A flow of the day could not be valued, in the tooltip | Money in or out: not available |
| Approximate | Approximate: 3 days could not be used as a value. The time-weighted return across them is worked out in one step. |
| `OpeningIncomplete` | No return is given: the value of 2026-04-20, the day before the period, is incomplete. |
| `ClosingIncomplete` | No return is given: the value of 2026-04-19, the last day of the period, is incomplete. |
| `FlowNotValued` | No return is given: a payment in or out could not be valued. The figures of the chart show its day as not available. |
| `NoCapital` | No return is given: nothing was invested in this period. |
| `NoSolution` | No money-weighted return is given: no rate fits the payments of this period. |
| A gain on days with nothing invested | 12.40 NZD was earned on days on which nothing was invested. It is in the gain and in no time-weighted return. |
| Notes of the Return card | After the costs of buying and selling, and before the Customer's own tax. Income counts when it is paid and an advisory fee when it is collected. |
| The same, on an account | In NZD, the currency of the account. |
| Under the title, the Customer tab | In NZD, at each day's exchange rate. Custodial accounts only. |
| The same, with an External account | Not counted: Old broker (External). |
| Under "Each month" | A return of a month is time-weighted. The returns of the months, linked, give the return of the period. |
| Under "Each account" | Each account is in its own currency and over its own days. Money moved between the Customer's accounts is money out of one and money in to the other. The figures of the accounts do not add up to the total. |
| Under the chart of an External account | No return is shown: a return is worked out for Custodial accounts only. |

---

## Points confirmed

Accepted 2026-12-06 as recommended. Each point states the choice, written into the sections above, and the alternative that was not taken.

1. **Two portal specs, one in each portal's folder; the ids here are `RT`.** Recommended: it is what roadmap PF4 asks for, and how the advisory fee pages were written. The Customer Portal file owns its `C` rows. Alternative: one file that carries the Customer Portal rows until it is accepted, as the steps of the ledger replay roadmap did.
2. **One read draws the section: the performance read takes the place of the valuations read of D109 for a Custodial account.** Recommended: `days` has the stored total and `complete` of every day (account-performance R26), so the line, the reference line, the flows and the returns are of one answer and cannot disagree, and a period of any length is one call. The valuations read is paged at 100 days. An External account keeps the valuations read: it has no performance. Alternative: keep the valuations read for the line and add the performance read for the rest, as the chart look expected ("a second read"). The line then still draws when the performance read fails, and a period above 100 days needs several pages.
3. **Four periods as buttons, counted back from the last valued day, with no `to`.** Recommended: a return of the last 90 days alone says little, and a row "a year" would never show. The four are the periods a person asks an adviser about. Counted from the subject's own `valuedThrough`, no choice can be refused for an account that was closed or whose run is late. Alternatives: the 90 days of the chart of today and nothing else, which is the smallest reading of the roadmap; or the period form of D116, with its six choices and two date inputs, which is a form and belongs to a report that is asked for.
4. **An account opens on "90 days"; a Customer opens on "Since the first day".** Recommended: the account page then opens with the chart it has today, and its read stays small. For a Customer no read gives the last valued day before the first performance read, and "Since the first day" sends no date, so every Customer that is valued answers it. It is also the first thing asked about a Customer. Alternatives: "1 year" for a Customer, counted from the last final day as D116 does, which a Customer whose accounts were all closed long ago answers with a 400; or "Since the first day" for an account too, which reads every leg of the account each time the Overview tab opens.
5. **The return to date is a second view of the same plot.** Recommended: a second axis puts a percentage and an amount of money on one plot, where the crossing of two lines means nothing and the chart look has one value axis. A view switch costs no height on a tab that is already full, and the chart of a return is the second chart of the report (performance-report R33), so a page and a PDF show the same two pictures. Alternatives: a second chart under the first; a second axis.
6. **The view Value draws the contributed value as a reference line.** Recommended: it is the first chart of the report (performance-report R32), with the name the report gives it. The space between the two lines is the gain, which is what a reader of a value chart wants and cannot see. It adds `--chart-ref`, whose values the chart look already chose. Alternative: flow marks only, with the line of the value alone.
7. **A flow mark for a deposit, a withdrawal, a transfer, a migrated balance, an in-kind transfer and an adjustment; none for tax withheld and none for an advisory fee.** Recommended: the item the chart look left open names "the deposits, withdrawals and transfers", which are the steps a reader wonders about. Tax is withheld from every payment of interest, so a mark for it would be on the chart every month and say nothing. The amounts are still in the tooltip, in the table and in the reference line. The marks are in a row of their own under the plot, so that they cover nothing. Alternatives: a mark for every external flow, tax included; a mark on the line at the value of the day, which lies on the markers of the chart look and on the reference line.
8. **The chart of a performance read has no change line.** Recommended: the change of the value is the money in, less the money out, plus the gain, and the Return card lists the three with the two values. A change line would be a fourth figure, a day apart from them: the chart starts on the first day of the period and the opening value is that of the day before. The chart of an External account and the Dashboard chart keep their change line. Alternative: the change line as the chart look has it, beside the card.
9. **The words of the report: "After advisory fees" and "Before advisory fees", "Time-weighted return" and "Money-weighted return".** Recommended: an Adviser hands the PDF to the Customer, and the page and the PDF then name a figure alike. "Net" and "gross" also mean the amount of a dividend before and after tax on this platform. Alternative: "Net of fees" and "Gross of fees", the words of the trade.
10. **A return has two decimals on a page.** Recommended: four decimals of a percent are for checking a figure by hand, which the report and the API serve. Two are what a person reads, and what the end label of a chart in the report has. Alternative: four, as the report.
11. **The return a chart and a key figure show is the time-weighted return after advisory fees.** Recommended: as the three charts of the report (performance-report R32–R34). It is what the Customer kept, by the measure that does not depend on when they paid in. Alternative: before advisory fees, the figure an Adviser's work is judged by.
12. **A period with no return still shows its chart and its amounts, and says why** (roadmap Q11, "Also decide"). Recommended: the value of each day and the flows are there, and only the figure is not. The sentence names the day, and another period may have a return. Alternative: the sentence alone, with no chart.
13. **The return of a Customer is a tab of the customer page, the second.** Recommended: it is a job a reader does apart from the list of accounts (page structure PS8), and the page then has five tabs of at most six. It follows Accounts because it is about them. Alternatives: a section on the tab Accounts, which then reads the performance each time the page of a Customer opens; a tab after Reports.
14. **The return of each month and of each account are on the tab of a Customer only.** Recommended: the Overview tab of an account is an overview, with the cash figures and what is in progress. The tab of a Customer is the place to study a return, and it is the page form of the report, which has both tables. Alternative: "Each month" on the account page too.
15. **An External account says in one sentence why it has no return, and only where it has a chart.** Recommended: a Customer with accounts of both kinds otherwise shows a return on one and nothing on the other with no reason given. An External account with no stored day has no section, and stays so (stored days, point 2). Alternative: no sentence.
16. **The page works out one number: the return to date of a day, from its index.** Recommended: it is the one number the report's generator forms (performance-report R14), by the same rule. Every other figure is a field of the read (roadmap M9). Alternative: none, and no chart of a return on a page.
17. **The period is not in the address.** Recommended: as the range choice of D107. A link to an account opens the page as every link does. Alternative: `?period=` in the address, so that a reload and a link keep it.
18. **No glossary term but "Flow mark".** Recommended: "Contributed value", "Return of a month" and the names of the returns are terms already. "Return to date" is the report's phrase for a figure of a day and is added with its rule. Alternative: none.

### Found while writing

- **The answer's period is often not the period asked for.** For an account younger than the period, every button gives the same answer. The card names the days of the answer, so nothing on the page is wrong, and two buttons can show the same figures.
- **"1 year" is 365 days, or 366 across a 29 February.** A row "a year" is shown only above 365 days (account-performance R22), so "1 year" shows it only in a leap span. It is the rule of the read, and the page does not hide it.
- **The chart no longer shows the empty days before an account was funded.** The period starts at the first day with money in. The chart of today draws those days at 0.
- **The line of a Custodial account now needs the performance read.** When it fails the section shows one sentence and no chart (point 2).
- **A day can have a flow mark and no amount in the tooltip that explains the step of the line**: an in-kind transfer whose value was read from the price of the day is in `moneyIn` at that value, and the tooltip does not say that it was shares. The activity of the account does.
- **The Customer's return and an account's return are in different currencies and are both right** (customer-performance, "Found while writing"). A Customer with one USD account at an NZD firm has a return on the tab Performance that mostly follows the exchange rate. The sentence under the title and the Currency column of "Each account" are what the page says about it.
- **The tab Performance of a Customer reads the legs of each account twice** (customer-performance, "Found while building"), on "Since the first day" for their whole history. Nothing was timed on the rich seed. If it is slow, the tab can open on "1 year" once a read gives the last valued day of a Customer.
- **A subject older than 3,660 days cannot be read "Since the first day"** (account-performance R3). The 400 is shown. No account of the platform is that old.
- **The unpaid advisory fee makes the two columns equal** (account-performance, "Found while writing"). The card says that a fee counts when it is collected.
- **The answer of a Customer carries the fold of every day** (`currencies`). The page reads the statuses of an incomplete day from it and shows no rate. The report lists the rates.
- **Nothing on the page says that a return is no promise.** The report says so to the Customer (performance-report R20, statement 2), and the Customer Portal says so on its pages. An Adviser's page does not.

### Found while building

Built and looked at in a browser on 2026-12-06, before the cut landed.

1. **The column "Before advisory fees" of the Return card was cut off** at 1,440 px, where the card is a third of the section, and at 390 px. The headers and the names of the rows of the returns table now wrap (a test of RT10 holds it).
2. **The view switch has a label for a screen reader only.** `SegmentedField` shows its label above the segments; the switch is named "View" and the label is hidden (`hideLabel`), as the two segments say what they choose.
3. **The figures table scrolls sideways in the chart card** at 1,440 px and below: eight columns do not fit two thirds of the section. It is left so, as the other wide tables of the portal are.
4. **A day of `days` with no `value`** (a day with no stored valuation) has no point on the chart. It keeps its row in the figures table, with "Not available".
5. **The Customer's incomplete day** is written by the function of D107 (`incompleteReason`), which now takes any day with the fields of the fold. The words did not change.
6. **The names of the accounts are read in pages of 100**, the first page first and then the others at once. While a page is missing, Each account shows the currency of each entry, and "Not counted" is not shown.
7. **The message of a 400** is the first message under `errors` of the answer (`From` or `To`), shown under the period buttons; the cards are not shown.
8. **The tests of the tabs of an account** (PS5, PS11) now find the section by its title and its read by `/performance`.

---

## Still open

- A period chosen by two dates on a page, and the period in the address.
- A link from the tab Performance to the Performance Report of the same period. The tab does not read which reports the firm is granted.
- The return of each month as bars (the third chart of the report).
- The sums of the fees, the income and the tax of the period on a page (performance-report R24).
- A list of the flows of the period on a page. The activity of the account has them among every other Transaction.
- A return on the accounts list and on the Dashboard.
- The chart of an External account with its closed days as a return (roadmap §7).
- A read that gives the last valued day of a Customer without its performance.

---

## Changes to other docs

Made when this file was accepted (2026-12-06). Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | Routes: `/customers/:id/performance`, and the section on the tab Overview. D5: five tabs. D109: a Custodial account shows the section "Value and return" of this file (RT1–RT13); an External account as before, with the sentence of RT18. "Valuation history": the calls. A section "Performance pages" that points here. "Still open": the chart on the customer page goes. History row |
| [adviser-portal-chart-look.md](adviser-portal-chart-look.md) | The additions of "Chart look" above: the header with a key figure only, the flow mark and the flow row, the lines of the tooltip, the legend, `--chart-ref` in `index.css`, the charts of the portal. "Out": a return on a page of the portal is this file. "Still open": the flows on the account chart are closed. History row |
| [adviser-portal-page-structure.md](adviser-portal-page-structure.md) | Routes and PS16: the tab Performance, second of five. PS11: the section "Value and return" in place of the chart. History row |
| [adviser-portal-closed-day-valuations.md](adviser-portal-closed-day-valuations.md) | "The chart of an External account": the sentence of RT18; the chart of a Custodial account is this file |
| [adviser-portal-valuation-of-a-day.md](adviser-portal-valuation-of-a-day.md) | VD14: the dates of the figures table of the section link to the day |
| [adviser-portal-visual-language.md](adviser-portal-visual-language.md) | "Tokens": `--chart-ref` is in `index.css`. "Still open": `--chart-3` alone waits for a chart. History row |
| [README.md](README.md) | The row of this file: accepted |
| [adviser-portal-closed-day-valuations.md](adviser-portal-closed-day-valuations.md), [adviser-portal-valuation-of-a-day.md](adviser-portal-valuation-of-a-day.md) | As above, each with a History row |
| [features/account-performance.md](../features/account-performance.md), [features/customer-performance.md](../features/customer-performance.md) | §9 and "Still open": the pages are this file and the Customer Portal file |
| [features/performance-report.md](../features/performance-report.md) | §9 and "Still open": the pages, and the words for net and gross there, are this file and the Customer Portal file |
| [features/valuation-history.md](../features/valuation-history.md) | §9: D109 as changed. "Still open", both places: the chart of one Customer on the Adviser Portal customer page is the tab Performance |
| [features/bff-adviser-portal.md](../features/bff-adviser-portal.md) | §8.3: no prefix added; the rows of `/accounts` and `/users` name the two reads |
| [performance-roadmap.md](../roadmaps/performance-roadmap.md) | PF4 and §9 step 4: accepted, for this portal |
| [glossary.md](../glossary.md) | "Flow mark" and "Return to date": accepted. "Chart look": a flow mark and a chart of a return. "Performance (of an Account)", "Performance (of a Customer)": the pages |
| [docs/README.md](../README.md), [future-plans.md](../future-plans.md), [features/README.md](../features/README.md) | The roadmap row and step 5: this file accepted |
