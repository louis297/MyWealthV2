---
title: Adviser Portal — Valuation of a day
status: accepted
phase: 2
language: en
created: 2026-11-30
updated: 2026-12-06
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal.md
  - adviser-portal-dashboard.md
  - adviser-portal-period-close.md
  - ../customer-portal/customer-portal.md
  - ../roadmaps/ledger-replay-roadmap.md
  - ../roadmaps/valuation-roadmap.md
  - ../features/cost-on-a-past-day.md
  - ../features/account-valuation.md
  - ../features/valuation-run.md
  - ../features/valuation-history.md
  - ../features/ledger-check.md
  - ../features/custody-mode-grouping.md
  - ../features/bff-adviser-portal.md
  - ../features/bff-customer-portal.md
  - ../fixes/utc-instants.md
  - ../api-design.md
  - ../glossary.md
  - adviser-portal-page-structure.md
---

# Adviser Portal — Valuation of a day

Portal cut for the valuation of a day with its cost. It is step 3 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.3: the rows **PA4** (the valuation of a day, in the Adviser Portal) and **PC1** (the cost and the unrealised gain of a holding on a day, in the Customer Portal) of its §10.2. It consumes [features/account-valuation.md](../features/account-valuation.md), [features/valuation-run.md](../features/valuation-run.md) and [features/cost-on-a-past-day.md](../features/cost-on-a-past-day.md) (all accepted and landed). Backend contracts live in those Feature Specs. This file owns the route, the page scope, the field bindings and the acceptance in the Adviser Portal, and it wrote the rows that PC1 added to [customer-portal.md](../customer-portal/customer-portal.md) (point 1).

Today no page shows a valuation of a day line by line. The account page lists the holdings of now with the cost of the `Holdings` row, and no price, value or gain. The chart of a Custodial account shows the total of each stored day and not what it is made of. The cost of a day, the average cost and the unrealised gain are on the wire since cost-on-a-past-day and on no page.

This cut needs **no server change**: no route, field, permission, problem code or BFF prefix. So it is a portal spec and not a Feature Spec (roadmap §10.3).

**Status is `accepted`** (2026-11-30). It is the build contract of this cut. The fifteen points of "Points confirmed" were accepted as recommended, and the changes of "Changes to other docs" are made. Landed 2026-11-30.

Notes from landing:

- The Adviser Portal page is `src/AdviserPortal/src/features/accountValuation/AccountValuationPage.tsx`, routed as `:id/valuation` in the TenantAdmin and Adviser `/accounts` group. `valuationDay.ts` next to it holds the rules of "Dates and times" and "Which read": `pageDay`, `dayEndText`, `dayRefusal`, `whichRead`, `unvaluedSentence`, `notValuedReason` and `faultNote`. The two reads are `getAccountValuationOfDay` (with `refetchOnMountOrArgChange`, VD15) and `getStoredValuationOfDay` in `features/accounts/accountsApi.ts`.
- The page shows the `currentData` of the read of the day, so a figure of the day before is never shown while the next day loads. The input is a form with `noValidate`, so the check of VD3 is the page's and not the browser's. The rate line reuses `rateLine` of `features/transactions/fxFormat.ts`, with the quote currency from `price.currency`: `fx` carries no currencies.
- The figures table links come from an optional `dateHref` on `ValueChart` (`shared/components/ValueChart.tsx` in each portal); only `AccountValueSection` passes it, so the Dashboard chart is unchanged.
- The Customer Portal page is `src/CustomerPortal/src/features/accounts/AccountValuationPage.tsx`, with its own copy of the day rules in `valuationDay.ts` (the two portals share no package, as with `days.ts` and `ValueChart.tsx`). It ignores `read` in the address (C54). Its Value column is headed "Value (<currency>)", as VD9.
- Tests: Adviser Portal `features/accountValuation/AccountValuationPage.test.tsx` (VD1–VD13, VD15) and `valuationDay.test.ts`, the link cases and VD14 in `features/accounts/AccountDetailPage.test.tsx`, the Dashboard table without links in `features/dashboard/DashboardPage.test.tsx`, and the route cases in `app/router.test.tsx` (VD1). Customer Portal: `features/accounts/AccountValuationPage.test.tsx` (C54–C56) and `valuationDay.test.ts`, and the C53 cases in `portal.test.tsx`.

Backend prerequisites (landed):

- `GET /accounts/{id}/valuation?date=`, policy `accounts.read` with the Account's scope (account-valuation R1, R20, R21): the valuation read, for an Account of either custody mode and any day up to today.
- `GET /accounts/{id}/valuations/{date}` (valuation-run R18): the stored valuation of one day, or 404. Since [closed-day-valuations](../features/closed-day-valuations.md) (accepted 2026-11-30) an External account has stored days too, for its closed days, and `valuedThrough` is set on it. The page shows them by the choice of the read of VD4, for either custody mode ([adviser-portal-closed-day-valuations](adviser-portal-closed-day-valuations.md) SD4–SD8).
- `costStatus`, `cost`, `costCurrency`, `averageCost` and `unrealisedGain` on each holding of both reads (cost-on-a-past-day R18, R24).
- `valuedThrough` on the account item (valuation-run R20).
- The BFF prefix `/accounts` on both BFFs, and `/currencies` on the Adviser Portal BFF ([bff-adviser-portal.md](../features/bff-adviser-portal.md) §8.3, [bff-customer-portal.md](../features/bff-customer-portal.md) R20).

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- A "Value on a day" page of an account (`/accounts/:id/valuation`): a day picker, the cash, the holdings value and the total of the day, and one line per holding with its quantity, price, value, cost of the day, average cost and unrealised gain. TenantAdmin and Adviser, on both custody modes.
- The stored valuation for a stored day of a Custodial account, and the valuation read for every other day.
- The words for a line that is not valued and for a line whose cost is not known or was not stored.
- A link to the page from the account page, and from each date of the figures table of the account chart (D109).
- The rows that give a Customer the same page in the Customer Portal, in the Customer's words (PC1).

**Out**

- Any server change.
- A total of cost or of gain, and a gain in the Account's currency (roadmap LF12, PA9). The page adds nothing up.
- The realised gain of a sale (roadmap LF12).
- The Holdings table of the account page. It stays the read of `GET /accounts/{id}/holdings`, with the cost of the `Holdings` row, the reserved and unsettled quantity and the target weight.
- A closed mark on a day (roadmap PA12). The stored valuation of an External account is [adviser-portal-closed-day-valuations](adviser-portal-closed-day-valuations.md).
- The valuation of every account of a Customer or of the firm on one day. The Dashboard chart and the Adviser Balances Report for a past date stay as they are (valuation-history R18).
- Which walk fault a holding has, and where. That is the ledger check, a SystemAdmin's read (cost-on-a-past-day R10; roadmap LF4, PA7).
- The source of a price or a rate row (`EODHD`, `Simulator`, `Frankfurter`), and the run that stored a valuation.
- A click on a point of the chart, a range of days, a comparison of two days, and an export.
- Back Office pages.

---

## Routes

| Route | Who | Purpose |
| --- | --- | --- |
| `/accounts/:id/valuation` | TenantAdmin, Adviser (assigned) | The valuation of one day of the account. Queries: `date` (`yyyy-MM-dd`) and `read` (`ledger`) |

No nav item is added. The account page (`/accounts/:id`) gains a link **Value on a day** at the head of its Holdings section.

No other route is added.

---

## Session

Unchanged. BFF cookie. Missing / dead session → authorize flow. Wrong role → `/forbidden`.

---

## Dates and times

A valuation day is a UTC date (account-valuation R2), and the portal shows every instant in browser local time. The page keeps the two apart, as the Period close page does:

| Value | Shown as | Example |
| --- | --- | --- |
| The day (`date`) | The date as it is, with "UTC". Not converted to local time | `2026-03-25 UTC` |
| The end of the day: 00:00 UTC of the next date, the instant the position is cut at (`LedgerDay.End`) | Browser local time, `yyyy-MM-dd HH:mm` (`formatInstant`) | `2026-03-26 13:00` in New Zealand |
| Today: the UTC date of the browser clock (`utcDate` in `shared/time/days.ts`) | The date as it is | `2026-11-30` until 13:00 on 1 December in New Zealand |
| The last final day: today minus 2 days (valuation-run R4; `lastFinalDay`) | The date as it is | `2026-11-28` |
| The date of a price row or a rate row (`price.date`, `fx.date`) | The date as it is | `2026-03-06` |
| `valuedAt` of a stored valuation | Browser local time, `yyyy-MM-dd HH:mm` | `2026-08-08 01:00` |

The server decides every case. The browser clock can be wrong, so a 400 of account-valuation R20 is still shown.

The examples below use a browser in New Zealand, as the portal tests do (`TZ=Pacific/Auckland`), and the holdings of cost-on-a-past-day §1.1: the External account L1 with `PPP` on 25 March 2026, the Custodial account M1 with `RRR.SIM` on 5 August 2026, and the External account L3 with `SSS` on 12 June 2026.

---

## Numbers

| Value | Shown as | Example |
| --- | --- | --- |
| Cash, a value, a market value, a total | `formatMoney` with the decimal places of its currency from `/currencies`: at least those places, never rounded | `5,610.00 NZD` |
| A quantity | As sent, grouped, up to 8 decimal places | `1,500`, `0.33333333` |
| A price | `price.amount` with `price.currency`, at least the places of the currency | `22.00 USD` |
| A cost | `cost` with `costCurrency`, at least the places of the currency, up to 4 | `1,768.00 USD` |
| An average cost | `averageCost` with `costCurrency`, at least the places of the currency, up to 8 | `6.80 USD`, `333.33333333 USD` |
| An unrealised gain | `unrealisedGain` with `costCurrency`, as a cost. A loss has a minus sign | `312.00 USD`, `-120.00 USD` |
| A rate | The rate line of the account activity, with `fx.rate` as sent: 1 unit of the quote currency in the Account's currency | `1 USD = 1.7 NZD (as of 2026-08-05)` |

The page shows what the server sent. It works out no figure: no sum, no difference and no conversion.

---

## Which read

`D` is the day of the page. The page reads the account item first (`GET /accounts/{id}`).

| Account | Day | Read |
| --- | --- | --- |
| Either custody mode, with a `valuedThrough` | `D` on or before `valuedThrough`, and no `read=ledger` in the address | The stored valuation: `GET /accounts/{id}/valuations/{D}` |
| The same | That read answers 404: the day is before the first day of the account | The valuation read: `GET /accounts/{id}/valuation?date=D` |
| Either custody mode | `D` after `valuedThrough`, or `valuedThrough` is `null`, or `read=ledger` | The valuation read |

The choice does not read the custody mode. An External account has a `valuedThrough` once the valuation run has stored a closed day of it ([adviser-portal-closed-day-valuations](adviser-portal-closed-day-valuations.md) SD4).

A stored valuation never changes (valuation-run R10). The valuation read is the ledger, the prices and the rates as they stand when it is asked (account-valuation R8, R13). The two can differ for one day, and the page never mixes them: every figure on it comes from one read.

The valuation read is asked again each time the page opens and each time the day changes, so an entry made in between is counted.

---

## Field bindings

### The day picker

| Item | Binding |
| --- | --- |
| "Day (UTC)" | A date input with the day of the page. Its latest date is today (UTC) |
| "Show" | Puts the chosen day in the address as `date` and drops `read` |
| "Previous day", "Next day" | The day before and the day after, with `read` dropped. "Next day" is not offered on today (UTC) |
| Line under the input | "2026-03-25 UTC. It counts every transaction with a booked time before 2026-03-26 13:00." |
| No `date` in the address, or a value that is not a date | The day is today (UTC) |
| Check before sending | No day chosen, or a day after today (UTC): the message of "Messages" at the input, and no request |
| A 400 with `errors.Date` | Shown under the input |

### The read line

Under the day line the page says which read it shows.

| When | The page shows |
| --- | --- |
| The stored valuation | "Stored valuation, stored 2026-08-08 01:00. It is what the platform keeps for this day, and it does not change." and a link "Work this day out from the ledger now", which adds `read=ledger` |
| The valuation read, every case | "Worked out now from the ledger." |
| … of a stored day, by `read=ledger` | It adds "It is not the stored valuation of this day." and a link "Show the stored valuation", which drops `read` |
| … on a Custodial account, of a day on or before the last final day, with no stored valuation | It adds "There is no stored valuation of this day." |
| … on an External account, of a day after `valuedThrough` or with `valuedThrough` `null` | It adds "A transaction entered later with an earlier booked time changes this day." |
| … on an External account, of a day after `valuedThrough` | It also adds "This account is stored through 2026-03-31 UTC. A later day is stored once the firm has closed it." |
| … on an External account, of a day on or before `valuedThrough` (by `read=ledger` or after a stored 404) | The sentence about a transaction entered later is not shown. A stored 404 adds "There is no stored valuation of this day." |
| The stored valuation of an External account | It adds "The day is in the closed period of the firm: no transaction can be entered into it or reversed." |
| … of today (UTC) | It adds "Today so far: the day ends at 2026-12-01 13:00." |
| … of a day after the last final day | It adds "Prices and exchange rates of this day are not final yet." |

### The totals

| Label | Source |
| --- | --- |
| Cash | `cash`, in `currency` |
| Holdings | `holdingsValue` |
| Total | `total` |

When `complete` is `false`, under the totals: "1 holding is not valued. Holdings and Total leave it out." ("3 holdings are not valued. Holdings and Total leave them out." for `unvaluedCount` 3). With no line: "No holdings on this day."

### The lines

One row per item of `holdings`, in the order the server gives.

| Column | Source |
| --- | --- |
| Instrument | `symbol`, with `name` under it |
| Quantity | `quantity`. When `ledgerQuantity` differs: under it "50 in the ledger. Restated for a share split or bonus issue that the price already follows." (account-valuation R18) |
| Price | `price`. Under it "as of 2026-03-06" when `price.date` is not the day. "—" when `price` is `null` |
| Value (<Account currency>) | `value` on a `Valued` line. When the line has `fx`: under it `marketValue` in the quote currency and the rate line. A line that is not `Valued`: the table below |
| Cost | By `costStatus`: `Known` the cost; `WalkFault` "Not known"; `NotRecorded` "Not stored" |
| Average cost | `averageCost`, or "—" |
| Unrealised gain | `unrealisedGain`, or "—" |

A line that is not `Valued` shows "Not valued" in the Value column, with its reason under it:

| `status` | Reason | Also shown |
| --- | --- | --- |
| `NoPrice` | "No price on or before this day." | |
| `StalePrice` | "The latest price is more than 4 days old." | The price with its date |
| `PriceBeforeCorporateAction` | "The latest price is from before a share split or bonus issue that the quantity already follows." | The price with its date |
| `NegativeQuantity` | "The quantity is below 0 on this day." | |
| `NoRate` | "No USD to NZD exchange rate on or before this day." | The price, and `marketValue` in the quote currency |
| `StaleRate` | "The latest exchange rate is more than 4 days old." | The price, `marketValue` and the rate line |
| A status the portal does not know | The value as received | |

A line that is not valued keeps its cost and its average cost when `costStatus` is `Known` (cost-on-a-past-day R16); its unrealised gain is "—" when it has no market value.

Under the table, when there is at least one line:

| When | Note |
| --- | --- |
| Always | "Cost, average cost and unrealised gain are in the currency each instrument is quoted in. They are not converted into NZD, and they have no total." |
| A line with `WalkFault` | "The cost of SSS is not known: the history of the holding cannot be followed in date order. Ask the platform team to run the ledger check." Several symbols are listed with commas |
| A line with `NotRecorded` | "The cost was not stored with this day: the day was stored before the platform kept cost." and the link "Work this day out from the ledger now" |

Examples:

| Page | Quantity | Price | Value | Cost | Average cost | Unrealised gain |
| --- | --- | --- | --- | --- | --- | --- |
| L1, `?date=2026-03-25`, `PPP` | 260 | 8.00 USD | 2,080.00 USD | 1,768.00 USD | 6.80 USD | 312.00 USD |
| M1, `?date=2026-08-05`, `RRR.SIM`, stored | 150 | 22.00 USD | 5,610.00 NZD, with "3,300.00 USD" and "1 USD = 1.7 NZD (as of 2026-08-05)" | 2,250.00 USD | 15.00 USD | 1,050.00 USD |
| L3, `?date=2026-06-12`, `SSS` | 30 | 11.00 USD | 330.00 USD | Not known | — | — |

### The account page

| Item | Binding |
| --- | --- |
| "Value on a day" | A link at the head of the Holdings section of `/accounts/:id`, to `/accounts/:id/valuation`. On both custody modes and for every status of the account, a closing one too |
| The figures table of the chart (D109) | Each date is a link to `/accounts/:id/valuation?date=<date>`. The chart itself does not change |

The page of a day shows the account name as a link back to `/accounts/:id`, with its custody mode and its currency.

---

## Acceptance (VD)

| ID | Behaviour |
| --- | --- |
| VD1 | The account page has the tab **Valuation** (`/accounts/:id/valuation`, [adviser-portal-page-structure.md](adviser-portal-page-structure.md) PS9, PS14), shown to a TenantAdmin and an Adviser, on a Custodial and an External account, Open, closing or Closed. `/accounts/:id/valuation` of an account the caller cannot read shows "Not found". |
| VD2 | The tab is under the header of the account, which names it (page structure PS10), and shows the heading "Value on a day" and the "Day (UTC)" input with the day of `date`. With no `date`, or one that is not a date, the day is today (UTC). The latest date of the input is today (UTC). "Show" puts the chosen day in the address. "Previous day" and "Next day" move one day, and "Next day" is not offered on today (UTC). |
| VD3 | Under the input the page shows the day with "UTC" and the end of the day in local time: for `2026-03-25`, "It counts every transaction with a booked time before 2026-03-26 13:00." No day, or a day after today (UTC), shows its message at the input and sends no request. A 400 with `errors.Date` is shown under the input. |
| VD4 | On a Custodial account whose `valuedThrough` is `2026-08-06`, the day `2026-08-05` is read with `GET /accounts/{id}/valuations/2026-08-05` and the day `2026-08-07` with `GET /accounts/{id}/valuation?date=2026-08-07`. With `valuedThrough` `null` every day uses the valuation read. An External account is read by the same rule (SD4 of [adviser-portal-closed-day-valuations](adviser-portal-closed-day-valuations.md)). |
| VD5 | When the stored read answers 404, the page asks the valuation read for the same day and shows it, with "There is no stored valuation of this day." |
| VD6 | The stored valuation shows its read line with `valuedAt` in local time and the link "Work this day out from the ledger now". The link adds `read=ledger`: the page then shows the valuation read of the same day, "It is not the stored valuation of this day." and the link "Show the stored valuation". Changing the day drops `read`. |
| VD7 | The valuation read shows "Worked out now from the ledger." with the lines that apply: an External account (SD6–SD8), today (UTC) with the end of the day in local time, a day after the last final day, and a Custodial day on or before the last final day that is not stored. |
| VD8 | The page shows Cash, Holdings and Total in the Account's currency. With `complete` `false` it shows the sentence with `unvaluedCount`, in the singular for 1. With no line it shows "No holdings on this day." and still the cash and the total. |
| VD9 | A `Valued` line shows its symbol and name, quantity, price, value, cost, average cost and unrealised gain. A line with `fx` shows the market value in the quote currency and the rate line under the value. A price whose date is not the day shows "as of" with its date. The three examples above show the figures of their rows. |
| VD10 | A line that is not `Valued` shows "Not valued" and the reason of its status; `StalePrice` and `PriceBeforeCorporateAction` show the price with its date, and `NoRate` and `StaleRate` the market value. A status the portal does not know is shown as received. |
| VD11 | A line whose `quantity` differs from `ledgerQuantity` shows `quantity` with the ledger quantity and the sentence under it. A line whose two quantities are equal shows one figure. |
| VD12 | `costStatus` `Known` shows the cost and the average cost, and the unrealised gain when it is set: a `StalePrice` line shows its cost and average cost with "—" for the gain, and a loss has a minus sign. `WalkFault` shows "Not known" and two "—", with the note that names the symbols. `NotRecorded` shows "Not stored" and two "—", with the note and its link. A cost that is not known does not change the totals or the sentence of VD8. |
| VD13 | Under a table with at least one line the page says that cost, average cost and unrealised gain are in the quote currency, are not converted into the Account's currency and have no total. The page shows no sum of cost or of gain. |
| VD14 | In the "Show figures" table of the chart of D109 each date links to `/accounts/:id/valuation?date=<date>`: in the section "Value and return" of a Custodial account ([adviser-portal-performance.md](adviser-portal-performance.md) RT9) and in the chart of an External account. |
| VD15 | The valuation read is asked again when the page opens and when the day changes. Every call goes through the BFF `/api` prefix. |

---

## Customer Portal rows (PC1)

The rows of PC1 are C53 to C56, in the section "Value on a day" of [customer-portal.md](../customer-portal/customer-portal.md#value-on-a-day), with its route and its two calls. The page is the page of this file with the Customer's words, as C47 is the chart of D109.

---

## Tests

Portal tests assert the link on the account page for both custody modes; the day of the address and the default day with a fixed clock; the latest date of the input and the two checks; the end of the day in local time; which route each case of VD4 calls, and the second call after a 404; the read line of each case and the two links; the totals and the sentence for 1 and for 3 holdings not valued; the cells of the three examples; each status of a line that is not valued; the two quantities; each `costStatus` with its note; the note under the table; and the links of the figures table. The Customer Portal tests assert the rows C53 to C56. The time zone of the tests is `Pacific/Auckland`.

Do not re-prove here what the server decides: the position of a day, the cut, a reversed pair, the price and the rate of a day, the age limit, the statuses, the cost of a day, which days are stored, or tenant isolation.

---

## Messages

| Situation | Message |
| --- | --- |
| No day chosen | Choose a day. |
| A day after today (UTC) | Choose 2026-11-30 or earlier. Days are UTC days, and it is 2026-11-30 in UTC now. |
| The account is not found | Not found |
| The read failed | The valuation could not be loaded. |
| No line | No holdings on this day. |
| Not complete, 1 line | 1 holding is not valued. Holdings and Total leave it out. |
| Not complete, more lines | 3 holdings are not valued. Holdings and Total leave them out. |

---

## Points confirmed

Accepted 2026-11-30 as recommended. Each point states the choice, written into the sections above, and the alternative that was not taken.

1. **One portal spec, in the Adviser Portal folder, and rows in the Customer Portal contract.** Recommended: this is what roadmap §10.3 says for step 3. The page is the same in both portals but for its words, so the bindings are written once, here, and [customer-portal.md](../customer-portal/customer-portal.md) gets four rows that point here, as C47 points to D109. The rows were a plan in this file until it was accepted: rows added to the accepted contract then would have been a build contract at once. Alternative: a second portal spec under `customer-portal/`.
2. **A page of its own, not a section of the account page.** Recommended: the day is in the address, so a day can be linked from the chart and passed to a colleague. The account page of a Custodial account already asks ten or more reads when it opens, and the valuation read walks every security leg of the account. This refines roadmap PA4, which says "on `/accounts/:id`": the account page gets the link. Alternative: a "Value on a day" section on the account page with its own date input.
3. **The default day is today (UTC).** Recommended: it is the position so far at the latest prices, the first place a person sees the value and the unrealised gain of each holding now. A past day is one choice away. Alternative: the last final day, or `valuedThrough` on a Custodial account, so that the first view is a final one.
4. **A stored day of a Custodial account shows the stored valuation.** Recommended: it is what roadmap PA4 says, it is the figure the chart and the funds under management series show for that day, and it does not change. Every other day uses the valuation read. A 404 of the stored read falls back to the valuation read, so the page needs no rule of its own for the day an account was opened. Alternative: the valuation read for every day, which can differ from the chart.
5. **A link from a stored day to the valuation read of the same day.** Recommended: every stored line from before cost-on-a-past-day has `NotRecorded`, so without the link no stored day of a Custodial account before the deploy shows a cost, while the server can answer it (cost-on-a-past-day R22). The link changes the whole page to the other read and says so; no figure of one read is put beside a figure of the other. Alternative: the stored valuation only, with "Not stored"; or filling the cost of such a line from a second read, which puts a cost of now beside a market value that was stored.
6. **The day is a UTC date, shown with the local time it ends at.** Recommended: the activity of the account shows `bookedAt` in local time, and in New Zealand a day ends at 12:00 or 13:00 of the next local day, so a person must be told which transactions the day counts. It is how the Period close page shows a close date. Alternative: a local date, which the server does not have.
7. **Seven columns, with the market value and the rate under the value.** Recommended: the columns roadmap PA4 names, with the name under the symbol. The market value in the quote currency and the rate are shown where a value was converted, so every value can be checked from the page; the date of a price is shown only when it is not the day. The source of a row is not shown. Alternative: a column for each field of the line.
8. **One reason per status of a line that is not valued.** Recommended: an Adviser can act on some of them (a quantity below 0 is an entry to correct) and can pass the others on. The Customer Portal uses one sentence for all (C55). Alternative: "Not valued" alone.
9. **"Not known" and "Not stored" for a cost, with one note each.** Recommended: the two cases have different causes and different ways out: a walk fault is for the platform team and the ledger check, a line stored before is one link away. The page does not say which fault (cost-on-a-past-day R10). Alternative: "—" for both.
10. **No total and no conversion, and the page works out no figure.** Recommended: cost-on-a-past-day R15 and R17 say why the server gives none: the lines of one account can be quoted in several currencies, and a cost converted at the rate of the day is an invented number. A sum made by the portal would be the same number with less care. Roadmap PA9 waits for LF12. Alternative: a total gain per quote currency, added up by the portal.
11. **The Holdings table of the account page does not change.** Recommended: it is another read, with the reserved and the unsettled quantity and the target weight, and its cost is the `Holdings` row. The two can differ for a holding that the ledger check lists (cost-on-a-past-day R11), and one table with figures of two reads would hide that. Alternative: price, value and gain columns on the Holdings table from the valuation of today.
12. **"Previous day", "Next day" and the dates of the figures table.** Recommended: the common use is to step through the days around an entry, and the chart is where a person sees a day worth opening. A point of the chart stays a hover target. Alternative: the date input alone.
13. **A Customer sees the cost and the gain (PC1).** Recommended: the fields are already sent to a Customer (cost-on-a-past-day R1), and a value with no cost answers half of what a Customer asks about a holding. Today the Customer Portal shows a symbol and a quantity for a holding, and no cost anywhere. The decision is for every firm: a choice per firm would be a setting, which is a server change. Alternative: the page without the three cost columns; or no page in the Customer Portal.
14. **The Customer's page is the same page with fewer words.** Recommended: the same choice of the read, so that an Adviser and a Customer who open the same day see the same figures. No read line and no link to the other read: a Customer should not hold two valuations of one day. One sentence for every line that is not valued, "Not available" for every cost that is missing, the "Held elsewhere" note on an External account, and `quantity` without the ledger quantity. Alternative: the Adviser's words and links.
15. **The acceptance ids are `VD`, the Customer Portal rows are C53 to C56, and no glossary term is added.** Recommended: "Valuation (of an Account)", "Valuation day", "Stored valuation", "Cost of a day", "Average cost", "Unrealised gain", "Ledger quantity", "Restated quantity" and "Last final day" are glossary terms already. "Value on a day" is the name of the page. Alternative: a glossary term for the page.

### Found while writing

- **The Customer Portal shows no cost today.** Its Holdings table has Symbol and Quantity only, though `GET /accounts/{id}/holdings` sends the cost to a Customer. So PC1 is the first place a Customer sees a cost, a value per holding or a gain. cost-on-a-past-day point 9 says "a Customer already sees the cost of each holding" of the read, which is true of the API and not of the page.
- **Every stored valuation line from before cost-on-a-past-day has no cost.** In a database that had stored days before the deploy, each of those days shows "Not stored" for every line, and stays so (cost-on-a-past-day R22). The valuation read answers the cost of such a day.
- **Today in UTC is yesterday's date for half a New Zealand day.** Until 13:00 local time (12:00 in winter) the latest day the server accepts is the local date of yesterday. The check and its message name the UTC date.
- **A stored valuation and the valuation read of the same day can differ**: a price or a rate row inserted later, a corporate action posted later with an earlier ex-date (valuation-run R10). The cost does not differ once the day is not an open day (cost-on-a-past-day R12).
- **A day between a Transaction and its Reversal shows the mistaken entry**, in the quantity and in the cost (cost-on-a-past-day R5). The page says nothing about it: both rows are in the activity of the account.
- **The page cannot tell that a day is before the account was opened.** It does not read the date an account was created, so it lets the stored read answer 404 and asks the valuation read, which gives cash 0 and no holding.
- **The Customer Portal has no currency catalog** (bff-customer-portal R20), so it shows amounts as sent, grouped, as its chart does: `2,080 USD` where the Adviser Portal shows `2,080.00 USD`.
- **The route `/accounts/:id/holdings` of [adviser-portal-dashboard.md](adviser-portal-dashboard.md) has no page.** The routes table lists it, and the router of the Adviser Portal has no such route: the holdings are a section of `/accounts/:id`. Not changed here.

---

## Still open

- A total unrealised gain of an account, and the gain in the Account's currency (roadmap LF12, PA9).
- A closed mark on a day (roadmap PA12). The stored valuation of a closed day of an External account, on this page and in the chart of D109, is [adviser-portal-closed-day-valuations](adviser-portal-closed-day-valuations.md).
- The transactions of one holding up to the day, from a line.
- The value of every account of a Customer on one day.
- The source of a price or a rate.
- A sentence that a closed day keeps the prices and the rates it was closed with, so a line can show an older price than the prices list has (roadmap PA12; [closed-day-market-data](../features/closed-day-market-data.md) R5, R14).

---

## Changes to other docs

Made when this file was accepted (2026-11-30). Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | Routes: the row `/accounts/:id/valuation`, pointing here. D109: each date of the figures table links to the day (VD14). A section "Valuation of a day" that points here. History row |
| [customer-portal.md](../customer-portal/customer-portal.md) | Routes: the row `/accounts/:id/valuation`. "API calls used by the portal": the two reads. A section "Value on a day" with C53 to C56. C47: each date of the figures table links to the day. History row |
| [README.md](README.md) | The row of this file: accepted |
| [customer-portal/README.md](../customer-portal/README.md) | The paragraph about the rows in `review` goes: C53 to C56 are in customer-portal.md |
| [features/cost-on-a-past-day.md](../features/cost-on-a-past-day.md) | §9 and "Still open": the portal view of a valuation of a day with its cost is this file |
| [features/account-valuation.md](../features/account-valuation.md), [features/valuation-run.md](../features/valuation-run.md) | §9: the two reads have a page in both portals, this file |
| [features/valuation-history.md](../features/valuation-history.md) | §9: the dates of the figures table of the account chart link to the day (D109, C47) |
| [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) | §10.2 PA4 and PC1, and §10.3 step 3: accepted |
| [docs/README.md](../README.md) | The roadmap row: step 3 of §10.3 accepted |

---

## History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/adviser-portal/adviser-portal-valuation-of-a-day.md`).

| Date | With | Section |
| --- | --- | --- |
| 2026-12-04 | [adviser-portal-page-structure](adviser-portal-page-structure.md) | VD1, VD2: "Value on a day" is the tab Valuation of the account page, under the header of the account |
| 2026-12-06 | [adviser-portal-performance](adviser-portal-performance.md) | VD14: the figures table of the section "Value and return" links its dates too |
