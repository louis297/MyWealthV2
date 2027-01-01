---
title: Back Office
status: accepted
language: en
created: 2026-10-24
updated: 2027-01-02
related:
  - README.md
  - ../function-plan.md
  - ../architecture.md
  - ../glossary.md
  - ../features/identity-auth.md
  - ../features/tenants.md
  - ../features/tenant-admins.md
  - ../features/reports.md
  - ../features/instruments.md
  - back-office-instruments.md
  - ../features/tenant-custody-modes.md
  - ../features/client-money-accounts.md
  - ../adr/0014-openiddict-authorization-code-pkce.md
  - ../features/deposit-matching.md
  - ../features/interest-run.md
  - ../features/trade-settlement.md
  - ../features/in-kind-transfers.md
  - ../features/dividends.md
  - back-office-ledger.md
  - ../features/ledger-check.md
  - ../features/ledger-replay.md
  - ../features/period-close.md
  - back-office-advisory-fees.md
  - ../features/advisory-fee-accrual.md
  - ../features/compliance-role.md
  - back-office-due-diligence.md
---

# Back Office

Aspire resource `back-office`. Platform-ops UI for SystemAdmin.

Independent of the Adviser Portal. No BFF. The host is a confidential OpenIddict client; it keeps the access and refresh tokens in its encrypted HttpOnly session cookie (`SaveTokens`; only the host can decrypt it; JavaScript cannot read it; no server-side session store), then calls `webapi` with Bearer.

Accepted 2026-10-25. SystemAdmin still uses Scalar for the same verbs. The Back Office does not remove or replace the existing resource API surface. The host is landed.

---

## Current slice

**In**

- Aspire resource `back-office` (Blazor Web App + Interactive Server, MudBlazor)
- Confidential OIDC client registered on `identity` (ClientId `back-office`)
- SystemAdmin login via existing hosted login on `identity` (no `tenantCode`)
- Pages for Tenant manage and TenantAdmin manage (list / create / update / disable / enable)
- Pages for ComplianceOfficer manage (list / create / rename / disable / enable), and reserved compliance on the tenant detail ([compliance-role.md](../features/compliance-role.md) R25, R26; accepted 2026-12-17, landed 2026-12-17)
- Tenant configuration: report grants for active catalog rows only (enable / disable a report for a tenant). A platform-inactive report is not shown
- Report catalog page `/reports`: platform IsActive (disable cascades revoke of every tenant grant for that report) and AllowedTriggers (removing `"scheduled"` disables existing schedules for that report). List is `GET /reports/catalog`
- Instruments catalog management for a chosen tenant: list / create / rename / disable / enable, the tax attributes of an instrument, and its asset categories ([portfolio-purpose.md](../features/portfolio-purpose.md); accepted and landed 2026-12-23). Contract: [back-office-instruments.md](back-office-instruments.md)
- The ledger check of a Tenant with the Repair action, the ledger replay records, and the close date on the Tenant page, read only. Contract: [back-office-ledger.md](back-office-ledger.md)
- The advisory fee runs of a Tenant on the tenant configuration page: the currencies the firm has a schedule in, the newest runs and a "Run through a date" form. Contract: [back-office-advisory-fees.md](back-office-advisory-fees.md)
- The due diligence settings of a Tenant on a page of their own, `/tenants/{id}/due-diligence`, with six groups each with its own Save, and the page "Due diligence providers" with the screening connections and the identity check connections. Contract: [back-office-due-diligence.md](back-office-due-diligence.md) (accepted and landed 2026-12-18)
- Direct calls to existing `webapi` endpoints under policy `tenants.manage` (and `tenant-admins.manage`) and the instrument policies (`instruments.read` / `instruments.create` / `instruments.manage`) The pages of compliance officers call under `compliance-officers.manage`.

**Out**

- BFF (not required; the Blazor host holds the session)
- React / public SPA token stack
- Physical delete (model is disable)
- Adviser / Customer manage in this slice (SystemAdmin currently receives 403 on `/users/advisers` and `/users/customers`; do not reopen Phase 1 people routes here)
- Report catalog AllowedTriggers is in (platform-level schedule permission)
- Running or scheduling reports (those are firm verbs; SystemAdmin has no `reports.*.*` policies)
- Cross-tenant ledger pages (Accounts, Transactions, Holdings, Net worth) — later slice
- Impersonation / “enter this tenant” header switching

---

## Host and auth

| Concern | Choice |
| --- | --- |
| Aspire resource | `back-office` |
| Project | `src/BackOffice` |
| UI stack | Blazor Web App + Interactive Server. Component library: MudBlazor. No functional change from the accepted page contract |
| OIDC client | Confidential, `ClientId = back-office`, secret via Aspire parameter (not in git) |
| Login | Redirect to hosted `/login` on `identity`. SystemAdmin omits `tenantCode` |
| Session | Encrypted HttpOnly cookie on the Back Office host. Access + refresh live in the cookie; no server-side session store |
| Identity cookie | Isolated. IdentityHost uses a per-client cookie scheme for `back-office`. Login on Adviser Portal does not authenticate Back Office, and the reverse. See identity-auth §4.3. |
| Resource calls | Typed `HttpClient` to `webapi` with Bearer access token |
| CORS | None required on `webapi` (server-to-server) |

Redirect URI and post-logout follow the same pattern as the Adviser Portal BFF (`{backOfficeOrigin}/signin-oidc`, post-logout `{backOfficeOrigin}/`). Development launchSettings port is not locked.

---

## Routes

| Path | Who | Notes |
| --- | --- | --- |
| `/` | SystemAdmin | Home / navigation |
| `/tenants` | SystemAdmin | List + filter; links to create / detail |
| `/tenants/new` | SystemAdmin | Create (name, code, reportingCurrency) |
| `/tenants/{id}` | SystemAdmin | Detail + core settings (rename / reporting currency / disable / enable) |
| `/tenants/{id}/config` | SystemAdmin | Tenant configuration (grants for active catalog reports only) |
| `/tenants/{id}/due-diligence` | SystemAdmin | The due diligence settings of the Tenant. See [back-office-due-diligence.md](back-office-due-diligence.md) |
| `/tenants/{id}/managed-funds/{fundId}` | SystemAdmin | A managed fund of the Tenant, read only, with its fund bank accounts and fund safekeeping accounts. See [back-office-managed-funds.md](back-office-managed-funds.md) (accepted and landed 2026-12-27). It also has a section State and the Instruments that the income of the fund waits for: [back-office-fund-tax.md](back-office-fund-tax.md) (accepted and landed 2027-01-02) |
| `/tenants/{id}/advice`, with `/risk-questionnaire/new` and `/risk-questionnaire/versions/{number}` under it | SystemAdmin | The advice settings of the Tenant and its risk questionnaire: the page, the form of a new version and the page of one version. The tenant detail has a button "Advice" beside "Due diligence". See [back-office-advice.md](back-office-advice.md) (BO-A1 to BO-A16; accepted and landed 2026-12-23) |
| `/tenants/{id}/advice/disclosure-statement/new` and `/tenants/{id}/advice/disclosure-statement/versions/{number}` | SystemAdmin | The form of a new version of the firm's disclosure statement, and the page of one version. The statement and the disclosure setting are the group Disclosure of the page Advice. See [back-office-disclosure.md](back-office-disclosure.md) (BO-DS1 to BO-DS18; accepted and landed 2026-12-24) |
| `/reports` | SystemAdmin | Platform catalog. `GET /reports/catalog`. Set IsActive and AllowedTriggers |
| `/instruments` | SystemAdmin | Tenant instrument catalog. Requires tenant selection. See [back-office-instruments.md](back-office-instruments.md) |
| `/instruments/new` | SystemAdmin | Create instrument for the chosen tenant |
| `/instruments/{id}` | SystemAdmin | Detail + rename / disable / enable, the tax attributes section, and the asset categories section (accepted and landed 2026-12-23) |
| `/market-data` | SystemAdmin | Market data connections and the state of each price feed. `GET /market-data-connections`. See "Simulated instruments" below (BO22, BO23); the corporate action feed and the newest announcements are in "Corporate actions" (BO24, BO25) |
| `/broker` | SystemAdmin | Broker connections, the state of each execution report feed and the newest execution reports. `GET /broker-connections`, `GET /execution-reports`. See "Orders and settlement" below (BO26–BO28) |
| `/tenants/{id}/ledger-check` | SystemAdmin | The ledger check of the Tenant and the Repair action. Optional query `accountId`. See [back-office-ledger.md](back-office-ledger.md) |
| `/tenants/{id}/ledger-replays` | SystemAdmin | The ledger replay records of the Tenant. Optional queries `accountId`, `instrumentId`, `page`. See [back-office-ledger.md](back-office-ledger.md) |
| `/ledger-replays/{id}` | SystemAdmin | One ledger replay record with its restated legs. See [back-office-ledger.md](back-office-ledger.md) |
| `/due-diligence-providers` | SystemAdmin | The screening connections and the identity check connections with the state of their last send. `GET /screening-connections`, `GET /identity-check-connections`. See [back-office-due-diligence.md](back-office-due-diligence.md) |
| `/tenant-admins` | SystemAdmin | List (filter by tenant, search); links to create / detail |
| `/tenant-admins/new` | SystemAdmin | Create (tenant, name, email, password) |
| `/tenant-admins/{id}` | SystemAdmin | Detail + rename / disable / enable |
| `/compliance-officers` | SystemAdmin | List (filter by tenant, search); links to create / detail. See "Compliance officers" below (BO37, BO38) |
| `/compliance-officers/new` | SystemAdmin | Create (tenant, name, email, password) |
| `/compliance-officers/{id}` | SystemAdmin | Detail + rename / disable / enable |
| `/forbidden` | any | Wrong role or missing policy |

All routes require an authenticated SystemAdmin. Other roles that reach the host are shown `/forbidden`.

---

## Pages (field bindings)

Consumes existing endpoints plus the catalog IsActive write. Field rules and validation live in the Feature Specs.

### Tenants

- List: `GET /tenants` (envelope, `isEnabled`, search). The live tenants query name is `isEnabled`, not `enabledOnly`.
- Create: `POST /tenants` — name, code, reportingCurrency
- Update: `PUT /tenants/{id}` — name and/or reportingCurrency (Code immutable)
- Disable / Enable: existing disable/enable verbs
- Display `isActive` / `status` as returned
- The detail page shows the close date (`closedThrough` of the item), read only, and has the buttons Ledger check and Ledger replays ([back-office-ledger.md](back-office-ledger.md) BO-L1, BO-L2). `PUT /tenants/{id}` does not carry the date

### TenantAdmins

- List: `GET /users/tenant-admins` (filter by tenant PublicId, search, `enabledOnly`)
- Create: `POST /users/tenant-admins` — tenantId, name, email, password (lands Active)
- Update: rename only (email and tenant immutable)
- Disable / Enable: existing verbs (last-admin disable allowed)
- Display `status` and `isActive`
- Tenant fields show the tenant Name, never the PublicId. The list filter is a tenant picker over every tenant (`GET /tenants`, no `isEnabled`), with an "All tenants" option. The create form is a tenant picker over enabled tenants only (`GET /tenants?isEnabled=true`). The detail page loads `GET /tenants/{tenantId}` and shows the Name as a link to the tenant detail. The PublicId is still what the page sends on the wire

### Tenant configuration

Reached from tenant detail (`/tenants/{id}/config`). All verbs use `tenants.manage`.

**Report grants** (enable / disable an active catalog report for this tenant)

- List: `GET /tenants/{tenantId}/reports` — active catalog rows for that tenant. Each item includes `granted`. Platform-inactive reports are omitted
- The page also skips a row whose `isActive` is false
- Each row shows Code, Name, Scope, and `granted`. There is no Catalog column
- Enable when `granted` is false calls `POST /tenants/{tenantId}/reports` with that report id
- Disable when `granted` is true calls `DELETE /tenants/{tenantId}/reports/{reportId}`
- The page does not ask for a report id
- New tenants have no grants; the UI does not auto-grant
- Revoke also removes that tenant’s Hangfire recurring jobs for the report (existing behaviour); schedule and execution rows stay
- Do not offer “run” or “schedule” actions — SystemAdmin has no `reports.*.*` policies

Core tenant settings (name, reporting currency, tenant IsActive) stay on the detail page. Configuration is the place for per-tenant feature flags and grants.

### Report catalog

Platform page (`/reports`). All verbs use `tenants.manage`.

- List: `GET /reports/catalog`. Every catalog row (Code, Name, Scope, IsActive, AllowedTriggers). Inactive rows are included. No `granted` field.
- Set IsActive: `PUT /reports/{id}` with `{ "isActive": true|false }`.
- Transition to false revokes every `TenantReports` row for that report and removes the related Hangfire recurring jobs. `ReportSchedule` and `ReportExecution` rows stay.
- Transition to true restores no grants. Each tenant must be re-granted on its configuration page.
- Set AllowedTriggers: same `PUT /reports/{id}` may include `{ "allowedTriggers": ["manual","scheduled"] }` (or a subset). Known values only: `manual`, `scheduled`, `event`.
- Removing `"scheduled"` disables every existing `ReportSchedule` for that report (sets IsActive false and removes the Hangfire job). Rows stay. Grants are not revoked.
- Adding `"scheduled"` does not re-enable previously disabled schedules.
- Do not offer run or schedule actions.

### Instruments

Tenant instrument catalog for a chosen tenant. Full field bindings and acceptance: [back-office-instruments.md](back-office-instruments.md).

- List: `GET /instruments?tenantId=` (required). Search, `enabledOnly`, paging.
- Create: `POST /instruments` with `tenantId`, `symbol`, `name`, `quoteCurrency`.
- Detail: `GET /instruments/{id}`. Rename via `PUT` (symbol and/or name + `rowVersion`). Disable / enable via `POST …/disable` and `POST …/enable` with `rowVersion`.
- Tax attributes: a section on the detail page for the issuer country (picker from `GET /countries`) and the FIF treatment per tax year, saved with `PUT /instruments/{id}/tax-attributes`; the list shows Country and FIF treatment columns ([back-office-instruments.md](back-office-instruments.md) BO-I9 to BO-I12, [instrument-tax-attributes.md](../features/instrument-tax-attributes.md)).
- QuoteCurrency immutable. No price. No physical delete. No ledger navigation from this page.

---

## Acceptance (BO)

| ID | Behaviour |
| --- | --- |
| BO1 | Unauthenticated visit to any page redirects to hosted login on `identity` |
| BO2 | SystemAdmin completes login without `tenantCode` and lands on `/` |
| BO3 | Non-SystemAdmin who obtains a token for this client is shown `/forbidden` |
| BO4 | Tenant list, create, rename, change reporting currency, disable, and enable succeed against the existing `/tenants` endpoints |
| BO5 | TenantAdmin list (filtered by tenant), create, rename, disable, and enable succeed against the existing `/users/tenant-admins` endpoints |
| BO6 | Code and email remain immutable in the UI |
| BO7 | Disable is the only removal path; no physical delete action is offered |
| BO8 | From a tenant, SystemAdmin sees every active catalog report with Code, Name, Scope, and `granted` (Granted or Not granted). A platform-inactive report is not shown, including when the client payload still contains one. Enable calls `POST` when `granted` is false. Disable calls `DELETE` when `granted` is true. The page does not ask for a report id and does not run or schedule. For a Tenant that has a managed fund, a sentence under the table names the reports of a managed fund that the firm is not granted ([back-office-fund-tax.md](back-office-fund-tax.md) BO-T8; accepted and landed 2027-01-02) |
| BO9 | The configuration page does not offer run or schedule actions |
| BO10 | Sign-out revokes refresh and ends the session; next visit is hosted login. IdentityHost clears only the `back-office` scheme cookie (identity-auth A16). |
| BO11 | `/reports` lists `GET /reports/catalog`, including inactive rows. Setting IsActive to false calls `PUT /reports/{id}` and the backend revokes every tenant grant for that report (Hangfire cleaned; schedule and execution rows stay; schedule `IsActive` unchanged). Setting it back to true restores no grants. Setting AllowedTriggers to omit `"scheduled"` disables every schedule for that report (rows stay; no grant revoke). Adding `"scheduled"` does not re-enable those schedules |
| BO12 | After a successful Adviser Portal login in the same browser, an unauthenticated Back Office visit still shows hosted `/login`. No silent code for the Portal subject. |
| BO13 | Instruments list requires a tenant selection and calls `GET /instruments?tenantId=`. Create, rename, disable, and enable send the shapes in [back-office-instruments.md](back-office-instruments.md). QuoteCurrency is not editable. No physical delete. |

---

### Refresh exchange moves to Shared

Field rules: [bff-adviser-portal.md](../features/bff-adviser-portal.md). The rules are RF1–RF8 of its §4.1.

Back Office refreshes its tokens through the shared `RefreshTokenExchange` (`src/Shared`), the same code both BFFs use: concurrent grants are joined, a rotated refresh token is remembered for 30 minutes, and the chain is followed. Back Office keeps `ValidatePrincipalAsync` and `CookieAccessTokens`. Tests: `BackOfficeRefreshTests`.

---

### Allowed custody modes

Field rules: [tenant-custody-modes.md](../features/tenant-custody-modes.md). No new route.

- `/tenants/new`: a required "Custody modes" group with two checkboxes, "External accounts" and "Custodial accounts", both checked when the form opens. `POST /tenants` carries the checked values as `allowedCustodyModes`.
- `/tenants/{id}`: shows the allowed custody modes next to the reporting currency. The edit form has the same two checkboxes, set from the item, and every `PUT /tenants/{id}` carries `allowedCustodyModes` with name, reporting currency and `rowVersion`. Under the group: "Changing this affects only new accounts."
- The setting is on the detail page, not on `/tenants/{id}/config`, because `PUT /tenants/{id}` writes it together with the name and `rowVersion` the detail page already holds.
- `/tenants` list: no new column.

| ID | Behaviour |
| --- | --- |
| BO14 | New tenant: both custody mode boxes are checked on open. Create is disabled while neither is checked. The POST carries exactly the checked values. A 400 on `errors.AllowedCustodyModes` is shown on the form |
| BO15 | Tenant detail: the boxes reflect the item's `allowedCustodyModes`. Save sends `allowedCustodyModes` with name, reporting currency and `rowVersion`, and is disabled while neither is checked. The page shows "Changing this affects only new accounts." |

---

### Client money accounts

Field rules: [client-money-accounts.md](../features/client-money-accounts.md).

- `/tenants/{id}/config` gains a "Client money accounts" section under the report grants. Calls: `GET /tenants/{tenantId}/client-money-accounts`, `POST /tenants/{tenantId}/client-money-accounts`, `POST …/{id}/disable` and `POST …/{id}/enable` with `rowVersion`, and `GET /currencies?enabledOnly=true` for the currency picker. All use `tenants.manage`.
- No edit action: a client money account has no PUT.

| ID | Behaviour |
| --- | --- |
| BO16 | `/tenants/{id}/config` gains a "Client money accounts" section under the report grants: a table from `GET /tenants/{tenantId}/client-money-accounts` with Currency, Bank, Account name, Account number and Active, and Disable / Enable per row (sending its `rowVersion`). An "Add client money account" form: currency picker over enabled currencies (`GET /currencies?enabledOnly=true`), bank name, account name, account number. A 400 is shown at its field. After a write the table reloads. |
| BO17 | No edit action. Under the table: "Details cannot be changed. To correct them, disable the account and add a new one. Disabling the last account in a currency stops new Custodial accounts in that currency." |

---

### Bank connection and feed status

Field rules: [deposit-matching.md](../features/deposit-matching.md).

- The client money accounts section (BO16) shows each row's bank connection and the state of its statement feed, and the add form names the connection. New call: `GET /bank-connections` (`tenants.manage`). The create call sends `bankConnection`.

| ID | Behaviour |
| --- | --- |
| BO18 | The client money accounts table (BO16) gains a "Connection" column (`bankConnection`) and a "Statement" column from `bankFeed`: `null` → "Not read yet"; `lastFailedAt` later than `lastSucceededAt` (or no success) → "Failing since <lastFailedAt>: <failure label>"; otherwise "Read <lastSucceededAt>". Failure labels: Unreachable "Bank not reachable", Timeout "Bank did not answer in time", Unauthorized "Bank refused the key", Unavailable "Bank unavailable", UnknownAccount "Bank does not know this account", BadResponse "Bank answer not understood", InvalidLine "Statement line rejected". |
| BO19 | The add form gains a required "Bank connection" select from `GET /bank-connections`. With one connection it is preselected. With none the form shows "No bank connection is configured." and cannot be submitted. A 400 `errors.BankConnection` is shown at the select. |

---

### Interest runs

Field rules: [interest-run.md](../features/interest-run.md). The tenant configuration page gains the Tenant's interest runs and the manual trigger of roadmap D18. Calls: `GET /interest/runs?tenantId=` (`interest-runs.read`) and `POST /interest/runs` (`interest-runs.start`). No interest rate page: a SystemAdmin has no interest rate permission.

| ID | Behaviour |
| --- | --- |
| BO20 | `/tenants/{id}/config` gains an "Interest runs" section: the newest ten runs from `GET /interest/runs?tenantId=` with As of, Trigger, Accounts, Failed, Posted and the totals per currency. |
| BO21 | A "Run for a date" form in that section: an as-of date (default yesterday, UTC) and Run, which posts `POST /interest/runs` and reloads the table. A 400 `errors.AsOfDate` is shown at the date. Under the form: "Runs every day by itself. Use this after a missed run. A run for a day already done changes nothing." |

---

### Simulated instruments

Field rules: [simulated-instruments.md](../features/simulated-instruments.md). The Instruments pages show which instruments a market data connection prices, and a new page lists the connections. New call: `GET /market-data-connections` (`tenants.manage`). The instrument item carries `marketDataConnection`.

| ID | Behaviour |
| --- | --- |
| BO22 | The Instruments list and detail pages ([back-office-instruments.md](back-office-instruments.md)) show "Prices from <connection>" under the symbol of an instrument whose `marketDataConnection` is set. The create form notes: "A symbol that ends with a market data suffix (for example .SIM) is priced by that connection." |
| BO23 | A new page "Market data" (`/market-data`, in the navigation) lists `GET /market-data-connections`: Name, Adapter, Suffix and Prices: `null` → "Not read yet"; `lastFailedAt` later than `lastSucceededAt` (or no success) → "Failing since <lastFailedAt>: <failure label>"; otherwise "Read <lastSucceededAt>". Times as BO18. Failure labels: Unreachable "Market data source not reachable", Timeout "Market data source did not answer in time", Unauthorized "Market data source refused the key", Unavailable "Market data source unavailable", BadResponse "Market data answer not understood". With no connection: "No market data connection is configured. Every instrument is priced by EODHD." |

---

### Corporate actions

Field rules: [corporate-actions.md](../features/corporate-actions.md). The Market data page shows the state of each connection's corporate action feed and the newest announcements. New call: `GET /corporate-action-announcements` (`tenants.manage`). The connection item carries `corporateActions`.

| ID | Behaviour |
| --- | --- |
| BO24 | The Market data page (BO23) gains a "Corporate actions" column from `corporateActions`, with the same three states as the Prices column; InvalidItem is labelled "The party sent a record that cannot be read". |
| BO25 | Under the connections, the newest twenty announcements from `GET /corporate-action-announcements`: Received, Connection, Symbol, Kind ("Unknown" for `null`), Ratio, Ex-date, Party status, Version, Status and Reason (UnsupportedKind "Kind not supported", Invalid "Not valid", NoInstrument "No firm lists this instrument", AlreadyEffective "Already applied", Superseded "An older version"). A status filter (default All). A row skipped as `AlreadyEffective` is shown in red: it needs a person. |

---

### Orders and settlement

Field rules: [orders.md](../features/orders.md). The Tenant forms set the firm's broker connection, and a new Broker page shows each connection's execution report feed and the newest reports. New calls: `GET /broker-connections` and `GET /execution-reports` (`tenants.manage`). The tenant item carries `brokerConnection`.

| ID | Behaviour |
| --- | --- |
| BO26 | The Tenant create and edit forms gain "Broker connection": a select of `GET /broker-connections` names, with "None" only on create. The Tenant page shows it. An unknown name's 400 is shown at the field. |
| BO27 | A "Broker" page lists `GET /broker-connections`: Name, Adapter and "Reports" with the three states of the Prices column of BO23 (never read, last success, failing since with the failure label; InvalidItem "The party sent a record that cannot be read"). |
| BO28 | Under the connections, the newest twenty reports from `GET /execution-reports`: Received, Connection, Kind ("Unknown" for `null`), Client order id, Quantity, Price, Status and Reason (UnsupportedKind "Kind not supported", UnknownOrder "No such order", UnknownFill "No such fill", Overfill "More than the order", Repeated "Already known"). A status filter (default All). A row skipped as `UnknownOrder`, `UnknownFill` or `Overfill` is shown in red: it needs a person. |

---

### Trade settlement and broken trades

Field rules: [trade-settlement](../features/trade-settlement.md).

| ID | Behaviour |
| --- | --- |
| BO29 | Back Office Broker page (BO27, BO28): the connection row shows "Settles in USD, NZD" from `settlementCurrencies`; the report list shows kinds `Broken` and `Settlement` with the settlement id, and the reason labels FillSettled "The trade has already settled", FillBroken "The trade was cancelled", UnknownSettlement "No trades for this settlement". `FillSettled` and `UnknownSettlement` rows are red. |

---

### In-kind transfers

Field rules: [in-kind-transfers](../features/in-kind-transfers.md). Field rules live there (R2–R7). Calls: `/tenants/{tenantId}/safekeeping-accounts` and `GET /custodian-connections`, both `tenants.manage`.

| ID | Behaviour |
| --- | --- |
| BO30 | The Tenant page gains a "Safekeeping accounts" section from `GET /tenants/{tenantId}/safekeeping-accounts`: Currency, Custodian, Account name, Account number, Connection, Active, and the feed with the three states of the Prices column of BO23 (never read, last success, failing since with the failure label) and "Positions as at". "Add" opens a form with the R3 fields and a select of `GET /custodian-connections` names. Disable and Enable act with `rowVersion`. A 400 (a second active account in the currency, a number in use) is shown at its field. |
| BO31 | A "Custodian" page lists `GET /custodian-connections`: Name and Adapter. |
| BO32 | The failure labels add UnknownAccount "The custodian does not know this account". |

---

### Dividends

Field rules: [dividends](../features/dividends.md). Field rules live there (R10). Calls: the existing `GET /corporate-action-announcements`.

| ID | Behaviour |
| --- | --- |
| BO33 | The announcements list (BO25) shows Kind "Dividend" and, in the Ratio column, "<amountPerShare> <currency> per share", with "plan <reinvestmentPrice>" when there is one. |

---

### Valuation runs

Field rules: [valuation-run.md](../features/valuation-run.md). The tenant configuration page gains the Tenant's valuation runs and the manual trigger of valuation-run R15. Calls: `GET /valuation-runs?tenantId=` (`valuation-runs.read`) and `POST /valuation-runs` (`valuation-runs.start`). No page shows a stored valuation. Since [closed-day-valuations](../features/closed-day-valuations.md) (accepted 2026-11-30) a run also stores the closed days of External accounts, and its counts cover both custody modes; the section does not change.

| ID | Behaviour |
| --- | --- |
| BO34 | `/tenants/{id}/config` gains a "Valuation runs" section: the newest ten runs from `GET /valuation-runs?tenantId=` with Through, Trigger (Scheduled "Daily run", Manual "Run by the platform team"), Accounts, Failed (in red when above 0), Days stored and Incomplete. For a Tenant that has a managed fund the table has six columns more ([back-office-managed-funds.md](back-office-managed-funds.md) BO-F8; accepted and landed 2026-12-27), and three more with two lines in the column "Dealt" and a sentence under the table ([back-office-fund-tax.md](back-office-fund-tax.md) BO-T1 to BO-T3; accepted and landed 2027-01-02). |
| BO35 | A "Run through a date" form in that section: a through date (default the last final day: today minus two days, UTC) and Run, which posts `POST /valuation-runs` and reloads the table. A 400 `errors.ThroughDate` is shown at the date. Under the form: "Runs every day by itself. Use this after a missed run. A day already stored is never valued again, and the last two days cannot be stored yet." |

---

### Ledger check, ledger repair and the close date

Field rules: [ledger-check.md](../features/ledger-check.md), [ledger-replay.md](../features/ledger-replay.md) and [period-close.md](../features/period-close.md). The routes, the field bindings, the messages and the acceptance (BO-L1 to BO-L18) are in [back-office-ledger.md](back-office-ledger.md). Calls: `GET /tenants/{tenantId}/ledger-check`, `POST /ledger-replays`, `GET /ledger-replays`, `GET /ledger-replays/{id}` and `closedThrough` on `GET /tenants/{id}`, all `tenants.manage`. No nav item; the Tenant page links to the two list pages. The Back Office does not change the close date and has no ledger write but a repair.

---

### Advisory fee runs

Field rules: [advisory-fee-accrual.md](../features/advisory-fee-accrual.md), [advisory-fee-collection.md](../features/advisory-fee-collection.md) and [advisory-fee-at-closure.md](../features/advisory-fee-at-closure.md). The field bindings and the acceptance (BO-A1 to BO-A5) are in [back-office-advisory-fees.md](back-office-advisory-fees.md). Calls: `GET /fees/advisory-runs?tenantId=` (`advisory-fee-runs.read`), `POST /fees/advisory-runs` (`advisory-fee-runs.start`) and `GET /fees/advisory-schedules?tenantId=` (`fees.read`). The section sits on the tenant configuration page under "Valuation runs". It has no page for a run and no schedule form.

### Firm details

Accepted and landed 2026-12-08. Field rules: [customer-statement](../features/customer-statement.md) R29–R31, R36, and [tenants](../features/tenants.md) R24. No new route: `firmDetails` is a member of the tenant item and of the bodies of `POST /tenants` and `PUT /tenants/{id}` (`tenants.manage`).

- `/tenants/{id}`: shows the firm details under the allowed custody modes. The edit form has a group "Firm details" with four fields, set from the item: "Name on documents", "Address" (a text area of 4 lines), "Contact line" and "Other line". Under the group: "Printed on documents for customers. Leave the name empty to print the name of the tenant."
- `/tenants/new`: the same group, empty.
- The group is on the detail page, not on `/tenants/{id}/config`, for the reason the custody modes are: `PUT /tenants/{id}` writes it with the name and the `rowVersion` the page already holds.

| ID | Behaviour |
| --- | --- |
| BO36 | Tenant detail: the four fields show the item's `firmDetails`. Save sends `firmDetails` with the four values, a field left empty as an empty text, together with name, reporting currency, `allowedCustodyModes` and `rowVersion`. New tenant: the POST carries `firmDetails` with what was typed. A 400 on `errors.FirmDetails` is shown at the group. The page shows the sentence under the group |

---

### Compliance officers

Accepted 2026-12-17, landed 2026-12-17. Field rules: [compliance-role.md](../features/compliance-role.md) R5 to R7 and R25. Calls: `GET /users/compliance-officers`, `GET /users/compliance-officers/{id}`, `POST /users/compliance-officers`, `PUT …/{id}`, `POST …/{id}/disable` and `POST …/{id}/enable`, each under `compliance-officers.manage`, and `GET /tenants` for the pickers.

- Three routes, `/compliance-officers`, `/compliance-officers/new` and `/compliance-officers/{id}`, and a nav item "Compliance officers" under "Tenant admins". The pages are those of "TenantAdmins" above, with the same fields: the list filters by a tenant picker over every tenant with "All tenants", a search and enabled people only; create takes a tenant from a picker over enabled tenants, a name, an email address and a password; the detail page renames, disables and enables.
- The list opens with the tenant of `?tenantId=` chosen. The tenant detail has a button "Compliance officers" beside "Tenant admins", which opens `/compliance-officers?tenantId={id}`.
- Under the create form: "You choose the first password. Ask the person to change it at the first sign-in."
- A compliance officer signs in to the Adviser Portal, not here.

| ID | Behaviour |
| --- | --- |
| BO37 | ComplianceOfficer list (filtered by tenant, by the search and by enabled people only), create, rename, disable and enable succeed against the `/users/compliance-officers` endpoints, with the `rowVersion` on the three writes of a person. The email address and the tenant are immutable in the UI. A 400 is shown at its field; the 400 of the last active officer of a tenant that reserves compliance is shown on the detail page with the server's sentence. No physical delete action is offered |
| BO38 | Tenant fields show the tenant Name, never the PublicId, and the detail page links the Name to the tenant detail. The nav has the item "Compliance officers" under "Tenant admins". The tenant detail has the button "Compliance officers", and the list it opens has that tenant chosen. The create form shows the sentence about the first password |

---

### Reserved compliance

Accepted 2026-12-17, landed 2026-12-17. Field rules: [compliance-role.md](../features/compliance-role.md) R14 to R17 and R26, and [tenants](../features/tenants.md) R31. No new route: `compliance` is a member of the tenant item and of the body of `PUT /tenants/{id}` (`tenants.manage`).

- `/tenants/{id}`: shows a group "Compliance" under the firm details, with "Reserved for compliance officers" as Yes or No. The edit form has one checkbox in that group, "Only compliance officers decide on due diligence", set from the item. Under the group: "While this is on, firm administrators cannot approve due diligence records, and cannot read risk ratings, screening hits, alerts, suspicion records and due diligence files. Turning it off gives all of that to every firm administrator again."
- `/tenants/new`: no such group. A new tenant has no compliance officer, and the server takes `"reserved": true` only for a tenant that has an active one.
- The group is on the detail page, not on `/tenants/{id}/config`, for the reason the custody modes are: `PUT /tenants/{id}` writes it with the name and the `rowVersion` the page already holds.

| ID | Behaviour |
| --- | --- |
| BO39 | Tenant detail: the group shows the item's `compliance.reserved`, and the checkbox follows it. Save sends `compliance` with `reserved` as the checkbox has it, together with name, reporting currency, `allowedCustodyModes`, `firmDetails` and `rowVersion`. A 400 on `errors.Compliance` is shown at the group with the server's sentence. The page shows the sentence under the group |
| BO40 | New tenant: the form has no group Compliance, and the POST carries no `compliance` |

---

### Managed funds

Accepted and landed 2026-12-27. Field rules: [managed-funds](../features/managed-funds.md) R17 and R18 and [fund-charges](../features/fund-charges.md) R22. The configuration page gains the sections "Managed funds" and "Firm bank accounts", a fund gets a page, and the ledger pages and the Instruments pages show an account and a unit of a fund. The routes, the field bindings and the acceptance (BO-F1 to BO-F13) are in [back-office-managed-funds.md](back-office-managed-funds.md).

What a SystemAdmin reads of the pricing errors, the income, the tax, the fund updates and the limits of a fund is in [back-office-fund-tax.md](back-office-fund-tax.md) (BO-T1 to BO-T11; accepted and landed 2027-01-02): the page of a fund gains a section State, read only, and names the Instruments that the income of the fund waits for.

---

### Due diligence settings

Accepted 2026-12-18, landed 2026-12-18. Field rules: [tenants](../features/tenants.md) R25 to R30 and the due diligence Feature Specs it names. The routes, the field bindings and the acceptance (BO-D1 to BO-D20) are in [back-office-due-diligence.md](back-office-due-diligence.md). Calls: `GET /tenants/{id}`, `PUT /tenants/{id}` with one of `riskRatings`, `review`, `screening`, `identityChecks`, `monitoring` and `recordKeeping` at a time, `GET /screening-connections` and `GET /identity-check-connections`, all `tenants.manage`. The tenant detail gets a button "Due diligence" beside "Compliance officers", and the new tenant form a sentence; neither form sends any of the six. The nav gets the item "Due diligence providers" under "Custodian".

---

## Tests

Back Office tests assert routes, role gate, and that the UI client sends the shapes expected by the existing Feature Specs. Do not re-prove backend isolation or dual-write here.

---

## Later slices

- Advisers (requires policy amendment: grant `advisers.manage` to SystemAdmin and accept `tenantId` on create)
- Cross-tenant ledger inspection (Accounts, Transactions, Holdings, Net worth)
- Portfolios catalog management (same SystemAdmin + `tenantId` pattern as instruments; page contract not yet written)
- Further tenant configuration (invitation settings, etc.) as those slices land. Trade fee schedules: no Back Office page for now (decided 2026-11-15); SystemAdmin uses `/fees/trade-schedules` through Scalar ([features/trade-fees.md](../features/trade-fees.md) §9). Advisory fee schedules: no Back Office page either; SystemAdmin uses `/fees/advisory-schedules` through Scalar, and the firm's TenantAdmin sets them in the Adviser Portal ([back-office-advisory-fees.md](back-office-advisory-fees.md))

These stay out until their own page slices are written.

---

## History

What changed in this file after it was accepted. Each row is a section above. The text of each change is in git (`git log -p -- docs/backoffice/back-office.md`).

| Date | With | Section |
| --- | --- | --- |
| 2026-11-13 | [bff-adviser-portal.md](../features/bff-adviser-portal.md) | Refresh exchange moves to Shared |
| 2026-11-18 | [tenant-custody-modes.md](../features/tenant-custody-modes.md) | Allowed custody modes |
| 2026-11-20 | [client-money-accounts.md](../features/client-money-accounts.md) | Client money accounts |
| 2026-11-20 | [deposit-matching.md](../features/deposit-matching.md) | Bank connection and feed status |
| 2026-11-22 | [interest-run.md](../features/interest-run.md) | Interest runs |
| 2026-11-22 | [simulated-instruments.md](../features/simulated-instruments.md) | Simulated instruments |
| 2026-11-22 | [corporate-actions.md](../features/corporate-actions.md) | Corporate actions |
| 2026-11-23 | [orders.md](../features/orders.md) | Orders and settlement |
| 2026-11-23 | [trade-settlement](../features/trade-settlement.md) | Trade settlement and broken trades |
| 2026-11-24 | [in-kind-transfers](../features/in-kind-transfers.md) | In-kind transfers |
| 2026-11-24 | [dividends](../features/dividends.md) | Dividends |
| 2026-11-26 | — | The amendments became the sections above. No behaviour changed |
| 2026-11-26 | [valuation-run](../features/valuation-run.md) | Valuation runs |
| 2026-11-30 | [back-office-ledger](back-office-ledger.md) | Ledger check, ledger repair and the close date |
| 2026-11-30 | [closed-day-valuations](../features/closed-day-valuations.md) | Valuation runs: the counts cover both custody modes |
| 2026-12-02 | [back-office-advisory-fees](back-office-advisory-fees.md) | Current slice, Advisory fee runs (BO-A1–BO-A5), Later slices |
| 2026-12-08 | [customer-statement](../features/customer-statement.md) | Firm details (BO36). Accepted, not landed |
| 2026-12-17 | [compliance-role.md](../features/compliance-role.md) | Compliance officers (BO37, BO38). Reserved compliance (BO39, BO40). Current slice, Routes, Later slices. Accepted, not landed |
| 2026-12-17 | [compliance-role.md](../features/compliance-role.md) | Compliance officers (BO37, BO38) and Reserved compliance (BO39, BO40) landed as written. The refusal of the last officer is shown with the server's sentence through `ComplianceOfficerText.Refusal`. No behaviour changed |
| 2026-12-18 | [back-office-due-diligence](back-office-due-diligence.md) | Current slice, Routes, Due diligence settings (BO-D1 to BO-D20), Later slices. Accepted, not landed |
| 2026-12-18 | [back-office-due-diligence](back-office-due-diligence.md) | Due diligence settings (BO-D1 to BO-D20) landed as written. No behaviour changed |
| 2026-12-23 | [portfolio-purpose.md](../features/portfolio-purpose.md) | Current slice, Routes: the asset categories section of the instrument page (BO-I13 to BO-I16 of [back-office-instruments.md](back-office-instruments.md)). Accepted, not landed |
| 2026-12-23 | [portfolio-purpose.md](../features/portfolio-purpose.md) | The row above landed as written. No rule changed |
| 2026-12-23 | [back-office-advice.md](back-office-advice.md) | Routes: the page Advice of a Tenant, the form of a new version of the risk questionnaire and the page of a version; the button "Advice" on the tenant detail. Accepted, not landed |
| 2026-12-23 | [back-office-advice.md](back-office-advice.md) | The row above landed as written. No other row changed |
| 2026-12-24 | [back-office-disclosure.md](back-office-disclosure.md) | Routes: the form of a new version of the disclosure statement and the page of a version. Accepted, not landed |
| 2026-12-24 | [back-office-disclosure.md](back-office-disclosure.md) | The row above landed as written. No other row changed |
| 2026-12-27 | [back-office-managed-funds.md](back-office-managed-funds.md) | Routes: the page of a fund. A section "Managed funds" that points there. BO34: the columns of a run that are about funds. Accepted, landed 2026-12-27 |
| 2027-01-02 | [back-office-fund-tax.md](back-office-fund-tax.md) | Routes: the page of a fund. BO8: the sentence about the reports of a managed fund. BO34: three columns more, two lines and a sentence. "Managed funds": the section State and the Instruments that the income waits for. Accepted, landed 2027-01-02 |
