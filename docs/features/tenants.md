---
title: Tenants
status: accepted
language: en
owner: ""
created: 2026-09-13
last_updated: 2026-12-24
related:
  - account-monitoring.md
  - ../function-plan.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../architecture.md
  - ../adr/0005-shared-database-tenantid-isolation.md
  - ../adr/0007-baseentity-primary-key-int.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - currencies.md
  - identity-auth.md
  - tenant-custody-modes.md
  - client-money-accounts.md
  - in-kind-transfers.md
  - period-close.md
  - due-diligence-file-and-register.md
  - compliance-role.md
  - risk-profiles.md
  - advice-records.md
  - advice-assignments.md
  - advice-disclosure.md
---

# Tenants

Platform Tenant HTTP for SystemAdmin: list / get / create / rename+reporting-currency / disable / enable. The table, `PublicId`, `Code`, active flag, audit, `RowVersion`, and `ReportingCurrency` already exist (identity-auth `0005`, currencies `0009`). This slice does not add a script.

**Naming amendment 2026-09-21, landed** in GitHub master `bbd0f26`. Column and JSON field are `IsActive` / `isActive` (shipped as `IsEnabled` / `isEnabled` on `0005`). Forward script `0011_rename_is_enabled_to_is_active.sql`. HTTP verbs stay `POST …/disable` and `POST …/enable`. Domain methods stay `Disable` / `Enable`. Landed list query `isEnabled` still filters the bit (do not add a second tenants filter). Do not leave an `IsEnabled` column. Examples below that still say `isEnabled` mean `isActive`.

Creating a Tenant does **not** create a TenantAdmin or any Identity user. People dual-write is the next slice.

---

## 1. Summary

SystemAdmin onboards a firm with `name`, `code`, and an enabled `reportingCurrency`. Code is the hosted-login key and does not change. Disable leaves person `Status` alone and raises `TenantDisabled`: hosted login for that Code fails at once, and every subject in that tenant is revoked when the `worker` delivers the event (R11). Re-enable restores login for people who are still `Active`. Manage verbs stay SystemAdmin. TenantAdmin / Adviser may **read** their own firm by code (`tenants.read`). There is no portal manage page.

This file states the rules as they are today. §12 lists what changed here, by date.

---

## 2. Scope

**In**

- Domain: `Rename`, `Enable`, `TenantCreated`, `TenantEnabled` (Create / `SetReportingCurrency` / `Disable` / `TenantDisabled` already exist)
- Application: `CreateTenant`, `UpdateTenant`, `DisableTenant`, `EnableTenant`, `GetTenants`, `GetTenantById`, `GetTenantByCode`
- `webapi` manage routes under `/tenants` with policy `tenants.manage`
- `GET /tenants/by-code/{code}` with policy `tenants.read` (registered in identity-auth / ADR 0013 amendment 2026-09-14)
- Reporting-currency checks through `ICurrencyCatalog` (no JOIN, no `GET /currencies` from the handler)
- Unique CI `Name` / `Code` at the application layer (indexes already exist)
- List pagination envelope used later by people lists
- Tests: policy 403, missing 404, uniqueness, catalog rules, disable does not rewrite `Users.Status`, two-tenant fixture for later isolation slices

**Out**

- A new SQL script
- Creating a TenantAdmin / any user on Tenant create
- Physical delete
- Changing `Code` after create
- SystemAdmin “enter this tenant” / header switching / subdomain routing
- Quotas, billing, branding, per-tenant currency allow-lists
- `/users/tenant-admins` and later people routes
- An Adviser Portal tenants **manage** page (SystemAdmin uses Scalar / a later Back Office client)
- Opening `tenants.manage` to TenantAdmin or Adviser
- Bulk-updating person `Status` when the tenant flag changes

---

## 3. Stories

1. As a SystemAdmin I create a tenant (`name`, `code`, `reportingCurrency`) so a firm can exist before anyone in it has a login.
2. As a SystemAdmin I list and open tenants (filter, search, page) so I can find a firm in Scalar.
3. As a SystemAdmin I rename a tenant or change its reporting currency without touching Code.
4. As a SystemAdmin I disable a tenant so that Code cannot complete hosted login and existing refresh fails once the event is delivered, without rewriting people rows.
5. As a SystemAdmin I re-enable a tenant so Active people in that firm can sign in again.
6. As a TenantAdmin or Adviser I may read **my** firm with `GET /tenants/by-code/{code}` so the Adviser Portal shell can show the Name. Another firm’s code is 404.
7. As a Customer I receive 403 on `tenants.read` and on every `tenants.manage` verb.
8. As a TenantAdmin, Adviser, or Customer I receive 403 on list / get-by-id / create / update / disable / enable.

---

## 4. Rules

| ID | Rule |
| --- | --- |
| R1 | Manage verbs (list / get-by-id / create / update / disable / enable) require `tenants.manage`. Missing / dead Bearer → 401, never 302. Other authenticated roles → 403. Unknown `PublicId` → 404. |
| R1a | `GET /tenants/by-code/{code}` requires `tenants.read`. Customer → 403. TenantAdmin / Adviser: `{code}` must match the caller’s tenant (CI); any other value or unknown code → **404**. SystemAdmin may read any code; unknown → 404. Anonymous → 401. Path is `/tenants/by-code/{code}` so it does not collide with `GET /tenants/{id}`. |
| R2 | Path `{id}` and JSON `id` are `PublicId`. Internal `int` never appears. Create returns `201 { "id": "<publicId>" }` only. |
| R3 | `Name` required, 1–200, globally unique CI. Trim. Preserve caller casing. |
| R4 | `Code` required, length 2–50, character class `[a-z0-9-]`, globally unique CI. Writes normalise to **lower case**. Compare CI. Immutable after create (no field on PUT). |
| R5 | Create does not create Identity or Domain users. |
| R6 | Create `reportingCurrency` must exist in `ICurrencyCatalog` and be **enabled**. Unknown or disabled → 400. Store the upper-case catalog code. |
| R7 | PUT may change `name` and/or `reportingCurrency`. If `reportingCurrency` is omitted or equals the current value, do **not** call `SetReportingCurrency` (a later-disabled historical code may stay). A **new** code must be enabled. |
| R8 | `IsActive` is not on PUT. Disable / enable are `POST …/disable` and `POST …/enable`. |
| R9 | Disable / enable are idempotent: already in the target state → 204, no second domain event. |
| R10 | Disable does **not** UPDATE `Users.Status`. Login already requires an enabled tenant **and** `Status = Active`. |
| R11 | `Disable()` raises `TenantDisabled`. Disable commits `IsActive = false` and the `TenantDisabled` outbox row together; `RevokeTokensOnTenantDisabled` (identity-auth) revokes every Domain user in that tenant (`sub` = user PublicId) when the `worker` delivers the event, not inside the disable request ([outbox.md](outbox.md)). Hosted login for that Code fails at once. An existing refresh token keeps working until the event is delivered. If the tenant is re-enabled before the event is delivered, the handler still revokes every subject when it runs. |
| R12 | `Enable()` raises `TenantEnabled`. No session action in Phase 1. Login works again only for people who are still Active. |
| R13 | PUT / disable / enable require `rowVersion`. Conflict → 409. List / get return `rowVersion` as an opaque string (same encoding as `/users/me`). |
| R14 | No physical delete. FK `Users.TenantId` is RESTRICT. |
| R15 | List query: `page` (1-based, default 1), `pageSize` (default 20, max 100), optional `isEnabled`, optional `search`. `search` matches Name or Code contains (CI) or `PublicId` exact. Sort: `name` ascending, then `code`. Disabled rows stay on the same list (filter if the caller asks). |
| R16 | Tenants is a **platform** resource. It has no `TenantId` column. Dual-check isolation of *tenant-owned rows* starts as a reusable two-tenant fixture here and is asserted on later slices. This slice’s own gate is policy 403, not a 404-for-other-tenant pattern. |
| R17 | Functional tests create their own tenants and never rely on seeded ones. Development may seed only the named fixture tenants `demo`, `demo2` (`TestSeed`) and `smoke` ([smoke-test.md](../smoke-test.md) §3, when both smoke passwords are configured). Outside Development nothing creates a tenant on start. The demo tenant `demo` may be created in any environment, production included, by the demo seed only ([demo-tenant-seed.md](demo-tenant-seed.md)), which the operator commands `webapi --seed-demo` and `webapi --seed-rich` run: it writes the tenant row, its demo catalog and its report grants (demo-tenant-seed R8), seeds no people and no ledger data, and never changes an existing tenant. People, firm settings and ledger data are written to tenant `demo` outside Development only by the rich seed, the operator commands `simulator --seed-rich` and `webapi --seed-rich` ([rich-seed-outside-development.md](rich-seed-outside-development.md)); it writes to no other tenant. `demo2` is Development only; in production the smoke tenant is created by hand. SystemAdmin seed stays identity-auth. |

Settings and sub-resources added by later specs. Disable and enable touch none of them:

| ID | Rule |
| --- | --- |
| R18 | **Allowed custody modes.** `POST /tenants` requires `allowedCustodyModes` (array of enum names, exact case, non-empty, no repeats; else 400 `errors.AllowedCustodyModes`). `PUT /tenants/{id}` may carry it; omitted or `null` leaves the setting unchanged. The item on list, get-by-id and by-code carries it, in the order `External`, `Custodial`. Only `POST /accounts` reads the setting, and narrowing it changes no existing account. `Tenant.Create` keeps its signature and allows both; `SetAllowedCustodyModes` (refuses an empty set) and `Allows(CustodyMode)`; no event. Script `0033_tenants_allowed_custody_modes.sql`. It is the one per-tenant setting [ADR 0020](../adr/0020-account-custody-mode.md) item 1 allows; §2 Out "per-tenant currency allow-lists" still holds. Field rules: [tenant-custody-modes.md](tenant-custody-modes.md). |
| R19 | **Client money accounts.** Sub-resource `/tenants/{tenantId}/client-money-accounts` (list, get, create, disable, enable), `tenants.manage` only. A client money account is the firm's trust bank account for one currency; at most one active per currency; no edit. Create on a disabled tenant → 400 `disabled` / `target=tenant`. The tenant item carries `clientMoneyCurrencies`: the codes with an active client money account, sorted A–Z, `[]` when none; no bank details. It is read from the client money accounts, not a setting, and it limits only the currency of a new Custodial account. Field rules: [client-money-accounts.md](client-money-accounts.md). |
| R20 | **Broker connection.** `POST /tenants` and `PUT /tenants/{id}` take an optional `brokerConnection`, a name configured on `webapi`; unknown → 400 `errors.BrokerConnection` (`Unknown broker connection.`). Omitted or `null` on PUT leaves it unchanged; it cannot be cleared. The item carries `brokerConnection`, or `null`. A Tenant with no broker connection, or with one that is not configured on `webapi`, can place no order; changing it routes only new orders. `Tenant.BrokerConnection` and `SetBrokerConnection(name)`; `Create` sets none. Script `0051_orders.sql` adds the column and set `simulator` on every existing row. Field rules: [orders.md](orders.md) R3, R7. |
| R21 | **Safekeeping accounts.** Sub-resource `/tenants/{tenantId}/safekeeping-accounts` (`tenants.manage`, SystemAdmin only): one active per currency, never edited, each naming a custodian connection. `GET /custodian-connections` lists the configured connections. Field rules: [in-kind-transfers.md](in-kind-transfers.md) R2–R7. |
| R22 | **Ledger check.** `GET /tenants/{tenantId}/ledger-check` (`ledger-check.read`: a SystemAdmin, and a TenantAdmin of that Tenant, [tenant-admin-ledger-reads](tenant-admin-ledger-reads.md)): a read of the Tenant's holdings and Accounts whose walk disagrees with the stored figures. A TenantAdmin with the id of another Tenant → 404. It stores nothing and repairs nothing. Field rules: [ledger-check.md](ledger-check.md) R1, R24–R27. |
| R23 | **Close date.** The item carries `closedThrough`, the close date of the Tenant as `yyyy-MM-dd`, or `null` for none ([period-close](period-close.md) R4, R29). It is read on `GET /tenants/by-code/{code}`, `GET /tenants/{id}` and `GET /tenants` with their access as it is (R1, R1a). `POST /tenants` and `PUT /tenants/{id}` do not take it; only `POST /period-close/changes` changes it (period-close R8), so changing it gives the Tenant a new `rowVersion`. `Tenant.ClosedThrough`; `Create` sets none. Script `0067_period_close.sql` adds the column, `NULL` on every existing row. |
| R24 | **Firm details** (landed 2026-12-08). The item carries `firmDetails`: `{ name, address, contact, note }`, each a string or `null`, the lines a document for a Customer prints about the firm. It is read on `GET /tenants/by-code/{code}`, `GET /tenants/{id}` and `GET /tenants` with their access as it is (R1, R1a). `POST /tenants` and `PUT /tenants/{id}` take an optional `firmDetails`; omitted or `null` on PUT leaves the four texts unchanged, and when it is sent it replaces all four, a member that is omitted, `null` or blank clearing its text. `name` at most 200 characters, `address` at most 400 in at most 4 lines, `contact` and `note` one line of at most 200; else 400 `errors.FirmDetails`. No domain event. `Tenant.FirmDetails` and `SetFirmDetails`; four nullable columns on `Tenants`, added by a script of that spec. Field rules: [customer-statement.md](customer-statement.md) R29–R32. |
| R25 | **Risk ratings** (accepted 2026-12-14, landed 2026-12-14). The item carries `riskRatings`: 1 to 10 entries in an order, each `{ name, band }`, the ratings a person of the firm gives a Customer when a due diligence record is approved; `name` is 1 to 50 characters and used once, `band` is `Low`, `Medium` or `High`. It is read on `GET /tenants/by-code/{code}`, `GET /tenants/{id}` and `GET /tenants` with their access as it is (R1, R1a). `POST /tenants` and `PUT /tenants/{id}` take an optional `riskRatings`: omitted or `null` gives the starting list `Low`, `Medium`, `High` on create and leaves the list unchanged on update; when it is sent it replaces the list. A wrong shape → 400 `errors.RiskRatings`. Only the approval of a due diligence record reads the list, and changing it changes no decision. `Tenant.RiskRatings` and `SetRiskRatings`; `Tenant.Create` gives the starting list, and the script of that spec gives it to every Tenant that exists. Field rules: [due-diligence-decision.md](due-diligence-decision.md) R23 to R25. The decision card of the Adviser Portal offers them in their order, from the tenant item the shell loads ([adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) DD6; accepted 2026-12-14, landed 2026-12-14). Each entry also carries `requiresEnhanced`, `true` or `false`: whether an approval with that rating must be at the enhanced level. Left out on a write, it is `true` for the band `High` and `false` for the others; the starting list has it on `High` only ([due-diligence-enhanced.md](due-diligence-enhanced.md) R28, R33; accepted 2026-12-14, landed 2026-12-14). Each entry also has `reviewMonths`, `null` or 1 to 120: after how many months a due diligence record with the rating is due for review again; left out on a write, it is `null` for the band `Low`, 24 for `Medium` and 12 for `High` ([due-diligence-review.md](due-diligence-review.md) R31; accepted 2026-12-15, landed 2026-12-15). |
| R26 | **Screening settings** (accepted 2026-12-14, landed 2026-12-15). The item carries `screening`: `{ connection, approvalWaits, repeatDays, country, countryName }`. `connection` is the name of a screening connection configured on `webapi`, or `null` when the firm uses no screening provider; `approvalWaits` says whether the approval of a due diligence record waits for a screening answer; `repeatDays` is `null` or 1 to 366, how often an approved record is screened again. `country` and `countryName` are read only: where the provider of the connection holds what it is sent, `null` with no connection. It is read on `GET /tenants/by-code/{code}`, `GET /tenants/{id}` and `GET /tenants` with their access as it is (R1, R1a). `POST /tenants` and `PUT /tenants/{id}` take an optional `screening` with the first three members: omitted or `null` gives no connection, `true` and 30 on create and leaves the settings unchanged on update; when it is sent it replaces all three, and all three must be in it. An unknown connection or a wrong shape → 400 `errors.Screening`. `Tenant.Screening` and `SetScreening`; `Tenant.Create` gives the starting values, and the script of that spec gives every Tenant that exists `simulator`, `true` and 30. Field rules: [due-diligence-screening.md](due-diligence-screening.md) R6, R46. |
| R27 | **Review settings** (accepted 2026-12-15, landed 2026-12-15). The item carries `review`: `{ changes, enhancedReviewMonths }`. `changes` lists none, one or both of `TaxResidencyChanged` and `BankAccountName`: the changes of a Customer's circumstances that raise a review reason on an approved due diligence record. `enhancedReviewMonths` is `null` or 1 to 120: after how many months a record approved at the enhanced level is due for review again. It is read on `GET /tenants/by-code/{code}`, `GET /tenants/{id}` and `GET /tenants` with their access as it is (R1, R1a). `POST /tenants` and `PUT /tenants/{id}` take an optional `review`: omitted or `null` gives both changes and 12 on create and leaves the settings unchanged on update; when it is sent it replaces both, and both must be in it. A wrong shape → 400 `errors.Review`. `Tenant.Review` and `SetReview(settings)`; `Create` gives the starting values, and the script of that spec gives every Tenant that exists both changes and 12. Field rules: [due-diligence-review.md](due-diligence-review.md) R30, R42. |
| R28 | **Identity check setting** (accepted 2026-12-16, landed 2026-12-16). The item carries `identityChecks`: `{ connection, country, countryName }`. `connection` is the name of an identity check connection configured on `webapi`, or `null` when the firm uses no identity check provider on the platform. `country` and `countryName` are read only: where the provider of the connection holds what it is sent, `null` with no connection. It is read on `GET /tenants/by-code/{code}`, `GET /tenants/{id}` and `GET /tenants` with their access as it is (R1, R1a). `POST /tenants` and `PUT /tenants/{id}` take an optional `identityChecks` with `connection`: omitted or `null` gives no connection on create and leaves the setting unchanged on update; when it is sent it replaces the setting, and `connection` must be in it, as a name or as `null`. An unknown connection or a wrong shape → 400 `errors.IdentityChecks`. `Tenant.IdentityCheckConnection` and `SetIdentityCheckConnection`; `Tenant.Create` gives none, and the script of that spec gives every Tenant that exists `simulator`. Field rules: [due-diligence-identity-checks.md](due-diligence-identity-checks.md) R6, R35. |
| R29 | **Monitoring settings** (accepted 2026-12-16, landed 2026-12-16). The item carries `monitoring`: `{ rules, expectedDepositsPercent, inAndOutDays, inAndOutPercent, newPayeeDays }`: the monitoring rules the check works out, and their numbers for each band of risk rating. It is read on `GET /tenants/by-code/{code}`, `GET /tenants/{id}` and `GET /tenants` with their access as it is (R1, R1a), and only by a caller who holds `tenants.manage` or `monitoring-alerts.manage`: for any other caller, an Adviser among them, the field is left out. `POST /tenants` and `PUT /tenants/{id}` take an optional `monitoring`: omitted or `null` gives the starting value on create and leaves the settings unchanged on update; when it is sent it replaces the settings, and all five members must be in it. A wrong shape → 400 `errors.Monitoring`. `Tenant.Monitoring` and `SetMonitoring`; `Tenant.Create` gives the starting value, and the script of that spec gives it to every Tenant that exists. A write of the settings changes no alert and starts no check. Field rules: [account-monitoring.md](account-monitoring.md) R30 to R33. |
| R30 | **Record keeping settings** (accepted 2026-12-16, landed 2026-12-17). The item carries `recordKeeping`: `{ retentionYears, reviewOverdueDays }`: the years after the end of a business relationship for which the firm keeps its records (5 to 50), and the days after which a due diligence record that is due for review is overdue (1 to 365). It is read on `GET /tenants/by-code/{code}`, `GET /tenants/{id}` and `GET /tenants` with their access as it is (R1, R1a), by every caller who reads the item. `POST /tenants` and `PUT /tenants/{id}` take an optional `recordKeeping`: omitted or `null` gives the starting value on create, 5 and 30, and leaves the settings unchanged on update; when it is sent it replaces the settings, and both members must be in it. A wrong shape → 400 `errors.RecordKeeping`. `Tenant.RecordKeeping` and `SetRecordKeeping`; `Tenant.Create` gives the starting value, and the script of that spec gives it to every Tenant that exists. A write of the settings writes nothing else: the keep-until day and "overdue" are worked out at each read. Field rules: [due-diligence-file-and-register.md](due-diligence-file-and-register.md) R11 to R13. |
| R31 | **Reserved compliance** (accepted 2026-12-17, landed 2026-12-17). The item carries `compliance`: `{ reserved }`, `true` or `false`: whether only a ComplianceOfficer of the Tenant holds the eight compliance permissions. While it is `false` a TenantAdmin holds them too; while it is `true` a TenantAdmin of the Tenant holds none of them and every other permission as before. It is read on `GET /tenants/by-code/{code}`, `GET /tenants/{id}` and `GET /tenants` with their access as it is (R1, R1a), by every caller who reads the item. `POST /tenants` and `PUT /tenants/{id}` take an optional `compliance`: omitted or `null` gives `false` on create and leaves the setting unchanged on update; when it is sent it must hold `reserved` as a boolean and nothing else, else 400 `errors.Compliance`. `"reserved": true` is taken only for a Tenant with an `Active` ComplianceOfficer, else 400 `errors.Compliance`, so a Tenant is created with `false`. `Tenant.ComplianceReserved`, `ReserveCompliance(hasActiveOfficer)` and `ReleaseCompliance()`; `Tenant.Create` gives `false`, and the script of that spec gives it to every Tenant that exists. A write of the setting holds from the next request of every person, changes no row and raises no event. Field rules: [compliance-role.md](compliance-role.md) R14 to R18. |
| R32 | **Risk questionnaire** (accepted and landed 2026-12-22). Sub-resource `/tenants/{tenantId}/risk-questionnaire`: the firm's own questions about investment risk and its list of risk profiles, for its advice. `GET` returns the current version and `GET …/versions/{number}` one version; `PUT` takes the whole document with `replaces`, the number of the current version, and makes a new version that is the current one at once (a stale number → 409 `stale_row_version`); `POST …/preview` works out what a set of answers gives and stores nothing. The write takes `tenants.manage`. The reads take `tenants.manage` or `advice.read`, and the preview `tenants.manage` or `advice.manage` ([advice-records.md](advice-records.md) R2; accepted and landed 2026-12-23): a SystemAdmin names any Tenant, and every other caller reads the Tenant of their token, the id of another Tenant → 404, as on the ledger check (R22). A Tenant for which no version was written has the starting questionnaire as version 1, whoever created the Tenant; no script and no command gives a Tenant rows for it. A version never changes, and a write changes no assessment of a Customer. The item of a Tenant gains no field, and `POST /tenants` and `PUT /tenants/{id}` take none. Field rules: [risk-profiles.md](risk-profiles.md) R1, R5 to R19. A SystemAdmin reads and writes it on the page Advice of the Tenant in the Back Office ([back-office-advice.md](../backoffice/back-office-advice.md); accepted and landed 2026-12-23). |
| R33 | **Advice settings** (accepted and landed 2026-12-23). The item carries `advice`: `{ assignmentNeedsAdvice, adviceMonths }`: whether a portfolio is assigned only on advice, and how many months old that advice may be (1 to 120). It is read on `GET /tenants/by-code/{code}`, `GET /tenants/{id}` and `GET /tenants` with their access as it is (R1, R1a), by every caller who reads the item. `POST /tenants` and `PUT /tenants/{id}` take an optional `advice`: omitted or `null` gives the starting value on create, `false` and 12, and leaves the settings unchanged on update; when it is sent it replaces the settings, and both members must be in it. A wrong shape → 400 `errors.Advice`. Only the assign of a portfolio reads it, and changing it changes no assignment. `Tenant.Advice` and `SetAdvice`; `Tenant.Create` gives the starting value, and the script of that spec adds two columns with `0` and `12` on every existing row. No domain event. Field rules: [advice-assignments.md](advice-assignments.md) R12 to R15. Its form is the group Assignments of the page Advice of the Tenant in the Back Office ([back-office-advice.md](../backoffice/back-office-advice.md); accepted and landed 2026-12-23). |
| R34 | **Disclosure statement** (accepted and landed 2026-12-23). Sub-resource `/tenants/{tenantId}/disclosure-statement`: the firm's own texts about itself and its advice, in seven sections, for its disclosure. `GET` returns the current version and `GET …/versions/{number}` one version; `PUT` takes the whole document with `replaces`, the number of the current version, and makes a new version that is the current one at once (a stale number → 409 `stale_row_version`). The write takes `tenants.manage`. The reads take `tenants.manage` or `advice.read`: a SystemAdmin names any Tenant, and every other caller reads the Tenant of their token, the id of another Tenant → 404, as on the risk questionnaire (R32). A Tenant for which no version was written has version 0, with no text in any section; there is no starting text, and no script and no command gives a Tenant rows for it. A version never changes, and a write changes no disclosure line of a Customer. The item of a Tenant gains no field for it. Field rules: [advice-disclosure.md](advice-disclosure.md) R1, R5 to R12, R35. The Back Office writes it on a form of its own, and the page Advice of the Tenant shows it ([back-office-disclosure.md](../backoffice/back-office-disclosure.md); accepted and landed 2026-12-24). |
| R35 | **Disclosure setting** (accepted and landed 2026-12-23). The item carries `disclosure`: `{ adviceNeedsDisclosure }`, `true` or `false`: whether an advice record is given only after the disclosure of the first stage. It is read on `GET /tenants/by-code/{code}`, `GET /tenants/{id}` and `GET /tenants` with their access as it is (R1, R1a), by every caller who reads the item. `POST /tenants` and `PUT /tenants/{id}` take an optional `disclosure`: omitted or `null` gives `false` on create and leaves the setting unchanged on update; when it is sent it must hold `adviceNeedsDisclosure` as a boolean and nothing else, else 400 `errors.Disclosure`. It is an object of its own beside `advice` (R33), which keeps its two members. Only the give of an advice record reads it, and changing it changes no advice record. `Tenant.Disclosure` and `SetDisclosure`; `Tenant.Create` gives `false`, and the script of that spec adds one column with `0` on every existing row. No domain event. Field rules: [advice-disclosure.md](advice-disclosure.md) R30 to R33. The Back Office writes it in the group Disclosure of the page Advice of the Tenant ([back-office-disclosure.md](../backoffice/back-office-disclosure.md); accepted and landed 2026-12-24). |
| R36 | **Projection assumptions** (accepted and landed 2026-12-23). Sub-resource `/tenants/{tenantId}/projection-assumptions`: `GET` the current version, `GET …/versions/{number}` one version, `PUT` a new version with `replaces`. A SystemAdmin writes with `tenants.manage`; a TenantAdmin, an Adviser and a ComplianceOfficer of the Tenant read with `advice.read`. They hold a return for each risk profile of the firm, inflation, the growth of what a Customer adds and a return while a sum is spent, which a goal projection assumes. A Tenant that has written none has the starting assumptions as version 1, with no row stored before something needs it. A version never changes. The item of a Tenant gains no field for it. Field rules: [goal-projections.md](goal-projections.md) R1, R4 to R10. |
| R37 | **Advice review settings** (accepted and landed 2026-12-24). The item carries `adviceReview`: `{ reviewMonths, riskProfileMonths, kinds }`. `reviewMonths` is `null` or 1 to 120: after how many months an advice record is due for review. `riskProfileMonths` is `null` or 1 to 120: how old a risk profile may be. `kinds` lists none to all five of `FactFindChanged`, `RiskProfileChanged`, `SuitedProfilesChanged`, `PortfolioWeightsChanged` and `AssignedWithoutAdvice`: the advice review reasons that the firm names. It is read on `GET /tenants/by-code/{code}`, `GET /tenants/{id}` and `GET /tenants` with their access as it is (R1, R1a), by every caller who reads the item. `POST /tenants` and `PUT /tenants/{id}` take an optional `adviceReview`: omitted or `null` gives the starting values on create, 12, 36 and the first three names, and leaves the settings unchanged on update; when it is sent it replaces all three, and all three must be in it. A wrong shape → 400 `errors.AdviceReview`. It is an object of its own beside `advice` (R33) and `disclosure` (R35), which keep their members. Only the advice review check and the reads of a review read it; changing it stops nothing, closes no reason and starts no check. `Tenant.AdviceReview` and `SetAdviceReview`; `Tenant.Create` gives the starting values, and the script of that spec adds seven columns with the starting values on every existing row. No domain event. Field rules: [advice-review.md](advice-review.md) R34 to R36, R42. |

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `Tenant` | Aggregate | Already mapped. This slice adds `Rename` and `Enable`. |
| `TenantCreated` | Event | Raised once from `Create`. |
| `TenantDisabled` | Event | Already raised from `Disable`. Consumed by identity-auth revocation. |
| `TenantEnabled` | Event | Raised from `Enable` when the flag actually flips. |

Current factory (currencies slice): `Tenant.Create(name, code, Currency reportingCurrency, Guid? publicId = null)` — starts `IsActive = true`, stores `reportingCurrency.Code`. Keep that signature. Application normalises name/code **before** `Create`.

Add:

```text
Rename(string name)                 // non-empty; uniqueness is Application
Enable()                            // no-op if already enabled; else flag + TenantEnabled
```

`SetReportingCurrency` / `Disable` stay as implemented: disabled catalog code rejected; second `Disable` is a no-op.

Invariants (domain-model §4.1 — do not reopen):

- Code globally unique CI; `[a-z0-9-]{2,50}`; login key.
- Name globally unique CI.
- New reporting currency ∈ enabled catalog row.
- Disabled Code cannot complete login; existing refresh fails once `TenantDisabled` is delivered (R11).
- Re-enable does not revive `Disabled` people by itself.
- `RowVersion` conflict → 409.

Keep [domain-model.md](../domain-model.md) in the same change if method names need a line.

---

## 6. Database

No new script. Final contract is [database-design.md](../database-design.md) §6.5.

| Table | Change | Indexes / FK |
| --- | --- | --- |
| `Tenants` | none | Already: PK `Id`; unique CI `PublicId` / `Name` / `Code`; `IX_Tenants_IsActive` (renamed from `IX_Tenants_IsEnabled` in `0011`); `ReportingCurrency` FK → `Currencies.Code` RESTRICT; `CK_Tenants_Code` length 2–50 |

Character class for `Code` is **not** a CHECK today (length only). Keep it in the Application validator. Do not add `0010_…` just to tighten the CHECK.

Uniqueness races: unique indexes + map SqlException 2601/2627 → 400.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `CreateTenant` | PublicId | R3–R6; load enabled `Currency` from `ICurrencyCatalog`; `Tenant.Create`; raise `TenantCreated` |
| Command | `UpdateTenant` | none | Load by PublicId or 404; `rowVersion`; R3 / R7 |
| Command | `DisableTenant` | none | Load by PublicId or 404; `rowVersion`; `Disable()` |
| Command | `EnableTenant` | none | Load by PublicId or 404; `rowVersion`; `Enable()` |
| Query | `GetTenants` | paged envelope | R15; no tenant-scope filter |
| Query | `GetTenantById` | item | PublicId or 404 |
| Query | `GetTenantByCode` | item | R1a; `{code}` CI; same item shape as get-by-id |

Manage handlers run under `tenants.manage`. `GetTenantByCode` runs under `tenants.read`. Do not inject a tenant filter for SystemAdmin manage verbs.

---

## 8. API

Root path. `{id}` = PublicId.

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/tenants` | `tenants.manage` | 200 envelope | 400 query / 401 / 403 |
| GET | `/tenants/by-code/{code}` | `tenants.read` | 200 item | 401 / 403 / 404 |
| GET | `/tenants/{id}` | `tenants.manage` | 200 item | 401 / 403 / 404 |
| POST | `/tenants` | `tenants.manage` | 201 `{ id }` | 400 / 401 / 403 |
| PUT | `/tenants/{id}` | `tenants.manage` | 204 | 400 / 401 / 403 / 404 / 409 |
| POST | `/tenants/{id}/disable` | `tenants.manage` | 204 | 400 / 401 / 403 / 404 / 409 |
| POST | `/tenants/{id}/enable` | `tenants.manage` | 204 | 400 / 401 / 403 / 404 / 409 |

The risk questionnaire of a Tenant is a sub-resource of another spec: `GET` / `PUT /tenants/{tenantId}/risk-questionnaire`, `GET …/versions/{number}` and `POST …/preview` (R32; [risk-profiles.md](risk-profiles.md) §8; accepted and landed 2026-12-22). They change no field of the item.

The item also carries `advice`, the advice settings of the Tenant (R33; [advice-assignments.md](advice-assignments.md) R12; accepted and landed 2026-12-23). It also carries `adviceReview`, the advice review settings of the Tenant (R37; [advice-review.md](advice-review.md) R34; accepted and landed 2026-12-24).

The disclosure statement of a Tenant is a sub-resource of another spec: `GET` / `PUT /tenants/{tenantId}/disclosure-statement` and `GET …/versions/{number}` (R34; [advice-disclosure.md](advice-disclosure.md) §8; accepted and landed 2026-12-23). They change no field of the item. The item also carries `disclosure`, the disclosure setting of the Tenant (R35; [advice-disclosure.md](advice-disclosure.md) R30; accepted and landed 2026-12-23). So are the projection assumptions: `GET` / `PUT /tenants/{tenantId}/projection-assumptions` and `GET …/versions/{number}` (R36; [goal-projections.md](goal-projections.md) §8; accepted and landed 2026-12-23).

### 8.1 Item

```json
{
  "id": "<publicId>",
  "name": "North Advisory",
  "code": "north-advisory",
  "reportingCurrency": "NZD",
  "isActive": true,
  "allowedCustodyModes": ["External", "Custodial"],
  "clientMoneyCurrencies": ["NZD", "USD"],
  "brokerConnection": "simulator",
  "closedThrough": null,
  "firmDetails": { "name": null, "address": "1 Queen Street\nAuckland 1010", "contact": "statements@north.example", "note": null },
  "riskRatings": [{ "name": "Low", "band": "Low" }, { "name": "Medium", "band": "Medium" }, { "name": "High", "band": "High" }],
  "screening": { "connection": "simulator", "approvalWaits": true, "repeatDays": 30, "country": "NZ", "countryName": "New Zealand" },
  "review": { "changes": ["TaxResidencyChanged", "BankAccountName"], "enhancedReviewMonths": 12 },
  "identityChecks": { "connection": "simulator", "country": "NZ", "countryName": "New Zealand" },
  "monitoring": { "rules": ["PayerName", "ExpectedDeposits", "InAndOut", "NewPayee", "OwnerChange"], "expectedDepositsPercent": { "low": 200, "medium": 150, "high": 100 }, "inAndOutDays": { "low": 7, "medium": 14, "high": 30 }, "inAndOutPercent": 50, "newPayeeDays": { "low": 7, "medium": 14, "high": 30 } },
  "recordKeeping": { "retentionYears": 5, "reviewOverdueDays": 30 },
  "compliance": { "reserved": false },
  "rowVersion": "<opaque>",
  "created": "2026-09-13T00:00:00+00:00"
}
```

- `reportingCurrency` is the three-letter code only. Names come from `GET /currencies`.
- `created` is `datetimeoffset`. Do not return `createdBy` / `lastModified*`.
- `closedThrough` is a date `yyyy-MM-dd` or `null` (R23). It is read only on these routes.
- `firmDetails` has four members, each a string or `null` (R24, landed 2026-12-08). With no `name`, a document prints the Tenant's `name`.
- `riskRatings` has 1 to 10 entries (R25; accepted 2026-12-14, landed 2026-12-14). Each entry also takes an optional `requiresEnhanced` ([due-diligence-enhanced.md](due-diligence-enhanced.md) R33; accepted 2026-12-14, landed 2026-12-14).
- `screening` has the three settings and, read only, the country of the connection (R26; [due-diligence-screening.md](due-diligence-screening.md) R6, R46; accepted 2026-12-14, landed 2026-12-15). A write sends `connection`, `approvalWaits` and `repeatDays`.
- `review` has the two review settings (R27; [due-diligence-review.md](due-diligence-review.md) R30; accepted 2026-12-15, landed 2026-12-15). Each entry of `riskRatings` also takes an optional `reviewMonths` (R25; that spec's R31).
- `identityChecks` has the connection and, read only, its country (R28; [due-diligence-identity-checks.md](due-diligence-identity-checks.md) R6, R35; accepted 2026-12-16, landed 2026-12-16). A write sends `connection`.
- `monitoring` has the rules that run and their numbers (R29; [account-monitoring.md](account-monitoring.md) R30 to R33; accepted 2026-12-16, landed 2026-12-16). It is left out for a caller who holds neither `tenants.manage` nor `monitoring-alerts.manage`.
- `recordKeeping` has the years a firm keeps its records after a business relationship ends and the days after which a review is overdue (R30; [due-diligence-file-and-register.md](due-diligence-file-and-register.md) R11 to R13; accepted 2026-12-16, landed 2026-12-17). Every caller who reads the item reads it.
- `compliance` says whether the Tenant reserves the compliance permissions to its compliance officers (R31; [compliance-role.md](compliance-role.md) R14 to R17; accepted 2026-12-17, landed 2026-12-17). Every caller who reads the item reads it.

### 8.2 List

`GET /tenants?page=1&pageSize=20&isEnabled=true&search=north`

| Query | Default | Notes |
| --- | --- | --- |
| `page` | 1 | 1-based. `< 1` → 400 |
| `pageSize` | 20 | Max 100. `< 1` or `> 100` → 400 |
| `isEnabled` | omitted = all | Bool only. Other strings → 400 |
| `search` | omitted | Trim; empty = omitted |

```json
{
  "items": [],
  "page": 1,
  "pageSize": 20,
  "totalCount": 0
}
```

People slices reuse this envelope. Do not invent a second list shape.

### 8.3 Bodies

POST `/tenants`:

```json
{
  "name": "North Advisory",
  "code": "North-Advisory",
  "reportingCurrency": "nzd",
  "allowedCustodyModes": ["External", "Custodial"]
}
```

Stored: `code = "north-advisory"`, `reportingCurrency = "NZD"`.

PUT `/tenants/{id}`:

```json
{
  "name": "North Advisory Ltd",
  "reportingCurrency": "AUD",
  "rowVersion": "<opaque>"
}
```

`reportingCurrency` may be omitted. `code` in the body is ignored if sent (do not treat it as a rename of Code — 400 if present is also acceptable; pick **400 if `code` is present** so callers do not think it worked).

POST disable / enable:

```json
{
  "rowVersion": "<opaque>"
}
```

Missing `rowVersion` on PUT / disable / enable → 400.

Keep [api-design.md](../api-design.md) §7.3 pointing at this file for field rules.

---

## 9. UI

None — API / Scalar only.

Do not add a tenants **manage** page to the Adviser Portal. SystemAdmin uses Scalar. The portal shell may call `GET /tenants/by-code/{code}` only.

The Back Office writes R25 to R30, the due diligence settings of a Tenant, one member at a time on the page of [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18).

---

## 10. Tests

The tests are the executable form of §4. Where they live:

| Project | Where |
| --- | --- |
| Domain.UnitTests | `Entities/TenantTests.cs` |
| Application.FunctionalTests | Folder `Tenants/` |
| Infrastructure.IntegrationTests | Folder `Tenants/`; `AppliedSchema/TenantsAllowedCustodyModesSchemaTests.cs` |

The functional tests assert that refresh still succeeds right after disable and after disable + enable, because the functional host does not run the worker. Revocation itself is covered in Infrastructure.IntegrationTests.

### Acceptance of `GET /tenants/by-code/{code}`

No new script. Item JSON matches get-by-id (`id`, `name`, `code`, `reportingCurrency`, `isActive`; `rowVersion` / `created` may be present but the portal must not PUT through this route).

| Id | Given | When | Then |
| --- | --- | --- | --- |
| B1 | No Bearer | `GET /tenants/by-code/{any}` | 401, never 302. |
| B2 | Customer Bearer | `GET /tenants/by-code/{that customer’s tenant code}` | 403. |
| B3 | TenantAdmin Bearer, tenant `north-advisory` | `GET /tenants/by-code/north-advisory` (any case) | 200. `code` is the stored lower-case value. `name` is the firm Name. |
| B4 | Same TenantAdmin | `GET /tenants/by-code/{other tenant’s code}` | 404. Not 403. |
| B5 | Same TenantAdmin | `GET /tenants/by-code/does-not-exist` | 404. |
| B6 | Adviser Bearer in `north-advisory` | Own code | 200, same item as B3. Other tenant / unknown | 404. |
| B7 | SystemAdmin Bearer | Existing code of any tenant | 200. Unknown code | 404. |
| B8 | TenantAdmin / Adviser / Customer Bearer | `GET /tenants`, `GET /tenants/{id}`, POST/PUT/disable/enable | 403 (manage verbs unchanged). |
| B9 | Route | `GET /tenants/by-code/{code}` vs `GET /tenants/{id}` | A PublicId in `{id}` still hits get-by-id (`tenants.manage`). A code such as `north-advisory` on `/tenants/by-code/…` does not bind as `{id}`. |
| B10 | Policy | Endpoint metadata | `tenants.read`, not `tenants.manage`, not anonymous, not default `[Authorize]` alone. |
| B11 | Two-tenant fixture | Admin of A calls B’s code; admin of B calls A’s code | Both 404. Lists still do not leak the other firm. |

Do not ship `GET /tenants/{code}` without `by-code`. Do not open `tenants.manage` to TenantAdmin.

---

## 11. Locked in this spec

Do not open a new ADR (0005 / 0007 / 0013 already cover isolation, PublicId, and policies). `tenants.read` and by-code were added on 2026-09-14.

| Item | Lock |
| --- | --- |
| Scripts | None |
| Policy | Manage: `tenants.manage`. Lookup: `tenants.read` |
| Create people | Not this slice |
| Code | Lower-case store; immutable; 400 if PUT body includes `code` |
| Reporting currency | Catalog + enabled on **new** value only |
| Flag | Separate disable / enable; idempotent; no bulk Status rewrite |
| Concurrency | `rowVersion` required on PUT / disable / enable |
| List | Envelope `{ items, page, pageSize, totalCount }`; page 1 / size 20 / max 100 |
| Portal | No page |
| Demo seed firm | No |

Still open, not this slice:

- `/users/tenant-admins` dual-write → tenant-admins
- Login-failure codes when the tenant is disabled (identity-auth § still open; uniform failure until locked)
- Subdomain routing

---

## 12. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/tenants.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-11-11 | [outbox.md](outbox.md) | R11: revocation is delivered by the outbox |
| 2026-11-12 | [smoke-test.md](../smoke-test.md) | R17: the Development fixture tenants |
| 2026-11-14 | [demo-tenant-seed.md](demo-tenant-seed.md) | R17: the demo tenant outside Development |
| 2026-11-18 | [tenant-custody-modes.md](tenant-custody-modes.md) | R18: allowed custody modes |
| 2026-11-20 | [client-money-accounts.md](client-money-accounts.md) | R19: client money accounts |
| 2026-11-23 | [orders.md](orders.md) | R20: the broker connection |
| 2026-11-24 | [in-kind-transfers.md](in-kind-transfers.md) | R21: safekeeping accounts |
| 2026-11-26 | — | The changes above were folded into the body. No rule changed |
| 2026-11-27 | [demo-tenant-seed.md](demo-tenant-seed.md) | R17: the demo seed's report grants are its R8 (three reports), not "two". No rule changed |
| 2026-11-29 | [ledger-check.md](ledger-check.md) | R22: the ledger check route |
| 2026-11-30 | [period-close.md](period-close.md) | R23 and §8.1: `closedThrough` on the item, read only on these routes |
| 2026-11-30 | [tenant-admin-ledger-reads.md](tenant-admin-ledger-reads.md) | R22: the ledger check is read by a TenantAdmin of that Tenant too |
| 2026-12-04 | [rich-seed-outside-development.md](rich-seed-outside-development.md) | R17: the rich seed runs the demo seed and writes people and ledger data to tenant `demo` in any environment |
| 2026-12-08 | [customer-statement.md](customer-statement.md) | R24 and §8.1: `firmDetails` on the item and on create and update. Accepted, not landed |
| 2026-12-14 | [due-diligence-decision.md](due-diligence-decision.md) | R25 and §8.1: `riskRatings` on the item and on create and update. Accepted, not landed |
| 2026-12-14 | [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) | R25: the Adviser Portal reads `riskRatings` for the decision card. No rule changed. Accepted, not landed |
| 2026-12-14 | [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) | Landed: R25, the decision card reads `riskRatings`, as built. No rule changed |
| 2026-12-14 | [due-diligence-enhanced.md](due-diligence-enhanced.md) | R25 and §8.1: `requiresEnhanced` on each risk rating. Accepted, not landed |
| 2026-12-14 | [due-diligence-enhanced.md](due-diligence-enhanced.md) | Landed: `requiresEnhanced` on each risk rating, as built; a `null` reads as left out. No rule changed |
| 2026-12-14 | [due-diligence-screening.md](due-diligence-screening.md) | A new rule, R26, and §8.1: `screening` on the item and on create and update. Accepted, not landed |
| 2026-12-15 | [due-diligence-screening.md](due-diligence-screening.md) | Landed: R26 and §8.1, `screening` on the item and on create and update, as built. Members are read without regard to case, as every field of the tenant writes; a member the shape does not name is a wrong shape. No rule changed |
| 2026-12-15 | [due-diligence-review.md](due-diligence-review.md) | A new rule, R27, and §8.1: `review` on the item and on create and update. R25: `reviewMonths` on each risk rating. Accepted, not landed |
| 2026-12-15 | [due-diligence-review.md](due-diligence-review.md) | Landed with the code: the rules named in the row above hold as written. No rule changed |
| 2026-12-16 | [due-diligence-identity-checks.md](due-diligence-identity-checks.md) | A new rule, R28, and §8.1: `identityChecks` on the item and on create and update. Accepted, not landed |
| 2026-12-16 | [due-diligence-identity-checks.md](due-diligence-identity-checks.md) | Landed: R28 and §8.1, `identityChecks` on the item and on create and update, as built. `connection` is read without regard to the case of its member name; a second member is a wrong shape; a connection that is not configured on `webapi`, also a name that is not a connection name, is `Unknown identity check connection.` |
| 2026-12-16 | [account-monitoring.md](account-monitoring.md) | A new rule, R29, for `monitoring`, with who reads it, and the item of §8.1. Accepted, not landed |
| 2026-12-16 | [account-monitoring.md](account-monitoring.md) | R29: landed as written. A Tenant made through the Domain factory gets the settings row; `monitoring` is left out of the item for a caller who holds neither permission |
| 2026-12-16 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | A new rule, R30, for `recordKeeping`, and the item of §8.1. Accepted, not landed |
| 2026-12-17 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | R30: landed as written; `recordKeeping` is read as a JSON value, so that every wrong shape is refused at `errors.RecordKeeping`. No rule changed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | A new rule, R31, for `compliance`, and the item of §8.1. Accepted, not landed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | R31: landed as written; `compliance` is read as a JSON value, so that every wrong shape is refused at `errors.Compliance`, and `Tenant.ReserveCompliance` and `ReleaseCompliance` write it. No rule changed |
| 2026-12-18 | [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) | §9: the Back Office writes R25 to R30 on the page of that file. No rule changed. Accepted, not landed |
| 2026-12-18 | [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) | Landed as written. No rule changed |
| 2026-12-22 | [risk-profiles.md](risk-profiles.md) | A new rule, R32, for the risk questionnaire as a sub-resource, and a sentence in §8. The item of a Tenant does not change. Accepted, not landed |
| 2026-12-22 | [risk-profiles.md](risk-profiles.md) | Landed as written. No rule changed |
| 2026-12-23 | [advice-records.md](advice-records.md) | R32: the reads of a risk questionnaire take `tenants.manage` or `advice.read`, and the preview `tenants.manage` or `advice.manage`. No role gains or loses a route. Accepted, not landed |
| 2026-12-23 | [advice-assignments.md](advice-assignments.md) | A new rule, R33, for the advice settings on the item, and a sentence in §8. Accepted, not landed |
| 2026-12-23 | [back-office-advice.md](../backoffice/back-office-advice.md) | R32, R33: the Back Office page that writes them. No rule changed. Accepted, not landed |
| 2026-12-23 | [advice-records.md](advice-records.md): landed as written. No rule changed |
| 2026-12-23 | [advice-assignments.md](advice-assignments.md) | The rows above landed as written. No rule changed. |
| 2026-12-23 | [back-office-advice.md](../backoffice/back-office-advice.md) | R32, R33: the Back Office page that writes them landed. No rule changed |
| 2026-12-23 | [advice-disclosure.md](advice-disclosure.md) | Two new rules: R34 for the disclosure statement, a sub-resource, and R35 for the disclosure setting on the item; two sentences in §8. Accepted, not landed |
| 2026-12-23 | [advice-disclosure.md](advice-disclosure.md) | Landed as written. No rule changed |
| 2026-12-23 | [goal-projections.md](goal-projections.md) | A new rule, R36, for the projection assumptions as a sub-resource, and a sentence in §8. The item of a Tenant does not change. Accepted, not landed |
| 2026-12-23 | [goal-projections.md](goal-projections.md) | R36 landed. No rule changed |
| 2026-12-24 | [advice-review.md](advice-review.md) | A new rule, R37, for `adviceReview` on the item, and a sentence in §8. Accepted, not landed |
| 2026-12-24 | [advice-review.md](advice-review.md) | R37 landed. No rule changed |
| 2026-12-24 | [back-office-disclosure.md](../backoffice/back-office-disclosure.md) | R34, R35: the pages that write them. No rule changed. Accepted, not landed |
| 2026-12-24 | [back-office-disclosure.md](../backoffice/back-office-disclosure.md) | The pages of R34 and R35 landed. No rule changed |
