---
title: "Adviser Portal — Managed funds: the returns of a fund and the fund update"
status: accepted
language: en
created: 2026-12-29
updated: 2027-01-01
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal.md
  - adviser-portal-managed-funds.md
  - adviser-portal-fund-dealing.md
  - adviser-portal-fund-charges.md
  - adviser-portal-fund-pricing-errors.md
  - adviser-portal-fund-income.md
  - adviser-portal-fund-limits.md
  - adviser-portal-page-structure.md
  - adviser-portal-nav-groups.md
  - adviser-portal-reports.md
  - adviser-portal-chart-look.md
  - adviser-portal-compliance-officer-accounts.md
  - ../roadmaps/managed-fund-roadmap.md
  - ../features/fund-update.md
  - ../features/fund-limits.md
  - ../features/fund-dealing.md
  - ../features/fund-pricing-errors.md
  - ../features/managed-funds.md
  - ../features/reports.md
  - ../features/portfolio-purpose.md
  - ../features/compliance-role.md
  - ../features/rich-seed-fund-tax.md
  - ../customer-portal/customer-portal-fund-tax.md
  - ../backoffice/back-office-fund-tax.md
  - ../glossary.md
---

# Adviser Portal — Managed funds: the returns of a fund and the fund update

Portal cut for the return of a managed fund and for its fund update. It is the fifth of the nine specs of §9.1 of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md), the pages that the order still owes, and it draws the item **MF11**. It consumes [features/fund-update.md](../features/fund-update.md), accepted and landed on 2026-12-29, and of [features/fund-limits.md](../features/fund-limits.md) only R5: the range on a row of a target investment mix. Backend contracts live in those Feature Specs. This file owns the page scope, the field bindings, the words and the acceptance rows `UP` in the Adviser Portal.

It adds the nav item **Fund updates** with its page; the page **the fund updates of a fund**, with the tabs Quarter ends, Returns, Texts and Target mix; the page of one quarter end, with the fund update figures, what a document would lack, "Make the Fund Update", the release, its replacement and its withdrawal; the form of the fund update settings; the form of a target investment mix, with the range of each row; the form of the Fund Update on the Reports page; and the released fund updates as an Adviser reads them, under the nav item, in the forms of an application and a redemption and beside a holding of units.

It needs **no server change**. Its routes are under `/managed-funds`, `/reports` and `/dealing-funds`, which the allow-list of this portal's BFF has today (`src/BffAdviserPortal/ApiProxy.cs`; fund-update §8).

**Status is `accepted`** (2027-01-01), landed 2027-01-01. Its twelve points were confirmed as recommended ("Points confirmed"). What building it found is in "Found while building". It is built after [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md), [adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md) and [adviser-portal-fund-income.md](adviser-portal-fund-income.md), which have landed: the last added the section "Tax, fund update and limits" to the tab Overview of a fund and the rule of the current nav item, and this file adds its row to each. [adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) is built after this file.

Nothing on a page of this cut says that a fund is a registered scheme, that a document the platform makes is the fund update that the Financial Markets Conduct Regulations 2014 ask of a manager, that a figure is worked out as an applicable framework asks, that a risk category is right, or that the firm made anything publicly available (fund-update, intro; roadmap P9). A page says what the platform worked out, what a person wrote or stated, and what a person released. A page works out no figure: every figure shown is a field of a read.

Backend prerequisites (landed):

- The routes of fund-update §8 under `/managed-funds`, and the two under `/dealing-funds` (R42, R43).
- `targetInvestmentMix` and `latestFundUpdate` on the item of a managed fund, also as a list item (fund-update R46), and `latestFundUpdate` on an item of `GET /dealing-funds` (R42).
- `min` and `max` on a row of a target investment mix, in the reads and in the bodies (fund-limits R5, §8.1).
- The catalog report `fund-update`, scope `Tenant`, by request only (fund-update R31, R32).

The seed is [features/rich-seed-fund-tax.md](../features/rich-seed-fund-tax.md). The pages are proved with fixtures.

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- The nav item **Fund updates** (`/fund-updates`), fourth in the nav group Managed funds, with no count, and its page.
- The page **the fund updates of a fund** (`/managed-funds/:id/fund-updates`), with a header of its own and four tabs.
- The tab **Quarter ends**, and the page of one quarter end: the figures, what is missing, the document, the release, and the history of the releases.
- The tab **Returns**: the return of the fund over a period, before tax and after tax.
- The tab **Texts**: the fund update settings and their form.
- The tab **Target mix**: the rows, the form of a mix with its ranges, the change and the removal of a pending mix.
- The form of the Fund Update on the Reports page.
- The released fund updates of a fund (`/fund-updates/:managedFundId`), for an Adviser, a TenantAdmin and a ComplianceOfficer; the latest one in the forms of an application and a redemption, and on a holding of units.
- On the tab Overview of a fund: the row Fund updates of the section "Tax, fund update and limits". On the tab Unit prices: a link to the returns.
- A ComplianceOfficer reads every page of this cut and sees no action.

**Out**

- The checks of the limits and the limit breaches: [adviser-portal-fund-limits.md](adviser-portal-fund-limits.md). It shows the ranges beside what was measured, links to the tab Target mix of this file, and adds no second form (shared decision D3).
- What a Customer reads: [customer-portal-fund-tax.md](../customer-portal/customer-portal-fund-tax.md). What a SystemAdmin reads: [back-office-fund-tax.md](../backoffice/back-office-fund-tax.md).
- A market index, and a risk indicator filled with one (fund-update R28; [future-plans.md](../future-plans.md) §16).
- A schedule, a batch or an automatic making of the Fund Update. A person asks for it (fund-update R30, R31).
- A message to anybody when a fund update is released or withdrawn. The platform sends nothing (fund-update R40).
- A count of working days, and a due day of a fund update (fund-update R34).
- A drawing of the pie, the risk scale or the annual return graph on a page. The PDF draws them (point 7).
- An eighth tab on the page of a fund (page structure PS37; shared decision D1).
- An Adviser on any page under `/managed-funds`.

---

## Routes

Routes in **bold** are new.

| Path | Who | Notes |
| --- | --- | --- |
| **`/fund-updates`** | TenantAdmin, Adviser, ComplianceOfficer | The nav item. The funds of the firm and their fund updates |
| **`/fund-updates/:managedFundId`** | TenantAdmin, Adviser, ComplianceOfficer | The released fund updates of one fund, as an Adviser and a Customer read them |
| **`/managed-funds/:id/fund-updates`** | TenantAdmin, ComplianceOfficer | The fund updates of a fund, tab Quarter ends |
| **`/managed-funds/:id/fund-updates/:quarterEnd`** | TenantAdmin, ComplianceOfficer | The page of one quarter end, under the tab Quarter ends. `:quarterEnd` is a day, `2028-03-31` |
| **`/managed-funds/:id/fund-updates/returns`** | TenantAdmin, ComplianceOfficer | Tab Returns. `?from=&to=` |
| **`/managed-funds/:id/fund-updates/texts`** | TenantAdmin, ComplianceOfficer | Tab Texts |
| **`/managed-funds/:id/fund-updates/texts/edit`** | TenantAdmin | The form of the fund update settings |
| **`/managed-funds/:id/fund-updates/target-mix`** | TenantAdmin, ComplianceOfficer | Tab Target mix |
| **`/managed-funds/:id/fund-updates/target-mix/new`**, **`…/target-mix/:mixId/edit`** | TenantAdmin | The form of a target investment mix |
| `/managed-funds/:id`, `/managed-funds/:id/unit-prices` | as they are | The row Fund updates on Overview; the link to the returns |
| `/reports` | as today | The form of the Fund Update |
| `/accounts/:id/apply`, `/accounts/:id/redeem`, `/accounts/:id/holdings` | as today | The latest fund update of a fund |

- The page under `/managed-funds/:id/fund-updates` is a page of its own by page structure PS1 to PS8: its own header and its own page tabs, the first tab at the address of the page. It is not under the header and the seven tabs of the page of a fund (PS37). The page of a quarter end and the three forms stand under their tab and keep the header and the tabs. A path under `…/fund-updates/` that is none of `returns`, `texts` and `target-mix` is read as a quarter end.
- On `/fund-updates` and under it, and on `/managed-funds/:id/fund-updates` and under it, the current nav item is **Fund updates**, and Funds is not current ("The nav item").
- An Adviser who opens a route under `/managed-funds` sees `/forbidden`, as today. `/fund-updates` and the paths under it are added to the paths a sign-in may return to; the paths under `/managed-funds` are among them already.
- "May write" in this file means a TenantAdmin. A ComplianceOfficer reads.

---

## Calls

`F` stands for `/managed-funds/{id}`, and `D` for `/dealing-funds/{managedFundId}`.

| Call | When | Notes |
| --- | --- | --- |
| `GET /managed-funds?page=&pageSize=20`, with `enabledOnly=true` unless "Show closed funds" is ticked | The page `/fund-updates`, for a TenantAdmin and a ComplianceOfficer | The one call of the page: the list item has `latestFundUpdate` and `targetInvestmentMix` |
| `GET /dealing-funds?pageSize=100` | The page `/fund-updates` for an Adviser; the name of the fund on `/fund-updates/:managedFundId`; the two forms; the tab Holdings | The forms send it today. The tab Holdings sends it for more readers than today ("Pages that exist") |
| `GET D/fund-updates?page=&pageSize=20` | The page `/fund-updates/:managedFundId` | |
| `GET D/fund-updates/{quarterEnd}/download` | Every download of a released fund update, for every role | |
| `GET F` | The header of the fund updates page, on every tab; the forms | |
| `GET F/fund-updates?page=&pageSize=20` | Tab Quarter ends | |
| `GET F/fund-updates/{quarterEnd}` | The page of a quarter end | Read again after every write of that page |
| `GET /reports?scope=Tenant` | The page of a quarter end, for a TenantAdmin | The id of the report whose `code` is `fund-update` |
| `POST /reports/request` | "Make the Fund Update"; "Generate now" on the Reports page | `{ reportId, parameters: { managedFundId, quarterEnd } }` |
| `GET /reports/executions/{id}` | The document just asked for | Every 2 seconds, as [adviser-portal-reports.md](adviser-portal-reports.md) "Polling" |
| `GET /reports/executions?scope=Tenant&reportId=&page=1&pageSize=100` | The page of a quarter end, for a TenantAdmin | The documents made; the page keeps those of this fund and this quarter end (point 4) |
| `GET /reports/executions/{id}/download` | "Download" of a document made, for a TenantAdmin | |
| `POST F/fund-updates/{quarterEnd}/release` | "Release", "Release in its place" | `{ executionId }` |
| `POST F/fund-updates/{quarterEnd}/withdraw` | "Withdraw" | `{ reason }` |
| `GET F/returns?from=&to=` | Tab Returns | Each parameter only when it is set |
| `GET F/fund-update-settings`, `PUT F/fund-update-settings` | Tab Texts; the form | |
| `GET F/target-investment-mixes?pageSize=100`, `GET …/{mixId}` | Tab Target mix; the edit form | |
| `POST F/target-investment-mixes`, `PUT …/{mixId}`, `DELETE …/{mixId}` | The form of a mix; "Remove" | The `PUT` with `rowVersion`; the `DELETE` with no body |
| `GET /managed-funds?pageSize=100`, `GET F/fund-updates?pageSize=100` | The form of the Fund Update on the Reports page | The funds, and the quarter ends of the fund chosen |

No call under `/managed-funds` or `/reports/executions` is sent for an Adviser. No call under `/reports` is sent for a ComplianceOfficer on a page of this cut: the role does not hold `reports.tenant.read` (fund-update R1).

---

## Dates, amounts and words

- Every day of a fund is a UTC date, shown as the server sent it. A quarter end is shown as its day, `2028-03-31`. The page `/fund-updates` and the header of the fund updates page each say once: "Every date on this page is a UTC date." A time (`releasedAt`, `replacedAt`, `withdrawn.at`, `updatedAt`, `created`) is shown as the portal shows any instant.
- A percentage of the figures of a quarter is shown with 2 decimals, and a return of the tab Returns with 4, each with "%" and with a minus below 0: the decimals of the read. `unitsAtEnd` and `accruedTax` are shown with 12 decimals. An amount is shown in the base currency with its decimal places; `totalValue` with none; `managementFee` and `expenses` of the fund charges with 8. A target and the two ends of a range are whole numbers, shown with "%". A unit price is shown as on the pages of a fund.
- The portal adds, divides and rounds nothing. Two things are not figures: the width of a share bar, which is drawn from the `percent` beside it, and the sum of the targets that a person types into the form of a mix ("The form of a mix").
- The words are those of the glossary: **fund return**, **model unit holder**, **fund update figures**, **fund update settings**, **target investment mix**, **risk indicator**, **Fund Update** for the report and its PDF, **released fund update**. A page says "document" for one PDF of the Fund Update, and "fund update of the quarter" only for a released one.

| Value | Shown as |
| --- | --- |
| A quarter end with `ready` `true`, `false` | "Ready", "Not ready" |
| `notReady` `NoPrice` | "The fund has no unit price on or before this day." |
| `notReady` `NotDealt` | "The dealing of the fund is not done through this day yet." |
| `notReady` `NotAttributed` | "The income of the fund is not attributed through this day yet." |
| `status` of a return: `Ok`, `NoPrice` | The figures; "This fund has no return yet: it has no unit price, or it is not dealt through a day after its first price day." |
| After tax `Ok` | The figure |
| After tax `NoTaxSettings` | "Not worked out: the fund has no tax settings for this period." |
| After tax `NotAttributed` | "Not worked out yet: the income of the fund is not attributed through the end of the period." |
| A return that is `null` in `returns.pastYear` | "Not applicable: the fund has not existed for the whole year." |
| A percentage of the fund charges that is `null`; `marketIndex` | "Not available"; "Not available: the platform holds no market index." |
| Status of a pricing error beside a return: `Approved`, `Applied`, `NotMaterial` | "approved, waits for the valuation run", "applied", "not material": the words of [adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) |
| Asset category | The nine labels the portal has (`features/portfolios/assetCategories.ts`), and "Unknown" |
| `type` of an asset | The label of its category; `DiversifiedFund` "Interest in a diversified fund"; `Unknown` "Unknown" |
| `riskIndicator.basis` `FundReturns` | "From the weekly returns of the five years to <to>." |
| `riskIndicator.basis` `FundReturnsShort` | "From <weeks> weekly returns, <from> to <to>: fewer than five years. No market index return fills the rest." |
| `riskIndicator.basis` `NotAvailable` | "Not worked out: the fund has <weeks> weekly returns, fewer than 52." |
| State of a mix: `InEffect`, `Pending` | "In effect", "Not yet in effect" |
| Status of a document (an execution): `Queued`, `Running`, `Succeeded`, `Failed` | The status badge of the Reports page |
| A release with `current` `true` | "Current" |
| A release with `replacedAt` | "Replaced <replacedAt>" |
| A release with `withdrawn` | "Withdrawn <withdrawn.at> by <withdrawn.by.name>: <withdrawn.reason>" |

The codes of `notes`, each as one line of the list "Notes the document carries". The document prints the full sentence of each, with the name of the firm (fund-update R29); the page does not copy it (point 8).

| Code | Shown as |
| --- | --- |
| `ReturnsFromUnitPrices` | "Returns are worked out from the published unit prices." |
| `NoMarketIndex` | "No market index return is shown." |
| `TaxFrom` | "The fund's tax settings hold from <multiRatePieFrom>. Returns after tax count no tax before that day." |
| `TaxTo` | "The fund's tax settings end on <multiRatePieTo>. Returns after tax count no tax after that day." |
| `NoTax` | "The fund has no tax settings. No return after tax is worked out." |
| `TaxIncomplete` | "The income of some days could not be worked out in full. The tax in the returns after tax leaves out what was missing." |
| `PricingError` | "A pricing error is recorded for a unit price that the figures read. The returns use the published price." Shown once, however often the code is in the list |
| `ValueIncomplete` | "Some assets of the fund could not be valued on <quarterEnd>. The total value, the mix and the largest assets leave them out." |
| `ChargesEstimated` | "The fund charges are an estimate: the fund has not existed for a whole year to 31 March." |
| `ChargesIncomplete` | "On some days of the period the value of the fund left an asset out." |
| `ChargesOfUnderlyingFunds` | "The fund charges leave out the charges inside a fund that this fund invests in." |
| `RiskShortHistory` | "The risk indicator rests on fewer than five years of returns." |
| `RiskNotAvailable` | "No risk indicator is worked out: the fund has less than one year of weekly returns." |
| `RiskStated` | "Your firm states the risk category itself." |
| `MixUnknown` | "\"Unknown\" is an asset that nobody has put into an asset category." |
| `MixOther` | "The document says what \"Other\" is." |
| `Country` | "The country of an asset is where its issuer is resident for tax, as your firm recorded it." |

`<multiRatePieFrom>` and `<multiRatePieTo>` are fields of the fund item, which the header reads. A code that the portal does not know is shown as it was sent.

The codes of `missing`, each with a link to where it is written:

| Code | Shown as | Link |
| --- | --- | --- |
| `SchemeName` | "The name of the scheme" | Tab Texts |
| `Description` | "The description of the fund" | Tab Texts |
| `RiskProfileUrl` | "The address where a person works out a risk profile" | Tab Texts |
| `OfferRegisterUrl` | "The address of the offer register" | Tab Texts |
| `KeyPersonnel` | "Key personnel: nobody was in a position on <quarterEnd>" | Tab Texts |
| `TargetMix` | "The target investment mix of <quarterEnd>" | Tab Target mix |

Nothing of this cut waits for a person, so no page of it has the tone of something that waits, but the one sentence of a held price on the tab Quarter ends.

---

## The nav item

The nav group **Managed funds** gains the item **Fund updates** (`/fund-updates`), fourth after Funds, Unit dealing and Fund tax, for a TenantAdmin, an Adviser and a ComplianceOfficer, with an icon that no other item has. It has no count: nothing of a fund update waits for a person.

- With it a TenantAdmin sees nine groups and 36 items, and 33 in a Tenant that reserves compliance. An Adviser sees eight groups and 20 items, and in "Managed funds" Unit dealing and Fund updates. A ComplianceOfficer sees five groups and 14 items. The numbers take [adviser-portal-fund-income.md](adviser-portal-fund-income.md) as landed, with its item Fund tax for a TenantAdmin and a ComplianceOfficer; [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) holds the numbers of the cuts that have landed.
- **The current item.** Fund updates is current on `/fund-updates` and every path under it, and on `/managed-funds/:id/fund-updates` and every path under it. Funds is not current on those paths, although they start with its route. It is the rule of [adviser-portal-fund-income.md](adviser-portal-fund-income.md) for `/managed-funds/:id/tax`: a path `/managed-funds/:id/<subject>` and under it marks the item of that subject.

---

## The page Fund updates

`/fund-updates`. The title "Fund updates", and the sentence of the UTC date. What it lists depends on the role, because an Adviser reads no route under `/managed-funds`.

**For a TenantAdmin and a ComplianceOfficer**, a table from the list call, in the order of the read:

| Column | Shows |
| --- | --- |
| Fund | `name`, a link to `/managed-funds/:id/fund-updates` |
| Unit | `unit.symbol`, or "No unit" |
| Status | The status of the fund |
| Latest released fund update | `latestFundUpdate`, or "None released" |
| Target mix | "Stated" when `targetInvestmentMix` is not `null`, else "Not stated" |
| Dealt through | `unit.dealtThrough`; "Not dealt yet" for a unit with none; empty for a fund with no unit |

A checkbox "Show closed funds", off to start, and a pager, as on the list of the funds. With no fund: "Your firm has no managed fund." The page has no action and no form, lists every fund, and does not redirect when the firm has one fund.

**For an Adviser**, a table from `GET /dealing-funds?pageSize=100`, by name: Fund ("<name> (<symbol>)", a link to `/fund-updates/:managedFundId`) and Latest fund update (`latestFundUpdate` with "Download", or "None released"). Over it: "The fund updates that your firm released for its managed funds. A fund update is about a fund, not about a customer." With no fund: "Your firm has no managed fund that takes instructions."

### The released fund updates of a fund

`/fund-updates/:managedFundId`, for the three roles alike. The title "Fund updates of <name> (<symbol>)", from the entry of the fund in `GET /dealing-funds`; a fund that the read leaves out, a Closed one, has the title "Fund updates". A table from `GET D/fund-updates`, the latest quarter end first: Quarter end, Released (`releasedAt`), and "Download". A pager. With none: "No fund update of this fund is released." A 404 shows "Not found".

- Under the title: "Your firm released these documents. Every adviser and every customer of your firm who is signed in reads the same ones."
- "Download" reads `GET D/fund-updates/{quarterEnd}/download` and saves the file as `fund-update-<symbol>-<quarterEnd>.pdf`, the symbol without any character that is no letter and no digit. When the server refuses: "Download not available.", and the list is read again.
- For a TenantAdmin and a ComplianceOfficer: the link "Quarter ends and figures" to `/managed-funds/:managedFundId/fund-updates`. Every reader has the link "All funds" to `/fund-updates`.
- The page shows no figure, no execution and no person: the read gives none (fund-update R42).

---

## The fund updates of a fund

`/managed-funds/:id/fund-updates` and the routes under it.

### The header

On every tab: the title "Fund updates of <name>"; a line with the base currency, the status of the fund, and the unit (`unit.symbol`, or "No unit"); the link "The fund" to `/managed-funds/:id`; and "Every date on this page is a UTC date." The header has no action: "Edit", "Close" and "Reopen" are on the page of the fund. A fund that is not found shows "Not found". The header reads the fund once and gives it to the tab under it (PS5).

The tabs, in this order: **Quarter ends** (`…/fund-updates`), **Returns** (`…/fund-updates/returns`), **Texts** (`…/fund-updates/texts`), **Target mix** (`…/fund-updates/target-mix`). All four are shown for every fund and for both roles.

### Quarter ends

For a fund with no unit: "This fund has no unit, so it has no quarter end."

For a fund with a unit, a table from `GET F/fund-updates`, the latest first: Quarter end (a link to its page); Figures ("Ready", or "Not ready" with the sentence of `notReady`); Released ("<release.releasedAt> by <release.releasedBy.name>", or "Not released"). A pager. With no row: "No quarter of this fund has ended yet."

- Over the table: "A quarter end is ready when the fund is dealt through it and, for a fund with tax settings, its income is attributed through it: on the second day after it at the earliest. The platform makes no document by itself."
- While a row is `NotDealt` and `unit.heldDate` of the fund is not `null`, in the tone of something that waits: "The unit price of <heldDate> is held, so the fund is not dealt after that day." with the link "Open the price of <heldDate>" to `/managed-funds/:id/unit-prices/<heldDate>`.
- The link "As advisers and customers read them" opens `/fund-updates/:id`. It is shown for an Open fund with a unit.

### Returns

`…/fund-updates/returns`. For a fund with no unit: "This fund has no unit, so it has no return."

- **The period.** Two date inputs, From and To, both optional, kept in the address, and "Show". To offers no day after `unit.dealtThrough`. Under them: "With no dates: from the day after the first price day to the last day the fund is dealt for." A 400 is shown at its field, in the server's words, and no figure is shown: From after To, a period of more than 3,660 days (`errors.From`); To after the last day the fund is dealt for, or on or before the first price day (`errors.To`).
- With `status` `NoPrice`: its sentence, and "First price day <firstPriceDay>" and "Dealt through <dealtThrough>" for each that is not `null`.
- With `status` `Ok`, a grid: Period ("<from> to <to>, <dayCount> days"); Opening price ("<opening.price> <currency>, the price of <opening.date>"); Closing price ("<closing.price> <currency>, the price of <closing.date>"). Each date is a link to the unit price of that day. Under the grid: "A return reads published unit prices only. For a day with no price it reads the last price published before that day."
- **Before tax.** `beforeTax.returnPercent`, and "<annualisedPercent>% a year" when it is not `null`. Under it: "The change of the unit price. It is after every fund charge and before the tax of every unit holder."
- **After tax**, by `afterTax.status`. `Ok`: `returnPercent`, and "<annualisedPercent>% a year" when not `null`; "Tax is counted from <taxFrom>."; when `incompleteDays` is above 0, "The income of <incompleteDays> day(s) could not be worked out in full, so the tax counted is too low."; and the model unit holder: "Worked out for a model unit holder: one unit held from the start of the period and taxed at 28%. It is nobody on the unit register, and no customer need have this return. At the end of the period the holder has <unitsAtEnd> units, and <accruedTax> <currency> of tax that is not taken as units yet." `NoTaxSettings` and `NotAttributed`: the words of "Dates, amounts and words", and no figure.
- **Pricing errors**, when `pricingErrors` is not empty, one sentence each: "The unit price of <date> was <publishedPrice>. A pricing error is recorded for that day, <status in words>: the correct price was <correctPrice> (<errorPercent>%). The return uses the published price." The date is a link to the unit price of that day. Where [adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) has landed, the sentence ends with the link "Pricing errors" to the list of the fund's pricing errors (`/managed-funds/:id/pricing-errors`): the page of a unit price names an error that is approved or applied, and not one that is not material.
- The tab draws no chart: the read gives one return, not a series. The chart of the unit price is on the tab Unit prices of the fund.

### Texts

`…/fund-updates/texts`. The fund update settings, from `GET F/fund-update-settings`, for a fund with or without a unit.

- Over them: "These are your firm's own texts and statements. The platform prints them in a Fund Update and checks only their shape. They are not dated: a document prints them as they are when it is made, and a document that is made keeps what it printed."
- With `rowVersion` `null`: "Nothing is written yet. A document prints \"Not stated\" where a text is missing."
- A grid: Scheme (`schemeName`); Description; Risk profile address (`riskProfileUrl`); Offer register address (`offerRegisterUrl`); Currency hedging; Notes of your firm (`notes`). A text that is `null` reads "Not stated", and Currency hedging and Notes read "None".
- **Key personnel**, a table in the order of the read: Name, Position, In the position since (`positionSince`), Previous or other position ("<title>, <organisation>, <months> months", with "previous" or "held now" by `current`; "None" for `null`). With none: "No person is named." Under it: "A document works out the time in the position for its quarter end, and leaves out a person whose day is after that quarter end."
- **Risk category stated by your firm**: "Category <statedRiskCategory.category>: <statedRiskCategory.basis>", with "A document prints this category in the place of the one the platform works out, for every quarter end."; or "None. A document prints the category the platform works out from the fund's weekly returns."
- **Statement about the Act**: with `preparedUnderActStated` `true`, "Your firm states that it prepares the fund updates of this fund in accordance with the Financial Markets Conduct Act 2013. A document prints that sentence."; else "Not stated. A document leaves the sentence about the Act out."
- "Last written by <updatedBy.name>, <updatedAt>", when there is a record.
- For a TenantAdmin of an Open fund: "Edit", or "Write the texts" while `rowVersion` is `null`.

**The form** (`…/texts/edit`). Every field of the record, sent whole by `PUT F/fund-update-settings`.

| Field | Control and limit | Under it |
| --- | --- | --- |
| Scheme | Text, at most 200 characters | "The name of the scheme the fund belongs to, as your firm's governing document names it." |
| Description | Text area, at most 1,000 | "A brief description of the fund and its investment objective." |
| Risk profile address | An `https` address, at most 300 | "Where a person can work out their attitude to risk." |
| Offer register address | An `https` address, at most 300 | "The address of the fund's entry in the offer register." |
| Currency hedging | Text area, at most 500 | "Printed only when you write it." |
| Notes of your firm | Text area, at most 2,000 | "Printed after the notes that the platform adds." |
| Key personnel | 0 to 5 people. Each: Name and Position (1 to 200 characters each); In the position since (a date, not after today); and "Previous or other position": "None", or Title and Organisation (1 to 200 each), Months (a whole number, 0 to 1,200) and a choice "A previous position" or "Another position held now" | "The people with the most impact on the investment decisions of the fund, as your firm judges it. They are printed in this order." |
| Risk category | A checkbox "Our firm states the risk category itself"; when ticked, Category (1 to 7) and "What it rests on" (1 to 1,000 characters, required) | "A document then prints this category in the place of the one the platform works out, with your text as its note. It holds for every quarter end, also a past one, until you remove it here." |
| Statement about the Act | A checkbox "Our firm states that it prepares the fund updates of this fund in accordance with the Financial Markets Conduct Act 2013" | "With this ticked, each document says so in your firm's name. Without it, that sentence is left out. It is your firm's statement; the platform does not check it." |

- "Add a person" is not shown with five people. Each person has "Remove", "Move up" and "Move down".
- An empty text is sent as `null`. With the checkbox of the risk category off, `statedRiskCategory` is `null`; with "None", `otherPosition` is `null`; `current` is `false` for a previous position.
- `rowVersion` is the one that was read. For a fund with no record (`rowVersion` `null`) the body carries no `rowVersion`.
- After a 204 the tab Texts is opened. A 400 is shown at its field (`errors.KeyPersonnel` over the people); one under the empty key (`The fund is closed.`) or at `RowVersion` over the button, and the settings are read again. After a 409 `stale_row_version`: "Another person wrote the texts. They are shown as they are now.", and the form starts again from the read.
- The form opened on a Closed fund goes to the tab.

### Target mix

`…/fund-updates/target-mix`. The target investment mixes of the fund, from the list call, the first one first and then by their day.

- Over them: "The target investment mix is what your firm states that the fund aims at, by asset category. A range beside a target is a limit: the platform checks each day what the fund holds against each range, and against nothing else of a mix. A mix with no range is checked against nothing."
- Each mix is one block: its heading "From <effectiveFrom>", or "From the fund's first day" for the one with `effectiveFrom` `null`; its state; and a table of its rows in the order of the read: Asset category, Target ("<percent>%"), Range ("<min>% to <max>%", or "No range" when both are `null`). The mix in effect with the latest day is marked "The mix of today".
- The ranges of today, and what the check of each day read against them, are shown on the pages of [adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) (FL17 to FL20; accepted and landed 2027-01-01), which link to this tab.
- With none: "No target investment mix is stated. A document prints \"Not stated\", and no range is checked."
- For a TenantAdmin of an Open fund: "New target mix from a day", or "State the target mix" for a fund with none; and on a `Pending` mix "Edit" and "Remove", which asks once and sends `DELETE`. A mix in effect has no action. Under the blocks: "A mix in effect is never changed. A change is made by a new mix from a day to come."
- A 409 `target_investment_mix_in_effect` on "Remove" shows its `detail`, and the mixes are read again.

**The form of a mix** (`…/target-mix/new`, `…/target-mix/:mixId/edit`).

- **From**: a date after today. For the first mix of a fund the field is not shown, and in its place: "The first target mix holds from the fund's first day, <startDate>, also for the quarter ends that have passed. It is in effect at once and cannot be changed or removed afterwards."
- **The asset categories**: nine lines, in the order of [portfolio-purpose.md](../features/portfolio-purpose.md) R4, each with three whole numbers: Target %, Lowest % and Highest %. "Unknown" is no line. A new mix after the first starts with the values of the mix of today.
- A line is sent as a row when it has a target above 0 or a range; any other line is not sent. A row carries `category`, `percent`, and `min` and `max` as two numbers or both `null`. A line with a range and no target is sent with `percent` 0.
- Under the lines: "Sum of the targets: <sum>%", the sum of what is typed.
- The form refuses before it sends, each in the server's words: targets that do not add up to 100, or a target outside 1 to 100 on a line with no range (`Rows must list each asset category at most once, each with a whole percentage from 1 to 100, and the percentages must add up to 100.`); a range with one end, an end outside 0 to 100, a lowest above the target or a highest below it (`A range needs both Min and Max, each a whole percentage from 0 to 100, with Min not above Percent and Percent not above Max. Only a row with a range may have a Percent of 0.`). The server still decides.
- Over the button: "A mix takes effect on its day and cannot be changed from then on. A range is a limit of the fund as your firm states it; a mix with ranges is checked each day from the day it takes effect. A Fund Update prints the lines with a target above 0, and no range. None of these values is a rule of law: set them to your firm's governing document."
- "Save" sends `POST F/target-investment-mixes`, with no `effectiveFrom` for the first mix, or `PUT …/{mixId}` with `rowVersion`. The first mix asks once before it sends: "State this as the target mix from the fund's first day? It cannot be changed or removed afterwards." After a 201 or a 204 the tab is opened.
- A 400 is shown at its field (`errors.EffectiveFrom` at From; `errors.Rows` over the lines), and one under the empty key over the button. A 409 `target_investment_mix_in_effect` shows its `detail` and opens the tab; after a 409 `stale_row_version` the form says that another person changed the mix and starts again from the read.
- The form opened on a Closed fund, or on a mix that is in effect, goes to the tab.

---

## The page of a quarter end

`/managed-funds/:id/fund-updates/:quarterEnd`, from `GET F/fund-updates/{quarterEnd}`. A heading "Quarter to <quarterEnd>", with "Ready" or "Not ready", and "Released" when a release is current. A 404, and a 400 for a path that is no date, show "This day is no quarter end of the fund, or it has not come." and the link to the tab.

**A quarter end that is not ready** shows the sentence of `notReady` under the heading, "The figures can be read and the document made once it is ready.", and no section of figures. The section The document has no "Make the Fund Update" then. The sections Release and History of the releases are as below.

**A quarter end that is ready** shows these sections, in the order of the document.

### What the document would lack

Shown when `missing` is not empty: "A document made now prints \"Not stated\" for:", and the list in words with its links. Under it: "Nothing stops the document or its release."

### The figures

Over them: "Worked out now, from what the platform stored. A document prints these figures as they are when it is made."

- **The fund** (`fund`). Total value of the fund (`totalValue` <currency>); Net asset value (`netAssetValue`, a link to the fund valuation of the day, with "Incomplete" when `valuationComplete` is `false`); The date the fund started (`startDate`); First price day (`firstPriceDay`, with "Every return since the fund started runs from this day.").
- **Returns** (`returns`). A table with the column "Past year" ("<pastYear.from> to <pastYear.to>") and, only when `fiveYears` is not `null`, "Average a year over the past 5 years"; and the rows "After fund charges and tax" (`afterTaxPercent`), "After fund charges, before tax" (`beforeTaxPercent`) and "Market index" ("Not available"). A `pastYear` of `null` reads "Not applicable" in its two rows. An `afterTaxPercent` of `null` reads "Not worked out", with the words of `returns.afterTaxStatus` under the table. "Tax is counted from <returns.taxFrom>." when it is not `null`.
- **Since the fund started** (`sinceStart`): "From the first price day, <firstPriceDay>: <dayCount> days", with after tax and before tax, each as "<percent>% a year" when `annualised` is `true` and as "<percent>% over the period" when it is `false`. With `lastTenYears` in its place: "Average a year over the last 10 years, <from> to <to>", with the two figures.
- **Each year to 31 March** (`yearlyReturns`): a table, oldest first: Year to (`yearEnd`), After tax, Before tax. With an empty list: "The fund has not existed for a whole year to 31 March."
- **Fund charges** (`fundCharges`). "<from> to <to>, <days> days"; with `estimate` `true`, "An estimate: the charges of this period as a rate for a year."; with `complete` `false`, "Incomplete" beside the heading. A grid: Average net asset value; Management fee accrued (`managementFee`); Expenses accrued (`expenses`). A table "% of the average net asset value": Total fund charges (`totalPercent`); Total management and administration charges (`managementAndAdministrationPercent`); Manager's basic fee (`managersBasicFeePercent`); Other management and administration charges (`otherManagementAndAdministrationPercent`); Total performance-based fees (`performanceBasedFeesPercent`). Under it: "Each percentage is rounded by itself."
- **Example** (`example`). "For <amount> <currency> in the fund from <from> to <to>: a return after fund charges of <returnAfterCharges> (<returnPercent>%), other charges of <otherCharges>, and a return after tax of <returnAfterTax>." A `returnAfterTax` of `null` reads "no return after tax is worked out".
- **Actual investment mix** (`actualMix`). A table of `categories`, in the order of the read: Asset category, Value, Share (`percent`, with a share bar beside it), and a last row Total (`total`). "Incomplete" beside the heading when `complete` is `false`. Under it: "Each share is rounded by itself, so the shares need not add up to 100."
- **Target investment mix** (`targetMix`). "From <effectiveFrom>", or "From the fund's first day"; a table of its rows: Asset category, Target, Range. `null`: "Not stated for this quarter end." Each with the link "Target mix" to the tab.
- **Largest assets** (`topAssets`). A table of `items`, in the order of the read: Name (with `symbol` when it has one), Type, Country (`country` as sent; "Not stated" for an Instrument with none; a dash for cash), Value, Share of the net asset value (`percentOfNetAssetValue`). Under it: "Together <totalPercent>% of the net asset value. The list can come to more than 100%, since the fund owes something on most days."
- **Risk indicator** (`riskIndicator`). "Risk category <category> of 7" and "Annualised standard deviation <annualisedStandardDeviationPercent>%", when `category` is not `null`; then the sentence of the `basis`. With `stated` not `null`, over them: "Stated by your firm: category <stated.category>. <stated.basis>" and "The document prints the stated category. What the platform worked out is beside it."
- **Market index**: "Not available: the platform holds no market index."
- **Pricing errors** (`pricingErrors`), when not empty: the sentences of the tab Returns.
- **Notes the document carries**: the lines of `notes`. Under them: "The texts of the document are those of the tab Texts as they are when it is made.", with the link.

### The document

For a TenantAdmin, of an Open or a Closed fund. A ComplianceOfficer sees no part of this section.

- When `GET /reports?scope=Tenant` has no report with the code `fund-update`: "The Fund Update is not among the reports of your firm. The platform team grants a report.", and nothing else.
- Over the button: "The Fund Update is one PDF of this fund and this quarter end. It can be made any number of times; each prints the figures and the texts as they are then. Read a document before you release it: the platform checks nothing in it."
- **"Make the Fund Update"**, on a ready quarter end, sends `POST /reports/request` with the id of the report, `managedFundId` and `quarterEnd`. After a 202 the document asked for is shown under the button as the Reports page shows a run that was queued (PS23): its status, read every 2 seconds for at most 60 seconds, and "Download" once it is `Succeeded`. A 400 is shown at the button in the server's words (for example `The dealing of <fund> is not done through <quarterEnd> yet.`); a 404 reads "Report is not available."
- **Documents made**: a table from the list of executions, newest first: Made (`created`), Status, Release ("Current", "Replaced <replacedAt>" or "Withdrawn <withdrawn.at>" when a release of `releases` names the execution; else empty), "Download" for a `Succeeded` one, and "Release". With none: "No document of this quarter end is made yet." Under the table: "From the newest 100 documents of the Fund Update that your firm made, for all its funds." A `Failed` one shows its status only.

### Release

For both roles. The state, from the release of `releases` with `current` `true`: "Released by <releasedBy.name>, <releasedAt>. Advisers and customers of your firm read this document.", with "Download the released document" (`GET D/fund-updates/{quarterEnd}/download`); or "No fund update of this quarter is released. Advisers and customers read none."

Actions, for a TenantAdmin of an Open or a Closed fund:

| Action | Shown when | What it does |
| --- | --- | --- |
| "Release" | On a `Succeeded` document, while no release is current | A dialog: "Release this document as the fund update of the quarter to <quarterEnd>? Every adviser and every customer of your firm who is signed in can then read and download it, also one who holds no unit of the fund. The platform sends nothing and tells nobody. Making it public is your firm's step, outside the platform." When `missing` is not empty the dialog lists it under "A document made now prints \"Not stated\" for:". Sends `release` with `executionId` |
| "Release in its place" | While a release is current, on a `Succeeded` document that is not its document | The same dialog, headed "Replace the released fund update?", with "The document released on <releasedAt> is kept in the history and is no longer read by others." Sends `release` with `executionId` |
| "Withdraw" | While a release is current | A dialog with Reason (required, at most 500 characters): "Advisers and customers no longer read a fund update of this quarter. The release is kept in the history with your reason. The platform tells nobody." Sends `withdraw` with `reason` |

After a 204 the page reads the quarter end and the documents again. A 400 is shown in the dialog (`errors.ExecutionId`, `The execution is not a finished Fund Update of this fund and quarter.`; `errors.Reason`; the empty key, `No fund update of this quarter is released.`), and the page reads again. No write of a release carries a `rowVersion`.

### History of the releases

A table from `releases`, newest first: Released (`releasedAt`), By (`releasedBy.name`), State (the words of "Dates, amounts and words"), and for a TenantAdmin "Download" of its document by `executionId`. With none: "Nothing was released for this quarter end." Under it: "A release is never changed otherwise and never deleted."

---

## Pages that exist

- **Overview of a fund** ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md)). The section **Tax, fund update and limits**, which [adviser-portal-fund-income.md](adviser-portal-fund-income.md) opens, gains the row **Fund updates**, second after Tax, for both roles: "Latest released fund update: <latestFundUpdate>." or "No fund update is released."; "No target investment mix is stated." when `targetInvestmentMix` is `null`; and the link "Fund updates of the fund" to `/managed-funds/:id/fund-updates`.
- **The tab Unit prices of a fund.** Under the chart: the link "Returns of the fund" to `/managed-funds/:id/fund-updates/returns`.
- **The Reports page** ([adviser-portal-reports.md](adviser-portal-reports.md)). For a TenantAdmin the Reports tab lists `fund-update` with "The firm" in the column **For**, and "Run" shows a form in the place of "parameters not available in this version": a select "Fund", the funds of `GET /managed-funds?pageSize=100` that have a unit, by name, with " (closed)" after a Closed one; and a select "Quarter end", the quarter ends of the fund chosen (`GET F/fund-updates?pageSize=100`), the latest ready one selected, with ", not ready" after one that is not. For a quarter end that is not ready the form shows the sentence of its `notReady` and Generate is disabled. Under the selects: the link "Figures and release of this quarter end". Generate sends `{ reportId, parameters: { managedFundId, quarterEnd } }`. A 400 is shown at the form in the server's words. With no fund that has a unit: "Your firm has no managed fund with a unit.", and no select. "New schedule" does not offer the report: it allows `manual` only. In History a row of the report shows "<fund name>, quarter to <quarterEnd>" as its parameters, the name from the same read of the funds, and the quarter end alone for a fund the read does not have.
- **The forms of an application and a redemption** ([adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md)). "About the fund" gains a line when `latestFundUpdate` of the fund is not `null`: "Fund update of the quarter to <latestFundUpdate>", a link that downloads it, and the link "All fund updates" to `/fund-updates/:managedFundId`. With `null` the line is not shown.
- **The tab Holdings of a Custodial account of a Customer.** The row of a holding whose Instrument is the `instrumentId` of a fund of `GET /dealing-funds` gains the link "Fund updates" to `/fund-updates/:managedFundId`, when `latestFundUpdate` of that fund is not `null`. The tab sends `GET /dealing-funds` for every reader of such an account, also a ComplianceOfficer and also an account that is not Open; today it sends it only when "Apply for units" may be shown. Who sees "Apply for units", "Redeem" and the reserved units does not change (UD1 to UD3).
- **The nav.** The item Fund updates ("The nav item").

---

## Acceptance (UP)

| ID | Behaviour |
| --- | --- |
| UP1 | The nav shows the item "Fund updates" fourth in the group "Managed funds", for a TenantAdmin, an Adviser and a ComplianceOfficer. It has no count. |
| UP2 | On `/fund-updates` and under it, and on `/managed-funds/:id/fund-updates` and under it, the item Fund updates is current and Funds is not. On every other path under `/managed-funds` the current item is as before. |
| UP3 | An Adviser who opens a route under `/managed-funds/:id/fund-updates` sees `/forbidden`. No call under `/managed-funds` and none under `/reports` is sent for an Adviser on a page of this cut. `/fund-updates` and `/fund-updates/:managedFundId` are paths a sign-in may return to. |
| UP4 | For a TenantAdmin and a ComplianceOfficer `/fund-updates` shows the columns as written from the one list call, "None released" and "Not stated" for the two `null` fields, "Show closed funds" off to start, and "Your firm has no managed fund." with none. A row opens `/managed-funds/:id/fund-updates`. The page has no action. |
| UP5 | For an Adviser `/fund-updates` lists the funds of `GET /dealing-funds` with the latest fund update and its "Download", or "None released", and a row opens `/fund-updates/:managedFundId`. |
| UP6 | `/fund-updates/:managedFundId` lists the released fund updates of the fund, the latest first, each with its day of release and "Download", for the three roles; "No fund update of this fund is released." with none; "Not found" for a 404. It shows no figure and no person. |
| UP7 | "Download" of a released fund update reads the route under `/dealing-funds`, for every role, and saves the file as `fund-update-<symbol>-<quarterEnd>.pdf`. A refusal shows "Download not available." |
| UP8 | The fund updates page shows its header on every tab: the title, the line, the link "The fund" and the sentence of the UTC date, with no action. It has the four tabs in order, each a route, for both roles. |
| UP9 | The tab Quarter ends shows the table with "Ready" or "Not ready" and the sentence of each `notReady`, the current release or "Not released", the pager, and the sentence of a fund with no unit. The sentence of a held price is shown only with a `NotDealt` row and a `heldDate`. |
| UP10 | The page of a quarter end that is not ready shows the sentence of its reason, no figure and no "Make the Fund Update". A 404 shows its sentence and the link to the tab. |
| UP11 | "What the document would lack" is shown only when `missing` is not empty, with each of the six codes in words and its link. |
| UP12 | The sections The fund, Returns, Since the fund started and Each year to 31 March show the fields as written; the column of five years only when `fiveYears` is not `null`; "Not applicable" for a `pastYear` of `null`; "Not worked out" for a return after tax of `null`, with the words of its status; `lastTenYears` in the place of `sinceStart` when it is the one that is not `null`. |
| UP13 | The section Fund charges shows the period, the sentence of an estimate, "Incomplete" for a period that is not complete, the three amounts and the five percentages, and "Not available" for a percentage of `null`. |
| UP14 | The sections Example, Actual investment mix, Target investment mix and Largest assets show the fields as written: the share bar beside each share, "Unknown" and "Interest in a diversified fund" in words, "Not stated" and a dash in the column Country, the range of a target row or "No range", and "Not stated for this quarter end." for a `targetMix` of `null`. |
| UP15 | The section Risk indicator shows the category and the standard deviation or the sentence of `NotAvailable`, the sentence of each `basis`, and a stated category over what was worked out. Market index reads "Not available". |
| UP16 | Each of the seventeen codes of `notes` is shown in its words, `PricingError` once; a code the portal does not know is shown as sent. A pricing error of `pricingErrors` shows its sentence with its status in words and a link to the unit price of its day, and the link "Pricing errors" where the pages of pricing errors exist. |
| UP17 | "Make the Fund Update" is shown to a TenantAdmin on a ready quarter end, of an Open or a Closed fund, when the firm has the report. It sends the id of the report, `managedFundId` and `quarterEnd`, shows the document asked for with its status and its "Download", and shows a 400 at the button. With the report not granted the section shows its sentence only. |
| UP18 | "Documents made" lists the executions of the Fund Update whose parameters are this fund and this quarter end, from one call of 100, newest first, with the state of a release that names each, "Download" on a `Succeeded` one, and the sentence of the 100. |
| UP19 | "Release" is shown on a `Succeeded` document while no release is current, and "Release in its place" on one that is not the document of the current release. Each dialog says who will read the document and that nothing is sent, lists `missing` when it is not empty, and sends `executionId`. A 400 is shown in the dialog. |
| UP20 | "Withdraw" is shown while a release is current, needs a reason of at most 500 characters and sends it. A 400 is shown in the dialog. After a release, a replacement or a withdrawal the page reads the quarter end and the documents again. |
| UP21 | The section Release shows the current release with who and when and "Download the released document", or its sentence with none. History of the releases shows every release with its state, and "Download" of each for a TenantAdmin. |
| UP22 | The tab Returns reads the return with only the dates that are set, keeps them in the address, and offers no To after `unit.dealtThrough`. A 400 is shown at its field and no figure is shown. |
| UP23 | With `status` `Ok` the tab shows the period, the two prices with the day each is of, the return before tax, and "% a year" only when `annualisedPercent` is not `null`. With `NoPrice` it shows its sentence and no figure. |
| UP24 | After tax shows, for `Ok`, the figure, `taxFrom`, the sentence of `incompleteDays` when above 0 and the sentence of the model unit holder with `unitsAtEnd` and `accruedTax` at 12 decimals; for `NoTaxSettings` and `NotAttributed` its words and no figure. The words "28%" and "model unit holder" stand on the tab whenever a return after tax is shown. |
| UP25 | The tab Texts shows every field of the settings, "Not stated" or "None" for an empty one, the key personnel in order, the stated risk category and the statement about the Act with what a document prints, and who wrote them last. With `rowVersion` `null` it shows its sentence. |
| UP26 | The form of the texts sends the whole record: an empty text as `null`, the people in the order shown, `statedRiskCategory` as `null` or as a category with its basis, `preparedUnderActStated`, and `rowVersion` only when the read had one. It offers at most five people. |
| UP27 | The form shows the limit of each field, a 400 at its field, and after a 409 its sentence, and starts again from the read. "Edit" is shown to a TenantAdmin of an Open fund only. |
| UP28 | The tab Target mix shows each mix with its heading, its state and its rows with target and range, "The mix of today" on the mix in effect with the latest day, and its sentence with none. |
| UP29 | "Edit" and "Remove" are shown on a `Pending` mix only, to a TenantAdmin of an Open fund. "Remove" asks once and sends `DELETE`; a 409 `target_investment_mix_in_effect` shows its `detail`. |
| UP30 | The form of a mix has nine lines with Target, Lowest and Highest, and no line "Unknown". The first mix of a fund has no From and its sentence, and asks once before it sends; a later mix needs a From after today and starts with the values of the mix of today. |
| UP31 | The form sends a row for each line with a target above 0 or a range, with `min` and `max` as two numbers or both `null`, and `percent` 0 for a line with a range and no target; `effectiveFrom` for every mix but the first; `rowVersion` on a change. |
| UP32 | The form shows the sum of the targets typed and refuses before it sends, in the server's words, a sum that is not 100 and a range that is not around its target. A 400 of the server is shown at From or over the lines; a 409 shows its `detail` or the sentence of a change by another person. |
| UP33 | Overview of a fund shows the row Fund updates with the latest released quarter end or "No fund update is released.", the sentence of a missing target mix, and its link. The tab Unit prices links to the returns. |
| UP34 | On `/reports` "Run" of `fund-update` shows the two selects, selects the latest ready quarter end, disables Generate on one that is not ready with its sentence, and sends `managedFundId` and `quarterEnd`. "New schedule" does not offer the report. History names the fund and the quarter end. |
| UP35 | The forms of an application and a redemption show the line of the latest fund update with its download and the link "All fund updates" only when `latestFundUpdate` is not `null`. |
| UP36 | The row of a holding of units shows "Fund updates" when the fund has a released one, for a TenantAdmin, an Adviser and a ComplianceOfficer. A ComplianceOfficer still sees neither "Apply for units" nor "Redeem". |
| UP37 | A ComplianceOfficer opens `/fund-updates`, the four tabs, the page of a quarter end and `/fund-updates/:managedFundId`, downloads a released fund update, and sees no "Make the Fund Update", no table of documents, no "Release", no "Withdraw", no "Edit" and no form. The three form routes show `/forbidden`. |
| UP38 | No page of this cut works out a figure: every figure shown is a field of a read, but the sum of the targets typed into the form of a mix. No page draws a pie, a risk scale or a graph of returns. |
| UP39 | No page of this cut holds the words "compliant", "registered", "publicly available" or "PIE", and none says that a document is the fund update that an Act or the Regulations ask for. The one sentence that names the Act is the firm's statement on the tab Texts and in its form. |

---

## Tests

The portal tests of `src/AdviserPortal` are the executable form of the rows.

| Rows | Where |
| --- | --- |
| UP1, UP2 | `layouts/ShellLayout.test.tsx`: the one test of the whole order, and the current item at each path |
| UP3, UP37 | `app/router.test.tsx`, `app/complianceOfficer.test.tsx`, `features/session/session.test.ts` |
| UP4, UP5 | `features/fundUpdates/FundUpdatesLandingPage.test.tsx` |
| UP6, UP7 | `features/fundUpdates/ReleasedFundUpdatesPage.test.tsx`, `releasedFundUpdate.test.ts` |
| UP8, UP9 | `features/fundUpdates/FundUpdatesPage.test.tsx`, `QuarterEndsTab.test.tsx` |
| UP10–UP16 | `features/fundUpdates/QuarterEndPage.test.tsx`, `QuarterEndFigures.test.tsx`, `QuarterEndAssets.test.tsx` |
| UP17–UP21 | `features/fundUpdates/FundUpdateDocuments.test.tsx`, `FundUpdateRelease.test.tsx` |
| UP22–UP24 | `features/fundUpdates/FundReturnsTab.test.tsx` |
| UP25–UP27 | `features/fundUpdates/FundUpdateTextsTab.test.tsx`, `FundUpdateTextsFormPage.test.tsx` |
| UP28–UP32 | `features/fundUpdates/TargetMixTab.test.tsx`, `TargetMixFormPage.test.tsx` |
| UP33 | `features/managedFunds/ManagedFundOverview.test.tsx`, `UnitPricesTab.test.tsx` |
| UP34 | `features/reports/FundUpdateReport.test.tsx` |
| UP35, UP36 | `features/unitDealing/ApplicationFormPage.test.tsx`, `RedemptionFormPage.test.tsx`; `features/accounts/HoldingsTab.test.tsx`; the call in `features/session/ComplianceOfficerReads.test.tsx` |
| UP38, UP39 | `features/fundUpdates/fundUpdateWords.test.ts`, which reads the sources of the feature |

The cut touches code that features share (`src/app`, `src/layouts`), so `npm test` runs before each commit of those parts. What the server decides is not proved here: a return, a figure, whether a quarter end is ready, which execution may be released, who may read a released document.

The pages are looked at in a browser before the cut lands, at 1280, 800 and 390 pixels, in both themes, with the calls answered from fixtures: `/fund-updates` for a TenantAdmin and for an Adviser; the tab Quarter ends with a ready, a not ready and a released quarter end; the page of the quarter end of fund-update §1.1 with every section, and one with a missing text, a stated risk category and a pricing error; the documents with one being made, one failed and one released; each dialog; the tab Returns in each state; the tab Texts and its form with five people; the tab Target mix with a mix in effect and a pending one, and its form with ranges.

---

## Points confirmed

All twelve were confirmed as recommended on 2027-01-01, with the acceptance. Each point states the recommendation, which the sections above are written by, and the alternative.

1. **An Adviser sees the nav item Fund updates, with the released documents only.** Recommended: an Adviser reads the fund update of a fund before a Customer holds it, and the server gives the role the released documents of every fund of the firm (fund-update R2, R42). The page of an Adviser reads `GET /dealing-funds`; that of a TenantAdmin and a ComplianceOfficer reads `GET /managed-funds`. This goes beyond the shared rule that the new items are for those two roles. Alternative: no item for an Adviser, who then meets a fund update only through an account (point 2).
2. **The latest fund update is also in the forms of an application and a redemption, and beside a holding of units.** Recommended: these are the two moments at which a person asks what the fund is; fund-update §9 names "beside a holding of units". The tab Holdings then reads `GET /dealing-funds` for a ComplianceOfficer too. Alternative: under the nav item only.
3. **One page for a quarter end: the figures, then the document, then the release.** Recommended: a person reads the figures, makes the document, reads it and releases it, in that order, and each step needs the one before (PS8). Alternative: the release as an action on the row of the tab, which hides what is released.
4. **The documents of a quarter end are found among the newest 100 executions of the Fund Update, with no server change.** Recommended: `GET /reports/executions` has no filter by fund or quarter end, and an item carries its parameters. A firm with three funds makes a few dozen a year; a released one is always in `releases`; and a document that fell out of the 100 can be made again. The page says so under the table. Alternative: a filter `managedFundId` and `quarterEnd` on the list of executions, a rule added to [reports.md](../features/reports.md) as its R18 was.
5. **The dialog of a release says who will read the document and what it lacks, and blocks nothing.** Recommended: as the server (fund-update R29, R40): a missing text stops nothing, and the firm reads the PDF first. Alternative: "Release" is offered only after the document was downloaded on this page.
6. **A ComplianceOfficer reads the releases and downloads the current one only.** Recommended: the role holds no report permission of the firm, so the page sends no call under `/reports` for it, and the one file the role can read is the released one, under `/dealing-funds`. Alternative: a route that gives the file of any release to a holder of `managed-funds.read`, which is a server change.
7. **The page of a quarter end draws no pie, no risk scale and no graph of returns.** Recommended: the figures are tables, with the share bar that the portal has; the three drawings are those of the report builder, and the PDF is read before it is released. Alternative: the returns of each year as bars, by the mark "Bar" of [adviser-portal-chart-look.md](adviser-portal-chart-look.md), which would be the first bar chart of the portal.
8. **The notes are short lines of the portal's own, not the sentences of the document.** Recommended: the sentences of fund-update R29 name the firm and count days that the read does not give, and a second copy of them would drift. Alternative: the full sentences, which needs the firm's name and two figures more on the read.
9. **The page of a quarter end shows what is missing, not the texts.** Recommended: the texts are on the tab Texts, and the time of a person in a position is worked out by the document only. Alternative: a preview of every text on the page, which needs that time on the read.
10. **The return of a fund is a tab of the fund updates page, with two dates and no shortcut.** Recommended: the seven tabs of a fund are full, and the periods of a fund update are on the page of a quarter end. The tab Unit prices links to it. Alternative: a section under the chart of the tab Unit prices, where fund-update §9 first put it.
11. **The form of a mix has one line for each of the nine asset categories, with the target and the range, adds up what is typed and checks it before it sends.** Recommended: a body carries the mix whole with its ranges (shared decision D3), the sum must be 100, and a person sees it while typing. It is the one place where the portal adds numbers, and they are the person's own. Alternative: no sum and no check, only the 400 of the server.
12. **The first mix asks once before it is saved.** Recommended: it is in effect at once, holds for every past quarter end, and can never be changed or removed (fund-update R8). Alternative: no question, as the form of a later mix.

### Found while writing

- **The nav marks Funds on every path under `/managed-funds/`** (`isCurrentNavItem` in `src/layouts/navGroups.ts`). The rule of "The nav item" needs a change there; it is the portal's, not the server's.
- **Every route under `/managed-funds/:id` is a child of the page of a fund today**, with its header and seven tabs. The fund updates page stands beside it.
- **The BFF passes no `Content-Disposition`**, so the file name of fund-update R43 does not reach the browser. The portal names the file in the same form.
- **An execution has no failure message on any read.** A document that the generator refused (fund-update R33) shows "Failed" and no reason.
- **`GET D/fund-updates` gives no name of the fund, and `GET /dealing-funds` leaves out a Closed fund.** The server serves the released fund updates of a Closed fund (R42), and no link of the portal leads an Adviser to them.
- **Three things that the document prints are not on the read**: the time of a person in a position, the number of days of `TaxIncomplete`, and the Instruments that `MixUnknown` and `MixOther` name. The page shows none of them.
- **A stated risk category and the asset categories of an Instrument are not dated.** Two reads of one quarter end can differ (fund-update R17), and a document that is made again can differ from the released one.
- **The first target mix cannot be put right.** A typing error in it stays for every quarter end that has passed; only a new mix from a day to come changes what follows. Point 12.
- **fund-update R8 names `rowVersion` for a change of a pending mix; the delete takes none** (read from `src/Web/Endpoints/ManagedFunds.cs`). The page sends none.
- **A pricing error beside a return has no id**, only its day. The page links the day to its unit price, where [adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) shows an error that is approved or applied. An error that is not material is not on that page (`pricingError` of a unit price is of an error that is not `NotMaterial`), so the sentence also links to the list of the fund's pricing errors once that file has landed. The words of its status are that file's.

### Found at acceptance

- **A Closed fund has no symbol on `/fund-updates/:managedFundId`.** The page reads the symbol from `GET /dealing-funds`, which leaves a Closed fund out. Its files are then named `fund-update-<quarterEnd>.pdf`.
- **History knows a run of the Fund Update by the code of its report, not by its parameters.** The Limit Breach Report has the same two parameters (fund-limits R27), and [adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) gives it other words.
- **The server names the field of a person, not only the list.** A 400 of the settings has the keys `KeyPersonnel[0].Name`, `KeyPersonnel[0].OtherPosition.Months` and so on, and `StatedRiskCategory.Category` and `StatedRiskCategory.Basis`. Each is shown at its own field; `KeyPersonnel` alone, more than five people, over the people.
- **The sentence under the table of holdings does not change.** "Units of a managed fund are issued and cancelled by the fund." stands for who may deal, as today (UD3), also now that the tab reads the funds for more readers.

### Found while building

- **A document can be named by more than one release**: one that was withdrawn and released again. "Documents made" shows the current one, or else the newest.
- **A dialog stays open while the page behind it is read again.** After a 400 the quarter end and the documents are read, and the release that the dialog is about can be gone; the message of the server stays in view. The heading of a replacement is its own, and the question of a release stands under it.
- **A mix that took effect while its form was open opens the tab**, and the tab shows the sentence of the server. A refusal of the first mix closes its question and is shown in the form, at what it is about.
- **The form of a mix refuses in the server's order**: a range first, then the sum.
- **A message of a person goes when a person is added, moved or removed.** The server names a person by the place in the list, and another person may stand there then. A refusal of no field, a closed fund for one, reads the texts again and leaves what was typed unless they changed.
- **The return of the dates before goes as soon as others are asked for**, so that no figure stands beside a refusal.
- **A share of nothing is "Not available"**, in the actual mix and in the largest assets. The sentence of their total is then left out.
- **12 decimals were more than the portal could show.** Its number format allowed 10 and failed on the units and the tax of the model unit holder. It now allows as many as are asked for.
- **Found by looking at the pages in a browser:** a text of the firm broke inside a word, as an id does. At 800 px the actions on a document and the share of the largest assets began out of view. At 390 px the form of a mix hid the highest end of a range, and the sentence of a quarter end that is not ready had one word a line. "Show" moved when a date was refused. All were put right.

---

## Still open

- A filter by fund and quarter end on the list of executions (point 4), and a reason on a failed one.
- A way for a ComplianceOfficer to open a document that was replaced or withdrawn (point 6).
- The released fund updates of a Closed fund, for an Adviser.
- A drawing of the returns of each year on a page (point 7).
- A market index beside the returns, and in the risk indicator of a young fund ([future-plans.md](../future-plans.md) §16).
- A message when a fund update is released, and a due day for a quarter end. The platform sends nothing and counts no working day.

---

## Changes to other docs

Made when this file was accepted (2027-01-01). When it landed, the notes of those docs that said "not landed" were changed.

| Doc | Change |
| --- | --- |
| [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) | "Groups": the item Fund updates, fourth in Managed funds, for a TenantAdmin, an Adviser and a ComplianceOfficer, with no count; a rule line for it; the numbers of items of each role. "The current item": the row for `/managed-funds/:id/fund-updates`. NG1, NG2, NG6. History row |
| [adviser-portal-page-structure.md](adviser-portal-page-structure.md) | Routes: the routes of this file. A rule for the fund updates page and its four tabs, beside PS37. History row |
| [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) | Overview: the row Fund updates of the section "Tax, fund update and limits". The tab Unit prices: the link to the returns. "Still open": the fund update is this file. History row |
| [adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md) | "About the fund" of the two forms, and the row of a holding of units: the latest fund update. "Calls": who is sent `GET /dealing-funds` on the tab Holdings. History row |
| [adviser-portal-reports.md](adviser-portal-reports.md) | Tenant-scoped reports: a row for the Fund Update, its form and its words in History. Backend prerequisites, Tests and "Still open". History row |
| [adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) | The tab Holdings for the role: the link "Fund updates". History row |
| [adviser-portal-fund-income.md](adviser-portal-fund-income.md) | "The nav item": the item Fund updates is also an Adviser's |
| [adviser-portal.md](adviser-portal.md) | Routes: the routes of this file |
| [README.md](README.md) | The row of this file |
| [features/fund-update.md](../features/fund-update.md) | §8 and §9: the pages of the Adviser Portal are this file. R48: answered for this portal. History row |
| [features/fund-limits.md](../features/fund-limits.md) | §9: the form that writes `min` and `max` is in this file. History row |
| [features/fund-dealing.md](../features/fund-dealing.md) | R43: a page reads `latestFundUpdate`. History row |
| [features/compliance-role.md](../features/compliance-role.md) | R23: `/fund-updates`, `/fund-updates/:managedFundId`, the routes under `/managed-funds/:id/fund-updates` and the nav item for the role. History row |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | §9.1: this file, accepted |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

| Date | Change |
| --- | --- |
| 2026-12-29 | Written, for review. Twelve points wait for confirmation |
| 2027-01-01 | Accepted. The twelve points confirmed as recommended; "Changes to other docs" made. "Found at acceptance" added: the file name of a Closed fund, the words of a run in History, the fields of a person. Not landed |
| 2027-01-01 | Landed. "Found while building" added, and "Tests" names the files as they are. No row changed |
| 2027-01-01 | [adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) accepted: a pointer at "Target mix" to the pages that show the checks of the ranges. No row changed. Landed 2027-01-01 |
