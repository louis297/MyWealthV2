---
title: Adviser Portal — Accounts list
status: accepted
phase: 2
language: en
created: 2026-12-03
updated: 2026-12-04
related:
  - README.md
  - adviser-portal-dashboard.md
  - adviser-portal-visual-language.md
  - adviser-portal-nav-groups.md
  - adviser-portal-advisory-fees.md
  - adviser-portal-control-widths.md
  - ../roadmaps/adviser-portal-interface-roadmap.md
  - ../features/accounts-list-filters.md
  - ../features/accounts.md
  - ../features/account-custody-mode.md
  - ../features/advisory-fee-collection.md
  - ../glossary.md
---

# Adviser Portal — Accounts list

Portal cut for the accounts list, `/accounts`. It is the page half of item **UI6** of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md), step 7 of its §8. It owns the rows `AL` below. The page stays a page of [adviser-portal-dashboard.md](adviser-portal-dashboard.md), the Dashboard contract: its row D6 is changed in place and points here.

Before this cut the accounts list had six columns: Name, Type, Custody, Currency, Cash balance, Status. It did not say whose account a row was, and a firm has many accounts of the same name. It listed every account, Closed ones too, and had one filter, the checkbox "Unpaid advisory fee". The cash balance was printed as the server sent it, aligned left. The design review of 2026-12-03 asked for a list that says whose account each row is and that can be narrowed (roadmap T6).

This cut needs one server change, which is a Feature Spec of its own: [accounts-list-filters](../features/accounts-list-filters.md) adds `customerName` to the account item, matches `search` against the Customer's name and adds the `status` filter. This file adds no route, field or parameter. **It is accepted after that spec, and lands after it.**

**Status is `accepted`** (2026-12-03), landed 2026-12-03. It is the build contract of the page of UI6. "Points confirmed" lists what this file decides beyond the roadmap.

Decided by the roadmap, and written as rules here: the customer's name is a field of the list item (Q12); the filters are separate controls, not one row of pills that mixes custody mode, status and the unpaid fee (K7); the page follows the visual language (U7), with a word for every status (U9).

---

## Current slice

**In**

- A Customer column, with a link to the customer.
- A row of filters: a search, Type, Custody, Status and the checkbox "Unpaid advisory fee", each kept in the address.
- The list opens on the Open accounts.
- What the page says when no row matches, and a way back to every row.
- The cells in the visual language: the cash balance as a numeric cell in the format of its currency, the custody mode as a tag, the status as a badge with its tone.

**Out**

- The account page (`/accounts/:id`) and the accounts table of the customer page (`/customers/:id`). Both keep their columns; the customer page lists every account of its Customer, Closed ones too.
- A filter by Adviser, and an Adviser column.
- A filter by currency.
- A mark on an account that is being closed. It is listed as Open (accounts-list-filters, "Found while writing").
- A choice of the order, and a header that sorts.
- A choice of the page size. It stays 20.
- A new pager. The shared `Pager` stays, as on every other list (point 8).
- A path before the title ("Clients /"; point 7).
- A "New account" button. An account is opened from the customer page.
- The accounts pages of the Customer Portal.
- Any server change beyond [accounts-list-filters](../features/accounts-list-filters.md).

---

## Routes

None is added or changed. `/accounts` keeps its roles, TenantAdmin and Adviser, and its nav item.

The address of the page gains query parameters ("The address").

---

## Session

Unchanged. BFF cookie. Missing / dead session → authorize flow. Wrong role → `/forbidden`.

---

## Calls

| Call | For | New here |
| --- | --- | --- |
| `GET /accounts` with `page`, `pageSize=20` and the parameters of the filters | The rows | The parameters `search`, `type`, `custodyMode` and `status`. `hasUnpaidAdvisoryFee` is sent as today (FA29) |
| `GET /currencies` | The decimal places of each currency | No |

The page reads `customerId` and `customerName` of each item (accounts-list-filters R2). It sends no call for a row and no call for the customers.

An Adviser's list holds the accounts of the Adviser's Customers only. The server holds that rule (accounts R17); the page sends the same call for both roles.

---

## Filters

One row above the table, in this order. Each control has its label, as on the other lists of the portal. Each field of the row is `standard`, 224 px wide, as every filter of a list is ([adviser-portal-control-widths.md](adviser-portal-control-widths.md), CW3); the checkbox and "Clear filters" follow the fields.

| Control | Options | Default | Sends |
| --- | --- | --- | --- |
| Search, a text field with the placeholder "Account or customer name" | — | Empty | `search=<text>`, trimmed; nothing when empty |
| Type, a select | All, Bank, Brokerage, Cash, Other | All | `type=<name>`; nothing for All |
| Custody, a select | All, Custodial, External | All | `custodyMode=<name>`; nothing for All |
| Status, a select | Open, Closed, All | Open | `status=Open`, `status=Closed`; nothing for All |
| "Unpaid advisory fee", a checkbox | — | Clear | `hasUnpaidAdvisoryFee=true`; nothing when clear |

Rules:

- **The list opens on the Open accounts.** Before this cut it listed every account.
- The filters are combined: a row matches every one that is set.
- The search matches the account's name and the customer's name, and the server decides what matches (accounts-list-filters R5). The page sends the text 300 ms after the last key, as the customers list does.
- The Type options are the four types an account can have today. Property and Credit cannot be opened (accounts R8) and are not offered.
- Both custody modes are offered whatever the firm allows. A firm that no longer allows a custody mode keeps its accounts of that mode (accounts R22).
- A change of any filter shows page 1.
- **"Clear filters"**, a button at the end of the row, is shown when a filter differs from its default. It returns every filter to its default.

### The address

The filters are kept in the address, as `unpaidFee=1` is today, so that a list can be reloaded, sent to a colleague and reached again with Back.

| Filter | In the address | When it is absent |
| --- | --- | --- |
| Search | `search=<text>` | No search |
| Type | `type=Bank` and the like | All |
| Custody | `custodyMode=Custodial` or `custodyMode=External` | All |
| Status | `status=Closed` or `status=All` | Open |
| Unpaid advisory fee | `unpaidFee=1` | Clear |
| The page | `page=<n>` | Page 1 |

- A filter at its default is not in the address: the list of the Open accounts is `/accounts`.
- A value the page does not know (`type=Property`, `status=open`) is read as the default of its filter, and the page sends nothing for it.
- An address of before this cut still works. `/accounts?unpaidFee=1` now lists the Open accounts that owe a fee, which is every account that owes one: a Closed account owes none (accounts R23).

---

## The table

| Column | From | Cell |
| --- | --- | --- |
| Account | `name`, `id` | The name, a link to `/accounts/:id`, as today. The header was "Name" |
| Customer | `customerName`, `customerId` | The name, a link to `/customers/:customerId` |
| Type | `type` | The type name as sent, as today |
| Custody | `custodyMode` | "Custodial" as a tag on the fill `primary-subtle`, in its text colour. "External" as plain text |
| Currency | `currency` | The code |
| Cash balance | `cashBalance`, `currency` | Numeric, with the decimal places of the row's currency and no code. Under it "Fee unpaid 195.89 NZD" for a row that owes an advisory fee, as today (FA29) |
| Status | `status` | A status badge: "Open" in the tone `done`, "Closed" in the tone `neutral` |

Rules:

- The rows are in the order sent: by the account's name, then the customer's name (accounts-list-filters R7). The page does not sort.
- The custody tag is a shared component, `CustodyTag` in `components/portal.tsx`, a badge with no variant on `primary-subtle`; for External it is the word alone. The visual language names the tint for it ("Tokens": "a chosen row, the Custodial tag"). The word is always shown, so the tint is never the only sign (roadmap U9).
- The cash balance has no code in its cell: the Currency column names it. A balance below 0 is written with a minus sign.
- The table has 20 rows a page, and the shared `Pager` under it, as today.

---

## No row

The sentence is shown above the table, where the sentence of FA29 is today.

| When | The page says |
| --- | --- |
| No row, and the checkbox is the one filter that differs from its default | "No account has an unpaid advisory fee." (FA29, unchanged) |
| No row, and any other filter differs from its default | "No account matches these filters." |
| No row, and every filter is at its default | "No open accounts." |

"Clear filters" is in the row of filters in the first two cases, by its own rule.

---

## Worked example

A TenantAdmin of the firm of [accounts-list-filters](../features/accounts-list-filters.md) §1.1 opens `/accounts`.

| # | The user | The address | The call | Rows |
| --- | --- | --- | --- | --- |
| 1 | Opens the page | `/accounts` | `GET /accounts?page=1&pageSize=20&status=Open` | ASX shares (Jack Harris), ASX shares (Raj Patel), Everyday account (Mia Robinson), Harris family trust (Mia Robinson) |
| 2 | Types "harris" | `/accounts?search=harris` | `…&status=Open&search=harris` | ASX shares (Jack Harris), Harris family trust (Mia Robinson) |
| 3 | Chooses Status All | `/accounts?search=harris&status=All` | `…&search=harris` | The two rows of 2, and Old savings (Jack Harris), Closed |
| 4 | Chooses Type Bank | `/accounts?search=harris&status=All&type=Bank` | `…&search=harris&type=Bank` | Old savings |
| 5 | Chooses Custody Custodial | `…&custodyMode=Custodial` | `…&search=harris&type=Bank&custodyMode=Custodial` | None: "No account matches these filters." |
| 6 | Presses "Clear filters" | `/accounts` | As 1 | As 1 |

In step 1 the two accounts named "ASX shares" can be told apart, and the Closed account is not listed.

---

## Acceptance (AL)

| ID | Behaviour |
| --- | --- |
| AL1 | `/accounts` shows the heading "Accounts", the row of filters in the order Search, Type, Custody, Status, "Unpaid advisory fee", then the table and the pager. TenantAdmin and Adviser open it, as before. |
| AL2 | With nothing in the address the filters are at their defaults (no search, Type All, Custody All, Status Open, the checkbox clear), and the page sends `GET /accounts` with `page=1`, `pageSize=20` and `status=Open`, and no other filter parameter. |
| AL3 | Each filter sends the parameter of "Filters": `search` with the trimmed text, 300 ms after the last key; `type`; `custodyMode`; `status=Open` or `status=Closed`, and no `status` for All; `hasUnpaidAdvisoryFee=true`. The filters that are set are sent together. |
| AL4 | Each filter is kept in the address by "The address", and a filter at its default is not in it. An address with the parameters opens the page with those filters set and sends their call. A value the page does not know is read as the default. A change of a filter sets page 1. |
| AL5 | "Clear filters" is shown when a filter differs from its default, and not otherwise. A press returns every filter to its default and the address to `/accounts`. |
| AL6 | The table has the columns Account, Customer, Type, Custody, Currency, Cash balance, Status. The Account cell is a link to `/accounts/:id`. The Customer cell shows `customerName` as a link to `/customers/:customerId`. |
| AL7 | The Custody cell of a Custodial account is the custody tag "Custodial", on the fill `primary-subtle`; of an External account it is the text "External" with no fill. |
| AL8 | The Cash balance header and cells are numeric. A balance is written with the decimal places of its currency, grouped, with no code ("1,250.50"; "389,366,574" for JPY). A row that owes an advisory fee shows "Fee unpaid <amount>" under it, as before (FA29). |
| AL9 | The Status cell is a status badge with the word sent: "Open" with the tone `done`, "Closed" with the tone `neutral`. |
| AL10 | With no row the page says "No account has an unpaid advisory fee." when the checkbox is the one filter set, "No account matches these filters." when any other filter is set, and "No open accounts." when none is. |
| AL11 | An Adviser sees the same page, with the Customer column. The page sends the same call; the rows are those the server sends. |
| AL12 | The page sends `GET /accounts` and `GET /currencies`, and no other call. The accounts table of `/customers/:id` and every form that lists accounts send no `status` and are unchanged. |

---

## Tests

The portal tests of `src/AdviserPortal` are the executable form of these rules. The blocks are in `src/features/accounts/AccountsListPage.test.tsx`, with the Open accounts of [accounts-list-filters](../features/accounts-list-filters.md) §1.1 as the fixture:

| Rows | Where |
| --- | --- |
| AL6, AL11 | "AccountsListPage columns": the seven headers, the two links of a row, and an Adviser's page |
| AL7–AL9 | "AccountsListPage cells": the custody tag and its fill, External as plain text, the numeric cash balance in NZD and in JPY, the fee line, and the tone of each status |
| AL2–AL4 | "AccountsListPage Status filter": the defaults, Closed and All in the call and the address, an address with a status, a status the page does not know, and page 1 after a change |
| AL3, AL4 | "AccountsListPage Type and Custody filters" (the options, each filter alone, an address with every filter, a value the page does not know) and "AccountsListPage search" (the field, the text sent 300 ms after the last key with the timers of the test, an address with a search, a cleared text) |
| AL5, AL10 | "AccountsListPage Clear filters and no row": the button at the defaults and with each filter set, a press, the three sentences and none with rows |
| AL1, AL12 | "AccountsListPage parts and calls": the order of the parts, and the calls of a TenantAdmin and of an Adviser |

The two tests of before in "AccountsListPage" read the cash balance as "1,250.50". The tests of FA29 in `src/features/advisoryFees/UnpaidFeeOnForms.test.tsx` keep their asserts and also read `status=Open` in their call. `src/features/customers` keeps its tests unchanged: the customer page sends no `status` (AL12).

Not asserted by a test: the width of a control or a column, and a colour value. The test environment has no layout. The page was looked at in a browser at a wide and a narrow window, in both themes, as a TenantAdmin and as an Adviser, before the cut landed (2026-12-03), with the calls answered from fixtures. At a narrow window the table scrolls sideways, as the other tables of the portal do.

---

## Where this differs from the mockups

Found while writing, by reading the portal's code, the mockup A and the Feature Specs.

| Mockup | The portal | This file |
| --- | --- | --- |
| "Clients /" before the title | Each page shows its title; the nav shows the group of the page, open, with the item marked | No path (point 7). The group is named "Customers and accounts" (nav groups) |
| The label of a select beside it, in one line | `SelectField` and `TextField` have the label above, on every list | The shared controls, as they are |
| A search with an icon and no visible label | The customers list has a text field labelled "Search" | The same field, with the placeholder as drawn |
| The customer as plain grey text | The item has `customerId` | A link to the customer (point 4) |
| A footer in the table: "Page 1 of 5 · 20 per page", Previous, Next | The shared `Pager` under the table: Previous, "1 / 5", Next | The shared pager (point 8) |
| No "Fee unpaid" line | Under the cash balance of a row that owes (FA29) | It stays (roadmap §10.4) |
| No sentence for a list with no row | "No account has an unpaid advisory fee." with the checkbox | Three sentences, and "Clear filters" (point 9) |
| The notes say a custody mode filter may need a server change | `GET /accounts` takes `custodyMode` | No server change for it |
| Status with Open, Closed and All | The route can ask for the Open accounts only | The `status` parameter of accounts-list-filters |

---

## Points confirmed

Accepted 2026-12-03 as recommended. Each point states the choice, written into the sections above, and the alternative that was not taken. Points 1 to 3 are the roadmap's "Also decide".

1. **The list opens on the Open accounts.** Recommended by the roadmap: a Closed account takes no action and is looked for rarely; the option All is one choice away. Alternative: every account, as today.
2. **The search matches the customer's name too, in one box, and is sent as the user types.** Recommended: the roadmap draws one box for both names, and the customers list already searches this way. Alternative: sent on Enter, with a button.
3. **Every filter is kept in the address, and a filter at its default is not.** Recommended by the roadmap for the address; leaving out the defaults keeps `/accounts` the address of the page as it opens, and keeps old addresses right. Alternative: every filter always written, with `status=Open` in each address.
4. **The customer's name is a link to the customer page.** Recommended: the row says whose account it is, and the next thing a user wants from that is the customer; the id is on the item. Alternative: plain text, as drawn, with one link a row.
5. **Custodial is a tag and External is plain text, on this page only for now.** Recommended: as drawn, and as the visual language names the tint; Custodial accounts are the ones the firm acts on, so they are the ones marked. The account page and the customer page take the tag with the page pass (UI8). Alternatives: both as tags; or the two other pages in this cut too.
6. **The cash balance has no code, and the Currency column stays.** Recommended: as drawn; a column of codes can be read down, and the Dashboard table By currency writes amounts the same way. Alternative: "1,250.50 NZD" in one cell and no Currency column.
7. **No path before the title.** Recommended: the nav beside the page shows the group, open, with Accounts marked, so "Customers and accounts /" would say it twice. A page under an account is another case, and Place order decides it (UI7). Alternative: the path as drawn, with the name of the group.
8. **The shared pager stays.** Recommended: 25 pages use it; a footer for this page alone would make two pagers, and a new pager for all is the page pass (UI8). Alternative: the footer as drawn, here first.
9. **Three sentences for a list with no row, and "Clear filters" whenever a filter is set.** Recommended: an empty table under four filters does not say whether the firm has no accounts or the filters hide them. Alternative: the one sentence of FA29, and no button.
10. **Both custody modes are always offered.** Recommended: a firm keeps the accounts of a custody mode it no longer allows, and the Custody column is shown to every firm today. Alternative: no Custody filter for a firm that allows one mode.
11. **The page does not sort, and has no choice of order.** Recommended: the server's order is by account name and then by customer (accounts-list-filters R7), and no parameter chooses another. Alternative: headers that sort, which need a parameter first.
12. **The acceptance ids are `AL`, in this file; D6 points here.** Recommended: as the other cuts of the roadmap. Alternative: the rules in D6.

---

## Still open

- A filter by Adviser for a TenantAdmin, and an Adviser column (accounts-list-filters, "Still open").
- A mark on an account that is being closed.
- A filter by currency.
- The number of accounts that match, beside the pager.
- A pager with "Page 1 of 5" in the footer of a table, for every list. The page pass keeps the shared pager as it is ([adviser-portal-page-pass.md](adviser-portal-page-pass.md), point 7), and leaves this open there.
- A path before the title of a page under an account: Place order (UI7).

---

## Changes to other docs

Made when this file was accepted (2026-12-03). Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | Routes, `/accounts`: the list with its filters, by this file. D6: the columns and the filters of `/accounts` are AL1–AL12; the rest of D6 (`/accounts/:id`, FA29) stays. "Account custody mode": "No filter control for custody mode" goes; D16 keeps its three pages, and names the tag on the list (AL7). A section "Accounts list" that points here. History row |
| [adviser-portal-advisory-fees.md](adviser-portal-advisory-fees.md) | "Accounts list": the checkbox is one of the filters of this file, the list holds the Open accounts by default, and the sentence with no row is the first case of "No row". FA29 keeps its text. History row |
| [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) | "Still open": the path before the title is decided for the accounts list (none), and stays open for Place order |
| [adviser-portal-visual-language.md](adviser-portal-visual-language.md) | "Tokens", `--primary-subtle`: the Custodial tag is `CustodyTag`, first used on the accounts list. History row |
| [README.md](README.md) | The row of this file: accepted. The row of the roadmap says so |
| [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) | UI6 and §8 step 7: accepted. §10.4 becomes a pointer to this file |
| [docs/README.md](../README.md) | The roadmap row: UI6 accepted |
| [features/accounts.md](../features/accounts.md) | §9 and "Still open": the accounts list of the Adviser Portal is this file. Its rules change by [accounts-list-filters](../features/accounts-list-filters.md), not by this file |
| [glossary.md](../glossary.md) | None: no new term |

## History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/adviser-portal/adviser-portal-accounts-list.md`).

| Date | With | Section |
| --- | --- | --- |
| 2026-12-03 | [adviser-portal-page-pass](adviser-portal-page-pass.md) | Still open: the custody tag of the account page and the customer page is PP7 there; the shared pager stays, and "Page 1 of 5" stays open |
| 2026-12-04 | [adviser-portal-control-widths](adviser-portal-control-widths.md) | Filters: each field of the row is `standard` |
