---
title: Adviser Portal — Account pages for a compliance officer
status: accepted
language: en
created: 2026-12-17
updated: 2027-01-01
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal.md
  - adviser-portal-due-diligence.md
  - adviser-portal-account-monitoring.md
  - adviser-portal-nav-groups.md
  - adviser-portal-page-structure.md
  - adviser-portal-dashboard.md
  - ../roadmaps/kyc-roadmap.md
  - ../features/compliance-role.md
  - ../features/account-monitoring.md
  - ../features/accounts.md
  - ../features/withdrawals.md
  - ../features/in-kind-transfers.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../glossary.md
---

# Adviser Portal — Account pages for a compliance officer

Portal cut that lets a ComplianceOfficer read the accounts of a Customer and what moved on them. It is the ninth of the nine portal specs of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) §9.2, and it draws what roadmap candidate **KY15** left without a page. It consumes [features/compliance-role.md](../features/compliance-role.md), accepted and landed (2026-12-17). Backend contracts live in that Feature Spec. This file owns the page scope and the acceptance rows `CO` in the Adviser Portal. It depends on none of the eight specs before it and may land at any point after the role.

The role holds five reads of accounts and of what moves on them, "so that the subject of an alert can be opened" (compliance-role R12). The portal gives the role two nav items and the tab Due diligence, and every other route shows `/forbidden` (R23). So an officer who closes an alert about a deposit can read the alert and cannot open the deposit.

**No server change.** No route, prefix, table, permission or problem code. The role holds what it holds.

**Status is `accepted`** (2026-12-18), and it landed on 2026-12-18. The seven points of "Points confirmed" were confirmed as recommended on 2026-12-18, and the changes of "Changes to other docs" were made when it was accepted. No mockup was drawn for it: the pages exist, and the cut takes things off them for one role.

This cut draws no new block. It opens five pages that exist to a third role, read only, and takes off each page what the role cannot read or do.

Backend prerequisites (landed):

- `accounts.read`, `transactions.read`, `withdrawals.read`, `nominated-bank-accounts.read` and `in-kind-transfers.read` for a ComplianceOfficer, with the whole Tenant in scope (compliance-role R9, R12).
- `GET /users/customers` and `GET /users/customers/{id}` with `due-diligence.manage` (R10, R11).
- `GET /currencies`, for any signed-in caller.

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- On the customer page, for a ComplianceOfficer: the tabs **Accounts** and **Bank accounts** beside Due diligence, read only.
- The page of an account, with the tabs Overview, Holdings, Activity and Valuation, read only.
- The pages of one Transaction, of one withdrawal and of one transfer of securities, read only.
- The rule that, for the role, a page sends no call the role cannot make and shows no action.

**Out**

- A nav item for the role. The lists `/accounts`, `/transactions`, `/withdrawals` and `/transfers` stay closed to it: the role reaches an account through its Customer and what moved through the account or through an alert (point 2).
- The tabs Performance, Tax details and Reports of the customer page, and the tabs Advisory fee and Settings of the account page (point 3).
- The Dashboard and the net worth of the firm. `accounts.read` opens their reads; a page for the role is not asked for by anything it does.
- Any write. The role holds none on an account or on money (R9).
- Orders, rebalances, adjustments, corporate actions, bank receipts, the ledger and the firm setup. The role holds no read of them.
- A change for a TenantAdmin or an Adviser. Their pages are as they are.

---

## Routes

Routes in **bold** are new. Every other row is a route that exists and that the role may now open.

| Path | Who gains it | What the role sees |
| --- | --- | --- |
| **`/customers/:id/accounts`** | ComplianceOfficer | The tab Accounts of the customer page. For a TenantAdmin and an Adviser the route opens `/customers/:id`, which is that tab (PS4) |
| `/customers/:id/bank-accounts` | ComplianceOfficer | The tab Bank accounts, read only |
| `/accounts/:id` | ComplianceOfficer | The tab Overview |
| `/accounts/:id/holdings`, `/accounts/:id/activity`, `/accounts/:id/valuation` | ComplianceOfficer | The three tabs |
| `/accounts/:id/fund-tax` | ComplianceOfficer | The tax lines of the account, under the tab Holdings ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) FT32; accepted and landed 2027-01-01) |
| `/transactions/:id` | ComplianceOfficer | One Transaction |
| `/withdrawals/:id` | ComplianceOfficer | One withdrawal |
| `/transfers/:id` | ComplianceOfficer | One transfer of securities |

- For the role the customer page has three tabs, in this order: **Due diligence**, **Accounts**, **Bank accounts**. Since [adviser-portal-advice.md](adviser-portal-advice.md) (accepted and landed 2026-12-23) it has four: **Advice** is the second, read only. `/customers/:id` still opens Due diligence for the role (compliance-role R23).
- Every other route of the account page (`/accounts/:id/advisory-fee`, the Settings tab, the forms under an account) and every list shows `/forbidden` for the role, as today.
- On the pages of an account, of a Transaction, of a withdrawal and of a transfer the nav item Customers is current for the role: it has no item Accounts, and it came from a Customer.
- An id of another Tenant shows "Not found", as for every role.

---

## The rule of this cut

| ID | Rule |
| --- | --- |
| CR1 | **No call the role cannot make.** For a ComplianceOfficer a page sends only calls of these: the five reads, the Customer item and list, `GET /currencies`, `GET /tenants/by-code/{code}` and `GET /users/me`. A block whose read the role does not hold is not drawn, and its call is not sent. No page shows a 403 to the role. |
| CR2 | **No action.** For the role a page shows no button, link or form that writes: no "New account", "Close", "Reopen", "Place order", "Transfer", "Withdraw", "Reverse", "Approve", "Reject", "Cancel", "Add bank account" or "Verify". A link to a page the role cannot open is drawn as text. |
| CR3 | **Nothing else changes.** A block that is drawn for the role shows what it shows a TenantAdmin, field for field. The cut adds no word, no column and no tone. |
| CR4 | **By the role, in one place.** The gates of this cut ask the role, since the five reads are the role's own and no compliance permission (compliance-role R9). The list of what each page leaves out for the role is one constant beside the route gates, and the test of CO8 reads it. |

---

## What each page shows the role

### The customer page

| Tab | Shown | Left out |
| --- | --- | --- |
| Accounts | The table of the accounts of the Customer, each name a link to its page | "New account" |
| Bank accounts | The nominated bank accounts with their status | "Add bank account", and every action on an account |
| The header | The name, the email, the status and the badges; "Tell the firm" once [adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md) has landed | "Edit", "Disable" and "Enable", as today (compliance-role R23) |

### The page of an account

The header shows the name, the Customer as a link, the type, the custody tag, the currency, the status and the id. It shows no "Close" and no "Reopen". The notice of a closure is not drawn: its read takes a permission the role lacks.

| Tab | Shown | Left out |
| --- | --- | --- |
| Overview | The cash figures; the section "Value and return" of a Custodial account, or the chart of an External one; in "In progress", the open transfers and the open withdrawals | The open orders and the adjustments that wait, with their calls. With neither of the two tables that are left: "Nothing in progress." |
| Holdings | The table of holdings. Under it the read-only block Portfolio and advice, the assignments the account had with the advice link of each, from `GET /accounts/{id}/portfolio/assignments` ([adviser-portal-advice-records.md](adviser-portal-advice-records.md) AR26; accepted and landed 2026-12-23), and the open advice review reasons about them, from `GET /users/customers/{id}/advice-review` ([advice-review.md](../features/advice-review.md) R46; accepted and landed 2026-12-24). On the row of a holding of units of a managed fund, the link "Fund updates", from `GET /dealing-funds` ([adviser-portal-fund-update.md](adviser-portal-fund-update.md) UP36; accepted and landed 2027-01-01) | The Target column and the line about a portfolio, with their calls |
| Activity | Every Transaction of the account, with the pager; the Type as a link to the Transaction | "Reverse" |
| Valuation | "Value on a day" | Nothing |

An account has no tab Advisory fee and no tab Settings for the role (PS6: a tab with no block for this reader is not shown).

### One Transaction, one withdrawal, one transfer

| Page | Shown | Left out |
| --- | --- | --- |
| `/transactions/:id` | The Transaction as a TenantAdmin reads it, with its legs, its source, the bank's details of a deposit and of a payout | "Reverse"; the trade documents, which are reports; a link to an order or to a corporate action is text |
| `/withdrawals/:id` | The withdrawal with its status, its amounts, its nominated bank account and its history | Every action |
| `/transfers/:id` | The transfer with its status, its lines, its counterparty and whether the beneficial owner changes | Every action |

A link from these pages to an account, to a Transaction or to the Customer stays a link: the role may open each.

---

## Acceptance (CO)

| ID | Behaviour |
| --- | --- |
| CO1 | For a ComplianceOfficer the customer page shows the tabs Due diligence, Accounts and Bank accounts, in this order, and `/customers/:id` opens Due diligence. `/customers/:id/accounts` shows the tab Accounts for the role and opens `/customers/:id` for a TenantAdmin and an Adviser. |
| CO2 | The tab Accounts lists the accounts with no "New account". The tab Bank accounts lists the nominated bank accounts with no action. |
| CO3 | The role opens `/accounts/:id` and its tabs Holdings, Activity and Valuation, and sees four tabs for an account of either custody mode. The routes of the Advisory fee tab and of Settings show `/forbidden`. |
| CO4 | The header of the account page shows no "Close", no "Reopen" and no notice of a closure for the role. Overview shows the cash figures, the value section and, in "In progress", the transfers and the withdrawals only. Holdings shows no Target column. Activity shows no "Reverse". |
| CO5 | The role opens `/transactions/:id`, `/withdrawals/:id` and `/transfers/:id`, each with what a TenantAdmin reads and no action. |
| CO6 | `/accounts`, `/transactions`, `/withdrawals`, `/transfers`, `/dashboard` and every route this file does not name show `/forbidden` for the role, and the nav of the role has the items it had. |
| CO7 | On every page of this cut the nav item Customers is current for the role. |
| CO8 | Driven as a ComplianceOfficer, each page of this cut sends no call outside the list of CR1. The test answers every other path with a failure and asserts that none was asked. |
| CO9 | For a TenantAdmin and an Adviser every page of this cut sends the calls and shows the blocks and the actions it did before. |

---

## Tests

The portal tests of `src/AdviserPortal` will be the executable form of the rows. Suggested places:

| Rows | Where |
| --- | --- |
| CO1, CO2 | `features/customers/CustomerDetailPage.test.tsx`, as the role |
| CO3, CO4 | `features/accounts/AccountPageTabs.test.tsx`, as the role, with `accountPageRoute` and `openAccountTab` |
| CO5 | The test files of the three pages, one case each as the role |
| CO6, CO7 | `app/router.test.tsx` and `layouts/ShellLayout.test.tsx` |
| CO8 | `features/session/ComplianceOfficerReads.test.tsx`: each page of this cut drawn as the role over a handler that fails every path outside the list |
| CO9 | The tests of today, unchanged |

Do not re-prove here what the server decides: what the role holds, its scope, the 403 of a route it lacks.

The pages are looked at in a browser before the cut lands, signed in as the compliance officer of the seed base (compliance-role R28), on the rich seed: a Customer with a Custodial and an External account; the four tabs of each account; a deposit, a withdrawal and a transfer; the network panel, for a call that answers 403.

### Suggested cuts

Each a failing-tests commit and then its code. Each depends only on those before it.

| Cut | What | Rows |
| --- | --- | --- |
| 1 | The constant of what each page leaves out; the tabs Accounts and Bank accounts of the customer page for the role | CO1, CO2 |
| 2 | The page of an account for the role | CO3, CO4 |
| 3 | The pages of a Transaction, a withdrawal and a transfer for the role | CO5 |
| 4 | The route gates, the current item, and the test of the calls | CO6–CO9 |

---

## Points confirmed

Each point states the recommendation, which the sections above are written by, and the alternative. All seven were confirmed as recommended on 2026-12-18.

1. **A spec of its own, the ninth.** Recommended: it changes the pages of accounts and of what moves on them, which no other spec of the nine touches, it has one rule (CR1) and one test that proves it, and it depends on nothing but the role. compliance-role §9 gave this work to "the portal spec of KY5 to KY11"; those are eight specs now, and none of them owns an account page. Alternative: a section of [adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md), whose alerts are why the role reads an account.
2. **No nav item and no list for the role.** Recommended: the role reads an account to understand an alert or a record, and it comes from a Customer or from an alert. Four nav items would give the role a ledger to browse, with filters built for people who work in it. Alternative: Accounts and Transactions in the nav of the role, read only.
3. **Four tabs of an account, and three of a Customer.** Recommended: the cash, the holdings, the activity and the value of a day are what the five monitoring rules read (account-monitoring R6 to R16). The advisory fee reads are open to the role by `accounts.read`, and nothing the role decides needs them; Settings needs reads the role lacks. The tabs Performance and Tax details of a Customer: the first is open to the role and the second is not, and neither is what an alert is about. Alternative: every tab whose reads the role holds, which adds Advisory fee and Performance.
4. **A block whose read the role lacks is left out, with no sentence in its place.** Recommended: "Open orders: not shown to your role" on a page tells the role about a permission table, and a reader of the page learns nothing from it. The role's pages are short and true. Alternative: a sentence per block that is left out.
5. **The gates ask the role, not `compliancePermissions`.** Recommended: the five reads belong to the role ComplianceOfficer and to no setting of the Tenant (R9); a TenantAdmin has them as a TenantAdmin. The gates of the due diligence pages ask the set because a TenantAdmin may lose it (R24); nothing is lost here. Alternative: a list of permissions on `GET /users/me`, a server change, so that no gate of the portal asks a role.
6. **A new route for the tab Accounts.** Recommended: the tab is the address of the customer page for the two roles that have it first (PS4), and the role has another first tab, so the tab needs an address of its own for the role. For the two roles the route opens the address they know. Alternative: Accounts as the first tab for the role too, which changes compliance-role R23 and where a link from the Customers list lands.
7. **No glossary term.**

### Found while writing

- **The read of an account closure takes `account-closures.read`**, which the role lacks, so the notice of a closure is not drawn for it. The status badge of the account still says Closed.
- **"In progress" sends four calls.** Two take permissions the role lacks: the orders and the adjustment requests.
- **The Target column of Holdings reads the portfolio of the account and then the portfolio itself.** The first read takes `accounts.read` or `portfolios.read`; the second takes a permission the role lacks.
- **`accounts.read` also opens the advisory fee reads of an account, the performance, the tax year and the net worth** (compliance-role R12, "Found while writing"). This cut opens no page for them.
- **The page of a withdrawal and of a transfer reads the account for its name**, which the role may read.
- **The role cannot open the Bank account checks page**, where a TenantAdmin verifies a nominated bank account. It reads the accounts on the tab of the Customer.

### Found while building

- **The pages draw their cancel buttons as "Cancel withdrawal" and "Cancel transfer"**, so the constant of the pages (CR4) names them so.
- **The tabs Advisory fee and Settings are gated inside the account page.** For an account the role reads they show `/forbidden`; for an id the role cannot read the page says "Not found" first, as for every other tab.
- **What stands in the place of Reverse is not drawn either**: "Closed period" in the Activity table, and on the page of a Transaction the sentence of a period that is closed with its link. Both are about a correction the role cannot make.
- **On the page of a Transaction the trade documents are not drawn** (the item "Documents"), and four links are text for the role: "View the order", "Corporate action" of an entitlement and of a dividend, "View schedule" of a trade fee, and "View the charge" of an advisory fee collection. Each asks whether the role may open that page, by the role predicate of its route. The component that draws a link or its words moved from the page of an alert to the portal components (`MaybeLink`).
- **For the role the account page reads no Customer**, which a TenantAdmin reads to know whether "Reopen" stands, and **no withdrawal of a closure**, which only its notice names.
- **The nav item names its extra routes per role** (`alsoFor`), so the pages of this cut mark Customers for the role and keep marking Accounts, Transactions, Withdrawals and Transfers for the other roles.
- **The test of the calls (CO8) names the counts the shell reads for the role** (`/screening-hits`, `/review-reasons`, `/monitoring-alerts` and the Customers list, each with `pageSize=1`) as the shell's and not the page's. It passed from its first run, after the three cuts before it; its last case drives a TenantAdmin's page of a Custodial account over the same handler to show that a read of the portfolio would be caught.
- **In the browser**, at 1400 and 420 px in both themes, signed in as a ComplianceOfficer with the calls answered from fixtures and not by the backend, every call outside the list of CR1 answered 403 and none was asked. Nothing changed.

---

## Where the code and its tests are

The paths are under `src/AdviserPortal/src/`. The fixtures are `test/complianceOfficer.tsx`: one Customer with a Custodial, an External and a closed account and what moved on them, answered for every role so that a test can tell what the role sees from what a TenantAdmin sees.

| Part | Code | Tests |
| --- | --- | --- |
| The constant of the pages (CR4), the role predicate, a link or its words | `features/session/complianceOfficerPages.ts`, `features/session/roles.ts`, `components/portal.tsx` | `features/session/ComplianceOfficerReads.test.tsx` |
| The customer page (CO1, CO2) | `features/customers/CustomerDetailPage.tsx`, `customerPageRoutes.tsx`; `features/nominatedBankAccounts/CustomerBankAccountsSection.tsx` | `features/customers/CustomerDetailPage.test.tsx`, `app/complianceOfficer.test.tsx` |
| The account page (CO3, CO4) | `app/router.tsx`; `features/accounts/AccountDetailPage.tsx`, `AccountInProgressSection.tsx` | `features/accounts/AccountPageTabs.test.tsx` |
| A Transaction, a withdrawal, a transfer (CO5) | `app/router.tsx`; `features/transactions/TransactionDetailPage.tsx`, `features/withdrawals/WithdrawalDetailPage.tsx`, `features/inKindTransfers/TransferDetailPage.tsx`, `features/corporateActions/CorporateActionPostingBlock.tsx`, `DividendPostingBlock.tsx`, `features/advisoryFees/AdvisoryFeeCollectionBlock.tsx`; the subject of an alert in `features/monitoring/AlertPage.tsx` | `features/transactions/TransactionDetailPage.test.tsx`, `features/withdrawals/Withdrawals.test.tsx`, `features/inKindTransfers/InKindTransfers.test.tsx`, `features/monitoring/AlertPage.test.tsx` |
| The gates, the current item, the calls (CO6 to CO9) | `app/router.tsx`; `layouts/navGroups.ts`, `ShellLayout.tsx` | `app/complianceOfficer.test.tsx`, `features/session/ComplianceOfficerReads.test.tsx` |

---

## Still open

- The tabs Advisory fee and Performance for the role.
- A list of accounts or of Transactions for the role.
- A list of permissions on `GET /users/me`, so that the portal asks no role.

---

## Changes to other docs

Made on 2026-12-18, when this file was accepted. The rows of the landing are made with the code.

| Doc | Change |
| --- | --- |
| [adviser-portal-page-structure.md](adviser-portal-page-structure.md) | Routes: `/customers/:id/accounts`. PS9, PS16: the tabs of an account and of a Customer for a ComplianceOfficer. History row |
| [adviser-portal.md](adviser-portal.md) | Routes: the role on the customer page |
| [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) | "The current item": the pages of an account and of what moved, for the role. History row |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | The pages of an account, a Transaction, a withdrawal and a transfer: what the role sees. History row |
| [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) | DD1: the customer page of the role has three tabs. "Still open": the pages of an account for the role leave it. History row |
| [adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md) | "Out": the subject of an alert is a link for the role |
| [README.md](README.md) | The row of this file |
| [features/compliance-role.md](../features/compliance-role.md) | R23 and §9: the routes the role opens, and that the pages of R12 are this file. History row |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | §9.1, the row of KY15, and §9.2: accepted |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

What changed in this file after it was written. The text of each change is in git.

| Date | Change |
| --- | --- |
| 2026-12-18 | Accepted. The seven points confirmed as recommended; "Changes to other docs" made. Not landed |
| 2026-12-18 | Landed as written, in four cuts. "Found while building" and "Where the code and its tests are" added. The pages were looked at in a browser at 1400 and 420 px in both themes, with the calls answered from fixtures and not by the backend |
| 2026-12-23 | [adviser-portal-advice.md](adviser-portal-advice.md), [adviser-portal-advice-records.md](adviser-portal-advice-records.md): the customer page of the role has a fourth tab, Advice, read only, and the tab Holdings of an account shows the block Portfolio and advice. CO1 to CO8 are as they were until those cuts land. Accepted, not landed |
| 2026-12-23 | [adviser-portal-advice.md](adviser-portal-advice.md), [adviser-portal-advice-records.md](adviser-portal-advice-records.md) | Landed: the fourth tab of the customer page, and the block Portfolio and advice on Holdings with its one call. No other row changed |
| 2026-12-24 | [advice-review.md](../features/advice-review.md) | The block Portfolio and advice on Holdings shows the open review reasons, with one more call. No other row changed. Landed |
| 2026-12-27 | [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md), [adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md) | A fund account for the role: Holdings, Activity and Valuation, with the fund as a link. On the tab Holdings the role sees neither "Apply for units" nor "Redeem". Accepted, landed 2026-12-27 |
| 2027-01-01 | [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) | The role reads the tax lines of an account, `/accounts/:id/fund-tax`, and the section "Tax of managed funds" on Holdings. It has no action there, and no link to the tax details of the Customer. Accepted, landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-update.md](adviser-portal-fund-update.md) | The tab Holdings for the role: the link "Fund updates" on a holding of units, with one more call, `GET /dealing-funds`. No action is added. Accepted, landed 2027-01-01 |
