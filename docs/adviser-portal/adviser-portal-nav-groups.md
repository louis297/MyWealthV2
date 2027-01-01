---
title: Adviser Portal — Nav groups
status: accepted
language: en
created: 2026-12-03
updated: 2027-01-01
related:
  - adviser-portal-due-diligence.md
  - README.md
  - adviser-portal.md
  - adviser-portal-dashboard.md
  - adviser-portal-visual-language.md
  - adviser-portal-period-close.md
  - adviser-portal-ledger-check.md
  - adviser-portal-fees.md
  - frontend-conventions.md
  - frontend-implementation-notes.md
  - ../glossary.md
  - ../roadmaps/adviser-portal-interface-roadmap.md
  - ../adr/0003-react-redux-typescript-vite-tailwind-frontend.md
  - adviser-portal-page-structure.md
  - ../features/compliance-role.md
---

# Adviser Portal — Nav groups

Portal cut for the nav of the Adviser Portal. It is item **UI2** of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md), step 2 of its §8. It owns the nav: which items it has, their groups and their order, how a group folds, and the menu on the user's name. It owns no page: a page contract keeps its own rows, and says only that its page has a nav item and who sees it.

Before this cut the nav was one flat list of 25 items, under the label "Navigate". The order was set item by item, by the spec that added each one ("after Transactions", "under Fees"), so no document stated the whole order and a user read the list from the top to find a page. The design review of 2026-12-03 chose named groups that fold (roadmap K5).

This cut needs **no server change**: no route, field, permission, problem code or BFF prefix. So it is a portal spec and not a Feature Spec (roadmap §1).

**Status is `accepted`** (2026-12-03), landed 2026-12-03. It is the build contract of UI2. "Points confirmed" lists what this file decides beyond the roadmap.

Decided by the roadmap, and written as rules here: the groups by kind of work (Q6); the icons and the icon rail stay (Q3); Profile moves to a menu on the user's name (Q4); every group starts open, the state is kept in the browser, and the group of the current page is always open (Q5).

---

## Current slice

**In**

- The nav items in seven named groups, with one order, stated in "Groups".
- A group that folds and opens from its label, with the state kept in the browser.
- The count on the label of a folded group.
- Which nav item is the current one on a page that has no item of its own.
- A menu on the user's name in the header, with Profile and Sign out. Profile leaves the nav.
- The rule for a later spec that adds a nav item.

**Out**

- The look of the nav: its colours are the tokens of the [visual language](adviser-portal-visual-language.md) (`--sidebar…`, `--count`). This file adds no token.
- Who sees an item. Every item is shown to the roles that see it today.
- The label, the icon and the route of an item. None changes.
- The three counts: which they are, who sees them and the calls that read them (Dashboard contract D88, D90, D103).
- The page title. Each page keeps its own ("The page title").
- The words and the layout of any page, the Profile page included.
- A search over the nav, and a keyboard shortcut for an item.
- The nav of the Customer Portal and of the Back Office.
- Any server change.

---

## Routes

None is added or changed. `/profile` keeps its route and its roles; it is reached from the user menu.

---

## Session

Unchanged. BFF cookie. Missing / dead session → authorize flow. Wrong role → `/forbidden`. Sign out is the same call as today ([adviser-portal.md](adviser-portal.md) C13).

---

## Groups

The nav shows these groups, top to bottom, and the items of each in this order. This table is the one place that states the order.

The nav is the first level of navigation of the portal. The second level is the *secondary navigation*, the page tabs of one subject, which [adviser-portal-page-structure.md](adviser-portal-page-structure.md) owns: a tab is not a nav item and is not in this table.

| Group | Id | Item | Route | Who | Count |
| --- | --- | --- | --- | --- | --- |
| Overview | `overview` | Dashboard | `/dashboard` | TenantAdmin, Adviser | |
| | | Reports | `/reports` | TenantAdmin, Adviser, ComplianceOfficer | A ComplianceOfficer sees the one report the server lists to the role, the Due Diligence Register ([compliance-role.md](../features/compliance-role.md) R13, R23; accepted 2026-12-17, landed 2026-12-17) |
| Customers and accounts | `customers` | Customers | `/customers` | TenantAdmin, Adviser, ComplianceOfficer | Due diligence records waiting for a decision, for a TenantAdmin (DD24 of [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md); accepted 2026-12-14, landed 2026-12-14) |
| | | Accounts | `/accounts` | TenantAdmin, Adviser | |
| | | Portfolios | `/portfolios` | TenantAdmin, Adviser | |
| | | Advice records | `/advice-records` | TenantAdmin, Adviser, ComplianceOfficer | None ([adviser-portal-advice-records.md](adviser-portal-advice-records.md); accepted and landed 2026-12-23) |
| | | Advice reviews | `/advice-reviews` | TenantAdmin, Adviser, ComplianceOfficer | The open advice review reasons in the caller's scope ([advice-review.md](../features/advice-review.md) R43; accepted and landed 2026-12-24) |
| Compliance | `compliance` | Screening hits | `/screening-hits` | A holder of the compliance permissions: a ComplianceOfficer, and a TenantAdmin of a Tenant that does not reserve compliance | The hits not decided, `Open` or `NotAMatchProposed`, for the same callers ([adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md); accepted 2026-12-17) |
| | | Review reasons | `/review-reasons` | TenantAdmin, Adviser, ComplianceOfficer | The open review reasons the caller may read, for the same roles ([adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md); accepted 2026-12-17) |
| | | Alerts | `/monitoring-alerts` | A holder of the compliance permissions | The open alerts of account monitoring, for the same callers ([adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md); accepted 2026-12-18) |
| | | Suspicion records | `/suspicion-records` | A holder of the compliance permissions | None, ever ([adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md); accepted 2026-12-18) |
| | | Reliance arrangements | `/reliance-arrangements` | TenantAdmin, Adviser, ComplianceOfficer | None ([adviser-portal-due-diligence-reliance.md](adviser-portal-due-diligence-reliance.md); accepted 2026-12-18) |
| Trading | `trading` | Orders | `/orders` | TenantAdmin, Adviser | |
| | | Rebalances | `/rebalances` | TenantAdmin, Adviser | |
| | | Trade settlements | `/trade-settlements` | TenantAdmin | |
| | | Transactions | `/transactions` | TenantAdmin, Adviser | |
| Cash and bank | `cash-and-bank` | Bank receipts | `/statement-lines` | TenantAdmin | |
| | | Bank reconciliation | `/bank-reconciliations` | TenantAdmin | |
| | | Withdrawals | `/withdrawals` | TenantAdmin, Adviser | |
| | | Bank account checks | `/nominated-bank-accounts` | TenantAdmin | |
| Custody | `custody` | Custody movements | `/custody-movements` | TenantAdmin | In suspense (D90) |
| | | Custodian reconciliation | `/custodian-reconciliations` | TenantAdmin | |
| | | Transfers | `/transfers` | TenantAdmin, Adviser | Waiting for approval, for a TenantAdmin (D88) |
| | | Corporate actions | `/corporate-actions` | TenantAdmin, Adviser | |
| Managed funds | `managed-funds` | Funds | `/managed-funds` | TenantAdmin, ComplianceOfficer | The Open funds whose unit price is held, for a TenantAdmin ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) FU1, FU2; accepted and landed 2026-12-27) |
| | | Unit dealing | `/dealing-instructions` | TenantAdmin, Adviser, ComplianceOfficer | None ([adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md) UD12; accepted and landed 2026-12-27) |
| | | Fund tax | `/fund-tax` | TenantAdmin, ComplianceOfficer | The open fund tax quarters of the Open funds, for a TenantAdmin ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) FT24; accepted and landed 2027-01-01). The item is of [adviser-portal-fund-income.md](adviser-portal-fund-income.md) (FI1; accepted and landed 2027-01-01) |
| | | Fund updates | `/fund-updates` | TenantAdmin, Adviser, ComplianceOfficer | None ([adviser-portal-fund-update.md](adviser-portal-fund-update.md) UP1; accepted and landed 2027-01-01) |
| | | Fund limits | `/fund-limits` | TenantAdmin, ComplianceOfficer | The limit breaches of the Open funds that nobody assessed, for a TenantAdmin ([adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) FL1, FL2; accepted 2027-01-01, not landed) |
| Ledger | `ledger` | Adjustments | `/adjustments` | TenantAdmin | Waiting for approval (D103) |
| | | Period close | `/period-close` | TenantAdmin | |
| | | Ledger check | `/ledger-check` | TenantAdmin | |
| Firm setup | `firm-setup` | Fees | `/fees` | TenantAdmin, Adviser | |
| | | Interest | `/interest/rates` | TenantAdmin, Adviser | |
| | | Advisers | `/advisers` | TenantAdmin | |
| | | Disclosure statement | `/disclosure-statement` | TenantAdmin, Adviser, ComplianceOfficer | None ([adviser-portal-disclosure.md](adviser-portal-disclosure.md); accepted and landed 2026-12-24) |
| | | Migration batches | `/migration-batches` | TenantAdmin | |

Rules:

- The "Who" column is what the portal does today, written down. It is not changed here, and the page contract of each item stays its owner.
- The item Advice records added one item for a TenantAdmin, an Adviser and a ComplianceOfficer ([adviser-portal-advice-records.md](adviser-portal-advice-records.md) AR16; accepted and landed 2026-12-23): the numbers of the next rule are with it.
- The item Advice reviews adds one more item for the same three roles, after Advice records ([advice-review.md](../features/advice-review.md) R43; accepted and landed 2026-12-24): the numbers of the next rule are with it.
- The item Disclosure statement adds one item for a TenantAdmin, an Adviser and a ComplianceOfficer, in Firm setup after Advisers ([adviser-portal-disclosure.md](adviser-portal-disclosure.md) DS1; accepted and landed 2026-12-24): the numbers of the next rule are with it.
- The group Managed funds, after Custody and before Ledger, adds Funds for a TenantAdmin and a ComplianceOfficer and Unit dealing for those two and an Adviser ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) FU1; [adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md) UD12; accepted and landed 2026-12-27): the numbers of the next rule are with it.
- Fund tax is third in the group Managed funds, after Unit dealing, for a TenantAdmin and a ComplianceOfficer ([adviser-portal-fund-income.md](adviser-portal-fund-income.md) FI1; accepted and landed 2027-01-01). Its count is of [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md). The numbers of the next rule are with it.
- Fund updates is fourth in the group Managed funds, after Fund tax, for a TenantAdmin, an Adviser and a ComplianceOfficer, with no count: nothing of a fund update waits for a person ([adviser-portal-fund-update.md](adviser-portal-fund-update.md) UP1; accepted and landed 2027-01-01). The numbers of the next rule are with it.
- Fund limits is fifth and last in the group Managed funds, after Fund updates, for a TenantAdmin and a ComplianceOfficer ([adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) FL1; accepted 2027-01-01, not landed). The numbers of the next rule are with it.
- A group with no item the user sees is not shown. A TenantAdmin sees nine groups and 37 items; one of a Tenant that reserves compliance sees nine groups and 34 items, and in "Compliance" only Review reasons and Reliance arrangements ([adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md); accepted 2026-12-17; [adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md); accepted 2026-12-17; [adviser-portal-due-diligence-reliance.md](adviser-portal-due-diligence-reliance.md); accepted 2026-12-18). An Adviser sees eight groups and 20 items, "Managed funds" with Unit dealing and Fund updates only, "Compliance" with Review reasons and Reliance arrangements only; "Ledger" is not shown. A ComplianceOfficer sees five groups and 15 items, Reports, Customers, Advice records, Advice reviews, Screening hits, Review reasons, Alerts, Suspicion records, Reliance arrangements, Funds, Unit dealing, Fund tax, Fund updates, Fund limits and Disclosure statement ([adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md); accepted 2026-12-18; [adviser-portal-due-diligence-reliance.md](adviser-portal-due-diligence-reliance.md); accepted 2026-12-18), and lands on `/customers` after sign-in ([compliance-role.md](../features/compliance-role.md) R23; accepted 2026-12-17, landed 2026-12-17).
- The label "Navigate" is gone. The mark and the name "Adviser Portal" at the head of the nav stay.
- Profile is not a nav item ("The user menu").
- The groups and their items are one list, `src/layouts/navGroups.ts`, which `ShellLayout` draws. No other file places an item.
- **A later spec that adds a nav item** names its group and its place in the table above, in the same change. It does not say "after" another item in its own file. A spec that adds a view to a subject that has an item adds a tab to the subject's secondary navigation, by page structure PS8, and no nav item.
- The item "Interest" was "Interest rates" until its page got the tabs Rates and Runs (page structure PS28, 2026-12-04).

---

## Folding

- The label of a group is a button with a chevron. It has `aria-expanded`, and it names the list it controls.
- Pressing the label of an open group folds it: its items are not shown and cannot be reached with the keyboard. Pressing it again opens it.
- **Every group is open on the first visit.**
- **The state is kept in the browser**, in `localStorage` under `adviser-portal-nav-folded`: the ids of the folded groups as a JSON list. It is not a token, so the storage rule of [frontend-conventions.md](frontend-conventions.md) allows it. It belongs to the browser, not to the user: two people who share a browser share it.
- A value that cannot be read, or an id that is no group, is ignored: the group is open.
- **The group that holds the current item is open, whatever is kept.** Its label does not fold it while the user is on a page of that group: the button is there, with `aria-disabled`. The kept state is not changed by this, so a group the user folded is folded again once the user is on a page of another group.

---

## Counts

- An item shows its count as today: beside the label, on the fill `count`, only when above 0 (visual language VL7). The shell reads six counts: the three of D88, D90 and D103, the count of the item Customers (DD24), the count of the item Screening hits ([adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md); accepted 2026-12-17), the count of the item Review reasons ([adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md); accepted 2026-12-17), the one count an Adviser has, and the count of the item Alerts, seven in all ([adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md); accepted 2026-12-18). Suspicion records shows no count, ever, and is in no sum. Nor does Reliance arrangements ([adviser-portal-due-diligence-reliance.md](adviser-portal-due-diligence-reliance.md); accepted 2026-12-18). The item Advice reviews shows the count of `GET /advice-review-reasons?status=Open&pageSize=1`, the eighth count of the shell and the second that an Adviser has ([advice-review.md](../features/advice-review.md) R43; accepted and landed 2026-12-24). The item Funds shows a count to a TenantAdmin, the ninth of the shell: the funds of `GET /managed-funds?enabledOnly=true&pageSize=100` whose `unit.heldDate` is not `null`. It is the one count that is not a `totalCount` ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) FU2; accepted and landed 2026-12-27).
- The open pricing errors of the funds are read from the call of the count of Funds and are shown on no nav item and in no folded group ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) PE27; accepted and landed 2026-12-29).
- The item Fund tax shows a count to a TenantAdmin, the tenth of the shell: the sum of `openFundTaxQuarters` over the funds of the call of the count of Funds. No call is added: the shell sends that one once, whatever the number of counts that are read from it. A ComplianceOfficer has no count, since the role releases no quarter and records no payment ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) FT24; accepted and landed 2027-01-01).
- The item Fund limits shows a count to a TenantAdmin, the eleventh of the shell: the sum of `unassessedLimitBreaches` over the funds of the same call. No call is added. It counts the breaches that nobody assessed and not the open ones, since an assessment is what a person does to a breach. A ComplianceOfficer has no count, since the role assesses none ([adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) FL2; accepted 2027-01-01, not landed).
- **A folded group shows one count** beside its chevron: the sum of the counts of its items that the user sees, on the fill `count`, only when above 0. "Custody" folded shows the transfers that wait for approval plus the movements in suspense.
- An open group shows no count on its label. Its items show them.

---

## The icon rail

The nav still folds to a rail of icons, from the same control and with the same state as today.

- Each item keeps its icon, and its label as a tooltip.
- **On the rail every item the user sees is shown, whatever the folded state of its group.** A group that is folded would otherwise hide pages the rail has no way to open.
- The group labels and the counts are not shown on the rail, as the label "Navigate" and the counts are not today. A thin line separates one group from the next.
- On a narrow window the nav opens as a sheet, as today. The sheet shows the groups as the full nav does.

---

## The current item

The current item has the ground `sidebar-accent`, and its link has `aria-current`. An item is current when the path is its route or starts with its route and a `/`, with two additions, three exceptions, and the pages of a ComplianceOfficer below:

| Path | Current item | Why |
| --- | --- | --- |
| `/interest/runs`, `/interest/runs/:id` | Interest | The runs are the tab Runs of the Interest page (D60; page structure PS28) |
| `/ledger-replays`, `/ledger-replays/:id` | Ledger check | The records are the tab Replay records of the Ledger check page (LC1; page structure PS29) |
| `/managed-funds/:id/tax` and every path under it | Fund tax, and not Funds | An exception: the tax of a fund is the page of the item Fund tax, although its route starts with that of Funds. An item can so take the paths `/managed-funds/:id/<subject>` of its subject from Funds ([adviser-portal-fund-income.md](adviser-portal-fund-income.md) FI2; page structure PS38; accepted and landed 2027-01-01) |
| `/managed-funds/:id/fund-updates` and every path under it | Fund updates, and not Funds | The same exception, for the fund updates of a fund ([adviser-portal-fund-update.md](adviser-portal-fund-update.md) UP2; page structure PS39; accepted and landed 2027-01-01) |
| `/managed-funds/:id/limits` and every path under it | Fund limits, and not Funds | The same exception, for the limits of a fund ([adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) FL1; page structure PS40; accepted 2027-01-01, not landed) |

The item of a subject is current on every tab of its secondary navigation: a tab whose route does not start with the route of the item is an addition of this table. Before this cut neither page marked an item. With groups that fold, the group of these two pages must be known, so that it is open.

For a ComplianceOfficer, who has no item Accounts, Transactions, Withdrawals or Transfers, the item Customers is current on `/accounts/:id` and its tabs, `/transactions/:id`, `/withdrawals/:id` and `/transfers/:id`: the role reaches them from a Customer ([adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) CO7; accepted 2026-12-18). For the other roles these paths mark the item they mark today.

`/profile`, `/forbidden` and `/session` have no current item, and no group is opened for them.

---

## The user menu

In the header, in place of the user's name as text and the "Sign out" button:

- A button that shows the user's name. It opens a menu.
- The menu has **Profile**, a link to `/profile`, and **Sign out**, which starts the sign-out of today.
- Profile is in the menu for the roles that may open `/profile` (TenantAdmin, Adviser). A leftover session of another role has Sign out only. A ComplianceOfficer may open it too ([compliance-role.md](../features/compliance-role.md) R23; accepted 2026-12-17, landed 2026-12-17).
- The role badge and the theme toggle stay in the header, beside the button, as today. So do the firm's name and the tenant code at the left.

---

## The page title

**Each page keeps its title.** The mockups draw the title in the header bar. It is not moved:

- A page draws its title with `PageHeading`, which also holds a description and the action buttons of the page. 78 pages use it.
- The header already holds the firm's name, the tenant code, the user menu, the role and the theme toggle.
- Nothing in UI3 to UI8 needs the title in the bar. The line the mockup of the Dashboard draws beside the title is the description of `PageHeading`.

---

## Acceptance (NG)

| ID | Behaviour |
| --- | --- |
| NG1 | The nav of a TenantAdmin shows the nine groups of "Groups" in that order, each with its label, and under each its items in that order: 37 items ([adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md); accepted 2026-12-17; [adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md); accepted 2026-12-17; [adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md); accepted 2026-12-18; [adviser-portal-due-diligence-reliance.md](adviser-portal-due-diligence-reliance.md); accepted 2026-12-18). There is no label "Navigate". Each item has the label, the icon and the route it has today. The item Disclosure statement is with them ([adviser-portal-disclosure.md](adviser-portal-disclosure.md); accepted and landed 2026-12-24). |
| NG2 | An item is shown to the roles of "Groups", which are those of today. A group with no item the user sees is not shown: an Adviser sees eight groups and 20 items, and no "Ledger"; in "Compliance" only Review reasons and Reliance arrangements ([adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md); accepted 2026-12-17; [adviser-portal-due-diligence-reliance.md](adviser-portal-due-diligence-reliance.md); accepted 2026-12-18). A leftover session of another role sees no group and no item. A ComplianceOfficer sees the group Overview with Reports, and the group Customers and accounts with Customers, Advice records and Advice reviews ([compliance-role.md](../features/compliance-role.md) R23; accepted 2026-12-17, landed 2026-12-17), and the group Compliance with Screening hits, Review reasons, Alerts, Suspicion records and Reliance arrangements. The items Alerts and Suspicion records are shown to a caller whose `compliancePermissions` is `true`, and to no other ([adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md); accepted 2026-12-18). The item Screening hits is shown to a caller whose `compliancePermissions` is `true`, and to no other ([adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md); accepted 2026-12-17); the item Review reasons to a TenantAdmin, an Adviser and a ComplianceOfficer ([adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md); accepted 2026-12-17), and so is the item Reliance arrangements, last in the group ([adviser-portal-due-diligence-reliance.md](adviser-portal-due-diligence-reliance.md); accepted 2026-12-18). The item Advice reviews is shown to a TenantAdmin, an Adviser and a ComplianceOfficer, after Advice records ([advice-review.md](../features/advice-review.md) R43; accepted and landed 2026-12-24). The item Disclosure statement is shown to a TenantAdmin, an Adviser and a ComplianceOfficer, in Firm setup after Advisers; for a ComplianceOfficer it is the one item of that group ([adviser-portal-disclosure.md](adviser-portal-disclosure.md); accepted and landed 2026-12-24). The item Funds is shown to a TenantAdmin and a ComplianceOfficer, and Unit dealing to those two and an Adviser ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) FU1; [adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md) UD12; accepted and landed 2026-12-27). The item Fund tax is shown to a TenantAdmin and a ComplianceOfficer, third in the group Managed funds ([adviser-portal-fund-income.md](adviser-portal-fund-income.md) FI1; accepted and landed 2027-01-01). The item Fund updates is shown to a TenantAdmin, an Adviser and a ComplianceOfficer, fourth in that group ([adviser-portal-fund-update.md](adviser-portal-fund-update.md) UP1; accepted and landed 2027-01-01). The item Fund limits is shown to a TenantAdmin and a ComplianceOfficer, fifth in that group ([adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) FL1; accepted 2027-01-01, not landed). |
| NG3 | The label of a group is a button with `aria-expanded`. Pressing the label of an open group that does not hold the current item folds it: its items are not shown. Pressing it again shows them. |
| NG4 | With nothing kept, every group is open. Folding a group writes its id to `localStorage` under `adviser-portal-nav-folded`; opening it removes the id. A nav drawn again with that value shows the same groups folded. A value that is not a JSON list, and an id that is no group, are ignored. |
| NG5 | The group that holds the current item is open whatever is kept, and pressing its label does not fold it. When the user goes to a page of another group, a group that is kept as folded is folded again. |
| NG6 | The current item is the one of "The current item": by the path as today, with `/interest/runs` and `/interest/runs/:id` marking Interest ("Interest rates" until 2026-12-04) and `/ledger-replays` and `/ledger-replays/:id` marking Ledger check. `/managed-funds/:id/tax` and the paths under it mark Fund tax and not Funds ([adviser-portal-fund-income.md](adviser-portal-fund-income.md) FI2; accepted and landed 2027-01-01). `/managed-funds/:id/fund-updates` and the paths under it mark Fund updates and not Funds ([adviser-portal-fund-update.md](adviser-portal-fund-update.md) UP2; accepted and landed 2027-01-01). `/managed-funds/:id/limits` and the paths under it mark Fund limits and not Funds ([adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) FL1; accepted 2027-01-01, not landed). On `/profile` no item is current. |
| NG7 | Transfers, Custody movements and Adjustments show their count as before (D88, D90, D103, VL7), and Customers shows the count of DD24 for a TenantAdmin, from those four calls and no other; Screening hits shows the count of `GET /screening-hits?status=Open,NotAMatchProposed&pageSize=1` to a holder of the compliance permissions, the fifth call, which the shell sends for no other caller ([adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md); accepted 2026-12-17); Review reasons shows the count of `GET /review-reasons?status=Open&pageSize=1` to a TenantAdmin, an Adviser and a ComplianceOfficer, the sixth call ([adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md); accepted 2026-12-17); Alerts shows the count of `GET /monitoring-alerts?status=Open&pageSize=1` to a holder of the compliance permissions, the seventh call, and Suspicion records shows none and is in no sum ([adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md); accepted 2026-12-18); nor does Reliance arrangements ([adviser-portal-due-diligence-reliance.md](adviser-portal-due-diligence-reliance.md); accepted 2026-12-18). A folded group shows the sum of the counts of its items on the fill `count`, when above 0; with a sum of 0 it shows none. An open group shows no count on its label. An Adviser sees no count on any item or group but Advice reviews, Review reasons and the groups that hold them. The count of Customers is shown to a caller whose `compliancePermissions` is `true`, a ComplianceOfficer among them, and not to a TenantAdmin of a Tenant that reserves compliance, who sends no such call ([compliance-role.md](../features/compliance-role.md) R24; accepted 2026-12-17, landed 2026-12-17). Advice reviews shows the count of `GET /advice-review-reasons?status=Open&pageSize=1` to the three roles that see the item, the eighth call, and the second that the shell sends for an Adviser ([advice-review.md](../features/advice-review.md) R43; accepted and landed 2026-12-24). Funds shows the number of Open funds whose unit price is held to a TenantAdmin, from the ninth call, which the shell sends for no other caller ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) FU2; accepted and landed 2026-12-27). Fund tax shows the sum of the open fund tax quarters of the Open funds to a TenantAdmin, from the ninth call and no other ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) FT24; accepted and landed 2027-01-01). Fund limits shows the sum of the limit breaches of the Open funds that nobody assessed to a TenantAdmin, from that same call ([adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) FL2; accepted 2027-01-01, not landed). |
| NG8 | On the icon rail every item the user sees is shown with its icon and its label as a tooltip, also the items of a group that is kept as folded. The group labels and the counts are not shown. |
| NG9 | The header shows the user's name as a button. It opens a menu with "Profile", a link to `/profile`, and "Sign out", which starts the end of the session as before (C13). The nav has no Profile item, and the header has no "Sign out" button outside the menu. A leftover session of a role that may not open `/profile` has "Sign out" only. |
| NG10 | The header shows the firm's name, the tenant code, the role and the theme toggle as before. Each page shows its own title as before. |
| NG11 | No route, call, permission, role gate, label of an item or word of a page changes. `/profile` renders as before for a TenantAdmin and an Adviser. |

---

## Tests

The portal tests of `src/AdviserPortal` are the executable form of these rules. All are in `src/layouts/ShellLayout.test.tsx` unless a file is named:

| Rows | Where |
| --- | --- |
| NG1, NG2 | "ShellLayout nav groups": one test holds the whole order, the labels of the groups and the label and route of each link, for a TenantAdmin and for an Adviser. No other test asserts that one item comes after another |
| NG3, NG4 | The same block: `aria-expanded` and the links in the document before and after a press; the value in `localStorage`; a shell drawn with a kept value, with a value that cannot be read and with an id that is no group |
| NG5, NG6 | The same block: a shell drawn on a page of a group that is kept as folded, a press on its label, a visit to a page of another group; the current item at each path, by `aria-current` |
| NG7 | "ShellLayout nav counts", with the three list calls answered: the count in an item, the sum on a folded group, none on an open one, and the calls sent. The counts of the items are also in `InKindTransfers.test.tsx` and `AdjustmentRequests.test.tsx`, unchanged |
| NG8 | "ShellLayout icon rail": the items in the document after the nav is folded to the rail |
| NG9, NG10 | "ShellLayout user menu" |
| NG11 | Every other portal test, unchanged: each group is open when nothing is kept, so the tests of other features that draw the shell find their nav item as before |

Not asserted by a test: the width of the nav, a colour, the tooltip of an item on the rail, and what the rail looks like beyond the items it holds. The test environment has no layout. The full nav, the rail with its tooltips, the user menu and the sheet of a narrow window were looked at in a browser, in both themes, before the cut landed (2026-12-03), with the calls answered from fixtures.

---

## Where this differs from the mockups

| Mockup | The portal | This file |
| --- | --- | --- |
| A nav with no icons | Every item has an icon, and the nav folds to an icon rail | The icons and the rail stay (roadmap Q3). The rail shows every item, whatever is folded |
| The groups "Period end" and "Admin" | — | "Ledger" and "Firm setup", by kind of work (roadmap Q6) |
| The group "Clients" | The glossary keeps "Client" for the firm, the Tenant. A person with accounts is a Customer, on every page of the portal | "Customers and accounts" (point 1) |
| The page title in the header bar | Each page draws its title with `PageHeading`, with a description and its action buttons; 78 pages | Each page keeps its title (point 8) |
| No place for Profile | A nav item | The user menu (roadmap Q4) |
| A nav 220 px wide, with items of 13 px | The `Sidebar` component, 16 rem wide | The width and the size of an item are not changed |
| A folded group drawn; the group of the current page not drawn folded | — | The group of the current page cannot be folded (roadmap Q5, point 4) |

---

## Points confirmed

Accepted 2026-12-03 as recommended. Each point states the choice, written into the sections above, and the alternative that was not taken.

1. **The second group is "Customers and accounts", not "Clients".** Recommended: this refines roadmap Q6, which took the name as drawn. The glossary keeps "Client" for the contracted firm and says it is not the Customer, and every page of the portal says "Customer". A group named "Clients" over an item named "Customers" uses two words for one thing. Alternative: "Clients", as drawn, with a line in the glossary that the nav label is an exception.
2. **The items of a group are in the order drawn.** Recommended: nothing in the review questioned it. Alternative: the item most used first in each group, which nobody has measured.
3. **The state is one key in `localStorage`, for the browser.** Recommended: it is the store the theme choice uses, it needs no server change, and the state is not private. Alternative: a setting of the user on the server, which follows the user to another browser and needs a Feature Spec.
4. **The group of the current page cannot be folded.** Recommended: roadmap Q5 says it is always open. A folded group that holds the current page hides where the user is. Alternative: any group folds, and the label of a folded group that holds the current page is marked.
5. **A visit does not change the kept state.** Recommended: a group the user folded is folded again when the user leaves it, so the nav is as the user set it. Alternative: a visit opens the group for good, and the user folds it again by hand.
6. **The rail shows every item.** Recommended: the rail has no group labels, so a folded group could not be opened from it. Alternative: the rail follows the folded state, and a user who folded a group loses its pages on the rail.
7. **Interest runs marks Interest rates, and the ledger replay records mark Ledger check.** Recommended: both pages are reached from that item, and a page with no current item would open no group. Alternative: no current item, as today, and the group stays as kept.
8. **Each page keeps its title.** Recommended: the title sits with the description and the action buttons of the page, on 78 pages, and the tests of each find it there. Moving it gains about 40 px of height. Alternative: the title in the header bar, drawn there by `PageHeading` through the shell, with the firm's name moved to the head of the nav.
9. **The role badge and the theme toggle stay beside the user menu.** Recommended: the role is a fact the user reads, not an action, and roadmap §2 keeps the toggle. Alternative: both inside the menu, which hides the role.
10. **A later spec places its item in this file.** Recommended: the order is stated once, and a new item does not start the spread again. Alternative: each spec names a neighbour, as before.
11. **One test holds the whole order.** Recommended: the three tests of a neighbour each fail when any item is added between the two. Alternative: keep a test per neighbour.

---

## Still open

- A mark on the rail for a group that has a count. The rail shows no count today.
- Bank reconciliation and Custodian reconciliation have the same icon, which reads as one item twice on the rail.
- A search over the nav.
- The folded state as a setting of the user on the server.

---

## Changes to other docs

Made when this file was accepted (2026-12-03). Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [adviser-portal.md](adviser-portal.md) | C2 and C3: the nav items are in their groups (NG1, NG2), and Profile is in the user menu (NG9). C13: Sign out is in the user menu |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | D59: "in the nav", not "under Fees in the nav". "Ledger check": the place of the item is that of this file, not "after Period close". The rows that name a nav item with no place (D34, D42, D46, D51, D64, D71, D76, D80, D88, D90, D91, D103) do not change. History row |
| [adviser-portal-period-close.md](adviser-portal-period-close.md) | The "Nav" line under "Routes", CL1 and point 12: the item is in the group "Ledger" of this file, not "after Transactions". A History section with its first row |
| [adviser-portal-ledger-check.md](adviser-portal-ledger-check.md) | The "Nav" line under "Routes", LC1 and point 3: the item is in the group "Ledger" of this file, not "after Period close". The records mark the item (NG6). A History section with its first row |
| [adviser-portal-fees.md](adviser-portal-fees.md) | The "Nav" line under "Routes": the item is in the group "Firm setup" of this file, not "after Portfolios". History row |
| [adviser-portal-portfolios.md](adviser-portal-portfolios.md), [adviser-portal-reports.md](adviser-portal-reports.md), [adviser-portal-advisory-fees.md](adviser-portal-advisory-fees.md) | None. Each names its item and who sees it, and no place. Roadmap UI2 listed them to be checked |
| [frontend-implementation-notes.md](frontend-implementation-notes.md) | §6 "Shell": a line that the nav and the header are those of this file |
| [README.md](README.md) | The row of this file: accepted. The row of the roadmap says so |
| [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) | UI2 and §8 step 2: accepted. §10.2 becomes a pointer to this file |
| [docs/README.md](../README.md) | The roadmap row: UI2 accepted |
| [glossary.md](../glossary.md) | Nav group |

---

## History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/adviser-portal/adviser-portal-nav-groups.md`).

| Date | With | Section |
| --- | --- | --- |
| 2026-12-03 | [adviser-portal-accounts-list](adviser-portal-accounts-list.md) | Still open: the accounts list has no path before the title |
| 2026-12-03 | [adviser-portal-place-order](adviser-portal-place-order.md) | Still open: Place order has no path before the title either (its point 9), so the line about a path goes |
| 2026-12-04 | [adviser-portal-page-structure](adviser-portal-page-structure.md) | Groups: the nav is the first level of navigation and the page tabs the second; the item "Interest rates" is "Interest"; a later spec adds a nav item here or a tab there. The current item, NG6: the two additions are tabs of the page of their item |
| 2026-12-14 | [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) | Groups: the item Customers has a count for a TenantAdmin. Counts, NG7: four calls. Accepted, not landed |
| 2026-12-14 | [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) | Landed: the count of the item Customers for a TenantAdmin and the four calls of NG7 as built. No rule changed |
| 2026-12-17 | [compliance-role.md](../features/compliance-role.md) | Groups, NG2, NG7 and the user menu: the role ComplianceOfficer, with two items; the count of Customers follows `compliancePermissions`. Accepted, not landed |
| 2026-12-17 | [compliance-role.md](../features/compliance-role.md) | "Groups", NG2, NG7 and the user menu landed as written. No rule changed |
| 2026-12-17 | [adviser-portal-due-diligence-screening](adviser-portal-due-diligence-screening.md) | Groups: the group Compliance after "Customers and accounts", with the item Screening hits and its count; the numbers of groups and items of each role. Counts, NG1, NG2, NG7: five calls. Accepted, not landed |
| 2026-12-17 | [adviser-portal-due-diligence-screening](adviser-portal-due-diligence-screening.md) | The group Compliance, its item and the five counts landed as written. No rule changed |
| 2026-12-17 | [adviser-portal-due-diligence-review](adviser-portal-due-diligence-review.md) | Groups: the item Review reasons in the group Compliance, after Screening hits, with its count, for a TenantAdmin, an Adviser and a ComplianceOfficer; the numbers of groups and items of each role. Counts, NG1, NG2, NG7: six calls, and an Adviser has one count. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-review](adviser-portal-due-diligence-review.md) | The item Review reasons, its count and the six calls landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-account-monitoring](adviser-portal-account-monitoring.md) | Groups: the items Alerts, with its count, and Suspicion records, with none, in the group Compliance after Review reasons, for a holder of the compliance permissions; the numbers of items of a TenantAdmin and of a ComplianceOfficer. Counts, NG1, NG2, NG7: seven calls. Accepted, not landed |
| 2026-12-18 | [adviser-portal-account-monitoring](adviser-portal-account-monitoring.md) | The items Alerts and Suspicion records, the count of alerts and the seven calls landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-due-diligence-reliance](adviser-portal-due-diligence-reliance.md) | Groups: the item Reliance arrangements, with no count, last in the group Compliance, for a TenantAdmin, an Adviser and a ComplianceOfficer; the numbers of items of each role. Counts, NG1, NG2, NG7: no new call. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-reliance](adviser-portal-due-diligence-reliance.md) | The item Reliance arrangements, with no count, landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-compliance-officer-accounts](adviser-portal-compliance-officer-accounts.md) | The current item: Customers on the pages of an account, a Transaction, a withdrawal and a transfer, for a ComplianceOfficer. No item, group or count. Accepted, not landed |
| 2026-12-18 | [adviser-portal-compliance-officer-accounts](adviser-portal-compliance-officer-accounts.md) | The current item of the role landed as written. No rule changed |
| 2026-12-23 | [adviser-portal-advice-records](adviser-portal-advice-records.md) | "Groups": the item Advice records in Customers and accounts, with no count; the numbers of items of each role. Accepted, not landed |
| 2026-12-23 | [adviser-portal-advice-records](adviser-portal-advice-records.md) | The item Advice records landed. The numbers of items are with it |
| 2026-12-24 | [advice-review.md](../features/advice-review.md) | Groups: the item Advice reviews in the group Customers and accounts, after Advice records, with its count, for a TenantAdmin, an Adviser and a ComplianceOfficer. Counts, NG2, NG7: eight calls, and an Adviser has two. The numbers of items of each role change when it lands. Accepted, not landed |
| 2026-12-24 | [advice-review.md](../features/advice-review.md) | The item Advice reviews landed with its count. The numbers of items are with it; NG7: an Adviser has two counts |
| 2026-12-24 | [adviser-portal-disclosure.md](adviser-portal-disclosure.md) | Groups: the item Disclosure statement in Firm setup, after Advisers, with no count, for a TenantAdmin, an Adviser and a ComplianceOfficer; the numbers of items of each role. NG1, NG2. Accepted, not landed |
| 2026-12-24 | [adviser-portal-disclosure.md](adviser-portal-disclosure.md) | The item Disclosure statement landed. The numbers of items are with it |
| 2026-12-27 | [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) | Groups: the group Managed funds after Custody, with Funds and its count; the numbers of groups and items of each role. Counts, NG1, NG2, NG7: nine calls. Accepted, landed 2026-12-27 |
| 2026-12-27 | [adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md) | Groups: the item Unit dealing in the group Managed funds, with no count, for a TenantAdmin, an Adviser and a ComplianceOfficer. Accepted, landed 2026-12-27 |
| 2026-12-29 | [adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) | "Counts": the open pricing errors are read from the call of the count of Funds and shown on no nav item. Accepted, landed 2026-12-29 |
| 2027-01-01 | [adviser-portal-fund-income.md](adviser-portal-fund-income.md) | Groups: the item Fund tax, third in Managed funds, with no count; the numbers of items of a TenantAdmin and of a ComplianceOfficer. "The current item": the tax of a fund marks Fund tax. NG1, NG2, NG6. Accepted, landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) | "Groups", "Counts" and NG7: the count of the item Fund tax, for a TenantAdmin, from the call of the count of Funds. Accepted, landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-update.md](adviser-portal-fund-update.md) | Groups: the item Fund updates, fourth in Managed funds, with no count, for a TenantAdmin, an Adviser and a ComplianceOfficer; the numbers of items of each role. "The current item": the fund updates of a fund mark Fund updates. NG1, NG2, NG6. Accepted, landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-limits.md](adviser-portal-fund-limits.md) | Groups: the item Fund limits, fifth in Managed funds, for a TenantAdmin and a ComplianceOfficer; the numbers of items of each role. Counts: its count, from the call of the count of Funds. "The current item": the limits of a fund mark Fund limits. NG1, NG2, NG6, NG7. Accepted, not landed |
