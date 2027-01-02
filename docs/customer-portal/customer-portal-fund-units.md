---
title: Customer Portal — Units of a managed fund
status: accepted
language: en
created: 2026-12-27
updated: 2027-01-03
related:
  - README.md
  - customer-portal.md
  - customer-portal-look.md
  - ../roadmaps/managed-fund-roadmap.md
  - ../features/fund-dealing.md
  - ../features/fund-units.md
  - ../features/fund-charges.md
  - ../features/trade-confirmation.md
  - ../features/bff-customer-portal.md
  - ../adviser-portal/adviser-portal-fund-dealing.md
  - ../adviser-portal/adviser-portal-managed-funds.md
  - ../glossary.md
---

# Customer Portal — Units of a managed fund

Portal cut for what a Customer reads of the units they hold in a managed fund of the firm. It is the fourth of the five portal specs of item **MF6** of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md), and it answers its **Q19** as far as the first five items go. It consumes [features/fund-dealing.md](../features/fund-dealing.md) and [features/fund-units.md](../features/fund-units.md), both accepted and landed. Backend contracts live in those Feature Specs. This file owns the page scope, the field bindings, the words and the acceptance rows C140 to C152 in the Customer Portal.

It adds, on the page of an account held on the platform: the name of the fund and its last published price on a holding of units; a section with the Customer's applications and redemptions; and the activity rows of an issue and of a cancellation of units, with the Unit Confirmation.

It needs **one server change of its own**, in "Server part": the prefixes `/dealing-funds` and `/dealing-instructions` on the allow-list of this portal's BFF, for `GET` only. It also reads `settled`, `rejectedReason` and `documents` on an item of the list of instructions, which [adviser-portal-fund-dealing.md](../adviser-portal/adviser-portal-fund-dealing.md) S2 adds. No route, table, permission or problem code.

**Status is `accepted`** (2026-12-27), landed 2026-12-27. The seven points of "Points confirmed" are confirmed as recommended, and the docs of "Changes to other docs" are changed. What building it found is in "Found while building". It can be built once [fund-dealing.md](../features/fund-dealing.md) has landed, which it has; it needs no page of the Adviser Portal.

The portal stays read only (roadmap P10; custodial-roadmap D6). A Customer enters and cancels nothing. No page says that a fund is registered or that a document is the one a regulation asks for (roadmap P9), and no page shows a price for a day whose price is not published.

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- On the page of an account held on the platform (`/accounts/:id`), in the section of holdings: on a holding of units, the name of the fund, the last published unit price with its day, and the units reserved for a redemption.
- On the same page: a section **Applications and redemptions**, shown when the account has one.
- In the activity: the rows of `UnitIssue` and `UnitCancellation` in words, with the link "Unit confirmation".
- The server part.

**Out**

- An application or a redemption entered or cancelled by a Customer (roadmap P10).
- A page of a fund: its accounts, its net asset value, its register and its charges are not a Customer's to read (roadmap Q19). Every route under `/managed-funds` answers a Customer with 403.
- A list or a chart of the unit prices of every day (point 3). The price of any day is on "Value on a day", which exists.
- The units cancelled for tax, the statement of a tax year and the fund update (MF9, MF10, MF11), and a compensation for a pricing error (MF7): [customer-portal-fund-tax.md](customer-portal-fund-tax.md) (accepted and landed 2027-01-02).
- The Dashboard, the accounts list and "Value on a day": a unit is a holding there already, valued at its price row (fund-units R49).
- A Unit Confirmation on the Reports page. A report made by an event is in no list of that page (C7).

---

## Routes

No route is added. `/accounts/:id` gains the three things of "Current slice", for an account whose custody mode is `Custodial`.

---

## API calls

| Call | When | Notes |
| --- | --- | --- |
| `GET /dealing-funds?pageSize=100` | The page of an account held on the platform that has at least one holding | Self only by the token: the Open funds of the Customer's firm that have a unit. Needs the BFF prefix of "Server part" |
| `GET /dealing-instructions?accountId=&pageSize=20` | The page of an account held on the platform, also with no holding | The Customer's own instructions of the account, newest first. Needs the BFF prefix |
| `GET /accounts/{id}`, `GET /accounts/{id}/holdings`, `GET /transactions?accountId=` | As today | `reservedUnits` on the account item; `unitDealing` on a transaction item |
| `GET /reports/executions/{executionId}/download` | "Unit confirmation" | As a trade confirmation (C100) |

A failed read of `GET /dealing-funds` or of `GET /dealing-instructions` leaves the page as it is today, without the lines and the section of this cut, and shows no error: the holdings and the activity do not depend on either.

---

## Dates and words

- A pricing day and the day of a price are UTC dates, shown as the day the server sent. An instant is shown as the portal shows any instant ([customer-portal-look.md](customer-portal-look.md)).
- A unit price and a number of units are shown with the decimals they have, at least 4: "1.0850". The number as sent has no zeros at its end, and no instruction or activity says how many decimals the fund prices with.

| Value | Shown as |
| --- | --- |
| Kind: `Application`, `Redemption` | "Application", "Redemption" |
| Status: `Waiting`, `Dealt`, `Cancelled`, `Rejected` | "Waiting for its price", "Done", "Cancelled", "Not carried out" |
| A `Dealt` redemption with `settled` `false` | "Done. The money can be withdrawn once the fund has paid it." |
| Asked for: an application; a redemption of the form `Units`, `Amount`, `All` | "<amount> <currency>"; "<units> units", "<amount> <currency>", "All your units" |
| `rejectedReason` `NoUnits` | For an application: "The amount was too small for one unit." For a redemption: "The account held no units." |
| `UnitIssue`, `UnitCancellation` in the activity | "Units issued", "Units redeemed" |

The words "order", "buy" and "sell" are not used of a unit.

---

## Field bindings

### A holding of units

A holding is one of units when its `instrumentId` is the `instrumentId` of an entry of `GET /dealing-funds`. On its row, under the symbol:

| Shows | From | Notes |
| --- | --- | --- |
| "Units of <name>" | The entry's `name` | |
| "Unit price <price> <currency> for <date>" | `lastPrice` | With `lastPrice` `null`: "No unit price is published yet." |
| "<units> units are set aside for a redemption that waits." | The entry of the fund in `reservedUnits` of the account item | Only when its units are above 0 |

Under the table of holdings, when the account holds units: "The price of a day is worked out two days after it. Units are issued and redeemed by the fund, through your adviser."

A holding whose Instrument is in no entry of the read is drawn as today.

### Applications and redemptions

A section under the holdings, shown when the read has at least one instruction of the account. A table, newest first:

| Column | From |
| --- | --- |
| Entered | The day of `enteredAt` |
| What | The kind, and "<managedFundName> (<symbol>)" |
| Asked for | The words of "Dates and words" |
| Pricing day | `pricingDay` |
| Status | The words of the status; for `Rejected` the words of its reason |
| Result | For a `Dealt` one: "<units> units at <price>, <amount> <currency>" |

- Over the table: "Your adviser enters these for you. Each gets the unit price of its pricing day, which is worked out after that day, so it is not known when the instruction is entered."
- While an application waits: under the table, "The money of an application that waits stays in this account and is set aside for it."
- A `Dealt` instruction whose `documents.confirmation.status` is `Succeeded` has the link "Unit confirmation" in its row.
- The section shows the newest 20 and no pager. With more than 20: "The newest 20 are shown. Ask your adviser about an older one." The Transaction of an older one that was dealt is in the activity, which has a pager (C177 of [customer-portal.md](customer-portal.md)).
- While the account has a `Dealt` redemption that is not settled, the label of the unsettled cash (C33) reads "From sales and redemptions, not settled yet": `unsettledCash` holds the money of that redemption too (fund-dealing R30).
- No row has an action. `memo`, the people and the dealing settlement are `null` for a Customer and are not shown.

### The activity

| Row | Label | Notes |
| --- | --- | --- |
| A `UnitIssue` with `unitDealing` | "Units issued: <units> <symbol> at <unitPrice>", with "Pricing day <pricingDay>" under it | The amount of the row is the cash leg, as for a fill (C34) |
| A `UnitCancellation` with `unitDealing` | "Units redeemed: <units> <symbol> at <unitPrice>", with "Pricing day <pricingDay>" under it | A cancellation with no cash leg shows no amount |

Both rows are for a Transaction with neither `pricingErrorCompensation` nor `fundTax`. One that has either is drawn by [customer-portal-fund-tax.md](customer-portal-fund-tax.md) (C158 to C163; accepted and landed 2027-01-02).

Each row has the link "Unit confirmation" when `unitDealing.documents.confirmation.status` is `Succeeded`; it downloads the file. Any other status, and `null`, shows nothing, as a trade confirmation that is not there (C100). The symbol is that of the security leg.

---

## Server part

### S1. The prefixes `/dealing-funds` and `/dealing-instructions`

[bff-customer-portal.md](../features/bff-customer-portal.md) R20 and §8.3: the allow-list of the Customer Portal BFF gains `/dealing-funds` and `/dealing-instructions`, for `GET` only. A `POST` under `/dealing-instructions` is answered by the BFF with 404 and is not forwarded: a Customer holds no permission that writes there, and the portal sends none. `webapi` scopes both reads to the Customer (fund-dealing R1, R41, R43).

Tests, in the BFF tests of the Customer Portal (`tests/Application.FunctionalTests/BffCustomer`): a signed-in session is proxied to `GET /dealing-funds` and to `GET /dealing-instructions`; a `POST /api/dealing-instructions` is answered with 404.

---

## Acceptance

| ID | Role / state | Action | Expected |
| --- | --- | --- | --- |
| C140 | A Customer who holds units | The page of the account | The row of the holding shows "Units of <name>" and the last published price with its currency and its day, under the symbol. |
| C141 | The same, the fund has no published price | The page of the account | The row shows "No unit price is published yet." and no figure. |
| C142 | A Customer with a redemption that waits | The page of the account | The row shows the units set aside, from `reservedUnits`. With none reserved the line is not shown. |
| C143 | A Customer who holds units | The page of the account | The sentence under the table of holdings is shown; an account with no unit does not have it. |
| C144 | A Customer with instructions on the account | The page of the account | The section "Applications and redemptions" with the columns as written, newest first, and its sentence. An account with none has no section. |
| C145 | A Customer with a dealt and a waiting instruction | The section | The waiting one shows "Waiting for its price" and no result; the dealt one its units, its price and its amount. No row shows a price before it is dealt. |
| C146 | A Customer with a dealt redemption whose money has not arrived | The section | The status reads "Done. The money can be withdrawn once the fund has paid it." Until then the unsettled cash reads "From sales and redemptions, not settled yet". |
| C147 | A Customer with a rejected and a cancelled instruction | The section | "Not carried out" with the words of the reason; "Cancelled". No name of a person. |
| C148 | A Customer with a dealt application | The activity | The row reads "Units issued: <units> <symbol> at <unitPrice>" with its pricing day, and the amount of its cash leg. Units issued for a pricing error or for a tax credit are C158 and C162 of [customer-portal-fund-tax.md](customer-portal-fund-tax.md). |
| C149 | A Customer with a dealt redemption | The activity | The row reads "Units redeemed: …" with its pricing day. Units cancelled for tax are C161 of [customer-portal-fund-tax.md](customer-portal-fund-tax.md). |
| C150 | A Customer whose Unit Confirmation was made | The activity and the section | Each has the link "Unit confirmation", which downloads the file. With any other status there is no link and no word. |
| C151 | Customer | The page of an account | No form, no button that writes, and no call but `GET`. No call under `/managed-funds` or `/instruments` is sent. A failed read of `/dealing-funds` or `/dealing-instructions` leaves the page of today. |
| C152 | Customer | Server part S1 | The two prefixes are proxied for `GET`; a `POST` is answered with 404. |

---

## Tests

| Rows | Where |
| --- | --- |
| C140–C143 | `features/accounts/UnitHoldingRow.test.tsx` |
| C144–C147 | `features/accounts/DealingInstructionsSection.test.tsx` |
| C148–C150 | `features/accounts/AccountDetailPage.test.tsx` |
| C151 | `features/accounts/AccountDetailPage.test.tsx`, with both reads failing |
| C152 | The BFF tests of the Customer Portal, in `tests/Application.FunctionalTests/BffCustomer` |

The page is looked at in a browser before the cut lands, at 1280 and 390 pixels, in both themes, with the calls answered from fixtures.

---

## Points confirmed

Confirmed as recommended on 2026-12-27, when this file was accepted.

1. **Everything is on the page of the account.** Recommended: a Customer finds units where their holdings are, and the portal has no page of an Instrument or of a Transaction. Alternative: a nav item "Funds".
2. **The last published price comes from `GET /dealing-funds`.** Recommended: it is the one read of a price that a Customer holds a permission for, and it costs the Customer nothing (fund-units §11, what was read). No server change but the prefix. The read also carries the cut-off and the least amounts of every Open fund of the firm; the page shows only the name and the last price.
3. **No list of the prices of every day.** Recommended: "Value on a day" shows the price a holding was valued at on any day, and a list needs a route that a Customer may call, which is a server change. Roadmap Q19 says "the price of each day"; this cut gives the last one and the one of a chosen day. Alternative: a read of the published prices of a fund under `/dealing-funds`, and a page with a table and a chart.
4. **The Customer reads their instructions, the waiting ones too.** Recommended: the money of an application is set aside in their account, and a Customer who sees less cash to withdraw should see why. Alternative: only the dealt ones, in the activity.
5. **No page of one instruction.** Recommended: a row holds what a Customer may read of it.
6. **"Done" and "Not carried out" for `Dealt` and `Rejected`.** Recommended: plain words for a reader who did not enter the instruction. Alternative: the words of the Adviser Portal.
7. **Nothing about the charges of the fund.** Recommended: no entry of the Customer carries a charge, and how a firm tells its Customers of its fees is the firm's, in its disclosure (fund-charges R34). The Unit Confirmation prints "Fees deducted: None". Alternative: one sentence under the holdings, "The fund's charges are inside its unit price."

### Found at acceptance

- **An item of the list of instructions had none of the three fields that C146, C147 and C150 show.** The dealing cut of the Adviser Portal adds them to the server.
- **A `POST` is answered with 404 before the header of a mutating call is looked at**, so it is 404 with and without `X-MyWealth-Request`.

### Found while writing

- **Today the activity shows "UnitIssue" and "UnitCancellation"**, the names of the server, because the portal knows no words for them. C148 and C149.
- **A Customer reads every Open fund of the firm that has a unit**, also one they hold nothing of: `GET /dealing-funds` is scoped to the Tenant (fund-dealing R43). The page uses the entries of the Instruments the account holds.
- **A holding of units of a fund that is not in the read is drawn as any holding.** That cannot happen for an Open account with units: a fund with units on issue cannot be closed (fund-dealing R36).
- **The holdings table of this portal shows no price for any Instrument.** A unit gets one line because its price is the platform's own and is published at no cost; the price of any other holding stays on "Value on a day".

### Found while building

- **C151 has no failing run**: the page already kept its other sections when a read failed. The test was proved by breaking the page in five ways.
- **`GET /dealing-instructions` is read for every account held on the platform**, also one that holds no unit: an application that waits is on an account with none.
- **The badges**: a waiting instruction has the tone of progress, a done one that of done, one not carried out that of failed, a cancelled one none. The name of the fund is on a second line under the kind.
- **Three faults of layout were found in the browser look and fixed.** The look was made with the calls answered from fixtures; nothing ran against a real server.

---

## Still open

- A list and a chart of the unit prices of every day, with the read it needs (point 3).
- A Customer who applies or redeems in the portal (custodial-roadmap D6).

---

## Changes to other docs

Made when this file was accepted (2026-12-27). The rows of the landing are made with the code.

| Doc | Change |
| --- | --- |
| [customer-portal.md](customer-portal.md) | "Current slice": the three things on `/accounts/:id`. "API calls": the two reads. C34, C100: the rows of units. "Acceptance": a section that points to C140–C152 here. History row |
| [README.md](README.md) | The row of this file |
| [features/bff-customer-portal.md](../features/bff-customer-portal.md) | R20 and §8.3: the two prefixes, `GET` only (S1). History row |
| [features/fund-dealing.md](../features/fund-dealing.md), [features/fund-units.md](../features/fund-units.md) | §9: the Customer's view is this file. History rows |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | Q19: confirmed as this file writes it. §9 step 6 and MF6: accepted |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

| Date | Change |
| --- | --- |
| 2026-12-27 | Written, for review. Seven points wait for confirmation |
| 2026-12-27 | Accepted. The seven points confirmed as recommended, Q19 of the roadmap as this file writes it; "Changes to other docs" made. "Found at acceptance" added: the three fields of the list, and the folder of the tests. Not landed |
| 2026-12-27 | Landed. "Found while building" added. Three sentences corrected: the newest 20 instructions, the decimals of a unit price, and the money of a redemption that has not arrived |
| 2027-01-02 | [customer-portal-fund-tax.md](customer-portal-fund-tax.md) accepted: C148 and C149 hold for a row with neither `pricingErrorCompensation` nor `fundTax`. "Still open": the bullet of the tax and the fund update goes. Landed 2027-01-02 |
| 2027-01-03 | The newest 20 instructions: the activity has a pager now, so the Transaction of an older one is found there |
