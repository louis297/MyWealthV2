---
title: Adviser Portal — Managed funds: the fund, its value and its price
status: accepted
language: en
created: 2026-12-27
updated: 2027-01-03
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal.md
  - adviser-portal-fund-dealing.md
  - adviser-portal-fund-charges.md
  - adviser-portal-page-structure.md
  - adviser-portal-nav-groups.md
  - adviser-portal-dashboard-work-first.md
  - adviser-portal-chart-look.md
  - adviser-portal-ledger-check.md
  - adviser-portal-compliance-officer-accounts.md
  - adviser-portal-reports.md
  - ../roadmaps/managed-fund-roadmap.md
  - ../features/managed-funds.md
  - ../features/fund-valuation.md
  - ../features/fund-units.md
  - ../features/fund-dealing.md
  - ../features/fund-charges.md
  - ../features/compliance-role.md
  - ../features/rich-demo-seed.md
  - ../features/rich-seed-outside-development.md
  - ../features/bff-adviser-portal.md
  - ../customer-portal/customer-portal-fund-units.md
  - ../backoffice/back-office-managed-funds.md
  - ../glossary.md
---

# Adviser Portal — Managed funds: the fund, its value and its price

Portal cut for a managed fund of the firm. It is the first of the five portal specs of item **MF6** of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md), and it draws the items **MF1**, **MF2** and **MF3**. It consumes [features/managed-funds.md](../features/managed-funds.md), [features/fund-valuation.md](../features/fund-valuation.md) and [features/fund-units.md](../features/fund-units.md), all accepted and landed. Backend contracts live in those Feature Specs. This file owns the page scope, the field bindings, the words and the acceptance rows `FU` in the Adviser Portal.

It adds a nav group **Managed funds** with the item **Funds**; the list of the funds of the firm and the form that opens one; the page of a fund with the tabs Overview, Valuation, Unit prices, Register and Settings; the net asset value of a day with its lines; the unit price of a day with the three ways out of a held price; the unit register; the pricing settings; and the count that tells a TenantAdmin that a price is held. It also makes the pages of today show a row of a fund: a fund account, and a bank or custodian record of a fund.

The tabs **Dealing** and **Charges** of the page of a fund are the cuts [adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md) and [adviser-portal-fund-charges.md](adviser-portal-fund-charges.md).

It needs **two server changes**, in "Server part": the prefix `/managed-funds` on the allow-list of this portal's BFF, and a managed fund in the rich seed, with the standing accounts of the simulator it needs. No route, table, permission or problem code.

**Status is `accepted`** (2026-12-27), landed 2026-12-27. The eighteen points of "Points confirmed" are confirmed as recommended, and the docs of "Changes to other docs" are changed. What building it found is in "Found while building".

Nothing on a page of this cut says that a fund is registered, that the firm is licensed, that a fund is a PIE, or that a price or a register meets the law (roadmap P9). A page says what the platform worked out and what a person did.

Backend prerequisites (landed):

- The routes under `/managed-funds` of managed-funds §8, fund-valuation §8 and fund-units §8.
- `managedFundId` on `GET /accounts`, and `managedFundId` and `managedFundName` on the account item (managed-funds R14, R15).
- `fundBankAccount` and `fundSafekeepingAccount` on the items of the bank and custodian records, and `fundBankAccountId` and `fundSafekeepingAccountId` in their bodies and filters (managed-funds R33).
- `unitRegisters` on the ledger check (fund-units R19).

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- The nav group **Managed funds** and its item **Funds** (`/managed-funds`), with the count of the funds whose price is held.
- The list of the funds and the form "New fund".
- The page of a fund: the header with the notice of a held price, and the tabs Overview, Valuation, Unit prices, Register and Settings.
- On Overview: the dates of the fund, its accounts with "Open an account", and where its assets are held, read only.
- The fund valuations of a fund and the page of one day with its lines.
- "Set up the units"; the unit prices of a fund with their chart; the page of one unit price with Release, State a value, Approve, Withdraw and Pass the day over.
- The unit register as at a day, and its lines.
- The pricing settings of a fund: the rows, a new row, the change and the removal of a pending row.
- The line "Unit prices held" in the Dashboard panel "Waiting for someone".
- The pages of today that meet a row of a fund: the page of a fund account, the lists that name a Customer, the bank and custodian records, the report forms, and the ledger check.
- A ComplianceOfficer reads every page of this cut and sees no action.
- The server part.

**Out**

- Applications, redemptions and dealing settlements: [adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md). The management fee and the expenses: [adviser-portal-fund-charges.md](adviser-portal-fund-charges.md).
- The fund bank accounts, the fund safekeeping accounts and the firm bank account as forms: a SystemAdmin sets them in the Back Office ([back-office-managed-funds.md](../backoffice/back-office-managed-funds.md)).
- A start of a valuation run from this portal. The run is the worker's daily job, or a SystemAdmin's in the Back Office (valuation-run R15).
- An email or any message outside the portal when a price is held (point 9).
- An estimate of the net asset value or of the price of today or of yesterday (fund-valuation §11 point 15).
- The return of a fund, a fund update, a pricing error and the tax of a fund: MF7 to MF11.
- A fund in a report. No report of the catalog is about a fund.
- An Adviser on any page of this cut (managed-funds R2).

---

## Routes

Routes in **bold** are new.

| Path | Who | Notes |
| --- | --- | --- |
| **`/managed-funds`** | TenantAdmin, ComplianceOfficer | The funds of the firm |
| **`/managed-funds/new`** | TenantAdmin | The form of a new fund |
| **`/managed-funds/:id`** | TenantAdmin, ComplianceOfficer | The page of a fund, tab Overview |
| **`/managed-funds/:id/edit`** | TenantAdmin | The form of the fund's details |
| **`/managed-funds/:id/valuations`** | TenantAdmin, ComplianceOfficer | Tab Valuation |
| **`/managed-funds/:id/valuations/:date`** | TenantAdmin, ComplianceOfficer | The fund valuation of one day, under the tab Valuation |
| **`/managed-funds/:id/unit-prices`** | TenantAdmin, ComplianceOfficer | Tab Unit prices |
| **`/managed-funds/:id/unit-prices/:date`** | TenantAdmin, ComplianceOfficer | The unit price of one day, under the tab Unit prices |
| **`/managed-funds/:id/unit/new`** | TenantAdmin | The form "Set up the units" |
| **`/managed-funds/:id/register`** | TenantAdmin, ComplianceOfficer | Tab Register |
| **`/managed-funds/:id/settings`** | TenantAdmin, ComplianceOfficer | Tab Settings |
| **`/managed-funds/:id/settings/pricing/new`**, **`…/pricing/:settingsId/edit`** | TenantAdmin | The form of a row of pricing settings |
| `/accounts/:id` and its tabs | as today | A fund account (FU33 to FU36) |
| `/dashboard` | as today | The line "Unit prices held" |

- The page of a fund follows page structure PS1 to PS8: one header, page tabs, each tab a route, the first tab at the address of the fund. With the two tabs of the other cuts it has seven, in this order: Overview, Valuation, Unit prices, Register, Dealing, Charges, Settings. That is the most a page may have (PS7).
- On every route under `/managed-funds` the nav item Funds is current, but for the tax of a fund, `/managed-funds/:id/tax` and the paths under it, which mark Fund tax ([adviser-portal-fund-income.md](adviser-portal-fund-income.md) FI2; accepted and landed 2027-01-01), for its fund updates, `/managed-funds/:id/fund-updates` and the paths under it, which mark Fund updates ([adviser-portal-fund-update.md](adviser-portal-fund-update.md) UP2; accepted and landed 2027-01-01), and for its limits, `/managed-funds/:id/limits` and the paths under it, which mark Fund limits ([adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) FL1; accepted and landed 2027-01-01).
- An Adviser who opens a route of this cut sees `/forbidden`, as for any route the role is not named for. Every new path is added to the paths a sign-in may return to.
- "May write" in this file means a TenantAdmin. A ComplianceOfficer reads.

---

## Calls

`F` stands for `/managed-funds/{id}`.

| Call | When | Notes |
| --- | --- | --- |
| `GET /managed-funds?page=&pageSize=20`, with `enabledOnly=true` unless "Show closed funds" is ticked | The list | |
| `GET /managed-funds?enabledOnly=true&pageSize=100` | The shell and the Dashboard, for a TenantAdmin | The count is the number of items whose `unit.heldDate` is not `null` |
| `GET F` | The header, on every tab; the forms | |
| `POST /managed-funds`, `PUT F`, `POST F/close`, `POST F/reopen` | "Save" of the two forms; "Close" and "Reopen" | |
| `POST F/accounts` | "Open an account" | `{ currency }`, with `name` when one is typed |
| `GET /currencies?enabledOnly=true` | The form of a new fund | |
| `GET F/valuations?from=&to=&complete=&page=&pageSize=20` | Tab Valuation | |
| `GET F/valuations?pageSize=1` | Tab Overview | The newest stored day |
| `GET F/valuations/{date}` | The page of a day | |
| `POST F/unit` | "Set up the units" | With the fund's `rowVersion` |
| `GET F/unit-prices?status=&from=&to=&page=&pageSize=20` | Tab Unit prices, the table | |
| `GET F/unit-prices?status=Published&pageSize=100` | Tab Unit prices, the chart | One call, the newest 100 |
| `GET F/unit-prices/{date}` | The page of a unit price | |
| `POST F/unit-prices/{date}/release`, `/pass`, `/stated-value`, `/stated-value/approve`, `/stated-value/withdraw` | The five actions | Each with `rowVersion` |
| `GET F/unit-register?date=&page=&pageSize=20`, `GET F/unit-register/lines?accountId=&from=&to=&page=&pageSize=20` | Tab Register | The lines are read when "Lines" is opened |
| `GET F/unit-pricing-settings?pageSize=100`, `GET F/unit-pricing-settings/{settingsId}` | Tab Settings; the edit form | |
| `POST F/unit-pricing-settings`, `PUT …/{settingsId}`, `DELETE …/{settingsId}` | The form of a row; "Remove" | |
| `GET /accounts/{id}` and the reads of its tabs | The page of a fund account | As today |
| `GET /accounts?managedFundId=&status=Open` | Convert on a fund account | The other accounts of the fund |

Every call under `/managed-funds` needs the BFF prefix of "Server part". No call of this cut is sent for an Adviser.

---

## Dates, amounts and words

- Every date of a fund is a UTC date, and a page says so once, under the header: "Every date on this page is a UTC date." A time is shown as the portal shows any instant ([frontend-conventions.md](frontend-conventions.md)).
- An amount of a fund is shown in its base currency with the decimal places of that currency. A unit price is shown with the `priceDecimals` of its record, and with the decimals it has, at least 4, where a page has no record (the last price on the list). A number of units is shown with the decimals it has, at least 4. Nothing is rounded again by the portal, and the portal works out no price, no value and no number of units.
- The words are those of the glossary: **managed fund** or **fund**, **fund account**, **net asset value** (never "NAV" on a page), **fund valuation**, **unit**, **unit price**, **unit register**, **unit holder**, **pricing day**, **launch price**. "Funds" for money is on no page of this cut.

| Value | Shown as |
| --- | --- |
| Status of a fund: `Open`, `Closed` | "Open", "Closed" |
| Kind of a line: `Account`, `DividendReceivable`, `ApplicationsReceivable`, `RedemptionsPayable`, `ManagementFeePayable`, `ExpensePayable` | "Account", "Dividend not yet paid", "Applications not yet paid in", "Redemptions not yet paid", "Management fee not yet paid", "Expense not yet paid" |
| Status of a line: `Counted`, `NoRate`, `StaleRate` | "Counted", "No exchange rate", "The exchange rate is too old" |
| Status of a unit price: `Published`, `Held`, `NotPriced` | "Published", "Held", "No price for this day" |
| Basis: `NetAssetValue`, `Launch`, `StatedValue` | "From the net asset value", "The launch price: no unit was on issue", "From a value stated by a person" |
| Hold reason `IncompleteValuation` | "The net asset value of this day leaves something out." |
| Hold reason `NoValue` | "No price above 0 was worked out." |
| Hold reason `PriceMove` | "The price moved by <movePercent>% from the last published price, more than the limit of <priceMoveLimitPercent>%." |
| Hold reason `RegisterDiffers` | "The unit register and the holdings of the accounts do not agree." with a link to `/ledger-check` |
| Hold reason `ValueWithoutUnits` | "No unit is on issue, the fund has a value, and an application waits for this day. At the launch price the applicants of this day would own that value." |
| Decision: `Released`, `StatedValueApproved`, `PassedOver` | "Released as worked out", "Published from a stated value", "Passed over" |
| State of a settings row: `InEffect`, `Pending` | "In effect", "Not yet in effect" |
| Kind and reason of a register line | "Issued" and "Cancelled"; "Application" and "Redemption" |

A held price is the one thing of this cut with a tone: the tone of something that waits for a person ([adviser-portal-page-pass.md](adviser-portal-page-pass.md), "Tones"). An incomplete fund valuation has the mark of an incomplete valuation that the Valuation tab of an account has. A move of a price, a basis and a decision are plain text.

---

## The list of the funds

`/managed-funds`. A table from the list call, in the order of the read: Name (a link to the page of the fund), Base currency, Status, Valued through, Last unit price (`unit.lastPrice.price` with its date; "No unit" when `unit` is `null`; "Not priced yet" when the fund has a unit and no price), Units on issue. A fund whose `unit.heldDate` is not `null` has under its name, in the tone of something that waits: "The unit price of <heldDate> is held.", and one with open pricing errors says so ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) PE26; accepted and landed 2026-12-29). A checkbox "Show closed funds", off to start. With no fund: "Your firm has no managed fund." For a TenantAdmin: "New fund".

### The form of a new fund

`/managed-funds/new`. Fields: Name; Base currency (a select of the enabled currencies; under it "The base currency cannot be changed later."); Start day (a date, today or later; under it "The first day the fund is valued. It can be changed until the fund has an account or has been valued."); Supervisor and Custodian (optional texts; under them "The names as your firm's governing document has them. They are printed on documents and checked against nothing."). "Save" sends `POST /managed-funds` and opens the page of the fund. A 400 is shown at its field.

After the save the page of the fund says what comes next (FU8).

---

## The page of a fund

### The header

On every tab: the name; a line with the base currency, the status and the start day; the fund's id, labelled "Id", with the button that copies it; and, for a TenantAdmin, "Edit", and "Close" or "Reopen".

- "Close" asks once: "Close this fund? Its accounts, its records and its history stay." A 400 (`Close the accounts of the fund first.`) is shown in the dialog. "Reopen" asks nothing.
- **The notice of a held price.** While `unit.heldDate` is not `null`, under the header on every tab, in the tone of something that waits: "The unit price of <heldDate> is held. The fund is not valued, priced or dealt after that day until a person settles it, and the accounts that hold its units are not valued either." with the link "Open the price of <heldDate>". A ComplianceOfficer reads the same notice.

`/managed-funds/:id/edit` is the form of the details: Name, Start day, Supervisor, Custodian, sent whole with `rowVersion` by `PUT F`. Start day is disabled, with its reason, when the fund has an account or `valuedThrough` is not `null`. A fund with a unit shows under Name: "The unit <symbol> takes the new name too."

### Overview

Four sections.

**The fund.** A grid: Supervisor; Custodian; Valued through (`valuedThrough`, or "Not valued yet"); Net asset value (of the newest stored day, with its date and a link to that day; "Incomplete" beside it when `complete` is `false`); and, for a fund with a unit: Unit (the symbol), Launch price, Last unit price with its date, Units on issue, Priced through, Dealt through. Under the grid: "The value and the price of a day are worked out two days after it, when its prices and exchange rates no longer change." The open pricing errors of the fund are a sentence there ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) PE26; accepted and landed 2026-12-29).

**What comes next**, only while something of the list is missing, for a TenantAdmin, each as one sentence:

- No active bank account: "No bank account of this fund is recorded yet. The platform team records the bank accounts and the accounts at the custodian of a fund. Until then no account of the fund can be opened."
- A bank account and no account: "Open an account of the fund in each currency it holds."
- No unit: "Set up the units of the fund, so that it has a price." with the link to the form.

**Tax, fund update and limits.** For both roles, a row for each subject of the fund that has a page of its own: its state in one line and the link to that page. The row Tax has the day of the tax settings and the day the income is worked out through ([adviser-portal-fund-income.md](adviser-portal-fund-income.md) FI30; accepted and landed 2027-01-01). The row Fund updates has the latest released quarter end, and says when no target investment mix is stated ([adviser-portal-fund-update.md](adviser-portal-fund-update.md) UP33; accepted and landed 2027-01-01). The row Limits has the day the limits are checked through, and the breaches that are open and not assessed ([adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) FL30; accepted and landed 2027-01-01).

**Accounts.** A table from `accounts`: Currency, Name (a link to `/accounts/:id`), Status. For a TenantAdmin of an Open fund: "Open an account", a small form in the section with a select of the currencies that have an active bank account of the fund (`bankAccounts`, `isActive`) and no account yet, and an optional name. With no such currency the form is not shown. A 400 is shown in the form.

**Where the assets are held.** Two tables, read only, from `bankAccounts` and `safekeepingAccounts`: Currency, Bank or Custodian, Account name, Account number, Active. Over them: "The platform team records these. They are not your firm's client money account or its safekeeping account." With none: "None recorded."

### Valuation

A table from `GET F/valuations`, newest day first: Day (a link to the page of the day), Assets, Liabilities, Net asset value, and "Incomplete (<incompleteLines>)" where `complete` is `false`. Filters: From, To, and "Incomplete days only". A pager. With no row: "This fund is not valued yet." and, when the start day is ahead, "Its first day is <startDate>."

### The fund valuation of a day

`/managed-funds/:id/valuations/:date`. A heading with the day; Assets, Liabilities and Net asset value in the base currency; "Stored <valuedAt>". The links "Day before" and "Day after" open the neighbouring days; the second is not shown on the day of `valuedThrough`. Beside "All fund valuations", the link "Fund income of this day" for a day from `multiRatePieFrom` through `incomeThrough` of the fund ([adviser-portal-fund-income.md](adviser-portal-fund-income.md) FI30; accepted and landed 2027-01-01).

When `complete` is `false`: "This day is incomplete: <incompleteLines> line(s) could not be counted in full. The totals leave out what could not be counted, so they are not the net asset value of the fund. The day is not worked out again."

Two tables, **Assets** and **Liabilities**, in the order of the read. Columns: What (the words of the kind, and under them the detail of the line); Currency; Amount; Exchange rate (`fx.rate`, with "<fx.date>, <fx.source>" under it; empty for a line in the base currency); Value in <base currency>; Status, when not `Counted`.

- An `Account` line names the account as a link to `/accounts/:accountId/valuation` opened on this day, with "Cash <cash>, holdings <holdingsValue>" under it, and "<unvaluedCount> holding(s) could not be valued" when its `valuationComplete` is `false`.
- A `DividendReceivable` line reads "<symbol> <name>, ex day <exDay>", with "Gross <grossAmount>, foreign tax <foreignTax>" under it and a link to the corporate action.
- The lines of the other four kinds are drawn by the cuts that own them ([adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md) UD27; [adviser-portal-fund-charges.md](adviser-portal-fund-charges.md) FC17). Until they land such a line shows the words of its kind, its amount and its value. The kinds `CompensationReceivable` and `CompensationPayable` are of [adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) (PE34; accepted and landed 2026-12-29). The kinds `TaxPayable` and `TaxReceivable` name the fund tax quarter they are of, as a link, and no account ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) FT36; accepted and landed 2027-01-01).

With no liability: "Nothing owed on this day." Under the tables: "Interest that the fund's bank has not paid yet is in no line." A day with no fund valuation (404) shows "This day is not valued." and the link to the tab.

### Unit prices

For a fund with no unit: "This fund has no unit, so it has no price." and, for a TenantAdmin of an Open fund, "Set up the units".

For a fund with a unit:

- **The chart** "Unit price": the `Published` prices of the one chart call, oldest to newest, as a line, by [adviser-portal-chart-look.md](adviser-portal-chart-look.md). With fewer than two prices the chart is not drawn. Under it: "The newest 100 published prices."
- **The table** from `GET F/unit-prices`, newest day first: Pricing day (a link), Status, Price (empty unless `Published`), Worked out (`workedOutPrice`, shown when the record is not `Published` or the two differ), Move (`movePercent` with a sign and "%"), Net asset value, Units on issue, and the words of the hold reasons. Filters: Status, From, To. A pager. With no row: "No pricing day of this fund is priced yet."
- **The pricing errors.** Over the chart the links "Pricing errors" and "Check past prices", and in the table the column "Pricing error" ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) PE2, PE25; accepted and landed 2026-12-29).
- **The returns.** Under the chart the link "Returns of the fund" to the tab Returns of its fund updates ([adviser-portal-fund-update.md](adviser-portal-fund-update.md) UP33; accepted and landed 2027-01-01).

### Set up the units

`/managed-funds/:id/unit/new`. Fields: Symbol (under it "The symbol and the launch price cannot be changed later."); Launch price; and the nine fields of the form of pricing settings below, each with its starting value filled in. "Save" sends `POST F/unit` with the fund's `rowVersion` and opens the tab Unit prices. Over the button: "From now on the platform prices the fund for each pricing day and is the only source of that price." A 400 is shown at its field, and one under the empty key over the button. Before it sends, the page refuses a number field that holds something that is not a number, and a number field of the settings that is empty, with "Enter a number, with no comma and no % sign." at the field: the server fills a field that is missing with its starting value, so the fund would get a setting that nobody typed. An empty Launch price is refused by the server.

### The unit price of a day

`/managed-funds/:id/unit-prices/:date`. A heading with the pricing day and the status. Then a grid:

| Label | Value |
| --- | --- |
| Price | `price`, for a `Published` record; else "None" |
| Basis | The words of `basis` |
| Net asset value | `netAssetValue`, a link to the fund valuation of the day, with "Incomplete" when `valuationComplete` is `false` |
| Units on issue at the end of the day before | `unitsOnIssue` |
| Price worked out | `workedOutPrice` |
| Last published price | `previous.price` with its day, or "None" |
| Move | `movePercent`%, with "Limit <priceMoveLimitPercent>%" beside it |
| Worked out | `workedOutAt` |
| Published | `publishedAt`, for a `Published` record |

For a `Held` record, in the tone of something that waits: "This price is held", with the sentence of each hold reason as a list, and under it: "While it is held the fund is not valued after this day, no application or redemption is dealt, and the accounts that hold units are not valued."

**A stated value**, when `statedValue` is not `null`: "Stated net asset value <netAssetValue>, which gives a price of <price> (<movePercent>%)", the reason, and "<statedBy.name>, <statedAt>". On a `Held` record it ends "It waits for a second person."

**A decision**, when `decision` is not `null`: the words of its kind, the reason, and "<decidedBy.name>, <decidedAt>".

**The actions**, for a TenantAdmin on a `Held` record, each shown only when `allowed` names it:

| Action | Shown when | Dialog |
| --- | --- | --- |
| "Release at <workedOutPrice>" (on the basis `Launch`: "Release at the launch price") | `Release` | A reason (required, at most 500 characters). "The price is published as it was worked out and cannot be changed afterwards. Instructions that wait for this day are dealt at it." Sends `POST …/release` |
| "State a value" | `StateValue` | "Net asset value of this day, in <currency>" and a reason. "Another TenantAdmin must approve it before the price is published. The fund valuation of the day keeps the figure the platform worked out." Sends `POST …/stated-value`. A second value replaces the first |
| "Approve the stated value" | `statedValue` is not `null` and `statedBy.id` is not the signed-in person | No field. Shows the stated figure, its price and its move once more, and "The price is published at <price> and cannot be changed afterwards." Sends `POST …/stated-value/approve` |
| "Withdraw the stated value" | `statedValue` is not `null` | Asks once. Sends `POST …/stated-value/withdraw` |
| "Pass the day over" | `PassOver` | A reason. "This day gets no price, now or later. Instructions that wait for it get the price of the next pricing day." Sends `POST …/pass` |

For the person who stated the value, in the place of "Approve": "A second person approves a value you stated." Where `allowed` does not name `Release`, the page says why in the words of the hold reason, and "State a value or pass the day over."

After a 204 the page reads the record and the fund again and, for a record that is now `Published` or `NotPriced`, shows: "Settled. The next valuation run takes the fund up from here; it runs every day at 13:00 UTC." A 400 is shown in the dialog; after a 409 the page reads the record again and says that another person changed it.

A day that a pricing error names has a section **Pricing error**, and a published price has the links that check the day and record an error ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) PE25; accepted and landed 2026-12-29).

A date with no record (404) shows "No unit price was worked out for this day: it is not a pricing day, or it is not priced yet." and the link to the tab.

### Register

For a fund with no unit: the sentence of the tab Unit prices.

- A date input "As at", empty to start: empty reads the register from every line, a day reads it at the end of that day.
- "Units on issue: <unitsOnIssue>" and "<totalCount> unit holder(s)".
- A table from `items`: Customer (a link to the Customer), Account (a link), Address (the lines and the name of the country; "No address recorded" for `null`), Units, First issued, Last changed. A pager. With none: "Nobody holds a unit of this fund."
- Under the table: "The register dates an issue or a cancellation on its pricing day. The ledger books it when it is dealt, two days later or more, so the holdings of an account can differ from this list for the days between."
- **Lines**, folded shut: a table from `GET F/unit-register/lines`, newest first: Day, Kind, Reason, Units, Customer, Account, and the links "Instruction" (`/dealing-instructions/:id`, from the cut of dealing) and "Transaction". A line of a compensation links to its pricing error in the place of an instruction ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) PE35; accepted and landed 2026-12-29). A line with the reason `Tax` or `TaxCredit` shows its words and has the link "Transaction" only ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) FT37; accepted and landed 2027-01-01). Filters From and To, and a pager of its own.

### Settings

Two sections.

**Details.** The name, the start day, the supervisor and the custodian, with "Edit" for a TenantAdmin (the form of the header).

**Pricing and dealing settings**, for a fund with a unit. A table from the list call, the first row first: From ("The fund's first day" on the first row, else `effectiveFrom`), State, Pricing days (the weekdays, shortened: "Mon to Fri" for the five), Price decimals, Unit decimals, Price move limit, Cut-off (`cutOffTime` with "UTC"), Least application, Least holding, and the Materiality threshold and Least compensation of [adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) (PE28; accepted and landed 2026-12-29). For a TenantAdmin of an Open fund: "New settings from a day"; and on a `Pending` row "Edit" and "Remove" (which asks once and sends `DELETE`).

The form of a row (`…/settings/pricing/new`, `…/:settingsId/edit`): From (a date after today); Pricing days (seven checkboxes); Price decimals and Unit decimals (0 to 8); Price move limit in percent; Cut-off time in UTC; Least application in the base currency; Least holding in units; and the two fields of [adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) (PE28), so that a row sends nine fields. A new row starts with the values of the row in effect today. Over the button: "A row takes effect on its day and cannot be changed from then on. A change is made by a new row from a later day. None of these values is a rule of law: set them to your firm's governing document." A number field that is empty or holds something that is not a number is refused as on "Set up the units". A 400 is shown at its field; a 409 `unit_pricing_settings_in_effect` shows its `detail` and reads the rows again.

---

## The count and the Dashboard

- The nav item Funds has a count for a TenantAdmin: the number of Open funds whose `unit.heldDate` is not `null`, from the one list call of "Calls". It follows the rules of a nav count ([adviser-portal-nav-groups.md](adviser-portal-nav-groups.md), "Counts"). A ComplianceOfficer has no count.
- The Dashboard panel "Waiting for someone" ([adviser-portal-dashboard-work-first.md](adviser-portal-dashboard-work-first.md)) gains a line for the same count: "Unit prices held", which opens `/managed-funds`. The line "Pricing errors" after it is read from the same call and is the count of no nav item ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) PE27; accepted and landed 2026-12-29).

---

## Pages of today that meet a row of a fund

Once a firm has a fund, pages that exist read rows with no Customer, and bank or custodian records that are a fund's. This section is the pass that managed-funds §9 left to this item. The rule of every row below: **a row of a fund names its fund where a row of a Customer names its Customer, and no page fails on it.**

### The page of a fund account

`/accounts/:id` for an account whose `managedFundId` is not `null`.

- **Header.** In the place of the Customer: "Fund account of <managedFundName>", a link to the page of the fund. "Close" sends the plain close `POST /accounts/{id}/close` after one question, and shows a 400 of the server (managed-funds R14; fund-dealing R36; fund-charges R35); it does not open the closure page of a Custodial account. "Reopen" as today.
- **Tabs.** Overview, Holdings, Activity, Valuation and Settings. No tab Advisory fee.
- **Overview.** The cash figures without Unpaid advisory fee and Interest accrued. The section "Value and return" is not shown: it would read as the return of the fund, which it is not (fund-valuation R31). "In progress" shows the open orders and the adjustments. Actions: Convert, which offers the other Open accounts of the same fund only, and Adjust. No Transfer and no Withdraw.
- **Holdings.** The table as today, with no Target column. Action: Place order. No Transfer securities.
- **Activity** and **Valuation** as today.
- **Settings.** One section, Deposit instructions. For a fund with a unit the section reads instead: "Money comes into a fund with units by an application. A deposit with this account's reference is not matched."
- No read of a Customer is sent for a fund account.
- A ComplianceOfficer has Holdings, Activity and Valuation, as for any account.

`/accounts` lists no fund account (managed-funds R14); the accounts of a fund are reached from the page of the fund.

### Rows that name a Customer

On a row whose account is a fund's, the cell of the Customer shows the name of the fund as a link to the page of the fund, and no call under `/users/customers` is sent for it: the Transactions list and the legs of a Transaction, the Orders list and the page of an order, the account column of Place order, and the entitlements of a corporate action. Place order has no select of an account: it is opened from one. Opened from a fund account it names the fund in the place of the Customer, and shows no trade fee line and no advice select.

### Bank and custodian records

Where a row or a page reads `clientMoneyAccount`, it reads `fundBankAccount` when that is the one that is not `null`, and shows under the account name "Fund bank account of <managedFundName>": the page of a settlement; the overview, the history and the page of a bank reconciliation. The Trade settlements list has no account name; there the words stand under the currency. "Run now" on a row of a fund sends `fundBankAccountId`. The same holds for `safekeepingAccount` and `fundSafekeepingAccount` on the overview, the history and the page of a custodian reconciliation, with "Run now" sending `fundSafekeepingAccountId`. The overviews list the rows of the Customers' pool first, then each fund's by the name of the fund.

The list of bank receipts and the list of custody movements gain a column "Held for": "Customers", or the name of the fund. The page of a bank receipt shows the fund bank account of a fund's line. A line matched with the method `Interest` reads "The bank's interest", and the unmatched reasons `NoFundAccount` and `FundHasUnit` read "The fund has no account in this currency" and "The fund has units: money comes in by an application". The match-by-hand form of a fund's line lists the accounts of that fund only.

The form of the Bank Reconciliation Report and of the Custodian Reconciliation Report, on the Reports page and in a schedule, list a fund's account in their select as "<currency> <account number> (<fund name>)" and send `fundBankAccountId` or `fundSafekeepingAccountId` for it. The parameters of an execution of either report name the fund's account in History and in a schedule.

### Ledger check

`/ledger-check` reads `unitRegisters` and `checked.unitRegisters`. The line of what was checked gains "<n> unit register(s)". When `unitRegisters` is not empty, a section **Unit registers that differ**: Fund (a link), Unit, Account (a link), Units on the register, Units held, Difference. Over it: "The unit register of a fund and the holdings of its unit do not agree for these accounts. The price of the fund is held until they do. Tell the platform team: nothing on this page repairs it." A line of the check whose account is a fund's names the fund in the place of the Customer.

---

## Server part

Two changes, each to the Feature Spec that owns the rule.

### S1. The prefix `/managed-funds`

[bff-adviser-portal.md](../features/bff-adviser-portal.md) R20 and §8.3: the allow-list of the Adviser Portal BFF gains `/managed-funds` (`GET`, `POST`, `PUT`, `DELETE`; `managed-funds.read` and `managed-funds.manage`). The five Feature Specs left the prefix to this item. The Customer Portal BFF does not gain it.

Test, in `Bff/BffApiTests`: a signed-in session is proxied to `GET /managed-funds`.

### S2. A managed fund in the rich seed

[rich-demo-seed.md](../features/rich-demo-seed.md) gains a rule, and [rich-seed-outside-development.md](../features/rich-seed-outside-development.md) R19 gains four standing accounts to check. On a full run the firm of the seed gets one managed fund with a past, unit holders, a price for every pricing day of its past, a management fee, and work in progress. Every name is invented and says that it is an example. [rich-seed-fund-tax.md](../features/rich-seed-fund-tax.md) (accepted and landed 2027-01-02) adds to it: twenty accounts more that hold units (step 6), which the one settlement of step 7 names too; fund tax settings beside the rate of step 5; and, in the place of the first valuation run below, one run through each quarter end of the fund and then one through the last final day.

**The simulator.** Four standing accounts more, in the AppHost and in `deploy/compose.yml`, beside the accounts of the demo Tenant: the bank accounts `SIM-DEMO-FUND-NZD` and `SIM-DEMO-FUND-USD`, and the custodian accounts `SIM-DEMO-FUND-CUSTODY-NZD` and `SIM-DEMO-FUND-CUSTODY-USD`. They open empty. The simulator side of the seed writes nothing on them. The simulator side checks before its first write that its configuration has the four accounts, beside those it writes on: this is the check of rich-seed-outside-development R19.

**The past, as rows** (rich-demo-seed R20: the past of a Custodial account cannot be written through a flow, and `POST /managed-funds` takes no start day in the past). The step is `RichSeedManagedFund`, after the disclosure of R42, when it is known which accounts follow a portfolio, and before the firm work, the runs of R30 and the close of R26. The firm work reconciles the bank accounts and the accounts at the custodian of the fund too:

1. The fund `Example Balanced Fund`, base currency `NZD`, start day `S`, the first weekday on or after `D − 120` (a weekend day is no pricing day), supervisor `Example Supervisors Limited`, custodian `Example Custody Nominees Limited`.
2. Its fund bank accounts and fund safekeeping accounts in NZD and USD, with the four account numbers above and the connection `simulator`; a firm bank account in NZD, `EXAMPLE-FIRM-NZD`, which the simulator does not hold (fund-charges R22).
3. Its fund accounts in NZD and USD, opened on the start day.
4. Its unit, symbol `EXBF`, launch price `1.0000`, and the first row of pricing settings with the starting values of every field, except a price move limit of 25%, so that the walk of the seeded prices holds no day of the past.
5. A management fee rate of 1.00% from the start day.
6. **Unit holders.** The seed opens six Custodial accounts of its own in NZD at every scale, as R19 opens one, for the approved Customers of R19 in turn, without the Customer the seed restricts. None follows a portfolio, and none is given to a later step of the seed. Each gets its opening day moved back to before `S` and a deposit, as R20 writes one. Five of them hold units: each has one application of between a fifth and a half of its deposit, entered before the cut-off of `S`, with the pricing day `S`, and dealt at the launch price on the second day after `S`, when the run deals. It is written through the Domain factories with the clock of those days: the instruction, `Dealt`; its `UnitIssue` Transaction with the source of the instruction; and its register line of the kind `Issue` with the reason `Application`. No account has more than a third of the units. The sixth account has money and no unit.
7. **The fund's own history.** One dealing settlement of the applications of `S`, `Completed` on the day they are dealt, which every one of the five instructions names, and its `TransferIn` of the sum on the NZD fund account with the source of the settlement. Then, as the Custodial accounts of R20 are written: a conversion of about 40% into the USD fund account, buys of four to six Instruments of the demo catalog quoted in NZD and in USD over the first two weeks, a buy or a sale each month after, and about 10% left as cash in NZD. Then its `Holdings` rows.
8. No bank line and no outgoing payment is written for the money between the two pools. The bank reconciliation of the fund's bank accounts and of the trust accounts differs by it, as the reconciliations of the seed differ by the history of R20 today.

**The runs.** The valuation run of R30 then values the fund's accounts, the fund from its start day, and the accounts that hold units, in the order of fund-units R34: a fund valuation for every day, a unit price for every pricing day, a fee accrual for every day but the start day, on which the fund has no assets yet (fund-charges R14), and one payment of the management fee for the months that are complete, which the bank job of the worker sends afterwards. After that run, while the fund has a held price, the seed releases it as the demo TenantAdmin with the reason `Rich seed` (it passes the day over where a release is not allowed) and starts the run again, at most ten times; a fund that is still held after that makes the run fail with code 1.

**The period close comes after that run** (rich-demo-seed R26, R30). A period cannot be closed over a day whose unit price is not settled (fund-units R39), and for a run day from 2 April to 29 July the last 31 March is inside the past of the fund. So the order is: the valuation run, the release of a held price, the period close, a second valuation run, which stores the closed days of the External accounts, then the interest run and the advisory fee run.

**Work in progress, through the commands**, after the runs, by the people the flows name (rich-demo-seed R24):

- A pending row of pricing settings from `D + 30`, with a cut-off of `03:00`.
- A pending management fee rate of 0.95% from `D + 30`.
- One fund expense `Proposed` by the demo TenantAdmin (`Example audit fee`), and one entered by the demo TenantAdmin and approved by the second (`Example supervisor fee`), for the 90 days from `D + 1`.
- One application and one redemption of the form `Units` that wait, each of another account that holds units and entered by that Customer's Adviser; one application that was entered and cancelled; and one application of the sixth account, which holds no unit yet.

The seed leaves no price held (point 17). A top-up run writes none of this: a database that was seeded before this cut gets no fund (point 16). `TestSeed`, the demo seed and the Development smoke seed do not change (point 15).

Tests, in `RichSeed/RichSeedWholeRunTests` at the small scale: a whole run leaves the fund with `valuedThrough` on the last final day and no held price, a `Published` price on every pricing day from its start, a register that agrees with the holdings, an accrual row for every valued day with assets, and each item of the work in progress; the ledger check of the Tenant agrees; a second run changes nothing. In `Simulator.Tests`: the four standing accounts open at start.

---

## Acceptance (FU)

| ID | Behaviour |
| --- | --- |
| FU1 | The nav shows the group "Managed funds" with the item "Funds" for a TenantAdmin and a ComplianceOfficer, and not for an Adviser. On every route under `/managed-funds` the item is current, but for the tax, the fund updates and the limits of a fund, which are of the items Fund tax, Fund updates and Fund limits ([adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) FL1; accepted and landed 2027-01-01). An Adviser who opens one sees `/forbidden`, and no call under `/managed-funds` is sent for an Adviser. |
| FU2 | The item has a count for a TenantAdmin: the Open funds whose `unit.heldDate` is not `null`. The Dashboard panel "Waiting for someone" has the line "Unit prices held" with the same count, which opens `/managed-funds`. With a count of 0 neither is shown. |
| FU3 | The list shows the columns as written, the sentence of a held price under the name of such a fund, "Show closed funds" off to start, "Your firm has no managed fund." with none, and "New fund" only for a TenantAdmin. |
| FU4 | The form of a new fund sends the five fields, shows a 400 at its field, and opens the page of the fund after a 201. |
| FU5 | The header of a fund shows the name, the base currency, the status, the start day and the id with its copy button on every tab, with "Edit", "Close" or "Reopen" only for a TenantAdmin. |
| FU6 | While `unit.heldDate` is not `null`, every tab shows the notice of a held price with its link, for both roles. |
| FU7 | The edit form sends the four fields whole with `rowVersion`. Start day is disabled with its reason for a fund with an account or a stored day. A 409 reads the fund again. |
| FU8 | Overview shows the grid as written, and "What comes next" with only the sentences whose condition holds, for a TenantAdmin. |
| FU9 | "Open an account" offers only the currencies with an active bank account of the fund and no account, is not shown with none or on a Closed fund, and shows a 400 in the form. |
| FU10 | "Where the assets are held" shows the two tables read only, with its sentence, and no action for any role. |
| FU11 | The tab Valuation shows the table with the filters and the pager, marks an incomplete day with the number of its lines, and shows the sentence of a fund not valued yet. |
| FU12 | The page of a day shows the totals, the two tables in the order of the read, the rate of a line with its date and source, and the sentence of an incomplete day when `complete` is `false`. |
| FU13 | An `Account` line links to the valuation of that account on that day; a `DividendReceivable` line names the Instrument, the ex day, the gross and the foreign tax. A line of a kind this cut does not draw shows the words of its kind, its amount and its value. A `TaxPayable` and a `TaxReceivable` line are of [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) (FT36; accepted and landed 2027-01-01). |
| FU14 | "Day before" and "Day after" open the neighbouring days; a day with no fund valuation shows its sentence. |
| FU15 | The tab Unit prices of a fund with no unit shows its sentence and, for a TenantAdmin of an Open fund, "Set up the units". |
| FU16 | "Set up the units" starts with the starting value of each setting, sends the fund's `rowVersion`, shows a 400 at its field, and opens the tab Unit prices after a 201. A number field that holds something that is not a number, such as `1,000` or `10%`, and a number field of the settings that is empty, show "Enter a number, with no comma and no % sign." at the field, and nothing is sent. |
| FU17 | The chart draws the `Published` prices of its one call, oldest to newest, and is not drawn with fewer than two. |
| FU18 | The table of unit prices shows the columns as written, a price only on a `Published` row, and the words of every hold reason. |
| FU19 | The page of a unit price shows the grid, the words of the basis, and for a `Held` record the sentence of each hold reason and the sentence of what waits. |
| FU20 | An action is shown only to a TenantAdmin, on a `Held` record, and only when `allowed` names it. A ComplianceOfficer sees none. |
| FU21 | "Release" and "Pass the day over" need a reason and send it with `rowVersion`. Each dialog shows its sentences. |
| FU22 | "State a value" sends the figure, the reason and `rowVersion`. The page then shows the stated value with the price and the move the server worked out; the portal works out neither. |
| FU23 | "Approve the stated value" is not shown to the person whose id is `statedBy.id`, who sees the sentence in its place. A refusal of the server is shown in the dialog. "Withdraw" is shown to every TenantAdmin while a value is stated. |
| FU24 | After a decision the page reads the record and the fund again and shows the sentence of the next run. The notice of the header and the count go when `unit.heldDate` is `null`. |
| FU25 | A `Published` record shows its decision, the two people of a stated value, and no action. |
| FU26 | The tab Register shows the units on issue, the number of unit holders and the table with the address, reads the register at the end of a day when "As at" is set, and shows its sentence about the days between. |
| FU27 | "Lines" is read only when it is opened, and shows each line with its kind, its reason and its links. A line of the tax is of [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) (FT37; accepted and landed 2027-01-01). |
| FU28 | The tab Settings shows the rows with their state, and "Edit" and "Remove" only on a `Pending` row for a TenantAdmin of an Open fund. |
| FU29 | The form of a row sends the seven fields and `effectiveFrom`, starts a new row from the row in effect today, shows a 400 at its field, and shows the `detail` of a 409 `unit_pricing_settings_in_effect`. A number field that is empty or holds something that is not a number is refused as in FU16. |
| FU30 | A ComplianceOfficer opens every tab and every page of a day, and sees no button, no form and no dialog of this cut. |
| FU31 | No page of this cut holds the words "registered", "licensed", "PIE", "compliant" or "NAV", and none shows "funds" for money. |
| FU32 | Every date of a page of a fund is shown as the UTC date the server sent, and the page says so once. |
| FU33 | The header of a fund account names its fund as a link, in the place of a Customer, and no call under `/users/customers` is sent for it. |
| FU34 | A fund account has the tabs Overview, Holdings, Activity, Valuation and Settings, and no tab Advisory fee. Overview shows no "Value and return" and neither of the two advisory figures; Settings shows only Deposit instructions, with the other sentence for a fund with a unit. |
| FU35 | On a fund account Convert offers the other Open accounts of the same fund only; Transfer, Withdraw and Transfer securities are not shown; "Close" sends the plain close and shows a 400 of the server. |
| FU36 | A row of a fund account shows the fund as a link in the cell of the Customer on the Transactions list, the legs of a Transaction, the Orders list, the page of an order, Place order and the entitlements of a corporate action. No link to `/customers/null` exists on any page. |
| FU37 | Place order, opened from a fund account, names the fund, shows no trade fee line and no advice select, and sends no read of a Customer. |
| FU38 | The Trade settlements pages and the three pages of each reconciliation show a row of a fund with its fund bank account or fund safekeeping account and the name of the fund, and none fails on it. "Run now" on such a row sends the id in the field of its kind. |
| FU39 | The lists of bank receipts and of custody movements show "Held for". The words of the method `Interest` and of the reasons `NoFundAccount` and `FundHasUnit` are as written, and the match-by-hand form of a fund's line lists that fund's accounts and the dividends that fund waits for, and nothing else. What it offers depends on the line and on the fund. Kind `Transfer`, fund with no unit: "To an account" and "To a dividend". Kind `Transfer`, fund with a unit: the dividends only, under "The fund has units, so this receipt can be matched to a dividend only." ([fund-dealing.md](../features/fund-dealing.md) R34). Kind `Interest`: the accounts only, with a unit or without one ([managed-funds.md](../features/managed-funds.md) R23). A dividend is listed when it is `Effective`, in the currency of the line, and its item of `fundPayments` for the fund is `Pending` with no receipt ([dividends.md](../features/dividends.md) R49), as "<symbol> · owed <expectedAmount> · ex <exDate>"; with none: "No dividend in <currency> waits for the payment of <fund>." When the amounts differ: "The custodian paid <amount> and the fund is owed <expectedAmount>. Matching books <expectedAmount> on the fund's account." |
| FU40 | The forms of the two reconciliation reports, on the Reports page and in a schedule, offer a fund's account and send the id in the field of its kind; History and a schedule name it. |
| FU41 | The ledger check shows the number of unit registers checked and, with a difference, the section "Unit registers that differ" with its sentence. |
| FU42 | Server part S1 and S2. |

---

## Tests

The portal tests of `src/AdviserPortal` are the executable form of the rows.

| Rows | Where |
| --- | --- |
| FU1, FU2 | `layouts/ShellLayout.test.tsx`, `features/dashboard/DashboardPage.test.tsx`, `app/router.test.tsx` |
| FU3, FU4 | `features/managedFunds/ManagedFundsPage.test.tsx`, `ManagedFundFormPage.test.tsx` |
| FU5–FU10 | `features/managedFunds/ManagedFundPage.test.tsx`, `ManagedFundOverview.test.tsx` |
| FU11–FU14 | `features/managedFunds/FundValuationsTab.test.tsx`, `FundValuationPage.test.tsx` |
| FU15–FU18 | `features/managedFunds/UnitPricesTab.test.tsx`, `UnitSetupPage.test.tsx` |
| FU19–FU25 | `features/managedFunds/UnitPricePage.test.tsx` |
| FU26, FU27 | `features/managedFunds/UnitRegisterTab.test.tsx` |
| FU28, FU29 | `features/managedFunds/FundSettingsTab.test.tsx`, `PricingSettingsFormPage.test.tsx` |
| FU30 | `app/complianceOfficer.test.tsx` |
| FU31, FU32 | `features/managedFunds/managedFundWords.test.ts`, which reads the sources of the feature |
| FU33–FU35 | `features/accounts/FundAccountPage.test.tsx` |
| FU36–FU40 | `features/managedFunds/FundRows.test.tsx`, which opens each page named with a row of a fund, and the tests of `statementLines`, `custodyMovements` and `reports` |
| FU41 | `features/ledgerCheck/LedgerCheckPage.test.tsx` |
| FU42 | `Bff/BffApiTests`; `RichSeed/RichSeedManagedFundChecks`, which `RichSeedWholeRunTests` and `ShowcaseSeed/ShowcaseSeedWholeRunTests` call; `Simulator.Tests/Seeding/SimulatorRichSeedTests` |

The cut touches code that features share (`src/app`, `src/layouts`), so `npm test` runs before each commit of those parts. What the server decides is not proved here: a price, a hold reason, what `allowed` names, who may approve.

The pages are looked at in a browser before the cut lands, at 1280, 800 and 390 pixels, in both themes, with the calls answered from fixtures.

---

## Points confirmed

Confirmed as recommended on 2026-12-27, when this file was accepted.

Each point states the recommendation, which the sections above are written by, and the alternative.

1. **Five portal specs for MF6.** Recommended: three for the Adviser Portal (this file, dealing, charges), one for the Customer Portal and one for the Back Office. The roadmap allows a split, and each is a cut that can be built and looked at by itself. This file is built first; the other two Adviser Portal cuts add a tab each. Alternative: one spec per portal, as AF4 had, which makes this file about twice as long.
2. **A nav group "Managed funds" of its own**, after Custody and before Ledger, with "Funds" here and "Unit dealing" from the cut of dealing. Recommended: a fund is neither a Customer's account nor a setting of the firm, and an Adviser sees the group with the one item of dealing. Alternative: "Funds" in "Firm setup" and "Unit dealing" in "Trading".
3. **One page of a fund with seven tabs.** Recommended: the fund is one subject (PS8), and seven is the limit of PS7. The item after this one that needs a view of a fund (pricing errors, the tax, the limits) then needs the limit raised or a tab merged; that is its question. Alternative: Valuation and Unit prices as one tab, which leaves room for one more.
4. **A page per day** for a fund valuation and for a unit price, each with an address. Recommended: a held price is linked from the notice and from the list, and a day is what a person checks by hand. Alternative: a row that opens in place.
5. **A chart of the newest 100 published prices, from one call.** Recommended: the price history is the first thing a person looks for on a fund, and one page of the read is enough for about five months. Alternative: no chart until MF11 gives the return of a fund.
6. **The three ways out are dialogs on the page of the price, each with its sentences.** Recommended: each cannot be undone, so the dialog says what it fixes. The page shows only what `allowed` names and says why a release is not offered.
7. **The portal does not show the price a stated value would give before it is saved.** Recommended: the server works it out and the page shows it after the save, when the value still waits for the second person. A figure in the dialog would be a second copy of the rounding rule. Alternative: an estimate in the dialog, marked as one.
8. **"Approve" is hidden from the person who stated the value**, with a sentence in its place. Recommended: as every four-eyes page of the portal; the server still decides.
9. **The notice of a held price is the count of the nav item, the Dashboard line and the notice on the fund.** Recommended: no server change, and the people who can settle a price are the ones who see the portal. Alternative: an email to the TenantAdmins when a price is held, which needs a domain event that fund-units R25 does not raise.
10. **The count is worked out from the list of funds.** Recommended: a firm has few funds, and one call of 100 serves it. Alternative: a filter `held=true` on `GET /managed-funds`, which is a server change.
11. **The portal starts no valuation run.** Recommended: after a decision the page says when the next run is. The run is a SystemAdmin's (valuation-run R1), and a TenantAdmin who cannot wait asks the platform team. Alternative: give `valuation-runs.start` to a TenantAdmin for the firm's own Tenant, which changes an accepted rule.
12. **The seven fields of a row of pricing settings are one form in this cut**, the three dealing fields included. Recommended: a body always carries the whole row (fund-units R9; fund-dealing R4), so two forms could not each send half.
13. **A fund account uses the account page, with the fund in the place of the Customer.** Recommended: its holdings, its activity and its valuation are those of a Custodial account, and the orders of a fund are placed with Place order. Alternative: pages of a fund account under `/managed-funds/:id/accounts/:accountId`, which copies four tabs.
14. **"Value and return" is left off a fund account.** Recommended: the return of a fund is the change of its unit price (roadmap Q21), and a return of one of its accounts beside it would be read as that.
15. **`TestSeed` gets no fund.** Recommended: its database is the one the functional tests and a Development start share, its prices end on 2026-03-31, and a fund in it changes the lists and the counts that tests read. A person who wants a fund in Development runs the rich seed. This departs from roadmap P12, which names both seeds. Alternative: a fund with two accounts and no unit holder in `TestSeed`.
16. **The seeded fund has a past, written as rows, and a database that was seeded before gets none.** Recommended: a fund that starts on the run day would show nothing for two days and then a price that never moves, because the seed cannot place the fund's orders after its money has arrived. The past cannot be added to a seeded database: the stored valuations of the unit holders' accounts exist and never change. The showcase gets its fund when its database is seeded again from empty. Alternative: on a top-up run, a second, plain fund that starts on the run day through the commands.
17. **The seed leaves no price held.** Recommended: a held price stops the valuation of every account that holds units, and on a public showcase it would stay until a visitor settles it. The pages of a held price are proved with fixtures. Alternative: a second small fund with one unit holder and a held price.
18. **Five unit holders at scale 1, not twenty.** Recommended: the investor tests of a PIE are read by MF12 and matter from MF9, and twenty unit holders need twenty Customers with a Custodial account in NZD and an approved due diligence record. This departs from roadmap P12; the item that checks the tests enlarges the seed. Alternative: twenty now. [rich-seed-fund-tax.md](../features/rich-seed-fund-tax.md) R4 to R6 enlarges it to twenty-five at every scale (accepted and landed 2027-01-02).

### Found at acceptance

Read from the code on 2026-12-27, before the build. Each changed a sentence above.

- **Units cannot be issued with the source `Seed`, and a register line always names its instruction.** `Transaction.Deal`, `UnitRegisterLine` and the CHECK `CK_UnitRegisterLines_Instruction` refuse both. S2 writes dealt applications and one completed settlement in their place, which is also what a person would find after a real deal. No rule of the Domain and no script changes.
- **`D − 120` can be a Saturday or a Sunday**, which is no pricing day of the starting settings. S2 starts on the next weekday.
- **The close of the seed would refuse over the past of the fund** for a run day from 2 April to 29 July. S2 says the order.
- **No account of the seed is free to hold units.** Every Custodial account but the first follows a portfolio, and the first holds the requests of R24. S2 opens six of its own. With a small scale one Customer may have two of them, so the third of point 18 is of an account.
- **Place order has no select of an account**, and the Trade settlements list no account name (FU37, FU38).

### Found while writing

- **One row of a fund broke a page before this cut.** The portal has no error boundary, and the Trade settlements pages, the six pages of the two reconciliations and the forms of the two reconciliation reports read a field of `clientMoneyAccount` or `safekeepingAccount`, which is `null` on a row of a fund. Read from the code; the failing tests of FU38 reproduced it. FU38 and FU40 are the fix, and they were built before the rich seed got its fund.
- **Other pages link to `/customers/null`** for a fund account, or ask for a Customer with the id `null`: the account page, the Transactions list and the legs of a Transaction, Place order, the Orders list and the page of an order (FU33, FU36).
- **The ledger check page cannot say what differs.** With a difference of a unit register and nothing else, `agrees` is `false` and the page names no cause (fund-units §11). FU41.
- **The Adviser Portal has no page of an Instrument.** A unit is shown where an Instrument is listed, in the selects of the forms. A form that names a unit gets the refusal of fund-units R6 as it gets any 400. The pages of the catalog are the Back Office's.
- **A TenantAdmin cannot start the run that follows a decision.** Point 11.
- **Seven tabs is the limit.** Point 3.
- **The seeded past has no money between the two pools.** The seed writes the units and the fund's cash as rows and no bank line (S2, step 8), so the bank reconciliations of the seed differ by it from the first day, as they differ by the history of the Custodial accounts today.
- **A fund account still gets the read of its performance** on the server (managed-funds R14). The portal does not call it.

### Found while building

- **A page keeps to what the server takes.** After a 409 on the details of a fund the form starts again from the fund as it is now. The form of a settings row, or of the units, opened on a fund that is Closed, or that has or lacks a unit, goes back to its tab.
- **"What comes next" is not shown for a Closed fund**, and "Day before" is not shown on the start day. A list with a filter that finds nothing says "No day matches these filters." or "No pricing day matches these filters."
- **The Dashboard line is left out while no price is held** and reads "Not loaded" when its call failed, as the other lines do.
- **The link to `/ledger-check` in a hold reason is for a TenantAdmin only**: the page is not a ComplianceOfficer's.
- **The list of unit prices has a column "Why it was held".** There `PriceMove` reads "The price moved more than the limit.", because the list item has no limit; the page of the price names both figures.
- **The page of a settlement of a fund's trades says "Bank account"** where that of a Customer's trades says "Trust account". The overviews of the reconciliations are put in the order of the pools by the portal. The history and a schedule name a fund's account only.
- **A fund's bank receipt offers less.** The match-by-hand form lists the Open accounts of that fund in the currency and the dividends which that fund waits for (FU39), and no customer and no migration batch. A line matched with the method `Interest` has no "Undo match".
- **FU36 holds for the list of adjustment requests too.** Withdraw, Transfer, Transfer securities and the closure page, opened by address on a fund account, say that the page is for the account of a Customer and send no read.
- **The table of pricing settings wraps its words, so that "Edit" and "Remove" stay in view at 1280 pixels.** At 800 and 390 pixels a table scrolls sideways in its card, as every table of the portal.

---

## Still open

- The pages of the items after MF6 are portal specs of their own. The limits (MF12) are [adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) (accepted and landed 2027-01-01). The tax of the unit holders is [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md), the statements of a tax year are [adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md) (both accepted and landed 2027-01-01), and the returns and the fund update are [adviser-portal-fund-update.md](adviser-portal-fund-update.md) (accepted and landed 2027-01-01). The pricing errors are [adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) (accepted and landed 2026-12-29) and the income of the fund is [adviser-portal-fund-income.md](adviser-portal-fund-income.md) (accepted and landed 2027-01-01), which meets point 3 with a page of its own.
- An email or another message outside the portal about a held price (point 9).
- A filter on the list of funds for a held price (point 10).
- A way for a firm to start its own valuation run (point 11).
- A fund in a database that was seeded before (point 16). Twenty unit holders in the seed (point 18) are decided by [rich-seed-fund-tax.md](../features/rich-seed-fund-tax.md) (accepted and landed 2027-01-02).
- A page of an Instrument in the Adviser Portal, for the tax attributes and the asset categories of a unit (fund-units R5). They are written through the API today.

---

## Changes to other docs

Made when this file was accepted (2026-12-27). The rows of the landing are made with the code.

| Doc | Change |
| --- | --- |
| [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) | "Groups": the group "Managed funds" (`managed-funds`) after Custody, with the item Funds and its count; the numbers of groups and items of each role. "Counts": the count of Funds. History row |
| [adviser-portal-page-structure.md](adviser-portal-page-structure.md) | Routes: the routes of this file. A new rule for the page of a fund and its tabs. PS9 to PS15: a fund account. History row |
| [adviser-portal-dashboard-work-first.md](adviser-portal-dashboard-work-first.md) | The line "Unit prices held". History row |
| [adviser-portal-ledger-check.md](adviser-portal-ledger-check.md) | The unit registers checked and the section of the differences. History row |
| [adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) | A fund account for the role. History row |
| [adviser-portal-place-order.md](adviser-portal-place-order.md), [adviser-portal-reports.md](adviser-portal-reports.md) | A fund account in the select of Place order; a fund's account in the forms of the two reconciliation reports. History rows |
| [adviser-portal.md](adviser-portal.md) | Routes: the routes of this file. The rows of the Transactions list, the Orders pages, the entitlements, the bank and custodian pages: a row of a fund |
| [adviser-portal-page-pass.md](adviser-portal-page-pass.md) | "Tones": a held price |
| [README.md](README.md) | The row of this file |
| [features/bff-adviser-portal.md](../features/bff-adviser-portal.md) | §8.3: the prefix `/managed-funds` (S1). History row |
| [features/managed-funds.md](../features/managed-funds.md), [features/fund-valuation.md](../features/fund-valuation.md), [features/fund-units.md](../features/fund-units.md) | §8 and §9: the pages are this file, and the prefix is added. §9.1: the rich seed. History rows |
| [features/rich-demo-seed.md](../features/rich-demo-seed.md) | A new rule for the managed fund (S2), its row in §9, and R27 and R29: the four standing accounts stay empty. History row |
| [features/rich-seed-outside-development.md](../features/rich-seed-outside-development.md) | R19: the four standing accounts. History row |
| [deployment.md](../deployment.md) | The four standing accounts of the simulator in `compose.yml` |
| [features/compliance-role.md](../features/compliance-role.md) | R23: the routes under `/managed-funds` and the nav group for the role. History row |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | §9 step 6 and MF6: accepted. P12: the seeds as points 15 to 18 decide them |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

What changed in this file after it was written. The text of each change is in git.

| Date | Change |
| --- | --- |
| 2026-12-27 | Written, for review. Eighteen points wait for confirmation |
| 2026-12-27 | Accepted. The eighteen points confirmed as recommended; "Changes to other docs" made. "Found at acceptance" added: S2 writes dealt applications and a completed settlement, its start day, the order of the close and the runs, the accounts of the unit holders; FU37 and FU38 as the pages are. Not landed |
| 2026-12-27 | Landed. "Found while building" added; "Tests" names where the tests are. The words of a last price with no record, and which side of the seed checks the four accounts, corrected |
| 2026-12-29 | [adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) accepted: the links and the column of the tab Unit prices, the section Pricing error of a unit price, the sentence on Overview and on the list, the nine fields of a row of pricing settings, two kinds of line, the register line of a compensation, and the Dashboard line "Pricing errors". Landed 2026-12-29 |
| 2027-01-01 | [adviser-portal-fund-income.md](adviser-portal-fund-income.md) accepted: the section "Tax, fund update and limits" on Overview with its row Tax, the link to the income of the day on a fund valuation, the current nav item on the tax of a fund, and "Still open". Landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) accepted: two kinds of line on a fund valuation (FU13), two reasons of a register line (FU27), and "Still open". Landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-update.md](adviser-portal-fund-update.md) accepted: the row Fund updates on Overview, the link to the returns on the tab Unit prices, the current nav item on the fund updates of a fund, and "Still open". Landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) accepted: the row Limits on Overview, the current nav item on the limits of a fund (FU1), and "Still open". Landed 2027-01-01 |
| 2027-01-02 | [rich-seed-fund-tax.md](../features/rich-seed-fund-tax.md) accepted: S2, a pointer for the twenty accounts, the tax settings and the runs; point 18 and "Still open", the twenty unit holders. Landed 2027-01-02 |
| 2027-01-02 | FU39: the match-by-hand form of a fund's line offers the dividends that the fund waits for, and no account of a fund with units except for the bank's interest. Found in a review of the managed fund: the receipt of a dividend entered by hand could not be matched on any page |
| 2027-01-03 | FU16, FU29: a number field of the settings that is empty or holds something that is not a number is refused on the page. Found in a review of the managed fund: an empty field, `1,000` or `10%` was sent as `null`, and the row was saved with the starting value |
