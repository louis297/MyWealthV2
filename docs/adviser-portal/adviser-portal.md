---
title: Adviser Portal
status: accepted
language: en
created: 2026-09-12
updated: 2027-01-01
related:
  - README.md
  - frontend-conventions.md
  - frontend-implementation-notes.md
  - adviser-portal-nav-groups.md
  - ../function-plan.md
  - ../features/identity-auth.md
  - ../features/tenants.md
  - ../features/advisers.md
  - ../features/customers.md
  - ../adr/0003-react-redux-typescript-vite-tailwind-frontend.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../adr/0014-openiddict-authorization-code-pkce.md
  - ../features/compliance-role.md
---

# Adviser Portal

Only Phase-1 frontend and only public OIDC client. Aspire resource name and ClientId are both `adviser-portal`.

The portal **does not issue tokens** and **does not hold them**. Password collection stays on hosted login (`identity`). Session edge is [bff-adviser-portal.md](../features/bff-adviser-portal.md) (accepted). This file is not a backend Feature Spec. Construction detail lives in [frontend-implementation-notes.md](frontend-implementation-notes.md).

Tenant **management** (create / rename / reporting currency / disable) is not this app. That is `tenants.manage` on Scalar, or a later Back Office client. The shell may **read** the current firm’s name through `GET /tenants/by-code/{code}` (`tenants.read`).

---

## Landed — shell and BFF session

**In repo master.** Shell 2026-09-13. BFF cut `6aae5c7` (slice head `5e85e9c`). Do not rebuild the public-client shell.

Vite stays an Aspire resource. Product origin is `bff-adviser-portal`. The SPA is not an OIDC client. No `/callback`. Session probe is `GET /api/users/me` with credentials. 401 does not refresh in the browser. No React password page. SystemAdmin has no session on this client (identity-auth §4.2); Back Office is the SystemAdmin host.

| Path | Behaviour (landed) |
| --- | --- |
| `/` | No BFF cookie → `GET /bff/login?returnUrl=`. Signed in → session probe. |
| `/bff/login` | On the BFF, not a React route. Challenges `identity`. Callback is BFF `/signin-oidc`. |
| `/callback` | Retired (`6aae5c7`). Do not add it back. |

Cut record: [adviser-portal-bff-cut.md](adviser-portal-bff-cut.md).

---

## Backend prerequisites (not this file)

People HTTP, amendment A, and amendment B have landed in repo master (`09dc6ec`). A1–A10 and B1–B11 passed. Do not reopen the contracts.

| Step | Spec | Ships |
| --- | --- | --- |
| A | [identity-auth](../features/identity-auth.md) | Client × role allow-list on IdentityHost: after password, before the authorization code. `adviser-portal` allows TenantAdmin, Adviser (SystemAdmin removed by identity-auth §4.2). A Customer with a correct password does **not** get a code. Uniform login failure. Customers hosted-login smoke expects failure on this client. |
| B | [tenants](../features/tenants.md) + [ADR 0013](../adr/0013-roles-authorization-single-user-table.md) | `GET /tenants/by-code/{code}`, policy `tenants.read`. Own-tenant 200 for TenantAdmin / Adviser; other codes 404; Customer 403. |

Reserved, not registered in Phase 1: client `customer-portal` (Customer) and a Back Office client (SystemAdmin only).

---

## Pages (cut C) — accepted

Landed in repo master 2026-09-14. Do not rebuild the OIDC shell to ship these pages.

### In

- Role-filtered shell. Default home = `/customers`.
- Profile: `PUT /users/me`, `PUT /users/me/password`.
- Customers: list / detail / new / edit / disable / enable. Visibility follows the Feature Spec (TenantAdmin = firm; Adviser = assigned). The list also has a column for the state of the due diligence record, the mark "Restricted" and three filters, and the detail page a tab Due diligence: [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) (accepted 2026-12-14, landed 2026-12-14). The column also has the mark "Due for review", with a fourth filter: [adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md) (accepted 2026-12-17). The status has the mark "Relationship ended", with no filter: [adviser-portal-due-diligence-file.md](adviser-portal-due-diligence-file.md) (accepted 2026-12-18).
- Advisers: list / detail / new / edit / disable / enable. TenantAdmin only.
- After `/users/me`, load `GET /tenants/by-code/{tenantCode}` for the shell name when the caller has a tenant.
- TenantAdmin customer list joins adviser names from `GET /users/advisers` (no `adviserName` on the customers item).
- Portal `/forbidden` as a second line if a wrong-role token still appears.

### Out

- Rebuilding the retired public OIDC client or SPA `/callback`.
- React password login page.
- Tenant CRUD pages. TenantAdmin pages. Currency pages.
- Dashboard, Accounts, Transactions, Instruments.
- Customer Portal. Back Office UI.

### Routes

| Path | Who | Behaviour |
| --- | --- | --- |
| `/bff/login` | BFF, not React | Challenge. `returnUrl` is an in-app path. |
| `/` | Allowed roles | Redirect `/customers`. Any other role → `/forbidden` (C4, C5). |
| `/customers` | TenantAdmin, Adviser | List. Also a ComplianceOfficer, over the whole firm, with no "New customer" and no filter by Adviser ([compliance-role.md](../features/compliance-role.md) R23; accepted 2026-12-17, landed 2026-12-17). |
| `/customers/new` | Same | Create. |
| `/customers/:id` | Same | Read-only detail. For a ComplianceOfficer the tabs Due diligence, Accounts (`/customers/:id/accounts`) and Bank accounts, read only, and from them the pages of an account, of a Transaction, of a withdrawal and of a transfer ([adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md); accepted 2026-12-18). |
| `/customers/:id/edit` | Same | Rename; TenantAdmin may reassign. |
| `/customers/:id/advice`, and under it the form of the fact find, the form and the page of a risk profile assessment, the form and the page of an advice record and the page of a version of the fact find | TenantAdmin, Adviser, ComplianceOfficer (read only) | The tab Advice ([adviser-portal-advice.md](adviser-portal-advice.md), [adviser-portal-advice-records.md](adviser-portal-advice-records.md); accepted and landed 2026-12-23) |
| `/advice-reviews`, and `/customers/:id/advice/review` | TenantAdmin, Adviser, ComplianceOfficer (read only) | The advice review reasons in the caller's scope, and the review of one Customer's advice ([advice-review.md](../features/advice-review.md) R44, R45; accepted and landed 2026-12-24) |
| `/advice-records` | TenantAdmin, Adviser, ComplianceOfficer | The advice records in the caller's scope ([adviser-portal-advice-records.md](adviser-portal-advice-records.md); accepted and landed 2026-12-23) |
| `/advisers` | TenantAdmin | List. |
| `/advisers/new` | TenantAdmin | Create. |
| `/advisers/:id` | TenantAdmin | Read-only detail. |
| `/advisers/:id/edit` | TenantAdmin | Rename. |
| `/advisers/:id/statement/new` and `/advisers/:id/statement/versions/:number` | TenantAdmin | The form of a new version of the adviser statement of an Adviser, and one version ([adviser-portal-disclosure.md](adviser-portal-disclosure.md); accepted and landed 2026-12-24). |
| `/disclosure-statement` and `/disclosure-statement/versions/:number` | TenantAdmin, Adviser, ComplianceOfficer | The disclosure statement of the firm, read only ([adviser-portal-disclosure.md](adviser-portal-disclosure.md); accepted and landed 2026-12-24). |
| `/customers/:id/advice/disclosure`, with `/new` and `/:disclosureId` under it | TenantAdmin, Adviser, ComplianceOfficer (read only) | The disclosure of a Customer, the form of a disclosure line and the page of one ([adviser-portal-disclosure.md](adviser-portal-disclosure.md); accepted and landed 2026-12-24). |
| `/screening-hits` | A holder of the compliance permissions | The hits of the firm ([adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md); accepted 2026-12-17). Any other caller → `/forbidden`. |
| `/review-reasons` | TenantAdmin, Adviser, ComplianceOfficer | The review reasons in the caller's scope ([adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md); accepted 2026-12-17). |
| `/monitoring-alerts` | A holder of the compliance permissions | The alerts of account monitoring of the firm ([adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md); accepted 2026-12-18). |
| `/suspicion-records` | A holder of the compliance permissions | The suspicion records of the firm ([adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md); accepted 2026-12-18). |
| `/reliance-arrangements` | TenantAdmin, Adviser, ComplianceOfficer | The reliance arrangements of the firm; the create, the change and the end for a holder of the compliance permissions ([adviser-portal-due-diligence-reliance.md](adviser-portal-due-diligence-reliance.md); accepted 2026-12-18). |
| `/managed-funds`, and under it a fund with its tabs, days and forms | TenantAdmin, ComplianceOfficer (read only) | The managed funds of the firm ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md), [adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md), [adviser-portal-fund-charges.md](adviser-portal-fund-charges.md); accepted and landed 2026-12-27). The price check and the pricing errors of a fund ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md); accepted and landed 2026-12-29). An Adviser → `/forbidden`. |
| `/fund-tax`; `/managed-funds/:id/tax`, with `/income`, `/income/:date` and the form of the tax settings under it | TenantAdmin, ComplianceOfficer (read only, and no form) | The funds of the firm with the state of their tax, and the tax settings and the income of one ([adviser-portal-fund-income.md](adviser-portal-fund-income.md); accepted and landed 2027-01-01). An Adviser → `/forbidden`. |
| `/managed-funds/:id/tax/attributions`, `/managed-funds/:id/tax/quarters` and `/managed-funds/:id/tax/unit-holders`, with the page of a day, the page of a quarter and the form of its payment; `/accounts/:id/fund-tax` | TenantAdmin, ComplianceOfficer (read only, and no form); the last as `/accounts/:id` | The income of a fund shared among its unit holders, its tax quarters, the rate of each unit holder, and the tax lines of one account ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md); accepted and landed 2027-01-01). An Adviser → `/forbidden` on the routes under `/managed-funds`. |
| `/managed-funds/:id/tax/years` and `/managed-funds/:id/tax/years/:taxYear` | TenantAdmin, ComplianceOfficer (read only, and no file) | The tax years of a fund under the names of Inland Revenue, the unit holders of one, and the files that were made ([adviser-portal-fund-tax-statements.md](adviser-portal-fund-tax-statements.md); accepted and landed 2027-01-01). An Adviser → `/forbidden`. The customer page gains the IRD number, the managed funds of a tax year and the form of the Fund Tax Statement; the page `/accounts/:id/fund-tax` the tax summaries of the account. |
| `/fund-updates` and `/fund-updates/:managedFundId` | TenantAdmin, Adviser, ComplianceOfficer | The funds of the firm and their fund updates, and the released fund updates of one ([adviser-portal-fund-update.md](adviser-portal-fund-update.md); accepted and landed 2027-01-01). |
| `/managed-funds/:id/fund-updates`, with the page of a quarter end, `/returns`, `/texts` and `/target-mix` and the forms under them | TenantAdmin, ComplianceOfficer (read only, no form and no release) | The quarter ends of a fund with their figures, the document of one and its release, the returns, the texts and the target investment mix ([adviser-portal-fund-update.md](adviser-portal-fund-update.md); accepted and landed 2027-01-01). An Adviser → `/forbidden`. |
| `/fund-limits`; `/managed-funds/:id/limits`, with the page of a breach, `/checks`, the check of a day and `/pie-requirements`, and the two forms under them | TenantAdmin, ComplianceOfficer (read only, and no form) | The funds of the firm with the state of their limits; the limit breaches of a fund with what the firm said of each, its daily checks, and the quarter ends of a PIE ([adviser-portal-fund-limits.md](adviser-portal-fund-limits.md); accepted 2027-01-01, not landed). An Adviser → `/forbidden`. |
| `/dealing-instructions` and `/dealing-instructions/:id`; `/accounts/:id/apply` and `/accounts/:id/redeem` | TenantAdmin, Adviser, ComplianceOfficer (read only, and neither form) | The applications and redemptions in the caller's scope, one of them, and the two forms ([adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md); accepted and landed 2026-12-27). |
| `/profile` | TenantAdmin, Adviser | Name + password. Also a ComplianceOfficer ([compliance-role.md](../features/compliance-role.md) R23; accepted 2026-12-17, landed 2026-12-17). An Adviser also reads there what the firm states about them ([adviser-portal-disclosure.md](adviser-portal-disclosure.md) DS11; accepted and landed 2026-12-24). |
| `/session` | Dev aid | Landed probe. Not in the product menu. |
| `/login` | — | Must not be a password page. |

A row whose account is a managed fund's names the fund where a row of a Customer names the Customer, on every page that lists Transactions, orders, entitlements, or bank and custodian records ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md), "Pages of today that meet a row of a fund"; accepted and landed 2026-12-27). The page of a Transaction has the sections Unit dealing ([adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md) UD24) and Fund charge ([adviser-portal-fund-charges.md](adviser-portal-fund-charges.md) FC18), and the bank receipts and the bank reconciliation have the words of dealing (UD28) and of a fund charge (FC19). It also has the sections Pricing error compensation and Pricing error payment, and a bank receipt can be the firm's payment for a pricing error ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) PE29 to PE31, PE36; accepted and landed 2026-12-29). It has the sections Fund tax and Fund tax payment too, and a bank receipt can be the tax payment of a fund, with its method and a link to the quarter ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) FT33 to FT35, FT38; accepted and landed 2027-01-01).

### Client

| Item | Value |
| --- | --- |
| ClientId | `adviser-portal` |
| Holder | `bff-adviser-portal` (`src/BffAdviserPortal`). Not the browser |
| Type | Confidential + PKCE. Aspire parameter `adviser-portal-client-secret`. Password grant off |
| Scopes | `openid`, `profile`, `offline_access`, `api` |
| Redirect | `{bffOrigin}/signin-oidc` |
| Post-logout | `{bffOrigin}/` |
| Token store | Encrypted BFF cookie. Browser: `__Host-bff-adviser-portal` only |
| Allow-list | TenantAdmin, Adviser, and ComplianceOfficer ([compliance-role.md](../features/compliance-role.md) R4; accepted 2026-12-17, landed 2026-12-17) |
| Sign out | `POST /bff/logout` with `X-MyWealth-Request: 1`. BFF revokes refresh, then identity end-session. SPA must not call `startAuthorize` while that is in flight. |

### Acceptance (cut C)

Requires A and B in the running hosts. Do not re-test A1–A10 or B1–B11 here except where the page must show the result.

| Id | Given | When | Then |
| --- | --- | --- | --- |
| C1 | TenantAdmin, no session | Open `/customers` | Authorize → hosted login → callback → land on `/customers`. No React password page. |
| C2 | Same session as C1 | Shell | Firm **Name** from `GET /tenants/by-code/{tenantCode}`. Code may appear as secondary. Nav: Customers and Advisers, each in its group ([adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) NG1). Profile is in the menu on the user's name (NG9). |
| C3 | Adviser session | Shell and `/advisers` | Nav has Customers, no Advisers (NG2). Profile is in the menu on the user's name (NG9). `/advisers` and `/advisers/new` render `/forbidden`, not a fake 404. |
| C4 | SystemAdmin + correct password | Hosted login for this client | Amended 2026-11-11. No code, no BFF cookie (identity-auth A22). A leftover SystemAdmin session sends `/`, `/customers`, `/profile`, and `/session` to `/forbidden` (A24). Back Office is the SystemAdmin host. |
| C5 | Customer + correct password | Hosted login for this client | Covered by A1. Portal never stores a Customer session. If a leftover token appears, `/forbidden`. |
| C6 | TenantAdmin | Create customer (`name`, `email`, `password`, `adviserId` of an Active adviser) | `POST /users/customers` includes `adviserId`. 201 → `/customers/{id}`. Password is not shown again. |
| C7 | Adviser | Create customer | Body **omits** `adviserId`. New row’s `adviserId` is the caller. |
| C8 | TenantAdmin | Customers list | Each row shows adviser **name** joined from `GET /users/advisers`, not only PublicId. Adviser caller does not request `/users/advisers`. |
| C9 | TenantAdmin | `/customers/{id}` vs `/customers/{id}/edit` | Detail is read-only (disable/enable live here). Edit changes name and may change `adviserId`. Adviser edit has no adviser control. |
| C10 | TenantAdmin | Disable / enable customer with current `rowVersion` | 204. Stale `rowVersion` → page tells the user to reload; it does not replay the old version. |
| C11 | TenantAdmin | Create / rename / disable adviser | Same route split as customers. Disable while assigned customers are Active → ordinary 400 sentence + link to `/customers?adviserId=`. Not painted as `code=disabled`. |
| C12 | TenantAdmin | `PUT /users/me` and `PUT /users/me/password` | Name updates. Password 204 then the app clears tokens and starts authorize again. |
| C13 | Any allowed role | Sign out, from the menu on the user's name (NG9) | BFF cookie cleared. Refresh revoked. IdentityHost end-session clears the hosted-login cookie. Next visit is hosted `/login`, not a silent authorize. No token keys in `sessionStorage`. |
| C14 | Deep link `/customers/{id}` while signed out | After callback | Returns to that path when it is an in-app path (draft default 13.6). |
| C15 | Cross-tenant or unassigned customer id | Open `/customers/{id}` | “Not found” on that URL. Not 403. Not a bounce to the list before the message. |

Out of this cut: Dashboard, ledger pages, `/currencies` UI, tenant CRUD, a password field that issues tokens.

Session plumbing after ADR 0016, landed `6aae5c7`: browser does not redeem `/callback`. C1’s “callback” is `bff-adviser-portal` `/signin-oidc`. API calls from these pages go to `/api`. Construction notes below the BFF banner in [frontend-implementation-notes.md](frontend-implementation-notes.md) are the earlier public-client shell; do not implement from them.

Suggested commits: [frontend-implementation-notes.md](frontend-implementation-notes.md) §12.

---

## Still out of Phase 1

Dashboard, Accounts, Transactions, Instruments, Customer Portal, Back Office UI, SystemAdmin tenant screens (Back Office or Scalar).

Phase 2 Dashboard and ledger pages (including Buy / Sell / Split / Reverse) live in [adviser-portal-dashboard.md](adviser-portal-dashboard.md) (accepted). The Fees pages live in [adviser-portal-fees.md](adviser-portal-fees.md) (Trade fees) and [adviser-portal-advisory-fees.md](adviser-portal-advisory-fees.md) (Advisory fees), both accepted.
