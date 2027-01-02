---
title: Customer Portal
status: accepted
language: en
created: 2026-11-02
updated: 2027-01-03
related:
  - customer-portal-due-diligence.md
  - ../features/trade-confirmation.md
  - README.md
  - ../adviser-portal/frontend-conventions.md
  - ../function-plan.md
  - ../features/identity-auth.md
  - ../features/bff-customer-portal.md
  - ../features/accounts.md
  - ../features/account-custody-mode.md
  - ../features/custody-mode-grouping.md
  - ../features/holdings.md
  - ../features/posting.md
  - ../features/net-worth.md
  - ../features/reports.md
  - ../features/client-money-accounts.md
  - ../adr/0003-react-redux-typescript-vite-tailwind-frontend.md
  - ../adr/0014-openiddict-authorization-code-pkce.md
  - ../adr/0016-bff-for-first-party-portals.md
  - ../features/deposit-matching.md
  - ../features/withdrawals.md
  - ../features/account-closure.md
  - ../features/interest-run.md
  - ../features/trade-settlement.md
  - ../features/rebalances.md
  - ../features/migration-batches.md
  - ../features/in-kind-transfers.md
  - ../features/dividends.md
  - ../features/valuation-history.md
  - ../features/fif-report.md
  - ../features/income-summary.md
  - ../features/performance-report.md
  - ../features/account-valuation.md
  - ../features/cost-on-a-past-day.md
  - ../adviser-portal/adviser-portal-valuation-of-a-day.md
  - ../adviser-portal/adviser-portal-outside-date.md
  - ../adviser-portal/adviser-portal-closed-day-valuations.md
  - ../adviser-portal/adviser-portal-closed-tax-year.md
  - customer-portal-advisory-fees.md
  - ../features/advisory-fee-accrual.md
  - ../features/advisory-fee-collection.md
  - ../features/advisory-fee-at-closure.md
  - customer-portal-look.md
  - customer-portal-performance.md
  - ../features/account-performance.md
  - ../features/customer-performance.md
  - ../features/net-worth-breakdown-fold.md
---

# Customer Portal

Second first-party frontend. Aspire SPA resource and OIDC `ClientId` are both `customer-portal`.

The portal **does not issue tokens** and **does not hold them**. Password collection stays on hosted login (`identity`). Session edge is [bff-customer-portal.md](../features/bff-customer-portal.md) (accepted). This file is not a backend Feature Spec.

Function is intentionally smaller than the Adviser Portal: a Customer signs in, reads their own accounts / holdings / activity / net worth, and lists / generates / downloads their own Customer-scoped reports. No ledger writes. No account open / close. No instrument catalog. No other customers. No schedules.

---

## Backend prerequisites

These grants landed with the Customer Portal slice; each is now a rule of the spec named. Do not rebuild the resource API.

| Spec | What the Customer Portal needs from it |
| --- | --- |
| [identity-auth](../features/identity-auth.md) | Register confidential client `customer-portal`. Allow-list: Customer only. Per-client cookie scheme `customer-portal` (identity-auth §4.3). TenantAdmin / Adviser / SystemAdmin receive no code. |
| [accounts](../features/accounts.md) | Grant Customer `accounts.read`. List / get / cash-balance / holdings reads for the caller’s own accounts only. Other customer’s account id → 404. No `accounts.create` / `accounts.manage`. |
| [posting](../features/posting.md) | Grant Customer `transactions.read`. List / get for the caller’s own accounts only. Other customer’s transaction or account id → 404. No `transactions.create`. A transaction is visible when any leg books into an own account, and the item lists only the legs on own accounts. |
| [net-worth](../features/net-worth.md) | Customer may call `GET /users/customers/{ownPublicId}/net-worth` (and `GET /net-worth`, which for Customer returns the same self scope). Other customer id → 404. Reuse `accounts.read`. |
| [reports](../features/reports.md) | Customer already has `reports.customer.read`. Grant `reports.customer.create` for **request only**. `POST /reports/request` succeeds only when `parameters.customerId` is the caller (else 404). `POST /reports/schedules` and schedule verbs stay 403 for Customer. Book-scoped routes stay 403. |

Holdings read reuses `accounts.read` (existing rule). Instrument names and symbols already travel on holdings and net-worth responses; Customer does not receive `instruments.read` and the BFF does not proxy `/instruments`.

---

## Current slice

**In**

- Role-filtered shell. Default home = `/dashboard`.
- Profile: `PUT /users/me`, `PUT /users/me/password`. A read-only section "Your details", the Customer's own due diligence record in their words ([customer-portal-due-diligence.md](customer-portal-due-diligence.md) C101–C105; accepted 2026-12-14, landed 2026-12-14).
- Dashboard: own current net worth: a net worth card with the total in the reporting currency and its two parts, held on platform and held elsewhere; By currency, Top holdings and By account type, each with a value in the reporting currency. Reuse `GET /users/customers/{id}/net-worth` or `GET /net-worth` (self). See [Look](#look). Under the net worth card, the value of the accounts held on the platform over a period, with the return of that period. See [Performance pages](#performance-pages).
- Accounts: list of own accounts (`GET /accounts`). Detail (`GET /accounts/{id}`) shows cash balance, holdings (`GET /accounts/{id}/holdings`), and activity (`GET /transactions?accountId=`). An account held on the platform also shows its value over a period, with the return of that period. See [Performance pages](#performance-pages).
- Advisory fee on the page of an account held on the platform: the fee owed in the cash figures, the rates now and later, the fee so far, the charges, the activity row of a fee and the fee an account closure took. See [Advisory fees](#advisory-fees).
- Value on a day: the cash, each holding with its price, value, cost, average cost and gain or loss, and the total of one day of an own account. See [Value on a day](#value-on-a-day).
- Reports: list Customer-scoped reports granted to the tenant and active (`GET /reports?scope=Customer`). Generate now (`POST /reports/request` with `customerId` = self). History of own executions (`GET /reports/executions?scope=Customer`). Download PDF when status is `Succeeded`. Poll until terminal. No SignalR.
- Advice: a nav item and a read-only page with what the Customer told the firm, their risk profile and the advice they were given, with the pages of one assessment, one advice record and one version of the fact find; and on the page of an account one line that names the portfolio and the advice it follows ([customer-portal-advice.md](customer-portal-advice.md); accepted and landed 2026-12-23). See [Advice](#advice).
- Disclosure: a fourth section of the page Advice, "What the firm told you about itself", and a read-only page of each time the Customer was given disclosure ([customer-portal-disclosure.md](customer-portal-disclosure.md); accepted and landed 2026-12-24).
- Units of a managed fund, on the page of an account held on the platform: the fund and its last published price on a holding of units, the Customer's applications and redemptions, and the activity rows of an issue and a redemption with the Unit Confirmation ([customer-portal-fund-units.md](customer-portal-fund-units.md); accepted and landed 2026-12-27).
- The tax of a managed fund, a compensation for a pricing error and the fund updates ([customer-portal-fund-tax.md](customer-portal-fund-tax.md); accepted and landed 2027-01-02): on "Tax details", the masked IRD number and the rate a fund uses for the Customer; on the page of an account held on the platform, the fund updates, the tax of each tax year and quarter, and the activity rows of a compensation and of units cancelled or issued for tax; on the Reports page, the form of the Fund Tax Statement and the panel "Notices".
- After `/users/me`, the shell may show the person’s name. Firm name is optional (Customer has no `tenants.read` in this slice).
- The look of the portal: theme tokens, the heading face, the measures of the shared components, the tone of each status and the form of an amount. See [Look](#look).

**Out**

- React password login page.
- Ledger writes (Buy / Sell / StockIn / StockOut / Split / Bonus / Scrip / cash types / Reverse).
- Account open / close / rename.
- Instrument catalog pages or picker.
- Other customers, Advisers, TenantAdmin screens.
- Book-scoped reports.
- Report schedules (create / edit / disable).
- Catalog or tenant-grant management.
- Historical comparison, live vendor prices. The charts and the folded total are [Valuation history](#valuation-history), and the returns [Performance pages](#performance-pages).
- SystemAdmin screens.
- Shared BFF with the Adviser Portal.

---

## Routes

| Path | Who | Behaviour |
| --- | --- | --- |
| `/bff/login` | BFF, not React | Challenge. `returnUrl` is an in-app path. |
| `/` | Customer | Redirect `/dashboard`. |
| `/dashboard` | Customer | Own net worth: the net worth card with its two parts, the chart of C45 with "Your return" under it ([customer-portal-performance](customer-portal-performance.md) C92, C93), By currency and Top holdings side by side, and By account type ([customer-portal-look](customer-portal-look.md), "The Dashboard"). For a Customer with no account, one line that points to "Your details" while the firm has not approved them ([customer-portal-due-diligence.md](customer-portal-due-diligence.md) C106; accepted 2026-12-14, landed 2026-12-14). Top holdings in the order sent, at most 10 ([net-worth-breakdown-fold](../features/net-worth-breakdown-fold.md) R10, R11). |
| `/accounts` | Customer | List of own accounts. |
| `/accounts/:id` | Customer | Read-only detail: cash balance, holdings, activity, and on an account held on the platform the advisory fee ([Advisory fees](#advisory-fees)) and the section "Value and return" ([Performance pages](#performance-pages)), and for units of a managed fund the sections "Fund updates" and "Fund tax" ([customer-portal-fund-tax.md](customer-portal-fund-tax.md); accepted and landed 2027-01-02). Activity shows the amount of the cash leg on this account (the sum of its `Principal` and `Fee` legs when a trade has a fee, [features/trade-fees.md](../features/trade-fees.md) R22). An `InternalTransfer` is labelled "Transfer"; no counterparty is shown ([internal-transfers](../features/internal-transfers.md) §9). An `FxConversion` is labelled "Currency exchange" on each of the Customer's two Accounts, with that Account's leg and the rate line ([fx-conversions](../features/fx-conversions.md) §9). |
| `/accounts/:id/valuation` | Customer | Read only: the value of one day of an own account. Query `date` (`yyyy-MM-dd`). See [Value on a day](#value-on-a-day). |
| `/reports` | Customer | Customer-scoped reports: list, generate, history, download. A panel "Notices" with the Pricing Error Notices and the Fund Exit Notices of the Customer ([customer-portal-fund-tax.md](customer-portal-fund-tax.md) C175; accepted and landed 2027-01-02). |
| `/profile` | Customer | Name + password; the read-only sections "Your details" ([customer-portal-due-diligence.md](customer-portal-due-diligence.md) C101–C105; accepted 2026-12-14, landed 2026-12-14), "Bank accounts" (C22) and "Tax details" (C28), with the part "Managed funds" ([customer-portal-fund-tax.md](customer-portal-fund-tax.md) C154, C155; accepted and landed 2027-01-02). |
| `/advice`, `/advice/risk-profile/:assessmentId`, `/advice/records/:recordId`, `/advice/fact-find/:number` | Customer | Read only: what the Customer told the firm, their risk profile and the advice they were given, and one assessment, one advice record and one version of the fact find ([customer-portal-advice.md](customer-portal-advice.md) C108–C124; accepted and landed 2026-12-23). |
| `/advice/disclosures/:disclosureId` | Customer | Read only: one disclosure line as the Customer was given it. The lines are the fourth section of `/advice` ([customer-portal-disclosure.md](customer-portal-disclosure.md) C127–C139; accepted and landed 2026-12-24). |
| `/forbidden` | leftover wrong-role | Second line only. Non-Customer must not obtain a cookie. |
| `/login` | — | Must not be a password page. |

---

## Session

Unchanged from the BFF. Probe is `GET /api/users/me`. 401 does not refresh in the browser. Sign-out remains `POST /bff/logout` with `X-MyWealth-Request: 1`. All resource calls use the shared API client (`credentials: 'include'`, base `/api`).

---

## Client

| Item | Value |
| --- | --- |
| ClientId | `customer-portal` |
| Holder | `bff-customer-portal` (`src/BffCustomerPortal`). Not the browser |
| Type | Confidential + PKCE. Aspire parameter `customer-portal-client-secret`. Password grant off |
| Scopes | `openid`, `profile`, `offline_access`, `api` |
| Redirect | `{bffOrigin}/signin-oidc` |
| Post-logout | `{bffOrigin}/` |
| Token store | Encrypted BFF cookie. Browser: `__Host-bff-customer-portal` only |
| Allow-list | Customer only |
| Sign out | `POST /bff/logout` with `X-MyWealth-Request: 1`. BFF revokes refresh, then identity end-session. SPA must not call `startAuthorize` while that is in flight. |

---

## Instants

Show every instant from the API (`bookedAt`) in browser local time with `formatInstant` (`shared/time/instant.ts`, local `yyyy-MM-dd HH:mm`). Date-only values (`rateAsOfDate`, report `from` / `to`) stay strings. One exception: the `bookedAt` of a Transaction booked on its outside date is shown as that date (C57). Tests pin `TZ=Pacific/Auckland` in `vite.config.ts`. See [fixes/utc-instants.md](../fixes/utc-instants.md).

## API calls used by the portal

All routes are under `/api`. Policy and self-scope are enforced by the backend.

| Call | When | Notes |
| --- | --- | --- |
| `GET /users/me` | Session probe, shell | Same DTO as Adviser Portal. |
| `PUT /users/me` | Profile name | |
| `PUT /users/me/password` | Profile password | Then clear session and re-authorize. |
| `GET /users/me/due-diligence` | Profile page; the Dashboard of a Customer with no account | Own record: the particulars, what is missing and unverified, the type and the time of each document, and `Approved` or `InProgress` ([customer-portal-due-diligence.md](customer-portal-due-diligence.md); accepted 2026-12-14, landed 2026-12-14) |
| `GET /users/me/fact-find`, `GET /users/me/risk-profile`, `GET /users/me/advice-records`, and one assessment, one advice record and one version of the fact find by their ids | The Advice pages | Own records only. The given advice records, without the firm's notes ([customer-portal-advice.md](customer-portal-advice.md); accepted and landed 2026-12-23) |
| `GET /users/me/disclosures` and `GET /users/me/disclosures/{disclosureId}` | The page Advice; the page of a disclosure line | Own lines in force only, with the texts as they were given and no state ([customer-portal-disclosure.md](customer-portal-disclosure.md); accepted and landed 2026-12-24) |
| `GET /accounts/{id}/portfolio` | Account detail, an account held on the platform | Own account or 404. Its short `advice`: the name of the portfolio and the advice record it follows, while it follows one (C124; accepted and landed 2026-12-23) |
| `GET /accounts?page=1&pageSize=1` | Dashboard | Only its `totalCount`: whether the Customer has an account (C106; accepted 2026-12-14, landed 2026-12-14) |
| `GET /net-worth` or `GET /users/customers/{id}/net-worth` | Dashboard | Self only. Prefer the customer route with the id from `/users/me`. |
| `GET /users/customers/{id}/performance?from=` | Dashboard, the card "Held on platform over time" | Self only, `id` from `/users/me`. The chart and "Your return" (C92, C93). No `to`; no `from` for "Since the first day". |
| `GET /accounts` | Accounts list | Own accounts. Optional `enabledOnly`, `type`, `search`. |
| `GET /accounts/{id}` | Account detail | Own account or 404. |
| `GET /accounts/{id}/holdings` | Account detail | Own account or 404. |
| `GET /accounts/{id}/cash-balance` | Account detail | Own account or 404. |
| `GET /transactions?accountId=&page=&pageSize=20` | Account detail activity | Own account or 404. Newest first ([posting](../features/posting.md) R14). |
| `GET /dealing-funds?pageSize=100`, `GET /dealing-instructions?accountId=&pageSize=20` | Account detail, an account held on the platform; the first when it has a holding | The names and the last prices of the funds of the firm, and the Customer's own applications and redemptions ([customer-portal-fund-units.md](customer-portal-fund-units.md); accepted and landed 2026-12-27). A failed read leaves the page as it is without them. |
| `GET /users/me/tax-profile` | Profile page | Own tax profile (C28), with the masked IRD number, the rate the Customer told the firm, the rates that can be recorded and the rate a fund uses ([customer-portal-fund-tax.md](customer-portal-fund-tax.md) C153 to C155; accepted and landed 2027-01-02). With no rate on file the page also sends `GET /dealing-funds?pageSize=100`, for its `totalCount` |
| `GET /accounts/{id}/fund-tax-summaries?pageSize=20` | Account detail, an account held on the platform, also one that holds no unit | Own account or 404. The tax of each tax year in each fund, with its quarters ([customer-portal-fund-tax.md](customer-portal-fund-tax.md) C164 to C170; accepted and landed 2027-01-02). A failed read leaves the page without the section |
| `GET /dealing-funds/{managedFundId}/fund-updates?pageSize=8` and `GET /dealing-funds/{managedFundId}/fund-updates/{quarterEnd}/download` | Account detail, once for each fund the account holds units of that has a released fund update; "Download" | The released fund updates and the PDF of one ([customer-portal-fund-tax.md](customer-portal-fund-tax.md) C156, C157; accepted and landed 2027-01-02) |
| `GET /accounts/{id}/advisory-fee-schedule` | Account detail, an Open account held on the platform that is not being closed | Own account or 404. The rates now and later (C62). |
| `GET /accounts/{id}/advisory-fee-charges?page=&pageSize=12` | Account detail, an account held on the platform whose `advisoryFeeAccruedThrough` is set | Own account or 404. The charges (C64). |
| `GET /accounts/{id}/closures/{closureId}` | Account detail, an account whose item has a `closure` that is `InProgress` or `Completed` | Own account or 404. The advisory fee a closure took and waived (C66). |
| `GET /accounts/{id}/performance?from=` | Account detail, an account held on the platform whose `valuedThrough` is set | Own account or 404. The chart and "Your return" (C89–C91). No `to`; no `from` for "Since the first day". |
| `GET /accounts/{id}/valuations?from=&to=&pageSize=100` | Account detail, an account held elsewhere whose `valuedThrough` is set | Own account or 404. The chart of C59. |
| `GET /accounts/{id}/valuations/{date}` | Value on a day | The stored valuation of a stored day of an account of either custody mode. Own account or 404; a day not stored → 404. |
| `GET /accounts/{id}/valuation?date=` | Value on a day | Every other day, and a stored day that answers 404. Own account or 404. |
| `GET /users/customers/{id}/tax-years/{taxYear}` | Reports page, the tax year form | Self only; the latest tax year of the form, read once. The close date for C60. |
| `GET /reports?scope=Customer` | Reports page | Granted + active only. |
| `POST /reports/request` | Generate now | Body: `{ reportId, parameters }`. `parameters.customerId` = self. 202 `{ id }`. |
| `GET /reports/executions?scope=Customer` | History | Own executions only. Optional `reportId`. |
| `GET /reports/executions?scope=Customer&triggerKind=Event&reportId=&page=1&pageSize=20` | Reports page, once for each of the two notices of a managed fund that is in the list of reports | Own executions only, for the panel "Notices" ([customer-portal-fund-tax.md](customer-portal-fund-tax.md) C175; accepted and landed 2027-01-02) |
| `GET /reports/executions/{id}` | Poll | Own execution or 404. |
| `GET /reports/executions/{id}/download` | Download | Succeeded only. |

---

## Reports page (field bindings)

Generate uses a hard-coded form for known Customer-scoped reports: Customer Transactions, the tax year form, which serves the FIF Report and the Tax Year Income Summary, and the period form of the Performance Report; and, with the Customer Statement, its statement form (landed 2026-12-08). The Fund Tax Statement has the tax year form without the mark of C60 ([customer-portal-fund-tax.md](customer-portal-fund-tax.md) C172; accepted and landed 2027-01-02). Selecting a report from the dropdown shows its form and Generate button. History is a separate panel that defaults to all own Customer-scoped executions; an optional report filter adds `reportId`.

Customer Transactions parameters (portal sets `customerId` to self; the field is not editable):

| Field | Required | Notes |
| --- | --- | --- |
| `customerId` | yes | Hidden; value from `/users/me`. |
| `from` | yes | Date. |
| `to` | yes | Date. |
| `includeClosedAccounts` | no | Default false. |

FIF Report and Tax Year Income Summary parameters, the tax year form ([fif-report](../features/fif-report.md) R6, R28; [income-summary](../features/income-summary.md) R18, R35):

| Field | Required | Notes |
| --- | --- | --- |
| `customerId` | yes | Hidden; value from `/users/me`. |
| `taxYear` | yes | A select of the tax years that can be reported today (C50), a closed one marked (C60). Sent as a number. |

Performance Report parameters, the period form ([performance-report](../features/performance-report.md) R9, R38):

| Field | Required | Notes |
| --- | --- | --- |
| `customerId` | yes | Hidden; value from `/users/me`. |
| `from` | no | Set by the choice of "Period" (C88). Sent only when the choice has it. |
| `to` | no | The same. |

Customer Statement parameters, the statement form ([customer-statement](../features/customer-statement.md) R4, R35, landed 2026-12-08):

| Field | Required | Notes |
| --- | --- | --- |
| `customerId` | yes | Hidden; value from `/users/me`. |
| `from` | yes | Set by the choice of "Period" (C99). Always sent. |
| `to` | yes | The same. |

Fund Tax Statement parameters ([fund-tax-statements](../features/fund-tax-statements.md) R16; [customer-portal-fund-tax.md](customer-portal-fund-tax.md); accepted and landed 2027-01-02):

| Field | Required | Notes |
| --- | --- | --- |
| `customerId` | yes | Hidden; value from `/users/me`. |
| `taxYear` | yes | The select of C50, with no mark and no line of C60. Sent as a number. |

Empty, loading, error, and success states for the list, the form, and the history panel. Poll an execution until `Succeeded` or `Failed`. Show download only when `Succeeded`.

---

## Acceptance

Requires the BFF and the backend prerequisites above. Do not re-test Adviser Portal cuts here.

| Id | Given | When | Then |
| --- | --- | --- | --- |
| C1 | Customer, no session | Open `/dashboard` | Authorize → hosted login → BFF callback → land on `/dashboard`. No React password page. |
| C2 | Same session as C1 | Shell | Nav: Dashboard, Accounts, Advice, Reports, Profile, with no group label (C73). Name from `/users/me`. Advice is of C108 (accepted and landed 2026-12-23). |
| C3 | TenantAdmin / Adviser / SystemAdmin + correct password | Hosted login for this client | No authorization code. Portal never stores that session. |
| C4 | Customer | Dashboard | Per-currency net worth and the self breakdowns, as the tables By currency, Top holdings and By account type of C79–C81. Closed accounts excluded. The top holdings are listed in the order sent: the largest value in the reporting currency first, the holdings that are not converted last, at most 10 ([net-worth-breakdown-fold](../features/net-worth-breakdown-fold.md) R10, R11), with that value in the column "In NZD" (C80). |
| C5 | Customer | Accounts list | Only own accounts. Click through to detail shows cash, holdings, activity. |
| C177 | Customer with Transactions on an account | Account page activity | The newest first, 20 to a page, in the order of the server. With more than 20 there is a pager under the table, "Previous", "<page> / <pages>" and "Next", which reads the page it goes to. With 20 or fewer there is none. |
| C6 | Customer | Open another customer’s account id | “Not found” on that URL. Not 403. |
| C7 | Customer | Reports page | Only Customer-scoped granted + active reports. Generate sets `customerId` to self. History shows only own executions. Download when Succeeded. A report whose `allowedTriggers` has neither `manual` nor `scheduled` is not in the dropdown, and its executions are not in History (C100; accepted 2026-12-09, landed 2026-12-09). Two such reports, the Pricing Error Notice and the Fund Exit Notice, are in the panel "Notices" under History ([customer-portal-fund-tax.md](customer-portal-fund-tax.md) C175; accepted and landed 2027-01-02). |
| C8 | Customer | `POST /reports/request` with another customerId | 404 from `webapi`, passed through. |
| C9 | Customer | Attempt a ledger write or schedule | 403 (or BFF 404 if the path is not proxied). No write controls in the UI. |
| C10 | Customer | Sign out | BFF cookie cleared. Refresh revoked. IdentityHost end-session clears only the `customer-portal` scheme cookie. Next visit is hosted `/login`. No token keys in `sessionStorage`. |
| C11 | Deep link `/accounts/{id}` while signed out | After callback | Returns to that path when it is an in-app path. |
| C12 | Customer | Profile password change | 204 then the app clears the session and starts authorize again. |

---

### Account custody mode

Field rules: [account-custody-mode](../features/account-custody-mode.md).

The account item from `GET /accounts` and `GET /accounts/{id}` gains `custodyMode` (`External` / `Custodial`). The Customer already receives it with `accounts.read`; no backend grant changes.

- `/accounts/:id`: show "Custody" next to "Type". `/accounts` shows it in the title of each group (C16); its table has no Custody column (C83).
- The text is a label, not the enum name: `External` → "Held elsewhere", `Custodial` → "Held on platform". A value the portal does not know is shown as received.

| Id | Given | When | Then |
| --- | --- | --- | --- |
| C13 | Customer with an External account | Accounts list and account page | The account page: "Custody" shows "Held elsewhere" next to the account type. The accounts list: the account is in the group "Held elsewhere" (C16), with no Custody column (C83). |

---

### Grouping by custody mode

Field rules: [custody-mode-grouping](../features/custody-mode-grouping.md). No backend grant changes and the BFF does not change: `GET /accounts` already takes `custodyMode`, and the net-worth reads gain `breakdowns.byCustodyMode`.

The note, used word for word wherever it appears (the same sentence is in the Customer Transactions PDF, custody-mode-grouping R15):

> Held elsewhere: recorded by your adviser from outside statements. The platform has not checked these figures.

| Call | When | Notes |
| --- | --- | --- |
| `GET /accounts?custodyMode=Custodial&page=1&pageSize=100` | Accounts list, "Held on platform" group | Replaces the single list request |
| `GET /accounts?custodyMode=External&page=1&pageSize=100` | Accounts list, "Held elsewhere" group | Replaces the single list request |

| Id | Given | When | Then |
| --- | --- | --- | --- |
| C14 | Customer with a Custodial and an External account | Dashboard | The net worth card has a "Held on platform" line and a "Held elsewhere" line, each with the value of its entry of `byCustodyMode` in the reporting currency, its share and its amounts per currency (C77). The note is under the amounts of the "Held elsewhere" line. There is no section "Held on platform and elsewhere". |
| C15 | Customer with accounts of one custody mode only | Dashboard | Only that line of the card is shown, with no parts bar; the note only with "Held elsewhere". No accounts → the card shows "0.00 NZD" and "No balances.", with no line (C76, C77). |
| C16 | Customer | Accounts list | Two groups, "Held on platform" first, then "Held elsewhere", from the two filtered requests. A group with no accounts is not shown; both empty → "No accounts.". The note is under the "Held elsewhere" heading. The table columns are Name, Type, Currency, Cash balance and Status (C83). |
| C17 | Customer | Account page | An External account shows the note under the "Custody" field. A Custodial account shows no note. |

---

### Adjustments

Field rules: [adjustments](../features/adjustments.md). No new call; the BFF does not change.

| Id | Given | When | Then |
| --- | --- | --- | --- |
| C18 | Customer with an `Adjustment` on a Custodial account | Account page activity | The row is labelled "Adjustment" and shows its amount like any other row, and its memo on a line under the label (the activity table shows no memo on other rows). The reason is not shown. Its Reversal stays "Reversal", with no memo line. |

---

### Deposit instructions

Field rules: [client-money-accounts](../features/client-money-accounts.md). No backend grant changes: the Customer reads deposit instructions with `accounts.read`, own accounts only. The BFF does not change: the route is under `/accounts`.

| Call | When | Notes |
| --- | --- | --- |
| `GET /accounts/{id}/deposit-instructions` | Account page of an Open Custodial account | 200 `{ accountId, currency, reference, bankName, accountName, accountNumber }`; 404 when unavailable. Not called for External or Closed accounts |

| Id | Given | When | Then |
| --- | --- | --- | --- |
| C19 | Customer with an Open Custodial account whose currency has a client money account | Account page | A "How to pay in" section under the cash balance: Bank, Account name, Account number, Reference, and the sentence "Pay in <currency> only, and quote the reference exactly so the payment is matched to this account." |
| C20 | Customer with a Closed Custodial account, or an Open one whose deposit instructions return 404 | Account page | A Closed account shows no section. An Open one shows "Deposit instructions are not available yet. Contact your adviser." An External account shows no section and calls no route. |

---

### Deposits

Field rules: [deposit-matching](../features/deposit-matching.md). No new call and no grant change: the deposit is a `TransferIn` on the existing transaction reads, with `bankReceipt` on the item. The BFF does not change.

| Id | Given | When | Then |
| --- | --- | --- | --- |
| C21 | Customer with a deposit (a `TransferIn` with `bankReceipt`) on a Custodial account | Account page activity | The row is labelled "Deposit" instead of the `TransferIn` label and shows "Value date <date>" on a line under it. Payer details are not shown. Its Reversal stays "Reversal". A `TransferIn` without `bankReceipt` keeps today's label. |
---

### Bank accounts, available cash and withdrawals

Field rules: [withdrawals](../features/withdrawals.md). New calls: `GET /nominated-bank-accounts` and `GET /withdrawals?accountId=`, both read-only for a Customer (roadmap D6). The BFF gains the two prefixes ([bff-customer-portal.md](../features/bff-customer-portal.md) R20). The account item carries `reservedCash` and `availableCash`; a payout carries `payment`.

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C22 | Customer with nominated bank accounts | Profile page | A "Bank accounts" section lists Pending and Verified rows: Bank, Account name, Account number, Currency, and "Verified" or "Being checked", a status badge with its tone (C84). No add or remove control. "To change your bank accounts, contact your adviser." |
| C23 | Customer with a Custodial account | Account page | Under the cash balance: "Available to withdraw" with `availableCash`, each amount by `formatMoney` (C86), and when `reservedCash` is not 0, "Withdrawals in progress" with it. Since C33 the row shows `withdrawableCash`; an advisory fee owed is a row of its own with a line under "Available to withdraw" (C61). |
| C24 | Customer with withdrawals on a Custodial account | Account page | A "Withdrawals" section lists open withdrawals and those of the last 90 days: Requested, Amount, To (****8900), Status ("Waiting for approval", "Approved", "Sent to bank", "Paid", "Rejected", "Cancelled", "Bank refused", "Returned by bank"), a status badge with its tone (C84). The Amount is numeric (C85). No action. No memo or note. |
| C25 | Customer with a payout on a Custodial account | Account page activity | The row is labelled "Withdrawal" instead of the `TransferOut` label and shows "Value date <date>" under it. Its Reversal stays "Reversal". A `TransferOut` without `payment` keeps today's label. |

---

### Account closure

Field rules: [account-closure](../features/account-closure.md). The Customer Portal reads the account item's `closure` and the withdrawals it already reads; it calls no closure route and the BFF does not change. The Customer requests no closure (roadmap D6).

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C26 | Customer with a closing Custodial account | Account page | A note above the balance: "This account is being closed. 300.00 USD is being paid to your bank account ****8900." (amount from `closure.payoutAmount`, the number from the withdrawal). A Closed account whose latest closure is `Completed` shows "Closed on <date>." The note gains the advisory fee the closure took and waived (C66). |
| C27 | Customer with a write-off on a Custodial account | Account page activity | The row is labelled "Rounding write-off" instead of the `CloseOut` label. A `CloseOut` with another source keeps today's label. |

---

### Interest run

Field rules: [interest-run](../features/interest-run.md). The Customer Portal reads `GET /users/me/tax-profile`, the account item's `accruedInterest` and `interestAccruedThrough`, and the transaction item's `interest` and leg `tax`. The Customer Portal BFF does not change: it already proxies `/users`, `/accounts` and `/transactions`.

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C28 | A Customer | Profile page | A "Tax details" section from `GET /users/me/tax-profile`: Tax residency, IRD number ("On file" / "Not on file", and "On file, ****1981" when the number is stored), RWT rate, and "Tax taken from your interest: <rate> %". Then the part "Managed funds", when it can matter to the Customer ([customer-portal-fund-tax.md](customer-portal-fund-tax.md) C153 to C155; accepted and landed 2027-01-02). Under it: "To change these details, contact your adviser." No form. |
| C29 | A Customer with a Custodial account whose `accruedInterest` is above 0 | Account page | "Interest earned so far this period: <amount>" (the currency's minor unit, rounded down) under the balance, with "Paid after the end of the month." and the line of C58 under it. |
| C30 | A Customer with an interest posting | Account page activity | The row is labelled "Interest" with its period, and shows Gross, "Tax withheld (<kind label> <rate> %)" and the net amount. A hand-entered `Interest` on an External account has no period: C49. |

---

### Corporate actions

Field rules: [corporate-actions](../features/corporate-actions.md). The Customer Portal reads the transaction item's `corporateAction`. The Customer Portal BFF does not change: it already proxies `/transactions`.

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C31 | A Customer with an entitlement posting | Account page activity | The row is labelled "Share split 2 for 1", "Share consolidation 1 for 10" or "Bonus issue 1 for 5", with "<quantityBefore> → <quantityAfter> shares" and "Ex-date <exDate>". No cash amount. A hand-entered `Split` on an External account keeps today's row. |

---

### Orders and settlement

Field rules: [orders](../features/orders.md). The Customer Portal reads the Customer's own orders, the transaction item's `execution`, the account item's `unsettledCash` and `withdrawableCash`, and the holding item's `reservedQuantity`. It stays read-only: a Customer places and cancels no order (roadmap D6). The Customer Portal BFF gains the prefix `/orders` ([bff-customer-portal.md](../features/bff-customer-portal.md) R20).

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C32 | A Customer with an open order | Account page | An "Orders" block from `GET /orders?accountId=` lists open orders and those that ended in the last 30 days: "Buy 10 ACME.SIM", the status label of D71 in the Customer's words (Placed and Working "With the broker", PartlyFilled "Partly filled (4 of 10)", Filled "Done", Cancelled "Cancelled", Rejected "Not accepted", Expired "Expired"), a status badge with its tone (C84), and the placed date. No action. |
| C33 | A Custodial account with unsettled or reserved cash | Account page cash block | "Cash", "Reserved" (when not 0), "Advisory fee owed" (when above 0; C61), "From sales, not settled yet" (when not 0) and "Available to withdraw" from `withdrawableCash`, each amount by `formatMoney` (C86). |
| C34 | A Customer with a fill | Account page activity | The row is labelled "Bought 4 ACME.SIM at 100.12" or "Sold …", with the trade date, "Settles 25 Nov" or "Settled", and the contract note. A trade that is not a fill keeps today's row. A fill whose trade confirmation was made also has the link of C100 (accepted 2026-12-09, landed 2026-12-09). |
| C35 | A holding with a reserved quantity | Holdings | "<n> reserved for a sell order" under the quantity. |

---

### Trade settlement and broken trades

Field rules: [trade-settlement](../features/trade-settlement.md).

| ID | Behaviour |
| --- | --- |
| C36 | Customer Portal, account activity: the Reversal of a fill is labelled "Trade cancelled by the broker: Bought 4 ACME.SIM at 100.12", and the fill's own row shows "Cancelled" in place of the settlement text. A broken fill that was never booked shows nothing. The Reversal of a fill whose cancellation notice was made also has the link of C100 (accepted 2026-12-09, landed 2026-12-09). |

---

### Rebalance through orders

Field rules: [rebalances](../features/rebalances.md). The Customer Portal BFF does not change: `rebalanceId` comes on the order item under `/orders`.

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C37 | A Customer with an order that has a `rebalanceId` | Account page, Orders block (C32) | The row shows "Rebalance" under the order. No link and no action. The fill rows of C34 are unchanged. |

---

### Migration batches

Field rules: [migration-batches](../features/migration-batches.md). The Customer Portal BFF does not change: `migration` comes on the transaction item it already reads.

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C38 | Customer with a Transaction that has `migration` | Account page activity | An `Opening` row is labelled "Opening balance" and an `OpeningHoldings` row "Holdings transferred in", each with "From <previousProvider>, as at <asOfDate>" under it. A Transaction without `migration` keeps today's labels. |

---

### In-kind transfers

Field rules: [in-kind-transfers](../features/in-kind-transfers.md). The Customer Portal BFF gains the prefix `/in-kind-transfers` (bff-customer-portal R20); `inKindTransfer` comes on the transaction item and the holding fields on the holdings item it already reads.

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C39 | A Customer with an in-kind transfer | Account page | A "Transfers" block from `GET /in-kind-transfers?accountId=` lists open transfers and those that ended in the last 30 days: "100 ACME.SIM from Harbour Brokers" or "… to Harbour Brokers", the status in the Customer's words (Requested "Being checked", Approved and Sent "On its way", Completed "Done", Rejected "Not accepted", Cancelled "Cancelled", Failed and SetAside "Not completed"), a status badge with its tone (C84), and the requested date. No action. |
| C40 | A Customer with a Transaction that has `inKindTransfer` | Account page activity | A `StockIn` row is labelled "Shares transferred in" and a `StockOut` row "Shares transferred out", each with "100 ACME.SIM, Harbour Brokers" under it. A Transaction without `inKindTransfer` keeps today's labels. |
| C41 | A holding with a reserved or unsettled quantity | Holdings | "<n> reserved" under the quantity now also covers a transfer out ("reserved for a sale or a transfer"); "<n> not settled yet" when the unsettled quantity is above 0. |

---

### Dividends

Field rules: [dividends](../features/dividends.md). No new BFF prefix: `dividend` on the transaction item and `reinvestDividends` on the account item come with the existing reads.

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C42 | A Customer with a `Dividend` | Account page activity | The row is labelled "Dividend <symbol>", with "<quantity> shares × <amountPerShare>", the gross, one line per tax leg, "Imputation credit <amount>" when above 0, and the net cash amount. A hand-entered dividend: C48. |
| C43 | A reinvested dividend | Account page activity | The row also shows "Reinvested in <reinvestedQuantity> shares at <reinvestmentPrice>", and the holding shows the new quantity. |
| C44 | A Custodial account | Account page | "Dividends are reinvested" or "Dividends are paid in cash", read only, with "Ask your adviser to change this." |

### Valuation history

Field rules: [valuation-history](../features/valuation-history.md). No new BFF prefix: `GET /accounts/{id}/valuations` is under the existing `/accounts` prefix, and `folded` comes with the net-worth read. Since [customer-portal-performance](customer-portal-performance.md) the two charts of a Custodial account are drawn from the performance reads, and the portal no longer calls `GET /net-worth/funds-under-management`; the valuations call draws the chart of an account held elsewhere (C59). The charts are plain SVG with no chart library, with a hollow marker on an incomplete day, the date and total on hover or focus, and a "Show figures" table under each chart.

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C45 | Customer with a Custodial account | Dashboard | Under the net worth card (C76), in a card of its own (C78), a chart "Held on platform over time" from the `days` of `GET /users/customers/{id}/performance` (self), with a choice of four periods, "90 days", "This year", "1 year" and "Since the first day", opened on "Since the first day" ([customer-portal-performance](customer-portal-performance.md) C92). Above it: "In <reportingCurrency>, at each day's exchange rate. The latest two days are added once their prices are final." An incomplete day's point says "Some holdings could not be valued on this day." The text of a day names its money in and out (C90). Under the chart, in the card, "Your return" (C93). No account held on the platform, or none valued yet → the card is not shown (C96). External accounts are not in it, and the "Held elsewhere" note (C14) is not repeated. |
| C46 | Customer | Dashboard | `folded.total` is the key figure "Your net worth" of the net worth card, with "In <folded.currency>, at today's exchange rates." under it and "Not counted: <currency> (<reason>)" when a line is not folded (C76). With one currency only, which is the reporting currency, the note about exchange rates is not shown (C82). There is no line "Total in …". |
| C47 | Customer with a Custodial account | Account page | The section "Value and return" of [customer-portal-performance](customer-portal-performance.md) (C89–C91): a choice of four periods, opened on "90 days"; the chart of the value of each day from `GET /accounts/{id}/performance`, in the form this portal's chart has, with the Customer's words for an incomplete day ("Some holdings could not be valued on this day.") and the money in and out of a day in its text; and the card "Your return". With `valuedThrough` `null`: "Not valued yet. The first value appears two days after the account was opened." An External account: C59. Each date of the "Show figures" table links to that day (C53). |

---

### Income on External accounts

Field rules: [external-income](../features/external-income.md). No new BFF prefix: a hand-entered dividend and the tax of a hand `Interest` come with the existing transaction reads.

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C48 | A Customer with a hand-entered `Dividend` on an External account | Account page activity | The row of C42, with "<quantity> shares" alone when there is no amount per share. |
| C49 | A Customer with a hand-entered `Interest` that has tax | Account page activity | The row is labelled "Interest" and shows Gross, "Tax withheld (<kind label> <rate> %)" per tax and the net amount, as C30 without a period. Without tax the row is today's. |

### FIF Report

Field rules: [fif-report](../features/fif-report.md) R6, R7, R8, R28 (report `customer-fif`, `7d2f6b48-1a9c-4e35-a7d0-5c8e3b1f9a44`, manual only). No new BFF prefix: the existing `/reports` routes.

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C50 | A Customer, the report granted | Reports page, "FIF Report" selected | The form has one field, "Tax year", a select of every tax year that can be reported today, the latest first and selected, each as "<Y> (1 April <Y − 1> to 31 March <Y>)"; tax year `Y` is offered from 2 April `Y` (UTC), down to 2009. Generate sends `{ reportId, parameters: { customerId: <self>, taxYear: <Y> } }`. No schedule controls. The select marks a closed tax year and has a line under it: C60. |
| C51 | A Customer whose tax residency is `Overseas` | Generate the FIF Report | The report is in the list. The server's 400 message ("A FIF report is made for a customer whose tax residency is New Zealand.") is shown at the form, not "Report is not available." |

### Tax Year Income Summary

Field rules: [income-summary](../features/income-summary.md) R18, R19, R35 (report `customer-income-summary`, `4b6e2d91-3f7a-4c18-9d52-8a1e7c0b6f55`, manual only). No new BFF prefix: the existing `/reports` routes.

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C52 | A Customer, the report granted, whatever their tax residency | Reports page, "Tax Year Income Summary" selected | The form of C50: one field, "Tax year", the same select. Generate sends `{ reportId, parameters: { customerId: <self>, taxYear: <Y> } }`. No schedule controls. A Customer whose tax residency is `Overseas` gets the report like any other. A 400 is shown at the form with the server's message. The select marks a closed tax year and has a line under it: C60. |


### Value on a day

Page scope, field bindings and the Adviser's words: [adviser-portal-valuation-of-a-day](../adviser-portal/adviser-portal-valuation-of-a-day.md) (VD1–VD15). Field rules: [account-valuation](../features/account-valuation.md), [valuation-run](../features/valuation-run.md) and [cost-on-a-past-day](../features/cost-on-a-past-day.md). No new BFF prefix: both reads are under the existing `/accounts` prefix. The page is the page of that file with the Customer's words, as C47 is the chart of D109.

Route: `/accounts/:id/valuation`, Customer, read only: the value of one day of an own account.

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C53 | A Customer | Account page | A link "Value on a day" at the Holdings heading, on a Custodial and an External account, Open or Closed, opens `/accounts/:id/valuation`. In the "Show figures" table of the chart (C47) each date links to that day. |
| C54 | A Customer | `/accounts/:id/valuation` | The day picker, the day line and the checks of VD2 and VD3, and the choice of the read of VD4 and VD5 as SD4 of [adviser-portal-closed-day-valuations](../adviser-portal/adviser-portal-closed-day-valuations.md) changed it: a stored day of an account of either custody mode shows its stored valuation, every other day the valuation read. There is no read line and no link to the other read (VD6, VD7). An External account shows the "Held elsewhere" note of C14, word for word. A day after the last final day shows "The prices of the last two days can still change." Another Customer's account id shows "Not found". |
| C55 | A Customer | The page, the figures | "Cash", "Holdings" and "Total" in the account's currency, and a table: Holding (symbol and name), Quantity (`quantity` alone), Price and Value as VD9, Cost, Average cost, and "Gain or loss" (`unrealisedGain`; a loss has a minus sign). The amounts of money by `formatMoney` with the minor unit of their currency (C86); the columns of figures are numeric (C85). A line that is not `Valued` shows "Could not be valued on this day." whatever its status. With `complete` `false` the page says "Some holdings could not be valued on this day. The total leaves them out." With no line: "No holdings on this day." |
| C56 | A Customer | The page, the cost | A line with `costStatus` `WalkFault` or `NotRecorded` shows "Not available" under Cost, and the page says once "The cost of some holdings is not available for this day. Contact your adviser." Under a table with at least one line: "Cost and gain or loss are in the currency each holding is priced in. A gain or loss is the value less the cost on this day; nothing has been sold." Cost and gain or loss take the minor unit of the holding's currency, with more decimals kept up to 4 (C86); a price and an average cost are shown as sent, grouped. |

### Stored days of an account held elsewhere

Page scope, field bindings and the Adviser's words: [adviser-portal-closed-day-valuations](../adviser-portal/adviser-portal-closed-day-valuations.md) (SD1–SD16). Field rules: [closed-day-valuations](../features/closed-day-valuations.md) R19, R20. No call and no BFF prefix is added: `GET /accounts/{id}/valuations` and `GET /accounts/{id}/valuations/{date}` are the calls of C47 and C54, and they answer for an own External account.

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C59 | A Customer with an External account whose `valuedThrough` is set | Account page | The chart of C47 for this account, titled "Value over the 90 days to 2026-03-31" with the day of `valuedThrough`, from the same call, with the Customer's words for an incomplete day. Under the title: "Shown up to 2026-03-31. Later days are added when your adviser's firm closes its records for them."; a Closed account shows the first sentence only. After it: "No return is shown for an account held elsewhere." (C97). It is drawn from `GET /accounts/{id}/valuations`, 90 days up to `valuedThrough`, as the chart of C47 was before the performance pages. Each date of the "Show figures" table links to that day (C53). The "Held elsewhere" note is not repeated: it is under the "Custody" field (C17). An External account whose `valuedThrough` is `null` shows no chart and no sentence, as before. |

### Closed tax year

Page scope, field bindings and the Adviser's words: [adviser-portal-closed-tax-year](../adviser-portal/adviser-portal-closed-tax-year.md) (TY1–TY6). Field rules: [closed-tax-year](../features/closed-tax-year.md) R3, R4 and [tax-year-events](../features/tax-year-events.md) R1, R4. One call is added, under the existing `/users` prefix: `GET /users/customers/{customerId}/tax-years/{taxYear}`, with `customerId` the Customer themselves and `taxYear` the latest tax year the form offers. The portal reads `closedThrough` of the answer and nothing else. No BFF prefix is added.

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C60 | A Customer, the FIF Report or the Tax Year Income Summary granted | Reports page, one of the two selected (C50, C52) | The page reads the tax year read of the latest tax year of the select, once after the page opened, and takes its `closedThrough`. Each option of a tax year that is closed by it (TY2) ends with ", closed". Under the select, about the selected tax year: "Closed: your adviser's firm has closed its records for this tax year. While they stay closed, no transaction of this tax year can be added, changed or removed." or "Not closed yet: your adviser's firm can still add or correct transactions of this tax year, so a report made later can differ." The line follows the selection. While the read has not answered, and when it fails, there is no mark and no line, and the form works. Generate sends the body of C50 either way. The close date is not shown, and there is no link. |

### Outside date booking

Page scope, field bindings and the Adviser's words: [adviser-portal-outside-date](../adviser-portal/adviser-portal-outside-date.md) (OD1–OD10). Field rules: [outside-date-booking](../features/outside-date-booking.md) and [interest-run](../features/interest-run.md). No call and no BFF prefix is added. A Transaction is booked on its outside date as that file defines it: its `type` and detail are one row of its table (a deposit, a payout, a fill or a share transfer) and its `bookedAt` is the last instant of that detail's date.

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C57 | A Customer with a deposit, a payout, a fill or a share transfer that is booked on its outside date (OD1) | Account page activity | The "Booked at" cell shows the outside date alone, `2026-12-07`: no time, no "UTC" and no second line. The lines under the label are as before (C21, C25, C34, C40). Every other row shows `bookedAt` in local time, its Reversal too. The rows stay in the order of the server. |
| C58 | A Customer with a Custodial account whose `accruedInterest` is above 0 | Account page | Under "Paid after the end of the month." (C29): "Counted up to 7 Dec. Each day is added two days later.", with the day of `interestAccruedThrough`. |

### Performance Report

Field rules: [performance-report](../features/performance-report.md) R9–R11, R38 (report `customer-performance`, `2c8f5a36-9e1d-4b74-8a63-1f5d9c2e7b66`). No new BFF prefix: the existing `/reports` routes. The form reads nothing. Staff may schedule the report for a Customer ([report-schedule-period](../features/report-schedule-period.md), landed 2026-12-08): a Customer has no schedule, and a scheduled run is in their History with its two dates like a run they asked for (C7).

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C88 | A Customer, the report granted | Reports page, "Performance Report" selected | The period form of D116 of [adviser-portal-reports](../adviser-portal/adviser-portal-reports.md): the select "Period" with its six choices, "Last 12 months" selected, the line with the dates the choice sends, and the two date inputs of "Choose dates". Generate sends `{ reportId, parameters: { customerId: <self> } }` with `from` and `to` each only when the choice has it. No schedule controls. A 400 is shown at the form with the server's message. History shows the period as D116 does. |


### Customer Statement

Accepted and landed 2026-12-08. Field rules: [customer-statement](../features/customer-statement.md) R4–R6, R35 (report `customer-statement`, `9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77`). No new BFF prefix: the existing `/reports` routes. The form reads nothing. Staff may schedule the report for a Customer: a Customer has no schedule, and a scheduled statement is in their History with its two dates like a run they asked for (C7).

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C99 | A Customer, the report granted | Reports page, "Customer Statement" selected | The statement form of D120 of [adviser-portal-reports](../adviser-portal/adviser-portal-reports.md): the select "Period" with "Last quarter" selected, "Last half year", "Last month", "Last year" and "Choose dates", the line with the dates the choice sends, and the two date inputs of "Choose dates". Generate sends `{ reportId, parameters: { customerId: <self>, from, to } }`, always with both dates. No schedule controls. A 400 is shown at the form with the server's message. History shows the period as "<from> to <to>". |

### Trade documents

Accepted 2026-12-09, landed 2026-12-09. Field rules: [trade-confirmation](../features/trade-confirmation.md) R25, R26, R33 (report `customer-trade-confirmation`, `6e1b4c83-7a2f-4d96-a5c8-0b3e9f7d1a88`, made by an event only). No new BFF prefix and no new call but the download: `execution.documents` is on the transaction items the activity reads today. A Customer does not turn the report on or off, and is not told that a document was made.

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C100 | A Customer with a fill | Account page activity | The row of a fill (C34) has a link "Trade confirmation" when `execution.documents.confirmation` has the status `Succeeded`, and the row of the Reversal of a fill (C36) a link "Cancellation notice" when `execution.documents.cancellation` has the status `Succeeded`. Each downloads the file with `GET /reports/executions/{executionId}/download`. Any other status, and `null`, show nothing. On the Reports page the report is not in the dropdown, because it allows neither `manual` nor `scheduled`, and its executions are not in History, because the call of History sends no `triggerKind`. The panel "Notices" reads the executions of two other reports made by an event ([customer-portal-fund-tax.md](customer-portal-fund-tax.md) C175; accepted and landed 2027-01-02); a trade confirmation is not in it. |

### Advisory fees

Page scope, field bindings, the Customer's words and the acceptance (C61–C67): [customer-portal-advisory-fees](customer-portal-advisory-fees.md). Field rules: [advisory-fee-accrual](../features/advisory-fee-accrual.md), [advisory-fee-collection](../features/advisory-fee-collection.md) and [advisory-fee-at-closure](../features/advisory-fee-at-closure.md). Three reads are added, all under the existing `/accounts` prefix: the rates of an account, its charges and one closure. No BFF prefix is added. It changes C23, C33 and C26 in place. The rows are not repeated here.

### Performance pages

Page scope, field bindings, the Customer's words and the acceptance (C89–C98): [customer-portal-performance](customer-portal-performance.md) (performance roadmap PF4). Field rules: [account-performance](../features/account-performance.md) and [customer-performance](../features/customer-performance.md). Two reads are added, under the existing `/accounts` and `/users` prefixes: the performance of an own account and of the Customer themselves. No BFF prefix is added, and the portal no longer calls `GET /net-worth/funds-under-management`. It changes C45, C47 and C59 in place, and C78 of the look. The rows are not repeated here.

### Due diligence

Page scope, field bindings, the Customer's words and the acceptance (C101–C107): [customer-portal-due-diligence.md](customer-portal-due-diligence.md) (KYC roadmap KY4), accepted 2026-12-14 and landed 2026-12-14. Field rules: [due-diligence-records](../features/due-diligence-records.md) R24, [due-diligence-evidence](../features/due-diligence-evidence.md) R35 and [due-diligence-decision](../features/due-diligence-decision.md) R43. A section "Your details" on the Profile page, and one line on the Dashboard of a Customer with no account. Read only. The BFF does not change: the read is under `/users`.

### Advice

Page scope, field bindings, the Customer's words and the acceptance (C108–C124): [customer-portal-advice.md](customer-portal-advice.md) (advice roadmap AD6), accepted and landed 2026-12-23. Field rules: [fact-finds](../features/fact-finds.md) R27, [risk-profiles](../features/risk-profiles.md) R31, [advice-records](../features/advice-records.md) R40 and R41, and [advice-assignments](../features/advice-assignments.md) R20. The section "What the firm told you about itself" and the page of a disclosure line: C127–C139 of [customer-portal-disclosure.md](customer-portal-disclosure.md) (advice roadmap AD7; accepted and landed 2026-12-24), with the field rules of [advice-disclosure](../features/advice-disclosure.md) R38.

### Units of a managed fund

Page scope, field bindings, the Customer's words and the acceptance (C140–C152): [customer-portal-fund-units.md](customer-portal-fund-units.md) (managed fund roadmap MF6), accepted and landed 2026-12-27. Field rules: [fund-dealing](../features/fund-dealing.md) R41 to R43 and [fund-units](../features/fund-units.md). On the page of an account held on the platform; C34 and C100 stay as they are for a fill, and the rows of units are beside them.

The tax of a managed fund, a compensation for a pricing error and the fund updates: page scope, field bindings, the Customer's words and the acceptance (C153–C176) are in [customer-portal-fund-tax.md](customer-portal-fund-tax.md) (managed fund roadmap §9.1), accepted and landed 2027-01-02. Field rules: [fund-pricing-errors](../features/fund-pricing-errors.md), [fund-tax](../features/fund-tax.md), [fund-tax-statements](../features/fund-tax-statements.md) and [fund-update](../features/fund-update.md). No BFF prefix is added.

### Look

The look of the portal, the Dashboard and the pass over the other pages, and the acceptance (C68–C87): [customer-portal-look](customer-portal-look.md) (interface roadmap UI9). It owns the theme tokens, the heading face, the measures of the shared components, the tone of each status and the form of an amount. No call is added and the BFF does not change. It changes C2, C4, C13–C16, C22–C24, C32, C33, C39, C45, C46, C55 and C56 in place. The rows are not repeated here.

## Tests

Portal tests assert routes, role visibility (Customer only), and API-client shapes. Do not re-prove backend isolation or the BFF protocol here.

---

## Still open

- A net-worth series with External accounts (valuation-history, Out).
- Report schedules for self.
- Firm name in the shell (`tenants.read` for Customer).
- Instrument detail pages.
- A parameter schema for dynamic forms (the Reports page hard-codes three forms, the tax year form serving three reports, and a fourth with the Customer Statement).

---

## History

What changed in this file after it was accepted. Each row is a section above. The text of each change is in git (`git log -p -- docs/customer-portal/customer-portal.md`).

| Date | With | Section |
| --- | --- | --- |
| 2026-11-17 | [account-custody-mode](../features/account-custody-mode.md) | Account custody mode |
| 2026-11-18 | [custody-mode-grouping](../features/custody-mode-grouping.md) | Grouping by custody mode |
| 2026-11-19 | [adjustments](../features/adjustments.md) | Adjustments |
| 2026-11-20 | [client-money-accounts](../features/client-money-accounts.md) | Deposit instructions |
| 2026-11-20 | [deposit-matching](../features/deposit-matching.md) | Deposits |
| 2026-11-20 | [withdrawals](../features/withdrawals.md) | Bank accounts, available cash and withdrawals |
| 2026-11-22 | [account-closure](../features/account-closure.md) | Account closure |
| 2026-11-22 | [interest-run](../features/interest-run.md) | Interest run |
| 2026-11-22 | [corporate-actions](../features/corporate-actions.md) | Corporate actions |
| 2026-11-23 | [orders](../features/orders.md) | Orders and settlement |
| 2026-11-23 | [trade-settlement](../features/trade-settlement.md) | Trade settlement and broken trades |
| 2026-11-23 | [rebalances](../features/rebalances.md) | Rebalance through orders |
| 2026-11-24 | [migration-batches](../features/migration-batches.md) | Migration batches |
| 2026-11-24 | [in-kind-transfers](../features/in-kind-transfers.md) | In-kind transfers |
| 2026-11-24 | [dividends](../features/dividends.md) | Dividends |
| 2026-11-26 | [valuation-history](../features/valuation-history.md) | Valuation history |
| 2026-11-26 | — | The amendments became the sections above. No behaviour changed |
| 2026-11-27 | [external-income](../features/external-income.md) | Income on External accounts |
| 2026-11-28 | [fif-report](../features/fif-report.md) | Reports page (field bindings), FIF Report (C50, C51), Still open |
| 2026-11-28 | [income-summary](../features/income-summary.md) | Reports page (field bindings): the tax year form serves two reports. Tax Year Income Summary (C52). Still open |
| 2026-11-30 | [adviser-portal-valuation-of-a-day](../adviser-portal/adviser-portal-valuation-of-a-day.md) | Current slice, Routes: `/accounts/:id/valuation`. API calls used by the portal: the two reads. C47: the dates of the figures table link to the day. Value on a day (C53–C56) |
| 2026-11-30 | [adviser-portal-outside-date](../adviser-portal/adviser-portal-outside-date.md) | Instants: the exception. C29: the line of C58. Outside date booking (C57, C58) |
| 2026-11-30 | [closed-tax-year](../features/closed-tax-year.md) | Still open: the PDFs say whether the tax year is closed; the form does not mark it |
| 2026-12-01 | [adviser-portal-closed-day-valuations](../adviser-portal/adviser-portal-closed-day-valuations.md) | API calls used by the portal: the stored valuation of either custody mode. C47: an External account is C59. C54: the read of SD4. Stored days of an account held elsewhere (C59) |
| 2026-12-01 | [adviser-portal-closed-tax-year](../adviser-portal/adviser-portal-closed-tax-year.md) | Reports page (field bindings): `taxYear`. API calls used by the portal: the tax year read. C50, C52: the mark and the line. Closed tax year (C60). Still open: the bullet of the mark goes |
| 2026-12-02 | [customer-portal-advisory-fees](customer-portal-advisory-fees.md) | Current slice, Routes: the advisory fee on the account page. API calls used by the portal: the three reads. C23, C33: the fee owed (C61). C26: the fee of a closure (C66). Advisory fees (C61–C67) |
| 2026-12-03 | [net-worth-breakdown-fold](../features/net-worth-breakdown-fold.md) | Routes, `/dashboard`, and C4: the top holdings in the order sent, at most 10. Still open: the value of a top holding is not shown |
| 2026-12-05 | [customer-portal-look](customer-portal-look.md) | Current slice and Routes, `/dashboard`: the net worth card and the tables. C2: no group label. C4: the tables of C79–C81. C13, C16: the columns of the accounts list. C14, C15: the two lines of the card. C22, C24, C32, C39: status badges with their tone. C23, C33, C55, C56: the amounts by `formatMoney`. C45: the chart under the card. C46: the key figure. Look (C68–C87). Still open: the value of a top holding is shown |
| 2026-12-06 | [performance-report](../features/performance-report.md) | Reports page (field bindings): the period form. Performance Report (C88). Still open: three forms |
| 2026-12-06 | [customer-portal-performance](customer-portal-performance.md) | Current slice, Routes: the return on the Dashboard and on the account page. API calls used by the portal: the two performance reads, and the valuations call of an account held elsewhere. Valuation history: the calls. C45: the performance read, four periods, "Your return". C47: the section "Value and return". C59: the sentence. Performance pages (C89–C98) |
| 2026-12-08 | [report-schedule-period](../features/report-schedule-period.md) | Performance Report: staff may schedule the report; a Customer has no schedule and finds a scheduled run in their History. No page changes. Accepted, not landed |
| 2026-12-08 | [customer-statement](../features/customer-statement.md) | Reports page (field bindings): the statement form. Customer Statement (C99). Still open: a fourth form. Accepted, not landed |
| 2026-12-09 | [trade-confirmation](../features/trade-confirmation.md) | Trade documents (C100). C7, C34, C36: the links on a fill and on its Reversal; a report made by an event is not on the Reports page. Accepted, not landed |
| 2026-12-14 | [customer-portal-due-diligence.md](customer-portal-due-diligence.md) | Current slice, Routes: the section "Your details" on Profile and the line of the Dashboard. API calls used by the portal: the due diligence read, and one account read on the Dashboard. Due diligence (C101–C107). Accepted, not landed |
| 2026-12-14 | [customer-portal-due-diligence.md](customer-portal-due-diligence.md) | Landed: the section "Your details" on Profile, the line of the Dashboard and the two reads, C101–C107, as built. No rule changed |
| 2026-12-23 | [customer-portal-advice.md](customer-portal-advice.md) | Current slice, Routes: the four routes of Advice and the line on the page of an account. API calls used by the portal: the seven reads. C2: five nav items. Acceptance: the section Advice (C108–C124). Accepted, not landed |
| 2026-12-23 | [customer-portal-advice.md](customer-portal-advice.md) | The row above landed as written. No other row changed |
| 2026-12-24 | [customer-portal-disclosure.md](customer-portal-disclosure.md) | Current slice, Routes: the route of a disclosure line and the fourth section of `/advice`. API calls used by the portal: the two reads. Acceptance: the section Advice points to C127–C139. Accepted, not landed |
| 2026-12-24 | [customer-portal-disclosure.md](customer-portal-disclosure.md) | The row above landed as written. No other row changed |
| 2026-12-27 | [customer-portal-fund-units.md](customer-portal-fund-units.md) | Current slice, API calls, Acceptance: what the page of an account shows of units, and the section that points to C140–C152. Accepted, landed 2026-12-27 |
| 2027-01-02 | [customer-portal-fund-tax.md](customer-portal-fund-tax.md) | Current slice, Routes: what `/profile`, `/accounts/:id` and `/reports` gain. API calls used by the portal: the tax profile, the tax summaries, the fund updates and the two notices. Reports page (field bindings): the form of the Fund Tax Statement. C7, C28, C100: the panel "Notices", the IRD number and the part "Managed funds". Acceptance: the paragraph that points to C153–C176. Accepted and landed 2027-01-02 |
| 2027-01-03 | [posting](../features/posting.md) | C177: the activity is newest first and has a pager. API calls used by the portal: the page of the transactions call. Found in a review of the managed fund: the page showed the oldest 20 and no way to the others |
