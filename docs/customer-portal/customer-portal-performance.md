---
title: Customer Portal — Performance pages
status: accepted
phase: 3
language: en
created: 2026-12-06
updated: 2026-12-06
related:
  - README.md
  - customer-portal.md
  - customer-portal-look.md
  - ../adviser-portal/frontend-conventions.md
  - ../adviser-portal/adviser-portal-performance.md
  - ../adviser-portal/adviser-portal-chart-look.md
  - ../adviser-portal/adviser-portal-closed-day-valuations.md
  - ../roadmaps/performance-roadmap.md
  - ../features/account-performance.md
  - ../features/customer-performance.md
  - ../features/performance-report.md
  - ../features/valuation-history.md
  - ../features/bff-customer-portal.md
  - ../glossary.md
---

# Customer Portal — Performance pages

Portal cut for the returns a Customer sees. It is the Customer Portal part of step 4 of [performance-roadmap.md](../roadmaps/performance-roadmap.md) §9, roadmap item **PF4**. It consumes [features/account-performance.md](../features/account-performance.md) (PF1) and [features/customer-performance.md](../features/customer-performance.md) (PF2), both accepted and landed. Backend contracts live in those Feature Specs. This file owns the rows the cut adds to the page contract [customer-portal.md](customer-portal.md): the field bindings, the Customer's words and the acceptance. The Adviser Portal part is [adviser-portal-performance.md](../adviser-portal/adviser-portal-performance.md).

A Customer can ask for a PDF of their returns since the Performance Report (C88). No page shows a return. The Dashboard has a chart of what the platform holds for them, and the page of an account a chart of its value. Each rises with every deposit, and neither says how the investments did.

This cut needs **no server change**: no route, field, permission or BFF prefix. Both reads are under `/accounts` and `/users`, which the BFF already proxies ([bff-customer-portal.md](../features/bff-customer-portal.md) R20), and a Customer may read their own account and themselves (account-performance R1, customer-performance R1). It stays read only.

**Status is `accepted`** (2026-12-06). It is the build contract of this cut, and landed on 2026-12-06 ("Tests", "Landed"). The twelve points of "Points confirmed" were accepted as recommended, and the changes of "Changes to other docs" are made.

Backend prerequisites (landed):

- `GET /accounts/{id}/performance?from=&to=` (account-performance R24–R26): the four returns, the amounts, `flows` and `days` of a period of an own Custodial account, or 404. Whoever may read the Account sees every field, the Customer included (roadmap Q14).
- `GET /users/customers/{id}/performance?from=&to=` (customer-performance R19–R21), with `id` the Customer themselves: the same for their Custodial accounts together, in the reporting currency of the firm.
- `valuedThrough` on the account item (valuation-run R20).

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- On the page of an account held on the platform: the section **Value and return** in place of the chart section of C47. It has a choice of the period, the chart of the account's value, and under it a card "Your return" with the four returns and the amounts they come from.
- On the Dashboard: the card "Held on platform over time" of C45 with the same choice of the period, and in it, under the chart, "Your return" for the accounts held on the platform together.
- The money in and the money out of a day, in the text of the day and in the figures table of both charts.
- One sentence under the chart of an account held elsewhere, which says why it has no return.

**Out**

- Any server change, and any write.
- A new mark on a chart: the contributed value as a line, a mark on the day of a deposit, and a chart of the return. The chart of this portal keeps its form (point 2); the Adviser Portal draws all three.
- A return of an account held elsewhere (roadmap Q1).
- The return of each month, the return of each account on the Dashboard, the list of every payment, the fees, the income and the tax, and the exchange rates. The Performance Report prints them (C88).
- A period chosen by two dates. The Performance Report takes any two days.
- A link from a page to the Performance Report. The Dashboard does not read which reports the firm is granted.
- A return up to today.

---

## Routes

None is added. The cut changes `/dashboard` and `/accounts/:id`.

---

## Session

Unchanged from [customer-portal.md](customer-portal.md).

---

## API calls

All under the existing `/accounts` and `/users` prefixes. Policy and self-scope are enforced by the backend.

| Call | When | Notes |
| --- | --- | --- |
| `GET /accounts/{id}/performance?from=` | Account page of an account held on the platform whose `valuedThrough` is set | Own account or 404. It takes the place of `GET /accounts/{id}/valuations?from=&to=` on that page (point 3). `from` is that of "The period", left out for "Since the first day". No `to` is sent |
| `GET /users/customers/{id}/performance?from=` | Dashboard | `id` from `/users/me`. Self only. It takes the place of `GET /net-worth/funds-under-management`, which the portal no longer calls |
| `GET /accounts/{id}/valuations?from=&to=&pageSize=100` | Account page of an account held elsewhere whose `valuedThrough` is set | As today (C59) |

---

## The period

Four buttons, each with `aria-pressed`, where the Dashboard chart has "90 days" and "1 year" today: at the right of the title. `D` is the last day the subject is valued for.

| Choice | `from` sent | With `D` = 2026-12-03 |
| --- | --- | --- |
| "90 days" | `D` less 89 days | `2026-09-05` |
| "This year" | 1 January of the year of `D` | `2026-01-01` |
| "1 year" | The day after `D` less 12 months | `2025-12-04` |
| "Since the first day" | None | — |

- No `to` is sent: every period ends on the last valued day, which the answer names in `to`.
- **On the page of an account** `D` is the `valuedThrough` of the account item, and the section opens on **"90 days"**, the window of the chart of today.
- **On the Dashboard** `D` is the `valuedThrough` of the answer the page has. So the card opens on **"Since the first day"**, whose read sends no date (point 4). The three other buttons are disabled until that answer has come.
- The answer names the period it used, in `from`, `to` and `dayCount`. `from` can be later than the day sent: an account younger than the period starts on its first day with money in (account-performance R3). The page shows the days of the answer.
- The choice is page state: it is not in the address and is not kept between two visits.
- While the read of a newly chosen period has not answered, "Loading…" is shown in place of the chart and of "Your return".

The rules are those of the Adviser Portal ([adviser-portal-performance](../adviser-portal/adviser-portal-performance.md), "The period"), written out here because this portal has its own code.

---

## Dates, amounts and words

- A date is a UTC date and is shown as it is, `2026-05-05`.
- **A return** is written with a sign and two decimals, rounded half away from 0, then "%": "+4.39%", "-0.41%"; a return that rounds to 0 is "0.00%". The report prints four decimals.
- An amount of money is written by `formatMoney` with the minor unit of its currency (C86). In the figures table an amount has no code.
- A figure the read gives as `null` is "Not available", never 0.
- **The words are those of the Performance Report**, so that a page and the PDF name a figure alike (point 5): "Time-weighted return" and "Money-weighted return", "After advisory fees" and "Before advisory fees", "Money in", "Money out" and "Gain". Each of the two returns has one sentence that says what it is. The page does not say net, gross, flow, sub-period or index.
- The examples are the account of account-performance §1.1 and the Customer of customer-performance §1.1.

---

## Field bindings

### The chart

The chart keeps the form [customer-portal-look](customer-portal-look.md) gave it ("The chart keeps its form"). It is drawn from the `days` of the performance read: `value` of each day, oldest first, with the hollow marker on a day whose `complete` is `false` and the words "Some holdings could not be valued on this day.", as C45 and C47 have them.

| Item | Change |
| --- | --- |
| The plot | None. No reference line, no mark on the day of a payment, and no chart of the return (point 2) |
| The text of a day, on hover and on focus | "<date>: <value>", then ". Money in <amount>" when `moneyIn` of the day is not 0 and ". Money out <amount>" when `moneyOut` is not 0, then the words of an incomplete day. A day whose `moneyIn` or `moneyOut` is `null` reads ". Money in or out: not available" |
| "Show figures" | The columns Date, Total, Money in, Money out and Note. Money in and Money out are `numeric`, and empty when 0. On the chart of an account each date links to that day (C53), as today |

### "Your return"

A block titled "Your return". On the page of an account it is a card under the chart. On the Dashboard it is in the card of the chart, under "Show figures". Top to bottom:

1. **A key figure**: the label "Return after advisory fees", the value `timeWeighted.net.returnPercent`, and under it the period, "<from> to <to>, <dayCount> days", with the three fields of the answer.
2. **The returns**, a table:

   | | After advisory fees | Before advisory fees |
   | --- | --- | --- |
   | "Time-weighted return". Under it: "The return of the investments, whatever was paid in or taken out." | `timeWeighted.net.returnPercent` | `timeWeighted.gross.returnPercent` |
   | "Money-weighted return". Under it: "The return your own money earned. It counts when each amount was paid in or taken out." | `moneyWeighted.net.returnPercent` | `moneyWeighted.gross.returnPercent` |

   When `dayCount` is above 365, a second row under each, "a year", with `annualisedPercent`.
3. **Approximate.** When `timeWeighted.approximate` is `true`: "Approximate: <bridgedDays> days could not be fully valued. The time-weighted return across them is worked out in one step." ("1 day" for one).
4. **No return.** The sentence of each status that left a figure out ("No return").
5. **The amounts**, a list:

   | Label | Source |
   | --- | --- |
   | "Value at the start (<opening day>)", the day before `from`. "Value at the start" alone when `from` is `firstDay` | `startValue` |
   | "Money in" | `amounts.moneyIn` |
   | "Money out" | `amounts.moneyOut` |
   | "Gain" | `amounts.gain` |
   | "Value at the end (<to>)" | `endValue` |
   | "Advisory fees" | `amounts.advisoryFees`, under a rule |
6. **Notes**, in the muted small text:
   - "Both returns are after the costs of buying and selling, and before your own tax. Income counts when it is paid and an advisory fee when it is collected."
   - "Past returns are no guarantee of future returns."
   - On the page of an account: "In <currency>, the currency of this account."
   - On the Dashboard, when the net worth read has a "Held elsewhere" part (C77): "Your return counts the accounts held on the platform only."

The page adds nothing up. Every figure is a field of the read.

### No return

A return that has no figure shows "Not available" in its cell, and the key figure shows "Not available". The block says why, once for each status:

| Status | Sentence |
| --- | --- |
| `OpeningIncomplete` | "No return can be shown for this period: the value of <opening day>, the day before it starts, is not complete." |
| `ClosingIncomplete` | "No return can be shown for this period: the value of <to>, its last day, is not complete." |
| `FlowNotValued` | "No return can be shown for this period: a payment in or out could not be valued." |
| `NoCapital` | "No return can be shown for this period: nothing was invested in it." |
| `NoSolution` | "No money-weighted return can be shown for this period." |

Under the first three: "Another period may have one. If it does not, contact your adviser." The chart is still drawn, with the days of the answer.

### The page of an account

| Account | The page shows |
| --- | --- |
| Held on the platform, `valuedThrough` set | The section "Value and return", where the chart of C47 is: the title with the four buttons, "90 days" pressed; the chart; "Your return" |
| Held on the platform, `valuedThrough` `null` | The title and "Not valued yet. The first value appears two days after the account was opened.", as C47. No read is sent |
| Held elsewhere, `valuedThrough` set | The chart of C59 as it is, from the valuations read. After its sentence, one more: "No return is shown for an account held elsewhere." |
| Held elsewhere, `valuedThrough` `null` | No chart and no sentence, as today |

A Closed account held on the platform has the section: its periods end on the day it was closed.

### The Dashboard

Row 2 of the page ([customer-portal-look](customer-portal-look.md), "The Dashboard") is the card "Held on platform over time".

| Item | Binding |
| --- | --- |
| Shown | When the answer of `GET /users/customers/{id}/performance` has `status` `Ok`. With `NoCustodialAccount` or `NotValued`, while the first read has not answered, and when it fails, the card is not shown, as the chart is not shown today with no account held on the platform |
| Title and buttons | "Held on platform over time", with the four buttons of "The period" in place of "90 days" and "1 year"; "Since the first day" is pressed when the card opens |
| Sentence | "In <currency>, at each day's exchange rate. The latest two days are added once their prices are final.", as today, with the `currency` of the answer |
| Chart | "The chart", from `days`. The dates of its figures table are text |
| "Your return" | Under the chart, in the card |

The net worth card above it is unchanged. It shows the figures of now at today's rates, and this card the days up to the last valued day at each day's rate, as today.

---

## Worked examples

### An account

The account of account-performance §1.1, in NZD, valued through 5 May 2026. "90 days" sends `from=2026-02-05`, and the answer is the period from 3 April, the first day with money in.

| Part | Shows |
| --- | --- |
| The text of 20 April | "2026-04-20: 92,250.00 NZD. Money out 10,000.00 NZD. Some holdings could not be valued on this day." |
| Figures table, 10 April | 2026-04-10, 126,550.00, 25,500.00 under Money in, nothing under Money out |
| Key figure | "Return after advisory fees", "+4.39%", "2026-04-03 to 2026-05-05, 33 days" |
| The returns | Time-weighted +4.39% and +4.45%; money-weighted +4.32% and +4.38%. No row "a year" |
| Approximate | "Approximate: 3 days could not be fully valued. The time-weighted return across them is worked out in one step." |
| The amounts | Value at the start (2026-04-02) 0.00 NZD; Money in 130,500.00 NZD; Money out 15,132.00 NZD; Gain 5,001.80 NZD; Value at the end (2026-05-05) 120,369.80 NZD; Advisory fees 66.20 NZD |
| Notes | The two sentences, and "In NZD, the currency of this account." |

### The Dashboard

The Customer of customer-performance §1.1, with the accounts N1 in NZD and U1 in USD at a firm whose reporting currency is NZD, valued through 5 July 2026. The card opens on "Since the first day".

| Part | Shows |
| --- | --- |
| Sentence | "In NZD, at each day's exchange rate. The latest two days are added once their prices are final." |
| The text of 22 June | "2026-06-22: 63,957.00 NZD. Money in 3,460.00 NZD" |
| The text of 18 June | "2026-06-18: 60,029.20 NZD". The exchange between the two accounts is neither money in nor money out |
| Key figure | "Return after advisory fees", "+2.47%", "2026-06-15 to 2026-07-05, 21 days" |
| The returns | Time-weighted +2.47% and +2.51%; money-weighted +2.47% and +2.51% |
| Approximate | "Approximate: 2 days could not be fully valued. …" |
| The amounts | Value at the start 0.00 NZD; Money in 63,460.00 NZD; Money out 5,000.00 NZD; Gain 1,501.58 NZD; Value at the end (2026-07-05) 59,961.58 NZD; Advisory fees 25.11 NZD |

---

## Acceptance

Rows of the page contract, in the form of [customer-portal.md](customer-portal.md). The ids continue its `C` rows.

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C89 | A Customer with an account held on the platform whose `valuedThrough` is set | Account page | Where the chart of C47 was, the section "Value and return" with the buttons "90 days", "This year", "1 year" and "Since the first day", each with `aria-pressed`, "90 days" pressed. It reads `GET /accounts/{id}/performance?from=<valuedThrough less 89 days>` and sends no valuations call. With `valuedThrough` `2026-12-03` the buttons send `from=2026-09-05`, `from=2026-01-01`, `from=2025-12-04` and no `from`. No call has a `to`. With `valuedThrough` `null`: the title, no button, "Not valued yet. …" and no read. |
| C90 | The same | Account page, the chart | The chart of C47 in its form, from `days`: `value` of each day, the hollow marker and the Customer's words on a day that is not `complete`. The text of a day names its money in and its money out when they are not 0. The figures table has the columns Date, Total, Money in, Money out and Note, each date a link to that day (C53). The plot has no new mark. |
| C91 | The same | Account page, "Your return" | A card under the chart: the key figure "Return after advisory fees" with the net time-weighted return and the period under it; the table of the two returns, each with its sentence, under "After advisory fees" and "Before advisory fees"; the amounts; the notes, with the line about the currency of the account. A return has a sign and two decimals. |
| C92 | A Customer with an account held on the platform | Dashboard | The card "Held on platform over time" reads `GET /users/customers/{id}/performance` with the id of `/users/me` and no parameter, and shows the four buttons with "Since the first day" pressed; the others are disabled until the answer has come, and then send `from` worked out from its `valuedThrough`. The sentence, the chart and its figures table are as C45 and C78, drawn from `days`, with the money in and out of C90 and dates that are text. The portal sends no `GET /net-worth/funds-under-management`. |
| C93 | The same | Dashboard, "Your return" | In the card, under the chart: the block of C91 for the accounts held on the platform together, in the reporting currency, without the line about the currency of an account. With a "Held elsewhere" part in the net worth read: "Your return counts the accounts held on the platform only." |
| C94 | A Customer | A period above 365 days; a period of 365 days or fewer | Above 365 days each return has a second row "a year" with `annualisedPercent`. Otherwise it has none. |
| C95 | A Customer | A period whose return is approximate; a period with a return that has no figure | With `approximate` `true`, the sentence with `bridgedDays`. A return with no figure reads "Not available", in the table and in the key figure, with the sentence of its status, once for each status, and "Another period may have one. …" under the first three. An amount that is `null` reads "Not available". The chart is still drawn. |
| C96 | A Customer with no account held on the platform, or with none valued yet | Dashboard | The card is not shown. It is not shown either while its first read has not answered, or when that read fails. |
| C97 | A Customer with an account held elsewhere whose `valuedThrough` is set | Account page | The chart of C59 as before, from the valuations read, with "No return is shown for an account held elsewhere." after its sentence. No performance read is sent. With `valuedThrough` `null`: no chart and no sentence, as before. |
| C98 | A Customer | Any page | No route and no BFF prefix is added. The page works out no figure and adds no amounts up. While a newly chosen period loads, "Loading…" is shown in place of the chart and of "Your return". |

---

## Tests

Portal tests assert the section of an account held on the platform with the body of account-performance §8.1 as the fixture: the call of each button with a fixed `valuedThrough`, the text of a day with money in, with money out and with neither, the columns of the figures table and its links, the key figure, the table with its two sentences, the amounts and the notes; a period above 365 days; the period with `OpeningIncomplete`; an account not valued yet; and an account held elsewhere with and without a stored day. For the Dashboard, with the body of customer-performance §8.1: the first read with no parameter, the buttons disabled and then enabled, the call of each, the sentence, the block and its note with and without an account held elsewhere, the card hidden for each of its four cases, and that no funds under management call is sent. The time zone of the tests is `Pacific/Auckland`.

Do not re-prove here what the server decides: a return, which payment is money in or out, the period an answer uses, the fold, what a Customer may read, or tenant isolation.

The two pages were looked at in a browser before the cut landed, at a wide and a narrow window, in both themes, with the calls answered from fixtures: the two worked examples, a period of a year, and a period with no return.

### Landed

Landed on 2026-12-06 in three cuts, each a failing-tests commit and then its code, as this file suggested: the period helper and the money in and out of a day (C89, C90, C92); the section and "Your return" on the page of an account (C89, C91, C94, C95, C97, C98); the card of the Dashboard (C92, C93, C96, C98). One fault found in a browser was fixed after a failing test ("Found while building").

Where the tests are: `src/shared/components/ValueChart.test.tsx` (the text of a day and the columns of the figures table), `src/features/performance/periods.test.ts`, `src/shared/format/percent.test.ts`, and the blocks "Customer Portal performance, the account page" and "Customer Portal performance, the Dashboard" of `src/portal.test.tsx`, with account-performance §1.1 and customer-performance §1.1 as the fixtures (`src/test/performance.ts`, every day of each). Where the code is: the reads in `src/features/performance/performanceApi.ts`, the periods in `periods.ts`, the buttons, the chart and "Your return" in `ValueAndReturn.tsx`, the section of an account in `AccountPerformanceSection.tsx`; the card in `src/features/dashboard/HeldOnPlatformChart.tsx`.

The pages were looked at at 1,440 and 390 px in both themes, with the calls answered from fixtures and not by the backend: the two worked examples, a made-up account with a year of days, and the period of account-performance §8.1 that starts after an incomplete day.

---

## Messages

| Situation | Message |
| --- | --- |
| Under "Time-weighted return" | The return of the investments, whatever was paid in or taken out. |
| Under "Money-weighted return" | The return your own money earned. It counts when each amount was paid in or taken out. |
| Approximate | Approximate: 3 days could not be fully valued. The time-weighted return across them is worked out in one step. |
| `OpeningIncomplete` | No return can be shown for this period: the value of 2026-04-20, the day before it starts, is not complete. |
| `ClosingIncomplete` | No return can be shown for this period: the value of 2026-04-19, its last day, is not complete. |
| `FlowNotValued` | No return can be shown for this period: a payment in or out could not be valued. |
| Under one of those three | Another period may have one. If it does not, contact your adviser. |
| `NoCapital` | No return can be shown for this period: nothing was invested in it. |
| `NoSolution` | No money-weighted return can be shown for this period. |
| Notes | Both returns are after the costs of buying and selling, and before your own tax. Income counts when it is paid and an advisory fee when it is collected. |
| Notes | Past returns are no guarantee of future returns. |
| Notes, the page of an account | In NZD, the currency of this account. |
| Notes, the Dashboard, with an account held elsewhere | Your return counts the accounts held on the platform only. |
| A payment of the day could not be valued, in the text of a day | Money in or out: not available |
| Under the chart of an account held elsewhere | No return is shown for an account held elsewhere. |
| The read of an account failed | The value and the return could not be read. |
| An account not valued yet | Not valued yet. The first value appears two days after the account was opened. |

---

## Points confirmed

Accepted 2026-12-06 as recommended. Each point states the choice, written into the sections above, and the alternative that was not taken.

1. **A file of its own in this folder, which owns the rows C89 to C98.** Recommended: roadmap PF4 asks for one portal spec for each portal, and the advisory fee pages were written so. [customer-portal.md](customer-portal.md) gets a section that points here, and C45, C47, C59 and C78 are changed in place. Alternative: the rows carried by the Adviser Portal file.
2. **The chart keeps its form: nothing new is drawn on it.** Recommended: the Adviser Portal draws the contributed value as a reference line, a mark on the day of a deposit and a chart of the return, all in the chart look, which this portal has not taken. The look of this portal left the form of its chart open, with another idea for it (an area and grid lines, [customer-portal-look](customer-portal-look.md), "Still open"). Marks drawn on the chart of today would be drawn again when that is decided. What a Customer needs is here without them: the return, what was paid in and taken out, and the gain. The money in and out of a day is in its text and in the figures table. Alternative: take the chart look into this portal in this cut, with its component, its ticks and its marks in the colours of this portal. That is a look decision and the larger half of the work.
3. **One read draws each section: the performance read takes the place of the funds under management series on the Dashboard and of the valuations read on the page of an account.** Recommended: the `days` of the performance of a Customer are that series, made by the same fold (customer-performance, point 15), and those of an account are its stored totals. The chart and "Your return" are then of one answer and one period, and "Since the first day" is one call, where the series stops at 366 days. Alternative: keep the two reads of today for the charts and add the performance read for the block, with two periods on one page or a block that cannot go beyond a year.
4. **The page of an account opens on "90 days", the Dashboard on "Since the first day".** Recommended: as the Adviser Portal. The account page opens with the chart it has today. The Dashboard has no last valued day before its first performance read, and a read with no date is answered for every Customer that is valued. A return since the first day is also the better first figure for a Customer than one of 90 days. It changes C45, which opens on 90 days today. Alternative: 90 days on the Dashboard too, counted from the last final day as today, which a Customer whose accounts were all closed long ago answers with a 400.
5. **The names of the report, and one sentence for each return** (roadmap PF4, "Also decide"). Recommended: the Customer downloads a PDF that says "Time-weighted return" and "After advisory fees" (performance-report R19, point 21 there: a Customer reads "net" and "gross" as words about tax). The same names on the page let them find a figure in both. The sentence under each name is the Customer's words for it, taken from the statements of the report. Alternative: plain names alone, "Return of your investments" and "Return on your money", which the PDF does not use.
6. **The key figure is the time-weighted return after advisory fees.** Recommended: it is the return the charts of the report show, and it does not depend on when the Customer paid in. Alternative: the money-weighted return after advisory fees, "what your money earned", which is closer to what a Customer asks and differs with every deposit.
7. **"Past returns are no guarantee of future returns." under every return.** Recommended: the report says it (performance-report R20, statement 2), and a page that shows the same figure to the same person should. Alternative: on the Dashboard only.
8. **A period with no return says why and what to do.** Recommended: the chart and the amounts stay, the figure reads "Not available", and one sentence names the day. Another period has other first and last days, so the block says to try one. Alternative: hide "Your return" when it has no figure, which leaves a Customer with no reason.
9. **No card on the Dashboard for a Customer with no account held on the platform, or none valued yet.** Recommended: as the chart of today, which is not shown then (C45). Alternative: a sentence in its place.
10. **The return of each account is on its own page, and the Dashboard has no table of accounts.** Recommended: the Dashboard does not list the accounts today (customer-portal-look, "Still open"), and each account page has its own "Your return". The report has the accounts side by side. Alternative: an "Each account" table on the Dashboard, with one more read for the names.
11. **An account held elsewhere says in one sentence that it has no return, and only where it has a chart.** Recommended: a Customer with accounts of both kinds otherwise sees a return on one and nothing on the other, with no reason. Alternative: no sentence.
12. **No glossary term is added.** Recommended: the names of the returns are terms already, and "Your return" is a word of the page.

### Found while writing

- **The chart of this portal draws a marker on every day.** On "1 year" that is 365 markers, as today. On "Since the first day" of an account some years old they run into one thick line. It is the fault F2 the chart look fixed for the Adviser Portal, and it is left with the form of the chart (point 2).
- **The Dashboard chart loses nothing by the change of its read.** The `days` of the performance of a Customer start at the first day with money in, where the series of today starts at the first day with an account. An account that was opened and not yet paid into shows no flat line at 0.
- **The portal cannot read the currencies** (customer-portal-advisory-fees, "Found while writing"). The decimal places of an amount come from the browser, as on every other page of the portal.
- **The Customer's return on the Dashboard and the return on the page of an account are in different currencies.** For a Customer with one USD account at an NZD firm, the Dashboard figure mostly follows the exchange rate and the account figure does not. The sentence of the Dashboard card and the line "In USD, the currency of this account." are what the pages say about it.
- **The return covers less than the net worth card above it.** The card counts the accounts held elsewhere, and the return does not (customer-performance, "Found while writing"). The note of C93 says so.
- **An advisory fee that is owed and not yet collected is in neither column** (account-performance R12). The note says that a fee counts when it is collected.
- **For an account younger than the period, every button gives the same answer.** The period under the key figure is that of the answer.

### Found while building

Built and looked at in a browser on 2026-12-06, before the cut landed.

1. **The column "Before advisory fees" of "Your return" was cut off** at 390 px. The headers of the table of the returns now wrap (a test of C91 holds it). At that width the name of a return and its sentence wrap into a narrow column; nothing is cut.
2. **The buttons of the Dashboard are never seen disabled.** The card is not shown until its first read has answered (C96), and by then the other periods have their `from`. They are still disabled in the code until the answer has come (C92).
3. **A failed read on the page of an account** shows "The value and the return could not be read.", the sentence of the Adviser Portal. This file names no sentence for it.
4. **The figures table of a chart of a performance read writes every amount with no code**, Total included, as "Dates, amounts and words" says. The chart of an account held elsewhere keeps its Total with the code.
5. **The portal no longer has the funds under management read** in its code: its endpoint, its types and the answer of it in the tests went with the card.
6. **The chart of a year draws 365 markers**, which run into a thick line, as "Found while writing" expected. It is left with the form of the chart (point 2).

---

## Still open

- The chart of this portal in the chart look, with the contributed value, the marks of the payments and a chart of the return ([customer-portal-look](customer-portal-look.md), "Still open").
- A link from a page to the Performance Report of the same period.
- The return of each month, and the accounts side by side, on a page.
- A period chosen by two dates.
- The firm's name in place of "your adviser" ([customer-portal.md](customer-portal.md), "Still open").

---

## Changes to other docs

Made when this file was accepted (2026-12-06). Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [customer-portal.md](customer-portal.md) | "Current slice" and Routes: the Dashboard and the account page show a return. "API calls used by the portal": the two performance reads; the funds under management call goes, and the valuations call is for an account held elsewhere. C45: the read, the four buttons and "Since the first day" (C92). C47: the section "Value and return" (C89, C90). C59: the sentence (C97). A section "Performance pages" that points here for C89–C98. Front matter. History row |
| [customer-portal-look.md](customer-portal-look.md) | "The chart" and C78: the card has the four buttons and "Your return"; its read is the performance of the Customer. "The account page": the section and the columns Money in and Money out, `numeric`. "Still open": the chart drawn as in B names the marks of this cut that wait for it. A History section |
| [README.md](README.md) | The row of this file: accepted |
| [features/account-performance.md](../features/account-performance.md), [features/customer-performance.md](../features/customer-performance.md), [features/performance-report.md](../features/performance-report.md) | §9 and "Still open": the Customer Portal rows are this file |
| [features/valuation-history.md](../features/valuation-history.md) | §9: C45 and C47 as changed; the Customer Portal no longer reads the series |
| [features/bff-customer-portal.md](../features/bff-customer-portal.md) | R20: no prefix added; the rows of `/accounts` and `/users` name the two reads |
| [adviser-portal-closed-day-valuations.md](../adviser-portal/adviser-portal-closed-day-valuations.md) | "Customer Portal rows (PC3)": C59 has the sentence of C97 |
| [performance-roadmap.md](../roadmaps/performance-roadmap.md) | PF4 and §9 step 4: accepted, for this portal |
| [glossary.md](../glossary.md) | "Performance (of an Account)", "Performance (of a Customer)": the pages of this portal |
| [docs/README.md](../README.md), [future-plans.md](../future-plans.md), [features/README.md](../features/README.md) | The roadmap row and step 5: this file accepted |
