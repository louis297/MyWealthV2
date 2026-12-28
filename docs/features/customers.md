---
title: Customers
status: accepted
language: en
owner: ""
created: 2026-09-14
last_updated: 2026-12-28
related:
  - account-monitoring.md
  - ../function-plan.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../architecture.md
  - ../adr/0012-user-activation-invite-deferred.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - identity-auth.md
  - tenants.md
  - tenant-admins.md
  - advisers.md
  - withdrawals.md
  - interest-run.md
  - dividends.md
  - due-diligence-file-and-register.md
  - compliance-role.md
  - due-diligence-reliance.md
  - fact-finds.md
  - risk-profiles.md
  - advice-records.md
  - fund-tax.md
  - fund-tax-statements.md
---

# Customers

TenantAdmin / Adviser Customer HTTP: list / get / create (Identity dual-write) / rename / reassign adviser / disable / enable. Tables, `User` factory (including the Customer shape), dual-write, `TargetDisabled`, policies `customers.manage` / `customers.manage-own`, and `UserDisabled` revocation already exist (identity-auth + tenant-admins + advisers). This slice does not add a script or a new policy name.

Unlike advisers: TenantAdmin sees the current tenant; an Adviser sees, creates, and edits only assigned Customers. Disable Customer has no ledger guard in Phase 1. Creating or reassigning onto a disabled Adviser uses api-design §4.1 `target=user` (the call site advisers reserved). The portal Customers page is not this slice (see [adviser-portal](../adviser-portal/adviser-portal.md)).

Landed in GitHub master 2026-09-14 (`b16d059`, hosted-login smoke after create).

---

## 1. Summary

A TenantAdmin creates a Customer in **their** tenant (`name`, `email`, `password`, `adviserId`). An Adviser creating a Customer may only assign self (`adviserId` omitted = self; any other id → 400). `tenantId` comes from the current user, not the body. Same-transaction dual write Identity → Domain, lands in `Active`. Email is unique CI inside the tenant. Role / TenantId / Email cannot change. After create, a TenantAdmin may reassign `AdviserId` to another non-disabled Adviser in the same tenant.

Every call while the current tenant is disabled → 403 (identity-auth §4.5). Target Adviser Disabled → 400 `disabled` / `target=user`. Cross-tenant, not-assigned, or wrong-collection ids → 404. SystemAdmin / Customer → 403. An Adviser reading another Adviser’s Customer → 404 (not 403; do not leak existence). Every list item includes `status`, `isActive`, and `adviserId`; `enabledOnly` matches currencies (`true` = `IsActive = 1`).

A Customer may complete authorization-server login (tests / reserved). There is no Customer Portal client. `/users/customers` stays 403 for that role. They use `/users/me` and `/currencies` only.

---

## 2. Scope

**In**

- Application: `CreateCustomer`, `UpdateCustomer`, `DisableCustomer`, `EnableCustomer`, `GetCustomers`, `GetCustomerById`
- Reuse the existing dual-write (`IIdentityService.CreateLoginAsync` + `User.Create(Role.Customer, withPassword: true)`) and `TargetDisabledException`
- Domain: add `User.ReassignAdviser(...)` (Customer only) and `CustomerAdviserReassigned`. Leave `Disable()` / `Enable()` / `ChangeName` as they are. This slice does not add a handler for the event and does not add an assignment-history table
- `webapi` `/users/customers`. No new policy name: the endpoint accepts `customers.manage` **or** `customers.manage-own` (already registered). The handler then applies scope
- Same list envelope as tenants / people collections; `enabledOnly`; optional `adviserId=` for TenantAdmin; no `tenantId` query (always current tenant)
- Tests: 403, cross-tenant 404, wrong-collection 404, assigned-scope 404, email uniqueness, disabled-adviser `target=user`, reassign, two-tenant fixture

**Out**

- A new SQL script or policy name
- `/users/advisers`, `/users/tenant-admins`, `GET/POST /users`
- `tenantId` in the body
- Password-less create / `PendingActivation` / invite / admin-set password
- Changing Email / Role / TenantId
- Physical delete
- “Cannot disable the last Customer”
- Ledger / open-Account guard (owned by landed [accounts](accounts.md); this slice does not create Account tables)
- Customer Portal client; Adviser Portal Customers page (docs/adviser-portal/)
- SystemAdmin managing Customers (Scalar is not that surface)
- A Customer calling this collection (403; profile is `/users/me`)
- An `INotificationHandler<CustomerAdviserReassigned>`; an `AdviserAssignments` history table

---

## 3. Stories

1. As a TenantAdmin I create a Customer in my firm (`name`, `email`, `password`, adviser) so they can complete hosted login (tests / reserved) and the Adviser can manage them.
2. As an Adviser I create a Customer assigned to myself; I cannot assign them to someone else.
3. As a TenantAdmin I list Customers in my firm (default = all, each item has `status` and `adviserId`; `enabledOnly=true` for Active only; filter by adviser; search name / email).
4. As an Adviser my list and get show only assigned Customers; anyone else’s id is 404.
5. As a TenantAdmin I rename a Customer, or reassign them to another non-disabled Adviser in the firm.
6. As an Adviser I rename an assigned Customer; I cannot reassign.
7. As a TenantAdmin or the assigned Adviser I disable a Customer so they cannot complete login and existing refresh fails; [accounts](accounts.md) rejects disable while any account is still active.
8. As a TenantAdmin or the assigned Adviser I re-enable a disabled Customer.
9. As a SystemAdmin or a Customer I receive 403 on every `/users/customers` verb.

---

## 4. Rules

| ID | Rule |
| --- | --- |
| R1 | Enter the handler with `customers.manage` (TenantAdmin) **or** `customers.manage-own` (Adviser). Missing / dead Bearer → 401, never 302. SystemAdmin / Customer → 403. Authorize with an either-or of the two existing names. Do not register a third policy. `GET /users/customers` and `GET /users/customers/{id}` also take a third name, `due-diligence.manage`, which a ComplianceOfficer holds; the writes of a Customer do not ([compliance-role.md](compliance-role.md) R10; accepted 2026-12-17, landed 2026-12-17). |
| R2 | Path `{id}` and JSON `id` are the person’s PublicId. Internal ints never appear. Create returns `201 { "id" }` only. |
| R3 | `Name` required, 1–200, trim, preserve caller casing. It is the name the portals, the lists and the reports show. It is not a legal name: that is on the due diligence record ([due-diligence-records.md](due-diligence-records.md) R9, R26; accepted 2026-12-12, landed 2026-12-12). A Customer may be a company or a trust: it is still one `User` with one name and one login, a firm gives it the name it calls the Customer by, and the legal name of the entity is on its due diligence record ([due-diligence-entities.md](due-diligence-entities.md) R4, R5; accepted 2026-12-15, landed 2026-12-15). |
| R4 | `Email` required, trim, preserve casing, compare CI, must look like an email. Unique inside the tenant (collision with a TenantAdmin or Adviser is also 400). Repeatable across tenants. |
| R5 | Create requires `password` (minimum 8). Lands `Active`, raises `UserActivated` + `UserCreated`. No password-less create. Create does **not** raise `CustomerAdviserReassigned`. |
| R6 | Create does **not** take `tenantId`. Tenant = current user’s TenantId. Missing current tenant (should not happen) → 404. Current tenant `IsActive = false` → 403 on every verb, reads included (identity-auth §4.5). The handler keeps `TargetDisabledException("tenant", tenant.PublicId, "Tenant is disabled", "Cannot create a Customer while the tenant is disabled. Enable the tenant first.")` as a backstop; HTTP callers no longer reach it. |
| R7 | Dual-write order matches tenant-admins / advisers: Identity first (`UserName` = person PublicId, `TenantId` projection), then `Users`. Same transaction. Responses never include the password. |
| R8 | Role / TenantId / Email cannot change. PUT updates `name`. A TenantAdmin PUT may also update `adviserId`. Body includes `email` / `tenantId` / `role` / `password` → 400. An Adviser PUT that includes `adviserId` → 400. |
| R9 | Status and `isActive` are not on PUT or create bodies. Disable / enable are `POST …/disable` and `POST …/enable`. |
| R10 | HTTP idempotent: already Disabled + disable, or already Active + enable → 204, no second event. Application inspects Status first; domain throw semantics stay. |
| R11 | Disable goes through existing `User.Disable()`. [accounts](accounts.md) adds an application guard: any `IsActive` account → 400 ordinary `errors`. Closed-only may disable. Raises `UserDisabled`; the identity-auth revocation handler stays. Do not route through `DisableAdviser`. An end of the business relationship needs every account closed too, and does not need a Disabled Customer; neither changes the other ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R3, R5, R8; accepted 2026-12-16, landed 2026-12-17). |
| R12 | `Enable()` raises `UserActivated`. Login still requires an enabled tenant and Active. |
| R13 | PUT / disable / enable require `rowVersion`. Conflict 409. Missing 400. Same encoding as `/users/me`. |
| R14 | No physical delete. |
| R15 | **Assignment.** A Customer must have `AdviserId`. The target Adviser is same-tenant, Role=Adviser. Missing / other-tenant / not-an-Adviser → 404. Target Adviser Status=Disabled → 400 §4.1 `code=disabled` / `target=user` / `targetId` = that Adviser’s PublicId. Fixed details: create `"Cannot create a Customer on a disabled adviser. Enable or pick another adviser."`; reassign `"Cannot reassign a Customer to a disabled adviser. Enable or pick another adviser."` Title = `User is disabled`. |
| R16 | **Who may set the adviser.** TenantAdmin create requires `adviserId` (Adviser PublicId). Adviser create: omit `adviserId` = self; if present it must equal the caller’s PublicId, else 400 ordinary validation (not 404 — the caller is assigning, not reading someone else’s row). An Adviser cannot reassign. |
| R17 | **Scope.** TenantAdmin: current tenant, Role=Customer. Adviser: current tenant, Role=Customer, and `AdviserId` = self. Cross-tenant, same-tenant but not assigned, same-tenant but Role is not Customer → GET/PUT/disable/enable 404. Two-tenant fixture required. The whole Tenant is read by a caller who holds `customers.manage` or `due-diligence.manage`, and the assigned Customers by a caller who holds neither: a ComplianceOfficer reads and lists every Customer of the Tenant and writes none ([compliance-role.md](compliance-role.md) R11; accepted 2026-12-17, landed 2026-12-17). |
| R18 | List is current tenant, `Role=Customer` only. Every item includes `status`, `isActive`, and `adviserId`. `enabledOnly` omitted/`false` = every Status; `true` = `IsActive = 1`; any other value 400. `page` default 1, `pageSize` default 20 max 100. Optional `search`: Name / Email contains (CI) or person PublicId exact. Sort name then email. No `tenantId=` or `status=` query. Optional `adviserId=` (Adviser PublicId): TenantAdmin filters by that Adviser; unknown / other-tenant adviser → empty list (do not 404; this is a filter). Adviser with `adviserId=`: equal to self → ignore (already scoped); any other value → 400. Two more optional filters: `dueDiligenceStatus` (one or more of `None`, `InPreparation`, `Submitted`, `Declined`, `Approved`, comma-separated; an unknown name → 400 `errors.DueDiligenceStatus`) and `restricted` (`true` / `false`; any other value → 400 `errors.Restricted`). Every item also includes `dueDiligence` and `restricted` ([due-diligence-decision.md](due-diligence-decision.md) R42; accepted 2026-12-14, landed 2026-12-14). A third optional filter, `dueDiligenceSubmissionStatus`, takes the same names and filters by the current submission of the record, so that it also lists a change that waits beside an approval; an unknown name → 400 `errors.DueDiligenceSubmissionStatus` (due-diligence-decision R48; accepted 2026-12-14, landed 2026-12-14). `dueDiligence` on each item also carries `reviewDue`, and the list takes the filter `reviewDue` (`true` or `false`; any other value → 400 `errors.ReviewDue`) (due-diligence-review R40; accepted 2026-12-15, landed 2026-12-15). Every item also carries `relationship`: `null`, or `{ endedOn, keepUntil }` for a Customer whose business relationship has ended; the list takes no filter by it ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R10; accepted 2026-12-16, landed 2026-12-17). |
| R19 | Do not seed a demo Customer. Tests create people. |

What belongs to a Customer besides the person. Creating, updating, disabling and enabling a Customer do not touch either:

- **Nominated bank accounts** (`/nominated-bank-accounts`): the Customer's own bank accounts that withdrawals may be paid to. They belong to the Customer, not to an Account, and do not need a Custodial account. An Adviser or TenantAdmin adds them; a TenantAdmin other than the adder verifies or rejects them. The Customer reads their own and cannot change them. Disabling a Customer does not change them; adding one for a Disabled Customer, or verifying one, → 400 `disabled` / `target=user` ([withdrawals.md](withdrawals.md)).
- **Tax profile**: every Customer has one (interest-run R2): `taxResidency` (`NewZealand` or `Overseas`), `irdNumberHeld` and `rwtRatePercent` (10.5, 17.5, 30, 33, 39, or `null`). A Customer whose profile was never saved reads as `NewZealand`, `false`, `null` ("not provided"). The IRD number itself may be stored beside them, only while it is held, and every read masks it: `…/tax-profile/ird-number` PUT / DELETE ([fund-tax-statements.md](fund-tax-statements.md) R4 to R6; accepted 2026-12-28, landed 2026-12-28). Tax residency is the first attribute that tells a New Zealand Customer from an overseas one. It decides the withholding tax on interest (interest-run R1–R8) and on a dividend when it is posted: RWT 33 % for a New Zealand Customer, NRWT 30 % for an overseas Customer on a New Zealand company's dividend; `irdNumberHeld` and `rwtRatePercent` are not used for dividends (dividends R33). It decides withholding on Custodial accounts only: on an External account the caller enters the tax an outside payer withheld and the profile is not read ([external-income.md](external-income.md) R4). Sub-resource `GET` / `PUT /users/customers/{customerId}/tax-profile`, with the policies and scope of every `/users/customers` route (TenantAdmin: the tenant; Adviser: assigned Customers; else 404; a Customer → 403); `PUT` takes all three attributes and `rowVersion` (`null` for the first write) and answers 204; stale → 409 `stale_row_version`. `GET /users/me/tax-profile` (`users.me`) is the caller's own profile when the caller is a Customer, without `updatedBy`; any other role → 404. A Disabled Customer's profile may be changed. No domain event. Under it are the investor rate notices, the rates a Customer told the firm for the income of a managed fund: `…/tax-profile/investor-rate-notices` GET / POST ([fund-tax.md](fund-tax.md) R4, R5; accepted 2026-12-28, landed 2026-12-28).
- **Due diligence record** (accepted 2026-12-12, landed 2026-12-12; [due-diligence-records.md](due-diligence-records.md)): what the firm holds to know who the Customer is and why they are with the firm. A Customer has at most one, created by the first write. It holds the kind of holder (`Individual` only), one party, the Customer, with the particulars of a person (first name, middle names, family name, date of birth, an address of 1 to 4 lines and a country), and the relationship (purpose, source of funds, expected deposits in a year, expected activity). Sub-resource `GET` / `PUT /users/customers/{customerId}/due-diligence`, with the policies and scope of every `/users/customers` route (a Customer → 403); `PUT` takes the whole document and the row version of the record (`null` for the first write) and answers 204; stale → 409 `stale_row_version`. A write may leave things empty, and both reads say what is `missing` (family name, date of birth, address, purpose). `GET /users/me/due-diligence` (`users.me`) is the caller's own particulars and what is missing when the caller is a Customer, without the relationship; any other role → 404. A Customer with no record reads as an empty item, not as 404. `Users.Name` is not changed by it, and nothing of it is on the Customer item, in a list or in a log. A Disabled Customer's record may be changed. No domain event. A party of the record also has **evidence of identity** ([due-diligence-evidence.md](due-diligence-evidence.md); accepted 2026-12-13, landed 2026-12-14): identity documents as fields, copies of them as files, and verifications, each the statement of the Adviser or TenantAdmin who made it. Its routes are under `/users/customers/{customerId}/due-diligence/…`, with the same policies and scope. A document number is masked on every read but one; each read of a full number or of a copy is recorded, and a TenantAdmin reads that list. A Customer reads the type and the time of their own documents and which particulars are not verified yet, and never a copy or a number. It adds no permission and no gate. The record has a status and a decision ([due-diligence-decision.md](due-diligence-decision.md); accepted 2026-12-14, landed 2026-12-14): the person who prepared it submits it when nothing is missing and nothing is unverified, and a TenantAdmin other than that person approves it, with the level of due diligence and a risk rating with its reason, or declines it (`due-diligence.approve`, new). A decided submission is kept as it was, and a change after an approval is a new submission. A Custodial account is opened or reopened only for a Customer whose record is approved; an External account needs none. A Customer reads `Approved` or `InProgress`, and never a rating or a note. From enhanced due diligence on, a record is prepared at the level `Standard` or `Enhanced`. At the enhanced level it also holds why that level applies, the source of the Customer's wealth, supporting documents, and a verification of the address and of each source the firm examines; its approval also takes `due-diligence.approve-enhanced` (new). No field of a Customer changes, and a Customer reads none of it ([due-diligence-enhanced.md](due-diligence-enhanced.md); accepted 2026-12-14, landed 2026-12-14). Each party of the record is also **screened** against lists of politically exposed persons and of sanctions, by the firm's screening provider or by a person's own search, and a possible match is a **hit** that a TenantAdmin decides; a match on a sanctions list sets a restriction. The screenings and the hits are read with `due-diligence.screen` (new) only, and a Customer reads none of it ([due-diligence-screening.md](due-diligence-screening.md); accepted 2026-12-14, landed 2026-12-15). Review reasons and no-update decisions hang under it too: why an approved record should be looked at again, raised by the `worker` once a day or by a person, and closed by a new approval or by one person's decision that no update is needed. A record with an open reason is due for review, which stops nothing, and the Customer reads none of it ([due-diligence-review.md](due-diligence-review.md); accepted 2026-12-15, landed 2026-12-15). The record may also say that the Customer is a `Company` or a `Trust`, and name **related parties**: the people and entities behind the Customer or acting for it, with what each is to the Customer. The Customer stays one `User` with one login; for an entity the login is that of one person who acts on its behalf, and the record says which party that is. The related parties are read by whoever reads the Customer, and the Customer reads their names and positions, and in full only the particulars of the party that holds the login ([due-diligence-entities.md](due-diligence-entities.md); accepted 2026-12-15, landed 2026-12-15). A party of the kind `Person` may also have **identity checks**: questions that a person of the firm asks the Tenant's identity check provider about the party's name, date of birth and one identity document, with the answer kept as evidence. They are asked for and read by whoever writes and reads the evidence, and the Customer reads nothing of them ([due-diligence-identity-checks.md](due-diligence-identity-checks.md); accepted 2026-12-16, landed 2026-12-16). A verification may be by reliance on another firm that a reliance arrangement of the Tenant names, and a holder of `due-diligence.file` makes a reliance file of an approved record for a firm that relies on the Tenant's firm (accepted and landed 2026-12-17; [due-diligence-reliance.md](due-diligence-reliance.md)).
- **Alerts and suspicion records** (accepted 2026-12-16, landed 2026-12-16; [account-monitoring.md](account-monitoring.md)): an alert puts something a Customer did on Custodial accounts in front of a person of the firm. The `worker` raises one when a monitoring rule finds a difference between a fact and what the firm holds, and an Adviser or a TenantAdmin raises one by hand. A TenantAdmin reads and closes alerts (`monitoring-alerts.manage`, new). A suspicion record is the firm's own note of a suspicion and of whether it reported it (`suspicion-records.manage`, new). Both belong to the Customer and not to the due diligence record. No field of a Customer changes: the item and the list carry nothing of them, an Adviser reads neither, and a Customer reads nothing. `GET /users/customers/{customerId}/account-activity` sums the Customer's deposits, payouts and transfers of 365 days for the staff who read the Customer.
- **Restriction** (accepted 2026-12-14, landed 2026-12-14; [due-diligence-decision.md](due-diligence-decision.md) R30 to R38): a mark a TenantAdmin sets on a Customer with a reason and lifts with a note (`customers.restrict`, new): `POST /users/customers/{customerId}/restrictions`, `POST …/restrictions/{id}/lift` and `GET …/restrictions`. A Customer has at most one in force. For a restricted Customer no Custodial account is opened or reopened, no receipt is posted (it waits in suspense), and no buy order, rebalance, transfer in or migration entry is taken; withdrawals, sell orders, transfers out and an account closure go on. It is not `UserStatus`: the Customer signs in as before and is never told. The staff who read the Customer see the mark; only a holder of `customers.restrict` reads the reason. A restriction is also set by the platform, in the name of the person who decided, when a screening hit on a sanctions list is marked as a match ([due-diligence-screening.md](due-diligence-screening.md) R36; accepted 2026-12-14, landed 2026-12-15).
- **End of the business relationship, and the files made** (accepted 2026-12-16, landed 2026-12-17; [due-diligence-file-and-register.md](due-diligence-file-and-register.md)): the statement of a TenantAdmin that a Customer stopped being a customer of the firm on a day, with a note (`customers.manage`): `POST /users/customers/{customerId}/relationship-ends`, `POST …/relationship-ends/{id}/withdraw` and `GET …/relationship-ends`. It needs every Account of the Customer closed, and a Customer has at most one in force. While it is in force no Account is opened or reopened for the Customer (400 `business_relationship_ended`), and the item carries `relationship`, `{ endedOn, keepUntil }`: the keep-until day is the end plus `retentionYears` of the Tenant, and nothing is removed on it. It is not `UserStatus`: the Customer signs in as before, and disabling or enabling a Customer does not touch it. A TenantAdmin also makes the **due diligence file** of a Customer (`due-diligence.file`, new): `POST /users/customers/{customerId}/due-diligence/file`, a PDF of everything the firm holds about the Customer for due diligence, or an archive with the copies; the platform keeps no file and keeps who made one (`GET …/due-diligence/file/exports`). An Adviser reads `relationship` and makes no file; a Customer reads nothing of either.
- **Fact find** (accepted and landed 2026-12-22; [fact-finds.md](fact-finds.md)): what the firm learned about the Customer for its advice, as the Customer said it. A Customer has at most one, created by the first write. It has four parts, each with the day the Customer said it: the financial situation (lines of the kind `Income`, `Spending`, `Asset` or `Debt` with a name, an amount and a currency, for what is not an Account on the platform; what the Customer can put aside in a year; a note), the needs, the investment experience, and 1 to 20 goals. Sub-resource `GET` / `PUT /users/customers/{customerId}/fact-find`, with the scope of every `/users/customers` route: the read takes `advice.read` and the write `advice.manage` (a Customer → 403; [advice-records.md](advice-records.md) R2, accepted and landed 2026-12-23); `PUT` takes the whole document and the row version of the fact find (`null` for the first write) and answers 204; stale → 409 `stale_row_version`. A write may leave parts empty, and both reads say which are `missing` (financial situation, needs, goals), give the sums of the lines per currency and show the net worth of the Customer beside it. `GET /users/me/fact-find` (`users.me`) is the caller's own fact find when the caller is a Customer, in full but for who wrote it; any other role → 404. A Customer with no fact find reads as an empty item, not as 404. It is a record of its own beside the due diligence record: nothing is copied between the two, and nothing of it is on the Customer item, in a list, in a log or in the due diligence file. A Disabled Customer's fact find may be changed. No domain event.
- **Risk profile** (accepted and landed 2026-12-22; [risk-profiles.md](risk-profiles.md)): how much investment risk fits the Customer, as the firm records it for its advice. It rests on risk profile assessments, of which a Customer has none, one or many. An assessment keeps one answer to each question of one version of the firm's risk questionnaire, the day the Customer gave them, the score the platform adds up, the profile that score gives, the ceiling that the capacity answers set, and the profile a person of the firm set: the worked-out one, or another with a reason. It is recorded whole, never changed and never deleted, and withdrawn with a note when it was recorded by mistake. The risk profile of the Customer is the profile set in the assessment in force with the latest stated day. Sub-resource `/users/customers/{customerId}/risk-profile`, with the scope of every `/users/customers` route: the two reads take `advice.read`, and record and withdraw `advice.manage` (a Customer → 403; advice-records R2, accepted and landed 2026-12-23). `GET /users/me/risk-profile` and `GET /users/me/risk-profile/assessments/{assessmentId}` (`users.me`) are the caller's own when the caller is a Customer, in full but for who recorded it and without withdrawn assessments; any other role → 404. A departure from the worked-out profile and a profile above the ceiling are marked and refuse nothing. It is not the risk rating of the due diligence record, it compares a profile with no portfolio, and it changes no field of a Customer and stops no flow.
- **Advice records** (accepted and landed 2026-12-23; [advice-records.md](advice-records.md)): what the firm advised the Customer to do, and why. A Customer has none, one or many. A record holds a title, the nature and scope of the advice with its limits and the day they were explained, 0 to 20 recommendations and a free part for advice the platform cannot act on. A recommendation names one Custodial account of the Customer or a new one, says `Assign`, `Keep`, `Change` or `Remove`, names a portfolio of the firm, and holds the reasons, the benefits, the risks and the alternatives. While a record is in preparation the platform works out the profile match of each recommendation, `Named`, `NotNamed`, `NotStated` or `NoProfile`; `NotNamed` is a departure, and the record is given only with a reason for it, as it is for `NotStated` (accepted and landed 2026-12-25). A person gives the record with a day and a channel; from then it keeps its content, the version of the fact find and the assessment it rests on, the net worth, each portfolio as it was and the names of the person and of the Adviser, and nothing changes it. Afterwards a person of the firm records the Customer's decision (`Accepted`, `Declined` or `AcceptedInPart`), a later record may replace it, and a record given by mistake is withdrawn with a note. Sub-resource `/users/customers/{customerId}/advice-records`, with the scope of every `/users/customers` route: the reads take `advice.read` (TenantAdmin, Adviser, ComplianceOfficer) and the writes `advice.manage` (TenantAdmin, Adviser); a Customer → 403. `GET /advice-records` lists the records of the Customers in the caller's scope. `GET /users/me/advice-records` and `GET /users/me/advice-records/{adviceRecordId}` (`users.me`) are the caller's own given records when the caller is a Customer, without the firm's notes about its conduct, and without a record in preparation or a withdrawn one; any other role → 404. It is not the due diligence record, it changes no field of a Customer, and no assign, rebalance or order reads it.
- **Disclosure lines** (accepted and landed 2026-12-23; [advice-disclosure.md](advice-disclosure.md)): that the firm gave the Customer its disclosure. A Customer has none, one or many. A line says that a person of the firm gave some sections of one version of the firm's disclosure statement, the adviser statement of one Adviser, or both, on a day, by a channel, in writing or not. It is never changed; the Customer's acknowledgement is added to it once, as a person of the firm records it, and a line recorded by mistake is withdrawn with a note and kept. The Adviser of the Customer or a TenantAdmin records, acknowledges and withdraws (`advice.manage`): `POST /users/customers/{customerId}/disclosures`, `POST …/disclosures/{disclosureId}/acknowledgement` and `POST …/disclosures/{disclosureId}/withdraw`. They and a ComplianceOfficer read (`advice.read`): `GET …/disclosures`, which also says what the Customer has and has not been given, and `GET …/disclosures/{disclosureId}`. The Customer reads the lines in force of their own, with the texts as they were given and no state: `GET /users/me/disclosures` and `GET /users/me/disclosures/{disclosureId}`. Creating a Customer creates none, and reassigning a Customer changes no line; the adviser statement that counts for a Customer is that of the Adviser of the moment. Their pages: [adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md) for the firm and [customer-portal-disclosure.md](../customer-portal/customer-portal-disclosure.md) for the Customer (both accepted and landed 2026-12-24).
- **Advice review reasons and no-new-advice decisions** (accepted and landed 2026-12-24; [advice-review.md](advice-review.md)): why the advice of the Customer should be looked at again, and what a person of the firm decided. A Customer has none, one or many of each. A reason says what it is about, an advice record, an assignment or the Customer, and is raised once per fact by a daily check or by a person; a Customer with an open reason is due for advice review, which stops nothing. A holder of `advice.manage` raises a reason, has the Customer checked and makes a decision; a holder of `advice.read` reads them, on the routes under `/users/customers/{customerId}/advice-review`. The Customer reads none of it, and the Customer item carries no field for it. Creating a Customer creates none, and reassigning a Customer moves the reasons to the list of the new Adviser.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `User` | Aggregate | Add `ReassignAdviser`. Leave `Create(Customer, …)` / `ChangeName` / `Disable` / `Enable` as they are. |
| `UserDisabled` / `UserActivated` / `UserCreated` | Event | Existing. Create does not also raise the reassignment event. |
| `CustomerAdviserReassigned` | Event | Once, only when the pointer actually changes. Payload: `CustomerId`, `TenantId`, `PreviousAdviserId`, `NewAdviserId` (domain internal ints). No actor, reason, or as-of date. |

```text
ReassignAdviser(newAdviserId)
  Role is not Customer → DomainException
  newAdviserId empty → DomainException
  same as current AdviserId → no-op, no event
  else write AdviserId and raise CustomerAdviserReassigned
```

Application loads the target Adviser (same tenant, Role=Adviser, not Disabled) and passes a valid internal id. The aggregate does not load the other User. A disabled target is `TargetDisabledException` in Application; it never reaches `ReassignAdviser`.

No subscriber in this slice: do not implement `INotificationHandler<CustomerAdviserReassigned>` and do not create `AdviserAssignments`. The event is a cross-context hook. Audit persistence and as-of reporting wait for a later slice. The actor is already `LastModifiedBy`.

Invariants (domain-model §4.2):

- Customer: `TenantId` set, `AdviserId` set; target same-tenant, Role=Adviser, not Disabled at create / reassign
- Email unique inside the tenant
- Disable Customer: no ledger guard in Phase 1
- A Customer’s `AdviserId` may be reassigned by a TenantAdmin

Same change updates [domain-model.md](../domain-model.md) §4.2 (method name) and §6 (payload of the already-listed event).

---

## 6. Database

No new script. [database-design.md](../database-design.md) §6.6.

Use existing `IX_Users_AdviserId` and `IX_Users_TenantId_Role` for assigned lists and target lookup. Do not add a script for the filter.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `CreateCustomer` | PublicId | R3–R7, R15–R16; current tenant; disabled tenant → 403 before the handler (backstop 400 `disabled`/`tenant`); disabled adviser → 400 `disabled`/`user` |
| Command | `UpdateCustomer` | none | R17 load or 404; `rowVersion`; R3 / R8; TenantAdmin `adviserId` change → R15 + `ReassignAdviser` |
| Command | `DisableCustomer` | none | Same load; already Disabled → 204 skip domain; else `Disable()` |
| Command | `EnableCustomer` | none | Same load; already Active → 204 |
| Query | `GetCustomers` | paged envelope | R18; TenantAdmin may pass `adviserId=`; Adviser forced to self |
| Query | `GetCustomerById` | item | R17 else 404 |

Handlers read TenantId and the current person from `IUser` / `ICurrentUser`. Do not trust a tenant in the body. Scope follows policy: `customers.manage` → current tenant; only `customers.manage-own` → assigned.

---

## 8. API

`/users` is a namespace prefix. `{id}` = Customer PublicId.

Authorization: every verb is `customers.manage` **or** `customers.manage-own`. That or is not a new policy name.

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/users/customers` | manage **or** manage-own | 200 envelope | 400 query / 401 / 403 |
| GET | `/users/customers/{id}` | same | 200 item | 401 / 403 / 404 |
| POST | `/users/customers` | same | 201 `{ id }` | 400 (including `disabled`) / 401 / 403 / 404 (unknown adviser) |
| PUT | `/users/customers/{id}` | same | 204 | 400 / 401 / 403 / 404 / 409 |
| POST | `/users/customers/{id}/disable` | same | 204 | 400 / 401 / 403 / 404 / 409 |
| POST | `/users/customers/{id}/enable` | same | 204 | 400 / 401 / 403 / 404 / 409 |

Three reads under `/users/customers/{id}` take `accounts.read` instead, with the scope of the Customer's accounts, a Customer reading themselves too: `GET /users/customers/{id}/net-worth` ([net-worth.md](net-worth.md) R3), `GET /users/customers/{customerId}/tax-years/{taxYear}` ([tax-year-events.md](tax-year-events.md) R1) and `GET /users/customers/{id}/performance` ([customer-performance.md](customer-performance.md) R1).

### 8.1 Item

```json
{
  "id": "<publicId>",
  "tenantId": "<tenantPublicId>",
  "adviserId": "<adviserPublicId>",
  "name": "Jordan Lee",
  "email": "jordan@north.example",
  "status": "active",
  "rowVersion": "<opaque>",
  "created": "2026-09-14T00:00:00+00:00"
}
```

Do not return `role`, `identityUserId`, password, or internal ints. `status` matches `/users/me`.

The item also carries `dueDiligence`, `{ "status", "change", "since" }` of the Customer's due diligence record (`"status": "None"` with none), and `restricted`, `true` or `false` ([due-diligence-decision.md](due-diligence-decision.md) R42; accepted 2026-12-14, landed 2026-12-14). It carries no rating, no level and no reason. `dueDiligence` also carries `reviewDue`, `true` or `false`: whether the record has an open review reason ([due-diligence-review.md](due-diligence-review.md) R40; accepted 2026-12-15, landed 2026-12-15). It also carries `relationship`: `null`, or `{ "endedOn", "keepUntil" }` for a Customer with an end of the business relationship in force ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R9, R10; accepted 2026-12-16, landed 2026-12-17).

### 8.2 List

`GET /users/customers?page=1&pageSize=20&enabledOnly=true&search=jordan&adviserId=<adviserPublicId>`

| Query | Default | Notes |
| --- | --- | --- |
| `page` | 1 | `< 1` → 400 |
| `pageSize` | 20 | Max 100 |
| `enabledOnly` | omitted / `false` = all | `true` = Active only |
| `search` | omitted | Trim; empty = omitted |
| `adviserId` | omitted | TenantAdmin filter; Adviser see R18 |
| `dueDiligenceStatus` | omitted | One or more names, comma-separated; unknown → 400 (R18; accepted 2026-12-14, landed 2026-12-14) |
| `restricted` | omitted | `true` or `false`; else 400 (R18; accepted 2026-12-14, landed 2026-12-14) |
| `dueDiligenceSubmissionStatus` | omitted | One or more names, comma-separated, of the status of the current submission; unknown → 400 (R18; due-diligence-decision R48; accepted 2026-12-14, landed 2026-12-14) |
| `reviewDue` | omitted | `true` or `false`: whether the due diligence record has an open review reason; any other value → 400 (R18; due-diligence-review R40; accepted 2026-12-15, landed 2026-12-15) |

Envelope: `{ items, page, pageSize, totalCount }`. Reuse `PagedList<T>`.

### 8.3 Bodies

POST (TenantAdmin):

```json
{
  "name": "Jordan Lee",
  "email": "Jordan@north.example",
  "password": "Passw0rd!",
  "adviserId": "<adviserPublicId>"
}
```

POST (Adviser, `adviserId` optional):

```json
{
  "name": "Jordan Lee",
  "email": "Jordan@north.example",
  "password": "Passw0rd!"
}
```

PUT (TenantAdmin reassign):

```json
{
  "name": "Jordan Lee",
  "adviserId": "<otherAdviserPublicId>",
  "rowVersion": "<opaque>"
}
```

PUT (Adviser / rename only):

```json
{
  "name": "Jordan Lee",
  "rowVersion": "<opaque>"
}
```

disable / enable:

```json
{
  "rowVersion": "<opaque>"
}
```

### 8.4 Errors

Since identity-auth §4.5 an HTTP caller of a disabled tenant gets 403 first. The handler keeps this api-design §4.1 body as a backstop:

```json
{
  "title": "Tenant is disabled",
  "status": 400,
  "detail": "Cannot create a Customer while the tenant is disabled. Enable the tenant first.",
  "code": "disabled",
  "target": "tenant",
  "targetId": "<tenantPublicId>"
}
```

Target Adviser disabled (create or reassign), same shape, `target=user`:

```json
{
  "title": "User is disabled",
  "status": 400,
  "detail": "Cannot create a Customer on a disabled adviser. Enable or pick another adviser.",
  "code": "disabled",
  "target": "user",
  "targetId": "<adviserPublicId>"
}
```

This is the first Phase-1 call site for `target=user`. The Adviser still exists; they are Disabled. Do not 404. The advisers “assigned customers still Active” 400 stays an ordinary validation error and does **not** use this shape.

Ordinary validation (missing field, email format, short password, Adviser assigning someone else, Adviser PUT with `adviserId`) stays on the FluentValidation `errors` dictionary. Do not set `code=disabled` on those.

Keep [api-design.md](../api-design.md) §7.4 pointing here for Customer field rules.

The due diligence record of a Customer is a sub-resource of another spec: `GET` / `PUT /users/customers/{customerId}/due-diligence` and `GET /users/me/due-diligence` ([due-diligence-records.md](due-diligence-records.md) R20 to R24; accepted 2026-12-12, landed 2026-12-12). They change no field of a Customer. The evidence of identity hangs under the same sub-resource: ten routes under `/users/customers/{customerId}/due-diligence/…` ([due-diligence-evidence.md](due-diligence-evidence.md) §8; accepted 2026-12-13, landed 2026-12-14). The decision on a record adds six actions and two reads there, and the restriction of a Customer three routes under `/users/customers/{customerId}/restrictions` ([due-diligence-decision.md](due-diligence-decision.md) §8; accepted 2026-12-14, landed 2026-12-14).

The automatic reports of a Customer are a sub-resource of another spec: `GET /users/customers/{id}/automatic-reports` and `PUT /users/customers/{id}/automatic-reports/{reportId}` ([report-batches.md](report-batches.md) R32; accepted 2026-12-08, landed 2026-12-09). They change no field of a Customer.

The fact find of a Customer is a sub-resource of another spec: `GET` / `PUT /users/customers/{customerId}/fact-find` and `GET /users/me/fact-find` ([fact-finds.md](fact-finds.md) R23 to R27; accepted and landed 2026-12-22). They change no field of a Customer.

The risk profile of a Customer is a sub-resource of another spec: `GET /users/customers/{customerId}/risk-profile`, `POST …/risk-profile/assessments`, `GET …/risk-profile/assessments/{assessmentId}`, `POST …/risk-profile/assessments/{assessmentId}/withdraw`, and `GET /users/me/risk-profile` with `GET /users/me/risk-profile/assessments/{assessmentId}` ([risk-profiles.md](risk-profiles.md) R20 to R31; accepted and landed 2026-12-22). They change no field of a Customer.

The disclosure lines of a Customer are a sub-resource of another spec too: `GET` and `POST /users/customers/{customerId}/disclosures`, `GET …/disclosures/{disclosureId}`, `POST …/{disclosureId}/acknowledgement` and `POST …/{disclosureId}/withdraw` ([advice-disclosure.md](advice-disclosure.md) §8; accepted and landed 2026-12-23). They change no field of the item.

The advice records of a Customer are a sub-resource of another spec: `GET` and `POST /users/customers/{customerId}/advice-records`, `GET` and `PUT …/advice-records/{adviceRecordId}`, `POST …/{adviceRecordId}/discard`, `…/give`, `…/decisions` and `…/withdraw`, and `GET /users/me/advice-records` with `GET /users/me/advice-records/{adviceRecordId}`; and a version of a fact find by its number, `GET /users/customers/{customerId}/fact-find/versions/{number}` and `GET /users/me/fact-find/versions/{number}` ([advice-records.md](advice-records.md) §8; accepted and landed 2026-12-23). They change no field of a Customer.

---

## 9. UI

None in this slice. The Adviser Portal Customers list / form belongs to the later-pages cut in [adviser-portal/adviser-portal.md](../adviser-portal/adviser-portal.md). Default home = Customers is a portal contract, not a deliverable of this slice.

---

## 10. Tests

The tests are the executable form of §4. Where they live:

| Project | Where |
| --- | --- |
| Domain.UnitTests | `Entities/User*Tests.cs` |
| Application.FunctionalTests | Folder `Users/Customers/`; `Interest/TaxProfileTests.cs`; folder `NominatedBankAccounts/` |
| Infrastructure.IntegrationTests | No script of its own; the two-tenant cases are proved over HTTP |

Post-create password is verified with Identity `CheckPassword` (or equivalent). Do not invent a token endpoint on `webapi`.

---

## 11. Locked in this spec

No new ADR.

| Item | Lock |
| --- | --- |
| Scripts / policy | None; existing `customers.manage` **or** `customers.manage-own` |
| Caller | TenantAdmin: current tenant. Adviser: assigned only |
| Scope | Cross-tenant / not-assigned / wrong collection → 404 |
| Create | No body `tenantId`; password → Active; disabled tenant → 403; disabled adviser → 400 `disabled`/`user` |
| Reassign | TenantAdmin only; domain `ReassignAdviser`; pointer change raises `CustomerAdviserReassigned` |
| Event payload | `CustomerId`, `TenantId`, `PreviousAdviserId`, `NewAdviserId`. No actor / reason / as-of. Create does not raise it. Same adviser does not raise it |
| Event subscribers | None in this slice; no assignment-history table |
| Disable guard | None (ledger in Phase 2) |
| List | Reused envelope; `enabledOnly`; item includes `status` + `adviserId`; TenantAdmin may pass `adviserId=` |
| Portal | No page in this slice |
| Customer login | Login principal remains; `adviser-portal` issues no code; this collection 403 |

Still open, not this slice:

- Portal Customers page
- Admin password reset / invite
- Open-Account guard
- Customer Portal as a second client
- Audit persistence / as-of reporting (later subscribers of this event)
- A phone number of a Customer, as a contact detail beside the email address. Asked for on 2026-12-12 and left out of the due diligence record ([due-diligence-records.md](due-diligence-records.md) §11, point 7): it needs a column of `Users`, a field of the Customer item, of create and update and of `/users/me`, and a rule that an update without the field leaves a stored number alone

Locked 2026-09-14:

1. First §4.1 `target=user` call site = create or reassign onto a Disabled Adviser. Missing adviser stays 404. The advisers assigned-customer guard stays an ordinary 400.
2. An Adviser naming someone else as `adviserId` is ordinary 400, not 404.
3. Reassign raises `CustomerAdviserReassigned` with the payload above. This slice adds no handler and no assignment-history table.

---

## 12. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/customers.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-15 | [due-diligence-entities.md](due-diligence-entities.md) | "What belongs to a Customer besides the person": a Customer may be a company or a trust, with related parties on its record and one login that a party of the record holds. R3: `Name` for an entity. Accepted, not landed |
| 2026-12-15 | [due-diligence-entities.md](due-diligence-entities.md) | Landed with the code: the rules named in the row above hold as written. No rule changed |
| 2026-11-20 | [withdrawals.md](withdrawals.md) | Nominated bank accounts of a Customer |
| 2026-11-22 | [interest-run.md](interest-run.md) | The tax profile |
| 2026-11-24 | [dividends.md](dividends.md) | The tax profile decides the withholding on a dividend |
| 2026-11-26 | — | The changes above were folded into the body. No rule changed |
| 2026-11-27 | [external-income.md](external-income.md) | The tax profile decides withholding on Custodial accounts only |
| 2026-11-28 | [tax-year-events.md](tax-year-events.md) | §8: the tax year read under `/users/customers/{customerId}` |
| 2026-12-05 | [customer-performance.md](customer-performance.md) | §8: the performance read under `/users/customers/{id}` |
| 2026-12-08 | [report-batches.md](report-batches.md) | §8: the automatic reports under `/users/customers/{id}`. Accepted, not landed |
| 2026-12-12 | [due-diligence-records.md](due-diligence-records.md) | R3: `Name` is not the legal name. The due diligence record of a Customer, and §8: its routes. "Still open": a phone number. Accepted, not landed |
| 2026-12-13 | [due-diligence-evidence.md](due-diligence-evidence.md) | The due diligence record of a Customer: its evidence of identity, who reads a copy and what a Customer sees. §8: the routes under the sub-resource. Accepted, not landed |
| 2026-12-14 | [due-diligence-evidence.md](due-diligence-evidence.md) | That spec landed; the evidence of identity and its routes say so. No rule changed |
| 2026-12-14 | [due-diligence-decision.md](due-diligence-decision.md) | The due diligence record of a Customer: its decision and the gate on Custodial accounts. A new entry, the restriction. R18, §8.1, §8.2: `dueDiligence` and `restricted` on the item, and two filters. §8: the routes. Accepted, not landed |
| 2026-12-14 | [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) | R18, §8.2: a third filter of the list, `dueDiligenceSubmissionStatus` (due-diligence-decision R48). Accepted, not landed |
| 2026-12-14 | [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) | Landed: the filter `dueDiligenceSubmissionStatus` of R18 and §8.2 as built. No rule changed |
| 2026-12-14 | [due-diligence-enhanced.md](due-diligence-enhanced.md) | The due diligence record of a Customer: the enhanced level, the source of wealth, supporting documents, and the permission of an approval at that level. No rule and no field of a Customer changed. Accepted, not landed |
| 2026-12-14 | [due-diligence-enhanced.md](due-diligence-enhanced.md) | Landed: the level, the sources and the supporting documents under the due diligence record, as built. No rule changed |
| 2026-12-14 | [due-diligence-screening.md](due-diligence-screening.md) | "What belongs to a Customer besides the person": the screenings and the hits under the due diligence record, and a restriction that a match on a sanctions list sets. No rule and no field of a Customer changed. Accepted, not landed |
| 2026-12-15 | [due-diligence-screening.md](due-diligence-screening.md) | Landed: the screenings and the hits under the due diligence record. The Customer item carries nothing of them. No rule changed |
| 2026-12-15 | [due-diligence-review.md](due-diligence-review.md) | "What belongs to a Customer besides the person": the review reasons and the no-update decisions under the due diligence record. R18, §8.1, §8.2: `reviewDue` on `dueDiligence`, and its filter. Accepted, not landed |
| 2026-12-15 | [due-diligence-review.md](due-diligence-review.md) | Landed with the code: the rules named in the row above hold as written. No rule changed |
| 2026-12-16 | [due-diligence-identity-checks.md](due-diligence-identity-checks.md) | "What belongs to a Customer besides the person": the identity checks under the evidence of identity. No rule and no field of a Customer changed. Accepted, not landed |
| 2026-12-16 | [due-diligence-identity-checks.md](due-diligence-identity-checks.md) | Landed as written: the identity checks under the evidence of identity; no field of a Customer changed |
| 2026-12-16 | [account-monitoring.md](account-monitoring.md) | "What belongs to a Customer besides the person": the alerts and the suspicion records, and the account activity; no field of a Customer changes. Accepted, not landed |
| 2026-12-16 | [account-monitoring.md](account-monitoring.md) | Landed with the code: as written. No field of a Customer changed |
| 2026-12-16 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | "What belongs to a Customer besides the person": the end of the business relationship and the files made. R11: an end needs every account closed. R18, §8.1: `relationship` on the item. Accepted, not landed |
| 2026-12-17 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | `relationship` on the item and the list landed as written. No rule changed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | R1, R17: a ComplianceOfficer reads the Customers of the whole Tenant with `due-diligence.manage`, and writes none. Accepted, not landed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | R1, R17: landed as written; `CustomerScope` gives the whole Tenant to a holder of `customers.manage` or `due-diligence.manage`. No rule changed |
| 2026-12-17 | [due-diligence-reliance.md](due-diligence-reliance.md) | "What belongs to a Customer besides the person": a verification by reliance and the reliance file under the due diligence record. No rule changed. Accepted, not landed |
| 2026-12-17 | [due-diligence-reliance.md](due-diligence-reliance.md) | Landed as written. No rule changed |
| 2026-12-22 | [fact-finds.md](fact-finds.md) | "What belongs to a Customer besides the person": the fact find, with its routes, who writes and what the Customer reads. §8: the sub-resource. No rule and no field of a Customer changed. Accepted, not landed |
| 2026-12-22 | [fact-finds.md](fact-finds.md) | Landed as written. No rule changed |
| 2026-12-22 | [risk-profiles.md](risk-profiles.md) | "What belongs to a Customer besides the person": the risk profile, with its routes, who records and what the Customer reads. §8: the sub-resource. No rule and no field of a Customer changed. Accepted, not landed |
| 2026-12-22 | [risk-profiles.md](risk-profiles.md) | Landed as written. No rule changed |
| 2026-12-23 | [advice-records.md](advice-records.md) | "What belongs to a Customer besides the person": a new entry, the advice records, with the routes, who writes and what the Customer reads; the entries of the fact find and the risk profile name `advice.read` and `advice.manage`. §8: the sub-resource. No rule and no field of a Customer changed. Accepted, not landed |
| 2026-12-23 | [advice-records.md](advice-records.md): landed as written. No rule changed |
| 2026-12-23 | [advice-disclosure.md](advice-disclosure.md) | "What belongs to a Customer besides the person": a new entry, the disclosure lines, with the routes, who writes and what the Customer reads. §8: the sub-resource. No rule and no field of a Customer changed. Accepted, not landed |
| 2026-12-23 | [advice-disclosure.md](advice-disclosure.md) | Landed as written. No rule changed |
| 2026-12-24 | [advice-review.md](advice-review.md) | "What belongs to a Customer besides the person": a new entry, the advice review reasons and the no-new-advice decisions. No rule and no field of a Customer changed. Accepted, not landed |
| 2026-12-24 | [advice-review.md](advice-review.md) | Landed. No rule and no field changed |
| 2026-12-24 | [adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md), [customer-portal-disclosure.md](../customer-portal/customer-portal-disclosure.md) | "What belongs to a Customer besides the person": the disclosure lines have their pages. No rule and no field changed. Accepted, not landed |
| 2026-12-24 | [adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md), [customer-portal-disclosure.md](../customer-portal/customer-portal-disclosure.md) | The pages landed. No rule and no field changed |
| 2026-12-25 | [advice-records.md](advice-records.md) | "What belongs to a Customer besides the person": a recommendation with `NotStated` needs a reason too. Accepted and landed |
| 2026-12-28 | [fund-tax.md](fund-tax.md) | "What belongs to a Customer besides the person": the investor rate notices under the tax profile. No field of a Customer changed. Accepted 2026-12-28, landed 2026-12-28 |
| 2026-12-28 | [fund-tax-statements.md](fund-tax-statements.md) | "What belongs to a Customer besides the person": the IRD number, a sub-resource of the tax profile. No field of a Customer changed. Accepted 2026-12-28, landed 2026-12-28 |
